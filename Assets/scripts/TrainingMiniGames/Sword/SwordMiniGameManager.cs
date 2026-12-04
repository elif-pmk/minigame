using System.Collections.Generic;
using System.Text;
using TMPro;
using TrainingMiniGames.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TrainingMiniGames.Sword
{
    public class SwordMiniGameManager : MonoBehaviour
    {
        public const string ArcherySceneName = "ArcheryTraining_Scene";

        [Header("Tur Ayarları")]
        public int strikesPerRound = 6;
        public int maxScorePerStrike = 10;
        public float baseCursorSpeed = 1.65f;
        public float speedIncreasePerStrike = 0.14f;

        [Header("Zamanlama Çubuğu Bantları (0..1 Merkezden Uzaklık)")]
        [Range(0.05f, 0.20f)] public float perfectHalfWidth = 0.11f;  // 10 Puan (Altın — kasıtlı ıskalama ile erişilemez)
        [Range(0.20f, 0.45f)] public float goodHalfWidth = 0.30f;     // 7 Puan (Yeşil)
        [Range(0.40f, 0.70f)] public float weakHalfWidth = 0.54f;     // 4 Puan (Sarı)

        [Header("Kasıtlı Iskalama Ayarları (En Yüksek Puan Asla Alınamaz)")]
        public DeliberateMissConfig deliberateMissConfig = new DeliberateMissConfig
        {
            enforceDeliberateMiss = true,
            blockSingleAttemptMaxScore = true,
            guaranteedDeliberateMissesPerRound = 1,
            highScoreInterventionRatio = 0.65f,
            maxReachableScoreRatio = 0.70f,
            showNarrativeFeedback = true
        };

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public TrainingDummyVisual dummy;
        public Camera mainCamera;

        private SwordVisual _swordVisual;
        private AudioSource _audioSource;
        private TrainingHUDRefs _hud;

        // Kılıç özel HUD elemanları
        private GameObject _timingWidgetRoot;
        private TextMeshProUGUI _directionPromptText;
        private RectTransform _timingTrackRect;
        private RectTransform _timingCursorRect;
        private Image _timingCursorImage;
        private RectTransform _ghostPressedMarkerRect;

        // Oyun durumu
        private readonly DeliberateMissEvaluator _missEvaluator = new DeliberateMissEvaluator();
        private readonly List<int> _strikeScores = new List<int>();
        private readonly List<SabotageType> _strikeSabotages = new List<SabotageType>();

        private int _totalScore;
        private int _strikesRemaining;
        private int _strikeIndex;
        private int _roundId;
        private bool _roundFinished;
        private bool _waitingForStrike;

        private SwordStrikeDirection _targetDirection;
        private float _cursorPos;       // -1 .. +1
        private float _cursorDir = 1f;
        private float _cursorSpeed;
        private float _feedbackTimer;
        private float _cursorSlipLerpTimer;
        private float _cursorSlipFrom;
        private float _cursorSlipTo;

        private void Start()
        {
            BuildArenaHierarchyIfNeeded();
            SetupCameraAndSword();
            SetupAudio();
            BuildSwordHUD();
            StartNewRound();
        }

        /// <summary>
        /// 3D Kılıç talim avlusunu ve kuklayı oluşturur. Editor aracı tarafından da çağrılabilir.
        /// </summary>
        public void BuildArenaHierarchyIfNeeded()
        {
            Transform arenaRoot = transform.Find("SwordArena_Root");
            if (arenaRoot == null)
            {
                GameObject rootGo = new GameObject("SwordArena_Root");
                rootGo.transform.SetParent(transform, false);
                arenaRoot = rootGo.transform;

                Material sandMat = TrainingVisualUtils.CreateMaterial(new Color(0.64f, 0.56f, 0.40f), 0.10f);
                Material stoneRingMat = TrainingVisualUtils.CreateMaterial(new Color(0.45f, 0.46f, 0.48f), 0.22f);
                Material grassOuterMat = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.38f, 0.19f), 0.12f);
                Material woodMat = TrainingVisualUtils.CreateMaterial(new Color(0.35f, 0.22f, 0.11f), 0.20f);
                Material ironMat = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.32f, 0.36f), 0.65f, 0.80f);
                Material emberMat = TrainingVisualUtils.CreateMaterial(
                    new Color(1f, 0.48f, 0.12f),
                    0.3f,
                    0f,
                    new Color(1.8f, 0.62f, 0.12f));
                Material bannerMat = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.30f, 0.56f), 0.24f);

                // Dış Çim Alan
                TrainingVisualUtils.CreatePart("OuterGrass", PrimitiveType.Cube, arenaRoot,
                    new Vector3(0f, -0.26f, 0f), Vector3.zero, new Vector3(36f, 0.5f, 36f), grassOuterMat);

                // Kum Talim Çemberi
                TrainingVisualUtils.CreatePart("SandPit", PrimitiveType.Cylinder, arenaRoot,
                    new Vector3(0f, 0.01f, 0f), Vector3.zero, new Vector3(9.6f, 0.04f, 9.6f), sandMat);

                // Taş Çember Kenarlığı
                for (int i = 0; i < 16; i++)
                {
                    float angle = (i / 16f) * Mathf.PI * 2f;
                    Vector3 pos = new Vector3(Mathf.Cos(angle) * 5.0f, 0.16f, Mathf.Sin(angle) * 5.0f);
                    TrainingVisualUtils.CreatePart("RingStone_" + i, PrimitiveType.Cube, arenaRoot,
                        pos, new Vector3(0f, -angle * Mathf.Rad2Deg, 0f), new Vector3(0.42f, 0.32f, 1.85f), stoneRingMat);
                }

                // Arka Çit & Kılıç Standı
                TrainingVisualUtils.CreatePart("BackFence_PostL", PrimitiveType.Cylinder, arenaRoot,
                    new Vector3(-3.4f, 0.9f, 4.4f), Vector3.zero, new Vector3(0.20f, 0.9f, 0.20f), woodMat);
                TrainingVisualUtils.CreatePart("BackFence_PostR", PrimitiveType.Cylinder, arenaRoot,
                    new Vector3(3.4f, 0.9f, 4.4f), Vector3.zero, new Vector3(0.20f, 0.9f, 0.20f), woodMat);
                TrainingVisualUtils.CreatePart("BackFence_Beam", PrimitiveType.Cube, arenaRoot,
                    new Vector3(0f, 1.35f, 4.4f), Vector3.zero, new Vector3(7.0f, 0.16f, 0.16f), woodMat);

                // Silah Rafı (Sağ Arka)
                BuildWeaponRack(arenaRoot, new Vector3(2.85f, 0f, 2.35f), new Vector3(0f, -35f, 0f), woodMat, ironMat);

                // Meşale Mangalları (Sol & Sağ)
                BuildBrazier(arenaRoot, new Vector3(-2.65f, 0f, 2.1f), ironMat, emberMat);
                BuildBrazier(arenaRoot, new Vector3(2.65f, 0f, -0.35f), ironMat, emberMat);

                // Arka Sancak
                TrainingVisualUtils.CreatePart("BannerPole", PrimitiveType.Cylinder, arenaRoot,
                    new Vector3(-2.9f, 2.1f, 3.8f), Vector3.zero, new Vector3(0.11f, 2.1f, 0.11f), woodMat);
                TrainingVisualUtils.CreatePart("BannerCloth", PrimitiveType.Cube, arenaRoot,
                    new Vector3(-2.9f, 3.1f, 3.7f), Vector3.zero, new Vector3(0.75f, 1.6f, 0.05f), bannerMat);
            }

            if (dummy == null)
            {
                dummy = FindFirstObjectByType<TrainingDummyVisual>();
            }
            if (dummy == null)
            {
                GameObject dummyGo = new GameObject("TrainingDummy");
                dummyGo.transform.SetParent(transform, false);
                dummyGo.transform.position = new Vector3(0f, 0f, 0.55f);
                dummy = dummyGo.AddComponent<TrainingDummyVisual>();
            }
            dummy.BuildVisualsIfNeeded();
        }

        private void BuildWeaponRack(Transform parent, Vector3 pos, Vector3 euler, Material woodMat, Material steelMat)
        {
            GameObject rack = new GameObject("WeaponRack");
            rack.transform.SetParent(parent, false);
            rack.transform.position = pos;
            rack.transform.eulerAngles = euler;

            TrainingVisualUtils.CreatePart("LegL", PrimitiveType.Cube, rack.transform,
                new Vector3(-0.75f, 0.65f, 0f), Vector3.zero, new Vector3(0.12f, 1.3f, 0.45f), woodMat);
            TrainingVisualUtils.CreatePart("LegR", PrimitiveType.Cube, rack.transform,
                new Vector3(0.75f, 0.65f, 0f), Vector3.zero, new Vector3(0.12f, 1.3f, 0.45f), woodMat);
            TrainingVisualUtils.CreatePart("BarLow", PrimitiveType.Cube, rack.transform,
                new Vector3(0f, 0.32f, 0f), Vector3.zero, new Vector3(1.6f, 0.10f, 0.14f), woodMat);
            TrainingVisualUtils.CreatePart("BarHigh", PrimitiveType.Cube, rack.transform,
                new Vector3(0f, 0.96f, 0f), Vector3.zero, new Vector3(1.6f, 0.10f, 0.14f), woodMat);

            for (int i = -1; i <= 1; i++)
            {
                TrainingVisualUtils.CreatePart("SpareSword_" + (i + 1), PrimitiveType.Cube, rack.transform,
                    new Vector3(i * 0.42f, 0.85f, -0.06f), new Vector3(8f, 0f, 0f), new Vector3(0.06f, 1.15f, 0.02f), steelMat);
            }
        }

        private void BuildBrazier(Transform parent, Vector3 pos, Material ironMat, Material emberMat)
        {
            GameObject b = new GameObject("Brazier");
            b.transform.SetParent(parent, false);
            b.transform.position = pos;

            TrainingVisualUtils.CreatePart("Stand", PrimitiveType.Cylinder, b.transform,
                new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(0.18f, 0.55f, 0.18f), ironMat);
            TrainingVisualUtils.CreatePart("Bowl", PrimitiveType.Cylinder, b.transform,
                new Vector3(0f, 1.14f, 0f), Vector3.zero, new Vector3(0.62f, 0.14f, 0.62f), ironMat);
            TrainingVisualUtils.CreatePart("Embers", PrimitiveType.Sphere, b.transform,
                new Vector3(0f, 1.24f, 0f), Vector3.zero, new Vector3(0.46f, 0.22f, 0.46f), emberMat);
        }

        private void SetupCameraAndSword()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            if (mainCamera == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            mainCamera.transform.position = new Vector3(0f, 1.78f, -2.05f);
            mainCamera.transform.LookAt(dummy.DummyCenterWorld + new Vector3(0f, 0.12f, 0f));
            mainCamera.fieldOfView = 56f;

            GameObject swordGo = new GameObject("FirstPersonSword");
            _swordVisual = swordGo.AddComponent<SwordVisual>();
            _swordVisual.BuildVisuals(mainCamera.transform);
        }

        private void SetupAudio()
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
            }
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }

        private void BuildSwordHUD()
        {
            _hud = TrainingHUDBuilder.BuildHUD(
                "KILIÇ İDMANI",
                "A (Sol) / W (Üst) / D (Sağ)  veya  Space / Sol Tık: Zamanlama Çubuğu Altın Bölgedeyken Vur  •  R: Yeniden  •  Tab: Okçuluk",
                "Okçuluk İdmanı [Tab]",
                StartNewRound,
                SwitchToArcheryScene);

            // Zamanlama Çubuğu ve Yön İsteği Widget'ı
            RectTransform container = TrainingHUDBuilder.CreatePanel(
                "SwordTimingWidget",
                _hud.RootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 84f),
                new Vector2(760f, 128f),
                new Color(0.07f, 0.08f, 0.12f, 0.86f));
            _timingWidgetRoot = container.gameObject;

            _directionPromptText = TrainingHUDBuilder.CreateText(
                "DirectionPrompt",
                container,
                "HEDEF BÖLGE: ÜST [W]  (veya Space / Sol Tık)",
                25f,
                FontStyles.Bold,
                new Color(1f, 0.86f, 0.36f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -14f),
                new Vector2(720f, 38f));

            // Zamanlama Rayı (Kırmızı taban = Iska)
            _timingTrackRect = TrainingHUDBuilder.CreatePanel(
                "TimingTrack_Miss",
                container,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 22f),
                new Vector2(680f, 40f),
                new Color(0.68f, 0.17f, 0.18f, 0.95f));

            float trackWidth = 680f;

            // Zayıf Bölge (Sarı - 4 Puan)
            TrainingHUDBuilder.CreatePanel(
                "Band_Weak",
                _timingTrackRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(trackWidth * weakHalfWidth, 40f),
                new Color(0.86f, 0.64f, 0.14f, 0.96f));

            // İyi Bölge (Yeşil - 7 Puan)
            TrainingHUDBuilder.CreatePanel(
                "Band_Good",
                _timingTrackRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(trackWidth * goodHalfWidth, 40f),
                new Color(0.20f, 0.68f, 0.36f, 0.98f));

            // Mükemmel Bölge (Altın - 10 Puan — kasıtlı ıskalama engeller!)
            TrainingHUDBuilder.CreatePanel(
                "Band_Perfect",
                _timingTrackRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(trackWidth * perfectHalfWidth, 40f),
                new Color(1f, 0.86f, 0.18f, 1f));

            // Oyuncunun bastığı ilk noktayı gösteren soluk iz (sabotaj kaymasını görsel olarak belli eder)
            _ghostPressedMarkerRect = TrainingHUDBuilder.CreatePanel(
                "PressedGhostMarker",
                _timingTrackRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(6f, 46f),
                new Color(1f, 1f, 1f, 0.35f));
            _ghostPressedMarkerRect.gameObject.SetActive(false);

            // Hareketli Zamanlama İmleci
            _timingCursorRect = TrainingHUDBuilder.CreatePanel(
                "TimingCursor",
                _timingTrackRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(10f, 54f),
                Color.white);
            _timingCursorImage = _timingCursorRect.GetComponent<Image>();

            // Bant Puan Etiketleri
            TrainingHUDBuilder.CreateText(
                "BandLegend",
                container,
                "Kırmızı: Iska (0)   •   Sarı: Sıyırdı (4)   •   Yeşil: İyi (7)   •   Altın: Mükemmel (10)",
                15f,
                FontStyles.Normal,
                new Color(0.76f, 0.80f, 0.86f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 2f),
                new Vector2(720f, 18f));
        }

        public void StartNewRound()
        {
            _roundId++;
            _totalScore = 0;
            _strikesRemaining = Mathf.Max(1, strikesPerRound);
            _strikeIndex = 0;
            _roundFinished = false;
            _strikeScores.Clear();
            _strikeSabotages.Clear();

            _missEvaluator.ResetRound(strikesPerRound, maxScorePerStrike, deliberateMissConfig);

            if (_hud != null)
            {
                _hud.SummaryPanel.SetActive(false);
                _hud.FeedbackGroup.alpha = 0f;
            }
            if (_timingWidgetRoot != null)
            {
                _timingWidgetRoot.SetActive(true);
            }

            PrepareNextStrike();
            UpdateScoreUI();
        }

        private void PrepareNextStrike()
        {
            if (_strikesRemaining <= 0)
            {
                FinishRound();
                return;
            }

            // Her darbede farklı bir bölge vurgula
            SwordStrikeDirection nextDir = (SwordStrikeDirection)Random.Range(0, 3);
            if (_strikeIndex > 0 && nextDir == _targetDirection)
            {
                nextDir = (SwordStrikeDirection)(((int)nextDir + 1) % 3);
            }
            _targetDirection = nextDir;

            _cursorPos = Random.value < 0.5f ? -0.92f : 0.92f;
            _cursorDir = _cursorPos < 0f ? 1f : -1f;
            _cursorSpeed = baseCursorSpeed + _strikeIndex * speedIncreasePerStrike;
            _waitingForStrike = true;
            _cursorSlipLerpTimer = 0f;

            if (_ghostPressedMarkerRect != null) _ghostPressedMarkerRect.gameObject.SetActive(false);
            if (_timingCursorImage != null) _timingCursorImage.color = Color.white;

            if (dummy != null)
            {
                dummy.SetActiveZone(_targetDirection, true);
            }

            if (_directionPromptText != null)
            {
                _directionPromptText.text = "HEDEF BÖLGE: " + TrainingDummyVisual.GetDirectionLabel(_targetDirection)
                    + "   (veya Space / Sol Tık)";
            }

            UpdateCursorVisual(_cursorPos);
        }

        private void Update()
        {
            HandleGlobalShortcuts();
            UpdateFeedbackFade();

            if (_roundFinished) return;

            if (_waitingForStrike)
            {
                // Zamanlama imlecini ileri geri hareket ettir
                _cursorPos += _cursorDir * _cursorSpeed * Time.deltaTime;
                if (_cursorPos >= 1f)
                {
                    _cursorPos = 1f;
                    _cursorDir = -1f;
                }
                else if (_cursorPos <= -1f)
                {
                    _cursorPos = -1f;
                    _cursorDir = 1f;
                }

                UpdateCursorVisual(_cursorPos);
                HandleStrikeInput();
            }
            else if (_cursorSlipLerpTimer > 0f)
            {
                // Kasıtlı ıskalama / sapma sırasında imlecin altın bölgeden kayışını görünür kıl
                _cursorSlipLerpTimer = Mathf.Max(0f, _cursorSlipLerpTimer - Time.deltaTime);
                float t = 1f - (_cursorSlipLerpTimer / 0.16f);
                float pos = Mathf.Lerp(_cursorSlipFrom, _cursorSlipTo, Mathf.SmoothStep(0f, 1f, t));
                UpdateCursorVisual(pos);
            }
        }

        private void HandleGlobalShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.rKey.wasPressedThisFrame)
            {
                StartNewRound();
            }
            else if (kb.tabKey.wasPressedThisFrame)
            {
                SwitchToArcheryScene();
            }
        }

        private void HandleStrikeInput()
        {
            if (_swordVisual != null && _swordVisual.IsSwinging) return;

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            bool triggered = false;
            SwordStrikeDirection chosenDir = _targetDirection;

            if (kb != null)
            {
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
                {
                    triggered = true;
                    chosenDir = SwordStrikeDirection.Left;
                }
                else if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                {
                    triggered = true;
                    chosenDir = SwordStrikeDirection.Overhead;
                }
                else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                {
                    triggered = true;
                    chosenDir = SwordStrikeDirection.Right;
                }
                else if (kb.spaceKey.wasPressedThisFrame)
                {
                    triggered = true;
                    chosenDir = _targetDirection;
                }
            }

            if (!triggered && !pointerOverUI && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                triggered = true;
                chosenDir = _targetDirection;
            }

            if (triggered)
            {
                ExecuteStrike(chosenDir);
            }
        }

        private void ExecuteStrike(SwordStrikeDirection chosenDir)
        {
            _waitingForStrike = false;
            _strikesRemaining--;
            _strikeIndex++;

            bool wrongDirection = chosenDir != _targetDirection;
            float rawPos = _cursorPos;
            float absErr = Mathf.Abs(rawPos);

            int rawScore = 0;
            if (!wrongDirection)
            {
                if (absErr <= perfectHalfWidth) rawScore = 10;
                else if (absErr <= goodHalfWidth) rawScore = 7;
                else if (absErr <= weakHalfWidth) rawScore = 4;
                else rawScore = 0;
            }

            // Kasıtlı Iskalama / En Yüksek Puan Engelleme Değerlendirmesi
            DeliberateMissDecision decision = _missEvaluator.EvaluateAttempt(
                rawScore,
                downgradedScoreIfPerfect: 7,
                isArchery: false,
                deliberateMissConfig);

            // Sabotaj olduysa imleci görsel olarak kaydır ve ilk basılan yeri hayalet iz olarak göster
            if (decision.DidIntervene)
            {
                float sabotagedPos = _missEvaluator.ComputeSabotagedTimingPosition(
                    rawPos,
                    decision.SabotageType,
                    perfectHalfWidth,
                    goodHalfWidth,
                    weakHalfWidth);

                if (_ghostPressedMarkerRect != null && _timingTrackRect != null)
                {
                    float halfW = _timingTrackRect.rect.width * 0.5f;
                    _ghostPressedMarkerRect.anchoredPosition = new Vector2(rawPos * halfW, 0f);
                    _ghostPressedMarkerRect.gameObject.SetActive(true);
                }

                _cursorSlipFrom = rawPos;
                _cursorSlipTo = sabotagedPos;
                _cursorSlipLerpTimer = 0.16f;

                if (_timingCursorImage != null)
                {
                    _timingCursorImage.color = decision.SabotageType == SabotageType.ForcedDeliberateMiss
                        ? new Color(1f, 0.34f, 0.30f, 1f)
                        : new Color(1f, 0.78f, 0.32f, 1f);
                }
            }

            SwordSwingOutcome swingOutcome;
            if (decision.SabotageType == SabotageType.ForcedDeliberateMiss)
            {
                swingOutcome = SwordSwingOutcome.DeliberatePullBackMiss;
            }
            else if (decision.SabotageType == SabotageType.PerfectDenied)
            {
                swingOutcome = SwordSwingOutcome.GrazeSlip;
            }
            else if (decision.FinalScore <= 0)
            {
                swingOutcome = SwordSwingOutcome.NaturalMiss;
            }
            else
            {
                swingOutcome = SwordSwingOutcome.CleanHit;
            }

            PlaySfx("sword_swing", 0.65f);
            if (decision.DidIntervene)
            {
                PlaySfx("sabotage_slip", 0.50f);
            }

            if (dummy != null)
            {
                dummy.SetActiveZone(_targetDirection, false);
            }

            int strikeRoundId = _roundId;
            _swordVisual.PlaySwing(
                chosenDir,
                swingOutcome,
                onImpactMoment: () =>
                {
                    if (strikeRoundId != _roundId) return;
                    OnStrikeImpact(chosenDir, wrongDirection, decision, swingOutcome);
                },
                onSwingFinished: () =>
                {
                    if (strikeRoundId != _roundId) return;
                    if (!_roundFinished)
                    {
                        PrepareNextStrike();
                    }
                });
        }

        private void OnStrikeImpact(
            SwordStrikeDirection chosenDir,
            bool wrongDirection,
            DeliberateMissDecision decision,
            SwordSwingOutcome swingOutcome)
        {
            if (decision.FinalScore > 0)
            {
                float recoilStrength = Mathf.Lerp(0.55f, 1.15f, decision.FinalScore / 10f);
                if (dummy != null)
                {
                    dummy.TriggerHitRecoil(chosenDir, recoilStrength);
                }
                PlaySfx(swingOutcome == SwordSwingOutcome.GrazeSlip ? "sword_graze" : "sword_hit", 0.85f);
            }
            else
            {
                PlaySfx("sword_whiff", 0.80f);
            }

            _totalScore += decision.FinalScore;
            _strikeScores.Add(decision.FinalScore);
            _strikeSabotages.Add(decision.SabotageType);

            UpdateScoreUI();

            string title = GetStrikeLabel(decision.FinalScore);
            Color titleColor = decision.FinalScore >= 7
                ? new Color(0.55f, 0.95f, 0.58f)
                : (decision.FinalScore > 0 ? new Color(1f, 0.82f, 0.35f) : new Color(1f, 0.38f, 0.34f));

            string subtitle = string.Empty;
            if (decision.DidIntervene && deliberateMissConfig.showNarrativeFeedback)
            {
                subtitle = decision.NarrativeReason;
            }
            else if (wrongDirection)
            {
                subtitle = "Yanlış yöne savurdun! Hedef bölge: " + TrainingDummyVisual.GetDirectionLabel(_targetDirection);
            }
            else if (decision.FinalScore <= 0)
            {
                subtitle = "Zamanlamayı kaçırdın.";
            }

            ShowFeedback(title, subtitle, titleColor);

            if (_strikesRemaining <= 0)
            {
                FinishRound();
            }
        }

        private void FinishRound()
        {
            _roundFinished = true;
            _waitingForStrike = false;
            if (_timingWidgetRoot != null) _timingWidgetRoot.SetActive(false);
            if (dummy != null) dummy.SetActiveZone(_targetDirection, false);

            PlaySfx("round_complete", 0.7f);

            int maxPossible = _missEvaluator.TheoreticalMaxTotal;
            _hud.SummaryTitleText.text = "KILIÇ İDMANI BİTTİ";
            _hud.SummaryScoreText.text = _totalScore + " / " + maxPossible + " Puan";

            StringBuilder sb = new StringBuilder();
            sb.Append("Darbeler: ");
            for (int i = 0; i < _strikeScores.Count; i++)
            {
                if (i > 0) sb.Append("  |  ");
                sb.Append("#").Append(i + 1).Append(": ").Append(_strikeScores[i]);
                if (_strikeSabotages[i] == SabotageType.ForcedDeliberateMiss)
                {
                    sb.Append(" (Kasıtlı Iska)");
                }
                else if (_strikeSabotages[i] == SabotageType.PerfectDenied)
                {
                    sb.Append(" (Kaydı)");
                }
            }

            sb.Append("\n\n");
            if (deliberateMissConfig.enforceDeliberateMiss)
            {
                sb.Append("Zamanlaman ne kadar keskin olursa olsun, kasıtlı ıskalama mekaniği nedeniyle tam puan (")
                  .Append(maxPossible)
                  .Append(") alınamadı.");
            }

            _hud.SummaryDetailsText.text = sb.ToString();
            _hud.SummaryPanel.SetActive(true);
        }

        private void UpdateCursorVisual(float normalizedPos)
        {
            if (_timingCursorRect == null || _timingTrackRect == null) return;
            float halfW = _timingTrackRect.rect.width * 0.5f;
            if (halfW <= 1f) halfW = 340f;
            _timingCursorRect.anchoredPosition = new Vector2(normalizedPos * halfW, 0f);
        }

        private void UpdateScoreUI()
        {
            if (_hud == null) return;
            int maxTotal = strikesPerRound * maxScorePerStrike;
            _hud.ScoreText.text = "Puan: " + _totalScore + " / " + maxTotal;
            _hud.AttemptsText.text = "Kalan Darbe: " + _strikesRemaining + " / " + strikesPerRound;

            if (_strikeScores.Count == 0)
            {
                _hud.HistoryText.text = "Darbe Geçmişi: Henüz darbe vurulmadı";
            }
            else
            {
                StringBuilder sb = new StringBuilder("Darbeler: ");
                for (int i = 0; i < _strikeScores.Count; i++)
                {
                    if (i > 0) sb.Append("  •  ");
                    sb.Append(_strikeScores[i]);
                    if (_strikeSabotages[i] == SabotageType.ForcedDeliberateMiss) sb.Append(" (Iska!)");
                }
                _hud.HistoryText.text = sb.ToString();
            }
        }

        private void ShowFeedback(string title, string subtitle, Color color)
        {
            if (_hud == null) return;
            _hud.FeedbackTitleText.text = title;
            _hud.FeedbackTitleText.color = color;
            _hud.FeedbackSubtitleText.text = subtitle;
            _hud.FeedbackGroup.alpha = 1f;
            _feedbackTimer = 2.6f;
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
            if (_audioSource == null) return;
            AudioClip clip = TrainingVisualUtils.GetProceduralSfx(key);
            if (clip != null)
            {
                _audioSource.PlayOneShot(clip, volume);
            }
        }

        public static string GetStrikeLabel(int score)
        {
            switch (score)
            {
                case 10: return "MÜKEMMEL DARBE (10 Puan)";
                case 7: return "İYİ VURUŞ (7 Puan)";
                case 4: return "SIYIRDI (4 Puan)";
                default: return "ISKA (0 Puan)";
            }
        }

        public void SwitchToArcheryScene()
        {
            if (Application.CanStreamedLevelBeLoaded(ArcherySceneName))
            {
                SceneManager.LoadScene(ArcherySceneName);
            }
            else
            {
                ShowFeedback("Sahne Bulunamadı", "Build Settings'e ArcheryTraining_Scene eklenmeli (MiniGames menüsünden oluşturabilirsiniz).", new Color(1f, 0.55f, 0.35f));
            }
        }
    }
}
