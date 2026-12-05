using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Cenk meydanının prosedürel sesleri (ses dosyası yok; DivanCallAudio'nun yöntemi): rüzgâr, bizim mehter (sakin 80 vuruş
    /// ve hücum 132 vuruş; emirde ritim değişir), uzaktan savaş uğultusu (yaka paça, kılıç şakırtısı, haykırış), Karaca'nın
    /// borusu, kös, ok yağmuru, kılıç savuruşu, darbe, kalp atışı, savaş sonrası karga ve için için yanan ateş.
    /// </summary>
    public class BattlefieldAudio
    {
        private const int SampleRate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        private AudioSource _wind, _mehter, _mehterFast, _din, _fire, _heart, _oneShot;
        private float _windT = 0.3f, _mehterT = 0.25f, _fastT, _dinT, _fireT, _heartT;
        private float _fastTimer;

        public void Build(Transform parent, Vector3 mehterPos, Vector3 dinPos)
        {
            _wind = Loop("AMB_Wind", parent, Vector3.zero, 0f, "wind", 0.3f);
            _mehter = Loop("AMB_Mehter", parent, mehterPos, 0.35f, "mehter", 0.25f, 10f, 160f);
            _mehterFast = Loop("AMB_MehterFast", parent, mehterPos, 0.35f, "mehterFast", 0f, 10f, 160f);
            _din = Loop("AMB_BattleDin", parent, dinPos, 0.55f, "din", 0f, 25f, 260f);
            _fire = Loop("AMB_Fire", parent, Vector3.zero, 0f, "fire", 0f);
            _heart = Loop("AMB_Heart", parent, Vector3.zero, 0f, "heart", 0f);
            GameObject go = new GameObject("SFX_OneShot");
            go.transform.SetParent(parent, false);
            _oneShot = go.AddComponent<AudioSource>();
            _oneShot.playOnAwake = false;
            _oneShot.spatialBlend = 0f;
        }

        private static AudioSource Loop(string name, Transform parent, Vector3 pos, float spatial, string clip, float vol,
            float minD = 1f, float maxD = 50f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.clip = GetClip(clip);
            s.spatialBlend = spatial;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minD;
            s.maxDistance = maxD;
            s.dopplerLevel = 0f;
            s.volume = vol;
            s.Play();
            return s;
        }

        public void SetWind(float v) { _windT = v; }
        public void SetMehter(float v) { _mehterT = v; }
        public void SetDin(float v) { _dinT = v; }
        public void SetFire(float v) { _fireT = v; }
        public void SetHeart(float v) { _heartT = v; }

        public void MoveDin(Vector3 p)
        {
            if (_din != null) _din.transform.position = p;
        }

        /// <summary>Mehter birkaç saniyeliğine hücum ritmine geçer.</summary>
        public void MehterCharge(float seconds)
        {
            _fastTimer = Mathf.Max(_fastTimer, seconds);
        }

        public void StopMehterCharge()
        {
            _fastTimer = 0f;
        }

        public void Tick(float dt)
        {
            if (_fastTimer > 0f) _fastTimer -= dt;
            bool fast = _fastTimer > 0f;
            _fastT = fast ? _mehterT * 1.25f : 0f;
            Approach(_wind, _windT, 0.25f, dt);
            Approach(_mehter, fast ? 0f : _mehterT, 0.5f, dt);
            Approach(_mehterFast, _fastT, 0.6f, dt);
            Approach(_din, _dinT, 0.25f, dt);
            Approach(_fire, _fireT, 0.2f, dt);
            Approach(_heart, _heartT, 0.5f, dt);
        }

        private static void Approach(AudioSource s, float target, float speed, float dt)
        {
            if (s == null) return;
            s.volume = Mathf.MoveTowards(s.volume, Mathf.Clamp01(target), speed * dt);
        }

        public void Play(string key, float volume = 1f)
        {
            AudioClip c = GetClip(key);
            if (c != null && _oneShot != null) _oneShot.PlayOneShot(c, volume);
        }

        public void PlayAt(string key, Vector3 pos, float volume = 1f)
        {
            AudioClip c = GetClip(key);
            if (c != null) AudioSource.PlayClipAtPoint(c, pos, volume);
        }

        // ------------------------------------------------------------------
        // Klipler
        // ------------------------------------------------------------------
        public static AudioClip GetClip(string key)
        {
            AudioClip c;
            if (Cache.TryGetValue(key, out c) && c != null) return c;
            switch (key)
            {
                case "wind": c = Wind(); break;
                case "mehter": c = Mehter("AMB_Mehter", 80f, 12f, false); break;
                case "mehterFast": c = Mehter("AMB_MehterFast", 132f, 7.27f, true); break;
                case "din": c = Din(); break;
                case "fire": c = Fire(); break;
                case "heart": c = Heart(); break;
                case "horn": c = Horn(); break;
                case "kos": c = Kos(); break;
                case "volley": c = Volley(); break;
                case "swing": c = Swing(); break;
                case "hit": c = Hit(); break;
                case "crow": c = Crow(); break;
                default: c = null; break;
            }
            if (c != null) Cache[key] = c;
            return c;
        }

        private static AudioClip Make(string name, float[] data)
        {
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Döngü ucu çapraz geçişli (src uzunluğu n + fade).</summary>
        private static AudioClip MakeLoop(string name, float[] src, int n, int fade)
        {
            float[] data = new float[n];
            for (int i = 0; i < n; i++) data[i] = src[i];
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                data[i] = src[i] * k + src[n + i] * (1f - k);
            }
            return Make(name, data);
        }

        private static float Noise(System.Random r)
        {
            return (float)(r.NextDouble() * 2.0 - 1.0);
        }

        private static AudioClip Wind()
        {
            float dur = 8f;
            int n = (int)(SampleRate * dur), fade = SampleRate;
            float[] d = new float[n + fade];
            System.Random r = new System.Random(5);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / SampleRate;
                lp += (Noise(r) - lp) * 0.02f;
                lp2 += (lp - lp2) * 0.05f;
                float gust = 0.55f + 0.45f * Mathf.Sin(t * 0.7f) * Mathf.Sin(t * 0.23f + 1f);
                d[i] = lp2 * 9f * gust;
            }
            return MakeLoop("AMB_Wind", d, n, fade);
        }

        private static void Drum(float[] d, float t0, float freq, float amp, float decay, System.Random r)
        {
            int start = Mathf.FloorToInt(t0 * SampleRate);
            int len = Mathf.FloorToInt(SampleRate * (decay * 3f + 0.1f));
            float ph = 0f;
            for (int j = 0; j < len && start + j < d.Length; j++)
            {
                float t = (float)j / SampleRate;
                float f = freq * (1f + 0.6f * Mathf.Exp(-t * 30f));
                ph += f / SampleRate;
                float e = Mathf.Exp(-t / Mathf.Max(0.02f, decay));
                float v = Mathf.Sin(2f * Mathf.PI * ph) * e;
                if (t < 0.012f) v += Noise(r) * 0.5f * (1f - t / 0.012f);
                d[start + j] += v * amp * 0.6f;
            }
        }

        private static AudioClip Mehter(string name, float bpm, float duration, bool fast)
        {
            float beat = 60f / bpm;
            int beats = Mathf.Max(4, Mathf.RoundToInt(duration / beat / 4f) * 4);
            duration = beats * beat;
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] d = new float[n];
            System.Random r = new System.Random(fast ? 91 : 77);
            for (int b = 0; b < beats; b++)
            {
                int inBar = b % 4;
                float t0 = b * beat;
                if (inBar == 0 || inBar == 2) Drum(d, t0, 62f, 0.85f, 0.32f, r);
                if (inBar == 1 || inBar == 3) Drum(d, t0 + beat * 0.5f, 140f, 0.35f, 0.1f, r);
                if (fast)
                {
                    Drum(d, t0 + beat * 0.5f, 150f, 0.25f, 0.06f, r); // nakkare sıklaşır
                    if (inBar == 0) Drum(d, t0, 38f, 1f, 0.8f, r);   // her ölçüde kös
                }
                else if (inBar == 0 && (b / 4) % 2 == 0) Drum(d, t0, 38f, 1f, 0.9f, r);
            }
            // zurna: nazal testere dalgası
            float[] notes = fast ? new[] { 523f, 587f, 523f, 494f, 523f, 587f, 659f, 587f } : new[] { 440f, 494f, 523f, 494f, 440f, 392f, 440f, 440f };
            float noteLen = duration / notes.Length;
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                int ni = Mathf.Min(notes.Length - 1, (int)(t / noteLen));
                float f = notes[ni] * (1f + 0.007f * Mathf.Sin(t * 2f * Mathf.PI * 5.5f));
                ph += f / SampleRate;
                float saw = (ph % 1f) * 2f - 1f;
                float within = (t - ni * noteLen) / noteLen;
                float env = Mathf.Clamp01(within * 12f) * Mathf.Clamp01((1f - within) * 8f);
                d[i] += saw * env * 0.07f;
            }
            float a = 0f, bb = 0f;
            for (int i = 0; i < n; i++)
            {
                a += (d[i] - a) * 0.12f;
                bb += (a - bb) * 0.25f;
                d[i] = bb * 0.9f;
            }
            int ramp = 1024;
            for (int i = 0; i < ramp; i++) d[n - 1 - i] *= (float)i / ramp;
            return Make(name, d);
        }

        private static AudioClip Din()
        {
            float dur = 7f;
            int n = (int)(SampleRate * dur), fade = SampleRate / 2;
            float[] d = new float[n + fade];
            System.Random r = new System.Random(21);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / SampleRate;
                lp += (Noise(r) - lp) * 0.03f;
                d[i] = lp * 2.4f * (0.7f + 0.3f * Mathf.Sin(t * 1.3f));
            }
            // kılıç şakırtıları
            for (int k = 0; k < 46; k++)
            {
                int s = r.Next(0, d.Length - SampleRate / 3);
                float f = 1300f + (float)r.NextDouble() * 1800f;
                float amp = 0.06f + (float)r.NextDouble() * 0.08f;
                for (int j = 0; j < SampleRate / 3; j++)
                {
                    float t = (float)j / SampleRate;
                    d[s + j] += (Mathf.Sin(2f * Mathf.PI * f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * f * 1.48f * t)) * Mathf.Exp(-t * 18f) * amp;
                }
            }
            // haykırışlar: süzülmüş gürültü, sesli harf rezonansı
            for (int k = 0; k < 14; k++)
            {
                int s = r.Next(0, d.Length - SampleRate);
                int len = (int)(SampleRate * (0.4f + (float)r.NextDouble() * 0.5f));
                float f0 = 300f + (float)r.NextDouble() * 350f;
                float q = 0.98f, w = 2f * Mathf.PI * f0 / SampleRate, c1 = 2f * q * Mathf.Cos(w), c2 = -q * q, y1 = 0f, y2 = 0f;
                for (int j = 0; j < len && s + j < d.Length; j++)
                {
                    float y = Noise(r) * 0.05f + c1 * y1 + c2 * y2;
                    y2 = y1; y1 = y;
                    float env = Mathf.Sin((float)j / len * Mathf.PI);
                    d[s + j] += y * env * 0.5f;
                }
            }
            float a = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                a += (d[i] - a) * 0.3f;
                d[i] = a;
            }
            return MakeLoop("AMB_Din", d, n, fade);
        }

        private static AudioClip Fire()
        {
            float dur = 4f;
            int n = (int)(SampleRate * dur), fade = SampleRate / 3;
            float[] d = new float[n + fade];
            System.Random r = new System.Random(8);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                lp += (Noise(r) - lp) * 0.06f;
                d[i] = lp * 0.5f;
            }
            for (int k = 0; k < 40; k++)
            {
                int s = r.Next(0, d.Length - 600);
                float amp = 0.2f + (float)r.NextDouble() * 0.35f;
                for (int j = 0; j < 500; j++) d[s + j] += Noise(r) * Mathf.Exp(-j / 60f) * amp;
            }
            return MakeLoop("AMB_Fire", d, n, fade);
        }

        private static AudioClip Heart()
        {
            float dur = 1.05f;
            int n = (int)(SampleRate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(2);
            Drum(d, 0f, 48f, 0.9f, 0.09f, r);
            Drum(d, 0.24f, 44f, 0.6f, 0.08f, r);
            return Make("AMB_Heart", d);
        }

        private static AudioClip Horn()
        {
            float dur = 2.6f;
            int n = (int)(SampleRate * dur);
            float[] d = new float[n];
            float ph = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float f = Mathf.Lerp(150f, 138f, t / dur) * (1f + 0.01f * Mathf.Sin(t * 30f));
                ph += f / SampleRate;
                float saw = (ph % 1f) * 2f - 1f;
                float env = Mathf.Clamp01(t * 3f) * Mathf.Clamp01((dur - t) * 2f);
                lp += (saw - lp) * 0.08f;
                d[i] = lp * env * 0.55f;
            }
            Echo(d, 0.35f, 0.4f, 3);
            return Make("SFX_Horn", d);
        }

        private static AudioClip Kos()
        {
            float[] d = new float[(int)(SampleRate * 1.6f)];
            System.Random r = new System.Random(4);
            Drum(d, 0f, 40f, 1.3f, 0.5f, r);
            Echo(d, 0.25f, 0.3f, 3);
            return Make("SFX_Kos", d);
        }

        private static AudioClip Volley()
        {
            float dur = 2.6f;
            int n = (int)(SampleRate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(12);
            for (int k = 0; k < 28; k++)
            {
                float t0 = (float)r.NextDouble() * 0.5f;
                float len = 1.2f + (float)r.NextDouble() * 0.8f;
                int s = (int)(t0 * SampleRate);
                int l = (int)(len * SampleRate);
                float bp = 0f, lp = 0f;
                float cut = 0.15f + (float)r.NextDouble() * 0.15f;
                for (int j = 0; j < l && s + j < n; j++)
                {
                    float x = (float)j / l;
                    float nse = Noise(r);
                    lp += (nse - lp) * cut;
                    bp = nse - lp;
                    float env = Mathf.Sin(x * Mathf.PI) * Mathf.Sin(x * Mathf.PI);
                    d[s + j] += bp * env * 0.05f;
                }
            }
            return Make("SFX_Volley", d);
        }

        private static AudioClip Swing()
        {
            float dur = 0.38f;
            int n = (int)(SampleRate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(31);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float x = (float)i / n;
                float cut = Mathf.Lerp(0.05f, 0.35f, Mathf.Sin(x * Mathf.PI));
                lp += (Noise(r) - lp) * cut;
                d[i] = lp * Mathf.Sin(x * Mathf.PI) * 0.9f;
            }
            return Make("SFX_Swing", d);
        }

        private static AudioClip Hit()
        {
            float dur = 0.6f;
            int n = (int)(SampleRate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(44);
            Drum(d, 0f, 85f, 1.1f, 0.07f, r);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                d[i] += (Mathf.Sin(2f * Mathf.PI * 1850f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 2730f * t) * 0.3f) * Mathf.Exp(-t * 14f) * 0.25f;
                if (t < 0.02f) d[i] += Noise(r) * 0.6f * (1f - t / 0.02f);
            }
            return Make("SFX_Hit", d);
        }

        private static AudioClip Crow()
        {
            float dur = 1.3f;
            int n = (int)(SampleRate * dur);
            float[] d = new float[n];
            System.Random r = new System.Random(66);
            for (int c = 0; c < 2; c++)
            {
                int s = (int)(SampleRate * (0.05f + c * 0.55f));
                int len = (int)(SampleRate * 0.32f);
                float ph = 0f;
                for (int j = 0; j < len && s + j < n; j++)
                {
                    float x = (float)j / len;
                    float f = Mathf.Lerp(720f, 560f, x);
                    ph += f / SampleRate;
                    float saw = (ph % 1f) * 2f - 1f;
                    float env = Mathf.Sin(x * Mathf.PI);
                    d[s + j] += (saw * 0.6f + Noise(r) * 0.4f) * env * 0.35f * (0.6f + 0.4f * Mathf.Sin(x * 90f));
                }
            }
            float a = 0f;
            for (int i = 0; i < n; i++) { a += (d[i] - a) * 0.4f; d[i] = a; }
            Echo(d, 0.3f, 0.25f, 2);
            return Make("SFX_Crow", d);
        }

        private static void Echo(float[] d, float delaySec, float gain, int taps)
        {
            int delay = (int)(delaySec * SampleRate);
            for (int t = 1; t <= taps; t++)
            {
                float g = Mathf.Pow(gain, t);
                int off = delay * t;
                for (int i = d.Length - 1; i >= off; i--) d[i] += d[i - off] * g * 0.5f;
            }
        }
    }
}
