using UnityEngine;

namespace MiniGames.NightmarePalace
{
    /// <summary>
    /// Kâbusun tüm prosedürel sesleri: sürekli alçak uğultu, mesafeye göre hızlanan kalp atışı,
    /// çıplak ayak "şap" tıkları, çocuk iniltisi, ağabeyin boğuk mırıltısı, koza yırtılması,
    /// kurtarma ve yakalanma sesleri. 2D kaynaklar bu bileşende; 3D kaynaklar sahibine eklenir.
    /// </summary>
    public class NightmarePalaceAudio : MonoBehaviour
    {
        private const int SampleRate = 44100;

        private static AudioClip[] _slapClips;
        private static AudioClip _whimperClip;
        private static AudioClip _murmurClip;

        private AudioSource _drone;
        private AudioSource _heart;
        private AudioSource _ui;
        private AudioClip _heartClip;
        private AudioClip _rescueClip;
        private AudioClip _ripClip;
        private AudioClip _caughtClip;
        private AudioClip _stingClip;
        private float _heartTimer;
        private float _droneTarget = 0.3f;

        public void Build()
        {
            _drone = Add2DSource(true, 0f);
            _drone.clip = CreateDroneClip();
            _drone.Play();

            _heart = Add2DSource(false, 1f);
            _ui = Add2DSource(false, 0.85f);

            _heartClip = CreateHeartbeatClip();
            _rescueClip = CreateRescueClip();
            _ripClip = CreateRipClip();
            _caughtClip = CreateCaughtClip();
            _stingClip = CreateStingClip();
        }

        private AudioSource Add2DSource(bool loop, float volume)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.volume = volume;
            return s;
        }

        /// <summary>Verilen nesneye 3D (konumlu) ses kaynağı ekler.</summary>
        public static AudioSource Add3DSource(GameObject go, float minDistance, float maxDistance, float volume)
        {
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            s.dopplerLevel = 0f;
            s.volume = volume;
            return s;
        }

        // ------------------------------------------------------------------
        // Çalma
        // ------------------------------------------------------------------

        public void SetDroneLevel(float volume)
        {
            _droneTarget = volume;
        }

        /// <summary>threat01: 0 = yaratık uzak, 1 = dibinde. Kalp atışının sıklığını ve gücünü ayarlar.</summary>
        public void Tick(float threat01, float dt)
        {
            if (_drone != null)
            {
                _drone.volume = Mathf.MoveTowards(_drone.volume, _droneTarget, dt * 0.25f);
            }

            if (_heart == null) return;
            if (threat01 <= 0.05f)
            {
                _heartTimer = Mathf.Min(_heartTimer, 0.4f);
                return;
            }

            _heartTimer -= dt;
            if (_heartTimer <= 0f)
            {
                _heartTimer = Mathf.Lerp(1.2f, 0.36f, threat01);
                _heart.pitch = Mathf.Lerp(0.92f, 1.12f, threat01);
                _heart.PlayOneShot(_heartClip, Mathf.Lerp(0.2f, 1f, threat01));
            }
        }

        public void PlayRescue()
        {
            if (_ui != null) _ui.PlayOneShot(_rescueClip, 0.8f);
        }

        public void PlayRip()
        {
            if (_ui != null) _ui.PlayOneShot(_ripClip, 0.9f);
        }

        public void PlayCaught()
        {
            if (_ui != null) _ui.PlayOneShot(_caughtClip, 1f);
        }

        public void PlaySting()
        {
            if (_ui != null) _ui.PlayOneShot(_stingClip, 0.55f);
        }

        // ------------------------------------------------------------------
        // Paylaşılan klipler (yaratık / çocuk)
        // ------------------------------------------------------------------

        public static AudioClip SlapClip(int variant)
        {
            if (_slapClips == null)
            {
                _slapClips = new AudioClip[3];
                for (int i = 0; i < _slapClips.Length; i++)
                {
                    _slapClips[i] = CreateSlapClip(i);
                }
            }
            return _slapClips[Mathf.Abs(variant) % _slapClips.Length];
        }

        public static AudioClip WhimperClip
        {
            get
            {
                if (_whimperClip == null) _whimperClip = CreateWhimperClip();
                return _whimperClip;
            }
        }

        public static AudioClip MurmurClip
        {
            get
            {
                if (_murmurClip == null) _murmurClip = CreateMurmurClip();
                return _murmurClip;
            }
        }

        // ------------------------------------------------------------------
        // Klip üreticileri
        // ------------------------------------------------------------------

