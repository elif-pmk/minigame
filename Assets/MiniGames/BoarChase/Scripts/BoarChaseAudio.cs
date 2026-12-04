using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.BoarChase
{
    public static class BoarChaseAudio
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
                case "boar_grunt":
                    clip = CreateBoarGruntClip("SFX_BoarGrunt", 0.48f, 76f, 48f);
                    break;
                case "boar_charge":
                    clip = CreateBoarGruntClip("SFX_BoarCharge", 0.68f, 112f, 52f);
                    break;
                case "boar_near_miss":
                    clip = CreateBoarGruntClip("SFX_BoarNearMiss", 0.55f, 134f, 44f);
                    break;
                case "footstep":
                    clip = CreateImpactClip("SFX_Footstep", 0.09f, 105f, 0.52f);
                    break;
                case "hoofbeat":
                    clip = CreateImpactClip("SFX_Hoofbeat", 0.12f, 68f, 0.85f);
                    break;
                case "jump":
                    clip = CreateSweepClip("SFX_Jump", 0.18f, 150f, 290f);
                    break;
                case "stumble":
                    clip = CreateImpactClip("SFX_Stumble", 0.26f, 62f, 0.95f);
                    break;
                case "mud":
                    clip = CreateNoiseBurstClip("SFX_Mud", 0.24f, 0.16f);
                    break;
                case "twig_snap":
                    clip = CreateTwigSnapClip("SFX_TwigSnap", 0.14f);
                    break;
                case "heartbeat":
                    clip = CreateHeartbeatClip("SFX_Heartbeat", 0.44f);
                    break;
                case "breath":
                    clip = CreateBreathClip("SFX_HeavyBreath", 0.46f);
                    break;
                case "flashlight_flicker":
                    clip = CreateTwigSnapClip("SFX_FlashlightClick", 0.06f);
                    break;
                case "victory":
                    clip = CreateSafeDoorSlamClip("SFX_SafeHaven", 0.90f);
                    break;
                case "forest_wind":
                    clip = CreateEerieForestDroneClip("AMB_EerieForest", 4.5f);
                    break;
                case "arrow_thunk":
                    // Okun toprağa / ağaca saplandığı kısa, tok ses
                    clip = CreateImpactClip("SFX_ArrowThunk", 0.16f, 210f, 0.75f);
                    break;
                case "boar_death":
                    // Domuzun uzun, alçalan son böğürtüsü
                    clip = CreateBoarGruntClip("SFX_BoarDeath", 1.35f, 128f, 30f);
                    break;
            }

            if (clip != null)
            {
                Cache[key] = clip;
            }
            return clip;
        }

        private static AudioClip CreateBoarGruntClip(string name, float duration, float startFreq, float endFreq)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(101);
            float phase = 0f;
            float lpNoise = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(Mathf.Clamp01(t * 1.12f) * Mathf.PI) * Mathf.Exp(-t * 1.55f);
                float growlMod = 1f + 0.24f * Mathf.Sin(t * 58f * Mathf.PI);
                float freq = Mathf.Lerp(startFreq, endFreq, t) * growlMod;
                phase += (2f * Mathf.PI * freq) / sr;

                float voice = Mathf.Sin(phase) * 0.50f
                            + Mathf.Sin(phase * 1.51f) * 0.28f
                            + Mathf.Sign(Mathf.Sin(phase * 0.5f)) * 0.22f;

                float rawNoise = (float)rng.NextDouble() * 2f - 1f;
                lpNoise += 0.09f * (rawNoise - lpNoise);

                data[i] = Mathf.Clamp((voice * 0.75f + lpNoise * 0.62f) * env * 0.95f, -1f, 1f);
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
                // Çift vuruşlu kalp atışı: lub (t=0.0) + dub (t=0.16)
                float lub = 0f;
                if (t < 0.14f)
                {
                    float u = t / 0.14f;
                    lub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(66f, 34f, u) * t) * Mathf.Exp(-u * 6.5f);
                }

                float dub = 0f;
                if (t >= 0.16f && t < 0.36f)
                {
                    float dt2 = t - 0.16f;
                    float u = dt2 / 0.20f;
                    dub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(54f, 28f, u) * dt2) * Mathf.Exp(-u * 7.5f) * 0.78f;
                }

                data[i] = Mathf.Clamp((lub + dub) * 0.95f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBreathClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(212);
            float lp = 0f;
            float hp = 0f;
            float prev = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * Mathf.PI);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.14f * (raw - lp);
                hp = 0.85f * (hp + lp - prev);
                prev = lp;
                data[i] = Mathf.Clamp(hp * env * 1.15f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTwigSnapClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(515);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float snap1 = Mathf.Exp(-t * 42f);
                float snap2 = t > 0.28f ? Mathf.Exp(-(t - 0.28f) * 55f) * 0.65f : 0f;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                data[i] = raw * (snap1 + snap2) * 0.75f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateImpactClip(string name, float duration, float baseFreq, float gain)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(33);
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Exp(-t * 16f);
                float freq = Mathf.Lerp(baseFreq, baseFreq * 0.38f, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 26f) * 0.55f;
                data[i] = (Mathf.Sin(phase) * 0.72f + noise) * env * gain;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSweepClip(string name, float duration, float f0, float f1)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(t * Mathf.PI) * 0.35f;
                float freq = Mathf.Lerp(f0, f1, t);
                phase += (2f * Mathf.PI * freq) / sr;
                data[i] = Mathf.Sin(phase) * env;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseBurstClip(string name, float duration, float cutoff)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(77);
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

        private static AudioClip CreateSafeDoorSlamClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(88);

            for (int i = 0; i < n; i++)
            {
                float time = (float)i / sr;
                float t = (float)i / n;
                // Ağır ahşap kapı çarpması + huzurlu kısa akor
                float slam = Mathf.Exp(-t * 14f) * (Mathf.Sin(2f * Mathf.PI * 58f * time) * 0.7f + ((float)rng.NextDouble() * 2f - 1f) * 0.35f);
                float chord = t > 0.20f
                    ? Mathf.Exp(-(t - 0.20f) * 3.2f) * (Mathf.Sin(2f * Mathf.PI * 293.66f * time) * 0.35f + Mathf.Sin(2f * Mathf.PI * 440f * time) * 0.25f)
                    : 0f;
                data[i] = Mathf.Clamp(slam * 0.8f + chord * 0.55f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateEerieForestDroneClip(string name, float duration)
        {
            int sr = 22050;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(909);
            float lp1 = 0f;
            float lp2 = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float time = (float)i / sr;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp1 += 0.020f * (raw - lp1);
                lp2 += 0.014f * (lp1 - lp2);

                // Uğuldayan karanlık orman rüzgârı + derin gerilim alt frekansı
                float windSwell = 0.65f + 0.35f * Mathf.Sin(t * Mathf.PI * 2f);
                float eerieDrone = (Mathf.Sin(2f * Mathf.PI * 55f * time) * 0.12f
                                  + Mathf.Sin(2f * Mathf.PI * 58.2f * time) * 0.10f) * (0.7f + 0.3f * Mathf.Cos(t * Mathf.PI * 2f));
                data[i] = Mathf.Clamp(lp2 * windSwell * 0.75f + eerieDrone, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
