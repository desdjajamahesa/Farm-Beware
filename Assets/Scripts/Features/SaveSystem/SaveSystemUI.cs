using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;

namespace FeaturesSaveSystem
{
    /// <summary>
    /// Multi-Slot Save & Load Modal UI for Farm Beware.
    /// Features:
    /// - Custom Save Name input field with 25-character validation and auto-naming fallback.
    /// - Scrollable list of existing saves displaying name, timestamp, Day, Phase, Gold, HP, Location.
    /// - Per-item action buttons: [Load], [Overwrite], [Delete].
    /// - Built-in confirmation dialog for overwrite and deletion to prevent accidental loss.
    /// - Full keyboard ESC support and player movement locking.
    /// </summary>
    public class SaveSystemUI : MonoBehaviour, FarmBeware.Core.Runtime.IModalWindow
    {
        public static bool HasInstance => instance != null && (!isApplicationQuitting || !Application.isPlaying);
        private static bool isApplicationQuitting = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
            isApplicationQuitting = false;
        }

        public static SaveSystemUI Instance
        {
            get
            {
                if (!Application.isPlaying) isApplicationQuitting = false;
                if (isApplicationQuitting) return null;

                if (instance == null)
                {
                    instance = FindFirstObjectByType<SaveSystemUI>(FindObjectsInactive.Include);
                    if (instance == null && !isApplicationQuitting)
                    {
                        var go = new GameObject("SaveSystemUI");
                        instance = go.AddComponent<SaveSystemUI>();
                    }
                }
                return instance;
            }
            private set => instance = value;
        }
        private static SaveSystemUI instance;

        /// <summary>
        /// Event raised when SaveSystemUI is closed.
        /// </summary>
        public event Action OnSaveUIClosed;

        [Header("UI Root")]
        [SerializeField] private GameObject modalPanel;
        [SerializeField] private RectTransform cardRect;

        [Header("New Save Input")]
        [SerializeField] private TMP_InputField saveNameInputField;
        [SerializeField] private Button saveNewButton;
        [SerializeField] private TextMeshProUGUI charCountText;

        [Header("Slots List")]
        [SerializeField] private Transform slotsContentContainer;
        [SerializeField] private GameObject emptyStateText;
        [SerializeField] private TextMeshProUGUI statusFeedbackText;

        [Header("Confirmation Dialog")]
        [SerializeField] private GameObject confirmDialogRoot;
        [SerializeField] private TextMeshProUGUI confirmTitleText;
        [SerializeField] private TextMeshProUGUI confirmMessageText;
        [SerializeField] private Button confirmActionButton;
        [SerializeField] private TextMeshProUGUI confirmActionBtnText;
        [SerializeField] private Button confirmCancelButton;

        [Header("General")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button backdropCloseButton;

        private bool isOpen = false;
        public bool IsOpen => isOpen;

        private Action pendingConfirmAction;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            isApplicationQuitting = false;
            instance = this;

            EnsureUIHierarchy();
            WireButtonListeners();
        }

        private void Start()
        {
            WireButtonListeners();
        }

