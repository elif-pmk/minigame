using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.Stable
{
    public enum StableFigureStyle
    {
        Farmer,
        Lord,
        ElderBrother,
        YoungerBrother
    }

    /// <summary>
    /// Ahır sahnesinin ayakta duran prosedürel insan figürü (diğer oyunlardaki kapsül gövde + küre baş üslubunda,
    /// ama yürüyebilsin diye bacak ve kollar ayrı pivotlu). Yürürken bacak/kol sallar, hafifçe iner-kalkar;
    /// konuşurken başını sallar, işaret ederken sağ kolunu kaldırır.
    /// Lord baba: koyu kırmızı kaftan, kürk yaka, sorguçlu büyük kavuk, sakal. Büyük abi: yeşil kaftan, kavuk, kılıç.
    /// Küçük abi: lacivert kaftan, kırmızı börk, hançer. Çiftçi: keten gömlek, kahverengi yelek, keçe külah, önlük.
    /// </summary>
    public class StableFigure : MonoBehaviour
    {
        private float _h = 1.75f;
        private Transform _visual;
        private Transform _legL, _legR, _armL, _armR, _headPivot;

        private readonly List<Vector3> _path = new List<Vector3>();
        private int _pathIndex;
        private float _speed = 1.3f;
        private float _walkPhase;
        private float _walkBlend;
        private float _yaw;
        private float _targetYaw;
        private bool _look;
        private Vector3 _lookPoint;

        private float _nodTimer, _nodDuration = 1f;
        private float _pointTimer, _pointDuration = 1f;
        private float _seed;

        public bool IsWalking => _pathIndex < _path.Count;
        public float Height => _h;
        public Vector3 HeadPosition => _headPivot != null ? _headPivot.position + Vector3.up * (_h * 0.07f) : transform.position + Vector3.up * (_h * 0.92f);

        public static StableFigure Create(string name, StableFigureStyle style, Vector3 groundPos, Transform parent)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, true);
            go.transform.position = groundPos;
            StableFigure f = go.AddComponent<StableFigure>();
            f._seed = Random.Range(0f, 10f);
            switch (style)
            {
                case StableFigureStyle.Lord: f._h = 1.86f; break;
                case StableFigureStyle.ElderBrother: f._h = 1.74f; break;
                case StableFigureStyle.YoungerBrother: f._h = 1.58f; break;
                default: f._h = 1.72f; break;
            }
            f.Build(style);
            return f;
        }

        // ------------------------------------------------------------------
        // Görünüm
        // ------------------------------------------------------------------
        private void Build(StableFigureStyle style)
        {
            float H = _h;
            GameObject visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(transform, false);
            _visual = visualGo.transform;

            Color robe, robeDark, sash, legs, hatMain, hatAccent, beard;
            bool longRobe = true;
            bool hasBeard = false;
            switch (style)
            {
                case StableFigureStyle.Lord:
                    robe = new Color(0.50f, 0.10f, 0.11f); robeDark = new Color(0.30f, 0.06f, 0.07f);
                    sash = new Color(0.80f, 0.62f, 0.24f); legs = new Color(0.20f, 0.12f, 0.08f);
                    hatMain = new Color(0.95f, 0.93f, 0.88f); hatAccent = new Color(0.80f, 0.62f, 0.24f);
                    beard = new Color(0.22f, 0.16f, 0.12f); hasBeard = true;
                    break;
                case StableFigureStyle.ElderBrother:
                    robe = new Color(0.16f, 0.34f, 0.24f); robeDark = new Color(0.10f, 0.22f, 0.15f);
                    sash = new Color(0.72f, 0.56f, 0.24f); legs = new Color(0.18f, 0.12f, 0.08f);
                    hatMain = new Color(0.93f, 0.91f, 0.85f); hatAccent = new Color(0.16f, 0.34f, 0.24f);
                    beard = new Color(0.20f, 0.14f, 0.10f);
                    break;
                case StableFigureStyle.YoungerBrother:
                    robe = new Color(0.16f, 0.22f, 0.45f); robeDark = new Color(0.10f, 0.14f, 0.30f);
                    sash = new Color(0.85f, 0.75f, 0.50f); legs = new Color(0.18f, 0.12f, 0.08f);
                    hatMain = new Color(0.62f, 0.12f, 0.12f); hatAccent = new Color(0.85f, 0.75f, 0.50f);
                    beard = new Color(0.20f, 0.14f, 0.10f);
                    break;
                default: // Çiftçi
                    robe = new Color(0.80f, 0.74f, 0.60f); robeDark = new Color(0.42f, 0.28f, 0.16f);
                    sash = new Color(0.55f, 0.18f, 0.14f); legs = new Color(0.30f, 0.24f, 0.18f);
                    hatMain = new Color(0.40f, 0.30f, 0.20f); hatAccent = new Color(0.30f, 0.22f, 0.15f);
                    beard = new Color(0.45f, 0.42f, 0.38f); hasBeard = true; longRobe = false;
                    break;
            }

            Material robeMat = TrainingVisualUtils.CreateMaterial(robe, 0.15f);
            Material robeDarkMat = TrainingVisualUtils.CreateMaterial(robeDark, 0.12f);
            Material sashMat = TrainingVisualUtils.CreateMaterial(sash, 0.4f, style == StableFigureStyle.Farmer ? 0f : 0.25f);
            Material legMat = TrainingVisualUtils.CreateMaterial(legs, 0.12f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.62f, 0.48f), 0.3f);
            Material hatMat = TrainingVisualUtils.CreateMaterial(hatMain, 0.2f);
            Material hatAccentMat = TrainingVisualUtils.CreateMaterial(hatAccent, 0.3f, style == StableFigureStyle.Lord ? 0.4f : 0f);
            Material beardMat = TrainingVisualUtils.CreateMaterial(beard, 0.1f);
            Material eyeMat = TrainingVisualUtils.CreateMaterial(new Color(0.06f, 0.05f, 0.05f), 0.6f);
            Material bootMat = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.10f, 0.07f), 0.3f);

            // Bacaklar (kalçada pivot)
            float hipY = H * 0.48f;
            _legL = MakePivot("Leg_L", _visual, new Vector3(-H * 0.055f, hipY, 0f));
            _legR = MakePivot("Leg_R", _visual, new Vector3(H * 0.055f, hipY, 0f));
            foreach (Transform leg in new[] { _legL, _legR })
            {
                TrainingVisualUtils.CreatePart("Leg", PrimitiveType.Capsule, leg,
                    new Vector3(0f, -H * 0.235f, 0f), Vector3.zero, new Vector3(H * 0.085f, H * 0.24f, H * 0.085f), legMat);
                TrainingVisualUtils.CreatePart("Boot", PrimitiveType.Cube, leg,
                    new Vector3(0f, -H * 0.465f, H * 0.03f), Vector3.zero, new Vector3(H * 0.07f, H * 0.04f, H * 0.13f), bootMat);
            }

            // Gövde
            TrainingVisualUtils.CreatePart("Torso", PrimitiveType.Capsule, _visual,
                new Vector3(0f, H * 0.66f, 0f), Vector3.zero, new Vector3(H * 0.25f, H * 0.2f, H * 0.18f), robeMat);
            if (longRobe)
            {
                // Uzun kaftan eteği (dizlerin altına iner)
                TrainingVisualUtils.CreatePart("Skirt", PrimitiveType.Cylinder, _visual,
                    new Vector3(0f, H * 0.36f, 0f), Vector3.zero, new Vector3(H * 0.27f, H * 0.17f, H * 0.21f), robeMat);
                TrainingVisualUtils.CreatePart("RobeFront", PrimitiveType.Cube, _visual,
                    new Vector3(0f, H * 0.5f, H * 0.1f), Vector3.zero, new Vector3(H * 0.035f, H * 0.62f, H * 0.012f), sashMat);
            }
            else
            {
                // Çiftçi: kısa gömlek eteği, yelek ve önlük
                TrainingVisualUtils.CreatePart("Tunic", PrimitiveType.Cylinder, _visual,
                    new Vector3(0f, H * 0.47f, 0f), Vector3.zero, new Vector3(H * 0.25f, H * 0.06f, H * 0.19f), robeMat);
                TrainingVisualUtils.CreatePart("Vest", PrimitiveType.Capsule, _visual,
                    new Vector3(0f, H * 0.68f, -H * 0.005f), Vector3.zero, new Vector3(H * 0.262f, H * 0.15f, H * 0.19f), robeDarkMat);
                TrainingVisualUtils.CreatePart("Apron", PrimitiveType.Cube, _visual,
                    new Vector3(0f, H * 0.42f, H * 0.1f), new Vector3(-6f, 0f, 0f), new Vector3(H * 0.2f, H * 0.24f, H * 0.012f),
                    TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.56f, 0.44f), 0.08f));
            }
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, _visual,
                new Vector3(0f, H * 0.52f, 0f), Vector3.zero, new Vector3(H * 0.265f, H * 0.025f, H * 0.195f), sashMat);

            if (style == StableFigureStyle.Lord)
            {
                // Kürk yaka + uzun üst kaftan (arkada, koyu)
                Material fur = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.25f, 0.16f), 0.05f);
                TrainingVisualUtils.CreatePart("FurCollar", PrimitiveType.Cylinder, _visual,
                    new Vector3(0f, H * 0.82f, 0f), Vector3.zero, new Vector3(H * 0.3f, H * 0.03f, H * 0.23f), fur);
                TrainingVisualUtils.CreatePart("OverRobe", PrimitiveType.Cube, _visual,
                    new Vector3(0f, H * 0.5f, -H * 0.085f), new Vector3(4f, 0f, 0f), new Vector3(H * 0.27f, H * 0.62f, H * 0.03f), robeDarkMat);
            }
            else if (style == StableFigureStyle.ElderBrother)
            {
                // Belde kılıç (sol yan)
                Material steel = TrainingVisualUtils.CreateMaterial(new Color(0.25f, 0.18f, 0.12f), 0.4f, 0.2f);
                TrainingVisualUtils.CreatePart("Sword", PrimitiveType.Cube, _visual,
                    new Vector3(-H * 0.15f, H * 0.4f, H * 0.02f), new Vector3(20f, 0f, -8f), new Vector3(H * 0.025f, H * 0.4f, H * 0.04f), steel);
                TrainingVisualUtils.CreatePart("SwordHilt", PrimitiveType.Cube, _visual,
                    new Vector3(-H * 0.135f, H * 0.6f, H * 0.09f), new Vector3(20f, 0f, -8f), new Vector3(H * 0.07f, H * 0.012f, H * 0.012f), sashMat);
            }
            else if (style == StableFigureStyle.YoungerBrother)
            {
                // Kuşakta hançer
                TrainingVisualUtils.CreatePart("Dagger", PrimitiveType.Cube, _visual,
                    new Vector3(H * 0.05f, H * 0.52f, H * 0.11f), new Vector3(0f, 0f, 25f), new Vector3(H * 0.022f, H * 0.12f, H * 0.02f), sashMat);
            }

            // Kollar (omuzda pivot)
            _armL = MakePivot("Arm_L", _visual, new Vector3(-H * 0.15f, H * 0.8f, 0f));
            _armR = MakePivot("Arm_R", _visual, new Vector3(H * 0.15f, H * 0.8f, 0f));
            foreach (Transform arm in new[] { _armL, _armR })
            {
                TrainingVisualUtils.CreatePart("Arm", PrimitiveType.Capsule, arm,
                    new Vector3(0f, -H * 0.15f, 0f), Vector3.zero, new Vector3(H * 0.07f, H * 0.16f, H * 0.07f), robeMat);
                TrainingVisualUtils.CreatePart("Hand", PrimitiveType.Sphere, arm,
                    new Vector3(0f, -H * 0.31f, 0f), Vector3.zero, Vector3.one * (H * 0.05f), skinMat);
            }

            // Baş
            _headPivot = MakePivot("HeadPivot", _visual, new Vector3(0f, H * 0.86f, 0f));
            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cylinder, _headPivot,
                new Vector3(0f, H * 0.01f, 0f), Vector3.zero, new Vector3(H * 0.05f, H * 0.02f, H * 0.05f), skinMat);
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, H * 0.065f, 0f), Vector3.zero, new Vector3(H * 0.115f, H * 0.13f, H * 0.115f), skinMat);
            TrainingVisualUtils.CreatePart("Nose", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, H * 0.06f, H * 0.058f), Vector3.zero, Vector3.one * (H * 0.022f), skinMat);
            TrainingVisualUtils.CreatePart("Eye_L", PrimitiveType.Sphere, _headPivot,
                new Vector3(-H * 0.022f, H * 0.08f, H * 0.05f), Vector3.zero, Vector3.one * (H * 0.013f), eyeMat);
            TrainingVisualUtils.CreatePart("Eye_R", PrimitiveType.Sphere, _headPivot,
                new Vector3(H * 0.022f, H * 0.08f, H * 0.05f), Vector3.zero, Vector3.one * (H * 0.013f), eyeMat);
            if (hasBeard)
            {
                TrainingVisualUtils.CreatePart("Beard", PrimitiveType.Sphere, _headPivot,
                    new Vector3(0f, H * 0.025f, H * 0.04f), Vector3.zero, new Vector3(H * 0.09f, H * 0.08f, H * 0.06f), beardMat);
            }
            else
            {
                TrainingVisualUtils.CreatePart("Moustache", PrimitiveType.Cube, _headPivot,
                    new Vector3(0f, H * 0.043f, H * 0.056f), Vector3.zero, new Vector3(H * 0.04f, H * 0.008f, H * 0.008f), beardMat);
            }

            switch (style)
            {
                case StableFigureStyle.Lord:
                    // Büyük kavuk + altın bant + sorguç
                    TrainingVisualUtils.CreatePart("Kavuk", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.15f, 0f), Vector3.zero, new Vector3(H * 0.19f, H * 0.13f, H * 0.19f), hatMat);
                    TrainingVisualUtils.CreatePart("KavukTop", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.2f, 0f), Vector3.zero, new Vector3(H * 0.08f, H * 0.03f, H * 0.08f),
                        TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.10f, 0.10f), 0.25f));
                    TrainingVisualUtils.CreatePart("KavukBand", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.115f, 0f), Vector3.zero, new Vector3(H * 0.155f, H * 0.012f, H * 0.155f), hatAccentMat);
                    TrainingVisualUtils.CreatePart("Sorguc", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.2f, H * 0.075f), new Vector3(-12f, 0f, 0f), new Vector3(H * 0.012f, H * 0.06f, H * 0.012f), hatAccentMat);
                    TrainingVisualUtils.CreatePart("SorgucJewel", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.15f, H * 0.095f), Vector3.zero, Vector3.one * (H * 0.022f),
                        TrainingVisualUtils.CreateMaterial(new Color(0.15f, 0.55f, 0.45f), 0.8f));
                    break;
                case StableFigureStyle.ElderBrother:
                    TrainingVisualUtils.CreatePart("Kavuk", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.135f, 0f), Vector3.zero, new Vector3(H * 0.15f, H * 0.1f, H * 0.15f), hatMat);
                    TrainingVisualUtils.CreatePart("KavukTop", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.175f, 0f), Vector3.zero, new Vector3(H * 0.065f, H * 0.025f, H * 0.065f), hatAccentMat);
                    break;
                case StableFigureStyle.YoungerBrother:
                    TrainingVisualUtils.CreatePart("Bork", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.15f, -H * 0.01f), new Vector3(-6f, 0f, 0f), new Vector3(H * 0.11f, H * 0.06f, H * 0.11f), hatMat);
                    TrainingVisualUtils.CreatePart("BorkBand", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.105f, 0f), Vector3.zero, new Vector3(H * 0.118f, H * 0.012f, H * 0.118f), hatAccentMat);
                    break;
                default:
                    // Keçe külah
                    TrainingVisualUtils.CreatePart("Kulah", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.125f, 0f), Vector3.zero, new Vector3(H * 0.12f, H * 0.035f, H * 0.12f), hatMat);
                    TrainingVisualUtils.CreatePart("KulahTop", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.16f, 0f), Vector3.zero, new Vector3(H * 0.11f, H * 0.06f, H * 0.11f), hatAccentMat);
                    break;
            }
        }

        private static Transform MakePivot(string name, Transform parent, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        // ------------------------------------------------------------------
        // Komutlar
        // ------------------------------------------------------------------
        /// <summary>Yatayda verilen noktaya döner (anında ya da yavaşça).</summary>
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

        /// <summary>True iken (yürümüyorsa) verilen noktaya doğru döner.</summary>
        public void SetLookAt(bool on, Vector3 point)
        {
            _look = on;
            _lookPoint = point;
        }

        /// <summary>Noktaları sırayla yürüyerek izler.</summary>
        public void WalkPath(IList<Vector3> points, float speed)
        {
            _path.Clear();
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                p.y = transform.position.y;
                _path.Add(p);
            }
            _pathIndex = 0;
            _speed = Mathf.Max(0.2f, speed);
        }

        public void WalkTo(Vector3 point, float speed)
        {
            WalkPath(new[] { point }, speed);
        }

        public void Nod(float duration = 0.9f)
        {
            _nodDuration = Mathf.Max(0.2f, duration);
            _nodTimer = _nodDuration;
        }

        /// <summary>Sağ kolu öne kaldırıp bir şeyi gösterir.</summary>
        public void Point(float duration = 2.2f)
        {
            _pointDuration = Mathf.Max(0.4f, duration);
            _pointTimer = _pointDuration;
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------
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
                if (dist <= step || dist < 0.02f)
                {
                    transform.position = new Vector3(target.x, pos.y, target.z);
                    _pathIndex++;
                }
                else
                {
                    Vector3 dir = to / dist;
                    transform.position = pos + dir * step;
                    _targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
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
            if (moving) _walkPhase += dt * _speed * 4.4f;

            float swing = Mathf.Sin(_walkPhase) * 26f * _walkBlend;
            if (_legL != null) _legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (_legR != null) _legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);

            float armSwing = -swing * 0.7f;
            float point = 0f;
            if (_pointTimer > 0f)
            {
                _pointTimer -= dt;
                float k = 1f - Mathf.Clamp01(_pointTimer / _pointDuration);
                point = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 5f)) * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, (1f - k) * 5f));
            }
            if (_armL != null) _armL.localRotation = Quaternion.Euler(-armSwing, 0f, -4f);
            if (_armR != null) _armR.localRotation = Quaternion.Euler(Mathf.Lerp(armSwing, -80f, point), 0f, 4f);

            float bob = Mathf.Abs(Mathf.Sin(_walkPhase)) * _h * 0.018f * _walkBlend;
            if (_visual != null) _visual.localPosition = new Vector3(0f, bob, 0f);

            if (_headPivot != null)
            {
                float pitch = Mathf.Sin(Time.time * 0.8f + _seed) * 1.5f;
                if (_nodTimer > 0f)
                {
                    _nodTimer -= dt;
                    float k = 1f - Mathf.Clamp01(_nodTimer / _nodDuration);
                    pitch += Mathf.Sin(k * Mathf.PI * 2f) * 10f;
                }
                _headPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }
    }
}
