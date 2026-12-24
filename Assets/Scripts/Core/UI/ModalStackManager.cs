using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Centralized LIFO Modal Stack Manager guaranteeing single-window focus,
    /// strict LIFO dismissal, and race-free ESC key routing.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ModalStackManager : MonoBehaviour, IModalStackService
    {
        public static bool HasInstance => _instance != null && (!_isApplicationQuitting || !Application.isPlaying);
        private static bool _isApplicationQuitting = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStaticState()
        {
            _isApplicationQuitting = false;
            _instance = null;
        }

        public static ModalStackManager Instance
        {
            get
            {
                if (_isApplicationQuitting && Application.isPlaying) return null;

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<ModalStackManager>(FindObjectsInactive.Include);
                    if (_instance == null && (!_isApplicationQuitting || !Application.isPlaying))
                    {
                        var go = new GameObject("ModalStackManager");
                        _instance = go.AddComponent<ModalStackManager>();
                        if (Application.isPlaying)
                        {
                            DontDestroyOnLoad(go);
                        }
                    }
                }
                return _instance;
            }
        }
        private static ModalStackManager _instance;

        private readonly List<IModalWindow> _stack = new List<IModalWindow>();

        public int OpenModalCount
        {
            get
            {
                CleanDeadModals();
                return _stack.Count;
            }
        }

        public bool HasActiveModal
        {
            get
            {
                CleanDeadModals();
                return _stack.Count > 0;
            }
        }

        private void CleanDeadModals()
        {
            for (int i = _stack.Count - 1; i >= 0; i--)
            {
                var item = _stack[i];
                if (item == null || (item is UnityEngine.Object uObj && uObj == null) || !item.IsOpen)
                {
                    _stack.RemoveAt(i);
                }
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            ServiceLocator.Register<IModalStackService>(this);
        }

        private void Update()
        {
            bool escapePressed = false;

#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                escapePressed = true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                escapePressed = true;
            }
#endif

            if (escapePressed && Time.frameCount != UIModalHelper.LastFrameUIPanelClosed && HasActiveModal)
            {
                int lastIndex = _stack.Count - 1;
                var top = _stack[lastIndex];
                if (top == null || !top.CanDismissWithEscape)
                {
                    return;
                }

                if (top.TryHandleEscape())
                {
                    UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
                    return;
                }

                Pop();
            }
        }

        /// <summary>
        /// Registers and pushes an opened modal to the top of the LIFO stack.
        /// </summary>
        public void Push(IModalWindow modal)
        {
            if (modal == null) return;

            // Remove existing occurrence if already present
            _stack.Remove(modal);
            _stack.Add(modal);
        }

        /// <summary>
        /// Pops and closes the topmost active modal window.
        /// </summary>
        public void Pop()
        {
            if (_stack.Count == 0) return;

            int lastIndex = _stack.Count - 1;
            var top = _stack[lastIndex];
            _stack.RemoveAt(lastIndex);

            UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;

            if (top != null && top.IsOpen)
            {
                top.CloseModal();
            }
        }

        /// <summary>
        /// Removes a specific modal window from the stack (e.g. when closed via UI button).
        /// </summary>
        public void PopSpecific(IModalWindow modal)
        {
            if (modal == null) return;

            if (_stack.Remove(modal))
            {
                UIModalHelper.LastFrameUIPanelClosed = Time.frameCount;
            }
        }

        /// <summary>
        /// Dismisses all currently open modals in reverse order.
        /// </summary>
        public void CloseAll()
        {
            while (_stack.Count > 0)
            {
                Pop();
            }
        }

        /// <summary>
        /// Clears all modals from the stack without invoking callbacks.
        /// Useful during scene teardown and test harness resets.
        /// </summary>
        public void Clear()
        {
            _stack.Clear();
        }

        private void OnApplicationQuit()
        {
            _isApplicationQuitting = true;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                ServiceLocator.Unregister<IModalStackService>();
                _instance = null;
            }
        }
    }
}
