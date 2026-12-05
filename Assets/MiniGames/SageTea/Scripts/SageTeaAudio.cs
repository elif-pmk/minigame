using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.SageTea
{
    /// <summary>
    /// Adaçayı mini oyununun prosedürel sesleri (dosya yok, hepsi çalışma zamanında üretilir ve önbelleğe alınır):
    /// kuru yaprak hışırtısı, köz yelleme, köz çıtırtısı (döngü), kaynama (döngü), dökme (döngü),
    /// fincan tıngırtısı, suya düşen yaprak, yudum.
    /// </summary>
    public static class SageTeaAudio
    {
        private const int Rate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip Rustle => Get("rustle", () => MakeRustle(0.55f));
        public static AudioClip FanPuff => Get("fan", () => MakeFanPuff(0.38f));
        public static AudioClip CrackleLoop => Get("crackle", () => MakeCrackle(4f));
        public static AudioClip SimmerLoop => Get("simmer", () => MakeSimmer(3f));
        public static AudioClip PourLoop => Get("pour", () => MakePour(2f));
        public static AudioClip Clink => Get("clink", () => MakeClink(0.45f));
        public static AudioClip Plop => Get("plop", () => MakePlop(0.28f));
        public static AudioClip Sip => Get("sip", () => MakeSip(0.42f));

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

        /// <summary>Döngüde tık sesi olmasın: baş ve son ~25 ms yumuşakça açılır / söner (gürültü tabanlı döngülerde duyulmaz).</summary>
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

        private static AudioClip MakeRustle(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(5);
            float hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float raw = (float)r.NextDouble() * 2f - 1f;
                hp = 0.82f * (hp + raw - prev);   // yüksek geçiren: kuru, ince hışırtı
                prev = raw;
                float grain = r.NextDouble() < 0.06 ? 1f : 0.35f;
                float env = Mathf.Sin(Mathf.PI * t) * (0.6f + 0.4f * Mathf.Sin(t * 37f));
                d[i] = hp * grain * env * 0.32f;
            }
            return Build("SFX_SageRustle", d);
        }

        private static AudioClip MakeFanPuff(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(11);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float raw = (float)r.NextDouble() * 2f - 1f;
                lp += 0.06f * (raw - lp);
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 1.6f);
                d[i] = lp * env * 1.6f;
            }
            return Build("SFX_FanPuff", d);
        }

        private static AudioClip MakeCrackle(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(23);
            float lp = 0f;
            // Alçak köz uğultusu
            for (int i = 0; i < n; i++)
            {
                float raw = (float)r.NextDouble() * 2f - 1f;
                lp += 0.015f * (raw - lp);
                d[i] = lp * 0.5f;
            }
            // Rastgele çıtırtılar
            int pops = Mathf.FloorToInt(dur * 9f);
            for (int p = 0; p < pops; p++)
            {
                int start = r.Next(0, n - 2000);
                float amp = 0.12f + (float)r.NextDouble() * 0.3f;
                int len = 200 + r.Next(0, 900);
                for (int k = 0; k < len && start + k < n; k++)
                {
                    float e = Mathf.Exp(-k / (len * 0.18f));
                    d[start + k] += ((float)r.NextDouble() * 2f - 1f) * amp * e;
                }
            }
            SmoothLoopEdges(d);
            return Build("SFX_EmberCrackle", d);
        }

        private static AudioClip MakeSimmer(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(31);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float raw = (float)r.NextDouble() * 2f - 1f;
                lp += 0.05f * (raw - lp);
                d[i] = lp * 0.35f;
            }
            // Fokurtu: kısa, yükselen sinüs kabarcıkları
            int bubbles = Mathf.FloorToInt(dur * 14f);
            for (int b = 0; b < bubbles; b++)
            {
                int start = r.Next(0, n - 3000);
                float f0 = 260f + (float)r.NextDouble() * 380f;
                int len = 900 + r.Next(0, 1400);
                float amp = 0.07f + (float)r.NextDouble() * 0.10f;
                float phase = 0f;
                for (int k = 0; k < len && start + k < n; k++)
                {
                    float u = (float)k / len;
                    float f = f0 * (1f + u * 0.9f);
                    phase += 2f * Mathf.PI * f / Rate;
                    d[start + k] += Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * u) * amp;
                }
            }
            SmoothLoopEdges(d);
            return Build("SFX_Simmer", d);
        }

        private static AudioClip MakePour(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(47);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float raw = (float)r.NextDouble() * 2f - 1f;
                lp1 += 0.25f * (raw - lp1);
                lp2 += 0.04f * (lp1 - lp2);
                float band = lp1 - lp2;  // bant geçiren: su şırıltısı
                float gurgle = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 7.5f * t + Mathf.Sin(2f * Mathf.PI * 1.3f * t) * 2f);
                d[i] = band * gurgle * 0.9f;
            }
            SmoothLoopEdges(d);
            return Build("SFX_Pour", d);
        }

        private static AudioClip MakeClink(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            float[] f = { 2150f, 3320f, 5070f };
            float[] a = { 0.5f, 0.3f, 0.15f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float v = 0f;
                for (int k = 0; k < f.Length; k++)
                {
                    v += Mathf.Sin(2f * Mathf.PI * f[k] * t) * a[k] * Mathf.Exp(-t * (9f + k * 6f));
                }
                d[i] = v * 0.45f;
            }
            return Build("SFX_Clink", d);
        }

        private static AudioClip MakePlop(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float f = Mathf.Lerp(520f, 170f, Mathf.Sqrt(u));
                phase += 2f * Mathf.PI * f / Rate;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-u * 7f) * 0.5f;
            }
            return Build("SFX_Plop", d);
        }

        private static AudioClip MakeSip(float dur)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(59);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float raw = (float)r.NextDouble() * 2f - 1f;
                lp += Mathf.Lerp(0.30f, 0.08f, u) * (raw - lp);
                float env = u < 0.6f ? Mathf.Sin(Mathf.PI * u / 0.6f) : 0f;
                float gulp = u > 0.68f ? Mathf.Sin(2f * Mathf.PI * 140f * (u - 0.68f) * dur) * Mathf.Exp(-(u - 0.68f) * 18f) : 0f;
                d[i] = lp * env * 0.55f + gulp * 0.35f;
            }
            return Build("SFX_Sip", d);
        }
    }
}
