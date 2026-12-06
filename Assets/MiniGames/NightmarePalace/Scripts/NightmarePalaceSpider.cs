using UnityEngine;

namespace MiniGames.NightmarePalace
{
    /// <summary>
    /// Ağabey-örümcek: yapay zekâ (devriye / kovalama / kapı önünde bekleme) + prosedürel animasyon.
    /// Spider_Root üzerine eklenir. Hareket NavMesh'siz, koridorun merkez çizgisi üzerinde koddan yapılır
    /// (NightmarePalaceCorridor). Yaratık 1.5 m'lik oda kapılarından sığmaz: oyuncu güvenli alana girerse
    /// kapının önüne gelir, başını ve ön bacaklarını içeri uzatır, konuşur, sonra devriyeye döner.
    /// FBX eksen dönüşümlerinden bağımsız olsun diye tüm yönler başlangıçta dünya uzayından ölçülür
    /// (ileri = Spider_Forward - Spider_Root, yatay; yukarı = dünya yukarısı).
    /// </summary>
    public class NightmarePalaceSpider : MonoBehaviour
    {
        public enum AIState
        {
            Idle,
            Patrol,
            Chase,
            GoToDoor,
            DoorWait
        }

        [Header("Hareket")]
        public float patrolSpeed = 2.2f;
        public float chaseSpeed = 5.0f;
        public float turnSpeed = 230f;
        public float strideLength = 1.3f;

        [Header("Algı")]
        public float viewDistance = 16f;
        public float hearDistance = 3.2f;
        public float loseSightSeconds = 3.5f;
        public float doorWaitSeconds = 6f;

        private NightmarePalaceManager _owner;
        private NightmarePalaceCorridor _corr;

        // Parçalar
        private Transform _head;
        private Transform[] _legs;
        private Quaternion[] _legRest;
        private Vector3[] _liftAxis;
        private Vector3[] _upAxis;
        private float[] _sideSign;
        private int[] _group;
        private int[] _order;
        private float[] _curLift;
        private float[] _curSwing;

        private Vector3 _rootFwdLocal;
        private Vector3 _rootUpLocal;
        private Quaternion _rootAlign;
        private Quaternion _headAlign;
        private Vector3 _headRestLocalPos;
        private float _groundY;

        // Hareket / animasyon durumu
        private Vector3 _pos;
        private Vector3 _facing = Vector3.forward;
        private Vector3 _desiredFacing = Vector3.forward;
        private Vector3 _moveTarget;
        private bool _hasMove;
        private float _speedCur;
        private float _speedTarget;
        private float _gaitPhase;
        private float _turnGait;
        private float _time;
        private float _headExt;
        private float _headExtTarget;
        private float _reach;
        private float _reachTarget;
        private float _collapse;
        private float _collapseTarget;
        private float _prevStepSin;
        private int _stepVariant;

        private Transform _lookTarget;
        private bool _lookAtTarget;
        private bool _forceLook;

        private AudioSource _stepSource;
        private AudioSource _voiceSource;

        // Yapay zekâ
        private bool _aiEnabled;
        private AIState _state = AIState.Idle;
        private Vector3[] _waypoints;
        private int _wp;
        private int _wpDir = 1;
        private float _pause = 0.8f;
        private Vector3 _lastKnown;
        private float _lostTimer;
        private float _stuckTimer;
        private float _seeCooldown;
        private NightmarePalaceSafeArea _doorArea;
        private float _doorTimer;
        private bool _doorLineSaid;

