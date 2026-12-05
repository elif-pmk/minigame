using System;
using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// Final sahnesinin tüm arayüz katmanları:
    /// - Nişan noktası, etkileşim ipucu, altyazı kutusu
    /// - Ekran kenar kararması (stres/baskı vinyeti)
    /// - Kurumsal plaza soru penceresi (4 seçenekli — fare, 1-4 tuşları veya oyun kolu)
    /// - Her sorudan sonra ekrana yığılan ailevi/kişisel sıkıntılar + iş bildirimleri
    /// - Zaman atlaması kartı ("600 yıl sonra…")
    /// - Gayipten gelen soru ("Şu an ne yapıyorsun?") ve 4 çıplak şık
    /// - Son vuruş ("Peki bunu neden yapıyorsun?") ve sakin kapanış ekranı
    /// </summary>
    public class FinalOfficeHud
    {
        private RectTransform _root;
        private Image _crosshair;
        private TextMeshProUGUI _promptText;
        private TextMeshProUGUI _controlsText;

        // Altyazı
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private TextMeshProUGUI _subtitleSkipHint;
        private float _subtitleTimer;

        // Stres vinyeti (4 kenar şeridi)
        private CanvasGroup _vignetteGroup;
        private float _vignetteAlpha;
        private float _vignetteTarget;
        private float _vignetteSpeed = 1f;

        // Kurumsal soru penceresi
        private RectTransform _corpRoot;
        private CanvasGroup _corpGroup;
        private TextMeshProUGUI _corpAppTitle;
        private TextMeshProUGUI _corpSender;
        private TextMeshProUGUI _corpBadge;
        private TextMeshProUGUI _corpQuestionText;
        private TextMeshProUGUI _corpHintText;
        private readonly Button[] _corpButtons = new Button[4];
        private readonly TextMeshProUGUI[] _corpButtonLabels = new TextMeshProUGUI[4];
        private Action<int> _corpCallback;
        private Vector2 _corpBasePos;
        private float _corpShakeTimer;

        // Üst üste yığılan iş + ailevi/kişisel bildirimler
        private RectTransform _toastContainer;
        private readonly List<GameObject> _activeToasts = new List<GameObject>();

        // Karartma perdesi
        private Image _fadeImage;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;

        // Ara yazı kartı ("600 yıl sonra…")
        private TextMeshProUGUI _cardTitle;
        private TextMeshProUGUI _cardBody;
        private float _cardAlpha;
        private float _cardTarget;
        private float _cardSpeed = 1f;

        // Gayipten gelen soru & 4 çıplak şık (perdenin üstünde)
        private CanvasGroup _voidQuestionGroup;
        private TextMeshProUGUI _voidQuestionText;
        private CanvasGroup _voidOptionsGroup;
        private readonly Button[] _voidButtons = new Button[4];
        private readonly TextMeshProUGUI[] _voidButtonLabels = new TextMeshProUGUI[4];
        private Action<int> _voidCallback;

        // Son vuruş ("Peki bunu neden yapıyorsun?")
        private CanvasGroup _punchlineGroup;
        private TextMeshProUGUI _punchlineText;

        // Kapanış ("— SON —")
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

            BuildGameplayWidgets();
            BuildVignette();
            BuildCorporateModal();
            BuildToastContainer();
            BuildFadeAndCards();
            BuildVoidOverlay();
        }

        private void BuildGameplayWidgets()
        {
            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", _root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.6f));
            _crosshair = dot.GetComponent<Image>();
            _crosshair.raycastTarget = false;

            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", _root, "", 34f, FontStyles.Bold, new Color(0.95f, 0.96f, 1f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(760f, 60f));
            _promptText.gameObject.SetActive(false);

            _controlsText = TrainingHUDBuilder.CreateText(
                "ControlsHint", _root,
                "WASD: Yürü  •  Fare: Bak  •  E / X: Etkileşim  •  Tab / View: Çıkış",
                21f, FontStyles.Normal, new Color(0.88f, 0.91f, 0.96f, 0.72f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(1500f, 38f));

            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", _root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 88f), new Vector2(1340f, 156f), new Color(0.04f, 0.06f, 0.09f, 0.78f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;

            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 32f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 8f), new Vector2(-48f, -24f));

            _subtitleSkipHint = TrainingHUDBuilder.CreateText(
                "SubtitleSkipHint", subPanel, "", 16f, FontStyles.Italic, new Color(0.70f, 0.78f, 0.88f, 0.75f),
                TextAlignmentOptions.BottomRight,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(-18f, 8f), new Vector2(-36f, -12f));

            _subtitlePanel.SetActive(false);
        }

        private void BuildVignette()
        {
            GameObject vgGo = new GameObject("StressVignette");
            vgGo.transform.SetParent(_root, false);
            RectTransform rt = vgGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _vignetteGroup = vgGo.AddComponent<CanvasGroup>();
            _vignetteGroup.alpha = 0f;
            _vignetteGroup.blocksRaycasts = false;
            _vignetteGroup.interactable = false;

            Color edge = new Color(0.01f, 0.02f, 0.04f, 0.78f);
            MakeEdgeBar(rt, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 120f), edge);
            MakeEdgeBar(rt, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), edge);
            MakeEdgeBar(rt, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(160f, 0f), edge);
            MakeEdgeBar(rt, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(160f, 0f), edge);
        }

        private static void MakeEdgeBar(RectTransform parent, string name, Vector2 min, Vector2 max, Vector2 pivot, Vector2 size, Color color)
        {
            RectTransform bar = TrainingHUDBuilder.CreatePanel(name, parent, min, max, pivot, Vector2.zero, size, color);
            bar.GetComponent<Image>().raycastTarget = false;
        }

        private void BuildToastContainer()
        {
            // Bildirimler kurumsal pencerenin kenarlarında açıkça okunabilsin diye modal'ın üst katmanında durur (raycastTarget kapalı)
            GameObject go = new GameObject("NotificationsContainer");
            go.transform.SetParent(_root, false);
            _toastContainer = go.AddComponent<RectTransform>();
            _toastContainer.anchorMin = Vector2.zero;
            _toastContainer.anchorMax = Vector2.one;
            _toastContainer.offsetMin = Vector2.zero;
            _toastContainer.offsetMax = Vector2.zero;
        }

        private void BuildCorporateModal()
        {
            _corpBasePos = new Vector2(0f, 12f);
            _corpRoot = TrainingHUDBuilder.CreatePanel(
                "CorporateModal", _root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                _corpBasePos, new Vector2(880f, 540f), new Color(0.95f, 0.96f, 0.98f, 0.98f));

            _corpGroup = _corpRoot.gameObject.AddComponent<CanvasGroup>();

            // Üst kurumsal lacivert pencere başlığı
            RectTransform header = TrainingHUDBuilder.CreatePanel(
                "HeaderBar", _corpRoot,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 62f), new Color(0.11f, 0.21f, 0.36f, 1f));
            header.GetComponent<Image>().raycastTarget = false;

            _corpAppTitle = TrainingHUDBuilder.CreateText(
                "AppTitle", header, "Kurumsal Portal", 23f, FontStyles.Bold, Color.white,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 0f), new Vector2(0.75f, 1f), new Vector2(0f, 0.5f),
                new Vector2(24f, 0f), Vector2.zero);

            RectTransform badgeBg = TrainingHUDBuilder.CreatePanel(
                "BadgeBg", header,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-20f, 0f), new Vector2(122f, 34f), new Color(0.84f, 0.22f, 0.22f, 1f));
            badgeBg.GetComponent<Image>().raycastTarget = false;

            _corpBadge = TrainingHUDBuilder.CreateText(
                "BadgeText", badgeBg, "ACİL", 17f, FontStyles.Bold, Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);

            _corpSender = TrainingHUDBuilder.CreateText(
                "Sender", _corpRoot, "", 20f, FontStyles.Bold, new Color(0.24f, 0.32f, 0.44f, 1f),
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -80f), new Vector2(-60f, 34f));

            _corpQuestionText = TrainingHUDBuilder.CreateText(
                "QuestionBody", _corpRoot, "", 26f, FontStyles.Normal, new Color(0.11f, 0.13f, 0.17f, 1f),
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -124f), new Vector2(-60f, 180f));

            // 2x2 seçenek butonları
            Vector2[] btnPositions =
            {
                new Vector2(-208f, 130f),
                new Vector2(208f, 130f),
                new Vector2(-208f, 54f),
                new Vector2(208f, 54f)
            };

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Button btn = TrainingHUDBuilder.CreateButton(
                    "CorpOption_" + (i + 1), _corpRoot, "",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    btnPositions[i], new Vector2(394f, 60f),
                    new Color(0.16f, 0.28f, 0.46f, 1f),
                    () => SelectCorporateOption(idx));
                _corpButtons[i] = btn;
                _corpButtonLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (_corpButtonLabels[i] != null)
                {
                    _corpButtonLabels[i].fontSize = 21f;
                    _corpButtonLabels[i].fontStyle = FontStyles.Normal;
                }
            }

            _corpHintText = TrainingHUDBuilder.CreateText(
                "CorpHint", _corpRoot,
                "Yanıt seçin: [1-4] veya fare ile tıklayın",
                17f, FontStyles.Italic, new Color(0.42f, 0.47f, 0.55f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 12f), new Vector2(820f, 28f));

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

            _cardTitle = TrainingHUDBuilder.CreateText(
                "TimeJumpTitle", _root, "", 68f, FontStyles.Normal, new Color(0.94f, 0.95f, 0.98f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 24f), new Vector2(1500f, 110f));
            _cardTitle.characterSpacing = 6f;

            _cardBody = TrainingHUDBuilder.CreateText(
                "TimeJumpBody", _root, "", 30f, FontStyles.Italic, new Color(0.72f, 0.76f, 0.84f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -54f), new Vector2(1400f, 80f));

            _cardTitle.alpha = 0f;
            _cardBody.alpha = 0f;
        }

        private void BuildVoidOverlay()
        {
            // Gayipten gelen soru ("Şu an ne yapıyorsun?")
            GameObject qGo = new GameObject("VoidQuestionRoot");
            qGo.transform.SetParent(_root, false);
            RectTransform qRt = qGo.AddComponent<RectTransform>();
            qRt.anchorMin = Vector2.zero;
            qRt.anchorMax = Vector2.one;
            qRt.offsetMin = Vector2.zero;
            qRt.offsetMax = Vector2.zero;
            _voidQuestionGroup = qGo.AddComponent<CanvasGroup>();
            _voidQuestionGroup.alpha = 0f;
            _voidQuestionGroup.blocksRaycasts = false;

            _voidQuestionText = TrainingHUDBuilder.CreateText(
                "VoidQuestionText", qRt, FinalOfficeDialogueData.VoidQuestion,
                58f, FontStyles.Normal, new Color(0.96f, 0.96f, 0.98f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 185f), new Vector2(1400f, 100f));

            // 4 çıplak şık
            GameObject optGo = new GameObject("VoidOptionsRoot");
            optGo.transform.SetParent(_root, false);
            RectTransform optRt = optGo.AddComponent<RectTransform>();
            optRt.anchorMin = Vector2.zero;
            optRt.anchorMax = Vector2.one;
            optRt.offsetMin = Vector2.zero;
            optRt.offsetMax = Vector2.zero;
            _voidOptionsGroup = optGo.AddComponent<CanvasGroup>();
            _voidOptionsGroup.alpha = 0f;
            _voidOptionsGroup.interactable = false;
            _voidOptionsGroup.blocksRaycasts = false;

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Button btn = TrainingHUDBuilder.CreateButton(
                    "VoidOption_" + (i + 1), optRt,
                    (i + 1) + ".  " + FinalOfficeDialogueData.VoidOptions[i],
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 52f - i * 82f), new Vector2(560f, 64f),
                    new Color(0.11f, 0.12f, 0.15f, 0.86f),
                    () => SelectVoidOption(idx));

                ColorBlock cb = btn.colors;
                cb.normalColor = new Color(0.92f, 0.93f, 0.97f, 1f);
                cb.highlightedColor = new Color(1.35f, 1.32f, 1.20f, 1f);
                cb.pressedColor = new Color(0.75f, 0.75f, 0.80f, 1f);
                btn.colors = cb;

                _voidButtons[i] = btn;
                _voidButtonLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (_voidButtonLabels[i] != null)
                {
                    _voidButtonLabels[i].fontSize = 27f;
                    _voidButtonLabels[i].fontStyle = FontStyles.Normal;
                    _voidButtonLabels[i].color = new Color(0.94f, 0.94f, 0.96f, 1f);
                }
            }

            // Son vuruş ("Peki bunu neden yapıyorsun?")
            GameObject pGo = new GameObject("VoidPunchlineRoot");
            pGo.transform.SetParent(_root, false);
            RectTransform pRt = pGo.AddComponent<RectTransform>();
            pRt.anchorMin = Vector2.zero;
            pRt.anchorMax = Vector2.one;
            pRt.offsetMin = Vector2.zero;
            pRt.offsetMax = Vector2.zero;
            _punchlineGroup = pGo.AddComponent<CanvasGroup>();
            _punchlineGroup.alpha = 0f;
            _punchlineGroup.blocksRaycasts = false;

            _punchlineText = TrainingHUDBuilder.CreateText(
                "VoidPunchlineText", pRt, FinalOfficeDialogueData.VoidPunchline,
                62f, FontStyles.Normal, new Color(0.97f, 0.97f, 0.98f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1500f, 120f));

            // Kapanış ("— SON —")
            GameObject eGo = new GameObject("EndRoot");
            eGo.transform.SetParent(_root, false);
            RectTransform eRt = eGo.AddComponent<RectTransform>();
            eRt.anchorMin = Vector2.zero;
            eRt.anchorMax = Vector2.one;
            eRt.offsetMin = Vector2.zero;
            eRt.offsetMax = Vector2.zero;
            _endGroup = eGo.AddComponent<CanvasGroup>();
            _endGroup.alpha = 0f;
            _endGroup.blocksRaycasts = false;

            TextMeshProUGUI endTitle = TrainingHUDBuilder.CreateText(
                "EndTitle", eRt, "— SON —", 42f, FontStyles.Normal, new Color(0.85f, 0.86f, 0.90f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 16f), new Vector2(800f, 70f));
            endTitle.characterSpacing = 12f;

            _endHintText = TrainingHUDBuilder.CreateText(
                "EndHint", eRt, "[Enter / Tıkla] Ana Dünyaya Dön", 22f, FontStyles.Italic, new Color(0.60f, 0.63f, 0.70f, 0.9f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -54f), new Vector2(900f, 44f));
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
        // Kurumsal soru penceresi ve ailevi/iş bildirim baloncukları
        // ------------------------------------------------------------------

        public void ShowCorporateQuestion(CorporateQuestion q, Action<int> onChosen, bool shake)
        {
            _corpCallback = onChosen;
            _corpActive = true;
            _corpAppTitle.text = q.AppName;
            _corpSender.text = q.Sender;
            _corpBadge.text = q.Badge;
            _corpQuestionText.text = q.Prompt;

            string[] padLabels = { "Yukarı", "Sağ", "Aşağı", "Sol" };
            bool pad = GameInput.UsingGamepad;
            for (int i = 0; i < 4; i++)
            {
                bool has = q.Options != null && i < q.Options.Length;
                _corpButtons[i].gameObject.SetActive(has);
                _corpButtons[i].interactable = true;
                if (has && _corpButtonLabels[i] != null)
                {
                    string key = pad ? padLabels[i] : (i + 1).ToString();
                    _corpButtonLabels[i].text = "<size=76%><color=#9FC5F8>[" + key + "]</color></size>  " + q.Options[i];
                }
            }

            _corpHintText.text = GameInput.Hint(
                "Yanıt seçin: [1-4] veya fare ile tıklayın",
                "Yanıt seçin: Yön tuşları (Yukarı, Sağ, Aşağı, Sol)");

            _corpRoot.gameObject.SetActive(true);
            _corpGroup.alpha = 1f;
            if (shake) _corpShakeTimer = 0.22f;
        }

        public void HideCorporateQuestion()
        {
            _corpActive = false;
            _corpCallback = null;
            if (_corpRoot != null) _corpRoot.gameObject.SetActive(false);
        }

        /// <summary>
        /// Ekrana yeni bir iş ya da kişisel/ailevi telefon bildirimi ekler.
        /// Kişisel mesajlar sıcak koyu telefon kartı + yeşil/kehribar şeritle, cevapsız aramalar kızıl kartla belirir.
        /// </summary>
        public void SpawnNotificationToast(NotificationToast item, Vector2 anchoredPos)
        {
            if (_toastContainer == null) return;

            Color bgColor;
            Color accentColor;
            Color senderColor;
            Color bodyColor;
            string tagPrefix;

            switch (item.Kind)
            {
                case ToastKind.PersonalMessage:
                    bgColor = new Color(0.11f, 0.14f, 0.16f, 0.96f);
                    accentColor = new Color(0.24f, 0.78f, 0.48f, 1f); // Sıcak telefon mesajı yeşili
                    senderColor = new Color(0.56f, 0.94f, 0.72f, 1f);
                    bodyColor = new Color(0.95f, 0.96f, 0.97f, 1f);
                    tagPrefix = "[TELEFON] ";
                    break;
                case ToastKind.MissedCall:
                    bgColor = new Color(0.20f, 0.08f, 0.10f, 0.97f);
                    accentColor = new Color(0.95f, 0.30f, 0.30f, 1f);
                    senderColor = new Color(1.00f, 0.62f, 0.62f, 1f);
                    bodyColor = new Color(0.98f, 0.93f, 0.93f, 1f);
                    tagPrefix = "[ARAMA] ";
                    break;
                case ToastKind.CorporateUrgent:
                    bgColor = new Color(0.99f, 0.94f, 0.94f, 0.97f);
                    accentColor = new Color(0.84f, 0.20f, 0.20f, 1f);
                    senderColor = new Color(0.72f, 0.14f, 0.14f, 1f);
                    bodyColor = new Color(0.15f, 0.17f, 0.22f, 1f);
                    tagPrefix = "";
                    break;
                default:
                    bgColor = new Color(0.95f, 0.96f, 0.98f, 0.96f);
                    accentColor = new Color(0.16f, 0.34f, 0.58f, 1f);
                    senderColor = new Color(0.14f, 0.24f, 0.40f, 1f);
                    bodyColor = new Color(0.15f, 0.17f, 0.22f, 1f);
                    tagPrefix = "";
                    break;
            }

            RectTransform toast = TrainingHUDBuilder.CreatePanel(
                "Toast_" + _activeToasts.Count, _toastContainer,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                anchoredPos, new Vector2(445f, 126f), bgColor);
            toast.GetComponent<Image>().raycastTarget = false;

            RectTransform bar = TrainingHUDBuilder.CreatePanel(
                "ToastAccent", toast,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(9f, 0f), accentColor);
            bar.GetComponent<Image>().raycastTarget = false;

            TrainingHUDBuilder.CreateText(
                "ToastTitle", toast, tagPrefix + item.Sender, 17f, FontStyles.Bold, senderColor,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(12f, -12f), new Vector2(-38f, 26f));

            TrainingHUDBuilder.CreateText(
                "ToastBody", toast, item.Body, 18.5f, FontStyles.Normal, bodyColor,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(12f, -40f), new Vector2(-38f, 76f));

            _activeToasts.Add(toast.gameObject);
        }

        public void ClearSpamToasts()
        {
            for (int i = 0; i < _activeToasts.Count; i++)
            {
                if (_activeToasts[i] != null) UnityEngine.Object.Destroy(_activeToasts[i]);
            }
            _activeToasts.Clear();
        }

        // ------------------------------------------------------------------
        // Gayipten gelen soru, son vuruş ve kapanış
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
                    _voidButtonLabels[i].text = "<size=75%><color=#9AA4B8>" + key + ".</color></size>   " + FinalOfficeDialogueData.VoidOptions[i];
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

        public void SelectCorporateOption(int index)
        {
            if (!_corpActive) return;
            Action<int> cb = _corpCallback;
            _corpActive = false;
            _corpCallback = null;
            for (int i = 0; i < 4; i++)
            {
                if (_corpButtons[i] != null) _corpButtons[i].interactable = false;
            }
            cb?.Invoke(index);
        }

        public void SelectVoidOption(int index)
        {
            if (!_voidOptionsActive) return;
            Action<int> cb = _voidCallback;
            DisableVoidOptions();
            cb?.Invoke(index);
        }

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

            if (_corpShakeTimer > 0f && _corpRoot != null)
            {
                _corpShakeTimer -= dt;
                float amp = Mathf.Clamp01(_corpShakeTimer / 0.22f) * 9f;
                _corpRoot.anchoredPosition = _corpBasePos + new Vector2(
                    Mathf.Sin(Time.time * 75f) * amp,
                    Mathf.Cos(Time.time * 62f) * amp * 0.6f);
                if (_corpShakeTimer <= 0f)
                {
                    _corpRoot.anchoredPosition = _corpBasePos;
                }
            }
        }
    }
}
