using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Features.Vehicles.PureLogic;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;

namespace FarmBeware.Features.Vehicles.UI
{
    /// <summary>
    /// Lightweight procedural HUD for vehicle telemetry (Speedometer, Gear, Keybinds).
    /// Dynamically binds or builds a sleek driving interface with zero external prefab dependencies.
    /// </summary>
    [DisallowMultipleComponent]
    public class VehicleDrivingHUD : MonoBehaviour, ICutsceneSuppressibleHud
    {
        private static VehicleDrivingHUD _instance;
        public static VehicleDrivingHUD Instance => _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        private Canvas _hudCanvas;
        private CanvasGroup _canvasGroup;
        private TextMeshProUGUI _speedText;
        private TextMeshProUGUI _gearText;
        private TextMeshProUGUI _hintText;
        private Image _speedBarFill;

        private float _targetAlpha = 0f;
        private bool _isInitialized = false;
        private bool _isDrivingActive = false;
        public bool IsDrivingActive => _isDrivingActive;

        private ICutsceneService _subscribedCutsceneService;
        private int _lastKmh = -1;
        private VehicleDynamicsCore.GearState _lastGear = (VehicleDynamicsCore.GearState)(-1);

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                RuntimeUnityHelpers.SafeDestroy(gameObject);
                return;
            }
            _instance = this;

