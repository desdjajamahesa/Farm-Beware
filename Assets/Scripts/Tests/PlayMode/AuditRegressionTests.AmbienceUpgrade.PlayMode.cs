using System.Collections;
using System.Collections.Generic;
using FarmBeware.Core.Runtime;
using Features.Time.Atmosphere;
using FeaturesCombat;
using FeaturesCombat.Wave;
using FeaturesFarming;
using FeaturesRendering.Lighting;
using FeaturesTime;
using FeaturesTime.Atmosphere;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_AmbienceUpgrade_PlayMode : PlayModeTestBase
    {
        private AmbientMode _savedAmbientMode;
        private Color _savedAmbientSky;
        private Color _savedAmbientEquator;
        private Color _savedAmbientGround;
        private bool _savedFog;
        private FogMode _savedFogMode;
        private Color _savedFogColor;
        private float _savedFogDensity;

        [SetUp]
        public void SetUp()
        {
            _savedAmbientMode = RenderSettings.ambientMode;
            _savedAmbientSky = RenderSettings.ambientSkyColor;
            _savedAmbientEquator = RenderSettings.ambientEquatorColor;
            _savedAmbientGround = RenderSettings.ambientGroundColor;
            _savedFog = RenderSettings.fog;
            _savedFogMode = RenderSettings.fogMode;
            _savedFogColor = RenderSettings.fogColor;
            _savedFogDensity = RenderSettings.fogDensity;

            BeginLogCapture();
            ResetModalStateDefaults();
            ServiceLocator.Reset();
            DestroyAllOfType<global::Features.Time.Atmosphere.LightingAndAtmosphereDirector>();
            DestroyAllOfType<DayNightLightingController>();
            DestroyAllOfType<DayNightVolumeController>();
            DestroyAllOfType<AmbientAtmosphereVfxController>();
            DestroyAllOfType<DayNightTimeManager>();
            DestroyAllOfType<TimeManager>();
            DestroyAllOfType<FarmlandExpansionManager>();
            InvokeSubsystemResetIfPresent(typeof(global::Features.Time.Atmosphere.LightingAndAtmosphereDirector));
            InvokeSubsystemResetIfPresent(typeof(DayNightVolumeController));
            InvokeSubsystemResetIfPresent(typeof(DayNightTimeManager));
            FarmlandExpansionManager.Instance = null;
        }

        [TearDown]
        public void TearDown()
        {
            EndLogCapture();
            DestroyTrackedObjects();
            InvokeSubsystemResetIfPresent(typeof(global::Features.Time.Atmosphere.LightingAndAtmosphereDirector));
            InvokeSubsystemResetIfPresent(typeof(DayNightVolumeController));
            InvokeSubsystemResetIfPresent(typeof(DayNightTimeManager));
            FarmlandExpansionManager.Instance = null;
            ServiceLocator.Reset();
            ResetModalStateDefaults();

            RenderSettings.ambientMode = _savedAmbientMode;
            RenderSettings.ambientSkyColor = _savedAmbientSky;
            RenderSettings.ambientEquatorColor = _savedAmbientEquator;
            RenderSettings.ambientGroundColor = _savedAmbientGround;
            RenderSettings.fog = _savedFog;
            RenderSettings.fogMode = _savedFogMode;
            RenderSettings.fogColor = _savedFogColor;
            RenderSettings.fogDensity = _savedFogDensity;

            AssertNoUnexpectedErrorLogs("AmbienceUpgrade PlayMode test");
        }

        private static bool HasShadowAtlasWarning(List<string> logs)
        {
            for (int i = 0; i < logs.Count; i++)
            {
                if (logs[i] != null && logs[i].Contains("shadow atlas")) return true;
            }
            return false;
        }

        [UnityTest]
        public IEnumerator Ambience_OptionA_Day24Normal_Day25HarvestMoon_Day26RevertsWhileBuffActive()
        {
            var capturedWarnings = new List<string>();
            Application.LogCallback capture = (msg, _, type) =>
            {
                if (type == LogType.Warning || type == LogType.Error) capturedWarnings.Add(msg);
            };
            Application.logMessageReceived += capture;

            try
            {
                GameObject timeGo = Track(new GameObject("AMB_Time"));
                var tm = timeGo.AddComponent<TimeManager>();
                var dntm = timeGo.AddComponent<DayNightTimeManager>();
                tm.SetTimeState(24, TimeManager.DayPhase.Day, false, notifyPhaseChanged: false);
                dntm.SetDayAndTime(24, 12.0f, notifyEvents: false);

                GameObject expGo = Track(new GameObject("AMB_Expansion"));
                var expansion = expGo.AddComponent<FarmlandExpansionManager>();

                GameObject sunGo = Track(new GameObject("AMB_Sun"));
                var sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;

                GameObject volGo = Track(new GameObject("AMB_Volume"));
                var vol = volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.profile = ScriptableObject.CreateInstance<VolumeProfile>();
                var dnvc = volGo.AddComponent<DayNightVolumeController>();

                GameObject vfxGo = Track(new GameObject("AMB_VFX"));
                var vfx = vfxGo.AddComponent<AmbientAtmosphereVfxController>();

                GameObject dirGo = Track(new GameObject("AMB_Director"));
                var director = dirGo.AddComponent<global::Features.Time.Atmosphere.LightingAndAtmosphereDirector>();
                // Standalone controller coexisting to prove SSOT yields cleanly
                dirGo.AddComponent<DayNightLightingController>();

                GameObject playerGo = Track(new GameObject("AMB_Player"));
                var lanternGo = new GameObject("PlayerLantern");
                lanternGo.transform.SetParent(playerGo.transform, false);
                var lanternLight = lanternGo.AddComponent<Light>();
                lanternLight.type = LightType.Point;
                lanternLight.shadows = LightShadows.Soft; // must be forced to None by HeroNightHighlightReceiver
                var heroVisGo = new GameObject("HeroMesh");
                heroVisGo.transform.SetParent(playerGo.transform, false);
                heroVisGo.AddComponent<MeshFilter>();
                heroVisGo.AddComponent<MeshRenderer>();
                var heroReceiver = heroVisGo.AddComponent<HeroNightHighlightReceiver>();

                GameObject teleGo = Track(new GameObject("AMB_Telegraph"));
                var telegraph = teleGo.AddComponent<CombatTelegraphDecal>();
                telegraph.Initialize(2.0f);
                teleGo.SetActive(true);

                yield return null;
                yield return null;

                // --- DAY 24 NOON: Mediterranean Toon ---
                dntm.SetDayAndTime(24, 12.0f, notifyEvents: true);
                yield return null;

                Assert.IsFalse(EnemyDayScalingEvaluator.IsHarvestMoonDay(24));
                Assert.AreEqual(AmbienceThemeKind.MediterraneanToon, director.ActiveThemeKind);
                Assert.AreEqual(FogMode.ExponentialSquared, RenderSettings.fogMode);
                Assert.Greater(sun.intensity, 1.3f, "Normal Day directional intensity must exceed Normal Night.");
                Assert.IsTrue(vfx.IsFirefliesActive, "Fireflies must emit on Normal Day.");
                Assert.IsFalse(vfx.IsEmbersActive, "Embers must not emit on Normal Day.");
                Assert.IsNotNull(dnvc.FilmGrainOverride);
                Assert.LessOrEqual(dnvc.FilmGrainOverride.intensity.value, 0.001f, "FilmGrain must be off on Normal Day.");
                Assert.IsFalse(telegraph.IsBloodMoonContrastActive);

                // --- DAY 25 NOON: Harvest Moon Overcast Day (Option A) ---
                dntm.SetDayAndTime(25, 12.0f, notifyEvents: true);
                yield return null;

                Assert.AreEqual(12.0f, dntm.CurrentHour, 0.05f, "SetDayAndTime must preserve target hour instead of bouncing back to 06:00.");
                Assert.IsTrue(EnemyDayScalingEvaluator.IsHarvestMoonDay(25));
                Assert.AreEqual(AmbienceThemeKind.GothicGrimdark, director.ActiveThemeKind);
                Assert.IsTrue(vfx.IsEmbersActive, "Embers must emit on Harvest Moon Overcast Day.");
                Assert.IsFalse(vfx.IsFirefliesActive, "Fireflies must stop on Harvest Moon Day.");
                Assert.GreaterOrEqual(dnvc.FilmGrainOverride.intensity.value, 0.04f, "FilmGrain must activate on Harvest Moon Day.");
                Assert.IsTrue(telegraph.IsBloodMoonContrastActive);
                Assert.Less(sun.intensity, 1.2f, "Overcast Day directional light must be dimmer than Normal Day.");

                // --- DAY 25 NIGHT: Blood Moon Night ---
                float daySunIntensity = sun.intensity;
                dntm.SetDayAndTime(25, 21.0f, notifyEvents: true);
                yield return null;

                Assert.AreEqual(AmbienceThemeKind.GothicGrimdark, director.ActiveThemeKind);
                Assert.Less(sun.intensity, daySunIntensity, "Blood Moon Night directional light must be dimmer than Day.");
                Assert.IsTrue(vfx.IsEmbersActive, "Embers must emit on Blood Moon Night.");
                Assert.IsFalse(vfx.IsFirefliesActive);
                Assert.GreaterOrEqual(dnvc.FilmGrainOverride.intensity.value, 0.05f);
                Assert.IsTrue(heroReceiver.IsHarvestMoonTheme);
                Assert.AreEqual(LightShadows.None, lanternLight.shadows, "PlayerLantern must remain shadowless.");
                Assert.Greater(lanternLight.intensity, 1.5f, "Shadowless PlayerLantern must boost on Blood Moon Night.");
                Assert.Greater(telegraph.ActiveOuterRingColor.g, 1.2f, "Blood Moon telegraph must shift to bright amber-gold.");

                // --- DAY 26 NOON: Reverts to Mediterranean Toon while [HARVEST MOON +25% GROWTH] buff is active ---
                expansion.SetHarvestMoonState(activeToday: false, nextDay: true);
                dntm.SetDayAndTime(26, 12.0f, notifyEvents: true);
                yield return null;

                Assert.AreEqual(12.0f, dntm.CurrentHour, 0.05f, "Night->Day SetDayAndTime must preserve 12:00.");
                Assert.IsTrue(expansion.IsHarvestMoonActiveToday, "Growth buff stays active on Day 26.");
                Assert.AreEqual(AmbienceThemeKind.MediterraneanToon, director.ActiveThemeKind, "Day 26 visuals must revert to Mediterranean Toon.");
                Assert.IsTrue(vfx.IsFirefliesActive, "Fireflies must resume on Day 26.");
                Assert.IsFalse(vfx.IsEmbersActive, "Embers must clear on Day 26.");
                Assert.LessOrEqual(dnvc.FilmGrainOverride.intensity.value, 0.001f, "FilmGrain must turn off on Day 26.");
                Assert.IsFalse(telegraph.IsBloodMoonContrastActive);

                // Verify ACES tonemapping preserved
                Assert.AreEqual(TonemappingMode.ACES, dnvc.GetSettingsForPhase(EnvironmentPhase.Day, false).tonemappingMode);
                Assert.AreEqual(TonemappingMode.ACES, dnvc.GetSettingsForPhase(EnvironmentPhase.Night, true).tonemappingMode);
                Assert.IsFalse(HasShadowAtlasWarning(capturedWarnings), "Zero URP shadow atlas warnings allowed.");
            }
            finally
            {
                Application.logMessageReceived -= capture;
            }
        }

        [UnityTest]
        public IEnumerator Ambience_PerceptualStops_NoGrayMidpoint_And_LampRemainsShadowless()
        {
            var normalDawn = EnvironmentLightingTheme.EvaluatePerceptualCycle(6.25f, false, false, null, null, null, null);
            var normalDusk = EnvironmentLightingTheme.EvaluatePerceptualCycle(17.0f, false, false, null, null, null, null);
            var hmDusk = EnvironmentLightingTheme.EvaluatePerceptualCycle(17.0f, false, true, null, null, null, null);
            var normalDay = EnvironmentLightingTheme.EvaluatePerceptualCycle(12.0f, false, false, null, null, null, null);
            var normalNight = EnvironmentLightingTheme.EvaluatePerceptualCycle(21.0f, true, false, null, null, null, null);

            Assert.Greater(normalDay.LightIntensity, normalNight.LightIntensity, "Normal Day key light must exceed Normal Night key light.");
            Assert.Greater(ChromaSpread(normalDawn.LightColor), 0.25f, "Normal Dawn light must stay warm/saturated, not gray.");
            Assert.Greater(ChromaSpread(normalDusk.LightColor), 0.35f, "Normal Dusk light must stay amber/saturated, not gray.");
            Assert.Greater(ChromaSpread(hmDusk.LightColor), 0.35f, "Harvest Moon Dusk light must stay bruised crimson, not gray.");

            // Garden lamp must remain shadowless even at Blood Moon 1.35x boost
            var lampGo = Track(new GameObject("AMB_GardenLamp"));
            var downGo = new GameObject("LanternDownlight");
            downGo.transform.SetParent(lampGo.transform, false);
            var downLight = downGo.AddComponent<Light>();
            var lamp = lampGo.AddComponent<OutdoorGardenLamp>();
#if UNITY_EDITOR
            var so = new UnityEditor.SerializedObject(lamp);
            so.FindProperty("downLight").objectReferenceValue = downLight;
            so.ApplyModifiedPropertiesWithoutUndo();
#else
            var downField = typeof(OutdoorGardenLamp).GetField("downLight", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(downField, "OutdoorGardenLamp.downLight field must exist.");
            downField.SetValue(lamp, downLight);
#endif

            lamp.ApplyLightSettings();
            lamp.ApplyThemeModulation(new Color(1.0f, 0.533f, 0.149f, 1.0f), 1.35f);
            yield return null;

            Assert.AreEqual(LightShadows.None, downLight.shadows, "OutdoorGardenLamp downlight must stay shadowless under Blood Moon boost.");
            Assert.Greater(downLight.intensity, lamp.NightDownIntensity * 1.2f, "Blood Moon boost must scale lamp intensity.");
        }

        private static float ChromaSpread(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return max - min;
        }
    }
}
