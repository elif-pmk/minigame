using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using UnityEngine;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// 600 yıl sonraki modern kurumsal plaza ofisi.
    /// Soğuk floresanlı gri ofisin tam ortasında, kahramanın oyun boyunca tanınan kişiliğini
    /// (hayvan sevgisi, gizli şiir/müzik tutkusu, çocukluk tahta atı, anne şefkati ve aile bağları)
    /// yansıtan sıcak ve kişiselleştirilmiş bir çalışma masası kurulur.
    /// </summary>
    public class FinalOfficeEnvironment : MonoBehaviour
    {
        public static readonly Color SkyBackdropColor = new Color(0.06f, 0.08f, 0.13f, 1f);
        private static readonly Color OfficeAmbientColor = new Color(0.24f, 0.27f, 0.33f, 1f);
        private static readonly Color BlackoutAmbientColor = new Color(0.008f, 0.009f, 0.014f, 1f);

        public Vector3 PlayerSpawn { get; private set; }
        public Vector3 SeatedEyePos { get; private set; }
        public Vector3 MonitorLookPoint { get; private set; }
        public Vector3 DeskInteractPoint { get; private set; }
        public Vector3 WoodenHorseInteractPoint { get; private set; }
        public Vector3 NotebookInteractPoint { get; private set; }
        public Vector3 PhotoInteractPoint { get; private set; }
        public Vector3 HeadphonesInteractPoint { get; private set; }
        public Vector3 PinboardInteractPoint { get; private set; }
        public Vector3 CoffeeInteractPoint { get; private set; }
        public Vector3 WindowInteractPoint { get; private set; }
        public Vector3 ClockInteractPoint { get; private set; }
        public Vector3 ManagerSpawnPos { get; private set; }
        public Vector3 ManagerWaypointPos { get; private set; }
        public Vector3 ManagerStopPos { get; private set; }
        public OfficeSealFigurine SealFigurine { get; private set; }
        public Transform WoodenHorseTransform { get; private set; }

        private readonly List<Light> _officeLights = new List<Light>();
        private readonly List<float> _officeLightIntensities = new List<float>();
        private readonly List<Material> _emissiveMaterials = new List<Material>();
        private readonly List<Color> _emissiveBaseColors = new List<Color>();
        private Material _monitorScreenMat;
        private Color _monitorScreenBaseEmission;
        private Light _deskLampLight;
        private float _deskLampBaseIntensity;

        private float _lightLevel = 1f;
        private float _lightTarget = 1f;
        private float _lightSpeed = 1f;

        public void Build()
        {
            GameObject rootGo = new GameObject("FinalOffice_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            SetupAmbience();
            BuildArchitecture(root);
            BuildCitySkyline(root);
            BuildPlayerWorkstation(root);
            BuildSurroundingOffice(root);
            BuildLights(root);

            PlayerSpawn = new Vector3(0.42f, 0f, -0.58f);
            SeatedEyePos = new Vector3(0.02f, 1.24f, 0.56f);
            MonitorLookPoint = new Vector3(0.06f, 1.07f, 1.56f);
            DeskInteractPoint = new Vector3(0.08f, 1.04f, 1.56f);
            WoodenHorseInteractPoint = new Vector3(-0.22f, 0.83f, 1.44f);
            NotebookInteractPoint = new Vector3(-0.44f, 0.78f, 1.07f);
            PhotoInteractPoint = new Vector3(-0.56f, 0.87f, 1.60f);
            HeadphonesInteractPoint = new Vector3(0.68f, 0.81f, 1.36f);
            PinboardInteractPoint = new Vector3(-0.48f, 1.17f, 1.77f);
            CoffeeInteractPoint = new Vector3(0.66f, 0.84f, 1.12f);
            WindowInteractPoint = new Vector3(4.9f, 1.55f, 1.35f);
            ClockInteractPoint = new Vector3(0.0f, 2.38f, 5.25f);

            ManagerSpawnPos = new Vector3(2.55f, 0f, -3.55f);
            ManagerWaypointPos = new Vector3(1.75f, 0f, -0.45f);
            ManagerStopPos = new Vector3(1.18f, 0f, 0.92f);
        }

        private static void SetupAmbience()
        {
            LocationAtmosphere.SetAmbient(OfficeAmbientColor, 1.35f, 0.45f);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.25f;

            Light[] existing = FindObjectsByType<Light>();
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i].type == LightType.Directional)
                {
                    existing[i].enabled = false;
                }
            }
        }

        // ------------------------------------------------------------------
        // Mimari: Zemin, tavan, duvarlar, cam cephe ve floresan paneller
        // ------------------------------------------------------------------

        private void BuildArchitecture(Transform root)
        {
            Material carpet = CreateCarpetMaterial();
            Material wallPlaster = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.78f, 0.81f), 0.08f);
            Material accentWall = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.28f, 0.34f), 0.14f);
            Material ceilingGrid = TrainingVisualUtils.CreateMaterial(new Color(0.82f, 0.84f, 0.87f), 0.06f);
            Material aluminum = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.24f, 0.27f), 0.55f, 0.72f);
            Material pillarMat = TrainingVisualUtils.CreateMaterial(new Color(0.68f, 0.70f, 0.73f), 0.12f);
            Material ledLens = RegisterEmissive(
                TrainingVisualUtils.CreateMaterial(new Color(0.92f, 0.96f, 1f), 0.2f, 0f, new Color(0.84f, 0.91f, 1f) * 1.9f),
                new Color(0.84f, 0.91f, 1f) * 1.9f);

            // Zemin (X: -5.2..5.2, Z: -4.5..5.5)
            TrainingVisualUtils.CreatePart("Floor", PrimitiveType.Cube, root,
                new Vector3(0f, -0.1f, 0.5f), Vector3.zero, new Vector3(10.8f, 0.2f, 10.4f), carpet, false);

            // Tavan (Y = 3.15)
            TrainingVisualUtils.CreatePart("Ceiling", PrimitiveType.Cube, root,
                new Vector3(0f, 3.25f, 0.5f), Vector3.zero, new Vector3(10.8f, 0.2f, 10.4f), ceilingGrid, false);

            // Sol, arka ve ön duvarlar
            TrainingVisualUtils.CreatePart("Wall_West", PrimitiveType.Cube, root,
                new Vector3(-5.25f, 1.58f, 0.5f), Vector3.zero, new Vector3(0.3f, 3.25f, 10.4f), wallPlaster, false);
            TrainingVisualUtils.CreatePart("Wall_South", PrimitiveType.Cube, root,
                new Vector3(0f, 1.58f, -4.55f), Vector3.zero, new Vector3(10.8f, 3.25f, 0.3f), wallPlaster, false);
            TrainingVisualUtils.CreatePart("Wall_North", PrimitiveType.Cube, root,
                new Vector3(0f, 1.58f, 5.55f), Vector3.zero, new Vector3(10.8f, 3.25f, 0.3f), accentWall, false);

            // Sağ cephe: tabandan tavana plaza cam duvarı
            TrainingVisualUtils.CreatePart("WindowSill_East", PrimitiveType.Cube, root,
                new Vector3(5.15f, 0.32f, 0.5f), Vector3.zero, new Vector3(0.24f, 0.64f, 10.4f), aluminum, false);
            TrainingVisualUtils.CreatePart("WindowHeader_East", PrimitiveType.Cube, root,
                new Vector3(5.15f, 2.98f, 0.5f), Vector3.zero, new Vector3(0.24f, 0.34f, 10.4f), aluminum, false);

            GameObject glassCol = new GameObject("WindowCollider_East");
            glassCol.transform.SetParent(root, false);
            glassCol.transform.localPosition = new Vector3(5.15f, 1.6f, 0.5f);
            BoxCollider bc = glassCol.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.2f, 3.2f, 10.4f);

            for (int i = 0; i < 6; i++)
            {
                float z = -4.2f + i * 1.9f;
                TrainingVisualUtils.CreatePart("Mullion_" + i, PrimitiveType.Cube, root,
                    new Vector3(5.12f, 1.65f, z), Vector3.zero, new Vector3(0.10f, 2.65f, 0.08f), aluminum);
            }
            TrainingVisualUtils.CreatePart("Transom_East", PrimitiveType.Cube, root,
                new Vector3(5.12f, 2.15f, 0.5f), Vector3.zero, new Vector3(0.08f, 0.07f, 10.2f), aluminum);

            // Süpürgelikler & kolon
            TrainingVisualUtils.CreatePart("Skirting_West", PrimitiveType.Cube, root,
                new Vector3(-5.08f, 0.06f, 0.5f), Vector3.zero, new Vector3(0.04f, 0.12f, 10.2f), aluminum);
            TrainingVisualUtils.CreatePart("Skirting_North", PrimitiveType.Cube, root,
                new Vector3(0f, 0.06f, 5.38f), Vector3.zero, new Vector3(10.2f, 0.12f, 0.04f), aluminum);
            TrainingVisualUtils.CreatePart("Column_NW", PrimitiveType.Cube, root,
                new Vector3(-2.6f, 1.58f, 3.8f), Vector3.zero, new Vector3(0.45f, 3.16f, 0.45f), pillarMat, false);

            // Tavan LED floresan panelleri
            float[] panelX = { -2.1f, 0.4f, 3.0f };
            float[] panelZ = { -1.5f, 1.6f };
            for (int ix = 0; ix < panelX.Length; ix++)
            {
                for (int iz = 0; iz < panelZ.Length; iz++)
                {
                    Vector3 pos = new Vector3(panelX[ix], 3.11f, panelZ[iz]);
                    TrainingVisualUtils.CreatePart("LedFrame_" + ix + "_" + iz, PrimitiveType.Cube, root,
                        pos + Vector3.up * 0.02f, Vector3.zero, new Vector3(1.36f, 0.04f, 0.46f), aluminum);
                    TrainingVisualUtils.CreatePart("LedLens_" + ix + "_" + iz, PrimitiveType.Cube, root,
                        pos, Vector3.zero, new Vector3(1.26f, 0.02f, 0.36f), ledLens);
                }
            }

            BuildWallClock(root, new Vector3(0f, 2.38f, 5.36f));
            BuildCorporatePoster(root, new Vector3(-2.85f, 1.75f, 5.37f));
            BuildCorporatePoster(root, new Vector3(2.85f, 1.75f, 5.37f));
        }

        private void BuildWallClock(Transform root, Vector3 pos)
        {
            Material rim = TrainingVisualUtils.CreateMaterial(new Color(0.14f, 0.16f, 0.19f), 0.5f, 0.5f);
            Material face = TrainingVisualUtils.CreateMaterial(new Color(0.93f, 0.94f, 0.96f), 0.25f);
            Material hand = TrainingVisualUtils.CreateMaterial(new Color(0.10f, 0.11f, 0.13f), 0.4f);
            Material redHand = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.16f, 0.16f), 0.4f);

            GameObject clock = new GameObject("WallClock_1847");
            clock.transform.SetParent(root, false);
            clock.transform.localPosition = pos;

            TrainingVisualUtils.CreatePart("Rim", PrimitiveType.Cylinder, clock.transform,
                Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.44f, 0.025f, 0.44f), rim);
            TrainingVisualUtils.CreatePart("Face", PrimitiveType.Cylinder, clock.transform,
                new Vector3(0f, 0f, -0.015f), new Vector3(90f, 0f, 0f), new Vector3(0.39f, 0.012f, 0.39f), face);

            for (int h = 0; h < 12; h++)
            {
                float ang = h * 30f * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(ang) * 0.16f, Mathf.Cos(ang) * 0.16f, -0.025f);
                TrainingVisualUtils.CreatePart("Tick_" + h, PrimitiveType.Cube, clock.transform,
                    p, new Vector3(0f, 0f, -h * 30f), new Vector3(0.008f, h % 3 == 0 ? 0.028f : 0.014f, 0.006f), hand);
            }

            TrainingVisualUtils.CreatePart("HourHand", PrimitiveType.Cube, clock.transform,
                new Vector3(-0.02f, -0.045f, -0.03f), new Vector3(0f, 0f, -203f), new Vector3(0.014f, 0.10f, 0.006f), hand);
            TrainingVisualUtils.CreatePart("MinuteHand", PrimitiveType.Cube, clock.transform,
                new Vector3(-0.06f, 0.02f, -0.033f), new Vector3(0f, 0f, -282f), new Vector3(0.010f, 0.145f, 0.006f), hand);
            TrainingVisualUtils.CreatePart("SecondPin", PrimitiveType.Sphere, clock.transform,
                new Vector3(0f, 0f, -0.036f), Vector3.zero, new Vector3(0.022f, 0.022f, 0.012f), redHand);
        }

        private void BuildCorporatePoster(Transform root, Vector3 pos)
        {
            Material frame = TrainingVisualUtils.CreateMaterial(new Color(0.12f, 0.13f, 0.16f), 0.45f, 0.4f);
            Material paper = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.90f, 0.93f), 0.12f);
            Material barBlue = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.34f, 0.56f), 0.2f);
            Material barTeal = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.52f, 0.58f), 0.2f);

            GameObject poster = new GameObject("CorporatePoster");
            poster.transform.SetParent(root, false);
            poster.transform.localPosition = pos;

            TrainingVisualUtils.CreatePart("Frame", PrimitiveType.Cube, poster.transform,
                Vector3.zero, Vector3.zero, new Vector3(0.82f, 1.08f, 0.03f), frame);
            TrainingVisualUtils.CreatePart("Mat", PrimitiveType.Cube, poster.transform,
                new Vector3(0f, 0f, -0.014f), Vector3.zero, new Vector3(0.74f, 0.98f, 0.01f), paper);
            TrainingVisualUtils.CreatePart("Bar1", PrimitiveType.Cube, poster.transform,
                new Vector3(-0.18f, -0.14f, -0.022f), Vector3.zero, new Vector3(0.10f, 0.22f, 0.006f), barBlue);
            TrainingVisualUtils.CreatePart("Bar2", PrimitiveType.Cube, poster.transform,
                new Vector3(-0.04f, -0.06f, -0.022f), Vector3.zero, new Vector3(0.10f, 0.38f, 0.006f), barTeal);
            TrainingVisualUtils.CreatePart("Bar3", PrimitiveType.Cube, poster.transform,
                new Vector3(0.10f, 0.04f, -0.022f), Vector3.zero, new Vector3(0.10f, 0.58f, 0.006f), barBlue);
            TrainingVisualUtils.CreatePart("TitleBar", PrimitiveType.Cube, poster.transform,
                new Vector3(0f, -0.36f, -0.022f), Vector3.zero, new Vector3(0.52f, 0.03f, 0.006f), frame);
        }

        // ------------------------------------------------------------------
        // Cam dışındaki plaza gökdelenleri
        // ------------------------------------------------------------------

        private void BuildCitySkyline(Transform root)
        {
            GameObject city = new GameObject("CitySkyline");
            city.transform.SetParent(root, false);

            Material towerDark = TrainingVisualUtils.CreateMaterial(new Color(0.07f, 0.09f, 0.14f), 0.35f, 0.2f);
            Material towerMid = TrainingVisualUtils.CreateMaterial(new Color(0.10f, 0.12f, 0.18f), 0.35f, 0.2f);
            Material litCool = RegisterEmissive(
                TrainingVisualUtils.CreateMaterial(new Color(0.65f, 0.78f, 0.95f), 0.1f, 0f, new Color(0.55f, 0.72f, 0.96f) * 1.15f),
                new Color(0.55f, 0.72f, 0.96f) * 1.15f);
            Material litWarm = RegisterEmissive(
                TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.86f, 0.68f), 0.1f, 0f, new Color(0.92f, 0.78f, 0.52f) * 0.95f),
                new Color(0.92f, 0.78f, 0.52f) * 0.95f);

            float[] xPos = { 16f, 21f, 18f, 25f, 17f, 23f, 28f };
            float[] zPos = { -9f, -4.5f, -0.5f, 2.5f, 6.0f, 10.5f, -1.5f };
            float[] widths = { 4.2f, 5.0f, 4.6f, 5.5f, 4.4f, 5.2f, 6.0f };
            float[] heights = { 26f, 34f, 29f, 38f, 24f, 31f, 42f };

            System.Random rng = new System.Random(600);
            for (int i = 0; i < xPos.Length; i++)
            {
                float h = heights[i];
                float w = widths[i];
                Vector3 bPos = new Vector3(xPos[i], h * 0.35f - 8f, zPos[i]);
                TrainingVisualUtils.CreatePart("Tower_" + i, PrimitiveType.Cube, city.transform,
                    bPos, Vector3.zero, new Vector3(w * 0.7f, h, w), i % 2 == 0 ? towerDark : towerMid);

                float faceX = bPos.x - w * 0.36f;
                for (int row = 0; row < 10; row++)
                {
                    float wy = -2.2f + row * 1.15f;
                    for (int col = -1; col <= 1; col++)
                    {
                        if (rng.NextDouble() < 0.38) continue;
                        float wz = zPos[i] + col * (w * 0.27f);
                        Material wm = rng.NextDouble() < 0.72 ? litCool : litWarm;
                        TrainingVisualUtils.CreatePart("Win_" + i + "_" + row + "_" + col, PrimitiveType.Cube, city.transform,
                            new Vector3(faceX, wy, wz), Vector3.zero, new Vector3(0.08f, 0.42f, w * 0.20f), wm);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Oyuncunun KİŞİSELLEŞTİRİLMİŞ çalışma masası (kahramanın kişiliği)
        // ------------------------------------------------------------------

        private void BuildPlayerWorkstation(Transform root)
        {
            Material deskTop = TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.67f, 0.56f), 0.28f);
            Material deskMetal = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.20f, 0.23f), 0.55f, 0.68f);
            Material partitionFabric = TrainingVisualUtils.CreateMaterial(new Color(0.32f, 0.37f, 0.44f), 0.06f);
            Material partitionTrim = TrainingVisualUtils.CreateMaterial(new Color(0.58f, 0.60f, 0.64f), 0.45f, 0.55f);
            Material plasticDark = TrainingVisualUtils.CreateMaterial(new Color(0.11f, 0.12f, 0.14f), 0.35f);
            Material keyMat = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.22f, 0.25f), 0.25f);
            Material paperCup = TrainingVisualUtils.CreateMaterial(new Color(0.92f, 0.90f, 0.85f), 0.15f);
            Material cupSleeve = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.46f, 0.30f), 0.1f);
            Material folderBlue = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.29f, 0.48f), 0.2f);
            Material folderGrey = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.39f, 0.42f), 0.2f);
            Material paperWhite = TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.95f, 0.92f), 0.08f);
            Material stickyYellow = TrainingVisualUtils.CreateMaterial(new Color(0.98f, 0.88f, 0.38f), 0.1f);
            Material stickyPink = TrainingVisualUtils.CreateMaterial(new Color(0.96f, 0.62f, 0.68f), 0.1f);
            Material chairFabric = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.18f, 0.22f), 0.12f);

            GameObject station = new GameObject("PlayerWorkstation");
            station.transform.SetParent(root, false);

            // Masa tablası (Z = 1.35, üst yüzey Y = 0.76)
            TrainingVisualUtils.CreatePart("DeskTop", PrimitiveType.Cube, station.transform,
                new Vector3(0f, 0.74f, 1.35f), Vector3.zero, new Vector3(1.76f, 0.04f, 0.84f), deskTop, false);

            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("DeskLegF_" + side, PrimitiveType.Cube, station.transform,
                    new Vector3(side * 0.82f, 0.36f, 1.71f), Vector3.zero, new Vector3(0.05f, 0.72f, 0.05f), deskMetal);
                TrainingVisualUtils.CreatePart("DeskLegB_" + side, PrimitiveType.Cube, station.transform,
                    new Vector3(side * 0.82f, 0.36f, 0.99f), Vector3.zero, new Vector3(0.05f, 0.72f, 0.05f), deskMetal);
                TrainingVisualUtils.CreatePart("DeskSideBar_" + side, PrimitiveType.Cube, station.transform,
                    new Vector3(side * 0.82f, 0.05f, 1.35f), Vector3.zero, new Vector3(0.04f, 0.04f, 0.74f), deskMetal);
            }
            TrainingVisualUtils.CreatePart("DeskModesty", PrimitiveType.Cube, station.transform,
                new Vector3(0f, 0.44f, 1.73f), Vector3.zero, new Vector3(1.60f, 0.52f, 0.025f), deskMetal);

            // Kübik bölme duvarları (ön ve sol; sağ koridora açık)
            TrainingVisualUtils.CreatePart("Partition_Front", PrimitiveType.Cube, station.transform,
                new Vector3(-0.10f, 0.68f, 1.82f), Vector3.zero, new Vector3(2.18f, 1.36f, 0.06f), partitionFabric, false);
            TrainingVisualUtils.CreatePart("Partition_FrontTrim", PrimitiveType.Cube, station.transform,
                new Vector3(-0.10f, 1.37f, 1.82f), Vector3.zero, new Vector3(2.20f, 0.03f, 0.075f), partitionTrim);

            TrainingVisualUtils.CreatePart("Partition_Left", PrimitiveType.Cube, station.transform,
                new Vector3(-1.14f, 0.68f, 1.02f), Vector3.zero, new Vector3(0.06f, 1.36f, 1.66f), partitionFabric, false);
            TrainingVisualUtils.CreatePart("Partition_LeftTrim", PrimitiveType.Cube, station.transform,
                new Vector3(-1.14f, 1.37f, 1.02f), Vector3.zero, new Vector3(0.075f, 0.03f, 1.68f), partitionTrim);

            // Monitör (Excel/KPI penceresinin arkasında ufak bir yeşil çayır masaüstü duvar kağıdı kenarı görünür)
            GameObject monitor = new GameObject("Monitor");
            monitor.transform.SetParent(station.transform, false);
            monitor.transform.localPosition = new Vector3(0.08f, 0.76f, 1.58f);

            TrainingVisualUtils.CreatePart("StandBase", PrimitiveType.Cube, monitor.transform,
                new Vector3(0f, 0.01f, 0f), Vector3.zero, new Vector3(0.24f, 0.018f, 0.18f), deskMetal);
            TrainingVisualUtils.CreatePart("StandNeck", PrimitiveType.Cube, monitor.transform,
                new Vector3(0f, 0.16f, 0.04f), new Vector3(-8f, 0f, 0f), new Vector3(0.055f, 0.30f, 0.03f), deskMetal);
            TrainingVisualUtils.CreatePart("Bezel", PrimitiveType.Cube, monitor.transform,
                new Vector3(0f, 0.33f, -0.01f), Vector3.zero, new Vector3(0.72f, 0.42f, 0.028f), plasticDark);

            _monitorScreenMat = CreateMonitorScreenMaterial();
            _monitorScreenBaseEmission = new Color(0.86f, 0.91f, 0.98f) * 1.15f;
            RegisterEmissive(_monitorScreenMat, _monitorScreenBaseEmission);

            TrainingVisualUtils.CreatePart("Screen", PrimitiveType.Quad, monitor.transform,
                new Vector3(0f, 0.335f, -0.026f), Vector3.zero, new Vector3(0.68f, 0.38f, 1f), _monitorScreenMat);

            TrainingVisualUtils.CreatePart("Sticky1", PrimitiveType.Cube, monitor.transform,
                new Vector3(0.30f, 0.14f, -0.027f), new Vector3(0f, 0f, -5f), new Vector3(0.068f, 0.068f, 0.004f), stickyYellow);
            TrainingVisualUtils.CreatePart("Sticky2", PrimitiveType.Cube, monitor.transform,
                new Vector3(-0.31f, 0.145f, -0.027f), new Vector3(0f, 0f, 4f), new Vector3(0.064f, 0.064f, 0.004f), stickyPink);

            // Klavye ve fare
            TrainingVisualUtils.CreatePart("KeyboardBase", PrimitiveType.Cube, station.transform,
                new Vector3(0.04f, 0.772f, 1.22f), new Vector3(4f, 0f, 0f), new Vector3(0.42f, 0.018f, 0.14f), plasticDark);
            TrainingVisualUtils.CreatePart("KeyboardKeys", PrimitiveType.Cube, station.transform,
                new Vector3(0.04f, 0.783f, 1.22f), new Vector3(4f, 0f, 0f), new Vector3(0.39f, 0.008f, 0.115f), keyMat);
            TrainingVisualUtils.CreatePart("MousePad", PrimitiveType.Cube, station.transform,
                new Vector3(0.42f, 0.763f, 1.22f), Vector3.zero, new Vector3(0.22f, 0.004f, 0.18f), plasticDark);
            TrainingVisualUtils.CreatePart("Mouse", PrimitiveType.Sphere, station.transform,
                new Vector3(0.41f, 0.778f, 1.22f), Vector3.zero, new Vector3(0.062f, 0.032f, 0.105f), keyMat);

            // ==================================================================
            // KAHRAMANIN KİŞİLİĞİNE GÖRE KİŞİSELLEŞTİRİLMİŞ MASA EŞYALARI
            // ==================================================================

            // 1) Sevimli Beyaz Fok Biblosu (sıcak masa lambasının altında, sol önde)
            SealFigurine = OfficeSealFigurine.Create(
                station.transform,
                new Vector3(-0.46f, 0.76f, 1.32f),
                148f);

            // 2) Çocukluktan kalma Minyatür Tahta At (PrinceRoom & ahır hatırası — monitörün sol yanında)
            WoodenHorseTransform = BuildDeskWoodenHorse(station.transform, new Vector3(-0.22f, 0.76f, 1.44f), 126f);

            // 3) Çerçeveli Çiftlik / At & Köpek Fotoğrafı (sol arka köşe, lambanın sıcak ışığında)
            BuildDeskPhotoFrame(station.transform, new Vector3(-0.56f, 0.76f, 1.60f), 152f);

            // 4) Açık Şiir Defteri & Dolma Kalem (TamburGazel / Mahlas: Sükuti hatırası — sol önde)
            BuildDeskPoetryNotebook(station.transform, new Vector3(-0.44f, 0.76f, 1.07f), 16f);

            // 5) Kişisel Kübik Panosu (Kardeşin çizdiği resim, sinema bileti notu, eczane hatırlatması, şiir kâğıdı)
            BuildCubiclePinboard(station.transform);

            // 6) Kulaklık (gürültülü ofiste sessiz müzik/tambur kaçamağı — sağ orta)
            BuildDeskHeadphones(station.transform, new Vector3(0.68f, 0.76f, 1.36f), -24f);

            // 7) Sıcak ışıklı masa lambası
            BuildDeskLamp(station.transform, new Vector3(-0.74f, 0.76f, 1.58f));

            // 8) Soğumuş karton kahve + yanında küçük adaçayı saksısı (SageTea kontrastı)
            GameObject cup = new GameObject("ColdCoffeeCup");
            cup.transform.SetParent(station.transform, false);
            cup.transform.localPosition = new Vector3(0.60f, 0.76f, 1.09f);
            TrainingVisualUtils.CreatePart("CupBody", PrimitiveType.Cylinder, cup.transform,
                new Vector3(0f, 0.065f, 0f), Vector3.zero, new Vector3(0.072f, 0.065f, 0.072f), paperCup);
            TrainingVisualUtils.CreatePart("CupSleeve", PrimitiveType.Cylinder, cup.transform,
                new Vector3(0f, 0.062f, 0f), Vector3.zero, new Vector3(0.075f, 0.028f, 0.075f), cupSleeve);
            TrainingVisualUtils.CreatePart("CupLid", PrimitiveType.Cylinder, cup.transform,
                new Vector3(0f, 0.135f, 0f), Vector3.zero, new Vector3(0.078f, 0.010f, 0.078f), plasticDark);

            BuildDeskSagePot(station.transform, new Vector3(0.75f, 0.76f, 1.15f));

            // Klasör ve rapor yığını (sağ arka köşe)
            TrainingVisualUtils.CreatePart("Folder1", PrimitiveType.Cube, station.transform,
                new Vector3(0.66f, 0.782f, 1.58f), new Vector3(0f, -8f, 0f), new Vector3(0.24f, 0.042f, 0.31f), folderBlue);
            TrainingVisualUtils.CreatePart("Folder2", PrimitiveType.Cube, station.transform,
                new Vector3(0.65f, 0.822f, 1.57f), new Vector3(0f, 5f, 0f), new Vector3(0.23f, 0.038f, 0.30f), folderGrey);
            TrainingVisualUtils.CreatePart("PaperStack", PrimitiveType.Cube, station.transform,
                new Vector3(0.66f, 0.855f, 1.56f), new Vector3(0f, -3f, 0f), new Vector3(0.21f, 0.028f, 0.28f), paperWhite);

            // Oyuncunun ofis sandalyesi
            BuildOfficeChair(station.transform, new Vector3(0.02f, 0f, 0.52f), 8f, chairFabric, deskMetal);
        }

        /// <summary>Chapter I PrinceRoom'daki tahta atın küçük masa üstü ahşap biblo yankısı.</summary>
        private static Transform BuildDeskWoodenHorse(Transform parent, Vector3 localPos, float yaw)
        {
            Material woodWarm = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.43f, 0.25f), 0.35f);
            Material woodDark = TrainingVisualUtils.CreateMaterial(new Color(0.34f, 0.21f, 0.11f), 0.32f);
            Material maneMat = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.14f, 0.08f), 0.18f);

            GameObject horse = new GameObject("Desk_WoodenHorse");
            horse.transform.SetParent(parent, false);
            horse.transform.localPosition = localPos;
            horse.transform.localEulerAngles = new Vector3(0f, yaw, 0f);

            // Sallanan kavisli taban
            TrainingVisualUtils.CreatePart("RockerBase", PrimitiveType.Cube, horse.transform,
                new Vector3(0f, 0.008f, 0f), Vector3.zero, new Vector3(0.038f, 0.012f, 0.145f), woodDark);
            // Bacaklar
            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("LegF_" + side, PrimitiveType.Cube, horse.transform,
                    new Vector3(side * 0.011f, 0.034f, 0.034f), new Vector3(-10f, 0f, 0f), new Vector3(0.010f, 0.048f, 0.012f), woodWarm);
                TrainingVisualUtils.CreatePart("LegB_" + side, PrimitiveType.Cube, horse.transform,
                    new Vector3(side * 0.011f, 0.034f, -0.034f), new Vector3(10f, 0f, 0f), new Vector3(0.010f, 0.048f, 0.012f), woodWarm);
            }
            // Gövde, boyun, kafa, yele ve kuyruk
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Cube, horse.transform,
                new Vector3(0f, 0.062f, 0f), Vector3.zero, new Vector3(0.032f, 0.030f, 0.088f), woodWarm);
            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cube, horse.transform,
                new Vector3(0f, 0.090f, 0.038f), new Vector3(24f, 0f, 0f), new Vector3(0.022f, 0.046f, 0.022f), woodWarm);
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Cube, horse.transform,
                new Vector3(0f, 0.112f, 0.056f), new Vector3(-18f, 0f, 0f), new Vector3(0.020f, 0.022f, 0.044f), woodWarm);
            TrainingVisualUtils.CreatePart("Mane", PrimitiveType.Cube, horse.transform,
                new Vector3(0f, 0.095f, 0.027f), new Vector3(24f, 0f, 0f), new Vector3(0.012f, 0.042f, 0.008f), maneMat);
            TrainingVisualUtils.CreatePart("Tail", PrimitiveType.Cube, horse.transform,
                new Vector3(0f, 0.056f, -0.050f), new Vector3(-28f, 0f, 0f), new Vector3(0.010f, 0.036f, 0.010f), maneMat);

            return horse.transform;
        }

        /// <summary>Çayırda at ve köpek resimli küçük masa fotoğraf çerçevesi.</summary>
        private static void BuildDeskPhotoFrame(Transform parent, Vector3 localPos, float yaw)
        {
            Material walnut = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.18f, 0.11f), 0.45f);
            Material photoMat = CreateMeadowPhotoMaterial();

            GameObject frame = new GameObject("Desk_PhotoFrame");
            frame.transform.SetParent(parent, false);
            frame.transform.localPosition = localPos;
            frame.transform.localEulerAngles = new Vector3(-12f, yaw, 0f);

            TrainingVisualUtils.CreatePart("FrameBack", PrimitiveType.Cube, frame.transform,
                new Vector3(0f, 0.095f, 0f), Vector3.zero, new Vector3(0.165f, 0.195f, 0.014f), walnut);
            TrainingVisualUtils.CreatePart("Photo", PrimitiveType.Quad, frame.transform,
                new Vector3(0f, 0.095f, 0.0085f), new Vector3(0f, 180f, 0f), new Vector3(0.138f, 0.168f, 1f), photoMat);
            TrainingVisualUtils.CreatePart("StandProp", PrimitiveType.Cube, frame.transform,
                new Vector3(0f, 0.065f, -0.035f), new Vector3(26f, 0f, 0f), new Vector3(0.035f, 0.12f, 0.010f), walnut);
        }

        /// <summary>Açık şiir / gazel not defteri ve bordo-pirinç dolma kalem (Sükuti mahlası).</summary>
        private static void BuildDeskPoetryNotebook(Transform parent, Vector3 localPos, float yaw)
        {
            Material leatherCover = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.14f, 0.12f), 0.35f);
            Material pageMat = CreatePoetryPageMaterial();
            Material penBody = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.11f, 0.13f), 0.68f, 0.15f);
            Material goldTrim = TrainingVisualUtils.CreateMaterial(new Color(0.82f, 0.67f, 0.30f), 0.8f, 0.85f);

            GameObject nb = new GameObject("Desk_PoetryNotebook");
            nb.transform.SetParent(parent, false);
            nb.transform.localPosition = localPos;
            nb.transform.localEulerAngles = new Vector3(0f, yaw, 0f);

            // Deri cilt kapağı
            TrainingVisualUtils.CreatePart("Cover", PrimitiveType.Cube, nb.transform,
                new Vector3(0f, 0.004f, 0f), Vector3.zero, new Vector3(0.25f, 0.006f, 0.18f), leatherCover);
            // Sol ve sağ açık sayfalar (çizgili şiir satırları dokusuyla)
            TrainingVisualUtils.CreatePart("LeftPage", PrimitiveType.Cube, nb.transform,
                new Vector3(-0.058f, 0.010f, 0f), new Vector3(0f, 0f, -2f), new Vector3(0.112f, 0.008f, 0.166f), pageMat);
            TrainingVisualUtils.CreatePart("RightPage", PrimitiveType.Cube, nb.transform,
                new Vector3(0.058f, 0.010f, 0f), new Vector3(0f, 0f, 2f), new Vector3(0.112f, 0.008f, 0.166f), pageMat);
            // Kırmızı kitap ayracı ipi
            TrainingVisualUtils.CreatePart("Bookmark", PrimitiveType.Cube, nb.transform,
                new Vector3(0.006f, 0.015f, -0.05f), new Vector3(0f, 12f, 0f), new Vector3(0.007f, 0.002f, 0.14f), penBody);

            // Çapraz bırakılmış dolma kalem
            TrainingVisualUtils.CreatePart("FountainPen", PrimitiveType.Cylinder, nb.transform,
                new Vector3(0.055f, 0.020f, 0.005f), new Vector3(90f, 28f, 0f), new Vector3(0.011f, 0.072f, 0.011f), penBody);
            TrainingVisualUtils.CreatePart("PenRing", PrimitiveType.Cylinder, nb.transform,
                new Vector3(0.068f, 0.020f, 0.028f), new Vector3(90f, 28f, 0f), new Vector3(0.012f, 0.005f, 0.012f), goldTrim);
            TrainingVisualUtils.CreatePart("PenNib", PrimitiveType.Cylinder, nb.transform,
                new Vector3(0.088f, 0.019f, 0.066f), new Vector3(90f, 28f, 0f), new Vector3(0.005f, 0.012f, 0.005f), goldTrim);
        }

        /// <summary>Gürültülü açık ofiste sığındığı sessiz müzik kulaklığı.</summary>
        private static void BuildDeskHeadphones(Transform parent, Vector3 localPos, float yaw)
        {
            Material matte = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.17f, 0.20f), 0.42f, 0.15f);
            Material cushion = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.21f, 0.19f), 0.15f);
            Material metal = TrainingVisualUtils.CreateMaterial(new Color(0.68f, 0.64f, 0.56f), 0.72f, 0.8f);

            GameObject hp = new GameObject("Desk_Headphones");
            hp.transform.SetParent(parent, false);
            hp.transform.localPosition = localPos;
            hp.transform.localEulerAngles = new Vector3(0f, yaw, 0f);

            // Masa üstünde yatık kulaklık kapları + kafa bandı kemeri
            TrainingVisualUtils.CreatePart("CupL", PrimitiveType.Cylinder, hp.transform,
                new Vector3(-0.075f, 0.024f, -0.02f), Vector3.zero, new Vector3(0.086f, 0.024f, 0.095f), matte);
            TrainingVisualUtils.CreatePart("PadL", PrimitiveType.Cylinder, hp.transform,
                new Vector3(-0.075f, 0.044f, -0.02f), Vector3.zero, new Vector3(0.078f, 0.008f, 0.086f), cushion);

            TrainingVisualUtils.CreatePart("CupR", PrimitiveType.Cylinder, hp.transform,
                new Vector3(0.075f, 0.024f, -0.02f), Vector3.zero, new Vector3(0.086f, 0.024f, 0.095f), matte);
            TrainingVisualUtils.CreatePart("PadR", PrimitiveType.Cylinder, hp.transform,
                new Vector3(0.075f, 0.044f, -0.02f), Vector3.zero, new Vector3(0.078f, 0.008f, 0.086f), cushion);

            TrainingVisualUtils.CreatePart("BandL", PrimitiveType.Cube, hp.transform,
                new Vector3(-0.068f, 0.022f, 0.055f), new Vector3(0f, -22f, 0f), new Vector3(0.018f, 0.020f, 0.095f), metal);
            TrainingVisualUtils.CreatePart("BandR", PrimitiveType.Cube, hp.transform,
                new Vector3(0.068f, 0.022f, 0.055f), new Vector3(0f, 22f, 0f), new Vector3(0.018f, 0.020f, 0.095f), metal);
            TrainingVisualUtils.CreatePart("BandTop", PrimitiveType.Cube, hp.transform,
                new Vector3(0f, 0.022f, 0.095f), Vector3.zero, new Vector3(0.115f, 0.024f, 0.024f), matte);
        }

        /// <summary>Annenin adaçayına ince gönderme yapan küçük toprak saksıda adaçayı bitkisi.</summary>
        private static void BuildDeskSagePot(Transform parent, Vector3 localPos)
        {
            Material terracotta = TrainingVisualUtils.CreateMaterial(new Color(0.68f, 0.36f, 0.24f), 0.25f);
            Material soil = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.17f, 0.12f), 0.08f);
            Material sageLeaf = TrainingVisualUtils.CreateMaterial(new Color(0.46f, 0.58f, 0.45f), 0.14f);

            GameObject pot = new GameObject("Desk_SagePlant");
            pot.transform.SetParent(parent, false);
            pot.transform.localPosition = localPos;

            TrainingVisualUtils.CreatePart("Pot", PrimitiveType.Cylinder, pot.transform,
                new Vector3(0f, 0.038f, 0f), Vector3.zero, new Vector3(0.086f, 0.038f, 0.086f), terracotta);
            TrainingVisualUtils.CreatePart("Rim", PrimitiveType.Cylinder, pot.transform,
                new Vector3(0f, 0.072f, 0f), Vector3.zero, new Vector3(0.094f, 0.008f, 0.094f), terracotta);
            TrainingVisualUtils.CreatePart("Soil", PrimitiveType.Cylinder, pot.transform,
                new Vector3(0f, 0.074f, 0f), Vector3.zero, new Vector3(0.078f, 0.004f, 0.078f), soil);

            Vector3[] leafOffsets =
            {
                new Vector3(0f, 0.115f, 0f),
                new Vector3(-0.025f, 0.105f, 0.018f),
                new Vector3(0.026f, 0.108f, -0.014f),
                new Vector3(0.012f, 0.125f, 0.022f),
                new Vector3(-0.018f, 0.122f, -0.020f)
            };
            for (int i = 0; i < leafOffsets.Length; i++)
            {
                TrainingVisualUtils.CreatePart("SageLeaf_" + i, PrimitiveType.Sphere, pot.transform,
                    leafOffsets[i], new Vector3(15f * i, 45f * i, 12f), new Vector3(0.034f, 0.052f, 0.024f), sageLeaf);
            }
        }

        /// <summary>Kübik ön bölmesine iğnelenmiş kardeşin çizimi, sinema bileti, eczane notu ve şiir kâğıdı.</summary>
        private static void BuildCubiclePinboard(Transform station)
        {
            Material pinRed = TrainingVisualUtils.CreateMaterial(new Color(0.84f, 0.20f, 0.20f), 0.5f);
            Material pinYellow = TrainingVisualUtils.CreateMaterial(new Color(0.92f, 0.76f, 0.22f), 0.5f);
            Material pinGreen = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.68f, 0.42f), 0.5f);
            Material drawingMat = CreateChildDrawingMaterial();
            Material ticketMat = TrainingVisualUtils.CreateMaterial(new Color(0.82f, 0.26f, 0.26f), 0.15f);
            Material ticketStripe = TrainingVisualUtils.CreateMaterial(new Color(0.96f, 0.92f, 0.80f), 0.12f);
            Material noteMint = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.94f, 0.82f), 0.12f);
            Material poemPaper = CreatePoetryPageMaterial();

            GameObject board = new GameObject("Cubicle_PinboardNotes");
            board.transform.SetParent(station, false);

            // 1) Kardeşin çizdiği çocuk resmi (sol üst pano)
            TrainingVisualUtils.CreatePart("SiblingDrawing", PrimitiveType.Quad, board.transform,
                new Vector3(-0.62f, 1.16f, 1.786f), new Vector3(0f, 0f, 3f), new Vector3(0.24f, 0.19f, 1f), drawingMat);
            TrainingVisualUtils.CreatePart("Pin_Drawing", PrimitiveType.Sphere, board.transform,
                new Vector3(-0.62f, 1.245f, 1.780f), Vector3.zero, new Vector3(0.016f, 0.016f, 0.016f), pinRed);

            // 2) Sinema bileti hatırlatması (kardeş resminin sağında)
            TrainingVisualUtils.CreatePart("CinemaTicket", PrimitiveType.Cube, board.transform,
                new Vector3(-0.36f, 1.18f, 1.784f), new Vector3(0f, 0f, -6f), new Vector3(0.13f, 0.068f, 0.004f), ticketMat);
            TrainingVisualUtils.CreatePart("CinemaTicketStub", PrimitiveType.Cube, board.transform,
                new Vector3(-0.36f, 1.18f, 1.781f), new Vector3(0f, 0f, -6f), new Vector3(0.09f, 0.044f, 0.003f), ticketStripe);
            TrainingVisualUtils.CreatePart("Pin_Ticket", PrimitiveType.Sphere, board.transform,
                new Vector3(-0.36f, 1.210f, 1.778f), Vector3.zero, new Vector3(0.014f, 0.014f, 0.014f), pinYellow);

            // 3) Eczane / Annemin ilacı notu (sağ üst pano)
            TrainingVisualUtils.CreatePart("PharmacyNote", PrimitiveType.Cube, board.transform,
                new Vector3(0.56f, 1.20f, 1.784f), new Vector3(0f, 0f, 5f), new Vector3(0.11f, 0.11f, 0.004f), noteMint);
            TrainingVisualUtils.CreatePart("Pin_Pharmacy", PrimitiveType.Sphere, board.transform,
                new Vector3(0.56f, 1.245f, 1.778f), Vector3.zero, new Vector3(0.014f, 0.014f, 0.014f), pinGreen);

            // 4) İğnelenmiş küçük şiir kâğıdı (sağda)
            TrainingVisualUtils.CreatePart("PoemSlip", PrimitiveType.Quad, board.transform,
                new Vector3(0.74f, 1.14f, 1.786f), new Vector3(0f, 0f, -4f), new Vector3(0.14f, 0.18f, 1f), poemPaper);
            TrainingVisualUtils.CreatePart("Pin_Poem", PrimitiveType.Sphere, board.transform,
                new Vector3(0.74f, 1.220f, 1.780f), Vector3.zero, new Vector3(0.014f, 0.014f, 0.014f), pinRed);
        }

        private void BuildDeskLamp(Transform parent, Vector3 localPos)
        {
            Material lampMetal = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.17f, 0.20f), 0.6f, 0.7f);
            Material bulbMat = RegisterEmissive(
                TrainingVisualUtils.CreateMaterial(new Color(1f, 0.90f, 0.70f), 0.3f, 0f, new Color(1f, 0.86f, 0.58f) * 2.4f),
                new Color(1f, 0.86f, 0.58f) * 2.4f);

            GameObject lamp = new GameObject("DeskLamp");
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = localPos;
            lamp.transform.localEulerAngles = new Vector3(0f, 134f, 0f);

            TrainingVisualUtils.CreatePart("Base", PrimitiveType.Cylinder, lamp.transform,
                new Vector3(0f, 0.012f, 0f), Vector3.zero, new Vector3(0.14f, 0.012f, 0.14f), lampMetal);
            TrainingVisualUtils.CreatePart("LowerArm", PrimitiveType.Cylinder, lamp.transform,
                new Vector3(0f, 0.16f, -0.02f), new Vector3(-16f, 0f, 0f), new Vector3(0.018f, 0.16f, 0.018f), lampMetal);
            TrainingVisualUtils.CreatePart("UpperArm", PrimitiveType.Cylinder, lamp.transform,
                new Vector3(0f, 0.34f, 0.03f), new Vector3(36f, 0f, 0f), new Vector3(0.016f, 0.14f, 0.016f), lampMetal);
            TrainingVisualUtils.CreatePart("Shade", PrimitiveType.Cylinder, lamp.transform,
                new Vector3(0f, 0.39f, 0.12f), new Vector3(24f, 0f, 0f), new Vector3(0.11f, 0.055f, 0.11f), lampMetal);
            TrainingVisualUtils.CreatePart("Bulb", PrimitiveType.Sphere, lamp.transform,
                new Vector3(0f, 0.355f, 0.135f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.055f), bulbMat);

            GameObject lightGo = new GameObject("DeskLampLight");
            lightGo.transform.SetParent(lamp.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.33f, 0.15f);
            lightGo.transform.localEulerAngles = new Vector3(68f, 0f, 0f);
            _deskLampLight = lightGo.AddComponent<Light>();
            _deskLampLight.type = LightType.Spot;
            _deskLampLight.color = new Color(1f, 0.88f, 0.68f, 1f);
            _deskLampLight.intensity = 1.75f;
            _deskLampLight.range = 2.1f;
            _deskLampLight.spotAngle = 86f;
            _deskLampLight.shadows = LightShadows.None;
            _deskLampBaseIntensity = _deskLampLight.intensity;
        }

        // ------------------------------------------------------------------
        // Çevredeki diğer masalar, dosya dolapları ve ofis bitkisi
        // ------------------------------------------------------------------

        private void BuildSurroundingOffice(Transform root)
        {
            Material deskTop = TrainingVisualUtils.CreateMaterial(new Color(0.70f, 0.65f, 0.57f), 0.25f);
            Material metal = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.22f, 0.25f), 0.5f, 0.65f);
            Material fabric = TrainingVisualUtils.CreateMaterial(new Color(0.32f, 0.37f, 0.44f), 0.06f);
            Material cabinetMat = TrainingVisualUtils.CreateMaterial(new Color(0.56f, 0.59f, 0.63f), 0.35f, 0.4f);
            Material chairMat = TrainingVisualUtils.CreateMaterial(new Color(0.17f, 0.19f, 0.23f), 0.12f);
            Material potMat = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.78f, 0.80f), 0.35f);
            Material leafMat = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.36f, 0.22f), 0.18f);
            Material dimScreen = RegisterEmissive(
                TrainingVisualUtils.CreateMaterial(new Color(0.26f, 0.38f, 0.52f), 0.2f, 0f, new Color(0.28f, 0.44f, 0.64f) * 0.85f),
                new Color(0.28f, 0.44f, 0.64f) * 0.85f);

            BuildNeighborCubicle(root, new Vector3(-2.75f, 0f, 1.35f), 0f, deskTop, metal, fabric, chairMat, dimScreen);
            BuildNeighborCubicle(root, new Vector3(0f, 0f, 3.65f), 180f, deskTop, metal, fabric, chairMat, dimScreen);
            BuildNeighborCubicle(root, new Vector3(3.15f, 0f, 3.35f), 180f, deskTop, metal, fabric, chairMat, dimScreen);

            for (int i = 0; i < 3; i++)
            {
                float z = -2.6f + i * 0.95f;
                TrainingVisualUtils.CreatePart("Cabinet_" + i, PrimitiveType.Cube, root,
                    new Vector3(-4.72f, 0.68f, z), Vector3.zero, new Vector3(0.56f, 1.36f, 0.84f), cabinetMat, false);
                TrainingVisualUtils.CreatePart("CabinetHandle_" + i, PrimitiveType.Cube, root,
                    new Vector3(-4.43f, 0.96f, z), Vector3.zero, new Vector3(0.02f, 0.03f, 0.18f), metal);
                TrainingVisualUtils.CreatePart("CabinetHandleB_" + i, PrimitiveType.Cube, root,
                    new Vector3(-4.43f, 0.52f, z), Vector3.zero, new Vector3(0.02f, 0.03f, 0.18f), metal);
            }

            GameObject plant = new GameObject("OfficePlant");
            plant.transform.SetParent(root, false);
            plant.transform.localPosition = new Vector3(4.35f, 0f, 4.55f);
            TrainingVisualUtils.CreatePart("Pot", PrimitiveType.Cylinder, plant.transform,
                new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.38f, 0.24f, 0.38f), potMat, false);
            TrainingVisualUtils.CreatePart("Trunk", PrimitiveType.Cylinder, plant.transform,
                new Vector3(0f, 0.65f, 0f), Vector3.zero, new Vector3(0.06f, 0.42f, 0.06f), metal);
            TrainingVisualUtils.CreatePart("Foliage1", PrimitiveType.Sphere, plant.transform,
                new Vector3(0f, 1.15f, 0f), Vector3.zero, new Vector3(0.62f, 0.55f, 0.62f), leafMat);
            TrainingVisualUtils.CreatePart("Foliage2", PrimitiveType.Sphere, plant.transform,
                new Vector3(0.16f, 1.38f, -0.10f), Vector3.zero, new Vector3(0.42f, 0.38f, 0.42f), leafMat);

            GameObject cooler = new GameObject("WaterCooler");
            cooler.transform.SetParent(root, false);
            cooler.transform.localPosition = new Vector3(4.25f, 0f, -3.55f);
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Cube, cooler.transform,
                new Vector3(0f, 0.52f, 0f), Vector3.zero, new Vector3(0.42f, 1.04f, 0.42f), potMat, false);
            Material jugMat = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.78f, 0.92f), 0.75f);
            TrainingVisualUtils.CreatePart("Jug", PrimitiveType.Cylinder, cooler.transform,
                new Vector3(0f, 1.24f, 0f), Vector3.zero, new Vector3(0.28f, 0.22f, 0.28f), jugMat);
        }

        private void BuildNeighborCubicle(
            Transform root,
            Vector3 pos,
            float yaw,
            Material deskTop,
            Material metal,
            Material fabric,
            Material chairMat,
            Material dimScreen)
        {
            GameObject cub = new GameObject("NeighborCubicle");
            cub.transform.SetParent(root, false);
            cub.transform.localPosition = pos;
            cub.transform.localEulerAngles = new Vector3(0f, yaw, 0f);

            TrainingVisualUtils.CreatePart("Desk", PrimitiveType.Cube, cub.transform,
                new Vector3(0f, 0.74f, 0f), Vector3.zero, new Vector3(1.60f, 0.04f, 0.78f), deskTop, false);
            TrainingVisualUtils.CreatePart("LegL", PrimitiveType.Cube, cub.transform,
                new Vector3(-0.74f, 0.36f, 0f), Vector3.zero, new Vector3(0.05f, 0.72f, 0.66f), metal);
            TrainingVisualUtils.CreatePart("LegR", PrimitiveType.Cube, cub.transform,
                new Vector3(0.74f, 0.36f, 0f), Vector3.zero, new Vector3(0.05f, 0.72f, 0.66f), metal);
            TrainingVisualUtils.CreatePart("Divider", PrimitiveType.Cube, cub.transform,
                new Vector3(0f, 0.68f, 0.44f), Vector3.zero, new Vector3(1.66f, 1.34f, 0.06f), fabric, false);
            TrainingVisualUtils.CreatePart("Monitor", PrimitiveType.Cube, cub.transform,
                new Vector3(0f, 1.04f, 0.22f), Vector3.zero, new Vector3(0.60f, 0.35f, 0.03f), metal);
            TrainingVisualUtils.CreatePart("Screen", PrimitiveType.Quad, cub.transform,
                new Vector3(0f, 1.04f, 0.20f), Vector3.zero, new Vector3(0.56f, 0.31f, 1f), dimScreen);

            BuildOfficeChair(cub.transform, new Vector3(0.05f, 0f, -0.72f), 14f, chairMat, metal);
        }

        private static void BuildOfficeChair(Transform parent, Vector3 localPos, float yaw, Material fabric, Material metal)
        {
            GameObject chair = new GameObject("OfficeChair");
            chair.transform.SetParent(parent, false);
            chair.transform.localPosition = localPos;
            chair.transform.localEulerAngles = new Vector3(0f, yaw, 0f);

            TrainingVisualUtils.CreatePart("Stem", PrimitiveType.Cylinder, chair.transform,
                new Vector3(0f, 0.23f, 0f), Vector3.zero, new Vector3(0.05f, 0.22f, 0.05f), metal);
            TrainingVisualUtils.CreatePart("BaseX", PrimitiveType.Cube, chair.transform,
                new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.54f, 0.035f, 0.05f), metal);
            TrainingVisualUtils.CreatePart("BaseZ", PrimitiveType.Cube, chair.transform,
                new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.05f, 0.035f, 0.54f), metal);
            TrainingVisualUtils.CreatePart("Seat", PrimitiveType.Cube, chair.transform,
                new Vector3(0f, 0.46f, 0f), Vector3.zero, new Vector3(0.48f, 0.07f, 0.46f), fabric);
            TrainingVisualUtils.CreatePart("Back", PrimitiveType.Cube, chair.transform,
                new Vector3(0f, 0.78f, -0.22f), new Vector3(-6f, 0f, 0f), new Vector3(0.46f, 0.58f, 0.07f), fabric);
        }

        // ------------------------------------------------------------------
        // Aydınlatma & Karartma (Blackout)
        // ------------------------------------------------------------------

        private void BuildLights(Transform root)
        {
            Color fluorescent = new Color(0.86f, 0.92f, 1.0f, 1f);
            Color coolFill = new Color(0.76f, 0.85f, 0.98f, 1f);

            AddOfficeLight(root, "Light_MainDesk", new Vector3(0.35f, 2.95f, 1.35f), fluorescent, 4.8f, 11f, true);
            AddOfficeLight(root, "Light_Corridor", new Vector3(2.4f, 2.95f, -1.3f), fluorescent, 3.6f, 10f, false);
            AddOfficeLight(root, "Light_WestFill", new Vector3(-2.6f, 2.95f, 1.5f), coolFill, 3.2f, 10f, false);
            AddOfficeLight(root, "Light_NorthFill", new Vector3(1.2f, 2.95f, 3.8f), coolFill, 2.6f, 9f, false);
        }

        private void AddOfficeLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range, bool shadows)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;

            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;

            _officeLights.Add(l);
            _officeLightIntensities.Add(intensity);
        }

        private Material RegisterEmissive(Material mat, Color baseEmission)
        {
            _emissiveMaterials.Add(mat);
            _emissiveBaseColors.Add(baseEmission);
            return mat;
        }

        public void SetLightsLevel(float target, float seconds)
        {
            _lightTarget = Mathf.Clamp01(target);
            if (seconds <= 0.01f)
            {
                _lightLevel = _lightTarget;
                ApplyLightLevel();
            }
            else
            {
                _lightSpeed = Mathf.Abs(_lightTarget - _lightLevel) / seconds;
            }
        }

        private void Update()
        {
            if (!Mathf.Approximately(_lightLevel, _lightTarget))
            {
                _lightLevel = Mathf.MoveTowards(_lightLevel, _lightTarget, _lightSpeed * Time.deltaTime);
                ApplyLightLevel();
            }
        }

        private void ApplyLightLevel()
        {
            for (int i = 0; i < _officeLights.Count; i++)
            {
                if (_officeLights[i] != null)
                {
                    _officeLights[i].intensity = _officeLightIntensities[i] * _lightLevel;
                }
            }
            if (_deskLampLight != null)
            {
                _deskLampLight.intensity = _deskLampBaseIntensity * _lightLevel;
            }
            for (int i = 0; i < _emissiveMaterials.Count; i++)
            {
                Material m = _emissiveMaterials[i];
                if (m != null && m.HasProperty("_EmissionColor"))
                {
                    m.SetColor("_EmissionColor", _emissiveBaseColors[i] * _lightLevel);
                }
            }
            LocationAtmosphere.SetAmbient(
                Color.Lerp(BlackoutAmbientColor, OfficeAmbientColor, _lightLevel),
                1.35f,
                0.45f);
        }

        // ------------------------------------------------------------------
        // Prosedürel Dokular (Halı, Monitör, Çiftlik Fotoğrafı, Şiir Defteri, Kardeş Çizimi)
        // ------------------------------------------------------------------

        private static Material CreateCarpetMaterial()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;

            Color baseA = new Color(0.24f, 0.26f, 0.30f, 1f);
            Color baseB = new Color(0.21f, 0.23f, 0.27f, 1f);
            Color seam = new Color(0.16f, 0.18f, 0.21f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool tileAlt = ((x / 64) + (y / 64)) % 2 == 0;
                    Color c = tileAlt ? baseA : baseB;
                    if (x % 64 == 0 || y % 64 == 0)
                    {
                        c = seam;
                    }
                    else
                    {
                        float grain = (((x * 37 + y * 17) & 7) - 3.5f) * 0.004f;
                        c = new Color(c.r + grain, c.g + grain, c.b + grain, 1f);
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();

            Material mat = TrainingVisualUtils.CreateMaterial(Color.white, 0.05f);
            AssignTexture(mat, tex, new Vector2(9f, 9f));
            return mat;
        }

        private static Material CreateMonitorScreenMaterial()
        {
            const int w = 256;
            const int h = 144;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color bg = new Color(0.92f, 0.94f, 0.97f, 1f);
            Color topBar = new Color(0.11f, 0.22f, 0.38f, 1f);
            Color sideBar = new Color(0.16f, 0.20f, 0.27f, 1f);
            Color gridLine = new Color(0.78f, 0.82f, 0.88f, 1f);
            Color cellTint = new Color(0.84f, 0.89f, 0.96f, 1f);
            Color alertRed = new Color(0.86f, 0.22f, 0.22f, 1f);
            Color chartBlue = new Color(0.20f, 0.45f, 0.74f, 1f);
            Color wallSky = new Color(0.46f, 0.68f, 0.86f, 1f);
            Color wallGrass = new Color(0.36f, 0.60f, 0.30f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Sol ve alt dar kenarda kahramanın kendi doğa/çayır duvar kağıdı kenardan sızar
                    if (x < 10 || y < 8)
                    {
                        tex.SetPixel(x, y, y < 52 ? wallGrass : wallSky);
                        continue;
                    }

                    Color c = bg;
                    if (y >= h - 18)
                    {
                        c = topBar;
                        if (x >= w - 18 && x <= w - 8 && y >= h - 13 && y <= h - 5) c = alertRed;
                    }
                    else if (x < 40)
                    {
                        c = sideBar;
                        if (y % 18 > 6 && y % 18 < 12 && x > 14 && x < 34) c = new Color(0.32f, 0.39f, 0.50f, 1f);
                    }
                    else
                    {
                        if (y < 96 && (x % 36 == 0 || y % 12 == 0)) c = gridLine;
                        else if (y >= 84 && y < 96) c = cellTint;

                        if (y >= 100 && y < 122 && x >= 170 && x < 244)
                        {
                            int bx = (x - 170) % 14;
                            int idx = (x - 170) / 14;
                            int barH = 6 + ((idx * 5 + 3) % 14);
                            if (bx >= 2 && bx <= 9 && (y - 100) < barH) c = chartBlue;
                        }
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();

            Material mat = TrainingVisualUtils.CreateMaterial(Color.white, 0.22f, 0f, new Color(0.86f, 0.91f, 0.98f) * 1.15f);
            AssignTexture(mat, tex, Vector2.one);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
            return mat;
        }

        private static Material CreateMeadowPhotoMaterial()
        {
            const int w = 64;
            const int h = 80;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color skyTop = new Color(0.42f, 0.68f, 0.92f, 1f);
            Color skyLow = new Color(0.76f, 0.88f, 0.96f, 1f);
            Color hill = new Color(0.32f, 0.56f, 0.28f, 1f);
            Color grass = new Color(0.42f, 0.66f, 0.30f, 1f);
            Color horse = new Color(0.92f, 0.90f, 0.85f, 1f); // Kır at
            Color dog = new Color(0.52f, 0.33f, 0.18f, 1f);
            Color sun = new Color(1.0f, 0.92f, 0.55f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = y > 36 ? Color.Lerp(skyLow, skyTop, (y - 36f) / 44f)
                        : (y > 26 ? hill : grass);

                    // Güneş
                    float dxS = x - 50f;
                    float dyS = y - 66f;
                    if (dxS * dxS + dyS * dyS < 30f) c = sun;

                    // Çayırda kır at silüeti
                    bool horseBody = x >= 16 && x <= 34 && y >= 22 && y <= 31;
                    bool horseNeck = x >= 31 && x <= 37 && y >= 28 && y <= 39;
                    bool horseHead = x >= 34 && x <= 42 && y >= 35 && y <= 40;
                    bool horseLegs = (x == 18 || x == 21 || x == 30 || x == 33) && y >= 13 && y <= 22;
                    if (horseBody || horseNeck || horseHead || horseLegs) c = horse;

                    // Yanında küçük köpek
                    bool dogBody = x >= 44 && x <= 52 && y >= 16 && y <= 21;
                    bool dogHead = x >= 42 && x <= 46 && y >= 20 && y <= 25;
                    bool dogLegs = (x == 45 || x == 51) && y >= 13 && y <= 16;
                    if (dogBody || dogHead || dogLegs) c = dog;

                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();

            Material mat = TrainingVisualUtils.CreateMaterial(Color.white, 0.3f);
            AssignTexture(mat, tex, Vector2.one);
            return mat;
        }

        private static Material CreatePoetryPageMaterial()
        {
            const int w = 64;
            const int h = 80;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color paper = new Color(0.95f, 0.92f, 0.84f, 1f);
            Color rule = new Color(0.84f, 0.80f, 0.72f, 1f);
            Color ink = new Color(0.24f, 0.22f, 0.28f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = paper;
                    if (y > 8 && y < 72 && y % 8 == 0) c = rule;
                    // Kısa beyit satırları (el yazısı hissi)
                    if (y > 14 && y < 66 && (y % 8 == 2 || y % 8 == 3))
                    {
                        int lineIdx = y / 8;
                        int endX = 44 + ((lineIdx * 7) % 12);
                        if (x >= 10 && x <= endX && ((x + lineIdx * 5) % 6 != 0))
                        {
                            c = ink;
                        }
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();

            Material mat = TrainingVisualUtils.CreateMaterial(Color.white, 0.08f);
            AssignTexture(mat, tex, Vector2.one);
            return mat;
        }

        private static Material CreateChildDrawingMaterial()
        {
            const int w = 80;
            const int h = 64;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color paper = new Color(0.97f, 0.96f, 0.92f, 1f);
            Color grass = new Color(0.32f, 0.68f, 0.28f, 1f);
            Color sun = new Color(0.98f, 0.80f, 0.16f, 1f);
            Color blue = new Color(0.20f, 0.40f, 0.78f, 1f);
            Color red = new Color(0.82f, 0.24f, 0.22f, 1f);
            Color dark = new Color(0.18f, 0.16f, 0.16f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = paper;
                    // Çimen çizgisi
                    if (y >= 6 && y <= 13) c = grass;
                    // Sağ üst güneş
                    float dx = x - 66f;
                    float dy = y - 52f;
                    if (dx * dx + dy * dy < 34f) c = sun;
                    // Sol tarafta küçük ev
                    if (x >= 10 && x <= 26 && y >= 13 && y <= 28) c = blue;
                    if (y > 28 && y <= 37 && x >= 10 + (y - 28) && x <= 26 - (y - 28)) c = red;
                    // İki çöp adam (abi ve kardeş el ele)
                    if ((x == 42 || x == 54) && y >= 18 && y <= 31) c = dark;
                    if (x >= 42 && x <= 54 && y == 25) c = dark; // tutuşan eller
                    if (y >= 13 && y <= 18 && (x == 40 || x == 44 || x == 52 || x == 56)) c = dark;
                    if ((x - 42) * (x - 42) + (y - 35) * (y - 35) <= 10) c = dark;
                    if ((x - 54) * (x - 54) + (y - 33) * (y - 33) <= 8) c = dark;

                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();

            Material mat = TrainingVisualUtils.CreateMaterial(Color.white, 0.08f);
            AssignTexture(mat, tex, Vector2.one);
            return mat;
        }

        private static void AssignTexture(Material mat, Texture2D tex, Vector2 scale)
        {
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", scale);
            }
            else if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", tex);
                mat.SetTextureScale("_MainTex", scale);
            }
        }
    }
}
