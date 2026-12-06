using System.Collections;
using System.Collections.Generic;
using TMPro;
using Game.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MiniGames.Archery
{
    /// <summary>
    /// Okçuluk İdmanı (Talimhane). Hem hub'dan hem hikâyeden (Chapter II) açılır; ikisinde de Talimhane mekânı kullanılır
    /// (yüklenemezse Elif'in eski arenası). Arayüz sessizdir: puan sayısı ve sonuç paneli yok; sol üstte görev, nişan için
    /// ince halka (gerildikçe kapanan çember), sağ altta sadaktaki oklar, atıştan sonra kısa bir söz. Tur bitince oyun
    /// akar: hub'da oklar toplanır ve yeni sıra kendiliğinden başlar; hikâyede ağabey konuşur, [E] ile kum avluya geçilir.
    /// Kasıtlı ıskalama (en yüksek puan asla alınamaz) ve zorlanınca artan nişan desteği aynen duruyor.
    /// </summary>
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

        // Sessiz arayüz
        private RectTransform _hudRoot;
        private RectTransform _crosshairRoot;
        private Image _crosshairRing;
        private Image _crosshairDot;
        private Image _drawRing;
        private GameObject _quiverRoot;
        private readonly List<CanvasGroup> _quiverIcons = new List<CanvasGroup>();
        private RectTransform _toastRect;
        private CanvasGroup _toastGroup;
        private TextMeshProUGUI _toastText;
        private float _toastTimer;
        private float _toastDuration = 1f;
        private TextMeshProUGUI _controlsText;
        private Image _focusVignette;
        private Image _fadeImage;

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

        private float _baseFov = 52f;
        private float _zoomFov = 46f;
        private bool _useMouseAim = true;

        // Hub: tur bitince oklar toplanır ve yeni sıra kendiliğinden başlar
        private const float HubNextRoundDelay = 4.5f;
        private float _autoNextRoundTimer = -1f;

        // Kamera: gerilirken hafif öne eğilme ve nefes, bırakınca küçük sarsıntı ve yerine oturma
        private bool _camBaseSet;
        private Vector3 _camBasePos;
        private Quaternion _camBaseRot = Quaternion.identity;
        private float _camLean;
        private float _camKick;

        // Zorlanan oyuncu için kademeli kolaylaştırma (0 = yok, 3 = en güçlü nişan desteği)
        private const int MaxAssistLevel = 3;
        private static readonly float[] AimPullByLevel = { 0f, 0.35f, 0.6f, 0.8f };
        private int _assistLevel;
        private bool _gameStarted;

        private static readonly Color HudCream = new Color(0.98f, 0.94f, 0.84f, 1f);
        private static readonly Color HudPanel = new Color(0.06f, 0.04f, 0.02f, 0.5f);

        private IEnumerator Start()
        {
            _storyMode = ConsumeStoryFlag();
            ArcheryFelt.Begin();   // keçe diorama: önceki sahnenin keçe önbellekleri boşalır
            // Talimhane sunumu her iki modda da: hub'da yalnızca mekân + ışık; hikâyede ayrıca ağabey (ArcheryTalimhaneStory.cs).
            _talimhane = ArcheryTalimhaneStory.Create(this, _storyMode);
            if (!_storyMode && !_talimhane.UsesLocation)
            {
                Destroy(_talimhane);   // hub + mekân yüklenemedi: Elif'in arenası
                _talimhane = null;
            }
            BuildArenaHierarchyIfNeeded();
            SetupCameraAndBow();
            if (_talimhane != null) _talimhane.AfterCameraSetup(mainCamera);
            ArcheryFelt.Apply(this, mainCamera, _talimhane);   // sahne kuruldu: keçe malzeme, ışık, gök, dikişler
            SetupAudio();
            BuildArcheryHUD();
            if (_talimhane != null) _talimhane.AttachHud(_hudRoot);
            if (_storyMode && _talimhane != null && _talimhane.UsesLocation)
            {
                // Yalın: bahçeden (abinin kapısı) gelindi — güney kapıdan atış yerine yürü; tur ancak varınca başlar.
                yield return _talimhane.WalkInRoutine(new[]
                {
                    _bowVisual != null ? _bowVisual.gameObject : null,
                    _crosshairRoot != null ? _crosshairRoot.gameObject : null,
                    _quiverRoot,
                    _controlsText != null ? _controlsText.transform.parent.gameObject : null
                });
                if (_talimhane.LeftDuringWalk) yield break;
            }
            StartNewRound();
            CaptureCameraBase();
            if (_talimhane != null) _talimhane.SayIntro();

            yield return MissionBriefing.ShowAndWait(
                "OKÇULUK — TALİMHANE",
                "Atış çizgisindesin. Karşında saman denk, ortasında kara nokta. Yayını ger, nefesini tut, bırak.",
                new[]
                {
                    "Nişanı saman dengin ortasındaki kara noktaya getir; ortaya ne kadar yakın, o kadar iyi.",
                    "Atış tuşunu basılı tut: kirişi başparmağınla çekersin. Nişan halkası kapanınca yay tam gerilmiştir; bırak.",
                    "Az gerersen ok düşer. Sadağındaki " + arrowsPerRound + " okun hepsini at; sağ altta kalan okları görürsün.",
                    "Zorlanırsan dert etme: her yeni sırada nefesin oturur, oklar ortaya daha yakın gider."
                },
                _storyMode
                    ? GameInput.Hint(
                        "Nişan: Fare / WASD  •  At: Sol tık ya da Space (basılı tut, bırak)",
                        "Nişan: Sol / Sağ çubuk  •  At: RT ya da A (basılı tut, bırak)")
                    : GameInput.Hint(
                        "Nişan: Fare / WASD  •  At: Sol tık ya da Space (basılı tut, bırak)  •  Yeni sıra: R  •  Çıkış: Tab",
                        "Nişan: Sol / Sağ çubuk  •  At: RT ya da A (basılı tut, bırak)  •  Yeni sıra: Y  •  Çıkış: View"));

            _gameStarted = true;
        }

        /// <summary>
        /// 3D Okçuluk talim alanını ve hedefi oluşturur. Editor aracı tarafından da çağrılabilir.
        /// Talimhane mekânı yüklendiyse (hub ya da hikâye) arena kurulmaz; yalnızca hedef hazırlanır.
        /// </summary>
        public void BuildArenaHierarchyIfNeeded()
        {
            Transform arenaRoot = transform.Find("ArcheryArena_Root");
            bool usesLocation = _talimhane != null && _talimhane.UsesLocation;
            if (arenaRoot == null && !usesLocation)
            {
                GameObject rootGo = new GameObject("ArcheryArena_Root");
                rootGo.transform.SetParent(transform, false);
                arenaRoot = rootGo.transform;

                Material grassMat = TrainingVisualUtils.CreateMaterial(new Color(0.33f, 0.40f, 0.22f), 0.08f);
                Material dirtLaneMat = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.45f, 0.32f), 0.06f);
                Material woodPostMat = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.25f, 0.16f), 0.12f);
                Material wallWoodMat = TrainingVisualUtils.CreateMaterial(new Color(0.40f, 0.30f, 0.20f), 0.1f);
                Material hayMat = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.66f, 0.40f), 0.06f);
                Material bannerMat = TrainingVisualUtils.CreateMaterial(new Color(0.52f, 0.13f, 0.10f), 0.2f);
                Material stoneMat = TrainingVisualUtils.CreateMaterial(new Color(0.66f, 0.62f, 0.55f), 0.15f);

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
                target = FindAnyObjectByType<ArcheryTarget>();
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
            mainCamera.nearClipPlane = 0.03f;   // eller ve kiriş yüze yakın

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

        // ------------------------------------------------------------------
        // Sessiz arayüz
        // ------------------------------------------------------------------
        private void BuildArcheryHUD()
        {
            TrainingHUDBuilder.EnsureEventSystem();

            GameObject canvasGo = new GameObject("Archery_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            _hudRoot = canvasGo.GetComponent<RectTransform>();

            // Gerilirken kenarlar hafifçe kararır (odak)
            Sprite vignette = MakeVignetteSprite();
            RectTransform vig = TrainingHUDBuilder.CreatePanel("FocusVignette", _hudRoot, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.white);
            _focusVignette = vig.GetComponent<Image>();
            _focusVignette.sprite = vignette;
            _focusVignette.raycastTarget = false;
            _focusVignette.color = new Color(1f, 1f, 1f, 0f);

            // Nişan: ince halka + küçük nokta; dışta gerildikçe dolan çember
            Sprite ringThin = MakeRingSprite(128, 0.86f, 0.95f);
            Sprite ringDraw = MakeRingSprite(128, 0.90f, 1.0f);
            Sprite disc = MakeRingSprite(32, 0f, 1f);

            GameObject crossGo = new GameObject("ArcheryCrosshair");
            crossGo.transform.SetParent(_hudRoot, false);
            _crosshairRoot = crossGo.AddComponent<RectTransform>();
            _crosshairRoot.anchorMin = Vector2.zero;
            _crosshairRoot.anchorMax = Vector2.zero;
            _crosshairRoot.pivot = new Vector2(0.5f, 0.5f);
            _crosshairRoot.sizeDelta = new Vector2(60f, 60f);

            _crosshairRing = MakeImage("Ring", _crosshairRoot, ringThin, new Vector2(38f, 38f), new Color(HudCream.r, HudCream.g, HudCream.b, 0.42f));
            _drawRing = MakeImage("DrawRing", _crosshairRoot, ringDraw, new Vector2(56f, 56f), new Color(0.96f, 0.84f, 0.58f, 0.7f));
            _drawRing.type = Image.Type.Filled;
            _drawRing.fillMethod = Image.FillMethod.Radial360;
            _drawRing.fillOrigin = (int)Image.Origin360.Top;
            _drawRing.fillClockwise = true;
            _drawRing.fillAmount = 0f;
            _crosshairDot = MakeImage("Dot", _crosshairRoot, disc, new Vector2(5f, 5f), new Color(HudCream.r, HudCream.g, HudCream.b, 0.75f));

            // Sadak: sağ altta kalan oklar (sayı yok)
            GameObject quiver = new GameObject("Quiver");
            quiver.transform.SetParent(_hudRoot, false);
            RectTransform qrt = quiver.AddComponent<RectTransform>();
            qrt.anchorMin = qrt.anchorMax = new Vector2(1f, 0f);
            qrt.pivot = new Vector2(1f, 0f);
            qrt.anchoredPosition = new Vector2(-48f, 76f);
            qrt.sizeDelta = new Vector2(24f * Mathf.Max(1, arrowsPerRound), 86f);
            _quiverRoot = quiver;
            int n = Mathf.Max(1, arrowsPerRound);
            for (int i = 0; i < n; i++)
            {
                _quiverIcons.Add(MakeArrowIcon(qrt, new Vector2(-12f - (n - 1 - i) * 22f, 43f), disc));
            }

            // Kısa söz (atıştan sonra bir an)
            RectTransform toast = TrainingHUDBuilder.CreatePanel("Toast", _hudRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(760f, 52f), HudPanel);
            toast.GetComponent<Image>().raycastTarget = false;
            _toastRect = toast;
            _toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;
            _toastText = TrainingHUDBuilder.CreateText("ToastText", toast, string.Empty, 27f, FontStyles.Italic,
                new Color(1f, 0.88f, 0.62f, 1f), TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, 0f));
            TrainingVisualUtils.EnsureTurkishFontSupport(_toastText);
            _toastText.enableAutoSizing = true;
            _toastText.fontSizeMin = 16f;
            _toastText.fontSizeMax = 27f;

            // Tuş ipucu şeridi (alt orta)
            RectTransform controls = TrainingHUDBuilder.CreatePanel("ControlsHintBar", _hudRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1320f, 40f), new Color(0.06f, 0.04f, 0.02f, 0.42f));
            controls.GetComponent<Image>().raycastTarget = false;
            _controlsText = TrainingHUDBuilder.CreateText("ControlsHint", controls, string.Empty, 18f, FontStyles.Normal,
                new Color(1f, 0.97f, 0.9f, 0.8f), TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            TrainingVisualUtils.EnsureTurkishFontSupport(_controlsText);
            RefreshControlsHint();

            // Kararma (en üstte)
            RectTransform fade = TrainingHUDBuilder.CreatePanel("Fade", _hudRoot, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;
        }

        private static Image MakeImage(string name, RectTransform parent, Sprite sprite, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Sadaktaki tek ok simgesi: ince gövde, üstte temren, altta iki tüy.</summary>
        private static CanvasGroup MakeArrowIcon(RectTransform parent, Vector2 pos, Sprite disc)
        {
            GameObject go = new GameObject("ArrowIcon");
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(16f, 80f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -8f);
            CanvasGroup cg = go.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            Color shaft = new Color(0.93f, 0.86f, 0.72f, 0.95f);
            Color feather = new Color(0.86f, 0.80f, 0.70f, 0.9f);
            Color head = new Color(0.62f, 0.58f, 0.52f, 0.95f);
            Image s = MakeImage("Shaft", rt, null, new Vector2(2.5f, 62f), shaft);
            s.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            Image h = MakeImage("Head", rt, null, new Vector2(6.5f, 6.5f), head);
            h.rectTransform.anchoredPosition = new Vector2(0f, 32f);
            h.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image f1 = MakeImage("FeatherL", rt, null, new Vector2(3f, 15f), feather);
            f1.rectTransform.anchoredPosition = new Vector2(-3.5f, -25f);
            f1.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -22f);
            Image f2 = MakeImage("FeatherR", rt, null, new Vector2(3f, 15f), feather);
            f2.rectTransform.anchoredPosition = new Vector2(3.5f, -25f);
            f2.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 22f);
            return cg;
        }

        /// <summary>Yumuşak kenarlı halka ya da disk (inner = 0) sprite'ı.</summary>
        private static Sprite MakeRingSprite(int size, float inner, float outer)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[size * size];
            float aa = 1.5f / size * 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01((outer - d) / aa);
                    if (inner > 0f) a *= Mathf.Clamp01((d - inner) / aa);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite MakeVignetteSprite()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.4f, d));
                    px[y * size + x] = new Color32(18, 12, 8, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private void RefreshControlsHint()
        {
            if (_controlsText == null) return;
            string text;
            if (_storyMode && _storyAwaitContinue)
            {
                // Hikâye (Chapter I üslubu): tekrar dene seçeneği yok, yalnızca [E].
                text = GameInput.Hint("[E] Kum avluya geç", "[X] Kum avluya geç");
            }
            else if (_storyMode)
            {
                text = GameInput.Hint(
                    "Nişan: Fare / WASD  •  Yayı ger: Sol tık ya da Space (basılı tut, bırak)",
                    "Nişan: Sol / Sağ çubuk  •  Yayı ger: RT ya da A (basılı tut, bırak)");
            }
            else
            {
                text = GameInput.Hint(
                    "Nişan: Fare / WASD  •  Yayı ger: Sol tık ya da Space (basılı tut, bırak)  •  Yeni sıra: R  •  Çıkış: Tab",
                    "Nişan: Sol / Sağ çubuk  •  Yayı ger: RT ya da A (basılı tut, bırak)  •  Yeni sıra: Y  •  Çıkış: View");
            }
            if (_controlsText.text != text) _controlsText.text = text;
        }

        private void ShowToast(string text, float seconds)
        {
            // Hikâyede kutulu ara yazı / sonuç satırı yok: atışları ağabey altyazıyla yorumlar (ArcheryTalimhaneStory).
            if (_storyMode) return;
            if (_toastText == null || string.IsNullOrEmpty(text)) return;
            _toastText.text = text;
            _toastGroup.alpha = 1f;
            _toastTimer = seconds;
            _toastDuration = Mathf.Max(0.1f, seconds);
        }

        private void UpdateToast()
        {
            if (_toastGroup == null || _toastTimer <= 0f) return;
            _toastTimer -= Time.deltaTime;
            float k = 1f - Mathf.Clamp01(_toastTimer / _toastDuration);
            _toastGroup.alpha = Mathf.Clamp01(_toastTimer / Mathf.Min(0.6f, _toastDuration)) * Mathf.Clamp01(k * 8f);
            _toastRect.anchoredPosition = new Vector2(0f, 250f + k * 14f);
        }

        // ------------------------------------------------------------------
        // Tur akışı
        // ------------------------------------------------------------------
        public void StartNewRound()
        {
            // Önceki deneme zayıf geçtiyse bir sonraki tur kolaylaşır.
            if (LastRoundWasStruggle())
            {
                _assistLevel = Mathf.Min(MaxAssistLevel, _assistLevel + 1);
            }
            bool gathered = _roundId > 0;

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
            _autoNextRoundTimer = -1f;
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

            if (_crosshairRoot != null)
            {
                _crosshairRoot.gameObject.SetActive(true);
            }
            if (gathered && !_storyMode)
            {
                ShowToast(_assistLevel > 0 ? "Oklar toplandı. Nefesin oturdu; bu sıra daha rahat." : "Oklar toplandı. Yeni sıra.", 2.4f);
            }

            UpdateScoreUI();
            RefreshControlsHint();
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
            string detail = _arrowsRemaining > 0
                ? "Sadağında " + NumberWord(_arrowsRemaining) + " ok var."
                : "Sadağın boş.";
            if (_assistLevel > 0)
            {
                detail += "\nNefesin oturdu: oklar ortaya daha yakın gidiyor.";
            }
            ObjectiveHUD.Set("Oklarını saman dengin ortasına at", detail);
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
                if (_gameStarted) Cursor.visible = true;
                return;
            }

            HandleGlobalShortcuts();
            UpdateToast();
            RefreshControlsHint();
            UpdateCameraSettle();

            if (_roundFinished)
            {
                Cursor.visible = true;
                mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, _baseFov, Time.deltaTime * 6f);
                if (_bowVisual != null) _bowVisual.SetDrawState(0f, false, Vector3.zero);
                if (_focusVignette != null) _focusVignette.color = new Color(1f, 1f, 1f, Mathf.MoveTowards(_focusVignette.color.a, 0f, Time.deltaTime));

                // Hub: oklar toplanır, yeni sıra kendiliğinden başlar (sonuç menüsü yok).
                if (!_storyMode && _autoNextRoundTimer > 0f && !_storyLeaving)
                {
                    _autoNextRoundTimer -= Time.deltaTime;
                    if (_autoNextRoundTimer <= 0f) StartNewRound();
                }
                return;
            }

            Cursor.visible = false;   // nişan halkası imlecin yerini alır
            UpdateAimPoint();
            HandleDrawAndShootInput();
            UpdateCrosshairAndDrawUI();

            // Kamera odak yakınlaştırması
            float targetFov = _isDrawing ? Mathf.Lerp(_baseFov, _zoomFov, _drawProgress) : _baseFov;
            mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, targetFov, Time.deltaTime * 6f);

            // Yay görseli güncelle
            Vector3 aimWorld = ProjectScreenPointToTargetPlane(_currentAimScreenPos);
            _bowVisual.SetDrawState(_drawProgress, !_arrowInFlight && _arrowsRemaining > 0, aimWorld);
        }

        private void CaptureCameraBase()
        {
            if (mainCamera == null) return;
            _camBasePos = mainCamera.transform.position;
            _camBaseRot = mainCamera.transform.rotation;
            _camBaseSet = true;
        }

        /// <summary>Gerilirken kamera biraz öne eğilir ve nefes alır; bırakınca küçük bir sıçrama yapıp yerine oturur.</summary>
        private void UpdateCameraSettle()
        {
            if (!_camBaseSet || _storyLeaving || mainCamera == null) return;
            float dt = Time.deltaTime;
            float lean = _isDrawing ? _drawProgress : 0f;
            _camLean = Mathf.Lerp(_camLean, lean, 1f - Mathf.Exp(-dt * 5f));
            _camKick = Mathf.MoveTowards(_camKick, 0f, dt * 2.4f);
            float kickShape = _camKick * _camKick;              // hızlı başlar, yumuşak oturur
            float breathe = Mathf.Sin(Time.time * 1.25f) * 0.12f * (1f - _camLean * 0.6f);

            Quaternion offset = Quaternion.Euler(-0.9f * kickShape + breathe, 0.25f * kickShape, -0.5f * _camLean);
            mainCamera.transform.rotation = _camBaseRot * offset;
            mainCamera.transform.position = _camBasePos + (_camBaseRot * Vector3.forward) * (0.04f * _camLean)
                                            + Vector3.down * (0.012f * kickShape);
        }

        private void HandleGlobalShortcuts()
        {
            if (_storyLeaving) return;
            if (_storyAwaitContinue && _roundFinished && StoryContinuePressed())
            {
                StartCoroutine(StoryContinueRoutine());
                return;
            }
            // Hikâyede tekrar dene yok (R / Y yalnızca hub'dan açılınca yeni sıra başlatır).
            if (!_storyMode && GameInput.RetryPressed)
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
                PlayArcherySfx("creak", 0.35f);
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

            // Iskalanan ok dengin yanından geçip arkada toprağa (arenada ahşap sipere) saplanır
            Vector3 finalLandingWorld = target.LocalToTargetFaceWorld(finalLocalHit);
            if (isMiss)
            {
                if (_talimhane != null) finalLandingWorld = _talimhane.MissLanding(finalLandingWorld);
                else finalLandingWorld.z = 2.95f;
            }

            // Kiriş sesi, yay elde öne düşer, kamera küçük bir sıçrayışla oturur; kasıtlı sapmada bilek titremesi
            PlayArcherySfx("release", 0.8f);
            _bowVisual.TriggerRelease();
            _camKick = 1f;
            if (decision.DidIntervene)
            {
                Vector2 twitchDir = (finalLocalHit - rawLocalHit);
                _bowVisual.TriggerSabotageTwitch(twitchDir);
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
            if (_activeFlyingArrow != null) ArcheryFelt.FeltifyLate(_activeFlyingArrow.transform);   // keçe ok
        }

        private void OnArrowLanded(ArcheryArrow arrow, DeliberateMissDecision decision, bool isMiss)
        {
            _arrowInFlight = false;
            target.RegisterStuckArrow(arrow.gameObject, attachToBoard: !isMiss);

            Vector3 face = arrow.transform.position - arrow.transform.forward * 0.13f;
            if (!isMiss)
            {
                // Samana tok saplanma: denk geri itilir, saman tozu kalkar
                target.TriggerImpactRecoil(Mathf.Lerp(0.6f, 1.1f, decision.FinalScore / 10f));
                PlayArcherySfx("straw", 0.9f);
                ArcheryDebrisPuff.Spawn(face, -target.BoardTransform.forward, ArcheryTarget.StrawColor, 10, 2.2f);
            }
            else
            {
                PlayArcherySfx("flutter", 0.35f);
                PlayArcherySfx("ground", 0.7f);
                bool usesLocation = _talimhane != null && _talimhane.UsesLocation;
                Vector3 hit = arrow.transform.position - arrow.transform.forward * 0.24f;
                Color dust = usesLocation ? new Color(0.56f, 0.46f, 0.34f) : new Color(0.45f, 0.33f, 0.22f);
                ArcheryDebrisPuff.Spawn(hit, Vector3.up - arrow.transform.forward * 0.5f, dust, 8, 1.6f);
            }

            _totalScore += decision.FinalScore;
            _shotScores.Add(decision.FinalScore);
            _shotSabotages.Add(decision.SabotageType);

            UpdateScoreUI();

            // Kısa söz: sayı yok. Hikâyede ağabey yorum yaptığından yalnızca tek kelimelik durum.
            string line = ArcheryTarget.GetQuietHitLine(decision.FinalScore);
            if (!_storyMode && decision.DidIntervene && deliberateMissConfig.showNarrativeFeedback)
            {
                line = decision.SabotageType == SabotageType.PerfectDenied
                    ? "Kıl payı… ok ortadan kaydı."
                    : "Bırakırken bileğin kaydı; ok dengi bulmadı.";
            }
            else if (!_storyMode && isMiss)
            {
                line = "Iska — ok toprağa saplandı.";
            }
            if (_arrowsRemaining > 0) ShowToast(line, 1.9f);

            if (_talimhane != null) _talimhane.OnArrowLanded(decision.FinalScore, decision.SabotageType, _arrowsRemaining);

            if (_arrowsRemaining <= 0)
            {
                FinishRound();
            }
        }

        private void FinishRound()
        {
            _roundFinished = true;
            _isDrawing = false;
            if (_crosshairRoot != null) _crosshairRoot.gameObject.SetActive(false);

            int shots = _shotScores.Count;
            int onTarget = 0;
            for (int i = 0; i < shots; i++)
            {
                if (_shotScores[i] > 0) onTarget++;
            }
            ShowToast(RoundSummaryLine(shots, onTarget), 3.4f);

            if (_storyMode)
            {
                // Hikâye: ağabey iki sözünü söyler; tek görev satırı + [E] kum avluya (tekrar dene yok).
                if (_talimhane != null) _talimhane.OnRoundFinished();
                _storyGateStart = -1f;
                ObjectiveHUD.Set("Ağabeyinin peşinden kum avluya geç",
                    GameInput.Hint("[E] Kum avluya geç", "[X] Kum avluya geç"));
                _storyAwaitContinue = true;
                RefreshControlsHint();
                return;
            }

            // Hub: menü yok; oklar toplanır ve yeni sıra kendiliğinden başlar.
            string detail = GameInput.Hint("[R] Hemen yeni sıra  •  [Tab] Talimhaneden çık", "[Y] Hemen yeni sıra  •  [View] Talimhaneden çık");
            if (LastRoundWasStruggle() && _assistLevel < MaxAssistLevel)
            {
                detail = "Bir sonraki sırada nefesin daha rahat oturacak.\n" + detail;
            }
            ObjectiveHUD.Set("Oklar toplanıyor", detail);
            _autoNextRoundTimer = HubNextRoundDelay;
        }

        private static readonly string[] Cardinal = { "sıfır", "bir", "iki", "üç", "dört", "beş", "altı", "yedi", "sekiz", "dokuz", "on" };
        private static readonly string[] Possessive = { "hiçbiri", "biri", "ikisi", "üçü", "dördü", "beşi", "altısı", "yedisi", "sekizi", "dokuzu", "onu" };

        private static string NumberWord(int n)
        {
            return n >= 0 && n < Cardinal.Length ? Cardinal[n] : n.ToString();
        }

        private static string RoundSummaryLine(int shots, int onTarget)
        {
            if (shots <= 0) return string.Empty;
            if (onTarget <= 0) return "Bu sırada hiçbir ok dengi bulmadı.";
            string total = NumberWord(shots);
            total = total.Length > 0 ? char.ToUpper(total[0], new System.Globalization.CultureInfo("tr-TR")) + total.Substring(1) : total;
            if (onTarget >= shots) return total + " okun hepsi hedefte.";
            string part = onTarget < Possessive.Length ? Possessive[onTarget] : onTarget.ToString();
            return total + " oktan " + part + " hedefte.";
        }

        // ------------------------------------------------------------------
        // Hikâye zinciri (Yalın'ın Chapter II'si) — YALNIZCA hikâyeden gelindiyse
        // Önceki adım (Harem yürüyüşü, sabah) PlayerPrefs "story_chain" = "ch2" bırakır; açılışta okunur ve silinir.
        // Hub portalından açılınca anahtar yoktur: oyun ReturnToHub ile biter, ağabey satırları çıkmaz.
        // Hikâyede tur bitince [E] ile Kılıç İdmanı'na geçilir (anahtar yeniden bırakılır). Hikâyede kutulu ara yazı
        // (toast), sonuç satırı ve tekrar dene (R) yoktur; hub'a yalnızca Tab ile dönülür.
        // ------------------------------------------------------------------

        private const string StoryChainKey = "story_chain";
        private const string StoryChainCh2 = "ch2";
        private const string StoryNextDefResource = "MiniGames/SwordTraining_Def";
        private const string StoryNextSceneFallback = "SwordTraining_Scene";
        private const string StoryNextIdFallback = "sword_training";

        private bool _storyMode;
        private ArcheryTalimhaneStory _talimhane; // Talimhane sunumu (ArcheryTalimhaneStory.cs); hikâyede ayrıca ağabey
        private bool _storyAwaitContinue;
        private bool _storyLeaving;
        private float _storyGateStart = -1f;
        private bool _storyGateReleased;

        /// <summary>Tur bittikten ~1 sn sonra, tuş bırakılıp yeniden basılınca true (X ile yanlışlıkla atlanmasın).</summary>
        /// <summary>Hikâye: atış fazı mı (sol tık yayı gerer; diyalog geçme susturulur).</summary>
        public bool StoryShootingPhase => _storyMode && _gameStarted && !_roundFinished && !_storyLeaving;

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
            Image fade = _fadeImage;
            if (fade == null)
            {
                RectTransform rt = TrainingHUDBuilder.CreatePanel("StoryFade", _hudRoot, Vector2.zero, Vector2.one,
                    new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
                fade = rt.GetComponent<Image>();
            }
            fade.transform.SetAsLastSibling();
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
            // Hikâye hiçbir durumda hub'a düşmez: sahne Build Settings'te yoksa yalnızca hata yazılır.
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[Archery] Hikâye: " + scene + " Build Settings'te yok — MiniGames > Build Settings'i Otomatik Senkronize Et.");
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

                // Yay gerildikçe halka daralır ve dış çember dolar
                float scale = _isDrawing ? Mathf.Lerp(1.2f, 0.78f, _drawProgress) : 1f;
                _crosshairRoot.localScale = Vector3.Lerp(_crosshairRoot.localScale, Vector3.one * scale, 1f - Mathf.Exp(-Time.deltaTime * 14f));

                bool ready = !_arrowInFlight && _arrowsRemaining > 0;
                if (_crosshairRing != null)
                {
                    float a = ready ? (_isDrawing ? Mathf.Lerp(0.42f, 0.7f, _drawProgress) : 0.42f) : 0.18f;
                    _crosshairRing.color = new Color(HudCream.r, HudCream.g, HudCream.b, a);
                }
                if (_crosshairDot != null)
                {
                    _crosshairDot.color = new Color(HudCream.r, HudCream.g, HudCream.b, ready ? 0.75f : 0.3f);
                }
                if (_drawRing != null)
                {
                    _drawRing.fillAmount = _isDrawing ? _drawProgress : Mathf.MoveTowards(_drawRing.fillAmount, 0f, Time.deltaTime * 6f);
                    float full = _drawProgress >= 0.999f ? 1f : 0f;
                    _drawRing.color = Color.Lerp(new Color(0.96f, 0.84f, 0.58f, 0.6f), new Color(1f, 0.92f, 0.72f, 0.9f), full);
                }
            }

            if (_focusVignette != null)
            {
                float va = _isDrawing ? 0.42f * _drawProgress : 0f;
                _focusVignette.color = new Color(1f, 1f, 1f, Mathf.Lerp(_focusVignette.color.a, va, 1f - Mathf.Exp(-Time.deltaTime * 6f)));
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

        /// <summary>Sadak simgeleri + görev paneli (puan sayısı gösterilmez; puan yalnızca kolaylaştırma için tutulur).</summary>
        private void UpdateScoreUI()
        {
            for (int i = 0; i < _quiverIcons.Count; i++)
            {
                if (_quiverIcons[i] != null) _quiverIcons[i].alpha = i < _arrowsRemaining ? 0.9f : 0.14f;
            }
            UpdateObjective();
        }

        private void PlayArcherySfx(string key, float volume)
        {
            if (_audioSource == null) return;
            AudioClip clip = ArcherySounds.Get(key);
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
