using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// Final ofis sahnesinin sesleri. Inspector'dan AudioClip atanırsa o klip çalar; atanmamışsa
    /// (şu anki durum) ses dosyası gerektirmeyen prosedürel karşılığı üretilir:
    ///  - Floresan uğultusu + havalandırma (2D, çok kısık döngü)
    ///  - Uzak masalardan klavye tıkırtıları (3D, iki kaynak)
    ///  - Kimsenin açmadığı uzak bir masa telefonu (3D, aralıklı çalar)
    ///  - Yumuşak bildirim "ping"leri; baskı arttıkça ofisin dört yanından daha sık gelir
    ///  - Halıda müdür adımları, sandalye, fok biblosuna dokunma
    ///  - Karartma: bütün sesler aynı karede kesilir; geriye yalnızca kısa bir şalter "tık"ı ve sessizlik kalır.
    /// </summary>
    public class FinalOfficeAudio : MonoBehaviour
    {
        [Header("Ortam & Döngü Sesleri (boşsa prosedürel)")]
        public AudioClip fluorescentHumClip;
        public AudioClip officeTypingLoopClip;

        [Header("Olay Sesleri (boşsa prosedürel)")]
        public AudioClip managerFootstepClip;
        public AudioClip notificationDingClip;
        public AudioClip spamAlertClip;
        public AudioClip sealInteractClip;
        public AudioClip chairSitClip;
        public AudioClip blackoutCutClip;
        public AudioClip voidQuestionClip;
        public AudioClip voidPunchlineClip;

        private const int SampleRate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        private AudioSource _ambienceSource;
        private AudioSource _phoneSource;
        private readonly List<AudioSource> _typingSources = new List<AudioSource>();
        private readonly List<AudioSource> _oneShots = new List<AudioSource>();
        private int _oneShotIdx;

        private Vector3 _phonePos = new Vector3(3.3f, 0.8f, 3.2f);
        private readonly List<Vector3> _distantPingPoints = new List<Vector3>();

        private float _pressure;
        private float _pingTimer = 3f;
        private bool _silenced;
        private System.Random _rng = new System.Random(600);

        public void Initialize()
        {
            _ambienceSource = CreateSource("AMB_FluorescentHum", Vector3.zero, 0f, 1f, 10f);
            _ambienceSource.loop = true;
            _ambienceSource.volume = 0.16f;

            for (int i = 0; i < 4; i++)
            {
                _oneShots.Add(CreateSource("SFX_OneShot_" + i, Vector3.zero, 0f, 1f, 10f));
            }

            _distantPingPoints.Add(new Vector3(-2.8f, 1.0f, 1.3f));
            _distantPingPoints.Add(new Vector3(0.0f, 1.0f, 3.8f));
            _distantPingPoints.Add(new Vector3(3.2f, 1.0f, 3.4f));
            _distantPingPoints.Add(new Vector3(-2.3f, 1.0f, -2.0f));
            _distantPingPoints.Add(new Vector3(-0.6f, 1.0f, -2.0f));
        }

        /// <summary>Klavye ve telefon seslerinin geleceği masalar (ortam kurulduktan sonra çağrılır).</summary>
        public void ConfigureSpatial(Vector3[] typingPositions, Vector3 phonePosition)
        {
            _phonePos = phonePosition;
            if (typingPositions == null) return;
            for (int i = 0; i < typingPositions.Length; i++)
            {
                AudioSource src = CreateSource("AMB_Typing_" + i, typingPositions[i], 0.9f, 0.8f, 9f);
                src.loop = true;
                src.volume = 0.0f;
                _typingSources.Add(src);
            }
        }

        public void StartOfficeAmbience()
        {
            _silenced = false;
            if (_ambienceSource != null)
            {
                _ambienceSource.clip = fluorescentHumClip != null ? fluorescentHumClip : GetClip("hum");
                _ambienceSource.volume = 0.16f;
                _ambienceSource.Play();
            }

            for (int i = 0; i < _typingSources.Count; i++)
            {
                AudioSource src = _typingSources[i];
                src.clip = officeTypingLoopClip != null ? officeTypingLoopClip : GetClip(i % 2 == 0 ? "typing_a" : "typing_b");
                src.volume = 0.30f;
                if (src.clip != null)
                {
                    src.time = (float)_rng.NextDouble() * src.clip.length * 0.9f;
                    src.Play();
                }
            }

            if (_phoneSource == null)
            {
                _phoneSource = CreateSource("AMB_DistantPhone", _phonePos, 0.9f, 1.2f, 12f);
                _phoneSource.loop = true;
            }
            _phoneSource.clip = GetClip("phone_ring");
            _phoneSource.volume = 0.26f;
            _phoneSource.time = 0f; // ilk zil ~4 sn sonra: oyuncu ofise alıştıktan sonra
            _phoneSource.Play();
        }

        public void StopAllAmbienceImmediate()
        {
            if (_ambienceSource != null) _ambienceSource.Stop();
            if (_phoneSource != null) _phoneSource.Stop();
            for (int i = 0; i < _typingSources.Count; i++) _typingSources[i].Stop();
            for (int i = 0; i < _oneShots.Count; i++) _oneShots[i].Stop();
        }

        public void SetAmbienceVolume(float volume)
        {
            if (_ambienceSource != null) _ambienceSource.volume = Mathf.Clamp01(volume);
        }

        /// <summary>0..1 baskı: ofisin dört yanından gelen uzak bildirim pingleri sıklaşır, uğultu hafifçe yükselir.</summary>
        public void SetPressure(float pressure01)
        {
            _pressure = Mathf.Clamp01(pressure01);
            if (_ambienceSource != null && !_silenced) _ambienceSource.volume = Mathf.Lerp(0.16f, 0.24f, _pressure);
            _pingTimer = Mathf.Min(_pingTimer, NextPingInterval());
        }

        public void PlayNotification(float pitch = 1f)
        {
            Play(notificationDingClip != null ? notificationDingClip : GetClip("ping_desktop"), 0.42f, pitch);
        }

        public void PlaySpamAlert(float pitch = 1f)
        {
            Play(spamAlertClip != null ? spamAlertClip : GetClip("ping_phone"), 0.38f, pitch);
        }

        /// <summary>Bildirimin türüne göre yumuşak bir ses: masaüstü pingi, telefon mesajı, titreşim (cevapsız arama).</summary>
        public void PlayToast(ToastKind kind, float pitch = 1f)
        {
            if (spamAlertClip != null)
            {
                Play(spamAlertClip, 0.4f, pitch);
                return;
            }
            switch (kind)
            {
                case ToastKind.PersonalMessage:
                    Play(GetClip("ping_phone"), 0.40f, pitch);
                    break;
                case ToastKind.MissedCall:
                    Play(GetClip("vibrate"), 0.55f, 1f);
                    break;
                case ToastKind.CorporateUrgent:
                    Play(GetClip("ping_urgent"), 0.34f, pitch);
                    break;
                default:
                    Play(GetClip("ping_desktop"), 0.34f, pitch);
                    break;
            }
        }

        public void PlaySealInteract()
        {
            Play(sealInteractClip != null ? sealInteractClip : GetClip("ceramic"), 0.5f, 1.05f);
        }

        public void PlayChairSit()
        {
            Play(chairSitClip != null ? chairSitClip : GetClip("chair"), 0.55f, 1f);
        }

        public void PlayFootstep(Vector3 position)
        {
            if (_silenced) return;
            AudioClip clip = managerFootstepClip != null ? managerFootstepClip : GetClip("step");
            if (clip != null) AudioSource.PlayClipAtPoint(clip, position, 0.5f);
        }

        /// <summary>Karartma: her şey aynı karede susar. Ardından yalnızca kısa bir şalter tıkı.</summary>
        public void PlayBlackoutCut()
        {
            _silenced = true;
            _pressure = 0f;
            StopAllAmbienceImmediate();
            Play(blackoutCutClip != null ? blackoutCutClip : GetClip("breaker"), 0.5f, 1f, true);
        }

        /// <summary>Soru sessizlikte belirir; yalnızca Inspector'dan bir klip atanırsa çalar.</summary>
        public void PlayVoidQuestion()
        {
            if (voidQuestionClip != null) Play(voidQuestionClip, 0.7f, 1f, true);
        }

        /// <summary>Son cümle de sessizlikte belirir; yalnızca Inspector'dan bir klip atanırsa çalar.</summary>
        public void PlayVoidPunchline()
        {
            if (voidPunchlineClip != null) Play(voidPunchlineClip, 0.75f, 1f, true);
        }

        private void Update()
        {
            if (_silenced || _pressure <= 0.001f) return;
            _pingTimer -= Time.deltaTime;
            if (_pingTimer > 0f) return;
            _pingTimer = NextPingInterval();

            // Ofisin başka köşelerinden (başka masalardan) gelen uzak pingler
            if (_distantPingPoints.Count == 0) return;
            Vector3 p = _distantPingPoints[_rng.Next(_distantPingPoints.Count)];
            string key = _rng.NextDouble() < 0.5 ? "ping_desktop" : "ping_phone";
            AudioClip clip = GetClip(key);
            if (clip != null)
            {
                AudioSource.PlayClipAtPoint(clip, p, Mathf.Lerp(0.16f, 0.3f, _pressure));
            }
        }

        private float NextPingInterval()
        {
            float baseInterval = Mathf.Lerp(7.5f, 0.85f, _pressure * _pressure);
            return baseInterval * (0.6f + (float)_rng.NextDouble() * 0.8f);
        }

        private void Play(AudioClip clip, float volume, float pitch, bool ignoreSilence = false)
        {
            if (clip == null || _oneShots.Count == 0) return;
            if (_silenced && !ignoreSilence) return;
            AudioSource src = _oneShots[_oneShotIdx];
            _oneShotIdx = (_oneShotIdx + 1) % _oneShots.Count;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
        }

        private AudioSource CreateSource(string objName, Vector3 pos, float spatial, float minD, float maxD)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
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
        // Prosedürel klipler
        // ------------------------------------------------------------------

        public static AudioClip GetClip(string key)
        {
            if (Cache.TryGetValue(key, out AudioClip cached) && cached != null) return cached;

            AudioClip clip = null;
            switch (key)
            {
                case "hum": clip = CreateHumClip("FO_AMB_Hum", 6f); break;
                case "typing_a": clip = CreateTypingClip("FO_AMB_TypingA", 9f, 41); break;
                case "typing_b": clip = CreateTypingClip("FO_AMB_TypingB", 11f, 97); break;
                case "phone_ring": clip = CreatePhoneRingClip("FO_AMB_Phone", 22f); break;
                case "ping_desktop": clip = CreatePingClip("FO_SFX_PingDesktop", 0.9f, 1318.5f, 1975.5f, 0.0f); break;
                case "ping_phone": clip = CreatePingClip("FO_SFX_PingPhone", 0.7f, 1046.5f, 1568f, 0.09f); break;
                case "ping_urgent": clip = CreatePingClip("FO_SFX_PingUrgent", 0.9f, 1174.7f, 880f, 0.13f); break;
                case "vibrate": clip = CreateVibrateClip("FO_SFX_Vibrate", 0.95f); break;
                case "chair": clip = CreateChairClip("FO_SFX_Chair", 1.1f); break;
                case "ceramic": clip = CreateTickClip("FO_SFX_Ceramic", 0.5f, 2350f, 0.5f); break;
                case "step": clip = CreateStepClip("FO_SFX_Step", 0.22f); break;
                case "breaker": clip = CreateBreakerClip("FO_SFX_Breaker", 0.35f); break;
            }

            if (clip != null) Cache[key] = clip;
            return clip;
        }

        /// <summary>Floresan balast uğultusu (100 Hz + harmonikler), çok ince tiz vızıltı ve alçak havalandırma hışırtısı.</summary>
        private static AudioClip CreateHumClip(string clipName, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(5);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float hum = Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.20f
                            + Mathf.Sin(2f * Mathf.PI * 200f * t) * 0.07f
                            + Mathf.Sin(2f * Mathf.PI * 300f * t) * 0.035f
                            + Mathf.Sin(2f * Mathf.PI * 4000f * t) * 0.004f;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.03f;
                lp2 += (lp - lp2) * 0.05f;
                float air = lp2 * 1.6f;
                // çok yavaş, döngüye tam oturan nefes
                float swell = 0.9f + 0.1f * Mathf.Sin(2f * Mathf.PI * t / duration);
                data[i] = (hum + air) * swell;
            }
            return Make(clipName, data);
        }

        /// <summary>Uzak bir masada klavye: düzensiz gruplar hâlinde kısa tıklar, aralarda sessizlik; hafif boğuk.</summary>
        private static AudioClip CreateTypingClip(string clipName, float duration, int seed)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(seed);
            float t = 0.3f;
            while (t < duration - 0.5f)
            {
                int burst = rng.Next(5, 22);
                for (int k = 0; k < burst && t < duration - 0.3f; k++)
                {
                    bool space = rng.NextDouble() < 0.12;
                    AddClick(data, t, space ? 900f : 2200f + (float)rng.NextDouble() * 900f,
                        space ? 0.30f : 0.16f + (float)rng.NextDouble() * 0.12f, rng);
                    t += 0.07f + (float)rng.NextDouble() * 0.14f;
                }
                t += 0.6f + (float)rng.NextDouble() * 2.2f;
            }
            // mesafe: hafif alçak geçiren
            float a = 0f;
            for (int i = 0; i < n; i++)
            {
                a += (data[i] - a) * 0.45f;
                data[i] = a;
            }
            return Make(clipName, data);
        }

        private static void AddClick(float[] data, float t0, float freq, float amp, System.Random rng)
        {
            int start = Mathf.FloorToInt(t0 * SampleRate);
            int len = Mathf.FloorToInt(SampleRate * 0.035f);
            for (int j = 0; j < len && start + j < data.Length; j++)
            {
                float t = (float)j / SampleRate;
                float e = Mathf.Exp(-t * 140f);
                float v = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f;
                data[start + j] += v * e * amp;
            }
        }

        /// <summary>Uzak masada çalan telefon: iki kısa elektronik zil, ara, yine iki zil... sonra uzun sessizlik.</summary>
        private static AudioClip CreatePhoneRingClip(string clipName, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            float[] ringStarts = { 4.0f, 7.0f, 10.0f, 13.0f };
            for (int r = 0; r < ringStarts.Length; r++)
            {
                for (int b = 0; b < 2; b++)
                {
                    float s = ringStarts[r] + b * 0.55f;
                    int start = Mathf.FloorToInt(s * SampleRate);
                    int len = Mathf.FloorToInt(0.4f * SampleRate);
                    for (int j = 0; j < len && start + j < n; j++)
                    {
                        float t = (float)j / SampleRate;
                        // 16 Hz ile iki ton arasında titreşen "trill"
                        bool hi = Mathf.Sin(2f * Mathf.PI * 16f * t) > 0f;
                        float f = hi ? 1180f : 940f;
                        float env = Mathf.Clamp01(t * 60f) * Mathf.Clamp01((0.4f - t) * 40f);
                        data[start + j] += Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.22f;
                    }
                }
            }
            // ofisin öbür ucu: boğuk + küçük oda yankısı
            float a = 0f;
            for (int i = 0; i < n; i++)
            {
                a += (data[i] - a) * 0.22f;
                data[i] = a;
            }
            int delay = Mathf.FloorToInt(SampleRate * 0.09f);
            float[] src = (float[])data.Clone();
            for (int tap = 1; tap <= 3; tap++)
            {
                float g = Mathf.Pow(0.3f, tap);
                for (int i = 0; i + delay * tap < n; i++) data[i + delay * tap] += src[i] * g;
            }
            return Make(clipName, data);
        }

        /// <summary>Yumuşak iki notalı bildirim: yavaş atak yok ama keskin de değil; sinüs + hafif ikinci harmonik.</summary>
        private static AudioClip CreatePingClip(string clipName, float duration, float f1, float f2, float secondDelay)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            AddBell(data, 0f, f1, 0.32f, 6.5f);
            AddBell(data, secondDelay > 0f ? secondDelay : 0.0f, f2, secondDelay > 0f ? 0.26f : 0.10f, 7.5f);
            return Make(clipName, data);
        }

        private static void AddBell(float[] data, float t0, float freq, float amp, float decay)
        {
            int start = Mathf.FloorToInt(t0 * SampleRate);
            for (int j = 0; start + j < data.Length; j++)
            {
                float t = (float)j / SampleRate;
                float atk = Mathf.Clamp01(t * 250f);
                float e = Mathf.Exp(-t * decay) * atk;
                if (e < 0.0005f && t > 0.05f) break;
                float v = Mathf.Sin(2f * Mathf.PI * freq * t) + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.12f;
                data[start + j] += v * e * amp;
            }
        }

        /// <summary>Masadaki telefonun titreşimi: iki kısa, boğuk vızıltı.</summary>
        private static AudioClip CreateVibrateClip(string clipName, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(13);
            for (int p = 0; p < 2; p++)
            {
                int start = Mathf.FloorToInt((0.05f + p * 0.45f) * SampleRate);
                int len = Mathf.FloorToInt(0.32f * SampleRate);
                for (int j = 0; j < len && start + j < n; j++)
                {
                    float t = (float)j / SampleRate;
                    float env = Mathf.Clamp01(t * 40f) * Mathf.Clamp01((0.32f - t) * 30f);
                    float v = Mathf.Sin(2f * Mathf.PI * 150f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 300f * t) * 0.15f
                              + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.12f;
                    data[start + j] += v * env * 0.45f;
                }
            }
            float a = 0f;
            for (int i = 0; i < n; i++)
            {
                a += (data[i] - a) * 0.25f;
                data[i] = a;
            }
            return Make(clipName, data);
        }

        /// <summary>Ofis sandalyesine oturma: kumaş hışırtısı + gazlı pistonun kısa "pşt"ı.</summary>
        private static AudioClip CreateChairClip(string clipName, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(29);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.3f;
                lp2 += (lp - lp2) * 0.3f;
                float rustle = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 2.2f)), 2f) * 0.5f;
                float piston = u > 0.38f && u < 0.62f ? Mathf.Sin(Mathf.PI * (u - 0.38f) / 0.24f) * 0.25f : 0f;
                data[i] = (lp - lp2 * 0.4f) * rustle + w * piston * 0.25f;
            }
            return Make(clipName, data);
        }

        /// <summary>Seramiğe dokunma: kısa, ince bir "tık".</summary>
        private static AudioClip CreateTickClip(string clipName, float duration, float freq, float gain)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float e = Mathf.Exp(-t * 26f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * freq * 2.76f * t) * 0.2f) * e * gain;
            }
            return Make(clipName, data);
        }

        /// <summary>Halı üstünde deri ayakkabı: boğuk kısa tok ses.</summary>
        private static AudioClip CreateStepClip(string clipName, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(37);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.12f;
                float e = Mathf.Exp(-t * 30f);
                data[i] = (lp * 0.9f + Mathf.Sin(2f * Mathf.PI * 85f * t) * 0.35f) * e * 0.6f;
            }
            return Make(clipName, data);
        }

        /// <summary>Şalter atması: tek kuru tık ve alçak bir "tump". Arkasından hiçbir şey gelmez.</summary>
        private static AudioClip CreateBreakerClip(string clipName, float duration)
        {
            int n = Mathf.FloorToInt(SampleRate * duration);
            float[] data = new float[n];
            System.Random rng = new System.Random(43);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                // Make() ilk ~6 ms'yi yumuşattığı için tık biraz geriden başlar
                float click = t > 0.007f && t < 0.012f ? (float)(rng.NextDouble() * 2.0 - 1.0) * 0.7f : 0f;
                float tt = Mathf.Max(0f, t - 0.007f);
                float thump = t > 0.007f ? Mathf.Sin(2f * Mathf.PI * 62f * tt) * Mathf.Exp(-tt * 18f) * 0.5f : 0f;
                data[i] = click + thump;
            }
            return Make(clipName, data);
        }

        private static AudioClip Make(string clipName, float[] data)
        {
            int ramp = Mathf.Min(256, data.Length / 4);
            for (int i = 0; i < ramp; i++)
            {
                float k = (float)i / ramp;
                data[i] *= k;
                data[data.Length - 1 - i] *= k;
            }
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            AudioClip clip = AudioClip.Create(clipName, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
