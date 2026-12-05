using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.NightmareFather
{
    /// <summary>
    /// Babanın ruhu: uzun, kavuklu, yüzsüz bir gölge; elinde soğuk alevli bir kandil (ışığı duvarda gezer, geldiğini haber
    /// verir). Ruh olduğu için eşyaların içinden geçer; salonun dışına çıkmaz.
    /// Arama davranışı (saklambaç):
    ///  - <b>Arama:</b> salonda yürür, saklanma yerlerine tek tek bakar (önünde durur, başını çevirir). Oyuncunun saklandığı
    ///    yere, saklanırken görmediyse, süre dolana dek bakmaz.
    ///  - <b>Görme:</b> açıkta duran oyuncuyu önündeki geniş açıda ve görüş hattı açıksa görür; çok yakındaysa ya da yakında
    ///    koşuyorsa sezer. Görünce kovalar; kovaladıkça hızlanır (koşan oyuncuya da sonunda yetişir).
    ///  - Kovalanırken saklanırsan ve o an seni görüyorsa saklandığın yeri bilir, oraya yürür.
    ///  - <b>Av (<see cref="BeginHunt"/>):</b> süre dolunca hep bilir: saklıysan yerine yürür, açıktaysan kovalar.
    /// Yerdeki gölgeden kalkar (<see cref="Emerge"/>), yere çökerek kaybolur (<see cref="Sink"/>).
    /// </summary>
    public class NightmareFatherSpirit : MonoBehaviour
    {
        private enum Mode
        {
            Hidden,
            Idle,
            Walking,
            Search,
            Chase,
            GoToSpot
        }

        [Header("Hız")]
        public float searchSpeed = 1.55f;
        public float spotWalkSpeed = 1.9f;
        public float chaseStartSpeed = 3.6f;
        public float chaseRamp = 0.3f;
        public float chaseMaxSpeed = 7f;

        [Header("Algı")]
        public float sightRange = 17f;
        public float sightCos = 0.42f;      // ~130° önündeki açı
        public float senseRange = 2.6f;
        public float hearRunRange = 8f;
        public float checkSeconds = 1.6f;

        private NightmareFatherManager _manager;
        private NightmareFatherWorld _world;
        private Transform _body;
        private Transform _head;
        private Transform _hem;
        private Light _rim;
        private Light _lamp;
        private AudioSource _stepSource;
        private AudioSource _voiceSource;

        private Mode _mode = Mode.Hidden;
        private float _time;
        private float _aiDelay;
        private float _currentSpeed;
        private float _stepAccum;
        private float _visible;
        private float _visibleTarget;
        private float _visibleSpeed = 1f;
        private Vector3? _headLook;
        private float _rimBase = 1.6f;
        private float _lampBase = 2.4f;
        private float _loom;
        private float _loomTarget;
        private float _floorY;
        private Quaternion? _turnGoal;

        // Arama / kovalama
        private Vector3 _walkTarget;
        private float _walkSpeed;
        private Vector3 _target;
        private NightmareFatherWorld.HideSpot _targetSpot;
        private NightmareFatherWorld.HideSpot _checkingSpot;
        private float _checkTimer;
        private bool _patrolNext;
        private readonly List<NightmareFatherWorld.HideSpot> _recent = new List<NightmareFatherWorld.HideSpot>();
        private float _sightTimer;
        private bool _hasSight;
        private float _lastSightTime = -99f;
        private Vector3 _lastKnown;
        private float _chaseTime;
        private float _lostTimer;
        private bool _hunting;

        public Vector3 GroundPosition
        {
            get
            {
                Vector3 p = transform.position;
                p.y = _world != null ? _world.GroundY : 0f;
                return p;
            }
        }

        public Vector3 HeadPosition => _head != null ? _head.position : transform.position + Vector3.up * 2.0f;
        public bool HasSight => _hasSight;
        public bool IsActive => _aiDelay <= 0f && (_mode == Mode.Search || _mode == Mode.Chase || _mode == Mode.GoToSpot);
        public bool IsChasing => _mode == Mode.Chase && _aiDelay <= 0f;
        public bool IsVisible => _mode != Mode.Hidden && _visible > 0.6f;
        /// <summary>Şu an önünde durup baktığı saklanma yeri (yoksa null).</summary>
        public NightmareFatherWorld.HideSpot CheckingSpot => _checkingSpot;
        /// <summary>Oyuncunun saklandığı yeri biliyor mu (saklanırken gördü ya da av başladı).</summary>
        public bool KnowsSpot(NightmareFatherWorld.HideSpot spot) => spot != null && _mode == Mode.GoToSpot && _targetSpot == spot;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        public static NightmareFatherSpirit Create(NightmareFatherManager manager, NightmareFatherWorld world, Transform parent)
        {
            GameObject go = new GameObject("NF_FatherSpirit");
            go.transform.SetParent(parent, false);
            NightmareFatherSpirit s = go.AddComponent<NightmareFatherSpirit>();
            s._manager = manager;
            s._world = world;
            s.BuildVisual();
            s.SetHiddenImmediate();
            return s;
        }

        private void BuildVisual()
        {
            Material robe = TrainingVisualUtils.CreateMaterial(new Color(0.035f, 0.028f, 0.055f), 0.15f, 0f,
                new Color(0.03f, 0.015f, 0.06f));
            Material robeEdge = TrainingVisualUtils.CreateMaterial(new Color(0.10f, 0.08f, 0.15f), 0.2f, 0f,
                new Color(0.10f, 0.07f, 0.20f));
            Material kavuk = TrainingVisualUtils.CreateMaterial(new Color(0.46f, 0.44f, 0.52f), 0.1f, 0f,
                new Color(0.08f, 0.08f, 0.12f));
            Material voidMat = TrainingVisualUtils.CreateMaterial(Color.black, 0f);
            Material brass = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.28f, 0.30f), 0.5f, 0.5f);
            Material flame = TrainingVisualUtils.CreateMaterial(new Color(0.8f, 0.9f, 1f), 0f, 0f, new Color(0.55f, 0.7f, 1f) * 3f);

            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);

            // Kaftan: aşağıda geniş etek, yukarıda daralan gövde. Boyu ~2.4 m (gerçek babadan büyük).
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
            TrainingVisualUtils.CreatePart("Sleeve_L", PrimitiveType.Cylinder, _body,
                new Vector3(-0.5f, 1.1f, 0.02f), new Vector3(0f, 0f, 4f), new Vector3(0.22f, 0.55f, 0.24f), robe);
            TrainingVisualUtils.CreatePart("Sleeve_R", PrimitiveType.Cylinder, _body,
                new Vector3(0.5f, 1.1f, 0.06f), new Vector3(-20f, 0f, -4f), new Vector3(0.22f, 0.55f, 0.24f), robe);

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

            // Elde sarkan kandil: soğuk, mavimsi alev. Işığı aşağıda ve önde: yüzü değil, yeri ve eteği aydınlatır.
            Transform lamp = new GameObject("HandLamp").transform;
            lamp.SetParent(_body, false);
            lamp.localPosition = new Vector3(0.6f, 0.62f, 0.36f);
            TrainingVisualUtils.CreatePart("Chain", PrimitiveType.Cube, lamp,
                new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(0.015f, 0.4f, 0.015f), brass);
            TrainingVisualUtils.CreatePart("Bowl", PrimitiveType.Sphere, lamp,
                Vector3.zero, Vector3.zero, new Vector3(0.18f, 0.12f, 0.18f), brass);
            TrainingVisualUtils.CreatePart("Flame", PrimitiveType.Sphere, lamp,
                new Vector3(0f, 0.09f, 0f), Vector3.zero, new Vector3(0.05f, 0.1f, 0.05f), flame);
            GameObject lampLight = new GameObject("LampLight");
            lampLight.transform.SetParent(lamp, false);
            lampLight.transform.localPosition = new Vector3(0f, 0.1f, 0.1f);
            _lamp = lampLight.AddComponent<Light>();
            _lamp.type = LightType.Point;
            _lamp.color = new Color(0.62f, 0.74f, 1f, 1f);
            _lamp.intensity = _lampBase;
            _lamp.range = 7f;
            _lamp.shadows = LightShadows.None;

            // Arkadan soğuk kenar ışığı: siluet her zaman okunsun, yüz okunmasın.
            GameObject rimGo = new GameObject("Rim");
            rimGo.transform.SetParent(transform, false);
            rimGo.transform.localPosition = new Vector3(0f, 2.0f, -0.9f);
            _rim = rimGo.AddComponent<Light>();
            _rim.type = LightType.Point;
            _rim.color = new Color(0.55f, 0.6f, 1f, 1f);
            _rim.intensity = _rimBase;
            _rim.range = 4.5f;
            _rim.shadows = LightShadows.None;

            _stepSource = NightmareFatherAudio.Add3DSource(gameObject, 1.5f, 24f, 1f);
            GameObject voiceGo = new GameObject("Voice");
            voiceGo.transform.SetParent(_head, false);
            _voiceSource = NightmareFatherAudio.Add3DSource(voiceGo, 2f, 28f, 1f);
        }

        // ------------------------------------------------------------------
        // Komutlar
        // ------------------------------------------------------------------

        public void SetHiddenImmediate()
        {
            _mode = Mode.Hidden;
            _visible = 0f;
            _visibleTarget = 0f;
            _checkingSpot = null;
            ApplyVisible();
        }

        /// <summary>Yerdeki gölgeden ayağa kalkar. search=true ise delay saniye sonra aramaya başlar.</summary>
        public void Emerge(Vector3 position, Vector3 faceDir, float riseSeconds, bool search, float delay)
        {
            PlaceAt(position, faceDir);
            _visible = 0f;
            _visibleTarget = 1f;
            _visibleSpeed = 1f / Mathf.Max(0.1f, riseSeconds);
            _headLook = null;
            _turnGoal = null;
            _loomTarget = 0f;
            _hunting = false;
            _hasSight = false;
            _checkingSpot = null;
            _targetSpot = null;
            _recent.Clear();
            _currentSpeed = 0f;
            _lastKnown = transform.position;
            if (search)
            {
                _aiDelay = Mathf.Max(riseSeconds, delay);
                _mode = Mode.Search;
                _patrolNext = true;
                PickNextTarget();
            }
            else
            {
                _aiDelay = 0f;
                _mode = Mode.Idle;
            }
        }

        /// <summary>Ayaktaysa (Idle) delay saniye sonra aramaya başlar.</summary>
        public void BeginSearch(float delay)
        {
            if (_mode == Mode.Hidden) return;
            _aiDelay = delay;
            _mode = Mode.Search;
            _hunting = false;
            _targetSpot = null;
            _checkingSpot = null;
            _lastKnown = transform.position;
            _patrolNext = true;
            PickNextTarget();
        }

        /// <summary>Yere çökerek kaybolur.</summary>
        public void Sink(float seconds)
        {
            _mode = Mode.Idle;
            _checkingSpot = null;
            _visibleTarget = 0f;
            _visibleSpeed = 1f / Mathf.Max(0.1f, seconds);
        }

        public void PlaceAt(Vector3 position, Vector3 faceDir)
        {
            if (_world != null) position = _world.ClampInside(position, 0.4f);
            _floorY = _world != null ? _world.FloorHeight(position) : 0f;
            position.y = (_world != null ? _world.GroundY : 0f) + _floorY;
            transform.position = position;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
        }

        /// <summary>Durur, oyuncuya döner, üstüne eğilir (yakalama anı).</summary>
        public void Confront(Vector3 point)
        {
            if (_mode == Mode.Hidden) return;
            _mode = Mode.Idle;
            _checkingSpot = null;
            _currentSpeed = 0f;
            _turnGoal = null;
            FaceTowards(point);
            _loomTarget = 1f;
        }

        public void SetLoom(bool on)
        {
            _loomTarget = on ? 1f : 0f;
        }

        /// <summary>Süre doldu: artık oyuncunun nerede olduğunu hep bilir.</summary>
        public void BeginHunt()
        {
            if (_mode == Mode.Hidden) return;
            _hunting = true;
        }

        /// <summary>Kovalamadan, sabit hızla bir noktaya yürür (son sahne).</summary>
        public void WalkTo(Vector3 target, float speed)
        {
            if (_mode == Mode.Hidden) return;
            _walkTarget = target;
            _walkSpeed = speed;
            _checkingSpot = null;
            _turnGoal = null;
            _mode = Mode.Walking;
        }

        public void StopWalking()
        {
            if (_mode == Mode.Walking) _mode = Mode.Idle;
            _currentSpeed = 0f;
        }

        public bool ReachedWalkTarget()
        {
            return Flat(_walkTarget - transform.position).magnitude < 0.1f;
        }

        public void FaceTowards(Vector3 point)
        {
            Vector3 d = Flat(point - transform.position);
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        /// <summary>Durduğu yerde yavaşça bir noktaya döner (son sahne).</summary>
        public void TurnTo(Vector3 point)
        {
            Vector3 d = Flat(point - transform.position);
            if (d.sqrMagnitude > 0.0001f) _turnGoal = Quaternion.LookRotation(d.normalized, Vector3.up);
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

        /// <summary>Kenar ışığı ve kandil birlikte söner / yanar (0..1).</summary>
        public void SetGlow(float value01)
        {
            _rimBase = 1.6f * value01;
            _lampBase = 2.4f * value01;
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
                if (_visible <= 0f && _visibleTarget <= 0f) _mode = Mode.Hidden;
            }
            _loom = Mathf.MoveTowards(_loom, _loomTarget, dt * 2.5f);
            ApplyVisible();

            if (_manager == null || _mode == Mode.Hidden) return;

            if (_aiDelay > 0f)
            {
                _aiDelay -= dt;
                _currentSpeed = 0f;
                Animate(dt);
                return;
            }

            switch (_mode)
            {
                case Mode.Search:
                case Mode.Chase:
                case Mode.GoToSpot:
                    UpdateAI(dt);
                    break;
                case Mode.Walking:
                    MoveTowards(_walkTarget, _walkSpeed, dt, 140f);
                    break;
                default:
                    _currentSpeed = 0f;
                    if (_turnGoal.HasValue)
                    {
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, _turnGoal.Value, 80f * dt);
                    }
                    break;
            }

            Animate(dt);
        }

        private void UpdateAI(float dt)
        {
            Vector3 player = _manager.PlayerPosition;
            NightmareFatherWorld.HideSpot hiddenAt = _manager.PlayerHideSpot;
            bool hidden = hiddenAt != null;

            // Görme / sezme
            _sightTimer -= dt;
            if (_sightTimer <= 0f)
            {
                _sightTimer = 0.12f;
                bool prev = _hasSight;
                _hasSight = !hidden && CanPerceive(player);
                if (_hasSight)
                {
                    _lastSightTime = _time;
                    _lastKnown = player;
                    if (!prev) _manager.OnSpiritSpotted();
                }
            }

            // Av: süre doldu, ruh her zaman bilir.
            if (_hunting)
            {
                if (hidden)
                {
                    if (_mode != Mode.GoToSpot || _targetSpot != hiddenAt) GoToSpot(hiddenAt);
                }
                else if (_mode != Mode.Chase)
                {
                    StartChase();
                }
            }
            else if (_hasSight && _mode != Mode.Chase)
            {
                StartChase();
            }

            switch (_mode)
            {
                case Mode.Chase:
                    UpdateChase(player, hidden, hiddenAt, dt);
                    break;
                case Mode.GoToSpot:
                    UpdateGoToSpot(hidden, hiddenAt, dt);
                    break;
                default:
                    UpdateSearch(hiddenAt, dt);
                    break;
            }
        }

        private bool CanPerceive(Vector3 player)
        {
            Vector3 to = Flat(player - transform.position);
            float dist = to.magnitude;
            if (dist <= senseRange) return true;
            if (dist <= hearRunRange && _manager.PlayerRunning) return true;
            if (dist > sightRange) return false;
            float facing = Vector3.Dot(Flat(transform.forward).normalized, to / Mathf.Max(0.001f, dist));
            if (facing < sightCos) return false;
            return !Physics.Linecast(HeadPosition, _manager.PlayerEyePosition, ~0, QueryTriggerInteraction.Ignore);
        }

        private void StartChase()
        {
            _mode = Mode.Chase;
            _checkingSpot = null;
            _targetSpot = null;
            _chaseTime = 0f;
            _lostTimer = 0f;
            _headLook = null;
        }

        private void GoToSpot(NightmareFatherWorld.HideSpot spot)
        {
            _mode = Mode.GoToSpot;
            _targetSpot = spot;
            _checkingSpot = null;
            _headLook = null;
        }

        private void UpdateChase(Vector3 player, bool hidden, NightmareFatherWorld.HideSpot hiddenAt, float dt)
        {
            if (hidden)
            {
                // Saklanırken gördüyse yeri bilir; görmediyse izini kaybeder.
                if (_hunting || _time - _lastSightTime < 0.6f) GoToSpot(hiddenAt);
                else LoseTrail();
                return;
            }

            _chaseTime += dt;
            if (_hasSight || _hunting)
            {
                _lostTimer = 0f;
                _lastKnown = player;
            }
            else
            {
                _lostTimer += dt;
                if (_lostTimer > 3.5f)
                {
                    LoseTrail();
                    return;
                }
            }

            float speed = Mathf.Min(chaseMaxSpeed, chaseStartSpeed + chaseRamp * _chaseTime);
            if (!_hasSight && !_hunting) speed = Mathf.Min(speed, 2.6f);
            MoveTowards(_lastKnown, speed, dt, 260f);
        }

        private void LoseTrail()
        {
            _mode = Mode.Search;
            _targetSpot = null;
            _checkingSpot = null;
            // Son görüldüğü yerin yakınındaki saklanma yerlerine bakmaya başlar.
            _target = _lastKnown;
            _patrolNext = true;   // varınca sıradaki hedef bir saklanma yeri
        }

        private void UpdateGoToSpot(bool hidden, NightmareFatherWorld.HideSpot hiddenAt, float dt)
        {
            if (!hidden || hiddenAt != _targetSpot)
            {
                // Oyuncu yerinden çıktı: görürse kovalar (yukarıda), görmezse aramaya döner.
                if (_hunting && hidden) GoToSpot(hiddenAt);
                else if (!_hasSight) LoseTrail();
                return;
            }
            float speed = _hunting ? spotWalkSpeed : spotWalkSpeed * 0.9f;
            if (MoveTowards(_targetSpot.Approach, speed, dt, 160f))
            {
                _checkingSpot = _targetSpot;
                FaceTowards(_targetSpot.Pos);
                _headLook = _targetSpot.Pos + Vector3.up * 1f;
            }
        }

        private void UpdateSearch(NightmareFatherWorld.HideSpot hiddenAt, float dt)
        {
            if (_checkingSpot != null)
            {
                _currentSpeed = 0f;
                _checkTimer -= dt;
                FaceTowards(_checkingSpot.Pos);
                if (_checkTimer <= 0f)
                {
                    _checkingSpot = null;
                    _headLook = null;
                    PickNextTarget();
                }
                return;
            }

            // Oyuncu tam bu yere saklandıysa (ruh görmeden) yolunu değiştirir: süre dolmadan bulmaz.
            if (_targetSpot != null && _targetSpot == hiddenAt) PickNextTarget();

            Vector3 goal = _targetSpot != null ? _targetSpot.Approach : _target;
            if (MoveTowards(goal, searchSpeed, dt, 120f))
            {
                if (_targetSpot != null)
                {
                    _checkingSpot = _targetSpot;
                    _checkTimer = checkSeconds;
                    _headLook = _targetSpot.Pos + Vector3.up * 1f;
                    Remember(_targetSpot);
                    _targetSpot = null;
                }
                else
                {
                    PickNextTarget();
                }
            }
        }

        private void PickNextTarget()
        {
            NightmareFatherWorld.HideSpot avoid = _manager != null ? _manager.PlayerHideSpot : null;
            _patrolNext = !_patrolNext;
            if (_patrolNext && _world.Patrol.Count > 0)
            {
                _targetSpot = null;
                _target = _world.Patrol[Random.Range(0, _world.Patrol.Count)];
                return;
            }

            // Saklanma yeri: son bakılanlar ve oyuncunun yeri dışında, son bilinen yere yakın olanlar önce.
            NightmareFatherWorld.HideSpot best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _world.Spots.Count; i++)
            {
                NightmareFatherWorld.HideSpot s = _world.Spots[i];
                if (s == avoid || _recent.Contains(s)) continue;
                float score = Flat(s.Approach - _lastKnown).magnitude * 0.5f
                              + Flat(s.Approach - transform.position).magnitude * 0.3f
                              + Random.Range(0f, 6f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = s;
                }
            }
            if (best == null)
            {
                _recent.Clear();
                _targetSpot = null;
                _target = _world.Patrol.Count > 0 ? _world.Patrol[Random.Range(0, _world.Patrol.Count)] : transform.position;
                return;
            }
            _targetSpot = best;
        }

        private void Remember(NightmareFatherWorld.HideSpot s)
        {
            _recent.Add(s);
            if (_recent.Count > 4) _recent.RemoveAt(0);
        }

        /// <summary>Hedefe yürür; vardıysa true.</summary>
        private bool MoveTowards(Vector3 target, float speed, float dt, float turnRate)
        {
            if (_world != null) target = _world.ClampInside(target, 0.4f);
            Vector3 to = Flat(target - transform.position);
            float d = to.magnitude;
            if (d < 0.12f)
            {
                _currentSpeed = 0f;
                return true;
            }
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, speed, (speed > _currentSpeed ? 3f : 6f) * dt);
            float step = Mathf.Min(d, _currentSpeed * dt);
            Vector3 p = transform.position + to / d * step;
            float floor = _world != null ? _world.FloorHeight(p) : 0f;
            _floorY = Mathf.MoveTowards(_floorY, floor, dt * 2.5f);
            p.y = (_world != null ? _world.GroundY : 0f) + _floorY;
            transform.position = p;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to / d, Vector3.up), turnRate * dt);
            AccumulateSteps(step);
            return false;
        }

        private void AccumulateSteps(float distance)
        {
            _stepAccum += distance;
            const float stride = 1.1f;
            if (_stepAccum < stride) return;
            _stepAccum -= stride;
            if (_stepSource == null) return;
            _stepSource.pitch = Random.Range(0.88f, 1.0f);
            _stepSource.PlayOneShot(NightmareFatherAudio.StepClip, 1f);
        }

        private void Animate(float dt)
        {
            if (_body == null) return;
            float moving = Mathf.Clamp01(_currentSpeed / 3f);
            float bob = Mathf.Sin(_time * (1.4f + moving * 3.5f)) * (0.025f + moving * 0.03f);
            _body.localPosition = new Vector3(0f, bob, 0f);
            float lean = moving * 7f + _loom * 12f;
            _body.localRotation = Quaternion.Euler(lean, 0f, Mathf.Sin(_time * 1.1f) * 1.2f);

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
                        want = Quaternion.Inverse(_body.rotation) * Quaternion.LookRotation(d.normalized, Vector3.up);
                    }
                }
                _head.localRotation = Quaternion.Slerp(_head.localRotation, want, 1f - Mathf.Exp(-dt * 2.5f));
            }

            float flick = 0.85f + 0.15f * Mathf.PerlinNoise(_time * 1.8f, 3.3f);
            if (_rim != null) _rim.intensity = _rimBase * flick * _visible;
            if (_lamp != null) _lamp.intensity = _lampBase * (0.8f + 0.2f * Mathf.PerlinNoise(_time * 3.1f, 9.7f)) * _visible;
        }

        private void ApplyVisible()
        {
            // Yerdeki gölgeden doğrulur: yükseklik 0'dan tam boya, genişlik biraz fazla (gölge gibi yayvan). Yakalarken büyür.
            float v = Mathf.SmoothStep(0f, 1f, _visible);
            float grow = 1f + 0.14f * _loom;
            float y = Mathf.Max(0.001f, v) * grow;
            float xz = Mathf.Lerp(1.5f, 1f, v) * grow;
            transform.localScale = new Vector3(xz, y, xz);
            bool show = _visible > 0.001f;
            if (_body != null && _body.gameObject.activeSelf != show) _body.gameObject.SetActive(show);
            if (_rim != null) _rim.enabled = show;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
