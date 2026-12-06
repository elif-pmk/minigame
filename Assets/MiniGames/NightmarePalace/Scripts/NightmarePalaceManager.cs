using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using Game.Story;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniGames.NightmarePalace
{
    /// <summary>
    /// Kâbus 2 — Kardeşleri Topla. Harem koridorunun kâbus halinde (NightmarePalace) gizlilik + kurtarma.
    /// Ağabey-örümcek koridorda devriye gezer; odalara (1.5 m kapılar) sığmaz. Oyuncu saklanan beş kardeşi bulur,
    /// elinden tutar (en fazla 2), girişteki ışıklı daireye getirir. Koridorda yakalanırsa taşıdığı çocuklar
    /// rastgele saklanma yerlerine geri gider. Saklambacın (HideAndSeek) karanlık aynasıdır.
    /// Her şey çalışma zamanında kurulur; mekân yoksa basit bir fallback dünya ile çalışır.
    /// </summary>
    public class NightmarePalaceManager : MonoBehaviour
    {
        public const string LocationName = "NightmarePalace";
        public const string PrefsKey = "nightmare2_caught_count";
        private const int SiblingCount = 5;

        private enum GameState
        {
            Intro,
            Playing,
            Caught,
            Ending
        }

        [Header("Oyuncu")]
        public float eyeHeight = 1.5f;
        public float walkSpeed = 3.6f;
        public float sprintSpeed = 5.6f;

        [Header("Yaratık")]
        public float spiderPatrolSpeed = 2.2f;
        public float spiderChaseSpeed = 5.0f;
        public float spiderViewDistance = 16f;
        public float catchDistance = 1.6f;
        [Tooltip("Yaratığın ışıklı daireye kol boyunca en fazla yaklaşabileceği mesafe.")]
        public float safeKeepOut = 2.9f;

        [Header("Kurtarma")]
        public int maxCarried = 2;
        public float interactDistance = 2.0f;
        public float ripHoldSeconds = 2.0f;
        public float safeRadius = 1.35f;
        public float roomHalfAlong = 3.0f;
        public float roomHalfAcross = 2.85f;

        [Header("Atmosfer")]
        public Color fogColor = new Color(0.035f, 0.015f, 0.05f, 1f);
        public float fogStart = 1.5f;
        public float fogEnd = 12f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        // Dünya
        private LoadedLocation _loc;
        private bool _hasLocation;
        private Vector3 _spawn;
        private Vector3 _safe;
        private Vector3 _exit;
        private Vector3 _spiderStart;
        private Vector3[] _patrol;
        private Vector3[] _siblingSpots;
        private readonly List<Vector3> _hideSpots = new List<Vector3>();
        private readonly List<Vector3> _lampSpots = new List<Vector3>();
        private readonly List<KeyValuePair<string, Vector3>> _roomMarkers = new List<KeyValuePair<string, Vector3>>();
        private bool _hasCourtyard;
        private Vector3 _courtyard;
        private NightmarePalaceCorridor _corr;

        // Dekor / ara anlar
        private readonly List<Transform> _cocoons = new List<Transform>();
        private readonly List<Quaternion> _cocoonBase = new List<Quaternion>();
        private readonly List<bool> _cocoonSway = new List<bool>();
        private int[] _siblingCocoon;
        private readonly Transform[] _shrouds = new Transform[3];
        private readonly bool[] _shroudTurned = new bool[3];
        private Transform _toyHorse;
        private Vector3 _toyHorseCenter;
        private bool _horseSeen;
        private readonly List<Light> _lamps = new List<Light>();
        private readonly List<float> _lampBase = new List<float>();
        private Light _safeLight;

        // Oyuncu
        private FirstPersonController _player;
        private Vector3 _lastPlayerPos;
        private const float PlayerRadius = 0.3f;
        private const float PlayerProbeHeight = 0.9f;
        private readonly List<Vector3> _trail = new List<Vector3>();

        // Aktörler
        private NightmarePalaceSpider _spider;
        private NightmarePalaceChild[] _children;
        private readonly List<NightmarePalaceChild> _carried = new List<NightmarePalaceChild>();
        private FeltCharacterView[] _childFelt;      // kardeşlerin keçe rig'leri (Çocuk)
        private float[] _childTalkUntil;
        private NightmarePalaceHud _hud;
        private NightmarePalaceAudio _audio;

        // Durum
        private GameState _state = GameState.Intro;
        private int _rescued;
        private int _caughtCount;
        private int _doorLineIndex;
        private int _ripTarget = -1;
        private float _ripProgress;
        private bool _leaving;
        private float _time;
        private bool _objectiveHunted;

        // Kolaylaşan zorluk: her yakalanışta bir kademe (en fazla 3) kolaylaşır.
        private const int MaxAssist = 3;
        private static readonly float[] PatrolSpeedMul = { 1f, 0.85f, 0.7f, 0.55f };
        private static readonly float[] ChaseSpeedMul = { 1f, 0.82f, 0.66f, 0.5f };   // 5.0 → 4.1 → 3.3 → 2.5 (yürüyüşten yavaş)
        private static readonly float[] ViewDistanceMul = { 1f, 0.8f, 0.62f, 0.45f };
        private static readonly float[] HearDistanceMul = { 1f, 0.8f, 0.6f, 0.4f };
        private static readonly float[] LoseSightMul = { 1f, 0.75f, 0.5f, 0.35f };
        private static readonly float[] CatchDistanceMul = { 1f, 0.88f, 0.75f, 0.62f };
        private static readonly float[] RipHoldMul = { 1f, 0.75f, 0.55f, 0.35f };
        private static readonly float[] RespawnGrace = { 3f, 5f, 7f, 9f };
        private float _baseLoseSight;
        private float _baseHear;
        private float _catchDistanceNow;
        private float _ripHoldNow;

        private int AssistLevel => Mathf.Clamp(_caughtCount, 0, MaxAssist);

        private const string SpeakerBrother = "<color=#C8504A><b>Ağabey</b></color>\n";
        private const string SpeakerChild = "<color=#F2C46B><b>Kardeş</b></color>\n";
        private const string SpeakerChildFar = "<color=#F2C46B><b>Kardeş</b> <i>(uzaktan)</i></color>\n";

        private static readonly string[] DoorLines =
        {
            "“Çık dışarı. Sana bir şey yapmayacağım.”",
            "“Onları bana bırak. Ben büyüğüm.”",
            "“Babam beni böyle yaptı. Seni de yapacak.”",
            "“Abin seni öldürecek diyorlar, değil mi? … Haklılar belki.”"
        };

        private static readonly string[] CaughtLines =
        {
            "“Cenk meydanında karşında ağabeyin olmayacak.”",
            "“O da senin gibi bir halt beceremezdi.”",
            "“Senin iyiliğin için.”"
        };

        private static readonly string[] PickupLines =
        {
            "“Ağabey… geldin. Elimi bırakma.”",
            "“Sedirin altında nefesimi tuttum. Sen de duydun mu onu?”",
            "“Beni sardı… sonra gitti. Yine gelecek.”",
            "“O bizim ağabeyimiz mi? Neden öyle oldu?”",
            "“Annem nerede? …Sessiz ol, duyar.”"
        };

        // ------------------------------------------------------------------
        // Spider'ın okuduğu oyuncu bilgileri
        // ------------------------------------------------------------------

        public Vector3 PlayerPosition => _player != null ? _player.transform.position : _spawn;

        public Vector3 PlayerEyePosition => mainCamera != null
            ? mainCamera.transform.position
            : PlayerPosition + Vector3.up * eyeHeight;

        public bool PlayerIsSafe => _state != GameState.Playing || _corr == null || _corr.IsSafe(PlayerPosition);

        public NightmarePalaceSafeArea PlayerArea => _corr != null ? _corr.FindArea(PlayerPosition) : null;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            NightmarePalaceFelt.Begin();   // keçe diorama: önceki sahnenin keçe önbellekleri boşalır
            LoadWorld();
            BuildCorridor();
            ConfigureAtmosphere();
            SetupCamera();
            SetupPlayer();
            BuildLights();
            SetupProps();
            BuildChildren();
            BuildSpider();
            // Sahne kuruldu: keçe malzeme, karanlık keçe ışığı / sisi, post-process, "ev" dairesinin dikişi
            NightmarePalaceFelt.Apply(mainCamera, _loc != null ? _loc.Root : null, _safe, safeRadius);

            _audio = gameObject.AddComponent<NightmarePalaceAudio>();
            _audio.Build();

            _hud = new NightmarePalaceHud();
            _hud.Build();
            _hud.SetFadeImmediate(1f);
            UpdateCounters();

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
            _hasLocation = _loc != null
                           && _loc.Marker("PlayerSpawn") != null
                           && _loc.Marker("SafeZone") != null
                           && _loc.Marker("SpiderPatrol_01") != null
                           && _loc.Marker("SpiderPatrol_03") != null
                           && _loc.Marker("SpiderPatrol_04") != null
                           && _loc.Marker("SpiderPatrol_06") != null;

            if (!_hasLocation)
            {
                if (_loc != null && _loc.Root != null) Destroy(_loc.Root);
                _loc = null;
                NightmarePalaceFallback.World w = NightmarePalaceFallback.Build(transform);
                _spawn = w.Spawn;
                _safe = w.Safe;
                _exit = w.Exit;
                _spiderStart = w.SpiderStart;
                _patrol = w.Patrol;
                _siblingSpots = w.Siblings;
                _hideSpots.AddRange(w.Hides);
                _lampSpots.AddRange(w.Lamps);
                _roomMarkers.AddRange(w.Rooms);
                return;
            }

            _spawn = Ground(_loc.MarkerPosition("PlayerSpawn"));
            _safe = Ground(_loc.MarkerPosition("SafeZone", _spawn + Vector3.forward * 0.6f));

            _patrol = new Vector3[6];
            _patrol[0] = Ground(_loc.MarkerPosition("SpiderPatrol_01"));
            _patrol[2] = Ground(_loc.MarkerPosition("SpiderPatrol_03"));
            _patrol[3] = Ground(_loc.MarkerPosition("SpiderPatrol_04"));
            _patrol[5] = Ground(_loc.MarkerPosition("SpiderPatrol_06"));
            _patrol[1] = Ground(_loc.MarkerPosition("SpiderPatrol_02", Vector3.Lerp(_patrol[0], _patrol[2], 0.5f)));
            _patrol[4] = Ground(_loc.MarkerPosition("SpiderPatrol_05", Vector3.Lerp(_patrol[3], _patrol[5], 0.5f)));
            // MK_SpiderPatrol_07, 08 avluda: yaratık avlu kapısına sığmaz, kullanılmaz.

            _spiderStart = Ground(_loc.MarkerPosition("SpiderStart", Vector3.Lerp(_patrol[2], _patrol[3], 0.5f)));
            Vector3 bDir = _patrol[5] - _patrol[3];
            bDir.y = 0f;
            bDir = bDir.sqrMagnitude > 0.0001f ? bDir.normalized : Vector3.right;
            _exit = Ground(_loc.MarkerPosition("Exit", _patrol[5] + bDir * 2f));

            List<Transform> hides = _loc.FindAllWithPrefix("MK_Hide_");
            for (int i = 0; i < hides.Count; i++) _hideSpots.Add(Ground(hides[i].position));

            _siblingSpots = new Vector3[SiblingCount];
            for (int i = 0; i < SiblingCount; i++)
            {
                Vector3 fb = i < _hideSpots.Count ? _hideSpots[i] : _spawn + new Vector3(-3f, 0f, 4f + i * 3f);
                _siblingSpots[i] = Ground(_loc.MarkerPosition("Sibling_0" + (i + 1), fb));
            }

            List<Transform> lamps = _loc.FindAllWithPrefix("MK_Lamp_");
            for (int i = 0; i < lamps.Count; i++) _lampSpots.Add(lamps[i].position);

            List<Transform> rooms = _loc.FindAllWithPrefix("MK_Room_");
            for (int i = 0; i < rooms.Count; i++)
            {
                string n = rooms[i].name.Substring("MK_Room_".Length);
                _roomMarkers.Add(new KeyValuePair<string, Vector3>(n, Ground(rooms[i].position)));
            }

            Transform court = _loc.Marker("Courtyard");
            if (court != null)
            {
                _hasCourtyard = true;
                _courtyard = Ground(court.position);
            }
        }

        private void BuildCorridor()
        {
            _corr = new NightmarePalaceCorridor(_patrol[0], _patrol[2], _patrol[3], _patrol[5], _spiderStart,
                _spawn, _exit, _safe, safeKeepOut);
            _corr.SafeRadius = safeRadius;

            for (int i = 0; i < _roomMarkers.Count; i++)
            {
                string n = _roomMarkers[i].Key;
                if (n == "PrayerNiche") _corr.AddRoom(n, _roomMarkers[i].Value, 1.05f, 1.8f);
                else _corr.AddRoom(n, _roomMarkers[i].Value, roomHalfAlong, roomHalfAcross);
            }
            if (_hasCourtyard) _corr.SetCourtyard(_courtyard);
        }

        private void ConfigureAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.035f, 0.028f, 0.045f, 1f);
            RenderSettings.reflectionIntensity = 0.15f;

            // Sahnedeki yönlü ışık: çok sönük, soğuk ay ışığı (gölgeli; sadece avludan sızar).
            Light moon = null;
            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type != LightType.Directional) continue;
                if (moon == null) moon = lights[i];
                else lights[i].enabled = false;
            }
            if (moon == null)
            {
                GameObject moonGo = new GameObject("NP_Moon");
                moon = moonGo.AddComponent<Light>();
                moon.type = LightType.Directional;
            }
            moon.color = new Color(0.45f, 0.48f, 0.75f, 1f);
            moon.intensity = 0.08f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(62f, 140f, 0f);
            RenderSettings.sun = moon;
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
            mainCamera.farClipPlane = 40f;
            mainCamera.fieldOfView = 70f;
            LocationAtmosphere.ApplyPostFx(mainCamera, LocationAtmosphere.PostFx.Nightmare);
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = fogColor;
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("NP_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = 0f;
            TeleportPlayer(_spawn, YawOf(_corr.DirA));
            LockPlayer(true);
        }

        private void BuildLights()
        {
            Transform lampRoot = new GameObject("NP_Lamps").transform;
            lampRoot.SetParent(transform, false);

            // Hasta yeşil, sönük, gölgesiz, kısa menzilli fenerler.
            for (int i = 0; i < _lampSpots.Count; i++)
            {
                GameObject go = new GameObject("NP_Lamp_" + (i + 1).ToString("00"));
                go.transform.SetParent(lampRoot, false);
                go.transform.position = _lampSpots[i];
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.45f, 0.95f, 0.55f, 1f);
                l.intensity = 0.9f;
                l.range = 4.2f;
                l.shadows = LightShadows.None;
                _lamps.Add(l);
                _lampBase.Add(l.intensity);
            }

            // Tek sıcak ışık: girişteki daire ("ev").
            GameObject safeGo = new GameObject("NP_SafeLight");
            safeGo.transform.SetParent(transform, false);
            safeGo.transform.position = _safe + Vector3.up * 0.7f;
            _safeLight = safeGo.AddComponent<Light>();
            _safeLight.type = LightType.Point;
            _safeLight.color = new Color(1f, 0.70f, 0.40f, 1f);
            _safeLight.intensity = 2.4f;
            _safeLight.range = 5f;
            _safeLight.shadows = LightShadows.None;

            Material glow = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.72f, 0.45f), 0.1f, 0f,
                new Color(1.2f, 0.7f, 0.35f));
            TrainingVisualUtils.CreatePart("NP_SafeGlow", PrimitiveType.Cylinder, transform,
                _safe + Vector3.up * 0.05f, Vector3.zero, new Vector3(2.1f, 0.005f, 2.1f), glow);
        }

        private void SetupProps()
        {
            _siblingCocoon = new int[SiblingCount];
            for (int i = 0; i < SiblingCount; i++) _siblingCocoon[i] = -1;
            if (_loc == null) return;

            for (int i = 1; i <= 6; i++)
            {
                Transform c = _loc.Find("Cocoon_0" + i);
                if (c == null) continue;
                foreach (Collider col in c.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                _cocoons.Add(c);
                _cocoonBase.Add(c.rotation);
                _cocoonSway.Add(true);
            }

            // Hangi kardeş hangi kozanın içinde: konum yakınlığıyla (Cocoon_01 -> Sibling_01, Cocoon_04 -> Sibling_03).
            for (int s = 0; s < SiblingCount; s++)
            {
                float best = 0.7f;
                for (int c = 0; c < _cocoons.Count; c++)
                {
                    float d = NightmarePalaceCorridor.FlatDistance(_cocoons[c].position, _siblingSpots[s]);
                    if (d < best)
                    {
                        best = d;
                        _siblingCocoon[s] = c;
                    }
                }
            }

            for (int i = 0; i < 3; i++) _shrouds[i] = _loc.Find("Shroud_0" + (i + 1));

            _toyHorse = _loc.Find("ToyHorse");
            if (_toyHorse != null) _toyHorseCenter = BoundsCenter(_toyHorse);
        }

        private void BuildChildren()
        {
            Color[] cloth =
            {
                new Color(0.55f, 0.20f, 0.22f),
                new Color(0.22f, 0.32f, 0.48f),
                new Color(0.62f, 0.58f, 0.50f),
                new Color(0.28f, 0.40f, 0.26f),
                new Color(0.50f, 0.36f, 0.16f)
            };
            Color cap = new Color(0.82f, 0.78f, 0.70f);

            _children = new NightmarePalaceChild[SiblingCount];
            _childFelt = new FeltCharacterView[SiblingCount];
            _childTalkUntil = new float[SiblingCount];
            for (int i = 0; i < SiblingCount; i++)
            {
                NightmarePalaceChild c = NightmarePalaceChild.Create("NP_Kardes_" + (i + 1), _siblingSpots[i],
                    cloth[i], cap, transform);
                c.Index = i;
                c.PickupLine = PickupLines[i];
                c.HideAt(_siblingSpots[i], _corr.ProjectCorridor(_siblingSpots[i]));
                _childFelt[i] = FeltChild(c);
                if (_siblingCocoon[i] >= 0)
                {
                    c.InCocoon = true;
                    c.gameObject.SetActive(false);
                }
                _children[i] = c;
            }
        }

        private void BuildSpider()
        {
            Transform root = _loc != null ? _loc.Find("Spider_Root") : null;
            if (root == null)
            {
                root = NightmarePalaceFallback.BuildCubeSpider(_corr.Corner, -_corr.DirA, transform);
            }

            Transform head = FindDeep(root, "Spider_Head");
            Transform fwd = FindDeep(root, "Spider_Forward");
            Transform[] legs = new Transform[8];
            for (int i = 0; i < 8; i++) legs[i] = FindDeep(root, "Spider_Leg_0" + (i + 1));

            Vector3[] waypoints =
            {
                _corr.ProjectSpider(_patrol[0]),
                _corr.ProjectSpider(_patrol[1]),
                _corr.ProjectSpider(_patrol[2]),
                _corr.Corner,
                _corr.ProjectSpider(_patrol[3]),
                _corr.ProjectSpider(_patrol[4]),
                _corr.ProjectSpider(_patrol[5])
            };

            _spider = root.gameObject.AddComponent<NightmarePalaceSpider>();
            _spider.patrolSpeed = spiderPatrolSpeed;
            _spider.chaseSpeed = spiderChaseSpeed;
            _spider.viewDistance = spiderViewDistance;
            _spider.Init(this, _corr, head, fwd, legs, waypoints, mainCamera != null ? mainCamera.transform : null);
            _spider.ResetTo(_corr.Corner, -_corr.DirA, 3, 1);
            _baseLoseSight = _spider.loseSightSeconds;
            _baseHear = _spider.hearDistance;
            ApplyDifficulty();
        }

        /// <summary>Yakalanma sayısına göre yaratığı yavaşlatır, algısını köreltir, kozaları kolaylaştırır.</summary>
        private void ApplyDifficulty()
        {
            int a = AssistLevel;
            _catchDistanceNow = catchDistance * CatchDistanceMul[a];
            _ripHoldNow = ripHoldSeconds * RipHoldMul[a];
            if (_spider == null) return;
            _spider.patrolSpeed = spiderPatrolSpeed * PatrolSpeedMul[a];
            _spider.chaseSpeed = spiderChaseSpeed * ChaseSpeedMul[a];
            _spider.viewDistance = spiderViewDistance * ViewDistanceMul[a];
            _spider.hearDistance = _baseHear * HearDistanceMul[a];
            _spider.loseSightSeconds = _baseLoseSight * LoseSightMul[a];
        }

        // ------------------------------------------------------------------
        // Oyun akışı
        // ------------------------------------------------------------------

        private IEnumerator IntroRoutine()
        {
            _state = GameState.Intro;
            LockPlayer(true);
            RefreshObjective();

            // Nasıl oynanır kartı: oyun (timeScale 0) "Devam Et"e kadar bekler; ekran arkada karanlık kalır.
            yield return MissionBriefing.ShowAndWait(
                "KÂBUS — KARDEŞLERİ TOPLA",
                "Kâbusa dönmüş harem koridorunda beş küçük kardeşin saklanıyor; örümceğe dönüşmüş ağabeyin koridorda dolaşıyor.",
                new[]
                {
                    "Sağ üstteki <b>sıcak-soğuk çubuğunu</b> izle: <b>Soğuk</b> = uzaktasın, <b>Ilık</b> = yaklaşıyorsun, <b>Sıcak!</b> = saklanan kardeş çok yakında. Çubuk doldukça yaklaşıyorsun.",
                    "Kardeşe bakıp " + GameInput.Hint("<b>E</b>", "<b>X</b>") + " ile elinden tut (aynı anda en fazla 2). Kozaya sarılmış olanlarda " + GameInput.Hint("<b>E</b>", "<b>X</b>") + " tuşunu basılı tutup kozayı yırt.",
                    "Kardeşlerini girişteki turuncu <b>ışıklı daireye</b> götür. Işık güvenlidir: içine girdiğin an elindeki kardeşler kurtulur. Elin doluyken çubuk ışığı gösterir.",
                    "Ağabey koridorda avlanır ama <b>odalara sığmaz</b>. Seni görürse bir odaya ya da ışığa kaç. Yakalanırsan elindeki kardeşler yeniden saklanır; kurtardıkların kurtulmuş kalır.",
                    "Her yakalanışta kâbus hafifler: ağabey yavaşlar, seni daha zor görür. Beş kardeşi de ışığa getirince kâbus biter."
                },
                GameInput.Hint(
                    "Yürü: WASD  •  Bak: Fare  •  Koş: Shift  •  Elinden tut / kozayı yırt: E (basılı tut)  •  Çıkış: Tab",
                    "Yürü: Sol çubuk  •  Bak: Sağ çubuk  •  Koş: L3 / B  •  Elinden tut / kozayı yırt: X (basılı tut)  •  Çıkış: View"));

            LockPlayer(true);
            _audio.SetDroneLevel(0.32f);
            _hud.FadeTo(0f, 3f);
            yield return new WaitForSeconds(1.4f);

            // Uzaktan bir çocuk sesi.
            NightmarePalaceChild far = null;
            for (int i = _children.Length - 1; i >= 0; i--)
            {
                if (_children[i].gameObject.activeInHierarchy)
                {
                    far = _children[i];
                    break;
                }
            }
            if (far != null) far.PlayWhimper(0.9f);
            _hud.ShowSubtitle(SpeakerChildFar + "“Ağabey… saklandık. Bizi bul.”", 4.2f, false);
            yield return LineWait(4.8f);

            _hud.ShowSubtitle(Inner("Ağabeyim nerede?"), 3f, false);
            yield return LineWait(4.6f); // cevap yok

            _hud.ShowSubtitle(Inner("Beş kardeşi bul, elinden tut, ışıklı daireye getir. Koridor onun. Odalara sığmaz."), 5.5f);
            LockPlayer(false);
            _state = GameState.Playing;
            _objectiveHunted = false;
            RefreshObjective();
            _spider.SetAIEnabled(true, 2f);
        }

        private IEnumerator CaughtRoutine()
        {
            _state = GameState.Caught;
            LockPlayer(true);
            _spider.SetAIEnabled(false, 0f);
            _hud.SetPrompt(null);
            _hud.SetHoldProgress(-1f);
            _ripProgress = 0f;
            _ripTarget = -1;
            _caughtCount++;
            ApplyDifficulty();
            int assist = AssistLevel;
            RefreshObjective();

            _audio.PlayCaught();
            _hud.FadeTo(1f, 0.2f);
            yield return new WaitForSeconds(0.4f);

            _spider.Speak();
            _hud.ShowSubtitle(SpeakerBrother + CaughtLines[Random.Range(0, CaughtLines.Length)], 4.2f, false);

            TeleportPlayer(_safe, YawOf(_corr.DirA));
            _spider.ResetTo(_corr.Corner, -_corr.DirA, 3, 1);

            // Yanındaki çocuklar:
            //  1. yakalanış: yaratık alır, rastgele boş bir saklanma yerine bırakır (asıl tasarım).
            //  2. yakalanış: ilk bulunduğu yere geri döner (yeri zaten biliniyor).
            //  3+ yakalanış: çocuklar elini bırakmaz, oyuncuyla birlikte ışıkta uyanır ve kurtulur (ilerleme garanti).
            int lostCount = _carried.Count;
            if (assist >= MaxAssist)
            {
                for (int i = 0; i < _carried.Count; i++) _carried[i].WarpTo(_safe);
                DeliverCarried();
            }
            else
            {
                for (int i = 0; i < _carried.Count; i++)
                {
                    NightmarePalaceChild c = _carried[i];
                    Vector3 spot = assist >= 2 ? _siblingSpots[c.Index] : PickFreeHideSpot();
                    c.HideAt(spot, _corr.ProjectCorridor(spot));
                }
                _carried.Clear();
            }
            UpdateCounters();

            // Karanlıktaki yakalanma satırı: tıkla geçer. Örümcek AI'ı bu sırada kapalı; geçmek yalnızca
            // bekleyişi kısaltır, AI yine aynı RespawnGrace ile açılır (kovalamaca mantığı değişmez).
            yield return LineWait(4.4f);
            _hud.FadeTo(0f, 1.4f);
            yield return new WaitForSeconds(0.5f);

            if (_rescued >= SiblingCount)
            {
                StartCoroutine(EndingRoutine());
                yield break;
            }

            if (assist == 1) _hud.ShowSubtitle(Inner("Kâbus biraz hafifledi… Ağabey artık daha yavaş. Görürse bir odaya kaç."), 4.5f);
            else if (assist == 2) _hud.ShowSubtitle(Inner(lostCount > 0
                ? "Ağabey yoruldu, beni zor görüyor. Kardeşler ilk saklandıkları yere döndü."
                : "Ağabey yoruldu, beni zor görüyor."), 4.5f);
            else _hud.ShowSubtitle(Inner("Ağabey artık bana yetişemiyor. Kardeşler elimi bırakmayacak."), 4.5f);

            LockPlayer(false);
            _state = GameState.Playing;
            _objectiveHunted = false;
            RefreshObjective();
            _spider.SetAIEnabled(true, RespawnGrace[assist]);
        }

        private IEnumerator EndingRoutine()
        {
            _state = GameState.Ending;
            RefreshObjective();
            _spider.SetAIEnabled(false, 0f);
            _hud.SetPrompt(null);
            _hud.SetHoldProgress(-1f);
            yield return new WaitForSeconds(1.4f);

            LockPlayer(true);
            _hud.FadeTo(1f, 0.8f);
            yield return new WaitForSeconds(0.9f);

            // Yaratık koridorun ortasında, oyuncuya dönük; oyuncu dairede ona bakıyor.
            float along = Mathf.Min(-0.5f, _corr.AlongA(_safe) + 7.5f);
            Vector3 sp = _corr.PointA(along);
            _spider.PlaceAt(sp, -_corr.DirA);
            _spider.SetForceLook(true);
            Vector3 toSpider = sp - _safe;
            toSpider.y = 0f;
            TeleportPlayer(_safe, toSpider.sqrMagnitude > 0.01f ? YawOf(toSpider) : YawOf(_corr.DirA));

            _hud.FadeTo(0f, 1.5f);
            yield return new WaitForSeconds(1.8f);

            _spider.SetCollapse(1f);
            yield return new WaitForSeconds(2.4f);

            _spider.Speak();
            _hud.ShowSubtitle(SpeakerBrother + "“Hepsini topladın.”", 3.6f, false);
            yield return LineWait(4.0f);
            _spider.Speak();
            _hud.ShowSubtitle(SpeakerBrother + "“Ben kimseyi toplayamadım.”", 4.0f, false);
            yield return LineWait(4.4f);
            _spider.Speak();
            _hud.ShowSubtitle(SpeakerBrother + "“…Ağabeyim nerede, diye sormuştun.”", 4.6f, false);
            yield return LineWait(5.0f);

            _audio.SetDroneLevel(0f);
            _hud.FadeTo(1f, 3.5f);
            yield return new WaitForSeconds(4.0f);

            _hud.HideSubtitle();
            ObjectiveHUD.Hide();
            TitleCardSkip card = new TitleCardSkip(); // sol tık ara yazının tamamını geçer (hızlı söner)
            _hud.ShowCenterText("Uyandım. Ağabeyim hala sağdı.\nBundan utandım.", 2f);
            yield return card.Wait(5.5f);

            PlayerPrefs.SetInt(PrefsKey, _caughtCount);
            PlayerPrefs.Save();
            _hud.HideCenterText(card.Fade(1.5f));
            yield return card.Wait(2f);

            LeaveGame(true);
        }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_leaving) return;
            float dt = Time.deltaTime;
            _time += dt;
            Keyboard kb = Keyboard.current;
            bool briefingBlocks = MissionBriefing.BlocksInput;

            if (!briefingBlocks && GameInput.ExitPressed)
            {
                LeaveGame();
                return;
            }

            if (_state == GameState.Playing)
            {
                // "Nasıl oynanır" kartı (H) açıkken oyun durur, girdi oyuna geçmez.
                if (!briefingBlocks) UpdatePlaying(kb, dt);
            }
            else
            {
                _hud.SetPrompt(null);
                _hud.SetHoldProgress(-1f);
            }

            UpdateHeatMeter();
            UpdateFollowers();
            UpdateCocoons();
            UpdateLights();
            UpdateThreat(dt);
            _hud.Tick(dt);
        }

        // Sıcak-soğuk çubuğu (Saklambaç'takiyle aynı eşikler): en yakın saklı kardeşe uzaklık.
        // El doluysa ya da saklı kardeş kalmadıysa hedef ışıklı daire olur.
        private static readonly Color HeatHotColor = new Color(1f, 0.42f, 0.22f, 1f);
        private static readonly Color HeatWarmColor = new Color(1f, 0.82f, 0.35f, 1f);
        private static readonly Color HeatColdColor = new Color(0.45f, 0.70f, 1f, 1f);

        private void UpdateHeatMeter()
        {
            if (_hud == null) return;
            if (_state != GameState.Playing || _children == null)
            {
                _hud.SetHeatVisible(false);
                return;
            }

            Vector3 pp = PlayerPosition;
            float best = float.MaxValue;
            bool towardLight = _carried.Count >= maxCarried;
            if (!towardLight)
            {
                for (int i = 0; i < _children.Length; i++)
                {
                    NightmarePalaceChild c = _children[i];
                    if (c == null || c.State != NightmarePalaceChild.ChildState.Hidden) continue;
                    Vector3 d3 = c.GroundPosition - pp;
                    d3.y = 0f;
                    float dist = d3.magnitude;
                    if (dist < best) best = dist;
                }
                if (best == float.MaxValue) towardLight = true;
            }

            if (towardLight)
            {
                if (_carried.Count == 0)
                {
                    _hud.SetHeatVisible(false);
                    return;
                }
                Vector3 toSafe = _safe - pp;
                toSafe.y = 0f;
                best = toSafe.magnitude;
            }

            _hud.SetHeatVisible(true);
            float heat = 1f - Mathf.Clamp01((best - 2f) / 16f);
            string suffix = towardLight ? " (ışık)" : "";
            // Yakalandıkça ipucu güçlenir: yaklaşık mesafe de gösterilir.
            if (AssistLevel >= 1) suffix += "  ~" + Mathf.Max(1, Mathf.RoundToInt(best)) + " m";
            if (best < 5f) _hud.SetHeat(heat, "Sıcak!" + suffix, HeatHotColor);
            else if (best < 11f) _hud.SetHeat(heat, "Ilık" + suffix, HeatWarmColor);
            else _hud.SetHeat(heat, "Soğuk" + suffix, HeatColdColor);
        }

        private void LateUpdate()
        {
            ResolvePlayerCollision();
            RecordTrail();
            UpdateFeltChildren();
        }

        /// <summary>
        /// Saklanan kardeşe keçe Çocuk rig'i takar. Rig figürün "Visual" çocuğuna taşınır ki çömelme (dikey basılma),
        /// titreme ve yürüyüş zıplaması rig'e de geçsin. Gece kâbusu: loş.
        /// </summary>
        private static FeltCharacterView FeltChild(NightmarePalaceChild c)
        {
            if (c == null) return null;
            FeltCharacterView v = FeltCharacters.Attach(c.transform, FeltCharacterId.Cocuk, 1.0f);
            if (v == null) return null;
            Transform visual = c.transform.Find("Visual");
            if (visual != null) v.transform.SetParent(visual, true);
            v.SetBrightness(0.5f);
            return v;
        }

        /// <summary>Kardeş rig'leri: konuşma jesti süresi; kurtarılıp ışıklı daireye oturanlar biraz aydınlanır.</summary>
        private void UpdateFeltChildren()
        {
            if (_childFelt == null || _children == null) return;
            for (int i = 0; i < _childFelt.Length; i++)
            {
                FeltCharacterView v = _childFelt[i];
                if (v == null || _children[i] == null) continue;
                v.SetTalking(Time.time < _childTalkUntil[i]);
                v.SetBrightness(_children[i].State == NightmarePalaceChild.ChildState.Rescued ? 0.75f : 0.5f);
            }
        }

        private void UpdatePlaying(Keyboard kb, float dt)
        {
            Vector3 pp = PlayerPosition;

            // Yakalanma: sadece koridorda (dairenin dışında).
            if (_spider != null && _spider.AIEnabled && !_corr.IsSafe(pp)
                && NightmarePalaceCorridor.FlatDistance(_spider.GroundPosition, pp) <= _catchDistanceNow)
            {
                StartCoroutine(CaughtRoutine());
                return;
            }

            // Görev paneli: ağabey seni avlarken "kaç" talimatı göster.
            bool hunted = _spider != null && _spider.IsHunting && !_corr.IsSafe(pp);
            if (hunted != _objectiveHunted)
            {
                _objectiveHunted = hunted;
                RefreshObjective();
            }

            // Kurtarma
            if (_carried.Count > 0 && _corr.InSafeCircle(pp))
            {
                RescueCarried();
                if (_state != GameState.Playing) return;
            }

            HandleAreaEvents(_corr.FindArea(pp));
            UpdateInteraction(kb, dt);
        }

        private void HandleAreaEvents(NightmarePalaceSafeArea area)
        {
            if (area == null || area.Name == null) return;

            // Cariye odasına ilk girişte kefenli figür çok yavaşça başını çevirir (altyazı yok).
            if (area.Name.StartsWith("Concubine_"))
            {
                int idx;
                if (int.TryParse(area.Name.Substring("Concubine_".Length), out idx))
                {
                    idx -= 1;
                    if (idx >= 0 && idx < 3 && !_shroudTurned[idx] && _shrouds[idx] != null)
                    {
                        _shroudTurned[idx] = true;
                        StartCoroutine(TurnShroudRoutine(_shrouds[idx]));
                    }
                }
            }

            // Çocuk odasında devrilmiş tahta ata bakınca.
            if (area.Name == "Children" && !_horseSeen && _toyHorse != null && mainCamera != null)
            {
                Vector3 to = _toyHorseCenter - mainCamera.transform.position;
                if (to.magnitude < 4.5f && Vector3.Dot(mainCamera.transform.forward, to.normalized) > 0.88f)
                {
                    _horseSeen = true;
                    _hud.ShowSubtitle(Inner("Bu benim atımdı."), 3.5f);
                }
            }
        }

        private IEnumerator TurnShroudRoutine(Transform shroud)
        {
            Vector3 pivot = BoundsCenter(shroud);
            const float total = 16f;
            const float duration = 7f;
            float t = 0f;
            float done = 0f;
            yield return new WaitForSeconds(1.2f);
            while (t < duration && shroud != null)
            {
                t += Time.deltaTime;
                float target = total * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                shroud.RotateAround(pivot, Vector3.up, target - done);
                done = target;
                yield return null;
            }
        }

        // ------------------------------------------------------------------
        // Etkileşim
        // ------------------------------------------------------------------

        private void UpdateInteraction(Keyboard kb, float dt)
        {
            bool isCocoon;
            int target = FindInteractTarget(out isCocoon);
            if (target < 0)
            {
                _hud.SetPrompt(null);
                _hud.SetHoldProgress(-1f);
                _ripTarget = -1;
                _ripProgress = 0f;
                return;
            }

            if (isCocoon)
            {
                _hud.SetPrompt(GameInput.Hint("[E] Kozayı yırt (basılı tut)", "[X] Kozayı yırt (basılı tut)"));
                if (_ripTarget != target)
                {
                    _ripTarget = target;
                    _ripProgress = 0f;
                }
                bool held = GameInput.InteractHeld;
                _ripProgress = held
                    ? _ripProgress + dt / Mathf.Max(0.1f, _ripHoldNow)
                    : Mathf.MoveTowards(_ripProgress, 0f, dt * 1.5f);
                _hud.SetHoldProgress(_ripProgress > 0.001f ? _ripProgress : -1f);
                if (_ripProgress >= 1f)
                {
                    RipCocoon(target);
                    _ripProgress = 0f;
                    _ripTarget = -1;
                    _hud.SetHoldProgress(-1f);
                }
                return;
            }

            _ripTarget = -1;
            _ripProgress = 0f;
            _hud.SetHoldProgress(-1f);
            if (_carried.Count >= maxCarried)
            {
                _hud.SetPrompt("Ellerin dolu — önce onları ışığa götür");
                return;
            }
            _hud.SetPrompt(GameInput.Hint("[E] Elinden tut", "[X] Elinden tut"));
            if (GameInput.InteractPressed)
            {
                PickUp(target);
            }
        }

        private int FindInteractTarget(out bool isCocoon)
        {
            isCocoon = false;
            if (mainCamera == null || _children == null) return -1;
            Vector3 camPos = mainCamera.transform.position;
            Vector3 camFwd = mainCamera.transform.forward;
            Vector3 pp = PlayerPosition;

            int best = -1;
            float bestDot = 0.55f;
            for (int i = 0; i < _children.Length; i++)
            {
                NightmarePalaceChild c = _children[i];
                if (c == null || c.State != NightmarePalaceChild.ChildState.Hidden) continue;

                Vector3 point;
                float range = interactDistance;
                if (c.InCocoon && _siblingCocoon[i] >= 0)
                {
                    Transform cocoon = _cocoons[_siblingCocoon[i]];
                    point = cocoon != null ? BoundsCenter(cocoon) : c.GroundPosition + Vector3.up;
                    range += 0.3f;
                }
                else
                {
                    point = c.GroundPosition + Vector3.up * 0.45f;
                }

                if (NightmarePalaceCorridor.FlatDistance(pp, point) > range) continue;
                Vector3 to = point - camPos;
                if (to.sqrMagnitude < 0.0001f) continue;
                float dot = Vector3.Dot(camFwd, to.normalized);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    best = i;
                    isCocoon = c.InCocoon;
                }
            }
            return best;
        }

        private void RipCocoon(int childIndex)
        {
            NightmarePalaceChild c = _children[childIndex];
            int ci = _siblingCocoon[childIndex];
            _audio.PlayRip();
            if (ci >= 0)
            {
                _cocoonSway[ci] = false;
                StartCoroutine(ShrinkCocoonRoutine(_cocoons[ci]));
            }
            c.InCocoon = false;
            c.gameObject.SetActive(true);
            c.HideAt(_siblingSpots[childIndex], PlayerPosition);
            c.PlayWhimper(0.75f);
        }

        private IEnumerator ShrinkCocoonRoutine(Transform cocoon)
        {
            if (cocoon == null) yield break;
            Vector3 s0 = cocoon.localScale;
            const float dur = 0.5f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = t / dur;
                cocoon.localScale = Vector3.Lerp(s0, s0 * 0.02f, u * u);
                yield return null;
            }
            cocoon.gameObject.SetActive(false);
        }

        private void PickUp(int index)
        {
            NightmarePalaceChild c = _children[index];
            c.StartFollow();
            _carried.Add(c);
            _hud.ShowSubtitle(SpeakerChild + c.PickupLine, 3.6f);
            if (_childTalkUntil != null && index < _childTalkUntil.Length) _childTalkUntil[index] = Time.time + 3.2f;
            UpdateCounters();
        }

        private void RescueCarried()
        {
            DeliverCarried();
            UpdateCounters();

            if (_rescued >= SiblingCount)
            {
                StartCoroutine(EndingRoutine());
            }
        }

        /// <summary>Eldeki çocukları ışıklı dairedeki yerlerine oturtur (bitiş kontrolü yapmaz).</summary>
        private void DeliverCarried()
        {
            if (_carried.Count == 0) return;
            for (int i = 0; i < _carried.Count; i++)
            {
                Vector3 seat = SeatPosition(_rescued);
                _carried[i].RescueAt(seat, _safe);
                _rescued++;
            }
            _carried.Clear();
            _audio.PlayRescue();
        }

        private Vector3 SeatPosition(int k)
        {
            Vector3 dir = Quaternion.Euler(0f, k * 72f + 36f, 0f) * _corr.DirA;
            return _safe + dir * 0.7f;
        }

        private Vector3 PickFreeHideSpot()
        {
            List<Vector3> candidates = new List<Vector3>();
            for (int i = 0; i < _hideSpots.Count; i++)
            {
                Vector3 h = _hideSpots[i];
                if (NightmarePalaceCorridor.FlatDistance(h, _safe) < 4f) continue;
                bool taken = false;
                for (int c = 0; c < _children.Length; c++)
                {
                    NightmarePalaceChild ch = _children[c];
                    if (ch == null || ch.State != NightmarePalaceChild.ChildState.Hidden) continue;
                    Vector3 cp = ch.InCocoon ? _siblingSpots[c] : ch.GroundPosition;
                    if (NightmarePalaceCorridor.FlatDistance(cp, h) < 0.8f)
                    {
                        taken = true;
                        break;
                    }
                }
                if (!taken) candidates.Add(h);
            }
            if (candidates.Count == 0)
            {
                if (_hideSpots.Count > 0) return _hideSpots[Random.Range(0, _hideSpots.Count)];
                return _siblingSpots[Random.Range(0, _siblingSpots.Length)];
            }
            return candidates[Random.Range(0, candidates.Count)];
        }

        // ------------------------------------------------------------------
        // Takip izi
        // ------------------------------------------------------------------

        private void UpdateFollowers()
        {
            for (int k = 0; k < _carried.Count; k++)
            {
                NightmarePalaceChild c = _carried[k];
                float d = 1.1f + k * 0.85f;
                c.SetFollowTarget(GetTrailPoint(d, c.GroundPosition));
            }
        }

        private void RecordTrail()
        {
            if (_player == null) return;
            Vector3 p = _player.transform.position;
            p.y = 0f;
            if (_trail.Count == 0 || NightmarePalaceCorridor.FlatDistance(_trail[_trail.Count - 1], p) >= 0.2f)
            {
                _trail.Add(p);
                if (_trail.Count > 400) _trail.RemoveAt(0);
            }
        }

        /// <summary>Oyuncunun yürüdüğü iz boyunca, oyuncudan distance kadar gerideki nokta.</summary>
        private Vector3 GetTrailPoint(float distance, Vector3 fallback)
        {
            Vector3 prev = PlayerPosition;
            prev.y = 0f;
            float acc = 0f;
            for (int i = _trail.Count - 1; i >= 0; i--)
            {
                Vector3 p = _trail[i];
                float seg = NightmarePalaceCorridor.FlatDistance(prev, p);
                if (acc + seg >= distance)
                {
                    float t = (distance - acc) / Mathf.Max(seg, 0.0001f);
                    return Vector3.Lerp(prev, p, t);
                }
                acc += seg;
                prev = p;
            }
            return fallback;
        }

        // ------------------------------------------------------------------
        // Atmosfer güncellemeleri
        // ------------------------------------------------------------------

        private void UpdateCocoons()
        {
            for (int i = 0; i < _cocoons.Count; i++)
            {
                Transform c = _cocoons[i];
                if (c == null || !_cocoonSway[i]) continue;
                float ph = i * 1.7f;
                float ax = 2.2f * Mathf.Sin(_time * 0.55f + ph);
                float az = 1.8f * Mathf.Sin(_time * 0.4f + ph * 1.3f);

                // Yırtılırken sarsılır.
                if (_ripTarget >= 0 && _siblingCocoon[_ripTarget] == i && _ripProgress > 0f)
                {
                    ax += Mathf.Sin(_time * 37f) * 6f * _ripProgress;
                    az += Mathf.Sin(_time * 29f + 1f) * 5f * _ripProgress;
                }
                c.rotation = Quaternion.AngleAxis(ax, Vector3.right) * Quaternion.AngleAxis(az, Vector3.forward) * _cocoonBase[i];
            }
        }

        private void UpdateLights()
        {
            for (int i = 0; i < _lamps.Count; i++)
            {
                if (_lamps[i] == null) continue;
                float n = Mathf.PerlinNoise(_time * 2.6f, i * 3.1f);
                _lamps[i].intensity = _lampBase[i] * (0.7f + 0.45f * n);
            }
            if (_safeLight != null)
            {
                _safeLight.intensity = 2.4f * (0.92f + 0.08f * Mathf.PerlinNoise(_time * 1.5f, 7.7f));
            }
        }

        private void UpdateThreat(float dt)
        {
            float threat = 0f;
            if (_spider != null && _player != null && _state == GameState.Playing)
            {
                float d = NightmarePalaceCorridor.FlatDistance(_spider.GroundPosition, PlayerPosition);
                threat = 1f - Mathf.Clamp01((d - 2f) / 14f);
                if (_spider.IsHunting) threat = Mathf.Max(threat, 0.35f);
                if (_corr.IsSafe(PlayerPosition)) threat *= 0.6f;
            }
            if (_state == GameState.Ending) threat = 0.3f;
            _audio.Tick(threat, dt);
            _hud.SetVignette01(0.3f + threat * 0.7f);
        }

        private void UpdateCounters()
        {
            RefreshObjective();
        }

        /// <summary>Sol üstteki ortak GÖREV panelini o anki duruma göre günceller.</summary>
        private void RefreshObjective()
        {
            string progress = "Kurtarılan: " + _rescued + "/" + SiblingCount
                              + "  •  Elinde: " + _carried.Count + "/" + maxCarried;
            int assist = AssistLevel;
            if (assist > 0 && _state != GameState.Ending)
            {
                progress += assist >= MaxAssist
                    ? "\n<color=#9FD49F>Kâbus hafifledi: ağabey sana yetişemez, kardeşler elini bırakmaz.</color>"
                    : "\n<color=#9FD49F>Kâbus hafifledi: ağabey daha yavaş ve seni daha zor görüyor.</color>";
            }

            switch (_state)
            {
                case GameState.Intro:
                    ObjectiveHUD.Set("Kardeşlerini bul ve ışıklı daireye götür", progress);
                    return;
                case GameState.Caught:
                    ObjectiveHUD.Set("Yakalandın! Işıklı dairede yeniden başlıyorsun", progress);
                    return;
                case GameState.Ending:
                    ObjectiveHUD.Set("Bütün kardeşlerini kurtardın!", "Kurtarılan: " + _rescued + "/" + SiblingCount);
                    return;
            }

            if (_objectiveHunted)
            {
                ObjectiveHUD.Set("Ağabey seni gördü! Bir odaya ya da ışığa kaç", progress);
                return;
            }

            bool anyHidden = false;
            if (_children != null)
            {
                for (int i = 0; i < _children.Length; i++)
                {
                    if (_children[i] != null && _children[i].State == NightmarePalaceChild.ChildState.Hidden)
                    {
                        anyHidden = true;
                        break;
                    }
                }
            }

            if (_carried.Count > 0 && (_carried.Count >= maxCarried || !anyHidden))
                ObjectiveHUD.Set("Kardeşlerini girişteki ışıklı daireye götür", progress);
            else if (_carried.Count > 0)
                ObjectiveHUD.Set("Işığa götür ya da bir kardeş daha bul", progress);
            else
                ObjectiveHUD.Set("Saklanan kardeşlerini bul (sıcak-soğuk çubuğunu izle)", progress);
        }

        // ------------------------------------------------------------------
        // Spider geri çağrıları
        // ------------------------------------------------------------------

        public void OnSpiderDoorLine()
        {
            if (_state != GameState.Playing) return;
            if (_doorLineIndex >= DoorLines.Length) return; // sırayla, tekrar etmeden
            _spider.Speak();
            _hud.ShowSubtitle(SpeakerBrother + DoorLines[_doorLineIndex], 4.6f);
            _doorLineIndex++;
        }

        public void OnSpiderSpotted()
        {
            if (_state == GameState.Playing && _audio != null) _audio.PlaySting();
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

        private void TeleportPlayer(Vector3 position, float yaw)
        {
            if (_player == null) return;
            position.y = 0f;
            _player.Initialize(mainCamera, position, yaw);
            _lastPlayerPos = position;
            _trail.Clear();
        }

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

        private static string Inner(string text)
        {
            return "<i><color=#BFB6C8>" + text + "</color></i>";
        }

        private static float YawOf(Vector3 dir)
        {
            return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }

        private static Vector3 Ground(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private static Transform FindDeep(Transform root, string objectName)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == objectName) return t;
            }
            return null;
        }

        private static Vector3 BoundsCenter(Transform t)
        {
            Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return t.position;
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b.center;
        }

        private void LeaveGame(bool completed = false)
        {
            if (_leaving) return;
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (completed)
            {
                WakeIntoChapterTwoDawn();
                return;
            }
            MiniGameSession.ReturnToHub();
        }

        // Kâbus 2 normal bitince (Tab ile çıkılmadıysa): ordu yola çıkarken şafakta şehzadenin odası (PrinceRoom "ch2_dawn").
        private const string PrinceRoomDefResource = "MiniGames/PrinceRoom_Def";
        private const string PrinceRoomSceneFallback = "PrinceRoom_Scene";
        private const string PrinceRoomIdFallback = "prince_room";
        private const string PrinceRoomModeKey = "prince_room_mode";

        private static void WakeIntoChapterTwoDawn()
        {
            string scene = PrinceRoomSceneFallback;
            string id = PrinceRoomIdFallback;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(PrinceRoomDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                id = def.miniGameId;
            }

            // Hikâye hiçbir durumda hub'a düşmez: sahne Build Settings'te yoksa yalnızca uyarılır.
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[NightmarePalace] PrinceRoom sahnesi Build Settings'te yok: " + scene
                    + " — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }

            PlayerPrefs.SetString(PrinceRoomModeKey, "ch2_dawn");
            PlayerPrefs.Save();
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
        }
    }
}
