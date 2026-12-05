using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.NightmareFather
{
    /// <summary>
    /// Kâbus 3 arayüzü (Chapter I üslubu, en sade hali): etkileşim istemi, altyazı, kenar kararması (vinyet) ve ekran
    /// kararması. Sayaç, puan, panel ya da ekran kenarı çizgisi yoktur. MonoBehaviour değildir; manager Tick ile günceller.
    /// </summary>
    public class NightmareFatherHud
    {
        private const float VignetteMaxAlpha = 0.7f;

        private Image _vignetteImage;
        private TextMeshProUGUI _promptText;
        private Image _fadeImage;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;

        private float _subtitleTimer;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;
        private float _vignette;
        private float _vignetteTarget;
        private string _lastPrompt = "";

        public void Build()
        {
            GameObject canvasGo = new GameObject("NightmareFather_HUD_Canvas");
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
                Vector2.zero, new Vector2(5f, 5f), new Color(1f, 1f, 1f, 0.4f));
            dot.GetComponent<Image>().raycastTarget = false;

            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", root, "", 34f, FontStyles.Bold, new Color(1f, 0.90f, 0.70f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -100f), new Vector2(1100f, 60f));
            TrainingVisualUtils.EnsureTurkishFontSupport(_promptText);
            _promptText.gameObject.SetActive(false);

            TextMeshProUGUI hint = TrainingHUDBuilder.CreateText(
                "ControlsHint", root,
                GameInput.Hint(
                    "WASD: Yürü  •  Fare: Bak  •  Shift: Koş  •  Sol tık: Sözü geç  •  Tab: Çıkış",
                    "Sol çubuk: Yürü  •  Sağ çubuk: Bak  •  L3 / B: Koş  •  View: Çıkış"),
                20f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.45f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(1500f, 36f));
            TrainingVisualUtils.EnsureTurkishFontSupport(hint);

            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;

            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 90f), new Vector2(1300f, 140f), new Color(0f, 0f, 0f, 0.55f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 32f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(24f, 8f, 24f, 8f);
            TrainingVisualUtils.EnsureTurkishFontSupport(_subtitleText);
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
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.35f, d));
                    pixels[y * size + x] = new Color32(6, 0, 12, (byte)Mathf.RoundToInt(a * 255f));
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
            _vignetteImage.color = new Color(1f, 1f, 1f, 0.2f);
        }

        public void SetPrompt(string text)
        {
            if (_promptText == null) return;
            bool visible = !string.IsNullOrEmpty(text);
            if (visible && text != _lastPrompt)
            {
                _promptText.text = text;
                _lastPrompt = text;
            }
            if (_promptText.gameObject.activeSelf != visible) _promptText.gameObject.SetActive(visible);
        }

        public void ShowSubtitle(string text, float seconds)
        {
            if (_subtitleText == null) return;
            _subtitleText.text = text;
            _subtitlePanel.SetActive(true);
            _subtitleTimer = seconds;
        }

        /// <summary>Altyazı şu an ekranda mı?</summary>
        public bool SubtitleVisible => _subtitlePanel != null && _subtitlePanel.activeSelf;

        public void HideSubtitle()
        {
            _subtitleTimer = 0f;
            if (_subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        /// <summary>Kenar kararması hedefi (0..1); yumuşakça ona gider.</summary>
        public void SetVignette01(float value01)
        {
            _vignetteTarget = Mathf.Clamp01(value01);
        }

        public void FadeTo(float targetAlpha, float seconds)
        {
            _fadeTarget = Mathf.Clamp01(targetAlpha);
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / Mathf.Max(0.05f, seconds);
        }

        public void SetFadeImmediate(float alpha)
        {
            _fadeAlpha = Mathf.Clamp01(alpha);
            _fadeTarget = _fadeAlpha;
            if (_fadeImage != null) _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
        }

        public void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                if (_subtitleTimer <= 0f && _subtitlePanel != null) _subtitlePanel.SetActive(false);
            }

            if (_fadeImage != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }

            if (_vignetteImage != null)
            {
                _vignette = Mathf.MoveTowards(_vignette, _vignetteTarget, dt * 1.2f);
                Color c = _vignetteImage.color;
                c.a = _vignette * VignetteMaxAlpha;
                _vignetteImage.color = c;
            }
        }
    }
}
