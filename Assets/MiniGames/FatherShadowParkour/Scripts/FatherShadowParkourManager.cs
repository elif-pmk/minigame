using System.Collections;
using Game.Core;
using Game.Locations;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace MiniGames.FatherShadowParkour
{
    public enum ParkourAct
    {
        Act1_ParkourChase,
        Act2_ThroneApproach,
        Act3_ThroneClimax,
        Act4_MorningBed,
        Act5_Complete
    }

    /// <summary>
    /// Babanın İzinde — rüya parkuru (Elif). Sunum Yalın'ın kâbuslarının diliyle: gerçek mekânların bozulmuş hâlleri,
    /// mor-lacivert karanlık, fener ışığı halkaları, sis, LocationAtmosphere post-process, sade arayüz (sol üst görev paneli,
    /// H kartı, iç ses altyazısı, GameInput.Hint istemleri), puan paneli yok; bitişte sakin bir ara yazı.
    /// Kimse takılı kalmaz: düşünce son güvenli yerden yumuşakça devam edilir; her düşüşte rüya biraz yumuşar
    /// (zeminler daha uzun dayanır, sonra hiç çökmez; düşen kirişler yavaşlar, sonra havada asılı kalır).
    /// </summary>
    public class FatherShadowParkourManager : MonoBehaviour
    {
        private const float EyeHeight = 1.66f;
        private const float WalkSpeed = 6.2f;
        private const float SprintSpeed = 8.8f;
        private const float JumpVelocity = 8.8f;
        private const float Gravity = 21.5f;
        private const float PlayerRadius = 0.35f;

        // Yürüme efekti (FirstPersonController ile aynı model): adım frekansında küçük iniş, yarım frekansta çok küçük
        // yana salınım, yatma yok; başlarken / dururken yumuşak giriş-çıkış.
        private const float HeadBobAmount = 0.025f;
        private const float HeadSwayAmount = 0.008f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public FatherShadowParkourEnvironment environment;
        public Camera mainCamera;

        private AudioSource _sfxSource;
        private AudioSource _droneSource;
        private AudioSource _ambienceSource;
        private FatherShadowParkourHud _hud;
        private Volume _postFx;
        private bool _postFxWarm;
        private Light _moon;

        // Birinci şahıs parkur hareketi
        private Vector3 _playerPos;
        private float _yaw;
        private float _pitch;
        private float _velY;
        private bool _isGrounded;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _headBobPhase;
        private float _bobBlend;
        private float _stepRate;
        private int _lastStepIndex;
        private bool _onWood = true;
        private float _airTime;
        private float _landDip;
        private float _landDipVel;
        private float _stumbleTimer;
        private float _cameraShake;
        private bool _isClimbing;
        private float _climbStepSoundTimer;
        private string _prompt;

        // Akış
        private ParkourAct _act = ParkourAct.Act1_ParkourChase;
        private bool _isTransitioning;
        private bool _respawning;
        private int _currentZone;
        private int _fallsCount;
        private readonly int[] _zoneFalls = new int[3];
        private int _hazardHits;
        private int _safeIndex;
        private bool _wallDissolveAudioPlayed;
        private int _morningRiseStep;
        private float _birdTimer;

        // Babanın gölgesi
        private Vector3 _fatherTarget;
        private float _fatherBlink;
        private bool _fatherBlinkSnapped;
        private bool _fatherSeatedTarget;

        private void Start()
        {
            FatherShadowFelt.Begin();   // keçe diorama: önceki sahnenin keçe önbellekleri boşalır
            BuildEnvironmentIfNeeded();
            SetupCameraAndAudio();
            SetupAtmosphere();
            FatherShadowFelt.Apply(environment);   // rüya + sabah odası keçeye; yumuşak gölgeler, platform kenarı dikişleri

            _hud = new FatherShadowParkourHud();
            _hud.Build();
            _hud.SetFadeImmediate(Color.black, 1f);
            _hud.SetVignetteTarget(0.45f);
            ObjectiveHUD.TopOffset = 0f;

            MissionBriefing.Show(
                "BABANIN İZİNDE",
                "Rüyada babanın gölgesi önünde yürüyor; elindeki fener yolu gösteriyor. Çocukluğunun ahırından, talimhanesinden ve dar köprüden geçip taht salonuna ulaş.",
                new[]
                {
                    "Babanın fenerini izle: " + GameInput.Hint("WASD", "sol çubuk") + " ile yürü, " + GameInput.Hint("Shift", "L3 / B")
                        + " ile koş, " + GameInput.Hint("Space", "A") + " ile atla.",
                    "Kenarı soğuk ışıkla çizilen kalaslar ve taşlar üstüne basınca gıcırdar, toz döker ve az sonra çöker: üstünde durma, geç.",
                    "Işıklı taş tutamaklı duvarlara yaklaşıp " + GameInput.Hint("W ya da Space", "sol çubuk yukarı ya da A") + " ile tırman.",
                    "Yerdeki gölge büyüyüp çevresi kızardığında yukarıdan bir kiriş iniyor: gölgenin dışında bekle, sonra geç.",
                    "Düşersen son güvenli yerden devam edersin; her düşüşte rüya biraz yumuşar.",
                    "Taht salonunda babana yaklaş. Sabah uyandığında yataktan doğrulmak için " + GameInput.Hint("E", "X") + " tuşuna bas."
                },
                GameInput.Hint(
                    "WASD: Yürü  •  Fare: Bak  •  Shift: Koş  •  Space: Atla / Tırman  •  E: Etkileşim  •  R: Baştan  •  H: Bu kart  •  Tab: Çıkış",
                    "Sol Çubuk: Yürü  •  Sağ Çubuk: Bak  •  L3 / B: Koş  •  A: Atla / Tırman  •  X: Etkileşim  •  Y: Baştan  •  Menu: Bu kart  •  View: Çıkış"));

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            StartNewGame();
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void BuildEnvironmentIfNeeded()
        {
            if (environment == null) environment = FindAnyObjectByType<FatherShadowParkourEnvironment>();
            if (environment == null)
            {
                GameObject go = new GameObject("FatherShadowParkourEnvironment");
                go.transform.SetParent(transform, false);
                environment = go.AddComponent<FatherShadowParkourEnvironment>();
            }
            environment.BuildIfNeeded();
        }

        private void SetupCameraAndAudio()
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
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.farClipPlane = 180f;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _droneSource = gameObject.AddComponent<AudioSource>();
            _droneSource.clip = FatherShadowParkourAudio.GetClip("drone");
            _droneSource.loop = true;
            _droneSource.playOnAwake = false;
            _droneSource.spatialBlend = 0f;
            _droneSource.volume = 0.42f;

            _ambienceSource = gameObject.AddComponent<AudioSource>();
            _ambienceSource.clip = FatherShadowParkourAudio.GetClip("morning_air");
            _ambienceSource.loop = true;
            _ambienceSource.playOnAwake = false;
            _ambienceSource.spatialBlend = 0f;
            _ambienceSource.volume = 0f;
        }

        private void SetupAtmosphere()
        {
            Light[] lights = FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional) { _moon = lights[i]; break; }
            }
            if (_moon == null)
            {
                GameObject moonGo = new GameObject("FSP_Moon");
                _moon = moonGo.AddComponent<Light>();
                _moon.type = LightType.Directional;
            }
            _moon.shadows = LightShadows.Soft;
            _moon.shadowStrength = 0.55f;   // keçe: yumuşak, yarı saydam gölge
            RenderSettings.sun = _moon;
            SetPostFx(false);
        }

        private void SetPostFx(bool warm)
        {
            if (_postFx != null && _postFxWarm == warm) return;
            if (_postFx != null) Destroy(_postFx.gameObject);
            _postFx = LocationAtmosphere.ApplyPostFx(mainCamera, warm ? LocationAtmosphere.PostFx.Warm : LocationAtmosphere.PostFx.Nightmare);
            FatherShadowFelt.TunePostFx(_postFx, warm);
            _postFxWarm = warm;
        }

        // ==================================================================
        // Akış
        // ==================================================================

        public void StartNewGame()
        {
            StopAllCoroutines();
            _isTransitioning = false;
            _respawning = false;
            _currentZone = 0;
            _fallsCount = 0;
            for (int i = 0; i < _zoneFalls.Length; i++) _zoneFalls[i] = 0;
            _hazardHits = 0;
            _safeIndex = 0;
            _wallDissolveAudioPlayed = false;
            _morningRiseStep = 0;
            _stumbleTimer = 0f;
            _cameraShake = 0f;
            _isClimbing = false;
            _landDip = 0f;
            _landDipVel = 0f;

            environment.ResetAllDynamicState();
            _act = ParkourAct.Act1_ParkourChase;
            ApplyNightAtmosphere(0f);
            SetPostFx(false);

            _hud.HideCaptionImmediate();
            _hud.HideSubtitle();
            _hud.SetCrosshairVisible(true);
            _hud.SetPrompt(null);
            _hud.SetVignetteTarget(0.45f);
            _hud.SetFadeImmediate(Color.black, 1f);
            _hud.FadeTo(Color.black, 0f, 2.2f);

            if (!_droneSource.isPlaying) _droneSource.Play();
            _droneSource.volume = 0.42f;
            _ambienceSource.Stop();
            _ambienceSource.volume = 0f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            _fatherTarget = FatherWaypoint(0f);
            environment.FatherTransform.position = _fatherTarget;
            _fatherBlink = 0f;
            _fatherSeatedTarget = false;

            RespawnAt(0);
            ObjectiveHUD.Set("Babanın gölgesini izle", "Çocukluk Ahırı");
            ObjectiveHUD.Show();
            StartCoroutine(OpeningLines());
        }

        private IEnumerator OpeningLines()
        {
            yield return new WaitForSeconds(1.2f);
            _hud.ShowSubtitle(Inner("Babam ileride... Çocukluğumun ahırından geçiyoruz. Onu gözden kaybetmemeliyim."), 4.6f);
        }

        private void RespawnAt(int safeIndex)
        {
            SafePoint sp = environment.SafePoints[Mathf.Clamp(safeIndex, 0, environment.SafePoints.Count - 1)];
            _playerPos = sp.Pos;
            _yaw = sp.Yaw;
            _pitch = 0f;
            _velY = 0f;
            _isGrounded = true;
            _isClimbing = false;
            _stumbleTimer = 0f;
            _airTime = 0f;
            _bobBlend = 0f;
            _headBobPhase = 0f;
            SyncCamera();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_hud != null)
            {
                _hud.Tick(dt);
                _hud.SetControls(ControlsLine());
            }
            if (MissionBriefing.BlocksInput) return;

            if (GameInput.ExitPressed)
            {
                LeaveToHub();
                return;
            }
            if (GameInput.RetryPressed && _act != ParkourAct.Act3_ThroneClimax)
            {
                StartNewGame();
                return;
            }
            UpdateCursorLock();

            if (_act == ParkourAct.Act1_ParkourChase || _act == ParkourAct.Act2_ThroneApproach || _act == ParkourAct.Act3_ThroneClimax)
            {
                UpdateCrumblingPlatforms(dt);
                UpdateFallingHazards(dt);
            }

            if (_isTransitioning) return;

            switch (_act)
            {
                case ParkourAct.Act1_ParkourChase:
                    _prompt = null;
                    UpdateLookInput(dt);
                    UpdateParkourMovement(dt);
                    UpdateFatherGuide(dt);
                    CheckZoneProgression();
                    _hud.SetPrompt(_prompt);
                    break;

                case ParkourAct.Act2_ThroneApproach:
                    _prompt = null;
                    UpdateLookInput(dt);
                    UpdateParkourMovement(dt);
                    UpdateThroneHallApproach();
                    _hud.SetPrompt(_prompt);
                    break;

                case ParkourAct.Act4_MorningBed:
                    UpdateMorningBedInteraction();
                    UpdateBirds(dt);
                    break;

                case ParkourAct.Act5_Complete:
                    UpdateBirds(dt);
                    if (GameInput.InteractPressed) LeaveToHub();
                    break;
            }
        }

        private static string ControlsLine()
        {
            return GameInput.Hint(
                "WASD: Yürü  •  Shift: Koş  •  Space: Atla / Tırman  •  E: Etkileşim  •  R: Baştan  •  H: Kart  •  Tab: Rüya Alemi",
                "Sol Çubuk: Yürü  •  L3 / B: Koş  •  A: Atla / Tırman  •  X: Etkileşim  •  Y: Baştan  •  Menu: Kart  •  View: Rüya Alemi");
        }

        private void UpdateCursorLock()
        {
            // FirstPersonController ile aynı: Esc imleci bırakır, ekrana tıklamak yeniden kilitler.
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) UnlockCursor();
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && _act != ParkourAct.Act5_Complete)
            {
                bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUI)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        private void UpdateLookInput(float dt)
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw += delta.x * 0.16f;
                _pitch = Mathf.Clamp(_pitch - delta.y * 0.16f, -68f, 68f);
            }

            Vector2 padLook = GameInput.GamepadLook;
            if (padLook.sqrMagnitude > 0f)
            {
                _yaw += padLook.x * dt;
                _pitch = Mathf.Clamp(_pitch - padLook.y * 0.7f * dt, -68f, 68f);
            }
        }

        // ==================================================================
        // Hareket
        // ==================================================================

        private void UpdateParkourMovement(float dt)
        {
            Vector2 moveIn = GameInput.Move;
            bool sprintHeld = GameInput.SprintHeld;
            bool jumpPressed = GameInput.JumpPressed;
            if (jumpPressed) _jumpBufferTimer = 0.14f;
            else _jumpBufferTimer = Mathf.Max(0f, _jumpBufferTimer - dt);

            if (_stumbleTimer > 0f) _stumbleTimer = Mathf.Max(0f, _stumbleTimer - dt);

            // 1) Tırmanma: duvara yaklaşınca ileri ya da atla ile başlar, tepeye kadar kendiliğinden sürer
            //    (geri çekince bırakılır). Tuşu basılı tutmak gerekmez; kimse duvarda takılmaz.
            ClimbWall activeWall = FindNearbyClimbWall(_playerPos);
            if (activeWall != null)
            {
                bool start = moveIn.y > 0.35f || jumpPressed;
                if (_isClimbing && moveIn.y < -0.5f)
                {
                    _isClimbing = false;
                    _playerPos.z -= 0.35f;
                }
                else if (_isClimbing || start)
                {
                    _isClimbing = true;
                    _velY = 0f;
                    _jumpBufferTimer = 0f;
                    _playerPos.y += 3.8f * dt;
                    _playerPos.z = Mathf.MoveTowards(_playerPos.z, activeWall.FaceZ - 0.55f, 6f * dt);

                    _climbStepSoundTimer -= dt;
                    if (_climbStepSoundTimer <= 0f)
                    {
                        _climbStepSoundTimer = 0.34f;
                        PlaySfx("climb_step", 0.5f);
                    }

                    if (_playerPos.y >= activeWall.TopY - 0.15f)
                    {
                        _playerPos = activeWall.TopLandingPos;
                        _isClimbing = false;
                        _isGrounded = true;
                        _velY = 0f;
                        _landDipVel = -0.6f;
                        PlaySfx("land", 0.35f);
                    }
                    _bobBlend = Mathf.MoveTowards(_bobBlend, 0f, dt * 4f);
                    SyncCamera();
                    return;
                }
                if (!_isClimbing) _prompt = GameInput.Hint("[W] / [Space]  Tırman", "[Sol Çubuk ↑] / [A]  Tırman");
            }
            else
            {
                _isClimbing = false;
            }

            // 2) Yatay hareket
            Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 moveDir = (yawRot * Vector3.forward) * moveIn.y + (yawRot * Vector3.right) * moveIn.x;
            float moveMag = Mathf.Clamp01(moveDir.magnitude);
            float baseSpd = _stumbleTimer > 0f ? 3.2f : (sprintHeld ? SprintSpeed : WalkSpeed);
            Vector3 nextPos = _playerPos;

            if (moveMag > 0.03f)
            {
                Vector3 horiz = moveDir.normalized * (baseSpd * moveMag * dt);
                nextPos.x += horiz.x;
                nextPos.z += horiz.z;
            }

            // Tırmanma duvarlarının yüzünden içeri geçilmez
            for (int i = 0; i < environment.ClimbWalls.Count; i++)
            {
                ClimbWall cw = environment.ClimbWalls[i];
                if (Mathf.Abs(nextPos.x - cw.FaceCenter.x) < cw.HalfWidth + 0.4f &&
                    nextPos.y < cw.TopY - 0.35f &&
                    _playerPos.z <= cw.FaceZ && nextPos.z > cw.FaceZ - 0.45f)
                {
                    nextPos.z = cw.FaceZ - 0.45f;
                }
            }

            ResolveBlockers(ref nextPos);

            if (_act == ParkourAct.Act2_ThroneApproach)
            {
                float hw = environment.HallHalfWidth;
                nextPos.x = Mathf.Clamp(nextPos.x, -hw, hw);
                nextPos.z = Mathf.Clamp(nextPos.z, 117.6f, environment.HallApproachMaxZ);
            }

            // 3) Zıplama + coyote time + yerçekimi
            if (_isGrounded) _coyoteTimer = 0.12f;
            else _coyoteTimer = Mathf.Max(0f, _coyoteTimer - dt);

            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f)
            {
                _velY = JumpVelocity;
                _isGrounded = false;
                _coyoteTimer = 0f;
                _jumpBufferTimer = 0f;
            }

            float prevY = nextPos.y;
            _velY -= Gravity * dt;
            float fallSpeed = -_velY;
            nextPos.y += _velY * dt;

            // 4) Platform yüzeyleri
            bool landed = false;
            for (int i = 0; i < environment.Platforms.Count; i++)
            {
                ParkourPlatform plat = environment.Platforms[i];
                if (plat.CrumbleState == 2) continue;

                bool insideXZ =
                    Mathf.Abs(nextPos.x - plat.Center.x) <= plat.HalfExtents.x + 0.32f &&
                    Mathf.Abs(nextPos.z - plat.Center.z) <= plat.HalfExtents.z + 0.32f;

                if (insideXZ && _velY <= 0f && prevY >= plat.TopY - 0.55f && nextPos.y <= plat.TopY + 0.08f)
                {
                    nextPos.y = plat.TopY;
                    _velY = 0f;
                    landed = true;
                    _onWood = plat.Wooden;

                    if (plat.Kind == PlatformKind.Crumbling && plat.CrumbleState == 0)
                    {
                        if (plat.WarnDuration >= 100f)
                        {
                            // Rüya yumuşadı: gıcırdar ama artık çökmez.
                            if (!_isGrounded) PlaySfxAt("crumble_creak", 0.45f, plat.Center);
                        }
                        else
                        {
                            plat.CrumbleState = 1;
                            plat.CrumbleTimer = plat.WarnDuration;
                            plat.CreakPlayed = false;
                            PlaySfxAt("crumble_warn", 0.7f, plat.Center);
                        }
                    }
                    break;
                }
            }

            if (landed && !_isGrounded)
            {
                if (_airTime > 0.18f)
                {
                    _landDipVel = -Mathf.Clamp(fallSpeed * 0.09f, 0.2f, 1.4f);
                    PlaySfx("land", Mathf.Clamp(fallSpeed * 0.035f, 0.12f, 0.45f));
                }
                _airTime = 0f;
            }
            if (!landed) _airTime += dt;
            _isGrounded = landed;
            _playerPos = nextPos;

            // 5) Güvenli nokta ilerlemesi
            if (_isGrounded) AdvanceSafePoint();

            // 6) Adım ritmi (FirstPersonController modeli) + ayak sesleri
            bool walking = _isGrounded && moveMag > 0.05f;
            float targetBlend = walking ? (sprintHeld ? 1.15f : 1f) * moveMag : 0f;
            _bobBlend = Mathf.Lerp(_bobBlend, targetBlend, 1f - Mathf.Exp(-(walking ? 6f : 8f) * dt));
            if (walking)
            {
                float targetRate = (sprintHeld ? 6.6f : 4.6f) * Mathf.PI * 0.5f * (0.6f + 0.4f * moveMag);
                _stepRate = _stepRate <= 0f ? targetRate : Mathf.Lerp(_stepRate, targetRate, 1f - Mathf.Exp(-6f * dt));
                _headBobPhase += dt * _stepRate;
                int stepIndex = Mathf.FloorToInt(_headBobPhase / Mathf.PI);
                if (stepIndex != _lastStepIndex)
                {
                    _lastStepIndex = stepIndex;
                    PlaySfx(_onWood ? "step_wood" : "step_stone", sprintHeld ? 0.22f : 0.15f);
                }
            }
            else if (_bobBlend <= 0.001f)
            {
                _headBobPhase = 0f;
                _stepRate = 0f;
                _lastStepIndex = 0;
            }
            SyncCamera();

            // 7) Boşluğa düşüş: yumuşak kararma, son güvenli yerden devam
            if (!_respawning)
            {
                float zoneKill = _currentZone == 0 ? -5.5f : (_currentZone == 1 ? -1.5f : 3.0f);
                float kill = environment.KillHeightAt(_playerPos, zoneKill);
                if (_playerPos.y < kill) StartCoroutine(FallRoutine());
            }
        }

        private void ResolveBlockers(ref Vector3 p)
        {
            for (int i = 0; i < environment.Blockers.Count; i++)
            {
                Bounds b = environment.Blockers[i];
                if (p.y + 1.6f < b.min.y || p.y > b.max.y) continue;
                float minX = b.min.x - PlayerRadius, maxX = b.max.x + PlayerRadius;
                float minZ = b.min.z - PlayerRadius, maxZ = b.max.z + PlayerRadius;
                if (p.x <= minX || p.x >= maxX || p.z <= minZ || p.z >= maxZ) continue;

                float dl = p.x - minX, dr = maxX - p.x, db = p.z - minZ, df = maxZ - p.z;
                float m = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(db, df));
                if (m == dl) p.x = minX;
                else if (m == dr) p.x = maxX;
                else if (m == db) p.z = minZ;
                else p.z = maxZ;
            }
        }

        private void AdvanceSafePoint()
        {
            for (int i = environment.SafePoints.Count - 1; i > _safeIndex; i--)
            {
                SafePoint sp = environment.SafePoints[i];
                if (_playerPos.z >= sp.ActivateZ && Mathf.Abs(_playerPos.y - sp.Pos.y) < 0.6f)
                {
                    _safeIndex = i;
                    break;
                }
            }
        }

        private IEnumerator FallRoutine()
        {
            _respawning = true;
            _fallsCount++;
            int zone = Mathf.Clamp(_currentZone, 0, _zoneFalls.Length - 1);
            _zoneFalls[zone]++;
            _hud.FadeTo(Color.black, 1f, 0.35f);
            yield return new WaitForSeconds(0.42f);

            // Bölgedeki çökmüş zeminler toparlanır: dönüşte yol bütündür.
            for (int i = 0; i < environment.Platforms.Count; i++)
            {
                ParkourPlatform p = environment.Platforms[i];
                if (p.Kind != PlatformKind.Crumbling || p.Zone != zone) continue;
                p.CrumbleState = 0;
                p.CrumbleTimer = 0f;
                environment.ResetCrumble(p);
            }
            string mercy = ApplyFallMercy(zone);

            RespawnAt(_safeIndex);
            PlaySfx("respawn", 0.45f);
            _hud.FadeTo(Color.black, 0f, 0.8f);

            if (mercy != null)
            {
                _hud.ShowSubtitle(Inner(mercy), 4.2f);
            }
            else
            {
                string[] lines =
                {
                    "Ayağım boşluğa kaydı... Kendimi toparlayıp babamın izinden devam etmeliyim.",
                    "Karanlık beni geri bıraktı. Fener hâlâ ileride.",
                    "Bir daha. Babam bekliyor."
                };
                _hud.ShowSubtitle(Inner(lines[(_fallsCount - 1) % lines.Length]), 2.8f);
            }
            yield return new WaitForSeconds(0.3f);
            _respawning = false;
        }

        /// <summary>Düşüş sayısına göre o bölgenin çöken zeminlerini yumuşatır. Bir eşiğe ilk ulaşıldığında iç ses cümlesi döner.</summary>
        private string ApplyFallMercy(int zone)
        {
            int falls = _zoneFalls[zone];
            float warn = falls >= 4 ? 999f : (falls >= 2 ? 1.6f : 0.9f + 0.15f * falls);
            for (int i = 0; i < environment.Platforms.Count; i++)
            {
                ParkourPlatform p = environment.Platforms[i];
                if (p.Kind == PlatformKind.Crumbling && p.Zone == zone) p.WarnDuration = warn;
            }
            bool wooden = zone == 0;
            if (falls == 2) return wooden ? "Kalaslar sanki beni bekliyor... Artık biraz daha uzun dayanıyorlar." : "Taşlar sanki beni bekliyor... Artık biraz daha uzun dayanıyorlar.";
            if (falls == 4) return wooden ? "Rüya yumuşuyor. Kalaslar gıcırdıyor ama artık çökmüyor." : "Rüya yumuşuyor. Taşlar sarsılıyor ama artık çökmüyor.";
            return null;
        }

        private ClimbWall FindNearbyClimbWall(Vector3 pos)
        {
            for (int i = 0; i < environment.ClimbWalls.Count; i++)
            {
                ClimbWall cw = environment.ClimbWalls[i];
                if (Mathf.Abs(pos.x - cw.FaceCenter.x) <= cw.HalfWidth + 0.35f &&
                    pos.z >= cw.FaceZ - 1.35f && pos.z <= cw.FaceZ + 0.4f &&
                    pos.y >= cw.BottomY - 0.5f && pos.y < cw.TopY - 0.1f)
                {
                    return cw;
                }
            }
            return null;
        }

        // ==================================================================
        // Çöken zeminler ve düşen kirişler
        // ==================================================================

        private void UpdateCrumblingPlatforms(float dt)
        {
            for (int i = 0; i < environment.Platforms.Count; i++)
            {
                ParkourPlatform p = environment.Platforms[i];
                if (p.Kind != PlatformKind.Crumbling) continue;

                if (p.CrumbleState == 1)
                {
                    p.CrumbleTimer -= dt;
                    if (!p.CreakPlayed && p.CrumbleTimer < p.WarnDuration * 0.45f)
                    {
                        p.CreakPlayed = true;
                        PlaySfxAt("crumble_creak", 0.55f, p.Center);
                    }
                    if (p.CrumbleTimer <= 0f)
                    {
                        p.CrumbleState = 2;
                        p.CrumbleTimer = 2.6f;
                        PlaySfxAt("crumble_fall", 0.6f, p.Center);
                    }
                }
                else if (p.CrumbleState == 2)
                {
                    p.CrumbleTimer -= dt;
                    if (p.CrumbleTimer <= 0f)
                    {
                        p.CrumbleState = 0;
                        p.CrumbleTimer = 0f;
                        p.CreakPlayed = false;
                    }
                }
                environment.AnimateCrumble(p, i, dt);
            }
        }

        private void UpdateFallingHazards(float dt)
        {
            // Kimse takılmasın: iki darbeden sonra kirişler yavaşlar, dört darbeden sonra havada asılı kalır.
            bool frozen = _hazardHits >= 4;
            float speed = _hazardHits >= 2 ? 0.72f : 1f;

            for (int i = 0; i < environment.Hazards.Count; i++)
            {
                FallingHazard h = environment.Hazards[i];
                if (h.HitCooldown > 0f) h.HitCooldown = Mathf.Max(0f, h.HitCooldown - dt);
                if (!frozen) h.Clock += dt * speed;

                float phase = frozen ? 0.05f : Mathf.Repeat(h.Clock, h.CycleDuration) / h.CycleDuration;
                // 0.00 - 0.52: asılı (gölge büyür, toz süzülür)  0.52 - 0.72: düşüş
                // 0.72 - 0.88: yerde                                0.88 - 1.00: yukarı çekiliş
                float y;
                bool dangerousNow = false;
                float tele;
                float rest = h.GroundY + 0.55f;

                if (phase < 0.52f)
                {
                    y = h.TopY;
                    h.WasDownLastFrame = false;
                    tele = phase / 0.52f;
                    if (phase < 0.3f) h.WarnPlayed = false;
                    else if (!h.WarnPlayed && !frozen)
                    {
                        h.WarnPlayed = true;
                        PlaySfxAt("chain_creak", 0.5f, h.DropCenter);
                    }
                }
                else if (phase < 0.72f)
                {
                    float k = (phase - 0.52f) / 0.20f;
                    y = Mathf.Lerp(h.TopY, rest, k * k);
                    if (k > 0.68f) dangerousNow = true;
                    tele = 1f;
                }
                else if (phase < 0.88f)
                {
                    y = rest;
                    dangerousNow = true;
                    tele = 1f;
                    if (!h.WasDownLastFrame)
                    {
                        h.WasDownLastFrame = true;
                        PlaySfxAt("debris_fall", 0.6f, h.DropCenter);
                    }
                }
                else
                {
                    float k = (phase - 0.88f) / 0.12f;
                    y = Mathf.Lerp(rest, h.TopY, k);
                    h.WasDownLastFrame = false;
                    tele = 1f - k;
                }
                if (frozen) tele = 0f;

                if (h.FallingBody != null) h.FallingBody.position = new Vector3(h.DropCenter.x, y, h.DropCenter.z);
                environment.SetHazardTelegraph(h, tele, !frozen && phase > 0.22f && phase < 0.6f, dt);

                if (dangerousNow && !frozen && h.HitCooldown <= 0f && _act == ParkourAct.Act1_ParkourChase && !_respawning)
                {
                    float distXZ = Vector2.Distance(new Vector2(_playerPos.x, _playerPos.z), new Vector2(h.DropCenter.x, h.DropCenter.z));
                    if (distXZ < h.Radius * 0.92f && Mathf.Abs(_playerPos.y - h.GroundY) < 1.6f)
                    {
                        h.HitCooldown = 1.4f;
                        _stumbleTimer = 0.6f;
                        _cameraShake = 0.3f;
                        _playerPos.z -= 1.2f;
                        _hazardHits++;
                        PlaySfx("stumble", 0.7f);
                        string line;
                        if (_hazardHits == 2) line = "Kirişler artık daha ağır iniyor. Gölgelerine bakıp geçebilirim.";
                        else if (_hazardHits == 4) line = "Kirişler havada asılı kaldı. Rüya beni geçirmek istiyor.";
                        else line = "Omzuma çarptı... Yere düşen gölgeye bakmalıyım.";
                        _hud.ShowSubtitle(Inner(line), 2.8f);
                    }
                }
            }
        }

        // ==================================================================
        // Babanın gölgesi
        // ==================================================================

        private Vector3 FatherWaypoint(float playerZ)
        {
            if (playerZ < 20f) return new Vector3(0f, 0f, 24.6f);
            if (playerZ < 38f) return new Vector3(0f, 4.2f, 45.8f);
            if (playerZ < 64f) return new Vector3(0f, 4.2f, 67.0f);
            if (playerZ < 85f) return new Vector3(0f, 9.4f, 91.6f);
            if (playerZ < 111f) return new Vector3(0f, FatherShadowParkourEnvironment.HallFloorY, environment.ThroneDoorZ + 2.4f);
            return environment.ThroneSeat;
        }

        private void UpdateFatherGuide(float dt)
        {
            Transform f = environment.FatherTransform;
            if (f == null) return;

            Vector3 target = FatherWaypoint(_playerPos.z);
            bool seatTarget = (target - environment.ThroneSeat).sqrMagnitude < 0.01f;

            if (_fatherBlink > 0f)
            {
                // Uzak noktaya yürümez: sise karışıp orada yeniden belirir.
                _fatherBlink -= dt;
                float t = 1f - Mathf.Clamp01(_fatherBlink / 1.1f);
                float presence = t < 0.5f ? 1f - t * 2f : (t - 0.5f) * 2f;
                if (t >= 0.5f && !_fatherBlinkSnapped)
                {
                    _fatherBlinkSnapped = true;
                    f.position = _fatherTarget;
                    environment.SetFatherSeated(_fatherSeatedTarget);
                }
                environment.SetFatherVisibility(Mathf.Max(0.04f, presence));
                if (_fatherBlink <= 0f) environment.SetFatherVisibility(1f);
            }
            else if ((target - _fatherTarget).sqrMagnitude > 0.01f)
            {
                float d = Vector3.Distance(f.position, target);
                _fatherTarget = target;
                _fatherSeatedTarget = seatTarget;
                if (d > 8f || seatTarget)
                {
                    _fatherBlink = 1.1f;
                    _fatherBlinkSnapped = false;
                }
            }
            else if (_fatherBlink <= 0f)
            {
                f.position = Vector3.MoveTowards(f.position, _fatherTarget, 4.5f * dt);
            }

            Vector3 lookTarget = new Vector3(_playerPos.x, f.position.y, _playerPos.z);
            if ((lookTarget - f.position).sqrMagnitude > 0.04f)
            {
                Quaternion want = Quaternion.LookRotation(lookTarget - f.position);
                f.rotation = Quaternion.Slerp(f.rotation, want, 1f - Mathf.Exp(-4f * dt));
            }
        }

        private void CheckZoneProgression()
        {
            if (_currentZone == 0 && _playerPos.z >= 43.2f && _playerPos.y >= 3.8f)
            {
                _currentZone = 1;
                PlaySfx("checkpoint", 0.5f);
                ObjectiveHUD.Set("Babanın gölgesini izle", "Çocukluk Talimhanesi");
                _hud.ShowSubtitle(Inner("Çocukluğumun talimhanesi... Babam bana ilk kılıcımı burada tutmayı öğretmişti. Düşen kirişlerden kaçıp peşinden gitmeliyim."), 4.8f);
            }
            else if (_currentZone == 1 && _playerPos.z >= 88.0f && _playerPos.y >= 8.8f)
            {
                _currentZone = 2;
                PlaySfx("checkpoint", 0.5f);
                ObjectiveHUD.Set("Taht salonuna ulaş", "Dar köprü");
                _hud.ShowSubtitle(Inner("Taht salonuna açılan dar köprü... Babam kapının ardında bekliyor. Son adımlar."), 4.4f);
            }
            else if (_playerPos.z >= 118.5f && _playerPos.y >= 8.8f)
            {
                _act = ParkourAct.Act2_ThroneApproach;
                PlaySfx("checkpoint", 0.55f);
                Transform f = environment.FatherTransform;
                _fatherBlink = 0f;
                _fatherTarget = environment.ThroneSeat;
                f.position = environment.ThroneSeat;
                environment.SetFatherSeated(true);
                environment.SetFatherVisibility(1f);
                Vector3 look = environment.ThroneLookTarget;
                look.y = f.position.y;
                f.rotation = Quaternion.LookRotation(look - f.position);
                ObjectiveHUD.Set("Tahttaki babana yaklaş", "Taht Salonu");
                _hud.ShowSubtitle(Inner("Sonunda taht salonundayım... Babam tahtta oturuyor. Ona yaklaşmalıyım."), 4.4f);
            }
        }

        private void UpdateThroneHallApproach()
        {
            // Tahta yaklaştıkça salon yere batar: yalnızca taht, halı ve altın kemer kalır.
            float dissolve = Mathf.Clamp01((_playerPos.z - (environment.ThroneDoorZ + 1.0f)) / 14.5f);
            environment.SetThroneWallsDissolve(dissolve);
            ApplyNightAtmosphere(dissolve);
            _hud.SetVignetteTarget(Mathf.Lerp(0.45f, 0.75f, dissolve));
            _droneSource.volume = Mathf.Lerp(0.42f, 0.22f, dissolve);

            if (dissolve > 0.08f && !_wallDissolveAudioPlayed)
            {
                _wallDissolveAudioPlayed = true;
                PlaySfx("wall_dissolve", 0.7f);
                _hud.ShowSubtitle(Inner("Ne oluyor?.. Taht salonunun duvarları yavaşça kayboluyor. Sadece taht ve ben kaldık..."), 4.6f);
            }

            Vector3 seat = environment.ThroneSeat;
            float distToThrone = Vector2.Distance(new Vector2(_playerPos.x, _playerPos.z), new Vector2(seat.x, seat.z));
            if (distToThrone <= 6.2f)
            {
                _prompt = GameInput.Hint("[E]  Babana yaklaş", "[X]  Babana yaklaş");
                if (GameInput.InteractPressed || distToThrone <= 3.8f)
                {
                    _prompt = null;
                    StartCoroutine(ThroneClimaxRoutine());
                }
            }
        }

        private IEnumerator ThroneClimaxRoutine()
        {
            _act = ParkourAct.Act3_ThroneClimax;
            _isTransitioning = true;
            _hud.SetPrompt(null);
            _hud.SetCrosshairVisible(false);
            ObjectiveHUD.Hide();

            environment.SetThroneWallsDissolve(1f);
            ApplyNightAtmosphere(1f);
            _hud.SetVignetteTarget(0.8f);

            // 1) Babanın yüzü bulanıklaşır, gölgesi sise karışır. Bakış yavaşça ona döner.
            PlaySfx("father_fade", 0.75f);
            _hud.ShowSubtitle(Inner("Baba!.. Yüzün giderek belirsizleşiyor... Sanki sisin içine karışıyorsun."), 3.8f);

            Vector3 camPos0 = mainCamera.transform.position;
            Quaternion camRot0 = mainCamera.transform.rotation;
            Vector3 face = environment.ThroneSeat + Vector3.up * 1.4f;
            Quaternion faceRot = Quaternion.LookRotation((face - camPos0).normalized);
            float t = 0f;
            while (t < 3.8f)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 3.8f);
                float look = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.4f));
                mainCamera.transform.rotation = Quaternion.Slerp(camRot0, faceRot, look);
                environment.SetFatherVisibility(Mathf.Lerp(1f, 0.3f, k));
                yield return null;
            }

            // 2) Kamera yavaşça tahta geçer: tahtta oturan artık biziz.
            Vector3 startPos = mainCamera.transform.position;
            Quaternion startRot = mainCamera.transform.rotation;
            Vector3 seatCamPos = environment.ThroneSeatCamPos;
            Quaternion seatCamRot = Quaternion.LookRotation((environment.ThroneLookTarget - seatCamPos).normalized);

            float moveT = 0f;
            while (moveT < 2.6f)
            {
                moveT += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(moveT / 2.6f));
                mainCamera.transform.position = Vector3.Lerp(startPos, seatCamPos, k);
                mainCamera.transform.rotation = Quaternion.Slerp(startRot, seatCamRot, k);
                environment.SetFatherVisibility(Mathf.Lerp(0.3f, 0f, Mathf.Clamp01(moveT / 1.4f)));
                yield return null;
            }
            environment.SetFatherVisibility(0f);

            // 3) Tahtta tek başına
            _hud.ShowSubtitle(Inner("Tahtta oturan benim... Yıllardır onun bıraktığı mirası taşıyorum, ama hiçbir zaman onun kadar iyi bir hükümdar olamadım."), 4.8f);
            yield return new WaitForSeconds(4.9f);
            _hud.ShowSubtitle(Inner("Babamın gölgesi kayboldu. Bu uçsuz bucaksız taht salonunda yalnızca ben kaldım..."), 4.2f);
            yield return new WaitForSeconds(4.3f);
            _hud.ShowSubtitle(Inner("Onun beklentilerini karşılayamama... Ona layık bir evlat ve hükümdar olamama korkusu hâlâ içimi kemiriyor."), 4.8f);
            yield return new WaitForSeconds(4.8f);

            // 4) Sabah ışığına geçiş
            Color warmWhite = new Color(0.98f, 0.95f, 0.88f, 1f);
            _hud.FadeTo(warmWhite, 1f, 1.6f);
            float d0 = _droneSource.volume;
            for (float f = 0f; f < 1.6f; f += Time.deltaTime)
            {
                _droneSource.volume = Mathf.Lerp(d0, 0f, f / 1.6f);
                yield return null;
            }
            _droneSource.Stop();
            yield return new WaitForSeconds(0.4f);

            // Sabah odası — yatakta uyanış (hemen kalkılamıyor)
            _act = ParkourAct.Act4_MorningBed;
            environment.SetMorningPhase(true);
            ApplyMorningAtmosphere();
            _hud.HideSubtitle();
            _hud.SetVignetteTarget(0.55f);
            _ambienceSource.volume = 0.5f;
            _ambienceSource.Play();
            _birdTimer = 2.5f;

            mainCamera.transform.position = environment.MorningBedEye;
            mainCamera.transform.rotation = Quaternion.LookRotation((environment.MorningBedLook - environment.MorningBedEye).normalized);
            _morningRiseStep = 0;

            PlaySfx("morning_chime", 0.55f);
            _hud.FadeTo(warmWhite, 0f, 2.0f);
            yield return new WaitForSeconds(1.6f);

            _isTransitioning = false;
            ObjectiveHUD.Set("Sabah — yataktan kalkmaya çalış", "Yılların ağırlığı omuzlarında");
            ObjectiveHUD.Show();
            _hud.ShowSubtitle(Inner("Sabah olmuş... Ama uzun süre yatağımdan kalkamıyorum. Göğsümde tarifi zor bir ağırlık var."), 4.8f);
            _hud.SetPrompt(GameInput.Hint("[E]  Doğrulmaya çalış  (1 / 3)", "[X]  Doğrulmaya çalış  (1 / 3)"));
        }

        private void UpdateMorningBedInteraction()
        {
            if (!GameInput.InteractPressed) return;
            _morningRiseStep++;
            PlaySfx("heavy_breath", 0.7f);

            Vector3 eye = environment.MorningBedEye;
            Vector3 crown = environment.MorningCrownPos;
            Vector3 toStand = environment.MorningStand - eye;
            toStand.y = 0f;
            Vector3 toStandDir = toStand.sqrMagnitude > 0.001f ? toStand.normalized : Vector3.forward;

            if (_morningRiseStep == 1)
            {
                Vector3 pos = eye + Vector3.up * 0.14f;
                Vector3 look = Vector3.Lerp(environment.MorningBedLook, crown, 0.35f);
                StartCoroutine(NudgeBedCamera(pos, Quaternion.LookRotation((look - pos).normalized), 1.1f));
                _hud.ShowSubtitle(Inner("Yıllarca taşıdığım sorumluluklar... Devletin yükü, halkın bakışları, babamın bıraktığı o büyük gölge..."), 4.8f);
                _hud.SetPrompt(GameInput.Hint("[E]  Doğrulmaya çalış  (2 / 3)", "[X]  Doğrulmaya çalış  (2 / 3)"));
                _hud.SetVignetteTarget(0.45f);
            }
            else if (_morningRiseStep == 2)
            {
                Vector3 pos = eye + Vector3.up * 0.42f + toStandDir * 0.25f;
                Vector3 look = Vector3.Lerp(environment.MorningBedLook, crown, 0.8f);
                StartCoroutine(NudgeBedCamera(pos, Quaternion.LookRotation((look - pos).normalized), 1.2f));
                _hud.ShowSubtitle(Inner("Babamın mirasına gerçekten layık olabildim mi? Yoksa hâlâ onun izinde koşan o çocuk muyum?"), 4.8f);
                _hud.SetPrompt(GameInput.Hint("[E]  Yataktan kalk  (3 / 3)", "[X]  Yataktan kalk  (3 / 3)"));
                _hud.SetVignetteTarget(0.35f);
            }
            else
            {
                _hud.SetPrompt(null);
                StartCoroutine(FinishMorningAwakeningRoutine());
            }
        }

        private IEnumerator NudgeBedCamera(Vector3 targetPos, Quaternion targetRot, float duration)
        {
            _isTransitioning = true;
            Vector3 sPos = mainCamera.transform.position;
            Quaternion sRot = mainCamera.transform.rotation;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                mainCamera.transform.position = Vector3.Lerp(sPos, targetPos, k);
                mainCamera.transform.rotation = Quaternion.Slerp(sRot, targetRot, k);
                yield return null;
            }
            _isTransitioning = false;
        }

        private IEnumerator FinishMorningAwakeningRoutine()
        {
            _act = ParkourAct.Act5_Complete;
            _isTransitioning = true;
            ObjectiveHUD.Hide();

            Vector3 sPos = mainCamera.transform.position;
            Quaternion sRot = mainCamera.transform.rotation;
            Vector3 standCamPos = environment.MorningStand + new Vector3(0f, EyeHeight, 0f);
            Quaternion standRot = Quaternion.LookRotation((environment.MorningCrownPos - standCamPos).normalized);

            float t = 0f;
            while (t < 1.8f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.8f));
                // Ağır kalkış: önce yükselir, sonra öne adım
                Vector3 p = Vector3.Lerp(sPos, standCamPos, k);
                p.y = Mathf.Lerp(sPos.y, standCamPos.y, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.4f)));
                mainCamera.transform.position = p;
                mainCamera.transform.rotation = Quaternion.Slerp(sRot, standRot, k);
                yield return null;
            }

            PlaySfx("morning_chime", 0.5f);
            _hud.ShowSubtitle(Inner("Sonunda ayağa kalktım... Taç orada, yeni günün ışığında bekliyor. Ne kadar ağır olursa olsun bu miras artık benim."), 5f);
            yield return new WaitForSeconds(5.2f);

            _hud.HideSubtitle();
            _hud.SetVignetteTarget(0.6f);
            _hud.ShowCaption("Mirasın Ağırlığı",
                "Çocukluğunun ahırından, talimhanesinden ve çöken geçitlerden geçip taht salonunda kendi korkularınla yüzleştin.\n" +
                "<i>Sabah uzun süre yataktan kalkamadın; yıllardır taşıdığın sorumlulukları ve babanın mirasına layık olup olmadığını düşündün.</i>");
            yield return new WaitForSeconds(2.5f);

            ObjectiveHUD.Set("Rüya sona erdi",
                GameInput.Hint("[E] Rüya Alemine dön  •  [R] Baştan başla", "[X] Rüya Alemine dön  •  [Y] Baştan başla"));
            ObjectiveHUD.Show();
            UnlockCursor();
            _isTransitioning = false;
        }

        private void UpdateBirds(float dt)
        {
            _birdTimer -= dt;
            if (_birdTimer > 0f) return;
            _birdTimer = 3.5f + Random.value * 4f;
            if (_sfxSource != null)
            {
                _sfxSource.pitch = 0.9f + Random.value * 0.25f;
                PlaySfx("birds", 0.22f);
                _sfxSource.pitch = 1f;
            }
        }

        // ==================================================================
        // Kamera / atmosfer
        // ==================================================================

        private void SyncCamera()
        {
            if (mainCamera == null) return;
            float dt = Time.deltaTime;

            // Yürüme efekti: FirstPersonController ile aynı eğri. Dikey iniş adım frekansında (tepe geniş, basış kısa ama yumuşak),
            // yana salınım adım çiftinin frekansında ve çok küçük; yatma yok.
            float b = _bobBlend;
            float k = b < 1f ? b * b * (3f - 2f * b) : b;
            float s = Mathf.Sin(_headBobPhase);
            s *= s;
            float bobY = ((1f - (1f - s) * (1f - s)) - 0.625f) * HeadBobAmount * k;
            float sway = Mathf.Sin(_headBobPhase) * HeadSwayAmount * Mathf.Min(k, 1f);

            // İnişte kısa, yaylı çökme
            _landDipVel += (-_landDip * 140f - _landDipVel * 18f) * dt;
            _landDip += _landDipVel * dt;
            _landDip = Mathf.Clamp(_landDip, -0.12f, 0.05f);

            Vector3 shake = Vector3.zero;
            if (_cameraShake > 0f)
            {
                _cameraShake = Mathf.Max(0f, _cameraShake - dt * 1.8f);
                shake = new Vector3((Random.value - 0.5f) * _cameraShake * 0.2f, (Random.value - 0.5f) * _cameraShake * 0.2f, 0f);
            }

            Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
            mainCamera.transform.position = _playerPos + yawRot * new Vector3(sway, EyeHeight + bobY + _landDip, 0f) + shake;
            mainCamera.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }

        /// <summary>voidFactor 0 = rüya, 1 = taht salonu kaybolmuş (her şey koyulaşır).</summary>
        private void ApplyNightAtmosphere(float voidFactor)
        {
            Color fog = Color.Lerp(FatherShadowParkourEnvironment.NightFog, new Color(0.016f, 0.012f, 0.028f, 1f), voidFactor);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = Mathf.Lerp(0.032f, 0.05f, voidFactor);
            RenderSettings.reflectionIntensity = 0.08f;   // keçe yansıtmaz
            // Keçe ışığı emer: rüya ortamı biraz açık (lifler seçilsin), alt yüzler çamurlaşmasın diye yer tonu kaldırıldı.
            LocationAtmosphere.SetAmbient(Color.Lerp(FatherShadowParkourEnvironment.NightAmbient * 1.15f,
                FatherShadowParkourEnvironment.NightAmbient * 0.5f, voidFactor), 1.4f, 0.52f);

            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = fog;

            if (_moon != null)
            {
                _moon.enabled = true;
                _moon.color = new Color(0.48f, 0.52f, 0.92f, 1f);
                _moon.intensity = Mathf.Lerp(0.16f, 0.05f, voidFactor);
                _moon.transform.rotation = Quaternion.Euler(38f, 160f, 0f);
            }
        }

        private void ApplyMorningAtmosphere()
        {
            Color haze = new Color(0.86f, 0.82f, 0.74f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = haze;
            RenderSettings.fogDensity = 0.01f;
            RenderSettings.reflectionIntensity = 0.08f;   // keçe yansıtmaz
            LocationAtmosphere.SetAmbient(new Color(0.41f, 0.36f, 0.30f, 1f), 1.32f, 0.56f);   // keçe sabahı: açık, sıcak
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = haze;
            if (_moon != null)
            {
                _moon.color = new Color(1f, 0.9f, 0.74f, 1f);
                _moon.intensity = 0.5f;
                _moon.transform.rotation = Quaternion.Euler(28f, -60f, 0f);
            }
            SetPostFx(true);
        }

        // ==================================================================
        // Yardımcılar
        // ==================================================================

        private static string Inner(string text)
        {
            return "<i><color=#BFB6C8>" + text + "</color></i>";
        }

        private void LeaveToHub()
        {
            UnlockCursor();
            MiniGameSession.ReturnToHub();
        }

        private static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void PlaySfx(string key, float volume)
        {
            if (_sfxSource == null) return;
            AudioClip clip = FatherShadowParkourAudio.GetClip(key);
            if (clip != null) _sfxSource.PlayOneShot(clip, volume);
        }

        /// <summary>Kaynağa uzaklıkla sönen tek seferlik ses (uzaktaki zeminler / kirişler kulağı doldurmasın).</summary>
        private void PlaySfxAt(string key, float volume, Vector3 source)
        {
            float d = Vector3.Distance(_playerPos, source);
            float k = Mathf.Clamp01(1f - (d - 3f) / 18f);
            if (k <= 0.02f) return;
            PlaySfx(key, volume * k);
        }
    }
}
