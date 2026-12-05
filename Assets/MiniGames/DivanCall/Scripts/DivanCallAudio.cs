using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.DivanCall
{
    /// <summary>
    /// Divan için prosedürel sesler (ses dosyası yok): kalabalık uğultusu, şamdan cızırtısı, uzaktan mehter (davul + kös +
    /// çok kısık zurna), teberin taşa vuruşu, kaftan hışırtısı, ayak sesleri, kalp atışı ve gölge anındaki pes, uğursuz ses.
    /// Taş salonun yankısı tek seferlik seslere kısa gecikmeli kopyalarla eklenir.
    /// </summary>
    public class DivanCallAudio
    {
        private const int SampleRate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        private AudioSource _murmur;
        private AudioSource _crackle;
        private AudioSource _mehter;
        private AudioSource _oneShot2D;

        private float _murmurTarget = 0.34f, _murmurSpeed = 0.3f;
        private float _mehterTarget = 0.10f, _mehterSpeed = 0.1f;

        /// <summary>Döngüdeki ortam seslerini kurar. hallCenter: uğultu, lampPos: şamdan, outside: mehterin geldiği pencere.</summary>
        public void Build(Transform parent, Vector3 hallCenter, Vector3 lampPos, Vector3 outside)
        {
            _murmur = CreateSource("AMB_DivanMurmur", parent, hallCenter, 0.45f, 4f, 30f);
            _murmur.clip = GetClip("murmur");
            _murmur.loop = true;
            _murmur.volume = 0.34f;
            _murmur.Play();

            _crackle = CreateSource("AMB_Candles", parent, lampPos, 0.85f, 1.2f, 9f);
            _crackle.clip = GetClip("crackle");
            _crackle.loop = true;
            _crackle.volume = 0.18f;
            _crackle.Play();

            _mehter = CreateSource("AMB_DistantMehter", parent, outside, 0.6f, 6f, 60f);
            _mehter.clip = GetClip("mehter");
            _mehter.loop = true;
            _mehter.volume = 0.1f;
            _mehter.Play();

            _oneShot2D = CreateSource("SFX_OneShot", parent, Vector3.zero, 0f, 1f, 10f);
        }

        public void SetMurmur(float volume, float seconds)
        {
            _murmurTarget = Mathf.Clamp01(volume);
            _murmurSpeed = Mathf.Abs(_murmurTarget - (_murmur != null ? _murmur.volume : 0f)) / Mathf.Max(0.05f, seconds);
        }

        public void SetMehter(float volume, float seconds)
        {
            _mehterTarget = Mathf.Clamp01(volume);
            _mehterSpeed = Mathf.Abs(_mehterTarget - (_mehter != null ? _mehter.volume : 0f)) / Mathf.Max(0.05f, seconds);
        }

        public void Tick(float dt)
        {
            if (_murmur != null) _murmur.volume = Mathf.MoveTowards(_murmur.volume, _murmurTarget, _murmurSpeed * dt);
            if (_mehter != null) _mehter.volume = Mathf.MoveTowards(_mehter.volume, _mehterTarget, _mehterSpeed * dt);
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
                case "murmur": clip = CreateMurmurClip("AMB_Murmur", 9f); break;
                case "crackle": clip = CreateCrackleClip("AMB_Crackle", 4f); break;
                case "mehter": clip = CreateMehterClip("AMB_Mehter", 9f); break;
                case "thump": clip = CreateThumpClip("SFX_TeberThump", 1.4f); break;
                case "rustle": clip = CreateRustleClip("SFX_KaftanRustle", 1.4f); break;
                case "steps": clip = CreateStepsClip("SFX_Procession", 3.6f); break;
                case "heart": clip = CreateHeartClip("SFX_Heart", 2.6f); break;
                case "sting": clip = CreateStingClip("SFX_ShadowSting", 3.2f); break;
                case "grip": clip = CreateGripClip("SFX_ShoulderGrip", 0.6f); break;
            }

            if (clip != null) Cache[key] = clip;
            return clip;
        }

        /// <summary>
        /// Kalabalık uğultusu: birkaç "ses" — her biri gürültüden süzülmüş, insan sesi bandında (250-750 Hz) bir rezonans,
        /// heceler gibi 3-6 Hz'de açılıp kapanan, ara ara susan. Hepsi toplanıp yumuşatılır; döngü ucu çapraz geçişli.
        /// </summary>
        private static AudioClip CreateMurmurClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            int fade = SampleRate / 2;
            int total = n + fade;
            float[] data = new float[total];
            System.Random rng = new System.Random(41);
            const int voices = 9;
            for (int v = 0; v < voices; v++)
            {
                float f0 = 240f + (float)rng.NextDouble() * 520f;
                float q = 0.985f;
                float w = 2f * Mathf.PI * f0 / SampleRate;
                float c1 = 2f * q * Mathf.Cos(w);
                float c2 = -q * q;
                float y1 = 0f, y2 = 0f;
                float syll = 3f + (float)rng.NextDouble() * 3f;
                float phase = (float)rng.NextDouble() * 10f;
                float gain = 0.05f + (float)rng.NextDouble() * 0.04f;
                float talkGate = 1f;
                float gateTarget = 1f;
                int gateTimer = 0;
                float formantDrift = (float)rng.NextDouble() * 6f;
                float[] voice = new float[total];
                double sumSq = 0.0;
                for (int i = 0; i < total; i++)
                {
                    float t = (float)i / SampleRate;
                    // konuşma / susma geçişleri
                    if (gateTimer-- <= 0)
                    {
                        gateTarget = rng.NextDouble() < 0.72 ? 1f : 0f;
                        gateTimer = (int)(SampleRate * (0.6f + (float)rng.NextDouble() * 2.2f));
                    }
                    talkGate += (gateTarget - talkGate) * 0.0004f;
                    // hafif kayan rezonans (sesli harfler)
                    float wf = w * (1f + 0.12f * Mathf.Sin(t * 1.3f + formantDrift));
                    c1 = 2f * q * Mathf.Cos(wf);
                    float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float y = x * 0.08f + c1 * y1 + c2 * y2;
                    y2 = y1;
                    y1 = y;
                    float syllable = Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * syll * t + phase + Mathf.Sin(t * 2.1f + v) * 1.4f));
                    voice[i] = y * syllable * talkGate;
                    sumSq += y * y;
                }
                // Rezonatörün kazancı frekansa göre çok değişir: her sesi kendi gücüne göre ölçekle.
                float rms = Mathf.Sqrt((float)(sumSq / total));
                float norm = rms > 1e-6f ? gain / rms : 0f;
                for (int i = 0; i < total; i++) data[i] += voice[i] * norm;
            }
            // hafif alçak geçiren + taş salon gürültü tabanı
            float lp = 0f, room = 0f;
            for (int i = 0; i < total; i++)
            {
                lp += (data[i] - lp) * 0.35f;
                float wn = (float)(rng.NextDouble() * 2.0 - 1.0);
                room += (wn - room) * 0.01f;
                data[i] = lp * 2.2f + room * 0.18f;
            }
            return MakeLoop(name, data, n, fade);
        }

        /// <summary>Şamdan fitilleri: seyrek kısa çıtırtılar + çok kısık hışırtı.</summary>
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
            int pops = Mathf.FloorToInt(duration * 5f);
            for (int k = 0; k < pops; k++)
            {
                int start = rng.Next(0, n - 2000);
                int len = rng.Next(150, 900);
                float amp = 0.2f + (float)rng.NextDouble() * 0.4f;
                for (int j = 0; j < len; j++)
                {
                    float e = Mathf.Exp(-6f * j / len);
                    data[start + j] += (float)(rng.NextDouble() * 2.0 - 1.0) * amp * e;
                }
            }
            return Make(name, data);
        }

        /// <summary>
        /// Uzaktan mehter: avluda toplanan ordunun davulu ("düm — tek düm — tek"), her iki ölçüde bir kös, çok kısık bir
        /// zurna ezgisi. Uzaklık hissi için güçlü alçak geçiren süzgeç ve uzun yankı.
        /// </summary>
        private static AudioClip CreateMehterClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(77);
            float bpm = 80f;
            float beat = 60f / bpm;
            int beats = Mathf.FloorToInt(duration / beat);
            for (int b = 0; b < beats; b++)
            {
                int bar = b / 4;
                int inBar = b % 4;
                float t0 = b * beat;
                // düm (vuruş 0 ve 2), tek (vuruş 1 ve 3'ün sekizliği)
                if (inBar == 0 || inBar == 2) AddDrum(data, t0, 62f, 0.85f, 0.35f, rng);
                if (inBar == 1 || inBar == 3) AddDrum(data, t0 + beat * 0.5f, 140f, 0.35f, 0.12f, rng);
                if (inBar == 0 && bar % 2 == 0) AddDrum(data, t0, 38f, 1f, 0.9f, rng); // kös
            }
            // zurna: nazal testere dalgası, titreşimli, birkaç notalık ezgi (çok kısık)
            float[] notes = { 440f, 494f, 523f, 494f, 440f, 392f, 440f, 440f };
            float noteLen = duration / notes.Length;
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                int ni = Mathf.Min(notes.Length - 1, (int)(t / noteLen));
                float f = notes[ni] * (1f + 0.006f * Mathf.Sin(t * 2f * Mathf.PI * 5.5f));
                ph += f / SampleRate;
                float saw = (ph % 1f) * 2f - 1f;
                float within = (t - ni * noteLen) / noteLen;
                float env = Mathf.Clamp01(within * 12f) * Mathf.Clamp01((1f - within) * 8f);
                data[i] += saw * env * 0.05f;
            }
            // uzaklık: iki kademe alçak geçiren + yankı
            float a = 0f, bb = 0f;
            for (int i = 0; i < n; i++)
            {
                a += (data[i] - a) * 0.06f;
                bb += (a - bb) * 0.12f;
                data[i] = bb * 0.75f;
            }
            AddEcho(data, 0.21f, 0.35f, 4);
            return MakeLoopInPlace(name, data);
        }

        private static void AddDrum(float[] data, float t0, float freq, float amp, float decay, System.Random rng)
        {
            int start = Mathf.FloorToInt(t0 * SampleRate);
            int len = Mathf.FloorToInt(SampleRate * (decay * 3f + 0.1f));
            float ph = 0f;
            for (int j = 0; j < len && start + j < data.Length; j++)
            {
                float t = (float)j / SampleRate;
                float f = freq * (1f + 0.6f * Mathf.Exp(-t * 30f)); // vuruşta perde düşer
                ph += f / SampleRate;
                float e = Mathf.Exp(-t / Mathf.Max(0.02f, decay));
                float v = Mathf.Sin(2f * Mathf.PI * ph) * e;
                if (t < 0.012f) v += (float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f * (1f - t / 0.012f);
                data[start + j] += v * amp * 0.6f;
            }
        }

        /// <summary>Teberin dibinin taş zemine iki kez vuruşu: tok gövde + taş salon yankısı.</summary>
        private static AudioClip CreateThumpClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(5);
            for (int h = 0; h < 2; h++)
            {
                int off = Mathf.FloorToInt(SampleRate * h * 0.32f);
                for (int i = off; i < n; i++)
                {
                    float t = (float)(i - off) / SampleRate;
                    float e = Mathf.Exp(-t * 28f);
                    float v = Mathf.Sin(2f * Mathf.PI * 92f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 231f * t) * 0.25f;
                    if (t < 0.008f) v += (float)(rng.NextDouble() * 2.0 - 1.0) * 0.8f;
                    data[i] += v * e * 0.55f;
                }
            }
            AddEcho(data, 0.17f, 0.4f, 5);
            return Make(name, data);
        }

        /// <summary>Kaftan hışırtısı (eğilip kalkarken): alçak geçirgen gürültü, iki dalga.</summary>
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

        /// <summary>Taş zeminde birkaç kişinin ağır, düzensiz adımları (alay geçerken).</summary>
        private static AudioClip CreateStepsClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(13);
            for (int walker = 0; walker < 3; walker++)
            {
                float rate = 1.5f + walker * 0.17f;
                float t0 = walker * 0.21f;
                for (float t = t0; t < duration - 0.2f; t += 1f / rate + (float)(rng.NextDouble() - 0.5) * 0.06f)
                {
                    int start = Mathf.FloorToInt(t * SampleRate);
                    float amp = 0.25f + (float)rng.NextDouble() * 0.15f;
                    float lp = 0f;
                    for (int j = 0; j < 3000 && start + j < n; j++)
                    {
                        float e = Mathf.Exp(-j / 420f);
                        float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                        lp += (w - lp) * 0.18f;
                        data[start + j] += (lp * 0.8f + Mathf.Sin(j * 0.012f) * 0.4f) * e * amp;
                    }
                }
            }
            AddEcho(data, 0.15f, 0.3f, 3);
            return Make(name, data);
        }

        /// <summary>İki kalp atışı (lub-dub), boğuk.</summary>
        private static AudioClip CreateHeartClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            float[] hits = { 0.05f, 0.27f, 1.15f, 1.37f };
            float[] amps = { 0.9f, 0.6f, 0.95f, 0.62f };
            for (int h = 0; h < hits.Length; h++)
            {
                int start = Mathf.FloorToInt(hits[h] * SampleRate);
                for (int j = 0; j < SampleRate / 4 && start + j < n; j++)
                {
                    float t = (float)j / SampleRate;
                    float e = Mathf.Exp(-t * 22f) * Mathf.Clamp01(t * 300f);
                    data[start + j] += Mathf.Sin(2f * Mathf.PI * (48f + 12f * Mathf.Exp(-t * 20f)) * t) * e * amps[h] * 0.8f;
                }
            }
            return Make(name, data);
        }

        /// <summary>Gölge anı: pes, birbirine sürtünen iki ton ve ince, yükselen bir tel sesi; yavaşça kabarır ve söner.</summary>
        private static AudioClip CreateStingClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(66);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.15f)), 1.5f);
                float low = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 58.3f * t) * 0.4f
                            + Mathf.Sin(2f * Mathf.PI * 110.6f * t) * 0.15f;
                float high = Mathf.Sin(2f * Mathf.PI * (1240f + 180f * u) * t) * 0.05f * Mathf.Clamp01(u * 3f);
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.03f;
                data[i] = (low * 0.55f + high + lp * 0.25f) * env;
            }
            AddEcho(data, 0.23f, 0.35f, 3);
            return Make(name, data);
        }

        /// <summary>Omza konan elin kumaşı sıkışı: kısa, boğuk hışırtı.</summary>
        private static AudioClip CreateGripClip(string name, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(88);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.2f;
                data[i] = lp * Mathf.Exp(-u * 5f) * Mathf.Clamp01(u * 40f) * 0.7f;
            }
            return Make(name, data);
        }

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------
        private static void AddEcho(float[] data, float delaySec, float feedback, int taps)
        {
            int d = Mathf.FloorToInt(delaySec * SampleRate);
            float g = feedback;
            for (int k = 1; k <= taps; k++)
            {
                int off = d * k;
                for (int i = data.Length - 1; i >= off; i--)
                {
                    data[i] += data[i - off] * g * 0.5f;
                }
                g *= feedback;
            }
        }

        private static AudioClip Make(string name, float[] data)
        {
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

        /// <summary>n + fade uzunluğundaki veriden n uzunluğunda kesintisiz döngü: kuyruk başa çapraz geçişle karışır.</summary>
        private static AudioClip MakeLoop(string name, float[] src, int n, int fade)
        {
            float[] data = new float[n];
            for (int i = 0; i < n; i++) data[i] = src[i];
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                data[i] = src[i] * k + src[n + i] * (1f - k);
            }
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            AudioClip clip = AudioClip.Create(name, n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Uçlarda kısa yumuşatma ile döngü (ritmik klipler için başı kırpmadan).</summary>
        private static AudioClip MakeLoopInPlace(string name, float[] data)
        {
            int ramp = Mathf.Min(1024, data.Length / 8);
            for (int i = 0; i < ramp; i++)
            {
                float k = (float)i / ramp;
                data[data.Length - 1 - i] *= k;
            }
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
