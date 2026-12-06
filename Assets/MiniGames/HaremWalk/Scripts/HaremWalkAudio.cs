using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.HaremWalk
{
    /// <summary>
    /// Harem yürüyüşünün prosedürel sesleri (dosya yok, çalışma zamanında üretilip önbelleğe alınır):
    /// taş ve çim üstünde ayak sesi, kapı gıcırtısı ve kapanma tokluğu, kumru ötüşü ve kanat çırpması,
    /// şadırvan şırıltısı (döngü), cırcır böceği (döngü) ve uzaktan, yankılı bir ezan sesi.
    /// </summary>
    public static class HaremWalkAudio
    {
        private const int Rate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        // Ayak sesleri: her yüzey için birkaç kısa varyasyon (aynı klip art arda çalınca uğultu gibi duyuluyordu)
        private const int StepVariants = 4;
        private static int _lastStepVariant = -1;
        public static AudioClip StepStone => StepVariant("step_stone", false);
        public static AudioClip StepGrass => StepVariant("step_grass", true);

        private static AudioClip StepVariant(string key, bool grass)
        {
            int v = Random.Range(0, StepVariants);
            if (v == _lastStepVariant) v = (v + 1) % StepVariants;
            _lastStepVariant = v;
            int seed = (grass ? 37 : 31) + v * 101;
            return Get(key + v, () => grass ? MakeStep(0.11f, true, seed) : MakeStep(0.075f, false, seed));
        }
        public static AudioClip DoorCreak => Get("creak", () => MakeCreak(0.9f));
        public static AudioClip DoorThud => Get("thud", () => MakeThud(0.5f));
        public static AudioClip Chirp => Get("chirp", () => MakeChirp(0.5f));
        public static AudioClip Flutter => Get("flutter", () => MakeFlutter(0.9f));
        public static AudioClip FountainLoop => Get("fountain", () => MakeFountain(3f));
        public static AudioClip CricketLoop => Get("cricket", () => MakeCrickets(4f));
        public static AudioClip DistantCall => Get("call", () => MakeDistantCall());

        private static AudioClip Get(string key, System.Func<AudioClip> make)
        {
            AudioClip c;
            if (Cache.TryGetValue(key, out c) && c != null) return c;
            c = make();
            Cache[key] = c;
            return c;
        }

        private static AudioClip Build(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void SmoothLoopEdges(float[] d)
        {
            int n = Mathf.Min(d.Length / 4, Rate / 40);
            int tail = d.Length - n;
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / n;
                d[i] *= k;
                d[tail + i] *= 1f - k;
            }
        }

        /// <summary>
        /// Ayak sesi: alçak frekanslar kesilmiş (uğultu yapmasın) kısa gürültü patlaması.
        /// Taş: tek, kuru "tık" + çok kısa topuk vuruşu. Çim: iki küçük hışırtı (topuk + parmak ucu), daha yumuşak.
        /// Sonu sıfıra iner, böylece art arda çalınca ses birikip sürekli bir vınlamaya dönüşmez.
        /// </summary>
        private static AudioClip MakeStep(float dur, bool grass, int seed)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(seed);
            float lowK = grass ? 0.06f : 0.04f;    // bunun altı (≈300-400 Hz) atılır: uğultu kaynağı
            float highK = grass ? 0.45f : 0.6f;   // üstü yumuşatılır: çim daha boğuk
            float low = 0f, lp = 0f;
            float heelHz = 150f + (float)r.NextDouble() * 40f;
            float second = grass ? 0.38f + (float)r.NextDouble() * 0.12f : 2f;   // çimde ikinci hışırtının yeri (0..1)
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = (float)i / n;
                float raw = (float)r.NextDouble() * 2f - 1f;
                low += lowK * (raw - low);
                lp += highK * ((raw - low) - lp);
                float env = Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-u * (grass ? 7f : 10f));
                if (u > second) env += 0.55f * Mathf.Min(1f, (u - second) * 80f) * Mathf.Exp(-(u - second) * 14f);
                float heel = grass ? 0f : Mathf.Sin(2f * Mathf.PI * heelHz * t) * Mathf.Exp(-t * 90f) * 0.25f;
                float fade = Mathf.Clamp01((1f - u) * 12f);   // son %8'de sıfıra in
                d[i] = (lp * (grass ? 0.55f : 0.7f) + heel) * env * fade;
            }
            return Build("SFX_HW_Step", d);
        }

        private static AudioClip MakeCreak(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(71);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                // Takılarak ilerleyen menteşe: frekans dalgalı, genlik kesik kesik
                float f = 360f + Mathf.Sin(u * 9f) * 90f + Mathf.Sin(u * 53f) * 25f + u * 140f;
                phase += 2f * Mathf.PI * f / Rate;
                float stick = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(u * 61f));
                float grit = ((float)r.NextDouble() * 2f - 1f) * 0.25f;
                float tone = Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 2.01f) * 0.25f + Mathf.Sin(phase * 3.03f) * 0.12f;
                float env = Mathf.Sin(Mathf.PI * u) * Mathf.Min(1f, u * 12f);
                d[i] = (tone + grit) * stick * env * 0.22f;
            }
            return Build("SFX_HW_Creak", d);
        }

        private static AudioClip MakeThud(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(73);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = (float)i / n;
                float raw = (float)r.NextDouble() * 2f - 1f;
                lp += 0.08f * (raw - lp);
                float body = Mathf.Sin(2f * Mathf.PI * (72f - u * 20f) * t) * Mathf.Exp(-u * 10f);
                float latch = u > 0.06f && u < 0.11f ? Mathf.Sin(2f * Mathf.PI * 1900f * t) * Mathf.Exp(-(u - 0.06f) * 80f) * 0.25f : 0f;
                d[i] = (body * 0.7f + lp * Mathf.Exp(-u * 14f) * 1.2f + latch) * 0.55f;
            }
            return Build("SFX_HW_Thud", d);
        }

        private static AudioClip MakeChirp(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float v = 0f;
                // Üç kısa "kuk-kuu" (kumru) hecesi
                for (int k = 0; k < 3; k++)
                {
                    float st = k * 0.15f;
                    float len = k == 2 ? 0.17f : 0.09f;
                    float lt = t - st;
                    if (lt < 0f || lt >= len) continue;
                    float uu = lt / len;
                    float f = (k == 2 ? 2300f : 2900f) + Mathf.Sin(uu * Mathf.PI) * 500f;
                    phase += 2f * Mathf.PI * f / Rate;
                    v += Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * uu);
                }
                d[i] = v * 0.22f;
            }
            return Build("SFX_HW_Chirp", d);
        }

        private static AudioClip MakeFlutter(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(79);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = (float)i / n;
                float raw = (float)r.NextDouble() * 2f - 1f;
                lp += 0.18f * (raw - lp);
                float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(14f, 9f, u) * t)), 3f);
                d[i] = lp * beat * (1f - u) * 0.9f;
            }
            return Build("SFX_HW_Flutter", d);
        }

        private static AudioClip MakeFountain(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(83);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float raw = (float)r.NextDouble() * 2f - 1f;
                lp1 += 0.3f * (raw - lp1);
                lp2 += 0.03f * (lp1 - lp2);
                float band = lp1 - lp2;
                float burble = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 3.1f * t + Mathf.Sin(2f * Mathf.PI * 0.7f * t) * 3f);
                d[i] = band * burble * 0.55f;
            }
            SmoothLoopEdges(d);
            return Build("SFX_HW_Fountain", d);
        }

        private static AudioClip MakeCrickets(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            float[] carriers = { 4400f, 4950f };
            float[] offsets = { 0f, 0.31f };
            float[] periods = { 0.62f, 0.83f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float v = 0f;
                for (int c = 0; c < carriers.Length; c++)
                {
                    float lt = Mathf.Repeat(t + offsets[c], periods[c]);
                    if (lt > 0.16f) continue;
                    // Her ötüş 4 kısa darbe
                    float pulse = Mathf.Repeat(lt, 0.04f) / 0.04f;
                    float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(pulse * 1.6f));
                    v += Mathf.Sin(2f * Mathf.PI * carriers[c] * t) * env * (c == 0 ? 1f : 0.6f);
                }
                d[i] = v * 0.08f;
            }
            SmoothLoopEdges(d);
            return Build("SFX_HW_Crickets", d);
        }

        /// <summary>
        /// Uzaktan gelen ezan: uzun tutulan, süslemeli (vibratolu, kayan) bir ses çizgisi; uzaklık için yumuşatılır ve
        /// saray duvarlarına çarpıp yankılanır. Çok kısık çalınır; altyazı ne olduğunu söyler.
        /// </summary>
        private static AudioClip MakeDistantCall()
        {
            // (yarım ton, süre sn) — Hicaz'a yakın bir dizi: alçaktan başlayıp yükselen, uzun tutulan bir cümle
            float[,] notes =
            {
                { 0f, 1.1f }, { 1f, 0.5f }, { 4f, 1.4f }, { 5f, 0.5f }, { 4f, 0.6f }, { 1f, 0.7f }, { 0f, 1.5f },
                { -1f, 0.4f }, { 4f, 0.8f }, { 7f, 1.6f }, { 5f, 0.6f }, { 4f, 0.7f }, { 1f, 0.6f }, { 0f, 2.0f }
            };
            int count = notes.GetLength(0);
            float total = 0f;
            for (int k = 0; k < count; k++) total += notes[k, 1];
            float tail = 1.6f;
            int n = Mathf.FloorToInt(Rate * (total + tail));
            float[] dry = new float[n];

            const float baseHz = 196f;
            float phase = 0f;
            float t0 = 0f;
            float prevSemi = notes[0, 0];
            for (int k = 0; k < count; k++)
            {
                float semi = notes[k, 0];
                float len = notes[k, 1];
                int s0 = Mathf.FloorToInt(t0 * Rate);
                int s1 = Mathf.Min(n, Mathf.FloorToInt((t0 + len) * Rate));
                for (int i = s0; i < s1; i++)
                {
                    float lt = (float)(i - s0) / Rate;
                    float u = lt / len;
                    float glide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(lt / 0.12f));
                    float cur = Mathf.Lerp(prevSemi, semi, glide);
                    float vib = Mathf.Sin(2f * Mathf.PI * 5.2f * (t0 + lt)) * 0.18f * Mathf.Clamp01(lt / 0.35f);
                    float f = baseHz * Mathf.Pow(2f, (cur + vib) / 12f);
                    phase += 2f * Mathf.PI * f / Rate;
                    // Sesli harf "a"ya benzer tını: alt harmonikler güçlü
                    float v = Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 2f) * 0.35f + Mathf.Sin(phase * 3f) * 0.32f
                              + Mathf.Sin(phase * 4f) * 0.12f + Mathf.Sin(phase * 5f) * 0.06f;
                    float env = Mathf.Min(1f, lt / 0.06f) * (k == count - 1 ? (1f - u) : 1f);
                    dry[i] = v * env;
                }
                // Cümle aralarında kısa nefes boşluğu
                if (k == 6) t0 += 0.45f;
                t0 += len;
                prevSemi = semi;
            }

            // Uzaklık: iki kat düşük geçiren; yankı: duvarlardan dönen gecikmeli kopyalar
            float[] d = new float[n];
            float lp1 = 0f, lp2 = 0f;
            int e1 = Mathf.FloorToInt(0.21f * Rate);
            int e2 = Mathf.FloorToInt(0.47f * Rate);
            int e3 = Mathf.FloorToInt(0.83f * Rate);
            for (int i = 0; i < n; i++)
            {
                float x = dry[i];
                if (i >= e1) x += dry[i - e1] * 0.38f;
                if (i >= e2) x += dry[i - e2] * 0.24f;
                if (i >= e3) x += dry[i - e3] * 0.14f;
                lp1 += 0.12f * (x - lp1);
                lp2 += 0.12f * (lp1 - lp2);
                d[i] = lp2 * 0.32f;
            }
            SmoothLoopEdges(d);
            return Build("SFX_HW_DistantCall", d);
        }
    }
}
