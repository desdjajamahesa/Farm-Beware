using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using Features.Time.Atmosphere;
using FeaturesFarming;
using FeaturesStoryline;
using FeaturesStoryline.UI;
using FeaturesTime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_RC14_PlayMode
    {
        private readonly List<UnityEngine.Object> _trackedObjects = new List<UnityEngine.Object>();
        private readonly List<string> _capturedLogs = new List<string>();
        private readonly List<string> _unexpectedErrorLogs = new List<string>();
        private bool _capturingLogs;

        private AmbientMode _savedAmbientMode;
        private Color _savedAmbientLight;
        private Color _savedAmbientSky;
        private Color _savedAmbientEquator;
        private Color _savedAmbientGround;
        private bool _savedFog;
        private FogMode _savedFogMode;
        private Color _savedFogColor;
        private float _savedFogDensity;
        private float _savedFogStart;
        private float _savedFogEnd;

        [SetUp]
        public void SetUp()
        {
            SaveRenderSettings();

            _capturedLogs.Clear();
            _unexpectedErrorLogs.Clear();
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;

            CleanupSceneArtifacts();
            ResetSingletons();
            ServiceLocator.Reset();

            if (UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null)
            {
                var listenerGo = Track(new GameObject("RC14_AudioListener"));
                listenerGo.AddComponent<AudioListener>();
            }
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

            CleanupSceneArtifacts();
            ResetSingletons();
            ServiceLocator.Reset();
            RestoreRenderSettings();
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (condition != null)
            {
                _capturedLogs.Add(condition);
            }

            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
            {
                _unexpectedErrorLogs.Add($"[{type}] {condition}");
            }
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null)
            {
                _trackedObjects.Add(obj);
            }
            return obj;
        }

        private int CountBaselineCacheLogs()
        {
            int count = 0;
            for (int i = 0; i < _capturedLogs.Count; i++)
            {
                string msg = _capturedLogs[i];
                if (msg.Contains("[StorylineManager]") && msg.Contains("Cached baseline atmosphere"))
                {
                    count++;
                }
            }
            return count;
        }

        private int CountFarmingRegisterLogs()
        {
            int count = 0;
            for (int i = 0; i < _capturedLogs.Count; i++)
            {
                string msg = _capturedLogs[i];
                if (msg.Contains("[FarmingManager] Registered ") && msg.Contains("active farmland plots."))
                {
                    count++;
                }
            }
            return count;
        }

        private void SaveRenderSettings()
        {
            _savedAmbientMode = RenderSettings.ambientMode;
            _savedAmbientLight = RenderSettings.ambientLight;
            _savedAmbientSky = RenderSettings.ambientSkyColor;
            _savedAmbientEquator = RenderSettings.ambientEquatorColor;
            _savedAmbientGround = RenderSettings.ambientGroundColor;
            _savedFog = RenderSettings.fog;
            _savedFogMode = RenderSettings.fogMode;
            _savedFogColor = RenderSettings.fogColor;
            _savedFogDensity = RenderSettings.fogDensity;
            _savedFogStart = RenderSettings.fogStartDistance;
            _savedFogEnd = RenderSettings.fogEndDistance;
        }

        private void RestoreRenderSettings()
        {
            RenderSettings.ambientMode = _savedAmbientMode;
            RenderSettings.ambientLight = _savedAmbientLight;
            RenderSettings.ambientSkyColor = _savedAmbientSky;
            RenderSettings.ambientEquatorColor = _savedAmbientEquator;
            RenderSettings.ambientGroundColor = _savedAmbientGround;
            RenderSettings.fog = _savedFog;
            RenderSettings.fogMode = _savedFogMode;
            RenderSettings.fogColor = _savedFogColor;
            RenderSettings.fogDensity = _savedFogDensity;
            RenderSettings.fogStartDistance = _savedFogStart;
            RenderSettings.fogEndDistance = _savedFogEnd;
        }

        private static void CleanupSceneArtifacts()
        {
            DestroyAllOfType<StorylineManager>();
            DestroyAllOfType<StorylineUI>();
            DestroyAllOfType<JournalUI>();
            DestroyAllOfType<LightingAndAtmosphereDirector>();
            DestroyAllOfType<FeaturesTime.Atmosphere.DayNightLightingController>();
            DestroyAllOfType<DayNightTimeManager>();
            DestroyAllOfType<TimeManager>();
            DestroyAllOfType<DayActivityTimelineManager>();
            DestroyAllOfType<FarmingManager>();
            DestroyAllOfType<FarmlandTile>();
            DestroyAllOfType<FarmlandExpansionManager>();
        }

        private static void ResetSingletons()
        {
            InvokeSubsystemResetIfPresent(typeof(StorylineManager));
            InvokeSubsystemResetIfPresent(typeof(LightingAndAtmosphereDirector));
            InvokeSubsystemResetIfPresent(typeof(DayNightTimeManager));
            InvokeSubsystemResetIfPresent(typeof(FarmingManager));
            InvokeSubsystemResetIfPresent(typeof(StorylineUI));
            InvokeSubsystemResetIfPresent(typeof(JournalUI));
            StorylineManager.Instance = null;
            FarmlandExpansionManager.Instance = null;
        }

        private static void DestroyAllOfType<T>() where T : Component
        {
            T[] objects = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < objects.Length; i++)
            {
                if (objects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(objects[i].gameObject);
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
        public IEnumerator RC14_PlayMode_StorylineAtmosphere_DirectBootWithDirector_NeverCachesBlueOrDuplicatesAndRestoresNightPhase()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientLight = Color.blue;

            var timeGo = Track(new GameObject("RC14_DayNightTimeManager"));
            var dayNightTime = timeGo.AddComponent<DayNightTimeManager>();
            dayNightTime.SetDayAndTime(1, 10f, notifyEvents: false);

            var lightGo = Track(new GameObject("RC14_SunLight"));
            var sunLight = lightGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;

            var directorGo = Track(new GameObject("RC14_LightingDirector"));
            var director = directorGo.AddComponent<LightingAndAtmosphereDirector>();

            var storyGo = Track(new GameObject("RC14_StorylineManager"));
            var storyMgr = storyGo.AddComponent<StorylineManager>();

            yield return null;

            Assert.AreEqual(
                1,
                CountBaselineCacheLogs(),
                "StorylineManager startup must cache baseline atmosphere exactly once (without Awake + HandleSceneLoaded duplication).");

            var baselineField = typeof(StorylineManager).GetField("_baselineAmbientLight", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(baselineField, "Expected _baselineAmbientLight field on StorylineManager.");
            Color cachedBaseline = (Color)baselineField.GetValue(storyMgr);
            Assert.Greater(
                Vector4.Distance(cachedBaseline, Color.blue),
                0.1f,
                $"Cached baseline ambient must not capture raw uninitialized RGBA(0,0,1,1), got {cachedBaseline}.");

            dayNightTime.SetDayAndTime(95, 21f, notifyEvents: false);
            director.ApplyPresetInstant(DayPhase.Night);
            Color expectedNightAmbient = RenderSettings.ambientLight;
            Assert.Greater(
                Vector4.Distance(expectedNightAmbient, Color.blue),
                0.1f,
                "Active night phase ambient should not be Color.blue.");

            storyMgr.ApplyEndgameAtmosphere();
            Assert.Greater(
                Vector4.Distance(RenderSettings.ambientLight, expectedNightAmbient),
                0.1f,
                "ApplyEndgameAtmosphere should temporarily override ambient to Crimson Horizon.");

            storyMgr.RestoreAtmosphere();
            Assert.Greater(
                Vector4.Distance(RenderSettings.ambientLight, Color.blue),
                0.1f,
                $"RestoreAtmosphere must never revert ambient back to raw RGBA(0,0,1,1), got {RenderSettings.ambientLight}.");
            Assert.Less(
                Vector4.Distance(RenderSettings.ambientLight, expectedNightAmbient),
                0.02f,
                $"RestoreAtmosphere must restore active Night phase ambient {expectedNightAmbient}, not {RenderSettings.ambientLight}.");
            Assert.AreEqual(
                1,
                CountBaselineCacheLogs(),
                "Applying/restoring atmosphere must not duplicate baseline cache logs.");
            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC14_PlayMode_StorylineAtmosphere_SceneLoadedAndStandaloneController_CachesOnceAndRestoresNightPhase()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientLight = Color.blue;

            var timeGo = Track(new GameObject("RC14_LegacyTimeManager"));
            var timeMgr = timeGo.AddComponent<TimeManager>();
            timeMgr.SetTimeState(1, TimeManager.DayPhase.Night, false, notifyPhaseChanged: false);

            var lightGo = Track(new GameObject("RC14_SunLight"));
            var sunLight = lightGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;

            var controllerGo = Track(new GameObject("RC14_DayNightLightingController"));
            controllerGo.AddComponent<FeaturesTime.Atmosphere.DayNightLightingController>();

            var storyGo = Track(new GameObject("RC14_StorylineManager"));
            var storyMgr = storyGo.AddComponent<StorylineManager>();
            storyMgr.HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

            yield return null;

            Assert.AreEqual(
                1,
                CountBaselineCacheLogs(),
                "Awake + HandleSceneLoaded during startup must cache baseline atmosphere only once.");

            Color expectedNightAmbient = RenderSettings.ambientLight;
            Assert.Greater(
                Vector4.Distance(expectedNightAmbient, Color.blue),
                0.1f,
                "DayNightLightingController should have applied Night ambient after Start().");

            storyMgr.ApplyEndgameAtmosphere();
            Assert.Greater(
                Vector4.Distance(RenderSettings.ambientLight, expectedNightAmbient),
                0.1f,
                "ApplyEndgameAtmosphere should apply crimson ambient.");

            storyMgr.RestoreAtmosphere();
            Assert.Greater(
                Vector4.Distance(RenderSettings.ambientLight, Color.blue),
                0.1f,
                "RestoreAtmosphere must never revert ambient back to raw RGBA(0,0,1,1).");
            Assert.Less(
                Vector4.Distance(RenderSettings.ambientLight, expectedNightAmbient),
                0.02f,
                $"RestoreAtmosphere must restore Night phase ambient {expectedNightAmbient}, got {RenderSettings.ambientLight}.");
            Assert.AreEqual(1, CountBaselineCacheLogs());
            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC14_PlayMode_StorylineAtmosphere_NoLightingSystem_FallsBackToCachedBaseline()
        {
            Color customBaseline = new Color(0.45f, 0.55f, 0.65f, 1f);
            RenderSettings.ambientLight = customBaseline;

            var storyGo = Track(new GameObject("RC14_StorylineOnly"));
            var storyMgr = storyGo.AddComponent<StorylineManager>();

            yield return null;

            Assert.AreEqual(1, CountBaselineCacheLogs());

            storyMgr.ApplyEndgameAtmosphere();
            Assert.Greater(
                Vector4.Distance(RenderSettings.ambientLight, customBaseline),
                0.1f,
                "ApplyEndgameAtmosphere must override custom baseline.");

            storyMgr.RestoreAtmosphere();
            Assert.Less(
                Vector4.Distance(RenderSettings.ambientLight, customBaseline),
                0.02f,
                $"Without an active lighting director/controller, RestoreAtmosphere must fall back to cached baseline {customBaseline}.");
            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC14_PlayMode_FarmingManager_SingleBootstrapScan_RegistersAllTilesOnceAndSupportsExplicitRefresh()
        {
            var tile1 = Track(new GameObject("FarmlandPlot_1")).AddComponent<FarmlandTile>();
            var tile2 = Track(new GameObject("FarmlandPlot_2")).AddComponent<FarmlandTile>();
            var tile3 = Track(new GameObject("FarmlandPlot_3")).AddComponent<FarmlandTile>();

            var fmGo = Track(new GameObject("RC14_FarmingManager"));
            var fm = fmGo.AddComponent<FarmingManager>();

            yield return null;

            Assert.AreEqual(
                1,
                CountFarmingRegisterLogs(),
                "FarmingManager startup (Awake + Start) must scan and register farmland tiles exactly once.");
            Assert.IsNotNull(fm.FarmTiles);
            Assert.AreEqual(3, fm.FarmTiles.Count);
            CollectionAssert.Contains(fm.FarmTiles, tile1);
            CollectionAssert.Contains(fm.FarmTiles, tile2);
            CollectionAssert.Contains(fm.FarmTiles, tile3);

            var tile4 = Track(new GameObject("FarmlandPlot_4")).AddComponent<FarmlandTile>();
            fm.RefreshFarmTiles();

            Assert.AreEqual(
                2,
                CountFarmingRegisterLogs(),
                "Explicit RefreshFarmTiles() call must re-scan and update registered farmland plots.");
            Assert.AreEqual(4, fm.FarmTiles.Count);
            CollectionAssert.Contains(fm.FarmTiles, tile4);
            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }

        [UnityTest]
        public IEnumerator RC14_PlayMode_FarmingManager_CreatedBeforeTiles_RegistersAllTilesInSingleStartScan()
        {
            var fmGo = Track(new GameObject("RC14_FarmingManager"));
            var fm = fmGo.AddComponent<FarmingManager>();

            var tile1 = Track(new GameObject("FarmlandPlot_1")).AddComponent<FarmlandTile>();
            var tile2 = Track(new GameObject("FarmlandPlot_2")).AddComponent<FarmlandTile>();

            yield return null;

            Assert.AreEqual(
                1,
                CountFarmingRegisterLogs(),
                "FarmingManager created before tiles in the same frame must register all tiles in a single Start scan.");
            Assert.AreEqual(2, fm.FarmTiles.Count);
            CollectionAssert.Contains(fm.FarmTiles, tile1);
            CollectionAssert.Contains(fm.FarmTiles, tile2);
            Assert.IsEmpty(_unexpectedErrorLogs, string.Join("\n", _unexpectedErrorLogs));
        }
    }
}
