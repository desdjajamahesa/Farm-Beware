using System;
using FarmBeware.Core.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using FeaturesCommon.UI;
using FeaturesStoryline.Core;

namespace FeaturesStoryline.Cutscenes
{
    /// <summary>
    /// Procedural uGUI presentation adapter for the Day 0 Night-Drive Vignette.
    /// Features two-voice typography with contrast scrims, Zero-GC TMP_Text.maxVisibleCharacters
    /// progression, greybox Stage 1 keepsake choice panel, and Zero-GC Keyboard/Gamepad glyph swap.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OpeningVignetteOverlayUI : MonoBehaviour
    {
        private const string KbContinuePrompt = "[SPACE / CLICK] Continue";
        private const string GpContinuePrompt = "[A] Continue";
        private const string KbSkipPrompt = "[ESC] / HOLD [TAB] TO SKIP";
        private const string GpSkipPrompt = "HOLD [START] TO SKIP";
        private const string KbConfirmPrompt = "[SPACE / CLICK] Pocket Item   |   [BACKSPACE / RMB] Back";
        private const string GpConfirmPrompt = "[A] Pocket Item   |   [B] Back";
        private const string KbSelectPrompt = "[A / D  or  1-3] Select   |   [SPACE / CLICK] Inspect";
        private const string GpSelectPrompt = "[D-PAD / L-STICK] Select   |   [A] Inspect";

        private static readonly Color ScrimObsidian = new Color(0.02f, 0.03f, 0.05f, 0.68f);
        private static readonly Color PrimaryIvory = new Color(0.97f, 0.96f, 0.92f, 1f);
        private static readonly Color MarginAmber = new Color(0.90f, 0.77f, 0.53f, 1f);
        private static readonly Color MarginLabelGold = new Color(0.85f, 0.64f, 0.26f, 1f);
        private static readonly Color CardBgNormal = new Color(0.08f, 0.09f, 0.13f, 0.88f);
        private static readonly Color CardBgSelected = new Color(0.24f, 0.19f, 0.10f, 0.95f);

        private Canvas _targetCanvas;
        private GameObject _overlayRoot;
        private GameObject _primaryScrimObj;
        private TextMeshProUGUI _primaryVoiceText;
        private GameObject _sideMarginRoot;
        private TextMeshProUGUI _sideAttributionText;
        private TextMeshProUGUI _sideQuoteText;

        private GameObject _choiceRoot;
        private GameObject _choiceSelectGroup;
        private GameObject _choiceConfirmGroup;
        private readonly Button[] _choiceButtons = new Button[3];
        private readonly Image[] _choiceBgImages = new Image[3];
        private readonly TextMeshProUGUI[] _choiceTitles = new TextMeshProUGUI[3];
        private readonly TextMeshProUGUI[] _choiceTaglines = new TextMeshProUGUI[3];
        private TextMeshProUGUI _confirmTitleText;
        private TextMeshProUGUI _confirmTaglineText;
        private TextMeshProUGUI _confirmDetailText;
        private Button _confirmAcceptButton;
        private Button _confirmBackButton;

        private TextMeshProUGUI _advancePromptText;
        private TextMeshProUGUI _skipPromptText;
        private Image _skipFillImage;

        private OpeningNightDriveBeatModel _model;
        private int _lastBoundBeatVersion = -1;
        private int _lastPrimaryVisible = -1;
        private int _lastSideVisible = -1;
        private int _lastTypewriterSeq = -1;
        private NightDrivePhase _lastPhase = NightDrivePhase.Inactive;
        private int _lastSelectedChoice = -1;
        private bool _isGamepadActive;
        private bool _isHierarchyBuilt;
        private bool _stickNavNeutral = true;
        private CanvasGroup _choiceCanvasGroup;
        private bool _choicePulseActive;
        private float _choicePulseTimer;
        private const float ChoicePulseDuration = 0.22f;

        public GameObject OverlayRoot => _overlayRoot;
        public TextMeshProUGUI PrimaryVoiceText => _primaryVoiceText;
        public TextMeshProUGUI SideQuoteText => _sideQuoteText;
        public TextMeshProUGUI AdvancePromptText => _advancePromptText;
        public float SkipFillAmount => _skipFillImage != null ? _skipFillImage.fillAmount : 0f;
        public Image SkipFillImage => _skipFillImage;
        public GameObject ChoicePanelRoot => _choiceRoot;

        public event Action<int> OnChoiceRowClicked;
        public event Action OnConfirmClicked;
        public event Action OnBackClicked;
        public event Action<char> OnTypewriterCharRevealed;

        public void EnsureBuilt(Canvas explicitCanvas = null)
        {
            if (_isHierarchyBuilt && _overlayRoot != null) return;

            _targetCanvas = explicitCanvas;
            if (_targetCanvas == null)
            {
                GameObject uiCanvasObj = GameObject.Find("UI_Canvas");
                if (uiCanvasObj != null)
                {
                    uiCanvasObj.TryGetComponent(out _targetCanvas);
                }
                if (_targetCanvas == null)
                {
                    _targetCanvas = FindFirstObjectByType<Canvas>();
                }
            }

            Transform parentTransform = _targetCanvas != null ? _targetCanvas.transform : transform;
            _overlayRoot = new GameObject("OpeningNightDriveOverlay", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            _overlayRoot.transform.SetParent(parentTransform, false);

            var rootRt = _overlayRoot.GetComponent<RectTransform>();
            ProceduralUIFactory.StretchFull(rootRt);

            var canvas = _overlayRoot.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 760;

            BuildTwoVoicePanels();
            BuildChoicePanel();
            BuildPromptsAndSkipGauge();

            _overlayRoot.SetActive(false);
            _isHierarchyBuilt = true;
        }

        public void BindModel(OpeningNightDriveBeatModel model, Canvas explicitCanvas = null)
        {
            EnsureBuilt(explicitCanvas);
            _model = model;
            _lastBoundBeatVersion = -1;
            _lastPrimaryVisible = -1;
            _lastSideVisible = -1;
            _lastTypewriterSeq = model != null ? model.TypewriterRevealSequence : -1;
            _lastPhase = NightDrivePhase.Inactive;
            _lastSelectedChoice = -1;
            ResetChoicePulseVisual();
        }

        public void Show(Canvas explicitCanvas = null)
        {
            EnsureBuilt(explicitCanvas);
            WireChoiceButtonListeners();
            ResetChoicePulseVisual();
            if (_overlayRoot != null && !_overlayRoot.activeSelf)
            {
                _overlayRoot.SetActive(true);
            }
            UpdateSkipProgress(0f);
            RefreshPromptTexts(force: true);
        }

        public void Hide()
        {
            ResetChoicePulseVisual();
            if (_overlayRoot != null && _overlayRoot.activeSelf)
            {
                _overlayRoot.SetActive(false);
            }
            _lastBoundBeatVersion = -1;
            _lastTypewriterSeq = -1;
        }

        public void TickVisualPulse(float unscaledDt)
        {
            if (!_choicePulseActive || _choiceRoot == null || unscaledDt <= 0f) return;

            _choicePulseTimer += unscaledDt;
            float t = _choicePulseTimer / ChoicePulseDuration;
            if (t >= 1f)
            {
                ResetChoicePulseVisual();
                if (_choiceRoot.activeSelf) _choiceRoot.SetActive(false);
                return;
            }

            float bump = 1f + 0.055f * Mathf.Sin(t * Mathf.PI);
            _choiceRoot.transform.localScale = new Vector3(bump, bump, 1f);
            if (_choiceCanvasGroup != null)
            {
                _choiceCanvasGroup.alpha = Mathf.Lerp(1f, 0f, t * t);
            }
        }

        public void UpdateSkipProgress(float progress)
        {
            if (_skipFillImage != null)
            {
                float clamped = Mathf.Clamp01(progress);
                _skipFillImage.fillAmount = clamped;
                _skipFillImage.enabled = clamped > 0.001f;
            }
        }

        /// <summary>
        /// Standalone frame tick entry point (also used by Zero-GC automated profiling tests).
        /// Guarantees 0 B managed heap allocation during active typewriter frames.
        /// </summary>
        public void SimulateFrame(float deltaTime, bool isPauseMenuLocked = false)
        {
            if (_model == null) return;
            _model.Tick(deltaTime, isPauseMenuLocked);
            SyncFromModel();
        }

        public void SyncFromModel()
        {
            if (_model == null || !_isHierarchyBuilt) return;

            if (_lastBoundBeatVersion != _model.BeatChangedVersion)
            {
                _lastBoundBeatVersion = _model.BeatChangedVersion;
                BindCurrentBeatStrings();
            }

            int pVis = _model.PrimaryVisibleChars;
            if (_lastPrimaryVisible != pVis && _primaryVoiceText != null)
            {
                _lastPrimaryVisible = pVis;
                _primaryVoiceText.maxVisibleCharacters = pVis;
            }

            int sVis = _model.SideVisibleChars;
            if (_lastSideVisible != sVis && _sideQuoteText != null)
            {
                _lastSideVisible = sVis;
                _sideQuoteText.maxVisibleCharacters = sVis;
            }

            int seq = _model.TypewriterRevealSequence;
            if (_lastTypewriterSeq != seq)
            {
                _lastTypewriterSeq = seq;
                OnTypewriterCharRevealed?.Invoke(_model.LastRevealedChar);
            }

            NightDrivePhase phase = _model.Phase;
            bool phaseChanged = _lastPhase != phase;
            bool choiceChanged = _lastSelectedChoice != _model.SelectedChoiceIndex;

            if (phaseChanged)
            {
                _lastPhase = phase;
                SyncPhaseVisibility(phase);
                RefreshPromptTexts(force: true);
            }

            if (choiceChanged || phaseChanged)
            {
                _lastSelectedChoice = _model.SelectedChoiceIndex;
                SyncChoiceSelectionVisuals();
            }
        }

        public void PollInputGlyphs()
        {
            bool nextGamepad = _isGamepadActive;
            Gamepad gp = Gamepad.current;
            if (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.buttonEast.wasPressedThisFrame ||
                               gp.dpad.up.wasPressedThisFrame || gp.dpad.down.wasPressedThisFrame ||
                               gp.dpad.left.wasPressedThisFrame || gp.dpad.right.wasPressedThisFrame ||
                               gp.leftStick.ReadValue().sqrMagnitude > 0.35f ||
                               gp.startButton.wasPressedThisFrame))
            {
                nextGamepad = true;
            }
            else
            {
                Keyboard kb = Keyboard.current;
                Mouse mouse = Mouse.current;
                if ((kb != null && kb.anyKey.wasPressedThisFrame) ||
                    (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)))
                {
                    nextGamepad = false;
                }
            }

            if (nextGamepad != _isGamepadActive)
            {
                _isGamepadActive = nextGamepad;
                RefreshPromptTexts(force: true);
            }
        }

