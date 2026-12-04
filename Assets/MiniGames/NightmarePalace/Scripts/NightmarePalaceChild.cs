using Game.Core;
using UnityEngine;

namespace MiniGames.NightmarePalace
{
    /// <summary>
    /// Saklanan küçük kardeş (~1.0 m, prosedürel). Durumlar: saklanıyor (çömelmiş, titrer, ara ara inler),
    /// takip ediyor (manager'ın verdiği iz noktasına yumuşakça yürür), kurtarıldı (ışıklı dairedeki yerine yürüyüp oturur).
    /// Collider'ı yoktur; duvar içinden geçmemesi için manager oyuncunun yürüdüğü izi hedef olarak verir.
    /// </summary>
    public class NightmarePalaceChild : MonoBehaviour
    {
        public enum ChildState
        {
            Hidden,
            Following,
            Rescued
        }

        public int Index;
        public string PickupLine = "";

        private Transform _visual;
        private Transform _headPivot;
        private Transform _armL;
        private Transform _armR;
        private float _height = 1.0f;
        private float _groundY;

        private float _crouch = 1f;
        private float _crouchTarget = 1f;
        private float _walkPhase;
        private float _moveBlend;
        private float _phaseOffset;
        private float _time;

        private Vector3 _target;
        private bool _hasTarget;
        private float _yaw;
        private float _targetYaw;

        private AudioSource _audio;
        private float _whimperTimer;

        public ChildState State { get; private set; } = ChildState.Hidden;
        public bool InCocoon { get; set; }
        public Vector3 GroundPosition => new Vector3(transform.position.x, _groundY, transform.position.z);

        public static NightmarePalaceChild Create(string objectName, Vector3 groundPosition, Color cloth, Color cap, Transform parent)
        {
            GameObject root = new GameObject(objectName);
            if (parent != null) root.transform.SetParent(parent, true);
            root.transform.position = groundPosition;

            NightmarePalaceChild c = root.AddComponent<NightmarePalaceChild>();
            c._groundY = groundPosition.y;
            c._phaseOffset = Random.Range(0f, 6.28f);
            c._whimperTimer = Random.Range(2f, 8f);
            c.BuildBody(cloth, cap);
            c._audio = NightmarePalaceAudio.Add3DSource(root, 1.2f, 13f, 0.6f);
            return c;
        }

        private void BuildBody(Color clothColor, Color capColor)
        {
            GameObject visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(transform, false);
            _visual = visualGo.transform;

            Material clothMat = TrainingVisualUtils.CreateMaterial(clothColor, 0.08f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.64f, 0.58f), 0.15f);
            Material capMat = TrainingVisualUtils.CreateMaterial(capColor, 0.1f);
            Material eyeMat = TrainingVisualUtils.CreateMaterial(new Color(0.05f, 0.03f, 0.03f), 0.4f);

            float bodyH = _height * 0.74f;
            float w = _height * 0.29f;
            float headD = _height * 0.24f;

            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Capsule, _visual,
                new Vector3(0f, bodyH * 0.5f, 0f), Vector3.zero, new Vector3(w, bodyH * 0.5f, w), clothMat);

            float armX = w * 0.6f;
            _armL = new GameObject("ArmPivot_L").transform;
            _armL.SetParent(_visual, false);
            _armL.localPosition = new Vector3(-armX, bodyH * 0.8f, 0f);
            TrainingVisualUtils.CreatePart("Arm_L", PrimitiveType.Capsule, _armL,
                new Vector3(0f, -bodyH * 0.2f, 0f), Vector3.zero, new Vector3(w * 0.24f, bodyH * 0.22f, w * 0.24f), clothMat);
            _armR = new GameObject("ArmPivot_R").transform;
            _armR.SetParent(_visual, false);
            _armR.localPosition = new Vector3(armX, bodyH * 0.8f, 0f);
            TrainingVisualUtils.CreatePart("Arm_R", PrimitiveType.Capsule, _armR,
                new Vector3(0f, -bodyH * 0.2f, 0f), Vector3.zero, new Vector3(w * 0.24f, bodyH * 0.22f, w * 0.24f), clothMat);

