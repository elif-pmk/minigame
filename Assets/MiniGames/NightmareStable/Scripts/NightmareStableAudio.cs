using UnityEngine;

namespace MiniGames.NightmareStable
{
    /// <summary>
    /// Kabus ahırının prosedürel sesleri (hiçbir ses dosyası gerekmez): sürekli alçak uğultu (dem),
    /// boğuk nefes nabzı, yaratığın tiz çığlığı, kısa tıslama ve atın yere yığılma gümbürtüsü.
    /// </summary>
    public static class NightmareStableAudio
    {
        private const int SampleRate = 44100;

        /// <summary>Kusursuz döngü yapan alçak uğultu (8 sn). Frekanslar döngü süresine tam bölünür.</summary>
        public static AudioClip CreateDrone()
        {
            const float duration = 8f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(91);
            float lp1 = 0f;
            float lp2 = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                // 8 sn içinde tam devir yapan frekanslar: 41.25, 55.125, 61.875 Hz (x8 = tam sayı).
                float tone = Mathf.Sin(2f * Mathf.PI * 41.25f * t) * 0.42f
                           + Mathf.Sin(2f * Mathf.PI * 55.125f * t) * 0.22f
                           + Mathf.Sin(2f * Mathf.PI * 61.875f * t) * 0.16f;
                // Yavaş nabız (döngüde 2 tam devir).
                float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 2f * u);

                // Alçak geçirgen gürültü; döngü sınırında sönümlenir (sin^2 pencere) — tıkırtı olmaz.
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp1 += 0.02f * (raw - lp1);
                lp2 += 0.02f * (lp1 - lp2);
                float win = Mathf.Sin(Mathf.PI * u);
                float noise = lp2 * 3.2f * win * win;

                data[i] = (tone * swell + noise) * 0.38f;
            }

            AudioClip clip = AudioClip.Create("NS_Drone", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Boğuk nefes: içe çekiş + dışa veriş, alçak frekanslı gürültü nabzı (≈2.6 sn, döngüye uygun).</summary>
        public static AudioClip CreateBreath(int seed)
        {
            const float duration = 2.6f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(seed);
            float lp1 = 0f;
            float lp2 = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env;
                float cutoff;
                if (t < 0.95f)
                {
                    float u = t / 0.95f;
                    env = Mathf.Sin(Mathf.PI * u) * 0.65f;
                    cutoff = Mathf.Lerp(0.018f, 0.045f, u);
                }
                else if (t < 1.15f)
                {
                    env = 0f;
                    cutoff = 0.03f;
                }
                else if (t < 2.45f)
                {
                    float u = (t - 1.15f) / 1.3f;
                    env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f));
                    cutoff = Mathf.Lerp(0.05f, 0.015f, u);
                }
                else
                {
                    env = 0f;
                    cutoff = 0.02f;
                }

                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp1 += cutoff * (raw - lp1);
                lp2 += cutoff * (lp1 - lp2);
                float rumble = Mathf.Sin(2f * Mathf.PI * 58f * t) * 0.12f;
                data[i] = (lp2 * 6f + rumble) * env * 0.8f;
            }

            AudioClip clip = AudioClip.Create("NS_Breath_" + seed, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Tiz, insan sesine benzeyen ama bozuk çığlık (≈0.75 sn).</summary>
        public static AudioClip CreateShriek()
        {
            const float duration = 0.75f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(13);
            float phase1 = 0f;
            float phase2 = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float env = Mathf.Min(1f, u * 25f) * Mathf.Pow(1f - u, 1.4f);
                float vib = Mathf.Sin(2f * Mathf.PI * 31f * t) * 140f;
                float f1 = Mathf.Lerp(1750f, 2900f, Mathf.Sqrt(u)) + vib;
                float f2 = f1 * 1.497f + Mathf.Sin(2f * Mathf.PI * 47f * t) * 90f;
                phase1 += 2f * Mathf.PI * f1 / SampleRate;
                phase2 += 2f * Mathf.PI * f2 / SampleRate;
                float wave = Mathf.Sin(phase1) * 0.5f + Mathf.Sin(phase2) * 0.25f
                           + Mathf.Sign(Mathf.Sin(phase1 * 0.5f)) * 0.08f;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * 0.22f;
                data[i] = (wave + noise) * env * 0.55f;
            }

            AudioClip clip = AudioClip.Create("NS_Shriek", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Kısa, boğazdan tıslama (isabet aldığında ama henüz kaçmadığında).</summary>
        public static AudioClip CreateHiss()
        {
            const float duration = 0.45f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(29);
            float lp = 0f;
            float prev = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float env = Mathf.Min(1f, u * 18f) * (1f - u) * (1f - u);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.35f * (raw - lp);
                float hp = lp - prev;   // tiz bileşen
                prev = lp;
                float growl = Mathf.Sin(2f * Mathf.PI * (95f + 30f * Mathf.Sin(2f * Mathf.PI * 9f * t)) * t) * 0.25f;
                data[i] = (hp * 2.2f + lp * 0.35f + growl) * env * 0.6f;
            }

            AudioClip clip = AudioClip.Create("NS_Hiss", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Ağır gövdenin yere yığılması: alçak gümbürtü + saman hışırtısı.</summary>
        public static AudioClip CreateCollapse()
        {
            const float duration = 1.4f;
            int samples = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(7);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float hitT = t - 0.15f;
                float v = 0f;
                if (hitT >= 0f)
                {
                    float env = Mathf.Exp(-hitT * 4.5f);
                    float f = Mathf.Lerp(70f, 38f, Mathf.Clamp01(hitT * 1.5f));
                    phase += 2f * Mathf.PI * f / SampleRate;
                    v += Mathf.Sin(phase) * env * 0.9f;
                }
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.08f * (raw - lp);
                float rustle = lp * Mathf.Exp(-Mathf.Abs(t - 0.25f) * 5f) * 1.4f;
                data[i] = (v + rustle) * 0.7f;
            }

            AudioClip clip = AudioClip.Create("NS_Collapse", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
