using System.Collections;
using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesCombat
{
    /// <summary>
    /// Physical world drop item tossed backward upon monster death, bounces on landing,
    /// displays a 2D billboard sprite icon, and magnetizes toward the player.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class WorldItemPickup : MonoBehaviour
    {
        [Header("Drop Data")]
        public ItemData item;
        public int quantity = 1;

        [Header("Pickup Settings")]
        [SerializeField] private float pickupRadius = 2.8f;
        [SerializeField] private float flySpeed = 11f;
        [SerializeField] private float bobSpeed = 3.5f;
        [SerializeField] private float bobHeight = 0.08f;

        [Header("Visual Settings")]
        [Tooltip("Target ukuran diameter ikon drop di dunia (meter). Default: 0.40m (40 cm) agar proporsional dan tidak lebih besar dari player.")]
        [SerializeField] private float desiredIconSize = 0.40f;

        private Transform playerTransform;
        private InventoryComponent playerInventory;
        public InventoryComponent TargetInventory
        {
            get => playerInventory;
            set => playerInventory = value;
        }
        private Camera mainCam;
        private bool isFlyingToPlayer = false;
        private bool isTossing = false;
        private Vector3 startPos;
        private GameObject iconBillboardGO;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Color DefaultDropColor = new Color(0.95f, 0.75f, 0.2f);
        private static MaterialPropertyBlock _sharedSpawnBlock;
        private static readonly System.Collections.Generic.Stack<WorldItemPickup> _pickupPool = new System.Collections.Generic.Stack<WorldItemPickup>(32);
        private bool _isPooled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _sharedSpawnBlock = null;
            _pickupPool.Clear();
        }

        private void Start()
        {
            startPos = transform.position;
            mainCam = CameraCacheUtility.Main;
            FindPlayer();

            var col = GetComponent<SphereCollider>();
            if (col != null)
            {
                col.isTrigger = true;
                col.radius = pickupRadius;
            }

            SetupVisual();
        }

        public void SetupVisual()
        {
            if (item == null || item.itemIcon == null) return;

            SpriteRenderer sr;
            if (iconBillboardGO == null)
            {
                iconBillboardGO = new GameObject("IconBillboard");
                iconBillboardGO.transform.SetParent(transform, false);
                iconBillboardGO.transform.localPosition = Vector3.up * 0.25f;

                sr = iconBillboardGO.AddComponent<SpriteRenderer>();
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sr.receiveShadows = false;
                sr.sortingOrder = 5;
            }
            else
            {
                sr = iconBillboardGO.GetComponent<SpriteRenderer>();
            }

            if (sr != null)
            {
                sr.sprite = item.itemIcon;

                // Compute scale so world-space icon size stays proportional (~0.40m / 40 cm)
                // regardless of sprite resolution (1024x1024, etc.) or root GameObject scale.
                float spriteUnscaledSize = Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y);
                if (spriteUnscaledSize > 0.001f)
                {
                    float parentScale = Mathf.Max(transform.lossyScale.x, 0.001f);
                    float targetScale = (desiredIconSize / parentScale) / spriteUnscaledSize;
                    iconBillboardGO.transform.localScale = Vector3.one * targetScale;
                }
                else
                {
                    iconBillboardGO.transform.localScale = Vector3.one * 0.04f;
                }
            }

            // Hide sphere mesh renderer so the icon serves as the primary visual
            var meshR = GetComponent<MeshRenderer>();
            if (meshR != null)
            {
                meshR.enabled = false;
            }
        }

        public void Toss(Vector3 tossDirection, float tossDistance = 2.4f, float duration = 0.48f)
        {
            StartCoroutine(RoutineTossArc(tossDirection, tossDistance, duration));
        }

        private IEnumerator RoutineTossArc(Vector3 tossDirection, float tossDistance, float duration)
        {
            isTossing = true;
            Vector3 origin = transform.position;

            // Ensure horizontal direction
            tossDirection.y = 0f;
            if (tossDirection.sqrMagnitude < 0.001f)
            {
                tossDirection = -Vector3.forward;
            }
            tossDirection.Normalize();

            Vector3 destination = origin + tossDirection * tossDistance;

            // Find ground elevation via raycast
            if (Physics.Raycast(destination + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f))
            {
                destination.y = hit.point.y + 0.15f;
            }
            else
            {
                destination.y = origin.y;
            }

            float arcHeight = 1.35f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // Parabola: 4 * h * t * (1 - t)
                float currentY = Mathf.Sin(t * Mathf.PI) * arcHeight;
                Vector3 currentXZ = Vector3.Lerp(origin, destination, t);
                transform.position = new Vector3(currentXZ.x, Mathf.Lerp(origin.y, destination.y, t) + currentY, currentXZ.z);

                yield return null;
            }

            // Mini bounce after hitting the ground
            float bounceDuration = 0.16f;
            float bounceHeight = 0.30f;
            float bounceElapsed = 0f;
            Vector3 bounceOrigin = destination;
            Vector3 bounceDestination = destination + tossDirection * 0.35f;

            while (bounceElapsed < bounceDuration)
            {
                bounceElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(bounceElapsed / bounceDuration);
                float currentY = Mathf.Sin(t * Mathf.PI) * bounceHeight;
                Vector3 currentXZ = Vector3.Lerp(bounceOrigin, bounceDestination, t);
                transform.position = new Vector3(currentXZ.x, bounceDestination.y + currentY, currentXZ.z);
                yield return null;
            }

            transform.position = bounceDestination;
            startPos = transform.position;
            isTossing = false;
        }

        private void FindPlayer()
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null)
            {
                player = GameObject.Find("Player");
            }
            if (player != null)
            {
                playerTransform = player.transform;
                playerInventory = player.GetComponent<InventoryComponent>();
            }
        }

        public bool CanPlayerPickUp()
        {
            if (item == null || quantity <= 0) return false;
            if (playerInventory == null) FindPlayer();
            return playerInventory != null && playerInventory.HasSpaceFor(item, quantity);
        }

        private void Update()
        {
            // Billboard icon facing the camera
            if (iconBillboardGO != null)
            {
                if (mainCam == null || !mainCam.isActiveAndEnabled) mainCam = CameraCacheUtility.Main;
                if (mainCam != null)
                {
                    iconBillboardGO.transform.rotation = mainCam.transform.rotation;
                }
            }

            if (isTossing) return;

            if (playerTransform == null)
            {
                FindPlayer();
                return;
            }

            float dist = Vector3.Distance(transform.position, playerTransform.position);

            if (isFlyingToPlayer)
            {
                // If inventory suddenly becomes full mid-flight, cancel flight so item is not lost
                if (!CanPlayerPickUp())
                {
                    isFlyingToPlayer = false;
                    startPos = transform.position;
                    return;
                }

                Vector3 targetPos = playerTransform.position + Vector3.up * 0.9f;
                transform.position = Vector3.MoveTowards(transform.position, targetPos, flySpeed * Time.deltaTime);

                if (Vector3.Distance(transform.position, targetPos) < 0.35f)
                {
                    Collect();
                }
            }
            else
            {
                // Idle gentle hover
                float yOffset = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
                transform.position = startPos + new Vector3(0f, yOffset, 0f);

                if (dist <= pickupRadius && CanPlayerPickUp())
                {
                    isFlyingToPlayer = true;
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (isTossing) return;

            if (other.CompareTag("Player") || other.GetComponent<IPlayerContext>() != null)
            {
                if (CanPlayerPickUp())
                {
                    isFlyingToPlayer = true;
                }
            }
        }

        private void Collect()
        {
            if (playerInventory == null) FindPlayer();

            if (playerInventory != null && item != null)
            {
                // Full-inventory protection: never destroy or partially add when full
                if (!playerInventory.CanAddItemFully(item, quantity))
                {
                    isFlyingToPlayer = false;
                    startPos = transform.position;
                    return;
                }

                int remainder = playerInventory.AddItemReturningRemainder(item, quantity);
                int addedCount = quantity - remainder;
                if (remainder == 0)
                {
                    if (FloatingCombatTextManager.Instance != null && playerTransform != null)
                    {
                        FloatingCombatTextManager.Instance.SpawnText(
                            playerTransform.position + Vector3.up * 1.5f,
                            $"+{addedCount} {item.itemName}",
                            new Color(0.95f, 0.85f, 0.25f));
                    }
                    ReturnToPool();
                }
                else
                {
                    quantity = remainder;
                    isFlyingToPlayer = false;
                    startPos = transform.position;
                }
            }
        }

        private void ReturnToPool()
        {
            if (_isPooled) return;
            StopAllCoroutines();
            isTossing = false;
            isFlyingToPlayer = false;
            item = null;
            quantity = 0;
            playerTransform = null;
            playerInventory = null;
            if (iconBillboardGO != null) iconBillboardGO.SetActive(false);
            _isPooled = true;
            gameObject.SetActive(false);
            _pickupPool.Push(this);
        }

        /// <summary>
        /// Helper for spawning a world item drop at a position with a backward toss (reuses pooled instances).
        /// </summary>
        public static WorldItemPickup Spawn(Vector3 position, ItemData item, int quantity, Vector3 tossDirection = default)
        {
            if (item == null || quantity <= 0) return null;

            WorldItemPickup pickup = null;
            while (_pickupPool.Count > 0 && pickup == null)
            {
                WorldItemPickup candidate = _pickupPool.Pop();
                if (candidate != null && candidate.gameObject != null)
                {
                    pickup = candidate;
                }
            }

            GameObject go;
            if (pickup == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pickup = go.AddComponent<WorldItemPickup>();
            }
            else
            {
                go = pickup.gameObject;
                pickup._isPooled = false;
                pickup.StopAllCoroutines();
                pickup.isTossing = false;
                pickup.isFlyingToPlayer = false;
                pickup.playerTransform = null;
                pickup.playerInventory = null;
                go.SetActive(true);
            }

            go.name = $"Drop_{item.itemName}";
            go.transform.position = position + Vector3.up * 0.4f;
            go.transform.localScale = Vector3.one;
            pickup.startPos = go.transform.position;

            if (pickup.iconBillboardGO != null) pickup.iconBillboardGO.SetActive(true);

            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                if (_sharedSpawnBlock == null)
                {
                    _sharedSpawnBlock = new MaterialPropertyBlock();
                }

                r.GetPropertyBlock(_sharedSpawnBlock);
                _sharedSpawnBlock.SetColor(BaseColorId, DefaultDropColor);
                _sharedSpawnBlock.SetColor(ColorId, DefaultDropColor);
                r.SetPropertyBlock(_sharedSpawnBlock);
            }

            pickup.item = item;
            pickup.quantity = quantity;
            pickup.SetupVisual();

            if (tossDirection != default)
            {
                pickup.Toss(tossDirection, Random.Range(1.8f, 2.7f), Random.Range(0.42f, 0.52f));
            }

            return pickup;
        }
    }
}
