using System.Collections;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesCommon;
using FeaturesStoryline;
using FeaturesTime;
using FeaturesWardrobe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_WaveB_PlayMode : PlayModeTestBase
    {
        private const BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

        [SetUp]
        public void SetUp()
        {
            BeginLogCapture();
            Time.timeScale = 1f;
            ServiceLocator.Reset();
            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.IsSaveUIOpen = false;
            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                ModalStackManager.Instance.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                ModalStackManager.Instance.Clear();
            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.IsSaveUIOpen = false;
            DestroyTrackedObjects();
            ServiceLocator.Reset();
            EndLogCapture();
        }

        private (GameObject go, PlayerControl ctrl, Rigidbody rb, PlayerStats stats) CreateTestPlayer(Vector3 pos)
        {
            var playerGo = Track(new GameObject("WB_TestPlayer"));
            playerGo.tag = "Player";
            playerGo.layer = LayerMask.NameToLayer("Player") >= 0 ? LayerMask.NameToLayer("Player") : 0;
            playerGo.transform.position = pos;

            var cap = playerGo.AddComponent<CapsuleCollider>();
            cap.radius = 0.4f;
            cap.height = 2.0f;
            cap.center = new Vector3(0f, 1.0f, 0f);

            var rb = playerGo.AddComponent<Rigidbody>();
            rb.useGravity = true;
            rb.mass = 1f;
            rb.constraints = RigidbodyConstraints.FreezeRotation;

            var stats = playerGo.AddComponent<PlayerStats>();
            stats.maxStamina = 100f;
            stats.currentStamina = 100f;

            var ctrl = playerGo.AddComponent<PlayerControl>();
            return (playerGo, ctrl, rb, stats);
        }

        [UnityTest]
        public IEnumerator CP07_PlayerControl_OnDisable_CancelsStunAndPlantingLocks()
        {
            var ground = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(20f, 1f, 20f);

            var (_, ctrl, _, _) = CreateTestPlayer(new Vector3(0f, 0.05f, 0f));
            yield return new WaitForFixedUpdate();

            ctrl.ApplyStun(5f);
            yield return null;
            Assert.IsTrue(ctrl.HasInputLock("Stun"), "Stun lock must be active.");

            ctrl.enabled = false;
            yield return null;
            ctrl.enabled = true;
            yield return null;

            Assert.IsFalse(ctrl.HasInputLock("Stun"), "Disabling PlayerControl mid-stun must clear Stun lock.");
            Assert.IsFalse(ctrl.IsPlanting, "IsPlanting must be false after disable/re-enable.");
            Assert.IsFalse(ctrl.IsDodging, "IsDodging must be false after disable/re-enable.");
        }

        [UnityTest]
        public IEnumerator CP12_PlayerControl_ApplyKnockbackOnSteepSlope_ClearsGrounded()
        {
            var slope = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            slope.name = "WB_SteepSlope";
            slope.transform.position = new Vector3(0f, 0f, 0f);
            slope.transform.rotation = Quaternion.Euler(-48f, 0f, 0f);
            slope.transform.localScale = new Vector3(12f, 1f, 12f);
            Physics.SyncTransforms();

            var (_, ctrl, rb, _) = CreateTestPlayer(new Vector3(0f, 1.5f, 0f));
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            ctrl.ApplyKnockback(new Vector3(0f, 0.2f, 1f), 10f);
            yield return new WaitForFixedUpdate();

            bool isGrounded = (bool)typeof(PlayerControl).GetField("isGrounded", InstanceNonPublic).GetValue(ctrl);
            bool isJumping = (bool)typeof(PlayerControl).GetField("isJumping", InstanceNonPublic).GetValue(ctrl);
            Assert.IsFalse(isGrounded, "Upward knockback launch off steep slope must clear isGrounded immediately.");
            Assert.IsTrue(isJumping, "Upward knockback launch must set airborne launch state.");
            Assert.Greater(rb.linearVelocity.y, 0f);
        }

        [UnityTest]
        public IEnumerator CP12_PlayerControl_DodgeInto90DegreeCorner_TerminatesCleanly()
        {
            var ground = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(20f, 1f, 20f);

            int wallLayer = LayerMask.NameToLayer("Wall") >= 0 ? LayerMask.NameToLayer("Wall") : 0;
            var wallA = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wallA.layer = wallLayer;
            wallA.transform.position = new Vector3(0f, 1.5f, 1.2f);
            wallA.transform.localScale = new Vector3(6f, 3f, 0.5f);

            var wallB = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wallB.layer = wallLayer;
            wallB.transform.position = new Vector3(1.2f, 1.5f, 0f);
            wallB.transform.localScale = new Vector3(0.5f, 3f, 6f);
            Physics.SyncTransforms();

            var (playerGo, ctrl, _, _) = CreateTestPlayer(new Vector3(0.2f, 0.05f, 0.2f));
            playerGo.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(ctrl.PerformDodgeRoll());
            for (int i = 0; i < 40; i++) yield return new WaitForFixedUpdate();

            Assert.Less(playerGo.transform.position.z, 1.15f, "Player must not clip through Wall A.");
            Assert.Less(playerGo.transform.position.x, 1.15f, "Player must not clip through Wall B.");
            Assert.IsFalse(ctrl.IsDodging, "Dodge into corner must terminate cleanly.");
        }

        [UnityTest]
        public IEnumerator CP11_EnemyBase_DisableMidBurrow_RestoresScaleAndClearsFlags()
        {
            var enemyGo = Track(new GameObject("WB_TuberMaw"));
            enemyGo.transform.position = new Vector3(0f, 1f, 0f);
            var col = enemyGo.AddComponent<BoxCollider>();
            col.size = new Vector3(1f, 1f, 1f);
            var rb = enemyGo.AddComponent<Rigidbody>();
            rb.useGravity = false;
            var enemy = enemyGo.AddComponent<EnemyBase>();
            enemy.enemyType = EnemyType.TuberMaw;
            yield return null;

            typeof(EnemyBase).GetField("_burrowStartScale", InstanceNonPublic).SetValue(enemy, Vector3.one);
            typeof(EnemyBase).GetField("_hasBurrowStartScale", InstanceNonPublic).SetValue(enemy, true);
            typeof(EnemyBase).GetField("isBurrowed", InstanceNonPublic).SetValue(enemy, true);
            enemyGo.transform.localScale = new Vector3(1f, 0.1f, 1f);

            enemyGo.SetActive(false);
            yield return null;

            Assert.IsFalse(enemy.IsBurrowed, "Disabling enemy mid-burrow must clear isBurrowed.");
            Assert.AreEqual(1.0f, enemyGo.transform.localScale.y, 0.01f, "Disabling enemy mid-burrow must restore vertical scale.");
            Assert.IsFalse(rb.isKinematic, "Alive enemy disabled mid-skill must remain non-kinematic.");
        }

        [UnityTest]
        public IEnumerator CP11_EnemyBase_StuckTimerSuppressedDuringKnockback()
        {
            var enemyGo = Track(new GameObject("WB_EnemyStuck"));
            var col = enemyGo.AddComponent<BoxCollider>();
            var rb = enemyGo.AddComponent<Rigidbody>();
            rb.useGravity = false;
            var enemy = enemyGo.AddComponent<EnemyBase>();
            enemy.enemyType = EnemyType.TuberMaw;
            enemy.moveSpeed = 3.0f;
            yield return null;

            typeof(EnemyBase).GetField("_knockbackLocomotionSuppressTimer", InstanceNonPublic).SetValue(enemy, 0.5f);
            var chase = typeof(EnemyBase).GetMethod("ChaseTarget", InstanceNonPublic);
            Assert.IsNotNull(chase);

            for (int i = 0; i < 5; i++)
            {
                chase.Invoke(enemy, new object[] { new Vector3(5f, 0f, 5f), 1.0f });
                yield return null;
            }

            float stuckDur = (float)typeof(EnemyBase).GetField("stuckDuration", InstanceNonPublic).GetValue(enemy);
            Assert.AreEqual(0f, stuckDur, 0.001f, "Stuck detector must not accumulate while locomotion is suppressed by knockback.");
        }

        [UnityTest]
        public IEnumerator RP05_RP06_CloudTransitionNullSceneAndFadeDisable_NeverSoftlock()
        {
            // RP-06: FadeManager disabled mid-fade clears IsFading & raycastTarget.
            var fadeGo = Track(new GameObject("WB_Fade", typeof(RectTransform), typeof(Image)));
            var fadeImg = fadeGo.GetComponent<Image>();
            var fadeMgr = fadeGo.AddComponent<FadeManager>();
            typeof(FadeManager).GetField("fadeImage", InstanceNonPublic).SetValue(fadeMgr, fadeImg);
            fadeMgr.FadeIn(2f);
            yield return null;
            Assert.IsTrue(fadeMgr.IsFading);

            fadeGo.SetActive(false);
            yield return null;
            Assert.IsFalse(fadeMgr.IsFading, "FadeManager.OnDisable must clear active fade state.");
            Assert.IsFalse(fadeImg.raycastTarget, "FadeManager.OnDisable must clear raycastTarget.");

            // RP-05: CloudTransitionManager aborting on missing scene restores blocksRaycasts == false & idle state.
            var cloudGo = Track(new GameObject("WB_Cloud", typeof(Canvas), typeof(CanvasGroup)));
            var cg = cloudGo.GetComponent<CanvasGroup>();
            var cloud = cloudGo.AddComponent<CloudTransitionManager>();
            typeof(CloudTransitionManager).GetField("canvasGroup", InstanceNonPublic).SetValue(cloud, cg);
            typeof(CloudTransitionManager).GetField("coverDuration", InstanceNonPublic).SetValue(cloud, 0.05f);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("couldn't be loaded"));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("LoadSceneAsync returned null"));
            cloud.TransitionToScene("__NonExistent_WaveB_Scene__");

            float elapsed = 0f;
            while (cloud.IsTransitioning && elapsed < 1.5f)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsFalse(cloud.IsTransitioning, "Cloud transition must abort cleanly on null LoadSceneAsync.");
            Assert.IsFalse(cg.blocksRaycasts, "Cloud CanvasGroup must stop blocking raycasts after abort.");
        }

        [UnityTest]
        public IEnumerator TD04_AutoSleep_ClosesWardrobeAndSinkAndRestoresLocks()
        {
            var stackGo = Track(new GameObject("WB_ModalStack_AS"));
            var stack = stackGo.AddComponent<ModalStackManager>();

            var (_, ctrl, _, _) = CreateTestPlayer(new Vector3(0f, 0.05f, 0f));
            var wardrobeGo = Track(new GameObject("WB_Wardrobe"));
            var wardrobe = wardrobeGo.AddComponent<WardrobeManager>();
            typeof(WardrobeManager).GetField("isInWardrobeMode", InstanceNonPublic).SetValue(wardrobe, true);
            typeof(WardrobeManager).GetField("_isInWardrobeMode", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, true);
            stack.Push(wardrobe);

            var sinkGo = Track(new GameObject("WB_SinkInteractable"));
            var sinkPanel = Track(new GameObject("WB_PanelSink"));
            sinkPanel.SetActive(true);
            var sinkInteractable = sinkGo.AddComponent<KitchenSinkInteractable>();
            typeof(KitchenSinkInteractable).GetField("panelSink", InstanceNonPublic).SetValue(sinkInteractable, sinkPanel);
            stack.Push(sinkInteractable);

            ctrl.AddInputLock("KitchenSinkUI");
            ctrl.AddInputLock("CameraModeLock");
            Assert.AreEqual(2, stack.OpenModalCount);

            stack.CloseAll();
            yield return null;

            Assert.AreEqual(0, stack.OpenModalCount, "Auto-Sleep CloseAll must close both real WardrobeManager and KitchenSinkInteractable.");
            Assert.IsFalse(WardrobeManager.IsInWardrobeMode);
            Assert.IsFalse(sinkPanel.activeSelf);
            Assert.IsFalse(ctrl.HasInputLock("KitchenSinkUI"));
            Assert.IsFalse(ctrl.HasInputLock("CameraModeLock"));
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
        }

        [UnityTest]
        public IEnumerator TD05_MainMenuToMainSceneRoundTrip_KeepsStorylineEnabledAndNoDdolDuplicates()
        {
            PreExistingDdolRoots.Clear();
            CaptureDdolRoots(PreExistingDdolRoots);
            try
            {
                AsyncOperation op1 = SceneManager.LoadSceneAsync(SceneNames.MainMenuScene, LoadSceneMode.Single);
                while (op1 != null && !op1.isDone) yield return null;
                yield return null;

                AsyncOperation op2 = SceneManager.LoadSceneAsync(SceneNames.MainScene, LoadSceneMode.Single);
                while (op2 != null && !op2.isDone) yield return null;
                yield return null;

                int storylineCountFirst = Object.FindObjectsByType<StorylineManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                Assert.IsTrue(StorylineManager.Instance != null && StorylineManager.Instance.enabled, "StorylineManager must be enabled in MainScene.");

                // Simulate pause menu exit with timeScale == 0.
                Time.timeScale = 0f;
                UIModalHelper.AddPauseLock("PauseMenu");

                AsyncOperation op3 = SceneManager.LoadSceneAsync(SceneNames.MainMenuScene, LoadSceneMode.Single);
                while (op3 != null && !op3.isDone) yield return null;
                UIModalHelper.ClearAllPauseLocks();
                yield return null;

                AsyncOperation op4 = SceneManager.LoadSceneAsync(SceneNames.MainScene, LoadSceneMode.Single);
                while (op4 != null && !op4.isDone) yield return null;
                yield return null;

                int storylineCountSecond = Object.FindObjectsByType<StorylineManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                Assert.AreEqual(storylineCountFirst, storylineCountSecond, "Round-trip must not duplicate DontDestroyOnLoad StorylineManager.");
                Assert.IsTrue(StorylineManager.Instance != null && StorylineManager.Instance.enabled,
                    "NS-01 regression: StorylineManager must stay enabled after returning from MainMenuScene to MainScene.");
                Assert.AreEqual(1f, Time.timeScale, 0.001f, "Time.timeScale must restore cleanly to 1f.");
            }
            finally
            {
                UIModalHelper.ClearAllPauseLocks();
                Time.timeScale = 1f;
                Scene empty = SceneManager.CreateScene("WB_TeardownScene");
                SceneManager.SetActiveScene(empty);
                DestroyNewDdolRoots(PreExistingDdolRoots);
                PreExistingDdolRoots.Clear();
                InvokeRuntimeStaticResets();
            }
        }
    }
}
