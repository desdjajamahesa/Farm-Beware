using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesCamera
{
    /// <summary>
    /// Centralized camera management singleton. Single source of truth for all camera state.
    /// Manages state machine (Gameplay/Trophy/Wardrobe), positioning, and component lifecycle.
    /// </summary>
    public class CameraManager : MonoBehaviour, ICameraService
    {
        #region Singleton
        private static CameraManager _instance;
        public static CameraManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    var found = FindObjectsByType<CameraManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    if (found != null && found.Length > 0)
                        _instance = found[0];
                }
                return _instance;
            }
            private set { _instance = value; }
        }
        #endregion

        public enum CameraMode
        {
            Gameplay,      // IsometricCameraController follows player
            TrophyMode,    // First-person trophy arrangement
            WardrobeMode,  // Side view of player at mirror
            Cinematic      // Timeline / PlayableDirector cinematic sequence
        }

        [Header("Camera References")]
        [Tooltip("Main gameplay camera (isometric).")]
        [SerializeField] private Camera mainCamera;

        [Tooltip("Unified isometric camera controller component.")]
        [SerializeField] private IsometricCameraController isometricCameraController;

        [Tooltip("Trophy first-person camera.")]
        [SerializeField] private Camera trophyCamera;

        [Tooltip("Wardrobe side-view camera.")]
        [SerializeField] private Camera wardrobeCamera;

        [Header("Transform Roots")]
        [Tooltip("Trophy system root transform (for local camera positioning).")]
        [SerializeField] private Transform trophySystemRoot;

        [Tooltip("Wardrobe root transform (for local camera positioning).")]
        [SerializeField] private Transform wardrobeRoot;


        public Camera MainCamera => mainCamera;
        public Camera TrophyCamera => trophyCamera;
        public Camera WardrobeCamera => wardrobeCamera;

        private CameraMode _currentMode = CameraMode.Gameplay;
        public CameraMode CurrentMode => _currentMode;

        public Vector3 CurrentShakeOffset { get; private set; } = Vector3.zero;
        public Quaternion CurrentShakeRotation { get; private set; } = Quaternion.identity;

        public void SetShakeOffset(Vector3 positionOffset, Quaternion rotationOffset)
        {
            CurrentShakeOffset = positionOffset;
            CurrentShakeRotation = rotationOffset;
        }

        public event System.Action<CameraMode> OnCameraModeChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            ServiceLocator.Register<ICameraService>(this);

            // Auto-resolve references if not wired in Inspector
            if (mainCamera == null)
                mainCamera = CameraCacheUtility.Main;

            if (isometricCameraController == null && mainCamera != null)
                isometricCameraController = mainCamera.GetComponent<IsometricCameraController>();


            // Enforce initial mode: gameplay cameras on, feature cameras off (both component and GameObject).
            if (mainCamera != null)
                mainCamera.enabled = true;
            if (isometricCameraController != null)
                isometricCameraController.enabled = true;
            if (trophyCamera != null)
            {
                trophyCamera.enabled = false;
                trophyCamera.gameObject.SetActive(false);
            }
            if (wardrobeCamera != null)
            {
                wardrobeCamera.enabled = false;
                wardrobeCamera.gameObject.SetActive(false);
            }

            // Gameplay mode is the only valid starting state
            _currentMode = CameraMode.Gameplay;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var player = ServiceLocator.Resolve<IPlayerContext>();
            if (player != null)
                player.RemoveInputLock("CameraModeLock");
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                ServiceLocator.Unregister<ICameraService>();
                Instance = null;
            }
        }

        #region ICameraService Implementation
        FarmBeware.Core.Runtime.CameraMode ICameraService.CurrentMode => (FarmBeware.Core.Runtime.CameraMode)(int)_currentMode;
        void ICameraService.SetMode(FarmBeware.Core.Runtime.CameraMode mode, Transform contextRoot)
        {
            SetMode((CameraMode)(int)mode, contextRoot);
        }
        #endregion

        /// <summary>
        /// Set camera mode with validation. Positions cameras, manages component lifecycle,
        /// locks input, and controls cursor. Prevents invalid transitions.
        /// </summary>
        public void SetMode(CameraMode mode, Transform contextRoot = null)
        {
            if (_currentMode == mode)
            {
                Debug.LogWarning($"[CameraManager] Already in {mode} mode.");
                return;
            }

            // Validate transition
            if (!IsValidTransition(_currentMode, mode))
            {
                Debug.LogError($"[CameraManager] Invalid transition: {_currentMode} → {mode}. Must return to Gameplay first.");
                return;
            }

            Debug.Log($"[CameraManager] Transitioning: {_currentMode} → {mode}");

            CameraMode previousMode = _currentMode;
            _currentMode = mode;

            switch (mode)
            {
                case CameraMode.Gameplay:
                    SetupGameplayMode();
                    break;
                case CameraMode.TrophyMode:
                    SetupTrophyMode(contextRoot);
                    break;
                case CameraMode.WardrobeMode:
                    SetupWardrobeMode(contextRoot);
                    break;
                case CameraMode.Cinematic:
                    SetupCinematicMode();
                    break;
            }

            OnCameraModeChanged?.Invoke(mode);
        }

        private bool IsValidTransition(CameraMode from, CameraMode to)
        {
            // Can always return to Gameplay or enter Cinematic
            if (to == CameraMode.Gameplay || to == CameraMode.Cinematic)
                return true;

            // Can enter Trophy/Wardrobe from Gameplay
            if (from == CameraMode.Gameplay && (to == CameraMode.TrophyMode || to == CameraMode.WardrobeMode))
                return true;

            return false;
        }

        private void SetupCinematicMode()
        {
            if (isometricCameraController != null)
                isometricCameraController.enabled = false;

            if (mainCamera != null)
                mainCamera.enabled = true;

            if (trophyCamera != null)
            {
                trophyCamera.enabled = false;
                trophyCamera.gameObject.SetActive(false);
            }
            if (wardrobeCamera != null)
            {
                wardrobeCamera.enabled = false;
                wardrobeCamera.gameObject.SetActive(false);
            }
        }

        private void SetupGameplayMode()
        {
            // Enable main camera + isometric controller
            if (mainCamera != null)
            {
                mainCamera.enabled = true;
                if (isometricCameraController != null)
                {
                    mainCamera.orthographic = isometricCameraController.isOrthographic;
                    if (isometricCameraController.orthographicSize > 0f)
                    {
                        mainCamera.orthographicSize = isometricCameraController.orthographicSize;
                    }
                }
            }

            if (isometricCameraController != null)
                isometricCameraController.enabled = true;

            // Disable feature cameras completely
            if (trophyCamera != null)
            {
                trophyCamera.enabled = false;
                trophyCamera.gameObject.SetActive(false);
            }

            if (wardrobeCamera != null)
            {
                wardrobeCamera.enabled = false;
                wardrobeCamera.gameObject.SetActive(false);
            }

            // Unlock input, keep cursor free
            var player = ServiceLocator.Resolve<IPlayerContext>();
            if (player != null)
            {
                player.RemoveInputLock("CameraModeLock");
                Debug.Log("[DEBUG] CameraManager successfully unlocked player input.");
            }
            else
            {
                Debug.LogWarning("[DEBUG] CameraManager could not find IPlayerContext to unlock!");
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Debug.Log("[CameraManager] Gameplay mode active");
        }

        private void SetupTrophyMode(Transform contextRoot)
        {
            if (trophyCamera == null)
            {
                Debug.LogError("[CameraManager] Trophy camera not assigned!");
                return;
            }

            // Use provided root or fallback to stored reference
            Transform root = contextRoot != null ? contextRoot : trophySystemRoot;
            if (root == null)
            {
                Debug.LogError("[CameraManager] Trophy system root not provided!");
                return;
            }

            // Disable main camera + isometric controller
            if (mainCamera != null)
                mainCamera.enabled = false;

            if (isometricCameraController != null)
                isometricCameraController.enabled = false;

            // Enable trophy camera GameObject and component
            trophyCamera.gameObject.SetActive(true);
            trophyCamera.enabled = true;

            // Ensure TrophyCamera uses calibrated framing if scene still has legacy uncalibrated offset
            if (Vector3.Distance(trophyCamera.transform.localPosition, new Vector3(0f, 1.1f, 1.9f)) < 0.1f)
            {
                trophyCamera.transform.localPosition = new Vector3(0.75f, 0.1f, 2.6f);
                trophyCamera.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                trophyCamera.fieldOfView = 58f;
            }

            // Lock input, free cursor
            var player = ServiceLocator.Resolve<IPlayerContext>();
            if (player != null)
                player.AddInputLock("CameraModeLock");

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Debug.Log("[CameraManager] Trophy mode active");
        }

        private void SetupWardrobeMode(Transform contextRoot)
        {
            if (wardrobeCamera == null)
            {
                Debug.LogError("[CameraManager] Wardrobe camera not assigned!");
                return;
            }

            // Use provided root or fallback to stored reference
            Transform root = contextRoot != null ? contextRoot : wardrobeRoot;
            if (root == null)
            {
                Debug.LogError("[CameraManager] Wardrobe root not provided!");
                return;
            }

            // Disable main camera + isometric controller
            if (mainCamera != null)
                mainCamera.enabled = false;

            if (isometricCameraController != null)
                isometricCameraController.enabled = false;

            // Enable wardrobe camera GameObject and component
            wardrobeCamera.gameObject.SetActive(true);
            wardrobeCamera.enabled = true;

            // Lock input, free cursor
            var player = ServiceLocator.Resolve<IPlayerContext>();
            if (player != null)
                player.AddInputLock("CameraModeLock");

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Debug.Log("[CameraManager] Wardrobe mode active");
        }

        /// <summary>
        /// Public API: Position player behind trophy camera (for teleport on mode enter).
        /// Called by TrophySystemManager after SetMode(TrophyMode).
        /// </summary>
        public void PositionPlayerBehindTrophyCamera()
        {
            var player = ServiceLocator.Resolve<IPlayerContext>();
            if (player == null || trophyCamera == null)
                return;

            Vector3 behind = trophyCamera.transform.position - trophyCamera.transform.forward * 0.4f;

            // Snap to ground
            if (Physics.Raycast(behind, Vector3.down, out RaycastHit hit, 5f))
                behind.y = hit.point.y + 1f;

            Rigidbody rb = player.GetPlayerComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.position = behind;
            }
            else
            {
                player.Transform.position = behind;
            }

            Debug.Log($"[CameraManager] Player positioned behind trophy camera: {behind}");
        }
    }
}
