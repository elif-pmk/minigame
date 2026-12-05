using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.SageTea
{
    /// <summary>
    /// Adaçayı arayüzü: nişan noktası, etkileşim istemi + basılı tutma çubuğu, üst ortada ilerleme göstergesi
    /// (su ısınıyor / demleniyor / fincan doluyor), altyazı, banner, ekran kararması ve ara yazı.
    /// MonoBehaviour değildir; manager oluşturur ve Tick ile günceller.
    /// </summary>
    public class SageTeaHud
    {
        private Canvas _canvas;
        private TextMeshProUGUI _promptText;
        private GameObject _holdRoot;
        private RectTransform _holdFill;
        private GameObject _gaugeRoot;
        private TextMeshProUGUI _gaugeLabel;
        private RectTransform _gaugeFill;
        private Image _gaugeFillImage;
        private TextMeshProUGUI _bannerText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private Image _fadeImage;
        private TextMeshProUGUI _captionText;

        private float _subtitleTimer;
        private float _bannerTimer;
        private float _bannerDuration = 1f;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;

        public bool IsFading => !Mathf.Approximately(_fadeAlpha, _fadeTarget);

        public void Build()
        {
            GameObject canvasGo = new GameObject("SageTea_HUD_Canvas");
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvasGo.GetComponent<RectTransform>();

            // Nişan noktası
            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.7f));
            dot.GetComponent<Image>().raycastTarget = false;

            // Etkileşim istemi
            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", root, "", 36f, FontStyles.Bold, new Color(1f, 0.95f, 0.7f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(900f, 60f));
            _promptText.gameObject.SetActive(false);

            // Basılı tutma çubuğu (istemin altında)
            RectTransform holdBg = TrainingHUDBuilder.CreatePanel(
                "HoldBarBg", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -152f), new Vector2(320f, 14f), new Color(0.06f, 0.07f, 0.10f, 0.85f));
            holdBg.GetComponent<Image>().raycastTarget = false;
            _holdRoot = holdBg.gameObject;
            _holdFill = TrainingHUDBuilder.CreatePanel(
                "HoldFill", holdBg,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.98f, 0.78f, 0.36f, 0.95f));
            _holdFill.GetComponent<Image>().raycastTarget = false;
            _holdRoot.SetActive(false);

            BuildGauge(root);

            // Kontrol ipucu
            TrainingHUDBuilder.CreateText(
                "ControlsHint", root,
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  E / X: Al, Konuş (bazılarında basılı tut)  •  H / Menu: Nasıl oynanır  •  Tab / View: Çıkış",
                22f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.82f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(1600f, 40f));

            // Banner
            _bannerText = TrainingHUDBuilder.CreateText(
                "BannerText", root, "", 52f, FontStyles.Bold, Color.white,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 230f), new Vector2(1500f, 120f));
            _bannerText.alpha = 0f;

            // Altyazı
            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 100f), new Vector2(1300f, 150f), new Color(0f, 0f, 0f, 0.66f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 34f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(24f, 8f, 24f, 8f);
            _subtitlePanel.SetActive(false);

            // Ekran kararması ve ara yazı (en üstte)
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;

            _captionText = TrainingHUDBuilder.CreateText(
                "CaptionText", root, "", 40f, FontStyles.Italic, new Color(0.95f, 0.90f, 0.80f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1400f, 300f));
            _captionText.alpha = 0f;
        }

        private void BuildGauge(RectTransform root)
        {
            _gaugeRoot = new GameObject("GaugeRoot", typeof(RectTransform));
            RectTransform rt = _gaugeRoot.GetComponent<RectTransform>();
            rt.SetParent(root, false);
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -26f);
            rt.sizeDelta = new Vector2(460f, 84f);

            _gaugeLabel = TrainingHUDBuilder.CreateText(
                "GaugeLabel", rt, "", 30f, FontStyles.Bold, new Color(1f, 0.93f, 0.78f, 1f),
                TextAlignmentOptions.Top,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 44f));

            RectTransform bg = TrainingHUDBuilder.CreatePanel(
                "GaugeBg", rt,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(0f, 22f), new Color(0.06f, 0.07f, 0.10f, 0.85f));
            bg.GetComponent<Image>().raycastTarget = false;

            _gaugeFill = TrainingHUDBuilder.CreatePanel(
                "GaugeFill", bg,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.85f, 0.62f, 0.25f, 0.95f));
            _gaugeFillImage = _gaugeFill.GetComponent<Image>();
            _gaugeFillImage.raycastTarget = false;

            _gaugeRoot.SetActive(false);
        }

        // ---------------- Genel arayüz ----------------

        /// <summary>Boş ya da null metin istemi gizler.</summary>
        public void SetPrompt(string text)
        {
            if (_promptText == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (_promptText.gameObject.activeSelf != show) _promptText.gameObject.SetActive(show);
            if (show && _promptText.text != text) _promptText.text = text;
        }

        /// <summary>Basılı tutma çubuğu; negatif değer gizler.</summary>
        public void SetHold(float value01)
        {
            if (_holdRoot == null) return;
            bool show = value01 >= 0f;
            if (_holdRoot.activeSelf != show) _holdRoot.SetActive(show);
            if (!show) return;
            _holdFill.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
            _holdFill.offsetMin = new Vector2(2f, 2f);
            _holdFill.offsetMax = new Vector2(-2f, -2f);
        }

        public void SetGauge(string label, float value01, Color color)
        {
            if (_gaugeRoot == null) return;
            if (!_gaugeRoot.activeSelf) _gaugeRoot.SetActive(true);
            if (_gaugeLabel.text != label) _gaugeLabel.text = label;
            _gaugeFill.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
            _gaugeFill.offsetMin = new Vector2(3f, 3f);
            _gaugeFill.offsetMax = new Vector2(-3f, -3f);
            _gaugeFillImage.color = color;
        }

        public void HideGauge()
        {
            if (_gaugeRoot != null && _gaugeRoot.activeSelf) _gaugeRoot.SetActive(false);
        }

        /// <summary>speakerTag: "&lt;color=…&gt;&lt;b&gt;Ad&lt;/b&gt;&lt;/color&gt;\n" biçiminde konuşmacı etiketi (boş olabilir).</summary>
        public void ShowSubtitle(string speakerTag, string line, float seconds)
        {
            if (_subtitleText == null) return;
            _subtitleText.text = (speakerTag ?? string.Empty) + line;
            _subtitlePanel.SetActive(true);
            _subtitleTimer = seconds;
        }

        public void HideSubtitle()
        {
            _subtitleTimer = 0f;
            if (_subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        public void ShowBanner(string text, Color color, float seconds)
        {
            if (_bannerText == null) return;
            _bannerText.text = text;
            _bannerText.color = color;
            _bannerText.alpha = 1f;
            _bannerTimer = seconds;
            _bannerDuration = Mathf.Max(0.1f, seconds);
        }

        public void SetFadeImmediate(float alpha)
        {
            _fadeAlpha = _fadeTarget = Mathf.Clamp01(alpha);
            if (_fadeImage != null) _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
        }

        public void FadeTo(float targetAlpha, float seconds)
        {
            _fadeTarget = Mathf.Clamp01(targetAlpha);
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / Mathf.Max(0.05f, seconds);
        }

        public void SetCaption(string text, float alpha01)
        {
            if (_captionText == null) return;
            if (text != null) _captionText.text = text;
            _captionText.alpha = Mathf.Clamp01(alpha01);
        }

        public void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                if (_subtitleTimer <= 0f && _subtitlePanel != null) _subtitlePanel.SetActive(false);
            }

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= dt;
                _bannerText.alpha = Mathf.Clamp01(_bannerTimer / Mathf.Min(0.6f, _bannerDuration));
            }

            if (_fadeImage != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }
        }
    }
}
