using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.SageTea
{
    /// <summary>
    /// ADAÇAYI (Chapter I): annenin loş odası. Saklambaç'tan sonra kardeşle annenin yanına gelinir; başı ağrıyan
    /// anneye adaçayı demlenir: raftan kurusunu al → mangalın közünü yelle, su kaynasın → adaçayını ibriğe at →
    /// demlenirken annenle konuş, fincanı al → fincana dök → yavaşça annene götür. Anne içer, teşekkür eder;
    /// kapıdan çıkınca harem koridoru ve avlusundan yürüyerek bahçeye gidilir (HaremWalk, gündüz rotası), oradan Aşık Kemiği.
    /// Başarısızlık yok: çay uzun süre taşınırsa soğur, anne nazikçe tazelemeni ister (ikinci seferde soğumaz);
    /// bir adımda uzun süre takılınca anne ipucu verir ve hedef işaretçisi belirginleşir.
    /// Her şey çalışma zamanında kurulur; sahnede yalnızca kamera, bir ışık ve bu bileşen bulunur.
    /// </summary>
    public class SageTeaManager : MonoBehaviour
    {
        public const string LocationName = "MotherRoom";
        public const string PrefsDoneKey = "sage_tea_done";

        /// <summary>
        /// Hikâye zincirinde sonraki oyun: saray bahçesi (Aşık Kemiği). Değerler Knucklebones_Def.asset ile aynı.
        /// Araya harem koridoru yürüyüşü (HaremWalk, gündüz rotası) girer; yürüyüş bitince bu sahne açılır.
        /// </summary>
        public const string NextSceneName = "Knucklebones_Scene";
        public const string NextMiniGameId = "knucklebones";

        /// <summary>Saklambaç'ın kaydettiği "bulunan tur" sayısı (HideAndSeekManager.PrefsKey).</summary>
        private const string HideSeekFoundKey = "hideseek_found";

        [Header("Oyuncu")]
        public float eyeHeight = 1.42f;
        public float walkSpeed = 2.6f;
        public float sprintSpeed = 3.8f;
        public float carrySpeed = 1.5f;

        [Header("Oynanış")]
        public float interactRange = 1.7f;
        public float heatSeconds = 3.2f;
        public float brewSeconds = 17f;
        public float pourSeconds = 2.6f;
        public float cupCoolSeconds = 55f;
        public float hintDelay = 25f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        private enum Goal
        {
            Intro,
            Talk,
            TakeSage,
            Fan,
            AddSage,
            Brew,
            TakeCup,
            Pour,
            Serve,
            Exit
        }

        private enum Target
        {
            None,
            Mother,
            Jar,
            Brazier,
            Kettle,
            Cup
        }

        private const string SpeakerMother = "<color=#E3C9A6><b>Annen</b></color>\n";
        private const string SpeakerSibling = "<color=#F2C46B><b>Kardeş</b></color>\n";
        private const string SpeakerYou = "<color=#9FD0FF><b>Sen</b></color>\n";

        private static readonly Color TeaColor = new Color(0.62f, 0.47f, 0.15f, 1f);
        private static readonly Color FlameColor = new Color(1f, 0.68f, 0.38f, 1f);

        // Held item poses (kamera uzayı)
        private static readonly Vector3 SageHoldLocal = new Vector3(0.21f, -0.20f, 0.44f);
        private static readonly Vector3 CupHoldLocal = new Vector3(0.03f, -0.21f, 0.40f);

        // Dünya
        private LoadedLocation _loc;
        private Vector3 _spawn, _exit, _motherSeat, _serve, _teaStation;
        private Vector3 _roomFwd = Vector3.forward, _roomSide = Vector3.right;
        private Vector3 _jarPoint, _brazierPoint, _cupHome;
        private Transform _kettle;
        private Vector3 _kettleBasePos;
        private Quaternion _kettleBaseRot;
        private Vector3 _spoutDir;
        private Transform _spoutTip;
        private Vector3 _cupPourPos;
        private Transform _cup;
        private Quaternion _cupBaseRot;
        private Transform _liquid;
        private float _liquidBottom, _liquidTop, _liquidDiamBottom, _liquidDiamTop;
        private Transform _stream;
        private Transform _sage;
        private float _floorY;
        private Bounds _roomBounds;
        private bool _hasRoomBounds;
        private Vector3 _siblingStand;
        private GameObject _doorBlocker;

        // Işık
        private class Flicker
        {
            public Light Light;
            public float Base;
            public float Seed;
        }

        private readonly List<Flicker> _flames = new List<Flicker>();
        private Light _brazierLight;
        private float _brazierBoost;
        private readonly List<Material> _emberMats = new List<Material>();
        private readonly List<Color> _emberBase = new List<Color>();

        // Figürler, oyuncu, arayüz, ses
        private SageTeaMotherFigure _mother;
        private SageTeaChildFigure _sibling;
        // Keçe karakter görünümleri (3D yer tutucuların yerine görünen 2D rig'ler) ve konuşma süreleri
        private FeltCharacterView _motherView;
        private FeltCharacterView _siblingView;
        private float _motherTalkUntil;
        private float _siblingTalkUntil;
        private FirstPersonController _player;
        private Vector3 _lastPlayerPos;
        private Vector3 _prevFramePos;
        private float _moveSpeedSmoothed;
        private SageTeaHud _hud;
        private AudioSource _sfx, _brazierAudio, _kettleAudio, _pourAudio;
        private SageTeaSteam _kettleSteam, _cupSteam;

        // Durum
        private Goal _goal = Goal.Intro;
        private string _lastObjective = "", _lastDetail = "";
        private float _goalTime;
        private readonly HashSet<Goal> _hintShown = new HashSet<Goal>();
        private bool _busy = true;
        private bool _leaving;
        private float _dialogUntil;
        private float _subtitleUntil;
        private int _lineWaits;
        private float _motherLookOverrideUntil;

        private bool _talked;
        private bool _hasSage, _sageInKettle;
        private float _sagePick = 1f;
        private Vector3 _sageFrom;
        private bool _sageAnimating;
        private float _heat01;
        private bool _waterHot;
        private float _brew01;
        private bool _brewDone;
        private float _brewDoneTime;
        private bool _hasCup;
        private float _cupPick = 1f;
        private Vector3 _cupFrom;
        private bool _cupAnimating;
        private float _cupFill;
        private bool _cupWarm;
        private bool _coolEnabled = true;
        private float _carryTime;
        private bool _served;

        private Target _holdTarget = Target.None;
        private float _fanPuffTimer;
        private bool _fanning;
        private bool _pouring;
        private float _pourBlend;

        private const float PlayerRadius = 0.28f;
        private const float DoorPlaneOffset = 0.2f;
        private const float ProbeLow = 0.36f;
        private const float ProbeHigh = 1.1f;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            SageTeaFelt.BeginScene();
            LoadWorld();
            SetupCamera();
            ConfigureAtmosphere();
            BuildLights();
            SetupAudio();
            PrepareProps();
            BuildFigures();
            SetupPlayer();
            ObjectiveMarker.Hide();
            ApplyFeltLook();

            _hud = new SageTeaHud();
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
            bool ok = _loc != null && _loc.Marker("PlayerSpawn") != null && _loc.Marker("NPC_Mother") != null
                      && _loc.Find("Kettle") != null && _loc.Find("Cup") != null;
            if (!ok)
            {
                // LocationLoader, model bulunamazsa boş bir "_MISSING" kök döndürür.
                if (_loc != null && _loc.Root != null) Destroy(_loc.Root);
                _loc = SageTeaFallback.Build(transform);
                Debug.LogWarning("[SageTea] '" + LocationName + "' mekânı yüklenemedi; yedek oda kuruldu.");
            }

            _spawn = Flat(_loc.MarkerPosition("PlayerSpawn"));
            _motherSeat = _loc.MarkerPosition("NPC_Mother", _spawn + new Vector3(0f, 0.52f, 5.9f));
            _serve = Flat(_loc.MarkerPosition("ServePoint", Vector3.Lerp(_spawn, Flat(_motherSeat), 0.78f)));
            _exit = Flat(_loc.MarkerPosition("Exit", _spawn - (Flat(_motherSeat) - _spawn).normalized * 1.1f));

            // Not: FBX eksen dönüşümü nedeniyle işaretçi rotasyonlarına güvenilmez; yönler hep iki nokta arasından.
            Vector3 fwd = Flat(_motherSeat) - _spawn;
            _roomFwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            _roomSide = Vector3.Cross(Vector3.up, _roomFwd);

            _teaStation = Flat(_loc.MarkerPosition("TeaStation", _serve + _roomSide * 2.3f - _roomFwd * 1.5f));

            // Görünmez kapı engeli: çay verilmeden odadan (dışarıda zemin yok) çıkılmasın. Çıkış görevinde kalkar.
            // Kapı hiçbir an açık bırakılmaz (çıkış görevinde de): kapı düzleminin ötesine geniş, kalın, yüksek bir engel.
            // Çıkış, kapı düzlemine varınca (ReachedExit) tetiklenir; engel yürüyüşü durdurur ama çıkışı engellemez.
            GameObject blocker = new GameObject("ST_DoorBlocker");
            blocker.transform.SetParent(transform, false);
            blocker.transform.position = _exit - _roomFwd * (DoorPlaneOffset + 1.0f) + Vector3.up * 2f;
            blocker.transform.rotation = Quaternion.LookRotation(_roomFwd, Vector3.up);
            BoxCollider bc = blocker.AddComponent<BoxCollider>();
            bc.size = new Vector3(8f, 6f, 2f);
            _doorBlocker = blocker;
            if (_loc.Root != null)
            {
                Renderer[] rs = _loc.Root.GetComponentsInChildren<Renderer>(true);
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    for (int i2 = 1; i2 < rs.Length; i2++) b.Encapsulate(rs[i2].bounds);
                    if (b.size.x < 60f && b.size.z < 60f) { _roomBounds = b; _hasRoomBounds = true; }
                }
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
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = SageTeaFelt.FlatTone(new Color(0.05f, 0.04f, 0.035f, 1f)); // koyu kahve yün, saf siyah değil
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.farClipPlane = 120f;
            mainCamera.fieldOfView = 68f;
            _postFx = StoryTimeOfDay.ApplyPostFx(mainCamera, StoryTimeOfDay.Get(TimeOfDay));
        }

        /// <summary>Hikâye gün saati: Saklambaç'tan (öğle) sonra, öğleden sonranın başı.</summary>
        public const StoryTimeOfDay.Stage TimeOfDay = StoryTimeOfDay.Stage.EarlyAfternoon;

        private void ConfigureAtmosphere()
        {
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.08f;   // keçe: yansıma yok
            // Kepenkleri yarı kapalı, loş bir oda: dış ortam ışığının küçük bir payı (StoryTimeOfDay), sis yok.
            StoryTimeOfDay.ApplyInterior(StoryTimeOfDay.Get(TimeOfDay), 0.45f);

            // Sahnede kalmış güneş ışığı oda içinde istenmez (oda kandil, köz ve pencere sızıntısıyla aydınlanır).
            Light[] lights = FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional) lights[i].enabled = false;
            }
        }

        private UnityEngine.Rendering.Volume _postFx;

        /// <summary>
        /// KEÇE DİORAMA: annenin loş odası ve bütün eşyalar mat keçe (köz malzemesi nabız attığı için olduğu gibi kalır);
        /// ortam bir tık açılır ki koyu keçe okunsun, gölgeler yumuşak; keçe post-process; sedir, sehpa, sandık ve kilime dikiş.
        /// </summary>
        private void ApplyFeltLook()
        {
            FeltWorld.Options opt = new FeltWorld.Options { tint = new Color(1f, 0.98f, 0.95f, 1f) };
            opt.skipMaterialNames.Add("ember");
            SageTeaFelt.FeltifyScene(opt, 0.6f);

            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);
            Color amb = tod.Ambient * 0.5f;
            SageTeaFelt.Ambient(new Color(amb.r * 1.04f, amb.g, amb.b * 0.94f, 1f), tod.SkyBoost * 0.95f, 0.58f);
            FeltWorld.SoftenLights(0.5f, 0.08f);
            SageTeaFelt.TunePostFx(_postFx, -5f, 4f, 0.3f, 0.3f, new Color(1f, 0.96f, 0.9f, 1f));

            Physics.SyncTransforms();
            Color cream = new Color(0.93f, 0.88f, 0.76f);
            string[] heroes = { "Sedir", "LowTable", "Chest", "NC_Rug" };
            for (int i = 0; i < heroes.Length; i++)
            {
                Transform t = _loc.Find(heroes[i]);
                SageTeaFelt.Stitches st = new SageTeaFelt.Stitches(null);
                SageTeaFelt.TopRect(st, t, heroes[i] == "NC_Rug" ? 0.09f : 0.05f, 0.08f);
                st.Build("Kece_Dikis_" + heroes[i], SageTeaFelt.ThreadFor(t, cream));
            }
        }

        private void BuildLights()
        {
            Transform root = new GameObject("ST_Lights").transform;
            root.SetParent(transform, false);

            Vector3 roomCenterFloor = Vector3.Lerp(_spawn, Flat(_motherSeat), 0.45f);
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);
            float sunK = tod.SunIntensity / 1.35f;                       // pencere sızıntısı güneşle
            float lampK = StoryTimeOfDay.LampFactor(tod, 0.6f);           // gündüz kandil/mum kısık

            List<Transform> markers = _loc.FindAllWithPrefix("MK_Light_");
            bool any = markers.Count > 0;
            for (int i = 0; i < markers.Count; i++)
            {
                string n = markers[i].name;
                Vector3 p = markers[i].position;
                if (n.Contains("Lamp"))
                {
                    AddFlame("Lamp", root, p, 1.5f * lampK, 6f, true);
                }
                else if (n.Contains("Brazier"))
                {
                    _brazierLight = AddFlame("Brazier", root, p, 0.9f, 3.4f, false);
                    _brazierLight.color = new Color(1f, 0.45f, 0.18f, 1f);
                }
                else if (n.Contains("Candle"))
                {
                    AddFlame("Candle", root, p, 0.9f * lampK, 3.0f, false);
                }
                else if (n.Contains("Window"))
                {
                    // Yarı kapalı kepenklerden sızan ikindi ışığı: hafif dolgu + zemine düşen dar huzme.
                    GameObject go = new GameObject("ST_WindowGlow_" + i);
                    go.transform.SetParent(root, false);
                    Vector3 inward = Flat(roomCenterFloor - p);
                    go.transform.position = p + inward.normalized * 0.4f;
                    Light fill = go.AddComponent<Light>();
                    fill.type = LightType.Point;
                    fill.color = Color.Lerp(tod.SunColor, new Color(1f, 0.86f, 0.64f, 1f), 0.5f);
                    fill.intensity = 0.45f * sunK;
                    fill.range = 3.0f;
                    fill.shadows = LightShadows.None;

                    GameObject beamGo = new GameObject("ST_WindowBeam_" + i);
                    beamGo.transform.SetParent(root, false);
                    beamGo.transform.position = p + inward.normalized * 0.15f;
                    Vector3 aim = (p + inward.normalized * 1.8f);
                    aim.y = 0f;
                    beamGo.transform.rotation = Quaternion.LookRotation((aim - beamGo.transform.position).normalized, Vector3.up);
                    Light beam = beamGo.AddComponent<Light>();
                    beam.type = LightType.Spot;
                    beam.spotAngle = 38f;
                    beam.innerSpotAngle = 14f;
                    beam.color = Color.Lerp(tod.SunColor, new Color(1f, 0.84f, 0.58f, 1f), 0.4f);
                    beam.intensity = 1.4f * sunK;
                    beam.range = 5f;
                    beam.shadows = LightShadows.None;
                }
            }

            if (!any || _brazierLight == null)
            {
                Vector3 bp = _loc.Find("Brazier") != null ? CombinedBounds(_loc.Find("Brazier")).center : _teaStation;
                if (_brazierLight == null)
                {
                    _brazierLight = AddFlame("Brazier", root, bp + Vector3.up * 0.5f, 0.9f, 3.4f, false);
                    _brazierLight.color = new Color(1f, 0.45f, 0.18f, 1f);
                }
                if (!any) AddFlame("Lamp", root, roomCenterFloor + Vector3.up * 2.5f, 1.5f * Mathf.Max(lampK, 0.8f), 6f, true);
            }
        }

        private Light AddFlame(string name, Transform root, Vector3 pos, float intensity, float range, bool shadows)
        {
            GameObject go = new GameObject("ST_Light_" + name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = FlameColor;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            _flames.Add(new Flicker { Light = l, Base = intensity, Seed = Random.value * 50f });
            return l;
        }

        private void SetupAudio()
        {
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;

            _pourAudio = gameObject.AddComponent<AudioSource>();
            _pourAudio.playOnAwake = false;
            _pourAudio.spatialBlend = 0f;
            _pourAudio.loop = true;
            _pourAudio.clip = SageTeaAudio.PourLoop;
            _pourAudio.volume = 0f;
        }

        private static AudioSource MakeLoop3D(GameObject host, AudioClip clip, float volume)
        {
            AudioSource a = host.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = true;
            a.clip = clip;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 1.2f;
            a.maxDistance = 9f;
            a.volume = volume;
            a.Play();
            return a;
        }

        /// <summary>Kavanoz, mangal, ibrik, fincan: konumları okur; hareket edecek olanları pivot içine alır.</summary>
        private void PrepareProps()
        {
            // Kavanoz
            Transform jar = _loc.Find("Jar_Sage");
            _jarPoint = jar != null ? CombinedBounds(jar).center : _teaStation + _roomFwd * 1.8f + Vector3.up * 1.6f;

            // Mangal + köz malzemesi
            Transform brazier = _loc.Find("Brazier");
            Bounds bb = brazier != null ? CombinedBounds(brazier) : new Bounds(_teaStation + _roomFwd * 1.4f + Vector3.up * 0.4f, Vector3.one * 0.6f);
            _brazierPoint = bb.center + Vector3.up * 0.1f;
            if (brazier != null)
            {
                foreach (Renderer r in brazier.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = r.materials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null || !mats[i].name.ToLowerInvariant().Contains("ember")) continue;
                        Color baseC = mats[i].HasProperty("_EmissionColor") ? mats[i].GetColor("_EmissionColor") : Color.black;
                        if (baseC.maxColorComponent < 0.05f) baseC = new Color(0.9f, 0.3f, 0.08f);
                        mats[i].EnableKeyword("_EMISSION");
                        _emberMats.Add(mats[i]);
                        _emberBase.Add(baseC);
                    }
                }
                GameObject crackleHost = new GameObject("ST_BrazierAudio");
                crackleHost.transform.SetParent(transform, false);
                crackleHost.transform.position = bb.center;
                _brazierAudio = MakeLoop3D(crackleHost, SageTeaAudio.CrackleLoop, 0.35f);
            }

            // İbrik: gövde merkezinde pivot (eğerek dökmek için)
            Transform kettle = _loc.Find("Kettle");
            Bounds kb = CombinedBounds(kettle);
            DisableColliders(kettle);
            Vector3 bodyCenter = new Vector3(bb.center.x, kb.center.y, bb.center.z);
            // Ağız yönü: ibriğin sınır kutusu ağız tarafına kayıktır (gövde mangalın tam üstünde durur).
            Vector3 off = kb.center - bb.center;
            off.y = 0f;
            _spoutDir = off.magnitude > 0.015f ? off.normalized : Flat(_teaStation - bb.center).normalized;
            if (_spoutDir.sqrMagnitude < 0.01f) _spoutDir = -_roomSide;
            _kettle = WrapInPivot(kettle, bodyCenter, "ST_KettlePivot");
            _kettleBasePos = _kettle.position;
            _kettleBaseRot = _kettle.rotation;

            GameObject tip = new GameObject("ST_SpoutTip");
            tip.transform.SetParent(_kettle, false);
            tip.transform.position = bodyCenter + _spoutDir * 0.27f + Vector3.up * 0.04f;
            _spoutTip = tip.transform;

            // Tam eğik ibriğin ağız ucu -> fincanın döküm konumu
            Quaternion fullTilt = Quaternion.FromToRotation(_spoutDir, Vector3.Slerp(_spoutDir, Vector3.down, 0.5f).normalized);
            Vector3 tipFull = _kettleBasePos + Vector3.up * 0.10f + fullTilt * (_spoutTip.position - _kettleBasePos);
            _cupPourPos = tipFull + _spoutDir * 0.07f - Vector3.up * 0.2f;

            GameObject kettleAudioHost = new GameObject("ST_KettleAudio");
            kettleAudioHost.transform.SetParent(_kettle, false);
            _kettleAudio = MakeLoop3D(kettleAudioHost, SageTeaAudio.SimmerLoop, 0f);
            _kettleSteam = SageTeaSteam.Create("ST_KettleSteam", _spoutTip, Vector3.up * 0.02f, 0.07f);
            _kettleSteam.PuffsPerSecond = 5f;

            // Fincan: sınır kutusu merkezinde pivot; içine çay yüzeyi
            Transform cup = _loc.Find("Cup");
            Bounds cb = CombinedBounds(cup);
            DisableColliders(cup);
            foreach (Renderer r in cup.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _cupHome = cb.center;
            _cup = WrapInPivot(cup, cb.center, "ST_CupPivot");
            _cupBaseRot = _cup.rotation;

            float horiz = Mathf.Min(cb.size.x, cb.size.z);
            _liquidDiamTop = horiz * 0.86f;
            _liquidDiamBottom = horiz * 0.62f;
            _liquidBottom = -cb.size.y * 0.5f + cb.size.y * 0.22f;
            _liquidTop = cb.size.y * 0.5f - cb.size.y * 0.18f;
            Material tea = TrainingVisualUtils.CreateMaterial(TeaColor, 0.85f, 0f, TeaColor * 0.25f);
            _liquid = TrainingVisualUtils.CreatePart("ST_Tea", PrimitiveType.Cylinder, _cup,
                Vector3.zero, Vector3.zero, new Vector3(_liquidDiamBottom, 0.002f, _liquidDiamBottom), tea).transform;
            _liquid.gameObject.SetActive(false);
            _cupSteam = SageTeaSteam.Create("ST_CupSteam", _cup, Vector3.up * (cb.size.y * 0.5f), 0.04f);
            _cupSteam.PuffsPerSecond = 3f;
            _cupSteam.RiseSpeed = 0.16f;

            // Akan çay
            Material streamMat = MakeUnlit(new Color(0.72f, 0.55f, 0.20f, 1f));
            _stream = TrainingVisualUtils.CreatePart("ST_TeaStream", PrimitiveType.Cylinder, transform,
                Vector3.zero, Vector3.zero, Vector3.one * 0.01f, streamMat).transform;
            _stream.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _stream.gameObject.SetActive(false);

            BuildSageBundle();
        }

        private void BuildSageBundle()
        {
            GameObject root = new GameObject("ST_SageBundle");
            root.transform.SetParent(transform, false);
            _sage = root.transform;
            Material leaf = TrainingVisualUtils.CreateMaterial(new Color(0.50f, 0.58f, 0.44f), 0.15f);
            Material leafDark = TrainingVisualUtils.CreateMaterial(new Color(0.40f, 0.48f, 0.36f), 0.15f);
            Material twine = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.42f, 0.26f), 0.1f);
            for (int i = 0; i < 6; i++)
            {
                float a = -32f + i * 13f;
                Vector3 p = Quaternion.Euler(0f, 0f, a) * new Vector3(0f, 0.05f, 0f);
                TrainingVisualUtils.CreatePart("Leaf_" + i, PrimitiveType.Sphere, _sage,
                    p + new Vector3(0f, 0f, (i % 2) * 0.006f), new Vector3(0f, (i % 3) * 25f, a),
                    new Vector3(0.026f, 0.075f, 0.008f), i % 2 == 0 ? leaf : leafDark);
            }
            TrainingVisualUtils.CreatePart("Stems", PrimitiveType.Cylinder, _sage,
                new Vector3(0f, -0.02f, 0f), Vector3.zero, new Vector3(0.012f, 0.03f, 0.012f), leafDark);
            TrainingVisualUtils.CreatePart("Twine", PrimitiveType.Cylinder, _sage,
                new Vector3(0f, -0.005f, 0f), Vector3.zero, new Vector3(0.02f, 0.006f, 0.02f), twine);
            foreach (Renderer r in _sage.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _sage.gameObject.SetActive(false);
        }

        private void BuildFigures()
        {
            _mother = SageTeaMotherFigure.Create(transform, _motherSeat, _serve);
            // Anne → keçe anne. Sedirde oturuyor: elbisenin alt ucu sedir yüzeyinde (kök), baş tepesi oturuş
            // yüksekliğinde (~0.95 m). Fincan yuvası görünür kalır (ona verilen fincan gizlenmesin). Loş oda → karart.
            _motherView = FeltCharacters.Attach(_mother.transform, FeltCharacterId.Anne, 0.95f, 0f, true, _mother.CupSocket);
            if (_motherView != null) _motherView.SetBrightness(0.75f);

            // Kardeş: minderlerin olduğu tarafta, annenin yanında durur.
            Transform cushions = _loc.Find("NC_Cushions");
            float sideSign = 1f;
            if (cushions != null)
            {
                Vector3 c = CombinedBounds(cushions).center;
                sideSign = Vector3.Dot(c - _serve, _roomSide) >= 0f ? 1f : -1f;
            }
            _siblingStand = _serve + _roomSide * (0.85f * sideSign) - _roomFwd * 0.15f;
            Vector3 start = _spawn + _roomFwd * 0.45f + _roomSide * (0.6f * sideSign);
            Color skin = new Color(0.82f, 0.62f, 0.48f);
            _sibling = SageTeaChildFigure.Create("Kardes", start, 1.05f,
                new Color(0.20f, 0.42f, 0.72f), skin, new Color(0.62f, 0.12f, 0.14f), transform);
            _sibling.FacePoint(_motherSeat, true);
            // Küçük kardeş → keçe çocuk; "Visual" çocuğuna taşınır ki koşu hoplaması / sevinç zıplaması rig'e de geçsin.
            _siblingView = FeltCharacters.Attach(_sibling.transform, FeltCharacterId.Cocuk, 1.05f);
            Transform siblingVisual = _sibling.transform.Find("Visual");
            if (_siblingView != null && siblingVisual != null) _siblingView.transform.SetParent(siblingVisual, true);
            if (_siblingView != null) _siblingView.SetBrightness(0.75f);
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("ST_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = FirstPersonController.StoryJumpVelocity;
            _player.headSwayAmount = 0.03f;
            _player.headBobAmount = 0.035f;

            Vector3 toMother = Flat(_motherSeat) - _spawn;
            float yaw = toMother.sqrMagnitude > 0.01f ? Mathf.Atan2(toMother.x, toMother.z) * Mathf.Rad2Deg : 0f;
            _player.Initialize(mainCamera, _spawn, yaw);
            _lastPlayerPos = _player.transform.position;
            _floorY = _lastPlayerPos.y;
            _prevFramePos = _lastPlayerPos;
            // Açılış kararması / yerleşme kilidi: sol tıkla geri alınabilir (yumuşak).
            _player.SetInputLocked(true, true);
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------

        private IEnumerator IntroRoutine()
        {
            yield return null;
            ObjectiveHUD.Set("Kuralları oku", "Adaçayı");
            yield return MissionBriefing.ShowAndWait(
                "ADAÇAYI",
                "Annenin odasındasın. Perdeler yarı kapalı, oda loş: annenin başı yine ağrıyor.",
                new[]
                {
                    "Sedirde uzanan annenin yanına git ve onunla konuş.",
                    "Ona adaçayı demle: raftaki kavanozdan kurusunu al, mangalın közünü yelle, su kaynayınca adaçayını ibriğe at.",
                    "Demlenirken sehpadaki fincanı al; demlenince ibrikten fincana dök.",
                    "Çayı yavaşça annene götür ve ver. Acele yok, hata yok — takılırsan altın işaret ve annen yol gösterir.",
                    "Bazı işler <b>basılı tutularak</b> yapılır (közü yellemek, çayı dökmek)."
                },
                GameInput.Hint(
                    "Yürü: WASD   •   Bak: Fare   •   Al / Konuş: E (bazılarında basılı tut)   •   Kurallar: H   •   Çıkış: Tab",
                    "Yürü: Sol çubuk   •   Bak: Sağ çubuk   •   Al / Konuş: X (bazılarında basılı tut)   •   Kurallar: Menu   •   Çıkış: View"));

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            _hud.FadeTo(0f, 1.6f);
            yield return new WaitForSeconds(0.6f);

            // Kardeş annesine koşar.
            _sibling.WalkTo(_siblingStand, 2.4f);
            _sibling.SetJoy(true);
            Say(SpeakerSibling, SiblingGreeting(), 3.8f);
            yield return new WaitForSeconds(1.0f);
            LockPlayer(false);
            _busy = false;
            _goal = Goal.Talk;
            _goalTime = 0f;
            yield return new WaitForSeconds(2.0f);
            _sibling.SetJoy(false);
            _sibling.FacePoint(_motherSeat);
        }

        private static string SiblingGreeting()
        {
            int found = PlayerPrefs.GetInt(HideSeekFoundKey, -1);
            if (found >= 3) return "“Anne! Ağabeyim beni üç kere de buldu!”";
            if (found == 2) return "“Anne! Ağabeyim beni iki kere buldu, bir kere bulamadı!”";
            if (found == 1) return "“Anne! Ağabeyim beni bir kere buldu, ben hep iyi saklandım!”";
            if (found == 0) return "“Anne! Ağabeyim beni hiç bulamadı!”";
            return "“Anne! Ağabeyimle saklambaç oynadık!”";
        }

        private IEnumerator TalkRoutine()
        {
            _busy = true;
            _talked = true;
            _mother.Nod();
            yield return SayWait(SpeakerMother, "“Gelin bakayım, kuzularım… Yavaş, yavaş. Başım zonkluyor bugün.”", 4.2f, 4.3f);
            yield return SayWait(SpeakerMother, "“Perdeleri ondan çektirdim; ışık gözüme bıçak gibi batıyor.”", 3.8f, 3.9f);
            yield return SayWait(SpeakerYou, "“Sana adaçayı demleyeyim mi anne? Hani sen bana demlerdin.”", 3.8f, 3.9f);
            _mother.Nod();
            yield return SayWait(SpeakerMother, "“Demler misin?… Rafta, krem kapaklı kavanozda kurusu var. Mangalın közü sönmek üzere, bir canlandırıver.”", 5.2f, 5.3f);

            // Anne kardeşi bahçeye yollar.
            _motherLookOverrideUntil = Time.time + 5f;
            yield return SayWait(SpeakerMother, "“Sen de bahçeye koş yavrum; ağabeyin birazdan gelir.”", 3.4f, 3.5f);
            _sibling.SetJoy(true);
            Say(SpeakerSibling, "“Aşıkları ben dizerim! Çabuk gel ağabey!”", 3.0f);
            _busy = false;
            yield return new WaitForSeconds(0.8f);
            _sibling.SetJoy(false);
            StartCoroutine(SiblingLeaveRoutine());
        }

        private IEnumerator SiblingLeaveRoutine()
        {
            _sibling.WalkTo(_exit + _roomFwd * 0.2f, 2.8f);
            float t = 0f;
            while (_sibling.IsWalking && t < 6f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _sibling.WalkTo(_exit - _roomFwd * 1.6f, 2.8f);
            t = 0f;
            while (_sibling.IsWalking && t < 3f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _sibling.gameObject.SetActive(false);
        }

        private IEnumerator BrewTalkRoutine()
        {
            yield return new WaitForSeconds(1.2f);
            yield return SayWait(SpeakerMother, "“Ahırdan mı geldin sen? Saman kokuyorsun… Yine atların yanındaydın, değil mi?”", 4.4f, 4.6f);
            yield return SayWait(SpeakerYou, "“Kır tay bugün elimden yedi, anne.”", 3.0f, 3.2f);
            yield return SayWait(SpeakerMother, "“Baban seni talimde görmek ister; ağabeylerin gibi kılıç kuşanasın, ok atasın…”", 4.4f, 4.6f);
            _mother.Nod();
            Say(SpeakerMother, "“Ama bu eller ibrik tutmayı da biliyor. Bu ikimizin sırrı olsun.”", 4.4f);
        }

        private IEnumerator ServeRoutine()
        {
            _busy = true;
            _holdTarget = Target.None;
            _cupAnimating = true;
            _mother.SetPose(SageTeaMotherFigure.Pose.Reaching);
            yield return new WaitForSeconds(0.45f);

            // Fincan elden annenin eline
            Vector3 from = _cup.position;
            Quaternion fromRot = _cup.rotation;
            float t = 0f;
            while (t < 0.7f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.7f));
                Vector3 to = _mother.CupSocket.position;
                _cup.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.05f;
                _cup.rotation = Quaternion.Slerp(fromRot, _mother.CupSocket.rotation, k);
                yield return null;
            }
            _cup.SetParent(_mother.CupSocket, false);
            _cup.localPosition = Vector3.zero;
            _cup.localRotation = Quaternion.identity;
            _hasCup = false;
            PlayOneShot(SageTeaAudio.Clink, 0.5f, 0.9f);

            if (!_cupWarm)
            {
                // Yumuşak tekrar: soğumuş çay. İkinci seferde bir daha soğumaz.
                _mother.SetPose(SageTeaMotherFigure.Pose.HoldingCup);
                yield return new WaitForSeconds(0.6f);
                yield return SayWait(SpeakerMother, "“…Soğumuş biraz, kuzum.”", 2.6f, 2.7f);
                _mother.Nod();
                Say(SpeakerMother, "“İbrikte sıcağı vardır; bir tazeleyiver, olur mu?”", 3.4f);
                yield return new WaitForSeconds(1.2f);

                _cup.SetParent(null, true);
                _cupFrom = _cup.position;
                _cupPick = 0f;
                _hasCup = true;
                _cupFill = 0.5f;
                _coolEnabled = false;
                _carryTime = 0f;
                _mother.SetPose(SageTeaMotherFigure.Pose.Aching);
                _cupAnimating = false;
                _busy = false;
                yield break;
            }

            _cupAnimating = false;
            _served = true;
            _mother.SetPose(SageTeaMotherFigure.Pose.HoldingCup);
            yield return new WaitForSeconds(0.7f);

            // İlk yudum
            _mother.SetPose(SageTeaMotherFigure.Pose.Drinking);
            yield return new WaitForSeconds(1.1f);
            PlayOneShot(SageTeaAudio.Sip, 0.7f, 1f);
            yield return new WaitForSeconds(1.0f);
            _mother.SetPose(SageTeaMotherFigure.Pose.HoldingCup);
            SetLiquid(0.65f);
            yield return new WaitForSeconds(0.6f);
            yield return SayWait(SpeakerMother, "“Oh… İçim ısındı. Ellerine sağlık, aslanım.”", 3.6f, 3.8f);

            // İkinci yudum
            _mother.SetPose(SageTeaMotherFigure.Pose.Drinking);
            yield return new WaitForSeconds(1.1f);
            PlayOneShot(SageTeaAudio.Sip, 0.65f, 0.95f);
            yield return new WaitForSeconds(0.9f);
            _mother.SetPose(SageTeaMotherFigure.Pose.HoldingCup);
            SetLiquid(0.3f);
            _mother.Nod();
            yield return SayWait(SpeakerMother, "“Annesinin hekimi olmuş benim oğlum.”", 3.2f, 3.4f);
            Say(SpeakerMother, "“Hadi, kardeşlerin bahçede bekliyor. Sen gülünce benim başım da geçer.”", 4.4f);
            yield return new WaitForSeconds(1.0f);
            _mother.SetPose(SageTeaMotherFigure.Pose.Resting);
            _goalTime = 0f;
            _busy = false;
        }

        private IEnumerator ExitRoutine()
        {
            _leaving = true;
            _busy = true;
            LockPlayer(true);
            _hud.SetPrompt(null);
            _hud.SetHold(-1f);
            // Kısa kararma: ara yazı yok, yürüyüş sahnesi kapının koridor tarafında açılır.
            _hud.FadeTo(1f, 0.7f);
            float t = 0f;
            while (t < 0.8f)
            {
                t += Time.deltaTime;
                if (_hud != null) _hud.Tick(Time.deltaTime);
                yield return null;
            }
            LeaveGame(true);
        }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_hud != null && !_leaving) _hud.Tick(Time.deltaTime);
            if (_leaving) return;
            float dt = Time.deltaTime;

            if (GameInput.ExitPressed)
            {
                LeaveGame(false);
                return;
            }

            UpdateMotherLook();
            UpdateFlames(dt);
            UpdateFreeSubtitleSkip();

            if (_goal == Goal.Intro) return;

            UpdateProcesses(dt);
            UpdateGoal(dt);
            UpdateInteraction(dt);
            UpdateCarry(dt);
            UpdateGauge();
            UpdateAudio(dt);

            if (_goal == Goal.Exit && !_busy && ReachedExit())
            {
                StartCoroutine(ExitRoutine());
            }
        }

        private void LateUpdate()
        {
            ResolvePlayerCollision();
            UpdateHeldItems(Time.deltaTime);
            UpdateKettle(Time.deltaTime);
            UpdateStream();
            UpdateMarker(Time.deltaTime);
            UpdateFeltTalking();
        }

        /// <summary>Altyazısı süren konuşmacının keçe rig'i konuşma jestleri yapar.</summary>
        private void UpdateFeltTalking()
        {
            if (_motherView != null) _motherView.SetTalking(Time.time < _motherTalkUntil);
            if (_siblingView != null) _siblingView.SetTalking(Time.time < _siblingTalkUntil);
        }

        private void UpdateMotherLook()
        {
            if (_mother == null || mainCamera == null) return;
            if (_busy && !_talked) return;
            if (Time.time < _motherLookOverrideUntil && _sibling != null && _sibling.gameObject.activeInHierarchy)
            {
                _mother.LookAt(_sibling.transform.position + Vector3.up * 0.9f);
                return;
            }
            Vector3 cam = mainCamera.transform.position;
            if (FlatDistance(cam, _motherSeat) < 4.5f) _mother.LookAt(cam);
            else _mother.LookAt(null);
        }

        private void UpdateFlames(float dt)
        {
            float t = Time.time;
            for (int i = 0; i < _flames.Count; i++)
            {
                Flicker f = _flames[i];
                if (f.Light == null) continue;
                float n = Mathf.PerlinNoise(f.Seed, t * 2.3f) * 0.6f + Mathf.PerlinNoise(f.Seed + 7.1f, t * 7.7f) * 0.4f;
                float k = Mathf.Lerp(0.82f, 1.12f, n);
                float boost = f.Light == _brazierLight ? 1f + 1.3f * _brazierBoost : 1f;
                f.Light.intensity = f.Base * k * boost;
            }

            // Köz: yellerken parlar, sonra yavaşça söner (ısı korunur)
            _brazierBoost = Mathf.MoveTowards(_brazierBoost, _fanning ? 1f : (_waterHot ? 0.25f : 0f), dt * (_fanning ? 2.5f : 0.5f));
            float pulse = 1f + 0.12f * Mathf.Sin(t * 3.1f);
            for (int i = 0; i < _emberMats.Count; i++)
            {
                if (_emberMats[i] == null) continue;
                _emberMats[i].SetColor("_EmissionColor", _emberBase[i] * (pulse * (1f + 2.2f * _brazierBoost)));
            }
        }

        private void UpdateProcesses(float dt)
        {
            if (_sageInKettle && !_brewDone)
            {
                _brew01 += dt / Mathf.Max(1f, brewSeconds);
                if (_brew01 >= 1f)
                {
                    _brew01 = 1f;
                    _brewDone = true;
                    _brewDoneTime = Time.time;
                    PlayOneShot(TrainingVisualUtils.GetProceduralSfx("round_complete"), 0.45f, 1f);
                    _hud.ShowBanner("Demlendi!", new Color(0.85f, 0.95f, 0.6f, 1f), 2.0f);
                }
            }

            if (_kettleSteam != null)
            {
                float target = _waterHot ? (_pouring ? 0.4f : 1f) : _heat01 * 0.4f;
                if (_brewDone && !_pouring) target = 0.55f;
                _kettleSteam.Intensity = Mathf.MoveTowards(_kettleSteam.Intensity, target, dt);
            }
        }

        private Goal ComputeGoal()
        {
            if (!_talked) return Goal.Talk;
            if (_served) return Goal.Exit;
            if (!_sageInKettle)
            {
                if (!_hasSage) return Goal.TakeSage;
                if (!_waterHot) return Goal.Fan;
                return Goal.AddSage;
            }
            if (!_brewDone) return Goal.Brew;
            if (!_hasCup) return Goal.TakeCup;
            if (_cupFill < 1f) return Goal.Pour;
            return Goal.Serve;
        }

        private void UpdateGoal(float dt)
        {
            Goal g = ComputeGoal();
            if (g != _goal)
            {
                _goal = g;
                _goalTime = 0f;
            }
            _goalTime += dt;

            string obj, detail;
            DescribeGoal(g, out obj, out detail);
            if (obj != _lastObjective || detail != _lastDetail)
            {
                if (obj != _lastObjective) ObjectiveHUD.Set(obj, detail);
                else ObjectiveHUD.SetDetail(detail);
                _lastObjective = obj;
                _lastDetail = detail;
            }

            // Takılı kalan oyuncuya annenin ipucu (adım başına bir kez)
            if (!_busy && _goalTime > hintDelay && Time.time > _dialogUntil && !_hintShown.Contains(g))
            {
                string hint = HintFor(g);
                if (hint != null)
                {
                    _hintShown.Add(g);
                    Say(SpeakerMother, hint, 4.5f);
                }
            }
        }

        private void DescribeGoal(Goal g, out string obj, out string detail)
        {
            string hold = GameInput.Hint("[E] basılı tut", "[X] basılı tut");
            switch (g)
            {
                case Goal.Talk:
                    obj = "Annenin yanına git";
                    detail = "Sedirde uzanıyor. Yanına gidip " + GameInput.Hint("[E]", "[X]") + " ile konuş.";
                    break;
                case Goal.TakeSage:
                    obj = "Raftan adaçayını al";
                    detail = "Mangalın üstündeki rafta, krem kapaklı kavanoz.";
                    break;
                case Goal.Fan:
                    obj = "Mangalın közünü canlandır";
                    detail = hold + ": közü yelle, ibrikteki su kaynasın.";
                    break;
                case Goal.AddSage:
                    obj = "Adaçayını ibriğe at";
                    detail = "Su kaynıyor.";
                    break;
                case Goal.Brew:
                    obj = "Demlenmesini bekle";
                    detail = _hasCup ? "Annenin anlattıklarını dinle." : "Bu arada sehpadaki tepsiden fincanı al.";
                    break;
                case Goal.TakeCup:
                    obj = "Tepsiden fincanı al";
                    detail = "Mangalın yanındaki alçak sehpada.";
                    break;
                case Goal.Pour:
                    obj = _cupFill > 0.01f && !_cupWarm ? "Sıcak çayla tazele" : "Çayı fincana doldur";
                    detail = hold + ": ibrikten yavaşça dök.";
                    break;
                case Goal.Serve:
                    obj = "Çayı annene götür";
                    detail = _cupWarm ? "Yavaş yürü, dökme." : "Buharı azaldı… yine de götür.";
                    break;
                case Goal.Exit:
                    obj = "Kardeşlerin bahçede seni bekliyor";
                    detail = "Kapıdan çık; harem koridorundan bahçeye yürü.";
                    break;
                default:
                    obj = "";
                    detail = "";
                    break;
            }
        }

        private static string HintFor(Goal g)
        {
            switch (g)
            {
                case Goal.Talk: return "“Kim var orada? Gel yanıma, yavrum.”";
                case Goal.TakeSage: return "“Raf, mangalın üstünde kuzum. Krem kapaklı kavanoz.”";
                case Goal.Fan:
                    return GameInput.Hint("“Mangalın başında dur, közü yelle… Biraz sabır.” (E'yi basılı tut)",
                        "“Mangalın başında dur, közü yelle… Biraz sabır.” (X'i basılı tut)");
                case Goal.AddSage: return "“Su kaynadı mı? Adaçayını ibriğe atıver.”";
                case Goal.TakeCup: return "“Fincan sehpadaki tepside.”";
                case Goal.Pour: return "“İbriğin yanında dur, yavaşça dök; taşırma.”";
                case Goal.Serve: return "“Gel yanıma, otur şöyle.”";
                case Goal.Exit: return "“Kapı orada, aslanım. Koş hadi.”";
                default: return null;
            }
        }

        // ------------------------------------------------------------------
        // Etkileşim
        // ------------------------------------------------------------------

        private bool IsEnabled(Target t)
        {
            if (_busy) return false;
            switch (t)
            {
                case Target.Mother:
                    return !_talked || (_hasCup && _cupFill >= 1f && !_served && _cupPick >= 1f && _pourBlend < 0.05f);
                case Target.Jar:
                    return _talked && !_hasSage && !_sageInKettle;
                case Target.Brazier:
                    return _talked && !_waterHot;
                case Target.Kettle:
                    return (_hasSage && _waterHot && !_sageInKettle && !_sageAnimating)
                           || (_brewDone && _hasCup && _cupFill < 1f && !_served && _cupPick >= 1f);
                case Target.Cup:
                    return _talked && !_hasCup && !_served && !_cupAnimating;
                default:
                    return false;
            }
        }

        private bool IsHold(Target t)
        {
            return t == Target.Brazier || (t == Target.Kettle && _sageInKettle);
        }

        private Vector3 TargetPoint(Target t)
        {
            switch (t)
            {
                case Target.Mother: return _mother.HeadWorldPosition - Vector3.up * 0.25f;
                case Target.Jar: return _jarPoint;
                case Target.Brazier: return _brazierPoint;
                case Target.Kettle: return _kettleBasePos;
                case Target.Cup: return _cupHome;
                default: return Vector3.zero;
            }
        }

        private float TargetRange(Target t)
        {
            return t == Target.Mother ? interactRange + 0.6f : interactRange;
        }

        private string TargetLabel(Target t)
        {
            switch (t)
            {
                case Target.Mother: return _talked ? "Çayı annene ver" : "Annenle konuş";
                case Target.Jar: return "Adaçayını al";
                case Target.Brazier: return "Közü yelle (basılı tut)";
                case Target.Kettle:
                    return _sageInKettle ? (_cupFill > 0.01f && !_cupWarm ? "Sıcak çayla tazele (basılı tut)" : "Fincana dök (basılı tut)")
                        : "Adaçayını ibriğe at";
                case Target.Cup: return "Fincanı al";
                default: return "";
            }
        }

        private Target FindLookedTarget()
        {
            if (mainCamera == null || _player == null) return Target.None;
            Vector3 camPos = mainCamera.transform.position;
            Vector3 camFwd = mainCamera.transform.forward;
            Vector3 pp = _player.transform.position;

            Target best = Target.None;
            float bestScore = float.MinValue;
            for (int i = 1; i <= 5; i++)
            {
                Target t = (Target)i;
                if (!IsEnabled(t)) continue;
                Vector3 p = TargetPoint(t);
                if (FlatDistance(pp, p) > TargetRange(t)) continue;
                Vector3 to = p - camPos;
                float dist = to.magnitude;
                if (dist < 0.0001f) continue;
                float dot = Vector3.Dot(camFwd, to / dist);
                // Yakındaki küçük nesnelerde bakış konisi geniş: ~0.5 m yarıçaplı hedef.
                float maxAngle = Mathf.Clamp(Mathf.Atan2(0.5f, dist) * Mathf.Rad2Deg, 12f, 32f);
                if (dot < Mathf.Cos(maxAngle * Mathf.Deg2Rad)) continue;
                if (dot > bestScore)
                {
                    bestScore = dot;
                    best = t;
                }
            }
            return best;
        }

        private void UpdateInteraction(float dt)
        {
            bool blocked = MissionBriefing.BlocksInput;
            Target looked = blocked ? Target.None : FindLookedTarget();

            // Basılı tutma devam ediyor mu? (Başladıktan sonra bakış şart değil, menzil yeter.)
            if (_holdTarget != Target.None)
            {
                bool still = !blocked && GameInput.InteractHeld && IsEnabled(_holdTarget)
                             && FlatDistance(_player.transform.position, TargetPoint(_holdTarget)) <= TargetRange(_holdTarget) + 0.4f;
                if (!still) _holdTarget = Target.None;
            }

            if (_holdTarget == Target.None && looked != Target.None && GameInput.InteractPressed)
            {
                if (IsHold(looked)) _holdTarget = looked;
                else Activate(looked);
            }

            _fanning = _holdTarget == Target.Brazier;
            _pouring = _holdTarget == Target.Kettle;

            if (_fanning)
            {
                _heat01 = Mathf.Min(1f, _heat01 + dt / Mathf.Max(0.5f, heatSeconds));
                _fanPuffTimer -= dt;
                if (_fanPuffTimer <= 0f)
                {
                    _fanPuffTimer = 0.42f;
                    PlayOneShot(SageTeaAudio.FanPuff, 0.55f, Random.Range(0.9f, 1.1f));
                }
                if (_heat01 >= 1f)
                {
                    _waterHot = true;
                    _holdTarget = Target.None;
                    _fanning = false;
                    PlayOneShot(TrainingVisualUtils.GetProceduralSfx("round_complete"), 0.4f, 0.9f);
                    _hud.ShowBanner("Su kaynıyor", new Color(1f, 0.86f, 0.55f, 1f), 1.8f);
                    if (Time.time > _dialogUntil) Say(SpeakerMother, "“Közün çıtırtısı… Ne güzel ses.”", 3f);
                }
            }

            _pourBlend = Mathf.MoveTowards(_pourBlend, _pouring ? 1f : 0f, dt * 3f);
            if (_pouring && _pourBlend > 0.85f)
            {
                float rate = _cupFill > 0.01f && !_cupWarm ? 2f : 1f; // tazelerken daha çabuk
                _cupFill = Mathf.Min(1f, _cupFill + dt * rate / Mathf.Max(0.5f, pourSeconds));
                SetLiquid(_cupFill);
                if (_cupFill >= 1f)
                {
                    _holdTarget = Target.None;
                    _pouring = false;
                    _cupWarm = true;
                    _carryTime = 0f;
                    PlayOneShot(SageTeaAudio.Clink, 0.45f, 1.1f);
                    _hud.ShowBanner("Fincan doldu", new Color(1f, 0.9f, 0.6f, 1f), 1.6f);
                }
            }

            // İstem
            Target shown = _holdTarget != Target.None ? _holdTarget : looked;
            if (shown != Target.None && !_busy)
            {
                _hud.SetPrompt(GameInput.Hint("[E] ", "[X] ") + TargetLabel(shown));
            }
            else
            {
                _hud.SetPrompt(null);
            }

            float holdValue = -1f;
            if (_holdTarget == Target.Brazier) holdValue = _heat01;
            else if (_holdTarget == Target.Kettle) holdValue = _cupFill;
            else if (shown == Target.Brazier && _heat01 > 0f) holdValue = _heat01;
            _hud.SetHold(holdValue);
        }

        private void Activate(Target t)
        {
            switch (t)
            {
                case Target.Mother:
                    if (!_talked) StartCoroutine(TalkRoutine());
                    else StartCoroutine(ServeRoutine());
                    break;
                case Target.Jar:
                    _hasSage = true;
                    _sage.gameObject.SetActive(true);
                    _sage.localScale = Vector3.one;
                    _sageFrom = _jarPoint + Vector3.up * 0.1f;
                    _sage.position = _sageFrom;
                    _sagePick = 0f;
                    PlayOneShot(SageTeaAudio.Rustle, 0.8f, 1f);
                    break;
                case Target.Kettle:
                    if (!_sageInKettle) StartCoroutine(DropSageRoutine());
                    break;
                case Target.Cup:
                    _hasCup = true;
                    _cupFrom = _cup.position;
                    _cupPick = 0f;
                    PlayOneShot(SageTeaAudio.Clink, 0.35f, 1.25f);
                    break;
            }
        }

        private IEnumerator DropSageRoutine()
        {
            _sageAnimating = true;
            Vector3 from = _sage.position;
            Vector3 to = _kettleBasePos + Vector3.up * 0.16f;
            float t = 0f;
            while (t < 0.55f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.55f));
                _sage.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.18f;
                _sage.rotation = Quaternion.Euler(0f, k * 200f, k * 90f);
                _sage.localScale = Vector3.one * Mathf.Lerp(1f, 0.3f, k);
                yield return null;
            }
            _sage.gameObject.SetActive(false);
            _hasSage = false;
            _sageInKettle = true;
            _sageAnimating = false;
            PlayOneShot(SageTeaAudio.Plop, 0.7f, 1f);
            PlayOneShot(SageTeaAudio.Rustle, 0.35f, 0.8f);
            if (_kettleSteam != null) _kettleSteam.Intensity = 1f;
            StartCoroutine(BrewTalkRoutine());
        }

        private void UpdateCarry(float dt)
        {
            bool carryingFull = _hasCup && _cupFill >= 1f && !_served;
            float speed = carryingFull ? carrySpeed : walkSpeed;
            _player.walkSpeed = speed;
            _player.sprintSpeed = carryingFull ? carrySpeed : sprintSpeed;

            if (carryingFull && _cupWarm && _coolEnabled && !_busy)
            {
                _carryTime += dt;
                if (_carryTime > cupCoolSeconds) _cupWarm = false;
            }

            if (_cupSteam != null)
            {
                float target = 0f;
                if (_cupFill > 0.05f && (_cupWarm || _served)) target = _served ? 0.35f : 0.8f;
                if (_cupFill > 0.05f && !_cupWarm && !_served) target = 0f;
                if (_coolEnabled && _cupWarm && !_served && cupCoolSeconds > 0f)
                {
                    target *= Mathf.Clamp01(1.2f - _carryTime / cupCoolSeconds);
                }
                _cupSteam.Intensity = Mathf.MoveTowards(_cupSteam.Intensity, target, dt * 0.8f);
            }
        }

        private void UpdateGauge()
        {
            if (!_waterHot && (_heat01 > 0f || _fanning))
            {
                _hud.SetGauge("Su ısınıyor", _heat01, new Color(0.95f, 0.55f, 0.22f, 0.95f));
            }
            else if (_sageInKettle && (!_brewDone || Time.time - _brewDoneTime < 1.5f))
            {
                _hud.SetGauge(_brewDone ? "Demlendi" : "Demleniyor", _brew01, new Color(0.62f, 0.70f, 0.30f, 0.95f));
            }
            else if (_pourBlend > 0.05f && _cupFill < 1f)
            {
                _hud.SetGauge("Fincan doluyor", _cupFill, new Color(0.85f, 0.62f, 0.22f, 0.95f));
            }
            else if (_hasCup && _cupFill >= 1f && !_served && _coolEnabled && _cupWarm
                     && _carryTime > cupCoolSeconds * 0.4f)
            {
                _hud.SetGauge("Çay soğumadan…", 1f - _carryTime / cupCoolSeconds, new Color(0.95f, 0.70f, 0.35f, 0.95f));
            }
            else
            {
                _hud.HideGauge();
            }
        }

        private void UpdateAudio(float dt)
        {
            if (_brazierAudio != null)
            {
                _brazierAudio.volume = Mathf.Lerp(0.3f, 0.75f, _brazierBoost);
            }
            if (_kettleAudio != null)
            {
                float v = _waterHot ? (_brewDone ? 0.35f : 0.55f) : _heat01 * 0.25f;
                _kettleAudio.volume = Mathf.MoveTowards(_kettleAudio.volume, v, dt * 0.5f);
            }
            if (_pourAudio != null)
            {
                bool flowing = _pouring && _pourBlend > 0.85f && _cupFill < 1f;
                _pourAudio.volume = Mathf.MoveTowards(_pourAudio.volume, flowing ? 0.6f : 0f, dt * 4f);
                _pourAudio.pitch = Mathf.Lerp(0.9f, 1.25f, _cupFill); // fincan doldukça ses incelir
                if (_pourAudio.volume > 0.001f && !_pourAudio.isPlaying) _pourAudio.Play();
                else if (_pourAudio.volume <= 0.001f && _pourAudio.isPlaying) _pourAudio.Stop();
            }
        }

        private bool ReachedExit()
        {
            Vector3 p = _player.transform.position;
            Vector3 d = Flat(p - _exit);
            float along = Vector3.Dot(d, _roomFwd);
            float lateral = Mathf.Abs(Vector3.Dot(d, _roomSide));
            if (d.magnitude < 0.6f) return true;
            // Kapı düzlemine (görünmez engelin önüne) vardı ya da geçti
            return along < DoorPlaneOffset + PlayerRadius + 0.15f && lateral < 1.2f;
        }

        // ------------------------------------------------------------------
        // Elde tutulan nesneler, ibrik, çay akışı, hedef işaretçisi
        // ------------------------------------------------------------------

        private void UpdateHeldItems(float dt)
        {
            if (mainCamera == null || _player == null) return;
            Transform cam = mainCamera.transform;
            Quaternion yawRot = Quaternion.Euler(0f, cam.eulerAngles.y, 0f);

            // Hareket hızı -> salınım
            Vector3 pos = _player.transform.position;
            float spd = dt > 0f ? Flat(pos - _prevFramePos).magnitude / dt : 0f;
            _prevFramePos = pos;
            _moveSpeedSmoothed = Mathf.Lerp(_moveSpeedSmoothed, spd, dt * 6f);
            float time = Time.time;
            float swayK = Mathf.Clamp01(_moveSpeedSmoothed / 2.5f);
            Vector3 sway = new Vector3(Mathf.Sin(time * 5.2f) * 0.008f, Mathf.Abs(Mathf.Sin(time * 5.2f)) * 0.01f, 0f) * swayK
                           + new Vector3(Mathf.Sin(time * 1.3f) * 0.002f, Mathf.Sin(time * 1.9f) * 0.002f, 0f);

            if (_hasSage && !_sageAnimating && _sage != null)
            {
                _sagePick = Mathf.MoveTowards(_sagePick, 1f, dt / 0.35f);
                float k = Mathf.SmoothStep(0f, 1f, _sagePick);
                Vector3 hand = cam.TransformPoint(SageHoldLocal + sway);
                _sage.position = Vector3.Lerp(_sageFrom, hand, k);
                _sage.rotation = yawRot * Quaternion.Euler(18f, -25f, -28f);
            }

            if (_hasCup && !_cupAnimating && _cup != null)
            {
                _cupPick = Mathf.MoveTowards(_cupPick, 1f, dt / 0.35f);
                float k = Mathf.SmoothStep(0f, 1f, _cupPick);
                // Dolu fincan taşırken salınım daha yumuşak (dikkatli yürüyüş)
                float careful = _cupFill >= 1f ? 0.6f : 1f;
                Vector3 hand = cam.TransformPoint(CupHoldLocal + sway * careful);
                Vector3 target = Vector3.Lerp(hand, _cupPourPos, Mathf.SmoothStep(0f, 1f, _pourBlend));
                _cup.position = Vector3.Lerp(_cupFrom, target, k);
                float tilt = Mathf.Sin(time * 5.2f) * 3f * swayK * careful;
                _cup.rotation = yawRot * Quaternion.Euler(0f, 0f, tilt) * _cupBaseRot;
            }
        }

        private void UpdateKettle(float dt)
        {
            if (_kettle == null) return;
            float k = Mathf.SmoothStep(0f, 1f, _pourBlend);
            Quaternion tilt = Quaternion.FromToRotation(_spoutDir, Vector3.Slerp(_spoutDir, Vector3.down, 0.5f * k).normalized);
            _kettle.position = _kettleBasePos + Vector3.up * (0.10f * k);
            _kettle.rotation = tilt * _kettleBaseRot;

            // Kaynarken ibrik hafifçe titrer
            if (_waterHot && !_brewDone && k < 0.01f)
            {
                _kettle.position += new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * 23f)) * 0.0025f, 0f);
            }
        }

        private void UpdateStream()
        {
            if (_stream == null) return;
            bool show = _pouring && _pourBlend > 0.85f && _cupFill < 1f && _hasCup;
            if (_stream.gameObject.activeSelf != show) _stream.gameObject.SetActive(show);
            if (!show) return;
            Vector3 a = _spoutTip.position;
            Vector3 b = _liquid != null && _liquid.gameObject.activeSelf ? _liquid.position : _cup.position;
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return;
            _stream.position = (a + b) * 0.5f;
            _stream.rotation = Quaternion.FromToRotation(Vector3.up, d / len);
            float w = 0.011f + Mathf.Sin(Time.time * 31f) * 0.0015f;
            _stream.localScale = new Vector3(w, len * 0.5f, w);
        }

        private void SetLiquid(float fill)
        {
            if (_liquid == null) return;
            bool show = fill > 0.01f;
            if (_liquid.gameObject.activeSelf != show) _liquid.gameObject.SetActive(show);
            if (!show) return;
            float k = Mathf.Clamp01(fill);
            float diam = Mathf.Lerp(_liquidDiamBottom, _liquidDiamTop, k);
            _liquid.localPosition = new Vector3(0f, Mathf.Lerp(_liquidBottom, _liquidTop, k), 0f);
            _liquid.localScale = new Vector3(diam, 0.002f, diam);
        }

        private void UpdateMarker(float dt)
        {
            Vector3? p = MarkerPoint();
            bool show = p.HasValue && !_busy && !_leaving;
            if (!show) { ObjectiveMarker.Hide(); return; }
            ObjectiveMarker.Show(p.Value);
            // Takılınca işaret büyür ve daha belirgin zıplar.
            ObjectiveMarker.Urgency = Mathf.Clamp01((_goalTime - hintDelay * 0.6f) / 6f);
        }

        private Vector3? MarkerPoint()
        {
            switch (_goal)
            {
                case Goal.Talk:
                case Goal.Serve:
                    return _mother.HeadWorldPosition + Vector3.up * 0.38f;
                case Goal.TakeSage:
                    return _jarPoint + Vector3.up * 0.26f;
                case Goal.Fan:
                    return _kettleBasePos + Vector3.up * 0.42f;
                case Goal.AddSage:
                case Goal.Pour:
                    return _kettleBasePos + Vector3.up * 0.42f;
                case Goal.Brew:
                    if (!_hasCup) return _cupHome + Vector3.up * 0.22f;
                    return null;
                case Goal.TakeCup:
                    return _cupHome + Vector3.up * 0.22f;
                case Goal.Exit:
                    return _exit + Vector3.up * 2.0f;
                default:
                    return null;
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
                // Kapsül: diz hizasından (sedir, sehpa, mangal) baş hizasına kadar
                Vector3 p1 = new Vector3(pos.x, _floorY + ProbeLow, pos.z);
                Vector3 p2 = new Vector3(pos.x, _floorY + ProbeHigh, pos.z);

                RaycastHit hit;
                if (Physics.CapsuleCast(p1, p2, PlayerRadius, dir, out hit, len + 0.02f, ~0, QueryTriggerInteraction.Ignore))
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

            if (_hasRoomBounds)
            {
                // Son güvence: oda sınırının dışına (pencere, köşe, kapı) hiçbir koşulda çıkılmaz.
                pos.x = Mathf.Clamp(pos.x, _roomBounds.min.x + 0.3f, _roomBounds.max.x - 0.3f);
                pos.z = Mathf.Clamp(pos.z, _roomBounds.min.z + 0.3f, _roomBounds.max.z - 0.3f);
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

        private void Say(string speaker, string line, float seconds)
        {
            _hud.ShowSubtitle(speaker, line, seconds);
            _dialogUntil = Time.time + seconds;
            _subtitleUntil = Time.time + seconds;
            // Yeni satır öncekini keser: sadece konuşan karakter jest yapar.
            _motherTalkUntil = speaker == SpeakerMother ? Time.time + seconds : 0f;
            _siblingTalkUntil = speaker == SpeakerSibling ? Time.time + seconds : 0f;
        }

        /// <summary>
        /// Satırı gösterir ve <paramref name="wait"/> kadar bekler; sol tıkla erken biter (DialogueInput).
        /// Geçilirse altyazı asılı kalmaz (sıradaki satır yenisini gösterir).
        /// </summary>
        private IEnumerator SayWait(string speaker, string line, float seconds, float wait)
        {
            Say(speaker, line, seconds);
            float start = Time.time;
            _lineWaits++;
            yield return DialogueInput.Wait(wait);
            _lineWaits--;
            // Yalnızca geçildiyse gizle (süresi dolduysa HUD zaten gizledi).
            if (Time.time - start < seconds - 0.05f) HideSubtitleNow();
        }

        private void HideSubtitleNow()
        {
            if (_hud != null) _hud.HideSubtitle();
            _subtitleUntil = 0f;
            if (_dialogUntil > Time.time) _dialogUntil = Time.time;
            _motherTalkUntil = 0f;
            _siblingTalkUntil = 0f;
        }

        /// <summary>
        /// Bekleyişsiz gösterilen serbest altyazılar (kardeşin selamı, annenin ipuçları, kapanış satırları):
        /// ekrandayken sol tık altyazıyı kapatır. Etkileşim E / X ile olduğu için sol tık oyun girdisi değildir.
        /// </summary>
        private void UpdateFreeSubtitleSkip()
        {
            if (_lineWaits > 0 || Time.time >= _subtitleUntil) return;
            if (DialogueInput.TryConsumeAdvance()) HideSubtitleNow();
        }

        private void PlayOneShot(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || _sfx == null) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(clip, volume);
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

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static Bounds CombinedBounds(Transform t)
        {
            Renderer[] rs = t != null ? t.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            if (rs.Length == 0) return new Bounds(t != null ? t.position : Vector3.zero, Vector3.one * 0.1f);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        private static void DisableColliders(Transform t)
        {
            if (t == null) return;
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
            }
        }

        /// <summary>Nesneyi, verilen dünya noktasında duran (dönüşü sıfır) yeni bir pivotun çocuğu yapar.</summary>
        private static Transform WrapInPivot(Transform t, Vector3 pivotPos, string name)
        {
            GameObject p = new GameObject(name);
            p.transform.position = pivotPos;
            p.transform.rotation = Quaternion.identity;
            if (t != null) t.SetParent(p.transform, true);
            return p.transform;
        }

        private static Material MakeUnlit(Color c)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return TrainingVisualUtils.CreateMaterial(c, 0.2f, 0f, c);
            Material m = new Material(unlit);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            return m;
        }

        private void LeaveGame(bool completed)
        {
            if (_leaving && !completed) return;
            _leaving = true;

            if (completed)
            {
                PlayerPrefs.SetInt(PrefsDoneKey, 1);
                PlayerPrefs.Save();
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Bitince harem koridorundan bahçeye yürünür (HaremWalk, gündüz), oradan Aşık Kemiği açılır.
            // HaremWalk ya da Aşık Kemiği Build Settings'te yoksa Go() doğrudan sıradakine geçer (hub'a asla).
            // Tab / View geliştirici kısayolu olarak hub'a döner.
            if (completed)
            {
                MiniGames.HaremWalk.HaremWalkRoute.Go(MiniGames.HaremWalk.HaremWalkRoute.Route.ToGarden,
                    NextSceneName, NextMiniGameId);
                return;
            }
            MiniGameSession.ReturnToHub();
        }
    }
}
