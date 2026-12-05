using System.Collections;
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
        private const string SpeakerThought = "<color=#B9C8FF><i>İçinden</i></color>\n";
        private const string SpeakerCrowd = "<color=#F2D27A><b>Meydan</b></color>\n";
        private const string SpeakerDoctor = "<color=#8FD0CF><b>Hekim</b></color>\n";
        private const string SpeakerRelief = "<color=#A8D8B0><b>Dağıtım</b></color>\n";

        [Header("Oyun Ayarları")]
        public float catchDistance = 2.8f;
        public float reliefInteractDistance = 3.8f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public PickpocketPlagueEnvironment environment;
        public Camera mainCamera;

        private FirstPersonController _fpsPlayer;
        private AudioSource _audioSource;
        private TrainingHUDRefs _hud;

        // Ortak sinematik öğeler (Yalın'ın HUD diliyle uyumlu)
        private Image _crosshairDot;
        private TextMeshProUGUI _centerPromptText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private float _subtitleTimer;
        private Image _fadeImage;
        private float _fadeAlpha;

        // 2. Perde: Hüküm Kartı
        private GameObject _verdictPanel;
        private TextMeshProUGUI[] _verdictButtonLabels = new TextMeshProUGUI[3];

        // 2B. Perde: Halk Tepkisi & Veba Geçiş Kartı
        private GameObject _reactionPanel;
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
        private int _plagueSeverity = 82;

        private bool[] _stationsDispatched = new bool[3];
        private int _dispatchedCount;
        private int _nearestStationIdx = -1;
        private float _chaseElapsed;
        private float _bumpCooldown;
        private bool _isTransitioning;

        private void Start()
        {
            BuildEnvironmentIfNeeded();
            SetupCameraAndPlayer();
            SetupAudio();
            BuildHUD();

            MissionBriefing.Show(
                "YANKESİCİ TAKİBİ VE VEBA SALGINI",
                "Çarşı kalabalığında yankesiciyi yakala, halk önünde hüküm ver, ardından şehirdeki veba salgınına müdahale et.",
                new[]
                {
                    "Kalabalığın arasından kaçan yankesiciyi [WASD] ve [Shift] ile takip et; yaklaşınca [E] veya [Space] ile yakala.",
                    "Kimliğini açıkladıktan sonra [1], [2] veya [3] ile hükmünü ver; halkın iki farklı tepkisini gör.",
                    "Veba salgını başlayınca saray hekimleriyle görüşüp kararları al, ardından avludaki 3 yardım noktasında [E] ile erzak ve ilaç dağıtımını başlat."
                },
                "Yürü: WASD  •  Depar: Shift  •  Bak: Fare  •  Etkileşim: E  •  Karar: 1 / 2 / 3  •  [H] Kart  •  [Tab] Çıkış");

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
                "Yankesici Takibi ve Veba Salgını",
                "WASD: Koş  •  Shift: Depar  •  Fare: Bak  •  E: Yakala / Dağıt  •  1 / 2 / 3: Karar  •  H: Nasıl Oynanır  •  Tab: Ana Dünya",
                "Ana Dünya [Tab]",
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

            // Sinematik Altyazı Bandı (1300x160, 30pt, renkli konuşmacı adı)
            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 92f), new Vector2(1300f, 160f), new Color(0.03f, 0.03f, 0.04f, 0.76f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;

            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 30f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(32f, 14f, 32f, 14f);
            _subtitleText.lineSpacing = 8f;
            _subtitlePanel.SetActive(false);

            // 2. Perde: Hüküm Kartı (altın üst şeritli, geniş, rahat okunur)
            RectTransform vCard = TrainingHUDBuilder.CreatePanel(
                "VerdictCard", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 80f), new Vector2(1060f, 430f),
                new Color(0.09f, 0.08f, 0.09f, 0.95f));
            _verdictPanel = vCard.gameObject;

            TrainingHUDBuilder.CreatePanel(
                "VGoldLine", vCard,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 5f), new Color(0.96f, 0.78f, 0.36f, 1f));

            TrainingHUDBuilder.CreateText(
                "VerdictHeader", vCard, "Kimliğini Açıkladın — Halk Önünde Hüküm", 32f, FontStyles.Bold,
                new Color(0.97f, 0.83f, 0.45f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -26f), new Vector2(960f, 44f));

            TextMeshProUGUI vBody = TrainingHUDBuilder.CreateText(
                "VerdictBody", vCard,
                "Keseyi geri aldın. Kalabalık etrafına toplanınca kimliğini açıklamak zorunda kaldın.\nŞimdi bütün meydan gözlerini sana dikti. Yankesiciler hakkında hükmün nedir?",
                22f, FontStyles.Normal, new Color(0.92f, 0.91f, 0.88f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -80f), new Vector2(960f, 76f));
            vBody.lineSpacing = 8f;

            Color[] vColors =
            {
                new Color(0.42f, 0.17f, 0.16f, 0.98f),
                new Color(0.18f, 0.32f, 0.46f, 0.98f),
                new Color(0.15f, 0.36f, 0.24f, 0.98f)
            };
            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                float y = 178f - i * 74f;
                Button btn = TrainingHUDBuilder.CreateButton(
                    "VerdictBtn_" + i, vCard, "",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, y), new Vector2(960f, 62f),
                    vColors[i],
                    () => ChooseVerdict(captured));
                _verdictButtonLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
                _verdictButtonLabels[i].fontSize = 20f;
            }
            _verdictPanel.SetActive(false);

            // 2B. Perde: Halk Tepkisi & Veba Geçiş Kartı
            RectTransform rCard = TrainingHUDBuilder.CreatePanel(
                "CrowdReactionCard", _hud.RootRect,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(980f, 450f),
                new Color(0.09f, 0.09f, 0.10f, 0.96f));
            _reactionPanel = rCard.gameObject;

            TrainingHUDBuilder.CreatePanel(
                "RGoldLine", rCard,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 5f), new Color(0.96f, 0.78f, 0.36f, 1f));

            TrainingHUDBuilder.CreateText(
                "ReactionTitle", rCard, "Halk İkiye Bölündü", 36f, FontStyles.Bold,
                new Color(0.97f, 0.83f, 0.45f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -32f), new Vector2(880f, 48f));

            _reactionBodyText = TrainingHUDBuilder.CreateText(
                "ReactionBody", rCard, "", 23f, FontStyles.Normal,
                new Color(0.92f, 0.92f, 0.90f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 8f), new Vector2(880f, 230f));
            _reactionBodyText.lineSpacing = 10f;

            TrainingHUDBuilder.CreateButton(
                "ContinueToPlagueBtn", rCard, "Saraya Dön — Veba Salgını Başladı  [E / Space]",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 28f), new Vector2(540f, 60f),
                new Color(0.42f, 0.30f, 0.14f, 1f),
                () => StartCoroutine(TransitionToPlagueRoutine()));
            _reactionPanel.SetActive(false);

            // 3A. Perde: Hekim İstişare Kartı
            RectTransform dCard = TrainingHUDBuilder.CreatePanel(
                "DoctorConsultCard", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 84f), new Vector2(1060f, 400f),
                new Color(0.08f, 0.11f, 0.09f, 0.95f));
            _doctorPanel = dCard.gameObject;

            TrainingHUDBuilder.CreatePanel(
                "DGoldLine", dCard,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 5f), new Color(0.56f, 0.86f, 0.62f, 1f));

            _doctorCounterText = TrainingHUDBuilder.CreateText(
                "DocCounter", dCard, "HEKİM GÖRÜŞMESİ 1 / 3", 19f, FontStyles.Bold,
                new Color(0.58f, 0.88f, 0.64f), TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(40f, -22f), new Vector2(360f, 30f));
            _doctorCounterText.characterSpacing = 4f;

            _doctorNameText = TrainingHUDBuilder.CreateText(
                "DocName", dCard, "", 19f, FontStyles.Italic,
                new Color(0.88f, 0.84f, 0.70f), TextAlignmentOptions.Right,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-40f, -22f), new Vector2(400f, 30f));

            _doctorTitleText = TrainingHUDBuilder.CreateText(
                "DocTitle", dCard, "", 32f, FontStyles.Bold,
                new Color(0.96f, 0.94f, 0.84f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -64f), new Vector2(960f, 44f));

            _doctorBodyText = TrainingHUDBuilder.CreateText(
                "DocBody", dCard, "", 24f, FontStyles.Normal,
                new Color(0.92f, 0.94f, 0.92f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 14f), new Vector2(960f, 125f));
            _doctorBodyText.lineSpacing = 10f;

            Button docA = TrainingHUDBuilder.CreateButton(
                "DocOptA", dCard, "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-248f, 26f), new Vector2(472f, 102f),
                new Color(0.15f, 0.36f, 0.25f, 0.98f),
                () => ChooseDoctorOption(true));
            _docOptALabel = docA.GetComponentInChildren<TextMeshProUGUI>();
            _docOptALabel.fontSize = 21f;
            _docOptALabel.lineSpacing = 6f;

            Button docB = TrainingHUDBuilder.CreateButton(
                "DocOptB", dCard, "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(248f, 26f), new Vector2(472f, 102f),
                new Color(0.38f, 0.28f, 0.15f, 0.98f),
                () => ChooseDoctorOption(false));
            _docOptBLabel = docB.GetComponentInChildren<TextMeshProUGUI>();
            _docOptBLabel.fontSize = 21f;
            _docOptBLabel.lineSpacing = 6f;
            _doctorPanel.SetActive(false);

            // Sinematik Ekran Kararması (en üstte)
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
            SetFadeAlpha(0f);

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
            _subtitlePanel.SetActive(false);
            _centerPromptText.gameObject.SetActive(false);
            _crosshairDot.enabled = true;
            _hud.SummaryPanel.SetActive(false);

            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, PickpocketPlagueEnvironment.MarketPlayerSpawn, 0f);

            ObjectiveHUD.Set("Kalabalıkta yankesiciyi yakala", "Shift ile depar at, yaklaşınca [E] ile keseyi geri al");
            ShowSubtitle(SpeakerThought + "Kalabalığın arasına karıştı. Altın keseyi bırakmadan onu yakalamalıyım.", 3.8f);
            UpdateHUD();
        }

        private void EnterAct2Verdict()
        {
            _act = PickpocketPlagueAct.Act2_IdentityAndVerdict;
            _fpsPlayer.SetInputLocked(true);
            SetCenterPrompt(null);
            _crosshairDot.enabled = false;

            environment.GatherCrowdForVerdict();
            mainCamera.transform.position = PickpocketPlagueEnvironment.VerdictAnchor + new Vector3(0f, 1.66f, -0.5f);
            mainCamera.transform.LookAt(new Vector3(0f, 1.25f, 2.2f));

            PlaySfx("catch_thief", 0.90f);
            PlaySfx("crowd_gasp", 0.85f);

            for (int i = 0; i < 3; i++)
            {
                _verdictButtonLabels[i].text = "<b>[" + (i + 1) + "]</b>  " + _verdicts[i].Title
                    + "   <size=16><color=#E6DCBE>— " + _verdicts[i].Subtitle + "</color></size>";
            }
            _verdictPanel.SetActive(true);
            ObjectiveHUD.Set("Halkın önünde hüküm ver", "Verdiğin karar halk arasında farklı görüşler doğuracak");
            UpdateHUD();
        }

        public void ChooseVerdict(int index)
        {
            if (_act != PickpocketPlagueAct.Act2_IdentityAndVerdict || MissionBriefing.BlocksInput) return;

            VerdictOption v = _verdicts[index];
            _chosenVerdictTitle = v.Title;
            _publicSupport = v.SupportPercent;
            _publicOppose = v.OpposePercent;

            PlaySfx("verdict_gavel", 0.90f);
            PlaySfx("plague_bell", 0.72f);

            _act = PickpocketPlagueAct.Act2B_CrowdReaction;
            _verdictPanel.SetActive(false);

            _reactionBodyText.text =
                "Verdiğin Hüküm: <b>" + v.Title + "</b>   (Destek: %" + _publicSupport + "  •  Karşıt: %" + _publicOppose + ")\n\n" +
                "<color=#A8D8B0>" + v.SupporterVoice + "</color>\n" +
                "<color=#E89A8A>" + v.OpposerVoice + "</color>\n\n" +
                "<i>Bir süre sonra şehirde <b>veba salgını</b> baş gösterdi. Sarayda endişe büyüyor — derhal hekimlerle görüşmelisin.</i>";
            _reactionPanel.SetActive(true);
            ObjectiveHUD.Set("Saraya dön", "Şehirde veba salgını baş gösterdi");
            UpdateHUD();
        }

        private IEnumerator TransitionToPlagueRoutine()
        {
            if (_isTransitioning) yield break;
            _isTransitioning = true;
            _reactionPanel.SetActive(false);

            yield return FadeRoutine(1f, 0.45f);
            EnterAct3ADoctorConsultImmediate();
            yield return FadeRoutine(0f, 0.55f);

            _isTransitioning = false;
        }

        private void EnterAct3ADoctorConsultImmediate()
        {
            _act = PickpocketPlagueAct.Act3A_DoctorConsult;
            SetAtmosphere(isPlague: true);

            mainCamera.transform.position = PickpocketPlagueEnvironment.PlagueDoctorCamPos;
            mainCamera.transform.LookAt(PickpocketPlagueEnvironment.PlagueDoctorLookTarget);

            _consultIndex = 0;
            _doctorPanel.SetActive(true);
            ObjectiveHUD.Set("Hekimlerle salgını görüş", "Görüşme 1 / " + _consultations.Length);
            DisplayCurrentDoctorConsult();
            UpdateHUD();
        }

        private void DisplayCurrentDoctorConsult()
        {
            PlagueConsultIssue c = _consultations[_consultIndex];
            _doctorCounterText.text = "HEKİM GÖRÜŞMESİ " + (_consultIndex + 1) + " / " + _consultations.Length;
            _doctorNameText.text = c.DoctorName;
            _doctorTitleText.text = c.Title;
            _doctorBodyText.text = c.Body;

            _docOptALabel.text = "<b>[1]</b>  " + c.OptionA.Label + "\n<size=16><color=#A8D8B0>" + c.OptionA.Hint + "</color></size>";
            _docOptBLabel.text = "<b>[2]</b>  " + c.OptionB.Label + "\n<size=16><color=#F5C75C>" + c.OptionB.Hint + "</color></size>";

            ObjectiveHUD.SetDetail("Görüşme " + (_consultIndex + 1) + " / " + _consultations.Length);
        }

        public void ChooseDoctorOption(bool choseA)
        {
            if (_act != PickpocketPlagueAct.Act3A_DoctorConsult || MissionBriefing.BlocksInput) return;

            PlagueConsultIssue c = _consultations[_consultIndex];
            PlagueConsultOption opt = choseA ? c.OptionA : c.OptionB;

            _plagueSeverity = Mathf.Clamp(_plagueSeverity + opt.InfectionDelta, 10, 100);
            _publicSupport = Mathf.Clamp(_publicSupport + opt.SupportDelta, 0, 100);
            _publicOppose = 100 - _publicSupport;

            PlaySfx("verdict_gavel", 0.80f);
            ShowSubtitle(SpeakerDoctor + opt.OutcomeText, 3.0f);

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
            _crosshairDot.enabled = true;

            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, PickpocketPlagueEnvironment.PlaguePlayerSpawn, 0f);

            ObjectiveHUD.Set("Yiyecek ve ilaç dağıtımını emret", "Tamamlanan nokta: 0 / 3");
            ShowSubtitle(SpeakerThought + "Avludaki üç yardım noktasına gidip yiyecek ve ilaç dağıtımını bizzat başlatmalıyım.", 4.2f);
            UpdateHUD();
        }

        private void Update()
        {
            if (MissionBriefing.BlocksInput) return;

            HandleGlobalShortcuts();
            UpdateSubtitleTimer();

            float dt = Time.deltaTime;
            environment.UpdateMarketActors(dt, _fpsPlayer != null ? _fpsPlayer.transform.position : Vector3.zero);

            if (_isTransitioning) return;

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

            float thiefDist = Vector2.Distance(
                new Vector2(p.x, p.z),
                new Vector2(environment.ThiefTransform.position.x, environment.ThiefTransform.position.z));

            if (thiefDist <= catchDistance)
            {
                SetCenterPrompt("[E]  Yankesiciyi yakala ve keseyi al");
                Keyboard kb = Keyboard.current;
                if (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                {
                    EnterAct2Verdict();
                    return;
                }
            }
            else
            {
                SetCenterPrompt(null);
            }

            ObjectiveHUD.SetDetail("Yankesiciye mesafe: " + thiefDist.ToString("0.0") + " m");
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
                StartCoroutine(TransitionToPlagueRoutine());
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
                SetCenterPrompt("[E]  " + environment.ReliefStationNames[_nearestStationIdx] + " — Dağıtımı başlat");
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    DispatchReliefStation(_nearestStationIdx);
                }
            }
            else
            {
                SetCenterPrompt(null);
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
            ObjectiveHUD.SetDetail("Tamamlanan nokta: " + _dispatchedCount + " / 3  •  Salgın: %" + _plagueSeverity);
            ShowSubtitle(SpeakerRelief + environment.ReliefStationNames[idx] + " mahallelere sevk edildi.", 2.8f);

            if (_dispatchedCount >= _stationsDispatched.Length)
            {
                FinishMiniGame();
            }
        }

        private void FinishMiniGame()
        {
            _act = PickpocketPlagueAct.Act4_Summary;
            _fpsPlayer.SetInputLocked(true);
            SetCenterPrompt(null);
            _crosshairDot.enabled = false;
            _subtitlePanel.SetActive(false);
            ObjectiveHUD.Hide();
            PlaySfx("victory", 0.88f);

            bool contained = _plagueSeverity <= 30;
            _hud.SummaryTitleText.text = contained ? "Salgın Kontrol Altına Alındı" : "Salgın Zorlukla Durduruldu";
            _hud.SummaryTitleText.color = contained ? new Color(0.58f, 0.92f, 0.64f) : new Color(0.97f, 0.80f, 0.40f);
            _hud.SummaryScoreText.text = "Halk Desteği: %" + _publicSupport + "   •   Salgın Riski: %" + _plagueSeverity;
            _hud.SummaryScoreText.fontSize = 30f;

            StringBuilder sb = new StringBuilder();
            sb.Append("Yankesici Hükmü: ").Append(_chosenVerdictTitle).Append("\n")
              .Append("Destekleyenler: %").Append(_publicSupport).Append("   •   Karşı Çıkanlar: %").Append(_publicOppose).Append("\n")
              .Append("Yiyecek, İlaç ve Karantina Dağıtımı: 3 / 3 Tamamlandı\n\n")
              .Append("<i>Kimliğini açıkladığın günden bu yana halk her kararını izliyor; salgın günlerindeki tutumun tahtının kaderini belirledi.</i>");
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
                _hud.ScoreText.text = "Süre: " + _chaseElapsed.ToString("0.0") + " sn";
                _hud.AttemptsText.text = "Çarşı Kalabalığı";
                _hud.HistoryText.text = Cursor.lockState == CursorLockMode.Locked ? "Fare kilitli (Esc ile aç)" : "Etrafa bakmak için ekrana tıkla";
            }
            else if (_act == PickpocketPlagueAct.Act2_IdentityAndVerdict || _act == PickpocketPlagueAct.Act2B_CrowdReaction)
            {
                _hud.ScoreText.text = "Destek: %" + _publicSupport + "  •  Karşıt: %" + _publicOppose;
                _hud.AttemptsText.text = "Halk Önünde Hüküm";
                _hud.HistoryText.text = "";
            }
            else
            {
                _hud.ScoreText.text = "Salgın: %" + _plagueSeverity + "  •  Destek: %" + _publicSupport;
                _hud.AttemptsText.text = _act == PickpocketPlagueAct.Act3A_DoctorConsult ? "Saray Hekim Odası" : "Karantina Avlusu";
                _hud.HistoryText.text = _act == PickpocketPlagueAct.Act3B_ReliefDispatch
                    ? (Cursor.lockState == CursorLockMode.Locked ? "Fare kilitli (Esc ile aç)" : "Etrafa bakmak için ekrana tıkla")
                    : "";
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

        private IEnumerator FadeRoutine(float targetAlpha, float duration)
        {
            float start = _fadeAlpha;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                SetFadeAlpha(Mathf.Lerp(start, targetAlpha, Mathf.Clamp01(t / duration)));
                yield return null;
            }
            SetFadeAlpha(targetAlpha);
        }

        private void SetFadeAlpha(float a)
        {
            _fadeAlpha = Mathf.Clamp01(a);
            if (_fadeImage != null) _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
        }

        private void PlaySfx(string key, float volume)
        {
            if (_audioSource == null) return;
            AudioClip clip = PickpocketPlagueAudio.GetClip(key);
            if (clip != null) _audioSource.PlayOneShot(clip, volume);
        }
    }
}
