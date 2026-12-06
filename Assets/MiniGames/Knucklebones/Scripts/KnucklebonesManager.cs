using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using Game.Story;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniGames.Knucklebones
{
    /// <summary>
    /// Aşık Kemiği (Çocukluk Rutini): saray bahçesinde kardeşle aşık vurma oyunu. Tam 3 tur oynanır; maç
    /// galibiyet, beraberlik ya da mağlubiyetle biter. Her sonucun kendi kısa tepkisi vardır; Lala'nın sözüyle
    /// ekranın kenarları kararır (galibiyette hafif, mağlubiyette daha güçlü — gizli baskı).
    /// Aşık kardeşe, çocuklara ya da Lala'ya değerse atış faul sayılır ve o kişinin tepkisi oynar.
    /// Sonunda Büyük Abin gelir: İmparator gelmiştir; şehzade bahçe kapısından harem üzerinden divana gider.
    /// Her şey çalışma zamanında kurulur; sahne neredeyse boştur.
    /// </summary>
    public partial class KnucklebonesManager : MonoBehaviour
    {
        public const string LocationName = "PalaceGarden";

        private enum MatchOutcome { Win, Draw, Loss }

        [Header("Oyun Ayarları")]
        public int bonesPerTur = 7;
        public int turCount = 3;
        public int throwsPerTur = 3;
        public float boneScale = 1.6f;
        public float circleOuterRadius = 1.05f;
        public float eyeHeight = 1.25f;
        [Range(0f, 1f)] public float siblingHitChance = 0.38f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        // Dünya
        private LoadedLocation _loc;
        private bool _hasLocation;
        private Vector3 _center;
        private Vector3 _throwPoint;
        private float _groundY;
        private Vector3 _siblingPos;
        private Vector3[] _childPos = new Vector3[3];
        private Vector3 _lalaPos;
        private Vector3 _elderPos;

        private KnucklebonesBoneFactory _boneFactory;
        private KnucklebonesHud _hud;
        private KnucklebonesNpcFigure _sibling;
        private KnucklebonesNpcFigure _lala;
        private KnucklebonesNpcFigure _elder;
        private readonly List<KnucklebonesNpcFigure> _children = new List<KnucklebonesNpcFigure>();
        // Keçe karakter görünümleri (3D yer tutucu figürlerin yerine görünen 2D rig'ler) ve konuşan karakter
        private readonly Dictionary<KnucklebonesNpcFigure, FeltCharacterView> _feltViews = new Dictionary<KnucklebonesNpcFigure, FeltCharacterView>();
        private FeltCharacterView _talkingView;
        private float _talkUntil;
        private readonly List<Rigidbody> _targets = new List<Rigidbody>();

        // Ses
        private AudioSource _sfx;
        private AudioSource _joyAudio;
        private bool _joyActive;
        private Light _fill;

        // Kamera / bakış
        private float _baseYaw;
        private float _yaw;
        private float _pitch;
        private float _baseFov = 60f;
        private float _fovKick;
        private GameObject _heldBone;
        private GameObject _aimMarker;

        // Oyuncu girdisi
        private bool _awaitingPlayerThrow;
        private bool _charging;
        private bool _playerReleased;
        private float _chargeTime;
        private float _power;
        private Vector3 _releaseLand;

        // Oyun durumu
        private int _playerScore;
        private int _siblingScore;
        private int _tur;
        private int _throwIndex;
        private bool _leaving;

        // Güç [_sweetMin, _sweetMax] arasındaysa aşık tam nişan noktasına düşer; altında kısa, üstünde uzun düşer.
        // Çubukta renkli bölge çizilmez: yerdeki sarı işaret güçle birlikte kayar ve düşeceği yeri gösterir.
        // Hafif uyarlanır yardım: üst üste ıskalamada bu aralık biraz genişler (sonucu zorlamaz).
        private int _missStreak;
        private float _sweetMin = 0.45f;
        private float _sweetMax = 0.70f;
        private float _chargeSpeed = 0.75f;
        private float _assistRadius = 0.30f;
        private float _assistPull = 0.65f;

        // Aşık birine değerse: faul + kişiye özel tepki. Sayılar epilogdaki bazı cümleleri değiştirir.
        private const float PersonHitRadius = 0.6f;
        private int _siblingHits;
        private int _lalaHits;
        private readonly int[] _childHits = new int[3];
        private bool _lalaWarned;

        // İmparator epilogu: oyuncu ayağa kalkar ve bahçenin harem kapısına yürür (birinci şahıs), oradan divana.
        private FirstPersonController _walker;
        private bool _walkMode;
        private Vector3 _lastWalkPos;
        private const float WalkerRadius = 0.3f;
        private const float WalkerProbeHeight = 0.9f;

        private void Start()
        {
            MiniGames.DivanCall.ChapterOneFelt.BeginScene();   // keçe diorama (bkz. KnucklebonesFelt.cs)

            // Chapter II: harem yürüyüşü (sabah) bahçeden geçişi ister — oyun yok, talimhaneye yürünür.
            if (ConsumePassFlag())
            {
                StartGardenPass();
                return;
            }

            ObjectiveMarker.Hide();
            LoadWorld();
            ConfigureLighting();
            SetupCamera();
            SetupAudio();
            SetupBonesAndAim();
            BuildNpcs();
            ApplyFeltDiorama();

            _hud = new KnucklebonesHud();
            _hud.Build();
            ApplyAssist();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            StartCoroutine(MatchRoutine());
        }

        /// <summary>
        /// Hikâye gün saati (StoryTimeOfDay). Chapter I: ikindi sonu (sıcak, ~25°); oyun sonunda altın saate yumuşakça
        /// iner (<see cref="SunsetRoutine"/>, kararmaz). Chapter II geçişi: sabah. Bahçenin pusulası gerçek (güney = harem
        /// kapısı, kuzey = abinin kapısı); oyuncu kuzeye bakar, ikindi güneşi sol arkasından gelir.
        /// </summary>
        private StoryTimeOfDay.Stage _todStage = StoryTimeOfDay.Stage.LateAfternoon;
        private StoryTimeOfDay.Preset _tod;
        private float _todNorthYaw;
        private UnityEngine.Rendering.Volume _todVolume;
        private const float GardenAmbient = 1.15f;     // açık bahçe: oyun alanı okunaklı kalsın (keçe ışığı emer)
        private const float GardenShadow = 0.72f;      // duvar/ağaç gölgeleri oyun alanını karartmasın

        /// <summary>
        /// Sahnede pişirilmiş ışık yok; Skybox ortam ışığı çalışma zamanında neredeyse siyah kalıyor.
        /// Üç tonlu ortam ışığı, güneş (StoryTimeOfDay), yumuşak ve yarı saydam gölge, gölgesiz dolgu ışığı.
        /// </summary>
        private void ConfigureLighting()
        {
            ComputePassBasis();
            _todNorthYaw = Mathf.Atan2(_passNorth.x, _passNorth.z) * Mathf.Rad2Deg;
            _tod = StoryTimeOfDay.Get(_todStage);

            Light sun = null;
            Light[] lights = FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type != LightType.Directional) continue;
                if (sun == null) sun = lights[i];
                else lights[i].enabled = false;
            }
            if (sun == null)
            {
                GameObject sunGo = new GameObject("KB_Sun");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;

            // Gölgede kalan yüzleri aydınlatan gölgesiz karşı ışık (güneşin karşısından).
            GameObject fillGo = new GameObject("KB_FillLight");
            fillGo.transform.SetParent(transform, false);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.shadows = LightShadows.None;
            _fill = fill;

            ApplyTimeOfDay(sun, _tod);
        }

        /// <summary>Güneş, ortam, sis ve dolgu ışığını bir gün saati ön ayarına göre kurar (geçişte her kare çağrılır).</summary>
        private void ApplyTimeOfDay(Light sun, StoryTimeOfDay.Preset p)
        {
            if (sun != null)
            {
                StoryTimeOfDay.Apply(sun, p, _todNorthYaw);
                sun.shadowStrength = p.ShadowStrength * GardenShadow;
            }
            StoryTimeOfDay.ApplyAmbient(p, GardenAmbient);
            StoryTimeOfDay.ApplyFog(p, 0.7f);
            if (_fill != null)
            {
                _fill.transform.rotation = Quaternion.Euler(35f, _todNorthYaw + p.Azimuth + 25f, 0f);
                StoryTimeOfDay.ApplyFill(_fill, p, 1.3f);
            }
            if (_todVolume != null) StoryTimeOfDay.UpdatePostFx(_todVolume, p);
            if (mainCamera != null && mainCamera.clearFlags == CameraClearFlags.SolidColor) mainCamera.backgroundColor = FeltSkyBackground(p);
            UpdateFeltSky(p);
        }

        private void OnDisable()
        {
            DialogueInput.Suppressed = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void LoadWorld()
        {
            _loc = LocationLoader.Load(LocationName);
            _hasLocation = _loc != null && _loc.Marker("ThrowPoint") != null && _loc.Marker("CircleCenter") != null;

            Vector3 fbCenter = Vector3.zero;
            _center = _loc != null ? _loc.MarkerPosition("CircleCenter", fbCenter) : fbCenter;
            _groundY = _center.y;
            _throwPoint = _loc != null
                ? _loc.MarkerPosition("ThrowPoint", _center + new Vector3(0f, 0f, -3.6f))
                : _center + new Vector3(0f, 0f, -3.6f);
            _throwPoint.y = _groundY;

            _siblingPos = FlatAtGround(_loc != null
                ? _loc.MarkerPosition("NPC_Sibling", _center + new Vector3(1.8f, 0f, -0.8f))
                : _center + new Vector3(1.8f, 0f, -0.8f));
            Vector3[] fbChildren =
            {
                _center + new Vector3(-1.9f, 0f, 0.2f),
                _center + new Vector3(0.6f, 0f, 1.7f),
                _center + new Vector3(-1.7f, 0f, -1.6f)
            };
            for (int i = 0; i < 3; i++)
            {
                _childPos[i] = FlatAtGround(_loc != null
                    ? _loc.MarkerPosition("NPC_Child_0" + (i + 1), fbChildren[i])
                    : fbChildren[i]);
            }

            Vector3 behind = (_throwPoint - _center);
            behind.y = 0f;
            behind = behind.sqrMagnitude > 0.01f ? behind.normalized : Vector3.back;
            _lalaPos = FlatAtGround(_loc != null
                ? _loc.MarkerPosition("NPC_Lala", _throwPoint + behind * 4.8f)
                : _throwPoint + behind * 4.8f);
            _elderPos = FlatAtGround(_loc != null
                ? _loc.MarkerPosition("NPC_BrotherElder_Enter", _center - behind * 10f)
                : _center - behind * 10f);

            // Fizik zemini (görünmez): kemikler her durumda düşmesin.
            GameObject ground = new GameObject("KB_PhysicsGround");
            ground.transform.SetParent(transform, false);
            ground.transform.position = new Vector3(_center.x, _groundY - 0.5f, _center.z);
            BoxCollider gc = ground.AddComponent<BoxCollider>();
            gc.size = new Vector3(70f, 1f, 70f);
            // Malzeme fabrikadan sonra atanır (SetupBonesAndAim).

            if (!_hasLocation)
            {
                BuildFallbackWorld();
            }
        }

        private Vector3 FlatAtGround(Vector3 p)
        {
            p.y = _groundY;
            return p;
        }

        private void BuildFallbackWorld()
        {
            Transform root = new GameObject("KB_FallbackWorld").transform;
            root.SetParent(transform, false);
            Material grass = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.45f, 0.24f), 0.1f);
            Material dirt = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.43f, 0.30f), 0.08f);
            Material line = TrainingVisualUtils.CreateMaterial(new Color(0.92f, 0.88f, 0.76f), 0.1f);

            TrainingVisualUtils.CreatePart("FallbackGround", PrimitiveType.Cube, root,
                new Vector3(_center.x, _groundY - 0.25f, _center.z), Vector3.zero, new Vector3(60f, 0.5f, 60f), grass);
            TrainingVisualUtils.CreatePart("FallbackDirt", PrimitiveType.Cube, root,
                new Vector3(_center.x, _groundY - 0.02f, _center.z - 1.5f), Vector3.zero, new Vector3(7f, 0.04f, 8f), dirt);
            TrainingVisualUtils.CreatePart("FallbackCircle", PrimitiveType.Cylinder, root,
                new Vector3(_center.x, _groundY + 0.002f, _center.z), Vector3.zero,
                new Vector3(circleOuterRadius * 2f, 0.002f, circleOuterRadius * 2f), line);
            TrainingVisualUtils.CreatePart("FallbackCircleInner", PrimitiveType.Cylinder, root,
                new Vector3(_center.x, _groundY + 0.004f, _center.z), Vector3.zero,
                new Vector3(circleOuterRadius * 2f - 0.12f, 0.002f, circleOuterRadius * 2f - 0.12f), dirt);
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

            Vector3 toCenter = _center - _throwPoint;
            toCenter.y = 0f;
            if (toCenter.sqrMagnitude < 0.01f) toCenter = Vector3.forward;
            _baseYaw = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg;
            _yaw = 0f;

            float dist = toCenter.magnitude;
            _pitch = Mathf.Clamp(Mathf.Atan2(eyeHeight, dist) * Mathf.Rad2Deg * 0.85f, 5f, 30f);

            mainCamera.nearClipPlane = 0.05f;
            mainCamera.fieldOfView = _baseFov;
            // Keçe diorama: skybox yerine düz yün rengi + katmanlı keçe gökyüzü silindiri (KnucklebonesFelt.cs)
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            StoryTimeOfDay.ApplyBackground(mainCamera, _tod);
            mainCamera.backgroundColor = FeltSkyBackground(_tod);
            _todVolume = StoryTimeOfDay.ApplyPostFx(mainCamera, _tod);
            MiniGames.DivanCall.ChapterOneFelt.TunePostFx(_todVolume, -5f, 3f, 0.24f, 0.22f);
            ApplyCameraTransform();
        }

        private void ApplyCameraTransform()
        {
            if (mainCamera == null) return;
            mainCamera.transform.position = new Vector3(_throwPoint.x, _groundY + eyeHeight, _throwPoint.z);
            mainCamera.transform.rotation = Quaternion.Euler(_pitch, _baseYaw + _yaw, 0f);
        }

        private void SetupAudio()
        {
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;

            _joyAudio = gameObject.AddComponent<AudioSource>();
            _joyAudio.playOnAwake = false;
            _joyAudio.spatialBlend = 0f;
        }

        private void SetupBonesAndAim()
        {
            Transform source = _hasLocation ? _loc.Find("Knucklebone") : null;
            _boneFactory = new KnucklebonesBoneFactory(source, boneScale, transform);

            // Zemin malzemesi
            BoxCollider gc = transform.Find("KB_PhysicsGround") != null
                ? transform.Find("KB_PhysicsGround").GetComponent<BoxCollider>()
                : null;
            if (gc != null) gc.sharedMaterial = _boneFactory.GroundMaterial;
            if (_hasLocation)
            {
                Transform dirt = _loc.Find("PlayArea_Dirt");
                if (dirt != null)
                {
                    foreach (Collider c in dirt.GetComponents<Collider>())
                    {
                        c.sharedMaterial = _boneFactory.GroundMaterial;
                    }
                }
            }

            // Elde tutulan kemik
            _heldBone = _boneFactory.CreateVisualOnly();
            _heldBone.transform.SetParent(mainCamera.transform, false);
            _heldBone.transform.localPosition = new Vector3(0.17f, -0.16f, 0.45f);
            _heldBone.SetActive(false);

            // Nişan işareti (düşme noktası)
            Material markerMat = TrainingVisualUtils.CreateMaterial(
                new Color(1f, 0.85f, 0.3f), 0.1f, 0f, new Color(0.55f, 0.40f, 0.08f));
            _aimMarker = TrainingVisualUtils.CreatePart("KB_AimMarker", PrimitiveType.Cylinder, transform,
                new Vector3(_center.x, _groundY + 0.03f, _center.z), Vector3.zero,
                new Vector3(0.22f, 0.004f, 0.22f), markerMat);
            _aimMarker.SetActive(false);
        }

        private void BuildNpcs()
        {
            Color skin = new Color(0.82f, 0.62f, 0.48f);

            _sibling = KnucklebonesNpcFigure.Create("Kardes", _siblingPos, _center, 1.05f,
                new Color(0.20f, 0.42f, 0.72f), skin, new Color(0.62f, 0.12f, 0.14f), transform);

            Color[] clothes =
            {
                new Color(0.70f, 0.52f, 0.18f),
                new Color(0.28f, 0.58f, 0.40f),
                new Color(0.62f, 0.30f, 0.52f)
            };
            float[] heights = { 1.10f, 1.05f, 1.14f };
            for (int i = 0; i < 3; i++)
            {
                _children.Add(KnucklebonesNpcFigure.Create("Cocuk_" + (i + 1), _childPos[i], _center, heights[i],
                    clothes[i], skin, new Color(0.24f, 0.16f, 0.10f), transform));
            }

            _lala = KnucklebonesNpcFigure.Create("Lala", _lalaPos, _throwPoint, 1.75f,
                new Color(0.36f, 0.13f, 0.24f), skin, new Color(0.93f, 0.88f, 0.76f), transform);

            _elder = KnucklebonesNpcFigure.Create("BuyukAbi", _elderPos, _throwPoint, 1.78f,
                new Color(0.14f, 0.30f, 0.22f), skin, new Color(0.65f, 0.10f, 0.12f), transform);
            _elder.gameObject.SetActive(false);

            // Keçe karakterler: kardeş ve cariye çocukları → Çocuk, Lala (ayakta: otomatik tam boy LalaAyakta), büyük abi → Abi1
            Felt(_sibling, FeltCharacterId.Cocuk);
            for (int i = 0; i < _children.Count; i++) Felt(_children[i], FeltCharacterId.Cocuk);
            Felt(_lala, FeltCharacterId.Lala);
            Felt(_elder, FeltCharacterId.Abi1);
        }

        /// <summary>
        /// Figüre keçe rig takar (baş tepesi = figürün boyu). Rig figürün "Visual" çocuğuna taşınır ki sevinç zıplaması,
        /// atış hamlesi ve irkilme ötelemeleri rig'e de geçsin.
        /// </summary>
        private FeltCharacterView Felt(KnucklebonesNpcFigure fig, FeltCharacterId id)
        {
            if (fig == null) return null;
            FeltCharacterView v = FeltCharacters.Attach(fig.transform, id, fig.Height);
            if (v == null) return null;
            Transform visual = fig.transform.Find("Visual");
            if (visual != null) v.transform.SetParent(visual, true);
            _feltViews[fig] = v;
            return v;
        }

        /// <summary>Altyazıyı gösterir; konuşan figürün keçe rig'i (varsa) birkaç saniye konuşma jesti yapar.</summary>
        private void ShowLine(string speaker, string line, KnucklebonesNpcFigure who = null)
        {
            _hud.ShowSubtitle(speaker, line);
            if (who == null)
            {
                if (speaker == "Kardeşin") who = _sibling;
                else if (speaker == "Lala") who = _lala;
                else if (speaker == "Büyük Abin") who = _elder;
                else if (speaker == "Bahçıvan") who = _gardener;
            }
            if (_talkingView != null) _talkingView.SetTalking(false);
            FeltCharacterView v;
            _talkingView = who != null && _feltViews.TryGetValue(who, out v) ? v : null;
            _talkUntil = Time.time + Mathf.Clamp(0.8f + (line != null ? line.Length : 0) * 0.07f, 1.6f, 6f);
            if (_talkingView != null) _talkingView.SetTalking(true);
        }

        private void HideLine()
        {
            _hud.HideSubtitle();
            if (_talkingView != null) _talkingView.SetTalking(false);
            _talkingView = null;
        }

        private void UpdateFeltTalking()
        {
            if (_talkingView != null && Time.time >= _talkUntil)
            {
                _talkingView.SetTalking(false);
                _talkingView = null;
            }
        }

        // ------------------------------------------------------------------
        // Girdi / Update
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdateFeltTalking();
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (GameInput.ExitPressed)
            {
                LeaveGame();
                return;
            }

            if (_walkMode)
            {
                // Harem kapısına yürüyüş: kamera ve hareket FirstPersonController'da.
                if (_hud != null) _hud.Tick(dt);
                return;
            }

            HandleLook(mouse);
            HandlePlayerInput(mouse, kb, dt);
            UpdateAimMarker();
            UpdateHeldBone();
            UpdateFov(dt);
            ApplyCameraTransform();

            if (_hud != null) _hud.Tick(dt);
        }

        private void HandleLook(Mouse mouse)
        {
            // Oyun kolu: sağ çubuk (imleç kilidinden bağımsız)
            Vector2 padLook = GameInput.GamepadLook * (0.6f * Time.deltaTime);
            if (padLook.sqrMagnitude > 0f)
            {
                _yaw = Mathf.Clamp(_yaw + padLook.x, -175f, 175f);
                _pitch = Mathf.Clamp(_pitch - padLook.y * 0.7f, -35f, 60f);
            }

            if (mouse == null || Cursor.lockState != CursorLockMode.Locked) return;
            Vector2 delta = mouse.delta.ReadValue();
            const float sens = 0.12f;
            _yaw = Mathf.Clamp(_yaw + delta.x * sens, -175f, 175f);
            _pitch = Mathf.Clamp(_pitch - delta.y * sens, -35f, 60f);
        }

        private void HandlePlayerInput(Mouse mouse, Keyboard kb, float dt)
        {
            if (!_awaitingPlayerThrow || _playerReleased) return;
            if (MissionBriefing.BlocksInput)
            {
                _charging = false;
                return;
            }

            bool pressed = false;
            bool released = false;
            if (mouse != null)
            {
                pressed |= mouse.leftButton.wasPressedThisFrame;
                released |= mouse.leftButton.wasReleasedThisFrame;
            }
            if (kb != null)
            {
                pressed |= kb.spaceKey.wasPressedThisFrame;
                released |= kb.spaceKey.wasReleasedThisFrame;
            }
            bool padPressed = GameInput.GamepadAttackPressed;
            pressed |= padPressed;
            released |= GameInput.GamepadAttackReleased;

            if (pressed && !_charging)
            {
                if (Cursor.lockState != CursorLockMode.Locked && !padPressed)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                else
                {
                    _charging = true;
                    _chargeTime = 0f;
                    _power = 0f;
                    if (_hud != null) _hud.SetPowerVisible(true);
                }
            }

            if (_charging)
            {
                _chargeTime += dt;
                _power = Mathf.PingPong(_chargeTime * _chargeSpeed, 1f);
                if (_hud != null) _hud.SetPower(_power);

                if (released)
                {
                    _charging = false;
                    _releaseLand = ComputeLanding(GetAimPoint(), _power);
                    _playerReleased = true;
                }
            }
        }

        private Vector3 GetAimPoint()
        {
            Transform ct = mainCamera.transform;
            Vector3 fwd = ct.forward;
            Vector3 origin = ct.position;
            Vector3 p;
            if (fwd.y < -0.03f)
            {
                float t = (origin.y - _groundY) / (-fwd.y);
                p = origin + fwd * t;
            }
            else
            {
                Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
                if (flat.sqrMagnitude < 0.0001f) flat = Quaternion.Euler(0f, _baseYaw, 0f) * Vector3.forward;
                p = origin + flat.normalized * 7f;
            }

            Vector3 d = p - origin;
            d.y = 0f;
            float len = d.magnitude;
            if (len > 8.5f) p = origin + d / len * 8.5f;
            else if (len < 1.2f && len > 0.001f) p = origin + d / len * 1.2f;
            p.y = _groundY;
            return p;
        }

        private float LandFactor(float power)
        {
            float dev = power < _sweetMin ? power - _sweetMin : (power > _sweetMax ? power - _sweetMax : 0f);
            return 1f + dev * 1.1f;
        }

        private Vector3 ComputeLanding(Vector3 aim, float power)
        {
            Vector3 o = mainCamera.transform.position;
            Vector3 d = aim - o;
            d.y = 0f;
            Vector3 land = o + d * LandFactor(power);
            land.y = _groundY + 0.03f;

            // Küçük nişan yardımı: yakındaki bir aşığa hafifçe çeker.
            Rigidbody best = null;
            float bestDist = _assistRadius;
            for (int i = 0; i < _targets.Count; i++)
            {
                if (_targets[i] == null) continue;
                Vector3 tp = _targets[i].position;
                float dd = new Vector2(tp.x - land.x, tp.z - land.z).magnitude;
                if (dd < bestDist)
                {
                    bestDist = dd;
                    best = _targets[i];
                }
            }
            if (best != null)
            {
                Vector3 dir = best.position - o;
                dir.y = 0f;
                dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
                Vector3 snap = best.position - dir * 0.10f;
                snap.y = land.y;
                land = Vector3.Lerp(land, snap, _assistPull);
            }
            return land;
        }

        private void UpdateAimMarker()
        {
            if (_aimMarker == null) return;
            bool show = _awaitingPlayerThrow && !_playerReleased;
            if (_aimMarker.activeSelf != show) _aimMarker.SetActive(show);
            if (!show) return;

            float p = _charging ? _power : 0.5f * (_sweetMin + _sweetMax);
            Vector3 land = ComputeLanding(GetAimPoint(), p);
            _aimMarker.transform.position = new Vector3(land.x, _groundY + 0.03f, land.z);
        }

        private void UpdateHeldBone()
        {
            if (_heldBone == null) return;
            bool show = _awaitingPlayerThrow && !_playerReleased;
            if (_heldBone.activeSelf != show) _heldBone.SetActive(show);
            if (!show) return;

            float pull = _charging ? _power : 0f;
            _heldBone.transform.localPosition = Vector3.Lerp(
                new Vector3(0.17f, -0.16f, 0.45f), new Vector3(0.21f, -0.10f, 0.30f), pull);
            _heldBone.transform.localRotation = Quaternion.Euler(10f, 25f, 0f) * _boneFactory.RestRotation;
        }

        private void UpdateFov(float dt)
        {
            _fovKick = Mathf.MoveTowards(_fovKick, 0f, dt * 6f);
            float target = _baseFov - (_charging ? 4f * _power : 0f) + _fovKick;
            mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, target, dt * 10f);
        }

        // ------------------------------------------------------------------
        // Atış mekaniği
        // ------------------------------------------------------------------

        private Rigidbody LaunchBone(Vector3 from, Vector3 land, out float flightTime)
        {
            Rigidbody rb = _boneFactory.CreatePhysicsBone(0.12f, true);
            rb.transform.position = from;
            rb.transform.rotation = Random.rotation;

            Vector3 flat = land - from;
            flat.y = 0f;
            flightTime = Mathf.Clamp(0.34f + flat.magnitude * 0.07f, 0.4f, 0.85f);
            Vector3 g = Physics.gravity;
            Vector3 vel = (land - from - 0.5f * g * flightTime * flightTime) / flightTime;
            rb.linearVelocity = vel;
            rb.angularVelocity = Random.onUnitSphere * Random.Range(8f, 16f);
            return rb;
        }

        private IEnumerator PlayerThrow()
        {
            _awaitingPlayerThrow = true;
            _playerReleased = false;
            _charging = false;
            _power = 0f;
            // Atış sırasında sol tık fırlatma girdisidir: diyalog geçirmesin.
            DialogueInput.Suppressed = true;
            if (_hud != null)
            {
                _hud.SetPower(0f);
                _hud.SetPowerVisible(false);
            }

            while (!_playerReleased)
            {
                yield return null;
            }
            _awaitingPlayerThrow = false;
            DialogueInput.Suppressed = false;
            if (_hud != null) _hud.SetPowerVisible(false);

            Vector3 from = _heldBone != null ? _heldBone.transform.position : mainCamera.transform.position;
            float flight;
            Rigidbody rb = LaunchBone(from, _releaseLand, out flight);
            PlaySfx("arrow_miss", 0.6f, 1.1f);
            StartCoroutine(PlayLater("arrow_hit", flight, 0.5f, 1.4f));
            _fovKick = 2.5f;

            yield return SettleAndScore(rb, true);
        }

        private IEnumerator SiblingThrow()
        {
            yield return new WaitForSeconds(0.7f);

            float chance = _siblingScore > _playerScore ? siblingHitChance * 0.65f : siblingHitChance;
            Vector3 from = _sibling.HandPosition;
            Vector3 dirFrom = _center - _siblingPos;
            dirFrom.y = 0f;
            dirFrom = dirFrom.sqrMagnitude > 0.01f ? dirFrom.normalized : Vector3.forward;

            Vector3 land;
            bool wantHit = _targets.Count > 0 && Random.value < chance;
            if (wantHit)
            {
                // Dairenin uzak yarısındaki aşıklar dışarı itilir; onları tercih et.
                List<Rigidbody> far = new List<Rigidbody>();
                for (int i = 0; i < _targets.Count; i++)
                {
                    if (_targets[i] == null) continue;
                    Vector3 rel = _targets[i].position - _center;
                    rel.y = 0f;
                    if (Vector3.Dot(rel, dirFrom) > 0.1f) far.Add(_targets[i]);
                }
                Rigidbody pick = far.Count > 0
                    ? far[Random.Range(0, far.Count)]
                    : _targets[Random.Range(0, _targets.Count)];
                Vector3 toT = pick.position - _siblingPos;
                toT.y = 0f;
                toT = toT.sqrMagnitude > 0.0001f ? toT.normalized : dirFrom;
                land = pick.position - toT * 0.10f + new Vector3(Random.Range(-0.03f, 0.03f), 0f, Random.Range(-0.03f, 0.03f));
            }
            else
            {
                land = FindEmptySpot();
            }
            land.y = _groundY + 0.03f;

            _sibling.PlayLunge();
            float flight;
            Rigidbody rb = LaunchBone(from, land, out flight);
            PlaySfx("arrow_miss", 0.45f, 1.25f);
            StartCoroutine(PlayLater("arrow_hit", flight, 0.4f, 1.5f));

            yield return SettleAndScore(rb, false);
        }

        private Vector3 FindEmptySpot()
        {
            Vector3 best = _center;
            float bestMin = -1f;
            for (int k = 0; k < 12; k++)
            {
                Vector2 r = Random.insideUnitCircle * 0.85f;
                Vector3 p = _center + new Vector3(r.x, 0f, r.y);
                float minD = 99f;
                for (int i = 0; i < _targets.Count; i++)
                {
                    if (_targets[i] == null) continue;
                    Vector3 tp = _targets[i].position;
                    float d = new Vector2(tp.x - p.x, tp.z - p.z).magnitude;
                    if (d < minD) minD = d;
                }
                if (minD > bestMin)
                {
                    bestMin = minD;
                    best = p;
                }
            }
            return best;
        }

        private bool IsOutsideCircle(Vector3 p)
        {
            float dx = p.x - _center.x;
            float dz = p.z - _center.z;
            return (dx * dx + dz * dz) > circleOuterRadius * circleOuterRadius || p.y < _groundY - 1f;
        }

        private bool AllStill(Rigidbody thrown)
        {
            if (thrown != null && thrown.linearVelocity.sqrMagnitude > 0.02f) return false;
            for (int i = 0; i < _targets.Count; i++)
            {
                Rigidbody rb = _targets[i];
                if (rb == null) continue;
                if (rb.linearVelocity.sqrMagnitude > 0.02f || rb.angularVelocity.sqrMagnitude > 0.8f) return false;
            }
            return true;
        }

        private IEnumerator SettleAndScore(Rigidbody thrown, bool byPlayer)
        {
            const float minFlight = 0.9f;
            float elapsed = 0f;
            float stable = 0f;
            KnucklebonesNpcFigure hitPerson = null;
            while (elapsed < minFlight + 6f && (elapsed < minFlight || stable < 0.5f))
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                if (byPlayer && thrown != null)
                {
                    hitPerson = DetectPersonHit(thrown);
                    if (hitPerson != null) break;
                }
                if (elapsed >= minFlight) stable = AllStill(thrown) ? stable + dt : 0f;
                yield return null;
            }

            if (hitPerson != null)
            {
                yield return FoulRoutine(thrown, hitPerson);
                yield break;
            }

            int gain = 0;
            List<GameObject> collected = new List<GameObject>();
            for (int i = _targets.Count - 1; i >= 0; i--)
            {
                Rigidbody rb = _targets[i];
                if (rb == null)
                {
                    _targets.RemoveAt(i);
                    continue;
                }
                if (IsOutsideCircle(rb.position))
                {
                    gain++;
                    collected.Add(rb.gameObject);
                    _targets.RemoveAt(i);
                }
            }
            if (thrown != null) collected.Add(thrown.gameObject);

            if (byPlayer) _playerScore += gain; else _siblingScore += gain;
            if (byPlayer)
            {
                _missStreak = gain > 0 ? 0 : _missStreak + 1;
                ApplyAssist();
            }
            RefreshScoreText();

            if (gain > 0)
            {
                PlaySfx("sabotage_slip", 0.4f, 1.3f);
                string who = byPlayer ? "+" + gain + " aşık!" : "Kardeşin +" + gain;
                _hud.ShowBanner(who,
                    byPlayer ? new Color(1f, 0.86f, 0.40f) : new Color(0.75f, 0.85f, 1f), 1.6f);
            }
            else
            {
                _hud.ShowBanner(byPlayer ? "Iskaladın..." : "Kardeşin ıskaladı",
                    new Color(0.85f, 0.85f, 0.85f), 1.3f);
            }

            yield return new WaitForSeconds(1.0f);
            for (int i = 0; i < collected.Count; i++)
            {
                if (collected[i] != null) Destroy(collected[i]);
            }
        }

        // ------------------------------------------------------------------
        // Aşık birine değerse: faul + kişiye özel tepki
        // ------------------------------------------------------------------

        private int TotalPeopleHits
        {
            get { return _siblingHits + _lalaHits + _childHits[0] + _childHits[1] + _childHits[2]; }
        }

        /// <summary>
        /// Oyuncunun attığı aşık kardeşe, bir çocuğa ya da Lala'ya değdi mi / yanlarına (~0.6 m) mı düştü?
        /// Figürlerdeki tetik kapsülü (temas) ve düz mesafe birlikte kullanılır.
        /// </summary>
        private KnucklebonesNpcFigure DetectPersonHit(Rigidbody thrown)
        {
            Vector3 p = thrown.position;
            KnucklebonesNpcFigure best = null;
            float bestDist = PersonHitRadius;
            for (int i = -2; i < _children.Count; i++)
            {
                KnucklebonesNpcFigure fig = i == -2 ? _sibling : (i == -1 ? _lala : _children[i]);
                if (fig == null || !fig.gameObject.activeInHierarchy) continue;
                if (fig.ConsumeTouch(thrown)) return fig;
                if (p.y - _groundY > fig.Height + 0.15f) continue;
                float d = FlatDistance(p, fig.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = fig;
                }
            }
            return best;
        }

        private IEnumerator FoulRoutine(Rigidbody thrown, KnucklebonesNpcFigure fig)
        {
            // Aşık kişiden sekip yere düşer.
            if (thrown != null)
            {
                Vector3 away = thrown.position - fig.transform.position;
                away.y = 0f;
                away = away.sqrMagnitude > 0.0001f ? away.normalized : -fig.transform.forward;
                thrown.linearVelocity = away * 1.1f + Vector3.up * 0.9f;
                thrown.angularVelocity = Random.onUnitSphere * 6f;
            }
            PlaySfx("arrow_hit", 0.55f, 0.75f);

            fig.FacePoint(_throwPoint);
            fig.PlayFlinch();
            _hud.ShowBanner("Faul! Atış geçersiz", new Color(1f, 0.62f, 0.38f), 1.8f);

            string speaker;
            string line;
            int childIndex = _children.IndexOf(fig);
            bool othersLaugh = true;
            if (fig == _sibling)
            {
                _siblingHits++;
                speaker = "Kardeşin";
                line = _siblingHits == 1 ? "Ay! Bilerek yaptın!"
                    : _siblingHits == 2 ? "Yine mi?! Anneme söyleyeceğim, ağabey!"
                    : "Yeter ama! Kafamı değil, aşıkları vuracaksın!";
            }
            else if (fig == _lala)
            {
                _lalaHits++;
                speaker = "Lala";
                line = _lalaHits == 1 ? "Şehzadem! Bir daha olmasın."
                    : "Şehzadem… Bir şehzade hedefini şaşırmaz. Aşıklar orada.";
                othersLaugh = false;
                for (int i = 0; i < _children.Count; i++) _children[i].SetBow(true);
                _sibling.SetBow(true);
            }
            else
            {
                int n = childIndex >= 0 ? ++_childHits[childIndex] : 1;
                speaker = "Çocuk";
                line = n == 1 ? "Şehzadem, bana değil, aşıklara!"
                    : n == 2 ? "Ay! Yine mi şehzadem? Bu sefer gerçekten acıdı!"
                    : "Ben biraz geri çekileyim, şehzadem. Siz aşıklara atın.";
                if (n >= 3 && childIndex >= 0)
                {
                    Vector3 back = fig.transform.position - _center;
                    back.y = 0f;
                    back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.back;
                    StartCoroutine(WalkFigure(fig, fig.transform.position + back * 0.8f, 1.0f, false));
                }
            }
            ShowLine(speaker, line, fig);

            // Diğer çocuklar kıkırdar (Lala'ya değdiyse herkes susar).
            if (othersLaugh)
            {
                for (int i = 0; i < _children.Count; i++)
                {
                    if (_children[i] != fig) _children[i].SetJoy(true);
                }
                if (fig != _sibling) _sibling.SetJoy(true);
            }
            // Tepki satırı 2.6 sn ekranda kalır (1.4 sn'de kıkırdama söner); tek sol tık satırın tamamını geçer.
            yield return LineWaitWithMid(2.6f, 1.4f, () =>
            {
                for (int i = 0; i < _children.Count; i++) _children[i].SetJoy(false);
                _sibling.SetJoy(false);
            });

            // İkinci faulde (Lala'nın kendisine değmediyse) Lala bir kez araya girer.
            if (fig != _lala && !_lalaWarned && TotalPeopleHits >= 2)
            {
                _lalaWarned = true;
                ShowLine("Lala", "Şehzadem, aşıklara at. Hedefini şaşırma.");
                yield return DialogueInput.Wait(2.4f);
            }
            HideLine();

            // Herkes yerine döner; faul atışında halkadan çıkan aşık sayılmaz.
            for (int i = 0; i < _children.Count; i++)
            {
                _children[i].SetBow(false);
                _children[i].FacePoint(_center);
            }
            _sibling.SetBow(false);
            _sibling.FacePoint(_center);
            _lala.FacePoint(_throwPoint);

            for (int i = _targets.Count - 1; i >= 0; i--)
            {
                Rigidbody rb = _targets[i];
                if (rb == null || IsOutsideCircle(rb.position))
                {
                    if (rb != null) Destroy(rb.gameObject);
                    _targets.RemoveAt(i);
                }
            }
            if (thrown != null) Destroy(thrown.gameObject);
            RefreshScoreText();
        }

        // ------------------------------------------------------------------
        // Maç akışı
        // ------------------------------------------------------------------

        private void RefreshScoreText()
        {
            if (_hud == null) return;
            _hud.SetScore("Tur " + _tur + "/" + turCount + "   Atış " + Mathf.Clamp(_throwIndex, 1, throwsPerTur) + "/" + throwsPerTur
                          + "\nSen: " + _playerScore + "    Kardeşin: " + _siblingScore);
        }

        private string ProgressDetail()
        {
            return "Tur " + _tur + "/" + turCount + "  •  Halkada " + _targets.Count + " aşık\nSen " + _playerScore + " – " + _siblingScore + " Kardeşin";
        }

        private void SetObjectivePlayerTurn()
        {
            string tip = GameInput.Hint(
                "Sol tıkı basılı tut, <color=#F5C75C>sarı işaret</color> aşıklara gelince bırak",
                "RT'yi basılı tut, <color=#F5C75C>sarı işaret</color> aşıklara gelince bırak");
            ObjectiveHUD.Set("Sıra sende: aşıkları halkanın dışına vur",
                tip + "\n" + ProgressDetail());
        }

        /// <summary>
        /// Üst üste ıskalamada hafif yardım: isabetli güç aralığı biraz genişler (ekranda gösterilmez; sarı işaret
        /// nişan noktasında daha uzun durur), güç çubuğu yavaşlar, nişan yardımı güçlenir.
        /// Sonucu zorlamaz — maç kaybedilebilir de.
        /// </summary>
        private void ApplyAssist()
        {
            float level = Mathf.Min(_missStreak, 3) * 0.5f;
            float widen = level * 0.055f;
            _sweetMin = Mathf.Max(0.18f, 0.45f - widen);
            _sweetMax = Mathf.Min(0.94f, 0.70f + widen);
            _chargeSpeed = Mathf.Max(0.42f, 0.75f * (1f - 0.11f * level));
            _assistRadius = 0.30f + 0.12f * level;
            _assistPull = Mathf.Min(0.95f, 0.65f + 0.08f * level);
        }

        private IEnumerator MatchRoutine()
        {
            yield return null;

            ObjectiveHUD.Set("Kardeşinle aşık oyna", GameInput.Hint("Kurallar: H", "Kurallar: Menu"));
            yield return MissionBriefing.ShowAndWait(
                "AŞIK KEMİĞİ",
                "Saray bahçesindesin. Kardeşin seni aşık oynamaya çağırdı.",
                new[]
                {
                    "Ortadaki çizili halkanın içine aşıklar (küçük kemikler) dizilir.",
                    "Nişan al: yerdeki <color=#F5C75C>sarı işaret</color>, atacağın aşığın düşeceği yeri gösterir.",
                    "Fırlatma tuşunu basılı tut: alttaki GÜÇ çubuğu dolup boşalır, sarı işaret de ileri geri kayar. "
                        + "İşaret aşıkların üstüne gelince bırak.",
                    "Vurup <b>halkanın dışına çıkardığın her aşık 1 puan</b>. Kardeşinle sırayla atarsınız (her turda 3'er atış).",
                    "Aşığı halkaya at: kardeşine, çocuklara ya da Lala'ya değerse atış <b>faul</b> sayılır, puan almazsın.",
                    "<b>3 tur</b> oynanır. Sonunda puanı fazla olan kazanır; eşitse berabere biter."
                },
                GameInput.Hint(
                    "Nişan: Fare   •   Fırlat: Sol tık / Space (basılı tut, bırak)   •   Kurallar: H   •   Çıkış: Tab",
                    "Nişan: Sağ çubuk   •   Fırlat: RT / A (basılı tut, bırak)   •   Kurallar: Menu   •   Çıkış: View"));
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            _playerScore = 0;
            _siblingScore = 0;
            _tur = 0;
            _throwIndex = 1;

            _hud.ShowBanner("AŞIK KEMİĞİ", new Color(1f, 0.88f, 0.55f), 2.2f);
            yield return new WaitForSeconds(1.2f);

            // Tam 3 tur; eşitlik turu yok.
            int rounds = Mathf.Max(1, turCount);
            for (int r = 0; r < rounds; r++)
            {
                _tur = r + 1;
                _throwIndex = 1;
                RefreshScoreText();
                _hud.ShowBanner(_tur == rounds ? "SON TUR" : "TUR " + _tur, new Color(1f, 0.88f, 0.55f), 1.4f);
                yield return SpawnTargets();

                for (int s = 0; s < throwsPerTur; s++)
                {
                    _throwIndex = s + 1;
                    RefreshScoreText();

                    _hud.SetTurn("SIRA SENDE");
                    SetObjectivePlayerTurn();
                    yield return PlayerThrow();
                    if (_targets.Count == 0) break;

                    _hud.SetTurn("SIRA KARDEŞİNDE");
                    ObjectiveHUD.Set("Kardeşinin atışını izle", ProgressDetail());
                    yield return SiblingThrow();
                    if (_targets.Count == 0) break;
                }

                _hud.SetTurn("");
                ClearTargets();
                yield return new WaitForSeconds(0.5f);
            }

            MatchOutcome outcome = _playerScore > _siblingScore ? MatchOutcome.Win
                : (_playerScore == _siblingScore ? MatchOutcome.Draw : MatchOutcome.Loss);

            if (outcome == MatchOutcome.Win) yield return WinSequence();
            else if (outcome == MatchOutcome.Draw) yield return DrawSequence();
            else yield return LossSequence();

            yield return ElderArrivesRoutine();
            yield return EmperorEpilogue();
        }

        private IEnumerator SpawnTargets()
        {
            ClearTargets();
            int n = Mathf.Max(3, bonesPerTur);
            int outer = n - 1;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = _center;
                if (i > 0)
                {
                    float ang = (i - 1) * (360f / outer) + Random.Range(-10f, 10f);
                    float r = Random.Range(0.60f, 0.78f);
                    p = _center + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * r;
                }
                p.y = _groundY + 0.07f;

                Rigidbody rb = _boneFactory.CreatePhysicsBone(0.1f, false);
                rb.transform.position = p;
                rb.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * _boneFactory.RestRotation;
                _targets.Add(rb);
            }
            yield return new WaitForSeconds(1.0f);
        }

        private void ClearTargets()
        {
            for (int i = 0; i < _targets.Count; i++)
            {
                if (_targets[i] != null) Destroy(_targets[i].gameObject);
            }
            _targets.Clear();
        }

        // ------------------------------------------------------------------
        // Anlatı vuruşu
        // ------------------------------------------------------------------

        private void PrepareOutcome(string title, string detail)
        {
            _hud.SetTurn("");
            _hud.SetPowerVisible(false);
            ObjectiveHUD.Set(title, "Sen " + _playerScore + " – " + _siblingScore + " Kardeşin" + (detail != null ? "\n" + detail : ""));
        }

        /// <summary>Kenar kararmasını (vinyet) mevcut değerinden hedef alfaya yumuşakça götürür.</summary>
        private IEnumerator VignetteTo(float targetAlpha, float duration)
        {
            float from = _hud.VignetteAlpha;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                _hud.SetVignetteAlpha(Mathf.Lerp(from, targetAlpha, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration))));
                yield return null;
            }
            _hud.SetVignetteAlpha(targetAlpha);
        }

        /// <summary>Galibiyet: çocukça sevinç, sonra Lala'nın "Aferin şehzadem" sözüyle kenarlar kararır.</summary>
        private IEnumerator WinSequence()
        {
            PrepareOutcome("Kazandın!", null);

            _hud.ShowBanner("Yendim! Yendim!", new Color(1f, 0.82f, 0.35f), 3.2f);
            _sibling.SetJoy(true);
            for (int i = 0; i < _children.Count; i++) _children[i].SetJoy(true);
            _fovKick = 5f;
            StartJoyAudio();
            ShowLine("Kardeşin", "Bir daha! Bir daha!");

            yield return DialogueInput.Wait(1.8f);

            // Lala'nın sesi: kenarlar kararır, sevinç söner.
            ShowLine("Lala", "Aferin şehzadem. Böyle alt et hepsini.");
            StopJoyAudio();
            _sibling.SetJoy(false);
            _sibling.SetBow(true);
            for (int i = 0; i < _children.Count; i++) _children[i].SetJoy(false);

            yield return LineWithVignette(_hud.VignetteMax, 2.5f, 1.6f);
            HideLine();
            yield return new WaitForSeconds(0.9f);
        }

        /// <summary>Beraberlik: kardeş rövanş ister; Lala'nın soğuk "Hm."u kenarları hafifçe karartır.</summary>
        private IEnumerator DrawSequence()
        {
            PrepareOutcome("Berabere", null);

            _hud.ShowBanner("Berabere!", new Color(0.95f, 0.90f, 0.75f), 2.8f);
            _sibling.SetJoy(true);
            ShowLine("Kardeşin", "Berabere! Yarın rövanş!");
            PlaySfx("round_complete", 0.4f, 1.1f);
            yield return DialogueInput.Wait(2.2f);
            _sibling.SetJoy(false);

            _lala.FacePoint(_throwPoint);
            ShowLine("Lala", "Berabere mi? Hm.");
            for (int i = 0; i < _children.Count; i++) _children[i].FacePoint(_lala.transform.position);
            yield return LineWithVignette(_hud.VignetteMax * 0.5f, 2.0f, 1.4f);
            HideLine();
            for (int i = 0; i < _children.Count; i++) _children[i].FacePoint(_center);
            yield return new WaitForSeconds(0.8f);
        }

        /// <summary>Mağlubiyet: kardeş neşeyle takılır; Lala'nın hayal kırıklığı kenarları daha da karartır.</summary>
        private IEnumerator LossSequence()
        {
            PrepareOutcome("Kaybettin", null);

            _hud.ShowBanner("Kardeşin kazandı", new Color(0.80f, 0.86f, 1f), 3.0f);
            _sibling.SetJoy(true);
            for (int i = 0; i < _children.Count; i++) _children[i].SetJoy(true);
            StartJoyAudio();
            ShowLine("Kardeşin", "Yendim! Ağabeyimi yendim! Gördünüz mü?");
            yield return DialogueInput.Wait(2.2f);
            ShowLine("Kardeşin", "Yarın da yenerim, bak!");
            yield return DialogueInput.Wait(1.6f);

            // Lala: sevinç bir anda söner, kenarlar galibiyettekinden daha koyu kararır.
            StopJoyAudio();
            _sibling.SetJoy(false);
            _sibling.SetBow(true);
            for (int i = 0; i < _children.Count; i++)
            {
                _children[i].SetJoy(false);
                _children[i].SetBow(true);
            }
            _lala.FacePoint(_throwPoint);
            ShowLine("Lala", "Bir şehzade kardeşine yenilmez… Bunu unutma, şehzadem.");
            yield return LineWithVignette(_hud.VignetteStrong, 3.0f, 1.8f);
            HideLine();
            for (int i = 0; i < _children.Count; i++) _children[i].SetBow(false);
            yield return new WaitForSeconds(0.9f);
        }

        /// <summary>Büyük Abin kuzey kapısından gelir: İmparator gelmiştir, babası divanda bekler.</summary>
        private IEnumerator ElderArrivesRoutine()
        {
            _elder.gameObject.SetActive(true);
            _elder.FacePoint(_throwPoint);
            for (int i = 0; i < _children.Count; i++) _children[i].FacePoint(_elder.transform.position);
            _sibling.FacePoint(_elder.transform.position);
            ShowLine("Büyük Abin", "Yeter oyun. İmparator geldi; babam divanda bizi bekliyor.");
            ObjectiveHUD.Set("İmparator geldi", "Büyük Abin seni çağırıyor.");

            Vector3 startPos = _elder.transform.position;
            Vector3 toPlayer = _throwPoint - startPos;
            toPlayer.y = 0f;
            Vector3 endPos = startPos + toPlayer.normalized * Mathf.Min(3.5f, toPlayer.magnitude * 0.3f);
            // Abi yürüyüşünü her durumda tamamlar; satır yürüyüş sırasında tıkla geçilirse kalan tutma süresi atlanır.
            float walk = 0f;
            bool lineSkipped = false;
            while (walk < 2.8f)
            {
                if (!lineSkipped && walk > 0f && DialogueInput.TryConsumeAdvance()) lineSkipped = true;
                walk += Time.deltaTime;
                _elder.transform.position = Vector3.Lerp(startPos, endPos, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(walk / 2.0f)));
                yield return null;
            }

            if (!lineSkipped) yield return DialogueInput.Wait(1.0f);
        }

        // ------------------------------------------------------------------
        // Epilog: İmparator saraya gelmiştir. Büyük Abin divana döner, gün akşama döner, Lala şehzadeyi babasının
        // divanına çağırır; bahçe kapısından harem üzerinden divana geçilir. (Tüm sonuçlar için aynı.)
        // ------------------------------------------------------------------

        private IEnumerator EmperorEpilogue()
        {
            HideLine();
            _hud.SetTurn("");
            ObjectiveHUD.Set("İmparator geldi", "Babam divanda bekliyor.");

            // Büyük abi döner ve divana gider.
            if (_elder != null && _elder.gameObject.activeSelf)
            {
                StartCoroutine(WalkFigure(_elder, _elderPos, 2.6f, true));
            }
            for (int i = 0; i < _children.Count; i++) _children[i].FacePoint(_throwPoint);
            _sibling.SetBow(false);
            _sibling.FacePoint(_throwPoint);

            // Kardeşe aşık attıysan küser: arkasını döner.
            if (_siblingHits > 0)
            {
                Vector3 awayPoint = _siblingPos + (_siblingPos - _throwPoint);
                _sibling.FacePoint(awayPoint);
                ShowLine("Kardeşin", _siblingHits >= 2
                    ? "Seninle konuşmuyorum. Başım hâlâ acıyor."
                    : "Hâlâ acıyor, haberin olsun…");
                StartCoroutine(HideSubtitleLater(2.6f));
            }

            // Akşamüstü ışığı (sürekli ve yumuşak; gün saati ayarı tek yerde: SunsetRoutine).
            yield return SunsetRoutine(5.5f);

            // Lala oyuncunun yanına gelir.
            Vector3 toCenter = _center - _throwPoint;
            toCenter.y = 0f;
            toCenter = toCenter.sqrMagnitude > 0.01f ? toCenter.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, toCenter);
            Vector3 lalaStop = FlatAtGround(_throwPoint + toCenter * 1.5f + right * 0.9f);
            yield return WalkFigure(_lala, lalaStop, 2.4f, false);
            _lala.FacePoint(_throwPoint);

            ShowLine("Lala", "Şehzadem! Baban seni divana çağırıyor. İmparator gelmiş, çabuk!");
            yield return DialogueInput.Wait(2.8f);
            _sibling.FacePoint(_lala.transform.position);
            ShowLine("Kardeşin", "İmparator mu? Ben de gelebilir miyim?");
            yield return DialogueInput.Wait(2.4f);
            ShowLine("Lala", "Sen annenin yanına. Haydi çocuklar, siz de annelerinize.");
            _sibling.SetBow(true);
            for (int i = 0; i < _children.Count; i++) _children[i].SetBow(true);
            yield return DialogueInput.Wait(3.0f);

            // Oyunda birilerine aşık attıysan Lala bunu bir kez hatırlatır.
            if (_lalaHits > 0 || TotalPeopleHits >= 3)
            {
                ShowLine("Lala", "Bugünkü kemik atışlarını babana anlatmayacağım, şehzadem. Bu seferlik.");
                yield return DialogueInput.Wait(3.0f);
            }

            ObjectiveHUD.Set("Divana git — İmparator geldi", "Bahçe kapısından hareme, oradan divana.");
            HideLine();

            // Oyuncu ayağa kalkar ve bahçenin harem kapısına (MK_Exit) yürür; Lala ve çocuklar önden gider.
            yield return WalkToHaremGateRoutine();

            // Kapıda kısa kararma; bahçe kapısı yalnızca harem avlusuna açılır: harem yürüyüşü (avlu → kol A → harem
            // kapısı) → Mabeyn → divan (Chapter I: İmparator babayı sefere çağırır). Divan bitince Mabeyn → harem →
            // şehzadenin odası (DivanCall tarafı kurar).
            yield return FadeRoutine(0f, 1f, 0.9f);

            if (_leaving) yield break;
            _leaving = true;
            _walkMode = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            PlayerPrefs.SetString("divan_mode", "ch1");
            PlayerPrefs.Save();
            MiniGames.HaremWalk.HaremWalkRoute.Go(MiniGames.HaremWalk.HaremWalkRoute.Route.ToHaremEntrance,
                "DivanCall_Scene", "divan_call");
        }

        /// <summary>
        /// Epilog yürüyüşü: atış noktasından bahçenin harem kapısına (MK_Exit) birinci şahıs yürüyüş.
        /// Lala kapının yanında bekler, çocuklar kapıdan geçip gider. Takılınca Lala seslenir; 60 sn sonra kendiliğinden geçilir.
        /// </summary>
        private IEnumerator WalkToHaremGateRoutine()
        {
            Vector3 behind = _throwPoint - _center;
            behind.y = 0f;
            behind = behind.sqrMagnitude > 0.01f ? behind.normalized : Vector3.back;
            Vector3 gate = FlatAtGround(_hasLocation && _loc != null
                ? _loc.MarkerPosition("Exit", _throwPoint + behind * 7f)
                : _throwPoint + behind * 7f);
            Vector3 inward = _center - gate;
            inward.y = 0f;
            inward = inward.sqrMagnitude > 0.01f ? inward.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, inward);

            // Lala kapının iç yanında bekler; kardeş ve çocuklar kapıdan çıkıp gider.
            _sibling.SetBow(false);
            for (int i = 0; i < _children.Count; i++) _children[i].SetBow(false);
            StartCoroutine(WalkFigure(_lala, gate + inward * 1.3f + side * 1.1f, 4.2f, false));
            StartCoroutine(WalkFigure(_sibling, gate - inward * 0.6f, 4.6f, true));
            for (int i = 0; i < _children.Count; i++)
            {
                StartCoroutine(WalkFigure(_children[i], gate - inward * 0.6f + side * (0.3f * (i - 1)), 4.0f + i * 0.5f, true));
            }

            if (_heldBone != null) _heldBone.SetActive(false);
            if (_aimMarker != null) _aimMarker.SetActive(false);
            _hud.SetPowerVisible(false);
            _hud.SetTurn("");

            GameObject walkerGo = new GameObject("KB_Walker");
            _walker = walkerGo.AddComponent<FirstPersonController>();
            _walker.eyeHeight = eyeHeight + 0.15f;
            _walker.walkSpeed = 3.0f;
            _walker.sprintSpeed = 4.6f;
            _walker.jumpVelocity = FirstPersonController.StoryJumpVelocity;
            mainCamera.fieldOfView = 66f;
            _walker.Initialize(mainCamera, FlatAtGround(_throwPoint), _baseYaw + _yaw);
            _lastWalkPos = _walker.transform.position;
            _walkMode = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            ObjectiveMarker.Show(gate + Vector3.up * 2.6f);
            bool hinted = false;
            float t = 0f;
            while (!_leaving)
            {
                t += Time.deltaTime;
                Vector3 p = _walker.transform.position;
                float dx = p.x - gate.x;
                float dz = p.z - gate.z;
                if (dx * dx + dz * dz < 2.0f * 2.0f || t > 60f) break;
                if (!hinted && t > 20f)
                {
                    hinted = true;
                    StartCoroutine(GateHintLine());
                }
                yield return null;
            }
            ObjectiveMarker.Hide();
            _walker.SetInputLocked(true);
            HideLine();
        }

        /// <summary>Kapı ipucu satırı: 6 sn ekranda kalır, sol tıkla geçilir (yürüyüş bitince zaten gizlenir).</summary>
        private IEnumerator GateHintLine()
        {
            ShowLine("Lala", "Bu taraftan, şehzadem. Harem kapısı burada.");
            yield return DialogueInput.Wait(6f);
            if (_hud != null && !_leaving && _walkMode) HideLine();
        }

        private void LateUpdate()
        {
            if (_walkMode) ResolveWalkerCollision();
        }

        /// <summary>FirstPersonController duvarlarla çarpışmaz: hareketi küre süpürmesiyle duvar boyunca kaydırır.</summary>
        private void ResolveWalkerCollision()
        {
            if (_walker == null) return;
            Vector3 cur = _walker.transform.position;
            Vector3 move = cur - _lastWalkPos;
            move.y = 0f;
            if (move.sqrMagnitude < 0.0000001f)
            {
                _lastWalkPos = cur;
                return;
            }

            Vector3 pos = _lastWalkPos;
            Vector3 remaining = move;
            for (int iter = 0; iter < 3; iter++)
            {
                float len = remaining.magnitude;
                if (len < 0.0001f) break;
                Vector3 dir = remaining / len;
                Vector3 origin = new Vector3(pos.x, _groundY + WalkerProbeHeight, pos.z); // zıplarken alçak engeller aşılmasın
                RaycastHit hit;
                if (Physics.SphereCast(origin, WalkerRadius, dir, out hit, len + 0.02f, ~0, QueryTriggerInteraction.Ignore)
                    && hit.rigidbody == null)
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

            Vector3 resolved = ClampToGarden(new Vector3(pos.x, cur.y, pos.z));
            Vector3 delta = resolved - cur;
            if (delta.sqrMagnitude > 0.0000001f)
            {
                _walker.transform.position = resolved;
                if (mainCamera != null) mainCamera.transform.position += delta;
            }
            _lastWalkPos = resolved;
        }

        /// <summary>
        /// Bahçe sınırı (Blender x ±14.4, y -11.0..11.3): güney kapı boşluğundan (açık kemer) ve olası collider
        /// aralıklarından dışarı çıkılamaz; kuzey kapının önü ve kapı yaklaşma mesafesi içeride kalır.
        /// </summary>
        private Vector3 ClampToGarden(Vector3 p)
        {
            Vector3 rel = p - _passOrigin;
            float s = Mathf.Max(0.01f, _passScale);
            float x = Mathf.Clamp(Vector3.Dot(rel, _passEast) / s, -14.4f, 14.4f);
            float y = Mathf.Clamp(Vector3.Dot(rel, _passNorth) / s, -11.0f, 11.3f);
            Vector3 q = _passOrigin + _passEast * (x * s) + _passNorth * (y * s);
            q.y = p.y;
            return q;
        }

        /// <summary>
        /// İkindi sonundan altın saate tek, sürekli geçiş (StoryTimeOfDay: LateAfternoon → GoldenHour): güneş alçalır ve
        /// turunculaşır, ortam ısınır; kararmaz — asıl gün batımı divanda, İmparator gelince. Bahçedeki tüm gün saati
        /// değişimi buradadır (ayrı, ani bir karartma adımı yoktur).
        /// </summary>
        private IEnumerator SunsetRoutine(float duration)
        {
            Light sun = RenderSettings.sun;
            StoryTimeOfDay.Preset from = _tod;
            StoryTimeOfDay.Preset to = StoryTimeOfDay.Get(StoryTimeOfDay.Stage.GoldenHour);
            // Kenar kararması sonuca göre farklıdır (galibiyet / beraberlik / mağlubiyet): bulunduğu yerden hafifler, sıçramaz.
            float vig0 = _hud.VignetteAlpha;

            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                _tod = StoryTimeOfDay.Lerp(from, to, k);
                ApplyTimeOfDay(sun, _tod);
                _hud.SetVignetteAlpha(Mathf.Lerp(vig0, vig0 * 0.6f, k));
                yield return null;
            }
        }

        private IEnumerator WalkFigure(KnucklebonesNpcFigure fig, Vector3 target, float duration, bool hideAtEnd)
        {
            if (fig == null) yield break;
            Vector3 start = fig.transform.position;
            target.y = start.y;
            fig.FacePoint(target);
            float t = 0f;
            while (t < duration && fig != null)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                float bob = Mathf.Abs(Mathf.Sin(t * 9f)) * 0.04f;
                fig.transform.position = Vector3.Lerp(start, target, k) + Vector3.up * bob;
                yield return null;
            }
            if (fig == null) yield break;
            fig.transform.position = target;
            if (hideAtEnd) fig.gameObject.SetActive(false);
        }

        private IEnumerator FadeRoutine(float from, float to, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                _hud.SetFade01(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration))));
                yield return null;
            }
            _hud.SetFade01(to);
        }

        private IEnumerator CaptionRoutine(string text)
        {
            const float fadeIn = 1.2f, hold = 3.4f, fadeOut = 1.0f;
            TitleCardSkip card = new TitleCardSkip(); // sol tık ara yazının tamamını geçer (belirirken de; hızlı söner)
            float t = 0f;
            while (t < fadeIn && !card.Poll())
            {
                t += Time.deltaTime;
                _hud.SetCaption(text, t / fadeIn);
                yield return null;
            }
            float shownAlpha = Mathf.Clamp01(t / fadeIn);
            yield return card.Wait(hold);
            float outSeconds = card.Fade(fadeOut);
            t = 0f;
            while (t < outSeconds)
            {
                t += Time.deltaTime;
                _hud.SetCaption(null, shownAlpha * (1f - t / outSeconds));
                yield return null;
            }
            _hud.SetCaption(null, 0f);
        }

        private void StartJoyAudio()
        {
            _joyActive = true;
            StartCoroutine(JoyLoop());
        }

        private void StopJoyAudio()
        {
            _joyActive = false;
            if (_joyAudio != null) _joyAudio.Stop();
        }

        private IEnumerator JoyLoop()
        {
            AudioClip clip = TrainingVisualUtils.GetProceduralSfx("round_complete");
            float[] pitches = { 1.0f, 1.26f, 1.5f, 1.26f };
            int idx = 0;
            while (_joyActive && clip != null)
            {
                _joyAudio.pitch = pitches[idx % pitches.Length];
                _joyAudio.PlayOneShot(clip, 0.55f);
                idx++;
                yield return new WaitForSeconds(0.34f);
            }
        }

        // ------------------------------------------------------------------
        // Chapter II — bahçeden geçiş ("knucklebones_mode" = "ch2_pass")
        // Harem yürüyüşü (sabah) bahçe kapısında bu anahtarı bırakır. Oyun kurulmaz: sabah ışığında boş bahçe,
        // yerde eski aşık halkası ve birkaç dağınık aşık (bir kerelik iç ses), çiçeklerle uğraşan bir bahçıvan.
        // Oyuncu güney (harem) kapısından girer, bahçeyi yürüyerek geçer ve kuzeydeki abinin kapısından
        // talimhaneye çıkar: kısa kararma → "story_chain"="ch2" → Okçuluk (Talimhane'nin güney kapısından girer).
        // Anahtar yoksa Chapter I Aşık Kemiği değişmeden oynanır.
        // ------------------------------------------------------------------

        public const string PassModeKey = "knucklebones_mode";
        public const string PassModeCh2 = "ch2_pass";
        private const string StoryChainKey = "story_chain";
        private const string StoryChainCh2 = "ch2";
        private const string ArcheryDefResource = "MiniGames/Archery_Def";
        private const string ArcheryFallbackScene = "ArcheryTraining_Scene";
        private const string ArcheryFallbackId = "archery_training";

        private Vector3 _passGate;
        private Vector3 _passOrigin;
        private Vector3 _passNorth = Vector3.forward;
        private Vector3 _passEast = Vector3.right;
        private float _passScale = 1f;
        private Vector3 _passDoor;      // abinin kapısının önü (MK_NPC_BrotherElder_Enter)
        private Vector3 _passDoorLook;  // kapı kanadının ortası
        private KnucklebonesNpcFigure _gardener;

        private static bool ConsumePassFlag()
        {
            string mode = PlayerPrefs.GetString(PassModeKey, string.Empty);
            if (PlayerPrefs.HasKey(PassModeKey))
            {
                PlayerPrefs.DeleteKey(PassModeKey);
                PlayerPrefs.Save();
            }
            return mode == PassModeCh2;
        }

        /// <summary>PalaceGarden.py koordinatı (Blender metre: x doğu, y kuzey) → Unity, zemin hizasında.</summary>
        private Vector3 PB(float x, float y)
        {
            return FlatAtGround(_passOrigin + _passEast * (x * _passScale) + _passNorth * (y * _passScale));
        }

        private void StartGardenPass()
        {
            LoadWorld();
            _todStage = StoryTimeOfDay.Stage.Morning;   // Chapter II: sabah ışığı
            ConfigureLighting();
            SetupCamera();
            SetupAudio();

            _hud = new KnucklebonesHud();
            _hud.Build();
            _hud.SetControlsHint(GameInput.Hint(
                "WASD: Yürü  •  Fare: Bak  •  Shift: Koş  •  E: Etkileşim  •  Tab: Çıkış",
                "Sol çubuk: Yürü  •  Sağ çubuk: Bak  •  X: Etkileşim  •  View: Çıkış"));
            _hud.SetFade01(1f);

            BuildPassProps();
            ApplyFeltDiorama();

            // Oyuncu harem (güney) kapısının hemen içinde, kuzeye — abinin kapısına — bakarak başlar.
            Vector3 fbSpawn = _passGate + _passNorth * (1.4f * _passScale);
            Vector3 spawn = FlatAtGround(_hasLocation ? _loc.MarkerPosition("PlayerSpawn", fbSpawn) : fbSpawn);
            float yaw = Mathf.Atan2(_passNorth.x, _passNorth.z) * Mathf.Rad2Deg;

            GameObject walkerGo = new GameObject("KB_Walker");
            _walker = walkerGo.AddComponent<FirstPersonController>();
            _walker.eyeHeight = 1.6f; // altı yıl sonra: artık çocuk değil
            _walker.walkSpeed = 3.2f;
            _walker.sprintSpeed = 5.0f;
            _walker.jumpVelocity = FirstPersonController.StoryJumpVelocity;
            mainCamera.fieldOfView = 66f;
            _walker.Initialize(mainCamera, spawn, yaw);
            _lastWalkPos = _walker.transform.position;
            _walkMode = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            StartCoroutine(GardenPassRoutine());
        }

        private void ComputePassBasis()
        {
            Vector3 behind = _throwPoint - _center;
            behind.y = 0f;
            behind = behind.sqrMagnitude > 0.01f ? behind.normalized : Vector3.back;
            Vector3 fbGate = _throwPoint + behind * 7f;
            _passGate = FlatAtGround(_hasLocation ? _loc.MarkerPosition("Exit", fbGate) : fbGate);

            Vector3 n = _elderPos - _passGate;
            n.y = 0f;
            float len = n.magnitude;
            _passNorth = len > 0.5f ? n / len : -behind;
            _passScale = _hasLocation && len > 0.5f ? len / 22.6f : 1f;   // Blender: MK_Exit y=-12, BrotherElder_Enter y=10.6
            _passEast = Vector3.Cross(Vector3.up, _passNorth);
            Vector3 toCircle = _center - _passGate;
            if (Vector3.Dot(toCircle, _passEast) < 0f) _passEast = -_passEast; // halka Blender x=+8 (doğu)
            _passOrigin = _passGate + _passNorth * (12f * _passScale);

            _passDoor = FlatAtGround(_elderPos);
            Transform door = _hasLocation ? _loc.Find("Door_BrotherElder") : null;
            _passDoorLook = door != null ? door.position : _passDoor + _passNorth * (1.35f * _passScale);
            _passDoorLook.y = _groundY + 1.25f;
        }

        /// <summary>Eski oyunun izleri (halka mekânda zaten çizili) + bahçıvan + kapının önünde hafif sıcak ışık.</summary>
        private void BuildPassProps()
        {
            Transform source = _hasLocation ? _loc.Find("Knucklebone") : null;
            _boneFactory = new KnucklebonesBoneFactory(source, boneScale, transform);

            // Halkanın içinde ve kenarında unutulmuş birkaç aşık.
            Vector3[] offsets =
            {
                new Vector3(0.32f, 0f, 0.18f), new Vector3(-0.46f, 0f, -0.28f),
                new Vector3(0.12f, 0f, -0.64f), new Vector3(1.35f, 0f, 0.55f)
            };
            float[] yaws = { 20f, 115f, 250f, 65f };
            for (int i = 0; i < offsets.Length; i++)
            {
                GameObject bone = _boneFactory.CreateVisualOnly();
                bone.name = "KB_OldBone_" + i;
                bone.transform.SetParent(transform, true);
                bone.transform.position = new Vector3(_center.x + offsets[i].x, _groundY + 0.03f, _center.z + offsets[i].z);
                bone.transform.rotation = Quaternion.Euler(0f, yaws[i], 0f) * _boneFactory.RestRotation;
            }

            Color skin = new Color(0.80f, 0.60f, 0.46f);
            if (_hasLocation)
            {
                // Bahçıvan: doğudaki çiçek tarhının (Blender (7, 6)) önünde eğilmiş, çiçeklerle uğraşıyor.
                Vector3 gp = PB(7.0f, 4.6f);
                _gardener = KnucklebonesNpcFigure.Create("Bahcivan", gp, PB(7.0f, 6.0f), 1.68f,
                    new Color(0.36f, 0.40f, 0.22f), skin, new Color(0.56f, 0.46f, 0.30f), transform);
                _gardener.SetBow(true);
                Felt(_gardener, FeltCharacterId.Buyuk);   // bahçıvan → önemsiz yetişkin
            }

            // Abinin kapısı: önünde hafif, sıcak bir ışık — bahçenin öbür ucundan seçilsin.
            GameObject lightGo = new GameObject("KB_BrotherDoorGlow");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.position = _passDoorLook - _passNorth * 0.9f + Vector3.up * 0.9f;
            Light glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.82f, 0.55f, 1f);
            glow.range = 4.5f;
            glow.intensity = 1.6f;
            glow.shadows = LightShadows.None;
        }

        private IEnumerator GardenPassRoutine()
        {
            yield return null;
            ObjectiveHUD.Set("Talimhaneye git", "Abinin kapısından geç — bahçenin kuzey ucunda.");
            yield return FadeRoutine(1f, 0f, 0.9f);
            ObjectiveMarker.Show(_passDoorLook + Vector3.up * 1.4f);

            bool memoryShown = false;
            bool hinted = false;
            float t = 0f;
            while (!_leaving)
            {
                t += Time.deltaTime;
                Vector3 p = _walker.transform.position;

                // Eski aşık halkası: yanına gelince ya da uzaktan ona bakınca bir kerelik iç ses.
                if (!memoryShown)
                {
                    Vector3 toC = _center - p;
                    toC.y = 0f;
                    float d = toC.magnitude;
                    Vector3 look = mainCamera.transform.forward;
                    look.y = 0f;
                    bool looking = d > 0.1f && d < 11f && t > 2.5f && look.sqrMagnitude > 0.001f
                                   && Vector3.Dot(look.normalized, toC / d) > 0.94f;
                    if (d < 4.5f || looking)
                    {
                        memoryShown = true;
                        StartCoroutine(CaptionRoutine("Burada en son… altı yıl önce oynamıştık."));
                    }
                }

                // Uzun süre takılırsa bahçıvan yolu gösterir.
                if (!hinted && t > 40f)
                {
                    hinted = true;
                    if (_gardener != null)
                    {
                        _gardener.SetBow(false);
                        _gardener.FacePoint(p);
                    }
                    ShowLine("Bahçıvan", "Ağabeyiniz talimhaneye geçti, şehzadem. Kuzeydeki kapıdan.");
                    StartCoroutine(HideSubtitleLater(4.2f));
                }

                bool near = FlatDistance(p, _passDoor) < 2.2f * Mathf.Max(0.5f, _passScale);
                _hud.SetPrompt(near ? GameInput.Hint("[E] Kapıdan geç", "[X] Kapıdan geç") : null);
                if (near && GameInput.InteractPressed) break;
                yield return null;
            }
            if (_leaving) yield break;

            _hud.SetPrompt(null);
            ObjectiveMarker.Hide();
            HideLine();
            _walker.SetInputLocked(true);
            ObjectiveHUD.Set("Talimhaneye geçiyorsun", "");
            if (_sfx != null)
            {
                _sfx.pitch = 1f;
                AudioClip creak = MiniGames.HaremWalk.HaremWalkAudio.DoorCreak;
                if (creak != null) _sfx.PlayOneShot(creak, 0.85f);
            }

            // Kapıya bir adım; ekran kısa sürede kararır. (Kilitliyken FirstPersonController kamerayı sürmez.)
            Transform cam = mainCamera.transform;
            Vector3 from = cam.position;
            Quaternion fromRot = cam.rotation;
            Vector3 to = Vector3.Lerp(from, new Vector3(_passDoorLook.x, from.y, _passDoorLook.z), 0.5f);
            Vector3 lookDir = new Vector3(_passDoorLook.x, from.y - 0.1f, _passDoorLook.z) - to;
            Quaternion toRot = lookDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(lookDir.normalized, Vector3.up) : fromRot;
            float k = 0f;
            bool fading = false;
            while (k < 1.2f)
            {
                k += Time.deltaTime;
                float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 1.2f));
                cam.position = Vector3.Lerp(from, to, s);
                cam.rotation = Quaternion.Slerp(fromRot, toRot, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.6f)));
                if (!fading && k > 0.35f)
                {
                    fading = true;
                    StartCoroutine(FadeRoutine(0f, 1f, 0.8f));
                }
                yield return null;
            }
            yield return new WaitForSeconds(0.25f);
            EnterArcheryFromGarden();
        }

        /// <summary>Okçuluk (Elif) hikâyeden açıldığını bilsin: Talimhane'nin güney kapısından girilir, bitince Kılıç'a geçilir.</summary>
        private void EnterArcheryFromGarden()
        {
            if (_leaving) return;
            _leaving = true;
            _walkMode = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            string scene = ArcheryFallbackScene;
            string id = ArcheryFallbackId;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(ArcheryDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                id = def.miniGameId;
            }
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                // Hikâye hub'a düşmez; yalnızca hata yazılır ve yine de Okçuluk açılmaya çalışılır.
                Debug.LogError("[Knucklebones] Bahçe geçişi: " + scene + " Build Settings'te yok — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }
            PlayerPrefs.SetString(StoryChainKey, StoryChainCh2);
            PlayerPrefs.Save();
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
        }

        private IEnumerator HideSubtitleLater(float seconds)
        {
            yield return DialogueInput.Wait(seconds);
            if (_hud != null) HideLine();
        }

        /// <summary>
        /// Bir satırın ekranda kalma süresi (<paramref name="total"/>); <paramref name="at"/> saniyede <paramref name="mid"/>
        /// çalışır. Tek sol tık satırın tamamını geçer; ara olay yine de (hemen) çalışır.
        /// </summary>
        private IEnumerator LineWaitWithMid(float total, float at, System.Action mid)
        {
            DialogueInput.MarkLineActive();
            yield return null;
            float t = 0f;
            bool fired = false;
            while (t < total)
            {
                if (DialogueInput.TryConsumeAdvance()) break;
                t += Time.deltaTime;
                if (!fired && t >= at)
                {
                    fired = true;
                    mid();
                }
                yield return null;
            }
            if (!fired) mid();
        }

        /// <summary>Satır ekrandayken kenar kararması: kararma arkada sürer, satır tıkla geçilebilir.</summary>
        private IEnumerator LineWithVignette(float targetAlpha, float vignetteDuration, float hold)
        {
            StartCoroutine(VignetteTo(targetAlpha, vignetteDuration));
            yield return DialogueInput.Wait(vignetteDuration + hold);
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------

        private void PlaySfx(string key, float volume, float pitch)
        {
            AudioClip clip = TrainingVisualUtils.GetProceduralSfx(key);
            if (clip == null || _sfx == null) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(clip, volume);
        }

        private IEnumerator PlayLater(string key, float delay, float volume, float pitch)
        {
            yield return new WaitForSeconds(delay);
            PlaySfx(key, volume, pitch);
        }

        private void LeaveGame()
        {
            if (_leaving) return;
            _leaving = true;
            MiniGameSession.ReturnToHub();
        }
    }
}
