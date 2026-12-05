using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.DivanCouncil
{
    /// <summary>
    /// Divan Kararları &amp; Çarşı'nın prosedürel sesleri. Arcade bip/zil sesleri yerine dönemine uygun, yumuşak sesler:
    ///  parchment (kâğıt hışırtısı), seal_stamp (balmumuna mühür: boğuk tok vuruş), eavesdrop (kulak verirken kumaş hışırtısı),
    ///  shout_alert (kalabalıkta kıpırdanma + yere düşen küp), shove_parry (kaftana itme), coin_steal (birkaç akçenin şıkırtısı),
    ///  victory (iki tambur teli), lunge_whoosh (uzanan elin hışırtısı).
    /// Döngüler (kesintisiz): divan_room (salon uğultusu), bazaar_murmur (çarşı uğultusu), fountain (çeşme şırıltısı).
    /// Tek seferlik ortam sesleri: pigeon_coo (güvercin), pot_clink (bakır / toprak kap), cart_creak (araba tekeri).
    /// </summary>
    public static class DivanCouncilAudio
    {
        private const int Rate = 44100;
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
                case "seal_stamp": clip = Knock("SFX_SealStamp", 0.32f, new[] { 92f, 160f, 340f }, new[] { 0.7f, 0.25f, 0.08f }, 16f, 19); break;
                case "parchment": clip = Rustle("SFX_Parchment", 0.34f, 55, 0.35f); break;
                case "eavesdrop": clip = Rustle("SFX_Eavesdrop", 0.5f, 77, 0.08f); break;
                case "shout_alert": clip = CrowdStir("SFX_CrowdStir", 1.3f); break;
                case "shove_parry": clip = Knock("SFX_Shove", 0.22f, new[] { 105f, 170f }, new[] { 0.7f, 0.25f }, 20f, 31); break;
                case "lunge_whoosh": clip = Rustle("SFX_LungeWhoosh", 0.28f, 91, 0.14f); break;
                case "coin_steal": clip = Coins("SFX_CoinSteal", 0.5f, 4, 41); break;
                case "victory": clip = Plucks("SFX_Tambur", 2.2f); break;
                case "divan_room": clip = Murmur("AMB_DivanRoom", 8f, 0.012f, 0.25f, 0.18f, 3); break;
                case "bazaar_murmur": clip = Murmur("AMB_BazaarMurmur", 10f, 0.05f, 0.9f, 0.55f, 5); break;
                case "fountain": clip = Water("AMB_Fountain", 6f); break;
                case "pigeon_coo": clip = Coo("SFX_PigeonCoo", 1.1f); break;
                case "pot_clink": clip = Knock("SFX_PotClink", 0.4f, new[] { 880f, 1430f, 2360f }, new[] { 0.35f, 0.25f, 0.12f }, 9f, 63); break;
                case "cart_creak": clip = Creak("SFX_CartCreak", 0.9f); break;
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

        /// <summary>Döngü için uçları yumuşakça birbirine bağlar (son kısım baştakiyle çapraz geçer).</summary>
        private static float[] MakeLoop(float[] raw, int crossfade)
        {
            int n = raw.Length - crossfade;
            float[] d = new float[n];
            for (int i = 0; i < n; i++) d[i] = raw[i];
            for (int i = 0; i < crossfade; i++)
            {
                float k = (float)i / crossfade;
                d[i] = raw[i] * k + raw[n + i] * (1f - k);
            }
            return d;
        }

        /// <summary>Sönümlü birkaç sinüs + kısa tık: tahta, kumaş ya da toprak kap vuruşu.</summary>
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
                    float f = freqs[k] * (1f - 0.06f * Mathf.Min(1f, time * 8f));
                    v += Mathf.Sin(2f * Mathf.PI * f * time) * amps[k] * Mathf.Exp(-time * decay * (1f + k * 0.6f));
                }
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.3f * (raw - lp);
                float click = lp * Mathf.Exp(-time * 220f) * 0.5f;
                d[i] = (v + click) * Mathf.Clamp01(time * 2000f) * 0.75f;
            }
            return Make(name, d);
        }

        /// <summary>Kâğıt / kumaş hışırtısı: yumuşak bant geçirgen gürültü. brightness: 0 boğuk, 1 parlak.</summary>
        private static AudioClip Rustle(string name, float duration, int seed, float brightness)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Rate * duration));
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f, prev = 0f;
            float a = Mathf.Lerp(0.08f, 0.5f, brightness);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(t * Mathf.PI) * (0.7f + 0.3f * Mathf.Sin(t * 37f));
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += a * (raw - lp);
                float hp = lp - prev * 0.6f;
                prev = lp;
                d[i] = Mathf.Clamp(hp * env * 0.9f, -1f, 1f);
            }
            return Make(name, d);
        }

        /// <summary>Kalabalık kıpırdanır: uğultu kabarır, ortasında yere düşen bir küpün tok sesi.</summary>
        private static AudioClip CrowdStir(string name, float duration)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Rate * duration));
            float[] d = new float[n];
            System.Random rng = new System.Random(13);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float time = (float)i / Rate;
                float env = Mathf.Clamp01(t * 6f) * Mathf.Pow(1f - t, 1.4f);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp1 += 0.12f * (raw - lp1);
                lp2 += 0.12f * (lp1 - lp2);
                // hece hece kabaran ses (insan kalabalığı ritmi)
                float syll = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(time * 2f * Mathf.PI * 4.3f) * Mathf.Sin(time * 2f * Mathf.PI * 2.7f + 1f));
                float crowd = lp2 * syll * env * 2.6f;
                float pt = time - 0.18f;
                float pot = 0f;
                if (pt > 0f)
                {
                    pot = (Mathf.Sin(2f * Mathf.PI * 310f * pt) * 0.5f + Mathf.Sin(2f * Mathf.PI * 770f * pt) * 0.3f + Mathf.Sin(2f * Mathf.PI * 1290f * pt) * 0.2f)
                          * Mathf.Exp(-pt * 14f) * 0.45f;
                }
                d[i] = Mathf.Clamp(crowd + pot, -1f, 1f);
            }
            return Make(name, d);
        }

        /// <summary>Birkaç akçe şıkırtısı (rastgele aralıklı küçük metal vuruşlar).</summary>
        private static AudioClip Coins(string name, float duration, int count, int seed)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Rate * duration));
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            for (int c = 0; c < count; c++)
            {
                int start = (int)(Rate * (0.02f + c * 0.07f + (float)rng.NextDouble() * 0.04f));
                float f = 2200f + (float)rng.NextDouble() * 1600f;
                float amp = 0.3f * (1f - c * 0.15f);
                for (int i = start; i < n; i++)
                {
                    float time = (float)(i - start) / Rate;
                    float e = Mathf.Exp(-time * 26f);
                    if (e < 0.001f) break;
                    d[i] += (Mathf.Sin(2f * Mathf.PI * f * time) * 0.6f + Mathf.Sin(2f * Mathf.PI * f * 1.48f * time) * 0.4f) * e * amp;
                }
            }
            return Make(name, d);
        }

        /// <summary>İki tambur teli (Karplus-Strong): yavaş, aşağı inen bir aralık.</summary>
        private static AudioClip Plucks(string name, float duration)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Rate * duration));
            float[] d = new float[n];
            AddPluck(d, 0, 293.66f, 0.5f, 7);
            AddPluck(d, (int)(Rate * 0.55f), 220f, 0.45f, 11);
            return Make(name, d);
        }

        private static void AddPluck(float[] d, int start, float freq, float amp, int seed)
        {
            int period = Mathf.Max(2, Mathf.RoundToInt(Rate / freq));
            float[] buf = new float[period];
            System.Random rng = new System.Random(seed);
            for (int i = 0; i < period; i++) buf[i] = (float)rng.NextDouble() * 2f - 1f;
            int idx = 0;
            for (int i = start; i < d.Length; i++)
            {
                float cur = buf[idx];
                int next = (idx + 1) % period;
                buf[idx] = 0.4985f * (cur + buf[next]);
                idx = next;
                d[i] += cur * amp;
            }
        }

        /// <summary>Uğultu döngüsü: alçak geçirgen gürültü, hece ritminde dalgalanır (konuşan kalabalık ya da salon).</summary>
        private static AudioClip Murmur(string name, float seconds, float level, float syllableDepth, float brightness, int seed)
        {
            int cross = Rate / 2;
            int n = Mathf.FloorToInt(Rate * seconds) + cross;
            float[] raw = new float[n];
            System.Random rng = new System.Random(seed);
            float lp1 = 0f, lp2 = 0f, hp = 0f, prevLp = 0f;
            float a = Mathf.Lerp(0.03f, 0.16f, brightness);
            float[] ph = { 0f, 1.3f, 2.1f, 0.4f };
            float[] rates = { 3.7f, 4.9f, 2.6f, 5.8f };
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float r = (float)rng.NextDouble() * 2f - 1f;
                lp1 += a * (r - lp1);
                lp2 += a * (lp1 - lp2);
                hp = lp2 - prevLp * 0.92f;
                prevLp = lp2;
                float syl = 0f;
                for (int k = 0; k < rates.Length; k++)
                {
                    syl += Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * rates[k] * time + ph[k] + Mathf.Sin(time * 0.3f * (k + 1)) * 2f));
                }
                syl = Mathf.Lerp(1f, syl * 0.5f, syllableDepth);
                raw[i] = (lp2 * 0.7f + hp * 0.3f) * syl * level * 40f;
            }
            return Make(name, MakeLoop(raw, cross));
        }

        /// <summary>Çeşme şırıltısı döngüsü: parlak, dalgalı gürültü + seyrek damla.</summary>
        private static AudioClip Water(string name, float seconds)
        {
            int cross = Rate / 2;
            int n = Mathf.FloorToInt(Rate * seconds) + cross;
            float[] raw = new float[n];
            System.Random rng = new System.Random(29);
            float lp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float r = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.35f * (r - lp);
                float hp = lp - prev;
                prev = lp;
                float wobble = 0.6f + 0.4f * Mathf.Sin(time * 2f * Mathf.PI * 0.7f + Mathf.Sin(time * 3.1f));
                raw[i] = hp * wobble * 0.5f;
            }
            for (int k = 0; k < (int)(seconds * 5f); k++)
            {
                int start = rng.Next(0, n - Rate / 10);
                float f = 700f + (float)rng.NextDouble() * 900f;
                for (int i = 0; i < Rate / 10; i++)
                {
                    float time = (float)i / Rate;
                    float fr = f * (1f + time * 6f);
                    raw[start + i] += Mathf.Sin(2f * Mathf.PI * fr * time) * Mathf.Exp(-time * 60f) * 0.12f;
                }
            }
            return Make(name, MakeLoop(raw, cross));
        }

        /// <summary>Güvercin: iki parçalı alçak "guu-ruu".</summary>
        private static AudioClip Coo(string name, float duration)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Rate * duration));
            float[] d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float time = (float)i / Rate;
                float seg = t < 0.35f ? t / 0.35f : (t < 0.42f ? -1f : (t - 0.42f) / 0.58f);
                if (seg < 0f) { d[i] = 0f; continue; }
                float env = Mathf.Sin(seg * Mathf.PI);
                float f = t < 0.35f ? Mathf.Lerp(420f, 470f, seg) : Mathf.Lerp(480f, 380f, seg);
                f *= 1f + 0.03f * Mathf.Sin(time * 2f * Mathf.PI * 22f);
                phase += 2f * Mathf.PI * f / Rate;
                d[i] = (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2f) * 0.15f) * env * 0.35f;
            }
            return Make(name, d);
        }

        /// <summary>Tahta araba tekerinin gıcırtısı.</summary>
        private static AudioClip Creak(string name, float duration)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(Rate * duration));
            float[] d = new float[n];
            System.Random rng = new System.Random(83);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float time = (float)i / Rate;
                float env = Mathf.Sin(t * Mathf.PI);
                float f = 180f + 60f * Mathf.Sin(time * 2f * Mathf.PI * 1.6f);
                float pulses = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(time * 2f * Mathf.PI * f * 0.25f)), 8f);
                float r = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.2f * (r - lp);
                d[i] = (pulses * 0.5f + lp * 0.2f) * env * 0.35f;
            }
            return Make(name, d);
        }
    }
}
