using System.Text;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MiniGames.PickpocketAndPlague
{
    public enum PickpocketPlagueAct
    {
        Act1_CrowdChase,
        Act2_IdentityAndVerdict,
        Act2B_CrowdReaction,
        Act3A_DoctorConsult,
        Act3B_ReliefDispatch,
        Act4_Summary
    }

    public class PickpocketPlagueManager : MonoBehaviour
    {
        [Header("Oyun Ayarları")]
        public float catchDistance = 2.8f;
        public float reliefInteractDistance = 3.8f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public PickpocketPlagueEnvironment environment;
        public Camera mainCamera;

        private FirstPersonController _fpsPlayer;
        private AudioSource _audioSource;
        private TrainingHUDRefs _hud;

        // Ortak Etkileşim Çubuğu (1. ve 3B. Perde)
        private GameObject _actionPromptPanel;
        private TextMeshProUGUI _actionPromptText;

        // 2. Perde: Kimlik Açıklama & Hüküm Paneli
        private GameObject _verdictPanel;
        private TextMeshProUGUI _verdictHeaderText;
        private TextMeshProUGUI _verdictBodyText;
        private Button[] _verdictButtons = new Button[3];
        private TextMeshProUGUI[] _verdictButtonLabels = new TextMeshProUGUI[3];

        // 2B. Perde: Halkın Bölünmüş Tepkisi & Veba Geçişi Paneli
        private GameObject _reactionPanel;
        private TextMeshProUGUI _reactionTitleText;
        private TextMeshProUGUI _reactionBodyText;

        // 3A. Perde: Hekim İstişare Kartı
        private GameObject _doctorPanel;
        private TextMeshProUGUI _doctorCounterText;
        private TextMeshProUGUI _doctorNameText;
        private TextMeshProUGUI _doctorTitleText;
        private TextMeshProUGUI _doctorBodyText;
        private TextMeshProUGUI _docOptALabel;
        private TextMeshProUGUI _docOptBLabel;

        // Oyun Durumu
        private PickpocketPlagueAct _act = PickpocketPlagueAct.Act1_CrowdChase;
        private VerdictOption[] _verdicts;
        private PlagueConsultIssue[] _consultations;
        private int _consultIndex;

        private string _chosenVerdictTitle = "";
        private int _publicSupport = 50;
        private int _publicOppose = 50;
        private int _plagueSeverity = 82; // 0..100 (azaltmaya çalışıyoruz)

        private bool[] _stationsDispatched = new bool[3];
        private int _dispatchedCount;
        private int _nearestStationIdx = -1;
        private float _chaseElapsed;
        private float _bumpCooldown;
        private float _feedbackTimer;

        private void Start()
        {
            BuildEnvironmentIfNeeded();
            SetupCameraAndPlayer();
            SetupAudio();
            BuildHUD();
            StartNewGame();
        }

        public void BuildEnvironmentIfNeeded()
        {
            if (environment == null) environment = FindFirstObjectByType<PickpocketPlagueEnvironment>();
            if (environment == null)
            {
                GameObject go = new GameObject("PickpocketPlagueEnvironment");
                go.transform.SetParent(transform, false);
                environment = go.AddComponent<PickpocketPlagueEnvironment>();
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
            mainCamera.fieldOfView = 64f;

            GameObject playerGo = new GameObject("FPS_ChasePlayer");
            _fpsPlayer = playerGo.AddComponent<FirstPersonController>();
            _fpsPlayer.walkSpeed = 6.2f;
            _fpsPlayer.sprintSpeed = 9.0f;
            _fpsPlayer.worldBoundaryRadius = 500f;
        }

        private void SetupAudio()
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null) _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }

        private void BuildHUD()
        {
            _hud = TrainingHUDBuilder.BuildHUD(
                "YANKESİCİ TAKİBİ & VEBA SALGINI",
                "WASD + Fare: Kalabalıkta Koş  •  Shift: Depar  •  [E]: Yakala / Dağıtım Emri  •  [1]/[2]/[3]: Karar Ver  •  R: Yeniden  •  Tab: Ana Dünya",
                "Ana Dünyaya Dön [Tab]",
                StartNewGame,
                () => MiniGameSession.ReturnToHub());

            // Alt Etkileşim Banner'ı
            RectTransform promptRt = TrainingHUDBuilder.CreatePanel(
                "ActionPrompt", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 88f), new Vector2(580f, 58f),
                new Color(0.08f, 0.10f, 0.14f, 0.90f));
            _actionPromptPanel = promptRt.gameObject;
            _actionPromptText = TrainingHUDBuilder.CreateText(
                "ActionPromptText", promptRt, "[E] Yankesiciyi Yakala!", 24f, FontStyles.Bold,
                new Color(1f, 0.85f, 0.34f), TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _actionPromptPanel.SetActive(false);

            // 2. Perde: Kimlik Açıklama & Hüküm Paneli
            RectTransform vCard = TrainingHUDBuilder.CreatePanel(
                "VerdictCard", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 78f), new Vector2(920f, 380f),
                new Color(0.11f, 0.10f, 0.13f, 0.95f));
            _verdictPanel = vCard.gameObject;

            _verdictHeaderText = TrainingHUDBuilder.CreateText(
                "VerdictHeader", vCard, "KİMLİĞİNİ AÇIKLADIN — HALK ÖNÜNDE HÜKÜM VER", 26f, FontStyles.Bold,
                new Color(1f, 0.84f, 0.36f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -20f), new Vector2(880f, 38f));

            _verdictBodyText = TrainingHUDBuilder.CreateText(
                "VerdictBody", vCard,
                "Keseyi geri aldın ama yankesici seni tanımadan meydan okudu. Kalabalığın önünde kimliğini açıklamak zorunda kaldın!\nŞimdi tüm çarşı gözlerini sana dikti. Yankesiciler hakkında hükmün nedir?",
                19f, FontStyles.Normal, new Color(0.92f, 0.91f, 0.88f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -68f), new Vector2(860f, 74f));

            Color[] vColors =
            {
                new Color(0.52f, 0.18f, 0.16f, 0.98f),
                new Color(0.22f, 0.38f, 0.52f, 0.98f),
                new Color(0.18f, 0.44f, 0.28f, 0.98f)
            };
            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                float y = 148f - i * 64f;
                Button btn = TrainingHUDBuilder.CreateButton(
                    "VerdictBtn_" + i, vCard, "",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, y), new Vector2(840f, 54f),
                    vColors[i],
                    () => ChooseVerdict(captured));
                _verdictButtons[i] = btn;
                _verdictButtonLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
                _verdictButtonLabels[i].fontSize = 18f;
            }
            _verdictPanel.SetActive(false);

            // 2B. Perde: Halk Tepkisi & Veba Salgını Geçiş Kartı
            RectTransform rCard = TrainingHUDBuilder.CreatePanel(
                "CrowdReactionCard", _hud.RootRect,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(820f, 400f),
                new Color(0.10f, 0.11f, 0.12f, 0.96f));
            _reactionPanel = rCard.gameObject;

            _reactionTitleText = TrainingHUDBuilder.CreateText(
                "ReactionTitle", rCard, "HALK İKİYE BÖLÜNDÜ...", 30f, FontStyles.Bold,
                new Color(1f, 0.80f, 0.34f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -26f), new Vector2(760f, 44f));

            _reactionBodyText = TrainingHUDBuilder.CreateText(
                "ReactionBody", rCard, "", 20f, FontStyles.Normal,
                new Color(0.92f, 0.92f, 0.90f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 6f), new Vector2(750f, 200f));

            TrainingHUDBuilder.CreateButton(
                "ContinueToPlagueBtn", rCard, "Saraya Dön — Veba Salgını Baş Gösterdi! [E / Space]",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(520f, 54f),
                new Color(0.46f, 0.34f, 0.14f, 1f),
                EnterAct3ADoctorConsult);
            _reactionPanel.SetActive(false);

            // 3A. Perde: Hekim İstişare Paneli
            RectTransform dCard = TrainingHUDBuilder.CreatePanel(
                "DoctorConsultCard", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 82f), new Vector2(880f, 340f),
                new Color(0.09f, 0.13f, 0.11f, 0.95f));
            _doctorPanel = dCard.gameObject;

            _doctorCounterText = TrainingHUDBuilder.CreateText(
                "DocCounter", dCard, "HEKİM GÖRÜŞMESİ 1 / 3", 18f, FontStyles.Bold,
                new Color(0.62f, 0.94f, 0.68f), TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -18f), new Vector2(300f, 28f));

            _doctorNameText = TrainingHUDBuilder.CreateText(
                "DocName", dCard, "Hekimbaşı", 18f, FontStyles.Italic,
                new Color(0.92f, 0.86f, 0.64f), TextAlignmentOptions.Right,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-28f, -18f), new Vector2(360f, 28f));

            _doctorTitleText = TrainingHUDBuilder.CreateText(
                "DocTitle", dCard, "KARANTİNA", 28f, FontStyles.Bold,
                Color.white, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -52f), new Vector2(820f, 40f));

            _doctorBodyText = TrainingHUDBuilder.CreateText(
                "DocBody", dCard, "", 20f, FontStyles.Normal,
                new Color(0.90f, 0.94f, 0.90f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 14f), new Vector2(810f, 105f));

            Button docA = TrainingHUDBuilder.CreateButton(
                "DocOptA", dCard, "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-212f, 22f), new Vector2(396f, 88f),
                new Color(0.16f, 0.44f, 0.30f, 0.98f),
                () => ChooseDoctorOption(true));
            _docOptALabel = docA.GetComponentInChildren<TextMeshProUGUI>();
            _docOptALabel.fontSize = 18f;

            Button docB = TrainingHUDBuilder.CreateButton(
                "DocOptB", dCard, "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(212f, 22f), new Vector2(396f, 88f),
                new Color(0.42f, 0.32f, 0.16f, 0.98f),
                () => ChooseDoctorOption(false));
            _docOptBLabel = docB.GetComponentInChildren<TextMeshProUGUI>();
            _docOptBLabel.fontSize = 18f;
            _doctorPanel.SetActive(false);
        }

        public void StartNewGame()
        {
            _verdicts = PickpocketPlagueData.CreateVerdicts();
            _consultations = PickpocketPlagueData.CreatePlagueConsultations();
            _consultIndex = 0;

            _publicSupport = 50;
            _publicOppose = 50;
            _plagueSeverity = 82;
            _chaseElapsed = 0f;
            _dispatchedCount = 0;
            for (int i = 0; i < _stationsDispatched.Length; i++) _stationsDispatched[i] = false;

            environment.ResetMarketChase();
            environment.ResetReliefMarkers();

            EnterAct1Chase();
        }

        private void EnterAct1Chase()
        {
            _act = PickpocketPlagueAct.Act1_CrowdChase;
            SetAtmosphere(isPlague: false);

            _verdictPanel.SetActive(false);
            _reactionPanel.SetActive(false);
            _doctorPanel.SetActive(false);
            _hud.SummaryPanel.SetActive(false);

            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, PickpocketPlagueEnvironment.MarketPlayerSpawn, 0f);

            ShowFeedback("YANKESİCİYİ TAKİP ET!", "Kalabalığın arasından kaçıyor — [Shift] ile depar atıp yaklaşınca [E] ile keseyi geri al!", new Color(1f, 0.82f, 0.30f), 3.6f);
            UpdateHUD();
        }

        private void EnterAct2Verdict()
        {
            _act = PickpocketPlagueAct.Act2_IdentityAndVerdict;
            _fpsPlayer.SetInputLocked(true);
            _actionPromptPanel.SetActive(false);

            environment.GatherCrowdForVerdict();
            mainCamera.transform.position = PickpocketPlagueEnvironment.VerdictAnchor + new Vector3(0f, 1.66f, -0.5f);
            mainCamera.transform.LookAt(new Vector3(0f, 1.25f, 2.2f));

            PlaySfx("catch_thief", 0.90f);
            PlaySfx("crowd_gasp", 0.85f);

            for (int i = 0; i < 3; i++)
            {
                _verdictButtonLabels[i].text = "[" + (i + 1) + "] " + _verdicts[i].Title + "  —  <size=15><color=#E8DFC5>" + _verdicts[i].Subtitle + "</color></size>";
            }
            _verdictPanel.SetActive(true);
            UpdateHUD();
        }

        public void ChooseVerdict(int index)
        {
            if (_act != PickpocketPlagueAct.Act2_IdentityAndVerdict) return;
            VerdictOption v = _verdicts[index];
            _chosenVerdictTitle = v.Title;
            _publicSupport = v.SupportPercent;
            _publicOppose = v.OpposePercent;

            PlaySfx("verdict_gavel", 0.90f);
            PlaySfx("plague_bell", 0.72f);

            _act = PickpocketPlagueAct.Act2B_CrowdReaction;
            _verdictPanel.SetActive(false);

            _reactionTitleText.text = "HALK ARASINDA FARKLI DÜŞÜNCELER DOĞDU";
            _reactionBodyText.text =
                "Verdiğin Hüküm: <b>" + v.Title + "</b>  (Destek: %" + _publicSupport + "  •  Karşı Çıkan: %" + _publicOppose + ")\n\n" +
                "<color=#8BF59E>" + v.SupporterVoice + "</color>\n" +
                "<color=#FF9988>" + v.OpposerVoice + "</color>\n\n" +
                "<i>Bir süre sonra şehirde <b>VEBA SALGINI</b> baş gösterdi! Sarayda büyük endişe var — derhal hekimlerle görüşmelisin.</i>";
            _reactionPanel.SetActive(true);
            UpdateHUD();
        }

        private void EnterAct3ADoctorConsult()
        {
            _act = PickpocketPlagueAct.Act3A_DoctorConsult;
            SetAtmosphere(isPlague: true);
            _reactionPanel.SetActive(false);

            mainCamera.transform.position = PickpocketPlagueEnvironment.PlagueDoctorCamPos;
            mainCamera.transform.LookAt(PickpocketPlagueEnvironment.PlagueDoctorLookTarget);

            _consultIndex = 0;
            _doctorPanel.SetActive(true);
            DisplayCurrentDoctorConsult();
            UpdateHUD();
        }

        private void DisplayCurrentDoctorConsult()
        {
            PlagueConsultIssue c = _consultations[_consultIndex];
            _doctorCounterText.text = "HEKİM GÖRÜŞMESİ " + (_consultIndex + 1) + " / " + _consultations.Length;
            _doctorNameText.text = "Görüşülen: " + c.DoctorName;
            _doctorTitleText.text = c.Title;
            _doctorBodyText.text = c.Body;

            _docOptALabel.text = "[1] " + c.OptionA.Label + "\n<size=15><color=#B5F2B8>" + c.OptionA.Hint + "</color></size>";
            _docOptBLabel.text = "[2] " + c.OptionB.Label + "\n<size=15><color=#F6DE8A>" + c.OptionB.Hint + "</color></size>";
        }

        public void ChooseDoctorOption(bool choseA)
        {
            if (_act != PickpocketPlagueAct.Act3A_DoctorConsult) return;

            PlagueConsultIssue c = _consultations[_consultIndex];
            PlagueConsultOption opt = choseA ? c.OptionA : c.OptionB;

            _plagueSeverity = Mathf.Clamp(_plagueSeverity + opt.InfectionDelta, 10, 100);
            _publicSupport = Mathf.Clamp(_publicSupport + opt.SupportDelta, 0, 100);
            _publicOppose = 100 - _publicSupport;

            PlaySfx("verdict_gavel", 0.80f);
            ShowFeedback("TEDBİR EMREDİLDİ", opt.OutcomeText, new Color(0.68f, 0.96f, 0.72f), 2.5f);

            _consultIndex++;
            if (_consultIndex < _consultations.Length)
            {
                DisplayCurrentDoctorConsult();
            }
            else
            {
                EnterAct3BReliefDispatch();
            }
            UpdateHUD();
        }

        private void EnterAct3BReliefDispatch()
        {
            _act = PickpocketPlagueAct.Act3B_ReliefDispatch;
            _doctorPanel.SetActive(false);

            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, PickpocketPlagueEnvironment.PlaguePlayerSpawn, 0f);

            ShowFeedback("YİYECEK VE İLAÇ DAĞITIMINI BAŞLAT!", "Avludaki 3 yardım noktasına gidip [E] ile erzak ve ilaç dağıtımını bizzat emret!", new Color(1f, 0.84f, 0.36f), 4.0f);
            UpdateHUD();
        }

        private void Update()
        {
            HandleGlobalShortcuts();
            UpdateFeedbackFade();

            float dt = Time.deltaTime;
            environment.UpdateMarketActors(dt, _fpsPlayer != null ? _fpsPlayer.transform.position : Vector3.zero);

            switch (_act)
            {
                case PickpocketPlagueAct.Act1_CrowdChase:
                    UpdateAct1Chase(dt);
                    break;
                case PickpocketPlagueAct.Act2_IdentityAndVerdict:
                    UpdateAct2Input();
                    break;
                case PickpocketPlagueAct.Act2B_CrowdReaction:
                    UpdateAct2BInput();
                    break;
                case PickpocketPlagueAct.Act3A_DoctorConsult:
                    UpdateAct3AInput();
                    break;
                case PickpocketPlagueAct.Act3B_ReliefDispatch:
                    UpdateAct3BRelief();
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

        private void UpdateAct1Chase(float dt)
        {
            _chaseElapsed += dt;
            if (_bumpCooldown > 0f) _bumpCooldown -= dt;

            // Oyuncuyu çarşı duvarları içinde tut + kalabalığa çarpınca hafif itme
            Vector3 p = _fpsPlayer.transform.position;
            p.x = Mathf.Clamp(p.x, -15.5f, 15.5f);
            p.z = Mathf.Clamp(p.z, -15.5f, 15.5f);

            for (int i = 0; i < environment.Crowd.Count; i++)
            {
                Vector3 cPos = environment.Crowd[i].Transform.position;
                Vector2 diff = new Vector2(p.x - cPos.x, p.z - cPos.z);
                float d = diff.magnitude;
                if (d < 0.95f && d > 0.001f)
                {
                    Vector2 push = diff.normalized * (0.95f - d);
                    p.x += push.x;
                    p.z += push.y;
                    if (_bumpCooldown <= 0f)
                    {
                        _bumpCooldown = 0.45f;
                        PlaySfx("crowd_bump", 0.45f);
                    }
                }
            }
            _fpsPlayer.transform.position = p;

            // Yankesiciye mesafe kontrolü
            float thiefDist = Vector2.Distance(
                new Vector2(p.x, p.z),
                new Vector2(environment.ThiefTransform.position.x, environment.ThiefTransform.position.z));

            bool canCatch = thiefDist <= catchDistance;
            _actionPromptPanel.SetActive(canCatch);
            if (canCatch)
            {
                _actionPromptText.text = "[E] veya [Space] — YANKESİCİYİ YAKALA & KESEYİ AL!";
                _actionPromptText.color = new Color(1f, 0.85f, 0.30f);

                Keyboard kb = Keyboard.current;
                if (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                {
                    EnterAct2Verdict();
                    return;
                }
            }

            UpdateHUD();
        }

        private void UpdateAct2Input()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) ChooseVerdict(0);
            else if (kb.digit2Key.wasPressedThisFrame) ChooseVerdict(1);
            else if (kb.digit3Key.wasPressedThisFrame) ChooseVerdict(2);
        }

        private void UpdateAct2BInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
            {
                EnterAct3ADoctorConsult();
            }
        }

        private void UpdateAct3AInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) ChooseDoctorOption(true);
            else if (kb.digit2Key.wasPressedThisFrame) ChooseDoctorOption(false);
        }

        private void UpdateAct3BRelief()
        {
            Vector3 p = _fpsPlayer.transform.position;
            Vector3 c = PickpocketPlagueEnvironment.PlagueCenter;
            p.x = Mathf.Clamp(p.x, c.x - 14.2f, c.x + 14.2f);
            p.z = Mathf.Clamp(p.z, c.z - 14.2f, c.z + 14.2f);
            _fpsPlayer.transform.position = p;

            _nearestStationIdx = -1;
            float best = reliefInteractDistance;
            for (int i = 0; i < environment.ReliefStationPositions.Length; i++)
            {
                if (_stationsDispatched[i]) continue;
                float d = Vector2.Distance(
                    new Vector2(p.x, p.z),
                    new Vector2(environment.ReliefStationPositions[i].x, environment.ReliefStationPositions[i].z));
                if (d < best)
                {
                    best = d;
                    _nearestStationIdx = i;
                }
            }

            if (_nearestStationIdx >= 0)
            {
                _actionPromptPanel.SetActive(true);
                _actionPromptText.text = "[E] Dağıtım Emri Ver: " + environment.ReliefStationNames[_nearestStationIdx];
                _actionPromptText.color = new Color(0.54f, 0.96f, 0.62f);

                Keyboard kb = Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    DispatchReliefStation(_nearestStationIdx);
                }
            }
            else
            {
                _actionPromptPanel.SetActive(false);
            }

            UpdateHUD();
        }

        private void DispatchReliefStation(int idx)
        {
            _stationsDispatched[idx] = true;
            _dispatchedCount++;
            _plagueSeverity = Mathf.Clamp(_plagueSeverity - 12, 0, 100);
            _publicSupport = Mathf.Clamp(_publicSupport + 5, 0, 100);
            _publicOppose = 100 - _publicSupport;

            environment.MarkReliefStationDone(idx);
            PlaySfx("dispatch_crate", 0.85f);
            ShowFeedback("DAĞITIM BAŞLADI!", environment.ReliefStationNames[idx] + " mahallelere sevk edildi!", new Color(0.48f, 0.96f, 0.58f), 2.4f);

            if (_dispatchedCount >= _stationsDispatched.Length)
            {
                FinishMiniGame();
            }
        }

        private void FinishMiniGame()
        {
            _act = PickpocketPlagueAct.Act4_Summary;
            _fpsPlayer.SetInputLocked(true);
            _actionPromptPanel.SetActive(false);
            PlaySfx("victory", 0.88f);

            bool contained = _plagueSeverity <= 30;
            _hud.SummaryTitleText.text = contained ? "SALGIN KONTROL ALTINA ALINDI!" : "SALGIN ZORLUKLA DURDURULDU";
            _hud.SummaryTitleText.color = contained ? new Color(0.48f, 0.96f, 0.58f) : new Color(1f, 0.76f, 0.34f);
            _hud.SummaryScoreText.text = "Halk Desteği: %" + _publicSupport + "  •  Salgın Riski: %" + _plagueSeverity;
            _hud.SummaryScoreText.fontSize = 32f;

            StringBuilder sb = new StringBuilder();
            sb.Append("Yankesici Hükmün: ").Append(_chosenVerdictTitle).Append("\n")
              .Append("Destekleyenler: %").Append(_publicSupport).Append("   •   Karşı Çıkanlar: %").Append(_publicOppose).Append("\n")
              .Append("Yiyecek, İlaç ve Karantina Emri: 3 / 3 Tamamlandı\n\n")
              .Append("Kimliğini açıkladığın günden beri halk seni yakından izliyor; salgın krizindeki kararların tahtının kaderini şekillendirdi.");
            _hud.SummaryDetailsText.text = sb.ToString();
            _hud.SummaryPanel.SetActive(true);
        }

        private void SetAtmosphere(bool isPlague)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (isPlague)
            {
                RenderSettings.fogColor = new Color(0.44f, 0.48f, 0.38f, 1f);
                RenderSettings.fogDensity = 0.024f;
                RenderSettings.ambientIntensity = 0.78f;
            }
            else
            {
                RenderSettings.fogColor = new Color(0.82f, 0.78f, 0.70f, 1f);
                RenderSettings.fogDensity = 0.008f;
                RenderSettings.ambientIntensity = 1.0f;
            }
        }

        private void UpdateHUD()
        {
            if (_hud == null) return;

            if (_act == PickpocketPlagueAct.Act1_CrowdChase)
            {
                float d = Vector2.Distance(
                    new Vector2(_fpsPlayer.transform.position.x, _fpsPlayer.transform.position.z),
                    new Vector2(environment.ThiefTransform.position.x, environment.ThiefTransform.position.z));
                _hud.ScoreText.text = "Yankesici Mesafesi: " + d.ToString("0.0") + " m";
                _hud.AttemptsText.text = "1. Perde: Kalabalıkta Yankesiciyi Yakala";
                _hud.HistoryText.text = "Süre: " + _chaseElapsed.ToString("0.0") + " sn  •  " +
                    (Cursor.lockState == CursorLockMode.Locked ? "[Fare Kilitli — Esc]" : "[Fare için ekrana tıkla]");
            }
            else if (_act == PickpocketPlagueAct.Act2_IdentityAndVerdict || _act == PickpocketPlagueAct.Act2B_CrowdReaction)
            {
                _hud.ScoreText.text = "Destek: %" + _publicSupport + "  •  Karşıt: %" + _publicOppose;
                _hud.AttemptsText.text = "2. Perde: Kimlik Açıklama & Halk Önünde Hüküm";
                _hud.HistoryText.text = "Kese kurtarıldı — hükmün halkın düşüncesini şekillendirecek";
            }
            else
            {
                _hud.ScoreText.text = "Salgın: %" + _plagueSeverity + "  •  Destek: %" + _publicSupport;
                _hud.AttemptsText.text = _act == PickpocketPlagueAct.Act3A_DoctorConsult
                    ? "3. Perde: Saray Hekimleriyle Salgın İstişaresi"
                    : "3. Perde: Yiyecek & İlaç Dağıtımı (" + _dispatchedCount + " / 3)";
                _hud.HistoryText.text = "Sarı işaretli yardım noktalarına gidip [E] ile dağıtım emri ver";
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
                if (_feedbackTimer < 0.6f) _hud.FeedbackGroup.alpha = Mathf.Clamp01(_feedbackTimer / 0.6f);
            }
        }

        private void PlaySfx(string key, float volume)
        {
            if (_audioSource == null) return;
            AudioClip clip = PickpocketPlagueAudio.GetClip(key);
            if (clip != null) _audioSource.PlayOneShot(clip, volume);
        }
    }
}
