using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.HaremWalk
{
    /// <summary>
    /// HAREM KORİDORU — YÜRÜYÜŞ (hikâye zincirinin iki geçişi; oyun değil, kısa bir yürüyüş sahnesi).
    /// Saklambaç'ın mekânı (HaremCorridor) üzerinde iki rota:
    ///  - Gündüz (ToGarden, Adaçayı'ndan sonra): annenin odası kapısı (kol B'nin doğu ucundaki Door_Exit) → koridor →
    ///    köşeden sola → avluya açılan kemer → şadırvan → avlunun doğu duvarındaki bahçe kapısı → Aşık Kemiği.
    ///  - Akşam (ToPrinceRoom, Aşık Kemiği'nden sonra): bahçe kapısı → avlu → kemer → koridor → kol A'nın kuzey ucundaki
    ///    şehzadenin odası kapısı → PrinceRoom.
    ///  - Chapter II sabahı (ToTraining): şehzadenin odası kapısı → kol A (fısıldaşan üvey kardeşler) → kemer → avlu
    ///    (şadırvanda öz kardeş) → bahçe kapısı → saray bahçesi (Aşık Kemiği, geçiş modu "knucklebones_mode"="ch2_pass")
    ///    → abinin kapısı → Okçuluk (talimhane; "story_chain"="ch2" bahçe sahnesi bırakır).
    /// Yolda oyuncuyu durdurmayan küçük anlar vardır (yanından geçince bir satır altyazı + basit animasyon).
    /// Bahçe kapısı ve şehzadenin odası kapısı mekânda yok; düz duvara çalışma zamanında kurulur (HaremWalkDoor).
    /// Mekândaki konumlar Blender koordinatlarıyla (tools/locations/HaremCorridor.py) yazılır ve üç işaretçiden
    /// çözülen çerçeveyle Unity'ye çevrilir; mekân yoksa basit bir yedek plan kurulur.
    /// </summary>
    public class HaremWalkManager : MonoBehaviour
    {
        public const string LocationName = "HaremCorridor";

        [Header("Oyuncu")]
        public float eyeHeight = 1.45f;
        public float walkSpeed = 3.0f;
        public float sprintSpeed = 5.0f;

        [Header("Akış")]
        public float doorReach = 2.1f;
        public float stallHintSeconds = 22f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;
        public Material daySkybox;
        public Material eveningSkybox;

        // ------------------------------------------------------------------
        // Rota
        // ------------------------------------------------------------------

        private HaremWalkRoute.Route _route;
        private string _targetScene;
        private string _targetId;
        private bool Evening => _route == HaremWalkRoute.Route.ToPrinceRoom || ToEntrance || FromEntrance;
        // Ch1 akşamı: bahçe kapısından girip kol A'nın güney ucundaki harem ana kapısından (Door_Entrance) Mabeyn'e çıkış.
        private bool ToEntrance => _route == HaremWalkRoute.Route.ToHaremEntrance;
        // Mabeyn'den ana kapıdan girip kol A'yı kuzeye yürüyerek şehzadenin odasına gidiş.
        private bool FromEntrance => _route == HaremWalkRoute.Route.FromEntranceToPrinceRoom;
        // Chapter II sabahı (gündüz ışığı; odadan talimhaneye). Evening false olduğu için ışık/ses gündüz dalından gelir.
        private bool Morning => _route == HaremWalkRoute.Route.ToTraining;
        // Chapter II akşamı (DivanCall'dan sonra): aynı akşam rotası, birkaç satır farklı.
        private bool _ch2Evening;
        private const string PrinceRoomModeKey = "prince_room_mode";

        private struct Leg
        {
            public string Objective;
            public string Detail;
            public string Hint;
            public Vector2 Target;      // Blender XY
            public int PassRule;        // 0 = son ayak, 1 = kol A'ya girdi, 2 = avluya girdi
        }

        private readonly List<Leg> _legs = new List<Leg>();
        private int _leg;
        private float _legTime;
        private int _hintsGiven;

        // ------------------------------------------------------------------
        // Mekân çerçevesi: Blender (x, y) -> Unity
        // ------------------------------------------------------------------

        private LoadedLocation _loc;
        private bool _hasLocation;
        private Vector3 _origin;
        private Vector3 _ex = Vector3.right;
        private Vector3 _ey = Vector3.forward;
        private float _groundY;

        // HaremCorridor.py'deki işaretçilerin Blender XY konumları (çerçeve çözümü için)
        private static readonly Vector2 SpawnB = new Vector2(0f, 1f);
        private static readonly Vector2 LaundryB = new Vector2(-4.55f, 3.5f);
        private static readonly Vector2 HamamB = new Vector2(16.5f, 30.15f);

        // Mekân planından (HaremCorridor.py) değerler
        private static readonly Vector2 FountainB = new Vector2(10.6f, 10.8f);
        private const float CourtArchY = 10.8f;      // kol A doğu duvarındaki eşiksiz kemer (avluya geçit)
        private const float CorridorBY = 25.5f;      // kol B orta çizgisi
        private const float CourtyardMaxY = 23.7f;
        private const float LegAHalf = 1.5f;

        // ------------------------------------------------------------------
        // Sahne nesneleri
        // ------------------------------------------------------------------

        private FirstPersonController _player;
        private Vector3 _lastPlayerPos;
        private const float PlayerRadius = 0.3f;
        private const float PlayerProbeHeight = 0.9f;

        private HaremWalkHud _hud;
        private HaremWalkDoor _gardenDoor;
        private HaremWalkDoor _princeDoor;
        private HaremWalkDoor _entranceDoor;
        private HaremWalkDoor _goalDoor;
        private Vector3 _goalStand;
        private Transform _guide;
        private Material _guideMat;

        private readonly Dictionary<string, Material> _locMats = new Dictionary<string, Material>();

        // Figürler ve anlar
        private HaremWalkFigure _agha;
        private HaremWalkFigure _laundryRose;
        private HaremWalkFigure _laundryTeal;
        private HaremWalkFigure _concubineMustard;
        private HaremWalkBirds _birds;

        private HaremWalkFigure _lampLighter;
        private HaremWalkLamp _lamp1;
        private HaremWalkLamp _lamp2;
        private HaremWalkFigure _goodnightConcubine;
        private HaremWalkFigure _childSibling;
        private HaremWalkFigure _childOther;
        private HaremWalkFigure _nanny;

        // Akşam: Lala oyuncunun ardından (izinden) odaya kadar yürür; PrinceRoom'da kapıda "hayırlı geceler" der.
        private HaremWalkFigure _lala;
        private readonly List<Vector3> _trail = new List<Vector3>();
        private bool _lalaFollow;

        private class Moment
        {
            public Vector2 Center;
            public float Radius;
            public bool Fired;
            public System.Func<IEnumerator> Run;
            public System.Func<Vector2, bool> Condition;
        }

        private readonly List<Moment> _moments = new List<Moment>();

        // Altyazı kuyruğu (anlar üst üste binerse sırayla gösterilir)
        private struct Line
        {
            public string Text;
            public float Seconds;
            public HaremWalkFigure Speaker;
            public int Id;
        }

        private readonly Queue<Line> _lines = new Queue<Line>();
        private bool _lineRunning;
        private int _lineSerial;          // Say'in verdiği son satır numarası
        private int _lastSkippedLine;     // sol tıkla geçilen son satırın numarası (an rutinleri bekleyişini kısaltır)

        // Ses
        private AudioSource _sfx;
        private AudioSource _stepAudio;
        private float _stepAccum;

        private bool _started;
        private float _otherDoorLineTime;
        private bool _finishing;
        private bool _leaving;

        // Konuşmacı etiketleri
        private const string SpeakerMother = "<color=#E3C9A6><b>Annen</b></color> <size=26><i>(içeriden)</i></size>\n";
        private const string SpeakerAgha = "<color=#B9D99A><b>Harem Ağası</b></color>\n";
        private const string SpeakerConcubine = "<color=#E9A0B4><b>Cariye</b></color>\n";
        private const string SpeakerSiblingFar = "<color=#F2C46B><b>Kardeşin</b></color> <size=26><i>(duvarın ardından)</i></size>\n";
        private const string SpeakerSibling = "<color=#F2C46B><b>Kardeşin</b></color> <size=26><i>(esneyerek)</i></size>\n";
        private const string SpeakerLala = "<color=#C9B6E4><b>Lala</b></color>\n";
        private const string SpeakerLamp = "<color=#F5C76B><b>Kandilci</b></color>\n";
        private const string SpeakerNanny = "<color=#E0B08F><b>Dadı</b></color>\n";

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            HaremWalkRoute.Consume(out _route, out _targetScene, out _targetId);
            // Sunum modunda bu sahne yalnızca Ch2 sabahı için açılır (diğer rotalar HaremWalkRoute.Go'da atlanır) ve
            // kısaltılmış oynanır: üvey kardeşlerin fısıltısı → kararma → Okçuluk.
            _presWhisper = Morning && HaremWalkRoute.SkipTransitions;
            // Anahtarı yalnızca okuruz; PrinceRoom açılınca kendisi okuyup siler.
            _ch2Evening = Evening && !ToEntrance && PlayerPrefs.GetString(PrinceRoomModeKey, string.Empty) == "ch2_night";

            HaremWalkFelt.BeginScene();
            LoadWorld();
            ConfigureAtmosphere();
            SetupCamera();
            BuildLamps();
            BuildDoors();
            SetupPlayer();
            SetupVault();
            SetupAudio();
            BuildGuide();
            if (Evening) BuildEveningScene();
            else if (Morning) BuildMorningScene();
            else BuildDayScene();
            BuildLegs();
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
            _hasLocation = _loc != null && _loc.Marker("PlayerSpawn") != null && _loc.Marker("Exit") != null;

            if (_hasLocation && SolveFrame())
            {
                Physics.SyncTransforms();
                return;
            }

            // Mekân yok (ya da işaretçiler eksik): belgelenen eksen dönüşümü (Blender X -> Unity X, Blender Y -> Unity Z)
            _origin = _hasLocation ? _loc.Root.transform.position : Vector3.zero;
            _ex = Vector3.right;
            _ey = Vector3.forward;
            _groundY = _origin.y;
            if (!_hasLocation) BuildFallbackWorld();
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Üç işaretçinin (MK_PlayerSpawn, MK_Room_Laundry, MK_Room_HamamAntre) Blender ve Unity konumlarından
        /// Blender XY -> Unity dönüşümünü çözer (eksen dönüşümü, ayna ve ölçek ne olursa olsun doğru kalır).
        /// </summary>
        private bool SolveFrame()
        {
            Transform s = _loc.Marker("PlayerSpawn");
            Transform l = _loc.Marker("Room_Laundry");
            Transform h = _loc.Marker("Room_HamamAntre");
            if (s == null || l == null || h == null) return false;

            Vector3 S = s.position;
            Vector3 d1 = l.position - S;
            Vector3 d2 = h.position - S;
            d1.y = 0f;
            d2.y = 0f;
            float a = LaundryB.x - SpawnB.x, b = LaundryB.y - SpawnB.y;
            float c = HamamB.x - SpawnB.x, d = HamamB.y - SpawnB.y;
            float det = a * d - b * c;
            if (Mathf.Abs(det) < 0.001f) return false;

            Vector3 ex = (d1 * d - d2 * b) / det;
            Vector3 ey = (d2 * a - d1 * c) / det;
            if (ex.magnitude < 0.3f || ex.magnitude > 3f || ey.magnitude < 0.3f || ey.magnitude > 3f) return false;

            _ex = ex;
            _ey = ey;
            _origin = S - ex * SpawnB.x - ey * SpawnB.y;
            _groundY = S.y;
            _origin.y = _groundY;
            return true;
        }

        /// <summary>Blender (x, y, z) -> Unity dünya konumu.</summary>
        private Vector3 W(float bx, float by, float bz = 0f)
        {
            return _origin + _ex * bx + _ey * by + Vector3.up * bz;
        }

        private Vector3 W(Vector2 b, float bz = 0f)
        {
            return W(b.x, b.y, bz);
        }

        /// <summary>Unity dünya konumu -> Blender XY.</summary>
        private Vector2 ToB(Vector3 p)
        {
            float dx = p.x - _origin.x;
            float dz = p.z - _origin.z;
            float det = _ex.x * _ey.z - _ey.x * _ex.z;
            if (Mathf.Abs(det) < 0.0001f) return new Vector2(dx, dz);
            return new Vector2((dx * _ey.z - _ey.x * dz) / det, (_ex.x * dz - dx * _ex.z) / det);
        }

        /// <summary>Blender XY yönü -> Unity yatay birim yön.</summary>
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

        /// <summary>
        /// Noktanın altındaki mekân yüzeyi (koridor halısı, seccade, taş yol, çimen): zeminden -5..+12 cm arasındaki en
        /// üstteki yüzey. Mobilyanın üstüne çıkarmaz. Mekân yoksa zemin.
        /// </summary>
        private float GroundAt(Vector3 p)
        {
            if (!_hasLocation) return _groundY;
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(p.x, _groundY + 0.6f, p.z), Vector3.down, 0.75f, ~0,
                QueryTriggerInteraction.Ignore);
            Transform root = _loc.Root.transform;
            float best = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null || !hits[i].collider.transform.IsChildOf(root)) continue;
                float y = hits[i].point.y;
                if (y > _groundY + 0.12f || y < _groundY - 0.05f) continue;
                if (y > best) best = y;
            }
            return float.IsNegativeInfinity(best) ? _groundY : best + 0.003f;
        }

        private Vector3 OnGround(Vector3 p)
        {
            p.y = GroundAt(p);
            return p;
        }

        /// <summary>Ayakta / diz çökmüş figürü zemine (halının üstüne) oturtur; yürürken de zemini izler.</summary>
        private HaremWalkFigure Grounded(HaremWalkFigure f)
        {
            f.transform.position = OnGround(f.transform.position);
            f.GroundSampler = GroundAt;
            return f;
        }

        /// <summary>Oturma işaretçisini minderin gerçek üst yüzüne indirir/kaldırır (±15 cm içinde), 0.5 cm boşlukla.</summary>
        private Vector3 SeatSurface(Vector3 seat)
        {
            if (!_hasLocation) return seat;
            RaycastHit[] hits = Physics.RaycastAll(seat + Vector3.up * 0.4f, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore);
            Transform root = _loc.Root.transform;
            float best = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null || !hits[i].collider.transform.IsChildOf(root)) continue;
                float y = hits[i].point.y;
                if (Mathf.Abs(y - seat.y) <= 0.15f && y > best) best = y;
            }
            if (!float.IsNegativeInfinity(best)) seat.y = best + 0.005f;
            return seat;
        }

        private void BuildFallbackWorld()
        {
            Transform root = new GameObject("HW_FallbackWorld").transform;
            root.SetParent(transform, false);
            Material floor = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.74f, 0.66f), 0.1f);
            Material grass = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.55f, 0.36f), 0.05f);
            Material wall = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.84f, 0.74f), 0.08f);

            FallbackBox(root, "Floor", 6f, 16.5f, -0.1f, 28f, 34f, 0.2f, floor);
            FallbackBox(root, "Grass", 10.65f, 11.85f, 0.005f, 17.7f, 23.7f, 0.01f, grass);
            const float H = 3.6f;
            FallbackBox(root, "LegA_W", -1.65f, 13.5f, H * 0.5f, 0.3f, 27.6f, H, wall);
            FallbackBox(root, "LegA_E1", 1.65f, 4.85f, H * 0.5f, 0.3f, 10.3f, H, wall);
            FallbackBox(root, "LegA_E2", 1.65f, 17.65f, H * 0.5f, 0.3f, 12.1f, H, wall);
            FallbackBox(root, "LegA_S", 0f, -0.15f, H * 0.5f, 3.6f, 0.3f, H, wall);
            FallbackBox(root, "LegB_N", 9f, 27.15f, H * 0.5f, 21.6f, 0.3f, H, wall);
            FallbackBox(root, "LegB_S", 10.5f, 23.85f, H * 0.5f, 18f, 0.3f, H, wall);
            FallbackBox(root, "LegB_E", 19.65f, 25.5f, H * 0.5f, 0.3f, 3.6f, H, wall);
            FallbackBox(root, "Court_E", 19.65f, 11.7f, 2f, 0.3f, 24f, 4f, wall);
            FallbackBox(root, "Court_S", 10.8f, -0.15f, 2f, 18f, 0.3f, 4f, wall);
            TrainingVisualUtils.CreatePart("Fountain", PrimitiveType.Cylinder, root, W(FountainB, 0.375f), Vector3.zero,
                new Vector3(3.4f, 0.375f, 3.4f), wall, false);
        }

        private void FallbackBox(Transform root, string name, float cx, float cy, float cz, float sx, float sy, float sz, Material m)
        {
            TrainingVisualUtils.CreatePart("FB_" + name, PrimitiveType.Cube, root, W(cx, cy, cz), Vector3.zero,
                new Vector3(sx, sz, sy), m, false);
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
                GameObject sunGo = new GameObject("HW_Sun");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            // Hikâye gün saati (StoryTimeOfDay): rota zincirdeki yeri belirler. Pusula: Blender +Y kuzey, +X doğu
            // (akşam güneşi batıdan, avlunun batı duvarının üstünden). Koridorlar çatı altında: ortam biraz kısık.
            _tod = StoryTimeOfDay.Get(TimeOfDayStage());
            StoryTimeOfDay.Apply(sun, _tod, YawOf(Dir(new Vector2(0f, 1f))));
            StoryTimeOfDay.ApplyAmbient(_tod, CorridorAmbient);
            StoryTimeOfDay.ApplyFog(_tod, 0.6f);
            if (!Evening) sun.intensity = _tod.SunIntensity * 0.8f;
            _sun = sun;
            RenderSettings.reflectionIntensity = 0.08f;

            if (_tod.Warmth < 0.6f)
            {
                if (daySkybox != null) RenderSettings.skybox = daySkybox;
            }
            else if (eveningSkybox != null)
            {
                RenderSettings.skybox = eveningSkybox;
            }
        }

        private const float CorridorAmbient = 0.85f;   // Saklambaç ile aynı
        private StoryTimeOfDay.Preset _tod;

        /// <summary>
        /// Rota → gün saati: ToTraining (Ch2) sabah · ToGarden ikindi · ToHaremEntrance altın saat (alçak, turuncu) ·
        /// FromEntranceToPrinceRoom gece başı (Ch2: gece) · ToPrinceRoom (yedek) gece başı.
        /// </summary>
        private StoryTimeOfDay.Stage TimeOfDayStage()
        {
            switch (_route)
            {
                case HaremWalkRoute.Route.ToTraining: return StoryTimeOfDay.Stage.Morning;
                case HaremWalkRoute.Route.ToHaremEntrance: return StoryTimeOfDay.Stage.GoldenLow;
                case HaremWalkRoute.Route.FromEntranceToPrinceRoom:
                    return _ch2Evening ? StoryTimeOfDay.Stage.Night : StoryTimeOfDay.Stage.EarlyNight;
                case HaremWalkRoute.Route.ToPrinceRoom: return StoryTimeOfDay.Stage.EarlyNight;
                default: return StoryTimeOfDay.Stage.Afternoon;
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
        /// KEÇE DİORAMA: koridor, avlu, figür ve sahne nesneleri mat keçe; avlunun göğü (skybox yerine) gün saatine göre
        /// katmanlı keçe davul (gece: krem keçe yıldızlar); yumuşak gölge; keçe post-process; sandık kapaklarına dikiş.
        /// Kapı kanatlarının dikişi HaremWalkDoor'da.
        /// </summary>
        private void ApplyFeltLook()
        {
            bool late = _tod.Warmth >= 0.5f || _tod.BelowHorizon;
            FeltWorld.Options opt = new FeltWorld.Options
            {
                tint = _tod.BelowHorizon ? new Color(0.97f, 0.97f, 1f, 1f)
                    : (late ? new Color(1f, 0.97f, 0.94f, 1f) : new Color(1f, 0.99f, 0.97f, 1f))
            };
            HaremWalkFelt.FeltifyScene(opt, 0.7f);

            Color amb = _tod.Ambient * CorridorAmbient;
            HaremWalkFelt.Ambient(new Color(amb.r * 1.02f, amb.g, amb.b * 0.97f, 1f), _tod.SkyBoost * 0.96f, 0.56f);
            if (RenderSettings.fog) RenderSettings.fogDensity *= 0.75f;
            FeltWorld.SoftenLights(0.52f, 0.08f);
            if (_sun != null) _sun.shadowStrength = Mathf.Min(_sun.shadowStrength, 0.52f);
            if (_tod.BelowHorizon) HaremWalkFelt.TunePostFx(_postFx, -5f, 4f, 0.32f, 0.38f, new Color(1f, 0.96f, 0.9f, 1f));
            else if (late) HaremWalkFelt.TunePostFx(_postFx, -4f, 4f, 0.3f, 0.35f, new Color(1f, 0.95f, 0.88f, 1f));
            else HaremWalkFelt.TunePostFx(_postFx, -6f, 3f, 0.26f, 0.25f, new Color(1f, 0.985f, 0.96f, 1f));

            Bounds area = HaremWalkFelt.AreaBounds(_hasLocation ? _loc.Root.transform : transform);
            HaremWalkFelt.BuildSkyDrum(area, _tod, mainCamera, 200f, 37, 0.8f, late ? 0.9f : 1f);

            if (!_hasLocation) return;
            Physics.SyncTransforms();
            Color cream = new Color(0.93f, 0.88f, 0.76f);
            string[] chests = { "Chest_Concubine_1", "Chest_Concubine_2" };
            for (int i = 0; i < chests.Length; i++)
            {
                Transform c = _loc.Find(chests[i]);
                HaremWalkFelt.Stitches st = new HaremWalkFelt.Stitches(null);
                HaremWalkFelt.TopRect(st, c, 0.045f, 0.08f);
                st.Build("Kece_Dikis_" + chests[i], HaremWalkFelt.ThreadFor(c, cream));
            }
        }

        private void BuildLamps()
        {
            Transform lampRoot = new GameObject("HW_Lamps").transform;
            lampRoot.SetParent(transform, false);
            List<Vector3> positions = new List<Vector3>();
            if (_hasLocation)
            {
                List<Transform> lamps = _loc.FindAllWithPrefix("MK_Lamp_");
                for (int i = 0; i < lamps.Count; i++) positions.Add(lamps[i].position);
            }
            else
            {
                Vector2[] corridor =
                {
                    new Vector2(0f, 3.2f), new Vector2(0f, 9.5f), new Vector2(0f, 15.5f), new Vector2(0f, 21.3f),
                    new Vector2(0f, 25.5f), new Vector2(4.6f, 25.5f), new Vector2(10.5f, 25.5f), new Vector2(16.5f, 25.5f)
                };
                for (int i = 0; i < corridor.Length; i++) positions.Add(W(corridor[i], 2.75f));
            }

            for (int i = 0; i < positions.Count; i++)
            {
                GameObject go = new GameObject("HW_Lamp_" + (i + 1).ToString("00"));
                go.transform.SetParent(lampRoot, false);
                go.transform.position = positions[i];
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                // Gündüz kısık, akşama doğru yanar (StoryTimeOfDay kandil çarpanı; Saklambaç ile aynı taban).
                l.color = Color.Lerp(new Color(1f, 0.72f, 0.42f, 1f), new Color(1f, 0.66f, 0.36f, 1f), _tod.Lamps);
                l.intensity = 2.1f * StoryTimeOfDay.LampFactor(_tod, 0.4f);
                l.range = Mathf.Lerp(6f, 6.5f, _tod.Lamps);
            }
        }

        // ------------------------------------------------------------------
        // Kapılar
        // ------------------------------------------------------------------

        /// <summary>Mekândaki malzemelerden adı eşleşeni bulur (dokulu, tutarlı görünüm); yoksa düz renk.</summary>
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

        /// <summary>
        /// Blender noktasından verilen yöne ışın atıp duvar yüzünü bulur. Bulamazsa planındaki değeri kullanır.
        /// </summary>
        private Vector3 FindWall(Vector2 fromB, float height, Vector2 dirB, float maxDist, Vector2 fallbackB, out Vector3 outward)
        {
            Vector3 dir = Dir(dirB);
            outward = -dir;
            Vector3 origin = W(fromB, height);
            RaycastHit hit;
            if (Physics.Raycast(origin, dir, out hit, maxDist, ~0, QueryTriggerInteraction.Ignore))
            {
                Vector3 n = hit.normal;
                n.y = 0f;
                if (n.sqrMagnitude > 0.01f && Vector3.Dot(n.normalized, -dir) > 0.7f) outward = n.normalized;
                Vector3 p = hit.point;
                p.y = _groundY;
                return p;
            }
            return W(fallbackB);
        }

        private void BuildDoors()
        {
            Transform root = new GameObject("HW_Doors").transform;
            root.SetParent(transform, false);
            Material wood = LocMaterial("wood_dark", new Color(0.30f, 0.18f, 0.10f), 0.25f);
            Material stone = LocMaterial("stone_light", new Color(0.86f, 0.83f, 0.75f), 0.15f);
            Material metal = LocMaterial("gold", new Color(0.78f, 0.62f, 0.30f), 0.5f);

            // Bahçe kapısı: avlunun doğu duvarı (x = 19.5), taş yolun bittiği yer (y = 10.8).
            // Işın şadırvanın üstünden (z = 3 m) atılır.
            Vector3 gOut;
            Vector3 gPoint = FindWall(new Vector2(13.5f, CourtArchY), 3.0f, new Vector2(1f, 0f), 12f,
                new Vector2(19.5f, CourtArchY), out gOut);
            Color gardenInside = Evening ? new Color(0.95f, 0.55f, 0.35f) : new Color(1.0f, 0.97f, 0.86f);
            Color gardenSpill = Evening ? new Color(1f, 0.6f, 0.4f) : new Color(1f, 0.96f, 0.85f);
            _gardenDoor = HaremWalkDoor.Create("HW_GardenDoor", gPoint, gOut, wood, stone, metal, gardenInside, gardenSpill,
                Evening ? 1.2f : 2.4f, root);

            // Şehzadenin odası: kol A'nın kuzey ucundaki düz duvar (y = 27.0), koridor köşesinin tam karşısı.
            Vector3 pOut;
            Vector3 pPoint = FindWall(new Vector2(0f, CorridorBY), 1.8f, new Vector2(0f, 1f), 5f,
                new Vector2(0f, 27.0f), out pOut);
            _princeDoor = HaremWalkDoor.Create("HW_PrinceRoomDoor", pPoint, pOut, wood, stone, metal,
                new Color(0.62f, 0.36f, 0.16f), new Color(1f, 0.66f, 0.34f), 2.0f, root);

            // Harem ana kapısı: kol A'nın güney ucundaki düz duvar (y = 0), koridora (kuzeye) bakar. Mekândaki Door_Entrance
            // kutusu duvarın içindedir; kanatlı çalışma zamanı kapısı onun önüne konur.
            Vector3 eOut;
            Vector3 ePoint = FindWall(new Vector2(0f, 3.0f), 1.8f, new Vector2(0f, -1f), 6f, new Vector2(0f, 0f), out eOut);
            _entranceDoor = HaremWalkDoor.Create("HW_EntranceDoor", ePoint, eOut, wood, stone, metal,
                new Color(0.80f, 0.70f, 0.50f), new Color(1f, 0.90f, 0.70f), 1.6f, root);

            // Her kapı tek yere açılır: bahçe kapısı → saray bahçesi, oda kapısı → PrinceRoom, ana kapı → Mabeyn.
            _goalDoor = ToEntrance ? _entranceDoor : (Evening ? _princeDoor : _gardenDoor);
            _goalStand = _goalDoor.FrontPoint(0.85f);
        }

        // ------------------------------------------------------------------
        // Oyuncu
        // ------------------------------------------------------------------

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("HW_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = FirstPersonController.StoryJumpVelocity;

            Vector3 spawn;
            Vector3 facing;
            if (FromEntrance)
            {
                // Mabeyn'den harem ana kapısından yeni girdin: kapı arkanda, kol A önünde (kuzeye).
                spawn = _entranceDoor.FrontPoint(1.05f);
                facing = _entranceDoor.transform.forward;
            }
            else if (Evening)
            {
                // Bahçe kapısından yeni girdin: kapı arkanda, avluya bakıyorsun.
                spawn = _gardenDoor.FrontPoint(1.05f);
                facing = _gardenDoor.transform.forward;
            }
            else if (Morning && _presWhisper)
            {
                // Sunum modu: kol A'da, fısıldaşan üvey kardeşlerin (batı duvarı, y 18-19) hemen kuzeyinde, güneye bakarak.
                spawn = W(0.35f, 20.6f);
                facing = Dir(new Vector2(-0.25f, -1f));
            }
            else if (Morning)
            {
                // Kendi odandan yeni çıktın: oda kapısı arkanda, kol A önünde (güneye).
                spawn = _princeDoor.FrontPoint(1.05f);
                facing = _princeDoor.transform.forward;
            }
            else
            {
                // Annenin odasından yeni çıktın: kapı (Door_Exit) arkanda, koridor önünde.
                spawn = _hasLocation ? _loc.MarkerPosition("Exit", W(18.9f, CorridorBY)) : W(18.65f, CorridorBY);
                Vector2 sb = ToB(spawn);
                spawn = W(Mathf.Min(sb.x, 18.65f), CorridorBY);
                facing = Dir(new Vector2(-1f, 0f));
            }
            spawn.y = _groundY;
            _player.Initialize(mainCamera, spawn, YawOf(facing));
            _lastPlayerPos = _player.transform.position;
            // Açılış kararması/yerleşme kilidi: sinematik değil, yumuşak (sol tık erken açar; IntroRoutine yine açar).
            LockPlayer(true, true);
        }

        private WindowVault _vault;

        private void SetupVault()
        {
            _vault = WindowVault.Setup(_loc, _player, LocationName);
            if (_vault != null) _vault.canVault = () => _started && !_finishing && !_leaving;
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

            AddLoop("HW_FountainAudio", W(FountainB, 1.0f), HaremWalkAudio.FountainLoop, Evening ? 0.4f : 0.5f, 16f);
            if (Evening)
            {
                AddLoop("HW_CricketsA", W(6.0f, 4.0f, 0.5f), HaremWalkAudio.CricketLoop, 0.55f, 24f);
                AddLoop("HW_CricketsB", W(16.0f, 18.0f, 0.5f), HaremWalkAudio.CricketLoop, 0.4f, 24f).pitch = 1.07f;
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
            GameObject go = new GameObject("HW_OneShot");
            go.transform.position = pos;
            AudioSource a = go.AddComponent<AudioSource>();
            a.clip = clip;
            a.spatialBlend = 0.85f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 1.5f;
            a.maxDistance = 20f;
            a.volume = volume;
            a.pitch = pitch;
            a.Play();
            Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
        }

        // ------------------------------------------------------------------
        // Hedef işareti
        // ------------------------------------------------------------------

        private void BuildGuide()
        {
            _guideMat = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.85f, 0.45f), 0.4f, 0f, new Color(1.4f, 1.0f, 0.4f));
            GameObject g = TrainingVisualUtils.CreatePart("HW_Guide", PrimitiveType.Cube, transform,
                Vector3.zero, new Vector3(45f, 0f, 45f), new Vector3(0.13f, 0.13f, 0.13f), _guideMat);
            _guide = g.transform;
            _guide.gameObject.SetActive(false);
        }

        private void UpdateGuide()
        {
            if (_finishing || _leaving || _legs.Count == 0)
            {
                ObjectiveMarker.Hide();
                return;
            }
            bool finalLeg = _leg >= _legs.Count - 1;
            Vector3 target = finalLeg
                ? _goalDoor.transform.position + Vector3.up * 3.05f + _goalDoor.transform.forward * 0.15f
                : W(_legs[_leg].Target, 2.1f);
            ObjectiveMarker.Show(target);
        }

        // ------------------------------------------------------------------
        // Gündüz rotası
        // ------------------------------------------------------------------

        private static readonly Color Skin = new Color(0.82f, 0.62f, 0.48f);
        // Saklambaç'taki cariyelerin renkleri (gül, petrol mavisi, hardal) — aynı kadınlar
        private static readonly Color RoseCloth = new Color(0.78f, 0.45f, 0.52f);
        private static readonly Color RoseVeil = new Color(0.93f, 0.88f, 0.78f);
        private static readonly Color TealCloth = new Color(0.22f, 0.40f, 0.50f);
        private static readonly Color TealVeil = new Color(0.12f, 0.16f, 0.22f);
        private static readonly Color MustardCloth = new Color(0.66f, 0.48f, 0.16f);
        private static readonly Color MustardVeil = new Color(0.40f, 0.14f, 0.26f);

        private void BuildDayScene()
        {
            Transform root = new GameObject("HW_DayScene").transform;
            root.SetParent(transform, false);

            // 1) Harem ağası, kol B'de iki bekleme sedirinin arasında, kuzey duvarının önünde durur;
            //    yanından geçerken döner, eğilip selam verir (yolu kesmez).
            _agha = Grounded(HaremWalkFigure.Create("HaremAgasi", W(9.3f, 26.2f), 1.8f, new Color(0.42f, 0.16f, 0.14f),
                new Color(0.55f, 0.40f, 0.30f), new Color(0.93f, 0.91f, 0.86f), HaremWalkFigure.Pose.Standing,
                HaremWalkFigure.Headwear.TallHat, root));
            _agha.FacePoint(W(9.3f, 24.0f));
            Felt(_agha, FeltCharacterId.Buyuk, 1.8f);   // harem ağası → önemsiz yetişkin
            AddMoment(new Vector2(9.3f, CorridorBY), 4.6f, AghaRoutine);

            // 2) Hardal giysili cariye kendi odasında oturur (Saklambaç'taki Concubine_3), kapısından geçerken bakar.
            if (_hasLocation && _loc.Marker("NPC_Concubine_03") != null)
            {
                Vector3 seat = SeatSurface(_loc.MarkerPosition("NPC_Concubine_03"));
                _concubineMustard = HaremWalkFigure.Create("Cariye_Hardal", seat, 1.6f, MustardCloth, Skin, MustardVeil,
                    HaremWalkFigure.Pose.Seated, HaremWalkFigure.Headwear.Veil, root);
                _concubineMustard.FacePoint(W(10.5f, 30.15f));
                // Oturan cariye: rig minder yüzeyinden (kök) oturuş baş hizasına (~boyun %75'i) ölçeklenir.
                Felt(_concubineMustard, FeltCharacterId.Cariye, _concubineMustard.Height * 0.75f);
                AddMoment(new Vector2(10.5f, 26.0f), 3.0f, MustardNodRoutine);
            }

            // 3) Avluda çamaşır seren iki cariye (gül ve petrol mavisi) — koridorun kemerlerinden görünür.
            Material wood = LocMaterial("wood_light", new Color(0.62f, 0.46f, 0.30f), 0.2f);
            Material rope = TrainingVisualUtils.CreateMaterial(new Color(0.75f, 0.70f, 0.58f), 0.1f);
            HaremWalkProps.BuildLaundryLine(OnGround(W(4.9f, 18.0f)), OnGround(W(8.9f, 18.0f)), wood, rope, root);
            _laundryRose = Grounded(HaremWalkFigure.Create("Cariye_Gul", W(6.2f, 17.35f), 1.6f, RoseCloth, Skin, RoseVeil,
                HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Veil, root));
            _laundryRose.FacePoint(W(6.2f, 19f));
            _laundryRose.SetArmRaise(0.92f, 0.85f);
            Felt(_laundryRose, FeltCharacterId.Cariye, 1.6f);   // çamaşır seren cariye (ip/çamaşırlar ayrı nesne, görünür kalır)
            _laundryTeal = Grounded(HaremWalkFigure.Create("Cariye_Petrol", W(7.95f, 16.95f), 1.6f, TealCloth, Skin, TealVeil,
                HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Veil, root));
            _laundryTeal.FacePoint(W(6.2f, 17.35f));
            _laundryTeal.Talk(4f);
            Felt(_laundryTeal, FeltCharacterId.Cariye, 1.6f);   // çamaşır seren ikinci cariye
            FeltTalk(_laundryTeal, 4f);
            // Yarıçap 7 m: kol B'den değil, kol A'nın avluya bakan kemerlerinden geçerken tetiklenir.
            AddMoment(new Vector2(6.9f, 18.0f), 7.0f, LaundryRoutine);

            // 4) Şadırvanın kenarında kumrular; yaklaşınca havalanır.
            _birds = HaremWalkBirds.Create(W(FountainB), 1.58f, 0.755f, 7, root);
            FeltBirds(_birds);   // kumrular → keçe Kuş
            AddMoment(FountainB, 4.2f, BirdsRoutine);

            // 5) Avluya girince kardeşin bahçeden seslenir (yön bildirir).
            Moment call = AddMoment(FountainB, 0f, SiblingCallRoutine);
            call.Condition = p => p.x > 2.2f && p.y < CourtyardMaxY;
        }

        private IEnumerator AghaRoutine()
        {
            _agha.SetLooking(true, _player.transform.position);
            yield return new WaitForSeconds(0.35f);
            _agha.SetBow(true);
            Say(SpeakerAgha + "“Hanım annenize geçmiş olsun, şehzadem. Bahçe kapısı açık, buyurun.”", 4.0f, _agha);
            float t = 0f;
            while (t < 14f && !_finishing)
            {
                t += Time.deltaTime;
                if (t > 1.8f) _agha.SetBow(false);
                bool near = FlatDistance(_agha.transform.position, _player.transform.position) < 6.5f;
                _agha.SetLooking(near, _player.transform.position);
                yield return null;
            }
            _agha.SetLooking(false, Vector3.zero);
        }

        private IEnumerator MustardNodRoutine()
        {
            float t = 0f;
            _concubineMustard.Nod();
            while (t < 5f)
            {
                t += Time.deltaTime;
                _concubineMustard.SetLooking(true, _player.transform.position);
                yield return null;
            }
            _concubineMustard.SetLooking(false, Vector3.zero);
        }

        private IEnumerator LaundryRoutine()
        {
            _laundryTeal.Talk(4.2f);
            FeltTalk(_laundryTeal, 4.2f);
            int line = Say(SpeakerConcubine + "“…kalfa duymasın ama, bu çarşaflar akşama kurumazsa yine bize kızacak.”", 4.2f, _laundryTeal);
            yield return WaitLine(line, 3.6f);
            _laundryRose.SetArmRaise(0.2f, 0.2f);
            _laundryRose.SetLooking(true, _player.transform.position);
            Say(SpeakerConcubine + "“Şşt! Şehzade geçiyor.”", 2.4f, _laundryRose);
            yield return new WaitForSeconds(0.5f);
            _laundryTeal.SetLooking(true, _player.transform.position);
            _laundryRose.SetBow(true);
            _laundryTeal.SetBow(true);
            yield return new WaitForSeconds(1.8f);
            _laundryRose.SetBow(false);
            _laundryTeal.SetBow(false);
            float t = 0f;
            while (t < 4f)
            {
                t += Time.deltaTime;
                _laundryRose.SetLooking(true, _player.transform.position);
                _laundryTeal.SetLooking(true, _player.transform.position);
                yield return null;
            }
            // İşlerine dönerler.
            _laundryRose.SetLooking(false, Vector3.zero);
            _laundryTeal.SetLooking(false, Vector3.zero);
            _laundryRose.SetArmRaise(0.92f, 0.85f);
            _laundryTeal.Talk(3f);
            FeltTalk(_laundryTeal, 3f);
        }

        private IEnumerator BirdsRoutine()
        {
            _birds.Scatter(_player.transform.position);
            _hud.ShowAmbient("(Şadırvanın kenarındaki kumrular pır pır havalanıyor.)", 3.0f);
            yield break;
        }

        private IEnumerator SiblingCallRoutine()
        {
            yield return new WaitForSeconds(0.6f);
            Say(SpeakerSiblingFar + "“Ağabeeey! Aşıkları dizdik, nerede kaldın?”", 3.4f, null);
        }

        // ------------------------------------------------------------------
        // Chapter II sabah rotası (şehzadenin odası → talimhane)
        // ------------------------------------------------------------------

        private const string SpeakerHalfSibling = "<color=#C9A2D8><b>Üvey kardeşin</b></color> <size=26><i>(fısıltıyla)</i></size>\n";
        private const string SpeakerHalfSiblingLoud = "<color=#C9A2D8><b>Üvey kardeşin</b></color>\n";
        private const string SpeakerLittleSibling = "<color=#F2C46B><b>Kardeşin</b></color>\n";

        private HaremWalkFigure _halfSibA;
        private HaremWalkFigure _halfSibB;
        private HaremWalkFigure _littleSibling;

        // Sunum modu (yalnızca PresentationMode açıkken): Ch2 sabahının kısaltılmış hâli.
        private bool _presWhisper;
        private float _whisperCalledAt = -1f;   // "Abin seni öldürecek…" söylendiği an
        private int _whisperLineId = int.MaxValue; // o satırın numarası (geçilirse kararma sayacı erken başlar)

        /// <summary>
        /// Sunum modu: fısıltı sahnesi kendi akışıyla oynar (arkadan gelen söz dahil); söz bittikten birkaç saniye sonra
        /// kısa kararma ve doğrudan Okçuluk (HaremWalkRoute.EnterTrainingThroughGarden sunum modunda bahçeyi atlar,
        /// "story_chain"="ch2" yazar).
        /// </summary>
        private IEnumerator PresentationWhisperRoutine()
        {
            while (_whisperCalledAt < 0f && !_leaving) yield return null;
            if (_leaving) yield break;
            // Söz (3.4 sn; sol tıkla geçilirse o an biter) + birkaç saniye (2.6 sn, geçilmez).
            while (Time.time - _whisperCalledAt < 3.4f && _lastSkippedLine < _whisperLineId && !_leaving) yield return null;
            float holdUntil = Time.time + 2.6f;
            while (Time.time < holdUntil && !_leaving) yield return null;
            if (_leaving || _finishing) yield break;

            _finishing = true;
            _hud.SetPrompt(null);
            _hud.SetCrosshairVisible(false);
            ObjectiveMarker.Hide();
            LockPlayer(true);
            _hud.HideSubtitle();
            _hud.FadeTo(1f, 0.8f);
            yield return new WaitForSeconds(1.0f);
            GoToTarget();
        }

        private void BuildMorningScene()
        {
            Transform root = new GameObject("HW_MorningScene").transform;
            root.SetParent(transform, false);

            // 1) Babanın başka cariyelerinden olma iki oğlan, kol A'nın batı duvarının dibinde fısıldaşıyor.
            //    Oyuncu yanlarından geçerken yan yan bakarlar; biri arkasından seslenir.
            _halfSibA = Grounded(HaremWalkFigure.Create("UveyKardes_1", W(-0.95f, 18.9f), 1.5f, new Color(0.46f, 0.20f, 0.34f), Skin,
                new Color(0.85f, 0.80f, 0.70f), HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Cap, root));
            _halfSibB = Grounded(HaremWalkFigure.Create("UveyKardes_2", W(-1.0f, 18.0f), 1.42f, new Color(0.22f, 0.30f, 0.46f), Skin,
                new Color(0.30f, 0.16f, 0.10f), HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Cap, root));
            _halfSibA.FacePoint(W(-1.0f, 18.0f));
            _halfSibB.FacePoint(W(-0.95f, 18.9f));
            // Babanın diğer cariyelerinden olma oğlanlar → cariye çocukları (Çocuk rig'i, kendi boylarında)
            Felt(_halfSibA, FeltCharacterId.Cocuk, 1.5f);
            Felt(_halfSibB, FeltCharacterId.Cocuk, 1.42f);
            Moment whisper = AddMoment(Vector2.zero, 0f, HalfSiblingsRoutine);
            whisper.Condition = p => Mathf.Abs(p.x) < LegAHalf && p.y < 22.5f && p.y > 14f;
            if (_presWhisper) return; // sunum modu: şadırvandaki öz kardeş ve kumrular yok (avluya gidilmez)

            // 2) Avluda, şadırvanın kenarında öz kardeşin (Saklambaç'taki kardeş, altı yıl büyümüş).
            Vector2 sibB = new Vector2(FountainB.x - 1.9f, FountainB.y - 0.9f);
            _littleSibling = Grounded(HaremWalkFigure.Create("Kardes", W(sibB), 1.3f, new Color(0.20f, 0.42f, 0.72f), Skin,
                new Color(0.62f, 0.12f, 0.14f), HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Cap, root));
            _littleSibling.FacePoint(W(FountainB));
            Felt(_littleSibling, FeltCharacterId.Cocuk, 1.3f);   // küçük kardeş (Ch2, büyümüş ama hâlâ çocuk)
            AddMoment(sibB, 4.0f, LittleSiblingRoutine);

            // 3) Şadırvanın kenarında kumrular.
            _birds = HaremWalkBirds.Create(W(FountainB), 1.58f, 0.755f, 5, root);
            FeltBirds(_birds);   // kumrular → keçe Kuş
            AddMoment(FountainB, 3.6f, BirdsRoutine);
        }

        private IEnumerator HalfSiblingsRoutine()
        {
            _halfSibA.Talk(2.6f);
            FeltTalk(_halfSibA, 2.6f);
            int line = Say(SpeakerHalfSibling + "“…babam ölünce yerine o geçecek. O zaman ilk iş…”", 3.0f, _halfSibA);
            yield return WaitLine(line, 2.2f);
            _halfSibB.SetLooking(true, _player.transform.position);
            Say(SpeakerHalfSibling + "“Şşt. Geliyor.”", 1.8f, _halfSibB);
            yield return new WaitForSeconds(0.6f);

            float t = 0f;
            bool called = false;
            while (t < 9f && !_finishing)
            {
                t += Time.deltaTime;
                Vector3 pp = _player.transform.position;
                _halfSibA.SetLooking(true, pp);
                _halfSibB.SetLooking(true, pp);
                // Yanlarından geçip birkaç adım uzaklaşınca biri arkandan seslenir.
                if (!called && (t > 4.5f || ToB(pp).y < 16.4f))
                {
                    called = true;
                    _whisperLineId = Say(SpeakerHalfSiblingLoud + "“Abin seni öldürecek, biliyor musun?”", 3.4f, _halfSibA);
                    _whisperCalledAt = Time.time;
                }
                yield return null;
            }
            _halfSibA.SetLooking(false, Vector3.zero);
            _halfSibB.SetLooking(false, Vector3.zero);
            _halfSibB.Talk(1.4f);
            FeltTalk(_halfSibB, 1.4f);
        }

        private IEnumerator LittleSiblingRoutine()
        {
            _littleSibling.SetLooking(true, _player.transform.position);
            int line = Say(SpeakerLittleSibling + "“Ağabey! Yine mi talim?”", 2.6f, _littleSibling);
            yield return WaitLine(line, 2.2f);
            Say(SpeakerLittleSibling + "“Büyük ağabey sana kızarsa bana gel. Saklambaçtaki yerim hâlâ duruyor, ikimiz de sığarız.”",
                4.6f, _littleSibling);
            float t = 0f;
            while (t < 7f && !_finishing)
            {
                t += Time.deltaTime;
                _littleSibling.SetLooking(FlatDistance(_littleSibling.transform.position, _player.transform.position) < 7f,
                    _player.transform.position);
                yield return null;
            }
            _littleSibling.SetLooking(false, Vector3.zero);
        }

        // ------------------------------------------------------------------
        // Akşam rotası
        // ------------------------------------------------------------------

        private static readonly Vector2 Lamp1B = new Vector2(-1.15f, 12.0f);
        private static readonly Vector2 Lamp2B = new Vector2(-1.15f, 19.4f);

        private void BuildEveningScene()
        {
            Transform root = new GameObject("HW_EveningScene").transform;
            root.SetParent(transform, false);
            Material brass = LocMaterial("gold", new Color(0.78f, 0.62f, 0.30f), 0.5f);

            // 0) Lala: oyuncuyla birlikte bahçe kapısından girdi, birkaç adım arkadan izler.
            // (Ch1 divan yolunda Lala önden gider: oyuncunun birkaç adım ilerisinde başlar.)
            Transform gd = (FromEntrance ? _entranceDoor : _gardenDoor).transform;
            Vector3 lalaPos = gd.position + gd.forward * (ToEntrance ? 2.4f : 0.75f) + gd.right * (ToEntrance ? 0.6f : 0.85f);
            lalaPos.y = _groundY;
            _lala = Grounded(HaremWalkFigure.Create("Lala", lalaPos, 1.75f, new Color(0.36f, 0.13f, 0.24f), Skin,
                new Color(0.93f, 0.88f, 0.76f), HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Cap, root));
            _lala.FacePoint(lalaPos + gd.forward);
            Felt(_lala, FeltCharacterId.Lala, 1.75f);   // ayakta/yürüyen Lala: bottom = 0 → otomatik tam boy LalaAyakta

            // 1) Kandilci: kol A'da ayaklı kandilleri birer birer yakar.
            _lamp1 = HaremWalkLamp.Create("HW_StandLamp_1", OnGround(W(Lamp1B)), brass, root);
            _lamp2 = HaremWalkLamp.Create("HW_StandLamp_2", OnGround(W(Lamp2B)), brass, root);
            _lampLighter = Grounded(HaremWalkFigure.Create("Kandilci", W(0.25f, Lamp1B.y), 1.7f, new Color(0.36f, 0.30f, 0.22f), Skin,
                new Color(0.75f, 0.68f, 0.55f), HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Cap, root));
            _lampLighter.FacePoint(W(Lamp1B));
            Transform taper = BuildTaper(brass);
            _lampLighter.AttachToRightHand(taper, Vector3.zero, Vector3.zero);
            Felt(_lampLighter, FeltCharacterId.Buyuk, 1.7f, 0f, taper);   // kandilci; fitilli çubuk görünür kalır
            _lampLighter.SetArmRaise(0f, 0.68f);
            // Avludan kemere yaklaşırken tetiklenir: kandilci kemerin hemen içinde, kemerden görünür.
            Moment lampMoment = AddMoment(Vector2.zero, 0f, LampLighterRoutine);
            lampMoment.Condition = p => p.x < 5.5f && p.y > 7.5f && p.y < 14f;

            // 2) Petrol mavisi cariye (Saklambaç'taki Concubine_2) kendi odasının kapısında: "Hayırlı geceler".
            _goodnightConcubine = Grounded(HaremWalkFigure.Create("Cariye_Petrol", W(-1.0f, 15.5f), 1.6f, TealCloth, Skin, TealVeil,
                HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Veil, root));
            _goodnightConcubine.FacePoint(W(1.0f, 15.5f));
            Felt(_goodnightConcubine, FeltCharacterId.Cariye, 1.6f);   // "Hayırlı geceler" diyen cariye
            AddMoment(new Vector2(-0.3f, 15.5f), 2.4f, GoodnightRoutine);

            // 3) Dua köşesinde diz çökmüş yaşlı bir kalfa (sessiz).
            // Seccadenin üstünde (seccade zeminden 3.5 cm yüksek; eskiden diz çöken bacaklar ona gömülüyordu).
            HaremWalkFigure kalfa = Grounded(HaremWalkFigure.Create("Kalfa_Dua", W(-2.55f, 21.5f), 1.5f, new Color(0.22f, 0.20f, 0.26f),
                new Color(0.76f, 0.58f, 0.46f), new Color(0.92f, 0.90f, 0.86f), HaremWalkFigure.Pose.Kneeling,
                HaremWalkFigure.Headwear.Veil, root));
            kalfa.FacePoint(W(-3.4f, 21.5f));
            kalfa.SetPraying(true);
            // Diz çökmüş yaşlı kalfa: seccadenin üstünden diz çökmüş baş hizasına (~1.1 m) ölçeklenir.
            Felt(kalfa, FeltCharacterId.Cariye, 1.1f);   // kalfa → kadın (Cariye)

            // 4) Dadı iki küçüğü çocuk odasına götürür (kol B -> çocuk odası kapısı, x = 4.5).
            _childSibling = Grounded(HaremWalkFigure.Create("Kardes", W(7.4f, 25.1f), 1.05f, new Color(0.20f, 0.42f, 0.72f), Skin,
                new Color(0.62f, 0.12f, 0.14f), HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Cap, root));
            _childOther = Grounded(HaremWalkFigure.Create("Cocuk", W(8.1f, 25.9f), 1.1f, new Color(0.28f, 0.58f, 0.40f), Skin,
                new Color(0.24f, 0.16f, 0.10f), HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Cap, root));
            _nanny = Grounded(HaremWalkFigure.Create("Dadi", W(9.0f, CorridorBY), 1.62f, new Color(0.45f, 0.18f, 0.20f), Skin,
                new Color(0.93f, 0.88f, 0.78f), HaremWalkFigure.Pose.Standing, HaremWalkFigure.Headwear.Veil, root));
            _childSibling.FacePoint(W(0f, CorridorBY));
            _childOther.FacePoint(W(0f, CorridorBY));
            _nanny.FacePoint(W(0f, CorridorBY));
            _childSibling.SetSleepy(true);
            Felt(_childSibling, FeltCharacterId.Cocuk, 1.05f);   // uykulu küçük kardeş
            Felt(_childOther, FeltCharacterId.Cocuk, 1.1f);      // cariye çocuğu
            Felt(_nanny, FeltCharacterId.Cariye, 1.62f);         // dadı → kadın (Cariye)
            Moment kids = AddMoment(Vector2.zero, 0f, ChildrenRoutine);
            kids.Condition = p => p.x < LegAHalf && p.y > 15.5f;
        }

        /// <summary>Kandilcinin elindeki uzun fitilli çubuk (ucu yanar).</summary>
        private Transform BuildTaper(Material brass)
        {
            Transform t = new GameObject("Taper").transform;
            TrainingVisualUtils.CreatePart("Stick", PrimitiveType.Cylinder, t,
                new Vector3(0f, -0.28f, 0f), Vector3.zero, new Vector3(0.025f, 0.3f, 0.025f), brass);
            Material flame = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.75f, 0.35f), 0.1f, 0f, new Color(3.2f, 1.8f, 0.6f));
            TrainingVisualUtils.CreatePart("TaperFlame", PrimitiveType.Sphere, t,
                new Vector3(0f, -0.61f, 0f), Vector3.zero, new Vector3(0.04f, 0.07f, 0.04f), flame);
            return t;
        }

        private IEnumerator LampLighterRoutine()
        {
            _lamp1.Ignite();
            PlayAt(HaremWalkAudio.StepGrass, _lamp1.FlamePosition, 0.5f, 2.2f);   // fitil tutuşması: kısa "fış"
            yield return new WaitForSeconds(0.6f);
            _lampLighter.SetArmRaise(0f, 0.15f);
            _lampLighter.SetLooking(true, _player.transform.position);
            _lampLighter.SetBow(true);
            Say(SpeakerLamp + "“Akşam-ı şerifler hayrolsun, şehzadem.”", 2.8f, _lampLighter);
            yield return new WaitForSeconds(1.5f);
            _lampLighter.SetBow(false);
            yield return new WaitForSeconds(0.6f);
            _lampLighter.SetLooking(false, Vector3.zero);
            // Bir sonraki kandile yürür (cariyenin önünden, koridorun ortasından).
            _lampLighter.WalkPath(1.25f, W(0.25f, 14.4f), W(0.25f, Lamp2B.y));
            while (_lampLighter.IsWalking) yield return null;
            _lampLighter.TurnToward(W(Lamp2B));
            yield return new WaitForSeconds(0.4f);
            _lampLighter.SetArmRaise(0f, 0.68f);
            yield return new WaitForSeconds(0.7f);
            _lamp2.Ignite();
            PlayAt(HaremWalkAudio.StepGrass, _lamp2.FlamePosition, 0.5f, 2.2f);
            yield return new WaitForSeconds(1.2f);
            _lampLighter.SetArmRaise(0f, 0.1f);
        }

        private IEnumerator GoodnightRoutine()
        {
            _goodnightConcubine.SetLooking(true, _player.transform.position);
            yield return new WaitForSeconds(0.2f);
            _goodnightConcubine.SetBow(true);
            Say(SpeakerConcubine + "“Hayırlı geceler şehzadem.”", 3.0f, _goodnightConcubine);
            yield return new WaitForSeconds(1.6f);
            _goodnightConcubine.SetBow(false);
            yield return new WaitForSeconds(0.8f);
            // Odasına döner.
            _goodnightConcubine.SetLooking(false, Vector3.zero);
            _goodnightConcubine.WalkPath(0.9f, W(-2.6f, 15.5f), W(-3.4f, 16.2f));
        }

        private IEnumerator ChildrenRoutine()
        {
            _nanny.WalkPath(1.15f, W(5.6f, 25.3f), W(5.3f, 27.4f), W(5.6f, 28.6f));
            _childSibling.WalkPath(1.15f, W(4.9f, 25.4f), W(4.6f, 27.6f), W(3.0f, 29.6f));
            _childOther.WalkPath(1.2f, W(5.2f, 25.75f), W(4.9f, 27.6f), W(4.3f, 29.7f));
            yield return new WaitForSeconds(1.4f);
            int line = Say(SpeakerSibling + (_ch2Evening
                    ? "“Ağabey… büyük ağabey sefere mi gidiyor? Döner, değil mi?”"
                    : "“Ağabey… yarın yine saklambaç oynar mıyız?”"), 3.4f, _childSibling);
            yield return WaitLine(line, 2.6f);
            _nanny.Talk(2.6f);
            FeltTalk(_nanny, 2.6f);
            Say(SpeakerNanny + "“Haydi kuzularım, doğru yatağa.”", 2.8f, _nanny);
            while (_nanny.IsWalking) yield return null;
            _nanny.TurnToward(W(3.6f, 30.2f));
            while (_childSibling.IsWalking || _childOther.IsWalking) yield return null;
            _childSibling.TurnToward(W(2.75f, 31.0f));
            _childOther.TurnToward(W(4.05f, 31.0f));
        }

        // ------------------------------------------------------------------
        // Rota ayakları (görev paneli)
        // ------------------------------------------------------------------

        private void BuildLegs()
        {
            _legs.Clear();
            Vector2 goal = ToB(_goalStand);
            if (Morning)
            {
                _legs.Add(new Leg
                {
                    Objective = "Talimhaneye git",
                    Detail = "Ağabeyin bekliyor. Koridor boyunca yürü; avlu kemeri sol yanında, şadırvanın hizasında.",
                    Hint = "(Avlu kemeri koridorun sol yanında, şadırvanın hizasında.)",
                    Target = new Vector2(0.9f, CourtArchY),
                    PassRule = 2
                });
                _legs.Add(new Leg
                {
                    Objective = "Talimhaneye git",
                    Detail = "Bahçeden geç; talimhane abinin kapısının ardında. Önce şadırvanın ötesindeki bahçe kapısından çık.",
                    Hint = "(Bahçe kapısı avlunun öbür ucunda, şadırvanın ardında.)",
                    Target = goal,
                    PassRule = 0
                });
            }
            else if (!Evening)
            {
                _legs.Add(new Leg
                {
                    Objective = "Bahçeye çık",
                    Detail = "Kardeşlerin bahçede bekliyor. Koridor boyunca yürü, köşeden sola dön.",
                    Hint = "(Koridorun sonundan sola dön.)",
                    Target = new Vector2(0.2f, CorridorBY),
                    PassRule = 1
                });
                _legs.Add(new Leg
                {
                    Objective = "Avluya geç",
                    Detail = "Avluya açılan kemer koridorun sol yanında, şadırvanın hizasında.",
                    Hint = "(Avlu kemeri, koridorun şadırvana bakan yanında.)",
                    Target = new Vector2(0.9f, CourtArchY),
                    PassRule = 2
                });
                _legs.Add(new Leg
                {
                    Objective = "Bahçe kapısına git",
                    Detail = "Şadırvanın ardındaki kapı saray bahçesine açılıyor.",
                    Hint = "(Bahçe kapısı avlunun öbür ucunda, şadırvanın ardında.)",
                    Target = goal,
                    PassRule = 0
                });
            }
            else if (ToEntrance)
            {
                _legs.Add(new Leg
                {
                    Objective = "Divana git",
                    Detail = "Lala'yı izle: avludan geç, karşıdaki kemerden koridora gir.",
                    Hint = "(Avlunun karşısındaki kemer koridora açılıyor.)",
                    Target = new Vector2(1.2f, CourtArchY),
                    PassRule = 1
                });
                _legs.Add(new Leg
                {
                    Objective = "Divana git",
                    Detail = "Koridoru güneye yürü; harem kapısı en uçta. Oradan Mabeyn'e, divana geçilir.",
                    Hint = "(Harem kapısı koridorun güney ucunda.)",
                    Target = goal,
                    PassRule = 0
                });
            }
            else if (FromEntrance)
            {
                _legs.Add(new Leg
                {
                    Objective = "Uyku vakti — odana git",
                    Detail = "Koridoru kuzeye yürü. Odan, koridorun sonundaki kapı.",
                    Hint = "(Odan koridorun kuzey ucundaki kapı.)",
                    Target = goal,
                    PassRule = 0
                });
            }
            else
            {
                _legs.Add(new Leg
                {
                    Objective = "Uyku vakti — odana git",
                    Detail = "Avludan geç; karşıdaki kemerden koridora gir.",
                    Hint = "(Avlunun karşısındaki kemer koridora açılıyor.)",
                    Target = new Vector2(1.2f, CourtArchY),
                    PassRule = 1
                });
                _legs.Add(new Leg
                {
                    Objective = "Uyku vakti — odana git",
                    Detail = "Kemerden girince sağa dön. Odan, koridorun sonundaki kapı.",
                    Hint = "(Odan koridorun sonundaki kapı.)",
                    Target = goal,
                    PassRule = 0
                });
            }
            _leg = 0;
            _legTime = 0f;
        }

        private void ShowLegObjective()
        {
            if (_leg < 0 || _leg >= _legs.Count) return;
            ObjectiveHUD.Set(_legs[_leg].Objective, _legs[_leg].Detail);
        }

        private bool LegPassed(Leg leg, Vector2 p)
        {
            switch (leg.PassRule)
            {
                case 1: return Mathf.Abs(p.x) < LegAHalf && p.y < CorridorBY - 0.6f && p.y > -0.2f;
                case 2: return p.x > 1.9f && p.y < CourtyardMaxY;
                default: return false;
            }
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------

        private IEnumerator IntroRoutine()
        {
            if (_presWhisper)
            {
                // Sunum modu: kapı yok, görev satırı yok; kararmadan açılınca fısıltı hemen başlar.
                ObjectiveHUD.Hide();
                _hud.FadeTo(0f, 0.8f);
                yield return new WaitForSeconds(0.5f);
                LockPlayer(false);
                _started = true;
                StartCoroutine(PresentationWhisperRoutine());
                yield break;
            }

            ShowLegObjective();

            if (Evening)
            {
                // Giriş kapısı (bahçe kapısı ya da harem ana kapısı) arkanda kapanır.
                HaremWalkDoor behind = FromEntrance ? _entranceDoor : _gardenDoor;
                behind.SetOpenImmediate(40f);
                _hud.FadeTo(0f, 1.1f);
                yield return new WaitForSeconds(0.35f);
                behind.SwingTo(0f, 0.8f);
                yield return new WaitForSeconds(0.8f);
                PlayAt(HaremWalkAudio.DoorThud, behind.Center, 0.9f);
                LockPlayer(false);
                _started = true;
                yield return new WaitForSeconds(0.4f);
                if (!ToEntrance) _lalaFollow = true;
                if (_sfx != null) _sfx.PlayOneShot(HaremWalkAudio.DistantCall, 0.7f);
                _hud.ShowAmbient("(Uzaktan yatsı ezanı yükseliyor.)", 4.5f);
                yield return new WaitForSeconds(0.9f);
                if (ToEntrance)
                {
                    // Lala önden gider (avlu → kemer → kol A → harem kapısı); oyuncu izler.
                    Say(SpeakerLala + "“Çabuk şehzadem, hünkâr bekletilmez.”", 3.2f, _lala);
                    _lala.WalkPath(3.3f, OnGround(W(16.8f, 8.3f)), OnGround(W(6.5f, 8.3f)), OnGround(W(3.2f, CourtArchY)),
                        OnGround(W(0.2f, 9.8f)), OnGround(W(0.2f, 2.4f)), OnGround(W(-0.75f, 1.6f)));
                    yield break;
                }
                Say(SpeakerLala + (_ch2Evening
                        ? "“Haydi şehzadem. Baban da ağabeyin de şafakta yola çıkacak; sen de erken yat.”"
                        : "“Haydi şehzadem, odana kadar ben de geliyorum. Oyalanmak yok.”"), 3.4f, _lala);
            }
            else if (Morning)
            {
                // Kendi odanın kapısı arkanda kapanır.
                PlayAt(HaremWalkAudio.DoorThud, _princeDoor.Center, 0.9f);
                _hud.FadeTo(0f, 1.0f);
                yield return new WaitForSeconds(0.7f);
                LockPlayer(false);
                _started = true;
                yield return new WaitForSeconds(0.6f);
                _hud.ShowAmbient("(Uzaktan, talimhaneden tahta kılıç takırtısı geliyor.)", 3.6f);
            }
            else
            {
                // Annenin odasının kapısı arkanda kapanır.
                Transform door = _hasLocation ? _loc.Find("Door_Exit") : null;
                Vector3 doorPos = door != null ? door.position : W(19.8f, CorridorBY, 1.5f);
                PlayAt(HaremWalkAudio.DoorThud, doorPos, 0.9f);
                _hud.FadeTo(0f, 1.0f);
                yield return new WaitForSeconds(0.7f);
                LockPlayer(false);
                _started = true;
                yield return new WaitForSeconds(0.3f);
                Say(SpeakerMother + "“Koşma, aslanım… Düşersin.”", 3.0f, null);
            }
        }

        private void Update()
        {
            // Ortam satırı (konuşma kuyruğu boşken): sol tık söndürür.
            if (_hud != null && !_lineRunning && _hud.AmbientVisible && DialogueInput.TryConsumeAdvance()) _hud.HideAmbient();
            if (_hud != null) _hud.Tick(Time.deltaTime);
            if (_leaving) return;

            if (GameInput.ExitPressed)
            {
                LeaveToHub();
                return;
            }
            if (!_started || _finishing) return;

            float dt = Time.deltaTime;
            Vector2 p = ToB(_player.transform.position);

            if (_presWhisper)
            {
                // Sunum modu: yalnızca fısıltı anı; rota ayakları, hedef işareti ve kapı istemi yok.
                for (int i = 0; i < _moments.Count; i++)
                {
                    Moment m = _moments[i];
                    if (m.Fired || m.Condition == null || !m.Condition(p)) continue;
                    m.Fired = true;
                    StartCoroutine(m.Run());
                }
                return;
            }

            // Rota ayakları
            _legTime += dt;
            if (_leg < _legs.Count - 1 && LegPassed(_legs[_leg], p))
            {
                _leg++;
                _legTime = 0f;
                _hintsGiven = 0;
                ShowLegObjective();
            }
            if (_legTime > stallHintSeconds && _hintsGiven == 0 || _legTime > stallHintSeconds * 2.5f && _hintsGiven == 1)
            {
                _hintsGiven++;
                _hud.ShowAmbient(_legs[_leg].Hint, 3.6f);
            }

            // Anlar
            for (int i = 0; i < _moments.Count; i++)
            {
                Moment m = _moments[i];
                if (m.Fired) continue;
                bool hit = m.Condition != null ? m.Condition(p) : (p - m.Center).magnitude <= m.Radius;
                if (!hit) continue;
                m.Fired = true;
                StartCoroutine(m.Run());
            }

            UpdateGuide();
            UpdateDoorPrompt();
        }

        /// <summary>Lala oyuncunun yürüdüğü yoldan (iz noktaları) gelir: duvarlardan geçmez, 2 m geride kalır.</summary>
        private void UpdateLalaFollow()
        {
            if (!_lalaFollow || _lala == null || _player == null) return;
            Vector3 pp = _player.transform.position;
            if (_trail.Count == 0 || FlatDistance(_trail[_trail.Count - 1], pp) > 0.5f) _trail.Add(pp);

            Vector3 lp = _lala.transform.position;
            while (_trail.Count > 1 && FlatDistance(lp, _trail[0]) < 0.35f) _trail.RemoveAt(0);
            float dist = FlatDistance(lp, pp);
            if (dist > 2.0f && _trail.Count > 0 && !_finishing)
            {
                float speed = dist > 4.5f ? 4.4f : (dist > 2.8f ? 3.1f : 1.7f);
                _lala.WalkPath(speed, _trail[0]);
                _lala.SetLooking(false, pp);
            }
            else
            {
                _lala.StopWalking();
                _lala.SetLooking(true, pp);
            }
        }

        private void UpdateDoorPrompt()
        {
            Vector3 pp = _player.transform.position;
            bool near = FlatDistance(pp, _goalStand) < doorReach;
            if (near && mainCamera != null)
            {
                Vector3 to = _goalDoor.Center - mainCamera.transform.position;
                near = Vector3.Dot(mainCamera.transform.forward, to.normalized) > 0.3f;
            }
            // Her kapı tek yere açılır; istem nereye gittiğini söyler.
            string label = ToEntrance ? "Harem kapısı" : (Evening ? "Odana gir" : "Bahçe kapısı");
            string prompt = near ? GameInput.Hint("[E] " + label, "[X] " + label) : null;
            if (prompt == null && _vault != null && _vault.CanVaultNow) prompt = "[Space] Pencereden atla";
            _hud.SetPrompt(prompt);
            if (near && GameInput.InteractPressed && !MissionBriefing.BlocksInput)
            {
                StartCoroutine(FinishRoutine());
                return;
            }

            // Gündüz kendi odanın kapısının önünden geçersin: açmaya çalışırsan küçük bir hatırlatma.
            if (!Evening && GameInput.InteractPressed && Time.time > _otherDoorLineTime
                && FlatDistance(pp, _princeDoor.FrontPoint(0.85f)) < doorReach)
            {
                _otherDoorLineTime = Time.time + 5f;
                _hud.ShowAmbient(Morning
                    ? "(Geri dönmenin sırası değil; ağabeyin talimhanede bekliyor.)"
                    : "(Senin odan. Şimdi değil; kardeşlerin bahçede bekliyor.)", 3.0f);
            }
        }

        private void LateUpdate()
        {
            ResolvePlayerCollision();
            UpdateLalaFollow();
            UpdateFeltTalking();
            UpdateFeltBirds();
        }

        /// <summary>Kapı açılır, içeriden ışık vurur, bir adım atılır, ekran kısa sürede kararır ve hedef sahne açılır.</summary>
        private IEnumerator FinishRoutine()
        {
            if (_finishing) yield break;
            _finishing = true;
            _hud.SetPrompt(null);
            _hud.SetCrosshairVisible(false);
            ObjectiveMarker.Hide();
            LockPlayer(true);
            ObjectiveHUD.Set(ToEntrance ? "Harem kapısından çıkıyorsun" : (Evening ? "Odana giriyorsun" : "Bahçeye çıkıyorsun"), "");

            PlayAt(HaremWalkAudio.DoorCreak, _goalDoor.Center, 0.9f);

            // Kapıyı çekerken kanadın süpürmediği yana (menteşenin karşısına) bir adım, sonra açılan aralığa.
            // Kilitliyken FirstPersonController kamerayı güncellemez; kamerayı burada sürüyoruz.
            Transform door = _goalDoor.transform;
            Vector3 fwd = door.forward;
            fwd.y = 0f;
            fwd.Normalize();
            Vector3 right = door.right;
            right.y = 0f;
            right.Normalize();
            Vector3 start = _player.transform.position;
            Vector3 p1 = door.position + right * 0.45f + fwd * 1.25f;
            Vector3 p2 = door.position + right * 0.12f + fwd * 0.3f;
            p1.y = start.y;
            p2.y = start.y;
            Quaternion rot0 = mainCamera != null ? mainCamera.transform.rotation : Quaternion.identity;

            float t = 0f;
            bool swung = false;
            bool faded = false;
            while (t < 1.6f)
            {
                t += Time.deltaTime;
                Vector3 pos = t < 0.9f
                    ? Vector3.Lerp(start, p1, Mathf.SmoothStep(0f, 1f, t / 0.9f))
                    : Vector3.Lerp(p1, p2, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.9f) / 0.7f)));
                _player.transform.position = pos;
                _lastPlayerPos = pos;
                if (mainCamera != null)
                {
                    Vector3 cam = pos + Vector3.up * eyeHeight;
                    mainCamera.transform.position = cam;
                    Quaternion look = Quaternion.LookRotation(_goalDoor.Center + Vector3.up * 0.1f - cam, Vector3.up);
                    mainCamera.transform.rotation = Quaternion.Slerp(rot0, look, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.7f)));
                }
                if (!swung && t > 0.3f)
                {
                    swung = true;
                    _goalDoor.SwingTo(72f, 0.95f);
                }
                if (!faded && t > 1.0f)
                {
                    faded = true;
                    _hud.FadeTo(1f, 0.55f);
                }
                yield return null;
            }
            yield return new WaitForSeconds(0.25f);
            _lines.Clear();
            _hud.HideSubtitle();
            GoToTarget();
        }

        private void GoToTarget()
        {
            if (_leaving) return;
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (Morning)
            {
                // Talimhane bahçenin ardında: önce saray bahçesi (Aşık Kemiği mekânı, geçiş modu), oradan abinin
                // kapısıyla Okçuluk. "story_chain"="ch2" bahçe sahnesi Okçuluk'u açarken bırakılır.
                HaremWalkRoute.EnterTrainingThroughGarden(_targetScene, _targetId);
                return;
            }
            if (ToEntrance)
            {
                // Harem ana kapısı yalnızca Mabeyn'e açılır (harem → divan). divan_mode'u Aşık Kemiği bırakmıştır.
                HaremWalkRoute.EnterMabeyn("harem", "divan", _targetScene, _targetId, "ch1_evening");
                return;
            }
            // Hikâye hiçbir durumda hub'a düşmez (hedef Build Settings'te yoksa yalnızca hata yazılır).
            HaremWalkRoute.EnterDirect(_targetScene, _targetId);
        }

        private void LeaveToHub()
        {
            if (_leaving) return;
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MiniGameSession.ReturnToHub();
        }

        // ------------------------------------------------------------------
        // Altyazı
        // ------------------------------------------------------------------

        // ------------------------------------------------------------------
        // Keçe karakterler (3D yer tutucu figürlerin yerine görünen 2D rig'ler)
        // ------------------------------------------------------------------

        private readonly Dictionary<HaremWalkFigure, FeltCharacterView> _feltViews = new Dictionary<HaremWalkFigure, FeltCharacterView>();
        private readonly Dictionary<FeltCharacterView, float> _feltTalkUntil = new Dictionary<FeltCharacterView, float>();

        /// <summary>Figüre keçe rig takar; rotanın gün saatine göre karartır (akşam/gece loş).</summary>
        private FeltCharacterView Felt(HaremWalkFigure f, FeltCharacterId id, float headTop, float bottom = 0f, params Transform[] keepVisible)
        {
            if (f == null) return null;
            FeltCharacterView v = FeltCharacters.Attach(f.transform, id, headTop, bottom, true, keepVisible);
            if (v == null) return null;
            v.SetBrightness(FeltBrightness());
            _feltViews[f] = v;
            return v;
        }

        /// <summary>Işıksız sprite'lar gece parlamasın: gün saatine göre parlaklık.</summary>
        private float FeltBrightness()
        {
            switch (TimeOfDayStage())
            {
                case StoryTimeOfDay.Stage.GoldenLow: return 0.85f;
                case StoryTimeOfDay.Stage.EarlyNight: return 0.65f;
                case StoryTimeOfDay.Stage.Night: return 0.55f;
                default: return 1f;
            }
        }

        // Kumrular: her kuşun köküne (Bird_i) keçe Kuş takılır; uçuş HaremWalkBirds'ün kök hareketiyle sürer.
        private readonly List<FeltCharacterView> _feltBirds = new List<FeltCharacterView>();
        private readonly List<float> _feltBirdPeck = new List<float>();
        private bool _feltBirdsFlying;

        private void FeltBirds(HaremWalkBirds flock)
        {
            if (flock == null) return;
            foreach (Transform b in flock.transform)
            {
                if (!b.name.StartsWith("Bird_")) continue;
                FeltCharacterView v = FeltCharacters.AttachAnimal(b, FeltCharacterId.Kus, 0.22f);
                if (v == null) continue;
                v.autoWalk = false;
                v.SetBrightness(FeltBrightness());
                _feltBirds.Add(v);
                _feltBirdPeck.Add(Time.time + Random.Range(0.3f, 2.5f));
            }
        }

        private void UpdateFeltBirds()
        {
            if (_feltBirds.Count == 0) return;
            if (_birds != null && _birds.Scattered)
            {
                if (_feltBirdsFlying) return;
                _feltBirdsFlying = true;
                foreach (FeltCharacterView v in _feltBirds)
                {
                    if (v == null) continue;
                    v.ClearForced();
                    v.SetAnimalBase(FeltAnimalMode.None);   // uçarken dik dursun; hareketi kök verir
                }
                return;
            }
            // Yerde: ara ara başını eğip gagalar (3D kumruların gagalamasının yerine).
            for (int i = 0; i < _feltBirds.Count; i++)
            {
                if (_feltBirds[i] == null || Time.time < _feltBirdPeck[i]) continue;
                _feltBirds[i].PlayAnimal(FeltAnimalMode.Eat, Random.Range(0.4f, 0.9f));
                _feltBirdPeck[i] = Time.time + Random.Range(1.4f, 3.2f);
            }
        }

        /// <summary>Figürün keçe rig'i verilen süre boyunca konuşma jestleri yapar.</summary>
        private void FeltTalk(HaremWalkFigure f, float seconds)
        {
            FeltCharacterView v;
            if (f != null && _feltViews.TryGetValue(f, out v) && v != null) _feltTalkUntil[v] = Time.time + seconds;
        }

        private void UpdateFeltTalking()
        {
            foreach (KeyValuePair<FeltCharacterView, float> kv in _feltTalkUntil)
            {
                if (kv.Key != null) kv.Key.SetTalking(Time.time < kv.Value);
            }
        }

        /// <summary>Satırı kuyruğa ekler; satır numarasını döner (bitişte -1).</summary>
        private int Say(string text, float seconds, HaremWalkFigure speaker)
        {
            if (_finishing) return -1;
            int id = ++_lineSerial;
            _lines.Enqueue(new Line { Text = text, Seconds = seconds, Speaker = speaker, Id = id });
            if (!_lineRunning) StartCoroutine(LineRoutine());
            return id;
        }

        /// <summary>
        /// An rutinlerinde bir satırın ardından gelen bekleyiş: en çok <paramref name="seconds"/> sürer; satır sol tıkla
        /// geçilirse hemen biter (tık LineRoutine'de tüketilir, burada yalnızca sonucu okunur).
        /// </summary>
        private IEnumerator WaitLine(int lineId, float seconds)
        {
            float t = 0f;
            while (t < seconds && _lastSkippedLine < lineId)
            {
                t += Time.deltaTime;
                yield return null;
            }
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
                FeltTalk(l.Speaker, l.Seconds * 0.8f);
                // Yanından geçilen yeni bir an varsa satır en az 1.8 sn gösterildikten sonra ona yer açar:
                // altyazılar yürüyüşün gerisinde kalmaz. Sol tık satırı hemen geçirir.
                float shown = 0f;
                skipped = false;
                while (shown < l.Seconds + 0.15f && !_finishing)
                {
                    if (DialogueInput.TryConsumeAdvance())
                    {
                        skipped = true;
                        _lastSkippedLine = Mathf.Max(_lastSkippedLine, l.Id);
                        FeltTalk(l.Speaker, 0f);   // satır geçildi: keçe konuşma jesti de biter
                        break;
                    }
                    if (_lines.Count > 0 && shown >= Mathf.Min(1.8f, l.Seconds)) break;
                    shown += Time.deltaTime;
                    yield return null;
                }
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
            if (WindowVault.IsVaulting)
            {
                _lastPlayerPos = _player.transform.position;
                return;
            }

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
                Vector3 origin = new Vector3(pos.x, Mathf.Min(cur.y, _groundY + 0.15f) + PlayerProbeHeight, pos.z);   // zıplarken alçak engelin üstünden geçmesin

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

            Vector3 resolved = new Vector3(pos.x, cur.y, pos.z);
            Vector3 delta = resolved - cur;
            if (delta.sqrMagnitude > 0.0000001f)
            {
                _player.transform.position = resolved;
                if (mainCamera != null) mainCamera.transform.position += delta;
            }

            // Ayak sesi: avluda çim, koridorda taş
            Vector3 stepMove = resolved - _lastPlayerPos;
            stepMove.y = 0f;
            _stepAccum += stepMove.magnitude;
            float stride = GameInput.SprintHeld ? 0.95f : 0.7f;
            if (_stepAccum >= stride && !_finishing)
            {
                _stepAccum = 0f;
                Vector2 b = ToB(resolved);
                bool grass = b.x > 1.9f && b.y < CourtyardMaxY;
                if (_stepAudio != null)
                {
                    _stepAudio.pitch = Random.Range(0.94f, 1.08f);
                    _stepAudio.PlayOneShot(grass ? HaremWalkAudio.StepGrass : HaremWalkAudio.StepStone, grass ? 0.6f : 0.5f);
                }
            }
            _lastPlayerPos = resolved;
        }

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------

        private Moment AddMoment(Vector2 center, float radius, System.Func<IEnumerator> run)
        {
            Moment m = new Moment { Center = center, Radius = radius, Run = run };
            _moments.Add(m);
            return m;
        }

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
