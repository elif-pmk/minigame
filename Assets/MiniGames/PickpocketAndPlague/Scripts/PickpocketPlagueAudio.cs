using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.PickpocketAndPlague
{
    public static class PickpocketPlagueAudio
    {
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip GetClip(string key)
        {
            if (Cache.TryGetValue(key, out AudioClip cached) && cached != null) return cached;

            AudioClip clip = null;
            switch (key)
            {
                case "catch_thief":
                    clip = CreateImpactClip("SFX_CatchThief", 0.20f, 150f);
                    break;
                case "crowd_gasp":
                    clip = CreateNoiseSwellClip("SFX_CrowdGasp", 0.42f, 0.24f);
                    break;
                case "verdict_gavel":
                    clip = CreateImpactClip("SFX_VerdictGavel", 0.26f, 105f);
                    break;
                case "plague_bell":
                    clip = CreateBellClip("SFX_PlagueBell", 1.15f, 220f);
                    break;
                case "dispatch_crate":
                    clip = CreateChimeClip("SFX_DispatchCrate", 0.30f, 440f, 587.33f);
                    break;
                case "crowd_bump":
                    clip = CreateImpactClip("SFX_CrowdBump", 0.10f, 90f);
                    break;
                case "victory":
                    clip = CreateChimeClip("SFX_PlagueVictory", 0.70f, 392f, 523.25f);
                    break;
            }

            if (clip != null) Cache[key] = clip;
            return clip;
        }

        private static AudioClip CreateImpactClip(string name, float duration, float startFreq)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(29);
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Exp(-t * 14f);
                float freq = Mathf.Lerp(startFreq, 46f, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 28f) * 0.45f;
                data[i] = (Mathf.Sin(phase) * 0.8f + noise) * env * 0.85f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseSwellClip(string name, float duration, float cutoff)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(63);
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(t * Mathf.PI) * 0.65f;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += cutoff * (raw - lp);
                data[i] = lp * env;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBellClip(string name, float duration, float baseFreq)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];

            for (int i = 0; i < n; i++)
            {
                float time = (float)i / sr;
                float t = (float)i / n;
                float env = Mathf.Exp(-t * 3.2f);
                float wave = Mathf.Sin(2f * Mathf.PI * baseFreq * time) * 0.50f
                           + Mathf.Sin(2f * Mathf.PI * (baseFreq * 1.498f) * time) * 0.30f
                           + Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.02f) * time) * 0.20f;
                data[i] = wave * env * 0.62f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateChimeClip(string name, float duration, float f1, float f2)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];

            for (int i = 0; i < n; i++)
            {
                float time = (float)i / sr;
                float t = (float)i / n;
                float f = t < 0.45f ? f1 : f2;
                float localT = t < 0.45f ? t / 0.45f : (t - 0.45f) / 0.55f;
                float env = Mathf.Exp(-localT * 4.5f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * f * time) * 0.65f + Mathf.Sin(2f * Mathf.PI * f * 2f * time) * 0.25f) * env * 0.50f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
