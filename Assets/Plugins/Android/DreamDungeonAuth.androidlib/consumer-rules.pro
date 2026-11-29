# Keep DreamDungeonAuth classes and callback interfaces (invoked via Unity AndroidJavaClass / AndroidJavaProxy)
-keep class com.dreamdungeon.auth.** { *; }
-keep interface com.dreamdungeon.auth.** { *; }
-keepattributes InnerClasses, EnclosingMethod

# Optional Credential Manager / Google Identity libraries loaded via reflection
-dontwarn androidx.credentials.**
-dontwarn com.google.android.libraries.identity.googleid.**
