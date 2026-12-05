using System.Collections;
using System.Text;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MiniGames.DivanCouncil
{
    public enum DivanGameAct
    {
        Act1_DivanDecrees,
        TransitionToBazaar,
        Act2_BazaarEavesdrop,
        Act3_PickpocketDefense,
        Act4_Summary
    }

    public class DivanCouncilManager : MonoBehaviour
    {
        private const string SpeakerThought = "<color=#B9C8FF><i>İçinden</i></color>\n";
        private const string SpeakerElder = "<color=#F2D27A><b>Yaşlı Adam</b></color>\n";
        private const string SpeakerThief = "<color=#E89A8A><b>Yankesici</b></color>\n";
        private const string SpeakerMerchant = "<color=#A8D8B0><b>Çarşı</b></color>\n";

        [Header("Oyun Ayarları")]
        public int startingStatValue = 50;
        public int requiredConversationsBeforeIncident = 2;
        public int pickpocketLungeCount = 6;
        public float pickpocketLungeDuration = 1.55f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public DivanBazaarEnvironment environment;
        public Camera mainCamera;

        private FirstPersonController _fpsPlayer;
        private AudioSource _audioSource;
        private TrainingHUDRefs _hud;

        // Ortak sinematik öğeler (Yalın'ın HUD diliyle birebir uyumlu)
        private Image _crosshairDot;
        private TextMeshProUGUI _centerPromptText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private float _subtitleTimer;
        private Image _fadeImage;
        private float _fadeAlpha;
        private Image _damageFlashOverlay;

        // 1. Perde: Divan Belge Kartı (altın üst şeritli, ferah ve okunaklı)
        private GameObject _divanCardRoot;
        private TextMeshProUGUI _decreeCounterText;
        private TextMeshProUGUI _decreePetitionerText;
        private TextMeshProUGUI _decreeTitleText;
        private TextMeshProUGUI _decreeBodyText;
        private TextMeshProUGUI _optionALabel;
        private TextMeshProUGUI _optionBLabel;

        // Geçiş Kartı (Saray -> Çarşı)
        private GameObject _transitionPanel;

        // 3. Perde: Yankesici Savunma Paneli
        private GameObject _defensePanel;
        private TextMeshProUGUI _defensePromptText;
        private Image _defenseProgressFill;
        private TextMeshProUGUI _purseText;

        // Oyun Durumu
        private DivanGameAct _act = DivanGameAct.Act1_DivanDecrees;
        private DivanDecree[] _decrees;
        private BazaarConversation[] _conversations;
        private int _currentDecreeIndex;

        private int _peopleTrust;
        private int _armyMorale;
        private int _treasury;
        private bool _choseBreadHelp;
        private bool _choseGuildHelp;
        private bool _choseAqueductHelp;

        private int _listenedCount;
        private bool _incidentUnlocked;
        private int _nearestConvIndex = -1;
        private bool _nearIncident;
        private bool _isTransitioning;

        // 3. Perde Yankesici Değişkenleri
        private int _playerPurseCoins = 100;
        private int _lungesResolved;
        private int _lungesParried;
        private int _activeThiefIndex = -1;
        private float _lungeTimer;
        private float _betweenLungesTimer;
        private float _cameraShake;
        private float _damageFlashAlpha;

        private void Start()
        {
            SetupCameraAndPlayer();
            BuildEnvironmentIfNeeded();
            SetupAudio();
            BuildHUD();

            // Ortak "Nasıl oynanır [H]" kartı
            MissionBriefing.Show(
                "DİVAN KARARLARI VE ÇARŞI",
                "Divan'da devlet meselelerine mühür bas, ardından kimliğini gizleyip çarşıya in.",
                new[]
                {
                    "Divan masasına gelen 5 belgeyi oku; [1] veya [2] ile kararını mühürle.",
                    "Tebdil-i kıyafet çarşıya inince esnafın yanına gidip [E] ile konuşmaları dinle.",
                    "Yaşlı adamın kesesini çalan yankesiciye [E] ile müdahale et; etrafını saran çeteyi [A]/[W]/[D] veya [Space] ile savuştur."
                },
                "Divan: [1] / [2]  •  Çarşı: WASD + Fare, [E] Etkileşim  •  Savunma: A / W / D veya Space  •  [H] Kart  •  [Tab] Çıkış");

            StartNewGame();
        }

        private void ConfigureAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.84f, 0.78f, 0.68f, 1f);
            RenderSettings.fogDensity = 0.008f;
            RenderSettings.ambientIntensity = 1.0f;
        }

        public void BuildEnvironmentIfNeeded()
        {
            if (environment == null) environment = FindFirstObjectByType<DivanBazaarEnvironment>();
            if (environment == null)
            {
                GameObject envGo = new GameObject("DivanBazaarEnvironment");
                envGo.transform.SetParent(transform, false);
                environment = envGo.AddComponent<DivanBazaarEnvironment>();
            }
            environment.BuildIfNeeded(mainCamera);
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
            mainCamera.fieldOfView = 62f;

            GameObject playerGo = new GameObject("FPS_BazaarPlayer");
            _fpsPlayer = playerGo.AddComponent<FirstPersonController>();
            _fpsPlayer.walkSpeed = 5.8f;
            _fpsPlayer.sprintSpeed = 8.6f;
            _fpsPlayer.worldBoundaryRadius = 500f;
            _fpsPlayer.SetInputLocked(true);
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
                "Divan Kararları ve Çarşı",
                "WASD: Yürü  •  Fare: Bak  •  E: Etkileşim  •  1 / 2: Karar  •  H: Nasıl Oynanır  •  R: Yeniden  •  Tab: Ana Dünya",
                "Ana Dünya [Tab]",
                StartNewGame,
                () => MiniGameSession.ReturnToHub());

            // Ortak ObjectiveHUD sol üstte üst çubuğun hemen altında durur
            ObjectiveHUD.TopOffset = 96f;

            // Kırmızı hasar flaşı
            RectTransform flashRt = TrainingHUDBuilder.CreatePanel(
                "DamageFlash", _hud.RootRect, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.76f, 0.08f, 0.08f, 0f));
            _damageFlashOverlay = flashRt.GetComponent<Image>();
            _damageFlashOverlay.raycastTarget = false;
            flashRt.SetAsFirstSibling();

            // Nişan noktası (Yalın'ın HUD'u ile aynı)
            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", _hud.RootRect,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.55f));
            _crosshairDot = dot.GetComponent<Image>();
            _crosshairDot.raycastTarget = false;

            // Orta-alt etkileşim yazısı (36pt sıcak krem — DivanCallHud ile birebir)
            _centerPromptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", _hud.RootRect, "", 36f, FontStyles.Bold,
                new Color(1f, 0.93f, 0.72f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(900f, 64f));
            _centerPromptText.gameObject.SetActive(false);

            // Sinematik Altyazı Bandı (1300x160, 32pt, konuşan adı renkli — DivanCallHud ile birebir)
            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 92f), new Vector2(1300f, 168f), new Color(0.03f, 0.03f, 0.04f, 0.76f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;

            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 30f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(32f, 14f, 32f, 14f);
            _subtitleText.lineSpacing = 8f;
            _subtitlePanel.SetActive(false);

            // 1. Perde: Divan Belge Kartı (MissionBriefing stilinde altın şeritli, geniş, rahat okunur)
            RectTransform card = TrainingHUDBuilder.CreatePanel(
                "DivanDecreeCard", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 84f), new Vector2(1060f, 400f),
                new Color(0.09f, 0.08f, 0.07f, 0.94f));
            _divanCardRoot = card.gameObject;

            // Üst altın şerit
            TrainingHUDBuilder.CreatePanel(
                "GoldTopLine", card,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 5f), new Color(0.96f, 0.78f, 0.36f, 1f));

            _decreeCounterText = TrainingHUDBuilder.CreateText(
                "DecreeCounter", card, "BELGE 1 / 5", 19f, FontStyles.Bold,
                new Color(0.96f, 0.78f, 0.36f), TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(40f, -22f), new Vector2(300f, 30f));
            _decreeCounterText.characterSpacing = 5f;

            _decreePetitionerText = TrainingHUDBuilder.CreateText(
                "DecreePetitioner", card, "", 19f, FontStyles.Italic,
                new Color(0.84f, 0.80f, 0.72f), TextAlignmentOptions.Right,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-40f, -22f), new Vector2(560f, 30f));

            _decreeTitleText = TrainingHUDBuilder.CreateText(
                "DecreeTitle", card, "", 32f, FontStyles.Bold,
                new Color(0.98f, 0.90f, 0.68f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -64f), new Vector2(960f, 44f));

            _decreeBodyText = TrainingHUDBuilder.CreateText(
                "DecreeBody", card, "", 24f, FontStyles.Normal,
                new Color(0.94f, 0.93f, 0.90f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 14f), new Vector2(960f, 125f));
            _decreeBodyText.lineSpacing = 10f;

            Button optA = TrainingHUDBuilder.CreateButton(
                "OptionABtn", card, "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-248f, 26f), new Vector2(472f, 102f),
                new Color(0.15f, 0.34f, 0.24f, 0.98f),
                () => ChooseDecreeOption(true));
            _optionALabel = optA.GetComponentInChildren<TextMeshProUGUI>();
            _optionALabel.fontSize = 21f;
            _optionALabel.lineSpacing = 6f;

            Button optB = TrainingHUDBuilder.CreateButton(
                "OptionBBtn", card, "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(248f, 26f), new Vector2(472f, 102f),
                new Color(0.38f, 0.20f, 0.16f, 0.98f),
                () => ChooseDecreeOption(false));
            _optionBLabel = optB.GetComponentInChildren<TextMeshProUGUI>();
            _optionBLabel.fontSize = 21f;
            _optionBLabel.lineSpacing = 6f;

            // Geçiş Kartı (Saray -> Çarşı)
            RectTransform transCard = TrainingHUDBuilder.CreatePanel(
                "TransitionToBazaarCard", _hud.RootRect,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(920f, 380f),
                new Color(0.09f, 0.08f, 0.08f, 0.96f));
            _transitionPanel = transCard.gameObject;

            TrainingHUDBuilder.CreatePanel(
                "TransGoldLine", transCard,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 5f), new Color(0.96f, 0.78f, 0.36f, 1f));

            TrainingHUDBuilder.CreateText(
                "TransTitle", transCard, "Tebdil-i Kıyafet", 38f, FontStyles.Bold,
                new Color(0.97f, 0.83f, 0.45f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -34f), new Vector2(820f, 48f));

            TextMeshProUGUI transBody = TrainingHUDBuilder.CreateText(
                "TransBody", transCard,
                "Divan dağıldı. Vezirlerin sözleri bir yana, sokaktaki halk bizi gerçekten nasıl görüyor?\n\nSaraydan uzaklaşıp sade bir kaftanla çarşıya iniyorsun. Esnafın ve halkın kendi aralarındaki konuşmalarına kulak ver.",
                24f, FontStyles.Normal, new Color(0.90f, 0.90f, 0.88f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 4f), new Vector2(820f, 155f));
            transBody.lineSpacing = 10f;

            TrainingHUDBuilder.CreateButton(
                "GoBazaarBtn", transCard, "Çarşıya İn  [E / Space]",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 30f), new Vector2(360f, 60f),
                new Color(0.18f, 0.42f, 0.28f, 1f),
                () => StartCoroutine(TransitionToAct2Routine()));
            _transitionPanel.SetActive(false);

            // 3. Perde: Yankesici Savunma Paneli
            RectTransform defRt = TrainingHUDBuilder.CreatePanel(
                "PickpocketDefensePanel", _hud.RootRect,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 84f), new Vector2(840f, 148f),
                new Color(0.10f, 0.06f, 0.06f, 0.92f));
            _defensePanel = defRt.gameObject;

            TrainingHUDBuilder.CreatePanel(
                "DefTopLine", defRt,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 4f), new Color(0.94f, 0.40f, 0.30f, 1f));

            _purseText = TrainingHUDBuilder.CreateText(
                "PurseText", defRt, "", 21f, FontStyles.Bold,
                new Color(0.96f, 0.82f, 0.40f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(780f, 30f));

            _defensePromptText = TrainingHUDBuilder.CreateText(
                "DefensePrompt", defRt, "", 29f, FontStyles.Bold,
                Color.white, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 6f), new Vector2(800f, 42f));

            RectTransform barBg = TrainingHUDBuilder.CreatePanel(
                "DefenseBarBg", defRt,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(720f, 20f),
                new Color(0.18f, 0.12f, 0.12f, 1f));

            RectTransform barFill = TrainingHUDBuilder.CreatePanel(
                "DefenseBarFill", barBg,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(3f, 0f), new Vector2(0f, -6f),
                new Color(0.95f, 0.34f, 0.24f, 1f));
            _defenseProgressFill = barFill.GetComponent<Image>();
            _defensePanel.SetActive(false);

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

            _decrees = DivanCouncilData.CreateDecrees();
            _currentDecreeIndex = 0;

            _peopleTrust = startingStatValue;
            _armyMorale = startingStatValue;
            _treasury = startingStatValue;
            _choseBreadHelp = false;
            _choseGuildHelp = false;
            _choseAqueductHelp = false;

            _listenedCount = 0;
            _incidentUnlocked = false;
            _nearestConvIndex = -1;
            _nearIncident = false;
            _subtitleTimer = 0f;

            _playerPurseCoins = 100;
            _lungesResolved = 0;
            _lungesParried = 0;
            _activeThiefIndex = -1;
            _cameraShake = 0f;
            _damageFlashAlpha = 0f;

            EnterAct1Divan();
        }

        private void EnterAct1Divan()
        {
            _act = DivanGameAct.Act1_DivanDecrees;
            _fpsPlayer.SetInputLocked(true);
            environment.ApplyDivanLightingMode();

            mainCamera.transform.position = environment.DivanSeatCameraPos;
            mainCamera.transform.LookAt(environment.DivanSeatLookTarget);

            _divanCardRoot.SetActive(true);
            _transitionPanel.SetActive(false);
            _defensePanel.SetActive(false);
            _subtitlePanel.SetActive(false);
            _centerPromptText.gameObject.SetActive(false);
            _crosshairDot.enabled = false;
            _hud.SummaryPanel.SetActive(false);

            if (environment.IncidentMarker != null) environment.IncidentMarker.gameObject.SetActive(false);
            environment.RevealAllPickpockets(false);
            if (environment.PickpocketTransforms != null && environment.PickpocketTransforms.Length > 1)
            {
                environment.PickpocketTransforms[1].gameObject.SetActive(true);
            }

            ObjectiveHUD.Set("Divan belgelerini inceleyip karar ver", "Belge 1 / " + _decrees.Length);
            DisplayCurrentDecree();
            UpdateStateMetersHUD();
        }

        private void DisplayCurrentDecree()
        {
            DivanDecree d = _decrees[_currentDecreeIndex];
            _decreeCounterText.text = "BELGE " + (_currentDecreeIndex + 1) + " / " + _decrees.Length;
            _decreePetitionerText.text = d.Petitioner;
            _decreeTitleText.text = d.Title;
            _decreeBodyText.text = d.DocumentBody;

            _optionALabel.text = "<b>[1]</b>  " + d.OptionA.Label + "\n<size=16><color=#F5C75C>" + d.OptionA.HintTag + "</color></size>";
            _optionBLabel.text = "<b>[2]</b>  " + d.OptionB.Label + "\n<size=16><color=#F5C75C>" + d.OptionB.HintTag + "</color></size>";

            ObjectiveHUD.SetDetail("Belge " + (_currentDecreeIndex + 1) + " / " + _decrees.Length);
            PlaySfx("parchment", 0.65f);
        }

        public void ChooseDecreeOption(bool choseA)
        {
            if (_act != DivanGameAct.Act1_DivanDecrees || MissionBriefing.BlocksInput) return;

            DivanDecree d = _decrees[_currentDecreeIndex];
            DecreeOption opt = choseA ? d.OptionA : d.OptionB;

            _peopleTrust = Mathf.Clamp(_peopleTrust + opt.PeopleDelta, 0, 100);
            _armyMorale = Mathf.Clamp(_armyMorale + opt.ArmyDelta, 0, 100);
            _treasury = Mathf.Clamp(_treasury + opt.TreasuryDelta, 0, 100);

            if (d.Id == "bread_shortage") _choseBreadHelp = choseA;
            else if (d.Id == "bazaar_guilds") _choseGuildHelp = choseA;
            else if (d.Id == "aqueduct_repair") _choseAqueductHelp = choseA;

            environment.PlaySealStampReaction();
            PlaySfx("seal_stamp", 0.85f);
            ShowSubtitle(SpeakerThought + opt.OutcomeNote, 3.0f);
            UpdateStateMetersHUD();

            _currentDecreeIndex++;
            if (_currentDecreeIndex < _decrees.Length)
            {
                DisplayCurrentDecree();
            }
            else
            {
                _act = DivanGameAct.TransitionToBazaar;
                _divanCardRoot.SetActive(false);
                _transitionPanel.SetActive(true);
                ObjectiveHUD.Set("Tebdil-i kıyafet çarşıya in", "Halkın bizi gerçekte nasıl gördüğünü öğren");
            }
        }

        private IEnumerator TransitionToAct2Routine()
        {
            if (_isTransitioning) yield break;
            _isTransitioning = true;
            _transitionPanel.SetActive(false);

            yield return FadeRoutine(1f, 0.40f);
            EnterAct2BazaarImmediate();
            yield return FadeRoutine(0f, 0.55f);

            _isTransitioning = false;
        }

        private void EnterAct2BazaarImmediate()
        {
            _act = DivanGameAct.Act2_BazaarEavesdrop;
            environment.ApplyBazaarLightingMode();

            _conversations = DivanCouncilData.BuildBazaarConversations(
                _peopleTrust, _armyMorale, _treasury,
                _choseBreadHelp, _choseGuildHelp, _choseAqueductHelp);

            _crosshairDot.enabled = true;
            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, DivanBazaarEnvironment.BazaarPlayerSpawn, 0f);

            ObjectiveHUD.Set("Çarşıda esnafı ve halkı dinle", "Dinlenen konuşma: 0 / " + requiredConversationsBeforeIncident);
            ShowSubtitle(SpeakerThought + "Kimse beni tanımıyor. Tezgâhların yanına yaklaşıp konuşulanlara kulak vereyim.", 4.2f);
            UpdateStateMetersHUD();
        }

        private void EnterAct3PickpocketDefense()
        {
            _act = DivanGameAct.Act3_PickpocketDefense;
            _fpsPlayer.SetInputLocked(true);
            _centerPromptText.gameObject.SetActive(false);
            _crosshairDot.enabled = false;
            _defensePanel.SetActive(true);

            if (environment.IncidentMarker != null) environment.IncidentMarker.gameObject.SetActive(false);
            environment.RevealAllPickpockets(true);

            mainCamera.transform.position = DivanBazaarEnvironment.IncidentAnchor + new Vector3(0f, 1.66f, -0.45f);
            mainCamera.transform.LookAt(DivanBazaarEnvironment.IncidentAnchor + new Vector3(0f, 1.45f, 3.8f));

            _lungesResolved = 0;
            _lungesParried = 0;
            _activeThiefIndex = -1;
            _betweenLungesTimer = 1.25f;

            ObjectiveHUD.Set("Yankesicilerden keseni koru", "Savuşturulan: 0 / " + pickpocketLungeCount + "  •  Kese: 100 Akçe");
            PlaySfx("shout_alert", 0.90f);
            ShowSubtitle(SpeakerThief + "\"Kahramanlık taslayan bir yabancı... O zaman senin keseni de alalım!\"", 3.4f);
            UpdateDefenseUI();
        }

        private void Update()
        {
            if (MissionBriefing.BlocksInput) return;

            HandleGlobalShortcuts();
            UpdateSubtitleAndFlash();

            if (_isTransitioning) return;

            switch (_act)
            {
                case DivanGameAct.Act1_DivanDecrees:
                    UpdateAct1Input();
                    break;
                case DivanGameAct.TransitionToBazaar:
                    UpdateTransitionInput();
                    break;
                case DivanGameAct.Act2_BazaarEavesdrop:
                    UpdateAct2Bazaar();
                    break;
                case DivanGameAct.Act3_PickpocketDefense:
                    UpdateAct3PickpocketDefense();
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

        private void UpdateAct1Input()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.digit1Key.wasPressedThisFrame) ChooseDecreeOption(true);
            else if (kb.digit2Key.wasPressedThisFrame) ChooseDecreeOption(false);
        }

        private void UpdateTransitionInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
            {
                StartCoroutine(TransitionToAct2Routine());
            }
        }

        private void UpdateAct2Bazaar()
        {
            Vector3 p = _fpsPlayer.transform.position;
            p.x = Mathf.Clamp(p.x, -15.2f, 15.2f);
            p.z = Mathf.Clamp(p.z, DivanBazaarEnvironment.BazaarCenter.z - 15.2f, DivanBazaarEnvironment.BazaarCenter.z + 15.2f);
            _fpsPlayer.transform.position = p;

            _nearestConvIndex = -1;
            float bestDist = 4.0f;
            for (int i = 0; i < environment.ConversationPositions.Length; i++)
            {
                float d = Vector2.Distance(
                    new Vector2(p.x, p.z),
                    new Vector2(environment.ConversationPositions[i].x, environment.ConversationPositions[i].z));
                if (d < bestDist)
                {
                    bestDist = d;
                    _nearestConvIndex = i;
                }
            }

            _nearIncident = false;
            if (_incidentUnlocked)
            {
                float incDist = Vector2.Distance(
                    new Vector2(p.x, p.z),
                    new Vector2(DivanBazaarEnvironment.IncidentAnchor.x, DivanBazaarEnvironment.IncidentAnchor.z + 2.0f));
                if (incDist < 4.5f) _nearIncident = true;
            }

            if (_nearIncident)
            {
                SetCenterPrompt("[E]  Yankesiciye müdahale et");
            }
            else if (_nearestConvIndex >= 0)
            {
                SetCenterPrompt("[E]  " + _conversations[_nearestConvIndex].SpeakerGroupTitle + " — Kulak ver");
            }
            else
            {
                SetCenterPrompt(null);
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                if (_nearIncident) EnterAct3PickpocketDefense();
                else if (_nearestConvIndex >= 0) ListenToConversation(_nearestConvIndex);
            }

            UpdateStateMetersHUD();
        }

        private void ListenToConversation(int idx)
        {
            BazaarConversation c = _conversations[idx];
            if (!c.Listened)
            {
                c.Listened = true;
                _conversations[idx] = c;
                _listenedCount++;
                environment.MarkConversationListened(idx);
            }

            ShowSubtitle(SpeakerMerchant + c.Line1 + "\n" + c.Line2, 6.8f);
            PlaySfx("eavesdrop", 0.72f);

            if (!_incidentUnlocked && _listenedCount >= requiredConversationsBeforeIncident)
            {
                _incidentUnlocked = true;
                if (environment.IncidentMarker != null) environment.IncidentMarker.gameObject.SetActive(true);
                PlaySfx("shout_alert", 0.88f);
                ObjectiveHUD.Set("Yaşlı adama yardım et", "Kuzey taraftaki yankesiciye [E] ile müdahale et");
                ShowSubtitle(SpeakerElder + "\"İmdat! Kesemi çaldı! Durdurun şu yankesiciyi!\"", 4.8f);
            }
            else if (!_incidentUnlocked)
            {
                ObjectiveHUD.SetDetail("Dinlenen konuşma: " + _listenedCount + " / " + requiredConversationsBeforeIncident);
            }
        }

        private void UpdateAct3PickpocketDefense()
        {
            float dt = Time.deltaTime;

            Vector3 baseCamPos = DivanBazaarEnvironment.IncidentAnchor + new Vector3(0f, 1.66f, -0.45f);
            if (_cameraShake > 0f)
            {
                _cameraShake = Mathf.Max(0f, _cameraShake - dt * 1.8f);
                baseCamPos += new Vector3((Random.value - 0.5f) * _cameraShake * 0.35f, (Random.value - 0.5f) * _cameraShake * 0.35f, 0f);
            }
            mainCamera.transform.position = baseCamPos;
            mainCamera.transform.LookAt(DivanBazaarEnvironment.IncidentAnchor + new Vector3(0f, 1.42f, 3.8f));

            if (_activeThiefIndex < 0)
            {
                _betweenLungesTimer -= dt;
                if (_betweenLungesTimer <= 0f)
                {
                    if (_lungesResolved >= pickpocketLungeCount)
                    {
                        FinishMiniGame();
                        return;
                    }

                    _activeThiefIndex = Random.Range(0, 3);
                    _lungeTimer = 0f;
                    string dirName = _activeThiefIndex == 0 ? "Soldan [A]" : (_activeThiefIndex == 1 ? "Önden [W]" : "Sağdan [D]");
                    _defensePromptText.text = dirName + " kesene uzanıyor  —  Savuştur (A / W / D veya Space)";
                    _defensePromptText.color = new Color(1f, 0.88f, 0.64f);
                }
                UpdateDefenseUI();
                return;
            }

            _lungeTimer += dt;
            float progress = Mathf.Clamp01(_lungeTimer / pickpocketLungeDuration);
            environment.SetPickpocketLungeProgress(_activeThiefIndex, progress, highlightTelegraph: true);

            if (_defenseProgressFill != null)
            {
                _defenseProgressFill.rectTransform.sizeDelta = new Vector2(714f * progress, -6f);
            }

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            int pressedDir = -1;
            bool genericParry = false;

            if (kb != null)
            {
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) pressedDir = 0;
                else if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) pressedDir = 1;
                else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) pressedDir = 2;
                else if (kb.spaceKey.wasPressedThisFrame) genericParry = true;
            }
            if (!pointerOverUI && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                genericParry = true;
            }

            if (pressedDir >= 0 || genericParry)
            {
                bool correctDir = genericParry || pressedDir == _activeThiefIndex;
                if (correctDir && progress >= 0.20f)
                {
                    _lungesParried++;
                    _lungesResolved++;
                    _cameraShake = 0.20f;
                    PlaySfx("shove_parry", 0.85f);
                    ShowSubtitle(SpeakerThought + "Hamleyi zamanında savuşturdun.", 1.4f);
                    ResetActiveLunge();
                    return;
                }
                else
                {
                    ApplyPickpocketSteal("Yanlış yöne döndün — kesenden 20 Akçe kaptılar.");
                    return;
                }
            }

            if (progress >= 1f)
            {
                ApplyPickpocketSteal("Geç kaldın — yankesici kesenden 20 Akçe aldı.");
            }
        }

        private void ApplyPickpocketSteal(string message)
        {
            _playerPurseCoins = Mathf.Max(0, _playerPurseCoins - 20);
            _lungesResolved++;
            _cameraShake = 0.36f;
            _damageFlashAlpha = 0.38f;
            PlaySfx("coin_steal", 0.85f);
            ShowSubtitle(SpeakerThief + message, 1.8f);
            ResetActiveLunge();
        }

        private void ResetActiveLunge()
        {
            environment.ResetAllPickpocketPoses();
            _activeThiefIndex = -1;
            _betweenLungesTimer = 0.65f;
            if (_defenseProgressFill != null) _defenseProgressFill.rectTransform.sizeDelta = new Vector2(0f, -6f);
            _defensePromptText.text = "Dikkatli ol — sıradaki hamle geliyor...";
            _defensePromptText.color = new Color(0.92f, 0.88f, 0.78f);
            UpdateDefenseUI();
        }

        private void FinishMiniGame()
        {
            _act = DivanGameAct.Act4_Summary;
            _defensePanel.SetActive(false);
            _subtitlePanel.SetActive(false);
            environment.RevealAllPickpockets(false);
            ObjectiveHUD.Hide();
            PlaySfx("victory", 0.85f);

            string reputation = DivanCouncilData.EvaluateRulerReputation(_peopleTrust, _armyMorale, _treasury);
            _hud.SummaryTitleText.text = "Divan ve Çarşı Tamamlandı";
            _hud.SummaryTitleText.color = new Color(0.97f, 0.83f, 0.45f);
            _hud.SummaryScoreText.text = reputation;
            _hud.SummaryScoreText.fontSize = 30f;

            StringBuilder sb = new StringBuilder();
            sb.Append("Halk Güveni: ").Append(_peopleTrust)
              .Append("   •   Asker Morali: ").Append(_armyMorale)
              .Append("   •   Hazine: ").Append(_treasury).Append("\n")
              .Append("Yaşlı adamın kesesi kurtarıldı   •   Kendi kesende kalan: ").Append(_playerPurseCoins).Append(" / 100 Akçe\n\n")
              .Append("<i>\"Sağ olasın yiğit yabancı. Keşke saraydakiler de senin gibi halkın içine inse...\"</i>");

            _hud.SummaryDetailsText.text = sb.ToString();
            _hud.SummaryPanel.SetActive(true);
        }

        private void UpdateStateMetersHUD()
        {
            if (_hud == null) return;
            _hud.ScoreText.text = "Halk: " + _peopleTrust + "  •  Asker: " + _armyMorale + "  •  Hazine: " + _treasury;
            _hud.AttemptsText.text = _act == DivanGameAct.Act1_DivanDecrees
                ? "Divan Meclisi"
                : (_act == DivanGameAct.Act2_BazaarEavesdrop ? "Çarşı (Tebdil-i Kıyafet)" : "Çarşı Meydanı");
            _hud.HistoryText.text = _act == DivanGameAct.Act2_BazaarEavesdrop
                ? (Cursor.lockState == CursorLockMode.Locked ? "Fare kilitli (Esc ile aç)" : "Etrafa bakmak için ekrana tıkla")
                : "";
        }

        private void UpdateDefenseUI()
        {
            if (_purseText != null)
            {
                _purseText.text = "Kesen: " + _playerPurseCoins + " Akçe   •   Savuşturulan: " + _lungesParried + " / " + pickpocketLungeCount;
            }
            ObjectiveHUD.SetDetail("Savuşturulan: " + _lungesParried + " / " + pickpocketLungeCount + "  •  Kese: " + _playerPurseCoins + " Akçe");
            UpdateStateMetersHUD();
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

        private void UpdateSubtitleAndFlash()
        {
            float dt = Time.deltaTime;
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                if (_subtitleTimer <= 0f && _subtitlePanel != null) _subtitlePanel.SetActive(false);
            }
            if (_damageFlashOverlay != null && _damageFlashAlpha > 0f)
            {
                _damageFlashAlpha = Mathf.MoveTowards(_damageFlashAlpha, 0f, dt * 1.3f);
                _damageFlashOverlay.color = new Color(0.76f, 0.08f, 0.08f, _damageFlashAlpha);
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
            AudioClip clip = DivanCouncilAudio.GetClip(key);
            if (clip != null) _audioSource.PlayOneShot(clip, volume);
        }
    }
}
