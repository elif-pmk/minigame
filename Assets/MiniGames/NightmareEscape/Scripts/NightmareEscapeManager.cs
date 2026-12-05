using System.Collections;
using System.Text;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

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

    public class NightmareEscapeManager : MonoBehaviour
    {
        private const string SpeakerThought = "<color=#B9C8FF><i>Şehzade (içinden)</i></color>\n";
        private const string SpeakerMonster = "<color=#E89A8A><b>Canavar Sultan</b></color>\n";

        [Header("Kabus Kaçış Ayarları")]
        public float monsterBaseSpeed = 5.4f;
        public float monsterCatchDist = 1.75f;
        public int swordStrikesRequired = 3;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public NightmareEscapeEnvironment environment;
        public Camera mainCamera;

        private FirstPersonController _fpsPlayer;
        private AudioSource _sfxSource;
        private AudioSource _heartbeatSource;
        private TrainingHUDRefs _hud;

        // Yalın'ın HUD diliyle uyumlu ortak sinematik öğeler
        private Image _crosshairDot;
        private TextMeshProUGUI _centerPromptText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private float _subtitleTimer;
        private Image _fadeImage;
        private Color _fadeColor = Color.black;
        private float _fadeAlpha;

        // 2B. Perde: Kılıçla Karşı Koyma Çubuğu
        private GameObject _clashPanel;
        private TextMeshProUGUI _clashPromptText;
        private Image _clashBarFill;

        // Durum
        private NightmareAct _act = NightmareAct.Act1_CorridorEscape;
        private bool _isTransitioning;
        private Vector3 _checkpointPos;
        private float _monsterZ;
        private float _stumbleTimer;
        private float _heartbeatTimer;
        private float _monsterStepTimer;
        private float _cameraShake;
        private int _doorsOpened;

        // 2B. Perde Kılıç Karşılaşması
        private int _strikesLanded;
        private float _lungeProgress;
        private bool _lungeActive;
        private float _betweenLungeTimer;

        private void Start()
        {
            BuildEnvironmentIfNeeded();
            SetupCameraAndPlayer();
            SetupAudio();
            BuildHUD();

            MissionBriefing.Show(
                "KABUSTAN KAÇIŞ",
                "Babamız sultan bir canavar suretinde koridorlarda peşimizde. Taht salonuna ulaşıp ilk abimizin kılıcıyla ona karşı koy.",
                new[]
                {
                    "Koridorda [WASD] ve [Shift] ile koş, devrilmiş engellerden [Space] ile atla.",
                    "Kapalı saray kapılarına yaklaşınca [E] ile aç ve yakalanmadan taht salonuna ulaş.",
                    "Taht salonundaki kaideden ilk abinin kılıcını [E] ile al; canavar saldırırken [Space] veya [Sol Tık] ile 3 kez karşı koy.",
                    "Sabah uyandığında saray penceresine gidip [E] ile şehre bak."
                },
                "Koş: WASD + Shift  •  Atla: Space  •  Bak: Fare  •  Etkileşim: E  •  Kılıç: Space / Sol Tık  •  [H] Kart  •  [Tab] Çıkış");

            StartNewGame();
        }

        public void BuildEnvironmentIfNeeded()
        {
            if (environment == null) environment = FindFirstObjectByType<NightmareEscapeEnvironment>();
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
            mainCamera.fieldOfView = 66f;

            GameObject playerGo = new GameObject("FPS_NightmarePlayer");
            _fpsPlayer = playerGo.AddComponent<FirstPersonController>();
            _fpsPlayer.walkSpeed = 6.4f;
            _fpsPlayer.sprintSpeed = 9.4f;
            _fpsPlayer.jumpVelocity = 8.4f;
            _fpsPlayer.worldBoundaryRadius = 500f;
        }

        private void SetupAudio()
        {
            AudioSource[] srcs = GetComponents<AudioSource>();
            while (srcs.Length < 2)
            {
                gameObject.AddComponent<AudioSource>();
                srcs = GetComponents<AudioSource>();
            }
            _sfxSource = srcs[0];
            _heartbeatSource = srcs[1];
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _heartbeatSource.playOnAwake = false;
            _heartbeatSource.spatialBlend = 0f;
        }

        private void BuildHUD()
        {
            _hud = TrainingHUDBuilder.BuildHUD(
                "Kabustan Kaçış",
                "WASD + Shift: Koş  •  Space: Atla / Kılıç  •  Fare: Bak  •  E: Kapı / Kılıç / Pencere  •  H: Kart  •  Tab: Rüya Alemi",
                "Rüya Alemi [Tab]",
                StartNewGame,
                () => MiniGameSession.ReturnToHub());

            ObjectiveHUD.TopOffset = 96f;

            // Nişan noktası
            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", _hud.RootRect,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.55f));
            _crosshairDot = dot.GetComponent<Image>();
            _crosshairDot.raycastTarget = false;

            // Orta-alt etkileşim yazısı (36pt sıcak krem)
            _centerPromptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", _hud.RootRect, "", 36f, FontStyles.Bold,
                new Color(1f, 0.93f, 0.72f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(960f, 64f));
            _centerPromptText.gameObject.SetActive(false);

            // Sinematik Altyazı Bandı (1300x160, 30pt)
            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 92f), new Vector2(1300f, 160f), new Color(0.03f, 0.03f, 0.04f, 0.78f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;

            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 30f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(32f, 14f, 32f, 14f);
            _subtitleText.lineSpacing = 8f;
            _subtitlePanel.SetActive(false);

            // 2B. Perde: Kılıçla Karşı Koyma Paneli
            RectTransform cRt = TrainingHUDBuilder.CreatePanel(
                "SwordClashPanel", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 84f), new Vector2(860f, 134f),
                new Color(0.09f, 0.06f, 0.08f, 0.94f));
            _clashPanel = cRt.gameObject;

            TrainingHUDBuilder.CreatePanel(
                "ClashGoldLine", cRt,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 4f), new Color(0.96f, 0.78f, 0.36f, 1f));

            _clashPromptText = TrainingHUDBuilder.CreateText(
                "ClashPrompt", cRt, "Canavar yaklaşıyor — [Space] veya [Sol Tık] ile karşı koy!", 28f, FontStyles.Bold,
                new Color(1f, 0.90f, 0.68f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(820f, 42f));

            RectTransform barBg = TrainingHUDBuilder.CreatePanel(
                "ClashBarBg", cRt,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(720f, 22f),
                new Color(0.18f, 0.12f, 0.16f, 1f));

            RectTransform barFill = TrainingHUDBuilder.CreatePanel(
                "ClashBarFill", barBg,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(3f, 0f), new Vector2(0f, -6f),
                new Color(0.92f, 0.28f, 0.24f, 1f));
            _clashBarFill = barFill.GetComponent<Image>();
            _clashPanel.SetActive(false);

            // Sinematik Ekran Kararması / Beyaz Uyanış Flaş Katmanı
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
            SetFade(Color.black, 0f);

            environment.ResetDoorsAndSword();
            _doorsOpened = 0;
            _stumbleTimer = 0f;
            _strikesLanded = 0;
            _lungeActive = false;
            _cameraShake = 0f;

            EnterAct1Corridor();
        }

        private void EnterAct1Corridor()
        {
            _act = NightmareAct.Act1_CorridorEscape;
            SetAtmosphere(isMorning: false);

            _clashPanel.SetActive(false);
            _subtitlePanel.SetActive(false);
            _hud.SummaryPanel.SetActive(false);
            _crosshairDot.enabled = true;
            SetCenterPrompt(null);

            _checkpointPos = NightmareEscapeEnvironment.CorridorSpawn;
            _monsterZ = -9.0f;
            environment.MonsterTransform.position = new Vector3(0f, 0f, _monsterZ);

            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, NightmareEscapeEnvironment.CorridorSpawn, 0f);

            ObjectiveHUD.Set("Taht salonuna ulaş", "Engellerden atla [Space], kapıları aç [E] — yakalanma");
            PlaySfx("monster_roar", 0.90f);
            ShowSubtitle(SpeakerThought + "Babamın sesi koridorda yankılanıyor... Ama bu artık o değil. Taht salonuna yetişmeliyim!", 4.2f);
            UpdateHUD();
        }

        private void EnterAct2AGrabSword()
        {
            _act = NightmareAct.Act2A_GrabSword;
            ObjectiveHUD.Set("İlk abinin kılıcını al", "Taht salonunun ortasındaki kaideye yaklaşıp [E] tuşuna bas");
            ShowSubtitle(SpeakerThought + "Taht salonundayım! Orada... İlk abimin kılıcı kaidede parlıyor!", 3.8f);
            UpdateHUD();
        }

        private void EnterAct2BSwordConfrontation()
        {
            _act = NightmareAct.Act2B_SwordConfrontation;
            _fpsPlayer.SetInputLocked(true);
            SetCenterPrompt(null);
            _crosshairDot.enabled = false;

            if (environment.PedestalSwordObject != null) environment.PedestalSwordObject.SetActive(false);
            environment.AttachFirstPersonSword(mainCamera.transform);
            PlaySfx("sword_pickup", 0.90f);

            // Oyuncu kılıçla koridor girişine (canavara) döner
            Vector3 standPos = new Vector3(0f, 1.66f, 114.5f);
            mainCamera.transform.position = standPos;
            mainCamera.transform.LookAt(new Vector3(0f, 2.0f, 102f));

            _monsterZ = 102f;
            environment.MonsterTransform.position = new Vector3(0f, 0f, _monsterZ);
            environment.MonsterTransform.LookAt(new Vector3(0f, 0f, 114.5f));

            _strikesLanded = 0;
            _lungeActive = false;
            _betweenLungeTimer = 1.0f;
            _clashPanel.SetActive(true);

            ObjectiveHUD.Set("Canavar Sultan'a kılıçla karşı koy", "Karşı koyma: 0 / " + swordStrikesRequired);
            ShowSubtitle(SpeakerMonster + "\"Benden kaçamazsın... Tahtın gölgesi seni yutacak!\"", 3.2f);
            PlaySfx("monster_roar", 0.95f);
            UpdateHUD();
        }

        private IEnumerator WakeUpMorningRoutine()
        {
            _isTransitioning = true;
            _clashPanel.SetActive(false);
            PlaySfx("monster_vanish", 0.95f);

            // Canavar gölgeye karışıp kaybolurken ekran beyaza patlar (ani uyanış!)
            float vanishT = 0f;
            while (vanishT < 0.85f)
            {
                vanishT += Time.deltaTime;
                float k = Mathf.Clamp01(vanishT / 0.85f);
                environment.MonsterTransform.localScale = Vector3.one * Mathf.Lerp(1f, 0.02f, k);
                SetFade(Color.white, k);
                yield return null;
            }
            environment.MonsterTransform.gameObject.SetActive(false);
            if (environment.FirstPersonSwordPivot != null) environment.FirstPersonSwordPivot.gameObject.SetActive(false);

            // Sabah odasına geçiş
            _act = NightmareAct.Act3_MorningRoom;
            SetAtmosphere(isMorning: true);
            PlaySfx("morning_chime", 0.78f);

            _crosshairDot.enabled = true;
            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, NightmareEscapeEnvironment.MorningBedSpawn, 25f);

            // Beyazdan berrak sabaha açılış
            float wakeT = 0f;
            while (wakeT < 1.1f)
            {
                wakeT += Time.deltaTime;
                SetFade(Color.white, 1f - Mathf.Clamp01(wakeT / 1.1f));
                yield return null;
            }
            SetFade(Color.white, 0f);
            _isTransitioning = false;

            ObjectiveHUD.Set("Kendini toparla ve pencereden şehre bak", "Saray penceresine yaklaşıp [E] tuşuna bas");
            ShowSubtitle(SpeakerThought + "Nefes nefese uyandım... Sabah olmuş. Kâbus bitti ama ağırlığı hâlâ omuzlarımda.", 4.5f);
            UpdateHUD();
        }

        private IEnumerator WindowReflectionRoutine()
        {
            _act = NightmareAct.Act4_WindowReflection;
            _isTransitioning = true;
            _fpsPlayer.SetInputLocked(true);
            SetCenterPrompt(null);
            _crosshairDot.enabled = false;
            ObjectiveHUD.Hide();

            Vector3 startPos = mainCamera.transform.position;
            Quaternion startRot = mainCamera.transform.rotation;
            Vector3 targetPos = NightmareEscapeEnvironment.MorningWindowPos + new Vector3(0f, 1.72f, -0.35f);
            Quaternion targetRot = Quaternion.LookRotation((NightmareEscapeEnvironment.MorningRoomCenter + new Vector3(2f, 1.5f, 36f) - targetPos).normalized);

            float t = 0f;
            while (t < 1.1f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.1f));
                mainCamera.transform.position = Vector3.Lerp(startPos, targetPos, k);
                mainCamera.transform.rotation = Quaternion.Slerp(startRot, targetRot, k);
                yield return null;
            }

            PlaySfx("morning_chime", 0.70f);
            ShowSubtitle(SpeakerThought + "Güneş şehrin kubbelerine vuruyor... Kâbus dağıldı, geriye hakikat kaldı.", 3.6f);
            yield return new WaitForSeconds(3.7f);

            ShowSubtitle(SpeakerThought + "Artık yalnızca kendi hayatımdan değil, koca bir imparatorluğun geleceğinden de sorumluyum.", 4.2f);
            yield return new WaitForSeconds(4.3f);

            _subtitlePanel.SetActive(false);
            _hud.SummaryTitleText.text = "Kabustan Uyandın";
            _hud.SummaryTitleText.color = new Color(0.97f, 0.83f, 0.45f);
            _hud.SummaryScoreText.text = "Yeni Bir Sabah";
            _hud.SummaryScoreText.fontSize = 34f;
            _hud.SummaryDetailsText.text =
                "Koridorlardaki engelleri aşıp taht salonuna ulaştın ve ilk abinin kılıcıyla kâbusa karşı koydun.\n\n" +
                "<i>Artık yalnızca kendi hayatından değil, koca bir imparatorluğun geleceğinden de sorumlusun.</i>";
            _hud.SummaryPanel.SetActive(true);
            _isTransitioning = false;
        }

        private void Update()
        {
            if (MissionBriefing.BlocksInput) return;

            HandleGlobalShortcuts();
            UpdateSubtitleTimer();

            if (_isTransitioning) return;

            float dt = Time.deltaTime;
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
                    UpdateAct3MorningRoom();
                    break;
            }
        }

        private void HandleGlobalShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.rKey.wasPressedThisFrame) StartNewGame();
            else if (kb.tabKey.wasPressedThisFrame) MiniGameSession.ReturnToHub();
        }

        private void UpdateAct1Corridor(float dt)
        {
            if (_stumbleTimer > 0f)
            {
                _stumbleTimer = Mathf.Max(0f, _stumbleTimer - dt);
                _fpsPlayer.walkSpeed = 3.2f;
                _fpsPlayer.sprintSpeed = 4.6f;
            }
            else
            {
                _fpsPlayer.walkSpeed = 6.4f;
                _fpsPlayer.sprintSpeed = 9.4f;
            }

            Vector3 p = _fpsPlayer.transform.position;
            p.x = Mathf.Clamp(p.x, -3.1f, 3.1f);
            p.z = Mathf.Clamp(p.z, -2f, 125f);

            // Kapalı kapılar geçişi engeller; yaklaşınca [E] ile açılır
            CorridorDoor nearestClosedDoor = null;
            for (int i = 0; i < environment.Doors.Count; i++)
            {
                CorridorDoor d = environment.Doors[i];
                if (d.IsOpen) continue;
                if (p.z > d.Z - 0.85f && p.z < d.Z + 0.5f) p.z = d.Z - 0.85f;
                if (Mathf.Abs(d.Z - p.z) < 3.4f) nearestClosedDoor = d;
            }
            _fpsPlayer.transform.position = p;

            if (nearestClosedDoor != null)
            {
                SetCenterPrompt("[E]  Saray kapısını aç");
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    nearestClosedDoor.IsOpen = true;
                    _doorsOpened++;
                    _checkpointPos = new Vector3(0f, 0f, nearestClosedDoor.Z + 1.5f);
                    PlaySfx("door_open", 0.85f);
                    ObjectiveHUD.SetDetail("Açılan kapı: " + _doorsOpened + " / " + environment.Doors.Count);
                }
            }
            else
            {
                SetCenterPrompt(null);
            }

            // Engellerden atlama kontrolü
            for (int i = 0; i < environment.Obstacles.Count; i++)
            {
                CorridorObstacle o = environment.Obstacles[i];
                if (o.Cooldown > 0f) { o.Cooldown -= dt; continue; }
                if (Mathf.Abs(p.z - o.Z) < o.HalfDepth + 0.3f && p.y < o.JumpHeight)
                {
                    o.Cooldown = 1.2f;
                    _stumbleTimer = 0.65f;
                    PlaySfx("stumble", 0.85f);
                    ShowSubtitle(SpeakerThought + "Engele takıldım! [Space] ile üzerinden atlamalıyım!", 1.8f);
                }
            }

            // Canavar Sultan koridorda peşimizden geliyor
            float gap = p.z - _monsterZ;
            float speed = monsterBaseSpeed + (gap > 16f ? 3.5f : (gap > 10f ? 1.4f : 0f));
            _monsterZ += speed * dt;
            environment.MonsterTransform.position = new Vector3(Mathf.Sin(Time.time * 2.2f) * 0.45f, 0f, _monsterZ);
            environment.MonsterTransform.LookAt(new Vector3(p.x, 0f, p.z));

            UpdateChaseTensionAudio(dt, gap);

            // Yakalandıysa son kapı noktasından anında devam et
            if (gap <= monsterCatchDist)
            {
                PlaySfx("monster_roar", 0.95f);
                _fpsPlayer.Initialize(mainCamera, _checkpointPos, 0f);
                _monsterZ = _checkpointPos.z - 11.5f;
                environment.MonsterTransform.position = new Vector3(0f, 0f, _monsterZ);
                ShowSubtitle(SpeakerMonster + "\"Kaçamazsın!\" — Son kapıdan tekrar fırladın!", 2.4f);
                return;
            }

            // Taht salonuna ulaştı!
            if (p.z >= 104.5f)
            {
                EnterAct2AGrabSword();
                return;
            }

            UpdateHUD();
        }

        private void UpdateAct2AGrabSword(float dt)
        {
            Vector3 p = _fpsPlayer.transform.position;
            p.x = Mathf.Clamp(p.x, -9.5f, 9.5f);
            p.z = Mathf.Clamp(p.z, 103f, 124f);
            _fpsPlayer.transform.position = p;

            // Canavar koridordan taht salonu kapısına doğru yaklaşıyor (ama kılıcı alana kadar 100m'de bekler)
            _monsterZ = Mathf.MoveTowards(_monsterZ, 101f, monsterBaseSpeed * dt);
            environment.MonsterTransform.position = new Vector3(0f, 0f, _monsterZ);

            float distToSword = Vector2.Distance(
                new Vector2(p.x, p.z),
                new Vector2(NightmareEscapeEnvironment.SwordPedestalPos.x, NightmareEscapeEnvironment.SwordPedestalPos.z));

            if (distToSword <= 3.6f)
            {
                SetCenterPrompt("[E]  İlk abinin kılıcını al");
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    EnterAct2BSwordConfrontation();
                }
            }
            else
            {
                SetCenterPrompt(null);
            }
        }

        private void UpdateAct2BConfrontation(float dt)
        {
            Vector3 baseCam = new Vector3(0f, 1.66f, 114.5f);
            if (_cameraShake > 0f)
            {
                _cameraShake = Mathf.Max(0f, _cameraShake - dt * 1.8f);
                baseCam += new Vector3((Random.value - 0.5f) * _cameraShake * 0.35f, (Random.value - 0.5f) * _cameraShake * 0.35f, 0f);
            }
            mainCamera.transform.position = baseCam;
            mainCamera.transform.LookAt(new Vector3(0f, 2.0f, _monsterZ));

            if (!_lungeActive)
            {
                _betweenLungeTimer -= dt;
                if (_betweenLungeTimer <= 0f)
                {
                    _lungeActive = true;
                    _lungeProgress = 0f;
                    PlaySfx("monster_roar", 0.85f);
                    _clashPromptText.text = "Canavar saldırıyor — [Space] veya [Sol Tık] ile kılıcı savur!";
                }
                return;
            }

            _lungeProgress += dt / 1.45f;
            float clamped = Mathf.Clamp01(_lungeProgress);
            _monsterZ = Mathf.Lerp(102.5f, 112.2f, clamped);
            environment.MonsterTransform.position = new Vector3(0f, 0f, _monsterZ);
            if (_clashBarFill != null) _clashBarFill.rectTransform.sizeDelta = new Vector2(714f * clamped, -6f);

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool slashPressed = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
                                || (!overUI && mouse != null && mouse.leftButton.wasPressedThisFrame);

            if (slashPressed && clamped >= 0.18f)
            {
                environment.TriggerSwordSlashVisual();
                PlaySfx("sword_clash", 0.92f);
                _strikesLanded++;
                _cameraShake = 0.35f;
                _lungeActive = false;
                _betweenLungeTimer = 0.80f;
                _monsterZ = 102.5f;
                environment.MonsterTransform.position = new Vector3(0f, 0f, _monsterZ);
                if (_clashBarFill != null) _clashBarFill.rectTransform.sizeDelta = new Vector2(0f, -6f);

                ObjectiveHUD.SetDetail("Karşı koyma: " + _strikesLanded + " / " + swordStrikesRequired);

                if (_strikesLanded >= swordStrikesRequired)
                {
                    StartCoroutine(WakeUpMorningRoutine());
                }
                else
                {
                    ShowSubtitle(SpeakerThought + "Kılıç gölgeyi yardı! Bir kez daha karşı koy!", 1.8f);
                    _clashPromptText.text = "Geri püskürttün — tekrar hazırlan!";
                }
                return;
            }

            if (clamped >= 1f)
            {
                // Zamanında vuramadıysa geri savrulup aynı hamleyi tekrar dener
                _cameraShake = 0.42f;
                PlaySfx("stumble", 0.90f);
                _lungeActive = false;
                _betweenLungeTimer = 0.75f;
                _monsterZ = 102.5f;
                environment.MonsterTransform.position = new Vector3(0f, 0f, _monsterZ);
                if (_clashBarFill != null) _clashBarFill.rectTransform.sizeDelta = new Vector2(0f, -6f);
                ShowSubtitle(SpeakerThought + "Sendeledim — kılıcı daha hızlı savurmalıyım!", 1.8f);
            }
        }

        private void UpdateAct3MorningRoom()
        {
            Vector3 p = _fpsPlayer.transform.position;
            Vector3 c = NightmareEscapeEnvironment.MorningRoomCenter;
            p.x = Mathf.Clamp(p.x, c.x - 4.4f, c.x + 4.4f);
            p.z = Mathf.Clamp(p.z, c.z - 4.4f, c.z + 4.4f);
            _fpsPlayer.transform.position = p;

            float winDist = Vector2.Distance(
                new Vector2(p.x, p.z),
                new Vector2(NightmareEscapeEnvironment.MorningWindowPos.x, NightmareEscapeEnvironment.MorningWindowPos.z));

            if (winDist <= 2.6f)
            {
                SetCenterPrompt("[E]  Saray penceresinden şehre bak");
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    StartCoroutine(WindowReflectionRoutine());
                }
            }
            else
            {
                SetCenterPrompt(null);
            }
        }

        private void UpdateChaseTensionAudio(float dt, float gap)
        {
            float prox = 1f - Mathf.Clamp01((gap - monsterCatchDist) / 14f);
            _heartbeatTimer -= dt;
            if (_heartbeatTimer <= 0f)
            {
                _heartbeatTimer = Mathf.Lerp(1.05f, 0.38f, prox);
                AudioClip hb = NightmareEscapeAudio.GetClip("heartbeat");
                if (hb != null && _heartbeatSource != null) _heartbeatSource.PlayOneShot(hb, Mathf.Lerp(0.14f, 0.80f, prox));
            }

            _monsterStepTimer -= dt;
            if (_monsterStepTimer <= 0f)
            {
                _monsterStepTimer = 0.52f;
                PlaySfx("heavy_step", Mathf.Lerp(0.18f, 0.78f, prox));
            }
        }

        private void SetAtmosphere(bool isMorning)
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
                mainCamera.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = new Color(0.84f, 0.88f, 0.94f, 1f);
                RenderSettings.fogColor = new Color(0.86f, 0.88f, 0.86f, 1f);
                RenderSettings.fogDensity = 0.008f;
                RenderSettings.ambientIntensity = 1.05f;
                if (sun != null)
                {
                    sun.color = new Color(1.0f, 0.93f, 0.78f);
                    sun.intensity = 1.3f;
                }
            }
            else
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = new Color(0.06f, 0.03f, 0.08f, 1f);
                RenderSettings.fogColor = new Color(0.08f, 0.04f, 0.10f, 1f);
                RenderSettings.fogDensity = 0.032f;
                RenderSettings.ambientIntensity = 0.45f;
                if (sun != null)
                {
                    sun.color = new Color(0.68f, 0.34f, 0.42f);
                    sun.intensity = 0.55f;
                }
            }
        }

        private void UpdateHUD()
        {
            if (_hud == null) return;
            if (_act == NightmareAct.Act1_CorridorEscape)
            {
                float rem = Mathf.Max(0f, 104.5f - _fpsPlayer.transform.position.z);
                _hud.ScoreText.text = "Taht Salonuna: " + Mathf.CeilToInt(rem) + " m";
                _hud.AttemptsText.text = "Kabus Koridoru";
                _hud.HistoryText.text = Cursor.lockState == CursorLockMode.Locked ? "Fare kilitli (Esc ile aç)" : "Etrafa bakmak için ekrana tıkla";
            }
            else if (_act == NightmareAct.Act2A_GrabSword || _act == NightmareAct.Act2B_SwordConfrontation)
            {
                _hud.ScoreText.text = "Karşı Koyma: " + _strikesLanded + " / " + swordStrikesRequired;
                _hud.AttemptsText.text = "Taht Salonu";
                _hud.HistoryText.text = "";
            }
            else
            {
                _hud.ScoreText.text = "Sabah — Saray Odası";
                _hud.AttemptsText.text = "Uyanış";
                _hud.HistoryText.text = "";
            }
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
            _fadeAlpha = Mathf.Clamp01(alpha);
            if (_fadeImage != null) _fadeImage.color = new Color(_fadeColor.r, _fadeColor.g, _fadeColor.b, _fadeAlpha);
        }

        private void PlaySfx(string key, float volume)
        {
            if (_sfxSource == null) return;
            AudioClip clip = NightmareEscapeAudio.GetClip(key);
            if (clip != null) _sfxSource.PlayOneShot(clip, volume);
        }
    }
}