        public AIState State => _state;
        public bool AIEnabled => _aiEnabled;
        public Vector3 GroundPosition => new Vector3(_pos.x, _groundY, _pos.z);
        public Vector3 Forward => _facing;
        public bool IsHunting => _aiEnabled && (_state == AIState.Chase || _state == AIState.GoToDoor || _state == AIState.DoorWait);
        public AudioSource Voice => _voiceSource;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        public void Init(NightmarePalaceManager owner, NightmarePalaceCorridor corridor,
            Transform head, Transform forwardMarker, Transform[] legs, Vector3[] waypoints, Transform lookTarget)
        {
            _owner = owner;
            _corr = corridor;
            _head = head;
            _waypoints = waypoints;
            _lookTarget = lookTarget;
            _groundY = transform.position.y;

            Vector3 fwd = forwardMarker != null ? forwardMarker.position - transform.position : transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();

            _rootFwdLocal = transform.InverseTransformDirection(fwd).normalized;
            _rootUpLocal = transform.InverseTransformDirection(Vector3.up).normalized;
            _rootAlign = Quaternion.Inverse(Quaternion.LookRotation(_rootFwdLocal, _rootUpLocal));

            if (_head != null)
            {
                Vector3 hf = _head.InverseTransformDirection(fwd).normalized;
                Vector3 hu = _head.InverseTransformDirection(Vector3.up).normalized;
                _headAlign = Quaternion.Inverse(Quaternion.LookRotation(hf, hu));
                _headRestLocalPos = _head.localPosition;
            }

            Vector3 rightW = Vector3.Cross(Vector3.up, fwd).normalized;
            int n = legs != null ? legs.Length : 0;
            _legs = new Transform[n];
            _legRest = new Quaternion[n];
            _liftAxis = new Vector3[n];
            _upAxis = new Vector3[n];
            _sideSign = new float[n];
            _group = new int[n];
            _order = new int[n];
            _curLift = new float[n];
            _curSwing = new float[n];

            for (int i = 0; i < n; i++)
            {
                Transform leg = legs[i];
                _legs[i] = leg;
                if (leg == null) continue;
                _legRest[i] = leg.localRotation;

                Vector3 hip = leg.position;
                Vector3 outward = MeshCenterWorld(leg) - hip;
                outward.y = 0f;
                if (outward.sqrMagnitude < 0.0004f)
                {
                    outward = hip - transform.position;
                    outward.y = 0f;
                }
                if (outward.sqrMagnitude < 0.0004f) outward = i < 4 ? rightW : -rightW;
                outward.Normalize();

                float side = Vector3.Dot(outward, rightW) >= 0f ? 1f : -1f;
                _sideSign[i] = side;

                // AngleAxis(+açı, Cross(dışa, yukarı)) bacağı dışa-yukarı kaldırır.
                Vector3 liftW = Vector3.Cross(outward, Vector3.up).normalized;
                Transform parent = leg.parent;
                _liftAxis[i] = parent != null ? parent.InverseTransformDirection(liftW).normalized : liftW;
                _upAxis[i] = parent != null ? parent.InverseTransformDirection(Vector3.up).normalized : Vector3.up;

                // 01-04 bir yan, 05-08 diğer yan; her yanda önden arkaya. Çapraz çiftler aynı fazda.
                int order = i % 4;
                int sideIdx = i < 4 ? 0 : 1;
                _order[i] = order;
                _group[i] = (sideIdx + order) % 2;
            }

            foreach (Collider c in GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
            }

            _stepSource = NightmarePalaceAudio.Add3DSource(gameObject, 1.5f, 24f, 0.95f);
            _voiceSource = NightmarePalaceAudio.Add3DSource(gameObject, 2f, 30f, 1f);
            _voiceSource.spatialBlend = 0.7f;

            _pos = transform.position;
            _pos.y = _groundY;
            _facing = fwd;
            _desiredFacing = fwd;
        }

        private static Vector3 MeshCenterWorld(Transform t)
        {
            MeshFilter mf = t.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                return mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
            }
            Renderer r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }

        // ------------------------------------------------------------------
        // Dış API
        // ------------------------------------------------------------------

        public void SetAIEnabled(bool on, float seeCooldown)
        {
            _aiEnabled = on;
            _seeCooldown = Mathf.Max(_seeCooldown, seeCooldown);
            if (on && _state == AIState.Idle) StartPatrolNearest();
            if (!on)
            {
                _hasMove = false;
                _speedTarget = 0f;
            }
        }

