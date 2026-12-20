using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FarmBeware.Features.Quest.UI;
using FeaturesCombat;
using FeaturesCombat.Adapters;
using FeaturesEconomy;
using FeaturesInteraction;
using FeaturesKitchen;
using FeaturesSaveSystem;
using FeaturesTime;
using FeaturesTime.UI;
using FeaturesWardrobe;
using FeaturesWorkbench;
using FeaturesWorkbench.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_RC07_PlayMode
    {
        private readonly List<UnityEngine.Object> _trackedObjects = new List<UnityEngine.Object>();
        private readonly List<string> _unexpectedLogs = new List<string>();
        private readonly List<string> _tmpMissingGlyphWarnings = new List<string>();
        private bool _capturingLogs;

        private sealed class TmpRenderingFloatingTextProbe : IFloatingTextService
        {
            private readonly TextMeshProUGUI _probeTmp;
            public int RenderCount { get; private set; }

            public TmpRenderingFloatingTextProbe(TextMeshProUGUI probeTmp)
            {
                _probeTmp = probeTmp;
            }

            public void SpawnText(Vector3 worldPos, string text, Color color)
            {
                RenderCount++;
                _probeTmp.text = text;
                _probeTmp.ForceMeshUpdate(true, true);
            }

            public void SpawnEnemyDamage(Vector3 position, float damage, bool isCrit = false, bool isSkill = false)
            {
                RenderCount++;
                _probeTmp.text = Mathf.RoundToInt(damage).ToString();
                _probeTmp.ForceMeshUpdate(true, true);
            }
        }

        [SetUp]
        public void SetUp()
        {
            _unexpectedLogs.Clear();
            _tmpMissingGlyphWarnings.Clear();
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;

            ResetSingletons();
            ServiceLocator.Reset();
            UIModalHelper.IsSaveUIOpen = false;
        }

        [TearDown]
        public void TearDown()
        {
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

            UIModalHelper.IsSaveUIOpen = false;
            ResetSingletons();
            ServiceLocator.Reset();

            Assert.IsEmpty(
                _unexpectedLogs,
                $"Unexpected error/exception logs during RC-07 PlayMode test:\n{string.Join("\n", _unexpectedLogs)}");
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Warning &&
                condition.IndexOf("was not found in the", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _tmpMissingGlyphWarnings.Add(condition);
                return;
            }

            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _unexpectedLogs.Add($"[{type}] {condition}");
            }
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null) _trackedObjects.Add(obj);
            return obj;
        }

        private static void ResetSingletons()
        {
            DestroyAllOfType<BedSleepConfirmationUI>();
            DestroyAllOfType<DailyReportModalUI>();
            DestroyAllOfType<CombatPhaseTrackerUI>();
            DestroyAllOfType<DayActivityTimelineManager>();
            DestroyAllOfType<DayNightTimeManager>();
            DestroyAllOfType<WorkbenchUI>();
            DestroyAllOfType<WardrobeUI>();
            DestroyAllOfType<WardrobeManager>();
            DestroyAllOfType<PlayerOutfit>();
            DestroyAllOfType<PlayerStanceManager>();
            DestroyAllOfType<SaveSystemManager>();
            DestroyAllOfType<KitchenSinkInteractable>();
            DestroyAllOfType<KitchenStove>();
            DestroyAllOfType<PlayerStats>();
            DestroyAllOfType<PlayerArmorUpgradeState>();
            DestroyAllOfType<PlayerWeaponUpgradeState>();
            DestroyAllOfType<TraumaCameraShake>();
            DestroyAllOfType<HitstopCoordinator>();
            DestroyAllOfType<OrderBoardUI>();
            DestroyAllOfType<QuestLogUI>();

            InvokeResetStatic<BedSleepConfirmationUI>();
            InvokeResetStatic<DailyReportModalUI>();
            InvokeResetStatic<DayNightTimeManager>();
            InvokeResetStatic<TraumaCameraShake>();
            InvokeResetStatic<HitstopCoordinator>();
            InvokeResetStatic<SaveSystemManager>();

            typeof(CombatPhaseTrackerUI).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(DayActivityTimelineManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(WorkbenchUI).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(WardrobeManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(PlayerOutfit).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(PlayerStanceManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(KitchenSinkInteractable).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(KitchenStove).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(PlayerArmorUpgradeState).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(PlayerWeaponUpgradeState).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(OrderBoardUI).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(QuestLogUI).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
        }

        private static void DestroyAllOfType<T>() where T : Component
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (found == null) return;
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null && found[i].gameObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(found[i].gameObject);
                }
            }
        }

        private static void InvokeResetStatic<T>()
        {
            MethodInfo mi = typeof(T).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            mi?.Invoke(null, null);
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(fi, $"Field '{fieldName}' not found on {target.GetType().Name}.");
            fi.SetValue(target, value);
        }

        private static TField GetField<TField>(object target, string fieldName)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(fi, $"Field '{fieldName}' not found on {target.GetType().Name}.");
            return (TField)fi.GetValue(target);
        }

        private static Canvas CreateOverlayCanvas(string name = "UI_Canvas")
        {
            GameObject canvasGO = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            return canvas;
        }

        private static void ForceMeshUpdateRecursive(GameObject root)
        {
            if (root == null) return;
            TMP_Text[] tmps = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                if (tmps[i].font == null)
                {
                    tmps[i].font = TMP_Settings.defaultFontAsset;
                }
                tmps[i].ForceMeshUpdate(true, true);
            }
        }

        [UnityTest]
        public IEnumerator RC07_PlayMode_RenderUIAndFloatingTextsToTMP_ProducesZeroMissingGlyphWarnings()
        {
            if (UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null)
            {
                Track(new GameObject("RC07_AudioListener", typeof(AudioListener)));
            }

            Canvas canvas = Track(CreateOverlayCanvas("UI_Canvas").gameObject).GetComponent<Canvas>();
            GameObject probeGO = Track(new GameObject("RC07_ProbeTMP", typeof(RectTransform), typeof(TextMeshProUGUI)));
            probeGO.transform.SetParent(canvas.transform, false);
            TextMeshProUGUI probeTmp = probeGO.GetComponent<TextMeshProUGUI>();
            probeTmp.font = TMP_Settings.defaultFontAsset;

            TmpRenderingFloatingTextProbe floatingProbe = new TmpRenderingFloatingTextProbe(probeTmp);
            ServiceLocator.Register<IFloatingTextService>(floatingProbe);

            // 1. BedSleepConfirmationUI (Early Sleep title + modal hierarchy)
            BedSleepConfirmationUI.Show("Sweet Potato", null, null);
            BedSleepConfirmationUI bedUI = UnityEngine.Object.FindFirstObjectByType<BedSleepConfirmationUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(bedUI);
            Track(bedUI.gameObject);
            ForceMeshUpdateRecursive(GetField<GameObject>(bedUI, "modalRoot"));

            // 2. DailyReportModalUI
            GameObject reportGO = new GameObject("RC07_DailyReport");
            reportGO.transform.SetParent(canvas.transform, false);
            DailyReportModalUI reportUI = reportGO.AddComponent<DailyReportModalUI>();
            reportUI.ShowReport(1, null);
            ForceMeshUpdateRecursive(reportGO);

            // 3. CombatPhaseTrackerUI (Default phase + clock mode floating feedback)
            GameObject timeGO = Track(new GameObject("RC07_DayNightTimeManager"));
            timeGO.AddComponent<DayNightTimeManager>();
            GameObject trackerGO = new GameObject("RC07_CombatPhaseTrackerUI");
            trackerGO.transform.SetParent(canvas.transform, false);
            CombatPhaseTrackerUI tracker = trackerGO.AddComponent<CombatPhaseTrackerUI>();
            tracker.UpdatePhaseDisplay(TimeManager.DayPhase.Day);
            tracker.SetClockMode(ClockDisplayMode.HalfStep30s, showFeedback: true);
            ForceMeshUpdateRecursive(trackerGO);

            // 4. WorkbenchUI hierarchy & CloseX button
            GameObject workbenchGO = new GameObject("RC07_WorkbenchUI");
            workbenchGO.transform.SetParent(canvas.transform, false);
            workbenchGO.AddComponent<WorkbenchUI>();
            ForceMeshUpdateRecursive(workbenchGO);

            // 5. PlayerStanceManager night/day stance transition + forbidden tool alert
            GameObject playerGO = Track(new GameObject("Player"));
            playerGO.tag = "Player";
            ServiceLocator.Register<IPlayerContext>(playerGO.AddComponent<PlayerControl>());
            PlayerStanceManager stanceMgr = playerGO.GetComponent<PlayerStanceManager>() ?? playerGO.AddComponent<PlayerStanceManager>();
            stanceMgr.TransitionToPhase(DayPhase.Night);
            stanceMgr.TransitionToPhase(DayPhase.Day);

            // 6. PlayerStats God Mode toggles (rendered into live TMP_Text via Probe)
            PlayerStats stats = playerGO.GetComponent<PlayerStats>() ?? playerGO.AddComponent<PlayerStats>();
            stats.ToggleGodMode();
            stats.ToggleGodMode();

            // 7. Render key Well-Rested / Stove / Water / Hazard UI strings into live TMP_Text
            string[] keyRuntimeStrings =
            {
                "GOD MODE: ON (Invincible + 1-Hit Kill)",
                "GOD MODE: OFF",
                "Bottle Full (100/100 Charges | 2/2 Left)",
                "Well-Rested! (+10% Stamina Regen Wave 1)",
                "WALL SPLAT! (25)",
                "Burner 1 [Cooking]",
                "Burner 1 [Ready]"
            };
            for (int i = 0; i < keyRuntimeStrings.Length; i++)
            {
                probeTmp.text = keyRuntimeStrings[i];
                probeTmp.ForceMeshUpdate(true, true);
            }

            yield return null;

            Assert.IsEmpty(
                _tmpMissingGlyphWarnings,
                $"TMP emitted missing Unicode glyph warnings during PlayMode UI render:\n{string.Join("\n", _tmpMissingGlyphWarnings)}");
            Assert.IsEmpty(
                _unexpectedLogs,
                $"Unexpected error/exception logs during TMP UI render:\n{string.Join("\n", _unexpectedLogs)}");
        }

        [UnityTest]
        public IEnumerator RC07_PlayMode_WardrobeUI_And_PlayerStanceManager_DestroyedObjectSafety()
        {
            // 1. WardrobeUI destroyed PlayerOutfit fallback
            GameObject po1GO = Track(new GameObject("RC07_Outfit1"));
            PlayerOutfit po1 = po1GO.AddComponent<PlayerOutfit>();

            GameObject po2GO = Track(new GameObject("RC07_Outfit2"));
            PlayerOutfit po2 = po2GO.AddComponent<PlayerOutfit>();
            OutfitData outfit = Track(ScriptableObject.CreateInstance<OutfitData>());
            outfit.name = "Outfit_RC07";
            outfit.outfitName = "Farmer Gear";
            po2.unlockedOutfits = new List<OutfitData> { outfit };

            // Point PlayerOutfit.Instance to alive po2, and WardrobeManager.playerOutfit to destroyed po1.
            typeof(PlayerOutfit).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, po2);

            GameObject wmGO = Track(new GameObject("RC07_WardrobeManager"));
            WardrobeManager wm = wmGO.AddComponent<WardrobeManager>();
            SetField(wm, "playerOutfit", po1);
            UnityEngine.Object.DestroyImmediate(po1GO);

            GameObject slotPrefab = Track(new GameObject("RC07_ItemSlotPrefab", typeof(RectTransform), typeof(Image), typeof(Button)));
            GameObject lblGO = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGO.transform.SetParent(slotPrefab.transform, false);
            GameObject iconGO = new GameObject("IconImage", typeof(RectTransform), typeof(Image));
            iconGO.transform.SetParent(slotPrefab.transform, false);

            GameObject gridContent = Track(new GameObject("RC07_GridContent", typeof(RectTransform)));
            GameObject wardrobeUIGO = Track(new GameObject("RC07_WardrobeUI"));
            wardrobeUIGO.SetActive(false);
            WardrobeUI wardrobeUI = wardrobeUIGO.AddComponent<WardrobeUI>();
            SetField(wardrobeUI, "itemGridContent", gridContent.transform);
            SetField(wardrobeUI, "itemSlotPrefab", slotPrefab);
            wardrobeUIGO.SetActive(true);
            yield return null;

            wardrobeUI.RefreshItemGrid();
            Assert.AreEqual(
                1,
                gridContent.transform.childCount,
                "WardrobeUI.RefreshItemGrid must treat destroyed WardrobeManager.PlayerOutfitProp as null and fall back to alive PlayerOutfit.Instance.");

            // Destroying WardrobeManager itself must not break subsequent calls.
            UnityEngine.Object.DestroyImmediate(wmGO);
            wardrobeUI.RefreshItemGrid();

            // 2. PlayerStanceManager with destroyed cached _playerEquipment
            GameObject playerGO = Track(new GameObject("RC07_StancePlayer"));
            PlayerEquipment eq = playerGO.AddComponent<PlayerEquipment>();
            PlayerStanceManager stanceMgr = playerGO.AddComponent<PlayerStanceManager>();
            yield return null;

            UnityEngine.Object.DestroyImmediate(eq);
            stanceMgr.TransitionToPhase(DayPhase.Night);

            Assert.IsTrue(stanceMgr.IsInCombatStance, "PlayerStanceManager must transition cleanly even after PlayerEquipment is destroyed.");
        }

        [UnityTest]
        public IEnumerator RC07_PlayMode_SaveSystemStateCapture_And_PlayerStats_DestroyedObjectSafety()
        {
            // 1. SaveSystemManager.CaptureCurrentGameState with stale destroyed KitchenSinkInteractable.Instance
            GameObject sink1GO = Track(new GameObject("RC07_Sink1"));
            KitchenSinkInteractable sink1 = sink1GO.AddComponent<KitchenSinkInteractable>();

            GameObject sink2GO = Track(new GameObject("RC07_Sink2"));
            KitchenSinkInteractable sink2 = sink2GO.AddComponent<KitchenSinkInteractable>();
            sink2.SetSinkLevel(3);

            // Simulate destroyed singleton reference before teardown clears it.
            UnityEngine.Object.DestroyImmediate(sink1GO);
            PropertyInfo sinkInstanceProp = typeof(KitchenSinkInteractable).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
            sinkInstanceProp?.SetValue(null, sink1);

            GameObject saveGO = Track(new GameObject("RC07_SaveSystemManager"));
            SaveSystemManager saveMgr = saveGO.AddComponent<SaveSystemManager>();
            yield return null;

            MethodInfo captureMi = typeof(SaveSystemManager).GetMethod("CaptureCurrentGameState", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(captureMi, "SaveSystemManager.CaptureCurrentGameState method must exist.");
            GameSaveData captured = (GameSaveData)captureMi.Invoke(saveMgr, null);

            Assert.AreEqual(
                3,
                captured.kitchenSinkLevel,
                "SaveSystemManager.CaptureCurrentGameState must detect destroyed KitchenSinkInteractable.Instance and fall back to alive sink2.");

            // 2. PlayerStats with stale destroyed HitstopCoordinator._instance during TakeDamage (must not throw MissingReferenceException)
            GameObject hitstopGO = Track(new GameObject("RC07_Hitstop"));
            HitstopCoordinator hitstop = hitstopGO.AddComponent<HitstopCoordinator>();
            UnityEngine.Object.DestroyImmediate(hitstopGO);
            FieldInfo hsField = typeof(HitstopCoordinator).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic)
                ?? typeof(HitstopCoordinator).BaseType?.GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            hsField?.SetValue(null, hitstop);

            GameObject statsGO = Track(new GameObject("RC07_PlayerStats"));
            PlayerStats playerStats = statsGO.AddComponent<PlayerStats>();
            yield return null;

            playerStats.TakeDamage(5);
            Assert.Less(playerStats.currentHealth, playerStats.MaxHealth, "PlayerStats.TakeDamage must complete cleanly without MissingReferenceException.");
            Assert.IsFalse(TraumaCameraShake.HasInstance, "PlayerStats.TakeDamage must guard TraumaCameraShake.HasInstance instead of triggering lazy singleton spawn via Instance?.");
        }

        [UnityTest]
        public IEnumerator RC07_PlayMode_OrderBoardUI_And_QuestLogUI_DestroyedFieldsRebindCleanly()
        {
            Canvas canvas = Track(CreateOverlayCanvas("UI_Canvas").gameObject).GetComponent<Canvas>();

            // 1. OrderBoardUI: destroy cached closeButton child and recreate it -> EnsureUIHierarchy must rebind new Button.
            GameObject orderGO = new GameObject("RC07_OrderBoardUI");
            orderGO.transform.SetParent(canvas.transform, false);
            OrderBoardUI orderUI = orderGO.AddComponent<OrderBoardUI>();
            orderUI.EnsureUIHierarchy();
            yield return null;

            Button oldOrderClose = GetField<Button>(orderUI, "closeButton");
            Assert.IsNotNull(oldOrderClose);
            Transform orderCloseParent = oldOrderClose.transform.parent;
            UnityEngine.Object.DestroyImmediate(oldOrderClose.gameObject);

            GameObject newOrderCloseGO = new GameObject("Btn_XClose", typeof(RectTransform), typeof(Image), typeof(Button));
            newOrderCloseGO.transform.SetParent(orderCloseParent, false);
            orderUI.EnsureUIHierarchy();

            Button reboundOrderClose = GetField<Button>(orderUI, "closeButton");
            Assert.IsTrue(
                reboundOrderClose != null && reboundOrderClose == newOrderCloseGO.GetComponent<Button>(),
                "OrderBoardUI must replace destroyed closeButton instead of keeping fake-null via ??=.");

            // 2. QuestLogUI: destroy cached summaryText child and recreate it -> EnsureUIHierarchy must rebind new TMP_Text.
            GameObject questGO = new GameObject("RC07_QuestLogUI");
            questGO.transform.SetParent(canvas.transform, false);
            QuestLogUI questUI = questGO.AddComponent<QuestLogUI>();
            questUI.EnsureUIHierarchy();
            yield return null;

            TextMeshProUGUI oldSummary = GetField<TextMeshProUGUI>(questUI, "summaryText");
            Assert.IsNotNull(oldSummary);
            Transform summaryParent = oldSummary.transform.parent;
            UnityEngine.Object.DestroyImmediate(oldSummary.gameObject);

            GameObject newSummaryGO = new GameObject("SummaryText", typeof(RectTransform), typeof(TextMeshProUGUI));
            newSummaryGO.transform.SetParent(summaryParent, false);
            questUI.EnsureUIHierarchy();

            TextMeshProUGUI reboundSummary = GetField<TextMeshProUGUI>(questUI, "summaryText");
            Assert.IsTrue(
                reboundSummary != null && reboundSummary == newSummaryGO.GetComponent<TextMeshProUGUI>(),
                "QuestLogUI must replace destroyed summaryText instead of keeping fake-null via ??=.");
        }
    }
}
