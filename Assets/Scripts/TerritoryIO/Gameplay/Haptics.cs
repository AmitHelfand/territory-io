using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// Phone vibration with a length and a strength.
    /// Android: uses the phone's own vibrator, so the strength (0 to 1) really changes how strong it feels
    /// (Android 8 and newer; older phones only change the length).
    /// iPhone: Unity can only do one fixed buzz, so only the long buzzes (kill, death) are played there.
    /// PC / Editor: does nothing.
    /// </summary>
    public static class Haptics
    {
        /// <summary>Player's choice (Settings > Vibration). Set by GameManager.</summary>
        public static bool Enabled = true;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject vibrator;
        private static AndroidJavaClass effectClass;
        private static int sdk;
        private static bool ready, failed;

        private static bool Init()
        {
            if (ready) return true;
            if (failed) return false;
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION")) sdk = version.GetStatic<int>("SDK_INT");
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (sdk >= 26) effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                ready = vibrator != null;
                failed = !ready;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Territory.io vibration not available: " + e.Message);
                failed = true;
            }
            return ready;
        }
#endif

        /// <summary>Vibrates for ms milliseconds at strength 0 to 1. "Long" buzzes also play on iPhone.</summary>
        public static void Vibrate(int ms, float strength, bool longBuzz = false)
        {
            if (!Enabled || ms <= 0 || strength <= 0f) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Init()) return;
            try
            {
                if (sdk >= 26)
                {
                    int amplitude = Mathf.Clamp(Mathf.RoundToInt(strength * 255f), 1, 255);
                    using (AndroidJavaObject effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", (long)ms, amplitude))
                        vibrator.Call("vibrate", effect);
                }
                else vibrator.Call("vibrate", (long)ms);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Territory.io vibration failed: " + e.Message);
                failed = true;
                ready = false;
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (longBuzz) Handheld.Vibrate();
#endif
        }

        /// <summary>
        /// Never called. Unity adds the Android VIBRATE permission only when it sees Handheld.Vibrate in the code,
        /// so this line is what gives the game permission to vibrate.
        /// </summary>
        private static void PermissionHint()
        {
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }
    }
}
