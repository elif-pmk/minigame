using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.NightmarePalace
{
    /// <summary>
    /// Kâbus arayüzü (minimal): kardeş sayacı, taşınan çocuk sayısı, etkileşim ipucu + basılı tutma çubuğu,
    /// altyazı, vinyet, ekran kararması ve karanlıkta orta metin. MonoBehaviour değildir; manager Tick ile günceller.
    /// </summary>
    public class NightmarePalaceHud
    {
        private const float VignetteMaxAlpha = 0.78f;

        private Image _vignetteImage;
        private TextMeshProUGUI _siblingText;
        private TextMeshProUGUI _carryText;
        private TextMeshProUGUI _promptText;
        private GameObject _holdRoot;
        private RectTransform _holdFill;
        private Image _fadeImage;
        private TextMeshProUGUI _centerText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;

        private float _subtitleTimer;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;
        private float _centerAlpha;
        private float _centerTarget;
        private float _centerSpeed = 1f;
        private string _lastPrompt = "";

        public void Build()
        {
            GameObject canvasGo = new GameObject("NightmarePalace_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvasGo.GetComponent<RectTransform>();

            // Vinyet en altta.
            BuildVignette(root);

            // Nişan noktası
            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(5f, 5f), new Color(1f, 1f, 1f, 0.45f));
            dot.GetComponent<Image>().raycastTarget = false;

            // Sayaçlar (sol üst)
            _siblingText = TrainingHUDBuilder.CreateText(
                "SiblingText", root, "", 32f, FontStyles.Bold, new Color(1f, 0.84f, 0.62f, 0.95f),
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(30f, -24f), new Vector2(700f, 50f));
            _carryText = TrainingHUDBuilder.CreateText(
                "CarryText", root, "", 24f, FontStyles.Normal, new Color(0.86f, 0.80f, 0.90f, 0.85f),
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(30f, -70f), new Vector2(700f, 40f));

            // Etkileşim ipucu
            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", root, "", 34f, FontStyles.Bold, new Color(1f, 0.90f, 0.70f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -100f), new Vector2(1100f, 60f));
            _promptText.gameObject.SetActive(false);

            BuildHoldBar(root);

            // Kontrol ipucu
            TrainingHUDBuilder.CreateText(
                "ControlsHint", root,
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  Shift / L3: Koş  •  F / X: Etkileşim (basılı tut: koza)  •  Tab / View: Çıkış",
                20f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.55f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(1500f, 36f));

            // Ekran kararması (sonrakiler karartmanın üstünde kalır)
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;

            // Karanlıktaki orta metin
            _centerText = TrainingHUDBuilder.CreateText(
                "CenterText", root, "", 40f, FontStyles.Italic, new Color(0.92f, 0.88f, 0.84f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1400f, 200f));
            _centerText.alpha = 0f;

            // Altyazı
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
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1.3f, d));
                    pixels[y * size + x] = new Color32(8, 0, 6, (byte)Mathf.RoundToInt(a * 255f));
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
            _vignetteImage.color = new Color(1f, 1f, 1f, 0.25f);
        }

        private void BuildHoldBar(RectTransform root)
        {
            RectTransform bg = TrainingHUDBuilder.CreatePanel(
                "HoldBarBg", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -145f), new Vector2(320f, 14f), new Color(0.05f, 0.03f, 0.06f, 0.85f));
            bg.GetComponent<Image>().raycastTarget = false;
            _holdRoot = bg.gameObject;

            _holdFill = TrainingHUDBuilder.CreatePanel(
                "HoldBarFill", bg,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.92f, 0.86f, 0.78f, 0.95f));
            _holdFill.GetComponent<Image>().raycastTarget = false;
            _holdFill.offsetMin = new Vector2(2f, 2f);
            _holdFill.offsetMax = new Vector2(-2f, -2f);
            _holdRoot.SetActive(false);
        }

        // ---------------- Genel arayüz ----------------

        public void SetCounters(int rescued, int total, int carried, int maxCarried)
        {
            if (_siblingText != null) _siblingText.text = "Kardeşler: " + rescued + "/" + total;
            if (_carryText != null)
            {
                _carryText.text = carried > 0 ? "Elinden tuttuğun: " + carried + "/" + maxCarried : "";
            }
        }

        public void SetCountersVisible(bool visible)
        {
            if (_siblingText != null) _siblingText.gameObject.SetActive(visible);
            if (_carryText != null) _carryText.gameObject.SetActive(visible);
        }

        /// <summary>Boş ya da null metin ipucunu gizler.</summary>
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

        /// <summary>Negatif değer çubuğu gizler; 0..1 doluluk.</summary>
        public void SetHoldProgress(float value01)
        {
            if (_holdRoot == null) return;
            bool visible = value01 >= 0f;
            if (_holdRoot.activeSelf != visible) _holdRoot.SetActive(visible);
            if (!visible) return;
            _holdFill.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
            _holdFill.offsetMin = new Vector2(2f, 2f);
            _holdFill.offsetMax = new Vector2(-2f, -2f);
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

        /// <summary>0 = vinyet yok, 1 = en koyu.</summary>
        public void SetVignette01(float value01)
        {
            if (_vignetteImage == null) return;
            Color c = _vignetteImage.color;
            c.a = Mathf.Clamp01(value01) * VignetteMaxAlpha;
            _vignetteImage.color = c;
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

        public void ShowCenterText(string text, float fadeSeconds)
        {
            if (_centerText == null) return;
            _centerText.text = text;
            _centerTarget = 1f;
            _centerSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
        }

        public void HideCenterText(float fadeSeconds)
        {
            _centerTarget = 0f;
            _centerSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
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

            if (_fadeImage != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }

            if (_centerText != null && !Mathf.Approximately(_centerAlpha, _centerTarget))
            {
                _centerAlpha = Mathf.MoveTowards(_centerAlpha, _centerTarget, _centerSpeed * dt);
                _centerText.alpha = _centerAlpha;
            }
        }
    }
}
