using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.Battlefield
{
    public enum RiderStyle
    {
        AlpAga,
        Lala,
        Herald,
        Turgut,
        Envoy,
        Guard,
        OldBey   // baba (yaşlı bey): yağız at, koyu al kaftan, büyük ak kavuk, uzun ak sakal
    }

    /// <summary>
    /// Atlı figür (Alp Ağa, Lala, sancaktar, Turgut, Karaca'nın elçisi): DivanFigure üslubunda kapsül gövde + küre baş, ata
    /// bacakları iki yana sarkarak oturur. At yürürken bacaklar adımlar, gövde iner kalkar. Yükseklik BattlefieldWorld'den.
    /// riderless = yalnızca at (savaş sonrası beyin atı Kır).
    /// </summary>
    public class BattlefieldRider : MonoBehaviour
    {
        public BattlefieldBanner Flag;
        public Transform Torso;

        private readonly List<Vector3> _path = new List<Vector3>();
        private int _pathIndex;
        private float _speed = 3f;
        private float _yaw;
        private float _targetYaw;
        private float _phase;
        private float _moveBlend;
        private float _talkTimer;
        private float _talkTime;
        private float _seed;
        private Transform _visual;
        private Transform _neck;
        private Transform _head;
        private readonly Transform[] _legs = new Transform[4];
        private Transform _riderRoot;
        private Transform _armR;

        public bool IsMoving => _pathIndex < _path.Count;
        public float Speed => _speed;
        public Vector3 HeadPosition => _head != null ? _head.position : transform.position + Vector3.up * 2.3f;

        public static BattlefieldRider Create(string name, RiderStyle style, Vector3 pos, float yaw, Transform parent, bool riderless = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = BattlefieldWorld.Ground(pos);
            BattlefieldRider r = go.AddComponent<BattlefieldRider>();
            r._yaw = r._targetYaw = yaw;
            r._seed = Random.Range(0f, 10f);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            r.Build(style, riderless);
            return r;
        }

        private static Material M(Color c, float s = 0.15f, float metal = 0f)
        {
            return BattlefieldMaterials.Get(c, s, metal);
        }

        private void Build(RiderStyle style, bool riderless)
        {
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);

            Color coat, robe, hat, hatAccent, beard, saddle;
            bool helmet = false, kalpak = false, whiteFlag = false;
            switch (style)
            {
                case RiderStyle.AlpAga:
                    coat = new Color(0.34f, 0.21f, 0.13f); robe = new Color(0.42f, 0.15f, 0.11f); hat = new Color(0.92f, 0.90f, 0.85f);
                    hatAccent = new Color(0.55f, 0.12f, 0.10f); beard = new Color(0.62f, 0.60f, 0.58f); saddle = new Color(0.50f, 0.12f, 0.10f);
                    break;
                case RiderStyle.Lala:
                    coat = new Color(0.70f, 0.68f, 0.64f); robe = new Color(0.20f, 0.30f, 0.22f); hat = new Color(0.93f, 0.91f, 0.86f);
                    hatAccent = new Color(0.55f, 0.14f, 0.12f); beard = new Color(0.88f, 0.87f, 0.84f); saddle = new Color(0.24f, 0.30f, 0.22f);
                    break;
                case RiderStyle.Herald:
                    coat = new Color(0.12f, 0.10f, 0.10f); robe = new Color(0.58f, 0.12f, 0.10f); hat = new Color(0.62f, 0.12f, 0.10f);
                    hatAccent = new Color(0.85f, 0.68f, 0.28f); beard = new Color(0.12f, 0.09f, 0.07f); saddle = new Color(0.85f, 0.68f, 0.28f);
                    break;
                case RiderStyle.Turgut:
                    coat = new Color(0.50f, 0.28f, 0.14f); robe = new Color(0.58f, 0.54f, 0.44f); hat = new Color(0.30f, 0.22f, 0.15f);
                    hatAccent = new Color(0.20f, 0.15f, 0.10f); beard = new Color(0.16f, 0.11f, 0.08f); saddle = new Color(0.22f, 0.40f, 0.62f);
                    kalpak = true;
                    break;
                case RiderStyle.Envoy:
                    coat = new Color(0.28f, 0.28f, 0.30f); robe = new Color(0.16f, 0.18f, 0.32f); hat = new Color(0.10f, 0.10f, 0.12f);
                    hatAccent = new Color(0.10f, 0.10f, 0.12f); beard = new Color(0.10f, 0.08f, 0.07f); saddle = new Color(0.16f, 0.18f, 0.32f);
                    kalpak = true; whiteFlag = true;
                    break;
                case RiderStyle.OldBey:
                    coat = new Color(0.10f, 0.08f, 0.08f); robe = new Color(0.40f, 0.07f, 0.11f); hat = new Color(0.96f, 0.95f, 0.92f);
                    hatAccent = new Color(0.62f, 0.10f, 0.10f); beard = new Color(0.94f, 0.94f, 0.92f); saddle = new Color(0.40f, 0.07f, 0.11f);
                    break;
                default:
                    coat = new Color(0.28f, 0.17f, 0.11f); robe = new Color(0.55f, 0.10f, 0.10f); hat = new Color(0.62f, 0.63f, 0.66f);
                    hatAccent = new Color(0.62f, 0.63f, 0.66f); beard = new Color(0.14f, 0.10f, 0.08f); saddle = new Color(0.55f, 0.10f, 0.10f);
                    helmet = true;
                    break;
            }
            if (riderless && style == RiderStyle.Guard) coat = new Color(0.72f, 0.72f, 0.70f); // Kır

            Material coatM = M(coat), dark = M(new Color(0.10f, 0.08f, 0.07f)), saddleM = M(saddle), leather = M(new Color(0.26f, 0.16f, 0.09f));
            // --- At ---
            Transform h = _visual;
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Capsule, h, new Vector3(0f, 1.22f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.58f, 0.82f, 0.62f), coatM);
            TrainingVisualUtils.CreatePart("Chest", PrimitiveType.Sphere, h, new Vector3(0f, 1.25f, 0.62f), Vector3.zero, new Vector3(0.56f, 0.6f, 0.5f), coatM);
            _neck = new GameObject("NeckPivot").transform;
            _neck.SetParent(h, false);
            _neck.localPosition = new Vector3(0f, 1.42f, 0.72f);
            _neck.localRotation = Quaternion.Euler(-38f, 0f, 0f);
            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cube, _neck, new Vector3(0f, 0f, 0.36f), Vector3.zero, new Vector3(0.26f, 0.36f, 0.78f), coatM);
            TrainingVisualUtils.CreatePart("Mane", PrimitiveType.Cube, _neck, new Vector3(0f, 0.2f, 0.32f), Vector3.zero, new Vector3(0.07f, 0.1f, 0.72f), dark);
            _head = new GameObject("HeadPivot").transform;
            _head.SetParent(_neck, false);
            _head.localPosition = new Vector3(0f, 0f, 0.74f);
            _head.localRotation = Quaternion.Euler(70f, 0f, 0f);
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Cube, _head, new Vector3(0f, 0f, 0.26f), Vector3.zero, new Vector3(0.22f, 0.26f, 0.56f), coatM);
            TrainingVisualUtils.CreatePart("Muzzle", PrimitiveType.Cube, _head, new Vector3(0f, -0.03f, 0.52f), Vector3.zero, new Vector3(0.19f, 0.2f, 0.12f), dark);
            TrainingVisualUtils.CreatePart("EarL", PrimitiveType.Cube, _head, new Vector3(-0.07f, 0.16f, 0.02f), new Vector3(-20f, 0f, -10f), new Vector3(0.05f, 0.14f, 0.06f), coatM);
            TrainingVisualUtils.CreatePart("EarR", PrimitiveType.Cube, _head, new Vector3(0.07f, 0.16f, 0.02f), new Vector3(-20f, 0f, 10f), new Vector3(0.05f, 0.14f, 0.06f), coatM);
            TrainingVisualUtils.CreatePart("Bridle", PrimitiveType.Cube, _head, new Vector3(0f, 0f, 0.36f), Vector3.zero, new Vector3(0.235f, 0.04f, 0.04f), leather);
            TrainingVisualUtils.CreatePart("Tail", PrimitiveType.Cube, h, new Vector3(0f, 1.05f, -0.86f), new Vector3(-25f, 0f, 0f), new Vector3(0.09f, 0.6f, 0.11f), dark);
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0) ? -0.17f : 0.17f;
                float z = (i < 2) ? 0.55f : -0.5f;
                Transform leg = new GameObject("Leg" + i).transform;
                leg.SetParent(h, false);
                leg.localPosition = new Vector3(x, 1.0f, z);
                TrainingVisualUtils.CreatePart("Shank", PrimitiveType.Cube, leg, new Vector3(0f, -0.46f, 0f), Vector3.zero, new Vector3(0.12f, 0.92f, 0.14f), coatM);
                TrainingVisualUtils.CreatePart("Hoof", PrimitiveType.Cube, leg, new Vector3(0f, -0.95f, 0.01f), Vector3.zero, new Vector3(0.14f, 0.1f, 0.16f), dark);
                _legs[i] = leg;
            }
            TrainingVisualUtils.CreatePart("Saddle", PrimitiveType.Cube, h, new Vector3(0f, 1.53f, -0.05f), Vector3.zero, new Vector3(0.62f, 0.08f, 0.62f), saddleM);

            if (riderless) return;

            // --- Binici ---
            _riderRoot = new GameObject("Rider").transform;
            _riderRoot.SetParent(h, false);
            _riderRoot.localPosition = new Vector3(0f, 1.56f, -0.04f);
            Transform rr = _riderRoot;
            Material robeM = M(robe), skin = M(new Color(0.80f, 0.62f, 0.48f)), beardM = M(beard), hatM = M(hat), hatAcc = M(hatAccent);
            Material boots = M(new Color(0.16f, 0.10f, 0.07f));
            Torso = TrainingVisualUtils.CreatePart("Torso", PrimitiveType.Capsule, rr, new Vector3(0f, 0.36f, 0f), Vector3.zero, new Vector3(0.44f, 0.36f, 0.34f), robeM).transform;
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, rr, new Vector3(0f, 0.16f, 0f), Vector3.zero, new Vector3(0.45f, 0.05f, 0.35f), hatAcc);
            TrainingVisualUtils.CreatePart("ThighL", PrimitiveType.Cube, rr, new Vector3(-0.22f, -0.02f, 0.12f), new Vector3(0f, 0f, -22f), new Vector3(0.14f, 0.14f, 0.44f), robeM);
            TrainingVisualUtils.CreatePart("ThighR", PrimitiveType.Cube, rr, new Vector3(0.22f, -0.02f, 0.12f), new Vector3(0f, 0f, 22f), new Vector3(0.14f, 0.14f, 0.44f), robeM);
            TrainingVisualUtils.CreatePart("ShinL", PrimitiveType.Cube, rr, new Vector3(-0.31f, -0.33f, 0.24f), Vector3.zero, new Vector3(0.12f, 0.52f, 0.13f), boots);
            TrainingVisualUtils.CreatePart("ShinR", PrimitiveType.Cube, rr, new Vector3(0.31f, -0.33f, 0.24f), Vector3.zero, new Vector3(0.12f, 0.52f, 0.13f), boots);
            TrainingVisualUtils.CreatePart("ArmL", PrimitiveType.Cube, rr, new Vector3(-0.27f, 0.36f, 0.14f), new Vector3(-40f, 0f, -6f), new Vector3(0.1f, 0.44f, 0.11f), robeM);
            _armR = new GameObject("ArmRPivot").transform;
            _armR.SetParent(rr, false);
            _armR.localPosition = new Vector3(0.27f, 0.56f, 0f);
            _armR.localRotation = Quaternion.Euler(-40f, 0f, 6f);
            TrainingVisualUtils.CreatePart("ArmR", PrimitiveType.Cube, _armR, new Vector3(0f, -0.22f, 0f), Vector3.zero, new Vector3(0.1f, 0.44f, 0.11f), robeM);
            TrainingVisualUtils.CreatePart("HandR", PrimitiveType.Cube, _armR, new Vector3(0f, -0.46f, 0f), Vector3.zero, new Vector3(0.09f, 0.09f, 0.09f), skin);

            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cylinder, rr, new Vector3(0f, 0.66f, 0f), Vector3.zero, new Vector3(0.12f, 0.06f, 0.12f), skin);
            TrainingVisualUtils.CreatePart("HeadR", PrimitiveType.Sphere, rr, new Vector3(0f, 0.8f, 0.01f), Vector3.zero, new Vector3(0.23f, 0.26f, 0.24f), skin);
            TrainingVisualUtils.CreatePart("Beard", PrimitiveType.Cube, rr, new Vector3(0f, 0.7f, 0.1f), new Vector3(10f, 0f, 0f), new Vector3(0.18f, style == RiderStyle.Lala ? 0.2f : style == RiderStyle.OldBey ? 0.24f : 0.12f, 0.08f), beardM);
            if (helmet)
            {
                TrainingVisualUtils.CreatePart("Helmet", PrimitiveType.Sphere, rr, new Vector3(0f, 0.88f, 0f), Vector3.zero, new Vector3(0.25f, 0.24f, 0.25f), M(hat, 0.55f, 0.6f));
                TrainingVisualUtils.CreatePart("Spike", PrimitiveType.Cylinder, rr, new Vector3(0f, 1.02f, 0f), Vector3.zero, new Vector3(0.03f, 0.08f, 0.03f), M(hat, 0.55f, 0.6f));
            }
            else if (kalpak)
            {
                TrainingVisualUtils.CreatePart("Kalpak", PrimitiveType.Cylinder, rr, new Vector3(0f, 0.98f, 0f), Vector3.zero, new Vector3(0.25f, 0.1f, 0.25f), hatM);
            }
            else if (style == RiderStyle.Herald)
            {
                TrainingVisualUtils.CreatePart("Bork", PrimitiveType.Cylinder, rr, new Vector3(0f, 1.02f, -0.02f), new Vector3(-8f, 0f, 0f), new Vector3(0.22f, 0.16f, 0.22f), hatM);
            }
            else if (style == RiderStyle.OldBey)
            {
                // büyük ak kavuk + al külah
                TrainingVisualUtils.CreatePart("Sarik", PrimitiveType.Sphere, rr, new Vector3(0f, 0.97f, 0f), Vector3.zero, new Vector3(0.4f, 0.25f, 0.39f), hatM);
                TrainingVisualUtils.CreatePart("Kulah", PrimitiveType.Cylinder, rr, new Vector3(0f, 1.08f, 0f), Vector3.zero, new Vector3(0.15f, 0.07f, 0.15f), hatAcc);
            }
            else
            {
                // sarık (kavuk) + tepesinde renkli külah
                TrainingVisualUtils.CreatePart("Sarik", PrimitiveType.Sphere, rr, new Vector3(0f, 0.95f, 0f), Vector3.zero, new Vector3(0.33f, 0.2f, 0.32f), hatM);
                TrainingVisualUtils.CreatePart("Kulah", PrimitiveType.Cylinder, rr, new Vector3(0f, 1.03f, 0f), Vector3.zero, new Vector3(0.13f, 0.06f, 0.13f), hatAcc);
            }

            if (style == RiderStyle.Herald || whiteFlag)
            {
                Flag = BattlefieldBanner.Create("Flag", _armR, whiteFlag ? new Color(0.94f, 0.93f, 0.88f) : new Color(0.62f, 0.10f, 0.10f),
                    new Color(0.85f, 0.68f, 0.28f), 3.0f);
                // el hizasından 1.2 m aşağıda dik duran direk (kolun -40° açısında dünya-aşağısı = (0, -0.77, -0.64))
                Flag.transform.localPosition = new Vector3(0f, -0.46f - 0.92f, -0.77f);
                Flag.transform.localRotation = Quaternion.Euler(40f, 0f, -6f);
            }
            else if (style == RiderStyle.AlpAga || style == RiderStyle.Guard || style == RiderStyle.Turgut || style == RiderStyle.OldBey)
            {
                // kınında kılıç
                TrainingVisualUtils.CreatePart("Scabbard", PrimitiveType.Cube, rr, new Vector3(-0.3f, -0.05f, -0.12f), new Vector3(-55f, 0f, 0f),
                    new Vector3(0.05f, 0.8f, 0.07f), M(new Color(0.18f, 0.12f, 0.08f)));
            }
        }

        public void FacePoint(Vector3 p, bool instant = false)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            _targetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            if (instant)
            {
                _yaw = _targetYaw;
                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            }
        }

        public void RideTo(Vector3 p, float speed)
        {
            RidePath(new[] { p }, speed);
        }

        public void RidePath(IList<Vector3> points, float speed)
        {
            _path.Clear();
            for (int i = 0; i < points.Count; i++) _path.Add(points[i]);
            _pathIndex = 0;
            _speed = Mathf.Max(0.3f, speed);
        }

        public void Stop()
        {
            _path.Clear();
            _pathIndex = 0;
        }

        public void Teleport(Vector3 p, float yaw)
        {
            Stop();
            transform.position = BattlefieldWorld.Ground(p);
            _yaw = _targetYaw = yaw;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public void Talk(float seconds)
        {
            _talkTimer = Mathf.Max(_talkTimer, seconds);
        }

        /// <summary>Sağ kolu kaldırır (işaret, sancak kaldırma). angle: -40 dinlenme, -150 tepeye.</summary>
        public void SetArm(float angle)
        {
            if (_armR != null) _armR.localRotation = Quaternion.Euler(angle, 0f, 6f);
        }

        // --- Öksürük ve düşüş (baba; 2026-12-05) ---
        private float _coughTimer, _coughDur = 1f;
        private bool _fallen;
        private float _fallT;
        private Vector3 _fallFrom, _fallTo;
        private Quaternion _fallRotFrom, _fallRotTo;

        public bool Fallen => _fallen;
        /// <summary>Düşmüş binicinin yerdeki yeri (düşmediyse atın yeri).</summary>
        public Vector3 FallenPosition => _fallen ? _fallTo : transform.position;

        /// <summary>Binici eyerde öne silkinerek öksürür.</summary>
        public void Cough(float duration = 1.3f)
        {
            _coughDur = Mathf.Max(0.3f, duration);
            _coughTimer = _coughDur;
        }

        /// <summary>Binici attan yana düşer (kan yok; yüz görünmez, yüzüstü yatar). At yerinde kalır, sonra boş sürülebilir.</summary>
        public void Fall()
        {
            if (_fallen || _riderRoot == null) return;
            _fallen = true;
            _fallT = 0f;
            _riderRoot.SetParent(transform.parent, true);
            _fallFrom = _riderRoot.position;
            _fallTo = BattlefieldWorld.Ground(_fallFrom + transform.right * 1.1f) + Vector3.up * 0.2f;
            _fallRotFrom = _riderRoot.rotation;
            _fallRotTo = Quaternion.Euler(0f, _yaw + 90f, 0f) * Quaternion.Euler(80f, 0f, 0f);
        }

        /// <summary>Düşmüş biniciyi gizler (sahne değişince).</summary>
        public void HideFallenRider()
        {
            if (_fallen && _riderRoot != null) _riderRoot.gameObject.SetActive(false);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool moving = false;
            if (_pathIndex < _path.Count)
            {
                Vector3 pos = transform.position;
                Vector3 target = _path[_pathIndex];
                Vector3 to = target - pos;
                to.y = 0f;
                float dist = to.magnitude;
                float step = _speed * dt;
                if (dist <= step || dist < 0.05f)
                {
                    pos.x = target.x;
                    pos.z = target.z;
                    _pathIndex++;
                }
                else
                {
                    pos += to / dist * step;
                    _targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    moving = true;
                }
                pos.y = BattlefieldWorld.Height(pos.x, pos.z);
                transform.position = pos;
            }

            _yaw = Mathf.MoveTowardsAngle(_yaw, _targetYaw, (moving ? 120f : 80f) * dt);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            _moveBlend = Mathf.MoveTowards(_moveBlend, moving ? 1f : 0f, dt * 3f);
            float rate = _speed > 5f ? 10f : 6.5f;
            if (moving) _phase += dt * rate;

            float gallop = Mathf.Clamp01((_speed - 3f) / 4f);
            for (int i = 0; i < 4; i++)
            {
                if (_legs[i] == null) continue;
                float off = (i == 0 || i == 3) ? 0f : Mathf.PI;
                if (gallop > 0.5f) off = i < 2 ? 0f : Mathf.PI * 0.6f;
                float swing = Mathf.Sin(_phase + off) * (22f + gallop * 14f) * _moveBlend;
                _legs[i].localRotation = Quaternion.Euler(swing, 0f, 0f);
            }
            float bob = Mathf.Abs(Mathf.Sin(_phase)) * (0.04f + gallop * 0.06f) * _moveBlend;
            if (_visual != null) _visual.localPosition = new Vector3(0f, bob, 0f);

            // At başını hafifçe oynatır; binici konuşurken başı sallanır
            float t = Time.time + _seed;
            if (_neck != null) _neck.localRotation = Quaternion.Euler(-38f + Mathf.Sin(t * 0.6f) * 3f + Mathf.Sin(_phase) * 5f * _moveBlend, Mathf.Sin(t * 0.37f) * 4f, 0f);
            if (_fallen && _riderRoot != null)
            {
                if (_fallT < 1f)
                {
                    _fallT = Mathf.Min(1f, _fallT + dt / 0.9f);
                    float k = _fallT * _fallT;
                    _riderRoot.position = Vector3.Lerp(_fallFrom, _fallTo, k) + Vector3.up * Mathf.Sin(_fallT * Mathf.PI) * 0.25f;
                    _riderRoot.rotation = Quaternion.Slerp(_fallRotFrom, _fallRotTo, k);
                }
            }
            else if (_riderRoot != null)
            {
                float pitch = Mathf.Sin(t * 0.8f) * 1.2f;
                if (_coughTimer > 0f)
                {
                    _coughTimer -= dt;
                    float ck = Mathf.Clamp01(1f - _coughTimer / _coughDur);
                    pitch += Mathf.Abs(Mathf.Sin(ck * Mathf.PI * 3f)) * 9f * (1f - ck * 0.5f);
                }

                if (_talkTimer > 0f)
                {
                    _talkTimer -= dt;
                    _talkTime += dt;
                    pitch += Mathf.Sin(_talkTime * 5.2f) * 2.5f;
                }
                _riderRoot.localRotation = Quaternion.Euler(pitch + gallop * 8f * _moveBlend, 0f, 0f);
            }
        }
    }
}