        private static AudioClip MakeClip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>8 sn'lik dikişsiz döngü: tam sayı periyotlu alçak sinüsler (vuru yapan çift) + çok hafif nefes gürültüsü.</summary>
        private static AudioClip CreateDroneClip()
        {
            const float len = 8f;
            int n = Mathf.FloorToInt(SampleRate * len);
            float[] data = new float[n];
            // Hepsi 8 sn içinde tam sayı periyot: f * 8 tam sayı.
            float[] freqs = { 43.75f, 44.0f, 65.625f, 87.5f, 131.25f };
            float[] amps = { 0.32f, 0.28f, 0.16f, 0.10f, 0.05f };
            System.Random rng = new System.Random(11);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float v = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    v += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * amps[k];
                }
                float swell = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / len);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.015f * (raw - lp);
                // Gürültü uçlarda sönümlenir ki döngü dikişi duyulmasın.
                float edge = Mathf.Clamp01(Mathf.Min(t, len - t) / 0.5f);
                data[i] = (v * swell + lp * 0.6f * edge) * 0.55f;
            }
            return MakeClip("NP_Drone", data);
        }

        /// <summary>"Lub-dub": iki alçak, hızlı sönen darbe.</summary>
        private static AudioClip CreateHeartbeatClip()
        {
            int n = Mathf.FloorToInt(SampleRate * 0.5f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float v = Beat(t, 0f, 58f, 38f, 1f) + Beat(t, 0.2f, 66f, 44f, 0.7f);
                data[i] = v * 0.9f;
            }
            return MakeClip("NP_Heartbeat", data);
        }

        private static float Beat(float t, float t0, float f0, float f1, float amp)
        {
            float lt = t - t0;
            if (lt < 0f || lt > 0.28f) return 0f;
            float attack = Mathf.Clamp01(lt / 0.006f);
            float env = Mathf.Exp(-lt * 16f) * attack;
            float f = Mathf.Lerp(f0, f1, lt / 0.28f);
            return Mathf.Sin(2f * Mathf.PI * f * lt) * env * amp;
        }

        /// <summary>Çıplak ayak "şap": kısa, parlak gürültü patlaması + etli alçak darbe.</summary>
        private static AudioClip CreateSlapClip(int variant)
        {
            int n = Mathf.FloorToInt(SampleRate * 0.16f);
            float[] data = new float[n];
            System.Random rng = new System.Random(101 + variant * 37);
            float lp = 0f;
            float body = 150f + variant * 22f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.35f * (raw - lp);
                float hp = raw - lp; // parlak kısım
                float crack = hp * Mathf.Exp(-t * 70f) * 0.9f;
                float flesh = Mathf.Sin(2f * Mathf.PI * body * t) * Mathf.Exp(-t * 32f) * 0.55f;
                float tail = lp * Mathf.Exp(-t * 25f) * 0.25f;
                data[i] = (crack + flesh + tail) * 0.8f;
            }
            return MakeClip("NP_Slap_" + variant, data);
        }

        /// <summary>Çocuk iniltisi: iki kısa, aşağı kayan hıçkırık + nefes.</summary>
        private static AudioClip CreateWhimperClip()
        {
            const float len = 1.2f;
            int n = Mathf.FloorToInt(SampleRate * len);
            float[] data = new float[n];
            System.Random rng = new System.Random(5);
            float lp = 0f;
            float phase = 0f;
            float[] starts = { 0.05f, 0.5f };
            float[] lens = { 0.34f, 0.5f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float v = 0f;
                float freq = 0f;
                float env = 0f;
                for (int k = 0; k < 2; k++)
                {
                    float lt = t - starts[k];
                    if (lt < 0f || lt > lens[k]) continue;
                    float u = lt / lens[k];
                    env = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.4f) * (k == 0 ? 0.7f : 1f);
                    freq = Mathf.Lerp(590f, 430f, u) + Mathf.Sin(2f * Mathf.PI * 7f * lt) * 18f;
                }
                if (env > 0f)
                {
                    phase += 2f * Mathf.PI * freq / SampleRate;
                    v += (Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 2f) * 0.18f + Mathf.Sin(phase * 3f) * 0.07f) * env;
                }
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.2f * (raw - lp);
                float breath = lp * 0.12f * Mathf.Clamp01(Mathf.Sin(Mathf.PI * t / len));
                data[i] = (v + breath) * 0.4f;
            }
            return MakeClip("NP_Whimper", data);
        }

        /// <summary>Ağabeyin boğuk mırıltısı: alçak, hece hece açılıp kapanan vızıltı (kelimeler altyazıda).</summary>
        private static AudioClip CreateMurmurClip()
        {
            const float len = 2.4f;
            int n = Mathf.FloorToInt(SampleRate * len);
            float[] data = new float[n];
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float f0 = 74f + Mathf.Sin(2f * Mathf.PI * 0.6f * t) * 6f;
                phase += 2f * Mathf.PI * f0 / SampleRate;
                float vowel = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 1.3f * t);
                float v = 0f;
                for (int h = 1; h <= 8; h++)
                {
                    float w = 1f / h;
                    if (h == 3 || h == 4) w *= 1f + vowel * 1.5f;
                    if (h == 6 || h == 7) w *= 1f + (1f - vowel) * 1.2f;
                    v += Mathf.Sin(phase * h) * w;
                }
                float syll = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 3.1f * t)), 0.6f);
                float fade = Mathf.Clamp01(t / 0.1f) * Mathf.Clamp01((len - t) / 0.3f);
                lp += 0.25f * (v - lp);
                data[i] = lp * syll * fade * 0.22f;
            }
            return MakeClip("NP_Murmur", data);
        }

        /// <summary>Koza yırtılması: çıtırtılı, düzensiz gürültü.</summary>
        private static AudioClip CreateRipClip()
        {
            const float len = 0.8f;
            int n = Mathf.FloorToInt(SampleRate * len);
            float[] data = new float[n];
            System.Random rng = new System.Random(23);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                bool crackle = rng.NextDouble() < 0.12;
                lp += 0.45f * (raw - lp);
                float env = Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 3.5f);
                data[i] = (crackle ? raw : lp * 0.35f) * env * 0.6f;
            }
            return MakeClip("NP_Rip", data);
        }

        /// <summary>Kurtarma: yumuşak, sıcak iki nota (G4 -> C5) ve alt oktav.</summary>
        private static AudioClip CreateRescueClip()
        {
            const float len = 1.6f;
            int n = Mathf.FloorToInt(SampleRate * len);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float v = Note(t, 0f, 392f, 1.4f) + Note(t, 0.28f, 523.25f, 1.3f) * 0.85f + Note(t, 0f, 196f, 1.6f) * 0.35f;
                data[i] = v * 0.32f;
            }
            return MakeClip("NP_Rescue", data);
        }

        private static float Note(float t, float t0, float f, float decay)
        {
            float lt = t - t0;
            if (lt < 0f) return 0f;
            float env = Mathf.Clamp01(lt / 0.04f) * Mathf.Exp(-lt * 2.6f / decay);
            return (Mathf.Sin(2f * Mathf.PI * f * lt) + Mathf.Sin(4f * Mathf.PI * f * lt) * 0.15f) * env;
        }

        /// <summary>Yakalanma: alçak çatışık küme + kabaran gürültü.</summary>
        private static AudioClip CreateCaughtClip()
        {
            const float len = 1.8f;
            int n = Mathf.FloorToInt(SampleRate * len);
            float[] data = new float[n];
            System.Random rng = new System.Random(66);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-t * 1.6f);
                float v = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.5f
                          + Mathf.Sin(2f * Mathf.PI * 58.3f * t) * 0.4f
                          + Mathf.Sin(2f * Mathf.PI * 82.4f * t) * 0.3f
                          + Mathf.Sin(2f * Mathf.PI * 116.5f * t) * 0.2f;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.08f * (raw - lp);
                data[i] = (v * env + lp * 1.4f * Mathf.Exp(-t * 2.5f)) * 0.6f;
            }
            return MakeClip("NP_Caught", data);
        }

        /// <summary>Fark edilme: kısa, kulak tırmalayan yükselen tını.</summary>
        private static AudioClip CreateStingClip()
        {
            const float len = 0.9f;
            int n = Mathf.FloorToInt(SampleRate * len);
            float[] data = new float[n];
            float p1 = 0f;
            float p2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / len;
                float env = Mathf.Clamp01(t / 0.05f) * Mathf.Pow(1f - u, 1.5f);
                p1 += 2f * Mathf.PI * Mathf.Lerp(220f, 300f, u) / SampleRate;
                p2 += 2f * Mathf.PI * Mathf.Lerp(233f, 318f, u) / SampleRate;
                data[i] = (Mathf.Sin(p1) + Mathf.Sin(p2) * 0.8f + Mathf.Sin(p1 * 3f) * 0.15f) * env * 0.3f;
            }
            return MakeClip("NP_Sting", data);
        }
    }
}
