using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.WarCouncil
{
    /// <summary>
    /// Otağ için prosedürel sesler (ses dosyası yok): çadır bezini döven gece rüzgârı, cırcır böcekleri, fener cızırtısı,
    /// kâğıt hışırtısı, tahta taşın masaya "tok"u, mührün basılışı, suyun dökülüşü; şafakta kuşlar ve uzaktan kös.
    /// </summary>
    public class WarCouncilAudio
    {
        private const int SampleRate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        private AudioSource _wind, _crickets, _crackle, _birds, _drum, _oneShot;
        private float _windTarget = 0.22f, _cricketTarget = 0.16f, _birdTarget, _drumTarget;

        public void Build(Transform parent, Vector3 lampPos)
        {
            _wind = Loop("AMB_TentWind", parent, Vector3.zero, 0f, "wind", 0.22f);
            _crickets = Loop("AMB_Crickets", parent, Vector3.zero, 0f, "crickets", 0.16f);
            _crackle = Loop("AMB_Lantern", parent, lampPos, 0.8f, "crackle", 0.2f);
            _birds = Loop("AMB_DawnBirds", parent, Vector3.zero, 0f, "birds", 0f);
            _drum = Loop("AMB_DistantKos", parent, Vector3.zero, 0f, "drum", 0f);
            _oneShot = Source("SFX_OneShot", parent, Vector3.zero, 0f);
        }

        private static AudioSource Source(string name, Transform parent, Vector3 pos, float spatial)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1.2f;
            s.maxDistance = 9f;
            s.dopplerLevel = 0f;
            return s;
        }

        private static AudioSource Loop(string name, Transform parent, Vector3 pos, float spatial, string key, float volume)
        {
            AudioSource s = Source(name, parent, pos, spatial);
            s.clip = GetClip(key);
            s.loop = true;
            s.volume = volume;
            s.Play();
            return s;
        }

        /// <summary>Şafak: rüzgâr ve böcekler kısılır, kuşlar ve uzak kös gelir.</summary>
        public void SetDawn()
        {
            _windTarget = 0.1f;
            _cricketTarget = 0.02f;
            _birdTarget = 0.3f;
            _drumTarget = 0.22f;
        }

        public void FadeAll()
        {
            _windTarget = _cricketTarget = _birdTarget = _drumTarget = 0f;
            if (_crackle != null) _crackle.volume = 0f;
        }

        public void Tick(float dt)
        {
            Step(_wind, _windTarget, dt);
            Step(_crickets, _cricketTarget, dt);
            Step(_birds, _birdTarget, dt);
            Step(_drum, _drumTarget, dt);
        }

        private static void Step(AudioSource s, float target, float dt)
        {
            if (s != null) s.volume = Mathf.MoveTowards(s.volume, target, dt * 0.25f);
        }

        public void Play(string key, float volume = 1f)
        {
            AudioClip c = GetClip(key);
            if (_oneShot != null && c != null) _oneShot.PlayOneShot(c, volume);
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
                case "wind": clip = Wind(8f); break;
                case "crickets": clip = Crickets(6f); break;
                case "crackle": clip = Crackle(4f); break;
                case "birds": clip = Birds(8f); break;
                case "drum": clip = Drum(6f); break;
                case "paper": clip = Paper(0.5f); break;
                case "wood": clip = Wood(0.25f); break;
                case "seal": clip = SealThump(0.7f); break;
                case "pour": clip = Pour(1.6f); break;
                case "flap": clip = Flap(1.1f); break;
            }
            if (clip != null) Cache[key] = clip;
            return clip;
        }

        private static AudioClip Make(string name, float[] data)
        {
            AudioClip c = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            c.SetData(data, 0);
            return c;
        }

        /// <summary>Döngü ucunu yumuşatır (son yarım saniyeyi başla çapraz geçirir).</summary>
        private static float[] LoopFade(float[] raw, int fade)
        {
            int n = raw.Length - fade;
            float[] o = new float[n];
            for (int i = 0; i < n; i++) o[i] = raw[i];
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                o[i] = raw[i] * k + raw[n + i] * (1f - k);
            }
            return o;
        }

        private static AudioClip Wind(float dur)
        {
            int fade = SampleRate / 2;
            int total = Mathf.FloorToInt(SampleRate * dur) + fade;
            float[] d = new float[total];
            System.Random r = new System.Random(5);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(r.NextDouble() * 2.0 - 1.0);
                float gust = 0.45f + 0.35f * Mathf.Sin(t * 0.7f) + 0.2f * Mathf.Sin(t * 1.9f + 1f);
                float cut = 0.01f + 0.03f * gust;
                lp += (white - lp) * cut;
                lp2 += (lp - lp2) * cut;
                // çadır bezinin ara ara çırpınması
                float flutter = Mathf.Max(0f, Mathf.Sin(t * 0.9f + 2f)) * (0.5f + 0.5f * Mathf.Sin(t * 23f)) * 0.25f;
                d[i] = lp2 * (2.6f * gust + flutter * 2f);
            }
            return Make("AMB_TentWind", LoopFade(d, fade));
        }

        private static AudioClip Crickets(float dur)
        {
            int fade = SampleRate / 2;
            int total = Mathf.FloorToInt(SampleRate * dur) + fade;
            float[] d = new float[total];
            float[] freqs = { 4300f, 4650f, 3900f };
            float[] rates = { 2.1f, 1.6f, 2.7f };
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int v = 0; v < freqs.Length; v++)
                {
                    float chirpPhase = (t * rates[v] + v * 0.37f) % 1f;
                    float env = chirpPhase < 0.18f ? Mathf.Sin(chirpPhase / 0.18f * Mathf.PI) : 0f;
                    float pulse = Mathf.Max(0f, Mathf.Sin(t * 2f * Mathf.PI * 45f));
                    s += Mathf.Sin(t * 2f * Mathf.PI * freqs[v]) * env * pulse * 0.12f;
                }
                d[i] = s;
            }
            return Make("AMB_Crickets", LoopFade(d, fade));
        }

        private static AudioClip Crackle(float dur)
        {
            int total = Mathf.FloorToInt(SampleRate * dur);
            float[] d = new float[total];
            System.Random r = new System.Random(17);
            float lp = 0f;
            for (int i = 0; i < total; i++)
            {
                float white = (float)(r.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.05f;
                d[i] = lp * 0.15f;
            }
            for (int k = 0; k < 40; k++)
            {
                int at = r.Next(0, total - 400);
                float a = 0.15f + (float)r.NextDouble() * 0.35f;
                for (int j = 0; j < 300; j++) d[at + j] += (float)(r.NextDouble() * 2.0 - 1.0) * a * Mathf.Exp(-j / 40f);
            }
            return Make("AMB_Lantern", d);
        }

        private static AudioClip Birds(float dur)
        {
            int fade = SampleRate / 2;
            int total = Mathf.FloorToInt(SampleRate * dur) + fade;
            float[] d = new float[total];
            System.Random r = new System.Random(23);
            for (int k = 0; k < 26; k++)
            {
                int at = r.Next(0, total - SampleRate / 3);
                float f0 = 2400f + (float)r.NextDouble() * 1800f;
                int notes = 2 + r.Next(0, 4);
                int len = SampleRate / 14;
                float amp = 0.08f + (float)r.NextDouble() * 0.1f;
                for (int n = 0; n < notes; n++)
                {
                    int start = at + n * (len + SampleRate / 40);
                    float phase = 0f;
                    for (int j = 0; j < len && start + j < total; j++)
                    {
                        float u = j / (float)len;
                        float f = f0 * (1f + 0.35f * Mathf.Sin(u * Mathf.PI)) * (n % 2 == 0 ? 1f : 0.86f);
                        phase += 2f * Mathf.PI * f / SampleRate;
                        d[start + j] += Mathf.Sin(phase) * Mathf.Sin(u * Mathf.PI) * amp;
                    }
                }
            }
            return Make("AMB_DawnBirds", LoopFade(d, fade));
        }

        private static AudioClip Drum(float dur)
        {
            int fade = SampleRate / 2;
            int total = Mathf.FloorToInt(SampleRate * dur) + fade;
            float[] d = new float[total];
            float[] hits = { 0f, 1.5f, 3.0f, 3.5f, 4.5f };
            foreach (float h in hits)
            {
                int at = Mathf.FloorToInt(h * SampleRate);
                for (int j = 0; j < SampleRate && at + j < total; j++)
                {
                    float t = j / (float)SampleRate;
                    d[at + j] += Mathf.Sin(2f * Mathf.PI * (52f - 10f * t) * t) * Mathf.Exp(-t * 4.5f) * 0.5f;
                }
            }
            // uzaklık: yumuşat
            float lp = 0f;
            for (int i = 0; i < total; i++)
            {
                lp += (d[i] - lp) * 0.08f;
                d[i] = lp;
            }
            return Make("AMB_DistantKos", LoopFade(d, fade));
        }

        private static AudioClip Paper(float dur)
        {
            int total = Mathf.FloorToInt(SampleRate * dur);
            float[] d = new float[total];
            System.Random r = new System.Random(31);
            float hp = 0f, prev = 0f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)total;
                float white = (float)(r.NextDouble() * 2.0 - 1.0);
                hp = 0.9f * (hp + white - prev);
                prev = white;
                float env = Mathf.Sin(t * Mathf.PI) * (0.6f + 0.4f * Mathf.Sin(t * 40f));
                d[i] = hp * env * 0.25f;
            }
            return Make("SFX_Paper", d);
        }

        private static AudioClip Wood(float dur)
        {
            int total = Mathf.FloorToInt(SampleRate * dur);
            float[] d = new float[total];
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 820f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 1430f * t) * 0.3f) * Mathf.Exp(-t * 38f) * 0.6f;
            }
            return Make("SFX_WoodTok", d);
        }

        private static AudioClip SealThump(float dur)
        {
            int total = Mathf.FloorToInt(SampleRate * dur);
            float[] d = new float[total];
            System.Random r = new System.Random(41);
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                float body = Mathf.Sin(2f * Mathf.PI * (110f - 40f * t) * t) * Mathf.Exp(-t * 14f);
                float click = (float)(r.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 90f) * 0.4f;
                d[i] = (body + click) * 0.7f;
            }
            return Make("SFX_Seal", d);
        }

        private static AudioClip Pour(float dur)
        {
            int total = Mathf.FloorToInt(SampleRate * dur);
            float[] d = new float[total];
            System.Random r = new System.Random(53);
            float bp1 = 0f, bp2 = 0f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)total;
                float white = (float)(r.NextDouble() * 2.0 - 1.0);
                // gurgle: titreşen rezonans
                float f = 0.12f + 0.06f * Mathf.Sin(i / (float)SampleRate * 2f * Mathf.PI * 9f);
                bp1 += (white - bp1) * f;
                bp2 += (bp1 - bp2) * f;
                float env = Mathf.Clamp01(t * 8f) * Mathf.Clamp01((1f - t) * 5f);
                d[i] = (bp1 - bp2) * env * 1.6f;
            }
            return Make("SFX_Pour", d);
        }

        private static AudioClip Flap(float dur)
        {
            int total = Mathf.FloorToInt(SampleRate * dur);
            float[] d = new float[total];
            System.Random r = new System.Random(67);
            float lp = 0f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)total;
                float white = (float)(r.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.08f;
                float env = Mathf.Sin(t * Mathf.PI) * (0.7f + 0.3f * Mathf.Sin(t * 30f));
                d[i] = lp * env * 1.2f;
            }
            return Make("SFX_Flap", d);
        }
    }
}
