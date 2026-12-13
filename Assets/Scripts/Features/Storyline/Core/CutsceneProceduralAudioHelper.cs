using UnityEngine;

namespace FeaturesStoryline.Core
{
    /// <summary>
    /// Stateless procedural audio synthesizer for cinematic cutscene fallback & SFX cues.
    /// Extracted from cutscene MonoBehaviour adapters for SRP compliance.
    /// </summary>
    public static class CutsceneProceduralAudioHelper
    {
        public static AudioClip CreateDawnDroneClip()
        {
            const int sampleRate = 44100;
            const float duration = 14.5f;
            int totalSamples = (int)(sampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float envelope = Mathf.Sin((t / duration) * Mathf.PI);

                float drone = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.4f +
                              Mathf.Sin(2f * Mathf.PI * 164.81f * t) * 0.25f +
                              Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.2f +
                              Mathf.Sin(2f * Mathf.PI * 277.18f * t) * 0.15f;

                float wind = Mathf.Sin(2f * Mathf.PI * 0.4f * t) * 0.1f;
                samples[i] = (drone + wind) * envelope * 0.25f;
            }

            AudioClip clip = AudioClip.Create("ProceduralDawnDrone", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreateGroundRumbleClip()
        {
            const int sampleRate = 22050;
            const float duration = 1.5f;
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleRate;
                float freq = 45f + Mathf.Sin(t * 8f) * 15f;
                float envelope = Mathf.Sin(t / duration * Mathf.PI);
                float noise = (Random.value * 2f - 1f) * 0.25f;
                samples[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) + noise) * envelope * 0.5f;
            }

            AudioClip clip = AudioClip.Create("SFX_GroundRumble", sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreateMutantRoarClip()
        {
            const int sampleRate = 22050;
            const float duration = 1.2f;
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleRate;
                float freq = Mathf.Lerp(160f, 65f, t / duration);
                float envelope = Mathf.Pow(1f - (t / duration), 1.5f);
                float harmonic = Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.35f;
                float noise = (Random.value * 2f - 1f) * 0.3f;
                samples[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) + harmonic + noise) * envelope * 0.65f;
            }

            AudioClip clip = AudioClip.Create("SFX_MutantRoar", sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreateShockStingerClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.9f;
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleRate;
                float freq = Mathf.Lerp(340f, 80f, t / duration);
                float envelope = Mathf.Exp(-t * 5.0f);
                float noise = (Random.value * 2f - 1f) * 0.25f * envelope;
                samples[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) + noise) * envelope * 0.75f;
            }

