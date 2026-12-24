using System;
using System.Collections.Generic;
using System.Reflection;
using Core;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;
using FeaturesRendering.Vision;
using FeaturesStoryline.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_WaveC
    {
        private readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null) _cleanup.Add(obj);
            return obj;
        }

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.Reset();
            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.LastFrameUIPanelClosed = -1;
            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                ModalStackManager.Instance.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                ModalStackManager.Instance.Clear();
            UIModalHelper.ClearAllPauseLocks();
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null) UnityEngine.Object.DestroyImmediate(_cleanup[i]);
            }
            _cleanup.Clear();
            ServiceLocator.Reset();
        }

        [Test]
        public void WaveC_TrophySystemManager_ImplementsIModalWindow_AndPopsCleanly()
        {
            var stackGo = Track(new GameObject("WC_ModalStack"));
            var stack = stackGo.AddComponent<ModalStackManager>();
            var trophyGo = Track(new GameObject("WC_TrophySystem"));
            var trophy = trophyGo.AddComponent<TrophySystemManager>();

            Assert.IsInstanceOf<IModalWindow>(trophy);
            var modal = (IModalWindow)trophy;
            Assert.IsFalse(modal.IsOpen);
            Assert.IsTrue(modal.CanDismissWithEscape);

            LogAssert.Expect(LogType.Error, "[TrophySystemManager] ICameraService not found!");
            trophy.EnterTrophyMode();
            Assert.IsTrue(trophy.IsInTrophyMode);
            Assert.IsTrue(modal.IsOpen);
            Assert.AreEqual(1, stack.OpenModalCount);

            stack.Pop();
            Assert.IsFalse(trophy.IsInTrophyMode, "Popping TrophySystemManager from ModalStack must exit trophy mode.");
            Assert.IsFalse(modal.IsOpen);
            Assert.AreEqual(0, stack.OpenModalCount);
        }

        [Test]
        public void WaveC_BossIntroSequence_HideImmediate_ClearsDeferredCutsceneAndTransitionHandlers()
        {
            var introGo = Track(new GameObject("WC_BossIntro"));
            var intro = introGo.AddComponent<BossIntroSequence>();
            var transGo = Track(new GameObject("WC_DayTransition"));
            var dayTrans = transGo.AddComponent<DayTransitionUI>();

            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(BossIntroSequence).GetField("_subscribedDayTransition", flags).SetValue(intro, dayTrans);

            var handlerMethod = typeof(BossIntroSequence).GetMethod("HandleDeferredTransitionCompleted", flags);
            Assert.IsNotNull(handlerMethod, "BossIntroSequence must use a named handler for DayTransitionUI.OnTransitionCompleted.");
            var del = (Action)Delegate.CreateDelegate(typeof(Action), intro, handlerMethod);
            dayTrans.OnTransitionCompleted += del;

            intro.HideImmediate();

            Assert.IsNull(typeof(BossIntroSequence).GetField("_subscribedDayTransition", flags).GetValue(intro),
                "HideImmediate must clear cached DayTransitionUI subscription.");
            var evtField = typeof(DayTransitionUI).GetField("OnTransitionCompleted", flags);
            if (evtField != null)
            {
                Assert.IsNull(evtField.GetValue(dayTrans), "HideImmediate must unsubscribe named handler from DayTransitionUI.OnTransitionCompleted.");
            }
        }

        [Test]
        public void WaveC_CoreStaticTelemetryEvents_HaveSubsystemRegistrationReset()
        {
            int hookCount = 0;
            Action hookHandler = () => hookCount++;
            NarrativeTelemetryHooks.OnMerchantOpened += hookHandler;

            var hooksReset = typeof(NarrativeTelemetryHooks).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(hooksReset, "NarrativeTelemetryHooks must expose SubsystemRegistration ResetStaticState.");
            Assert.IsNotNull(hooksReset.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>());
            hooksReset.Invoke(null, null);
            NarrativeTelemetryHooks.ReportMerchantOpened();
            Assert.AreEqual(0, hookCount);

            int telCount = 0;
            Action<bool> telHandler = _ => telCount++;
            NarrativeTelemetry.OnPlayerSafeZoneChanged += telHandler;

            var telReset = typeof(NarrativeTelemetry).GetMethod("ResetStaticState", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(telReset, "NarrativeTelemetry must expose SubsystemRegistration ResetStaticState.");
            Assert.IsNotNull(telReset.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>());
            telReset.Invoke(null, null);
            NarrativeTelemetry.ReportSafeZoneChanged(true);
            Assert.AreEqual(0, telCount);
        }

        [Test]
        public void WaveC_ShaderFallbackResolver_CachesCustomShaderAndResets()
        {
            ShaderFallbackResolver.ResetStaticState();
            Shader unlit = ShaderFallbackResolver.ResolveUnlitShader();
            Shader missing = ShaderFallbackResolver.ResolveCustomShader("__NonExistent_WaveC_Shader__", unlit);
            Assert.AreEqual(unlit, missing, "Missing custom shader must return supplied fallback.");
            Assert.IsNotNull(ShaderFallbackResolver.ResolveLitShader());
        }

        [Test]
        public void WaveC_PerformanceManager_ConfiguresConsistentVsyncAndFixedStep()
        {
            PerformanceManager.InitializePerformanceSettings();
            Assert.AreEqual(1, QualitySettings.vSyncCount);
            Assert.AreEqual(60, Application.targetFrameRate);
            Assert.AreEqual(0.02f, Time.fixedDeltaTime, 0.0001f);
        }

        [Test]
        public void WaveC_VisionSource_RegistersActivePrimaryWithoutSceneSearch()
        {
            var srcGo = Track(new GameObject("WC_VisionSource"));
            var src = srcGo.AddComponent<VisionSource>();
            var onEnable = typeof(VisionSource).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            var onDisable = typeof(VisionSource).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(onEnable);
            Assert.IsNotNull(onDisable);

            typeof(VisionSource).GetField("isPrimarySource", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(src, true);
            onEnable.Invoke(src, null);
            Assert.AreEqual(src, VisionSource.ActivePrimarySource);

            onDisable.Invoke(src, null);
            Assert.IsNull(VisionSource.ActivePrimarySource);
        }
    }
}
