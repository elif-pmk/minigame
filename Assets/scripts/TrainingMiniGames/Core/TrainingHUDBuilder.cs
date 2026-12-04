using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TrainingMiniGames.Core
{
    public class TrainingHUDRefs
    {
        public Canvas Canvas;
        public RectTransform RootRect;
        public TextMeshProUGUI TitleText;
        public TextMeshProUGUI ScoreText;
        public TextMeshProUGUI AttemptsText;
        public TextMeshProUGUI FeedbackTitleText;
        public TextMeshProUGUI FeedbackSubtitleText;
        public CanvasGroup FeedbackGroup;
        public TextMeshProUGUI ControlsHintText;
        public TextMeshProUGUI HistoryText;

        public GameObject SummaryPanel;
        public TextMeshProUGUI SummaryTitleText;
        public TextMeshProUGUI SummaryScoreText;
        public TextMeshProUGUI SummaryDetailsText;
        public Button SummaryRestartButton;
        public Button SummarySwitchButton;
        public Button TopRestartButton;
        public Button TopSwitchButton;
    }

    public static class TrainingHUDBuilder
    {
        public static TrainingHUDRefs BuildHUD(
            string title,
            string controlsHint,
            string switchSceneLabel,
            Action onRestart,
            Action onSwitchScene)
        {
            EnsureEventSystem();

            GameObject canvasGo = new GameObject("Training_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            RectTransform rootRect = canvasGo.GetComponent<RectTransform>();
            var refs = new TrainingHUDRefs
            {
                Canvas = canvas,
                RootRect = rootRect
            };

            // Üst Bilgi Çubuğu
            RectTransform topBar = CreatePanel(
                "TopBar",
                rootRect,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -18f),
                new Vector2(-40f, 88f),
                new Color(0.08f, 0.09f, 0.12f, 0.84f));

            refs.TitleText = CreateText(
                "TitleText",
                topBar,
                title,
                30f,
                FontStyles.Bold,
                new Color(0.96f, 0.85f, 0.52f, 1f),
                TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(26f, 12f),
                new Vector2(560f, 44f));

            refs.HistoryText = CreateText(
                "HistoryText",
                topBar,
                "Atış Geçmişi: -",
                19f,
                FontStyles.Normal,
                new Color(0.76f, 0.80f, 0.88f, 1f),
                TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(26f, -20f),
                new Vector2(680f, 30f));

            refs.ScoreText = CreateText(
                "ScoreText",
                topBar,
                "Puan: 0 / 50",
                32f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f),
                new Vector2(380f, 44f));

            refs.AttemptsText = CreateText(
                "AttemptsText",
                topBar,
                "Kalan: 5",
                21f,
                FontStyles.Normal,
                new Color(0.84f, 0.88f, 0.95f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f),
                new Vector2(360f, 30f));

            refs.TopRestartButton = CreateButton(
                "TopRestartBtn",
                topBar,
                "Yeniden [R]",
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-280f, 0f),
                new Vector2(160f, 48f),
                new Color(0.22f, 0.27f, 0.36f, 0.95f),
                onRestart);

            refs.TopSwitchButton = CreateButton(
                "TopSwitchBtn",
                topBar,
                switchSceneLabel,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-24f, 0f),
                new Vector2(240f, 48f),
                new Color(0.52f, 0.34f, 0.16f, 0.95f),
                onSwitchScene);

            // Orta Geri Bildirim Banner'ı (Vuruş / Kasıtlı Iskalama Mesajı)
            RectTransform feedbackPanel = CreatePanel(
                "FeedbackBanner",
                rootRect,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -124f),
                new Vector2(820f, 118f),
                new Color(0.06f, 0.07f, 0.10f, 0.78f));

            refs.FeedbackGroup = feedbackPanel.gameObject.AddComponent<CanvasGroup>();
            refs.FeedbackGroup.alpha = 0f;
            refs.FeedbackGroup.blocksRaycasts = false;

            refs.FeedbackTitleText = CreateText(
                "FeedbackTitle",
                feedbackPanel,
                "",
                38f,
                FontStyles.Bold,
                new Color(1f, 0.82f, 0.35f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -14f),
                new Vector2(780f, 48f));

            refs.FeedbackSubtitleText = CreateText(
                "FeedbackSubtitle",
                feedbackPanel,
                "",
                22f,
                FontStyles.Italic,
                new Color(0.95f, 0.72f, 0.65f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 14f),
                new Vector2(780f, 44f));

            // Alt Kontrol İpucu Çubuğu
            RectTransform bottomBar = CreatePanel(
                "ControlsHintBar",
                rootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 16f),
                new Vector2(1140f, 46f),
                new Color(0.08f, 0.09f, 0.12f, 0.78f));

            refs.ControlsHintText = CreateText(
                "ControlsHintText",
                bottomBar,
                controlsHint,
                20f,
                FontStyles.Normal,
                new Color(0.88f, 0.90f, 0.95f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(1100f, 38f));

            // Tur Sonu Özet Paneli
            RectTransform summaryBg = CreatePanel(
                "SummaryOverlay",
                rootRect,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.03f, 0.04f, 0.06f, 0.72f));

            RectTransform summaryCard = CreatePanel(
                "SummaryCard",
                summaryBg,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(760f, 440f),
                new Color(0.11f, 0.13f, 0.18f, 0.97f));

            refs.SummaryTitleText = CreateText(
                "SummaryTitle",
                summaryCard,
                "İdman Tamamlandı",
                38f,
                FontStyles.Bold,
                new Color(0.97f, 0.83f, 0.45f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -30f),
                new Vector2(700f, 52f));

            refs.SummaryScoreText = CreateText(
                "SummaryScore",
                summaryCard,
                "0 / 50",
                48f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -96f),
                new Vector2(700f, 64f));

            refs.SummaryDetailsText = CreateText(
                "SummaryDetails",
                summaryCard,
                "",
                22f,
                FontStyles.Normal,
                new Color(0.84f, 0.87f, 0.93f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -14f),
                new Vector2(680f, 150f));

            refs.SummaryRestartButton = CreateButton(
                "SummaryRestartBtn",
                summaryCard,
                "Tekrar Dene [R]",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(-155f, 34f),
                new Vector2(260f, 58f),
                new Color(0.20f, 0.50f, 0.34f, 1f),
                onRestart);

            refs.SummarySwitchButton = CreateButton(
                "SummarySwitchBtn",
                summaryCard,
                switchSceneLabel,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(155f, 34f),
                new Vector2(260f, 58f),
                new Color(0.58f, 0.36f, 0.16f, 1f),
                onSwitchScene);

            refs.SummaryPanel = summaryBg.gameObject;
            refs.SummaryPanel.SetActive(false);

            return refs;
        }

        public static void EnsureEventSystem()
        {
            EventSystem existing = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (existing != null)
            {
                if (existing.GetComponent<InputSystemUIInputModule>() == null)
                {
                    existing.gameObject.AddComponent<InputSystemUIInputModule>();
                }
                return;
            }

            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        public static RectTransform CreatePanel(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Image img = go.AddComponent<Image>();
            img.color = color;
            return rt;
        }

        public static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            string content,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            TrainingVisualUtils.EnsureTurkishFontSupport(tmp);
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button CreateButton(
            string name,
            Transform parent,
            string label,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            Color backgroundColor,
            Action onClick)
        {
            RectTransform rt = CreatePanel(
                name,
                parent,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPos,
                sizeDelta,
                backgroundColor);

            Button btn = rt.gameObject.AddComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = colors;

            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            CreateText(
                "Label",
                rt,
                label,
                21f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);

            return btn;
        }
    }
}
