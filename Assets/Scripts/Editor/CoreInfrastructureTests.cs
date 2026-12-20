using System;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesFarming;
using FeaturesKitchen;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    /// <summary>
    /// EditMode behavioral tests covering shared Core infrastructure and base classes
    /// introduced in Waves A-G.
    /// </summary>
    [TestFixture]
    public class CoreInfrastructureTests
    {
        private sealed class TestSingleton : SingletonBehaviour<TestSingleton>
        {
            public static TestSingleton Instance => FindOrCreateSingleton(autoCreate: true, persistAcrossScenes: false, respectQuitGuard: true);
            public static void ResetForTests() => ResetSingletonState();
            public static bool IsQuittingForTests { get => IsQuitting; set => IsQuitting = value; }
            public bool ClaimForTests(bool destroyGoOnDup = true) => ClaimSingleton(persistAcrossScenes: false, destroyGameObjectOnDuplicate: destroyGoOnDup);
        }

        private sealed class TestSlotOwner : MonoBehaviour { }

        private readonly List<UnityEngine.Object> _tracked = new List<UnityEngine.Object>();

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null) _tracked.Add(obj);
            return obj;
        }

        [SetUp]
        public void SetUp()
        {
            TestSingleton.ResetForTests();
            SingletonSlot<TestSlotOwner>.Reset();
            ServiceLocator.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _tracked.Count - 1; i >= 0; i--)
            {
                if (_tracked[i] != null) UnityEngine.Object.DestroyImmediate(_tracked[i]);
            }
            _tracked.Clear();
            TestSingleton.ResetForTests();
            SingletonSlot<TestSlotOwner>.Reset();
            ServiceLocator.Reset();
        }

        [Test]
        public void ProceduralAudioSynth_GeneratorsProduceValidClampedNonSilentClips()
        {
            AudioClip[] clips =
            {
                Track(ProceduralAudioSynth.CreateTone("T_Tone", 440f, 0.1f, 0.5f, expDecayRate: 8f)),
                Track(ProceduralAudioSynth.CreatePitchSweepTone("T_Sweep", 1200f, 400f, 0.12f, 20f, 0.5f)),
                Track(ProceduralAudioSynth.CreateHarmonicTone("T_Harm", new[] { 220f, 440f }, new[] { 0.6f, 0.4f }, 0.15f, 10f, 0.5f)),
                Track(ProceduralAudioSynth.CreateBellSequence("T_Bell", new[] { 0f, 0.1f }, new[] { 523.25f, 659.25f }, new[] { 1f, 2f }, new[] { 0.7f, 0.3f }, 0.25f, 6f, 0.5f, 0.4f, normalizePeak: true, peakTarget: 0.85f)),
                Track(ProceduralAudioSynth.CreatePinkNoiseLoop("T_Pink", 0.2f, ProceduralAudioSynth.CompactSampleRate, 0.99f, 0.96f, 0.57f, 0.1f, 0.3f, 0.9f, 0.2f, 0.1f, wobbleFreq: 4f, wobbleBase: 0.8f, wobbleDepth: 0.2f, deterministicSeed: 7))
            };

            foreach (AudioClip clip in clips)
            {
                Assert.IsNotNull(clip);
                Assert.Greater(clip.samples, 0);
                float[] data = new float[clip.samples];
                Assert.IsTrue(clip.GetData(data, 0));
                float maxAbs = 0f;
                for (int i = 0; i < data.Length; i++)
                {
                    Assert.IsFalse(float.IsNaN(data[i]) || float.IsInfinity(data[i]), $"{clip.name} has invalid PCM at {i}.");
                    Assert.LessOrEqual(Mathf.Abs(data[i]), 1.0001f, $"{clip.name} exceeded [-1,1] at {i}.");
                    if (Mathf.Abs(data[i]) > maxAbs) maxAbs = Mathf.Abs(data[i]);
                }
                Assert.Greater(maxAbs, 0.01f, $"{clip.name} must not be silent.");
            }

            Assert.IsNull(ProceduralAudioSynth.BuildMonoClip("Empty", Array.Empty<float>()));
            Assert.IsNull(ProceduralAudioSynth.CreateTone("Zero", 440f, 0f, 0.5f));
        }

        [Test]
        public void ProceduralAudioSynth_NoiseDeterminism_And_LoopSeamCrossfade()
        {
            uint s1 = 0x12345u;
            uint s2 = 0x12345u;
            for (int i = 0; i < 64; i++)
            {
                float a = ProceduralAudioSynth.NextDeterministicNoise(ref s1);
                float b = ProceduralAudioSynth.NextDeterministicNoise(ref s2);
                Assert.AreEqual(a, b, 0f);
                Assert.That(a, Is.InRange(-1f, 1f));
            }

            float[] samples = { 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f };
            ProceduralAudioSynth.ApplyLoopSeamCrossfade(samples, 4);
            Assert.AreEqual(1f, samples[0], 0.001f, "Seam start must blend fully from tail.");
            Assert.Greater(samples[1], samples[2], "Seam must monotonically ramp from tail to head.");
        }

        [Test]
        public void SingletonBehaviour_And_SingletonSlot_ClaimDuplicateQuitAndReset()
        {
            GameObject g1 = Track(new GameObject("S1"));
            TestSingleton s1 = g1.AddComponent<TestSingleton>();
            Assert.IsTrue(s1.ClaimForTests());
            Assert.AreSame(s1, TestSingleton.Instance);

            GameObject g2 = Track(new GameObject("S2"));
            TestSingleton s2 = g2.AddComponent<TestSingleton>();
            Assert.IsFalse(s2.ClaimForTests());
            Assert.AreSame(s1, TestSingleton.Instance);

            TestSingleton.IsQuittingForTests = true;
            Assert.IsTrue(TestSingleton.IsQuittingForTests);
            Assert.IsTrue(TestSingleton.HasInstance, "EditMode (!Application.isPlaying) must stay accessible despite IsQuitting.");

            // Invoke SingletonRegistry reset (simulating Domain Reload Off SubsystemRegistration)
            MethodInfo regReset = typeof(SingletonRegistry).GetMethod("ResetAllRegisteredSingletons", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(regReset);
            GameObject o1 = Track(new GameObject("Slot1"));
            TestSlotOwner owner = o1.AddComponent<TestSlotOwner>();
            Assert.IsTrue(SingletonSlot<TestSlotOwner>.Claim(owner));
            Assert.IsTrue(SingletonSlot<TestSlotOwner>.HasInstanceInActiveScene());

            regReset.Invoke(null, null);
            Assert.IsFalse(TestSingleton.HasInstance);
            Assert.IsFalse(TestSingleton.IsQuittingForTests);
            Assert.IsNull(SingletonSlot<TestSlotOwner>.RawInstance);
        }

        [Test]
        public void RuntimeUnityHelpers_SafeDestroy_ClearChildren_EnsureAndResolve()
        {
            Assert.DoesNotThrow(() => RuntimeUnityHelpers.SafeDestroy(null));

            GameObject root = Track(new GameObject("Root"));
            new GameObject("ChildA").transform.SetParent(root.transform);
            new GameObject("ChildB").transform.SetParent(root.transform);
            Assert.AreEqual(2, root.transform.childCount);
            RuntimeUnityHelpers.ClearChildren(root.transform);
            Assert.AreEqual(0, root.transform.childCount);

            AudioSource src1 = RuntimeUnityHelpers.EnsureAudioSource(root, playOnAwake: false, spatialBlend: 0.25f, volume: 0.6f);
            AudioSource src2 = RuntimeUnityHelpers.EnsureAudioSource(root, playOnAwake: false, spatialBlend: 0.25f, volume: 0.6f);
            Assert.AreSame(src1, src2);
            Assert.AreEqual(0.25f, src1.spatialBlend, 0.001f);
            Assert.AreEqual(0.6f, src1.volume, 0.001f);

            GameObject child = new GameObject("ColliderChild");
            child.transform.SetParent(root.transform);
            BoxCollider col = child.AddComponent<BoxCollider>();
            Assert.AreSame(src1, RuntimeUnityHelpers.FindOnColliderOrParent<AudioSource>(col));

            Assert.AreEqual(7, RuntimeUnityHelpers.ResolveCurrentDay(fallback: 7));
            Assert.IsTrue(RuntimeUnityHelpers.ResolveIsNight(fallback: true));

            ServiceLocator.Register<ITimeService>(new MockTimeService { CurrentDay = 4, CurrentPhase = DayPhase.Night });
            Assert.AreEqual(4, RuntimeUnityHelpers.ResolveCurrentDay(fallback: 1));
            Assert.IsTrue(RuntimeUnityHelpers.ResolveIsNight(fallback: false));
        }

        [Test]
        public void WaterContainerBase_PlantWatererAndBottle_ClampConsumeRefillAndEvents()
        {
            GameObject watererGo = Track(new GameObject("TestWaterer"));
            PlantWaterer waterer = watererGo.AddComponent<PlantWaterer>();
            int watererEvents = 0;
            waterer.OnWaterChanged += (_, __) => watererEvents++;

            waterer.SetWatererLevel(1);
            waterer.RefillWater();
            Assert.AreEqual(waterer.MaxWater, waterer.CurrentWater, 0.001f);
            Assert.IsTrue(waterer.HasWater(25f));
            Assert.IsTrue(waterer.ConsumeWater(25f));
            Assert.IsFalse(waterer.ConsumeWater(waterer.MaxWater + 10f));
            waterer.SetWater(9999f);
            Assert.AreEqual(waterer.MaxWater, waterer.CurrentWater, 0.001f);
            waterer.SetWater(-50f);
            Assert.AreEqual(0f, waterer.CurrentWater, 0.001f);
            Assert.GreaterOrEqual(watererEvents, 4);

            GameObject bottleGo = Track(new GameObject("TestBottle"));
            PlayerWaterBottle bottle = bottleGo.AddComponent<PlayerWaterBottle>();
            bottle.SetBottleLevel(99); // clamps to MaxWaterBottleLevel
            Assert.AreEqual(HomesteadLogisticsEvaluator.MaxWaterBottleLevel, bottle.BottleLevel);
            bottle.RefillWater();
            Assert.AreEqual(bottle.MaxWater, bottle.CurrentWater, 0.001f);
        }

        [Test]
        public void TimeEventSubscriptionHelper_BindIsIdempotentAndUnbindDetaches()
        {
            MockTimeService time = new MockTimeService { CurrentDay = 1, CurrentPhase = DayPhase.Day };
            ServiceLocator.Register<ITimeService>(time);

            int dayCalls = 0;
            Action<int> onDay = _ => dayCalls++;
            ITimeService sub = null;

            Assert.AreSame(time, TimeEventSubscriptionHelper.BindDayChanged(ref sub, onDay));
            Assert.AreSame(time, TimeEventSubscriptionHelper.BindDayChanged(ref sub, onDay)); // idempotent rebind
            Assert.AreSame(time, sub);

            TimeEventSubscriptionHelper.UnbindDayChanged(ref sub, onDay);
            Assert.IsNull(sub);
            Assert.AreEqual(0, dayCalls);

            int phaseCalls = 0;
            Action<int, DayPhase> onPhase = (_, __) => phaseCalls++;
            Assert.AreSame(time, TimeEventSubscriptionHelper.BindDayAndPhase(ref sub, onDay, onPhase));
            TimeEventSubscriptionHelper.UnbindDayAndPhase(ref sub, onDay, onPhase);
            Assert.IsNull(sub);
            Assert.AreEqual(0, phaseCalls);
        }
    }
}
