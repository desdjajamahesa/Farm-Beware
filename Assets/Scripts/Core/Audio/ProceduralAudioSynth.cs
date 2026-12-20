using System;
using UnityEngine;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Stateless procedural PCM AudioClip synthesis helpers shared across runtime subsystems.
    /// Eliminates duplicated sample-buffer allocation and AudioClip.Create boilerplate.
    /// </summary>
    public static class ProceduralAudioSynth
    {
        public const int StandardSampleRate = 44100;
        public const int CompactSampleRate = 22050;

        public static AudioClip BuildMonoClip(string clipName, float[] samples, int sampleRate = StandardSampleRate)
        {
            if (samples == null || samples.Length == 0 || sampleRate <= 0)
                return null;

            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, sampleRate, false);
            if (clip != null)
                clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip Synthesize(
            string clipName,
            float duration,
            int sampleRate,
            Func<float, float, float> sampleAtTimeAndProgress,
            bool useCeil = false,
            bool clamp = false,
            float clampLimit = 1f,
            bool normalizePeak = false,
            float peakTarget = 0.85f)
        {
            if (sampleAtTimeAndProgress == null || duration <= 0f || sampleRate <= 0)
                return null;

            int count = useCeil ? Mathf.CeilToInt(sampleRate * duration) : (int)(sampleRate * duration);
            if (count <= 0) return null;

            float[] samples = new float[count];
            float invRate = 1f / sampleRate;
            float invDur = 1f / duration;
            float maxAmp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i * invRate;
                float s = sampleAtTimeAndProgress(t, t * invDur);
                if (clamp) s = Mathf.Clamp(s, -clampLimit, clampLimit);
                samples[i] = s;
                float abs = Mathf.Abs(s);
                if (abs > maxAmp) maxAmp = abs;
            }

            if (normalizePeak && maxAmp > 0.001f)
            {
                float scale = peakTarget / maxAmp;
                for (int i = 0; i < count; i++)
                    samples[i] *= scale;
            }

            return BuildMonoClip(clipName, samples, sampleRate);
        }

        public static AudioClip CreateTone(
            string clipName,
            float frequency,
            float duration,
            float amplitude,
            float expDecayRate = 0f,
            int sampleRate = StandardSampleRate)
        {
            int count = (int)(sampleRate * duration);
            if (count <= 0) return null;

            float[] samples = new float[count];
            float twoPiFreq = 2f * Mathf.PI * frequency;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float env = expDecayRate > 0f ? Mathf.Exp(-t * expDecayRate) : (1f - (float)i / count);
                samples[i] = Mathf.Sin(twoPiFreq * t) * env * amplitude;
            }
            return BuildMonoClip(clipName, samples, sampleRate);
        }

        public static AudioClip CreatePitchSweepTone(
            string clipName,
            float startFreq,
            float endFreq,
            float duration,
            float expDecayRate,
            float amplitude,
            int sampleRate = StandardSampleRate)
        {
            int count = (int)(sampleRate * duration);
            if (count <= 0) return null;

            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float freq = Mathf.Lerp(startFreq, endFreq, t / duration);
                samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * expDecayRate) * amplitude;
            }
            return BuildMonoClip(clipName, samples, sampleRate);
        }

        public static AudioClip CreateHarmonicTone(
            string clipName,
            float[] freqs,
            float[] weights,
            float duration,
            float expDecayRate,
            float amplitude,
            float[] phaseOffsets = null,
            int sampleRate = StandardSampleRate)
        {
            if (freqs == null || weights == null || freqs.Length == 0 || freqs.Length != weights.Length)
                return null;

            int count = Mathf.FloorToInt(sampleRate * duration);
            if (count <= 0) return null;

            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float sum = 0f;
                for (int h = 0; h < freqs.Length; h++)
                {
                    float phase = phaseOffsets != null && h < phaseOffsets.Length ? phaseOffsets[h] : 0f;
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[h] * t + phase) * weights[h];
                }
                samples[i] = sum * Mathf.Exp(-t * expDecayRate) * amplitude;
            }
            return BuildMonoClip(clipName, samples, sampleRate);
        }

        public static AudioClip CreateBellSequence(
            string clipName,
            float[] strikeTimes,
            float[] baseFreqs,
            float[] harmonicRatios,
            float[] harmonicWeights,
            float maxNoteDuration,
            float expDecayRate,
            float strikeGain,
            float totalDuration,
            bool normalizePeak = false,
            float peakTarget = 0.85f,
            int sampleRate = StandardSampleRate)
        {
            if (strikeTimes == null || baseFreqs == null || harmonicRatios == null || harmonicWeights == null)
                return null;

            int length = Mathf.CeilToInt(sampleRate * totalDuration);
            if (length <= 0) return null;

            float[] data = new float[length];
            int strikeCount = Mathf.Min(strikeTimes.Length, baseFreqs.Length);
            int harmCount = Mathf.Min(harmonicRatios.Length, harmonicWeights.Length);

            for (int s = 0; s < strikeCount; s++)
            {
                int startSample = Mathf.FloorToInt(strikeTimes[s] * sampleRate);
                float f0 = baseFreqs[s];
                for (int i = startSample; i < length; i++)
                {
                    float dt = (float)(i - startSample) / sampleRate;
                    if (dt > maxNoteDuration) break;
                    float env = Mathf.Exp(-expDecayRate * dt);
                    float sum = 0f;
                    for (int h = 0; h < harmCount; h++)
                        sum += Mathf.Sin(2f * Mathf.PI * (f0 * harmonicRatios[h]) * dt) * harmonicWeights[h];
                    data[i] += sum * env * strikeGain;
                }
            }

            if (normalizePeak)
            {
                float maxAmp = 0f;
                for (int i = 0; i < length; i++)
                {
                    float absVal = Mathf.Abs(data[i]);
                    if (absVal > maxAmp) maxAmp = absVal;
                }
                if (maxAmp > 0.001f)
                {
                    float norm = peakTarget / maxAmp;
                    for (int i = 0; i < length; i++) data[i] *= norm;
                }
            }

            return BuildMonoClip(clipName, data, sampleRate);
        }

        public static AudioClip CreatePinkNoiseLoop(
            string clipName,
            float duration,
            int sampleRate,
            float a0, float a1, float a2,
            float b0Weight, float b1Weight, float b2Weight, float whiteWeight,
            float gain,
            float wobbleFreq = 0f,
            float wobbleBase = 1f,
            float wobbleDepth = 0f,
            int? deterministicSeed = null)
        {
            int length = Mathf.FloorToInt(sampleRate * duration);
            if (length <= 0) return null;

            float[] samples = new float[length];
            float f0 = 0f, f1 = 0f, f2 = 0f;
            System.Random rand = deterministicSeed.HasValue ? new System.Random(deterministicSeed.Value) : null;

            for (int i = 0; i < length; i++)
            {
                float white = rand != null
                    ? (float)(rand.NextDouble() * 2.0 - 1.0)
                    : (UnityEngine.Random.value * 2f - 1f);
                f0 = a0 * f0 + white * b0Weight;
                f1 = a1 * f1 + white * b1Weight;
                f2 = a2 * f2 + white * b2Weight;
                float pink = (f0 + f1 + f2 + white * whiteWeight) * gain;

                if (wobbleFreq > 0f && wobbleDepth != 0f)
                {
                    float wobble = Mathf.Sin(2f * Mathf.PI * wobbleFreq * ((float)i / sampleRate));
                    pink *= (wobbleBase + wobbleDepth * wobble);
                }
                samples[i] = pink;
            }
            return BuildMonoClip(clipName, samples, sampleRate);
        }

        public static void ApplyLoopSeamCrossfade(float[] samples, int seamLength)
        {
            if (samples == null || seamLength <= 0 || seamLength >= samples.Length) return;
            for (int i = 0; i < seamLength; i++)
            {
                float w = (float)i / seamLength;
                samples[i] = Mathf.Lerp(samples[samples.Length - seamLength + i], samples[i], w);
            }
        }

        public static float NextDeterministicNoise(ref uint state)
        {
            state = state * 1664525u + 1013904223u;
            uint bits = (state >> 9) & 0x7FFFFFu;
            return (bits / 4194303.5f) - 1.0f;
        }
    }
}
