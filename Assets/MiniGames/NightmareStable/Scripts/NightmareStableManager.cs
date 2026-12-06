using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniGames.NightmareStable
{
    /// <summary>
    /// KABUS 1 — AHIRDAKİ KARABASAN (Chapter I rüya mini oyunu).
    /// Gece, kâbus halindeki ahırda oyuncu fener + yabayı alır, 8 pislik öbeğini temizler. İki öbekten sonra
    /// insan bacaklı, insan yüzlü örümcek-yaratık (karabasan) atların sırtına çöker; oturduğu atın korkusu dolar,
    /// %100 olunca at yığılır (kalıcı). Oyuncu yabayla dürterek yaratığı kirişe kovar; yaratık başka bir ata iner.
    /// Bölmelerden birinde anne, sırtı dönük ve yemliğe bağlı durur. 8 öbek temizlenip yaratık 3 kez kovulunca
    /// son kovuşta yaratık kara deliğe kaçar, fener söner: "Atlar sustu."
    /// Sonuç PlayerPrefs: nightmare1_horses_saved (ayakta kalan at), nightmare1_saw_mother (0/1).
    /// Her şey çalışma zamanında kurulur; mekân yoksa NightmareStableFallback devreye girer.
    /// </summary>
    public class NightmareStableManager : MonoBehaviour
    {
        public const string LocationName = "NightmareStable";
        public const string PrefsHorsesSaved = "nightmare1_horses_saved";
        public const string PrefsSawMother = "nightmare1_saw_mother";

        private enum GameState
        {
            Intro,
            Playing,
            Ending
        }

        private enum CreatureState
        {
            Hidden,
            Perched,
            Moving,
            OnBeam,
            Gone
        }

        private class HorseData
        {
            public Transform T;
            public string Label;
            public Vector3 BasePos;
            public Quaternion BaseRot;
            public Vector3 PerchLocal;
            public Vector3 FaceDir;
            public float Fear;
            public bool Collapsing;
            public bool Collapsed;
            public AudioSource Audio;
            public float BreathTimer;
            public float Seed;
            public bool Warned;
        }

        private class FilthData
        {
            public Transform T;
            public bool Cleaned;
        }

        [Header("Oyuncu")]
        public float eyeHeight = 1.55f;
        public float walkSpeed = 3.2f;
        public float sprintSpeed = 5.0f;

        [Header("Etkileşim")]
        public float interactDistance = 2.2f;
        public float cleanDistance = 1.7f;
        public float cleanHoldSeconds = 1.2f;
        public float pokeRange = 2.6f;
        public float pokeCooldown = 0.45f;

        [Header("Karabasan")]
        public int revealAfterCleaned = 2;
        public int kicksRequired = 3;
        public float fearFillSeconds = 45f;
        public float fearRecoverSeconds = 150f;
        public float beamWaitMin = 3f;
        public float beamWaitMax = 5.5f;

        [Header("Anne")]
        public float motherViewDistance = 2.5f;

        [Header("Atmosfer")]
        public float fogDensity = 0.13f;
        public Color fogColor = new Color(0.045f, 0.03f, 0.065f, 1f);
        public Color ambientColor = new Color(0.035f, 0.035f, 0.06f, 1f);

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        private static readonly string[] HorseLabels = { "Doru", "Yağız", "Kır", "Al" };

        private const string SpeakerYou = "<color=#CFC6DA><b>Sen</b></color>\n";
        private const string SpeakerMother = "<color=#E3C9A6><b>Annen</b></color>\n";
        private const string SpeakerCreature = "<color=#A58FD6><b>Karabasan</b></color>\n";

        // Dünya
        private LoadedLocation _loc;
        private Vector3 _spawn;
        private float _floorY;
        private readonly List<HorseData> _horses = new List<HorseData>();
        private readonly List<FilthData> _filth = new List<FilthData>();
        private readonly List<Vector3> _beams = new List<Vector3>();
        private Vector3 _exit;
        private Transform _mother;
        private FeltCharacterView _motherFelt;   // annenin keçe rig'i (yer tutucunun yerine)
        private Vector3 _motherView;
        private readonly List<Light> _coldLights = new List<Light>();
        private Light _moon;

        // Oyuncu
        private FirstPersonController _player;
        private Vector3 _lastPlayerPos;
        private const float PlayerRadius = 0.3f;
        private const float PlayerProbeHeight = 0.9f;

        // Aletler
        private Transform _lantern;
        private Transform _pitchfork;
        private Light _lanternLight;
        private float _lanternBaseIntensity = 1.4f;
        private bool _lanternDying;
        private bool _hasLantern;
        private bool _hasPitchfork;
        private Quaternion _lanternQ0;
        private Quaternion _pitchforkQ0;
        private Vector3 _pitchforkAxisLocal = Vector3.up;
        private Vector3 _lanternLookPos;
        private Vector3 _pitchforkLookPos;
        private Vector3 _lanternFromPos, _forkFromPos;
        private Quaternion _lanternFromRot, _forkFromRot, _lanternHoldRot, _forkHoldRot;
        private float _lanternBlend, _forkBlend;
        private float _pokeAnim = 1f;
        private static readonly Vector3 LanternHoldPos = new Vector3(-0.36f, -0.58f, 0.78f);
        private static readonly Vector3 ForkHoldPos = new Vector3(0.30f, -0.40f, 0.50f);
        private static readonly Vector3 ForkHoldDir = new Vector3(-0.06f, 0.10f, 1f);

        // Yaratık
        private NightmareStableCreature _creature;
        private Light _creatureGlow;
        private CreatureState _creatureState = CreatureState.Hidden;
        private bool _creatureRevealed;
        private int _creatureHorse = -1;
        private int _hitsThisPerch;
        private int _hitsNeeded = 2;
        private int _kicks;
        private int _lastBeam = -1;

        // Ses
        private AudioSource _droneSource;
        private AudioSource _sfxSource;
        private AudioClip _breathClip;
        private AudioClip _horseBreathClip;
        private AudioClip _shriekClip;
        private AudioClip _hissClip;
        private AudioClip _collapseClip;

        // Durum
        private NightmareStableHud _hud;
        private GameState _state = GameState.Intro;
        private int _cleaned;
        private int _cleanTarget = -1;
        private float _cleanProgress;
        private float _scrapeTimer;
        private float _pokeCooldownT;
        private bool _motherSeen;
        private bool _motherBusy;
        private float _motherVignette;
        private bool _camLookActive;
        private bool _horsesSilenced;
        private bool _leaving;
        private WindowVault _vault;
        private bool _beamPoked;

        // Kolaylaşan zorluk: her yığılan at (başarısızlık) sonraki kovmayı kolaylaştırır;
        // ~3 başarısızlıktan sonra karabasan neredeyse zararsızdır (kalan atlar yığılmaz).
        private int _failures;
        private int _missStreak;
        private float _detailTimer;
        private string _lastDetail;
        private const int FailuresForMercy = 3;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            MiniGames.DivanCall.ChapterOneFelt.BeginScene();
            LoadWorld();
            ConfigureAtmosphere();
            SetupCamera();
            SetupPlayer();
            SetupLights();
            SetupTools();
            SetupHorses();
            SetupCreature();
            ApplyFeltDiorama();
            SetupAudio();

            string[] labels = new string[_horses.Count];
            for (int i = 0; i < _horses.Count; i++) labels[i] = _horses[i].Label;
            _hud = new NightmareStableHud();
            _hud.Build(labels);
            _hud.SetFadeImmediate(1f);
            _hud.SetVignetteTarget(0.4f);
            // Panel statik; önceki sahneden kalan ofseti sıfırla (bu oyunda sol üstte başka öğe yok).
            ObjectiveHUD.TopOffset = 0f;
            UpdateObjective();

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
            // Mekân yoksa LocationLoader "_MISSING" boş kök döndürür; kararı işaretçilere bakarak veriyoruz.
            if (!IsLocationUsable(_loc))
            {
                if (_loc != null && _loc.Root != null) Destroy(_loc.Root);
                _loc = NightmareStableFallback.Build(transform);
                Debug.LogWarning("[NightmareStable] Mekan/isaretciler eksik; yedek dunya kullaniliyor.");
            }

            _floorY = 0f;
            _spawn = _loc.MarkerPosition("PlayerSpawn");
            _spawn.y = _floorY;

            List<Transform> beams = _loc.FindAllWithPrefix("MK_Perch_Beam_");
            for (int i = 0; i < beams.Count; i++) _beams.Add(beams[i].position);

            _exit = _loc.MarkerPosition("SpiderExit", _spawn + new Vector3(0f, 1.4f, 12f));

            _mother = _loc.Find("Mother_Stalled");
            if (_mother != null)
            {
                // Anne → keçe "Anne" rig'i (ayakta; yer tutucunun kökü zeminde, başı ~1.62 m). Kâbus ahırı çok karanlık:
                // ışıksız sprite'lar parlamasın diye loş tutulur. Yemlik ipi (NC_Rope_Mother) ayrı nesnedir, görünür kalır.
                _motherFelt = FeltCharacters.Attach(_mother, FeltCharacterId.Anne, 1.62f);
                if (_motherFelt != null) _motherFelt.SetBrightness(0.45f);
            }
            Transform view = _loc.Marker("View_Mother");
            _motherView = view != null ? view.position : (_mother != null ? _mother.position : _spawn);

            List<Transform> filth = _loc.FindAllWithPrefix("Filth_");
            for (int i = 0; i < filth.Count; i++)
            {
                Transform f = filth[i];
                if (f.parent != null && f.parent.name.StartsWith("Filth_")) continue;
                DisableColliders(f);
                _filth.Add(new FilthData { T = f, Cleaned = false });
            }
            revealAfterCleaned = Mathf.Clamp(revealAfterCleaned, 0, _filth.Count);
        }

        private static bool IsLocationUsable(LoadedLocation loc)
        {
            if (loc == null || loc.Root == null) return false;
            if (loc.Marker("PlayerSpawn") == null) return false;
            if (loc.Find("Spider_Root") == null) return false;
            if (loc.Marker("SpiderExit") == null) return false;
            if (loc.FindAllWithPrefix("MK_Perch_Beam_").Count == 0) return false;
            if (loc.FindAllWithPrefix("Filth_").Count == 0) return false;
            for (int i = 1; i <= 4; i++)
            {
                string id = i.ToString("00");
                if (loc.Find("Horse_" + id) != null && loc.Marker("Perch_Horse_" + id) != null) return true;
            }
            return false;
        }

        private void ConfigureAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambientColor;
            RenderSettings.reflectionIntensity = 0.12f;

            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    _moon = lights[i];
                    break;
                }
            }
            if (_moon == null)
            {
                GameObject moonGo = new GameObject("NS_Moon");
                _moon = moonGo.AddComponent<Light>();
                _moon.type = LightType.Directional;
            }
            _moon.color = new Color(0.45f, 0.5f, 0.85f, 1f);
            _moon.intensity = 0.07f;
            _moon.shadows = LightShadows.Soft;
            _moon.transform.rotation = Quaternion.Euler(38f, 160f, 0f);
            RenderSettings.sun = _moon;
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
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = fogColor;
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.farClipPlane = 80f;
            mainCamera.fieldOfView = 70f;
            UnityEngine.Rendering.Volume vol = LocationAtmosphere.ApplyPostFx(mainCamera, LocationAtmosphere.PostFx.Nightmare);
            // Keçe kâbus: karanlık ve soğuk kalır, ama lif dokusu sertleşmesin (kontrast ılımlı), bloom yalnızca fener/ışık
            // halesi kadar; vinyet kapanan bir rüya hissi verir.
            MiniGames.DivanCall.ChapterOneFelt.TunePostFx(vol, -10f, 8f, 0.32f, 0.45f);
        }

        /// <summary>
        /// Kâbus ahırını keçe dioramaya çevirir: bütün mekân, ağlar, örümcek, fener ve yaba soğuk-soluk yüne döner (renk
        /// çarpanı hafif mavi-mor, belirgin soldurma: kâbus solgun ve karanlık kalır). Gölgeler korkuyu taşısın diye
        /// diğer sahnelerden biraz daha koyu (0.7) ama yine yumuşak; yansıma yok denecek kadar az.
        /// </summary>
        private void ApplyFeltDiorama()
        {
            MiniGames.DivanCall.ChapterOneFelt.FeltifyScene(
                MiniGames.DivanCall.ChapterOneFelt.Options(new Color(0.86f, 0.86f, 0.94f), 0.12f));
            MiniGames.DivanCall.ChapterOneFelt.KeepLightsSoft(gameObject, 0.7f, 0.08f);
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("NS_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = FirstPersonController.StoryJumpVelocity;

            // Koridora (atlara) doğru bak.
            Vector3 look = Vector3.zero;
            int count = 0;
            for (int i = 1; i <= 4; i++)
            {
                Transform h = _loc.Find("Horse_" + i.ToString("00"));
                if (h == null) continue;
                look += h.position;
                count++;
            }
            Vector3 dir = count > 0 ? look / count - _spawn : -(_exit - _spawn);
            dir.y = 0f;
            float yaw = dir.sqrMagnitude > 0.01f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : 0f;

            _player.Initialize(mainCamera, _spawn, yaw);
            _lastPlayerPos = _player.transform.position;
            _vault = WindowVault.Setup(_loc, _player, LocationName);
            if (_vault != null) _vault.canVault = () => CanVaultAllowed();
            // Açılış kilidi yalnızca kararmadan açılış / yerleşme içindir: YUMUŞAK (sol tık kontrolü geri verir).
            _player.SetInputLocked(true, true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void SetupLights()
        {
            Transform lightRoot = new GameObject("NS_ColdLights").transform;
            lightRoot.SetParent(transform, false);
            List<Transform> markers = _loc.FindAllWithPrefix("MK_Light_");
            for (int i = 0; i < markers.Count; i++)
            {
                GameObject go = new GameObject("NS_ColdLight_" + (i + 1).ToString("00"));
                go.transform.SetParent(lightRoot, false);
                go.transform.position = markers[i].position;
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.42f, 0.5f, 0.95f, 1f);
                l.intensity = 0.55f;
                l.range = 5.5f;
                l.shadows = LightShadows.None;
                _coldLights.Add(l);
            }
        }

        private void SetupTools()
        {
            // Fener
            _lantern = _loc.Find("Lantern");
            if (_lantern == null)
            {
                Vector3 p = _loc.MarkerPosition("LanternPickup", _spawn + new Vector3(1.5f, 0.9f, 0f));
                _lantern = MakeStandIn("Lantern", p, new Vector3(0.18f, 0.4f, 0.18f), new Color(0.2f, 0.2f, 0.22f));
            }
            PrepareHeldVisual(_lantern);
            _lanternQ0 = _lantern.rotation;
            _lanternLookPos = _lantern.position + Vector3.up * 0.2f;

            GameObject lightGo = new GameObject("NS_LanternLight");
            lightGo.transform.position = _lantern.position + Vector3.up * 0.16f;
            lightGo.transform.SetParent(_lantern, true);
            _lanternLight = lightGo.AddComponent<Light>();
            _lanternLight.type = LightType.Point;
            _lanternLight.color = new Color(1f, 0.6f, 0.28f, 1f);
            _lanternLight.intensity = _lanternBaseIntensity;
            _lanternLight.range = 5f;
            _lanternLight.shadows = LightShadows.Soft;

            // Yaba
            _pitchfork = _loc.Find("Pitchfork");
            if (_pitchfork == null)
            {
                Vector3 p = _loc.MarkerPosition("PitchforkPickup", _spawn + new Vector3(-1.5f, 0.75f, 0f));
                _pitchfork = MakeStandIn("Pitchfork", p, new Vector3(0.05f, 1.5f, 0.05f), new Color(0.3f, 0.22f, 0.15f));
            }
            PrepareHeldVisual(_pitchfork);
            _pitchforkQ0 = _pitchfork.rotation;
            _pitchforkAxisLocal = ComputeLongAxisLocal(_pitchfork);
            _pitchforkLookPos = _pitchfork.position;
        }

        private Transform MakeStandIn(string name, Vector3 pos, Vector3 size, Color color)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(transform, false);
            t.position = pos;
            Material m = TrainingVisualUtils.CreateMaterial(color, 0.2f);
            TrainingVisualUtils.CreatePart("Mesh", PrimitiveType.Cube, t, new Vector3(0f, size.y * 0.5f, 0f), Vector3.zero, size, m);
            return t;
        }

        private static void PrepareHeldVisual(Transform t)
        {
            DisableColliders(t);
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>Nesnenin mesh sınırlarına göre en uzun yerel ekseni (yabanın sapı); işaret çatal ucuna doğru.</summary>
        private static Vector3 ComputeLongAxisLocal(Transform t)
        {
            bool has = false;
            Bounds b = new Bounds();
            foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                    Vector3 local = t.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!has)
                    {
                        b = new Bounds(local, Vector3.zero);
                        has = true;
                    }
                    else
                    {
                        b.Encapsulate(local);
                    }
                }
            }
            if (!has) return t.InverseTransformDirection(Vector3.up).normalized;

            Vector3 s = b.size;
            Vector3 axis;
            if (s.x >= s.y && s.x >= s.z) axis = Vector3.right;
            else if (s.y >= s.z) axis = Vector3.up;
            else axis = Vector3.forward;
            if (Vector3.Dot(b.center, axis) < 0f) axis = -axis;
            return axis;
        }

        private void SetupHorses()
        {
            for (int i = 1; i <= 4; i++)
            {
                string id = i.ToString("00");
                Transform h = _loc.Find("Horse_" + id);
                Transform perch = _loc.Marker("Perch_Horse_" + id);
                if (h == null || perch == null) continue;

                HorseData d = new HorseData();
                d.T = h;
                d.Label = HorseLabels[i - 1];
                d.BasePos = h.position;
                d.BaseRot = h.rotation;
                d.PerchLocal = h.InverseTransformPoint(perch.position);

                Transform feed = _loc.Marker("Feed_Horse_" + id);
                Vector3 face = feed != null ? feed.position - h.position : _spawn - h.position;
                face.y = 0f;
                d.FaceDir = face.sqrMagnitude > 0.0001f ? face.normalized : Vector3.forward;

                d.Audio = h.gameObject.AddComponent<AudioSource>();
                d.Audio.playOnAwake = false;
                d.Audio.spatialBlend = 1f;
                d.Audio.rolloffMode = AudioRolloffMode.Linear;
                d.Audio.minDistance = 1f;
                d.Audio.maxDistance = 14f;
                d.BreathTimer = Random.Range(1f, 6f);
                d.Seed = Random.Range(0f, 100f);
                _horses.Add(d);
            }
            SetupFeltHorses();
        }

        // ------------------------------------------------------------------
        // Keçe atlar (2D, yandan çizim) — Ahır'daki atların kâbustaki hâli
        // ------------------------------------------------------------------

        private const float HorseHeadTop = 2.15f;     // Ahır ile aynı boy
        private const float FoalHeadTop = 1.4f;
        private const float HorseBrightness = 0.5f;   // gece, soluk
        private readonly List<FeltCharacterView> _feltHorseViews = new List<FeltCharacterView>();
        private readonly Dictionary<HorseData, FeltCharacterView> _feltHorses = new Dictionary<HorseData, FeltCharacterView>();

        /// <summary>
        /// Atlar Ahır'daki gibi bölmede koridora yan dönük, hafif çapraz durur (kameraya dönmez); başları yere eğik
        /// (Bitkin pozu). Karabasan atın 3D sırt noktasına (Perch) oturduğu için 2D at host'un tam ortasına konur:
        /// sırtı perch'ün altına denk gelir. Korkudan titreme host'la birlikte rig'e de geçer.
        /// Renkler Ahır'la aynı: Doru → at2, Yağız → at4, Kır → at3, Al → at1.
        /// </summary>
        private void SetupFeltHorses()
        {
            for (int i = 0; i < _horses.Count; i++)
            {
                HorseData h = _horses[i];
                FeltCharacterId id;
                switch (h.Label)
                {
                    case "Doru": id = FeltCharacterId.At2; break;
                    case "Yağız": id = FeltCharacterId.At4; break;
                    case "Kır": id = FeltCharacterId.At3; break;
                    default: id = FeltCharacterId.At1; break;   // Al
                }
                Vector3 along = Vector3.Cross(Vector3.up, h.FaceDir) * (i % 2 == 0 ? 1f : -1f);
                FeltCharacterView v = FeltCharacters.AttachSideways(h.T, id, HorseHeadTop, h.FaceDir, along, 18f, 0f, 0f);
                if (v == null) continue;
                v.autoWalk = false;
                v.SetAnimalBase(FeltAnimalMode.Droop);
                v.SetBrightness(HorseBrightness);
                _feltHorses[h] = v;
                _feltHorseViews.Add(v);
            }

            // Taylar ve kemerli bölmede ağla örtülü at: yalnızca görsel (oyun mantığı yok).
            FeltStatic("Foal_01", FeltCharacterId.Tay3, FoalHeadTop, FeltAnimalMode.Droop, 0f);
            FeltStatic("Foal_02", FeltCharacterId.Tay4, FoalHeadTop, FeltAnimalMode.Droop, 0f);
            FeltStatic("Horse_Dying", FeltCharacterId.At3, HorseHeadTop, FeltAnimalMode.Lying, 0.25f);
        }

        private void FeltStatic(string objectName, FeltCharacterId id, float headTop, FeltAnimalMode pose, float forwardOffset)
        {
            Transform t = _loc != null ? _loc.Find(objectName) : null;
            if (t == null || _horses.Count < 3) return;
            // Koridor ekseni: Horse_01 (sol, ilk bölme) → Horse_02 (sol, son bölme).
            // Koridor orta çizgisi: Horse_01 ile karşısındaki Horse_03'ün (aynı sıra) ortası.
            Vector3 aisle = _horses[1].BasePos - _horses[0].BasePos; aisle.y = 0f;
            if (aisle.sqrMagnitude < 0.01f) return;
            aisle.Normalize();
            Vector3 center = (_horses[0].BasePos + _horses[2].BasePos) * 0.5f;
            Vector3 p = t.position;
            Vector3 onLine = center + aisle * Vector3.Dot(p - center, aisle);
            Vector3 face = onLine - p; face.y = 0f;   // hayvandan koridora (yan duvarlara dik)
            FeltCharacterView v = FeltCharacters.AttachSideways(t, id, headTop, face, aisle, 15f, forwardOffset, 0f);
            if (v == null) return;
            v.autoWalk = false;
            v.SetAnimalBase(pose);
            v.SetBrightness(HorseBrightness * 0.9f);
            _feltHorseViews.Add(v);
        }

        private void SetupCreature()
        {
            Transform root = _loc.Find("Spider_Root");
            Transform head = _loc.Find("Spider_Head");
            Transform fwd = _loc.Find("Spider_Forward");
            Transform[] legs = new Transform[8];
            for (int i = 0; i < 8; i++) legs[i] = _loc.Find("Spider_Leg_" + (i + 1).ToString("00"));

            _creature = root.gameObject.AddComponent<NightmareStableCreature>();
            _creature.Init(head, fwd, legs, mainCamera.transform);

            GameObject glowGo = new GameObject("NS_CreatureGlow");
            glowGo.transform.position = root.position + Vector3.up * 2.0f;
            glowGo.transform.SetParent(root, true);
            _creatureGlow = glowGo.AddComponent<Light>();
            _creatureGlow.type = LightType.Point;
            _creatureGlow.color = new Color(0.55f, 0.45f, 0.85f, 1f);
            _creatureGlow.intensity = 0.6f;
            _creatureGlow.range = 3.6f;
            _creatureGlow.shadows = LightShadows.None;
            _creatureGlow.enabled = false;

            if (_horses.Count > 0)
            {
                HorseData h = _horses[0];
                _creature.PlaceAt(h.T.TransformPoint(h.PerchLocal), h.FaceDir);
            }
            _creature.SetVisible(false);
        }

        private void SetupAudio()
        {
            _droneSource = gameObject.AddComponent<AudioSource>();
            _droneSource.clip = NightmareStableAudio.CreateDrone();
            _droneSource.loop = true;
            _droneSource.spatialBlend = 0f;
            _droneSource.volume = 0.5f;
            _droneSource.Play();

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _breathClip = NightmareStableAudio.CreateBreath(3);
            _horseBreathClip = NightmareStableAudio.CreateBreath(17);
            _shriekClip = NightmareStableAudio.CreateShriek();
            _hissClip = NightmareStableAudio.CreateHiss();
            _collapseClip = NightmareStableAudio.CreateCollapse();
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------

        private IEnumerator IntroRoutine()
        {
            _state = GameState.Intro;

            // Nasıl oynanır kartı: kapanana kadar oyun durur (timeScale 0), hiçbir şey ilerlemez.
            yield return MissionBriefing.ShowAndWait(
                "KABUS I — AHIRDAKİ KARABASAN",
                "Gece, kâbus halindeki ahırdasın: ahırı temizle ve atları sırtlarına çöken karabasandan koru.",
                new[]
                {
                    "Girişin yanındaki <b>feneri</b> ve <b>yabayı</b> al (bak ve "
                        + GameInput.Hint("E", "X") + " tuşuna bas).",
                    "Yerdeki " + _filth.Count + " pislik öbeğine yaklaş, ona bakıp "
                        + GameInput.Hint("E", "X") + " tuşunu <b>basılı tut</b>.",
                    "Karabasan bir atın sırtına çökünce yanına git, ona bak ve yabayla dürt ("
                        + GameInput.Hint("Sol Tık", "RT") + "). Sağ üstte atların korkusu görünür; dolarsa at yığılır.",
                    "Tüm pislikleri temizleyip karabasanı " + kicksRequired + " kez kovunca kâbus biter.",
                    "Zorlanırsan endişelenme: her yığılan atta karabasan zayıflar ve kovması kolaylaşır."
                },
                GameInput.Hint(
                    "WASD: Yürü  •  Fare: Bak  •  Shift: Koş  •  E: Al / Temizle  •  Sol Tık: Dürt  •  H: Bu kart  •  Tab: Çıkış",
                    "Sol Çubuk: Yürü  •  Sağ Çubuk: Bak  •  L3 / B: Koş  •  X: Al / Temizle  •  RT: Dürt  •  Menu: Bu kart  •  View: Çıkış"));

            _hud.FadeTo(0f, 3f);
            yield return new WaitForSeconds(1.0f);
            _hud.ShowSubtitle(Inner("Ahırı temizlemem lazım. Sabah olmadan."), 4.5f);
            yield return new WaitForSeconds(1.2f);
            LockPlayer(false);
            _state = GameState.Playing;
        }

        private IEnumerator CreatureRoutine()
        {
            _creatureRevealed = true;
            int horse = 0;
            HorseData hd = _horses[horse];
            if (hd.Collapsed || hd.Collapsing) horse = PickNextHorse(-1);
            hd = _horses[horse];

            _creature.PlaceAt(hd.T.TransformPoint(hd.PerchLocal), hd.FaceDir);
            _creature.SetPerchFollow(hd.T, hd.PerchLocal);
            _creature.SetMode(NightmareStableCreature.LegMode.Grip);
            _creature.SetVisible(true);
            _creatureGlow.enabled = true;
            _creature.BreathSource.clip = _breathClip;
            _creature.BreathSource.Play();
            _creatureHorse = horse;
            _creatureState = CreatureState.Perched;

            _hud.SetHorsePanelVisible(true);
            UpdateObjective();
            _hud.ShowSubtitle(Inner("Atın sırtında… bir şey oturuyor."), 4f);
            _hud.ShowBanner(GameInput.Hint("[Sol Tık] Yabayla dürt", "[RT] Yabayla dürt"),
                new Color(0.8f, 0.72f, 1f, 1f), 3.5f);

            bool first = true;
            while (true)
            {
                hd = _horses[horse];
                _creatureHorse = horse;
                _creatureState = CreatureState.Perched;
                _creature.SetPerchFollow(hd.T, hd.PerchLocal);
                _creature.SetMode(NightmareStableCreature.LegMode.Grip);
                _hitsThisPerch = 0;
                _missStreak = 0;
                _hitsNeeded = first ? 2 : Random.Range(2, 4);
                // Her başarısızlık (yığılan at) bir dürtüş eksiltir; merhamet modunda tek dürtüş yeter.
                _hitsNeeded = MercyMode ? 1 : Mathf.Max(1, _hitsNeeded - _failures);
                first = false;
                UpdateObjective();

                // Dürtülene ya da altındaki at yığılıp başka ayakta at bulunana kadar bekle.
                float collapsedWait = 0f;
                bool relocate = false;
                while (_hitsThisPerch < _hitsNeeded)
                {
                    if (hd.Collapsed)
                    {
                        collapsedWait += Time.deltaTime;
                        if (collapsedWait > 2.5f && HasStandingHorse(horse))
                        {
                            relocate = true;
                            break;
                        }
                    }
                    yield return null;
                }

                if (relocate)
                {
                    _creatureState = CreatureState.Moving;
                    horse = PickNextHorse(horse);
                    HorseData next = _horses[horse];
                    yield return _creature.LeapTo(next.T.TransformPoint(next.PerchLocal), next.FaceDir, 1.2f, 1.2f,
                        NightmareStableCreature.LegMode.Grip);
                    continue;
                }

                // Kovuldu.
                _creatureState = CreatureState.Moving;
                _kicks++;
                _creature.VoiceSource.PlayOneShot(_shriekClip, 1f);
                UpdateObjective();

                if (_kicks >= kicksRequired && _cleaned >= _filth.Count)
                {
                    yield return EndingRoutine();
                    yield break;
                }

                int beam = PickBeam(_creature.transform.position);
                Vector3 beamPos = _beams[beam];
                yield return _creature.LeapTo(beamPos, FlatDir(beamPos, PlayerPos()), 0.85f, 0.9f,
                    NightmareStableCreature.LegMode.Rest);
                _creatureState = CreatureState.OnBeam;
                UpdateObjective();
                // Başarısızlıklar arttıkça kirişte daha uzun dinlenir (temizlik için daha çok nefes payı).
                float beamExtra = Mathf.Min(_failures, FailuresForMercy) * 1.5f;
                // Kirişteyken de dürtülüp kovulabilir: dürtülürse beklemeyi erken bitirip bir ata iner.
                _beamPoked = false;
                float beamWait = Random.Range(beamWaitMin, beamWaitMax) + beamExtra;
                for (float bt = 0f; bt < beamWait && !_beamPoked; bt += Time.deltaTime) yield return null;
                if (_beamPoked) yield return new WaitForSeconds(0.35f);
                _beamPoked = false;

                _creatureState = CreatureState.Moving;
                horse = PickNextHorse(horse);
                HorseData target = _horses[horse];
                yield return _creature.LeapTo(target.T.TransformPoint(target.PerchLocal), target.FaceDir, 1.0f, 0.6f,
                    NightmareStableCreature.LegMode.Grip);
            }
        }

        private IEnumerator EndingRoutine()
        {
            _state = GameState.Ending;
            _hud.SetPrompt(null);
            _hud.SetHoldProgress(0f);
            UpdateObjective();
            _cleanTarget = -1;
            _cleanProgress = 0f;
            LockPlayer(true, true);
            _camLookActive = true;

            // Koridor ekseni: oyuncu başlangıcından kara deliğe.
            Vector3 axis = _exit - _spawn;
            axis.y = 0f;
            axis = axis.sqrMagnitude > 0.01f ? axis.normalized : Vector3.forward;
            Vector3 exitFloor = new Vector3(_exit.x, _floorY + 0.25f, _exit.z);
            float tPlayer = Vector3.Dot(PlayerPos() - _spawn, axis);
            float tExit = Vector3.Dot(exitFloor - _spawn, axis);
            float tStop = Mathf.Min(tPlayer + 3.2f, tExit - 1.6f);
            Vector3 stop = _spawn + axis * tStop;
            stop.y = _floorY + 0.25f;

            yield return _creature.LeapTo(stop, FlatDir(stop, PlayerPos()), 1.2f, 1.4f, NightmareStableCreature.LegMode.Rest);
            _creatureState = CreatureState.Moving;

            // Durur; başı oyuncuya döner.
            _creature.headTurnSpeed = 5f;
            yield return new WaitForSeconds(1.3f);
            _hud.ShowSubtitle(SpeakerCreature + "<i>“Sen de bineceksin birinin sırtına. Hepimiz bineriz.”</i>", 5.5f, false);
            yield return LineWait(5.8f);

            // Karanlığa çekilir (başı geriye, oyuncuya dönük kalır).
            _creature.headTurnSpeed = 1.2f;
            Vector3 approach = exitFloor - axis * 1.0f;
            yield return _creature.CrawlTo(approach, 3.2f, NightmareStableCreature.LegMode.Scurry);
            yield return _creature.ShrinkInto(_exit + axis * 0.6f + Vector3.up * 0.5f, 1.3f);
            _creatureState = CreatureState.Gone;
            _creatureGlow.enabled = false;
            _creature.BreathSource.Stop();
            _camLookActive = false;

            yield return new WaitForSeconds(0.7f);

            // Fener söner.
            StartCoroutine(LightsDieRoutine(2.0f));
            yield return new WaitForSeconds(1.8f);
            _hud.FadeTo(1f, 2.0f);
            ObjectiveHUD.Hide();
            yield return new WaitForSeconds(2.3f);

            _horsesSilenced = true;
            for (int i = 0; i < _horses.Count; i++)
            {
                if (_horses[i].Audio != null) _horses[i].Audio.Stop();
            }
            _hud.ShowSubtitle(Inner("Atlar sustu."), 4f, false);
            yield return LineWait(4.6f);

            LeaveGame(true);
        }

        private IEnumerator LightsDieRoutine(float duration)
        {
            _lanternDying = true;
            float startLantern = _lanternLight != null ? _lanternLight.intensity : 0f;
            float[] startCold = new float[_coldLights.Count];
            for (int i = 0; i < _coldLights.Count; i++) startCold[i] = _coldLights[i].intensity;
            float startMoon = _moon != null ? _moon.intensity : 0f;
            float startDrone = _droneSource != null ? _droneSource.volume : 0f;

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float u = t / duration;
                // Ölmeden önce birkaç kez kırpışır.
                float flick = Mathf.PerlinNoise(t * 18f, 3.7f) > 0.45f ? 1f : 0.25f;
                if (_lanternLight != null) _lanternLight.intensity = startLantern * (1f - u) * flick;
                for (int i = 0; i < _coldLights.Count; i++) _coldLights[i].intensity = startCold[i] * (1f - u);
                if (_moon != null) _moon.intensity = startMoon * (1f - u);
                if (_droneSource != null) _droneSource.volume = startDrone * (1f - u * 0.7f);
                RenderSettings.ambientLight = Color.Lerp(ambientColor, Color.black, u);
                if (_motherFelt != null) _motherFelt.SetBrightness(Mathf.Lerp(0.45f, 0.08f, u)); // fener sönerken anne de karanlığa gömülür
                for (int i = 0; i < _feltHorseViews.Count; i++)
                    if (_feltHorseViews[i] != null) _feltHorseViews[i].SetBrightness(Mathf.Lerp(HorseBrightness, 0.08f, u));
                yield return null;
            }

            if (_lanternLight != null) _lanternLight.enabled = false;
            for (int i = 0; i < _coldLights.Count; i++) _coldLights[i].enabled = false;
            RenderSettings.ambientLight = Color.black;
        }

        private IEnumerator MotherRoutine()
        {
            _motherSeen = true;
            _motherBusy = true;
            _player.walkSpeed = 1.1f;
            _player.sprintSpeed = 1.1f;
            _motherVignette = 1f;

            // Satırlar sol tıkla geçer (yaba elindeyse sol tık dürttür → Suppressed, satırlar normal süresinde akar).
            _hud.ShowSubtitle(SpeakerYou + "…Anne?", 2f, false);
            yield return LineWait(2f);
            _hud.ShowSubtitle(Inner("Dönmüyor."), 1.6f, false);
            yield return LineWait(2f);
            _hud.ShowSubtitle(SpeakerYou + "Burada ne işin var?", 2.2f, false);
            yield return LineWait(2.2f);
            yield return new WaitForSeconds(2f); // cevapsız sessizlik (satır değil)
            _hud.ShowSubtitle(SpeakerMother + "“Başım ağrıyor oğlum. Sen işine bak.”", 4.5f, false);
            if (_motherFelt != null) _motherFelt.SetTalking(true);
            yield return LineWait(4.5f);
            if (_motherFelt != null) _motherFelt.SetTalking(false);

            _motherBusy = false;
            _motherVignette = 0f;
            if (_state == GameState.Ending) yield break;

            float w0 = _player.walkSpeed;
            float s0 = _player.sprintSpeed;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                if (_state == GameState.Ending) yield break;
                float u = t / 1.5f;
                _player.walkSpeed = Mathf.Lerp(w0, walkSpeed, u);
                _player.sprintSpeed = Mathf.Lerp(s0, sprintSpeed, u);
                yield return null;
            }
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
        }

        private IEnumerator CollapseHorseRoutine(HorseData h)
        {
            h.Collapsing = true;
            h.T.position = h.BasePos;
            // 2D at: 3D model yana devrilirken (aşağıdaki dönüş) rig yerinde donar ve yavaşça samana yatar.
            FeltCharacterView felt;
            if (_feltHorses.TryGetValue(h, out felt) && felt != null)
            {
                felt.FreezeWorldPose();
                if (felt.Quadruped != null) felt.Quadruped.transitionTime = 1.5f;
                felt.SetAnimalBase(FeltAnimalMode.Lying);
            }
            _hud.ShowBanner(h.Label + " yığıldı.", new Color(0.85f, 0.45f, 0.5f, 1f), 3f);
            if (h.Audio != null)
            {
                h.Audio.pitch = 0.42f;
                h.Audio.PlayOneShot(_horseBreathClip, 1f);
            }

            float sign = Random.value < 0.5f ? -1f : 1f;
            const float duration = 1.7f;
            bool thud = false;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float u = t / duration;
                float e = u * u; // düşüş hızlanır
                h.T.rotation = Quaternion.AngleAxis(sign * 78f * e, h.FaceDir) * h.BaseRot;
                h.T.position = h.BasePos + Vector3.up * (0.2f * e);
                if (!thud && u > 0.8f)
                {
                    thud = true;
                    if (h.Audio != null)
                    {
                        h.Audio.pitch = 1f;
                        h.Audio.PlayOneShot(_collapseClip, 1f);
                    }
                }
                yield return null;
            }
            h.T.rotation = Quaternion.AngleAxis(sign * 78f, h.FaceDir) * h.BaseRot;
            h.T.position = h.BasePos + Vector3.up * 0.2f;
            h.Collapsing = false;
            h.Collapsed = true;

            // Başarısızlık: sonraki deneme belirgin biçimde kolaylaşır.
            _failures++;
            if (_state == GameState.Playing)
            {
                string msg = MercyMode
                    ? "Karabasan iyice zayıfladı: artık tek dürtüşle kaçar, kalan atlar yığılmaz."
                    : "Karabasan zayıfladı: daha kolay kovulur, atlar daha geç korkar.";
                _hud.ShowSubtitle(Inner(msg), 4.5f);
            }
            UpdateObjective();
        }

        private IEnumerator SinkFilthRoutine(Transform t)
        {
            Vector3 s0 = t.localScale;
            for (float x = 0f; x < 0.4f; x += Time.deltaTime)
            {
                float u = x / 0.4f;
                t.localScale = Vector3.Lerp(s0, new Vector3(s0.x * 0.2f, s0.y * 0.05f, s0.z * 0.2f), u * u);
                yield return null;
            }
            t.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_leaving) return;
            float dt = Time.deltaTime;
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            // Yaba elindeyken oynanışta sol tık "dürt"tür: diyalog geçirmesin.
            DialogueInput.Suppressed = _state == GameState.Playing && _hasPitchfork;

            // "Nasıl oynanır" kartı açıkken (ya da kapandığı karede) oyun girdisi işlenmez.
            bool inputBlocked = MissionBriefing.BlocksInput;

            if (!inputBlocked && GameInput.ExitPressed)
            {
                LeaveGame(false);
                return;
            }

            if (_state == GameState.Playing && !inputBlocked)
            {
                UpdateInteraction(kb, mouse, dt);
                UpdateMotherTrigger();
            }

            if (_state == GameState.Playing)
            {
                _detailTimer -= Time.unscaledDeltaTime;
                if (_detailTimer <= 0f)
                {
                    _detailTimer = 0.25f;
                    RefreshObjectiveDetail();
                }
            }

            UpdateObjectiveMarker();
            UpdateHorses(dt);
            UpdateHeldItems(dt);
            UpdateLanternFlicker();
            UpdateVignette();

            if (_hud != null) _hud.Tick(dt);
        }

        private void LateUpdate()
        {
            ResolvePlayerCollision();
            UpdateCutsceneCamera(Time.deltaTime);
        }

        private void UpdateInteraction(Keyboard kb, Mouse mouse, float dt)
        {
            _pokeCooldownT -= dt;
            bool fDown = GameInput.InteractPressed;
            bool fHeld = GameInput.InteractHeld;
            string prompt = null;
            bool cleaning = false;

            if (!_hasLantern && LookingAt(_lanternLookPos, interactDistance, 0.72f))
            {
                prompt = "[E / X] Feneri al";
                if (fDown) PickLantern();
            }
            else if (!_hasPitchfork && LookingAt(_pitchforkLookPos, interactDistance, 0.72f))
            {
                prompt = "[E / X] Yabayı al";
                if (fDown) PickPitchfork();
            }
            else if (_motherSeen && !_motherBusy && _mother != null
                     && LookingAt(_mother.position + Vector3.up * 1.2f, 3.2f, 0.8f))
            {
                prompt = "[E / X] İpi çöz";
                if (fDown) TryRope();
            }
            else
            {
                int f = FindLookedFilth();
                if (f >= 0)
                {
                    if (!_hasPitchfork)
                    {
                        prompt = "Önce yabayı al";
                    }
                    else
                    {
                        prompt = "[E / X] Temizle (basılı tut)";
                        if (fHeld)
                        {
                            cleaning = true;
                            if (_cleanTarget != f)
                            {
                                _cleanTarget = f;
                                _cleanProgress = 0f;
                            }
                            _cleanProgress += dt / Mathf.Max(0.1f, cleanHoldSeconds);
                            _scrapeTimer -= dt;
                            if (_scrapeTimer <= 0f)
                            {
                                _scrapeTimer = 0.32f;
                                PlaySfx("sword_whiff", 0.22f, Random.Range(0.55f, 0.75f));
                            }
                            if (_cleanProgress >= 1f)
                            {
                                CleanFilth(f);
                                cleaning = false;
                            }
                        }
                    }
                }
            }

            if (!cleaning)
            {
                _cleanTarget = -1;
                _cleanProgress = 0f;
            }
            _hud.SetHoldProgress(cleaning ? _cleanProgress : 0f);

            bool canHit = _hasPitchfork && CanHitCreature();
            if (prompt == null && canHit) prompt = "[Sol Tık / RT] Dürt";
            if (prompt == null && _vault != null && _vault.CanVaultNow) prompt = "[Space] Pencereden atla";
            _hud.SetPrompt(prompt);

            if (GameInput.AttackPressed && _hasPitchfork && _pokeCooldownT <= 0f)
            {
                DoPoke(canHit);
            }
        }

        private void UpdateMotherTrigger()
        {
            if (_motherSeen || _mother == null || _player == null || mainCamera == null) return;
            if (FlatDistance(PlayerPos(), _motherView) > motherViewDistance) return;
            Vector3 to = (_mother.position + Vector3.up * 1.2f) - mainCamera.transform.position;
            if (to.sqrMagnitude < 0.01f) return;
            if (Vector3.Dot(mainCamera.transform.forward, to.normalized) < 0.7f) return;
            StartCoroutine(MotherRoutine());
        }

        private void UpdateHorses(float dt)
        {
            float time = Time.time;
            for (int i = 0; i < _horses.Count; i++)
            {
                HorseData h = _horses[i];
                bool ridden = _creatureRevealed && _creatureState == CreatureState.Perched && _creatureHorse == i
                              && !h.Collapsed && !h.Collapsing;

                if (!h.Collapsed && !h.Collapsing)
                {
                    if (ridden) h.Fear += dt / EffectiveFearFillSeconds();
                    else h.Fear = Mathf.Max(0f, h.Fear - dt / Mathf.Max(1f, fearRecoverSeconds));

                    // Merhamet: ~3 başarısızlıktan sonra (ya da son ayakta at için) korku dolmaz, at yığılmaz.
                    if (MercyMode || StandingHorseCount() <= 1) h.Fear = Mathf.Min(h.Fear, 0.9f);

                    // Güçlü ipucu: korku tehlikeli seviyeye gelince bir kez uyar.
                    if (ridden && !h.Warned && h.Fear >= 0.7f && h.Fear < 0.9f && _state == GameState.Playing && _hud != null)
                    {
                        h.Warned = true;
                        _hud.ShowBanner(h.Label + " korkudan yığılmak üzere! Karabasanı dürt!",
                            new Color(1f, 0.6f, 0.55f, 1f), 3f);
                    }
                    if (h.Fear < 0.4f) h.Warned = false;

                    if (ridden)
                    {
                        // Titreme: korku arttıkça şiddetlenir.
                        float a = 0.006f + 0.016f * h.Fear;
                        Vector3 n = new Vector3(
                            (Mathf.PerlinNoise(time * 9f, h.Seed) - 0.5f) * 2f * a,
                            (Mathf.PerlinNoise(h.Seed, time * 11f) - 0.5f) * a,
                            (Mathf.PerlinNoise(time * 10f, h.Seed + 3f) - 0.5f) * 2f * a);
                        h.T.position = h.BasePos + n;
                    }
                    else
                    {
                        h.T.position = h.BasePos;
                    }

                    if (h.Fear >= 1f)
                    {
                        h.Fear = 1f;
                        StartCoroutine(CollapseHorseRoutine(h));
                    }

                    if (!_horsesSilenced && h.Audio != null && _horseBreathClip != null)
                    {
                        h.BreathTimer -= dt * (1f + 2f * h.Fear + (ridden ? 1f : 0f));
                        if (h.BreathTimer <= 0f)
                        {
                            h.BreathTimer = Random.Range(5f, 9f);
                            h.Audio.pitch = Random.Range(0.55f, 0.72f);
                            h.Audio.PlayOneShot(_horseBreathClip, 0.45f + 0.45f * h.Fear);
                        }
                    }
                }

                if (_hud != null) _hud.SetHorse(i, h.Fear, h.Collapsed || h.Collapsing, ridden);
            }
        }

        private void UpdateHeldItems(float dt)
        {
            float time = Time.time;

            if (_hasLantern && _lantern != null)
            {
                _lanternBlend = Mathf.MoveTowards(_lanternBlend, 1f, dt / 0.4f);
                float e = Mathf.SmoothStep(0f, 1f, _lanternBlend);
                Vector3 sway = new Vector3(Mathf.Sin(time * 1.3f) * 0.006f, Mathf.Sin(time * 2.1f) * 0.008f, 0f);
                _lantern.localPosition = Vector3.Lerp(_lanternFromPos, LanternHoldPos + sway, e);
                _lantern.localRotation = Quaternion.Slerp(_lanternFromRot, _lanternHoldRot, e)
                                         * Quaternion.Inverse(_lanternQ0)
                                         * Quaternion.AngleAxis(Mathf.Sin(time * 1.7f) * 3f, Vector3.forward)
                                         * _lanternQ0;
            }

            if (_hasPitchfork && _pitchfork != null)
            {
                _forkBlend = Mathf.MoveTowards(_forkBlend, 1f, dt / 0.4f);
                float e = Mathf.SmoothStep(0f, 1f, _forkBlend);
                if (_pokeAnim < 1f) _pokeAnim = Mathf.Min(1f, _pokeAnim + dt / 0.3f);
                float thrust = Mathf.Sin(Mathf.PI * _pokeAnim) * 0.55f;
                Vector3 poke = new Vector3(-0.04f, 0.06f, 1f) * thrust;
                _pitchfork.localPosition = Vector3.Lerp(_forkFromPos, ForkHoldPos + poke, e);
                _pitchfork.localRotation = Quaternion.Slerp(_forkFromRot, _forkHoldRot, e);
            }
        }

        private void UpdateLanternFlicker()
        {
            if (_lanternLight == null || _lanternDying) return;
            float n = Mathf.PerlinNoise(Time.time * 7f, 1.3f);
            _lanternLight.intensity = _lanternBaseIntensity * (0.84f + 0.16f * n);
        }

        private void UpdateVignette()
        {
            if (_hud == null) return;
            float v = 0.4f;
            if (_creatureRevealed && _creatureState == CreatureState.Perched && _creatureHorse >= 0 && _creatureHorse < _horses.Count)
            {
                v += 0.3f * _horses[_creatureHorse].Fear;
            }
            v = Mathf.Max(v, _motherVignette);
            if (_state == GameState.Ending) v = 1f;
            _hud.SetVignetteTarget(v);
        }

        private void UpdateCutsceneCamera(float dt)
        {
            if (!_camLookActive || mainCamera == null || _creature == null) return;
            Vector3 to = _creature.BodyCenter + Vector3.up * 0.15f - mainCamera.transform.position;
            if (to.sqrMagnitude < 0.04f) return;
            Quaternion desired = Quaternion.LookRotation(to.normalized, Vector3.up);
            mainCamera.transform.rotation = Quaternion.Slerp(mainCamera.transform.rotation, desired, 1f - Mathf.Exp(-3f * dt));
        }

        // ------------------------------------------------------------------
        // Etkileşimler
        // ------------------------------------------------------------------

        private void PickLantern()
        {
            _hasLantern = true;
            _lantern.SetParent(mainCamera.transform, true);
            _lanternFromPos = _lantern.localPosition;
            _lanternFromRot = _lantern.localRotation;
            // Dünyada dik duran fener, kamera çerçevesinde de dik dursun.
            _lanternHoldRot = _lanternQ0;
            _lanternBlend = 0f;

            _lanternBaseIntensity = 2.4f;
            if (_lanternLight != null) _lanternLight.range = 7.5f;

            PlaySfx("arrow_hit", 0.5f, 0.8f);
            UpdateObjective();
        }

        private void PickPitchfork()
        {
            _hasPitchfork = true;
            _pitchfork.SetParent(mainCamera.transform, true);
            _forkFromPos = _pitchfork.localPosition;
            _forkFromRot = _pitchfork.localRotation;
            // Sap (çatal ucu yönü) kameranın ileri yönüne, hafif yukarı ve içe.
            Vector3 axisInFrame = _pitchforkQ0 * _pitchforkAxisLocal;
            _forkHoldRot = Quaternion.FromToRotation(axisInFrame, ForkHoldDir.normalized) * _pitchforkQ0;
            _forkBlend = 0f;

            PlaySfx("arrow_hit", 0.5f, 1.1f);
            UpdateObjective();
        }

        private void TryRope()
        {
            PlaySfx("arrow_hit", 0.35f, 0.6f);
            _hud.ShowSubtitle(Inner("Çözülmüyor."), 2f);
        }

        private void CleanFilth(int index)
        {
            FilthData f = _filth[index];
            if (f.Cleaned) return;
            f.Cleaned = true;
            StartCoroutine(SinkFilthRoutine(f.T));
            _cleaned++;
            _cleanTarget = -1;
            _cleanProgress = 0f;
            PlaySfx("arrow_miss", 0.5f, 0.6f);

            if (!_creatureRevealed && _cleaned >= revealAfterCleaned && _horses.Count > 0 && _creature != null)
            {
                StartCoroutine(CreatureRoutine());
            }
            if (_cleaned >= _filth.Count)
            {
                _hud.ShowBanner("Ahır temiz.", new Color(0.8f, 0.78f, 0.9f, 1f), 2.5f);
            }
            UpdateObjective();
        }

        private void DoPoke(bool hit)
        {
            _pokeCooldownT = pokeCooldown;
            _pokeAnim = 0f;

            if (hit && _creatureState == CreatureState.OnBeam)
            {
                _creature.Flinch();
                PlaySfx("sword_hit", 0.8f, 0.75f);
                _creature.VoiceSource.PlayOneShot(_hissClip, 0.9f);
                _beamPoked = true;
            }
            else if (hit)
            {
                _hitsThisPerch++;
                _missStreak = 0;
                _creature.Flinch();
                PlaySfx("sword_hit", 0.8f, 0.75f);
                if (_hitsThisPerch < _hitsNeeded)
                {
                    _creature.VoiceSource.PlayOneShot(_hissClip, 0.9f);
                }
                UpdateObjective();
            }
            else
            {
                PlaySfx("sword_whiff", 0.45f, 0.8f);
                // Tek deneme içinde yumuşak kolaylaştırma: ıskaladıkça isabet alanı genişler.
                if (_creatureState == CreatureState.Perched) _missStreak = Mathf.Min(_missStreak + 1, 4);
            }
        }

        private bool CanHitCreature()
        {
            if (_creature == null || mainCamera == null) return false;
            if (!_creature.IsVisible || _creature.IsMoving) return false;
            bool onBeam = _creatureState == CreatureState.OnBeam;
            if (_creatureState != CreatureState.Perched && !onBeam) return false;

            Vector3 camPos = mainCamera.transform.position;
            Vector3 to = _creature.BodyCenter - camPos;
            float d = to.magnitude;
            if (d < 0.01f) return true;
            // Başarısızlık ve ıskalama sayısı arttıkça menzil ve isabet konisi büyür.
            int ease = Mathf.Min(_failures, FailuresForMercy);
            float range = pokeRange + 0.35f + 0.3f * ease + 0.15f * _missStreak;
            if (onBeam)
            {
                // Yüksekte (kiriş): yabanın ucu yukarı uzanır; menzil ve koni geniş, yatay mesafe sınırlı.
                if (FlatDistance(PlayerPos(), _creature.transform.position) > pokeRange + 2.2f + 0.3f * ease) return false;
                range = pokeRange + 3.2f + 0.3f * ease;
                if (d > range) return false;
                return Vector3.Dot(mainCamera.transform.forward, to / d) >= Mathf.Cos(Mathf.Deg2Rad * (38f + 4f * ease));
            }
            if (d > range) return false;

            float halfAngle = Mathf.Clamp(Mathf.Atan2(0.75f, d) * Mathf.Rad2Deg + 6f, 14f, 40f)
                              + 4f * ease + 4f * _missStreak;
            return Vector3.Dot(mainCamera.transform.forward, to / d) >= Mathf.Cos(halfAngle * Mathf.Deg2Rad);
        }

        private int FindLookedFilth()
        {
            if (mainCamera == null || _player == null) return -1;
            Vector3 camPos = mainCamera.transform.position;
            Vector3 camFwd = mainCamera.transform.forward;
            Vector3 pp = PlayerPos();

            int best = -1;
            float bestDot = -1f;
            for (int i = 0; i < _filth.Count; i++)
            {
                FilthData f = _filth[i];
                if (f.Cleaned || f.T == null) continue;
                Vector3 p = f.T.position;
                float flat = FlatDistance(pp, p);
                if (flat > cleanDistance) continue;
                Vector3 to = p - camPos;
                if (to.sqrMagnitude < 0.0001f) continue;
                float dot = Vector3.Dot(camFwd, to.normalized);
                bool ok = dot >= 0.78f || (flat < 0.7f && camFwd.y < -0.45f);
                if (ok && dot > bestDot)
                {
                    bestDot = dot;
                    best = i;
                }
            }
            return best;
        }

        private bool LookingAt(Vector3 target, float maxFlatDistance, float minDot)
        {
            if (mainCamera == null || _player == null) return false;
            if (FlatDistance(PlayerPos(), target) > maxFlatDistance) return false;
            Vector3 to = target - mainCamera.transform.position;
            if (to.sqrMagnitude < 0.0001f) return true;
            return Vector3.Dot(mainCamera.transform.forward, to.normalized) >= minDot;
        }

        // ------------------------------------------------------------------
        // Yaratık yardımcıları
        // ------------------------------------------------------------------

        private bool HasStandingHorse(int except)
        {
            for (int i = 0; i < _horses.Count; i++)
            {
                if (i == except) continue;
                if (!_horses[i].Collapsed && !_horses[i].Collapsing) return true;
            }
            return false;
        }

        /// <summary>Başka, tercihen ayakta bir at seçer; hiç yoksa başka herhangi bir at, o da yoksa aynısı.</summary>
        private int PickNextHorse(int prev)
        {
            List<int> candidates = new List<int>();
            for (int i = 0; i < _horses.Count; i++)
            {
                if (i == prev || _horses[i].Collapsed || _horses[i].Collapsing) continue;
                candidates.Add(i);
            }
            if (candidates.Count == 0)
            {
                for (int i = 0; i < _horses.Count; i++)
                {
                    if (i != prev) candidates.Add(i);
                }
            }
            if (candidates.Count == 0) return Mathf.Max(0, prev);
            return candidates[Random.Range(0, candidates.Count)];
        }

        private int PickBeam(Vector3 from)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < _beams.Count; i++)
            {
                if (i == _lastBeam && _beams.Count > 1) continue;
                float d = (_beams[i] - from).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            _lastBeam = best;
            return best;
        }

        // ------------------------------------------------------------------
        // Arayüz yardımcıları
        // ------------------------------------------------------------------

        /// <summary>Sol üstteki ortak GÖREV panelini o anki aşamaya göre kurar (aşama değişince panel parlar).</summary>
        private void UpdateObjective()
        {
            if (_state == GameState.Ending)
            {
                _lastDetail = null;
                ObjectiveHUD.Set("Karabasan kaçıyor…", "İzle.");
                return;
            }

            string s;
            if (!_hasLantern && !_hasPitchfork) s = "Feneri ve yabayı al";
            else if (!_hasLantern) s = "Feneri al";
            else if (!_hasPitchfork) s = "Yabayı al";
            else if (!_creatureRevealed) s = "Ahırdaki pislik öbeklerini temizle";
            else
            {
                bool cleanDone = _cleaned >= _filth.Count;
                bool kickDone = _kicks >= kicksRequired;
                if (!cleanDone && !kickDone) s = "Karabasanı atlardan kov, ahırı temizle";
                else if (!cleanDone) s = "Kalan pislikleri temizle";
                else if (!kickDone) s = "Karabasanı atlardan kov";
                else s = "Karabasanı son bir kez kov";
            }

            _lastDetail = BuildObjectiveDetail();
            ObjectiveHUD.Set(s, _lastDetail);
        }

        private void UpdateObjectiveMarker()
        {
            if (_state != GameState.Playing || _motherBusy || MissionBriefing.BlocksInput || _leaving)
            {
                ObjectiveMarker.Hide();
                return;
            }
            Vector3 up = Vector3.up * 0.55f;
            if (!_hasLantern && _lantern != null) { ObjectiveMarker.Show(_lanternLookPos + up); return; }
            if (!_hasPitchfork && _pitchfork != null) { ObjectiveMarker.Show(_pitchforkLookPos + up); return; }

            bool cleanDone = _cleaned >= _filth.Count;
            bool kickDone = _kicks >= kicksRequired;
            bool creatureVisible = _creatureRevealed && _creature != null && _creature.IsVisible
                                   && _creatureState != CreatureState.Gone && _creatureState != CreatureState.Hidden;
            if (creatureVisible && (!kickDone || cleanDone) && (cleanDone || _creatureState == CreatureState.Perched))
            {
                ObjectiveMarker.Follow(_creature.transform, Vector3.up * 1.4f);
                return;
            }
            if (!cleanDone)
            {
                int best = -1;
                float bestD = float.MaxValue;
                Vector3 pp = PlayerPos();
                for (int i = 0; i < _filth.Count; i++)
                {
                    if (_filth[i].Cleaned || _filth[i].T == null) continue;
                    float d = FlatDistance(pp, _filth[i].T.position);
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best >= 0) { ObjectiveMarker.Show(_filth[best].T.position + Vector3.up * 1.2f); return; }
            }
            ObjectiveMarker.Hide();
        }

        /// <summary>Yalnız alt satırı (ilerleme + yön ipucu) tazeler; değişmediyse dokunmaz.</summary>
        private void RefreshObjectiveDetail()
        {
            string d = BuildObjectiveDetail();
            if (d == _lastDetail) return;
            _lastDetail = d;
            ObjectiveHUD.SetDetail(d);
        }

        private string BuildObjectiveDetail()
        {
            string interact = GameInput.Hint("E", "X");
            string poke = GameInput.Hint("Sol Tık", "RT");

            if (!_hasLantern || !_hasPitchfork)
            {
                return "Girişin hemen yanında — ona bak ve [" + interact + "] tuşuna bas.";
            }

            bool cleanDone = _cleaned >= _filth.Count;
            bool kickDone = _kicks >= kicksRequired;

            string line = "Temizlenen: " + _cleaned + "/" + _filth.Count;
            if (_creatureRevealed) line += "  •  Kovuldu: " + Mathf.Min(_kicks, kicksRequired) + "/" + kicksRequired;

            if (_creatureRevealed && _creatureState != CreatureState.Gone)
            {
                bool needKick = !kickDone || cleanDone;
                if (_creatureState == CreatureState.Perched && _creatureHorse >= 0 && _creatureHorse < _horses.Count)
                {
                    if (needKick)
                    {
                        line += "\nKarabasan " + _horses[_creatureHorse].Label + " atının sırtında — yanına git, ["
                                + poke + "] ile dürt (" + _hitsThisPerch + "/" + _hitsNeeded + ")";
                    }
                    else
                    {
                        line += "\nKarabasan " + _horses[_creatureHorse].Label + " atının sırtında";
                    }
                }
                else if (_creatureState == CreatureState.OnBeam)
                {
                    line += "\nKarabasan kirişte dinleniyor — temizliğe devam et";
                }
            }

            if (!cleanDone)
            {
                string near = NearestFilthHint();
                if (near != null) line += "\nEn yakın pislik: " + near + "  •  [" + interact + "] basılı tut";
            }
            return line;
        }

        /// <summary>En yakın temizlenmemiş öbeğin mesafesi ve oyuncuya göre yönü ("4 m, sağında").</summary>
        private string NearestFilthHint()
        {
            if (_player == null || mainCamera == null) return null;
            Vector3 pp = PlayerPos();
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < _filth.Count; i++)
            {
                if (_filth[i].Cleaned || _filth[i].T == null) continue;
                float d = FlatDistance(pp, _filth[i].T.position);
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            if (best < 0) return null;
            if (bestD <= cleanDistance) return "tam önünde";

            Vector3 fwd = mainCamera.transform.forward;
            fwd.y = 0f;
            Vector3 to = _filth[best].T.position - pp;
            to.y = 0f;
            string dir = "ileride";
            if (fwd.sqrMagnitude > 0.0001f && to.sqrMagnitude > 0.0001f)
            {
                float a = Vector3.SignedAngle(fwd, to, Vector3.up);
                if (Mathf.Abs(a) <= 35f) dir = "ileride";
                else if (Mathf.Abs(a) >= 135f) dir = "arkanda";
                else dir = a > 0f ? "sağında" : "solunda";
            }
            return Mathf.Max(1, Mathf.RoundToInt(bestD)) + " m, " + dir;
        }

        // ------------------------------------------------------------------
        // Kolaylaşan zorluk
        // ------------------------------------------------------------------

        /// <summary>~3 başarısızlıktan (yığılan at) sonra: tek dürtüş yeter, kalan atlar yığılmaz.</summary>
        private bool MercyMode => _failures >= FailuresForMercy;

        /// <summary>Her yığılan at, sonraki atların korkusunun dolma süresini %60 uzatır.</summary>
        private float EffectiveFearFillSeconds()
        {
            return Mathf.Max(1f, fearFillSeconds) * (1f + 0.6f * Mathf.Min(_failures, FailuresForMercy));
        }

        private int StandingHorseCount()
        {
            int n = 0;
            for (int i = 0; i < _horses.Count; i++)
            {
                if (!_horses[i].Collapsed && !_horses[i].Collapsing) n++;
            }
            return n;
        }

        private static string Inner(string text)
        {
            return "<i>" + text + "</i>";
        }

        private void PlaySfx(string key, float volume, float pitch)
        {
            if (_sfxSource == null) return;
            AudioClip clip = TrainingVisualUtils.GetProceduralSfx(key);
            if (clip == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, volume);
        }

        // ------------------------------------------------------------------
        // Oyuncu çarpışması (FirstPersonController duvarlarla çarpışmaz)
        // ------------------------------------------------------------------

        private bool CanVaultAllowed()
        {
            return _state == GameState.Playing && !_motherBusy && !_leaving && !MissionBriefing.BlocksInput;
        }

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
                Vector3 origin = new Vector3(pos.x, _floorY + PlayerProbeHeight, pos.z);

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
            _lastPlayerPos = resolved;
        }

        // ------------------------------------------------------------------
        // Genel yardımcılar
        // ------------------------------------------------------------------

        /// <summary>
        /// Coroutine'in yönettiği bir altyazı satırının süresi: sol tıkla erken biter (DialogueInput),
        /// geçilirse altyazı asılı kalmaz (sıradaki satır gelir ya da gizlenir).
        /// </summary>
        private IEnumerator LineWait(float seconds)
        {
            DialogueInput.MarkLineActive();
            yield return null;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (DialogueInput.TryConsumeAdvance())
                {
                    if (_hud != null) _hud.HideSubtitle();
                    yield break;
                }
                yield return null;
            }
        }

        private void LockPlayer(bool locked, bool keepCursorHidden = false)
        {
            if (_player == null) return;
            _player.SetInputLocked(locked);
            if (!locked || keepCursorHidden)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private Vector3 PlayerPos()
        {
            return _player != null ? _player.transform.position : _spawn;
        }

        private static Vector3 FlatDir(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static void DisableColliders(Transform t)
        {
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
            }
        }

        private void LeaveGame(bool completed)
        {
            if (_leaving) return;
            _leaving = true;

            if (completed)
            {
                int standing = 0;
                for (int i = 0; i < _horses.Count; i++)
                {
                    if (!_horses[i].Collapsed && !_horses[i].Collapsing) standing++;
                }
                PlayerPrefs.SetInt(PrefsHorsesSaved, standing);
                PlayerPrefs.SetInt(PrefsSawMother, _motherSeen ? 1 : 0);
                PlayerPrefs.Save();
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (completed)
            {
                WakeIntoChapterTwo();
                return;
            }
            MiniGameSession.ReturnToHub();
        }

        // Kâbus bitince Chapter II başlar: altı yıl sonra, şehzadenin odasında sabah (PrinceRoom "ch2_morning").
        private const string PrinceRoomDefResource = "MiniGames/PrinceRoom_Def";
        private const string PrinceRoomSceneFallback = "PrinceRoom_Scene";
        private const string PrinceRoomIdFallback = "prince_room";
        private const string PrinceRoomModeKey = "prince_room_mode";

        private static void WakeIntoChapterTwo()
        {
            string scene = PrinceRoomSceneFallback;
            string id = PrinceRoomIdFallback;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(PrinceRoomDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                id = def.miniGameId;
            }

            // Hikâye hiçbir durumda hub'a düşmez: sahne Build Settings'te yoksa yalnızca uyarılır
            // (MiniGames > Build Settings'i Otomatik Senkronize Et).
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[NightmareStable] Chapter II sahnesi Build Settings'te yok: " + scene
                    + " — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }

            PlayerPrefs.SetString(PrinceRoomModeKey, "ch2_morning");
            PlayerPrefs.Save();
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
        }
    }
}