            _headPivot = new GameObject("HeadPivot").transform;
            _headPivot.SetParent(_visual, false);
            _headPivot.localPosition = new Vector3(0f, bodyH * 0.96f, 0f);

            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, headD * 0.5f, 0f), Vector3.zero, Vector3.one * headD, skinMat);
            TrainingVisualUtils.CreatePart("Cap", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, headD * 0.78f, -headD * 0.03f), Vector3.zero,
                new Vector3(headD * 1.04f, headD * 0.55f, headD * 1.04f), capMat);
            for (int s = -1; s <= 1; s += 2)
            {
                TrainingVisualUtils.CreatePart(s < 0 ? "Eye_L" : "Eye_R", PrimitiveType.Sphere, _headPivot,
                    new Vector3(s * headD * 0.2f, headD * 0.55f, headD * 0.45f), Vector3.zero,
                    Vector3.one * (headD * 0.13f), eyeMat);
            }
        }

        // ------------------------------------------------------------------
        // Dış API
        // ------------------------------------------------------------------

        /// <summary>Çocuğu verilen noktada çömelmiş, saklanır halde bırakır.</summary>
        public void HideAt(Vector3 groundPos, Vector3 lookPoint)
        {
            State = ChildState.Hidden;
            _hasTarget = false;
            _groundY = groundPos.y;
            transform.position = groundPos;
            FaceImmediate(lookPoint);
            _crouchTarget = 1f;
            _crouch = 1f;
            _moveBlend = 0f;
            _whimperTimer = Random.Range(3f, 7f);
        }

        public void StartFollow()
        {
            State = ChildState.Following;
            _crouchTarget = 0f;
            _hasTarget = false;
        }

        public void SetFollowTarget(Vector3 point)
        {
            _target = point;
            _hasTarget = true;
        }

        /// <summary>Işıklı dairedeki yerine yürür ve oturur.</summary>
        public void RescueAt(Vector3 seat, Vector3 faceTowards)
        {
            State = ChildState.Rescued;
            _target = seat;
            _hasTarget = true;
            Vector3 d = faceTowards - seat;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) _targetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        /// <summary>Çocuğu anında verilen zemin noktasına taşır (durumunu değiştirmez).</summary>
        public void WarpTo(Vector3 groundPos)
        {
            _groundY = groundPos.y;
            transform.position = groundPos;
        }

        public void FaceImmediate(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            _yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            _targetYaw = _yaw;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        public void PlayWhimper(float volume)
        {
            if (_audio == null || !gameObject.activeInHierarchy) return;
            _audio.pitch = Random.Range(0.92f, 1.12f);
            _audio.PlayOneShot(NightmarePalaceAudio.WhimperClip, volume);
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_visual == null) return;
            float dt = Time.deltaTime;
            _time += dt;

            float moved = 0f;
            if (_hasTarget && State != ChildState.Hidden)
            {
                Vector3 pos = transform.position;
                Vector3 to = _target - pos;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist > 0.02f)
                {
                    float speed = State == ChildState.Following ? Mathf.Clamp(dist * 3.2f, 0f, 6.2f) : 1.8f;
                    float step = Mathf.Min(dist, speed * dt);
                    pos += to / dist * step;
                    moved = step;
                    if (dist > 0.12f && State == ChildState.Following)
                    {
                        _targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    }
                    else if (State == ChildState.Rescued && dist > 0.3f)
                    {
                        _targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    }
                }
                pos.y = _groundY;
                transform.position = pos;

                if (State == ChildState.Rescued)
                {
                    _crouchTarget = dist < 0.08f ? 1f : 0f;
                }
            }

            float speedNow = dt > 0f ? moved / dt : 0f;
            _moveBlend = Mathf.MoveTowards(_moveBlend, Mathf.Clamp01(speedNow / 1.5f), dt * 5f);
            _walkPhase += moved * 7.5f;

            _yaw = Mathf.MoveTowardsAngle(_yaw, _targetYaw, 300f * dt);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            _crouch = Mathf.MoveTowards(_crouch, _crouchTarget, dt * 3f);

            // Gövde: çömelme ölçeği + yürürken hafif zıplama; saklanırken korkuyla titreme.
            float sy = Mathf.Lerp(1f, 0.6f, _crouch);
            float sxz = Mathf.Lerp(1f, 1.12f, _crouch);
            _visual.localScale = new Vector3(sxz, sy, sxz);
            float hop = Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.05f * _moveBlend;
            float tremble = State == ChildState.Hidden ? Mathf.Sin(_time * 31f + _phaseOffset) * 0.006f : 0f;
            _visual.localPosition = new Vector3(tremble, hop, 0f);

            if (_headPivot != null)
            {
                float tilt = State == ChildState.Hidden
                    ? 10f + Mathf.Sin(_time * 0.7f + _phaseOffset) * 3f   // başı öne eğik
                    : Mathf.Sin(_walkPhase * 0.5f) * 4f * _moveBlend;
                _headPivot.localRotation = Quaternion.Euler(tilt, 0f, 0f);
            }

            if (_armL != null && _armR != null)
            {
                float swing = Mathf.Sin(_walkPhase) * 22f * _moveBlend;
                float hold = State == ChildState.Following ? -35f : 0f; // sağ el öne: "elinden tutulmuş"
                float hug = State == ChildState.Hidden ? -55f : 0f;      // saklanırken dizlerine sarılır
                _armL.localRotation = Quaternion.Euler(swing + hug, 0f, 0f);
                _armR.localRotation = Quaternion.Euler(-swing + hold + hug, 0f, 0f);
            }

            if (State == ChildState.Hidden && !InCocoon)
            {
                _whimperTimer -= dt;
                if (_whimperTimer <= 0f)
                {
                    _whimperTimer = Random.Range(6f, 11f);
                    PlayWhimper(0.55f);
                }
            }
        }
    }
}
