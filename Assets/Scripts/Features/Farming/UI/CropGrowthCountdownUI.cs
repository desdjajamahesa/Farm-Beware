using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;

namespace FeaturesFarming
{
    /// <summary>
    /// Screen-Space projected countdown ring for growing farmland crops (PlantedWatered).
    /// </summary>
    public class CropGrowthCountdownUI : WorldSpaceProgressBarUI
    {
        private static Transform screenIndicatorContainer;
        private bool isGrowing;
        private int _lastDisplayedSec = -1;
        public int LastDisplayedSeconds => _lastDisplayedSec;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticContainer() => screenIndicatorContainer = null;

        protected override bool IsIndicatorActive => isGrowing;
        protected override float ScreenEdgeMargin => 60f;
        protected override string IndicatorPrefix => "CropCountdown";
        protected override Color OuterBorderColor => new Color(0.18f, 0.24f, 0.33f, 0.85f);
        protected override bool ShouldSuppressExtra() => ShouldSuppressCropSpecific();
        protected override Transform ResolveIndicatorContainer() =>
            ResolveOrCreateOverlayContainer(ref screenIndicatorContainer, "CropCountdownContainer", "CropHUD_ScreenCanvas");

        /// <summary>
        /// Returns true if any modal window, pause state, or night phase hides crop growth timers.
        /// </summary>
        public static bool ShouldSuppressIndicators() => ShouldSuppressCommon() || ShouldSuppressCropSpecific();

        private static bool ShouldSuppressCropSpecific()
        {
            if (InventoryManagerUI.Instance != null && InventoryManagerUI.Instance.IsAnyInventoryUIRelatedOpen())
                return true;

            if (FeaturesTime.DayNightTimeManager.Instance != null &&
                (FeaturesTime.DayNightTimeManager.Instance.CurrentHour >= 18f || FeaturesTime.DayNightTimeManager.Instance.CurrentHour < 5f))
                return true;

            if (TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night)
                return true;

            return RuntimeUnityHelpers.ResolveIsNight();
        }

        public void UpdateTileState(TileState state, float growthProgress, float remainingSeconds, string seedName)
        {
            if (state != TileState.PlantedWatered || growthProgress >= 1f || string.IsNullOrEmpty(seedName))
            {
                isGrowing = false;
                _lastDisplayedSec = -1;
                SetVisible(false);
                return;
            }

            isGrowing = true;
            if (radialFillImage != null) radialFillImage.fillAmount = Mathf.Clamp01(growthProgress);

            if (timerText == null) return;
            int totalSec = Mathf.Max(0, Mathf.CeilToInt(remainingSeconds));
            if (totalSec == _lastDisplayedSec) return;

            _lastDisplayedSec = totalSec;
            timerText.text = totalSec >= 60 ? $"{totalSec / 60}:{totalSec % 60:D2}" : $"{totalSec}s";
        }
    }
}
