using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.DivanCall
{
    public enum DivanFigureStyle
    {
        Lord,
        ElderBrother,
        Emperor,
        Kapikulu,
        Vizier,
        Scribe,
        Notable,
        Lala,
        /// <summary>
        /// Küçük ağabey (Ahır'daki gibi lacivert kaftan, kırmızı börk, kuşakta hançer). Chapter I'de sakalsız genç (1.58);
        /// Chapter II'de (altı yıl sonra) evde kalan tek ağabey: kısa sakallı, 1.78. Babayla sefere giden büyük ağabey
        /// (yeşil kaftan) dönmedi.
        /// </summary>
        YoungerBrother
    }

    /// <summary>
    /// Divan sahnesinin prosedürel insan figürü. Ahır'daki (StableFigure) kapsül gövde + küre baş üslubunun aynısı; bey baba
    /// (koyu kırmızı kaftan, kürk yaka, sorguçlu kavuk) ve ağabey (yeşil kaftan, beyaz kavuk, belde kılıç) aynı renk ve
    /// biçimdedir ki oyuncu onları tanısın. Chapter II'deki ağabey, Chapter I'in küçük ağabeyidir (lacivert kaftan, kırmızı börk,
    /// hançer); altı yıl geçtiği için artık kısa sakalı var.
    /// Eklenenler: İmparator (babadan iri; ak/altın kaftan, samur kürklü üst kaftan, kallavi kavuk, çift sorguç),
    /// kapıkulu (ak börk + yatırma, teber), vezir, kâtip (rahle başında bağdaş), divan ağaları ve Lala.
    /// Yürür (yol noktalarında yükseklik de izlenir: basamak inebilir), oturur / ayağa kalkar, konuşurken başını sallar,
    /// temenna eder (eğilir), elini uzatır (omza el koyma, "yeter" işareti). Collider'ı sadece istenirse olur.
    /// </summary>
    public class DivanFigure : MonoBehaviour
    {
        private float _h = 1.75f;
        private Transform _visual;
        private Transform _legL, _legR, _armL, _armR, _headPivot;

        private readonly List<Vector3> _path = new List<Vector3>();
        private int _pathIndex;
        private float _speed = 1.2f;
        private float _walkPhase;
        private float _walkBlend;
        private float _yaw;
        private float _targetYaw;
        private bool _look;
        private Vector3 _lookPoint;

        private bool _talking;
        private float _talkTime;
        private float _talkTimer;
        private float _nodTimer, _nodDuration = 1f;
        private float _bowTimer, _bowDuration = 1f, _bowDepth = 1f;
        private float _pointTimer, _pointDuration = 1f;
        private float _armHold, _armHoldTarget;
        private float _armHoldAngle = -70f;
        private float _seed;
        private bool _young;

        // Oturma: 1 = oturuyor (bacaklar önde, gövde kalça hizasına inmiş), 0 = ayakta.
        private float _sit, _sitTarget, _sitSpeed = 1f;
        private Vector3 _riseFrom, _riseTo;
        private bool _rising;
        private float _crossLegged;
        private CapsuleCollider _collider;

        public bool IsWalking => _pathIndex < _path.Count;
        public bool IsSeated => _sit > 0.5f;
        public float Height => _h;
        public Vector3 HeadPosition => _headPivot != null ? _headPivot.position + Vector3.up * (_h * 0.07f) : transform.position + Vector3.up * (_h * 0.92f);
        public Vector3 HemPosition => transform.position + transform.forward * (_h * 0.12f) + Vector3.up * (_h * 0.12f);

        public static DivanFigure Create(string name, DivanFigureStyle style, Vector3 groundPos, Transform parent, int variant = 0)
        {
            return Create(name, style, groundPos, parent, variant, false);
        }

        /// <summary>
        /// young = Chapter I (altı yıl önce): ağabeyler sakalsız ve Ahır'daki boylarında (büyük 1.74, küçük 1.58),
        /// babanın sakalı daha kısa ve koyu. false iken görünüm Chapter II'deki ile birebir aynıdır.
        /// </summary>
        public static DivanFigure Create(string name, DivanFigureStyle style, Vector3 groundPos, Transform parent, int variant, bool young)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, true);
            go.transform.position = groundPos;
            DivanFigure f = go.AddComponent<DivanFigure>();
            f._seed = Random.Range(0f, 10f);
            f._young = young;
            switch (style)
            {
                case DivanFigureStyle.Emperor: f._h = 1.94f; break;
                case DivanFigureStyle.Lord: f._h = 1.86f; break;
                case DivanFigureStyle.ElderBrother: f._h = young ? 1.74f : 1.80f; break;
                case DivanFigureStyle.YoungerBrother: f._h = young ? 1.58f : 1.78f; break;
                case DivanFigureStyle.Kapikulu: f._h = 1.80f; break;
                case DivanFigureStyle.Vizier: f._h = 1.74f; break;
                case DivanFigureStyle.Scribe: f._h = 1.66f; break;
                case DivanFigureStyle.Lala: f._h = 1.72f; break;
                default: f._h = 1.72f + (variant % 3) * 0.03f; break;
            }
            f.Build(style, variant);
            return f;
        }

        /// <summary>Oyuncunun içinden geçemesin diye dikey kapsül collider ekler (oturanlara gerekmez).</summary>
        public void AddBlocker(float radius = 0.3f)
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

        // ------------------------------------------------------------------
        // Görünüm
        // ------------------------------------------------------------------
        private void Build(DivanFigureStyle style, int variant)
        {
            float H = _h;
            GameObject visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(transform, false);
            _visual = visualGo.transform;

            Color robe, robeDark, sash, legs, hatMain, hatAccent, beard;
            bool hasBeard = false;
            float sashMetal = 0.25f;
            switch (style)
            {
                case DivanFigureStyle.Lord:
                    robe = new Color(0.50f, 0.10f, 0.11f); robeDark = new Color(0.30f, 0.06f, 0.07f);
                    sash = new Color(0.80f, 0.62f, 0.24f); legs = new Color(0.20f, 0.12f, 0.08f);
                    hatMain = new Color(0.95f, 0.93f, 0.88f); hatAccent = new Color(0.80f, 0.62f, 0.24f);
                    beard = _young ? new Color(0.20f, 0.14f, 0.11f) : new Color(0.24f, 0.18f, 0.14f); hasBeard = true;
                    break;
                case DivanFigureStyle.ElderBrother:
                    robe = new Color(0.16f, 0.34f, 0.24f); robeDark = new Color(0.10f, 0.22f, 0.15f);
                    sash = new Color(0.72f, 0.56f, 0.24f); legs = new Color(0.18f, 0.12f, 0.08f);
                    hatMain = new Color(0.93f, 0.91f, 0.85f); hatAccent = new Color(0.16f, 0.34f, 0.24f);
                    beard = new Color(0.20f, 0.14f, 0.10f); hasBeard = !_young;
                    break;
                case DivanFigureStyle.YoungerBrother:
                    // Ahır'daki küçük ağabeyin renkleri; Chapter II'de kısa sakallı
                    robe = new Color(0.16f, 0.22f, 0.45f); robeDark = new Color(0.10f, 0.14f, 0.30f);
                    sash = new Color(0.85f, 0.75f, 0.50f); legs = new Color(0.18f, 0.12f, 0.08f);
                    hatMain = new Color(0.62f, 0.12f, 0.12f); hatAccent = new Color(0.85f, 0.75f, 0.50f);
                    beard = new Color(0.20f, 0.14f, 0.10f); hasBeard = !_young;
                    break;
                case DivanFigureStyle.Emperor:
                    robe = new Color(0.92f, 0.86f, 0.70f); robeDark = new Color(0.62f, 0.44f, 0.16f);
                    sash = new Color(0.86f, 0.66f, 0.26f); legs = new Color(0.30f, 0.10f, 0.10f);
                    hatMain = new Color(0.98f, 0.97f, 0.94f); hatAccent = new Color(0.86f, 0.66f, 0.26f);
                    beard = new Color(0.30f, 0.26f, 0.22f); hasBeard = true;
                    break;
                case DivanFigureStyle.Kapikulu:
                    robe = new Color(0.18f, 0.24f, 0.46f); robeDark = new Color(0.46f, 0.10f, 0.10f);
                    sash = new Color(0.62f, 0.14f, 0.12f); legs = new Color(0.40f, 0.12f, 0.10f);
                    hatMain = new Color(0.94f, 0.92f, 0.86f); hatAccent = new Color(0.80f, 0.64f, 0.28f);
                    beard = new Color(0.14f, 0.10f, 0.08f); sashMetal = 0f;
                    break;
                case DivanFigureStyle.Vizier:
                    robe = new Color(0.10f, 0.30f, 0.32f); robeDark = new Color(0.06f, 0.18f, 0.20f);
                    sash = new Color(0.82f, 0.70f, 0.40f); legs = new Color(0.16f, 0.12f, 0.08f);
                    hatMain = new Color(0.96f, 0.95f, 0.91f); hatAccent = new Color(0.82f, 0.70f, 0.40f);
                    beard = new Color(0.86f, 0.85f, 0.82f); hasBeard = true;
                    break;
                case DivanFigureStyle.Scribe:
                    robe = new Color(0.46f, 0.36f, 0.22f); robeDark = new Color(0.30f, 0.22f, 0.13f);
                    sash = new Color(0.30f, 0.22f, 0.14f); legs = new Color(0.22f, 0.16f, 0.10f);
                    hatMain = new Color(0.92f, 0.90f, 0.84f); hatAccent = new Color(0.36f, 0.20f, 0.12f);
                    beard = new Color(0.34f, 0.28f, 0.22f); hasBeard = true; sashMetal = 0f;
                    break;
                case DivanFigureStyle.Lala:
                    robe = new Color(0.20f, 0.30f, 0.22f); robeDark = new Color(0.78f, 0.70f, 0.52f);
                    sash = new Color(0.55f, 0.14f, 0.12f); legs = new Color(0.20f, 0.14f, 0.10f);
                    hatMain = new Color(0.93f, 0.91f, 0.86f); hatAccent = new Color(0.55f, 0.14f, 0.12f);
                    beard = new Color(0.88f, 0.87f, 0.84f); hasBeard = true; sashMetal = 0f;
                    break;
                default: // Divan ağaları
                    Color[] robes =
                    {
                        new Color(0.40f, 0.20f, 0.10f), new Color(0.20f, 0.20f, 0.38f),
                        new Color(0.34f, 0.28f, 0.12f), new Color(0.30f, 0.12f, 0.24f)
                    };
                    robe = robes[Mathf.Abs(variant) % robes.Length];
                    robeDark = robe * 0.6f; robeDark.a = 1f;
                    sash = new Color(0.78f, 0.66f, 0.40f); legs = new Color(0.18f, 0.12f, 0.08f);
                    hatMain = new Color(0.94f, 0.93f, 0.88f); hatAccent = new Color(0.78f, 0.66f, 0.40f);
                    beard = variant % 2 == 0 ? new Color(0.24f, 0.18f, 0.14f) : new Color(0.62f, 0.60f, 0.56f);
                    hasBeard = true;
                    break;
            }

            Material robeMat = TrainingVisualUtils.CreateMaterial(robe, style == DivanFigureStyle.Emperor ? 0.35f : 0.15f, style == DivanFigureStyle.Emperor ? 0.1f : 0f);
            Material robeDarkMat = TrainingVisualUtils.CreateMaterial(robeDark, style == DivanFigureStyle.Emperor ? 0.45f : 0.12f, style == DivanFigureStyle.Emperor ? 0.3f : 0f);
            Material sashMat = TrainingVisualUtils.CreateMaterial(sash, 0.4f, sashMetal);
            Material legMat = TrainingVisualUtils.CreateMaterial(legs, 0.12f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.62f, 0.48f), 0.3f);
            Material hatMat = TrainingVisualUtils.CreateMaterial(hatMain, 0.2f);
            Material hatAccentMat = TrainingVisualUtils.CreateMaterial(hatAccent, 0.3f, style == DivanFigureStyle.Lord || style == DivanFigureStyle.Emperor ? 0.4f : 0f);
            Material beardMat = TrainingVisualUtils.CreateMaterial(beard, 0.1f);
            Material eyeMat = TrainingVisualUtils.CreateMaterial(new Color(0.06f, 0.05f, 0.05f), 0.6f);
            Material bootMat = TrainingVisualUtils.CreateMaterial(
                style == DivanFigureStyle.Kapikulu || style == DivanFigureStyle.Emperor ? new Color(0.62f, 0.48f, 0.16f) : new Color(0.16f, 0.10f, 0.07f), 0.3f);
            Material furMat = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.25f, 0.16f), 0.05f);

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

            // Gövde + uzun kaftan eteği
            TrainingVisualUtils.CreatePart("Torso", PrimitiveType.Capsule, _visual,
                new Vector3(0f, H * 0.66f, 0f), Vector3.zero, new Vector3(H * 0.25f, H * 0.2f, H * 0.18f), robeMat);
            TrainingVisualUtils.CreatePart("Skirt", PrimitiveType.Cylinder, _visual,
                new Vector3(0f, H * 0.36f, 0f), Vector3.zero, new Vector3(H * 0.27f, H * 0.17f, H * 0.21f), robeMat);
            TrainingVisualUtils.CreatePart("RobeFront", PrimitiveType.Cube, _visual,
                new Vector3(0f, H * 0.5f, H * 0.1f), Vector3.zero, new Vector3(H * 0.035f, H * 0.62f, H * 0.012f), sashMat);
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, _visual,
                new Vector3(0f, H * 0.52f, 0f), Vector3.zero, new Vector3(H * 0.265f, H * 0.025f, H * 0.195f), sashMat);

            switch (style)
            {
                case DivanFigureStyle.Lord:
                    // Kürk yaka + uzun üst kaftan (arkada, koyu) — Ahır'daki bey babanın aynısı
                    TrainingVisualUtils.CreatePart("FurCollar", PrimitiveType.Cylinder, _visual,
                        new Vector3(0f, H * 0.82f, 0f), Vector3.zero, new Vector3(H * 0.3f, H * 0.03f, H * 0.23f), furMat);
                    TrainingVisualUtils.CreatePart("OverRobe", PrimitiveType.Cube, _visual,
                        new Vector3(0f, H * 0.5f, -H * 0.085f), new Vector3(4f, 0f, 0f), new Vector3(H * 0.27f, H * 0.62f, H * 0.03f), robeDarkMat);
                    break;
                case DivanFigureStyle.Emperor:
                {
                    // Samur kürklü, önü açık altın üst kaftan: geniş kürk yaka, önde iki kürk şerit, arkada yere değen etek
                    Material sable = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.13f, 0.08f), 0.06f);
                    TrainingVisualUtils.CreatePart("FurCollar", PrimitiveType.Cylinder, _visual,
                        new Vector3(0f, H * 0.82f, -H * 0.01f), Vector3.zero, new Vector3(H * 0.36f, H * 0.045f, H * 0.27f), sable);
                    TrainingVisualUtils.CreatePart("OverRobeBack", PrimitiveType.Cube, _visual,
                        new Vector3(0f, H * 0.45f, -H * 0.1f), new Vector3(3f, 0f, 0f), new Vector3(H * 0.34f, H * 0.78f, H * 0.035f), robeDarkMat);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        TrainingVisualUtils.CreatePart("OverRobeSide", PrimitiveType.Cube, _visual,
                            new Vector3(s * H * 0.155f, H * 0.45f, 0f), new Vector3(0f, 0f, s * -3f), new Vector3(H * 0.035f, H * 0.78f, H * 0.2f), robeDarkMat);
                        TrainingVisualUtils.CreatePart("FurEdge", PrimitiveType.Cube, _visual,
                            new Vector3(s * H * 0.09f, H * 0.47f, H * 0.112f), new Vector3(0f, 0f, s * 2f), new Vector3(H * 0.05f, H * 0.74f, H * 0.02f), sable);
                    }
                    TrainingVisualUtils.CreatePart("FurHem", PrimitiveType.Cylinder, _visual,
                        new Vector3(0f, H * 0.08f, -H * 0.02f), Vector3.zero, new Vector3(H * 0.36f, H * 0.02f, H * 0.28f), sable);
                    break;
                }
                case DivanFigureStyle.ElderBrother:
                {
                    // Belde kılıç (sol yan)
                    Material steel = TrainingVisualUtils.CreateMaterial(new Color(0.25f, 0.18f, 0.12f), 0.4f, 0.2f);
                    TrainingVisualUtils.CreatePart("Sword", PrimitiveType.Cube, _visual,
                        new Vector3(-H * 0.15f, H * 0.4f, H * 0.02f), new Vector3(20f, 0f, -8f), new Vector3(H * 0.025f, H * 0.4f, H * 0.04f), steel);
                    TrainingVisualUtils.CreatePart("SwordHilt", PrimitiveType.Cube, _visual,
                        new Vector3(-H * 0.135f, H * 0.6f, H * 0.09f), new Vector3(20f, 0f, -8f), new Vector3(H * 0.07f, H * 0.012f, H * 0.012f), sashMat);
                    break;
                }
                case DivanFigureStyle.YoungerBrother:
                    // Kuşakta hançer (Ahır'daki gibi)
                    TrainingVisualUtils.CreatePart("Dagger", PrimitiveType.Cube, _visual,
                        new Vector3(H * 0.05f, H * 0.52f, H * 0.11f), new Vector3(0f, 0f, 25f), new Vector3(H * 0.022f, H * 0.12f, H * 0.02f), sashMat);
                    break;
                case DivanFigureStyle.Kapikulu:
                {
                    // Kırmızı dolama (üst kaftan) arkada, elde teber
                    TrainingVisualUtils.CreatePart("Dolama", PrimitiveType.Cube, _visual,
                        new Vector3(0f, H * 0.5f, -H * 0.085f), new Vector3(4f, 0f, 0f), new Vector3(H * 0.27f, H * 0.6f, H * 0.03f), robeDarkMat);
                    Material wood = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.20f, 0.11f), 0.25f);
                    Material blade = TrainingVisualUtils.CreateMaterial(new Color(0.70f, 0.72f, 0.75f), 0.65f, 0.75f);
                    TrainingVisualUtils.CreatePart("TeberShaft", PrimitiveType.Cylinder, _visual,
                        new Vector3(H * 0.2f, H * 0.62f, H * 0.08f), Vector3.zero, new Vector3(H * 0.022f, H * 0.62f, H * 0.022f), wood);
                    TrainingVisualUtils.CreatePart("TeberBlade", PrimitiveType.Cube, _visual,
                        new Vector3(H * 0.2f, H * 1.18f, H * 0.12f), new Vector3(0f, 90f, 0f), new Vector3(H * 0.12f, H * 0.14f, H * 0.012f), blade);
                    TrainingVisualUtils.CreatePart("TeberTip", PrimitiveType.Cube, _visual,
                        new Vector3(H * 0.2f, H * 1.3f, H * 0.08f), new Vector3(0f, 0f, 45f), new Vector3(H * 0.03f, H * 0.03f, H * 0.012f), blade);
                    break;
                }
                case DivanFigureStyle.Vizier:
                case DivanFigureStyle.Notable:
                    TrainingVisualUtils.CreatePart("FurCollar", PrimitiveType.Cylinder, _visual,
                        new Vector3(0f, H * 0.82f, 0f), Vector3.zero, new Vector3(H * 0.29f, H * 0.025f, H * 0.22f), furMat);
                    TrainingVisualUtils.CreatePart("OverRobe", PrimitiveType.Cube, _visual,
                        new Vector3(0f, H * 0.5f, -H * 0.085f), new Vector3(4f, 0f, 0f), new Vector3(H * 0.27f, H * 0.62f, H * 0.03f), robeDarkMat);
                    break;
                case DivanFigureStyle.Lala:
                    // Önde açık renk iç entari şeridi (gece odadaki Lala ile aynı renkler)
                    TrainingVisualUtils.CreatePart("InnerFront", PrimitiveType.Cube, _visual,
                        new Vector3(0f, H * 0.45f, H * 0.105f), Vector3.zero, new Vector3(H * 0.09f, H * 0.7f, H * 0.012f), robeDarkMat);
                    break;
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

            if (style == DivanFigureStyle.Scribe)
            {
                // Sağ elde kamış kalem
                TrainingVisualUtils.CreatePart("Kalem", PrimitiveType.Cylinder, _armR,
                    new Vector3(0f, -H * 0.33f, H * 0.03f), new Vector3(60f, 0f, 0f), new Vector3(H * 0.008f, H * 0.05f, H * 0.008f),
                    TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.50f, 0.30f), 0.3f));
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
                // Ağabeyin sakalı kısa, İmparator ve vezirinki uzun
                float len = style == DivanFigureStyle.ElderBrother || style == DivanFigureStyle.YoungerBrother ? 0.6f
                    : (_young && style == DivanFigureStyle.Lord) ? 0.85f
                    : (style == DivanFigureStyle.Emperor || style == DivanFigureStyle.Vizier || style == DivanFigureStyle.Lala ? 1.25f : 1f);
                TrainingVisualUtils.CreatePart("Beard", PrimitiveType.Sphere, _headPivot,
                    new Vector3(0f, H * (0.035f - 0.012f * len), H * 0.04f), Vector3.zero,
                    new Vector3(H * 0.09f, H * 0.08f * len, H * 0.06f), beardMat);
            }
            TrainingVisualUtils.CreatePart("Moustache", PrimitiveType.Cube, _headPivot,
                new Vector3(0f, H * 0.043f, H * 0.056f), Vector3.zero,
                new Vector3(H * (style == DivanFigureStyle.Kapikulu ? 0.07f : 0.045f), H * 0.009f, H * 0.009f), beardMat);

            BuildHeadwear(style, hatMat, hatAccentMat);
        }

        private void BuildHeadwear(DivanFigureStyle style, Material hatMat, Material hatAccentMat)
        {
            float H = _h;
            Material red = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.10f, 0.10f), 0.25f);
            switch (style)
            {
                case DivanFigureStyle.Lord:
                    // Büyük kavuk + altın bant + sorguç (Ahır'daki bey babanın aynısı)
                    TrainingVisualUtils.CreatePart("Kavuk", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.15f, 0f), Vector3.zero, new Vector3(H * 0.19f, H * 0.13f, H * 0.19f), hatMat);
                    TrainingVisualUtils.CreatePart("KavukTop", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.2f, 0f), Vector3.zero, new Vector3(H * 0.08f, H * 0.03f, H * 0.08f), red);
                    TrainingVisualUtils.CreatePart("KavukBand", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.115f, 0f), Vector3.zero, new Vector3(H * 0.155f, H * 0.012f, H * 0.155f), hatAccentMat);
                    TrainingVisualUtils.CreatePart("Sorguc", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.2f, H * 0.075f), new Vector3(-12f, 0f, 0f), new Vector3(H * 0.012f, H * 0.06f, H * 0.012f), hatAccentMat);
                    TrainingVisualUtils.CreatePart("SorgucJewel", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.15f, H * 0.095f), Vector3.zero, Vector3.one * (H * 0.022f),
                        TrainingVisualUtils.CreateMaterial(new Color(0.15f, 0.55f, 0.45f), 0.8f));
                    break;
                case DivanFigureStyle.Emperor:
                {
                    // Kallavi kavuk: babanınkinden geniş ve yüksek, sarık sargıları, iki sorguç, yakut sorguç taşı
                    TrainingVisualUtils.CreatePart("KavukWrap", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.16f, 0f), Vector3.zero, new Vector3(H * 0.25f, H * 0.15f, H * 0.25f), hatMat);
                    TrainingVisualUtils.CreatePart("KavukBody", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.24f, 0f), Vector3.zero, new Vector3(H * 0.17f, H * 0.07f, H * 0.17f), hatMat);
                    TrainingVisualUtils.CreatePart("KavukDome", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.31f, 0f), Vector3.zero, new Vector3(H * 0.17f, H * 0.06f, H * 0.17f), hatMat);
                    TrainingVisualUtils.CreatePart("KavukBand", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.205f, 0f), Vector3.zero, new Vector3(H * 0.2f, H * 0.01f, H * 0.2f), hatAccentMat);
                    Material plume = TrainingVisualUtils.CreateMaterial(new Color(0.08f, 0.07f, 0.07f), 0.3f);
                    Material ruby = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.05f, 0.08f), 0.85f, 0f, new Color(0.25f, 0.01f, 0.02f));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        TrainingVisualUtils.CreatePart("Sorguc", PrimitiveType.Capsule, _headPivot,
                            new Vector3(s * H * 0.03f, H * 0.33f, H * 0.1f), new Vector3(-10f, 0f, s * -14f), new Vector3(H * 0.018f, H * 0.075f, H * 0.012f), plume);
                    }
                    TrainingVisualUtils.CreatePart("SorgucHolder", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.22f, H * 0.12f), new Vector3(-12f, 0f, 0f), new Vector3(H * 0.018f, H * 0.04f, H * 0.018f), hatAccentMat);
                    TrainingVisualUtils.CreatePart("SorgucJewel", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.19f, H * 0.13f), Vector3.zero, Vector3.one * (H * 0.03f), ruby);
                    break;
                }
                case DivanFigureStyle.ElderBrother:
                    TrainingVisualUtils.CreatePart("Kavuk", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.135f, 0f), Vector3.zero, new Vector3(H * 0.15f, H * 0.1f, H * 0.15f), hatMat);
                    TrainingVisualUtils.CreatePart("KavukTop", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.175f, 0f), Vector3.zero, new Vector3(H * 0.065f, H * 0.025f, H * 0.065f), hatAccentMat);
                    break;
                case DivanFigureStyle.YoungerBrother:
                    // Kırmızı börk + altın bant (Ahır'daki gibi)
                    TrainingVisualUtils.CreatePart("Bork", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.15f, -H * 0.01f), new Vector3(-6f, 0f, 0f), new Vector3(H * 0.11f, H * 0.06f, H * 0.11f), hatMat);
                    TrainingVisualUtils.CreatePart("BorkBand", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.105f, 0f), Vector3.zero, new Vector3(H * 0.118f, H * 0.012f, H * 0.118f), hatAccentMat);
                    break;
                case DivanFigureStyle.Kapikulu:
                    // Ak börk: uzun beyaz keçe, önde altın kaşıklık, arkaya sarkan yatırma
                    TrainingVisualUtils.CreatePart("Bork", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.2f, -H * 0.01f), new Vector3(-5f, 0f, 0f), new Vector3(H * 0.11f, H * 0.11f, H * 0.11f), hatMat);
                    TrainingVisualUtils.CreatePart("BorkBand", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.11f, 0f), Vector3.zero, new Vector3(H * 0.12f, H * 0.014f, H * 0.12f), hatAccentMat);
                    TrainingVisualUtils.CreatePart("Kasiklik", PrimitiveType.Cube, _headPivot,
                        new Vector3(0f, H * 0.17f, H * 0.058f), new Vector3(-5f, 0f, 0f), new Vector3(H * 0.025f, H * 0.09f, H * 0.012f), hatAccentMat);
                    TrainingVisualUtils.CreatePart("Yatirma", PrimitiveType.Cube, _headPivot,
                        new Vector3(0f, H * 0.16f, -H * 0.11f), new Vector3(-28f, 0f, 0f), new Vector3(H * 0.1f, H * 0.2f, H * 0.012f), hatMat);
                    break;
                case DivanFigureStyle.Vizier:
                    // Yüksek, kubbeli kallavi (İmparatorunkinden küçük), altın şerit
                    TrainingVisualUtils.CreatePart("KavukBody", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.19f, 0f), Vector3.zero, new Vector3(H * 0.15f, H * 0.08f, H * 0.15f), hatMat);
                    TrainingVisualUtils.CreatePart("KavukDome", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.27f, 0f), Vector3.zero, new Vector3(H * 0.15f, H * 0.07f, H * 0.15f), hatMat);
                    TrainingVisualUtils.CreatePart("KavukBand", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.2f, 0f), new Vector3(0f, 0f, 18f), new Vector3(H * 0.158f, H * 0.008f, H * 0.158f), hatAccentMat);
                    break;
                case DivanFigureStyle.Scribe:
                    TrainingVisualUtils.CreatePart("Sarik", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.13f, 0f), Vector3.zero, new Vector3(H * 0.14f, H * 0.08f, H * 0.14f), hatMat);
                    TrainingVisualUtils.CreatePart("SarikTop", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.16f, 0f), Vector3.zero, new Vector3(H * 0.06f, H * 0.02f, H * 0.06f), hatAccentMat);
                    break;
                case DivanFigureStyle.Lala:
                    TrainingVisualUtils.CreatePart("Turban", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.14f, 0f), Vector3.zero, new Vector3(H * 0.17f, H * 0.11f, H * 0.17f), hatMat);
                    TrainingVisualUtils.CreatePart("TurbanTop", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.19f, 0f), Vector3.zero, new Vector3(H * 0.07f, H * 0.03f, H * 0.07f), hatAccentMat);
                    break;
                default:
                    TrainingVisualUtils.CreatePart("Kavuk", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, H * 0.14f, 0f), Vector3.zero, new Vector3(H * 0.16f, H * 0.11f, H * 0.16f), hatMat);
                    TrainingVisualUtils.CreatePart("KavukTop", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, H * 0.18f, 0f), Vector3.zero, new Vector3(H * 0.065f, H * 0.025f, H * 0.065f), hatAccentMat);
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

        /// <summary>True iken (yürümüyorsa) verilen noktaya doğru döner.</summary>
        public void SetLookAt(bool on, Vector3 point)
        {
            _look = on;
            _lookPoint = point;
        }

        /// <summary>Noktaları sırayla yürüyerek izler. Noktaların yüksekliği de izlenir (basamak inip çıkar).</summary>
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

        public void SetTalking(bool talking)
        {
            _talking = talking;
        }

        /// <summary>Verilen süre boyunca konuşur gibi başını sallar (üst üste çağrılırsa süre uzar).</summary>
        public void TalkFor(float seconds)
        {
            _talkTimer = Mathf.Max(_talkTimer, seconds);
        }

        /// <summary>Satır sol tıkla geçilince konuşma baş sallantısını bitirir.</summary>
        public void StopTalking()
        {
            _talkTimer = 0f;
        }

        public void Nod(float duration = 0.9f)
        {
            _nodDuration = Mathf.Max(0.2f, duration);
            _nodTimer = _nodDuration;
        }

        /// <summary>Temenna: gövde öne eğilir, baş düşer, sonra doğrulur. depth 1 = derin.</summary>
        public void Bow(float duration = 1.6f, float depth = 1f)
        {
            _bowDuration = Mathf.Max(0.3f, duration);
            _bowTimer = _bowDuration;
            _bowDepth = depth;
        }

        /// <summary>Sağ kolu öne kaldırıp bir şeyi gösterir ("yeter" işareti, buyur etme).</summary>
        public void Point(float duration = 2.2f)
        {
            _pointDuration = Mathf.Max(0.4f, duration);
            _pointTimer = _pointDuration;
        }

        /// <summary>Sağ kolu verilen açıda tutar (omza el koyma). angle: omuzdan öne doğru, -90 = yatay.</summary>
        public void HoldArm(bool on, float angle = -70f)
        {
            _armHoldTarget = on ? 1f : 0f;
            _armHoldAngle = angle;
        }

        /// <summary>Oturtur (anında). seatPoint: kalçanın oturduğu yüzey noktası. crossLegged: yere bağdaş.</summary>
        public void SitAt(Vector3 seatPoint, Vector3 faceToward, bool crossLegged = false)
        {
            StopWalking();
            transform.position = seatPoint;
            FacePoint(faceToward, true);
            _crossLegged = crossLegged ? 1f : 0f;
            _sit = _sitTarget = 1f;
            _rising = false;
            ApplyPose(0f);
        }

        /// <summary>Oturduğu yerden kalkar ve verilen ayakta durma noktasına geçer.</summary>
        public void RiseTo(Vector3 standPoint, float seconds = 1.1f)
        {
            if (_sit <= 0.001f) return;
            _riseFrom = transform.position;
            _riseTo = standPoint;
            _rising = true;
            _sitTarget = 0f;
            _sitSpeed = 1f / Mathf.Max(0.1f, seconds);
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------
        private void Update()
        {
            float dt = Time.deltaTime;
            bool moving = false;

            if (_rising)
            {
                _sit = Mathf.MoveTowards(_sit, _sitTarget, _sitSpeed * dt);
                float k = Mathf.SmoothStep(0f, 1f, 1f - _sit);
                transform.position = Vector3.Lerp(_riseFrom, _riseTo, k);
                if (_sit <= 0f)
                {
                    _rising = false;
                    _crossLegged = 0f;
                    transform.position = _riseTo;
                }
            }
            else if (_pathIndex < _path.Count)
            {
                Vector3 pos = transform.position;
                Vector3 target = _path[_pathIndex];
                Vector3 to = target - pos;
                Vector3 flat = new Vector3(to.x, 0f, to.z);
                float dist = to.magnitude;
                float step = _speed * dt;
                if (dist <= step || dist < 0.02f)
                {
                    transform.position = target;
                    _pathIndex++;
                }
                else
                {
                    transform.position = pos + to / dist * step;
                    if (flat.sqrMagnitude > 0.0004f) _targetYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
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

            ApplyPose(dt);
        }

        private void ApplyPose(float dt)
        {
            float H = _h;
            float sit = Mathf.SmoothStep(0f, 1f, _sit);

            // Bacaklar: yürürken sallanır; otururken öne uzanır (bağdaşta yanlara açılır)
            float swing = Mathf.Sin(_walkPhase) * 26f * _walkBlend;
            float splay = _crossLegged * 38f * sit;
            if (_legL != null) _legL.localRotation = Quaternion.Euler(Mathf.Lerp(swing, -86f, sit), -splay, 0f);
            if (_legR != null) _legR.localRotation = Quaternion.Euler(Mathf.Lerp(-swing, -86f, sit), splay, 0f);

            // Kollar
            float armSwing = -swing * 0.7f;
            float point = 0f;
            if (_pointTimer > 0f)
            {
                _pointTimer -= dt;
                float k = 1f - Mathf.Clamp01(_pointTimer / _pointDuration);
                point = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 5f)) * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, (1f - k) * 5f));
            }
            _armHold = Mathf.MoveTowards(_armHold, _armHoldTarget, dt * 2.2f);
            float sitArms = -38f * sit; // otururken eller dizlerde
            float rightBase = Mathf.Lerp(armSwing + sitArms, -80f, point);
            rightBase = Mathf.Lerp(rightBase, _armHoldAngle, Mathf.SmoothStep(0f, 1f, _armHold));
            if (_armL != null) _armL.localRotation = Quaternion.Euler(-armSwing + sitArms, 0f, -4f);
            if (_armR != null) _armR.localRotation = Quaternion.Euler(rightBase, 0f, 4f);

            // Gövde: yürürken iner-kalkar, otururken kalça yüzeye iner, temennada öne eğilir
            float bob = Mathf.Abs(Mathf.Sin(_walkPhase)) * H * 0.018f * _walkBlend;
            float bow = 0f;
            if (_bowTimer > 0f)
            {
                _bowTimer -= dt;
                float k = 1f - Mathf.Clamp01(_bowTimer / _bowDuration);
                bow = Mathf.Sin(k * Mathf.PI) * _bowDepth;
            }
            if (_visual != null)
            {
                _visual.localPosition = new Vector3(0f, bob - H * 0.46f * sit, 0f);
                _visual.localRotation = Quaternion.Euler(bow * 16f, 0f, 0f);
            }

            if (_headPivot != null)
            {
                float pitch = Mathf.Sin(Time.time * 0.8f + _seed) * 1.5f + bow * 18f;
                float yaw = 0f;
                if (_talkTimer > 0f) _talkTimer -= dt;
                if (_talking || _talkTimer > 0f)
                {
                    _talkTime += dt;
                    pitch += Mathf.Sin(_talkTime * 5.2f) * 3f + Mathf.Sin(_talkTime * 1.7f) * 2f;
                    yaw = Mathf.Sin(_talkTime * 0.9f) * 5f;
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