        private void WireButtonListeners()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(Close);
                closeButton.onClick.AddListener(Close);
            }
            if (backdropCloseButton != null)
            {
                backdropCloseButton.onClick.RemoveListener(Close);
                backdropCloseButton.onClick.AddListener(Close);
            }
            if (saveNewButton != null)
            {
                saveNewButton.onClick.RemoveListener(OnSaveNewClicked);
                saveNewButton.onClick.AddListener(OnSaveNewClicked);
            }
            if (confirmCancelButton != null)
            {
                confirmCancelButton.onClick.RemoveListener(CloseConfirmDialog);
                confirmCancelButton.onClick.AddListener(CloseConfirmDialog);
            }
            if (confirmActionButton != null)
            {
                confirmActionButton.onClick.RemoveListener(OnConfirmActionExecuted);
                confirmActionButton.onClick.AddListener(OnConfirmActionExecuted);
            }
            if (saveNameInputField != null)
            {
                saveNameInputField.onValueChanged.RemoveListener(UpdateCharCount);
                saveNameInputField.onValueChanged.AddListener(UpdateCharCount);
            }
        }

        private void OnEnable()
        {
            if (SaveSystemManager.Instance != null)
            {
                SaveSystemManager.Instance.OnSaveListChanged += RefreshSlotList;
            }
        }

        private bool _isStandaloneConfirmDialog;
        public bool IsConfirmDialogOpen => confirmDialogRoot != null && confirmDialogRoot.activeSelf;
        bool FarmBeware.Core.Runtime.IModalWindow.IsOpen => isOpen || IsConfirmDialogOpen;
        bool FarmBeware.Core.Runtime.IModalWindow.TryHandleEscape()
        {
            if (!IsConfirmDialogOpen) return false;
            CloseConfirmDialog();
            return true;
        }

        private void ReleaseModalStateOnTeardown()
        {
            bool wasActive = isOpen || _isStandaloneConfirmDialog || IsConfirmDialogOpen;
            isOpen = false;
            _isStandaloneConfirmDialog = false;
            pendingConfirmAction = null;
            if (confirmDialogRoot != null) confirmDialogRoot.SetActive(false);

            if (wasActive)
            {
                if (modalPanel != null) modalPanel.SetActive(false);
                FarmBeware.Core.Runtime.UIModalHelper.IsSaveUIOpen = false;
                FarmBeware.Core.Runtime.UIModalHelper.RemovePauseLock("SaveSystemUI");
                FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>()?.RemoveInputLock("SaveSystemUI");
                if (FarmBeware.Core.Runtime.ModalStackManager.HasInstance && FarmBeware.Core.Runtime.ModalStackManager.Instance != null)
                {
                    FarmBeware.Core.Runtime.ModalStackManager.Instance.PopSpecific(this);
                }
            }
        }

        private void OnDisable()
        {
            if (SaveSystemManager.HasInstance && SaveSystemManager.Instance != null)
            {
                SaveSystemManager.Instance.OnSaveListChanged -= RefreshSlotList;
            }
            ReleaseModalStateOnTeardown();
        }

        private void OnApplicationQuit()
        {
            isApplicationQuitting = true;
        }

        private void OnDestroy()
        {
            if (SaveSystemManager.HasInstance && SaveSystemManager.Instance != null)
            {
                SaveSystemManager.Instance.OnSaveListChanged -= RefreshSlotList;
            }
            ReleaseModalStateOnTeardown();
            if (instance == this)
            {
                instance = null;
            }
        }

        public void Open()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "MainMenuScene")
            {
                var timeService = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.ITimeService>();
                if ((timeService != null && timeService.IsNight && !timeService.IsNightEncounterCleared) ||
                    (FeaturesCombat.NightBrawlManager.Instance != null && FeaturesCombat.NightBrawlManager.Instance.IsNightBrawlActive))
                {
                    var player = GameObject.FindWithTag("Player");
                    FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IFloatingTextService>()?.SpawnText(
                        player != null ? player.transform.position + Vector3.up * 1.5f : Vector3.zero,
                        "Cannot save or load during Night Brawl! Clear all waves first.",
                        new Color(1f, 0.4f, 0.4f));
                    return;
                }
            }

            EnsureUIHierarchy();
            WireButtonListeners();

            FarmBeware.Core.Runtime.UIModalHelper.AddPauseLock("SaveSystemUI");

            var playerCtx = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>();
            if (playerCtx != null)
            {
                playerCtx.StopMovement();
                playerCtx.AddInputLock("SaveSystemUI");
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            isOpen = true;
            if (FarmBeware.Core.Runtime.ModalStackManager.Instance != null)
            {
                FarmBeware.Core.Runtime.ModalStackManager.Instance.Push(this);
            }
            FarmBeware.Core.Runtime.UIModalHelper.IsSaveUIOpen = true;
            if (modalPanel != null)
            {
                modalPanel.transform.SetAsLastSibling();
                modalPanel.SetActive(true);
            }

            bool isMainMenu = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenuScene";
            if (saveNameInputField != null)
            {
                saveNameInputField.gameObject.SetActive(!isMainMenu);
                saveNameInputField.text = "";
                UpdateCharCount("");
            }
            if (charCountText != null)
            {
                charCountText.gameObject.SetActive(!isMainMenu);
            }

            if (saveNewButton != null)
            {
                var sTmp = saveNewButton.GetComponentInChildren<TextMeshProUGUI>();
                if (sTmp != null)
                {
                    sTmp.text = isMainMenu ? "<b>+ New Game</b>" : "<b>Save New</b>";
                }
                var sRT = saveNewButton.GetComponent<RectTransform>();
                if (sRT != null)
                {
                    if (isMainMenu)
                    {
                        sRT.anchorMin = new Vector2(0.5f, 0.5f);
                        sRT.anchorMax = new Vector2(0.5f, 0.5f);
                        sRT.pivot = new Vector2(0.5f, 0.5f);
                        sRT.anchoredPosition = Vector2.zero;
                        sRT.sizeDelta = new Vector2(220, 52);
                    }
                    else
                    {
                        sRT.anchorMin = new Vector2(0.06f, 0.16f);
                        sRT.anchorMax = new Vector2(0.94f, 0.36f);
                        sRT.pivot = new Vector2(0.5f, 0.5f);
                        sRT.offsetMin = Vector2.zero;
                        sRT.offsetMax = Vector2.zero;
                    }
                }
            }

            if (statusFeedbackText != null)
                statusFeedbackText.text = "";

            CloseConfirmDialog();
            RefreshSlotList();
        }

        public void Close()
        {
            isOpen = false;
            FarmBeware.Core.Runtime.UIModalHelper.IsSaveUIOpen = false;
            CloseConfirmDialog();

            FarmBeware.Core.Runtime.UIModalHelper.RemovePauseLock("SaveSystemUI");

            if (modalPanel != null)
            {
                modalPanel.SetActive(false);
            }

            var closePlayerCtx = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>();
            if (closePlayerCtx != null)
            {
                closePlayerCtx.RemoveInputLock("SaveSystemUI");
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            // Prevent ESC from triggering the Pause Menu simultaneously
            FarmBeware.Core.Runtime.UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
            if (FarmBeware.Core.Runtime.ModalStackManager.HasInstance && FarmBeware.Core.Runtime.ModalStackManager.Instance != null)
            {
                FarmBeware.Core.Runtime.ModalStackManager.Instance.PopSpecific(this);
            }

            OnSaveUIClosed?.Invoke();
        }

        void FarmBeware.Core.Runtime.IModalWindow.OpenModal() => Open();
        void FarmBeware.Core.Runtime.IModalWindow.CloseModal() => Close();

        #region New Save Creation

        public void OnSaveNewClicked()
        {
            bool isMainMenu = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenuScene";
            if (isMainMenu)
            {
                if (SaveSystemManager.Instance != null)
                {
                    SaveSystemManager.Instance.StartNewGame();
                }
                else
                {
                    SaveSystemManager.PendingSaveIdToLoad = null;
                    Close();
                    UnityEngine.SceneManagement.SceneManager.LoadScene("MainScene");
                }
                return;
            }

            // Prevent saving while player is dead/collapsed
            var playerCtx = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>();
            if (playerCtx != null && playerCtx.Health <= 0)
            {
                if (statusFeedbackText != null) statusFeedbackText.text = "<color=#F87171>[X] Cannot save while collapsed!</color>";
                return;
            }

            string rawName = saveNameInputField != null ? saveNameInputField.text : "";
            string sanitized = SaveSystemManager.SanitizeSaveName(rawName);

            if (SaveSystemManager.Instance == null)
            {
                if (statusFeedbackText != null) statusFeedbackText.text = "<color=#F87171>[X] Save System Unavailable</color>";
                return;
            }
            bool success = SaveSystemManager.Instance.CreateNewSave(sanitized, out string msg);

            if (statusFeedbackText != null)
            {
                statusFeedbackText.text = success
                    ? $"<color=#4ADE80>[OK] {msg}</color>"
                    : $"<color=#F87171>[X] {msg}</color>";
            }

            if (success && saveNameInputField != null)
            {
                saveNameInputField.text = "";
                UpdateCharCount("");
            }

            RefreshSlotList();
        }

        private void UpdateCharCount(string text)
        {
            if (charCountText != null)
            {
                int len = text != null ? text.Length : 0;
                charCountText.text = $"{len}/25";
            }
        }

        #endregion

        #region Slot List Rendering

        public void RefreshSlotList()
        {
            if (slotsContentContainer == null) return;

            // Clear old slot cards immediately from hierarchy before deferred Destroy
            ProceduralUIFactory.ClearChildren(slotsContentContainer);

            var mgr = SaveSystemManager.Instance;
            var saves = mgr != null ? mgr.GetSaveList() : new List<SaveMetadata>();

            if (saves == null || saves.Count == 0)
            {
                if (emptyStateText != null)
                {
                    emptyStateText.SetActive(true);
                    var tmp = emptyStateText.GetComponent<TextMeshProUGUI>();
                    if (tmp != null)
                    {
                        bool isMainMenu = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenuScene";
                        tmp.text = isMainMenu
                            ? "<color=#64748B><i>No saved games found yet.\nClick <b>+ New Game</b> above to begin your journey!</i></color>"
                            : "<color=#64748B><i>No saved games found yet.\nEnter a name above and click <b>Save New</b> to record your progress!</i></color>";
                    }
                }
                return;
            }

            if (emptyStateText != null) emptyStateText.SetActive(false);

            foreach (var meta in saves)
            {
                CreateSlotItemCard(slotsContentContainer, meta);
            }
        }

        private void CreateSlotItemCard(Transform parent, SaveMetadata meta)
        {
            var cardGO = ProceduralUIFactory.CreatePanel($"Slot_{meta.saveId}", parent, Vector2.zero, Vector2.one, WoodenBoardStyle.DarkOakSubtle);
            cardGO.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 96);
            ProceduralUIFactory.EnsureLayoutSize(cardGO.transform, flexibleWidth: 1f, minHeight: 96f, preferredHeight: 96f);
            var outline = cardGO.AddComponent<Outline>();
            outline.effectColor = WoodenBoardStyle.GoldTrim;
            outline.effectDistance = new Vector2(1, -1);

            var leftGO = ProceduralUIFactory.CreateContainer("LeftInfo", cardGO.transform, Vector2.zero, Vector2.one);
            ProceduralUIFactory.StretchFull(leftGO.GetComponent<RectTransform>(), new Vector2(20, 10), new Vector2(-360, -10));

            ProceduralUIFactory.CreateLabel("SaveName", leftGO.transform, new Vector2(0, 0.46f), Vector2.one,
                $"<b>{meta.displayName}</b>", 22, new Color(0.98f, 0.92f, 0.78f), TextAlignmentOptions.MidlineLeft, wordWrap: false);

            ProceduralUIFactory.CreateLabel("Details", leftGO.transform, Vector2.zero, new Vector2(1, 0.46f),
                $"<color=#94A3B8>{meta.formattedDate}</color>   " +
                $"<color=#FBBF24>Day {meta.dayNumber} ({meta.phaseName})</color>  •  " +
                $"<color=#FCD34D>{meta.gold:N0} Gold</color>  •  " +
                $"<color=#F87171>HP: {meta.currentHealth}/{meta.maxHealth}</color>  •  " +
                $"<color=#A5B4FC>{meta.locationName}</color>",
                14, Color.white, TextAlignmentOptions.MidlineLeft, wordWrap: false);

            var actionsGO = ProceduralUIFactory.CreateContainer("Actions", cardGO.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f));
            ProceduralUIFactory.SetAnchoredRect(actionsGO.GetComponent<RectTransform>(),
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(340, 54));
            ProceduralUIFactory.ConfigureHorizontalLayout(
                actionsGO.AddComponent<HorizontalLayoutGroup>(), 0, 0, 10, TextAnchor.MiddleRight, false, true, false, true);

            bool isMainMenu = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenuScene";
            CreateMiniButton(actionsGO.transform, "Btn_Load", "Load", new Color(0.18f, 0.48f, 0.88f, 1f), 95, () => OnLoadSlotClicked(meta.saveId));

            var pCtx = ServiceLocator.Resolve<IPlayerContext>();
            bool isDead = pCtx != null && pCtx.Health <= 0;
            if (!isMainMenu && !isDead)
            {
                CreateMiniButton(actionsGO.transform, "Btn_Overwrite", "Overwrite", new Color(0.80f, 0.54f, 0.15f, 1f), 115, () => RequestOverwriteConfirmation(meta));
            }
            CreateMiniButton(actionsGO.transform, "Btn_Delete", "Delete", new Color(0.78f, 0.22f, 0.22f, 1f), 95, () => RequestDeleteConfirmation(meta));
        }

        private Button CreateMiniButton(Transform parent, string name, string label, Color bgColor, float width, UnityEngine.Events.UnityAction onClick)
        {
            Button btn = ProceduralUIFactory.CreateRoundedButton(name, parent, label, bgColor, 15, out _, Color.white, new Vector2(width, 44), FontStyles.Bold, false, onClick);
            ProceduralUIFactory.EnsureLayoutSize(btn.transform, minWidth: width, preferredWidth: width, minHeight: 44, preferredHeight: 44);
            ProceduralUIFactory.ApplyButtonColors(btn, bgColor, bgColor * 1.25f, bgColor * 0.85f, WoodenBoardStyle.BtnDisabled);
            return btn;
        }

        #endregion

        #region Slot Actions

        private void OnLoadSlotClicked(string saveId)
        {
            bool isMainMenu = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenuScene";
            if (isMainMenu)
            {
                SaveSystemManager.PendingSaveIdToLoad = saveId;
                if (SaveSystemManager.Instance != null)
                {
                    SaveSystemManager.Instance.SetLastPlayedSaveId(saveId);
                }
                Debug.Log($"[SaveSystemUI] Main Menu loading selected save '{saveId}', transitioning to MainScene...");
                Close();

                var fade = ServiceLocator.Resolve<IFadeService>();
                if (fade != null)
                {
                    fade.FadeIn(0.4f, () =>
                    {
                        UnityEngine.SceneManagement.SceneManager.LoadScene("MainScene");
                    });
                }
                else
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene("MainScene");
                }
                return;
            }

            if (SaveSystemManager.Instance == null)
            {
                if (statusFeedbackText != null) statusFeedbackText.text = "<color=#F87171>[X] Save System Unavailable</color>";
                return;
            }
            bool success = SaveSystemManager.Instance.LoadSave(saveId, out string msg);
            if (statusFeedbackText != null)
            {
                statusFeedbackText.text = success
                    ? $"<color=#38BDF8>[OK] {msg}</color>"
                    : $"<color=#F87171>[X] {msg}</color>";
            }

            if (success)
            {
                Close();
            }
        }

        private void RequestOverwriteConfirmation(SaveMetadata meta)
        {
            var pCtx = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>();
            if (pCtx != null && pCtx.Health <= 0)
            {
                if (statusFeedbackText != null) statusFeedbackText.text = "<color=#F87171>[X] Cannot overwrite while collapsed!</color>";
                return;
            }

            ShowConfirmDialog(
                title: "OVERWRITE SAVE",
                message: $"Are you sure you want to overwrite <color=#FBBF24>'{meta.displayName}'</color> with current game progress?\nThis will replace the previous save file.",
                actionLabel: "OVERWRITE",
                actionColor: new Color(0.85f, 0.55f, 0.15f, 1f),
                onConfirm: () =>
                {
                    bool success = SaveSystemManager.Instance.OverwriteSave(meta.saveId, out string msg);
                    if (statusFeedbackText != null)
                    {
                        statusFeedbackText.text = success
                            ? $"<color=#4ADE80>[OK] {msg}</color>"
                            : $"<color=#F87171>[X] {msg}</color>";
                    }
                    RefreshSlotList();
                }
            );
        }

        private void RequestDeleteConfirmation(SaveMetadata meta)
        {
            ShowConfirmDialog(
                title: "DELETE SAVE",
                message: $"Are you sure you want to permanently delete <color=#F87171>'{meta.displayName}'</color>?\n<color=#EF4444>This action cannot be undone.</color>",
                actionLabel: "DELETE",
                actionColor: new Color(0.78f, 0.20f, 0.20f, 1f),
                onConfirm: () =>
                {
                    bool success = SaveSystemManager.Instance.DeleteSave(meta.saveId, out string msg);
                    if (statusFeedbackText != null)
                    {
                        statusFeedbackText.text = success
                            ? $"<color=#F87171>[OK] {msg}</color>"
                            : $"<color=#F87171>[X] {msg}</color>";
                    }
                    RefreshSlotList();
                }
            );
        }

        #endregion

        #region Confirmation Dialog

        public void ShowConfirmDialog(string title, string message, string actionLabel, Color actionColor, Action onConfirm)
        {
            EnsureUIHierarchy();
            WireButtonListeners();
            if (confirmDialogRoot == null) return;

            pendingConfirmAction = onConfirm;

            if (confirmTitleText != null) confirmTitleText.text = $"<b>{title}</b>";
            if (confirmMessageText != null) confirmMessageText.text = message;

            if (confirmActionBtnText != null) confirmActionBtnText.text = $"<b>{actionLabel}</b>";
            if (confirmActionButton != null)
            {
                var img = confirmActionButton.GetComponent<Image>();
                if (img != null) img.color = actionColor;
                var colors = confirmActionButton.colors;
                colors.normalColor = actionColor;
                colors.highlightedColor = actionColor * 1.2f;
                colors.pressedColor = actionColor * 0.85f;
                confirmActionButton.colors = colors;
            }

            if (modalPanel != null)
            {
                modalPanel.transform.SetAsLastSibling();
                modalPanel.SetActive(true);
            }
            confirmDialogRoot.SetActive(true);
            confirmDialogRoot.transform.SetAsLastSibling();

            if (!isOpen)
            {
                _isStandaloneConfirmDialog = true;
                FarmBeware.Core.Runtime.UIModalHelper.IsSaveUIOpen = true;
                if (FarmBeware.Core.Runtime.ModalStackManager.Instance != null)
                {
                    FarmBeware.Core.Runtime.ModalStackManager.Instance.Push(this);
                }
            }
        }

        private void CloseConfirmDialog()
        {
            pendingConfirmAction = null;
            if (confirmDialogRoot != null)
                confirmDialogRoot.SetActive(false);

            if (_isStandaloneConfirmDialog)
            {
                _isStandaloneConfirmDialog = false;
                if (!isOpen)
                {
                    FarmBeware.Core.Runtime.UIModalHelper.IsSaveUIOpen = false;
                    FarmBeware.Core.Runtime.UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
                    if (modalPanel != null) modalPanel.SetActive(false);
                    if (FarmBeware.Core.Runtime.ModalStackManager.HasInstance && FarmBeware.Core.Runtime.ModalStackManager.Instance != null)
                    {
                        FarmBeware.Core.Runtime.ModalStackManager.Instance.PopSpecific(this);
                    }
                }
            }
        }

        private void OnConfirmActionExecuted()
        {
            var action = pendingConfirmAction;
            CloseConfirmDialog();
            action?.Invoke();
        }

        #endregion

        #region UI Hierarchy Construction

        private void EnsureUIHierarchy()
        {
            if (isApplicationQuitting && Application.isPlaying) return;
            if (modalPanel != null) return;
            if (!gameObject.scene.isLoaded) return;

            var canvas = GameObject.Find("UI_Canvas");
            if (canvas == null)
            {
                var c = FindFirstObjectByType<Canvas>();
                if (c != null) canvas = c.gameObject;
            }
            if (canvas == null) return;

            var existing = canvas.transform.Find("Panel_SavingSystem");
            if (existing != null)
            {
                DestroyImmediate(existing.gameObject);
            }

            BuildUI(canvas.transform);
        }

        private void BuildUI(Transform canvasTr)
        {
            WoodenBoardModalRefs shell = ProceduralUIFactory.CreateWoodenBoardModalShell(
                "Panel_SavingSystem", canvasTr, "SaveModalCard", new Vector2(1240, 692),
                "SAVE & LOAD SYSTEM", 21f, Close, closeButtonSize: 38f);
            modalPanel = shell.Root;
            backdropCloseButton = shell.BackdropButton;
            cardRect = shell.Card.GetComponent<RectTransform>();
            closeButton = shell.CloseXButton;

            Image newSaveImg = ProceduralUIFactory.CreateRoundedPanel("NewSaveSection", shell.Card.transform, WoodenBoardStyle.DarkOakOverlay);
            WoodenBoardStyle.SetAnchorRegion(newSaveImg.rectTransform,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.250f),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, WoodenBoardStyle.LeftPaneMax.y),
                8f, 4f, 8f, 8f);
            Transform nsTr = newSaveImg.transform;

            ProceduralUIFactory.CreateLabel("NewSaveHeader", nsTr, new Vector2(0.06f, 0.80f), new Vector2(0.94f, 0.94f),
                "CREATE NEW SAVE", 15, WoodenBoardStyle.TextGoldAccent, TextAlignmentOptions.Center, FontStyles.Bold, wordWrap: false);

            var inputGO = ProceduralUIFactory.CreatePanel("InputField_SaveName", nsTr, new Vector2(0.06f, 0.56f), new Vector2(0.94f, 0.74f), WoodenBoardStyle.DarkOakInput, true);
            saveNameInputField = inputGO.AddComponent<TMP_InputField>();
            saveNameInputField.characterLimit = 25;

            var tcTmp = ProceduralUIFactory.CreateLabel("Text", inputGO.transform, Vector2.zero, Vector2.one, "", 15, WoodenBoardStyle.TextCream, TextAlignmentOptions.MidlineLeft, wordWrap: false);
            ProceduralUIFactory.StretchFull(tcTmp.rectTransform, new Vector2(8, 0), new Vector2(-8, 0));
            var phTmp = ProceduralUIFactory.CreateLabel("Placeholder", inputGO.transform, Vector2.zero, Vector2.one, "Save name...", 14, WoodenBoardStyle.TextMutedWarm, TextAlignmentOptions.MidlineLeft, FontStyles.Italic, wordWrap: false);
            ProceduralUIFactory.StretchFull(phTmp.rectTransform, new Vector2(8, 0), new Vector2(-8, 0));

            saveNameInputField.textComponent = tcTmp;
            saveNameInputField.placeholder = phTmp;
            saveNameInputField.onValueChanged.AddListener(UpdateCharCount);

            charCountText = ProceduralUIFactory.CreateLabel("CharCount", nsTr, new Vector2(0.06f, 0.44f), new Vector2(0.94f, 0.54f),
                "0/25", 13, WoodenBoardStyle.TextMutedWarm, TextAlignmentOptions.MidlineRight, wordWrap: false);

            saveNewButton = ProceduralUIFactory.CreateRoundedButton("Btn_SaveNew", nsTr, "Save New", WoodenBoardStyle.BtnPrimary, 17, out _, Color.white, onClick: OnSaveNewClicked);
            ProceduralUIFactory.SetAnchors(saveNewButton.GetComponent<RectTransform>(), new Vector2(0.06f, 0.16f), new Vector2(0.94f, 0.36f));

            statusFeedbackText = ProceduralUIFactory.CreateLabel("FeedbackText", shell.Card.transform,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, WoodenBoardStyle.LeftPaneMin.y),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.240f),
                "", 14, Color.white, TextAlignmentOptions.Center);
            WoodenBoardStyle.SetAnchorRegion(statusFeedbackText.rectTransform,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, WoodenBoardStyle.LeftPaneMin.y),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.240f), 12f, 8f, 12f, 4f);

            ScrollRect scrollRect = ProceduralUIFactory.CreateRectMaskScrollView(
                "ScrollSlots", shell.Card.transform, WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax,
                10f, 8f, 10f, 8f, WoodenBoardStyle.DarkOakOverlay, out RectTransform contentRt,
                padH: 10, padV: 10, spacing: 10f, scrollSensitivity: 25f);
            slotsContentContainer = contentRt;

            emptyStateText = ProceduralUIFactory.CreateLabel("EmptyStateText", scrollRect.transform, Vector2.zero, Vector2.one,
                "<color=#64748B><i>No saved games found yet.\nEnter a name above and click <b>Save New</b> to record your progress!</i></color>",
                18, Color.white, TextAlignmentOptions.Center).gameObject;
            emptyStateText.SetActive(false);

            BuildConfirmDialog(shell.Card.transform);
            modalPanel.SetActive(false);
        }

        private void BuildConfirmDialog(Transform parent)
        {
            confirmDialogRoot = ProceduralUIFactory.CreatePanel("ConfirmDialog", parent, Vector2.zero, Vector2.one, new Color(0.02f, 0.03f, 0.05f, 0.88f), true);
            var boxGO = ProceduralUIFactory.CreatePanel("ConfirmBox", confirmDialogRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0.14f, 0.17f, 0.25f, 1f), true);
            ProceduralUIFactory.SetAnchoredRect(boxGO.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(660, 340));
            var outline = boxGO.AddComponent<Outline>();
            outline.effectColor = new Color(0.85f, 0.65f, 0.25f, 0.9f);
            outline.effectDistance = new Vector2(2, -2);

            confirmTitleText = ProceduralUIFactory.CreateLabel("Title", boxGO.transform, new Vector2(0, 1), new Vector2(1, 1), "", 24, new Color(0.96f, 0.88f, 0.72f), TextAlignmentOptions.Center, wordWrap: false);
            ProceduralUIFactory.SetAnchoredRect(confirmTitleText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(-36, 48));

            confirmMessageText = ProceduralUIFactory.CreateLabel("Message", boxGO.transform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), "", 17, Color.white, TextAlignmentOptions.Center);
            ProceduralUIFactory.SetAnchoredRect(confirmMessageText.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(-48, 110));

            var btnBar = ProceduralUIFactory.CreateContainer("ButtonBar", boxGO.transform, new Vector2(0, 0), new Vector2(1, 0));
            ProceduralUIFactory.SetAnchoredRect(btnBar.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(-48, 52));
            ProceduralUIFactory.ConfigureHorizontalLayout(btnBar.AddComponent<HorizontalLayoutGroup>(), 0, 0, 20, TextAnchor.MiddleCenter, true, true, true, true);

            ProceduralUIFactory.CreateButton("Btn_Cancel", btnBar.transform, Vector2.zero, Vector2.one, "Cancel", new Color(0.25f, 0.28f, 0.36f, 1f), 17, Vector2.zero, Vector2.zero, out confirmCancelButton, out TextMeshProUGUI cancelLbl);
            cancelLbl.fontStyle = FontStyles.Bold;
            confirmCancelButton.onClick.AddListener(CloseConfirmDialog);

            ProceduralUIFactory.CreateButton("Btn_ConfirmAction", btnBar.transform, Vector2.zero, Vector2.one, "Confirm", new Color(0.78f, 0.22f, 0.22f, 1f), 17, Vector2.zero, Vector2.zero, out confirmActionButton, out confirmActionBtnText);
            confirmActionBtnText.fontStyle = FontStyles.Bold;
            confirmActionButton.onClick.AddListener(OnConfirmActionExecuted);

            confirmDialogRoot.SetActive(false);
        }

        #endregion
    }
}