            AudioClip clip = AudioClip.Create("SFX_ShockStinger", sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreatePickupEngineLoopClip()
        {
            const int sampleRate = 22050;
            const float duration = 3.0f;
            int totalSamples = (int)(sampleRate * duration);
            float[] samples = new float[totalSamples];

            float f1 = Mathf.Round(48f * duration) / duration;
            float f2 = f1 * 2f;
            float f3 = f1 * 3f;
            float modFreq = Mathf.Round(12f * duration) / duration;
            uint rng = 0x51A9F3u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float chug = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * modFreq * t);
                float body = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.45f +
                             Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.30f +
                             Mathf.Sin(2f * Mathf.PI * f3 * t) * 0.14f;
                float grit = NextDeterministicNoise(ref rng) * 0.06f;
                samples[i] = Mathf.Clamp((body * chug + grit) * 0.48f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("ProceduralPickupEngineLoop", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreateGravelTireLoopClip()
        {
            const int sampleRate = 22050;
            const float duration = 2.5f;
            int totalSamples = (int)(sampleRate * duration);
            float[] samples = new float[totalSamples];

            uint rng = 0x8F2341u;
            float lp1 = 0f;
            float lp2 = 0f;
            float crunchFreq = Mathf.Round(18f * duration) / duration;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float white = NextDeterministicNoise(ref rng);
                lp1 = lp1 * 0.88f + white * 0.12f;
                lp2 = lp2 * 0.72f + lp1 * 0.28f;
                float rollMod = 0.82f + 0.18f * Mathf.Sin(2f * Mathf.PI * crunchFreq * t);
                float sample = (lp2 * 0.85f + lp1 * 0.25f) * rollMod * 0.55f;
                samples[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            // Smooth loop boundary crossfade over 128 samples
            const int seam = 128;
            for (int i = 0; i < seam; i++)
            {
                float w = (float)i / seam;
                samples[i] = Mathf.Lerp(samples[totalSamples - seam + i], samples[i], w);
            }

            AudioClip clip = AudioClip.Create("ProceduralGravelTireLoop", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreateTypewriterTickClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.042f;
            int totalSamples = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];
            uint rng = 0x19C77Bu;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float attack = Mathf.Clamp01(t / 0.002f);
                float decay = Mathf.Exp(-t * 145f);
                float body = Mathf.Sin(2f * Mathf.PI * 820f * t) * 0.55f +
                             Mathf.Sin(2f * Mathf.PI * 1950f * t) * 0.35f;
                float click = NextDeterministicNoise(ref rng) * 0.35f * Mathf.Exp(-t * 280f);
                samples[i] = Mathf.Clamp((body + click) * attack * decay * 0.52f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("ProceduralTypewriterTick", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreatePaperRustleClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.095f;
            int totalSamples = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];
            uint rng = 0x7A41D9u;
            float prev = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Sin((t / duration) * Mathf.PI);
                float white = NextDeterministicNoise(ref rng);
                float highPass = white - prev * 0.65f;
                prev = white;
                samples[i] = Mathf.Clamp(highPass * env * 0.34f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("ProceduralPaperRustle", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreateBrassKeyClinkClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.22f;
            int totalSamples = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 19f);
                float ring = Mathf.Sin(2f * Mathf.PI * 2480f * t) * 0.45f +
                             Mathf.Sin(2f * Mathf.PI * 3790f * t) * 0.32f +
                             Mathf.Sin(2f * Mathf.PI * 5120f * t) * 0.20f;
                samples[i] = Mathf.Clamp(ring * env * 0.65f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("ProceduralBrassKeyClink", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreateTwineStretchClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.18f;
            int totalSamples = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];
            uint rng = 0x3D91E2u;
            float lp = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Sin((t / duration) * Mathf.PI);
                float white = NextDeterministicNoise(ref rng);
                lp = lp * 0.78f + white * 0.22f;
                float rub = Mathf.Sin(2f * Mathf.PI * (310f + 90f * Mathf.Sin(t * 28f)) * t) * 0.35f +
                            Mathf.Sin(2f * Mathf.PI * 640f * t) * 0.18f;
                samples[i] = Mathf.Clamp((rub + lp * 0.45f) * env * 0.50f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("ProceduralTwineStretch", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreateConfirmClickClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.07f;
            int totalSamples = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 55f);
                float tone = Mathf.Sin(2f * Mathf.PI * 760f * t) * 0.55f +
                             Mathf.Sin(2f * Mathf.PI * 1140f * t) * 0.45f;
                samples[i] = Mathf.Clamp(tone * env * 0.62f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("ProceduralConfirmClick", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreateBackClickClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.06f;
            int totalSamples = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 68f);
                float freq = Mathf.Lerp(520f, 340f, t / duration);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t);
                samples[i] = Mathf.Clamp(tone * env * 0.48f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("ProceduralBackClick", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreateIgnitionOffClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.42f;
            int totalSamples = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];
            uint rng = 0xA64B03u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float keyClick = t < 0.035f
                    ? (Mathf.Sin(2f * Mathf.PI * 1680f * t) * 0.45f + NextDeterministicNoise(ref rng) * 0.25f) * Mathf.Exp(-t * 110f)
                    : 0f;
                float spindownFreq = Mathf.Lerp(54f, 18f, t / duration);
                float spindownEnv = Mathf.Exp(-t * 6.5f);
                float cough = Mathf.Sin(2f * Mathf.PI * spindownFreq * t) * 0.55f * spindownEnv;
                samples[i] = Mathf.Clamp(keyClick + cough, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("ProceduralIgnitionOff", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float NextDeterministicNoise(ref uint state)
        {
            state = state * 1664525u + 1013904223u;
            uint bits = (state >> 9) & 0x7FFFFFu;
            return (bits / 4194303.5f) - 1.0f;
        }
    }
}
