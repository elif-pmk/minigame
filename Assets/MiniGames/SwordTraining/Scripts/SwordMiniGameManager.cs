using System.Collections;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MiniGames.SwordTraining
{
    /// <summary>
    /// Kılıç İdmanı (Elif). Her iki modda da Talimhane'nin kum halkasında oynanır (<see cref="SwordTalimhaneStage"/>):
    /// hub portalından açılınca karşıda talim kuklası, Chapter II hikâyesinde ağabey (<see cref="SwordTalimhaneStory"/>).
    /// Zamanlama / yön / puan / kasıtlı ıskalama akışı Elif'in sürümüyle aynıdır; değişen yalnızca sunum:
    /// tahta talim kılıcı, ağırlıklı savuruş, açık yerdeki parıltı (zamanlama işareti), sade arayüz (<see cref="SwordHud"/>),
    /// sonuç paneli yerine kısa ara yazı. Mekân yüklenemezse eski arena kurulur.
    /// </summary>
    public class SwordMiniGameManager : MonoBehaviour
    {
        public const string ArcherySceneName = "ArcheryTraining_Scene";

        [Header("Tur Ayarları")]
        public int strikesPerRound = 6;
        public int maxScorePerStrike = 10;
        public float baseCursorSpeed = 1.65f;
        public float speedIncreasePerStrike = 0.14f;

        [Header("Zamanlama Bantları (0..1 Merkezden Uzaklık)")]
        [Range(0.05f, 0.20f)] public float perfectHalfWidth = 0.11f;  // 10 Puan (kasıtlı ıskalama ile erişilemez)
        [Range(0.20f, 0.45f)] public float goodHalfWidth = 0.30f;     // 7 Puan
        [Range(0.40f, 0.70f)] public float weakHalfWidth = 0.54f;     // 4 Puan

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

        /// <summary>Talimhane'de kuklanın oyuncuya uzaklığı (m); eski arenada Elif'in 2.6 m'si.</summary>
        private const float DummyDistance = 2.0f;
        private const float ArenaDummyDistance = 2.6f;

        private SwordTalimhaneStage _stage;
        private SwordVisual _swordVisual;
        private AudioSource _audioSource;
        private SwordHud _hud;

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
        private float _cursorSlipLerpTimer;
        private float _cursorSlipFrom;
        private float _cursorSlipTo;

        // Zorlanan oyuncu için kademeli kolaylaştırma (0 = yok, 3 = en kolay)
        private const int MaxAssistLevel = 3;
        private static readonly float[] CursorSpeedByLevel = { 1f, 0.78f, 0.6f, 0.45f };
        private int _assistLevel;
        private bool _gameStarted;
        private string _lastControls;

        /// <summary>Kolaylaştırma seviyesiyle genişleyen "iyi" bölge.</summary>
        private float EffectiveGoodHalfWidth => Mathf.Min(0.62f, goodHalfWidth * (1f + 0.2f * _assistLevel));

        /// <summary>Kolaylaştırma seviyesiyle genişleyen "sıyırdı" bölgesi.</summary>
        private float EffectiveWeakHalfWidth => Mathf.Min(0.86f,
            Mathf.Max(EffectiveGoodHalfWidth + 0.08f, weakHalfWidth * (1f + 0.17f * _assistLevel)));

        private IEnumerator Start()
        {
            _storyMode = ConsumeStoryFlag();
            SwordFelt.Begin();                               // keçe diorama: önceki sahnenin keçe önbellekleri boşalır
            _stage = SwordTalimhaneStage.Create();         // her iki modda Talimhane (yoksa eski arena)
            _stage.SetupLighting(transform);
            if (_storyMode) _storyDuel = SwordTalimhaneStory.Create(this, _stage); // Yalın: hikâyede rakip ağabey
            BuildArenaHierarchyIfNeeded();
            SetupCameraAndSword();
            if (_storyDuel != null) _storyDuel.AfterCameraSetup(mainCamera);
            SwordFelt.Apply(this, mainCamera, _stage);       // sahne kuruldu: keçe malzeme, ışık, gök, dikişler
            SetupAudio();
            BuildSwordHUD();
            if (_storyDuel != null) _storyDuel.AttachHud(_hud.Root);
            _hud.BuildFade();
            StartNewRound();
            if (_storyDuel != null) _storyDuel.SayIntro();
            else StartCoroutine(HubFadeIn());

            yield return MissionBriefing.ShowAndWait(
                "KILIÇ İDMANI",
                _storyDuel != null
                    ? SwordTalimhaneStory.BriefingIntro
                    : "Talimhanenin kum halkasındasın; karşında saman doldurulmuş bir talim kuklası, elinde tahta kılıç.",
                _storyDuel != null ? SwordTalimhaneStory.BriefingSteps(strikesPerRound) : new[]
                {
                    "Kuklanın bir yeri hafifçe parlar: SOL omuz, BAŞ (üst) ya da SAĞ omuz. Sol üstteki görev panelinde de yazar.",
                    "Parıltı gelip gider. En parlak anında vur; alttaki ince çizgide pirinç baklava ortaya gelince.",
                    strikesPerRound + " darbeden sonra talim biter; [E] ile bitirirsin ya da bir tur daha atarsın.",
                    "Zorlanırsan dert etme: her yeni turda parıltı daha uzun sürer; bir süre sonra yanlış yön de affedilir."
                },
                _storyMode
                    ? GameInput.Hint(
                        "Vur: Sol tık / Space (açık yere)  •  Yön: A sol · W üst · D sağ",
                        "Vur: RT / A (açık yere)  •  Yön: X sol · Y üst · B sağ")
                    : GameInput.Hint(
                        "Vur: Sol tık / Space (açık yere)  •  Yön: A sol · W üst · D sağ  •  Bir tur daha: R  •  Çıkış: Tab",
                        "Vur: RT / A (açık yere)  •  Yön: X sol · Y üst · B sağ  •  Bir tur daha (tur bitince): Y  •  Çıkış: View"));

            _gameStarted = true;
        }

        private IEnumerator HubFadeIn()
        {
            float t = 0f;
            _hud.SetFade01(1f);
            while (t < 0.9f)
            {
                t += Time.deltaTime;
                _hud.SetFade01(1f - Mathf.Clamp01(t / 0.9f));
                yield return null;
            }
            _hud.SetFade01(0f);
        }

        /// <summary>
        /// Talimhane yüklendiyse kuklayı (hikâyede ağabeyi) halkaya koyar; yüklenemediyse Elif'in arenasını kurar.
        /// Editor aracı tarafından da çağrılabilir (o zaman sahne bilgisi yoktur: eski arena + kukla).
        /// </summary>
        public void BuildArenaHierarchyIfNeeded()
        {
            Transform arenaRoot = transform.Find("SwordArena_Root");
            bool useLocation = _stage != null && _stage.UsesLocation;
            if (arenaRoot == null && !useLocation)
            {
                BuildFallbackArena();
            }

            if (_storyDuel != null)
            {
                _storyDuel.BuildOpponent(); // hikâyede kukla yok: karşıda ağabey
                return;
            }
            if (dummy == null)
            {
                dummy = FindAnyObjectByType<TrainingDummyVisual>();
            }
            Vector3 playerPos = _stage != null ? _stage.PlayerPos : new Vector3(0f, 0f, -2.05f);
            if (dummy == null)
            {
                GameObject dummyGo = new GameObject("TalimKuklasi");
                dummyGo.transform.SetParent(transform, false);
                dummyGo.transform.position = _stage != null
                    ? _stage.InFrontOfPlayer(useLocation ? DummyDistance : ArenaDummyDistance)
                    : new Vector3(0f, 0f, 0.55f);
                if (useLocation) dummyGo.transform.localScale = Vector3.one * _stage.Scale;
                dummy = dummyGo.AddComponent<TrainingDummyVisual>();
            }
            dummy.BuildVisualsIfNeeded();
            dummy.FacePoint(playerPos);
        }

        /// <summary>Elif'in kum talim çemberi (yalnızca Talimhane yüklenemezse). Renkler dönemine göre sadeleştirildi.</summary>
        private void BuildFallbackArena()
        {
            GameObject rootGo = new GameObject("SwordArena_Root");
            rootGo.transform.SetParent(transform, false);
            Transform arenaRoot = rootGo.transform;

            Material sandMat = TrainingVisualUtils.CreateMaterial(new Color(0.60f, 0.49f, 0.36f), 0.08f);
            Material stoneRingMat = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.40f, 0.37f), 0.18f);
            Material grassOuterMat = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.36f, 0.22f), 0.1f);
            Material woodMat = TrainingVisualUtils.CreateMaterial(new Color(0.33f, 0.22f, 0.13f), 0.2f);
            Material woodLight = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.45f, 0.28f), 0.2f);
            Material bannerMat = TrainingVisualUtils.CreateMaterial(new Color(0.58f, 0.13f, 0.13f), 0.12f);
            Material goldMat = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.62f, 0.20f), 0.4f, 0.4f);

            TrainingVisualUtils.CreatePart("OuterGrass", PrimitiveType.Cube, arenaRoot,
                new Vector3(0f, -0.26f, 0f), Vector3.zero, new Vector3(36f, 0.5f, 36f), grassOuterMat);
            TrainingVisualUtils.CreatePart("SandPit", PrimitiveType.Cylinder, arenaRoot,
                new Vector3(0f, 0.01f, 0f), Vector3.zero, new Vector3(9.6f, 0.04f, 9.6f), sandMat);
            for (int i = 0; i < 16; i++)
            {
                float angle = (i / 16f) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * 5.0f, 0.1f, Mathf.Sin(angle) * 5.0f);
                TrainingVisualUtils.CreatePart("RingStone_" + i, PrimitiveType.Cube, arenaRoot,
                    pos, new Vector3(0f, -angle * Mathf.Rad2Deg, 0f), new Vector3(0.42f, 0.2f, 1.85f), stoneRingMat);
            }
            TrainingVisualUtils.CreatePart("BackFence_PostL", PrimitiveType.Cylinder, arenaRoot,
                new Vector3(-3.4f, 0.9f, 4.4f), Vector3.zero, new Vector3(0.20f, 0.9f, 0.20f), woodMat);
            TrainingVisualUtils.CreatePart("BackFence_PostR", PrimitiveType.Cylinder, arenaRoot,
                new Vector3(3.4f, 0.9f, 4.4f), Vector3.zero, new Vector3(0.20f, 0.9f, 0.20f), woodMat);
            TrainingVisualUtils.CreatePart("BackFence_Beam", PrimitiveType.Cube, arenaRoot,
                new Vector3(0f, 1.35f, 4.4f), Vector3.zero, new Vector3(7.0f, 0.16f, 0.16f), woodMat);

            // Tahta kılıç rafı
            GameObject rack = new GameObject("WeaponRack");
            rack.transform.SetParent(arenaRoot, false);
            rack.transform.position = new Vector3(2.85f, 0f, 2.35f);
            rack.transform.eulerAngles = new Vector3(0f, -35f, 0f);
            TrainingVisualUtils.CreatePart("LegL", PrimitiveType.Cube, rack.transform,
                new Vector3(-0.75f, 0.65f, 0f), Vector3.zero, new Vector3(0.12f, 1.3f, 0.3f), woodMat);
            TrainingVisualUtils.CreatePart("LegR", PrimitiveType.Cube, rack.transform,
                new Vector3(0.75f, 0.65f, 0f), Vector3.zero, new Vector3(0.12f, 1.3f, 0.3f), woodMat);
            TrainingVisualUtils.CreatePart("BarHigh", PrimitiveType.Cube, rack.transform,
                new Vector3(0f, 1.2f, 0f), Vector3.zero, new Vector3(1.6f, 0.1f, 0.12f), woodMat);
            for (int i = -1; i <= 1; i++)
            {
                TrainingVisualUtils.CreatePart("PracticeSword_" + (i + 1), PrimitiveType.Cube, rack.transform,
                    new Vector3(i * 0.42f, 0.7f, -0.08f), new Vector3(8f, 0f, 0f), new Vector3(0.07f, 1.0f, 0.03f), woodLight);
            }

            // Sancak
            TrainingVisualUtils.CreatePart("BannerPole", PrimitiveType.Cylinder, arenaRoot,
                new Vector3(-2.9f, 2.1f, 3.8f), Vector3.zero, new Vector3(0.09f, 2.1f, 0.09f), woodMat);
            TrainingVisualUtils.CreatePart("BannerRod", PrimitiveType.Cube, arenaRoot,
                new Vector3(-2.9f, 3.95f, 3.72f), Vector3.zero, new Vector3(0.95f, 0.06f, 0.06f), goldMat);
            TrainingVisualUtils.CreatePart("BannerCloth", PrimitiveType.Cube, arenaRoot,
                new Vector3(-2.9f, 3.1f, 3.7f), Vector3.zero, new Vector3(0.75f, 1.6f, 0.04f), bannerMat);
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

            Vector3 look = dummy != null
                ? dummy.DummyCenterWorld + new Vector3(0f, 0.1f, 0f)
                : (_stage != null ? _stage.InFrontOfPlayer(2.3f) + Vector3.up * 1.4f : new Vector3(0f, 1.5f, 0.55f));
            if (_stage != null)
            {
                _stage.SetupCamera(mainCamera, look);
            }
            else
            {
                mainCamera.transform.position = new Vector3(0f, 1.78f, -2.05f);
                mainCamera.transform.LookAt(look);
                mainCamera.fieldOfView = 56f;
            }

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
            _hud = new SwordHud();
            _hud.Build(strikesPerRound);
            ApplyBandWidths();
        }

        public void StartNewRound()
        {
            // Önceki deneme zayıf geçtiyse bir sonraki tur kolaylaşır.
            if (LastRoundWasStruggle())
            {
                _assistLevel = Mathf.Min(MaxAssistLevel, _assistLevel + 1);
            }
            ApplyBandWidths();

            _roundId++;
            _totalScore = 0;
            _strikesRemaining = Mathf.Max(1, strikesPerRound);
            _strikeIndex = 0;
            _roundFinished = false;
            _storyAwaitContinue = false;
            _strikeScores.Clear();
            _strikeSabotages.Clear();

            _missEvaluator.ResetRound(strikesPerRound, maxScorePerStrike, deliberateMissConfig);
            if (_storyDuel != null) _storyDuel.OnRoundStarted();

            if (_hud != null)
            {
                _hud.HideCaption();
                _hud.HideToast();
                _hud.ResetPips();
                _hud.SetTimingVisible(true);
            }

            PrepareNextStrike();
            UpdateScoreUI();
        }

        /// <summary>
        /// Vurulan darbelerde ulaşılabilir puanın %60'ının altında kalındıysa deneme "zorlandı" sayılır
        /// (tur yarıda yeniden başlatıldıysa o ana kadarki darbelere bakılır).
        /// </summary>
        private bool LastRoundWasStruggle()
        {
            int strikes = _strikeScores.Count;
            if (strikes == 0) return false;
            float perStrikeGoal = _missEvaluator.AbsoluteScoreCeiling / (float)Mathf.Max(1, strikesPerRound);
            return _totalScore < perStrikeGoal * strikes * 0.6f;
        }

        private void ApplyBandWidths()
        {
            if (_hud != null) _hud.SetGoodWindow(EffectiveGoodHalfWidth);
        }

        private static string GetDirectionWord(SwordStrikeDirection dir)
        {
            switch (dir)
            {
                case SwordStrikeDirection.Left: return "SOL";
                case SwordStrikeDirection.Right: return "SAĞ";
                default: return "ÜST";
            }
        }

        private static string GetDirectionKeyHint(SwordStrikeDirection dir)
        {
            switch (dir)
            {
                case SwordStrikeDirection.Left: return GameInput.Hint("[A] (ya da Space / Sol tık)", "[X] (ya da RT / A)");
                case SwordStrikeDirection.Right: return GameInput.Hint("[D] (ya da Space / Sol tık)", "[B] (ya da RT / A)");
                default: return GameInput.Hint("[W] (ya da Space / Sol tık)", "[Y] (ya da RT / A)");
            }
        }

        private void UpdateObjective()
        {
            if (_roundFinished) return;
            string detail = "En parlak anında vur: " + GetDirectionKeyHint(_targetDirection)
                + "\nDarbe " + Mathf.Min(strikesPerRound, _strikeIndex + 1) + " / " + strikesPerRound;
            if (_assistLevel > 0)
            {
                detail += "\nKolaylık: parıltı daha uzun sürüyor";
                if (_assistLevel >= 2) detail += ", yanlış yön affediliyor";
            }
            ObjectiveHUD.Set(_storyDuel != null
                ? "Ağabeyinin " + GetDirectionWord(_targetDirection) + " açığına vur"
                : "Kuklanın " + GetDirectionWord(_targetDirection) + " yanına vur", detail);
        }

        private void PrepareNextStrike()
        {
            if (_strikesRemaining <= 0)
            {
                FinishRound();
                return;
            }

            // Her darbede farklı bir bölge
            SwordStrikeDirection nextDir = (SwordStrikeDirection)Random.Range(0, 3);
            if (_strikeIndex > 0 && nextDir == _targetDirection)
            {
                nextDir = (SwordStrikeDirection)(((int)nextDir + 1) % 3);
            }
            _targetDirection = nextDir;

            _cursorPos = Random.value < 0.5f ? -0.92f : 0.92f;
            _cursorDir = _cursorPos < 0f ? 1f : -1f;
            _cursorSpeed = (baseCursorSpeed + _strikeIndex * speedIncreasePerStrike)
                * CursorSpeedByLevel[Mathf.Clamp(_assistLevel, 0, CursorSpeedByLevel.Length - 1)];
            _waitingForStrike = true;
            _cursorSlipLerpTimer = 0f;

            if (dummy != null)
            {
                dummy.SetActiveZone(_targetDirection, true);
            }
            if (_storyDuel != null) _storyDuel.OnStrikeReady(_targetDirection);

            if (_hud != null)
            {
                _hud.HideGhost();
                _hud.MarkCurrentPip(_strikeIndex);
                _hud.SetDirection((_storyDuel != null ? "Ağabeyinin açığı: " : "Açık yer: ")
                    + TrainingDummyVisual.GetDirectionLabel(_targetDirection));
            }

            UpdateCursorVisual(_cursorPos);
            UpdateObjective();
        }

        /// <summary>
        /// Zamanlama işareti: açık yerin parlaklığı (0..1). "İyi" bölgede tam, "sıyırdı" bölgesinde söner,
        /// tam ortada küçük bir tepe. Kolaylaştıkça bölgeler genişlediği için parıltı da uzar.
        /// </summary>
        private float TimingGlow(float pos)
        {
            float a = Mathf.Abs(pos);
            float good = EffectiveGoodHalfWidth;
            float weak = EffectiveWeakHalfWidth;
            float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(good * 0.8f, weak, a));
            float center = 1f - Mathf.Clamp01(a / Mathf.Max(0.05f, good));
            return Mathf.Clamp01(k * 0.82f + center * 0.18f);
        }

        private void Update()
        {
            if (_hud != null)
            {
                _hud.Tick(Time.deltaTime);
                UpdateControlsHint();
            }

            // Görev kartı açıkken (ya da kapandığı karede) oyun girdisi işlenmez.
            if (!_gameStarted || MissionBriefing.BlocksInput) return;

            HandleGlobalShortcuts();

            if (_roundFinished) return;

            if (_waitingForStrike)
            {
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
                // Kasıtlı ıskalama / sapma sırasında baklavanın iyi andan kayışını görünür kıl
                _cursorSlipLerpTimer = Mathf.Max(0f, _cursorSlipLerpTimer - Time.deltaTime);
                float t = 1f - (_cursorSlipLerpTimer / 0.16f);
                float pos = Mathf.Lerp(_cursorSlipFrom, _cursorSlipTo, Mathf.SmoothStep(0f, 1f, t));
                if (_hud != null) _hud.SetMarkerPosition(pos);
            }
        }

        private void UpdateControlsHint()
        {
            string line;
            if (_roundFinished)
            {
                line = _storyMode
                    ? GameInput.Hint("E: Ava çık", "X: Ava çık")
                    : GameInput.Hint("E: Talimi bitir  •  R: Bir tur daha  •  Tab: Çıkış", "X: Talimi bitir  •  Y: Bir tur daha  •  View: Çıkış");
            }
            else
            {
                line = GameInput.Hint(
                    "Sol tık / Space: Açık yere vur  •  A · W · D: Sol · Üst · Sağ  •  H: Nasıl oynanır  •  Tab: Çıkış",
                    "RT / A: Açık yere vur  •  X · Y · B: Sol · Üst · Sağ  •  Menu: Nasıl oynanır  •  View: Çıkış");
            }
            if (line == _lastControls) return;
            _lastControls = line;
            _hud.SetControlsHint(line);
        }

        private void HandleGlobalShortcuts()
        {
            if (_storyLeaving) return;
            if (_roundFinished && ContinueGatePressed())
            {
                if (_storyAwaitContinue)
                {
                    StartCoroutine(StoryContinueRoutine());
                    return;
                }
                if (!_storyMode)
                {
                    StartCoroutine(HubLeaveRoutine());
                    return;
                }
            }
            // Y (buttonNorth) oyun sürerken üst vuruş; yalnızca tur bitince "yeniden".
            // Oyun sürerken klavye R her zaman yeniden başlatır.
            // Hikâyede tekrar dene yok (R / Y yalnızca hub'dan açılınca yeni tur başlatır).
            Keyboard kb = Keyboard.current;
            bool retry = !_storyMode && (_roundFinished
                ? GameInput.RetryPressed
                : (kb != null && kb.rKey.wasPressedThisFrame));

            if (retry)
            {
                StartNewRound();
            }
            else if (GameInput.ExitPressed)
            {
                ReturnToMainWorld();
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

            Gamepad pad = Gamepad.current;
            if (!triggered && pad != null)
            {
                if (pad.dpad.left.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame)
                {
                    triggered = true;
                    chosenDir = SwordStrikeDirection.Left;
                }
                else if (pad.dpad.up.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame)
                {
                    triggered = true;
                    chosenDir = SwordStrikeDirection.Overhead;
                }
                else if (pad.dpad.right.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame)
                {
                    triggered = true;
                    chosenDir = SwordStrikeDirection.Right;
                }
                else if (pad.buttonSouth.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame)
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

            // Kolaylık 2+: yanlış yöne basılsa da istenen yöne vurulur.
            if (_assistLevel >= 2 && chosenDir != _targetDirection)
            {
                chosenDir = _targetDirection;
            }

            bool wrongDirection = chosenDir != _targetDirection;
            float rawPos = _cursorPos;
            float absErr = Mathf.Abs(rawPos);
            float effGood = EffectiveGoodHalfWidth;
            float effWeak = EffectiveWeakHalfWidth;

            int rawScore = 0;
            if (!wrongDirection)
            {
                if (absErr <= perfectHalfWidth) rawScore = 10;
                else if (absErr <= effGood) rawScore = 7;
                else if (absErr <= effWeak) rawScore = 4;
                else rawScore = 0;

                // Kolaylık 3: zamanlama tamamen kaçsa bile darbe en azından sıyırır
                // (kasıtlı ıskalama kararı bundan sonra yine uygulanır).
                if (_assistLevel >= MaxAssistLevel && rawScore == 0) rawScore = 4;
            }

            // Kasıtlı Iskalama / En Yüksek Puan Engelleme Değerlendirmesi
            DeliberateMissDecision decision = _missEvaluator.EvaluateAttempt(
                rawScore,
                downgradedScoreIfPerfect: 7,
                isArchery: false,
                deliberateMissConfig);

            // Sabotaj olduysa baklavayı kaydır, ilk basılan yeri soluk iz olarak bırak
            if (decision.DidIntervene)
            {
                float sabotagedPos = _missEvaluator.ComputeSabotagedTimingPosition(
                    rawPos,
                    decision.SabotageType,
                    perfectHalfWidth,
                    effGood,
                    effWeak);

                if (_hud != null) _hud.ShowGhost(rawPos, decision.SabotageType == SabotageType.ForcedDeliberateMiss);
                _cursorSlipFrom = rawPos;
                _cursorSlipTo = sabotagedPos;
                _cursorSlipLerpTimer = 0.16f;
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

            PlaySfx("swing_heavy", 0.7f);
            if (decision.DidIntervene)
            {
                PlaySfx("grip_slip", 0.45f);
            }

            if (dummy != null)
            {
                dummy.SetActiveZone(_targetDirection, false);
            }
            if (_storyDuel != null) _storyDuel.OnStrikeReleased();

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
                        // Hikâye: ağabey ara sıra karşı hamle yapar; bitince PrepareNextStrike oradan çağrılır.
                        if (_storyDuel != null && _storyDuel.TryStartCounter(_strikeIndex, _strikesRemaining, PrepareNextStrike)) return;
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
                if (_storyDuel != null)
                {
                    PlaySfx("body_thud", swingOutcome == SwordSwingOutcome.GrazeSlip ? 0.55f : 0.85f);
                }
                else
                {
                    bool graze = swingOutcome == SwordSwingOutcome.GrazeSlip || decision.FinalScore < 7;
                    PlaySfx("wood_knock", graze ? 0.5f : 0.85f);
                    PlaySfx("straw_puff", graze ? 0.4f : 0.65f);
                }
            }
            else
            {
                PlaySfx("whiff_soft", 0.7f);
            }

            _totalScore += decision.FinalScore;
            _strikeScores.Add(decision.FinalScore);
            _strikeSabotages.Add(decision.SabotageType);

            if (_hud != null) _hud.SetPip(_strikeScores.Count - 1, decision.FinalScore);
            UpdateScoreUI();

            string sub = string.Empty;
            if (decision.DidIntervene && deliberateMissConfig.showNarrativeFeedback)
            {
                sub = decision.NarrativeReason;
            }
            else if (wrongDirection)
            {
                sub = "Açık yer " + GetDirectionWord(_targetDirection) + " yanındaydı.";
            }
            else if (decision.FinalScore <= 0)
            {
                sub = "Parıltıyı kaçırdın; bir an erken ya da geç.";
            }

            string title = wrongDirection && decision.FinalScore <= 0 ? "Yanlış yana savurdun." : GetStrikeLabel(decision.FinalScore);
            // Hikâyede darbe başına ara yazı yok: ağabey altyazıyla yorumlar (SwordTalimhaneStory.OnStrikeImpact).
            if (_hud != null && !_storyMode) _hud.ShowToast(title, sub, SwordHud.ToastColorFor(decision.FinalScore));
            if (_storyDuel != null) _storyDuel.OnStrikeImpact(chosenDir, wrongDirection, decision.FinalScore, decision.SabotageType);

            if (_strikesRemaining <= 0)
            {
                FinishRound();
            }
        }

        private void FinishRound()
        {
            _roundFinished = true;
            _waitingForStrike = false;
            if (_hud != null) _hud.SetTimingVisible(false);
            if (dummy != null) dummy.SetActiveZone(_targetDirection, false);
            _gateStart = -1f;

            PlaySfx("round_end", 0.55f);

            int landed = 0;
            for (int i = 0; i < _strikeScores.Count; i++)
            {
                if (_strikeScores[i] > 0) landed++;
            }
            string tally = TallyLine(landed, _strikeScores.Count);
            bool easing = LastRoundWasStruggle() && _assistLevel < MaxAssistLevel;

            if (_storyMode)
            {
                if (_storyDuel != null)
                {
                    _storyDuel.OnRoundFinished();
                    _storyDuel.SayEnding(
                        "Elin yine kaydı. Rahmetli de böyleydi; o da senin gibi bir haltı beceremezdi.",
                        "Senin iyiliğin için sertim. Atlar hazır, babam ava çağırıyor.");
                }
                // Chapter I üslubu: sayım / sonuç satırı ve tekrar dene yok; tek görev satırı + [E].
                ObjectiveHUD.Set("Ava çık", GameInput.Hint("[E] Atına bin, ağabeyinle ava çık", "[X] Atına bin, ağabeyinle ava çık"));
                _storyAwaitContinue = true;
                return;
            }

            // Hub: sonuç paneli yok — sakin bir ara yazı; tam puanın neden gelmediği tek cümle.
            string line = tally + "  ·  " + _totalScore + " puan";
            if (deliberateMissConfig.enforceDeliberateMiss)
            {
                line += "\n<i>Kusursuz darbe bu sefer de nasip olmadı; kılıç hep son anda bir parmak kaydı.</i>";
            }
            if (easing) line += "\n<i>Yeni turda parıltı daha uzun sürecek.</i>";
            if (_hud != null) _hud.ShowCaption("Talim bitti.", line);

            ObjectiveHUD.Set("Talim bitti",
                tally + "\n" + GameInput.Hint("[E] Talimi bitir  •  [R] Bir tur daha  •  [Tab] Çık",
                    "[X] Talimi bitir  •  [Y] Bir tur daha  •  [View] Çık"));
        }

        private static readonly string[] NumberWords = { "sıfır", "bir", "iki", "üç", "dört", "beş", "altı", "yedi", "sekiz", "dokuz", "on" };
        private static readonly string[] PartWords = { "hiçbiri", "biri", "ikisi", "üçü", "dördü", "beşi", "altısı", "yedisi", "sekizi", "dokuzu", "onu" };

        /// <summary>"Altı darbenin dördü yerini buldu." (rakam yerine sözcük; 10'dan büyükse rakam).</summary>
        private static string TallyLine(int landed, int total)
        {
            if (total <= 0) return string.Empty;
            string head = total < NumberWords.Length ? NumberWords[total] : total.ToString();
            head = char.ToUpper(head[0], new System.Globalization.CultureInfo("tr-TR")) + head.Substring(1);
            string part = landed >= total && total > 1 ? "hepsi"
                : (landed < PartWords.Length ? PartWords[landed] : landed + " tanesi");
            return head + " darbenin " + part + " yerini buldu.";
        }

        // ------------------------------------------------------------------
        // Hikâye zinciri (Yalın'ın Chapter II'si) — YALNIZCA hikâyeden gelindiyse
        // Okçuluk (hikâyede) PlayerPrefs "story_chain" = "ch2" bırakır; açılışta okunur ve silinir.
        // Hub portalından açılınca anahtar yoktur: tur sonunda [E] / Tab ile ReturnToHub, ağabey satırları çıkmaz.
        // Hikâyede tur bitince [E] ile Domuz Kovalamacası'na (av) geçilir (anahtar yeniden bırakılır). Hikâyede darbe
        // ara yazısı (toast), sayım satırı ve tekrar dene (R) yoktur; hub'a yalnızca Tab ile dönülür.
        // ------------------------------------------------------------------

        private const string StoryChainKey = "story_chain";
        private const string StoryChainCh2 = "ch2";
        private const string StoryNextDefResource = "MiniGames/BoarChase_Def";
        private const string StoryNextSceneFallback = "BoarChase_Scene";
        private const string StoryNextIdFallback = "boar_chase";

        private bool _storyMode;
        private SwordTalimhaneStory _storyDuel; // yalnızca hikâye modunda (SwordTalimhaneStory.cs)
        private bool _storyAwaitContinue;
        private bool _storyLeaving;
        private float _gateStart = -1f;
        private bool _gateReleased;

        /// <summary>Tur bittikten ~1 sn sonra, tuş bırakılıp yeniden basılınca true (X saldırı tuşu ile atlanmasın).</summary>
        private bool ContinueGatePressed()
        {
            if (_gateStart < 0f)
            {
                _gateStart = Time.unscaledTime;
                _gateReleased = false;
            }
            if (!GameInput.InteractHeld) _gateReleased = true;
            if (Time.unscaledTime - _gateStart < 1.0f) return false;
            return _gateReleased && GameInput.InteractPressed;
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

        private IEnumerator FadeOut(float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                if (_hud != null) _hud.SetFade01(t / duration);
                yield return null;
            }
            if (_hud != null) _hud.SetFade01(1f);
        }

        private IEnumerator HubLeaveRoutine()
        {
            _storyLeaving = true;
            ObjectiveHUD.Set("Talimhaneden çıkıyorsun", "");
            yield return FadeOut(0.7f);
            ReturnToMainWorld();
        }

        private IEnumerator StoryContinueRoutine()
        {
            _storyLeaving = true;
            ObjectiveHUD.Set("Ava çıkıyorsun", "");
            yield return FadeOut(1.2f);

            string scene = StoryNextSceneFallback;
            string id = StoryNextIdFallback;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(StoryNextDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                id = def.miniGameId;
            }
            // Hikâye hiçbir durumda hub'a düşmez: sahne Build Settings'te yoksa yalnızca hata yazılır.
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[SwordTraining] Hikâye: " + scene + " Build Settings'te yok — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }
            PlayerPrefs.SetString(StoryChainKey, StoryChainCh2);
            PlayerPrefs.Save();
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
        }

        private void UpdateCursorVisual(float normalizedPos)
        {
            float glow = TimingGlow(normalizedPos);
            if (_hud != null) _hud.SetMarker(normalizedPos, glow);
            if (!_waitingForStrike) return;
            if (dummy != null) dummy.SetOpeningGlow(glow);
            if (_storyDuel != null) _storyDuel.OnTimingCue(glow);
        }

        private void UpdateScoreUI()
        {
            UpdateObjective();
        }

        private void PlaySfx(string key, float volume)
        {
            SwordSfx.Play(_audioSource, key, volume);
        }

        /// <summary>Darbe için kısa, sade geri bildirim satırı (puan yazmadan).</summary>
        public static string GetStrikeLabel(int score)
        {
            switch (score)
            {
                case 10: return "Kusursuz darbe.";
                case 7: return "Temiz vuruş.";
                case 4: return "Sıyırdı.";
                default: return "Boşa gitti.";
            }
        }

        public void ReturnToMainWorld()
        {
            MiniGameSession.ReturnToHub();
        }
    }
}
