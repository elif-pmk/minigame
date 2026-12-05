using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.FatherShadowParkour
{
    public enum PlatformKind
    {
        Solid,
        Crumbling,
        NarrowBridge
    }

    public class ParkourPlatform
    {
        public PlatformKind Kind;
        public Vector3 Center;
        public Vector3 HalfExtents;
        public Transform Visual;
        public Vector3 BasePos;
        public int CrumbleState; // 0 = sağlam, 1 = sarsılıyor, 2 = çöktü
        public float CrumbleTimer;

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
        public Renderer WarningRing;
        public float HitCooldown;
        public bool WasDownLastFrame;
    }

    public class ZoneCheckpoint
    {
        public int ZoneIndex;
        public string ZoneTitle;
        public Vector3 SpawnPos;
        public float SpawnYaw;
        public Vector3 FatherWaitPos;
    }

    public class FatherShadowParkourEnvironment : MonoBehaviour
    {
        public static readonly Vector3 StartSpawn = new Vector3(0f, 0.02f, 2.0f);
        public static readonly Vector3 ThroneHallTriggerPos = new Vector3(0f, 9.4f, 128.0f);
        public static readonly Vector3 ThroneSeatPos = new Vector3(0f, 10.65f, 142.5f);
        public static readonly Vector3 MorningRoomCenter = new Vector3(0f, 0f, 240f);
        public static readonly Vector3 MorningBedEyePos = new Vector3(-2.3f, 0.92f, 238.2f);
        public static readonly Vector3 MorningStandPos = new Vector3(-0.4f, 0.02f, 238.6f);

        public List<ParkourPlatform> Platforms { get; private set; } = new List<ParkourPlatform>();
        public List<ClimbWall> ClimbWalls { get; private set; } = new List<ClimbWall>();
        public List<FallingHazard> Hazards { get; private set; } = new List<FallingHazard>();
        public List<ZoneCheckpoint> Checkpoints { get; private set; } = new List<ZoneCheckpoint>();

        public Transform FatherTransform { get; private set; }
        public Transform FatherAuraLight { get; private set; }
        private readonly List<Renderer> _fatherRenderers = new List<Renderer>();
        private readonly List<Color> _fatherBaseColors = new List<Color>();

        private readonly List<Transform> _throneDissolveParts = new List<Transform>();
        private readonly List<Vector3> _thronePartBasePos = new List<Vector3>();
        private readonly List<Light> _flickerLanterns = new List<Light>();

        public GameObject RoyalMantleOverlay { get; private set; }

        public void BuildIfNeeded()
        {
            Transform existing = transform.Find("FatherShadowParkour_Root");
            if (existing != null) return;

            GameObject rootGo = new GameObject("FatherShadowParkour_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            Platforms.Clear();
            ClimbWalls.Clear();
            Hazards.Clear();
            Checkpoints.Clear();
            _fatherRenderers.Clear();
            _fatherBaseColors.Clear();
            _throneDissolveParts.Clear();
            _thronePartBasePos.Clear();
            _flickerLanterns.Clear();

            Material stableWood = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.23f, 0.14f), 0.18f);
            Material hayMat = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.62f, 0.28f), 0.10f);
            Material stoneMat = TrainingVisualUtils.CreateMaterial(new Color(0.32f, 0.30f, 0.35f), 0.24f);
            Material crumbleStone = TrainingVisualUtils.CreateMaterial(
                new Color(0.54f, 0.42f, 0.32f), 0.16f, 0f, new Color(0.18f, 0.10f, 0.04f));
            Material darkWall = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.17f, 0.24f), 0.16f);
            Material crimsonCarpet = TrainingVisualUtils.CreateMaterial(new Color(0.52f, 0.10f, 0.14f), 0.14f);
            Material goldMat = TrainingVisualUtils.CreateMaterial(
                new Color(0.95f, 0.78f, 0.30f), 0.68f, 0.55f, new Color(0.32f, 0.22f, 0.04f));
            Material climbGripMat = TrainingVisualUtils.CreateMaterial(
                new Color(0.96f, 0.80f, 0.36f), 0.45f, 0.2f, new Color(0.55f, 0.38f, 0.08f));
            Material lanternGlow = TrainingVisualUtils.CreateMaterial(
                new Color(1.0f, 0.76f, 0.34f), 0.4f, 0f, new Color(1.8f, 1.15f, 0.32f));
            Material dangerMat = TrainingVisualUtils.CreateMaterial(
                new Color(0.90f, 0.24f, 0.18f), 0.3f, 0f, new Color(1.2f, 0.22f, 0.14f));
            Material debrisStone = TrainingVisualUtils.CreateMaterial(new Color(0.38f, 0.26f, 0.24f), 0.22f);

            BuildAbyssAtmosphere(root, darkWall, lanternGlow);
            BuildZone1ChildhoodStables(root, stableWood, hayMat, crumbleStone, stoneMat, climbGripMat, lanternGlow);
            BuildZone2TrainingCourtyard(root, stoneMat, stableWood, crumbleStone, crimsonCarpet, climbGripMat, debrisStone, dangerMat, lanternGlow, goldMat);
            BuildZone3ThroneBridgeAndHall(root, stoneMat, darkWall, crimsonCarpet, crumbleStone, goldMat, debrisStone, dangerMat, lanternGlow);
            BuildFatherSilhouette(root, goldMat, lanternGlow);
            BuildMorningBedroom(root, stableWood, crimsonCarpet, goldMat, lanternGlow);
        }

        private void BuildAbyssAtmosphere(Transform root, Material darkWall, Material glowMat)
        {
            GameObject abyss = new GameObject("DreamAbyssDecor");
            abyss.transform.SetParent(root, false);

            // Uçurum derinliği hissi veren uzak rüya sütunları ve süzülen taşlar
            System.Random rng = new System.Random(707);
            for (int i = 0; i < 28; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float x = side * (12f + (float)rng.NextDouble() * 24f);
                float z = -5f + i * 5.8f;
                float h = 14f + (float)rng.NextDouble() * 22f;
                TrainingVisualUtils.CreatePart("AbyssPillar_" + i, PrimitiveType.Cube, abyss.transform,
                    new Vector3(x, -12f + h * 0.5f, z), Vector3.zero, new Vector3(2.2f, h, 2.2f), darkWall);
                if (i % 4 == 0)
                {
                    TrainingVisualUtils.CreatePart("AbyssBeacon_" + i, PrimitiveType.Sphere, abyss.transform,
                        new Vector3(x, -12f + h + 0.8f, z), Vector3.zero, new Vector3(0.75f, 0.75f, 0.75f), glowMat);
                }
            }
        }

        private void BuildZone1ChildhoodStables(
            Transform root, Material wood, Material hay, Material crumble, Material stone, Material climbGrip, Material lanternGlow)
        {
            GameObject z1 = new GameObject("Zone1_ChildhoodStables");
            z1.transform.SetParent(root, false);

            Checkpoints.Add(new ZoneCheckpoint
            {
                ZoneIndex = 0,
                ZoneTitle = "1. Bölge — Çocukluk Ahırı",
                SpawnPos = StartSpawn,
                SpawnYaw = 0f,
                FatherWaitPos = new Vector3(0f, 0.05f, 24.0f)
            });

            // Başlangıç Ahır Avlusu (Z = -2 .. 8)
            AddPlatform(z1.transform, "StableStartDeck", PlatformKind.Solid,
                new Vector3(0f, -0.35f, 3.0f), new Vector3(11.0f, 0.7f, 10.0f), wood);

            // Ahır bölmeleri, saman balyaları ve fenerler (çocukluk hatırası detayı)
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 4.8f;
                TrainingVisualUtils.CreatePart("StallPost_" + s, PrimitiveType.Cube, z1.transform,
                    new Vector3(x, 1.8f, 1.5f), Vector3.zero, new Vector3(0.32f, 3.6f, 0.32f), wood);
                TrainingVisualUtils.CreatePart("StallPost2_" + s, PrimitiveType.Cube, z1.transform,
                    new Vector3(x, 1.8f, 6.2f), Vector3.zero, new Vector3(0.32f, 3.6f, 0.32f), wood);
                TrainingVisualUtils.CreatePart("StallRail_" + s, PrimitiveType.Cube, z1.transform,
                    new Vector3(x, 1.25f, 3.85f), Vector3.zero, new Vector3(0.22f, 0.25f, 4.9f), wood);
                TrainingVisualUtils.CreatePart("HayBale_" + s, PrimitiveType.Cube, z1.transform,
                    new Vector3(s * 3.6f, 0.45f, 2.2f), new Vector3(0f, s * 14f, 0f), new Vector3(1.5f, 0.9f, 1.1f), hay);
                TrainingVisualUtils.CreatePart("HayBaleTop_" + s, PrimitiveType.Cube, z1.transform,
                    new Vector3(s * 3.8f, 1.25f, 2.4f), new Vector3(0f, -s * 8f, 0f), new Vector3(1.2f, 0.75f, 0.95f), hay);
            }
            // Ahır giriş kemeri
            TrainingVisualUtils.CreatePart("StableArchBeam", PrimitiveType.Cube, z1.transform,
                new Vector3(0f, 3.6f, 7.2f), Vector3.zero, new Vector3(10.2f, 0.42f, 0.45f), wood);
            AddHangingLantern(z1.transform, new Vector3(0f, 3.1f, 7.2f), lanternGlow);

            // Çöken ahır kalasları (Z = 10.8, 15.2, 19.6)
            AddPlatform(z1.transform, "CrumblePlank_1", PlatformKind.Crumbling,
                new Vector3(-1.1f, -0.25f, 10.8f), new Vector3(3.4f, 0.5f, 2.8f), crumble);
            AddPlatform(z1.transform, "CrumblePlank_2", PlatformKind.Crumbling,
                new Vector3(1.2f, -0.20f, 15.2f), new Vector3(3.4f, 0.5f, 2.8f), crumble);
            AddPlatform(z1.transform, "CrumblePlank_3", PlatformKind.Crumbling,
                new Vector3(-0.4f, -0.15f, 19.6f), new Vector3(3.4f, 0.5f, 2.8f), crumble);

            // Dar Ahır Kirişi Geçidi (Z = 23.0 .. 35.5)
            AddPlatform(z1.transform, "StableLandingMid", PlatformKind.Solid,
                new Vector3(0f, -0.35f, 23.8f), new Vector3(6.2f, 0.7f, 4.0f), wood);
            AddHangingLantern(z1.transform, new Vector3(-2.6f, 2.6f, 23.8f), lanternGlow);

            AddPlatform(z1.transform, "NarrowStableBeam", PlatformKind.NarrowBridge,
                new Vector3(0f, -0.25f, 30.8f), new Vector3(1.65f, 0.5f, 10.2f), wood);
            // Dar geçit kenarında kırık ahır kirişleri (atmosfer)
            TrainingVisualUtils.CreatePart("SideRafter_L", PrimitiveType.Cube, z1.transform,
                new Vector3(-3.4f, 1.6f, 29.0f), new Vector3(0f, 0f, -18f), new Vector3(0.35f, 4.2f, 0.35f), wood);
            TrainingVisualUtils.CreatePart("SideRafter_R", PrimitiveType.Cube, z1.transform,
                new Vector3(3.4f, 1.6f, 32.5f), new Vector3(0f, 0f, 16f), new Vector3(0.35f, 4.2f, 0.35f), wood);

            // Ahır Çıkış Platformu + 1. Tırmanma Duvarı (Y = 0 -> Y = 4.2)
            AddPlatform(z1.transform, "StableClimbBase", PlatformKind.Solid,
                new Vector3(0f, -0.35f, 39.2f), new Vector3(7.4f, 0.7f, 6.8f), stone);
            TrainingVisualUtils.CreatePart("HayStackCorner", PrimitiveType.Cube, z1.transform,
                new Vector3(2.8f, 0.55f, 38.4f), Vector3.zero, new Vector3(1.6f, 1.1f, 1.4f), hay);

            AddClimbWall(z1.transform, "ClimbWall_StablesToTraining",
                faceCenterX: 0f, faceZ: 42.3f, halfWidth: 2.2f, bottomY: 0f, topY: 4.2f,
                topLandingPos: new Vector3(0f, 4.22f, 44.0f), stone, climbGrip, lanternGlow);
        }

        private void BuildZone2TrainingCourtyard(
            Transform root, Material stone, Material wood, Material crumble, Material carpet,
            Material climbGrip, Material debrisMat, Material dangerMat, Material lanternGlow, Material gold)
        {
            GameObject z2 = new GameObject("Zone2_TrainingCourtyard");
            z2.transform.SetParent(root, false);

            Checkpoints.Add(new ZoneCheckpoint
            {
                ZoneIndex = 1,
                ZoneTitle = "2. Bölge — Çocukluk Talimhanesi",
                SpawnPos = new Vector3(0f, 4.22f, 45.2f),
                SpawnYaw = 0f,
                FatherWaitPos = new Vector3(0f, 4.25f, 69.0f)
            });

            // Talimhane Ana Avlusu (Z = 42.6 .. 68.0, Y = 4.2)
            AddPlatform(z2.transform, "TrainingYardDeck", PlatformKind.Solid,
                new Vector3(0f, 3.85f, 55.3f), new Vector3(10.8f, 0.7f, 25.4f), stone);

            // Okçuluk hedefleri, kılıç standları ve talim direkleri
            for (int i = 0; i < 3; i++)
            {
                float z = 47.5f + i * 7.5f;
                // Sol taraf hedef tahtası
                TrainingVisualUtils.CreatePart("TargetPost_" + i, PrimitiveType.Cylinder, z2.transform,
                    new Vector3(-4.4f, 5.1f, z), Vector3.zero, new Vector3(0.14f, 0.9f, 0.14f), wood);
                TrainingVisualUtils.CreatePart("TargetDisc_" + i, PrimitiveType.Cylinder, z2.transform,
                    new Vector3(-4.2f, 5.85f, z), new Vector3(0f, 0f, 90f), new Vector3(1.1f, 0.12f, 1.1f), carpet);
                TrainingVisualUtils.CreatePart("TargetBull_" + i, PrimitiveType.Cylinder, z2.transform,
                    new Vector3(-4.12f, 5.85f, z), new Vector3(0f, 0f, 90f), new Vector3(0.45f, 0.14f, 0.45f), gold);

                // Sağ taraf talim direği / sancak
                TrainingVisualUtils.CreatePart("TrainPillar_" + i, PrimitiveType.Cylinder, z2.transform,
                    new Vector3(4.4f, 6.2f, z), Vector3.zero, new Vector3(0.42f, 2.0f, 0.42f), stone);
                if (i == 0 || i == 2) AddHangingLantern(z2.transform, new Vector3(4.1f, 7.6f, z), lanternGlow);
            }

            // Düşen Engel Koridoru (Talimhane üst kemerlerinden düşen 3 taş/kiriş)
            AddFallingHazard(z2.transform, "FallingTimber_1", new Vector3(-1.4f, 4.2f, 52.0f), 1.45f, 11.5f, 2.8f, 0.0f, debrisMat, dangerMat);
            AddFallingHazard(z2.transform, "FallingTimber_2", new Vector3(1.5f, 4.2f, 57.5f), 1.45f, 11.5f, 2.8f, 0.9f, debrisMat, dangerMat);
            AddFallingHazard(z2.transform, "FallingTimber_3", new Vector3(0.0f, 4.2f, 63.0f), 1.55f, 11.5f, 2.8f, 1.8f, debrisMat, dangerMat);

            // Yükselen Çöken Taş Sütunlar (Z = 71.2, 75.8, 80.4)
            AddPlatform(z2.transform, "CrumbleStone_1", PlatformKind.Crumbling,
                new Vector3(1.5f, 4.25f, 71.2f), new Vector3(3.3f, 0.5f, 2.8f), crumble);
            AddPlatform(z2.transform, "CrumbleStone_2", PlatformKind.Crumbling,
                new Vector3(-1.4f, 4.70f, 75.8f), new Vector3(3.3f, 0.5f, 2.8f), crumble);
            AddPlatform(z2.transform, "CrumbleStone_3", PlatformKind.Crumbling,
                new Vector3(0.4f, 5.15f, 80.4f), new Vector3(3.4f, 0.5f, 2.8f), crumble);

            // 2. Tırmanma Duvarı Tabanı ve Duvarı (Y = 5.4 -> Y = 9.4)
            AddPlatform(z2.transform, "TrainingClimbBase", PlatformKind.Solid,
                new Vector3(0f, 5.05f, 84.8f), new Vector3(6.8f, 0.7f, 4.8f), stone);

            AddClimbWall(z2.transform, "ClimbWall_TrainingToThrone",
                faceCenterX: 0f, faceZ: 87.0f, halfWidth: 2.3f, bottomY: 5.4f, topY: 9.4f,
                topLandingPos: new Vector3(0f, 9.42f, 88.8f), stone, climbGrip, lanternGlow);
        }

        private void BuildZone3ThroneBridgeAndHall(
            Transform root, Material stone, Material darkWall, Material carpet, Material crumble,
            Material gold, Material debrisMat, Material dangerMat, Material lanternGlow)
        {
            GameObject z3 = new GameObject("Zone3_ThroneHall");
            z3.transform.SetParent(root, false);

            Checkpoints.Add(new ZoneCheckpoint
            {
                ZoneIndex = 2,
                ZoneTitle = "3. Bölge — Taht Salonu Geçidi",
                SpawnPos = new Vector3(0f, 9.42f, 90.0f),
                SpawnYaw = 0f,
                FatherWaitPos = new Vector3(0f, 10.65f, 142.5f)
            });

            // Taht Geçidi Başlangıç Balkonu (Z = 87.4 .. 94.5, Y = 9.4)
            AddPlatform(z3.transform, "GalleryLanding", PlatformKind.Solid,
                new Vector3(0f, 9.05f, 91.0f), new Vector3(8.0f, 0.7f, 7.2f), stone);
            AddHangingLantern(z3.transform, new Vector3(-3.2f, 12.2f, 91.0f), lanternGlow);
            AddHangingLantern(z3.transform, new Vector3(3.2f, 12.2f, 91.0f), lanternGlow);

            // Dar ve Çöken Saray Köprüsü (Z = 94.6 .. 117.5)
            AddPlatform(z3.transform, "ThroneBridge_1", PlatformKind.NarrowBridge,
                new Vector3(0f, 9.15f, 97.8f), new Vector3(1.8f, 0.5f, 6.4f), stone);
            AddPlatform(z3.transform, "ThroneBridge_Crumble1", PlatformKind.Crumbling,
                new Vector3(0f, 9.15f, 103.6f), new Vector3(2.8f, 0.5f, 3.2f), crumble);
            AddPlatform(z3.transform, "ThroneBridge_Mid", PlatformKind.NarrowBridge,
                new Vector3(0f, 9.15f, 109.2f), new Vector3(1.8f, 0.5f, 6.4f), stone);
            AddPlatform(z3.transform, "ThroneBridge_Crumble2", PlatformKind.Crumbling,
                new Vector3(0f, 9.15f, 114.8f), new Vector3(2.8f, 0.5f, 3.0f), crumble);

            // Köprü üzerinde düşen 2 taş engel
            AddFallingHazard(z3.transform, "BridgeDebris_1", new Vector3(0f, 9.4f, 98.2f), 1.30f, 16.5f, 2.9f, 0.5f, debrisMat, dangerMat);
            AddFallingHazard(z3.transform, "BridgeDebris_2", new Vector3(0f, 9.4f, 109.5f), 1.30f, 16.5f, 2.9f, 1.9f, debrisMat, dangerMat);

            // =================================================================
            // BÜYÜK TAHT SALONU (Z = 117.5 .. 150.0, Y = 9.4)
            // =================================================================
            AddPlatform(z3.transform, "ThroneHallFloor", PlatformKind.Solid,
                new Vector3(0f, 9.05f, 134.0f), new Vector3(22.0f, 0.7f, 33.0f), stone);

            // Kırmızı Hükümdar Halısı (duvarlar kaybolunca da kalır)
            TrainingVisualUtils.CreatePart("ThroneCarpet", PrimitiveType.Cube, z3.transform,
                new Vector3(0f, 9.43f, 132.5f), Vector3.zero, new Vector3(4.8f, 0.05f, 26.0f), carpet);

            // Taht Platformu & Altın Taht (duvarlar kaybolunca da kalır)
            TrainingVisualUtils.CreatePart("ThroneDais1", PrimitiveType.Cube, z3.transform,
                new Vector3(0f, 9.75f, 142.5f), Vector3.zero, new Vector3(6.8f, 0.7f, 5.2f), stone);
            TrainingVisualUtils.CreatePart("ThroneDais2", PrimitiveType.Cube, z3.transform,
                new Vector3(0f, 10.25f, 142.8f), Vector3.zero, new Vector3(4.6f, 0.5f, 3.8f), carpet);
            TrainingVisualUtils.CreatePart("ThroneBase", PrimitiveType.Cube, z3.transform,
                new Vector3(0f, 10.85f, 142.8f), Vector3.zero, new Vector3(2.1f, 0.9f, 1.5f), gold);
            TrainingVisualUtils.CreatePart("ThroneBack", PrimitiveType.Cube, z3.transform,
                new Vector3(0f, 12.45f, 143.45f), Vector3.zero, new Vector3(2.3f, 3.1f, 0.35f), gold);
            TrainingVisualUtils.CreatePart("ThroneArm_L", PrimitiveType.Cube, z3.transform,
                new Vector3(-0.98f, 11.45f, 142.6f), Vector3.zero, new Vector3(0.24f, 0.45f, 1.45f), gold);
            TrainingVisualUtils.CreatePart("ThroneArm_R", PrimitiveType.Cube, z3.transform,
                new Vector3(0.98f, 11.45f, 142.6f), Vector3.zero, new Vector3(0.24f, 0.45f, 1.45f), gold);

            // Yavaşça Kaybolacak Taht Salonu Duvarları ve Sütunları
            RegisterDissolvePart(TrainingVisualUtils.CreatePart("ThroneWall_L", PrimitiveType.Cube, z3.transform,
                new Vector3(-11.0f, 14.0f, 134.0f), Vector3.zero, new Vector3(0.8f, 9.5f, 33.0f), darkWall).transform);
            RegisterDissolvePart(TrainingVisualUtils.CreatePart("ThroneWall_R", PrimitiveType.Cube, z3.transform,
                new Vector3(11.0f, 14.0f, 134.0f), Vector3.zero, new Vector3(0.8f, 9.5f, 33.0f), darkWall).transform);
            RegisterDissolvePart(TrainingVisualUtils.CreatePart("ThroneWall_Back", PrimitiveType.Cube, z3.transform,
                new Vector3(0f, 14.0f, 150.2f), Vector3.zero, new Vector3(22.8f, 9.5f, 0.8f), darkWall).transform);
            RegisterDissolvePart(TrainingVisualUtils.CreatePart("ThroneCeiling", PrimitiveType.Cube, z3.transform,
                new Vector3(0f, 18.8f, 134.0f), Vector3.zero, new Vector3(22.8f, 0.7f, 33.0f), darkWall).transform);

            for (float z = 121f; z <= 145f; z += 6f)
            {
                RegisterDissolvePart(TrainingVisualUtils.CreatePart("ThroneCol_L_" + z, PrimitiveType.Cylinder, z3.transform,
                    new Vector3(-7.6f, 13.9f, z), Vector3.zero, new Vector3(0.75f, 4.5f, 0.75f), stone).transform);
                RegisterDissolvePart(TrainingVisualUtils.CreatePart("ThroneCol_R_" + z, PrimitiveType.Cylinder, z3.transform,
                    new Vector3(7.6f, 13.9f, z), Vector3.zero, new Vector3(0.75f, 4.5f, 0.75f), stone).transform);
                RegisterDissolvePart(TrainingVisualUtils.CreatePart("ThroneBanner_L_" + z, PrimitiveType.Cube, z3.transform,
                    new Vector3(-10.4f, 14.5f, z), Vector3.zero, new Vector3(0.1f, 3.6f, 1.5f), carpet).transform);
                RegisterDissolvePart(TrainingVisualUtils.CreatePart("ThroneBanner_R_" + z, PrimitiveType.Cube, z3.transform,
                    new Vector3(10.4f, 14.5f, z), Vector3.zero, new Vector3(0.1f, 3.6f, 1.5f), carpet).transform);
            }
        }

        private void BuildFatherSilhouette(Transform root, Material goldMat, Material glowMat)
        {
            GameObject father = new GameObject("SultanFatherSilhouette");
            father.transform.SetParent(root, false);
            father.transform.position = new Vector3(0f, 0.05f, 18f);
            FatherTransform = father.transform;

            Material kaftanMat = TrainingVisualUtils.CreateMaterial(
                new Color(0.24f, 0.14f, 0.28f), 0.35f, 0.1f, new Color(0.45f, 0.32f, 0.14f));
            Material turbanMat = TrainingVisualUtils.CreateMaterial(
                new Color(0.94f, 0.90f, 0.80f), 0.3f, 0f, new Color(0.38f, 0.32f, 0.18f));

            AddFatherPart("Kaftan", PrimitiveType.Cylinder, father.transform, new Vector3(0f, 1.05f, 0f), new Vector3(0.78f, 1.05f, 0.62f), kaftanMat);
            AddFatherPart("Shoulders", PrimitiveType.Cube, father.transform, new Vector3(0f, 1.72f, 0f), new Vector3(1.12f, 0.38f, 0.45f), kaftanMat);
            AddFatherPart("GoldSash", PrimitiveType.Cube, father.transform, new Vector3(0f, 1.15f, 0.28f), new Vector3(0.22f, 1.45f, 0.10f), goldMat);
            AddFatherPart("Head", PrimitiveType.Sphere, father.transform, new Vector3(0f, 2.15f, 0f), new Vector3(0.42f, 0.46f, 0.42f), turbanMat);
            AddFatherPart("Turban", PrimitiveType.Sphere, father.transform, new Vector3(0f, 2.38f, 0f), new Vector3(0.58f, 0.38f, 0.58f), turbanMat);
            AddFatherPart("Aigrette", PrimitiveType.Cube, father.transform, new Vector3(0f, 2.62f, 0.20f), new Vector3(0.08f, 0.34f, 0.08f), goldMat);

            // Babayı uzaktan seçilebilir kılan sıcak altın ışık halesi
            GameObject lightGo = new GameObject("FatherAuraLight");
            lightGo.transform.SetParent(father.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.1f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.82f, 0.44f);
            l.intensity = 10f;
            l.range = 14f;
            FatherAuraLight = lightGo.transform;
        }

        private void AddFatherPart(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            Material inst = new Material(mat);
            GameObject part = TrainingVisualUtils.CreatePart(name, type, parent, pos, Vector3.zero, scale, inst);
            Renderer r = part.GetComponent<Renderer>();
            if (r != null)
            {
                _fatherRenderers.Add(r);
                _fatherBaseColors.Add(inst.color);
            }
        }

        private void BuildMorningBedroom(Transform root, Material wood, Material crimson, Material gold, Material sunGlow)
        {
            GameObject room = new GameObject("Zone4_MorningBedroom");
            room.transform.SetParent(root, false);
            room.transform.position = MorningRoomCenter;

            Material plaster = TrainingVisualUtils.CreateMaterial(new Color(0.92f, 0.88f, 0.80f), 0.12f);
            Material floorWood = TrainingVisualUtils.CreateMaterial(new Color(0.54f, 0.38f, 0.24f), 0.26f);
            Material linen = TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.93f, 0.88f), 0.10f);
            Material skyMat = TrainingVisualUtils.CreateMaterial(
                new Color(0.82f, 0.90f, 0.98f), 0.1f, 0f, new Color(0.90f, 0.86f, 0.72f));

            TrainingVisualUtils.CreatePart("Floor", PrimitiveType.Cube, room.transform, new Vector3(0f, -0.2f, 0f), Vector3.zero, new Vector3(10.4f, 0.4f, 10.4f), floorWood);
            TrainingVisualUtils.CreatePart("Ceiling", PrimitiveType.Cube, room.transform, new Vector3(0f, 4.4f, 0f), Vector3.zero, new Vector3(10.4f, 0.4f, 10.4f), plaster);
            TrainingVisualUtils.CreatePart("Wall_W", PrimitiveType.Cube, room.transform, new Vector3(-5.1f, 2.1f, 0f), Vector3.zero, new Vector3(0.4f, 4.4f, 10.4f), plaster);
            TrainingVisualUtils.CreatePart("Wall_E", PrimitiveType.Cube, room.transform, new Vector3(5.1f, 2.1f, 0f), Vector3.zero, new Vector3(0.4f, 4.4f, 10.4f), plaster);
            TrainingVisualUtils.CreatePart("Wall_S", PrimitiveType.Cube, room.transform, new Vector3(0f, 2.1f, -5.1f), Vector3.zero, new Vector3(10.4f, 4.4f, 0.4f), plaster);

            // Kuzey duvarı: Geniş sabah penceresi
            TrainingVisualUtils.CreatePart("Wall_N_L", PrimitiveType.Cube, room.transform, new Vector3(-3.3f, 2.1f, 5.1f), Vector3.zero, new Vector3(3.8f, 4.4f, 0.4f), plaster);
            TrainingVisualUtils.CreatePart("Wall_N_R", PrimitiveType.Cube, room.transform, new Vector3(3.3f, 2.1f, 5.1f), Vector3.zero, new Vector3(3.8f, 4.4f, 0.4f), plaster);
            TrainingVisualUtils.CreatePart("Wall_N_Bot", PrimitiveType.Cube, room.transform, new Vector3(0f, 0.6f, 5.1f), Vector3.zero, new Vector3(3.2f, 1.2f, 0.4f), plaster);
            TrainingVisualUtils.CreatePart("Wall_N_Top", PrimitiveType.Cube, room.transform, new Vector3(0f, 3.8f, 5.1f), Vector3.zero, new Vector3(3.2f, 1.2f, 0.4f), plaster);
            TrainingVisualUtils.CreatePart("MorningSkyPane", PrimitiveType.Cube, room.transform, new Vector3(0f, 2.2f, 5.35f), Vector3.zero, new Vector3(3.1f, 2.2f, 0.1f), skyMat);

            // Anadolu halısı
            TrainingVisualUtils.CreatePart("RoomRug", PrimitiveType.Cube, room.transform, new Vector3(0.6f, 0.02f, 0.4f), Vector3.zero, new Vector3(4.2f, 0.04f, 5.4f), crimson);

            // Hükümdar Yatağı (Sol taraf — oyuncu burada uyanır)
            TrainingVisualUtils.CreatePart("BedFrame", PrimitiveType.Cube, room.transform, new Vector3(-2.6f, 0.35f, -1.6f), Vector3.zero, new Vector3(2.4f, 0.5f, 3.4f), wood);
            TrainingVisualUtils.CreatePart("BedMattress", PrimitiveType.Cube, room.transform, new Vector3(-2.6f, 0.68f, -1.6f), Vector3.zero, new Vector3(2.2f, 0.25f, 3.2f), linen);
            TrainingVisualUtils.CreatePart("BedQuilt", PrimitiveType.Cube, room.transform, new Vector3(-2.6f, 0.78f, -1.0f), Vector3.zero, new Vector3(2.25f, 0.16f, 2.1f), crimson);
            TrainingVisualUtils.CreatePart("BedPillow", PrimitiveType.Cube, room.transform, new Vector3(-2.6f, 0.88f, -2.75f), Vector3.zero, new Vector3(1.5f, 0.22f, 0.65f), linen);
            TrainingVisualUtils.CreatePart("Headboard", PrimitiveType.Cube, room.transform, new Vector3(-2.6f, 1.35f, -3.35f), Vector3.zero, new Vector3(2.5f, 2.2f, 0.22f), wood);

            // Başucu sehpası ve Sultanlık Tacı (mirasın sembolü)
            TrainingVisualUtils.CreatePart("CrownStand", PrimitiveType.Cube, room.transform, new Vector3(2.8f, 0.55f, 1.8f), Vector3.zero, new Vector3(1.1f, 1.1f, 1.1f), wood);
            TrainingVisualUtils.CreatePart("CrownCushion", PrimitiveType.Cube, room.transform, new Vector3(2.8f, 1.18f, 1.8f), Vector3.zero, new Vector3(0.75f, 0.16f, 0.75f), crimson);
            TrainingVisualUtils.CreatePart("RoyalCrown", PrimitiveType.Cylinder, room.transform, new Vector3(2.8f, 1.42f, 1.8f), Vector3.zero, new Vector3(0.45f, 0.20f, 0.45f), gold);

            // Sabah güneş ışığı
            GameObject sunPt = new GameObject("MorningWindowLight");
            sunPt.transform.SetParent(room.transform, false);
            sunPt.transform.localPosition = new Vector3(0f, 2.4f, 4.2f);
            Light l = sunPt.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.92f, 0.74f);
            l.intensity = 16f;
            l.range = 16f;
        }

        private void AddPlatform(Transform parent, string name, PlatformKind kind, Vector3 center, Vector3 size, Material mat)
        {
            GameObject go = TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, parent, center, Vector3.zero, size, mat);
            Platforms.Add(new ParkourPlatform
            {
                Kind = kind,
                Center = center,
                HalfExtents = size * 0.5f,
                Visual = go.transform,
                BasePos = center,
                CrumbleState = 0,
                CrumbleTimer = 0f
            });
        }

        private void AddClimbWall(
            Transform parent, string name, float faceCenterX, float faceZ, float halfWidth, float bottomY, float topY,
            Vector3 topLandingPos, Material wallMat, Material gripMat, Material glowMat)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(parent, false);

            float h = topY - bottomY;
            TrainingVisualUtils.CreatePart("WallBody", PrimitiveType.Cube, group.transform,
                new Vector3(faceCenterX, bottomY + h * 0.5f, faceZ + 0.5f), Vector3.zero, new Vector3(halfWidth * 2.2f, h, 0.9f), wallMat);

            // Görünür altın/halat tırmanma basamakları
            int rungs = Mathf.Max(3, Mathf.RoundToInt(h / 0.75f));
            for (int i = 0; i < rungs; i++)
            {
                float y = bottomY + 0.55f + i * ((h - 0.85f) / Mathf.Max(1, rungs - 1));
                TrainingVisualUtils.CreatePart("Grip_" + i, PrimitiveType.Cube, group.transform,
                    new Vector3(faceCenterX, y, faceZ - 0.04f), Vector3.zero, new Vector3(halfWidth * 1.45f, 0.14f, 0.18f), gripMat);
            }
            AddHangingLantern(group.transform, new Vector3(faceCenterX - halfWidth, topY + 0.8f, faceZ - 0.2f), glowMat);
            AddHangingLantern(group.transform, new Vector3(faceCenterX + halfWidth, topY + 0.8f, faceZ - 0.2f), glowMat);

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

        private void AddFallingHazard(
            Transform parent, string name, Vector3 groundCenter, float radius, float topY,
            float cycleDuration, float phaseOffset, Material bodyMat, Material dangerMat)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(parent, false);

            GameObject body = TrainingVisualUtils.CreatePart("FallingBlock", PrimitiveType.Cube, group.transform,
                new Vector3(groundCenter.x, topY, groundCenter.z), new Vector3(0f, 18f, 0f),
                new Vector3(radius * 1.45f, 1.35f, radius * 1.45f), bodyMat);

            Material ringInst = new Material(dangerMat);
            GameObject ring = TrainingVisualUtils.CreatePart("WarningRing", PrimitiveType.Cylinder, group.transform,
                new Vector3(groundCenter.x, groundCenter.y + 0.04f, groundCenter.z), Vector3.zero,
                new Vector3(radius * 2.0f, 0.03f, radius * 2.0f), ringInst);

            Hazards.Add(new FallingHazard
            {
                DropCenter = groundCenter,
                Radius = radius,
                TopY = topY,
                GroundY = groundCenter.y,
                CycleDuration = cycleDuration,
                PhaseOffset = phaseOffset,
                FallingBody = body.transform,
                WarningRing = ring.GetComponent<Renderer>()
            });
        }

        private void AddHangingLantern(Transform parent, Vector3 pos, Material glowMat)
        {
            GameObject lGo = new GameObject("Lantern");
            lGo.transform.SetParent(parent, false);
            lGo.transform.position = pos;

            TrainingVisualUtils.CreatePart("Bulb", PrimitiveType.Sphere, lGo.transform,
                Vector3.zero, Vector3.zero, new Vector3(0.32f, 0.42f, 0.32f), glowMat);

            Light l = lGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.72f, 0.34f);
            l.intensity = 6.5f;
            l.range = 12f;
            _flickerLanterns.Add(l);
        }

        private void RegisterDissolvePart(Transform t)
        {
            _throneDissolveParts.Add(t);
            _thronePartBasePos.Add(t.position);
        }

        public void SetThroneWallsDissolve(float progress01)
        {
            float p = Mathf.Clamp01(progress01);
            for (int i = 0; i < _throneDissolveParts.Count; i++)
            {
                Transform t = _throneDissolveParts[i];
                if (t == null) continue;
                Vector3 basePos = _thronePartBasePos[i];
                // Duvarlar ve sütunlar sessizce aşağı süzülüp daralarak karanlığa karışır
                t.position = basePos + new Vector3(0f, -14f * p * p, 0f);
                t.gameObject.SetActive(p < 0.98f);
            }
        }

        public void SetFatherVisibility(float visibility01)
        {
            float v = Mathf.Clamp01(visibility01);
            if (FatherTransform == null) return;
            FatherTransform.gameObject.SetActive(v > 0.02f);

            for (int i = 0; i < _fatherRenderers.Count; i++)
            {
                if (_fatherRenderers[i] == null) continue;
                Color c = _fatherBaseColors[i];
                _fatherRenderers[i].material.color = Color.Lerp(new Color(0.08f, 0.07f, 0.12f, 1f), c, v);
            }
            if (FatherAuraLight != null)
            {
                Light l = FatherAuraLight.GetComponent<Light>();
                if (l != null) l.intensity = 10f * v;
            }
            FatherTransform.localScale = Vector3.one * Mathf.Lerp(0.75f, 1.0f, v);
        }

        public void ResetAllDynamicState()
        {
            for (int i = 0; i < Platforms.Count; i++)
            {
                ParkourPlatform p = Platforms[i];
                p.CrumbleState = 0;
                p.CrumbleTimer = 0f;
                if (p.Visual != null)
                {
                    p.Visual.position = p.BasePos;
                    p.Visual.gameObject.SetActive(true);
                }
            }
            SetThroneWallsDissolve(0f);
            SetFatherVisibility(1f);
        }

        private void Update()
        {
            for (int i = 0; i < _flickerLanterns.Count; i++)
            {
                if (_flickerLanterns[i] != null)
                {
                    _flickerLanterns[i].intensity = 5.8f + Mathf.PerlinNoise(Time.time * 4.5f, i * 2.1f) * 2.2f;
                }
            }
        }
    }
}
