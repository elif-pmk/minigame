using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.NightmarePalace
{
    /// <summary>
    /// Kâbus arayüzü (minimal): etkileşim ipucu + basılı tutma çubuğu, sıcak-soğuk çubuğu,
    /// altyazı, vinyet, ekran kararması ve karanlıkta orta metin. MonoBehaviour değildir; manager Tick ile günceller.
    /// </summary>
    public class NightmarePalaceHud
    {
        private const float VignetteMaxAlpha = 0.78f;

        private Image _vignetteImage;
        private TextMeshProUGUI _promptText;
        private GameObject _holdRoot;
        private RectTransform _holdFill;
        private Image _fadeImage;
        private TextMeshProUGUI _centerText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;

        private float _subtitleTimer;
        private bool _subtitleTapToSkip;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;
        private float _centerAlpha;
        private float _centerTarget;
        private float _centerSpeed = 1f;
        private string _lastPrompt = "";
        private GameObject _heatRoot;
        private TextMeshProUGUI _heatLabel;
        private RectTransform _heatFill;
        private Image _heatFillImage;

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

            // Sayaçlar artık sol üstteki ortak GÖREV panelinde (Game.Core.ObjectiveHUD) gösteriliyor.

            // Etkileşim ipucu
            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", root, "", 34f, FontStyles.Bold, new Color(1f, 0.90f, 0.70f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -100f), new Vector2(1100f, 60f));
            _promptText.gameObject.SetActive(false);

            BuildHoldBar(root);
            BuildHeatMeter(root);

            // Kontrol ipucu
            TrainingHUDBuilder.CreateText(
                "ControlsHint", root,
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  Shift / L3: Koş  •  E / X: Etkileşim (basılı tut: koza)  •  Tab / View: Çıkış",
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

        /// <summary>Saklambaçtaki sıcak-soğuk çubuğunun aynısı (sağ üst).</summary>
        private void BuildHeatMeter(RectTransform root)
        {
            _heatRoot = new GameObject("HeatRoot", typeof(RectTransform));
            RectTransform heatRt = _heatRoot.GetComponent<RectTransform>();
            heatRt.SetParent(root, false);
            heatRt.anchorMin = new Vector2(1f, 1f);
            heatRt.anchorMax = new Vector2(1f, 1f);
            heatRt.pivot = new Vector2(1f, 1f);
            heatRt.anchoredPosition = new Vector2(-30f, -24f);
            heatRt.sizeDelta = new Vector2(340f, 90f);

            _heatLabel = TrainingHUDBuilder.CreateText(
                "HeatLabel", heatRt, "", 34f, FontStyles.Bold, Color.white,
                TextAlignmentOptions.TopRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(0f, 46f));

            RectTransform bg = TrainingHUDBuilder.CreatePanel(
                "HeatBarBg", heatRt,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(0f, 22f), new Color(0.06f, 0.07f, 0.10f, 0.85f));
            bg.GetComponent<Image>().raycastTarget = false;

            _heatFill = TrainingHUDBuilder.CreatePanel(
                "HeatFill", bg,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.35f, 0.6f, 0.95f, 0.9f));
            _heatFill.offsetMin = new Vector2(3f, 3f);
            _heatFill.offsetMax = new Vector2(3f, -3f);
            _heatFillImage = _heatFill.GetComponent<Image>();
            _heatFillImage.raycastTarget = false;

            _heatRoot.SetActive(false);
        }

        public void SetHeatVisible(bool visible)
        {
            if (_heatRoot != null && _heatRoot.activeSelf != visible) _heatRoot.SetActive(visible);
        }

        public void SetHeat(float heat01, string label, Color color)
        {
            if (_heatFill == null) return;
            float v = Mathf.Clamp01(heat01);
            _heatFill.anchorMax = new Vector2(v, 1f);
            _heatFill.offsetMin = new Vector2(3f, 3f);
            _heatFill.offsetMax = new Vector2(-3f, -3f);
            _heatFillImage.color = color;
            if (_heatLabel.text != label) _heatLabel.text = label;
            _heatLabel.color = color;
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

        /// <param name="tapToSkip">
        /// true: HUD kendi zamanlayıcısında sol tıkla satırı kapatır (bağımsız satırlar).
        /// false: satırın süresini bir coroutine (LineWait) yönetiyor; HUD tığı tüketmez.
        /// </param>
        public void ShowSubtitle(string text, float seconds, bool tapToSkip = true)
        {
            if (_subtitleText == null) return;
            _subtitleText.text = text;
            _subtitlePanel.SetActive(true);
            _subtitleTimer = seconds;
            _subtitleTapToSkip = tapToSkip;
        }

        public void HideSubtitle()
        {
            _subtitleTimer = 0f;
            _subtitleTapToSkip = false;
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
                // Bağımsız satır ekrandayken sol tık onu kapatır (bir tık = bir satır).
                if (_subtitleTapToSkip && DialogueInput.TryConsumeAdvance())
                {
                    HideSubtitle();
                }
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
