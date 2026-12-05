using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.Stable
{
    /// <summary>
    /// Ahır arayüzü (görev ve sayaçlar ortak ObjectiveHUD'da): nişan noktası, etkileşim ipucu, küçük geri bildirim
    /// yazısı ("Doru seni sevdi"), konuşmacı adlı altyazı, banner, hüzünlü anlar için yumuşak vinyet ve ekran kararması.
    /// MonoBehaviour değildir; manager oluşturur ve Tick ile günceller.
    /// </summary>
    public class StableHud
    {
        private const float VignetteMaxAlpha = 0.7f;

        private Image _vignetteImage;
        private GameObject _promptPanel;
        private TextMeshProUGUI _promptText;
        private RectTransform _toastRect;
        private CanvasGroup _toastGroup;
        private TextMeshProUGUI _toastText;
        private TextMeshProUGUI _controlsText;
        private Image _fadeImage;
        private TextMeshProUGUI _bannerText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;

        private float _subtitleTimer;
        private float _bannerTimer;
        private float _bannerDuration = 1f;
        private float _toastTimer;
        private float _toastDuration = 1f;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;
        private float _vignetteCurrent;
        private float _vignetteTarget;
        private string _lastPrompt = "";

        public bool SubtitleVisible => _subtitleTimer > 0f;

        public void Build()
        {
            GameObject canvasGo = new GameObject("Stable_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvasGo.GetComponent<RectTransform>();

            BuildVignette(root);

            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), new Color(1f, 0.97f, 0.9f, 0.6f));
            dot.GetComponent<Image>().raycastTarget = false;

            // Gündüz sahnesinde okunaklı olsun diye yazılar yarı saydam koyu panellerin üstünde.
            RectTransform promptPanel = TrainingHUDBuilder.CreatePanel(
                "InteractPromptPanel", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(780f, 58f), new Color(0.06f, 0.04f, 0.02f, 0.55f));
            promptPanel.GetComponent<Image>().raycastTarget = false;
            _promptPanel = promptPanel.gameObject;
            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", promptPanel, "", 30f, FontStyles.Bold, new Color(1f, 0.95f, 0.82f, 1f),
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _promptPanel.SetActive(false);

            RectTransform toastPanel = TrainingHUDBuilder.CreatePanel(
                "ToastPanel", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 90f), new Vector2(560f, 50f), new Color(0.06f, 0.04f, 0.02f, 0.45f));
            toastPanel.GetComponent<Image>().raycastTarget = false;
            _toastRect = toastPanel;
            _toastGroup = toastPanel.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;
            _toastText = TrainingHUDBuilder.CreateText(
                "Toast", toastPanel, "", 28f, FontStyles.Bold | FontStyles.Italic, new Color(1f, 0.86f, 0.55f, 1f),
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);

            RectTransform controlsBar = TrainingHUDBuilder.CreatePanel(
                "ControlsHintBar", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(1500f, 40f), new Color(0.06f, 0.04f, 0.02f, 0.5f));
            controlsBar.GetComponent<Image>().raycastTarget = false;
            _controlsText = TrainingHUDBuilder.CreateText(
                "ControlsHint", controlsBar, "",
                19f, FontStyles.Normal, new Color(1f, 0.97f, 0.9f, 0.85f),
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);

            // Ekran kararması (bundan sonra eklenenler karartmanın üstünde kalır).
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;

            _bannerText = TrainingHUDBuilder.CreateText(
                "BannerText", root, "", 46f, FontStyles.Bold, Color.white,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 220f), new Vector2(1500f, 110f));
            _bannerText.alpha = 0f;

            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 70f), new Vector2(1300f, 140f), new Color(0.06f, 0.04f, 0.02f, 0.62f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 32f, FontStyles.Normal, new Color(0.98f, 0.95f, 0.9f, 1f),
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(24f, 8f, 24f, 8f);
            _subtitlePanel.SetActive(false);
        }

        private void BuildVignette(RectTransform root)
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1.35f, d));
                    pixels[y * size + x] = new Color32(18, 12, 8, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            RectTransform rt = TrainingHUDBuilder.CreatePanel(
                "Vignette", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.white);
            _vignetteImage = rt.GetComponent<Image>();
            _vignetteImage.sprite = sprite;
            _vignetteImage.type = Image.Type.Simple;
            _vignetteImage.raycastTarget = false;
            _vignetteImage.color = new Color(1f, 1f, 1f, 0f);
        }

        // ---------------- Genel arayüz ----------------

        /// <summary>Boş ya da null ise ipucu gizlenir.</summary>
        public void SetPrompt(string text)
        {
            if (_promptText == null || _promptPanel == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (_promptPanel.activeSelf != show) _promptPanel.SetActive(show);
            if (show && text != _lastPrompt)
            {
                _lastPrompt = text;
                _promptText.text = text;
            }
        }

        public void SetControls(string text)
        {
            if (_controlsText != null && _controlsText.text != text) _controlsText.text = text;
        }

        /// <summary>Ekranın ortasının biraz üstünde kısa, sıcak bir geri bildirim.</summary>
        public void ShowToast(string text, float seconds = 1.8f)
        {
            if (_toastText == null || _toastGroup == null) return;
            _toastText.text = text;
            _toastGroup.alpha = 1f;
            _toastTimer = seconds;
            _toastDuration = Mathf.Max(0.1f, seconds);
        }

        public void ShowSubtitle(string text, float seconds)
        {
            if (_subtitleText == null) return;
            _subtitleText.text = text;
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

        /// <summary>0 = vinyet yok, 1 = tam. Değer yumuşakça hedefe kayar.</summary>
        public void SetVignetteTarget(float value01)
        {
            _vignetteTarget = Mathf.Clamp01(value01);
        }

        public void SetFadeImmediate(float alpha)
        {
            _fadeAlpha = Mathf.Clamp01(alpha);
            _fadeTarget = _fadeAlpha;
            if (_fadeImage != null) _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
        }

        public void FadeTo(float targetAlpha, float seconds)
        {
            _fadeTarget = Mathf.Clamp01(targetAlpha);
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / Mathf.Max(0.05f, seconds);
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

            if (_toastTimer > 0f)
            {
                _toastTimer -= dt;
                float k = 1f - Mathf.Clamp01(_toastTimer / _toastDuration);
                _toastGroup.alpha = Mathf.Clamp01(_toastTimer / Mathf.Min(0.5f, _toastDuration));
                _toastRect.anchoredPosition = new Vector2(0f, 90f + k * 30f);
            }

            if (_fadeImage != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }

            if (_vignetteImage != null)
            {
                _vignetteCurrent = Mathf.MoveTowards(_vignetteCurrent, _vignetteTarget, dt * 0.5f);
                Color c = _vignetteImage.color;
                c.a = _vignetteCurrent * VignetteMaxAlpha;
                _vignetteImage.color = c;
            }
        }
    }
}
