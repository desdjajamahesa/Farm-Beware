using FarmBeware.Core.Runtime;
using UnityEngine;

namespace FeaturesStoryline.Core
{
    /// <summary>
    /// Stateless procedural audio synthesizer for cinematic cutscene fallback & SFX cues.
    /// Delegates buffer allocation and clip construction to ProceduralAudioSynth.
    /// </summary>
    public static class CutsceneProceduralAudioHelper
    {
        public static AudioClip CreateDawnDroneClip()
        {
            const float duration = 14.5f;
            return ProceduralAudioSynth.Synthesize("ProceduralDawnDrone", duration, ProceduralAudioSynth.StandardSampleRate, (t, p) =>
            {
                float envelope = Mathf.Sin(p * Mathf.PI);
                float drone = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.4f +
                              Mathf.Sin(2f * Mathf.PI * 164.81f * t) * 0.25f +
                              Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.2f +
                              Mathf.Sin(2f * Mathf.PI * 277.18f * t) * 0.15f;
                float wind = Mathf.Sin(2f * Mathf.PI * 0.4f * t) * 0.1f;
                return (drone + wind) * envelope * 0.25f;
            });
        }

        public static AudioClip CreateGroundRumbleClip() =>
            ProceduralAudioSynth.Synthesize("SFX_GroundRumble", 1.5f, ProceduralAudioSynth.CompactSampleRate, (t, p) =>
            {
                float freq = 45f + Mathf.Sin(t * 8f) * 15f;
                float envelope = Mathf.Sin(p * Mathf.PI);
                float noise = (Random.value * 2f - 1f) * 0.25f;
                return (Mathf.Sin(2f * Mathf.PI * freq * t) + noise) * envelope * 0.5f;
            }, useCeil: true);

        public static AudioClip CreateMutantRoarClip() =>
            ProceduralAudioSynth.Synthesize("SFX_MutantRoar", 1.2f, ProceduralAudioSynth.CompactSampleRate, (t, p) =>
            {
                float freq = Mathf.Lerp(160f, 65f, p);
                float envelope = Mathf.Pow(1f - p, 1.5f);
                float harmonic = Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.35f;
                float noise = (Random.value * 2f - 1f) * 0.3f;
                return (Mathf.Sin(2f * Mathf.PI * freq * t) + harmonic + noise) * envelope * 0.65f;
            }, useCeil: true);

        public static AudioClip CreateShockStingerClip() =>
            ProceduralAudioSynth.Synthesize("SFX_ShockStinger", 0.9f, ProceduralAudioSynth.CompactSampleRate, (t, p) =>
            {
                float freq = Mathf.Lerp(340f, 80f, p);
                float envelope = Mathf.Exp(-t * 5.0f);
                float noise = (Random.value * 2f - 1f) * 0.25f * envelope;
                return (Mathf.Sin(2f * Mathf.PI * freq * t) + noise) * envelope * 0.75f;
            }, useCeil: true);

        public static AudioClip CreatePickupEngineLoopClip()
        {
            const float duration = 3.0f;
            float f1 = Mathf.Round(48f * duration) / duration;
            float modFreq = Mathf.Round(12f * duration) / duration;
            uint rng = 0x51A9F3u;
            return ProceduralAudioSynth.Synthesize("ProceduralPickupEngineLoop", duration, ProceduralAudioSynth.CompactSampleRate, (t, _) =>
            {
                float chug = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * modFreq * t);
                float body = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.45f +
                             Mathf.Sin(2f * Mathf.PI * f1 * 2f * t) * 0.30f +
                             Mathf.Sin(2f * Mathf.PI * f1 * 3f * t) * 0.14f;
                return (body * chug + ProceduralAudioSynth.NextDeterministicNoise(ref rng) * 0.06f) * 0.48f;
            }, clamp: true, clampLimit: 0.95f);
        }

        public static AudioClip CreateGravelTireLoopClip()
        {
            const int sampleRate = ProceduralAudioSynth.CompactSampleRate;
            const float duration = 2.5f;
            int totalSamples = (int)(sampleRate * duration);
            float[] samples = new float[totalSamples];
            uint rng = 0x8F2341u;
            float lp1 = 0f, lp2 = 0f;
            float crunchFreq = Mathf.Round(18f * duration) / duration;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                lp1 = lp1 * 0.88f + ProceduralAudioSynth.NextDeterministicNoise(ref rng) * 0.12f;
                lp2 = lp2 * 0.72f + lp1 * 0.28f;
                float rollMod = 0.82f + 0.18f * Mathf.Sin(2f * Mathf.PI * crunchFreq * t);
                samples[i] = Mathf.Clamp((lp2 * 0.85f + lp1 * 0.25f) * rollMod * 0.55f, -0.95f, 0.95f);
            }

