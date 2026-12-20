using System.Collections.Generic;
using FarmBeware.Core.Runtime;
using UnityEngine;

namespace FeaturesCombat
{
    /// <summary>
    /// Centralized Object Pooling manager for the 6 Night Brawl monster variants.
    /// Eliminates lag spikes and runtime garbage collection (Zero-Allocation)
    /// by recycling defeated monster entities instead of repeated Destroy/Instantiate calls.
    /// </summary>
    public class EnemyObjectPool : SingletonBehaviour<EnemyObjectPool>
    {
        public static EnemyObjectPool Instance
        {
            get => RawInstance;
            private set => RawInstance = value;
        }

        [Header("Pool Prewarm Configuration")]
        [Tooltip("Jumlah instansiasi awal untuk monster normal di setiap tipe.")]
        [SerializeField] private int prewarmNormalCount = 4;
        [Tooltip("Jumlah instansiasi awal untuk boss di setiap tipe.")]
        [SerializeField] private int prewarmBossCount = 2;

        [Header("Enemy Data Assets (Modular Stats & Evolution)")]
        [SerializeField] private List<FeaturesCombat.Data.EnemyData> registeredEnemyData = new List<FeaturesCombat.Data.EnemyData>();

        private readonly Dictionary<EnemyType, Queue<EnemyBase>> pools = new Dictionary<EnemyType, Queue<EnemyBase>>();
        private readonly Dictionary<EnemyType, GameObject> prefabCache = new Dictionary<EnemyType, GameObject>();
        private readonly Dictionary<EnemyType, FeaturesCombat.Data.EnemyData> enemyDataCache = new Dictionary<EnemyType, FeaturesCombat.Data.EnemyData>();
        private Transform poolRoot;

        private void Awake()
        {
            if (!ClaimSingleton(persistAcrossScenes: false, destroyGameObjectOnDuplicate: true)) return;

            poolRoot = new GameObject("PooledEnemies_Root").transform;
            poolRoot.SetParent(transform);

            InitializePools();
        }

        private void InitializePools()
        {
            // Cache registered enemy data
            foreach (var data in registeredEnemyData)
            {
                if (data != null)
                {
                    enemyDataCache[data.enemyType] = data;
                }
            }

#if UNITY_EDITOR
            if (enemyDataCache.Count == 0)
            {
                var guids = UnityEditor.AssetDatabase.FindAssets("t:EnemyData");
                foreach (var g in guids)
                {
                    var path = UnityEditor.AssetDatabase.GUIDToAssetPath(g);
                    var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<FeaturesCombat.Data.EnemyData>(path);
                    if (asset != null)
                    {
                        enemyDataCache[asset.enemyType] = asset;
                    }
                }
            }
#endif

            // Initialize pool queues for all 6 variants
            foreach (EnemyType type in System.Enum.GetValues(typeof(EnemyType)))
            {
                if (!pools.ContainsKey(type))
                {
                    pools[type] = new Queue<EnemyBase>();
                }
                LoadPrefabForType(type);
            }

            // Prewarm instantiations at startup while memory is idle
            PrewarmAll();
        }

        private void LoadPrefabForType(EnemyType type)
        {
            string prefabName = GetPrefabResourceName(type);
            GameObject prefab = Resources.Load<GameObject>($"Enemies/{prefabName}");
            if (prefab != null)
            {
                prefabCache[type] = prefab;
            }
            else
            {
                Debug.LogWarning($"[EnemyObjectPool] Prefab Resources/Enemies/{prefabName} tidak ditemukan. Fallback ke EnemyPrefabFactory.");
            }
        }

        private string GetPrefabResourceName(EnemyType type)
        {
            return type switch
            {
                EnemyType.TuberMaw => "Enemy_TuberMaw",
                EnemyType.CyclopsTuberMaw => "Boss_CyclopsTuberMaw",
                EnemyType.TaroBrute => "Enemy_TaroBrute",
                EnemyType.TaroColossus => "Boss_TaroColossus",
                EnemyType.CornMusketeer => "Enemy_CornMusketeer",
                EnemyType.TheRanger => "Boss_TheRanger",
                _ => "Enemy_TuberMaw"
            };
        }

