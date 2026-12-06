using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FarmBeware.Player.UI;
using FeaturesCombat.Core.PureLogic;
using FeaturesEconomy;
using FeaturesInteraction;
using FeaturesRendering.Lighting;
using FeaturesStoryline;
using FeaturesStoryline.Data;
using FeaturesTime;
using FeaturesTime.UI;
using FeaturesWorkbench.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_RC06_PlayMode
    {
        private readonly List<UnityEngine.Object> _trackedObjects = new List<UnityEngine.Object>();
        private readonly List<string> _unexpectedLogs = new List<string>();
        private readonly Dictionary<string, float> _savedFloatPrefs = new Dictionary<string, float>();
        private readonly Dictionary<string, int> _savedIntPrefs = new Dictionary<string, int>();
        private float _savedAudioListenerVolume;
        private bool _capturingLogs;

        private static readonly string[] FloatPrefKeys = { "SoundVolume", "MusicVolume", "SFXVolume" };
        private static readonly string[] IntPrefKeys = { "MusicMuted", "SoundMuted", "SFXMuted", "MuteAll" };

        [SetUp]
        public void SetUp()
        {
            _unexpectedLogs.Clear();
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;

            SavePlayerPrefsState();
            _savedAudioListenerVolume = AudioListener.volume;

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
            RestorePlayerPrefsState();
            AudioListener.volume = _savedAudioListenerVolume;

            ResetSingletons();
            ServiceLocator.Reset();

            Assert.IsEmpty(
                _unexpectedLogs,
                $"Unexpected error/exception logs during RC-06 PlayMode test:\n{string.Join("\n", _unexpectedLogs)}");
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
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

        private void SavePlayerPrefsState()
        {
            _savedFloatPrefs.Clear();
            foreach (string key in FloatPrefKeys)
            {
                _savedFloatPrefs[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : float.NaN;
            }

            _savedIntPrefs.Clear();
            foreach (string key in IntPrefKeys)
            {
                _savedIntPrefs[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : int.MinValue;
            }
        }

        private void RestorePlayerPrefsState()
        {
            foreach (var kvp in _savedFloatPrefs)
            {
                if (float.IsNaN(kvp.Value)) PlayerPrefs.DeleteKey(kvp.Key);
                else PlayerPrefs.SetFloat(kvp.Key, kvp.Value);
            }
            foreach (var kvp in _savedIntPrefs)
            {
                if (kvp.Value == int.MinValue) PlayerPrefs.DeleteKey(kvp.Key);
                else PlayerPrefs.SetInt(kvp.Key, kvp.Value);
            }
        }

        private static void ResetSingletons()
        {
            DestroyAllOfType<StorylineManager>();
            DestroyAllOfType<PlayerStanceManager>();
            DestroyAllOfType<CombatPhaseTrackerUI>();
            DestroyAllOfType<DayActivityTimelineManager>();
            DestroyAllOfType<DayNightTimeManager>();
            DestroyAllOfType<BedSleepConfirmationUI>();
            DestroyAllOfType<DailyReportModalUI>();
            DestroyAllOfType<MerchantShopUI>();
            DestroyAllOfType<WorkbenchUI>();

            InvokeResetStatic<StorylineManager>();
            InvokeResetStatic<DayNightTimeManager>();
            InvokeResetStatic<BedSleepConfirmationUI>();
            InvokeResetStatic<DailyReportModalUI>();

            typeof(PlayerStanceManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(CombatPhaseTrackerUI).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(DayActivityTimelineManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(MerchantShopUI).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
            typeof(WorkbenchUI).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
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

        private static int GetRuntimeListenerCount(UnityEventBase unityEvent)
        {
            Assert.IsNotNull(unityEvent, "Expected non-null UnityEventBase.");
            FieldInfo callsField = typeof(UnityEventBase).GetField("m_Calls", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(callsField, "Unable to reflect UnityEventBase.m_Calls.");
            object callList = callsField.GetValue(unityEvent);
            Assert.IsNotNull(callList, "UnityEventBase.m_Calls returned null.");

            FieldInfo runtimeCallsField = callList.GetType().GetField("m_RuntimeCalls", BindingFlags.Instance | BindingFlags.NonPublic);
            if (runtimeCallsField != null && runtimeCallsField.GetValue(callList) is ICollection runtimeCollection)
            {
                return runtimeCollection.Count;
            }

            PropertyInfo countProp = callList.GetType().GetProperty("Count", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(countProp, "Unable to determine runtime call count on InvokableCallList.");
            return (int)countProp.GetValue(callList) - unityEvent.GetPersistentEventCount();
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

        [UnityTest]
        public IEnumerator RC06_PlayMode_StorylineManager_DoubleInitializeAndDestroy_NoDuplicateOrPostDestroyEvents()
        {
            GameObject go = Track(new GameObject("RC06_StorylineManager"));
            StorylineManager mgr = go.AddComponent<StorylineManager>();
            yield return null;

            // Calling Initialize() repeatedly must not stack listeners onto StorylineEngine.
            mgr.Initialize();
            mgr.Initialize();

            int triggeredCount = 0;
            mgr.OnStoryBeatTriggered += (_) => triggeredCount++;

            StoryBeatData beat1 = Track(ScriptableObject.CreateInstance<StoryBeatData>());
            beat1.beatId = "RC06_BEAT_1";
            beat1.chapter = 1;
            beat1.triggerType = StoryTriggerType.Dawn;
            beat1.repeatPolicy = RepeatPolicy.MatchOnce;

            StorylineEngine engine = mgr.Engine;
            engine.EvaluateTrigger(StoryTriggerType.Dawn, mgr.FactBoard, new[] { beat1 }, 1);
            Assert.AreEqual(1, triggeredCount, "Double Initialize() must fire OnStoryBeatTriggered exactly 1x per beat.");

            // Destroying StorylineManager must detach all named handlers from StorylineEngine.
            UnityEngine.Object.DestroyImmediate(go);
            triggeredCount = 0;

            StoryBeatData beat2 = Track(ScriptableObject.CreateInstance<StoryBeatData>());
            beat2.beatId = "RC06_BEAT_2";
            beat2.chapter = 1;
            beat2.triggerType = StoryTriggerType.Dawn;
            beat2.repeatPolicy = RepeatPolicy.MatchOnce;

            engine.EvaluateTrigger(StoryTriggerType.Dawn, null, new[] { beat2 }, 1);
            Assert.AreEqual(0, triggeredCount, "Destroyed StorylineManager must no longer forward engine events.");
        }

        [UnityTest]
        public IEnumerator RC06_PlayMode_PlayerStanceManager_DestroyUnsubscribesFromContext()
        {
            GameObject go = Track(new GameObject("RC06_PlayerStanceManager"));
            PlayerStanceManager mgr = go.AddComponent<PlayerStanceManager>();
            yield return null;

            PlayerStanceContext ctx = mgr.Context;
            int callbackCount = 0;
            mgr.OnStanceChanged += (prev, next) =>
            {
                callbackCount++;
                string touchedName = mgr.name;
                Assert.IsNotNull(touchedName);
            };

            Assert.IsTrue(ctx.SetStance(PlayerStanceMode.CombatBrawl, 0));
            Assert.AreEqual(1, callbackCount, "Initial stance change must invoke listener while PlayerStanceManager is alive.");

            UnityEngine.Object.DestroyImmediate(go);
            callbackCount = 0;

            Assert.IsTrue(ctx.SetStance(PlayerStanceMode.Agricultural, 0));
            Assert.AreEqual(0, callbackCount, "Destroyed PlayerStanceManager must unsubscribe from _context.OnStanceChanged in OnDestroy().");
        }

        [UnityTest]
        public IEnumerator RC06_PlayMode_CombatPhaseTrackerUI_DestroyedFirstTimelineRebind_ReceivesNewInstanceEventsOnce()
        {
            GameObject timeGO = Track(new GameObject("RC06_DayNightTimeManager"));
            DayNightTimeManager timeMgr = timeGO.AddComponent<DayNightTimeManager>();
            DayActivityTimelineManager mgr1 = timeGO.GetComponent<DayActivityTimelineManager>() ?? timeGO.AddComponent<DayActivityTimelineManager>();

            Canvas canvas = Track(CreateOverlayCanvas("RC06_HUDCanvas").gameObject).GetComponent<Canvas>();
            GameObject trackerGO = new GameObject("RC06_CombatPhaseTrackerUI");
            trackerGO.transform.SetParent(canvas.transform, false);
            CombatPhaseTrackerUI tracker = trackerGO.AddComponent<CombatPhaseTrackerUI>();
            yield return null;

            Assert.AreEqual(EnvironmentPhase.Day, timeMgr.CurrentPhase, "Precondition: timeline requires Day phase.");

            // Destroy timeline manager #1 FIRST, then disable tracker so OnDisable runs while Instance == null.
            UnityEngine.Object.DestroyImmediate(mgr1);
            trackerGO.SetActive(false);

            // Create timeline manager #2, then re-enable tracker.
            DayActivityTimelineManager mgr2 = timeGO.AddComponent<DayActivityTimelineManager>();
            trackerGO.SetActive(true);
            yield return null;

            FieldInfo activityEventField = typeof(DayActivityTimelineManager).GetField("OnActivityChanged", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(activityEventField, "Could not reflect DayActivityTimelineManager.OnActivityChanged.");

            int countToTracker = CountDelegatesTargeting(activityEventField.GetValue(mgr2) as Delegate, tracker);
            Assert.AreEqual(1, countToTracker, "CombatPhaseTrackerUI must re-subscribe to new DayActivityTimelineManager #2 exactly once.");

            TextMeshProUGUI detailTmp = GetField<TextMeshProUGUI>(tracker, "activityDetailText");
            Assert.IsNotNull(detailTmp);
            detailTmp.text = "RC06_SENTINEL";
            mgr2.EvaluateCurrentActivity(forceNotify: true);
            Assert.AreEqual(
                mgr2.CurrentActivity.activityDescription,
                detailTmp.text,
                "CombatPhaseTrackerUI must receive OnActivityChanged events from DayActivityTimelineManager #2.");

            // Repeated disable/enable must keep exact 1x subscription.
            trackerGO.SetActive(false);
            trackerGO.SetActive(true);
            int countAfterToggle = CountDelegatesTargeting(activityEventField.GetValue(mgr2) as Delegate, tracker);
            Assert.AreEqual(1, countAfterToggle, "Toggling CombatPhaseTrackerUI must never stack duplicate subscriptions.");
        }

        private static int CountDelegatesTargeting(Delegate multicast, object expectedTarget)
        {
            if (multicast == null) return 0;
            int count = 0;
            Delegate[] list = multicast.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                if (ReferenceEquals(list[i].Target, expectedTarget))
                {
                    count++;
                }
            }
            return count;
        }

        [UnityTest]
        public IEnumerator RC06_PlayMode_SettingsUIController_OnDestroyRemovesListeners_AndRebindDoesNotStack()
        {
            GameObject controlsRoot = Track(new GameObject("RC06_SettingsControls"));
            Slider soundSlider = CreateChild<Slider>(controlsRoot.transform, "SoundSlider");
            Slider musicSlider = CreateChild<Slider>(controlsRoot.transform, "MusicSlider");
            Slider sfxSlider = CreateChild<Slider>(controlsRoot.transform, "SFXSlider");
            Button musicButton = CreateChild<Button>(controlsRoot.transform, "MusicButton");
            Button soundButton = CreateChild<Button>(controlsRoot.transform, "SoundButton");
            Button sfxButton = CreateChild<Button>(controlsRoot.transform, "SFXButton");
            Button backButton = CreateChild<Button>(controlsRoot.transform, "BackButton");
            Toggle fullscreenToggle = CreateChild<Toggle>(controlsRoot.transform, "FullscreenToggle");
            Toggle muteAllToggle = CreateChild<Toggle>(controlsRoot.transform, "MuteAllToggle");
            Slider qualitySlider = CreateChild<Slider>(controlsRoot.transform, "QualitySlider");
            TMP_Dropdown resDropdown = CreateChild<TMP_Dropdown>(controlsRoot.transform, "ResolutionDropdown");
            TMP_Dropdown qualityDropdown = CreateChild<TMP_Dropdown>(controlsRoot.transform, "QualityDropdown");

            int externalClicks = 0;
            musicButton.onClick.AddListener(() => externalClicks++);

            GameObject controllerGO = Track(new GameObject("RC06_SettingsController"));
            controllerGO.SetActive(false);
            SettingsUIController controller = controllerGO.AddComponent<SettingsUIController>();

            SetField(controller, "soundVolumeSlider", soundSlider);
            SetField(controller, "musicVolumeSlider", musicSlider);
            SetField(controller, "sfxVolumeSlider", sfxSlider);
            SetField(controller, "musicButton", musicButton);
            SetField(controller, "soundButton", soundButton);
            SetField(controller, "sfxButton", sfxButton);
            SetField(controller, "backButton", backButton);
            SetField(controller, "fullscreenToggle", fullscreenToggle);
            SetField(controller, "muteAllToggle", muteAllToggle);
            SetField(controller, "qualitySlider", qualitySlider);
            SetField(controller, "resolutionDropdown", resDropdown);
            SetField(controller, "qualityDropdown", qualityDropdown);

            PlayerPrefs.SetFloat("SoundVolume", 0.75f);
            PlayerPrefs.SetInt("MusicMuted", 0);

            controllerGO.SetActive(true);
            yield return null;

            // Simulate repeated Awake/re-init — must not stack duplicate listeners.
            MethodInfo awakeMi = typeof(SettingsUIController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(awakeMi);
            awakeMi.Invoke(controller, null);

            Assert.AreEqual(1, GetRuntimeListenerCount(soundSlider.onValueChanged), "Sound slider must not stack listeners on repeated init.");
            Assert.AreEqual(2, GetRuntimeListenerCount(musicButton.onClick), "Music button must keep external listener + 1 controller listener.");

            // Destroy ONLY the controller component/GO while keeping UI controls alive.
            UnityEngine.Object.DestroyImmediate(controllerGO);

            Assert.AreEqual(0, GetRuntimeListenerCount(soundSlider.onValueChanged), "OnDestroy must remove soundSlider listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(musicSlider.onValueChanged), "OnDestroy must remove musicSlider listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(sfxSlider.onValueChanged), "OnDestroy must remove sfxSlider listener.");
            Assert.AreEqual(1, GetRuntimeListenerCount(musicButton.onClick), "OnDestroy must remove controller listener while preserving external listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(soundButton.onClick), "OnDestroy must remove soundButton listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(sfxButton.onClick), "OnDestroy must remove sfxButton listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(backButton.onClick), "OnDestroy must remove backButton listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(fullscreenToggle.onValueChanged), "OnDestroy must remove fullscreenToggle listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(muteAllToggle.onValueChanged), "OnDestroy must remove muteAllToggle listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(qualitySlider.onValueChanged), "OnDestroy must remove qualitySlider listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(resDropdown.onValueChanged), "OnDestroy must remove resolutionDropdown listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(qualityDropdown.onValueChanged), "OnDestroy must remove qualityDropdown listener.");

            // Invoke controls after controller destruction to prove no side effects remain.
            PlayerPrefs.SetFloat("SoundVolume", 0.91f);
            PlayerPrefs.SetInt("MusicMuted", 0);
            externalClicks = 0;

            soundSlider.onValueChanged.Invoke(0.22f);
            musicButton.onClick.Invoke();

            Assert.AreEqual(0.91f, PlayerPrefs.GetFloat("SoundVolume"), 0.001f, "Destroyed SettingsUIController must not mutate PlayerPrefs on slider change.");
            Assert.AreEqual(0, PlayerPrefs.GetInt("MusicMuted"), "Destroyed SettingsUIController must not mutate MusicMuted on button click.");
            Assert.AreEqual(1, externalClicks, "External listener on musicButton must remain intact.");
        }

        [UnityTest]
        public IEnumerator RC06_PlayMode_BedSleepConfirmationUI_And_DailyReportModalUI_OnDestroyRemovesButtonListeners()
        {
            Canvas canvas = Track(CreateOverlayCanvas("UI_Canvas").gameObject).GetComponent<Canvas>();

            // 1. BedSleepConfirmationUI
            int confirmCount = 0;
            int cancelCount = 0;
            BedSleepConfirmationUI.Show("Sweet Potato", () => confirmCount++, () => cancelCount++);
            BedSleepConfirmationUI bedUI = UnityEngine.Object.FindFirstObjectByType<BedSleepConfirmationUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(bedUI);
            Track(bedUI.gameObject);

            GameObject modalRootGO = GetField<GameObject>(bedUI, "modalRoot");
            Assert.IsNotNull(modalRootGO, "Expected BedSleepConfirmationUI.modalRoot to be constructed.");
            Transform modalRoot = modalRootGO.transform;
            Track(modalRoot.root.gameObject);
            Button backdropBtn = modalRoot.Find("Backdrop")?.GetComponent<Button>();
            Button cancelBtn = modalRoot.Find("DialogCard/ButtonRow/CancelBtn")?.GetComponent<Button>();
            Button confirmBtn = modalRoot.Find("DialogCard/ButtonRow/ConfirmBtn")?.GetComponent<Button>();
            Assert.IsNotNull(backdropBtn);
            Assert.IsNotNull(cancelBtn);
            Assert.IsNotNull(confirmBtn);

            Assert.AreEqual(1, GetRuntimeListenerCount(backdropBtn.onClick));
            Assert.AreEqual(1, GetRuntimeListenerCount(cancelBtn.onClick));
            Assert.AreEqual(1, GetRuntimeListenerCount(confirmBtn.onClick));

            UnityEngine.Object.DestroyImmediate(bedUI);

            Assert.AreEqual(0, GetRuntimeListenerCount(backdropBtn.onClick), "BedSleepConfirmationUI.OnDestroy must remove backdrop listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(cancelBtn.onClick), "BedSleepConfirmationUI.OnDestroy must remove cancel listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(confirmBtn.onClick), "BedSleepConfirmationUI.OnDestroy must remove confirm listener.");

            confirmBtn.onClick.Invoke();
            cancelBtn.onClick.Invoke();
            Assert.AreEqual(0, confirmCount, "Destroyed BedSleepConfirmationUI must not invoke confirm callback.");
            Assert.AreEqual(0, cancelCount, "Destroyed BedSleepConfirmationUI must not invoke cancel callback.");

            // 2. DailyReportModalUI
            GameObject reportGO = new GameObject("DailyReportModalUI");
            reportGO.transform.SetParent(canvas.transform, false);
            DailyReportModalUI reportUI = reportGO.AddComponent<DailyReportModalUI>();
            int continueCount = 0;
            reportUI.ShowReport(1, () => continueCount++);

            Button continueBtn = reportGO.transform.Find("Panel_DailyReport/Card_Dialog/Btn_Continue")?.GetComponent<Button>();
            Assert.IsNotNull(continueBtn);
            Assert.AreEqual(1, GetRuntimeListenerCount(continueBtn.onClick));

            UnityEngine.Object.DestroyImmediate(reportUI);
            Assert.AreEqual(0, GetRuntimeListenerCount(continueBtn.onClick), "DailyReportModalUI.OnDestroy must remove continueButton listener.");
            continueBtn.onClick.Invoke();
            Assert.AreEqual(0, continueCount, "Destroyed DailyReportModalUI must not invoke continue callback.");

            yield return null;
        }

        [UnityTest]
        public IEnumerator RC06_PlayMode_WorldMapUI_MerchantShopUI_And_WorkbenchUI_CleanupAndAntiStacking()
        {
            Canvas canvas = Track(CreateOverlayCanvas("UI_Canvas").gameObject).GetComponent<Canvas>();

            // 1. WorldMapUI
            Button mapCloseBtn = CreateChild<Button>(canvas.transform, "MapCloseBtn");
            int externalMapClicks = 0;
            mapCloseBtn.onClick.AddListener(() => externalMapClicks++);
            GameObject poiContainerGO = new GameObject("POIContainer", typeof(RectTransform));
            poiContainerGO.transform.SetParent(canvas.transform, false);

            GameObject mapGO = new GameObject("RC06_WorldMapUI");
            mapGO.transform.SetParent(canvas.transform, false);
            mapGO.SetActive(false);
            WorldMapUI worldMap = mapGO.AddComponent<WorldMapUI>();
            SetField(worldMap, "closeButton", mapCloseBtn);
            SetField(worldMap, "poiContainer", poiContainerGO.transform);
            mapGO.SetActive(true);
            yield return null;

            Assert.AreEqual(2, GetRuntimeListenerCount(mapCloseBtn.onClick), "WorldMapUI should register CloseModal alongside external listener.");

            MethodInfo spawnPoiMi = typeof(WorldMapUI).GetMethod("SpawnPOIMarkers", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(spawnPoiMi);
            spawnPoiMi.Invoke(worldMap, null);

            EventTrigger[] poiTriggers = poiContainerGO.GetComponentsInChildren<EventTrigger>(true);
            Assert.Greater(poiTriggers.Length, 0, "Expected POI EventTriggers to be spawned.");

            UnityEngine.Object.DestroyImmediate(worldMap);

            Assert.AreEqual(1, GetRuntimeListenerCount(mapCloseBtn.onClick), "WorldMapUI.OnDestroy must remove CloseModal while preserving external listener.");
            for (int i = 0; i < poiTriggers.Length; i++)
            {
                for (int e = 0; e < poiTriggers[i].triggers.Count; e++)
                {
                    Assert.AreEqual(0, GetRuntimeListenerCount(poiTriggers[i].triggers[e].callback), "WorldMapUI.OnDestroy must remove POI EventTrigger listeners.");
                }
            }

            // 2. MerchantShopUI
            GameObject shopGO = new GameObject("RC06_MerchantShopUI");
            shopGO.transform.SetParent(canvas.transform, false);
            MerchantShopUI shopUI = shopGO.AddComponent<MerchantShopUI>();

            Button shopCloseBtn = GetField<Button>(shopUI, "closeButton");
            Button shopBottomCloseBtn = GetField<Button>(shopUI, "bottomCloseButton");
            Button shopBackdropBtn = GetField<Button>(shopUI, "backdropButton");
            Button shopBuyTabBtn = GetField<Button>(shopUI, "buyTabButton");
            Button shopSellTabBtn = GetField<Button>(shopUI, "sellTabButton");
            List<Button> filterButtons = GetField<List<Button>>(shopUI, "filterButtons");

            int externalShopClicks = 0;
            shopCloseBtn.onClick.AddListener(() => externalShopClicks++);

            // Call ResolveReferencesAndBind 3x to verify external listener preservation & zero stacking.
            shopUI.ResolveReferencesAndBind();
            shopUI.ResolveReferencesAndBind();
            shopUI.ResolveReferencesAndBind();

            Assert.AreEqual(2, GetRuntimeListenerCount(shopCloseBtn.onClick), "MerchantShopUI.ResolveReferencesAndBind must preserve external listeners and not stack CloseShop.");
            Assert.AreEqual(1, GetRuntimeListenerCount(shopBottomCloseBtn.onClick));
            Assert.AreEqual(1, GetRuntimeListenerCount(shopBackdropBtn.onClick));
            Assert.AreEqual(1, GetRuntimeListenerCount(shopBuyTabBtn.onClick));
            Assert.AreEqual(1, GetRuntimeListenerCount(shopSellTabBtn.onClick));
            Assert.AreEqual(4, filterButtons.Count);
            for (int i = 0; i < filterButtons.Count; i++)
            {
                Assert.AreEqual(1, GetRuntimeListenerCount(filterButtons[i].onClick));
            }

            UnityEngine.Object.DestroyImmediate(shopUI);

            Assert.AreEqual(1, GetRuntimeListenerCount(shopCloseBtn.onClick), "MerchantShopUI.OnDestroy must remove CloseShop while preserving external listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(shopBottomCloseBtn.onClick));
            Assert.AreEqual(0, GetRuntimeListenerCount(shopBackdropBtn.onClick));
            Assert.AreEqual(0, GetRuntimeListenerCount(shopBuyTabBtn.onClick));
            Assert.AreEqual(0, GetRuntimeListenerCount(shopSellTabBtn.onClick));
            for (int i = 0; i < filterButtons.Count; i++)
            {
                Assert.AreEqual(0, GetRuntimeListenerCount(filterButtons[i].onClick));
            }

            // 3. WorkbenchUI
            GameObject workbenchGO = new GameObject("RC06_WorkbenchUI");
            workbenchGO.transform.SetParent(canvas.transform, false);
            WorkbenchUI workbenchUI = workbenchGO.AddComponent<WorkbenchUI>();

            Button tabWeaponBtn = GetField<Button>(workbenchUI, "tabWeaponButton");
            Button upgradeBaseBtn = GetField<Button>(workbenchUI, "upgradeBaseButton");
            Button expandLandBtn = GetField<Button>(workbenchUI, "expandFarmlandButton");
            Button armOverdriveBtn = GetField<Button>(workbenchUI, "armOverdriveButton");
            Button specAcceptBtn = GetField<Button>(workbenchUI, "specConfirmAcceptButton");
            Button[] logisticsBtns = GetField<Button[]>(workbenchUI, "logisticsUpgradeButtons");
            Array setBlueprints = GetField<Array>(workbenchUI, "setBlueprints");
            object bp0 = setBlueprints.GetValue(0);
            FieldInfo bpBtnField = bp0.GetType().GetField("ActionButton", BindingFlags.Instance | BindingFlags.Public);
            Button bpActionBtn = (Button)bpBtnField.GetValue(bp0);

            Assert.AreEqual(1, GetRuntimeListenerCount(tabWeaponBtn.onClick));
            Assert.AreEqual(1, GetRuntimeListenerCount(upgradeBaseBtn.onClick));
            Assert.AreEqual(1, GetRuntimeListenerCount(expandLandBtn.onClick));
            Assert.AreEqual(1, GetRuntimeListenerCount(armOverdriveBtn.onClick));
            Assert.AreEqual(1, GetRuntimeListenerCount(specAcceptBtn.onClick));
            Assert.AreEqual(1, GetRuntimeListenerCount(logisticsBtns[0].onClick));
            Assert.AreEqual(1, GetRuntimeListenerCount(bpActionBtn.onClick));

            UnityEngine.Object.DestroyImmediate(workbenchUI);

            Assert.AreEqual(0, GetRuntimeListenerCount(tabWeaponBtn.onClick), "WorkbenchUI.OnDestroy must remove tabWeaponButton listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(upgradeBaseBtn.onClick), "WorkbenchUI.OnDestroy must remove upgradeBaseButton listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(expandLandBtn.onClick), "WorkbenchUI.OnDestroy must remove expandFarmlandButton listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(armOverdriveBtn.onClick), "WorkbenchUI.OnDestroy must remove armOverdriveButton listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(specAcceptBtn.onClick), "WorkbenchUI.OnDestroy must remove specConfirmAcceptButton listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(logisticsBtns[0].onClick), "WorkbenchUI.OnDestroy must remove logisticsUpgradeButtons listener.");
            Assert.AreEqual(0, GetRuntimeListenerCount(bpActionBtn.onClick), "WorkbenchUI.OnDestroy must remove blueprint ActionButton listener.");
        }

        private static T CreateChild<T>(Transform parent, string name) where T : Component
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(T));
            go.transform.SetParent(parent, false);
            return go.GetComponent<T>();
        }
    }
}
