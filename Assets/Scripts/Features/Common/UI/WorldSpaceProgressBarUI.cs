using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FarmBeware.Core.Runtime;

namespace FeaturesCommon.UI
{
    /// <summary>
    /// Shared Screen-Space projected radial progress indicator base for world objects
    /// (crops, kitchen sink, garden well).
    /// </summary>
    public abstract class WorldSpaceProgressBarUI : MonoBehaviour
    {
        [Header("Offset")]
        [SerializeField] protected Vector3 heightOffset = new Vector3(0f, 1.4f, 0f);

        [Header("Colors")]
        [SerializeField] protected Color ringBgColor = new Color(0.05f, 0.07f, 0.11f, 0.92f);
        [SerializeField] protected Color progressColor = new Color(0.05f, 0.92f, 0.65f, 1f);

        protected GameObject indicatorGO;
        protected RectTransform indicatorRect;
        protected Image backgroundImage;
        protected Image radialFillImage;
        protected TextMeshProUGUI timerText;

        private Camera cachedCamera;
        private static Sprite cachedCircleSprite;
        private static Sprite cachedRingSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticSprites()
        {
            cachedCircleSprite = null;
            cachedRingSprite = null;
        }

        protected abstract bool IsIndicatorActive { get; }
        protected abstract float ScreenEdgeMargin { get; }
        protected abstract string IndicatorPrefix { get; }
        protected abstract Color OuterBorderColor { get; }
        protected abstract Transform ResolveIndicatorContainer();
        protected virtual bool ShouldSuppressExtra() => false;
        protected virtual void BuildAdditionalElements(GameObject root) { }

        protected virtual void Awake()
        {
            if (cachedCircleSprite == null) cachedCircleSprite = ProceduralUIAssetCache.GetCircleSprite();
            if (cachedRingSprite == null) cachedRingSprite = ProceduralUIAssetCache.GetRingSprite();
            BuildScreenUI();
            SetVisible(false);
        }

        protected virtual void OnDisable() => SetVisible(false);

        protected virtual void OnDestroy()
        {
            if (indicatorGO != null)
            {
                RuntimeUnityHelpers.SafeDestroy(indicatorGO);
                indicatorGO = null;
            }
        }

        private Camera GetPlayerCamera()
        {
            if (cachedCamera != null && cachedCamera.isActiveAndEnabled) return cachedCamera;
            if (ServiceLocator.TryResolve(out ICameraService camService) && camService != null && camService.MainCamera != null)
                cachedCamera = camService.MainCamera;
            else if (CameraCacheUtility.Main != null)
                cachedCamera = CameraCacheUtility.Main;
            else
                cachedCamera = FindFirstObjectByType<Camera>();
            return cachedCamera;
        }

        protected static bool ShouldSuppressCommon()
        {
            if (ServiceLocator.TryResolve(out IPlayerContext ctx) && ctx != null && ctx.IsInputLocked) return true;
            return UIModalHelper.IsSaveUIOpen || Time.timeScale <= 0f;
        }

        private void LateUpdate()
        {
            if (indicatorGO == null) return;
            if (!IsIndicatorActive || ShouldSuppressCommon() || ShouldSuppressExtra())
            {
                SetVisible(false);
                return;
            }

            Camera cam = GetPlayerCamera();
            if (cam == null) return;

            Vector3 screenPos = cam.WorldToScreenPoint(transform.position + heightOffset);
            float margin = ScreenEdgeMargin;
            bool onScreen = screenPos.z > 0f &&
                            screenPos.x >= -margin && screenPos.x <= Screen.width + margin &&
                            screenPos.y >= -margin && screenPos.y <= Screen.height + margin;
            if (onScreen)
            {
                indicatorRect.position = new Vector3(screenPos.x, screenPos.y, 0f);
                SetVisible(true);
            }
            else
            {
                SetVisible(false);
            }
        }

        public void SetVisible(bool visible)
        {
            if (indicatorGO != null && indicatorGO.activeSelf != visible)
                indicatorGO.SetActive(visible);
        }

