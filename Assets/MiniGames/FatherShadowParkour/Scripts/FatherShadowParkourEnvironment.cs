using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.FatherShadowParkour
{
    public enum PlatformKind
    {
        Solid,
        Crumbling,
        NarrowBridge
    }

    /// <summary>Platformun görünüşü (çarpışma her zaman eksen hizalı kutudur).</summary>
    public enum PlatformLook
    {
        StoneChunk,   // havada asılı taş parçası (altında kırık moloz)
        WoodDeck,     // ahır tabanından kopmuş tahta döşeme
        WoodPlanks,   // çökecek ahır kalasları
        Beam,         // dar ahır mahya kirişi
        CrackedStone, // çökecek, çatlamış taş
        BridgeStone,  // dar taş köprü (kenar taşlı)
        Hidden        // yalnızca çarpışma (görüntüyü yüklenen mekân verir)
    }

    public class ParkourPlatform
    {
        public PlatformKind Kind;
        public Vector3 Center;
        public Vector3 HalfExtents;
        public Transform Visual;
        public Vector3 BasePos;
        public int CrumbleState; // 0 = sağlam, 1 = gıcırdıyor / sarsılıyor, 2 = çöktü
        public float CrumbleTimer;

        public int Zone;
        public bool Wooden;
        public float WarnDuration;
        public bool CreakPlayed;
        public Transform[] Chips;
        public Vector3[] ChipBase;
        public float[] ChipT;
        public Renderer[] Trims;

        public float TopY => Center.y + HalfExtents.y;
    }

    public class ClimbWall
    {
        public Vector3 FaceCenter; // Tırmanılacak yüzün yatay merkezi
        public float HalfWidth;
        public float BottomY;
        public float TopY;
        public float FaceZ;        // Oyuncunun yaklaştığı Z düzlemi
        public Vector3 TopLandingPos;
    }

    public class FallingHazard
    {
        public Vector3 DropCenter;
        public float Radius;
        public float TopY;
        public float GroundY;
        public float CycleDuration;
        public float PhaseOffset;
        public Transform FallingBody;
        public Renderer WarningRing;   // yere düşen gölge diski
        public float HitCooldown;
        public bool WasDownLastFrame;

        public int Zone;
        public float Clock;
        public bool WarnPlayed;
        public Transform Rim;
        public Material RimMat;
        public Material ShadowMat;
        public Transform[] Dust;
        public float[] DustT;
    }

    public class ZoneCheckpoint
    {
        public int ZoneIndex;
        public string ZoneTitle;
        public Vector3 SpawnPos;
        public float SpawnYaw;
        public Vector3 FatherWaitPos;
    }

    /// <summary>Düşünce dönülen güvenli nokta (bölge başlarından daha sık).</summary>
    public class SafePoint
    {
        public Vector3 Pos;
        public float Yaw;
        public int Zone;
        public float ActivateZ;
    }

    /// <summary>
    /// Rüyanın mekânı. Yalın'ın kâbuslarındaki dil: gerçek mekânların rüyada bozulmuş hâlleri.
    ///  - 1. bölge: Chapter I'in gerçek ahırı (<c>Stable</c>) yüklenir; avlu, ağaçlar ve hayvanlar kaldırılır, yalnızca ahır yapısı,
    ///    bölmeler ve gölgeye dönmüş atlar kalır. Ahırın arka kapısından boşluğa, kopmuş kalaslara çıkılır.
    ///  - 2. bölge: gerçek talimhane (<c>Talimhane</c>) aşağıya, karanlığa çökmüştür; oyuncu yalnızca havada kalan bir şeritten geçer,
    ///    zincirle asılı talim kirişleri düşer.
    ///  - 3. bölge: dar köprü babanın gerçek divan odasının (<c>DivanRoom</c>) kapısına çıkar. Yaklaştıkça salon yere batar,
    ///    yalnızca taht, sivri altın kemer ve halı kalır.
    ///  - Sabah: şehzadenin odası (<c>PrinceRoom</c>) yüklenir, pencereden sabah ışığı vurur.
    /// Mekânlardan biri yüklenemezse eşdeğer, aynı palette prosedürel yedek parça kurulur.
    /// Çarpışma geometrisi (platform kutuları, duvarlar, engeller) eski sürümle aynıdır; oynanış değişmez.
    /// </summary>
    public class FatherShadowParkourEnvironment : MonoBehaviour
    {
        public static readonly Vector3 StartSpawn = new Vector3(0f, 0.02f, 2.0f);
        public static readonly Vector3 ThroneHallTriggerPos = new Vector3(0f, 9.4f, 128.0f);
        public static readonly Vector3 ThroneSeatPos = new Vector3(0f, 10.65f, 142.5f);
        public static readonly Vector3 MorningRoomCenter = new Vector3(0f, 0f, 240f);
        public static readonly Vector3 MorningBedEyePos = new Vector3(-2.3f, 0.92f, 238.2f);
        public static readonly Vector3 MorningStandPos = new Vector3(-0.4f, 0.02f, 238.6f);

        public const float HallFloorY = 9.4f;
        public const float BridgeEndZ = 117.5f;

        public static readonly Color NightFog = new Color(0.050f, 0.042f, 0.090f, 1f);
        public static readonly Color NightAmbient = new Color(0.075f, 0.068f, 0.125f, 1f);
        private static readonly Color LanternColor = new Color(1f, 0.62f, 0.30f, 1f);
        private static readonly Color ColdColor = new Color(0.45f, 0.50f, 0.95f, 1f);

        public List<ParkourPlatform> Platforms { get; private set; } = new List<ParkourPlatform>();
        public List<ClimbWall> ClimbWalls { get; private set; } = new List<ClimbWall>();
        public List<FallingHazard> Hazards { get; private set; } = new List<FallingHazard>();
        public List<ZoneCheckpoint> Checkpoints { get; private set; } = new List<ZoneCheckpoint>();
        public List<SafePoint> SafePoints { get; private set; } = new List<SafePoint>();
        /// <summary>Yürürken içinden geçilmeyen duvarlar (XZ itme; y aralığı dikkate alınır).</summary>
        public List<Bounds> Blockers { get; private set; } = new List<Bounds>();

        public Transform FatherTransform { get; private set; }
        public Transform FatherAuraLight { get; private set; }
        public GameObject RoyalMantleOverlay { get; private set; }

        // Taht salonu (yüklenen DivanRoom ya da yedek salon)
        public Vector3 ThroneSeat { get; private set; } = ThroneSeatPos;
        public Vector3 ThroneSeatCamPos { get; private set; } = new Vector3(0f, 12.25f, 142.3f);
        public Vector3 ThroneLookTarget { get; private set; } = new Vector3(0f, 10.6f, 120f);
        public float ThroneDoorZ { get; private set; } = 118f;
        public float HallHalfWidth { get; private set; } = 9.8f;
        public float HallApproachMaxZ { get; private set; } = 141f;

        // Sabah odası
        public Vector3 MorningBedEye { get; private set; } = MorningBedEyePos;
        public Vector3 MorningBedLook { get; private set; } = MorningBedEyePos + new Vector3(0.4f, 1.2f, 1.2f);
        public Vector3 MorningStand { get; private set; } = MorningStandPos;
        public Vector3 MorningCrownPos { get; private set; } = MorningRoomCenter + new Vector3(2.8f, 1.35f, 1.8f);

        public bool UsingStable { get; private set; }
        public bool UsingTalimhane { get; private set; }
        public bool UsingDivanRoom { get; private set; }
        public bool UsingPrinceRoom { get; private set; }

        // ------------------------------------------------------------------
        private Transform _root;
        private Transform _dreamRoot;
        private Transform _morningRoot;
        private int _buildZone;

        private Material _woodDark, _wood, _woodPale, _stone, _stoneDark, _dirt, _straw, _clothRed, _gold, _cobalt,
            _rubble, _shadowMat, _lanternGlass, _trimWarm, _trimCold, _chipMat, _chainMat, _ironMat;

        private class Flicker
        {
            public Light L;
            public float Base;
            public float Seed;
            public bool HallLight;
        }

        private readonly List<Flicker> _lanterns = new List<Flicker>();

        private class Drifter
        {
            public Transform T;
            public Vector3 BasePos;
            public Vector3 Spin;
            public float Bob;
            public float Seed;
        }

        private readonly List<Drifter> _drifters = new List<Drifter>();

        private class KillRect
        {
            public Rect XZ;
            public float Y;
        }

        private readonly List<KillRect> _killRects = new List<KillRect>();

        private readonly List<Transform> _throneDissolveParts = new List<Transform>();
        private readonly List<Vector3> _thronePartBasePos = new List<Vector3>();
        private float _dissolve;

        // Baba gölgesi
        private class FatherPart
        {
            public Transform T;
            public Vector3 BasePos;
            public Vector3 BaseScale;
            public Quaternion BaseRot;
            public Material Mat;
            public Color BaseColor;
            public Color BaseEmission;
            public bool Emissive;
            public bool Head;
            public bool Legs;  // oturunca gizlenir
            public bool Lap;   // yalnızca otururken görünür
            public bool Upper; // oturunca aşağı iner
            public bool Wisp;
        }

        private readonly List<FatherPart> _fatherParts = new List<FatherPart>();
        private Transform _fatherLanternPivot;
        private Light _fatherLight;
        private const float FatherLightBase = 2.6f;
        private float _fatherVis = 1f;
        private bool _fatherSeated;

        // Babanın gölgesinin 2D keçe görünümü (Baba, koyu siluet); fener 3D kalır
        private FeltCharacterView _fatherFelt;
        private float _fatherFeltBaseY;
        private const float FatherFeltBrightness = 0.1f;
        private const float FatherFeltAlpha = 0.9f;

        // ==================================================================
        // Kurulum
        // ==================================================================

        public void BuildIfNeeded()
        {
            Transform existing = transform.Find("FatherShadowParkour_Root");
            if (existing != null) return;

            // Bütün koordinatlar dünya koordinatıdır; ortam kökü sahnenin başlangıcında durur.
            transform.position = Vector3.zero;
            transform.rotation = Quaternion.identity;

            GameObject rootGo = new GameObject("FatherShadowParkour_Root");
            rootGo.transform.SetParent(transform, false);
            _root = rootGo.transform;

            _dreamRoot = new GameObject("Dream").transform;
            _dreamRoot.SetParent(_root, false);
            _morningRoot = new GameObject("Morning").transform;
            _morningRoot.SetParent(_root, false);

            Platforms.Clear();
            ClimbWalls.Clear();
            Hazards.Clear();
            Checkpoints.Clear();
            SafePoints.Clear();
            Blockers.Clear();
            _fatherParts.Clear();
            _throneDissolveParts.Clear();
            _thronePartBasePos.Clear();
            _lanterns.Clear();
            _drifters.Clear();
            _killRects.Clear();

            CreateMaterials();

            BuildAbyss(_dreamRoot);
            _buildZone = 0;
            BuildZone1ChildhoodStable(_dreamRoot);
            _buildZone = 1;
            BuildZone2Talimhane(_dreamRoot);
            _buildZone = 2;
            BuildZone3BridgeAndHall(_dreamRoot);
            BuildFatherShadow(_dreamRoot);
            BuildMorningRoom(_morningRoot);

            BuildSafePoints();
            SetMorningPhase(false);
        }

        private void CreateMaterials()
        {
            // Kâbus paleti: mor-lacivert karanlık, soluk ahşap ve taş; sıcaklık yalnızca fenerlerden gelir.
            _woodDark = Mat(new Color(0.16f, 0.11f, 0.11f), 0.12f);
            _wood = Mat(new Color(0.27f, 0.20f, 0.18f), 0.12f);
            _woodPale = Mat(new Color(0.36f, 0.30f, 0.28f), 0.10f);
            _stone = Mat(new Color(0.31f, 0.30f, 0.37f), 0.18f);
            _stoneDark = Mat(new Color(0.17f, 0.16f, 0.22f), 0.14f);
            _dirt = Mat(new Color(0.27f, 0.23f, 0.24f), 0.06f);
            _straw = Mat(new Color(0.40f, 0.35f, 0.25f), 0.05f);
            _clothRed = Mat(new Color(0.30f, 0.08f, 0.11f), 0.10f);
            _gold = Mat(new Color(0.55f, 0.45f, 0.26f), 0.55f, 0.6f);
            _cobalt = Mat(new Color(0.12f, 0.15f, 0.34f), 0.4f);
            _rubble = Mat(new Color(0.12f, 0.11f, 0.16f), 0.08f);
            _shadowMat = Mat(new Color(0.022f, 0.018f, 0.035f), 0.05f);
            _lanternGlass = Mat(new Color(1f, 0.70f, 0.38f), 0.3f, 0f, new Color(2.2f, 1.15f, 0.42f));
            _trimWarm = Mat(new Color(0.30f, 0.20f, 0.12f), 0.2f, 0f, new Color(0.62f, 0.34f, 0.12f));
            _trimCold = Mat(new Color(0.20f, 0.18f, 0.26f), 0.2f, 0f, new Color(0.20f, 0.17f, 0.32f));
            _chipMat = Mat(new Color(0.22f, 0.19f, 0.20f), 0.05f);
            _chainMat = Mat(new Color(0.14f, 0.13f, 0.16f), 0.5f, 0.6f);
            _ironMat = Mat(new Color(0.12f, 0.11f, 0.13f), 0.45f, 0.5f);
        }

        private static Material Mat(Color c, float smooth, float metal = 0f, Color? emission = null)
        {
            return TrainingVisualUtils.CreateMaterial(c, smooth, metal, emission);
        }

        private static GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material m)
        {
            GameObject go = TrainingVisualUtils.CreatePart(name, type, parent, pos, euler, scale, m);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------------
        // Uçurum: sise gömülü kırık kemerler ve süzülen enkaz
        // ------------------------------------------------------------------
        private void BuildAbyss(Transform parent)
        {
            Transform abyss = new GameObject("DreamAbyss").transform;
            abyss.SetParent(parent, false);
            System.Random rng = new System.Random(707);

            // Uzakta, sisin içinde yarıda kesilmiş sivri kemerler (projenin ortak motifi)
            for (int i = 0; i < 9; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float x = side * (19f + (float)rng.NextDouble() * 14f);
                float z = 6f + i * 16f + (float)rng.NextDouble() * 6f;
                float y = -10f + (float)rng.NextDouble() * 10f + i * 1.2f;
                float s = 1.4f + (float)rng.NextDouble() * 0.9f;
                Transform arch = new GameObject("BrokenArch_" + i).transform;
                arch.SetParent(abyss, false);
                arch.localPosition = new Vector3(x, y, z);
                arch.localEulerAngles = new Vector3(0f, side * (70f + (float)rng.NextDouble() * 30f), side * (float)rng.NextDouble() * 9f);
                arch.localScale = Vector3.one * s;
                BuildPointedArch(arch, Vector3.zero, 3.2f, 6.2f, 0.7f, 0.55f, _stoneDark, i % 3 != 0);
                Part("Pier", PrimitiveType.Cube, arch, new Vector3(0f, -6f, 0f), Vector3.zero, new Vector3(4.5f, 12f, 0.9f), _rubble);
            }

            // Süzülen enkaz: kalas, saman balyası, taş
            for (int i = 0; i < 26; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float x = side * (8f + (float)rng.NextDouble() * 16f);
                float z = -6f + i * 5.6f + (float)rng.NextDouble() * 3f;
                float y = -3f + (float)rng.NextDouble() * 14f + z * 0.05f;
                Material m;
                Vector3 sc;
                int k = i % 3;
                if (k == 0) { m = _wood; sc = new Vector3(0.25f, 0.18f, 2.4f + (float)rng.NextDouble() * 1.6f); }
                else if (k == 1) { m = _straw; sc = new Vector3(1.0f, 0.5f, 0.45f); }
                else { m = _stoneDark; sc = Vector3.one * (0.5f + (float)rng.NextDouble() * 0.9f); }
                GameObject go = Part("Drift_" + i, PrimitiveType.Cube, abyss, new Vector3(x, y, z),
                    new Vector3((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f), sc, m);
                _drifters.Add(new Drifter
                {
                    T = go.transform,
                    BasePos = go.transform.localPosition,
                    Spin = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 14f,
                    Bob = 0.25f + (float)rng.NextDouble() * 0.5f,
                    Seed = (float)rng.NextDouble() * 10f
                });
            }
        }

        // ------------------------------------------------------------------
        // 1. Bölge — Çocukluk Ahırı
        // ------------------------------------------------------------------
        private void BuildZone1ChildhoodStable(Transform parent)
        {
            Transform z1 = new GameObject("Zone1_ChildhoodStable").transform;
            z1.SetParent(parent, false);

            Checkpoints.Add(new ZoneCheckpoint
            {
                ZoneIndex = 0,
                ZoneTitle = "1. Bölge — Çocukluk Ahırı",
                SpawnPos = StartSpawn,
                SpawnYaw = 0f,
                FatherWaitPos = new Vector3(0f, 0.05f, 24.0f)
            });

            UsingStable = TryLoadStable(z1);
            if (UsingStable)
            {
                // Ahırın içi: koridor + bölmeler (tabanı mekân verir). Yan duvarlar ve kapı kenarları geçilmez.
                AddPlatform(z1, "BarnFloor", PlatformKind.Solid, PlatformLook.Hidden,
                    new Vector3(0f, -0.35f, -2.9f), new Vector3(9.2f, 0.7f, 21.8f));
            }
            else
            {
                AddPlatform(z1, "StableStartDeck", PlatformKind.Solid, PlatformLook.WoodDeck,
                    new Vector3(0f, -0.35f, 3.0f), new Vector3(11.0f, 0.7f, 10.0f));
                BuildFallbackBarn(z1);
            }

            // Arka kapıdan çıkınca: boşluğa kopmuş ahır kalasları (çöker)
            AddPlatform(z1, "CrumblePlank_1", PlatformKind.Crumbling, PlatformLook.WoodPlanks,
                new Vector3(-1.1f, -0.25f, 10.8f), new Vector3(3.4f, 0.5f, 2.8f));
            AddPlatform(z1, "CrumblePlank_2", PlatformKind.Crumbling, PlatformLook.WoodPlanks,
                new Vector3(1.2f, -0.20f, 15.2f), new Vector3(3.4f, 0.5f, 2.8f));
            AddPlatform(z1, "CrumblePlank_3", PlatformKind.Crumbling, PlatformLook.WoodPlanks,
                new Vector3(-0.4f, -0.15f, 19.6f), new Vector3(3.4f, 0.5f, 2.8f));
            AddLantern(z1, new Vector3(-2.3f, 2.9f, 8.6f), true, 1.6f, 6f);
            AddLantern(z1, new Vector3(2.6f, 2.4f, 15.2f), true, 1.2f, 5.5f);

            // Ahır avlusundan kopmuş bir toprak parçası (baba burada bekler)
            AddPlatform(z1, "StableLandingMid", PlatformKind.Solid, PlatformLook.StoneChunk,
                new Vector3(0f, -0.35f, 23.8f), new Vector3(6.2f, 0.7f, 4.0f));
            TopDressing(z1, new Vector3(0f, 0f, 23.8f), new Vector2(5.8f, 3.6f), _dirt);
            HayBale(z1, new Vector3(2.2f, 0f, 22.9f), 18f);
            HayBale(z1, new Vector3(2.5f, 0.45f, 23.1f), -6f);
            FencePiece(z1, new Vector3(-2.8f, 0f, 23.8f), 90f, 3.2f);
            AddLantern(z1, new Vector3(-2.6f, 0f, 25.2f), false, 1.8f, 7f);

            // Dar mahya kirişi: ahır çatısının sırtı, karanlığın üstünde
            AddPlatform(z1, "NarrowStableBeam", PlatformKind.NarrowBridge, PlatformLook.Beam,
                new Vector3(0f, -0.25f, 30.8f), new Vector3(1.65f, 0.5f, 10.2f));
            // Kirişin iki yanında çatıdan kalan kırık mertekler
            for (int i = 0; i < 4; i++)
            {
                float z = 27.0f + i * 2.6f;
                float s = (i % 2 == 0) ? -1f : 1f;
                Part("Rafter_" + i, PrimitiveType.Cube, z1, new Vector3(s * 1.7f, -0.9f - i * 0.15f, z),
                    new Vector3(0f, s * 4f, s * (32f + i * 3f)), new Vector3(0.2f, 2.6f + (i % 3) * 0.5f, 0.18f), _woodDark);
            }
            AddLantern(z1, new Vector3(1.4f, 2.0f, 31.0f), true, 1.3f, 6f);

            // Tırmanma tabanı ve talimhanenin çökmüş duvarına tırmanış
            AddPlatform(z1, "StableClimbBase", PlatformKind.Solid, PlatformLook.StoneChunk,
                new Vector3(0f, -0.35f, 39.2f), new Vector3(7.4f, 0.7f, 6.8f));
            HayBale(z1, new Vector3(2.8f, 0f, 38.4f), 8f);
            AddLantern(z1, new Vector3(-2.9f, 0f, 37.4f), false, 1.6f, 6.5f);

            AddClimbWall(z1, "ClimbWall_StablesToTraining",
                faceCenterX: 0f, faceZ: 42.3f, halfWidth: 2.2f, bottomY: 0f, topY: 4.2f,
                topLandingPos: new Vector3(0f, 4.22f, 44.0f));
        }

        private bool TryLoadStable(Transform parent)
        {
            GameObject holderGo = new GameObject("DreamStable");
            holderGo.transform.SetParent(parent, false);
            Transform holder = holderGo.transform;
            LoadedLocation loc = LocationLoader.Load("Stable", holder);

            List<Transform> lights = loc.FindAllWithPrefix("MK_Light_");
            if (loc.Root == null || lights.Count < 2 || loc.Find("Barn_Structure") == null)
            {
                Destroy(holderGo);
                return false;
            }

            // Ahır ekseni: ışık işaretçileri ön kapıdan (y=2.5) arka kapıya (y=20) dizilir. Arka kapı (y=22) dünya z=8'e gelir.
            Vector3 a = holder.InverseTransformPoint(lights[0].position);
            Vector3 b = holder.InverseTransformPoint(lights[lights.Count - 1].position);
            Vector3 dir = b - a;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1f)
            {
                Destroy(holderGo);
                return false;
            }
            float span = 20.0f - 2.5f;
            dir /= dir.magnitude;
            Quaternion rot = Quaternion.Euler(0f, -Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
            Vector3 origin = a - dir * 2.5f;          // y=0 (ön kapı ekseni) noktası, ışık yüksekliğinde
            origin.y = a.y - 3.0f;                    // ışıklar zeminden 3 m yukarıda
            Vector3 rOrigin = rot * origin;
            holder.localRotation = rot;
            holder.localPosition = new Vector3(-rOrigin.x, -0.04f - rOrigin.y, -14f - rOrigin.z);
            float scaleCheck = Vector3.Distance(a, b);
            if (Mathf.Abs(scaleCheck - span) > 3f)
            {
                Debug.LogWarning("[FatherShadowParkour] Ahır işaretçi aralığı beklenenden farklı: " + scaleCheck);
            }

            // Yalnızca ahırın kendisi kalır; avlu, ağaçlar, çit, kuyu ve diğer hayvanlar rüyada yoktur.
            KeepOnly(loc.Root.transform, new[] { "Barn_", "Arch_DyingStall", "BarnDoor_", "Horse_0", "Foal_", "FeedSacks", "MK_" });
            Transform dying = loc.Find("Horse_Dying");
            if (dying != null) dying.gameObject.SetActive(false);
            Transform spill = loc.Find("DyingStall_SpilledFeed");
            if (spill != null) spill.gameObject.SetActive(false);

            GradeLocation(loc.Root, new Color(0.62f, 0.58f, 0.82f), 0.55f, 0.35f);
            // Atlar: kımıldamayan gölgeler
            ShadowFigures(loc, new[] { "Horse_01", "Horse_02", "Horse_03", "Horse_04", "Foal_01", "Foal_02" });
            FeltShadowHorses(loc);
            DisableAllColliders(loc.Root.transform);

            // Ahır içindeki fener işaretçilerine sönük, titrek ışık (yalnızca ikisi yanar: rüyada ahır karanlık)
            for (int i = 0; i < lights.Count; i++)
            {
                if (i == 1 || i == lights.Count - 1)
                {
                    AddLantern(parent, lights[i].position + Vector3.down * 0.35f, true, 1.5f, 6.5f);
                }
                else
                {
                    AddColdLight(parent, lights[i].position, 0.35f, 5f);
                }
            }

            // Duvarlar ve kapı kenarları (ahır x ±5, z -14..8; kapılar 3.4 m)
            Blockers.Add(MakeBounds(-5.2f, -4.45f, -0.5f, 4f, -14.4f, 8.2f));
            Blockers.Add(MakeBounds(4.45f, 5.2f, -0.5f, 4f, -14.4f, 8.2f));
            Blockers.Add(MakeBounds(-5.2f, 5.2f, -0.5f, 4f, -14.6f, -13.75f));   // ön kapı rüyada kapalı (öte yan boşluk)
            Blockers.Add(MakeBounds(-5.2f, -1.6f, -0.5f, 4f, 7.55f, 8.25f));
            Blockers.Add(MakeBounds(1.6f, 5.2f, -0.5f, 4f, 7.55f, 8.25f));
            return true;
        }

        private void BuildFallbackBarn(Transform z1)
        {
            // Stable.py ölçüleriyle aynı kabuk: 10 m genişlik, 1.2 m taş taban + ahşap üst, 3.6 m saçak, sivri kemerli bölme.
            for (int s = -1; s <= 1; s += 2)
            {
                Part("BarnPlinth_" + s, PrimitiveType.Cube, z1, new Vector3(s * 4.8f, 0.6f, 3f), Vector3.zero, new Vector3(0.4f, 1.2f, 10f), _stoneDark);
                Part("BarnWall_" + s, PrimitiveType.Cube, z1, new Vector3(s * 4.8f, 2.4f, 3f), Vector3.zero, new Vector3(0.36f, 2.4f, 10f), _wood);
                Part("BarnRoof_" + s, PrimitiveType.Cube, z1, new Vector3(s * 2.6f, 4.9f, 2.2f), new Vector3(0f, 0f, -s * 27f), new Vector3(5.8f, 0.2f, 8.4f), _woodDark);
                for (int k = 0; k < 3; k++)
                {
                    float z = -1f + k * 3f;
                    Part("StallPost_" + s + k, PrimitiveType.Cube, z1, new Vector3(s * 1.6f, 1.65f, z), Vector3.zero, new Vector3(0.18f, 3.3f, 0.18f), _woodDark);
                    Part("HalfDoor_" + s + k, PrimitiveType.Cube, z1, new Vector3(s * 1.6f, 0.65f, z + 1.5f), Vector3.zero, new Vector3(0.1f, 1.3f, 1.4f), _wood);
                }
            }
            BuildPointedArch(z1, new Vector3(-1.6f, 0f, 3.5f), 2.2f, 3.0f, 0.36f, 0.3f, _cobalt, false, 90f);
            Blockers.Add(MakeBounds(-5.2f, -4.45f, -0.5f, 4f, -2.2f, 8.2f));
            Blockers.Add(MakeBounds(4.45f, 5.2f, -0.5f, 4f, -2.2f, 8.2f));
            AddLantern(z1, new Vector3(0f, 3.0f, 4f), true, 1.6f, 6.5f);
        }

        // ------------------------------------------------------------------
        // 2. Bölge — Çocukluk Talimhanesi (karanlığa çökmüş)
        // ------------------------------------------------------------------
        private void BuildZone2Talimhane(Transform parent)
        {
            Transform z2 = new GameObject("Zone2_Talimhane").transform;
            z2.SetParent(parent, false);

            Checkpoints.Add(new ZoneCheckpoint
            {
                ZoneIndex = 1,
                ZoneTitle = "2. Bölge — Çocukluk Talimhanesi",
                SpawnPos = new Vector3(0f, 4.22f, 45.2f),
                SpawnYaw = 0f,
                FatherWaitPos = new Vector3(0f, 4.25f, 69.0f)
            });

            UsingTalimhane = TryLoadTalimhane(z2);

            // Havada kalan şerit: talimhanenin toprağından bir parça (kenarları taşla çevrili)
            AddPlatform(z2, "TrainingYardDeck", PlatformKind.Solid, PlatformLook.StoneChunk,
                new Vector3(0f, 3.85f, 55.3f), new Vector3(10.8f, 0.7f, 25.4f));
            TopDressing(z2, new Vector3(0f, 4.2f, 55.3f), new Vector2(9.6f, 24.2f), _dirt);
            for (int s = -1; s <= 1; s += 2)
            {
                Part("Curb_" + s, PrimitiveType.Cube, z2, new Vector3(s * 5.2f, 4.28f, 55.3f), Vector3.zero, new Vector3(0.4f, 0.18f, 25.2f), _stone);
            }

            if (!UsingTalimhane)
            {
                // Yedek: şeridin kenarında talim kuklaları ve hedefler (Talimhane.py ölçüleri)
                for (int i = 0; i < 3; i++)
                {
                    float z = 47.5f + i * 7.5f;
                    TrainingDummy(z2, new Vector3(4.4f, 4.2f, z + 1.5f));
                    ArcheryTarget(z2, new Vector3(-4.4f, 4.2f, z));
                }
            }

            // Zincirle karanlıktan sarkan talim kirişleri (düşen engeller)
            AddFallingHazard(z2, "FallingTimber_1", new Vector3(-1.4f, 4.2f, 52.0f), 1.45f, 11.5f, 2.8f, 0.0f, true);
            AddFallingHazard(z2, "FallingTimber_2", new Vector3(1.5f, 4.2f, 57.5f), 1.45f, 11.5f, 2.8f, 0.9f, true);
            AddFallingHazard(z2, "FallingTimber_3", new Vector3(0.0f, 4.2f, 63.0f), 1.55f, 11.5f, 2.8f, 1.8f, true);

            AddLantern(z2, new Vector3(-4.6f, 4.2f, 45.6f), false, 1.8f, 7f);
            AddLantern(z2, new Vector3(4.6f, 4.2f, 55.0f), false, 1.5f, 6.5f);
            AddLantern(z2, new Vector3(-4.6f, 4.2f, 61.0f), false, 1.5f, 6.5f);
            AddLantern(z2, new Vector3(4.6f, 4.2f, 67.4f), false, 1.8f, 7f);

            // Yükselen çatlak taşlar (çöker)
            AddPlatform(z2, "CrumbleStone_1", PlatformKind.Crumbling, PlatformLook.CrackedStone,
                new Vector3(1.5f, 4.25f, 71.2f), new Vector3(3.3f, 0.5f, 2.8f));
            AddPlatform(z2, "CrumbleStone_2", PlatformKind.Crumbling, PlatformLook.CrackedStone,
                new Vector3(-1.4f, 4.70f, 75.8f), new Vector3(3.3f, 0.5f, 2.8f));
            AddPlatform(z2, "CrumbleStone_3", PlatformKind.Crumbling, PlatformLook.CrackedStone,
                new Vector3(0.4f, 5.15f, 80.4f), new Vector3(3.4f, 0.5f, 2.8f));
            AddLantern(z2, new Vector3(-2.2f, 7.4f, 73.4f), true, 1.2f, 5.5f);
            AddLantern(z2, new Vector3(2.4f, 8.2f, 78.2f), true, 1.2f, 5.5f);

            AddPlatform(z2, "TrainingClimbBase", PlatformKind.Solid, PlatformLook.StoneChunk,
                new Vector3(0f, 5.05f, 84.8f), new Vector3(6.8f, 0.7f, 4.8f));
            AddLantern(z2, new Vector3(2.8f, 5.4f, 83.4f), false, 1.6f, 6.5f);

            AddClimbWall(z2, "ClimbWall_TrainingToThrone",
                faceCenterX: 0f, faceZ: 87.0f, halfWidth: 2.3f, bottomY: 5.4f, topY: 9.4f,
                topLandingPos: new Vector3(0f, 9.42f, 88.8f));
        }

        private bool TryLoadTalimhane(Transform parent)
        {
            GameObject holderGo = new GameObject("DreamTalimhane");
            holderGo.transform.SetParent(parent, false);
            Transform holder = holderGo.transform;
            LoadedLocation loc = LocationLoader.Load("Talimhane", holder);

            Transform spawn = loc.Marker("PlayerSpawn");
            Transform exit = loc.Marker("Exit");
            if (loc.Root == null || spawn == null || exit == null || loc.Find("Walls") == null)
            {
                Destroy(holderGo);
                return false;
            }

            // Avlu ekseni: kapı (Exit, y=-11.4) -> içeri (PlayerSpawn, y=-9.8). Avlu merkezi (0,0) dünya z=57.4'e,
            // zemini -2.5'e iner: duvar üstleri şeridin hemen altında kalır, avlu aşağıda karanlıkta görünür.
            Vector3 s = holder.InverseTransformPoint(spawn.position);
            Vector3 e = holder.InverseTransformPoint(exit.position);
            Vector3 dir = s - e;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.25f)
            {
                Destroy(holderGo);
                return false;
            }
            dir /= dir.magnitude;
            Quaternion rot = Quaternion.Euler(0f, -Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
            Vector3 center = s + dir * 9.8f;
            center.y = s.y;
            Vector3 rc = rot * center;
            const float sunkY = -2.5f;
            const float centerZ = 57.4f;
            holder.localRotation = rot;
            holder.localPosition = new Vector3(-rc.x, sunkY - rc.y, centerZ - rc.z);

            GradeLocation(loc.Root, new Color(0.58f, 0.56f, 0.80f), 0.55f, 0.35f);
            ShadowFigures(loc, new[] { "Dummy_01", "Dummy_02", "Dummy_03" });
            DisableAllColliders(loc.Root.transform);

            // Kapı kuleleri şeridin köşelerinde yükselir; içinden geçilmesin.
            float towerZ = centerZ - 11.8f;
            Blockers.Add(MakeBounds(3.25f, 6.6f, -3f, 9f, towerZ - 1.65f, towerZ + 1.65f));
            Blockers.Add(MakeBounds(-6.6f, -3.25f, -3f, 9f, towerZ - 1.65f, towerZ + 1.65f));

            // Çökmüş avlunun zemini (çim dahil): içine düşen oyuncu zemine değmeden geri döner.
            _killRects.Add(new KillRect { XZ = Rect.MinMaxRect(-23.5f, centerZ - 18.5f, 23.5f, centerZ + 18.5f), Y = sunkY + 0.2f });

            // Aşağıdaki avluya soğuk, sönük ışıklar (derinlik hissi)
            AddColdLight(parent, new Vector3(-9f, sunkY + 3f, centerZ - 4f), 0.6f, 9f);
            AddColdLight(parent, new Vector3(9f, sunkY + 3f, centerZ + 3f), 0.6f, 9f);
            AddLantern(parent, new Vector3(3.0f, sunkY + 2.6f, centerZ + 9.4f), true, 0.9f, 5f); // babanın kürsüsü
            return true;
        }

        // ------------------------------------------------------------------
        // 3. Bölge — Dar köprü ve babanın divan odası
        // ------------------------------------------------------------------
        private void BuildZone3BridgeAndHall(Transform parent)
        {
            Transform z3 = new GameObject("Zone3_ThroneBridge").transform;
            z3.SetParent(parent, false);

            Checkpoints.Add(new ZoneCheckpoint
            {
                ZoneIndex = 2,
                ZoneTitle = "3. Bölge — Taht Salonu Geçidi",
                SpawnPos = new Vector3(0f, 9.42f, 90.0f),
                SpawnYaw = 0f,
                FatherWaitPos = ThroneSeatPos
            });

            AddPlatform(z3, "GalleryLanding", PlatformKind.Solid, PlatformLook.StoneChunk,
                new Vector3(0f, 9.05f, 91.0f), new Vector3(8.0f, 0.7f, 7.2f));
            AddLantern(z3, new Vector3(-3.4f, 9.4f, 92.6f), false, 1.8f, 7f);
            AddLantern(z3, new Vector3(3.4f, 9.4f, 92.6f), false, 1.8f, 7f);

            AddPlatform(z3, "ThroneBridge_1", PlatformKind.NarrowBridge, PlatformLook.BridgeStone,
                new Vector3(0f, 9.15f, 97.8f), new Vector3(1.8f, 0.5f, 6.4f));
            AddPlatform(z3, "ThroneBridge_Crumble1", PlatformKind.Crumbling, PlatformLook.CrackedStone,
                new Vector3(0f, 9.15f, 103.6f), new Vector3(2.8f, 0.5f, 3.2f));
            AddPlatform(z3, "ThroneBridge_Mid", PlatformKind.NarrowBridge, PlatformLook.BridgeStone,
                new Vector3(0f, 9.15f, 109.2f), new Vector3(1.8f, 0.5f, 6.4f));
            AddPlatform(z3, "ThroneBridge_Crumble2", PlatformKind.Crumbling, PlatformLook.CrackedStone,
                new Vector3(0f, 9.15f, 114.8f), new Vector3(2.8f, 0.5f, 3.0f));

            // Köprünün altında karanlığa inen sivri kemer ayakları
            for (int i = 0; i < 3; i++)
            {
                float z = 97.8f + i * 5.7f;
                Part("BridgePier_" + i, PrimitiveType.Cube, z3, new Vector3(0f, 2.6f, z), Vector3.zero, new Vector3(1.4f, 12f, 1.1f), _rubble);
            }
            AddLantern(z3, new Vector3(1.3f, 11.6f, 101.6f), true, 1.2f, 5.5f);
            AddLantern(z3, new Vector3(-1.3f, 11.6f, 112.6f), true, 1.2f, 5.5f);

            AddFallingHazard(z3, "BridgeDebris_1", new Vector3(0f, 9.4f, 98.2f), 1.30f, 16.5f, 2.9f, 0.5f, false);
            AddFallingHazard(z3, "BridgeDebris_2", new Vector3(0f, 9.4f, 109.5f), 1.30f, 16.5f, 2.9f, 1.9f, false);

            UsingDivanRoom = TryLoadDivanRoom(z3);
            if (!UsingDivanRoom) BuildFallbackThroneHall(z3);
        }

        private bool TryLoadDivanRoom(Transform parent)
        {
            GameObject holderGo = new GameObject("DreamDivanRoom");
            holderGo.transform.SetParent(parent, false);
            Transform holder = holderGo.transform;
            LoadedLocation loc = LocationLoader.Load("DivanRoom", holder);

            Transform spawn = loc.Marker("PlayerSpawn");
            Transform father = loc.Marker("NPC_Father");
            if (loc.Root == null || spawn == null || father == null || loc.Find("Throne_Father") == null)
            {
                Destroy(holderGo);
                return false;
            }

            // Salon ekseni: kapı içi (PlayerSpawn) -> babanın tahtı. Taht dünya (0, ?, 142.5)'e, zemin köprü kotuna (9.4) gelir;
            // böylece kapı z≈120'de, köprünün bittiği yerde açılır.
            Vector3 s = holder.InverseTransformPoint(spawn.position);
            Vector3 f = holder.InverseTransformPoint(father.position);
            Vector3 dir = f - s;
            dir.y = 0f;
            if (dir.sqrMagnitude < 4f)
            {
                Destroy(holderGo);
                return false;
            }
            dir /= dir.magnitude;
            Quaternion rot = Quaternion.Euler(0f, -Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
            Vector3 rf = rot * f;
            Vector3 rs = rot * s;
            holder.localRotation = rot;
            holder.localPosition = new Vector3(ThroneSeatPos.x - rf.x, HallFloorY - rs.y, ThroneSeatPos.z - rf.z);

            ThroneSeat = father.position;
            Vector3 doorCenter = spawn.position - Vector3.forward * 1.4f;
            doorCenter.y = HallFloorY;
            ThroneDoorZ = doorCenter.z;
            HallHalfWidth = 6.4f;
            HallApproachMaxZ = ThroneSeat.z - 3.7f;
            ThroneSeatCamPos = ThroneSeat + new Vector3(0f, 0.95f, 0.15f);
            ThroneLookTarget = new Vector3(0f, HallFloorY + 1.4f, ThroneDoorZ);

            // Giriş koridoru köprünün sonunu kapatır: rüyada yok.
            Transform vest = loc.Find("Vestibule");
            if (vest != null) vest.gameObject.SetActive(false);

            GradeLocation(loc.Root, new Color(0.70f, 0.66f, 0.86f), 0.4f, 0.45f);
            DisableAllColliders(loc.Root.transform);

            // Babanın tahtı, sivri altın kemer, platform ve halı kalır; geri kalan her şey yere batar.
            string[] dissolve =
            {
                "Hall_Shell", "Hall_Dome", "Colonnade", "Windows", "NC_Banners", "Panoplies", "Sedirs", "Candelabras",
                "Censers", "NC_Chandelier", "DoorPortal", "Door_L", "Door_R", "Seat_Emperor"
            };
            for (int i = 0; i < dissolve.Length; i++)
            {
                Transform t = loc.Find(dissolve[i]);
                if (t != null) RegisterDissolvePart(t);
            }

            // Eşik: köprünün bitişinden kapıya taş basamak
            float thresholdLen = Mathf.Max(0.6f, ThroneDoorZ + 0.1f - BridgeEndZ);
            AddPlatform(parent, "HallThreshold", PlatformKind.Solid, PlatformLook.StoneChunk,
                new Vector3(0f, HallFloorY - 0.35f, BridgeEndZ + thresholdLen * 0.5f), new Vector3(3.6f, 0.7f, thresholdLen));
            // Salon zemini: görüntüyü mekân verir; zemin batınca altından karanlık, cilalı bir taş belirir.
            AddPlatform(parent, "ThroneHallFloor", PlatformKind.Solid, PlatformLook.Hidden,
                new Vector3(0f, HallFloorY - 0.35f, ThroneDoorZ + 12.2f), new Vector3(13.4f, 0.7f, 24.6f));
            Part("DreamFloor", PrimitiveType.Cube, parent, new Vector3(0f, HallFloorY - 0.25f, ThroneDoorZ + 12.3f),
                Vector3.zero, new Vector3(15.2f, 0.3f, 24.8f), _stoneDark);

            // Ön duvar (kapı 3.2 m) ve yan duvarlar
            Blockers.Add(MakeBounds(-7.8f, -1.55f, HallFloorY - 0.5f, HallFloorY + 8f, ThroneDoorZ - 0.75f, ThroneDoorZ + 0.05f));
            Blockers.Add(MakeBounds(1.55f, 7.8f, HallFloorY - 0.5f, HallFloorY + 8f, ThroneDoorZ - 0.75f, ThroneDoorZ + 0.05f));

            // Kandiller: yalnızca tahtın iki yanı ve kapı içi yanar; pencereler soğuk.
            AddHallLight(parent, new Vector3(-2.0f, HallFloorY + 2.9f, ThroneDoorZ + 23.2f), 1.8f, 7f, false);
            AddHallLight(parent, new Vector3(2.0f, HallFloorY + 2.9f, ThroneDoorZ + 23.2f), 1.8f, 7f, false);
            AddHallLight(parent, new Vector3(-2.5f, HallFloorY + 2.3f, ThroneDoorZ + 17.9f), 1.3f, 6f, true);
            AddHallLight(parent, new Vector3(2.5f, HallFloorY + 2.3f, ThroneDoorZ + 17.9f), 1.3f, 6f, true);
            AddHallLight(parent, new Vector3(0f, HallFloorY + 3.2f, ThroneDoorZ + 2.0f), 1.0f, 6f, true);
            AddColdLight(parent, new Vector3(-5.5f, HallFloorY + 5f, ThroneDoorZ + 10f), 0.5f, 8f);
            AddColdLight(parent, new Vector3(5.5f, HallFloorY + 5f, ThroneDoorZ + 14f), 0.5f, 8f);
            return true;
        }

        private void BuildFallbackThroneHall(Transform z3)
        {
            ThroneDoorZ = 118f;
            HallHalfWidth = 9.8f;
            ThroneSeat = new Vector3(0f, 10.72f, 142.7f);
            HallApproachMaxZ = 139f;
            ThroneSeatCamPos = ThroneSeat + new Vector3(0f, 0.95f, 0.15f);
            ThroneLookTarget = new Vector3(0f, 10.8f, 120f);

            AddPlatform(z3, "ThroneHallFloor", PlatformKind.Solid, PlatformLook.StoneChunk,
                new Vector3(0f, 9.05f, 134.0f), new Vector3(22.0f, 0.7f, 33.0f));
            Part("ThroneCarpet", PrimitiveType.Cube, z3, new Vector3(0f, 9.42f, 131.5f), Vector3.zero, new Vector3(2.2f, 0.03f, 20.0f), _clothRed);

            // Platform (4 basamak) + babanın sedir-tahtı + arkasında sivri altın kemer (DivanRoom.py ile aynı düzen)
            for (int k = 0; k < 4; k++)
            {
                float y0 = 140.4f + 0.4f * k;
                float len = 146f - y0;
                Part("Step_" + k, PrimitiveType.Cube, z3, new Vector3(0f, 9.5f + 0.2f * k, y0 + len * 0.5f), Vector3.zero, new Vector3(10.4f, 0.2f, len), _stone);
            }
            Part("ThroneBase", PrimitiveType.Cube, z3, new Vector3(0f, 10.42f, 142.7f), Vector3.zero, new Vector3(3.0f, 0.44f, 1.5f), _woodDark);
            Part("ThroneCushion", PrimitiveType.Cube, z3, new Vector3(0f, 10.69f, 142.66f), Vector3.zero, new Vector3(2.66f, 0.14f, 1.24f), _clothRed);
            Part("ThroneBack", PrimitiveType.Cube, z3, new Vector3(0f, 11.3f, 143.4f), Vector3.zero, new Vector3(3.0f, 1.2f, 0.14f), _woodDark);
            BuildPointedArch(z3, new Vector3(0f, 10.2f, 145.6f), 5.0f, 6.6f, 0.6f, 0.5f, _gold, false);

            RegisterDissolvePart(Part("ThroneWall_L", PrimitiveType.Cube, z3, new Vector3(-11.0f, 14.0f, 134.0f), Vector3.zero, new Vector3(0.8f, 9.5f, 33.0f), _stoneDark).transform);
            RegisterDissolvePart(Part("ThroneWall_R", PrimitiveType.Cube, z3, new Vector3(11.0f, 14.0f, 134.0f), Vector3.zero, new Vector3(0.8f, 9.5f, 33.0f), _stoneDark).transform);
            RegisterDissolvePart(Part("ThroneWall_Back", PrimitiveType.Cube, z3, new Vector3(0f, 14.0f, 150.2f), Vector3.zero, new Vector3(22.8f, 9.5f, 0.8f), _stoneDark).transform);
            RegisterDissolvePart(Part("ThroneCeiling", PrimitiveType.Cube, z3, new Vector3(0f, 18.8f, 134.0f), Vector3.zero, new Vector3(22.8f, 0.7f, 33.0f), _stoneDark).transform);
            for (float z = 122f; z <= 138f; z += 4f)
            {
                RegisterDissolvePart(Part("Col_L_" + z, PrimitiveType.Cylinder, z3, new Vector3(-4f, 13.4f, z), Vector3.zero, new Vector3(0.84f, 4.0f, 0.84f), _stone).transform);
                RegisterDissolvePart(Part("Col_R_" + z, PrimitiveType.Cylinder, z3, new Vector3(4f, 13.4f, z), Vector3.zero, new Vector3(0.84f, 4.0f, 0.84f), _stone).transform);
            }
            AddHallLight(z3, new Vector3(-2.0f, 12.3f, 143.2f), 1.8f, 7f, false);
            AddHallLight(z3, new Vector3(2.0f, 12.3f, 143.2f), 1.8f, 7f, false);
            AddHallLight(z3, new Vector3(0f, 12.6f, 124f), 1.2f, 7f, true);
        }

        // ------------------------------------------------------------------
        // Babanın gölgesi: uzun, yüzsüz, elinde fener
        // ------------------------------------------------------------------
        private void BuildFatherShadow(Transform parent)
        {
            GameObject father = new GameObject("FatherShadow");
            father.transform.SetParent(parent, false);
            father.transform.position = new Vector3(0f, 0.05f, 18f);
            FatherTransform = father.transform;
            Transform f = father.transform;

            // Etek: yere değmeden dağılan duman
            AddFatherPart("HemMist", PrimitiveType.Cylinder, f, new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(1.05f, 0.05f, 1.05f), legs: true);
            AddFatherPart("RobeLow", PrimitiveType.Cylinder, f, new Vector3(0f, 0.62f, 0f), Vector3.zero, new Vector3(0.88f, 0.58f, 0.82f), legs: true);
            AddFatherPart("RobeMid", PrimitiveType.Cylinder, f, new Vector3(0f, 1.42f, 0f), Vector3.zero, new Vector3(0.70f, 0.34f, 0.62f), upper: true);
            AddFatherPart("Lap", PrimitiveType.Cube, f, new Vector3(0f, 0.22f, 0.32f), Vector3.zero, new Vector3(0.86f, 0.36f, 0.78f), lap: true);
            AddFatherPart("Chest", PrimitiveType.Cube, f, new Vector3(0f, 1.86f, 0f), Vector3.zero, new Vector3(0.66f, 0.42f, 0.42f), upper: true);
            AddFatherPart("Shoulders", PrimitiveType.Cube, f, new Vector3(0f, 2.08f, -0.02f), Vector3.zero, new Vector3(0.98f, 0.2f, 0.44f), upper: true);
            AddFatherPart("Mantle", PrimitiveType.Cube, f, new Vector3(0f, 1.35f, -0.24f), new Vector3(-4f, 0f, 0f), new Vector3(1.0f, 1.5f, 0.08f), upper: true);
            AddFatherPart("SleeveL", PrimitiveType.Cylinder, f, new Vector3(-0.47f, 1.62f, 0f), new Vector3(0f, 0f, -6f), new Vector3(0.2f, 0.46f, 0.2f), upper: true);
            AddFatherPart("SleeveR", PrimitiveType.Cylinder, f, new Vector3(0.45f, 1.66f, 0.16f), new Vector3(38f, 0f, 6f), new Vector3(0.2f, 0.44f, 0.2f), upper: true);
            AddFatherPart("Head", PrimitiveType.Sphere, f, new Vector3(0f, 2.36f, 0.02f), Vector3.zero, new Vector3(0.34f, 0.42f, 0.36f), upper: true, head: true);
            AddFatherPart("Kavuk", PrimitiveType.Cylinder, f, new Vector3(0f, 2.68f, 0f), Vector3.zero, new Vector3(0.42f, 0.2f, 0.42f), upper: true, head: true);
            AddFatherPart("KavukTop", PrimitiveType.Sphere, f, new Vector3(0f, 2.9f, 0f), Vector3.zero, new Vector3(0.44f, 0.3f, 0.44f), upper: true, head: true);

            // Arkada sallanan duman şeritleri
            for (int i = 0; i < 4; i++)
            {
                float x = -0.33f + i * 0.22f;
                AddFatherPart("Wisp_" + i, PrimitiveType.Cube, f, new Vector3(x, 0.55f, -0.42f), new Vector3(12f, 0f, 0f),
                    new Vector3(0.12f, 1.0f + (i % 2) * 0.3f, 0.04f), legs: true, wisp: true);
            }

            // Fener: sağ elde, öne doğru; hafifçe sallanır. Yolu ve babanın kenarlarını sıcak ışıkla çizer.
            _fatherLanternPivot = new GameObject("LanternPivot").transform;
            _fatherLanternPivot.SetParent(f, false);
            _fatherLanternPivot.localPosition = new Vector3(0.52f, 1.32f, 0.52f);
            AddFatherPart("LanternHandle", PrimitiveType.Cylinder, _fatherLanternPivot, new Vector3(0f, -0.12f, 0f), Vector3.zero, new Vector3(0.02f, 0.12f, 0.02f), upper: true, overrideMat: _ironMat);
            AddFatherPart("LanternCap", PrimitiveType.Cylinder, _fatherLanternPivot, new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(0.16f, 0.03f, 0.16f), upper: true, overrideMat: _ironMat);
            AddFatherPart("LanternGlass", PrimitiveType.Cylinder, _fatherLanternPivot, new Vector3(0f, -0.4f, 0f), Vector3.zero, new Vector3(0.13f, 0.12f, 0.13f), upper: true, overrideMat: _lanternGlass, emissive: true);
            AddFatherPart("LanternBase", PrimitiveType.Cylinder, _fatherLanternPivot, new Vector3(0f, -0.54f, 0f), Vector3.zero, new Vector3(0.17f, 0.025f, 0.17f), upper: true, overrideMat: _ironMat);

            GameObject lightGo = new GameObject("FatherLanternLight");
            lightGo.transform.SetParent(_fatherLanternPivot, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.4f, 0.05f);
            _fatherLight = lightGo.AddComponent<Light>();
            _fatherLight.type = LightType.Point;
            _fatherLight.color = new Color(1f, 0.64f, 0.32f);
            _fatherLight.intensity = FatherLightBase;
            _fatherLight.range = 9f;
            _fatherLight.shadows = LightShadows.Soft;
            FatherAuraLight = lightGo.transform;

            // 2D keçe Baba: aynı uzun boy (kavuk ucu ~3 m), yüzü seçilmeyen koyu siluet. Elindeki fener (ışığıyla) yolu
            // gösterdiği için görünür kalır; duman etek, cübbe, kavuk gizlenir. Görünürlük / oturma aşağıda aynalanır.
            _fatherFelt = FeltCharacters.Attach(f, FeltCharacterId.Baba, 3.0f, 0f, true, _fatherLanternPivot);
            if (_fatherFelt != null)
            {
                _fatherFeltBaseY = _fatherFelt.transform.localPosition.y;
                _fatherFelt.SetBrightness(FatherFeltBrightness);
                _fatherFelt.SetAlpha(FatherFeltAlpha);
            }
        }

        private void AddFatherPart(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale,
            bool legs = false, bool upper = false, bool lap = false, bool head = false, bool wisp = false, Material overrideMat = null, bool emissive = false)
        {
            Material inst = new Material(overrideMat != null ? overrideMat : _shadowMat);
            GameObject go = Part(name, type, parent, pos, euler, scale, inst);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && !emissive) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            _fatherParts.Add(new FatherPart
            {
                T = go.transform,
                BasePos = pos,
                BaseScale = scale,
                BaseRot = go.transform.localRotation,
                Mat = inst,
                BaseColor = inst.HasProperty("_BaseColor") ? inst.GetColor("_BaseColor") : inst.color,
                BaseEmission = inst.HasProperty("_EmissionColor") ? inst.GetColor("_EmissionColor") : Color.black,
                Emissive = emissive,
                Head = head,
                Legs = legs,
                Lap = lap,
                Upper = upper && parent == FatherTransform,
                Wisp = wisp
            });
            if (lap) go.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Sabah: şehzadenin odası
        // ------------------------------------------------------------------
        private void BuildMorningRoom(Transform parent)
        {
            parent.localPosition = Vector3.zero;
            UsingPrinceRoom = TryLoadPrinceRoom(parent);
            if (!UsingPrinceRoom) BuildFallbackMorningRoom(parent);
        }

        private bool TryLoadPrinceRoom(Transform parent)
        {
            GameObject holderGo = new GameObject("MorningPrinceRoom");
            holderGo.transform.SetParent(parent, false);
            holderGo.transform.localPosition = MorningRoomCenter;
            Transform holder = holderGo.transform;
            LoadedLocation loc = LocationLoader.Load("PrinceRoom", holder);

            Transform bed = loc.Marker("Bed");
            Transform approach = loc.Marker("BedApproach");
            if (loc.Root == null || bed == null || approach == null)
            {
                Destroy(holderGo);
                return false;
            }

            MorningBedEye = bed.position;
            MorningStand = Ground(approach.position);
            MorningBedLook = loc.MarkerPosition("BedLook", MorningBedEye + Vector3.up * 1.2f);
            Vector3 moonFloor = Ground(loc.MarkerPosition("MoonFloor", MorningStand + Vector3.right * 1.5f));
            Vector3 window = loc.MarkerPosition("Moon_East", moonFloor + Vector3.up * 2.4f);
            Vector3 niche = loc.MarkerPosition("Moon_Niche", MorningBedLook);

            // Çocukluk oyuncakları bu sabaha ait değil.
            Transform toy = loc.Find("ToyHorse");
            if (toy != null) toy.gameObject.SetActive(false);
            Transform sword = loc.Find("WoodenSword");
            if (sword != null) sword.gameObject.SetActive(false);
            DisableAllColliders(loc.Root.transform);

            // Taç, pencereden düşen sabah ışığının içinde
            Vector3 crownFloor = Vector3.Lerp(MorningStand, moonFloor, 0.78f);
            MorningCrownPos = BuildCrownStand(parent, crownFloor);

            AddMorningSun(parent, window, moonFloor, 4.2f, 9f, 70f, true);
            AddMorningSun(parent, niche, MorningBedEye, 1.6f, 4f, 80f, false);
            AddMorningFill(parent, Vector3.Lerp(MorningStand, MorningBedEye, 0.5f) + Vector3.up * 2.2f);
            return true;
        }

        private void BuildFallbackMorningRoom(Transform parent)
        {
            Transform room = new GameObject("MorningRoom_Fallback").transform;
            room.SetParent(parent, false);
            room.localPosition = MorningRoomCenter;

            Material plaster = Mat(new Color(0.86f, 0.79f, 0.66f), 0.1f);
            Material floorWood = Mat(new Color(0.46f, 0.32f, 0.20f), 0.25f);
            Material linen = Mat(new Color(0.93f, 0.89f, 0.80f), 0.08f);
            Material quilt = Mat(new Color(0.55f, 0.14f, 0.13f), 0.08f);
            Material woodM = Mat(new Color(0.34f, 0.22f, 0.13f), 0.25f);
            Material tile = Mat(new Color(0.16f, 0.50f, 0.52f), 0.55f);
            Material sky = Mat(new Color(0.95f, 0.88f, 0.72f), 0.1f, 0f, new Color(1.6f, 1.35f, 0.95f));

            Part("Floor", PrimitiveType.Cube, room, new Vector3(0f, -0.2f, 0f), Vector3.zero, new Vector3(10.4f, 0.4f, 10.4f), floorWood);
            Part("Ceiling", PrimitiveType.Cube, room, new Vector3(0f, 4.4f, 0f), Vector3.zero, new Vector3(10.4f, 0.4f, 10.4f), plaster);
            Part("Wall_W", PrimitiveType.Cube, room, new Vector3(-5.1f, 2.1f, 0f), Vector3.zero, new Vector3(0.4f, 4.4f, 10.4f), plaster);
            Part("Wall_E", PrimitiveType.Cube, room, new Vector3(5.1f, 2.1f, 0f), Vector3.zero, new Vector3(0.4f, 4.4f, 10.4f), plaster);
            Part("Wall_S", PrimitiveType.Cube, room, new Vector3(0f, 2.1f, -5.1f), Vector3.zero, new Vector3(10.4f, 4.4f, 0.4f), plaster);
            Part("Wall_N_L", PrimitiveType.Cube, room, new Vector3(-3.3f, 2.1f, 5.1f), Vector3.zero, new Vector3(3.8f, 4.4f, 0.4f), plaster);
            Part("Wall_N_R", PrimitiveType.Cube, room, new Vector3(3.3f, 2.1f, 5.1f), Vector3.zero, new Vector3(3.8f, 4.4f, 0.4f), plaster);
            Part("Wall_N_Bot", PrimitiveType.Cube, room, new Vector3(0f, 0.6f, 5.1f), Vector3.zero, new Vector3(3.2f, 1.2f, 0.4f), plaster);
            Part("Wall_N_Top", PrimitiveType.Cube, room, new Vector3(0f, 3.8f, 5.1f), Vector3.zero, new Vector3(3.2f, 1.2f, 0.4f), plaster);
            Part("MorningSkyPane", PrimitiveType.Cube, room, new Vector3(0f, 2.2f, 5.35f), Vector3.zero, new Vector3(3.1f, 2.2f, 0.1f), sky);
            Part("TileBand_W", PrimitiveType.Cube, room, new Vector3(-4.88f, 1.1f, 0f), Vector3.zero, new Vector3(0.04f, 0.25f, 10f), tile);
            Part("RoomRug", PrimitiveType.Cube, room, new Vector3(0.6f, 0.02f, 0.4f), Vector3.zero, new Vector3(4.2f, 0.04f, 5.4f), quilt);

            Part("BedFrame", PrimitiveType.Cube, room, new Vector3(-2.6f, 0.2f, -1.6f), Vector3.zero, new Vector3(2.4f, 0.4f, 3.4f), woodM);
            Part("BedMattress", PrimitiveType.Cube, room, new Vector3(-2.6f, 0.5f, -1.6f), Vector3.zero, new Vector3(2.2f, 0.2f, 3.2f), linen);
            Part("BedQuilt", PrimitiveType.Cube, room, new Vector3(-2.6f, 0.62f, -1.0f), Vector3.zero, new Vector3(2.25f, 0.08f, 2.1f), quilt);
            Part("BedPillow", PrimitiveType.Cube, room, new Vector3(-2.6f, 0.7f, -2.75f), Vector3.zero, new Vector3(1.5f, 0.18f, 0.65f), linen);

            MorningBedEye = MorningBedEyePos;
            MorningStand = MorningStandPos;
            MorningBedLook = MorningRoomCenter + new Vector3(-1.2f, 3.4f, 1.2f);
            Vector3 window = MorningRoomCenter + new Vector3(0f, 2.6f, 4.6f);
            Vector3 sunFloor = MorningRoomCenter + new Vector3(1.6f, 0f, 1.8f);
            MorningCrownPos = BuildCrownStand(parent, MorningRoomCenter + new Vector3(2.8f, 0f, 1.8f));
            AddMorningSun(parent, window, sunFloor, 4.2f, 10f, 75f, true);
            AddMorningFill(parent, MorningRoomCenter + new Vector3(0f, 3f, 0f));
        }

        private Vector3 BuildCrownStand(Transform parent, Vector3 floorPos)
        {
            Material standWood = Mat(new Color(0.36f, 0.23f, 0.13f), 0.3f);
            Material cushion = Mat(new Color(0.55f, 0.12f, 0.13f), 0.1f);
            Material crownGold = Mat(new Color(0.92f, 0.76f, 0.38f), 0.7f, 0.8f);
            Material jewel = Mat(new Color(0.55f, 0.06f, 0.08f), 0.8f, 0f, new Color(0.25f, 0.02f, 0.03f));

            Transform st = new GameObject("CrownStand").transform;
            st.SetParent(parent, false);
            st.position = floorPos;
            Part("Stand", PrimitiveType.Cube, st, new Vector3(0f, 0.5f, 0f), Vector3.zero, new Vector3(0.55f, 1.0f, 0.55f), standWood);
            Part("StandTop", PrimitiveType.Cube, st, new Vector3(0f, 1.02f, 0f), Vector3.zero, new Vector3(0.66f, 0.05f, 0.66f), standWood);
            Part("Cushion", PrimitiveType.Cube, st, new Vector3(0f, 1.1f, 0f), Vector3.zero, new Vector3(0.5f, 0.12f, 0.5f), cushion);
            Part("CrownBand", PrimitiveType.Cylinder, st, new Vector3(0f, 1.25f, 0f), Vector3.zero, new Vector3(0.3f, 0.07f, 0.3f), crownGold);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Part("Point_" + i, PrimitiveType.Cube, st, new Vector3(Mathf.Cos(a) * 0.13f, 1.37f, Mathf.Sin(a) * 0.13f),
                    new Vector3(0f, -a * Mathf.Rad2Deg, 0f), new Vector3(0.04f, 0.12f, 0.07f), crownGold);
            }
            Part("Jewel", PrimitiveType.Sphere, st, new Vector3(0f, 1.27f, 0.15f), Vector3.zero, Vector3.one * 0.05f, jewel);
            return floorPos + new Vector3(0f, 1.3f, 0f);
        }

        private void AddMorningSun(Transform parent, Vector3 from, Vector3 target, float intensity, float range, float angle, bool shadows)
        {
            GameObject go = new GameObject("MorningSun");
            go.transform.SetParent(parent, false);
            go.transform.position = from;
            Vector3 d = target - from;
            if (d.sqrMagnitude < 0.01f) d = Vector3.down;
            go.transform.rotation = Quaternion.LookRotation(d.normalized);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.88f, 0.68f);
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        private void AddMorningFill(Transform parent, Vector3 pos)
        {
            GameObject go = new GameObject("MorningFill");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.93f, 0.82f);
            l.intensity = 0.9f;
            l.range = 7f;
            l.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------
        // Güvenli noktalar (düşünce dönülen yerler)
        // ------------------------------------------------------------------
        private void BuildSafePoints()
        {
            SafePoints.Add(new SafePoint { Pos = StartSpawn, Yaw = 0f, Zone = 0, ActivateZ = -100f });
            SafePoints.Add(new SafePoint { Pos = new Vector3(0f, 0.02f, 23.4f), Yaw = 0f, Zone = 0, ActivateZ = 22.2f });
            SafePoints.Add(new SafePoint { Pos = new Vector3(0f, 0.02f, 37.6f), Yaw = 0f, Zone = 0, ActivateZ = 36.2f });
            SafePoints.Add(new SafePoint { Pos = new Vector3(0f, 4.22f, 45.2f), Yaw = 0f, Zone = 1, ActivateZ = 43.6f });
            SafePoints.Add(new SafePoint { Pos = new Vector3(0f, 4.22f, 66.6f), Yaw = 0f, Zone = 1, ActivateZ = 65.8f });
            SafePoints.Add(new SafePoint { Pos = new Vector3(0f, 5.42f, 83.4f), Yaw = 0f, Zone = 1, ActivateZ = 82.6f });
            SafePoints.Add(new SafePoint { Pos = new Vector3(0f, 9.42f, 90.0f), Yaw = 0f, Zone = 2, ActivateZ = 88.4f });
            SafePoints.Add(new SafePoint { Pos = new Vector3(0f, 9.42f, 107.0f), Yaw = 0f, Zone = 2, ActivateZ = 106.4f });
        }

        // ==================================================================
        // Yapı taşları
        // ==================================================================

        private void AddPlatform(Transform parent, string name, PlatformKind kind, PlatformLook look, Vector3 center, Vector3 size)
        {
            Transform g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.localPosition = center;

            ParkourPlatform p = new ParkourPlatform
            {
                Kind = kind,
                Center = center,
                HalfExtents = size * 0.5f,
                Visual = g,
                BasePos = center,
                Zone = _buildZone,
                Wooden = look == PlatformLook.WoodDeck || look == PlatformLook.WoodPlanks || look == PlatformLook.Beam,
                WarnDuration = 0.9f
            };

            List<Renderer> trims = new List<Renderer>();
            float hy = size.y * 0.5f;
            System.Random rng = new System.Random(name.GetHashCode());

            switch (look)
            {
                case PlatformLook.Hidden:
                    break;

                case PlatformLook.StoneChunk:
                    Part("Top", PrimitiveType.Cube, g, Vector3.zero, Vector3.zero, size, _stone);
                    Rubble(g, size, rng);
                    break;

                case PlatformLook.WoodDeck:
                {
                    Part("Joists", PrimitiveType.Cube, g, new Vector3(0f, -hy * 0.4f, 0f), Vector3.zero, new Vector3(size.x * 0.96f, size.y * 0.6f, size.z * 0.96f), _woodDark);
                    int planks = Mathf.Max(3, Mathf.RoundToInt(size.x / 0.42f));
                    float w = size.x / planks;
                    for (int i = 0; i < planks; i++)
                    {
                        float x = -size.x * 0.5f + w * (i + 0.5f);
                        Part("Plank_" + i, PrimitiveType.Cube, g, new Vector3(x, hy - 0.06f, 0f), Vector3.zero,
                            new Vector3(w - 0.035f, 0.12f, size.z - (float)rng.NextDouble() * 0.3f), (i % 3 == 1) ? _woodPale : _wood);
                    }
                    break;
                }

                case PlatformLook.WoodPlanks:
                {
                    // Kopmuş kalaslar: arası açık, uçları kırık; altlarında iki taşıyıcı.
                    int planks = 5;
                    float w = size.x / planks;
                    for (int i = 0; i < planks; i++)
                    {
                        float x = -size.x * 0.5f + w * (i + 0.5f);
                        float len = size.z - (float)rng.NextDouble() * 0.45f;
                        float tilt = ((float)rng.NextDouble() - 0.5f) * 3f;
                        Part("Plank_" + i, PrimitiveType.Cube, g, new Vector3(x, hy - 0.07f, ((float)rng.NextDouble() - 0.5f) * 0.2f),
                            new Vector3(tilt, 0f, ((float)rng.NextDouble() - 0.5f) * 2f), new Vector3(w - 0.07f, 0.14f, len), (i % 2 == 0) ? _wood : _woodPale);
                    }
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Part("Bearer_" + s, PrimitiveType.Cube, g, new Vector3(0f, hy - 0.22f, s * size.z * 0.3f), Vector3.zero,
                            new Vector3(size.x * 0.92f, 0.16f, 0.2f), _woodDark);
                    }
                    break;
                }

                case PlatformLook.Beam:
                {
                    Part("Beam", PrimitiveType.Cube, g, new Vector3(0f, hy - 0.2f, 0f), Vector3.zero, new Vector3(size.x * 0.7f, 0.4f, size.z), _woodDark);
                    Part("BeamTop", PrimitiveType.Cube, g, new Vector3(0f, hy - 0.03f, 0f), Vector3.zero, new Vector3(size.x * 0.82f, 0.06f, size.z - 0.1f), _wood);
                    for (int i = 0; i < 5; i++)
                    {
                        float z = -size.z * 0.5f + size.z * (i + 0.5f) / 5f;
                        Part("Peg_" + i, PrimitiveType.Cube, g, new Vector3(0f, hy - 0.42f, z), new Vector3(0f, 0f, 0f), new Vector3(size.x * 1.1f, 0.1f, 0.12f), _woodDark);
                    }
                    break;
                }

                case PlatformLook.CrackedStone:
                {
                    // 2x2 çatlak taş levha, aralarında koyu yarıklar
                    float gx = 0.05f;
                    for (int ix = 0; ix < 2; ix++)
                    {
                        for (int iz = 0; iz < 2; iz++)
                        {
                            float sx = size.x * 0.5f - gx;
                            float sz = size.z * 0.5f - gx;
                            Vector3 pos = new Vector3((ix - 0.5f) * size.x * 0.5f, ((float)rng.NextDouble() - 0.5f) * 0.03f, (iz - 0.5f) * size.z * 0.5f);
                            Part("Slab_" + ix + iz, PrimitiveType.Cube, g, pos,
                                new Vector3(((float)rng.NextDouble() - 0.5f) * 2.5f, 0f, ((float)rng.NextDouble() - 0.5f) * 2.5f),
                                new Vector3(sx, size.y, sz), (ix + iz) % 2 == 0 ? _stone : _stoneDark);
                        }
                    }
                    Part("Core", PrimitiveType.Cube, g, new Vector3(0f, -0.05f, 0f), Vector3.zero, new Vector3(size.x - 0.1f, size.y * 0.8f, size.z - 0.1f), _rubble);
                    Rubble(g, size, rng);
                    break;
                }

                case PlatformLook.BridgeStone:
                {
                    Part("Deck", PrimitiveType.Cube, g, Vector3.zero, Vector3.zero, size, _stone);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Part("Curb_" + s, PrimitiveType.Cube, g, new Vector3(s * (size.x * 0.5f - 0.08f), hy + 0.06f, 0f), Vector3.zero,
                            new Vector3(0.16f, 0.12f, size.z), _stoneDark);
                    }
                    Part("Under", PrimitiveType.Cube, g, new Vector3(0f, -hy - 0.25f, 0f), Vector3.zero, new Vector3(size.x * 0.7f, 0.5f, size.z * 0.9f), _rubble);
                    break;
                }
            }

            // Kenar ışıkları: atlanacak ön/arka kenarlar ince, sönük bir çizgiyle belli olur (sağlam = sıcak, çökecek = soğuk).
            if (look != PlatformLook.Hidden)
            {
                Material trimMat = kind == PlatformKind.Crumbling ? _trimCold : _trimWarm;
                float tw = size.x * (kind == PlatformKind.NarrowBridge ? 0.9f : 0.94f);
                for (int s = -1; s <= 1; s += 2)
                {
                    GameObject t = Part("EdgeTrim_" + s, PrimitiveType.Cube, g, new Vector3(0f, hy + 0.005f, s * (size.z * 0.5f - 0.03f)),
                        Vector3.zero, new Vector3(tw, 0.025f, 0.05f), trimMat);
                    trims.Add(t.GetComponent<Renderer>());
                }
            }

            // Çökecek zeminin altından dökülecek toz / kıymık parçaları
            if (kind == PlatformKind.Crumbling)
            {
                int n = 7;
                p.Chips = new Transform[n];
                p.ChipBase = new Vector3[n];
                p.ChipT = new float[n];
                for (int i = 0; i < n; i++)
                {
                    Vector3 cp = new Vector3(((float)rng.NextDouble() - 0.5f) * size.x * 0.8f, -hy - 0.05f, ((float)rng.NextDouble() - 0.5f) * size.z * 0.8f);
                    float cs = 0.05f + (float)rng.NextDouble() * 0.08f;
                    GameObject chip = Part("Chip_" + i, PrimitiveType.Cube, g, cp, new Vector3(0f, (float)rng.NextDouble() * 90f, 20f), Vector3.one * cs,
                        p.Wooden ? _woodPale : _chipMat);
                    chip.SetActive(false);
                    p.Chips[i] = chip.transform;
                    p.ChipBase[i] = cp;
                    p.ChipT[i] = -(float)rng.NextDouble();
                }
            }

            p.Trims = trims.ToArray();
            Platforms.Add(p);
        }

        private void Rubble(Transform g, Vector3 size, System.Random rng)
        {
            // Altında asılı kalmış, giderek daralan moloz: platform havada kopmuş bir parça gibi okunur.
            float hy = size.y * 0.5f;
            Vector3 s1 = new Vector3(size.x * 0.78f, 0.7f, size.z * 0.78f);
            Part("Rubble_1", PrimitiveType.Cube, g, new Vector3(0f, -hy - 0.32f, 0f), new Vector3(0f, ((float)rng.NextDouble() - 0.5f) * 6f, 0f), s1, _rubble);
            Vector3 s2 = new Vector3(size.x * 0.45f, 0.9f, size.z * 0.45f);
            Part("Rubble_2", PrimitiveType.Cube, g, new Vector3(((float)rng.NextDouble() - 0.5f) * 0.4f, -hy - 1.05f, ((float)rng.NextDouble() - 0.5f) * 0.4f),
                new Vector3(((float)rng.NextDouble() - 0.5f) * 8f, (float)rng.NextDouble() * 40f, ((float)rng.NextDouble() - 0.5f) * 8f), s2, _rubble);
            if (size.x * size.z > 12f)
            {
                Vector3 s3 = new Vector3(size.x * 0.2f, 1.0f, size.z * 0.2f);
                Part("Rubble_3", PrimitiveType.Cube, g, new Vector3(0f, -hy - 1.85f, 0f), new Vector3(0f, 25f, 6f), s3, _rubble);
            }
        }

        private void TopDressing(Transform parent, Vector3 topCenter, Vector2 size, Material m)
        {
            Part("Dressing", PrimitiveType.Cube, parent, topCenter + new Vector3(0f, 0.01f, 0f), Vector3.zero, new Vector3(size.x, 0.02f, size.y), m);
        }

        private void HayBale(Transform parent, Vector3 floor, float yaw)
        {
            Part("HayBale", PrimitiveType.Cube, parent, floor + new Vector3(0f, 0.225f, 0f), new Vector3(0f, yaw, 0f), new Vector3(1.0f, 0.45f, 0.5f), _straw);
        }

        private void FencePiece(Transform parent, Vector3 floor, float yaw, float length)
        {
            Transform f = new GameObject("Fence").transform;
            f.SetParent(parent, false);
            f.localPosition = floor;
            f.localEulerAngles = new Vector3(0f, yaw, 2f);
            Part("PostA", PrimitiveType.Cube, f, new Vector3(-length * 0.5f, 0.6f, 0f), Vector3.zero, new Vector3(0.16f, 1.2f, 0.16f), _woodDark);
            Part("PostB", PrimitiveType.Cube, f, new Vector3(length * 0.5f, 0.5f, 0f), new Vector3(0f, 0f, -12f), new Vector3(0.16f, 1.0f, 0.16f), _woodDark);
            Part("RailA", PrimitiveType.Cube, f, new Vector3(0f, 0.95f, 0f), new Vector3(0f, 0f, -3f), new Vector3(length, 0.12f, 0.07f), _wood);
            Part("RailB", PrimitiveType.Cube, f, new Vector3(-0.3f, 0.5f, 0f), Vector3.zero, new Vector3(length * 0.7f, 0.12f, 0.07f), _wood);
        }

        private void TrainingDummy(Transform parent, Vector3 floor)
        {
            Transform d = new GameObject("Dummy").transform;
            d.SetParent(parent, false);
            d.localPosition = floor;
            d.localEulerAngles = new Vector3(0f, -90f, 3f);
            Part("Post", PrimitiveType.Cube, d, new Vector3(0f, 0.7f, 0f), Vector3.zero, new Vector3(0.18f, 1.2f, 0.18f), _woodDark);
            Part("Torso", PrimitiveType.Cube, d, new Vector3(0f, 1.35f, 0f), Vector3.zero, new Vector3(0.5f, 0.75f, 0.3f), _shadowMat);
            Part("Arms", PrimitiveType.Cube, d, new Vector3(0f, 1.6f, 0f), Vector3.zero, new Vector3(1.4f, 0.14f, 0.16f), _woodDark);
            Part("Head", PrimitiveType.Sphere, d, new Vector3(0f, 2.0f, 0f), Vector3.zero, new Vector3(0.4f, 0.44f, 0.4f), _shadowMat);
        }

        private void ArcheryTarget(Transform parent, Vector3 floor)
        {
            Transform t = new GameObject("Target").transform;
            t.SetParent(parent, false);
            t.localPosition = floor;
            Part("Leg", PrimitiveType.Cube, t, new Vector3(0f, 0.8f, 0f), Vector3.zero, new Vector3(0.12f, 1.5f, 0.12f), _woodDark);
            Part("Straw", PrimitiveType.Cylinder, t, new Vector3(0.1f, 1.35f, 0f), new Vector3(0f, 0f, 90f), new Vector3(1.3f, 0.08f, 1.3f), _straw);
            Part("Ring", PrimitiveType.Cylinder, t, new Vector3(0.16f, 1.35f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.68f, 0.02f, 0.68f), _clothRed);
        }

        private void BuildPointedArch(Transform parent, Vector3 pos, float width, float height, float depth, float thick, Material m, bool broken, float yaw = 0f)
        {
            // L.arch(pointed=True) ile aynı profil: iki ayak + iki eğik kol tepede buluşur.
            Transform a = new GameObject("PointedArch").transform;
            a.SetParent(parent, false);
            a.localPosition = pos;
            a.localEulerAngles = new Vector3(0f, yaw, 0f);
            float half = width * 0.5f;
            float spring = Mathf.Max(height - half, height * 0.4f);
            for (int s = -1; s <= 1; s += 2)
            {
                if (broken && s > 0)
                {
                    Part("Leg_" + s, PrimitiveType.Cube, a, new Vector3(s * (half + thick * 0.5f), spring * 0.35f, 0f), Vector3.zero, new Vector3(thick, spring * 0.7f, depth), m);
                    continue;
                }
                Part("Leg_" + s, PrimitiveType.Cube, a, new Vector3(s * (half + thick * 0.5f), spring * 0.5f, 0f), Vector3.zero, new Vector3(thick, spring, depth), m);
                float rise = height - spring;
                float len = Mathf.Sqrt(half * half + rise * rise) + thick * 0.6f;
                float ang = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
                // Ayağın tepesinden (±half, spring) tepeye (0, height) uzanan kol.
                Part("Arm_" + s, PrimitiveType.Cube, a, new Vector3(s * half * 0.5f, spring + rise * 0.5f, 0f),
                    new Vector3(0f, 0f, -s * ang), new Vector3(len, thick, depth), m);
            }
        }

        private void AddClimbWall(Transform parent, string name, float faceCenterX, float faceZ, float halfWidth, float bottomY, float topY, Vector3 topLandingPos)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);

            float h = topY - bottomY;
            Part("WallBody", PrimitiveType.Cube, group, new Vector3(faceCenterX, bottomY + h * 0.5f, faceZ + 0.5f), Vector3.zero,
                new Vector3(halfWidth * 2.2f, h, 0.9f), _stone);
            // Taş sıraları (yatay derz)
            for (int i = 1; i < Mathf.RoundToInt(h / 0.6f); i++)
            {
                Part("Course_" + i, PrimitiveType.Cube, group, new Vector3(faceCenterX, bottomY + i * 0.6f, faceZ + 0.04f), Vector3.zero,
                    new Vector3(halfWidth * 2.18f, 0.035f, 0.02f), _stoneDark);
            }
            // Çıkıntılı tutamak taşları (şaşırtmalı); hafif sıcak parıltı yolu gösterir.
            int rows = Mathf.Max(3, Mathf.RoundToInt(h / 0.62f));
            for (int i = 0; i < rows; i++)
            {
                float y = bottomY + 0.45f + i * ((h - 0.75f) / Mathf.Max(1, rows - 1));
                float off = (i % 2 == 0) ? -0.45f : 0.45f;
                for (int k = -1; k <= 1; k += 2)
                {
                    GameObject hold = Part("Hold_" + i + "_" + k, PrimitiveType.Cube, group,
                        new Vector3(faceCenterX + off + k * 0.55f, y, faceZ - 0.06f), new Vector3(0f, 0f, k * 6f),
                        new Vector3(0.36f, 0.12f, 0.16f), i % 2 == 0 ? _trimWarm : _stone);
                    hold.name = "Hold";
                }
            }
            // Üst kenar ışığı + tepede fener
            Part("TopTrim", PrimitiveType.Cube, group, new Vector3(faceCenterX, topY + 0.012f, faceZ + 0.06f), Vector3.zero,
                new Vector3(halfWidth * 2.1f, 0.025f, 0.05f), _trimWarm);
            AddLantern(group, new Vector3(faceCenterX + halfWidth + 0.2f, topY, faceZ + 0.5f), false, 1.6f, 6.5f);

            ClimbWalls.Add(new ClimbWall
            {
                FaceCenter = new Vector3(faceCenterX, bottomY + h * 0.5f, faceZ),
                HalfWidth = halfWidth,
                BottomY = bottomY,
                TopY = topY,
                FaceZ = faceZ,
                TopLandingPos = topLandingPos
            });
        }

        private void AddFallingHazard(Transform parent, string name, Vector3 groundCenter, float radius, float topY,
            float cycleDuration, float phaseOffset, bool timber)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);

            // Düşen gövde: talim kirişi (zincirle asılı) ya da sivri kemerden kopmuş taş blok
            Transform body = new GameObject("FallingBody").transform;
            body.SetParent(group, false);
            body.localPosition = new Vector3(groundCenter.x, topY, groundCenter.z);
            if (timber)
            {
                Part("Timber", PrimitiveType.Cube, body, Vector3.zero, new Vector3(0f, 18f, 4f), new Vector3(radius * 2.2f, 0.42f, 0.48f), _woodDark);
                Part("Cross", PrimitiveType.Cube, body, new Vector3(0f, -0.1f, 0f), new Vector3(0f, 72f, -3f), new Vector3(radius * 1.4f, 0.32f, 0.36f), _wood);
                Part("Band", PrimitiveType.Cube, body, new Vector3(0f, 0f, 0f), new Vector3(0f, 18f, 0f), new Vector3(0.14f, 0.48f, 0.54f), _ironMat);
            }
            else
            {
                Part("Block", PrimitiveType.Cube, body, Vector3.zero, new Vector3(4f, 14f, -3f), new Vector3(radius * 1.35f, 1.1f, radius * 1.2f), _stone);
                Part("ArchShard", PrimitiveType.Cube, body, new Vector3(0.2f, 0.62f, 0f), new Vector3(0f, 14f, 32f), new Vector3(radius * 0.9f, 0.42f, radius * 0.8f), _cobalt);
            }
            Part("Chain", PrimitiveType.Cylinder, body, new Vector3(0f, 12.6f, 0f), Vector3.zero, new Vector3(0.05f, 12.4f, 0.05f), _chainMat);

            // Yere düşen gölge (yaklaştıkça büyür ve koyulaşır) + çevresinde sönük sıcak halka
            Material shadowInst = new Material(_stoneDark);
            GameObject shadow = Part("DropShadow", PrimitiveType.Cylinder, group,
                new Vector3(groundCenter.x, groundCenter.y + 0.02f, groundCenter.z), Vector3.zero,
                new Vector3(radius * 1.7f, 0.006f, radius * 1.7f), shadowInst);

            Material rimInst = new Material(_trimWarm);
            Transform rim = new GameObject("DropRim").transform;
            rim.SetParent(group, false);
            rim.localPosition = new Vector3(groundCenter.x, groundCenter.y + 0.025f, groundCenter.z);
            const int seg = 14;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                float segLen = 2f * Mathf.PI * radius / seg * 0.55f;
                Part("RimSeg_" + i, PrimitiveType.Cube, rim, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius),
                    new Vector3(0f, -a * Mathf.Rad2Deg + 90f, 0f), new Vector3(segLen, 0.012f, 0.05f), rimInst);
            }

            // Düşmeden önce kirişten süzülen toz
            int dn = 5;
            Transform[] dust = new Transform[dn];
            float[] dustT = new float[dn];
            for (int i = 0; i < dn; i++)
            {
                GameObject d = Part("Dust_" + i, PrimitiveType.Cube, group, Vector3.zero, new Vector3(0f, i * 37f, 15f), Vector3.one * 0.06f, _chipMat);
                d.SetActive(false);
                dust[i] = d.transform;
                dustT[i] = -i * 0.18f;
            }

            Hazards.Add(new FallingHazard
            {
                DropCenter = groundCenter,
                Radius = radius,
                TopY = topY,
                GroundY = groundCenter.y,
                CycleDuration = cycleDuration,
                PhaseOffset = phaseOffset,
                FallingBody = body,
                WarningRing = shadow.GetComponent<Renderer>(),
                Zone = _buildZone,
                Clock = phaseOffset,
                Rim = rim,
                RimMat = rimInst,
                ShadowMat = shadowInst,
                Dust = dust,
                DustT = dustT
            });
        }

        private void AddLantern(Transform parent, Vector3 pos, bool hanging, float intensity, float range)
        {
            Transform l = new GameObject("Lantern").transform;
            l.SetParent(parent, false);
            l.position = pos;

            float glassY;
            if (hanging)
            {
                Part("Chain", PrimitiveType.Cylinder, l, new Vector3(0f, 2.6f, 0f), Vector3.zero, new Vector3(0.025f, 2.5f, 0.025f), _chainMat);
                glassY = -0.05f;
            }
            else
            {
                // Taş kaide + ince direk (yerde duran fener)
                Part("Base", PrimitiveType.Cube, l, new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.36f, 0.24f, 0.36f), _stoneDark);
                Part("Pole", PrimitiveType.Cylinder, l, new Vector3(0f, 0.75f, 0f), Vector3.zero, new Vector3(0.05f, 0.55f, 0.05f), _ironMat);
                glassY = 1.42f;
            }
            Part("Cap", PrimitiveType.Cylinder, l, new Vector3(0f, glassY + 0.16f, 0f), Vector3.zero, new Vector3(0.22f, 0.04f, 0.22f), _ironMat);
            Part("Glass", PrimitiveType.Cylinder, l, new Vector3(0f, glassY, 0f), Vector3.zero, new Vector3(0.16f, 0.13f, 0.16f), _lanternGlass);
            Part("Foot", PrimitiveType.Cylinder, l, new Vector3(0f, glassY - 0.15f, 0f), Vector3.zero, new Vector3(0.2f, 0.03f, 0.2f), _ironMat);

            GameObject lightGo = new GameObject("LanternLight");
            lightGo.transform.SetParent(l, false);
            lightGo.transform.localPosition = new Vector3(0f, glassY, 0f);
            Light li = lightGo.AddComponent<Light>();
            li.type = LightType.Point;
            li.color = LanternColor;
            li.intensity = intensity;
            li.range = range;
            li.shadows = LightShadows.None;
            _lanterns.Add(new Flicker { L = li, Base = intensity, Seed = Random.value * 50f });
        }

        private void AddHallLight(Transform parent, Vector3 pos, float intensity, float range, bool dissolvesWithHall)
        {
            GameObject go = new GameObject("HallCandleLight");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light li = go.AddComponent<Light>();
            li.type = LightType.Point;
            li.color = new Color(1f, 0.66f, 0.36f);
            li.intensity = intensity;
            li.range = range;
            li.shadows = LightShadows.None;
            _lanterns.Add(new Flicker { L = li, Base = intensity, Seed = Random.value * 50f, HallLight = dissolvesWithHall });
        }

        private void AddColdLight(Transform parent, Vector3 pos, float intensity, float range)
        {
            GameObject go = new GameObject("ColdLight");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light li = go.AddComponent<Light>();
            li.type = LightType.Point;
            li.color = ColdColor;
            li.intensity = intensity;
            li.range = range;
            li.shadows = LightShadows.None;
        }

        private void RegisterDissolvePart(Transform t)
        {
            _throneDissolveParts.Add(t);
            _thronePartBasePos.Add(t.position);
        }

        private static Bounds MakeBounds(float x0, float x1, float y0, float y1, float z0, float z1)
        {
            Bounds b = new Bounds();
            b.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
            return b;
        }

        private static Vector3 Ground(Vector3 p)
        {
            p.y = MorningRoomCenter.y;
            return p;
        }

        // ------------------------------------------------------------------
        // Yüklenen mekânları rüyaya uyarlama
        // ------------------------------------------------------------------

        /// <summary>Adı verilen öneklerle başlayanlar kalır; kalmayan ve görüntüsü olan her şey kapanır (iç içe gruplar taranır).</summary>
        private static void KeepOnly(Transform root, string[] keepPrefixes)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                bool keep = false;
                for (int k = 0; k < keepPrefixes.Length; k++)
                {
                    if (c.name.StartsWith(keepPrefixes[k])) { keep = true; break; }
                }
                if (keep) continue;
                if (c.GetComponent<Renderer>() != null) c.gameObject.SetActive(false);
                else if (c.childCount > 0) KeepOnly(c, keepPrefixes);
            }
        }

        /// <summary>
        /// Mekân malzemelerini rüya paletine çeker: renk soldurulur ve mor-laciverte kaydırılır; pencere / cam ışıkları soğuk
        /// ve sönük, alev / mum ışıkları sıcak kalır. Her ortak malzemeden bir kopya yapılır (paylaşılan asset değişmez).
        /// </summary>
        private static void GradeLocation(GameObject root, Color tint, float saturation, float emissionScale)
        {
            Dictionary<Material, Material> map = new Dictionary<Material, Material>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material src = mats[i];
                    if (src == null) continue;
                    if (!map.TryGetValue(src, out Material dst))
                    {
                        dst = new Material(src);
                        dst.name = src.name + "_Dream";
                        string n = src.name.ToLowerInvariant();
                        bool flame = n.Contains("candle") || n.Contains("flame") || n.Contains("fire");
                        bool cold = n.Contains("window") || n.Contains("glow") || n.Contains("water");
                        if (dst.HasProperty("_BaseColor")) dst.SetColor("_BaseColor", Grade(dst.GetColor("_BaseColor"), tint, saturation));
                        else if (dst.HasProperty("_Color")) dst.color = Grade(dst.color, tint, saturation);
                        if (dst.HasProperty("_EmissionColor"))
                        {
                            Color e = dst.GetColor("_EmissionColor");
                            if (flame) e *= 0.8f;
                            else if (cold) e = new Color(e.r * 0.18f, e.g * 0.2f, e.b * 0.42f, e.a) * emissionScale * 2f;
                            else e *= emissionScale;
                            dst.SetColor("_EmissionColor", e);
                        }
                        if (dst.HasProperty("_Smoothness")) dst.SetFloat("_Smoothness", Mathf.Min(dst.GetFloat("_Smoothness"), 0.45f));
                        map[src] = dst;
                    }
                    mats[i] = dst;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static Color Grade(Color c, Color tint, float saturation)
        {
            float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            Color g = Color.Lerp(new Color(l, l, l, c.a), c, saturation);
            return new Color(g.r * tint.r, g.g * tint.g, g.b * tint.b, c.a);
        }

        /// <summary>Canlıları kımıldamayan gölgelere çevirir (rengini neredeyse siyaha çeker).</summary>
        /// <summary>
        /// Ahırdaki atlar ve taylar 2D keçe rig olarak, Ahır sahnesindeki gibi bölmede koridora yan dönük ve hafif çapraz;
        /// rüyada kımıldamayan gölgeler oldukları için neredeyse siyah ve yarı saydam (3D gölge figürler gizlenir).
        /// </summary>
        private void FeltShadowHorses(LoadedLocation loc)
        {
            Transform h1 = loc.Find("Horse_01"), h2 = loc.Find("Horse_02"), h3 = loc.Find("Horse_03");
            if (h1 == null || h2 == null || h3 == null) return;
            // Koridor ekseni: Horse_01 (sol, ilk bölme) → Horse_02 (sol, son bölme); orta çizgi: Horse_01 ile karşısındaki Horse_03 arası.
            Vector3 aisle = h2.position - h1.position; aisle.y = 0f;
            if (aisle.sqrMagnitude < 0.01f) return;
            aisle.Normalize();
            Vector3 center = (h1.position + h3.position) * 0.5f;
            FeltShadowHorse(loc, "Horse_01", FeltCharacterId.At2, 2.15f, aisle, center, 1f);
            FeltShadowHorse(loc, "Horse_02", FeltCharacterId.At4, 2.15f, aisle, center, -1f);
            FeltShadowHorse(loc, "Horse_03", FeltCharacterId.At3, 2.15f, aisle, center, -1f);
            FeltShadowHorse(loc, "Horse_04", FeltCharacterId.At1, 2.15f, aisle, center, 1f);
            FeltShadowHorse(loc, "Foal_01", FeltCharacterId.Tay3, 1.4f, aisle, center, 1f);
            FeltShadowHorse(loc, "Foal_02", FeltCharacterId.Tay4, 1.4f, aisle, center, 1f);
        }

        private static void FeltShadowHorse(LoadedLocation loc, string objectName, FeltCharacterId id, float headTop,
            Vector3 aisle, Vector3 center, float headSign)
        {
            Transform t = loc.Find(objectName);
            if (t == null) return;
            Vector3 p = t.position;
            Vector3 onLine = center + aisle * Vector3.Dot(p - center, aisle);
            Vector3 face = onLine - p; face.y = 0f;   // hayvandan koridora
            FeltCharacterView v = FeltCharacters.AttachSideways(t, id, headTop, face, aisle * headSign, 25f, 0f, 0f);
            if (v == null) return;
            v.autoWalk = false;
            v.SetAnimalBase(FeltAnimalMode.None);   // kımıldamayan gölge
            v.SetBrightness(0.06f);
            v.SetAlpha(0.88f);
        }

        private void ShadowFigures(LoadedLocation loc, string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Transform t = loc.Find(names[i]);
                if (t == null) continue;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = r.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++) mats[m] = _shadowMat;
                    r.sharedMaterials = mats;
                }
            }
        }

        private static void DisableAllColliders(Transform t)
        {
            // Bu oyunun hareketi kendi kutu çarpışmasını kullanır; mekânın mesh collider'ları gereksiz yük.
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        }

        // ==================================================================
        // Oyun sırasında çağrılanlar
        // ==================================================================

        /// <summary>Bu noktada düşen oyuncunun geri döneceği yükseklik (yüklenen mekânın görünür zemini içinden geçilmesin).</summary>
        public float KillHeightAt(Vector3 pos, float fallback)
        {
            float y = fallback;
            for (int i = 0; i < _killRects.Count; i++)
            {
                if (_killRects[i].XZ.Contains(new Vector2(pos.x, pos.z))) y = Mathf.Max(y, _killRects[i].Y);
            }
            return y;
        }

        /// <summary>Gece rüyası ile sabah odası arasında geçiş (görünmeyen taraf kapanır).</summary>
        public void SetMorningPhase(bool morning)
        {
            if (_dreamRoot != null) _dreamRoot.gameObject.SetActive(!morning);
            if (_morningRoot != null) _morningRoot.gameObject.SetActive(morning);
        }

        /// <summary>Çökecek zeminin görüntüsü: 0 = sağlam, 1 = uyarı (sarsıntı, toz), 2 = düşüş. Manager durum makinesini yürütür.</summary>
        public void AnimateCrumble(ParkourPlatform p, int index, float dt)
        {
            if (p.Visual == null) return;
            if (p.CrumbleState == 1)
            {
                float k = 1f - Mathf.Clamp01(p.CrumbleTimer / Mathf.Max(0.1f, p.WarnDuration));
                float amp = Mathf.Lerp(0.012f, 0.055f, k * k);
                float t = Time.time;
                p.Visual.localPosition = p.BasePos + new Vector3(
                    Mathf.Sin(t * 41f + index) * amp,
                    -0.06f * k + Mathf.Sin(t * 37f) * amp * 0.4f,
                    Mathf.Cos(t * 47f + index) * amp);
                p.Visual.localRotation = Quaternion.Euler(k * 2.2f, 0f, k * (index % 2 == 0 ? 1.6f : -1.6f));
                TickChips(p, dt, true);
                SetTrimFlicker(p, 0.6f + 0.4f * Mathf.PerlinNoise(t * 9f, index));
            }
            else if (p.CrumbleState == 2)
            {
                float fallT = 2.6f - p.CrumbleTimer;
                if (fallT < 1.6f)
                {
                    p.Visual.localPosition = p.BasePos + Vector3.down * (0.5f * 13f * fallT * fallT);
                    p.Visual.localRotation = Quaternion.Euler(fallT * 24f, 0f, fallT * (index % 2 == 0 ? 18f : -18f));
                    if (!p.Visual.gameObject.activeSelf) p.Visual.gameObject.SetActive(true);
                }
                else if (fallT < 2.0f)
                {
                    if (p.Visual.gameObject.activeSelf) p.Visual.gameObject.SetActive(false);
                }
                else
                {
                    // Aşağıdan sessizce geri yükselir (aniden belirmez)
                    if (!p.Visual.gameObject.activeSelf) p.Visual.gameObject.SetActive(true);
                    float u = Mathf.Clamp01((fallT - 2.0f) / 0.6f);
                    float e = 1f - (1f - u) * (1f - u);
                    p.Visual.localPosition = p.BasePos + Vector3.down * Mathf.Lerp(3.5f, 0f, e);
                    p.Visual.localRotation = Quaternion.identity;
                }
                TickChips(p, dt, false);
            }
            else
            {
                p.Visual.localPosition = p.BasePos;
                p.Visual.localRotation = Quaternion.identity;
                if (!p.Visual.gameObject.activeSelf) p.Visual.gameObject.SetActive(true);
                TickChips(p, dt, false);
                SetTrimFlicker(p, 1f);
            }
        }

        private void TickChips(ParkourPlatform p, float dt, bool emit)
        {
            if (p.Chips == null) return;
            for (int i = 0; i < p.Chips.Length; i++)
            {
                Transform c = p.Chips[i];
                if (c == null) continue;
                if (!emit && p.ChipT[i] <= 0f)
                {
                    if (c.gameObject.activeSelf) c.gameObject.SetActive(false);
                    continue;
                }
                p.ChipT[i] += dt;
                if (p.ChipT[i] <= 0f) continue;
                float t = p.ChipT[i];
                if (t > 0.9f)
                {
                    p.ChipT[i] = emit ? -Random.value * 0.25f : 0f;
                    c.gameObject.SetActive(false);
                    continue;
                }
                if (!c.gameObject.activeSelf) c.gameObject.SetActive(true);
                c.localPosition = p.ChipBase[i] + Vector3.down * (0.5f * 9f * t * t);
                c.localRotation = Quaternion.Euler(t * 300f, t * 140f + i * 30f, 0f);
            }
        }

        private void SetTrimFlicker(ParkourPlatform p, float k)
        {
            if (p.Trims == null) return;
            for (int i = 0; i < p.Trims.Length; i++)
            {
                if (p.Trims[i] != null && p.Trims[i].enabled != (k > 0.75f)) p.Trims[i].enabled = k > 0.75f;
            }
        }

        public void ResetCrumble(ParkourPlatform p)
        {
            if (p.Visual == null) return;
            p.Visual.gameObject.SetActive(true);
            p.Visual.localPosition = p.BasePos;
            p.Visual.localRotation = Quaternion.identity;
            if (p.Chips != null)
            {
                for (int i = 0; i < p.Chips.Length; i++)
                {
                    if (p.Chips[i] == null) continue;
                    p.Chips[i].gameObject.SetActive(false);
                    p.ChipT[i] = -Random.value * 0.3f;
                }
            }
            SetTrimFlicker(p, 1f);
        }

        /// <summary>
        /// Düşen engelin görüntüsü: k01 = düşüşe ne kadar yaklaşıldığı (0 = yeni kalktı, 1 = düşüyor). Gölge büyür ve koyulaşır,
        /// halka sönük kızıl-turuncuya döner, kirişten toz süzülür.
        /// </summary>
        public void SetHazardTelegraph(FallingHazard h, float k01, bool dustOn, float dt)
        {
            float k = Mathf.Clamp01(k01);
            if (h.WarningRing != null)
            {
                float r = h.Radius * Mathf.Lerp(1.1f, 2.0f, k);
                h.WarningRing.transform.localScale = new Vector3(r, 0.006f, r);
                if (h.ShadowMat != null)
                {
                    Color c = Color.Lerp(new Color(0.16f, 0.15f, 0.21f), new Color(0.02f, 0.015f, 0.03f), k);
                    if (h.ShadowMat.HasProperty("_BaseColor")) h.ShadowMat.SetColor("_BaseColor", c);
                }
            }
            if (h.RimMat != null && h.RimMat.HasProperty("_EmissionColor"))
            {
                float pulse = k > 0.55f ? 0.75f + 0.25f * Mathf.Sin(Time.time * 9f) : 1f;
                h.RimMat.SetColor("_EmissionColor", new Color(0.62f, 0.30f, 0.10f) * Mathf.Lerp(0.15f, 1.25f, k * k) * pulse);
            }

            if (h.Dust == null || h.FallingBody == null) return;
            for (int i = 0; i < h.Dust.Length; i++)
            {
                Transform d = h.Dust[i];
                if (!dustOn && h.DustT[i] <= 0f)
                {
                    if (d.gameObject.activeSelf) d.gameObject.SetActive(false);
                    continue;
                }
                h.DustT[i] += dt;
                if (h.DustT[i] <= 0f) continue;
                float t = h.DustT[i];
                float drop = 0.5f * 7f * t * t;
                Vector3 start = h.FallingBody.position + new Vector3((i - 2) * h.Radius * 0.3f, -0.3f, ((i * 7) % 5 - 2) * 0.12f);
                if (start.y - drop < h.GroundY || t > 2f)
                {
                    h.DustT[i] = dustOn ? -Random.value * 0.4f : 0f;
                    d.gameObject.SetActive(false);
                    continue;
                }
                if (!d.gameObject.activeSelf) d.gameObject.SetActive(true);
                d.position = start + Vector3.down * drop;
            }
        }

        public void SetThroneWallsDissolve(float progress01)
        {
            float p = Mathf.Clamp01(progress01);
            _dissolve = p;
            for (int i = 0; i < _throneDissolveParts.Count; i++)
            {
                Transform t = _throneDissolveParts[i];
                if (t == null) continue;
                Vector3 basePos = _thronePartBasePos[i];
                // Duvarlar ve sütunlar sessizce yere batar; karanlık zeminin altında kaybolur.
                float wobble = p > 0f ? Mathf.Sin(Time.time * 1.3f + i) * 0.04f * p : 0f;
                t.position = basePos + new Vector3(wobble, -14f * p * p, 0f);
                bool show = p < 0.98f;
                if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
            }
        }

        public void SetFatherVisibility(float visibility01)
        {
            float v = Mathf.Clamp01(visibility01);
            _fatherVis = v;
            if (FatherTransform == null) return;
            bool show = v > 0.02f;
            if (FatherTransform.gameObject.activeSelf != show) FatherTransform.gameObject.SetActive(show);

            for (int i = 0; i < _fatherParts.Count; i++)
            {
                FatherPart fp = _fatherParts[i];
                if (fp.Mat == null) continue;
                if (fp.Emissive)
                {
                    if (fp.Mat.HasProperty("_EmissionColor")) fp.Mat.SetColor("_EmissionColor", fp.BaseEmission * v);
                }
                else
                {
                    // Gölge sise karışır: rengi sis rengine doğru açılır.
                    Color c = Color.Lerp(NightFog * 1.4f, fp.BaseColor, v);
                    if (fp.Mat.HasProperty("_BaseColor")) fp.Mat.SetColor("_BaseColor", c);
                }
            }
            if (_fatherLight != null) _fatherLight.intensity = FatherLightBase * v;
            // keçe siluet de sise karışır: saydamlaşır, hafifçe sis rengine açılır
            if (_fatherFelt != null)
            {
                _fatherFelt.SetAlpha(FatherFeltAlpha * v);
                _fatherFelt.SetBrightness(Mathf.Lerp(0.3f, FatherFeltBrightness, v));
            }
            FatherTransform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1.0f, v);
        }

        /// <summary>Baba tahtta oturuyor mu (bacaklar gizlenir, gövde iner, kucak belirir)?</summary>
        public void SetFatherSeated(bool seated)
        {
            _fatherSeated = seated;
            for (int i = 0; i < _fatherParts.Count; i++)
            {
                FatherPart fp = _fatherParts[i];
                if (fp.T == null) continue;
                if (fp.Legs) fp.T.gameObject.SetActive(!seated);
                if (fp.Lap) fp.T.gameObject.SetActive(seated);
            }
            if (_fatherLanternPivot != null)
            {
                // Otururken fener dizinin yanında, tahtın kenarında durur.
                _fatherLanternPivot.localPosition = seated ? new Vector3(0.62f, 0.62f, 0.38f) : new Vector3(0.52f, 1.32f, 0.52f);
            }
            if (_fatherFelt != null)
            {
                // Oturan yetişkin rig'i yok: 3D gövde gibi 0.98 m iner, bacaklar tahtın oturağının arkasında kalır.
                Vector3 lp = _fatherFelt.transform.localPosition;
                lp.y = _fatherFeltBaseY - (seated ? 0.98f : 0f);
                _fatherFelt.transform.localPosition = lp;
                _fatherFelt.autoWalk = !seated;
            }
        }

        public void ResetAllDynamicState()
        {
            for (int i = 0; i < Platforms.Count; i++)
            {
                ParkourPlatform p = Platforms[i];
                p.CrumbleState = 0;
                p.CrumbleTimer = 0f;
                p.CreakPlayed = false;
                p.WarnDuration = 0.9f;
                ResetCrumble(p);
            }
            for (int i = 0; i < Hazards.Count; i++)
            {
                FallingHazard h = Hazards[i];
                h.Clock = h.PhaseOffset;
                h.HitCooldown = 0f;
                h.WasDownLastFrame = false;
                h.WarnPlayed = false;
            }
            SetThroneWallsDissolve(0f);
            SetFatherSeated(false);
            SetFatherVisibility(1f);
            for (int i = 0; i < _lanterns.Count; i++)
            {
                if (_lanterns[i].L != null) _lanterns[i].L.enabled = true;
            }
            SetMorningPhase(false);
        }

        private void Update()
        {
            float t = Time.time;
            float dt = Time.deltaTime;

            for (int i = 0; i < _lanterns.Count; i++)
            {
                Flicker f = _lanterns[i];
                if (f.L == null) continue;
                float n = Mathf.PerlinNoise(t * 3.2f, f.Seed);
                float hall = f.HallLight ? (1f - _dissolve) : 1f;
                f.L.intensity = f.Base * (0.82f + 0.3f * n) * hall;
            }

            for (int i = 0; i < _drifters.Count; i++)
            {
                Drifter d = _drifters[i];
                if (d.T == null) continue;
                d.T.localPosition = d.BasePos + new Vector3(0f, Mathf.Sin(t * d.Bob + d.Seed) * 0.6f, 0f);
                d.T.Rotate(d.Spin * dt, Space.Self);
            }

            AnimateFather(t);
        }

        private void AnimateFather(float t)
        {
            if (FatherTransform == null || !FatherTransform.gameObject.activeInHierarchy) return;

            // Bulanıklık: görünürlük düştükçe baş ve kavuk dağılır, yüz hiç seçilmez.
            float blur = 1f - _fatherVis;
            for (int i = 0; i < _fatherParts.Count; i++)
            {
                FatherPart fp = _fatherParts[i];
                if (fp.T == null) continue;
                Vector3 pos = fp.BasePos;
                if (fp.Upper && _fatherSeated) pos += new Vector3(0f, -0.98f, 0.05f);

                if (fp.Wisp)
                {
                    float sw = Mathf.Sin(t * 1.6f + i) * 9f;
                    fp.T.localRotation = Quaternion.Euler(12f + sw, Mathf.Sin(t * 0.9f + i) * 6f, 0f);
                }
                if (fp.Head && blur > 0.01f)
                {
                    float nx = Mathf.PerlinNoise(t * 3.1f, i * 1.7f) - 0.5f;
                    float ny = Mathf.PerlinNoise(i * 2.3f, t * 2.7f) - 0.5f;
                    pos += new Vector3(nx, ny * 0.5f, nx * 0.6f) * (0.22f * blur);
                    fp.T.localScale = Vector3.Scale(fp.BaseScale, new Vector3(1f + blur * (0.5f + nx), 1f + blur * 0.35f, 1f + blur * (0.5f - nx)));
                }
                else if (fp.Head)
                {
                    fp.T.localScale = fp.BaseScale;
                }
                fp.T.localPosition = pos;
            }

            // Robenin yavaş nefesi ve fenerin hafif salınımı
            if (_fatherLanternPivot != null)
            {
                _fatherLanternPivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.3f) * 4f, 0f, Mathf.Sin(t * 1.7f) * 6f);
            }
        }
    }
}
