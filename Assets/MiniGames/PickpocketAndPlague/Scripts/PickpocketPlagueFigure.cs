using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.PickpocketAndPlague
{
    public enum PPFigureStyle
    {
        /// <summary>Çarşı ahalisi: uzun entari, kuşak, ak ya da toprak renkli sarık.</summary>
        Townsman,
        /// <summary>Esnaf: üstte kısa cepken, önlük, keçe külah.</summary>
        Merchant,
        /// <summary>Kadın: ferace + yaşmak (yüz açık, baş örtülü).</summary>
        Woman,
        /// <summary>
        /// Yankesici: kalabalıkta okunabilsin diye tek ve belirgin bir siluet: SARI (safran) uzun külah, kısa kırmızımsı
        /// yelek, dizden aşağısı görünen şalvar. Başka hiç kimse sarı giymez; parlayan işaret yok.
        /// </summary>
        Thief,
        /// <summary>Hekim: koyu kaftan, uzun ak hekim kavuğu, kuşakta ecza kesesi.</summary>
        Hekim,
        /// <summary>Subaşı adamı / bekçi: kırmızı dolama, ak börk, elde sopa.</summary>
        Guard,
        /// <summary>Hasta: soluk entari, ağzında bez; yatağa uzanır ya da duvara yaslanır, öksürür.</summary>
        Sick
    }

    /// <summary>
    /// Yankesici ve Veba sahnesinin prosedürel insan figürü. Yalın'ın DivanFigure / HaremWalkFigure üslubunda: kapsül gövde,
    /// küre baş, düz dönem renkleri, kavuk / börk / külah ile okunan kimlik. Kendi klasöründe yaşar (başka oyuna bağımlı değil).
    /// Yürür (bacak/kol salınımı, koşarken daha geniş), durur ve bakar, konuşur gibi başını sallar, temenna eder, diz çöker,
    /// öksürür (öne eğilip başını düşürür), yatar ya da duvara yaslanıp oturur.
    /// </summary>
    public class PickpocketPlagueFigure : MonoBehaviour
    {
        private float _h = 1.72f;
        private Transform _visual;
        private Transform _legL, _legR, _armL, _armR, _headPivot;
        private Transform _carry;

        private readonly List<Vector3> _path = new List<Vector3>();
        private int _pathIndex;
        private float _speed = 1.2f;
        private float _walkPhase;
        private float _walkBlend;
        private float _yaw, _targetYaw;
        private bool _look;
        private Vector3 _lookPoint;
        private float _seed;

        private float _talkTimer, _talkTime;
        private float _nodTimer, _nodDuration = 1f;
        private float _bowTimer, _bowDuration = 1f, _bowDepth = 1f;
        private float _coughTimer, _coughDuration = 1f;
        private float _kneel, _kneelTarget;
        private float _lie, _sit;
        private bool _externalMotion;
        private Vector3 _lastPos;

        public PPFigureStyle Style { get; private set; }
        public bool IsWalking => _pathIndex < _path.Count;
        public float Height => _h;
        /// <summary>Elde taşınan şeylerin (kese, sopa) bağlandığı nokta: sağ el.</summary>
        public Transform CarryPoint => _carry;

        public static PickpocketPlagueFigure Create(string name, PPFigureStyle style, Vector3 groundPos, Transform parent, int variant = 0)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, true);
            go.transform.position = groundPos;
            PickpocketPlagueFigure f = go.AddComponent<PickpocketPlagueFigure>();
            f.Style = style;
            f._seed = (variant * 1.37f + groundPos.x * 0.31f + groundPos.z * 0.17f) % 10f;
            switch (style)
            {
                case PPFigureStyle.Woman: f._h = 1.60f + (variant % 3) * 0.02f; break;
                case PPFigureStyle.Thief: f._h = 1.66f; break;
                case PPFigureStyle.Hekim: f._h = 1.74f; break;
                case PPFigureStyle.Guard: f._h = 1.80f; break;
                default: f._h = 1.68f + (variant % 4) * 0.03f; break;
            }
            f.Build(style, variant);
            f._lastPos = go.transform.position;
            return f;
        }

        // ------------------------------------------------------------------
        // Görünüm
        // ------------------------------------------------------------------
        private void Build(PPFigureStyle style, int variant)
        {
            float H = _h;
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);

            // Düz dönem renkleri: toprak, kök boya kırmızısı, çivit, keçe, ham keten. Sarı yalnızca yankesicide.
            Color[] earth =
            {
                new Color(0.42f, 0.30f, 0.20f), new Color(0.30f, 0.33f, 0.24f), new Color(0.44f, 0.20f, 0.17f),
                new Color(0.24f, 0.27f, 0.38f), new Color(0.50f, 0.42f, 0.32f), new Color(0.34f, 0.24f, 0.26f),
                new Color(0.58f, 0.52f, 0.42f), new Color(0.27f, 0.22f, 0.17f)
            };
            Color[] wraps =
            {
                new Color(0.90f, 0.87f, 0.78f), new Color(0.80f, 0.74f, 0.62f), new Color(0.62f, 0.52f, 0.40f),
                new Color(0.86f, 0.84f, 0.80f)
            };
            int v = Mathf.Abs(variant);

            Color robe, sash, legs, hat, hatAccent, beard;
            bool hasBeard = true, longRobe = true;
            switch (style)
            {
                case PPFigureStyle.Merchant:
                    robe = earth[(v + 3) % earth.Length]; sash = new Color(0.50f, 0.16f, 0.13f); legs = new Color(0.22f, 0.17f, 0.12f);
                    hat = new Color(0.36f, 0.24f, 0.16f); hatAccent = wraps[v % wraps.Length];
                    beard = v % 3 == 0 ? new Color(0.55f, 0.52f, 0.48f) : new Color(0.22f, 0.16f, 0.12f);
                    break;
                case PPFigureStyle.Woman:
                {
                    Color[] ferace =
                    {
                        new Color(0.26f, 0.30f, 0.40f), new Color(0.36f, 0.20f, 0.22f), new Color(0.30f, 0.34f, 0.28f),
                        new Color(0.46f, 0.38f, 0.30f)
                    };
                    robe = ferace[v % ferace.Length]; sash = robe * 0.8f; sash.a = 1f; legs = robe * 0.7f; legs.a = 1f;
                    hat = new Color(0.92f, 0.90f, 0.85f); hatAccent = hat; beard = Color.black; hasBeard = false;
                    break;
                }
                case PPFigureStyle.Thief:
                    // Kısa, soluk kırmızı yelek; içte ham keten gömlek; koyu şalvar. Uzun entari yok: bacaklar görünür.
                    robe = new Color(0.82f, 0.76f, 0.62f); sash = new Color(0.30f, 0.20f, 0.14f); legs = new Color(0.20f, 0.17f, 0.15f);
                    hat = new Color(0.93f, 0.68f, 0.12f); hatAccent = new Color(0.62f, 0.18f, 0.12f);
                    beard = new Color(0.18f, 0.13f, 0.10f); hasBeard = false; longRobe = false;
                    break;
                case PPFigureStyle.Hekim:
                    robe = new Color(0.14f, 0.20f, 0.24f); sash = new Color(0.60f, 0.50f, 0.32f); legs = new Color(0.14f, 0.12f, 0.10f);
                    hat = new Color(0.94f, 0.93f, 0.88f); hatAccent = new Color(0.20f, 0.32f, 0.30f);
                    beard = v == 0 ? new Color(0.86f, 0.85f, 0.82f) : (v == 1 ? new Color(0.46f, 0.42f, 0.38f) : new Color(0.20f, 0.15f, 0.12f));
                    break;
                case PPFigureStyle.Guard:
                    robe = new Color(0.20f, 0.24f, 0.38f); sash = new Color(0.55f, 0.14f, 0.11f); legs = new Color(0.40f, 0.13f, 0.11f);
                    hat = new Color(0.92f, 0.90f, 0.84f); hatAccent = new Color(0.66f, 0.54f, 0.30f);
                    beard = new Color(0.15f, 0.11f, 0.08f); hasBeard = false;
                    break;
                case PPFigureStyle.Sick:
                    robe = new Color(0.62f, 0.60f, 0.54f); sash = new Color(0.44f, 0.42f, 0.38f); legs = new Color(0.40f, 0.38f, 0.34f);
                    hat = new Color(0.80f, 0.78f, 0.72f); hatAccent = hat;
                    beard = new Color(0.30f, 0.26f, 0.22f); hasBeard = v % 2 == 0;
                    break;
                default:
                    robe = earth[v % earth.Length]; sash = earth[(v + 5) % earth.Length] * 1.2f; sash.a = 1f;
                    legs = new Color(0.20f, 0.15f, 0.11f);
                    hat = wraps[(v + 1) % wraps.Length]; hatAccent = earth[(v + 2) % earth.Length];
                    beard = v % 4 == 1 ? new Color(0.62f, 0.60f, 0.56f) : new Color(0.20f, 0.15f, 0.11f);
                    hasBeard = v % 5 != 2;
                    break;
            }

            Material robeMat = TrainingVisualUtils.CreateMaterial(robe, 0.12f);
            Material sashMat = TrainingVisualUtils.CreateMaterial(sash, 0.2f);
            Material legMat = TrainingVisualUtils.CreateMaterial(legs, 0.1f);
            Color skin = style == PPFigureStyle.Sick ? new Color(0.72f, 0.64f, 0.54f) : new Color(0.78f, 0.60f, 0.46f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(skin, 0.25f);
            Material hatMat = TrainingVisualUtils.CreateMaterial(hat, 0.15f);
            Material hatAccentMat = TrainingVisualUtils.CreateMaterial(hatAccent, 0.2f);
            Material beardMat = TrainingVisualUtils.CreateMaterial(beard, 0.1f);
            Material eyeMat = TrainingVisualUtils.CreateMaterial(new Color(0.06f, 0.05f, 0.05f), 0.5f);
            Material bootMat = TrainingVisualUtils.CreateMaterial(style == PPFigureStyle.Guard ? new Color(0.55f, 0.40f, 0.16f) : new Color(0.18f, 0.12f, 0.08f), 0.25f);

            // Bacaklar (kalçada pivot)
            float hipY = H * 0.48f;
            _legL = Pivot("Leg_L", _visual, new Vector3(-H * 0.055f, hipY, 0f));
            _legR = Pivot("Leg_R", _visual, new Vector3(H * 0.055f, hipY, 0f));
            foreach (Transform leg in new[] { _legL, _legR })
            {
                Part("Leg", PrimitiveType.Capsule, leg, new Vector3(0f, -H * 0.235f, 0f), Vector3.zero,
                    new Vector3(H * (longRobe ? 0.085f : 0.1f), H * 0.24f, H * (longRobe ? 0.085f : 0.1f)), legMat);
                Part("Boot", PrimitiveType.Cube, leg, new Vector3(0f, -H * 0.465f, H * 0.03f), Vector3.zero,
                    new Vector3(H * 0.07f, H * 0.04f, H * 0.13f), bootMat);
            }

            // Gövde
            Part("Torso", PrimitiveType.Capsule, _visual, new Vector3(0f, H * 0.66f, 0f), Vector3.zero,
                new Vector3(H * 0.25f, H * 0.2f, H * 0.18f), robeMat);
            if (longRobe)
            {
                bool woman = style == PPFigureStyle.Woman;
                Part("Skirt", PrimitiveType.Cylinder, _visual, new Vector3(0f, H * (woman ? 0.3f : 0.36f), 0f), Vector3.zero,
                    new Vector3(H * (woman ? 0.3f : 0.27f), H * (woman ? 0.23f : 0.17f), H * (woman ? 0.24f : 0.21f)), robeMat);
            }
            Part("Sash", PrimitiveType.Cylinder, _visual, new Vector3(0f, H * 0.52f, 0f), Vector3.zero,
                new Vector3(H * 0.265f, H * 0.03f, H * 0.195f), sashMat);

            switch (style)
            {
                case PPFigureStyle.Merchant:
                {
                    // Kısa cepken (arkada) + önlük
                    Material apron = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.72f, 0.60f), 0.1f);
                    Part("Apron", PrimitiveType.Cube, _visual, new Vector3(0f, H * 0.38f, H * 0.1f), Vector3.zero,
                        new Vector3(H * 0.2f, H * 0.28f, H * 0.012f), apron);
                    Material jacket = TrainingVisualUtils.CreateMaterial(robe * 0.65f, 0.1f);
                    Part("Cepken", PrimitiveType.Cube, _visual, new Vector3(0f, H * 0.68f, -H * 0.06f), Vector3.zero,
                        new Vector3(H * 0.27f, H * 0.22f, H * 0.1f), jacket);
                    break;
                }
                case PPFigureStyle.Woman:
                {
                    // Ferace yakası (geniş, omuzlara dökülen)
                    Part("FeraceCape", PrimitiveType.Cylinder, _visual, new Vector3(0f, H * 0.78f, 0f), Vector3.zero,
                        new Vector3(H * 0.31f, H * 0.05f, H * 0.24f), robeMat);
                    break;
                }
                case PPFigureStyle.Thief:
                {
                    // Kısa yelek: sırtı ve iki önü (soluk kırmızı), şalvarın ağı
                    Material vest = TrainingVisualUtils.CreateMaterial(new Color(0.58f, 0.20f, 0.14f), 0.12f);
                    Part("VestBack", PrimitiveType.Cube, _visual, new Vector3(0f, H * 0.67f, -H * 0.065f), Vector3.zero,
                        new Vector3(H * 0.26f, H * 0.24f, H * 0.07f), vest);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Part("VestFront", PrimitiveType.Cube, _visual, new Vector3(s * H * 0.075f, H * 0.67f, H * 0.075f), Vector3.zero,
                            new Vector3(H * 0.09f, H * 0.24f, H * 0.03f), vest);
                    }
                    Part("Salvar", PrimitiveType.Sphere, _visual, new Vector3(0f, H * 0.44f, 0f), Vector3.zero,
                        new Vector3(H * 0.25f, H * 0.14f, H * 0.2f), legMat);
                    break;
                }
                case PPFigureStyle.Hekim:
                {
                    // Uzun, yere değen üst kaftan (koyu) + kuşakta ecza kesesi
                    Material over = TrainingVisualUtils.CreateMaterial(robe * 0.6f, 0.1f);
                    Part("OverRobe", PrimitiveType.Cube, _visual, new Vector3(0f, H * 0.48f, -H * 0.085f), new Vector3(3f, 0f, 0f),
                        new Vector3(H * 0.28f, H * 0.66f, H * 0.03f), over);
                    Material pouch = TrainingVisualUtils.CreateMaterial(new Color(0.40f, 0.28f, 0.16f), 0.2f);
                    Part("EczaKesesi", PrimitiveType.Sphere, _visual, new Vector3(H * 0.13f, H * 0.47f, H * 0.07f), Vector3.zero,
                        new Vector3(H * 0.06f, H * 0.08f, H * 0.05f), pouch);
                    break;
                }
                case PPFigureStyle.Guard:
                {
                    Material dolama = TrainingVisualUtils.CreateMaterial(new Color(0.48f, 0.12f, 0.10f), 0.12f);
                    Part("Dolama", PrimitiveType.Cube, _visual, new Vector3(0f, H * 0.5f, -H * 0.085f), new Vector3(4f, 0f, 0f),
                        new Vector3(H * 0.27f, H * 0.6f, H * 0.03f), dolama);
                    break;
                }
                case PPFigureStyle.Sick:
                {
                    // Ağzı burnu bağlayan bez
                    break;
                }
            }

            // Kollar (omuzda pivot)
            _armL = Pivot("Arm_L", _visual, new Vector3(-H * 0.15f, H * 0.8f, 0f));
            _armR = Pivot("Arm_R", _visual, new Vector3(H * 0.15f, H * 0.8f, 0f));
            Material armMat = style == PPFigureStyle.Thief ? TrainingVisualUtils.CreateMaterial(robe, 0.12f) : robeMat;
            foreach (Transform arm in new[] { _armL, _armR })
            {
                Part("Arm", PrimitiveType.Capsule, arm, new Vector3(0f, -H * 0.15f, 0f), Vector3.zero,
                    new Vector3(H * 0.07f, H * 0.16f, H * 0.07f), armMat);
                Part("Hand", PrimitiveType.Sphere, arm, new Vector3(0f, -H * 0.31f, 0f), Vector3.zero, Vector3.one * (H * 0.05f), skinMat);
            }
            _carry = Pivot("Carry", _armR, new Vector3(0f, -H * 0.33f, H * 0.03f));

            if (style == PPFigureStyle.Guard)
            {
                Material wood = TrainingVisualUtils.CreateMaterial(new Color(0.32f, 0.21f, 0.12f), 0.2f);
                Part("Sopa", PrimitiveType.Cylinder, _carry, new Vector3(0f, H * 0.2f, 0f), Vector3.zero,
                    new Vector3(H * 0.025f, H * 0.42f, H * 0.025f), wood);
            }

            // Baş
            _headPivot = Pivot("HeadPivot", _visual, new Vector3(0f, H * 0.86f, 0f));
            Part("Neck", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.01f, 0f), Vector3.zero,
                new Vector3(H * 0.05f, H * 0.02f, H * 0.05f), skinMat);
            Part("Head", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.065f, 0f), Vector3.zero,
                new Vector3(H * 0.115f, H * 0.13f, H * 0.115f), skinMat);
            Part("Nose", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.06f, H * 0.058f), Vector3.zero,
                Vector3.one * (H * 0.022f), skinMat);
            Part("Eye_L", PrimitiveType.Sphere, _headPivot, new Vector3(-H * 0.022f, H * 0.08f, H * 0.05f), Vector3.zero,
                Vector3.one * (H * 0.013f), eyeMat);
            Part("Eye_R", PrimitiveType.Sphere, _headPivot, new Vector3(H * 0.022f, H * 0.08f, H * 0.05f), Vector3.zero,
                Vector3.one * (H * 0.013f), eyeMat);
            if (hasBeard)
            {
                float len = style == PPFigureStyle.Hekim && v == 0 ? 1.3f : 0.9f;
                Part("Beard", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * (0.035f - 0.012f * len), H * 0.04f), Vector3.zero,
                    new Vector3(H * 0.09f, H * 0.08f * len, H * 0.06f), beardMat);
            }
            if (style != PPFigureStyle.Woman)
            {
                Part("Moustache", PrimitiveType.Cube, _headPivot, new Vector3(0f, H * 0.043f, H * 0.056f), Vector3.zero,
                    new Vector3(H * 0.05f, H * 0.009f, H * 0.009f), beardMat);
            }

            BuildHeadwear(style, v, hatMat, hatAccentMat);
        }

        private void BuildHeadwear(PPFigureStyle style, int v, Material hatMat, Material accentMat)
        {
            float H = _h;
            switch (style)
            {
                case PPFigureStyle.Thief:
                    // Sarı (safran) uzun keçe külah, ucu arkaya düşük; kırmızı kenar şeridi. Kalabalıkta tek sarı baş.
                    Part("Kulah", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.16f, -H * 0.01f), new Vector3(-10f, 0f, 0f),
                        new Vector3(H * 0.115f, H * 0.075f, H * 0.115f), hatMat);
                    Part("KulahTip", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.235f, -H * 0.04f), new Vector3(-30f, 0f, 0f),
                        new Vector3(H * 0.1f, H * 0.09f, H * 0.1f), hatMat);
                    Part("KulahBand", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.105f, 0f), Vector3.zero,
                        new Vector3(H * 0.125f, H * 0.014f, H * 0.125f), accentMat);
                    break;
                case PPFigureStyle.Merchant:
                    // Kısa keçe külah, etrafına ince sarık
                    Part("Kulah", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.15f, 0f), Vector3.zero,
                        new Vector3(H * 0.1f, H * 0.055f, H * 0.1f), hatMat);
                    Part("Wrap", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.12f, 0f), Vector3.zero,
                        new Vector3(H * 0.14f, H * 0.055f, H * 0.14f), accentMat);
                    break;
                case PPFigureStyle.Woman:
                    // Yaşmak/örtü: başı ve enseyi saran beyaz örtü
                    Part("Ortu", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.08f, -H * 0.012f), Vector3.zero,
                        new Vector3(H * 0.135f, H * 0.15f, H * 0.135f), hatMat);
                    Part("OrtuBack", PrimitiveType.Cube, _headPivot, new Vector3(0f, -H * 0.01f, -H * 0.05f), new Vector3(10f, 0f, 0f),
                        new Vector3(H * 0.12f, H * 0.12f, H * 0.03f), hatMat);
                    break;
                case PPFigureStyle.Hekim:
                    // Uzun, silindir ak hekim kavuğu + koyu yeşil tepe
                    Part("KavukBody", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.2f, 0f), Vector3.zero,
                        new Vector3(H * 0.14f, H * 0.09f, H * 0.14f), hatMat);
                    Part("KavukWrap", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.13f, 0f), Vector3.zero,
                        new Vector3(H * 0.17f, H * 0.08f, H * 0.17f), hatMat);
                    Part("KavukTop", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.29f, 0f), Vector3.zero,
                        new Vector3(H * 0.07f, H * 0.02f, H * 0.07f), accentMat);
                    break;
                case PPFigureStyle.Guard:
                    Part("Bork", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.18f, -H * 0.01f), new Vector3(-5f, 0f, 0f),
                        new Vector3(H * 0.11f, H * 0.09f, H * 0.11f), hatMat);
                    Part("BorkBand", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.11f, 0f), Vector3.zero,
                        new Vector3(H * 0.12f, H * 0.014f, H * 0.12f), accentMat);
                    Part("Yatirma", PrimitiveType.Cube, _headPivot, new Vector3(0f, H * 0.15f, -H * 0.1f), new Vector3(-28f, 0f, 0f),
                        new Vector3(H * 0.09f, H * 0.17f, H * 0.012f), hatMat);
                    break;
                case PPFigureStyle.Sick:
                {
                    // Başta yıpranmış takke, ağızda bez
                    Part("Takke", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.11f, 0f), Vector3.zero,
                        new Vector3(H * 0.12f, H * 0.06f, H * 0.12f), hatMat);
                    Material cloth = TrainingVisualUtils.CreateMaterial(new Color(0.86f, 0.84f, 0.78f), 0.1f);
                    Part("MouthCloth", PrimitiveType.Cube, _headPivot, new Vector3(0f, H * 0.04f, H * 0.05f), Vector3.zero,
                        new Vector3(H * 0.12f, H * 0.045f, H * 0.03f), cloth);
                    break;
                }
                default:
                    // Sarık: yuvarlak sargı + küçük renkli tepe (her biri biraz farklı)
                    float size = 0.15f + (v % 3) * 0.01f;
                    Part("Sarik", PrimitiveType.Sphere, _headPivot, new Vector3(0f, H * 0.13f, 0f), Vector3.zero,
                        new Vector3(H * size, H * 0.09f, H * size), hatMat);
                    Part("SarikTop", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, H * 0.165f, 0f), Vector3.zero,
                        new Vector3(H * 0.06f, H * 0.022f, H * 0.06f), accentMat);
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

        public void WalkPath(IList<Vector3> points, float speed)
        {
            _path.Clear();
            for (int i = 0; i < points.Count; i++) _path.Add(points[i]);
            _pathIndex = 0;
            _speed = Mathf.Max(0.2f, speed);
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

        /// <summary>
        /// Konumu başka biri (yönetici) sürüyorsa true: figür yürüme yolunu kullanmaz, yalnızca konum değişiminden
        /// adım/salınım ve yön çıkarır (yankesici ve kalabalık böyle sürülür).
        /// </summary>
        public void SetExternalMotion(bool on)
        {
            _externalMotion = on;
            _lastPos = transform.position;
        }

        public void TalkFor(float seconds) { _talkTimer = Mathf.Max(_talkTimer, seconds); }

        public void Nod(float duration = 0.9f)
        {
            _nodDuration = Mathf.Max(0.2f, duration);
            _nodTimer = _nodDuration;
        }

        public void Bow(float duration = 1.6f, float depth = 1f)
        {
            _bowDuration = Mathf.Max(0.3f, duration);
            _bowTimer = _bowDuration;
            _bowDepth = depth;
        }

        public void Cough(float duration = 1.1f)
        {
            _coughDuration = Mathf.Max(0.3f, duration);
            _coughTimer = _coughDuration;
        }

        public void SetKneel(bool on) { _kneelTarget = on ? 1f : 0f; }

        public void SetKneelImmediate(bool on)
        {
            _kneel = _kneelTarget = on ? 1f : 0f;
            ApplyPose(0f);
        }

        /// <summary>Yatağa / hasırın üstüne uzanır (sırt üstü, ayaklar figürün ileri yönünde).</summary>
        public void LieDown() { _lie = 1f; _sit = 0f; ApplyPose(0f); }

        /// <summary>Duvara yaslanıp yere oturur (bacaklar önde).</summary>
        public void SitAgainstWall() { _sit = 1f; _lie = 0f; ApplyPose(0f); }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------
        private void Update()
        {
            float dt = Time.deltaTime;
            bool moving = false;
            float moveSpeed = _speed;

            if (_externalMotion)
            {
                Vector3 pos = transform.position;
                Vector3 delta = pos - _lastPos;
                delta.y = 0f;
                float sp = dt > 0.0001f ? delta.magnitude / dt : 0f;
                if (sp > 0.25f)
                {
                    moving = true;
                    moveSpeed = sp;
                    _targetYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                }
                _lastPos = pos;
            }
            else if (_pathIndex < _path.Count)
            {
                Vector3 pos = transform.position;
                Vector3 to = _path[_pathIndex] - pos;
                to.y = 0f;
                float dist = to.magnitude;
                float step = _speed * dt;
                if (dist <= step || dist < 0.02f)
                {
                    Vector3 p = _path[_pathIndex];
                    transform.position = new Vector3(p.x, pos.y, p.z);
                    _pathIndex++;
                }
                else
                {
                    transform.position = pos + to / dist * step;
                    _targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    moving = true;
                }
            }

            if (!moving && _look)
            {
                Vector3 d = _lookPoint - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.04f) _targetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }

            if (_lie < 0.5f)
            {
                _yaw = Mathf.MoveTowardsAngle(_yaw, _targetYaw, (moving ? 420f : 160f) * dt);
                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            }

            _walkBlend = Mathf.MoveTowards(_walkBlend, moving ? Mathf.Clamp(moveSpeed / 2.2f, 0.6f, 1.6f) : 0f, dt * 5f);
            if (moving) _walkPhase += dt * Mathf.Clamp(moveSpeed, 0.8f, 7f) * 3.6f;

            _kneel = Mathf.MoveTowards(_kneel, _kneelTarget, dt * 2.5f);
            ApplyPose(dt);
        }

        private void ApplyPose(float dt)
        {
            float H = _h;
            float kneel = Mathf.SmoothStep(0f, 1f, _kneel);
            float run = Mathf.Clamp01(_walkBlend - 1f) * 2f; // koşarken daha geniş salınım

            float swing = Mathf.Sin(_walkPhase) * (26f + 14f * run) * Mathf.Min(1f, _walkBlend);
            float legSit = Mathf.Max(_sit, 0f);
            float lx = Mathf.Lerp(swing, -86f, legSit);
            float rx = Mathf.Lerp(-swing, -86f, legSit);
            // Diz çökme: bacaklar geriye katlanır (uyluk aşağı, dizler yerde)
            lx = Mathf.Lerp(lx, 80f, kneel);
            rx = Mathf.Lerp(rx, 80f, kneel);
            if (_legL != null) _legL.localRotation = Quaternion.Euler(lx, 0f, 0f);
            if (_legR != null) _legR.localRotation = Quaternion.Euler(rx, 0f, 0f);

            float cough = 0f;
            if (_coughTimer > 0f)
            {
                _coughTimer -= dt;
                float k = 1f - Mathf.Clamp01(_coughTimer / _coughDuration);
                cough = Mathf.Sin(k * Mathf.PI) * (0.7f + 0.3f * Mathf.Abs(Mathf.Sin(k * 18f)));
            }

            float armSwing = -swing * (0.7f + 0.3f * run);
            float handToMouth = cough * -110f;
            if (_armL != null) _armL.localRotation = Quaternion.Euler(-armSwing - 20f * kneel - 30f * legSit, 0f, -4f);
            if (_armR != null) _armR.localRotation = Quaternion.Euler(Mathf.Lerp(armSwing - 20f * kneel - 30f * legSit, handToMouth, cough), 0f, 4f);

            float bob = Mathf.Abs(Mathf.Sin(_walkPhase)) * H * 0.02f * Mathf.Min(1f, _walkBlend);
            float bow = 0f;
            if (_bowTimer > 0f)
            {
                _bowTimer -= dt;
                float k = 1f - Mathf.Clamp01(_bowTimer / _bowDuration);
                bow = Mathf.Sin(k * Mathf.PI) * _bowDepth;
            }

            if (_visual != null)
            {
                float lean = run * 9f + bow * 18f + cough * 16f + kneel * 8f;
                if (_lie > 0.5f)
                {
                    // -90° X: baş figürün arkasına, yüz göğe döner; gövde ortalansın diye yarım boy ileri kaydırılır.
                    _visual.localPosition = new Vector3(0f, H * 0.1f, H * 0.5f);
                    _visual.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                }
                else
                {
                    float down = H * 0.3f * kneel + H * 0.46f * legSit;
                    _visual.localPosition = new Vector3(0f, bob - down, 0f);
                    _visual.localRotation = Quaternion.Euler(lean - 6f * legSit, 0f, 0f);
                }
            }

            if (_headPivot != null)
            {
                float pitch = Mathf.Sin(Time.time * 0.8f + _seed) * 1.5f + bow * 18f + cough * 22f + kneel * 14f;
                float yaw = 0f;
                if (_talkTimer > 0f)
                {
                    _talkTimer -= dt;
                    _talkTime += dt;
                    pitch += Mathf.Sin(_talkTime * 5.2f) * 3f + Mathf.Sin(_talkTime * 1.7f) * 2f;
                    yaw = Mathf.Sin(_talkTime * 0.9f) * 6f;
                }
                if (_nodTimer > 0f)
                {
                    _nodTimer -= dt;
                    float k = 1f - Mathf.Clamp01(_nodTimer / _nodDuration);
                    pitch += Mathf.Sin(k * Mathf.PI) * 16f;
                }
                if (_lie > 0.5f) yaw += Mathf.Sin(Time.time * 0.4f + _seed) * 8f;
                _headPivot.localRotation = Quaternion.Euler(pitch, yaw, 0f);
            }
        }
    }
}
