using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.HaremWalk;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.MabeynWalk
{
    /// <summary>
    /// MABEYN AVLUSU — YÜRÜYÜŞ (oyun değil; harem ile selamlık arasındaki taş avludan kısa bir geçiş, 20–40 sn).
    /// Saray kapı haritasında her kapı tek bir yere açılır (harem → HaremCorridor, divan → DivanRoom,
    /// lala → LalaStudy, dis → saray dışı). İstek <see cref="MabeynRoute"/> sözleşmesiyle gelir (PlayerPrefs, okunur ve
    /// silinir): oyuncu MK_Spawn_&lt;from&gt;'da başlar, arkasındaki kapı kapanır; görev hedef kapıyı adlandırır, hedef kapının
    /// önü hafifçe aydınlıktır. Kapıda [E] → kanatlar açılır → kısa kararma → sonraki sahne (HaremWalk'a harem kapısından,
    /// kol A → şehzadenin odası rotasıyla girilir). Ortam (ışık, kimlerin avluda olduğu, birkaç satır) mabeyn_ctx'e göre.
    /// Mekân konumları Blender koordinatlarıyla yazılır (tools/locations/Mabeyn.py) ve üç işaretçiden çözülen çerçeveyle
    /// Unity'ye çevrilir; mekân yoksa basit bir yedek avlu kurulur. Tab → hub. Yalnızca "Nasıl oynanır [H]" kartı (beklemez).
    /// </summary>
    public class MabeynWalkManager : MonoBehaviour
    {
        public const string LocationName = "Mabeyn";

        [Header("Oyuncu")]
        public float childEyeHeight = 1.38f;
        public float youthEyeHeight = 1.58f;
        public float walkSpeed = 3.0f;
        public float sprintSpeed = 5.0f;

        [Header("Akış")]
        public float doorReach = 2.3f;
        public float stallHintSeconds = 20f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;
        public Material daySkybox;
        public Material eveningSkybox;

        // ------------------------------------------------------------------
        // İstek
        // ------------------------------------------------------------------

        private MabeynRoute.Request _req;
        private bool Evening => _req.Ctx == MabeynRoute.Ch1Evening || _req.Ctx == MabeynRoute.Ch2Evening;
        private bool Ch2 => _req.Ctx == MabeynRoute.Ch2Day || _req.Ctx == MabeynRoute.Ch2Evening;
        private float EyeHeight => Ch2 ? youthEyeHeight : childEyeHeight;

        // ------------------------------------------------------------------
        // Mekân çerçevesi: Blender (x, y) -> Unity
        // ------------------------------------------------------------------

        private LoadedLocation _loc;
        private bool _hasLocation;
        private Vector3 _origin;
        private Vector3 _ex = Vector3.right;
        private Vector3 _ey = Vector3.forward;
        private float _groundY;

        // Mabeyn.py'deki işaretçilerin Blender XY konumları (çerçeve çözümü için)
        private static readonly Vector2 SpawnDisB = new Vector2(0f, -8f);
        private static readonly Vector2 SpawnHaremB = new Vector2(-4.5f, 8f);
        private static readonly Vector2 SpawnLalaB = new Vector2(11f, -1.5f);
        private static readonly Vector2 FountainB = Vector2.zero;

        private struct GatePlan
        {
            public Vector2 Threshold;   // kanat düzlemi (Blender)
            public Vector2 Inward;      // avluya doğru
            public Vector2 Spawn;       // avlu içinde ~1 m
            public float Width;
            public float Height;        // kanat yüksekliği
        }

        private static GatePlan Plan(string g)
        {
            switch (g)
            {
                case MabeynRoute.Harem:
                    return new GatePlan { Threshold = new Vector2(-4.5f, 9.3f), Inward = new Vector2(0f, -1f), Spawn = SpawnHaremB, Width = 1.5f, Height = 2.55f };
                case MabeynRoute.Divan:
                    return new GatePlan { Threshold = new Vector2(-12.3f, 0f), Inward = new Vector2(1f, 0f), Spawn = new Vector2(-10.2f, 0f), Width = 3.2f, Height = 3.4f };
                case MabeynRoute.Lala:
                    return new GatePlan { Threshold = new Vector2(12.3f, -1.5f), Inward = new Vector2(-1f, 0f), Spawn = SpawnLalaB, Width = 1.3f, Height = 2.25f };
                default:
                    return new GatePlan { Threshold = new Vector2(0f, -9.3f), Inward = new Vector2(0f, 1f), Spawn = SpawnDisB, Width = 3.6f, Height = 3.0f };
            }
        }

        private static readonly string[] AllGates = { MabeynRoute.Harem, MabeynRoute.Divan, MabeynRoute.Lala, MabeynRoute.Dis };

        // ------------------------------------------------------------------
        // Kapılar
        // ------------------------------------------------------------------

        private class GateDoor
        {
            public string Id;
            public Vector3 Threshold;
            public Vector3 Inward;
            public Vector3 Spawn;
            public float Height;
            public readonly List<Transform> Leaves = new List<Transform>();
            public readonly List<Quaternion> BaseRot = new List<Quaternion>();
            public readonly List<float> Sign = new List<float>();
            public float Angle;
            public float Target;
            public float Speed = 90f;

            public Vector3 Center => Threshold + Vector3.up * (Height * 0.5f);
            public Vector3 StandPoint => Spawn;

            public void Apply()
            {
                for (int i = 0; i < Leaves.Count; i++)
                {
                    if (Leaves[i] == null) continue;
                    Leaves[i].rotation = Quaternion.AngleAxis(Sign[i] * Angle, Vector3.up) * BaseRot[i];
                }
            }
        }

        private readonly Dictionary<string, GateDoor> _doors = new Dictionary<string, GateDoor>();
        private GateDoor _fromDoor;
        private GateDoor _goalDoor;

        // ------------------------------------------------------------------
        // Sahne nesneleri
        // ------------------------------------------------------------------

        private FirstPersonController _player;
        private Vector3 _lastPlayerPos;
        private const float PlayerRadius = 0.3f;
        private const float PlayerProbeHeight = 0.9f;

        private HaremWalkHud _hud;
        private Light _goalLight;
        private Transform _guide;
        private readonly Dictionary<string, Material> _locMats = new Dictionary<string, Material>();

        private readonly List<HaremWalkFigure> _watchers = new List<HaremWalkFigure>();   // yanından geçince başını çevirenler
        private HaremWalkFigure _agha;
        private HaremWalkFigure _katip;
        private HaremWalkFigure _groom;
        private HaremWalkFigure _servant;
        private HaremWalkFigure _gardener;
        private HaremWalkFigure _sibling;      // Ch1 gündüz: Lala'nın kapısında bekleyen küçük kardeş
        private int _sibState;                  // 0 bekliyor, 1 öncü koşuyor, 2 harem kapısında
        private float _sibGroundY;
        private float _sibNagTime = -99f;
        private bool _sibWaitingForPlayer;
        private Vector3 _sibStand;

        private struct Line
        {
            public string Text;
            public float Seconds;
            public HaremWalkFigure Speaker;
        }

        private readonly Queue<Line> _lines = new Queue<Line>();
        private bool _lineRunning;

        private class Moment
        {
            public Vector2 Center;
            public float Radius;
            public float After;
            public bool Fired;
            public System.Action Run;
        }

        private readonly List<Moment> _moments = new List<Moment>();

        private AudioSource _sfx;
        private AudioSource _stepAudio;
        private float _stepAccum;

        private bool _started;
        private bool _finishing;
        private bool _leaving;
        private float _walkTime;
        private int _hintsGiven;
        private float _wrongDoorLineTime;

        private const string SpeakerAgha = "<color=#B9D99A><b>Harem Ağası</b></color>\n";
        private const string SpeakerKatip = "<color=#A9C7E8><b>Kâtip</b></color>\n";
        private const string SpeakerGroom = "<color=#E0B08F><b>Seyis</b></color>\n";
        private const string SpeakerGuard = "<color=#E89A8A><b>Muhafız</b></color>\n";

        private static readonly Color Skin = new Color(0.82f, 0.62f, 0.48f);

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            _req = MabeynRoute.Consume();

            MabeynFelt.BeginScene();
            LoadWorld();
            ConfigureAtmosphere();
            SetupCamera();
            BuildLamps();
            BuildDoors();
            SetupPlayer();
            SetupAudio();
            BuildGoalMarkers();
            BuildPeople();
            BuildMoments();
            ApplyFeltLook();

            _hud = new HaremWalkHud();
            _hud.Build();
            _hud.SetFadeImmediate(1f);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            StartCoroutine(IntroRoutine());
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void LoadWorld()
        {
            _loc = LocationLoader.Load(LocationName);
            _hasLocation = _loc != null && _loc.Marker("Spawn_dis") != null && _loc.Marker("Gate_divan") != null;

            if (_hasLocation && SolveFrame())
            {
                Physics.SyncTransforms();
                return;
            }

            _origin = _hasLocation ? _loc.Root.transform.position : Vector3.zero;
            _ex = Vector3.right;
            _ey = Vector3.forward;
            _groundY = _origin.y;
            if (!_hasLocation) BuildFallbackWorld();
            Physics.SyncTransforms();
        }

        /// <summary>MK_Spawn_dis, MK_Spawn_harem, MK_Spawn_lala işaretçilerinden Blender XY -> Unity dönüşümünü çözer.</summary>
        private bool SolveFrame()
        {
            Transform s = _loc.Marker("Spawn_dis");
            Transform h = _loc.Marker("Spawn_harem");
            Transform l = _loc.Marker("Spawn_lala");
            if (s == null || h == null || l == null) return false;

            Vector3 S = s.position;
            Vector3 d1 = h.position - S;
            Vector3 d2 = l.position - S;
            d1.y = 0f;
            d2.y = 0f;
            float a = SpawnHaremB.x - SpawnDisB.x, b = SpawnHaremB.y - SpawnDisB.y;
            float c = SpawnLalaB.x - SpawnDisB.x, d = SpawnLalaB.y - SpawnDisB.y;
            float det = a * d - b * c;
            if (Mathf.Abs(det) < 0.001f) return false;

            Vector3 ex = (d1 * d - d2 * b) / det;
            Vector3 ey = (d2 * a - d1 * c) / det;
            if (ex.magnitude < 0.3f || ex.magnitude > 3f || ey.magnitude < 0.3f || ey.magnitude > 3f) return false;

            _ex = ex;
            _ey = ey;
            _origin = S - ex * SpawnDisB.x - ey * SpawnDisB.y;
            _groundY = S.y;
            _origin.y = _groundY;
            return true;
        }

        private Vector3 W(float bx, float by, float bz = 0f)
        {
            return _origin + _ex * bx + _ey * by + Vector3.up * bz;
        }

        private Vector3 W(Vector2 b, float bz = 0f)
        {
            return W(b.x, b.y, bz);
        }

        private Vector2 ToB(Vector3 p)
        {
            float dx = p.x - _origin.x;
            float dz = p.z - _origin.z;
            float det = _ex.x * _ey.z - _ey.x * _ex.z;
            if (Mathf.Abs(det) < 0.0001f) return new Vector2(dx, dz);
            return new Vector2((dx * _ey.z - _ey.x * dz) / det, (_ex.x * dz - dx * _ex.z) / det);
        }

        private Vector3 Dir(Vector2 b)
        {
            Vector3 v = _ex * b.x + _ey * b.y;
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        private static float YawOf(Vector3 dir)
        {
            return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }

        /// <summary>İşaretçi varsa onun konumu, yoksa Blender planındaki nokta.</summary>
        private Vector3 MarkerOr(string marker, Vector2 b, float bz = 0f)
        {
            if (_hasLocation)
            {
                Transform t = _loc.Marker(marker);
                if (t != null) return t.position;
            }
            return W(b, bz);
        }

        // ------------------------------------------------------------------
        // Yedek avlu (mekân yüklenemezse)
        // ------------------------------------------------------------------

        private void BuildFallbackWorld()
        {
            Transform root = new GameObject("MW_FallbackWorld").transform;
            root.SetParent(transform, false);
            Material floor = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.74f, 0.66f), 0.1f);
            Material wall = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.84f, 0.74f), 0.08f);
            Material dark = TrainingVisualUtils.CreateMaterial(new Color(0.45f, 0.42f, 0.38f), 0.08f);

            FallbackBox(root, "Floor", 0f, 0f, -0.1f, 26f, 20f, 0.2f, floor);
            const float H = 6f;
            // Kapı boşluklu duvarlar (boşlukların ardında kapalı bir kutu: içinden geçilmez)
            FallbackBox(root, "N_A", -8.6f, 9.3f, H / 2, 7.6f, 0.6f, H, wall);
            FallbackBox(root, "N_B", 4.0f, 9.3f, H / 2, 16.0f, 0.6f, H, wall);
            FallbackBox(root, "S_A", -7.0f, -9.3f, H / 2, 10.6f, 0.6f, H, wall);
            FallbackBox(root, "S_B", 7.0f, -9.3f, H / 2, 10.6f, 0.6f, H, wall);
            FallbackBox(root, "W_A", -12.3f, -5.3f, H / 2, 0.6f, 7.4f, H, wall);
            FallbackBox(root, "W_B", -12.3f, 5.3f, H / 2, 0.6f, 7.4f, H, wall);
            FallbackBox(root, "E_A", 12.3f, -5.6f, H / 2, 0.6f, 6.9f, H, wall);
            FallbackBox(root, "E_B", 12.3f, 3.85f, H / 2, 0.6f, 10.7f, H, wall);
            foreach (string g in AllGates)
            {
                GatePlan p = Plan(g);
                Vector2 back = p.Threshold - p.Inward * 1.2f;
                bool alongX = Mathf.Abs(p.Inward.y) > 0.5f;
                FallbackBox(root, "Lintel_" + g, p.Threshold.x, p.Threshold.y, (p.Height + H) * 0.5f,
                    alongX ? p.Width : 0.6f, alongX ? 0.6f : p.Width, H - p.Height, wall);
                FallbackBox(root, "Back_" + g, back.x, back.y, H / 2, alongX ? p.Width + 1f : 0.3f, alongX ? 0.3f : p.Width + 1f, H, dark);
            }
            TrainingVisualUtils.CreatePart("FB_Fountain", PrimitiveType.Cylinder, root, W(FountainB, 0.35f), Vector3.zero,
                new Vector3(3.1f, 0.35f, 3.1f), wall, false);
        }

        private void FallbackBox(Transform root, string name, float cx, float cy, float cz, float sx, float sy, float sz, Material m)
        {
            TrainingVisualUtils.CreatePart("FB_" + name, PrimitiveType.Cube, root, W(cx, cy, cz),
                new Vector3(0f, YawOf(_ey), 0f), new Vector3(sx, sz, sy), m, false);
        }

        // ------------------------------------------------------------------
        // Işık / atmosfer
        // ------------------------------------------------------------------

        private void ConfigureAtmosphere()
        {
            Light sun = null;
            Light[] lights = FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    sun = lights[i];
                    break;
                }
            }
            if (sun == null)
            {
                GameObject sunGo = new GameObject("MW_Sun");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            // Hikâye gün saati (StoryTimeOfDay): Mabeyn'in pusulası gerçek — Blender +Y kuzey (harem), -X batı (divan).
            // Akşam güneşi divanın (batının) ardında batar; avluya uzun kızıl gölgeler.
            _tod = StoryTimeOfDay.Get(TimeOfDayStage(_req));
            StoryTimeOfDay.Apply(sun, _tod, YawOf(Dir(new Vector2(0f, 1f))));
            _sun = sun;
            RenderSettings.reflectionIntensity = 0.08f;
            if (!Evening)
            {
                if (daySkybox != null) RenderSettings.skybox = daySkybox;
            }
            else if (eveningSkybox != null)
            {
                RenderSettings.skybox = eveningSkybox;
            }
        }

        private StoryTimeOfDay.Preset _tod;

        /// <summary>
        /// Zincirdeki yer → gün saati. ctx tek başına yetmez (ch1_evening hem divana gidişte hem dönüşte kullanılır):
        ///  ch1_day: dış→lala sabah, lala→harem öğleye doğru · ch1_evening: harem→divan gün batımından hemen önce,
        ///  divan→harem alacakaranlık · ch2_evening: dış→divan ikindi sonu, divan→harem alacakaranlık · ch2_day: sabah.
        /// </summary>
        public static StoryTimeOfDay.Stage TimeOfDayStage(MabeynRoute.Request r)
        {
            switch (r.Ctx)
            {
                case MabeynRoute.Ch1Evening:
                    return r.From == MabeynRoute.Divan ? StoryTimeOfDay.Stage.Dusk : StoryTimeOfDay.Stage.PreSunset;
                case MabeynRoute.Ch2Evening:
                    return r.From == MabeynRoute.Divan ? StoryTimeOfDay.Stage.Dusk : StoryTimeOfDay.Stage.LateAfternoonLow;
                case MabeynRoute.Ch2Day:
                    return StoryTimeOfDay.Stage.Morning;
                default:
                    return r.From == MabeynRoute.Lala ? StoryTimeOfDay.Stage.Midday : StoryTimeOfDay.Stage.Morning;
            }
        }

        private void SetupCamera()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            mainCamera.nearClipPlane = 0.05f;
            mainCamera.fieldOfView = 70f;
            StoryTimeOfDay.ApplyBackground(mainCamera, _tod);
            _postFx = StoryTimeOfDay.ApplyPostFx(mainCamera, _tod);
        }

        private UnityEngine.Rendering.Volume _postFx;
        private Light _sun;

        /// <summary>
        /// KEÇE DİORAMA: avlu ve her şey mat keçe; gök (skybox yerine) gün saatine göre katmanlı keçe davul; yumuşak gölge,
        /// keçe post-process; şadırvan kenarına ve kapı kanatlarına dikiş izleri (dikişler kanatla birlikte döner).
        /// </summary>
        private void ApplyFeltLook()
        {
            bool late = _tod.Warmth >= 0.5f || _tod.BelowHorizon;
            FeltWorld.Options opt = new FeltWorld.Options
            {
                tint = late ? new Color(1f, 0.97f, 0.94f, 1f) : new Color(1f, 0.99f, 0.97f, 1f)
            };
            MabeynFelt.FeltifyScene(opt, 0.7f);

            // Taş avlu keçede biraz daha açık ve sıcak okunsun; alt yüzler (revak altı) kapkara olmasın.
            Color amb = _tod.Ambient;
            MabeynFelt.Ambient(new Color(amb.r * 1.02f, amb.g, amb.b * 0.96f, 1f), _tod.SkyBoost * 0.96f, 0.56f);
            if (RenderSettings.fog) RenderSettings.fogDensity *= 0.7f;
            FeltWorld.SoftenLights(0.52f, 0.08f);
            if (_sun != null) _sun.shadowStrength = Mathf.Min(_sun.shadowStrength, 0.52f);
            if (late) MabeynFelt.TunePostFx(_postFx, -4f, 4f, 0.3f, 0.35f, new Color(1f, 0.95f, 0.88f, 1f));
            else MabeynFelt.TunePostFx(_postFx, -6f, 3f, 0.26f, 0.25f, new Color(1f, 0.985f, 0.96f, 1f));

            Bounds area = MabeynFelt.AreaBounds(_hasLocation ? _loc.Root.transform : transform);
            MabeynFelt.BuildSkyDrum(area, _tod, mainCamera, 220f, 23, 0.8f, late ? 0.9f : 1f);

            Physics.SyncTransforms();
            Color cream = new Color(0.93f, 0.88f, 0.76f);
            if (_hasLocation)
            {
                Transform fountain = _loc.Find("Fountain");
                MabeynFelt.Stitches st = new MabeynFelt.Stitches(null);
                MabeynFelt.TopCircle(st, fountain, 0.07f, 64);
                st.Build("Kece_Dikis_Sadirvan", MabeynFelt.ThreadFor(fountain, cream));
            }
            foreach (KeyValuePair<string, GateDoor> kv in _doors)
            {
                for (int i = 0; i < kv.Value.Leaves.Count; i++) StitchLeaf(kv.Value.Leaves[i], cream);
            }
        }

        /// <summary>Kapı kanadının iki geniş yüzüne kenardan içeride çevre dikişi (kanadın altına bağlı; açılınca birlikte döner).</summary>
        private static void StitchLeaf(Transform leaf, Color fallback)
        {
            if (leaf == null) return;
            Renderer r = leaf.GetComponent<Renderer>();
            if (r == null) r = leaf.GetComponentInChildren<Renderer>();
            MeshFilter mf = r != null ? r.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return;
            Transform t = mf.transform;
            Bounds lb = mf.sharedMesh.bounds;
            Vector3 c = t.TransformPoint(lb.center);
            Vector3[] ax =
            {
                t.TransformVector(new Vector3(lb.size.x, 0f, 0f)),
                t.TransformVector(new Vector3(0f, lb.size.y, 0f)),
                t.TransformVector(new Vector3(0f, 0f, lb.size.z))
            };
            int thin = 0;
            for (int i = 1; i < 3; i++) if (ax[i].sqrMagnitude < ax[thin].sqrMagnitude) thin = i;
            Vector3 a = ax[(thin + 1) % 3], b = ax[(thin + 2) % 3];
            float wa = a.magnitude, wb = b.magnitude;
            if (wa < 0.3f || wb < 0.3f) return;
            const float inset = 0.09f;
            MabeynFelt.Stitches st = new MabeynFelt.Stitches(t);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 n = ax[thin].normalized * side;
                Vector3 face = c + ax[thin] * (0.5f * side) + n * 0.003f;
                Vector3 ha = a / wa * (wa * 0.5f - inset), hb = b / wb * (wb * 0.5f - inset);
                Vector3 p0 = face - ha - hb, p1 = face + ha - hb, p2 = face + ha + hb, p3 = face - ha + hb;
                st.Line(p0, p1, n); st.Line(p1, p2, n); st.Line(p2, p3, n); st.Line(p3, p0, n);
            }
            st.Build("Kece_Dikis_Kanat", MabeynFelt.ThreadFor(t, fallback));
        }

        private void BuildLamps()
        {
            // Gündüz fenerler sönük (ışık yok); akşama doğru yakılır (StoryTimeOfDay kandil çarpanı).
            float lampK = StoryTimeOfDay.LampFactor(_tod);
            if (lampK < 0.05f) return;
            Transform lampRoot = new GameObject("MW_Lamps").transform;
            lampRoot.SetParent(transform, false);
            List<Vector3> positions = new List<Vector3>();
            if (_hasLocation)
            {
                List<Transform> lamps = _loc.FindAllWithPrefix("MK_Lamp_");
                for (int i = 0; i < lamps.Count; i++) positions.Add(lamps[i].position);
            }
            else
            {
                Vector2[] plan =
                {
                    new Vector2(-10.5f, 7.5f), new Vector2(-4.5f, 7.5f), new Vector2(1.5f, 7.5f), new Vector2(7.5f, 7.5f),
                    new Vector2(10.5f, -7.5f), new Vector2(10.5f, -1.5f), new Vector2(10.5f, 4.5f),
                    new Vector2(-10.95f, 2.9f), new Vector2(-10.95f, -2.9f), new Vector2(-2.55f, -8.25f), new Vector2(2.55f, -8.25f)
                };
                for (int i = 0; i < plan.Length; i++) positions.Add(W(plan[i], 3.4f));
            }

            for (int i = 0; i < positions.Count; i++)
            {
                GameObject go = new GameObject("MW_Lamp_" + (i + 1).ToString("00"));
                go.transform.SetParent(lampRoot, false);
                go.transform.position = positions[i];
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.color = new Color(1f, 0.66f, 0.36f, 1f);
                l.intensity = 2.2f * lampK;
                l.range = 6.5f;
            }
        }

        // ------------------------------------------------------------------
        // Kapılar
        // ------------------------------------------------------------------

        private Material LocMaterial(string key, Color fallback, float smoothness)
        {
            Material m;
            if (_locMats.TryGetValue(key, out m)) return m;
            m = null;
            if (_hasLocation)
            {
                Renderer[] rends = _loc.Root.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length && m == null; i++)
                {
                    Material[] mats = rends[i].sharedMaterials;
                    for (int k = 0; k < mats.Length; k++)
                    {
                        if (mats[k] != null && mats[k].name.ToLowerInvariant().Contains(key))
                        {
                            m = mats[k];
                            break;
                        }
                    }
                }
            }
            if (m == null) m = TrainingVisualUtils.CreateMaterial(fallback, smoothness);
            _locMats[key] = m;
            return m;
        }

        private void BuildDoors()
        {
            Transform fbRoot = null;
            foreach (string g in AllGates)
            {
                GatePlan p = Plan(g);
                GateDoor door = new GateDoor
                {
                    Id = g,
                    Threshold = MarkerOr("Gate_" + g, p.Threshold),
                    Inward = Dir(p.Inward),
                    Spawn = MarkerOr("Spawn_" + g, p.Spawn),
                    Height = p.Height
                };
                door.Threshold.y = _groundY;
                door.Spawn.y = _groundY;

                List<Transform> leaves = _hasLocation ? _loc.FindAllWithPrefix("Door_" + g) : new List<Transform>();
                if (leaves.Count == 0)
                {
                    if (fbRoot == null)
                    {
                        fbRoot = new GameObject("MW_FallbackDoors").transform;
                        fbRoot.SetParent(transform, false);
                    }
                    leaves = BuildFallbackLeaves(g, p, fbRoot);
                }

                for (int i = 0; i < leaves.Count; i++)
                {
                    Transform leaf = leaves[i];
                    door.Leaves.Add(leaf);
                    door.BaseRot.Add(leaf.rotation);
                    // Kanat avludan uzağa (kapının ardındaki geçide) açılsın: hangi dönüş yönü merkezi dışarı taşıyor?
                    Vector3 offset = LeafCenter(leaf) - leaf.position;
                    offset.y = 0f;
                    Vector3 turned = Quaternion.AngleAxis(90f, Vector3.up) * offset;
                    door.Sign.Add(Vector3.Dot(turned, door.Inward) < 0f ? 1f : -1f);
                }
                _doors[g] = door;
            }

            _fromDoor = _doors[_req.From];
            _goalDoor = _doors[_req.To];
            BuildGateBarriers();
        }

        /// <summary>Her kapının eşiğine görünmez, yüksek bir engel (açık/aralık kanat, zıplama ya da collider aralığıyla
        /// dışarı çıkılmasın) ve kapı açılınca arkada gök/mavi yüzey yerine loş, sıva tonlu bir derinlik perdesi koyar.</summary>
        private void BuildGateBarriers()
        {
            Transform root = new GameObject("MW_GateBarriers").transform;
            root.SetParent(transform, false);
            Material dim = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.12f, 0.09f), 0.02f);
            foreach (string g in AllGates)
            {
                GatePlan p = Plan(g);
                GateDoor d = _doors[g];
                Quaternion rot = Quaternion.LookRotation(d.Inward, Vector3.up);

                GameObject barrier = new GameObject("MW_Barrier_" + g);
                barrier.transform.SetParent(root, false);
                barrier.transform.SetPositionAndRotation(d.Threshold - d.Inward * 0.3f + Vector3.up * 2.5f, rot);
                BoxCollider bc = barrier.AddComponent<BoxCollider>();
                bc.size = new Vector3(p.Width + 0.6f, 5f, 0.2f);

                if (_hasLocation)
                {
                    float depth = p.Width * 0.55f + 0.5f;
                    TrainingVisualUtils.CreatePart("MW_Backdrop_" + g, PrimitiveType.Cube, root,
                        d.Threshold - d.Inward * depth + Vector3.up * 3f, rot.eulerAngles,
                        new Vector3(p.Width + 2f, 6f, 0.1f), dim);
                }
            }
        }

        private static Vector3 LeafCenter(Transform leaf)
        {
            Renderer r = leaf.GetComponent<Renderer>();
            if (r == null) r = leaf.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : leaf.position;
        }

        /// <summary>Mekân yoksa (ya da kanatlar eksikse) basit kutu kanatlar: pivot menteşede.</summary>
        private List<Transform> BuildFallbackLeaves(string g, GatePlan p, Transform root)
        {
            Material wood = LocMaterial("wood_dark", new Color(0.30f, 0.18f, 0.10f), 0.25f);
            List<Transform> list = new List<Transform>();
            Vector2 along = new Vector2(-p.Inward.y, p.Inward.x);
            bool single = g == MabeynRoute.Lala;
            int count = single ? 1 : 2;
            float leafW = single ? p.Width - 0.06f : p.Width * 0.5f - 0.03f;
            for (int i = 0; i < count; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector2 hingeB = p.Threshold + along * (side * (p.Width * 0.5f - 0.03f));
                GameObject pivot = new GameObject("Door_" + g + (i == 0 ? "_L" : "_R"));
                pivot.transform.SetParent(root, false);
                pivot.transform.position = W(hingeB);
                Vector3 alongW = Dir(along) * -side;
                pivot.transform.rotation = Quaternion.LookRotation(alongW, Vector3.up);
                TrainingVisualUtils.CreatePart("Leaf", PrimitiveType.Cube, pivot.transform,
                    new Vector3(0f, p.Height * 0.5f, leafW * 0.5f), Vector3.zero, new Vector3(0.1f, p.Height, leafW), wood, false);
                list.Add(pivot.transform);
            }
            return list;
        }

        private void UpdateDoors(float dt)
        {
            foreach (KeyValuePair<string, GateDoor> kv in _doors)
            {
                GateDoor d = kv.Value;
                if (Mathf.Approximately(d.Angle, d.Target)) continue;
                d.Angle = Mathf.MoveTowards(d.Angle, d.Target, d.Speed * dt);
                d.Apply();
            }
        }

        private static void SwingTo(GateDoor d, float degrees, float seconds)
        {
            d.Target = degrees;
            d.Speed = Mathf.Abs(degrees - d.Angle) / Mathf.Max(0.05f, seconds);
        }

        private static void SetOpenImmediate(GateDoor d, float degrees)
        {
            d.Angle = degrees;
            d.Target = degrees;
            d.Apply();
        }

        // ------------------------------------------------------------------
        // Oyuncu, ses, hedef işareti
        // ------------------------------------------------------------------

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("MW_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = EyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = FirstPersonController.StoryJumpVelocity;

            // Kapıdan yeni girdin: kapı arkanda, avluya bakıyorsun.
            Vector3 spawn = _fromDoor.Spawn;
            spawn.y = _groundY;
            _player.Initialize(mainCamera, spawn, YawOf(_fromDoor.Inward));
            _lastPlayerPos = _player.transform.position;
            // Açılış kararması/kapı kapanması kilidi: sinematik değil, yumuşak (sol tık erken açar; IntroRoutine yine açar).
            LockPlayer(true, true);
        }

        private void SetupAudio()
        {
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;

            _stepAudio = gameObject.AddComponent<AudioSource>();
            _stepAudio.playOnAwake = false;
            _stepAudio.spatialBlend = 0f;
            _stepAudio.volume = 0.32f;

            AddLoop("MW_FountainAudio", W(FountainB, 1.0f), HaremWalkAudio.FountainLoop, Evening ? 0.4f : 0.5f, 14f);
            if (Evening)
            {
                AddLoop("MW_CricketsA", W(5.6f, -5.0f, 1.0f), HaremWalkAudio.CricketLoop, 0.45f, 22f);
                AddLoop("MW_CricketsB", W(-8.6f, 4.6f, 1.0f), HaremWalkAudio.CricketLoop, 0.35f, 22f).pitch = 1.07f;
            }
        }

        private AudioSource AddLoop(string name, Vector3 pos, AudioClip clip, float volume, float maxDist)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            AudioSource a = go.AddComponent<AudioSource>();
            a.clip = clip;
            a.loop = true;
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 1.5f;
            a.maxDistance = maxDist;
            a.volume = volume;
            a.time = Random.Range(0f, clip.length * 0.9f);
            a.Play();
            return a;
        }

        private void PlayAt(AudioClip clip, Vector3 pos, float volume, float pitch = 1f)
        {
            if (clip == null) return;
            GameObject go = new GameObject("MW_OneShot");
            go.transform.position = pos;
            AudioSource a = go.AddComponent<AudioSource>();
            a.clip = clip;
            a.spatialBlend = 0.85f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 1.5f;
            a.maxDistance = 22f;
            a.volume = volume;
            a.pitch = pitch;
            a.Play();
            Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
        }

        /// <summary>Hedef kapının önünde hafif, nabız gibi atan sıcak bir ışık; takılınca kapının üstünde dönen küçük işaret.</summary>
        private void BuildGoalMarkers()
        {
            GameObject lg = new GameObject("MW_GoalLight");
            lg.transform.SetParent(transform, false);
            lg.transform.position = _goalDoor.Threshold + _goalDoor.Inward * 1.3f + Vector3.up * Mathf.Min(2.6f, _goalDoor.Height);
            _goalLight = lg.AddComponent<Light>();
            _goalLight.type = LightType.Point;
            _goalLight.shadows = LightShadows.None;
            _goalLight.color = Color.Lerp(new Color(1f, 0.88f, 0.62f), new Color(1f, 0.70f, 0.40f), _tod.Lamps);
            _goalLight.range = 4.5f;
            _goalLight.intensity = 0f;

            Material gm = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.85f, 0.45f), 0.4f, 0f, new Color(1.4f, 1.0f, 0.4f));
            GameObject g = TrainingVisualUtils.CreatePart("MW_Guide", PrimitiveType.Cube, transform,
                Vector3.zero, new Vector3(45f, 0f, 45f), new Vector3(0.13f, 0.13f, 0.13f), gm);
            _guide = g.transform;
            _guide.gameObject.SetActive(false);
            Destroy(g);
            _guide = null;
        }

        private Vector3 GoalMarkerPos()
        {
            return _goalDoor.Threshold + _goalDoor.Inward * 0.6f + Vector3.up * (_goalDoor.Height + 0.5f);
        }

        private void UpdateGoalMarkers()
        {
            if (_goalLight != null)
            {
                float target = _finishing ? 0f : Mathf.Lerp(1.3f, 1.9f, _tod.Lamps) + Mathf.Sin(Time.time * 2.2f) * 0.35f;
                _goalLight.intensity = Mathf.MoveTowards(_goalLight.intensity, target, Time.deltaTime * 3f);
            }
        }

        // ------------------------------------------------------------------
        // Avludakiler (bağlama göre)
        // ------------------------------------------------------------------

        private HaremWalkFigure Person(string name, Vector3 pos, float height, Color cloth, Color hat,
            HaremWalkFigure.Pose pose, HaremWalkFigure.Headwear hw, Vector3 lookAt, Color? skin = null,
            FeltCharacterId felt = FeltCharacterId.Buyuk)
        {
            HaremWalkFigure f = HaremWalkFigure.Create(name, pos, height, cloth, skin ?? Skin, hat, pose, hw, transform);
            f.FacePoint(lookAt);
            AttachFelt(f, felt, pose, pos);
            return f;
        }

        // ------------------------------------------------------------------
        // Keçe karakterler (3D yer tutucuların yerine 2D rig)
        // ------------------------------------------------------------------

        private readonly Dictionary<HaremWalkFigure, FeltCharacterView> _felt = new Dictionary<HaremWalkFigure, FeltCharacterView>();

        /// <summary>Yer tutucuya keçe rig takar. Ayakta: başın üstü = figürün boyu. Oturan (sekide) yer tutucu: keçe rig'ler
        /// ayakta durduğu için sekinin önünde, zeminde ayakta duruyormuş gibi gösterilir.</summary>
        private void AttachFelt(HaremWalkFigure f, FeltCharacterId id, HaremWalkFigure.Pose pose, Vector3 pos)
        {
            if (f == null) return;
            float bottom = 0f;
            float headTop = f.Height;
            float seatH = pos.y - _groundY;   // sekide oturan: kök oturak yüksekliğinde
            if (pose == HaremWalkFigure.Pose.Seated && seatH > 0.05f)
            {
                bottom = -seatH;             // zemin hizası (kök sekinin üstünde)
                headTop = f.Height - seatH;  // ayakta boyu
            }
            FeltCharacterView view = FeltCharacters.Attach(f.transform, id, headTop, bottom);
            if (view == null) return;
            view.SetBrightness(FeltBrightness());
            _felt[f] = view;
        }

        private FeltCharacterView FeltOf(HaremWalkFigure f)
        {
            FeltCharacterView view;
            if (f != null && _felt.TryGetValue(f, out view) && view != null) return view;
            return null;
        }

        /// <summary>Işıksız sprite'lar akşam parlamasın: gün saatine göre karartma.</summary>
        private float FeltBrightness()
        {
            switch (TimeOfDayStage(_req))
            {
                case StoryTimeOfDay.Stage.Dusk: return 0.6f;
                case StoryTimeOfDay.Stage.PreSunset: return 0.8f;
                case StoryTimeOfDay.Stage.LateAfternoonLow: return 0.9f;
                default: return 1f;
            }
        }

        private void Guard(string marker, Vector2 planB, float planZ, Color cloth, Vector3 lookAt)
        {
            Vector3 pos = MarkerOr(marker, planB, planZ);
            HaremWalkFigure f = Person("MW_" + marker, pos, 1.86f, cloth, new Color(0.93f, 0.91f, 0.86f),
                HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.TallHat, lookAt, felt: FeltCharacterId.Genc);
            // teber (uzun saplı balta): figürün sağında yere dikili
            Material pole = LocMaterial("wood_dark", new Color(0.30f, 0.18f, 0.10f), 0.25f);
            Material blade = LocMaterial("iron", new Color(0.55f, 0.56f, 0.6f), 0.6f);
            GameObject teber = TrainingVisualUtils.CreatePart("Teber", PrimitiveType.Cylinder, f.transform,
                new Vector3(0.36f, 1.15f, 0.12f), Vector3.zero, new Vector3(0.04f, 1.15f, 0.04f), pole);
            GameObject teberBlade = TrainingVisualUtils.CreatePart("TeberBlade", PrimitiveType.Cube, f.transform,
                new Vector3(0.36f, 2.18f, 0.2f), Vector3.zero, new Vector3(0.03f, 0.3f, 0.18f), blade);
            // teber yere dikili bir sahne nesnesi: keçe muhafızın yanında görünür kalsın
            FeltCharacterView view = FeltOf(f);
            if (view != null)
            {
                view.KeepHostPartVisible(teber.transform);
                view.KeepHostPartVisible(teberBlade.transform);
            }
            _watchers.Add(f);
        }

        private void BuildPeople()
        {
            Vector3 fountain = W(FountainB);
            Vector3 divanFront = _doors[MabeynRoute.Divan].Threshold + _doors[MabeynRoute.Divan].Inward * 6f;
            Color guardRed = new Color(0.55f, 0.14f, 0.12f);
            Color guardBlue = new Color(0.16f, 0.22f, 0.40f);

            // Divan kapısında iki muhafız, dış kapının iç yanında iki muhafız — her bağlamda.
            Guard("Guard_01", new Vector2(-10.85f, 2.4f), 0.12f, guardRed, divanFront);
            Guard("Guard_02", new Vector2(-10.85f, -2.4f), 0.12f, guardRed, divanFront);
            Vector3 gateIn = W(0f, -2f);
            Guard("Guard_03", new Vector2(-2.3f, -8.2f), 0f, guardBlue, gateIn);
            Guard("Guard_04", new Vector2(2.3f, -8.2f), 0f, guardBlue, gateIn);
            if (_req.Ctx == MabeynRoute.Ch2Evening)
            {
                // İmparator'un adamları: divan önünde iki muhafız daha
                Guard("Guard_Imperial_01", new Vector2(-9.4f, 3.4f), 0f, new Color(0.62f, 0.50f, 0.18f), divanFront);
                Guard("Guard_Imperial_02", new Vector2(-9.4f, -3.4f), 0f, new Color(0.62f, 0.50f, 0.18f), divanFront);
            }

            // Harem ağası: harem kapısının yanında, sekisinin önünde — her bağlamda.
            Vector3 aghaPos = MarkerOr("NPC_Agha", new Vector2(-2.4f, 8.25f));
            _agha = Person("MW_Agha", aghaPos, 1.82f, new Color(0.30f, 0.40f, 0.28f), new Color(0.94f, 0.92f, 0.86f),
                HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.TallHat, fountain, new Color(0.42f, 0.28f, 0.20f));
            _watchers.Add(_agha);

            bool day = !Evening;
            // Kâtip: doğu revakından divana doğru avluyu çaprazlar (gündüz ve Chapter II akşamı).
            if (day || _req.Ctx == MabeynRoute.Ch2Evening || _req.To == MabeynRoute.Divan)
            {
                Vector3 start = MarkerOr("NPC_Katip_Start", new Vector2(10.6f, 4.6f));
                _katip = Person("MW_Katip", start, 1.7f, new Color(0.18f, 0.30f, 0.36f), new Color(0.95f, 0.94f, 0.9f),
                    HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Cap, fountain);
                Material paper = TrainingVisualUtils.CreateMaterial(new Color(0.93f, 0.89f, 0.76f), 0.05f);
                GameObject roll = TrainingVisualUtils.CreatePart("Defter", PrimitiveType.Cube, null, Vector3.zero, Vector3.zero,
                    new Vector3(0.24f, 0.05f, 0.3f), paper);
                _katip.AttachToRightHand(roll.transform, new Vector3(0f, 0.02f, 0.06f), Vector3.zero);
            }

            if (day)
            {
                // Şadırvanda testi dolduran hizmetkâr, çınarın dibinde bahçıvan, kuzey revakında oturan biri.
                _servant = Person("MW_Servant", MarkerOr("NPC_Fountain", new Vector2(2.35f, 0f)), 1.62f,
                    new Color(0.62f, 0.52f, 0.36f), new Color(0.80f, 0.74f, 0.62f), HaremWalkFigure.Pose.Standing,
                    HaremWalkFigure.Headwear.Cap, fountain);
                _gardener = Person("MW_Gardener", MarkerOr("NPC_Gardener", new Vector2(7.2f, -6.6f)), 1.66f,
                    new Color(0.36f, 0.42f, 0.26f), new Color(0.55f, 0.42f, 0.28f), HaremWalkFigure.Pose.Standing,
                    HaremWalkFigure.Headwear.Cap, W(5.6f, -5.0f));
                HaremWalkFigure sitter = Person("MW_BenchSitter", W(4.5f, 8.55f, 0.5f), 1.72f, new Color(0.40f, 0.20f, 0.30f),
                    new Color(0.95f, 0.94f, 0.9f), HaremWalkFigure.Pose.Seated, HaremWalkFigure.Headwear.Cap, W(4.5f, 0f));
                _watchers.Add(sitter);
            }
            else if (Ch2)
            {
                // Chapter II akşamı: doğu revakında sefer konuşan iki ağa
                HaremWalkFigure a = Person("MW_BenchSitter_A", W(11.55f, -4.9f, 0.5f), 1.74f, new Color(0.24f, 0.24f, 0.34f),
                    new Color(0.95f, 0.94f, 0.9f), HaremWalkFigure.Pose.Seated, HaremWalkFigure.Headwear.Cap, W(9f, -4.9f));
                HaremWalkFigure b = Person("MW_BenchSitter_B", W(11.55f, -4.0f, 0.5f), 1.7f, new Color(0.44f, 0.30f, 0.18f),
                    new Color(0.95f, 0.94f, 0.9f), HaremWalkFigure.Pose.Seated, HaremWalkFigure.Headwear.Cap, W(9f, -4.0f));
                _watchers.Add(a);
                _watchers.Add(b);
            }

            // Chapter I gündüz, Lala'dan çıkış: küçük kardeş Lala'nın kapısının önünde zıplayarak bekliyor.
            if (_req.Ctx == MabeynRoute.Ch1Day && _req.From == MabeynRoute.Lala && _req.To == MabeynRoute.Harem)
            {
                Vector3 sp = W(9.7f, -0.3f);
                _sibling = Person("MW_Sibling", sp, 1.2f, new Color(0.22f, 0.38f, 0.72f), new Color(0.78f, 0.12f, 0.12f),
                    HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Cap, _fromDoor.Spawn, new Color(0.84f, 0.66f, 0.52f),
                    FeltCharacterId.Cocuk);
                _sibGroundY = sp.y;
                _sibStand = _doors[MabeynRoute.Harem].Threshold + _doors[MabeynRoute.Harem].Inward * 1.5f
                    + new Vector3(0.9f, 0f, 0f);
                _sibStand.y = sp.y;
            }

            // Ahırdan / avdan dönüşte dış kapının yanında seyis
            if (_req.From == MabeynRoute.Dis)
            {
                _groom = Person("MW_Groom", MarkerOr("NPC_Groom", new Vector2(-5.5f, -7.0f)), 1.68f,
                    new Color(0.45f, 0.32f, 0.20f), new Color(0.50f, 0.36f, 0.22f), HaremWalkFigure.Pose.Standing,
                    HaremWalkFigure.Headwear.Cap, _fromDoor.Spawn, felt: FeltCharacterId.Genc);
                _watchers.Add(_groom);
            }
        }

        // ------------------------------------------------------------------
        // Anlar ve satırlar (kısa: bir ortam satırı + en çok bir konuşma)
        // ------------------------------------------------------------------

        private void BuildMoments()
        {
            // Kâtip yürüyüşe başladıktan birkaç saniye sonra avluyu çaprazlar.
            if (_katip != null)
            {
                bool hurry = _req.To == MabeynRoute.Divan && Evening;
                AddTimed(hurry ? 1.2f : 4f, () =>
                {
                    Vector3 mid = MarkerOr("NPC_Katip_Mid", new Vector2(-3.0f, 2.6f));
                    Vector3 end = MarkerOr("NPC_Katip_End", new Vector2(-9.6f, -3.4f));
                    _katip.WalkPath(hurry ? 2.2f : 1.25f, mid, end);
                });
            }

            string ctx = _req.Ctx;
            string to = _req.To;
            string from = _req.From;

            if (ctx == MabeynRoute.Ch1Day && to == MabeynRoute.Lala)
            {
                AddTimed(1.0f, () => _hud.ShowAmbient("(Mabeyn avlusu. Divan kapısında muhafızlar kıpırdamadan duruyor.)", 3.8f));
                AddNear(_agha, 4.2f, () => Say(SpeakerAgha + "“Şehzadem, Lala Efendi odasında bekliyor. Doğu revakı, şu kapı.”", 3.6f, _agha));
            }
            else if (ctx == MabeynRoute.Ch1Day && to == MabeynRoute.Harem)
            {
                if (_sibling != null)
                {
                    AddTimed(0.8f, () => _hud.ShowAmbient("(Lala'nın kapısının önünde kardeşin zıplayıp duruyor.)", 3.4f));
                    AddNear(_sibling, 3.6f, StartSiblingRun);
                    AddTimed(9f, StartSiblingRun);
                    AddNear(_agha, 3.8f, () => Say(SpeakerAgha + "“Şehzadelerim, cariyeleri rahatsız etmeyin ha.”", 3.2f, _agha));
                }
                else
                {
                    AddNear(_agha, 3.8f, () => Say(SpeakerAgha + "“Buyurun şehzadem.”", 2.4f, _agha));
                }
            }
            else if (ctx == MabeynRoute.Ch1Evening && to == MabeynRoute.Divan)
            {
                AddTimed(1.0f, () => _hud.ShowAmbient("(Avluda fenerler yanmış. Divan kapısının ardından alçak sesler geliyor.)", 3.8f));
                if (_katip != null)
                    AddNear(_katip, 3.4f, () => Say(SpeakerKatip + "“Acele buyurun şehzadem, İmparator hazretleri içeride!”", 3.2f, _katip));
            }
            else if (ctx == MabeynRoute.Ch1Evening && to == MabeynRoute.Harem)
            {
                AddTimed(1.0f, () => _hud.ShowAmbient("(Divanın kapısı arkanda kapandı. Avlu birden sessiz.)", 3.6f));
                AddNear(_agha, 4.0f, () => Say(SpeakerAgha + "“Hayırlı akşamlar şehzadem. Haydi, odanıza.”", 3.0f, _agha));
            }
            else if (ctx == MabeynRoute.Ch2Evening && to == MabeynRoute.Divan)
            {
                AddTimed(1.0f, () => _hud.ShowAmbient("(Avlu kalabalık: İmparator'un adamları divan kapısında bekliyor.)", 3.8f));
                if (_groom != null)
                    AddTimed(2.6f, () => Say(SpeakerGroom + "“Atları ben alırım şehzadem. Sizi divana çağırıyorlar.”", 3.4f, _groom));
            }
            else if (ctx == MabeynRoute.Ch2Evening && to == MabeynRoute.Harem)
            {
                AddTimed(1.0f, () => _hud.ShowAmbient("(Revakta sefer konuşuluyor. Şafakta yola çıkılacak.)", 3.6f));
                AddNear(_agha, 4.0f, () => Say(SpeakerAgha + "“Hayırlısıyla gidip gelsinler, şehzadem.”", 3.0f, _agha));
            }
            else
            {
                AddTimed(1.0f, () => _hud.ShowAmbient("(Mabeyn avlusu: harem ile selamlığın arası.)", 3.2f));
            }

            // Divan muhafızları yanından geçerken (divana gitmiyorsan) kısa bir uyarı
            if (to != MabeynRoute.Divan && from != MabeynRoute.Divan)
            {
                AddNearPoint(_doors[MabeynRoute.Divan].Spawn, 2.4f,
                    () => Say(SpeakerGuard + "“Divan toplantıda, şehzadem. Kimse girmez.”", 2.8f, FindFigure("MW_Guard_01")));
            }
        }

        private HaremWalkFigure FindFigure(string objName)
        {
            Transform t = transform.Find(objName);
            return t != null ? t.GetComponent<HaremWalkFigure>() : null;
        }

        private void AddTimed(float after, System.Action run)
        {
            _moments.Add(new Moment { After = after, Radius = -1f, Run = run });
        }

        private void AddNear(HaremWalkFigure who, float radius, System.Action run)
        {
            if (who == null) return;
            HaremWalkFigure w = who;
            _moments.Add(new Moment { Center = Vector2.zero, Radius = radius, After = -1f, Run = run, });
            _nearTargets[_moments.Count - 1] = w;
        }

        private void AddNearPoint(Vector3 point, float radius, System.Action run)
        {
            _moments.Add(new Moment { Center = ToB(point), Radius = radius, After = -1f, Run = run });
        }

        private readonly Dictionary<int, HaremWalkFigure> _nearTargets = new Dictionary<int, HaremWalkFigure>();

        private void UpdateMoments()
        {
            Vector3 pp = _player.transform.position;
            Vector2 pb = ToB(pp);
            for (int i = 0; i < _moments.Count; i++)
            {
                Moment m = _moments[i];
                if (m.Fired) continue;
                bool hit;
                if (m.After >= 0f)
                {
                    hit = _walkTime >= m.After;
                }
                else
                {
                    HaremWalkFigure who;
                    if (_nearTargets.TryGetValue(i, out who))
                        hit = who != null && FlatDistance(pp, who.transform.position) <= m.Radius;
                    else
                        hit = (pb - m.Center).magnitude <= m.Radius;
                }
                if (!hit) continue;
                m.Fired = true;
                m.Run();
            }
        }

        /// <summary>Yanından geçilen muhafız / ağa başını çevirir; ağa ve seyis selam verir.</summary>
        private void UpdateWatchers()
        {
            Vector3 eye = _player.transform.position + Vector3.up * EyeHeight;
            for (int i = 0; i < _watchers.Count; i++)
            {
                HaremWalkFigure f = _watchers[i];
                if (f == null) continue;
                bool near = FlatDistance(f.transform.position, eye) < 4.2f;
                f.SetLooking(near, eye);
                if (f == _agha || f == _groom) f.SetBow(near && FlatDistance(f.transform.position, eye) < 2.6f);
            }
            if (_servant != null) _servant.SetBow(Mathf.Repeat(Time.time, 7f) < 3.2f);
            if (_gardener != null) _gardener.SetBow(Mathf.Repeat(Time.time + 2f, 5f) < 2.5f);
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------

        private string Objective(out string detail)
        {
            switch (_req.To)
            {
                case MabeynRoute.Divan:
                    detail = "Avlunun batısındaki büyük taç kapı; muhafızların arasından.";
                    return "Divana git";
                case MabeynRoute.Lala:
                    detail = "Doğu revakında, fenerin altındaki ahşap kapı.";
                    return "Lala'nın odasına git";
                case MabeynRoute.Harem:
                    detail = "Kuzey revakındaki harem kapısı; harem ağası kapıda bekliyor.";
                    return _req.Ctx == MabeynRoute.Ch1Day ? "Kardeşinle hareme git" : "Hareme dön";
                default:
                    detail = "Avlunun güneyinde, iki kulenin arasındaki kapı.";
                    return "Dış kapıya git";
            }
        }

        private IEnumerator IntroRoutine()
        {
            string detail;
            ObjectiveHUD.Set(Objective(out detail), detail);
            MissionBriefing.Show(
                "Mabeyn Avlusu",
                "Harem ile selamlık arasındaki taş avlu. Her kapı tek bir yere açılır: harem, divan, Lala'nın odası ve dış kapı.",
                new[]
                {
                    "Görev panelindeki kapıya yürü (hedef kapının önü hafifçe aydınlık).",
                    "Kapının önünde, kapıya bakarak [E] ile kapıyı aç."
                },
                "WASD / Sol çubuk: yürü • Fare / Sağ çubuk: bak • Shift: koş • E / X: kapı • Tab: hub");

            // Geldiğin kapı arkanda kapanır.
            SetOpenImmediate(_fromDoor, 55f);
            _hud.FadeTo(0f, 1.0f);
            yield return new WaitForSeconds(0.3f);
            SwingTo(_fromDoor, 0f, 0.8f);
            yield return new WaitForSeconds(0.8f);
            PlayAt(HaremWalkAudio.DoorThud, _fromDoor.Center, 0.9f);
            LockPlayer(false);
            _started = true;
            ObjectiveMarker.Show(GoalMarkerPos());
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            // Ortam satırı (konuşma kuyruğu boşken): sol tık söndürür.
            if (_hud != null && !_lineRunning && _hud.AmbientVisible && DialogueInput.TryConsumeAdvance()) _hud.HideAmbient();
            if (_hud != null) _hud.Tick(dt);
            UpdateDoors(dt);
            if (_leaving) return;

            if (GameInput.ExitPressed && !MissionBriefing.IsOpen)
            {
                LeaveToHub();
                return;
            }
            UpdateGoalMarkers();
            if (!_started || _finishing) return;

            _walkTime += dt;
            if (_walkTime > stallHintSeconds && _hintsGiven == 0 || _walkTime > stallHintSeconds * 2.5f && _hintsGiven == 1)
            {
                _hintsGiven++;
                _hud.ShowAmbient("(" + MabeynRoute.GateTitle(_req.To) + ": " + DirectionWord(_goalDoor.Threshold) + ".)", 3.4f);
            }

            UpdateMoments();
            UpdateSibling();
            UpdateWatchers();
            UpdateDoorPrompt();
        }

        private const string SpeakerSibling = "<color=#8FB8F0><b>Küçük Kardeş</b></color>\n";

        private void StartSiblingRun()
        {
            if (_sibling == null || _sibState != 0) return;
            _sibState = 1;
            Say(SpeakerSibling + "“Nihayet! Ders bitmedi sandım.”", 2.6f, _sibling);
            Say(SpeakerSibling + "“Haremde saklambaç oynayalım! Cariyelerin odalarına saklanırım, beni asla bulamazsın!”", 4.6f, _sibling);
            _sibRunAt = Time.time + 5.5f;
        }

        private float _sibRunAt = -1f;

        private void UpdateSibling()
        {
            if (_sibling == null) return;
            Vector3 pp = _player.transform.position;
            Transform t = _sibling.transform;
            if (_sibState == 0)
            {
                Vector3 p = t.position;
                p.y = _sibGroundY + Mathf.Abs(Mathf.Sin(Time.time * 6f)) * 0.09f;
                t.position = p;
                _sibling.FacePoint(pp);
                return;
            }
            if (_sibState == 2)
            {
                _sibling.FacePoint(pp);
                return;
            }
            // öncü koşuyor (önce konuşma bitsin)
            // (satırlar sol tıkla geçilip kuyruk bittiyse beklemeden koşar)
            if (Time.time < _sibRunAt && _lineRunning) { _sibling.FacePoint(pp); return; }
            float dPlayer = FlatDistance(pp, t.position);
            float dGoal = FlatDistance(_sibStand, t.position);
            if (dGoal < 0.35f && !_sibling.IsWalking)
            {
                _sibState = 2;
                _sibling.StopWalking();
                return;
            }
            if (dPlayer > 6f)
            {
                if (!_sibWaitingForPlayer)
                {
                    _sibWaitingForPlayer = true;
                    _sibling.StopWalking();
                }
                _sibling.FacePoint(pp);
                if (Time.time - _sibNagTime > 7f)
                {
                    _sibNagTime = Time.time;
                    Say(SpeakerSibling + "“Hadi ağabey!”", 1.8f, _sibling);
                }
            }
            else if (_sibWaitingForPlayer ? dPlayer < 4.5f : !_sibling.IsWalking)
            {
                _sibWaitingForPlayer = false;
                Vector3 p = t.position;
                p.y = _sibGroundY;
                t.position = p;
                _sibling.WalkPath(3.1f, _sibStand);
            }
        }

        private string DirectionWord(Vector3 target)
        {
            if (mainCamera == null) return "ileride";
            Vector3 fwd = mainCamera.transform.forward;
            fwd.y = 0f;
            Vector3 to = target - _player.transform.position;
            to.y = 0f;
            int meters = Mathf.Max(1, Mathf.RoundToInt(to.magnitude));
            if (fwd.sqrMagnitude < 0.0001f || to.sqrMagnitude < 0.0001f) return meters + " m ileride";
            float a = Vector3.SignedAngle(fwd, to, Vector3.up);
            string w = Mathf.Abs(a) <= 35f ? "ileride" : (Mathf.Abs(a) >= 135f ? "arkanda" : (a > 0f ? "sağında" : "solunda"));
            return meters + " m " + w;
        }

        private bool NearDoor(GateDoor d)
        {
            Vector3 pp = _player.transform.position;
            bool near = FlatDistance(pp, d.StandPoint) < doorReach || FlatDistance(pp, d.Threshold) < 1.9f;
            if (near && mainCamera != null)
            {
                Vector3 to = d.Center - mainCamera.transform.position;
                near = Vector3.Dot(mainCamera.transform.forward, to.normalized) > 0.3f;
            }
            return near;
        }

        private void UpdateDoorPrompt()
        {
            bool near = NearDoor(_goalDoor);
            string title = MabeynRoute.GateTitle(_req.To);
            _hud.SetPrompt(near ? GameInput.Hint("[E] " + title, "[X] " + title) : null);
            if (!GameInput.InteractPressed || MissionBriefing.BlocksInput) return;
            if (near)
            {
                StartCoroutine(FinishRoutine());
                return;
            }

            // Başka bir kapıyı açmaya çalışırsan küçük bir hatırlatma (her kapı tek yere açılır; şimdi o yere gitmiyorsun).
            if (Time.time < _wrongDoorLineTime) return;
            foreach (string g in AllGates)
            {
                if (g == _req.To || !NearDoor(_doors[g])) continue;
                _wrongDoorLineTime = Time.time + 4f;
                string line;
                if (g == _req.From) line = "(Oradan yeni geldin.)";
                else if (g == MabeynRoute.Divan) line = "(Divan kapısı kapalı. Muhafızlar başını iki yana sallıyor.)";
                else if (g == MabeynRoute.Harem) line = "(Harem kapısı. Şimdi değil.)";
                else if (g == MabeynRoute.Lala) line = "(Lala'nın odası. Ders saati değil.)";
                else line = "(Dış kapı sürgülü.)";
                _hud.ShowAmbient(line, 2.8f);
                break;
            }
        }

        private void LateUpdate()
        {
            ResolvePlayerCollision();
        }

        /// <summary>Kapının önüne bir adım, kanatlar açılır, ekran kararır, sonraki sahne açılır.</summary>
        private IEnumerator FinishRoutine()
        {
            if (_finishing) yield break;
            _finishing = true;
            _hud.SetPrompt(null);
            _hud.SetCrosshairVisible(false);
            ObjectiveMarker.Hide();
            LockPlayer(true);
            ObjectiveHUD.Set(MabeynRoute.GateTitle(_req.To), "");

            PlayAt(HaremWalkAudio.DoorCreak, _goalDoor.Center, 0.9f, _req.To == MabeynRoute.Dis || _req.To == MabeynRoute.Divan ? 0.8f : 1f);

            Vector3 start = _player.transform.position;
            Vector3 stand = _goalDoor.Threshold + _goalDoor.Inward * 0.7f;
            stand.y = start.y;
            Quaternion rot0 = mainCamera != null ? mainCamera.transform.rotation : Quaternion.identity;

            float t = 0f;
            bool swung = false;
            bool faded = false;
            while (t < 1.7f)
            {
                t += Time.deltaTime;
                Vector3 pos = Vector3.Lerp(start, stand, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.4f)));
                _player.transform.position = pos;
                _lastPlayerPos = pos;
                if (mainCamera != null)
                {
                    Vector3 cam = pos + Vector3.up * EyeHeight;
                    mainCamera.transform.position = cam;
                    Quaternion look = Quaternion.LookRotation(_goalDoor.Center - _goalDoor.Inward * 1.5f - cam, Vector3.up);
                    mainCamera.transform.rotation = Quaternion.Slerp(rot0, look, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.7f)));
                }
                if (!swung && t > 0.3f)
                {
                    swung = true;
                    SwingTo(_goalDoor, 70f, 1.0f);
                }
                if (!faded && t > 1.05f)
                {
                    faded = true;
                    _hud.FadeTo(1f, 0.55f);
                }
                yield return null;
            }
            yield return new WaitForSeconds(0.25f);
            _lines.Clear();
            _hud.HideSubtitle();
            GoToNext();
        }

        private void GoToNext()
        {
            if (_leaving) return;
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            string scene = _req.NextScene;
            string id = _req.NextId;
            if (string.IsNullOrEmpty(scene))
            {
                // Portal / editörden açıldıysa: kapının tek yeri.
                switch (_req.To)
                {
                    case MabeynRoute.Harem: scene = "HaremWalk_Scene"; break;
                    case MabeynRoute.Divan: scene = "DivanCall_Scene"; break;
                    case MabeynRoute.Lala: scene = "TamburGazel_Scene"; break;
                    default:
                        // Dış kapı saray dışına (ahıra) açılır; hub'a dönülmez.
                        scene = "Stable_Scene";
                        break;
                }
                id = null;
            }
            MabeynRoute.EnterNext(scene, id);
        }

        private void LeaveToHub()
        {
            if (_leaving) return;
            _leaving = true;
            ObjectiveMarker.Hide();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MiniGameSession.ReturnToHub();
        }

        // ------------------------------------------------------------------
        // Altyazı
        // ------------------------------------------------------------------

        private void Say(string text, float seconds, HaremWalkFigure speaker)
        {
            if (_finishing) return;
            _lines.Enqueue(new Line { Text = text, Seconds = seconds, Speaker = speaker });
            if (!_lineRunning) StartCoroutine(LineRoutine());
        }

        private IEnumerator LineRoutine()
        {
            _lineRunning = true;
            bool skipped = false;
            while (_lines.Count > 0 && !_finishing)
            {
                Line l = _lines.Dequeue();
                _hud.ShowSubtitle(l.Text, l.Seconds);
                if (l.Speaker != null) l.Speaker.Talk(l.Seconds * 0.8f);
                FeltCharacterView felt = FeltOf(l.Speaker);
                if (felt != null) felt.SetTalking(true);
                float shown = 0f;
                skipped = false;
                while (shown < l.Seconds + 0.15f && !_finishing)
                {
                    // Sol tık satırı hemen geçirir (sıradaki satır onun yerini alır).
                    if (DialogueInput.TryConsumeAdvance())
                    {
                        skipped = true;
                        break;
                    }
                    if (_lines.Count > 0 && shown >= Mathf.Min(1.8f, l.Seconds)) break;
                    shown += Time.deltaTime;
                    yield return null;
                }
                if (felt != null) felt.SetTalking(false);
            }
            // Geçilen satırın ardından sırada satır yoksa altyazı kalan süresince asılı kalmasın.
            if (skipped && !_finishing) _hud.HideSubtitle();
            _lineRunning = false;
        }

        // ------------------------------------------------------------------
        // Oyuncu çarpışması ve ayak sesi (FirstPersonController duvarlarla çarpışmaz)
        // ------------------------------------------------------------------

        private void ResolvePlayerCollision()
        {
            if (_player == null) return;

            Vector3 cur = _player.transform.position;
            Vector3 move = cur - _lastPlayerPos;
            move.y = 0f;
            if (move.sqrMagnitude < 0.0000001f)
            {
                _lastPlayerPos = cur;
                return;
            }

            Vector3 pos = _lastPlayerPos;
            Vector3 remaining = move;
            for (int iter = 0; iter < 3; iter++)
            {
                float len = remaining.magnitude;
                if (len < 0.0001f) break;
                Vector3 dir = remaining / len;
                Vector3 origin = new Vector3(pos.x, _groundY + PlayerProbeHeight, pos.z);

                RaycastHit hit;
                if (Physics.SphereCast(origin, PlayerRadius, dir, out hit, len + 0.02f, ~0, QueryTriggerInteraction.Ignore))
                {
                    float travel = Mathf.Max(0f, hit.distance - 0.02f);
                    pos += dir * travel;
                    remaining -= dir * travel;
                    Vector3 n = hit.normal;
                    n.y = 0f;
                    if (n.sqrMagnitude > 0.0001f)
                    {
                        n.Normalize();
                        remaining -= Vector3.Dot(remaining, n) * n;
                    }
                }
                else
                {
                    pos += remaining;
                    remaining = Vector3.zero;
                    break;
                }
            }

            // Avlu sınırı: kapı boşluğu / collider aralığından taşma olursa Blender planındaki avlu dikdörtgenine kısıtla.
            Vector2 rb = ToB(pos);
            Vector2 cb = new Vector2(Mathf.Clamp(rb.x, -11.8f, 11.8f), Mathf.Clamp(rb.y, -8.8f, 8.8f));
            if ((cb - rb).sqrMagnitude > 0.000001f)
            {
                float y = pos.y;
                pos = W(cb);
                pos.y = y;
            }

            Vector3 resolved = new Vector3(pos.x, cur.y, pos.z);
            Vector3 delta = resolved - cur;
            if (delta.sqrMagnitude > 0.0000001f)
            {
                _player.transform.position = resolved;
                if (mainCamera != null) mainCamera.transform.position += delta;
            }

            Vector3 stepMove = resolved - _lastPlayerPos;
            stepMove.y = 0f;
            _stepAccum += stepMove.magnitude;
            float stride = GameInput.SprintHeld ? 0.95f : 0.7f;
            if (_stepAccum >= stride && !_finishing)
            {
                _stepAccum = 0f;
                if (_stepAudio != null)
                {
                    _stepAudio.pitch = Random.Range(0.88f, 1.1f);
                    _stepAudio.PlayOneShot(HaremWalkAudio.StepStone, 0.6f);
                }
            }
            _lastPlayerPos = resolved;
        }

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------

        /// <param name="soft">Yumuşak kilit (yalnızca açılıştaki kararma/yerleşme): sol tık kontrolü erken geri verir.</param>
        private void LockPlayer(bool locked, bool soft = false)
        {
            if (_player == null) return;
            _player.SetInputLocked(locked, soft);
            if (!locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
