using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.FatherShadowParkour
{
    public static class FatherShadowParkourAudio
    {
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();
        private const int SampleRate = 22050;

        public static AudioClip GetClip(string key)
        {
            if (Cache.TryGetValue(key, out AudioClip clip) && clip != null) return clip;
            clip = BuildClip(key);
            if (clip != null) Cache[key] = clip;
            return clip;
        }

        private static AudioClip BuildClip(string key)
        {
            switch (key)
            {
                case "crumble_warn": return CreateNoiseRumble(0.45f, 110f, 0.35f);
                case "crumble_fall": return CreateNoiseRumble(0.65f, 68f, 0.55f);
                case "climb_step":   return CreateToneSweep(0.14f, 190f, 260f, 0.28f);
                case "debris_fall":  return CreateNoiseRumble(0.40f, 82f, 0.50f);
                case "checkpoint":   return CreateChord(0.75f, new[] { 392f, 493.88f, 587.33f }, 0.28f);
                case "wall_dissolve":return CreateToneSweep(2.2f, 130f, 62f, 0.40f);
                case "father_fade":  return CreateChord(1.8f, new[] { 261.63f, 329.63f, 392f }, 0.22f);
                case "morning_chime":return CreateChord(1.5f, new[] { 329.63f, 440f, 554.37f, 659.25f }, 0.24f);
                case "heavy_breath": return CreateNoiseRumble(0.55f, 220f, 0.16f);
                case "stumble":      return CreateToneSweep(0.28f, 145f, 65f, 0.45f);
                default:             return CreateToneSweep(0.2f, 320f, 320f, 0.2f);
            }
        }

        private static AudioClip CreateToneSweep(float duration, float startHz, float endHz, float gain)
        {
            int len = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float hz = Mathf.Lerp(startHz, endHz, t);
                phase += (2f * Mathf.PI * hz) / SampleRate;
                float env = Mathf.Sin(t * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * gain;
            }
            AudioClip clip = AudioClip.Create("fsp_sweep_" + startHz, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseRumble(float duration, float baseHz, float gain)
        {
            int len = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[len];
            System.Random rng = new System.Random(Mathf.RoundToInt(baseHz * 17f));
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float env = (1f - t) * Mathf.Min(1f, t * 12f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.84f + n * 0.16f;
                float hum = Mathf.Sin(2f * Mathf.PI * baseHz * i / SampleRate) * 0.45f;
                data[i] = (lp * 1.4f + hum) * env * gain;
            }
            AudioClip clip = AudioClip.Create("fsp_rumble_" + baseHz, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateChord(float duration, float[] freqs, float gain)
        {
            int len = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float env = Mathf.Pow(1f - t, 1.5f) * Mathf.Min(1f, t * 18f);
                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[f] * i / SampleRate);
                }
                data[i] = (sum / freqs.Length) * env * gain;
            }
            AudioClip clip = AudioClip.Create("fsp_chord", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
