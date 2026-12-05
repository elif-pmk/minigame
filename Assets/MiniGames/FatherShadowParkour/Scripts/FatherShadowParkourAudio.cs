using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.FatherShadowParkour
{
    /// <summary>
    /// Babanın İzinde rüyasının prosedürel sesleri (ses dosyası gerekmez). Yalın'ın kâbuslarıyla aynı dil:
    /// yumuşak, alçak, boğuk; arcade "ding"leri yok.
    ///  - drone: rüya boyunca dönen alçak uğultu (kusursuz döngü)
    ///  - crumble_warn / crumble_creak: çökecek zeminin gıcırtısı + toz serpintisi (uyarı)
    ///  - crumble_fall: zeminin boşluğa düşen boğuk gürültüsü
    ///  - chain_creak: asılı kirişin zinciri gerilir (düşmeden önce uyarı)
    ///  - debris_fall: kiriş / taş yere iner (boğuk gümbürtü + toz)
    ///  - step_wood / step_stone / land / climb_step: ayak sesleri
    ///  - checkpoint: uzak, tek, alçak çan
    ///  - respawn: içe çekilen nefes gibi yumuşak hışırtı (düşüşten sonra)
    ///  - wall_dissolve / father_fade: salon kaybolurken alçak dalga ve uzak uğultulu akor
    ///  - morning_chime / birds / heavy_breath: sabah
    /// </summary>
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
                case "drone":         return CreateDrone();
                case "morning_air":   return CreateMorningAir();
                case "crumble_warn":  return CreateCreak(0.75f, 11, 0.55f, true);
                case "crumble_creak": return CreateCreak(0.45f, 23, 0.40f, false);
                case "crumble_fall":  return CreateThud(1.3f, 46f, 0.55f, 0.9f, 5);
                case "chain_creak":   return CreateChain(0.7f, 0.32f);
                case "debris_fall":   return CreateThud(0.9f, 58f, 0.7f, 0.6f, 9);
                case "step_wood":     return CreateStep(0.11f, 0.05f, 31, 160f);
                case "step_stone":    return CreateStep(0.09f, 0.12f, 37, 110f);
                case "land":          return CreateThud(0.28f, 70f, 0.35f, 0.4f, 41);
                case "climb_step":    return CreateStep(0.14f, 0.18f, 53, 140f);
                case "checkpoint":    return CreateBell(2.6f, 196f, 0.22f);
                case "respawn":       return CreateBreathIn(1.1f, 0.35f);
                case "stumble":       return CreateThud(0.45f, 64f, 0.5f, 0.5f, 61);
                case "wall_dissolve": return CreateSwell(3.2f, 52f, 38f, 0.45f);
                case "father_fade":   return CreatePad(3.6f, new[] { 130.81f, 155.56f, 196f }, 0.22f, 1.2f);
                case "morning_chime": return CreatePad(3.0f, new[] { 261.63f, 329.63f, 392f, 523.25f }, 0.16f, 0.6f);
                case "birds":         return CreateBirds(2.4f, 0.16f);
                case "heavy_breath":  return CreateBreathOut(1.4f, 0.5f);
                default:              return CreateStep(0.1f, 0.1f, 3, 120f);
            }
        }

        private static AudioClip Make(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create("fsp_" + name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Alçak, nabızlı rüya uğultusu (8 sn, tam döngü; frekanslar döngüye tam bölünür).</summary>
        private static AudioClip CreateDrone()
        {
            const float duration = 8f;
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(707);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float tone = Mathf.Sin(2f * Mathf.PI * 43.75f * t) * 0.40f
                           + Mathf.Sin(2f * Mathf.PI * 65.625f * t) * 0.18f
                           + Mathf.Sin(2f * Mathf.PI * 87.5f * t) * 0.07f;
                float swell = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * 2f * u);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp1 += 0.018f * (raw - lp1);
                lp2 += 0.018f * (lp1 - lp2);
                float win = Mathf.Sin(Mathf.PI * u);
                d[i] = (tone * swell + lp2 * 3.0f * win * win) * 0.30f;
            }
            return Make("drone", d);
        }

        /// <summary>Sabah odasının sessizliği: çok hafif, açık hava hışırtısı (6 sn döngü).</summary>
        private static AudioClip CreateMorningAir()
        {
            const float duration = 6f;
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(17);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.05f * (raw - lp);
                lp2 += 0.05f * (lp - lp2);
                float win = Mathf.Sin(Mathf.PI * u);
                d[i] = lp2 * 1.4f * (0.6f + 0.4f * win * win) * 0.25f;
            }
            return Make("morning_air", d);
        }

        /// <summary>Ahşap / taş gıcırtısı: titreşen dar bantlı sürtünme + isteğe bağlı toz serpintisi.</summary>
        private static AudioClip CreateCreak(float duration, int seed, float gain, bool withDust)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float phase = 0f;
            float lp = 0f, bp = 0f, hp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / n;
                float env = Mathf.Min(1f, u * 8f) * Mathf.Pow(1f - u, 1.3f);
                // Sürtünme: düzensiz "yapış-kay" darbeleri, frekansı yavaşça kayar.
                float f = Mathf.Lerp(190f, 120f, u) + Mathf.Sin(2f * Mathf.PI * 7f * t) * 25f;
                phase += 2f * Mathf.PI * f / SampleRate;
                float stick = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(phase)), 6f);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.25f * (raw - lp);
                bp += 0.12f * (stick * 2f - bp);
                float creak = bp * 0.9f + lp * stick * 0.6f;
                float dust = 0f;
                if (withDust)
                {
                    hp = raw - hp * 0.6f;
                    float grains = (float)rng.NextDouble() < 0.02f ? 1f : 0f;
                    dust = hp * grains * 0.5f * Mathf.Clamp01(u * 2f);
                }
                d[i] = (creak + dust) * env * gain;
            }
            return Make("creak_" + seed, d);
        }

        /// <summary>Boğuk düşüş: alçak gümbürtü + gürültü kuyruğu (toz).</summary>
        private static AudioClip CreateThud(float duration, float baseHz, float gain, float tail, int seed)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float phase = 0f, lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 7f) * Mathf.Min(1f, t * 300f);
                float f = Mathf.Lerp(baseHz * 1.4f, baseHz * 0.7f, Mathf.Clamp01(t * 3f));
                phase += 2f * Mathf.PI * f / SampleRate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.06f * (raw - lp);
                lp2 += 0.06f * (lp - lp2);
                float rumble = lp2 * 4f * Mathf.Exp(-t * (3.5f / Mathf.Max(0.1f, tail)));
                d[i] = (Mathf.Sin(phase) * env + rumble * 0.8f) * gain;
            }
            return Make("thud_" + seed, d);
        }

        /// <summary>Gerilen zincir: metalik, kısık tıkırtılar.</summary>
        private static AudioClip CreateChain(float duration, float gain)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(71);
            float ring = 0f, ringV = 0f;
            float k = 2f * Mathf.PI * 1900f / SampleRate;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float env = Mathf.Min(1f, u * 6f) * (1f - u);
                float impulse = (float)rng.NextDouble() < 0.0035f ? ((float)rng.NextDouble() * 2f - 1f) : 0f;
                // Sönümlü rezonatör (link çarpması)
                ringV += -k * k * ring * 0.25f + impulse;
                ringV *= 0.985f;
                ring += ringV * 0.25f;
                d[i] = ring * env * gain;
            }
            return Make("chain", d);
        }

        private static AudioClip CreateStep(float duration, float bright, int seed, float bodyHz)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 38f) * Mathf.Min(1f, t * 900f);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += (0.08f + bright) * (raw - lp);
                float body = Mathf.Sin(2f * Mathf.PI * bodyHz * t) * Mathf.Exp(-t * 55f);
                d[i] = (lp * 1.4f + body * 0.6f) * env * 0.6f;
            }
            return Make("step_" + seed, d);
        }

        /// <summary>Uzak tek çan: birkaç uyumsuz kısmi, uzun ve yumuşak sönüm.</summary>
        private static AudioClip CreateBell(float duration, float f0, float gain)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            float[] ratio = { 1f, 2.01f, 2.76f, 4.07f };
            float[] amp = { 1f, 0.45f, 0.28f, 0.12f };
            float[] decay = { 1.6f, 2.4f, 3.4f, 5f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float s = 0f;
                for (int p = 0; p < ratio.Length; p++)
                {
                    s += Mathf.Sin(2f * Mathf.PI * f0 * ratio[p] * t) * amp[p] * Mathf.Exp(-t * decay[p]);
                }
                d[i] = s * Mathf.Min(1f, t * 200f) * gain;
            }
            return Make("bell", d);
        }

        private static AudioClip CreateBreathIn(float duration, float gain)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(5);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.7f));
                float cutoff = Mathf.Lerp(0.03f, 0.09f, u);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp1 += cutoff * (raw - lp1);
                lp2 += cutoff * (lp1 - lp2);
                d[i] = lp2 * 4.5f * env * gain;
            }
            return Make("breath_in", d);
        }

        private static AudioClip CreateBreathOut(float duration, float gain)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(19);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / n;
                float env = Mathf.Min(1f, u * 10f) * Mathf.Pow(1f - u, 1.6f);
                float cutoff = Mathf.Lerp(0.07f, 0.02f, u);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp1 += cutoff * (raw - lp1);
                lp2 += cutoff * (lp1 - lp2);
                float voice = Mathf.Sin(2f * Mathf.PI * 105f * t) * 0.05f * env;
                d[i] = (lp2 * 5f * env + voice) * gain;
            }
            return Make("breath_out", d);
        }

        /// <summary>Alçak, yavaş kabaran ve sönen dalga (duvarlar kaybolurken).</summary>
        private static AudioClip CreateSwell(float duration, float startHz, float endHz, float gain)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            System.Random rng = new System.Random(88);
            float phase = 0f, lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float env = Mathf.Sin(Mathf.PI * u);
                env *= env;
                float hz = Mathf.Lerp(startHz, endHz, u);
                phase += 2f * Mathf.PI * hz / SampleRate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.01f * (raw - lp);
                lp2 += 0.01f * (lp - lp2);
                d[i] = (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 1.5f) * 0.2f + lp2 * 6f) * env * gain;
            }
            return Make("swell", d);
        }

        /// <summary>Yavaş açılan yumuşak akor (sert atak yok).</summary>
        private static AudioClip CreatePad(float duration, float[] freqs, float gain, float attack)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Clamp01(t / attack) * Mathf.Clamp01((duration - t) / (duration * 0.55f));
                env = env * env * (3f - 2f * env);
                float s = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    float vib = 1f + Mathf.Sin(2f * Mathf.PI * (0.35f + f * 0.11f) * t) * 0.002f;
                    s += Mathf.Sin(2f * Mathf.PI * freqs[f] * vib * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * freqs[f] * t);
                }
                d[i] = s / freqs.Length * env * gain;
            }
            return Make("pad_" + freqs[0], d);
        }

        /// <summary>Pencere dışından birkaç kısa kuş cıvıltısı.</summary>
        private static AudioClip CreateBirds(float duration, float gain)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            float[] starts = { 0.15f, 0.42f, 0.58f, 1.35f, 1.52f };
            float[] bases = { 3100f, 3600f, 3300f, 2800f, 3400f };
            for (int c = 0; c < starts.Length; c++)
            {
                float len = 0.11f;
                int s0 = Mathf.FloorToInt(starts[c] * SampleRate);
                int sn = Mathf.FloorToInt(len * SampleRate);
                float phase = 0f;
                for (int i = 0; i < sn && s0 + i < n; i++)
                {
                    float u = (float)i / sn;
                    float f = bases[c] + Mathf.Sin(u * Mathf.PI) * 900f - u * 400f;
                    phase += 2f * Mathf.PI * f / SampleRate;
                    float env = Mathf.Sin(Mathf.PI * u);
                    d[s0 + i] += Mathf.Sin(phase) * env * env * gain;
                }
            }
            return Make("birds", d);
        }
    }
}
