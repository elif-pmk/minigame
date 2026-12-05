using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.PrinceRoom
{
    /// <summary>
    /// Şehzadenin Odası için prosedürel sesler (ses dosyası yok): pencereden gece böcekleri, kandil cızırtısı,
    /// kapı gıcırtısı + mandal, yorgan hışırtısı, tahta oyuncak tıkırtısı.
    /// </summary>
    public class PrinceRoomAudio
    {
        private const int SampleRate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        private AudioSource _crickets;
        private AudioSource _crackle;
        private AudioSource _oneShot2D;
        private float _crackleBase = 0.22f;

        /// <summary>Döngüdeki ortam seslerini kurar. windowPos: böceklerin geldiği pencere, lampPos: kandil.</summary>
        public void Build(Transform parent, Vector3 windowPos, Vector3 lampPos)
        {
            _crickets = CreateSource("AMB_NightCrickets", parent, windowPos, 0.75f, 2.5f, 16f);
            _crickets.clip = GetClip("crickets");
            _crickets.loop = true;
            _crickets.volume = 0.32f;
            _crickets.Play();

            _crackle = CreateSource("AMB_LampCrackle", parent, lampPos, 0.85f, 1.2f, 8f);
            _crackle.clip = GetClip("crackle");
            _crackle.loop = true;
            _crackle.volume = _crackleBase;
            _crackle.Play();

            _oneShot2D = CreateSource("SFX_OneShot", parent, Vector3.zero, 0f, 1f, 10f);
        }

        /// <summary>Kandil cızırtısını kısar (0..1 çarpan).</summary>
        public void SetCrackleLevel(float k)
        {
            if (_crackle != null) _crackle.volume = _crackleBase * Mathf.Clamp01(k);
        }

        public void SetCricketsVolume(float v)
        {
            if (_crickets != null) _crickets.volume = v;
        }

        public void Play(string key, float volume = 1f)
        {
            if (_oneShot2D == null) return;
            AudioClip clip = GetClip(key);
            if (clip != null) _oneShot2D.PlayOneShot(clip, volume);
        }

        public void PlayAt(string key, Vector3 position, float volume = 1f)
        {
            AudioClip clip = GetClip(key);
            if (clip != null) AudioSource.PlayClipAtPoint(clip, position, volume);
        }

        private static AudioSource CreateSource(string name, Transform parent, Vector3 pos, float spatial, float minD, float maxD)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = spatial;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minD;
            src.maxDistance = maxD;
            src.dopplerLevel = 0f;
            return src;
        }

        // ------------------------------------------------------------------
        // Klipler
        // ------------------------------------------------------------------
        public static AudioClip GetClip(string key)
        {
            if (Cache.TryGetValue(key, out AudioClip cached) && cached != null) return cached;

            AudioClip clip = null;
            switch (key)
            {
                case "crickets": clip = CreateCricketsClip("AMB_Crickets", 6f); break;
                case "crackle": clip = CreateCrackleClip("AMB_Crackle", 4f); break;
                case "door_creak": clip = CreateCreakClip("SFX_DoorCreak", 1.9f); break;
                case "door_latch": clip = CreateKnockClip("SFX_DoorLatch", 0.22f, 140f, 0.9f); break;
                case "rustle": clip = CreateRustleClip("SFX_QuiltRustle", 1.4f); break;
                case "wood_toy": clip = CreateKnockClip("SFX_WoodToy", 0.5f, 520f, 0.55f); break;
                case "breath": clip = CreateBreathClip("SFX_SleepyBreath", 2.6f); break;
            }

            if (clip != null) Cache[key] = clip;
            return clip;
        }

        /// <summary>Uzakta birkaç cırcır böceği: ~4.4 kHz taşıyıcı, farklı hızlarda darbeli cırlama, ara ara susma.</summary>
        private static AudioClip CreateCricketsClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            float[] freq = { 4380f, 4720f, 3960f };
            float[] rate = { 2.6f, 3.4f, 1.9f };       // cırlama grubu / sn
            float[] gain = { 0.30f, 0.18f, 0.12f };
            System.Random rng = new System.Random(7);
            for (int c = 0; c < freq.Length; c++)
            {
                float phaseOff = (float)rng.NextDouble();
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / SampleRate;
                    // grup içinde 3 hızlı darbe
                    float g = (t * rate[c] + phaseOff) % 1f;
                    float env = 0f;
                    if (g < 0.24f)
                    {
                        float p = (g / 0.24f) * 3f;
                        float within = p - Mathf.Floor(p);
                        env = Mathf.Sin(Mathf.PI * within);
                    }
                    // döngü sınırında yumuşak olsun diye bütün klip boyunca yavaş nefes
                    float swell = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * (t / duration) * (c + 1));
                    data[i] += Mathf.Sin(2f * Mathf.PI * freq[c] * t) * env * gain[c] * swell;
                }
            }
            // hafif gece uğultusu
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.02f;
                data[i] += lp * 0.25f;
            }
            return Make(name, data);
        }

        /// <summary>Kandil fitili: seyrek kısa çıtırtılar + çok kısık hışırtı.</summary>
        private static AudioClip CreateCrackleClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(19);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.08f;
                data[i] = lp * 0.12f;
            }
            int pops = Mathf.FloorToInt(duration * 6f);
            for (int k = 0; k < pops; k++)
            {
                int start = rng.Next(0, n - 2000);
                int len = rng.Next(150, 900);
                float amp = 0.25f + (float)rng.NextDouble() * 0.45f;
                for (int j = 0; j < len; j++)
                {
                    float e = Mathf.Exp(-6f * j / len);
                    data[start + j] += (float)(rng.NextDouble() * 2.0 - 1.0) * amp * e;
                }
            }
            return Make(name, data);
        }

        /// <summary>Ahşap kapı gıcırtısı: yavaşça değişen perdeli, sürtünmeli (darbeli) testere dalgası.</summary>
        private static AudioClip CreateCreakClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(3);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float f = 210f + 140f * Mathf.Sin(u * Mathf.PI * 1.3f) + 25f * Mathf.Sin(t * 37f);
                phase += f / SampleRate;
                float saw = (phase % 1f) * 2f - 1f;
                float stick = 0.55f + 0.45f * Mathf.Sin(t * 2f * Mathf.PI * 23f);   // takılıp kayma
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u)) * (0.7f + 0.3f * (float)rng.NextDouble());
                data[i] = saw * stick * env * 0.22f;
            }
            return Make(name, data);
        }

        /// <summary>Kısa tok vuruş (mandal, tahta oyuncak). Birkaç sönümlü sinüs + gürültü başlangıcı.</summary>
        private static AudioClip CreateKnockClip(string name, float duration, float baseFreq, float gainAll)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(11);
            int hits = baseFreq > 300f ? 3 : 1;
            for (int h = 0; h < hits; h++)
            {
                int offset = Mathf.FloorToInt(SampleRate * h * 0.12f);
                float g = 1f - h * 0.28f;
                for (int i = offset; i < n; i++)
                {
                    float t = (float)(i - offset) / SampleRate;
                    float e = Mathf.Exp(-t * 38f);
                    float v = Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.6f
                              + Mathf.Sin(2f * Mathf.PI * baseFreq * 2.7f * t) * 0.25f;
                    if (t < 0.006f) v += (float)(rng.NextDouble() * 2.0 - 1.0) * 0.6f;
                    data[i] += v * e * g * gainAll * 0.5f;
                }
            }
            return Make(name, data);
        }

        /// <summary>Yorgan hışırtısı: alçak geçirgen gürültü, iki dalga hâlinde.</summary>
        private static AudioClip CreateRustleClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(23);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.35f;
                lp2 += (lp - lp2) * 0.35f;
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.6f)), 2f) * 0.8f
                            + Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01((u - 0.45f) * 1.8f)), 2f) * 0.6f;
                data[i] = (lp - lp2 * 0.5f) * env * 0.5f;
            }
            return Make(name, data);
        }

        /// <summary>Uykulu, yavaş bir nefes (iç çekiş).</summary>
        private static AudioClip CreateBreathClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(31);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.06f;
                // içeri (kısa) + dışarı (uzun) nefes
                float env = u < 0.35f ? Mathf.Sin(Mathf.PI * u / 0.35f) * 0.6f
                                      : Mathf.Sin(Mathf.PI * (u - 0.35f) / 0.65f);
                data[i] = lp * env * 0.55f;
            }
            return Make(name, data);
        }

        private static AudioClip Make(string name, float[] data)
        {
            // döngü kırpılmasın diye uçlarda çok kısa yumuşatma
            int ramp = Mathf.Min(256, data.Length / 4);
            for (int i = 0; i < ramp; i++)
            {
                float k = (float)i / ramp;
                data[i] *= k;
                data[data.Length - 1 - i] *= k;
            }
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
