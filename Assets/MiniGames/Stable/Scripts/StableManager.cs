using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.Stable
{
    /// <summary>
    /// AHIR — HAYVANLARI SEV (Chapter I açılışı).
    /// Güneşli bir sabah, çiftlik ahırı ve avlusu. Oyuncu atları, tayları, keçileri ve köpekleri sever;
    /// arka köşedeki yem kovasını alıp atlarla taylara yem verir. Bu sırada çiftçi konuşur ve fazla yemden
    /// can çekişen Akça kısrağı gösterir. Konuşma bittikten bir süre sonra bey baba ve iki abi avluya yürüyerek gelir;
    /// oyuncu babanın yanına gidince baba "Ders saati." der, ekran kararır ve Tambur ve Gazel'e geçilir
    /// (hikâye zinciri: Ahır → Tambur ve Gazel → Saklambaç; en sonda hub'da oyuna girilen yere dönülür).
    /// Zorluk yok, başarısızlık yok; hedefler küçük (3 sevme + 2 besleme), kimse takılı kalmaz.
    /// Her şey çalışma zamanında kurulur (mekân: Stable; yoksa StableFallback). Tab / View: hub'a dön.
    /// Sonuç PlayerPrefs: stable_animals_loved (sevilen/beslenen hayvan sayısı), stable_comforted_dying_horse (0/1).
    /// </summary>
    public class StableManager : MonoBehaviour
    {
        public const string LocationName = "Stable";
        public const string PrefsAnimalsLoved = "stable_animals_loved";
        public const string PrefsComfortedDying = "stable_comforted_dying_horse";

        private const string NextDefResource = "MiniGames/TamburGazel_Def";
        private const string NextSceneFallback = "TamburGazel_Scene";
        private const string NextIdFallback = "tambur_gazel";

        private enum Stage
        {
            Intro,
            Free,
            CallToDying,
            DyingScene,
            AfterTalk,
            FamilyArriving,
            GoToFather,
            FatherTalk,
            Leaving
        }

        [Header("Oyuncu (çocuk boyu)")]
        public float eyeHeight = 1.4f;
        public float walkSpeed = 3.2f;
        public float sprintSpeed = 5.2f;

        [Header("Etkileşim")]
        public float interactDistance = 2.3f;
        public int petGoal = 3;
        public int feedGoal = 2;

        [Header("Akış")]
        [Tooltip("Çiftçi, bu kadar hayvanla ilgilenildikten sonra (ya da süre dolunca) can çekişen atı gösterir.")]
        public int caresBeforeDyingHorse = 2;
        public float secondsBeforeDyingHorse = 40f;
        [Tooltip("Çiftçinin konuşması bittikten sonra ailenin gelmesine kadar geçen süre (sn).")]
        public float familyDelaySeconds = 20f;
        [Tooltip("Hayvan görevi bitmediyse aile en fazla bu kadar daha bekler (sn).")]
        public float familyMaxExtraWait = 45f;
        public float fatherTalkDistance = 2.8f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        private const string SpeakerFarmer = "<color=#E9C98B><b>Çiftçi Hasan</b></color>\n";
        private const string SpeakerFather = "<color=#F2A65A><b>Baban</b></color>\n";
        private const string SpeakerElder = "<color=#9FD3A8><b>Büyük Abin</b></color>\n";
        private const string SpeakerMiddle = "<color=#A9B8F0><b>Küçük Abin</b></color>\n";

        private static readonly Color BannerColor = new Color(1f, 0.86f, 0.55f, 1f);

        // Dünya
        private LoadedLocation _loc;
        private Vector3 _spawn;
        private Vector3 _front = Vector3.forward;
        private Vector3 _feedSackPoint;
        private Vector3 _feedSackLook;
        private Vector3 _farmerStart;
        private Vector3 _farmerYard;
        private Vector3 _dyingView;
        private Vector3 _dyingStand;
        private Vector3 _barnDoorInside;
        private Vector3 _barnDoorOutside;
        private bool _hasDoorPoints;
        private Vector3 _fatherSpot, _elderSpot, _middleSpot, _exitPalace;

        private readonly List<StableAnimal> _animals = new List<StableAnimal>();
        private StableAnimal _dying;

        // Figürler
        private StableFigure _farmer;
        private StableFigure _father;
        private StableFigure _elder;
        private StableFigure _middle;
        // Keçe karakter görünümleri (yer tutucu figürlere takılı 2D rig'ler)
        private readonly Dictionary<StableFigure, FeltCharacterView> _felt = new Dictionary<StableFigure, FeltCharacterView>();
        private bool _farmerWatchesPlayer = true;
        private bool _dyingNudge;

        // Oyuncu
        private FirstPersonController _player;
        private Vector3 _lastPlayerPos;
        private float _groundY;
        private float _playRadius = 60f;
        private const float PlayerRadius = 0.3f;
        private const float PlayerProbeHeight = 0.9f;

        // Yem kovası
        private bool _hasBucket;
        private Transform _bucket;
        private float _bucketBlend;
        private float _offerAnim = 1f;
        private static readonly Vector3 BucketHoldPos = new Vector3(0.3f, -0.36f, 0.55f);

        // Ses
        private AudioSource _ambience;
        private AudioSource _sfx;
        private float _ambienceTarget = 0.5f;

        // Durum
        private StableHud _hud;
        private Stage _stage = Stage.Intro;
        private int _petCount;
        private int _fedCount;
        private bool _goalAnnounced;
        private bool _comforted;
        private bool _talking;
        private float _reactionUntil;
        private float _freeStart;
        private float _talkEnd;
        private bool _reactHorse, _reactFoal, _reactGoat, _reactDog, _reactFeed;
        private bool _leaving;
        private bool _sayActive;

        private string _lastObjective;
        private string _lastDetail;
        private float _detailTimer;

        // Ara sahne kamerası
        private bool _camLook;
        private Vector3 _camLookTarget;

        private bool AnimalsDone => _petCount >= petGoal && _fedCount >= feedGoal;
        private bool BusyTalking => _talking || Time.time < _reactionUntil;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            StableFelt.BeginScene();
            LoadWorld();
            ConfigureLighting();
            SetupCamera();
            SetupPlayer();
            SetupBarnLights();
            SetupAnimals();
            SetupFigures();
            SetupAudio();
            ApplyFeltLook();

            _hud = new StableHud();
            _hud.Build();
            _hud.SetFadeImmediate(1f);
            _hud.SetVignetteTarget(0.1f);
            _hud.SetControls(ControlsText());
            // Panel statik; önceki sahneden kalan ofseti sıfırla.
            ObjectiveHUD.TopOffset = 0f;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            StartCoroutine(MainFlow());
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
                _loc = StableFallback.Build(transform);
                Debug.LogWarning("[Stable] Mekan/isaretciler eksik; yedek dunya kullaniliyor.");
            }

            _spawn = Flat(_loc.MarkerPosition("PlayerSpawn"));

            // Ahırın "ön" yönü: arka kapıdaki doğuş noktasından en uzak koridor ışığına (ön kapıya) doğru.
            List<Transform> lights = _loc.FindAllWithPrefix("MK_Light_");
            Transform farLight = null;
            float farD = -1f;
            for (int i = 0; i < lights.Count; i++)
            {
                float d = FlatDistance(lights[i].position, _spawn);
                if (d > farD)
                {
                    farD = d;
                    farLight = lights[i];
                }
            }
            Vector3 fatherMarker = _loc.MarkerPosition("NPC_Father", _spawn + new Vector3(0f, 0f, -29f));
            Vector3 frontDir = farLight != null ? farLight.position - _spawn : fatherMarker - _spawn;
            frontDir.y = 0f;
            _front = frontDir.sqrMagnitude > 0.01f ? frontDir.normalized : Vector3.forward;

            if (farLight != null)
            {
                _barnDoorInside = Flat(farLight.position);
                _barnDoorOutside = _barnDoorInside + _front * 3.5f;
                _hasDoorPoints = true;
            }

            Transform sack = _loc.Marker("FeedSack");
            _feedSackPoint = sack != null ? Flat(sack.position) : _spawn + Quaternion.Euler(0f, -60f, 0f) * _front * 2f;
            Transform sackMesh = _loc.Find("FeedSacks");
            _feedSackLook = sackMesh != null ? RendererCenter(sackMesh) : _feedSackPoint + Vector3.up * 0.5f;

            // Çiftçi başta çuvalların önünde, ahırın arka kısmında çalışıyor.
            _farmerStart = _feedSackPoint + _front * 1.0f;

            _farmerYard = Flat(_loc.MarkerPosition("NPC_Farmer", _spawn + _front * 23f));
            _fatherSpot = Flat(fatherMarker);
            _elderSpot = Flat(_loc.MarkerPosition("NPC_BrotherElder", _fatherSpot - _front * 1f + Side() * 1.6f));
            _middleSpot = Flat(_loc.MarkerPosition("NPC_BrotherMiddle", _fatherSpot - _front * 1f - Side() * 1.6f));
            _exitPalace = Flat(_loc.MarkerPosition("Exit_Palace", _fatherSpot + _front * 13f));

            // Oynanabilir alan sınırı: anahtar noktaların en uzağı + pay (görünmez çit; haritadan çıkmayı önler).
            float far = 0f;
            Vector3[] keyPts = { _farmerYard, _fatherSpot, _elderSpot, _middleSpot, _exitPalace, _feedSackPoint };
            for (int i = 0; i < keyPts.Length; i++) far = Mathf.Max(far, FlatDistance(keyPts[i], _spawn));
            _playRadius = Mathf.Max(30f, far + 6f);
        }

        private static bool IsLocationUsable(LoadedLocation loc)
        {
            if (loc == null || loc.Root == null) return false;
            if (loc.Marker("PlayerSpawn") == null) return false;
            if (loc.Find("Horse_Dying") == null) return false;
            return loc.Find("Horse_01") != null || loc.Find("Goat_01") != null;
        }

        /// <summary>Hikâye gün saati: Chapter I'in ilk adımı (erken sabah, taze ve hafif serin).</summary>
        public const StoryTimeOfDay.Stage TimeOfDay = StoryTimeOfDay.Stage.EarlyMorning;
        private StoryTimeOfDay.Preset _tod;

        /// <summary>Erken sabah (StoryTimeOfDay): alçak güneş, gölgesiz serin dolgu ışığı, üç tonlu ortam ışığı, hafif pus.</summary>
        private void ConfigureLighting()
        {
            _tod = StoryTimeOfDay.Get(TimeOfDay);
            RenderSettings.reflectionIntensity = 0.08f;   // keçe: yansıma yok
            RenderSettings.skybox = null;                 // gök: katmanlı keçe davul (ApplyFeltLook)

            Light sun = null;
            Light[] all = FindObjectsByType<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].type != LightType.Directional) continue;
                if (sun == null) sun = all[i];
                else all[i].enabled = false;
            }
            if (sun == null)
            {
                GameObject sunGo = new GameObject("ST_Sun");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            // Güneş avlu tarafından, alçakça (sabah): ahırın içine kapılardan ve pencerelerden ışık sızar.
            // Sahne kuzeyi, erken sabah güneşi (doğu-güneydoğu) avlu tarafından gelecek biçimde seçildi.
            float frontYaw = Mathf.Atan2(_front.x, _front.z) * Mathf.Rad2Deg;
            float northYaw = frontYaw + 215f - 180f - _tod.Azimuth;
            StoryTimeOfDay.Apply(sun, _tod, northYaw);
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;

            GameObject fillGo = new GameObject("ST_FillLight");
            fillGo.transform.SetParent(transform, false);
            fillGo.transform.rotation = Quaternion.Euler(30f, frontYaw - 30f, 0f);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            StoryTimeOfDay.ApplyFill(fill, _tod);
            fill.shadows = LightShadows.None;

            // Keçe ışığı: sabah güneşi bir tık daha sıcak, dolgu daha az mavi; ortam hafif sıcak, alt yüzler kararmasın.
            sun.color = Color.Lerp(sun.color, new Color(1f, 0.88f, 0.72f, 1f), 0.25f);
            fill.color = Color.Lerp(fill.color, new Color(0.92f, 0.92f, 0.95f, 1f), 0.5f);
            StableFelt.Ambient(new Color(0.48f, 0.465f, 0.44f, 1f), 1.32f, 0.56f);
            if (RenderSettings.fog) RenderSettings.fogDensity *= 0.7f;
            _sun = sun;
        }

        private Light _sun;
        private UnityEngine.Rendering.Volume _postFx;

        /// <summary>
        /// KEÇE DİORAMA: mekân ve bütün nesneler mat keçe olur, gök katmanlı keçe davul, yumuşak gölge, keçe post-process,
        /// yalak/kuyu/çuvallarda dikiş izleri. Sahne kurulduktan sonra (Start sonunda) bir kez çağrılır.
        /// </summary>
        private void ApplyFeltLook()
        {
            FeltWorld.Options opt = new FeltWorld.Options { tint = new Color(1f, 0.99f, 0.97f, 1f) };
            StableFelt.FeltifyScene(opt, 0.7f);

            FeltWorld.SoftenLights(0.52f, 0.08f);
            if (_sun != null) _sun.shadowStrength = 0.52f;
            StableFelt.TunePostFx(_postFx, -6f, 3f, 0.26f, 0.25f, new Color(1f, 0.985f, 0.96f, 1f));

            Bounds area = StableFelt.AreaBounds(_loc != null && _loc.Root != null ? _loc.Root.transform : transform);
            StableFelt.BuildSkyDrum(area, _tod, mainCamera, mainCamera != null ? mainCamera.farClipPlane * 0.8f : 170f, 11);

            Physics.SyncTransforms();
            Color cream = new Color(0.93f, 0.88f, 0.76f);
            Transform trough = _loc.Find("Trough");
            StableFelt.Stitches st = new StableFelt.Stitches(null);
            StableFelt.TopRect(st, trough, 0.05f);
            st.Build("Kece_Dikis_Yalak", StableFelt.ThreadFor(trough, cream));
            Transform well = _loc.Find("Well");
            st = new StableFelt.Stitches(null);
            StableFelt.TopCircle(st, well, 0.06f);
            st.Build("Kece_Dikis_Kuyu", StableFelt.ThreadFor(well, cream));
            Transform sacks = _loc.Find("FeedSacks");
            st = new StableFelt.Stitches(null);
            StableFelt.TopRect(st, sacks, 0.07f);
            st.Build("Kece_Dikis_Cuval", StableFelt.ThreadFor(sacks, cream));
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
            if (RenderSettings.skybox != null)
            {
                mainCamera.clearFlags = CameraClearFlags.Skybox;
            }
            else
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = StoryTimeOfDay.Get(TimeOfDay).SkyColor;
            }
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.farClipPlane = 220f;
            mainCamera.fieldOfView = 70f;
            _postFx = StoryTimeOfDay.ApplyPostFx(mainCamera, StoryTimeOfDay.Get(TimeOfDay));
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("ST_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = FirstPersonController.StoryJumpVelocity;

            float yaw = Mathf.Atan2(_front.x, _front.z) * Mathf.Rad2Deg;
            _player.Initialize(mainCamera, _spawn, yaw);
            _lastPlayerPos = _player.transform.position;
            _groundY = _player.transform.position.y;
            // Açılış kararması: yalnızca "yerleşme" kilidi; sol tıkla geri alınabilir (yumuşak).
            LockPlayer(true, true, true);
        }

        /// <summary>Ahırın içi çatı altında kalır: koridordaki işaretçilere sıcak, gölgesiz fener ışıkları.</summary>
        private void SetupBarnLights()
        {
            Transform root = new GameObject("ST_BarnLights").transform;
            root.SetParent(transform, false);
            List<Transform> markers = _loc.FindAllWithPrefix("MK_Light_");
            for (int i = 0; i < markers.Count; i++)
            {
                GameObject go = new GameObject("ST_BarnLight_" + (i + 1).ToString("00"));
                go.transform.SetParent(root, false);
                go.transform.position = markers[i].position;
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.84f, 0.62f, 1f);
                // Sabah: fenerler kısık (ahırın içi yine de çatı altında, biraz ışık ister).
                l.intensity = 1.15f * StoryTimeOfDay.LampFactor(StoryTimeOfDay.Get(TimeOfDay), 0.7f);
                l.range = 7f;
                l.shadows = LightShadows.None;
            }
        }

        private void SetupAnimals()
        {
            AddAnimal("Horse_01", StableAnimalKind.Horse, "Doru");
            AddAnimal("Horse_02", StableAnimalKind.Horse, "Yağız");
            AddAnimal("Horse_03", StableAnimalKind.Horse, "Kır");
            AddAnimal("Horse_04", StableAnimalKind.Horse, "Al");
            AddAnimal("Foal_01", StableAnimalKind.Foal, "Pamuk");
            AddAnimal("Foal_02", StableAnimalKind.Foal, "Kömür");
            AddAnimal("Goat_01", StableAnimalKind.Goat, "Sakız");
            AddAnimal("Goat_02", StableAnimalKind.Goat, "Karakız");
            AddAnimal("Goat_03", StableAnimalKind.Goat, "Kınalı");
            AddAnimal("Dog_01", StableAnimalKind.Dog, "Aslan");
            AddAnimal("Dog_02", StableAnimalKind.Dog, "Karabaş");

            Transform dying = _loc.Find("Horse_Dying");
            Transform view = _loc.Marker("View_Horse_Dying");
            if (dying != null)
            {
                _dyingView = view != null ? Flat(view.position) : Flat(dying.position) + _front * 2.5f;
                Vector3 fwd = _dyingView - dying.position;
                _dying = StableAnimal.Attach(dying, StableAnimalKind.Dying, "Akça", fwd);
            }
            else
            {
                _dyingView = _spawn + _front * 8f;
            }
            // Çiftçi bakış noktasının biraz önünde (ön kapı tarafında) durur; oyuncu arkadan gelince ikisi de görünür.
            _dyingStand = _dyingView + _front * 1.0f;

            SetupFeltAnimals();
        }

        // ------------------------------------------------------------------
        // Keçe atlar ve taylar (2D, yandan çizim)
        // ------------------------------------------------------------------

        /// <summary>
        /// Atlar ve taylar yandan çizilmiş 2D keçe rig'ler: bölmede koridora YAN dönük, başları koridora doğru
        /// ~25° çapraz durur (kameraya dönmez; önden bakınca da yanları görünür). 3D modeller gizlenir, StableAnimal'ın
        /// bakış/nefes hareketi rig'e de geçer. Bölme 3 m, at ~2.3 m: ara duvarlara taşmaz.
        /// Renkler adlara göre: Doru → kahve, Al → açık kahve, Kır → beyaz, Yağız → koyu; tay Pamuk → beyaz, Kömür → koyu.
        /// Sahnede yeri olmayan iki tay çizimi (açık kahve, kahve) boş R3 bölmesine yeni tay olarak eklenir.
        /// </summary>
        private void SetupFeltAnimals()
        {
            Vector3 aisle = AisleDirection();
            StableAnimal lastFoal = null;
            for (int i = 0; i < _animals.Count; i++)
            {
                StableAnimal a = _animals[i];
                switch (a.Label)
                {
                    case "Doru": AttachFeltHorse(a, FeltCharacterId.At2, HorseHeadTop, aisle); break;
                    case "Yağız": AttachFeltHorse(a, FeltCharacterId.At4, HorseHeadTop, -aisle); break;
                    case "Kır": AttachFeltHorse(a, FeltCharacterId.At3, HorseHeadTop, -aisle); break;
                    case "Al": AttachFeltHorse(a, FeltCharacterId.At1, HorseHeadTop, aisle); break;
                    // taylar açık kapı aralığında (+koridor yönü); başları kapıdan dışarı baksın
                    case "Pamuk": AttachFeltHorse(a, FeltCharacterId.Tay3, FoalHeadTop, aisle); lastFoal = a; break;
                    case "Kömür": AttachFeltHorse(a, FeltCharacterId.Tay4, FoalHeadTop, aisle); lastFoal = a; break;
                    // avludaki keçiler: tek keçi çizimi, adlarına göre ton (Sakız beyaz, Karakız kara, Kınalı kınalı/kahve)
                    case "Sakız": AttachFeltYardAnimal(a, FeltCharacterId.Keci, GoatHeadTop, Color.white); break;
                    case "Karakız": AttachFeltYardAnimal(a, FeltCharacterId.Keci, GoatHeadTop, new Color(0.32f, 0.3f, 0.29f)); break;
                    case "Kınalı": AttachFeltYardAnimal(a, FeltCharacterId.Keci, GoatHeadTop, new Color(0.85f, 0.58f, 0.38f)); break;
                    // köpekler: Aslan sarı/kahve, Karabaş kara
                    case "Aslan": AttachFeltYardAnimal(a, FeltCharacterId.Kopek, DogHeadTop, new Color(0.9f, 0.74f, 0.5f)); break;
                    case "Karabaş": AttachFeltYardAnimal(a, FeltCharacterId.Kopek, DogHeadTop, new Color(0.35f, 0.33f, 0.32f)); break;
                }
            }

            // Yeni taylar: Kömür'ün bölmesinden (R2) bir sonraki boş bölme (R3, kapısı açık).
            StableAnimal komur = FindAnimal("Kömür") ?? lastFoal;
            if (komur != null)
            {
                Vector3 basePos = komur.transform.position + aisle * StallPitch;
                AddFeltFoal("Foal_03", "Fındık", FeltCharacterId.Tay1, basePos, komur.Forward, aisle, FoalHeadTop);
                // ikincisi biraz daha içeride ve geride: yarım panelin arkasından başını uzatır
                AddFeltFoal("Foal_04", "Tarçın", FeltCharacterId.Tay2, basePos - aisle * 0.85f - komur.Forward * 0.6f,
                    komur.Forward, aisle, FoalHeadTop * 0.93f);
            }

            // Can çekişen Akça: samanda yatıyor (bacaklar kıvrık), yanı koridora dönük.
            if (_dying != null)
            {
                Vector3 viewer = _dyingView - _dying.transform.position;
                FeltCharacterView v = FeltCharacters.AttachSideways(_dying.transform, FeltCharacterId.At3, HorseHeadTop,
                    viewer, aisle, 8f, 0.25f, 0f);
                if (v != null)
                {
                    v.autoWalk = false;
                    v.SetAnimalBase(FeltAnimalMode.Lying);
                    v.SetBrightness(BarnBrightness * 0.92f);
                    _feltAnimals[_dying] = v;
                }
            }
        }

        private const float HorseHeadTop = 2.15f;   // kulak ucu (3D at ~2.4 m; insanlar 1.6-1.9 m)
        private const float FoalHeadTop = 1.4f;
        private const float StallPitch = 3f;        // bölmeler arası (Stable.py STALL_W)
        private const float BarnBrightness = 0.88f; // ahır içi loş: ışıksız keçe parlamasın

        private readonly Dictionary<StableAnimal, FeltCharacterView> _feltAnimals = new Dictionary<StableAnimal, FeltCharacterView>();

        private void AttachFeltHorse(StableAnimal a, FeltCharacterId id, float headTop, Vector3 headAlong)
        {
            // Merkez bölmenin ortasından koridora doğru biraz öne: baş yarım kapının üstünden koridora uzanır.
            float forward = id >= FeltCharacterId.Tay1 ? 0.15f : 0.55f;
            FeltCharacterView v = FeltCharacters.AttachSideways(a.transform, id, headTop, a.Forward, headAlong, 25f, forward, 0f);
            if (v == null) return;
            v.SetBrightness(BarnBrightness);
            _feltAnimals[a] = v;
        }

        private const float GoatHeadTop = 0.95f;    // keçi boynuz/kulak ucu (FocusPoint 0.85 m)
        private const float DogHeadTop = 0.75f;     // köpek kulak ucu (FocusPoint 0.62 m)
        private const float YardBrightness = 0.95f; // avlu açık hava ama sabahın erken saati

        /// <summary>
        /// Avludaki keçi/köpek: kameraya dönen (billboard) keçe rig, başı hayvanın baktığı yöne aynalanır.
        /// FBX modelin kendi ileri ekseni StableAnimal.Forward ile aynı olmayabilir (yedek dünyada dik); bu yüzden
        /// rig, host'un altında ileri ekseni Forward'a hizalı bir pivota takılır — StableAnimal'ın oyuncuya dönüşü,
        /// zıplaması ve kıpırtısı pivotla birlikte rig'e geçer. 3D model elle gizlenir (pivotun dışında kalıyor).
        /// </summary>
        private void AttachFeltYardAnimal(StableAnimal a, FeltCharacterId id, float headTop, Color tint)
        {
            Transform pivot = new GameObject("Kece_Pivot").transform;
            pivot.SetParent(a.transform, false);
            pivot.rotation = Quaternion.LookRotation(a.Forward, Vector3.up);
            FeltCharacterView v = FeltCharacters.AttachAnimal(pivot, id, headTop);
            if (v == null)
            {
                Destroy(pivot.gameObject);
                return;
            }
            foreach (Renderer r in a.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null && !r.transform.IsChildOf(pivot)) r.enabled = false;
            }
            v.SetTint(tint);
            v.SetBrightness(YardBrightness);
            _feltAnimals[a] = v;
        }

        private void AddFeltFoal(string objectName, string label, FeltCharacterId id, Vector3 pos, Vector3 forward,
            Vector3 headAlong, float headTop)
        {
            GameObject go = new GameObject(objectName);
            go.transform.SetParent(transform, true);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            StableAnimal a = StableAnimal.Attach(go.transform, StableAnimalKind.Foal, label, forward);
            _animals.Add(a);
            AttachFeltHorse(a, id, headTop, headAlong);
        }

        private StableAnimal FindAnimal(string label)
        {
            for (int i = 0; i < _animals.Count; i++) if (_animals[i].Label == label) return _animals[i];
            return null;
        }

        /// <summary>Koridor boyunca yön (bölmelerin dizildiği eksen): aynı sıradaki iki atın arasından.</summary>
        private Vector3 AisleDirection()
        {
            StableAnimal a = FindAnimal("Kır"), b = FindAnimal("Al");
            if (a == null || b == null) { a = FindAnimal("Doru"); b = FindAnimal("Yağız"); }
            Vector3 d = a != null && b != null ? b.transform.position - a.transform.position : Vector3.zero;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = _front;   // yedek: oyuncunun ileri yönü koridor boyunca
            return d.normalized;
        }

        private FeltCharacterView FeltAnimalOf(StableAnimal a)
        {
            FeltCharacterView v;
            return a != null && _feltAnimals.TryGetValue(a, out v) ? v : null;
        }

        private void AddAnimal(string objectName, StableAnimalKind kind, string label)
        {
            Transform t = _loc.Find(objectName);
            if (t == null) return;
            Transform feed = _loc.Marker("Feed_" + objectName);
            Vector3 fwd = feed != null ? feed.position - t.position : _spawn - t.position;
            _animals.Add(StableAnimal.Attach(t, kind, label, fwd));
        }

        private void SetupFigures()
        {
            Transform root = new GameObject("ST_People").transform;
            root.SetParent(transform, false);

            _farmer = StableFigure.Create("Farmer", StableFigureStyle.Farmer, _farmerStart, root);
            _farmer.FacePoint(_spawn, true);

            Vector3 inDir = FlatDir(_exitPalace, _fatherSpot);
            Vector3 side = Vector3.Cross(Vector3.up, inDir).normalized;
            _father = StableFigure.Create("Father", StableFigureStyle.Lord, _exitPalace, root);
            _elder = StableFigure.Create("BrotherElder", StableFigureStyle.ElderBrother, _exitPalace - inDir * 1.3f - side * 0.9f, root);
            _middle = StableFigure.Create("BrotherMiddle", StableFigureStyle.YoungerBrother, _exitPalace - inDir * 1.5f + side * 0.9f, root);
            _father.FacePoint(_fatherSpot, true);
            _elder.FacePoint(_elderSpot, true);
            _middle.FacePoint(_middleSpot, true);

            // 3D yer tutucuların yerine keçe karakterler: çiftçi Hasan → Buyuk, bey baba → Baba,
            // büyük abi → Abi1, küçük abi → Abi2 (boy = yer tutucunun boyu)
            AttachFelt(_farmer, FeltCharacterId.Buyuk);
            AttachFelt(_father, FeltCharacterId.Baba);
            AttachFelt(_elder, FeltCharacterId.Abi1);
            AttachFelt(_middle, FeltCharacterId.Abi2);

            _father.gameObject.SetActive(false);
            _elder.gameObject.SetActive(false);
            _middle.gameObject.SetActive(false);
        }

        private void SetupAudio()
        {
            _ambience = gameObject.AddComponent<AudioSource>();
            _ambience.clip = StableAudio.Ambience;
            _ambience.loop = true;
            _ambience.spatialBlend = 0f;
            _ambience.volume = 0f;
            _ambience.Play();

            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------

        private IEnumerator MainFlow()
        {
            _stage = Stage.Intro;

            // Nasıl oynanır kartı: kapanana kadar oyun durur.
            yield return MissionBriefing.ShowAndWait(
                "AHIR — HAYVANLARI SEV",
                "Güneşli bir sabah, çiftliğin ahırındasın. Atlar, taylar, keçiler ve köpekler seni bekliyor.",
                new[]
                {
                    "Bir hayvana yaklaş, ona bak ve " + GameInput.Hint("E", "X") + " tuşuyla <b>sev</b>. Hepsini sevebilirsin: at, tay, keçi, köpek.",
                    "Arka köşedeki çuvalların yanından <b>yem kovasını</b> al; atlara ve taylara yaklaşıp " + GameInput.Hint("E", "X") + " ile <b>yem ver</b>.",
                    "Hedef küçük: " + petGoal + " hayvan sev, " + feedGoal + " at ya da tay besle. Acele yok, zorluk yok.",
                    "Çiftçi Hasan'ı dinle. Sonra ailen gelecek; görev panelini (sol üst) takip et."
                },
                GameInput.Hint(
                    "WASD: Yürü  •  Fare: Bak  •  Shift: Koş  •  E: Sev / Yem ver / Al  •  H: Bu kart  •  Tab: Çıkış",
                    "Sol Çubuk: Yürü  •  Sağ Çubuk: Bak  •  L3 / B: Koş  •  X: Sev / Yem ver / Al  •  Menu: Bu kart  •  View: Çıkış"));

            _hud.FadeTo(0f, 2.2f);
            yield return new WaitForSeconds(0.8f);
            LockPlayer(false);
            _stage = Stage.Free;
            _freeStart = Time.time;
            UpdateObjective();

            // Çiftçinin karşılaması
            _talking = true;
            yield return Say(_farmer, SpeakerFarmer + "Hayırlı sabahlar şehzadem! Hayvanlar seni gördü mü, yerlerinde duramaz olurlar.", 4.6f);
            _farmer.Point(2.6f);
            FeltCharacterView farmerFelt = FeltOf(_farmer);
            if (farmerFelt != null) farmerFelt.Wave(2.6f);
            yield return Say(_farmer, SpeakerFarmer + "Yem kovası şu çuvalların yanında. Atlara, taylara birer avuç ver; keçilerle köpekler de avluda seni bekler.", 5.6f);
            _talking = false;

            // Oyuncu can çekişen atı görünce çiftçi kendiliğinden gelir. Hiç bakmazsa, diğer işlerden sonra
            // görev paneli nazikçe atı işaret eder; yine de gelişmezse çiftçi yine de yanına gelir.
            float nudgeAt = -1f;
            while (true)
            {
                bool ready = _petCount + _fedCount >= caresBeforeDyingHorse || Time.time - _freeStart >= secondsBeforeDyingHorse;
                if (ready && nudgeAt < 0f)
                {
                    nudgeAt = Time.time;
                    _dyingNudge = true;
                    _hud.ShowToast("Ahırın içinde yerde yatan bir at var…", 3.4f);
                    UpdateObjective();
                }
                if (!BusyTalking)
                {
                    bool forced = nudgeAt >= 0f && Time.time - nudgeAt >= 60f;
                    if (forced || CanSeeDyingHorse()) break;
                }
                yield return null;
            }
            yield return DyingHorseSequence();

            // Konuşma bitti: bir süre hayvanlarla oynanır, sonra aile gelir.
            while (true)
            {
                float since = Time.time - _talkEnd;
                if (since >= familyDelaySeconds && (AnimalsDone || since >= familyDelaySeconds + familyMaxExtraWait) && !BusyTalking) break;
                yield return null;
            }
            yield return FamilySequence();
        }

        private IEnumerator DyingHorseSequence()
        {
            // Oyuncu can çekişen atı görünce çiftçi kendiliğinden yanına gelir (çağırmak gerekmez).
            _dyingNudge = false;
            _farmerWatchesPlayer = true;
            _stage = Stage.CallToDying;
            UpdateObjective();

            float approachStart = Time.time;
            float repath = 0f;
            _farmer.Point(1.2f);
            _hud.ShowSubtitle(SpeakerFarmer + "Ah… sen de gördün demek.", 2.6f);
            StartCoroutine(MouthFor(_farmer, 2.6f));
            while (Time.time - approachStart < 14f)
            {
                float dist = FlatDistance(PlayerPos(), _farmer.transform.position);
                if (dist <= 2.3f) break;
                repath -= Time.deltaTime;
                if (repath <= 0f)
                {
                    repath = 0.5f;
                    Vector3 pp = PlayerPos();
                    Vector3 toFarmer = FlatDir(pp, _farmer.transform.position);
                    List<Vector3> path = new List<Vector3>();
                    // Çiftçi ahırın arka köşesindeyse önce koridora çıkar.
                    Vector3 corridor = _spawn + _front * Vector3.Dot(_farmer.transform.position - _spawn, _front);
                    if (FlatDistance(corridor, _farmer.transform.position) > 0.6f
                        && FlatDistance(corridor, pp) < FlatDistance(_farmer.transform.position, pp))
                    {
                        path.Add(corridor);
                    }
                    path.Add(pp + toFarmer * 1.8f);
                    _farmer.WalkPath(path, 1.7f);
                }
                yield return null;
            }
            _farmer.WalkPath(new List<Vector3>(), 1f);
            _farmer.SetLookAt(true, PlayerPos());

            // Hüzünlü an
            _stage = Stage.DyingScene;
            _talking = true;
            UpdateObjective();
            _hud.SetVignetteTarget(0.5f);
            _ambienceTarget = 0.18f;
            Vector3 horsePoint = _dying != null ? _dying.BodyCenter : _dyingView;
            _farmer.Point(1.6f);
            _hud.ShowToast(GameInput.Hint("İstersen başını okşayabilirsin [E]", "İstersen başını okşayabilirsin [X]"), 3.2f);

            yield return Say(_farmer, SpeakerFarmer + "Görüyorsun ya şehzadem… fazla yem yemiş zavallı.", 4.4f);
            _farmer.SetLookAt(true, horsePoint);
            yield return Say(_farmer, SpeakerFarmer + "Akça kısrak bu. Dün gece biri yem ambarının kapısını açık bırakmış.", 5.0f);
            yield return Say(_farmer, SpeakerFarmer + "Sabaha dek yemiş de yemiş… Karnı davul gibi şişti. Kalkamıyor artık.", 5.2f);
            yield return Say(null, Inner("Nefesi… ne kadar ağır."), 3.2f);
            _farmer.SetLookAt(true, PlayerPos());
            yield return Say(_farmer, SpeakerFarmer + "Hayvan doyduğunu bilmez şehzadem. Fazlası ona zehirdir; ölçüyü bilen biz olmalıyız.", 5.6f);
            _farmer.SetLookAt(true, horsePoint);
            yield return Say(_farmer, SpeakerFarmer + "Elimizden geleni yaptık. Gerisi Allah'a kalmış.", 4.2f);
            if (_comforted)
            {
                yield return Say(_farmer, SpeakerFarmer + "Senin elini tanıdı ama. Gördün mü, gözünü açtı.", 3.8f);
            }
            _farmer.SetLookAt(true, PlayerPos());
            yield return Say(_farmer, SpeakerFarmer + "Hadi, sen ötekilerle ilgilen. Onlar seni güler yüzle görsün; hayvan insanın kederini anlar.", 5.6f);

            // Ortama dönüş
            _hud.SetVignetteTarget(0.1f);
            _ambienceTarget = 0.5f;

            List<Vector3> toYard = new List<Vector3>();
            if (_hasDoorPoints)
            {
                toYard.Add(_barnDoorInside);
                toYard.Add(_barnDoorOutside);
            }
            toYard.Add(_farmerYard);
            _farmer.SetLookAt(false, Vector3.zero);
            _farmer.WalkPath(toYard, 1.3f);
            _farmerWatchesPlayer = true;

            _talkEnd = Time.time;
            _stage = Stage.AfterTalk;
            _talking = false;
            UpdateObjective();
        }

        private IEnumerator FamilySequence()
        {
            _stage = Stage.FamilyArriving;
            _talking = true;

            _father.gameObject.SetActive(true);
            _elder.gameObject.SetActive(true);
            _middle.gameObject.SetActive(true);
            _father.WalkTo(_fatherSpot, 1.25f);
            _elder.WalkTo(_elderSpot, 1.25f);
            _middle.WalkTo(_middleSpot, 1.3f);

            PlaySfx(StableAudio.Nicker, 0.35f, 0.9f);
            _hud.ShowBanner("Baban geldi", BannerColor, 3.2f);
            UpdateObjective();
            yield return Say(_farmer, SpeakerFarmer + "Şehzadem! Avluya bak — beyim geliyor, abilerin de yanında!", 4.4f);
            _talking = false;

            while (_father.IsWalking) yield return null;
            _stage = Stage.GoToFather;
            UpdateObjective();

            while (FlatDistance(PlayerPos(), _father.transform.position) > fatherTalkDistance) yield return null;

            // Babayla konuşma
            _stage = Stage.FatherTalk;
            _talking = true;
            UpdateObjective();
            _hud.SetPrompt(null);
            LockPlayer(true, true);
            _camLook = true;

            _farmer.SetLookAt(true, _father.transform.position);
            _camLookTarget = _father.HeadPosition;
            yield return Say(_father, SpeakerFather + "Demek buradasın. Yine atların, keçilerin arasında.", 4.2f);
            _camLookTarget = _elder.HeadPosition;
            yield return Say(_elder, SpeakerElder + "Atlar onu bizden çok seviyor baba, ne yapsın.", 3.8f);
            _camLookTarget = _middle.HeadPosition;
            yield return Say(_middle, SpeakerMiddle + "Keçiler de! Büyüyünce keçi çobanı olur bu.", 3.6f);
            _camLookTarget = _father.HeadPosition;
            yield return Say(_father, SpeakerFather + "Ders saati.", 3.0f);
            yield return Say(_father, SpeakerFather + "Lala seni bekliyor. Üstünü başını silk de geç kalma.", 4.2f);

            // Arkadan atlar kişner; ekran kararır.
            _stage = Stage.Leaving;
            SaveResults();
            ObjectiveHUD.Hide();
            PlaySfx(StableAudio.Nicker, 0.45f, 1.0f);
            _hud.FadeTo(1f, 1.8f);
            _ambienceTarget = 0f;
            yield return new WaitForSeconds(1.1f);
            yield return Say(null, Inner("Arkamdan atlar kişnedi."), 2.2f);
            GoToNextMiniGame();
        }

        private IEnumerator Say(StableFigure who, string text, float seconds)
        {
            if (_hud != null) _hud.ShowSubtitle(text, seconds);
            if (who != null) who.Nod(Mathf.Min(1.2f, seconds * 0.4f));
            FeltCharacterView felt = FeltOf(who);
            if (felt != null) felt.SetTalking(true);
            _sayActive = true;
            yield return DialogueInput.Wait(seconds);
            _sayActive = false;
            if (felt != null) felt.SetTalking(false);
            // Satır geçildiyse altyazı asılı kalmasın (sıradaki satır aynı karede yenisini gösterir).
            if (_hud != null) _hud.HideSubtitle();
        }

        /// <summary>Say dışındaki kısa replikler için konuşan keçe karakterin ağzını süre boyunca oynatır.</summary>
        private IEnumerator MouthFor(StableFigure who, float seconds)
        {
            FeltCharacterView felt = FeltOf(who);
            if (felt == null) yield break;
            felt.SetTalking(true);
            yield return new WaitForSeconds(seconds);
            if (!_sayActive) felt.SetTalking(false);
        }

        /// <summary>
        /// Say dışında gösterilen serbest altyazılar (çiftçinin kısa tepkileri, iç ses, "Ah… sen de gördün"):
        /// ekrandayken sol tık altyazıyı kapatır ve tepki bekleyişini bitirir.
        /// </summary>
        private void UpdateFreeSubtitleSkip()
        {
            if (_sayActive || _hud == null || !_hud.SubtitleVisible) return;
            if (DialogueInput.TryConsumeAdvance())
            {
                _hud.HideSubtitle();
                _reactionUntil = 0f;
            }
        }

        /// <summary>Yer tutucu figüre keçe rig takar (başın üstü = figürün boyu).</summary>
        private void AttachFelt(StableFigure figure, FeltCharacterId id)
        {
            if (figure == null) return;
            FeltCharacterView view = FeltCharacters.Attach(figure.transform, id, figure.Height);
            if (view != null) _felt[figure] = view;
        }

        private FeltCharacterView FeltOf(StableFigure figure)
        {
            FeltCharacterView view;
            if (figure != null && _felt.TryGetValue(figure, out view) && view != null) return view;
            return null;
        }

        /// <summary>Can çekişen at görüş alanında mı? (yakın ya da ~9 m içinde, ona bakıyor ve araya engel girmiyor)</summary>
        private bool CanSeeDyingHorse()
        {
            if (_dying == null || mainCamera == null || _player == null) return false;
            Vector3 target = _dying.BodyCenter;
            Vector3 camPos = mainCamera.transform.position;
            if (FlatDistance(PlayerPos(), target) <= 3.0f) return true;
            Vector3 to = target - camPos;
            float d = to.magnitude;
            if (d > 9.5f || d < 0.01f) return false;
            if (Vector3.Dot(mainCamera.transform.forward, to / d) < 0.85f) return false;
            RaycastHit hit;
            if (Physics.Linecast(camPos, target, out hit, ~0, QueryTriggerInteraction.Ignore) && hit.distance < d - 1.3f) return false;
            return true;
        }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_leaving) return;
            float dt = Time.deltaTime;
            bool inputBlocked = MissionBriefing.BlocksInput;

            if (!inputBlocked && GameInput.ExitPressed)
            {
                LeaveToHub();
                return;
            }

            bool canInteract = !inputBlocked && _stage != Stage.Intro && _stage != Stage.FatherTalk && _stage != Stage.Leaving;
            if (canInteract) UpdateInteraction();
            else if (_hud != null) _hud.SetPrompt(null);

            UpdateAttention();
            if (!inputBlocked) UpdateFreeSubtitleSkip();

            if (_stage != Stage.Intro && _stage != Stage.Leaving)
            {
                _detailTimer -= Time.unscaledDeltaTime;
                if (_detailTimer <= 0f)
                {
                    _detailTimer = 0.25f;
                    UpdateObjective();
                }
            }

            if (_ambience != null)
            {
                _ambience.volume = Mathf.MoveTowards(_ambience.volume, _ambienceTarget, dt * 0.35f);
            }

            if (_hud != null) _hud.Tick(dt);
        }

        private void LateUpdate()
        {
            ResolvePlayerCollision();
            UpdateBucket(Time.deltaTime);
            UpdateCutsceneCamera(Time.deltaTime);
        }

        private void UpdateInteraction()
        {
            bool fDown = GameInput.InteractPressed;
            string interact = GameInput.Hint("[E]", "[X]");
            string prompt = null;

            // Can çekişen atı okşamak (yalnızca çiftçi gösterdikten sonra, isteğe bağlı)
            bool dyingAvailable = _dying != null && (_stage == Stage.DyingScene || _stage == Stage.AfterTalk
                                                     || _stage == Stage.FamilyArriving || _stage == Stage.GoToFather);
            if (dyingAvailable && LookingAt(_dying.BodyCenter, 3.0f, 0.8f))
            {
                prompt = interact + " Başını okşa — " + _dying.Label;
                if (fDown && !_dying.IsBusy) ComfortDying();
            }
            else if (!_hasBucket && LookingAt(_feedSackLook, 2.4f, 0.72f))
            {
                prompt = interact + " Yem kovasını al";
                if (fDown) PickBucket();
            }
            else
            {
                StableAnimal a = FindLookedAnimal();
                if (a != null)
                {
                    bool feed = a.CanBeFed && !a.Fed && _hasBucket;
                    if (feed)
                    {
                        prompt = interact + " Yem ver — " + a.Label;
                    }
                    else
                    {
                        prompt = interact + " Sev — " + a.Label;
                        if (a.CanBeFed && !a.Fed && !_hasBucket && _fedCount < feedGoal) prompt += "   <size=70%>(yem için kovayı al)</size>";
                    }
                    if (fDown && !a.IsBusy)
                    {
                        if (feed) FeedAnimal(a);
                        else PetAnimal(a);
                    }
                }
            }

            _hud.SetPrompt(prompt);
        }

        /// <summary>Yakındaki hayvanlar oyuncuya döner; çiftçi ve (gelmişse) aile oyuncuyu izler.</summary>
        private void UpdateAttention()
        {
            Vector3 pp = PlayerPos();
            for (int i = 0; i < _animals.Count; i++)
            {
                StableAnimal a = _animals[i];
                bool near = FlatDistance(pp, a.FocusPoint) < 4.5f && _stage != Stage.Intro;
                a.SetAttention(near, pp);
            }

            if (_farmer != null && _farmerWatchesPlayer && !_farmer.IsWalking && _stage != Stage.FatherTalk && _stage != Stage.Leaving)
            {
                bool near = FlatDistance(pp, _farmer.transform.position) < 9f;
                _farmer.SetLookAt(near, pp);
            }

            if (_stage == Stage.GoToFather || _stage == Stage.FatherTalk)
            {
                if (!_father.IsWalking) _father.SetLookAt(true, pp);
                if (!_elder.IsWalking) _elder.SetLookAt(true, pp);
                if (!_middle.IsWalking) _middle.SetLookAt(true, pp);
            }
        }

        private void UpdateBucket(float dt)
        {
            if (!_hasBucket || _bucket == null) return;
            _bucketBlend = Mathf.MoveTowards(_bucketBlend, 1f, dt / 0.35f);
            if (_offerAnim < 1f) _offerAnim = Mathf.Min(1f, _offerAnim + dt / 0.7f);
            float e = Mathf.SmoothStep(0f, 1f, _bucketBlend);
            float offer = Mathf.Sin(Mathf.PI * _offerAnim);
            float t = Time.time;
            Vector3 sway = new Vector3(Mathf.Sin(t * 1.4f) * 0.006f, Mathf.Sin(t * 2.2f) * 0.007f, 0f);
            Vector3 target = BucketHoldPos + sway + new Vector3(-0.12f, 0.12f, 0.28f) * offer;
            _bucket.localPosition = Vector3.Lerp(BucketHoldPos + new Vector3(0f, -0.4f, 0f), target, e);
            _bucket.localRotation = Quaternion.Euler(-10f - 25f * offer, -8f, 4f);
        }

        private void UpdateCutsceneCamera(float dt)
        {
            if (!_camLook || mainCamera == null) return;
            Vector3 to = _camLookTarget - mainCamera.transform.position;
            if (to.sqrMagnitude < 0.04f) return;
            Quaternion desired = Quaternion.LookRotation(to.normalized, Vector3.up);
            mainCamera.transform.rotation = Quaternion.Slerp(mainCamera.transform.rotation, desired, 1f - Mathf.Exp(-3f * dt));
        }

        // ------------------------------------------------------------------
        // Etkileşimler
        // ------------------------------------------------------------------

        private void PetAnimal(StableAnimal a)
        {
            a.PlayPet();
            FeltAnimalOf(a)?.PlayAnimal(FeltAnimalMode.Happy, 1.6f);
            PlaySfx(StableAudio.Joy, 0.4f, Random.Range(0.95f, 1.08f));
            _hud.ShowToast(PetToast(a));

            if (!a.Petted)
            {
                a.Petted = true;
                _petCount++;
                CheckGoal();
            }
            FarmerReaction(a, false);
            UpdateObjective();
        }

        private void FeedAnimal(StableAnimal a)
        {
            a.PlayFeed();
            FeltAnimalOf(a)?.PlayAnimal(FeltAnimalMode.Eat, 2.6f);
            a.Fed = true;
            _fedCount++;
            _offerAnim = 0f;
            PlaySfx(StableAudio.Joy, 0.35f, 0.9f);
            _hud.ShowToast(a.Label + " yemini afiyetle yiyor");
            CheckGoal();
            FarmerReaction(a, true);
            UpdateObjective();
        }

        private void ComfortDying()
        {
            _dying.PlayPet();
            _hud.ShowToast(_dying.Label + " gözlerini aralıyor…", 2.4f);
            if (!_comforted)
            {
                _comforted = true;
                if (_stage != Stage.DyingScene && !BusyTalking)
                {
                    _hud.ShowSubtitle(Inner("Yanındayım, Akça."), 3f);
                    _reactionUntil = Time.time + 3f;
                }
            }
        }

        private void PickBucket()
        {
            _hasBucket = true;
            PlaySfx(StableAudio.Pickup, 0.7f, 1f);

            GameObject go = new GameObject("ST_FeedBucket");
            _bucket = go.transform;
            _bucket.SetParent(mainCamera.transform, false);
            _bucket.localPosition = BucketHoldPos + new Vector3(0f, -0.4f, 0f);
            Material wood = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.24f, 0.14f), 0.25f);
            Material band = TrainingVisualUtils.CreateMaterial(new Color(0.3f, 0.3f, 0.32f), 0.5f, 0.6f);
            Material oats = TrainingVisualUtils.CreateMaterial(new Color(0.86f, 0.74f, 0.42f), 0.1f);
            TrainingVisualUtils.CreatePart("Bucket", PrimitiveType.Cylinder, _bucket, Vector3.zero, Vector3.zero, new Vector3(0.2f, 0.09f, 0.2f), wood);
            TrainingVisualUtils.CreatePart("BandTop", PrimitiveType.Cylinder, _bucket, new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.205f, 0.008f, 0.205f), band);
            TrainingVisualUtils.CreatePart("BandLow", PrimitiveType.Cylinder, _bucket, new Vector3(0f, -0.05f, 0f), Vector3.zero, new Vector3(0.205f, 0.008f, 0.205f), band);
            TrainingVisualUtils.CreatePart("Oats", PrimitiveType.Sphere, _bucket, new Vector3(0f, 0.085f, 0f), Vector3.zero, new Vector3(0.18f, 0.05f, 0.18f), oats);
            TrainingVisualUtils.CreatePart("Handle", PrimitiveType.Cube, _bucket, new Vector3(0f, 0.15f, 0f), Vector3.zero, new Vector3(0.18f, 0.012f, 0.012f), band);
            // Keçe kova: gövdenin ortasına krem iplikle bir sıra dikiş
            StableFelt.Feltify(_bucket, null, 0.7f);
            FeltWorld.StitchBuilder seam = new FeltWorld.StitchBuilder(0.018f, 0.013f, 0.005f);
            const int seg = 24;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                seam.Line(d0 * 0.1f, d1 * 0.1f, (d0 + d1).normalized);
            }
            seam.Build("Kece_KovaDikis", _bucket, new Color(0.93f, 0.88f, 0.74f));
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _bucketBlend = 0f;

            _hud.ShowToast("Yem kovası elinde", 1.6f);
            UpdateObjective();
        }

        private void CheckGoal()
        {
            if (_goalAnnounced || !AnimalsDone) return;
            _goalAnnounced = true;
            AudioClip chime = TrainingVisualUtils.GetProceduralSfx("round_complete");
            if (chime != null && _sfx != null)
            {
                _sfx.pitch = 1f;
                _sfx.PlayOneShot(chime, 0.45f);
            }
            _hud.ShowBanner("Hayvanlar seni çok sevdi", BannerColor, 3f);
        }

        private static string PetToast(StableAnimal a)
        {
            switch (a.Kind)
            {
                case StableAnimalKind.Horse: return a.Label + " başını eline sürttü";
                case StableAnimalKind.Foal: return a.Label + " parmaklarını kokluyor";
                case StableAnimalKind.Goat: return a.Label + " sevinçle meledi";
                case StableAnimalKind.Dog: return a.Label + " kuyruk sallıyor";
                default: return a.Label;
            }
        }

        /// <summary>Çiftçinin her hayvan türü için bir kez söylediği kısa sözler (sahne konuşmalarını bölmez).</summary>
        private void FarmerReaction(StableAnimal a, bool fed)
        {
            if (BusyTalking) return;
            if (_stage != Stage.Free && _stage != Stage.AfterTalk) return;
            if (_farmer == null || FlatDistance(PlayerPos(), _farmer.transform.position) > 16f) return;

            string line = null;
            if (fed && !_reactFeed)
            {
                _reactFeed = true;
                line = "Bir avuç yeter, şehzadem. Fazlası dokunur.";
            }
            else if (!fed)
            {
                switch (a.Kind)
                {
                    case StableAnimalKind.Horse:
                        if (!_reactHorse) { _reactHorse = true; line = "Atlar seni tanır şehzadem; elini görünce kulak dikerler."; }
                        break;
                    case StableAnimalKind.Foal:
                        if (!_reactFoal) { _reactFoal = true; line = "Taylara dikkat, yaramazdır! Parmağını emzik sanır."; }
                        break;
                    case StableAnimalKind.Goat:
                        if (!_reactGoat) { _reactGoat = true; line = "Keçinin inadı meşhurdur ama seni severler, gördün mü?"; }
                        break;
                    case StableAnimalKind.Dog:
                        if (!_reactDog) { _reactDog = true; line = "Aslan'la Karabaş seni bekçiden iyi bekler."; }
                        break;
                }
            }
            if (line == null) return;
            _hud.ShowSubtitle(SpeakerFarmer + line, 3.6f);
            StartCoroutine(MouthFor(_farmer, 3.6f));
            _farmer.Nod(0.9f);
            _reactionUntil = Time.time + 3.6f;
        }

        private StableAnimal FindLookedAnimal()
        {
            if (mainCamera == null || _player == null) return null;
            Vector3 camPos = mainCamera.transform.position;
            Vector3 camFwd = mainCamera.transform.forward;
            Vector3 pp = PlayerPos();

            StableAnimal best = null;
            float bestDot = -1f;
            for (int i = 0; i < _animals.Count; i++)
            {
                StableAnimal a = _animals[i];
                Vector3 p = a.FocusPoint;
                if (FlatDistance(pp, p) > interactDistance) continue;
                Vector3 to = p - camPos;
                float d = to.magnitude;
                if (d < 0.01f) return a;
                // Yakındaki küçük hayvanlarda bile rahat seçilsin diye koni mesafeye göre genişler.
                float half = Mathf.Clamp(Mathf.Atan2(0.6f, d) * Mathf.Rad2Deg + 8f, 15f, 40f);
                float dot = Vector3.Dot(camFwd, to / d);
                if (dot >= Mathf.Cos(half * Mathf.Deg2Rad) && dot > bestDot)
                {
                    bestDot = dot;
                    best = a;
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
        // Görev paneli
        // ------------------------------------------------------------------

        private void UpdateObjective()
        {
            string title;
            string detail;
            string interact = GameInput.Hint("E", "X");

            switch (_stage)
            {
                case Stage.CallToDying:
                    title = "Çiftçi yanına geliyor";
                    detail = "Yerde yatan ata bak";
                    break;
                case Stage.DyingScene:
                    title = "Çiftçiyi dinle";
                    detail = "Akça kısrak  •  istersen [" + interact + "] ile başını okşa";
                    break;
                case Stage.FamilyArriving:
                case Stage.GoToFather:
                    title = "Babanın yanına git";
                    detail = "Avluda, abilerinle birlikte  •  " + DirHint(_father != null ? _father.transform.position : _fatherSpot);
                    break;
                case Stage.FatherTalk:
                    title = "Babanın yanına git";
                    detail = "Babanı dinle";
                    break;
                default:
                    if (_dyingNudge)
                    {
                        title = "Ahırdaki ata bak";
                        detail = "Yerde yatan bir at var  •  " + DirHint(_dyingView);
                    }
                    else if (!AnimalsDone)
                    {
                        title = "Hayvanları sev ve besle";
                        detail = "Sev: " + Mathf.Min(_petCount, petGoal) + "/" + petGoal
                                 + "  •  At/tay besle: " + Mathf.Min(_fedCount, feedGoal) + "/" + feedGoal;
                        if (_fedCount < feedGoal && !_hasBucket)
                        {
                            detail += "\nYem kovası çuvalların yanında  •  " + DirHint(_feedSackPoint);
                        }
                        else if (_fedCount < feedGoal)
                        {
                            detail += "\nAtlara ve taylara yaklaş, [" + interact + "] ile yem ver";
                        }
                        else
                        {
                            detail += "\nKeçiler ve köpekler avluda, atlar ve taylar ahırda";
                        }
                    }
                    else
                    {
                        title = "Hayvanlarla vakit geçir";
                        detail = "Sevilen: " + _petCount + "  •  Beslenen: " + _fedCount + "\nİstediğin hayvanı sevmeye devam edebilirsin";
                    }
                    break;
            }

            UpdateMarker();

            if (title != _lastObjective)
            {
                _lastObjective = title;
                _lastDetail = detail;
                ObjectiveHUD.Set(title, detail);
            }
            else if (detail != _lastDetail)
            {
                _lastDetail = detail;
                ObjectiveHUD.SetDetail(detail);
            }
        }

        /// <summary>Fiziksel hedefi olan adımlarda hedefin üstünde ortak görev işaretçisini gösterir.</summary>
        private void UpdateMarker()
        {
            if (_talking || _stage == Stage.Intro || _stage == Stage.Leaving || _stage == Stage.FatherTalk
                || _stage == Stage.CallToDying || _stage == Stage.DyingScene || _leaving)
            {
                ObjectiveMarker.Hide();
                return;
            }

            if (_stage == Stage.FamilyArriving || _stage == Stage.GoToFather)
            {
                if (_father != null && _father.gameObject.activeInHierarchy) ObjectiveMarker.Follow(_father.transform, Vector3.up * 2.3f);
                else ObjectiveMarker.Hide();
                return;
            }

            if (_dyingNudge && _dying != null)
            {
                ObjectiveMarker.Show(_dying.BodyCenter + Vector3.up * 1.2f);
                return;
            }

            if (AnimalsDone)
            {
                ObjectiveMarker.Hide();
                return;
            }

            if (_fedCount < feedGoal && !_hasBucket)
            {
                ObjectiveMarker.Show(_feedSackLook + Vector3.up * 0.9f);
                return;
            }

            bool needFeed = _fedCount < feedGoal && _hasBucket;
            bool needPet = _petCount < petGoal;
            StableAnimal best = null;
            float bestD = float.MaxValue;
            Vector3 pp = PlayerPos();
            for (int i = 0; i < _animals.Count; i++)
            {
                StableAnimal a = _animals[i];
                bool ok = (needFeed && a.CanBeFed && !a.Fed) || (!needFeed && needPet && !a.Petted);
                if (!ok) continue;
                float d = FlatDistance(pp, a.FocusPoint);
                if (d < bestD) { bestD = d; best = a; }
            }
            if (best != null) ObjectiveMarker.Show(best.FocusPoint + Vector3.up * 1.0f);
            else ObjectiveMarker.Hide();
        }

        /// <summary>Hedefin mesafesi ve oyuncuya göre yönü ("12 m, sağında").</summary>
        private string DirHint(Vector3 target)
        {
            if (_player == null || mainCamera == null) return "";
            Vector3 pp = PlayerPos();
            float d = FlatDistance(pp, target);
            if (d <= 2f) return "tam önünde";
            Vector3 fwd = mainCamera.transform.forward;
            fwd.y = 0f;
            Vector3 to = target - pp;
            to.y = 0f;
            string dir = "ileride";
            if (fwd.sqrMagnitude > 0.0001f && to.sqrMagnitude > 0.0001f)
            {
                float a = Vector3.SignedAngle(fwd, to, Vector3.up);
                if (Mathf.Abs(a) <= 35f) dir = "ileride";
                else if (Mathf.Abs(a) >= 135f) dir = "arkanda";
                else dir = a > 0f ? "sağında" : "solunda";
            }
            return Mathf.Max(1, Mathf.RoundToInt(d)) + " m, " + dir;
        }

        private static string ControlsText()
        {
            return GameInput.Hint(
                "WASD: Yürü  •  Fare: Bak  •  Shift: Koş  •  E: Sev / Yem ver / Al  •  H: Nasıl oynanır  •  Tab: Ana Dünyaya Dön",
                "Sol Çubuk: Yürü  •  Sağ Çubuk: Bak  •  L3 / B: Koş  •  X: Sev / Yem ver / Al  •  Menu: Nasıl oynanır  •  View: Ana Dünyaya Dön");
        }

        // ------------------------------------------------------------------
        // Oyuncu çarpışması (FirstPersonController duvarlarla çarpışmaz)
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

            Vector3 resolved = new Vector3(pos.x, cur.y, pos.z);
            Vector3 fromSpawn = resolved - _spawn;
            fromSpawn.y = 0f;
            if (fromSpawn.magnitude > _playRadius) resolved = new Vector3(_spawn.x, 0f, _spawn.z) + fromSpawn.normalized * _playRadius + Vector3.up * cur.y;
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

        private void LockPlayer(bool locked, bool keepCursorHidden = false, bool softLock = false)
        {
            if (_player == null) return;
            _player.SetInputLocked(locked, softLock);
            if (!locked || keepCursorHidden)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void PlaySfx(AudioClip clip, float volume, float pitch)
        {
            if (_sfx == null || clip == null) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(clip, volume);
        }

        private Vector3 PlayerPos()
        {
            return _player != null ? _player.transform.position : _spawn;
        }

        private Vector3 Side()
        {
            return Vector3.Cross(Vector3.up, _front).normalized;
        }

        private static Vector3 Flat(Vector3 p)
        {
            p.y = 0f;
            return p;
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

        private static Vector3 RendererCenter(Transform t)
        {
            Renderer r = t.GetComponent<Renderer>();
            if (r == null) r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }

        private static string Inner(string text)
        {
            return "<i>" + text + "</i>";
        }

        private void SaveResults()
        {
            int loved = 0;
            for (int i = 0; i < _animals.Count; i++)
            {
                if (_animals[i].Petted || _animals[i].Fed) loved++;
            }
            PlayerPrefs.SetInt(PrefsAnimalsLoved, loved);
            PlayerPrefs.SetInt(PrefsComfortedDying, _comforted ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Hikâye zinciri: Tambur ve Gazel'e geç. Dönüş sahnesi/konumu hub'dan girilen yer olarak korunur,
        /// böylece zincirin sonunda oyuncu hub'da bıraktığı yere döner.
        /// </summary>
        private void GoToNextMiniGame()
        {
            if (_leaving) return;
            _leaving = true;

            string scene = NextSceneFallback;
            string id = NextIdFallback;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(NextDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                id = def.miniGameId;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            // Ahırdan saraya dış kapıdan girilir; Mabeyn avlusundan Lala'nın odasına yürünür (her kapı tek yere açılır).
            // Mabeyn sahnesi yoksa MabeynRoute doğrudan Tambur ve Gazel'e geçer (hub'a asla).
            MiniGames.MabeynWalk.MabeynRoute.Go(MiniGames.MabeynWalk.MabeynRoute.Dis, MiniGames.MabeynWalk.MabeynRoute.Lala,
                scene, id, MiniGames.MabeynWalk.MabeynRoute.Ch1Day);
        }

        private void LeaveToHub()
        {
            if (_leaving) return;
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MiniGameSession.ReturnToHub();
        }
    }
}
