using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using UnityEngine;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// 600 yıl sonraki modern kurumsal plaza ofisi.
    /// Prosedürel URP materyalleri ve dokularıyla kurulur: karo halı, asma tavan, soğuk floresan paneller,
    /// kübik bölmeler, şehir gökdelen manzaralı cam cephe, çalışma masası, parlayan rapor monitörü,
    /// soğumuş karton kahve, masa lambası ve masanın baş köşesinde sevimli beyaz fok biblosu.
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
        public Vector3 CoffeeInteractPoint { get; private set; }
        public Vector3 WindowInteractPoint { get; private set; }
        public Vector3 ClockInteractPoint { get; private set; }
        public Vector3 ManagerSpawnPos { get; private set; }
        public Vector3 ManagerWaypointPos { get; private set; }
        public Vector3 ManagerStopPos { get; private set; }
        public OfficeSealFigurine SealFigurine { get; private set; }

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
            DeskInteractPoint = new Vector3(0.06f, 1.02f, 1.48f);
            CoffeeInteractPoint = new Vector3(0.62f, 0.84f, 1.18f);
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

            // Sol duvar (X = -5.2), arka duvar (Z = -4.5), ön duvar (Z = 5.5)
            TrainingVisualUtils.CreatePart("Wall_West", PrimitiveType.Cube, root,
                new Vector3(-5.25f, 1.58f, 0.5f), Vector3.zero, new Vector3(0.3f, 3.25f, 10.4f), wallPlaster, false);
            TrainingVisualUtils.CreatePart("Wall_South", PrimitiveType.Cube, root,
                new Vector3(0f, 1.58f, -4.55f), Vector3.zero, new Vector3(10.8f, 3.25f, 0.3f), wallPlaster, false);
            TrainingVisualUtils.CreatePart("Wall_North", PrimitiveType.Cube, root,
                new Vector3(0f, 1.58f, 5.55f), Vector3.zero, new Vector3(10.8f, 3.25f, 0.3f), accentWall, false);

            // Sağ cephe: tabandan tavana plaza cam duvarı (korkuluk alt/üst + alüminyum dikmeler)
            TrainingVisualUtils.CreatePart("WindowSill_East", PrimitiveType.Cube, root,
                new Vector3(5.15f, 0.32f, 0.5f), Vector3.zero, new Vector3(0.24f, 0.64f, 10.4f), aluminum, false);
            TrainingVisualUtils.CreatePart("WindowHeader_East", PrimitiveType.Cube, root,
                new Vector3(5.15f, 2.98f, 0.5f), Vector3.zero, new Vector3(0.24f, 0.34f, 10.4f), aluminum, false);
            // Cam çarpışma engeli (görünmez duvar)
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

            // Süpürgelikler
            TrainingVisualUtils.CreatePart("Skirting_West", PrimitiveType.Cube, root,
                new Vector3(-5.08f, 0.06f, 0.5f), Vector3.zero, new Vector3(0.04f, 0.12f, 10.2f), aluminum);
            TrainingVisualUtils.CreatePart("Skirting_North", PrimitiveType.Cube, root,
                new Vector3(0f, 0.06f, 5.38f), Vector3.zero, new Vector3(10.2f, 0.12f, 0.04f), aluminum);

            // Beton plaza kolonu
            TrainingVisualUtils.CreatePart("Column_NW", PrimitiveType.Cube, root,
                new Vector3(-2.6f, 1.58f, 3.8f), Vector3.zero, new Vector3(0.45f, 3.16f, 0.45f), pillarMat, false);

            // Tavan LED floresan panelleri (2 sıra × 3 panel)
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

            // Ön duvarda saat (18:47 — mesai bitmiş ama herkes hâlâ masada)
            BuildWallClock(root, new Vector3(0f, 2.38f, 5.36f));

            // Ön duvarda kurumsal "MİSYON / VİZYON" çerçeveli poster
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

            // Saat işaretleri
            for (int h = 0; h < 12; h++)
            {
                float ang = h * 30f * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(ang) * 0.16f, Mathf.Cos(ang) * 0.16f, -0.025f);
                TrainingVisualUtils.CreatePart("Tick_" + h, PrimitiveType.Cube, clock.transform,
                    p, new Vector3(0f, 0f, -h * 30f), new Vector3(0.008f, h % 3 == 0 ? 0.028f : 0.014f, 0.006f), hand);
            }

            // Akrep (~6:47 -> ~203 derece), Yelkovan (47 dk -> 282 derece)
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
            // Yükselen kurumsal grafik çubukları motifi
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
        // Cam dışındaki plaza gökdelenleri (akşam karanlığında yanan pencereler)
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

                // Karşı binaların ışıklı ofis pencereleri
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
        // Oyuncunun çalışma masası, kübik bölme, monitör, kahve & FOK BİBLOSU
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
                new Vector3(0f, 0.74f, 1.35f), Vector3.zero, new Vector3(1.72f, 0.04f, 0.82f), deskTop, false);

            // Masa ayakları ve modüler ön panel
            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("DeskLegF_" + side, PrimitiveType.Cube, station.transform,
                    new Vector3(side * 0.80f, 0.36f, 1.70f), Vector3.zero, new Vector3(0.05f, 0.72f, 0.05f), deskMetal);
                TrainingVisualUtils.CreatePart("DeskLegB_" + side, PrimitiveType.Cube, station.transform,
                    new Vector3(side * 0.80f, 0.36f, 1.00f), Vector3.zero, new Vector3(0.05f, 0.72f, 0.05f), deskMetal);
                TrainingVisualUtils.CreatePart("DeskSideBar_" + side, PrimitiveType.Cube, station.transform,
                    new Vector3(side * 0.80f, 0.05f, 1.35f), Vector3.zero, new Vector3(0.04f, 0.04f, 0.72f), deskMetal);
            }
            TrainingVisualUtils.CreatePart("DeskModesty", PrimitiveType.Cube, station.transform,
                new Vector3(0f, 0.44f, 1.72f), Vector3.zero, new Vector3(1.56f, 0.52f, 0.025f), deskMetal);

            // Kübik bölme duvarları (ön ve sol; sağ taraf koridora açık ki müdür gelebilsin)
            TrainingVisualUtils.CreatePart("Partition_Front", PrimitiveType.Cube, station.transform,
                new Vector3(-0.10f, 0.68f, 1.82f), Vector3.zero, new Vector3(2.15f, 1.36f, 0.06f), partitionFabric, false);
            TrainingVisualUtils.CreatePart("Partition_FrontTrim", PrimitiveType.Cube, station.transform,
                new Vector3(-0.10f, 1.37f, 1.82f), Vector3.zero, new Vector3(2.18f, 0.03f, 0.075f), partitionTrim);

            TrainingVisualUtils.CreatePart("Partition_Left", PrimitiveType.Cube, station.transform,
                new Vector3(-1.14f, 0.68f, 1.02f), Vector3.zero, new Vector3(0.06f, 1.36f, 1.66f), partitionFabric, false);
            TrainingVisualUtils.CreatePart("Partition_LeftTrim", PrimitiveType.Cube, station.transform,
                new Vector3(-1.14f, 1.37f, 1.02f), Vector3.zero, new Vector3(0.075f, 0.03f, 1.68f), partitionTrim);

            // Masa üstü monitör (geniş ekran + prosedürel Excel/Dashboard dokusu)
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

            // Monitör kenarına yapıştırılmış post-it notları ("Q3", "SYNC", "EOD")
            TrainingVisualUtils.CreatePart("Sticky1", PrimitiveType.Cube, monitor.transform,
                new Vector3(0.30f, 0.14f, -0.027f), new Vector3(0f, 0f, -5f), new Vector3(0.068f, 0.068f, 0.004f), stickyYellow);
            TrainingVisualUtils.CreatePart("Sticky2", PrimitiveType.Cube, monitor.transform,
                new Vector3(-0.31f, 0.145f, -0.027f), new Vector3(0f, 0f, 4f), new Vector3(0.064f, 0.064f, 0.004f), stickyPink);

            // Klavye ve fare
            TrainingVisualUtils.CreatePart("KeyboardBase", PrimitiveType.Cube, station.transform,
                new Vector3(0.06f, 0.772f, 1.22f), new Vector3(4f, 0f, 0f), new Vector3(0.42f, 0.018f, 0.14f), plasticDark);
            TrainingVisualUtils.CreatePart("KeyboardKeys", PrimitiveType.Cube, station.transform,
                new Vector3(0.06f, 0.783f, 1.22f), new Vector3(4f, 0f, 0f), new Vector3(0.39f, 0.008f, 0.115f), keyMat);
            TrainingVisualUtils.CreatePart("MousePad", PrimitiveType.Cube, station.transform,
                new Vector3(0.44f, 0.763f, 1.22f), Vector3.zero, new Vector3(0.22f, 0.004f, 0.18f), plasticDark);
            TrainingVisualUtils.CreatePart("Mouse", PrimitiveType.Sphere, station.transform,
                new Vector3(0.43f, 0.778f, 1.22f), Vector3.zero, new Vector3(0.062f, 0.032f, 0.105f), keyMat);

            // ------------------------------------------------------------------
            // ÇALIŞMA MASASINDAKİ FOK BİBLOSU (kullanıcının yüklediği beyaz fok!)
            // Monitörün hemen sol önünde, otururken de ayaktayken de göz önünde!
            // ------------------------------------------------------------------
            SealFigurine = OfficeSealFigurine.Create(
                station.transform,
                new Vector3(-0.44f, 0.76f, 1.32f),
                148f);

            // Sıcak ışıklı küçük masa lambası — fok biblosunun üstüne yumuşak sıcak ışık düşürür
            BuildDeskLamp(station.transform, new Vector3(-0.68f, 0.76f, 1.56f));

            // Soğumuş karton bardak kahve (annenin sıcak adaçayının modern soğuk zıddı)
            GameObject cup = new GameObject("ColdCoffeeCup");
            cup.transform.SetParent(station.transform, false);
            cup.transform.localPosition = new Vector3(0.62f, 0.76f, 1.18f);
            TrainingVisualUtils.CreatePart("CupBody", PrimitiveType.Cylinder, cup.transform,
                new Vector3(0f, 0.065f, 0f), Vector3.zero, new Vector3(0.072f, 0.065f, 0.072f), paperCup);
            TrainingVisualUtils.CreatePart("CupSleeve", PrimitiveType.Cylinder, cup.transform,
                new Vector3(0f, 0.062f, 0f), Vector3.zero, new Vector3(0.075f, 0.028f, 0.075f), cupSleeve);
            TrainingVisualUtils.CreatePart("CupLid", PrimitiveType.Cylinder, cup.transform,
                new Vector3(0f, 0.135f, 0f), Vector3.zero, new Vector3(0.078f, 0.010f, 0.078f), plasticDark);

            // Klasör ve rapor yığını (sağ arka köşe)
            TrainingVisualUtils.CreatePart("Folder1", PrimitiveType.Cube, station.transform,
                new Vector3(0.66f, 0.782f, 1.54f), new Vector3(0f, -8f, 0f), new Vector3(0.24f, 0.042f, 0.31f), folderBlue);
            TrainingVisualUtils.CreatePart("Folder2", PrimitiveType.Cube, station.transform,
                new Vector3(0.65f, 0.822f, 1.53f), new Vector3(0f, 5f, 0f), new Vector3(0.23f, 0.038f, 0.30f), folderGrey);
            TrainingVisualUtils.CreatePart("PaperStack", PrimitiveType.Cube, station.transform,
                new Vector3(0.66f, 0.855f, 1.52f), new Vector3(0f, -3f, 0f), new Vector3(0.21f, 0.028f, 0.28f), paperWhite);

            // Oyuncunun ofis sandalyesi (collider'sız ki oturuşta takılmasın)
            BuildOfficeChair(station.transform, new Vector3(0.02f, 0f, 0.52f), 8f, chairFabric, deskMetal);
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
            lamp.transform.localEulerAngles = new Vector3(0f, 138f, 0f);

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
            _deskLampLight.intensity = 1.65f;
            _deskLampLight.range = 1.9f;
            _deskLampLight.spotAngle = 82f;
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

            // Yan kübik (solda)
            BuildNeighborCubicle(root, new Vector3(-2.75f, 0f, 1.35f), 0f, deskTop, metal, fabric, chairMat, dimScreen);
            // Karşı kübikler (ileri sırada)
            BuildNeighborCubicle(root, new Vector3(0f, 0f, 3.65f), 180f, deskTop, metal, fabric, chairMat, dimScreen);
            BuildNeighborCubicle(root, new Vector3(3.15f, 0f, 3.35f), 180f, deskTop, metal, fabric, chairMat, dimScreen);

            // Sol duvarda dosya dolapları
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

            // Köşede plastik ofis bitkisi (cam cephenin yanında)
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

            // Arka koridor tarafında su sebili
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

            // Ana gölgeli floresan ışık (oyuncunun masasının tam üstünde)
            AddOfficeLight(root, "Light_MainDesk", new Vector3(0.35f, 2.95f, 1.35f), fluorescent, 4.8f, 11f, true);
            // Koridor ve arka ofis dolgu ışıkları (gölgesiz — performans dostu)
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

        /// <summary>Tüm ofis ışıklarını ve ekran parlamasını hedef seviyeye (0 = tam karanlık) çeker.</summary>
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
        // Prosedürel Dokular (Karo Halı + Kurumsal Excel/Dashboard Ekranı)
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
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", new Vector2(9f, 9f));
            }
            else if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", tex);
                mat.SetTextureScale("_MainTex", new Vector2(9f, 9f));
            }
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

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = bg;
                    if (y >= h - 18)
                    {
                        c = topBar;
                        if (x >= w - 18 && x <= w - 8 && y >= h - 13 && y <= h - 5) c = alertRed;
                    }
                    else if (x < 34)
                    {
                        c = sideBar;
                        if (y % 18 > 6 && y % 18 < 12 && x > 6 && x < 28) c = new Color(0.32f, 0.39f, 0.50f, 1f);
                    }
                    else
                    {
                        // Tablo ızgarası
                        if (y < 96 && (x % 36 == 0 || y % 12 == 0)) c = gridLine;
                        else if (y >= 84 && y < 96) c = cellTint;

                        // Sağ üstte küçük bar grafik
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
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            else if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
            return mat;
        }
    }
}
