using System;
using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// Final sahnesinin arayüzü. Oyunun geri kalanıyla aynı sessiz dil (PrinceRoomHud): nişan noktası, sıcak renkli
    /// etkileşim ipucu, yarı saydam siyah altyazı şeridi, karartma perdesi ve perdenin üstünde ara yazı kartı.
    /// Bunlara ek olarak:
    /// - Monitördeki markasız kurumsal uygulama penceresi (başlık çubuğu, sol menü, gönderen, 4 yanıt; fare / 1-4 / yön tuşları)
    /// - İki yığın hâlinde biriken bildirimler: solda telefondan gelen kişisel mesajlar, sağda masaüstü iş bildirimleri.
    ///   Yenisi yığının altına kayarak gelir, eskiler sıkışır ve üst üste biner.
    /// - Yumuşak (radyal) baskı vinyeti
    /// - Karanlıkta, bölüm kartlarıyla aynı tipografide: "Şu an ne yapıyorsun?", 4 çıplak şık, son cümle ve "— SON —".
    /// </summary>
    public class FinalOfficeHud
    {
        // Oyunun bölüm kartlarıyla (PrinceRoom "Altı yıl sonra", "II. Bölüm Sonu") aynı renk
        private static readonly Color CardTitleColor = new Color(0.96f, 0.88f, 0.68f, 1f);
        private static readonly Color CardBodyColor = new Color(0.86f, 0.86f, 0.95f, 1f);
        // Karanlıktaki soru: aynı ailenin daha soluk, sıcak beyazı
        private static readonly Color VoidTextColor = new Color(0.93f, 0.90f, 0.84f, 1f);

        private static readonly string[] NavLabels = { "Gelen Kutusu", "Mesajlar", "Takvim", "Görevler", "Anketler" };

        private RectTransform _root;
        private Image _crosshair;
        private TextMeshProUGUI _promptText;
        private TextMeshProUGUI _controlsText;

        // Altyazı
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private TextMeshProUGUI _subtitleSkipHint;
        private float _subtitleTimer;

        // Baskı vinyeti
        private CanvasGroup _vignetteGroup;
        private float _vignetteAlpha;
        private float _vignetteTarget;
        private float _vignetteSpeed = 1f;

        // Kurumsal uygulama penceresi
        private GameObject _corpScrim;
        private RectTransform _corpRoot;
        private CanvasGroup _corpGroup;
        private TextMeshProUGUI _corpAppTitle;
        private TextMeshProUGUI _corpSender;
        private TextMeshProUGUI _corpAvatarText;
        private TextMeshProUGUI _corpTime;
        private Image _corpBadgeBg;
        private TextMeshProUGUI _corpBadge;
        private TextMeshProUGUI _corpQuestionText;
        private TextMeshProUGUI _corpHintText;
        private readonly Image[] _navHighlights = new Image[5];
        private readonly TextMeshProUGUI[] _navCounts = new TextMeshProUGUI[5];
        private readonly Button[] _corpButtons = new Button[4];
        private readonly Image[] _corpButtonFills = new Image[4];
        private readonly TextMeshProUGUI[] _corpButtonLabels = new TextMeshProUGUI[4];
        private readonly string[] _corpOptionTexts = new string[4];
        private Action<int> _corpCallback;
        private Vector2 _corpBasePos;
        private float _corpShakeTimer;
        private float _corpPop;

        // Bildirim yığınları
        private class ToastView
        {
            public RectTransform Rt;
            public CanvasGroup Group;
            public bool Left;
            public float Age;
            public Vector2 Target;
        }

        private RectTransform _toastContainer;
        private readonly List<ToastView> _toasts = new List<ToastView>();
        private const float ToastW = 430f;
        private const float ToastH = 104f;
        // Yığınlar ekran kenarlarına yaslanır (görev paneli sol üstte kalsın diye biraz aşağıdan başlar)
        private const float PileTopY = 320f;
        private const float PileBottomY = -440f;
        private const float PileEdgeX = 28f;

        // Karartma perdesi
        private Image _fadeImage;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;

        // Ara yazı kartı
        private TextMeshProUGUI _cardTitle;
        private TextMeshProUGUI _cardBody;
        private float _cardAlpha;
        private float _cardTarget;
        private float _cardSpeed = 1f;

        // Karanlıktaki soru & 4 şık
        private CanvasGroup _voidQuestionGroup;
        private CanvasGroup _voidOptionsGroup;
        private readonly Button[] _voidButtons = new Button[4];
        private readonly TextMeshProUGUI[] _voidButtonLabels = new TextMeshProUGUI[4];
        private Action<int> _voidCallback;

        // Son cümle ve kapanış
        private CanvasGroup _punchlineGroup;
        private CanvasGroup _endGroup;
        private TextMeshProUGUI _endHintText;

        private bool _corpActive;
        private bool _voidOptionsActive;

        public bool IsCorporateQuestionActive => _corpActive;
        public bool IsVoidOptionsActive => _voidOptionsActive;

        public void Build()
        {
            TrainingHUDBuilder.EnsureEventSystem();

            GameObject canvasGo = new GameObject("FinalOffice_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            _root = canvasGo.GetComponent<RectTransform>();

            BuildVignette();
            BuildGameplayWidgets();
            BuildCorporateWindow();
            BuildToastContainer();
            BuildFadeAndCards();
            BuildVoidOverlay();
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void BuildGameplayWidgets()
        {
            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", _root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.55f));
            _crosshair = dot.GetComponent<Image>();
            _crosshair.raycastTarget = false;

            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", _root, "", 36f, FontStyles.Bold, new Color(1f, 0.93f, 0.72f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(760f, 60f));
            _promptText.gameObject.SetActive(false);

            _controlsText = TrainingHUDBuilder.CreateText(
                "ControlsHint", _root,
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  E / X: Etkileşim, Otur  •  H / Menu: Kart  •  Tab / View: Çıkış",
                22f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.75f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(1500f, 40f));

            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", _root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 100f), new Vector2(1300f, 150f), new Color(0f, 0f, 0f, 0.62f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;

            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 32f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(28f, 10f, 28f, 18f);

            _subtitleSkipHint = TrainingHUDBuilder.CreateText(
                "SubtitleSkipHint", subPanel, "", 16f, FontStyles.Italic, new Color(1f, 1f, 1f, 0.45f),
                TextAlignmentOptions.BottomRight,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(-16f, 6f), new Vector2(-32f, -12f));

            _subtitlePanel.SetActive(false);
        }

        /// <summary>Kenarlara doğru koyulaşan yumuşak radyal vinyet (sert kenar şeritleri yerine).</summary>
        private void BuildVignette()
        {
            GameObject vgGo = new GameObject("StressVignette");
            vgGo.transform.SetParent(_root, false);
            RectTransform rt = vgGo.AddComponent<RectTransform>();
            Stretch(rt);

            RawImage img = vgGo.AddComponent<RawImage>();
            img.texture = CreateVignetteTexture();
            img.color = new Color(0.01f, 0.015f, 0.025f, 1f);
            img.raycastTarget = false;

            _vignetteGroup = vgGo.AddComponent<CanvasGroup>();
            _vignetteGroup.alpha = 0f;
            _vignetteGroup.blocksRaycasts = false;
            _vignetteGroup.interactable = false;
        }

        private static Texture2D CreateVignetteTexture()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.35f, r));
                    px[y * size + x] = new Color(1f, 1f, 1f, a * 0.92f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private void BuildToastContainer()
        {
            GameObject go = new GameObject("NotificationsContainer");
            go.transform.SetParent(_root, false);
            _toastContainer = go.AddComponent<RectTransform>();
            Stretch(_toastContainer);
        }

        /// <summary>Markasız, sıradan bir kurumsal masaüstü uygulaması penceresi.</summary>
        private void BuildCorporateWindow()
        {
            // Pencerenin arkasındaki hafif karartma: ofis görünür kalır ama metin okunur
            RectTransform scrim = TrainingHUDBuilder.CreatePanel(
                "CorporateScrim", _root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 0.30f));
            scrim.GetComponent<Image>().raycastTarget = false;
            _corpScrim = scrim.gameObject;
            _corpScrim.SetActive(false);

            _corpBasePos = new Vector2(0f, 10f);
            const float winW = 900f;
            const float winH = 560f;
            const float navW = 176f;
            const float titleH = 38f;

            // Pencere gölgesi + gövde
            RectTransform shadow = TrainingHUDBuilder.CreatePanel(
                "CorporateWindow", _root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                _corpBasePos, new Vector2(winW + 6f, winH + 6f), new Color(0f, 0f, 0f, 0.35f));
            shadow.GetComponent<Image>().raycastTarget = false;
            _corpRoot = shadow;
            _corpGroup = _corpRoot.gameObject.AddComponent<CanvasGroup>();

            RectTransform win = TrainingHUDBuilder.CreatePanel(
                "Body", _corpRoot,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-3f, 3f), new Vector2(winW, winH), new Color(0.96f, 0.97f, 0.98f, 1f));

            // Başlık çubuğu
            RectTransform title = TrainingHUDBuilder.CreatePanel(
                "TitleBar", win, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, titleH), new Color(0.22f, 0.29f, 0.38f, 1f));
            title.GetComponent<Image>().raycastTarget = false;
            RectTransform appIcon = TrainingHUDBuilder.CreatePanel(
                "AppIcon", title, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(14f, 0f), new Vector2(16f, 16f), new Color(0.52f, 0.70f, 0.86f, 1f));
            appIcon.GetComponent<Image>().raycastTarget = false;
            _corpAppTitle = TrainingHUDBuilder.CreateText(
                "AppTitle", title, "", 18f, FontStyles.Normal, new Color(0.90f, 0.93f, 0.96f, 1f),
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 0f), new Vector2(0.8f, 1f), new Vector2(0f, 0.5f),
                new Vector2(42f, 0f), new Vector2(-42f, 0f));
            for (int i = 0; i < 3; i++)
            {
                Color c = i == 2 ? new Color(0.74f, 0.42f, 0.42f, 1f) : new Color(0.62f, 0.68f, 0.76f, 1f);
                RectTransform btn = TrainingHUDBuilder.CreatePanel(
                    "WinBtn_" + i, title, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-14f - (2 - i) * 26f, 0f), new Vector2(14f, i == 0 ? 3f : 14f), c);
                btn.GetComponent<Image>().raycastTarget = false;
            }

            // Sol menü
            RectTransform nav = TrainingHUDBuilder.CreatePanel(
                "Nav", win, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(0f, -titleH * 0.5f), new Vector2(navW, -titleH), new Color(0.18f, 0.22f, 0.29f, 1f));
            nav.GetComponent<Image>().raycastTarget = false;
            for (int i = 0; i < NavLabels.Length; i++)
            {
                float y = -26f - i * 44f;
                RectTransform hl = TrainingHUDBuilder.CreatePanel(
                    "NavHL_" + i, nav, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, y + 8f), new Vector2(0f, 40f), new Color(0.27f, 0.36f, 0.50f, 1f));
                hl.GetComponent<Image>().raycastTarget = false;
                _navHighlights[i] = hl.GetComponent<Image>();
                RectTransform accent = TrainingHUDBuilder.CreatePanel(
                    "Accent", hl, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(4f, 0f), new Color(0.46f, 0.68f, 0.88f, 1f));
                accent.GetComponent<Image>().raycastTarget = false;

                RectTransform icon = TrainingHUDBuilder.CreatePanel(
                    "NavIcon_" + i, nav, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(16f, y - 12f), new Vector2(12f, 12f), new Color(0.55f, 0.62f, 0.72f, 1f));
                icon.GetComponent<Image>().raycastTarget = false;
                TrainingHUDBuilder.CreateText(
                    "NavLabel_" + i, nav, NavLabels[i], 16f, FontStyles.Normal, new Color(0.82f, 0.86f, 0.91f, 1f),
                    TextAlignmentOptions.MidlineLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(36f, y - 12f), new Vector2(-70f, 30f));
                _navCounts[i] = TrainingHUDBuilder.CreateText(
                    "NavCount_" + i, nav, "", 14f, FontStyles.Bold, new Color(1f, 0.72f, 0.70f, 1f),
                    TextAlignmentOptions.MidlineRight,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                    new Vector2(-12f, y - 12f), new Vector2(46f, 30f));
            }

            // İçerik alanı (menünün sağı)
            RectTransform content = new GameObject("Content").AddComponent<RectTransform>();
            content.SetParent(win, false);
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            content.offsetMin = new Vector2(navW, 0f);
            content.offsetMax = new Vector2(0f, -titleH);

            // Gönderen satırı: kare avatar (baş harfler), ad, durum rozeti, saat
            RectTransform avatar = TrainingHUDBuilder.CreatePanel(
                "Avatar", content, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -22f), new Vector2(44f, 44f), new Color(0.52f, 0.60f, 0.70f, 1f));
            avatar.GetComponent<Image>().raycastTarget = false;
            _corpAvatarText = TrainingHUDBuilder.CreateText(
                "Initials", avatar, "", 17f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            _corpSender = TrainingHUDBuilder.CreateText(
                "Sender", content, "", 20f, FontStyles.Bold, new Color(0.20f, 0.24f, 0.30f, 1f),
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(86f, -22f), new Vector2(-260f, 26f));
            _corpTime = TrainingHUDBuilder.CreateText(
                "Time", content, "", 15f, FontStyles.Normal, new Color(0.50f, 0.54f, 0.60f, 1f),
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(86f, -46f), new Vector2(-260f, 22f));

            RectTransform badgeBg = TrainingHUDBuilder.CreatePanel(
                "BadgeBg", content, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-28f, -30f), new Vector2(112f, 28f), new Color(0.80f, 0.33f, 0.33f, 1f));
            _corpBadgeBg = badgeBg.GetComponent<Image>();
            _corpBadgeBg.raycastTarget = false;
            _corpBadge = TrainingHUDBuilder.CreateText(
                "BadgeText", badgeBg, "", 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _corpBadge.characterSpacing = 2f;

            RectTransform rule = TrainingHUDBuilder.CreatePanel(
                "Rule", content, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -82f), new Vector2(-56f, 1f), new Color(0.86f, 0.88f, 0.91f, 1f));
            rule.GetComponent<Image>().raycastTarget = false;

            _corpQuestionText = TrainingHUDBuilder.CreateText(
                "QuestionBody", content, "", 23f, FontStyles.Normal, new Color(0.14f, 0.16f, 0.20f, 1f),
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -102f), new Vector2(-60f, 200f));
            _corpQuestionText.lineSpacing = 6f;

            // 2x2 yanıt düğmeleri: açık zemin + ince çerçeve; seçilince mavi dolar
            Vector2[] btnPositions =
            {
                new Vector2(-174f, 140f),
                new Vector2(174f, 140f),
                new Vector2(-174f, 72f),
                new Vector2(174f, 72f)
            };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                RectTransform border = TrainingHUDBuilder.CreatePanel(
                    "CorpOptionBorder_" + (i + 1), content,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    btnPositions[i], new Vector2(330f, 54f), new Color(0.78f, 0.82f, 0.88f, 1f));
                border.GetComponent<Image>().raycastTarget = false;

                Button btn = TrainingHUDBuilder.CreateButton(
                    "CorpOption_" + (i + 1), border, "",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(-2f, -2f),
                    new Color(0.99f, 0.99f, 1f, 1f),
                    () => SelectCorporateOption(idx));
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(0.88f, 0.93f, 1f, 1f);
                cb.selectedColor = Color.white;
                cb.pressedColor = new Color(0.80f, 0.87f, 0.97f, 1f);
                cb.disabledColor = Color.white;
                cb.fadeDuration = 0.08f;
                btn.colors = cb;
                _corpButtons[i] = btn;
                _corpButtonFills[i] = btn.GetComponent<Image>();
                _corpButtonLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (_corpButtonLabels[i] != null)
                {
                    _corpButtonLabels[i].fontSize = 19f;
                    _corpButtonLabels[i].fontStyle = FontStyles.Normal;
                    _corpButtonLabels[i].color = new Color(0.16f, 0.20f, 0.28f, 1f);
                }
            }

            _corpHintText = TrainingHUDBuilder.CreateText(
                "CorpHint", content, "", 15f, FontStyles.Italic, new Color(0.52f, 0.56f, 0.62f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(680f, 26f));

            _corpRoot.gameObject.SetActive(false);
        }

        private void BuildFadeAndCards()
        {
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "FadeCurtain", _root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;

            // Bölüm kartlarıyla aynı: kalın, sıcak krem başlık + italik alt satır
            _cardTitle = TrainingHUDBuilder.CreateText(
                "CardTitle", _root, "", 64f, FontStyles.Bold, CardTitleColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 50f), new Vector2(1500f, 100f));
            _cardBody = TrainingHUDBuilder.CreateText(
                "CardBody", _root, "", 34f, FontStyles.Italic, CardBodyColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -40f), new Vector2(1400f, 140f));
            _cardTitle.alpha = 0f;
            _cardBody.alpha = 0f;
        }

        private void BuildVoidOverlay()
        {
            // Soru: büyük ama sakin; kalın değil, kartlarla aynı sıcak tonun soluğu
            _voidQuestionGroup = MakeLayer("VoidQuestionRoot");
            TextMeshProUGUI q = TrainingHUDBuilder.CreateText(
                "VoidQuestionText", _voidQuestionGroup.transform, FinalOfficeDialogueData.VoidQuestion,
                64f, FontStyles.Normal, VoidTextColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 170f), new Vector2(1500f, 110f));
            q.characterSpacing = 1.5f;

            // 4 çıplak şık: kutu yok, yalnızca yazı. Üzerine gelince aydınlanır.
            _voidOptionsGroup = MakeLayer("VoidOptionsRoot");
            _voidOptionsGroup.interactable = false;
            _voidOptionsGroup.blocksRaycasts = false;
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Button btn = TrainingHUDBuilder.CreateButton(
                    "VoidOption_" + (i + 1), _voidOptionsGroup.transform,
                    FinalOfficeDialogueData.VoidOptions[i],
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 20f - i * 68f), new Vector2(620f, 58f),
                    new Color(1f, 1f, 1f, 0f),
                    () => SelectVoidOption(idx));

                TextMeshProUGUI label = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (label != null)
                {
                    label.fontSize = 32f;
                    label.fontStyle = FontStyles.Normal;
                    label.color = VoidTextColor;
                    btn.targetGraphic = label;
                }
                ColorBlock cb = btn.colors;
                cb.normalColor = new Color(0.58f, 0.58f, 0.60f, 1f);
                cb.highlightedColor = Color.white;
                cb.selectedColor = new Color(0.58f, 0.58f, 0.60f, 1f);
                cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                cb.disabledColor = new Color(0.30f, 0.30f, 0.32f, 1f);
                cb.fadeDuration = 0.25f;
                btn.colors = cb;

                _voidButtons[i] = btn;
                _voidButtonLabels[i] = label;
            }

            // Son cümle
            _punchlineGroup = MakeLayer("VoidPunchlineRoot");
            TextMeshProUGUI p = TrainingHUDBuilder.CreateText(
                "VoidPunchlineText", _punchlineGroup.transform, FinalOfficeDialogueData.VoidPunchline,
                64f, FontStyles.Normal, VoidTextColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 20f), new Vector2(1500f, 120f));
            p.characterSpacing = 1.5f;

            // Kapanış: bölüm sonu kartlarıyla aynı başlık
            _endGroup = MakeLayer("EndRoot");
            TrainingHUDBuilder.CreateText(
                "EndTitle", _endGroup.transform, "— SON —", 64f, FontStyles.Bold, CardTitleColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 50f), new Vector2(1000f, 100f));
            TextMeshProUGUI endLine = TrainingHUDBuilder.CreateText(
                "EndClosingLine", _endGroup.transform,
                "Birçoğumuzun hayatı aslında kendimize bahşettiğimiz istenmeyen mirasın getirdiği kaygılar altında " +
                "ezilerek kimliğimizden sıyrılıp sürükleniyor",
                30f, FontStyles.Italic, new Color(1f, 1f, 1f, 0.82f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -60f), new Vector2(1300f, 110f));
            endLine.characterSpacing = 0.8f;
            _endHintText = TrainingHUDBuilder.CreateText(
                "EndHint", _endGroup.transform, "", 22f, FontStyles.Italic, new Color(1f, 1f, 1f, 0.45f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 60f), new Vector2(900f, 40f));
        }

        private CanvasGroup MakeLayer(string objName)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(_root, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            Stretch(rt);
            CanvasGroup g = go.AddComponent<CanvasGroup>();
            g.alpha = 0f;
            g.blocksRaycasts = false;
            return g;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------------
        // Genel arayüz kontrolü
        // ------------------------------------------------------------------

        public void SetGameplayUiVisible(bool visible)
        {
            if (_crosshair != null) _crosshair.enabled = visible;
            if (_controlsText != null) _controlsText.gameObject.SetActive(visible);
            if (!visible) SetPrompt(null);
        }

        public void SetPrompt(string text)
        {
            if (_promptText == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show && _promptText.text != text) _promptText.text = text;
            if (_promptText.gameObject.activeSelf != show) _promptText.gameObject.SetActive(show);
        }

        public void ShowSubtitle(string text, float seconds, string skipHint = "")
        {
            if (_subtitleText == null) return;
            _subtitleText.text = text;
            if (_subtitleSkipHint != null) _subtitleSkipHint.text = skipHint ?? string.Empty;
            _subtitlePanel.SetActive(true);
            _subtitleTimer = seconds;
        }

        public void HideSubtitle()
        {
            _subtitleTimer = 0f;
            if (_subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        public void SetVignette(float targetAlpha, float seconds)
        {
            _vignetteTarget = Mathf.Clamp01(targetAlpha);
            if (seconds <= 0.01f)
            {
                _vignetteAlpha = _vignetteTarget;
                if (_vignetteGroup != null) _vignetteGroup.alpha = _vignetteAlpha;
            }
            else
            {
                _vignetteSpeed = Mathf.Abs(_vignetteTarget - _vignetteAlpha) / seconds;
            }
        }

        public void SetFadeImmediate(float alpha)
        {
            _fadeAlpha = _fadeTarget = Mathf.Clamp01(alpha);
            if (_fadeImage != null) _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
        }

        public void FadeTo(float targetAlpha, float seconds)
        {
            _fadeTarget = Mathf.Clamp01(targetAlpha);
            if (seconds <= 0.01f)
            {
                SetFadeImmediate(_fadeTarget);
            }
            else
            {
                _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / seconds;
            }
        }

        public void ShowCard(string title, string body, float fadeSeconds)
        {
            if (_cardTitle == null) return;
            _cardTitle.text = title ?? string.Empty;
            _cardBody.text = body ?? string.Empty;
            _cardTarget = 1f;
            _cardSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
        }

        public void HideCard(float fadeSeconds)
        {
            _cardTarget = 0f;
            _cardSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
        }

        // ------------------------------------------------------------------
        // Kurumsal uygulama penceresi
        // ------------------------------------------------------------------

        /// <param name="questionIndex">Kaçıncı soru: okunmamış sayaçları ve saat buna göre artar.</param>
        public void ShowCorporateQuestion(CorporateQuestion q, Action<int> onChosen, bool shake, int questionIndex = 0)
        {
            _corpCallback = onChosen;
            _corpActive = true;
            _corpAppTitle.text = q.AppName;
            _corpSender.text = q.Sender;
            _corpBadge.text = q.Badge;
            _corpQuestionText.text = q.Prompt;
            _corpAvatarText.text = Initials(q.Sender);
            _corpTime.text = "Bugün 18:" + (48 + questionIndex).ToString("00") + "  •  Yanıt bekleniyor";

            bool calm = q.Badge == "19:30";
            _corpBadgeBg.color = calm ? new Color(0.36f, 0.50f, 0.68f, 1f) : new Color(0.80f, 0.33f, 0.33f, 1f);

            int nav = NavIndexFor(q.AppName);
            for (int i = 0; i < _navHighlights.Length; i++)
            {
                _navHighlights[i].enabled = i == nav;
            }
            // Okunmamışlar her soruda biraz daha birikir
            int k = questionIndex;
            SetNavCount(0, 14 + k * 19);
            SetNavCount(1, 3 + k * 6);
            SetNavCount(2, 1 + k);
            SetNavCount(3, 7 + k * 4);
            SetNavCount(4, k >= 1 ? 1 : 0);

            string[] padLabels = { "Yukarı", "Sağ", "Aşağı", "Sol" };
            bool pad = GameInput.UsingGamepad;
            for (int i = 0; i < 4; i++)
            {
                bool has = q.Options != null && i < q.Options.Length;
                _corpButtons[i].transform.parent.gameObject.SetActive(has);
                _corpButtons[i].interactable = true;
                _corpButtonFills[i].color = new Color(0.99f, 0.99f, 1f, 1f);
                _corpOptionTexts[i] = has ? q.Options[i] : string.Empty;
                if (has && _corpButtonLabels[i] != null)
                {
                    string key = pad ? padLabels[i] : (i + 1).ToString();
                    _corpButtonLabels[i].color = new Color(0.16f, 0.20f, 0.28f, 1f);
                    _corpButtonLabels[i].text = "<size=78%><color=#7A889C>" + key + "</color></size>   " + q.Options[i];
                }
            }

            _corpHintText.text = GameInput.Hint(
                "Yanıtla: 1-4 ya da fareyle tıkla",
                "Yanıtla: Yön tuşları (Yukarı, Sağ, Aşağı, Sol)");

            _corpScrim.SetActive(true);
            _corpRoot.gameObject.SetActive(true);
            _corpGroup.alpha = 0f;
            _corpPop = 0f;
            _corpRoot.localScale = Vector3.one * 0.985f;
            if (shake) _corpShakeTimer = 0.28f;
        }

        public void HideCorporateQuestion()
        {
            _corpActive = false;
            _corpCallback = null;
            if (_corpRoot != null) _corpRoot.gameObject.SetActive(false);
            if (_corpScrim != null) _corpScrim.SetActive(false);
        }

        public void SelectCorporateOption(int index)
        {
            if (!_corpActive) return;
            if (index < 0 || index >= 4 || !_corpButtons[index].transform.parent.gameObject.activeSelf) return;
            Action<int> cb = _corpCallback;
            _corpActive = false;
            _corpCallback = null;
            for (int i = 0; i < 4; i++)
            {
                if (_corpButtons[i] == null) continue;
                _corpButtons[i].interactable = false;
                if (i == index)
                {
                    // Seçilen yanıt "gönderildi": mavi dolgu
                    _corpButtonFills[i].color = new Color(0.30f, 0.46f, 0.66f, 1f);
                    _corpButtonLabels[i].color = Color.white;
                    _corpButtonLabels[i].text = _corpOptionTexts[i] + "   <size=80%><color=#CFE0F5>Gönderildi</color></size>";
                }
                else if (_corpButtonLabels[i] != null)
                {
                    _corpButtonLabels[i].color = new Color(0.16f, 0.20f, 0.28f, 0.35f);
                }
            }
            cb?.Invoke(index);
        }

        private void SetNavCount(int i, int count)
        {
            if (_navCounts[i] == null) return;
            _navCounts[i].text = count <= 0 ? string.Empty : (count > 99 ? "99+" : count.ToString());
        }

        private static int NavIndexFor(string appName)
        {
            if (string.IsNullOrEmpty(appName)) return 0;
            if (appName.Contains("İnsan") || appName.Contains("Anket")) return 4;
            if (appName.Contains("Chat")) return 1;
            if (appName.Contains("Takvim")) return 2;
            return 3;
        }

        private static string Initials(string sender)
        {
            if (string.IsNullOrEmpty(sender)) return "";
            // "İK — ...", "Müdür (Çevrimiçi)", "Müdür + 14 kişi": yalnızca ilk bölüm
            string head = sender.Split(new[] { '—', '(', '+', '•' }, StringSplitOptions.RemoveEmptyEntries)[0].Trim();
            string[] words = head.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return "";
            if (words.Length == 1 && words[0].Length <= 3) return words[0];
            System.Globalization.CultureInfo tr = new System.Globalization.CultureInfo("tr-TR");
            string s = char.ToUpper(words[0][0], tr).ToString();
            if (words.Length > 1 && char.IsLetter(words[1][0])) s += char.ToUpper(words[1][0], tr);
            return s;
        }

        // ------------------------------------------------------------------
        // Bildirim yığınları
        // ------------------------------------------------------------------

        /// <summary>
        /// Yeni bildirim. Kişisel mesajlar ve cevapsız aramalar soldaki "telefon" yığınına, iş bildirimleri
        /// sağdaki "masaüstü" yığınına düşer. Yığın büyüdükçe kartlar sıkışıp üst üste biner; en yenisi hep tam görünür.
        /// </summary>
        public void PushNotification(NotificationToast item)
        {
            if (_toastContainer == null) return;

            bool personal = item.Kind == ToastKind.PersonalMessage || item.Kind == ToastKind.MissedCall;
            Color bgColor, accentColor, senderColor, bodyColor, metaColor;
            string meta;
            switch (item.Kind)
            {
                case ToastKind.PersonalMessage:
                    bgColor = new Color(0.12f, 0.13f, 0.15f, 0.97f);
                    accentColor = new Color(0.36f, 0.70f, 0.50f, 1f);
                    senderColor = new Color(0.80f, 0.92f, 0.84f, 1f);
                    bodyColor = new Color(0.92f, 0.93f, 0.94f, 1f);
                    metaColor = new Color(1f, 1f, 1f, 0.45f);
                    meta = "Telefon  •  şimdi";
                    break;
                case ToastKind.MissedCall:
                    bgColor = new Color(0.16f, 0.11f, 0.12f, 0.97f);
                    accentColor = new Color(0.84f, 0.40f, 0.40f, 1f);
                    senderColor = new Color(0.98f, 0.76f, 0.74f, 1f);
                    bodyColor = new Color(0.94f, 0.91f, 0.91f, 1f);
                    metaColor = new Color(1f, 1f, 1f, 0.45f);
                    meta = "Telefon  •  şimdi";
                    break;
                case ToastKind.CorporateUrgent:
                    bgColor = new Color(0.98f, 0.95f, 0.95f, 0.98f);
                    accentColor = new Color(0.80f, 0.33f, 0.33f, 1f);
                    senderColor = new Color(0.62f, 0.20f, 0.20f, 1f);
                    bodyColor = new Color(0.16f, 0.18f, 0.22f, 1f);
                    metaColor = new Color(0.40f, 0.42f, 0.48f, 0.8f);
                    meta = "İş  •  şimdi";
                    break;
                default:
                    bgColor = new Color(0.96f, 0.97f, 0.98f, 0.98f);
                    accentColor = new Color(0.32f, 0.48f, 0.68f, 1f);
                    senderColor = new Color(0.18f, 0.26f, 0.40f, 1f);
                    bodyColor = new Color(0.16f, 0.18f, 0.22f, 1f);
                    metaColor = new Color(0.40f, 0.42f, 0.48f, 0.8f);
                    meta = "İş  •  şimdi";
                    break;
            }

            // Önceki "şimdi"ler eskir
            for (int i = 0; i < _toasts.Count; i++)
            {
                TextMeshProUGUI m = _toasts[i].Rt.Find("Meta")?.GetComponent<TextMeshProUGUI>();
                if (m != null) m.text = m.text.Replace("şimdi", "1 dk");
            }

            Vector2 edge = personal ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
            RectTransform toast = TrainingHUDBuilder.CreatePanel(
                "Toast_" + _toasts.Count, _toastContainer,
                edge, edge, edge,
                Vector2.zero, new Vector2(ToastW, ToastH), bgColor);
            toast.GetComponent<Image>().raycastTarget = false;

            RectTransform bar = TrainingHUDBuilder.CreatePanel(
                "Accent", toast,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(5f, 0f), accentColor);
            bar.GetComponent<Image>().raycastTarget = false;

            TrainingHUDBuilder.CreateText(
                "Sender", toast, item.Sender, 17f, FontStyles.Bold, senderColor,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -10f), new Vector2(-140f, 24f));
            TextMeshProUGUI metaText = TrainingHUDBuilder.CreateText(
                "Meta", toast, meta, 13f, FontStyles.Normal, metaColor,
                TextAlignmentOptions.TopRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-14f, -12f), new Vector2(130f, 22f));
            metaText.name = "Meta";
            TrainingHUDBuilder.CreateText(
                "Body", toast, item.Body, 17f, FontStyles.Normal, bodyColor,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -36f), new Vector2(-32f, 62f));

            CanvasGroup g = toast.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0f;
            g.blocksRaycasts = false;

            ToastView view = new ToastView { Rt = toast, Group = g, Left = personal, Age = 0f };
            _toasts.Add(view);
            LayoutPiles();
            // Ekranın kenarından içeri kayarak gelsin
            toast.anchoredPosition = view.Target + new Vector2(personal ? -90f : 90f, 0f);
        }

        private void LayoutPiles()
        {
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                int count = 0;
                for (int i = 0; i < _toasts.Count; i++) if (_toasts[i].Left == left) count++;
                if (count == 0) continue;
                float span = (PileTopY - ToastH * 0.5f) - (PileBottomY + ToastH * 0.5f);
                float spacing = count > 1 ? Mathf.Min(ToastH + 12f, span / (count - 1)) : 0f;
                int n = 0;
                for (int i = 0; i < _toasts.Count; i++)
                {
                    if (_toasts[i].Left != left) continue;
                    float y = PileTopY - ToastH * 0.5f - n * spacing;
                    _toasts[i].Target = new Vector2(left ? PileEdgeX : -PileEdgeX, y);
                    n++;
                }
            }
        }

        public void ClearSpamToasts()
        {
            for (int i = 0; i < _toasts.Count; i++)
            {
                if (_toasts[i].Rt != null) UnityEngine.Object.Destroy(_toasts[i].Rt.gameObject);
            }
            _toasts.Clear();
        }

        // ------------------------------------------------------------------
        // Karanlıktaki soru, son cümle ve kapanış
        // ------------------------------------------------------------------

        public void SetVoidQuestionAlpha(float alpha)
        {
            if (_voidQuestionGroup != null) _voidQuestionGroup.alpha = Mathf.Clamp01(alpha);
        }

        public void SetVoidOptionsAlpha(float alpha)
        {
            if (_voidOptionsGroup != null) _voidOptionsGroup.alpha = Mathf.Clamp01(alpha);
        }

        public void EnableVoidOptions(Action<int> onChosen)
        {
            _voidCallback = onChosen;
            _voidOptionsActive = true;
            if (_voidOptionsGroup != null)
            {
                _voidOptionsGroup.interactable = true;
                _voidOptionsGroup.blocksRaycasts = true;
            }

            string[] padLabels = { "Yukarı", "Sağ", "Aşağı", "Sol" };
            bool pad = GameInput.UsingGamepad;
            for (int i = 0; i < 4; i++)
            {
                _voidButtons[i].interactable = true;
                if (_voidButtonLabels[i] != null)
                {
                    string key = pad ? padLabels[i] : (i + 1).ToString();
                    _voidButtonLabels[i].text = "<size=60%><alpha=#88>" + key + "</size>    <alpha=#FF>" + FinalOfficeDialogueData.VoidOptions[i];
                }
            }
        }

        public void DisableVoidOptions()
        {
            _voidOptionsActive = false;
            _voidCallback = null;
            if (_voidOptionsGroup != null)
            {
                _voidOptionsGroup.interactable = false;
                _voidOptionsGroup.blocksRaycasts = false;
            }
            for (int i = 0; i < 4; i++)
            {
                if (_voidButtons[i] != null) _voidButtons[i].interactable = false;
            }
        }

        public void SelectVoidOption(int index)
        {
            if (!_voidOptionsActive) return;
            Action<int> cb = _voidCallback;
            // Seçilen şık aydınlık kalır, ötekiler söner
            if (index >= 0 && index < 4 && _voidButtons[index] != null)
            {
                ColorBlock c = _voidButtons[index].colors;
                c.disabledColor = Color.white;
                _voidButtons[index].colors = c;
            }
            DisableVoidOptions();
            cb?.Invoke(index);
        }

        public void SetPunchlineAlpha(float alpha)
        {
            if (_punchlineGroup != null) _punchlineGroup.alpha = Mathf.Clamp01(alpha);
        }

        public void SetEndAlpha(float alpha)
        {
            if (_endGroup != null) _endGroup.alpha = Mathf.Clamp01(alpha);
            if (_endHintText != null)
            {
                _endHintText.text = GameInput.Hint("[Enter / Tıkla] Ana Dünyaya Dön", "[A] Ana Dünyaya Dön");
            }
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------

        public void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                if (_subtitleTimer <= 0f && _subtitlePanel != null)
                {
                    _subtitlePanel.SetActive(false);
                }
            }

            if (_vignetteGroup != null && !Mathf.Approximately(_vignetteAlpha, _vignetteTarget))
            {
                _vignetteAlpha = Mathf.MoveTowards(_vignetteAlpha, _vignetteTarget, _vignetteSpeed * dt);
                _vignetteGroup.alpha = _vignetteAlpha;
            }

            if (_fadeImage != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }

            if (_cardTitle != null && !Mathf.Approximately(_cardAlpha, _cardTarget))
            {
                _cardAlpha = Mathf.MoveTowards(_cardAlpha, _cardTarget, _cardSpeed * dt);
                _cardTitle.alpha = _cardAlpha;
                _cardBody.alpha = _cardAlpha;
            }

            // Pencere açılışı: kısa yumuşak belirme (arcade sallantısı yok; yalnızca sonraki sorularda hafif bir itiş)
            if (_corpRoot != null && _corpRoot.gameObject.activeSelf)
            {
                if (_corpPop < 1f)
                {
                    _corpPop = Mathf.MoveTowards(_corpPop, 1f, dt / 0.18f);
                    float k = Mathf.SmoothStep(0f, 1f, _corpPop);
                    _corpGroup.alpha = k;
                    _corpRoot.localScale = Vector3.one * Mathf.Lerp(0.985f, 1f, k);
                }

                Vector2 offset = Vector2.zero;
                if (_corpShakeTimer > 0f)
                {
                    _corpShakeTimer -= dt;
                    float amp = Mathf.Clamp01(_corpShakeTimer / 0.28f) * 5f;
                    offset = new Vector2(Mathf.Sin(Time.time * 48f) * amp, 0f);
                }
                _corpRoot.anchoredPosition = _corpBasePos + offset;
            }

            // Bildirimler: hedef konumlarına süzülür, eskiler hafifçe söner
            int leftCount = 0, rightCount = 0;
            for (int i = 0; i < _toasts.Count; i++) { if (_toasts[i].Left) leftCount++; else rightCount++; }
            int li = 0, ri = 0;
            for (int i = 0; i < _toasts.Count; i++)
            {
                ToastView t = _toasts[i];
                if (t.Rt == null) continue;
                t.Age += dt;
                int fromNewest = t.Left ? (leftCount - 1 - li++) : (rightCount - 1 - ri++);
                float targetAlpha = fromNewest <= 1 ? 1f : Mathf.Lerp(0.92f, 0.7f, Mathf.Clamp01((fromNewest - 1) / 6f));
                t.Group.alpha = Mathf.Min(Mathf.Clamp01(t.Age / 0.25f), 1f) * targetAlpha;
                t.Rt.anchoredPosition = Vector2.Lerp(t.Rt.anchoredPosition, t.Target, 1f - Mathf.Exp(-dt * 12f));
            }
        }
    }
}
