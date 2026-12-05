using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.Stable
{
    /// <summary>
    /// Ahırın prosedürel sesleri (hiçbir ses dosyası gerekmez): kuş cıvıltılı rüzgâr ortamı, at fırtlaması ve
    /// kişnemesi, keçi melemesi, köpek havlaması ve soluğu, yem çiğneme, can çekişen atın ağır nefesi ve
    /// sevince küçük bir "tık-tık" sesi. Klipler bir kez üretilip önbellekte tutulur.
    /// </summary>
    public static class StableAudio
    {
        private const int SampleRate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip Ambience => Get("ambience", CreateAmbience);
        public static AudioClip Snort => Get("snort", CreateSnort);
        public static AudioClip Nicker => Get("nicker", CreateNicker);
        public static AudioClip Bleat => Get("bleat", CreateBleat);
        public static AudioClip Bark => Get("bark", CreateBark);
        public static AudioClip Pant => Get("pant", CreatePant);
        public static AudioClip Munch => Get("munch", CreateMunch);
        public static AudioClip HeavyBreath => Get("heavy_breath", CreateHeavyBreath);
        public static AudioClip Joy => Get("joy", CreateJoy);
        public static AudioClip Pickup => Get("pickup", CreatePickup);

        private static AudioClip Get(string key, System.Func<AudioClip> factory)
        {
            AudioClip clip;
            if (Cache.TryGetValue(key, out clip) && clip != null) return clip;
            clip = factory();
            Cache[key] = clip;
            return clip;
        }

        private static AudioClip Make(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ------------------------------------------------------------------
        // Ortam: hafif rüzgâr + ara ara kuş cıvıltısı (12 sn, döngü sınırında yumuşak)
        // ------------------------------------------------------------------
        private static AudioClip CreateAmbience()
        {
            const float duration = 12f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(5);
            float lp1 = 0f, lp2 = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp1 += 0.012f * (raw - lp1);
                lp2 += 0.012f * (lp1 - lp2);
                // Döngüde tam devir yapan yavaş esinti (12 sn'de 2 ve 3 devir).
                float gust = 0.55f + 0.25f * Mathf.Sin(2f * Mathf.PI * 2f * u) + 0.2f * Mathf.Sin(2f * Mathf.PI * 3f * u + 1.3f);
                data[i] = lp2 * 5.5f * gust * 0.35f;
            }

            // Kuş cıvıltıları: kısa, yükselen-alçalan ıslık dizileri.
            System.Random birdRng = new System.Random(23);
            float tBird = 0.6f;
            while (tBird < duration - 1.2f)
            {
                int notes = 2 + birdRng.Next(4);
                float baseF = 2600f + (float)birdRng.NextDouble() * 1800f;
                float amp = 0.07f + (float)birdRng.NextDouble() * 0.06f;
                float tn = tBird;
                for (int n = 0; n < notes; n++)
                {
                    float len = 0.05f + (float)birdRng.NextDouble() * 0.07f;
                    float f0 = baseF * (0.9f + (float)birdRng.NextDouble() * 0.25f);
                    float f1 = f0 * (birdRng.NextDouble() < 0.5 ? 1.35f : 0.75f);
                    int s0 = Mathf.FloorToInt(tn * SampleRate);
                    int sl = Mathf.FloorToInt(len * SampleRate);
                    float ph = 0f;
                    for (int k = 0; k < sl && s0 + k < samples; k++)
                    {
                        float x = (float)k / sl;
                        float f = Mathf.Lerp(f0, f1, x);
                        ph += 2f * Mathf.PI * f / SampleRate;
                        float env = Mathf.Sin(Mathf.PI * x);
                        data[s0 + k] += Mathf.Sin(ph) * env * env * amp;
                    }
                    tn += len + 0.03f + (float)birdRng.NextDouble() * 0.05f;
                }
                tBird = tn + 0.8f + (float)birdRng.NextDouble() * 2.2f;
            }

            // Döngü sınırında tıkırtı olmasın.
            int fade = SampleRate / 10;
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                data[i] *= k;
                data[samples - 1 - i] *= k;
            }
            return Make("ST_Ambience", data);
        }

        // ------------------------------------------------------------------
        // At
        // ------------------------------------------------------------------
        /// <summary>Burundan fırtlama: titreşimli, alçak geçirgen gürültü (≈0.5 sn).</summary>
        private static AudioClip CreateSnort()
        {
            const float duration = 0.55f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(31);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / samples;
                float env = Mathf.Clamp01(u * 25f) * Mathf.Exp(-u * 4.5f);
                float flutter = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 34f * t);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.18f * (raw - lp);
                data[i] = lp * env * flutter * 1.5f;
            }
            return Make("ST_Snort", data);
        }

        /// <summary>Yumuşak kişneme (homurtulu "hı-hı-hı"): alçak ton + hızlı genlik titreşimi (≈0.8 sn).</summary>
        private static AudioClip CreateNicker()
        {
            const float duration = 0.85f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(37);
            float ph = 0f;
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / samples;
                float f = Mathf.Lerp(190f, 140f, u) * (1f + 0.04f * Mathf.Sin(2f * Mathf.PI * 6f * t));
                ph += 2f * Mathf.PI * f / SampleRate;
                float tone = Mathf.Sin(ph) * 0.55f + Mathf.Sin(ph * 2f) * 0.25f + Mathf.Sin(ph * 3f) * 0.12f;
                float rattle = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 19f * t);
                float env = Mathf.Clamp01(u * 12f) * (1f - u) * (1f - u);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.1f * (raw - lp);
                data[i] = (tone * rattle + lp * 0.6f) * env * 0.75f;
            }
            return Make("ST_Nicker", data);
        }

        /// <summary>Can çekişen atın ağır, hırıltılı nefesi: uzun içe çekiş + inlemeli veriş (≈3.2 sn).</summary>
        private static AudioClip CreateHeavyBreath()
        {
            const float duration = 3.2f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(41);
            float lp1 = 0f, lp2 = 0f;
            float ph = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp1 += 0.06f * (raw - lp1);
                lp2 += 0.06f * (lp1 - lp2);

                float inhale = t < 1.3f ? Mathf.Sin(Mathf.PI * t / 1.3f) * 0.55f : 0f;
                float ex = t >= 1.45f && t < 3.1f ? (t - 1.45f) / 1.65f : -1f;
                float exhale = ex >= 0f ? Mathf.Sin(Mathf.PI * Mathf.Sqrt(ex)) : 0f;

                ph += 2f * Mathf.PI * (82f + 6f * Mathf.Sin(2f * Mathf.PI * 3f * t)) / SampleRate;
                float groan = (Mathf.Sin(ph) * 0.6f + Mathf.Sin(ph * 2.01f) * 0.25f) * exhale * 0.35f;
                float rasp = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 27f * t);
                data[i] = (lp2 * 4.5f * (inhale + exhale * 0.9f) * rasp + groan) * 0.6f;
            }
            return Make("ST_HeavyBreath", data);
        }

        // ------------------------------------------------------------------
        // Keçi / köpek
        // ------------------------------------------------------------------
        /// <summary>Keçi melemesi: genizden, titrek "mee-e-e" (≈0.65 sn).</summary>
        private static AudioClip CreateBleat()
        {
            const float duration = 0.65f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            float ph = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / samples;
                float f = Mathf.Lerp(470f, 410f, u);
                ph += 2f * Mathf.PI * f / SampleRate;
                // Testere dişine yakın genizli ton (ilk 6 harmonik).
                float s = 0f;
                for (int h = 1; h <= 6; h++) s += Mathf.Sin(ph * h) / h;
                float trem = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 7.5f * t));
                float env = Mathf.Clamp01(u * 14f) * Mathf.Clamp01((1f - u) * 6f);
                data[i] = s * trem * env * 0.32f;
            }
            return Make("ST_Bleat", data);
        }

        /// <summary>İki kısa, neşeli havlama ("hav-hav", ≈0.5 sn).</summary>
        private static AudioClip CreateBark()
        {
            const float duration = 0.52f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(47);
            float[] starts = { 0f, 0.26f };
            for (int b = 0; b < starts.Length; b++)
            {
                int s0 = Mathf.FloorToInt(starts[b] * SampleRate);
                int sl = Mathf.FloorToInt(0.17f * SampleRate);
                float ph = 0f;
                float lp = 0f;
                for (int k = 0; k < sl && s0 + k < samples; k++)
                {
                    float x = (float)k / sl;
                    float f = Mathf.Lerp(b == 0 ? 560f : 600f, 300f, x);
                    ph += 2f * Mathf.PI * f / SampleRate;
                    float s = Mathf.Sin(ph) * 0.6f + Mathf.Sin(ph * 2f) * 0.3f + Mathf.Sin(ph * 3f) * 0.15f;
                    float raw = (float)rng.NextDouble() * 2f - 1f;
                    lp += 0.35f * (raw - lp);
                    float env = Mathf.Clamp01(x * 30f) * Mathf.Exp(-x * 5f);
                    data[s0 + k] += (s + lp * 0.5f) * env * 0.6f;
                }
            }
            return Make("ST_Bark", data);
        }

        /// <summary>Mutlu köpek soluğu: hızlı, kısa nefes darbeleri (≈0.9 sn).</summary>
        private static AudioClip CreatePant()
        {
            const float duration = 0.9f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(53);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / samples;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.25f * (raw - lp);
                float pulse = Mathf.Pow(Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 4.2f * t)), 3f);
                float env = Mathf.Clamp01(u * 10f) * Mathf.Clamp01((1f - u) * 5f);
                data[i] = lp * pulse * env * 0.7f;
            }
            return Make("ST_Pant", data);
        }

        // ------------------------------------------------------------------
        // Etkileşim
        // ------------------------------------------------------------------
        /// <summary>Yem çiğneme: arka arkaya boğuk çıtırtılar (≈1.4 sn).</summary>
        private static AudioClip CreateMunch()
        {
            const float duration = 1.4f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(59);
            for (int c = 0; c < 6; c++)
            {
                float start = 0.05f + c * 0.22f + (float)rng.NextDouble() * 0.04f;
                int s0 = Mathf.FloorToInt(start * SampleRate);
                int sl = Mathf.FloorToInt(0.11f * SampleRate);
                float lp = 0f;
                for (int k = 0; k < sl && s0 + k < samples; k++)
                {
                    float x = (float)k / sl;
                    float raw = (float)rng.NextDouble() * 2f - 1f;
                    lp += 0.4f * (raw - lp);
                    float crack = rng.NextDouble() < 0.04 ? 1.6f : 1f;
                    data[s0 + k] += lp * crack * Mathf.Exp(-x * 6f) * Mathf.Clamp01(x * 40f) * 0.55f;
                }
            }
            return Make("ST_Munch", data);
        }

        /// <summary>Sevince küçük, yumuşak iki nota (≈0.3 sn).</summary>
        private static AudioClip CreateJoy()
        {
            const float duration = 0.34f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            float ph = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                bool second = t >= 0.12f;
                float local = second ? t - 0.12f : t;
                float f = second ? 987.8f : 739.99f;
                ph += 2f * Mathf.PI * f / SampleRate;
                float env = Mathf.Clamp01(local * 120f) * Mathf.Exp(-local * (second ? 11f : 16f));
                data[i] = (Mathf.Sin(ph) * 0.7f + Mathf.Sin(ph * 2f) * 0.12f) * env * 0.32f;
            }
            return Make("ST_Joy", data);
        }

        /// <summary>Kovayı alma: tahta tıkırtısı + yem hışırtısı (≈0.35 sn).</summary>
        private static AudioClip CreatePickup()
        {
            const float duration = 0.36f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(61);
            float ph = 0f;
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float u = (float)i / samples;
                ph += 2f * Mathf.PI * 240f / SampleRate;
                float knock = Mathf.Sin(ph) * Mathf.Exp(-u * 30f) * 0.6f;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.5f * (raw - lp);
                float rustle = lp * Mathf.Sin(Mathf.PI * u) * 0.35f;
                data[i] = knock + rustle;
            }
            return Make("ST_Pickup", data);
        }
    }
}
