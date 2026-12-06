using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.DivanCall;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.PrinceRoom
{
    /// <summary>
    /// Şehzadenin odasını kurar: Blender mekânını (PrinceRoom) yükler, işaretçi konumlarını okur, gece ışıklandırmasını
    /// (titreyen sıcak kandiller + pencerelerden soğuk ay ışığı) ekler. Mekân yüklenemezse basit bir yedek oda kurar.
    /// Not: FBX eksen dönüşümü nedeniyle işaretçi rotasyonlarına güvenilmez; yönler hep iki nokta arasından hesaplanır.
    /// </summary>
    public class PrinceRoomEnvironment : MonoBehaviour
    {
        public const string LocationName = "PrinceRoom";

        public static readonly Color NightColor = new Color(0.025f, 0.03f, 0.065f, 1f);
        private static readonly Color AmbientColor = new Color(0.055f, 0.058f, 0.105f, 1f);
        private static readonly Color FlameColor = new Color(1f, 0.64f, 0.32f, 1f);
        private static readonly Color MoonColor = new Color(0.55f, 0.66f, 1f, 1f);

        public Vector3 Spawn { get; private set; }
        public Vector3 LalaPos { get; private set; }
        public Vector3 LalaLeave { get; private set; }
        public Vector3 BedEye { get; private set; }
        public Vector3 BedLook { get; private set; }
        public Vector3 BedApproach { get; private set; }
        public Vector3 BedCenter { get; private set; }
        public Vector3 DoorHinge { get; private set; }
        public Vector3 DoorClosedCenter { get; private set; }
        public Vector3 WindowCenter { get; private set; }
        /// <summary>Pencerenin baktığı dış yön (yatay, birim). Oda içinden dışarı.</summary>
        public Vector3 WindowOutward { get; private set; } = Vector3.right;
        public Vector3 CenterLampPos { get; private set; }
        public Transform Door { get; private set; }
        public Transform ToyHorse { get; private set; }
        public Transform WoodenSword { get; private set; }
        public bool UsingFallback { get; private set; }

        private Vector3 _moonEast;
        private Vector3 _moonFloor;
        private Vector3 _moonNiche;
        private readonly List<Vector3> _lampPositions = new List<Vector3>();
        private readonly List<string> _lampNames = new List<string>();

        private class FlickerLight
        {
            public Light Light;
            public float BaseIntensity;
            public float Seed;
        }

        private readonly List<FlickerLight> _flames = new List<FlickerLight>();
        private float _dim = 1f;
        private float _dimTarget = 1f;
        private float _dimSpeed = 1f;

        public void Build()
        {
            ChapterOneFelt.BeginScene();
            if (!TryLoadLocation())
            {
                BuildFallbackRoom();
            }

            ComputeWindowOutward();
            SetupNightAmbience();
            CreateLights();
            ApplyFelt();
        }

        // ------------------------------------------------------------------
        // Keçe diorama (Final ofisindeki keçe dünyasıyla aynı dil)
        // ------------------------------------------------------------------
        private Transform _rug;

        /// <summary>
        /// Odayı keçeye çevirir: boyalı yün paleti (hafif sıcak, kandil ışığında tatlı), halının üç katına el dikişi,
        /// yumuşak gölgeler ve düşük yansıma. Sonradan eklenen eşyalar için <see cref="FeltifyLate"/>.
        /// </summary>
        private void ApplyFelt()
        {
            ChapterOneFelt.Feltify(transform, FeltOptions());
            if (_rug != null)
            {
                Renderer r = _rug.GetComponent<Renderer>();
                if (r == null) r = _rug.GetComponentInChildren<Renderer>();
                FeltWorld.StitchBuilder st = new FeltWorld.StitchBuilder(0.03f, 0.02f, 0.007f);
                // PrinceRoom.py: 3.0x2.6 kırmızı, 2.6x2.2 mavi, 2.2x1.8 kırmızı katlar (üst kotlar tabandan 0.020/0.032/0.044)
                if (ChapterOneFelt.StitchLayeredRug(st, r, new[] { 3.0f, 2.6f, 2.2f }, new[] { 2.6f, 2.2f, 1.8f },
                        new[] { 0.020f, 0.032f, 0.044f }, 0.07f))
                {
                    st.Build("RugStitches", ChapterOneFelt.WorldHolder("PR_FeltStitches", transform), new Color(0.94f, 0.86f, 0.62f));
                }
            }
            ChapterOneFelt.KeepLightsSoft(gameObject, 0.55f, 0.08f);
        }

        private static FeltWorld.Options FeltOptions()
        {
            return ChapterOneFelt.Options(new Color(1f, 0.98f, 0.96f), 0.04f);
        }

        /// <summary>Sonradan sahneye eklenen eşyayı (ör. ağabeyin yayı) keçeye çevirir.</summary>
        public void FeltifyLate(Transform t)
        {
            ChapterOneFelt.Feltify(t, FeltOptions());
        }

        private void ComputeWindowOutward()
        {
            // Ay ışığı pencereden zemine düşer: zeminden pencereye yön = dışarı. Odalar eksen hizalı olduğundan
            // eksene yakınsa (25 derece) en yakın dünya eksenine oturt.
            Vector3 o = _moonEast - _moonFloor;
            o.y = 0f;
            if (o.sqrMagnitude < 0.01f) o = WindowCenter - (Spawn + BedApproach) * 0.5f;
            o = Flat(o);
            Vector3 axis = Mathf.Abs(o.x) > Mathf.Abs(o.z)
                ? new Vector3(Mathf.Sign(o.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(o.z));
            if (Vector3.Angle(o, axis) < 25f) o = axis;
            WindowOutward = o;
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

            Transform spawn = loc.Marker("PlayerSpawn");
            Transform bed = loc.Marker("Bed");
            if (spawn == null || bed == null)
            {
                // LocationLoader, model bulunamazsa boş bir "_MISSING" nesnesi döndürür.
                Destroy(loc.Root);
                return false;
            }

            Spawn = Ground(spawn.position);
            BedEye = bed.position;
            BedApproach = Ground(loc.MarkerPosition("BedApproach", Spawn + (BedEye - Spawn) * 0.7f));
            BedLook = loc.MarkerPosition("BedLook", BedEye + Vector3.up * 1f + Flat(BedEye - BedApproach) * 0.8f);
            LalaPos = Ground(loc.MarkerPosition("NPC_Lala", Spawn - Flat(BedApproach - Spawn) * 2.2f));
            LalaLeave = Ground(loc.MarkerPosition("LalaLeave", LalaPos - Flat(BedApproach - Spawn) * 1.1f));
            DoorHinge = Ground(loc.MarkerPosition("DoorHinge", LalaPos));
            DoorClosedCenter = loc.MarkerPosition("DoorClosed", LalaPos + Vector3.up);

            Transform yorgan = loc.Find("Yorgan");
            Transform bedMesh = loc.Find("Bed");
            BedCenter = yorgan != null ? RendererCenter(yorgan) : (bedMesh != null ? RendererCenter(bedMesh) : BedEye - Vector3.up * 0.3f);

            _moonEast = loc.MarkerPosition("Moon_East", BedApproach + Vector3.up * 2.2f);
            _moonFloor = loc.MarkerPosition("MoonFloor", BedApproach);
            _moonNiche = loc.MarkerPosition("Moon_Niche", BedLook);
            WindowCenter = _moonEast - Vector3.up * 0.55f;

            List<Transform> lamps = loc.FindAllWithPrefix("MK_Lamp_");
            for (int i = 0; i < lamps.Count; i++)
            {
                _lampPositions.Add(lamps[i].position);
                _lampNames.Add(lamps[i].name.Substring("MK_Lamp_".Length));
            }

            _rug = loc.Find("NC_Rug");
            Door = loc.Find("Door");
            ToyHorse = loc.Find("ToyHorse");
            WoodenSword = loc.Find("WoodenSword");

            // Oyuncaklar oyuncunun çarpışma yoklamasına takılmasın (kısa ve hareket ediyorlar).
            DisableColliders(ToyHorse);
            DisableColliders(WoodenSword);

            UsingFallback = false;
            return true;
        }

        private static void DisableColliders(Transform t)
        {
            if (t == null) return;
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
            }
        }

        private static Vector3 RendererCenter(Transform t)
        {
            Renderer r = t.GetComponent<Renderer>();
            if (r == null) r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }

        public static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        private static Vector3 Ground(Vector3 p)
        {
            p.y = 0f;
            return p;
        }

        private void BuildFallbackRoom()
        {
            UsingFallback = true;

            GameObject rootGo = new GameObject("FallbackPrinceRoom_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            Material floor = TrainingVisualUtils.CreateMaterial(new Color(0.40f, 0.29f, 0.19f), 0.2f);
            Material plaster = TrainingVisualUtils.CreateMaterial(new Color(0.72f, 0.63f, 0.50f), 0.08f);
            Material woodDark = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.18f, 0.10f), 0.25f);
            Material woodLight = TrainingVisualUtils.CreateMaterial(new Color(0.60f, 0.44f, 0.27f), 0.25f);
            Material quilt = TrainingVisualUtils.CreateMaterial(new Color(0.58f, 0.14f, 0.13f), 0.05f);
            Material cream = TrainingVisualUtils.CreateMaterial(new Color(0.90f, 0.85f, 0.72f), 0.05f);
            Material tile = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.52f, 0.54f), 0.6f);
            Material windowMat = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.22f, 0.48f), 0.6f, 0f, new Color(0.16f, 0.22f, 0.48f) * 1.6f);

            // Kabuk: 6 x 6.5 m oda, 3.3 m tavan (Unity: X sağ, Z ileri). Kapı z=0'da, yatak z~6.
            TrainingVisualUtils.CreatePart("Floor", PrimitiveType.Cube, root, new Vector3(0f, -0.1f, 3f), Vector3.zero, new Vector3(6.6f, 0.2f, 8f), floor, false);
            TrainingVisualUtils.CreatePart("Ceiling", PrimitiveType.Cube, root, new Vector3(0f, 3.4f, 3.25f), Vector3.zero, new Vector3(6.6f, 0.2f, 7.1f), plaster, false);
            TrainingVisualUtils.CreatePart("WallW", PrimitiveType.Cube, root, new Vector3(-3.15f, 1.65f, 3.25f), Vector3.zero, new Vector3(0.3f, 3.3f, 7.1f), plaster, false);
            TrainingVisualUtils.CreatePart("WallE", PrimitiveType.Cube, root, new Vector3(3.15f, 1.65f, 3.25f), Vector3.zero, new Vector3(0.3f, 3.3f, 7.1f), plaster, false);
            TrainingVisualUtils.CreatePart("WallN", PrimitiveType.Cube, root, new Vector3(0f, 1.65f, 6.65f), Vector3.zero, new Vector3(6.6f, 3.3f, 0.3f), plaster, false);
            TrainingVisualUtils.CreatePart("WallS_L", PrimitiveType.Cube, root, new Vector3(-1.2f, 1.65f, -0.15f), Vector3.zero, new Vector3(4.2f, 3.3f, 0.3f), plaster, false);
            TrainingVisualUtils.CreatePart("WallS_R", PrimitiveType.Cube, root, new Vector3(2.7f, 1.65f, -0.15f), Vector3.zero, new Vector3(1.2f, 3.3f, 0.3f), plaster, false);
            TrainingVisualUtils.CreatePart("WallS_Top", PrimitiveType.Cube, root, new Vector3(1.5f, 2.8f, -0.15f), Vector3.zero, new Vector3(1.4f, 1.0f, 0.3f), plaster, false);
            TrainingVisualUtils.CreatePart("Corridor", PrimitiveType.Cube, root, new Vector3(1.5f, 1.4f, -2.4f), Vector3.zero, new Vector3(2.4f, 2.8f, 0.2f), plaster, false);
            TrainingVisualUtils.CreatePart("TileBand", PrimitiveType.Cube, root, new Vector3(0f, 1.05f, 6.49f), Vector3.zero, new Vector3(6f, 0.2f, 0.03f), tile);
            TrainingVisualUtils.CreatePart("Window", PrimitiveType.Cube, root, new Vector3(2.99f, 1.85f, 2.6f), Vector3.zero, new Vector3(0.02f, 1.3f, 1.2f), windowMat);

            // Yatak
            TrainingVisualUtils.CreatePart("BedBase", PrimitiveType.Cube, root, new Vector3(0f, 0.14f, 5.8f), Vector3.zero, new Vector3(2.4f, 0.28f, 1.2f), woodDark);
            TrainingVisualUtils.CreatePart("Mattress", PrimitiveType.Cube, root, new Vector3(0f, 0.36f, 5.8f), Vector3.zero, new Vector3(2.2f, 0.14f, 1.1f), cream);
            GameObject quiltGo = TrainingVisualUtils.CreatePart("Yorgan", PrimitiveType.Cube, root, new Vector3(0.3f, 0.46f, 5.8f), Vector3.zero, new Vector3(1.7f, 0.07f, 1.15f), quilt);
            TrainingVisualUtils.CreatePart("Pillow", PrimitiveType.Cube, root, new Vector3(-0.85f, 0.5f, 5.8f), Vector3.zero, new Vector3(0.4f, 0.16f, 0.75f), cream);

            // Oyuncaklar
            GameObject horse = new GameObject("ToyHorse");
            horse.transform.SetParent(root, false);
            horse.transform.localPosition = new Vector3(0.9f, 0f, 2.1f);
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Cube, horse.transform, new Vector3(0f, 0.3f, 0f), Vector3.zero, new Vector3(0.42f, 0.14f, 0.17f), woodLight);
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Cube, horse.transform, new Vector3(0.24f, 0.47f, 0f), new Vector3(0f, 0f, -25f), new Vector3(0.1f, 0.26f, 0.1f), woodLight);
            TrainingVisualUtils.CreatePart("Base", PrimitiveType.Cube, horse.transform, new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.5f, 0.04f, 0.2f), woodDark);
            ToyHorse = horse.transform;

            GameObject sword = new GameObject("WoodenSword");
            sword.transform.SetParent(root, false);
            sword.transform.localPosition = new Vector3(-2.2f, 0f, 4.3f);
            sword.transform.localEulerAngles = new Vector3(0f, 0f, 15f);
            TrainingVisualUtils.CreatePart("Blade", PrimitiveType.Cube, sword.transform, new Vector3(0f, 0.36f, 0f), Vector3.zero, new Vector3(0.055f, 0.56f, 0.016f), woodLight);
            TrainingVisualUtils.CreatePart("Guard", PrimitiveType.Cube, sword.transform, new Vector3(0f, 0.665f, 0f), Vector3.zero, new Vector3(0.2f, 0.035f, 0.04f), woodDark);
            WoodenSword = sword.transform;

            Spawn = new Vector3(1.5f, 0f, 1.4f);
            BedEye = new Vector3(-0.8f, 0.74f, 5.8f);
            BedLook = new Vector3(0.2f, 1.9f, 6.5f);
            BedApproach = new Vector3(0f, 0f, 4.6f);
            BedCenter = quiltGo.transform.position;
            LalaPos = new Vector3(1.5f, 0f, -0.95f);
            LalaLeave = new Vector3(1.5f, 0f, -2.0f);
            DoorHinge = LalaPos;
            DoorClosedCenter = LalaPos + Vector3.up;
            _moonEast = new Vector3(2.85f, 2.4f, 2.6f);
            _moonFloor = new Vector3(1.6f, 0f, 2.6f);
            _moonNiche = new Vector3(0f, 2.2f, 6.4f);
            WindowCenter = new Vector3(2.95f, 1.85f, 2.6f);
            _lampNames.Add("Center"); _lampPositions.Add(new Vector3(0f, 2.45f, 2.9f));
            _lampNames.Add("Bed"); _lampPositions.Add(new Vector3(-2.0f, 1.8f, 6.2f));
            _lampNames.Add("Candle"); _lampPositions.Add(new Vector3(2.2f, 0.65f, 4.0f));
        }

        // ------------------------------------------------------------------
        // Işık / atmosfer
        // ------------------------------------------------------------------
        private static void SetupNightAmbience()
        {
            LocationAtmosphere.SetAmbient(AmbientColor, 1.45f, 0.4f);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.2f;

            // Sahnede kalmış güneş ışığı varsa kapat (oda kandil ve ay ışığıyla aydınlanır)
            Light[] existing = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (Light l in existing)
            {
                if (l.type == LightType.Directional)
                {
                    l.enabled = false;
                }
            }
        }

        private void CreateLights()
        {
            CenterLampPos = _lampPositions.Count > 0 ? _lampPositions[0] : BedApproach + Vector3.up * 2.4f;
            for (int i = 0; i < _lampPositions.Count; i++)
            {
                string n = _lampNames[i];
                Vector3 p = _lampPositions[i];
                switch (n)
                {
                    case "Center":
                        CenterLampPos = p;
                        // Tek gölgeli ışık: odanın ortasındaki asılı kandil.
                        AddFlameLight(n, p, 2.3f, 6.5f, true);
                        break;
                    case "Bed":
                        AddFlameLight(n, p, 1.25f, 3.6f, false);
                        break;
                    case "Candle":
                        AddFlameLight(n, p, 0.85f, 2.6f, false);
                        break;
                    case "Brazier":
                        AddFlameLight(n, p, 1.1f, 3.4f, false).color = new Color(1f, 0.42f, 0.18f, 1f);
                        break;
                    case "Corridor":
                        AddFlameLight(n, p, 0.7f, 3.4f, false);
                        break;
                    default:
                        AddFlameLight(n, p, 1.0f, 4f, false);
                        break;
                }
            }

            // Ay ışığı: doğu penceresinden zemine, nişin penceresinden yatağa düşen soğuk spot ışıklar (gölgesiz).
            AddMoonLight("Moon_East", _moonEast, _moonFloor, 2.6f, 7.5f, 78f);
            AddMoonLight("Moon_Niche", _moonNiche, BedCenter, 1.4f, 3.6f, 85f);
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

            _flames.Add(new FlickerLight { Light = light, BaseIntensity = intensity, Seed = Random.value * 100f });
            return light;
        }

        private void AddMoonLight(string name, Vector3 from, Vector3 target, float intensity, float range, float angle)
        {
            GameObject go = new GameObject("Light_" + name);
            go.transform.SetParent(transform, false);
            go.transform.position = from;
            Vector3 dir = target - from;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.down;
            go.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            Light light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = MoonColor;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.shadows = LightShadows.None;
            _windowLights.Add(light);
            _windowBase.Add(new Vector2(intensity, range));
        }

        private readonly List<Light> _windowLights = new List<Light>();
        private readonly List<Vector2> _windowBase = new List<Vector2>();   // (şiddet, menzil) — gece / ay ışığı

        private const float InteriorAmbient = 0.82f;   // dış ortam ışığının odaya düşen payı (keçe ışığı emer)

        /// <summary>Uygulanan hikâye gün saati (varsayılan: gece).</summary>
        public StoryTimeOfDay.Preset TimeOfDay { get; private set; } = StoryTimeOfDay.Get(StoryTimeOfDay.Stage.Night);

        /// <summary>
        /// Hikâye gün saati (StoryTimeOfDay): ortam ışığı, pencerelerden giren ışık (gece ay, gündüz güneş rengi) ve
        /// kandiller (ön ayarın kandil çarpanı: gece yanık, sabah/şafak sönük). Build()'den sonra çağrılır.
        /// </summary>
        public void ApplyTimeOfDay(StoryTimeOfDay.Stage stage)
        {
            StoryTimeOfDay.Preset p = StoryTimeOfDay.Get(stage);
            TimeOfDay = p;

            _dim = Mathf.Clamp01(p.Lamps);
            _dimTarget = _dim;
            if (_dim <= 0.001f)
            {
                for (int i = 0; i < _flames.Count; i++)
                {
                    if (_flames[i].Light != null) _flames[i].Light.intensity = 0f;
                }
            }

            float sunBoost = Mathf.Lerp(1.6f, 2.4f, Mathf.InverseLerp(0.35f, 1.15f, p.SunIntensity));
            for (int i = 0; i < _windowLights.Count; i++)
            {
                Light l = _windowLights[i];
                if (l == null) continue;
                Vector2 b = _windowBase[i];
                if (p.BelowHorizon)
                {
                    l.color = MoonColor;
                    l.intensity = b.x;
                    l.range = b.y;
                }
                else
                {
                    l.color = p.SunColor;
                    l.intensity = b.x * sunBoost;
                    l.range = b.y * Mathf.Lerp(1.3f, 1.5f, Mathf.InverseLerp(0.35f, 1.15f, p.SunIntensity));
                }
            }

            StoryTimeOfDay.ApplyInterior(p, InteriorAmbient);
            // Keçe parlamaz: yansıma her gün saatinde düşük
            RenderSettings.reflectionIntensity = 0.08f;
        }

        public static readonly Color MorningColor = new Color(0.62f, 0.74f, 0.88f, 1f);
        public static readonly Color DawnColor = new Color(0.30f, 0.38f, 0.56f, 1f);

        /// <summary>Chapter II sabahı (StoryTimeOfDay.EarlyMorning): kandiller sönük, pencerelerden gün ışığı.</summary>
        public void SetMorning()
        {
            ApplyTimeOfDay(StoryTimeOfDay.Stage.EarlyMorning);
        }

        /// <summary>Chapter II şafağı (StoryTimeOfDay.Dawn): kandiller sönük, pencerelerden soluk mavimsi ilk ışık.</summary>
        public void SetDawn()
        {
            ApplyTimeOfDay(StoryTimeOfDay.Stage.Dawn);
        }

        /// <summary>Kandilleri yavaşça kısar (1 = tam, 0 = sönük). Ay ışığı olduğu gibi kalır.</summary>
        public void DimLamps(float target, float seconds)
        {
            _dimTarget = Mathf.Clamp01(target);
            _dimSpeed = Mathf.Abs(_dimTarget - _dim) / Mathf.Max(0.05f, seconds);
        }

        public float LampLevel => _dim;

        private void Update()
        {
            _dim = Mathf.MoveTowards(_dim, _dimTarget, _dimSpeed * Time.deltaTime);
            float t = Time.time;
            for (int i = 0; i < _flames.Count; i++)
            {
                FlickerLight f = _flames[i];
                if (f.Light == null) continue;
                float n = Mathf.PerlinNoise(f.Seed, t * 2.3f) * 0.6f + Mathf.PerlinNoise(f.Seed + 7.1f, t * 7.7f) * 0.4f;
                // kısıldıkça titreme biraz artar (fitil sönmek üzere)
                float lo = Mathf.Lerp(0.6f, 0.82f, _dim);
                f.Light.intensity = f.BaseIntensity * _dim * Mathf.Lerp(lo, 1.12f, n);
            }
        }

        // ------------------------------------------------------------------
        // Kapı
        // ------------------------------------------------------------------
        /// <summary>Açık kapı kanadını menteşe etrafında döndürüp kapatır. Kapı yoksa sadece bekler.</summary>
        public IEnumerator CloseDoorRoutine(float seconds)
        {
            if (Door == null)
            {
                yield return new WaitForSeconds(seconds);
                yield break;
            }

            Vector3 pivot = DoorHinge;
            Vector3 v = Door.GetComponent<Renderer>() != null ? RendererCenter(Door) - pivot : Door.position - pivot;
            Vector3 target = DoorClosedCenter - pivot;
            v.y = 0f;
            target.y = 0f;
            float total = Vector3.SignedAngle(v, target, Vector3.up);
            float done = 0f;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                // yavaş başla, sonda biraz hızlanıp otur (kapı kendi ağırlığıyla kapanır)
                float k = Mathf.Clamp01(t / seconds);
                float eased = k * k * (3f - 2f * k);
                float want = total * eased;
                Door.RotateAround(pivot, Vector3.up, want - done);
                done = want;
                yield return null;
            }
            Door.RotateAround(pivot, Vector3.up, total - done);
        }
    }
}
