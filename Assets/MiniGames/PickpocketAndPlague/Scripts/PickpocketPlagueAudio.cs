using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.PickpocketAndPlague
{
    /// <summary>
    /// Yankesici ve Veba'ya özel, yumuşak prosedürel sesler (arcade zil / tokmak yerine dönemine uygun):
    ///  catch_thief (boğuşma: kumaş + gövde), crowd_gasp (kalabalığın uğultusu yükselir), crowd_hush (uğultu söner),
    ///  crowd_bump (omuz omuza sürtünme), decision_knock (tahtaya tek yumuşak vuruş), plague_drum (uzaktan tellal davulu),
    ///  dispatch_crate (çuval / kepçe), cough_1..3 (öksürük), end_tone (alçak, nefesli tek ses),
    ///  döngüler: market_loop (çarşı uğultusu), plague_loop (rüzgâr, ıssızlık), fire_loop (mangal çıtırtısı).
    /// Eski anahtarlar (verdict_gavel, plague_bell, victory) yeni seslere düşer.
    /// </summary>
    public static class PickpocketPlagueAudio
    {
        private const int Rate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip GetClip(string key)
        {
            if (Cache.TryGetValue(key, out AudioClip cached) && cached != null) return cached;

            AudioClip clip = null;
            switch (key)
            {
                case "catch_thief": clip = Scuffle("SFX_PP_Catch", 0.55f, 29); break;
                case "crowd_gasp": clip = Murmur("SFX_PP_CrowdGasp", 1.6f, 6, 63, true, false); break;
                case "crowd_hush": clip = Murmur("SFX_PP_CrowdHush", 1.4f, 6, 64, false, true); break;
                case "crowd_bump": clip = Brush("SFX_PP_Bump", 0.22f, 11); break;
                case "verdict_gavel":
                case "decision_knock": clip = Knock("SFX_PP_Knock", 0.4f, new[] { 140f, 310f, 690f }, new[] { 0.6f, 0.25f, 0.1f }, 12f, 31); break;
                case "plague_bell":
                case "plague_drum": clip = Davul("SFX_PP_PlagueDrum", 2.6f); break;
                case "dispatch_crate": clip = Sack("SFX_PP_Dispatch", 0.7f, 47); break;
                case "cough_1": clip = Cough("SFX_PP_Cough1", 0.9f, 2, 150f, 71); break;
                case "cough_2": clip = Cough("SFX_PP_Cough2", 1.2f, 3, 120f, 83); break;
                case "cough_3": clip = Cough("SFX_PP_Cough3", 0.7f, 1, 180f, 97); break;
                case "victory":
                case "end_tone": clip = Breath("SFX_PP_EndTone", 3.2f, 146.8f); break;
                case "market_loop": clip = Loop("SFX_PP_MarketLoop", MurmurData(8f, 9, 113, 0.55f), 0.6f); break;
                case "plague_loop": clip = Loop("SFX_PP_PlagueLoop", WindData(9f, 127), 0.8f); break;
                case "fire_loop": clip = Loop("SFX_PP_FireLoop", FireData(4f, 139), 0.3f); break;
            }

            if (clip != null) Cache[key] = clip;
            return clip;
        }

        private static AudioClip Make(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Ucu başına çapraz geçişle karıştırır: döngü noktasında tık / boşluk olmaz.</summary>
        private static AudioClip Loop(string name, float[] data, float fadeSeconds)
        {
            int f = Mathf.Clamp(Mathf.FloorToInt(Rate * fadeSeconds), 1, data.Length / 3);
            int n = data.Length - f;
            float[] o = new float[n];
            for (int i = 0; i < n; i++) o[i] = data[i];
            for (int i = 0; i < f; i++)
            {
                float k = (float)i / f;
                o[i] = data[n + i] * (1f - k) + data[i] * k;
            }
            return Make(name, o);
        }

        // ------------------------------------------------------------------
        private static float[] MurmurData(float seconds, int voices, int seed, float gain)
        {
            int n = Mathf.FloorToInt(Rate * seconds);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            for (int v = 0; v < voices; v++)
            {
                float lpA = 0f, lpB = 0f, env = 0f, target = 0f;
                float cutA = 0.05f + (float)rng.NextDouble() * 0.05f; // ses rengi
                float cutB = 0.012f;
                float syll = 0f;
                float syllLen = 0.12f + (float)rng.NextDouble() * 0.1f;
                float pan = 0.5f + (float)rng.NextDouble() * 0.6f;
                for (int i = 0; i < n; i++)
                {
                    syll -= 1f / Rate;
                    if (syll <= 0f)
                    {
                        syll = syllLen * (0.6f + (float)rng.NextDouble() * 0.9f);
                        target = rng.NextDouble() < 0.72 ? 0.4f + (float)rng.NextDouble() * 0.6f : 0f;
                    }
                    env += (target - env) * 0.0016f;
                    float raw = (float)rng.NextDouble() * 2f - 1f;
                    lpA += cutA * (raw - lpA);
                    lpB += cutB * (lpA - lpB);
                    d[i] += (lpA - lpB) * env * pan;
                }
            }
            float norm = gain / Mathf.Sqrt(voices);
            for (int i = 0; i < n; i++) d[i] *= norm * 2.4f;
            return d;
        }

        private static AudioClip Murmur(string name, float seconds, int voices, int seed, bool swellUp, bool fadeOut)
        {
            float[] d = MurmurData(seconds, voices, seed, 0.9f);
            int n = d.Length;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = swellUp ? Mathf.Sin(t * Mathf.PI) * (0.5f + 0.5f * t) : 1f;
                if (fadeOut) env = Mathf.Pow(1f - t, 2f) * Mathf.Clamp01(t * 12f);
                d[i] *= env;
            }
            return Make(name, d);
        }

        private static float[] WindData(float seconds, int seed)
        {
            int n = Mathf.FloorToInt(Rate * seconds);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float gust = 0.55f + 0.3f * Mathf.Sin(time * 0.7f) + 0.15f * Mathf.Sin(time * 1.9f + 1.3f);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                float cut = 0.004f + 0.01f * gust;
                lp1 += cut * (raw - lp1);
                lp2 += cut * (lp1 - lp2);
                // çok alçak, uzak bir uğultu (boş sokaklar)
                float drone = Mathf.Sin(2f * Mathf.PI * 55f * time) * 0.015f * gust;
                d[i] = lp2 * 9f * gust + drone;
            }
            return d;
        }

        private static float[] FireData(float seconds, int seed)
        {
            int n = Mathf.FloorToInt(Rate * seconds);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f, crack = 0f;
            for (int i = 0; i < n; i++)
            {
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.02f * (raw - lp);
                if (rng.NextDouble() < 0.0009) crack = 0.6f + (float)rng.NextDouble() * 0.6f;
                crack *= 0.993f;
                float pop = ((float)rng.NextDouble() * 2f - 1f) * crack;
                d[i] = lp * 1.6f + pop * 0.35f;
            }
            return d;
        }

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
                    v += Mathf.Sin(2f * Mathf.PI * freqs[k] * time) * amps[k] * Mathf.Exp(-time * decay * (1f + k * 0.6f));
                }
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.25f * (raw - lp);
                float click = lp * Mathf.Exp(-time * 200f) * 0.5f;
                d[i] = (v + click) * Mathf.Clamp01(time * 1500f) * 0.7f;
            }
            return Make(name, d);
        }

        /// <summary>Boğuşma: iki kumaş hışırtısı ve tok bir gövde sesi.</summary>
        private static AudioClip Scuffle(string name, float duration, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.09f * (raw - lp);
                float cloth = lp * (Mathf.Exp(-Mathf.Abs(time - 0.04f) * 30f) + 0.7f * Mathf.Exp(-Mathf.Abs(time - 0.2f) * 26f)) * 2.2f;
                float tb = time - 0.16f;
                float thud = tb > 0f ? Mathf.Sin(2f * Mathf.PI * 85f * tb) * Mathf.Exp(-tb * 16f) * 0.7f : 0f;
                d[i] = (cloth + thud) * 0.7f;
            }
            return Make(name, d);
        }

        private static AudioClip Brush(string name, float duration, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.07f * (raw - lp);
                d[i] = lp * Mathf.Sin(t * Mathf.PI) * 1.6f;
            }
            return Make(name, d);
        }

        /// <summary>Uzaktan tellal davulu: üç ağır vuruş (kasaba ilanı); yankılı, yumuşak.</summary>
        private static AudioClip Davul(string name, float duration)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(97);
            float[] hits = { 0f, 0.62f, 1.24f };
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.04f * (raw - lp);
                float v = 0f;
                for (int h = 0; h < hits.Length; h++)
                {
                    float tt = time - hits[h];
                    if (tt < 0f) continue;
                    float amp = h == 2 ? 1f : 0.75f;
                    float f = Mathf.Lerp(72f, 56f, Mathf.Min(1f, tt * 3f));
                    v += (Mathf.Sin(2f * Mathf.PI * f * tt) * Mathf.Exp(-tt * 3.4f) + lp * Mathf.Exp(-tt * 28f) * 1.2f) * amp;
                    // uzak yankı
                    float te = tt - 0.18f;
                    if (te > 0f) v += Mathf.Sin(2f * Mathf.PI * f * te) * Mathf.Exp(-te * 4f) * 0.25f * amp;
                }
                d[i] = v * Mathf.Clamp01(time * 600f) * 0.45f;
            }
            return Make(name, d);
        }

        /// <summary>Çuval yere konur, kepçe kazana değer.</summary>
        private static AudioClip Sack(string name, float duration, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.05f * (raw - lp);
                float thump = (Mathf.Sin(2f * Mathf.PI * 70f * time) * 0.8f + lp * 2.5f) * Mathf.Exp(-time * 14f);
                float tc = time - 0.32f;
                float clink = tc > 0f
                    ? (Mathf.Sin(2f * Mathf.PI * 1240f * tc) * 0.25f + Mathf.Sin(2f * Mathf.PI * 1870f * tc) * 0.12f) * Mathf.Exp(-tc * 9f)
                    : 0f;
                d[i] = (thump + clink) * Mathf.Clamp01(time * 800f) * 0.7f;
            }
            return Make(name, d);
        }

        /// <summary>Öksürük: art arda birkaç kuru patlama (bant geçirgen gürültü + kısa sesli kısım).</summary>
        private static AudioClip Cough(string name, float duration, int bursts, float pitch, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float spacing = duration / (bursts + 0.8f);
            float lpA = 0f, lpB = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lpA += 0.16f * (raw - lpA);
                lpB += 0.02f * (lpA - lpB);
                float band = lpA - lpB;
                float v = 0f;
                for (int b = 0; b < bursts; b++)
                {
                    float tb = time - b * spacing;
                    if (tb < 0f) continue;
                    float amp = 1f - b * 0.18f;
                    float env = Mathf.Clamp01(tb * 120f) * Mathf.Exp(-tb * 11f);
                    float voiced = Mathf.Sin(2f * Mathf.PI * pitch * (1f - 0.2f * Mathf.Min(1f, tb * 5f)) * tb) * Mathf.Exp(-tb * 18f) * 0.3f;
                    v += (band * 2.4f + voiced) * env * amp;
                }
                d[i] = v * 0.7f;
            }
            return Make(name, d);
        }

        /// <summary>Sonda alçak, nefesli tek bir ses (ney gibi): titreşimli sinüs + üfleme gürültüsü.</summary>
        private static AudioClip Breath(string name, float duration, float freq)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(151);
            float lp = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float t = (float)i / n;
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 4f)) * Mathf.Pow(1f - t, 1.4f);
                float vib = 1f + 0.006f * Mathf.Sin(2f * Mathf.PI * 5f * time) * Mathf.Clamp01(t * 3f);
                phase += 2f * Mathf.PI * freq * vib / Rate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.06f * (raw - lp);
                float tone = Mathf.Sin(phase) * 0.5f + Mathf.Sin(phase * 2f) * 0.12f + Mathf.Sin(phase * 3f) * 0.05f;
                d[i] = (tone + lp * 0.5f) * env * 0.35f;
            }
            return Make(name, d);
        }
    }
}