            EnsureHUDHierarchy();
            SnapHidden();
        }

        private void OnEnable()
        {
            EnsureHUDHierarchy();
            SubscribeCutsceneEvents();
            if (!ShouldBeVisible())
            {
                SnapHidden();
            }
        }

        private void OnDisable()
        {
            UnsubscribeCutsceneEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeCutsceneEvents();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void SubscribeCutsceneEvents()
        {
            if (ServiceLocator.TryResolve<ICutsceneService>(out var cutscene) && cutscene != null)
            {
                if (_subscribedCutsceneService != cutscene)
                {
                    if (_subscribedCutsceneService != null)
                    {
                        _subscribedCutsceneService.OnCutsceneStarted -= HandleCutsceneStarted;
                        _subscribedCutsceneService.OnCutsceneEnded -= HandleCutsceneEnded;
                    }
                    _subscribedCutsceneService = cutscene;
                    _subscribedCutsceneService.OnCutsceneStarted += HandleCutsceneStarted;
                    _subscribedCutsceneService.OnCutsceneEnded += HandleCutsceneEnded;
                }
            }

            if (FeaturesStoryline.Cutscenes.OpeningCutsceneController.HasInstance)
            {
                var opening = FeaturesStoryline.Cutscenes.OpeningCutsceneController.Instance;
                opening.OnCutsceneStarted -= HandleCutsceneStarted;
                opening.OnCutsceneStarted += HandleCutsceneStarted;
                opening.OnCutsceneEnded -= HandleCutsceneEnded;
                opening.OnCutsceneEnded += HandleCutsceneEnded;
            }

            if (FeaturesStoryline.Cutscenes.Night1CutsceneController.HasInstance)
            {
                var night1 = FeaturesStoryline.Cutscenes.Night1CutsceneController.Instance;
                night1.OnCutsceneStarted -= HandleCutsceneStarted;
                night1.OnCutsceneStarted += HandleCutsceneStarted;
                night1.OnCutsceneEnded -= HandleCutsceneEnded;
                night1.OnCutsceneEnded += HandleCutsceneEnded;
            }
        }

        private void UnsubscribeCutsceneEvents()
        {
            if (_subscribedCutsceneService != null)
            {
                _subscribedCutsceneService.OnCutsceneStarted -= HandleCutsceneStarted;
                _subscribedCutsceneService.OnCutsceneEnded -= HandleCutsceneEnded;
                _subscribedCutsceneService = null;
            }

            if (FeaturesStoryline.Cutscenes.OpeningCutsceneController.HasInstance)
            {
                var opening = FeaturesStoryline.Cutscenes.OpeningCutsceneController.Instance;
                opening.OnCutsceneStarted -= HandleCutsceneStarted;
                opening.OnCutsceneEnded -= HandleCutsceneEnded;
            }

            if (FeaturesStoryline.Cutscenes.Night1CutsceneController.HasInstance)
            {
                var night1 = FeaturesStoryline.Cutscenes.Night1CutsceneController.Instance;
                night1.OnCutsceneStarted -= HandleCutsceneStarted;
                night1.OnCutsceneEnded -= HandleCutsceneEnded;
            }
        }

        private void HandleCutsceneStarted()
        {
            SnapHidden();
        }

        private void HandleCutsceneEnded()
        {
            if (ShouldBeVisible())
            {
                Show();
            }
        }

        /// <summary>
        /// Inquires whether any cutscene is currently running across known providers.
        /// </summary>
        public bool IsCutsceneActive()
        {
            if (ServiceLocator.TryResolve<ICutsceneService>(out var cutscene) && cutscene != null)
            {
                if (cutscene.IsCutscenePlaying) return true;
            }
            if (FeaturesStoryline.Cutscenes.OpeningCutsceneController.HasInstance &&
                FeaturesStoryline.Cutscenes.OpeningCutsceneController.Instance.IsCutscenePlaying)
            {
                return true;
            }
            if (FeaturesStoryline.Cutscenes.Night1CutsceneController.HasInstance &&
                FeaturesStoryline.Cutscenes.Night1CutsceneController.Instance.IsCutscenePlaying)
            {
                return true;
            }
            if (FeaturesStoryline.StorylineManager.Instance != null &&
                FeaturesStoryline.StorylineManager.Instance.IsCutsceneActive())
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// True strictly when driving is active and no cutscene is currently executing.
        /// </summary>
        public bool ShouldBeVisible()
        {
            return _isDrivingActive && !IsCutsceneActive();
        }

        /// <summary>
        /// Immediately forces the HUD canvas and canvas group completely invisible with zero delay.
        /// </summary>
        public void SnapHidden()
        {
            _targetAlpha = 0f;
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
            }
            if (_hudCanvas != null)
            {
                _hudCanvas.enabled = false;
                if (_hudCanvas.gameObject.activeSelf)
                {
                    _hudCanvas.gameObject.SetActive(false);
                }
            }
        }

        private void Update()
        {
            if (_subscribedCutsceneService == null)
            {
                SubscribeCutsceneEvents();
            }

            if (!ShouldBeVisible())
            {
                if (_canvasGroup != null && _canvasGroup.alpha > 0f)
                {
                    SnapHidden();
                }
                else if (_hudCanvas != null && _hudCanvas.enabled)
                {
                    _hudCanvas.enabled = false;
                }
                return;
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, _targetAlpha, Time.deltaTime * 6f);
                bool shouldBeActive = _canvasGroup.alpha > 0.001f;
                if (_hudCanvas != null && _hudCanvas.enabled != shouldBeActive)
                {
                    _hudCanvas.enabled = shouldBeActive;
                }
            }
        }

        public void Show()
        {
            _isDrivingActive = true;
            EnsureHUDHierarchy();
            SubscribeCutsceneEvents();

            if (!ShouldBeVisible())
            {
                SnapHidden();
                return;
            }

            _targetAlpha = 1f;
            if (_hudCanvas != null)
            {
                if (!_hudCanvas.gameObject.activeSelf)
                {
                    _hudCanvas.gameObject.SetActive(true);
                }
                _hudCanvas.enabled = true;
            }
        }

        public void Hide()
        {
            _isDrivingActive = false;
            _targetAlpha = 0f;
        }

        public void SetDrivingActive(bool active)
        {
            _isDrivingActive = active;
            if (!active)
            {
                Hide();
            }
            else
            {
                Show();
            }
        }

        public void UpdateTelemetry(float speedMps, VehicleDynamicsCore.GearState gear)
        {
            if (!ShouldBeVisible()) return;

            if (!_isInitialized) EnsureHUDHierarchy();
            if (_hudCanvas == null || !_hudCanvas.enabled) return;

            float kmh = Mathf.Abs(speedMps) * 3.6f;
            int roundedKmh = Mathf.RoundToInt(kmh);

            if (_speedText != null && roundedKmh != _lastKmh)
            {
                _lastKmh = roundedKmh;
                _speedText.text = $"{roundedKmh} <size=16>KM/H</size>";
            }

            if (_speedBarFill != null)
            {
                _speedBarFill.fillAmount = Mathf.Clamp01(kmh / 80f);
            }

            if (_gearText != null && gear != _lastGear)
            {
                _lastGear = gear;
                switch (gear)
                {
                    case VehicleDynamicsCore.GearState.Reverse:
                        _gearText.text = "<color=#FF5555>[R]</color>";
                        break;
                    case VehicleDynamicsCore.GearState.Park:
                        _gearText.text = "<color=#EEDD88>[P]</color>";
                        break;
                    default:
                        _gearText.text = "<color=#55FF77>[D]</color>";
                        break;
                }
            }
        }

        private void EnsureHUDHierarchy()
        {
            if (_isInitialized && _hudCanvas != null) return;

            // Search for existing canvas even if inactive, and eliminate any duplicates
            var allCanvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allCanvases.Length; i++)
            {
                if (allCanvases[i] != null && allCanvases[i].gameObject.name == "VehicleDrivingCanvas")
                {
                    if (_hudCanvas == null)
                    {
                        _hudCanvas = allCanvases[i];
                    }
                    else if (allCanvases[i] != _hudCanvas)
                        RuntimeUnityHelpers.SafeDestroy(allCanvases[i].gameObject);
                }
            }

            GameObject canvasGo = _hudCanvas != null ? _hudCanvas.gameObject : new GameObject("VehicleDrivingCanvas");
            var uiRoot = GameObject.Find("_UI");
            if (uiRoot != null && canvasGo.transform.parent == null)
                canvasGo.transform.SetParent(uiRoot.transform, false);

            _hudCanvas = canvasGo.GetComponent<Canvas>();
            if (_hudCanvas == null)
            {
                _hudCanvas = canvasGo.AddComponent<Canvas>();
                _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _hudCanvas.sortingOrder = 95;
            }
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
            }

            _canvasGroup = ProceduralUIFactory.EnsureCanvasGroup(canvasGo);
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;
            _targetAlpha = 0f;

            var panelTransform = canvasGo.transform.Find("DrivingPanel");
            GameObject panelGo = panelTransform != null
                ? panelTransform.gameObject
                : ProceduralUIFactory.CreatePanel("DrivingPanel", canvasGo.transform,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Color(0.08f, 0.10f, 0.12f, 0.85f));
            if (panelTransform == null)
                ProceduralUIFactory.SetAnchoredRect(panelGo.GetComponent<RectTransform>(),
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(280f, 130f));

            _gearText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(panelGo.transform, "GearText");
            if (_gearText == null)
                _gearText = ProceduralUIFactory.CreateLabelOffset("GearText", panelGo.transform,
                    new Vector2(0f, 0.5f), new Vector2(0.35f, 1f), 12f, 0f, 0f, 8f,
                    "<color=#EEDD88>[P]</color>", 36f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

            _speedText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(panelGo.transform, "SpeedText");
            if (_speedText == null)
                _speedText = ProceduralUIFactory.CreateLabelOffset("SpeedText", panelGo.transform,
                    new Vector2(0.35f, 0.5f), new Vector2(1f, 1f), 0f, 0f, 16f, 8f,
                    "0 <size=16>KM/H</size>", 32f, Color.white, TextAlignmentOptions.Right, FontStyles.Bold);

            var barTrackTransform = panelGo.transform.Find("SpeedBarTrack");
            if (barTrackTransform == null)
            {
                var trackGo = ProceduralUIFactory.CreatePanel("SpeedBarTrack", panelGo.transform,
                    new Vector2(0f, 0.42f), new Vector2(1f, 0.48f), new Color(0.2f, 0.25f, 0.3f, 0.8f));
                var trackRt = trackGo.GetComponent<RectTransform>();
                trackRt.offsetMin = new Vector2(16f, 0f);
                trackRt.offsetMax = new Vector2(-16f, 0f);

                _speedBarFill = ProceduralUIFactory.CreateImage("SpeedBarFill", trackGo.transform, Vector2.zero, Vector2.one, raycastTarget: false);
                _speedBarFill.color = new Color(0.3f, 0.85f, 1.0f, 0.95f);
                _speedBarFill.type = Image.Type.Filled;
                _speedBarFill.fillMethod = Image.FillMethod.Horizontal;
                _speedBarFill.fillOrigin = 0;
                _speedBarFill.fillAmount = 0f;
            }
            else
            {
                _speedBarFill = ProceduralUIFactory.FindChildComponent<Image>(barTrackTransform, "SpeedBarFill");
            }

            _hintText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(panelGo.transform, "HintText");
            if (_hintText == null)
                _hintText = ProceduralUIFactory.CreateLabelOffset("HintText", panelGo.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0.40f), 12f, 6f, 12f, 0f,
                    "<b>[W/S]</b> Drive  <b>[A/D]</b> Steer  <b>[SPACE]</b> Drift\n<b>[L]</b> Lights  <b>[H]</b> Horn  <b>[E]</b> Exit",
                    12f, new Color(0.75f, 0.82f, 0.88f, 0.9f), TextAlignmentOptions.Center);

            _hudCanvas.enabled = false;
            if (_hudCanvas.gameObject.activeSelf)
            {
                _hudCanvas.gameObject.SetActive(false);
            }
            _isInitialized = true;
        }
    }
}
