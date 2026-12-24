using UnityEngine;

namespace Core
{
    /// <summary>
    /// Global performance and frame pacing manager.
    /// Enables VSync (vSyncCount = 1) for tear-free PC rendering and sets a 60 FPS fallback
    /// targetFrameRate (Unity ignores targetFrameRate whenever vSyncCount &gt; 0).
    /// </summary>
    public static class PerformanceManager
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void InitializePerformanceSettings()
        {
            // Keep VSync active on Windows for tear-free presentation; targetFrameRate acts only as a fallback when VSync is disabled.
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;

            // Fixed physics step at 50 Hz (0.02s).
            Time.fixedDeltaTime = 0.02f;

            Debug.Log("[PerformanceManager] VSync=1 enabled (targetFrameRate=60 fallback if VSync disabled, fixedDeltaTime=0.02s).");
        }
    }
}
