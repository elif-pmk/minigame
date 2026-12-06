using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.NightmareEscape
{
    public enum PalaceObstacleKind
    {
        JumpOver,      // Space ile üstünden atla (devrilmiş sütun, zemin yarığı)
        DuckUnder,     // Ctrl / C ile altından eğilerek geç (düşmüş tavan kirişi)
        SideBlock,     // Yanından sıyrıl (devrilmiş sedir, kitaplık, sandıklar)
        SwingingHazard // Koridor boyunca sallanan kırık avize (zamanlayarak geç)
    }

    public class CorridorDoor
    {
        public Vector3 Position;
        public Vector3 AxisForward; // Kapıdan geçiş yönü (+Z veya +X)
        public Transform LeftPivot;
        public Transform RightPivot;
        public bool IsOpen;
        public float OpenBlend;

        // Kanatların kapalı dünya dönüşü ve açılma açısı (dünya yukarısı etrafında, işaretli)
        public Quaternion LeftClosed;
        public Quaternion RightClosed;
        public float LeftOpenAngle;
        public float RightOpenAngle;
        /// <summary>Çarpma sarsıntısı (0..1, söner).</summary>
        public float Kick;
        public float MonsterSide = -1f;
        public AudioSource Source;
    }

    public class CorridorObstacle
    {
        public PalaceObstacleKind Kind;
        public Vector3 Position;
        public Vector3 Forward;
        public Vector3 Right;
        public float HalfWidth;
        public float HalfDepth;
        public float RequiredJumpHeight;
        public float MaxDuckEyeHeight;
        public float Cooldown;
        public Transform AnimatedTransform;
        public float SwingPhaseOffset;
    }

    /// <summary>Oyuncunun yürüyebildiği eksene hizalı dikdörtgen (dünya XZ).</summary>
    public struct WalkRect
    {
        public float MinX, MaxX, MinZ, MaxZ;

        public WalkRect(float minX, float maxX, float minZ, float maxZ)
        {
            MinX = Mathf.Min(minX, maxX);
            MaxX = Mathf.Max(minX, maxX);
            MinZ = Mathf.Min(minZ, maxZ);
            MaxZ = Mathf.Max(minZ, maxZ);
        }

        public Vector2 Closest(Vector2 p)
        {
            return new Vector2(Mathf.Clamp(p.x, MinX, MaxX), Mathf.Clamp(p.y, MinZ, MaxZ));
        }
    }

    /// <summary>
    /// Kâbusun dünyası. Yalın'ın kâbuslarının görsel diliyle (bozulmuş gerçek mekânlar, mor-lacivert karanlık, sis,
    /// tek tük sıcak kandil, sivri kemerler, alacalı taş) kurulur:
    ///  - Üç kanatlı saray koridoru (oyun alanı sabit kaldığı için çalışma zamanında): sivri kemerli revaklar, çini
    ///    eteklik ve kızıl bant, yırtık sancaklar, ay ışığı sızan sivri pencereler, yaratık yaklaşınca sarsılan yan
    ///    kapılar, asılı kandiller (yaratık yaklaşınca söner gibi titrer), kapılar (yaratık geçerken çarpar).
    ///  - Taht salonu: Divan odası (DivanRoom mekânı) kâbus haliyle — malzemeler karartılır, giriş holü kaldırılır,
    ///    gerçek kapı kanatları kâbusun son kapısı olur; kubbe altından tek sıcak ışık ilk abinin kılıcına düşer.
    ///    Mekân yoksa aynı ölçüde basit bir salon kurulur.
    ///  - Sabah: Şehzadenin odası (PrinceRoom mekânı), penceresinin ardında uzak şehir. Mekân yoksa basit oda.
    ///  - Toz/kül parçacıkları (parçacık sistemi yok; low-poly kırıntılar ve yumuşak lekeler).
    /// </summary>
    public class NightmareEscapeEnvironment : MonoBehaviour
    {
        // 3 Kanatlı Kıvrımlı Saray (90 derece dönüşlü)
        // Kanat 1: (0,0,0) -> (0,0,36) [+Z]
        // Kanat 2: (0,0,36) -> (38,0,36) [+X]
        // Kanat 3: (38,0,36) -> (38,0,84) [+Z]
        // Taht Salonu: kapısı (38,0,84), salon +Z yönünde
        public static readonly Vector3 CorridorSpawn = new Vector3(0f, 0f, 3f);
        public static readonly Vector3 Corner1 = new Vector3(0f, 0f, 36f);
        public static readonly Vector3 Corner2 = new Vector3(38f, 0f, 36f);
        public static readonly Vector3 ThroneEntry = new Vector3(38f, 0f, 84f);
        public static readonly Vector3 MorningOrigin = new Vector3(0f, 0f, 220f);

        public const string ThroneLocationName = "DivanRoom";
        public const string MorningLocationName = "PrinceRoom";

        public List<CorridorDoor> Doors { get; private set; } = new List<CorridorDoor>();
        public List<CorridorObstacle> Obstacles { get; private set; } = new List<CorridorObstacle>();
        public List<WalkRect> CorridorAreas { get; private set; } = new List<WalkRect>();
        public Vector3[] MonsterRouteWaypoints { get; private set; }

        public NightmareEscapeSultan Monster { get; private set; }
        public Transform MonsterTransform => Monster != null ? Monster.transform : null;
        public Transform MonsterLeftArm => Monster != null ? Monster.ShoulderL : null;
        public Transform MonsterRightArm => Monster != null ? Monster.ShoulderR : null;
        public GameObject PedestalSwordObject { get; private set; }
        public Transform FirstPersonSwordPivot { get; private set; }

        // Taht salonu (yüklemeden sonra hesaplanır)
        public bool ThroneFromLocation { get; private set; }
        public WalkRect ThroneArea { get; private set; }
        public Vector3 SwordPedestalPos { get; private set; }
        public Vector3 ConfrontStand { get; private set; }
        public Vector3 LungeStart { get; private set; }
        public Vector3 LungeEnd { get; private set; }
        public Vector3 ThroneWaitSpot { get; private set; }
        public Vector3 ThroneForward => _thFwd;

        // Sabah odası
        public bool MorningFromLocation { get; private set; }
        public Vector3 MorningBedEye { get; private set; }
        public Vector3 MorningBedLook { get; private set; }
        public Vector3 MorningStand { get; private set; }
        public Vector3 MorningWindow { get; private set; }
        public Vector3 MorningInward { get; private set; }
        public float MorningRadius { get; private set; } = 4.5f;
        public Vector3 MorningCenter { get; private set; }

        private Transform _root;
        private Transform _nightRoot;
        private Transform _morningRoot;
        private Vector3 _thOrigin;
        private Vector3 _thFwd = Vector3.forward;
        private Vector3 _thRight = Vector3.right;
        private float _thScale = 1f;

        private class FlickerLamp
        {
            public Light Light;
            public float Base;
            public float Seed;
        }

        private class SideDoor
        {
            public Transform Leaf;
            public Quaternion BaseRotation;
            public Vector3 Position;
            public float Rattle;
            public float Cooldown;
            public AudioSource Source;
        }

        private class Fleck
        {
            public Transform T;
            public Vector3 Velocity;
            public float Age;
            public float Life;
            public bool Puff;
            public Material Mat;
            public float Size;
            public Color Color;
        }

        private readonly List<FlickerLamp> _lamps = new List<FlickerLamp>();
        private readonly List<SideDoor> _sideDoors = new List<SideDoor>();
        private readonly List<Fleck> _flecks = new List<Fleck>();
        private int _nextFleck;
        private int _nextPuff;
        private Light _swordLight;
        private float _swordLightBase = 2.2f;
        private float _swordFlare;
        private float _swordSwingTimer;
        private float _swordParryTimer;
        private Light _sparkLight;

        // Malzemeler
        private Material _stone, _plaster, _ceiling, _tileBand, _redBand, _carpet, _carpetEdge, _ablaqA, _ablaqB;
        private Material _woodDark, _woodLight, _iron, _brass, _cloth, _rubble, _hollow, _lampGlass, _moonGlass, _ember, _gold;

        public void BuildIfNeeded()
        {
            if (_root != null) return;
            Transform existing = transform.Find("NightmareEscape_Root");
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            _root = new GameObject("NightmareEscape_Root").transform;
            _root.SetParent(transform, false);
            _nightRoot = new GameObject("Nightmare").transform;
            _nightRoot.SetParent(_root, false);

            MonsterRouteWaypoints = new Vector3[]
            {
                new Vector3(0f, 0f, 36f),
                new Vector3(38f, 0f, 36f),
                new Vector3(38f, 0f, 84f)
            };

            FeltWorld.BeginScene();
            CreateMaterials();
            BuildCorridors();
            BuildThroneRoom();
            BuildCorridorAreas();
            BuildMonster();
            BuildMorningRoom();
            BuildDustPool();
            FinishFelt();
        }

        // ==================================================================
        // Keçe diorama
        // ==================================================================

        private static readonly Color MorningHaze = new Color(0.86f, 0.85f, 0.80f);

        /// <summary>
        /// Saray koridorları, taht salonu ve sabah odası keçeye çevrilir. Kâbusun kapkara boşlukları (kapı / yarık ardı) ve
        /// saydam toz lekeleri olduğu gibi kalır; yaratık, toz havuzu ve eldeki kılıç bu çevirmenin dışında.
        /// Sabah penceresinin ardına katmanlı keçe gök (yalnızca sabah odası açıkken görünür).
        /// </summary>
        private void FinishFelt()
        {
            FeltWorld.Options night = new FeltWorld.Options();
            night.extraDesaturate = 0.04f;
            night.filter = (r, m) =>
            {
                if (m.renderQueue >= 2900 || (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f)) return false;
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                return c.grayscale > 0.015f;   // kâbusun boşlukları kapkara kalsın
            };
            FeltWorld.FeltifyHierarchy(_nightRoot, night);

            FeltWorld.Options morning = new FeltWorld.Options();
            morning.filter = (r, m) => m.renderQueue < 2900 && !(m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f);
            FeltWorld.FeltifyHierarchy(_morningRoot, morning);

            Texture2D sky = NightmareEscapeFeltSky.Layers(
                new[]
                {
                    MorningHaze, new Color(0.56f, 0.62f, 0.52f), new Color(0.70f, 0.72f, 0.78f), new Color(0.96f, 0.84f, 0.66f),
                    new Color(0.86f, 0.84f, 0.80f), new Color(0.95f, 0.93f, 0.88f), new Color(0.62f, 0.76f, 0.90f),
                    new Color(0.90f, 0.91f, 0.92f), new Color(0.54f, 0.70f, 0.88f), new Color(0.46f, 0.62f, 0.84f)
                },
                new[] { 0f, 0.47f, 0.512f, 0.535f, 0.565f, 0.60f, 0.625f, 0.69f, 0.72f, 0.84f },
                new[] { 0f, 0f, 0.022f, 0.035f, 0.012f, 0.025f, 0.02f, 0.03f, 0.02f, 0.015f },
                new[] { 1f, 1f, 6f, 3f, 9f, 5f, 6f, 4f, 5f, 8f }, 220);
            NightmareEscapeFeltSky.Create(_morningRoot, sky);   // sabah kökü kapalıyken gök de kapalı
        }

        /// <summary>Yönetici atmosferi kurduktan sonra: keçeye uygun ışık, ortam ve post-process.</summary>
        public void ApplyFeltAtmosphere(bool morning, UnityEngine.Rendering.Volume post)
        {
            if (morning)
            {
                NightmareEscapeFeltSky.WarmAmbient(0.2f, 1.05f);
                NightmareEscapeFeltSky.TunePost(post, -6f, 3f, 0.26f, 0.25f, 1.0f);
            }
            else
            {
                // kâbus: koyu ama lifler seçilsin; kontrast düşük, doygunluk kısık, kalın vinyet, kandiller hafif parlar
                NightmareEscapeFeltSky.WarmAmbient(0.05f, 1.3f);
                NightmareEscapeFeltSky.TunePost(post, -10f, 5f, 0.32f, 0.55f, 0.85f);
            }
            FeltWorld.SoftenLights(0.55f, 0.08f);
        }

        // ==================================================================
        // Malzemeler
        // ==================================================================

        private void CreateMaterials()
        {
            _stone = EscapeMaterials.Lit(new Color(0.12f, 0.11f, 0.14f), 0.3f);
            _plaster = EscapeMaterials.Lit(new Color(0.26f, 0.24f, 0.29f), 0.06f);
            _ceiling = EscapeMaterials.Lit(new Color(0.09f, 0.08f, 0.11f), 0.05f);
            _tileBand = EscapeMaterials.Lit(new Color(0.07f, 0.13f, 0.15f), 0.45f);
            _redBand = EscapeMaterials.Lit(new Color(0.30f, 0.06f, 0.07f), 0.1f);
            _carpet = EscapeMaterials.Lit(new Color(0.22f, 0.05f, 0.07f), 0.05f);
            _carpetEdge = EscapeMaterials.Lit(new Color(0.30f, 0.22f, 0.10f), 0.15f);
            _ablaqA = EscapeMaterials.Lit(new Color(0.42f, 0.39f, 0.36f), 0.12f);
            _ablaqB = EscapeMaterials.Lit(new Color(0.30f, 0.08f, 0.09f), 0.12f);
            _woodDark = EscapeMaterials.Lit(new Color(0.15f, 0.09f, 0.06f), 0.18f);
            _woodLight = EscapeMaterials.Lit(new Color(0.30f, 0.20f, 0.12f), 0.2f);
            _iron = EscapeMaterials.Lit(new Color(0.09f, 0.09f, 0.1f), 0.45f, 0.6f);
            _brass = EscapeMaterials.Lit(new Color(0.42f, 0.32f, 0.14f), 0.5f, 0.7f);
            _gold = EscapeMaterials.Lit(new Color(0.62f, 0.48f, 0.2f), 0.6f, 0.8f);
            _cloth = EscapeMaterials.Lit(new Color(0.24f, 0.05f, 0.08f), 0.04f);
            _rubble = EscapeMaterials.Lit(new Color(0.27f, 0.25f, 0.27f), 0.1f);
            _hollow = EscapeMaterials.Unlit(new Color(0.006f, 0.004f, 0.01f));
            _lampGlass = EscapeMaterials.Glow(new Color(0.9f, 0.55f, 0.25f), new Color(1.6f, 0.75f, 0.28f));
            _moonGlass = EscapeMaterials.Glow(new Color(0.08f, 0.1f, 0.2f), new Color(0.16f, 0.22f, 0.5f));
            _ember = EscapeMaterials.Glow(new Color(0.35f, 0.05f, 0.04f), new Color(0.75f, 0.09f, 0.05f));
        }

        // ==================================================================
        // Koridorlar
        // ==================================================================

        private void BuildCorridors()
        {
            Doors.Clear();
            Obstacles.Clear();
            _lamps.Clear();
            _sideDoors.Clear();

            Transform palace = new GameObject("NightmarePalace").transform;
            palace.SetParent(_nightRoot, false);

            // --- Kabuk: zemin, tavan, duvarlar (iç yüzler: kanat 1 x=±4, kanat 2 z=32..40, kanat 3 x=34..42) ---
            Box("Floor_W1", palace, new Vector3(0f, -0.25f, 15f), new Vector3(9.2f, 0.5f, 51.2f), _stone);
            Box("Floor_W2", palace, new Vector3(23.6f, -0.25f, 36f), new Vector3(38f, 0.5f, 9.2f), _stone);
            Box("Floor_W3", palace, new Vector3(38f, -0.25f, 62f), new Vector3(9.2f, 0.5f, 42.8f), _stone);
            Box("Ceil_W1", palace, new Vector3(0f, 6.2f, 15f), new Vector3(9.2f, 0.4f, 51.2f), _ceiling);
            Box("Ceil_W2", palace, new Vector3(23.6f, 6.2f, 36f), new Vector3(38f, 0.4f, 9.2f), _ceiling);
            Box("Ceil_W3", palace, new Vector3(38f, 6.2f, 62f), new Vector3(9.2f, 0.4f, 42.8f), _ceiling);

            Wall("Wall_W1_L", palace, new Vector3(-4.3f, 0f, 15f), Vector3.forward, 51.2f, +1f);
            Wall("Wall_W1_R", palace, new Vector3(4.3f, 0f, 10.7f), Vector3.forward, 42.6f, -1f);
            Wall("Wall_W1_Start", palace, new Vector3(0f, 0f, -10.6f), Vector3.right, 9.2f, +1f);
            Wall("Wall_W2_S", palace, new Vector3(23.6f, 0f, 31.7f), Vector3.right, 38f, +1f);
            Wall("Wall_W2_N", palace, new Vector3(14.55f, 0f, 40.3f), Vector3.right, 38.3f, -1f);
            Wall("Wall_W3_W", palace, new Vector3(33.7f, 0f, 61.85f), Vector3.forward, 43.1f, +1f);
            Wall("Wall_W3_E", palace, new Vector3(42.3f, 0f, 57.4f), Vector3.forward, 52.6f, -1f);

            // Başlangıcın arkası: yaratığın geldiği karanlık, kapısız sivri kemer
            EscapeMeshBuilder voidArch = new EscapeMeshBuilder(2);
            PointedArch(voidArch, 0, 1, new Vector3(0f, 0f, 0f), 1.9f, 3.2f, 5.0f, 0.35f, 0.5f, 8, -1, Quaternion.identity);
            GameObject va = voidArch.Spawn("VoidArch", palace, _ablaqA, _ablaqB);
            va.transform.position = new Vector3(0f, 0f, -10.2f);
            PointedPanel("VoidDark", palace, new Vector3(0f, 0f, -10.28f), Quaternion.identity, 1.9f, 3.2f, 5.0f, _hollow);

            // Halı yolları
            Runner(palace, new Vector3(0f, 0f, 15f), Vector3.forward, 48f);
            Runner(palace, new Vector3(22f, 0f, 36f), Vector3.right, 36f);
            Runner(palace, new Vector3(38f, 0f, 62f), Vector3.forward, 41f);

            // --- Revak kemerleri ---
            float[] w1 = { -4f, 2f, 8f, 14f, 20f, 26f };
            foreach (float z in w1) CorridorArch(palace, new Vector3(0f, 0f, z), Vector3.forward, z);
            float[] w2 = { 9f, 15f, 21f };
            foreach (float x in w2) CorridorArch(palace, new Vector3(x, 0f, 36f), Vector3.right, x);
            float[] w3 = { 45f, 51f, 57f, 65f, 72f, 78f };
            foreach (float z in w3) CorridorArch(palace, new Vector3(38f, 0f, z), Vector3.forward, z);

            // --- Asılı kandiller (tek tük sıcak ışık) ---
            HangingLamp(palace, new Vector3(0f, 0f, 2f), 2.0f);
            HangingLamp(palace, new Vector3(0f, 0f, 14f), 1.8f);
            HangingLamp(palace, new Vector3(0f, 0f, 26f), 1.9f);
            HangingLamp(palace, new Vector3(9f, 0f, 36f), 2.1f);
            HangingLamp(palace, new Vector3(21f, 0f, 36f), 1.8f);
            HangingLamp(palace, new Vector3(38f, 0f, 51f), 1.9f);
            HangingLamp(palace, new Vector3(38f, 0f, 65f), 1.8f);
            HangingLamp(palace, new Vector3(38f, 0f, 78f), 2.0f);

            // --- Ay ışığı sızan sivri pencereler (dış duvarlarda) ---
            MoonWindow(palace, new Vector3(4.0f, 0f, 5f), Vector3.left, false);
            MoonWindow(palace, new Vector3(4.0f, 0f, 17f), Vector3.left, true);
            MoonWindow(palace, new Vector3(12f, 0f, 32.0f), Vector3.forward, false);
            MoonWindow(palace, new Vector3(25f, 0f, 32.0f), Vector3.forward, true);
            MoonWindow(palace, new Vector3(42.0f, 0f, 48f), Vector3.left, false);
            MoonWindow(palace, new Vector3(42.0f, 0f, 61f), Vector3.left, true);
            MoonWindow(palace, new Vector3(42.0f, 0f, 75f), Vector3.left, false);

            // --- Yaratık yaklaşınca sarsılan kilitli yan kapılar ---
            SideDoorDecor(palace, new Vector3(-4.0f, 0f, 11f), Vector3.right);
            SideDoorDecor(palace, new Vector3(-4.0f, 0f, 23f), Vector3.right);
            SideDoorDecor(palace, new Vector3(18f, 0f, 40.0f), Vector3.back);
            SideDoorDecor(palace, new Vector3(28f, 0f, 40.0f), Vector3.back);
            SideDoorDecor(palace, new Vector3(34.0f, 0f, 54f), Vector3.right);
            SideDoorDecor(palace, new Vector3(34.0f, 0f, 69f), Vector3.right);

            // --- Yırtık sancaklar ---
            Banner(palace, new Vector3(-4.0f, 0f, -1f), Vector3.right, 1);
            Banner(palace, new Vector3(-4.0f, 0f, 5f), Vector3.right, 2);
            Banner(palace, new Vector3(-4.0f, 0f, 17f), Vector3.right, 3);
            Banner(palace, new Vector3(-4.0f, 0f, 29f), Vector3.right, 4);
            Banner(palace, new Vector3(12f, 0f, 40.0f), Vector3.back, 5);
            Banner(palace, new Vector3(24f, 0f, 40.0f), Vector3.back, 6);
            Banner(palace, new Vector3(34.0f, 0f, 48f), Vector3.right, 7);
            Banner(palace, new Vector3(34.0f, 0f, 61f), Vector3.right, 8);
            Banner(palace, new Vector3(34.0f, 0f, 76f), Vector3.right, 9);
            Banner(palace, new Vector3(42.0f, 0f, 54f), Vector3.left, 10);
            Banner(palace, new Vector3(42.0f, 0f, 68f), Vector3.left, 11);

            // Duvar diplerinde döküntü
            Debris(palace, new Vector3(0f, 0f, 15f), Vector3.forward, 48f, 101);
            Debris(palace, new Vector3(23f, 0f, 36f), Vector3.right, 34f, 202);
            Debris(palace, new Vector3(38f, 0f, 62f), Vector3.forward, 40f, 303);

            // ============================================================
            // KANAT 1 engelleri
            // ============================================================
            AddJumpObstacle(palace, new Vector3(0f, 0f, 13f), Vector3.forward, false);
            AddSideBlockObstacle(palace, new Vector3(-1.65f, 0f, 20.5f), Vector3.forward, "OverturnedSedir");
            AddDuckObstacle(palace, new Vector3(0f, 0f, 27.5f), Vector3.forward);
            Doors.Add(BuildCorridorDoor(palace, new Vector3(0f, 0f, 33.5f), Vector3.forward, 0));

            // ============================================================
            // KANAT 2 engelleri (Doğu Galerisi)
            // ============================================================
            AddSideBlockObstacle(palace, new Vector3(11.5f, 0f, 34.4f), Vector3.right, "FallenBookcase");
            AddJumpObstacle(palace, new Vector3(19.5f, 0f, 36f), Vector3.right, true);
            AddSwingingChandelier(palace, new Vector3(27.0f, 0f, 36f), Vector3.right, 0.4f);
            Doors.Add(BuildCorridorDoor(palace, new Vector3(33.5f, 0f, 36f), Vector3.right, 1));

            // ============================================================
            // KANAT 3 engelleri (Taht Geçidi)
            // ============================================================
            AddSideBlockObstacle(palace, new Vector3(36.4f, 0f, 47.5f), Vector3.forward, "ChestBarricade_L");
            AddSideBlockObstacle(palace, new Vector3(39.6f, 0f, 54.0f), Vector3.forward, "ChestBarricade_R");
            AddDuckObstacle(palace, new Vector3(38f, 0f, 61.5f), Vector3.forward);
            AddSwingingChandelier(palace, new Vector3(38f, 0f, 69.0f), Vector3.forward, 2.1f);
            AddJumpObstacle(palace, new Vector3(38f, 0f, 75.5f), Vector3.forward, true);
        }

        private GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default(Vector3))
        {
            GameObject go = TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, parent, pos, euler, size, mat);
            return go;
        }

        private static Vector3 RightOf(Vector3 fwd)
        {
            return new Vector3(fwd.z, 0f, -fwd.x).normalized;
        }

        private static Quaternion YawRot(Vector3 fwd)
        {
            return Quaternion.LookRotation(new Vector3(fwd.x, 0f, fwd.z).normalized, Vector3.up);
        }

        /// <summary>Duvar: sıva gövde + iç yüzde koyu çini eteklik ve kızıl bant. inwardSign: duvarın iç yüzünün "sağ" yönüne göre işareti.</summary>
        private void Wall(string name, Transform parent, Vector3 center, Vector3 along, float length, float inwardSign)
        {
            bool alongZ = Mathf.Abs(along.z) > 0.5f;
            Vector3 size = alongZ ? new Vector3(0.6f, 6.4f, length) : new Vector3(length, 6.4f, 0.6f);
            Box(name, parent, center + Vector3.up * 3.2f, size, _plaster);

            Vector3 inward = alongZ ? new Vector3(inwardSign, 0f, 0f) : new Vector3(0f, 0f, inwardSign);
            Vector3 face = center + inward * 0.31f;
            Vector3 bandSize = alongZ ? new Vector3(0.04f, 1.1f, length) : new Vector3(length, 1.1f, 0.04f);
            Box(name + "_Tile", parent, face + Vector3.up * 0.55f, bandSize, _tileBand);
            Vector3 stripe = alongZ ? new Vector3(0.05f, 0.16f, length) : new Vector3(length, 0.16f, 0.05f);
            Box(name + "_Red", parent, face + Vector3.up * 2.35f, stripe, _redBand);
            Vector3 cap = alongZ ? new Vector3(0.06f, 0.06f, length) : new Vector3(length, 0.06f, 0.06f);
            Box(name + "_TileCap", parent, face + Vector3.up * 1.12f, cap, _carpetEdge);
        }

        private void Runner(Transform parent, Vector3 center, Vector3 fwd, float length)
        {
            Quaternion rot = YawRot(fwd);
            Vector3 right = RightOf(fwd);
            GameObject r = Box("Runner", parent, center + Vector3.up * 0.015f, new Vector3(3.2f, 0.03f, length), _carpet);
            r.transform.rotation = rot;
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject e = Box("RunnerEdge", parent, center + right * (s * 1.5f) + Vector3.up * 0.032f, new Vector3(0.1f, 0.01f, length), _carpetEdge);
                e.transform.rotation = rot;
            }
            // keçe: halının iki kenarında koşu dikişi (kenar şeridinin içinde)
            FeltWorld.StitchBuilder sb = new FeltWorld.StitchBuilder(0.04f, 0.03f, 0.009f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a = center + right * (s * 1.3f) + Vector3.up * 0.0302f - fwd * (length * 0.5f - 0.1f);
                Vector3 c = center + right * (s * 1.3f) + Vector3.up * 0.0302f + fwd * (length * 0.5f - 0.1f);
                sb.Line(a, c, Vector3.up);   // Box ile aynı: parent yerel uzayı
            }
            sb.Build("Stitch_Runner", parent, new Color(0.52f, 0.40f, 0.20f));
            // halıda kırışıklar (kâbusta yerinden oynamış)
            System.Random rng = new System.Random(Mathf.RoundToInt(center.x * 7f + center.z * 13f));
            for (int i = 0; i < 4; i++)
            {
                float along = ((float)rng.NextDouble() - 0.5f) * length * 0.9f;
                GameObject w = Box("RunnerWrinkle", parent, center + fwd * along + Vector3.up * 0.05f, new Vector3(3.1f, 0.08f, 0.35f), _carpet);
                w.transform.rotation = rot * Quaternion.Euler(0f, ((float)rng.NextDouble() - 0.5f) * 20f, 0f);
            }
        }

        // ------------------------------------------------------------------
        // Sivri kemer (alacalı taş) — mesh yardımcıları
        // ------------------------------------------------------------------

        private static Vector2 ArchPoint(float u, float half, float spring, float apex)
        {
            float x = u * half;
            float y = spring + (apex - spring) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u)), 0.6f);
            return new Vector2(x, y);
        }

        /// <summary>
        /// Sivri kemer: yerel x yanal, y yukarı, z derinlik. Taşlar subA / subB arasında almaşık (alacalı) boyanır.
        /// skip: kırık / düşmüş taşın indeksi (-1 = yok).
        /// </summary>
        private static void PointedArch(EscapeMeshBuilder b, int subA, int subB, Vector3 origin, float half, float spring, float apex,
            float thick, float depth, int segs, int skip, Quaternion rot)
        {
            float hz = depth * 0.5f;
            for (int i = 0; i < segs; i++)
            {
                if (i == skip) continue;
                float u0 = -1f + 2f * i / segs;
                float u1 = -1f + 2f * (i + 1) / segs;
                Vector2 a = ArchPoint(u0, half, spring, apex);
                Vector2 c = ArchPoint(u1, half, spring, apex);
                Vector2 ao = ArchPoint(u0, half + thick, spring, apex + thick * 1.3f);
                Vector2 co = ArchPoint(u1, half + thick, spring, apex + thick * 1.3f);
                Vector3[] p =
                {
                    new Vector3(a.x, a.y, -hz), new Vector3(c.x, c.y, -hz), new Vector3(co.x, co.y, -hz), new Vector3(ao.x, ao.y, -hz),
                    new Vector3(a.x, a.y, hz), new Vector3(c.x, c.y, hz), new Vector3(co.x, co.y, hz), new Vector3(ao.x, ao.y, hz)
                };
                for (int k = 0; k < 8; k++) p[k] = origin + rot * p[k];
                Vector3 ctr = Vector3.zero;
                for (int k = 0; k < 8; k++) ctr += p[k];
                ctr /= 8f;
                int sub = (i % 2 == 0) ? subA : subB;
                b.QuadC(sub, p[0], p[1], p[2], p[3], ctr);
                b.QuadC(sub, p[4], p[5], p[6], p[7], ctr);
                b.QuadC(sub, p[0], p[1], p[5], p[4], ctr);
                b.QuadC(sub, p[3], p[2], p[6], p[7], ctr);
                b.QuadC(sub, p[0], p[3], p[7], p[4], ctr);
                b.QuadC(sub, p[1], p[2], p[6], p[5], ctr);
            }
            // ayaklar (sövelerin dikmeleri)
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 c = origin + rot * new Vector3(s * (half + thick * 0.5f), spring * 0.5f, 0f);
                b.Box(subA, c, new Vector3(thick, spring, depth), rot);
                Vector3 cap = origin + rot * new Vector3(s * (half + thick * 0.5f), spring, 0f);
                b.Box(subB, cap, new Vector3(thick + 0.12f, 0.14f, depth + 0.1f), rot);
            }
        }

        /// <summary>Sivri kemer biçimli düz levha (pencere camı, karanlık kapı boşluğu). Yerel z = ön yüz normali.</summary>
        private void PointedPanel(string name, Transform parent, Vector3 pos, Quaternion rot, float half, float spring, float apex, Material mat)
        {
            EscapeMeshBuilder b = new EscapeMeshBuilder(1);
            const int segs = 10;
            Vector3 n = Vector3.forward;
            Vector3 baseL = new Vector3(-half, 0f, 0f);
            Vector3 baseR = new Vector3(half, 0f, 0f);
            Vector3 springL = new Vector3(-half, spring, 0f);
            Vector3 springR = new Vector3(half, spring, 0f);
            b.Tri(0, baseL, baseR, springR, n);
            b.Tri(0, baseL, springR, springL, n);
            b.Tri(0, baseL, baseR, springR, -n);
            b.Tri(0, baseL, springR, springL, -n);
            Vector3 hub = new Vector3(0f, spring, 0f);
            for (int i = 0; i < segs; i++)
            {
                Vector2 a = ArchPoint(-1f + 2f * i / segs, half, spring, apex);
                Vector2 c = ArchPoint(-1f + 2f * (i + 1) / segs, half, spring, apex);
                b.Tri(0, hub, new Vector3(a.x, a.y, 0f), new Vector3(c.x, c.y, 0f), n);
                b.Tri(0, hub, new Vector3(a.x, a.y, 0f), new Vector3(c.x, c.y, 0f), -n);
            }
            GameObject go = b.Spawn(name, parent, mat);
            go.transform.position = pos;
            go.transform.rotation = rot;
            EscapeMaterials.NoShadows(go);
        }

        private void CorridorArch(Transform parent, Vector3 pos, Vector3 fwd, float seed)
        {
            System.Random rng = new System.Random(Mathf.RoundToInt(seed * 31f + pos.x * 3f));
            EscapeMeshBuilder b = new EscapeMeshBuilder(2);
            int skip = rng.NextDouble() < 0.3 ? 1 + rng.Next(8) : -1;
            PointedArch(b, 0, 1, Vector3.zero, 3.55f, 3.0f, 5.35f, 0.45f, 0.7f, 10, skip, Quaternion.identity);
            GameObject go = b.Spawn("Arch", parent, _ablaqA, _ablaqB);
            go.transform.position = pos;
            // kâbusta hiçbir şey tam dik değil
            go.transform.rotation = YawRot(fwd) * Quaternion.Euler(0f, 0f, ((float)rng.NextDouble() - 0.5f) * 4f);

            if (skip >= 0)
            {
                // düşen kemer taşı zeminde, duvar dibinde
                Vector3 right = RightOf(fwd);
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                GameObject stone = Box("FallenVoussoir", parent, pos + right * (side * 3.55f) + fwd * 0.6f + Vector3.up * 0.18f,
                    new Vector3(0.45f, 0.36f, 0.7f), skip % 2 == 0 ? _ablaqA : _ablaqB, new Vector3(12f, (float)rng.NextDouble() * 90f, 20f));
                stone.name = "FallenVoussoir";
            }
        }

        private void HangingLamp(Transform parent, Vector3 floorPos, float intensity)
        {
            Transform lamp = new GameObject("Kandil").transform;
            lamp.SetParent(parent, false);
            lamp.position = floorPos;
            EscapeMeshBuilder b = new EscapeMeshBuilder(3);
            b.Box(0, new Vector3(0f, 4.75f, 0f), new Vector3(0.03f, 1.45f, 0.03f));                       // zincir
            b.Prism(1, new Vector3(0f, 3.75f, 0f), 0.1f, 0.26f, 0.22f, 8, Quaternion.identity);           // pirinç kâse
            b.Prism(2, new Vector3(0f, 3.97f, 0f), 0.2f, 0.12f, 0.22f, 8, Quaternion.identity);           // cam
            b.Prism(1, new Vector3(0f, 4.19f, 0f), 0.13f, 0.03f, 0.16f, 8, Quaternion.identity);          // kapak
            b.Prism(1, new Vector3(0f, 3.75f, 0f), 0.06f, 0f, 0.22f, 6, Quaternion.Euler(180f, 0f, 0f)); // damla
            GameObject mesh = b.Spawn("KandilMesh", lamp, _iron, _brass, _lampGlass);
            EscapeMaterials.NoShadows(mesh);

            GameObject lg = new GameObject("KandilLight");
            lg.transform.SetParent(lamp, false);
            lg.transform.localPosition = new Vector3(0f, 3.85f, 0f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.6f, 0.3f);
            l.intensity = intensity;
            l.range = 8.5f;
            l.shadows = LightShadows.None;
            _lamps.Add(new FlickerLamp { Light = l, Base = intensity, Seed = floorPos.x * 1.3f + floorPos.z * 0.7f });
        }

        private void MoonWindow(Transform parent, Vector3 wallFacePos, Vector3 inward, bool withShaft)
        {
            Quaternion rot = YawRot(inward);
            Vector3 p = wallFacePos + inward * 0.02f;
            EscapeMeshBuilder frame = new EscapeMeshBuilder(2);
            // pencere 2.2 m'den başlar
            PointedArch(frame, 0, 1, new Vector3(0f, 2.2f, 0f), 0.55f, 1.4f, 2.4f, 0.16f, 0.12f, 6, -1, Quaternion.identity);
            GameObject f = frame.Spawn("WindowFrame", parent, _ablaqA, _ablaqB);
            f.transform.position = p;
            f.transform.rotation = rot;
            PointedPanel("MoonGlass", parent, p + Vector3.up * 2.2f + inward * 0.01f, rot, 0.55f, 1.4f, 2.4f, _moonGlass);
            Box("Sill", parent, p + Vector3.up * 2.15f + inward * 0.08f, new Vector3(1.4f, 0.1f, 0.25f), _ablaqA).transform.rotation = rot;

            if (withShaft)
            {
                GameObject sg = new GameObject("MoonShaft");
                sg.transform.SetParent(parent, false);
                sg.transform.position = p + Vector3.up * 3.3f + inward * 0.3f;
                sg.transform.rotation = Quaternion.LookRotation((inward * 2.2f + Vector3.down * 3.1f).normalized, Vector3.up);
                Light l = sg.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(0.48f, 0.54f, 0.95f);
                l.intensity = 2.4f;
                l.range = 8f;
                l.spotAngle = 42f;
                l.shadows = LightShadows.None;
            }
        }

        private void SideDoorDecor(Transform parent, Vector3 wallFacePos, Vector3 inward)
        {
            Quaternion rot = YawRot(inward);
            Vector3 right = rot * Vector3.right;
            Vector3 p = wallFacePos + inward * 0.03f;

            EscapeMeshBuilder frame = new EscapeMeshBuilder(2);
            PointedArch(frame, 0, 1, Vector3.zero, 0.8f, 2.6f, 3.5f, 0.22f, 0.2f, 8, -1, Quaternion.identity);
            GameObject f = frame.Spawn("SideDoorFrame", parent, _ablaqA, _ablaqB);
            f.transform.position = p;
            f.transform.rotation = rot;
            PointedPanel("SideDoorDark", parent, p - inward * 0.005f, rot, 0.8f, 2.6f, 3.5f, _hollow);

            Transform hinge = new GameObject("SideDoorLeaf").transform;
            hinge.SetParent(parent, false);
            hinge.position = p - right * 0.78f + inward * 0.05f;
            hinge.rotation = rot;
            EscapeMeshBuilder leaf = new EscapeMeshBuilder(3);
            leaf.Box(0, new Vector3(0.78f, 1.3f, 0f), new Vector3(1.54f, 2.6f, 0.1f));
            for (int i = 0; i < 3; i++) leaf.Box(1, new Vector3(0.78f, 0.5f + i * 0.85f, 0.06f), new Vector3(1.5f, 0.07f, 0.03f));
            leaf.Prism(2, new Vector3(1.32f, 1.2f, 0.06f), 0.07f, 0.07f, 0.03f, 8, Quaternion.Euler(90f, 0f, 0f));
            leaf.Spawn("LeafMesh", hinge, _woodDark, _iron, _brass);

            AudioSource src = hinge.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 2f;
            src.maxDistance = 22f;
            _sideDoors.Add(new SideDoor { Leaf = hinge, BaseRotation = hinge.rotation, Position = p, Source = src, Cooldown = Random.Range(0f, 2f) });
        }

        private void Banner(Transform parent, Vector3 wallFacePos, Vector3 inward, int seed)
        {
            System.Random rng = new System.Random(seed * 17);
            Quaternion rot = YawRot(inward) * Quaternion.Euler(0f, 0f, ((float)rng.NextDouble() - 0.5f) * 6f);
            EscapeMeshBuilder b = new EscapeMeshBuilder(2);
            float w = 1.0f, top = 5.1f, bottom = 2.6f + (float)rng.NextDouble() * 0.5f;
            b.Box(1, new Vector3(0f, top + 0.05f, 0.08f), new Vector3(w + 0.3f, 0.06f, 0.06f));
            Vector3 n = Vector3.forward;
            // yırtık kenar: alt kenarda düzensiz dişler
            int teeth = 5;
            for (int i = 0; i < teeth; i++)
            {
                float x0 = -w * 0.5f + w * i / teeth;
                float x1 = -w * 0.5f + w * (i + 1) / teeth;
                float yb = bottom + (float)rng.NextDouble() * 0.9f;
                Vector3 a = new Vector3(x0, top, 0.05f), c = new Vector3(x1, top, 0.05f);
                Vector3 d = new Vector3(x1, yb + (float)rng.NextDouble() * 0.3f, 0.05f), e = new Vector3(x0, yb, 0.05f);
                Vector3 tip = new Vector3((x0 + x1) * 0.5f, yb - 0.25f - (float)rng.NextDouble() * 0.3f, 0.05f);
                b.Tri(0, a, c, d, n); b.Tri(0, a, d, e, n); b.Tri(0, e, d, tip, n);
                b.Tri(0, a, c, d, -n); b.Tri(0, a, d, e, -n); b.Tri(0, e, d, tip, -n);
            }
            // sönük altın amblem: hilal yerine basit baklava
            b.Octa(1, new Vector3(0f, top - 0.8f, 0.07f), new Vector3(0.16f, 0.22f, 0.02f));
            GameObject go = b.Spawn("TornBanner", parent, _cloth, _carpetEdge);
            go.transform.position = wallFacePos + inward * 0.02f;
            go.transform.rotation = rot;

            // keçe: bezin üst kenarında ve iki yanında soluk sırma dikiş
            FeltWorld.StitchBuilder sb = new FeltWorld.StitchBuilder(0.035f, 0.026f, 0.008f);
            float z = 0.0526f;
            sb.Line(new Vector3(-w * 0.5f + 0.07f, top - 0.12f, z), new Vector3(w * 0.5f - 0.07f, top - 0.12f, z), Vector3.forward);
            sb.Line(new Vector3(-w * 0.5f + 0.07f, top - 0.12f, z), new Vector3(-w * 0.5f + 0.07f, bottom + 0.1f, z), Vector3.forward);
            sb.Line(new Vector3(w * 0.5f - 0.07f, top - 0.12f, z), new Vector3(w * 0.5f - 0.07f, bottom + 0.1f, z), Vector3.forward);
            sb.Build("Stitch_Banner", go.transform, new Color(0.46f, 0.38f, 0.22f));
        }

        private void Debris(Transform parent, Vector3 center, Vector3 fwd, float length, int seed)
        {
            System.Random rng = new System.Random(seed);
            Vector3 right = RightOf(fwd);
            EscapeMeshBuilder b = new EscapeMeshBuilder(2);
            for (int i = 0; i < 26; i++)
            {
                float along = ((float)rng.NextDouble() - 0.5f) * length;
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float lat = side * (3.45f + (float)rng.NextDouble() * 0.45f);
                float s = 0.06f + (float)rng.NextDouble() * 0.16f;
                Vector3 c = fwd * along + right * lat + Vector3.up * s * 0.5f;
                b.Octa(rng.NextDouble() < 0.7 ? 0 : 1, c, new Vector3(s * 1.3f, s, s));
            }
            GameObject go = b.Spawn("Debris", parent, _rubble, _ablaqB);
            go.transform.position = center;
        }

        // ------------------------------------------------------------------
        // Engeller
        // ------------------------------------------------------------------

        private Transform ObstacleRoot(Transform parent, string name, Vector3 pos, Vector3 forward)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = pos;
            t.rotation = YawRot(forward);
            return t;
        }

        private void AddJumpObstacle(Transform parent, Vector3 pos, Vector3 forward, bool isRift)
        {
            Vector3 right = RightOf(forward);
            Transform root = ObstacleRoot(parent, isRift ? "FloorRift" : "FallenColumn", pos, forward);

            if (isRift)
            {
                // Zemin yarılmış: dipsiz karanlık, en dibinde sönük kızıl kor; kenarlarda kalkmış döşeme parçaları
                Box("RiftVoid", root, Vector3.zero, Vector3.one, _hollow).transform.localScale = new Vector3(7.0f, 0.02f, 1.1f);
                Box("RiftEmber", root, new Vector3(0f, 0.012f, 0f), Vector3.one, _ember).transform.localScale = new Vector3(6.2f, 0.01f, 0.18f);
                EscapeMeshBuilder b = new EscapeMeshBuilder(1);
                System.Random rng = new System.Random(Mathf.RoundToInt(pos.x * 11f + pos.z * 5f));
                for (int i = 0; i < 12; i++)
                {
                    float x = -3.3f + 6.6f * i / 11f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 c = new Vector3(x + ((float)rng.NextDouble() - 0.5f) * 0.3f, 0.05f, s * (0.55f + (float)rng.NextDouble() * 0.12f));
                        Quaternion tilt = Quaternion.Euler(s * (8f + (float)rng.NextDouble() * 14f), (float)rng.NextDouble() * 30f, 0f);
                        b.Box(0, c, new Vector3(0.5f + (float)rng.NextDouble() * 0.3f, 0.1f, 0.35f), tilt);
                    }
                }
                b.Spawn("RiftShards", root, _stone);

                GameObject lg = new GameObject("RiftGlow");
                lg.transform.SetParent(root, false);
                lg.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                Light l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.85f, 0.16f, 0.1f);
                l.intensity = 1.1f;
                l.range = 3.6f;
                l.shadows = LightShadows.None;
            }
            else
            {
                // Devrilmiş mermer sütun: kırılıp iki parçaya ayrılmış, başlığı yanında, etrafı moloz
                EscapeMeshBuilder b = new EscapeMeshBuilder(2);
                Quaternion lay = Quaternion.Euler(0f, 0f, -90f);
                b.Prism(0, new Vector3(-3.3f, 0.34f, 0f), 0.34f, 0.32f, 3.0f, 8, lay * Quaternion.Euler(0f, 0f, 0f));
                b.Prism(0, new Vector3(-0.1f, 0.33f, 0.04f), 0.32f, 0.3f, 2.3f, 8, lay * Quaternion.Euler(4f, 0f, 0f));
                b.Box(1, new Vector3(2.75f, 0.42f, -0.05f), new Vector3(0.85f, 0.55f, 0.85f), Quaternion.Euler(0f, 18f, 10f));
                b.Prism(1, new Vector3(-3.35f, 0.36f, 0f), 0.42f, 0.42f, 0.18f, 8, lay);
                System.Random rng = new System.Random(13);
                for (int i = 0; i < 9; i++)
                {
                    Vector3 c = new Vector3(-3f + (float)rng.NextDouble() * 6f, 0.08f, ((float)rng.NextDouble() - 0.5f) * 1.2f);
                    float s = 0.08f + (float)rng.NextDouble() * 0.12f;
                    b.Octa(0, c, new Vector3(s * 1.3f, s, s));
                }
                b.Spawn("Column", root, _ablaqA, _rubble);
            }

            Obstacles.Add(new CorridorObstacle
            {
                Kind = PalaceObstacleKind.JumpOver,
                Position = pos,
                Forward = forward,
                Right = right,
                HalfWidth = 3.5f,
                HalfDepth = isRift ? 0.68f : 0.45f,
                RequiredJumpHeight = 0.50f
            });
        }

        private void AddDuckObstacle(Transform parent, Vector3 pos, Vector3 forward)
        {
            Vector3 right = RightOf(forward);
            Transform root = ObstacleRoot(parent, "FallenCeilingBeam", pos, forward);

            // Tavandan kopmuş kalın kiriş: bir ucu moloz yığınına, öbür ucu kırık konsola dayanmış; üstünden yırtık örtü sarkıyor
            EscapeMeshBuilder b = new EscapeMeshBuilder(4);
            b.Box(0, new Vector3(0f, 1.7f, 0f), new Vector3(7.8f, 0.68f, 0.62f), Quaternion.Euler(0f, 0f, 2.5f));
            b.Box(1, new Vector3(0f, 1.34f, 0f), new Vector3(7.8f, 0.06f, 0.66f), Quaternion.Euler(0f, 0f, 2.5f));
            b.Prism(0, new Vector3(3.9f, 1.85f, 0f), 0.3f, 0f, 0.6f, 5, Quaternion.Euler(0f, 0f, -90f));
            b.Prism(0, new Vector3(-3.9f, 1.55f, 0f), 0.28f, 0f, 0.5f, 5, Quaternion.Euler(0f, 0f, 90f));
            System.Random rng = new System.Random(41);
            for (int i = 0; i < 7; i++)
            {
                Vector3 c = new Vector3(3.55f + ((float)rng.NextDouble() - 0.5f) * 0.6f, 0.2f + i * 0.18f, ((float)rng.NextDouble() - 0.5f) * 0.7f);
                float s = 0.22f - i * 0.015f;
                b.Octa(2, c, new Vector3(s * 1.4f, s, s * 1.2f));
            }
            b.Box(2, new Vector3(-3.75f, 1.2f, 0f), new Vector3(0.4f, 0.25f, 0.6f), Quaternion.identity); // kırık konsol
            // sarkan örtü (kirişin altında 1.3 m'ye kadar)
            b.Box(3, new Vector3(-0.8f, 1.55f, 0.34f), new Vector3(1.6f, 0.5f, 0.03f), Quaternion.Euler(4f, 0f, -3f));
            b.Box(3, new Vector3(1.4f, 1.6f, -0.34f), new Vector3(1.1f, 0.4f, 0.03f), Quaternion.Euler(-5f, 0f, 2f));
            b.Spawn("Beam", root, _woodDark, _brass, _rubble, _cloth);

            Obstacles.Add(new CorridorObstacle
            {
                Kind = PalaceObstacleKind.DuckUnder,
                Position = pos,
                Forward = forward,
                Right = right,
                HalfWidth = 3.8f,
                HalfDepth = 0.50f,
                MaxDuckEyeHeight = 1.22f
            });
        }

        private void AddSideBlockObstacle(Transform parent, Vector3 pos, Vector3 forward, string name)
        {
            Vector3 right = RightOf(forward);
            Transform root = ObstacleRoot(parent, name, pos, forward);
            EscapeMeshBuilder b = new EscapeMeshBuilder(4);
            System.Random rng = new System.Random(name.Length * 97 + Mathf.RoundToInt(pos.z));

            if (name.StartsWith("OverturnedSedir"))
            {
                // Yan yatmış sedir: oturağı dikilmiş, ayakları havada, minderler saçılmış
                b.Box(0, new Vector3(0f, 0.85f, 0f), new Vector3(3.1f, 1.5f, 0.55f), Quaternion.Euler(8f, 4f, 0f));
                b.Box(0, new Vector3(0f, 0.35f, -0.45f), new Vector3(3.1f, 0.25f, 0.9f), Quaternion.Euler(-12f, 4f, 0f));
                for (int i = 0; i < 4; i++)
                {
                    float x = i < 2 ? -1.35f : 1.35f;
                    float y = (i % 2 == 0) ? 0.3f : 1.4f;
                    b.Limb(1, new Vector3(x, y, 0.3f), new Vector3(x, y, 0.62f), 0.06f, 0.05f, 6);
                }
                for (int i = 0; i < 3; i++)
                {
                    b.Box(2, new Vector3(-1.1f + i * 1.0f, 0.18f, -0.55f + (float)rng.NextDouble() * 0.2f), new Vector3(0.8f, 0.22f, 0.55f),
                        Quaternion.Euler(0f, ((float)rng.NextDouble() - 0.5f) * 50f, ((float)rng.NextDouble() - 0.5f) * 20f));
                }
                b.Box(3, new Vector3(0f, 1.62f, 0.02f), new Vector3(3.15f, 0.08f, 0.6f), Quaternion.Euler(8f, 4f, 0f));
                b.Spawn("Sedir", root, _woodLight, _woodDark, _cloth, _brass);
            }
            else if (name.StartsWith("FallenBookcase"))
            {
                // Devrilmiş kitaplık: dolap çapraz yatmış, kitaplar ve kâğıtlar dökülmüş
                b.Box(0, new Vector3(0f, 0.75f, 0f), new Vector3(3.2f, 1.25f, 0.75f), Quaternion.Euler(0f, 6f, 14f));
                b.Box(1, new Vector3(0f, 0.75f, 0.39f), new Vector3(3.0f, 1.1f, 0.04f), Quaternion.Euler(0f, 6f, 14f));
                for (int i = 0; i < 16; i++)
                {
                    Vector3 c = new Vector3(-1.5f + (float)rng.NextDouble() * 3f, 0.06f + (float)rng.NextDouble() * 0.1f,
                        ((float)rng.NextDouble() - 0.5f) * 1.2f);
                    b.Box(rng.NextDouble() < 0.5 ? 2 : 3, c, new Vector3(0.22f, 0.06f, 0.3f),
                        Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 30f, (float)rng.NextDouble() * 180f, ((float)rng.NextDouble() - 0.5f) * 40f));
                }
                b.Spawn("Bookcase", root, _woodDark, _hollow, _cloth, _carpetEdge);
            }
            else
            {
                // Sandık barikatı: üst üste iki demir kuşaklı sandık + devrilmiş pirinç mangal
                b.Box(0, new Vector3(-0.55f, 0.45f, 0f), new Vector3(1.6f, 0.9f, 1.0f), Quaternion.Euler(0f, 8f, 0f));
                b.Box(0, new Vector3(0.75f, 0.42f, 0.05f), new Vector3(1.4f, 0.84f, 0.95f), Quaternion.Euler(0f, -10f, 0f));
                b.Box(0, new Vector3(-0.2f, 1.22f, 0f), new Vector3(1.5f, 0.65f, 0.9f), Quaternion.Euler(0f, 18f, 6f));
                for (int i = 0; i < 3; i++)
                {
                    b.Box(1, new Vector3(-0.55f + (i - 1) * 0.5f, 0.45f, 0f), new Vector3(0.06f, 0.92f, 1.02f), Quaternion.Euler(0f, 8f, 0f));
                }
                b.Box(1, new Vector3(-0.2f, 1.22f, 0f), new Vector3(1.52f, 0.06f, 0.92f), Quaternion.Euler(0f, 18f, 6f));
                b.Prism(2, new Vector3(1.3f, 0.2f, -0.45f), 0.35f, 0.2f, 0.4f, 8, Quaternion.Euler(70f, 30f, 0f));
                b.Octa(3, new Vector3(1.0f, 0.06f, -0.55f), new Vector3(0.12f, 0.05f, 0.1f));
                b.Octa(3, new Vector3(1.25f, 0.05f, -0.7f), new Vector3(0.09f, 0.04f, 0.08f));
                b.Spawn("Chests", root, _woodDark, _iron, _brass, _ember);
            }

            Obstacles.Add(new CorridorObstacle
            {
                Kind = PalaceObstacleKind.SideBlock,
                Position = pos,
                Forward = forward,
                Right = right,
                HalfWidth = 1.70f,
                HalfDepth = 0.72f
            });
        }

        private void AddSwingingChandelier(Transform parent, Vector3 pos, Vector3 forward, float phaseOffset)
        {
            Vector3 right = RightOf(forward);
            GameObject pivot = new GameObject("SwingingChandelierPivot");
            pivot.transform.SetParent(parent, false);
            pivot.transform.position = pos + new Vector3(0f, 5.8f, 0f);
            pivot.transform.rotation = YawRot(forward);

            EscapeMeshBuilder b = new EscapeMeshBuilder(3);
            b.Box(0, new Vector3(0f, -2.1f, 0f), new Vector3(0.05f, 4.2f, 0.05f), Quaternion.identity);
            const int segs = 10;
            float r = 0.95f;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i / (float)segs * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)segs * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r, -4.35f, Mathf.Sin(a0) * r);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r, -4.35f, Mathf.Sin(a1) * r);
                b.Limb(1, p0, p1, 0.05f, 0.05f, 4);
                if (i % 2 == 0)
                {
                    b.Prism(1, p0 + Vector3.up * 0.02f, 0.07f, 0.1f, 0.08f, 6, Quaternion.identity);
                    b.Prism(2, p0 + Vector3.up * 0.1f, 0.06f, 0.045f, 0.16f, 6, Quaternion.identity);
                }
                if (i % 5 == 0) b.Limb(0, p0, new Vector3(0f, -3.6f, 0f), 0.015f, 0.015f, 3);
            }
            b.Prism(1, new Vector3(0f, -4.5f, 0f), 0.06f, 0.28f, 0.25f, 8, Quaternion.identity);
            b.Prism(2, new Vector3(0f, -4.25f, 0f), 0.22f, 0.14f, 0.2f, 8, Quaternion.identity);
            GameObject mesh = b.Spawn("Chandelier", pivot.transform, _iron, _brass, _lampGlass);
            EscapeMaterials.NoShadows(mesh);

            GameObject lg = new GameObject("ChandelierLight");
            lg.transform.SetParent(pivot.transform, false);
            lg.transform.localPosition = new Vector3(0f, -4.0f, 0f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.62f, 0.3f);
            l.intensity = 2.2f;
            l.range = 7f;
            l.shadows = LightShadows.Soft;
            _lamps.Add(new FlickerLamp { Light = l, Base = 2.2f, Seed = pos.x + pos.z });

            Obstacles.Add(new CorridorObstacle
            {
                Kind = PalaceObstacleKind.SwingingHazard,
                Position = pos,
                Forward = forward,
                Right = right,
                HalfWidth = 0.95f,
                HalfDepth = 0.85f,
                AnimatedTransform = pivot.transform,
                SwingPhaseOffset = phaseOffset
            });
        }

        // ------------------------------------------------------------------
        // Kapılar
        // ------------------------------------------------------------------

        private const float DoorHalf = 1.7f;
        private const float DoorHeight = 4.0f;

        private CorridorDoor BuildCorridorDoor(Transform parent, Vector3 pos, Vector3 forward, int idx)
        {
            Quaternion rot = YawRot(forward);
            Transform frame = new GameObject("PalaceDoor_" + idx).transform;
            frame.SetParent(parent, false);
            frame.position = pos;
            frame.rotation = rot;

            // Bölme duvarı: açıklığın iki yanı ve üstü
            float sideLen = 4.6f - DoorHalf;
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject w = TrainingVisualUtils.CreatePart("Partition", PrimitiveType.Cube, frame,
                    new Vector3(s * (DoorHalf + sideLen * 0.5f), 3.2f, 0f), Vector3.zero, new Vector3(sideLen, 6.4f, 0.5f), _plaster);
                TrainingVisualUtils.CreatePart("PartitionTile", PrimitiveType.Cube, frame,
                    new Vector3(s * (DoorHalf + sideLen * 0.5f), 0.55f, 0f), Vector3.zero, new Vector3(sideLen, 1.1f, 0.54f), _tileBand);
                TrainingVisualUtils.CreatePart("PartitionRed", PrimitiveType.Cube, frame,
                    new Vector3(s * (DoorHalf + sideLen * 0.5f), 2.35f, 0f), Vector3.zero, new Vector3(sideLen, 0.16f, 0.54f), _redBand);
            }
            TrainingVisualUtils.CreatePart("Lintel", PrimitiveType.Cube, frame,
                new Vector3(0f, (DoorHeight + 6.4f) * 0.5f, 0f), Vector3.zero, new Vector3(DoorHalf * 2f, 6.4f - DoorHeight, 0.5f), _plaster);

            // Alacalı sivri kemer çerçeve ve koyu çini alınlık, iki yüzde
            for (int s = -1; s <= 1; s += 2)
            {
                EscapeMeshBuilder ab = new EscapeMeshBuilder(2);
                PointedArch(ab, 0, 1, new Vector3(0f, 0f, s * 0.3f), DoorHalf, DoorHeight, DoorHeight + 1.5f, 0.32f, 0.14f, 8, -1, Quaternion.identity);
                ab.Spawn("DoorArch", frame, _ablaqA, _ablaqB);
                PointedPanel("Tympanum", frame, frame.position + frame.rotation * new Vector3(0f, DoorHeight, s * 0.26f), frame.rotation,
                    DoorHalf, 0.01f, 1.5f, _tileBand);
            }

            // Kanatlar (menteşe açıklığın kenarında)
            Transform leftP = new GameObject("LeftPivot").transform;
            leftP.SetParent(frame, false);
            leftP.localPosition = new Vector3(-DoorHalf, 0f, 0f);
            BuildLeaf(leftP, +1f);
            Transform rightP = new GameObject("RightPivot").transform;
            rightP.SetParent(frame, false);
            rightP.localPosition = new Vector3(DoorHalf, 0f, 0f);
            BuildLeaf(rightP, -1f);

            // Kapının bu yakasında sıcak bir kandil: oyuncuyu çeker
            HangingLampAt(parent, pos - forward * 0.9f + Vector3.up * 0.0f, 4.7f, 2.4f);

            AudioSource src = frame.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 3f;
            src.maxDistance = 40f;

            return new CorridorDoor
            {
                Position = pos,
                AxisForward = forward.normalized,
                LeftPivot = leftP,
                RightPivot = rightP,
                LeftClosed = leftP.rotation,
                RightClosed = rightP.rotation,
                LeftOpenAngle = -96f,
                RightOpenAngle = 96f,
                Source = src
            };
        }

        private void BuildLeaf(Transform pivot, float side)
        {
            float w = DoorHalf - 0.03f;
            EscapeMeshBuilder b = new EscapeMeshBuilder(3);
            b.Box(0, new Vector3(side * w * 0.5f, DoorHeight * 0.5f, 0f), new Vector3(w, DoorHeight - 0.04f, 0.16f));
            for (int i = 0; i < 4; i++)
            {
                b.Box(1, new Vector3(side * w * 0.5f, 0.5f + i * 1.0f, 0f), new Vector3(w, 0.09f, 0.2f));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                b.Prism(2, new Vector3(side * w * 0.5f, 2.05f, s * 0.09f), 0.26f, 0.26f, 0.03f, 8, Quaternion.Euler(90f, 0f, 0f));
                b.Prism(2, new Vector3(side * (w - 0.28f), 1.2f, s * 0.1f), 0.1f, 0.1f, 0.03f, 8, Quaternion.Euler(90f, 0f, 0f));
            }
            b.Spawn("Leaf", pivot, _woodDark, _iron, _brass);
        }

        private void HangingLampAt(Transform parent, Vector3 floorPos, float height, float intensity)
        {
            Transform lamp = new GameObject("DoorLamp").transform;
            lamp.SetParent(parent, false);
            lamp.position = floorPos;
            EscapeMeshBuilder b = new EscapeMeshBuilder(3);
            b.Box(0, new Vector3(0f, (height + 6.0f) * 0.5f + 0.15f, 0f), new Vector3(0.03f, 6.0f - height, 0.03f));
            b.Prism(1, new Vector3(0f, height - 0.2f, 0f), 0.08f, 0.2f, 0.18f, 8, Quaternion.identity);
            b.Prism(2, new Vector3(0f, height - 0.02f, 0f), 0.16f, 0.1f, 0.18f, 8, Quaternion.identity);
            GameObject mesh = b.Spawn("DoorLampMesh", lamp, _iron, _brass, _lampGlass);
            EscapeMaterials.NoShadows(mesh);
            GameObject lg = new GameObject("DoorLampLight");
            lg.transform.SetParent(lamp, false);
            lg.transform.localPosition = new Vector3(0f, height - 0.1f, 0f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.64f, 0.34f);
            l.intensity = intensity;
            l.range = 7.5f;
            l.shadows = LightShadows.None;
            _lamps.Add(new FlickerLamp { Light = l, Base = intensity, Seed = floorPos.x * 2.1f + floorPos.z });
        }

        // ==================================================================
        // Taht salonu (DivanRoom kâbus hali)
        // ==================================================================

        /// <summary>Divan odasının Blender koordinatını (x sağ, y kapıdan tahta, z yukarı) dünyaya çevirir.</summary>
        public Vector3 ThroneB(float x, float y, float z = 0f)
        {
            return _thOrigin + _thRight * (x * _thScale) + _thFwd * (y * _thScale) + Vector3.up * (z * _thScale);
        }

        private void BuildThroneRoom()
        {
            ThroneFromLocation = TryLoadThroneLocation();
            if (!ThroneFromLocation)
            {
                _thOrigin = ThroneEntry;
                _thFwd = Vector3.forward;
                _thRight = Vector3.right;
                _thScale = 1f;
                BuildFallbackThroneHall();
            }

            // Ölçüler (Blender biriminde): iç alan x -7..7, y 0..24; platform basamakları y=18.4'te başlar.
            Vector3 a = ThroneB(-6.3f, 0.45f);
            Vector3 c = ThroneB(6.3f, 17.9f);
            ThroneArea = new WalkRect(a.x, c.x, a.z, c.z);
            SwordPedestalPos = ThroneB(0f, 12f);
            ConfrontStand = ThroneB(0f, 13.4f);
            LungeStart = ThroneB(0f, 2.6f);
            LungeEnd = ThroneB(0f, 11.6f);
            ThroneWaitSpot = ThroneB(0f, 1.3f);

            Transform throne = new GameObject("ThroneNightmareDressing").transform;
            throne.SetParent(_nightRoot, false);
            BuildPedestalAndSword(throne);
            BuildThroneLights(throne);
        }

        private bool TryLoadThroneLocation()
        {
            Transform holder = new GameObject("ThroneRoom_" + ThroneLocationName).transform;
            holder.SetParent(_nightRoot, false);
            LoadedLocation loc = LocationLoader.Load(ThroneLocationName, holder);
            if (loc == null || loc.Root == null)
            {
                Destroy(holder.gameObject);
                return false;
            }

            Transform spawn = loc.Marker("PlayerSpawn");
            Transform kneel = loc.Marker("KneelPoint");
            if (spawn == null || kneel == null)
            {
                Destroy(holder.gameObject);
                return false;
            }

            Vector3 axis = kneel.position - spawn.position;
            axis.y = 0f;
            if (axis.sqrMagnitude < 1f)
            {
                Destroy(holder.gameObject);
                return false;
            }

            // Salonu +Z'ye çevir, kapısını üçüncü kanadın sonuna (ThroneEntry) oturt
            float yaw = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg;
            holder.rotation = Quaternion.Euler(0f, -yaw, 0f) * holder.rotation;

            axis = kneel.position - spawn.position;
            axis.y = 0f;
            _thScale = axis.magnitude / 16.2f;                 // Blender'da spawn y=1.4, diz çökme y=17.6
            _thFwd = axis.normalized;
            _thRight = Vector3.Cross(Vector3.up, _thFwd);
            Transform g1 = loc.Marker("NPC_Guard_01");
            Transform g2 = loc.Marker("NPC_Guard_02");
            if (g1 != null && g2 != null && Vector3.Dot(g2.position - g1.position, _thRight) < 0f) _thRight = -_thRight;
            Vector3 origin = spawn.position - _thFwd * (1.4f * _thScale);
            holder.position += ThroneEntry - origin;
            _thOrigin = ThroneEntry;

            // Kapının dışındaki kör giriş holü kâbusta yok: üçüncü kanat doğrudan kapıya açılır
            Transform vest = loc.Find("Vestibule");
            if (vest != null) vest.gameObject.SetActive(false);

            CorruptMaterials(loc.Root);

            // Gerçek kapı kanatları kâbusun son kapısı olur (içe açılır; başta kapalı)
            Transform dl = loc.Find("Door_L");
            Transform dr = loc.Find("Door_R");
            CorridorDoor door = new CorridorDoor
            {
                Position = ThroneB(0f, -0.3f),
                AxisForward = _thFwd,
                LeftPivot = dl,
                RightPivot = dr
            };
            Vector3 doorCenter = ThroneB(0f, 0.12f);
            SetupLocationLeaf(dl, doorCenter, out door.LeftClosed, out door.LeftOpenAngle);
            SetupLocationLeaf(dr, doorCenter, out door.RightClosed, out door.RightOpenAngle);
            AudioSource src = new GameObject("ThroneDoorAudio").AddComponent<AudioSource>();
            src.transform.SetParent(holder, false);
            src.transform.position = doorCenter + Vector3.up * 2f;
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 3f;
            src.maxDistance = 40f;
            door.Source = src;
            Doors.Add(door);

            HangingLampAt(_nightRoot, ThroneB(0f, -1.3f), 4.9f, 2.6f);
            return true;
        }

        private static void SetupLocationLeaf(Transform leaf, Vector3 doorCenter, out Quaternion closed, out float openAngle)
        {
            closed = Quaternion.identity;
            openAngle = 0f;
            if (leaf == null) return;
            Vector3 hinge = leaf.position;
            Renderer r = leaf.GetComponent<Renderer>();
            if (r == null) r = leaf.GetComponentInChildren<Renderer>();
            Vector3 cur = (r != null ? r.bounds.center : leaf.position) - hinge;
            Vector3 want = doorCenter - hinge;
            cur.y = 0f;
            want.y = 0f;
            float close = (cur.sqrMagnitude > 0.0001f && want.sqrMagnitude > 0.0001f) ? Vector3.SignedAngle(cur, want, Vector3.up) : 0f;
            Quaternion open = leaf.rotation;
            closed = Quaternion.AngleAxis(close, Vector3.up) * open;
            openAngle = -close;
            leaf.rotation = closed;
        }

        /// <summary>Divan odasını kâbusa çevirir: renkler soluk ve koyu, mora çalar; pencere ve mum parıltıları neredeyse söner.</summary>
        private static void CorruptMaterials(GameObject root)
        {
            Color tint = new Color(0.78f, 0.74f, 0.95f);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null) continue;
                    string n = m.name.ToLowerInvariant();
                    string prop = m.HasProperty("_BaseColor") ? "_BaseColor" : (m.HasProperty("_Color") ? "_Color" : null);
                    if (prop != null)
                    {
                        Color c = m.GetColor(prop);
                        float g = c.grayscale;
                        Color d = Color.Lerp(c, new Color(g, g, g, c.a), 0.4f);
                        d = new Color(d.r * tint.r, d.g * tint.g, d.b * tint.b, c.a) * 0.5f;
                        d.a = c.a;
                        m.SetColor(prop, d);
                    }
                    if (m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION"))
                    {
                        Color e = m.GetColor("_EmissionColor");
                        if (n.Contains("window")) e = new Color(0.05f, 0.07f, 0.16f);
                        else if (n.Contains("candle")) e = new Color(0.35f, 0.12f, 0.05f);
                        else e *= 0.15f;
                        m.SetColor("_EmissionColor", e);
                    }
                }
            }
        }

        private void BuildFallbackThroneHall()
        {
            Transform hall = new GameObject("ThroneHall_Fallback").transform;
            hall.SetParent(_nightRoot, false);
            Quaternion rot = YawRot(_thFwd);

            GameObject floor = Box("HallFloor", hall, ThroneB(0f, 12f, -0.15f), new Vector3(15.2f, 0.3f, 25.2f), _stone);
            floor.transform.rotation = rot;
            Box("HallCeil", hall, ThroneB(0f, 12f, 8.2f), new Vector3(15.2f, 0.4f, 25.2f), _ceiling).transform.rotation = rot;
            Box("HallWallW", hall, ThroneB(-7.3f, 12f, 4.2f), new Vector3(0.6f, 8.4f, 25.2f), _plaster).transform.rotation = rot;
            Box("HallWallE", hall, ThroneB(7.3f, 12f, 4.2f), new Vector3(0.6f, 8.4f, 25.2f), _plaster).transform.rotation = rot;
            Box("HallWallN", hall, ThroneB(0f, 24.3f, 4.2f), new Vector3(15.2f, 8.4f, 0.6f), _plaster).transform.rotation = rot;
            for (int s = -1; s <= 1; s += 2)
            {
                Box("HallFront", hall, ThroneB(s * 4.3f, -0.3f, 4.2f), new Vector3(5.4f, 8.4f, 0.6f), _plaster).transform.rotation = rot;
            }
            Box("HallLintel", hall, ThroneB(0f, -0.3f, 6.3f), new Vector3(3.2f, 4.2f, 0.6f), _plaster).transform.rotation = rot;
            Box("HallCarpet", hall, ThroneB(0f, 9f, 0.015f), new Vector3(3f, 0.03f, 17f), _carpet).transform.rotation = rot;

            // sütun sıraları
            EscapeMeshBuilder cols = new EscapeMeshBuilder(2);
            float[] ys = { 4f, 8f, 12f, 16f };
            foreach (float y in ys)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 p = ThroneB(s * 4f, y) - _thOrigin;
                    cols.Prism(0, p, 0.45f, 0.4f, 6.4f, 8, Quaternion.identity);
                    cols.Box(1, p + Vector3.up * 6.6f, new Vector3(1.1f, 0.4f, 1.1f));
                }
            }
            GameObject colGo = cols.Spawn("Columns", hall, _ablaqA, _ablaqB);
            colGo.transform.position = _thOrigin;

            // platform + boş taht + arkasında büyük sivri kemer
            Box("Platform", hall, ThroneB(0f, 21.2f, 0.4f), new Vector3(9f, 0.8f, 5.6f), _stone).transform.rotation = rot;
            Box("ThroneSeat", hall, ThroneB(0f, 22.5f, 1.3f), new Vector3(2f, 1f, 1.4f), _woodDark).transform.rotation = rot;
            Box("ThroneBack", hall, ThroneB(0f, 23.2f, 2.4f), new Vector3(2.2f, 2.4f, 0.3f), _gold).transform.rotation = rot;
            EscapeMeshBuilder big = new EscapeMeshBuilder(2);
            PointedArch(big, 0, 1, Vector3.zero, 2.6f, 4.2f, 7.4f, 0.45f, 0.4f, 12, -1, Quaternion.identity);
            GameObject bigGo = big.Spawn("ThroneArch", hall, _gold, _ablaqB);
            bigGo.transform.position = ThroneB(0f, 23.9f);
            bigGo.transform.rotation = rot;

            // son kapı
            Transform frame = new GameObject("ThroneDoor_Fallback").transform;
            frame.SetParent(hall, false);
            frame.position = ThroneB(0f, -0.3f);
            frame.rotation = rot;
            Transform lp = new GameObject("LeftPivot").transform;
            lp.SetParent(frame, false);
            lp.localPosition = new Vector3(-1.6f, 0f, 0f);
            BuildLeaf(lp, +1f);
            lp.localScale = new Vector3(1.6f / DoorHalf, 1.05f, 1f);
            Transform rp = new GameObject("RightPivot").transform;
            rp.SetParent(frame, false);
            rp.localPosition = new Vector3(1.6f, 0f, 0f);
            BuildLeaf(rp, -1f);
            rp.localScale = new Vector3(1.6f / DoorHalf, 1.05f, 1f);
            AudioSource src = frame.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 3f;
            src.maxDistance = 40f;
            Doors.Add(new CorridorDoor
            {
                Position = ThroneB(0f, -0.3f),
                AxisForward = _thFwd,
                LeftPivot = lp,
                RightPivot = rp,
                LeftClosed = lp.rotation,
                RightClosed = rp.rotation,
                LeftOpenAngle = -92f,
                RightOpenAngle = 92f,
                Source = src
            });
            HangingLampAt(_nightRoot, ThroneB(0f, -1.3f), 4.9f, 2.6f);
        }

        private void BuildPedestalAndSword(Transform parent)
        {
            // Sekizgen taş kürsü, üstüne serilmiş solmuş yeşil örtü (ilk abinin kaftan rengi)
            EscapeMeshBuilder p = new EscapeMeshBuilder(3);
            p.Prism(0, Vector3.zero, 0.62f, 0.55f, 0.12f, 8, Quaternion.identity, 22.5f);
            p.Prism(0, new Vector3(0f, 0.12f, 0f), 0.42f, 0.36f, 0.78f, 8, Quaternion.identity, 22.5f);
            p.Prism(0, new Vector3(0f, 0.9f, 0f), 0.5f, 0.55f, 0.12f, 8, Quaternion.identity, 22.5f);
            p.Prism(1, new Vector3(0f, 1.02f, 0f), 0.6f, 0.5f, 0.04f, 8, Quaternion.identity, 22.5f);
            p.Box(1, new Vector3(0.5f, 0.75f, 0f), new Vector3(0.04f, 0.55f, 0.7f), Quaternion.Euler(0f, 0f, -8f));
            p.Box(1, new Vector3(-0.5f, 0.7f, 0f), new Vector3(0.04f, 0.65f, 0.6f), Quaternion.Euler(0f, 0f, 8f));
            p.Box(2, new Vector3(0f, 1.065f, 0f), new Vector3(0.16f, 0.05f, 0.16f), Quaternion.identity);
            GameObject ped = p.Spawn("SwordPedestal", parent, _ablaqA, EscapeMaterials.Lit(new Color(0.12f, 0.2f, 0.13f), 0.05f), _iron);
            ped.transform.position = SwordPedestalPos;
            ped.transform.rotation = YawRot(_thFwd);

            // Taşa saplanmış kılıç: kabzası yukarıda
            GameObject swordObj = new GameObject("EldestBrotherSword");
            swordObj.transform.SetParent(parent, false);
            swordObj.transform.position = SwordPedestalPos + Vector3.up * 1.92f;
            swordObj.transform.rotation = YawRot(_thFwd) * Quaternion.Euler(180f, 90f, 4f);
            BuildKilic(swordObj.transform, 1.15f);
            PedestalSwordObject = swordObj;

            GameObject lg = new GameObject("SwordGleam");
            lg.transform.SetParent(parent, false);
            lg.transform.position = SwordPedestalPos + Vector3.up * 1.6f + _thFwd * 0.3f;
            _swordLight = lg.AddComponent<Light>();
            _swordLight.type = LightType.Point;
            _swordLight.color = new Color(0.72f, 0.82f, 1f);
            _swordLight.intensity = _swordLightBase;
            _swordLight.range = 3.2f;
            _swordLight.shadows = LightShadows.None;
        }

        private void BuildThroneLights(Transform parent)
        {
            // Kubbeden kürsüye düşen tek sıcak ışık sütunu (gölgeli)
            GameObject shaft = new GameObject("DomeShaft");
            shaft.transform.SetParent(parent, false);
            shaft.transform.position = ThroneB(0f, 12f, 10.5f);
            shaft.transform.rotation = Quaternion.LookRotation(Vector3.down, _thFwd);
            Light s = shaft.AddComponent<Light>();
            s.type = LightType.Spot;
            s.color = new Color(1f, 0.78f, 0.52f);
            s.intensity = 9f;
            s.range = 15f;
            s.spotAngle = 26f;
            s.innerSpotAngle = 12f;
            s.shadows = LightShadows.Soft;

            // Tahtın önünde sönmeye yüz tutmuş iki buhurdan kızıllığı, yanlarda soğuk pencere sızıntısı
            AddPoint(parent, "ThroneEmberL", ThroneB(-2.4f, 18.6f, 1.0f), new Color(0.9f, 0.25f, 0.12f), 1.0f, 4.5f);
            AddPoint(parent, "ThroneEmberR", ThroneB(2.4f, 18.6f, 1.0f), new Color(0.9f, 0.25f, 0.12f), 1.0f, 4.5f);
            AddPoint(parent, "ColdSpillW", ThroneB(-5.6f, 9f, 5.5f), new Color(0.4f, 0.45f, 0.9f), 1.1f, 9f);
            AddPoint(parent, "ColdSpillE", ThroneB(5.6f, 15f, 5.5f), new Color(0.4f, 0.45f, 0.9f), 1.1f, 9f);
        }

        private static void AddPoint(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        /// <summary>Hafif kavisli Osmanlı kılıcı (low-poly). Yerel +Y: kabzadan uca. Kabza başı yerel orijinde.</summary>
        private static void BuildKilic(Transform parent, float scale)
        {
            Material blade = EscapeMaterials.Lit(new Color(0.74f, 0.77f, 0.82f), 0.85f, 0.9f);
            Material guard = EscapeMaterials.Lit(new Color(0.62f, 0.48f, 0.2f), 0.6f, 0.8f);
            Material grip = EscapeMaterials.Lit(new Color(0.12f, 0.08f, 0.06f), 0.2f);
            EscapeMeshBuilder b = new EscapeMeshBuilder(3);
            const int segs = 8;
            float len = 0.84f;
            Vector3 prev = new Vector3(0f, 0.16f, 0f);
            for (int i = 1; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 p = new Vector3(0f, 0.16f + len * t, -0.07f * t * t);
                float w = Mathf.Lerp(0.042f, 0.03f, t);
                Vector3 d = p - prev;
                Quaternion r = Quaternion.FromToRotation(Vector3.up, d.normalized);
                if (i < segs) b.Box(0, (p + prev) * 0.5f, new Vector3(0.011f, d.magnitude + 0.004f, w), r);
                else b.Prism(0, prev, 0.024f, 0f, d.magnitude + 0.02f, 4, r, 45f, 0.35f);
                prev = p;
            }
            b.Box(1, new Vector3(0f, 0.15f, 0f), new Vector3(0.05f, 0.025f, 0.2f), Quaternion.identity);
            b.Box(1, new Vector3(0f, 0.13f, 0.11f), new Vector3(0.03f, 0.05f, 0.03f), Quaternion.Euler(30f, 0f, 0f));
            b.Box(1, new Vector3(0f, 0.13f, -0.11f), new Vector3(0.03f, 0.05f, 0.03f), Quaternion.Euler(-30f, 0f, 0f));
            b.Prism(2, new Vector3(0f, 0.02f, 0f), 0.02f, 0.017f, 0.12f, 6, Quaternion.identity);
            b.Octa(1, new Vector3(0f, 0.01f, 0.01f), new Vector3(0.026f, 0.02f, 0.03f));
            GameObject go = b.Spawn("Kilic", parent, blade, guard, grip);
            go.transform.localScale = Vector3.one * scale;
            go.transform.localPosition = Vector3.zero;
        }

        public void AttachFirstPersonSword(Transform cameraTransform)
        {
            if (FirstPersonSwordPivot != null)
            {
                FirstPersonSwordPivot.gameObject.SetActive(true);
                return;
            }

            GameObject pivot = new GameObject("FP_BrotherSword");
            pivot.transform.SetParent(cameraTransform, false);
            pivot.transform.localPosition = SwordRestPos;
            pivot.transform.localRotation = Quaternion.Euler(SwordRestEuler);
            FirstPersonSwordPivot = pivot.transform;
            BuildKilic(pivot.transform, 1f);
            foreach (Renderer r in pivot.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject sp = new GameObject("ParrySpark");
            sp.transform.SetParent(pivot.transform, false);
            sp.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            _sparkLight = sp.AddComponent<Light>();
            _sparkLight.type = LightType.Point;
            _sparkLight.color = new Color(1f, 0.85f, 0.6f);
            _sparkLight.intensity = 0f;
            _sparkLight.range = 5f;
            _sparkLight.shadows = LightShadows.None;
        }

        private static readonly Vector3 SwordRestPos = new Vector3(0.36f, -0.36f, 0.62f);
        private static readonly Vector3 SwordRestEuler = new Vector3(-28f, -12f, 22f);
        private static readonly Vector3 SwordGuardPos = new Vector3(0.05f, -0.12f, 0.6f);
        private static readonly Vector3 SwordGuardEuler = new Vector3(-8f, -8f, 78f);

        /// <summary>Boşa savurma (erken basış).</summary>
        public void TriggerSwordSlashVisual()
        {
            _swordSwingTimer = 0.32f;
        }

        /// <summary>Karşılama: kılıç yatay kalkar, çelik çeliğe kıvılcım.</summary>
        public void TriggerSwordParryVisual()
        {
            _swordParryTimer = 0.55f;
            if (_sparkLight != null) _sparkLight.intensity = 9f;
        }

        /// <summary>Kılıcın ışığı bir an parlar (kâbusun dağılışı).</summary>
        public void FlareSword(float amount)
        {
            _swordFlare = Mathf.Max(_swordFlare, amount);
        }

        public void ResetDoorsAndSword()
        {
            for (int i = 0; i < Doors.Count; i++)
            {
                CorridorDoor d = Doors[i];
                d.IsOpen = false;
                d.OpenBlend = 0f;
                d.Kick = 0f;
                d.MonsterSide = -1f;
                if (d.LeftPivot != null) d.LeftPivot.rotation = d.LeftClosed;
                if (d.RightPivot != null) d.RightPivot.rotation = d.RightClosed;
            }
            if (PedestalSwordObject != null) PedestalSwordObject.SetActive(true);
            if (FirstPersonSwordPivot != null) FirstPersonSwordPivot.gameObject.SetActive(false);
            if (Monster != null)
            {
                Monster.gameObject.SetActive(true);
                Monster.transform.localScale = Vector3.one;
            }
        }

        // ==================================================================
        // Yürünebilir alanlar (manager birleşimine kilitler)
        // ==================================================================

        private void BuildCorridorAreas()
        {
            CorridorAreas.Clear();
            const float h = 1.35f; // kapı açıklığı yarı genişliği (oyuncu için, pay bırakılmış)
            // Kanat 1 (kapı 1: z=33.5)
            CorridorAreas.Add(new WalkRect(-3.2f, 3.2f, -2.0f, 32.93f));
            CorridorAreas.Add(new WalkRect(-h, h, 32.9f, 34.1f));
            CorridorAreas.Add(new WalkRect(-3.2f, 3.2f, 34.07f, 39.2f));
            // Kanat 2 (kapı 2: x=33.5)
            CorridorAreas.Add(new WalkRect(-3.2f, 32.93f, 32.8f, 39.2f));
            CorridorAreas.Add(new WalkRect(32.9f, 34.1f, 36f - h, 36f + h));
            CorridorAreas.Add(new WalkRect(34.07f, 41.2f, 32.8f, 39.2f));
            // Kanat 3 → taht kapısı
            Vector3 wallOuter = ThroneB(0f, -0.6f);
            Vector3 inner = ThroneB(0f, 0.45f);
            CorridorAreas.Add(new WalkRect(34.8f, 41.2f, 32.8f, wallOuter.z - 0.35f));
            Vector3 dA = ThroneB(-1.25f, -1.0f);
            Vector3 dB = ThroneB(1.25f, 0.6f);
            CorridorAreas.Add(new WalkRect(dA.x, dB.x, dA.z, dB.z));
            CorridorAreas.Add(new WalkRect(ThroneArea.MinX, ThroneArea.MaxX, inner.z, ThroneArea.MaxZ));
        }

        // ==================================================================
        // Yaratık
        // ==================================================================

        private void BuildMonster()
        {
            Monster = NightmareEscapeSultan.Create(_root);
            Monster.transform.position = new Vector3(0f, 0f, -8f);
        }

        // ==================================================================
        // Sabah odası (PrinceRoom)
        // ==================================================================

        private void BuildMorningRoom()
        {
            _morningRoot = new GameObject("Morning").transform;
            _morningRoot.SetParent(_root, false);
            _morningRoot.position = MorningOrigin;

            MorningFromLocation = TryLoadMorningLocation();
            if (!MorningFromLocation) BuildFallbackMorningRoom();
            BuildCityView();
            _morningRoot.gameObject.SetActive(false);
        }

        private bool TryLoadMorningLocation()
        {
            LoadedLocation loc = LocationLoader.Load(MorningLocationName, _morningRoot);
            if (loc == null || loc.Root == null) return false;
            Transform spawn = loc.Marker("PlayerSpawn");
            Transform bed = loc.Marker("Bed");
            if (spawn == null || bed == null)
            {
                Destroy(loc.Root);
                return false;
            }

            Vector3 sp = Ground(spawn.position);
            MorningBedEye = bed.position;
            Vector3 approach = Ground(loc.MarkerPosition("BedApproach", sp + (Ground(MorningBedEye) - sp) * 0.7f));
            MorningBedLook = loc.MarkerPosition("BedLook", MorningBedEye + Vector3.up * 1f);
            Vector3 moonEast = loc.MarkerPosition("Moon_East", approach + Vector3.up * 2.2f);
            MorningWindow = moonEast - Vector3.up * 0.55f;
            MorningStand = approach;
            MorningCenter = (approach + sp) * 0.5f;
            Vector3 inward = Ground(MorningCenter) - Ground(MorningWindow);
            MorningInward = inward.sqrMagnitude > 0.001f ? inward.normalized : Vector3.back;
            MorningRadius = Mathf.Max(3.2f, Vector3.Distance(Ground(MorningCenter), Ground(MorningWindow)) + 0.2f);

            // Oyuncaklar çarpışma yoklamasına takılmasın
            DisableColliders(loc.Find("ToyHorse"));
            DisableColliders(loc.Find("WoodenSword"));

            // Pencereden sabah ışığı: içeri düşen sıcak spot + odanın içinde yumuşak dolgu
            GameObject sun = new GameObject("MorningWindowLight");
            sun.transform.SetParent(_morningRoot, false);
            sun.transform.position = moonEast + MorningInward * 0.2f;
            Vector3 floorTarget = Ground(MorningWindow) + MorningInward * 2.4f;
            sun.transform.rotation = Quaternion.LookRotation((floorTarget - sun.transform.position).normalized, Vector3.up);
            Light l = sun.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.9f, 0.74f);
            l.intensity = 4.2f;
            l.range = 9f;
            l.spotAngle = 78f;
            l.shadows = LightShadows.Soft;
            AddPoint(_morningRoot, "MorningFill", MorningCenter + Vector3.up * 2.4f, new Color(1f, 0.93f, 0.82f), 0.8f, 7f);
            return true;
        }

        private static void DisableColliders(Transform t)
        {
            if (t == null) return;
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        }

        private static Vector3 Ground(Vector3 p)
        {
            p.y = 0f;
            return p;
        }

        private void BuildFallbackMorningRoom()
        {
            Transform room = new GameObject("MorningRoom_Fallback").transform;
            room.SetParent(_morningRoot, false);
            Vector3 o = MorningOrigin;
            Material floor = EscapeMaterials.Lit(new Color(0.46f, 0.32f, 0.2f), 0.22f);
            Material plaster = EscapeMaterials.Lit(new Color(0.86f, 0.8f, 0.68f), 0.08f);
            Material quilt = EscapeMaterials.Lit(new Color(0.58f, 0.16f, 0.14f), 0.05f);
            Material cream = EscapeMaterials.Lit(new Color(0.9f, 0.86f, 0.76f), 0.05f);
            Material tile = EscapeMaterials.Lit(new Color(0.16f, 0.5f, 0.52f), 0.5f);

            Box("Floor", room, new Vector3(0f, -0.15f, 0f), new Vector3(9f, 0.3f, 9f), floor);
            Box("Ceil", room, new Vector3(0f, 3.6f, 0f), new Vector3(9f, 0.3f, 9f), plaster);
            Box("WallS", room, new Vector3(0f, 1.8f, -4.4f), new Vector3(9f, 3.6f, 0.3f), plaster);
            Box("WallW", room, new Vector3(-4.4f, 1.8f, 0f), new Vector3(0.3f, 3.6f, 9f), plaster);
            Box("WallE", room, new Vector3(4.4f, 1.8f, 0f), new Vector3(0.3f, 3.6f, 9f), plaster);
            Box("WallN_L", room, new Vector3(-2.9f, 1.8f, 4.4f), new Vector3(3.2f, 3.6f, 0.3f), plaster);
            Box("WallN_R", room, new Vector3(2.9f, 1.8f, 4.4f), new Vector3(3.2f, 3.6f, 0.3f), plaster);
            Box("WallN_Sill", room, new Vector3(0f, 0.5f, 4.4f), new Vector3(2.6f, 1f, 0.3f), plaster);
            Box("WallN_Top", room, new Vector3(0f, 3.1f, 4.4f), new Vector3(2.6f, 1f, 0.3f), plaster);
            Box("TileBand", room, new Vector3(0f, 1.0f, -4.24f), new Vector3(8.6f, 0.2f, 0.03f), tile);
            Box("BedBase", room, new Vector3(-2.6f, 0.15f, -2.2f), new Vector3(2.2f, 0.3f, 2.6f), floor);
            Box("Mattress", room, new Vector3(-2.6f, 0.38f, -2.2f), new Vector3(2.0f, 0.16f, 2.4f), cream);
            Box("Yorgan", room, new Vector3(-2.6f, 0.5f, -1.9f), new Vector3(2.05f, 0.08f, 1.7f), quilt);

            MorningBedEye = o + new Vector3(-2.6f, 0.75f, -3.0f);
            MorningBedLook = o + new Vector3(-2.2f, 2.6f, -1.2f);
            MorningStand = o + new Vector3(-1.0f, 0f, -1.0f);
            MorningWindow = o + new Vector3(0f, 1.8f, 4.4f);
            MorningCenter = o;
            MorningInward = Vector3.back;
            MorningRadius = 4.0f;

            GameObject sun = new GameObject("MorningWindowLight");
            sun.transform.SetParent(room, false);
            sun.transform.position = o + new Vector3(0f, 2.6f, 4.0f);
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -0.6f, -1f).normalized, Vector3.up);
            Light l = sun.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.9f, 0.74f);
            l.intensity = 4.2f;
            l.range = 10f;
            l.spotAngle = 80f;
            l.shadows = LightShadows.Soft;
            AddPoint(room, "MorningFill", o + new Vector3(0f, 2.4f, 0f), new Color(1f, 0.93f, 0.82f), 0.8f, 7f);
        }

        /// <summary>Pencerenin ardında uzak şehir: kubbeler, minareler, kiremit damlar (sabah güneşinde).</summary>
        private void BuildCityView()
        {
            Transform city = new GameObject("CityView").transform;
            city.SetParent(_morningRoot, false);
            Vector3 outward = -MorningInward;
            Vector3 side = Vector3.Cross(Vector3.up, outward).normalized;
            Vector3 basePos = Ground(MorningWindow) + outward * 26f + Vector3.down * 5f;

            Material stone = EscapeMaterials.Lit(new Color(0.78f, 0.72f, 0.62f), 0.12f);
            Material roof = EscapeMaterials.Lit(new Color(0.66f, 0.33f, 0.22f), 0.15f);
            Material lead = EscapeMaterials.Lit(new Color(0.5f, 0.55f, 0.6f), 0.4f, 0.3f);
            Material green = EscapeMaterials.Lit(new Color(0.3f, 0.42f, 0.27f), 0.08f);

            EscapeMeshBuilder b = new EscapeMeshBuilder(4);
            Quaternion rot = Quaternion.LookRotation(outward, Vector3.up);
            Vector3 L(Vector3 v) => rot * v;
            b.Box(3, L(new Vector3(0f, -0.5f, 30f)), new Vector3(140f, 1f, 80f), rot);
            System.Random rng = new System.Random(505);
            for (int i = 0; i < 46; i++)
            {
                float x = ((float)rng.NextDouble() * 2f - 1f) * 45f;
                float z = (float)rng.NextDouble() * 55f;
                float h = 2.5f + (float)rng.NextDouble() * 4f;
                float w = 2.4f + (float)rng.NextDouble() * 3f;
                Vector3 c = L(new Vector3(x, h * 0.5f, z));
                Quaternion r = rot * Quaternion.Euler(0f, (float)rng.NextDouble() * 20f - 10f, 0f);
                b.Box(0, c, new Vector3(w, h, w), r);
                b.Prism(1, c + Vector3.up * h * 0.5f, w * 0.75f, 0.05f, 1.1f, 4, r, 45f);
            }
            // büyük cami: kubbe + yarım kubbeler + iki minare
            Vector3 m = L(new Vector3(6f, 0f, 34f));
            b.Box(0, m + Vector3.up * 4f, new Vector3(14f, 8f, 14f), rot);
            b.Prism(2, m + Vector3.up * 8f, 6.4f, 0.4f, 6.5f, 12, rot);
            b.Prism(2, m + Vector3.up * 8f + L(new Vector3(0f, 0f, -6f)), 3.6f, 0.2f, 3.4f, 10, rot);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 mp = m + L(new Vector3(s * 9f, 0f, -6f));
                b.Prism(0, mp, 0.8f, 0.65f, 20f, 8, rot);
                b.Prism(0, mp + Vector3.up * 15f, 1.1f, 1.1f, 0.4f, 8, rot);
                b.Prism(2, mp + Vector3.up * 20f, 0.7f, 0f, 3.2f, 8, rot);
            }
            // daha uzakta ikinci kubbe
            Vector3 m2 = L(new Vector3(-24f, 0f, 48f));
            b.Box(0, m2 + Vector3.up * 3f, new Vector3(10f, 6f, 10f), rot);
            b.Prism(2, m2 + Vector3.up * 6f, 4.6f, 0.3f, 4.6f, 12, rot);
            b.Prism(0, m2 + L(new Vector3(6f, 0f, -4f)), 0.6f, 0.5f, 15f, 8, rot);
            b.Prism(2, m2 + L(new Vector3(6f, 15f, -4f)), 0.55f, 0f, 2.4f, 8, rot);
            GameObject go = b.Spawn("City", city, stone, roof, lead, green);
            go.transform.position = basePos;
        }

        /// <summary>Kâbus dünyası ile sabah odası arasında geçiş.</summary>
        public void SetMorningActive(bool morning)
        {
            if (_nightRoot != null) _nightRoot.gameObject.SetActive(!morning);
            if (_morningRoot != null) _morningRoot.gameObject.SetActive(morning);
            if (Monster != null && morning) Monster.gameObject.SetActive(false);
        }

        // ==================================================================
        // Toz ve kül
        // ==================================================================

        private const int FleckCount = 70;
        private const int PuffCount = 14;

        private void BuildDustPool()
        {
            Transform pool = new GameObject("DustPool").transform;
            pool.SetParent(_root, false);
            Material dust = EscapeMaterials.Lit(new Color(0.32f, 0.29f, 0.3f), 0.05f);
            EscapeMeshBuilder fb = new EscapeMeshBuilder(1);
            fb.Octa(0, Vector3.zero, new Vector3(0.5f, 0.35f, 0.45f));
            Mesh fleckMesh = fb.Build("DustFleck");
            for (int i = 0; i < FleckCount; i++)
            {
                GameObject go = new GameObject("Fleck");
                go.transform.SetParent(pool, false);
                go.AddComponent<MeshFilter>().sharedMesh = fleckMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = dust;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                _flecks.Add(new Fleck { T = go.transform, Age = -1f });
            }
            for (int i = 0; i < PuffCount; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "Puff";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(pool, false);
                Material m = EscapeMaterials.Soft(new Color(0.5f, 0.46f, 0.48f, 0f));
                go.GetComponent<Renderer>().sharedMaterial = m;
                EscapeMaterials.NoShadows(go);
                go.SetActive(false);
                _flecks.Add(new Fleck { T = go.transform, Age = -1f, Puff = true, Mat = m });
            }
        }

        /// <summary>Tavandan toz dökülür (yaratığın ağır adımı yakında).</summary>
        public void DropDust(Vector3 around, float amount)
        {
            int n = Mathf.RoundToInt(Mathf.Lerp(4f, 14f, Mathf.Clamp01(amount)));
            for (int i = 0; i < n; i++)
            {
                Vector2 r = Random.insideUnitCircle * 1.8f;
                SpawnFleck(new Vector3(around.x + r.x, 5.9f, around.z + r.y),
                    new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(-1.2f, -0.2f), Random.Range(-0.15f, 0.15f)),
                    Random.Range(0.025f, 0.06f), 3.5f, false);
            }
            Vector2 pr = Random.insideUnitCircle * 1.2f;
            SpawnPuff(new Vector3(around.x + pr.x, 5.6f, around.z + pr.y), new Vector3(0f, -0.35f, 0f), 1.6f, 3.2f,
                new Color(0.42f, 0.39f, 0.42f, 0.35f * Mathf.Clamp01(amount + 0.3f)));
        }

        /// <summary>Yaratık kül olup dağılır: kırıntılar yükselir, koyu lekeler genişler.</summary>
        public void BurstAsh(Vector3 center)
        {
            for (int i = 0; i < 40; i++)
            {
                Vector3 p = center + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.3f, 3.6f), Random.Range(-0.6f, 0.6f));
                Vector3 v = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.4f, 1.6f), Random.Range(-0.8f, 0.8f));
                SpawnFleck(p, v, Random.Range(0.04f, 0.09f), Random.Range(1.6f, 2.8f), true);
            }
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = center + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.8f, 3.2f), Random.Range(-0.5f, 0.5f));
                SpawnPuff(p, new Vector3(Random.Range(-0.3f, 0.3f), 0.5f, Random.Range(-0.3f, 0.3f)), 2.4f, 2.2f,
                    new Color(0.02f, 0.01f, 0.03f, 0.6f));
            }
        }

        private void SpawnFleck(Vector3 pos, Vector3 vel, float size, float life, bool floaty)
        {
            for (int k = 0; k < FleckCount; k++)
            {
                _nextFleck = (_nextFleck + 1) % FleckCount;
                Fleck f = _flecks[_nextFleck];
                if (f.Age >= 0f && k < FleckCount - 1) continue;
                f.Age = 0f;
                f.Life = life;
                f.Velocity = vel;
                f.Size = size;
                f.Color = floaty ? Color.black : Color.white; // floaty: kül (yerçekimsiz)
                f.T.position = pos;
                f.T.localScale = Vector3.one * size;
                f.T.rotation = Random.rotation;
                f.T.gameObject.SetActive(true);
                return;
            }
        }

        private void SpawnPuff(Vector3 pos, Vector3 vel, float size, float life, Color color)
        {
            _nextPuff = (_nextPuff + 1) % PuffCount;
            Fleck f = _flecks[FleckCount + _nextPuff];
            f.Age = 0f;
            f.Life = life;
            f.Velocity = vel;
            f.Size = size;
            f.Color = color;
            f.T.position = pos;
            f.T.gameObject.SetActive(true);
        }

        private void UpdateDust(float dt)
        {
            Camera cam = Camera.main;
            for (int i = 0; i < _flecks.Count; i++)
            {
                Fleck f = _flecks[i];
                if (f.Age < 0f) continue;
                f.Age += dt;
                float u = f.Age / f.Life;
                if (u >= 1f)
                {
                    f.Age = -1f;
                    f.T.gameObject.SetActive(false);
                    continue;
                }
                if (f.Puff)
                {
                    f.T.position += f.Velocity * dt;
                    float s = f.Size * (0.4f + 0.6f * Mathf.Sqrt(u));
                    f.T.localScale = new Vector3(s, s, s);
                    if (cam != null) f.T.rotation = Quaternion.LookRotation(f.T.position - cam.transform.position, Vector3.up);
                    Color c = f.Color;
                    c.a = f.Color.a * Mathf.Sin(u * Mathf.PI);
                    if (f.Mat != null) f.Mat.SetColor("_BaseColor", c);
                }
                else
                {
                    bool ash = f.Color == Color.black;
                    if (!ash) f.Velocity += Vector3.down * 5.5f * dt;
                    else f.Velocity *= 1f - dt * 0.8f;
                    Vector3 p = f.T.position + f.Velocity * dt;
                    if (!ash && p.y <= 0.02f)
                    {
                        p.y = 0.02f;
                        f.Velocity = Vector3.zero;
                        if (u < 0.7f) f.Age = f.Life * 0.7f;
                    }
                    f.T.position = p;
                    f.T.Rotate(Vector3.up, 120f * dt, Space.World);
                    float shrink = ash ? (1f - u) : (u > 0.75f ? (1f - u) / 0.25f : 1f);
                    f.T.localScale = Vector3.one * f.Size * shrink;
                }
            }
        }

        // ==================================================================
        // Güncelleme: kapılar, avizeler, kandiller, yan kapılar, kılıç
        // ==================================================================

        private void Update()
        {
            float dt = Time.deltaTime;
            Vector3 monsterPos = Monster != null && Monster.gameObject.activeInHierarchy ? Monster.transform.position : new Vector3(9999f, 0f, 9999f);

            // Kapılar: açılış (hafif aşma ile), yaratık geçerken çarpma
            for (int i = 0; i < Doors.Count; i++)
            {
                CorridorDoor d = Doors[i];
                if (d.IsOpen && d.OpenBlend < 1f) d.OpenBlend = Mathf.Min(1f, d.OpenBlend + dt * 2.6f);

                if (d.IsOpen)
                {
                    float side = Mathf.Sign(Vector3.Dot(monsterPos - d.Position, d.AxisForward));
                    Vector3 rel = monsterPos - d.Position;
                    bool near = new Vector2(rel.x, rel.z).magnitude < 4f;
                    if (near && d.MonsterSide < 0f && side > 0f && d.OpenBlend >= 1f)
                    {
                        d.Kick = 1f;
                        if (d.Source != null) d.Source.PlayOneShot(NightmareEscapeAudio.GetClip("door_slam"), 0.95f);
                    }
                    if (near) d.MonsterSide = side;
                }

                d.Kick = Mathf.MoveTowards(d.Kick, 0f, dt * 1.4f);
                float k = d.OpenBlend;
                float eased = k < 1f ? 1f - Mathf.Pow(1f - k, 3f) + Mathf.Sin(k * Mathf.PI) * 0.08f : 1f;
                float kick = -d.Kick * Mathf.Abs(Mathf.Sin(Time.time * 17f)) * 0.14f;
                if (d.LeftPivot != null) d.LeftPivot.rotation = Quaternion.AngleAxis(d.LeftOpenAngle * (eased + kick), Vector3.up) * d.LeftClosed;
                if (d.RightPivot != null) d.RightPivot.rotation = Quaternion.AngleAxis(d.RightOpenAngle * (eased + kick), Vector3.up) * d.RightClosed;
            }

            // Sallanan avizeler
            for (int i = 0; i < Obstacles.Count; i++)
            {
                CorridorObstacle o = Obstacles[i];
                if (o.Kind == PalaceObstacleKind.SwingingHazard && o.AnimatedTransform != null)
                {
                    float swingAngle = Mathf.Sin(Time.time * 2.1f + o.SwingPhaseOffset) * 32f;
                    o.AnimatedTransform.rotation = YawRot(o.Forward) * Quaternion.Euler(0f, 0f, swingAngle);
                }
            }

            // Kandiller: titrer; yaratık yaklaşınca sönecek gibi kısılır
            for (int i = 0; i < _lamps.Count; i++)
            {
                FlickerLamp l = _lamps[i];
                if (l.Light == null) continue;
                Vector3 lp = l.Light.transform.position;
                float dm = new Vector2(lp.x - monsterPos.x, lp.z - monsterPos.z).magnitude;
                float near = 1f - Mathf.InverseLerp(2.5f, 9f, dm);
                float n = Mathf.PerlinNoise(l.Seed, Time.time * (2.2f + near * 9f));
                float gutter = Mathf.Lerp(1f, 0.15f + 0.5f * n, near);
                l.Light.intensity = l.Base * Mathf.Lerp(0.78f, 1.1f, n) * gutter;
            }

            // Kilitli yan kapılar yaratık yaklaşınca sarsılır
            for (int i = 0; i < _sideDoors.Count; i++)
            {
                SideDoor s = _sideDoors[i];
                if (s.Cooldown > 0f) s.Cooldown -= dt;
                float dm = new Vector2(s.Position.x - monsterPos.x, s.Position.z - monsterPos.z).magnitude;
                if (dm < 5.5f && s.Cooldown <= 0f)
                {
                    s.Rattle = 1f;
                    s.Cooldown = Random.Range(2.5f, 4.5f);
                    if (s.Source != null) s.Source.PlayOneShot(NightmareEscapeAudio.GetClip("door_rattle"), 0.9f);
                }
                s.Rattle = Mathf.MoveTowards(s.Rattle, 0f, dt * 2f);
                if (s.Leaf != null)
                {
                    float a = s.Rattle * Mathf.Sin(Time.time * 42f) * 2.2f;
                    s.Leaf.rotation = s.BaseRotation * Quaternion.Euler(0f, a, 0f);
                }
            }

            UpdateDust(dt);
            UpdateSword(dt);
        }

        private void UpdateSword(float dt)
        {
            if (_swordLight != null)
            {
                _swordFlare = Mathf.MoveTowards(_swordFlare, 0f, dt * 0.8f);
                bool onPedestal = PedestalSwordObject != null && PedestalSwordObject.activeSelf;
                float shimmer = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 0.9f, 7.7f);
                if (onPedestal) _swordLight.intensity = _swordLightBase * shimmer;
                else if (FirstPersonSwordPivot != null)
                {
                    _swordLight.transform.position = FirstPersonSwordPivot.position;
                    _swordLight.intensity = 0.6f * shimmer + _swordFlare * 14f;
                    _swordLight.range = 3f + _swordFlare * 9f;
                }
            }

            if (_sparkLight != null) _sparkLight.intensity = Mathf.MoveTowards(_sparkLight.intensity, 0f, dt * 30f);

            if (FirstPersonSwordPivot == null || !FirstPersonSwordPivot.gameObject.activeSelf) return;
            Vector3 pos = SwordRestPos + new Vector3(0f, Mathf.Sin(Time.time * 1.6f) * 0.006f, 0f);
            Quaternion rot = Quaternion.Euler(SwordRestEuler);
            if (_swordParryTimer > 0f)
            {
                _swordParryTimer = Mathf.Max(0f, _swordParryTimer - dt);
                float k = _swordParryTimer / 0.55f;
                float w = k > 0.75f ? (1f - k) / 0.25f : k / 0.75f;
                w = Mathf.SmoothStep(0f, 1f, w);
                pos = Vector3.Lerp(pos, SwordGuardPos, w);
                rot = Quaternion.Slerp(rot, Quaternion.Euler(SwordGuardEuler), w);
            }
            else if (_swordSwingTimer > 0f)
            {
                _swordSwingTimer = Mathf.Max(0f, _swordSwingTimer - dt);
                float k = Mathf.Sin((_swordSwingTimer / 0.32f) * Mathf.PI);
                pos = Vector3.Lerp(pos, new Vector3(-0.2f, -0.18f, 0.7f), k);
                rot = Quaternion.Slerp(rot, Quaternion.Euler(-70f, 30f, -40f), k);
            }
            FirstPersonSwordPivot.localPosition = pos;
            FirstPersonSwordPivot.localRotation = rot;
        }
    }
}
