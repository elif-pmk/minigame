using UnityEngine;

namespace MiniGames.Stable
{
    public enum StableAnimalKind
    {
        Horse,
        Foal,
        Goat,
        Dog,
        Dying
    }

    /// <summary>
    /// Mekândaki tek parça hayvan modeline (pivot ayakların dibinde) prosedürel canlılık katar:
    /// sevilince kısa tepki (at başını sallar, tay seker, keçi zıplar, köpek hoplayıp "kuyruk sallar" gibi kıpırdar),
    /// yem verilince başını eğip çiğner, oyuncu yaklaşınca ona doğru hafifçe döner; ara ara kendiliğinden ses çıkarır.
    /// Can çekişen at yalnızca ağır ağır nefes alır.
    /// Model tek mesh olduğu için hareketler bütün gövdeye uygulanır (açılar küçük tutulur).
    /// </summary>
    public class StableAnimal : MonoBehaviour
    {
        public StableAnimalKind Kind { get; private set; }
        public string Label { get; private set; }
        public bool Petted { get; set; }
        public bool Fed { get; set; }

        /// <summary>Hayvanın yatay ileri yönü (mekândaki yem işaretçisine doğru).</summary>
        public Vector3 Forward { get; private set; }

        public bool CanBeFed => Kind == StableAnimalKind.Horse || Kind == StableAnimalKind.Foal;
        public bool IsBusy => _actionTimer > 0f;

        private Vector3 _basePos;
        private Quaternion _baseRot;
        private Vector3 _baseScale;
        private Vector3 _right;
        private AudioSource _audio;
        private float _seed;

        private enum Action
        {
            None,
            Pet,
            Feed
        }

        private Action _action = Action.None;
        private float _actionTimer;
        private float _actionDuration = 1f;
        private float _happy;          // 0..1, sevildikten sonra yavaşça söner (köpekte "kuyruk sallama")
        private float _idleTimer;
        private float _idleAnim;       // 0..1 kendiliğinden kısa baş sallama
        private float _yawOffset;
        private Vector3 _attention;
        private bool _hasAttention;
        private float _breathTimer;

        public static StableAnimal Attach(Transform t, StableAnimalKind kind, string label, Vector3 forward)
        {
            StableAnimal a = t.gameObject.AddComponent<StableAnimal>();
            a.Kind = kind;
            a.Label = label;
            forward.y = 0f;
            a.Forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : t.forward;
            a._basePos = t.position;
            a._baseRot = t.rotation;
            a._baseScale = t.localScale;
            a._right = Vector3.Cross(Vector3.up, a.Forward).normalized;
            a._seed = Random.Range(0f, 100f);
            a._idleTimer = Random.Range(3f, 10f);
            a._breathTimer = Random.Range(0.5f, 2f);

            a._audio = t.gameObject.AddComponent<AudioSource>();
            a._audio.playOnAwake = false;
            a._audio.spatialBlend = 1f;
            a._audio.rolloffMode = AudioRolloffMode.Linear;
            a._audio.minDistance = 1.2f;
            a._audio.maxDistance = kind == StableAnimalKind.Dying ? 9f : 20f;
            a._audio.dopplerLevel = 0f;
            return a;
        }

        /// <summary>Sevme / besleme ve bakış hedefi olarak kullanılan baş noktası (dünya).</summary>
        public Vector3 FocusPoint
        {
            get
            {
                switch (Kind)
                {
                    case StableAnimalKind.Horse: return _basePos + Forward * 1.3f + Vector3.up * 1.85f;
                    case StableAnimalKind.Foal: return _basePos + Forward * 0.8f + Vector3.up * 1.15f;
                    case StableAnimalKind.Goat: return _basePos + Forward * 0.42f + Vector3.up * 0.85f;
                    case StableAnimalKind.Dog: return _basePos + Forward * 0.3f + Vector3.up * 0.62f;
                    default: return BodyCenter;
                }
            }
        }

        public Vector3 BodyCenter
        {
            get
            {
                Renderer r = GetComponent<Renderer>();
                if (r == null) r = GetComponentInChildren<Renderer>();
                return r != null ? r.bounds.center : _basePos + Vector3.up * 0.6f;
            }
        }

