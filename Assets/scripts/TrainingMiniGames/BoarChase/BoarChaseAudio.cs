using System.Collections.Generic;
using UnityEngine;

namespace TrainingMiniGames.BoarChase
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
                    clip = CreateBoarGruntClip("SFX_BoarGrunt", 0.42f, 88f, 58f);
                    break;
                case "boar_charge":
                    clip = CreateBoarGruntClip("SFX_BoarCharge", 0.58f, 118f, 64f);
                    break;
                case "footstep":
                    clip = CreateImpactClip("SFX_Footstep", 0.08f, 120f, 0.45f);
                    break;
                case "hoofbeat":
                    clip = CreateImpactClip("SFX_Hoofbeat", 0.11f, 82f, 0.72f);
                    break;
                case "jump":
                    clip = CreateSweepClip("SFX_Jump", 0.18f, 180f, 340f);
                    break;
                case "stumble":
                    clip = CreateImpactClip("SFX_Stumble", 0.24f, 70f, 0.95f);
                    break;
                case "mud":
                    clip = CreateNoiseBurstClip("SFX_Mud", 0.22f, 0.18f);
                    break;
                case "caught":
                    clip = CreateBoarGruntClip("SFX_Caught", 0.70f, 140f, 45f);
                    break;
                case "victory":
                    clip = CreateFanfareClip("SFX_EscapeVictory", 0.85f);
                    break;
                case "forest_wind":
                    clip = CreateAmbientWindClip("AMB_ForestWind", 3.2f);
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
                float env = Mathf.Sin(Mathf.Clamp01(t * 1.15f) * Mathf.PI) * Mathf.Exp(-t * 1.8f);
                float rumble = 1f + 0.18f * Mathf.Sin(t * 48f * Mathf.PI);
                float freq = Mathf.Lerp(startFreq, endFreq, t) * rumble;
                phase += (2f * Mathf.PI * freq) / sr;

                // Gırtlaktan gelen hırıltılı testere-sinüs karışımı
                float voice = Mathf.Sin(phase) * 0.55f
                            + Mathf.Sin(phase * 2.01f) * 0.30f
                            + Mathf.Sign(Mathf.Sin(phase * 0.5f)) * 0.15f;

                float rawNoise = (float)rng.NextDouble() * 2f - 1f;
                lpNoise += 0.08f * (rawNoise - lpNoise);

                data[i] = Mathf.Clamp((voice * 0.72f + lpNoise * 0.55f) * env * 0.9f, -1f, 1f);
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
                float env = Mathf.Exp(-t * 18f);
                float freq = Mathf.Lerp(baseFreq, baseFreq * 0.42f, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 28f) * 0.5f;
                data[i] = (Mathf.Sin(phase) * 0.7f + noise) * env * gain;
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
                float env = Mathf.Sin(t * Mathf.PI) * 0.4f;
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

        private static AudioClip CreateFanfareClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            float[] notes = { 293.66f, 369.99f, 440f, 587.33f };

            for (int i = 0; i < n; i++)
            {
                float time = (float)i / sr;
                float t = (float)i / n;
                int idx = Mathf.Clamp(Mathf.FloorToInt(t * notes.Length), 0, notes.Length - 1);
                float localT = (t * notes.Length) - idx;
                float env = Mathf.Exp(-localT * 3.8f);
                float f = notes[idx];
                float wave = Mathf.Sin(2f * Mathf.PI * f * time) * 0.65f + Mathf.Sin(2f * Mathf.PI * f * 2f * time) * 0.25f;
                data[i] = wave * env * 0.5f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateAmbientWindClip(string name, float duration)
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
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp1 += 0.025f * (raw - lp1);
                lp2 += 0.018f * (lp1 - lp2);
                // Döngü başı/sonu yumuşak geçiş
                float loopSwell = 0.72f + 0.28f * Mathf.Sin(t * Mathf.PI * 2f);
                data[i] = lp2 * loopSwell * 0.65f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
