using System.Runtime.InteropServices;
using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Steer by rotating the phone like a steering wheel. Reads the phone's motion sensor through the browser
    /// (Plugins/WebGL/Overcharge.jslib). About 25 degrees of tilt gives full lock; a small dead zone keeps the kart
    /// straight when the phone is held level. Can be switched off with the TILT button (saved).
    /// </summary>
    public static class TiltSteering
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OC_TiltStart();
        [DllImport("__Internal")] static extern float OC_TiltValue();
        [DllImport("__Internal")] static extern int OC_TiltAvailable();
#endif
        const float FullLock = 4.2f;   // m/s^2 sideways (about 25 degrees of tilt)
        const float DeadZone = 0.07f;
        static bool started;
        static float smoothed;

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt("oc_tilt", 1) == 1;
            set { PlayerPrefs.SetInt("oc_tilt", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static void Start()
        {
            if (started) return;
            started = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            OC_TiltStart();
#endif
        }

        public static bool Available
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return OC_TiltAvailable() == 1;
#else
                return false;
#endif
            }
        }

        /// <summary>Steering from tilt, -1 (left) .. 1 (right). 0 when off or no sensor.</summary>
        public static float Steer()
        {
            if (!Enabled || !Available) return 0f;
#if UNITY_WEBGL && !UNITY_EDITOR
            float raw = Mathf.Clamp(OC_TiltValue() / FullLock, -1f, 1f);
#else
            float raw = 0f;
#endif
            float v = Mathf.Abs(raw) < DeadZone ? 0f : Mathf.Sign(raw) * (Mathf.Abs(raw) - DeadZone) / (1f - DeadZone);
            smoothed = Mathf.Lerp(smoothed, v, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime)); // remove sensor jitter
            return smoothed;
        }
    }
}
