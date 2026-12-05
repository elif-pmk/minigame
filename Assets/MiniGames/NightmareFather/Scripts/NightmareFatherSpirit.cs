using Game.Core;
using UnityEngine;

namespace MiniGames.NightmareFather
{
    /// <summary>
    /// Babanın ruhu: uzun, kavuklu, yüzsüz bir gölge (kâbuslarda babanın yüzü hiç görünmez).
    /// Ruh olduğu için duvarların içinden geçer; yol bulma yoktur. Adil kovalamaca kuralı:
    /// seni görüyorsa yaklaştıkça hızlanır, uzaktayken yavaştır; görüşü kesildiğinde (sütun, duvar, perde)
    /// iyice yavaşlar. Yerdeki gölgesinden kalkar (Emerge), yere çökerek kaybolur (Sink).
    /// </summary>
    public class NightmareFatherSpirit : MonoBehaviour
    {
        private enum Mode
        {
            Hidden,
            Idle,
            Chasing,
            Walking
        }

        [Header("Hız (manager ayarlar)")]
        public float farSpeed = 2.4f;
        public float nearSpeed = 4.7f;
        public float blindSpeed = 1.4f;
        public float speedMultiplier = 1f;
        public float nearDistance = 3f;
        public float farDistance = 15f;

        private NightmareFatherManager _manager;
        private Transform _body;
        private Transform _head;
        private Transform _hem;
        private Light _rim;
        private AudioSource _stepSource;
        private AudioSource _voiceSource;

        private Mode _mode = Mode.Hidden;
        private float _aiDelay;
        private float _currentSpeed;
        private bool _hasSight;
        private float _sightCheckTimer;
        private float _stepAccum;
        private float _time;
        private Vector3 _walkTarget;
        private float _walkSpeed;
        private float _visible = 0f;      // 0 = yerde gölge, 1 = ayakta
        private float _visibleTarget = 0f;
        private float _visibleSpeed = 1f;
        private Vector3? _headLook;
        private float _rimBase = 0.9f;

        // Kovalanırken uyulacak sınırlar (bölge dikdörtgeni).
        private Vector3 _boundsMin = new Vector3(-1000f, 0f, -1000f);
        private Vector3 _boundsMax = new Vector3(1000f, 0f, 1000f);

        public Vector3 GroundPosition
        {
            get
            {
                Vector3 p = transform.position;
                p.y = 0f;
                return p;
            }
        }

        public Vector3 HeadPosition => _head != null ? _head.position : transform.position + Vector3.up * 2.0f;
        public bool AIEnabled => _mode == Mode.Chasing && _aiDelay <= 0f;
        public bool HasSight => _hasSight;
        public bool IsVisible => _mode != Mode.Hidden && _visible > 0.6f;
        public float CurrentSpeed => _currentSpeed;
        public bool IsWalking => _mode == Mode.Walking;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        public static NightmareFatherSpirit Create(NightmareFatherManager manager, Transform parent)
        {
            GameObject go = new GameObject("NF_FatherSpirit");
            go.transform.SetParent(parent, false);
            NightmareFatherSpirit s = go.AddComponent<NightmareFatherSpirit>();
            s._manager = manager;
            s.BuildVisual();
            s.SetHiddenImmediate();
            return s;
        }

