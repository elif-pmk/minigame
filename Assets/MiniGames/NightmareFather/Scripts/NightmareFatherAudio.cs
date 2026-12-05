using UnityEngine;

namespace MiniGames.NightmareFather
{
    /// <summary>
    /// Kâbus 3'ün prosedürel sesleri: alçak uğultu, mesafeye göre hızlanan kalp atışı, oyuncunun nefes nefese
    /// kalması, babanın ağır adımları ve boğuk sesi (3D), yakalanma vuruşu, kapıdan geçiş uğultusu.
    /// Sonda her şey susar: itirafın ardından gelen sessizlik bilinçli olarak boş bırakılır.
    /// </summary>
    public class NightmareFatherAudio : MonoBehaviour
    {
        private const int SampleRate = 44100;

        private static AudioClip _stepClip;
        private static AudioClip _murmurClip;

        private AudioSource _drone;
        private AudioSource _heart;
        private AudioSource _breath;
        private AudioSource _ui;
        private AudioClip _heartClip;
        private AudioClip _caughtClip;
        private AudioClip _stingClip;
        private AudioClip _passClip;
        private float _heartTimer;
        private float _droneTarget = 0.3f;
        private float _breathTarget;
        private bool _silenced;

        public void Build()
        {
            _drone = Add2DSource(true, 0f);
            _drone.clip = CreateDroneClip();
            _drone.Play();

            _breath = Add2DSource(true, 0f);
            _breath.clip = CreatePantClip();
            _breath.Play();

            _heart = Add2DSource(false, 1f);
            _ui = Add2DSource(false, 0.85f);

            _heartClip = CreateHeartbeatClip();
            _caughtClip = CreateCaughtClip();
            _stingClip = CreateStingClip();
            _passClip = CreatePassClip();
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

        /// <summary>0 = nefes yerinde, 1 = tükenmiş.</summary>
        public void SetBreathless(float value01)
        {
            _breathTarget = Mathf.Clamp01(value01) * 0.55f;
        }

        /// <summary>Uğultu, kalp ve nefes dahil her şeyi yavaşça susturur.</summary>
        public void Silence()
        {
            _silenced = true;
            _droneTarget = 0f;
            _breathTarget = 0f;
        }

        public void Tick(float threat01, float dt)
        {
            if (_drone != null) _drone.volume = Mathf.MoveTowards(_drone.volume, _droneTarget, dt * 0.25f);
            if (_breath != null) _breath.volume = Mathf.MoveTowards(_breath.volume, _breathTarget, dt * 0.6f);

            if (_heart == null || _silenced) return;
            if (threat01 <= 0.05f)
            {
                _heartTimer = Mathf.Min(_heartTimer, 0.4f);
                return;
            }

            _heartTimer -= dt;
            if (_heartTimer <= 0f)
            {
                _heartTimer = Mathf.Lerp(1.2f, 0.34f, threat01);
                _heart.pitch = Mathf.Lerp(0.92f, 1.12f, threat01);
                _heart.PlayOneShot(_heartClip, Mathf.Lerp(0.2f, 1f, threat01));
            }
        }

        public void PlayCaught()
        {
            if (_ui != null) _ui.PlayOneShot(_caughtClip, 1f);
        }

        public void PlaySting()
        {
            if (_ui != null) _ui.PlayOneShot(_stingClip, 0.5f);
        }

        public void PlayPass()
        {
            if (_ui != null) _ui.PlayOneShot(_passClip, 0.7f);
        }

        // ------------------------------------------------------------------
        // Paylaşılan klipler (ruh)
        // ------------------------------------------------------------------

        public static AudioClip StepClip
        {
            get
            {
                if (_stepClip == null) _stepClip = CreateStepClip();
                return _stepClip;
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

        /// <summary>8 sn'lik dikişsiz döngü: çok alçak, ağır bir uğultu (Kabus 2'ninkinden bir ton aşağı).</summary>
        private static AudioClip CreateDroneClip()
        {
            const float len = 8f;
            int n = Mathf.FloorToInt(SampleRate * len);
            float[] data = new float[n];
            float[] freqs = { 36.75f, 37.0f, 55.125f, 73.5f, 110.25f };
            float[] amps = { 0.34f, 0.3f, 0.15f, 0.09f, 0.04f };
            System.Random rng = new System.Random(31);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float v = 0f;
                for (int k = 0; k < freqs.Length; k++) v += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * amps[k];
                float swell = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / len);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.012f * (raw - lp);
                float edge = Mathf.Clamp01(Mathf.Min(t, len - t) / 0.5f);
                data[i] = (v * swell + lp * 0.6f * edge) * 0.55f;
            }
            return MakeClip("NF_Drone", data);
        }

        /// <summary>2 sn'lik döngü: hızlı, hırıltılı nefes alıp verme (filtreli gürültü).</summary>
        private static AudioClip CreatePantClip()
        {
            const float len = 2f;
            int n = Mathf.FloorToInt(SampleRate * len);
            float[] data = new float[n];
            System.Random rng = new System.Random(77);
            float lp = 0f;
            float lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.18f * (raw - lp);
                lp2 += 0.05f * (lp - lp2);
                float band = lp - lp2;
                // 4 nefes / 2 sn; verirken daha güçlü.
                float ph = (t * 2f) % 1f;
                float env = ph < 0.4f
                    ? Mathf.Sin(Mathf.PI * ph / 0.4f) * 0.55f
                    : Mathf.Sin(Mathf.PI * (ph - 0.4f) / 0.6f) * 1f;
                data[i] = band * env * 1.6f;
            }
            return MakeClip("NF_Pant", data);
        }