        /// <summary>Oyuncu yakındayken ona doğru hafifçe dönsün (null değilse).</summary>
        public void SetAttention(bool on, Vector3 point)
        {
            _hasAttention = on;
            _attention = point;
        }

        public void PlayPet()
        {
            _action = Action.Pet;
            _actionDuration = Kind == StableAnimalKind.Dog ? 1.3f : (Kind == StableAnimalKind.Dying ? 2.5f : 1.6f);
            _actionTimer = _actionDuration;
            _happy = 1f;
            _idleTimer = Random.Range(6f, 12f);

            switch (Kind)
            {
                case StableAnimalKind.Horse:
                    PlayClip(StableAudio.Nicker, 0.75f, Random.Range(0.92f, 1.05f));
                    break;
                case StableAnimalKind.Foal:
                    PlayClip(StableAudio.Nicker, 0.6f, Random.Range(1.35f, 1.5f));
                    break;
                case StableAnimalKind.Goat:
                    PlayClip(StableAudio.Bleat, 0.7f, Random.Range(0.95f, 1.12f));
                    break;
                case StableAnimalKind.Dog:
                    PlayClip(StableAudio.Bark, 0.7f, Random.Range(0.95f, 1.1f));
                    break;
                case StableAnimalKind.Dying:
                    PlayClip(StableAudio.Snort, 0.35f, 0.6f);
                    break;
            }
        }

        public void PlayFeed()
        {
            _action = Action.Feed;
            _actionDuration = 2.6f;
            _actionTimer = _actionDuration;
            _happy = 1f;
            _idleTimer = Random.Range(7f, 12f);
            PlayClip(StableAudio.Munch, 0.9f, Kind == StableAnimalKind.Foal ? 1.15f : 0.95f);
        }

