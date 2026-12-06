using System.Collections;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MiniGames.NightmareEscape
{
    public enum NightmareAct
    {
        Act1_CorridorEscape,
        Act2A_GrabSword,
        Act2B_SwordConfrontation,
        Act3_MorningRoom,
        Act4_WindowReflection
    }

    /// <summary>
    /// Kabustan Kaçış (Elif'in rüya oyunu) — Yalın'ın kâbuslarıyla aynı sunum diliyle:
    ///  1) Canavar Sultan üç kanatlı saray koridorunda kovalar (atla / eğil / sıyrıl / kapı aç). Kovalamaca geri bildirimi:
    ///     yaratığın 3B soluğu ve ağır adımları, oyuncunun nefesi ve kalbi, yakınlıkla koyulaşan vinyet, tavandan dökülen
    ///     toz, sönecek gibi titreyen kandiller, sarsılan yan kapılar, yaratık geçerken çarpan kapılar.
    ///     Yakalanınca son kapının önünde yeniden başlanır; her yakalanışta kâbus hafifler (yaratık yavaşlar, geç kalkar).
    ///  2) Taht salonu (Divan odasının kâbus hali): kubbe ışığındaki kaideden ilk abinin kılıcını al; canavarın atılışını
    ///     doğru anda üç kez karşıla. Iskaladıkça hamle yavaşlar, karşılama anı genişler; üç ıskadan sonra kılıç kendiliğinden kalkar.
    ///  3) Sıcak beyaz bir kararmayla Şehzadenin odasında sabaha uyanış; pencereden şehre bakış; sonuç paneli yerine sakin ara yazı.
    /// Girdi yalnızca <see cref="GameInput"/> üzerinden (eğilme için GameInput'ta eylem olmadığından Ctrl / C ayrıca okunur).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class NightmareEscapeManager : MonoBehaviour
    {
        private const string SpeakerThought = "<color=#B9C8FF><i>Şehzade (içinden)</i></color>\n";
        private const string SpeakerMonster = "<color=#E89A8A><b>Canavar Sultan</b></color>\n";

        private const float StandingEyeHeight = 1.66f;
        private const float CrouchedEyeHeight = 0.90f;
        private const float PlayerRadius = 0.3f;
        private const float PlayerProbeHeight = 0.9f;

        private static readonly Color FogColor = new Color(0.035f, 0.02f, 0.05f, 1f);
        private static readonly Color WakeWhite = new Color(1f, 0.96f, 0.88f, 1f);

        [Header("Kabus Kaçış Ayarları")]
        public float monsterBaseSpeed = 5.4f;
        public float monsterCatchDist = 1.75f;
        public int swordStrikesRequired = 3;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public NightmareEscapeEnvironment environment;
        public Camera mainCamera;

        private FirstPersonController _fpsPlayer;
        private bool _fpsLocked;
        private NightmareEscapeHud _hud;
        private AudioSource _sfxSource;
        private AudioSource _heartbeatSource;
        private AudioSource _breathSource;
        private AudioSource _droneSource;
        private AudioSource _ambienceSource;
        private Volume _volume;
        private Light _sun;

        // Durum
        private NightmareAct _act = NightmareAct.Act1_CorridorEscape;
        private bool _isTransitioning = true;
        private bool _ended;
        private Vector3 _checkpointPos;
        private float _checkpointYaw;
        private Vector3 _checkpointMonsterPos;
        private int _checkpointMonsterWp;
        private Vector3 _checkpointBack = Vector3.back;
        private Vector3 _lastPlayerPos;
        private bool _controlsPad;
        private bool _controlsSet;

        // Kovalamaca
        private Vector3 _monsterPos;
        private int _monsterWpIndex;
        private float _monsterHold;
        private float _stumbleTimer;
        private float _heartbeatTimer;
        private float _breathTimer;
        private float _exertion;
        private float _monsterStepTimer;
        private float _roarCooldown = 6f;
        private float _shake;
        private int _doorsOpened;
        private bool _announcedCorner1;
        private bool _announcedCorner2;
        private int _catches;

        // Her yakalanışta kâbus hafifler
        private const int MaxAssist = 3;
        private static readonly float[] MonsterSpeedMul = { 1f, 0.9f, 0.8f, 0.7f };
        private static readonly float[] StumbleMul = { 1f, 0.8f, 0.6f, 0.45f };
        private static readonly float[] RespawnHold = { 1.2f, 2.0f, 2.8f, 3.6f };
        private int Assist => Mathf.Clamp(_catches, 0, MaxAssist);

        // Taht salonu
        private enum LungePhase { Idle, Windup, Lunge, Recover }
        private LungePhase _phase = LungePhase.Idle;
        private float _phaseTimer;
        private float _lungeProgress;
        private int _strikesLanded;
        private int _misses;
        private bool _autoParry;
        private float _whiffLock;
        private Vector3 _recoverFrom;
        private Quaternion _camLook = Quaternion.identity;

        // Sabah
        private float _birdTimer = 3f;

        // ==================================================================
        // Kurulum
        // ==================================================================

        private void Start()
        {
            BuildEnvironmentIfNeeded();
            SetupCameraAndPlayer();
            SetupAudio();

            _hud = new NightmareEscapeHud();
            _hud.Build();
            _hud.SetFadeImmediate(Color.black, 1f);
            RefreshControls(true);

            MissionBriefing.Show(
                "KABUSTAN KAÇIŞ",
                "Babamız sultan bir canavar suretinde kıvrımlı saray koridorlarında peşimizde. Köşeleri dönüp engelleri aşarak taht salonuna ulaş, ilk abinin kılıcıyla ona karşı koy.",
                new[]
                {
                    "Koridorlarda [WASD] ile yürü, [Shift] ile koş; devrilmiş sütunların ve zemin yarıklarının üstünden [Space] ile atla.",
                    "Alçak kirişlerin altından [Ctrl] / [C] (ya da sağ tık) basılı tutarak eğilip geç; devrilmiş eşyaların açık tarafından sıyrıl, sallanan avizeyi kolla.",
                    "Kapalı kapılara yaklaşınca [E] ile aç. Yakalanırsan son kapının önünden yeniden koşarsın; her seferinde kâbus biraz hafifler.",
                    "Taht salonunda kubbenin altındaki kaideden ilk abinin kılıcını [E] ile al. Canavar üstüne atılırken alttaki baklava parladığı an [Sol Tık] / [Space] ile 3 kez karşı koy.",
                    "Sabah uyandığında pencereye gidip [E] ile şehre bak."
                },
                "Klavye: WASD • Shift koş • Space atla • Ctrl/C eğil • E etkileşim • Sol tık/Space kılıç • H kart • Tab çıkış\n"
                + "Oyun kolu: Sol çubuk • B/L3 koş • A atla • LT eğil • X etkileşim • RT/A kılıç • Menu kart • View çıkış");

            ApplyNightmareAtmosphere();
            ResetChaseState();
            StartCoroutine(IntroRoutine());
        }

        public void BuildEnvironmentIfNeeded()
        {
            if (environment == null) environment = FindAnyObjectByType<NightmareEscapeEnvironment>();
            if (environment == null)
            {
                GameObject go = new GameObject("NightmareEscapeEnvironment");
                go.transform.SetParent(transform, false);
                environment = go.AddComponent<NightmareEscapeEnvironment>();
            }
            environment.BuildIfNeeded();
        }

        private void SetupCameraAndPlayer()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            mainCamera.fieldOfView = 68f;
            mainCamera.nearClipPlane = 0.05f;

            GameObject playerGo = new GameObject("FPS_NightmarePlayer");
            _fpsPlayer = playerGo.AddComponent<FirstPersonController>();
            _fpsPlayer.walkSpeed = 6.4f;
            _fpsPlayer.sprintSpeed = 9.4f;
            _fpsPlayer.jumpVelocity = 8.4f;
            _fpsPlayer.eyeHeight = StandingEyeHeight;
            _fpsPlayer.worldBoundaryRadius = 500f;
            _fpsPlayer.Initialize(mainCamera, NightmareEscapeEnvironment.CorridorSpawn, 0f);
            LockPlayer(true);
        }

        private void SetupAudio()
        {
            _sfxSource = Make2D(false, 1f);
            _heartbeatSource = Make2D(false, 1f);
            _breathSource = Make2D(false, 0.9f);
            _droneSource = Make2D(true, 0f);
            _droneSource.clip = NightmareEscapeAudio.GetClip("drone");
            if (_droneSource.clip != null) _droneSource.Play();
            _ambienceSource = Make2D(true, 0f);
            _ambienceSource.clip = NightmareEscapeAudio.GetClip("room_tone");
        }

        private AudioSource Make2D(bool loop, float volume)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.loop = loop;
            s.volume = volume;
            return s;
        }

        private void LockPlayer(bool locked)
        {
            _fpsLocked = locked;
            if (_fpsPlayer == null) return;
            _fpsPlayer.SetInputLocked(locked);
            if (!locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // ==================================================================
        // Atmosfer
        // ==================================================================

        private Light FindSun()
        {
            if (_sun != null) return _sun;
            Light[] lights = FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type != LightType.Directional) continue;
                if (_sun == null) _sun = lights[i];
                else lights[i].enabled = false;
            }
            if (_sun == null)
            {
                _sun = new GameObject("NE_Sun").AddComponent<Light>();
                _sun.type = LightType.Directional;
            }
            return _sun;
        }

        /// <summary>Kâbus: mor-lacivert karanlık, kısa doğrusal sis, çok sönük soğuk ay, Nightmare post-process.</summary>
        private void ApplyNightmareAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 2f;
            RenderSettings.fogEndDistance = 24f;
            LocationAtmosphere.SetAmbient(new Color(0.05f, 0.042f, 0.08f), 1.4f, 0.35f);
            RenderSettings.reflectionIntensity = 0.12f;

            Light sun = FindSun();
            sun.enabled = true;
            sun.color = new Color(0.42f, 0.46f, 0.8f);
            sun.intensity = 0.05f;
            sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(62f, 140f, 0f);
            RenderSettings.sun = sun;

            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = FogColor;
            mainCamera.farClipPlane = 70f;
            if (_volume != null) Destroy(_volume.gameObject);
            _volume = LocationAtmosphere.ApplyPostFx(mainCamera, LocationAtmosphere.PostFx.Nightmare);
            if (environment != null) environment.ApplyFeltAtmosphere(false, _volume);
        }

        /// <summary>Sabah: hikâyenin erken sabah ışığı (StoryTimeOfDay), sis yok, pencereden güneş.</summary>
        private void ApplyMorningAtmosphere()
        {
            StoryTimeOfDay.Preset p = StoryTimeOfDay.Get(StoryTimeOfDay.Stage.EarlyMorning);
            if (_volume != null) Destroy(_volume.gameObject);
            _volume = StoryTimeOfDay.ApplyPostFx(mainCamera, p);
            Light sun = FindSun();
            StoryTimeOfDay.ApplyInterior(p, 0.8f, sun, environment.MorningInward);
            RenderSettings.fog = false;
            RenderSettings.reflectionIntensity = 0.45f;
            mainCamera.farClipPlane = 400f;
            if (RenderSettings.skybox != null)
            {
                mainCamera.clearFlags = CameraClearFlags.Skybox;
            }
            else
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = p.SkyColor;
            }
            if (environment != null) environment.ApplyFeltAtmosphere(true, _volume);
        }

        // ==================================================================
        // Akış
        // ==================================================================

        /// <summary>Kâbusu baştan başlatır (sahneyi yeniden yükler; her şey temiz kurulur).</summary>
        public void StartNewGame()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void ResetChaseState()
        {
            environment.ResetDoorsAndSword();
            _doorsOpened = 0;
            _stumbleTimer = 0f;
            _strikesLanded = 0;
            _misses = 0;
            _autoParry = false;
            _shake = 0f;
            _announcedCorner1 = false;
            _announcedCorner2 = false;

            _act = NightmareAct.Act1_CorridorEscape;
            _checkpointPos = NightmareEscapeEnvironment.CorridorSpawn;
            _checkpointYaw = 0f;
            _checkpointMonsterPos = new Vector3(0f, 0f, -9.0f);
            _checkpointMonsterWp = 0;
            _checkpointBack = Vector3.back;

            _monsterPos = _checkpointMonsterPos;
            _monsterWpIndex = 0;
            environment.MonsterTransform.position = _monsterPos;
            environment.MonsterTransform.rotation = Quaternion.LookRotation(Vector3.forward);

            _fpsPlayer.eyeHeight = StandingEyeHeight;
            _fpsPlayer.Initialize(mainCamera, NightmareEscapeEnvironment.CorridorSpawn, 0f);
            _lastPlayerPos = NightmareEscapeEnvironment.CorridorSpawn;
        }

        private IEnumerator IntroRoutine()
        {
            _isTransitioning = true;
            _monsterHold = 99f;
            yield return new WaitForSeconds(0.5f);
            environment.Monster.VoiceSource.PlayOneShot(NightmareEscapeAudio.GetClip("monster_roar"), 0.9f);
            _hud.FadeTo(Color.black, 0f, 2.4f);
            yield return new WaitForSeconds(1.2f);

            LockPlayer(false);
            ObjectiveHUD.Set("Taht salonuna ulaş", CorridorDetail());
            ShowSubtitle(SpeakerThought + "Babamın sesi sarayda yankılanıyor... Ama bu artık o değil. Kanatları aşıp taht salonuna yetişmeliyim!", 4.4f);
            _monsterHold = 1.6f;
            _isTransitioning = false;
        }

        private string CorridorDetail()
        {
            return GameInput.Hint("Atla [Space] • Eğil [Ctrl/C] • Kapıları aç [E] — yakalanma",
                "Atla [A] • Eğil [LT] • Kapıları aç [X] — yakalanma");
        }

        private static string Tip(string keyboard, string gamepad)
        {
            return "\n<size=78%><color=#CFC4B2>" + GameInput.Hint(keyboard, gamepad) + "</color></size>";
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_hud != null) _hud.Tick(dt);
            if (MissionBriefing.BlocksInput) return;

            RefreshControls(false);

            if (GameInput.ExitPressed)
            {
                MiniGameSession.ReturnToHub();
                return;
            }

            if (_ended)
            {
                if (GameInput.InteractPressed) MiniGameSession.ReturnToHub();
                else if (GameInput.RetryPressed) StartNewGame();
                return;
            }

            if (_isTransitioning) return;

            switch (_act)
            {
                case NightmareAct.Act1_CorridorEscape:
                    UpdateAct1Corridor(dt);
                    break;
                case NightmareAct.Act2A_GrabSword:
                    UpdateAct2AGrabSword(dt);
                    break;
                case NightmareAct.Act2B_SwordConfrontation:
                    UpdateAct2BConfrontation(dt);
                    break;
                case NightmareAct.Act3_MorningRoom:
                    UpdateAct3MorningRoom(dt);
                    break;
            }
        }

        private void LateUpdate()
        {
            _shake = Mathf.MoveTowards(_shake, 0f, Time.deltaTime * 1.6f);
            bool cameraOwnedByFps = !_fpsLocked;
            bool cameraOwnedByUs = _act == NightmareAct.Act2B_SwordConfrontation && !_isTransitioning;
            if (_shake > 0.001f && mainCamera != null && (cameraOwnedByFps || cameraOwnedByUs))
            {
                Vector3 o = new Vector3(Random.value - 0.5f, Random.value - 0.5f, 0f) * (_shake * 0.12f);
                mainCamera.transform.position += mainCamera.transform.rotation * o;
            }
        }

        private void RefreshControls(bool force)
        {
            bool pad = GameInput.UsingGamepad;
            if (!force && _controlsSet && pad == _controlsPad) return;
            _controlsPad = pad;
            _controlsSet = true;
            string text;
            switch (_act)
            {
                case NightmareAct.Act2B_SwordConfrontation:
                    text = pad ? "RT / A: Kılıçla karşı koy  •  View: Rüya Alemi" : "Sol Tık / Space: Kılıçla karşı koy  •  Tab: Rüya Alemi";
                    break;
                case NightmareAct.Act3_MorningRoom:
                case NightmareAct.Act4_WindowReflection:
                    text = pad ? "Sol çubuk: Yürü  •  X: Pencere  •  View: Rüya Alemi" : "WASD: Yürü  •  E: Pencere  •  Tab: Rüya Alemi";
                    break;
                default:
                    text = pad
                        ? "Sol çubuk: Yürü  •  B / L3: Koş  •  A: Atla  •  LT: Eğil  •  X: Etkileşim  •  Menu: Nasıl oynanır  •  View: Rüya Alemi"
                        : "WASD: Yürü  •  Shift: Koş  •  Space: Atla  •  Ctrl / C: Eğil  •  E: Etkileşim  •  H: Nasıl oynanır  •  Tab: Rüya Alemi";
                    break;
            }
            _hud.SetControls(text);
            if (!_isTransitioning && _act == NightmareAct.Act1_CorridorEscape && !_ended) ObjectiveHUD.SetDetail(CorridorDetail());
        }

        /// <summary>GameInput'ta eğilme eylemi yok: ikincil eylem (sağ tık / LT) ya da klavyede Ctrl / C.</summary>
        private static bool CrouchHeld()
        {
            if (GameInput.SecondaryHeld) return true;
            Keyboard kb = Keyboard.current;
            return kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.cKey.isPressed);
        }

        // ==================================================================
        // 1. Perde: Koridor kovalamacası
        // ==================================================================

        private void UpdateAct1Corridor(float dt)
        {
            bool crouchHeld = CrouchHeld();
            float targetEye = crouchHeld ? CrouchedEyeHeight : StandingEyeHeight;
            _fpsPlayer.eyeHeight = Mathf.MoveTowards(_fpsPlayer.eyeHeight, targetEye, 7.5f * dt);

            if (_stumbleTimer > 0f)
            {
                _stumbleTimer = Mathf.Max(0f, _stumbleTimer - dt);
                _fpsPlayer.walkSpeed = 3.2f;
                _fpsPlayer.sprintSpeed = 4.6f;
            }
            else if (crouchHeld)
            {
                _fpsPlayer.walkSpeed = 4.6f;
                _fpsPlayer.sprintSpeed = 6.2f;
            }
            else
            {
                _fpsPlayer.walkSpeed = 6.4f;
                _fpsPlayer.sprintSpeed = 9.4f;
            }

            Vector3 p = ClampToAreas(_fpsPlayer.transform.position);

            // Kapılar: kapalıyken geçit yok; yakınındaysan [E]
            CorridorDoor nearestClosedDoor = null;
            int nearestDoorIndex = -1;
            for (int i = 0; i < environment.Doors.Count; i++)
            {
                CorridorDoor d = environment.Doors[i];
                if (d.IsOpen) continue;

                Vector3 rel = p - d.Position;
                float along = Vector3.Dot(rel, d.AxisForward);
                Vector3 right = new Vector3(d.AxisForward.z, 0f, -d.AxisForward.x);
                float lateral = Vector3.Dot(rel, right);

                if (Mathf.Abs(lateral) < 4.2f && along > -0.85f && along < 0.85f)
                {
                    Vector3 pushed = d.Position - d.AxisForward * 0.85f + right * lateral;
                    p.x = pushed.x;
                    p.z = pushed.z;
                }
                if (Mathf.Abs(lateral) < 4.0f && Mathf.Abs(along) < 3.4f)
                {
                    nearestClosedDoor = d;
                    nearestDoorIndex = i;
                }
            }

            UpdateObstacles(dt, ref p);

            p = ClampToAreas(p);
            _fpsPlayer.transform.position = p;

            if (nearestClosedDoor != null)
            {
                SetCenterPrompt(GameInput.Hint("[E]  Kapıyı aç", "[X]  Kapıyı aç"));
                if (GameInput.InteractPressed) OpenDoor(nearestClosedDoor, nearestDoorIndex);
            }
            else
            {
                SetCenterPrompt(null);
            }

            UpdateMonsterCorridorChase(dt, p);
            float routeGap = ComputeMonsterRouteGap(p);
            float directDist = FlatDistance(_monsterPos, p);
            UpdateChaseFeedback(dt, routeGap, directDist, p);

            if (directDist <= monsterCatchDist && _monsterHold <= 0f)
            {
                StartCoroutine(CaughtRoutine());
                return;
            }

            // Taht salonuna ulaştı
            Vector3 inside = environment.ThroneB(0f, 1.0f);
            if (Vector3.Dot(p - inside, environment.ThroneForward) >= 0f && Mathf.Abs(p.x - inside.x) < 7.5f && p.z > 70f)
            {
                EnterAct2AGrabSword();
            }
        }

        private void UpdateObstacles(float dt, ref Vector3 p)
        {
            float stumbleK = StumbleMul[Assist];
            for (int i = 0; i < environment.Obstacles.Count; i++)
            {
                CorridorObstacle o = environment.Obstacles[i];
                if (o.Cooldown > 0f) o.Cooldown = Mathf.Max(0f, o.Cooldown - dt);

                if (o.Kind == PalaceObstacleKind.SwingingHazard && o.AnimatedTransform != null)
                {
                    Vector3 bobWorld = o.AnimatedTransform.TransformPoint(new Vector3(0f, -4.35f, 0f));
                    float distXZ = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(bobWorld.x, bobWorld.z));
                    if (distXZ < 1.15f && _fpsPlayer.eyeHeight > 1.08f && o.Cooldown <= 0f)
                    {
                        o.Cooldown = 1.25f;
                        Stumble(0.65f * stumbleK, 0.88f);
                        ShowSubtitle(SpeakerThought + "Sallanan avizeye çarptım!" +
                                     Tip("Zamanını kolla ya da [Ctrl / C] ile eğil", "Zamanını kolla ya da [LT] ile eğil"), 2.2f);
                    }
                    continue;
                }

                Vector3 rel = p - o.Position;
                float along = Vector3.Dot(rel, o.Forward);
                float lateral = Vector3.Dot(rel, o.Right);

                if (o.Kind == PalaceObstacleKind.SideBlock)
                {
                    if (Mathf.Abs(along) < o.HalfDepth + 0.35f && Mathf.Abs(lateral) < o.HalfWidth + 0.25f)
                    {
                        float pushSign = lateral >= 0f ? 1f : -1f;
                        Vector3 pushed = o.Position + o.Forward * along + o.Right * (pushSign * (o.HalfWidth + 0.30f));
                        p.x = pushed.x;
                        p.z = pushed.z;

                        if (o.Cooldown <= 0f)
                        {
                            o.Cooldown = 1.0f;
                            Stumble(0.38f * stumbleK, 0.72f);
                            ShowSubtitle(SpeakerThought + "Devrilmiş eşyaya çarptım… açık taraftan sıyrılmalıyım.", 1.9f);
                        }
                    }
                }
                else if (o.Kind == PalaceObstacleKind.JumpOver)
                {
                    if (o.Cooldown <= 0f && Mathf.Abs(along) < o.HalfDepth + 0.28f && Mathf.Abs(lateral) < o.HalfWidth && p.y < o.RequiredJumpHeight)
                    {
                        o.Cooldown = 1.2f;
                        Stumble(0.65f * stumbleK, 0.85f);
                        ShowSubtitle(SpeakerThought + "Engele takıldım!" + Tip("[Space] ile üstünden atla", "[A] ile üstünden atla"), 2.0f);
                    }
                }
                else if (o.Kind == PalaceObstacleKind.DuckUnder)
                {
                    if (o.Cooldown <= 0f && Mathf.Abs(along) < o.HalfDepth + 0.28f && Mathf.Abs(lateral) < o.HalfWidth && _fpsPlayer.eyeHeight > o.MaxDuckEyeHeight)
                    {
                        o.Cooldown = 1.2f;
                        Stumble(0.65f * stumbleK, 0.85f);
                        ShowSubtitle(SpeakerThought + "Kirişe çarptım!" +
                                     Tip("[Ctrl / C] basılı tutup eğilerek altından geç", "[LT] basılı tutup eğilerek altından geç"), 2.2f);
                    }
                }
            }
        }

        private void Stumble(float seconds, float volume)
        {
            _stumbleTimer = Mathf.Max(_stumbleTimer, seconds);
            PlaySfx("stumble", volume);
            _shake = Mathf.Max(_shake, 0.35f);
            _hud.Hurt(0.25f);
        }

        private void OpenDoor(CorridorDoor door, int index)
        {
            door.IsOpen = true;
            _doorsOpened++;
            if (door.Source != null) door.Source.PlayOneShot(NightmareEscapeAudio.GetClip("door_open"), 0.95f);
            else PlaySfx("door_open", 0.85f);

            if (index == 0)
            {
                _checkpointPos = new Vector3(0f, 0f, 36f);
                _checkpointYaw = 90f;
                _checkpointMonsterPos = new Vector3(0f, 0f, 23f);
                _checkpointMonsterWp = 0;
                _checkpointBack = Vector3.back;
                if (!_announcedCorner1)
                {
                    _announcedCorner1 = true;
                    ShowSubtitle(SpeakerThought + "Sağa dön! Doğu galerisinden taht salonu kanadına geçmeliyim!", 2.8f);
                }
            }
            else if (index == 1)
            {
                _checkpointPos = new Vector3(38f, 0f, 36f);
                _checkpointYaw = 0f;
                _checkpointMonsterPos = new Vector3(25f, 0f, 36f);
                _checkpointMonsterWp = 1;
                _checkpointBack = Vector3.left;
                if (!_announcedCorner2)
                {
                    _announcedCorner2 = true;
                    ShowSubtitle(SpeakerThought + "Sola dön! Taht salonu bu koridorun sonunda!", 2.8f);
                }
            }
            else
            {
                _checkpointPos = environment.ThroneB(0f, 1.6f);
                _checkpointYaw = 0f;
                _checkpointMonsterPos = new Vector3(38f, 0f, 72f);
                _checkpointMonsterWp = 2;
                _checkpointBack = Vector3.back;
            }
        }

        private IEnumerator CaughtRoutine()
        {
            _isTransitioning = true;
            SetCenterPrompt(null);
            environment.Monster.Reach = 1f;
            _hud.Hurt(1f);
            _shake = 0.8f;
            environment.Monster.VoiceSource.PlayOneShot(NightmareEscapeAudio.GetClip("monster_roar"), 1f);
            ShowSubtitle(SpeakerMonster + "“Kaçamazsın!”", 1.8f);
            yield return new WaitForSeconds(0.35f);
            _hud.FadeTo(Color.black, 1f, 0.35f);
            yield return new WaitForSeconds(0.45f);

            LockPlayer(true);
            _catches++;
            _stumbleTimer = 0f;
            for (int i = 0; i < environment.Obstacles.Count; i++) environment.Obstacles[i].Cooldown = 0f;

            _fpsPlayer.eyeHeight = StandingEyeHeight;
            _fpsPlayer.Initialize(mainCamera, _checkpointPos, _checkpointYaw);
            _lastPlayerPos = _checkpointPos;
            // Kâbus hafifler: yaratık biraz daha geriden ve daha geç kalkar
            Vector3 back = _checkpointMonsterWp == 0 && _doorsOpened == 0 ? Vector3.zero : _checkpointBack * (3f * Assist);
            _monsterPos = _checkpointMonsterPos + back;
            _monsterWpIndex = _checkpointMonsterWp;
            environment.MonsterTransform.position = _monsterPos;
            environment.Monster.Reach = 0f;
            _monsterHold = RespawnHold[Assist];

            yield return new WaitForSeconds(0.3f);
            _hud.FadeTo(Color.black, 0f, 0.9f);
            LockPlayer(false);

            string line = _catches == 1
                ? "Son kapıdan yeniden fırladım… Nefesini ensemde duyuyorum."
                : (_catches == 2 ? "Daha hızlı. Arkama bakmadan." : "Ayak sesleri ağırlaşıyor… O da yoruluyor sanki.");
            ShowSubtitle(SpeakerThought + line, 3f);
            _isTransitioning = false;
        }

        private void UpdateMonsterCorridorChase(float dt, Vector3 playerPos)
        {
            NightmareEscapeSultan m = environment.Monster;
            m.LookTarget = mainCamera.transform.position;

            if (_monsterHold > 0f)
            {
                _monsterHold -= dt;
                m.Speed = 0f;
                m.Reach = 0f;
                FaceMonster(playerPos - _monsterPos, dt);
                return;
            }

            int playerSeg = GetWingSegmentIndex(playerPos);
            Vector3 target;
            if (_monsterWpIndex < playerSeg && environment.MonsterRouteWaypoints != null && _monsterWpIndex < environment.MonsterRouteWaypoints.Length)
            {
                target = environment.MonsterRouteWaypoints[_monsterWpIndex];
                if (FlatDistance(_monsterPos, target) < 1.2f) _monsterWpIndex++;
            }
            else
            {
                target = new Vector3(playerPos.x, 0f, playerPos.z);
            }

            float gap = ComputeMonsterRouteGap(playerPos);
            float speed = (monsterBaseSpeed + (gap > 18f ? 3.8f : (gap > 11f ? 1.5f : 0f))) * MonsterSpeedMul[Assist];

            Vector3 dir = target - _monsterPos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                Vector3 norm = dir.normalized;
                _monsterPos += norm * (speed * dt);
                FaceMonster(norm, dt);
            }
            environment.MonsterTransform.position = _monsterPos;
            m.Speed = speed;
            float d = FlatDistance(_monsterPos, playerPos);
            m.Reach = Mathf.InverseLerp(5.5f, 2f, d);
        }

        private void FaceMonster(Vector3 dir, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            Quaternion want = Quaternion.LookRotation(dir.normalized, Vector3.up);
            environment.MonsterTransform.rotation = Quaternion.Slerp(environment.MonsterTransform.rotation, want, 1f - Mathf.Exp(-6f * dt));
        }

        /// <summary>Kovalamaca geri bildirimi: kalp, nefes, yaratığın adımları, toz, vinyet, uğultu.</summary>
        private void UpdateChaseFeedback(float dt, float gap, float directDist, Vector3 playerPos)
        {
            float prox = 1f - Mathf.Clamp01((gap - monsterCatchDist) / 16f);
            if (_monsterHold > 0.5f) prox *= 0.6f;
            _hud.SetDread(prox * 0.95f);
            if (_droneSource != null) _droneSource.volume = Mathf.MoveTowards(_droneSource.volume, Mathf.Lerp(0.25f, 0.6f, prox), dt * 0.5f);

            // Kalp
            _heartbeatTimer -= dt;
            if (_heartbeatTimer <= 0f)
            {
                _heartbeatTimer = Mathf.Lerp(1.0f, 0.4f, prox);
                AudioClip hb = NightmareEscapeAudio.GetClip("heartbeat");
                if (hb != null) _heartbeatSource.PlayOneShot(hb, Mathf.Lerp(0.12f, 0.8f, prox));
                _hud.Pulse(prox);
            }

            // Nefes: koştukça ve yaratık yaklaştıkça sıklaşır
            bool sprinting = GameInput.SprintHeld && GameInput.Move.sqrMagnitude > 0.1f;
            _exertion = Mathf.MoveTowards(_exertion, sprinting ? 1f : 0.2f, dt * (sprinting ? 0.25f : 0.15f));
            float breathe = Mathf.Max(_exertion, prox);
            _breathTimer -= dt;
            if (_breathTimer <= 0f)
            {
                _breathTimer = Mathf.Lerp(1.9f, 0.72f, breathe);
                AudioClip br = NightmareEscapeAudio.GetClip("player_breath");
                if (br != null)
                {
                    _breathSource.pitch = Mathf.Lerp(0.95f, 1.18f, breathe) + Random.Range(-0.03f, 0.03f);
                    _breathSource.PlayOneShot(br, Mathf.Lerp(0.12f, 0.55f, breathe));
                }
            }

            // Yaratığın ağır adımları (3B) — yakındaysa tavandan toz dökülür, zemin sarsılır
            if (_monsterHold <= 0f)
            {
                _monsterStepTimer -= dt;
                if (_monsterStepTimer <= 0f)
                {
                    _monsterStepTimer = Mathf.Lerp(0.62f, 0.4f, Mathf.InverseLerp(4f, 9f, environment.Monster.Speed));
                    environment.Monster.PlayStep(NightmareEscapeAudio.GetClip("heavy_step"), 1f);
                    if (directDist < 11f)
                    {
                        float k = 1f - directDist / 11f;
                        _shake = Mathf.Max(_shake, 0.06f + 0.22f * k);
                        if (Random.value < 0.25f + 0.5f * k)
                        {
                            Vector3 fwd = mainCamera.transform.forward;
                            fwd.y = 0f;
                            environment.DropDust(playerPos + fwd.normalized * 1.6f, k);
                            PlaySfx("dust", 0.12f + 0.25f * k);
                        }
                    }
                }

                _roarCooldown -= dt;
                if (_roarCooldown <= 0f && directDist < 9f)
                {
                    _roarCooldown = Random.Range(7f, 11f);
                    environment.Monster.VoiceSource.PlayOneShot(NightmareEscapeAudio.GetClip("monster_roar"), 0.7f);
                }
            }
        }

        private int GetWingSegmentIndex(Vector3 p)
        {
            if (p.x > 33.5f && p.z > 39.2f) return 2; // Kanat 3 veya Taht Salonu
            if (p.x > 3.5f) return 1;                 // Kanat 2 (+X)
            return 0;                                  // Kanat 1 (+Z)
        }

        private float ComputeMonsterRouteGap(Vector3 playerPos)
        {
            float dPlayer = ComputeRemainingRouteDistance(playerPos);
            float dMonster = ComputeRemainingRouteDistance(_monsterPos);
            return Mathf.Max(0f, dMonster - dPlayer);
        }

        private float ComputeRemainingRouteDistance(Vector3 p)
        {
            int seg = GetWingSegmentIndex(p);
            if (seg == 0) return Mathf.Max(0f, 36f - p.z) + 38f + 48.5f;
            if (seg == 1) return Mathf.Max(0f, 38f - p.x) + 48.5f;
            return Mathf.Max(0f, 84.5f - p.z);
        }

        private Vector3 ClampToAreas(Vector3 p)
        {
            Vector2 pt = new Vector2(p.x, p.z);
            Vector2 best = pt;
            float bestDistSq = float.MaxValue;
            var areas = environment.CorridorAreas;
            for (int i = 0; i < areas.Count; i++)
            {
                Vector2 c = areas[i].Closest(pt);
                float dSq = (pt - c).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = c;
                    if (dSq <= 0f) break;
                }
            }
            p.x = best.x;
            p.z = best.y;
            return p;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        // ==================================================================
        // 2A. Perde: Taht salonu — kılıcı al
        // ==================================================================

        private void EnterAct2AGrabSword()
        {
            _act = NightmareAct.Act2A_GrabSword;
            _fpsPlayer.eyeHeight = StandingEyeHeight;
            _fpsPlayer.walkSpeed = 4.2f;
            _fpsPlayer.sprintSpeed = 6f;
            _lastPlayerPos = _fpsPlayer.transform.position;
            ObjectiveHUD.Set("İlk abinin kılıcını al",
                GameInput.Hint("Kubbenin altındaki kaideye yaklaş, [E]", "Kubbenin altındaki kaideye yaklaş, [X]"));
            ShowSubtitle(SpeakerThought + "Taht salonundayım! Orada... İlk abimin kılıcı kaidede parlıyor!", 3.8f);
        }

        private void UpdateAct2AGrabSword(float dt)
        {
            _fpsPlayer.eyeHeight = Mathf.MoveTowards(_fpsPlayer.eyeHeight, StandingEyeHeight, 7.5f * dt);
            Vector3 p = _fpsPlayer.transform.position;
            WalkRect area = environment.ThroneArea;
            p.x = Mathf.Clamp(p.x, area.MinX, area.MaxX);
            p.z = Mathf.Clamp(p.z, area.MinZ, area.MaxZ);
            _fpsPlayer.transform.position = p;
            ResolvePlayerCollision();
            p = _fpsPlayer.transform.position;

            // Canavar koridordan gelip kapının eşiğinde bekler: kollar sarkık, başı oyuncuda
            NightmareEscapeSultan m = environment.Monster;
            m.LookTarget = mainCamera.transform.position;
            Vector3 target = environment.ThroneWaitSpot;
            if (_monsterWpIndex < 3 && environment.MonsterRouteWaypoints != null && _monsterWpIndex < environment.MonsterRouteWaypoints.Length)
            {
                target = environment.MonsterRouteWaypoints[_monsterWpIndex];
                if (FlatDistance(_monsterPos, target) < 1.0f) _monsterWpIndex++;
            }
            bool tooClose = FlatDistance(_monsterPos, p) < 3.2f;
            Vector3 dir = target - _monsterPos;
            dir.y = 0f;
            if (!tooClose && dir.magnitude > 0.2f)
            {
                _monsterPos = Vector3.MoveTowards(_monsterPos, target, monsterBaseSpeed * 0.8f * dt);
                FaceMonster(dir, dt);
                m.Speed = monsterBaseSpeed * 0.8f;
            }
            else
            {
                FaceMonster(p - _monsterPos, dt);
                m.Speed = 0f;
            }
            environment.MonsterTransform.position = _monsterPos;
            m.Reach = 0.25f;

            float d = FlatDistance(_monsterPos, p);
            float prox = 1f - Mathf.Clamp01((d - 2f) / 14f);
            _hud.SetDread(prox * 0.8f);
            _heartbeatTimer -= dt;
            if (_heartbeatTimer <= 0f)
            {
                _heartbeatTimer = Mathf.Lerp(0.95f, 0.5f, prox);
                _heartbeatSource.PlayOneShot(NightmareEscapeAudio.GetClip("heartbeat"), Mathf.Lerp(0.15f, 0.6f, prox));
                _hud.Pulse(prox);
            }

            if (FlatDistance(p, environment.SwordPedestalPos) <= 2.4f)
            {
                SetCenterPrompt(GameInput.Hint("[E]  İlk abinin kılıcını al", "[X]  İlk abinin kılıcını al"));
                if (GameInput.InteractPressed) EnterAct2BSwordConfrontation();
            }
            else
            {
                SetCenterPrompt(null);
            }
        }

        // ==================================================================
        // 2B. Perde: Kılıçla karşı koyma
        // ==================================================================

        private void EnterAct2BSwordConfrontation()
        {
            _act = NightmareAct.Act2B_SwordConfrontation;
            StartCoroutine(TakeSwordRoutine());
        }

        private IEnumerator TakeSwordRoutine()
        {
            _isTransitioning = true;
            LockPlayer(true);
            SetCenterPrompt(null);
            _hud.SetCrosshair(false);
            RefreshControls(true);

            if (environment.PedestalSwordObject != null) environment.PedestalSwordObject.SetActive(false);
            environment.AttachFirstPersonSword(mainCamera.transform);
            environment.FlareSword(0.5f);
            PlaySfx("sword_pickup", 0.9f);

            // Kamera kaidenin önünde kapıya döner; canavar hamle yerine yürür
            Vector3 camFrom = mainCamera.transform.position;
            Quaternion rotFrom = mainCamera.transform.rotation;
            Vector3 camTo = environment.ConfrontStand + Vector3.up * StandingEyeHeight;
            Vector3 monsterFrom = _monsterPos;
            NightmareEscapeSultan m = environment.Monster;
            float t = 0f;
            const float dur = 1.4f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                _monsterPos = Vector3.Lerp(monsterFrom, environment.LungeStart, k);
                environment.MonsterTransform.position = _monsterPos;
                FaceMonster(camTo - _monsterPos, Time.deltaTime);
                m.Speed = 3f * (1f - k);
                m.LookTarget = mainCamera.transform.position;
                Quaternion rotTo = Quaternion.LookRotation((_monsterPos + Vector3.up * 2.4f - camTo).normalized, Vector3.up);
                mainCamera.transform.position = Vector3.Lerp(camFrom, camTo, k);
                mainCamera.transform.rotation = Quaternion.Slerp(rotFrom, rotTo, k);
                yield return null;
            }
            _camLook = mainCamera.transform.rotation;

            m.VoiceSource.PlayOneShot(NightmareEscapeAudio.GetClip("monster_roar"), 1f);
            ShowSubtitle(SpeakerMonster + "“Benden kaçamazsın... Tahtın gölgesi seni yutacak!”", 3.4f);
            ObjectiveHUD.Set("Canavar Sultan'a kılıçla karşı koy", "Karşı koyma: 0 / " + swordStrikesRequired);

            _strikesLanded = 0;
            _hud.SetParryPips(0);
            _hud.SetParry(0f, ParryWindowStart(), false);
            _hud.SetParryVisible(true);
            _phase = LungePhase.Idle;
            _phaseTimer = 1.6f;
            _isTransitioning = false;
        }

        private float ParryWindowStart()
        {
            return Mathf.Clamp(0.56f - 0.08f * _misses, 0.3f, 0.56f);
        }

        private float LungeDuration()
        {
            return 1.45f * (1f + 0.15f * Mathf.Min(_misses, 4));
        }

        private void UpdateAct2BConfrontation(float dt)
        {
            NightmareEscapeSultan m = environment.Monster;
            m.LookTarget = mainCamera.transform.position;

            // Kamera: duruş yerinde, bakış yaratığın başını yumuşakça izler
            Vector3 camPos = environment.ConfrontStand + Vector3.up * StandingEyeHeight;
            mainCamera.transform.position = camPos;
            Quaternion want = Quaternion.LookRotation((_monsterPos + Vector3.up * 2.3f - camPos).normalized, Vector3.up);
            _camLook = Quaternion.Slerp(_camLook, want, 1f - Mathf.Exp(-5f * dt));
            mainCamera.transform.rotation = _camLook;

            if (_whiffLock > 0f) _whiffLock -= dt;
            bool pressed = GameInput.AttackPressed || GameInput.JumpPressed;
            float windowStart = ParryWindowStart();

            switch (_phase)
            {
                case LungePhase.Idle:
                    m.Raise = 0f;
                    m.Reach = 0.2f;
                    m.Speed = 0f;
                    _hud.SetParry(0f, windowStart, false);
                    _phaseTimer -= dt;
                    if (pressed && _whiffLock <= 0f) Whiff();
                    if (_phaseTimer <= 0f)
                    {
                        _phase = LungePhase.Windup;
                        _phaseTimer = 0.6f;
                        m.VoiceSource.PlayOneShot(NightmareEscapeAudio.GetClip("monster_roar"), 0.85f);
                    }
                    break;

                case LungePhase.Windup:
                    m.Raise = 1f;
                    m.Reach = 0.6f;
                    _phaseTimer -= dt;
                    _hud.SetParry(0f, windowStart, false);
                    if (pressed && _whiffLock <= 0f) Whiff();
                    if (_phaseTimer <= 0f)
                    {
                        _phase = LungePhase.Lunge;
                        _lungeProgress = 0f;
                    }
                    break;

                case LungePhase.Lunge:
                {
                    _lungeProgress += dt / LungeDuration();
                    float k = Mathf.Clamp01(_lungeProgress);
                    float eased = k * k * (3f - 2f * k);
                    _monsterPos = Vector3.Lerp(environment.LungeStart, environment.LungeEnd, eased);
                    environment.MonsterTransform.position = _monsterPos;
                    m.Speed = 6f;
                    m.Raise = k < 0.85f ? 1f : 0.4f;
                    bool ready = k >= windowStart;
                    _hud.SetParry(k, windowStart, ready);

                    if (_autoParry && k >= windowStart + 0.12f) pressed = true;

                    if (pressed && _whiffLock <= 0f)
                    {
                        if (ready)
                        {
                            Parry();
                            return;
                        }
                        Whiff();
                    }

                    if (k >= 1f) TakeHit();
                    break;
                }

                case LungePhase.Recover:
                {
                    _phaseTimer -= dt;
                    float k = 1f - Mathf.Clamp01(_phaseTimer / 0.7f);
                    _monsterPos = Vector3.Lerp(_recoverFrom, environment.LungeStart, Mathf.SmoothStep(0f, 1f, k));
                    environment.MonsterTransform.position = _monsterPos;
                    m.Raise = 0f;
                    m.Speed = 2f;
                    _hud.SetParry(0f, windowStart, false);
                    if (_phaseTimer <= 0f)
                    {
                        _phase = LungePhase.Idle;
                        _phaseTimer = Random.Range(0.8f, 1.3f);
                    }
                    break;
                }
            }
        }

        private void Whiff()
        {
            _whiffLock = 0.35f;
            environment.TriggerSwordSlashVisual();
            PlaySfx("parry_whiff", 0.7f);
        }

        private void Parry()
        {
            NightmareEscapeSultan m = environment.Monster;
            environment.TriggerSwordParryVisual();
            PlaySfx("sword_clash", 0.95f);
            m.Flinch(1f);
            _shake = 0.45f;
            _strikesLanded++;
            _hud.SetParryPips(_strikesLanded);
            ObjectiveHUD.SetDetail("Karşı koyma: " + _strikesLanded + " / " + swordStrikesRequired);

            if (_strikesLanded >= swordStrikesRequired)
            {
                StartCoroutine(WakeUpMorningRoutine());
                return;
            }

            ShowSubtitle(SpeakerThought + "Kılıç gölgeyi yardı! Bir kez daha karşı koy!", 1.9f);
            _phase = LungePhase.Recover;
            _phaseTimer = 0.7f;
            _recoverFrom = _monsterPos;
        }

        private void TakeHit()
        {
            NightmareEscapeSultan m = environment.Monster;
            _misses++;
            _hud.Hurt(0.9f);
            _shake = 0.6f;
            PlaySfx("parry_miss", 0.9f);
            m.Flinch(0.4f);

            if (_misses >= 3 && !_autoParry)
            {
                _autoParry = true;
                ShowSubtitle(SpeakerThought + "Sendeledim… ama kılıç elimde kendiliğinden kalkıyor.", 2.6f);
            }
            else
            {
                ShowSubtitle(SpeakerThought + "Sendeledim — kılıcı daha hızlı savurmalıyım!", 1.9f);
            }
            _phase = LungePhase.Recover;
            _phaseTimer = 0.7f;
            _recoverFrom = _monsterPos;
        }

        // ==================================================================
        // 3. Perde: Uyanış
        // ==================================================================

        private IEnumerator WakeUpMorningRoutine()
        {
            _isTransitioning = true;
            _hud.SetParryVisible(false);
            ObjectiveHUD.Hide();
            NightmareEscapeSultan m = environment.Monster;
            m.Flinch(1f);
            m.Raise = 0f;
            environment.FlareSword(1f);
            PlaySfx("monster_vanish", 1f);
            environment.BurstAsh(_monsterPos);
            m.VoiceSource.Stop();

            // Canavar kül olup dağılır; ekran sıcak beyaza açılır; kâbusun sesleri çekilir
            Vector3 basePos = _monsterPos;
            float t = 0f;
            const float dur = 1.5f;
            bool secondBurst = false;
            float droneFrom = _droneSource != null ? _droneSource.volume : 0f;
            _hud.FadeTo(WakeWhite, 1f, 1.6f);
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                environment.MonsterTransform.localScale = new Vector3(Mathf.Lerp(1f, 1.35f, k), Mathf.Lerp(1f, 0.05f, k * k), Mathf.Lerp(1f, 1.35f, k));
                environment.MonsterTransform.position = basePos + Vector3.down * (0.4f * k);
                m.SetAuraScale(1f - k);
                if (!secondBurst && k > 0.45f)
                {
                    secondBurst = true;
                    environment.BurstAsh(basePos);
                }
                if (_droneSource != null) _droneSource.volume = Mathf.Lerp(droneFrom, 0f, k);
                mainCamera.transform.position = environment.ConfrontStand + Vector3.up * StandingEyeHeight;
                yield return null;
            }
            while (!_hud.FadeDone) yield return null;
            m.gameObject.SetActive(false);
            if (environment.FirstPersonSwordPivot != null) environment.FirstPersonSwordPivot.gameObject.SetActive(false);
            if (_droneSource != null) _droneSource.Stop();
            _hud.SetDread(0f);
            yield return new WaitForSeconds(0.6f);

            // Sabah: Şehzadenin odasında, yatakta
            _act = NightmareAct.Act3_MorningRoom;
            RefreshControls(true);
            environment.SetMorningActive(true);
            ApplyMorningAtmosphere();
            _hud.SetCrosshair(false);

            Vector3 bedEye = environment.MorningBedEye;
            Vector3 bedLook = environment.MorningBedLook;
            mainCamera.transform.position = bedEye;
            mainCamera.transform.rotation = Quaternion.LookRotation((bedLook - bedEye).normalized, Vector3.up);

            PlaySfx("wake_gasp", 0.8f);
            if (_ambienceSource != null && _ambienceSource.clip != null)
            {
                _ambienceSource.volume = 0f;
                _ambienceSource.Play();
            }
            _hud.FadeTo(WakeWhite, 0f, 2.8f);
            t = 0f;
            while (t < 3.2f)
            {
                t += Time.deltaTime;
                if (_ambienceSource != null) _ambienceSource.volume = Mathf.Lerp(0f, 0.45f, t / 3.2f);
                // nefes nefese: göğüs inip kalkar, gittikçe sakinleşir
                float calm = Mathf.Clamp01(t / 3.2f);
                mainCamera.transform.position = bedEye + Vector3.up * (Mathf.Sin(t * Mathf.Lerp(5f, 2f, calm)) * 0.02f * (1f - calm * 0.6f));
                if (t > 1.0f && t - Time.deltaTime <= 1.0f)
                {
                    ShowSubtitle(SpeakerThought + "Nefes nefese uyandım... Sabah olmuş. Kâbus bitti ama ağırlığı hâlâ omuzlarımda.", 4.6f);
                }
                yield return null;
            }
            PlaySfx("morning_birds", 0.5f);
            yield return new WaitForSeconds(1.6f);

            // Doğrulup kalkar, pencereye döner
            Vector3 stand = environment.MorningStand + Vector3.up * StandingEyeHeight;
            Vector3 toWindow = environment.MorningWindow - stand;
            toWindow.y = 0f;
            Quaternion lookFrom = mainCamera.transform.rotation;
            Quaternion lookTo = Quaternion.LookRotation(toWindow.sqrMagnitude > 0.01f ? toWindow.normalized : Vector3.forward, Vector3.up);
            Vector3 from = mainCamera.transform.position;
            t = 0f;
            const float rise = 2.2f;
            while (t < rise)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / rise));
                Vector3 pos = Vector3.Lerp(from, stand, k);
                pos.y += Mathf.Sin(k * Mathf.PI) * 0.25f;
                mainCamera.transform.position = pos;
                mainCamera.transform.rotation = Quaternion.Slerp(lookFrom, lookTo, k);
                yield return null;
            }

            float yaw = Mathf.Atan2(toWindow.x, toWindow.z) * Mathf.Rad2Deg;
            _fpsPlayer.eyeHeight = StandingEyeHeight;
            _fpsPlayer.walkSpeed = 2.6f;
            _fpsPlayer.sprintSpeed = 3.6f;
            _fpsPlayer.jumpVelocity = 0f;
            _fpsPlayer.Initialize(mainCamera, environment.MorningStand, yaw);
            _lastPlayerPos = environment.MorningStand;
            LockPlayer(false);
            _hud.SetCrosshair(true);
            ObjectiveHUD.Set("Kendini toparla ve pencereden şehre bak",
                GameInput.Hint("Pencereye yaklaşıp [E] tuşuna bas", "Pencereye yaklaşıp [X] tuşuna bas"));
            _isTransitioning = false;
        }

        private void UpdateAct3MorningRoom(float dt)
        {
            Vector3 p = _fpsPlayer.transform.position;
            Vector3 c = environment.MorningCenter;
            Vector3 off = p - c;
            off.y = 0f;
            float r = environment.MorningRadius;
            if (off.magnitude > r)
            {
                off = off.normalized * r;
                p.x = c.x + off.x;
                p.z = c.z + off.z;
                _fpsPlayer.transform.position = p;
            }
            ResolvePlayerCollision();
            p = _fpsPlayer.transform.position;

            _birdTimer -= dt;
            if (_birdTimer <= 0f)
            {
                _birdTimer = Random.Range(5f, 9f);
                PlaySfx("morning_birds", Random.Range(0.25f, 0.45f));
            }

            if (FlatDistance(p, environment.MorningWindow) <= 2.1f)
            {
                SetCenterPrompt(GameInput.Hint("[E]  Pencereden şehre bak", "[X]  Pencereden şehre bak"));
                if (GameInput.InteractPressed) StartCoroutine(WindowReflectionRoutine());
            }
            else
            {
                SetCenterPrompt(null);
            }
        }

        private IEnumerator WindowReflectionRoutine()
        {
            _act = NightmareAct.Act4_WindowReflection;
            _isTransitioning = true;
            LockPlayer(true);
            SetCenterPrompt(null);
            _hud.SetCrosshair(false);
            ObjectiveHUD.Hide();

            Vector3 inward = environment.MorningInward;
            Vector3 startPos = mainCamera.transform.position;
            Quaternion startRot = mainCamera.transform.rotation;
            Vector3 window = environment.MorningWindow;
            Vector3 targetPos = new Vector3(window.x, 0f, window.z) + inward * 0.7f + Vector3.up * 1.62f;
            Quaternion targetRot = Quaternion.LookRotation((-inward + Vector3.down * 0.06f).normalized, Vector3.up);

            float t = 0f;
            while (t < 1.8f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.8f));
                mainCamera.transform.position = Vector3.Lerp(startPos, targetPos, k);
                mainCamera.transform.rotation = Quaternion.Slerp(startRot, targetRot, k);
                yield return null;
            }

            PlaySfx("morning_birds", 0.55f);
            ShowSubtitle(SpeakerThought + "Güneş şehrin kubbelerine vuruyor... Kâbus dağıldı, geriye hakikat kaldı.", 3.8f);
            yield return new WaitForSeconds(3.9f);
            ShowSubtitle(SpeakerThought + "Artık yalnızca kendi hayatımdan değil, koca bir imparatorluğun geleceğinden de sorumluyum.", 4.4f);
            yield return new WaitForSeconds(4.5f);
            _hud.HideSubtitle();

            _hud.ShowCaption("Kâbustan uyandın",
                "Sarayın üç kanadını aşıp ilk abinin kılıcıyla kâbusa karşı koydun.\n<i>Yeni bir sabah.</i>");
            yield return new WaitForSeconds(2.6f);
            ObjectiveHUD.Set("Yeni bir sabah",
                GameInput.Hint("[E] Rüya Alemine dön  •  [R] Kâbusu yeniden gör", "[X] Rüya Alemine dön  •  [Y] Kâbusu yeniden gör"));
            _ended = true;
            _isTransitioning = false;
        }

        // ==================================================================
        // Yardımcılar
        // ==================================================================

        /// <summary>FirstPersonController duvarlarla çarpışmaz: mekân (Blender) çarpıştırıcılarına küre yoklaması.</summary>
        private void ResolvePlayerCollision()
        {
            if (_fpsPlayer == null) return;
            Vector3 cur = _fpsPlayer.transform.position;
            Vector3 move = cur - _lastPlayerPos;
            move.y = 0f;
            if (move.sqrMagnitude < 0.0000001f || move.sqrMagnitude > 4f)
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
                if (Physics.SphereCast(origin, PlayerRadius, dir, out RaycastHit hit, len + 0.02f, ~0, QueryTriggerInteraction.Ignore))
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
                _fpsPlayer.transform.position = resolved;
                if (mainCamera != null) mainCamera.transform.position += delta;
            }
            _lastPlayerPos = resolved;
        }

        private void SetCenterPrompt(string text)
        {
            if (_hud != null) _hud.SetPrompt(text);
        }

        private void ShowSubtitle(string text, float seconds)
        {
            if (_hud != null) _hud.ShowSubtitle(text, seconds);
        }

        private void PlaySfx(string key, float volume)
        {
            if (_sfxSource == null) return;
            AudioClip clip = NightmareEscapeAudio.GetClip(key);
            if (clip != null) _sfxSource.PlayOneShot(clip, volume);
        }
    }
}
