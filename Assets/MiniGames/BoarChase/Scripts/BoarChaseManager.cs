using System.Collections;
using Game.Core;
using Game.Locations;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniGames.BoarChase
{
    /// <summary>
    /// Ormanda Yaban Domuzu Kovalamacası (Elif) — birinci şahıs, yolsuz açık orman, ağabeyin oku bitişi.
    /// Görünüm Yalın'ın oyunlarıyla aynı dile çekildi (oynanış aynı):
    ///  - Işık: hikâye zincirindeki tek gün saati (<see cref="StoryTimeOfDay"/>, öğleden sonra; Kılıç'tan sonra, Divan'dan
    ///    önce), üç tonlu ortam, orman sisi ve post-process. Hub'dan açılınca da aynı ışık.
    ///  - Arayüz: <see cref="BoarChaseHud"/> (sade geri bildirim, ince nefes çizgisi, alt kontrol satırı, kararma),
    ///    sol üstte <see cref="ObjectiveHUD"/>, H ile <see cref="MissionBriefing"/>. Skor paneli / sonuç menüsü yok.
    ///  - Tehlike: ekran kırmızıya boyanmaz; post-process vinyeti domuz yaklaştıkça hafifçe koyulaşır.
    ///  - Kamera: doğal koşu salınımı (küçük dikey iniş-kalkış, yarım adım frekansında çok hafif yana kayma, yatma yok,
    ///    yumuşak giriş/çıkış); sarsıntı pürüzsüz ve küçük; takılınca kısa bir öne eğilme.
    ///  - Son: hub'da ortada tek satırlık sakin ara yazı ve [E] / [R] istemi; hikâyede ağabeyin sözü ve atlı ulağın çağrısı
    ///    altyazıyla gelir, [E] ile saraya dönülür (kararma → Mabeyn → Divan).
    /// </summary>
    public class BoarChaseManager : MonoBehaviour
    {
        public const string ArcherySceneName = "ArcheryTraining_Scene";
        public const string RescuedByBrotherPrefKey = "boarchase_rescued_by_brother";

        /// <summary>Av, Chapter II'de Kılıç (öğle) ile Divan'a giden Mabeyn (ikindi) arasında: öğleden sonra.</summary>
        public const StoryTimeOfDay.Stage TimeOfDay = StoryTimeOfDay.Stage.Afternoon;

        private static readonly string[] NearMissMessages =
        {
            "Azı dişleri sırtından sıyırdı.",
            "Sıcak hırıltısı ensendeydi; son anda yana savruldun.",
            "Domuz köklere takılıp sendeledi.",
            "Toynakları topuğuna değdi, ama yakalayamadı."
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

        [Header("Kamera Salınımı (doğal koşu)")]
        [Tooltip("Her adımda gözün metre cinsinden en fazla inişi (tam hızda).")]
        public float headBobAmount = 0.03f;
        [Tooltip("Yarım adım frekansında yana kayma (metre, tam hızda).")]
        public float headSwayAmount = 0.01f;

        private AudioSource _sfxSource;
        private AudioSource _ambientSource;
        private AudioSource _heartbeatSource;
        private BoarChaseHud _hud;

        // Post-process (tehlike vinyeti)
        private Volume _postFx;
        private Vignette _vignette;
        private float _baseVignette = 0.18f;
        private float _vignetteBoost;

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
        private bool _endReady;
        private Coroutine _endRoutine;
        private bool _lastUsingGamepad;

        // Oyuncu 3D FPS Fiziği (Tamamen Manuel WASD / Yön Tuşları)
        private Vector3 _playerPos;
        private float _playerVelY;
        private float _playerYaw;
        private float _playerPitch;
        private float _playerMoveSpeed;
        private float _stamina = 1f;
        private float _stumbleTimer;
        private float _stumbleDuration = 0.65f;
        private float _adrenalineTimer;
        private bool _isSprinting;

        // Kamera Salınımı & Arkaya Bakış
        private float _glanceBlend;
        private float _headBobPhase;
        private float _bobWeight;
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
            BoarChaseFelt.Begin();   // keçe diorama: önceki sahnenin keçe önbellekleri boşalır
            BuildSceneHierarchyIfNeeded();
            SetupFpsCamera();
            ConfigureForestAtmosphere();
            SetupAudio();
            BuildChaseHUD();
            SetupBrotherArcher();
            // Sahne kuruldu: keçe malzeme, ışık, sis, post-process ve kule flaması. Tehlike vinyeti yeni tabandan büyür.
            BoarChaseFelt.Apply(this, mainCamera, forestTrack);
            if (_vignette != null) _baseVignette = _vignette.intensity.value;
            if (_hud != null)
            {
                _hud.BuildFade(); // ağabeyin altyazı şeridinin de üstünde
                _hud.SetFade01(1f);
            }
            StartNewChase();
            UpdateFpsCamera(0f); // kart açıkken arka planda doğru açı görünsün
            UpdateHUD(0f);
            StartCoroutine(FadeIn(0.9f));

            yield return MissionBriefing.ShowAndWait(
                "AV — YABAN DOMUZU",
                _storyMode
                    ? "Babanın avında ağabeyinle ormana daldın. Çalılıktan öfkeli bir yaban domuzu fırladı; peşinde."
                    : "Ormanda öfkeli bir yaban domuzu peşinde. Kaçman gerek.",
                new[]
                {
                    "Ağaçların arasından eski av kulesine koş. Kulenin yönü sol üstteki görev panelinde yazar.",
                    "Domuz yaklaşınca depar at; nefesin tükenince yavaşlarsın, koşmayı bırakınca nefesin döner.",
                    "Devrilmiş kütüklerin üstünden atla, yoksa takılıp sendelersin.",
                    "Domuzun ne kadar yakın olduğunu görmek için arkana bakabilirsin.",
                    "Zorlanırsan bir sonraki denemede domuz daha ağır koşar."
                },
                _storyMode
                    ? GameInput.Hint(
                        "Koş: WASD  •  Bak: Fare  •  Depar: Shift  •  Atla: Space  •  Arkana bak: Sağ tık",
                        "Koş: Sol çubuk  •  Bak: Sağ çubuk  •  Depar: L3 ya da B  •  Atla: A  •  Arkana bak: LT")
                    : GameInput.Hint(
                        "Koş: WASD  •  Bak: Fare  •  Depar: Shift  •  Atla: Space  •  Arkana bak: Sağ tık  •  Yeniden: R  •  Çıkış: Tab",
                        "Koş: Sol çubuk  •  Bak: Sağ çubuk  •  Depar: L3 ya da B  •  Atla: A  •  Arkana bak: LT  •  Yeniden: Y  •  Çıkış: View"));

            _gameStarted = true;
            if (!GameInput.UsingGamepad)
            {
                // Kart kapanınca doğrudan fareyle bakılabilsin
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void SetupBrotherArcher()
        {
            if (brotherArcher == null)
            {
                brotherArcher = FindAnyObjectByType<BoarChaseBrotherArcher>();
            }
            if (brotherArcher == null)
            {
                GameObject brotherGo = new GameObject("BrotherArcher");
                brotherGo.transform.SetParent(transform, false);
                brotherArcher = brotherGo.AddComponent<BoarChaseBrotherArcher>();
            }
            brotherArcher.Init(
                this,
                _hud != null ? _hud.Root : null,
                forestTrack,
                boar,
                mainCamera != null ? mainCamera.transform : null);
        }

        /// <summary>
        /// Hikâye gün saati (öğleden sonra) + orman: sis ön ayardan biraz yoğun ve yeşile çekik (ağaçların ardı
        /// puslu kalsın), gölgesiz soğuk dolgu ışığı, üç tonlu ortam ve post-process. Hub'da da aynı.
        /// </summary>
        private void ConfigureForestAtmosphere()
        {
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);
            RenderSettings.reflectionIntensity = 0.5f;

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
                GameObject sunGo = new GameObject("Forest_Sun");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            StoryTimeOfDay.Apply(sun, tod, 0f);
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;

            GameObject fillGo = new GameObject("Forest_Fill");
            fillGo.transform.SetParent(transform, false);
            fillGo.transform.rotation = Quaternion.Euler(35f, 40f, 0f);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            StoryTimeOfDay.ApplyFill(fill, tod);
            fill.shadows = LightShadows.None;

            // Orman sisi: ağaçların arası puslu, ufuk ağaç çemberinin ardında kaybolur
            Color fogColor = Color.Lerp(tod.FogColor, new Color(0.56f, 0.62f, 0.50f, 1f), 0.4f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = 0.021f;

            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = fogColor;
                _postFx = StoryTimeOfDay.ApplyPostFx(mainCamera, tod);
                if (_postFx != null && _postFx.sharedProfile != null && _postFx.sharedProfile.TryGet(out _vignette))
                {
                    _baseVignette = _vignette.intensity.value;
                    _vignette.color.Override(Color.black);
                }
            }
        }

        public void BuildSceneHierarchyIfNeeded()
        {
            if (forestTrack == null)
            {
                forestTrack = FindAnyObjectByType<ForestChaseTrack>();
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
                runner = FindAnyObjectByType<ForestRunnerVisual>();
            }
            if (runner != null)
            {
                runner.gameObject.SetActive(false);
            }

            if (boar == null)
            {
                boar = FindAnyObjectByType<WildBoarChaser>();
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

            mainCamera.fieldOfView = 66f;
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
            _ambientSource.volume = 0.32f;
            _ambientSource.spatialBlend = 0f;
            if (_ambientSource.clip != null && !_ambientSource.isPlaying)
            {
                _ambientSource.Play();
            }
        }

        private void BuildChaseHUD()
        {
            _hud = new BoarChaseHud();
            _hud.Build();
            RefreshControlsHint();
        }

        private void RefreshControlsHint()
        {
            _lastUsingGamepad = GameInput.UsingGamepad;
            if (_hud == null) return;
            _hud.SetControlsHint(GameInput.Hint(
                "WASD koş  •  Shift depar  •  Space atla  •  Sağ tık arkana bak  •  R yeniden  •  Tab çık",
                "Sol çubuk koş  •  L3 / B depar  •  A atla  •  LT arkana bak  •  Y yeniden  •  View çık"));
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

            if (_endRoutine != null)
            {
                StopCoroutine(_endRoutine);
                _endRoutine = null;
            }
            _endReady = false;
            _storyGateStart = -1f;

            forestTrack.ResetRunObstacles();
            boar.ClearDustPuffs();

            _escapedToShelter = false;
            _brotherRescued = false;
            // Hikâye: kovalamaca boyunca sol tık oyun girdisi (fare kilidi); diyalog geçirmesin.
            if (_storyMode) DialogueInput.Suppressed = true;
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
            _isSprinting = false;
            _glanceBlend = 0f;
            _cameraShake = 0f;
            _dangerFlashAlpha = 0f;
            _bobWeight = 0f;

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
                _ambientSource.volume = 0.32f;
                if (_ambientSource.clip != null && !_ambientSource.isPlaying) _ambientSource.Play();
            }

            if (_hud != null)
            {
                _hud.HideCaption(true);
                _hud.SetBreathAllowed(true);
                _hud.SetControlsVisible(true);
                ShowFeedback("Arkanda bir hırıltı.",
                    "Kaç — ağaçların arasından eski av kulesine.", BoarChaseHud.Rust, 3.4f);
            }

            PlaySfx("twig_snap", 0.85f);
        }

        private void Update()
        {
            if (_hud != null) _hud.Tick(Time.deltaTime);

            // Görev kartı açıkken (ya da kapandığı karede) oyun ilerlemez ve girdi işlenmez.
            if (!_gameStarted || MissionBriefing.BlocksInput) return;

            if (GameInput.UsingGamepad != _lastUsingGamepad) RefreshControlsHint();
            HandleGlobalShortcutsAndCursor();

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
            // Kovalamaca bitip son satırlar geldikten sonra [E]: hikâyede saraya dönülür, hub'da avdan çıkılır.
            if (_endReady && ContinueGatePressed())
            {
                StartCoroutine(_storyMode ? StoryContinueRoutine() : HubLeaveRoutine());
                return;
            }
            if (!_endReady) _storyGateStart = -1f;
            // Ortak girdi düzeni (Game.Core.GameInput): R / Y yeniden, Tab / View çıkış.
            // Hikâyede tekrar dene yok (R / Y yalnızca hub'dan açılınca kovalamacayı baştan başlatır).
            if (!_storyMode && GameInput.RetryPressed)
            {
                StartNewChase();
                return;
            }
            if (GameInput.ExitPressed)
            {
                StartCoroutine(HubLeaveRoutine());
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                UnlockCursor();
            }

            // Sol tık / RT ya da A: fareyi yeniden kilitle (kovalamaca sürerken)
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

            _glanceBlend = Mathf.MoveTowards(_glanceBlend, lookBackHeld ? 1f : 0f, dt * 6f);

            Quaternion yawRot = Quaternion.Euler(0f, _playerYaw, 0f);
            Vector3 moveDir = (yawRot * Vector3.forward) * forwardIn + (yawRot * Vector3.right) * strafeIn;
            float moveInputMagnitude = Mathf.Clamp01(moveDir.magnitude);
            bool isMoving = moveDir.sqrMagnitude > 0.01f;
            if (isMoving) _lastMoveDir = moveDir.normalized;

            bool isSprinting = isMoving && sprintHeld && _stamina > 0.05f && _stumbleTimer <= 0f;
            _isSprinting = isSprinting;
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
                PlaySfx("jump", 0.42f);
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
                    PlaySfx("footstep", 0.34f); // iniş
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
                _stumbleDuration = Mathf.Max(0.1f, _stumbleTimer);
                _cameraShake = Mathf.Max(_cameraShake, 0.30f);
                PlaySfx("stumble", 0.75f);
                PlaySfx("boar_grunt", 0.70f);
                ShowFeedback("Kütüğe takıldın.",
                    GameInput.Hint("Devrik kütüklerin üstünden [Space] ile atla.", "Devrik kütüklerin üstünden [A] ile atla."),
                    BoarChaseHud.Rust, 2.0f);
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
                    ShowFeedback("Domuz hızlandı.", "Başını eğmiş, üstüne geliyor.", BoarChaseHud.Rust, 1.8f);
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
            _dangerFlashAlpha = 1f;

            float swipeSide = Random.value < 0.5f ? -1f : 1f;
            Vector3 sideVec = new Vector3(-awayFromPlayer.z, 0f, awayFromPlayer.x) * swipeSide;
            _boarPos += sideVec * 0.75f + awayFromPlayer * 0.70f;
            boar.TriggerNearMissSwipe(swipeSide);

            PlaySfx("boar_near_miss", 0.95f);

            string msg = NearMissMessages[Random.Range(0, NearMissMessages.Length)];
            ShowFeedback("Kıl payı.", msg, BoarChaseHud.Rust, 2.0f);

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
            ShowFeedback("Ağabeyin.", "Tepede, ağaçların arasında yayını geriyor.", BoarChaseHud.Brass, 2.4f);
        }

        /// <summary>Ağabeyin oku domuzu vurdu: kovalamaca biter, bitiş sahnesi başlar.</summary>
        public void OnBrotherArrowHitBoar()
        {
            if (_brotherRescued || _escapedToShelter) return;

            _brotherRescued = true;
            if (_storyMode) DialogueInput.Suppressed = false; // kovalamaca bitti: bitiş satırları tıkla geçilebilir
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

            if (_hud != null)
            {
                _hud.HideToast();
                _hud.SetBreathAllowed(false);
                _hud.SetControlsVisible(false);
            }

            PlayerPrefs.SetInt(RescuedByBrotherPrefKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Ağabeyin altyazıları bitti: sessiz kapanış (hub: tek satırlık ara yazı; hikâye: ağabey + atlı ulak).</summary>
        public void OnBrotherRescueSequenceFinished()
        {
            if (!_brotherRescued) return;
            UnlockCursor();
            BeginEnding(true);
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
                _ambientSource.volume = Mathf.MoveTowards(_ambientSource.volume, 0.12f, dt * 0.3f);
            }
        }

        private void CheckShelterArrival()
        {
            Vector3 shelter = forestTrack.SafeShelterPosition;
            float dist = Vector2.Distance(new Vector2(_playerPos.x, _playerPos.z), new Vector2(shelter.x, shelter.z));
            if (dist <= 2.35f)
            {
                _escapedToShelter = true;
                if (_storyMode) DialogueInput.Suppressed = false; // kovalamaca bitti: bitiş satırları tıkla geçilebilir
                UnlockCursor();

                // Ağabey tutturmadan önce kendi başına kaçtın: ağabey yayını indirir
                if (brotherArcher != null) brotherArcher.StandDown();
                PlayerPrefs.SetInt(RescuedByBrotherPrefKey, 0);
                PlayerPrefs.Save();
                PlaySfx("victory", 0.8f);
                PlaySfx("boar_grunt", 0.60f);
                if (_heartbeatSource != null) _heartbeatSource.Stop();

                if (_hud != null)
                {
                    _hud.SetBreathAllowed(false);
                    _hud.SetControlsVisible(false);
                    ShowFeedback("Kuleye sığındın.", "Domuz kulenin dibinde hırlayıp durdu.", BoarChaseHud.Calm, 3.2f);
                }
                BeginEnding(false);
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

            if (_ambientSource != null)
            {
                _ambientSource.volume = Mathf.MoveTowards(_ambientSource.volume, 0.26f, dt * 0.2f);
            }
        }

        // ------------------------------------------------------------------
        // Kapanış (sonuç paneli yerine): hub'da ara yazı, hikâyede ağabey + atlı ulak altyazısı
        // ------------------------------------------------------------------

        private static readonly string[] TimesWords = { "", "Bir", "İki", "Üç", "Dört", "Beş", "Altı", "Yedi", "Sekiz", "Dokuz", "On" };

        private void BeginEnding(bool rescued)
        {
            if (_endRoutine != null) StopCoroutine(_endRoutine);
            _endRoutine = StartCoroutine(EndingRoutine(rescued));
        }

        private IEnumerator EndingRoutine(bool rescued)
        {
            _endReady = false;
            if (!rescued) yield return new WaitForSeconds(2.2f); // kule anı biraz soluklansın

            if (_storyMode)
            {
                if (brotherArcher != null)
                {
                    brotherArcher.SayLine(BoarChaseBrotherArcher.Speaker + (rescued
                        ? "“Bir dahaki sefere yanında olmayabilirim.”"
                        : "“Kaçmayı iyi biliyorsun. Bir dahaki sefere yanında olmayabilirim.”"), false);
                }
                yield return DialogueInput.Wait(3.4f);
                if (brotherArcher != null) brotherArcher.ClearLine();

                // Ormanın kıyısından bir atlı yaklaşır (uzaktan dörtnala), çağrıyı bağırır
                StartCoroutine(MessengerHoofbeatsRoutine(2.4f));
                yield return new WaitForSeconds(1.3f);
                if (brotherArcher != null)
                {
                    brotherArcher.SayLine("<i>Ormanın kıyısından bir atlı sesleniyor:</i> “Şehzadelerim! Babanız divana çağırıyor. İmparator gelmiş!”", false);
                }
                _endReady = true;
                _objectiveState = -1;
                yield return DialogueInput.Wait(6f);
                if (brotherArcher != null) brotherArcher.ClearLine();
            }
            else
            {
                string title;
                string line;
                if (rescued)
                {
                    title = "Ağabeyin domuzu vurdu.";
                    line = "Kuleye sen ulaşamadın; domuzu onun oku durdurdu.";
                }
                else
                {
                    title = "Kuleye sığındın.";
                    line = "Domuz kulenin dibinde hırladı, sonra çalılığa döndü.";
                }
                if (_nearMissCount > 0 && _nearMissCount < TimesWords.Length)
                {
                    line += "\n<i>" + TimesWords[_nearMissCount] + " kez kıl payı kurtuldun.</i>";
                }
                if (!_escapedToShelter && _assistLevel < MaxAssistLevel)
                {
                    line += "\n<i>Yeni denemede domuz daha ağır koşacak.</i>";
                }
                if (_hud != null) _hud.ShowCaption(title, line);
                yield return new WaitForSeconds(0.6f);
                _endReady = true;
                _objectiveState = -1;
            }
            _endRoutine = null;
        }

        private IEnumerator MessengerHoofbeatsRoutine(float duration)
        {
            AudioClip hoof = BoarChaseAudio.GetClip("hoofbeat");
            if (hoof == null || _sfxSource == null) yield break;
            float t = 0f;
            int beat = 0;
            while (t < duration)
            {
                // Dörtnal ritmi: üç vuruş + ara; uzaktan yaklaşıp yükselir
                float vol = Mathf.Lerp(0.06f, 0.26f, t / duration);
                _sfxSource.PlayOneShot(hoof, vol);
                float gap = (beat % 3 == 2) ? 0.24f : 0.09f;
                beat++;
                t += gap;
                yield return new WaitForSeconds(gap);
            }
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
                    PlaySfx("footstep", 0.26f);
                }
            }

            _hoofbeatTimer -= dt;
            if (_hoofbeatTimer <= 0f && _boarSpeed > 1.5f)
            {
                _hoofbeatTimer = Mathf.Clamp(2.5f / Mathf.Max(4f, _boarSpeed), 0.15f, 0.34f);
                float proxVol = Mathf.Lerp(0.72f, 0.14f, Mathf.Clamp01((boarDist - 1.6f) / 8.5f));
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
                _heartbeatTimer = Mathf.Lerp(1.08f, 0.42f, proximity01);
                if (_heartbeatSource != null)
                {
                    AudioClip hb = BoarChaseAudio.GetClip("heartbeat");
                    if (hb != null) _heartbeatSource.PlayOneShot(hb, Mathf.Lerp(0.10f, 0.62f, proximity01));
                }
            }

            if (isSprinting || proximity01 > 0.55f)
            {
                _breathTimer -= dt;
                if (_breathTimer <= 0f)
                {
                    _breathTimer = Mathf.Lerp(1.35f, 0.72f, proximity01);
                    PlaySfx("breath", Mathf.Lerp(0.16f, 0.34f, proximity01));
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

        /// <summary>
        /// Doğal koşu kamerası: her adımda gözde küçük bir iniş (dikey), yarım adım frekansında (adım çiftinde bir)
        /// çok hafif yana kayma, yatma (roll) yok. Ağırlık hızla birlikte yumuşakça girer / çıkar; durunca salınım
        /// söner, faz sıçramaz. Sarsıntı Perlin gürültüsüyle pürüzsüz ve küçüktür. Kütüğe takılınca kısa öne eğilme.
        /// </summary>
        private void UpdateFpsCamera(float dt)
        {
            if (mainCamera == null) return;

            float speedNorm = Mathf.Clamp01(_playerMoveSpeed / sprintSpeed);
            bool grounded = _playerPos.y <= 0.02f;
            float targetWeight = (grounded && _playerMoveSpeed > 0.6f) ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_playerMoveSpeed / walkSpeed)) : 0f;
            _bobWeight = Mathf.MoveTowards(_bobWeight, targetWeight, dt * 3f);

            if (_bobWeight > 0.001f)
            {
                // φ: bir tam adım çifti = 2π. Adım sıklığı yürüyüşte ~1.8, deparda ~2.6 adım/sn.
                float stepsPerSecond = Mathf.Lerp(1.8f, 2.6f, speedNorm);
                _headBobPhase += dt * stepsPerSecond * Mathf.PI;
                if (_headBobPhase > Mathf.PI * 200f) _headBobPhase -= Mathf.PI * 200f;
            }

            float amp = Mathf.Lerp(0.55f, 1f, speedNorm) * _bobWeight;
            float bobY = -headBobAmount * amp * 0.5f * (1f - Mathf.Cos(_headBobPhase * 2f)); // her adımda yumuşak iniş
            float bobX = headSwayAmount * amp * Mathf.Sin(_headBobPhase);                   // adım çiftinde bir yana kayma

            // Kütüğe takılma: kısa öne eğilme + hafif çökme (yatma / sallanma yok)
            float stumbleK = _stumbleTimer > 0f ? Mathf.Sin((1f - _stumbleTimer / _stumbleDuration) * Mathf.PI) : 0f;
            float stumblePitch = stumbleK * 5f;
            float stumbleDrop = stumbleK * 0.07f;

            // Pürüzsüz, küçük sarsıntı
            Vector3 shakeOffset = Vector3.zero;
            float shakePitch = 0f;
            float shakeYaw = 0f;
            if (_cameraShake > 0f)
            {
                _cameraShake = Mathf.Max(0f, _cameraShake - dt * 1.4f);
                float s = _cameraShake * _cameraShake * 2f; // sönüşte yumuşak kuyruk
                float tt = Time.time * 17f;
                shakeOffset = new Vector3((Mathf.PerlinNoise(tt, 0.3f) - 0.5f) * 0.07f * s,
                                          (Mathf.PerlinNoise(0.7f, tt) - 0.5f) * 0.07f * s, 0f);
                shakePitch = (Mathf.PerlinNoise(tt, 5.1f) - 0.5f) * 1.6f * s;
                shakeYaw = (Mathf.PerlinNoise(9.4f, tt) - 0.5f) * 1.6f * s;
            }

            Quaternion baseYawRot = Quaternion.Euler(0f, _playerYaw, 0f);
            mainCamera.transform.position = _playerPos
                + Vector3.up * (eyeHeight + bobY - stumbleDrop)
                + (baseYawRot * Vector3.right) * bobX
                + baseYawRot * shakeOffset;

            float glance = Mathf.SmoothStep(0f, 1f, _glanceBlend);
            float glanceAngle = Mathf.Lerp(0f, 170f, glance);
            float pitch = Mathf.Lerp(_playerPitch, 6f, glance) + stumblePitch + shakePitch;
            mainCamera.transform.rotation = Quaternion.Euler(pitch, _playerYaw + glanceAngle + shakeYaw, 0f);

            float targetFov = 66f + speedNorm * 3f + (_adrenalineTimer > 0f ? 2f : 0f) - glance * 3f;
            mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, targetFov, 1f - Mathf.Exp(-dt * 4f));
        }

        private void UpdateHUD(float dt)
        {
            if (_hud == null) return;

            float boarDist = Vector3.Distance(
                new Vector3(_playerPos.x, 0f, _playerPos.z),
                new Vector3(_boarPos.x, 0f, _boarPos.z));

            float shelterDist = Vector3.Distance(
                new Vector3(_playerPos.x, 0f, _playerPos.z),
                new Vector3(forestTrack.SafeShelterPosition.x, 0f, forestTrack.SafeShelterPosition.z));

            UpdateObjective(shelterDist);
            _hud.SetBreath(_stamina, _isSprinting && !_escapedToShelter && !_brotherRescued);

            // Tehlike: post-process vinyeti domuz yaklaştıkça koyulaşır, kıl payında kısa bir nabız
            bool chasing = !_escapedToShelter && !_brotherRescued;
            float prox = chasing ? (1f - Mathf.Clamp01((boarDist - boarCatchFloorDistance) / 4.4f)) : 0f;
            _dangerFlashAlpha = Mathf.MoveTowards(_dangerFlashAlpha, 0f, dt * 1.6f);
            float targetBoost = prox * 0.16f + _dangerFlashAlpha * 0.12f;
            _vignetteBoost = Mathf.Lerp(_vignetteBoost, targetBoost, 1f - Mathf.Exp(-dt * 5f));
            if (_vignette != null)
            {
                _vignette.intensity.Override(_baseVignette + _vignetteBoost);
                _vignette.color.Override(Color.Lerp(Color.black, new Color(0.22f, 0.06f, 0.03f, 1f), Mathf.Clamp01(_vignetteBoost * 4f)));
            }
        }

        /// <summary>Kulenin yönü (bakışa göre) ve uzaklığı, rakam yerine sözcükle.</summary>
        private string GetShelterDirectionHint(float shelterDist)
        {
            Vector3 toShelter = (forestTrack.SafeShelterPosition - _playerPos);
            toShelter.y = 0f;
            Vector3 look = Quaternion.Euler(0f, _playerYaw, 0f) * Vector3.forward;
            float crossY = Vector3.Cross(look, toShelter.normalized).y;
            float dot = Vector3.Dot(look, toShelter.normalized);

            string dir = dot > 0.75f ? "Kule tam önünde"
                : (dot < -0.4f ? "Kule arkanda kaldı"
                : (crossY > 0f ? "Kule sağında" : "Kule solunda"));
            string far = shelterDist > 45f ? ", uzakta." : (shelterDist > 18f ? ", ağaçların ardında." : ", az kaldı.");
            return dir + far;
        }

        /// <summary>Sol üstteki görev panelini kovalamacanın durumuna göre günceller.</summary>
        private void UpdateObjective(float shelterDist)
        {
            // 0: kaç, 1: ağabey belirdi, 2: ağabey vurdu (izle), 3: son (istem), 4: kuleye ulaştın (soluklanma)
            int state;
            if ((_escapedToShelter || _brotherRescued) && _endReady) state = 3;
            else if (_escapedToShelter) state = 4;
            else if (_brotherRescued) state = 2;
            else if (brotherArcher != null && brotherArcher.HasAppeared) state = 1;
            else state = 0;

            string endHint = _storyMode
                ? GameInput.Hint("[E] Atına bin, saraya dön", "[X] Atına bin, saraya dön")
                : GameInput.Hint("[E] Avdan dön  •  [R] Bir daha koş  •  [Tab] Çık", "[X] Avdan dön  •  [Y] Bir daha koş  •  [View] Çık");
            string detail;
            switch (state)
            {
                case 0:
                case 1:
                    detail = GetShelterDirectionHint(shelterDist);
                    if (state == 1) detail = "Ağabeyin tepede, domuza nişan alıyor.\n" + detail;
                    if (_assistLevel > 0) detail += "\nDomuz bu sefer daha ağır.";
                    break;
                case 2:
                case 4:
                    detail = string.Empty;
                    break;
                default:
                    detail = _storyMode ? "Babanız divana çağırıyor.\n" + endHint : endHint;
                    break;
            }

            if (state != _objectiveState)
            {
                _objectiveState = state;
                _lastObjectiveDetail = detail;
                string objective;
                switch (state)
                {
                    case 0: objective = "Domuzdan kaç: eski av kulesine koş"; break;
                    case 1: objective = "Kaçmaya devam et"; break;
                    case 2: objective = "Ağabeyin domuzu vurdu"; break;
                    case 4: objective = "Kuleye sığındın"; break;
                    default: objective = _storyMode ? "Saraya dön" : "Av bitti"; break;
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
            _hud.ShowToast(title, subtitle, color, duration);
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

        private IEnumerator FadeIn(float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                if (_hud != null) _hud.SetFade01(1f - t / duration);
                yield return null;
            }
            if (_hud != null) _hud.SetFade01(0f);
        }

        private IEnumerator FadeOut(float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                if (_hud != null) _hud.SetFade01(t / duration);
                if (_ambientSource != null) _ambientSource.volume = Mathf.MoveTowards(_ambientSource.volume, 0f, Time.deltaTime * 0.3f);
                yield return null;
            }
            if (_hud != null) _hud.SetFade01(1f);
        }

        /// <summary>Hub'a dönüş (Tab ya da bitişte [E]): kısa kararma, sonra ReturnToHub.</summary>
        private IEnumerator HubLeaveRoutine()
        {
            if (_storyLeaving) yield break;
            _storyLeaving = true;
            ObjectiveHUD.Set("Ormandan çıkıyorsun", "");
            yield return FadeOut(0.6f);
            UnlockCursor();
            ReturnToMainWorld();
        }

        // ------------------------------------------------------------------
        // Hikâye zinciri (Yalın'ın Chapter II'si) — YALNIZCA hikâyeden gelindiyse
        // Kılıç İdmanı (hikâyede) PlayerPrefs "story_chain" = "ch2" bırakır; açılışta okunur ve silinir.
        // Hub portalından açılınca anahtar yoktur: oyun ReturnToHub ile biter, ek satır çıkmaz.
        // Hikâyede kovalamaca bitince ağabeyin sözü ve saraydan gelen çağrı altyazıyla gelir;
        // [E] ile saraya dönülür (av yeri uzak: kısa kararma) → DivanCall (İmparator sefere çağırıyor).
        // Hikâyede tekrar dene (R) yoktur; hub'a yalnızca Tab ile dönülür.
        // ------------------------------------------------------------------

        private const string StoryChainKey = "story_chain";
        private const string StoryChainCh2 = "ch2";
        private const string StoryNextDefResource = "MiniGames/DivanCall_Def";
        private const string StoryNextSceneFallback = "DivanCall_Scene";
        private const string StoryNextIdFallback = "divan_call";

        private bool _storyMode;
        /// <summary>Hikâyeden (Chapter II) açıldıysa true; ağabeyin bitiş satırları yalnızca o zaman tıkla geçilir.</summary>
        public bool IsStoryMode => _storyMode;
        private bool _storyLeaving;
        private float _storyGateStart = -1f;
        private bool _storyGateReleased;

        /// <summary>Son satırlar geldikten ~1 sn sonra, tuş bırakılıp yeniden basılınca true (X ile yanlışlıkla atlanmasın).</summary>
        private bool ContinueGatePressed()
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

        private IEnumerator StoryContinueRoutine()
        {
            _storyLeaving = true;
            ObjectiveHUD.Set("Saraya dönüyorsun", "");
            if (brotherArcher != null) brotherArcher.ClearLine();
            if (_hud != null) _hud.HideCaption();
            yield return FadeOut(1.4f);

            UnlockCursor();
            string scene = StoryNextSceneFallback;
            string id = StoryNextIdFallback;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(StoryNextDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                id = def.miniGameId;
            }
            // Hikâye hiçbir durumda hub'a düşmez: sahne Build Settings'te yoksa yalnızca hata yazılır
            // (MabeynRoute zaten Mabeyn yoksa doğrudan divana geçer).
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[BoarChase] Hikâye: " + scene + " Build Settings'te yok — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }
            // Av dönüşü (uzun yol kararmada geçer): saraya dış kapıdan girilir, Mabeyn avlusundan divana yürünür.
            // Mabeyn sahnesi yoksa MabeynRoute doğrudan divana geçer.
            MiniGames.MabeynWalk.MabeynRoute.Go(MiniGames.MabeynWalk.MabeynRoute.Dis, MiniGames.MabeynWalk.MabeynRoute.Divan,
                scene, id, MiniGames.MabeynWalk.MabeynRoute.Ch2Evening);
        }
    }
}
