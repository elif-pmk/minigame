using System.Collections;
using System.Text;
using TMPro;
using Game.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MiniGames.BoarChase
{
    public class BoarChaseManager : MonoBehaviour
    {
        public const string ArcherySceneName = "ArcheryTraining_Scene";
        public const string RescuedByBrotherPrefKey = "boarchase_rescued_by_brother";

        private static readonly string[] NearMissMessages =
        {
            "Azı dişleri tam sırtından sıyırdı — kıl payı kaçtın!",
            "Sıcak hırıltısı ensende... son salisede yana savruldun!",
            "Domuz az kalsın tosluyordu, köklere takılıp sendeledi!",
            "Sisin içinde toynakları topuğuna değdi ama yakalayamadı!"
        };

        [Header("Birinci Şahıs (FPS) Manuel Koşu Ayarları")]
        public float eyeHeight = 1.66f;
        public float walkSpeed = 6.2f;
        public float sprintSpeed = 10.6f;
        public float mouseSensitivity = 0.16f;
        public float keyboardTurnSpeed = 110f;
        public float jumpVelocity = 8.4f;
        public float gravity = 23f;

        [Header("Yaban Domuzu (Asla Yakalayamaz — Açık Orman Takibi)")]
        [Tooltip("False iken yaban domuzu oyuncuyu asla yakalayamaz; kıl payı sıyırarak gerilimi zirvede tutar.")]
        public bool boarCanCatchPlayer = false;
        public float boarCatchFloorDistance = 1.62f;
        public float boarBaseSpeed = 7.8f;
        public float boarLungeBonusSpeed = 3.2f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public ForestChaseTrack forestTrack;
        public ForestRunnerVisual runner;
        public WildBoarChaser boar;
        public Camera mainCamera;
        [Tooltip("Boşsa çalışma zamanında otomatik eklenir. Zamanlama ayarları bu bileşenin üzerindedir.")]
        public BoarChaseBrotherArcher brotherArcher;

        [Header("Ağabeyin Kurtarışı (Bitiş Sahnesi)")]
        [Tooltip("İsabetten kaç saniye sonra kamera yumuşakça ağabeye dönmeye başlar.")]
        public float brotherCameraTurnDelay = 0.5f;
        public float brotherCameraTurnSpeed = 2.4f;

        private AudioSource _sfxSource;
        private AudioSource _ambientSource;
        private AudioSource _heartbeatSource;
        private TrainingHUDRefs _hud;

        // Gerilim & Dayanıklılık HUD Elemanları
        private Image _vignetteTop;
        private Image _vignetteBottom;
        private Image _vignetteLeft;
        private Image _vignetteRight;
        private Image _dangerFlashOverlay;
        private Image _staminaFill;
        private TextMeshProUGUI _statusCueText;
        private GameObject _bottomWidget;

        // Oyun Durumu
        private bool _escapedToShelter;
        private float _elapsed;
        private int _runSeed = 42;
        private int _nearMissCount;
        private bool _brotherRescued;
        private float _rescueOutroTimer;
        private float _rescueElapsed;
        private float _initialShelterDist = 1f;
        private Vector3 _lastMoveDir;

        // Oyuncu 3D FPS Fiziği (Tamamen Manuel WASD / Yön Tuşları)
        private Vector3 _playerPos;
        private float _playerVelY;
        private float _playerYaw;
        private float _playerPitch;
        private float _playerMoveSpeed;
        private float _stamina = 1f;
        private float _stumbleTimer;
        private float _adrenalineTimer;

        // Kamera Salınımı & Arkaya Bakış
        private float _glanceBlend;
        private float _headBobPhase;
        private float _cameraShake;
        private float _dangerFlashAlpha;

        // Yaban Domuzu Açık Orman Takibi
        private Vector3 _boarPos;
        private float _boarSpeed;
        private float _nextLungeTimer;
        private float _lungeActiveTimer;
        private float _nearMissRecoilTimer;
        private float _nearMissCooldown;
        private bool _introGruntPlayed;

        // Ses Zamanlayıcıları
        private float _footstepTimer;
        private float _hoofbeatTimer;
        private float _heartbeatTimer;
        private float _breathTimer;
        private float _feedbackTimer;

        // Zorlanan oyuncu için kademeli kolaylaştırma (0 = yok, 3 = en kolay).
        // Kovalamaca kaybedilemez (domuz yakalayamaz, ağabey kurtarır); kolaylık, oyuncunun kuleye
        // kendi başına ulaşabilmesi içindir. Ağabeyin zamanlaması (anlatı) değiştirilmez.
        private const int MaxAssistLevel = 3;
        private static readonly float[] BoarSpeedByLevel = { 1f, 0.9f, 0.8f, 0.7f };
        private static readonly float[] StaminaDrainByLevel = { 1f, 0.7f, 0.45f, 0.25f };
        private int _assistLevel;
        private bool _hasChased;
        private bool _gameStarted;
        private int _objectiveState = -1;
        private string _lastObjectiveDetail;

        private IEnumerator Start()
        {
            _storyMode = ConsumeStoryFlag();
            ConfigureMorningForestAtmosphere();
            BuildSceneHierarchyIfNeeded();
            SetupFpsCamera();
            SetupAudio();
            BuildChaseHUD();
            SetupBrotherArcher();
            ObjectiveHUD.TopOffset = 100f; // TrainingHUDBuilder üst çubuğunun altına
            StartNewChase();
            UpdateFpsCamera(0f); // kart açıkken arka planda doğru açı görünsün
            UpdateHUD(0f);

            yield return MissionBriefing.ShowAndWait(
                "YABAN DOMUZU KOVALAMACASI",
                "Sabah ormanında öfkeli bir yaban domuzu peşinde. Kaçman gerek!",
                new[]
                {
                    "Ağaçların arasından ahşap kuleye doğru koş. Kulenin yönü sol üstteki GÖREV panelinde ve alttaki çubukta yazar.",
                    "Domuz yaklaşınca depar at; nefes çubuğu bitince yavaşlarsın, koşmayı bırakınca dolar.",
                    "Devrilmiş kütüklerin üstünden zıpla, yoksa takılıp sendelersin.",
                    "Domuzun ne kadar yakın olduğunu görmek için arkana bakabilirsin."
                },
                GameInput.Hint(
                    "Koş: WASD  •  Bak: Fare (ekrana tıkla)  •  Depar: Shift  •  Zıpla: Space  •  Arkana bak: Sağ tık  •  Yeniden: R  •  Çıkış: Tab",
                    "Koş: Sol çubuk  •  Bak: Sağ çubuk  •  Depar: L3 ya da B  •  Zıpla: A  •  Arkana bak: LT  •  Yeniden: Y  •  Çıkış: View"));

            _gameStarted = true;
            if (!GameInput.UsingGamepad)
            {
                // Devam Et'e basınca doğrudan fareyle bakılabilsin
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void SetupBrotherArcher()
        {
            if (brotherArcher == null)
            {
                brotherArcher = FindFirstObjectByType<BoarChaseBrotherArcher>();
            }
            if (brotherArcher == null)
            {
                GameObject brotherGo = new GameObject("BrotherArcher");
                brotherGo.transform.SetParent(transform, false);
                brotherArcher = brotherGo.AddComponent<BoarChaseBrotherArcher>();
            }
            brotherArcher.Init(
                this,
                _hud != null ? _hud.RootRect : null,
                forestTrack,
                boar,
                mainCamera != null ? mainCamera.transform : null);
        }

        private void ConfigureMorningForestAtmosphere()
        {
            // Doğal, ışıksız, sisli erken sabah ormanı (sadece sabah güneşi + sabah sisi)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.70f, 0.77f, 0.73f, 1f);
            RenderSettings.fogDensity = 0.025f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.78f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.50f, 0.44f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.22f, 0.16f, 1f);
            RenderSettings.ambientIntensity = 1.0f;

            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional)
                    {
                        sun = lights[i];
                        break;
                    }
                }
            }
            if (sun != null)
            {
                sun.color = new Color(1.0f, 0.93f, 0.79f);
                sun.intensity = 1.25f;
                sun.transform.rotation = Quaternion.Euler(22f, 38f, 0f);
            }
        }

        public void BuildSceneHierarchyIfNeeded()
        {
            if (forestTrack == null)
            {
                forestTrack = FindFirstObjectByType<ForestChaseTrack>();
            }
            if (forestTrack == null)
            {
                GameObject trackGo = new GameObject("ForestChaseTrack");
                trackGo.transform.SetParent(transform, false);
                forestTrack = trackGo.AddComponent<ForestChaseTrack>();
            }
            forestTrack.BuildForestIfNeeded(_runSeed);

            if (runner == null)
            {
                runner = FindFirstObjectByType<ForestRunnerVisual>();
            }
            if (runner != null)
            {
                runner.gameObject.SetActive(false);
            }

            if (boar == null)
            {
                boar = FindFirstObjectByType<WildBoarChaser>();
            }
            if (boar == null)
            {
                GameObject boarGo = new GameObject("WildBoar");
                boarGo.transform.SetParent(transform, false);
                boar = boarGo.AddComponent<WildBoarChaser>();
            }
            boar.BuildVisualsIfNeeded();
        }

        private void SetupFpsCamera()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            mainCamera.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color(0.70f, 0.77f, 0.73f, 1f);
            mainCamera.fieldOfView = 68f;
            mainCamera.nearClipPlane = 0.08f;
            mainCamera.farClipPlane = 140f;

            Transform existingFlash = mainCamera.transform.Find("PlayerFlashlight");
            if (existingFlash != null)
            {
                Destroy(existingFlash.gameObject);
            }
        }

        private void SetupAudio()
        {
            AudioSource[] sources = GetComponents<AudioSource>();
            while (sources.Length < 3)
            {
                gameObject.AddComponent<AudioSource>();
                sources = GetComponents<AudioSource>();
            }

            _sfxSource = sources[0];
            _ambientSource = sources[1];
            _heartbeatSource = sources[2];

            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _heartbeatSource.playOnAwake = false;
            _heartbeatSource.spatialBlend = 0f;

            _ambientSource.clip = BoarChaseAudio.GetClip("forest_wind");
            _ambientSource.loop = true;
            _ambientSource.volume = 0.36f;
            _ambientSource.spatialBlend = 0f;
            if (_ambientSource.clip != null && !_ambientSource.isPlaying)
            {
                _ambientSource.Play();
            }
        }

        private void BuildChaseHUD()
        {
            _hud = TrainingHUDBuilder.BuildHUD(
                "VAHŞİ ORMANDA YABAN DOMUZU KOVALAMACASI (FPS)",
                "WASD / Sol Çubuk: Koş  •  Fare / Sağ Çubuk: Bak  •  Shift / L3: Depar  •  Space / A: Zıpla  •  Sağ Tık / LT: Arkana Bak  •  R / Y: Yeniden  •  Tab / View: Çıkış",
                "Ana Dünyaya Dön [Tab / View]",
                StartNewChase,
                ReturnToMainWorld);

            _vignetteTop = CreateVignetteEdge("Vig_Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 130f));
            _vignetteBottom = CreateVignetteEdge("Vig_Bot", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 140f));
            _vignetteLeft = CreateVignetteEdge("Vig_Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(120f, 0f));
            _vignetteRight = CreateVignetteEdge("Vig_Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(120f, 0f));

            RectTransform flashRt = TrainingHUDBuilder.CreatePanel(
                "NearMissFlash",
                _hud.RootRect,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.75f, 0.04f, 0.04f, 0f));
            _dangerFlashOverlay = flashRt.GetComponent<Image>();
            _dangerFlashOverlay.raycastTarget = false;
            flashRt.SetAsFirstSibling();

            // Alt Nefes & Durum Çubuğu (yol yok, sadece serbest orman dayanıklılığı)
            RectTransform bottomWidget = TrainingHUDBuilder.CreatePanel(
                "ChaseBottomWidgets",
                _hud.RootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 74f),
                new Vector2(620f, 80f),
                new Color(0.05f, 0.07f, 0.06f, 0.78f));
            _bottomWidget = bottomWidget.gameObject;

            _statusCueText = TrainingHUDBuilder.CreateText(
                "StatusCue",
                bottomWidget,
                "Ekrana tıkla: Fare ile etrafa bak (Esc: Çık)  •  Sağ Tık / LT: Arkana bak",
                16f,
                FontStyles.Italic,
                new Color(0.92f, 0.90f, 0.78f, 0.95f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -8f),
                new Vector2(590f, 24f));

            RectTransform stamBg = TrainingHUDBuilder.CreatePanel(
                "StaminaBg",
                bottomWidget,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 14f),
                new Vector2(460f, 24f),
                new Color(0.10f, 0.12f, 0.14f, 0.95f));

            RectTransform stamFillRt = TrainingHUDBuilder.CreatePanel(
                "StaminaFill",
                stamBg,
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0.5f),
                new Vector2(3f, 0f),
                new Vector2(454f, -6f),
                new Color(0.28f, 0.76f, 0.54f, 1f));
            _staminaFill = stamFillRt.GetComponent<Image>();

            TrainingHUDBuilder.CreateText(
                "StaminaLabel",
                stamBg,
                "DEPAR NEFESİ [Shift / L3]",
                14f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
        }

        private Image CreateVignetteEdge(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta)
        {
            RectTransform rt = TrainingHUDBuilder.CreatePanel(
                name,
                _hud.RootRect,
                anchorMin,
                anchorMax,
                pivot,
                Vector2.zero,
                sizeDelta,
                new Color(0.04f, 0.06f, 0.05f, 0.14f));
            Image img = rt.GetComponent<Image>();
            img.raycastTarget = false;
            rt.SetAsFirstSibling();
            return img;
        }

        public void StartNewChase()
        {
            // Önceki denemede kuleye kendi başına ulaşamadıysan (ağabey kurtardı ya da yarıda yeniden
            // başlattın) bir sonraki kovalamaca kolaylaşır: domuz yavaşlar, depar nefesi daha geç biter.
            if (_hasChased && !_escapedToShelter && (_brotherRescued || _elapsed > 3f))
            {
                _assistLevel = Mathf.Min(MaxAssistLevel, _assistLevel + 1);
            }
            _hasChased = true;
            _objectiveState = -1;

            forestTrack.ResetRunObstacles();
            boar.ClearDustPuffs();

            _escapedToShelter = false;
            _brotherRescued = false;
            _rescueOutroTimer = 0f;
            _rescueElapsed = 0f;
            _elapsed = 0f;
            _nearMissCount = 0;
            _introGruntPlayed = false;
            _lastMoveDir = Vector3.zero;

            // Oyuncu açık ormanın ortasında başlar — ilk andan itibaren tam manuel WASD kontrolü!
            _playerPos = Vector3.zero;
            _playerVelY = 0f;
            _playerYaw = 15f;
            _playerPitch = 1f;
            _playerMoveSpeed = 0f;
            _stamina = 1f;
            _stumbleTimer = 0f;
            _adrenalineTimer = 0f;
            _glanceBlend = 0f;
            _cameraShake = 0f;
            _dangerFlashAlpha = 0f;

            // Domuz arkadaki çalılıkların içinden başlar
            _boarPos = new Vector3(0f, 0f, -10.2f);
            _boarSpeed = 0f;
            _nextLungeTimer = 4.2f;
            _lungeActiveTimer = 0f;
            _nearMissRecoilTimer = 0f;
            _nearMissCooldown = 0f;

            Vector3 shelterStart = forestTrack.SafeShelterPosition;
            _initialShelterDist = Mathf.Max(1f, Vector2.Distance(
                new Vector2(_playerPos.x, _playerPos.z),
                new Vector2(shelterStart.x, shelterStart.z)));

            boar.ReviveForNewChase();
            if (brotherArcher != null) brotherArcher.ResetForNewChase();

            SyncBoarTransform(0.01f);

            // Kovalama sesleri (bir önceki kurtarış sahnesinde kısılmış olabilir)
            if (_ambientSource != null)
            {
                _ambientSource.volume = 0.36f;
                if (_ambientSource.clip != null && !_ambientSource.isPlaying) _ambientSource.Play();
            }

            if (_hud != null)
            {
                _hud.SummaryPanel.SetActive(false);
                ShowFeedback("ARKANDAN HIRILTI GELİYOR!", "WASD / Sol Çubuk ile ağaçların arasına doğru kaç! (Ahşap kuleye sığınabilirsin)", new Color(1f, 0.78f, 0.30f), 3.4f);
            }
            if (_bottomWidget != null)
            {
                _bottomWidget.SetActive(true);
            }

            PlaySfx("twig_snap", 0.85f);
        }

        private void Update()
        {
            // Görev kartı açıkken (ya da kapandığı karede) oyun ilerlemez ve girdi işlenmez.
            if (!_gameStarted || MissionBriefing.BlocksInput) return;

            HandleGlobalShortcutsAndCursor();
            UpdateFeedbackFade();

            float dt = Time.deltaTime;
            _elapsed += dt;

            if (!_introGruntPlayed && _elapsed >= 0.45f)
            {
                _introGruntPlayed = true;
                PlaySfx("boar_charge", 0.95f);
                _cameraShake = 0.22f;
            }

            if (_brotherRescued)
            {
                UpdateBrotherRescueOutro(dt);
            }
            else if (!_escapedToShelter)
            {
                UpdateManualFpsPlayer(dt);
                UpdateOpenForestBoarAI(dt);
                UpdateBrotherDuringChase();
                if (!_brotherRescued)
                {
                    CheckShelterArrival();
                }
            }
            else
            {
                UpdateShelterOutro(dt);
            }

            UpdateFpsCamera(dt);
            UpdateHUD(dt);
        }

        private void HandleGlobalShortcutsAndCursor()
        {
            if (_storyLeaving) return;
            // Hikâyede (Chapter II) kovalamaca bitip sonuç paneli açılınca [E] ile saraya dönülür.
            bool storyPanelUp = _storyMode && (_escapedToShelter || _brotherRescued) && _hud != null && _hud.SummaryPanel.activeSelf;
            if (storyPanelUp && StoryContinuePressed())
            {
                StartCoroutine(StoryContinueRoutine());
                return;
            }
            if (!storyPanelUp) _storyGateStart = -1f;
            // Ortak girdi düzeni (Game.Core.GameInput): R / Y yeniden, Tab / View çıkış
            if (GameInput.RetryPressed)
            {
                StartNewChase();
                return;
            }
            if (GameInput.ExitPressed)
            {
                UnlockCursor();
                ReturnToMainWorld();
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                UnlockCursor();
            }

            // Sol tık / RT ya da A: fareyi kilitle (kovalamaca sürerken)
            if (!_escapedToShelter && !_brotherRescued && GameInput.AttackPressed)
            {
                bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUI)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        private void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnDisable()
        {
            UnlockCursor();
        }

        private void UpdateManualFpsPlayer(float dt)
        {
            if (_stumbleTimer > 0f) _stumbleTimer = Mathf.Max(0f, _stumbleTimer - dt);
            if (_adrenalineTimer > 0f) _adrenalineTimer = Mathf.Max(0f, _adrenalineTimer - dt);
            if (_nearMissCooldown > 0f) _nearMissCooldown = Mathf.Max(0f, _nearMissCooldown - dt);

            // Bakış: fare (kilitliyken) + sağ çubuk (derece/sn). Q/E ile dönüş kaldırıldı
            // (keyboardTurnSpeed alanı yalnızca Inspector uyumluluğu için duruyor).
            Mouse mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _playerYaw += delta.x * mouseSensitivity;
                _playerPitch = Mathf.Clamp(_playerPitch - delta.y * mouseSensitivity, -45f, 50f);
            }
            Vector2 padLook = GameInput.GamepadLook;
            _playerYaw += padLook.x * dt;
            _playerPitch = Mathf.Clamp(_playerPitch - padLook.y * 0.7f * dt, -45f, 50f);

            // Arkaya bakma: sağ fare / LT
            bool lookBackHeld = GameInput.SecondaryHeld;

            // Tam manuel hareket (otomatik koşma YOK!): WASD / yön tuşları / sol çubuk
            Vector2 moveIn = GameInput.Move;
            float forwardIn = moveIn.y;
            float strafeIn = moveIn.x;
            bool jumpPressed = GameInput.JumpPressed;
            bool sprintHeld = GameInput.SprintHeld;

            _glanceBlend = Mathf.MoveTowards(_glanceBlend, lookBackHeld ? 1f : 0f, dt * 8f);

            Quaternion yawRot = Quaternion.Euler(0f, _playerYaw, 0f);
            Vector3 moveDir = (yawRot * Vector3.forward) * forwardIn + (yawRot * Vector3.right) * strafeIn;
            float moveInputMagnitude = Mathf.Clamp01(moveDir.magnitude);
            bool isMoving = moveDir.sqrMagnitude > 0.01f;
            if (isMoving) _lastMoveDir = moveDir.normalized;

            bool isSprinting = isMoving && sprintHeld && _stamina > 0.05f && _stumbleTimer <= 0f;
            if (isSprinting)
            {
                _stamina = Mathf.Max(0f, _stamina - dt * 0.25f
                    * StaminaDrainByLevel[Mathf.Clamp(_assistLevel, 0, StaminaDrainByLevel.Length - 1)]);
            }
            else
            {
                _stamina = Mathf.Min(1f, _stamina + dt * 0.22f);
            }

            float targetSpeed = isMoving ? (isSprinting ? sprintSpeed : walkSpeed) * Mathf.Max(0.35f, moveInputMagnitude) : 0f;
            if (_adrenalineTimer > 0f && isMoving) targetSpeed += 2.2f;
            if (_stumbleTimer > 0f) targetSpeed *= 0.50f;

            _playerMoveSpeed = Mathf.Lerp(_playerMoveSpeed, targetSpeed, dt * 11f);
            if (isMoving)
            {
                Vector3 step = moveDir.normalized * (_playerMoveSpeed * dt);
                _playerPos.x += step.x;
                _playerPos.z += step.z;
            }

            // Zıplama & Yerçekimi
            bool isGrounded = _playerPos.y <= 0.001f;
            if (isGrounded && jumpPressed)
            {
                _playerVelY = jumpVelocity;
                isGrounded = false;
                PlaySfx("jump", 0.48f);
            }

            if (!isGrounded || _playerVelY > 0f)
            {
                _playerPos.y += _playerVelY * dt;
                _playerVelY -= gravity * dt;
                if (_playerPos.y <= 0f)
                {
                    _playerPos.y = 0f;
                    _playerVelY = 0f;
                    isGrounded = true;
                }
            }

            // Ağaç gövdeleri, kayalar ve dış orman sınırı
            _playerPos = ResolveSolidCollisions(_playerPos, 0.42f);
            if (brotherArcher != null) _playerPos = brotherArcher.ResolveMoundCollision(_playerPos, 0.42f);
            ClampInsideForestRadius(ref _playerPos, forestTrack.forestRadius - 1.2f);

            // Devrilmiş kütük kontrolleri (Space ile zıplanabilir)
            EvaluateFallenLogs(dt);

            // Adım, toynak, kalp atışı ve nefes sesleri
            UpdateChaseAudio(dt, isGrounded, isSprinting);
        }

        private Vector3 ResolveSolidCollisions(Vector3 pos, float agentRadius)
        {
            var solids = forestTrack.TreeColliders;
            for (int i = 0; i < solids.Count; i++)
            {
                ForestTreeCollider s = solids[i];
                float dx = pos.x - s.PosXZ.x;
                float dz = pos.z - s.PosXZ.y;
                float minDist = agentRadius + s.Radius;
                float distSq = dx * dx + dz * dz;
                if (distSq < minDist * minDist && distSq > 0.0001f)
                {
                    float dist = Mathf.Sqrt(distSq);
                    float push = minDist - dist;
                    pos.x += (dx / dist) * push;
                    pos.z += (dz / dist) * push;
                }
            }
            return pos;
        }

        private static void ClampInsideForestRadius(ref Vector3 pos, float maxRadius)
        {
            float distSq = pos.x * pos.x + pos.z * pos.z;
            if (distSq > maxRadius * maxRadius)
            {
                float dist = Mathf.Sqrt(distSq);
                pos.x = (pos.x / dist) * maxRadius;
                pos.z = (pos.z / dist) * maxRadius;
            }
        }

        private void EvaluateFallenLogs(float dt)
        {
            var logs = forestTrack.Obstacles;
            for (int i = 0; i < logs.Count; i++)
            {
                ForestObstacleData o = logs[i];
                if (o.CooldownTimer > 0f)
                {
                    o.CooldownTimer -= dt;
                    continue;
                }

                Vector3 delta = _playerPos - o.WorldPos;
                delta.y = 0f;
                float along = Mathf.Abs(Vector3.Dot(delta, o.Forward));
                float across = Mathf.Abs(Vector3.Dot(delta, o.Right));
                if (along > o.HalfDepth + 0.32f || across > o.HalfWidth + 0.25f) continue;

                if (_playerPos.y >= o.JumpClearHeight) continue;

                o.CooldownTimer = 1.4f;
                _stumbleTimer = 0.65f * (1f - 0.2f * _assistLevel);
                _cameraShake = Mathf.Max(_cameraShake, 0.30f);
                PlaySfx("stumble", 0.85f);
                PlaySfx("boar_grunt", 0.80f);
                ShowFeedback("Devrilmiş Kütüğe Takıldın!", "Kütüklerin üstünden [Space / A] ile zıplayabilirsin!", new Color(1f, 0.56f, 0.28f), 1.8f);
            }
        }

        private void UpdateOpenForestBoarAI(float dt)
        {
            if (_nearMissRecoilTimer > 0f) _nearMissRecoilTimer = Mathf.Max(0f, _nearMissRecoilTimer - dt);

            Vector3 toPlayer = new Vector3(_playerPos.x - _boarPos.x, 0f, _playerPos.z - _boarPos.z);
            float distToPlayer = toPlayer.magnitude;

            // Periyodik öfkeli toslama hamlesi
            if (_lungeActiveTimer > 0f)
            {
                _lungeActiveTimer -= dt;
            }
            else
            {
                _nextLungeTimer -= dt;
                if (_nextLungeTimer <= 0f && distToPlayer > 2.3f)
                {
                    _lungeActiveTimer = 1.8f;
                    _nextLungeTimer = Random.Range(4.8f, 7.5f);
                    PlaySfx("boar_charge", 0.92f);
                    _cameraShake = Mathf.Max(_cameraShake, 0.14f);
                    ShowFeedback("DOMUZ SALDIRIYA GEÇTİ!", "Ağaçların arasından hızlanarak üstüne geliyor!", new Color(1f, 0.38f, 0.26f), 1.8f);
                }
            }

            // Domuz ağaçların arasından doğrudan oyuncuyu takip eder
            Vector3 chaseDir = distToPlayer > 0.01f ? (toPlayer / distToPlayer) : Vector3.forward;

            // Çok uzak kalırsa hızlanıp ormanda arayı kapatır
            float catchUpBoost = distToPlayer > 9f ? 3.4f : (distToPlayer > 5f ? 1.4f : 0f);
            float desiredSpeed = (boarBaseSpeed + catchUpBoost + (_lungeActiveTimer > 0f ? boarLungeBonusSpeed : 0f))
                * BoarSpeedByLevel[Mathf.Clamp(_assistLevel, 0, BoarSpeedByLevel.Length - 1)];

            if (_nearMissRecoilTimer > 0f)
            {
                desiredSpeed = 2.4f;
            }

            _boarSpeed = Mathf.Lerp(_boarSpeed, desiredSpeed, dt * 6f);
            _boarPos += chaseDir * (_boarSpeed * dt);
            _boarPos.y = 0f;

            // Domuz da ağaç gövdelerinden ve kayalardan sıyrılır
            _boarPos = ResolveSolidCollisions(_boarPos, 0.56f);
            if (brotherArcher != null) _boarPos = brotherArcher.ResolveMoundCollision(_boarPos, 0.56f);
            ClampInsideForestRadius(ref _boarPos, forestTrack.forestRadius - 1.0f);

            // ASLA YAKALAYAMAZ KURALI:
            // Oyuncu sabit dursa bile domuz temas edip oyunu bitiremez; kıl payı yanından sıyırıp savrulur!
            Vector3 postDelta = new Vector3(_playerPos.x - _boarPos.x, 0f, _playerPos.z - _boarPos.z);
            float postDist = postDelta.magnitude;

            if (!boarCanCatchPlayer && postDist < boarCatchFloorDistance)
            {
                Vector3 away = postDist > 0.01f ? (-postDelta / postDist) : -Vector3.forward;
                _boarPos = new Vector3(_playerPos.x, 0f, _playerPos.z) + away * (boarCatchFloorDistance + 0.35f);

                if (_nearMissCooldown <= 0f)
                {
                    TriggerNearMissScare(away);
                }
            }
            else if (boarCanCatchPlayer && postDist < boarCatchFloorDistance)
            {
                // Yakalanma anı: oyun kaybedilmez, ağabeyin isabetli oku hemen gelir
                RequestBrotherRescueShot(true);
            }

            bool lungingVisual = _lungeActiveTimer > 0f || postDist < 2.8f;
            boar.SetMotionState(_boarSpeed, _boarSpeed > 0.4f, lungingVisual);
            SyncBoarTransform(dt);
        }

        private void TriggerNearMissScare(Vector3 awayFromPlayer)
        {
            _nearMissCount++;
            _nearMissCooldown = 2.3f;
            _nearMissRecoilTimer = 0.85f;
            _adrenalineTimer = 1.2f;
            _cameraShake = 0.42f;
            _dangerFlashAlpha = 0.38f;

            float swipeSide = Random.value < 0.5f ? -1f : 1f;
            Vector3 sideVec = new Vector3(-awayFromPlayer.z, 0f, awayFromPlayer.x) * swipeSide;
            _boarPos += sideVec * 0.75f + awayFromPlayer * 0.70f;
            boar.TriggerNearMissSwipe(swipeSide);

            PlaySfx("boar_near_miss", 0.95f);

            string msg = NearMissMessages[Random.Range(0, NearMissMessages.Length)];
            ShowFeedback("KIL PAYI KURTULDUN!", msg, new Color(1f, 0.32f, 0.24f), 2.0f);

            // Yakalanmak üzereydin: ağabey sahnedeyse (ya da yeterince kaçtıysan) isabetli ok hemen gelir
            RequestBrotherRescueShot(false);
        }

        private void RequestBrotherRescueShot(bool caught)
        {
            if (brotherArcher == null || _brotherRescued || _escapedToShelter) return;
            if (caught || brotherArcher.HasAppeared || _elapsed >= brotherArcher.emergencyRescueMinSeconds)
            {
                brotherArcher.RequestImmediateHit(_playerPos, _boarPos);
            }
        }

        private void UpdateBrotherDuringChase()
        {
            if (brotherArcher == null || _brotherRescued) return;
            Vector3 shelter = forestTrack.SafeShelterPosition;
            float shelterDist = Vector2.Distance(new Vector2(_playerPos.x, _playerPos.z), new Vector2(shelter.x, shelter.z));
            float progress = Mathf.Clamp01(1f - shelterDist / _initialShelterDist);
            brotherArcher.TickChase(_elapsed, progress, _playerPos, _boarPos);
        }

        /// <summary>Ağabey yükseltide belirdi (BoarChaseBrotherArcher çağırır).</summary>
        public void OnBrotherAppeared()
        {
            if (_brotherRescued || _escapedToShelter) return;
            ShowFeedback("AĞABEYİN!", "Ağaçların arasında, yükseltide yayını geriyor...", new Color(0.96f, 0.82f, 0.48f), 2.4f);
        }

        /// <summary>Ağabeyin oku domuzu vurdu: kovalamaca biter, bitiş sahnesi başlar.</summary>
        public void OnBrotherArrowHitBoar()
        {
            if (_brotherRescued || _escapedToShelter) return;

            _brotherRescued = true;
            _rescueOutroTimer = 0f;
            _rescueElapsed = _elapsed;
            _cameraShake = Mathf.Max(_cameraShake, 0.25f);
            _dangerFlashAlpha = 0f;
            _adrenalineTimer = 0f;
            _stumbleTimer = 0f;
            _lungeActiveTimer = 0f;
            _boarSpeed = 0f;

            // Kovalama gerilimi (kalp atışı, nefes, toynaklar) kesilir
            if (_heartbeatSource != null) _heartbeatSource.Stop();
            if (_sfxSource != null) _sfxSource.Stop();

            if (_hud != null && _hud.FeedbackGroup != null)
            {
                _hud.FeedbackGroup.alpha = 0f;
                _feedbackTimer = 0f;
            }
            if (_bottomWidget != null) _bottomWidget.SetActive(false);

            PlayerPrefs.SetInt(RescuedByBrotherPrefKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Altyazılar bitti: mevcut sonuç paneliyle kapanış.</summary>
        public void OnBrotherRescueSequenceFinished()
        {
            if (!_brotherRescued) return;
            UnlockCursor();

            if (_hud != null)
            {
                if (_bottomWidget != null) _bottomWidget.SetActive(false);
                _hud.SummaryTitleText.text = "Ağabeyin seni kurtardı.";
                _hud.SummaryTitleText.color = new Color(0.92f, 0.78f, 0.52f);
                _hud.SummaryScoreText.text = _rescueElapsed.ToString("0.0") + " Saniye Kaçabildin";

                StringBuilder sb = new StringBuilder();
                sb.Append("Kıl Payı Kurtuluş: ").Append(_nearMissCount).Append("\n\n")
                  .Append("Sığınağa sen ulaşamadın; domuzu onun oku durdurdu.\n")
                  .Append("Artık ona bir teşekkür borçlusun. Ve bunu söyleyemedin.");
                if (_storyMode) { AppendStoryEnding(sb, true); ApplyStoryPanelFit(); }
                _hud.SummaryDetailsText.text = sb.ToString();
                _hud.SummaryPanel.SetActive(true);
            }
        }

        private void UpdateBrotherRescueOutro(float dt)
        {
            _rescueOutroTimer += dt;
            _glanceBlend = Mathf.MoveTowards(_glanceBlend, 0f, dt * 4f);

            // Oyuncunun kontrolü elinden alınır: kalan hızla birkaç adım sürüklenip durur
            _playerMoveSpeed = Mathf.Lerp(_playerMoveSpeed, 0f, dt * 3.2f);
            if (_playerMoveSpeed > 0.05f && _lastMoveDir.sqrMagnitude > 0.01f)
            {
                _playerPos += _lastMoveDir * (_playerMoveSpeed * dt);
                _playerPos = ResolveSolidCollisions(_playerPos, 0.42f);
                if (brotherArcher != null) _playerPos = brotherArcher.ResolveMoundCollision(_playerPos, 0.42f);
                ClampInsideForestRadius(ref _playerPos, forestTrack.forestRadius - 1.2f);
            }
            if (_playerPos.y > 0f || _playerVelY > 0f)
            {
                _playerPos.y += _playerVelY * dt;
                _playerVelY -= gravity * dt;
                if (_playerPos.y <= 0f)
                {
                    _playerPos.y = 0f;
                    _playerVelY = 0f;
                }
            }

            // Kamera yumuşakça ağabeye döner
            if (brotherArcher != null && _rescueOutroTimer >= brotherCameraTurnDelay)
            {
                Vector3 to = brotherArcher.HeadWorldPosition - (_playerPos + Vector3.up * eyeHeight);
                float horiz = new Vector2(to.x, to.z).magnitude;
                if (horiz > 0.05f)
                {
                    float targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    float targetPitch = Mathf.Clamp(-Mathf.Atan2(to.y, horiz) * Mathf.Rad2Deg, -45f, 50f);
                    float k = 1f - Mathf.Exp(-dt * brotherCameraTurnSpeed);
                    _playerYaw = Mathf.LerpAngle(_playerYaw, targetYaw, k);
                    _playerPitch = Mathf.Lerp(_playerPitch, targetPitch, k);
                }
            }

            // Orman uğultusu (kovalama gerilim sesi) kısılır
            if (_ambientSource != null)
            {
                _ambientSource.volume = Mathf.MoveTowards(_ambientSource.volume, 0.08f, dt * 0.35f);
            }
        }

        private void CheckShelterArrival()
        {
            Vector3 shelter = forestTrack.SafeShelterPosition;
            float dist = Vector2.Distance(new Vector2(_playerPos.x, _playerPos.z), new Vector2(shelter.x, shelter.z));
            if (dist <= 2.35f)
            {
                _escapedToShelter = true;
                UnlockCursor();

                // Ağabey tutturmadan önce kendi başına kaçtın: ağabey yayını indirir
                if (brotherArcher != null) brotherArcher.StandDown();
                PlayerPrefs.SetInt(RescuedByBrotherPrefKey, 0);
                PlayerPrefs.Save();
                PlaySfx("victory", 0.85f);
                PlaySfx("boar_grunt", 0.70f);
                ShowFeedback("ORMAN KULESİNE SIĞINDIN!", "Yaban domuzu ahşap kulenin dışında hırlayarak durdu!", new Color(0.45f, 0.96f, 0.56f), 3.6f);

                if (_hud != null)
                {
                    if (_bottomWidget != null) _bottomWidget.SetActive(false);
                    _hud.SummaryTitleText.text = "ORMAN KULESİNE ULAŞTIN!";
                    _hud.SummaryTitleText.color = new Color(0.50f, 0.96f, 0.58f);
                    _hud.SummaryScoreText.text = _elapsed.ToString("0.0") + " Saniye Hayatta Kaldın";

                    StringBuilder sb = new StringBuilder();
                    sb.Append("Kıl Payı Kurtuluş: ").Append(_nearMissCount).Append("\n\n")
                      .Append("Yolsuz vahşi sabah ormanında ağaçların arasından kaçarak güvenli ahşap kuleye ulaştın!");
                    if (_storyMode) { AppendStoryEnding(sb, false); ApplyStoryPanelFit(); }
                    _hud.SummaryDetailsText.text = sb.ToString();
                    _hud.SummaryPanel.SetActive(true);
                }
            }
        }

        private void UpdateShelterOutro(float dt)
        {
            _playerMoveSpeed = Mathf.Lerp(_playerMoveSpeed, 0f, dt * 6f);
            Vector3 outside = forestTrack.SafeShelterPosition + new Vector3(0f, 0f, -5.2f);
            _boarPos = Vector3.Lerp(_boarPos, outside, dt * 2.5f);
            _boarSpeed = Mathf.Lerp(_boarSpeed, 0f, dt * 5f);
            boar.SetMotionState(_boarSpeed, _boarSpeed > 0.5f, false);
            SyncBoarTransform(dt);
        }

        private void UpdateChaseAudio(float dt, bool isGrounded, bool isSprinting)
        {
            float boarDist = Vector3.Distance(
                new Vector3(_playerPos.x, 0f, _playerPos.z),
                new Vector3(_boarPos.x, 0f, _boarPos.z));

            if (isGrounded && _playerMoveSpeed > 1.2f)
            {
                _footstepTimer -= dt;
                if (_footstepTimer <= 0f)
                {
                    _footstepTimer = Mathf.Clamp(2.8f / _playerMoveSpeed, 0.22f, 0.45f);
                    PlaySfx("footstep", 0.30f);
                }
            }

            _hoofbeatTimer -= dt;
            if (_hoofbeatTimer <= 0f && _boarSpeed > 1.5f)
            {
                _hoofbeatTimer = Mathf.Clamp(2.5f / Mathf.Max(4f, _boarSpeed), 0.15f, 0.34f);
                float proxVol = Mathf.Lerp(0.80f, 0.16f, Mathf.Clamp01((boarDist - 1.6f) / 8.5f));
                PlaySfx("hoofbeat", proxVol);
                if (boarDist < 3.2f)
                {
                    _cameraShake = Mathf.Max(_cameraShake, Mathf.Lerp(0.10f, 0.02f, boarDist / 3.2f));
                }
            }

            float proximity01 = 1f - Mathf.Clamp01((boarDist - boarCatchFloorDistance) / 7.5f);
            _heartbeatTimer -= dt;
            if (_heartbeatTimer <= 0f)
            {
                _heartbeatTimer = Mathf.Lerp(1.08f, 0.36f, proximity01);
                if (_heartbeatSource != null)
                {
                    AudioClip hb = BoarChaseAudio.GetClip("heartbeat");
                    if (hb != null) _heartbeatSource.PlayOneShot(hb, Mathf.Lerp(0.14f, 0.84f, proximity01));
                }
            }

            if (isSprinting || proximity01 > 0.55f)
            {
                _breathTimer -= dt;
                if (_breathTimer <= 0f)
                {
                    _breathTimer = Mathf.Lerp(1.35f, 0.72f, proximity01);
                    PlaySfx("breath", Mathf.Lerp(0.18f, 0.40f, proximity01));
                }
            }
        }

        private void SyncBoarTransform(float dt)
        {
            if (boar == null) return;
            boar.transform.position = _boarPos;
            Vector3 look = _playerPos - _boarPos;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
            {
                boar.transform.rotation = Quaternion.Slerp(boar.transform.rotation, Quaternion.LookRotation(look.normalized), dt * 10f);
            }
        }

        private void UpdateFpsCamera(float dt)
        {
            if (mainCamera == null) return;

            float speedNorm = Mathf.Clamp01(_playerMoveSpeed / sprintSpeed);
            if (_playerPos.y <= 0.02f && _playerMoveSpeed > 0.6f)
            {
                _headBobPhase += dt * (8.5f + _playerMoveSpeed * 0.68f);
            }
            float bobY = Mathf.Sin(_headBobPhase * 2f) * 0.065f * speedNorm;
            float bobX = Mathf.Cos(_headBobPhase) * 0.042f * speedNorm;
            float stumbleTilt = _stumbleTimer > 0f ? Mathf.Sin(Time.time * 24f) * 9f : 0f;

            Vector3 shakeOffset = Vector3.zero;
            if (_cameraShake > 0f)
            {
                _cameraShake = Mathf.Max(0f, _cameraShake - dt * 1.55f);
                shakeOffset = new Vector3(
                    (Random.value - 0.5f) * _cameraShake * 0.42f,
                    (Random.value - 0.5f) * _cameraShake * 0.42f,
                    0f);
            }

            Quaternion baseYawRot = Quaternion.Euler(0f, _playerYaw, 0f);
            mainCamera.transform.position = _playerPos
                + Vector3.up * (eyeHeight + bobY)
                + (baseYawRot * Vector3.right) * bobX
                + shakeOffset;

            float glanceAngle = Mathf.Lerp(0f, 170f, Mathf.SmoothStep(0f, 1f, _glanceBlend));
            float pitch = Mathf.Lerp(_playerPitch, 6f, _glanceBlend);
            // Yana yatma, yana sallanma (bobX) ile aynı fazda: baş sağa kayarken sağa yatar
            // (FirstPersonController'daki yürüme efektiyle aynı his).
            float roll = stumbleTilt - Mathf.Cos(_headBobPhase) * 1.4f * speedNorm;
            mainCamera.transform.rotation = Quaternion.Euler(pitch, _playerYaw + glanceAngle, roll);

            float targetFov = 68f + (speedNorm * 6.5f) + (_adrenalineTimer > 0f ? 5f : 0f) - (_glanceBlend * 4f);
            mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, targetFov, dt * 7f);
        }

        private void UpdateHUD(float dt)
        {
            if (_hud == null) return;

            float boarDist = Vector3.Distance(
                new Vector3(_playerPos.x, 0f, _playerPos.z),
                new Vector3(_boarPos.x, 0f, _boarPos.z));

            float shelterDist = Vector3.Distance(
                new Vector3(_playerPos.x, 0f, _playerPos.z),
                forestTrack.SafeShelterPosition);

            _hud.ScoreText.text = "Ahşap Kule: " + Mathf.CeilToInt(shelterDist) + " m";
            if (_brotherRescued)
            {
                _hud.AttemptsText.text = "Yaban Domuzu: Yere Serildi";
                _hud.AttemptsText.color = new Color(0.80f, 0.80f, 0.74f, 1f);
            }
            else
            {
                string warn = boarDist < 2.6f ? " — TAM ENSENDE!" : (boarDist < 4.5f ? " — YAKLAŞIYOR!" : "");
                _hud.AttemptsText.text = "Domuz Mesafesi: " + boarDist.ToString("0.0") + " m" + warn;
                _hud.AttemptsText.color = boarDist < 2.6f
                    ? new Color(1f, 0.28f, 0.24f, 1f)
                    : (boarDist < 4.5f ? new Color(1f, 0.74f, 0.30f, 1f) : new Color(0.84f, 0.90f, 0.86f, 1f));
            }

            _hud.HistoryText.text = "Süre: " + _elapsed.ToString("0.0") + " sn   •   Kıl Payı: " + _nearMissCount
                + (Cursor.lockState == CursorLockMode.Locked ? "   •   [Fare Kilitli — Esc]" : "   •   [Fare için ekrana tıkla]");

            if (_statusCueText != null && !_escapedToShelter && !_brotherRescued)
            {
                if (_glanceBlend > 0.5f)
                {
                    _statusCueText.text = "ARKANA BAKIYORSUN! — Yaban domuzu ağaçların arasından üstüne geliyor!";
                    _statusCueText.color = new Color(1f, 0.42f, 0.34f, 1f);
                }
                else
                {
                    _statusCueText.text = GetShelterDirectionHint() + "  •  Ağaçların arasında serbestçe koş (Sağ Tık / LT: Arkana Bak)";
                    _statusCueText.color = new Color(0.90f, 0.92f, 0.84f, 0.92f);
                }
            }

            UpdateObjective(shelterDist);

            if (_staminaFill != null)
            {
                _staminaFill.rectTransform.sizeDelta = new Vector2(454f * _stamina, -6f);
                _staminaFill.color = _stamina > 0.25f
                    ? new Color(0.28f, 0.76f, 0.54f, 1f)
                    : new Color(0.95f, 0.42f, 0.22f, 1f);
            }

            float prox = (!_escapedToShelter && !_brotherRescued)
                ? (1f - Mathf.Clamp01((boarDist - boarCatchFloorDistance) / 4.4f))
                : 0f;
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 13f);
            Color vigColor = Color.Lerp(
                new Color(0.05f, 0.08f, 0.06f, 0.12f),
                new Color(0.62f, 0.05f, 0.05f, 0.56f * pulse),
                prox);

            if (_vignetteTop != null) _vignetteTop.color = vigColor;
            if (_vignetteBottom != null) _vignetteBottom.color = vigColor;
            if (_vignetteLeft != null) _vignetteLeft.color = vigColor;
            if (_vignetteRight != null) _vignetteRight.color = vigColor;

            if (_dangerFlashOverlay != null)
            {
                _dangerFlashAlpha = Mathf.MoveTowards(_dangerFlashAlpha, 0f, dt * 1.1f);
                _dangerFlashOverlay.color = new Color(0.75f, 0.04f, 0.04f, _dangerFlashAlpha);
            }
        }

        private string GetShelterDirectionHint()
        {
            Vector3 toShelter = (forestTrack.SafeShelterPosition - _playerPos);
            toShelter.y = 0f;
            Vector3 look = Quaternion.Euler(0f, _playerYaw, 0f) * Vector3.forward;
            float crossY = Vector3.Cross(look, toShelter.normalized).y;
            float dot = Vector3.Dot(look, toShelter.normalized);

            return dot > 0.75f
                ? "Ahşap kule tam ileride"
                : (crossY > 0f ? "Ahşap kule sağ tarafta →" : "← Ahşap kule sol tarafta");
        }

        /// <summary>Sol üstteki GÖREV panelini kovalamacanın durumuna göre günceller.</summary>
        private void UpdateObjective(float shelterDist)
        {
            // 0: kaç, 1: ağabey belirdi, 2: ağabey vurdu (izle), 3: kurtarış bitti, 4: kuleye ulaştın
            int state;
            if (_escapedToShelter) state = 4;
            else if (_brotherRescued) state = (_hud != null && _hud.SummaryPanel.activeSelf) ? 3 : 2;
            else if (brotherArcher != null && brotherArcher.HasAppeared) state = 1;
            else state = 0;

            string endHint = _storyMode
                ? GameInput.Hint("[E] Atına bin, saraya dön  •  [R] Tekrar dene", "[X] Atına bin, saraya dön  •  [Y] Tekrar dene")
                : GameInput.Hint("[R] Tekrar dene  •  [Tab] Ana dünyaya dön", "[Y] Tekrar dene  •  [View] Ana dünyaya dön");
            string detail;
            switch (state)
            {
                case 0:
                case 1:
                    detail = GetShelterDirectionHint() + ": " + Mathf.CeilToInt(shelterDist) + " m";
                    if (state == 1) detail = "Ağabeyin domuza nişan alıyor\n" + detail;
                    if (_assistLevel > 0) detail += "\nKolaylık " + _assistLevel + ". seviye: domuz daha yavaş, nefesin daha uzun";
                    break;
                case 2:
                    detail = "Olanları izle...";
                    break;
                default:
                    detail = endHint;
                    if (state == 3 && _assistLevel < MaxAssistLevel)
                    {
                        detail += "\nYeni denemede domuz daha yavaş olacak; kuleye kendin ulaşmayı dene.";
                    }
                    break;
            }

            if (state != _objectiveState)
            {
                _objectiveState = state;
                _lastObjectiveDetail = detail;
                string objective;
                switch (state)
                {
                    case 0: objective = "Domuzdan kaç: ahşap kuleye koş!"; break;
                    case 1: objective = "Kaçmaya devam et!"; break;
                    case 2: objective = "Ağabeyin domuzu vurdu"; break;
                    case 3: objective = _storyMode ? "Saraya dön: divana çağrıldınız" : "Kovalamaca bitti"; break;
                    default: objective = _storyMode ? "Saraya dön: divana çağrıldınız" : "Kuleye sığındın!"; break;
                }
                ObjectiveHUD.Set(objective, detail);
            }
            else if (detail != _lastObjectiveDetail)
            {
                _lastObjectiveDetail = detail;
                ObjectiveHUD.SetDetail(detail);
            }
        }

        private void ShowFeedback(string title, string subtitle, Color color, float duration)
        {
            if (_hud == null) return;
            _hud.FeedbackTitleText.text = title;
            _hud.FeedbackTitleText.color = color;
            _hud.FeedbackSubtitleText.text = subtitle;
            _hud.FeedbackGroup.alpha = 1f;
            _feedbackTimer = duration;
        }

        private void UpdateFeedbackFade()
        {
            if (_hud == null || _hud.FeedbackGroup == null) return;
            if (_feedbackTimer > 0f)
            {
                _feedbackTimer -= Time.deltaTime;
                if (_feedbackTimer < 0.6f)
                {
                    _hud.FeedbackGroup.alpha = Mathf.Clamp01(_feedbackTimer / 0.6f);
                }
            }
        }

        private void PlaySfx(string key, float volume)
        {
            if (_sfxSource == null) return;
            AudioClip clip = BoarChaseAudio.GetClip(key);
            if (clip != null)
            {
                _sfxSource.PlayOneShot(clip, volume);
            }
        }

        public void ReturnToMainWorld()
        {
            MiniGameSession.ReturnToHub();
        }

        // ------------------------------------------------------------------
        // Hikâye zinciri (Yalın'ın Chapter II'si) — YALNIZCA hikâyeden gelindiyse
        // Kılıç İdmanı (hikâyede) PlayerPrefs "story_chain" = "ch2" bırakır; açılışta okunur ve silinir.
        // Hub portalından açılınca anahtar yoktur: oyun eskisi gibi ReturnToHub ile biter, ek satır çıkmaz.
        // Hikâyede kovalamaca bitince sonuç paneline ağabeyin sözü ve saraydan gelen çağrı eklenir;
        // [E] ile saraya dönülür (av yeri uzak: kısa kararma) → DivanCall (İmparator sefere çağırıyor).
        // ------------------------------------------------------------------

        private const string StoryChainKey = "story_chain";
        private const string StoryChainCh2 = "ch2";
        private const string StoryNextDefResource = "MiniGames/DivanCall_Def";
        private const string StoryNextSceneFallback = "DivanCall_Scene";
        private const string StoryNextIdFallback = "divan_call";

        private bool _storyMode;
        private bool _storyLeaving;
        private float _storyGateStart = -1f;
        private bool _storyGateReleased;

        /// <summary>Panel açıldıktan ~1 sn sonra, tuş bırakılıp yeniden basılınca true (X ile yanlışlıkla atlanmasın).</summary>
        private bool StoryContinuePressed()
        {
            if (_storyGateStart < 0f)
            {
                _storyGateStart = Time.unscaledTime;
                _storyGateReleased = false;
            }
            if (!GameInput.InteractHeld) _storyGateReleased = true;
            if (Time.unscaledTime - _storyGateStart < 1.0f) return false;
            return _storyGateReleased && GameInput.InteractPressed;
        }

        private void ApplyStoryPanelFit()
        {
            TextMeshProUGUI t = _hud.SummaryDetailsText;
            t.enableAutoSizing = true;
            t.fontSizeMax = 22f;
            t.fontSizeMin = 13f;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static bool ConsumeStoryFlag()
        {
            bool on = PlayerPrefs.GetString(StoryChainKey, string.Empty) == StoryChainCh2;
            if (PlayerPrefs.HasKey(StoryChainKey))
            {
                PlayerPrefs.DeleteKey(StoryChainKey);
                PlayerPrefs.Save();
            }
            return on;
        }

        private static void AppendStoryEnding(StringBuilder sb, bool rescued)
        {
            sb.Append("\n\n<color=#F2CF7A><b>Ağabeyin:</b></color> ")
              .Append(rescued
                  ? "“Bir dahaki sefere yanında olmayabilirim.”"
                  : "“Kaçmayı iyi biliyorsun. Bir dahaki sefere yanında olmayabilirim.”")
              .Append("\n<i>Ormanın kıyısından bir atlı sesleniyor: “Şehzadelerim! Babanız divana çağırıyor. İmparator gelmiş!”</i>");
        }

        private IEnumerator StoryContinueRoutine()
        {
            _storyLeaving = true;
            ObjectiveHUD.Set("Saraya dönüyorsun", "");
            RectTransform rt = TrainingHUDBuilder.CreatePanel("StoryFade", _hud.RootRect, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            rt.SetAsLastSibling();
            Image fade = rt.GetComponent<Image>();
            float t = 0f;
            while (t < 1.4f)
            {
                t += Time.deltaTime;
                fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / 1.4f));
                if (_ambientSource != null) _ambientSource.volume = Mathf.MoveTowards(_ambientSource.volume, 0f, Time.deltaTime * 0.3f);
                yield return null;
            }

            UnlockCursor();
            string scene = StoryNextSceneFallback;
            string id = StoryNextIdFallback;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(StoryNextDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                id = def.miniGameId;
            }
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogWarning("[BoarChase] Hikâye: " + scene + " Build Settings'te yok — hub'a dönülüyor.");
                MiniGameSession.ReturnToHub();
                yield break;
            }
            // Av dönüşü (uzun yol kararmada geçer): saraya dış kapıdan girilir, Mabeyn avlusundan divana yürünür.
            // Mabeyn sahnesi yoksa MabeynRoute doğrudan divana geçer.
            MiniGames.MabeynWalk.MabeynRoute.Go(MiniGames.MabeynWalk.MabeynRoute.Dis, MiniGames.MabeynWalk.MabeynRoute.Divan,
                scene, id, MiniGames.MabeynWalk.MabeynRoute.Ch2Evening);
        }
    }
}
