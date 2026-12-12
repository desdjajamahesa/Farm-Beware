using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesCommon;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_M51_PlayMode
    {
        private readonly List<GameObject> _trackedObjects = new List<GameObject>();
        private readonly List<string> _unexpectedErrorLogs = new List<string>();
        private bool _capturingLogs;

        [SetUp]
        public void SetUp()
        {
            _unexpectedErrorLogs.Clear();
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;

            Time.timeScale = 1f;
            CleanupSceneArtifacts();
            ServiceLocator.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            if (_capturingLogs)
            {
                Application.logMessageReceived -= HandleLogMessage;
                _capturingLogs = false;
            }

            for (int i = _trackedObjects.Count - 1; i >= 0; i--)
            {
                if (_trackedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_trackedObjects[i]);
                }
            }
            _trackedObjects.Clear();

            CleanupSceneArtifacts();
            ServiceLocator.Reset();
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
            {
                _unexpectedErrorLogs.Add($"[{type}] {condition}");
            }
        }

        private GameObject Track(GameObject go)
        {
            if (go != null) _trackedObjects.Add(go);
            return go;
        }

        private static void CleanupSceneArtifacts()
        {
            DestroyAllOfType<DoorInteractable>();
            DestroyAllOfType<FadeManager>();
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

        private FadeManager CreateFadeService()
        {
            GameObject fadeGo = Track(new GameObject("M51_FadeManager", typeof(RectTransform), typeof(Image)));
            Image fadeImg = fadeGo.GetComponent<Image>();
            fadeImg.color = new Color(0f, 0f, 0f, 0f);
            fadeImg.raycastTarget = false;

            FadeManager fadeMgr = fadeGo.AddComponent<FadeManager>();
            typeof(FadeManager)
                .GetField("fadeImage", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(fadeMgr, fadeImg);
            return fadeMgr;
        }

        private DoorInteractable CreateDoor(Vector3 insidePos, Vector3 outsidePos, float fadeDuration, out GameObject doorGo)
        {
            Transform insideTr = Track(new GameObject("SpawnInside")).transform;
            insideTr.position = insidePos;

            Transform outsideTr = Track(new GameObject("SpawnOutside")).transform;
            outsideTr.position = outsidePos;

            doorGo = Track(new GameObject("M51_DoorInteractable"));
            DoorInteractable door = doorGo.AddComponent<DoorInteractable>();

            FieldInfo inField = typeof(DoorInteractable).GetField("spawnPointInside", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo outField = typeof(DoorInteractable).GetField("spawnPointOutside", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo durField = typeof(DoorInteractable).GetField("fadeDuration", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo useFadeField = typeof(DoorInteractable).GetField("useFadeEffect", BindingFlags.Instance | BindingFlags.NonPublic);

            inField?.SetValue(door, insideTr);
            outField?.SetValue(door, outsideTr);
            durField?.SetValue(door, fadeDuration);
            useFadeField?.SetValue(door, true);

            return door;
        }

        private PlayerContextStub CreatePlayer(Vector3 startPos)
        {
            GameObject playerGo = Track(new GameObject("M51_Player"));
            playerGo.transform.position = startPos;
            PlayerContextStub ctx = playerGo.AddComponent<PlayerContextStub>();
            ServiceLocator.Register<IPlayerContext>(ctx);
            return ctx;
        }

        [UnityTest]
        public IEnumerator M51_DoorInteractable_TeleportWithFade_CompletesAndUnlocksWhenTimeScaleZero()
        {
            CreateFadeService();
            Vector3 insidePos = new Vector3(1000f, 1f, 0f);
            Vector3 outsidePos = new Vector3(1020f, 1f, 0f);
            DoorInteractable door = CreateDoor(insidePos, outsidePos, 0.05f, out _);
            PlayerContextStub player = CreatePlayer(insidePos);

            yield return null;

            Time.timeScale = 0f;
            door.Interact(player.gameObject);
            Assert.IsTrue(player.HasInputLock("DoorTeleport"), "DoorInteractable must acquire 'DoorTeleport' lock during fade.");

            float deadline = Time.realtimeSinceStartup + 2.0f;
            while (player.HasInputLock("DoorTeleport") && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsFalse(player.HasInputLock("DoorTeleport"),
                "TeleportWithFade must complete and release 'DoorTeleport' even while Time.timeScale == 0.");
            Assert.Less(Vector3.Distance(player.transform.position, outsidePos), 0.1f,
                "Player must be teleported to outside spawn while paused.");
            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator M51_DoorInteractable_DisableMidFade_ReleasesDoorTeleportLock()
        {
            CreateFadeService();
            Vector3 insidePos = new Vector3(1000f, 1f, 0f);
            Vector3 outsidePos = new Vector3(1020f, 1f, 0f);
            DoorInteractable door = CreateDoor(insidePos, outsidePos, 0.25f, out GameObject doorGo);
            PlayerContextStub player = CreatePlayer(insidePos);

            yield return null;

            door.Interact(player.gameObject);
            yield return null;

            Assert.IsTrue(player.HasInputLock("DoorTeleport"), "'DoorTeleport' lock must be active mid-fade.");

            doorGo.SetActive(false);
            yield return null;

            Assert.IsFalse(player.HasInputLock("DoorTeleport"),
                "Disabling DoorInteractable mid-fade must release 'DoorTeleport' lock in OnDisable.");
            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator M51_DoorInteractable_DestroyMidFade_ReleasesDoorTeleportLock()
        {
            CreateFadeService();
            Vector3 insidePos = new Vector3(1000f, 1f, 0f);
            Vector3 outsidePos = new Vector3(1020f, 1f, 0f);
            DoorInteractable door = CreateDoor(insidePos, outsidePos, 0.25f, out GameObject doorGo);
            PlayerContextStub player = CreatePlayer(insidePos);

            yield return null;

            door.Interact(player.gameObject);
            yield return null;

            Assert.IsTrue(player.HasInputLock("DoorTeleport"), "'DoorTeleport' lock must be active mid-fade.");

            UnityEngine.Object.Destroy(doorGo);
            yield return null;

            Assert.IsFalse(player.HasInputLock("DoorTeleport"),
                "Destroying DoorInteractable mid-fade must release 'DoorTeleport' lock in OnDestroy.");
            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        private sealed class PlayerContextStub : MonoBehaviour, IPlayerContext
        {
            private readonly HashSet<string> _locks = new HashSet<string>();

            public Transform Transform => transform;
            public bool IsInputLocked { get; set; }
            public bool IsGodMode => false;
            public int Health => 100;
            public float Stamina => 100f;
            public float Hunger => 100f;
            public float Thirst => 100f;

            public void PlayAnimation(string triggerName) { }
            public void TriggerPlantAnimation() { }
            public void TriggerWaterAnimation() { }
            public void TriggerHarvestAnimation() { }
            public void CancelFarmAction() { }
            public void ApplyKnockback(Vector3 direction, float force) { }
            public void ApplyStun(float duration) { }
            public void SetControlLock(bool locked) { IsInputLocked = locked; }

            public void AddInputLock(string source)
            {
                if (!string.IsNullOrEmpty(source)) _locks.Add(source);
                IsInputLocked = _locks.Count > 0;
            }

            public void RemoveInputLock(string source)
            {
                if (!string.IsNullOrEmpty(source)) _locks.Remove(source);
                IsInputLocked = _locks.Count > 0;
            }

            public void ClearAllInputLocks()
            {
                _locks.Clear();
                IsInputLocked = false;
            }

            public bool HasInputLock(string source) => !string.IsNullOrEmpty(source) && _locks.Contains(source);

            public bool HasLockOtherThan(string excludedSource)
            {
                foreach (var l in _locks)
                {
                    if (l != excludedSource) return true;
                }
                return false;
            }

            public void StopMovement() { }
            public void Teleport(Vector3 position, Quaternion rotation)
            {
                transform.position = position;
                transform.rotation = rotation;
            }
            public void RestoreStats(int health, float stamina, float hunger, float thirst) { }
            public void UpdateEquipmentVisual(int slotIndex) { }
            public T GetPlayerComponent<T>() where T : class => null;
        }
    }
}
