using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.DivanCall;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.DivanCouncil
{
    /// <summary>
    /// Divan Kararları &amp; Çarşı sahnesinin ortam kurucusu.
    /// 1. Perde Divan Salonu, DivanCall ile aynı Blender mekânını (DivanRoom), hacimsel güneş huzmelerini,
    /// titreyen şamdan/avize ışıklarını, ısınan pencere camlarını, StoryTimeOfDay post-efektlerini ve
    /// kâtip rahlesini kullanır; vezirler, kapıkulları, divan ağaları ve kâtip DivanCall'daki DivanFigure'lerdir.
    /// 2. ve 3. Perde Çarşı Meydanı Z = 120'de kurulur: batısı alçak korkuluklu (gün batımına ve uzak kubbelere açılır),
    /// üç yanı iki katlı, cumbalı dükkân sıraları; çizgili tenteli tezgâhlar ve malları (ekmek, kumaş topları, baharat
    /// yığınları, testiler, bakır cezveler), çınar ve sekisi, şadırvan, ip üstünde fenerler, güvercinler ve gezinen,
    /// alışveriş eden, oturan çarşı halkı (BazaarFigure). Çeşme şırıltısı, güvercin, kap şıngırtısı ve araba gıcırtısı
    /// mekânda konumlu çalar.
    /// </summary>
    public partial class DivanBazaarEnvironment : MonoBehaviour
    {
        public const string DivanLocationName = "DivanRoom";
        private static readonly Color FlameColor = new Color(1f, 0.64f, 0.32f, 1f);
        private static readonly Color LanternColor = new Color(1f, 0.70f, 0.40f, 1f);
        private const float InteriorAmbient = 0.58f;   // keçe ışığı emer: Divan içi bir parça aydınlık
        private const float ShaftPerSun = 8.2f;

        // Dinamik Divan kamerası (Blender DivanRoom işaretçilerinden hesaplanır)
        public Vector3 DivanSeatCameraPos { get; private set; } = new Vector3(0f, 2.35f, 21.8f);
        public Vector3 DivanSeatLookTarget { get; private set; } = new Vector3(0f, 1.35f, 12.5f);

        public static readonly Vector3 BazaarCenter = new Vector3(0f, 0f, 120f);
        public static readonly Vector3 BazaarPlayerSpawn = new Vector3(0f, 0f, 107.5f);
        public static readonly Vector3 IncidentAnchor = new Vector3(0f, 0f, 126.5f);

        public Vector3[] ConversationPositions { get; private set; }
        public Transform[] ConversationMarkers { get; private set; }
        public Transform IncidentMarker { get; private set; }
        public Transform ElderlyManTransform { get; private set; }
        public Transform[] PickpocketTransforms { get; private set; }
        public Transform[] VizierHeads { get; private set; }
        public Transform WaxSealMesh { get; private set; }

        // DivanRoom eksenleri (Blender: x sağ, y kapıdan tahta, z yukarı)
        private Vector3 _origin;
        private Vector3 _right = Vector3.right;
        private Vector3 _fwd = Vector3.forward;
        private float _scale = 1f;

        private class FlickerLight
        {
            public Light Light;
            public float BaseIntensity;
            public float Seed;
        }

        private class SunShaft
        {
            public Vector3 From;
            public Light Light;
            public Renderer Beam;
            public Material BeamMat;
        }

        private class Pigeon
        {
            public Transform Body;
            public Vector3 Home;
            public float Phase;
            public float Fly;      // >0: uçuyor (sn)
            public Vector3 FlyDir;
        }

        private class Walker
        {
            public BazaarFigure Figure;
            public Vector3[] Path;
            public float Speed;
        }

        private readonly List<FlickerLight> _flames = new List<FlickerLight>();
        private readonly List<FlickerLight> _lanterns = new List<FlickerLight>();
        private readonly List<SunShaft> _shafts = new List<SunShaft>();
        private readonly List<Material> _windowMats = new List<Material>();
        private readonly List<Pigeon> _pigeons = new List<Pigeon>();
        private readonly List<Walker> _walkers = new List<Walker>();
        private readonly List<BazaarFigure> _idlers = new List<BazaarFigure>();
        private Volume _postVolume;
        private Camera _cam;
        private Light _sceneDirectionalLight;
        private float _lampFactor = 1f;

        // Divan figürleri
        private DivanFigure[] _viziers;
        private readonly List<DivanFigure> _divanFigures = new List<DivanFigure>();

        // Çarşı figürleri
        private BazaarFigure[,] _pairs;
        private BazaarFigure _elder;
        private BazaarFigure[] _thieves;
        private Vector3[] _thiefBase;
        private Vector3[] _thiefTarget;
        private float[] _thiefRecoil;
        private Vector3[] _thiefRecoilFrom;
        private bool[] _listened;
        private float[] _markerBoost;
        private Light _incidentLight;
        private bool _crowdWatching;
        private int _activeThief = -1;

        // Konumlu ortam sesleri
        private AudioSource _fountainSrc;
        private AudioSource _pigeonSrc;
        private AudioSource _stallSrc;
        private float _ambientTimer = 4f;

        private Vector3 _sealRestLocalPos;
        private Vector3 _sealStampLocalPos;
        private float _sealStampAnim;
        private bool _inBazaarMode;

        private static Texture2D _beamTex;

        public Vector3 B(float x, float y, float z = 0f)
        {
            return _origin + _right * (x * _scale) + _fwd * (y * _scale) + Vector3.up * (z * _scale);
        }

        public void BuildIfNeeded(Camera cam = null)
        {
            if (cam != null) _cam = cam;
            if (_cam == null) _cam = Camera.main;

            if (transform.Find("DivanBazaar_Root") != null) return;

            GameObject rootGo = new GameObject("DivanBazaar_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            _flames.Clear();
            _lanterns.Clear();
            _shafts.Clear();
            _windowMats.Clear();

            ChapterOneFelt.BeginScene();
            BuildDivanChamber(root);
            BuildBazaarSquare(root);
            ApplyFeltDiorama(root);
            ApplyDivanLightingMode();
        }

        // =====================================================================
        // KEÇE DİORAMA (Final ofisindeki keçe dünyasıyla aynı dil)
        // =====================================================================
        private MeshRenderer _feltSky;

        /// <summary>
        /// Divan + çarşının bütün sahnesini keçeye çevirir: boyalı yün paleti (hafif sıcak), Divan halısı / sedir / kâtip
        /// minderi / kilim dikişleri ve çarşının batısında katmanlı keçe gün batımı gökyüzü. Güneş huzmeleri (saydam)
        /// ve gün saatiyle ısınan pencere camları kendi malzemelerinde kalır; camlar yerinde keçe pano yapılır.
        /// </summary>
        private void ApplyFeltDiorama(Transform root)
        {
            BuildFeltSunsetSky();
            ChapterOneFelt.Feltify(root, ChapterOneFelt.Options(new Color(1f, 0.98f, 0.95f), 0.03f, new[] { "window" }));
            for (int i = 0; i < _windowMats.Count; i++) ChapterOneFelt.MakeFeltPane(_windowMats[i]);
            Transform divan = root.Find("DivanChamber");
            if (divan != null && divan.Find("Location_" + DivanLocationName) != null)
                ChapterOneFelt.StitchDivanRoom(divan, B, _right, _fwd, _scale);
            ChapterOneFelt.KeepLightsSoft(gameObject, 0.55f, 0.08f);
        }

        /// <summary>
        /// Çarşının çevresinde içten görülen keçe gökyüzü silindiri: alttan üste uzak tepeler, kızaran ufuk, kayısı ve gül
        /// rengi bulut bantları, leylak gök. Güneşin karşı (doğu) yanı mavimsi-loş. Yalnızca çarşı modunda görünür.
        /// </summary>
        private void BuildFeltSunsetSky()
        {
            Color[] layers =
            {
                new Color(0.36f, 0.29f, 0.33f),   // uzak şehir / tepeler (erik)
                new Color(0.52f, 0.39f, 0.41f),   // daha uzak tepeler (gülkurusu)
                new Color(0.93f, 0.62f, 0.38f),   // kızaran ufuk
                new Color(0.93f, 0.74f, 0.53f),   // kayısı bant
                new Color(0.84f, 0.58f, 0.55f),   // gül rengi bulutlar
                new Color(0.55f, 0.48f, 0.62f),   // leylak gök
                new Color(0.36f, 0.34f, 0.52f)    // üst gök (koyu leylak-mavi)
            };
            float[] starts = { 0f, 0.16f, 0.26f, 0.36f, 0.47f, 0.60f, 0.82f };
            float[] amps = { 0f, 0.05f, 0.05f, 0.02f, 0.03f, 0.06f, 0.02f };
            float[] freqs = { 4f, 6f, 8f, 11f, 7f, 9f, 3f };
            Texture2D tex = FeltWorld.CreateLayeredFeltTexture(layers, starts, amps, freqs, 1024, 256, 41);
            // u = 0.5 batı (-X): güneş tarafı; doğuya doğru loş ve mavimsi
            ChapterOneFelt.ShadeAlongU(tex, u =>
            {
                float east = (1f + Mathf.Cos(u * Mathf.PI * 2f)) * 0.5f;
                return Color.Lerp(Color.white, new Color(0.58f, 0.58f, 0.78f), east * 0.75f);
            });
            Vector3 c = BazaarCenter + new Vector3(-10f, 0f, 0f);
            _feltSky = ChapterOneFelt.BuildFeltSky("Bazaar_FeltSky", c, 110f, -15f, 75f, tex);
            if (_feltSky != null)
            {
                _feltSky.transform.SetParent(transform, true);
                _feltSky.enabled = false;
            }
        }

        // =====================================================================
        // 1. PERDE: DIVANCALL İLE AYNI BLENDER DIVANROOM + IŞIK & HUZME SİSTEMİ
        // =====================================================================
        private void BuildDivanChamber(Transform root)
        {
            GameObject divan = new GameObject("DivanChamber");
            divan.transform.SetParent(root, false);

            if (!TryLoadDivanLocation(divan.transform))
            {
                BuildFallbackDivanHall(divan.transform);
            }

            CreateDivanLights(divan.transform);
            BuildScribeProps(divan.transform);
            BuildSultanDeskAndCouncilFigures(divan.transform);

            // Kamera: Tahtın önünden (hükümdar bakışı) tüm görkemli Divan salonuna ve altın huzmelere bakar
            DivanSeatCameraPos = B(0f, 21.85f, 2.38f);
            DivanSeatLookTarget = B(0f, 12.2f, 1.25f);
        }

        private bool TryLoadDivanLocation(Transform parent)
        {
            LoadedLocation loc = LocationLoader.Load(DivanLocationName, parent);
            if (loc == null || loc.Root == null) return false;

            Transform spawn = loc.Marker("PlayerSpawn");
            Transform kneel = loc.Marker("KneelPoint");
            if (spawn == null || kneel == null)
            {
                Destroy(loc.Root);
                return false;
            }

            Vector3 sp = spawn.position;
            Vector3 kn = kneel.position;
            Vector3 axis = kn - sp;
            axis.y = 0f;
            if (axis.sqrMagnitude < 1f)
            {
                Destroy(loc.Root);
                return false;
            }

            _scale = axis.magnitude / 16.2f;
            _fwd = axis.normalized;
            _right = Vector3.Cross(Vector3.up, _fwd);

            Transform g1 = loc.Marker("NPC_Guard_01");
            Transform g2 = loc.Marker("NPC_Guard_02");
            if (g1 != null && g2 != null && Vector3.Dot(g2.position - g1.position, _right) < 0f)
            {
                _right = -_right;
            }
            _origin = new Vector3(sp.x, sp.y, sp.z) - _fwd * (1.4f * _scale);

            // DivanRoom pencere camlarını akşam/altın saat ışığıyla ısıt
            foreach (Renderer r in loc.Root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.materials;
                bool any = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name.ToLowerInvariant() : string.Empty;
                    if (n.Contains("window"))
                    {
                        _windowMats.Add(mats[i]);
                        any = true;
                    }
                }
                if (any) r.materials = mats;
            }

            return true;
        }

        private void BuildFallbackDivanHall(Transform parent)
        {
            _origin = Vector3.zero;
            _right = Vector3.right;
            _fwd = Vector3.forward;
            _scale = 1f;

            Material marble = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.62f, 0.64f), 0.4f);
            Material plaster = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.72f, 0.62f), 0.08f);
            Material stone = TrainingVisualUtils.CreateMaterial(new Color(0.70f, 0.68f, 0.62f), 0.15f);
            Material red = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.12f, 0.12f), 0.05f);
            Material tile = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.32f, 0.62f), 0.6f);

            HallBox("Floor", parent, B(0f, 12f, -0.15f), new Vector3(15.2f, 0.3f, 25.2f), marble);
            HallBox("Ceiling", parent, B(0f, 12f, 8.2f), new Vector3(15.2f, 0.4f, 25.2f), plaster);
            HallBox("WallL", parent, B(-7.3f, 12f, 4f), new Vector3(0.6f, 8f, 25.2f), plaster);
            HallBox("WallR", parent, B(7.3f, 12f, 4f), new Vector3(0.6f, 8f, 25.2f), plaster);
            HallBox("WallBack", parent, B(0f, 24.3f, 4f), new Vector3(14f, 8f, 0.6f), tile);
            HallBox("WallFrontL", parent, B(-4.3f, -0.3f, 4f), new Vector3(5.4f, 8f, 0.6f), plaster);
            HallBox("WallFrontR", parent, B(4.3f, -0.3f, 4f), new Vector3(5.4f, 8f, 0.6f), plaster);
            HallBox("Lintel", parent, B(0f, -0.3f, 6.1f), new Vector3(3.2f, 3.8f, 0.6f), plaster);

            for (int k = 0; k < 4; k++)
            {
                float y0 = 18.4f + 0.4f * k;
                float len = 24f - y0;
                HallBox("Step" + k, parent, B(0f, y0 + len / 2f, 0.2f * k + 0.1f), new Vector3(10.4f, 0.2f, len), stone);
            }
            HallBox("Throne", parent, B(0f, 22.6f, 1.1f), new Vector3(3f, 0.6f, 1.5f), red);
            HallBox("Carpet", parent, B(0f, 9.35f, 0.015f), new Vector3(2.2f, 0.03f, 18.1f), red, false);

            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    HallBox("Column", parent, B(s * 4f, 4f + 4f * i, 3.9f), new Vector3(0.84f, 7.8f, 0.84f), stone);
                }
                for (int i = 0; i < 2; i++)
                {
                    HallBox("Sedir", parent, B(s * 6.55f, 10f + 4f * i, 0.24f), new Vector3(0.9f, 0.48f, 3f), red);
                }
            }
        }

        private GameObject HallBox(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = true)
        {
            GameObject go = TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, parent, Vector3.zero, Vector3.zero, size * _scale, mat, !collider);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(_fwd, Vector3.up);
            return go;
        }

        private void CreateDivanLights(Transform parent)
        {
            // DivanCall ile aynı 9 titreyen şamdan & avize ışığı
            for (int s = -1; s <= 1; s += 2)
            {
                AddFlame(parent, "Steps", B(s * 2.5f, 17.9f, 2.6f), 1.5f, 5f);
                AddFlame(parent, "Throne", B(s * 2.0f, 23.2f, 3.2f), 1.4f, 4.5f);
                AddFlame(parent, "Aisle1", B(s * 5.0f, 8f, 2.2f), 0.9f, 3.6f);
                AddFlame(parent, "Aisle2", B(s * 5.0f, 16f, 2.2f), 0.9f, 3.6f);
            }
            AddFlame(parent, "Chandelier", B(0f, 12f, 5.3f), 2.4f, 9f);

            // Batı pencerelerinden giren 4 hacimsel güneş huzmesi
            float[] ys = { 6f, 10f, 14f, 18f };
            for (int i = 0; i < ys.Length; i++)
            {
                AddSunShaft(parent, "Sun_" + i, B(6.6f, ys[i], 5.7f), i == ys.Length - 1);
            }
        }

        private void AddFlame(Transform parent, string name, Vector3 position, float intensity, float range)
        {
            GameObject go = new GameObject("Light_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = FlameColor;
            light.intensity = intensity;
            light.range = range * _scale;
            light.shadows = LightShadows.None;
            _flames.Add(new FlickerLight { Light = light, BaseIntensity = intensity, Seed = Random.value * 100f });
        }

        private void AddSunShaft(Transform parent, string name, Vector3 from, bool shadows)
        {
            GameObject go = new GameObject("Light_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = from;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.intensity = 7f;
            light.spotAngle = 30f;
            light.innerSpotAngle = 12f;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;

            SunShaft shaft = new SunShaft { From = from, Light = light };
            Material beamMat = CreateTransparentAdditiveMaterial(BeamTexture());
            if (beamMat != null)
            {
                GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.name = "SunBeam_" + name;
                Destroy(beam.GetComponent<Collider>());
                beam.transform.SetParent(parent, false);
                MeshRenderer mr = beam.GetComponent<MeshRenderer>();
                mr.sharedMaterial = beamMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                shaft.Beam = mr;
                shaft.BeamMat = beamMat;
            }
            _shafts.Add(shaft);
        }

        private void AimShaft(SunShaft s, float elevation)
        {
            float e = Mathf.Clamp(elevation, 6f, 40f) * Mathf.Deg2Rad;
            Vector3 flat = (-_right - _fwd * 0.21f).normalized;
            Vector3 dir = (flat * Mathf.Cos(e) + Vector3.down * Mathf.Sin(e)).normalized;
            float toFloor = 5.7f * _scale / Mathf.Max(0.05f, Mathf.Sin(e));
            float toWall = 13.6f * _scale / Mathf.Max(0.05f, Mathf.Cos(e));
            float len = Mathf.Min(toFloor, toWall);

            if (s.Light != null)
            {
                s.Light.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                s.Light.range = len * 1.45f;
            }
            if (s.Beam != null)
            {
                Transform bt = s.Beam.transform;
                bt.position = s.From + dir * (len * 0.5f);
                bt.rotation = Quaternion.LookRotation(dir, _fwd);
                bt.localScale = new Vector3(1.6f * _scale, 1.2f * _scale, len);
            }
        }

        private static Texture2D BeamTexture()
        {
            if (_beamTex != null) return _beamTex;
            const int n = 64;
            _beamTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            _beamTex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f;
                    float v = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u)), 1.6f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 0.7f);
                    _beamTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _beamTex.Apply();
            return _beamTex;
        }

        private static Material CreateTransparentAdditiveMaterial(Texture2D tex)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            Material m = new Material(sh);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0f));
            return m;
        }

        private void BuildScribeProps(Transform parent)
        {
            // DivanCall'daki kâtip minderi, rahle, ferman, divit ve tomarlar
            GameObject root = new GameObject("DivanScribeProps");
            root.transform.SetParent(parent, false);
            root.transform.position = B(-2.85f, 16.75f);
            Vector3 face = B(-0.6f, 19.4f, 0f) - root.transform.position;
            face.y = 0f;
            root.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
            Transform r = root.transform;
            float s = _scale;

            Material cushion = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.24f, 0.46f), 0.05f);
            Material wood = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.19f, 0.10f), 0.3f);
            Material paper = TrainingVisualUtils.CreateMaterial(new Color(0.93f, 0.89f, 0.78f), 0.05f);
            Material ink = TrainingVisualUtils.CreateMaterial(new Color(0.05f, 0.05f, 0.06f), 0.7f);
            Material gold = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.62f, 0.24f), 0.5f, 0.35f);

            TrainingVisualUtils.CreatePart("Minder", PrimitiveType.Cube, r, new Vector3(0f, 0.06f, 0f) * s, Vector3.zero, new Vector3(0.8f, 0.12f, 0.8f) * s, cushion);
            TrainingVisualUtils.CreatePart("RahleTop", PrimitiveType.Cube, r, new Vector3(0f, 0.36f, 0.58f) * s, new Vector3(-18f, 0f, 0f), new Vector3(0.55f, 0.03f, 0.38f) * s, wood);
            for (int i = -1; i <= 1; i += 2)
            {
                TrainingVisualUtils.CreatePart("RahleLeg", PrimitiveType.Cube, r, new Vector3(i * 0.24f, 0.17f, 0.58f) * s, new Vector3(0f, 0f, i * 12f), new Vector3(0.03f, 0.34f, 0.3f) * s, wood);
            }
            TrainingVisualUtils.CreatePart("Ferman", PrimitiveType.Cube, r, new Vector3(0f, 0.39f, 0.58f) * s, new Vector3(-18f, 0f, 0f), new Vector3(0.36f, 0.006f, 0.3f) * s, paper);
            TrainingVisualUtils.CreatePart("Divit", PrimitiveType.Cylinder, r, new Vector3(0.36f, 0.05f, 0.42f) * s, Vector3.zero, new Vector3(0.07f, 0.05f, 0.07f) * s, gold);
            TrainingVisualUtils.CreatePart("Ink", PrimitiveType.Cylinder, r, new Vector3(0.36f, 0.1f, 0.42f) * s, Vector3.zero, new Vector3(0.05f, 0.005f, 0.05f) * s, ink);
            for (int i = 0; i < 3; i++)
            {
                TrainingVisualUtils.CreatePart("Tomar", PrimitiveType.Cylinder, r, new Vector3(-0.42f, 0.04f + i * 0.055f, 0.3f + i * 0.04f) * s,
                    new Vector3(0f, 0f, 90f), new Vector3(0.05f, 0.14f, 0.05f) * s, paper);
            }

            // Keçe minderin üst kenarında altın sarısı el dikişi
            FeltWorld.StitchBuilder st = new FeltWorld.StitchBuilder();
            st.Rect(new Vector3(0f, 0.12f, 0f) * s, Vector3.right, Vector3.forward, Vector3.up, 0.8f * s, 0.8f * s, 0.05f * s);
            st.Build("MinderStitches", r, new Color(0.90f, 0.80f, 0.52f));
        }

        private void BuildSultanDeskAndCouncilFigures(Transform parent)
        {
            // Hükümdarın önündeki oymalı ferman rahlesi, mühür ve hokka (taht platformunda, kameranın hemen önünde)
            GameObject deskRoot = new GameObject("SultanDecreeRahle");
            deskRoot.transform.SetParent(parent, false);
            deskRoot.transform.position = B(0f, 20.82f, 0.80f);
            deskRoot.transform.rotation = Quaternion.LookRotation(-_fwd, Vector3.up);
            Transform dr = deskRoot.transform;
            float s = _scale;

            Material cedarWood = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.16f, 0.09f), 0.28f);
            Material goldTrim = TrainingVisualUtils.CreateMaterial(new Color(0.84f, 0.65f, 0.24f), 0.55f, 0.40f);
            Material parchment = TrainingVisualUtils.CreateMaterial(new Color(0.93f, 0.88f, 0.74f), 0.12f);
            Material waxRed = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.12f, 0.10f), 0.45f);

            TrainingVisualUtils.CreatePart("DeskTop", PrimitiveType.Cube, dr, new Vector3(0f, 0.86f, 0f) * s, Vector3.zero, new Vector3(1.55f, 0.09f, 0.72f) * s, cedarWood);
            TrainingVisualUtils.CreatePart("DeskTrim", PrimitiveType.Cube, dr, new Vector3(0f, 0.86f, 0f) * s, Vector3.zero, new Vector3(1.60f, 0.04f, 0.76f) * s, goldTrim);
            TrainingVisualUtils.CreatePart("DeskLeg_L", PrimitiveType.Cube, dr, new Vector3(-0.62f, 0.42f, 0f) * s, Vector3.zero, new Vector3(0.12f, 0.84f, 0.56f) * s, cedarWood);
            TrainingVisualUtils.CreatePart("DeskLeg_R", PrimitiveType.Cube, dr, new Vector3(0.62f, 0.42f, 0f) * s, Vector3.zero, new Vector3(0.12f, 0.84f, 0.56f) * s, cedarWood);

            TrainingVisualUtils.CreatePart("ParchmentSheet", PrimitiveType.Cube, dr, new Vector3(0f, 0.915f, 0f) * s, new Vector3(0f, 4f, 0f), new Vector3(0.54f, 0.012f, 0.38f) * s, parchment);
            _sealRestLocalPos = new Vector3(-0.38f, 0.96f, -0.02f) * s;
            _sealStampLocalPos = new Vector3(-0.08f, 0.935f, 0.02f) * s;
            GameObject sealGo = TrainingVisualUtils.CreatePart("WaxSealStamp", PrimitiveType.Cylinder, dr, _sealRestLocalPos, Vector3.zero, new Vector3(0.10f, 0.07f, 0.10f) * s, waxRed);
            WaxSealMesh = sealGo.transform;
            TrainingVisualUtils.CreatePart("Inkwell", PrimitiveType.Cylinder, dr, new Vector3(0.42f, 0.95f, -0.02f) * s, Vector3.zero, new Vector3(0.10f, 0.07f, 0.10f) * s, goldTrim);

            GameObject figRoot = new GameObject("DivanFigures");
            figRoot.transform.SetParent(parent, false);
            Transform fr = figRoot.transform;
            Vector3 throne = B(0f, 21.8f, 0f);

            // Karşıda basamak dibinde arzda bulunan üç devlet adamı (DivanCall'daki DivanFigure'ler):
            // Kadı (halkın sesi, vezir kallavisi), Yeniçeri Ağası (kapıkulu börkü), Defterdar (divan ağası kaftanı)
            _viziers = new DivanFigure[3];
            _viziers[0] = DivanFigure.Create("Kadi", DivanFigureStyle.Vizier, B(-1.75f, 17.6f), fr);
            _viziers[1] = DivanFigure.Create("YeniceriAgasi", DivanFigureStyle.Kapikulu, B(0f, 17.05f), fr);
            _viziers[2] = DivanFigure.Create("Defterdar", DivanFigureStyle.Notable, B(1.75f, 17.6f), fr, 2);
            VizierHeads = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                _viziers[i].FacePoint(throne, true);
                VizierHeads[i] = _viziers[i].transform;
                _divanFigures.Add(_viziers[i]);
            }

            // Kâtip rahlesinin başında bağdaş kurmuş (DivanCall ile aynı yer)
            DivanFigure scribe = DivanFigure.Create("Katip", DivanFigureStyle.Scribe, B(-2.85f, 16.75f, 0.12f), fr);
            scribe.SitAt(B(-2.85f, 16.75f, 0.12f), B(-0.6f, 19.4f, 0f), true);
            _divanFigures.Add(scribe);

            // 4 Kapıkulu: halının iki yanında, teberli, halıya dönük
            Vector3[] guardPos = { B(-3.3f, 8f), B(3.3f, 8f), B(-3.3f, 14.5f), B(3.3f, 14.5f) };
            for (int i = 0; i < guardPos.Length; i++)
            {
                DivanFigure g = DivanFigure.Create("Kapikulu_" + i, DivanFigureStyle.Kapikulu, guardPos[i], fr);
                g.FacePoint(B(0f, i < 2 ? 8f : 14.5f), true);
                _divanFigures.Add(g);
            }

            // Divan ağaları sedirlerde (DivanCall ile aynı yerler)
            int v = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 2; k++)
                {
                    float y = 10f + 4f * k;
                    DivanFigure n = DivanFigure.Create("Aga_" + v, DivanFigureStyle.Notable, B(side * 6.42f, y, 0.48f), fr, v);
                    n.SitAt(B(side * 6.42f, y, 0.48f), B(0f, y + 0.5f));
                    _divanFigures.Add(n);
                    v++;
                }
            }

            // keçe: Kadı, Yeniçeri Ağası (ileri gelen), Defterdar, kâtip ve divan ağaları yaşlı; kapıkulları genç
            for (int i = 0; i < _divanFigures.Count; i++)
            {
                DivanFigure f = _divanFigures[i];
                AttachFelt(f, f.name.StartsWith("Kapikulu_") ? FeltCharacterId.Genc : FeltCharacterId.Buyuk);
            }
        }

        // =====================================================================
        // IŞIK MODU GEÇİŞLERİ (DİVAN GÜN BATIMI ÖNCESİ <-> ÇARŞI GÜN BATIMI)
        // =====================================================================
        public void ApplyDivanLightingMode()
        {
            _inBazaarMode = false;
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.25f;

            // Sahne directional ışığını Divan içinde kapat (gölgeyi ve huzmeyi batı pencereleri verir)
            FindSceneSun();
            if (_sceneDirectionalLight != null) _sceneDirectionalLight.enabled = false;

            StoryTimeOfDay.Preset preset = StoryTimeOfDay.Get(StoryTimeOfDay.Stage.PreSunset);
            StoryTimeOfDay.ApplyAmbient(preset, InteriorAmbient);
            if (_cam != null)
            {
                if (_postVolume == null) _postVolume = StoryTimeOfDay.ApplyPostFx(_cam, preset);
                else StoryTimeOfDay.UpdatePostFx(_postVolume, preset);
                ChapterOneFelt.TunePostFx(_postVolume, -6f, 4f, 0.28f, 0.3f);
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = ChapterOneFelt.Wool(new Color(0.09f, 0.06f, 0.045f, 1f));
            }
            if (_feltSky != null) _feltSky.enabled = false;

            for (int i = 0; i < _flames.Count; i++)
            {
                if (_flames[i].Light != null) _flames[i].Light.enabled = true;
            }

            Color sun = preset.SunColor;
            float beamA = Mathf.Lerp(0.012f, 0.085f, Mathf.InverseLerp(0.12f, 0.85f, preset.SunIntensity));
            for (int i = 0; i < _shafts.Count; i++)
            {
                SunShaft s = _shafts[i];
                AimShaft(s, preset.Elevation);
                if (s.Light != null)
                {
                    s.Light.enabled = true;
                    s.Light.color = sun;
                    s.Light.intensity = ShaftPerSun * preset.SunIntensity;
                }
                if (s.BeamMat != null)
                {
                    s.BeamMat.SetColor("_BaseColor", new Color(sun.r, sun.g * 0.92f, sun.b * 0.8f, beamA));
                }
            }

            Color glass = ChapterOneFelt.Wool(Color.Lerp(preset.SkyColor, preset.SunColor, 0.55f));
            for (int i = 0; i < _windowMats.Count; i++)
            {
                Material m = _windowMats[i];
                if (m == null) continue;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", glass);
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", glass * (0.5f + 2.2f * preset.SunIntensity));
                }
            }

            SetLanternsEnabled(false);
            SetAmbientSourcesPlaying(false);
        }

        /// <summary>
        /// Divan dağıldıktan sonra çarşı: güneş batmak üzere (DivanCall'daki zaman çizgisiyle uyumlu, PreSunset → Sunset arası).
        /// Batı yanı açık olduğu için uzun, turuncu ışık meydana yatar; fenerler yanmaya başlamış.
        /// </summary>
        public void ApplyBazaarLightingMode()
        {
            _inBazaarMode = true;
            FindSceneSun();
            if (_sceneDirectionalLight == null)
            {
                GameObject sunGo = new GameObject("BazaarSun");
                sunGo.transform.SetParent(transform, false);
                _sceneDirectionalLight = sunGo.AddComponent<Light>();
                _sceneDirectionalLight.type = LightType.Directional;
            }

            StoryTimeOfDay.Preset p = StoryTimeOfDay.Lerp(StoryTimeOfDay.Stage.PreSunset, StoryTimeOfDay.Stage.Sunset, 0.3f);
            // Oynanabilirlik: güneşi bir parça yukarıda tut (meydanın batı yarısı da aydınlansın)
            p.Elevation = Mathf.Max(p.Elevation, 8f);
            StoryTimeOfDay.Apply(_sceneDirectionalLight, p, 0f);
            StoryTimeOfDay.ApplyAmbient(p, 1.35f);
            // Keçe diorama: sis biraz hafif (uzak keçe gök ve kubbeler okunsun)
            StoryTimeOfDay.ApplyFog(p, 0.55f);
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.08f;
            if (_cam != null)
            {
                StoryTimeOfDay.ApplyBackground(_cam, p);
                // Silindirin üstünde kalan gök: keçe gökyüzünün üst katmanıyla aynı leylak-mavi
                if (_feltSky != null) _cam.backgroundColor = ChapterOneFelt.Wool(new Color(0.34f, 0.32f, 0.50f));
                else _cam.backgroundColor = ChapterOneFelt.Wool(p.SkyColor);
                if (_postVolume == null) _postVolume = StoryTimeOfDay.ApplyPostFx(_cam, p);
                else StoryTimeOfDay.UpdatePostFx(_postVolume, p);
                ChapterOneFelt.TunePostFx(_postVolume, -6f, 4f, 0.26f, 0.3f);
            }
            if (_feltSky != null) _feltSky.enabled = true;

            for (int i = 0; i < _flames.Count; i++)
            {
                if (_flames[i].Light != null) _flames[i].Light.enabled = false;
            }
            for (int i = 0; i < _shafts.Count; i++)
            {
                if (_shafts[i].Light != null) _shafts[i].Light.enabled = false;
            }

            _lampFactor = StoryTimeOfDay.LampFactor(p, 0.35f);
            SetLanternsEnabled(true);
            SetAmbientSourcesPlaying(true);
        }

        private void FindSceneSun()
        {
            if (_sceneDirectionalLight != null) return;
            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Include);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional) { _sceneDirectionalLight = lights[i]; break; }
            }
        }

        private void SetLanternsEnabled(bool on)
        {
            for (int i = 0; i < _lanterns.Count; i++)
            {
                if (_lanterns[i].Light != null) _lanterns[i].Light.enabled = on;
            }
        }

        private void SetAmbientSourcesPlaying(bool on)
        {
            if (_fountainSrc == null) return;
            if (on && !_fountainSrc.isPlaying) _fountainSrc.Play();
            else if (!on && _fountainSrc.isPlaying) _fountainSrc.Stop();
        }

        // =====================================================================
        // 2. & 3. PERDE: ÇARŞI MEYDANI (Z = 120)
        // =====================================================================
        private static readonly Color[] AwningColors =
        {
            new Color(0.55f, 0.20f, 0.15f), // kök boya
            new Color(0.80f, 0.74f, 0.60f), // ham keten
            new Color(0.24f, 0.28f, 0.42f), // çivit
            new Color(0.70f, 0.54f, 0.24f), // safran
            new Color(0.38f, 0.40f, 0.24f)  // zeytin
        };

        private Material _cobble, _plaster, _plasterWarm, _timber, _darkTimber, _roofTile, _stone, _shadowMat, _linen;

        private void BuildBazaarSquare(Transform root)
        {
            GameObject bazaar = new GameObject("BazaarSquare");
            bazaar.transform.SetParent(root, false);
            bazaar.transform.position = BazaarCenter;
            Transform b = bazaar.transform;

            _cobble = TrainingVisualUtils.CreateMaterial(new Color(0.50f, 0.45f, 0.38f), 0.12f);
            _plaster = TrainingVisualUtils.CreateMaterial(new Color(0.84f, 0.78f, 0.66f), 0.06f);
            _plasterWarm = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.68f, 0.52f), 0.06f);
            _timber = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.28f, 0.16f), 0.18f);
            _darkTimber = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.16f, 0.10f), 0.15f);
            _roofTile = TrainingVisualUtils.CreateMaterial(new Color(0.58f, 0.30f, 0.20f), 0.1f);
            _stone = TrainingVisualUtils.CreateMaterial(new Color(0.66f, 0.62f, 0.55f), 0.18f);
            _shadowMat = TrainingVisualUtils.CreateMaterial(new Color(0.09f, 0.07f, 0.06f), 0.05f);
            _linen = TrainingVisualUtils.CreateMaterial(new Color(0.84f, 0.78f, 0.64f), 0.05f);

            // Zemin: arnavut kaldırımı + şadırvan çevresinde açık renk taş halka
            Part("BazaarGround", PrimitiveType.Cube, b, new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(60f, 0.5f, 60f), _cobble);
            Part("FlagRing", PrimitiveType.Cylinder, b, new Vector3(0f, 0.005f, 0f), Vector3.zero, new Vector3(9f, 0.01f, 9f),
                TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.57f, 0.49f), 0.14f));
            Part("Path", PrimitiveType.Cube, b, new Vector3(0f, 0.004f, -10f), Vector3.zero, new Vector3(2.6f, 0.01f, 16f),
                TrainingVisualUtils.CreateMaterial(new Color(0.58f, 0.53f, 0.45f), 0.14f));

            // Üç yanda iki katlı dükkân sıraları (kuzey, doğu, güney), batıda alçak korkuluk
            BuildShopRow(b, new Vector3(0f, 0f, 18f), 180f, 36f, 0);     // kuzey (meydana bakar)
            BuildShopRow(b, new Vector3(18f, 0f, 0f), -90f, 36f, 1);     // doğu
            BuildShopRow(b, new Vector3(0f, 0f, -18f), 0f, 36f, 2);      // güney
            BuildWestParapet(b);
            BuildSkyline(b);

            BuildFountain(b);
            BuildPlaneTree(b, new Vector3(-13.2f, 0f, -12.6f));

            BuildMarketStall(b, "Stall_Bakery", new Vector3(-11.5f, 0f, -4.5f), 90f, 0);
            BuildMarketStall(b, "Stall_Fabric", new Vector3(11.5f, 0f, -4.5f), -90f, 1);
            BuildMarketStall(b, "Stall_Spices", new Vector3(-11.5f, 0f, 6.5f), 90f, 2);
            BuildMarketStall(b, "Stall_Pottery", new Vector3(11.5f, 0f, 6.5f), -90f, 3);
            BuildMarketStall(b, "Stall_Tea", new Vector3(0f, 0f, 13.5f), 180f, 4);

            BuildLanternLines(b);
            BuildScatteredProps(b);
            BuildPigeons(b);
            BuildCrowd(b);
            BuildIncident(b);
            BuildAmbientSources(b);
        }

        private GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
        {
            return TrainingVisualUtils.CreatePart(name, type, parent, pos, euler, scale, mat);
        }

        /// <summary>Meydana bakan dükkân sırası: taş/sıva zemin kat, kemerli dükkân ağızları, tenteler, ahşap çıkmalı üst kat, kiremit saçak.</summary>
        private void BuildShopRow(Transform parent, Vector3 localPos, float yaw, float length, int seed)
        {
            GameObject row = new GameObject("ShopRow_" + seed);
            row.transform.SetParent(parent, false);
            row.transform.localPosition = localPos;
            row.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Transform r = row.transform;
            // Yerel: +z meydana doğru, x boyunca uzanır

            Material wall = seed == 1 ? _plasterWarm : _plaster;
            Part("GroundFloor", PrimitiveType.Cube, r, new Vector3(0f, 1.7f, -0.6f), Vector3.zero, new Vector3(length, 3.4f, 1.2f), wall);
            Part("Plinth", PrimitiveType.Cube, r, new Vector3(0f, 0.25f, 0.02f), Vector3.zero, new Vector3(length, 0.5f, 0.1f), _stone);
            Part("Beam", PrimitiveType.Cube, r, new Vector3(0f, 3.45f, 0.15f), Vector3.zero, new Vector3(length, 0.22f, 0.4f), _darkTimber);
            // Üst kat: hafif çıkmalı, ahşap çatkılı
            Part("UpperFloor", PrimitiveType.Cube, r, new Vector3(0f, 4.7f, -0.2f), Vector3.zero, new Vector3(length, 2.3f, 1.2f), wall);
            Part("Eave", PrimitiveType.Cube, r, new Vector3(0f, 6.05f, 0.25f), new Vector3(-18f, 0f, 0f), new Vector3(length + 0.4f, 0.14f, 1.6f), _roofTile);
            Part("Roof", PrimitiveType.Cube, r, new Vector3(0f, 6.6f, -1.2f), new Vector3(-24f, 0f, 0f), new Vector3(length + 0.4f, 0.14f, 2.8f), _roofTile);

            int bays = Mathf.FloorToInt(length / 4.5f);
            float start = -(bays - 1) * 4.5f * 0.5f;
            for (int i = 0; i < bays; i++)
            {
                float x = start + i * 4.5f;
                // Dükkân ağzı (karanlık iç), üstünde kemer
                Part("ShopMouth", PrimitiveType.Cube, r, new Vector3(x, 1.25f, 0.01f), Vector3.zero, new Vector3(2.7f, 2.5f, 0.05f), _shadowMat);
                Part("Arch", PrimitiveType.Sphere, r, new Vector3(x, 2.5f, 0.012f), Vector3.zero, new Vector3(2.7f, 0.9f, 0.05f), _shadowMat);
                Part("ArchFrame", PrimitiveType.Cube, r, new Vector3(x - 1.42f, 1.4f, 0.03f), Vector3.zero, new Vector3(0.14f, 2.8f, 0.1f), _stone);
                Part("ArchFrame", PrimitiveType.Cube, r, new Vector3(x + 1.42f, 1.4f, 0.03f), Vector3.zero, new Vector3(0.14f, 2.8f, 0.1f), _stone);
                // Yarı açık kepenk
                Part("Shutter", PrimitiveType.Cube, r, new Vector3(x - 1.05f, 1.1f, 0.06f), new Vector3(0f, -25f, 0f), new Vector3(0.7f, 2.1f, 0.05f), _timber);

                // Tente (iki renkli çizgili)
                Color ca = AwningColors[(i + seed * 2) % AwningColors.Length];
                Color cb = AwningColors[(i + seed * 2 + 1) % AwningColors.Length];
                BuildStripedAwning(r, new Vector3(x, 3.05f, 0.75f), 3.2f, 1.5f, 22f, ca, cb, 5);

                // Dükkân ağzında mal: çuvallar, testiler ya da asılı kilimler
                int kind = (i + seed) % 3;
                if (kind == 0)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        Part("Sack", PrimitiveType.Sphere, r, new Vector3(x - 0.7f + k * 0.6f, 0.32f, 0.55f), Vector3.zero, new Vector3(0.5f, 0.62f, 0.45f), _linen);
                    }
                }
                else if (kind == 1)
                {
                    Material clay = TrainingVisualUtils.CreateMaterial(new Color(0.66f, 0.38f, 0.24f), 0.2f);
                    for (int k = 0; k < 3; k++)
                    {
                        BuildJug(r, new Vector3(x - 0.6f + k * 0.55f, 0f, 0.45f), 0.8f + 0.2f * (k % 2), clay);
                    }
                }
                else
                {
                    FeltWorld.StitchBuilder kst = new FeltWorld.StitchBuilder();
                    for (int k = 0; k < 2; k++)
                    {
                        // Asılı keçe kilimin ön yüzünde krem kenar dikişi
                        kst.Rect(new Vector3(x - 0.5f + k * 1f, 1.7f, 0.135f), Vector3.right, Vector3.up, Vector3.forward, 0.85f, 1.5f, 0.05f);
                    }
                    kst.Build("KilimStitches", r, new Color(0.92f, 0.87f, 0.74f));
                    for (int k = 0; k < 2; k++)
                    {
                        Color c1 = AwningColors[(k + i) % AwningColors.Length];
                        Part("HangingKilim", PrimitiveType.Cube, r, new Vector3(x - 0.5f + k * 1f, 1.7f, 0.12f), Vector3.zero, new Vector3(0.85f, 1.5f, 0.03f),
                            TrainingVisualUtils.CreateMaterial(c1, 0.05f));
                        Part("KilimBand", PrimitiveType.Cube, r, new Vector3(x - 0.5f + k * 1f, 1.7f, 0.14f), Vector3.zero, new Vector3(0.86f, 0.18f, 0.03f),
                            TrainingVisualUtils.CreateMaterial(AwningColors[(k + i + 2) % AwningColors.Length], 0.05f));
                    }
                }

                // Üst kat: kafesli pencere + çıkma dikmeleri
                Part("Window", PrimitiveType.Cube, r, new Vector3(x, 4.7f, 0.42f), Vector3.zero, new Vector3(1.1f, 1.2f, 0.05f), _shadowMat);
                Part("Kafes", PrimitiveType.Cube, r, new Vector3(x, 4.7f, 0.45f), Vector3.zero, new Vector3(1.0f, 1.1f, 0.03f),
                    TrainingVisualUtils.CreateMaterial(new Color(0.34f, 0.23f, 0.14f), 0.2f));
                Part("Post", PrimitiveType.Cube, r, new Vector3(x + 2.25f, 4.7f, 0.42f), Vector3.zero, new Vector3(0.14f, 2.3f, 0.12f), _darkTimber);
                Part("Bracket", PrimitiveType.Cube, r, new Vector3(x + 2.25f, 3.7f, 0.3f), new Vector3(45f, 0f, 0f), new Vector3(0.12f, 0.12f, 0.5f), _darkTimber);
            }

            // Kuzey sırasının üstünde fener askıları için duvar fenerleri
            for (int i = 0; i < bays; i += 2)
            {
                float x = start + i * 4.5f + 2.25f;
                Vector3 lp = r.TransformPoint(new Vector3(x, 2.9f, 0.45f));
                AddLantern(r, lp, 0.9f, 5.5f, i % 4 == 0);
            }
        }

        private void BuildStripedAwning(Transform parent, Vector3 localPos, float width, float depth, float tilt, Color a, Color b, int stripes)
        {
            GameObject aw = new GameObject("Awning");
            aw.transform.SetParent(parent, false);
            aw.transform.localPosition = localPos;
            aw.transform.localRotation = Quaternion.Euler(-tilt, 0f, 0f);
            Material ma = TrainingVisualUtils.CreateMaterial(a, 0.05f);
            Material mb = TrainingVisualUtils.CreateMaterial(b, 0.05f);
            float sw = width / stripes;
            for (int s = 0; s < stripes; s++)
            {
                Part("Stripe", PrimitiveType.Cube, aw.transform, new Vector3(-width * 0.5f + sw * (s + 0.5f), 0f, 0f), Vector3.zero,
                    new Vector3(sw + 0.002f, 0.04f, depth), s % 2 == 0 ? ma : mb);
            }
            // Saçak (sarkan kenar)
            Part("Valance", PrimitiveType.Cube, aw.transform, new Vector3(0f, -0.12f, depth * 0.5f), new Vector3(tilt, 0f, 0f), new Vector3(width, 0.24f, 0.03f), ma);
        }

        private void BuildJug(Transform parent, Vector3 localPos, float size, Material clay)
        {
            Part("JugBody", PrimitiveType.Sphere, parent, localPos + new Vector3(0f, 0.28f * size, 0f), Vector3.zero, new Vector3(0.36f, 0.44f, 0.36f) * size, clay);
            Part("JugNeck", PrimitiveType.Cylinder, parent, localPos + new Vector3(0f, 0.55f * size, 0f), Vector3.zero, new Vector3(0.13f, 0.09f, 0.13f) * size, clay);
            Part("JugLip", PrimitiveType.Cylinder, parent, localPos + new Vector3(0f, 0.64f * size, 0f), Vector3.zero, new Vector3(0.18f, 0.02f, 0.18f) * size, clay);
        }

        private void BuildWestParapet(Transform parent)
        {
            // Batı: alçak taş korkuluk ve köşelerde iki kule ayağı; ardında gün batımına açılan şehir
            Part("Parapet", PrimitiveType.Cube, parent, new Vector3(-18f, 0.45f, 0f), Vector3.zero, new Vector3(0.6f, 0.9f, 36f), _stone);
            Part("ParapetCap", PrimitiveType.Cube, parent, new Vector3(-18f, 0.93f, 0f), Vector3.zero, new Vector3(0.8f, 0.08f, 36.2f),
                TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.70f, 0.62f), 0.2f));
            for (int i = -3; i <= 3; i++)
            {
                Part("ParapetPost", PrimitiveType.Cube, parent, new Vector3(-18f, 0.6f, i * 5.2f), Vector3.zero, new Vector3(0.7f, 1.2f, 0.7f), _stone);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Part("CornerPier", PrimitiveType.Cube, parent, new Vector3(-17.4f, 3.3f, s * 17.6f), Vector3.zero, new Vector3(1.6f, 6.6f, 1.6f), _plaster);
            }
            // Korkuluk dibinde, batıya bakan oturak
            Part("Bench", PrimitiveType.Cube, parent, new Vector3(-16.9f, 0.42f, 4f), Vector3.zero, new Vector3(0.6f, 0.12f, 5f), _timber);
        }

        private void BuildSkyline(Transform parent)
        {
            // Uzak şehir silueti: puslu, koyu kubbeler ve minareler (sis ve gün batımı gökyüzüyle eriyip gider)
            Material far = TrainingVisualUtils.CreateMaterial(new Color(0.34f, 0.30f, 0.32f), 0.05f);
            Material nearFar = TrainingVisualUtils.CreateMaterial(new Color(0.46f, 0.38f, 0.34f), 0.05f);
            // Korkuluğun ötesinde aşağıda kalan şehir zemini (boşluk görünmesin)
            Part("LowerCity", PrimitiveType.Cube, parent, new Vector3(-62f, -4.4f, 0f), Vector3.zero, new Vector3(64f, 0.5f, 140f),
                TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.25f, 0.22f), 0.05f));
            Part("Slope", PrimitiveType.Cube, parent, new Vector3(-32.5f, -2.3f, 0f), new Vector3(0f, 0f, -55f), new Vector3(0.5f, 5.4f, 140f),
                TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.36f, 0.30f), 0.05f));
            BuildMosque(parent, new Vector3(-62f, -6f, 14f), 1.6f, far);
            BuildMosque(parent, new Vector3(-48f, -4f, -22f), 1.0f, nearFar);
            BuildMosque(parent, new Vector3(6f, 0f, 46f), 1.25f, nearFar);
            System.Random rng = new System.Random(7);
            for (int i = 0; i < 14; i++)
            {
                float z = -30f + i * 4.6f;
                float h = 3f + (float)rng.NextDouble() * 5f;
                Part("FarRoof", PrimitiveType.Cube, parent, new Vector3(-36f - (float)rng.NextDouble() * 10f, h * 0.5f - 4f, z), new Vector3(0f, (float)rng.NextDouble() * 20f, 0f),
                    new Vector3(5f, h, 4f), far);
            }
        }

        private void BuildMosque(Transform parent, Vector3 pos, float s, Material mat)
        {
            Part("MosqueBase", PrimitiveType.Cube, parent, pos + new Vector3(0f, 4f * s, 0f), Vector3.zero, new Vector3(16f, 8f, 16f) * s, mat);
            Part("MosqueDrum", PrimitiveType.Cylinder, parent, pos + new Vector3(0f, 9f * s, 0f), Vector3.zero, new Vector3(11f, 1.2f, 11f) * s, mat);
            Part("MosqueDome", PrimitiveType.Sphere, parent, pos + new Vector3(0f, 10f * s, 0f), Vector3.zero, new Vector3(11f, 9f, 11f) * s, mat);
            for (int k = -1; k <= 1; k += 2)
            {
                Part("HalfDome", PrimitiveType.Sphere, parent, pos + new Vector3(0f, 8f * s, k * 6f * s), Vector3.zero, new Vector3(8f, 5f, 6f) * s, mat);
                Part("Minaret", PrimitiveType.Cylinder, parent, pos + new Vector3(k * 10f * s, 11f * s, 9f * s), Vector3.zero, new Vector3(1.1f, 11f, 1.1f) * s, mat);
                Part("Balcony", PrimitiveType.Cylinder, parent, pos + new Vector3(k * 10f * s, 17f * s, 9f * s), Vector3.zero, new Vector3(1.7f, 0.2f, 1.7f) * s, mat);
                Part("Spire", PrimitiveType.Capsule, parent, pos + new Vector3(k * 10f * s, 23f * s, 9f * s), Vector3.zero, new Vector3(0.9f, 2.2f, 0.9f) * s, mat);
            }
        }

        private void BuildFountain(Transform parent)
        {
            // Şadırvan: geniş taş havuz, çevresinde oturak taşı, ortada kubbecikli lüleli taş
            Material rim = TrainingVisualUtils.CreateMaterial(new Color(0.72f, 0.69f, 0.63f), 0.22f);
            Material water = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.34f, 0.38f), 0.9f);
            Material brass = TrainingVisualUtils.CreateMaterial(new Color(0.72f, 0.56f, 0.26f), 0.6f, 0.6f);
            Part("FountainStep", PrimitiveType.Cylinder, parent, new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(4.4f, 0.08f, 4.4f), _stone);
            Part("FountainBasin", PrimitiveType.Cylinder, parent, new Vector3(0f, 0.38f, 0f), Vector3.zero, new Vector3(3.6f, 0.38f, 3.6f), rim);
            Part("FountainWater", PrimitiveType.Cylinder, parent, new Vector3(0f, 0.7f, 0f), Vector3.zero, new Vector3(3.2f, 0.04f, 3.2f), water);
            Part("FountainPier", PrimitiveType.Cylinder, parent, new Vector3(0f, 1.3f, 0f), Vector3.zero, new Vector3(0.9f, 0.65f, 0.9f), rim);
            Part("FountainCap", PrimitiveType.Sphere, parent, new Vector3(0f, 1.95f, 0f), Vector3.zero, new Vector3(1.0f, 0.6f, 1.0f), rim);
            Part("FountainFinial", PrimitiveType.Cylinder, parent, new Vector3(0f, 2.35f, 0f), Vector3.zero, new Vector3(0.08f, 0.15f, 0.08f), brass);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Part("Spout", PrimitiveType.Cylinder, parent, d * 0.5f + new Vector3(0f, 1.35f, 0f), new Vector3(90f, a, 0f), new Vector3(0.05f, 0.12f, 0.05f), brass);
            }
        }

        private void BuildPlaneTree(Transform parent, Vector3 pos)
        {
            // Çınar: kalın gövde, geniş yaprak kümeleri, çevresinde ahşap seki
            Material bark = TrainingVisualUtils.CreateMaterial(new Color(0.48f, 0.42f, 0.34f), 0.1f);
            Material leaf = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.38f, 0.18f), 0.05f);
            Material leaf2 = TrainingVisualUtils.CreateMaterial(new Color(0.38f, 0.42f, 0.20f), 0.05f);
            Part("Trunk", PrimitiveType.Cylinder, parent, pos + new Vector3(0f, 2.6f, 0f), Vector3.zero, new Vector3(1.0f, 2.6f, 1.0f), bark);
            Part("Limb", PrimitiveType.Cylinder, parent, pos + new Vector3(0.8f, 5.4f, 0.4f), new Vector3(0f, 0f, -35f), new Vector3(0.5f, 1.6f, 0.5f), bark);
            Part("Limb", PrimitiveType.Cylinder, parent, pos + new Vector3(-0.6f, 5.6f, -0.5f), new Vector3(20f, 0f, 30f), new Vector3(0.45f, 1.5f, 0.45f), bark);
            Vector3[] crowns =
            {
                new Vector3(0f, 7.6f, 0f), new Vector3(2.2f, 7.0f, 1.0f), new Vector3(-2.0f, 7.2f, -0.8f),
                new Vector3(0.8f, 8.4f, -1.6f), new Vector3(-0.6f, 6.8f, 2.0f), new Vector3(2.4f, 6.4f, -1.8f)
            };
            for (int i = 0; i < crowns.Length; i++)
            {
                float s = 3.6f + (i % 3) * 0.6f;
                Part("Crown", PrimitiveType.Sphere, parent, pos + crowns[i], Vector3.zero, new Vector3(s, s * 0.7f, s), i % 2 == 0 ? leaf : leaf2);
            }
            // Seki
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 45f;
                Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Part("Seki", PrimitiveType.Cube, parent, pos + d * 1.25f + new Vector3(0f, 0.25f, 0f), new Vector3(0f, a, 0f), new Vector3(1.8f, 0.5f, 0.6f), _timber);
            }
        }

        /// <summary>Tezgâh: tahta tezgâh, dört direk, eğik çizgili tente ve tezgâhın türüne göre malları.</summary>
        private void BuildMarketStall(Transform parent, string name, Vector3 localPos, float yaw, int kind)
        {
            GameObject stall = new GameObject(name);
            stall.transform.SetParent(parent, false);
            stall.transform.localPosition = localPos;
            // Eski yerleşimdeki yaw değerleri tezgâhın arkasını gösterir; +180 ile ön yüz (yerel -z) meydana döner
            stall.transform.localRotation = Quaternion.Euler(0f, yaw + 180f, 0f);
            Transform s = stall.transform;
            // Yerel: -z müşteriye (meydana) doğru

            Part("Counter", PrimitiveType.Cube, s, new Vector3(0f, 0.5f, -0.1f), Vector3.zero, new Vector3(3.8f, 1.0f, 1.1f), _timber);
            Part("CounterTop", PrimitiveType.Cube, s, new Vector3(0f, 1.02f, -0.1f), Vector3.zero, new Vector3(3.95f, 0.06f, 1.2f), _darkTimber);
            for (int k = 0; k < 4; k++)
            {
                Part("Plank", PrimitiveType.Cube, s, new Vector3(-1.4f + k * 0.95f, 0.5f, -0.66f), Vector3.zero, new Vector3(0.04f, 0.95f, 0.02f), _darkTimber);
            }
            Part("Post_FL", PrimitiveType.Cylinder, s, new Vector3(-1.9f, 1.4f, -0.75f), Vector3.zero, new Vector3(0.1f, 1.4f, 0.1f), _darkTimber);
            Part("Post_FR", PrimitiveType.Cylinder, s, new Vector3(1.9f, 1.4f, -0.75f), Vector3.zero, new Vector3(0.1f, 1.4f, 0.1f), _darkTimber);
            Part("Post_BL", PrimitiveType.Cylinder, s, new Vector3(-1.9f, 1.65f, 0.75f), Vector3.zero, new Vector3(0.1f, 1.65f, 0.1f), _darkTimber);
            Part("Post_BR", PrimitiveType.Cylinder, s, new Vector3(1.9f, 1.65f, 0.75f), Vector3.zero, new Vector3(0.1f, 1.65f, 0.1f), _darkTimber);

            Color ca = AwningColors[kind % AwningColors.Length];
            Color cb = AwningColors[1];
            if (kind == 1) cb = AwningColors[3];
            // Tente arkadan öne doğru alçalır (yerel -z müşteriye)
            GameObject aw = new GameObject("AwningPivot");
            aw.transform.SetParent(s, false);
            aw.transform.localPosition = new Vector3(0f, 3.05f, 0f);
            aw.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            BuildStripedAwning(aw.transform, Vector3.zero, 4.3f, 2.1f, 9f, ca, cb, 7);

            switch (kind)
            {
                case 0: // Fırın: somunlar, simit sırığı, sepetler
                {
                    Material bread = TrainingVisualUtils.CreateMaterial(new Color(0.70f, 0.46f, 0.22f), 0.15f);
                    Material bread2 = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.58f, 0.32f), 0.15f);
                    for (int i = 0; i < 7; i++)
                    {
                        Part("Loaf", PrimitiveType.Sphere, s, new Vector3(-1.5f + i * 0.5f, 1.12f, -0.25f + (i % 2) * 0.3f), new Vector3(0f, i * 25f, 0f),
                            new Vector3(0.38f, 0.16f, 0.24f), i % 2 == 0 ? bread : bread2);
                    }
                    Part("SimitPole", PrimitiveType.Cylinder, s, new Vector3(1.75f, 1.6f, -0.3f), Vector3.zero, new Vector3(0.04f, 0.5f, 0.04f), _darkTimber);
                    for (int i = 0; i < 5; i++)
                    {
                        Part("Simit", PrimitiveType.Cylinder, s, new Vector3(1.75f, 1.3f + i * 0.13f, -0.3f), new Vector3(0f, i * 30f, 0f), new Vector3(0.22f, 0.03f, 0.22f), bread);
                    }
                    BuildBasket(s, new Vector3(-1.2f, 0f, -1.05f), bread);
                    break;
                }
                case 1: // Kumaşçı: top kumaşlar ve sarkıtılmış kumaşlar
                {
                    Color[] cloth =
                    {
                        new Color(0.55f, 0.18f, 0.16f), new Color(0.22f, 0.26f, 0.46f), new Color(0.74f, 0.62f, 0.34f),
                        new Color(0.30f, 0.40f, 0.30f), new Color(0.86f, 0.82f, 0.72f), new Color(0.46f, 0.22f, 0.32f)
                    };
                    for (int i = 0; i < 6; i++)
                    {
                        Material m = TrainingVisualUtils.CreateMaterial(cloth[i], 0.1f);
                        Part("Bolt", PrimitiveType.Cylinder, s, new Vector3(-1.5f + i * 0.6f, 1.15f + (i % 2) * 0.05f, -0.15f), new Vector3(0f, 0f, 90f),
                            new Vector3(0.22f, 0.5f, 0.22f), m);
                        if (i % 2 == 0)
                        {
                            Part("Drape", PrimitiveType.Cube, s, new Vector3(-1.6f + i * 0.7f, 2.1f, 0.65f), Vector3.zero, new Vector3(0.6f, 1.6f, 0.03f), m);
                        }
                    }
                    break;
                }
                case 2: // Baharatçı: çuvallarda tepeleme baharat, küçük kaseler
                {
                    Color[] spice =
                    {
                        new Color(0.80f, 0.50f, 0.12f), new Color(0.58f, 0.16f, 0.10f), new Color(0.46f, 0.30f, 0.16f),
                        new Color(0.70f, 0.62f, 0.26f), new Color(0.36f, 0.34f, 0.16f)
                    };
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 p = new Vector3(-1.5f + i * 0.75f, 1.05f, -0.15f);
                        Part("SpiceSack", PrimitiveType.Cylinder, s, p + new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.5f, 0.12f, 0.5f), _linen);
                        Part("SpiceHeap", PrimitiveType.Sphere, s, p + new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(0.46f, 0.3f, 0.46f),
                            TrainingVisualUtils.CreateMaterial(spice[i], 0.05f));
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        Part("Sack", PrimitiveType.Sphere, s, new Vector3(-1.2f + i * 0.9f, 0.35f, -1.0f), Vector3.zero, new Vector3(0.55f, 0.7f, 0.5f), _linen);
                    }
                    break;
                }
                case 3: // Çömlekçi: testiler, çini tabaklar
                {
                    Material clay = TrainingVisualUtils.CreateMaterial(new Color(0.66f, 0.38f, 0.24f), 0.2f);
                    Material glaze = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.86f, 0.80f), 0.6f);
                    Material blue = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.32f, 0.58f), 0.6f);
                    for (int i = 0; i < 4; i++) BuildJug(s, new Vector3(-1.4f + i * 0.9f, 1.05f, -0.2f), 0.7f, clay);
                    for (int i = 0; i < 4; i++)
                    {
                        Part("Plate", PrimitiveType.Cylinder, s, new Vector3(-1.4f + i * 0.9f, 2.0f, 0.68f), new Vector3(90f, 0f, 0f), new Vector3(0.42f, 0.01f, 0.42f), glaze);
                        Part("PlateRim", PrimitiveType.Cylinder, s, new Vector3(-1.4f + i * 0.9f, 2.0f, 0.66f), new Vector3(90f, 0f, 0f), new Vector3(0.2f, 0.012f, 0.2f), blue);
                    }
                    for (int i = 0; i < 3; i++) BuildJug(s, new Vector3(-1.0f + i * 1.0f, 0f, -1.05f), 1.2f, clay);
                    break;
                }
                default: // Kahveci / şerbetçi: bakır güğüm, cezveler, alçak iskemleler
                {
                    Material copper = TrainingVisualUtils.CreateMaterial(new Color(0.70f, 0.38f, 0.22f), 0.6f, 0.7f);
                    Part("Gugum", PrimitiveType.Sphere, s, new Vector3(-1.2f, 1.3f, -0.1f), Vector3.zero, new Vector3(0.4f, 0.5f, 0.4f), copper);
                    Part("GugumNeck", PrimitiveType.Cylinder, s, new Vector3(-1.2f, 1.62f, -0.1f), Vector3.zero, new Vector3(0.12f, 0.12f, 0.12f), copper);
                    for (int i = 0; i < 4; i++)
                    {
                        Part("Cezve", PrimitiveType.Cylinder, s, new Vector3(-0.3f + i * 0.4f, 1.12f, -0.2f), Vector3.zero, new Vector3(0.12f, 0.08f, 0.12f), copper);
                        Part("HangingPot", PrimitiveType.Sphere, s, new Vector3(-1.4f + i * 0.9f, 2.4f, 0.6f), Vector3.zero, new Vector3(0.22f, 0.2f, 0.22f), copper);
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        Part("Stool", PrimitiveType.Cylinder, s, new Vector3(-1.6f + i * 1.6f, 0.22f, -2.0f), Vector3.zero, new Vector3(0.42f, 0.22f, 0.42f), _timber);
                    }
                    break;
                }
            }

            AddLantern(s, s.TransformPoint(new Vector3(1.9f, 2.55f, -0.95f)), 1.1f, 6f, kind == 4 || kind == 0);
        }

        private void BuildBasket(Transform parent, Vector3 localPos, Material content)
        {
            Material wicker = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.48f, 0.28f), 0.08f);
            Part("Basket", PrimitiveType.Cylinder, parent, localPos + new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.6f, 0.22f, 0.6f), wicker);
            Part("BasketFill", PrimitiveType.Sphere, parent, localPos + new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.55f, 0.18f, 0.55f), content);
        }

        private void AddLantern(Transform parent, Vector3 worldPos, float intensity, float range, bool withLight)
        {
            Material glass = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.82f, 0.55f), 0.6f, 0f, new Color(1.2f, 0.62f, 0.24f));
            Material metal = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.16f, 0.12f), 0.4f, 0.4f);
            GameObject l = new GameObject("Lantern");
            l.transform.SetParent(parent, true);
            l.transform.position = worldPos;
            Part("LanternCap", PrimitiveType.Cylinder, l.transform, new Vector3(0f, 0.16f, 0f), Vector3.zero, new Vector3(0.2f, 0.03f, 0.2f), metal);
            Part("LanternGlass", PrimitiveType.Cylinder, l.transform, Vector3.zero, Vector3.zero, new Vector3(0.16f, 0.13f, 0.16f), glass);
            Part("LanternBase", PrimitiveType.Cylinder, l.transform, new Vector3(0f, -0.14f, 0f), Vector3.zero, new Vector3(0.18f, 0.02f, 0.18f), metal);
            if (!withLight) return;
            Light light = l.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = LanternColor;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.enabled = false;
            _lanterns.Add(new FlickerLight { Light = light, BaseIntensity = intensity, Seed = Random.value * 100f });
        }

        private void BuildLanternLines(Transform parent)
        {
            // Meydanın üstünden geçen iki ip: üzerinde fenerler ve küçük bez flamalar
            Material rope = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.24f, 0.18f), 0.1f);
            Vector3[,] lines =
            {
                { new Vector3(-17f, 5.4f, -9f), new Vector3(17f, 5.4f, -9f) },
                { new Vector3(-17f, 5.2f, 9.5f), new Vector3(17f, 5.2f, 9.5f) }
            };
            for (int li = 0; li < 2; li++)
            {
                Vector3 a = lines[li, 0];
                Vector3 c = lines[li, 1];
                int segs = 10;
                for (int i = 0; i < segs; i++)
                {
                    float t0 = (float)i / segs, t1 = (float)(i + 1) / segs;
                    Vector3 p0 = Vector3.Lerp(a, c, t0) + Vector3.down * Sag(t0);
                    Vector3 p1 = Vector3.Lerp(a, c, t1) + Vector3.down * Sag(t1);
                    Vector3 mid = (p0 + p1) * 0.5f;
                    GameObject seg = Part("Rope", PrimitiveType.Cylinder, parent, mid, Vector3.zero, new Vector3(0.03f, (p1 - p0).magnitude * 0.5f, 0.03f), rope);
                    seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (p1 - p0).normalized);
                    // Bez flamalar
                    Color fc = AwningColors[(i + li) % AwningColors.Length];
                    Part("Pennant", PrimitiveType.Cube, parent, mid + new Vector3(0f, -0.2f, 0f), Vector3.zero, new Vector3(0.36f, 0.4f, 0.01f),
                        TrainingVisualUtils.CreateMaterial(fc, 0.05f));
                }
                for (int k = 1; k <= 3; k++)
                {
                    float t = k / 4f;
                    Vector3 p = Vector3.Lerp(a, c, t) + Vector3.down * (Sag(t) + 0.3f);
                    AddLantern(parent, parent.TransformPoint(p), 1.4f, 8f, true);
                }
            }
        }

        private static float Sag(float t)
        {
            return Mathf.Sin(t * Mathf.PI) * 0.9f;
        }

        private void BuildScatteredProps(Transform parent)
        {
            // El arabası, fıçılar, sandıklar, yere serilmiş kilim — meydanın boş görünmemesi için
            Material wheel = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.20f, 0.12f), 0.15f);
            GameObject cart = new GameObject("HandCart");
            cart.transform.SetParent(parent, false);
            cart.transform.localPosition = new Vector3(13.5f, 0f, -12.5f);
            cart.transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
            Part("Bed", PrimitiveType.Cube, cart.transform, new Vector3(0f, 0.75f, 0f), new Vector3(0f, 0f, 4f), new Vector3(1.3f, 0.12f, 2.1f), _timber);
            Part("Side", PrimitiveType.Cube, cart.transform, new Vector3(0.62f, 0.95f, 0f), Vector3.zero, new Vector3(0.06f, 0.35f, 2.1f), _timber);
            Part("Side", PrimitiveType.Cube, cart.transform, new Vector3(-0.62f, 0.95f, 0f), Vector3.zero, new Vector3(0.06f, 0.35f, 2.1f), _timber);
            Part("WheelL", PrimitiveType.Cylinder, cart.transform, new Vector3(-0.75f, 0.5f, 0.2f), new Vector3(0f, 0f, 90f), new Vector3(1f, 0.05f, 1f), wheel);
            Part("WheelR", PrimitiveType.Cylinder, cart.transform, new Vector3(0.75f, 0.5f, 0.2f), new Vector3(0f, 0f, 90f), new Vector3(1f, 0.05f, 1f), wheel);
            Part("Handle", PrimitiveType.Cube, cart.transform, new Vector3(0f, 0.55f, -1.5f), new Vector3(-15f, 0f, 0f), new Vector3(0.9f, 0.06f, 1.2f), _darkTimber);
            for (int i = 0; i < 4; i++)
            {
                Part("CartSack", PrimitiveType.Sphere, cart.transform, new Vector3(-0.3f + (i % 2) * 0.6f, 1.05f, -0.5f + (i / 2) * 0.9f), Vector3.zero, new Vector3(0.55f, 0.4f, 0.75f), _linen);
            }

            Material barrel = TrainingVisualUtils.CreateMaterial(new Color(0.44f, 0.30f, 0.18f), 0.15f);
            Vector3[] barrels = { new Vector3(14.6f, 0f, 1.2f), new Vector3(15.2f, 0f, 2.1f), new Vector3(-14.8f, 0f, 1.0f), new Vector3(7.5f, 0f, 14.6f) };
            for (int i = 0; i < barrels.Length; i++)
            {
                Part("Barrel", PrimitiveType.Cylinder, parent, barrels[i] + new Vector3(0f, 0.5f, 0f), Vector3.zero, new Vector3(0.75f, 0.5f, 0.75f), barrel);
                Part("Hoop", PrimitiveType.Cylinder, parent, barrels[i] + new Vector3(0f, 0.78f, 0f), Vector3.zero, new Vector3(0.78f, 0.03f, 0.78f), _darkTimber);
            }
            Vector3[] crates = { new Vector3(-14.5f, 0f, -8.6f), new Vector3(-14.9f, 0f, -7.6f), new Vector3(14.2f, 0f, 10.4f), new Vector3(-7.4f, 0f, 15.2f) };
            for (int i = 0; i < crates.Length; i++)
            {
                Part("Crate", PrimitiveType.Cube, parent, crates[i] + new Vector3(0f, 0.3f, 0f), new Vector3(0f, i * 17f, 0f), new Vector3(0.75f, 0.6f, 0.6f), _timber);
            }
            // Yere serilmiş kilim (kilimci önünde)
            Part("FloorKilim", PrimitiveType.Cube, parent, new Vector3(13.8f, 0.012f, -0.9f), new Vector3(0f, 8f, 0f), new Vector3(1.6f, 0.02f, 2.4f),
                TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.20f, 0.15f), 0.05f));
            Part("FloorKilimBorder", PrimitiveType.Cube, parent, new Vector3(13.8f, 0.014f, -0.9f), new Vector3(0f, 8f, 0f), new Vector3(1.2f, 0.02f, 2.0f),
                TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.28f, 0.42f), 0.05f));
            // Yer kiliminin iki katında el dikişi (8° dönük)
            Quaternion kq = Quaternion.Euler(0f, 8f, 0f);
            Vector3 kc = new Vector3(13.8f, 0f, -0.9f);
            FeltWorld.StitchBuilder fk = new FeltWorld.StitchBuilder(0.03f, 0.02f, 0.007f);
            fk.Rect(kc + new Vector3(0f, 0.022f, 0f), kq * Vector3.right, kq * Vector3.forward, Vector3.up, 1.6f, 2.4f, 0.07f);
            fk.Rect(kc + new Vector3(0f, 0.024f, 0f), kq * Vector3.right, kq * Vector3.forward, Vector3.up, 1.2f, 2.0f, 0.06f);
            fk.Build("FloorKilimStitches", parent, new Color(0.93f, 0.86f, 0.70f));
        }

        private void BuildPigeons(Transform parent)
        {
            Material grey = TrainingVisualUtils.CreateMaterial(new Color(0.48f, 0.48f, 0.52f), 0.2f);
            Material dark = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.30f, 0.34f), 0.25f);
            System.Random rng = new System.Random(3);
            for (int i = 0; i < 9; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rr = 4.6f + (float)rng.NextDouble() * 1.6f;
                Vector3 home = new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                if (home.z > 4f && Mathf.Abs(home.x) < 4f) home.z = -home.z; // yankesici köşesinden uzak dur
                GameObject p = new GameObject("Pigeon_" + i);
                p.transform.SetParent(parent, false);
                p.transform.localPosition = home;
                p.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                Part("Body", PrimitiveType.Sphere, p.transform, new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.16f, 0.14f, 0.26f), grey);
                Part("Head", PrimitiveType.Sphere, p.transform, new Vector3(0f, 0.22f, 0.11f), Vector3.zero, new Vector3(0.09f, 0.09f, 0.09f), dark);
                Part("Tail", PrimitiveType.Cube, p.transform, new Vector3(0f, 0.12f, -0.16f), new Vector3(-15f, 0f, 0f), new Vector3(0.1f, 0.02f, 0.12f), dark);
                _pigeons.Add(new Pigeon { Body = p.transform, Home = home, Phase = (float)rng.NextDouble() * 10f });
            }
            AttachFeltPigeons();
        }

        private void BuildCrowd(Transform parent)
        {
            // --- Kulak verilecek üç konuşma (sırayla: fırıncı & müşteri, kumaşçı & baharatçı, ihtiyar & emekli asker) ---
            Vector3[] localConvPos =
            {
                new Vector3(-7.6f, 0f, -4.5f),
                new Vector3(7.6f, 0f, -4.5f),
                new Vector3(-3.2f, 0f, 2.2f)
            };
            BazaarFigureStyle[,] styles =
            {
                { BazaarFigureStyle.Baker, BazaarFigureStyle.Townsman },
                { BazaarFigureStyle.Merchant, BazaarFigureStyle.Merchant },
                { BazaarFigureStyle.Elder, BazaarFigureStyle.RetiredSoldier }
            };

            ConversationPositions = new Vector3[3];
            ConversationMarkers = new Transform[3];
            _pairs = new BazaarFigure[3, 2];
            _listened = new bool[3];
            _markerBoost = new float[3];
            Material markerMat = TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.78f, 0.42f), 0.7f, 0.3f, new Color(0.55f, 0.36f, 0.10f));

            for (int i = 0; i < 3; i++)
            {
                Vector3 lp = localConvPos[i];
                Vector3 wp = BazaarCenter + lp;
                ConversationPositions[i] = wp;

                BazaarFigure a = BazaarFigure.Create("Conv" + i + "_A", styles[i, 0], wp + new Vector3(-0.55f, 0f, 0f), parent, i * 2);
                BazaarFigure c = BazaarFigure.Create("Conv" + i + "_B", styles[i, 1], wp + new Vector3(0.55f, 0f, 0.15f), parent, i * 2 + 3);
                a.FacePoint(c.transform.position, true);
                c.FacePoint(a.transform.position, true);
                AttachFelt(a, styles[i, 0]);
                AttachFelt(c, styles[i, 1]);
                _pairs[i, 0] = a;
                _pairs[i, 1] = c;

                // Sessiz bir işaret: başların üstünde küçük pirinç baklava (dinlenince söner)
                GameObject mark = Part("ConvMarker_" + i, PrimitiveType.Cube, parent, lp + new Vector3(0f, 2.35f, 0f), new Vector3(45f, 0f, 45f),
                    new Vector3(0.12f, 0.12f, 0.12f), markerMat);
                ConversationMarkers[i] = mark.transform;
            }

            // --- Tezgâh başındaki esnaf ---
            BazaarFigure spiceKeeper = BazaarFigure.Create("SpiceKeeper", BazaarFigureStyle.Merchant, BazaarCenter + new Vector3(-12.3f, 0f, 6.5f), parent, 4);
            spiceKeeper.FacePoint(BazaarCenter + new Vector3(0f, 0f, 6.5f), true);
            _idlers.Add(spiceKeeper);
            BazaarFigure potter = BazaarFigure.Create("Potter", BazaarFigureStyle.Merchant, BazaarCenter + new Vector3(12.3f, 0f, 6.5f), parent, 5);
            potter.FacePoint(BazaarCenter + new Vector3(0f, 0f, 6.5f), true);
            _idlers.Add(potter);
            BazaarFigure teaMan = BazaarFigure.Create("Kahveci", BazaarFigureStyle.Merchant, BazaarCenter + new Vector3(0.8f, 0f, 14.3f), parent, 0);
            teaMan.FacePoint(BazaarCenter + new Vector3(0f, 0f, 6f), true);
            _idlers.Add(teaMan);

            // --- Alışveriş edenler, oturanlar ---
            BazaarFigure buyer1 = BazaarFigure.Create("SpiceBuyer", BazaarFigureStyle.Woman, BazaarCenter + new Vector3(-10.4f, 0f, 7.1f), parent, 1);
            buyer1.FacePoint(spiceKeeper.transform.position, true);
            _idlers.Add(buyer1);
            BazaarFigure buyer2 = BazaarFigure.Create("PotteryBuyer", BazaarFigureStyle.Townsman, BazaarCenter + new Vector3(10.3f, 0f, 5.8f), parent, 6);
            buyer2.FacePoint(potter.transform.position, true);
            _idlers.Add(buyer2);
            BazaarFigure child = BazaarFigure.Create("Child", BazaarFigureStyle.Child, BazaarCenter + new Vector3(10.0f, 0f, 6.6f), parent, 2);
            child.FacePoint(potter.transform.position, true);
            _idlers.Add(child);
            // keçe: esnaf yaşlı, alışverişteki kadın Cariye, çömlekçinin müşterisi genç, çocuk
            AttachFelt(spiceKeeper, BazaarFigureStyle.Merchant);
            AttachFelt(potter, BazaarFigureStyle.Merchant);
            AttachFelt(teaMan, BazaarFigureStyle.Merchant);
            AttachFelt(buyer1, BazaarFigureStyle.Woman);
            AttachFelt(buyer2, BazaarFigureStyle.Townsman, true);
            AttachFelt(child, BazaarFigureStyle.Child);

            // Kahveci iskemlelerinde iki müşteri (iskemleler tezgâhın meydan tarafında)
            for (int i = 0; i < 2; i++)
            {
                Vector3 seat = BazaarCenter + new Vector3(1.6f - i * 3.2f, 0.44f, 11.5f);
                BazaarFigure sitter = BazaarFigure.Create("TeaSitter_" + i, BazaarFigureStyle.Townsman, seat, parent, 3 + i * 2);
                sitter.SitAt(seat, BazaarCenter + new Vector3(0f, 0f, 13.5f));
                _idlers.Add(sitter);
                AttachFelt(sitter, BazaarFigureStyle.Townsman, i == 1, seat.y - BazaarCenter.y);
            }
            // Çınarın sekisinde oturan ihtiyar
            {
                Vector3 seat = BazaarCenter + new Vector3(-12.3f, 0.5f, -11.7f);
                BazaarFigure old = BazaarFigure.Create("SekiElder", BazaarFigureStyle.Elder, seat, parent, 1);
                old.SitAt(seat, BazaarCenter + new Vector3(-4f, 0f, -4f));
                _idlers.Add(old);
                AttachFelt(old, BazaarFigureStyle.Elder, false, seat.y - BazaarCenter.y);
            }
            // Korkuluk dibinde gün batımını seyreden biri
            {
                Vector3 seat = BazaarCenter + new Vector3(-16.9f, 0.48f, 3.2f);
                BazaarFigure watcher = BazaarFigure.Create("SunsetWatcher", BazaarFigureStyle.RetiredSoldier, seat, parent, 4);
                watcher.SitAt(seat, BazaarCenter + new Vector3(-40f, 0f, 3.2f));
                _idlers.Add(watcher);
                AttachFelt(watcher, BazaarFigureStyle.RetiredSoldier, false, seat.y - BazaarCenter.y);
            }

            // --- Gezinenler (yankesici köşesinden ve oyuncunun doğduğu yoldan uzak döngüler) ---
            AddWalker(parent, "Walker_Woman", BazaarFigureStyle.Woman, 0, 0.9f, Ring(5.4f, 110f, 140f, 7, true));
            AddWalker(parent, "Walker_Woman2", BazaarFigureStyle.Woman, 1, 0.85f, Ring(6.0f, 255f, -150f, 6, true));
            AddWalker(parent, "Walker_Porter", BazaarFigureStyle.Porter, 2, 0.8f, new[]
            {
                new Vector3(15.0f, 0f, -14f), new Vector3(14.6f, 0f, -6f), new Vector3(14.8f, 0f, 3.5f), new Vector3(9.2f, 0f, 4.0f),
                new Vector3(8.6f, 0f, -12f)
            });
            AddWalker(parent, "Walker_Townsman", BazaarFigureStyle.Townsman, 5, 1.0f, new[]
            {
                new Vector3(-14.6f, 0f, -2f), new Vector3(-14.6f, 0f, 3.6f), new Vector3(-8.6f, 0f, 3.6f), new Vector3(-8.0f, 0f, -1.6f)
            });
            AddWalker(parent, "Walker_Child", BazaarFigureStyle.Child, 3, 1.5f, Ring(6.6f, 240f, 70f, 4, true));
        }

        /// <summary>Şadırvan çevresinde yay: açı 0 = +z (kuzey), saat yönünde; startDeg'den sweepDeg kadar.
        /// Yankesici köşesi (kuzey orta) AddWalker'da ayrıca dışarıda bırakılır.</summary>
        private static Vector3[] Ring(float radius, float startDeg, float sweepDeg, int count, bool pingPong)
        {
            List<Vector3> pts = new List<Vector3>();
            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0f : (float)i / (count - 1);
                float a = (startDeg + sweepDeg * t) * Mathf.Deg2Rad;
                pts.Add(new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius));
            }
            if (pingPong)
            {
                for (int i = count - 2; i > 0; i--) pts.Add(pts[i]);
            }
            return pts.ToArray();
        }

        private void AddWalker(Transform parent, string name, BazaarFigureStyle style, int variant, float speed, Vector3[] localPath)
        {
            Vector3[] path = new Vector3[localPath.Length];
            for (int i = 0; i < localPath.Length; i++)
            {
                Vector3 p = localPath[i];
                // Yankesici köşesine (kuzey orta) girmesin
                if (p.z > 3.5f && Mathf.Abs(p.x) < 4.5f) p.z = 3.5f;
                path[i] = BazaarCenter + p;
            }
            BazaarFigure f = BazaarFigure.Create(name, style, path[0], parent, variant);
            f.WalkPath(path, speed, true);
            _walkers.Add(new Walker { Figure = f, Path = path, Speed = speed });
            AttachFelt(f, style, true);   // gezinen çarşılı (Townsman) genç; kadın → Cariye, hamal → Genc, çocuk → Cocuk
        }

        private void BuildIncident(Transform parent)
        {
            Vector3 incLocal = IncidentAnchor - BazaarCenter;

            _elder = BazaarFigure.Create("ElderlyMan", BazaarFigureStyle.Elder, IncidentAnchor + new Vector3(0f, 0f, 2.4f), parent, 0);
            _elder.FacePoint(BazaarPlayerSpawn, true);
            ElderlyManTransform = _elder.transform;
            AttachFelt(_elder, BazaarFigureStyle.Elder);

            // Yardım işareti: yaşlı adamın üstünde biraz daha iri pirinç baklava + sıcak, nabız gibi atan ışık
            Material markMat = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.80f, 0.46f), 0.7f, 0.3f, new Color(0.8f, 0.42f, 0.12f));
            GameObject alertMark = Part("IncidentMarker", PrimitiveType.Cube, parent, incLocal + new Vector3(0f, 2.4f, 2.4f), new Vector3(45f, 0f, 45f),
                new Vector3(0.18f, 0.18f, 0.18f), markMat);
            IncidentMarker = alertMark.transform;
            _incidentLight = alertMark.AddComponent<Light>();
            _incidentLight.type = LightType.Point;
            _incidentLight.color = LanternColor;
            _incidentLight.range = 5f;
            _incidentLight.intensity = 0f;
            _incidentLight.shadows = LightShadows.None;
            IncidentMarker.gameObject.SetActive(false);

            // Kavga yerine fener (sahne alacakaranlıkta da okunsun)
            AddLantern(parent, IncidentAnchor + new Vector3(-2.2f, 3.0f, 2.0f), 1.6f, 7f, true);

            PickpocketTransforms = new Transform[3];
            _thieves = new BazaarFigure[3];
            _thiefBase = new Vector3[3];
            _thiefTarget = new Vector3[3];
            _thiefRecoil = new float[3];
            _thiefRecoilFrom = new Vector3[3];

            Vector3[] thiefOffsets =
            {
                new Vector3(-2.6f, 0f, 3.4f),
                new Vector3(0f, 0f, 3.8f),
                new Vector3(2.6f, 0f, 3.4f)
            };
            for (int i = 0; i < 3; i++)
            {
                _thiefBase[i] = IncidentAnchor + thiefOffsets[i];
                _thiefTarget[i] = IncidentAnchor + new Vector3((i - 1) * 0.55f, 0f, 0.95f);
                BazaarFigure t = BazaarFigure.Create("Pickpocket_" + i, BazaarFigureStyle.Thief, _thiefBase[i], parent, i);
                t.FacePoint(IncidentAnchor, true);
                // keçe yankesici (genç); kesenin üstündeki el parıltısı hamle uyarısıdır: görünür kalsın
                AttachFelt(t, BazaarFigureStyle.Thief, false, 0f, FindDeep(t.transform, "Glint"));
                _thieves[i] = t;
                PickpocketTransforms[i] = t.transform;
                t.gameObject.SetActive(i == 1);
            }
        }

        private void BuildAmbientSources(Transform parent)
        {
            _fountainSrc = MakeSource(parent, "FountainAudio", BazaarCenter + new Vector3(0f, 1f, 0f), 1.5f, 14f);
            _fountainSrc.clip = DivanCouncilAudio.GetClip("fountain");
            _fountainSrc.loop = true;
            _fountainSrc.volume = 0.5f;
            _pigeonSrc = MakeSource(parent, "PigeonAudio", BazaarCenter + new Vector3(4f, 0.3f, -3f), 1.5f, 16f);
            _stallSrc = MakeSource(parent, "StallAudio", BazaarCenter, 2f, 22f);
        }

        private static AudioSource MakeSource(Transform parent, string name, Vector3 worldPos, float minD, float maxD)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minD;
            src.maxDistance = maxD;
            src.dopplerLevel = 0f;
            return src;
        }

        // =====================================================================
        // OYUN AKIŞI KOMUTLARI
        // =====================================================================
        /// <summary>Baştan başlarken çarşıyı ilk hâline döndürür.</summary>
        public void ResetBazaar()
        {
            if (_listened != null)
            {
                for (int i = 0; i < _listened.Length; i++)
                {
                    _listened[i] = false;
                    _markerBoost[i] = 0f;
                    if (ConversationMarkers[i] != null) ConversationMarkers[i].gameObject.SetActive(true);
                }
            }
            if (IncidentMarker != null) IncidentMarker.gameObject.SetActive(false);
            SetFightStaging(false);
            if (_elder != null)
            {
                _elder.PlaceAt(IncidentAnchor + new Vector3(0f, 0f, 2.4f));
                _elder.SetLookAt(false, Vector3.zero);
                _elder.FacePoint(BazaarPlayerSpawn, true);
            }
            RevealAllPickpockets(false);
            if (_thieves != null && _thieves[1] != null) _thieves[1].gameObject.SetActive(true);
            _activeThief = -1;
        }

        public void PlaySealStampReaction()
        {
            _sealStampAnim = 0.28f;
            if (_viziers == null) return;
            for (int i = 0; i < _viziers.Length; i++)
            {
                if (_viziers[i] != null) _viziers[i].Nod(0.7f + i * 0.12f);
            }
        }

        /// <summary>Dilekçeyi arz eden devlet adamı (0 Kadı, 1 Ağa, 2 Defterdar) hafifçe eğilip konuşur.</summary>
        public void PresentDecree(int vizierIndex)
        {
            if (_viziers == null || vizierIndex < 0 || vizierIndex >= _viziers.Length || _viziers[vizierIndex] == null) return;
            _viziers[vizierIndex].Bow(1.2f, 0.45f);
            _viziers[vizierIndex].TalkFor(2.6f);
            FeltTalk(_viziers[vizierIndex], 2.6f);
        }

        /// <summary>Konuşmanın hangi satırı söyleniyor: 0 ilk konuşan, 1 ikinci.</summary>
        public void PlayConversationLine(int index, int speaker, float seconds)
        {
            if (_pairs == null || index < 0 || index >= 3) return;
            BazaarFigure f = _pairs[index, Mathf.Clamp(speaker, 0, 1)];
            BazaarFigure other = _pairs[index, 1 - Mathf.Clamp(speaker, 0, 1)];
            if (f != null) f.TalkFor(seconds);
            if (other != null) other.Nod(1.0f);
            FeltTalk(f, seconds);
        }

        public void MarkConversationListened(int index)
        {
            if (_listened == null || index < 0 || index >= _listened.Length) return;
            _listened[index] = true;
            if (ConversationMarkers != null && ConversationMarkers[index] != null) ConversationMarkers[index].gameObject.SetActive(false);
        }

        /// <summary>Takılan oyuncuya yol göster: dinlenmemiş konuşmanın işareti büyür.</summary>
        public void BoostConversationMarker(int index)
        {
            if (_markerBoost == null || index < 0 || index >= _markerBoost.Length) return;
            _markerBoost[index] = 1f;
        }

        public int NearestUnlistenedConversation(Vector3 from)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                if (_listened != null && _listened[i]) continue;
                float d = (ConversationPositions[i] - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>Yankesici olayı başladı: yaşlı adam el sallayıp bağırır, ortadaki yankesici kesesine uzanır.</summary>
        public void SetIncidentActive(bool on)
        {
            if (IncidentMarker != null) IncidentMarker.gameObject.SetActive(on);
            if (_elder != null && on)
            {
                _elder.Wave(5f);
                _elder.TalkFor(4f);
                FeltWave(_elder, 5f);
            }
            if (_thieves != null && _thieves[1] != null && on)
            {
                _thieves[1].gameObject.SetActive(true);
                _thieves[1].PlaceAt(IncidentAnchor + new Vector3(0.6f, 0f, 2.9f));
                _thieves[1].FacePoint(_elder != null ? _elder.transform.position : IncidentAnchor, true);
                _thieves[1].SetReach(0.7f);
            }
        }

        /// <summary>Kavga sahnesi: yaşlı adam oyuncunun sol arkasına çekilir, kalabalık durup seyreder.</summary>
        public void SetFightStaging(bool on)
        {
            _crowdWatching = on;
            if (_elder != null)
            {
                if (on)
                {
                    _elder.PlaceAt(IncidentAnchor + new Vector3(-1.5f, 0f, -1.2f));
                    _elder.FacePoint(IncidentAnchor + new Vector3(0f, 0f, 4f), true);
                }
            }
            for (int i = 0; i < _walkers.Count; i++)
            {
                Walker w = _walkers[i];
                if (w.Figure == null) continue;
                if (on)
                {
                    w.Figure.StopWalking();
                    w.Figure.SetLookAt(true, IncidentAnchor + new Vector3(0f, 0f, 2.5f));
                }
                else
                {
                    w.Figure.SetLookAt(false, Vector3.zero);
                    w.Figure.WalkPath(w.Path, w.Speed, true);
                }
            }
            for (int i = 0; i < _idlers.Count; i++)
            {
                if (_idlers[i] != null) _idlers[i].SetLookAt(on, IncidentAnchor + new Vector3(0f, 0f, 2.5f));
            }
        }

        /// <summary>Kavga bitti: yankesiciler kaçar, yaşlı adam oyuncunun önüne gelip teşekkür eder.</summary>
        public void ElderComesToThank()
        {
            if (_elder == null) return;
            _elder.WalkTo(IncidentAnchor + new Vector3(0.3f, 0f, 1.5f), 0.7f);
            _elder.SetLookAt(true, IncidentAnchor + new Vector3(0f, 0f, -0.45f));
            _elder.TalkFor(5f);
            FeltTalk(_elder, 5f);
        }

        public void RevealAllPickpockets(bool visible)
        {
            if (_thieves == null) return;
            for (int i = 0; i < _thieves.Length; i++)
            {
                if (_thieves[i] == null) continue;
                _thieves[i].gameObject.SetActive(visible);
                _thieves[i].PlaceAt(_thiefBase[i]);
                _thieves[i].FacePoint(IncidentAnchor, true);
                _thieves[i].SetReach(0f, true);
                _thiefRecoil[i] = 0f;
            }
        }

        /// <summary>Kavga bitince yankesiciler dağılır (ara sokaklara kaçar, sonra görünmez olur).</summary>
        public void ScatterPickpockets()
        {
            if (_thieves == null) return;
            for (int i = 0; i < _thieves.Length; i++)
            {
                if (_thieves[i] == null || !_thieves[i].gameObject.activeSelf) continue;
                _thieves[i].SetReach(0f);
                _thieves[i].WalkTo(_thiefBase[i] + new Vector3((i - 1) * 6f, 0f, 6f), 4.2f);
                _thiefRecoil[i] = -3.2f; // negatif: kaçış (süre dolunca gizlenir)
            }
        }

        public void SetPickpocketLungeProgress(int thiefIndex, float lunge01, bool highlightTelegraph)
        {
            if (_thieves == null || thiefIndex < 0 || thiefIndex >= _thieves.Length || _thieves[thiefIndex] == null) return;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(lunge01));
            BazaarFigure t = _thieves[thiefIndex];
            _thiefRecoil[thiefIndex] = 0f;
            _activeThief = thiefIndex;
            t.transform.position = Vector3.Lerp(_thiefBase[thiefIndex], _thiefTarget[thiefIndex], k);
            t.FacePoint(IncidentAnchor, true);
            t.SetReach(highlightTelegraph ? Mathf.Clamp01(lunge01 * 1.4f) : 0f);
        }

        /// <summary>Hamle savuşturuldu: yankesici itilir, sendeler ve yerine geri çekilir.</summary>
        public void ShovePickpocket(int thiefIndex)
        {
            StartRecoil(thiefIndex);
            if (_thieves != null && thiefIndex >= 0 && thiefIndex < _thieves.Length && _thieves[thiefIndex] != null) _thieves[thiefIndex].Stagger();
        }

        /// <summary>Hamle tuttu: yankesici akçeyi kapar, hızla geri sıçrar.</summary>
        public void SnatchPickpocket(int thiefIndex)
        {
            StartRecoil(thiefIndex);
        }

        private void StartRecoil(int i)
        {
            if (_thieves == null || i < 0 || i >= _thieves.Length || _thieves[i] == null) return;
            if (_activeThief == i) _activeThief = -1;
            _thiefRecoilFrom[i] = _thieves[i].transform.position;
            _thiefRecoil[i] = 0.45f;
            _thieves[i].SetReach(0f);
        }

        public void ResetAllPickpocketPoses()
        {
            _activeThief = -1;
            if (_thieves == null) return;
            for (int i = 0; i < _thieves.Length; i++)
            {
                if (_thieves[i] != null) _thieves[i].SetReach(0f);
            }
        }

        // =====================================================================
        private void Update()
        {
            float dt = Time.deltaTime;
            float time = Time.time;

            // Divan şamdan & avize alev titremesi (DivanCall ile aynı Perlin gürültüsü)
            if (!_inBazaarMode)
            {
                for (int i = 0; i < _flames.Count; i++)
                {
                    FlickerLight f = _flames[i];
                    if (f.Light == null) continue;
                    float n = Mathf.PerlinNoise(f.Seed, time * 2.3f) * 0.6f + Mathf.PerlinNoise(f.Seed + 7.1f, time * 7.7f) * 0.4f;
                    f.Light.intensity = f.BaseIntensity * Mathf.Lerp(0.82f, 1.12f, n);
                }
            }
            else
            {
                for (int i = 0; i < _lanterns.Count; i++)
                {
                    FlickerLight f = _lanterns[i];
                    if (f.Light == null) continue;
                    float n = Mathf.PerlinNoise(f.Seed, time * 1.9f);
                    f.Light.intensity = f.BaseIntensity * _lampFactor * Mathf.Lerp(0.85f, 1.08f, n);
                }
                UpdatePigeons(dt, time);
                UpdateAmbientSounds(dt);
            }

            // Mühür basma animasyonu
            if (WaxSealMesh != null)
            {
                if (_sealStampAnim > 0f)
                {
                    _sealStampAnim = Mathf.Max(0f, _sealStampAnim - dt);
                    float k = Mathf.Sin((_sealStampAnim / 0.28f) * Mathf.PI);
                    WaxSealMesh.localPosition = Vector3.Lerp(_sealRestLocalPos, _sealStampLocalPos, k);
                }
                else
                {
                    WaxSealMesh.localPosition = _sealRestLocalPos;
                }
            }

            // Konuşma işaretleri: yavaşça döner ve süzülür; takılınca büyür
            if (ConversationMarkers != null)
            {
                for (int i = 0; i < ConversationMarkers.Length; i++)
                {
                    Transform m = ConversationMarkers[i];
                    if (m == null || !m.gameObject.activeSelf) continue;
                    if (_markerBoost[i] > 0f) _markerBoost[i] = Mathf.Max(0f, _markerBoost[i] - dt * 0.08f);
                    Vector3 p = m.localPosition;
                    p.y = 2.35f + Mathf.Sin(time * 1.6f + i) * 0.06f + _markerBoost[i] * 0.3f;
                    m.localPosition = p;
                    m.localRotation = Quaternion.Euler(45f, time * 40f + i * 30f, 45f);
                    float s = 0.12f * (1f + _markerBoost[i] * (1.2f + 0.4f * Mathf.Sin(time * 4f)));
                    m.localScale = new Vector3(s, s, s);
                }
            }
            if (IncidentMarker != null && IncidentMarker.gameObject.activeSelf)
            {
                Vector3 p = IncidentMarker.localPosition;
                p.y = 2.4f + Mathf.Sin(time * 2.4f) * 0.08f;
                IncidentMarker.localPosition = p;
                IncidentMarker.localRotation = Quaternion.Euler(45f, time * 60f, 45f);
                if (_incidentLight != null) _incidentLight.intensity = 1.2f + Mathf.Sin(time * 3.2f) * 0.6f;
            }

            UpdateThieves(dt, time);
            UpdateFelt();
        }

        private void UpdateThieves(float dt, float time)
        {
            if (_thieves == null) return;
            for (int i = 0; i < _thieves.Length; i++)
            {
                BazaarFigure t = _thieves[i];
                if (t == null || !t.gameObject.activeSelf) continue;
                if (_thiefRecoil[i] > 0f)
                {
                    _thiefRecoil[i] = Mathf.Max(0f, _thiefRecoil[i] - dt);
                    float k = 1f - _thiefRecoil[i] / 0.45f;
                    t.transform.position = Vector3.Lerp(_thiefRecoilFrom[i], _thiefBase[i], Mathf.SmoothStep(0f, 1f, k));
                    t.FacePoint(IncidentAnchor, true);
                }
                else if (_thiefRecoil[i] < 0f)
                {
                    // Kaçış: süre dolunca gizlen
                    _thiefRecoil[i] = Mathf.Min(0f, _thiefRecoil[i] + dt);
                    if (_thiefRecoil[i] >= 0f) t.gameObject.SetActive(false);
                }
                else if (_crowdWatching && !t.IsWalking && i != _activeThief)
                {
                    // Bekleyen yankesiciler hafifçe yer değiştirip kollar (çember çizer gibi)
                    Vector3 basePos = _thiefBase[i];
                    float sway = Mathf.Sin(time * 1.3f + i * 2.1f) * 0.18f;
                    Vector3 cur = t.transform.position;
                    if ((cur - basePos).sqrMagnitude < 0.5f)
                    {
                        t.transform.position = basePos + new Vector3(sway, 0f, 0f);
                    }
                }
            }
        }

        private void UpdatePigeons(float dt, float time)
        {
            Vector3 player = _cam != null ? _cam.transform.position : Vector3.zero;
            Transform parent = _pigeons.Count > 0 ? _pigeons[0].Body.parent : null;
            for (int i = 0; i < _pigeons.Count; i++)
            {
                Pigeon p = _pigeons[i];
                if (p.Body == null) continue;
                Vector3 homeW = parent != null ? parent.TransformPoint(p.Home) : p.Home;
                if (p.Fly > 0f)
                {
                    p.Fly -= dt;
                    float k = 1f - p.Fly / 6f;
                    if (k < 0.5f)
                    {
                        p.Body.position += (p.FlyDir * 4f + Vector3.up * 3.5f) * dt;
                    }
                    else
                    {
                        // Geri süzül
                        p.Body.position = Vector3.Lerp(p.Body.position, homeW, dt * 1.4f);
                    }
                    if (p.Fly <= 0f) p.Body.position = homeW;
                    continue;
                }

                Vector3 flatD = new Vector3(player.x - homeW.x, 0f, player.z - homeW.z);
                if (flatD.sqrMagnitude < 2.4f * 2.4f && _inBazaarMode)
                {
                    p.Fly = 6f;
                    p.FlyDir = (-flatD.normalized + new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f))).normalized;
                    if (_pigeonSrc != null && !_pigeonSrc.isPlaying)
                    {
                        _pigeonSrc.transform.position = homeW;
                        _pigeonSrc.PlayOneShot(DivanCouncilAudio.GetClip("lunge_whoosh"), 0.35f);
                    }
                    continue;
                }

                // Yerde gagalama ve küçük adımlar
                p.Phase += dt;
                float peck = Mathf.Max(0f, Mathf.Sin(p.Phase * 3.1f)) * Mathf.Max(0f, Mathf.Sin(p.Phase * 0.7f));
                p.Body.localRotation = Quaternion.Euler(peck * 35f, (p.Phase * 9f + i * 40f) % 360f, 0f);
                p.Body.position = homeW + new Vector3(Mathf.Sin(p.Phase * 0.31f + i) * 0.25f, 0f, Mathf.Cos(p.Phase * 0.27f + i) * 0.25f);
            }
        }

        private void UpdateAmbientSounds(float dt)
        {
            _ambientTimer -= dt;
            if (_ambientTimer > 0f) return;
            _ambientTimer = Random.Range(3.5f, 8f);
            float r = Random.value;
            if (r < 0.4f && _pigeonSrc != null)
            {
                _pigeonSrc.transform.position = BazaarCenter + new Vector3(Random.Range(-5f, 5f), 0.3f, Random.Range(-6f, 3f));
                _pigeonSrc.pitch = Random.Range(0.92f, 1.08f);
                _pigeonSrc.PlayOneShot(DivanCouncilAudio.GetClip("pigeon_coo"), 0.55f);
            }
            else if (_stallSrc != null)
            {
                Vector3[] spots =
                {
                    new Vector3(-11.5f, 1f, -4.5f), new Vector3(11.5f, 1f, -4.5f), new Vector3(-11.5f, 1f, 6.5f),
                    new Vector3(11.5f, 1f, 6.5f), new Vector3(0f, 1f, 13.5f), new Vector3(13.5f, 0.6f, -12.5f)
                };
                int k = Random.Range(0, spots.Length);
                _stallSrc.transform.position = BazaarCenter + spots[k];
                _stallSrc.pitch = Random.Range(0.85f, 1.15f);
                string key = k == spots.Length - 1 ? "cart_creak" : "pot_clink";
                _stallSrc.PlayOneShot(DivanCouncilAudio.GetClip(key), key == "cart_creak" ? 0.5f : 0.35f);
            }
        }
    }
}
