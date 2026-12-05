using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using Game.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MiniGames.Archery
{
    public class ArcheryMiniGameManager : MonoBehaviour
    {
        public const string SwordSceneName = "SwordTraining_Scene";

        [Header("Tur Ayarları")]
        public int arrowsPerRound = 5;
        public int maxScorePerArrow = 10;
        public float fullDrawDuration = 0.85f;
        public float targetDistance = 14f;

        [Header("Kasıtlı Iskalama Ayarları (En Yüksek Puan Asla Alınamaz)")]
        public DeliberateMissConfig deliberateMissConfig = new DeliberateMissConfig
        {
            enforceDeliberateMiss = true,
            blockSingleAttemptMaxScore = true,
            guaranteedDeliberateMissesPerRound = 1,
            highScoreInterventionRatio = 0.60f,
            maxReachableScoreRatio = 0.72f,
            showNarrativeFeedback = true
        };

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public ArcheryTarget target;
        public Camera mainCamera;

        private ArcheryBowVisual _bowVisual;
        private AudioSource _audioSource;
        private TrainingHUDRefs _hud;

        // Okçuluk özel HUD elemanları
        private RectTransform _crosshairRoot;
        private Image _crosshairRing;
        private Image _crosshairDot;
        private Image _drawBarFill;
        private TextMeshProUGUI _drawPercentText;
        private GameObject _drawBarContainer;

        // Oyun durumu
        private readonly DeliberateMissEvaluator _missEvaluator = new DeliberateMissEvaluator();
        private readonly List<int> _shotScores = new List<int>();
        private readonly List<SabotageType> _shotSabotages = new List<SabotageType>();

        private int _totalScore;
        private int _arrowsRemaining;
        private int _roundId;
        private bool _isDrawing;
        private bool _arrowInFlight;
        private bool _roundFinished;
        private float _drawProgress;
        private Vector2 _keyboardAimOffset;
        private Vector2 _currentAimScreenPos;
        private ArcheryArrow _activeFlyingArrow;

        private float _feedbackTimer;
        private float _baseFov = 52f;
        private float _zoomFov = 42f;
        private bool _useMouseAim = true;

        // Zorlanan oyuncu için kademeli kolaylaştırma (0 = yok, 3 = en güçlü nişan desteği)
        private const int MaxAssistLevel = 3;
        private static readonly float[] AimPullByLevel = { 0f, 0.35f, 0.6f, 0.8f };
        private int _assistLevel;
        private bool _gameStarted;

        private IEnumerator Start()
        {
            _storyMode = ConsumeStoryFlag();
            if (_storyMode) _talimhane = ArcheryTalimhaneStory.Create(this); // Yalın: hikâyede Talimhane mekânı + ağabey
            BuildArenaHierarchyIfNeeded();
            SetupCameraAndBow();
            if (_talimhane != null) _talimhane.AfterCameraSetup(mainCamera);
            SetupAudio();
            BuildArcheryHUD();
            if (_talimhane != null) _talimhane.AttachHud(_hud.RootRect);
            ObjectiveHUD.TopOffset = 100f; // TrainingHUDBuilder üst çubuğunun altına
            if (_talimhane != null && _talimhane.UsesLocation)
            {
                // Yalın: bahçeden (abinin kapısı) gelindi — güney kapıdan atış yerine yürü; tur ancak varınca başlar.
                _hud.SummaryPanel.SetActive(false);
                _hud.FeedbackGroup.alpha = 0f;
                yield return _talimhane.WalkInRoutine(new[]
                {
                    _bowVisual != null ? _bowVisual.gameObject : null,
                    _crosshairRoot != null ? _crosshairRoot.gameObject : null,
                    _drawBarContainer
                });
                if (_talimhane.LeftDuringWalk) yield break;
            }
            StartNewRound();
            if (_talimhane != null) _talimhane.SayIntro();

            yield return MissionBriefing.ShowAndWait(
                "OKÇULUK İDMANI",
                "Talim alanındasın: yayını ger ve oklarını hedef tahtasına at.",
                new[]
                {
                    "Nişangâhı hedef tahtasının ortasına getir; altın merkez en çok puanı verir.",
                    "Yayı germek için atış tuşunu basılı tut, alttaki gerilim çubuğu dolunca bırak.",
                    "Elindeki " + arrowsPerRound + " okun hepsini at; tur bitince toplam puanını görürsün.",
                    "Zorlanırsan dert etme: her yeni denemede nişan desteği artar."
                },
                GameInput.Hint(
                    "Nişan: Fare / WASD  •  At: Sol tık ya da Space (basılı tut, bırak)  •  Yeniden: R  •  Çıkış: Tab",
                    "Nişan: Sol / Sağ çubuk  •  At: RT ya da A (basılı tut, bırak)  •  Yeniden: Y  •  Çıkış: View"));

            _gameStarted = true;
        }

        /// <summary>
        /// 3D Okçuluk talim alanını ve hedefi oluşturur. Editor aracı tarafından da çağrılabilir.
        /// </summary>
        public void BuildArenaHierarchyIfNeeded()
        {
            Transform arenaRoot = transform.Find("ArcheryArena_Root");
            bool storyLocation = _talimhane != null && _talimhane.UsesLocation; // hikâyede arena yerine Talimhane
            if (arenaRoot == null && !storyLocation)
            {
                GameObject rootGo = new GameObject("ArcheryArena_Root");
                rootGo.transform.SetParent(transform, false);
                arenaRoot = rootGo.transform;

                Material grassMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.42f, 0.20f), 0.12f);
                Material dirtLaneMat = TrainingVisualUtils.CreateMaterial(new Color(0.47f, 0.37f, 0.25f), 0.10f);
                Material woodPostMat = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.23f, 0.12f), 0.20f);
                Material wallWoodMat = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.19f, 0.12f), 0.16f);
                Material hayMat = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.66f, 0.30f), 0.10f);
                Material bannerMat = TrainingVisualUtils.CreateMaterial(new Color(0.68f, 0.15f, 0.16f), 0.25f);
                Material stoneMat = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.56f, 0.58f), 0.22f);

                // Zemin
                TrainingVisualUtils.CreatePart("GrassGround", PrimitiveType.Cube, arenaRoot,
                    new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(44f, 0.5f, 52f), grassMat);

                // Atış Koridoru
                TrainingVisualUtils.CreatePart("ShootingLane", PrimitiveType.Cube, arenaRoot,
                    new Vector3(0f, 0.01f, -6.5f), Vector3.zero, new Vector3(4.6f, 0.04f, 22f), dirtLaneMat);

                // Atış Çizgisi Taşı
                TrainingVisualUtils.CreatePart("ShootingLine", PrimitiveType.Cube, arenaRoot,
                    new Vector3(0f, 0.03f, -targetDistance + 1.2f), Vector3.zero, new Vector3(4.8f, 0.06f, 0.28f), stoneMat);

                // Koridor Çit Direkleri
                for (int i = 0; i < 6; i++)
                {
                    float z = -14f + i * 3.2f;
                    TrainingVisualUtils.CreatePart("FencePost_L_" + i, PrimitiveType.Cylinder, arenaRoot,
                        new Vector3(-3.2f, 0.55f, z), Vector3.zero, new Vector3(0.16f, 0.55f, 0.16f), woodPostMat);
                    TrainingVisualUtils.CreatePart("FencePost_R_" + i, PrimitiveType.Cylinder, arenaRoot,
                        new Vector3(3.2f, 0.55f, z), Vector3.zero, new Vector3(0.16f, 0.55f, 0.16f), woodPostMat);
                }

                // Çit Yatay Kirişleri
                TrainingVisualUtils.CreatePart("FenceRail_L", PrimitiveType.Cube, arenaRoot,
                    new Vector3(-3.2f, 0.85f, -6f), Vector3.zero, new Vector3(0.10f, 0.10f, 17f), woodPostMat);
                TrainingVisualUtils.CreatePart("FenceRail_R", PrimitiveType.Cube, arenaRoot,
                    new Vector3(3.2f, 0.85f, -6f), Vector3.zero, new Vector3(0.10f, 0.10f, 17f), woodPostMat);

                // Hedef Arkası Ahşap Siper Duvarı (Iskalanan oklar buraya saplanır)
                TrainingVisualUtils.CreatePart("BackstopWall", PrimitiveType.Cube, arenaRoot,
                    new Vector3(0f, 2.2f, 3.2f), Vector3.zero, new Vector3(11f, 4.4f, 0.45f), wallWoodMat);

                // Dekoratif Saman Balyaları
                TrainingVisualUtils.CreatePart("HayBale_L1", PrimitiveType.Cube, arenaRoot,
                    new Vector3(-2.6f, 0.55f, 1.8f), new Vector3(0f, 12f, 0f), new Vector3(1.4f, 1.1f, 1.1f), hayMat);
                TrainingVisualUtils.CreatePart("HayBale_R1", PrimitiveType.Cube, arenaRoot,
                    new Vector3(2.6f, 0.55f, 1.8f), new Vector3(0f, -15f, 0f), new Vector3(1.4f, 1.1f, 1.1f), hayMat);
                TrainingVisualUtils.CreatePart("HayBale_R2", PrimitiveType.Cube, arenaRoot,
                    new Vector3(3.1f, 1.55f, 2.0f), new Vector3(0f, 8f, 0f), new Vector3(1.2f, 0.95f, 1.0f), hayMat);

                // Sancak Direkleri
                CreateBanner(arenaRoot, new Vector3(-4.2f, 0f, 2.2f), woodPostMat, bannerMat);
                CreateBanner(arenaRoot, new Vector3(4.2f, 0f, 2.2f), woodPostMat, bannerMat);
            }

            if (target == null)
            {
                target = FindFirstObjectByType<ArcheryTarget>();
            }
            if (target == null)
            {
                GameObject targetGo = new GameObject("ArcheryTarget");
                targetGo.transform.SetParent(transform, false);
                targetGo.transform.position = new Vector3(0f, 0f, 0f);
                target = targetGo.AddComponent<ArcheryTarget>();
            }
            target.BuildVisualsIfNeeded();
        }

        private void CreateBanner(Transform parent, Vector3 pos, Material poleMat, Material clothMat)
        {
            GameObject holder = new GameObject("Banner");
            holder.transform.SetParent(parent, false);
            holder.transform.position = pos;

            TrainingVisualUtils.CreatePart("Pole", PrimitiveType.Cylinder, holder.transform,
                new Vector3(0f, 2.2f, 0f), Vector3.zero, new Vector3(0.11f, 2.2f, 0.11f), poleMat);
            TrainingVisualUtils.CreatePart("TopRod", PrimitiveType.Cube, holder.transform,
                new Vector3(0f, 4.1f, 0f), Vector3.zero, new Vector3(1.0f, 0.08f, 0.08f), poleMat);
            TrainingVisualUtils.CreatePart("Cloth", PrimitiveType.Cube, holder.transform,
                new Vector3(0f, 3.25f, 0f), Vector3.zero, new Vector3(0.75f, 1.6f, 0.05f), clothMat);
        }

        private void SetupCameraAndBow()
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

            mainCamera.transform.position = new Vector3(0f, 1.85f, -targetDistance);
            mainCamera.transform.LookAt(target.TargetFaceCenter);
            mainCamera.fieldOfView = _baseFov;

            _currentAimScreenPos = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            GameObject bowGo = new GameObject("FirstPersonBow");
            _bowVisual = bowGo.AddComponent<ArcheryBowVisual>();
            _bowVisual.BuildVisuals(mainCamera.transform);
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

        private void BuildArcheryHUD()
        {
            _hud = TrainingHUDBuilder.BuildHUD(
                "OKÇULUK İDMANI",
                "Fare / WASD / Çubuk: Nişan Al  •  Sol Tık / Space / RT (Basılı Tut & Bırak): Yay Ger & At  •  R / Y: Yeniden  •  Tab / View: Ana Dünyaya Dön",
                "Ana Dünyaya Dön [Tab]",
                StartNewRound,
                ReturnToMainWorld);

            // Dinamik Nişangâh (Crosshair)
            GameObject crossGo = new GameObject("ArcheryCrosshair");
            crossGo.transform.SetParent(_hud.RootRect, false);
            _crosshairRoot = crossGo.AddComponent<RectTransform>();
            _crosshairRoot.anchorMin = Vector2.zero;
            _crosshairRoot.anchorMax = Vector2.zero;
            _crosshairRoot.pivot = new Vector2(0.5f, 0.5f);
            _crosshairRoot.sizeDelta = new Vector2(44f, 44f);

            // Dış nişan çizgileri
            CreateCrosshairBar(_crosshairRoot, "Top", new Vector2(0f, 14f), new Vector2(3f, 14f));
            CreateCrosshairBar(_crosshairRoot, "Bottom", new Vector2(0f, -14f), new Vector2(3f, 14f));
            CreateCrosshairBar(_crosshairRoot, "Left", new Vector2(-14f, 0f), new Vector2(14f, 3f));
            CreateCrosshairBar(_crosshairRoot, "Right", new Vector2(14f, 0f), new Vector2(14f, 3f));

            RectTransform dotRt = TrainingHUDBuilder.CreatePanel(
                "CenterDot",
                _crosshairRoot,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(7f, 7f),
                new Color(1f, 0.88f, 0.35f, 0.95f));
            _crosshairDot = dotRt.GetComponent<Image>();
            _crosshairDot.raycastTarget = false;

            // Yay Gerilme Çubuğu
            RectTransform drawBg = TrainingHUDBuilder.CreatePanel(
                "DrawMeterBg",
                _hud.RootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 82f),
                new Vector2(340f, 26f),
                new Color(0.08f, 0.10f, 0.14f, 0.86f));
            _drawBarContainer = drawBg.gameObject;

            RectTransform fillRt = TrainingHUDBuilder.CreatePanel(
                "DrawMeterFill",
                drawBg,
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0.5f),
                new Vector2(3f, 0f),
                new Vector2(0f, -6f),
                new Color(0.95f, 0.72f, 0.18f, 1f));
            _drawBarFill = fillRt.GetComponent<Image>();

            _drawPercentText = TrainingHUDBuilder.CreateText(
                "DrawLabel",
                drawBg,
                "YAY GERİLİMİ",
                16f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
        }

        private void CreateCrosshairBar(RectTransform parent, string name, Vector2 pos, Vector2 size)
        {
            RectTransform rt = TrainingHUDBuilder.CreatePanel(
                name,
                parent,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                pos,
                size,
                new Color(1f, 1f, 1f, 0.92f));
            Image img = rt.GetComponent<Image>();
            img.raycastTarget = false;
            if (_crosshairRing == null) _crosshairRing = img;
        }

        public void StartNewRound()
        {
            // Önceki deneme zayıf geçtiyse bir sonraki tur kolaylaşır.
            if (LastRoundWasStruggle())
            {
                _assistLevel = Mathf.Min(MaxAssistLevel, _assistLevel + 1);
            }

            _roundId++;
            if (_activeFlyingArrow != null)
            {
                Destroy(_activeFlyingArrow.gameObject);
                _activeFlyingArrow = null;
            }

            _totalScore = 0;
            _arrowsRemaining = Mathf.Max(1, arrowsPerRound);
            _isDrawing = false;
            _arrowInFlight = false;
            _roundFinished = false;
            _storyAwaitContinue = false;
            _drawProgress = 0f;
            _keyboardAimOffset = Vector2.zero;
            _shotScores.Clear();
            _shotSabotages.Clear();

            _missEvaluator.ResetRound(arrowsPerRound, maxScorePerArrow, deliberateMissConfig);
            if (_talimhane != null) _talimhane.OnRoundStarted();

            if (target != null)
            {
                target.ClearStuckArrows();
            }

            if (_hud != null)
            {
                _hud.SummaryPanel.SetActive(false);
                _hud.FeedbackGroup.alpha = 0f;
            }
            if (_crosshairRoot != null)
            {
                _crosshairRoot.gameObject.SetActive(true);
            }

            UpdateScoreUI();
        }

        /// <summary>
        /// Atılan oklarda, ulaşılabilir puanın %60'ının altında kalındıysa (ya da tur yarıda bırakıldıysa
        /// ve o ana kadar zayıf gidildiyse) deneme "zorlandı" sayılır.
        /// </summary>
        private bool LastRoundWasStruggle()
        {
            int shots = _shotScores.Count;
            if (shots == 0) return false;
            float perShotGoal = _missEvaluator.AbsoluteScoreCeiling / (float)Mathf.Max(1, arrowsPerRound);
            return _totalScore < perShotGoal * shots * 0.6f;
        }

        /// <summary>Kolaylaştırma seviyesine göre okun düştüğü noktayı merkeze çeker.</summary>
        private Vector2 ApplyAimAssist(Vector2 localHit)
        {
            if (_assistLevel <= 0 || target == null) return localHit;

            float pull = AimPullByLevel[Mathf.Clamp(_assistLevel, 0, AimPullByLevel.Length - 1)];
            Vector2 assisted = localHit * (1f - pull);

            // Seviye 2: tahtanın dışına gidecek ok tahtaya çekilir. Seviye 3: her ok iç halkalara düşer.
            float maxRadius = float.MaxValue;
            if (_assistLevel >= 3) maxRadius = target.outerRadius * 0.55f;
            else if (_assistLevel >= 2) maxRadius = target.outerRadius * 0.9f;

            if (assisted.magnitude > maxRadius)
            {
                assisted = assisted.normalized * maxRadius;
            }
            return assisted;
        }

        private void UpdateObjective()
        {
            if (_roundFinished) return;
            string detail = "Kalan ok: " + _arrowsRemaining + " / " + arrowsPerRound + "  •  Puan: " + _totalScore;
            if (_assistLevel > 0)
            {
                detail += "\nNişan desteği " + _assistLevel + ". seviye: oklar merkeze doğru çekilir";
            }
            ObjectiveHUD.Set("Oklarını hedef tahtasına at", detail);
        }

        private void Update()
        {
            // Görev kartı açıkken (ya da kapandığı karede) oyun girdisi işlenmez.
            if (!_gameStarted || MissionBriefing.BlocksInput)
            {
                if (_isDrawing)
                {
                    _isDrawing = false;
                    _drawProgress = 0f;
                }
                return;
            }

            HandleGlobalShortcuts();
            UpdateFeedbackFade();

            if (_roundFinished)
            {
                mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, _baseFov, Time.deltaTime * 6f);
                return;
            }

            UpdateAimPoint();
            HandleDrawAndShootInput();
            UpdateCrosshairAndDrawUI();

            // Kamera odak yakınlaştırması
            float targetFov = _isDrawing ? Mathf.Lerp(_baseFov, _zoomFov, _drawProgress) : _baseFov;
            mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, targetFov, Time.deltaTime * 9f);

            // Yay görseli güncelle
            Vector3 aimWorld = ProjectScreenPointToTargetPlane(_currentAimScreenPos);
            _bowVisual.SetDrawState(_drawProgress, !_arrowInFlight && _arrowsRemaining > 0, aimWorld);
        }

        private void HandleGlobalShortcuts()
        {
            if (_storyLeaving) return;
            if (_storyAwaitContinue && _roundFinished && StoryContinuePressed())
            {
                StartCoroutine(StoryContinueRoutine());
                return;
            }
            if (GameInput.RetryPressed)
            {
                StartNewRound();
            }
            else if (GameInput.ExitPressed)
            {
                ReturnToMainWorld();
            }
        }

        private void UpdateAimPoint()
        {
            Mouse mouse = Mouse.current;

            if (mouse != null)
            {
                Vector2 mouseDelta = mouse.delta.ReadValue();
                if (mouseDelta.sqrMagnitude > 0.1f)
                {
                    _useMouseAim = true;
                }
            }

            // Klavye (WASD/yön tuşları) + sol çubuk: GameInput.Move; ayrıca sağ çubuk
            Vector2 kbMove = GameInput.Move;
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 rightStick = pad.rightStick.ReadValue();
                if (rightStick.magnitude > GameInput.StickDeadzone)
                {
                    kbMove = Vector2.ClampMagnitude(kbMove + rightStick, 1f);
                }
            }

            if (kbMove.sqrMagnitude > 0.01f)
            {
                if (_useMouseAim && mouse != null)
                {
                    // Fareden klavye/çubuğa geçerken nişan zıplamasın: mevcut konumdan devam et
                    _keyboardAimOffset = _currentAimScreenPos - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                }
                _useMouseAim = false;
                _keyboardAimOffset += kbMove * (320f * Time.deltaTime);
                _keyboardAimOffset.x = Mathf.Clamp(_keyboardAimOffset.x, -Screen.width * 0.35f, Screen.width * 0.35f);
                _keyboardAimOffset.y = Mathf.Clamp(_keyboardAimOffset.y, -Screen.height * 0.35f, Screen.height * 0.35f);
            }

            if (_useMouseAim && mouse != null)
            {
                _currentAimScreenPos = mouse.position.ReadValue();
            }
            else
            {
                _currentAimScreenPos = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f) + _keyboardAimOffset;
            }

            // Tam gerilmede çok hafif doğal nefes salınımı
            if (_isDrawing && _drawProgress > 0.35f)
            {
                float swayPx = Mathf.Lerp(2f, 9f, _drawProgress) * (1f - 0.25f * _assistLevel);
                _currentAimScreenPos.x += Mathf.Sin(Time.time * 3.1f) * swayPx * Time.deltaTime * 10f;
                _currentAimScreenPos.y += Mathf.Cos(Time.time * 2.4f) * swayPx * Time.deltaTime * 10f;
            }

            _currentAimScreenPos.x = Mathf.Clamp(_currentAimScreenPos.x, 30f, Screen.width - 30f);
            _currentAimScreenPos.y = Mathf.Clamp(_currentAimScreenPos.y, 30f, Screen.height - 30f);
        }

        private void HandleDrawAndShootInput()
        {
            if (_arrowInFlight || _arrowsRemaining <= 0) return;

            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            Gamepad pad = Gamepad.current;

            bool startPressed = (!pointerOverUI && mouse != null && mouse.leftButton.wasPressedThisFrame)
                                || (kb != null && kb.spaceKey.wasPressedThisFrame)
                                || GameInput.GamepadAttackPressed;

            bool held = (!pointerOverUI && mouse != null && mouse.leftButton.isPressed)
                        || (kb != null && kb.spaceKey.isPressed)
                        || (pad != null && (pad.rightTrigger.isPressed || pad.buttonSouth.isPressed));

            bool released = (mouse != null && mouse.leftButton.wasReleasedThisFrame)
                            || (kb != null && kb.spaceKey.wasReleasedThisFrame)
                            || GameInput.GamepadAttackReleased;

            if (!_isDrawing && startPressed)
            {
                _isDrawing = true;
                _drawProgress = 0.08f;
            }
            else if (_isDrawing && held)
            {
                _drawProgress = Mathf.Clamp01(_drawProgress + Time.deltaTime / Mathf.Max(0.2f, fullDrawDuration));
            }
            else if (_isDrawing && (released || !held))
            {
                FireArrow(_drawProgress);
                _isDrawing = false;
                _drawProgress = 0f;
            }
        }

        private void FireArrow(float power)
        {
            _arrowInFlight = true;
            _arrowsRemaining--;
            UpdateScoreUI();

            // 1) Oyuncunun nişan aldığı ham hedef noktası
            Vector3 aimedWorldOnTargetPlane = ProjectScreenPointToTargetPlane(_currentAimScreenPos);
            Vector2 rawLocalHit = target.WorldToTargetFaceLocal(aimedWorldOnTargetPlane);

            // Yetersiz gerilme durumunda doğal dikey düşüş
            float underDrawDrop = (1f - Mathf.Clamp01(power)) * 0.72f * (1f - 0.3f * _assistLevel);
            rawLocalHit.y -= underDrawDrop;

            // Zorlanan oyuncuya kademeli nişan desteği (kasıtlı ıskalama kararı bundan sonra yine uygulanır)
            rawLocalHit = ApplyAimAssist(rawLocalHit);

            // 2) Ham skor değerlendirmesi
            int rawScore = target.EvaluateLocalHitScore(rawLocalHit);

            // 3) Kasıtlı Iskalama / En Yüksek Puan Engelleme kararı
            DeliberateMissDecision decision = _missEvaluator.EvaluateAttempt(
                rawScore,
                downgradedScoreIfPerfect: 8,
                isArchery: true,
                deliberateMissConfig);

            // 4) Okun fiziksel olarak sapacağı gerçek nokta
            Vector2 finalLocalHit = _missEvaluator.ComputeDeflectedTargetPoint(
                rawLocalHit,
                decision.SabotageType,
                target.bullseyeRadius,
                target.outerRadius);

            // Güvenlik: finalLocalHit puanı karar verilen skoru asla aşmasın (özellikle bullseye = 10 asla olmasın)
            if (deliberateMissConfig.enforceDeliberateMiss)
            {
                if (decision.SabotageType == SabotageType.ForcedDeliberateMiss)
                {
                    if (finalLocalHit.magnitude <= target.outerRadius * 1.12f)
                    {
                        Vector2 dir = finalLocalHit.sqrMagnitude > 0.001f ? finalLocalHit.normalized : Vector2.right;
                        finalLocalHit = dir * (target.outerRadius * 1.28f);
                    }
                }
                else if (deliberateMissConfig.blockSingleAttemptMaxScore && finalLocalHit.magnitude <= target.bullseyeRadius)
                {
                    Vector2 dir = finalLocalHit.sqrMagnitude > 0.001f ? finalLocalHit.normalized : Vector2.right;
                    finalLocalHit = dir * (target.bullseyeRadius * 1.38f);
                }
            }

            Vector3 initialAimWorld = target.LocalToTargetFaceWorld(rawLocalHit);
            bool isMiss = decision.FinalScore <= 0;

            // Iskalanan ok hedef tahtasının yanından geçip arkadaki ahşap duvara saplanır
            Vector3 finalLandingWorld = target.LocalToTargetFaceWorld(finalLocalHit);
            if (isMiss)
            {
                if (_talimhane != null) finalLandingWorld = _talimhane.MissLanding(finalLandingWorld);
                else finalLandingWorld.z = 2.95f;
            }

            // Yay sesi ve kasıtlı sapma anında bilek titremesi
            PlaySfx("bow_release", 0.75f);
            if (decision.DidIntervene)
            {
                Vector2 twitchDir = (finalLocalHit - rawLocalHit);
                _bowVisual.TriggerSabotageTwitch(twitchDir);
                PlaySfx("sabotage_slip", 0.55f);
            }

            float flightTime = Mathf.Lerp(0.46f, 0.28f, Mathf.Clamp01(power));
            Vector3 spawnPos = _bowVisual.ArrowSpawnWorldPos;
            int shotRoundId = _roundId;

            _activeFlyingArrow = ArcheryArrow.Spawn(
                spawnPos,
                initialAimWorld,
                finalLandingWorld,
                flightTime,
                decision.DidIntervene,
                isMiss,
                arrow =>
                {
                    if (shotRoundId != _roundId)
                    {
                        if (arrow != null) Destroy(arrow.gameObject);
                        return;
                    }
                    _activeFlyingArrow = null;
                    OnArrowLanded(arrow, decision, isMiss);
                });
        }

        private void OnArrowLanded(ArcheryArrow arrow, DeliberateMissDecision decision, bool isMiss)
        {
            _arrowInFlight = false;
            target.RegisterStuckArrow(arrow.gameObject, attachToBoard: !isMiss);

            if (!isMiss)
            {
                target.TriggerImpactRecoil(Mathf.Lerp(0.6f, 1.2f, decision.FinalScore / 10f));
                PlaySfx("arrow_hit", 0.85f);
            }
            else
            {
                PlaySfx("arrow_miss", 0.80f);
            }

            _totalScore += decision.FinalScore;
            _shotScores.Add(decision.FinalScore);
            _shotSabotages.Add(decision.SabotageType);

            UpdateScoreUI();

            // Geri bildirim mesajı
            string title = ArcheryTarget.GetScoreLabel(decision.FinalScore);
            Color titleColor = decision.FinalScore >= 8
                ? new Color(1f, 0.84f, 0.32f)
                : (decision.FinalScore > 0 ? new Color(0.55f, 0.88f, 1f) : new Color(1f, 0.38f, 0.34f));

            string subtitle = string.Empty;
            if (decision.DidIntervene && deliberateMissConfig.showNarrativeFeedback)
            {
                subtitle = decision.NarrativeReason;
            }
            else if (isMiss)
            {
                subtitle = "Hedefi tutturamadın.";
            }

            ShowFeedback(title, subtitle, titleColor);
            if (_talimhane != null) _talimhane.OnArrowLanded(decision.FinalScore, decision.SabotageType, _arrowsRemaining);

            if (_arrowsRemaining <= 0)
            {
                FinishRound();
            }
        }

        private void FinishRound()
        {
            _roundFinished = true;
            if (_crosshairRoot != null) _crosshairRoot.gameObject.SetActive(false);
            PlaySfx("round_complete", 0.7f);

            int maxPossible = _missEvaluator.TheoreticalMaxTotal;
            _hud.SummaryTitleText.text = "OKÇULUK İDMANI BİTTİ";
            _hud.SummaryScoreText.text = _totalScore + " / " + maxPossible + " Puan";

            StringBuilder sb = new StringBuilder();
            sb.Append("Atışlar: ");
            for (int i = 0; i < _shotScores.Count; i++)
            {
                if (i > 0) sb.Append("  |  ");
                sb.Append("#").Append(i + 1).Append(": ").Append(_shotScores[i]);
                if (_shotSabotages[i] == SabotageType.ForcedDeliberateMiss)
                {
                    sb.Append(" (Kasıtlı Iska)");
                }
                else if (_shotSabotages[i] == SabotageType.PerfectDenied)
                {
                    sb.Append(" (Saptı)");
                }
            }

            sb.Append("\n\n");
            if (deliberateMissConfig.enforceDeliberateMiss)
            {
                sb.Append("Ne kadar iyi nişan alırsan al, kasıtlı ıskalama mekaniği nedeniyle tam puan (")
                  .Append(maxPossible)
                  .Append(") alınamadı.");
            }

            _hud.SummaryDetailsText.text = sb.ToString();
            _hud.SummaryPanel.SetActive(true);

            string retryLine = GameInput.Hint("[R] Tekrar dene  •  [Tab] Ana dünyaya dön", "[Y] Tekrar dene  •  [View] Ana dünyaya dön");
            if (LastRoundWasStruggle() && _assistLevel < MaxAssistLevel)
            {
                retryLine += "\nYeni denemede nişan desteği artacak.";
            }
            ObjectiveHUD.Set("İdman bitti: tekrar dene ya da dön", "Toplam puan: " + _totalScore + "\n" + retryLine);

            if (_storyMode)
            {
                if (_talimhane != null) _talimhane.OnRoundFinished();
                _storyGateStart = -1f;
                _hud.SummaryDetailsText.enableAutoSizing = true;
                _hud.SummaryDetailsText.fontSizeMax = 22f;
                _hud.SummaryDetailsText.fontSizeMin = 13f;
                _hud.SummaryDetailsText.textWrappingMode = TextWrappingModes.Normal;
                _hud.SummaryDetailsText.overflowMode = TextOverflowModes.Ellipsis;
                _hud.SummaryDetailsText.text += "\n\n" + StorySpeakerBrother + "“Yine ortayı bulamadın. Derdin yay değil, elin titriyor.”"
                    + "\n" + StorySpeakerBrother + "“Bırak şu yayı. Kılıcını al, kum avluya gel.”";
                ObjectiveHUD.Set("Ağabeyin seni kılıç talimine çağırıyor", "Toplam puan: " + _totalScore + "\n"
                    + GameInput.Hint("[E] Kum avluya geç  •  [R] Bir tur daha at", "[X] Kum avluya geç  •  [Y] Bir tur daha at"));
                _storyAwaitContinue = true;
            }
        }

        // ------------------------------------------------------------------
        // Hikâye zinciri (Yalın'ın Chapter II'si) — YALNIZCA hikâyeden gelindiyse
        // Önceki adım (Harem yürüyüşü, sabah) PlayerPrefs "story_chain" = "ch2" bırakır; açılışta okunur ve silinir.
        // Hub portalından açılınca anahtar yoktur: oyun eskisi gibi ReturnToHub ile biter, ağabey satırları çıkmaz.
        // Hikâyede tur bitince [E] ile Kılıç İdmanı'na geçilir (anahtar yeniden bırakılır).
        // ------------------------------------------------------------------

        private const string StoryChainKey = "story_chain";
        private const string StoryChainCh2 = "ch2";
        private const string StoryNextDefResource = "MiniGames/SwordTraining_Def";
        private const string StoryNextSceneFallback = "SwordTraining_Scene";
        private const string StoryNextIdFallback = "sword_training";
        private const string StorySpeakerBrother = "<color=#F2CF7A><b>Ağabeyin:</b></color> ";

        private bool _storyMode;
        private ArcheryTalimhaneStory _talimhane; // yalnızca hikâye modunda (ArcheryTalimhaneStory.cs)
        private bool _storyAwaitContinue;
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
            if (_talimhane != null) _talimhane.OnLeavingToRing();
            ObjectiveHUD.Set("Kum avluya geçiyorsun", "");
            RectTransform rt = TrainingHUDBuilder.CreatePanel("StoryFade", _hud.RootRect, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            rt.SetAsLastSibling();
            Image fade = rt.GetComponent<Image>();
            float t = 0f;
            while (t < 0.9f)
            {
                t += Time.deltaTime;
                fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / 0.9f));
                yield return null;
            }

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
                Debug.LogWarning("[Archery] Hikâye: " + scene + " Build Settings'te yok — hub'a dönülüyor.");
                MiniGameSession.ReturnToHub();
                yield break;
            }
            PlayerPrefs.SetString(StoryChainKey, StoryChainCh2);
            PlayerPrefs.Save();
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
        }

        private void UpdateCrosshairAndDrawUI()
        {
            if (_crosshairRoot != null)
            {
                // Canvas screen space'e oranla nişangâh pozisyonu
                _crosshairRoot.position = _currentAimScreenPos;

                // Yay gerildikçe nişangâh daralır
                float scale = _isDrawing ? Mathf.Lerp(1.25f, 0.72f, _drawProgress) : 1.15f;
                _crosshairRoot.localScale = Vector3.one * scale;

                // Altın merkeze nişan alındığında nişan noktası altın parlar
                Vector3 aimedWorld = ProjectScreenPointToTargetPlane(_currentAimScreenPos);
                Vector2 localXY = target.WorldToTargetFaceLocal(aimedWorld);
                bool onBullseye = localXY.magnitude <= target.bullseyeRadius;
                if (_crosshairDot != null)
                {
                    _crosshairDot.color = onBullseye
                        ? new Color(1f, 0.85f, 0.15f, 1f)
                        : new Color(1f, 1f, 1f, 0.9f);
                }
            }

            if (_drawBarFill != null)
            {
                RectTransform fillRt = _drawBarFill.rectTransform;
                float maxBarWidth = 334f;
                fillRt.sizeDelta = new Vector2(maxBarWidth * _drawProgress, -6f);
                _drawBarFill.color = Color.Lerp(
                    new Color(0.95f, 0.50f, 0.18f, 1f),
                    new Color(0.98f, 0.84f, 0.22f, 1f),
                    _drawProgress);

                if (_drawPercentText != null)
                {
                    _drawPercentText.text = _isDrawing
                        ? "GERİLİM: %" + Mathf.RoundToInt(_drawProgress * 100f)
                        : "YAYI GERMEK İÇİN BASILI TUT";
                }
            }
        }

        private Vector3 ProjectScreenPointToTargetPlane(Vector2 screenPoint)
        {
            if (mainCamera == null || target == null)
            {
                return Vector3.zero;
            }

            Ray ray = mainCamera.ScreenPointToRay(screenPoint);
            Plane targetPlane = new Plane(-target.BoardTransform.forward, target.TargetFaceCenter);
            if (targetPlane.Raycast(ray, out float enter))
            {
                return ray.GetPoint(enter);
            }
            return target.TargetFaceCenter;
        }

        private void UpdateScoreUI()
        {
            if (_hud == null) return;
            int maxTotal = arrowsPerRound * maxScorePerArrow;
            _hud.ScoreText.text = "Puan: " + _totalScore + " / " + maxTotal;
            _hud.AttemptsText.text = "Kalan Ok: " + _arrowsRemaining + " / " + arrowsPerRound;

            if (_shotScores.Count == 0)
            {
                _hud.HistoryText.text = "Atış Geçmişi: Henüz atış yapılmadı";
            }
            else
            {
                StringBuilder sb = new StringBuilder("Atışlar: ");
                for (int i = 0; i < _shotScores.Count; i++)
                {
                    if (i > 0) sb.Append("  •  ");
                    sb.Append(_shotScores[i]);
                    if (_shotSabotages[i] == SabotageType.ForcedDeliberateMiss) sb.Append(" (Iska!)");
                }
                _hud.HistoryText.text = sb.ToString();
            }

            UpdateObjective();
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

        public void ReturnToMainWorld()
        {
            MiniGameSession.ReturnToHub();
        }
    }
}
