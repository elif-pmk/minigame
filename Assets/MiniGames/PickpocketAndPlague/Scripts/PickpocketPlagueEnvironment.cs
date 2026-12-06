using System.Collections.Generic;
using Game.Core;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.PickpocketAndPlague
{
    public class CrowdPerson
    {
        public Transform Transform;
        public Vector3 HomePos;
        public Vector3 TargetPos;
        public float WalkSpeed;
        public float WaitTimer;
        public PickpocketPlagueFigure Figure;
    }

    /// <summary>
    /// Yankesici ve Veba sahnesinin prosedürel dünyası (16. yy. Osmanlı kasabası, düz dönem renkleri):
    ///  - Çarşı meydanı: taş zemin döşemesi; dört yanda altı taş, üstü bağdadi sıvalı, cumbalı (çıkmalı), kiremit çatılı
    ///    dükkânlı evler; kepenkleri açık dükkânlar ve tezgâhlar (baharat çuvalları, bakır, nar, kumaş, ekmek), ortada
    ///    saçaklı şadırvan, çınar, uzakta kurşun kubbe ve minare. Kalabalık toprak renkleri giyer; yankesicinin SARI külahı
    ///    meydandaki tek sarı baştır (parlayan işaret yok).
    ///  - Veba mahallesi (aynı sahnede, 120 m kuzeyde): solgun sıva, kapalı kepenk ve pencereler, kapılarda tebeşir işaretleri,
    ///    tütsü dumanı yükselen mangallar, hasır yataklarda hastalar ve öksürük, hekimlerin ecza masası, üç yardım yeri
    ///    (aş kazanı + çuvallar, şifa çadırı + kavanozlar, karantina hekim masası). Yardım yerleri bir direğe asılı fenerle
    ///    okunur; dağıtım başlayınca ateş yanar, buhar / tütsü yükselir, insanlar sıraya girer.
    /// Etkileşim bulunmaz (FPS denetleyicisi çarpışmasızdır); engel çemberleri <see cref="ResolveObstacles"/> ile çözülür.
    /// </summary>
    public partial class PickpocketPlagueEnvironment : MonoBehaviour
    {
        public static readonly Vector3 MarketCenter = Vector3.zero;
        public static readonly Vector3 MarketPlayerSpawn = new Vector3(0f, 0f, -13.5f);
        public static readonly Vector3 VerdictAnchor = new Vector3(0f, 0f, -2.5f);

        public static readonly Vector3 PlagueCenter = new Vector3(0f, 0f, 120f);
        public static readonly Vector3 PlagueDoctorCamPos = new Vector3(0f, 1.72f, 114.2f);
        public static readonly Vector3 PlagueDoctorLookTarget = new Vector3(0f, 1.48f, 120.5f);
        public static readonly Vector3 PlaguePlayerSpawn = new Vector3(0f, 0f, 108.5f);

        public Transform ThiefTransform { get; private set; }
        /// <summary>Artık parlayan küre değil: yankesicinin elindeki çalıntı kese (yakalanınca geri alınır, gizlenir).</summary>
        public Transform ThiefMarker { get; private set; }
        public PickpocketPlagueFigure ThiefFigure { get; private set; }
        public List<CrowdPerson> Crowd { get; private set; } = new List<CrowdPerson>();

        public Vector3[] ReliefStationPositions { get; private set; }
        public string[] ReliefStationNames { get; private set; }
        /// <summary>Her yardım yerinin direğe asılı feneri.</summary>
        public Transform[] ReliefStationMarkers { get; private set; }

        /// <summary>Yöneticinin zamanla düşürdüğü yankesici hız çarpanı (zorluk düşer).</summary>
        public float ThiefSpeedScale { get; set; } = 1f;
        public bool ThiefStumbled { get; private set; }

        private struct Circle
        {
            public Vector2 C;
            public float R;
        }

        private readonly List<Circle> _marketObstacles = new List<Circle>();
        private readonly List<Circle> _plagueObstacles = new List<Circle>();
        private readonly Dictionary<long, Material> _mats = new Dictionary<long, Material>();

        private Vector3[] _thiefWaypoints;
        private int _thiefWpIndex;
        private bool _thiefRunning;
        private float _thiefPause;
        private bool _crowdWandering = true;
        private System.Random _rng = new System.Random(303);

        private readonly List<PickpocketPlagueFigure> _merchants = new List<PickpocketPlagueFigure>();
        private readonly List<PickpocketPlagueFigure> _guards = new List<PickpocketPlagueFigure>();
        private readonly PickpocketPlagueFigure[] _doctors = new PickpocketPlagueFigure[3];

        // Veba mahallesi canlıları
        private readonly List<PickpocketPlagueFigure> _sick = new List<PickpocketPlagueFigure>();
        private readonly List<AudioSource> _sickAudio = new List<AudioSource>();
        private readonly List<float> _coughTimers = new List<float>();
        private readonly List<PickpocketPlagueFigure> _walkers = new List<PickpocketPlagueFigure>();
        private Vector3[] _walkerSpots;

        private GameObject[] _stationOn;
        private Light[] _stationLamp;
        private bool[] _stationDone;
        private readonly List<PickpocketPlagueFigure>[] _stationQueue = new List<PickpocketPlagueFigure>[3];
        private Vector3[] _queueSpawn;

        private readonly List<SmokeColumn> _smoke = new List<SmokeColumn>();
        private readonly List<Flicker> _flicker = new List<Flicker>();

        private AudioSource _marketAmbience;
        private AudioSource _plagueAmbience;
        private bool _plagueActive;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------
        public void BuildIfNeeded()
        {
            if (transform.Find("PickpocketPlague_Root") != null) return;
            FeltWorld.BeginScene();

            GameObject rootGo = new GameObject("PickpocketPlague_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            BuildCrowdedMarket(root);
            BuildPlagueCourtyard(root);
            BuildAmbience(root);
            FeltFinish(root);
        }

        private Material M(Color c, float smooth = 0.12f, float metal = 0f)
        {
            long key = ((long)Mathf.RoundToInt(c.r * 255f) << 32) | ((long)Mathf.RoundToInt(c.g * 255f) << 24)
                | ((long)Mathf.RoundToInt(c.b * 255f) << 16) | ((long)Mathf.RoundToInt(smooth * 100f) << 8) | (long)Mathf.RoundToInt(metal * 100f);
            if (_mats.TryGetValue(key, out Material m) && m != null) return m;
            m = TrainingVisualUtils.CreateMaterial(c, smooth, metal);
            _mats[key] = m;
            return m;
        }

        private Material Glow(Color c, Color emission)
        {
            return TrainingVisualUtils.CreateMaterial(c, 0.2f, 0f, emission);
        }

        private static GameObject Box(string n, Transform p, Vector3 pos, Vector3 scale, Material m)
        {
            return TrainingVisualUtils.CreatePart(n, PrimitiveType.Cube, p, pos, Vector3.zero, scale, m);
        }

        private static GameObject Box(string n, Transform p, Vector3 pos, Vector3 euler, Vector3 scale, Material m)
        {
            return TrainingVisualUtils.CreatePart(n, PrimitiveType.Cube, p, pos, euler, scale, m);
        }

        private static GameObject Cyl(string n, Transform p, Vector3 pos, Vector3 euler, Vector3 scale, Material m)
        {
            return TrainingVisualUtils.CreatePart(n, PrimitiveType.Cylinder, p, pos, euler, scale, m);
        }

        private static GameObject Sph(string n, Transform p, Vector3 pos, Vector3 scale, Material m)
        {
            return TrainingVisualUtils.CreatePart(n, PrimitiveType.Sphere, p, pos, Vector3.zero, scale, m);
        }

        private static Transform Group(string n, Transform p, Vector3 localPos, float yaw = 0f)
        {
            Transform t = new GameObject(n).transform;
            t.SetParent(p, false);
            t.localPosition = localPos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        private float R01() { return (float)_rng.NextDouble(); }

        // ------------------------------------------------------------------
        // Çarşı meydanı
        // ------------------------------------------------------------------
        private void BuildCrowdedMarket(Transform root)
        {
            Transform market = Group("CrowdedMarket", root, Vector3.zero);

            BuildPaving(market, 20f, false);
            BuildHouseRows(market, 18.5f, false);
            BuildSkyline(market, new Vector3(15f, 0f, 44f), new Vector3(2f, 0f, 52f));

            // Saçaklı şadırvan (hüküm meydanı)
            BuildSadirvan(market, new Vector3(0f, 0f, 3.5f));
            _marketObstacles.Add(new Circle { C = new Vector2(0f, 3.5f), R = 2.3f });

            // Çınar
            BuildPlaneTree(market, new Vector3(-7.5f, 0f, 13.6f), false);
            _marketObstacles.Add(new Circle { C = new Vector2(-7.5f, 13.6f), R = 0.8f });

            // Tezgâhlar (konum ve yönler eskisi gibi)
            BuildStall(market, "Stall_1", new Vector3(-13f, 0f, -7f), 90f, 0, new Color(0.52f, 0.20f, 0.15f));
            BuildStall(market, "Stall_2", new Vector3(13f, 0f, -7f), -90f, 1, new Color(0.24f, 0.28f, 0.42f));
            BuildStall(market, "Stall_3", new Vector3(-13f, 0f, 6f), 90f, 2, new Color(0.80f, 0.74f, 0.62f));
            BuildStall(market, "Stall_4", new Vector3(13f, 0f, 6f), -90f, 3, new Color(0.34f, 0.40f, 0.30f));
            BuildStall(market, "Stall_5", new Vector3(0f, 0f, 14f), 180f, 4, new Color(0.56f, 0.36f, 0.24f));

            // Kalabalık: toprak renkli entariler, ak / ham keten sarıklar, feraceli kadınlar. Sarı kimsede yok.
            Crowd.Clear();
            for (int i = 0; i < 20; i++)
            {
                Vector3 p = RandomFreeMarketPoint(10.5f);
                PPFigureStyle style = i % 4 == 1 ? PPFigureStyle.Woman : PPFigureStyle.Townsman;
                PickpocketPlagueFigure f = PickpocketPlagueFigure.Create("CrowdNPC_" + i, style, p, market, i);
                f.FacePoint(p + new Vector3(R01() - 0.5f, 0f, R01() - 0.5f), true);
                f.SetExternalMotion(true);
                AttachFelt(f, i, false);   // ahali yaşlı (Buyuk), feraceli → Cariye
                Crowd.Add(new CrowdPerson
                {
                    Transform = f.transform,
                    Figure = f,
                    HomePos = p,
                    TargetPos = p,
                    WalkSpeed = 1.0f + R01() * 0.6f,
                    WaitTimer = R01() * 2.5f
                });
            }

            // Kaçan yankesici: sarı külah, kısa kırmızımsı yelek; elinde çalıntı deri kese
            ThiefFigure = PickpocketPlagueFigure.Create("FleeingPickpocket", PPFigureStyle.Thief, new Vector3(0f, 0f, -2.5f), market, 0);
            ThiefFigure.SetExternalMotion(true);
            ThiefTransform = ThiefFigure.transform;
            Transform pouch = Group("StolenPouch", ThiefFigure.CarryPoint, new Vector3(0f, -0.06f, 0f));
            Sph("Pouch", pouch, Vector3.zero, new Vector3(0.16f, 0.2f, 0.15f), M(new Color(0.42f, 0.24f, 0.12f), 0.3f));
            Cyl("PouchTie", pouch, new Vector3(0f, 0.09f, 0f), Vector3.zero, new Vector3(0.07f, 0.02f, 0.07f), M(new Color(0.80f, 0.62f, 0.26f), 0.5f, 0.6f));
            ThiefMarker = pouch;
            // keçe yankesici (genç): 3D'de sarıyı yalnızca o giyer → keçe hâline safran tonu; çalıntı kese görünür kalır
            FeltCharacterView thiefFelt = AttachFelt(ThiefFigure, 0, false, pouch);
            if (thiefFelt != null) thiefFelt.SetTint(new Color(1f, 0.85f, 0.35f));

            _thiefWaypoints = new Vector3[]
            {
                new Vector3(-8.5f, 0f, -2.0f),
                new Vector3(-9.0f, 0f, 9.5f),
                new Vector3(1.5f, 0f, 10.2f),
                new Vector3(9.5f, 0f, 6.5f),
                new Vector3(8.5f, 0f, -6.5f),
                new Vector3(-2.5f, 0f, -8.5f)
            };

            // Hükümde yankesicinin iki yanına gelen subaşı adamları (kovalamacada sokak ağzında beklerler)
            for (int s = 0; s < 2; s++)
            {
                Vector3 post = new Vector3(s == 0 ? -16.2f : 16.2f, 0f, 0.6f);
                PickpocketPlagueFigure g = PickpocketPlagueFigure.Create("MarketGuard_" + s, PPFigureStyle.Guard, post, market, s);
                g.FacePoint(Vector3.zero, true);
                g.SetExternalMotion(true);
                _guards.Add(g);
                AttachFelt(g, s, false);
            }
        }

        private Vector3 RandomFreeMarketPoint(float extent)
        {
            Vector3 p = Vector3.zero;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                p = new Vector3((R01() * 2f - 1f) * extent, 0f, (R01() * 2f - 1f) * extent);
                if (new Vector2(p.x, p.z + 13.5f).magnitude < 4f) continue; // oyuncunun başlangıcı
                if (InsideAny(_marketObstacles, p, 0.6f)) continue;
                break;
            }
            return p;
        }

        private static bool InsideAny(List<Circle> list, Vector3 p, float pad)
        {
            Vector2 q = new Vector2(p.x, p.z);
            for (int i = 0; i < list.Count; i++)
            {
                if ((q - list[i].C).magnitude < list[i].R + pad) return true;
            }
            return false;
        }

        /// <summary>Oyuncu (ya da bir figür) konumunu tezgâh / şadırvan / masa gibi engel çemberlerinin dışına iter.</summary>
        public Vector3 ResolveObstacles(Vector3 p, bool plague, float radius = 0.35f)
        {
            List<Circle> list = plague ? _plagueObstacles : _marketObstacles;
            Vector3 origin = plague ? PlagueCenter : Vector3.zero;
            for (int i = 0; i < list.Count; i++)
            {
                Vector2 c = list[i].C + new Vector2(origin.x, origin.z);
                Vector2 q = new Vector2(p.x, p.z);
                Vector2 d = q - c;
                float min = list[i].R + radius;
                float m = d.magnitude;
                if (m < min)
                {
                    Vector2 n = m > 0.001f ? d / m : Vector2.up;
                    q = c + n * min;
                    p.x = q.x;
                    p.z = q.y;
                }
            }
            return p;
        }

        // ------------------------------------------------------------------
        // Zemin, evler, silüet
        // ------------------------------------------------------------------
        private void BuildPaving(Transform parent, float half, bool plague)
        {
            Box("Grout", parent, new Vector3(0f, -0.25f, 0f), new Vector3(half * 2f + 14f, 0.5f, half * 2f + 14f),
                M(plague ? new Color(0.24f, 0.23f, 0.21f) : new Color(0.34f, 0.31f, 0.27f), 0.05f));
            Color a = plague ? new Color(0.40f, 0.39f, 0.36f) : new Color(0.62f, 0.57f, 0.49f);
            Color b = plague ? new Color(0.33f, 0.33f, 0.31f) : new Color(0.54f, 0.50f, 0.44f);
            Material[] slabMats = { M(a, 0.1f), M(Color.Lerp(a, b, 0.5f), 0.1f), M(b, 0.1f) };
            const float tile = 4f;
            int n = Mathf.CeilToInt(half * 2f / tile);
            for (int ix = 0; ix < n; ix++)
            {
                for (int iz = 0; iz < n; iz++)
                {
                    float x = -half + tile * (ix + 0.5f);
                    float z = -half + tile * (iz + 0.5f);
                    Box("Slab", parent, new Vector3(x, -0.04f + R01() * 0.025f, z), new Vector3(0, (R01() - 0.5f) * 2f, 0),
                        new Vector3(tile - 0.12f, 0.1f, tile - 0.12f), slabMats[_rng.Next(slabMats.Length)]);
                }
            }

            if (plague)
            {
                // Dağılmış saman, çamur ve su birikintileri
                Material straw = M(new Color(0.56f, 0.50f, 0.36f), 0.05f);
                Material mud = M(new Color(0.20f, 0.18f, 0.15f), 0.75f);
                for (int i = 0; i < 18; i++)
                {
                    Vector3 p = new Vector3((R01() * 2f - 1f) * (half - 2f), 0.02f, (R01() * 2f - 1f) * (half - 2f));
                    Box("Straw", parent, p, new Vector3(0f, R01() * 180f, 0f), new Vector3(0.6f + R01() * 0.8f, 0.02f, 0.3f + R01() * 0.4f), straw);
                }
                for (int i = 0; i < 7; i++)
                {
                    Vector3 p = new Vector3((R01() * 2f - 1f) * (half - 3f), 0.015f, (R01() * 2f - 1f) * (half - 3f));
                    float r = 0.8f + R01() * 1.4f;
                    Cyl("Puddle", parent, p, Vector3.zero, new Vector3(r, 0.01f, r * (0.6f + R01() * 0.4f)), mud);
                }
            }
            else
            {
                // Ortadan geçen yağmur oluğu
                Box("Gutter", parent, new Vector3(0f, 0.005f, -11f), new Vector3(30f, 0.02f, 0.3f), M(new Color(0.40f, 0.37f, 0.33f), 0.2f));
            }
        }

        /// <summary>Dört yanda bitişik evler; doğu ve batı ortasında birer dar sokak ağzı (sonunda bir ev görünür).</summary>
        private void BuildHouseRows(Transform parent, float edge, bool plague)
        {
            float[] widths = { 5.5f, 6.5f, 5f, 7f, 6f, 6.5f };
            int variant = plague ? 7 : 0;
            for (int side = 0; side < 4; side++)
            {
                float yaw = side == 0 ? 180f : side == 1 ? 0f : side == 2 ? 90f : -90f;
                float x = -edge - 1f;
                int k = side * 2;
                while (x < edge + 1f)
                {
                    float w = widths[k % widths.Length];
                    k++;
                    float mid = x + w * 0.5f;
                    bool alley = (side == 2 || side == 3) && Mathf.Abs(mid) < 3f;
                    if (alley)
                    {
                        // Sokak ağzı: boşluk + derinde kapatan bir ev
                        Vector3 back = SidePoint(side, edge + 7.5f, mid);
                        BuildHouse(parent, back, yaw, 6.5f, variant++, plague);
                        x += 3.2f;
                        continue;
                    }
                    if (x + w > edge + 1f) w = edge + 1f - x;
                    if (w < 2.5f) break;
                    BuildHouse(parent, SidePoint(side, edge, x + w * 0.5f), yaw, w, variant++, plague);
                    x += w;
                }
            }
        }

        private static Vector3 SidePoint(int side, float edge, float along)
        {
            switch (side)
            {
                case 0: return new Vector3(along, 0f, edge);    // kuzey (yüz güneye)
                case 1: return new Vector3(along, 0f, -edge);   // güney (yüz kuzeye)
                case 2: return new Vector3(-edge, 0f, along);   // batı (yüz doğuya)
                default: return new Vector3(edge, 0f, along);   // doğu (yüz batıya)
            }
        }

        private void BuildHouse(Transform parent, Vector3 pos, float yaw, float w, int variant, bool plague)
        {
            Transform h = Group("House_" + variant, parent, pos, yaw);
            Color[] plasters =
            {
                new Color(0.87f, 0.83f, 0.74f), new Color(0.80f, 0.67f, 0.49f), new Color(0.80f, 0.68f, 0.62f),
                new Color(0.71f, 0.73f, 0.72f), new Color(0.84f, 0.78f, 0.63f)
            };
            Color plaster = plasters[variant % plasters.Length];
            if (plague) plaster = Color.Lerp(plaster, new Color(0.52f, 0.52f, 0.48f), 0.42f);
            Material stone = M(plague ? new Color(0.44f, 0.43f, 0.40f) : new Color(0.60f, 0.55f, 0.47f), 0.08f);
            Material stoneDark = M(plague ? new Color(0.33f, 0.32f, 0.30f) : new Color(0.46f, 0.42f, 0.36f), 0.08f);
            Material plasterM = M(plaster, 0.06f);
            Material timber = M(new Color(0.25f, 0.17f, 0.11f), 0.1f);
            Material dark = M(new Color(0.07f, 0.055f, 0.045f), 0.05f);
            Material door = M(new Color(0.33f, 0.22f, 0.13f), 0.12f);
            Material roof = M(plague ? new Color(0.42f, 0.27f, 0.21f) : new Color(0.62f, 0.33f, 0.22f), 0.08f);

            const float D = 5f;
            float gH = 3.0f;
            float uH = 2.5f + (variant % 3) * 0.2f;
            const float over = 0.7f;

            Box("Ground", h, new Vector3(0f, gH * 0.5f, -D * 0.5f), new Vector3(w, gH, D), stone);
            Box("Plinth", h, new Vector3(0f, 0.18f, 0.03f), new Vector3(w, 0.36f, 0.08f), stoneDark);

            // Dükkân ağzı ve yanında ev kapısı
            float openW = Mathf.Clamp(w - 2.2f, 1.8f, 3.6f);
            float side = variant % 2 == 0 ? -1f : 1f;
            float openX = side * Mathf.Max(0f, (w - openW) * 0.5f - 1.15f);
            float doorX = openX - side * (openW * 0.5f + 0.7f);
            bool hasDoor = Mathf.Abs(doorX) + 0.5f < w * 0.5f;
            Box("Opening", h, new Vector3(openX, 1.25f, 0.02f), new Vector3(openW, 2.3f, 0.06f), dark);
            Box("Lintel", h, new Vector3(openX, 2.47f, 0.05f), new Vector3(openW + 0.3f, 0.16f, 0.12f), timber);
            if (hasDoor)
            {
                Box("DoorFrame", h, new Vector3(doorX, 1.12f, 0.03f), new Vector3(1.05f, 2.24f, 0.06f), timber);
                Box("Door", h, new Vector3(doorX, 1.05f, 0.06f), new Vector3(0.86f, 2.08f, 0.06f), door);
                Box("DoorRing", h, new Vector3(doorX + 0.25f, 1.05f, 0.1f), new Vector3(0.06f, 0.06f, 0.03f), M(new Color(0.20f, 0.18f, 0.16f), 0.4f, 0.5f));
            }

            if (!plague)
            {
                // Açık dükkân: kepenğin üst kanadı saçak gibi kaldırılmış, alt kanadı tezgâh olmuş
                Box("Kepenk_Up", h, new Vector3(openX, 2.58f, 0.5f), new Vector3(-16f, 0f, 0f), new Vector3(openW + 0.2f, 0.05f, 1.05f), door);
                Box("Kepenk_Counter", h, new Vector3(openX, 0.42f, 0.38f), new Vector3(openW, 0.84f, 0.62f), door);
                AddGoods(h, new Vector3(openX, 0.84f, 0.38f), openW, variant);
            }
            else
            {
                // Kapalı kepenk (demir lamalı) ve kapıda / kepenkte tebeşir işareti
                Material shut = M(new Color(0.29f, 0.21f, 0.14f), 0.08f);
                Material iron = M(new Color(0.16f, 0.15f, 0.14f), 0.35f, 0.4f);
                Box("Kepenk_Closed", h, new Vector3(openX, 1.25f, 0.08f), new Vector3(openW, 2.3f, 0.07f), shut);
                for (int b = 0; b < 2; b++)
                {
                    Box("KepenkBar", h, new Vector3(openX, 0.75f + b * 1.0f, 0.13f), new Vector3(openW, 0.06f, 0.03f), iron);
                }
                Box("KepenkSeam", h, new Vector3(openX, 1.25f, 0.12f), new Vector3(0.03f, 2.3f, 0.02f), M(new Color(0.12f, 0.09f, 0.06f), 0.05f));
                if (variant % 3 != 2)
                {
                    Vector3 markPos = hasDoor ? new Vector3(doorX, 1.35f, 0.1f) : new Vector3(openX + 0.6f, 1.45f, 0.13f);
                    ChalkMark(h, markPos, variant);
                }
            }

            // Çıkma altındaki eli böğründeler (dirsekler)
            for (float x = -w * 0.5f + 0.45f; x <= w * 0.5f - 0.4f; x += 0.95f)
            {
                Box("Corbel", h, new Vector3(x, gH - 0.12f, over * 0.5f), new Vector3(0.12f, 0.22f, over), timber);
            }

            // Cumbalı üst kat (bağdadi sıva + ahşap kirişler)
            Box("Upper", h, new Vector3(0f, gH + uH * 0.5f, -D * 0.5f + over * 0.5f), new Vector3(w, uH, D + over), plasterM);
            Box("BeamLow", h, new Vector3(0f, gH + 0.07f, over + 0.01f), new Vector3(w + 0.02f, 0.14f, 0.06f), timber);
            Box("BeamTop", h, new Vector3(0f, gH + uH - 0.07f, over + 0.01f), new Vector3(w + 0.02f, 0.14f, 0.06f), timber);
            for (int s = -1; s <= 1; s += 2)
            {
                Box("CornerPost", h, new Vector3(s * (w * 0.5f - 0.06f), gH + uH * 0.5f, over + 0.01f), new Vector3(0.12f, uH, 0.06f), timber);
            }

            int nWin = w > 6.2f ? 3 : 2;
            float spacing = w / nWin;
            Material shutter = M(plague ? new Color(0.30f, 0.23f, 0.16f) : new Color(0.34f, 0.24f, 0.15f), 0.08f);
            for (int i = 0; i < nWin; i++)
            {
                float x = -w * 0.5f + spacing * (i + 0.5f);
                float y = gH + uH * 0.52f;
                Box("WinFrame", h, new Vector3(x, y, over + 0.02f), new Vector3(0.88f, 1.15f, 0.04f), timber);
                bool closed = plague || (variant + i) % 5 == 0;
                if (closed)
                {
                    // İki kanatlı kapalı pencere kepengi
                    Box("WinShutter", h, new Vector3(x, y, over + 0.05f), new Vector3(0.74f, 1.0f, 0.04f), shutter);
                    Box("WinShutterSeam", h, new Vector3(x, y, over + 0.075f), new Vector3(0.025f, 1.0f, 0.01f), dark);
                }
                else
                {
                    // Kafesli pencere
                    Box("WinDark", h, new Vector3(x, y, over + 0.035f), new Vector3(0.74f, 1.0f, 0.03f), dark);
                    for (int g = -1; g <= 1; g++)
                    {
                        Box("Kafes_V", h, new Vector3(x + g * 0.2f, y, over + 0.06f), new Vector3(0.035f, 1.0f, 0.02f), timber);
                        Box("Kafes_H", h, new Vector3(x, y + g * 0.28f, over + 0.06f), new Vector3(0.74f, 0.035f, 0.02f), timber);
                    }
                }
            }

            // Kiremit çatı: 45° döndürülmüş kutu + basık pivot = alçak beşik çatı (saçaklar taşar)
            Transform rp = Group("RoofPivot", h, new Vector3(0f, gH + uH, -D * 0.5f + over * 0.5f));
            rp.localScale = new Vector3(1f, 0.36f, 1f);
            float span = D + over + 1.0f;
            float s45 = span / 1.41421f;
            Box("Roof", rp, Vector3.zero, new Vector3(45f, 0f, 0f), new Vector3(w + 0.6f, s45, s45), roof);

            if (variant % 3 == 1)
            {
                Vector3 chimney = new Vector3(w * 0.28f, gH + uH + 0.9f, -D * 0.62f);
                Box("Chimney", h, chimney, new Vector3(0.45f, 1.5f, 0.45f), stoneDark);
                Box("ChimneyCap", h, chimney + new Vector3(0f, 0.8f, 0f), new Vector3(0.62f, 0.08f, 0.62f), stoneDark);
                if (plague)
                {
                    AddSmoke(h, chimney + new Vector3(0f, 0.9f, 0f), new Color(0.30f, 0.30f, 0.29f), 0.7f, 5);
                }
            }
        }

        private void ChalkMark(Transform h, Vector3 pos, int variant)
        {
            Material chalk = M(new Color(0.92f, 0.91f, 0.86f), 0.02f);
            if (variant % 2 == 0)
            {
                // Çarpı
                Box("Chalk_X1", h, pos, new Vector3(0f, 0f, 38f), new Vector3(0.05f, 0.75f, 0.012f), chalk);
                Box("Chalk_X2", h, pos, new Vector3(0f, 0f, -38f), new Vector3(0.05f, 0.75f, 0.012f), chalk);
            }
            else
            {
                // Halka ve içinden dikey çizgi (hekimin uğradığı ev)
                for (int i = 0; i < 12; i++)
                {
                    float a = i / 12f * Mathf.PI * 2f;
                    Box("Chalk_Ring", h, pos + new Vector3(Mathf.Cos(a) * 0.3f, Mathf.Sin(a) * 0.3f, 0f),
                        new Vector3(0f, 0f, a * Mathf.Rad2Deg), new Vector3(0.04f, 0.17f, 0.012f), chalk);
                }
                Box("Chalk_Line", h, pos, new Vector3(0.04f, 0.6f, 0.012f), chalk);
            }
        }

        private void AddGoods(Transform h, Vector3 top, float width, int variant)
        {
            int kind = variant % 5;
            float x0 = top.x - width * 0.5f + 0.3f;
            int count = Mathf.Max(2, Mathf.FloorToInt((width - 0.4f) / 0.45f));
            for (int i = 0; i < count; i++)
            {
                Vector3 p = new Vector3(x0 + i * ((width - 0.6f) / Mathf.Max(1, count - 1)), top.y, top.z);
                switch (kind)
                {
                    case 0: // bakır kaplar
                    {
                        Material copper = M(new Color(0.62f, 0.34f, 0.20f), 0.55f, 0.65f);
                        float r = 0.18f + (i % 3) * 0.05f;
                        Cyl("Copper", h, p + new Vector3(0f, r * 0.6f, 0f), Vector3.zero, new Vector3(r * 1.6f, r * 0.6f, r * 1.6f), copper);
                        break;
                    }
                    case 1: // çömlekler
                    {
                        Material clay = M(i % 2 == 0 ? new Color(0.62f, 0.38f, 0.24f) : new Color(0.52f, 0.34f, 0.24f), 0.2f);
                        Sph("Pot", h, p + new Vector3(0f, 0.17f, 0f), new Vector3(0.3f, 0.34f, 0.3f), clay);
                        Cyl("PotNeck", h, p + new Vector3(0f, 0.36f, 0f), Vector3.zero, new Vector3(0.13f, 0.05f, 0.13f), clay);
                        break;
                    }
                    case 2: // kumaş topları
                    {
                        Color[] cloth = { new Color(0.48f, 0.17f, 0.15f), new Color(0.23f, 0.27f, 0.42f), new Color(0.80f, 0.75f, 0.64f), new Color(0.30f, 0.38f, 0.28f) };
                        Cyl("Bolt", h, p + new Vector3(0f, 0.1f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.18f, 0.28f, 0.18f), M(cloth[i % cloth.Length], 0.1f));
                        break;
                    }
                    case 3: // sepetler (meyve)
                    {
                        Material basket = M(new Color(0.55f, 0.42f, 0.26f), 0.08f);
                        Cyl("Basket", h, p + new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.38f, 0.08f, 0.38f), basket);
                        Material fruit = M(i % 2 == 0 ? new Color(0.58f, 0.14f, 0.12f) : new Color(0.52f, 0.52f, 0.26f), 0.35f);
                        Sph("Fruit", h, p + new Vector3(0f, 0.2f, 0f), new Vector3(0.3f, 0.14f, 0.3f), fruit);
                        break;
                    }
                    default: // ekmek
                    {
                        Material bread = M(new Color(0.70f, 0.50f, 0.28f), 0.15f);
                        Sph("Bread", h, p + new Vector3(0f, 0.07f, 0f), new Vector3(0.34f, 0.12f, 0.22f), bread);
                        break;
                    }
                }
            }
        }

        private void BuildSkyline(Transform parent, Vector3 minaret, Vector3 dome)
        {
            Material stone = M(new Color(0.74f, 0.71f, 0.64f), 0.08f);
            Material lead = M(new Color(0.50f, 0.53f, 0.56f), 0.35f, 0.3f);
            // Minare: gövde, şerefe, külah
            Cyl("Minaret", parent, minaret + new Vector3(0f, 11f, 0f), Vector3.zero, new Vector3(1.5f, 11f, 1.5f), stone);
            Cyl("Serefe", parent, minaret + new Vector3(0f, 17.5f, 0f), Vector3.zero, new Vector3(2.3f, 0.25f, 2.3f), stone);
            Cyl("Kulah1", parent, minaret + new Vector3(0f, 22.6f, 0f), Vector3.zero, new Vector3(1.5f, 0.6f, 1.5f), lead);
            Cyl("Kulah2", parent, minaret + new Vector3(0f, 23.6f, 0f), Vector3.zero, new Vector3(1.0f, 0.5f, 1.0f), lead);
            Cyl("Kulah3", parent, minaret + new Vector3(0f, 24.5f, 0f), Vector3.zero, new Vector3(0.5f, 0.5f, 0.5f), lead);
            // Kurşun kubbe ve kasnağı
            Cyl("Kasnak", parent, dome + new Vector3(0f, 7f, 0f), Vector3.zero, new Vector3(13f, 2f, 13f), stone);
            Sph("Dome", parent, dome + new Vector3(0f, 9f, 0f), new Vector3(13f, 9f, 13f), lead);
            Box("MosqueBody", parent, dome + new Vector3(0f, 3f, 0f), new Vector3(16f, 6f, 16f), stone);
        }

        private void BuildSadirvan(Transform parent, Vector3 pos)
        {
            Transform s = Group("Sadirvan", parent, pos);
            Material marble = M(new Color(0.80f, 0.78f, 0.72f), 0.3f);
            Material marbleDark = M(new Color(0.64f, 0.62f, 0.57f), 0.3f);
            Material water = M(new Color(0.16f, 0.24f, 0.24f), 0.92f);
            Material lead = M(new Color(0.48f, 0.50f, 0.52f), 0.35f, 0.3f);
            Material timber = M(new Color(0.26f, 0.18f, 0.12f), 0.1f);

            Cyl("Step", s, new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(4.2f, 0.08f, 4.2f), marbleDark);
            Cyl("Basin", s, new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(3.4f, 0.32f, 3.4f), marble);
            Cyl("Water", s, new Vector3(0f, 0.78f, 0f), Vector3.zero, new Vector3(3.0f, 0.02f, 3.0f), water);
            Cyl("Core", s, new Vector3(0f, 1.3f, 0f), Vector3.zero, new Vector3(0.9f, 0.6f, 0.9f), marble);
            Sph("CoreDome", s, new Vector3(0f, 1.9f, 0f), new Vector3(0.9f, 0.5f, 0.9f), marble);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                Cyl("Lule", s, new Vector3(Mathf.Cos(a) * 0.48f, 1.1f, Mathf.Sin(a) * 0.48f), new Vector3(0f, 0f, 90f),
                    new Vector3(0.05f, 0.08f, 0.05f), M(new Color(0.62f, 0.50f, 0.26f), 0.5f, 0.6f));
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.3f;
                Cyl("Post", s, new Vector3(Mathf.Cos(a) * 1.6f, 1.75f, Mathf.Sin(a) * 1.6f), Vector3.zero, new Vector3(0.14f, 1.05f, 0.14f), timber);
            }
            Cyl("Eave", s, new Vector3(0f, 2.85f, 0f), Vector3.zero, new Vector3(4.8f, 0.06f, 4.8f), timber);
            Cyl("Roof1", s, new Vector3(0f, 3.0f, 0f), Vector3.zero, new Vector3(4.4f, 0.12f, 4.4f), lead);
            Cyl("Roof2", s, new Vector3(0f, 3.25f, 0f), Vector3.zero, new Vector3(3.0f, 0.14f, 3.0f), lead);
            Cyl("Roof3", s, new Vector3(0f, 3.5f, 0f), Vector3.zero, new Vector3(1.6f, 0.14f, 1.6f), lead);
            Sph("Alem", s, new Vector3(0f, 3.75f, 0f), new Vector3(0.22f, 0.22f, 0.22f), M(new Color(0.78f, 0.62f, 0.28f), 0.5f, 0.6f));
        }

        private void BuildPlaneTree(Transform parent, Vector3 pos, bool bare)
        {
            Transform t = Group(bare ? "BareTree" : "PlaneTree", parent, pos);
            Material bark = M(new Color(0.46f, 0.42f, 0.36f), 0.08f);
            Cyl("Trunk", t, new Vector3(0f, 2.2f, 0f), Vector3.zero, new Vector3(0.9f, 2.2f, 0.9f), bark);
            Cyl("BranchA", t, new Vector3(0.8f, 4.6f, 0.2f), new Vector3(0f, 0f, -35f), new Vector3(0.4f, 1.3f, 0.4f), bark);
            Cyl("BranchB", t, new Vector3(-0.7f, 4.8f, -0.3f), new Vector3(10f, 0f, 30f), new Vector3(0.35f, 1.2f, 0.35f), bark);
            if (bare)
            {
                Cyl("Twig", t, new Vector3(1.6f, 5.8f, 0.4f), new Vector3(0f, 0f, -55f), new Vector3(0.14f, 0.8f, 0.14f), bark);
                Cyl("Twig2", t, new Vector3(-1.4f, 6.0f, -0.4f), new Vector3(0f, 0f, 50f), new Vector3(0.12f, 0.7f, 0.12f), bark);
                return;
            }
            Material leafA = M(new Color(0.30f, 0.40f, 0.22f), 0.08f);
            Material leafB = M(new Color(0.36f, 0.46f, 0.26f), 0.08f);
            Vector3[] blobs =
            {
                new Vector3(0f, 6.4f, 0f), new Vector3(1.8f, 5.8f, 0.6f), new Vector3(-1.7f, 6.0f, -0.4f),
                new Vector3(0.5f, 5.6f, -1.8f), new Vector3(-0.6f, 5.7f, 1.7f), new Vector3(0.2f, 7.4f, 0.3f)
            };
            for (int i = 0; i < blobs.Length; i++)
            {
                float r = 2.6f + (i % 3) * 0.5f;
                Sph("Leaves", t, blobs[i], new Vector3(r, r * 0.75f, r), i % 2 == 0 ? leafA : leafB);
            }
        }

        private void BuildStall(Transform parent, string name, Vector3 localPos, float yaw, int kind, Color canopyColor)
        {
            Transform st = Group(name, parent, localPos, yaw);
            Material wood = M(new Color(0.36f, 0.25f, 0.15f), 0.1f);
            Material canvas = M(canopyColor, 0.06f);
            Material canvasEdge = M(canopyColor * 0.75f, 0.06f);

            Box("Counter", st, new Vector3(0f, 0.42f, 0f), new Vector3(4.0f, 0.84f, 1.2f), wood);
            Box("CounterTop", st, new Vector3(0f, 0.86f, 0f), new Vector3(4.2f, 0.05f, 1.3f), M(new Color(0.44f, 0.31f, 0.19f), 0.15f));
            for (int s = -1; s <= 1; s += 2)
            {
                Cyl("PostF", st, new Vector3(s * 1.95f, 1.25f, 0.62f), Vector3.zero, new Vector3(0.1f, 1.25f, 0.1f), wood);
                Cyl("PostB", st, new Vector3(s * 1.95f, 1.5f, -0.62f), Vector3.zero, new Vector3(0.1f, 1.5f, 0.1f), wood);
            }
            Box("Awning", st, new Vector3(0f, 2.75f, 0.05f), new Vector3(-12f, 0f, 0f), new Vector3(4.5f, 0.05f, 1.9f), canvas);
            Box("AwningValance", st, new Vector3(0f, 2.48f, 0.98f), new Vector3(4.5f, 0.32f, 0.03f), canvasEdge);
            StitchStall(st, canopyColor);

            // Mallar
            for (int i = 0; i < 6; i++)
            {
                float x = -1.6f + i * 0.64f;
                switch (kind)
                {
                    case 0: // baharat çuvalları: ağzı kıvrık, üstü yığın
                    {
                        Color[] spice =
                        {
                            new Color(0.48f, 0.28f, 0.16f), new Color(0.56f, 0.18f, 0.14f), new Color(0.62f, 0.40f, 0.20f),
                            new Color(0.40f, 0.42f, 0.24f), new Color(0.36f, 0.22f, 0.16f), new Color(0.66f, 0.50f, 0.30f)
                        };
                        Cyl("Sack", st, new Vector3(x, 1.08f, 0.1f), Vector3.zero, new Vector3(0.46f, 0.2f, 0.46f), M(new Color(0.70f, 0.62f, 0.48f), 0.05f));
                        Sph("Heap", st, new Vector3(x, 1.3f, 0.1f), new Vector3(0.4f, 0.18f, 0.4f), M(spice[i], 0.05f));
                        break;
                    }
                    case 1: // bakır ibrik ve sahanlar
                    {
                        Material copper = M(new Color(0.64f, 0.35f, 0.20f), 0.6f, 0.7f);
                        if (i % 2 == 0)
                        {
                            Sph("Ibrik", st, new Vector3(x, 1.08f, 0.1f), new Vector3(0.3f, 0.38f, 0.3f), copper);
                            Cyl("IbrikNeck", st, new Vector3(x, 1.32f, 0.1f), Vector3.zero, new Vector3(0.1f, 0.1f, 0.1f), copper);
                        }
                        else
                        {
                            Cyl("Sahan", st, new Vector3(x, 0.93f, 0.15f), Vector3.zero, new Vector3(0.5f, 0.04f, 0.5f), copper);
                        }
                        break;
                    }
                    case 2: // nar ve ayva sepetleri
                    {
                        Cyl("Basket", st, new Vector3(x, 0.96f, 0.1f), Vector3.zero, new Vector3(0.52f, 0.1f, 0.52f), M(new Color(0.55f, 0.42f, 0.26f), 0.06f));
                        Color fruit = i % 2 == 0 ? new Color(0.58f, 0.14f, 0.12f) : new Color(0.60f, 0.56f, 0.30f);
                        for (int f = 0; f < 3; f++)
                        {
                            Sph("Fruit", st, new Vector3(x + (f - 1) * 0.12f, 1.1f + (f == 1 ? 0.06f : 0f), 0.1f + (f == 1 ? 0.05f : -0.03f)),
                                Vector3.one * 0.17f, M(fruit, 0.4f));
                        }
                        break;
                    }
                    case 3: // dürülmüş kilimler
                    {
                        Color[] rugs = { new Color(0.52f, 0.18f, 0.16f), new Color(0.26f, 0.28f, 0.44f), new Color(0.62f, 0.52f, 0.36f) };
                        Cyl("Rug", st, new Vector3(x, 1.02f, 0.1f), new Vector3(90f, 0f, 0f), new Vector3(0.28f, 0.55f, 0.28f), M(rugs[i % rugs.Length], 0.06f));
                        break;
                    }
                    default: // ekmek, simit
                    {
                        Material bread = M(new Color(0.72f, 0.50f, 0.27f), 0.15f);
                        Sph("Bread", st, new Vector3(x, 0.96f, 0.05f), new Vector3(0.44f, 0.14f, 0.28f), bread);
                        Sph("Bread2", st, new Vector3(x + 0.1f, 1.08f, 0.15f), new Vector3(0.3f, 0.1f, 0.2f), bread);
                        break;
                    }
                }
            }

            // Tezgâhın arkasında esnaf
            PickpocketPlagueFigure merchant = PickpocketPlagueFigure.Create(name + "_Esnaf", PPFigureStyle.Merchant,
                st.TransformPoint(new Vector3(0.4f, 0f, -1.1f)), parent, kind);
            merchant.FacePoint(st.TransformPoint(new Vector3(0f, 0f, 4f)), true);
            _merchants.Add(merchant);
            AttachFelt(merchant, kind, false);

            // Engel çemberleri (tezgâh boyunca)
            for (int s = -1; s <= 1; s++)
            {
                Vector3 c = st.TransformPoint(new Vector3(s * 1.4f, 0f, 0f));
                _marketObstacles.Add(new Circle { C = new Vector2(c.x, c.z), R = 0.95f });
            }
        }

        // ------------------------------------------------------------------
        // Veba mahallesi
        // ------------------------------------------------------------------
        private void BuildPlagueCourtyard(Transform root)
        {
            Transform plague = Group("PlagueQuarter", root, PlagueCenter);

            BuildPaving(plague, 18f, true);
            BuildHouseRows(plague, 16.5f, true);
            BuildSkyline(plague, new Vector3(-14f, 0f, 40f), new Vector3(8f, 0f, 48f));
            BuildPlaneTree(plague, new Vector3(-12.5f, 0f, -11.5f), true);
            _plagueObstacles.Add(new Circle { C = new Vector2(-12.5f, -11.5f), R = 0.8f });

            // Tütsü mangalları (ardıç dumanı)
            Vector3[] braziers = { new Vector3(-5.5f, 0f, -7f), new Vector3(5.5f, 0f, -7f), new Vector3(-12f, 0f, 6.5f), new Vector3(12f, 0f, 6.5f) };
            for (int i = 0; i < braziers.Length; i++)
            {
                BuildBrazier(plague, braziers[i], true, "Mangal_" + i);
                _plagueObstacles.Add(new Circle { C = new Vector2(braziers[i].x, braziers[i].z), R = 0.6f });
            }

            // Hastalar: kuzey duvarı boyunca saçak altında hasır yataklar
            Material canvas = M(new Color(0.60f, 0.57f, 0.50f), 0.05f);
            Material wood = M(new Color(0.30f, 0.21f, 0.13f), 0.1f);
            for (int s = -1; s <= 1; s += 2)
            {
                Transform lean = Group("LeanTo", plague, new Vector3(s * 9f, 0f, 14.2f));
                Box("Canvas", lean, new Vector3(0f, 2.3f, -0.3f), new Vector3(-18f, 0f, 0f), new Vector3(7f, 0.05f, 2.8f), canvas);
                StitchPanel(lean, new Vector3(0f, 2.3f, -0.3f), new Vector3(-18f, 0f, 0f), 7f, 2.8f, 0.05f, 0.12f, new Color(0.36f, 0.30f, 0.24f));
                for (int p = -1; p <= 1; p += 2)
                {
                    Cyl("Pole", lean, new Vector3(p * 3.3f, 1.0f, -1.5f), Vector3.zero, new Vector3(0.09f, 1.0f, 0.09f), wood);
                }
            }
            Vector3[] pallets = { new Vector3(-10.8f, 0f, 14f), new Vector3(-7.4f, 0f, 14f), new Vector3(7.4f, 0f, 14f), new Vector3(10.8f, 0f, 14f) };
            Material straw = M(new Color(0.58f, 0.52f, 0.38f), 0.05f);
            Material blanket = M(new Color(0.46f, 0.40f, 0.34f), 0.05f);
            for (int i = 0; i < pallets.Length; i++)
            {
                Box("Hasir", plague, pallets[i] + new Vector3(0f, 0.05f, -0.1f), new Vector3(1.0f, 0.1f, 2.0f), straw);
                Cyl("RolledBlanket", plague, pallets[i] + new Vector3(0f, 0.15f, 0.85f), new Vector3(0f, 0f, 90f), new Vector3(0.22f, 0.42f, 0.22f), blanket);
                PickpocketPlagueFigure sick = PickpocketPlagueFigure.Create("Sick_" + i, PPFigureStyle.Sick, PlagueCenter + pallets[i] + new Vector3(0f, 0.08f, 0f), plague, i);
                sick.FacePoint(PlagueCenter + pallets[i] + Vector3.back, true);
                sick.LieDown();
                RegisterSick(sick);
                AttachFelt(sick, i, true);
                LayFeltDown(sick, 0.2f);
                _plagueObstacles.Add(new Circle { C = new Vector2(pallets[i].x, pallets[i].z - 0.1f), R = 1.0f });
            }
            // Duvara yaslanmış iki hasta
            Vector3[] sitters = { new Vector3(-15.5f, 0f, -5.5f), new Vector3(15.5f, 0f, 3.5f) };
            for (int i = 0; i < sitters.Length; i++)
            {
                PickpocketPlagueFigure sick = PickpocketPlagueFigure.Create("SickSitting_" + i, PPFigureStyle.Sick, PlagueCenter + sitters[i], plague, i + 4);
                sick.FacePoint(PlagueCenter + new Vector3(0f, 0f, sitters[i].z), true);
                sick.SitAgainstWall();
                RegisterSick(sick);
                AttachFelt(sick, i + 4, true);
                _plagueObstacles.Add(new Circle { C = new Vector2(sitters[i].x, sitters[i].z), R = 0.8f });
            }
            // Hastalara bakan kadın (diz çökmüş)
            PickpocketPlagueFigure carer = PickpocketPlagueFigure.Create("Carer", PPFigureStyle.Woman, PlagueCenter + new Vector3(-9.1f, 0f, 12.6f), plague, 1);
            carer.FacePoint(PlagueCenter + new Vector3(-9.1f, 0f, 20f), true);
            carer.SetKneelImmediate(true);
            AttachFelt(carer, 1, true);

            // Sokak ağızlarında bekçiler
            for (int s = 0; s < 2; s++)
            {
                Vector3 post = new Vector3(s == 0 ? -15.2f : 15.2f, 0f, 1.8f);
                PickpocketPlagueFigure g = PickpocketPlagueFigure.Create("PlagueGuard_" + s, PPFigureStyle.Guard, PlagueCenter + post, plague, s);
                g.FacePoint(PlagueCenter, true);
                AttachFelt(g, s, true);
            }

            // Ağzı bezli, ağır adımlarla geçen birkaç kişi
            _walkerSpots = new[]
            {
                new Vector3(-13f, 0f, -13f), new Vector3(-6f, 0f, -12.5f), new Vector3(6f, 0f, -12.5f), new Vector3(13f, 0f, -12f),
                new Vector3(13.5f, 0f, -4f), new Vector3(-13.5f, 0f, -3.5f), new Vector3(-5f, 0f, 5f), new Vector3(5f, 0f, 5.5f)
            };
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = PlagueCenter + _walkerSpots[i * 2];
                PickpocketPlagueFigure w = PickpocketPlagueFigure.Create("PlagueWalker_" + i, PPFigureStyle.Sick, p, plague, i + 7);
                _walkers.Add(w);
                AttachFelt(w, i + 7, true);
            }

            // Ölü arabası değil: erzak arabası (aş yerinin yanında)
            BuildCart(plague, new Vector3(-13.2f, 0f, -7.5f));
            _plagueObstacles.Add(new Circle { C = new Vector2(-13.2f, -7.5f), R = 1.3f });

            // Hekimlerin ecza masası ve üç hekim (Hekimbaşı, Eczacıbaşı, Karantina Tabibi)
            BuildDoctorsTable(plague, new Vector3(0f, 0f, -0.5f));
            _doctors[0] = PickpocketPlagueFigure.Create("Doctor_Head", PPFigureStyle.Hekim, PlagueCenter + new Vector3(0f, 0f, 0.8f), plague, 0);
            _doctors[1] = PickpocketPlagueFigure.Create("Doctor_Apothecary", PPFigureStyle.Hekim, PlagueCenter + new Vector3(-2.2f, 0f, 0.3f), plague, 1);
            _doctors[2] = PickpocketPlagueFigure.Create("Doctor_Quarantine", PPFigureStyle.Hekim, PlagueCenter + new Vector3(2.2f, 0f, 0.3f), plague, 2);
            for (int i = 0; i < 3; i++)
            {
                _doctors[i].FacePoint(PlagueDoctorCamPos, true);
                AttachFelt(_doctors[i], i, true);   // hekimler yaşlı (Buyuk)
            }
            for (int s = -1; s <= 1; s++)
            {
                _plagueObstacles.Add(new Circle { C = new Vector2(s * 2.0f, -0.4f), R = 1.15f });
            }

            BuildReliefStations(plague);
        }

        private void RegisterSick(PickpocketPlagueFigure sick)
        {
            AudioSource a = sick.gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 2f;
            a.maxDistance = 26f;
            a.dopplerLevel = 0f;
            _sick.Add(sick);
            _sickAudio.Add(a);
            _coughTimers.Add(2f + R01() * 6f);
        }

        private void BuildBrazier(Transform parent, Vector3 pos, bool lit, string name)
        {
            Transform b = Group(name, parent, pos);
            Material iron = M(new Color(0.18f, 0.16f, 0.15f), 0.35f, 0.5f);
            Material copper = M(new Color(0.42f, 0.26f, 0.17f), 0.45f, 0.6f);
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * 360f;
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Cyl("Leg", b, dir * 0.24f + new Vector3(0f, 0.38f, 0f), Quaternion.LookRotation(dir).eulerAngles + new Vector3(-12f, 0f, 0f),
                    new Vector3(0.05f, 0.4f, 0.05f), iron);
            }
            Cyl("Bowl", b, new Vector3(0f, 0.82f, 0f), Vector3.zero, new Vector3(0.75f, 0.1f, 0.75f), copper);
            Cyl("Rim", b, new Vector3(0f, 0.92f, 0f), Vector3.zero, new Vector3(0.82f, 0.02f, 0.82f), copper);
            Transform fire = Group("Fire", b, new Vector3(0f, 0.95f, 0f));
            BuildFire(fire, 0.55f, 1.4f);
            fire.gameObject.SetActive(lit);
            if (lit) AddSmoke(b, new Vector3(0f, 1.15f, 0f), new Color(0.52f, 0.52f, 0.49f), 0.55f, 6);
        }

        /// <summary>Kor + birkaç alev parçası + titrek turuncu ışık + çıtırtı sesi.</summary>
        private void BuildFire(Transform fire, float size, float lightIntensity)
        {
            Material coal = Glow(new Color(0.22f, 0.08f, 0.04f), new Color(0.9f, 0.25f, 0.05f));
            Material flame = Glow(new Color(0.9f, 0.45f, 0.12f), new Color(1.6f, 0.6f, 0.12f));
            Transform[] flames = new Transform[3];
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f;
                Sph("Coal", fire, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * size * 0.25f, Vector3.one * size * 0.3f, coal);
            }
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * Mathf.PI * 2f;
                flames[i] = Sph("Flame", fire, new Vector3(Mathf.Cos(a) * size * 0.12f, size * 0.28f, Mathf.Sin(a) * size * 0.12f),
                    new Vector3(size * 0.28f, size * 0.55f, size * 0.28f), flame).transform;
            }
            GameObject lightGo = new GameObject("FireLight");
            lightGo.transform.SetParent(fire, false);
            lightGo.transform.localPosition = new Vector3(0f, size * 0.8f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.58f, 0.28f);
            l.range = 6f;
            l.intensity = lightIntensity;
            l.shadows = LightShadows.None;

            AudioSource a2 = fire.gameObject.AddComponent<AudioSource>();
            a2.clip = PickpocketPlagueAudio.GetClip("fire_loop");
            a2.loop = true;
            a2.playOnAwake = true;
            a2.spatialBlend = 1f;
            a2.rolloffMode = AudioRolloffMode.Linear;
            a2.minDistance = 1f;
            a2.maxDistance = 9f;
            a2.volume = 0.32f;
            a2.dopplerLevel = 0f;

            Flicker f = new Flicker { L = l, BaseIntensity = lightIntensity, Flames = flames, Seed = R01() * 10f, Audio = a2 };
            f.BaseScales = new Vector3[flames.Length];
            for (int i = 0; i < flames.Length; i++) f.BaseScales[i] = flames[i].localScale;
            _flicker.Add(f);
        }

        private void AddSmoke(Transform parent, Vector3 localPos, Color color, float scale, int puffs)
        {
            Transform rootT = Group("Smoke", parent, localPos);
            Material mat = M(color, 0.02f);
            SmokeColumn s = new SmokeColumn
            {
                Root = rootT,
                Puffs = new Transform[puffs],
                Life = 4.2f + R01(),
                Rise = 0.75f,
                MaxScale = scale,
                Drift = new Vector3(0.22f, 0f, 0.12f)
            };
            for (int i = 0; i < puffs; i++)
            {
                s.Puffs[i] = Sph("Puff", rootT, Vector3.zero, Vector3.one * 0.01f, mat).transform;
            }
            s.Seed = R01() * 10f;
            _smoke.Add(s);
        }

        private void BuildCart(Transform parent, Vector3 pos)
        {
            Transform c = Group("ErzakArabasi", parent, pos, 75f);
            Material wood = M(new Color(0.34f, 0.24f, 0.15f), 0.08f);
            Material sack = M(new Color(0.66f, 0.58f, 0.44f), 0.04f);
            Box("Bed", c, new Vector3(0f, 0.75f, 0f), new Vector3(1.4f, 0.12f, 2.4f), wood);
            Box("SideL", c, new Vector3(-0.68f, 0.95f, 0f), new Vector3(0.06f, 0.3f, 2.4f), wood);
            Box("SideR", c, new Vector3(0.68f, 0.95f, 0f), new Vector3(0.06f, 0.3f, 2.4f), wood);
            for (int s = -1; s <= 1; s += 2)
            {
                Cyl("Wheel", c, new Vector3(s * 0.8f, 0.5f, -0.3f), new Vector3(0f, 0f, 90f), new Vector3(1.0f, 0.05f, 1.0f), wood);
            }
            Box("Shaft", c, new Vector3(0f, 0.6f, 1.8f), new Vector3(10f, 0f, 0f), new Vector3(0.1f, 0.08f, 1.6f), wood);
            for (int i = 0; i < 4; i++)
            {
                Cyl("Sack", c, new Vector3((i % 2 - 0.5f) * 0.6f, 1.08f, (i / 2 - 0.5f) * 0.9f), new Vector3(90f, 0f, 0f), new Vector3(0.5f, 0.38f, 0.42f), sack);
            }
        }

        private void BuildJars(Transform t, Vector3 start, int count, float spacing)
        {
            Color[] glazes =
            {
                new Color(0.22f, 0.34f, 0.48f), new Color(0.62f, 0.40f, 0.26f), new Color(0.80f, 0.78f, 0.70f),
                new Color(0.28f, 0.40f, 0.34f), new Color(0.50f, 0.30f, 0.22f)
            };
            Material lid = M(new Color(0.30f, 0.22f, 0.14f), 0.1f);
            for (int i = 0; i < count; i++)
            {
                float h = 0.18f + (i % 3) * 0.06f;
                float r = 0.13f + (i % 2) * 0.04f;
                Vector3 p = start + new Vector3(i * spacing, 0f, (i % 2) * 0.12f);
                Cyl("Kavanoz", t, p + new Vector3(0f, h * 0.5f, 0f), Vector3.zero, new Vector3(r, h * 0.5f, r), M(glazes[i % glazes.Length], 0.5f));
                Cyl("Kapak", t, p + new Vector3(0f, h + 0.015f, 0f), Vector3.zero, new Vector3(r * 0.9f, 0.015f, r * 0.9f), lid);
            }
        }

        private void BuildDoctorsTable(Transform parent, Vector3 pos)
        {
            Transform t = Group("HekimMasasi", parent, pos);
            Material wood = M(new Color(0.30f, 0.20f, 0.12f), 0.15f);
            Material felt = M(new Color(0.20f, 0.28f, 0.24f), 0.05f);
            Box("Top", t, new Vector3(0f, 0.76f, 0f), new Vector3(5.6f, 0.06f, 0.9f), wood);
            Box("Cloth", t, new Vector3(0f, 0.8f, 0f), new Vector3(5.2f, 0.02f, 0.95f), felt);
            Box("ClothDrop", t, new Vector3(0f, 0.6f, -0.47f), new Vector3(5.2f, 0.4f, 0.02f), felt);
            for (int s = -1; s <= 1; s += 2)
            {
                Box("Leg", t, new Vector3(s * 2.6f, 0.37f, 0.3f), new Vector3(0.1f, 0.74f, 0.1f), wood);
                Box("Leg", t, new Vector3(s * 2.6f, 0.37f, -0.3f), new Vector3(0.1f, 0.74f, 0.1f), wood);
            }
            BuildJars(t, new Vector3(-2.4f, 0.81f, 0.1f), 6, 0.3f);
            BuildJars(t, new Vector3(1.0f, 0.81f, 0.15f), 5, 0.3f);
            // Havan ve eli
            Material brass = M(new Color(0.62f, 0.48f, 0.24f), 0.5f, 0.6f);
            Cyl("Havan", t, new Vector3(-0.3f, 0.9f, -0.1f), Vector3.zero, new Vector3(0.24f, 0.1f, 0.24f), brass);
            Cyl("HavanEli", t, new Vector3(-0.25f, 1.02f, -0.1f), new Vector3(0f, 0f, 25f), new Vector3(0.05f, 0.15f, 0.05f), brass);
            // Terazi
            Cyl("TeraziDirek", t, new Vector3(0.45f, 1.0f, 0.1f), Vector3.zero, new Vector3(0.03f, 0.2f, 0.03f), brass);
            Box("TeraziKol", t, new Vector3(0.45f, 1.2f, 0.1f), new Vector3(0.5f, 0.02f, 0.02f), brass);
            for (int s = -1; s <= 1; s += 2)
            {
                Cyl("TeraziKefe", t, new Vector3(0.45f + s * 0.24f, 1.06f, 0.1f), Vector3.zero, new Vector3(0.14f, 0.01f, 0.14f), brass);
            }
            // Açık kitap
            Material page = M(new Color(0.90f, 0.86f, 0.74f), 0.05f);
            Box("PageL", t, new Vector3(0.0f, 0.83f, -0.15f), new Vector3(0f, 0f, 6f), new Vector3(0.26f, 0.02f, 0.34f), page);
            Box("PageR", t, new Vector3(0.26f, 0.83f, -0.15f), new Vector3(0f, 0f, -6f), new Vector3(0.26f, 0.02f, 0.34f), page);
        }

        private void BuildReliefStations(Transform plague)
        {
            Vector3[] localStations =
            {
                new Vector3(-9.5f, 0f, -2.5f), // aş kazanı + erzak
                new Vector3(9.5f, 0f, -2.5f),  // şifa çadırı + ilaç
                new Vector3(0f, 0f, 9.5f)      // karantina hekim masası
            };

            ReliefStationNames = new string[]
            {
                "Aş kazanı ve erzak çuvalları",
                "Şifa çadırı — merhem ve otlar",
                "Karantina hekiminin masası"
            };
            ReliefStationPositions = new Vector3[3];
            ReliefStationMarkers = new Transform[3];
            _stationOn = new GameObject[3];
            _stationLamp = new Light[3];
            _stationDone = new bool[3];
            _queueSpawn = new[] { new Vector3(-15.5f, 0f, 0f), new Vector3(15.5f, 0f, 0f), new Vector3(-15.5f, 0f, 0.5f) };

            Material wood = M(new Color(0.32f, 0.22f, 0.13f), 0.1f);
            Material sackM = M(new Color(0.68f, 0.60f, 0.46f), 0.04f);
            Material copper = M(new Color(0.40f, 0.25f, 0.16f), 0.5f, 0.6f);
            Material stone = M(new Color(0.34f, 0.32f, 0.30f), 0.05f);
            Material tent = M(new Color(0.76f, 0.72f, 0.62f), 0.05f);
            Material herb = M(new Color(0.36f, 0.40f, 0.24f), 0.05f);
            Material page = M(new Color(0.90f, 0.86f, 0.74f), 0.05f);
            Material linen = M(new Color(0.84f, 0.82f, 0.76f), 0.05f);

            for (int i = 0; i < 3; i++)
            {
                Vector3 lp = localStations[i];
                ReliefStationPositions[i] = PlagueCenter + lp;
                Vector3 toCenter = -new Vector3(lp.x, 0f, lp.z).normalized;
                float yaw = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg;
                Transform st = Group("ReliefStation_" + i, plague, lp, yaw); // +z yerel = meydanın ortasına bakan yüz
                Transform on = Group("WhenDispatched", st, Vector3.zero);

                switch (i)
                {
                    case 0:
                    {
                        // Taş ocak + büyük bakır aş kazanı, kepçe; yanında erzak çuvalları ve ekmek sepetleri
                        Cyl("Ocak", st, new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(1.5f, 0.22f, 1.5f), stone);
                        Cyl("Kazan", st, new Vector3(0f, 0.72f, 0f), Vector3.zero, new Vector3(1.15f, 0.32f, 1.15f), copper);
                        Sph("KazanDip", st, new Vector3(0f, 0.45f, 0f), new Vector3(1.15f, 0.5f, 1.15f), copper);
                        Cyl("Corba", st, new Vector3(0f, 1.0f, 0f), Vector3.zero, new Vector3(1.0f, 0.02f, 1.0f), M(new Color(0.46f, 0.36f, 0.20f), 0.6f));
                        Cyl("Kepce", st, new Vector3(0.3f, 1.25f, 0.1f), new Vector3(0f, 0f, 28f), new Vector3(0.04f, 0.45f, 0.04f), wood);
                        for (int k = 0; k < 5; k++)
                        {
                            Vector3 p = new Vector3(-1.7f + (k % 3) * 0.55f, 0.35f + (k / 3) * 0.5f, -0.9f + (k / 3) * 0.1f);
                            Cyl("Cuval", st, p, Vector3.zero, new Vector3(0.5f, 0.35f, 0.5f), sackM);
                            Sph("CuvalAgzi", st, p + new Vector3(0f, 0.38f, 0f), new Vector3(0.24f, 0.14f, 0.24f), sackM);
                        }
                        Cyl("Sepet", st, new Vector3(1.5f, 0.2f, -0.4f), Vector3.zero, new Vector3(0.7f, 0.2f, 0.7f), M(new Color(0.55f, 0.42f, 0.26f), 0.05f));
                        Sph("Ekmekler", st, new Vector3(1.5f, 0.42f, -0.4f), new Vector3(0.6f, 0.2f, 0.6f), M(new Color(0.70f, 0.50f, 0.28f), 0.12f));
                        // Dağıtım başlayınca: kazanın altında ateş, buhar
                        Transform fire = Group("CauldronFire", on, new Vector3(0f, 0.2f, 0f));
                        BuildFire(fire, 0.9f, 2.0f);
                        AddSmoke(on, new Vector3(0f, 1.2f, 0f), new Color(0.80f, 0.79f, 0.76f), 0.6f, 5);
                        _plagueObstacles.Add(new Circle { C = new Vector2(lp.x, lp.z), R = 1.7f });
                        break;
                    }
                    case 1:
                    {
                        // Şifa çadırı: eğimli bez, masa üstünde kavanozlar, havan; çatıdan sarkan ot demetleri; yanında mangal
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Cyl("TentPostF", st, new Vector3(s * 1.9f, 1.1f, 0.9f), Vector3.zero, new Vector3(0.08f, 1.1f, 0.08f), wood);
                            Cyl("TentPostB", st, new Vector3(s * 1.9f, 1.4f, -0.9f), Vector3.zero, new Vector3(0.08f, 1.4f, 0.08f), wood);
                        }
                        Box("TentCloth", st, new Vector3(0f, 2.45f, 0f), new Vector3(-9f, 0f, 0f), new Vector3(4.3f, 0.05f, 2.4f), tent);
                        StitchPanel(st, new Vector3(0f, 2.45f, 0f), new Vector3(-9f, 0f, 0f), 4.3f, 2.4f, 0.05f, 0.1f, new Color(0.40f, 0.30f, 0.20f));
                        Box("TentBack", st, new Vector3(0f, 1.3f, -1.0f), new Vector3(4.2f, 2.5f, 0.04f), tent);
                        Box("Beam", st, new Vector3(0f, 2.15f, 0.6f), new Vector3(3.8f, 0.06f, 0.06f), wood);
                        for (int k = 0; k < 6; k++)
                        {
                            Box("OtDemeti", st, new Vector3(-1.5f + k * 0.6f, 1.92f, 0.6f), new Vector3(0f, 0f, (k % 2 == 0 ? 6f : -6f)),
                                new Vector3(0.14f, 0.42f, 0.14f), herb);
                        }
                        Box("Table", st, new Vector3(0f, 0.75f, -0.2f), new Vector3(3.2f, 0.06f, 0.8f), wood);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Box("TableLeg", st, new Vector3(s * 1.5f, 0.37f, -0.2f), new Vector3(0.08f, 0.74f, 0.7f), wood);
                        }
                        BuildJars(st, new Vector3(-1.3f, 0.78f, -0.4f), 8, 0.33f);
                        Transform brazier = Group("HerbBrazier", on, new Vector3(1.6f, 0f, 1.2f));
                        BuildBrazier(brazier, Vector3.zero, true, "Mangal");
                        _plagueObstacles.Add(new Circle { C = new Vector2(lp.x, lp.z), R = 1.9f });
                        break;
                    }
                    default:
                    {
                        // Karantina hekim masası: alçak masa, açık kayıt defteri, hokka, sirke tası, kavanozlar; ip bariyer, keten yığını
                        Box("Table", st, new Vector3(0f, 0.75f, 0f), new Vector3(2.6f, 0.06f, 0.9f), wood);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Box("TableLeg", st, new Vector3(s * 1.2f, 0.37f, 0f), new Vector3(0.08f, 0.74f, 0.8f), wood);
                        }
                        Box("DefterL", st, new Vector3(-0.15f, 0.8f, 0.05f), new Vector3(0f, 0f, 5f), new Vector3(0.3f, 0.02f, 0.4f), page);
                        Box("DefterR", st, new Vector3(0.15f, 0.8f, 0.05f), new Vector3(0f, 0f, -5f), new Vector3(0.3f, 0.02f, 0.4f), page);
                        Cyl("Hokka", st, new Vector3(0.5f, 0.82f, 0.1f), Vector3.zero, new Vector3(0.08f, 0.05f, 0.08f), M(new Color(0.12f, 0.10f, 0.09f), 0.4f));
                        Cyl("SirkeTasi", st, new Vector3(-0.75f, 0.8f, 0.15f), Vector3.zero, new Vector3(0.36f, 0.04f, 0.36f), copper);
                        Cyl("Sirke", st, new Vector3(-0.75f, 0.825f, 0.15f), Vector3.zero, new Vector3(0.3f, 0.005f, 0.3f), M(new Color(0.42f, 0.24f, 0.16f), 0.9f));
                        BuildJars(st, new Vector3(0.75f, 0.78f, -0.2f), 3, 0.2f);
                        for (int k = 0; k < 4; k++)
                        {
                            Box("Keten", st, new Vector3(-1.9f, 0.1f + k * 0.12f, -0.3f), new Vector3(0f, k * 7f, 0f), new Vector3(0.7f, 0.11f, 0.5f), linen);
                        }
                        Material rope = M(new Color(0.58f, 0.50f, 0.36f), 0.05f);
                        for (int k = 0; k < 3; k++)
                        {
                            Cyl("BariyerDirek", st, new Vector3(2.2f + k * 1.3f, 0.5f, -1.4f), Vector3.zero, new Vector3(0.08f, 0.5f, 0.08f), wood);
                            if (k < 2)
                            {
                                Cyl("Ip", st, new Vector3(2.85f + k * 1.3f, 0.85f, -1.4f), new Vector3(0f, 0f, 90f), new Vector3(0.025f, 0.65f, 0.025f), rope);
                            }
                        }
                        // Dağıtım başlayınca: masada fener yanar, bekçi ve kâtip gelir
                        PickpocketPlagueFigure guard = PickpocketPlagueFigure.Create("QuarantineGuard", PPFigureStyle.Guard, st.TransformPoint(new Vector3(2.6f, 0f, -0.6f)), on, 3);
                        guard.FacePoint(st.TransformPoint(new Vector3(2.6f, 0f, 4f)), true);
                        PickpocketPlagueFigure scribe = PickpocketPlagueFigure.Create("QuarantineScribe", PPFigureStyle.Merchant, st.TransformPoint(new Vector3(0f, 0f, -0.9f)), on, 6);
                        scribe.FacePoint(st.TransformPoint(new Vector3(0f, 0f, 4f)), true);
                        AttachFelt(guard, 3, true);
                        AttachFelt(scribe, 6, true);
                        _plagueObstacles.Add(new Circle { C = new Vector2(lp.x, lp.z), R = 1.5f });
                        break;
                    }
                }

                // Fener direği: istasyonun okunur işareti (parlayan küre yerine asılı bir fener; bekleyen yerde ışığı nabız gibi atar)
                Vector3 postPos = new Vector3(-2.3f, 0f, 1.0f);
                Cyl("LanternPost", st, postPos + new Vector3(0f, 1.3f, 0f), Vector3.zero, new Vector3(0.1f, 1.3f, 0.1f), wood);
                Box("LanternArm", st, postPos + new Vector3(0.25f, 2.5f, 0f), new Vector3(0.55f, 0.06f, 0.06f), wood);
                Transform lantern = Group("Lantern", st, postPos + new Vector3(0.48f, 2.2f, 0f));
                Material frame = M(new Color(0.16f, 0.14f, 0.12f), 0.3f, 0.4f);
                Box("Frame", lantern, Vector3.zero, new Vector3(0.24f, 0.34f, 0.24f), frame);
                Box("Glass", lantern, Vector3.zero, new Vector3(0.26f, 0.26f, 0.18f), Glow(new Color(0.9f, 0.7f, 0.4f), new Color(1.2f, 0.7f, 0.3f)));
                Box("Glass2", lantern, Vector3.zero, new Vector3(0.18f, 0.26f, 0.26f), Glow(new Color(0.9f, 0.7f, 0.4f), new Color(1.2f, 0.7f, 0.3f)));
                Box("Cap", lantern, new Vector3(0f, 0.2f, 0f), new Vector3(0.3f, 0.05f, 0.3f), frame);
                GameObject lampGo = new GameObject("LanternLight");
                lampGo.transform.SetParent(lantern, false);
                Light lamp = lampGo.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.color = new Color(1f, 0.72f, 0.4f);
                lamp.range = 5.5f;
                lamp.intensity = 1.2f;
                lamp.shadows = LightShadows.None;
                _stationLamp[i] = lamp;
                ReliefStationMarkers[i] = lantern;

                on.gameObject.SetActive(false);
                _stationOn[i] = on.gameObject;

                // Dağıtım başlayınca gelip sıraya giren iki kişi
                _stationQueue[i] = new List<PickpocketPlagueFigure>();
                for (int q = 0; q < 2; q++)
                {
                    PickpocketPlagueFigure f = PickpocketPlagueFigure.Create("Queue_" + i + "_" + q,
                        q == 0 ? PPFigureStyle.Woman : PPFigureStyle.Townsman, PlagueCenter + _queueSpawn[i], plague, i * 2 + q + 3);
                    AttachFelt(f, i * 2 + q + 3, true);   // sıradaki kadın → Cariye, adam → Buyuk
                    f.gameObject.SetActive(false);
                    _stationQueue[i].Add(f);
                }
            }
        }

        private void BuildAmbience(Transform root)
        {
            _marketAmbience = MakeAmbience(root, "MarketAmbience", "market_loop", 0.35f);
            _plagueAmbience = MakeAmbience(root, "PlagueAmbience", "plague_loop", 0.5f);
        }

        private static AudioSource MakeAmbience(Transform root, string name, string key, float volume)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            AudioSource a = go.AddComponent<AudioSource>();
            a.clip = PickpocketPlagueAudio.GetClip(key);
            a.loop = true;
            a.playOnAwake = false;
            a.spatialBlend = 0f;
            a.volume = volume;
            return a;
        }

        // ------------------------------------------------------------------
        // Durum değişiklikleri
        // ------------------------------------------------------------------

        /// <summary>Çarşı (false) ya da veba mahallesi (true) ortam sesi ve öksürükleri.</summary>
        public void SetPlagueActive(bool plague)
        {
            _plagueActive = plague;
            if (_marketAmbience != null)
            {
                if (!plague && !_marketAmbience.isPlaying) _marketAmbience.Play();
                if (plague) _marketAmbience.Stop();
            }
            if (_plagueAmbience != null)
            {
                if (plague && !_plagueAmbience.isPlaying) _plagueAmbience.Play();
                if (!plague) _plagueAmbience.Stop();
            }
        }

        /// <summary>Hükümden sonra kalabalık uğultusu kısılır.</summary>
        public void SetMarketAmbienceVolume(float v)
        {
            if (_marketAmbience != null) _marketAmbience.volume = v;
        }

        public PickpocketPlagueFigure DoctorFor(string doctorName)
        {
            if (string.IsNullOrEmpty(doctorName)) return _doctors[0];
            if (doctorName.Contains("Ecza")) return _doctors[1];
            if (doctorName.Contains("Karantina")) return _doctors[2];
            return _doctors[0];
        }

        /// <summary>Hüküm anında konuşacak iki ahali: biri sağda (destekleyen), biri solda (karşı çıkan).</summary>
        public PickpocketPlagueFigure CrowdVoice(bool supporter, bool woman = false)
        {
            if (Crowd.Count == 0) return null;
            // Yarım dairede destekleyen sağ uçtan, karşı çıkan sol uçtan; konuşan kadınsa o yandaki ilk feraceli seçilir.
            int start = supporter ? Crowd.Count - 2 : 1;
            int step = supporter ? -1 : 1;
            for (int k = 0, i = start; k < Crowd.Count / 2; k++, i += step)
            {
                if (i < 0 || i >= Crowd.Count) break;
                bool isWoman = Crowd[i].Figure.Style == PPFigureStyle.Woman;
                if (isWoman == woman) return Crowd[i].Figure;
            }
            return Crowd[Mathf.Clamp(start, 0, Crowd.Count - 1)].Figure;
        }

        public void ResetMarketChase()
        {
            _thiefRunning = true;
            _crowdWandering = true;
            _thiefWpIndex = 0;
            _thiefPause = 0f;
            ThiefStumbled = false;
            ThiefSpeedScale = 1f;

            if (ThiefTransform != null)
            {
                Teleport(ThiefFigure, new Vector3(0f, 0f, -2.5f), new Vector3(0f, 0f, 10f));
                ThiefFigure.SetKneelImmediate(false);
                ThiefFigure.SetLookAt(false, Vector3.zero);
            }
            if (ThiefMarker != null) ThiefMarker.gameObject.SetActive(true);

            for (int i = 0; i < Crowd.Count; i++)
            {
                CrowdPerson c = Crowd[i];
                Teleport(c.Figure, c.HomePos, c.HomePos + Vector3.forward);
                c.TargetPos = c.HomePos;
                c.WaitTimer = R01() * 2f;
            }
            for (int s = 0; s < _guards.Count; s++)
            {
                Teleport(_guards[s], new Vector3(s == 0 ? -16.2f : 16.2f, 0f, 0.6f), Vector3.zero);
            }
            SetMarketAmbienceVolume(0.35f);
        }

        private static void Teleport(PickpocketPlagueFigure f, Vector3 pos, Vector3 faceTo)
        {
            if (f == null) return;
            f.StopWalking();
            f.transform.position = pos;
            f.FacePoint(faceTo, true);
            f.SetExternalMotion(true);
        }

        /// <summary>Uzun kovalamacada yankesici bir sepete takılıp düşer: kimse takılı kalmaz.</summary>
        public void ThiefStumble()
        {
            if (ThiefStumbled) return;
            ThiefStumbled = true;
            if (ThiefFigure != null) ThiefFigure.SetKneel(true);
        }

        public void GatherCrowdForVerdict()
        {
            _thiefRunning = false;
            _crowdWandering = false;

            if (ThiefTransform != null)
            {
                Teleport(ThiefFigure, new Vector3(0f, 0f, 0.8f), VerdictAnchor);
                ThiefFigure.SetKneelImmediate(true);
                ThiefFigure.SetLookAt(false, Vector3.zero);
            }
            if (ThiefMarker != null) ThiefMarker.gameObject.SetActive(false);

            // Kalabalığı hüküm için yarım daire şeklinde topla
            for (int i = 0; i < Crowd.Count; i++)
            {
                float angle = Mathf.Lerp(-1.25f, 1.25f, i / Mathf.Max(1f, Crowd.Count - 1f));
                float radius = (i % 2 == 0) ? 4.8f : 6.4f;
                Vector3 pos = new Vector3(Mathf.Sin(angle) * radius, 0f, 0.8f + Mathf.Cos(angle) * radius);
                Teleport(Crowd[i].Figure, pos, VerdictAnchor);
            }
            // Subaşı adamları yankesicinin iki yanında
            for (int s = 0; s < _guards.Count; s++)
            {
                Teleport(_guards[s], new Vector3(s == 0 ? -1.1f : 1.1f, 0f, 1.4f), VerdictAnchor);
            }
            for (int m = 0; m < _merchants.Count; m++)
            {
                _merchants[m].SetLookAt(true, VerdictAnchor);
            }
        }

        /// <summary>Kimlik açıklanınca meydan eğilir (temenna).</summary>
        public void CrowdBow()
        {
            for (int i = 0; i < Crowd.Count; i++)
            {
                Crowd[i].Figure.Bow(1.8f + (i % 3) * 0.2f, 0.7f + (i % 2) * 0.3f);
            }
            for (int m = 0; m < _merchants.Count; m++) _merchants[m].Bow(1.8f, 0.8f);
        }

        public void MarkReliefStationDone(int idx)
        {
            if (_stationOn == null || idx < 0 || idx >= _stationOn.Length) return;
            _stationDone[idx] = true;
            _stationOn[idx].SetActive(true);

            Vector3 st = ReliefStationPositions[idx];
            Vector3 toCenter = (PlagueCenter - st);
            toCenter.y = 0f;
            toCenter = toCenter.normalized;
            for (int q = 0; q < _stationQueue[idx].Count; q++)
            {
                PickpocketPlagueFigure f = _stationQueue[idx][q];
                f.gameObject.SetActive(true);
                f.SetExternalMotion(false);
                f.transform.position = PlagueCenter + _queueSpawn[idx] + new Vector3(0f, 0f, q * 0.9f);
                Vector3 spot = st + toCenter * (2.4f + q * 0.9f);
                f.WalkPath(new[] { (f.transform.position + spot) * 0.5f + new Vector3(0f, 0f, -1.5f), spot }, 1.1f + q * 0.1f);
                f.SetLookAt(true, st);
            }
        }

        public void ResetReliefMarkers()
        {
            if (_stationOn == null) return;
            for (int i = 0; i < _stationOn.Length; i++)
            {
                _stationDone[i] = false;
                _stationOn[i].SetActive(false);
                for (int q = 0; q < _stationQueue[i].Count; q++) _stationQueue[i][q].gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------
        // Kare güncellemesi
        // ------------------------------------------------------------------
        public void UpdateMarketActors(float dt, Vector3 playerPos)
        {
            UpdateThief(dt, playerPos);
            UpdateCrowd(dt);
            UpdatePlague(dt);

            for (int i = 0; i < _smoke.Count; i++) _smoke[i].Tick(dt);
            for (int i = 0; i < _flicker.Count; i++) _flicker[i].Tick(dt);
            UpdateFelt();

            if (_stationLamp != null)
            {
                for (int i = 0; i < _stationLamp.Length; i++)
                {
                    if (_stationLamp[i] == null) continue;
                    _stationLamp[i].intensity = _stationDone[i] ? 0.5f : 0.9f + 0.8f * (0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f + i));
                }
            }
        }

        private void UpdateThief(float dt, Vector3 playerPos)
        {
            if (!_thiefRunning || ThiefTransform == null || _thiefWaypoints == null || ThiefStumbled) return;

            Vector3 tp = ThiefTransform.position;
            float distToPlayer = new Vector2(tp.x - playerPos.x, tp.z - playerPos.z).magnitude;

            if (_thiefPause > 0f)
            {
                // Uzakta kaldıysan durur, omzunun üstünden bakar (okunur olsun diye)
                _thiefPause -= dt;
                ThiefFigure.SetLookAt(true, playerPos);
                if (distToPlayer < 7f) _thiefPause = 0f;
                return;
            }
            ThiefFigure.SetLookAt(false, playerPos);

            Vector3 target = _thiefWaypoints[_thiefWpIndex];
            Vector3 toTarget = target - tp;
            toTarget.y = 0f;
            if (toTarget.magnitude < 1.0f)
            {
                _thiefWpIndex = (_thiefWpIndex + 1) % _thiefWaypoints.Length;
                if (distToPlayer > 10f) _thiefPause = 0.9f;
                return;
            }

            // Yakındaysan koşar, uzaktaysan kalabalığa karışıp yürür. Oyuncu koşarak (7.6) her zaman yetişir.
            float speed = distToPlayer < 6f ? 5.6f : (distToPlayer < 11f ? 4.4f : 2.6f);
            speed *= Mathf.Clamp(ThiefSpeedScale, 0.5f, 1f);
            Vector3 next = tp + toTarget.normalized * (speed * dt);
            next = ResolveObstacles(next, false, 0.3f);
            ThiefTransform.position = next;

            // Önündeki ahaliyi kenara iter
            for (int i = 0; i < Crowd.Count; i++)
            {
                Transform c = Crowd[i].Transform;
                Vector3 d = c.position - next;
                d.y = 0f;
                float m = d.magnitude;
                if (m < 0.9f && m > 0.001f)
                {
                    c.position += d / m * (0.9f - m);
                }
            }
        }

        private void UpdateCrowd(float dt)
        {
            if (!_crowdWandering) return;
            for (int i = 0; i < Crowd.Count; i++)
            {
                CrowdPerson c = Crowd[i];
                if (c.WaitTimer > 0f)
                {
                    c.WaitTimer -= dt;
                    continue;
                }

                Vector3 toT = c.TargetPos - c.Transform.position;
                toT.y = 0f;
                if (toT.magnitude < 0.5f)
                {
                    c.WaitTimer = 1.0f + R01() * 3.0f;
                    Vector3 next = c.HomePos;
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        float nx = Mathf.Clamp(c.HomePos.x + (R01() * 2f - 1f) * 4.5f, -11f, 11f);
                        float nz = Mathf.Clamp(c.HomePos.z + (R01() * 2f - 1f) * 4.5f, -11f, 11f);
                        next = new Vector3(nx, 0f, nz);
                        if (!InsideAny(_marketObstacles, next, 0.5f)) break;
                    }
                    c.TargetPos = next;
                }
                else
                {
                    Vector3 p = c.Transform.position + toT.normalized * (c.WalkSpeed * dt);
                    c.Transform.position = ResolveObstacles(p, false, 0.3f);
                }
            }
        }

        private void UpdatePlague(float dt)
        {
            if (!_plagueActive) return;

            for (int i = 0; i < _sick.Count; i++)
            {
                _coughTimers[i] -= dt;
                if (_coughTimers[i] <= 0f)
                {
                    _coughTimers[i] = 4.5f + R01() * 8f;
                    _sick[i].Cough(0.9f + R01() * 0.5f);
                    AudioClip clip = PickpocketPlagueAudio.GetClip("cough_" + (1 + _rng.Next(3)));
                    if (clip != null && _sickAudio[i] != null)
                    {
                        _sickAudio[i].pitch = 0.9f + R01() * 0.2f;
                        _sickAudio[i].PlayOneShot(clip, 0.55f);
                    }
                }
            }

            for (int i = 0; i < _walkers.Count; i++)
            {
                PickpocketPlagueFigure w = _walkers[i];
                if (!w.IsWalking)
                {
                    Vector3 spot = PlagueCenter + _walkerSpots[_rng.Next(_walkerSpots.Length)];
                    w.WalkTo(spot, 0.75f + R01() * 0.25f);
                    if (R01() < 0.5f) w.Cough(1.1f);
                }
            }
        }

        // ------------------------------------------------------------------
        // Yardımcı canlandırmalar (MonoBehaviour değil; ortam karesinde güncellenir)
        // ------------------------------------------------------------------
        private class SmokeColumn
        {
            public Transform Root;
            public Transform[] Puffs;
            public float Life;
            public float Rise;
            public float MaxScale;
            public Vector3 Drift;
            public float Seed;
            private float _time;

            public void Tick(float dt)
            {
                if (Root == null || !Root.gameObject.activeInHierarchy) return;
                _time += dt;
                int n = Puffs.Length;
                for (int i = 0; i < n; i++)
                {
                    float age = (_time + Life * i / n) % Life;
                    float t = age / Life;
                    float wob = Mathf.Sin((_time + i * 1.7f + Seed) * 1.3f) * 0.12f * t;
                    Puffs[i].localPosition = new Vector3(Drift.x * age + wob, Rise * age, Drift.z * age);
                    float s = MaxScale * Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.7f) * (0.45f + 0.9f * t);
                    Puffs[i].localScale = new Vector3(s, s * 0.85f, s);
                }
            }
        }

        private class Flicker
        {
            public Light L;
            public float BaseIntensity;
            public Transform[] Flames;
            public Vector3[] BaseScales;
            public float Seed;
            public AudioSource Audio;

            public void Tick(float dt)
            {
                if (L == null || !L.gameObject.activeInHierarchy) return;
                float t = Time.time * 7f + Seed;
                float k = 0.78f + 0.22f * Mathf.PerlinNoise(t, Seed);
                L.intensity = BaseIntensity * k;
                for (int i = 0; i < Flames.Length; i++)
                {
                    float f = 0.8f + 0.35f * Mathf.PerlinNoise(t * 1.3f + i * 3.1f, Seed + i);
                    Vector3 b = BaseScales[i];
                    Flames[i].localScale = new Vector3(b.x * (1.1f - 0.2f * f), b.y * f, b.z * (1.1f - 0.2f * f));
                }
            }
        }
    }
}