        private static AudioClip CreateHeartbeatClip()
        {
            int n = Mathf.FloorToInt(SampleRate * 0.5f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                data[i] = (Beat(t, 0f, 58f, 38f, 1f) + Beat(t, 0.2f, 66f, 44f, 0.7f)) * 0.9f;
            }
            return MakeClip("NF_Heartbeat", data);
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

        /// <summary>Ağır çizme adımı: boğuk alçak darbe + taşta kısa sürtünme.</summary>
        private static AudioClip CreateStepClip()
        {
            int n = Mathf.FloorToInt(SampleRate * 0.35f);
            float[] data = new float[n];
            System.Random rng = new System.Random(404);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.08f * (raw - lp);
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(70f, 42f, t / 0.35f) * t) * Mathf.Exp(-t * 14f);
                float scrape = lp * Mathf.Exp(-t * 20f) * 1.2f;
                data[i] = (thud * 0.9f + scrape) * 0.8f;
            }
            return MakeClip("NF_Step", data);
        }

        /// <summary>Babanın boğuk sesi: alçak, yavaş heceli vızıltı (kelimeler altyazıda).</summary>
        private static AudioClip CreateMurmurClip()
        {
            const float len = 2.6f;
            int n = Mathf.FloorToInt(SampleRate * len);
            float[] data = new float[n];
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float f0 = 62f + Mathf.Sin(2f * Mathf.PI * 0.4f * t) * 4f;
                phase += 2f * Mathf.PI * f0 / SampleRate;
                float vowel = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.9f * t);
                float v = 0f;
                for (int h = 1; h <= 8; h++)
                {
                    float w = 1f / h;
                    if (h == 3 || h == 4) w *= 1f + vowel * 1.5f;
                    if (h == 6 || h == 7) w *= 1f + (1f - vowel) * 1.2f;
                    v += Mathf.Sin(phase * h) * w;
                }
                float syll = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 2.2f * t)), 0.6f);
                float fade = Mathf.Clamp01(t / 0.1f) * Mathf.Clamp01((len - t) / 0.4f);
                lp += 0.2f * (v - lp);
                data[i] = lp * syll * fade * 0.24f;
            }
            return MakeClip("NF_Murmur", data);
        }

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
                float v = Mathf.Sin(2f * Mathf.PI * 49f * t) * 0.5f
                          + Mathf.Sin(2f * Mathf.PI * 51.9f * t) * 0.4f
                          + Mathf.Sin(2f * Mathf.PI * 73.4f * t) * 0.3f
                          + Mathf.Sin(2f * Mathf.PI * 103.8f * t) * 0.2f;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.08f * (raw - lp);
                data[i] = (v * env + lp * 1.4f * Mathf.Exp(-t * 2.5f)) * 0.6f;
            }
            return MakeClip("NF_Caught", data);
        }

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
                p1 += 2f * Mathf.PI * Mathf.Lerp(196f, 262f, u) / SampleRate;
                p2 += 2f * Mathf.PI * Mathf.Lerp(208f, 277f, u) / SampleRate;
                data[i] = (Mathf.Sin(p1) + Mathf.Sin(p2) * 0.8f + Mathf.Sin(p1 * 3f) * 0.15f) * env * 0.3f;
            }
            return MakeClip("NF_Sting", data);
        }

        /// <summary>Kapıdan geçiş: içe çeken, yükselip kesilen hava uğultusu.</summary>
        private static AudioClip CreatePassClip()
        {
            const float len = 1.1f;
            int n = Mathf.FloorToInt(SampleRate * len);
            float[] data = new float[n];
            System.Random rng = new System.Random(9);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / len;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += Mathf.Lerp(0.01f, 0.2f, u) * (raw - lp);
                float env = Mathf.Pow(u, 1.6f) * Mathf.Clamp01((len - t) / 0.06f);
                data[i] = lp * env * 1.8f;
            }
            return MakeClip("NF_Pass", data);
        }
    }
}
