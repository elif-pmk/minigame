using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.NightmareEscape
{
    /// <summary>
    /// Kâbustan Kaçış'ın prosedürel sesleri. Arcade "bip/ding" yerine yumuşak, dönemine uygun dokular:
    ///  Kovalamaca: monster_breath (3B hırıltı döngüsü), monster_roar (uzak böğürtü), heavy_step (taş zeminde ağır adım),
    ///  player_breath (oyuncunun soluğu), heartbeat (kalp), dust (tavandan dökülen toz), door_open (ağır kapı gıcırtısı),
    ///  door_slam (kapı çarpması), door_rattle (yan kapıların sarsılması), stumble (sendeleme), drone (kâbus uğultusu, döngü).
    ///  Taht salonu: sword_pickup (kılıcın tınısı), sword_clash (karşılama), parry_whiff (boşa savurma), parry_miss (darbe yeme),
    ///  monster_vanish (yaratığın kül olup dağılması).
    ///  Sabah: wake_gasp (uyanış soluğu), morning_birds (kuşlar), room_tone (sabah odası, döngü).
    /// </summary>
    public static class NightmareEscapeAudio
    {
        private const int Rate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip GetClip(string key)
        {
            if (Cache.TryGetValue(key, out AudioClip cached) && cached != null) return cached;

            AudioClip clip = null;
            switch (key)
            {
                case "monster_roar": clip = Roar("SFX_NE_Roar", 1.6f, 74f, 41f, 108); break;
                case "monster_breath": clip = MonsterBreath("SFX_NE_MonsterBreath", 2.6f); break;
                case "heavy_step": clip = Thud("SFX_NE_HeavyStep", 0.42f, 48f, 0.35f, 13); break;
                case "player_breath": clip = Breath("SFX_NE_PlayerBreath", 0.95f, 0.55f, 29); break;
                case "wake_gasp": clip = Breath("SFX_NE_WakeGasp", 0.8f, 0.9f, 31); break;
                case "heartbeat": clip = Heartbeat("SFX_NE_Heartbeat", 0.5f); break;
                case "dust": clip = Trickle("SFX_NE_Dust", 1.1f, 41); break;
                case "door_open": clip = Creak("SFX_NE_DoorOpen", 0.95f, 53); break;
                case "door_slam": clip = Slam("SFX_NE_DoorSlam", 0.9f, 59); break;
                case "door_rattle": clip = Rattle("SFX_NE_DoorRattle", 0.55f, 61); break;
                case "stumble": clip = Thud("SFX_NE_Stumble", 0.3f, 82f, 0.8f, 67); break;
                case "drone": clip = Drone("SFX_NE_Drone", 8f); break;
                case "sword_pickup": clip = Ring("SFX_NE_SwordPickup", 1.8f, new[] { 523f, 1187f, 1962f }, 2.2f, 0.25f, 71); break;
                case "sword_clash": clip = Ring("SFX_NE_SwordClash", 0.9f, new[] { 742f, 1611f, 2489f, 3310f }, 5.5f, 0.9f, 73); break;
                case "parry_whiff": clip = Whoosh("SFX_NE_Whiff", 0.32f, 79); break;
                case "parry_miss": clip = Thud("SFX_NE_ParryMiss", 0.5f, 60f, 1f, 83); break;
                case "monster_vanish": clip = Vanish("SFX_NE_Vanish", 2.2f, 89); break;
                case "morning_birds": clip = Birds("SFX_NE_Birds", 2.8f, 97); break;
                case "room_tone": clip = RoomTone("SFX_NE_RoomTone", 4f, 101); break;
                // Eski anahtarlar (geri uyumluluk)
                case "morning_chime": clip = GetClip("morning_birds"); break;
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

        /// <summary>Döngü dikişi: sonun son 'fade' örneğini başa karıştırıp keser.</summary>
        private static float[] Loopify(float[] raw, int fade)
        {
            int n = raw.Length - fade;
            float[] d = new float[n];
            for (int i = 0; i < n; i++) d[i] = raw[i];
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                d[i] = raw[i] * k + raw[n + i] * (1f - k);
            }
            return d;
        }

        private static float Noise(System.Random r)
        {
            return (float)r.NextDouble() * 2f - 1f;
        }

        // ------------------------------------------------------------------
        // Yaratık
        // ------------------------------------------------------------------

        /// <summary>Uzak, boğuk böğürtü: alçak titreşimli ses + hırıltılı gürültü, uzun sönüş.</summary>
        private static AudioClip Roar(string name, float duration, float f0, float f1, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float phase = 0f, lp = 0f, lp2 = 0f, body = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 4f)) * Mathf.Pow(1f - t, 1.4f);
                float freq = Mathf.Lerp(f0, f1, t) * (1f + 0.05f * Mathf.Sin(t * 37f));
                phase += 2f * Mathf.PI * freq / Rate;
                float voice = Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 2.01f) * 0.25f + Mathf.Sin(phase * 3.03f) * 0.12f;
                float raw = Noise(rng);
                lp += 0.06f * (raw - lp);
                lp2 += 0.2f * (lp - lp2);
                float rasp = lp2 * (0.6f + 0.4f * Mathf.Sin(phase * 0.5f));
                body += 0.04f * ((voice * 0.7f + rasp * 2.2f) - body);
                d[i] = Mathf.Clamp(body * env * 2.4f, -1f, 1f);
            }
            return Make(name, d);
        }

        /// <summary>Yaratığın soluğu (döngü): yavaş içe-dışa hırıltı, altta derin bir mırıltı.</summary>
        private static AudioClip MonsterBreath(string name, float duration)
        {
            int fade = Rate / 5;
            int n = Mathf.FloorToInt(Rate * duration) + fade;
            float[] d = new float[n];
            System.Random rng = new System.Random(19);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float cyc = (time / duration) % 1f;
                // içe çekiş (kısa) + dışarı veriş (uzun)
                float env = cyc < 0.38f ? Mathf.Sin(cyc / 0.38f * Mathf.PI) * 0.55f : Mathf.Sin((cyc - 0.38f) / 0.62f * Mathf.PI);
                float raw = Noise(rng);
                float cutoff = cyc < 0.38f ? 0.12f : 0.06f;
                lp += cutoff * (raw - lp);
                lp2 += 0.3f * (lp - lp2);
                float growl = Mathf.Sin(2f * Mathf.PI * 46f * time) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 7f * time));
                d[i] = (lp2 * 1.8f + growl * 0.18f) * env;
            }
            return Make(name, Loopify(d, fade));
        }

        /// <summary>Taş zeminde ağır adım ya da gövde düşmesi: alçak sinüs + kısa gürültü vuruşu.</summary>
        private static AudioClip Thud(string name, float duration, float baseFreq, float grit, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float t = (float)i / n;
                float freq = Mathf.Lerp(baseFreq, baseFreq * 0.55f, t);
                phase += 2f * Mathf.PI * freq / Rate;
                float body = Mathf.Sin(phase) * Mathf.Exp(-time * 11f);
                float raw = Noise(rng);
                lp += 0.18f * (raw - lp);
                float hit = lp * Mathf.Exp(-time * 45f) * grit;
                d[i] = (body * 0.9f + hit) * Mathf.Clamp01(time * 900f) * 0.85f;
            }
            return Make(name, d);
        }

        // ------------------------------------------------------------------
        // Oyuncu
        // ------------------------------------------------------------------

        /// <summary>Tek soluk (içe + dışa), bant geçirgen gürültü. sharp yükseldikçe içe çekiş keskinleşir.</summary>
        private static AudioClip Breath(string name, float duration, float sharp, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f, lp2 = 0f, hpPrev = 0f, hp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float inhale = t < 0.42f ? Mathf.Sin(t / 0.42f * Mathf.PI) : 0f;
                float exhale = t >= 0.45f ? Mathf.Sin((t - 0.45f) / 0.55f * Mathf.PI) * 0.7f : 0f;
                float raw = Noise(rng);
                hp = 0.97f * (hp + raw - hpPrev);
                hpPrev = raw;
                float a = t < 0.45f ? Mathf.Lerp(0.18f, 0.32f, sharp) : 0.12f;
                lp += a * (hp - lp);
                lp2 += a * (lp - lp2);
                d[i] = lp2 * (inhale * (0.6f + 0.4f * sharp) + exhale) * 1.6f;
            }
            return Make(name, d);
        }

        private static AudioClip Heartbeat(string name, float duration)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float lub = t < 0.16f ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(58f, 34f, t / 0.16f) * t) * Mathf.Exp(-(t / 0.16f) * 5.5f) : 0f;
                float dub = (t >= 0.2f && t < 0.42f)
                    ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(48f, 28f, (t - 0.2f) / 0.22f) * (t - 0.2f)) * Mathf.Exp(-((t - 0.2f) / 0.22f) * 6.5f) * 0.7f
                    : 0f;
                d[i] = Mathf.Clamp((lub + dub) * Mathf.Clamp01(t * 400f) * 0.95f, -1f, 1f);
            }
            return Make(name, d);
        }

        // ------------------------------------------------------------------
        // Saray
        // ------------------------------------------------------------------

        /// <summary>Tavandan dökülen kum/toz: seyrek çıtırtılar + yumuşak hışırtı.</summary>
        private static AudioClip Trickle(string name, float duration, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float hp = 0f, prev = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Clamp01(t * 12f) * Mathf.Pow(1f - t, 1.5f);
                float raw = Noise(rng);
                hp = 0.9f * (hp + raw - prev);
                prev = raw;
                lp += 0.35f * (hp - lp);
                float grain = rng.NextDouble() < 0.02 * (1f - t) ? Noise(rng) * 1.2f : 0f;
                d[i] = (lp * 0.28f + grain * 0.5f) * env;
            }
            return Make(name, d);
        }

        /// <summary>Ağır ahşap kapının menteşe gıcırtısı: titrek, yükselen sürtünme.</summary>
        private static AudioClip Creak(string name, float duration, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(t * Mathf.PI) * (0.7f + 0.3f * Mathf.Sin(t * 19f));
                float freq = Mathf.Lerp(95f, 160f, t) + Mathf.Sin(t * 61f) * 9f;
                phase += 2f * Mathf.PI * freq / Rate;
                // sürtünme: dişli dalga
                float saw = (phase / (2f * Mathf.PI)) % 1f * 2f - 1f;
                float raw = Noise(rng);
                lp += 0.1f * ((saw * 0.6f + raw * 0.4f) - lp);
                d[i] = lp * env * 0.55f;
            }
            return Make(name, d);
        }

        /// <summary>Kapı çarpması: derin gümleme + kısa demir tıkırtısı + yankı kuyruğu.</summary>
        private static AudioClip Slam(string name, float duration, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f, tail = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(70f, 42f, Mathf.Min(1f, time * 4f)) * time) * Mathf.Exp(-time * 7f);
                float raw = Noise(rng);
                lp += 0.3f * (raw - lp);
                float crack = lp * Mathf.Exp(-time * 60f) * 1.2f;
                float iron = Mathf.Sin(2f * Mathf.PI * 410f * time) * Mathf.Exp(-time * 22f) * 0.12f;
                tail += 0.02f * (raw - tail);
                float rev = tail * Mathf.Exp(-time * 3f) * 0.8f;
                d[i] = Mathf.Clamp((boom + crack + iron + rev) * Mathf.Clamp01(time * 1500f) * 0.85f, -1f, 1f);
            }
            return Make(name, d);
        }

        /// <summary>Kilitli bir kapının kanatlarının sarsılması: birkaç hızlı ahşap tıkırtısı.</summary>
        private static AudioClip Rattle(string name, float duration, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f;
            float[] hits = { 0f, 0.09f, 0.17f, 0.27f, 0.36f };
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float v = 0f;
                for (int k = 0; k < hits.Length; k++)
                {
                    float dt = time - hits[k];
                    if (dt < 0f) continue;
                    float amp = 1f - k * 0.16f;
                    v += Mathf.Sin(2f * Mathf.PI * (160f + k * 13f) * dt) * Mathf.Exp(-dt * 38f) * amp;
                }
                float raw = Noise(rng);
                lp += 0.25f * (raw - lp);
                d[i] = (v * 0.55f + lp * 0.08f * Mathf.Exp(-time * 4f)) * 0.75f;
            }
            return Make(name, d);
        }

        /// <summary>Kâbus uğultusu (döngü): birbirine sürtünen iki alçak ton + uzak rüzgâr.</summary>
        private static AudioClip Drone(string name, float duration)
        {
            int fade = Rate / 2;
            int n = Mathf.FloorToInt(Rate * duration) + fade;
            float[] d = new float[n];
            System.Random rng = new System.Random(5);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float tone = Mathf.Sin(2f * Mathf.PI * 55f * time) * 0.35f + Mathf.Sin(2f * Mathf.PI * 55.7f * time) * 0.3f
                             + Mathf.Sin(2f * Mathf.PI * 82.5f * time) * 0.12f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.125f * time));
                float raw = Noise(rng);
                lp += 0.01f * (raw - lp);
                lp2 += 0.05f * (lp - lp2);
                float wind = lp2 * 6f * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.25f * time + 1f));
                d[i] = (tone * 0.5f + wind) * 0.5f;
            }
            return Make(name, Loopify(d, fade));
        }

        // ------------------------------------------------------------------
        // Kılıç
        // ------------------------------------------------------------------

        /// <summary>Çelik tınısı: kısa gürültü vuruşu + birbirinden uyumsuz sönümlü kısmi tonlar.</summary>
        private static AudioClip Ring(string name, float duration, float[] partials, float decay, float strike, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float v = 0f;
                for (int k = 0; k < partials.Length; k++)
                {
                    float beat = 1f + 0.003f * Mathf.Sin(2f * Mathf.PI * (3f + k) * time);
                    v += Mathf.Sin(2f * Mathf.PI * partials[k] * beat * time) * Mathf.Exp(-time * decay * (1f + k * 0.5f)) / (1f + k * 0.8f);
                }
                float raw = Noise(rng);
                lp += 0.45f * (raw - lp);
                float hit = lp * Mathf.Exp(-time * 70f) * strike;
                d[i] = (v * 0.42f + hit) * Mathf.Clamp01(time * 2500f) * 0.7f;
            }
            return Make(name, d);
        }

        private static AudioClip Whoosh(string name, float duration, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = t < 0.35f ? Mathf.SmoothStep(0f, 1f, t / 0.35f) : Mathf.Pow(1f - (t - 0.35f) / 0.65f, 1.6f);
                float a = Mathf.Lerp(0.02f, 0.1f, env);
                lp1 += a * (Noise(rng) - lp1);
                lp2 += a * (lp1 - lp2);
                d[i] = lp2 * env * 2.4f;
            }
            return Make(name, d);
        }

        /// <summary>Yaratığın dağılışı: yükselen rüzgâr, içinde sönen çelik tınısı ve kül hışırtısı.</summary>
        private static AudioClip Vanish(string name, float duration, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float t = (float)i / n;
                float swell = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2.2f)) * Mathf.Pow(1f - t, 1.2f);
                float a = Mathf.Lerp(0.01f, 0.09f, swell);
                lp += a * (Noise(rng) - lp);
                lp2 += a * (lp - lp2);
                float shimmer = (Mathf.Sin(2f * Mathf.PI * 880f * time) + Mathf.Sin(2f * Mathf.PI * 1318f * time) * 0.6f)
                                * Mathf.Exp(-time * 1.4f) * 0.08f;
                float growl = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(60f, 30f, t) * time) * Mathf.Exp(-time * 3f) * 0.35f;
                d[i] = (lp2 * 3f * swell + shimmer + growl) * Mathf.Clamp01(time * 200f) * 0.8f;
            }
            return Make(name, d);
        }

        // ------------------------------------------------------------------
        // Sabah
        // ------------------------------------------------------------------

        /// <summary>Uzaktan birkaç kuş cıvıltısı (hızlı sinüs kaymaları).</summary>
        private static AudioClip Birds(string name, float duration, int seed)
        {
            int n = Mathf.FloorToInt(Rate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            int chirps = 9;
            float[] start = new float[chirps];
            float[] len = new float[chirps];
            float[] f0 = new float[chirps];
            float[] f1 = new float[chirps];
            float[] amp = new float[chirps];
            for (int c = 0; c < chirps; c++)
            {
                start[c] = (float)rng.NextDouble() * (duration - 0.3f);
                len[c] = 0.06f + (float)rng.NextDouble() * 0.1f;
                f0[c] = 2600f + (float)rng.NextDouble() * 1800f;
                f1[c] = f0[c] + ((float)rng.NextDouble() * 2f - 1f) * 1400f;
                amp[c] = 0.15f + (float)rng.NextDouble() * 0.2f;
            }
            float[] ph = new float[chirps];
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                float v = 0f;
                for (int c = 0; c < chirps; c++)
                {
                    float lt = time - start[c];
                    if (lt < 0f || lt > len[c]) continue;
                    float k = lt / len[c];
                    float f = Mathf.Lerp(f0[c], f1[c], k) * (1f + 0.04f * Mathf.Sin(lt * 260f));
                    ph[c] += 2f * Mathf.PI * f / Rate;
                    v += Mathf.Sin(ph[c]) * Mathf.Sin(k * Mathf.PI) * amp[c];
                }
                d[i] = v * 0.5f;
            }
            return Make(name, d);
        }

        /// <summary>Sabah odasının sessizliği (döngü): çok yumuşak hava + uzaktan şehir uğultusu.</summary>
        private static AudioClip RoomTone(string name, float duration, int seed)
        {
            int fade = Rate / 2;
            int n = Mathf.FloorToInt(Rate * duration) + fade;
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / Rate;
                lp += 0.02f * (Noise(rng) - lp);
                lp2 += 0.08f * (lp - lp2);
                float hum = Mathf.Sin(2f * Mathf.PI * 110f * time) * 0.01f;
                d[i] = (lp2 * 2.5f * (0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 0.25f * time)) + hum) * 0.5f;
            }
            return Make(name, Loopify(d, fade));
        }
    }
}
