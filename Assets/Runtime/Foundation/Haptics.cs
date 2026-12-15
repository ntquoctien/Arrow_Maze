using UnityEngine;

namespace ArrowMaze.Foundation
{
    // Short vibration through the Android system service. Does nothing in the Editor.
    public static class Haptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject vibrator;
        private static bool ready;
#endif

        // Amplitude runs 1 to 255. Phones without amplitude control use their default strength.
        public static void Vibrate(int milliseconds, int amplitude)
        {
            if (!GameSettings.IsOn(SettingKind.Vibration)) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!ready)
                {
                    ready = true;
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    var service = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    if (service != null && service.Call<bool>("hasVibrator")) vibrator = service;
                }
                if (vibrator == null) return;
                // VibrationEffect needs API 26, which is the project's minimum.
                using var effects = new AndroidJavaClass("android.os.VibrationEffect");
                using var effect = effects.CallStatic<AndroidJavaObject>("createOneShot", (long)milliseconds, amplitude);
                vibrator.Call("vibrate", effect);
            }
            catch (AndroidJavaException e)
            {
                vibrator = null;
                Debug.LogWarning("Vibration is unavailable: " + e.Message);
                // Also the reference that makes Unity add the VIBRATE permission to the manifest.
                Handheld.Vibrate();
            }
#endif
        }
    }
}
