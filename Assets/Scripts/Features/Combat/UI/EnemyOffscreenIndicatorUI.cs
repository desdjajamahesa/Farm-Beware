using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesCombat.UI
{
    /// <summary>
    /// UI manager for displaying screen-edge arrow indicators (off-screen indicators)
    /// that guide the player's attention toward monster positions during Night Brawl.
    /// </summary>
    public class EnemyOffscreenIndicatorUI : SingletonBehaviour<EnemyOffscreenIndicatorUI>
    {
        public static EnemyOffscreenIndicatorUI Instance
        {
            get => RawInstance;
            private set => RawInstance = value;
        }

        [Header("Settings")]
        [SerializeField] private float edgeMargin = 55f;
        [SerializeField] private GameObject arrowPrefab;

        private readonly Dictionary<EnemyBase, EnemyIndicatorArrow> activeIndicators = new Dictionary<EnemyBase, EnemyIndicatorArrow>();
        private readonly List<EnemyIndicatorArrow> freeArrows = new List<EnemyIndicatorArrow>();
        private readonly List<EnemyBase> toRemoveList = new List<EnemyBase>();
        private readonly HashSet<EnemyBase> currentOffscreenSet = new HashSet<EnemyBase>();
        private readonly HashSet<int> pulsingEnemies = new HashSet<int>();
        private Camera targetCamera;
        private Transform playerTransform;

        private void Awake()
        {
            if (!ClaimSingleton(persistAcrossScenes: false, destroyGameObjectOnDuplicate: true)) return;
            EnsurePlayerReference();
        }

        private void EnsurePlayerReference()
        {
            if (playerTransform == null)
            {
                var playerContext = ServiceLocator.Resolve<IPlayerContext>();
                if (playerContext != null && playerContext.Transform != null)
                {
                    playerTransform = playerContext.Transform;
                }
                else
                {
                    var playerObj = GameObject.FindWithTag("Player");
                    if (playerObj == null) playerObj = GameObject.Find("Player");
                    if (playerObj == null) playerObj = GameObject.Find("PlayerCapsule");
                    if (playerObj != null)
                    {
                        playerTransform = playerObj.transform;
                    }
                }
            }
        }

        private void OnEnable()
        {
            if (NightBrawlManager.Instance != null)
            {
                NightBrawlManager.Instance.OnEnemySpawned += HandleEnemySpawned;
            }
            EnsurePlayerReference();
        }

        private void OnDisable()
        {
            if (NightBrawlManager.HasInstance)
            {
                NightBrawlManager.Instance.OnEnemySpawned -= HandleEnemySpawned;
            }
            HideAllIndicators();
        }

        private void HandleEnemySpawned(EnemyBase enemy)
        {
            if (enemy != null)
            {
                pulsingEnemies.Add(enemy.GetInstanceID());
            }
        }

        private void LateUpdate()
        {
            // Acquire active camera
            if (targetCamera == null || !targetCamera.isActiveAndEnabled)
            {
                var cameraService = ServiceLocator.Resolve<ICameraService>();
                if (cameraService != null && cameraService.MainCamera != null)
                {
                    targetCamera = cameraService.MainCamera;
                }
                else
                {
                    targetCamera = CameraCacheUtility.Main;
                }
            }

            if (targetCamera == null)
            {
                HideAllIndicators();
                return;
            }

            // Strictly require player character reference (never fall back to camera position)
            EnsurePlayerReference();
            if (playerTransform == null)
            {
                HideAllIndicators();
                return;
            }

            // Hide all indicators if NightBrawlManager is inactive or no night brawl is running
            if (NightBrawlManager.Instance == null || !NightBrawlManager.Instance.IsNightBrawlActive)
            {
                HideAllIndicators();
                return;
            }

            var activeEnemies = NightBrawlManager.Instance.ActiveEnemies;
            if (activeEnemies == null || activeEnemies.Count == 0)
            {
                HideAllIndicators();
                return;
            }

            currentOffscreenSet.Clear();
            Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float halfWidth = (Screen.width * 0.5f) - edgeMargin;
            float halfHeight = (Screen.height * 0.5f) - edgeMargin;
            Vector3 playerPos = playerTransform.position;

            for (int i = 0; i < activeEnemies.Count; i++)
            {
                var enemy = activeEnemies[i];
                if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy) continue;

                Vector3 worldPos = enemy.transform.position + Vector3.up * 0.8f;
                Vector3 screenPos = targetCamera.WorldToScreenPoint(worldPos);

                // Correct coordinates if target is behind camera frustum
                bool isBehind = !targetCamera.orthographic && screenPos.z < 0;
                if (isBehind)
                {
                    screenPos.x = Screen.width - screenPos.x;
                    screenPos.y = Screen.height - screenPos.y;
                }

                // Validate camera depth bounds
                bool isWithinDepth = screenPos.z >= targetCamera.nearClipPlane && screenPos.z <= targetCamera.farClipPlane;

                // Check whether monster is already clearly visible within screen bounds
                bool isOnScreen = isWithinDepth && !isBehind &&
                                  screenPos.x >= edgeMargin && screenPos.x <= Screen.width - edgeMargin &&
                                  screenPos.y >= edgeMargin && screenPos.y <= Screen.height - edgeMargin;

                if (isOnScreen)
                {
                    pulsingEnemies.Remove(enemy.GetInstanceID());
                    continue;
                }

                currentOffscreenSet.Add(enemy);

                // Compute direction from screen center to target
                Vector2 fromCenter = new Vector2(screenPos.x, screenPos.y) - screenCenter;
                if (fromCenter.sqrMagnitude < 0.001f)
                {
                    fromCenter = Vector2.up;
                }

                // Intersect vector with screen bounds box
                float scaleX = Mathf.Abs(fromCenter.x) > 0.0001f ? (halfWidth / Mathf.Abs(fromCenter.x)) : 9999f;
                float scaleY = Mathf.Abs(fromCenter.y) > 0.0001f ? (halfHeight / Mathf.Abs(fromCenter.y)) : 9999f;
                float scale = Mathf.Min(scaleX, scaleY);
                Vector2 clampedEdgePos = screenCenter + fromCenter * scale;

                float angleDegrees = Mathf.Atan2(fromCenter.y, fromCenter.x) * Mathf.Rad2Deg;

                // Compute real-time planar XZ distance between player and enemy
                float distance = Vector2.Distance(
                    new Vector2(playerPos.x, playerPos.z),
                    new Vector2(worldPos.x, worldPos.z));

                bool isBoss = (enemy.enemyType == EnemyType.CyclopsTuberMaw ||
                               enemy.enemyType == EnemyType.TaroColossus ||
                               enemy.enemyType == EnemyType.TheRanger);

                bool shouldPulse = pulsingEnemies.Contains(enemy.GetInstanceID());

                // Get or create an indicator mapped specifically to this enemy instance
                if (!activeIndicators.TryGetValue(enemy, out var arrow))
                {
                    arrow = GetOrCreateFreeArrow();
                    activeIndicators[enemy] = arrow;
                }

                arrow.SetData(clampedEdgePos, angleDegrees, distance, isBoss, shouldPulse);
            }

            // Return arrows for enemies that are no longer off-screen or have died back to the free pool
            toRemoveList.Clear();
            foreach (var kvp in activeIndicators)
            {
                if (kvp.Key == null || kvp.Key.IsDead || !currentOffscreenSet.Contains(kvp.Key))
                {
                    toRemoveList.Add(kvp.Key);
                    if (kvp.Key != null)
                    {
                        pulsingEnemies.Remove(kvp.Key.GetInstanceID());
                    }
                    if (kvp.Value != null)
                    {
                        kvp.Value.Hide();
                        freeArrows.Add(kvp.Value);
                    }
                }
            }

            for (int r = 0; r < toRemoveList.Count; r++)
            {
                activeIndicators.Remove(toRemoveList[r]);
            }
        }

        private EnemyIndicatorArrow GetOrCreateFreeArrow()
        {
            if (freeArrows.Count > 0)
            {
                int lastIdx = freeArrows.Count - 1;
                var pooled = freeArrows[lastIdx];
                freeArrows.RemoveAt(lastIdx);
                if (pooled != null) return pooled;
            }

            GameObject obj;
            if (arrowPrefab != null)
            {
                obj = Instantiate(arrowPrefab, transform);
            }
            else
            {
                int id = activeIndicators.Count + freeArrows.Count;
                obj = new GameObject($"EnemyIndicator_{id}", typeof(RectTransform), typeof(CanvasGroup), typeof(EnemyIndicatorArrow));
                obj.transform.SetParent(transform, false);
            }

            return obj.GetComponent<EnemyIndicatorArrow>();
        }

        private void HideAllIndicators()
        {
            foreach (var kvp in activeIndicators)
            {
                if (kvp.Value != null)
                {
                    kvp.Value.Hide();
                    freeArrows.Add(kvp.Value);
                }
            }
            activeIndicators.Clear();

            for (int i = 0; i < freeArrows.Count; i++)
            {
                if (freeArrows[i] != null)
                {
                    freeArrows[i].Hide();
                }
            }
            pulsingEnemies.Clear();
        }
    }
}
