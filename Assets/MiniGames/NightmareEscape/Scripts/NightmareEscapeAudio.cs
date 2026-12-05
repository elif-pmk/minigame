using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.NightmareEscape
{
    public static class NightmareEscapeAudio
    {
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip GetClip(string key)
        {
            if (Cache.TryGetValue(key, out AudioClip cached) && cached != null) return cached;

            AudioClip clip = null;
            switch (key)
            {
                case "monster_roar":
                    clip = CreateRoarClip("SFX_MonsterRoar", 0.80f, 92f, 42f);
                    break;
                case "heavy_step":
                    clip = CreateThudClip("SFX_HeavyStep", 0.16f, 62f);
                    break;
                case "door_open":
                    clip = CreateDoorCreakClip("SFX_DoorOpen", 0.36f);
                    break;
                case "stumble":
                    clip = CreateThudClip("SFX_Stumble", 0.22f, 80f);
                    break;
                case "sword_pickup":
                    clip = CreateChimeClip("SFX_SwordPickup", 0.45f, 523.25f, 783.99f);
                    break;
                case "sword_clash":
                    clip = CreateClashClip("SFX_SwordClash", 0.32f);
                    break;
                case "monster_vanish":
                    clip = CreateRoarClip("SFX_MonsterVanish", 1.05f, 160f, 36f);
                    break;
                case "morning_chime":
                    clip = CreateChimeClip("SFX_MorningChime", 0.90f, 329.63f, 493.88f);
                    break;
                case "heartbeat":
                    clip = CreateHeartbeatClip("SFX_NightmareHB", 0.44f);
                    break;
            }

            if (clip != null) Cache[key] = clip;
            return clip;
        }

        private static AudioClip CreateRoarClip(string name, float duration, float f0, float f1)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(108);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(Mathf.Clamp01(t * 1.1f) * Mathf.PI) * Mathf.Exp(-t * 1.4f);
                float freq = Mathf.Lerp(f0, f1, t) * (1f + 0.18f * Mathf.Sin(t * 44f * Mathf.PI));
                phase += (2f * Mathf.PI * freq) / sr;
                float voice = Mathf.Sin(phase) * 0.52f + Mathf.Sign(Mathf.Sin(phase * 0.5f)) * 0.24f + Mathf.Sin(phase * 1.5f) * 0.24f;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.08f * (raw - lp);
                data[i] = Mathf.Clamp((voice * 0.72f + lp * 0.55f) * env * 0.92f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateThudClip(string name, float duration, float baseFreq)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Exp(-t * 15f);
                float freq = Mathf.Lerp(baseFreq, baseFreq * 0.42f, t);
                phase += (2f * Mathf.PI * freq) / sr;
                data[i] = Mathf.Sin(phase) * env * 0.85f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDoorCreakClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(t * Mathf.PI) * 0.55f;
                float freq = Mathf.Lerp(130f, 240f, t) + Mathf.Sin(t * 26f * Mathf.PI) * 18f;
                phase += (2f * Mathf.PI * freq) / sr;
                data[i] = (Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2.1f) * 0.35f) * env;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateClashClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];

            for (int i = 0; i < n; i++)
            {
                float time = (float)i / sr;
                float t = (float)i / n;
                float env = Mathf.Exp(-t * 9f);
                float w = Mathf.Sin(2f * Mathf.PI * 920f * time) * 0.45f
                        + Mathf.Sin(2f * Mathf.PI * 1480f * time) * 0.35f
                        + Mathf.Sin(2f * Mathf.PI * 2240f * time) * 0.20f;
                data[i] = w * env * 0.65f;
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
                float lt = t < 0.45f ? t / 0.45f : (t - 0.45f) / 0.55f;
                float env = Mathf.Exp(-lt * 3.8f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * f * time) * 0.65f + Mathf.Sin(2f * Mathf.PI * f * 2f * time) * 0.25f) * env * 0.48f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateHeartbeatClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float lub = t < 0.14f ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(64f, 34f, t / 0.14f) * t) * Mathf.Exp(-(t / 0.14f) * 6.5f) : 0f;
                float dub = (t >= 0.16f && t < 0.36f)
                    ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(52f, 28f, (t - 0.16f) / 0.20f) * (t - 0.16f)) * Mathf.Exp(-((t - 0.16f) / 0.20f) * 7.5f) * 0.78f
                    : 0f;
                data[i] = Mathf.Clamp((lub + dub) * 0.90f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
