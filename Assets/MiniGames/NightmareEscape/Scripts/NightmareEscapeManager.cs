using System.Collections;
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

        private const float StandingEyeHeight = 1.66f;
        private const float CrouchedEyeHeight = 0.90f;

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

        // Durum & 3 Kanatlı Takip
        private NightmareAct _act = NightmareAct.Act1_CorridorEscape;
        private bool _isTransitioning;
        private Vector3 _checkpointPos;
        private float _checkpointYaw;
        private Vector3 _checkpointMonsterPos;
        private int _checkpointMonsterWp;

        private Vector3 _monsterPos;
        private int _monsterWpIndex;
        private float _stumbleTimer;
        private float _heartbeatTimer;
        private float _monsterStepTimer;
        private float _cameraShake;
        private int _doorsOpened;
        private bool _announcedCorner1;
        private bool _announcedCorner2;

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
                "Babamız sultan bir canavar suretinde kıvrımlı saray koridorlarında peşimizde. 90 derecelik dönüşleri ve engelleri aşıp taht salonuna ulaş, ilk abinin kılıcıyla ona karşı koy.",
                new[]
                {
                    "Koridorlarda [WASD] + [Shift] ile koş; devrilmiş sütun ve yarıklardan [Space] ile atla.",
                    "Alçak kırık kirişlerin altından [Ctrl] veya [C] ile eğilerek geç; devrilmiş mobilya ve sallanan avizelerden sıyrıl.",
                    "Kapalı saray kapılarına yaklaşınca [E] ile aç, köşelerden dönerek taht salonuna ulaş.",
                    "Taht salonundaki kaideden ilk abinin kılıcını [E] ile al; canavar saldırırken [Space] veya [Sol Tık] ile 3 kez karşı koy.",
                    "Sabah uyandığında saray penceresine gidip [E] ile şehre bak."
                },
                "Koş: WASD + Shift  •  Atla: Space  •  Eğil: Ctrl / C  •  Etkileşim: E  •  Kılıç: Space / Sol Tık  •  [H] Kart  •  [Tab] Çıkış");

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
            _fpsPlayer.eyeHeight = StandingEyeHeight;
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
                "WASD + Shift: Koş  •  Space: Atla / Kılıç  •  Ctrl / C: Eğil  •  E: Kapı / Kılıç / Pencere  •  H: Kart  •  Tab: Rüya Alemi",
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
            _announcedCorner1 = false;
            _announcedCorner2 = false;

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
            _checkpointYaw = 0f;
            _checkpointMonsterPos = new Vector3(0f, 0f, -9.0f);
            _checkpointMonsterWp = 0;

            _monsterPos = _checkpointMonsterPos;
            _monsterWpIndex = 0;
            environment.MonsterTransform.position = _monsterPos;

            _fpsPlayer.eyeHeight = StandingEyeHeight;
            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, NightmareEscapeEnvironment.CorridorSpawn, 0f);

            ObjectiveHUD.Set("Taht salonuna ulaş", "Atla [Space] • Eğil [Ctrl/C] • Kapıları aç [E] — yakalanma");
            PlaySfx("monster_roar", 0.90f);
            ShowSubtitle(SpeakerThought + "Babamın sesi sarayda yankılanıyor... Ama bu artık o değil. Kanatları aşıp taht salonuna yetişmeliyim!", 4.2f);
            UpdateHUD();
        }

        private void EnterAct2AGrabSword()
        {
            _act = NightmareAct.Act2A_GrabSword;
            _fpsPlayer.eyeHeight = StandingEyeHeight;
            ObjectiveHUD.Set("İlk abinin kılıcını al", "Taht salonunun ortasındaki kaideye yaklaşıp [E] tuşuna bas");
            ShowSubtitle(SpeakerThought + "Taht salonundayım! Orada... İlk abimin kılıcı kaidede parlıyor!", 3.8f);
            UpdateHUD();
        }

        private void EnterAct2BSwordConfrontation()
        {
            _act = NightmareAct.Act2B_SwordConfrontation;
            _fpsPlayer.eyeHeight = StandingEyeHeight;
            _fpsPlayer.SetInputLocked(true);
            SetCenterPrompt(null);
            _crosshairDot.enabled = false;

            if (environment.PedestalSwordObject != null) environment.PedestalSwordObject.SetActive(false);
            environment.AttachFirstPersonSword(mainCamera.transform);
            PlaySfx("sword_pickup", 0.90f);

            // Oyuncu kılıçla taht salonu kapısına (canavara) döner (X = 38)
            Vector3 standPos = new Vector3(38f, StandingEyeHeight, 96.0f);
            mainCamera.transform.position = standPos;
            mainCamera.transform.LookAt(new Vector3(38f, 2.0f, 84.5f));

            _monsterPos = new Vector3(38f, 0f, 84.5f);
            environment.MonsterTransform.position = _monsterPos;
            environment.MonsterTransform.LookAt(new Vector3(38f, 0f, 96.0f));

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

            _act = NightmareAct.Act3_MorningRoom;
            SetAtmosphere(isMorning: true);
            PlaySfx("morning_chime", 0.78f);

            _crosshairDot.enabled = true;
            _fpsPlayer.eyeHeight = StandingEyeHeight;
            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, NightmareEscapeEnvironment.MorningBedSpawn, 25f);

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
                "Sarayın üç kanadındaki engelleri aşıp taht salonuna ulaştın ve ilk abinin kılıcıyla kâbusa karşı koydun.\n\n" +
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
            Keyboard kb = Keyboard.current;
            bool crouchHeld = kb != null && (kb.leftCtrlKey.isPressed || kb.cKey.isPressed);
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

            Vector3 p = ClampToMultiWingCorridor(_fpsPlayer.transform.position);

            // 3D Kapı çarpışma ve [E] ile açma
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

            // 4 Farklı Engel Türü Kontrolü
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
                        _stumbleTimer = 0.65f;
                        PlaySfx("stumble", 0.88f);
                        ShowSubtitle(SpeakerThought + "Sallanan avizeye çarptım! Zamanlayıp yanından geç ya da [Ctrl/C] ile eğil!", 2.1f);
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
                        float targetLat = pushSign * (o.HalfWidth + 0.30f);
                        Vector3 pushed = o.Position + o.Forward * along + o.Right * targetLat;
                        p.x = pushed.x;
                        p.z = pushed.z;

                        if (o.Cooldown <= 0f)
                        {
                            o.Cooldown = 1.0f;
                            _stumbleTimer = 0.38f;
                            PlaySfx("stumble", 0.72f);
                            ShowSubtitle(SpeakerThought + "Devrilmiş mobilyaya çarptım! Açık taraftan sıyrılmalıyım!", 1.8f);
                        }
                    }
                }
                else if (o.Kind == PalaceObstacleKind.JumpOver)
                {
                    if (o.Cooldown <= 0f && Mathf.Abs(along) < o.HalfDepth + 0.28f && Mathf.Abs(lateral) < o.HalfWidth && p.y < o.RequiredJumpHeight)
                    {
                        o.Cooldown = 1.2f;
                        _stumbleTimer = 0.65f;
                        PlaySfx("stumble", 0.85f);
                        ShowSubtitle(SpeakerThought + "Engele takıldım! [Space] ile üzerinden atlamalıyım!", 1.8f);
                    }
                }
                else if (o.Kind == PalaceObstacleKind.DuckUnder)
                {
                    if (o.Cooldown <= 0f && Mathf.Abs(along) < o.HalfDepth + 0.28f && Mathf.Abs(lateral) < o.HalfWidth && _fpsPlayer.eyeHeight > o.MaxDuckEyeHeight)
                    {
                        o.Cooldown = 1.2f;
                        _stumbleTimer = 0.65f;
                        PlaySfx("stumble", 0.85f);
                        ShowSubtitle(SpeakerThought + "Kirişe çarptım! [Ctrl] veya [C] ile eğilerek altından geçmeliyim!", 2.0f);
                    }
                }
            }

            p = ClampToMultiWingCorridor(p);
            _fpsPlayer.transform.position = p;

            if (nearestClosedDoor != null)
            {
                SetCenterPrompt("[E]  Saray kapısını aç");
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    nearestClosedDoor.IsOpen = true;
                    _doorsOpened++;
                    PlaySfx("door_open", 0.85f);
                    ObjectiveHUD.SetDetail("Açılan kapı: " + _doorsOpened + " / " + environment.Doors.Count);

                    if (nearestDoorIndex == 0)
                    {
                        _checkpointPos = new Vector3(0f, 0f, 36f);
                        _checkpointYaw = 90f;
                        _checkpointMonsterPos = new Vector3(0f, 0f, 23f);
                        _checkpointMonsterWp = 0;
                        if (!_announcedCorner1)
                        {
                            _announcedCorner1 = true;
                            ShowSubtitle(SpeakerThought + "Sağa dön! Doğu galerisinden taht salonu kanadına geçmeliyim!", 2.8f);
                        }
                    }
                    else if (nearestDoorIndex == 1)
                    {
                        _checkpointPos = new Vector3(38f, 0f, 36f);
                        _checkpointYaw = 0f;
                        _checkpointMonsterPos = new Vector3(25f, 0f, 36f);
                        _checkpointMonsterWp = 1;
                        if (!_announcedCorner2)
                        {
                            _announcedCorner2 = true;
                            ShowSubtitle(SpeakerThought + "Sola dön! Taht salonu bu koridorun sonunda!", 2.8f);
                        }
                    }
                    else
                    {
                        _checkpointPos = new Vector3(38f, 0f, 84.5f);
                        _checkpointYaw = 0f;
                        _checkpointMonsterPos = new Vector3(38f, 0f, 72f);
                        _checkpointMonsterWp = 2;
                    }
                }
            }
            else
            {
                SetCenterPrompt(null);
            }

            // 3 Kanatlı Köşe Takip Eden Canavar AI
            UpdateMonsterCorridorChase(dt, p);
            float routeGap = ComputeMonsterRouteGap(p);
            UpdateChaseTensionAudio(dt, routeGap);

            float directDist = Vector2.Distance(new Vector2(_monsterPos.x, _monsterPos.z), new Vector2(p.x, p.z));
            if (directDist <= monsterCatchDist)
            {
                PlaySfx("monster_roar", 0.95f);
                _fpsPlayer.eyeHeight = StandingEyeHeight;
                _fpsPlayer.Initialize(mainCamera, _checkpointPos, _checkpointYaw);
                _monsterPos = _checkpointMonsterPos;
                _monsterWpIndex = _checkpointMonsterWp;
                environment.MonsterTransform.position = _monsterPos;
                ShowSubtitle(SpeakerMonster + "\"Kaçamazsın!\" — Son kapıdan tekrar fırladın!", 2.4f);
                return;
            }

            // Taht salonuna ulaştı!
            if (p.x > 33f && p.z >= 84.5f)
            {
                EnterAct2AGrabSword();
                return;
            }

            UpdateHUD();
        }

        private void UpdateMonsterCorridorChase(float dt, Vector3 playerPos)
        {
            int playerSeg = GetWingSegmentIndex(playerPos);
            Vector3 target;

            if (_monsterWpIndex < playerSeg && environment.MonsterRouteWaypoints != null && _monsterWpIndex < environment.MonsterRouteWaypoints.Length)
            {
                target = environment.MonsterRouteWaypoints[_monsterWpIndex];
                if (Vector2.Distance(new Vector2(_monsterPos.x, _monsterPos.z), new Vector2(target.x, target.z)) < 1.2f)
                {
                    _monsterWpIndex++;
                }
            }
            else
            {
                target = new Vector3(playerPos.x, 0f, playerPos.z);
            }

            float gap = ComputeMonsterRouteGap(playerPos);
            float speed = monsterBaseSpeed + (gap > 18f ? 3.8f : (gap > 11f ? 1.5f : 0f));

            Vector3 dir = target - _monsterPos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                Vector3 norm = dir.normalized;
                _monsterPos += norm * (speed * dt);
                Vector3 sway = new Vector3(-norm.z, 0f, norm.x) * (Mathf.Sin(Time.time * 2.4f) * 0.35f);
                environment.MonsterTransform.position = _monsterPos + sway;
                environment.MonsterTransform.LookAt(_monsterPos + norm * 3f);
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
            if (seg == 0)
            {
                return Mathf.Max(0f, 36f - p.z) + 38f + 48.5f;
            }
            if (seg == 1)
            {
                return Mathf.Max(0f, 38f - p.x) + 48.5f;
            }
            return Mathf.Max(0f, 84.5f - p.z);
        }

        private Vector3 ClampToMultiWingCorridor(Vector3 p)
        {
            // 4 koridor/salon dikdörtgeninin birleşimine en yakın noktaya pürüzsüz kilitleme
            Vector2 pt = new Vector2(p.x, p.z);
            Vector2 best = pt;
            float bestDistSq = float.MaxValue;

            CheckClampRect(pt, -3.2f, 3.2f, -2.0f, 39.2f, ref best, ref bestDistSq);    // Kanat 1
            CheckClampRect(pt, -3.2f, 41.2f, 32.8f, 39.2f, ref best, ref bestDistSq);   // Kanat 2
            CheckClampRect(pt, 34.8f, 41.2f, 32.8f, 85.0f, ref best, ref bestDistSq);   // Kanat 3
            CheckClampRect(pt, 28.5f, 47.5f, 83.5f, 108.0f, ref best, ref bestDistSq);  // Taht Salonu

            p.x = best.x;
            p.z = best.y;
            return p;
        }

        private static void CheckClampRect(Vector2 pt, float minX, float maxX, float minZ, float maxZ, ref Vector2 best, ref float bestDistSq)
        {
            Vector2 c = new Vector2(Mathf.Clamp(pt.x, minX, maxX), Mathf.Clamp(pt.y, minZ, maxZ));
            float dSq = (pt - c).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = c;
            }
        }

        private void UpdateAct2AGrabSword(float dt)
        {
            Vector3 p = _fpsPlayer.transform.position;
            p.x = Mathf.Clamp(p.x, 28.5f, 47.5f);
            p.z = Mathf.Clamp(p.z, 83.5f, 108.0f);
            _fpsPlayer.transform.position = p;

            // Canavar koridordan taht salonu kapısına (38, 0, 81.5) kadar gelip orada bekler
            Vector3 waitSpot = new Vector3(38f, 0f, 81.5f);
            if (_monsterWpIndex < 2 && environment.MonsterRouteWaypoints != null && _monsterWpIndex < environment.MonsterRouteWaypoints.Length)
            {
                Vector3 wp = environment.MonsterRouteWaypoints[_monsterWpIndex];
                _monsterPos = Vector3.MoveTowards(_monsterPos, wp, monsterBaseSpeed * dt);
                if (Vector3.Distance(_monsterPos, wp) < 1.0f) _monsterWpIndex++;
            }
            else
            {
                _monsterPos = Vector3.MoveTowards(_monsterPos, waitSpot, monsterBaseSpeed * dt);
            }
            environment.MonsterTransform.position = _monsterPos;
            environment.MonsterTransform.LookAt(new Vector3(p.x, 0f, p.z));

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
            Vector3 baseCam = new Vector3(38f, StandingEyeHeight, 96.0f);
            if (_cameraShake > 0f)
            {
                _cameraShake = Mathf.Max(0f, _cameraShake - dt * 1.8f);
                baseCam += new Vector3((Random.value - 0.5f) * _cameraShake * 0.35f, (Random.value - 0.5f) * _cameraShake * 0.35f, 0f);
            }
            mainCamera.transform.position = baseCam;
            mainCamera.transform.LookAt(new Vector3(38f, 2.0f, _monsterPos.z));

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
            _monsterPos = new Vector3(38f, 0f, Mathf.Lerp(84.5f, 93.8f, clamped));
            environment.MonsterTransform.position = _monsterPos;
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
                _monsterPos = new Vector3(38f, 0f, 84.5f);
                environment.MonsterTransform.position = _monsterPos;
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
                _cameraShake = 0.42f;
                PlaySfx("stumble", 0.90f);
                _lungeActive = false;
                _betweenLungeTimer = 0.75f;
                _monsterPos = new Vector3(38f, 0f, 84.5f);
                environment.MonsterTransform.position = _monsterPos;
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
            float prox = 1f - Mathf.Clamp01((gap - monsterCatchDist) / 16f);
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
                RenderSettings.fogDensity = 0.028f;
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
                float rem = ComputeRemainingRouteDistance(_fpsPlayer.transform.position);
                int seg = GetWingSegmentIndex(_fpsPlayer.transform.position);
                string wingLabel = seg == 0 ? "1. Kanat (Giriş)" : (seg == 1 ? "2. Kanat (Doğu Galerisi)" : "3. Kanat (Taht Geçidi)");
                _hud.ScoreText.text = "Taht Salonuna: " + Mathf.CeilToInt(rem) + " m";
                _hud.AttemptsText.text = wingLabel;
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
