using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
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
        // Bulutlu akşamüstü: gök gri-mavi, ufukta soluk turuncu bir şerit. Kamera arka planı da aynı tonda.
        public static readonly Color SkyBackdropColor = new Color(0.20f, 0.22f, 0.27f, 1f);
        // Floresan altındaki keçe ofis: hâlâ soğuk ama yeşil değil (yeşil ton keçe renklerini çamura çevirir).
        // Keçe ışığı emer ve hiç parlamaz; bu yüzden ortam biraz daha aydınlık ve alt yüzler daha yumuşak (diorama ışığı).
        private static readonly Color OfficeAmbientColor = new Color(0.29f, 0.30f, 0.33f, 1f);
        private const float AmbientSkyBoost = 1.35f;
        private const float AmbientGroundScale = 0.52f;
        private static readonly Color BlackoutAmbientColor = new Color(0.006f, 0.007f, 0.010f, 1f);

        /// <summary>Uzak masalarda klavye sesinin geleceği noktalar (oturan iş arkadaşları).</summary>
        public Vector3[] TypingSoundPoints { get; private set; }
        /// <summary>Kimsenin açmadığı, çalan masa telefonu.</summary>
        public Vector3 RingingPhonePos { get; private set; }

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
        private Light _duskLight;
        private float _duskBaseIntensity;
        private Light _flickerLight;
        private float _flickerBaseIntensity;
        private Material _flickerLens;
        private Color _flickerLensBase;
        private float _flickerTimer = 6f;
        private float _flickerLeft;
        private Material _phoneLedMat;
        private static Texture2D _screenTex;

        private float _lightLevel = 1f;
        private float _lightTarget = 1f;
        private float _lightSpeed = 1f;

        public void Build()
        {
            GameObject rootGo = new GameObject("FinalOffice_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            // Bütün ofis keçeden: karakterlerle aynı malzeme (bkz. FinalOfficeFelt)
            FinalOfficeFelt.BeginScene();

            SetupAmbience();
            BuildArchitecture(root);
            BuildCitySkyline(root);
            BuildPlayerWorkstation(root);
            BuildSurroundingOffice(root);
            BuildColleagues(root);
            BuildFeltCraftDetails(root);
            BuildLights(root);

            // Lifler her parçada aynı dünya boyunda görünsün (zeminde de fok biblosunda da)
            FinalOfficeFelt.ApplyFeltUVs(root);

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
            // Tavan floresanından gelen ışık: yukarı bakan yüzler aydınlık, alt yüzler belirgin koyu (üç ton)
            LocationAtmosphere.SetAmbient(OfficeAmbientColor, AmbientSkyBoost, AmbientGroundScale);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.08f;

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
            // Keçe paleti: sıcak açık gri duvar, denim mavisi vurgu duvarı, krem tavan, kömür grisi "metal" şeritler
            Material wallPlaster = FinalOfficeFelt.CreateMaterial(new Color(0.76f, 0.75f, 0.72f), 0.08f);
            Material accentWall = FinalOfficeFelt.CreateMaterial(new Color(0.26f, 0.34f, 0.46f), 0.14f);
            Material ceilingGrid = FinalOfficeFelt.CreateMaterial(new Color(0.84f, 0.83f, 0.80f), 0.06f);
            Material aluminum = FinalOfficeFelt.CreateMaterial(new Color(0.30f, 0.31f, 0.34f), 0.35f, 0.35f);
            Material pillarMat = FinalOfficeFelt.CreateMaterial(new Color(0.69f, 0.68f, 0.66f), 0.12f);
            Material ledLens = RegisterEmissive(
                FinalOfficeFelt.CreateMaterial(new Color(0.92f, 0.96f, 1f), 0.2f, 0f, new Color(0.84f, 0.91f, 1f) * 1.9f),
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

            TrainingVisualUtils.CreatePart("Column_SW", PrimitiveType.Cube, root,
                new Vector3(-3.9f, 1.58f, -3.55f), Vector3.zero, new Vector3(0.45f, 3.16f, 0.45f), pillarMat, false);

            // Asma tavan ızgarası (60 cm karolar): ince açık gri profiller
            Material gridMat = FinalOfficeFelt.CreateMaterial(new Color(0.70f, 0.72f, 0.75f), 0.1f);
            for (int i = 0; i <= 17; i++)
            {
                float x = -5.1f + i * 0.6f;
                TrainingVisualUtils.CreatePart("CeilGridX_" + i, PrimitiveType.Cube, root,
                    new Vector3(x, 3.143f, 0.5f), Vector3.zero, new Vector3(0.025f, 0.012f, 10.2f), gridMat);
            }
            for (int i = 0; i <= 17; i++)
            {
                float z = -4.4f + i * 0.6f;
                TrainingVisualUtils.CreatePart("CeilGridZ_" + i, PrimitiveType.Cube, root,
                    new Vector3(0f, 3.143f, z), Vector3.zero, new Vector3(10.6f, 0.012f, 0.025f), gridMat);
            }

            // Tavan LED floresan panelleri (sıra sıra; açık ofisin bütün tavanı aynı soğuk ışıkla dolu)
            float[] panelX = { -3.3f, -0.9f, 1.5f, 3.9f };
            float[] panelZ = { -2.9f, -0.5f, 1.9f, 4.3f };
            for (int ix = 0; ix < panelX.Length; ix++)
            {
                for (int iz = 0; iz < panelZ.Length; iz++)
                {
                    Vector3 pos = new Vector3(panelX[ix], 3.125f, panelZ[iz]);
                    TrainingVisualUtils.CreatePart("LedFrame_" + ix + "_" + iz, PrimitiveType.Cube, root,
                        pos + Vector3.up * 0.01f, Vector3.zero, new Vector3(1.24f, 0.03f, 0.64f), aluminum);
                    Material lens = ledLens;
                    if (ix == 3 && iz == 0)
                    {
                        // Koridordaki bir panel ara ara titrer (bozuk balast)
                        _flickerLensBase = new Color(0.84f, 0.91f, 1f) * 1.9f;
                        _flickerLens = FinalOfficeFelt.CreateMaterial(new Color(0.92f, 0.96f, 1f), 0.2f, 0f, _flickerLensBase);
                        lens = RegisterEmissive(_flickerLens, _flickerLensBase);
                    }
                    TrainingVisualUtils.CreatePart("LedLens_" + ix + "_" + iz, PrimitiveType.Cube, root,
                        pos, Vector3.zero, new Vector3(1.16f, 0.02f, 0.56f), lens);
                }
            }

            // Havalandırma menfezleri
            Material ventMat = FinalOfficeFelt.CreateMaterial(new Color(0.62f, 0.64f, 0.67f), 0.15f);
            Material ventSlot = FinalOfficeFelt.CreateMaterial(new Color(0.18f, 0.19f, 0.21f), 0.1f);
            Vector3[] vents = { new Vector3(0.3f, 3.13f, 0.7f), new Vector3(-2.1f, 3.13f, 3.1f), new Vector3(2.7f, 3.13f, -1.7f) };
            for (int i = 0; i < vents.Length; i++)
            {
                TrainingVisualUtils.CreatePart("Vent_" + i, PrimitiveType.Cube, root,
                    vents[i], Vector3.zero, new Vector3(0.56f, 0.02f, 0.56f), ventMat);
                TrainingVisualUtils.CreatePart("VentSlot_" + i, PrimitiveType.Cube, root,
                    vents[i] + Vector3.down * 0.006f, Vector3.zero, new Vector3(0.40f, 0.02f, 0.40f), ventSlot);
            }

            BuildWallClock(root, new Vector3(0f, 2.38f, 5.36f));
            BuildCorporatePoster(root, new Vector3(-2.85f, 1.75f, 5.37f));
            BuildCorporatePoster(root, new Vector3(2.85f, 1.75f, 5.37f));
            BuildWhiteboard(root, new Vector3(-5.08f, 1.52f, 1.55f));
            BuildWindowBlinds(root, -4.2f, -2.3f, 1.05f, aluminum);
            BuildWindowBlinds(root, 3.4f, 5.3f, 1.55f, aluminum);
        }

        /// <summary>Cam cepheye inmiş jaluziler (iki bölmede, farklı yüksekliklere kadar).</summary>
        private static void BuildWindowBlinds(Transform root, float zFrom, float zTo, float bottomY, Material rail)
        {
            Material slatMat = FinalOfficeFelt.CreateMaterial(new Color(0.78f, 0.79f, 0.80f), 0.12f);
            float width = zTo - zFrom - 0.1f;
            float zc = (zFrom + zTo) * 0.5f;
            TrainingVisualUtils.CreatePart("BlindRail", PrimitiveType.Cube, root,
                new Vector3(4.98f, 2.78f, zc), Vector3.zero, new Vector3(0.06f, 0.05f, width), rail);
            int idx = 0;
            for (float y = 2.72f; y >= bottomY; y -= 0.055f)
            {
                TrainingVisualUtils.CreatePart("Slat_" + idx++, PrimitiveType.Cube, root,
                    new Vector3(4.98f, y, zc), new Vector3(0f, 0f, 35f), new Vector3(0.05f, 0.006f, width), slatMat);
            }
            TrainingVisualUtils.CreatePart("BlindBottom", PrimitiveType.Cube, root,
                new Vector3(4.98f, bottomY - 0.02f, zc), Vector3.zero, new Vector3(0.05f, 0.02f, width), rail);
        }

        /// <summary>Batı duvarında yarısı silinmiş toplantı tahtası: kutular, oklar, bir "son tarih" daire içinde.</summary>
        private static void BuildWhiteboard(Transform root, Vector3 pos)
        {
            Material frame = FinalOfficeFelt.CreateMaterial(new Color(0.62f, 0.64f, 0.67f), 0.3f, 0.2f);
            Material board = CreateWhiteboardMaterial();
            Material tray = FinalOfficeFelt.CreateMaterial(new Color(0.55f, 0.57f, 0.60f), 0.3f);
            Material markerBlue = FinalOfficeFelt.CreateMaterial(new Color(0.20f, 0.32f, 0.58f), 0.3f);
            Material markerRed = FinalOfficeFelt.CreateMaterial(new Color(0.66f, 0.22f, 0.22f), 0.3f);

            GameObject wb = new GameObject("Whiteboard");
            wb.transform.SetParent(root, false);
            wb.transform.localPosition = pos;
            wb.transform.localEulerAngles = new Vector3(0f, 90f, 0f); // yüzü +X (ofise) dönük

            TrainingVisualUtils.CreatePart("Frame", PrimitiveType.Cube, wb.transform,
                Vector3.zero, Vector3.zero, new Vector3(1.86f, 1.06f, 0.03f), frame);
            TrainingVisualUtils.CreatePart("Board", PrimitiveType.Quad, wb.transform,
                new Vector3(0f, 0f, 0.017f), new Vector3(0f, 180f, 0f), new Vector3(1.80f, 1.00f, 1f), board);
            TrainingVisualUtils.CreatePart("Tray", PrimitiveType.Cube, wb.transform,
                new Vector3(0f, -0.55f, 0.04f), Vector3.zero, new Vector3(1.2f, 0.02f, 0.07f), tray);
            TrainingVisualUtils.CreatePart("MarkerA", PrimitiveType.Cylinder, wb.transform,
                new Vector3(-0.2f, -0.53f, 0.045f), new Vector3(0f, 0f, 90f), new Vector3(0.018f, 0.06f, 0.018f), markerBlue);
            TrainingVisualUtils.CreatePart("MarkerB", PrimitiveType.Cylinder, wb.transform,
                new Vector3(0.05f, -0.53f, 0.05f), new Vector3(0f, 0f, 90f), new Vector3(0.018f, 0.06f, 0.018f), markerRed);
        }

        private void BuildWallClock(Transform root, Vector3 pos)
        {
            Material rim = FinalOfficeFelt.CreateMaterial(new Color(0.14f, 0.16f, 0.19f), 0.5f, 0.5f);
            Material face = FinalOfficeFelt.CreateMaterial(new Color(0.93f, 0.94f, 0.96f), 0.25f);
            Material hand = FinalOfficeFelt.CreateMaterial(new Color(0.10f, 0.11f, 0.13f), 0.4f);
            Material redHand = FinalOfficeFelt.CreateMaterial(new Color(0.78f, 0.16f, 0.16f), 0.4f);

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
            Material frame = FinalOfficeFelt.CreateMaterial(new Color(0.12f, 0.13f, 0.16f), 0.45f, 0.4f);
            Material paper = FinalOfficeFelt.CreateMaterial(new Color(0.88f, 0.90f, 0.93f), 0.12f);
            Material barBlue = FinalOfficeFelt.CreateMaterial(new Color(0.16f, 0.34f, 0.56f), 0.2f);
            Material barTeal = FinalOfficeFelt.CreateMaterial(new Color(0.22f, 0.52f, 0.58f), 0.2f);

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

            // 1) Bulutlu akşamüstü gökyüzü: ışıktan etkilenmeyen (yalnız ışıyan) dev bir perde
            Material skyMat = FinalOfficeFelt.CreateMaterial(Color.black, 0f, 0f, Color.white);
            Texture2D skyTex = AssignTexture(skyMat, CreateDuskSkyTexture(), Vector2.one, 0.55f);
            if (skyMat.HasProperty("_EmissionMap")) skyMat.SetTexture("_EmissionMap", skyTex);
            RegisterEmissive(skyMat, Color.white);
            TrainingVisualUtils.CreatePart("DuskSkyBackdrop", PrimitiveType.Quad, city.transform,
                new Vector3(95f, 10f, 0f), new Vector3(0f, 90f, 0f), new Vector3(260f, 100f, 1f), skyMat);

            // 2) Pusun içindeki uzak kuleler: yalnızca düz, soluk mavi-gri siluet
            Color hazeCol = new Color(0.25f, 0.27f, 0.32f);
            Material hazeFar = RegisterEmissive(FinalOfficeFelt.CreateMaterial(Color.black, 0f, 0f, hazeCol), hazeCol);
            Color hazeNearCol = new Color(0.17f, 0.18f, 0.22f);
            Material hazeNear = RegisterEmissive(FinalOfficeFelt.CreateMaterial(Color.black, 0f, 0f, hazeNearCol), hazeNearCol);
            System.Random rng = new System.Random(600);
            for (int i = 0; i < 22; i++)
            {
                float z = -60f + i * 5.6f + (float)rng.NextDouble() * 2.5f;
                float h = 10f + (float)rng.NextDouble() * 26f;
                float w = 3f + (float)rng.NextDouble() * 4f;
                bool far = i % 2 == 0;
                float x = far ? 70f : 52f;
                TrainingVisualUtils.CreatePart("HazeTower_" + i, PrimitiveType.Cube, city.transform,
                    new Vector3(x, h * 0.5f - 12f, z), Vector3.zero, new Vector3(w, h, w), far ? hazeFar : hazeNear);
            }

            // 3) Yakın plaza kuleleri: düz koyu renk (ışığa sırtı dönük cepheler siluet kalır)
            Material towerDark = FinalOfficeFelt.CreateMaterial(new Color(0.11f, 0.12f, 0.15f), 0.15f);
            Material towerMid = FinalOfficeFelt.CreateMaterial(new Color(0.14f, 0.15f, 0.19f), 0.15f);
            Color coolEm = new Color(0.62f, 0.74f, 0.80f) * 0.95f;   // karşı ofislerin aynı floresanı
            Color warmEm = new Color(0.90f, 0.74f, 0.50f) * 0.75f;
            Color redEm = new Color(1f, 0.18f, 0.14f) * 1.6f;
            Material litCool = RegisterEmissive(FinalOfficeFelt.CreateMaterial(new Color(0.55f, 0.62f, 0.66f), 0.1f, 0f, coolEm), coolEm);
            Material litWarm = RegisterEmissive(FinalOfficeFelt.CreateMaterial(new Color(0.70f, 0.62f, 0.50f), 0.1f, 0f, warmEm), warmEm);
            Material dark = FinalOfficeFelt.CreateMaterial(new Color(0.07f, 0.08f, 0.10f), 0.3f);
            Material aviation = RegisterEmissive(FinalOfficeFelt.CreateMaterial(new Color(0.5f, 0.1f, 0.1f), 0.1f, 0f, redEm), redEm);

            float[] xPos = { 16f, 21f, 18f, 25f, 17f, 23f, 28f, 33f };
            float[] zPos = { -9f, -4.5f, -0.5f, 2.5f, 6.0f, 10.5f, -1.5f, 6f };
            float[] widths = { 4.2f, 5.0f, 4.6f, 5.5f, 4.4f, 5.2f, 6.0f, 5.0f };
            float[] heights = { 26f, 34f, 29f, 38f, 24f, 31f, 42f, 36f };

            for (int i = 0; i < xPos.Length; i++)
            {
                float h = heights[i];
                float w = widths[i];
                Vector3 bPos = new Vector3(xPos[i], h * 0.35f - 8f, zPos[i]);
                TrainingVisualUtils.CreatePart("Tower_" + i, PrimitiveType.Cube, city.transform,
                    bPos, Vector3.zero, new Vector3(w * 0.7f, h, w), i % 2 == 0 ? towerDark : towerMid);

                // Kat şeritleri (ince koyu bantlar) ve pencereler: çoğu boş ofis floresanı, birkaç sıcak lamba
                float faceX = bPos.x - w * 0.36f;
                float top = bPos.y + h * 0.5f;
                int rows = Mathf.Min(14, Mathf.FloorToInt((top + 7f) / 0.95f));
                for (int row = 0; row < rows; row++)
                {
                    float wy = -6.5f + row * 0.95f;
                    TrainingVisualUtils.CreatePart("Floor_" + i + "_" + row, PrimitiveType.Cube, city.transform,
                        new Vector3(faceX - 0.01f, wy - 0.34f, zPos[i]), Vector3.zero, new Vector3(0.06f, 0.1f, w * 0.98f), dark);
                    for (int col = -2; col <= 2; col++)
                    {
                        double r = rng.NextDouble();
                        if (r < 0.30) continue;
                        float wz = zPos[i] + col * (w * 0.19f);
                        Material wm = r < 0.86 ? litCool : litWarm;
                        TrainingVisualUtils.CreatePart("Win_" + i + "_" + row + "_" + col, PrimitiveType.Cube, city.transform,
                            new Vector3(faceX, wy, wz), Vector3.zero, new Vector3(0.06f, 0.46f, w * 0.15f), wm);
                    }
                }

                if (h > 30f)
                {
                    TrainingVisualUtils.CreatePart("AviationLight_" + i, PrimitiveType.Sphere, city.transform,
                        new Vector3(bPos.x, top + 0.3f, bPos.z), Vector3.zero, Vector3.one * 0.5f, aviation);
                }
            }
        }

        // ------------------------------------------------------------------
        // Oyuncunun KİŞİSELLEŞTİRİLMİŞ çalışma masası (kahramanın kişiliği)
        // ------------------------------------------------------------------

        private void BuildPlayerWorkstation(Transform root)
        {
            // Kahramanın masası ofisin geri kalanından sıcak: karamel keçe tabla, toz mavisi bölmeler
            Material deskTop = FinalOfficeFelt.CreateMaterial(new Color(0.78f, 0.60f, 0.40f), 0.28f);
            Material deskMetal = FinalOfficeFelt.CreateMaterial(new Color(0.18f, 0.20f, 0.23f), 0.55f, 0.68f);
            Material partitionFabric = FinalOfficeFelt.CreateMaterial(new Color(0.30f, 0.39f, 0.49f), 0.06f);
            Material partitionTrim = FinalOfficeFelt.CreateMaterial(new Color(0.58f, 0.60f, 0.64f), 0.45f, 0.55f);
            Material plasticDark = FinalOfficeFelt.CreateMaterial(new Color(0.11f, 0.12f, 0.14f), 0.35f);
            Material keyMat = FinalOfficeFelt.CreateMaterial(new Color(0.20f, 0.22f, 0.25f), 0.25f);
            Material paperCup = FinalOfficeFelt.CreateMaterial(new Color(0.92f, 0.90f, 0.85f), 0.15f);
            Material cupSleeve = FinalOfficeFelt.CreateMaterial(new Color(0.62f, 0.46f, 0.30f), 0.1f);
            Material folderBlue = FinalOfficeFelt.CreateMaterial(new Color(0.16f, 0.29f, 0.48f), 0.2f);
            Material folderGrey = FinalOfficeFelt.CreateMaterial(new Color(0.36f, 0.39f, 0.42f), 0.2f);
            Material paperWhite = FinalOfficeFelt.CreateMaterial(new Color(0.95f, 0.95f, 0.92f), 0.08f);
            Material stickyYellow = FinalOfficeFelt.CreateMaterial(new Color(0.98f, 0.88f, 0.38f), 0.1f);
            Material stickyPink = FinalOfficeFelt.CreateMaterial(new Color(0.96f, 0.62f, 0.68f), 0.1f);
            Material chairFabric = FinalOfficeFelt.CreateMaterial(new Color(0.16f, 0.18f, 0.22f), 0.12f);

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
            Material woodWarm = FinalOfficeFelt.CreateMaterial(new Color(0.62f, 0.43f, 0.25f), 0.35f);
            Material woodDark = FinalOfficeFelt.CreateMaterial(new Color(0.34f, 0.21f, 0.11f), 0.32f);
            Material maneMat = FinalOfficeFelt.CreateMaterial(new Color(0.22f, 0.14f, 0.08f), 0.18f);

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
            Material walnut = FinalOfficeFelt.CreateMaterial(new Color(0.28f, 0.18f, 0.11f), 0.45f);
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
            Material leatherCover = FinalOfficeFelt.CreateMaterial(new Color(0.28f, 0.14f, 0.12f), 0.35f);
            Material pageMat = CreatePoetryPageMaterial();
            Material penBody = FinalOfficeFelt.CreateMaterial(new Color(0.42f, 0.11f, 0.13f), 0.68f, 0.15f);
            Material goldTrim = FinalOfficeFelt.CreateMaterial(new Color(0.82f, 0.67f, 0.30f), 0.8f, 0.85f);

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
            Material matte = FinalOfficeFelt.CreateMaterial(new Color(0.16f, 0.17f, 0.20f), 0.42f, 0.15f);
            Material cushion = FinalOfficeFelt.CreateMaterial(new Color(0.24f, 0.21f, 0.19f), 0.15f);
            Material metal = FinalOfficeFelt.CreateMaterial(new Color(0.68f, 0.64f, 0.56f), 0.72f, 0.8f);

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
            Material terracotta = FinalOfficeFelt.CreateMaterial(new Color(0.68f, 0.36f, 0.24f), 0.25f);
            Material soil = FinalOfficeFelt.CreateMaterial(new Color(0.24f, 0.17f, 0.12f), 0.08f);
            Material sageLeaf = FinalOfficeFelt.CreateMaterial(new Color(0.46f, 0.58f, 0.45f), 0.14f);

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
            Material pinRed = FinalOfficeFelt.CreateMaterial(new Color(0.84f, 0.20f, 0.20f), 0.5f);
            Material pinYellow = FinalOfficeFelt.CreateMaterial(new Color(0.92f, 0.76f, 0.22f), 0.5f);
            Material pinGreen = FinalOfficeFelt.CreateMaterial(new Color(0.24f, 0.68f, 0.42f), 0.5f);
            Material drawingMat = CreateChildDrawingMaterial();
            Material ticketMat = FinalOfficeFelt.CreateMaterial(new Color(0.82f, 0.26f, 0.26f), 0.15f);
            Material ticketStripe = FinalOfficeFelt.CreateMaterial(new Color(0.96f, 0.92f, 0.80f), 0.12f);
            Material noteMint = FinalOfficeFelt.CreateMaterial(new Color(0.76f, 0.94f, 0.82f), 0.12f);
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
            Material lampMetal = FinalOfficeFelt.CreateMaterial(new Color(0.16f, 0.17f, 0.20f), 0.6f, 0.7f);
            Material bulbMat = RegisterEmissive(
                FinalOfficeFelt.CreateMaterial(new Color(1f, 0.90f, 0.70f), 0.3f, 0f, new Color(1f, 0.86f, 0.58f) * 2.4f),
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
            // Soğuk floresan denizinin ortasında tek sıcak ışık havuzu: fok biblosunun ve şiir defterinin üstü
            _deskLampLight.type = LightType.Spot;
            _deskLampLight.color = new Color(1f, 0.80f, 0.55f, 1f);
            _deskLampLight.intensity = 2.8f;
            _deskLampLight.range = 1.9f;
            _deskLampLight.spotAngle = 78f;
            _deskLampLight.innerSpotAngle = 34f;
            _deskLampLight.shadows = LightShadows.Soft;
            _deskLampLight.shadowStrength = 0.55f;
            _deskLampBaseIntensity = _deskLampLight.intensity;
        }

        // ------------------------------------------------------------------
        // Çevredeki diğer masalar, dosya dolapları ve ofis bitkisi
        // ------------------------------------------------------------------

        private void BuildSurroundingOffice(Transform root)
        {
            Material deskTop = FinalOfficeFelt.CreateMaterial(new Color(0.66f, 0.63f, 0.57f), 0.2f);
            Material metal = FinalOfficeFelt.CreateMaterial(new Color(0.24f, 0.25f, 0.28f), 0.3f, 0.3f);
            Material fabric = FinalOfficeFelt.CreateMaterial(new Color(0.38f, 0.42f, 0.46f), 0.06f);
            Material cabinetMat = FinalOfficeFelt.CreateMaterial(new Color(0.58f, 0.60f, 0.63f), 0.25f, 0.2f);
            Material chairMat = FinalOfficeFelt.CreateMaterial(new Color(0.17f, 0.19f, 0.22f), 0.12f);
            Material potMat = FinalOfficeFelt.CreateMaterial(new Color(0.80f, 0.80f, 0.79f), 0.2f);
            Material leafMat = FinalOfficeFelt.CreateMaterial(new Color(0.29f, 0.48f, 0.30f), 0.12f);
            // Komşu ekranlar: aynı kurumsal uygulama, biraz daha sönük
            Color dimEm = new Color(0.62f, 0.66f, 0.72f);
            Material dimScreen = FinalOfficeFelt.CreateMaterial(Color.white, 0.2f, 0f, dimEm);
            Texture2D screenTex = AssignTexture(dimScreen, GetMonitorScreenTexture(), Vector2.one, 0.45f);
            if (dimScreen.HasProperty("_EmissionMap")) dimScreen.SetTexture("_EmissionMap", screenTex);
            RegisterEmissive(dimScreen, dimEm);

            // Açık ofis masa sıraları (oyuncunun masası ortada; koridor sağda, pencere boyunca)
            BuildNeighborCubicle(root, new Vector3(-2.75f, 0f, 1.35f), 0f, deskTop, metal, fabric, chairMat, dimScreen);
            BuildNeighborCubicle(root, new Vector3(0f, 0f, 3.65f), 180f, deskTop, metal, fabric, chairMat, dimScreen);
            BuildNeighborCubicle(root, new Vector3(3.15f, 0f, 3.35f), 180f, deskTop, metal, fabric, chairMat, dimScreen);
            BuildNeighborCubicle(root, new Vector3(-2.3f, 0f, -2.0f), 0f, deskTop, metal, fabric, chairMat, dimScreen);
            BuildNeighborCubicle(root, new Vector3(-0.6f, 0f, -2.0f), 0f, deskTop, metal, fabric, chairMat, dimScreen);

            // Sahibi çoktan gitmiş masada çalıp duran telefon (kimse açmıyor); kırmızı ışığı yanıp söner
            Material phoneBody = FinalOfficeFelt.CreateMaterial(new Color(0.16f, 0.17f, 0.19f), 0.25f);
            Color ledEm = new Color(1f, 0.25f, 0.2f) * 1.8f;
            _phoneLedMat = FinalOfficeFelt.CreateMaterial(new Color(0.6f, 0.1f, 0.1f), 0.3f, 0f, ledEm);
            RegisterEmissive(_phoneLedMat, ledEm);
            GameObject phoneGo = new GameObject("RingingDeskPhone");
            phoneGo.transform.SetParent(root, false);
            phoneGo.transform.localPosition = new Vector3(-0.5f, 0.76f, 3.5f);
            phoneGo.transform.localEulerAngles = new Vector3(0f, 200f, 0f);
            TrainingVisualUtils.CreatePart("Base", PrimitiveType.Cube, phoneGo.transform,
                new Vector3(0f, 0.025f, 0f), new Vector3(-8f, 0f, 0f), new Vector3(0.20f, 0.05f, 0.18f), phoneBody);
            TrainingVisualUtils.CreatePart("Handset", PrimitiveType.Capsule, phoneGo.transform,
                new Vector3(-0.06f, 0.065f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.045f, 0.09f, 0.04f), phoneBody);
            TrainingVisualUtils.CreatePart("Led", PrimitiveType.Cube, phoneGo.transform,
                new Vector3(0.06f, 0.055f, -0.06f), Vector3.zero, new Vector3(0.025f, 0.01f, 0.012f), _phoneLedMat);
            RingingPhonePos = new Vector3(-0.5f, 0.85f, 3.5f);

            // Fotokopi / yazıcı köşesi (koridorun dibinde)
            Material printerMat = FinalOfficeFelt.CreateMaterial(new Color(0.82f, 0.82f, 0.80f), 0.2f);
            Material printerDark = FinalOfficeFelt.CreateMaterial(new Color(0.26f, 0.27f, 0.29f), 0.2f);
            GameObject printer = new GameObject("Printer");
            printer.transform.SetParent(root, false);
            printer.transform.localPosition = new Vector3(2.0f, 0f, -4.05f);
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Cube, printer.transform,
                new Vector3(0f, 0.48f, 0f), Vector3.zero, new Vector3(0.72f, 0.96f, 0.58f), printerMat, false);
            TrainingVisualUtils.CreatePart("Lid", PrimitiveType.Cube, printer.transform,
                new Vector3(0f, 0.98f, 0f), Vector3.zero, new Vector3(0.70f, 0.04f, 0.56f), printerDark);
            TrainingVisualUtils.CreatePart("Tray", PrimitiveType.Cube, printer.transform,
                new Vector3(0.40f, 0.72f, 0f), new Vector3(0f, 0f, -8f), new Vector3(0.16f, 0.02f, 0.34f), printerDark);
            TrainingVisualUtils.CreatePart("Paper", PrimitiveType.Cube, printer.transform,
                new Vector3(0.40f, 0.735f, 0f), new Vector3(0f, 0f, -8f), new Vector3(0.14f, 0.012f, 0.30f),
                FinalOfficeFelt.CreateMaterial(new Color(0.95f, 0.95f, 0.93f), 0.1f));

            // Saksı bitkileri (düz renkli, low-poly)
            BuildPottedPlant(root, new Vector3(-4.55f, 0f, 4.85f), 1.25f, potMat, leafMat);
            BuildPottedPlant(root, new Vector3(4.5f, 0f, -1.35f), 1.0f, potMat, leafMat);
            BuildSnakePlant(root, new Vector3(-4.72f, 1.36f, -1.65f), potMat);
            BuildSnakePlant(root, new Vector3(-2.12f, 0.76f, 1.58f), potMat);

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
            Material jugMat = FinalOfficeFelt.CreateMaterial(new Color(0.55f, 0.78f, 0.92f), 0.75f);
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
            TrainingVisualUtils.CreatePart("MonitorNeck", PrimitiveType.Cube, cub.transform,
                new Vector3(0f, 0.82f, 0.25f), Vector3.zero, new Vector3(0.05f, 0.14f, 0.03f), metal);
            TrainingVisualUtils.CreatePart("DividerTrim", PrimitiveType.Cube, cub.transform,
                new Vector3(0f, 1.36f, 0.44f), Vector3.zero, new Vector3(1.68f, 0.025f, 0.075f), metal);

            // Sıradan masa kalabalığı: klavye, kupa, kâğıt yığını
            Material plastic = FinalOfficeFelt.CreateMaterial(new Color(0.15f, 0.16f, 0.18f), 0.25f);
            Material paper = FinalOfficeFelt.CreateMaterial(new Color(0.92f, 0.92f, 0.90f), 0.08f);
            Material mug = FinalOfficeFelt.CreateMaterial(new Color(0.84f, 0.84f, 0.82f), 0.25f);
            TrainingVisualUtils.CreatePart("Keyboard", PrimitiveType.Cube, cub.transform,
                new Vector3(0f, 0.772f, -0.10f), new Vector3(4f, 0f, 0f), new Vector3(0.42f, 0.018f, 0.14f), plastic);
            TrainingVisualUtils.CreatePart("Papers", PrimitiveType.Cube, cub.transform,
                new Vector3(-0.52f, 0.775f, 0.05f), new Vector3(0f, 7f, 0f), new Vector3(0.22f, 0.03f, 0.30f), paper);
            TrainingVisualUtils.CreatePart("Mug", PrimitiveType.Cylinder, cub.transform,
                new Vector3(0.48f, 0.81f, -0.05f), Vector3.zero, new Vector3(0.08f, 0.05f, 0.08f), mug);

            BuildOfficeChair(cub.transform, new Vector3(0.05f, 0f, -0.72f), 14f, chairMat, metal);

            // Bölme panosunun iki yüzünde de kenar dikişi (sönük gri iplik: kimsenin özenmediği masalar)
            FinalOfficeFelt.StitchBuilder st = new FinalOfficeFelt.StitchBuilder();
            st.Rect(new Vector3(0f, 0.68f, 0.41f), Vector3.right, Vector3.up, Vector3.back, 1.66f, 1.34f, 0.045f);
            st.Rect(new Vector3(0f, 0.68f, 0.47f), Vector3.right, Vector3.up, Vector3.forward, 1.66f, 1.34f, 0.045f);
            st.Build("DividerStitches", cub.transform, new Color(0.62f, 0.64f, 0.66f));
        }

        /// <summary>Düz renkli saksı bitkisi: konik saksı + birkaç yassı küre yaprak öbeği.</summary>
        private static void BuildPottedPlant(Transform root, Vector3 pos, float height, Material potMat, Material leafMat)
        {
            Material leafLight = FinalOfficeFelt.CreateMaterial(new Color(0.47f, 0.60f, 0.30f), 0.12f);
            Material trunkMat = FinalOfficeFelt.CreateMaterial(new Color(0.34f, 0.27f, 0.20f), 0.1f);
            GameObject plant = new GameObject("PottedPlant");
            plant.transform.SetParent(root, false);
            plant.transform.localPosition = pos;
            TrainingVisualUtils.CreatePart("Pot", PrimitiveType.Cylinder, plant.transform,
                new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.40f, 0.22f, 0.40f), potMat, false);
            TrainingVisualUtils.CreatePart("PotRim", PrimitiveType.Cylinder, plant.transform,
                new Vector3(0f, 0.445f, 0f), Vector3.zero, new Vector3(0.43f, 0.02f, 0.43f), potMat);
            TrainingVisualUtils.CreatePart("Trunk", PrimitiveType.Cylinder, plant.transform,
                new Vector3(0f, 0.45f + height * 0.3f, 0f), Vector3.zero, new Vector3(0.05f, height * 0.3f, 0.05f), trunkMat);
            Vector3[] clumps =
            {
                new Vector3(0f, 0.45f + height * 0.62f, 0f),
                new Vector3(0.17f, 0.45f + height * 0.48f, 0.06f),
                new Vector3(-0.15f, 0.45f + height * 0.52f, -0.08f),
                new Vector3(0.04f, 0.45f + height * 0.82f, -0.05f)
            };
            for (int i = 0; i < clumps.Length; i++)
            {
                float s = (i == 0 ? 0.50f : 0.36f) * Mathf.Lerp(0.85f, 1.1f, height - 0.9f);
                TrainingVisualUtils.CreatePart("Leaves_" + i, PrimitiveType.Sphere, plant.transform,
                    clumps[i], new Vector3(0f, i * 37f, 0f), new Vector3(s, s * 0.78f, s), i % 2 == 0 ? leafMat : leafLight);
            }
        }

        /// <summary>Masa/dolap üstüne küçük paşa kılıcı (dik, sivri yapraklar).</summary>
        private static void BuildSnakePlant(Transform root, Vector3 pos, Material potMat)
        {
            Material leaf = FinalOfficeFelt.CreateMaterial(new Color(0.30f, 0.44f, 0.30f), 0.12f);
            Material leafEdge = FinalOfficeFelt.CreateMaterial(new Color(0.62f, 0.62f, 0.38f), 0.12f);
            GameObject plant = new GameObject("SnakePlant");
            plant.transform.SetParent(root, false);
            plant.transform.localPosition = pos;
            TrainingVisualUtils.CreatePart("Pot", PrimitiveType.Cylinder, plant.transform,
                new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.13f, 0.06f, 0.13f), potMat);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f + (i % 2) * 17f;
                float h = 0.16f + (i % 3) * 0.05f;
                float r = 0.025f;
                Vector3 p = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * r, 0.12f + h * 0.5f, Mathf.Cos(a * Mathf.Deg2Rad) * r);
                TrainingVisualUtils.CreatePart("Leaf_" + i, PrimitiveType.Cube, plant.transform,
                    p, new Vector3((i % 2 == 0 ? 8f : -6f), a, 0f), new Vector3(0.035f, h, 0.008f), i == 2 ? leafEdge : leaf);
            }
        }

        /// <summary>
        /// Keçe (2D) ofis çalışanı: oturan iş arkadaşının başı ~1.42 m'de; ayakta Ofis rig'i o hizaya indirilir, bacakları
        /// sandalye / masa / zeminin arkasında kalır. Akşam floresanı altında hafif karartılır.
        /// </summary>
        private static void AttachColleagueFelt(OfficeColleagueFigure f)
        {
            if (f == null) return;
            FeltCharacterView v = FeltCharacters.Attach(f.transform, FeltCharacterId.Ofis, 1.42f, -0.33f);
            if (v != null) v.SetBrightness(0.85f);
        }

        /// <summary>Mesai bitmiş ama masalarından kalkmayan iş arkadaşları. Hiçbiri dönüp bakmaz.</summary>
        private void BuildColleagues(Transform root)
        {
            Color skinA = new Color(0.82f, 0.66f, 0.54f);
            Color skinB = new Color(0.66f, 0.50f, 0.38f);
            Color skinC = new Color(0.88f, 0.74f, 0.62f);

            // Sol komşu (yazıyor)
            AttachColleagueFelt(OfficeColleagueFigure.Create(root, new Vector3(-2.70f, 0f, 0.66f), 0f,
                new Color(0.52f, 0.56f, 0.60f), new Color(0.18f, 0.15f, 0.13f), skinA, OfficeColleagueFigure.Activity.Typing));
            // Kuzey-doğu masası (telefonda; sırtı pencereye)
            AttachColleagueFelt(OfficeColleagueFigure.Create(root, new Vector3(3.10f, 0f, 4.04f), 180f,
                new Color(0.55f, 0.47f, 0.44f), new Color(0.30f, 0.24f, 0.18f), skinB, OfficeColleagueFigure.Activity.Phone));
            // Güney-batı masası (sadece ekrana bakıyor)
            AttachColleagueFelt(OfficeColleagueFigure.Create(root, new Vector3(-2.25f, 0f, -2.69f), 0f,
                new Color(0.38f, 0.44f, 0.50f), new Color(0.42f, 0.36f, 0.30f), skinC, OfficeColleagueFigure.Activity.Staring));
            // Güney masası (yazıyor)
            AttachColleagueFelt(OfficeColleagueFigure.Create(root, new Vector3(-0.55f, 0f, -2.69f), 0f,
                new Color(0.46f, 0.50f, 0.44f), new Color(0.12f, 0.11f, 0.11f), skinA, OfficeColleagueFigure.Activity.Typing));

            TypingSoundPoints = new[]
            {
                new Vector3(-2.75f, 0.8f, 1.2f),
                new Vector3(-0.6f, 0.8f, -2.2f)
            };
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
        // Keçe el işi detayları: dikişler, aplike şeritler, masanın altındaki keçe kilim
        // ------------------------------------------------------------------

        private static void BuildFeltCraftDetails(Transform root)
        {
            GameObject craft = new GameObject("FeltCraftDetails");
            craft.transform.SetParent(root, false);
            Transform t = craft.transform;

            // 1) Zemin: 1.2 m'lik halı karolarının ek yerleri koyu iplikle dikilmiş
            FinalOfficeFelt.StitchBuilder floor = new FinalOfficeFelt.StitchBuilder(0.034f, 0.026f, 0.0065f);
            for (float x = -4.2f; x <= 4.81f; x += 1.2f)
            {
                floor.Line(new Vector3(x, 0f, -4.38f), new Vector3(x, 0f, 5.38f), Vector3.up);
            }
            for (float z = -3.6f; z <= 5.21f; z += 1.2f)
            {
                floor.Line(new Vector3(-5.08f, 0f, z), new Vector3(5.0f, 0f, z), Vector3.up);
            }
            floor.Build("FloorSeamStitches", t, new Color(0.20f, 0.23f, 0.29f));

            // 2) Duvarlar: bel hizasında aplike keçe şerit, iki kenarı krem iplikle dikili
            Material bandMat = FinalOfficeFelt.CreateMaterial(new Color(0.44f, 0.53f, 0.58f), 0.06f);
            const float bandY = 0.86f;
            const float bandH = 0.16f;
            FinalOfficeFelt.StitchBuilder walls = new FinalOfficeFelt.StitchBuilder();
            // Batı duvarı (yüzü +X)
            TrainingVisualUtils.CreatePart("WallBand_West", PrimitiveType.Cube, t,
                new Vector3(-5.094f, bandY, 0.5f), Vector3.zero, new Vector3(0.012f, bandH, 10.2f), bandMat);
            for (int s = -1; s <= 1; s += 2)
            {
                float y = bandY + s * (bandH * 0.5f - 0.025f);
                walls.Line(new Vector3(-5.088f, y, -4.38f), new Vector3(-5.088f, y, 5.38f), Vector3.right);
            }
            // Güney duvarı (yüzü +Z)
            TrainingVisualUtils.CreatePart("WallBand_South", PrimitiveType.Cube, t,
                new Vector3(0f, bandY, -4.394f), Vector3.zero, new Vector3(10.2f, bandH, 0.012f), bandMat);
            // Kuzey vurgu duvarı (yüzü -Z)
            TrainingVisualUtils.CreatePart("WallBand_North", PrimitiveType.Cube, t,
                new Vector3(0f, bandY, 5.394f), Vector3.zero, new Vector3(10.2f, bandH, 0.012f), bandMat);
            for (int s = -1; s <= 1; s += 2)
            {
                float y = bandY + s * (bandH * 0.5f - 0.025f);
                walls.Line(new Vector3(-5.08f, y, -4.388f), new Vector3(5.0f, y, -4.388f), Vector3.forward);
                walls.Line(new Vector3(-5.08f, y, 5.388f), new Vector3(5.0f, y, 5.388f), Vector3.back);
            }
            walls.Build("WallBandStitches", t, new Color(0.90f, 0.87f, 0.80f));

            // 3) Kahramanın kübik bölmesi: ön ve sol panolarda özenli krem kenar dikişi (ofiste tek "elle yapılmış" köşe)
            FinalOfficeFelt.StitchBuilder cubicle = new FinalOfficeFelt.StitchBuilder();
            cubicle.Rect(new Vector3(-0.10f, 0.68f, 1.79f), Vector3.right, Vector3.up, Vector3.back, 2.18f, 1.36f, 0.045f);
            cubicle.Rect(new Vector3(-1.11f, 0.68f, 1.02f), Vector3.forward, Vector3.up, Vector3.right, 1.66f, 1.36f, 0.045f);
            cubicle.Build("CubicleStitches", t, new Color(0.93f, 0.89f, 0.79f));

            // 4) Sandalyenin altında iki katlı keçe kilim: hardal taban + kiremit üst kat, krem dikişlerle
            Material rugBase = FinalOfficeFelt.CreateMaterial(new Color(0.80f, 0.60f, 0.24f), 0.05f);
            Material rugTop = FinalOfficeFelt.CreateMaterial(new Color(0.70f, 0.37f, 0.25f), 0.05f);
            Vector3 rugC = new Vector3(0.05f, 0f, 0.55f);
            TrainingVisualUtils.CreatePart("FeltRug_Base", PrimitiveType.Cube, t,
                rugC + new Vector3(0f, 0.006f, 0f), Vector3.zero, new Vector3(1.70f, 0.012f, 1.40f), rugBase);
            TrainingVisualUtils.CreatePart("FeltRug_Top", PrimitiveType.Cube, t,
                rugC + new Vector3(0f, 0.016f, 0f), new Vector3(0f, 2f, 0f), new Vector3(1.34f, 0.008f, 1.04f), rugTop);
            FinalOfficeFelt.StitchBuilder rug = new FinalOfficeFelt.StitchBuilder(0.03f, 0.02f, 0.007f);
            rug.Rect(rugC + new Vector3(0f, 0.012f, 0f), Vector3.right, Vector3.forward, Vector3.up, 1.70f, 1.40f, 0.05f);
            Quaternion q = Quaternion.Euler(0f, 2f, 0f);
            rug.Rect(rugC + new Vector3(0f, 0.020f, 0f), q * Vector3.right, q * Vector3.forward, Vector3.up, 1.34f, 1.04f, 0.04f);
            rug.Build("FeltRugStitches", t, new Color(0.95f, 0.90f, 0.78f));
        }

        // ------------------------------------------------------------------
        // Aydınlatma & Karartma (Blackout)
        // ------------------------------------------------------------------

        private void BuildLights(Transform root)
        {
            // Panellerin altında eşit, soğuk floresan. Keçe sahnede yeşilimsi ton keçe renklerini çamurlaştırdığı için
            // ışık soğuk-beyaz tutuldu; keçe hiç parlamadığı ve ışığı emdiği için şiddetler biraz yükseltildi.
            // Masanın üstündeki iki panel yumuşak gölge düşürür: üst üste konmuş keçe parçalarının altındaki o yumuşak
            // diorama gölgesi. Masa lambası bu soğuk denizin içinde tek sıcak nokta olarak kalır.
            Color fluorescent = new Color(0.90f, 0.95f, 1.00f, 1f);
            Color coolFill = new Color(0.84f, 0.90f, 0.98f, 1f);

            AddOfficeLight(root, "Light_DeskL", new Vector3(-0.9f, 2.95f, 1.9f), fluorescent, 2.5f, 6.5f, true);
            AddOfficeLight(root, "Light_DeskR", new Vector3(1.5f, 2.95f, 1.9f), fluorescent, 2.7f, 6.5f, true);
            AddOfficeLight(root, "Light_AisleL", new Vector3(-0.9f, 2.95f, -0.5f), fluorescent, 2.3f, 6.5f, false);
            AddOfficeLight(root, "Light_AisleR", new Vector3(1.5f, 2.95f, -0.5f), fluorescent, 2.4f, 6.5f, false);
            AddOfficeLight(root, "Light_West", new Vector3(-3.3f, 2.95f, 1.9f), coolFill, 2.2f, 6.5f, false);
            AddOfficeLight(root, "Light_SouthWest", new Vector3(-3.3f, 2.95f, -2.9f), coolFill, 2.0f, 6f, false);
            AddOfficeLight(root, "Light_North", new Vector3(1.5f, 2.95f, 4.3f), coolFill, 2.0f, 6f, false);
            _flickerLight = AddOfficeLight(root, "Light_CorridorFlicker", new Vector3(3.9f, 2.95f, -2.9f), coolFill, 2.1f, 6f, false);
            _flickerBaseIntensity = 2.1f;

            // Cam cepheden giren bulutlu akşamüstü: soluk şeftali, alçak açılı; doğramaların ve jaluzilerin gölgesini
            // yere düşürür. Keçe üzerinde sert gölge yapay durur: gölge yumuşak ve yarı saydam.
            GameObject dusk = new GameObject("Light_DuskWindow");
            dusk.transform.SetParent(root, false);
            dusk.transform.localEulerAngles = new Vector3(14f, -100f, 0f);
            _duskLight = dusk.AddComponent<Light>();
            _duskLight.type = LightType.Directional;
            _duskLight.color = new Color(0.92f, 0.76f, 0.64f, 1f);
            _duskLight.intensity = 0.6f;
            _duskLight.shadows = LightShadows.Soft;
            _duskLight.shadowStrength = 0.5f;
            _duskBaseIntensity = _duskLight.intensity;
        }

        private Light AddOfficeLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range, bool shadows)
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
            l.shadowStrength = 0.55f;

            _officeLights.Add(l);
            _officeLightIntensities.Add(intensity);
            return l;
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
            if (_lightLevel <= 0.001f) return;

            UpdateFlicker(Time.deltaTime);

            // Çalan telefonun kırmızı ışığı: yavaşça yanıp söner
            if (_phoneLedMat != null && _phoneLedMat.HasProperty("_EmissionColor"))
            {
                float blink = Mathf.Sin(Time.time * 3.2f) > 0.2f ? 1f : 0.12f;
                _phoneLedMat.SetColor("_EmissionColor", new Color(1f, 0.25f, 0.2f) * 1.8f * blink * _lightLevel);
            }
        }

        /// <summary>Koridordaki bozuk floresan: birkaç saniyede bir kısa, düzensiz titreme.</summary>
        private void UpdateFlicker(float dt)
        {
            if (_flickerLight == null) return;
            float k = 1f;
            if (_flickerLeft > 0f)
            {
                _flickerLeft -= dt;
                float n = Mathf.PerlinNoise(Time.time * 22f, 0.3f);
                k = n > 0.45f ? 1f : 0.25f + n;
                if (_flickerLeft <= 0f) k = 1f;
            }
            else
            {
                _flickerTimer -= dt;
                if (_flickerTimer <= 0f)
                {
                    _flickerLeft = Random.Range(0.25f, 0.8f);
                    _flickerTimer = Random.Range(5f, 12f);
                }
            }
            _flickerLight.intensity = _flickerBaseIntensity * _lightLevel * k;
            if (_flickerLens != null && _flickerLens.HasProperty("_EmissionColor"))
            {
                _flickerLens.SetColor("_EmissionColor", _flickerLensBase * _lightLevel * k);
            }
        }

        private void ApplyLightLevel()
        {
            if (_duskLight != null) _duskLight.intensity = _duskBaseIntensity * _lightLevel;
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
                AmbientSkyBoost,
                AmbientGroundScale);
        }

        // ------------------------------------------------------------------
        // Prosedürel Dokular (Halı, Monitör, Çiftlik Fotoğrafı, Şiir Defteri, Kardeş Çizimi)
        // ------------------------------------------------------------------

        /// <summary>
        /// Zemin: arduvaz mavisi tek parça keçe. Halı karolarının ek yerleri ayrıca dikiş izi olarak işlenir
        /// (bkz. BuildFeltCraftDetails).
        /// </summary>
        private static Material CreateCarpetMaterial()
        {
            return FinalOfficeFelt.CreateMaterial(new Color(0.29f, 0.33f, 0.40f), 0.05f);
        }

        private static Material CreateMonitorScreenMaterial()
        {
            Material mat = FinalOfficeFelt.CreateMaterial(Color.white, 0.22f, 0f, new Color(0.86f, 0.91f, 0.98f) * 1.15f);
            // Ekran da keçe aplike: arayüz okunur kalsın diye lif izi daha hafif
            Texture2D tex = AssignTexture(mat, GetMonitorScreenTexture(), Vector2.one, 0.45f);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
            return mat;
        }

        /// <summary>
        /// Gerçek ama markasız bir kurumsal uygulama ekranı: pencere başlığı, arama çubuğu, sol menü (seçili "Görevler"),
        /// dört KPI kartı, gecikmiş satırı kırmızıya boyanmış bir görev tablosu, aşağı giden bir çizgi grafik ve
        /// görev çubuğu. Pencerenin kenarından kahramanın çayır duvar kâğıdı görünür. Komşu ekranlar da aynı dokuyu kullanır.
        /// </summary>
        private static Texture2D GetMonitorScreenTexture()
        {
            if (_screenTex != null) return _screenTex;

            const int w = 512;
            const int h = 288;
            Color[] px = new Color[w * h];
            System.Random rng = new System.Random(47);

            // Duvar kâğıdı: çayır, tepe, gök (kahramanın kendi seçimi)
            Color skyTop = new Color(0.46f, 0.66f, 0.84f);
            Color skyLow = new Color(0.74f, 0.85f, 0.92f);
            Color grass = new Color(0.40f, 0.60f, 0.32f);
            Color hill = new Color(0.33f, 0.53f, 0.30f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float hillY = 96f + Mathf.Sin(x * 0.018f) * 14f;
                    Color c = y < hillY - 20f ? grass : (y < hillY ? hill : Color.Lerp(skyLow, skyTop, (y - hillY) / (h - hillY)));
                    px[y * w + x] = c;
                }
            }

            // Görev çubuğu
            Fill(px, w, 0, 0, w, 16, new Color(0.14f, 0.16f, 0.19f));
            Color[] iconCols =
            {
                new Color(0.40f, 0.56f, 0.74f), new Color(0.42f, 0.62f, 0.56f), new Color(0.80f, 0.66f, 0.40f),
                new Color(0.58f, 0.60f, 0.64f), new Color(0.48f, 0.52f, 0.70f), new Color(0.70f, 0.48f, 0.46f)
            };
            for (int i = 0; i < iconCols.Length; i++)
            {
                int ix = 206 + i * 18;
                Fill(px, w, ix, 3, ix + 10, 13, iconCols[i]);
            }
            Fill(px, w, 206, 1, 216, 2, new Color(0.62f, 0.72f, 0.84f)); // etkin uygulama çizgisi
            Fill(px, w, 470, 9, 500, 11, new Color(0.78f, 0.80f, 0.84f));
            Fill(px, w, 474, 4, 496, 6, new Color(0.56f, 0.58f, 0.62f));

            // Pencere gölgesi + gövde
            Fill(px, w, 19, 21, 503, 275, new Color(0.10f, 0.12f, 0.14f));
            Fill(px, w, 16, 24, 500, 278, new Color(0.96f, 0.97f, 0.98f));

            // Başlık çubuğu
            Fill(px, w, 16, 262, 500, 278, new Color(0.22f, 0.29f, 0.38f));
            Fill(px, w, 22, 266, 30, 274, new Color(0.52f, 0.70f, 0.86f));
            Fill(px, w, 36, 268, 122, 272, new Color(0.76f, 0.81f, 0.87f));
            Fill(px, w, 468, 269, 476, 271, new Color(0.80f, 0.84f, 0.88f));
            Outline(px, w, 480, 266, 488, 274, new Color(0.80f, 0.84f, 0.88f));
            Fill(px, w, 491, 266, 497, 274, new Color(0.74f, 0.42f, 0.42f));

            // Araç çubuğu: arama kutusu, bildirim zili rozeti, avatar
            Fill(px, w, 100, 244, 500, 262, new Color(0.92f, 0.93f, 0.95f));
            Fill(px, w, 130, 247, 320, 259, Color.white);
            Outline(px, w, 130, 247, 320, 259, new Color(0.80f, 0.83f, 0.87f));
            Fill(px, w, 136, 252, 190, 254, new Color(0.78f, 0.80f, 0.84f));
            Disc(px, w, h, 452, 253, 5, new Color(0.62f, 0.66f, 0.72f));
            Disc(px, w, h, 458, 258, 3, new Color(0.84f, 0.30f, 0.30f));
            Disc(px, w, h, 476, 253, 7, new Color(0.52f, 0.60f, 0.70f));

            // Sol menü
            Fill(px, w, 16, 24, 100, 262, new Color(0.18f, 0.22f, 0.29f));
            Fill(px, w, 24, 246, 70, 252, new Color(0.70f, 0.76f, 0.84f));
            for (int i = 0; i < 8; i++)
            {
                int y = 222 - i * 22;
                if (i == 2)
                {
                    Fill(px, w, 16, y - 6, 100, y + 14, new Color(0.27f, 0.36f, 0.50f));
                    Fill(px, w, 16, y - 6, 19, y + 14, new Color(0.46f, 0.68f, 0.88f));
                }
                Fill(px, w, 26, y, 34, y + 8, new Color(0.55f, 0.62f, 0.72f));
                Fill(px, w, 40, y + 3, 84 - (i % 3) * 9, y + 5, new Color(0.64f, 0.70f, 0.78f));
                if (i == 0 || i == 2) Disc(px, w, h, 91, y + 4, 4, new Color(0.84f, 0.30f, 0.30f));
            }

            // İçerik başlığı
            Fill(px, w, 112, 228, 232, 235, new Color(0.24f, 0.27f, 0.32f));
            Fill(px, w, 112, 219, 186, 222, new Color(0.66f, 0.69f, 0.74f));
            Fill(px, w, 430, 222, 492, 236, new Color(0.30f, 0.46f, 0.66f));       // "Yeni" butonu
            Fill(px, w, 444, 228, 478, 230, new Color(0.86f, 0.90f, 0.95f));

            // KPI kartları
            Color[] kpi =
            {
                new Color(0.32f, 0.50f, 0.70f), new Color(0.34f, 0.58f, 0.56f),
                new Color(0.82f, 0.62f, 0.32f), new Color(0.78f, 0.36f, 0.36f)
            };
            for (int i = 0; i < 4; i++)
            {
                int x0 = 112 + i * 96;
                Fill(px, w, x0, 178, x0 + 88, 212, Color.white);
                Outline(px, w, x0, 178, x0 + 88, 212, new Color(0.86f, 0.88f, 0.91f));
                Fill(px, w, x0 + 6, 203, x0 + 46, 206, new Color(0.66f, 0.69f, 0.74f));
                Fill(px, w, x0 + 6, 189, x0 + 40 + (i * 7) % 18, 197, new Color(0.22f, 0.25f, 0.30f));
                Fill(px, w, x0 + 6, 182, x0 + 82, 184, new Color(0.92f, 0.93f, 0.95f));
                Fill(px, w, x0 + 6, 182, x0 + 20 + (i * 23) % 60, 184, kpi[i]);
            }

            // Görev tablosu
            Fill(px, w, 112, 32, 380, 172, Color.white);
            Outline(px, w, 112, 32, 380, 172, new Color(0.86f, 0.88f, 0.91f));
            Fill(px, w, 113, 160, 379, 171, new Color(0.91f, 0.93f, 0.95f));
            int[] colX = { 120, 196, 268, 336 };
            for (int c = 0; c < colX.Length; c++) Fill(px, w, colX[c], 164, colX[c] + 30, 167, new Color(0.46f, 0.50f, 0.56f));
            Color[] pills = { new Color(0.56f, 0.74f, 0.60f), new Color(0.90f, 0.76f, 0.46f), new Color(0.88f, 0.52f, 0.52f) };
            for (int r = 0; r < 10; r++)
            {
                int y0 = 148 - r * 12;
                bool overdue = r == 2 || r == 6;
                Color rowBg = overdue ? new Color(0.99f, 0.91f, 0.91f) : (r % 2 == 0 ? Color.white : new Color(0.975f, 0.98f, 0.985f));
                Fill(px, w, 113, y0, 379, y0 + 12, rowBg);
                Fill(px, w, 113, y0, 379, y0 + 1, new Color(0.92f, 0.93f, 0.95f));
                Fill(px, w, colX[0], y0 + 5, colX[0] + 34 + rng.Next(0, 30), y0 + 7, new Color(0.30f, 0.33f, 0.38f));
                Fill(px, w, colX[1], y0 + 5, colX[1] + 20 + rng.Next(0, 34), y0 + 7, new Color(0.60f, 0.63f, 0.68f));
                Fill(px, w, colX[2], y0 + 5, colX[2] + 24 + rng.Next(0, 18), y0 + 7, new Color(0.60f, 0.63f, 0.68f));
                Color pill = overdue ? pills[2] : pills[rng.Next(0, 2)];
                Fill(px, w, colX[3], y0 + 3, colX[3] + 34, y0 + 9, pill);
            }

            // Sağ kart: aşağı giden verimlilik çizgisi, kesik hedef çizgisi, altında küçük çubuklar
            Fill(px, w, 388, 32, 492, 172, Color.white);
            Outline(px, w, 388, 32, 492, 172, new Color(0.86f, 0.88f, 0.91f));
            Fill(px, w, 394, 162, 440, 165, new Color(0.46f, 0.50f, 0.56f));
            for (int g = 0; g < 5; g++) Fill(px, w, 394, 70 + g * 20, 486, 71 + g * 20, new Color(0.93f, 0.94f, 0.95f));
            for (int x = 394; x < 486; x += 6) Fill(px, w, x, 136, x + 3, 137, new Color(0.84f, 0.64f, 0.34f));
            float[] pts = { 126f, 130f, 118f, 121f, 108f, 112f, 98f, 92f, 96f, 82f };
            for (int i = 0; i < pts.Length - 1; i++)
            {
                int xa = 396 + i * 10;
                DrawLine(px, w, h, xa, (int)pts[i], xa + 10, (int)pts[i + 1], new Color(0.30f, 0.48f, 0.70f), 1);
            }
            for (int b = 0; b < 8; b++)
            {
                int bx = 398 + b * 11;
                Fill(px, w, bx, 38, bx + 7, 42 + (b * 5 + 3) % 18, new Color(0.62f, 0.72f, 0.84f));
            }

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(px);
            tex.Apply();
            _screenTex = tex;
            return tex;
        }

        /// <summary>
        /// Bulutlu akşamüstü göğü, kesilip üst üste dikilmiş keçe şeritlerden: altta şehir pusu, ufukta soluk şeftali bir
        /// şerit, üstte tırtıllı kenarlı gri-leylak bulut katmanları ve koyu arduvaz mavisi tepe. Her üst katman alttakinin
        /// üzerine biner ve kenarının altına ince bir kalınlık gölgesi düşürür (keçe kalınlığı).
        /// </summary>
        private static Texture2D CreateDuskSkyTexture()
        {
            const int w = 512;
            const int h = 256;
            Color[] layerCol =
            {
                new Color(0.24f, 0.23f, 0.27f),   // şehir pusu (alt)
                new Color(0.31f, 0.29f, 0.32f),   // pus üstü
                new Color(0.66f, 0.52f, 0.44f),   // ufuk: soluk şeftali
                new Color(0.47f, 0.42f, 0.45f),   // alçak bulut: gül-gri
                new Color(0.35f, 0.36f, 0.43f),   // bulut gövdesi: gri-leylak
                new Color(0.25f, 0.27f, 0.34f),   // üst bulut
                new Color(0.17f, 0.19f, 0.25f)    // tepe: arduvaz mavisi
            };
            float[] baseV = { 0f, 0.30f, 0.37f, 0.44f, 0.52f, 0.64f, 0.79f };
            float[] bumpAmp = { 0f, 0.012f, 0.006f, 0.030f, 0.040f, 0.036f, 0.030f };
            float[] bumpFreq = { 0f, 9f, 5f, 7f, 5f, 4f, 3f };
            float[] bumpPhase = { 0f, 0.4f, 1.1f, 2.3f, 0.7f, 1.9f, 3.1f };

            Color[] px = new Color[w * h];
            float[] edge = new float[layerCol.Length];
            float shadowV = 3f / h;
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w;
                for (int i = 0; i < layerCol.Length; i++)
                {
                    // Makasla kesilmiş bulut kenarı: yan yana yarım daireler (|sin|) + hafif el titremesi
                    float scallop = Mathf.Abs(Mathf.Sin(u * Mathf.PI * bumpFreq[i] * 2f + bumpPhase[i]));
                    float wobble = Mathf.Sin(u * 61f + i * 3.7f) * 0.004f;
                    edge[i] = baseV[i] + scallop * bumpAmp[i] + (i > 0 ? wobble : 0f);
                }
                for (int y = 0; y < h; y++)
                {
                    float v = (float)y / (h - 1);
                    int layer = 0;
                    for (int i = layerCol.Length - 1; i >= 0; i--)
                    {
                        if (v >= edge[i]) { layer = i; break; }
                    }
                    Color c = layerCol[layer];
                    // Üstteki keçe katmanının kenarı hemen altına kalınlık gölgesi düşürür
                    if (layer + 1 < layerCol.Length)
                    {
                        float d = edge[layer + 1] - v;
                        if (d >= 0f && d < shadowV) c *= Mathf.Lerp(0.78f, 0.95f, d / shadowV);
                    }
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "FeltDuskSky";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Toplantı tahtası: yarım silinmiş izler, oklarla bağlı kutular, kırmızıyla çevrilmiş bir tarih.</summary>
        private static Material CreateWhiteboardMaterial()
        {
            const int w = 256;
            const int h = 144;
            Color[] px = new Color[w * h];
            Color board = new Color(0.94f, 0.95f, 0.95f);
            for (int i = 0; i < px.Length; i++) px[i] = board;

            Color ghost = new Color(0.86f, 0.87f, 0.88f);
            Color blue = new Color(0.20f, 0.30f, 0.56f);
            Color black = new Color(0.18f, 0.19f, 0.21f);
            Color red = new Color(0.70f, 0.22f, 0.22f);

            // Silinmiş eski toplantıların gölgeleri
            for (int i = 0; i < 6; i++) DrawLine(px, w, h, 20 + i * 30, 30 + i * 9, 70 + i * 28, 40 + i * 7, ghost, 3);

            // Akış: üç kutu, oklar
            Outline2(px, w, 18, 92, 70, 120, blue);
            Outline2(px, w, 98, 92, 150, 120, blue);
            Outline2(px, w, 178, 92, 230, 120, blue);
            DrawLine(px, w, h, 72, 106, 96, 106, black, 1);
            DrawLine(px, w, h, 90, 111, 96, 106, black, 1);
            DrawLine(px, w, h, 90, 101, 96, 106, black, 1);
            DrawLine(px, w, h, 152, 106, 176, 106, black, 1);
            DrawLine(px, w, h, 170, 111, 176, 106, black, 1);
            DrawLine(px, w, h, 170, 101, 176, 106, black, 1);
            for (int b = 0; b < 3; b++)
            {
                int bx = 26 + b * 80;
                Fill(px, w, bx, 108, bx + 30, 110, black);
                Fill(px, w, bx, 101, bx + 20, 103, black);
            }

            // Kırmızı daire (son tarih)
            for (int a = 0; a < 360; a += 3)
            {
                float r = a * Mathf.Deg2Rad;
                int cx = 204 + Mathf.RoundToInt(Mathf.Cos(r) * 30f);
                int cy = 106 + Mathf.RoundToInt(Mathf.Sin(r) * 20f);
                Fill(px, w, cx, cy, cx + 2, cy + 2, red);
            }

            // Madde işaretli satırlar
            for (int l = 0; l < 5; l++)
            {
                int y = 66 - l * 11;
                Fill(px, w, 22, y, 26, y + 4, black);
                for (int x = 32; x < 32 + 60 + (l * 23) % 70; x += 4)
                {
                    int wob = (x / 4 + l) % 3 == 0 ? 1 : 0;
                    Fill(px, w, x, y + wob, x + 3, y + 2 + wob, l == 1 ? red : blue);
                }
            }

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(px);
            tex.Apply();
            Material mat = FinalOfficeFelt.CreateMaterial(Color.white, 0.45f);
            AssignTexture(mat, tex, Vector2.one);
            return mat;
        }

        // ---- küçük piksel çizim yardımcıları ----

        private static void Fill(Color[] px, int w, int x0, int y0, int x1, int y1, Color c)
        {
            int h = px.Length / w;
            x0 = Mathf.Clamp(x0, 0, w); x1 = Mathf.Clamp(x1, 0, w);
            y0 = Mathf.Clamp(y0, 0, h); y1 = Mathf.Clamp(y1, 0, h);
            for (int y = y0; y < y1; y++)
            {
                int row = y * w;
                for (int x = x0; x < x1; x++) px[row + x] = c;
            }
        }

        private static void Outline(Color[] px, int w, int x0, int y0, int x1, int y1, Color c)
        {
            Fill(px, w, x0, y0, x1, y0 + 1, c);
            Fill(px, w, x0, y1 - 1, x1, y1, c);
            Fill(px, w, x0, y0, x0 + 1, y1, c);
            Fill(px, w, x1 - 1, y0, x1, y1, c);
        }

        private static void Outline2(Color[] px, int w, int x0, int y0, int x1, int y1, Color c)
        {
            Fill(px, w, x0, y0, x1, y0 + 2, c);
            Fill(px, w, x0, y1 - 2, x1, y1, c);
            Fill(px, w, x0, y0, x0 + 2, y1, c);
            Fill(px, w, x1 - 2, y0, x1, y1, c);
        }

        private static void Disc(Color[] px, int w, int h, int cx, int cy, int r, Color c)
        {
            for (int y = cy - r; y <= cy + r; y++)
            {
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    int dx = x - cx, dy = y - cy;
                    if (dx * dx + dy * dy <= r * r) px[y * w + x] = c;
                }
            }
        }

        private static void DrawLine(Color[] px, int w, int h, int x0, int y0, int x1, int y1, Color c, int thick)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), 1);
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                Fill(px, w, x - thick / 2, y - thick / 2, x - thick / 2 + Mathf.Max(1, thick), y - thick / 2 + Mathf.Max(1, thick), c);
            }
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

            Material mat = FinalOfficeFelt.CreateMaterial(Color.white, 0.3f);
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

            Material mat = FinalOfficeFelt.CreateMaterial(Color.white, 0.08f);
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

            Material mat = FinalOfficeFelt.CreateMaterial(Color.white, 0.08f);
            AssignTexture(mat, tex, Vector2.one);
            return mat;
        }

        /// <summary>
        /// Resmi keçe aplikeye çevirip (net kenarlı büyütme + lif izi) malzemeye verir; dönen doku ışıma haritası için de
        /// kullanılmalıdır. Malzeme dünya ölçekli lif UV'sinden çıkarılır (resim kendi UV'siyle kalır).
        /// </summary>
        private static Texture2D AssignTexture(Material mat, Texture2D source, Vector2 scale, float feltStrength = 1f)
        {
            Texture2D tex = FinalOfficeFelt.Feltify(source, feltStrength);
            FinalOfficeFelt.MarkAsPicture(mat);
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
            return tex;
        }
    }
}
