using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.DivanCouncil
{
    public static class DivanCouncilAudio
    {
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip GetClip(string key)
        {
            if (Cache.TryGetValue(key, out AudioClip cached) && cached != null)
            {
                return cached;
            }

            AudioClip clip = null;
            switch (key)
            {
                case "seal_stamp":
                    clip = CreateStampClip("SFX_SealStamp", 0.22f);
                    break;
                case "parchment":
                    clip = CreateRustleClip("SFX_Parchment", 0.18f);
                    break;
                case "eavesdrop":
                    clip = CreateChimeClip("SFX_Eavesdrop", 0.24f, 440f, 554.37f);
                    break;
                case "shout_alert":
                    clip = CreateAlertClip("SFX_ShoutAlert", 0.45f);
                    break;
                case "shove_parry":
                    clip = CreateStampClip("SFX_ShoveParry", 0.16f);
                    break;
                case "coin_steal":
                    clip = CreateCoinsClip("SFX_CoinSteal", 0.28f);
                    break;
                case "victory":
                    clip = CreateChimeClip("SFX_DivanVictory", 0.65f, 392f, 587.33f);
                    break;
            }

            if (clip != null) Cache[key] = clip;
            return clip;
        }

        private static AudioClip CreateStampClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(19);
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Exp(-t * 15f);
                float freq = Mathf.Lerp(145f, 48f, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 30f) * 0.45f;
                data[i] = (Mathf.Sin(phase) * 0.8f + noise) * env * 0.85f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateRustleClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(55);
            float lp = 0f;
            float prev = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(t * Mathf.PI);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.35f * (raw - lp);
                float hp = lp - prev;
                prev = lp;
                data[i] = Mathf.Clamp(hp * env * 1.4f, -1f, 1f);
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
                float env = Mathf.Exp(-localT * 5f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * f * time) * 0.65f + Mathf.Sin(2f * Mathf.PI * f * 2f * time) * 0.25f) * env * 0.5f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateAlertClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];

            for (int i = 0; i < n; i++)
            {
                float time = (float)i / sr;
                float t = (float)i / n;
                float freq = t < 0.5f ? 310f : 420f;
                float env = Mathf.Sin(t * Mathf.PI) * 0.65f;
                data[i] = (Mathf.Sin(2f * Mathf.PI * freq * time) * 0.6f + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * time) * 0.3f) * env;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateCoinsClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];

            for (int i = 0; i < n; i++)
            {
                float time = (float)i / sr;
                float t = (float)i / n;
                float env = Mathf.Exp(-t * 9f);
                float w = Mathf.Sin(2f * Mathf.PI * 2450f * time) * 0.45f
                        + Mathf.Sin(2f * Mathf.PI * 3310f * time) * 0.35f
                        + Mathf.Sin(2f * Mathf.PI * 4120f * time) * 0.20f;
                data[i] = w * env * 0.42f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