            ProceduralAudioSynth.ApplyLoopSeamCrossfade(samples, 128);
            return ProceduralAudioSynth.BuildMonoClip("ProceduralGravelTireLoop", samples, sampleRate);
        }

        public static AudioClip CreateTypewriterTickClip()
        {
            uint rng = 0x19C77Bu;
            return ProceduralAudioSynth.Synthesize("ProceduralTypewriterTick", 0.042f, ProceduralAudioSynth.CompactSampleRate, (t, _) =>
            {
                float attack = Mathf.Clamp01(t / 0.002f);
                float decay = Mathf.Exp(-t * 145f);
                float body = Mathf.Sin(2f * Mathf.PI * 820f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 1950f * t) * 0.35f;
                float click = ProceduralAudioSynth.NextDeterministicNoise(ref rng) * 0.35f * Mathf.Exp(-t * 280f);
                return (body + click) * attack * decay * 0.52f;
            }, useCeil: true, clamp: true, clampLimit: 0.95f);
        }

        public static AudioClip CreatePaperRustleClip()
        {
            uint rng = 0x7A41D9u;
            float prev = 0f;
            return ProceduralAudioSynth.Synthesize("ProceduralPaperRustle", 0.095f, ProceduralAudioSynth.CompactSampleRate, (_, p) =>
            {
                float white = ProceduralAudioSynth.NextDeterministicNoise(ref rng);
                float highPass = white - prev * 0.65f;
                prev = white;
                return highPass * Mathf.Sin(p * Mathf.PI) * 0.34f;
            }, useCeil: true, clamp: true, clampLimit: 0.95f);
        }

        public static AudioClip CreateBrassKeyClinkClip() =>
            ProceduralAudioSynth.Synthesize("ProceduralBrassKeyClink", 0.22f, ProceduralAudioSynth.CompactSampleRate, (t, _) =>
            {
                float ring = Mathf.Sin(2f * Mathf.PI * 2480f * t) * 0.45f +
                             Mathf.Sin(2f * Mathf.PI * 3790f * t) * 0.32f +
                             Mathf.Sin(2f * Mathf.PI * 5120f * t) * 0.20f;
                return ring * Mathf.Exp(-t * 19f) * 0.65f;
            }, useCeil: true, clamp: true, clampLimit: 0.95f);

        public static AudioClip CreateTwineStretchClip()
        {
            uint rng = 0x3D91E2u;
            float lp = 0f;
            return ProceduralAudioSynth.Synthesize("ProceduralTwineStretch", 0.18f, ProceduralAudioSynth.CompactSampleRate, (t, p) =>
            {
                lp = lp * 0.78f + ProceduralAudioSynth.NextDeterministicNoise(ref rng) * 0.22f;
                float rub = Mathf.Sin(2f * Mathf.PI * (310f + 90f * Mathf.Sin(t * 28f)) * t) * 0.35f +
                            Mathf.Sin(2f * Mathf.PI * 640f * t) * 0.18f;
                return (rub + lp * 0.45f) * Mathf.Sin(p * Mathf.PI) * 0.50f;
            }, useCeil: true, clamp: true, clampLimit: 0.95f);
        }

        public static AudioClip CreateConfirmClickClip() =>
            ProceduralAudioSynth.Synthesize("ProceduralConfirmClick", 0.07f, ProceduralAudioSynth.CompactSampleRate, (t, _) =>
                (Mathf.Sin(2f * Mathf.PI * 760f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 1140f * t) * 0.45f) * Mathf.Exp(-t * 55f) * 0.62f,
                useCeil: true, clamp: true, clampLimit: 0.95f);

        public static AudioClip CreateBackClickClip() =>
            ProceduralAudioSynth.Synthesize("ProceduralBackClick", 0.06f, ProceduralAudioSynth.CompactSampleRate, (t, p) =>
                Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(520f, 340f, p) * t) * Mathf.Exp(-t * 68f) * 0.48f,
                useCeil: true, clamp: true, clampLimit: 0.95f);

        public static AudioClip CreateIgnitionOffClip()
        {
            uint rng = 0xA64B03u;
            return ProceduralAudioSynth.Synthesize("ProceduralIgnitionOff", 0.42f, ProceduralAudioSynth.CompactSampleRate, (t, p) =>
            {
                float keyClick = t < 0.035f
                    ? (Mathf.Sin(2f * Mathf.PI * 1680f * t) * 0.45f + ProceduralAudioSynth.NextDeterministicNoise(ref rng) * 0.25f) * Mathf.Exp(-t * 110f)
                    : 0f;
                float cough = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(54f, 18f, p) * t) * 0.55f * Mathf.Exp(-t * 6.5f);
                return keyClick + cough;
            }, useCeil: true, clamp: true, clampLimit: 0.95f);
        }
    }
}