        public void PollGameplayInputs(OpeningNightDriveBeatModel model)
        {
            if (model == null) return;

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad gp = Gamepad.current;

            if (model.Phase == NightDrivePhase.ChoiceSelect)
            {
                int navDelta = 0;
                if (kb != null)
                {
                    if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame ||
                        kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) navDelta -= 1;
                    if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame ||
                        kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) navDelta += 1;
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) model.TrySelectChoiceIndex(0);
                    if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) model.TrySelectChoiceIndex(1);
                    if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) model.TrySelectChoiceIndex(2);
                }
                if (gp != null)
                {
                    if (gp.dpad.up.wasPressedThisFrame || gp.dpad.left.wasPressedThisFrame) navDelta -= 1;
                    if (gp.dpad.down.wasPressedThisFrame || gp.dpad.right.wasPressedThisFrame) navDelta += 1;
                    Vector2 stick = gp.leftStick.ReadValue();
                    if (_stickNavNeutral && (stick.y > 0.55f || stick.x < -0.55f))
                    {
                        navDelta -= 1;
                        _stickNavNeutral = false;
                    }
                    else if (_stickNavNeutral && (stick.y < -0.55f || stick.x > 0.55f))
                    {
                        navDelta += 1;
                        _stickNavNeutral = false;
                    }
                    else if (Mathf.Abs(stick.x) < 0.25f && Mathf.Abs(stick.y) < 0.25f)
                    {
                        _stickNavNeutral = true;
                    }
                }
                if (navDelta != 0) model.TryNavigateChoice(navDelta);
            }

            bool backPressed = (kb != null && kb.backspaceKey.wasPressedThisFrame) ||
                               (mouse != null && mouse.rightButton.wasPressedThisFrame) ||
                               (gp != null && gp.buttonEast.wasPressedThisFrame);
            if (backPressed && model.TryBack()) return;

            bool overUi = UnityEngine.EventSystems.EventSystem.current != null &&
                          UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
            bool clickSubmit = mouse != null && mouse.leftButton.wasPressedThisFrame && !overUi;
            bool submitPressed = clickSubmit ||
                                 (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
                                 (gp != null && gp.buttonSouth.wasPressedThisFrame);
            if (submitPressed)
            {
                model.TrySubmit();
            }
        }

        private void OnDisable()
        {
            UnwireChoiceButtonListeners();
        }

        private void OnDestroy()
        {
            UnwireChoiceButtonListeners();
            if (_overlayRoot != null)
            {
                if (Application.isPlaying) Destroy(_overlayRoot);
                else DestroyImmediate(_overlayRoot);
                _overlayRoot = null;
            }
            _isHierarchyBuilt = false;
        }

        internal void HandleChoiceCardPointerEntered(int index)
        {
            if (_model == null || _model.Phase != NightDrivePhase.ChoiceSelect) return;
            Mouse mouse = Mouse.current;
            if (mouse == null || mouse.delta.ReadValue().sqrMagnitude <= 0.25f) return;
            if (_model.TrySelectChoiceIndex(index))
            {
                SyncFromModel();
            }
        }

        private void HandleChoiceButton0Clicked() => OnChoiceRowClicked?.Invoke(0);
        private void HandleChoiceButton1Clicked() => OnChoiceRowClicked?.Invoke(1);
        private void HandleChoiceButton2Clicked() => OnChoiceRowClicked?.Invoke(2);
        private void HandleConfirmButtonClicked() => OnConfirmClicked?.Invoke();
        private void HandleBackButtonClicked() => OnBackClicked?.Invoke();

        private void WireChoiceButtonListeners()
        {
            UnwireChoiceButtonListeners();
            if (_choiceButtons[0] != null) _choiceButtons[0].onClick.AddListener(HandleChoiceButton0Clicked);
            if (_choiceButtons[1] != null) _choiceButtons[1].onClick.AddListener(HandleChoiceButton1Clicked);
            if (_choiceButtons[2] != null) _choiceButtons[2].onClick.AddListener(HandleChoiceButton2Clicked);
            if (_confirmAcceptButton != null) _confirmAcceptButton.onClick.AddListener(HandleConfirmButtonClicked);
            if (_confirmBackButton != null) _confirmBackButton.onClick.AddListener(HandleBackButtonClicked);
        }

        private void UnwireChoiceButtonListeners()
        {
            if (_choiceButtons[0] != null) _choiceButtons[0].onClick.RemoveListener(HandleChoiceButton0Clicked);
            if (_choiceButtons[1] != null) _choiceButtons[1].onClick.RemoveListener(HandleChoiceButton1Clicked);
            if (_choiceButtons[2] != null) _choiceButtons[2].onClick.RemoveListener(HandleChoiceButton2Clicked);
            if (_confirmAcceptButton != null) _confirmAcceptButton.onClick.RemoveListener(HandleConfirmButtonClicked);
            if (_confirmBackButton != null) _confirmBackButton.onClick.RemoveListener(HandleBackButtonClicked);
        }

        private void BindCurrentBeatStrings()
        {
            NightDriveBeatSpec beat = _model.CurrentBeat;

            if (_primaryVoiceText != null)
            {
                _primaryVoiceText.text = beat.PrimaryText;
                _primaryVoiceText.maxVisibleCharacters = 0;
                _primaryVoiceText.ForceMeshUpdate();
            }
            _lastPrimaryVisible = -1;

            if (_sideQuoteText != null)
            {
                _sideQuoteText.text = beat.SideQuoteText;
                _sideQuoteText.maxVisibleCharacters = 0;
                _sideQuoteText.ForceMeshUpdate();
            }
            if (_sideAttributionText != null)
            {
                _sideAttributionText.text = beat.SideAttributionText;
            }
            _lastSideVisible = -1;

            bool hasPrimary = !string.IsNullOrEmpty(beat.PrimaryText);
            if (_primaryScrimObj != null && _primaryScrimObj.activeSelf != hasPrimary)
            {
                _primaryScrimObj.SetActive(hasPrimary);
            }
        }

        private void SyncPhaseVisibility(NightDrivePhase phase)
        {
            bool showPrimary = phase != NightDrivePhase.Inactive &&
                               phase != NightDrivePhase.ColdOpenRoll &&
                               phase != NightDrivePhase.ArrivalDeceleration &&
                               phase != NightDrivePhase.EngineOffSilence &&
                               phase != NightDrivePhase.Completed &&
                               !string.IsNullOrEmpty(_model.CurrentBeat.PrimaryText);

            if (_primaryScrimObj != null && _primaryScrimObj.activeSelf != showPrimary)
            {
                _primaryScrimObj.SetActive(showPrimary);
            }

            bool showSide = (phase == NightDrivePhase.TypingSideQuote || phase == NightDrivePhase.WaitingAdvance) &&
                            !string.IsNullOrEmpty(_model.CurrentBeat.SideQuoteText);

            if (_sideMarginRoot != null && _sideMarginRoot.activeSelf != showSide)
            {
                _sideMarginRoot.SetActive(showSide);
            }

            bool showChoices = phase == NightDrivePhase.ChoiceSelect || phase == NightDrivePhase.ChoiceConfirm;
            if (showChoices)
            {
                ResetChoicePulseVisual();
                if (_choiceRoot != null && !_choiceRoot.activeSelf)
                {
                    _choiceRoot.SetActive(true);
                }

                bool isConfirm = phase == NightDrivePhase.ChoiceConfirm;
                if (_choiceSelectGroup != null && _choiceSelectGroup.activeSelf != !isConfirm)
                {
                    _choiceSelectGroup.SetActive(!isConfirm);
                }
                if (_choiceConfirmGroup != null && _choiceConfirmGroup.activeSelf != isConfirm)
                {
                    _choiceConfirmGroup.SetActive(isConfirm);
                }
            }
            else if (_choiceRoot != null && _choiceRoot.activeSelf)
            {
                if (_lastBoundBeatVersion >= 0 && _model != null && _model.ConfirmedChoiceId > 0 && !_choicePulseActive && _model.CurrentBeatIndex == 6)
                {
                    StartChoiceConfirmPulse();
                }
                else if (!_choicePulseActive)
                {
                    _choiceRoot.SetActive(false);
                }
            }

            bool showAdvance = phase == NightDrivePhase.WaitingAdvance ||
                               phase == NightDrivePhase.ChoiceSelect ||
                               phase == NightDrivePhase.ChoiceConfirm;
            if (_advancePromptText != null && _advancePromptText.gameObject.activeSelf != showAdvance)
            {
                _advancePromptText.gameObject.SetActive(showAdvance);
            }
        }

        private void SyncChoiceSelectionVisuals()
        {
            if (_model == null) return;

            int selected = _model.SelectedChoiceIndex;
            for (int i = 0; i < _choiceButtons.Length; i++)
            {
                KeepsakeChoiceSpec spec = _model.GetChoiceAt(i);
                if (_choiceTitles[i] != null) _choiceTitles[i].text = spec.Title;
                if (_choiceTaglines[i] != null) _choiceTaglines[i].text = spec.Tagline;
                if (_choiceBgImages[i] != null)
                {
                    _choiceBgImages[i].color = (i == selected) ? CardBgSelected : CardBgNormal;
                }
            }

            KeepsakeChoiceSpec activeSpec = _model.SelectedChoice;
            if (_confirmTitleText != null) _confirmTitleText.text = activeSpec.Title;
            if (_confirmTaglineText != null) _confirmTaglineText.text = activeSpec.Tagline;
            if (_confirmDetailText != null) _confirmDetailText.text = activeSpec.InspectDetail;
        }

        private void RefreshPromptTexts(bool force)
        {
            if (!force) return;

            if (_skipPromptText != null)
            {
                _skipPromptText.text = _isGamepadActive ? GpSkipPrompt : KbSkipPrompt;
            }

            if (_advancePromptText != null && _model != null)
            {
                NightDrivePhase phase = _model.Phase;
                if (phase == NightDrivePhase.ChoiceSelect)
                {
                    _advancePromptText.text = _isGamepadActive ? GpSelectPrompt : KbSelectPrompt;
                }
                else if (phase == NightDrivePhase.ChoiceConfirm)
                {
                    _advancePromptText.text = _isGamepadActive ? GpConfirmPrompt : KbConfirmPrompt;
                }
                else
                {
                    _advancePromptText.text = _isGamepadActive ? GpContinuePrompt : KbContinuePrompt;
                }
            }
        }

        private void BuildTwoVoicePanels()
        {
            // Center-bottom scrim + Primary Narrative Voice
            _primaryScrimObj = ProceduralUIFactory.CreatePanel(
                "PrimaryVoiceScrim",
                _overlayRoot.transform,
                new Vector2(0.14f, 0.07f),
                new Vector2(0.86f, 0.21f),
                ScrimObsidian,
                raycastTarget: false);

            _primaryVoiceText = ProceduralUIFactory.CreateLabel(
                "PrimaryVoiceText",
                _primaryScrimObj.transform,
                new Vector2(0.03f, 0.12f),
                new Vector2(0.97f, 0.88f),
                string.Empty,
                27f,
                PrimaryIvory,
                TextAlignmentOptions.Center,
                FontStyles.Normal,
                raycastTarget: false);
            _primaryVoiceText.enableAutoSizing = true;
            _primaryVoiceText.fontSizeMin = 20f;
            _primaryVoiceText.fontSizeMax = 29f;

            // Upper-left margin scrim + Diegetic Grandfather Margin Quote
            _sideMarginRoot = ProceduralUIFactory.CreatePanel(
                "SideMarginScrim",
                _overlayRoot.transform,
                new Vector2(0.04f, 0.64f),
                new Vector2(0.42f, 0.86f),
                ScrimObsidian,
                raycastTarget: false);

            ProceduralUIFactory.CreatePanel(
                "MarginAmberAccentBar",
                _sideMarginRoot.transform,
                new Vector2(0f, 0.08f),
                new Vector2(0.012f, 0.92f),
                MarginLabelGold,
                raycastTarget: false);

            _sideAttributionText = ProceduralUIFactory.CreateLabel(
                "SideAttributionText",
                _sideMarginRoot.transform,
                new Vector2(0.05f, 0.70f),
                new Vector2(0.95f, 0.92f),
                string.Empty,
                13f,
                MarginLabelGold,
                TextAlignmentOptions.BottomLeft,
                FontStyles.Bold,
                raycastTarget: false);

            _sideQuoteText = ProceduralUIFactory.CreateLabel(
                "SideQuoteText",
                _sideMarginRoot.transform,
                new Vector2(0.05f, 0.10f),
                new Vector2(0.95f, 0.68f),
                string.Empty,
                21f,
                MarginAmber,
                TextAlignmentOptions.TopLeft,
                FontStyles.Italic,
                raycastTarget: false);
            _sideQuoteText.enableAutoSizing = true;
            _sideQuoteText.fontSizeMin = 17f;
            _sideQuoteText.fontSizeMax = 23f;

            _primaryScrimObj.SetActive(false);
            _sideMarginRoot.SetActive(false);
        }

        private void BuildChoicePanel()
        {
            _choiceRoot = ProceduralUIFactory.CreatePanel(
                "KeepsakeChoicePanel",
                _overlayRoot.transform,
                new Vector2(0.56f, 0.25f),
                new Vector2(0.95f, 0.80f),
                new Color(0.03f, 0.04f, 0.06f, 0.82f),
                raycastTarget: true);
            _choiceCanvasGroup = _choiceRoot.AddComponent<CanvasGroup>();
            _choiceCanvasGroup.alpha = 1f;

            ProceduralUIFactory.CreateLabel(
                "ChoiceHeader",
                _choiceRoot.transform,
                new Vector2(0.05f, 0.84f),
                new Vector2(0.95f, 0.96f),
                "GRANDFATHER'S PASSENGER PARCEL",
                16f,
                MarginLabelGold,
                TextAlignmentOptions.Left,
                FontStyles.Bold,
                raycastTarget: false);

            // Choice Select list (3 greybox buttons)
            _choiceSelectGroup = ProceduralUIFactory.CreateContainer(
                "ChoiceSelectGroup",
                _choiceRoot.transform,
                new Vector2(0.05f, 0.06f),
                new Vector2(0.95f, 0.82f));

            for (int i = 0; i < 3; i++)
            {
                float maxY = 1f - i * 0.33f;
                float minY = maxY - 0.29f;

                var btnObj = new GameObject($"ChoiceOption_{i + 1}", typeof(RectTransform), typeof(Image), typeof(Button));
                btnObj.transform.SetParent(_choiceSelectGroup.transform, false);
                ProceduralUIFactory.SetAnchors(btnObj.GetComponent<RectTransform>(), new Vector2(0f, minY), new Vector2(1f, maxY));

                var bg = btnObj.GetComponent<Image>();
                bg.color = CardBgNormal;
                bg.raycastTarget = true;

                var btn = btnObj.GetComponent<Button>();
                btn.targetGraphic = bg;
                var hoverRelay = btnObj.AddComponent<ChoiceCardHoverRelay>();
                hoverRelay.Bind(this, i);

                var title = ProceduralUIFactory.CreateLabel(
                    "Title",
                    btnObj.transform,
                    new Vector2(0.05f, 0.48f),
                    new Vector2(0.95f, 0.90f),
                    string.Empty,
                    20f,
                    PrimaryIvory,
                    TextAlignmentOptions.BottomLeft,
                    FontStyles.Bold,
                    raycastTarget: false);

                var tagline = ProceduralUIFactory.CreateLabel(
                    "Tagline",
                    btnObj.transform,
                    new Vector2(0.05f, 0.10f),
                    new Vector2(0.95f, 0.46f),
                    string.Empty,
                    15f,
                    MarginAmber,
                    TextAlignmentOptions.TopLeft,
                    FontStyles.Italic,
                    raycastTarget: false);

                _choiceButtons[i] = btn;
                _choiceBgImages[i] = bg;
                _choiceTitles[i] = title;
                _choiceTaglines[i] = tagline;
            }

            // Choice Confirm sub-view
            _choiceConfirmGroup = ProceduralUIFactory.CreateContainer(
                "ChoiceConfirmGroup",
                _choiceRoot.transform,
                new Vector2(0.05f, 0.06f),
                new Vector2(0.95f, 0.82f));

            _confirmTitleText = ProceduralUIFactory.CreateLabel(
                "ConfirmTitle",
                _choiceConfirmGroup.transform,
                new Vector2(0.02f, 0.76f),
                new Vector2(0.98f, 0.96f),
                string.Empty,
                24f,
                PrimaryIvory,
                TextAlignmentOptions.BottomLeft,
                FontStyles.Bold,
                raycastTarget: false);

            _confirmTaglineText = ProceduralUIFactory.CreateLabel(
                "ConfirmTagline",
                _choiceConfirmGroup.transform,
                new Vector2(0.02f, 0.63f),
                new Vector2(0.98f, 0.75f),
                string.Empty,
                16f,
                MarginLabelGold,
                TextAlignmentOptions.TopLeft,
                FontStyles.Italic,
                raycastTarget: false);

            _confirmDetailText = ProceduralUIFactory.CreateLabel(
                "ConfirmDetail",
                _choiceConfirmGroup.transform,
                new Vector2(0.02f, 0.26f),
                new Vector2(0.98f, 0.61f),
                string.Empty,
                18f,
                MarginAmber,
                TextAlignmentOptions.TopLeft,
                FontStyles.Normal,
                raycastTarget: false);

            ProceduralUIFactory.CreateButton(
                "ConfirmPocketBtn",
                _choiceConfirmGroup.transform,
                new Vector2(0.02f, 0.04f),
                new Vector2(0.56f, 0.20f),
                "Pocket Item",
                new Color(0.28f, 0.46f, 0.24f, 1f),
                17f,
                Vector2.zero,
                Vector2.zero,
                out _confirmAcceptButton,
                out _);

            ProceduralUIFactory.CreateButton(
                "BackChoiceBtn",
                _choiceConfirmGroup.transform,
                new Vector2(0.60f, 0.04f),
                new Vector2(0.98f, 0.20f),
                "Back",
                new Color(0.22f, 0.22f, 0.26f, 1f),
                17f,
                Vector2.zero,
                Vector2.zero,
                out _confirmBackButton,
                out _);

            WireChoiceButtonListeners();
            _choiceConfirmGroup.SetActive(false);
            _choiceRoot.SetActive(false);
        }

        private void StartChoiceConfirmPulse()
        {
            if (_choiceRoot == null) return;
            _choicePulseActive = true;
            _choicePulseTimer = 0f;
            if (_choiceCanvasGroup != null)
            {
                _choiceCanvasGroup.blocksRaycasts = false;
                _choiceCanvasGroup.alpha = 1f;
            }
            if (_confirmAcceptButton != null && _confirmAcceptButton.TryGetComponent<Image>(out var btnImg))
            {
                btnImg.color = MarginLabelGold;
            }
        }

        private void ResetChoicePulseVisual()
        {
            _choicePulseActive = false;
            _choicePulseTimer = 0f;
            if (_choiceRoot != null)
            {
                _choiceRoot.transform.localScale = Vector3.one;
            }
            if (_choiceCanvasGroup != null)
            {
                _choiceCanvasGroup.alpha = 1f;
                _choiceCanvasGroup.blocksRaycasts = true;
            }
        }

        private sealed class ChoiceCardHoverRelay : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler
        {
            private OpeningVignetteOverlayUI _owner;
            private int _choiceIndex;

            public void Bind(OpeningVignetteOverlayUI owner, int choiceIndex)
            {
                _owner = owner;
                _choiceIndex = choiceIndex;
            }

            public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
            {
                if (_owner != null)
                {
                    _owner.HandleChoiceCardPointerEntered(_choiceIndex);
                }
            }
        }

        private void BuildPromptsAndSkipGauge()
        {
            _advancePromptText = ProceduralUIFactory.CreateLabel(
                "AdvancePromptText",
                _overlayRoot.transform,
                new Vector2(0.20f, 0.015f),
                new Vector2(0.80f, 0.06f),
                KbContinuePrompt,
                16f,
                MarginLabelGold,
                TextAlignmentOptions.Center,
                FontStyles.Bold,
                raycastTarget: false);
            _advancePromptText.gameObject.SetActive(false);

            GameObject skipContainer = ProceduralUIFactory.CreateContainer(
                "NightDriveSkipGauge",
                _overlayRoot.transform,
                new Vector2(0.66f, 0.91f),
                new Vector2(0.97f, 0.97f));

            _skipPromptText = ProceduralUIFactory.CreateLabel(
                "SkipPrompt",
                skipContainer.transform,
                new Vector2(0f, 0f),
                new Vector2(0.84f, 1f),
                KbSkipPrompt,
                14f,
                PrimaryIvory,
                TextAlignmentOptions.Right,
                FontStyles.Bold,
                raycastTarget: false);

            Sprite ringSprite = ProceduralUIAssetCache.GetRingSprite();

            var fillBg = ProceduralUIFactory.CreateImage(
                "SkipRingBg",
                skipContainer.transform,
                new Vector2(0.86f, 0.15f),
                new Vector2(0.98f, 0.85f),
                preserveAspect: true,
                raycastTarget: false);
            fillBg.sprite = ringSprite;
            fillBg.color = new Color(0.2f, 0.22f, 0.28f, 0.65f);

            _skipFillImage = ProceduralUIFactory.CreateImage(
                "SkipRingFill",
                skipContainer.transform,
                new Vector2(0.86f, 0.15f),
                new Vector2(0.98f, 0.85f),
                preserveAspect: true,
                raycastTarget: false);
            _skipFillImage.sprite = ringSprite;
            _skipFillImage.color = MarginLabelGold;
            _skipFillImage.type = Image.Type.Filled;
            _skipFillImage.fillMethod = Image.FillMethod.Radial360;
            _skipFillImage.fillOrigin = (int)Image.Origin360.Top;
            _skipFillImage.fillClockwise = true;
            _skipFillImage.fillAmount = 0f;
            _skipFillImage.enabled = false;
        }
    }
}
