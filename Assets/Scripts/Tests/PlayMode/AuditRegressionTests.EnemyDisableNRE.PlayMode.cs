using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FarmBeware.Player.UI;
using FeaturesCombat;
using FeaturesCombat.Adapters;
using FeaturesCombat.UI;
using FeaturesEconomy;
using FeaturesInteraction;
using FeaturesSaveSystem;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_EnemyDisableNRE_PlayMode
    {
        private readonly List<UnityEngine.Object> _trackedObjects = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            CleanupSceneArtifacts();
            ResetSingletons();
            ServiceLocator.Reset();

            if (UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null)
            {
                var listenerGo = Track(new GameObject("EnemyDisableNRE_AudioListener"));
                listenerGo.AddComponent<AudioListener>();
            }
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _trackedObjects.Count - 1; i >= 0; i--)
            {
                if (_trackedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_trackedObjects[i]);
                }
            }
            _trackedObjects.Clear();

            CleanupSceneArtifacts();
            ResetSingletons();
            ServiceLocator.Reset();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null)
            {
                _trackedObjects.Add(obj);
            }
            return obj;
        }

        private static void CleanupSceneArtifacts()
        {
            DestroyAllOfType<EnemyBase>();
            DestroyAllOfType<HitstopCoordinator>();
            DestroyAllOfType<CombatHitVfxEngine>();
            DestroyAllOfType<TraumaCameraShake>();
            DestroyAllOfType<ModalStackManager>();
            DestroyAllOfType<WorldMapUI>();
            DestroyAllOfType<EnemyHealthBarManager>();
            DestroyAllOfType<BossHealthBarManager>();
            DestroyAllOfType<NightBrawlManager>();
        }

        private static void ResetSingletons()
        {
            InvokeSubsystemResetIfPresent(typeof(HitstopCoordinator));
            InvokeSubsystemResetIfPresent(typeof(CombatHitVfxEngine));
            InvokeSubsystemResetIfPresent(typeof(TraumaCameraShake));
            InvokeSubsystemResetIfPresent(typeof(ModalStackManager));
            InvokeSubsystemResetIfPresent(typeof(DailyEconomyManager));
            InvokeSubsystemResetIfPresent(typeof(DailyReportModalUI));
            InvokeSubsystemResetIfPresent(typeof(SaveSystemManager));
            InvokeSubsystemResetIfPresent(typeof(SaveSystemUI));
            InvokeSubsystemResetIfPresent(typeof(BedSleepConfirmationUI));
        }

        private static void DestroyAllOfType<T>() where T : Component
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(found[i].gameObject);
                }
            }
        }

        private static void InvokeSubsystemResetIfPresent(Type type)
        {
            MethodInfo method = type.GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (method != null)
            {
                method.Invoke(null, null);
            }
        }

        [UnityTest]
        public IEnumerator EnemyBase_OnDisable_DuringApplicationQuitWithActiveHitstopCoordinator_ThrowsNoNullReferenceException()
        {
            HitstopCoordinator hitstop = HitstopCoordinator.Instance;
            Assert.IsNotNull(hitstop, "HitstopCoordinator.Instance must initialize cleanly.");
            Track(hitstop.gameObject);

            string[] prefabPaths =
            {
                "Enemies/Enemy_TuberMaw",
                "Enemies/Enemy_TaroBrute",
                "Enemies/Enemy_CornMusketeer"
            };

            List<GameObject> spawnedEnemies = new List<GameObject>(prefabPaths.Length);
            for (int i = 0; i < prefabPaths.Length; i++)
            {
                GameObject prefab = Resources.Load<GameObject>(prefabPaths[i]);
                Assert.IsNotNull(prefab, $"Expected enemy prefab at Resources/{prefabPaths[i]}.");
                GameObject instance = Track(UnityEngine.Object.Instantiate(prefab, new Vector3(i * 4f, 0f, 0f), Quaternion.identity));
                spawnedEnemies.Add(instance);
            }

            // Unity invokes OnApplicationQuit() before disabling/destroying active scene GameObjects when exiting PlayMode.
            MethodInfo quitMethod = typeof(HitstopCoordinator).GetMethod("OnApplicationQuit", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(quitMethod, "HitstopCoordinator.OnApplicationQuit must exist.");
            quitMethod.Invoke(hitstop, null);

            Assert.IsFalse(HitstopCoordinator.HasInstance, "HitstopCoordinator.HasInstance must return false once OnApplicationQuit sets _isQuitting.");

            for (int i = 0; i < spawnedEnemies.Count; i++)
            {
                if (spawnedEnemies[i] != null)
                {
                    spawnedEnemies[i].SetActive(false);
                    UnityEngine.Object.DestroyImmediate(spawnedEnemies[i]);
                }
            }

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator EnemyBase_AllResourcesPrefabs_InstantiateAndDisableBeforeStartWithoutManagers_ThrowsNoExceptions()
        {
            Assert.IsFalse(HitstopCoordinator.HasInstance, "HitstopCoordinator must not exist at start of test.");
            Assert.IsNull(NightBrawlManager.Instance, "NightBrawlManager must not exist at start of test.");

            GameObject[] enemyPrefabs = Resources.LoadAll<GameObject>("Enemies");
            Assert.IsNotNull(enemyPrefabs);
            Assert.GreaterOrEqual(enemyPrefabs.Length, 6, "Expected all 6 enemy/boss prefabs in Resources/Enemies.");

            for (int i = 0; i < enemyPrefabs.Length; i++)
            {
                GameObject instance = Track(UnityEngine.Object.Instantiate(enemyPrefabs[i], new Vector3(i * 5f, 0f, 0f), Quaternion.identity));
                instance.SetActive(false);
                UnityEngine.Object.DestroyImmediate(instance);
            }

            Assert.IsFalse(HitstopCoordinator.HasInstance, "Disabling EnemyBase without managers must not spawn HitstopCoordinator.");

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator WorldMapUI_OnDestroy_DuringModalStackQuitting_ThrowsNoNullReferenceException()
        {
            ModalStackManager modalStack = ModalStackManager.Instance;
            Assert.IsNotNull(modalStack, "ModalStackManager.Instance must initialize cleanly.");
            Track(modalStack.gameObject);

            GameObject worldMapGo = Track(new GameObject("WorldMapUI_QuitTest"));
            WorldMapUI worldMap = worldMapGo.AddComponent<WorldMapUI>();

            FieldInfo isOpenField = typeof(WorldMapUI).GetField("_isOpen", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(isOpenField, "Expected private _isOpen field on WorldMapUI.");
            isOpenField.SetValue(worldMap, true);

            MethodInfo quitMethod = typeof(ModalStackManager).GetMethod("OnApplicationQuit", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(quitMethod, "ModalStackManager.OnApplicationQuit must exist.");
            quitMethod.Invoke(modalStack, null);

            Assert.IsFalse(ModalStackManager.HasInstance, "ModalStackManager.HasInstance must return false during quit.");

            UnityEngine.Object.DestroyImmediate(worldMapGo);

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
