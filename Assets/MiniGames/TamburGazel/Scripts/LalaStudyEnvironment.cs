using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.TamburGazel
{
    /// <summary>
    /// Lala'nın dershanesini kurar: Blender mekânını (LalaStudy) yükler, işaretçi konumlarını okur,
    /// gün ışığını (cumbadan güneş, kısık kandiller; StoryTimeOfDay) ekler. Mekân yüklenemezse basit bir yedek oda kurar.
    /// Not: FBX eksen dönüşümü nedeniyle işaretçi rotasyonlarına güvenilmez; yönler hep iki nokta arasından hesaplanır.
    /// </summary>
    public class LalaStudyEnvironment : MonoBehaviour
    {
        public const string LocationName = "LalaStudy";

        public static readonly Color DuskSkyColor = new Color(0.12f, 0.09f, 0.23f, 1f);

        /// <summary>Hikâye gün saati: Chapter I'de Ahır ve Mabeyn'den sonra, kuşluk vakti (geç sabah) — cumbadan gün ışığı.</summary>
        public const StoryTimeOfDay.Stage TimeOfDay = StoryTimeOfDay.Stage.LateMorning;
        public static StoryTimeOfDay.Preset TimeOfDayPreset => StoryTimeOfDay.Get(TimeOfDay);
        private const float InteriorAmbient = 0.5f;   // dış ortam ışığının odaya düşen payı
        private static readonly Color FlameColor = new Color(1f, 0.66f, 0.34f, 1f);

        public Vector3 MusicSeat { get; private set; }
        public Vector3 LalaSeat { get; private set; }
        public Vector3 WritingSeat { get; private set; }
        public Vector3 PaperCenter { get; private set; }
        public Vector3 PaperView { get; private set; }
        public Transform Tambur { get; private set; }
        public bool UsingFallback { get; private set; }

        /// <summary>Odanın kapısı (zemin hizasında): oyuncu buraya yürüyünce odadan çıkılır (MK_Exit).</summary>
        public Vector3 ExitPoint { get; private set; }
        /// <summary>Kapının hemen içi (MK_PlayerSpawn); kapı yönünü bulmak için.</summary>
        public Vector3 DoorInside { get; private set; }

        private class FlickerLight
        {
            public Light Light;
            public float BaseIntensity;
            public float Seed;
        }

        private readonly List<FlickerLight> _lights = new List<FlickerLight>();

        public void Build()
        {
            if (!TryLoadLocation())
            {
                BuildFallbackRoom();
            }

            SetupDaylight();
            CreateLights();
        }

        // ------------------------------------------------------------------
        // Mekân
        // ------------------------------------------------------------------
        private bool TryLoadLocation()
        {
            LoadedLocation loc = LocationLoader.Load(LocationName, transform);
            if (loc == null || loc.Root == null)
            {
                return false;
            }

            Transform music = loc.Marker("MusicSeat");
            Transform lala = loc.Marker("NPC_Lala");
            if (music == null || lala == null)
            {
                // LocationLoader, model bulunamazsa boş bir "_MISSING" nesnesi döndürür.
                Destroy(loc.Root);
                return false;
            }

            MusicSeat = music.position;
            LalaSeat = lala.position;

            Transform writing = loc.Marker("WritingSeat");
            Transform paperView = loc.Marker("PaperView");
            Transform paper = loc.Find("Paper");

            PaperCenter = paper != null
                ? RendererCenter(paper)
                : (paperView != null ? paperView.position - Vector3.up * 0.6f : LalaSeat + Vector3.up * 0.4f);

            WritingSeat = writing != null ? writing.position : PaperCenter + (MusicSeat - LalaSeat).normalized * 0.9f - Vector3.up * 0.28f;
            PaperView = paperView != null ? paperView.position : PaperCenter + Vector3.up * 0.6f;

            Transform exit = loc.Marker("Exit");
            Transform inside = loc.Marker("PlayerSpawn");
            DoorInside = inside != null ? inside.position : (exit != null ? exit.position : MusicSeat);
            ExitPoint = exit != null ? exit.position : DoorInside;
            DoorInside = new Vector3(DoorInside.x, 0f, DoorInside.z);
            ExitPoint = new Vector3(ExitPoint.x, 0f, ExitPoint.z);

            Tambur = loc.Find("Tambur");
            if (Tambur != null)
            {
                foreach (Collider c in Tambur.GetComponentsInChildren<Collider>(true))
                {
                    c.enabled = false;
                }
            }

            UsingFallback = false;
            return true;
        }

        private static Vector3 RendererCenter(Transform t)
        {
            Renderer r = t.GetComponent<Renderer>();
            if (r == null) r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }

        private void BuildFallbackRoom()
        {
            UsingFallback = true;

            GameObject rootGo = new GameObject("FallbackStudy_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            Material floor = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.30f, 0.20f), 0.20f);
            Material plaster = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.55f, 0.45f), 0.08f);
            Material woodDark = TrainingVisualUtils.CreateMaterial(new Color(0.25f, 0.15f, 0.09f), 0.25f);
            Material rugRed = TrainingVisualUtils.CreateMaterial(new Color(0.50f, 0.12f, 0.12f), 0.05f);
            Material clothRed = TrainingVisualUtils.CreateMaterial(new Color(0.60f, 0.16f, 0.14f), 0.10f);
            Material clothGreen = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.34f, 0.24f), 0.10f);
            Material clothBlue = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.22f, 0.42f), 0.10f);
            Material paperMat = TrainingVisualUtils.CreateMaterial(new Color(0.93f, 0.89f, 0.76f), 0.05f);
            Material inkMat = TrainingVisualUtils.CreateMaterial(new Color(0.05f, 0.05f, 0.07f), 0.5f);
            Color sky = TimeOfDayPreset.SkyColor;
            Material windowMat = TrainingVisualUtils.CreateMaterial(sky, 0.6f, 0f, sky * 1.4f);

            // Kabuk: 8 x 7 m oda, 3.8 m tavan
            TrainingVisualUtils.CreatePart("Floor", PrimitiveType.Cube, root, new Vector3(0f, -0.1f, 0f), Vector3.zero, new Vector3(8.6f, 0.2f, 7.6f), floor);
            TrainingVisualUtils.CreatePart("Ceiling", PrimitiveType.Cube, root, new Vector3(0f, 3.9f, 0f), Vector3.zero, new Vector3(8.6f, 0.2f, 7.6f), woodDark);
            TrainingVisualUtils.CreatePart("WallW", PrimitiveType.Cube, root, new Vector3(-4.125f, 1.9f, 0f), Vector3.zero, new Vector3(0.25f, 3.8f, 7.0f), plaster);
            TrainingVisualUtils.CreatePart("WallE", PrimitiveType.Cube, root, new Vector3(4.125f, 1.9f, 0f), Vector3.zero, new Vector3(0.25f, 3.8f, 7.0f), plaster);
            TrainingVisualUtils.CreatePart("WallS", PrimitiveType.Cube, root, new Vector3(0f, 1.9f, -3.625f), Vector3.zero, new Vector3(8.5f, 3.8f, 0.25f), plaster);
            TrainingVisualUtils.CreatePart("WallN", PrimitiveType.Cube, root, new Vector3(0f, 1.9f, 3.625f), Vector3.zero, new Vector3(8.5f, 3.8f, 0.25f), plaster);
            TrainingVisualUtils.CreatePart("Window", PrimitiveType.Cube, root, new Vector3(0f, 1.8f, 3.49f), Vector3.zero, new Vector3(3.6f, 1.6f, 0.02f), windowMat);
            for (int i = 0; i < 3; i++)
            {
                TrainingVisualUtils.CreatePart("WindowPost_" + i, PrimitiveType.Cube, root,
                    new Vector3(-0.9f + i * 0.9f, 1.8f, 3.47f), Vector3.zero, new Vector3(0.08f, 1.6f, 0.04f), woodDark);
            }
            for (int i = 0; i < 5; i++)
            {
                TrainingVisualUtils.CreatePart("Beam_" + i, PrimitiveType.Cube, root,
                    new Vector3(0f, 3.69f, -2.8f + i * 1.4f), Vector3.zero, new Vector3(8f, 0.22f, 0.2f), woodDark);
            }

            // Müzik köşesi
            TrainingVisualUtils.CreatePart("RugMusic", PrimitiveType.Cube, root, new Vector3(-2.4f, 0.01f, 0.2f), Vector3.zero, new Vector3(3f, 0.02f, 3.8f), rugRed);
            TrainingVisualUtils.CreatePart("MusicCushion", PrimitiveType.Cube, root, new Vector3(-2.4f, 0.09f, -0.8f), Vector3.zero, new Vector3(0.75f, 0.18f, 0.75f), clothRed);
            TrainingVisualUtils.CreatePart("LalaCushion", PrimitiveType.Cube, root, new Vector3(-2.4f, 0.10f, 1.25f), Vector3.zero, new Vector3(1.0f, 0.2f, 1.0f), clothGreen);
            TrainingVisualUtils.CreatePart("LalaBolster", PrimitiveType.Cube, root, new Vector3(-2.4f, 0.45f, 1.78f), new Vector3(10f, 0f, 0f), new Vector3(0.9f, 0.5f, 0.2f), clothBlue);

            // Yazı köşesi
            TrainingVisualUtils.CreatePart("DeskTop", PrimitiveType.Cube, root, new Vector3(2.3f, 0.40f, 0.3f), Vector3.zero, new Vector3(1.0f, 0.04f, 0.6f), woodDark);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    TrainingVisualUtils.CreatePart("DeskLeg", PrimitiveType.Cube, root,
                        new Vector3(2.3f + sx * 0.44f, 0.19f, 0.3f + sz * 0.24f), Vector3.zero, new Vector3(0.05f, 0.38f, 0.05f), woodDark);
                }
            }
            TrainingVisualUtils.CreatePart("Paper", PrimitiveType.Cube, root, new Vector3(2.3f, 0.424f, 0.25f), Vector3.zero, new Vector3(0.30f, 0.004f, 0.40f), paperMat);
            TrainingVisualUtils.CreatePart("Inkwell", PrimitiveType.Cylinder, root, new Vector3(2.68f, 0.45f, 0.38f), Vector3.zero, new Vector3(0.08f, 0.03f, 0.08f), inkMat);
            TrainingVisualUtils.CreatePart("WritingCushion", PrimitiveType.Cube, root, new Vector3(2.3f, 0.07f, -0.7f), Vector3.zero, new Vector3(0.7f, 0.14f, 0.6f), clothBlue);

            // Basit tambur (oyuncunun önünde)
            GameObject tamburGo = new GameObject("Tambur");
            tamburGo.transform.SetParent(root, false);
            tamburGo.transform.localPosition = new Vector3(-2.4f, 0.55f, -0.55f);
            tamburGo.transform.localEulerAngles = new Vector3(-25f, 0f, -60f);
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Sphere, tamburGo.transform, Vector3.zero, Vector3.zero, new Vector3(0.42f, 0.46f, 0.25f), woodDark);
            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cube, tamburGo.transform, new Vector3(0f, 0.58f, 0f), Vector3.zero, new Vector3(0.04f, 0.95f, 0.035f), woodDark);
            Tambur = tamburGo.transform;

            MusicSeat = new Vector3(-2.4f, 0.19f, -0.8f);
            LalaSeat = new Vector3(-2.4f, 0.21f, 1.25f);
            WritingSeat = new Vector3(2.3f, 0.14f, -0.7f);
            PaperCenter = new Vector3(2.3f, 0.424f, 0.25f);
            PaperView = new Vector3(2.3f, 1.02f, 0.25f);
            // Yedek odanın kapısı yok: güney duvarının dibindeki nokta çıkış sayılır.
            DoorInside = new Vector3(-2.5f, 0f, -2.6f);
            ExitPoint = new Vector3(-2.5f, 0f, -3.15f);
        }

        // ------------------------------------------------------------------
        // Işık / atmosfer
        // ------------------------------------------------------------------
        /// <summary>
        /// Gün ışığı (StoryTimeOfDay): oda ortam ışığı dışarının kısılmış hali; güneş kuzeydeki cumbanın açıklığından
        /// odaya doğru girer (gölgeli, duvarlar keser). Kandiller gündüz neredeyse sönük.
        /// </summary>
        private void SetupDaylight()
        {
            StoryTimeOfDay.Preset p = TimeOfDayPreset;
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.08f;   // keçe: yansıma yok

            Light sun = null;
            Light[] existing = FindObjectsByType<Light>();
            foreach (Light l in existing)
            {
                if (l.type != LightType.Directional) continue;
                if (sun == null) sun = l;
                else l.enabled = false;
            }
            if (sun == null)
            {
                GameObject sunGo = new GameObject("LS_WindowSun");
                sunGo.transform.SetParent(transform, false);
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            // Cumba kuzey duvarda (Lala'nın arkası): ışık cumbadan müzik köşesine / kapıya doğru.
            Vector3 inward = Flat(MusicSeat - LalaSeat);
            StoryTimeOfDay.ApplyInterior(p, InteriorAmbient, sun, inward, 0.9f);
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;
        }

        private void CreateLights()
        {
            Vector3 up = Vector3.up;

            // Müzik köşesi ekseni (oyuncu -> Lala)
            Vector3 musicFwd = Flat(LalaSeat - MusicSeat);
            Vector3 musicLeft = -Vector3.Cross(up, musicFwd);
            Vector3 musicMid = (MusicSeat + LalaSeat) * 0.5f;

            // Yazı köşesi ekseni (minder -> kâğıt)
            Vector3 deskFwd = Flat(PaperCenter - WritingSeat);
            Vector3 deskLeft = -Vector3.Cross(up, deskFwd);
            Vector3 deskRight = -deskLeft;

            // 1) Müzik halısının üstünde asılı kandil
            AddFlameLight("Lamp_Music", musicMid + up * 2.25f, 2.6f, 6.0f, true);
            // 2) Lala'nın yanındaki şamdan
            AddFlameLight("Candle_Lala", LalaSeat + musicLeft * 0.95f + up * 1.05f, 1.4f, 3.2f, false);
            // 3) Yazı rahlesi üstündeki kandil
            AddFlameLight("Lamp_Desk", PaperCenter + up * 2.1f, 1.9f, 5.0f, false);
            // 4) Masadaki mum (kâğıdın solunda)
            AddFlameLight("Candle_Desk", PaperCenter + deskLeft * 0.35f - deskFwd * 0.12f + up * 0.20f, 1.1f, 2.4f, false);
            // 5) Mangal közü (yazı minderinin sağ-arkası, alçak ve kızıl)
            Light brazier = AddFlameLight("Brazier", WritingSeat + deskRight * 0.95f - deskFwd * 1.6f + up * 0.6f, 1.2f, 3.5f, false);
            brazier.color = new Color(1f, 0.45f, 0.20f, 1f);
            // 6) Oda ortasında asılı kandil
            AddFlameLight("Lamp_Center", (musicMid + PaperCenter) * 0.5f + up * 2.2f, 1.3f, 5.5f, false);

            // Gündüz: kandil ve mumlar kısık (yalnızca sıcak birer vurgu), mangal közü biraz daha canlı kalır.
            float lampK = StoryTimeOfDay.LampFactor(TimeOfDayPreset, 0.2f);
            float coalK = StoryTimeOfDay.LampFactor(TimeOfDayPreset, 0.6f);
            for (int i = 0; i < _lights.Count; i++)
            {
                FlickerLight f = _lights[i];
                f.BaseIntensity *= f.Light == brazier ? coalK : lampK;
                if (f.Light != null && f.Light != brazier) f.Light.shadows = LightShadows.None; // gölgeyi güneş verir
            }
        }

        private Light AddFlameLight(string name, Vector3 position, float intensity, float range, bool shadows)
        {
            GameObject go = new GameObject("Light_" + name);
            go.transform.SetParent(transform, false);
            go.transform.position = position;

            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = FlameColor;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;

            _lights.Add(new FlickerLight { Light = light, BaseIntensity = intensity, Seed = Random.value * 100f });
            return light;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        private void Update()
        {
            float t = Time.time;
            for (int i = 0; i < _lights.Count; i++)
            {
                FlickerLight f = _lights[i];
                if (f.Light == null) continue;
                float n = Mathf.PerlinNoise(f.Seed, t * 2.3f) * 0.6f + Mathf.PerlinNoise(f.Seed + 7.1f, t * 7.7f) * 0.4f;
                f.Light.intensity = f.BaseIntensity * Mathf.Lerp(0.82f, 1.12f, n);
            }
        }
    }
}
