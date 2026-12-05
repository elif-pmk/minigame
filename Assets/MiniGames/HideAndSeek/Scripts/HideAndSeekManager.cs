using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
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
        private const float PlayerRadius = 0.3f;
        private const float PlayerProbeHeight = 0.9f;

        // Figürler
        private HideAndSeekFigure _sibling;
        private AudioSource _siblingAudio;
        private readonly HideAndSeekFigure[] _concubines = new HideAndSeekFigure[3];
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

        // 15 saklanma noktasının oda grupları (HaremCorridor.py HIDE_SPOTS sırası).
        private static readonly int[] DefaultGroups = { 0, 0, 0, 1, 1, 2, 2, 2, 3, 3, 4, 5, 6, 7, 7 };

        private static readonly Color HotColor = new Color(1f, 0.42f, 0.22f, 1f);
        private static readonly Color WarmColor = new Color(1f, 0.82f, 0.35f, 1f);
        private static readonly Color ColdColor = new Color(0.45f, 0.70f, 1f, 1f);

        private const string SpeakerSibling = "<color=#F2C46B><b>Kardeş</b></color>\n";
        private const string SpeakerConcubine = "<color=#E9A0B4><b>Cariye</b></color>\n";

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            LoadWorld();
            ConfigureAtmosphere();
            SetupCamera();
            SetupPlayer();
            BuildLamps();
            BuildFigures();
            BuildCovers();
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

            if (!_hasLocation)
            {
                BuildFallbackWorld();
                return;
            }

            _spawn = _loc.MarkerPosition("PlayerSpawn");
            _spawn.y = 0f;
            _siblingStart = _loc.MarkerPosition("NPC_Sibling_Start", _spawn + new Vector3(0f, 0f, 3f));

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

        private void ConfigureAtmosphere()
        {
            RenderSettings.fog = false;
            // üç tonlu ortam ışığı: tavan aydınlık, alt yüzler koyu -> kutular hacimli görünür
            LocationAtmosphere.SetAmbient(new Color(0.40f, 0.37f, 0.33f, 1f));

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
            sun.color = new Color(1f, 0.95f, 0.84f, 1f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(58f, -25f, 0f);
            RenderSettings.sun = sun;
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
            LocationAtmosphere.ApplyPostFx(mainCamera, LocationAtmosphere.PostFx.Day);
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("HS_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = 0f;

            Vector3 toSibling = _siblingStart - _spawn;
            toSibling.y = 0f;
            float yaw = toSibling.sqrMagnitude > 0.01f ? Mathf.Atan2(toSibling.x, toSibling.z) * Mathf.Rad2Deg : 0f;
            _player.Initialize(mainCamera, _spawn, yaw);
            _lastPlayerPos = _player.transform.position;
            LockPlayer(true);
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
                l.intensity = 1.6f;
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
            }
        }

        private void BuildCovers()
        {
            if (!_hasLocation || _hideSpots.Count != DefaultGroups.Length) return;

            Physics.SyncTransforms();
            Transform root = new GameObject("HS_Covers").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < DoorSpots.Length; i++) AddCover(DoorSpots[i], HideAndSeekCover.Kind.Door, root);
            for (int i = 0; i < ClothSpots.Length; i++) AddCover(ClothSpots[i], HideAndSeekCover.Kind.Cloth, root);
        }

        private void AddCover(int spotIndex, HideAndSeekCover.Kind kind, Transform root)
        {
            if (spotIndex < 0 || spotIndex >= _hideSpots.Count) return;
            Vector3 spot = _hideSpots[spotIndex];
            Vector3 outward = ComputeOpenDirection(spot);
            _covers[spotIndex] = HideAndSeekCover.Create(spot, outward, kind, root);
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
                    "Kardeşin saklanırken gözlerini kapatıp 10'a kadar sayarsın.",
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
            _hud.ShowSubtitle(SpeakerSibling + "“Ağabey! Saklambaç oynayalım mı? Sen ebesin!”", 4.2f);
            yield return new WaitForSeconds(4.4f);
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
            ObjectiveHUD.Set("Gözlerini kapat, 10'a kadar say", RoundDetail());

            _hud.FadeTo(1f, 0.7f);
            yield return new WaitForSeconds(0.8f);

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

            // Kardeş karanlıkta saklanır; bütün kapaklar kapanır.
            foreach (HideAndSeekCover c in _covers.Values) c.SetOpen(false, true);
            _checkingSpot = false;
            _currentSpot = PickSpot();
            Vector3 spot = _hideSpots[_currentSpot];
            _sibling.transform.position = spot;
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
            _hud.ShowSubtitle(SpeakerSibling + "“Buldun! Bir daha!”", 3f);
            yield return new WaitForSeconds(3.2f);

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
            _hud.ShowSubtitle(SpeakerSibling + "“Bulamadın! Ben kazandım!”", 3.2f);
            yield return new WaitForSeconds(3.4f);
            _sibling.SetJoy(false);
        }

        /// <summary>
        /// Kardeş saklandığı yerden çıkar. Kapalı bir yerdeyse önce kapak / örtü açılır, sonra çömelmiş hâlde
        /// sürünerek dışarı çıkar ve doğrulur; açık yerdeyse saklandığı yerin arkasından öne adım atar.
        /// </summary>
        private IEnumerator RevealSiblingRoutine()
        {
            Vector3 spot = _hideSpots[_currentSpot];
            HideAndSeekCover cover;
            bool hasCover = _covers.TryGetValue(_currentSpot, out cover);

            Vector3 outward;
            if (hasCover)
            {
                cover.IsBusy = true;
                yield return cover.OpenRoutine();
                outward = cover.Outward;
                // Kapak açılınca içeride kıkırdayan kardeş bir an görünür.
                PlayGiggle();
                yield return new WaitForSeconds(0.45f);
            }
            else
            {
                outward = _player.transform.position - spot;
                outward.y = 0f;
                outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward;
            }

            _sibling.FacePoint(spot + outward);
            Vector3 to = spot + outward * (hasCover ? 0.95f : 0.55f);
            float dur = hasCover ? 0.95f : 0.5f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                // Sürünürken hafif inip kalkma.
                float wobble = hasCover ? Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3f)) * 0.04f : 0f;
                _sibling.transform.position = Vector3.Lerp(spot, to, k) + Vector3.up * wobble;
                if (k > (hasCover ? 0.7f : 0.2f) && _sibling.IsCrouched) _sibling.SetCrouch(false);
                yield return null;
            }
            _sibling.transform.position = to;
            _sibling.SetCrouch(false);
            _sibling.FacePoint(_player.transform.position);

            if (hasCover) StartCoroutine(CloseCoverLater(cover, 1.4f));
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
            pos.y = _siblingStart.y;
            _sibling.transform.position = pos;
            _sibling.SetCrouch(false, true);
            _sibling.SetJoy(false);
            _sibling.FacePoint(p);

            _hud.ShowSubtitle(SpeakerSibling + "“Yoruldum. Anneme gidelim mi?”", 4.5f);
            yield return new WaitForSeconds(4.8f);

            // Hikâye zinciri: Saklambaç -> Adaçayı (annenin odası).
            ObjectiveHUD.Set("Annene uğra", "Kardeşin seni annenizin odasına götürüyor.");
            _sibling.SetJoy(true);
            _hud.ShowSubtitle(SpeakerSibling + "“Cariye kadın söyledi, annemin başı yine ağrıyormuş… Hadi ağabey, koş!”", 3.6f);
            yield return new WaitForSeconds(3.4f);

            _hud.FadeTo(1f, 1.1f);
            yield return new WaitForSeconds(1.3f);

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

            if (_hud != null) _hud.Tick(dt);
        }

        private void LateUpdate()
        {
            ResolvePlayerCollision();
        }

        private void UpdateSearch(Keyboard kb, float dt)
        {
            _roundTimer -= dt;
            _hud.SetTimer(_roundTimer);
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

        private IEnumerator ConcubineLinesRoutine(int index)
        {
            switch (index)
            {
                case 0:
                    _hud.ShowSubtitle(SpeakerConcubine +
                        "“Kardeşini mi arıyorsun şehzadem? Burada değil… Annene selam söyle, başı yine ağrıyormuş.”", 5f);
                    break;
                case 1:
                    _hud.ShowSubtitle(SpeakerConcubine +
                        "“…büyüğü sefere gidecekmiş. Dönmezse sıra kimin oğlunda, onu düşün sen.”", 4.8f);
                    yield return new WaitForSeconds(5f);
                    _lookAllowed[1] = true; // Şimdi oyuncuyu fark edip susar.
                    _hud.ShowSubtitle(SpeakerConcubine + "“…Bir şey mi istedin çocuğum?”", 3.5f);
                    break;
                default:
                    _hud.ShowSubtitle(SpeakerConcubine +
                        "“Benim oğlum senden iki ay büyük, biliyor musun? İki ay.”", 4.5f);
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
                Vector3 origin = new Vector3(pos.x, cur.y + PlayerProbeHeight, pos.z);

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
            if (completed && Application.CanStreamedLevelBeLoaded(NextSceneName))
            {
                MiniGameSession.EnterMiniGame(NextSceneName, NextMiniGameId, MiniGameSession.ReturnSceneName,
                    MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
                return;
            }
            MiniGameSession.ReturnToHub();
        }
    }
}
