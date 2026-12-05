using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.FatherShadowParkour
{
    /// <summary>
    /// Babanın İzinde arayüzü — Yalın'ın kâbuslarıyla aynı sade dil (TrainingHUDBuilder'ın skor çubuğu / sonuç paneli yok):
    ///  - Görev + bölge adı sol üstteki ortak ObjectiveHUD'da (manager yazar).
    ///  - Ortada küçük nişan noktası, altında etkileşim istemi (GameInput.Hint ile).
    ///  - Altta iç ses altyazısı, en altta soluk kontrol satırı.
    ///  - Vinyet (kenarlar kararır), renkli ekran kararması (gece = siyah, sabah = sıcak beyaz).
    ///  - Bitişte sonuç paneli yerine ortada sakin bir ara yazı (başlık + iki satır).
    /// MonoBehaviour değildir; manager kurar ve Tick ile günceller.
    /// </summary>
    public class FatherShadowParkourHud
    {
        private const float VignetteMaxAlpha = 0.85f;

        private static readonly Color Cream = new Color(0.96f, 0.93f, 0.86f, 1f);
        private static readonly Color Lilac = new Color(0.90f, 0.87f, 0.98f, 1f);

        private Image _dot;
        private TextMeshProUGUI _promptText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private TextMeshProUGUI _controlsText;
        private Image _vignetteImage;
        private Image _fadeImage;
        private TextMeshProUGUI _captionTitle;
        private TextMeshProUGUI _captionLine;

        private float _subtitleTimer;
        private string _lastPrompt = "";
        private string _lastControls = "";

        private Color _fadeColor = Color.black;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;

        private float _vignetteCurrent;
        private float _vignetteTarget;

        private float _captionAlpha;
        private float _captionTarget;

        public void Build()
        {
            TrainingHUDBuilder.EnsureEventSystem();

            GameObject canvasGo = new GameObject("FatherShadowParkour_HUD_Canvas");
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
                Vector2.zero, new Vector2(5f, 5f), new Color(0.9f, 0.86f, 0.98f, 0.5f));
            _dot = dot.GetComponent<Image>();
            _dot.raycastTarget = false;

            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", root, "", 30f, FontStyles.Bold, Lilac,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -120f), new Vector2(900f, 56f));
            _promptText.outlineWidth = 0.16f;
            _promptText.outlineColor = new Color32(8, 4, 16, 200);
            _promptText.gameObject.SetActive(false);

            _controlsText = TrainingHUDBuilder.CreateText(
                "ControlsHint", root, "", 19f, FontStyles.Normal, new Color(0.82f, 0.80f, 0.90f, 0.55f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(1700f, 36f));

            // Altyazı (iç ses)
            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 92f), new Vector2(1300f, 120f), new Color(0f, 0f, 0f, 0.55f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 31f, FontStyles.Normal, new Color(0.94f, 0.92f, 0.97f, 1f),
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(26f, 8f, 26f, 8f);
            _subtitlePanel.SetActive(false);

            // Kararma: altyazı ve istem bunun altında kalır; ara yazı üstünde.
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;

            _captionTitle = TrainingHUDBuilder.CreateText(
                "CaptionTitle", root, "", 50f, FontStyles.Italic, Cream, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 80f), new Vector2(1300f, 74f));
            _captionTitle.outlineWidth = 0.14f;
            _captionTitle.outlineColor = new Color32(20, 12, 6, 200);
            _captionLine = TrainingHUDBuilder.CreateText(
                "CaptionLine", root, "", 25f, FontStyles.Normal, new Color(0.98f, 0.94f, 0.86f, 0.95f),
                TextAlignmentOptions.Top,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f), new Vector2(1150f, 140f));
            _captionLine.outlineWidth = 0.14f;
            _captionLine.outlineColor = new Color32(20, 12, 6, 190);
            _captionLine.lineSpacing = 10f;
            _captionTitle.alpha = 0f;
            _captionLine.alpha = 0f;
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
                    pixels[y * size + x] = new Color32(5, 3, 10, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            RectTransform rt = TrainingHUDBuilder.CreatePanel(
                "Vignette", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.white);
            _vignetteImage = rt.GetComponent<Image>();
            _vignetteImage.sprite = sprite;
            _vignetteImage.raycastTarget = false;
            _vignetteImage.color = new Color(1f, 1f, 1f, 0f);
        }

        // ------------------------------------------------------------------

        public void SetCrosshairVisible(bool visible)
        {
            if (_dot != null) _dot.enabled = visible;
        }

        /// <summary>Boş ya da null: istem gizlenir.</summary>
        public void SetPrompt(string text)
        {
            if (_promptText == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (_promptText.gameObject.activeSelf != show) _promptText.gameObject.SetActive(show);
            if (show && text != _lastPrompt)
            {
                _lastPrompt = text;
                _promptText.text = text;
            }
        }

        public void SetControls(string text)
        {
            if (_controlsText == null || text == _lastControls) return;
            _lastControls = text ?? "";
            _controlsText.text = _lastControls;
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

        public void SetVignetteTarget(float value01)
        {
            _vignetteTarget = Mathf.Clamp01(value01);
        }

        public void SetFadeImmediate(Color color, float alpha)
        {
            _fadeColor = color;
            _fadeAlpha = Mathf.Clamp01(alpha);
            _fadeTarget = _fadeAlpha;
            ApplyFade();
        }

        public void FadeTo(Color color, float targetAlpha, float seconds)
        {
            _fadeColor = color;
            _fadeTarget = Mathf.Clamp01(targetAlpha);
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / Mathf.Max(0.05f, seconds);
            ApplyFade();
        }

        public float FadeAlpha => _fadeAlpha;

        public void ShowCaption(string title, string line)
        {
            if (_captionTitle == null) return;
            _captionTitle.text = title ?? "";
            _captionLine.text = line ?? "";
            _captionTarget = 1f;
        }

        public void HideCaption()
        {
            _captionTarget = 0f;
        }

        public void HideCaptionImmediate()
        {
            _captionTarget = 0f;
            _captionAlpha = 0f;
            if (_captionTitle != null)
            {
                _captionTitle.alpha = 0f;
                _captionLine.alpha = 0f;
            }
        }

        private void ApplyFade()
        {
            if (_fadeImage != null) _fadeImage.color = new Color(_fadeColor.r, _fadeColor.g, _fadeColor.b, _fadeAlpha);
        }

        public void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                if (_subtitleTimer <= 0f && _subtitlePanel != null) _subtitlePanel.SetActive(false);
            }

            if (!Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                ApplyFade();
            }

            if (_vignetteImage != null)
            {
                _vignetteCurrent = Mathf.MoveTowards(_vignetteCurrent, _vignetteTarget, dt * 0.6f);
                Color c = _vignetteImage.color;
                c.a = _vignetteCurrent * VignetteMaxAlpha;
                _vignetteImage.color = c;
            }

            if (_captionTitle != null && !Mathf.Approximately(_captionAlpha, _captionTarget))
            {
                _captionAlpha = Mathf.MoveTowards(_captionAlpha, _captionTarget, dt * 0.8f);
                _captionTitle.alpha = _captionAlpha;
                _captionLine.alpha = _captionAlpha;
            }
        }
    }
}
