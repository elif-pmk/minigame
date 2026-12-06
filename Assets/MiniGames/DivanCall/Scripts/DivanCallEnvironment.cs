using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.DivanCall
{
    /// <summary>
    /// Divan sahnesini kurar: Blender mekânını (DivanRoom) yükler, işaretçilerden salonun eksenini çıkarır ve bütün ek
    /// noktaları (İmparatorun ineceği basamak, babanın ayakta duracağı yer, ağaların sedirleri, kâtibin rahlesi…)
    /// Blender koordinatlarından türetir (<see cref="B"/>). Işık hikâye gün saatine bağlı (<see cref="StoryTimeOfDay"/>):
    /// batı pencerelerinden giren güneş huzmeleri (spot ışık + saydam ışık sütunu; yükseklik/renk ön ayardan), titreyen
    /// şamdanlar ve avize, ısınan pencere camları. Üç anahtarlı zaman çizgisi: 0 = giriş (Ch1 gün batımından hemen önce,
    /// Ch2 altın saat) → 1 = GÜN BATIMI (İmparator ayakta / konuşmalar) → 2 = alacakaranlık (çıkış; kandiller baskın).
    /// <see cref="SetTimeOfDay"/> / <see cref="SetDusk"/>. Mekân yüklenemezse basit bir yedek salon kurar.
    /// Not: FBX eksen dönüşümüne güvenilmez; eksen ve yönler hep işaretçi konumlarından hesaplanır.
    /// </summary>
    public class DivanCallEnvironment : MonoBehaviour
    {
        public const string LocationName = "DivanRoom";

        public static readonly Color DuskColor = new Color(0.06f, 0.04f, 0.035f, 1f);
        private static readonly Color FlameColor = new Color(1f, 0.64f, 0.32f, 1f);
        private const float InteriorAmbient = 0.58f;   // dış ortam ışığının salona düşen payı (keçe ışığı emer: biraz yüksek)
        private const float ShaftPerSun = 8.2f;        // huzme spot şiddeti = güneş şiddeti × bu

        // Salon ekseni (Blender: x sağ, y kapıdan tahta, z yukarı) → Unity
        private Vector3 _origin;
        private Vector3 _right = Vector3.right;
        private Vector3 _fwd = Vector3.forward;
        private float _scale = 1f;

        public Vector3 Forward => _fwd;
        public Vector3 Right => _right;
        public bool UsingFallback { get; private set; }

        // İşaretçiler (varsa) ya da türetilmiş noktalar
        public Vector3 Spawn { get; private set; }
        public Vector3 LalaStart { get; private set; }
        public Vector3 Kneel { get; private set; }
        public Vector3 FatherSeat { get; private set; }
        public Vector3 EmperorSeat { get; private set; }
        public Vector3 BrotherPos { get; private set; }
        public Vector3 EmptyBrotherPos { get; private set; }
        public Vector3 Exit { get; private set; }
        public Vector3 DoorCenter { get; private set; }
        public Vector3[] Guards { get; private set; }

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
            public float BaseIntensity;
        }

        private readonly List<FlickerLight> _flames = new List<FlickerLight>();
        private readonly List<SunShaft> _shafts = new List<SunShaft>();
        private readonly List<Material> _windowMats = new List<Material>();
        // Zaman çizgisi (anahtar birimi): 0 = giriş, 1 = gün batımı, 2 = alacakaranlık
        private readonly StoryTimeOfDay.Stage[] _keys =
        {
            StoryTimeOfDay.Stage.PreSunset, StoryTimeOfDay.Stage.Sunset, StoryTimeOfDay.Stage.Dusk
        };
        private float _tod, _todTarget, _todSpeed = 1f;
        private UnityEngine.Rendering.Volume _volume;
        private float _flameDip;         // 0..1: şamdanlar bir an kısılır (gölge anı)
        private float _flameDipTarget;
        private Camera _cam;

        private Transform _ring;
        private Material _ringMat;
        private float _ringAlpha, _ringTarget, _ringBoost;
        private GameObject _doorBarrier;

        /// <param name="start">Girişteki gün saati (Ch1: PreSunset, Ch2: GoldenHour). Sonra Sunset → Dusk.</param>
        public void Build(Camera cam, StoryTimeOfDay.Stage start = StoryTimeOfDay.Stage.PreSunset)
        {
            _cam = cam;
            _keys[0] = start;
            ChapterOneFelt.BeginScene();   // keçe diorama: önbellekler temiz başlasın (dönüşüm ApplyFelt'te)
            if (!TryLoadLocation())
            {
                BuildFallbackHall();
            }

            SetupAmbience();
            CreateLights();
            BuildProps();
            BuildDoorBarrier();
            BuildTargetRing();
            _volume = StoryTimeOfDay.ApplyPostFx(_cam, CurrentPreset());
            // Keçe: doygunluk hafif kırık, kontrast düşük (lif dokusu sertleşmesin), "kutudaki diorama" vinyeti;
            // pencere ışıltısı için bloom ölçülü.
            ChapterOneFelt.TunePostFx(_volume, -6f, 4f, 0.28f, 0.3f);
            ApplyTimeOfDay();
        }

        /// <summary>
        /// Salonu keçe dioramaya çevirir (figürler ve kedi kurulduktan SONRA çağrılır). Pencere camları gün saatiyle
        /// renk değiştirdiği için yerinde keçe pano yapılır; hedef halkası (ipucu) ve skip altındakiler olduğu gibi kalır.
        /// </summary>
        public void ApplyFelt(params Transform[] skip)
        {
            System.Collections.Generic.List<Transform> s = new System.Collections.Generic.List<Transform>(skip ?? new Transform[0]);
            s.Add(_ring);
            MiniGames.Karakterler.FeltWorld.Options opt = ChapterOneFelt.Options(new Color(1f, 0.98f, 0.95f), 0.03f,
                new[] { "window" }, s.ToArray());
            ChapterOneFelt.Feltify(transform, opt);
            for (int i = 0; i < _windowMats.Count; i++) ChapterOneFelt.MakeFeltPane(_windowMats[i]);
            if (!UsingFallback) ChapterOneFelt.StitchDivanRoom(transform, B, _right, _fwd, _scale);
            ChapterOneFelt.KeepLightsSoft(gameObject, 0.55f, 0.08f);
            ApplyTimeOfDay();
        }

        /// <summary>Blender koordinatını (x sağ, y kapıdan tahta, z yukarı; metre) Unity dünya konumuna çevirir.</summary>
        public Vector3 B(float x, float y, float z = 0f)
        {
            return _origin + _right * (x * _scale) + _fwd * (y * _scale) + Vector3.up * (z * _scale);
        }

        // ------------------------------------------------------------------
        // Mekân
        // ------------------------------------------------------------------
        private bool TryLoadLocation()
        {
            LoadedLocation loc = LocationLoader.Load(LocationName, transform);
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
            _scale = axis.magnitude / 16.2f;          // Blender'da spawn y=1.4, diz çökme y=17.6
            _fwd = axis.normalized;
            _right = Vector3.Cross(Vector3.up, _fwd);
            Transform g1 = loc.Marker("NPC_Guard_01");
            Transform g2 = loc.Marker("NPC_Guard_02");
            if (g1 != null && g2 != null && Vector3.Dot(g2.position - g1.position, _right) < 0f)
            {
                _right = -_right; // Guard_02 Blender'da +x tarafında
            }
            _origin = new Vector3(sp.x, sp.y, sp.z) - _fwd * (1.4f * _scale);

            Spawn = Ground(sp);
            Kneel = Ground(kn);
            LalaStart = Ground(loc.MarkerPosition("NPC_Lala", B(0.9f, 0.7f)));
            FatherSeat = loc.MarkerPosition("NPC_Father", B(0f, 22.5f, 1.54f));
            EmperorSeat = loc.MarkerPosition("NPC_Emperor", B(3.45f, 22.3f, 1.72f));
            BrotherPos = Ground(loc.MarkerPosition("NPC_BrotherElder", B(-1.4f, 17.7f)));
            EmptyBrotherPos = Ground(loc.MarkerPosition("NPC_BrotherMiddle", B(1.4f, 17.7f)));
            Exit = Ground(loc.MarkerPosition("Exit", B(0f, -1.6f)));
            DoorCenter = B(0f, 0.2f);
            Guards = new[]
            {
                Ground(loc.MarkerPosition("NPC_Guard_01", B(-3.3f, 8f))),
                Ground(loc.MarkerPosition("NPC_Guard_02", B(3.3f, 8f))),
                Ground(loc.MarkerPosition("NPC_Guard_03", B(-3.3f, 16f))),
                Ground(loc.MarkerPosition("NPC_Guard_04", B(3.3f, 16f)))
            };

            // Pencere camları gündüzün soğuk mavisi yerine akşam güneşiyle ısınsın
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

            UsingFallback = false;
            return true;
        }

        private Vector3 Ground(Vector3 p)
        {
            p.y = _origin.y;
            return p;
        }

        private void BuildFallbackHall()
        {
            UsingFallback = true;
            _origin = Vector3.zero;
            _right = Vector3.right;
            _fwd = Vector3.forward;
            _scale = 1f;

            GameObject rootGo = new GameObject("FallbackDivan_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            Material marble = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.62f, 0.64f), 0.4f);
            Material plaster = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.72f, 0.62f), 0.08f);
            Material stone = TrainingVisualUtils.CreateMaterial(new Color(0.70f, 0.68f, 0.62f), 0.15f);
            Material red = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.12f, 0.12f), 0.05f);
            Material gold = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.62f, 0.24f), 0.5f, 0.35f);
            Material tile = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.32f, 0.62f), 0.6f);

            Box("Floor", root, B(0f, 12f, -0.15f), new Vector3(15.2f, 0.3f, 25.2f), marble);
            Box("Ceiling", root, B(0f, 12f, 8.2f), new Vector3(15.2f, 0.4f, 25.2f), plaster);
            Box("WallL", root, B(-7.3f, 12f, 4f), new Vector3(0.6f, 8f, 25.2f), plaster);
            Box("WallR", root, B(7.3f, 12f, 4f), new Vector3(0.6f, 8f, 25.2f), plaster);
            Box("WallBack", root, B(0f, 24.3f, 4f), new Vector3(14f, 8f, 0.6f), tile);
            Box("WallFrontL", root, B(-4.3f, -0.3f, 4f), new Vector3(5.4f, 8f, 0.6f), plaster);
            Box("WallFrontR", root, B(4.3f, -0.3f, 4f), new Vector3(5.4f, 8f, 0.6f), plaster);
            Box("Lintel", root, B(0f, -0.3f, 6.1f), new Vector3(3.2f, 3.8f, 0.6f), plaster);
            Box("Vestibule", root, B(0f, -4.8f, 2.5f), new Vector3(5f, 5f, 0.4f), stone);
            for (int k = 0; k < 4; k++)
            {
                float y0 = 18.4f + 0.4f * k;
                float len = 24f - y0;
                Box("Step" + k, root, B(0f, y0 + len / 2f, 0.2f * k + 0.1f), new Vector3(10.4f, 0.2f, len), stone);
            }
            Box("Throne", root, B(0f, 22.6f, 1.1f), new Vector3(3f, 0.6f, 1.5f), red);
            Box("EmperorSeat", root, B(3.45f, 22.35f, 1.3f), new Vector3(1.1f, 1.0f, 0.95f), gold);
            Box("Carpet", root, B(0f, 9.35f, 0.015f), new Vector3(2.2f, 0.03f, 18.1f), red, false);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    Box("Column", root, B(s * 4f, 4f + 4f * i, 3.9f), new Vector3(0.84f, 7.8f, 0.84f), stone);
                }
                for (int i = 0; i < 2; i++)
                {
                    Box("Sedir", root, B(s * 6.55f, 10f + 4f * i, 0.24f), new Vector3(0.9f, 0.48f, 3f), red);
                }
            }

            Spawn = B(0f, 1.4f);
            Kneel = B(0f, 17.6f);
            LalaStart = B(0.9f, 0.7f);
            FatherSeat = B(0f, 22.5f, 1.54f);
            EmperorSeat = B(3.45f, 22.3f, 1.72f);
            BrotherPos = B(-1.4f, 17.7f);
            EmptyBrotherPos = B(1.4f, 17.7f);
            Exit = B(0f, -1.6f);
            DoorCenter = B(0f, 0.2f);
            Guards = new[] { B(-3.3f, 8f), B(3.3f, 8f), B(-3.3f, 16f), B(3.3f, 16f) };
        }

        private GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = true)
        {
            GameObject go = TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, parent, Vector3.zero, Vector3.zero, size * _scale, mat, !collider);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(_fwd, Vector3.up);
            return go;
        }

        // ------------------------------------------------------------------
        // Işık / atmosfer
        // ------------------------------------------------------------------
        private void SetupAmbience()
        {
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.25f;

            Light[] existing = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            foreach (Light l in existing)
            {
                if (l.type == LightType.Directional) l.enabled = false;
            }
        }

        private void CreateLights()
        {
            // Şamdanlar: basamak dibi, taht yanları, revak tarafındaki dört şamdan; ortada avize (tek gölgeli alev ışığı yok,
            // gölgeyi güneş verir).
            for (int s = -1; s <= 1; s += 2)
            {
                AddFlame("Steps", B(s * 2.5f, 17.9f, 2.6f), 1.5f, 5f);
                AddFlame("Throne", B(s * 2.0f, 23.2f, 3.2f), 1.4f, 4.5f);
                AddFlame("Aisle", B(s * 5.0f, 8f, 2.2f), 0.9f, 3.6f);
                AddFlame("Aisle", B(s * 5.0f, 16f, 2.2f), 0.9f, 3.6f);
            }
            AddFlame("Chandelier", B(0f, 12f, 5.3f), 2.4f, 9f);

            // Batı (sağ, +x) pencerelerinden akşam güneşi: kapıya doğru hafif eğik, sol tarafta yere düşer.
            float[] ys = { 6f, 10f, 14f, 18f };
            for (int i = 0; i < ys.Length; i++)
            {
                float y = ys[i];
                Vector3 from = B(6.6f, y, 5.7f); // pencere kafesi ve denizliğin önünde (gölge atmasınlar)
                AddSunShaft("Sun_" + i, from, i == ys.Length - 1);
            }
        }

        private void AddFlame(string name, Vector3 position, float intensity, float range)
        {
            GameObject go = new GameObject("Light_" + name);
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = FlameColor;
            light.intensity = intensity;
            light.range = range * _scale;
            light.shadows = LightShadows.None;
            _flames.Add(new FlickerLight { Light = light, BaseIntensity = intensity, Seed = Random.value * 100f });
        }

        private void AddSunShaft(string name, Vector3 from, bool shadows)
        {
            GameObject go = new GameObject("Light_" + name);
            go.transform.SetParent(transform, false);
            go.transform.position = from;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.intensity = 7f;
            light.spotAngle = 30f;
            light.innerSpotAngle = 12f;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;

            SunShaft shaft = new SunShaft { From = from, Light = light, BaseIntensity = light.intensity };

            // Görünür ışık sütunu: toz zerreli havada süzülen huzme (eklemeli saydam kutu, kenarları yumuşak)
            Material beamMat = CreateTransparentMaterial(true, BeamTexture());
            if (beamMat != null)
            {
                GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.name = "SunBeam_" + name;
                Destroy(beam.GetComponent<Collider>());
                beam.transform.SetParent(transform, false);
                MeshRenderer mr = beam.GetComponent<MeshRenderer>();
                mr.sharedMaterial = beamMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                shaft.Beam = mr;
                shaft.BeamMat = beamMat;
            }
            _shafts.Add(shaft);
            AimShaft(shaft, CurrentPreset().Elevation);
        }

        /// <summary>
        /// Huzmeyi güneş yüksekliğine göre yöneltir: batı penceresinden doğuya (hafifçe kapıya doğru) iner; güneş
        /// alçaldıkça ışık zeminden karşı duvara tırmanır.
        /// </summary>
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
                // yerel Y ≈ salon ekseni (pencere genişliği), yerel X ≈ pencerenin yüksekliği yönü
                bt.localScale = new Vector3(1.6f * _scale, 1.2f * _scale, len);
            }
        }

        private static Texture2D _beamTex;
        private static Texture2D _softTex;

        /// <summary>Kenarlara doğru sönen, ortası parlak döşenmeyen doku (ışık sütunu yüzleri için).</summary>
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

        /// <summary>Yumuşak kenarlı oval leke (gölge bacakları için).</summary>
        public static Texture2D SoftTexture()
        {
            if (_softTex != null) return _softTex;
            const int n = 64;
            _softTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            _softTex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f;
                    float v = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(u), 2.5f)) * Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(v), 6f));
                    _softTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _softTex.Apply();
            return _softTex;
        }

        /// <summary>
        /// URP Unlit'ten saydam malzeme (additive = ışık sütunu, değilse alfa karışımlı gölge). Shader bulunamazsa null.
        /// </summary>
        public static Material CreateTransparentMaterial(bool additive, Texture2D tex)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            Material m = new Material(sh);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0f));
            return m;
        }

        /// <summary>Zaman çizgisinde hedefe yumuşakça git (anahtar birimi: 0 giriş, 1 gün batımı, 2 alacakaranlık).</summary>
        public void SetTimeOfDay(float key, float seconds)
        {
            _todTarget = Mathf.Clamp(key, 0f, _keys.Length - 1);
            _todSpeed = Mathf.Abs(_todTarget - _tod) / Mathf.Max(0.05f, seconds);
        }

        /// <summary>Hedef daha ilerideyse dokunmaz (geri sarmaz); değilse hedefe "seconds" içinde ilerler.</summary>
        public void AdvanceTimeOfDay(float key, float seconds)
        {
            if (key <= _todTarget) return;
            SetTimeOfDay(key, seconds);
        }

        /// <summary>Eski arayüz: 0..1, zaman çizgisinin tamamına yayılır (1 = alacakaranlık: güneş batmış, kandiller baskın).</summary>
        public void SetDusk(float target, float seconds)
        {
            SetTimeOfDay(Mathf.Clamp01(target) * (_keys.Length - 1), seconds);
        }

        public StoryTimeOfDay.Preset CurrentPreset()
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(_tod), 0, _keys.Length - 2);
            return StoryTimeOfDay.Lerp(_keys[i], _keys[i + 1], Mathf.SmoothStep(0f, 1f, _tod - i));
        }

        /// <summary>Şamdan ve avize bir an kısılır (bir esinti, bir gölge). Kendisi geri açılır.</summary>
        public void DipFlames(float amount)
        {
            _flameDipTarget = Mathf.Clamp01(amount);
        }

        private void ApplyTimeOfDay()
        {
            StoryTimeOfDay.Preset p = CurrentPreset();
            float night = Mathf.Clamp01(_tod - 1f);   // 0 gün batımına kadar, 1 alacakaranlık
            StoryTimeOfDay.ApplyAmbient(p, InteriorAmbient);
            StoryTimeOfDay.UpdatePostFx(_volume, p);
            if (_cam != null) _cam.backgroundColor = ChapterOneFelt.Wool(Color.Lerp(new Color(0.09f, 0.06f, 0.045f), DuskColor, night));

            Color sun = p.SunColor;
            float beamA = Mathf.Lerp(0.012f, 0.085f, Mathf.InverseLerp(0.12f, 0.85f, p.SunIntensity));
            for (int i = 0; i < _shafts.Count; i++)
            {
                SunShaft s = _shafts[i];
                AimShaft(s, p.Elevation);
                if (s.Light != null)
                {
                    s.Light.color = sun;
                    s.Light.intensity = ShaftPerSun * p.SunIntensity;
                }
                if (s.BeamMat != null)
                {
                    s.BeamMat.SetColor("_BaseColor", new Color(sun.r, sun.g * 0.92f, sun.b * 0.8f, beamA));
                }
            }

            // Keçe pano: boyalı yün tonunda, ışıması bir parça kısık (cam parlaklığı değil, aydınlık keçe)
            Color glass = ChapterOneFelt.Wool(Color.Lerp(p.SkyColor, p.SunColor, 0.55f));
            for (int i = 0; i < _windowMats.Count; i++)
            {
                Material m = _windowMats[i];
                if (m == null) continue;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", glass);
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", glass * (0.5f + 2.2f * p.SunIntensity));
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!Mathf.Approximately(_tod, _todTarget))
            {
                _tod = Mathf.MoveTowards(_tod, _todTarget, _todSpeed * dt);
                ApplyTimeOfDay();
            }

            // Kısılma hızlı iner, yavaş toparlanır
            if (_flameDipTarget > _flameDip) _flameDip = Mathf.MoveTowards(_flameDip, _flameDipTarget, dt * 4f);
            else _flameDip = Mathf.MoveTowards(_flameDip, _flameDipTarget, dt * 0.9f);
            _flameDipTarget = Mathf.MoveTowards(_flameDipTarget, 0f, dt * 1.6f);

            float t = Time.time;
            float duskBoost = Mathf.Lerp(0.8f, 1.25f, CurrentPreset().Lamps); // güneş battıkça kandiller daha baskın
            for (int i = 0; i < _flames.Count; i++)
            {
                FlickerLight f = _flames[i];
                if (f.Light == null) continue;
                float n = Mathf.PerlinNoise(f.Seed, t * 2.3f) * 0.6f + Mathf.PerlinNoise(f.Seed + 7.1f, t * 7.7f) * 0.4f;
                float lo = Mathf.Lerp(0.82f, 0.35f, _flameDip);
                f.Light.intensity = f.BaseIntensity * duskBoost * (1f - 0.6f * _flameDip) * Mathf.Lerp(lo, 1.1f, n);
            }

            UpdateRing(dt);
        }

        // ------------------------------------------------------------------
        // Ek eşyalar
        // ------------------------------------------------------------------
        public Vector3 ScribeSeat => B(-2.85f, 16.75f, 0.12f);
        public Vector3 ScribeFace => B(-0.6f, 19.4f, 0f);

        private void BuildProps()
        {
            // Kâtibin minderi ve rahlesi (sol önde, basamak dibine yakın)
            GameObject root = new GameObject("DivanProps");
            root.transform.SetParent(transform, false);
            root.transform.position = B(-2.85f, 16.75f);
            Vector3 face = ScribeFace - root.transform.position;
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
            MiniGames.Karakterler.FeltWorld.StitchBuilder st = new MiniGames.Karakterler.FeltWorld.StitchBuilder();
            st.Rect(new Vector3(0f, 0.12f, 0f) * s, Vector3.right, Vector3.forward, Vector3.up, 0.8f * s, 0.8f * s, 0.05f * s);
            st.Build("MinderStitches", r, new Color(0.90f, 0.80f, 0.52f));
        }

        private void BuildDoorBarrier()
        {
            // Akış bitene kadar oyuncu kapıdan dışarı (giriş koridoruna) çıkamasın.
            _doorBarrier = new GameObject("DoorBarrier");
            _doorBarrier.transform.SetParent(transform, false);
            _doorBarrier.transform.position = B(0f, -0.25f, 2f);
            _doorBarrier.transform.rotation = Quaternion.LookRotation(_fwd, Vector3.up);
            BoxCollider bc = _doorBarrier.AddComponent<BoxCollider>();
            bc.size = new Vector3(3.6f, 4.2f, 0.3f) * _scale;

            // Basamak dibi: oyuncu İmparatorun ineceği ilk basamağa çıkıp onun içinde durmasın
            // (ilk basamak 0.2 m; oyuncunun alçak yoklaması ona takılmıyor).
            GameObject stair = new GameObject("StairGuard");
            stair.transform.SetParent(transform, false);
            stair.transform.position = B(0f, 18.6f, 0.6f);
            stair.transform.rotation = Quaternion.LookRotation(_fwd, Vector3.up);
            BoxCollider sc = stair.AddComponent<BoxCollider>();
            sc.size = new Vector3(10.4f, 1.2f, 0.4f) * _scale;
        }

        // ------------------------------------------------------------------
        // Hedef halkası (ipucu): halının üstünde hafif parlayan altın halka
        // ------------------------------------------------------------------
        private void BuildTargetRing()
        {
            GameObject go = new GameObject("TargetRing");
            go.transform.SetParent(transform, false);
            _ring = go.transform;
            _ringMat = TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.75f, 0.3f), 0.5f, 0f, new Color(0.95f, 0.70f, 0.25f) * 1.2f);
            const int n = 22;
            const float radius = 0.48f;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                TrainingVisualUtils.CreatePart("Seg", PrimitiveType.Cube, _ring, p, new Vector3(0f, -a * Mathf.Rad2Deg, 0f),
                    new Vector3(0.035f, 0.012f, 0.13f), _ringMat);
            }
            _ring.gameObject.SetActive(false);
        }

        /// <summary>Halkayı verilen yerde gösterir/gizler. boost: takılınca büyür ve parlar.</summary>
        public void ShowRing(Vector3 groundPos, bool visible, bool boost = false)
        {
            if (_ring == null) return;
            _ring.position = groundPos + Vector3.up * 0.045f;
            _ringTarget = visible ? 1f : 0f;
            if (boost) _ringBoost = 1f;
            if (visible) _ring.gameObject.SetActive(true);
            if (visible) { ShowObjective(groundPos); if (boost) ObjectiveMarker.Urgency = 0.7f; }
            else ObjectiveMarker.Hide();
        }

        public void HideRing()
        {
            _ringTarget = 0f;
            ObjectiveMarker.Hide();
        }

        /// <summary>Görev işaretçisini (duvar arkasında kaybolmaz) zemindeki hedefin üstünde gösterir; halka açılmaz.</summary>
        public void ShowObjective(Vector3 groundPos)
        {
            ObjectiveMarker.Show(groundPos + Vector3.up * (1.7f * _scale));
        }

        private void UpdateRing(float dt)
        {
            if (_ring == null) return;
            _ringAlpha = Mathf.MoveTowards(_ringAlpha, _ringTarget, dt * 1.5f);
            _ringBoost = Mathf.MoveTowards(_ringBoost, 0f, dt * 0.08f);
            if (_ringAlpha <= 0.001f)
            {
                if (_ring.gameObject.activeSelf) _ring.gameObject.SetActive(false);
                return;
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f);
            float scale = (0.8f + 0.12f * pulse + 0.6f * _ringBoost) * Mathf.Lerp(0.6f, 1f, _ringAlpha) * _scale;
            _ring.localScale = new Vector3(scale, 1f, scale);
            _ring.Rotate(Vector3.up, dt * 12f, Space.World);
            if (_ringMat != null)
            {
                Color e = new Color(0.95f, 0.70f, 0.25f) * ((0.4f + 0.8f * pulse + 1.4f * _ringBoost) * _ringAlpha);
                _ringMat.SetColor("_EmissionColor", e);
            }
        }
    }
}
