package com.dreamdungeon.auth;

import android.app.Activity;
import android.content.Context;
import android.os.CancellationSignal;
import java.lang.reflect.Constructor;
import java.lang.reflect.InvocationHandler;
import java.lang.reflect.Method;
import java.lang.reflect.Proxy;
import java.util.concurrent.Executor;

/**
 * Reflection-safe Android Credential Manager / Google Identity Services bridge for DREAM DUNGEON.
 * Compiles with zero extra Gradle dependencies; when AndroidX Credentials + GoogleID dependencies
 * are present in mainTemplate.gradle, invokes the native Google Sign-In bottom sheet and returns
 * a real Google OAuth ID Token to Unity (never logs the token).
 */
public final class DreamDungeonGoogleSignInBridge {

    public interface SignInCallback {
        void onSuccess(String idToken, String email);
        void onCancelled(String reason);
        void onError(String errorMessage);
    }

    private DreamDungeonGoogleSignInBridge() {}

    public static void signInWithGoogle(final Activity activity, final String webClientId, final SignInCallback callback) {
        if (callback == null) return;
        if (activity == null) {
            callback.onError("Android Activity is unavailable.");
            return;
        }
        if (webClientId == null || webClientId.trim().isEmpty()) {
            callback.onError("Google Web Client ID is empty.");
            return;
        }

        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                tryInvokeCredentialManager(activity, webClientId.trim(), callback);
            }
        });
    }

    private static void tryInvokeCredentialManager(Activity activity, String webClientId, final SignInCallback callback) {
        try {
            // Check for AndroidX Credential Manager + Google ID library on classpath
            Class<?> credManagerClass = Class.forName("androidx.credentials.CredentialManager");
            Class<?> getCredReqBuilderClass = Class.forName("androidx.credentials.GetCredentialRequest$Builder");
            Class<?> getCredReqClass = Class.forName("androidx.credentials.GetCredentialRequest");
            Class<?> credOptionClass = Class.forName("androidx.credentials.CredentialOption");
            Class<?> googleIdOptionBuilderClass = Class.forName("com.google.android.libraries.identity.googleid.GetGoogleIdOption$Builder");
            Class<?> credCallbackClass = Class.forName("androidx.credentials.CredentialManagerCallback");

            // Build GetGoogleIdOption
            Object googleBuilder = googleIdOptionBuilderClass.getConstructor().newInstance();
            googleIdOptionBuilderClass.getMethod("setFilterByAuthorizedAccounts", boolean.class).invoke(googleBuilder, false);
            googleIdOptionBuilderClass.getMethod("setServerClientId", String.class).invoke(googleBuilder, webClientId);
            Object googleIdOption = googleIdOptionBuilderClass.getMethod("build").invoke(googleBuilder);

            // Build GetCredentialRequest
            Object reqBuilder = getCredReqBuilderClass.getConstructor().newInstance();
            getCredReqBuilderClass.getMethod("addCredentialOption", credOptionClass).invoke(reqBuilder, googleIdOption);
            Object request = getCredReqBuilderClass.getMethod("build").invoke(reqBuilder);

            // Create CredentialManager
            Method createMethod = credManagerClass.getMethod("create", Context.class);
            Object credManager = createMethod.invoke(null, activity);

            // Create CredentialManagerCallback proxy
            Object callbackProxy = Proxy.newProxyInstance(
                    credCallbackClass.getClassLoader(),
                    new Class<?>[] { credCallbackClass },
                    new InvocationHandler() {
                        @Override
                        public Object invoke(Object proxy, Method method, Object[] args) {
                            String name = method.getName();
                            if ("onResult".equals(name) && args != null && args.length > 0) {
                                handleCredentialResult(args[0], callback);
                            } else if ("onError".equals(name) && args != null && args.length > 0) {
                                handleCredentialError(args[0], callback);
                            }
                            return null;
                        }
                    });

            Executor executor = new Executor() {
                @Override
                public void execute(Runnable command) {
                    if (command != null) command.run();
                }
            };

            Method getCredAsync = credManagerClass.getMethod(
                    "getCredentialAsync",
                    Context.class,
                    getCredReqClass,
                    CancellationSignal.class,
                    Executor.class,
                    credCallbackClass);

            getCredAsync.invoke(credManager, activity, request, new CancellationSignal(), executor, callbackProxy);
        } catch (ClassNotFoundException cnf) {
            callback.onError("Google Sign-In Android libraries (androidx.credentials & googleid) are not yet added to mainTemplate.gradle.");
        } catch (Exception ex) {
            callback.onError("Google Sign-In failed to start: " + ex.getClass().getSimpleName());
        }
    }

    private static void handleCredentialResult(Object responseObj, SignInCallback callback) {
        try {
            Object credential = responseObj.getClass().getMethod("getCredential").invoke(responseObj);
            Object bundle = credential.getClass().getMethod("getData").invoke(credential);
            Class<?> tokenCredClass = Class.forName("com.google.android.libraries.identity.googleid.GoogleIdTokenCredential");
            Method createFrom = tokenCredClass.getMethod("createFrom", android.os.Bundle.class);
            Object googleTokenCred = createFrom.invoke(null, bundle);

            String idToken = (String) tokenCredClass.getMethod("getIdToken").invoke(googleTokenCred);
            String email = (String) tokenCredClass.getMethod("getId").invoke(googleTokenCred);
            callback.onSuccess(idToken != null ? idToken : "", email != null ? email : "");
        } catch (Exception ex) {
            callback.onError("Failed to parse Google ID Token credential.");
        }
    }

    private static void handleCredentialError(Object errObj, SignInCallback callback) {
        String className = errObj != null ? errObj.getClass().getSimpleName() : "";
        if (className.contains("Cancellation")) {
            callback.onCancelled("Google Sign-In was cancelled by user.");
        } else {
            String msg = errObj instanceof Throwable ? ((Throwable) errObj).getMessage() : "Google Sign-In failed.";
            callback.onError(msg != null ? msg : "Google Sign-In failed.");
        }
    }
}
