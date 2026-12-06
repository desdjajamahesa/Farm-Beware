using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;

namespace FeaturesInteraction
{
    /// <summary>
    /// Modal dialog displayed when the player attempts to sleep early during daytime
    /// while crops in the farmland are about to ripen.
    /// Provides confirmation options: "Sleep Anyway" or "Cancel".
    /// </summary>
    public class BedSleepConfirmationUI : MonoBehaviour, IModalWindow
    {
        private static BedSleepConfirmationUI _instance;
        private static bool _isQuitting = false;
        public static bool HasInstance => _instance != null && (!_isQuitting || !Application.isPlaying);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
        }

        private GameObject modalRoot;
        private TextMeshProUGUI titleTextTmp;
        private TextMeshProUGUI warningDetailsText;
        private Button backdropButton;
        private Button cancelButton;
        private Button confirmButton;
        private Action onConfirmAction;
        private Action onCancelAction;
        private bool _isModalOpen = false;
        private int _openedFrame = -1;

        bool IModalWindow.IsOpen => modalRoot != null && modalRoot.activeSelf;
        bool IModalWindow.CanDismissWithEscape => true;
        void IModalWindow.OpenModal() => modalRoot?.SetActive(true);
        void IModalWindow.CloseModal() => HandleCancel();

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        public static void Show(string cropSummary, Action onConfirm, Action onCancel = null)
        {
            if (!Application.isPlaying) _isQuitting = false;
            if (_isQuitting) return;

            if (_instance == null)
            {
                _instance = FindFirstObjectByType<BedSleepConfirmationUI>(FindObjectsInactive.Include);
            }
            if (_instance == null && !_isQuitting)
            {
                var go = new GameObject("BedSleepConfirmationUI");
                _instance = go.AddComponent<BedSleepConfirmationUI>();
                if (Application.isPlaying)
                {
                    DontDestroyOnLoad(go);
                }
            }

            if (_instance != null)
            {
                _instance.DisplayModal(cropSummary, onConfirm, onCancel);
            }
        }

