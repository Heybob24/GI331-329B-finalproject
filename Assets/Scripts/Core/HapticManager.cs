using System;
using UnityEngine;

namespace DreamDungeon
{
    /// <summary>
    /// Lightweight mobile haptic/vibration controller.
    /// Safe no-op in Unity Editor / Desktop; uses Android Vibrator/VibrationEffect (API 26+) on Android devices.
    /// Persists user preference via PlayerPrefs ("DD_Setting_Vibration").
    /// </summary>
    public static class HapticManager
    {
        public const string PrefVibrationEnabled = "DD_Setting_Vibration";

        private static bool initialized;
        private static bool isEnabled = true;
        private static float lastHapticRealtime = -10f;
        private const float MinIntervalSeconds = 0.035f;

        public static event Action<bool> VibrationSettingChanged;

        public static bool IsEnabled
        {
            get
            {
                EnsureLoaded();
                return isEnabled;
            }
        }

        public static void SetEnabled(bool enabled)
        {
            EnsureLoaded();
            isEnabled = enabled;
            PlayerPrefs.SetInt(PrefVibrationEnabled, enabled ? 1 : 0);
            PlayerPrefs.Save();
            VibrationSettingChanged?.Invoke(isEnabled);
        }

        public static bool Toggle()
        {
            SetEnabled(!IsEnabled);
            if (isEnabled) TriggerLight();
            return isEnabled;
        }

        public static void TriggerLight() => TriggerMilliseconds(15, 70);
        public static void TriggerMedium() => TriggerMilliseconds(32, 140);
        public static void TriggerHeavy() => TriggerMilliseconds(65, 220);

        private static void EnsureLoaded()
        {
            if (initialized) return;
            initialized = true;
            isEnabled = PlayerPrefs.GetInt(PrefVibrationEnabled, 1) == 1;
        }

        private static void TriggerMilliseconds(long durationMs, int amplitude)
        {
            EnsureLoaded();
            if (!isEnabled) return;

            float now = Time.unscaledTime;
            if (now - lastHapticRealtime < MinIntervalSeconds) return;
            lastHapticRealtime = now;

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null) return;
                    using (AndroidJavaObject vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                    {
                        if (vibrator == null || !vibrator.Call<bool>("hasVibrator")) return;

                        using (AndroidJavaClass version = new AndroidJavaClass("android.os.Build$VERSION"))
                        {
                            int sdkInt = version.GetStatic<int>("SDK_INT");
                            if (sdkInt >= 26)
                            {
                                using (AndroidJavaClass effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                                using (AndroidJavaObject effect = effectClass.CallStatic<AndroidJavaObject>(
                                    "createOneShot", durationMs, Mathf.Clamp(amplitude, 1, 255)))
                                {
                                    if (effect != null)
                                    {
                                        vibrator.Call("vibrate", effect);
                                        return;
                                    }
                                }
                            }
                        }

                        vibrator.Call("vibrate", durationMs);
                    }
                }
            }
            catch (Exception)
            {
                // Safely ignore on devices without vibration support or missing permission
            }
#endif
        }
    }
}
