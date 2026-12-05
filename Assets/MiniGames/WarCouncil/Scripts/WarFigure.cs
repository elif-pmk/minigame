using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.WarCouncil
{
    public enum WarFigureStyle
    {
        AlpAga,   // yaşlı sipahi komutanı: koyu kırmızı kaftan, zincir omuzluk, ak kavuk, uzun ak sakal, belde topuz
        Turgut,   // genç akıncı beyi: kısa lacivert kaftan, kürk kalpak, kara bıyık, belde kılıç
        Lala,     // şehzadenin hocası (Divan / Şehzadenin Odası'ndaki Lala'nın renkleri)
        Scout,    // keşif eri: kahverengi kısa kaftan, keçe başlık, çamurlu çizme
        Servant,  // sakacı: açık renk entari, küçük takke
        Soldier,  // ordugâhta sipahi neferi
        Hekim,    // ordu hekimi: koyu mor cübbe, ak sarık, kır sakal
        Cook,     // ordu aşçısı: açık önlük, takke
        Boy,      // saka çocuğu: kısa boy, sakalsız, elde ibrik
        Noble,    // üvey kardeşler (Gülbahar'ın oğulları): renkli kısa kaftan, kalpak, kılıç (variant: renk)
        OldBey    // baba (yaşlı bey): koyu al kaftan, kürk yaka, sırma kuşak, büyük ak kavuk, uzun ak sakal, hafif kambur
    }

    /// <summary>
    /// Otağ sahnesinin prosedürel insan figürü. Yalın'ın diğer oyunlarındaki (DivanFigure) kapsül gövde + küre baş üslubu,
    /// düz dönem renkleri. Yürür, başını bakılan yere çevirir, konuşurken başını sallar, eğilir, haritayı işaret eder,
    /// başını öne eğer (susma). Collider yalnızca istenirse eklenir.
    /// </summary>
    public class WarFigure : MonoBehaviour
    {
        private float _h = 1.75f;
        private Transform _visual, _torso;
        private Transform _legL, _legR, _armL, _armR, _headPivot;

        private readonly List<Vector3> _path = new List<Vector3>();
        private int _pathIndex;
        private float _speed = 1.2f;
        private float _walkPhase, _walkBlend;
        private float _yaw, _targetYaw;
        private bool _look;
        private Vector3 _lookPoint;
        private float _talkTimer, _nodTimer, _bowTimer, _pointTimer, _downTimer;
        private float _nodDur = 1f, _bowDur = 1f, _pointDur = 1f, _downDur = 1f;
        private float _seed;
        private float _armHold, _armHoldTarget;
        private CapsuleCollider _collider;
        private Transform _skirt;
        private float _stoop;                 // sabit öne eğiklik (yaşlı bey)
        private float _coughTimer, _coughDur = 1f;
        private bool _seated, _mounted;

        public bool Seated => _seated;
        public bool Mounted => _mounted;


        public bool IsWalking => _pathIndex < _path.Count;
        public float Height => _h;
        public Vector3 HeadPosition => _headPivot != null ? _headPivot.position + Vector3.up * (_h * 0.07f) : transform.position + Vector3.up * (_h * 0.92f);
        public Vector3 HandPosition => _armR != null ? _armR.TransformPoint(new Vector3(0f, -_h * 0.31f, 0f)) : transform.position + Vector3.up * _h * 0.5f;

        public static WarFigure Create(string name, WarFigureStyle style, Vector3 groundPos, Transform parent, int variant = 0)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, true);
            go.transform.position = groundPos;
            WarFigure f = go.AddComponent<WarFigure>();
            f._seed = Random.Range(0f, 10f);
            switch (style)
            {
                case WarFigureStyle.AlpAga: f._h = 1.76f; break;
                case WarFigureStyle.Turgut: f._h = 1.81f; break;
                case WarFigureStyle.Lala: f._h = 1.72f; break;
                case WarFigureStyle.Scout: f._h = 1.70f; break;
                case WarFigureStyle.Servant: f._h = 1.64f; break;
                case WarFigureStyle.Hekim: f._h = 1.70f; break;
                case WarFigureStyle.Cook: f._h = 1.72f; break;
                case WarFigureStyle.Boy: f._h = 1.38f; break;
                case WarFigureStyle.Noble: f._h = 1.78f + (variant % 2) * 0.04f; break;
                case WarFigureStyle.OldBey: f._h = 1.72f; f._stoop = 7f; break;
                default: f._h = 1.74f + (variant % 3) * 0.03f; break;
            }
            f.Build(style, variant);
            return f;
        }

        public void AddBlocker(float radius = 0.28f)
        {
            if (_collider != null) return;
            _collider = gameObject.AddComponent<CapsuleCollider>();
            _collider.radius = radius;
            _collider.height = _h;
            _collider.center = new Vector3(0f, _h * 0.5f, 0f);
        }

        public void SetBlockerEnabled(bool on)
        {
            if (_collider != null) _collider.enabled = on;
        }

        public void SetVisible(bool on)
        {
            if (_visual != null) _visual.gameObject.SetActive(on);
            if (_collider != null) _collider.enabled = on;
        }

        // ------------------------------------------------------------------
        // Görünüm
        // ------------------------------------------------------------------
        private void Build(WarFigureStyle style, int variant)
        {
            float H = _h;
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);

            Color robe, inner, sash, legs, hat, hatAccent, beard;
            bool hasBeard = true;
            float beardLen = 1f;
            float skirtLen = 1f; // 1 = uzun kaftan, küçük = kısa (atlı)
            switch (style)
            {
                case WarFigureStyle.AlpAga:
                    robe = new Color(0.42f, 0.11f, 0.09f); inner = new Color(0.55f, 0.56f, 0.58f);
                    sash = new Color(0.72f, 0.56f, 0.24f); legs = new Color(0.22f, 0.14f, 0.09f);
                    hat = new Color(0.93f, 0.91f, 0.86f); hatAccent = new Color(0.55f, 0.12f, 0.10f);
                    beard = new Color(0.86f, 0.85f, 0.82f); beardLen = 1.3f;
                    break;
                case WarFigureStyle.Turgut:
                    robe = new Color(0.14f, 0.20f, 0.36f); inner = new Color(0.62f, 0.50f, 0.30f);
                    sash = new Color(0.60f, 0.14f, 0.12f); legs = new Color(0.30f, 0.20f, 0.12f);
                    hat = new Color(0.30f, 0.20f, 0.12f); hatAccent = new Color(0.62f, 0.12f, 0.12f);
                    beard = new Color(0.10f, 0.08f, 0.07f); beardLen = 0.45f; skirtLen = 0.75f;
                    break;
                case WarFigureStyle.Lala:
                    robe = new Color(0.20f, 0.30f, 0.22f); inner = new Color(0.78f, 0.70f, 0.52f);
                    sash = new Color(0.55f, 0.14f, 0.12f); legs = new Color(0.20f, 0.14f, 0.10f);
                    hat = new Color(0.93f, 0.91f, 0.86f); hatAccent = new Color(0.55f, 0.14f, 0.12f);
                    beard = new Color(0.88f, 0.87f, 0.84f); beardLen = 1.25f;
                    break;
                case WarFigureStyle.Scout:
                    robe = new Color(0.36f, 0.26f, 0.16f); inner = new Color(0.26f, 0.20f, 0.13f);
                    sash = new Color(0.30f, 0.24f, 0.16f); legs = new Color(0.20f, 0.16f, 0.11f);
                    hat = new Color(0.58f, 0.46f, 0.28f); hatAccent = new Color(0.36f, 0.26f, 0.16f);
                    beard = new Color(0.18f, 0.13f, 0.10f); beardLen = 0.4f; skirtLen = 0.7f;
                    break;
                case WarFigureStyle.Servant:
                    robe = new Color(0.78f, 0.72f, 0.60f); inner = new Color(0.62f, 0.56f, 0.44f);
                    sash = new Color(0.40f, 0.30f, 0.20f); legs = new Color(0.40f, 0.34f, 0.26f);
                    hat = new Color(0.92f, 0.90f, 0.84f); hatAccent = new Color(0.92f, 0.90f, 0.84f);
                    beard = new Color(0.20f, 0.15f, 0.11f); hasBeard = false;
                    break;
                case WarFigureStyle.Hekim:
                    robe = new Color(0.26f, 0.20f, 0.30f); inner = new Color(0.85f, 0.82f, 0.74f);
                    sash = new Color(0.55f, 0.45f, 0.25f); legs = new Color(0.20f, 0.15f, 0.12f);
                    hat = new Color(0.93f, 0.91f, 0.86f); hatAccent = new Color(0.30f, 0.45f, 0.35f);
                    beard = new Color(0.62f, 0.60f, 0.58f); beardLen = 1.1f;
                    break;
                case WarFigureStyle.Cook:
                    robe = new Color(0.50f, 0.40f, 0.30f); inner = new Color(0.86f, 0.83f, 0.75f);
                    sash = new Color(0.40f, 0.30f, 0.20f); legs = new Color(0.30f, 0.24f, 0.18f);
                    hat = new Color(0.92f, 0.90f, 0.84f); hatAccent = new Color(0.92f, 0.90f, 0.84f);
                    beard = new Color(0.22f, 0.16f, 0.12f); beardLen = 0.7f;
                    break;
                case WarFigureStyle.Boy:
                    robe = new Color(0.55f, 0.48f, 0.36f); inner = new Color(0.70f, 0.64f, 0.50f);
                    sash = new Color(0.36f, 0.26f, 0.16f); legs = new Color(0.34f, 0.28f, 0.20f);
                    hat = new Color(0.82f, 0.80f, 0.74f); hatAccent = new Color(0.82f, 0.80f, 0.74f);
                    beard = new Color(0.20f, 0.15f, 0.11f); hasBeard = false; skirtLen = 0.8f;
                    break;
                case WarFigureStyle.Noble:
                    robe = (variant % 2 == 0) ? new Color(0.18f, 0.36f, 0.34f) : new Color(0.50f, 0.36f, 0.14f);
                    inner = new Color(0.80f, 0.70f, 0.45f);
                    sash = new Color(0.60f, 0.14f, 0.12f); legs = new Color(0.22f, 0.15f, 0.10f);
                    hat = new Color(0.26f, 0.18f, 0.12f); hatAccent = new Color(0.60f, 0.14f, 0.12f);
                    beard = new Color(0.12f, 0.09f, 0.07f); beardLen = 0.4f; skirtLen = 0.8f;
                    break;
                case WarFigureStyle.OldBey:
                    robe = new Color(0.40f, 0.07f, 0.11f); inner = new Color(0.84f, 0.70f, 0.36f);
                    sash = new Color(0.80f, 0.63f, 0.26f); legs = new Color(0.20f, 0.12f, 0.08f);
                    hat = new Color(0.96f, 0.95f, 0.92f); hatAccent = new Color(0.62f, 0.10f, 0.10f);
                    beard = new Color(0.94f, 0.94f, 0.92f); beardLen = 1.5f;
                    break;
                default:
                    Color[] robes = { new Color(0.46f, 0.14f, 0.10f), new Color(0.30f, 0.22f, 0.14f), new Color(0.20f, 0.24f, 0.34f) };
                    robe = robes[Mathf.Abs(variant) % robes.Length];
                    inner = new Color(0.50f, 0.51f, 0.53f);
                    sash = new Color(0.62f, 0.50f, 0.26f); legs = new Color(0.22f, 0.15f, 0.10f);
                    hat = new Color(0.55f, 0.56f, 0.58f); hatAccent = new Color(0.62f, 0.50f, 0.26f);
                    beard = new Color(0.16f, 0.12f, 0.09f); beardLen = 0.7f; skirtLen = 0.8f;
                    break;
            }

            Material robeMat = TrainingVisualUtils.CreateMaterial(robe, 0.15f);
            Material innerMat = TrainingVisualUtils.CreateMaterial(inner, style == WarFigureStyle.AlpAga || style == WarFigureStyle.Soldier ? 0.55f : 0.12f,
                style == WarFigureStyle.AlpAga || style == WarFigureStyle.Soldier ? 0.6f : 0f);
            Material sashMat = TrainingVisualUtils.CreateMaterial(sash, 0.35f);
            Material legMat = TrainingVisualUtils.CreateMaterial(legs, 0.12f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.60f, 0.46f), 0.3f);
            Material hatMat = TrainingVisualUtils.CreateMaterial(hat, style == WarFigureStyle.Soldier ? 0.6f : 0.15f, style == WarFigureStyle.Soldier ? 0.7f : 0f);
            Material hatAccentMat = TrainingVisualUtils.CreateMaterial(hatAccent, 0.3f);
            Material beardMat = TrainingVisualUtils.CreateMaterial(beard, 0.1f);
            Material eyeMat = TrainingVisualUtils.CreateMaterial(new Color(0.06f, 0.05f, 0.05f), 0.6f);
            Material bootMat = TrainingVisualUtils.CreateMaterial(style == WarFigureStyle.Scout ? new Color(0.24f, 0.18f, 0.12f) : new Color(0.16f, 0.10f, 0.07f), 0.3f);
            Material steel = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.63f, 0.66f), 0.7f, 0.8f);
            Material wood = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.20f, 0.11f), 0.25f);

            // Bacaklar (kalçada pivot)
            float hipY = H * 0.48f;
            _legL = MakePivot("Leg_L", _visual, new Vector3(-H * 0.055f, hipY, 0f));
            _legR = MakePivot("Leg_R", _visual, new Vector3(H * 0.055f, hipY, 0f));
            foreach (Transform leg in new[] { _legL, _legR })
            {
                TrainingVisualUtils.CreatePart("Leg", PrimitiveType.Capsule, leg,
                    new Vector3(0f, -H * 0.235f, 0f), Vector3.zero, new Vector3(H * 0.085f, H * 0.24f, H * 0.085f), legMat);
                TrainingVisualUtils.CreatePart("Boot", PrimitiveType.Cube, leg,
                    new Vector3(0f, -H * 0.44f, H * 0.03f), Vector3.zero, new Vector3(H * 0.075f, H * 0.09f, H * 0.13f), bootMat);
            }

            // Gövde (eğilme için ayrı pivot)
            _torso = MakePivot("Torso", _visual, new Vector3(0f, hipY, 0f));
            TrainingVisualUtils.CreatePart("Chest", PrimitiveType.Capsule, _torso,
                new Vector3(0f, H * 0.18f, 0f), Vector3.zero, new Vector3(H * 0.25f, H * 0.2f, H * 0.18f), robeMat);
            _skirt = TrainingVisualUtils.CreatePart("Skirt", PrimitiveType.Cylinder, _visual,
                new Vector3(0f, H * (0.48f - 0.17f * skirtLen + 0.03f), 0f), Vector3.zero,
                new Vector3(H * 0.27f, H * 0.17f * skirtLen, H * 0.21f), robeMat).transform;
            TrainingVisualUtils.CreatePart("Inner", PrimitiveType.Cube, _torso,
                new Vector3(0f, H * 0.12f, H * 0.098f), Vector3.zero, new Vector3(H * 0.09f, H * 0.32f, H * 0.012f), innerMat);
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, _torso,
                new Vector3(0f, H * 0.04f, 0f), Vector3.zero, new Vector3(H * 0.265f, H * 0.028f, H * 0.195f), sashMat);

            switch (style)
            {
                case WarFigureStyle.AlpAga:
                    // Zincir omuzluk + belde topuz
                    TrainingVisualUtils.CreatePart("Mail", PrimitiveType.Cylinder, _torso,
                        new Vector3(0f, H * 0.33f, 0f), Vector3.zero, new Vector3(H * 0.3f, H * 0.035f, H * 0.23f), innerMat);
                    TrainingVisualUtils.CreatePart("TopuzShaft", PrimitiveType.Cylinder, _torso,
                        new Vector3(H * 0.15f, -H * 0.04f, H * 0.06f), new Vector3(0f, 0f, 12f), new Vector3(H * 0.018f, H * 0.12f, H * 0.018f), wood);
                    TrainingVisualUtils.CreatePart("TopuzHead", PrimitiveType.Sphere, _torso,
                        new Vector3(H * 0.13f, H * 0.08f, H * 0.06f), Vector3.zero, Vector3.one * (H * 0.05f), steel);
                    break;
                case WarFigureStyle.Turgut:
                case WarFigureStyle.Soldier:
                case WarFigureStyle.Noble:
                    // Sol yanda kılıç
                    TrainingVisualUtils.CreatePart("Scabbard", PrimitiveType.Cube, _visual,
                        new Vector3(-H * 0.16f, H * 0.36f, H * 0.02f), new Vector3(20f, 0f, -10f), new Vector3(H * 0.025f, H * 0.42f, H * 0.04f),
                        TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.12f, 0.08f), 0.3f));
                    TrainingVisualUtils.CreatePart("Hilt", PrimitiveType.Cube, _visual,
                        new Vector3(-H * 0.14f, H * 0.58f, H * 0.1f), new Vector3(20f, 0f, -10f), new Vector3(H * 0.07f, H * 0.012f, H * 0.012f), sashMat);
                    break;
                case WarFigureStyle.OldBey:
                    // Kürk yaka
                    TrainingVisualUtils.CreatePart("Kurk", PrimitiveType.Cylinder, _torso,
                        new Vector3(0f, H * 0.34f, 0f), Vector3.zero, new Vector3(H * 0.31f, H * 0.04f, H * 0.25f),
                        TrainingVisualUtils.CreateMaterial(new Color(0.40f, 0.29f, 0.19f), 0.05f));
                    break;
                case WarFigureStyle.Scout:
                    // Omuzdan çapraz azık torbası
                    TrainingVisualUtils.CreatePart("Strap", PrimitiveType.Cube, _torso,
                        new Vector3(0f, H * 0.18f, 0f), new Vector3(0f, 0f, 38f), new Vector3(H * 0.02f, H * 0.42f, H * 0.2f), sashMat);
                    TrainingVisualUtils.CreatePart("Bag", PrimitiveType.Cube, _visual,
                        new Vector3(H * 0.16f, H * 0.5f, -H * 0.02f), Vector3.zero, new Vector3(H * 0.07f, H * 0.09f, H * 0.12f), sashMat);
                    break;
            }

            // Kollar (omuzda pivot, gövdeye bağlı)
            _armL = MakePivot("Arm_L", _torso, new Vector3(-H * 0.15f, H * 0.32f, 0f));
            _armR = MakePivot("Arm_R", _torso, new Vector3(H * 0.15f, H * 0.32f, 0f));
            foreach (Transform arm in new[] { _armL, _armR })
            {
                TrainingVisualUtils.CreatePart("Arm", PrimitiveType.Capsule, arm,
                    new Vector3(0f, -H * 0.15f, 0f), Vector3.zero, new Vector3(H * 0.07f, H * 0.16f, H * 0.07f), robeMat);
                TrainingVisualUtils.CreatePart("Hand", PrimitiveType.Sphere, arm,
                    new Vector3(0f, -H * 0.31f, 0f), Vector3.zero, Vector3.one * (H * 0.05f), skinMat);
            }

            if (style == WarFigureStyle.Servant || style == WarFigureStyle.Boy)
            {
                // Sol elde bakır ibrik
                Material copper = TrainingVisualUtils.CreateMaterial(new Color(0.66f, 0.38f, 0.20f), 0.7f, 0.7f);
                TrainingVisualUtils.CreatePart("Ewer", PrimitiveType.Sphere, _armL,
                    new Vector3(0f, -H * 0.38f, H * 0.04f), Vector3.zero, new Vector3(H * 0.07f, H * 0.09f, H * 0.07f), copper);
                TrainingVisualUtils.CreatePart("EwerNeck", PrimitiveType.Cylinder, _armL,
                    new Vector3(0f, -H * 0.31f, H * 0.04f), Vector3.zero, new Vector3(H * 0.025f, H * 0.03f, H * 0.025f), copper);
            }

            // Baş
            _headPivot = MakePivot("HeadPivot", _torso, new Vector3(0f, H * 0.38f, 0f));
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
                    new Vector3(0f, H * (0.035f - 0.012f * beardLen), H * 0.04f), Vector3.zero,
                    new Vector3(H * 0.09f, H * 0.08f * beardLen, H * 0.06f), beardMat);
            }
            if (style != WarFigureStyle.Boy)
            {
                TrainingVisualUtils.CreatePart("Moustache", PrimitiveType.Cube, _headPivot,
                    new Vector3(0f, H * 0.043f, H * 0.056f), Vector3.zero,
                    new Vector3(H * (style == WarFigureStyle.Turgut ? 0.075f : 0.045f), H * 0.009f, H * 0.009f), beardMat);
            }

            // Başlık
            switch (style)
            {
                case WarFigureStyle.Turgut:
                case WarFigureStyle.Noble:
                    TrainingVisualUtils.CreatePart("Kalpak", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.15f, -H * 0.005f), new Vector3(-6f, 0f, 0f), new Vector3(H * 0.13f, H * 0.065f, H * 0.13f), hatMat);
                    TrainingVisualUtils.CreatePart("KalpakTop", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.215f, -H * 0.01f), Vector3.zero, new Vector3(H * 0.09f, H * 0.008f, H * 0.09f), hatAccentMat);
                    break;
                case WarFigureStyle.Scout:
                    TrainingVisualUtils.CreatePart("Cap", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.13f, -H * 0.01f), Vector3.zero, new Vector3(H * 0.13f, H * 0.09f, H * 0.13f), hatMat);
                    break;
                case WarFigureStyle.Servant:
                case WarFigureStyle.Cook:
                case WarFigureStyle.Boy:
                    TrainingVisualUtils.CreatePart("Takke", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.12f, 0f), Vector3.zero, new Vector3(H * 0.12f, H * 0.06f, H * 0.12f), hatMat);
                    break;
                case WarFigureStyle.OldBey:
                    // Büyük ak kavuk + al tepe
                    TrainingVisualUtils.CreatePart("Turban", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.15f, 0f), Vector3.zero, new Vector3(H * 0.21f, H * 0.14f, H * 0.21f), hatMat);
                    TrainingVisualUtils.CreatePart("TurbanTop", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.215f, 0f), Vector3.zero, new Vector3(H * 0.08f, H * 0.035f, H * 0.08f), hatAccentMat);
                    break;
                case WarFigureStyle.Soldier:
                    TrainingVisualUtils.CreatePart("Helmet", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.13f, 0f), Vector3.zero, new Vector3(H * 0.135f, H * 0.12f, H * 0.135f), hatMat);
                    TrainingVisualUtils.CreatePart("HelmetSpike", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.2f, 0f), Vector3.zero, new Vector3(H * 0.015f, H * 0.03f, H * 0.015f), hatMat);
                    break;
                default:
                    // Ak kavuk / sarık + renkli tepe
                    TrainingVisualUtils.CreatePart("Turban", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.14f, 0f), Vector3.zero, new Vector3(H * 0.17f, H * 0.11f, H * 0.17f), hatMat);
                    TrainingVisualUtils.CreatePart("TurbanTop", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.19f, 0f), Vector3.zero, new Vector3(H * 0.07f, H * 0.03f, H * 0.07f), hatAccentMat);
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

        /// <summary>Baş bu noktaya döner (gövde dönmez; ±70° sınırı).</summary>
        public void SetLookAt(bool on, Vector3 point)
        {
            _look = on;
            _lookPoint = point;
        }

        public void WalkPath(IList<Vector3> points, float speed)
        {
            _path.Clear();
            for (int i = 0; i < points.Count; i++) _path.Add(points[i]);
            _pathIndex = 0;
            _speed = speed;
        }

        public void WalkTo(Vector3 point, float speed)
        {
            WalkPath(new[] { point }, speed);
        }

        public void StopWalking()
        {
            _path.Clear();
            _pathIndex = 0;
        }

        public void TalkFor(float seconds)
        {
            _talkTimer = Mathf.Max(_talkTimer, seconds);
        }

        public void StopTalking()
        {
            _talkTimer = 0f;
        }

        public void Nod(float duration = 0.9f)
        {
            _nodDur = duration;
            _nodTimer = duration;
        }

        public void Bow(float duration = 1.6f)
        {
            _bowDur = duration;
            _bowTimer = duration;
        }

        /// <summary>Sağ kolu öne, aşağıya (haritaya) uzatır.</summary>
        public void Point(float duration = 2.2f)
        {
            _pointDur = duration;
            _pointTimer = duration;
        }

        /// <summary>Başını öne eğip susar (bir süre).</summary>
        public void LookDown(float duration = 2.5f)
        {
            _downDur = duration;
            _downTimer = duration;
        }

        /// <summary>Öksürür: gövde birkaç kez öne silkinir (ses yok; altyazı isteyen ayrıca yazar).</summary>
        public void Cough(float duration = 1.3f)
        {
            _coughDur = Mathf.Max(0.3f, duration);
            _coughTimer = _coughDur;
        }

        /// <summary>Makamda bağdaş kurup oturur: kalça seatTop yüksekliğine iner, bacaklar kaftanın altında kalır.</summary>
        public void SitCrossLegged(float seatTop)
        {
            _seated = true;
            _mounted = false;
            float hipY = _h * 0.48f;
            if (_visual != null) _visual.localPosition = new Vector3(0f, seatTop - hipY + 0.03f, 0f);
            if (_legL != null) _legL.gameObject.SetActive(false);
            if (_legR != null) _legR.gameObject.SetActive(false);
            if (_skirt != null)
            {
                _skirt.localPosition = new Vector3(0f, hipY - _h * 0.02f, _h * 0.05f);
                _skirt.localScale = new Vector3(_h * 0.44f, _h * 0.035f, _h * 0.36f);
            }
        }

        /// <summary>At sırtında oturur: kök (transform) eğerin üstüne konur; bacaklar iki yana sarkar.</summary>
        public void SetMounted(bool on)
        {
            _mounted = on;
            _seated = false;
            float hipY = _h * 0.48f;
            if (_visual != null) _visual.localPosition = on ? new Vector3(0f, -hipY + 0.04f, 0f) : Vector3.zero;
            if (_legL != null) _legL.gameObject.SetActive(true);
            if (_legR != null) _legR.gameObject.SetActive(true);
            if (_skirt != null)
            {
                _skirt.localPosition = new Vector3(0f, on ? hipY - _h * 0.03f : _h * (0.48f - 0.17f + 0.03f), 0f);
                _skirt.localScale = on ? new Vector3(_h * 0.3f, _h * 0.05f, _h * 0.24f) : new Vector3(_h * 0.27f, _h * 0.17f, _h * 0.21f);
            }
        }

        /// <summary>Sağ eli öne uzatılmış tutar (ibrik / kâse uzatma).</summary>
        public void HoldArm(bool on)
        {
            _armHoldTarget = on ? 1f : 0f;
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------
        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time + _seed;

            // Yürüme
            bool moving = false;
            if (_pathIndex < _path.Count)
            {
                Vector3 target = _path[_pathIndex];
                Vector3 pos = transform.position;
                Vector3 d = target - pos;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < 0.05f)
                {
                    _pathIndex++;
                }
                else
                {
                    float step = Mathf.Min(dist, _speed * dt);
                    pos += d / dist * step;
                    pos.y = Mathf.MoveTowards(pos.y, target.y, step);
                    transform.position = pos;
                    _targetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    moving = true;
                }
            }
            _walkBlend = Mathf.MoveTowards(_walkBlend, moving ? 1f : 0f, dt * 4f);
            if (moving) _walkPhase += dt * _speed * 5.2f;

            _yaw = Mathf.MoveTowardsAngle(_yaw, _targetYaw, dt * 240f);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            float swing = Mathf.Sin(_walkPhase) * 28f * _walkBlend;
            if (_mounted)
            {
                // ata binmiş: bacaklar öne ve iki yana açık
                if (_legL != null) _legL.localRotation = Quaternion.Euler(-30f, 0f, -24f);
                if (_legR != null) _legR.localRotation = Quaternion.Euler(-30f, 0f, 24f);
                swing = 0f;
            }
            else
            {
                if (_legL != null) _legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (_legR != null) _legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            }

            // Gövde: nefes, eğilme, öksürük
            if (_bowTimer > 0f) _bowTimer -= dt;
            float bow = _bowTimer > 0f ? Mathf.Sin(Mathf.Clamp01(1f - _bowTimer / _bowDur) * Mathf.PI) * 30f : 0f;
            float breathe = Mathf.Sin(t * 1.7f) * 0.8f;
            float cough = 0f;
            if (_coughTimer > 0f)
            {
                _coughTimer -= dt;
                float ck = Mathf.Clamp01(1f - _coughTimer / _coughDur);
                cough = Mathf.Abs(Mathf.Sin(ck * Mathf.PI * 3f)) * 10f * (1f - ck * 0.5f);
            }
            if (_torso != null) _torso.localRotation = Quaternion.Euler(bow + breathe * 0.6f + _stoop + cough, 0f, 0f);


            // Kollar
            if (_pointTimer > 0f) _pointTimer -= dt;
            float point = _pointTimer > 0f ? Mathf.Sin(Mathf.Clamp01(1f - _pointTimer / _pointDur) * Mathf.PI) : 0f;
            _armHold = Mathf.MoveTowards(_armHold, _armHoldTarget, dt * 2.5f);
            float talkGesture = _talkTimer > 0f ? Mathf.Max(0f, Mathf.Sin(t * 2.3f)) * 14f : 0f;
            float armR = -swing * 0.8f - Mathf.Max(point * 62f, _armHold * 55f) - talkGesture;
            float armL = swing * 0.8f - talkGesture * 0.4f;
            if (_armR != null) _armR.localRotation = Quaternion.Euler(armR, 0f, -4f);
            if (_armL != null) _armL.localRotation = Quaternion.Euler(armL, 0f, 4f);

            // Baş: bakış, konuşma, başını sallama, öne eğme
            if (_talkTimer > 0f) _talkTimer -= dt;
            if (_nodTimer > 0f) _nodTimer -= dt;
            if (_downTimer > 0f) _downTimer -= dt;
            float headYaw = 0f, headPitch = 0f;
            if (_look && _headPivot != null)
            {
                Vector3 to = _lookPoint - _headPivot.position;
                Vector3 local = transform.InverseTransformDirection(to);
                headYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -70f, 70f);
                float flat = new Vector2(local.x, local.z).magnitude;
                headPitch = Mathf.Clamp(-Mathf.Atan2(local.y, flat) * Mathf.Rad2Deg, -25f, 35f);
            }
            if (_talkTimer > 0f) headPitch += Mathf.Sin(t * 7.5f) * 2.5f;
            if (_nodTimer > 0f) headPitch += Mathf.Sin(Mathf.Clamp01(1f - _nodTimer / _nodDur) * Mathf.PI * 2f) * 10f;
            if (_downTimer > 0f)
            {
                float k = Mathf.Clamp01(Mathf.Min(_downTimer, _downDur - _downTimer) * 2f);
                headPitch = Mathf.Lerp(headPitch, 24f, k);
                headYaw = Mathf.Lerp(headYaw, 0f, k);
            }
            if (_headPivot != null)
            {
                Quaternion target = Quaternion.Euler(headPitch - bow * 0.3f, headYaw, 0f);
                _headPivot.localRotation = Quaternion.Slerp(_headPivot.localRotation, target, 1f - Mathf.Exp(-8f * dt));
            }
        }
    }
}
