using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.DivanCouncil
{
    public enum BazaarFigureStyle
    {
        Merchant,
        Baker,
        Townsman,
        Elder,
        RetiredSoldier,
        Woman,
        Porter,
        Child,
        Thief
    }

    /// <summary>
    /// Çarşı halkı: DivanCall'daki DivanFigure ile aynı üslup (kapsül gövde + küre baş, düz dönem renkleri: kök boya kırmızısı,
    /// çivit, safran, ham keten, zeytin), ama sade halk kıyafetleriyle: esnaf (önlüklü, sarıklı), fırıncı (ak önlük, ak takke),
    /// ak sakallı ihtiyar, emekli asker (eski börk), feraceli kadın, sırtında küfe taşıyan hamal, çocuk ve başlıklı yankesici.
    /// Yürür (yol noktalarını döngüyle izleyebilir), konuşurken başını sallar, elini uzatır, iteklenince sendeler, oturur.
    /// </summary>
    public class BazaarFigure : MonoBehaviour
    {
        private float _h = 1.72f;
        private Transform _visual, _legL, _legR, _armL, _armR, _headPivot;
        private Transform _glint;

        private readonly List<Vector3> _path = new List<Vector3>();
        private int _pathIndex;
        private bool _loop;
        private float _pause;
        private float _speed = 1.1f;
        private float _walkPhase, _walkBlend;
        private float _yaw, _targetYaw;
        private bool _look;
        private Vector3 _lookPoint;

        private float _talkTimer, _talkTime;
        private float _nodTimer, _nodDuration = 1f;
        private float _reach, _reachTarget;
        private float _stagger;
        private float _wave;
        private float _sit;
        private float _seed;

        public float Height => _h;
        public bool IsWalking => _pathIndex < _path.Count;
        public Vector3 HeadPosition => _headPivot != null ? _headPivot.position + Vector3.up * (_h * 0.07f) : transform.position + Vector3.up * _h;

        public static BazaarFigure Create(string name, BazaarFigureStyle style, Vector3 groundPos, Transform parent, int variant = 0)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, true);
            go.transform.position = groundPos;
            BazaarFigure f = go.AddComponent<BazaarFigure>();
            f._seed = Random.Range(0f, 10f);
            switch (style)
            {
                case BazaarFigureStyle.Child: f._h = 1.22f; break;
                case BazaarFigureStyle.Elder: f._h = 1.64f; break;
                case BazaarFigureStyle.Woman: f._h = 1.62f + (variant % 2) * 0.03f; break;
                case BazaarFigureStyle.Thief: f._h = 1.74f; break;
                default: f._h = 1.68f + (Mathf.Abs(variant) % 3) * 0.04f; break;
            }
            f.Build(style, variant);
            return f;
        }

        // ------------------------------------------------------------------
        // Görünüm
        // ------------------------------------------------------------------
        private static readonly Color[] RobePalette =
        {
            new Color(0.52f, 0.20f, 0.15f), // kök boya kırmızısı
            new Color(0.20f, 0.24f, 0.38f), // çivit
            new Color(0.62f, 0.48f, 0.22f), // safran-hardal
            new Color(0.70f, 0.64f, 0.52f), // ham keten
            new Color(0.36f, 0.38f, 0.22f), // zeytin
            new Color(0.42f, 0.30f, 0.20f), // ceviz kabuğu
            new Color(0.30f, 0.20f, 0.26f)  // mürdüm
        };

        private void Build(BazaarFigureStyle style, int variant)
        {
            float H = _h;
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);

            int v = Mathf.Abs(variant);
            Color robe = RobePalette[v % RobePalette.Length];
            Color sash = RobePalette[(v + 3) % RobePalette.Length] * 1.1f;
            Color legs = new Color(0.20f, 0.15f, 0.10f);
            Color hat = new Color(0.90f, 0.87f, 0.78f);
            Color hatAccent = RobePalette[(v + 1) % RobePalette.Length];
            Color beard = v % 3 == 0 ? new Color(0.18f, 0.13f, 0.10f) : new Color(0.30f, 0.22f, 0.15f);
            bool hasBeard = true;
            bool apron = false;
            Color apronColor = new Color(0.86f, 0.82f, 0.72f);

            switch (style)
            {
                case BazaarFigureStyle.Merchant:
                    apron = true; apronColor = new Color(0.62f, 0.54f, 0.40f);
                    break;
                case BazaarFigureStyle.Baker:
                    robe = new Color(0.56f, 0.46f, 0.32f); apron = true; apronColor = new Color(0.92f, 0.89f, 0.80f);
                    hat = new Color(0.94f, 0.92f, 0.86f);
                    break;
                case BazaarFigureStyle.Elder:
                    robe = new Color(0.46f, 0.43f, 0.38f); sash = new Color(0.30f, 0.26f, 0.20f);
                    beard = new Color(0.88f, 0.87f, 0.84f); hat = new Color(0.93f, 0.92f, 0.88f);
                    break;
                case BazaarFigureStyle.RetiredSoldier:
                    robe = new Color(0.22f, 0.26f, 0.40f); sash = new Color(0.50f, 0.16f, 0.13f);
                    hat = new Color(0.82f, 0.78f, 0.70f); beard = new Color(0.55f, 0.53f, 0.50f);
                    break;
                case BazaarFigureStyle.Woman:
                    hasBeard = false;
                    robe = v % 2 == 0 ? new Color(0.30f, 0.34f, 0.44f) : new Color(0.44f, 0.30f, 0.26f);
                    hat = new Color(0.90f, 0.88f, 0.82f);
                    break;
                case BazaarFigureStyle.Porter:
                    robe = new Color(0.54f, 0.46f, 0.34f); sash = new Color(0.40f, 0.20f, 0.14f);
                    hat = new Color(0.44f, 0.24f, 0.16f);
                    break;
                case BazaarFigureStyle.Child:
                    hasBeard = false;
                    hat = new Color(0.58f, 0.16f, 0.14f);
                    break;
                case BazaarFigureStyle.Thief:
                    robe = new Color(0.17f, 0.15f, 0.14f); sash = new Color(0.36f, 0.16f, 0.12f);
                    legs = new Color(0.12f, 0.10f, 0.09f); hat = new Color(0.22f, 0.19f, 0.17f);
                    beard = new Color(0.12f, 0.09f, 0.07f);
                    break;
            }

            Material robeMat = TrainingVisualUtils.CreateMaterial(robe, 0.12f);
            Material robeDarkMat = TrainingVisualUtils.CreateMaterial(new Color(robe.r * 0.62f, robe.g * 0.62f, robe.b * 0.62f, 1f), 0.1f);
            Material sashMat = TrainingVisualUtils.CreateMaterial(new Color(Mathf.Clamp01(sash.r), Mathf.Clamp01(sash.g), Mathf.Clamp01(sash.b), 1f), 0.2f);
            Material legMat = TrainingVisualUtils.CreateMaterial(legs, 0.1f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.62f, 0.48f), 0.3f);
            Material hatMat = TrainingVisualUtils.CreateMaterial(hat, 0.15f);
            Material hatAccentMat = TrainingVisualUtils.CreateMaterial(hatAccent, 0.2f);
            Material beardMat = TrainingVisualUtils.CreateMaterial(beard, 0.1f);
            Material eyeMat = TrainingVisualUtils.CreateMaterial(new Color(0.06f, 0.05f, 0.05f), 0.6f);
            Material bootMat = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.12f, 0.08f), 0.25f);

            // Bacaklar (kalçada pivot)
            float hipY = H * 0.48f;
            _legL = Pivot("Leg_L", _visual, new Vector3(-H * 0.055f, hipY, 0f));
            _legR = Pivot("Leg_R", _visual, new Vector3(H * 0.055f, hipY, 0f));
            foreach (Transform leg in new[] { _legL, _legR })
            {
                Part("Leg", PrimitiveType.Capsule, leg, new Vector3(0f, -H * 0.235f, 0f), Vector3.zero, new Vector3(H * 0.085f, H * 0.24f, H * 0.085f), legMat);
                Part("Shoe", PrimitiveType.Cube, leg, new Vector3(0f, -H * 0.465f, H * 0.03f), Vector3.zero, new Vector3(H * 0.07f, H * 0.04f, H * 0.13f), bootMat);
            }

            // Gövde + entari eteği (kadında yere kadar ferace)
            bool longRobe = style == BazaarFigureStyle.Woman || style == BazaarFigureStyle.Elder;
            Part("Torso", PrimitiveType.Capsule, _visual, new Vector3(0f, H * 0.66f, 0f), Vector3.zero, new Vector3(H * 0.24f, H * 0.2f, H * 0.17f), robeMat);
            Part("Skirt", PrimitiveType.Cylinder, _visual,
                new Vector3(0f, longRobe ? H * 0.3f : H * 0.38f, 0f), Vector3.zero,
                new Vector3(H * 0.26f, longRobe ? H * 0.23f : H * 0.15f, H * 0.2f), robeMat);
            if (style != BazaarFigureStyle.Woman)
            {
                Part("Sash", PrimitiveType.Cylinder, _visual, new Vector3(0f, H * 0.52f, 0f), Vector3.zero, new Vector3(H * 0.255f, H * 0.028f, H * 0.19f), sashMat);
            }
            if (apron)
            {
                Material apronMat = TrainingVisualUtils.CreateMaterial(apronColor, 0.08f);
                Part("Apron", PrimitiveType.Cube, _visual, new Vector3(0f, H * 0.38f, H * 0.1f), new Vector3(-3f, 0f, 0f), new Vector3(H * 0.2f, H * 0.3f, H * 0.012f), apronMat);
            }

            switch (style)
            {
                case BazaarFigureStyle.Elder:
                    // Baston
                    Part("Cane", PrimitiveType.Cylinder, _visual, new Vector3(H * 0.2f, H * 0.3f, H * 0.12f), new Vector3(6f, 0f, -4f),
                        new Vector3(H * 0.018f, H * 0.3f, H * 0.018f), TrainingVisualUtils.CreateMaterial(new Color(0.32f, 0.22f, 0.12f), 0.3f));
                    break;
                case BazaarFigureStyle.Porter:
                {
                    // Sırtta küfe (semer + sepet)
                    Material wicker = TrainingVisualUtils.CreateMaterial(new Color(0.58f, 0.46f, 0.28f), 0.1f);
                    Part("Semer", PrimitiveType.Cube, _visual, new Vector3(0f, H * 0.64f, -H * 0.12f), new Vector3(8f, 0f, 0f), new Vector3(H * 0.24f, H * 0.3f, H * 0.06f), robeDarkMat);
                    Part("Kufe", PrimitiveType.Cylinder, _visual, new Vector3(0f, H * 0.78f, -H * 0.2f), new Vector3(10f, 0f, 0f), new Vector3(H * 0.22f, H * 0.16f, H * 0.18f), wicker);
                    Part("Load", PrimitiveType.Sphere, _visual, new Vector3(0f, H * 0.93f, -H * 0.2f), Vector3.zero, new Vector3(H * 0.2f, H * 0.1f, H * 0.17f),
                        TrainingVisualUtils.CreateMaterial(new Color(0.64f, 0.56f, 0.38f), 0.1f));
                    break;
                }
                case BazaarFigureStyle.Woman:
                    // Ferace yakası
                    Part("Collar", PrimitiveType.Cylinder, _visual, new Vector3(0f, H * 0.8f, 0f), Vector3.zero, new Vector3(H * 0.2f, H * 0.03f, H * 0.16f), robeDarkMat);
                    break;
                case BazaarFigureStyle.Thief:
                    // Kısa pelerin
                    Part("Cape", PrimitiveType.Cube, _visual, new Vector3(0f, H * 0.6f, -H * 0.09f), new Vector3(5f, 0f, 0f), new Vector3(H * 0.27f, H * 0.42f, H * 0.03f), robeDarkMat);
                    break;
            }

            // Kollar (omuzda pivot)
            _armL = Pivot("Arm_L", _visual, new Vector3(-H * 0.145f, H * 0.8f, 0f));
            _armR = Pivot("Arm_R", _visual, new Vector3(H * 0.145f, H * 0.8f, 0f));
            foreach (Transform arm in new[] { _armL, _armR })
            {
                Part("Arm", PrimitiveType.Capsule, arm, new Vector3(0f, -H * 0.15f, 0f), Vector3.zero, new Vector3(H * 0.068f, H * 0.16f, H * 0.068f), robeMat);
                Part("Hand", PrimitiveType.Sphere, arm, new Vector3(0f, -H * 0.31f, 0f), Vector3.zero, Vector3.one * (H * 0.05f), skinMat);
            }
            if (style == BazaarFigureStyle.Thief)
            {
                // Uzanan elde küçük, pirinç bir parıltı (yaklaştıkça büyür; kesene uzandığının işareti)
                Material glint = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.84f, 0.5f), 0.8f, 0.6f, new Color(0.9f, 0.62f, 0.25f));
                _glint = Part("Glint", PrimitiveType.Sphere, _armR, new Vector3(0f, -H * 0.33f, 0f), Vector3.zero, Vector3.one * 0.001f, glint).transform;
            }

            // Baş
            _headPivot = Pivot("HeadPivot", _visual, new Vector3(0f, H * 0.86f, 0f));
            Part("Neck", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.01f, 0f), Vector3.zero, new Vector3(H * 0.05f, H * 0.02f, H * 0.05f), skinMat);
            Part("Head", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.065f, 0f), Vector3.zero, new Vector3(H * 0.115f, H * 0.13f, H * 0.115f), skinMat);
            Part("Nose", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.06f, H * 0.058f), Vector3.zero, Vector3.one * (H * 0.022f), skinMat);
            Part("Eye_L", PrimitiveType.Sphere, _headPivot, new Vector3(-H * 0.022f, H * 0.08f, H * 0.05f), Vector3.zero, Vector3.one * (H * 0.013f), eyeMat);
            Part("Eye_R", PrimitiveType.Sphere, _headPivot, new Vector3(H * 0.022f, H * 0.08f, H * 0.05f), Vector3.zero, Vector3.one * (H * 0.013f), eyeMat);
            if (hasBeard && style != BazaarFigureStyle.Thief)
            {
                float len = style == BazaarFigureStyle.Elder ? 1.3f : 0.85f;
                Part("Beard", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * (0.035f - 0.012f * len), H * 0.04f), Vector3.zero,
                    new Vector3(H * 0.09f, H * 0.08f * len, H * 0.06f), beardMat);
            }
            if (hasBeard)
            {
                Part("Moustache", PrimitiveType.Cube, _headPivot, new Vector3(0f, H * 0.043f, H * 0.056f), Vector3.zero,
                    new Vector3(H * (style == BazaarFigureStyle.RetiredSoldier ? 0.075f : 0.045f), H * 0.009f, H * 0.009f), beardMat);
            }

            // Başlık
            switch (style)
            {
                case BazaarFigureStyle.Baker:
                case BazaarFigureStyle.Child:
                    Part("Takke", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.12f, -H * 0.005f), Vector3.zero, new Vector3(H * 0.11f, H * 0.04f, H * 0.11f), hatMat);
                    break;
                case BazaarFigureStyle.RetiredSoldier:
                    // Eski, solmuş börk
                    Part("Bork", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.17f, -H * 0.01f), new Vector3(-6f, 0f, 0f), new Vector3(H * 0.11f, H * 0.08f, H * 0.11f), hatMat);
                    Part("BorkBand", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.11f, 0f), Vector3.zero, new Vector3(H * 0.118f, H * 0.012f, H * 0.118f), sashMat);
                    break;
                case BazaarFigureStyle.Woman:
                    // Yemeni ve yaşmak: başı ve çeneyi saran açık renk örtü
                    Part("Yemeni", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.075f, -H * 0.008f), Vector3.zero, new Vector3(H * 0.135f, H * 0.15f, H * 0.13f), hatMat);
                    Part("Yasmak", PrimitiveType.Cube, _headPivot, new Vector3(0f, H * 0.035f, H * 0.052f), Vector3.zero, new Vector3(H * 0.1f, H * 0.05f, H * 0.03f), hatMat);
                    break;
                case BazaarFigureStyle.Porter:
                    Part("Kece", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.12f, 0f), Vector3.zero, new Vector3(H * 0.13f, H * 0.07f, H * 0.13f), hatMat);
                    break;
                case BazaarFigureStyle.Thief:
                    // Başlık + yüzü yarı örten atkı
                    Part("Hood", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.085f, -H * 0.012f), Vector3.zero, new Vector3(H * 0.14f, H * 0.15f, H * 0.14f), hatMat);
                    Part("Scarf", PrimitiveType.Cube, _headPivot, new Vector3(0f, H * 0.035f, H * 0.05f), Vector3.zero, new Vector3(H * 0.1f, H * 0.045f, H * 0.035f), sashMat);
                    break;
                default:
                    // Sarık
                    Part("Sarik", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.13f, 0f), Vector3.zero, new Vector3(H * 0.15f, H * 0.09f, H * 0.15f), hatMat);
                    Part("SarikTop", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.165f, 0f), Vector3.zero, new Vector3(H * 0.062f, H * 0.022f, H * 0.062f), hatAccentMat);
                    break;
            }
        }

        private static Transform Pivot(string name, Transform parent, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
        {
            return TrainingVisualUtils.CreatePart(name, type, parent, pos, euler, scale, mat);
        }

        // ------------------------------------------------------------------
        // Komutlar
        // ------------------------------------------------------------------
        public void FacePoint(Vector3 worldPoint, bool instant)
        {
            Vector3 d = worldPoint - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            _targetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            if (instant)
            {
                _yaw = _targetYaw;
                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            }
        }

        public void SetLookAt(bool on, Vector3 point)
        {
            _look = on;
            _lookPoint = point;
        }

        /// <summary>Noktaları sırayla yürür; loop ise sona gelince baştan alır (her köşede kısa bir duraklama).</summary>
        public void WalkPath(IList<Vector3> points, float speed, bool loop)
        {
            _path.Clear();
            for (int i = 0; i < points.Count; i++) _path.Add(points[i]);
            _pathIndex = 0;
            _loop = loop;
            _speed = Mathf.Max(0.2f, speed);
        }

        public void WalkTo(Vector3 point, float speed)
        {
            WalkPath(new[] { point }, speed, false);
        }

        public void StopWalking()
        {
            _path.Clear();
            _pathIndex = 0;
            _loop = false;
        }

        /// <summary>Anında yer değiştirir (yürüme durur).</summary>
        public void PlaceAt(Vector3 groundPos)
        {
            StopWalking();
            transform.position = groundPos;
        }

        public void TalkFor(float seconds)
        {
            _talkTimer = Mathf.Max(_talkTimer, seconds);
        }

        public void Nod(float duration = 0.9f)
        {
            _nodDuration = Mathf.Max(0.2f, duration);
            _nodTimer = _nodDuration;
        }

        /// <summary>Sağ eli öne uzatır (0 = yanda, 1 = tam uzanmış). Yankesicide elin parıltısı da büyür.</summary>
        public void SetReach(float amount01, bool instant = false)
        {
            _reachTarget = Mathf.Clamp01(amount01);
            if (instant) _reach = _reachTarget;
        }

        /// <summary>İteklenip sendeler (gövde geriye yatar, sonra toparlanır).</summary>
        public void Stagger()
        {
            _stagger = 1f;
        }

        /// <summary>Elini sallayıp çağırır (yaşlı adamın "imdat" işareti).</summary>
        public void Wave(float seconds)
        {
            _wave = Mathf.Max(_wave, seconds);
        }

        /// <summary>Oturur (anında): pivot verilen yüzey noktasına iner.</summary>
        public void SitAt(Vector3 seatPoint, Vector3 faceToward)
        {
            StopWalking();
            transform.position = seatPoint;
            FacePoint(faceToward, true);
            _sit = 1f;
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------
        private void Update()
        {
            float dt = Time.deltaTime;
            bool moving = false;

            if (_pause > 0f)
            {
                _pause -= dt;
            }
            else if (_pathIndex < _path.Count)
            {
                Vector3 pos = transform.position;
                Vector3 target = _path[_pathIndex];
                Vector3 to = target - pos;
                to.y = 0f;
                float dist = to.magnitude;
                float step = _speed * dt;
                if (dist <= step || dist < 0.02f)
                {
                    transform.position = new Vector3(target.x, pos.y, target.z);
                    _pathIndex++;
                    if (_pathIndex >= _path.Count && _loop)
                    {
                        _pathIndex = 0;
                        _pause = 1.5f + Mathf.PerlinNoise(_seed, Time.time * 0.1f) * 3f;
                    }
                }
                else
                {
                    transform.position = pos + to / dist * step;
                    _targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    moving = true;
                }
            }
            else if (_look)
            {
                Vector3 d = _lookPoint - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.04f) _targetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }

            _yaw = Mathf.MoveTowardsAngle(_yaw, _targetYaw, (moving ? 260f : 150f) * dt);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            _walkBlend = Mathf.MoveTowards(_walkBlend, moving ? 1f : 0f, dt * 4f);
            if (moving) _walkPhase += dt * _speed * 4.6f;
            _reach = Mathf.MoveTowards(_reach, _reachTarget, dt * 4f);
            if (_stagger > 0f) _stagger = Mathf.Max(0f, _stagger - dt * 1.8f);
            if (_wave > 0f) _wave -= dt;

            ApplyPose(dt);
        }

        private void ApplyPose(float dt)
        {
            float H = _h;
            float t = Time.time + _seed;

            float swing = Mathf.Sin(_walkPhase) * 26f * _walkBlend;
            float sitLeg = -86f * _sit;
            if (_legL != null) _legL.localRotation = Quaternion.Euler(Mathf.Lerp(swing, sitLeg, _sit), 0f, 0f);
            if (_legR != null) _legR.localRotation = Quaternion.Euler(Mathf.Lerp(-swing, sitLeg, _sit), 0f, 0f);

            float armSwing = -swing * 0.7f;
            float talkArm = _talkTimer > 0f ? (Mathf.Sin(_talkTime * 2.1f) * 0.5f + 0.5f) * -28f : 0f;
            float right = Mathf.Lerp(armSwing + talkArm - 30f * _sit, -84f, Mathf.SmoothStep(0f, 1f, _reach));
            float left = -armSwing - 30f * _sit;
            if (_wave > 0f)
            {
                left = -150f + Mathf.Sin(t * 9f) * 18f;
            }
            if (_armL != null) _armL.localRotation = Quaternion.Euler(left, 0f, -4f);
            if (_armR != null) _armR.localRotation = Quaternion.Euler(right, 0f, 4f);

            if (_glint != null)
            {
                float g = _reach * (0.75f + 0.25f * Mathf.Sin(t * 14f));
                _glint.localScale = Vector3.one * (H * 0.06f * g + 0.001f);
            }

            // Gövde: yürürken iner-kalkar, otururken iner, iteklenince geriye yatar, elini uzatınca öne eğilir
            float bob = Mathf.Abs(Mathf.Sin(_walkPhase)) * H * 0.018f * _walkBlend;
            float breathe = Mathf.Sin(t * 1.3f) * H * 0.003f;
            float stagger = Mathf.Sin(_stagger * Mathf.PI) * -22f;
            float lean = _reach * 10f;
            if (_visual != null)
            {
                _visual.localPosition = new Vector3(0f, bob + breathe - H * 0.46f * _sit, -Mathf.Sin(_stagger * Mathf.PI) * 0.25f);
                _visual.localRotation = Quaternion.Euler(lean + stagger, 0f, 0f);
            }

            if (_headPivot != null)
            {
                float pitch = Mathf.Sin(t * 0.8f) * 1.5f;
                float yaw = Mathf.Sin(t * 0.23f) * 6f;
                if (_talkTimer > 0f)
                {
                    _talkTimer -= dt;
                    _talkTime += dt;
                    pitch += Mathf.Sin(_talkTime * 5.2f) * 3f + Mathf.Sin(_talkTime * 1.7f) * 2f;
                    yaw += Mathf.Sin(_talkTime * 0.9f) * 6f;
                }
                if (_nodTimer > 0f)
                {
                    _nodTimer -= dt;
                    float k = 1f - Mathf.Clamp01(_nodTimer / _nodDuration);
                    pitch += Mathf.Sin(k * Mathf.PI) * 16f;
                }
                _headPivot.localRotation = Quaternion.Euler(pitch, yaw, 0f);
            }
        }
    }
}