        private void BuildVisual()
        {
            Material robe = TrainingVisualUtils.CreateMaterial(new Color(0.025f, 0.018f, 0.04f), 0.15f, 0f,
                new Color(0.035f, 0.015f, 0.07f));
            Material robeEdge = TrainingVisualUtils.CreateMaterial(new Color(0.06f, 0.04f, 0.09f), 0.2f, 0f,
                new Color(0.10f, 0.05f, 0.18f));
            Material kavuk = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.28f, 0.36f), 0.1f, 0f,
                new Color(0.07f, 0.06f, 0.10f));
            Material voidMat = TrainingVisualUtils.CreateMaterial(new Color(0f, 0f, 0f), 0f);

            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);

            // Kaftan: aşağıda geniş etek, yukarıda daralan gövde. Boyu ~2.3 m (gerçek babadan büyük).
            _hem = TrainingVisualUtils.CreatePart("Hem", PrimitiveType.Cylinder, _body,
                new Vector3(0f, 0.42f, 0f), Vector3.zero, new Vector3(1.05f, 0.42f, 1.0f), robe).transform;
            TrainingVisualUtils.CreatePart("HemEdge", PrimitiveType.Cylinder, _body,
                new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(1.1f, 0.04f, 1.05f), robeEdge);
            TrainingVisualUtils.CreatePart("Torso", PrimitiveType.Cylinder, _body,
                new Vector3(0f, 1.2f, 0f), Vector3.zero, new Vector3(0.78f, 0.45f, 0.62f), robe);
            TrainingVisualUtils.CreatePart("Shoulders", PrimitiveType.Cube, _body,
                new Vector3(0f, 1.66f, 0f), Vector3.zero, new Vector3(0.92f, 0.2f, 0.46f), robe);
            TrainingVisualUtils.CreatePart("Collar", PrimitiveType.Cube, _body,
                new Vector3(0f, 1.62f, 0.2f), new Vector3(0f, 0f, 45f), new Vector3(0.32f, 0.32f, 0.08f), robeEdge);
            // Uzun, sarkan kollar (yen).
            TrainingVisualUtils.CreatePart("Sleeve_L", PrimitiveType.Cylinder, _body,
                new Vector3(-0.5f, 1.1f, 0.02f), new Vector3(0f, 0f, 4f), new Vector3(0.22f, 0.55f, 0.24f), robe);
            TrainingVisualUtils.CreatePart("Sleeve_R", PrimitiveType.Cylinder, _body,
                new Vector3(0.5f, 1.1f, 0.02f), new Vector3(0f, 0f, -4f), new Vector3(0.22f, 0.55f, 0.24f), robe);

            // Baş: yüz yok. Kavuğun altında yalnızca kapkara bir boşluk.
            _head = new GameObject("Head").transform;
            _head.SetParent(_body, false);
            _head.localPosition = new Vector3(0f, 1.9f, 0f);
            TrainingVisualUtils.CreatePart("FaceVoid", PrimitiveType.Sphere, _head,
                new Vector3(0f, 0f, 0.02f), Vector3.zero, new Vector3(0.34f, 0.38f, 0.34f), voidMat);
            TrainingVisualUtils.CreatePart("Kavuk", PrimitiveType.Cylinder, _head,
                new Vector3(0f, 0.36f, -0.02f), Vector3.zero, new Vector3(0.46f, 0.2f, 0.46f), kavuk);
            TrainingVisualUtils.CreatePart("KavukTop", PrimitiveType.Sphere, _head,
                new Vector3(0f, 0.56f, -0.02f), Vector3.zero, new Vector3(0.44f, 0.3f, 0.44f), kavuk);
            TrainingVisualUtils.CreatePart("KavukBand", PrimitiveType.Cylinder, _head,
                new Vector3(0f, 0.2f, -0.02f), Vector3.zero, new Vector3(0.38f, 0.05f, 0.38f), robeEdge);

            // Arkadan soğuk mor bir kenar ışığı: karanlıkta siluet okunsun, yüz yine okunmasın.
            GameObject rimGo = new GameObject("Rim");
            rimGo.transform.SetParent(transform, false);
            rimGo.transform.localPosition = new Vector3(0f, 1.9f, -0.9f);
            _rim = rimGo.AddComponent<Light>();
            _rim.type = LightType.Point;
            _rim.color = new Color(0.52f, 0.42f, 0.95f, 1f);
            _rim.intensity = _rimBase;
            _rim.range = 4.2f;
            _rim.shadows = LightShadows.None;

            _stepSource = NightmareFatherAudio.Add3DSource(gameObject, 1.5f, 22f, 0.95f);
            GameObject voiceGo = new GameObject("Voice");
            voiceGo.transform.SetParent(_head, false);
            _voiceSource = NightmareFatherAudio.Add3DSource(voiceGo, 2f, 26f, 1f);
        }

        // ------------------------------------------------------------------
        // Komutlar
        // ------------------------------------------------------------------

        public void SetBounds(Vector3 min, Vector3 max)
        {
            _boundsMin = min;
            _boundsMax = max;
        }

        public void SetHiddenImmediate()
        {
            _mode = Mode.Hidden;
            _visible = 0f;
            _visibleTarget = 0f;
            ApplyVisible();
        }

        /// <summary>Yerdeki gölgeden ayağa kalkar; ardından delay saniye sonra kovalamaya başlar (chase=false ise durur).</summary>
        public void Emerge(Vector3 position, Vector3 faceDir, float riseSeconds, bool chase, float chaseDelay)
        {
            PlaceAt(position, faceDir);
            _visible = 0f;
            _visibleTarget = 1f;
            _visibleSpeed = 1f / Mathf.Max(0.1f, riseSeconds);
            _mode = chase ? Mode.Chasing : Mode.Idle;
            _aiDelay = chase ? Mathf.Max(riseSeconds, chaseDelay) : 0f;
            _headLook = null;
        }

        /// <summary>Yere çökerek kaybolur.</summary>
        public void Sink(float seconds)
        {
            _mode = Mode.Idle;
            _visibleTarget = 0f;
            _visibleSpeed = 1f / Mathf.Max(0.1f, seconds);
        }

        public void PlaceAt(Vector3 position, Vector3 faceDir)
        {
            position.y = 0f;
            transform.position = position;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
        }

        public void SetChase(bool on, float delay)
        {
            if (_mode == Mode.Hidden) return;
            _mode = on ? Mode.Chasing : Mode.Idle;
            _aiDelay = on ? delay : 0f;
            if (!on) _currentSpeed = 0f;
        }

        /// <summary>Kovalamadan, sabit hızla bir noktaya yürür (son sahnede uzaklaşma / yaklaşma).</summary>
        public void WalkTo(Vector3 target, float speed)
        {
            if (_mode == Mode.Hidden) return;
            target.y = 0f;
            _walkTarget = target;
            _walkSpeed = speed;
            _mode = Mode.Walking;
        }

        public void StopWalking()
        {
            if (_mode == Mode.Walking) _mode = Mode.Idle;
            _currentSpeed = 0f;
        }

        public bool ReachedWalkTarget()
        {
            Vector3 d = _walkTarget - GroundPosition;
            d.y = 0f;
            return d.magnitude < 0.08f;
        }

        public void FaceTowards(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        /// <summary>Başı bir noktaya çevirir (null = gövdeyle aynı yöne).</summary>
        public void SetHeadLook(Vector3? point)
        {
            _headLook = point;
        }

        public void Speak()
        {
            if (_voiceSource == null || !_voiceSource.isActiveAndEnabled) return;
            _voiceSource.pitch = Random.Range(0.92f, 1.0f);
            _voiceSource.PlayOneShot(NightmareFatherAudio.MurmurClip, 0.9f);
        }

        public void SetRimIntensity(float value)
        {
            _rimBase = value;
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;

            if (!Mathf.Approximately(_visible, _visibleTarget))
            {
                _visible = Mathf.MoveTowards(_visible, _visibleTarget, _visibleSpeed * dt);
                ApplyVisible();
                if (_visible <= 0f && _visibleTarget <= 0f) _mode = Mode.Hidden;
            }

            if (_manager == null || _mode == Mode.Hidden) return;

            Vector3 player = _manager.PlayerPosition;
            Vector3 eye = _manager.PlayerEyePosition;

            if (_mode == Mode.Chasing)
            {
                if (_aiDelay > 0f)
                {
                    _aiDelay -= dt;
                    FaceTowards(player);
                    _currentSpeed = 0f;
                }
                else
                {
                    UpdateChase(player, eye, dt);
                }
            }
            else if (_mode == Mode.Walking)
            {
                Vector3 to = _walkTarget - GroundPosition;
                float d = to.magnitude;
                if (d < 0.08f)
                {
                    _currentSpeed = 0f;
                }
                else
                {
                    float step = Mathf.Min(d, _walkSpeed * dt);
                    _currentSpeed = _walkSpeed;
                    transform.position += to / d * step;
                    Quaternion want = Quaternion.LookRotation(to / d, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 140f * dt);
                    AccumulateSteps(step);
                }
            }
            else
            {
                _currentSpeed = 0f;
            }

            Animate(dt);
        }

        private void UpdateChase(Vector3 player, Vector3 eye, float dt)
        {
            _sightCheckTimer -= dt;
            if (_sightCheckTimer <= 0f)
            {
                _sightCheckTimer = 0.12f;
                bool prev = _hasSight;
                _hasSight = !Physics.Linecast(HeadPosition, eye, ~0, QueryTriggerInteraction.Ignore);
                if (_hasSight && !prev) _manager.OnSpiritRegainedSight();
            }

            Vector3 to = player - GroundPosition;
            to.y = 0f;
            float dist = to.magnitude;

            float target;
            if (_hasSight)
            {
                // Yakındayken hızlanır, uzaktayken yavaştır: kaçış hep mümkün, yakın durmak tehlikeli.
                float close = 1f - Mathf.Clamp01((dist - nearDistance) / Mathf.Max(0.1f, farDistance - nearDistance));
                target = Mathf.Lerp(farSpeed, nearSpeed, close * close);
            }
            else
            {
                target = blindSpeed;
            }
            target *= speedMultiplier;
            // Hız değişimi yumuşak: görüş kesilince bir an daha ilerler.
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, target, (target > _currentSpeed ? 2.2f : 3.5f) * dt);

            if (dist > 0.05f)
            {
                Vector3 dir = to / dist;
                float step = Mathf.Min(dist, _currentSpeed * dt);
                Vector3 p = transform.position + dir * step;
                p.x = Mathf.Clamp(p.x, _boundsMin.x, _boundsMax.x);
                p.z = Mathf.Clamp(p.z, _boundsMin.z, _boundsMax.z);
                p.y = 0f;
                transform.position = p;
                Quaternion want = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 220f * dt);
                AccumulateSteps(step);
            }
        }

        private void AccumulateSteps(float distance)
        {
            _stepAccum += distance;
            const float stride = 1.15f;
            if (_stepAccum >= stride)
            {
                _stepAccum -= stride;
                if (_stepSource != null)
                {
                    _stepSource.pitch = Random.Range(0.9f, 1.02f);
                    _stepSource.PlayOneShot(NightmareFatherAudio.StepClip, 0.9f);
                }
            }
        }

        private void Animate(float dt)
        {
            if (_body == null) return;
            // Hafif süzülme ve eteğin dalgalanması (yürümeye göre güçlenir).
            float moving = Mathf.Clamp01(_currentSpeed / 3f);
            float bob = Mathf.Sin(_time * (1.4f + moving * 3.5f)) * (0.025f + moving * 0.03f);
            Vector3 lp = _body.localPosition;
            lp.y = bob;
            _body.localPosition = lp;
            _body.localRotation = Quaternion.Euler(moving * 7f, 0f, Mathf.Sin(_time * 1.1f) * 1.2f);

            if (_hem != null)
            {
                float flutter = 1f + Mathf.Sin(_time * 3.1f) * 0.03f + moving * 0.06f;
                _hem.localScale = new Vector3(1.05f * flutter, 0.42f, 1.0f * (2f - flutter));
            }

            if (_head != null)
            {
                Quaternion want = Quaternion.identity;
                if (_headLook.HasValue)
                {
                    Vector3 d = _headLook.Value - _head.position;
                    if (d.sqrMagnitude > 0.0001f)
                    {
                        Quaternion world = Quaternion.LookRotation(d.normalized, Vector3.up);
                        want = Quaternion.Inverse(_body.rotation) * world;
                    }
                }
                _head.localRotation = Quaternion.Slerp(_head.localRotation, want, 1f - Mathf.Exp(-dt * 2.5f));
            }

            if (_rim != null)
            {
                float flick = 0.85f + 0.15f * Mathf.PerlinNoise(_time * 1.8f, 3.3f);
                _rim.intensity = _rimBase * flick * _visible;
            }
        }

        private void ApplyVisible()
        {
            // Yerdeki gölgeden doğrulur: yükseklik 0'dan tam boya, genişlik biraz fazla (gölge gibi yayvan).
            float v = Mathf.SmoothStep(0f, 1f, _visible);
            float y = Mathf.Max(0.001f, v);
            float xz = Mathf.Lerp(1.5f, 1f, v);
            transform.localScale = new Vector3(xz, y, xz);
            bool show = _visible > 0.001f;
            if (_body != null && _body.gameObject.activeSelf != show) _body.gameObject.SetActive(show);
            if (_rim != null) _rim.enabled = show;
        }
    }
}
