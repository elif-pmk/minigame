using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.DivanCouncil
{
    /// <summary>
    /// Divan Kararları & Çarşı sahnesinin ortam kurucusu.
    /// 1. Perde Divan Salonu, DivanCall ile aynı Blender mekânını (DivanRoom), hacimsel güneş huzmelerini,
    /// titreyen şamdan/avize ışıklarını, ısınan pencere camlarını, StoryTimeOfDay post-efektlerini ve
    /// kâtip rahlesi + divan figürlerini kullanır.
    /// 2. ve 3. Perde Çarşı Meydanı Z = 120'de ayrı olarak kurulur.
    /// </summary>
    public class DivanBazaarEnvironment : MonoBehaviour
    {
        public const string DivanLocationName = "DivanRoom";
        private static readonly Color FlameColor = new Color(1f, 0.64f, 0.32f, 1f);
        private const float InteriorAmbient = 0.5f;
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
        public Renderer[] PickpocketCloakRenderers { get; private set; }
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

        private readonly List<FlickerLight> _flames = new List<FlickerLight>();
        private readonly List<SunShaft> _shafts = new List<SunShaft>();
        private readonly List<Material> _windowMats = new List<Material>();
        private Volume _postVolume;
        private Camera _cam;
        private Light _sceneDirectionalLight;

        private Vector3 _sealRestLocalPos;
        private Vector3 _sealStampLocalPos;
        private Vector3[] _pickpocketBasePositions;
        private float _sealStampAnim;
        private float _vizierNodTimer;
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
            _shafts.Clear();
            _windowMats.Clear();

            BuildDivanChamber(root);
            BuildBazaarSquare(root);
            ApplyDivanLightingMode();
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
            Material waxRed = TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.10f, 0.10f), 0.45f);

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

            // Karşıda basamak dibinde arzda bulunan 3 Baş Vezir (DivanCall üslubunda zengin kaftan/sorguç/sakal)
            VizierHeads = new Transform[3];
            Vector3[] vizierWorldPos =
            {
                B(-2.15f, 17.3f, 0f), // Kadı (Halk)
                B(0.0f, 16.6f, 0f),   // Yeniçeri Ağası (Asker)
                B(2.15f, 17.3f, 0f)   // Defterdar (Hazine)
            };
            Color[] vizierRobes =
            {
                new Color(0.10f, 0.30f, 0.32f), // Vezir turkuaz/yeşil
                new Color(0.18f, 0.24f, 0.46f), // Ağa lacivert
                new Color(0.46f, 0.30f, 0.12f)  // Defterdar kehribar
            };
            Color[] vizierSashes =
            {
                new Color(0.82f, 0.70f, 0.40f),
                new Color(0.62f, 0.14f, 0.12f),
                new Color(0.84f, 0.66f, 0.26f)
            };

            for (int i = 0; i < 3; i++)
            {
                VizierHeads[i] = BuildDetailedDivanPerson(
                    parent, "DivanVizier_" + i, vizierWorldPos[i], B(0f, 21.8f, 0f),
                    vizierRobes[i], vizierSashes[i], new Color(0.95f, 0.93f, 0.88f), hasTurban: true, hasBeard: true, hasHalberd: false);
            }

            // 4 Kapıkulu Muhafızı (DivanCall'daki gibi halının iki yanında)
            Vector3[] guardPos = { B(-3.3f, 8f), B(3.3f, 8f), B(-3.3f, 14.5f), B(3.3f, 14.5f) };
            for (int i = 0; i < guardPos.Length; i++)
            {
                Vector3 lookAt = B(0f, (i < 2) ? 8f : 14.5f);
                BuildDetailedDivanPerson(
                    parent, "DivanGuard_" + i, guardPos[i], lookAt,
                    new Color(0.18f, 0.24f, 0.46f), new Color(0.62f, 0.14f, 0.12f), new Color(0.94f, 0.92f, 0.86f),
                    hasTurban: false, hasBeard: false, hasHalberd: true);
            }

            // Yan sedirlerdeki Divan Ağaları (salonun doluluğu ve ihtişamı için)
            Color[] notableRobes = { new Color(0.40f, 0.20f, 0.10f), new Color(0.22f, 0.20f, 0.38f), new Color(0.34f, 0.28f, 0.12f), new Color(0.30f, 0.12f, 0.24f) };
            for (int i = 0; i < 4; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float y = (i < 2) ? 10.2f : 13.8f;
                BuildDetailedDivanPerson(
                    parent, "DivanNotable_" + i, B(side * 5.65f, y, 0f), B(0f, y, 0f),
                    notableRobes[i], new Color(0.78f, 0.66f, 0.40f), new Color(0.94f, 0.92f, 0.86f),
                    hasTurban: true, hasBeard: true, hasHalberd: false);
            }
        }

        private Transform BuildDetailedDivanPerson(
            Transform parent, string name, Vector3 worldPos, Vector3 lookTarget,
            Color robeColor, Color sashColor, Color hatColor, bool hasTurban, bool hasBeard, bool hasHalberd)
        {
            GameObject p = new GameObject(name);
            p.transform.SetParent(parent, false);
            p.transform.position = worldPos;
            Vector3 look = lookTarget - worldPos;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);

            float s = _scale;
            Material robeMat = TrainingVisualUtils.CreateMaterial(robeColor, 0.14f);
            Material robeDark = TrainingVisualUtils.CreateMaterial(robeColor * 0.62f, 0.16f);
            Material sashMat = TrainingVisualUtils.CreateMaterial(sashColor, 0.35f, 0.2f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.84f, 0.70f, 0.56f), 0.18f);
            Material hatMat = TrainingVisualUtils.CreateMaterial(hatColor, 0.16f);
            Material beardMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.20f, 0.16f), 0.12f);

            // Gövde & üst kaftan
            TrainingVisualUtils.CreatePart("Robe", PrimitiveType.Cylinder, p.transform, new Vector3(0f, 0.78f, 0f) * s, Vector3.zero, new Vector3(0.56f, 0.78f, 0.46f) * s, robeMat);
            TrainingVisualUtils.CreatePart("Shoulders", PrimitiveType.Cube, p.transform, new Vector3(0f, 1.38f, 0f) * s, Vector3.zero, new Vector3(0.66f, 0.24f, 0.34f) * s, robeDark);
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, p.transform, new Vector3(0f, 0.96f, 0f) * s, Vector3.zero, new Vector3(0.59f, 0.09f, 0.49f) * s, sashMat);

            // Baş pivotu
            GameObject headPivot = new GameObject("HeadPivot");
            headPivot.transform.SetParent(p.transform, false);
            headPivot.transform.localPosition = new Vector3(0f, 1.54f, 0f) * s;

            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, headPivot.transform, new Vector3(0f, 0.13f, 0f) * s, Vector3.zero, new Vector3(0.28f, 0.31f, 0.28f) * s, skinMat);
            if (hasBeard)
            {
                TrainingVisualUtils.CreatePart("Beard", PrimitiveType.Sphere, headPivot.transform, new Vector3(0f, 0.02f, 0.09f) * s, Vector3.zero, new Vector3(0.20f, 0.18f, 0.16f) * s, beardMat);
            }

            if (hasTurban)
            {
                TrainingVisualUtils.CreatePart("Turban", PrimitiveType.Sphere, headPivot.transform, new Vector3(0f, 0.29f, 0f) * s, Vector3.zero, new Vector3(0.42f, 0.28f, 0.42f) * s, hatMat);
                TrainingVisualUtils.CreatePart("TurbanBand", PrimitiveType.Cylinder, headPivot.transform, new Vector3(0f, 0.24f, 0f) * s, Vector3.zero, new Vector3(0.38f, 0.05f, 0.38f) * s, sashMat);
            }
            else
            {
                // Yeniçeri / Kapıkulu börkü
                TrainingVisualUtils.CreatePart("Bork", PrimitiveType.Cylinder, headPivot.transform, new Vector3(0f, 0.33f, 0f) * s, Vector3.zero, new Vector3(0.24f, 0.18f, 0.24f) * s, hatMat);
            }

            if (hasHalberd)
            {
                Material shaft = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.18f, 0.10f), 0.25f);
                Material steel = TrainingVisualUtils.CreateMaterial(new Color(0.75f, 0.78f, 0.82f), 0.75f, 0.85f);
                TrainingVisualUtils.CreatePart("HalberdShaft", PrimitiveType.Cylinder, p.transform, new Vector3(0.38f, 1.15f, 0.12f) * s, Vector3.zero, new Vector3(0.04f, 1.15f, 0.04f) * s, shaft);
                TrainingVisualUtils.CreatePart("HalberdBlade", PrimitiveType.Cube, p.transform, new Vector3(0.38f, 2.25f, 0.18f) * s, Vector3.zero, new Vector3(0.04f, 0.34f, 0.22f) * s, steel);
            }

            return headPivot.transform;
        }

        // =====================================================================
        // IŞIK MODU GEÇİŞLERİ (DİVAN ALTIN SAAT <-> ÇARŞI GÜNDÜZ)
        // =====================================================================
        public void ApplyDivanLightingMode()
        {
            _inBazaarMode = false;
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.25f;

            // Sahne directional ışığını Divan içinde kapat (gölgeyi ve huzmeyi batı pencereleri verir)
            if (_sceneDirectionalLight == null)
            {
                Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Include);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional) { _sceneDirectionalLight = lights[i]; break; }
                }
            }
            if (_sceneDirectionalLight != null) _sceneDirectionalLight.enabled = false;

            StoryTimeOfDay.Preset preset = StoryTimeOfDay.Get(StoryTimeOfDay.Stage.PreSunset);
            StoryTimeOfDay.ApplyAmbient(preset, InteriorAmbient);
            if (_cam != null)
            {
                if (_postVolume == null) _postVolume = StoryTimeOfDay.ApplyPostFx(_cam, preset);
                else StoryTimeOfDay.UpdatePostFx(_postVolume, preset);
                _cam.backgroundColor = new Color(0.09f, 0.06f, 0.045f, 1f);
            }

            Color sun = preset.SunColor;
            float beamA = Mathf.Lerp(0.012f, 0.085f, Mathf.InverseLerp(0.12f, 0.85f, preset.SunIntensity));
            for (int i = 0; i < _shafts.Count; i++)
            {
                SunShaft s = _shafts[i];
                AimShaft(s, preset.Elevation);
                if (s.Light != null)
                {
                    s.Light.color = sun;
                    s.Light.intensity = ShaftPerSun * preset.SunIntensity;
                }
                if (s.BeamMat != null)
                {
                    s.BeamMat.SetColor("_BaseColor", new Color(sun.r, sun.g * 0.92f, sun.b * 0.8f, beamA));
                }
            }

            Color glass = Color.Lerp(preset.SkyColor, preset.SunColor, 0.55f);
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
        }

        public void ApplyBazaarLightingMode()
        {
            _inBazaarMode = true;
            if (_sceneDirectionalLight != null)
            {
                _sceneDirectionalLight.enabled = true;
                _sceneDirectionalLight.color = new Color(1.0f, 0.94f, 0.82f);
                _sceneDirectionalLight.intensity = 1.25f;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.84f, 0.78f, 0.68f, 1f);
            RenderSettings.fogDensity = 0.008f;
            RenderSettings.ambientIntensity = 1.0f;
            if (_cam != null)
            {
                _cam.backgroundColor = new Color(0.76f, 0.84f, 0.92f, 1f);
            }
        }

        // =====================================================================
        // 2. & 3. PERDE: ÇARŞI MEYDANI (Z = 120)
        // =====================================================================
        private void BuildBazaarSquare(Transform root)
        {
            GameObject bazaar = new GameObject("BazaarSquare");
            bazaar.transform.SetParent(root, false);
            bazaar.transform.position = BazaarCenter;

            Material cobbleMat = TrainingVisualUtils.CreateMaterial(new Color(0.54f, 0.50f, 0.44f), 0.16f);
            Material wallMat = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.72f, 0.60f), 0.12f);
            Material woodMat = TrainingVisualUtils.CreateMaterial(new Color(0.38f, 0.24f, 0.13f), 0.18f);
            Material fountainStone = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.62f, 0.60f), 0.24f);
            Material waterMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.58f, 0.74f), 0.75f);
            Material markerGold = TrainingVisualUtils.CreateMaterial(
                new Color(0.98f, 0.82f, 0.22f), 0.5f, 0.2f, new Color(0.45f, 0.34f, 0.05f));
            Material markerAlert = TrainingVisualUtils.CreateMaterial(
                new Color(0.96f, 0.26f, 0.20f), 0.5f, 0.2f, new Color(0.55f, 0.10f, 0.08f));

            TrainingVisualUtils.CreatePart("BazaarGround", PrimitiveType.Cube, bazaar.transform,
                new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(44f, 0.5f, 44f), cobbleMat);

            TrainingVisualUtils.CreatePart("Wall_North", PrimitiveType.Cube, bazaar.transform,
                new Vector3(0f, 2.4f, 18f), Vector3.zero, new Vector3(38f, 4.8f, 0.8f), wallMat);
            TrainingVisualUtils.CreatePart("Wall_South", PrimitiveType.Cube, bazaar.transform,
                new Vector3(0f, 2.4f, -18f), Vector3.zero, new Vector3(38f, 4.8f, 0.8f), wallMat);
            TrainingVisualUtils.CreatePart("Wall_West", PrimitiveType.Cube, bazaar.transform,
                new Vector3(-18f, 2.4f, 0f), Vector3.zero, new Vector3(0.8f, 4.8f, 38f), wallMat);
            TrainingVisualUtils.CreatePart("Wall_East", PrimitiveType.Cube, bazaar.transform,
                new Vector3(18f, 2.4f, 0f), Vector3.zero, new Vector3(0.8f, 4.8f, 38f), wallMat);

            TrainingVisualUtils.CreatePart("FountainBasin", PrimitiveType.Cylinder, bazaar.transform,
                new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(3.6f, 0.45f, 3.6f), fountainStone);
            TrainingVisualUtils.CreatePart("FountainWater", PrimitiveType.Cylinder, bazaar.transform,
                new Vector3(0f, 0.82f, 0f), Vector3.zero, new Vector3(3.1f, 0.10f, 3.1f), waterMat);
            TrainingVisualUtils.CreatePart("FountainColumn", PrimitiveType.Cylinder, bazaar.transform,
                new Vector3(0f, 1.55f, 0f), Vector3.zero, new Vector3(0.65f, 1.2f, 0.65f), fountainStone);

            BuildMarketStall(bazaar.transform, "Stall_Bakery", new Vector3(-11.5f, 0f, -4.5f), 90f, woodMat, new Color(0.84f, 0.42f, 0.16f));
            BuildMarketStall(bazaar.transform, "Stall_Fabric", new Vector3(11.5f, 0f, -4.5f), -90f, woodMat, new Color(0.74f, 0.18f, 0.24f));
            BuildMarketStall(bazaar.transform, "Stall_Spices", new Vector3(-11.5f, 0f, 6.5f), 90f, woodMat, new Color(0.86f, 0.68f, 0.18f));
            BuildMarketStall(bazaar.transform, "Stall_Pottery", new Vector3(11.5f, 0f, 6.5f), -90f, woodMat, new Color(0.20f, 0.48f, 0.66f));
            BuildMarketStall(bazaar.transform, "Stall_Tea", new Vector3(0f, 0f, 13.5f), 180f, woodMat, new Color(0.22f, 0.56f, 0.32f));

            Vector3[] localConvPos =
            {
                new Vector3(-7.6f, 0f, -4.5f),
                new Vector3(7.6f, 0f, -4.5f),
                new Vector3(-3.2f, 0f, 2.2f)
            };

            ConversationPositions = new Vector3[3];
            ConversationMarkers = new Transform[3];

            Color[] npcColorsA = { new Color(0.68f, 0.52f, 0.34f), new Color(0.56f, 0.22f, 0.32f), new Color(0.28f, 0.34f, 0.44f) };
            Color[] npcColorsB = { new Color(0.32f, 0.46f, 0.30f), new Color(0.72f, 0.54f, 0.18f), new Color(0.46f, 0.42f, 0.36f) };

            for (int i = 0; i < 3; i++)
            {
                Vector3 lp = localConvPos[i];
                ConversationPositions[i] = BazaarCenter + lp;

                BuildStylizedPerson(bazaar.transform, "MerchantA_" + i, lp + new Vector3(-0.65f, 0f, 0f), 85f, npcColorsA[i], new Color(0.90f, 0.86f, 0.78f), true);
                BuildStylizedPerson(bazaar.transform, "MerchantB_" + i, lp + new Vector3(0.65f, 0f, 0.15f), -95f, npcColorsB[i], new Color(0.75f, 0.68f, 0.58f), false);

                GameObject mark = TrainingVisualUtils.CreatePart("ConvMarker_" + i, PrimitiveType.Sphere, bazaar.transform,
                    lp + new Vector3(0f, 2.55f, 0f), Vector3.zero, new Vector3(0.34f, 0.34f, 0.34f), new Material(markerGold));
                ConversationMarkers[i] = mark.transform;
            }

            Vector3 incLocal = IncidentAnchor - BazaarCenter;

            GameObject elderGo = new GameObject("ElderlyManRoot");
            elderGo.transform.SetParent(bazaar.transform, false);
            elderGo.transform.localPosition = incLocal + new Vector3(0f, 0f, 2.4f);
            BuildStylizedPerson(elderGo.transform, "ElderlyBody", Vector3.zero, 180f, new Color(0.45f, 0.42f, 0.38f), new Color(0.92f, 0.92f, 0.92f), true);
            ElderlyManTransform = elderGo.transform;

            GameObject alertMark = TrainingVisualUtils.CreatePart("IncidentAlertMarker", PrimitiveType.Sphere, bazaar.transform,
                incLocal + new Vector3(0f, 2.9f, 2.4f), Vector3.zero, new Vector3(0.48f, 0.48f, 0.48f), markerAlert);
            IncidentMarker = alertMark.transform;
            IncidentMarker.gameObject.SetActive(false);

            PickpocketTransforms = new Transform[3];
            PickpocketCloakRenderers = new Renderer[3];
            _pickpocketBasePositions = new Vector3[3];

            Vector3[] thiefOffsets =
            {
                new Vector3(-2.6f, 0f, 3.4f),
                new Vector3(0f, 0f, 3.8f),
                new Vector3(2.6f, 0f, 3.4f)
            };

            for (int i = 0; i < 3; i++)
            {
                GameObject tRoot = new GameObject("Pickpocket_" + i);
                tRoot.transform.SetParent(bazaar.transform, false);
                tRoot.transform.localPosition = incLocal + thiefOffsets[i];
                _pickpocketBasePositions[i] = tRoot.transform.position;

                Material cloakMat = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.14f, 0.18f), 0.15f);
                Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.82f, 0.68f, 0.54f), 0.2f);
                Material scarfMat = TrainingVisualUtils.CreateMaterial(new Color(0.48f, 0.14f, 0.14f), 0.2f);

                GameObject torso = TrainingVisualUtils.CreatePart("Cloak", PrimitiveType.Cylinder, tRoot.transform,
                    new Vector3(0f, 0.85f, 0f), Vector3.zero, new Vector3(0.62f, 0.85f, 0.52f), cloakMat);
                TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, tRoot.transform,
                    new Vector3(0f, 1.82f, 0f), Vector3.zero, new Vector3(0.36f, 0.38f, 0.36f), skinMat);
                TrainingVisualUtils.CreatePart("Hood", PrimitiveType.Sphere, tRoot.transform,
                    new Vector3(0f, 1.90f, 0.04f), Vector3.zero, new Vector3(0.42f, 0.34f, 0.42f), cloakMat);
                TrainingVisualUtils.CreatePart("Scarf", PrimitiveType.Cylinder, tRoot.transform,
                    new Vector3(0f, 1.54f, 0f), Vector3.zero, new Vector3(0.46f, 0.10f, 0.44f), scarfMat);

                PickpocketTransforms[i] = tRoot.transform;
                PickpocketCloakRenderers[i] = torso.GetComponent<Renderer>();
                tRoot.SetActive(i == 1);
            }
        }

        private void BuildMarketStall(Transform parent, string name, Vector3 localPos, float yaw, Material woodMat, Color canopyColor)
        {
            GameObject stall = new GameObject(name);
            stall.transform.SetParent(parent, false);
            stall.transform.localPosition = localPos;
            stall.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Material canopyMat = TrainingVisualUtils.CreateMaterial(canopyColor, 0.15f);
            Material crateMat = TrainingVisualUtils.CreateMaterial(new Color(0.56f, 0.42f, 0.24f), 0.16f);

            TrainingVisualUtils.CreatePart("Counter", PrimitiveType.Cube, stall.transform, new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(4.2f, 1.1f, 1.35f), woodMat);
            TrainingVisualUtils.CreatePart("Post_FL", PrimitiveType.Cylinder, stall.transform, new Vector3(-1.95f, 1.55f, -0.55f), Vector3.zero, new Vector3(0.12f, 1.55f, 0.12f), woodMat);
            TrainingVisualUtils.CreatePart("Post_FR", PrimitiveType.Cylinder, stall.transform, new Vector3(1.95f, 1.55f, -0.55f), Vector3.zero, new Vector3(0.12f, 1.55f, 0.12f), woodMat);
            TrainingVisualUtils.CreatePart("Post_BL", PrimitiveType.Cylinder, stall.transform, new Vector3(-1.95f, 1.75f, 0.55f), Vector3.zero, new Vector3(0.12f, 1.75f, 0.12f), woodMat);
            TrainingVisualUtils.CreatePart("Post_BR", PrimitiveType.Cylinder, stall.transform, new Vector3(1.95f, 1.75f, 0.55f), Vector3.zero, new Vector3(0.12f, 1.75f, 0.12f), woodMat);
            TrainingVisualUtils.CreatePart("Canopy", PrimitiveType.Cube, stall.transform, new Vector3(0f, 3.15f, 0f), new Vector3(-10f, 0f, 0f), new Vector3(4.6f, 0.14f, 2.2f), canopyMat);
            TrainingVisualUtils.CreatePart("Crate_A", PrimitiveType.Cube, stall.transform, new Vector3(-1.2f, 1.32f, 0f), new Vector3(0f, 12f, 0f), new Vector3(0.7f, 0.46f, 0.65f), crateMat);
            TrainingVisualUtils.CreatePart("Crate_B", PrimitiveType.Cube, stall.transform, new Vector3(0.9f, 1.28f, -0.1f), new Vector3(0f, -8f, 0f), new Vector3(0.85f, 0.38f, 0.6f), crateMat);
        }

        private Transform BuildStylizedPerson(
            Transform parent, string name, Vector3 localPos, float yaw, Color robeColor, Color headwearColor, bool hasTurban)
        {
            GameObject p = new GameObject(name);
            p.transform.SetParent(parent, false);
            p.transform.localPosition = localPos;
            p.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Material robeMat = TrainingVisualUtils.CreateMaterial(robeColor, 0.18f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.74f, 0.60f), 0.18f);
            Material headMat = TrainingVisualUtils.CreateMaterial(headwearColor, 0.22f);

            TrainingVisualUtils.CreatePart("Robe", PrimitiveType.Cylinder, p.transform, new Vector3(0f, 0.82f, 0f), Vector3.zero, new Vector3(0.64f, 0.82f, 0.54f), robeMat);

            GameObject headPivot = new GameObject("HeadPivot");
            headPivot.transform.SetParent(p.transform, false);
            headPivot.transform.localPosition = new Vector3(0f, 1.68f, 0f);

            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, headPivot.transform, new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.36f, 0.38f, 0.36f), skinMat);
            if (hasTurban)
            {
                TrainingVisualUtils.CreatePart("Turban", PrimitiveType.Sphere, headPivot.transform, new Vector3(0f, 0.32f, 0f), Vector3.zero, new Vector3(0.48f, 0.30f, 0.48f), headMat);
            }
            else
            {
                TrainingVisualUtils.CreatePart("Cap", PrimitiveType.Cylinder, headPivot.transform, new Vector3(0f, 0.30f, 0f), Vector3.zero, new Vector3(0.34f, 0.14f, 0.34f), headMat);
            }
            return headPivot.transform;
        }

        public void PlaySealStampReaction()
        {
            _sealStampAnim = 0.28f;
            _vizierNodTimer = 0.55f;
        }

        public void MarkConversationListened(int index)
        {
            if (ConversationMarkers == null || index < 0 || index >= ConversationMarkers.Length) return;
            Renderer r = ConversationMarkers[index].GetComponent<Renderer>();
            if (r != null)
            {
                Color doneCol = new Color(0.28f, 0.85f, 0.42f);
                if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", doneCol);
                if (r.material.HasProperty("_EmissionColor")) r.material.SetColor("_EmissionColor", doneCol * 0.4f);
            }
        }

        public void RevealAllPickpockets(bool visible)
        {
            if (PickpocketTransforms == null) return;
            for (int i = 0; i < PickpocketTransforms.Length; i++)
            {
                PickpocketTransforms[i].gameObject.SetActive(visible);
                PickpocketTransforms[i].position = _pickpocketBasePositions[i];
                PickpocketTransforms[i].LookAt(IncidentAnchor);
            }
        }

        public void SetPickpocketLungeProgress(int thiefIndex, float lunge01, bool highlightTelegraph)
        {
            if (PickpocketTransforms == null || thiefIndex < 0 || thiefIndex >= PickpocketTransforms.Length) return;

            Vector3 start = _pickpocketBasePositions[thiefIndex];
            Vector3 target = IncidentAnchor + new Vector3(0f, 0f, 1.05f);
            PickpocketTransforms[thiefIndex].position = Vector3.Lerp(start, target, Mathf.Clamp01(lunge01));
            PickpocketTransforms[thiefIndex].LookAt(new Vector3(IncidentAnchor.x, 0f, IncidentAnchor.z));

            Renderer r = PickpocketCloakRenderers[thiefIndex];
            if (r != null)
            {
                Color c = highlightTelegraph ? new Color(0.85f, 0.22f, 0.16f) : new Color(0.16f, 0.14f, 0.18f);
                if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", c);
            }
        }

        public void ResetAllPickpocketPoses()
        {
            if (PickpocketTransforms == null) return;
            for (int i = 0; i < PickpocketTransforms.Length; i++)
            {
                SetPickpocketLungeProgress(i, 0f, false);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Divan şamdan & avize alev titremesi (DivanCall ile aynı Perlin gürültüsü)
            if (!_inBazaarMode)
            {
                float t = Time.time;
                for (int i = 0; i < _flames.Count; i++)
                {
                    FlickerLight f = _flames[i];
                    if (f.Light == null) continue;
                    float n = Mathf.PerlinNoise(f.Seed, t * 2.3f) * 0.6f + Mathf.PerlinNoise(f.Seed + 7.1f, t * 7.7f) * 0.4f;
                    f.Light.intensity = f.BaseIntensity * Mathf.Lerp(0.82f, 1.12f, n);
                }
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

            // Vezir baş sallama tepkisi
            if (_vizierNodTimer > 0f && VizierHeads != null)
            {
                _vizierNodTimer = Mathf.Max(0f, _vizierNodTimer - dt);
                float nod = Mathf.Sin((_vizierNodTimer / 0.55f) * Mathf.PI * 2f) * 14f;
                for (int i = 0; i < VizierHeads.Length; i++)
                {
                    if (VizierHeads[i] != null) VizierHeads[i].localRotation = Quaternion.Euler(nod, 0f, 0f);
                }
            }

            if (ConversationMarkers != null)
            {
                for (int i = 0; i < ConversationMarkers.Length; i++)
                {
                    if (ConversationMarkers[i] == null) continue;
                    Vector3 p = ConversationMarkers[i].localPosition;
                    p.y = 2.55f + Mathf.Sin(Time.time * 3f + i) * 0.14f;
                    ConversationMarkers[i].localPosition = p;
                }
            }
            if (IncidentMarker != null && IncidentMarker.gameObject.activeSelf)
            {
                Vector3 p = IncidentMarker.localPosition;
                p.y = 2.9f + Mathf.Sin(Time.time * 5.5f) * 0.18f;
                IncidentMarker.localPosition = p;
            }
        }
    }
}
