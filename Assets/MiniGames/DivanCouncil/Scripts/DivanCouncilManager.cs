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

        // 1. Perde Divan Belge Paneli
        private GameObject _divanCardRoot;
        private TextMeshProUGUI _decreeCounterText;
        private TextMeshProUGUI _decreeTitleText;
        private TextMeshProUGUI _decreePetitionerText;
        private TextMeshProUGUI _decreeBodyText;
        private Button _optionAButton;
        private Button _optionBButton;
        private TextMeshProUGUI _optionALabel;
        private TextMeshProUGUI _optionBLabel;

        // Geçiş Paneli (Saray -> Çarşı)
        private GameObject _transitionPanel;
        private TextMeshProUGUI _transitionBodyText;

        // 2. Perde Çarşı Etkileşim & Diyalog Paneli
        private GameObject _bazaarPromptPanel;
        private TextMeshProUGUI _bazaarPromptText;
        private GameObject _dialogueBoxPanel;
        private TextMeshProUGUI _dialogueSpeakerText;
        private TextMeshProUGUI _dialogueBodyText;

        // 3. Perde Yankesici Savunma Paneli
        private GameObject _defensePanel;
        private TextMeshProUGUI _defensePromptText;
        private Image _defenseProgressFill;
        private TextMeshProUGUI _purseText;
        private Image _damageFlashOverlay;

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
        private float _dialogueHideTimer;

        // 3. Perde Yankesici Değişkenleri
        private int _playerPurseCoins = 100;
        private int _lungesResolved;
        private int _lungesParried;
        private int _activeThiefIndex = -1; // 0 = Sol, 1 = Ön, 2 = Sağ
        private float _lungeTimer;
        private float _betweenLungesTimer;
        private float _cameraShake;
        private float _damageFlashAlpha;
        private float _feedbackTimer;

        private void Start()
        {
            ConfigureAtmosphere();
            BuildEnvironmentIfNeeded();
            SetupCameraAndPlayer();
            SetupAudio();
            BuildHUD();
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
            if (environment == null)
            {
                environment = FindFirstObjectByType<DivanBazaarEnvironment>();
            }
            if (environment == null)
            {
                GameObject envGo = new GameObject("DivanBazaarEnvironment");
                envGo.transform.SetParent(transform, false);
                environment = envGo.AddComponent<DivanBazaarEnvironment>();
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
            mainCamera.fieldOfView = 62f;

            GameObject playerGo = new GameObject("FPS_BazaarPlayer");
            _fpsPlayer = playerGo.AddComponent<FirstPersonController>();
            _fpsPlayer.walkSpeed = 5.8f;
            _fpsPlayer.sprintSpeed = 8.6f;
            _fpsPlayer.worldBoundaryRadius = 500f; // Çarşı sınırını kendimiz kontrol edeceğiz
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
                "DİVAN KARARLARI & ÇARŞI TEBDİL-İ KIYAFET",
                "Divan: [1]/[2] veya Tıkla  •  Çarşı: WASD + Fare, [E] Dinle / Müdahale Et  •  R: Yeniden  •  Tab: Ana Dünya",
                "Ana Dünyaya Dön [Tab]",
                StartNewGame,
                () => MiniGameSession.ReturnToHub());

            // Kırmızı hasar / çalınma flaşı
            RectTransform flashRt = TrainingHUDBuilder.CreatePanel(
                "DamageFlash",
                _hud.RootRect,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.82f, 0.08f, 0.08f, 0f));
            _damageFlashOverlay = flashRt.GetComponent<Image>();
            _damageFlashOverlay.raycastTarget = false;
            flashRt.SetAsFirstSibling();

            // 1. Perde: Divan Belge Kartı
            RectTransform card = TrainingHUDBuilder.CreatePanel(
                "DivanDecreeCard",
                _hud.RootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 84f),
                new Vector2(880f, 340f),
                new Color(0.14f, 0.11f, 0.08f, 0.94f));
            _divanCardRoot = card.gameObject;

            _decreeCounterText = TrainingHUDBuilder.CreateText(
                "DecreeCounter", card, "FERMAN 1 / 5", 18f, FontStyles.Bold,
                new Color(0.95f, 0.78f, 0.35f), TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -18f), new Vector2(260f, 28f));

            _decreePetitionerText = TrainingHUDBuilder.CreateText(
                "DecreePetitioner", card, "Arz Eden: ...", 17f, FontStyles.Italic,
                new Color(0.84f, 0.79f, 0.68f), TextAlignmentOptions.Right,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-28f, -18f), new Vector2(520f, 28f));

            _decreeTitleText = TrainingHUDBuilder.CreateText(
                "DecreeTitle", card, "BAŞLIK", 28f, FontStyles.Bold,
                new Color(1f, 0.92f, 0.70f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -52f), new Vector2(820f, 40f));

            _decreeBodyText = TrainingHUDBuilder.CreateText(
                "DecreeBody", card, "", 21f, FontStyles.Normal,
                new Color(0.94f, 0.91f, 0.85f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 14f), new Vector2(810f, 110f));

            _optionAButton = TrainingHUDBuilder.CreateButton(
                "OptionABtn", card, "[1] Seçenek A",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-212f, 22f), new Vector2(396f, 88f),
                new Color(0.18f, 0.42f, 0.28f, 0.98f),
                () => ChooseDecreeOption(true));
            _optionALabel = _optionAButton.GetComponentInChildren<TextMeshProUGUI>();
            _optionALabel.fontSize = 18f;

            _optionBButton = TrainingHUDBuilder.CreateButton(
                "OptionBBtn", card, "[2] Seçenek B",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(212f, 22f), new Vector2(396f, 88f),
                new Color(0.46f, 0.24f, 0.18f, 0.98f),
                () => ChooseDecreeOption(false));
            _optionBLabel = _optionBButton.GetComponentInChildren<TextMeshProUGUI>();
            _optionBLabel.fontSize = 18f;

            // Geçiş Paneli (Saraydan Çarşıya İniş)
            RectTransform transCard = TrainingHUDBuilder.CreatePanel(
                "TransitionToBazaarCard",
                _hud.RootRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(760f, 340f),
                new Color(0.10f, 0.11f, 0.15f, 0.95f));
            _transitionPanel = transCard.gameObject;

            TrainingHUDBuilder.CreateText(
                "TransTitle", transCard, "TEBDİL-İ KIYAFET VAKTİ", 32f, FontStyles.Bold,
                new Color(1f, 0.84f, 0.42f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -28f), new Vector2(700f, 44f));

            _transitionBodyText = TrainingHUDBuilder.CreateText(
                "TransBody", transCard,
                "Divan kararlarını mühürledin. Fakat vezirlerin anlattıkları gerçeği yansıtıyor mu?\n\nSaray hayatından uzaklaşıp kimliğini gizleyerek çarşıya iniyorsun. Esnafın ve halkın kendi aralarındaki konuşmalarını dinle!",
                21f, FontStyles.Normal, new Color(0.90f, 0.91f, 0.94f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 4f), new Vector2(680f, 145f));

            TrainingHUDBuilder.CreateButton(
                "GoBazaarBtn", transCard, "Çarşıya İn (Tebdil-i Kıyafet) [E / Space]",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 28f), new Vector2(440f, 56f),
                new Color(0.22f, 0.48f, 0.32f, 1f),
                EnterAct2Bazaar);
            _transitionPanel.SetActive(false);

            // 2. Perde: Çarşı Etkileşim & Diyalog Kutusu
            RectTransform promptRt = TrainingHUDBuilder.CreatePanel(
                "BazaarPrompt",
                _hud.RootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 92f),
                new Vector2(540f, 58f),
                new Color(0.08f, 0.10f, 0.14f, 0.88f));
            _bazaarPromptPanel = promptRt.gameObject;
            _bazaarPromptText = TrainingHUDBuilder.CreateText(
                "BazaarPromptText", promptRt, "[E] Kulak Misafiri Ol", 23f, FontStyles.Bold,
                new Color(1f, 0.85f, 0.34f), TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _bazaarPromptPanel.SetActive(false);

            RectTransform dlgRt = TrainingHUDBuilder.CreatePanel(
                "BazaarDialogueBox",
                _hud.RootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 162f),
                new Vector2(820f, 144f),
                new Color(0.09f, 0.08f, 0.07f, 0.92f));
            _dialogueBoxPanel = dlgRt.gameObject;

            _dialogueSpeakerText = TrainingHUDBuilder.CreateText(
                "DlgSpeaker", dlgRt, "Esnaf", 21f, FontStyles.Bold,
                new Color(0.98f, 0.80f, 0.36f), TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -14f), new Vector2(760f, 30f));

            _dialogueBodyText = TrainingHUDBuilder.CreateText(
                "DlgBody", dlgRt, "", 19f, FontStyles.Normal,
                new Color(0.94f, 0.93f, 0.89f), TextAlignmentOptions.TopLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f), new Vector2(-48f, -54f));
            _dialogueBoxPanel.SetActive(false);

            // 3. Perde: Yankesici Savunma Paneli
            RectTransform defRt = TrainingHUDBuilder.CreatePanel(
                "PickpocketDefensePanel",
                _hud.RootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 82f),
                new Vector2(720f, 128f),
                new Color(0.14f, 0.06f, 0.06f, 0.92f));
            _defensePanel = defRt.gameObject;

            _purseText = TrainingHUDBuilder.CreateText(
                "PurseText", defRt, "Kesen: 100 Akçe   •   Savuşturulan: 0 / 6", 19f, FontStyles.Bold,
                new Color(1f, 0.86f, 0.38f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -10f), new Vector2(680f, 28f));

            _defensePromptText = TrainingHUDBuilder.CreateText(
                "DefensePrompt", defRt, "YANKESİCİLERE DİKKAT ET!", 26f, FontStyles.Bold,
                Color.white, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 4f), new Vector2(690f, 38f));

            RectTransform barBg = TrainingHUDBuilder.CreatePanel(
                "DefenseBarBg", defRt,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(620f, 22f),
                new Color(0.20f, 0.12f, 0.12f, 1f));

            RectTransform barFill = TrainingHUDBuilder.CreatePanel(
                "DefenseBarFill", barBg,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(3f, 0f), new Vector2(0f, -6f),
                new Color(0.95f, 0.32f, 0.24f, 1f));
            _defenseProgressFill = barFill.GetComponent<Image>();
            _defensePanel.SetActive(false);
        }

        public void StartNewGame()
        {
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
            _dialogueHideTimer = 0f;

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

            mainCamera.transform.position = DivanBazaarEnvironment.DivanSeatCameraPos;
            mainCamera.transform.LookAt(DivanBazaarEnvironment.DivanSeatLookTarget);

            _divanCardRoot.SetActive(true);
            _transitionPanel.SetActive(false);
            _bazaarPromptPanel.SetActive(false);
            _dialogueBoxPanel.SetActive(false);
            _defensePanel.SetActive(false);
            _hud.SummaryPanel.SetActive(false);

            if (environment.IncidentMarker != null) environment.IncidentMarker.gameObject.SetActive(false);
            environment.RevealAllPickpockets(false);
            if (environment.PickpocketTransforms != null && environment.PickpocketTransforms.Length > 1)
            {
                environment.PickpocketTransforms[1].gameObject.SetActive(true);
            }

            DisplayCurrentDecree();
            UpdateStateMetersHUD();
        }

        private void DisplayCurrentDecree()
        {
            DivanDecree d = _decrees[_currentDecreeIndex];
            _decreeCounterText.text = "BELGE " + (_currentDecreeIndex + 1) + " / " + _decrees.Length;
            _decreePetitionerText.text = "Arz Eden: " + d.Petitioner;
            _decreeTitleText.text = d.Title;
            _decreeBodyText.text = d.DocumentBody;

            _optionALabel.text = "[1] " + d.OptionA.Label + "\n<size=15><color=#F6DE8A>" + d.OptionA.HintTag + "</color></size>";
            _optionBLabel.text = "[2] " + d.OptionB.Label + "\n<size=15><color=#F6DE8A>" + d.OptionB.HintTag + "</color></size>";

            PlaySfx("parchment", 0.70f);
        }

        public void ChooseDecreeOption(bool choseA)
        {
            if (_act != DivanGameAct.Act1_DivanDecrees) return;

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
            ShowFeedback("FERMAN MÜHÜRLENDİ", opt.OutcomeNote, new Color(1f, 0.85f, 0.36f), 2.4f);

            UpdateStateMetersHUD();

            _currentDecreeIndex++;
            if (_currentDecreeIndex < _decrees.Length)
            {
                DisplayCurrentDecree();
            }
            else
            {
                // 1. Perde tamamlandı -> Tebdil-i Kıyafet Çarşı Geçişi
                _act = DivanGameAct.TransitionToBazaar;
                _divanCardRoot.SetActive(false);
                _transitionPanel.SetActive(true);
            }
        }

        private void EnterAct2Bazaar()
        {
            _act = DivanGameAct.Act2_BazaarEavesdrop;
            _transitionPanel.SetActive(false);

            _conversations = DivanCouncilData.BuildBazaarConversations(
                _peopleTrust, _armyMorale, _treasury,
                _choseBreadHelp, _choseGuildHelp, _choseAqueductHelp);

            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, DivanBazaarEnvironment.BazaarPlayerSpawn, 0f);

            ShowFeedback("ÇARŞIYA İNDİN (TEBDİL-İ KIYAFET)", "Kimliğin gizli! Esnafın yanına yaklaşıp [E] ile konuşmaları dinle.", new Color(0.62f, 0.92f, 1f), 3.4f);
            UpdateStateMetersHUD();
        }

        private void EnterAct3PickpocketDefense()
        {
            _act = DivanGameAct.Act3_PickpocketDefense;
            _fpsPlayer.SetInputLocked(true);
            _bazaarPromptPanel.SetActive(false);
            _dialogueBoxPanel.SetActive(false);
            _defensePanel.SetActive(true);

            if (environment.IncidentMarker != null) environment.IncidentMarker.gameObject.SetActive(false);
            environment.RevealAllPickpockets(true);

            mainCamera.transform.position = DivanBazaarEnvironment.IncidentAnchor + new Vector3(0f, 1.66f, -0.45f);
            mainCamera.transform.LookAt(DivanBazaarEnvironment.IncidentAnchor + new Vector3(0f, 1.45f, 3.8f));

            _lungesResolved = 0;
            _lungesParried = 0;
            _activeThiefIndex = -1;
            _betweenLungesTimer = 1.15f;

            PlaySfx("shout_alert", 0.92f);
            ShowFeedback("YANKESİCİ ÇETESİ ETRAFINI SARDI!", "\"Kahramanlık taslama yabancı, senin keseni de alalım!\" — [A] Sol / [W] Ön / [D] Sağ veya [Space] ile savuştur!", new Color(1f, 0.34f, 0.26f), 3.4f);
            UpdateDefenseUI();
        }

        private void Update()
        {
            HandleGlobalShortcuts();
            UpdateFeedbackFade();
            UpdateDamageFlash();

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

            if (kb.rKey.wasPressedThisFrame)
            {
                StartNewGame();
            }
            else if (kb.tabKey.wasPressedThisFrame)
            {
                MiniGameSession.ReturnToHub();
            }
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
                EnterAct2Bazaar();
            }
        }

        private void UpdateAct2Bazaar()
        {
            // Oyuncuyu çarşı duvarları içinde tut
            Vector3 p = _fpsPlayer.transform.position;
            p.x = Mathf.Clamp(p.x, -15.2f, 15.2f);
            p.z = Mathf.Clamp(p.z, DivanBazaarEnvironment.BazaarCenter.z - 15.2f, DivanBazaarEnvironment.BazaarCenter.z + 15.2f);
            _fpsPlayer.transform.position = p;

            if (_dialogueHideTimer > 0f)
            {
                _dialogueHideTimer -= Time.deltaTime;
                if (_dialogueHideTimer <= 0f) _dialogueBoxPanel.SetActive(false);
            }

            // En yakın konuşma grubu veya yankesici olayını bul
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
                if (incDist < 4.5f)
                {
                    _nearIncident = true;
                }
            }

            if (_nearIncident)
            {
                _bazaarPromptPanel.SetActive(true);
                _bazaarPromptText.text = "[E] YANKESİCİYE MÜDAHALE ET!";
                _bazaarPromptText.color = new Color(1f, 0.34f, 0.28f);
            }
            else if (_nearestConvIndex >= 0)
            {
                _bazaarPromptPanel.SetActive(true);
                string tag = _conversations[_nearestConvIndex].Listened ? "(Tekrar Dinle)" : "(Kulak Misafiri Ol)";
                _bazaarPromptText.text = "[E] " + _conversations[_nearestConvIndex].SpeakerGroupTitle + " " + tag;
                _bazaarPromptText.color = new Color(1f, 0.86f, 0.36f);
            }
            else
            {
                _bazaarPromptPanel.SetActive(false);
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                if (_nearIncident)
                {
                    EnterAct3PickpocketDefense();
                }
                else if (_nearestConvIndex >= 0)
                {
                    ListenToConversation(_nearestConvIndex);
                }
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

            _dialogueSpeakerText.text = c.SpeakerGroupTitle;
            _dialogueBodyText.text = c.Line1 + "\n\n" + c.Line2;
            _dialogueBoxPanel.SetActive(true);
            _dialogueHideTimer = 7.5f;
            PlaySfx("eavesdrop", 0.72f);

            if (!_incidentUnlocked && _listenedCount >= requiredConversationsBeforeIncident)
            {
                _incidentUnlocked = true;
                if (environment.IncidentMarker != null) environment.IncidentMarker.gameObject.SetActive(true);
                PlaySfx("shout_alert", 0.90f);
                ShowFeedback("İMDAT! YANKESİCİ VAR!", "Kuzey tarafta bir yankesici yaşlı adamın kesesini çalıyor — koş ve [E] ile müdahale et!", new Color(1f, 0.36f, 0.28f), 4.5f);
            }
        }

        private void UpdateAct3PickpocketDefense()
        {
            float dt = Time.deltaTime;

            // Hafif kamera sarsıntısı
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
                    string dirName = _activeThiefIndex == 0 ? "SOLDAN [A]" : (_activeThiefIndex == 1 ? "ÖNDEN [W]" : "SAĞDAN [D]");
                    _defensePromptText.text = dirName + " KESENE UZANIYOR!  (A / W / D veya Space / Sol Tık)";
                    _defensePromptText.color = new Color(1f, 0.42f, 0.30f);
                }
                UpdateDefenseUI();
                return;
            }

            _lungeTimer += dt;
            float progress = Mathf.Clamp01(_lungeTimer / pickpocketLungeDuration);
            environment.SetPickpocketLungeProgress(_activeThiefIndex, progress, highlightTelegraph: true);

            if (_defenseProgressFill != null)
            {
                _defenseProgressFill.rectTransform.sizeDelta = new Vector2(614f * progress, -6f);
            }

            // Oyuncu savuşturma girdisi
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
                if (correctDir && progress >= 0.22f)
                {
                    // Başarıyla itip savuşturdu!
                    _lungesParried++;
                    _lungesResolved++;
                    _cameraShake = 0.22f;
                    PlaySfx("shove_parry", 0.85f);
                    ShowFeedback("SAVUŞTURDUN!", "Yankesiciyi geriye itip keseni korudun!", new Color(0.45f, 0.96f, 0.56f), 1.3f);
                    ResetActiveLunge();
                    return;
                }
                else
                {
                    // Yanlış yöne hamle -> Kesenin ucundan çaldılar!
                    ApplyPickpocketSteal("Yanlış yöne döndün — yankesici kesenden 20 Akçe kaptı!");
                    return;
                }
            }

            // Süre doldu -> Yankesici kesene ulaştı!
            if (progress >= 1f)
            {
                ApplyPickpocketSteal("Geç kaldın — yankesici kesenden 20 Akçe çaldı!");
            }
        }

        private void ApplyPickpocketSteal(string message)
        {
            _playerPurseCoins = Mathf.Max(0, _playerPurseCoins - 20);
            _lungesResolved++;
            _cameraShake = 0.38f;
            _damageFlashAlpha = 0.42f;
            PlaySfx("coin_steal", 0.85f);
            ShowFeedback("KESENDEN ÇALDILAR!", message, new Color(1f, 0.30f, 0.26f), 1.5f);
            ResetActiveLunge();
        }

        private void ResetActiveLunge()
        {
            environment.ResetAllPickpocketPoses();
            _activeThiefIndex = -1;
            _betweenLungesTimer = 0.65f;
            if (_defenseProgressFill != null) _defenseProgressFill.rectTransform.sizeDelta = new Vector2(0f, -6f);
            _defensePromptText.text = "HAZIRLAN — DİĞER YANKESİCİ GELİYOR...";
            _defensePromptText.color = new Color(1f, 0.86f, 0.40f);
            UpdateDefenseUI();
        }

        private void FinishMiniGame()
        {
            _act = DivanGameAct.Act4_Summary;
            _defensePanel.SetActive(false);
            environment.RevealAllPickpockets(false);
            PlaySfx("victory", 0.85f);

            string reputation = DivanCouncilData.EvaluateRulerReputation(_peopleTrust, _armyMorale, _treasury);
            _hud.SummaryTitleText.text = "DİVAN & ÇARŞI GÖREVİ TAMAMLANDI";
            _hud.SummaryTitleText.color = new Color(0.98f, 0.84f, 0.38f);
            _hud.SummaryScoreText.text = reputation;
            _hud.SummaryScoreText.fontSize = 30f;

            StringBuilder sb = new StringBuilder();
            sb.Append("Halk Güveni: ").Append(_peopleTrust)
              .Append("   •   Asker Morali: ").Append(_armyMorale)
              .Append("   •   Hazine: ").Append(_treasury).Append("\n")
              .Append("Yaşlı Adamın Kesesi Kurtarıldı  •  Kendi Kesende Kalan: ").Append(_playerPurseCoins).Append(" / 100 Akçe\n\n")
              .Append("Yaşlı Adam: \"Sağ olasın yiğit yabancı! Keşke saraydakiler de senin gibi halkın içine inse...\"");

            _hud.SummaryDetailsText.text = sb.ToString();
            _hud.SummaryPanel.SetActive(true);
        }

        private void UpdateStateMetersHUD()
        {
            if (_hud == null) return;
            _hud.ScoreText.text = "Halk: " + _peopleTrust + "  •  Asker: " + _armyMorale + "  •  Hazine: " + _treasury;

            if (_act == DivanGameAct.Act1_DivanDecrees)
            {
                _hud.AttemptsText.text = "1. Perde: Divan Meclisi (Belge " + Mathf.Min(_currentDecreeIndex + 1, _decrees.Length) + "/" + _decrees.Length + ")";
                _hud.HistoryText.text = "Belgeleri incele, [1] veya [2] ile mühürle";
            }
            else if (_act == DivanGameAct.Act2_BazaarEavesdrop)
            {
                _hud.AttemptsText.text = _incidentUnlocked
                    ? "2. Perde: YANKESİCİYE MÜDAHALE ET! (Kuzey Meydan)"
                    : "2. Perde: Çarşıda Esnafı Dinle (" + _listenedCount + " / " + _conversations.Length + ")";
                _hud.HistoryText.text = Cursor.lockState == CursorLockMode.Locked
                    ? "Tebdil-i Kıyafet • Fare Kilitli (Esc: Çık)"
                    : "Tebdil-i Kıyafet • Fare için ekrana tıkla";
            }
            else if (_act == DivanGameAct.Act3_PickpocketDefense)
            {
                _hud.AttemptsText.text = "3. Perde: Yankesicilerden Keseni Koru!";
                _hud.HistoryText.text = "Kesen: " + _playerPurseCoins + " Akçe";
            }
        }

        private void UpdateDefenseUI()
        {
            if (_purseText != null)
            {
                _purseText.text = "Kesen: " + _playerPurseCoins + " Akçe   •   Savuşturulan: " + _lungesParried + " / " + pickpocketLungeCount;
            }
            UpdateStateMetersHUD();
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

        private void UpdateDamageFlash()
        {
            if (_damageFlashOverlay == null) return;
            _damageFlashAlpha = Mathf.MoveTowards(_damageFlashAlpha, 0f, Time.deltaTime * 1.3f);
            _damageFlashOverlay.color = new Color(0.82f, 0.08f, 0.08f, _damageFlashAlpha);
        }

        private void PlaySfx(string key, float volume)
        {
            if (_audioSource == null) return;
            AudioClip clip = DivanCouncilAudio.GetClip(key);
            if (clip != null) _audioSource.PlayOneShot(clip, volume);
        }
    }
}
