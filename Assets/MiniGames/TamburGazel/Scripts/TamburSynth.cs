using UnityEngine;

namespace MiniGames.TamburGazel
{
    /// <summary>
    /// Ses dosyası kullanmadan tambur benzeri telli çalgı tonları üretir (Karplus-Strong tel sentezi).
    /// Dizi: Re hicaz / hüzzam hissi veren Re - Mib - Fa# - Sol - La - Sib - Do# - Re'.
    /// </summary>
    public static class TamburSynth
    {
        public const int SampleRate = 44100;

        public static readonly float[] ScaleFrequencies =
        {
            293.66f, // Re
            311.13f, // Mib
            369.99f, // Fa#
            392.00f, // Sol
            440.00f, // La
            466.16f, // Sib
            554.37f, // Do#
            587.33f  // Re'
        };

        public static int DegreeCount => ScaleFrequencies.Length;

        private static AudioClip[] _plucks;
        private static AudioClip _mutedTick;
        private static AudioClip _drone;

        public static AudioClip GetPluck(int degree)
        {
            if (_plucks == null || _plucks.Length != ScaleFrequencies.Length)
            {
                _plucks = new AudioClip[ScaleFrequencies.Length];
            }

            degree = Mathf.Clamp(degree, 0, ScaleFrequencies.Length - 1);
            if (_plucks[degree] == null)
            {
                _plucks[degree] = CreatePluckClip("Tambur_Pluck_" + degree, ScaleFrequencies[degree], 1.6f, 101 + degree * 7);
            }
            return _plucks[degree];
        }

        /// <summary>Iskalama / boşa basma: boğuk, perdesiz tel tıkırtısı.</summary>
        public static AudioClip GetMutedTick()
        {
            if (_mutedTick == null)
            {
                _mutedTick = CreateMutedTickClip("Tambur_MutedTick", 0.07f);
            }
            return _mutedTick;
        }

        /// <summary>Arka plan dem sesi (pes Re + La). 2 sn'lik kusursuz döngü.</summary>
        public static AudioClip GetDrone()
        {
            if (_drone == null)
            {
                _drone = CreateDroneClip("Tambur_Drone", 2f);
            }
            return _drone;
        }

        /// <summary>Tüm klipleri önceden üretir (ilk vuruşta takılma olmasın).</summary>
        public static void Prewarm()
        {
            for (int i = 0; i < ScaleFrequencies.Length; i++)
            {
                GetPluck(i);
            }
            GetMutedTick();
            GetDrone();
        }

        private static AudioClip CreatePluckClip(string name, float freq, float duration, int seed)
        {
            int samples = Mathf.Max(1, Mathf.FloorToInt(SampleRate * duration));
            float[] data = new float[samples];

            int period = Mathf.Max(2, Mathf.RoundToInt(SampleRate / freq));
            float[] ring = new float[period];
            System.Random rng = new System.Random(seed);

            // Mızrap darbesi: gürültü + hafif yumuşatma (çok sert olmasın)
            float prev = 0f;
            for (int i = 0; i < period; i++)
            {
                float n = (float)rng.NextDouble() * 2f - 1f;
                prev = Mathf.Lerp(prev, n, 0.7f);
                ring[i] = prev;
            }

            // Tamburun uzun, metalik çınlaması için yüksek sönüm katsayısı
            const float decay = 0.9965f;
            int idx = 0;
            float peak = 0.0001f;

            for (int i = 0; i < samples; i++)
            {
                int next = idx + 1;
                if (next >= period) next = 0;

                float s = ring[idx];
                ring[idx] = 0.5f * (ring[idx] + ring[next]) * decay;
                idx = next;

                float time = (float)i / SampleRate;
                // Gövde rezonansı: temel frekansta hafif sinüs, yavaş sönümlü
                float body = Mathf.Sin(2f * Mathf.PI * freq * time) * 0.22f * Mathf.Exp(-time * 2.6f);
                // Metalik tel parıltısı: 2. harmonik, hızlı sönümlü
                float shimmer = Mathf.Sin(2f * Mathf.PI * freq * 2.003f * time) * 0.10f * Mathf.Exp(-time * 7f);

                float v = s + body + shimmer;

                // Başta tık olmasın, sonda kesik olmasın
                float attack = Mathf.Clamp01(i / 40f);
                float tail = Mathf.Clamp01((samples - i) / (SampleRate * 0.12f));
                v *= attack * tail;

                data[i] = v;
                float a = Mathf.Abs(v);
                if (a > peak) peak = a;
            }

            float norm = 0.75f / peak;
            for (int i = 0; i < samples; i++)
            {
                data[i] *= norm;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateMutedTickClip(string name, float duration)
        {
            int samples = Mathf.Max(1, Mathf.FloorToInt(SampleRate * duration));
            float[] data = new float[samples];
            System.Random rng = new System.Random(5);
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float time = (float)i / SampleRate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.12f * (raw - lp);
                float thump = Mathf.Sin(2f * Mathf.PI * 140f * time) * 0.6f;
                data[i] = (lp * 1.6f + thump) * Mathf.Exp(-t * 9f) * 0.5f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDroneClip(string name, float loopSeconds)
        {
            // Tüm frekanslar loopSeconds içinde tam sayıda periyot tamamlar -> dikişsiz döngü.
            // 147 Hz ~ pes Re, 147.5 Hz hafif dalgalanma (0.5 Hz), 220.5 Hz ~ La, 294 Hz ~ Re oktav.
            int samples = Mathf.Max(1, Mathf.FloorToInt(SampleRate * loopSeconds));
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float time = (float)i / SampleRate;
                float v = Mathf.Sin(2f * Mathf.PI * 147f * time) * 0.40f
                        + Mathf.Sin(2f * Mathf.PI * 147.5f * time) * 0.30f
                        + Mathf.Sin(2f * Mathf.PI * 220.5f * time) * 0.18f
                        + Mathf.Sin(2f * Mathf.PI * 294f * time) * 0.10f;
                data[i] = v * 0.45f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
