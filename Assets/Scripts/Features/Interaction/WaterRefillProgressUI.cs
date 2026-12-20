using TMPro;
using UnityEngine;
using FeaturesCommon.UI;

namespace FeaturesInteraction
{
    /// <summary>
    /// Screen-Space projected radial progress indicator for Kitchen Sink and Garden Well refills.
    /// </summary>
    [DisallowMultipleComponent]
    public class WaterRefillProgressUI : WorldSpaceProgressBarUI
    {
        [SerializeField] private Color readyColor = new Color(0.15f, 0.92f, 0.45f, 1.0f);

        private TextMeshProUGUI headerText;
        private static Transform screenIndicatorContainer;
        private bool isActiveState;
        private bool isReady;

        public WaterRefillProgressUI()
        {
            ringBgColor = new Color(0.05f, 0.08f, 0.14f, 0.92f);
            progressColor = new Color(0.22f, 0.74f, 1.0f, 1.0f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticContainer() => screenIndicatorContainer = null;

        protected override bool IsIndicatorActive => isActiveState;
        protected override float ScreenEdgeMargin => 80f;
        protected override string IndicatorPrefix => "WaterRefillUI";
        protected override Color OuterBorderColor => new Color(0.12f, 0.28f, 0.45f, 0.85f);
        protected override bool ShouldSuppressExtra() =>
            InventoryManagerUI.Instance != null && InventoryManagerUI.Instance.IsAnyInventoryUIRelatedOpen();
        protected override Transform ResolveIndicatorContainer() =>
            ResolveOrCreateOverlayContainer(ref screenIndicatorContainer, "WaterRefillContainer", "WaterRefillHUD_Canvas");

        protected override void BuildAdditionalElements(GameObject root)
        {
            headerText = ProceduralUIFactory.CreateLabel("HeaderLabel", root.transform,
                new Vector2(0f, 0.60f), new Vector2(1f, 0.92f), string.Empty, 11f,
                new Color(0.6f, 0.9f, 1f, 0.9f), TextAlignmentOptions.Center, FontStyles.Bold, raycastTarget: false);
            headerText.enableAutoSizing = true;
            headerText.fontSizeMin = 8f;
            headerText.fontSizeMax = 11f;
        }

        protected override void Awake()
        {
            base.Awake();
            if (timerText != null)
            {
                RectTransform rt = timerText.rectTransform;
                rt.anchorMin = new Vector2(0f, 0.10f);
                rt.anchorMax = new Vector2(1f, 0.65f);
                timerText.fontSize = 18f;
            }
        }

        public void UpdateRefillState(bool active, float progress01, float remainingSeconds, bool isReadyToCollect = false, string customTitle = null)
        {
            if (!active && !isReadyToCollect)
            {
                isActiveState = false;
                SetVisible(false);
                return;
            }

            isActiveState = true;
            isReady = isReadyToCollect;

            if (radialFillImage != null)
            {
                radialFillImage.fillAmount = isReady ? 1f : Mathf.Clamp01(progress01);
                radialFillImage.color = isReady ? readyColor : progressColor;
            }

            if (headerText != null)
                headerText.text = !string.IsNullOrEmpty(customTitle) ? customTitle : (isReady ? "FULL" : "WATER");

            if (timerText != null)
            {
                timerText.text = isReady ? "100%" : $"{Mathf.Max(0, Mathf.CeilToInt(remainingSeconds))}s";
                timerText.color = isReady ? readyColor : Color.white;
            }
        }
    }
}
