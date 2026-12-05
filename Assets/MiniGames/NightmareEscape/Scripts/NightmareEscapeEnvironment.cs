using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.NightmareEscape
{
    public class CorridorDoor
    {
        public float Z;
        public Transform LeftPivot;
        public Transform RightPivot;
        public bool IsOpen;
        public float OpenBlend;
    }

    public class CorridorObstacle
    {
        public float Z;
        public float X;
        public float HalfWidth;
        public float HalfDepth;
        public float JumpHeight;
        public float Cooldown;
    }

    public class NightmareEscapeEnvironment : MonoBehaviour
    {
        public static readonly Vector3 CorridorSpawn = new Vector3(0f, 0f, 3f);
        public static readonly Vector3 ThroneRoomCenter = new Vector3(0f, 0f, 114f);
        public static readonly Vector3 SwordPedestalPos = new Vector3(0f, 0f, 112.5f);
        public static readonly Vector3 MorningRoomCenter = new Vector3(0f, 0f, 220f);
        public static readonly Vector3 MorningBedSpawn = new Vector3(-2.2f, 0f, 217.5f);
        public static readonly Vector3 MorningWindowPos = new Vector3(0f, 0f, 224.2f);

        public List<CorridorDoor> Doors { get; private set; } = new List<CorridorDoor>();
        public List<CorridorObstacle> Obstacles { get; private set; } = new List<CorridorObstacle>();

        public Transform MonsterTransform { get; private set; }
        public Transform MonsterLeftArm { get; private set; }
        public Transform MonsterRightArm { get; private set; }
        public GameObject PedestalSwordObject { get; private set; }
        public Transform FirstPersonSwordPivot { get; private set; }

        private float _monsterHoverPhase;
        private float _swordSwingTimer;

        public void BuildIfNeeded()
        {
            if (transform.Find("NightmareEscape_Root") != null) return;

            GameObject rootGo = new GameObject("NightmareEscape_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            BuildNightmareCorridorAndThrone(root);
            BuildSultanMonster(root);
            BuildMorningChamberAndCityView(root);
        }

        private void BuildNightmareCorridorAndThrone(Transform root)
        {
            GameObject palace = new GameObject("NightmarePalace");
            palace.transform.SetParent(root, false);

            Material darkStone = TrainingVisualUtils.CreateMaterial(new Color(0.14f, 0.12f, 0.16f), 0.22f);
            Material darkWall = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.13f, 0.18f), 0.14f);
            Material crimsonCarpet = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.07f, 0.09f), 0.12f);
            Material pillarMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.20f, 0.24f), 0.25f);
            Material doorWood = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.16f, 0.10f), 0.20f);
            Material goldTrim = TrainingVisualUtils.CreateMaterial(
                new Color(0.95f, 0.76f, 0.26f), 0.65f, 0.55f, new Color(0.40f, 0.28f, 0.05f));
            Material rubbleMat = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.26f, 0.26f), 0.15f);
            Material silverBlade = TrainingVisualUtils.CreateMaterial(
                new Color(0.86f, 0.90f, 0.96f), 0.85f, 0.90f, new Color(0.28f, 0.36f, 0.52f));

            // Koridor Zemini, Halısı, Duvarlar ve Tavan (Z = -12 .. 104)
            TrainingVisualUtils.CreatePart("CorridorFloor", PrimitiveType.Cube, palace.transform,
                new Vector3(0f, -0.25f, 46f), Vector3.zero, new Vector3(9f, 0.5f, 118f), darkStone);
            TrainingVisualUtils.CreatePart("CorridorCarpet", PrimitiveType.Cube, palace.transform,
                new Vector3(0f, 0.02f, 46f), Vector3.zero, new Vector3(3.6f, 0.04f, 116f), crimsonCarpet);
            TrainingVisualUtils.CreatePart("CorridorWall_L", PrimitiveType.Cube, palace.transform,
                new Vector3(-4.2f, 3.0f, 46f), Vector3.zero, new Vector3(0.6f, 6.0f, 118f), darkWall);
            TrainingVisualUtils.CreatePart("CorridorWall_R", PrimitiveType.Cube, palace.transform,
                new Vector3(4.2f, 3.0f, 46f), Vector3.zero, new Vector3(0.6f, 6.0f, 118f), darkWall);
            TrainingVisualUtils.CreatePart("CorridorCeiling", PrimitiveType.Cube, palace.transform,
                new Vector3(0f, 6.1f, 46f), Vector3.zero, new Vector3(9.4f, 0.5f, 118f), darkStone);

            // Koridor Sütunları
            for (float z = 0f; z <= 100f; z += 10f)
            {
                TrainingVisualUtils.CreatePart("Pillar_L_" + z, PrimitiveType.Cylinder, palace.transform,
                    new Vector3(-3.45f, 3.0f, z), Vector3.zero, new Vector3(0.55f, 3.0f, 0.55f), pillarMat);
                TrainingVisualUtils.CreatePart("Pillar_R_" + z, PrimitiveType.Cylinder, palace.transform,
                    new Vector3(3.45f, 3.0f, z), Vector3.zero, new Vector3(0.55f, 3.0f, 0.55f), pillarMat);
            }

            // 6 Atlanabilir Engel (Devrilmiş sütunlar & saray masaları)
            Obstacles.Clear();
            float[] obsZ = { 16f, 37f, 48f, 67f, 75f, 92f };
            for (int i = 0; i < obsZ.Length; i++)
            {
                float z = obsZ[i];
                TrainingVisualUtils.CreatePart("Obstacle_" + i, PrimitiveType.Cylinder, palace.transform,
                    new Vector3(0f, 0.36f, z), new Vector3(0f, 0f, 90f), new Vector3(0.66f, 3.3f, 0.66f), rubbleMat);
                Obstacles.Add(new CorridorObstacle
                {
                    Z = z,
                    X = 0f,
                    HalfWidth = 3.5f,
                    HalfDepth = 0.45f,
                    JumpHeight = 0.55f
                });
            }

            // 3 Açılması Gereken Büyük Saray Kapısı (Z = 28, 58, 86)
            Doors.Clear();
            float[] doorZs = { 28f, 58f, 86f };
            for (int i = 0; i < doorZs.Length; i++)
            {
                Doors.Add(BuildCorridorDoor(palace.transform, doorZs[i], doorWood, goldTrim, i));
            }

            // TAHT SALONU (Z = 104 .. 128)
            TrainingVisualUtils.CreatePart("ThroneFloor", PrimitiveType.Cube, palace.transform,
                new Vector3(0f, -0.25f, 116f), Vector3.zero, new Vector3(22f, 0.5f, 26f), darkStone);
            TrainingVisualUtils.CreatePart("ThroneCarpet", PrimitiveType.Cube, palace.transform,
                new Vector3(0f, 0.02f, 116f), Vector3.zero, new Vector3(6.5f, 0.04f, 22f), crimsonCarpet);
            TrainingVisualUtils.CreatePart("ThroneWall_N", PrimitiveType.Cube, palace.transform,
                new Vector3(0f, 4.0f, 128.5f), Vector3.zero, new Vector3(22f, 8.0f, 0.8f), darkWall);
            TrainingVisualUtils.CreatePart("ThroneWall_W", PrimitiveType.Cube, palace.transform,
                new Vector3(-10.6f, 4.0f, 116f), Vector3.zero, new Vector3(0.8f, 8.0f, 26f), darkWall);
            TrainingVisualUtils.CreatePart("ThroneWall_E", PrimitiveType.Cube, palace.transform,
                new Vector3(10.6f, 4.0f, 116f), Vector3.zero, new Vector3(0.8f, 8.0f, 26f), darkWall);
            TrainingVisualUtils.CreatePart("ThroneCeiling", PrimitiveType.Cube, palace.transform,
                new Vector3(0f, 8.0f, 116f), Vector3.zero, new Vector3(22f, 0.6f, 26f), darkStone);

            // Uzaktaki Karanlık Taht
            TrainingVisualUtils.CreatePart("ThroneDais", PrimitiveType.Cube, palace.transform,
                new Vector3(0f, 0.35f, 124.5f), Vector3.zero, new Vector3(5.6f, 0.7f, 4.2f), pillarMat);
            TrainingVisualUtils.CreatePart("ThroneSeat", PrimitiveType.Cube, palace.transform,
                new Vector3(0f, 1.35f, 125.2f), Vector3.zero, new Vector3(2.0f, 1.4f, 1.4f), goldTrim);
            TrainingVisualUtils.CreatePart("ThroneBack", PrimitiveType.Cube, palace.transform,
                new Vector3(0f, 2.75f, 125.8f), Vector3.zero, new Vector3(2.2f, 2.8f, 0.35f), goldTrim);

            // İlk Abinin Kılıcı Kaidesi (Z = 112.5)
            TrainingVisualUtils.CreatePart("SwordPedestal", PrimitiveType.Cylinder, palace.transform,
                SwordPedestalPos + new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(0.85f, 0.55f, 0.85f), pillarMat);

            GameObject swordObj = new GameObject("EldestBrotherSword");
            swordObj.transform.SetParent(palace.transform, false);
            swordObj.transform.position = SwordPedestalPos + new Vector3(0f, 1.55f, 0f);
            TrainingVisualUtils.CreatePart("Blade", PrimitiveType.Cube, swordObj.transform,
                new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(0.09f, 1.25f, 0.025f), silverBlade);
            TrainingVisualUtils.CreatePart("Guard", PrimitiveType.Cube, swordObj.transform,
                new Vector3(0f, -0.35f, 0f), Vector3.zero, new Vector3(0.36f, 0.06f, 0.07f), goldTrim);
            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cylinder, swordObj.transform,
                new Vector3(0f, -0.52f, 0f), Vector3.zero, new Vector3(0.055f, 0.16f, 0.055f), doorWood);
            PedestalSwordObject = swordObj;
        }

        private CorridorDoor BuildCorridorDoor(Transform parent, float z, Material woodMat, Material goldMat, int idx)
        {
            GameObject frame = new GameObject("PalaceDoor_" + idx);
            frame.transform.SetParent(parent, false);
            frame.transform.position = new Vector3(0f, 0f, z);

            TrainingVisualUtils.CreatePart("Header", PrimitiveType.Cube, frame.transform,
                new Vector3(0f, 4.9f, 0f), Vector3.zero, new Vector3(8.2f, 2.2f, 0.6f), woodMat);

            GameObject leftP = new GameObject("LeftPivot");
            leftP.transform.SetParent(frame.transform, false);
            leftP.transform.localPosition = new Vector3(-3.6f, 0f, 0f);
            TrainingVisualUtils.CreatePart("LeafL", PrimitiveType.Cube, leftP.transform,
                new Vector3(1.8f, 2.0f, 0f), Vector3.zero, new Vector3(3.6f, 4.0f, 0.28f), woodMat);
            TrainingVisualUtils.CreatePart("RingL", PrimitiveType.Sphere, leftP.transform,
                new Vector3(3.15f, 1.65f, -0.20f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.16f), goldMat);

            GameObject rightP = new GameObject("RightPivot");
            rightP.transform.SetParent(frame.transform, false);
            rightP.transform.localPosition = new Vector3(3.6f, 0f, 0f);
            TrainingVisualUtils.CreatePart("LeafR", PrimitiveType.Cube, rightP.transform,
                new Vector3(-1.8f, 2.0f, 0f), Vector3.zero, new Vector3(3.6f, 4.0f, 0.28f), woodMat);
            TrainingVisualUtils.CreatePart("RingR", PrimitiveType.Sphere, rightP.transform,
                new Vector3(-3.15f, 1.65f, -0.20f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.16f), goldMat);

            return new CorridorDoor { Z = z, LeftPivot = leftP.transform, RightPivot = rightP.transform };
        }

        private void BuildSultanMonster(Transform root)
        {
            GameObject monster = new GameObject("SultanMonster");
            monster.transform.SetParent(root, false);
            monster.transform.position = new Vector3(0f, 0f, -8f);
            MonsterTransform = monster.transform;

            Material shadowMat = TrainingVisualUtils.CreateMaterial(new Color(0.05f, 0.03f, 0.06f), 0.15f);
            Material cloakMat = TrainingVisualUtils.CreateMaterial(new Color(0.32f, 0.04f, 0.06f), 0.12f);
            Material crownGold = TrainingVisualUtils.CreateMaterial(
                new Color(0.98f, 0.76f, 0.22f), 0.65f, 0.55f, new Color(0.55f, 0.34f, 0.04f));
            Material eyeRed = TrainingVisualUtils.CreateMaterial(
                new Color(1f, 0.22f, 0.12f), 0.5f, 0f, new Color(2.0f, 0.35f, 0.10f));

            // Dev gölge gövde ve yırtık sultan kaftanı
            TrainingVisualUtils.CreatePart("ShadowTorso", PrimitiveType.Cylinder, monster.transform,
                new Vector3(0f, 1.55f, 0f), Vector3.zero, new Vector3(1.55f, 1.55f, 1.15f), shadowMat);
            TrainingVisualUtils.CreatePart("RoyalCloak", PrimitiveType.Cube, monster.transform,
                new Vector3(0f, 1.65f, -0.62f), new Vector3(10f, 0f, 0f), new Vector3(1.9f, 2.8f, 0.18f), cloakMat);
            TrainingVisualUtils.CreatePart("MonsterHead", PrimitiveType.Sphere, monster.transform,
                new Vector3(0f, 3.15f, 0.12f), Vector3.zero, new Vector3(0.86f, 0.96f, 0.86f), shadowMat);

            // Çatlak parlayan Sultan Tacı / Kavuğu
            TrainingVisualUtils.CreatePart("SultanCrown", PrimitiveType.Cylinder, monster.transform,
                new Vector3(0f, 3.72f, 0.10f), new Vector3(0f, 0f, 8f), new Vector3(0.74f, 0.30f, 0.74f), crownGold);

            // Parlayan Kızıl Gözler
            TrainingVisualUtils.CreatePart("EyeL", PrimitiveType.Sphere, monster.transform,
                new Vector3(-0.22f, 3.22f, 0.52f), Vector3.zero, new Vector3(0.16f, 0.12f, 0.10f), eyeRed);
            TrainingVisualUtils.CreatePart("EyeR", PrimitiveType.Sphere, monster.transform,
                new Vector3(0.22f, 3.22f, 0.52f), Vector3.zero, new Vector3(0.16f, 0.12f, 0.10f), eyeRed);

            // Uzun Uzanan Gölge Kollar
            GameObject lArm = new GameObject("MonsterArmL");
            lArm.transform.SetParent(monster.transform, false);
            lArm.transform.localPosition = new Vector3(-0.98f, 2.55f, 0.25f);
            TrainingVisualUtils.CreatePart("ArmMesh", PrimitiveType.Cube, lArm.transform,
                new Vector3(0f, -0.2f, 0.75f), new Vector3(16f, 10f, 0f), new Vector3(0.32f, 0.32f, 1.65f), shadowMat);
            MonsterLeftArm = lArm.transform;

            GameObject rArm = new GameObject("MonsterArmR");
            rArm.transform.SetParent(monster.transform, false);
            rArm.transform.localPosition = new Vector3(0.98f, 2.55f, 0.25f);
            TrainingVisualUtils.CreatePart("ArmMesh", PrimitiveType.Cube, rArm.transform,
                new Vector3(0f, -0.2f, 0.75f), new Vector3(16f, -10f, 0f), new Vector3(0.32f, 0.32f, 1.65f), shadowMat);
            MonsterRightArm = rArm.transform;
        }

        private void BuildMorningChamberAndCityView(Transform root)
        {
            GameObject morning = new GameObject("MorningPalaceChamber");
            morning.transform.SetParent(root, false);
            morning.transform.position = MorningRoomCenter;

            Material woodFloor = TrainingVisualUtils.CreateMaterial(new Color(0.46f, 0.32f, 0.20f), 0.22f);
            Material warmPlaster = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.83f, 0.72f), 0.14f);
            Material carpetWarm = TrainingVisualUtils.CreateMaterial(new Color(0.64f, 0.18f, 0.18f), 0.12f);
            Material bedCloth = TrainingVisualUtils.CreateMaterial(new Color(0.90f, 0.88f, 0.82f), 0.12f);
            Material cityStone = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.72f, 0.64f), 0.16f);
            Material roofClay = TrainingVisualUtils.CreateMaterial(new Color(0.68f, 0.32f, 0.20f), 0.18f);
            Material domeLead = TrainingVisualUtils.CreateMaterial(new Color(0.46f, 0.50f, 0.54f), 0.38f, 0.35f);
            Material hillGreen = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.44f, 0.28f), 0.10f);

            // Sabah Odası Zemini, Halısı, Duvarları (Kuzey duvarı geniş pencere boşluklu!)
            TrainingVisualUtils.CreatePart("RoomFloor", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(11f, 0.5f, 11f), woodFloor);
            TrainingVisualUtils.CreatePart("RoomCarpet", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(6.5f, 0.04f, 6.5f), carpetWarm);
            TrainingVisualUtils.CreatePart("Wall_S", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, 2.6f, -5.2f), Vector3.zero, new Vector3(11f, 5.2f, 0.5f), warmPlaster);
            TrainingVisualUtils.CreatePart("Wall_W", PrimitiveType.Cube, morning.transform,
                new Vector3(-5.2f, 2.6f, 0f), Vector3.zero, new Vector3(0.5f, 5.2f, 11f), warmPlaster);
            TrainingVisualUtils.CreatePart("Wall_E", PrimitiveType.Cube, morning.transform,
                new Vector3(5.2f, 2.6f, 0f), Vector3.zero, new Vector3(0.5f, 5.2f, 11f), warmPlaster);
            TrainingVisualUtils.CreatePart("Ceiling", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, 5.2f, 0f), Vector3.zero, new Vector3(11f, 0.4f, 11f), woodFloor);

            // Geniş Saray Penceresi Çerçevesi (Kuzey Duvarı — şehre açılır)
            TrainingVisualUtils.CreatePart("WindowSill", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, 0.55f, 5.2f), Vector3.zero, new Vector3(11f, 1.1f, 0.6f), warmPlaster);
            TrainingVisualUtils.CreatePart("WindowTop", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, 4.45f, 5.2f), Vector3.zero, new Vector3(11f, 1.5f, 0.6f), warmPlaster);
            TrainingVisualUtils.CreatePart("WindowPillarL", PrimitiveType.Cube, morning.transform,
                new Vector3(-4.1f, 2.6f, 5.2f), Vector3.zero, new Vector3(2.2f, 4.0f, 0.6f), warmPlaster);
            TrainingVisualUtils.CreatePart("WindowPillarR", PrimitiveType.Cube, morning.transform,
                new Vector3(4.1f, 2.6f, 5.2f), Vector3.zero, new Vector3(2.2f, 4.0f, 0.6f), warmPlaster);

            // Yatak
            TrainingVisualUtils.CreatePart("BedFrame", PrimitiveType.Cube, morning.transform,
                new Vector3(-3.3f, 0.35f, -2.5f), Vector3.zero, new Vector3(2.4f, 0.7f, 3.0f), woodFloor);
            TrainingVisualUtils.CreatePart("BedSheet", PrimitiveType.Cube, morning.transform,
                new Vector3(-3.3f, 0.74f, -2.5f), Vector3.zero, new Vector3(2.2f, 0.16f, 2.8f), bedCloth);

            // Pencereden Görünen Sabah İmparatorluk Şehri Silüeti (Kubbe, Minare, Çatılar, Tepeler)
            TrainingVisualUtils.CreatePart("CityBaseHills", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, -6.5f, 48f), Vector3.zero, new Vector3(110f, 6f, 80f), hillGreen);

            System.Random rng = new System.Random(505);
            for (int i = 0; i < 28; i++)
            {
                float x = ((float)rng.NextDouble() * 2f - 1f) * 34f;
                float z = 18f + (float)rng.NextDouble() * 38f;
                float h = 2.6f + (float)rng.NextDouble() * 4.2f;
                float w = 2.4f + (float)rng.NextDouble() * 3.0f;
                TrainingVisualUtils.CreatePart("House_" + i, PrimitiveType.Cube, morning.transform,
                    new Vector3(x, -3.5f + h * 0.5f, z), Vector3.zero, new Vector3(w, h, w), cityStone);
                TrainingVisualUtils.CreatePart("Roof_" + i, PrimitiveType.Cube, morning.transform,
                    new Vector3(x, -3.5f + h + 0.3f, z), Vector3.zero, new Vector3(w + 0.3f, 0.55f, w + 0.3f), roofClay);
            }

            // Ufukta Büyük Kubbeli Cami & Minareler
            TrainingVisualUtils.CreatePart("GrandMosqueBase", PrimitiveType.Cube, morning.transform,
                new Vector3(4f, -0.5f, 36f), Vector3.zero, new Vector3(11f, 6.5f, 11f), cityStone);
            TrainingVisualUtils.CreatePart("GrandDome", PrimitiveType.Sphere, morning.transform,
                new Vector3(4f, 3.2f, 36f), Vector3.zero, new Vector3(9.5f, 6.8f, 9.5f), domeLead);
            TrainingVisualUtils.CreatePart("Minaret_L", PrimitiveType.Cylinder, morning.transform,
                new Vector3(-2.5f, 4.2f, 35f), Vector3.zero, new Vector3(0.75f, 7.5f, 0.75f), cityStone);
            TrainingVisualUtils.CreatePart("Minaret_R", PrimitiveType.Cylinder, morning.transform,
                new Vector3(10.5f, 4.2f, 35f), Vector3.zero, new Vector3(0.75f, 7.5f, 0.75f), cityStone);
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
            pivot.transform.localPosition = new Vector3(0.42f, -0.32f, 0.74f);
            pivot.transform.localRotation = Quaternion.Euler(12f, -16f, 14f);
            FirstPersonSwordPivot = pivot.transform;

            Material bladeMat = TrainingVisualUtils.CreateMaterial(
                new Color(0.88f, 0.92f, 0.98f), 0.85f, 0.90f, new Color(0.24f, 0.32f, 0.48f));
            Material goldMat = TrainingVisualUtils.CreateMaterial(new Color(0.92f, 0.72f, 0.24f), 0.65f, 0.75f);
            Material gripMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.14f, 0.09f), 0.2f);

            TrainingVisualUtils.CreatePart("Blade", PrimitiveType.Cube, pivot.transform,
                new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.06f, 0.82f, 0.016f), bladeMat);
            TrainingVisualUtils.CreatePart("Guard", PrimitiveType.Cube, pivot.transform,
                new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.24f, 0.032f, 0.042f), goldMat);
            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cylinder, pivot.transform,
                new Vector3(0f, -0.10f, 0f), Vector3.zero, new Vector3(0.036f, 0.11f, 0.036f), gripMat);
        }

        public void TriggerSwordSlashVisual()
        {
            _swordSwingTimer = 0.30f;
        }

        public void ResetDoorsAndSword()
        {
            for (int i = 0; i < Doors.Count; i++)
            {
                Doors[i].IsOpen = false;
                Doors[i].OpenBlend = 0f;
                Doors[i].LeftPivot.localRotation = Quaternion.identity;
                Doors[i].RightPivot.localRotation = Quaternion.identity;
            }
            if (PedestalSwordObject != null) PedestalSwordObject.SetActive(true);
            if (FirstPersonSwordPivot != null) FirstPersonSwordPivot.gameObject.SetActive(false);
            if (MonsterTransform != null)
            {
                MonsterTransform.gameObject.SetActive(true);
                MonsterTransform.localScale = Vector3.one;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Açılan kapı animasyonu
            for (int i = 0; i < Doors.Count; i++)
            {
                CorridorDoor d = Doors[i];
                if (d.IsOpen && d.OpenBlend < 1f)
                {
                    d.OpenBlend = Mathf.Min(1f, d.OpenBlend + dt * 4.5f);
                    float a = Mathf.Lerp(0f, 86f, Mathf.SmoothStep(0f, 1f, d.OpenBlend));
                    d.LeftPivot.localRotation = Quaternion.Euler(0f, -a, 0f);
                    d.RightPivot.localRotation = Quaternion.Euler(0f, a, 0f);
                }
            }

            // Kaidedeki kılıç hafifçe döner
            if (PedestalSwordObject != null && PedestalSwordObject.activeSelf)
            {
                PedestalSwordObject.transform.Rotate(Vector3.up, 36f * dt, Space.World);
            }

            // Canavar Sultan tehditkâr salınım
            if (MonsterTransform != null && MonsterTransform.gameObject.activeSelf)
            {
                _monsterHoverPhase += dt * 4.5f;
                float armWave = Mathf.Sin(_monsterHoverPhase) * 14f;
                if (MonsterLeftArm != null) MonsterLeftArm.localRotation = Quaternion.Euler(armWave, 0f, 0f);
                if (MonsterRightArm != null) MonsterRightArm.localRotation = Quaternion.Euler(-armWave, 0f, 0f);
            }

            // Eldeki kılıç savurma animasyonu
            if (FirstPersonSwordPivot != null && FirstPersonSwordPivot.gameObject.activeSelf)
            {
                if (_swordSwingTimer > 0f)
                {
                    _swordSwingTimer = Mathf.Max(0f, _swordSwingTimer - dt);
                    float k = Mathf.Sin((_swordSwingTimer / 0.30f) * Mathf.PI);
                    FirstPersonSwordPivot.localPosition = Vector3.Lerp(new Vector3(0.42f, -0.32f, 0.74f), new Vector3(-0.18f, -0.10f, 0.92f), k);
                    FirstPersonSwordPivot.localRotation = Quaternion.Euler(Mathf.Lerp(12f, 58f, k), Mathf.Lerp(-16f, 44f, k), Mathf.Lerp(14f, -55f, k));
                }
                else
                {
                    FirstPersonSwordPivot.localPosition = new Vector3(0.42f, -0.32f, 0.74f);
                    FirstPersonSwordPivot.localRotation = Quaternion.Euler(12f, -16f, 14f);
                }
            }
        }
    }
}
