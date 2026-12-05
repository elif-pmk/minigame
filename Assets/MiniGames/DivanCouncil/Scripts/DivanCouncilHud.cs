using System;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.DivanCouncil
{
    /// <summary>
    /// Divan Kararları &amp; Çarşı arayüzü (TrainingHUDBuilder'ın skor çubuğu / sonuç paneli yerine; Yalın'ın oyunları ve yeni
    /// Kılıç İdmanı ile aynı sade dil):
    ///  - Divan: ferman kartı (koyu, sıcak zemin; pirinç kıl çizgiler; dilekçe sahibi italik, başlık seyrek harfli pirinç,
    ///    iki seçenek düz satır halinde, altında sonucunun kısa sözlü karşılığı — ok / sayı yok).
    ///  - Sağ üstte devletin terazisi: Halk, Asker, Hazine için birer ince mürekkep çizgisi ve üstünde kayan pirinç ağırlık.
    ///    Sayı yok; karar mühürlenince ağırlık yavaşça kayar ve bir an parlar.
    ///  - Çarşı: nişan noktası, etkileşim istemi, altyazı (sıcak koyu şerit, konuşan adı renkli).
    ///  - Yankesici savunması: hamlenin geldiği yönde (sol / ön / sağ) büyüyüp parlayan pirinç baklava, savuşturma sırası
    ///    (küçük baklavalar), kesedeki akçeler (küçük sikkeler), kısa tek satır geri bildirim.
    ///  - Sonda sonuç paneli yok: ortada sakin bir ara yazı, ardından görev panelindeki istem.
    /// MonoBehaviour değildir; manager kurar ve Tick ile günceller.
    /// </summary>
    public class DivanCouncilHud
    {
        public const string SpeakerThought = "<color=#B9C8FF><i>İçinden</i></color>\n";
        public const string SpeakerElder = "<color=#F2D27A><b>Yaşlı adam</b></color>\n";
        public const string SpeakerThief = "<color=#E0A08E><b>Yankesici</b></color>\n";
        public const string SpeakerCrowd = "<color=#D8C8B0><b>Çarşı</b></color>\n";

        private static readonly Color Ink = new Color(0.06f, 0.04f, 0.02f, 0.6f);
        private static readonly Color Cream = new Color(0.98f, 0.94f, 0.84f, 1f);
        private static readonly Color CreamDim = new Color(0.98f, 0.94f, 0.84f, 0.62f);
        private static readonly Color Brass = new Color(0.93f, 0.76f, 0.40f, 1f);
        private static readonly Color BrassDim = new Color(0.66f, 0.53f, 0.32f, 1f);
        private static readonly Color MissDark = new Color(0.36f, 0.16f, 0.11f, 1f);
        private static readonly Color PipEmpty = new Color(0.98f, 0.94f, 0.84f, 0.22f);
        private static readonly Color CardBg = new Color(0.07f, 0.05f, 0.035f, 0.86f);

        private const float ScaleLine = 150f;
        private const int CoinCount = 5;

        public RectTransform Root { get; private set; }

        private Image _dot;
        private TextMeshProUGUI _prompt;
        private TextMeshProUGUI _controls;

        private RectTransform _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private float _subtitleTimer;

        // Ferman kartı
        private GameObject _card;
        private TextMeshProUGUI _cardCounter, _cardPetitioner, _cardTitle, _cardBody;
        private TextMeshProUGUI _optA, _optB, _optAWhat, _optBWhat;

        // Terazi
        private CanvasGroup _scalesGroup;
        private float _scalesAlpha, _scalesTarget;
        private readonly RectTransform[] _weights = new RectTransform[3];
        private readonly Image[] _weightImgs = new Image[3];
        private readonly float[] _shown = new float[3];
        private readonly float[] _goal = new float[3];
        private readonly float[] _pulse = new float[3];

        // Savunma
        private GameObject _fight;
        private TextMeshProUGUI _fightCue;
        private readonly RectTransform[] _threat = new RectTransform[3];
        private readonly Image[] _threatImg = new Image[3];
        private Image[] _parryPips;
        private Image[] _coins;

        // Geri bildirim / ara yazı
        private CanvasGroup _toastGroup;
        private TextMeshProUGUI _toastTitle, _toastSub;
        private float _toastTimer, _toastDuration;

        private TextMeshProUGUI _captionTitle, _captionLine;
        private float _captionAlpha, _captionTarget;

        private Image _flash;
        private float _flashAlpha;
        private Image _fade;
        private float _fadeAlpha, _fadeTarget, _fadeSpeed = 1f;

        public float FadeAlpha => _fadeAlpha;

        public void Build(Action<bool> onChooseDecree, int parryCount)
        {
            TrainingHUDBuilder.EnsureEventSystem();

            GameObject canvasGo = new GameObject("DivanCouncil_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            Root = canvasGo.GetComponent<RectTransform>();

            // Hasar anı: kenarları kısa süre koyulaşan sıcak kırmızımsı perde (en altta)
            RectTransform flash = Panel("Flash", Root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.35f, 0.06f, 0.03f, 0f));
            _flash = flash.GetComponent<Image>();

            RectTransform dot = Panel("CrosshairDot", Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.55f));
            _dot = dot.GetComponent<Image>();

            _prompt = Text("InteractPrompt", Root, "", 34f, FontStyles.Bold, new Color(1f, 0.93f, 0.72f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(1000f, 60f));
            _prompt.outlineWidth = 0.14f;
            _prompt.outlineColor = new Color32(20, 12, 6, 170);
            _prompt.gameObject.SetActive(false);

            BuildScales();
            BuildCard(onChooseDecree);
            BuildFight(parryCount);
            BuildToast();
            BuildCaption();

            _subtitlePanel = Panel("SubtitlePanel", Root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 100f), new Vector2(1300f, 150f), new Color(0.07f, 0.045f, 0.025f, 0.66f));
            _subtitleText = Text("SubtitleText", _subtitlePanel, "", 31f, FontStyles.Normal, Cream, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(28f, 10f, 28f, 10f);
            _subtitleText.lineSpacing = 6f;
            _subtitlePanel.gameObject.SetActive(false);

            RectTransform controlsBar = Panel("ControlsHintBar", Root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(1500f, 36f), new Color(0.06f, 0.04f, 0.02f, 0.45f));
            _controls = Text("ControlsHint", controlsBar, "", 19f, FontStyles.Normal, new Color(1f, 0.97f, 0.9f, 0.82f), TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            RectTransform fade = Panel("Fade", Root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fade = fade.GetComponent<Image>();
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------
        private void BuildScales()
        {
            RectTransform root = new GameObject("StateScales", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(Root, false);
            root.anchorMin = root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(1f, 1f);
            root.anchoredPosition = new Vector2(-36f, -34f);
            root.sizeDelta = new Vector2(300f, 120f);
            _scalesGroup = root.gameObject.AddComponent<CanvasGroup>();
            _scalesGroup.alpha = 0f;
            _scalesGroup.blocksRaycasts = false;

            string[] labels = { "Halk", "Asker", "Hazine" };
            for (int i = 0; i < 3; i++)
            {
                float y = -14f - i * 34f;
                TextMeshProUGUI l = Text("Label_" + labels[i], root, labels[i], 19f, FontStyles.Italic, CreamDim, TextAlignmentOptions.Right,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-ScaleLine - 22f, y), new Vector2(110f, 28f));
                l.outlineWidth = 0.12f;
                l.outlineColor = new Color32(20, 12, 6, 160);

                RectTransform line = Panel("Line_" + i, root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                    new Vector2(0f, y), new Vector2(ScaleLine, 3f), Ink);
                // Uçlarda ve ortada küçük çentikler (orta = denge)
                for (int s = -1; s <= 1; s++)
                {
                    Panel("Tick", line, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(s * ScaleLine * 0.5f, 0f), new Vector2(2f, s == 0 ? 11f : 7f), new Color(0.98f, 0.9f, 0.7f, s == 0 ? 0.55f : 0.3f));
                }
                _weights[i] = Diamond("Weight_" + i, line, 12f, BrassDim);
                _weightImgs[i] = _weights[i].GetComponent<Image>();
                _shown[i] = _goal[i] = 50f;
            }
        }

        private void BuildCard(Action<bool> onChoose)
        {
            RectTransform card = Panel("DecreeCard", Root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 64f), new Vector2(1080f, 372f), CardBg);
            _card = card.gameObject;

            Panel("RuleTop", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(-40f, 1.5f), new Color(0.93f, 0.76f, 0.40f, 0.7f));
            Panel("RuleBottom", card, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-40f, 1.5f), new Color(0.93f, 0.76f, 0.40f, 0.5f));
            RectTransform orn = Diamond("Ornament", card, 10f, Brass);
            orn.anchorMin = orn.anchorMax = new Vector2(0.5f, 1f);
            orn.anchoredPosition = new Vector2(0f, -10f);

            _cardCounter = Text("Counter", card, "", 17f, FontStyles.Normal, BrassDim, TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -22f), new Vector2(300f, 26f));
            _cardCounter.characterSpacing = 6f;
            _cardPetitioner = Text("Petitioner", card, "", 19f, FontStyles.Italic, CreamDim, TextAlignmentOptions.Right,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -22f), new Vector2(620f, 26f));
            _cardTitle = Text("Title", card, "", 28f, FontStyles.Normal, Brass, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(980f, 40f));
            _cardTitle.characterSpacing = 5f;
            _cardBody = Text("Body", card, "", 24f, FontStyles.Normal, Cream, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(960f, 110f));
            _cardBody.lineSpacing = 8f;

            Panel("Divider", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1.5f, 104f), new Color(0.93f, 0.76f, 0.40f, 0.35f));

            BuildOption(card, -1, onChoose, out _optA, out _optAWhat);
            BuildOption(card, 1, onChoose, out _optB, out _optBWhat);
            _card.SetActive(false);
        }

        private void BuildOption(RectTransform card, int side, Action<bool> onChoose, out TextMeshProUGUI label, out TextMeshProUGUI what)
        {
            bool isA = side < 0;
            Button btn = TrainingHUDBuilder.CreateButton(isA ? "OptionA" : "OptionB", card, "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(side * 262f, 26f), new Vector2(490f, 112f), new Color(0.98f, 0.9f, 0.7f, 0.11f),
                onChoose != null ? (Action)(() => onChoose(isA)) : null);
            // Fare üstüne gelince zemin hafifçe açılır (durgunken neredeyse görünmez)
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(1f, 1f, 1f, 0.35f);
            cb.highlightedColor = new Color(1f, 1f, 1f, 1f);
            cb.selectedColor = new Color(1f, 1f, 1f, 0.35f);
            cb.pressedColor = new Color(1f, 1f, 1f, 1f);
            btn.colors = cb;
            TextMeshProUGUI builtIn = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (builtIn != null) builtIn.gameObject.SetActive(false);

            RectTransform rt = btn.GetComponent<RectTransform>();
            label = Text("Label", rt, "", 23f, FontStyles.Normal, Cream, TextAlignmentOptions.Center,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(-24f, 62f));
            label.lineSpacing = 4f;
            what = Text("Consequence", rt, "", 18f, FontStyles.Italic, BrassDim, TextAlignmentOptions.Center,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-24f, 30f));
        }

        private void BuildFight(int parryCount)
        {
            RectTransform root = new GameObject("FightCue", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(Root, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 60f);
            root.sizeDelta = new Vector2(900f, 140f);
            _fight = root.gameObject;

            _fightCue = Text("Cue", root, "", 24f, FontStyles.Normal, Cream, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(900f, 34f));
            _fightCue.outlineWidth = 0.15f;
            _fightCue.outlineColor = new Color32(20, 12, 6, 170);

            // Sol / ön / sağ: hamlenin geldiği yön
            RectTransform line = Panel("ThreatLine", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 66f), new Vector2(260f, 2f), Ink);
            for (int i = 0; i < 3; i++)
            {
                _threat[i] = Diamond("Threat_" + i, line, 12f, PipEmpty);
                _threat[i].anchoredPosition = new Vector2((i - 1) * 110f, 0f);
                _threatImg[i] = _threat[i].GetComponent<Image>();
            }

            // Savuşturma sırası (solda) ve kese (sağda)
            int n = Mathf.Max(1, parryCount);
            _parryPips = new Image[n];
            for (int i = 0; i < n; i++)
            {
                RectTransform pip = Diamond("Pip_" + i, root, 9f, PipEmpty);
                pip.anchorMin = pip.anchorMax = new Vector2(0.5f, 0f);
                pip.anchoredPosition = new Vector2(-150f - (n - 1 - i) * 20f, 28f);
                _parryPips[i] = pip.GetComponent<Image>();
            }
            TextMeshProUGUI kese = Text("PurseLabel", root, "kese", 17f, FontStyles.Italic, CreamDim, TextAlignmentOptions.Right,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1f, 0.5f), new Vector2(118f, 28f), new Vector2(80f, 24f));
            kese.outlineWidth = 0.12f;
            kese.outlineColor = new Color32(20, 12, 6, 160);
            _coins = new Image[CoinCount];
            for (int i = 0; i < CoinCount; i++)
            {
                RectTransform c = Panel("Coin_" + i, root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                    new Vector2(134f + i * 17f, 28f), new Vector2(11f, 11f), Brass);
                _coins[i] = c.GetComponent<Image>();
            }
            _fight.SetActive(false);
        }

        private void BuildToast()
        {
            RectTransform t = new GameObject("Toast", typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(Root, false);
            t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.5f);
            t.pivot = new Vector2(0.5f, 0.5f);
            t.anchoredPosition = new Vector2(0f, 190f);
            t.sizeDelta = new Vector2(1100f, 110f);
            _toastGroup = t.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;
            _toastTitle = Text("ToastTitle", t, "", 32f, FontStyles.Italic | FontStyles.Bold, Brass, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1000f, 46f));
            _toastTitle.outlineWidth = 0.16f;
            _toastTitle.outlineColor = new Color32(20, 12, 6, 190);
            _toastSub = Text("ToastSub", t, "", 22f, FontStyles.Italic, new Color(0.98f, 0.94f, 0.84f, 0.92f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(1000f, 56f));
            _toastSub.outlineWidth = 0.14f;
            _toastSub.outlineColor = new Color32(20, 12, 6, 170);
        }

        private void BuildCaption()
        {
            _captionTitle = Text("CaptionTitle", Root, "", 44f, FontStyles.Italic, Cream, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(1400f, 70f));
            _captionTitle.outlineWidth = 0.14f;
            _captionTitle.outlineColor = new Color32(20, 12, 6, 200);
            _captionLine = Text("CaptionLine", Root, "", 26f, FontStyles.Normal, new Color(0.98f, 0.94f, 0.84f, 0.95f), TextAlignmentOptions.Top,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, 28f), new Vector2(1300f, 200f));
            _captionLine.lineSpacing = 8f;
            _captionLine.outlineWidth = 0.14f;
            _captionLine.outlineColor = new Color32(20, 12, 6, 190);
            _captionTitle.alpha = 0f;
            _captionLine.alpha = 0f;
        }

        // ------------------------------------------------------------------
        // Genel
        // ------------------------------------------------------------------
        public void SetCrosshair(bool on)
        {
            if (_dot != null) _dot.enabled = on;
        }

        public void SetPrompt(string text)
        {
            if (_prompt == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show && _prompt.text != text) _prompt.text = text;
            if (_prompt.gameObject.activeSelf != show) _prompt.gameObject.SetActive(show);
        }

        public void SetControls(string text)
        {
            if (_controls != null && _controls.text != text) _controls.text = text ?? string.Empty;
        }

        /// <summary>Altyazının alttan yüksekliği: Divan'da ferman kartının üstüne (452), kavgada savunma işaretlerinin üstüne (210),
        /// çarşıda normal yerine (100) çıkar.</summary>
        public void SetSubtitleY(float y)
        {
            if (_subtitlePanel != null) _subtitlePanel.anchoredPosition = new Vector2(0f, y);
        }

        public void ShowSubtitle(string text, float seconds)
        {
            if (_subtitleText == null) return;
            _subtitleText.text = text;
            _subtitlePanel.gameObject.SetActive(true);
            _subtitleTimer = seconds;
        }

        public void HideSubtitle()
        {
            _subtitleTimer = 0f;
            if (_subtitlePanel != null) _subtitlePanel.gameObject.SetActive(false);
        }

        public void SetFadeImmediate(float a)
        {
            _fadeAlpha = _fadeTarget = Mathf.Clamp01(a);
            if (_fade != null) _fade.color = new Color(0f, 0f, 0f, _fadeAlpha);
        }

        public void FadeTo(float target, float seconds)
        {
            _fadeTarget = Mathf.Clamp01(target);
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / Mathf.Max(0.05f, seconds);
        }

        public void Flash(float alpha)
        {
            _flashAlpha = Mathf.Max(_flashAlpha, alpha);
        }

        public void ShowToast(string title, string sub, Color color, float duration = 2.2f)
        {
            if (_toastTitle == null) return;
            _toastTitle.text = title ?? string.Empty;
            _toastTitle.color = color;
            _toastSub.text = sub ?? string.Empty;
            _toastDuration = Mathf.Max(0.5f, duration);
            _toastTimer = _toastDuration;
            _toastGroup.alpha = 0f;
        }

        public static Color GoodColor => Brass;
        public static Color BadColor => new Color(0.88f, 0.66f, 0.56f, 1f);

        public void ShowCaption(string title, string line)
        {
            if (_captionTitle == null) return;
            _captionTitle.text = title ?? string.Empty;
            _captionLine.text = line ?? string.Empty;
            _captionTarget = 1f;
        }

        public void HideCaption()
        {
            _captionTarget = 0f;
        }

        // ------------------------------------------------------------------
        // Ferman kartı
        // ------------------------------------------------------------------
        public void SetCardVisible(bool on)
        {
            if (_card != null) _card.SetActive(on);
        }

        public void SetDecree(string counter, string petitioner, string title, string body,
            string optionA, string optionAWhat, string optionB, string optionBWhat)
        {
            _cardCounter.text = counter;
            _cardPetitioner.text = petitioner;
            _cardTitle.text = title;
            _cardBody.text = body;
            _optA.text = optionA;
            _optAWhat.text = optionAWhat;
            _optB.text = optionB;
            _optBWhat.text = optionBWhat;
        }

        // ------------------------------------------------------------------
        // Terazi
        // ------------------------------------------------------------------
        public void SetScalesVisible(bool on)
        {
            _scalesTarget = on ? 1f : 0f;
        }

        public void SetScales(int people, int army, int treasury, bool instant)
        {
            int[] v = { people, army, treasury };
            for (int i = 0; i < 3; i++)
            {
                if (!instant && Mathf.Abs(v[i] - _goal[i]) > 0.5f) _pulse[i] = 1f;
                _goal[i] = v[i];
                if (instant) _shown[i] = v[i];
            }
        }

        // ------------------------------------------------------------------
        // Yankesici savunması
        // ------------------------------------------------------------------
        public void SetFightVisible(bool on)
        {
            if (_fight != null) _fight.SetActive(on);
        }

        public void SetFightCue(string text, bool urgent)
        {
            if (_fightCue == null) return;
            _fightCue.text = text ?? string.Empty;
            _fightCue.color = urgent ? new Color(1f, 0.9f, 0.68f, 1f) : CreamDim;
        }

        /// <summary>dir: 0 sol, 1 ön, 2 sağ, -1 yok. progress 0..1 (hamle yaklaştıkça baklava büyür ve açılır).</summary>
        public void SetThreat(int dir, float progress)
        {
            for (int i = 0; i < 3; i++)
            {
                if (_threat[i] == null) continue;
                bool active = i == dir;
                float p = active ? Mathf.Clamp01(progress) : 0f;
                float s = active ? 14f + 14f * p : 10f;
                _threat[i].sizeDelta = new Vector2(s, s);
                _threatImg[i].color = active ? Color.Lerp(BrassDim, new Color(1f, 0.9f, 0.66f, 1f), p) : PipEmpty;
            }
        }

        /// <summary>state: 0 boş, 1 savuşturuldu, 2 kaptırıldı, 3 sıradaki.</summary>
        public void SetParryPip(int index, int state)
        {
            if (_parryPips == null || index < 0 || index >= _parryPips.Length) return;
            Image img = _parryPips[index];
            switch (state)
            {
                case 1: img.color = Brass; img.rectTransform.sizeDelta = new Vector2(12f, 12f); break;
                case 2: img.color = MissDark; img.rectTransform.sizeDelta = new Vector2(10f, 10f); break;
                case 3: img.color = new Color(0.98f, 0.94f, 0.84f, 0.55f); img.rectTransform.sizeDelta = new Vector2(11f, 11f); break;
                default: img.color = PipEmpty; img.rectTransform.sizeDelta = new Vector2(9f, 9f); break;
            }
        }

        public void ResetParryPips()
        {
            if (_parryPips == null) return;
            for (int i = 0; i < _parryPips.Length; i++) SetParryPip(i, 0);
        }

        /// <summary>Kesedeki akçe (100 akçe = 5 sikke).</summary>
        public void SetPurse(int coins, int max)
        {
            if (_coins == null) return;
            int lit = Mathf.Clamp(Mathf.CeilToInt(CoinCount * (float)coins / Mathf.Max(1, max)), 0, CoinCount);
            for (int i = 0; i < CoinCount; i++)
            {
                _coins[i].color = i < lit ? Brass : new Color(0.98f, 0.94f, 0.84f, 0.14f);
            }
        }

        // ------------------------------------------------------------------
        public void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                if (_subtitleTimer <= 0f) _subtitlePanel.gameObject.SetActive(false);
            }

            if (_fade != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fade.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }

            if (_flash != null && _flashAlpha > 0f)
            {
                _flashAlpha = Mathf.MoveTowards(_flashAlpha, 0f, dt * 0.9f);
                _flash.color = new Color(0.35f, 0.06f, 0.03f, _flashAlpha);
            }

            if (_toastGroup != null)
            {
                if (_toastTimer > 0f)
                {
                    _toastTimer -= dt;
                    float elapsed = _toastDuration - _toastTimer;
                    _toastGroup.alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.15f), Mathf.Clamp01(_toastTimer / 0.6f));
                }
                else if (_toastGroup.alpha > 0f)
                {
                    _toastGroup.alpha = 0f;
                }
            }

            if (_captionTitle != null && !Mathf.Approximately(_captionAlpha, _captionTarget))
            {
                _captionAlpha = Mathf.MoveTowards(_captionAlpha, _captionTarget, dt * 1.2f);
                _captionTitle.alpha = _captionAlpha;
                _captionLine.alpha = _captionAlpha;
            }

            if (_scalesGroup != null)
            {
                if (!Mathf.Approximately(_scalesAlpha, _scalesTarget))
                {
                    _scalesAlpha = Mathf.MoveTowards(_scalesAlpha, _scalesTarget, dt * 1.5f);
                    _scalesGroup.alpha = _scalesAlpha;
                }
                for (int i = 0; i < 3; i++)
                {
                    if (_weights[i] == null) continue;
                    _shown[i] = Mathf.MoveTowards(_shown[i], _goal[i], dt * 22f);
                    if (_pulse[i] > 0f) _pulse[i] = Mathf.Max(0f, _pulse[i] - dt * 0.7f);
                    float x = (Mathf.Clamp(_shown[i], 0f, 100f) - 50f) / 50f * ScaleLine * 0.5f;
                    _weights[i].anchoredPosition = new Vector2(x, 0f);
                    float s = 12f + 6f * _pulse[i];
                    _weights[i].sizeDelta = new Vector2(s, s);
                    _weightImgs[i].color = Color.Lerp(BrassDim, new Color(1f, 0.92f, 0.7f, 1f), _pulse[i]);
                }
            }
        }

        // ------------------------------------------------------------------
        private static RectTransform Panel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            RectTransform rt = TrainingHUDBuilder.CreatePanel(name, parent, aMin, aMax, pivot, pos, size, color);
            rt.GetComponent<Image>().raycastTarget = false;
            return rt;
        }

        private static RectTransform Diamond(string name, Transform parent, float size, Color color)
        {
            RectTransform rt = Panel(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), color);
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            return rt;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, string content, float size, FontStyles style, Color color,
            TextAlignmentOptions align, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta)
        {
            TextMeshProUGUI t = TrainingHUDBuilder.CreateText(name, parent, content, size, style, color, align, aMin, aMax, pivot, pos, sizeDelta);
            TrainingVisualUtils.EnsureTurkishFontSupport(t);
            return t;
        }
    }
}
