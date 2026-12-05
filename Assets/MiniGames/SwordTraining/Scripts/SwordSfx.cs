using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.SwordTraining
{
    /// <summary>
    /// Kılıç İdmanı'na özel prosedürel sesler (tahta talim kılıcı, saman kukla, kaftan). Ortak
    /// <see cref="TrainingVisualUtils.GetProceduralSfx"/> metal/arcade sesleri yerine dönemine uygun, yumuşak sesler:
    ///  swing_heavy (ağır savurma), whiff_soft (boşa savurma), wood_knock (tahtaya vuruş), wood_clack (tahta tahtaya: karşılama),
    ///  straw_puff (saman hışırtısı), body_thud (kaftana vuruş), grip_slip (kabza kayması), round_end (uzaktan kös).
    /// Bilinmeyen anahtar ortak üreticiye düşer.
    /// </summary>
    public static class SwordSfx
    {
        private const int Rate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip Get(string key)
        {
            if (Cache.TryGetValue(key, out AudioClip cached) && cached != null) return cached;

            AudioClip clip;
            switch (key)
            {
                case "swing_heavy": clip = Whoosh("SFX_Sword_SwingHeavy", 0.34f, 0.55f, 11); break;
                case "whiff_soft": clip = Whoosh("SFX_Sword_WhiffSoft", 0.30f, 0.35f, 23); break;
                case "wood_knock": clip = Knock("SFX_Sword_WoodKnock", 0.24f, new[] { 190f, 420f, 960f }, new[] { 0.55f, 0.30f, 0.12f }, 22f, 31); break;
                case "wood_clack": clip = Knock("SFX_Sword_WoodClack", 0.18f, new[] { 620f, 1340f, 2150f }, new[] { 0.45f, 0.32f, 0.16f }, 30f, 47); break;
                case "straw_puff": clip = Straw("SFX_Sword_StrawPuff", 0.32f, 59); break;
                case "body_thud": clip = Knock("SFX_Sword_BodyThud", 0.22f, new[] { 95f, 150f }, new[] { 0.7f, 0.25f }, 18f, 71); break;
                case "grip_slip": clip = Slip("SFX_Sword_GripSlip", 0.2f, 83); break;
                case "round_end": clip = Drum("SFX_Sword_RoundEnd", 1.1f); break;
                default: return TrainingVisualUtils.GetProceduralSfx(key);
            }
            Cache[key] = clip;
            return clip;
        }

        public static void Play(AudioSource src, string key, float volume)
        {
            if (src == null) return;
            AudioClip clip = Get(key);
            if (clip != null) src.PlayOneShot(clip, volume);
        }

        private static AudioClip Make(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Alçak geçirgen gürültü; kesim frekansı ortada yükselir (kılıcın havayı yarması).</summary>
        private static AudioClip Whoosh(string name, float duration, float brightness, int seed)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Rate * duration));
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                // asimetrik zarf: hızlı yükseliş (%35), yavaş sönüş
                float env = t < 0.35f ? Mathf.SmoothStep(0f, 1f, t / 0.35f) : Mathf.Pow(1f - (t - 0.35f) / 0.65f, 1.6f);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                float a = Mathf.Lerp(0.02f, 0.16f * brightness, env);
                lp1 += a * (raw - lp1);
                lp2 += a * (lp1 - lp2);
                d[i] = lp2 * env * 2.2f;
            }
            return Make(name, d);
        }

        /// <summary>Sönümlü birkaç sinüs + kısa tık: tahta / kumaş vuruşu.</summary>
        private static AudioClip Knock(string name, float duration, float[] freqs, float[] amps, float decay, int seed)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Rate * duration));
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float v = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float f = freqs[k] * (1f - 0.08f * Mathf.Min(1f, time * 8f)); // hafif aşağı kayış
                    v += Mathf.Sin(2f * Mathf.PI * f * time) * amps[k] * Mathf.Exp(-time * decay * (1f + k * 0.6f));
                }
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.35f * (raw - lp);
                float click = lp * Mathf.Exp(-time * 260f) * 0.6f;
                float attack = Mathf.Clamp01(time * 2000f);
                d[i] = (v + click) * attack * 0.8f;
            }
            return Make(name, d);
        }

        /// <summary>Saman hışırtısı: çıtırtılı, yumuşak gürültü patlaması.</summary>
        private static AudioClip Straw(string name, float duration, int seed)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Rate * duration));
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float hp = 0f, prev = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Clamp01(t * 25f) * Mathf.Pow(1f - t, 2.2f);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                hp = 0.92f * (hp + raw - prev); // yüksek geçirgen: kuru, hışırtılı
                prev = raw;
                lp += 0.45f * (hp - lp);
                float crackle = rng.NextDouble() < 0.012 ? ((float)rng.NextDouble() * 2f - 1f) * 1.6f : 0f;
                d[i] = (lp * 0.55f + crackle * Mathf.Pow(1f - t, 3f)) * env * 0.6f;
            }
            return Make(name, d);
        }

        /// <summary>Kabza avuçta kayar: kısa, titrek deri sürtünmesi.</summary>
        private static AudioClip Slip(string name, float duration, int seed)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Rate * duration));
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float time = (float)i / Rate;
                float env = Mathf.Sin(t * Mathf.PI) * Mathf.Exp(-t * 2f);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.08f * (raw - lp);
                float trem = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 38f * time);
                d[i] = lp * trem * env * 2.4f;
            }
            return Make(name, d);
        }

        /// <summary>Uzaktan tek kös vuruşu (tur sonu).</summary>
        private static AudioClip Drum(string name, float duration)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Rate * duration));
            float[] d = new float[n];
            System.Random rng = new System.Random(97);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float f = Mathf.Lerp(78f, 58f, Mathf.Min(1f, time * 3f));
                float body = Mathf.Sin(2f * Mathf.PI * f * time) * Mathf.Exp(-time * 4.2f);
                float over = Mathf.Sin(2f * Mathf.PI * f * 2.3f * time) * 0.25f * Mathf.Exp(-time * 9f);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.05f * (raw - lp);
                float skin = lp * Mathf.Exp(-time * 30f) * 1.5f;
                d[i] = (body + over + skin) * Mathf.Clamp01(time * 600f) * 0.7f;
            }
            return Make(name, d);
        }
    }
}
