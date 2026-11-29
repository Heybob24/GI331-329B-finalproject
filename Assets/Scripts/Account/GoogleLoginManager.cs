using System;
using System.Threading.Tasks;
using UnityEngine;

namespace DreamDungeon
{
    public struct GoogleCredentialResult
    {
        public bool Success;
        public AuthErrorCode ErrorCode;
        public string IdToken;
        public string Email;
        public string Message;
    }

    public sealed class GoogleLoginManager : MonoBehaviour
    {
        public static GoogleLoginManager Instance { get; private set; }

        [Header("Android Google Sign-In Configuration (Fill in Unity Inspector / Dashboard)")]
        [Tooltip("Web Client ID from Google Cloud Console (OAuth 2.0) — do NOT hardcode secrets in source control.")]
        [SerializeField] private string googleWebClientId = "";

        public string GoogleWebClientId => googleWebClientId;
        public bool IsConfigured => !string.IsNullOrWhiteSpace(googleWebClientId);

        /// <summary>
        /// Optional external delegate allowing an external Android Google Sign-In SDK bridge
        /// (e.g., Google Play Games / Google Identity Services plugin) or automated tests
        /// to supply a real Google OAuth ID Token without modifying this manager.
        /// </summary>
        public Func<Task<GoogleCredentialResult>> CustomGoogleTokenProvider { get; set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void SetGoogleWebClientId(string webClientId)
        {
            googleWebClientId = webClientId != null ? webClientId.Trim() : string.Empty;
        }

        public async Task<GoogleCredentialResult> RequestGoogleIdTokenAsync()
        {
            // 1. External SDK bridge / explicit provider (never mock-generated here)
            if (CustomGoogleTokenProvider != null)
            {
                return await CustomGoogleTokenProvider.Invoke();
            }

            // 2. Native Android Google Sign-In Bridge (Credential Manager / Google Identity Services)
#if UNITY_ANDROID && !UNITY_EDITOR
            if (string.IsNullOrWhiteSpace(googleWebClientId))
            {
                return new GoogleCredentialResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.AuthenticationFailed,
                    Message = "Google Web Client ID is not configured in GoogleLoginManager Inspector."
                };
            }

            return await RequestNativeAndroidGoogleIdTokenAsync(googleWebClientId);
#else
            // Unity Editor / Desktop: never fabricate a mock Google ID token
            await Task.Yield();
            return new GoogleCredentialResult
            {
                Success = false,
                ErrorCode = AuthErrorCode.AuthenticationFailed,
                Message = "Google Sign-In requires an Android device with Google Play Services and a configured Google Web Client ID. Use Guest Login in Unity Editor."
            };
#endif
        }

        public async Task<AuthOperationResult> SignInWithGoogleAsync()
        {
            GoogleCredentialResult cred = await RequestGoogleIdTokenAsync();
            if (!cred.Success)
            {
                return new AuthOperationResult
                {
                    Success = false,
                    ErrorCode = cred.ErrorCode,
                    Message = cred.Message
                };
            }

            AuthenticationManager auth = AuthenticationManager.Instance ?? FindAnyObjectByType<AuthenticationManager>();
            if (auth == null)
            {
                auth = gameObject.GetComponent<AuthenticationManager>() ?? gameObject.AddComponent<AuthenticationManager>();
            }

            // Never log cred.IdToken or store it in PlayerPrefs
            return await auth.SignInWithGoogleIdTokenAsync(cred.IdToken, cred.Email);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private sealed class AndroidGoogleSignInCallback : AndroidJavaProxy
        {
            private readonly TaskCompletionSource<GoogleCredentialResult> tcs;

            public AndroidGoogleSignInCallback(TaskCompletionSource<GoogleCredentialResult> completionSource)
                : base("com.dreamdungeon.auth.DreamDungeonGoogleSignInBridge$SignInCallback")
            {
                tcs = completionSource;
            }

            public void onSuccess(string idToken, string email)
            {
                tcs.TrySetResult(new GoogleCredentialResult
                {
                    Success = !string.IsNullOrWhiteSpace(idToken),
                    ErrorCode = string.IsNullOrWhiteSpace(idToken) ? AuthErrorCode.AuthenticationFailed : AuthErrorCode.None,
                    IdToken = idToken ?? string.Empty,
                    Email = email ?? string.Empty,
                    Message = string.IsNullOrWhiteSpace(idToken) ? "Google Sign-In returned an empty token." : "Google Sign-In succeeded."
                });
            }

            public void onCancelled(string reason)
            {
                tcs.TrySetResult(new GoogleCredentialResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.GoogleSignInCancelled,
                    Message = string.IsNullOrWhiteSpace(reason) ? "Google Sign-In was cancelled." : reason
                });
            }

            public void onError(string errorMessage)
            {
                tcs.TrySetResult(new GoogleCredentialResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.AuthenticationFailed,
                    Message = string.IsNullOrWhiteSpace(errorMessage) ? "Google Sign-In failed on Android." : errorMessage
                });
            }
        }

        private static async Task<GoogleCredentialResult> RequestNativeAndroidGoogleIdTokenAsync(string webClientId)
        {
            var tcs = new TaskCompletionSource<GoogleCredentialResult>();
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("com.dreamdungeon.auth.DreamDungeonGoogleSignInBridge"))
                {
                    var callback = new AndroidGoogleSignInCallback(tcs);
                    bridge.CallStatic("signInWithGoogle", activity, webClientId, callback);
                }
            }
            catch (Exception ex)
            {
                tcs.TrySetResult(new GoogleCredentialResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.AuthenticationFailed,
                    Message = $"Android Google Sign-In bridge unavailable: {ex.Message}"
                });
            }

            return await tcs.Task;
        }
#endif
    }
}
