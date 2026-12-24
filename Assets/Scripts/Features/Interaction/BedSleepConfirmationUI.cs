using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;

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
                if (modalRoot != null && modalRoot.activeSelf) modalRoot.SetActive(false);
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
                RuntimeUnityHelpers.SafeDestroy(modalRoot);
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

        bool IModalWindow.TryHandleEscape()
        {
            if (Time.frameCount <= _openedFrame) return true;
            HandleCancel();
            return true;
        }

        private void Update()
        {
            if (modalRoot != null && modalRoot.activeSelf)
            {
                if (Time.frameCount <= _openedFrame) return;

                if (UnityEngine.InputSystem.Keyboard.current != null)
                {
                    var kb = UnityEngine.InputSystem.Keyboard.current;
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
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

            Canvas targetCanvas = CanvasHelper.ResolveMainUICanvas();
            if (targetCanvas == null) return;

            for (int i = targetCanvas.transform.childCount - 1; i >= 0; i--)
            {
                var child = targetCanvas.transform.GetChild(i);
                if (child.name == "SleepConfirmModalRoot") RuntimeUnityHelpers.SafeDestroy(child.gameObject);
            }

            modalRoot = ProceduralUIFactory.CreateContainer("SleepConfirmModalRoot", targetCanvas.transform, Vector2.zero, Vector2.one);

            var backdropObj = ProceduralUIFactory.CreatePanel("Backdrop", modalRoot.transform, Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.65f), raycastTarget: true);
            backdropButton = backdropObj.AddComponent<Button>();
            backdropButton.onClick.RemoveListener(HandleCancel);
            backdropButton.onClick.AddListener(HandleCancel);

            Vector2 center = new Vector2(0.5f, 0.5f);
            var cardObj = ProceduralUIFactory.CreatePanel("DialogCard", modalRoot.transform, center, center, new Color(0.12f, 0.14f, 0.18f, 0.96f), raycastTarget: true);
            ProceduralUIFactory.SetAnchoredRect(cardObj.GetComponent<RectTransform>(), center, center, center, Vector2.zero, new Vector2(680f, 380f));

            titleTextTmp = ProceduralUIFactory.CreateLabel("TitleText", cardObj.transform,
                new Vector2(0.06f, 0.78f), new Vector2(0.94f, 0.94f), "EARLY SLEEP WARNING",
                24f, new Color(1f, 0.78f, 0.25f), TextAlignmentOptions.Center, FontStyles.Bold);
            warningDetailsText = ProceduralUIFactory.CreateLabel("MessageText", cardObj.transform,
                new Vector2(0.08f, 0.28f), new Vector2(0.92f, 0.76f), string.Empty,
                18f, new Color(0.92f, 0.94f, 0.96f), TextAlignmentOptions.Center);

            var buttonsObj = ProceduralUIFactory.CreateContainer("ButtonRow", cardObj.transform, new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.24f));
            cancelButton = ProceduralUIFactory.CreateButton("CancelBtn", buttonsObj.transform,
                new Vector2(0f, 0f), new Vector2(0.48f, 1f), "<b>CANCEL (STAY)</b>",
                new Color(0.28f, 0.33f, 0.40f, 1f), 17f, Vector2.zero, Vector2.zero, out _, out _).GetComponent<Button>();
            cancelButton.onClick.AddListener(HandleCancel);

            confirmButton = ProceduralUIFactory.CreateButton("ConfirmBtn", buttonsObj.transform,
                new Vector2(0.52f, 0f), new Vector2(1f, 1f), "<b>SLEEP ANYWAY</b>",
                new Color(0.85f, 0.22f, 0.22f, 1f), 17f, Vector2.zero, Vector2.zero, out _, out _).GetComponent<Button>();
            confirmButton.onClick.AddListener(HandleConfirm);
        }
    }
}