        private void DisplayModal(string cropSummary, Action onConfirm, Action onCancel)
        {
            onConfirmAction = onConfirm;
            onCancelAction = onCancel;

            EnsureUIHierarchy();

            if (titleTextTmp != null)
            {
                titleTextTmp.text = string.IsNullOrEmpty(cropSummary) ? "SLEEP UNTIL NIGHTFALL" : "EARLY SLEEP WARNING";
            }

            if (warningDetailsText != null)
            {
                if (!string.IsNullOrEmpty(cropSummary))
                {
                    warningDetailsText.text =
                        $"Your crops are almost ready for harvest:\n" +
                        $"<color=#FBBF24><b>{cropSummary}</b></color>\n\n" +
                        $"Sleeping early will immediately start the <color=#EF4444><b>Night Phase</b></color> and pause daytime crop growth.\n\n" +
                        $"Do you still want to go to sleep?";
                }
                else
                {
                    warningDetailsText.text =
                        $"Sleeping now will fast-forward the remaining daytime hours and immediately initiate the <color=#EF4444><b>Night Phase</b></color>.\n\n" +
                        $"Do you want to sleep until Nightfall?";
                }
            }

            if (modalRoot != null)
            {
                modalRoot.transform.SetAsLastSibling();
                modalRoot.SetActive(true);
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (ModalStackManager.Instance != null) ModalStackManager.Instance.Push(this);
            _isModalOpen = true;
            _openedFrame = Time.frameCount;
            UIModalHelper.IsSaveUIOpen = true;
            ServiceLocator.Resolve<IPlayerContext>()?.AddInputLock("BedSleepConfirmationUI");
        }

        private void CloseModal()
        {
            if (modalRoot != null)
            {
                modalRoot.SetActive(false);
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.PopSpecific(this);
            }
            _isModalOpen = false;
            UIModalHelper.IsSaveUIOpen = false;
            UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
            ServiceLocator.Resolve<IPlayerContext>()?.RemoveInputLock("BedSleepConfirmationUI");
        }

        private void OnDisable()
        {
            ReleaseModalStateOnTeardown();
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void ReleaseModalStateOnTeardown()
        {
            if (_isModalOpen)
            {
                _isModalOpen = false;
                UIModalHelper.IsSaveUIOpen = false;
                ServiceLocator.Resolve<IPlayerContext>()?.RemoveInputLock("BedSleepConfirmationUI");
            }
            onConfirmAction = null;
            onCancelAction = null;
            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.PopSpecific(this);
            }
        }

        private void OnDestroy()
        {
            UnbindUIListeners();
            ReleaseModalStateOnTeardown();
            if (modalRoot != null)
            {
                if (Application.isPlaying)
                    Destroy(modalRoot);
                else
                    DestroyImmediate(modalRoot);
                modalRoot = null;
            }
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void UnbindUIListeners()
        {
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveListener(HandleCancel);
            }
            if (cancelButton != null)
            {
                cancelButton.onClick.RemoveListener(HandleCancel);
            }
            if (confirmButton != null)
            {
                confirmButton.onClick.RemoveListener(HandleConfirm);
            }
        }

        private void Update()
        {
            if (modalRoot != null && modalRoot.activeSelf)
            {
                if (Time.frameCount <= _openedFrame) return;

                if (UnityEngine.InputSystem.Keyboard.current != null)
                {
                    var kb = UnityEngine.InputSystem.Keyboard.current;
                    if (kb.escapeKey.wasPressedThisFrame)
                    {
                        HandleCancel();
                    }
                    else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                    {
                        HandleConfirm();
                    }
                }
            }
        }

        private void HandleConfirm()
        {
            var action = onConfirmAction;
            CloseModal();
            action?.Invoke();
        }

        private void HandleCancel()
        {
            var action = onCancelAction;
            CloseModal();
            action?.Invoke();
        }

        private void EnsureUIHierarchy()
        {
            if (modalRoot != null) return;

            Canvas targetCanvas = GameObject.Find("UI_Canvas")?.GetComponent<Canvas>();
            if (targetCanvas == null)
            {
                var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                foreach (var c in canvases)
                {
                    if (c.gameObject.name == "VehicleDrivingCanvas" || c.gameObject.name == "CropCountdownContainer") continue;
                    if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        targetCanvas = c;
                        break;
                    }
                }
            }

            if (targetCanvas == null)
            {
                var canvasObj = new GameObject("BedSleepCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                targetCanvas = canvasObj.GetComponent<Canvas>();
                targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                targetCanvas.sortingOrder = 950;
                var scaler = canvasObj.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
            }

            // Clean up any existing or duplicate SleepConfirmModalRoot objects
            for (int i = targetCanvas.transform.childCount - 1; i >= 0; i--)
            {
                var child = targetCanvas.transform.GetChild(i);
                if (child.name == "SleepConfirmModalRoot")
                {
                    DestroyImmediate(child.gameObject);
                }
            }

            // Modal Root Container
            modalRoot = new GameObject("SleepConfirmModalRoot", typeof(RectTransform));
            modalRoot.transform.SetParent(targetCanvas.transform, false);
            var rootRt = modalRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Semi-transparent Backdrop
            var backdropObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            backdropObj.transform.SetParent(modalRoot.transform, false);
            var backdropRt = backdropObj.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            var backdropImg = backdropObj.GetComponent<Image>();
            backdropImg.color = new Color(0f, 0f, 0f, 0.65f);
            backdropImg.raycastTarget = true;
            backdropButton = backdropObj.GetComponent<Button>();
            backdropButton.onClick.RemoveListener(HandleCancel);
            backdropButton.onClick.AddListener(HandleCancel);

            // Dialog Panel Card
            var cardObj = new GameObject("DialogCard", typeof(RectTransform), typeof(Image));
            cardObj.transform.SetParent(modalRoot.transform, false);
            var cardRt = cardObj.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(680f, 380f);
            var cardImg = cardObj.GetComponent<Image>();
            cardImg.color = new Color(0.12f, 0.14f, 0.18f, 0.96f);
            cardImg.raycastTarget = true;

            // Title Text
            var titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(cardObj.transform, false);
            var titleRt = titleObj.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.06f, 0.78f);
            titleRt.anchorMax = new Vector2(0.94f, 0.94f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;
            titleTextTmp = titleObj.GetComponent<TextMeshProUGUI>();
            var defaultFont = GetFontAsset();
            if (defaultFont != null) titleTextTmp.font = defaultFont;
            titleTextTmp.fontSize = 24f;
            titleTextTmp.fontStyle = FontStyles.Bold;
            titleTextTmp.color = new Color(1f, 0.78f, 0.25f);
            titleTextTmp.alignment = TextAlignmentOptions.Center;
            titleTextTmp.raycastTarget = false;
            titleTextTmp.text = "EARLY SLEEP WARNING";

            // Body Message
            var msgObj = new GameObject("MessageText", typeof(RectTransform), typeof(TextMeshProUGUI));
            msgObj.transform.SetParent(cardObj.transform, false);
            var msgRt = msgObj.GetComponent<RectTransform>();
            msgRt.anchorMin = new Vector2(0.08f, 0.28f);
            msgRt.anchorMax = new Vector2(0.92f, 0.76f);
            msgRt.offsetMin = Vector2.zero;
            msgRt.offsetMax = Vector2.zero;
            warningDetailsText = msgObj.GetComponent<TextMeshProUGUI>();
            if (defaultFont != null) warningDetailsText.font = defaultFont;
            warningDetailsText.fontSize = 18f;
            warningDetailsText.color = new Color(0.92f, 0.94f, 0.96f);
            warningDetailsText.alignment = TextAlignmentOptions.Center;
            warningDetailsText.textWrappingMode = TextWrappingModes.Normal;
            warningDetailsText.raycastTarget = false;

            // Buttons Container
            var buttonsObj = new GameObject("ButtonRow", typeof(RectTransform));
            buttonsObj.transform.SetParent(cardObj.transform, false);
            var btnsRt = buttonsObj.GetComponent<RectTransform>();
            btnsRt.anchorMin = new Vector2(0.08f, 0.06f);
            btnsRt.anchorMax = new Vector2(0.92f, 0.24f);
            btnsRt.offsetMin = Vector2.zero;
            btnsRt.offsetMax = Vector2.zero;

            // Cancel Button (Left)
            cancelButton = CreateButton(buttonsObj.transform, "CancelBtn", "CANCEL (STAY)",
                new Vector2(0f, 0f), new Vector2(0.48f, 1f),
                new Color(0.28f, 0.33f, 0.40f, 1f), HandleCancel);

            // Confirm Button (Right)
            confirmButton = CreateButton(buttonsObj.transform, "ConfirmBtn", "SLEEP ANYWAY",
                new Vector2(0.52f, 0f), new Vector2(1f, 1f),
                new Color(0.85f, 0.22f, 0.22f, 1f), HandleConfirm);
        }

        private static TMP_FontAsset GetFontAsset()
        {
            if (TMP_Settings.defaultFontAsset != null)
                return TMP_Settings.defaultFontAsset;

            var existing = FindFirstObjectByType<TextMeshProUGUI>();
            return existing != null ? existing.font : null;
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            var btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            var btnRt = btnObj.GetComponent<RectTransform>();
            btnRt.anchorMin = anchorMin;
            btnRt.anchorMax = anchorMax;
            btnRt.offsetMin = Vector2.zero;
            btnRt.offsetMax = Vector2.zero;

            var img = btnObj.GetComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = true;

            var btn = btnObj.GetComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = bgColor;
            colors.highlightedColor = bgColor * 1.25f;
            colors.pressedColor = bgColor * 0.8f;
            btn.colors = colors;
            btn.targetGraphic = img;
            if (onClick != null)
            {
                btn.onClick.RemoveListener(onClick);
                btn.onClick.AddListener(onClick);
            }

            var lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(btnObj.transform, false);
            var lblRt = lblObj.GetComponent<RectTransform>();
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = Vector2.zero;
            lblRt.offsetMax = Vector2.zero;

            var tmp = lblObj.GetComponent<TextMeshProUGUI>();
            var font = GetFontAsset();
            if (font != null) tmp.font = font;
            tmp.text = $"<b>{label}</b>";
            tmp.fontSize = 17f;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false; // CRITICAL: Must be false so button image receives pointer clicks!
            return btn;
        }
    }
}