        private void PlayClip(AudioClip clip, float volume, float pitch)
        {
            if (_audio == null || clip == null) return;
            _audio.pitch = pitch;
            _audio.PlayOneShot(clip, volume);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float time = Time.time + _seed;

            if (Kind == StableAnimalKind.Dying)
            {
                UpdateDying(dt, time);
                return;
            }

            _happy = Mathf.MoveTowards(_happy, 0f, dt * 0.25f);

            float pitch = 0f;   // + = burun aşağı
            float wiggle = 0f;  // yatay kıpırtı
            float hop = 0f;

            // Kendiliğinden canlılık
            _idleTimer -= dt;
            if (_idleTimer <= 0f && _actionTimer <= 0f)
            {
                _idleTimer = Random.Range(7f, 15f);
                _idleAnim = 1f;
                if (Kind == StableAnimalKind.Horse) PlayClip(StableAudio.Snort, 0.45f, Random.Range(0.85f, 1.05f));
                else if (Kind == StableAnimalKind.Foal) PlayClip(StableAudio.Snort, 0.3f, Random.Range(1.25f, 1.4f));
                else if (Kind == StableAnimalKind.Goat && Random.value < 0.6f) PlayClip(StableAudio.Bleat, 0.35f, Random.Range(0.9f, 1.15f));
                else if (Kind == StableAnimalKind.Dog && Random.value < 0.35f) PlayClip(StableAudio.Pant, 0.35f, 1f);
            }
            if (_idleAnim > 0f)
            {
                _idleAnim = Mathf.Max(0f, _idleAnim - dt / 1.2f);
                float k = 1f - _idleAnim;
                if (Kind == StableAnimalKind.Horse || Kind == StableAnimalKind.Foal)
                {
                    pitch += -Mathf.Sin(k * Mathf.PI) * 2.5f + Mathf.Sin(k * Mathf.PI * 3f) * 1.2f * (1f - k);
                    wiggle += Mathf.Sin(k * Mathf.PI * 2f) * 3f;
                }
                else
                {
                    wiggle += Mathf.Sin(k * Mathf.PI * 2f) * 6f;
                }
            }

            // Eylem
            if (_actionTimer > 0f)
            {
                _actionTimer = Mathf.Max(0f, _actionTimer - dt);
                float k = 1f - _actionTimer / _actionDuration;
                float fade = 1f - k;
                if (_action == Action.Pet)
                {
                    switch (Kind)
                    {
                        case StableAnimalKind.Horse:
                            // Başını kaldırır, sonra iki kez onaylar gibi sallar.
                            pitch += -Mathf.Sin(Mathf.Min(1f, k * 3f) * Mathf.PI) * 3.5f
                                     + Mathf.Sin(k * Mathf.PI * 4f) * 3.2f * fade;
                            wiggle += Mathf.Sin(k * Mathf.PI * 3f) * 4f * fade;
                            break;
                        case StableAnimalKind.Foal:
                            hop += Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3f)) * 0.09f * fade;
                            pitch += Mathf.Sin(k * Mathf.PI * 4f) * 4f * fade;
                            wiggle += Mathf.Sin(k * Mathf.PI * 5f) * 5f * fade;
                            break;
                        case StableAnimalKind.Goat:
                            hop += Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f)) * 0.13f * fade;
                            pitch += Mathf.Sin(k * Mathf.PI * 4f) * 6f * fade;
                            break;
                        case StableAnimalKind.Dog:
                            hop += Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f)) * 0.3f * fade;
                            pitch += -Mathf.Sin(k * Mathf.PI * 2f) * 8f * fade;
                            break;
                    }
                }
                else if (_action == Action.Feed)
                {
                    // Başını eğer, çiğner, sonra doğrulur.
                    float down = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 4f)) * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, (1f - k) * 4f));
                    pitch += down * 6.5f + Mathf.Sin(time * 13f) * 1.1f * down;
                }
                if (_actionTimer <= 0f) _action = Action.None;
            }

            // Mutluluk: köpek hızla "kuyruk sallar" (gövde kıpırtısı), keçi hafifçe sallanır.
            if (Kind == StableAnimalKind.Dog)
            {
                float wag = Mathf.Max(_happy, _hasAttention ? 0.45f : 0f);
                wiggle += Mathf.Sin(time * 15f) * 5f * wag;
            }
            else if (Kind == StableAnimalKind.Goat)
            {
                wiggle += Mathf.Sin(time * 2.1f) * 1.5f * _happy;
            }

            // Oyuncuya doğru hafifçe dönme (atlar bölmede az, köpekler çok).
            float maxTurn = Kind == StableAnimalKind.Dog ? 50f : (Kind == StableAnimalKind.Goat ? 30f : 12f);
            float targetYaw = 0f;
            if (_hasAttention)
            {
                Vector3 to = _attention - _basePos;
                to.y = 0f;
                if (to.sqrMagnitude > 0.04f)
                {
                    targetYaw = Mathf.Clamp(Vector3.SignedAngle(Forward, to.normalized, Vector3.up), -maxTurn, maxTurn);
                }
            }
            _yawOffset = Mathf.MoveTowardsAngle(_yawOffset, targetYaw, dt * (Kind == StableAnimalKind.Dog ? 90f : 30f));

            // Nefes (çok hafif)
            float breath = 1f + Mathf.Sin(time * 1.6f) * 0.006f;

            Quaternion yawQ = Quaternion.AngleAxis(_yawOffset + wiggle, Vector3.up);
            Quaternion pitchQ = Quaternion.AngleAxis(pitch, _right);
            transform.SetPositionAndRotation(_basePos + Vector3.up * hop, yawQ * pitchQ * _baseRot);
            transform.localScale = new Vector3(_baseScale.x, _baseScale.y * breath, _baseScale.z);
        }

        private void UpdateDying(float dt, float time)
        {
            // Ağır, düzensiz nefes: gövde yavaşça şişip iner.
            float cycle = time * 2f * Mathf.PI / 3.4f;
            float rise = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(cycle)), 1.6f);
            float s = 1f + rise * 0.035f;
            float twitch = 0f;
            if (_actionTimer > 0f)
            {
                _actionTimer = Mathf.Max(0f, _actionTimer - dt);
                float k = 1f - _actionTimer / _actionDuration;
                twitch = Mathf.Sin(k * Mathf.PI) * 1.2f;
            }
            transform.localScale = new Vector3(_baseScale.x * s, _baseScale.y * s, _baseScale.z * s);
            transform.SetPositionAndRotation(_basePos, Quaternion.AngleAxis(twitch, Forward) * _baseRot);

            _breathTimer -= dt;
            if (_breathTimer <= 0f)
            {
                _breathTimer = 3.4f;
                PlayClip(StableAudio.HeavyBreath, 0.8f, Random.Range(0.9f, 1.0f));
            }
        }
    }
}