        private void PrewarmAll()
        {
            foreach (EnemyType type in System.Enum.GetValues(typeof(EnemyType)))
            {
                bool isBoss = type == EnemyType.CyclopsTuberMaw || type == EnemyType.TaroColossus || type == EnemyType.TheRanger;
                int count = isBoss ? prewarmBossCount : prewarmNormalCount;

                for (int i = 0; i < count; i++)
                {
                    EnemyBase enemy = CreateNewInstance(type);
                    if (enemy != null)
                    {
                        enemy.gameObject.SetActive(false);
                        pools[type].Enqueue(enemy);
                    }
                }
            }
        }

        private EnemyBase CreateNewInstance(EnemyType type)
        {
            GameObject obj;
            if (prefabCache.TryGetValue(type, out GameObject prefab) && prefab != null)
            {
                obj = Instantiate(prefab, poolRoot);
            }
            else
            {
                // Fallback runtime factory
                obj = EnemyPrefabFactory.CreateEnemy(type, Vector3.zero);
                obj.transform.SetParent(poolRoot, false);
            }

            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
            var rb = obj.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = poolRoot != null ? poolRoot.position : Vector3.zero;
                rb.rotation = Quaternion.identity;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            var enemy = obj.GetComponent<EnemyBase>();
            if (enemy == null)
            {
                enemy = obj.AddComponent<EnemyBase>();
                enemy.enemyType = type;
            }

            if (enemyDataCache.TryGetValue(type, out var data))
            {
                enemy.SetEnemyData(data);
            }
            else
            {
                enemy.InitializeStatsByType();
            }

            return enemy;
        }

        /// <summary>
        /// Borrows a monster from the pool or instantiates a new one if the pool is empty.
        /// </summary>
        public EnemyBase Spawn(EnemyType type, Vector3 position)
        {
            if (!pools.TryGetValue(type, out var queue))
            {
                queue = new Queue<EnemyBase>();
                pools[type] = queue;
            }

            EnemyBase enemy = null;

            // Purge destroyed objects if any
            while (queue.Count > 0 && enemy == null)
            {
                enemy = queue.Dequeue();
            }

            if (enemy == null)
            {
                enemy = CreateNewInstance(type);
            }

            if (enemy != null)
            {
                enemy.transform.SetParent(null, false); // Detach from pool root while active
                enemy.transform.position = position;
                enemy.transform.rotation = Quaternion.identity;

                var rb = enemy.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.position = position;
                    rb.rotation = Quaternion.identity;
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }

                Physics.SyncTransforms();

                enemy.gameObject.SetActive(true);

                if (rb != null)
                {
                    rb.position = position;
                    rb.rotation = Quaternion.identity;
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }

                Physics.SyncTransforms();

                enemy.ResetEnemyState();
            }

            return enemy;
        }

        /// <summary>
        /// Returns a defeated monster back to the pool (Zero GC allocation).
        /// </summary>
        public void ReturnToPool(EnemyBase enemy)
        {
            if (enemy == null) return;

            var rb = enemy.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            enemy.gameObject.SetActive(false);

            if (poolRoot != null)
            {
                enemy.transform.SetParent(poolRoot, false);
                enemy.transform.localPosition = Vector3.zero;
                if (rb != null)
                {
                    rb.position = poolRoot.position;
                    rb.rotation = Quaternion.identity;
                }
                Physics.SyncTransforms();
            }

            if (!pools.TryGetValue(enemy.enemyType, out var queue))
            {
                queue = new Queue<EnemyBase>();
                pools[enemy.enemyType] = queue;
            }

            queue.Enqueue(enemy);
        }
    }
}
