using FarmBeware.Core.Runtime;
using FeaturesInteraction;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using FarmBeware.Logic;
using FeaturesWardrobe;

namespace FeaturesWardrobe
{
    /// <summary>
    /// Wardrobe manager - delegates camera switching to CameraManager.
    /// Handles UI fading, player positioning, outfit changes, and mirror coordination.
    /// </summary>
    public class WardrobeManager : MonoBehaviour, IModalWindow
    {
        bool IModalWindow.IsOpen => isInWardrobeMode;
        bool IModalWindow.CanDismissWithEscape => true;
        void IModalWindow.OpenModal() => EnterWardrobeMode();
        void IModalWindow.CloseModal() => ExitWardrobeMode();
        #region Singleton
        private static WardrobeManager _instance;
        public static WardrobeManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    var found = FindObjectsByType<WardrobeManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    if (found != null && found.Length > 0)
                        _instance = found[0];
                }
                return _instance;
            }
            private set { _instance = value; }
        }
        #endregion

        [Header("Wardrobe System")]
        [Tooltip("Parent container (WardrobeRoot).")]
        [SerializeField] private Transform wardrobeRoot;

        [Tooltip("MirrorCamera component on the Mirror GameObject.")]
        [SerializeField] private MirrorCamera mirrorCamera;

        [Header("Fallback Camera (if CameraManager not available)")]
        [Tooltip("Main gameplay camera (untuk fallback disable).")]
        [SerializeField] private Camera mainCamera;

        [Tooltip("Wardrobe screen camera (untuk fallback enable/disable saja — pose diatur di scene).")]
        [SerializeField] private Camera wardrobeCamera;

        [Header("Wardrobe Player Placement")]
        [Tooltip("Exact world position of the player when inside wardrobe mode.")]
        [SerializeField] private Vector3 wardrobePlayerPosition = new Vector3(27.100000381469728f, 0.040000081062316897f, 21.040000915527345f);

        [Tooltip("Exact world rotation (Euler angles) of the player when inside wardrobe mode.")]
        [SerializeField] private Vector3 wardrobePlayerRotation = new Vector3(0f, 180f, 0f);

        [Header("Animation")]
        [Tooltip("Durasi UI fade in/out (detik).")]
        [SerializeField] private float uiFadeDuration = 0.3f;

        [Header("Mirror Fallback")]
        [Tooltip("Fallback anchor untuk posisi player jika MirrorCamera/MirrorSurface tidak ada.")]
        [SerializeField] private Transform mirrorFallbackAnchor;

        [Header("Player & Outfit")]
        private IPlayerContext PlayerContext => ServiceLocator.Resolve<IPlayerContext>();
        
        [SerializeField] private PlayerOutfit playerOutfit;
        
        [SerializeField] private HoverLabelController hoverLabelController;
        
        [SerializeField] private PlayerInteractor playerInteractor;
        
        public PlayerOutfit PlayerOutfitProp => playerOutfit;
        [SerializeField] private Transform playerHead;

        [Header("UI")]
        [SerializeField] private GameObject wardrobeUIPanel;
        [SerializeField] private CanvasGroup uiCanvasGroup;
        [SerializeField] private WardrobeUI wardrobeUI;

        [Header("Wardrobe Items Data")]
        [Tooltip("All available wardrobe items organized by category.")]
        [SerializeField] private List<FarmBeware.Logic.WardrobeItemData> allWardrobeItems = new List<FarmBeware.Logic.WardrobeItemData>();

        [Header("Chest Animation")]
        [Tooltip("Animator on the chest lid (child 'lid' of Wardrobe). Controls open/close animation via 'IsOpen' bool.")]
        [SerializeField] private Animator chestLidAnimator;

        private bool isInWardrobeMode;
        private static bool _isInWardrobeMode;
        public static bool IsInWardrobeMode
        {
            get => _isInWardrobeMode && Instance != null && Instance.isInWardrobeMode;
            private set => _isInWardrobeMode = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _isInWardrobeMode = false;
        }
        private Coroutine fadeCoroutine;
        private Vector3 playerOriginalPosition;
        private Quaternion playerOriginalRotation;
        private int previousHotbarIndex = -1;

        #region Public API

        public bool IsInWardrobeModeInstance => isInWardrobeMode;

        public void EnterWardrobeMode()
        {
            Debug.Log("[WardrobeManager] EnterWardrobeMode CALLED");

            if (isInWardrobeMode) return;

            var playerCtx = PlayerContext;
            if (playerCtx == null)
            {
                Debug.LogError("[WardrobeManager] PlayerContext still null at EnterWardrobeMode — wardrobe entry aborted gracefully.");
                return;
            }

            isInWardrobeMode = true;
            IsInWardrobeMode = true;

            IModalStackService modalStack = ServiceLocator.Resolve<IModalStackService>();
            if (modalStack == null && ModalStackManager.Instance != null) modalStack = ModalStackManager.Instance;
            modalStack?.Push(this);

            // 0. Unequip any held item / weapon so player stands in clean idle pose
            var player = GameObject.Find("Player");
            if (player != null)
            {
                var inventory = player.GetComponent<InventoryComponent>();
                if (inventory != null) previousHotbarIndex = inventory.selectedHotbarIndex;

                if (player.TryGetComponent<IEquipmentVisualService>(out var equipVisual))
                    equipVisual.DestroyCurrentWeapon();

                var anim = player.GetComponentInChildren<Animator>();
                if (anim != null)
                {
                    if (RuntimeUnityHelpers.HasAnimatorParameter(anim, "HasWeapon")) anim.SetBool("HasWeapon", false);
                    anim.SetBool("Idle", true);
                    anim.SetBool("Sprinting", false);
                    anim.SetFloat("Vel", 0f);
                }
            }

            // Resync live player + mirror with persisted outfit state on entry.
            if (playerOutfit != null && playerOutfit.currentOutfit != null)
                playerOutfit.ApplyOutfit(playerOutfit.currentOutfit);
            if (playerOutfit != null)
                playerOutfit.SetHatActive(playerOutfit.isHatEquipped);

            if (playerOutfit != null && playerOutfit.currentOutfit == null && playerOutfit.unlockedOutfits.Count > 0)
            {
                playerOutfit.currentOutfit = Instantiate(playerOutfit.unlockedOutfits[0]);
                Debug.Log($"[WardrobeManager] currentOutfit initialized from unlockedOutfits[0]: {playerOutfit.currentOutfit.outfitName}");
            }
            if (playerOutfit != null && playerOutfit.currentOutfit == null)
            {
                var defaultOutfit = ScriptableObject.CreateInstance<OutfitData>();
                defaultOutfit.topVariant = 0;
                defaultOutfit.bottomVariant = 0;
                defaultOutfit.shoesVariant = 0;
                defaultOutfit.hatVariant = 0;
                playerOutfit.currentOutfit = defaultOutfit;
                Debug.Log("[WardrobeManager] currentOutfit initialized as default (all variants 0)");
            }

            InitializeWardrobeItems();

            playerOriginalPosition = playerCtx.Transform.position;
            playerOriginalRotation = playerCtx.Transform.rotation;

            PositionPlayerToMirror();

            if (mirrorCamera != null)
            {
                mirrorCamera.EnsureInitialized();
                if (playerHead != null) mirrorCamera.SetPlayerTarget(playerHead);
            }

            var cameraService = ServiceLocator.Resolve<ICameraService>();
            if (cameraService != null)
            {
                cameraService.SetMode(CameraMode.WardrobeMode, wardrobeRoot);
            }
            else
            {
                Debug.LogWarning("[WardrobeManager] ICameraService not found! Using fallback camera control.");
                if (mainCamera != null) mainCamera.enabled = false;
                if (wardrobeCamera != null) wardrobeCamera.enabled = true;
                playerCtx.AddInputLock("CameraModeLock");
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (mirrorCamera != null)
            {
                mirrorCamera.EnableMirrorCamera(true);
                Debug.Log("[WardrobeManager] MirrorCamera enabled");
            }

            if (chestLidAnimator != null) chestLidAnimator.SetBool("IsOpen", true);
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            if (wardrobeUIPanel != null) wardrobeUIPanel.SetActive(true);
            if (wardrobeUI != null && wardrobeUI.gameObject != null) wardrobeUI.gameObject.SetActive(true);
            if (wardrobeUI != null) wardrobeUI.RefreshItemGrid();

            if (ItemDisplayUI.Instance != null)
            {
                ItemDisplayUI.Instance.HideInteractPrompt();
                ItemDisplayUI.Instance.HideWorldHover();
            }

            if (hoverLabelController != null)
            {
                hoverLabelController.HideIfShowing();
                hoverLabelController.ClearAll();
            }

            fadeCoroutine = StartCoroutine(FadeUI(true));
            SetUIRaycastBlocking(true);

            // Hide hotbar while in wardrobe (same pattern as trophy cabinet mode)
            if (InventoryManagerUI.Instance != null && InventoryManagerUI.Instance.playerHotbarContainer != null)
                InventoryManagerUI.Instance.playerHotbarContainer.gameObject.SetActive(false);

            if (wardrobeUI != null)
            {
                wardrobeUI.OnWardrobeClosed -= ExitWardrobeMode;
                wardrobeUI.OnWardrobeClosed += ExitWardrobeMode;
            }

            LogMirrorDiagnostics();
            Debug.Log("[WardrobeManager] Entered Wardrobe Mode");
        }

        public void ExitWardrobeMode()
        {
            Debug.Log("[DEBUG] ExitWardrobeMode CALLED.");
            if (!IsInWardrobeMode && !isInWardrobeMode) return;

            isInWardrobeMode = false;
            IsInWardrobeMode = false;

            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.PopSpecific(this);
            }

            if (chestLidAnimator != null) chestLidAnimator.SetBool("IsOpen", false);

            var camService = ServiceLocator.Resolve<ICameraService>();
            if (camService != null)
            {
                camService.SetMode(CameraMode.Gameplay, null);
            }
            else
            {
                if (wardrobeCamera != null) wardrobeCamera.enabled = false;
                if (mainCamera != null) mainCamera.enabled = true;
            }

            if (PlayerContext != null)
            {
                PlayerContext.RemoveInputLock("CameraModeLock");
                Debug.Log("[DEBUG] Forcefully unlocked PlayerContext CameraModeLock.");
            }

            if (wardrobeUI != null && wardrobeUI.gameObject != null) wardrobeUI.gameObject.SetActive(false);
            if (playerInteractor != null) playerInteractor.enabled = true;
            if (hoverLabelController != null) hoverLabelController.enabled = true;

            if (mirrorCamera != null)
            {
                mirrorCamera.EnableMirrorCamera(false);
                Debug.Log("[WardrobeManager] MirrorCamera disabled");
            }

            if (fadeCoroutine != null)
            {
                StopCoroutine(fadeCoroutine);
                fadeCoroutine = null;
            }

            if (uiCanvasGroup != null) uiCanvasGroup.alpha = 0f;
            if (wardrobeUIPanel != null) wardrobeUIPanel.SetActive(false);
            SetUIRaycastBlocking(false);

            var cg = wardrobeUI != null ? wardrobeUI.GetComponent<CanvasGroup>() : null;
            if (cg != null)
            {
                cg.alpha = 0f;
                cg.blocksRaycasts = false;
                cg.interactable = false;
            }

            var trophyService = ServiceLocator.Resolve<ITrophyService>();
            bool trophyOwnsHotbar = InventoryManagerUI.Instance != null &&
                InventoryManagerUI.Instance.currentStorageInventory != null &&
                trophyService != null && trophyService.IsInTrophyMode;
            if (!trophyOwnsHotbar && InventoryManagerUI.Instance != null &&
                InventoryManagerUI.Instance.playerHotbarContainer != null)
                InventoryManagerUI.Instance.playerHotbarContainer.gameObject.SetActive(true);

            if (wardrobeUI != null) wardrobeUI.OnWardrobeClosed -= ExitWardrobeMode;
            if (playerOutfit != null && playerOutfit.IsPreviewing) playerOutfit.Revert();

            int slotToRestore = previousHotbarIndex;
            previousHotbarIndex = -1;
            var player = GameObject.Find("Player");
            if (player != null && slotToRestore >= 0)
            {
                var inventory = player.GetComponent<InventoryComponent>();
                if (inventory != null) inventory.SelectHotbarSlot(slotToRestore);
                if (player.TryGetComponent<IEquipmentVisualService>(out var equipVisual))
                {
                    equipVisual.UpdateEquipmentVisual(slotToRestore);
                    Animator anim = player.GetComponentInChildren<Animator>();
                    if (anim != null && anim.isActiveAndEnabled &&
                        RuntimeUnityHelpers.HasAnimatorParameter(anim, "HasWeapon"))
                    {
                        anim.SetBool("HasWeapon", equipVisual.IsHoldingWeapon);
                    }
                }
            }

            Debug.Log("[DEBUG] ExitWardrobeMode FULLY EXECUTED.");
        }

        public void TryOnOutfit(OutfitData outfit)
        {
            if (outfit == null || playerOutfit == null) return;
            playerOutfit.TryOn(outfit);
        }

        public void PreviewDefault()
        {
            if (playerOutfit != null)
                playerOutfit.PreviewDefault();
        }

        public void CommitOutfit()
        {
            if (playerOutfit != null)
                playerOutfit.Commit();
        }

        public void RevertOutfit()
        {
            if (playerOutfit != null)
                playerOutfit.Revert();
        }

        private void SetUIRaycastBlocking(bool enabled)
        {
            if (uiCanvasGroup == null) return;
            uiCanvasGroup.interactable = enabled;
            uiCanvasGroup.blocksRaycasts = enabled;
        }

        private void LogMirrorDiagnostics()
        {
            bool mirrorReady = mirrorCamera != null && mirrorCamera.MirrorTexture != null;
            bool innerCamOn = mirrorCamera != null && mirrorCamera.MirrorCameraComponent != null && mirrorCamera.MirrorCameraComponent.enabled;
            bool targetOk = mirrorCamera != null && mirrorCamera.MirrorCameraComponent != null &&
                            mirrorCamera.MirrorCameraComponent.targetTexture == mirrorCamera.MirrorTexture;
            Debug.Log($"[Wardrobe] diag -> MirrorTexture={(mirrorReady ? "OK" : "NULL")} " +
                      $"| InnerCam.enabled={innerCamOn} " +
                      $"| targetTexture==RT={targetOk}");
        }

        #endregion

        #region Wardrobe Items Initialization

        private void InitializeWardrobeItems()
        {
            if (wardrobeUI == null) return;
            wardrobeUI.RefreshItemGrid();
        }

        #endregion

        #region Camera & UI Fade

        private IEnumerator FadeUI(bool fadeIn)
        {
            if (uiCanvasGroup == null) yield break;

            float startAlpha = fadeIn ? 0f : 1f;
            float targetAlpha = fadeIn ? 1f : 0f;
            float elapsed = 0f;

            while (elapsed < uiFadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / uiFadeDuration);
                uiCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, EaseInOutCubic(t));
                yield return null;
            }

            uiCanvasGroup.alpha = targetAlpha;

            fadeCoroutine = null;
        }

        private static float EaseInOutCubic(float t)
        {
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        }

        private void PositionPlayerToMirror()
        {
            var playerCtx = PlayerContext;
            if (playerCtx == null) return;

            Vector3 target = wardrobePlayerPosition != Vector3.zero 
                ? wardrobePlayerPosition 
                : new Vector3(27.100000381469728f, 0.040000081062316897f, 21.040000915527345f);
            Quaternion facingMirror = Quaternion.Euler(wardrobePlayerRotation);

            Transform pTransform = playerCtx.Transform;
            Rigidbody rb = pTransform.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.position = target;
                rb.rotation = facingMirror;
                pTransform.position = target;
                pTransform.rotation = facingMirror;
            }
            else
            {
                pTransform.position = target;
                pTransform.rotation = facingMirror;
            }

            Physics.SyncTransforms();
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            isInWardrobeMode = false;
            _isInWardrobeMode = false;

            // Self-healing: if references were lost, resolve them dynamically.
            if (playerOutfit == null) playerOutfit = FindFirstObjectByType<PlayerOutfit>();
            if (playerInteractor == null) playerInteractor = FindFirstObjectByType<PlayerInteractor>();
            if (hoverLabelController == null) hoverLabelController = FindFirstObjectByType<HoverLabelController>();
            if (wardrobeUI == null) wardrobeUI = FindFirstObjectByType<WardrobeUI>();
            if (mainCamera == null && CameraCacheUtility.Main != null) mainCamera = CameraCacheUtility.Main;
            if (mirrorCamera == null) mirrorCamera = FindFirstObjectByType<MirrorCamera>();
            if (playerHead == null && PlayerContext != null)
            {
                foreach (var t in PlayerContext.Transform.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.ToLower().Contains("head") && !t.name.ToLower().Contains("end") && t.GetComponent<SkinnedMeshRenderer>() == null)
                    {
                        playerHead = t;
                        break;
                    }
                }
            }

            // Enforce initial state: UI hidden, mirror cam off for performance.
            if (chestLidAnimator == null)
            {
                var lid = transform.Find("lid");
                if (lid != null)
                {
                    chestLidAnimator = lid.GetComponent<Animator>();
                    if (chestLidAnimator == null)
                    {
                        chestLidAnimator = lid.gameObject.AddComponent<Animator>();
                    }
                }
            }

            if (chestLidAnimator != null)
            {
                if (chestLidAnimator.runtimeAnimatorController == null)
                {
                    chestLidAnimator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("Wardrobe/ChestLidController");
                }
                chestLidAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                chestLidAnimator.SetBool("IsOpen", false);
            }

            if (mirrorCamera != null)
                mirrorCamera.EnableMirrorCamera(false);

            if (wardrobeUIPanel != null)
                wardrobeUIPanel.SetActive(false);
            if (uiCanvasGroup != null)
            {
                uiCanvasGroup.alpha = 0f;
                uiCanvasGroup.interactable = false;
                uiCanvasGroup.blocksRaycasts = false;
            }
        }

        private void OnDestroy()
        {
            if (isInWardrobeMode)
            {
                ExitWardrobeMode();
            }
            else if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.PopSpecific(this);
            }
            if (Instance == this)
            {
                Instance = null;
                _isInWardrobeMode = false;
            }
        }

        private void OnDisable()
        {
            if (isInWardrobeMode)
            {
                ExitWardrobeMode();
            }
            else if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.PopSpecific(this);
            }
            _isInWardrobeMode = false;
        }

        #endregion
    }
}