        /// <summary>Yaratığı anında yerleştirir ve devriyeyi verilen yol noktasından sürdürür.</summary>
        public void ResetTo(Vector3 position, Vector3 faceDir, int waypointIndex, int waypointDir)
        {
            _pos = new Vector3(position.x, _groundY, position.z);
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.0001f)
            {
                _facing = faceDir.normalized;
                _desiredFacing = _facing;
            }
            _speedCur = 0f;
            _headExt = 0f;
            _headExtTarget = 0f;
            _reach = 0f;
            _reachTarget = 0f;
            _hasMove = false;
            _state = AIState.Patrol;
            if (_waypoints != null && _waypoints.Length > 0)
            {
                _wp = Mathf.Clamp(waypointIndex, 0, _waypoints.Length - 1);
            }
            _wpDir = waypointDir >= 0 ? 1 : -1;
            _pause = 1.5f;
            ApplyRootTransform();
        }

        public void PlaceAt(Vector3 position, Vector3 faceDir)
        {
            _pos = new Vector3(position.x, _groundY, position.z);
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.0001f)
            {
                _facing = faceDir.normalized;
                _desiredFacing = _facing;
            }
            _speedCur = 0f;
            _hasMove = false;
            ApplyRootTransform();
        }

        /// <summary>Kafayı oyuncuya kilitler (bitiş sahnesi gibi yapay zekâ dışı anlar için).</summary>
        public void SetForceLook(bool on)
        {
            _forceLook = on;
        }

        public void SetCollapse(float target01)
        {
            _collapseTarget = Mathf.Clamp01(target01);
        }

        public void Speak()
        {
            if (_voiceSource == null) return;
            _voiceSource.pitch = Random.Range(0.85f, 0.97f);
            _voiceSource.PlayOneShot(NightmarePalaceAudio.MurmurClip, 1f);
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;
            if (_seeCooldown > 0f) _seeCooldown -= dt;

            if (_aiEnabled)
            {
                TickAI(dt);
            }
            else
            {
                _hasMove = false;
                _speedTarget = 0f;
                _lookAtTarget = false;
            }

            float accel = _speedTarget > _speedCur ? 6f : 11f;
            _speedCur = Mathf.MoveTowards(_speedCur, _speedTarget, accel * dt);

            if (_hasMove)
            {
                Vector3 nav = _corr != null ? _corr.NextNavPoint(_pos, _moveTarget) : _moveTarget;
                Vector3 d = nav - _pos;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > 0.001f)
                {
                    Vector3 dir = d / dist;
                    if (dist > 0.15f) _desiredFacing = dir;
                    float align = Mathf.Clamp01(Vector3.Dot(_facing, dir));
                    float step = Mathf.Min(dist, _speedCur * Mathf.Lerp(0.2f, 1f, align) * dt);
                    _pos += dir * step;
                }
            }

            // Yön
            float angleBefore = Vector3.Angle(_facing, _desiredFacing);
            if (_desiredFacing.sqrMagnitude > 0.001f)
            {
                _facing = Vector3.RotateTowards(_facing, _desiredFacing, turnSpeed * Mathf.Deg2Rad * dt, 0f);
                _facing.y = 0f;
                if (_facing.sqrMagnitude < 0.0001f) _facing = _desiredFacing;
                _facing.Normalize();
            }
            _turnGait = Mathf.MoveTowards(_turnGait, angleBefore > 4f ? 0.6f : 0f, dt * 4f);

            // Yürüyüş fazı ve ayak sesleri
            float gaitSpeed = Mathf.Max(_speedCur, _turnGait * 1.2f);
            _gaitPhase += gaitSpeed * dt / Mathf.Max(0.3f, strideLength) * Mathf.PI * 2f;
            float s = Mathf.Sin(_gaitPhase);
            if (gaitSpeed > 0.35f && Mathf.Sign(s) != Mathf.Sign(_prevStepSin))
            {
                PlayStep(gaitSpeed);
            }
            _prevStepSin = s;

            _headExt = Mathf.MoveTowards(_headExt, _headExtTarget, dt * (_headExtTarget > _headExt ? 0.9f : 1.6f));
            _reach = Mathf.MoveTowards(_reach, _reachTarget, dt * 1.4f);
            _collapse = Mathf.MoveTowards(_collapse, _collapseTarget, dt * 0.45f);
        }

        private void LateUpdate()
        {
            ApplyRootTransform();
            AnimateLegs(Time.deltaTime);
            AnimateHead(Time.deltaTime);
        }

        private void ApplyRootTransform()
        {
            float gait = Mathf.Clamp01(Mathf.Max(_speedCur / 1.6f, _turnGait));
            float bob = Mathf.Abs(Mathf.Sin(_gaitPhase)) * 0.05f * gait;
            float breathe = Mathf.Sin(_time * 1.4f) * 0.015f;
            float y = _groundY + bob + breathe - _collapse * 0.85f;
            transform.position = new Vector3(_pos.x, y, _pos.z);
            transform.rotation = Quaternion.LookRotation(_facing, Vector3.up) * _rootAlign;
        }

        private void PlayStep(float speed)
        {
            if (_stepSource == null) return;
            _stepVariant = (_stepVariant + 1 + Random.Range(0, 2)) % 3;
            _stepSource.pitch = Random.Range(0.85f, 1.15f);
            float vol = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(speed / 5f));
            _stepSource.PlayOneShot(NightmarePalaceAudio.SlapClip(_stepVariant), vol);
        }

        // ------------------------------------------------------------------
        // Yapay zekâ
        // ------------------------------------------------------------------

        private void TickAI(float dt)
        {
            _hasMove = false;
            _speedTarget = 0f;
            _headExtTarget = 0f;
            _reachTarget = 0f;

            Vector3 pp = _owner.PlayerPosition;
            bool safe = _owner.PlayerIsSafe;

            switch (_state)
            {
                case AIState.Idle:
                case AIState.Patrol:
                    _state = AIState.Patrol;
                    _lookAtTarget = false;
                    if (CanSeePlayer(pp, safe))
                    {
                        BeginChase(pp);
                        break;
                    }
                    TickPatrol(dt);
                    break;

                case AIState.Chase:
                    _lookAtTarget = true;
                    if (safe)
                    {
                        BeginGoToDoor(_owner.PlayerArea);
                        break;
                    }
                    if (CanSeePlayer(pp, false))
                    {
                        _lastKnown = pp;
                        _lostTimer = 0f;
                    }
                    else
                    {
                        _lostTimer += dt;
                    }
                    if (_lostTimer > loseSightSeconds)
                    {
                        StartPatrolNearest();
                        break;
                    }
                    Vector3 chaseTarget = _corr.ProjectSpider(_lastKnown);
                    // Işıklı daire/kapı önündeki sınıra dayanıp oyuncuya ulaşamıyorsa sonsuza dek bekleme: geri çekil.
                    if (NightmarePalaceCorridor.FlatDistance(_pos, chaseTarget) < 0.3f)
                    {
                        _stuckTimer += dt;
                        if (_stuckTimer > 2.5f)
                        {
                            StartPatrolAway(pp);
                            _seeCooldown = Mathf.Max(_seeCooldown, 3.5f);
                            break;
                        }
                    }
                    else
                    {
                        _stuckTimer = Mathf.Max(0f, _stuckTimer - dt);
                    }
                    SetMove(chaseTarget, chaseSpeed);
                    break;

                case AIState.GoToDoor:
                    _lookAtTarget = true;
                    if (_doorArea == null)
                    {
                        StartPatrolNearest();
                        break;
                    }
                    if (!safe && CanSeePlayer(pp, false))
                    {
                        BeginChase(pp);
                        break;
                    }
                    if (NightmarePalaceCorridor.FlatDistance(_pos, _doorArea.DoorPoint) < 0.15f)
                    {
                        _state = AIState.DoorWait;
                        _doorTimer = 0f;
                        _doorLineSaid = false;
                    }
                    else
                    {
                        SetMove(_doorArea.DoorPoint, chaseSpeed * 0.8f);
                    }
                    break;

                case AIState.DoorWait:
                    _lookAtTarget = true;
                    _doorTimer += dt;
                    Vector3 toRoom = _doorArea.Center - _pos;
                    toRoom.y = 0f;
                    if (toRoom.sqrMagnitude > 0.01f) _desiredFacing = toRoom.normalized;
                    if (Vector3.Angle(_facing, _desiredFacing) < 25f)
                    {
                        _headExtTarget = 1f;
                        _reachTarget = 1f;
                    }
                    if (!_doorLineSaid && _doorTimer > 1.6f)
                    {
                        _doorLineSaid = true;
                        _owner.OnSpiderDoorLine();
                    }
                    if (!safe && CanSeePlayer(pp, false))
                    {
                        BeginChase(pp);
                        break;
                    }
                    if (_doorTimer > doorWaitSeconds)
                    {
                        StartPatrolAway(pp);
                        _seeCooldown = Mathf.Max(_seeCooldown, 0.8f);
                    }
                    break;
            }
        }

        private void TickPatrol(float dt)
        {
            if (_waypoints == null || _waypoints.Length == 0) return;
            Vector3 wp = _waypoints[_wp];
            if (NightmarePalaceCorridor.FlatDistance(_pos, wp) < 0.12f)
            {
                _pause -= dt;
                if (_pause <= 0f) AdvanceWaypoint();
            }
            else
            {
                SetMove(wp, patrolSpeed);
            }
        }

        private void AdvanceWaypoint()
        {
            int n = _waypoints.Length;
            _pause = Random.Range(0.4f, 1.6f);
            if (n <= 1) return;
            int next = _wp + _wpDir;
            if (next < 0 || next >= n)
            {
                _wpDir = -_wpDir;
                next = _wp + _wpDir;
            }
            _wp = Mathf.Clamp(next, 0, n - 1);
        }

        private void StartPatrolNearest()
        {
            _state = AIState.Patrol;
            _lookAtTarget = false;
            if (_waypoints == null || _waypoints.Length == 0) return;
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < _waypoints.Length; i++)
            {
                float d = NightmarePalaceCorridor.FlatDistance(_pos, _waypoints[i]);
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            _wp = best;
            if (_wp == 0) _wpDir = 1;
            else if (_wp == _waypoints.Length - 1) _wpDir = -1;
            else _wpDir = Random.value < 0.5f ? 1 : -1;
            _pause = 0.6f;
        }

        /// <summary>Devriyeyi oyuncudan en uzak yol noktasından sürdürür (kapı/daire önünde takılmayı önler).</summary>
        private void StartPatrolAway(Vector3 playerPos)
        {
            _state = AIState.Patrol;
            _lookAtTarget = false;
            _stuckTimer = 0f;
            if (_waypoints == null || _waypoints.Length == 0) return;
            int best = 0;
            float bestD = -1f;
            for (int i = 0; i < _waypoints.Length; i++)
            {
                float d = NightmarePalaceCorridor.FlatDistance(playerPos, _waypoints[i]);
                if (d > bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            _wp = best;
            _wpDir = _wp == 0 ? 1 : (_wp == _waypoints.Length - 1 ? -1 : (Random.value < 0.5f ? 1 : -1));
            _pause = 0.3f;
        }

        private void BeginChase(Vector3 playerPos)
        {
            bool wasHunting = _state == AIState.Chase || _state == AIState.GoToDoor || _state == AIState.DoorWait;
            _state = AIState.Chase;
            _lastKnown = playerPos;
            _lostTimer = 0f;
            if (!wasHunting) _stuckTimer = 0f;
            if (!wasHunting) _owner.OnSpiderSpotted();
        }

        private void BeginGoToDoor(NightmarePalaceSafeArea area)
        {
            if (area == null)
            {
                StartPatrolNearest();
                return;
            }
            _doorArea = area;
            _state = AIState.GoToDoor;
        }

        private void SetMove(Vector3 target, float speed)
        {
            _moveTarget = target;
            _hasMove = true;
            _speedTarget = speed;
        }

        private bool CanSeePlayer(Vector3 playerPos, bool playerSafe)
        {
            if (playerSafe || _seeCooldown > 0f) return false;
            float d = NightmarePalaceCorridor.FlatDistance(_pos, playerPos);
            if (d > viewDistance) return false;

            Vector3 to = playerPos - _pos;
            to.y = 0f;
            if (d > hearDistance && to.sqrMagnitude > 0.0001f && Vector3.Dot(_facing, to.normalized) < 0f)
            {
                return false; // ön yarım küre dışında
            }

            Vector3 eye = _head != null ? _head.position + Vector3.up * 0.15f : transform.position + Vector3.up * 1.6f;
            Vector3 target = _owner.PlayerEyePosition;
            return !Physics.Linecast(eye, target, ~0, QueryTriggerInteraction.Ignore);
        }

        // ------------------------------------------------------------------
        // Animasyon
        // ------------------------------------------------------------------

        private void AnimateLegs(float dt)
        {
            if (_legs == null) return;
            float gait = Mathf.Clamp01(Mathf.Max(_speedCur / 1.6f, _turnGait));
            float k = 1f - Mathf.Exp(-16f * dt);

            for (int i = 0; i < _legs.Length; i++)
            {
                Transform leg = _legs[i];
                if (leg == null) continue;

                float s = _gaitPhase + (_group[i] == 1 ? Mathf.PI : 0f) + _order[i] * 0.3f;
                float lift = gait * 17f * Mathf.Max(0f, Mathf.Sin(s))
                             + (1f - gait) * 2.5f * Mathf.Sin(_time * 1.3f + i * 0.8f);
                // Kaldırılan bacak öne gider (kaldırma evresinde ileri salınım artar).
                float fwd = -gait * 16f * Mathf.Cos(s);

                if (_order[i] == 0)
                {
                    // Ön bacaklar kapıdan içeri uzanır, parmaklar eşikte oynar.
                    lift += _reach * (28f + 6f * Mathf.Sin(_time * 3.1f + i));
                    fwd += _reach * (24f + 4f * Mathf.Sin(_time * 2.3f + i));
                }

                // Çöküş: bacaklar iki yana açılır, gövde yere iner.
                lift = Mathf.Lerp(lift, 50f + 3f * Mathf.Sin(_time * 0.9f + i), _collapse);
                fwd = Mathf.Lerp(fwd, (1.5f - _order[i]) * 7f, _collapse);

                _curLift[i] = Mathf.Lerp(_curLift[i], lift, k);
                _curSwing[i] = Mathf.Lerp(_curSwing[i], fwd, k);

                // Yukarı eksen etrafında +açı sağa döndürür: sağ bacağı öne almak için -açı, sol için +açı.
                float yaw = -_sideSign[i] * _curSwing[i];
                leg.localRotation = Quaternion.AngleAxis(_curLift[i], _liftAxis[i])
                                    * Quaternion.AngleAxis(yaw, _upAxis[i])
                                    * _legRest[i];
            }
        }

        private void AnimateHead(float dt)
        {
            if (_head == null) return;
            Vector3 fwdW = _facing;

            // Kapıdan içeri uzanma: boyun uzar, baş biraz alçalır.
            Vector3 extW = fwdW * (_headExt * 0.9f) + Vector3.down * (_headExt * 0.15f);
            Transform hp = _head.parent;
            _head.localPosition = _headRestLocalPos + (hp != null ? hp.InverseTransformVector(extW) : extW);

            Vector3 dir = Quaternion.AngleAxis(Mathf.Sin(_time * 0.5f) * 12f, Vector3.up) * fwdW;
            bool look = (_lookAtTarget || _forceLook) && _lookTarget != null;
            if (look)
            {
                Vector3 to = _lookTarget.position - _head.position;
                if (to.sqrMagnitude > 0.01f)
                {
                    dir = Vector3.RotateTowards(fwdW, to.normalized, 115f * Mathf.Deg2Rad, 0f);
                }
            }
            if (Mathf.Abs(Vector3.Dot(dir.normalized, Vector3.up)) > 0.97f) dir = fwdW;

            float roll = 8f * Mathf.Sin(_time * 0.43f) + _headExt * 16f * Mathf.Sin(_time * 0.8f) + _collapse * 18f;
            Quaternion desired = Quaternion.AngleAxis(roll, dir) * Quaternion.LookRotation(dir, Vector3.up) * _headAlign;
            float speed = look ? 5f : 2.5f;
            _head.rotation = Quaternion.Slerp(_head.rotation, desired, 1f - Mathf.Exp(-speed * dt));
        }
    }
}
