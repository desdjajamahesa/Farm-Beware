using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using FarmBeware.Core.Runtime;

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

        private void OnDisable()
        {
            if (SaveSystemManager.HasInstance && SaveSystemManager.Instance != null)
            {
                SaveSystemManager.Instance.OnSaveListChanged -= RefreshSlotList;
            }

            if (isOpen)
            {
                isOpen = false;
                FarmBeware.Core.Runtime.UIModalHelper.IsSaveUIOpen = false;
                FarmBeware.Core.Runtime.UIModalHelper.RemovePauseLock("SaveSystemUI");
            }
        }

        private void OnApplicationQuit()
        {
            isApplicationQuitting = true;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        private void Update()
        {
            if (!isOpen) return;

            // Handle ESC key
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (confirmDialogRoot != null && confirmDialogRoot.activeSelf)
                {
                    CloseConfirmDialog();
                }
                else
                {
                    Close();
                }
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

            // Clear old slot cards
            for (int i = slotsContentContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(slotsContentContainer.GetChild(i).gameObject);
            }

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
            // Root Card
            var cardGO = new GameObject($"Slot_{meta.saveId}", typeof(RectTransform), typeof(Image));
            cardGO.transform.SetParent(parent, false);

            var rt = cardGO.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0, 96);

            var le = cardGO.AddComponent<LayoutElement>();
            le.minHeight = 96;
            le.preferredHeight = 96;
            le.flexibleWidth = 1;

            var img = cardGO.GetComponent<Image>();
            img.color = WoodenBoardStyle.DarkOakSubtle;

            var outline = cardGO.AddComponent<Outline>();
            outline.effectColor = WoodenBoardStyle.GoldTrim;
            outline.effectDistance = new Vector2(1, -1);

            // Left Info Container
            var leftGO = new GameObject("LeftInfo", typeof(RectTransform));
            leftGO.transform.SetParent(cardGO.transform, false);
            var leftRT = leftGO.GetComponent<RectTransform>();
            leftRT.anchorMin = new Vector2(0, 0);
            leftRT.anchorMax = new Vector2(1, 1);
            leftRT.offsetMin = new Vector2(20, 10);
            leftRT.offsetMax = new Vector2(-360, -10);

            // Display Name
            var nameGO = new GameObject("SaveName", typeof(RectTransform), typeof(TextMeshProUGUI));
            nameGO.transform.SetParent(leftGO.transform, false);
            var nameRT = nameGO.GetComponent<RectTransform>();
            nameRT.anchorMin = new Vector2(0, 0.46f);
            nameRT.anchorMax = new Vector2(1, 1);
            nameRT.offsetMin = Vector2.zero;
            nameRT.offsetMax = Vector2.zero;
            var nameTmp = nameGO.GetComponent<TextMeshProUGUI>();
            nameTmp.text = $"<b>{meta.displayName}</b>";
            nameTmp.fontSize = 22;
            nameTmp.color = new Color(0.98f, 0.92f, 0.78f);
            nameTmp.alignment = TextAlignmentOptions.MidlineLeft;
            nameTmp.raycastTarget = false;

            // Details / Metadata
            var detailGO = new GameObject("Details", typeof(RectTransform), typeof(TextMeshProUGUI));
            detailGO.transform.SetParent(leftGO.transform, false);
            var dRT = detailGO.GetComponent<RectTransform>();
            dRT.anchorMin = new Vector2(0, 0);
            dRT.anchorMax = new Vector2(1, 0.46f);
            dRT.offsetMin = Vector2.zero;
            dRT.offsetMax = Vector2.zero;
            var dTmp = detailGO.GetComponent<TextMeshProUGUI>();
            dTmp.text = $"<color=#94A3B8>{meta.formattedDate}</color>   " +
                        $"<color=#FBBF24>Day {meta.dayNumber} ({meta.phaseName})</color>  •  " +
                        $"<color=#FCD34D>{meta.gold:N0} Gold</color>  •  " +
                        $"<color=#F87171>HP: {meta.currentHealth}/{meta.maxHealth}</color>  •  " +
                        $"<color=#A5B4FC>{meta.locationName}</color>";
            dTmp.fontSize = 14;
            dTmp.color = Color.white;
            dTmp.alignment = TextAlignmentOptions.MidlineLeft;
            dTmp.raycastTarget = false;

            // Right Actions Container
            var actionsGO = new GameObject("Actions", typeof(RectTransform));
            actionsGO.transform.SetParent(cardGO.transform, false);
            var actRT = actionsGO.GetComponent<RectTransform>();
            actRT.anchorMin = new Vector2(1, 0.5f);
            actRT.anchorMax = new Vector2(1, 0.5f);
            actRT.pivot = new Vector2(1, 0.5f);
            actRT.sizeDelta = new Vector2(340, 54);
            actRT.anchoredPosition = new Vector2(-16, 0);

            var actHlg = actionsGO.AddComponent<HorizontalLayoutGroup>();
            actHlg.spacing = 10;
            actHlg.childAlignment = TextAnchor.MiddleRight;
            actHlg.childControlWidth = false;
            actHlg.childControlHeight = true;
            actHlg.childForceExpandWidth = false;
            actHlg.childForceExpandHeight = true;

            bool isMainMenu = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenuScene";

            // 1. [LOAD] Button
            CreateMiniButton(actionsGO.transform, "Btn_Load", "Load", new Color(0.18f, 0.48f, 0.88f, 1f), 95, () =>
            {
                OnLoadSlotClicked(meta.saveId);
            });

            // 2. [OVERWRITE] Button (Only when in gameplay, not in Main Menu, and only when player is alive)
            var pCtx = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.IPlayerContext>();
            bool isDead = pCtx != null && pCtx.Health <= 0;
            if (!isMainMenu && !isDead)
            {
                CreateMiniButton(actionsGO.transform, "Btn_Overwrite", "Overwrite", new Color(0.80f, 0.54f, 0.15f, 1f), 115, () =>
                {
                    RequestOverwriteConfirmation(meta);
                });
            }

            // 3. [DELETE] Button
            CreateMiniButton(actionsGO.transform, "Btn_Delete", "Delete", new Color(0.78f, 0.22f, 0.22f, 1f), 95, () =>
            {
                RequestDeleteConfirmation(meta);
            });
        }

        private Button CreateMiniButton(Transform parent, string name, string label, Color bgColor, float width, UnityEngine.Events.UnityAction onClick)
        {
            var btnGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(parent, false);

            var rt = btnGO.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, 44);

            var le = btnGO.AddComponent<LayoutElement>();
            le.minWidth = width;
            le.preferredWidth = width;
            le.minHeight = 44;
            le.preferredHeight = 44;

            var img = btnGO.GetComponent<Image>();
            img.color = bgColor;

            var btn = btnGO.GetComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = bgColor;
            colors.highlightedColor = bgColor * 1.25f;
            colors.pressedColor = bgColor * 0.85f;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            var textGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGO.transform.SetParent(btnGO.transform, false);
            var tRT = textGO.GetComponent<RectTransform>();
            tRT.anchorMin = Vector2.zero;
            tRT.anchorMax = Vector2.one;
            tRT.sizeDelta = Vector2.zero;

            var tmp = textGO.GetComponent<TextMeshProUGUI>();
            tmp.text = $"<b>{label}</b>";
            tmp.fontSize = 15;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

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
        }

        private void CloseConfirmDialog()
        {
            pendingConfirmAction = null;
            if (confirmDialogRoot != null)
                confirmDialogRoot.SetActive(false);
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
            // 1. Root Modal Panel
            modalPanel = new GameObject("Panel_SavingSystem", typeof(RectTransform));
            modalPanel.transform.SetParent(canvasTr, false);
            var rootRT = modalPanel.GetComponent<RectTransform>();
            rootRT.anchorMin = Vector2.zero;
            rootRT.anchorMax = Vector2.one;
            rootRT.sizeDelta = Vector2.zero;

            // Backdrop
            var backdropGO = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            backdropGO.transform.SetParent(modalPanel.transform, false);
            var bdRT = backdropGO.GetComponent<RectTransform>();
            bdRT.anchorMin = Vector2.zero;
            bdRT.anchorMax = Vector2.one;
            bdRT.sizeDelta = Vector2.zero;
            var bdImg = backdropGO.GetComponent<Image>();
            bdImg.color = new Color(0.04f, 0.05f, 0.08f, 0.72f);
            backdropCloseButton = backdropGO.GetComponent<Button>();
            backdropCloseButton.onClick.AddListener(Close);

            // 2. Central Modal Board (16:9 Two-Column Rustic Wood Board)
            var cardGO = new GameObject("SaveModalCard", typeof(RectTransform), typeof(Image));
            cardGO.transform.SetParent(modalPanel.transform, false);
            cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.sizeDelta = new Vector2(1240, 692);
            cardRect.anchoredPosition = Vector2.zero;
            var cardImg = cardGO.GetComponent<Image>();
            WoodenBoardStyle.ApplyBoardBackground(cardImg);

            // 3. Plaque Title & Corner Close Button
            var plaqueTmp = WoodenBoardStyle.EnsurePlaqueTitle<TextMeshProUGUI>(cardGO.transform);
            if (plaqueTmp != null)
            {
                plaqueTmp.text = "SAVE & LOAD SYSTEM";
                plaqueTmp.fontSize = 21f;
                plaqueTmp.fontStyle = FontStyles.Bold;
                plaqueTmp.alignment = TextAlignmentOptions.Center;
            }

            var closeGO = new GameObject("Btn_XClose", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGO.transform.SetParent(cardGO.transform, false);
            var cRT = closeGO.GetComponent<RectTransform>();
            cRT.anchorMin = WoodenBoardStyle.CloseButtonAnchor;
            cRT.anchorMax = WoodenBoardStyle.CloseButtonAnchor;
            cRT.pivot = new Vector2(0.5f, 0.5f);
            cRT.sizeDelta = new Vector2(38, 38);
            cRT.anchoredPosition = Vector2.zero;
            var cImg = closeGO.GetComponent<Image>();
            cImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            cImg.type = Image.Type.Sliced;
            cImg.color = WoodenBoardStyle.BtnDanger;
            closeButton = closeGO.GetComponent<Button>();
            closeButton.onClick.AddListener(Close);

            var xTextGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            xTextGO.transform.SetParent(closeGO.transform, false);
            var xRT = xTextGO.GetComponent<RectTransform>();
            xRT.anchorMin = Vector2.zero;
            xRT.anchorMax = Vector2.one;
            xRT.sizeDelta = Vector2.zero;
            var xTmp = xTextGO.GetComponent<TextMeshProUGUI>();
            xTmp.text = "<b>X</b>";
            xTmp.fontSize = 18;
            xTmp.color = Color.white;
            xTmp.alignment = TextAlignmentOptions.Center;
            xTmp.raycastTarget = false;

            // 4. Left Column: New Save Form + Feedback Banner
            var newSaveSection = new GameObject("NewSaveSection", typeof(RectTransform), typeof(Image));
            newSaveSection.transform.SetParent(cardGO.transform, false);
            var nsRT = newSaveSection.GetComponent<RectTransform>();
            WoodenBoardStyle.SetAnchorRegion(nsRT,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, 0.250f),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, WoodenBoardStyle.LeftPaneMax.y),
                8f, 4f, 8f, 8f);
            var nsImg = newSaveSection.GetComponent<Image>();
            nsImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            nsImg.type = Image.Type.Sliced;
            nsImg.color = WoodenBoardStyle.DarkOakOverlay;

            var nsHeaderGO = new GameObject("NewSaveHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
            nsHeaderGO.transform.SetParent(newSaveSection.transform, false);
            var nshRT = nsHeaderGO.GetComponent<RectTransform>();
            nshRT.anchorMin = new Vector2(0.06f, 0.80f);
            nshRT.anchorMax = new Vector2(0.94f, 0.94f);
            nshRT.offsetMin = Vector2.zero;
            nshRT.offsetMax = Vector2.zero;
            var nshTmp = nsHeaderGO.GetComponent<TextMeshProUGUI>();
            nshTmp.text = "<b>CREATE NEW SAVE</b>";
            nshTmp.fontSize = 15;
            nshTmp.color = WoodenBoardStyle.TextGoldAccent;
            nshTmp.alignment = TextAlignmentOptions.Center;

            // Input Field inside Left Column
            var inputGO = new GameObject("InputField_SaveName", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inputGO.transform.SetParent(newSaveSection.transform, false);
            var inRT = inputGO.GetComponent<RectTransform>();
            inRT.anchorMin = new Vector2(0.06f, 0.56f);
            inRT.anchorMax = new Vector2(0.94f, 0.74f);
            inRT.offsetMin = Vector2.zero;
            inRT.offsetMax = Vector2.zero;
            var inImg = inputGO.GetComponent<Image>();
            inImg.color = WoodenBoardStyle.DarkOakInput;

            saveNameInputField = inputGO.GetComponent<TMP_InputField>();
            saveNameInputField.characterLimit = 25;

            // Text Component
            var textCompGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textCompGO.transform.SetParent(inputGO.transform, false);
            var tcRT = textCompGO.GetComponent<RectTransform>();
            tcRT.anchorMin = Vector2.zero;
            tcRT.anchorMax = Vector2.one;
            tcRT.sizeDelta = new Vector2(-16, 0);
            var tcTmp = textCompGO.GetComponent<TextMeshProUGUI>();
            tcTmp.fontSize = 15;
            tcTmp.color = WoodenBoardStyle.TextCream;
            tcTmp.alignment = TextAlignmentOptions.MidlineLeft;

            // Placeholder Component
            var phGO = new GameObject("Placeholder", typeof(RectTransform), typeof(TextMeshProUGUI));
            phGO.transform.SetParent(inputGO.transform, false);
            var phRT = phGO.GetComponent<RectTransform>();
            phRT.anchorMin = Vector2.zero;
            phRT.anchorMax = Vector2.one;
            phRT.sizeDelta = new Vector2(-16, 0);
            var phTmp = phGO.GetComponent<TextMeshProUGUI>();
            phTmp.text = "Save name...";
            phTmp.fontSize = 14;
            phTmp.color = WoodenBoardStyle.TextMutedWarm;
            phTmp.fontStyle = FontStyles.Italic;
            phTmp.alignment = TextAlignmentOptions.MidlineLeft;

            saveNameInputField.textComponent = tcTmp;
            saveNameInputField.placeholder = phTmp;
            saveNameInputField.onValueChanged.AddListener(UpdateCharCount);

            // Char count label
            var countGO = new GameObject("CharCount", typeof(RectTransform), typeof(TextMeshProUGUI));
            countGO.transform.SetParent(newSaveSection.transform, false);
            var cCountRT = countGO.GetComponent<RectTransform>();
            cCountRT.anchorMin = new Vector2(0.06f, 0.44f);
            cCountRT.anchorMax = new Vector2(0.94f, 0.54f);
            cCountRT.offsetMin = Vector2.zero;
            cCountRT.offsetMax = Vector2.zero;
            charCountText = countGO.GetComponent<TextMeshProUGUI>();
            charCountText.fontSize = 13;
            charCountText.color = WoodenBoardStyle.TextMutedWarm;
            charCountText.alignment = TextAlignmentOptions.MidlineRight;
            charCountText.text = "0/25";

            // Save New Button
            var saveBtnGO = new GameObject("Btn_SaveNew", typeof(RectTransform), typeof(Image), typeof(Button));
            saveBtnGO.transform.SetParent(newSaveSection.transform, false);
            var sRT = saveBtnGO.GetComponent<RectTransform>();
            sRT.anchorMin = new Vector2(0.06f, 0.16f);
            sRT.anchorMax = new Vector2(0.94f, 0.36f);
            sRT.offsetMin = Vector2.zero;
            sRT.offsetMax = Vector2.zero;

            var sImg = saveBtnGO.GetComponent<Image>();
            sImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            sImg.type = Image.Type.Sliced;
            sImg.color = WoodenBoardStyle.BtnPrimary;

            saveNewButton = saveBtnGO.GetComponent<Button>();
            saveNewButton.onClick.AddListener(OnSaveNewClicked);

            var sTxtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            sTxtGO.transform.SetParent(saveBtnGO.transform, false);
            var stRT = sTxtGO.GetComponent<RectTransform>();
            stRT.anchorMin = Vector2.zero;
            stRT.anchorMax = Vector2.one;
            stRT.sizeDelta = Vector2.zero;
            var sTmp = sTxtGO.GetComponent<TextMeshProUGUI>();
            sTmp.text = "<b>Save New</b>";
            sTmp.fontSize = 17;
            sTmp.color = Color.white;
            sTmp.alignment = TextAlignmentOptions.Center;
            sTmp.raycastTarget = false;

            // 5. Status Feedback Banner (Lower Left Column)
            var fbGO = new GameObject("FeedbackText", typeof(RectTransform), typeof(TextMeshProUGUI));
            fbGO.transform.SetParent(cardGO.transform, false);
            var fbRT = fbGO.GetComponent<RectTransform>();
            WoodenBoardStyle.SetAnchorRegion(fbRT,
                new Vector2(WoodenBoardStyle.LeftPaneMin.x, WoodenBoardStyle.LeftPaneMin.y),
                new Vector2(WoodenBoardStyle.LeftPaneMax.x, 0.240f),
                12f, 8f, 12f, 4f);
            statusFeedbackText = fbGO.GetComponent<TextMeshProUGUI>();
            statusFeedbackText.fontSize = 14;
            statusFeedbackText.alignment = TextAlignmentOptions.Center;
            statusFeedbackText.textWrappingMode = TextWrappingModes.Normal;
            statusFeedbackText.text = "";

            // 6. Scrollable List of Slots (Right Wide Plank Column)
            var scrollGO = new GameObject("ScrollSlots", typeof(RectTransform), typeof(ScrollRect), typeof(Image));
            scrollGO.transform.SetParent(cardGO.transform, false);
            var scRT = scrollGO.GetComponent<RectTransform>();
            WoodenBoardStyle.SetAnchorRegion(scRT, WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax, 10f, 8f, 10f, 8f);

            var scImg = scrollGO.GetComponent<Image>();
            scImg.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            scImg.type = Image.Type.Sliced;
            scImg.color = WoodenBoardStyle.DarkOakOverlay;

            var scrollRect = scrollGO.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = 25f;

            // Viewport
            var viewGO = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewGO.transform.SetParent(scrollGO.transform, false);
            var vRT = viewGO.GetComponent<RectTransform>();
            vRT.anchorMin = Vector2.zero;
            vRT.anchorMax = Vector2.one;
            vRT.sizeDelta = Vector2.zero;
            scrollRect.viewport = vRT;

            // Content Container
            var contentGO = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGO.transform.SetParent(viewGO.transform, false);
            slotsContentContainer = contentGO.transform;
            var cRT2 = contentGO.GetComponent<RectTransform>();
            cRT2.anchorMin = new Vector2(0, 1);
            cRT2.anchorMax = new Vector2(1, 1);
            cRT2.pivot = new Vector2(0.5f, 1);
            cRT2.sizeDelta = new Vector2(0, 0);

            var vlg = contentGO.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.spacing = 10;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGO.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = cRT2;

            // Empty State Text
            var emptyGO = new GameObject("EmptyStateText", typeof(RectTransform), typeof(TextMeshProUGUI));
            emptyGO.transform.SetParent(scrollGO.transform, false);
            var eRT = emptyGO.GetComponent<RectTransform>();
            eRT.anchorMin = Vector2.zero;
            eRT.anchorMax = Vector2.one;
            eRT.sizeDelta = Vector2.zero;
            var eTmp = emptyGO.GetComponent<TextMeshProUGUI>();
            eTmp.text = "<color=#64748B><i>No saved games found yet.\nEnter a name above and click <b>Save New</b> to record your progress!</i></color>";
            eTmp.fontSize = 18;
            eTmp.alignment = TextAlignmentOptions.Center;
            emptyStateText = emptyGO;
            emptyStateText.SetActive(false);

            // 7. Reusable Confirmation Dialog
            BuildConfirmDialog(cardGO.transform);

            modalPanel.SetActive(false);
        }

        private void BuildConfirmDialog(Transform parent)
        {
            confirmDialogRoot = new GameObject("ConfirmDialog", typeof(RectTransform), typeof(Image));
            confirmDialogRoot.transform.SetParent(parent, false);

            var rt = confirmDialogRoot.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;

            var img = confirmDialogRoot.GetComponent<Image>();
            img.color = new Color(0.02f, 0.03f, 0.05f, 0.88f); // Dark overlay

            // Card inside confirm dialog
            var boxGO = new GameObject("ConfirmBox", typeof(RectTransform), typeof(Image));
            boxGO.transform.SetParent(confirmDialogRoot.transform, false);
            var bRT = boxGO.GetComponent<RectTransform>();
            bRT.sizeDelta = new Vector2(560, 300);
            bRT.anchoredPosition = Vector2.zero;
            var bImg = boxGO.GetComponent<Image>();
            bImg.color = new Color(0.14f, 0.17f, 0.25f, 1f);

            var outline = boxGO.AddComponent<Outline>();
            outline.effectColor = new Color(0.85f, 0.65f, 0.25f, 0.9f);
            outline.effectDistance = new Vector2(2, -2);

            // Title
            var titleGO = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGO.transform.SetParent(boxGO.transform, false);
            var tRT = titleGO.GetComponent<RectTransform>();
            tRT.anchorMin = new Vector2(0, 1);
            tRT.anchorMax = new Vector2(1, 1);
            tRT.pivot = new Vector2(0.5f, 1);
            tRT.sizeDelta = new Vector2(-36, 48);
            tRT.anchoredPosition = new Vector2(0, -18);
            confirmTitleText = titleGO.GetComponent<TextMeshProUGUI>();
            confirmTitleText.fontSize = 24;
            confirmTitleText.color = new Color(0.96f, 0.88f, 0.72f);
            confirmTitleText.alignment = TextAlignmentOptions.Center;

            // Message
            var msgGO = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
            msgGO.transform.SetParent(boxGO.transform, false);
            var mRT = msgGO.GetComponent<RectTransform>();
            mRT.anchorMin = new Vector2(0, 0.5f);
            mRT.anchorMax = new Vector2(1, 0.5f);
            mRT.pivot = new Vector2(0.5f, 0.5f);
            mRT.sizeDelta = new Vector2(-48, 110);
            mRT.anchoredPosition = new Vector2(0, 8);
            confirmMessageText = msgGO.GetComponent<TextMeshProUGUI>();
            confirmMessageText.fontSize = 17;
            confirmMessageText.color = Color.white;
            confirmMessageText.alignment = TextAlignmentOptions.Center;

            // Buttons Container
            var btnBar = new GameObject("ButtonBar", typeof(RectTransform));
            btnBar.transform.SetParent(boxGO.transform, false);
            var bbRT = btnBar.GetComponent<RectTransform>();
            bbRT.anchorMin = new Vector2(0, 0);
            bbRT.anchorMax = new Vector2(1, 0);
            bbRT.pivot = new Vector2(0.5f, 0);
            bbRT.sizeDelta = new Vector2(-48, 52);
            bbRT.anchoredPosition = new Vector2(0, 20);

            var hlg = btnBar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 20;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            // Cancel Button
            var cancelGO = new GameObject("Btn_Cancel", typeof(RectTransform), typeof(Image), typeof(Button));
            cancelGO.transform.SetParent(btnBar.transform, false);
            var cImg = cancelGO.GetComponent<Image>();
            cImg.color = new Color(0.25f, 0.28f, 0.36f, 1f);
            confirmCancelButton = cancelGO.GetComponent<Button>();
            confirmCancelButton.onClick.AddListener(CloseConfirmDialog);

            var cTxtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            cTxtGO.transform.SetParent(cancelGO.transform, false);
            var ctRT = cTxtGO.GetComponent<RectTransform>();
            ctRT.anchorMin = Vector2.zero;
            ctRT.anchorMax = Vector2.one;
            ctRT.sizeDelta = Vector2.zero;
            var cTmp = cTxtGO.GetComponent<TextMeshProUGUI>();
            cTmp.text = "<b>Cancel</b>";
            cTmp.fontSize = 17;
            cTmp.color = Color.white;
            cTmp.alignment = TextAlignmentOptions.Center;
            cTmp.raycastTarget = false;

            // Action Button
            var actGO = new GameObject("Btn_ConfirmAction", typeof(RectTransform), typeof(Image), typeof(Button));
            actGO.transform.SetParent(btnBar.transform, false);
            var aImg = actGO.GetComponent<Image>();
            aImg.color = new Color(0.78f, 0.22f, 0.22f, 1f);
            confirmActionButton = actGO.GetComponent<Button>();
            confirmActionButton.onClick.AddListener(OnConfirmActionExecuted);

            var aTxtGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            aTxtGO.transform.SetParent(actGO.transform, false);
            var atRT = aTxtGO.GetComponent<RectTransform>();
            atRT.anchorMin = Vector2.zero;
            atRT.anchorMax = Vector2.one;
            atRT.sizeDelta = Vector2.zero;
            confirmActionBtnText = aTxtGO.GetComponent<TextMeshProUGUI>();
            confirmActionBtnText.text = "<b>Confirm</b>";
            confirmActionBtnText.fontSize = 17;
            confirmActionBtnText.color = Color.white;
            confirmActionBtnText.alignment = TextAlignmentOptions.Center;
            confirmActionBtnText.raycastTarget = false;

            confirmDialogRoot.SetActive(false);
        }

        #endregion
    }
}
