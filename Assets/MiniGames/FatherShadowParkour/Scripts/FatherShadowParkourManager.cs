using System.Collections;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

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

    public class FatherShadowParkourManager : MonoBehaviour
    {
        private const string SpeakerThought = "<color=#B9C8FF><i>Şehzade (içinden)</i></color>\n";
        private const string SpeakerFather = "<color=#F5D28B><b>Sultan Baba (Yankı)</b></color>\n";

        private const float EyeHeight = 1.66f;
        private const float WalkSpeed = 6.2f;
        private const float SprintSpeed = 8.8f;
        private const float JumpVelocity = 8.8f;
        private const float Gravity = 21.5f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public FatherShadowParkourEnvironment environment;
        public Camera mainCamera;

        private AudioSource _sfxSource;
        private TrainingHUDRefs _hud;

        // Yalın'ın HUD diliyle uyumlu ortak sinematik öğeler
        private Image _crosshairDot;
        private TextMeshProUGUI _centerPromptText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private float _subtitleTimer;
        private Image _fadeImage;
        private Color _fadeColor = Color.black;

        // Özel 3B Birinci Şahıs Parkur Motoru
        private Vector3 _playerPos;
        private float _yaw;
        private float _pitch;
        private float _velY;
        private bool _isGrounded;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _headBobPhase;
        private float _bobBlend;
        private float _stumbleTimer;
        private float _cameraShake;
        private bool _isClimbing;
        private float _climbStepSoundTimer;

        // Oyun Akışı
        private ParkourAct _act = ParkourAct.Act1_ParkourChase;
        private bool _isTransitioning;
        private int _currentZone;
        private int _fallsCount;
        private bool _wallDissolveAudioPlayed;
        private int _morningRiseStep;

        private void Start()
        {
            BuildEnvironmentIfNeeded();
            SetupCameraAndAudio();
            BuildHUD();

            MissionBriefing.Show(
                "BABANIN İZİNDE — PARKUR",
                "Rüyamızda babamızın gölgesini kaybetmeden peşinden ilerliyoruz. Çocukluğumuzun ahırından, talimhanesinden ve çöken geçitlerden aşarak taht salonuna ulaş.",
                new[]
                {
                    "Babamızın altın gölgesini takip et: [WASD] + [Shift] ile koş, [Space] ile çöken zeminlerden atla.",
                    "Altın tutamaklı duvarlara yaklaşınca [W] veya [Space] basılı tutarak yukarı tırman.",
                    "Dar geçitlerde dengeni koru; zeminde kırmızı halka beliren düşen engellerden kaç.",
                    "Taht salonuna ulaştığında tahtta oturan babana yaklaş ve sabah uyandığında yataktan doğrulmaya çalış."
                },
                "Koş: WASD + Shift  •  Atla / Tırman: Space  •  Bak: Fare  •  Etkileşim: E  •  [H] Kart  •  [Tab] Çıkış");

            StartNewGame();
        }

        public void BuildEnvironmentIfNeeded()
        {
            if (environment == null) environment = FindFirstObjectByType<FatherShadowParkourEnvironment>();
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
            mainCamera.fieldOfView = 66f;

            _sfxSource = GetComponent<AudioSource>();
            if (_sfxSource == null) _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
        }

        private void BuildHUD()
        {
            _hud = TrainingHUDBuilder.BuildHUD(
                "Babanın İzinde — Parkur",
                "WASD + Shift: Koş  •  Space: Atla / Tırman  •  Fare: Bak  •  E: Etkileşim  •  R: Yeniden  •  H: Kart  •  Tab: Rüya Alemi",
                "Rüya Alemi [Tab]",
                StartNewGame,
                () => MiniGameSession.ReturnToHub());

            ObjectiveHUD.TopOffset = 96f;

            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", _hud.RootRect,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.55f));
            _crosshairDot = dot.GetComponent<Image>();
            _crosshairDot.raycastTarget = false;

            _centerPromptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", _hud.RootRect, "", 36f, FontStyles.Bold,
                new Color(1f, 0.93f, 0.72f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(960f, 64f));
            _centerPromptText.gameObject.SetActive(false);

            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 92f), new Vector2(1300f, 160f), new Color(0.03f, 0.03f, 0.05f, 0.80f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;

            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 30f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(32f, 14f, 32f, 14f);
            _subtitleText.lineSpacing = 8f;
            _subtitlePanel.SetActive(false);

            RectTransform fadeRt = TrainingHUDBuilder.CreatePanel(
                "ScreenFade", _hud.RootRect, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fadeRt.GetComponent<Image>();
            _fadeImage.raycastTarget = false;
        }

        public void StartNewGame()
        {
            StopAllCoroutines();
            _isTransitioning = false;
            _currentZone = 0;
            _fallsCount = 0;
            _wallDissolveAudioPlayed = false;
            _morningRiseStep = 0;
            _stumbleTimer = 0f;
            _cameraShake = 0f;
            _isClimbing = false;

            environment.ResetAllDynamicState();
            SetFade(Color.black, 0f);

            _act = ParkourAct.Act1_ParkourChase;
            SetAtmosphere(isMorning: false, voidFactor: 0f);
            _hud.SummaryPanel.SetActive(false);
            _subtitlePanel.SetActive(false);
            _crosshairDot.enabled = true;
            SetCenterPrompt(null);

            RespawnAtZone(0, playAudio: false);
            ObjectiveHUD.Set("Babanın izini kaybetmeden ilerle", "1. Bölge — Çocukluk Ahırı");
            ShowSubtitle(SpeakerThought + "Babam ileride... Çocukluğumun ahırından geçiyoruz. Onu gözden kaybetmeden peşinden gitmeliyim!", 4.4f);
            UpdateHUD();
        }

        private void RespawnAtZone(int zoneIdx, bool playAudio)
        {
            ZoneCheckpoint cp = environment.Checkpoints[Mathf.Clamp(zoneIdx, 0, environment.Checkpoints.Count - 1)];
            _playerPos = cp.SpawnPos;
            _yaw = cp.SpawnYaw;
            _pitch = 0f;
            _velY = 0f;
            _isGrounded = true;
            _isClimbing = false;
            _stumbleTimer = 0f;
            SyncCameraImmediate();

            if (playAudio) PlaySfx("stumble", 0.72f);
        }

        private void Update()
        {
            if (MissionBriefing.BlocksInput) return;

            HandleGlobalShortcuts();
            UpdateSubtitleTimer();

            if (_isTransitioning) return;

            float dt = Time.deltaTime;
            UpdateCrumblingPlatforms(dt);
            UpdateFallingHazards(dt);

            switch (_act)
            {
                case ParkourAct.Act1_ParkourChase:
                    UpdateLookInput(dt);
                    UpdateParkourMovement(dt);
                    UpdateFatherGuidePosition(dt);
                    CheckZoneProgression();
                    UpdateHUD();
                    break;

                case ParkourAct.Act2_ThroneApproach:
                    UpdateLookInput(dt);
                    UpdateParkourMovement(dt);
                    UpdateThroneHallApproach();
                    UpdateHUD();
                    break;

                case ParkourAct.Act4_MorningBed:
                    UpdateMorningBedInteraction(dt);
                    break;
            }
        }

        private void HandleGlobalShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.rKey.wasPressedThisFrame) StartNewGame();
            else if (kb.tabKey.wasPressedThisFrame) MiniGameSession.ReturnToHub();
            else if (kb.escapeKey.wasPressedThisFrame) UnlockCursor();
        }

        private void UpdateLookInput(float dt)
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUI)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }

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

        private void UpdateParkourMovement(float dt)
        {
            Keyboard kb = Keyboard.current;
            Vector2 moveIn = GameInput.Move;
            bool sprintHeld = GameInput.SprintHeld;
            if (GameInput.JumpPressed) _jumpBufferTimer = 0.14f;
            else _jumpBufferTimer = Mathf.Max(0f, _jumpBufferTimer - dt);

            if (_stumbleTimer > 0f) _stumbleTimer = Mathf.Max(0f, _stumbleTimer - dt);

            // 1) Tırmanma Duvarı Kontrolü
            ClimbWall activeWall = FindNearbyClimbWall(_playerPos);
            bool climbInput = (kb != null && (kb.wKey.isPressed || kb.spaceKey.isPressed || kb.upArrowKey.isPressed)) || moveIn.y > 0.35f;

            if (activeWall != null)
            {
                SetCenterPrompt("[W / Space]  Duvara tırman");
                if (climbInput)
                {
                    _isClimbing = true;
                    _velY = 0f;
                    _playerPos.y += 4.3f * dt;
                    _playerPos.z = Mathf.MoveTowards(_playerPos.z, activeWall.FaceZ - 0.55f, 6f * dt);

                    _climbStepSoundTimer -= dt;
                    if (_climbStepSoundTimer <= 0f)
                    {
                        _climbStepSoundTimer = 0.30f;
                        PlaySfx("climb_step", 0.75f);
                    }

                    if (_playerPos.y >= activeWall.TopY - 0.15f)
                    {
                        _playerPos = activeWall.TopLandingPos;
                        _isClimbing = false;
                        _isGrounded = true;
                        _velY = 0f;
                        SetCenterPrompt(null);
                    }
                    SyncCameraImmediate();
                    return;
                }
            }
            else if (_act == ParkourAct.Act1_ParkourChase)
            {
                SetCenterPrompt(null);
            }
            _isClimbing = false;

            // 2) Yatay Hareket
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

            // Duvar yüzlerinden ileri geçmeyi engelle (tırmanmadan içinden geçilmesin)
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

            // Taht salonundayken yan duvarları aşma
            if (_act == ParkourAct.Act2_ThroneApproach)
            {
                nextPos.x = Mathf.Clamp(nextPos.x, -9.8f, 9.8f);
                nextPos.z = Mathf.Clamp(nextPos.z, 118.0f, 141.0f);
            }

            // 3) Zıplama + Coyote Time + Yerçekimi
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
            nextPos.y += _velY * dt;

            // 4) Platform Yüzey Çarpışma Kontrolü (Çöken + Sağlam + Dar Köprü)
            bool landed = false;
            for (int i = 0; i < environment.Platforms.Count; i++)
            {
                ParkourPlatform plat = environment.Platforms[i];
                if (plat.CrumbleState == 2) continue; // Çökmüş zemin tutmaz!

                bool insideXZ =
                    Mathf.Abs(nextPos.x - plat.Center.x) <= plat.HalfExtents.x + 0.32f &&
                    Mathf.Abs(nextPos.z - plat.Center.z) <= plat.HalfExtents.z + 0.32f;

                if (insideXZ && _velY <= 0f && prevY >= plat.TopY - 0.55f && nextPos.y <= plat.TopY + 0.08f)
                {
                    nextPos.y = plat.TopY;
                    _velY = 0f;
                    landed = true;

                    if (plat.Kind == PlatformKind.Crumbling && plat.CrumbleState == 0)
                    {
                        plat.CrumbleState = 1;
                        plat.CrumbleTimer = 0.90f;
                        PlaySfx("crumble_warn", 0.80f);
                    }
                    break;
                }
            }
            _isGrounded = landed;
            _playerPos = nextPos;

            // 5) Kafa sallanması (FirstPersonController hissiyatı)
            float targetBob = (_isGrounded && moveMag > 0.05f) ? 1f : 0f;
            _bobBlend = Mathf.MoveTowards(_bobBlend, targetBob, dt * 8f);
            if (_bobBlend > 0.01f) _headBobPhase += dt * (sprintHeld ? 11.2f : 8.2f);
            SyncCameraImmediate();

            // 6) Boşluğa düştüyse aktif bölge checkpointinden anında devam
            float minSafeY = _currentZone == 0 ? -5.5f : (_currentZone == 1 ? -1.5f : 3.0f);
            if (_playerPos.y < minSafeY)
            {
                _fallsCount++;
                RespawnAtZone(_currentZone, playAudio: true);
                ShowSubtitle(SpeakerThought + "Ayağım boşluğa kaydı... Kendimi toparlayıp babamın izinden devam etmeliyim.", 2.4f);
            }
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

        private void UpdateCrumblingPlatforms(float dt)
        {
            for (int i = 0; i < environment.Platforms.Count; i++)
            {
                ParkourPlatform p = environment.Platforms[i];
                if (p.Kind != PlatformKind.Crumbling || p.Visual == null) continue;

                if (p.CrumbleState == 1)
                {
                    p.CrumbleTimer -= dt;
                    float shake = 0.09f;
                    p.Visual.position = p.BasePos + new Vector3(
                        Mathf.Sin(Time.time * 48f + i) * shake,
                        Mathf.Cos(Time.time * 42f) * 0.04f,
                        Mathf.Cos(Time.time * 52f + i) * shake);

                    if (p.CrumbleTimer <= 0f)
                    {
                        p.CrumbleState = 2;
                        p.CrumbleTimer = 2.6f;
                        PlaySfx("crumble_fall", 0.72f);
                    }
                }
                else if (p.CrumbleState == 2)
                {
                    p.CrumbleTimer -= dt;
                    p.Visual.position += Vector3.down * (14f * dt);
                    if (p.CrumbleTimer <= 0f)
                    {
                        p.CrumbleState = 0;
                        p.Visual.position = p.BasePos;
                    }
                }
            }
        }

        private void UpdateFallingHazards(float dt)
        {
            for (int i = 0; i < environment.Hazards.Count; i++)
            {
                FallingHazard h = environment.Hazards[i];
                if (h.HitCooldown > 0f) h.HitCooldown = Mathf.Max(0f, h.HitCooldown - dt);

                float phase = ((Time.time + h.PhaseOffset) % h.CycleDuration) / h.CycleDuration;
                // 0.00 - 0.52: Uyarı (yukarıda asılı, yerdeki halka yanıp söner)
                // 0.52 - 0.72: Hızla düşüş
                // 0.72 - 0.88: Yerde kalış
                // 0.88 - 1.00: Yukarı çekiliş
                float y;
                bool dangerousNow = false;

                if (phase < 0.52f)
                {
                    y = h.TopY;
                    h.WasDownLastFrame = false;
                }
                else if (phase < 0.72f)
                {
                    float k = (phase - 0.52f) / 0.20f;
                    y = Mathf.Lerp(h.TopY, h.GroundY + 0.68f, k * k);
                    if (k > 0.68f) dangerousNow = true;
                }
                else if (phase < 0.88f)
                {
                    y = h.GroundY + 0.68f;
                    dangerousNow = true;
                    if (!h.WasDownLastFrame)
                    {
                        h.WasDownLastFrame = true;
                        float dist = Vector3.Distance(_playerPos, h.DropCenter);
                        if (dist < 18f) PlaySfx("debris_fall", Mathf.Lerp(0.65f, 0.15f, dist / 18f));
                    }
                }
                else
                {
                    float k = (phase - 0.88f) / 0.12f;
                    y = Mathf.Lerp(h.GroundY + 0.68f, h.TopY, k);
                    h.WasDownLastFrame = false;
                }

                if (h.FallingBody != null)
                {
                    h.FallingBody.position = new Vector3(h.DropCenter.x, y, h.DropCenter.z);
                }

                if (h.WarningRing != null)
                {
                    float pulse = phase < 0.52f ? (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 10f))) : 1f;
                    h.WarningRing.material.color = new Color(0.95f * pulse, 0.20f, 0.14f, 1f);
                }

                if (dangerousNow && h.HitCooldown <= 0f && _act == ParkourAct.Act1_ParkourChase)
                {
                    float distXZ = Vector2.Distance(new Vector2(_playerPos.x, _playerPos.z), new Vector2(h.DropCenter.x, h.DropCenter.z));
                    if (distXZ < h.Radius * 0.92f && Mathf.Abs(_playerPos.y - h.GroundY) < 1.6f)
                    {
                        h.HitCooldown = 1.4f;
                        _stumbleTimer = 0.75f;
                        _cameraShake = 0.42f;
                        _playerPos.z -= 1.35f;
                        PlaySfx("stumble", 0.88f);
                        ShowSubtitle(SpeakerThought + "Düşen taş omzuma çarptı! Kırmızı halkalara dikkat etmeliyim!", 2.0f);
                    }
                }
            }
        }

        private void UpdateFatherGuidePosition(float dt)
        {
            if (environment.FatherTransform == null) return;

            // Babamız her bölgede ufukta altın siluet olarak ilerleyip bizi bekler
            Vector3 target;
            if (_playerPos.z < 20f) target = new Vector3(0f, 0.05f, 24.0f);
            else if (_playerPos.z < 38f) target = new Vector3(0f, 4.25f, 45.5f);
            else if (_playerPos.z < 64f) target = new Vector3(0f, 4.25f, 68.5f);
            else if (_playerPos.z < 85f) target = new Vector3(0f, 9.45f, 90.5f);
            else target = FatherShadowParkourEnvironment.ThroneSeatPos;

            environment.FatherTransform.position = Vector3.MoveTowards(
                environment.FatherTransform.position, target, 12f * dt);

            float hover = Mathf.Sin(Time.time * 2.2f) * 0.08f;
            Vector3 fp = environment.FatherTransform.position;
            environment.FatherTransform.position = new Vector3(fp.x, fp.y + hover * dt, fp.z);

            Vector3 lookTarget = new Vector3(_playerPos.x, environment.FatherTransform.position.y, _playerPos.z);
            environment.FatherTransform.LookAt(lookTarget);
        }

        private void CheckZoneProgression()
        {
            if (_currentZone == 0 && _playerPos.z >= 43.2f && _playerPos.y >= 3.8f)
            {
                _currentZone = 1;
                PlaySfx("checkpoint", 0.75f);
                ObjectiveHUD.Set("Babanın izini kaybetmeden ilerle", "2. Bölge — Çocukluk Talimhanesi");
                ShowSubtitle(SpeakerThought + "Çocukluğumun talimhanesi... Babam burada bana ilk kılıcımı tutmayı öğretmişti. Düşen taşlardan kaçıp peşinden gitmeliyim.", 4.5f);
            }
            else if (_currentZone == 1 && _playerPos.z >= 88.0f && _playerPos.y >= 8.8f)
            {
                _currentZone = 2;
                PlaySfx("checkpoint", 0.75f);
                ObjectiveHUD.Set("Taht salonuna ulaş", "3. Bölge — Taht Salonu Geçidi");
                ShowSubtitle(SpeakerThought + "Taht salonuna açılan dar köprü... Babam tahtın eşiğinde bekliyor. Son adımlar!", 4.2f);
            }
            else if (_playerPos.z >= 118.5f && _playerPos.y >= 8.8f)
            {
                _act = ParkourAct.Act2_ThroneApproach;
                PlaySfx("checkpoint", 0.80f);
                environment.FatherTransform.position = FatherShadowParkourEnvironment.ThroneSeatPos;
                environment.FatherTransform.LookAt(new Vector3(0f, FatherShadowParkourEnvironment.ThroneSeatPos.y, 120f));
                ObjectiveHUD.Set("Tahtta oturan babana yaklaş", "Kırmızı halıdan tahta doğru yürü");
                ShowSubtitle(SpeakerThought + "Sonunda taht salonundayım... Babam tahtta oturuyor. Ona yaklaşmalıyım.", 4.2f);
            }
        }

        private void UpdateThroneHallApproach()
        {
            // Oyuncu tahta yaklaştıkça (Z: 121 -> 136) salonun duvarları yavaşça kaybolur!
            float dissolve = Mathf.Clamp01((_playerPos.z - 121f) / 14.5f);
            environment.SetThroneWallsDissolve(dissolve);
            SetAtmosphere(isMorning: false, voidFactor: dissolve);

            if (dissolve > 0.08f && !_wallDissolveAudioPlayed)
            {
                _wallDissolveAudioPlayed = true;
                PlaySfx("wall_dissolve", 0.78f);
                ShowSubtitle(SpeakerThought + "Ne oluyor?.. Taht salonunun duvarları yavaşça kayboluyor. Sadece taht ve ben kaldık...", 4.4f);
            }

            float distToThrone = Vector2.Distance(
                new Vector2(_playerPos.x, _playerPos.z),
                new Vector2(FatherShadowParkourEnvironment.ThroneSeatPos.x, FatherShadowParkourEnvironment.ThroneSeatPos.z));

            if (distToThrone <= 6.2f)
            {
                SetCenterPrompt("[E]  Babana yaklaş");
                Keyboard kb = Keyboard.current;
                if ((kb != null && kb.eKey.wasPressedThisFrame) || distToThrone <= 3.8f)
                {
                    StartCoroutine(ThroneClimaxRoutine());
                }
            }
            else
            {
                SetCenterPrompt(null);
            }
        }

        private IEnumerator ThroneClimaxRoutine()
        {
            _act = ParkourAct.Act3_ThroneClimax;
            _isTransitioning = true;
            SetCenterPrompt(null);
            _crosshairDot.enabled = false;
            ObjectiveHUD.Hide();
            UnlockCursor();

            environment.SetThroneWallsDissolve(1f);
            SetAtmosphere(isMorning: false, voidFactor: 1f);

            // 1) Babamızın görüntüsü giderek belirsizleşiyor
            PlaySfx("father_fade", 0.85f);
            ShowSubtitle(SpeakerThought + "Baba!.. Yüzün giderek belirsizleşiyor... Sanki sisin içine karışıyorsun.", 3.6f);

            float t = 0f;
            while (t < 3.6f)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 3.6f);
                environment.SetFatherVisibility(Mathf.Lerp(1f, 0.30f, k));
                yield return null;
            }

            // 2) Kamera yavaşça tahtın üzerine geçer — kendimizi tahtta otururken buluruz!
            Vector3 startPos = mainCamera.transform.position;
            Quaternion startRot = mainCamera.transform.rotation;
            Vector3 seatCamPos = new Vector3(0f, 12.25f, 142.3f);
            Quaternion seatCamRot = Quaternion.LookRotation((new Vector3(0f, 10.6f, 120f) - seatCamPos).normalized);

            float moveT = 0f;
            while (moveT < 2.2f)
            {
                moveT += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(moveT / 2.2f));
                mainCamera.transform.position = Vector3.Lerp(startPos, seatCamPos, k);
                mainCamera.transform.rotation = Quaternion.Slerp(startRot, seatCamRot, k);
                environment.SetFatherVisibility(Mathf.Lerp(0.30f, 0f, k));
                yield return null;
            }
            environment.SetFatherVisibility(0f);

            // 3) Tahtta tek başına kalma ve içsel yüzleşme
            ShowSubtitle(SpeakerThought + "Tahtta oturan benim... Yıllardır onun bıraktığı mirası taşıyorum, ama hiçbir zaman onun kadar iyi bir hükümdar olamadım.", 4.6f);
            yield return new WaitForSeconds(4.7f);

            ShowSubtitle(SpeakerThought + "Babamın gölgesi kayboldu. Bu uçsuz bucaksız taht salonunda yalnızca ben kaldım...", 4.0f);
            yield return new WaitForSeconds(4.1f);

            ShowSubtitle(SpeakerThought + "Onun beklentilerini karşılayamama... Ona layık bir evlat ve hükümdar olamama korkusu hâlâ içimi kemiriyor.", 4.6f);
            yield return new WaitForSeconds(4.6f);

            // 4) Sakin sabah ışığına geçiş
            float fT = 0f;
            while (fT < 1.3f)
            {
                fT += Time.deltaTime;
                SetFade(new Color(0.98f, 0.96f, 0.90f), Mathf.Clamp01(fT / 1.3f));
                yield return null;
            }

            // Sabah odası — Yatakta uyanış (hemen kalkamıyoruz)
            _act = ParkourAct.Act4_MorningBed;
            SetAtmosphere(isMorning: true, voidFactor: 0f);
            PlaySfx("morning_chime", 0.72f);

            mainCamera.transform.position = FatherShadowParkourEnvironment.MorningBedEyePos;
            mainCamera.transform.rotation = Quaternion.Euler(-22f, 28f, 0f);
            _morningRiseStep = 0;

            float openT = 0f;
            while (openT < 1.4f)
            {
                openT += Time.deltaTime;
                SetFade(new Color(0.98f, 0.96f, 0.90f), 1f - Mathf.Clamp01(openT / 1.4f));
                yield return null;
            }
            SetFade(Color.white, 0f);

            _isTransitioning = false;
            ObjectiveHUD.Set("Sabah — Yatağından kalkmaya çalış", "Yılların ağırlığı omuzlarında — [E] ile doğrulmaya çalış");
            ShowSubtitle(SpeakerThought + "Sabah olmuş... Ama uzun süre yatağımdan kalkamıyorum. Göğsümde tarifi zor bir ağırlık var.", 4.5f);
            SetCenterPrompt("[E]  Yataktan doğrulmaya çalış (1 / 3)");
            UpdateHUD();
        }

        private void UpdateMorningBedInteraction(float dt)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                _morningRiseStep++;
                PlaySfx("heavy_breath", 0.85f);

                if (_morningRiseStep == 1)
                {
                    StartCoroutine(NudgeBedCamera(
                        FatherShadowParkourEnvironment.MorningBedEyePos + new Vector3(0.25f, 0.16f, 0.10f),
                        Quaternion.Euler(-12f, 38f, 0f)));
                    ShowSubtitle(SpeakerThought + "Yıllarca taşıdığım sorumluluklar... Devletin yükü, halkın bakışları, babamın bıraktığı o büyük gölge...", 4.5f);
                    SetCenterPrompt("[E]  Doğrulmaya çalış (2 / 3)");
                }
                else if (_morningRiseStep == 2)
                {
                    StartCoroutine(NudgeBedCamera(
                        FatherShadowParkourEnvironment.MorningBedEyePos + new Vector3(0.65f, 0.40f, 0.25f),
                        Quaternion.Euler(-4f, 52f, 0f)));
                    ShowSubtitle(SpeakerThought + "Babamın mirasına gerçekten layık olabildim mi? Yoksa hâlâ onun izinde koşan o çocuk muyum?", 4.6f);
                    SetCenterPrompt("[E]  Yataktan kalk (3 / 3)");
                }
                else
                {
                    StartCoroutine(FinishMorningAwakeningRoutine());
                }
            }
        }

        private IEnumerator NudgeBedCamera(Vector3 targetPos, Quaternion targetRot)
        {
            _isTransitioning = true;
            Vector3 sPos = mainCamera.transform.position;
            Quaternion sRot = mainCamera.transform.rotation;
            float t = 0f;
            while (t < 0.85f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.85f));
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
            SetCenterPrompt(null);
            ObjectiveHUD.Hide();

            Vector3 sPos = mainCamera.transform.position;
            Quaternion sRot = mainCamera.transform.rotation;
            Vector3 standCamPos = FatherShadowParkourEnvironment.MorningStandPos + new Vector3(0f, EyeHeight, 0f);
            Vector3 crownLookTarget = FatherShadowParkourEnvironment.MorningRoomCenter + new Vector3(2.8f, 1.35f, 1.8f);
            Quaternion standRot = Quaternion.LookRotation((crownLookTarget - standCamPos).normalized);

            float t = 0f;
            while (t < 1.25f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.25f));
                mainCamera.transform.position = Vector3.Lerp(sPos, standCamPos, k);
                mainCamera.transform.rotation = Quaternion.Slerp(sRot, standRot, k);
                yield return null;
            }

            PlaySfx("morning_chime", 0.78f);
            ShowSubtitle(SpeakerThought + "Sonunda ayağa kalktım... Taç orada, yeni günün ışığında bekliyor. Ne kadar ağır olursa olsun bu miras artık benim.", 4.4f);
            yield return new WaitForSeconds(4.5f);

            _subtitlePanel.SetActive(false);
            _hud.SummaryTitleText.text = "Mirasın Ağırlığı";
            _hud.SummaryTitleText.color = new Color(0.97f, 0.83f, 0.45f);
            _hud.SummaryScoreText.text = _fallsCount == 0 ? "Kusursuz Parkur" : "Parkur Tamamlandı";
            _hud.SummaryScoreText.fontSize = 34f;
            _hud.SummaryDetailsText.text =
                "Çocukluğunun ahırından, talimhanesinden ve çöken geçitlerden geçip taht salonunda kendi korkularınla yüzleştin.\n" +
                "Düşme sayısı: " + _fallsCount + "\n\n" +
                "<i>Sabah uyandığında uzun süre yataktan kalkamadın; yıllarca taşıdığın sorumlulukları ve babamızın mirasına layık olup olmadığını düşündün.</i>";
            _hud.SummaryPanel.SetActive(true);
            _isTransitioning = false;
        }

        private void SyncCameraImmediate()
        {
            if (mainCamera == null) return;

            float bobY = Mathf.Sin(_headBobPhase * 2f) * 0.045f * _bobBlend;
            float swayX = Mathf.Cos(_headBobPhase) * 0.035f * _bobBlend;
            float roll = -Mathf.Cos(_headBobPhase) * 0.9f * _bobBlend;

            Vector3 shake = Vector3.zero;
            if (_cameraShake > 0f)
            {
                _cameraShake = Mathf.Max(0f, _cameraShake - Time.deltaTime * 1.8f);
                shake = new Vector3((Random.value - 0.5f) * _cameraShake * 0.3f, (Random.value - 0.5f) * _cameraShake * 0.3f, 0f);
            }

            Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
            mainCamera.transform.position = _playerPos + new Vector3(0f, EyeHeight + bobY, 0f) + (yawRot * Vector3.right) * swayX + shake;
            mainCamera.transform.rotation = Quaternion.Euler(_pitch, _yaw, roll);
        }

        private void SetAtmosphere(bool isMorning, float voidFactor)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional) { sun = lights[i]; break; }
                }
            }

            if (isMorning)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = new Color(0.86f, 0.90f, 0.95f, 1f);
                RenderSettings.fogColor = new Color(0.90f, 0.89f, 0.84f, 1f);
                RenderSettings.fogDensity = 0.008f;
                RenderSettings.ambientIntensity = 1.15f;
                if (sun != null)
                {
                    sun.color = new Color(1.0f, 0.94f, 0.80f);
                    sun.intensity = 1.35f;
                }
            }
            else
            {
                Color dreamBg = Color.Lerp(new Color(0.09f, 0.07f, 0.15f, 1f), new Color(0.02f, 0.02f, 0.04f, 1f), voidFactor);
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = dreamBg;
                RenderSettings.fogColor = Color.Lerp(new Color(0.12f, 0.09f, 0.18f, 1f), new Color(0.02f, 0.02f, 0.04f, 1f), voidFactor);
                RenderSettings.fogDensity = Mathf.Lerp(0.018f, 0.030f, voidFactor);
                RenderSettings.ambientIntensity = Mathf.Lerp(0.62f, 0.28f, voidFactor);
                if (sun != null)
                {
                    sun.color = Color.Lerp(new Color(0.86f, 0.72f, 0.56f), new Color(0.42f, 0.36f, 0.48f), voidFactor);
                    sun.intensity = Mathf.Lerp(0.75f, 0.38f, voidFactor);
                }
            }
        }

        private void UpdateHUD()
        {
            if (_hud == null) return;
            if (_act == ParkourAct.Act1_ParkourChase)
            {
                float rem = Mathf.Max(0f, 118.5f - _playerPos.z);
                string zoneLabel = _currentZone == 0 ? "1. Çocukluk Ahırı" : (_currentZone == 1 ? "2. Talimhane" : "3. Taht Geçidi");
                _hud.ScoreText.text = "Taht Salonuna: " + Mathf.CeilToInt(rem) + " m";
                _hud.AttemptsText.text = zoneLabel;
                _hud.HistoryText.text = Cursor.lockState == CursorLockMode.Locked ? "Fare kilitli (Esc ile aç)" : "Etrafa bakmak için ekrana tıkla";
            }
            else if (_act == ParkourAct.Act2_ThroneApproach || _act == ParkourAct.Act3_ThroneClimax)
            {
                _hud.ScoreText.text = "Taht Salonu";
                _hud.AttemptsText.text = "Babanın Huzuru";
                _hud.HistoryText.text = "";
            }
            else
            {
                _hud.ScoreText.text = "Sabah — Saray Odası";
                _hud.AttemptsText.text = "Uyanış";
                _hud.HistoryText.text = "";
            }
        }

        private void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void SetCenterPrompt(string text)
        {
            if (_centerPromptText == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show) _centerPromptText.text = text;
            if (_centerPromptText.gameObject.activeSelf != show) _centerPromptText.gameObject.SetActive(show);
        }

        private void ShowSubtitle(string text, float seconds)
        {
            if (_subtitleText == null || _subtitlePanel == null) return;
            _subtitleText.text = text;
            _subtitlePanel.SetActive(true);
            _subtitleTimer = seconds;
        }

        private void UpdateSubtitleTimer()
        {
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= Time.deltaTime;
                if (_subtitleTimer <= 0f && _subtitlePanel != null) _subtitlePanel.SetActive(false);
            }
        }

        private void SetFade(Color color, float alpha)
        {
            _fadeColor = color;
            if (_fadeImage != null) _fadeImage.color = new Color(_fadeColor.r, _fadeColor.g, _fadeColor.b, Mathf.Clamp01(alpha));
        }

        private void PlaySfx(string key, float volume)
        {
            if (_sfxSource == null) return;
            AudioClip clip = FatherShadowParkourAudio.GetClip(key);
            if (clip != null) _sfxSource.PlayOneShot(clip, volume);
        }
    }
}
