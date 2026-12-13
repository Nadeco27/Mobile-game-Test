using UnityEngine;

namespace StudioClock.Core
{
    /// <summary>
    /// Phone frame budget lives here so no scene object has to own it. VSync stays off because
    /// mobile compositors already throttle; capping at 60 keeps heat and battery predictable.
    /// </summary>
    public static class MobileRuntimeConfig
    {
        public const int TargetFrameRate = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetFrameRate;
        }
    }
}
