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
    }
}
