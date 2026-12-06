using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniGames.HideAndSeek
{
    /// <summary>
    /// Saklambaç (Chapter I): harem koridorunda küçük kardeşle 3 turluk saklambaç.
    /// Arama sırasında oyuncu cariye odalarına girdikçe babanın diğer cariyelerini ve çocuk kulağına
    /// yarım yamalak gelen yetişkin cümlelerini duyar (anlatı katmanı).
    /// Her şey çalışma zamanında kurulur; sahne neredeyse boştur. Mekân yoksa basit bir oda ile çalışır.
    /// </summary>
    public class HideAndSeekManager : MonoBehaviour
    {
        public const string LocationName = "HaremCorridor";
        public const string PrefsKey = "hideseek_found";

        /// <summary>Hikâye zincirinde sonraki adım: annenin odası (Adaçayı). Değerler SageTea_Def.asset ile aynı.</summary>
        public const string NextSceneName = "SageTea_Scene";
        public const string NextMiniGameId = "sage_tea";

        private enum GameState
        {
            Intro,
            Counting,
            Searching,
            Resolving,
            Outro
        }

        [Header("Oyun Ayarları")]
        public int roundCount = 3;
        public float roundSeconds = 90f;
        public float findDistance = 1.6f;
        public float eyeHeight = 1.5f;
        public float walkSpeed = 3.8f;
        public float sprintSpeed = 6.0f;
        public float roomTriggerRadius = 3.0f;
        public float roomLookRadius = 3.8f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        // Dünya
        private LoadedLocation _loc;
        private bool _hasLocation;
        private Vector3 _spawn;
        private Vector3 _siblingStart;
        private readonly List<Vector3> _hideSpots = new List<Vector3>();
        private int[] _hideGroups;
        private readonly Vector3[] _seatPos = new Vector3[3];
        private readonly Vector3[] _roomCenter = new Vector3[3];

        // Oyuncu
        private FirstPersonController _player;
        private Vector3 _lastPlayerPos;
        private WindowVault _vault;
        private const float PlayerRadius = 0.3f;
        private const float PlayerProbeHeight = 0.9f;

        // Figürler
        private HideAndSeekFigure _sibling;
        private AudioSource _siblingAudio;
        private readonly HideAndSeekFigure[] _concubines = new HideAndSeekFigure[3];
        // Keçe karakter görünümleri (3D yer tutucuların yerine görünen 2D rig'ler)
        private FeltCharacterView _siblingView;
        private readonly FeltCharacterView[] _concubineViews = new FeltCharacterView[3];
        private const float ConcubineStandHeight = 1.62f;   // keçe cariyenin zeminden baş üstü (m)
        private readonly bool[] _roomSeen = new bool[3];
        private readonly bool[] _lookAllowed = { true, false, true };
        private AudioClip _giggleClip;

        private HideAndSeekHud _hud;

        // Oyun durumu
        private GameState _state = GameState.Intro;
        private int _round;
        private int _foundCount;
        private int _currentSpot = -1;
        private float _roundTimer;
        private float _giggleTimer;
        private bool _resolvedFound;
        private bool _leaving;
        private readonly List<int> _usedGroups = new List<int>();
        private int _lastGroup = -1;

        // Kapalı saklanma yerlerinin kapakları (saklanma noktası indeksi -> kapak)
        private readonly Dictionary<int, HideAndSeekCover> _covers = new Dictionary<int, HideAndSeekCover>();
        private bool _checkingSpot;

        // Uyarlanır zorluk: süre dolan her turdan sonra bir sonraki tur kolaylaşır.
        private int _timeUps;
        private float _roundDuration;
        private float _currentFindDistance;

        // HaremCorridor.py HIDE_SPOTS sırasına göre kapalı yerler.
        private static readonly int[] DoorSpots = { 2, 10 };   // çamaşır dolabı gözü, yüklük gözü
        private static readonly int[] ClothSpots = { 6, 8 };   // sedir altı, örtülü sofra altı
        // Ölçülü kapak (MK_HideCover_XX işaretçileri varsa) kurulunca kapatılan statik mekân nesneleri:
        // dolapların modelde açık duran kanatları ve sedir / sofra altının saçaklı örtüsü (kapak onların yerini alır).
        private static readonly string[] DoorReplaced = { "Cupboard_Doors_Laundry", "Cupboard_Doors_Concubine_3" };
        private static readonly string[] ClothReplaced = { "NC_SedirSkirt_Concubine_2", "NC_TableCloth_Children" };

        // 15 saklanma noktasının oda grupları (HaremCorridor.py HIDE_SPOTS sırası).
        private static readonly int[] DefaultGroups = { 0, 0, 0, 1, 1, 2, 2, 2, 3, 3, 4, 5, 6, 7, 7 };

        private static readonly Color HotColor = new Color(1f, 0.42f, 0.22f, 1f);
        private static readonly Color WarmColor = new Color(1f, 0.82f, 0.35f, 1f);
        private static readonly Color ColdColor = new Color(0.45f, 0.70f, 1f, 1f);

        private const string SpeakerSibling = "<color=#F2C46B><b>Kardeş</b></color>\n";
        private const string SpeakerConcubine = "<color=#E9A0B4><b>Cariye</b></color>\n";

        private int _lineWaits;   // DialogueInput.Wait ile beklenen satır sayısı (serbest altyazı geçişi bunu bekler)

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            HideAndSeekFelt.BeginScene();
            LoadWorld();
            ConfigureAtmosphere();
            SetupCamera();
            SetupPlayer();
            BuildLamps();
            BuildFigures();
            BuildCovers();
            ApplyFeltLook();
            _currentFindDistance = findDistance;

            _hud = new HideAndSeekHud();
            _hud.Build();
            _hud.SetRound(1, roundCount, 0);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            StartCoroutine(GameRoutine());
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void LoadWorld()
        {
            _loc = LocationLoader.Load(LocationName);
            // Mekân yoksa LocationLoader "_MISSING" boş kök döndürür; kararı işaretçiye bakarak veriyoruz.
            _hasLocation = _loc != null && _loc.Marker("PlayerSpawn") != null && _loc.Marker("Hide_01") != null;
            Physics.SyncTransforms();   // aşağıdaki yüzey ışınları yeni kurulan mekânı görsün

            if (!_hasLocation)
            {
                BuildFallbackWorld();
                return;
            }

            _spawn = _loc.MarkerPosition("PlayerSpawn");
            _spawn.y = 0f;
            _siblingStart = GroundAtSpot(_loc.MarkerPosition("NPC_Sibling_Start", _spawn + new Vector3(0f, 0f, 3f)));

            List<Transform> hides = _loc.FindAllWithPrefix("MK_Hide_");
            _hideSpots.Clear();
            for (int i = 0; i < hides.Count; i++)
            {
                _hideSpots.Add(hides[i].position);
            }

            if (_hideSpots.Count == DefaultGroups.Length)
            {
                _hideGroups = DefaultGroups;
            }
            else
            {
                _hideGroups = new int[_hideSpots.Count];
                for (int i = 0; i < _hideGroups.Length; i++) _hideGroups[i] = i;
            }

            for (int i = 0; i < 3; i++)
            {
                Vector3 seat = _loc.MarkerPosition("NPC_Concubine_0" + (i + 1), _spawn + new Vector3(-4f + i * 4f, 0.45f, 6f));
                // Minderin gerçek üst yüzüne otur (gövdenin altı yüzeyin 0.5 cm üstünde).
                float top;
                if (_loc.Marker("NPC_Concubine_0" + (i + 1)) != null && TryLocationSurface(seat, 0.4f, 0.15f, out top))
                {
                    seat.y = top + 0.005f;
                }
                _seatPos[i] = seat;
                Vector3 center = _loc.MarkerPosition("Room_Concubine_" + (i + 1), seat);
                _roomCenter[i] = center;
            }
        }

        private void BuildFallbackWorld()
        {
            // Basit dikdörtgen oda: zemin + 4 duvar (collider'lı) + saklanma sütunları.
            Transform root = new GameObject("HS_FallbackWorld").transform;
            root.SetParent(transform, false);
            Material floor = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.42f, 0.30f), 0.1f);
            Material wall = TrainingVisualUtils.CreateMaterial(new Color(0.82f, 0.76f, 0.64f), 0.08f);
            Material pillar = TrainingVisualUtils.CreateMaterial(new Color(0.45f, 0.30f, 0.20f), 0.1f);

            TrainingVisualUtils.CreatePart("FallbackFloor", PrimitiveType.Cube, root,
                new Vector3(0f, -0.25f, 2f), Vector3.zero, new Vector3(20f, 0.5f, 20f), floor, false);
            TrainingVisualUtils.CreatePart("FallbackWall_N", PrimitiveType.Cube, root,
                new Vector3(0f, 1.75f, 12.25f), Vector3.zero, new Vector3(20.5f, 3.5f, 0.5f), wall, false);
            TrainingVisualUtils.CreatePart("FallbackWall_S", PrimitiveType.Cube, root,
                new Vector3(0f, 1.75f, -8.25f), Vector3.zero, new Vector3(20.5f, 3.5f, 0.5f), wall, false);
            TrainingVisualUtils.CreatePart("FallbackWall_E", PrimitiveType.Cube, root,
                new Vector3(10.25f, 1.75f, 2f), Vector3.zero, new Vector3(0.5f, 3.5f, 20.5f), wall, false);
            TrainingVisualUtils.CreatePart("FallbackWall_W", PrimitiveType.Cube, root,
                new Vector3(-10.25f, 1.75f, 2f), Vector3.zero, new Vector3(0.5f, 3.5f, 20.5f), wall, false);

            _spawn = new Vector3(0f, 0f, -5f);
            _siblingStart = new Vector3(0.7f, 0f, -2f);

            Vector3[] hides =
            {
                new Vector3(-6f, 0f, 1f), new Vector3(6f, 0f, 1f), new Vector3(-6f, 0f, 6f),
                new Vector3(6f, 0f, 6f), new Vector3(0f, 0f, 9f), new Vector3(-3f, 0f, -1f)
            };
            _hideSpots.Clear();
            for (int i = 0; i < hides.Length; i++)
            {
                _hideSpots.Add(hides[i]);
                // Sütun, saklanma noktasının oyuncudan uzak tarafında (merkeze göre dışta).
                Vector3 outward = new Vector3(hides[i].x, 0f, hides[i].z - 2f);
                outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward;
                TrainingVisualUtils.CreatePart("FallbackPillar_" + i, PrimitiveType.Cube, root,
                    hides[i] + outward * -0.9f + Vector3.up * 0.8f, Vector3.zero, new Vector3(1.2f, 1.6f, 0.6f), pillar, false);
            }
            _hideGroups = new int[_hideSpots.Count];
            for (int i = 0; i < _hideGroups.Length; i++) _hideGroups[i] = i;

            Vector3 midRoom = new Vector3(0f, 0f, 5f);
            Vector3[] seats = { new Vector3(-8.5f, 0.45f, 3f), new Vector3(8.5f, 0.45f, 3f), new Vector3(0f, 0.45f, 11f) };
            for (int i = 0; i < 3; i++)
            {
                _seatPos[i] = seats[i];
                Vector3 toMid = midRoom - seats[i];
                toMid.y = 0f;
                _roomCenter[i] = seats[i] + toMid.normalized * 2.5f;
            }
        }

        /// <summary>Hikâye gün saati: Chapter I'in ortası, öğle (yüksek, nötr güneş).</summary>
        public const StoryTimeOfDay.Stage TimeOfDay = StoryTimeOfDay.Stage.Noon;

        private void ConfigureAtmosphere()
        {
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);

            Light sun = null;
            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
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
                GameObject sunGo = new GameObject("HS_Sun");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            // Ortam üç tonlu (tavan aydınlık, alt yüzler koyu); koridorlar çatı altında, avlu açık: hafif pus (HaremWalk ile aynı).
            // Kuzey: eski el ayarındaki güneş yönü (yaw -25) öğle güneyine denk gelecek biçimde.
            StoryTimeOfDay.Apply(sun, tod, -25f - 180f - tod.Azimuth);
            StoryTimeOfDay.ApplyAmbient(tod, 0.85f);
            StoryTimeOfDay.ApplyFog(tod, 0.6f);
            sun.intensity = tod.SunIntensity * 0.8f;
            _sun = sun;
            RenderSettings.reflectionIntensity = 0.08f;
        }

        private Light _sun;
        private UnityEngine.Rendering.Volume _postFx;

        /// <summary>
        /// KEÇE DİORAMA: harem koridoru, odalar, kapaklar ve figürler mat keçe; avlunun göğü katmanlı keçe davul (öğle);
        /// yumuşak gölge; keçe post-process; cariye sandıklarının kapağına dikiş izi.
        /// </summary>
        private void ApplyFeltLook()
        {
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);
            FeltWorld.Options opt = new FeltWorld.Options { tint = new Color(1f, 0.99f, 0.97f, 1f) };
            HideAndSeekFelt.FeltifyScene(opt, 0.7f);

            Color amb = tod.Ambient * 0.85f;
            HideAndSeekFelt.Ambient(new Color(amb.r * 1.02f, amb.g, amb.b * 0.97f, 1f), tod.SkyBoost * 0.96f, 0.56f);
            if (RenderSettings.fog) RenderSettings.fogDensity *= 0.75f;
            FeltWorld.SoftenLights(0.52f, 0.08f);
            if (_sun != null) _sun.shadowStrength = Mathf.Min(_sun.shadowStrength, 0.52f);
            HideAndSeekFelt.TunePostFx(_postFx, -6f, 3f, 0.26f, 0.25f, new Color(1f, 0.985f, 0.96f, 1f));

            Bounds area = HideAndSeekFelt.AreaBounds(_hasLocation ? _loc.Root.transform : transform);
            HideAndSeekFelt.BuildSkyDrum(area, tod, mainCamera, 200f, 37, 0.8f);

            if (!_hasLocation) return;
            Physics.SyncTransforms();
            Color cream = new Color(0.93f, 0.88f, 0.76f);
            string[] chests = { "Chest_Concubine_1", "Chest_Concubine_2" };
            for (int i = 0; i < chests.Length; i++)
            {
                Transform c = _loc.Find(chests[i]);
                HideAndSeekFelt.Stitches st = new HideAndSeekFelt.Stitches(null);
                HideAndSeekFelt.TopRect(st, c, 0.045f, 0.08f);
                st.Build("Kece_Dikis_" + chests[i], HideAndSeekFelt.ThreadFor(c, cream));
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
            _postFx = StoryTimeOfDay.ApplyPostFx(mainCamera, StoryTimeOfDay.Get(TimeOfDay));
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("HS_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = FirstPersonController.StoryJumpVelocity;

            Vector3 toSibling = _siblingStart - _spawn;
            toSibling.y = 0f;
            float yaw = toSibling.sqrMagnitude > 0.01f ? Mathf.Atan2(toSibling.x, toSibling.z) * Mathf.Rad2Deg : 0f;
            _player.Initialize(mainCamera, _spawn, yaw);
            _lastPlayerPos = _player.transform.position;
            if (_hasLocation)
            {
                _vault = WindowVault.Setup(_loc, _player, LocationName);
                if (_vault != null) _vault.canVault = CanVaultNow;
            }
            // Açılış (kart + kardeşin çağrısı) yerleşme kilidi: sol tıkla geri alınabilir (yumuşak).
            // Sayım başlarken CountdownRoutine bunu sert kilide çevirir.
            _player.SetInputLocked(true, true);
        }

        private void BuildLamps()
        {
            Transform lampRoot = new GameObject("HS_Lamps").transform;
            lampRoot.SetParent(transform, false);
            List<Vector3> positions = new List<Vector3>();

            if (_hasLocation)
            {
                List<Transform> lamps = _loc.FindAllWithPrefix("MK_Lamp_");
                for (int i = 0; i < lamps.Count; i++) positions.Add(lamps[i].position);
            }
            else
            {
                positions.Add(new Vector3(-5f, 3f, 0f));
                positions.Add(new Vector3(5f, 3f, 0f));
                positions.Add(new Vector3(-5f, 3f, 8f));
                positions.Add(new Vector3(5f, 3f, 8f));
            }

            for (int i = 0; i < positions.Count; i++)
            {
                GameObject go = new GameObject("HS_Lamp_" + (i + 1).ToString("00"));
                go.transform.SetParent(lampRoot, false);
                go.transform.position = positions[i];
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.72f, 0.42f, 1f);
                // Öğle: kandiller kısık (çatı altındaki koridorlara yalnızca biraz sıcak dolgu).
                l.intensity = 2.1f * StoryTimeOfDay.LampFactor(StoryTimeOfDay.Get(TimeOfDay), 0.4f);
                l.range = 6f;
                l.shadows = LightShadows.None;
            }
        }

        private void BuildFigures()
        {
            Color skin = new Color(0.82f, 0.62f, 0.48f);

            _sibling = HideAndSeekFigure.Create("Kardes", _siblingStart, 1.05f,
                new Color(0.20f, 0.42f, 0.72f), skin, new Color(0.62f, 0.12f, 0.14f), false, transform);
            _sibling.FacePoint(_spawn);

            // Küçük kardeş → keçe çocuk. Rig, figürün "Visual" çocuğuna taşınır: böylece çömelme (dikey ezilme,
            // saklanma yerinin tavanına sığma) ve sevinç zıplaması 2D rig'e de aynen uygulanır.
            _siblingView = FeltCharacters.Attach(_sibling.transform, FeltCharacterId.Cocuk, _sibling.TopHeight);
            Transform siblingVisual = _sibling.transform.Find("Visual");
            if (_siblingView != null && siblingVisual != null) _siblingView.transform.SetParent(siblingVisual, true);

            _siblingAudio = _sibling.gameObject.AddComponent<AudioSource>();
            _siblingAudio.playOnAwake = false;
            _siblingAudio.spatialBlend = 1f;
            _siblingAudio.rolloffMode = AudioRolloffMode.Linear;
            _siblingAudio.minDistance = 1.5f;
            _siblingAudio.maxDistance = 24f;
            _siblingAudio.volume = 0.9f;
            _giggleClip = CreateGiggleClip();

            Color[] cloth =
            {
                new Color(0.78f, 0.45f, 0.52f), // yumuşak gül
                new Color(0.22f, 0.40f, 0.50f), // soğuk petrol mavisi
                new Color(0.66f, 0.48f, 0.16f)  // hardal
            };
            Color[] veil =
            {
                new Color(0.93f, 0.88f, 0.78f),
                new Color(0.12f, 0.16f, 0.22f),
                new Color(0.40f, 0.14f, 0.26f)
            };

            for (int i = 0; i < 3; i++)
            {
                HideAndSeekFigure f = HideAndSeekFigure.Create("Cariye_" + (i + 1), _seatPos[i], 1.6f,
                    cloth[i], skin, veil[i], true, transform);

                // Dinlenme yönü: oda merkezine; Concubine_2 yanındaki hayali kişiye (yana) bakar.
                Vector3 toCenter = _roomCenter[i] - _seatPos[i];
                toCenter.y = 0f;
                float yaw;
                if (toCenter.sqrMagnitude > 0.36f)
                {
                    yaw = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg;
                }
                else
                {
                    Vector3 toSpawn = _spawn - _seatPos[i];
                    toSpawn.y = 0f;
                    yaw = Mathf.Atan2(toSpawn.x, toSpawn.z) * Mathf.Rad2Deg;
                }
                if (i == 1) yaw += 50f;
                f.SetRestYaw(yaw);
                _concubines[i] = f;

                // Babanın diğer cariyeleri → keçe Cariye. Oturan yetişkin rig'i yok: minderde oturan yer tutucunun
                // yerine cariye minderin başında, zeminde ayakta durur (Mabeyn'deki seki çözümü gibi). Kök minder
                // yüzeyinde: görselin altı zemine (kökün seatH altı) iner, baş ~1.62 m'de (oturan başın hizasına yakın).
                float seatH = Mathf.Clamp(_seatPos[i].y - _spawn.y, 0f, 0.8f);
                _concubineViews[i] = FeltCharacters.Attach(f.transform, FeltCharacterId.Cariye,
                    ConcubineStandHeight - seatH, -seatH);
            }
        }

        private void BuildCovers()
        {
            if (!_hasLocation || _hideSpots.Count != DefaultGroups.Length) return;

            Physics.SyncTransforms();
            Transform root = new GameObject("HS_Covers").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < DoorSpots.Length; i++) AddCover(DoorSpots[i], HideAndSeekCover.Kind.Door, DoorReplaced[i], root);
            for (int i = 0; i < ClothSpots.Length; i++) AddCover(ClothSpots[i], HideAndSeekCover.Kind.Cloth, ClothReplaced[i], root);
        }

        private void AddCover(int spotIndex, HideAndSeekCover.Kind kind, string replacedName, Transform root)
        {
            if (spotIndex < 0 || spotIndex >= _hideSpots.Count) return;
            Vector3 spot = _hideSpots[spotIndex];
            HideAndSeekCover.Mouth mouth;
            if (TryGetMouth(spotIndex, spot, out mouth))
            {
                Transform replaced = _loc.Find(replacedName);
                _covers[spotIndex] = HideAndSeekCover.CreateFitted(mouth, kind, root, _loc.Root.transform,
                    replaced != null ? replaced.gameObject : null,
                    FindLocationMaterial("wood_dark"), FindLocationMaterial("gold"));
                // Kardeş kapağın tam arkasında saklansın: aynı derinlikte, ağzın ortasına kaydır.
                float depth = Vector3.Dot(mouth.BottomCenter - spot, mouth.Outward);
                Vector3 centered = mouth.BottomCenter - mouth.Outward * depth;
                _hideSpots[spotIndex] = new Vector3(centered.x, spot.y, centered.z);
                return;
            }
            // Eski mekân (işaretçi yok): eski davranış.
            Vector3 outward = ComputeOpenDirection(spot);
            _covers[spotIndex] = HideAndSeekCover.Create(spot, outward, kind, root);
        }

        /// <summary>
        /// MK_HideCover_XX_L / _R (XX = MK_Hide_XX numarası) işaretçilerinden ağız: iki köşe aynı düzlemde; genişlik yatay
        /// uzaklık, yükseklik dikey fark. Dışarı yönü, saklanma noktasının düzlemin arkasında kalacağı taraf seçilir
        /// (eksen dönüşümünden / ayna olup olmamasından bağımsız).
        /// </summary>
        private bool TryGetMouth(int spotIndex, Vector3 spot, out HideAndSeekCover.Mouth mouth)
        {
            mouth = new HideAndSeekCover.Mouth();
            string id = "HideCover_" + (spotIndex + 1).ToString("00");
            Transform l = _loc.Marker(id + "_L");
            Transform r = _loc.Marker(id + "_R");
            if (l == null || r == null) return false;
            Vector3 a = r.position - l.position;
            a.y = 0f;
            float width = a.magnitude;
            float height = r.position.y - l.position.y;
            if (width < 0.2f || height < 0.1f) return false;
            Vector3 bottomCenter = (l.position + r.position) * 0.5f;
            bottomCenter.y = l.position.y;
            Vector3 outward = Vector3.Cross(a / width, Vector3.up).normalized;
            Vector3 toMouth = bottomCenter - spot;
            toMouth.y = 0f;
            if (Vector3.Dot(outward, toMouth) < 0f) outward = -outward;
            mouth.BottomCenter = bottomCenter;
            mouth.Outward = outward;
            mouth.Width = width;
            mouth.Height = height;
            return true;
        }

        private readonly Dictionary<string, Material> _locMats = new Dictionary<string, Material>();

        /// <summary>Mekânın kendi malzemesi (adında key geçen; ör. "wood_dark"). Yoksa null (kapak kendi rengini kullanır).</summary>
        private Material FindLocationMaterial(string key)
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
            _locMats[key] = m;
            return m;
        }

        /// <summary>Sadece mekân collider'larına (figürler, kapaklar hariç) en yakın isabet.</summary>
        private bool LocationRaycast(Vector3 origin, Vector3 dir, float maxDist, out RaycastHit best)
        {
            best = new RaycastHit();
            if (!_hasLocation) return Physics.Raycast(origin, dir, out best, maxDist, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, maxDist, ~0, QueryTriggerInteraction.Ignore);
            Transform root = _loc.Root.transform;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null || !hits[i].collider.transform.IsChildOf(root)) continue;
                if (!found || hits[i].distance < best.distance)
                {
                    best = hits[i];
                    found = true;
                }
            }
            return found;
        }

        /// <summary>Noktanın altındaki yüzey (p.y + up'tan aşağı); p.y'den en fazla ±tolerance farklıysa kabul.</summary>
        private bool TryLocationSurface(Vector3 p, float up, float tolerance, out float y)
        {
            y = p.y;
            RaycastHit hit;
            if (!LocationRaycast(p + Vector3.up * up, Vector3.down, up + tolerance + 0.05f, out hit)) return false;
            if (Mathf.Abs(hit.point.y - p.y) > tolerance) return false;
            y = hit.point.y;
            return true;
        }

        /// <summary>
        /// Saklanma noktasının tam üstündeki tavan (sedir tahtası, sofra, raf) — noktadan yüksekliği; yoksa +sonsuz.
        /// Tek ışın: kardeş hep altına saklandığı şeyin ortasında; yan ışınlar servinin tepesi gibi yakın nesnelere değiyordu.
        /// </summary>
        private float CeilingAbove(Vector3 p)
        {
            RaycastHit hit;
            if (LocationRaycast(p + Vector3.up * 0.05f, Vector3.up, 1.3f, out hit)) return hit.point.y - p.y;
            return float.PositiveInfinity;
        }

        /// <summary>Saklanma noktasındaki zemin (dolap gözü tahtası, taş yol vb.) — kardeşin ayakları gömülmesin.</summary>
        private Vector3 GroundAtSpot(Vector3 p)
        {
            float y;
            if (_hasLocation && TryLocationSurface(p, 0.35f, 0.15f, out y)) p.y = y + 0.003f;
            return p;
        }

        /// <summary>Saklanma yerinin açık tarafı: alçak yükseklikte en uzun boş doğrultu (koridora doğru hafif tercihli).</summary>
        private Vector3 ComputeOpenDirection(Vector3 spot)
        {
            Vector3 origin = spot + Vector3.up * 0.3f;
            Vector3 toSpawn = _spawn - spot;
            toSpawn.y = 0f;
            toSpawn = toSpawn.sqrMagnitude > 0.01f ? toSpawn.normalized : Vector3.forward;

            Vector3 best = toSpawn;
            float bestScore = float.MinValue;
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                float dist = 3f;
                RaycastHit hit;
                if (Physics.Raycast(origin, dir, out hit, 3f, ~0, QueryTriggerInteraction.Ignore)) dist = hit.distance;
                float score = dist + 0.35f * Vector3.Dot(dir, toSpawn);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = dir;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------
        // Oyun akışı
        // ------------------------------------------------------------------

        private IEnumerator GameRoutine()
        {
            ObjectiveHUD.Set("Kuralları oku", "Saklambaç");
            yield return MissionBriefing.ShowAndWait(
                "SAKLAMBAÇ",
                "Harem koridorundasın. Küçük kardeşin saklambaç oynamak istiyor — ebe sensin.",
                new[]
                {
                    Presenting
                        ? "Kardeşin saklanırken gözlerini kapatırsın."
                        : "Kardeşin saklanırken gözlerini kapatıp 10'a kadar sayarsın.",
                    "Sonra koridorda ve odalarda onu ara. Sağ üstteki <color=#FF8A5C>Sıcak</color> / <color=#F5C75C>Ilık</color> / "
                        + "<color=#79B3FF>Soğuk</color> göstergesi ona ne kadar yakın olduğunu söyler.",
                    "Kıkırdama sesine kulak ver: ses nereden geliyorsa o tarafa yürü.",
                    "Bir saklanma yerine yaklaşıp ona bak; ekranda <b>[E] Bak</b> yazınca bas. Dolap kapaklarını ve örtüleri böyle açarsın.",
                    "3 tur oynanır. Süre dolarsa kardeşin kendisi çıkar — ceza yok, bir sonraki tur daha kolay olur."
                },
                GameInput.Hint(
                    "Yürü: WASD   •   Bak: Fare   •   Koş: Shift   •   Bak / Aç: E   •   Kurallar: H   •   Çıkış: Tab",
                    "Yürü: Sol çubuk   •   Bak: Sağ çubuk   •   Koş: L3   •   Bak / Aç: X   •   Kurallar: Menu   •   Çıkış: View"));

            // Açılış: kardeş çağırır.
            _state = GameState.Intro;
            ObjectiveHUD.Set("Kardeşini dinle", "");
            _sibling.SetJoy(true);
            TalkFor(_siblingView, 4.2f);
            yield return SayWait(SpeakerSibling + "“Ağabey! Saklambaç oynayalım mı? Sen ebesin!”", 4.2f, 4.4f);
            _sibling.SetJoy(false);

            for (_round = 0; _round < roundCount; _round++)
            {
                _hud.SetRound(_round + 1, roundCount, _foundCount);
                yield return CountdownRoutine(_round);

                _state = GameState.Searching;
                _giggleTimer = 3f;
                _roundDuration = roundSeconds + 20f * _timeUps;
                _roundTimer = _roundDuration;
                _currentFindDistance = Mathf.Min(2.4f, findDistance + 0.3f * _timeUps);
                _resolvedFound = false;
                _hud.SetHeatVisible(true);
                _hud.ShowBanner("Tur " + (_round + 1) + " — Kardeşini bul!", new Color(1f, 0.93f, 0.7f, 1f), 2.5f);
                SetSearchObjective(false);

                while (_state == GameState.Searching) yield return null;

                _hud.SetHeatVisible(false);
                _hud.SetPromptVisible(false);
                _hud.SetTimer(-1f);

                if (_resolvedFound)
                {
                    yield return FoundRoutine();
                }
                else
                {
                    yield return TimeUpRoutine();
                }
            }

            yield return OutroRoutine();
        }

        private IEnumerator CountdownRoutine(int round)
        {
            _state = GameState.Counting;
            LockPlayer(true);
            _hud.SetPromptVisible(false);
            ObjectiveHUD.Set(Presenting ? "Gözlerini kapat" : "Gözlerini kapat, 10'a kadar say", RoundDetail());

            _hud.FadeTo(1f, 0.7f);
            yield return new WaitForSeconds(0.8f);

            if (Presenting)
            {
                // Sunum modu: 10'dan geriye sayım ve "Geliyorum!" yok. Ekran kısa bir an sessizce kararır,
                // kardeş bu karanlıkta saklanır (aşağıdaki akış aynen işler), sonra arama hemen başlar.
                _hud.SetCountdown("", "");
                yield return new WaitForSeconds(0.3f);
            }
            else
            {
                string small = round == 0 ? "Gözlerini kapattın ve sayıyorsun…" : "Yine gözlerini kapat ve say…";
                float per = round == 0 ? 0.45f : 0.34f;
                for (int n = 10; n >= 1; n--)
                {
                    _hud.SetCountdown(n.ToString(), small);
                    yield return new WaitForSeconds(per);
                }
                _hud.SetCountdown("Geliyorum!", "");
                yield return new WaitForSeconds(0.6f);
                _hud.SetCountdown("", "");
            }

            // Kardeş karanlıkta saklanır; bütün kapaklar kapanır.
            foreach (HideAndSeekCover c in _covers.Values) c.SetOpen(false, true);
            _checkingSpot = false;
            _currentSpot = PickSpot();
            Vector3 spot = GroundAtSpot(_hideSpots[_currentSpot]);
            _sibling.transform.position = spot;
            // Sedir / sofra altında başı tahtadan çıkmasın: tavanın 2 cm altına sığacak kadar çömelir.
            float ceiling = _hasLocation ? CeilingAbove(spot) : float.PositiveInfinity;
            _sibling.SetCrouchLimit(float.IsInfinity(ceiling) ? float.PositiveInfinity : ceiling - 0.02f);
            HideAndSeekCover hidingCover;
            if (_covers.TryGetValue(_currentSpot, out hidingCover))
            {
                // Kapağın arkasında, dışarı (kapağa) dönük bekler.
                _sibling.FacePoint(spot + hidingCover.Outward);
            }
            else
            {
                _sibling.FacePoint(_player.transform.position);
            }
            _sibling.SetJoy(false);
            _sibling.SetCrouch(true, true);
            _lastGroup = _hideGroups[_currentSpot];
            _usedGroups.Add(_lastGroup);

            _hud.FadeTo(0f, 0.8f);
            yield return new WaitForSeconds(0.8f);
            LockPlayer(false);
        }

        private IEnumerator FoundRoutine()
        {
            _foundCount++;
            _hud.SetRound(_round + 1, roundCount, _foundCount);
            LockPlayer(true);
            ObjectiveHUD.Set("Buldun!", RoundDetail());

            yield return RevealSiblingRoutine();

            _sibling.SetJoy(true);
            PlayGiggle();
            _hud.ShowBanner("Buldun!", new Color(0.55f, 1f, 0.6f, 1f), 2.5f);
            TalkFor(_siblingView, 3f);
            yield return SayWait(SpeakerSibling + "“Buldun! Bir daha!”", 3f, 3.2f);

            _sibling.SetJoy(false);
            LockPlayer(false);
        }

        private IEnumerator TimeUpRoutine()
        {
            // Kardeş kendi çıkar; ceza yok. Bir sonraki tur daha kolay olur.
            _timeUps++;
            ObjectiveHUD.Set("Süre doldu — kardeşin saklandığı yerden çıkıyor",
                "Sonraki tur: daha uzun süre, daha sık kıkırdama.");
            _hud.ShowBanner("Süre doldu", new Color(1f, 0.75f, 0.4f, 1f), 2.5f);
            yield return RevealSiblingRoutine();
            _sibling.SetJoy(true);
            PlayGiggle();
            TalkFor(_siblingView, 3.2f);
            yield return SayWait(SpeakerSibling + "“Bulamadın! Ben kazandım!”", 3.2f, 3.4f);
            _sibling.SetJoy(false);
        }

        /// <summary>
        /// Kardeş saklandığı yerden çıkar. Kapalı bir yerdeyse önce kapak / örtü açılır, sonra çömelmiş hâlde
        /// sürünerek dışarı çıkar ve doğrulur; açık yerdeyse saklandığı yerin arkasından öne adım atar.
        /// </summary>
        private IEnumerator RevealSiblingRoutine()
        {
            Vector3 spot = _sibling.transform.position;
            HideAndSeekCover cover;
            bool hasCover = _covers.TryGetValue(_currentSpot, out cover);

            Vector3 outward;
            float distance;
            float standAt;   // bu orandan sonra doğrulur (kapalı yerde: gövde ağızdan tamamen çıkınca)
            if (hasCover)
            {
                cover.IsBusy = true;
                yield return cover.OpenRoutine();
                outward = cover.Outward;
                if (cover.IsFitted)
                {
                    // Açık kapağın önünü (katlanmış örtü dahil) kollarıyla birlikte 3 cm geçecek kadar sürünür; daha ileri
                    // gitmez (sedir önündeki yer minderine, sandığa girmesin).
                    Vector3 toMouth = cover.MouthCenter - spot;
                    toMouth.y = 0f;
                    float clearOut = Mathf.Max(0f, Vector3.Dot(toMouth, outward)) + cover.FrontDepthOpen + _sibling.HalfWidth;
                    distance = clearOut + 0.03f;
                    standAt = Mathf.Clamp01(clearOut / distance);
                }
                else
                {
                    distance = 0.95f;
                    standAt = 0.7f;
                }
                // Kapak açılınca içeride kıkırdayan kardeş bir an görünür.
                PlayGiggle();
                yield return new WaitForSeconds(0.45f);
            }
            else
            {
                outward = _player.transform.position - spot;
                outward.y = 0f;
                outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward;
                distance = 0.55f;
                standAt = 0.2f;
                if (_hasLocation) FindFreeStep(spot, ref outward, ref distance);
            }

            _sibling.FacePoint(spot + outward);
            Vector3 to = spot + outward * distance;
            if (_hasLocation) to = GroundAtSpot(to);
            float dur = hasCover ? 0.95f : 0.5f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                // Sürünürken hafif inip kalkma (alçak tavan altındayken yok).
                float wobble = hasCover && !_sibling.LowCrouch ? Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3f)) * 0.04f : 0f;
                _sibling.transform.position = Vector3.Lerp(spot, to, k) + Vector3.up * wobble;
                if (k >= standAt && _sibling.IsCrouched) _sibling.SetCrouch(false);
                yield return null;
            }
            _sibling.transform.position = to;
            _sibling.SetCrouch(false);
            _sibling.FacePoint(_player.transform.position);

            if (hasCover)
            {
                if (cover.IsFitted)
                {
                    // Ölçülü kapak (ağız genişliğinde kanatlar / yukarı katlanmış örtü) kapanırken önünde duran kardeşin
                    // içinden geçerdi: açık kalır; bir sonraki turun sayımında (ekran kararmışken) hepsiyle birlikte kapanır.
                    cover.IsBusy = false;
                }
                else
                {
                    StartCoroutine(CloseCoverLater(cover, 1.4f));
                }
            }
        }

        /// <summary>
        /// Açık saklanma yerinden çıkış adımı: oyuncuya doğru yön sandığa, küpe, şadırvana çarpıyorsa ±30°'lik adımlarla
        /// boş bir yön arar (gövde yarıçapında üç yükseklikten ışın). Hiçbiri tam boş değilse en uzun boş olanı kısaltarak kullanır.
        /// </summary>
        private void FindFreeStep(Vector3 spot, ref Vector3 dir, ref float distance)
        {
            float r = _sibling.Radius + 0.02f;
            float want = distance;
            Vector3 bestDir = dir;
            float bestFree = -1f;
            int[] order = { 0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6 };
            for (int i = 0; i < order.Length; i++)
            {
                Vector3 d = Quaternion.Euler(0f, order[i] * 30f, 0f) * dir;
                Vector3 side = Vector3.Cross(Vector3.up, d).normalized * r;
                float free = want;
                float[] heights = { 0.15f, 0.5f, 0.9f };
                for (int h = 0; h < heights.Length; h++)
                {
                    for (int sgn = -1; sgn <= 1; sgn++)
                    {
                        RaycastHit hit;
                        if (LocationRaycast(spot + Vector3.up * heights[h] + side * sgn, d, want + r, out hit))
                        {
                            free = Mathf.Min(free, hit.distance - r - 0.01f);
                        }
                    }
                }
                if (free >= want - 0.001f)
                {
                    dir = d;
                    return;
                }
                if (free > bestFree)
                {
                    bestFree = free;
                    bestDir = d;
                }
            }
            dir = bestDir;
            distance = Mathf.Max(0f, bestFree);
        }

        private IEnumerator CloseCoverLater(HideAndSeekCover cover, float delay)
        {
            yield return new WaitForSeconds(delay);
            yield return cover.CloseRoutine();
            cover.IsBusy = false;
        }

        /// <summary>Boş bir kapalı yere bakıldı: kapak açılır, içi boş görünür, kapanır.</summary>
        private IEnumerator PeekEmptyRoutine(HideAndSeekCover cover)
        {
            _checkingSpot = true;
            cover.IsBusy = true;
            yield return cover.OpenRoutine();
            _hud.ShowBanner("Burada kimse yok…", Color.white, 1.2f);
            yield return new WaitForSeconds(0.8f);
            yield return cover.CloseRoutine();
            cover.IsBusy = false;
            _checkingSpot = false;
        }

        /// <summary>Sunum modu açık mı? Açıkken tur başındaki 10'dan geri sayım ve tur süresi sayacı gösterilmez.</summary>
        private static bool Presenting => global::Game.Story.PresentationMode.Enabled;

        private string RoundDetail()
        {
            return "Tur " + Mathf.Min(_round + 1, roundCount) + "/" + roundCount + "  •  Bulunan: " + _foundCount;
        }

        private void SetSearchObjective(bool late)
        {
            string tip = late
                ? "İpucu: kıkırdama sıklaşıyor — sesi takip et, <color=#FF8A5C>Sıcak</color> olan yere git."
                : "İpucu: sağ üstteki Sıcak / Soğuk göstergesini ve kıkırdamayı takip et.";
            ObjectiveHUD.Set("Kardeşini bul", RoundDetail() + "\n" + tip);
        }

        private IEnumerator OutroRoutine()
        {
            _state = GameState.Outro;
            LockPlayer(true);
            _hud.SetPromptVisible(false);
            ObjectiveHUD.Set("Oyun bitti — kardeşini dinle", "Bulunan: " + _foundCount + "/" + roundCount);

            // Hikâye zinciri: Saklambaç -> Adaçayı (annenin odası). Mekân varsa oyuncu kardeşin ardından annenin kapısına YÜRÜR.
            if (TryBuildRoute())
            {
                yield return WalkToMotherRoutine();
                yield break;
            }

            // Mekân yoksa (yedek dünya): eski davranış — kardeş önüne gelir, ekran kararır, sahne değişir.
            // Kardeşi oyuncunun önüne getir (duvara girmeden).
            Vector3 p = _player.transform.position;
            Vector3 fwd = _player.ForwardFlat;
            float dist = 1.3f;
            RaycastHit hit;
            Vector3 origin = p + Vector3.up * 0.9f;
            if (Physics.Raycast(origin, fwd, out hit, dist + 0.3f, ~0, QueryTriggerInteraction.Ignore))
            {
                dist = Mathf.Max(0.5f, hit.distance - 0.4f);
            }
            Vector3 pos = p + fwd * dist;
            pos.y = _spawn.y;
            pos = GroundAtSpot(pos);   // koridor halısının üstünde dursun
            _sibling.transform.position = pos;
            _sibling.SetCrouch(false, true);
            _sibling.SetJoy(false);
            _sibling.FacePoint(p);

            TalkFor(_siblingView, 4.5f);
            yield return SayWait(SpeakerSibling + "“Yoruldum. Anneme gidelim mi?”", 4.5f, 4.8f);

            // Hikâye zinciri: Saklambaç -> Adaçayı (annenin odası).
            ObjectiveHUD.Set("Annene uğra", "Kardeşin seni annenizin odasına götürüyor.");
            _sibling.SetJoy(true);
            TalkFor(_siblingView, 3.6f);
            yield return SayWait(SpeakerSibling + "“Cariye kadın söyledi, annemin başı yine ağrıyormuş… Hadi ağabey, koş!”", 3.6f, 3.4f);

            _hud.FadeTo(1f, 1.1f);
            yield return new WaitForSeconds(1.3f);

            LeaveGame(true);
        }

        // ------------------------------------------------------------------
        // Annenin odasına yürüyüş (Saklambaç sonrası)
        // ------------------------------------------------------------------

        // Blender XY -> Unity dönüşümü (HaremWalk ile aynı yaklaşım: işaretçi konumlarından çözülür).
        private Vector3 _frameOrigin, _frameEx, _frameEy;
        private readonly List<Vector2> _route = new List<Vector2>();
        private readonly List<float> _routeCum = new List<float>();
        private Vector3 _doorPos;

        // Koridor orta çizgisi (Blender): kol A (x = 0) -> köşe -> kol B (y = 25.5) -> annenin kapısının önü (Exit x = 18.9).
        private static readonly Vector2[] RoutePoints = { new Vector2(0f, 2f), new Vector2(0f, 25.5f), new Vector2(17.6f, 25.5f) };
        private const float SiblingWalkSpeed = 2.6f;

        private Vector3 RouteWorld(Vector2 b)
        {
            return _frameOrigin + _frameEx * b.x + _frameEy * b.y;
        }

        private Vector2 RouteBlender(Vector3 p)
        {
            float dx = p.x - _frameOrigin.x, dz = p.z - _frameOrigin.z;
            float det = _frameEx.x * _frameEy.z - _frameEx.z * _frameEy.x;
            return new Vector2((dx * _frameEy.z - dz * _frameEy.x) / det, (_frameEx.x * dz - _frameEx.z * dx) / det);
        }

        private bool TryBuildRoute()
        {
            if (!_hasLocation) return false;
            Transform s = _loc.Marker("PlayerSpawn");
            Transform n = _loc.Marker("NPC_Sibling_Start");
            Transform e = _loc.Marker("Exit");
            if (s == null || n == null || e == null) return false;

            // PlayerSpawn (0,1), NPC_Sibling_Start (0.7,5.6), Exit (18.9,25.5) — HaremCorridor.py MARKERS.
            Vector3 d1 = n.position - s.position;
            Vector3 d2 = e.position - s.position;
            d1.y = 0f;
            d2.y = 0f;
            const float a = 0.7f, b = 4.6f, c = 18.9f, d = 24.5f;
            float det = a * d - b * c;
            Vector3 ex = (d1 * d - d2 * b) / det;
            Vector3 ey = (d2 * a - d1 * c) / det;
            if (ex.magnitude < 0.3f || ex.magnitude > 3f || ey.magnitude < 0.3f || ey.magnitude > 3f) return false;

            _frameEx = ex;
            _frameEy = ey;
            _frameOrigin = s.position - ey;
            _frameOrigin.y = _spawn.y;
            _doorPos = e.position;

            _route.Clear();
            _routeCum.Clear();
            float acc = 0f;
            for (int i = 0; i < RoutePoints.Length; i++)
            {
                if (i > 0) acc += Vector2.Distance(RoutePoints[i - 1], RoutePoints[i]);
                _route.Add(RoutePoints[i]);
                _routeCum.Add(acc);
            }
            return true;
        }

        private float RouteLength { get { return _routeCum[_routeCum.Count - 1]; } }

        private Vector3 RoutePoint(float s)
        {
            s = Mathf.Clamp(s, 0f, RouteLength);
            int i = 0;
            while (i < _route.Count - 2 && s > _routeCum[i + 1]) i++;
            float len = _routeCum[i + 1] - _routeCum[i];
            float t = len > 0.0001f ? (s - _routeCum[i]) / len : 0f;
            return GroundAtSpot(RouteWorld(Vector2.Lerp(_route[i], _route[i + 1], t)));
        }

        /// <summary>Dünya konumunun rotaya en yakın noktasının rota boyunca uzaklığı.</summary>
        private float ProjectOnRoute(Vector3 world)
        {
            Vector2 p = RouteBlender(world);
            float bestDist = float.MaxValue, bestS = 0f;
            for (int i = 0; i < _route.Count - 1; i++)
            {
                Vector2 ab = _route[i + 1] - _route[i];
                float t = Mathf.Clamp01(Vector2.Dot(p - _route[i], ab) / ab.sqrMagnitude);
                float dist = Vector2.Distance(p, _route[i] + ab * t);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestS = _routeCum[i] + t * ab.magnitude;
                }
            }
            return bestS;
        }

        /// <summary>
        /// Kardeş koridor orta çizgisinde annenin kapısına yürür (oyuncu serbest, uzakta kalırsa bekler); kapıya
        /// yaklaşıp E'ye basınca ekran kararır ve Adaçayı başlar.
        /// </summary>
        private IEnumerator WalkToMotherRoutine()
        {
            float total = RouteLength;
            float sSib = Mathf.Min(total, ProjectOnRoute(_player.transform.position) + 2.5f);
            _sibling.transform.position = RoutePoint(sSib);
            _sibling.SetCrouch(false, true);
            _sibling.SetJoy(false);
            _sibling.FacePoint(_player.transform.position);

            _hud.ShowSubtitle(SpeakerSibling + "“Annem bizi çağırıyor, hadi ağabey!”", 3.8f);
            TalkFor(_siblingView, 3.8f);
            yield return new WaitForSeconds(1.2f);

            LockPlayer(false);
            _routeWalking = true;
            ObjectiveHUD.Set("Annenin odasına git", "Kardeşini takip et — annenin kapısı koridorun doğu ucunda.");

            // Kapıdaki ışık ipucu (nabız gibi atan sıcak lamba).
            GameObject hint = new GameObject("HS_DoorHint");
            hint.transform.SetParent(transform, false);
            hint.transform.position = RoutePoint(total) + Vector3.up * 2.3f;
            Light hintLight = hint.AddComponent<Light>();
            hintLight.type = LightType.Point;
            hintLight.color = new Color(1f, 0.78f, 0.45f, 1f);
            hintLight.range = 5f;
            hintLight.shadows = LightShadows.None;

            float waitTimer = 0f;
            ObjectiveMarker.Follow(_sibling.transform, Vector3.up * 1.9f);
            bool nagged = false;
            bool arrived = false;
            while (true)
            {
                float dt = Time.deltaTime;
                Vector3 pp = _player.transform.position;
                hintLight.intensity = 1.8f + Mathf.Sin(Time.time * 3f) * 0.9f;

                if (!arrived)
                {
                    Vector3 sp = _sibling.transform.position;
                    if (FlatDistance(pp, sp) > 5.5f)
                    {
                        // Oyuncu geride: kardeş durup bakar, uzun sürerse seslenir.
                        _sibling.SetJoy(false);
                        _sibling.FacePoint(pp);
                        waitTimer += dt;
                        if (waitTimer > 8f && !nagged)
                        {
                            nagged = true;
                            _hud.ShowSubtitle(SpeakerSibling + "“Gelsene ağabey! Annem bekliyor!”", 3f);
                            TalkFor(_siblingView, 3f);
                        }
                    }
                    else
                    {
                        waitTimer = 0f;
                        nagged = false;
                        _sibling.SetJoy(true);
                        sSib = Mathf.Min(total, sSib + SiblingWalkSpeed * dt);
                        _sibling.transform.position = RoutePoint(sSib);
                        _sibling.FacePoint(RoutePoint(Mathf.Min(total, sSib + 0.6f)));
                    }
                    if (sSib >= total)
                    {
                        arrived = true;
                        ObjectiveMarker.Show(_doorPos + Vector3.up * 2.2f);
                        _sibling.SetJoy(false);
                        _sibling.FacePoint(_doorPos);
                    }
                }

                bool near = FlatDistance(pp, _doorPos) < 2.8f;
                if (near && mainCamera != null)
                {
                    Vector3 to = _doorPos + Vector3.up * 1.2f - mainCamera.transform.position;
                    near = Vector3.Dot(mainCamera.transform.forward, to.normalized) > 0.3f;
                }
                _hud.SetPromptText(GameInput.Hint("[E] Kapıyı aç", "[X] Kapıyı aç"));
                _hud.SetPromptVisible(near);
                if (near && GameInput.InteractPressed && !MissionBriefing.BlocksInput) break;

                yield return null;
            }

            _hud.SetPromptVisible(false);
            _routeWalking = false;
            ObjectiveMarker.Hide();
            LockPlayer(true);
            ObjectiveHUD.Set("Annenin odasına giriyorsun", "");
            _hud.FadeTo(1f, 1.0f);
            yield return new WaitForSeconds(1.2f);
            LeaveGame(true);
        }

        private int PickSpot()
        {
            Vector3 pp = _player.transform.position;
            List<int> candidates = new List<int>();

            // 1) Daha önce kullanılmamış oda, oyuncudan en az 4 m uzakta.
            for (int i = 0; i < _hideSpots.Count; i++)
            {
                if (_usedGroups.Contains(_hideGroups[i])) continue;
                if (FlatDistance(pp, _hideSpots[i]) < 4f) continue;
                candidates.Add(i);
            }
            // 2) Sadece bir önceki turla aynı oda olmasın.
            if (candidates.Count == 0)
            {
                for (int i = 0; i < _hideSpots.Count; i++)
                {
                    if (_hideGroups[i] == _lastGroup) continue;
                    candidates.Add(i);
                }
            }
            // 3) Hiçbiri kalmadıysa herhangi biri.
            if (candidates.Count == 0)
            {
                for (int i = 0; i < _hideSpots.Count; i++) candidates.Add(i);
            }
            return candidates[Random.Range(0, candidates.Count)];
        }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_leaving) return;
            float dt = Time.deltaTime;
            Keyboard kb = Keyboard.current;

            if (GameInput.ExitPressed)
            {
                LeaveGame(false);
                return;
            }

            if (_state == GameState.Searching)
            {
                UpdateSearch(kb, dt);
            }

            UpdateConcubines();
            UpdateFreeSubtitleSkip();
            if (_hud != null)
            {
                bool canVault = _vault != null && _vault.CanVaultNow && !_leaving;
                _hud.SetVaultPrompt(GameInput.Hint("[Space] Pencereden atla", "[A] Pencereden atla"), canVault);
            }

            if (_hud != null) _hud.Tick(dt);
        }

        private void LateUpdate()
        {
            ResolvePlayerCollision();
        }

        private void UpdateSearch(Keyboard kb, float dt)
        {
            _roundTimer -= dt;
            // Sunum modu: sağ üstteki "Süre m:ss" geri sayımı gösterilmez; süre sınırı görünmeden işler
            // (dolarsa kardeş yine kendisi çıkar — sunum hiçbir turda takılı kalmaz).
            _hud.SetTimer(Presenting ? -1f : _roundTimer);
            if (_roundTimer <= 0f)
            {
                _resolvedFound = false;
                _state = GameState.Resolving;
                return;
            }

            // Sıcak / ılık / soğuk
            Vector3 pp = _player.transform.position;
            float d = FlatDistance(pp, _hideSpots[_currentSpot]);
            float heat = 1f - Mathf.Clamp01((d - 2f) / 16f);
            if (d < 5f) _hud.SetHeat(heat, "Sıcak!", HotColor);
            else if (d < 11f) _hud.SetHeat(heat, "Ilık", WarmColor);
            else _hud.SetHeat(heat, "Soğuk", ColdColor);

            // Kıkırdama ipucu: süre ilerledikçe ve önceki turlarda süre dolduysa daha sık.
            float elapsed01 = 1f - Mathf.Clamp01(_roundTimer / Mathf.Max(1f, _roundDuration));
            bool wasLate = elapsed01 - dt / Mathf.Max(1f, _roundDuration) < 0.5f;
            if (elapsed01 >= 0.5f && wasLate) SetSearchObjective(true);
            _giggleTimer -= dt;
            if (_giggleTimer <= 0f)
            {
                float scale = Mathf.Lerp(1f, 0.45f, elapsed01) / (1f + 0.35f * _timeUps);
                _giggleTimer = Mathf.Max(2f, Random.Range(5f, 9f) * scale);
                PlayGiggle();
            }

            // Bakıp bulma
            int looked = _checkingSpot ? -1 : FindLookedSpot();
            _hud.SetPromptVisible(looked >= 0);
            if (looked >= 0 && GameInput.InteractPressed && !MissionBriefing.BlocksInput)
            {
                if (looked == _currentSpot)
                {
                    _resolvedFound = true;
                    _state = GameState.Resolving;
                    LockPlayer(true); // Bulunca girdiyi hemen kilitle.
                }
                else
                {
                    HideAndSeekCover cover;
                    if (_covers.TryGetValue(looked, out cover) && !cover.IsBusy)
                    {
                        StartCoroutine(PeekEmptyRoutine(cover));
                    }
                    else
                    {
                        _hud.ShowBanner("Burada kimse yok…", new Color(1f, 1f, 1f, 1f), 1.2f);
                    }
                }
            }
        }

        private int FindLookedSpot()
        {
            if (mainCamera == null) return -1;
            Vector3 camPos = mainCamera.transform.position;
            Vector3 camFwd = mainCamera.transform.forward;
            Vector3 pp = _player.transform.position;

            int best = -1;
            float bestDot = 0.78f;
            for (int i = 0; i < _hideSpots.Count; i++)
            {
                Vector3 s = _hideSpots[i];
                if (FlatDistance(pp, s) > _currentFindDistance) continue;
                Vector3 toSpot = (s + Vector3.up * 0.9f) - camPos;
                if (toSpot.sqrMagnitude < 0.0001f) continue;
                float dot = Vector3.Dot(camFwd, toSpot.normalized);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    best = i;
                }
            }
            return best;
        }

        private void UpdateConcubines()
        {
            Vector3 pp = _player.transform.position;
            for (int i = 0; i < 3; i++)
            {
                if (_concubines[i] == null) continue;
                float d = FlatDistance(pp, _roomCenter[i]);

                if (!_roomSeen[i] && d <= roomTriggerRadius)
                {
                    _roomSeen[i] = true;
                    StartCoroutine(ConcubineLinesRoutine(i));
                }

                bool look = d <= roomLookRadius && _lookAllowed[i];
                _concubines[i].SetLooking(look, pp);
            }
        }

        /// <summary>
        /// Keçe karakteri verilen süre boyunca konuşma jestleriyle oynatır (altyazı süresince). Satır sol tıkla geçilip
        /// altyazı kapanırsa jest de biter; aynı karaktere yeni satır gelirse eski bekleyiş yenisinin jestini kesmez.
        /// </summary>
        private void TalkFor(FeltCharacterView view, float seconds)
        {
            if (view == null) return;
            int gen;
            _talkGen.TryGetValue(view, out gen);
            _talkGen[view] = ++gen;
            StartCoroutine(TalkForRoutine(view, seconds, gen));
        }

        private readonly Dictionary<FeltCharacterView, int> _talkGen = new Dictionary<FeltCharacterView, int>();

        private IEnumerator TalkForRoutine(FeltCharacterView view, float seconds, int gen)
        {
            view.SetTalking(true);
            float t = 0f;
            while (t < seconds)
            {
                yield return null;
                t += Time.deltaTime;
                if (view == null) yield break;
                if (_talkGen[view] != gen) yield break;              // yeni satır devraldı
                if (_hud != null && !_hud.SubtitleVisible) break;    // satır geçildi / altyazı kapandı
            }
            if (view != null && _talkGen[view] == gen) view.SetTalking(false);
        }

        private IEnumerator ConcubineLinesRoutine(int index)
        {
            FeltCharacterView talker = _concubineViews[index];
            switch (index)
            {
                case 0:
                    _hud.ShowSubtitle(SpeakerConcubine +
                        "“Kardeşini mi arıyorsun şehzadem? Burada değil… Annene selam söyle, başı yine ağrıyormuş.”", 5f);
                    TalkFor(talker, 5f);
                    break;
                case 1:
                    TalkFor(talker, 4.8f);
                    yield return SayWait(SpeakerConcubine +
                        "“…büyüğü sefere gidecekmiş. Dönmezse sıra kimin oğlunda, onu düşün sen.”", 4.8f, 5f);
                    _lookAllowed[1] = true; // Şimdi oyuncuyu fark edip susar.
                    _hud.ShowSubtitle(SpeakerConcubine + "“…Bir şey mi istedin çocuğum?”", 3.5f);
                    TalkFor(talker, 3.5f);
                    break;
                default:
                    _hud.ShowSubtitle(SpeakerConcubine +
                        "“Benim oğlum senden iki ay büyük, biliyor musun? İki ay.”", 4.5f);
                    TalkFor(talker, 4.5f);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Oyuncu çarpışması (FirstPersonController duvarlarla çarpışmaz)
        // ------------------------------------------------------------------

        private void ResolvePlayerCollision()
        {
            if (_player == null) return;

            Vector3 cur = _player.transform.position;
            if (WindowVault.IsVaulting)
            {
                _lastPlayerPos = cur;
                return;
            }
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
                Vector3 origin = new Vector3(pos.x, _spawn.y + PlayerProbeHeight, pos.z);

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
        // Yardımcılar
        // ------------------------------------------------------------------

        /// <summary>
        /// Altyazı satırı + bekleyiş: sol tıkla erken biter (DialogueInput). Geçilirse altyazı asılı kalmaz.
        /// </summary>
        private IEnumerator SayWait(string text, float seconds, float wait)
        {
            _hud.ShowSubtitle(text, seconds);
            float start = Time.time;
            _lineWaits++;
            yield return DialogueInput.Wait(wait);
            _lineWaits--;
            // Yalnızca geçildiyse gizle (süresi dolduysa HUD zaten gizledi; arada başka satır gelmişse ona dokunma).
            if (_hud != null && Time.time - start < seconds - 0.05f) _hud.HideSubtitle();
        }

        /// <summary>
        /// Bekleyişsiz gösterilen serbest altyazılar (cariyelerin sözleri, kardeşin seslenmesi): ekrandayken sol tık
        /// altyazıyı kapatır. Arama E / X ile yapıldığından sol tık oyun girdisi değildir.
        /// </summary>
        private void UpdateFreeSubtitleSkip()
        {
            if (_lineWaits > 0 || _hud == null || !_hud.SubtitleVisible) return;
            if (DialogueInput.TryConsumeAdvance()) _hud.HideSubtitle();
        }

        /// <summary>Pencereden atlamaya yalnızca serbest dolaşırken izin: açılış / sayım / çözümleme / altyazı satırı sırasında hayır.</summary>
        private bool CanVaultNow()
        {
            if (_leaving || _checkingSpot || _lineWaits > 0) return false;
            if (MissionBriefing.BlocksInput) return false;
            if (_state == GameState.Searching) return true;
            return _state == GameState.Outro && _routeWalking;
        }

        private bool _routeWalking;

        private void LockPlayer(bool locked)
        {
            if (_player == null) return;
            _player.SetInputLocked(locked);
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

        private void PlayGiggle()
        {
            if (_siblingAudio == null || _giggleClip == null) return;
            _siblingAudio.PlayOneShot(_giggleClip);
            if (_sibling != null) _sibling.Pulse();
        }

        private static AudioClip CreateGiggleClip()
        {
            const int sampleRate = 44100;
            const float duration = 0.8f;
            const float chirpLen = 0.12f;
            const float chirpGap = 0.17f;
            int samples = Mathf.FloorToInt(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float v = 0f;
                for (int k = 0; k < 4; k++)
                {
                    float lt = t - k * chirpGap;
                    if (lt < 0f || lt >= chirpLen) continue;
                    float u = lt / chirpLen;
                    float env = Mathf.Sin(Mathf.PI * u);
                    float f = 820f + k * 70f - u * 130f + Mathf.Sin(2f * Mathf.PI * 28f * lt) * 22f;
                    v += (Mathf.Sin(2f * Mathf.PI * f * lt) * 0.6f + Mathf.Sin(4f * Mathf.PI * f * lt) * 0.22f) * env;
                }
                data[i] = v * 0.5f;
            }

            AudioClip clip = AudioClip.Create("SFX_ChildGiggle", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void LeaveGame(bool completed)
        {
            if (_leaving) return;
            _leaving = true;

            if (completed)
            {
                PlayerPrefs.SetInt(PrefsKey, _foundCount);
                PlayerPrefs.Save();
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Oyun bittiyse hikâye bir sonraki adıma (Adaçayı) geçer; Tab / View ile çıkış geliştirici kısayolu olarak hub'a döner.
            // Hikâye hiçbir durumda hub'a düşmez: sahne Build Settings'te yoksa yalnızca hata yazılır.
            if (completed)
            {
                if (!Application.CanStreamedLevelBeLoaded(NextSceneName))
                {
                    Debug.LogError("[HideAndSeek] " + NextSceneName + " Build Settings'te yok — MiniGames > Build Settings'i Otomatik Senkronize Et.");
                }
                MiniGameSession.EnterMiniGame(NextSceneName, NextMiniGameId, MiniGameSession.ReturnSceneName,
                    MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
                return;
            }
            MiniGameSession.ReturnToHub(); // yalnızca Tab / View
        }
    }
}