        protected bool HasTimerText => timerText != null;

        protected void SetTimerText(string value)
        {
            if (timerText != null)
                timerText.text = value;
        }

        private void BuildScreenUI()
        {
            Transform parentContainer = ResolveIndicatorContainer();
            if (parentContainer == null) return;

            if (indicatorGO != null)
            {
                RuntimeUnityHelpers.SafeDestroy(indicatorGO);
                indicatorGO = null;
            }

            Vector2 center = new Vector2(0.5f, 0.5f);
            indicatorGO = ProceduralUIFactory.CreateContainer($"{IndicatorPrefix}_{gameObject.name}", parentContainer, center, center);
            indicatorRect = indicatorGO.GetComponent<RectTransform>();
            ProceduralUIFactory.SetAnchoredRect(indicatorRect, center, center, center, Vector2.zero, new Vector2(68f, 68f));

            var obImg = ProceduralUIFactory.CreateImage("OuterBorder", indicatorGO.transform, Vector2.zero, Vector2.one, raycastTarget: false);
            obImg.sprite = cachedCircleSprite;
            obImg.color = OuterBorderColor;

            backgroundImage = ProceduralUIFactory.CreateImage("BgDisk", indicatorGO.transform, Vector2.zero, Vector2.one, raycastTarget: false);
            backgroundImage.rectTransform.sizeDelta = new Vector2(-4f, -4f);
            backgroundImage.sprite = cachedCircleSprite;
            backgroundImage.color = ringBgColor;

            radialFillImage = ProceduralUIFactory.CreateImage("RadialRing", indicatorGO.transform, Vector2.zero, Vector2.one, raycastTarget: false);
            radialFillImage.rectTransform.sizeDelta = new Vector2(-6f, -6f);
            radialFillImage.sprite = cachedRingSprite;
            radialFillImage.type = Image.Type.Filled;
            radialFillImage.fillMethod = Image.FillMethod.Radial360;
            radialFillImage.fillOrigin = (int)Image.Origin360.Top;
            radialFillImage.fillClockwise = true;
            radialFillImage.fillAmount = 0f;
            radialFillImage.color = progressColor;

            BuildAdditionalElements(indicatorGO);

            timerText = ProceduralUIFactory.CreateLabel("TimerText", indicatorGO.transform, Vector2.zero, Vector2.one,
                string.Empty, 20f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, raycastTarget: false, wordWrap: false);
            timerText.outlineColor = new Color32(0, 0, 0, 220);
            timerText.outlineWidth = 0.25f;

            indicatorGO.SetActive(false);
        }

        protected static Transform ResolveOrCreateOverlayContainer(
            ref Transform cachedContainer, string containerName, string fallbackCanvasName)
        {
            if (cachedContainer != null) return cachedContainer;

            GameObject existingContainer = GameObject.Find(containerName);
            if (existingContainer != null)
            {
                existingContainer.transform.SetAsFirstSibling();
                if (existingContainer.TryGetComponent(out Canvas ec)) ec.overrideSorting = false;
                cachedContainer = existingContainer.transform;
                return cachedContainer;
            }

            Canvas screenCanvas = CanvasHelper.ResolveMainUICanvas();
            if (screenCanvas == null)
            {
                var canvasGO = new GameObject(fallbackCanvasName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                screenCanvas = canvasGO.GetComponent<Canvas>();
                screenCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                screenCanvas.sortingOrder = 0;
                var scaler = canvasGO.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
            }

            var containerGO = new GameObject(containerName, typeof(RectTransform), typeof(Canvas));
            containerGO.transform.SetParent(screenCanvas.transform, false);
            containerGO.transform.SetAsFirstSibling();
            ProceduralUIFactory.StretchFull(containerGO.GetComponent<RectTransform>());
            containerGO.GetComponent<Canvas>().overrideSorting = false;

            cachedContainer = containerGO.transform;
            return cachedContainer;
        }
    }
}
