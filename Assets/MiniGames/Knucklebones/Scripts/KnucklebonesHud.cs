using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.Knucklebones
{
    /// <summary>
    /// Aşık Kemiği mini oyununa özel arayüz: skor, güç çubuğu, altyazı, banner ve kenar kararma (vinyet).
    /// MonoBehaviour değildir; manager tarafından oluşturulur ve Tick ile güncellenir.
    /// </summary>
    public class KnucklebonesHud
    {
        private const float VignetteMaxAlpha = 0.58f;     // galibiyet: "Aferin şehzadem"
        private const float VignetteStrongAlpha = 0.82f;  // mağlubiyet: "Bir şehzade kardeşine yenilmez…"

        private Canvas _canvas;
        private Image _vignetteImage;
        private Texture2D _vignetteTexture;
        private TextMeshProUGUI _scoreText;
        private TextMeshProUGUI _turnText;
        private TextMeshProUGUI _bannerText;
        private TextMeshProUGUI _subtitleText;
        private GameObject _subtitlePanel;
        private Image _fadeImage;
        private TextMeshProUGUI _captionText;
        private TextMeshProUGUI _controlsText;
        private TextMeshProUGUI _promptText;
        private GameObject _powerRoot;
        private RectTransform _powerFill;
        private RectTransform _sweetZone;
        private float _bannerTimer;
        private float _bannerDuration;
        private Color _bannerColor = Color.white;

        public float VignetteMax => VignetteMaxAlpha;
        public float VignetteStrong => VignetteStrongAlpha;

        /// <summary>Kenar kararmasının şu anki alfası.</summary>
        public float VignetteAlpha => _vignetteImage != null ? _vignetteImage.color.a : 0f;

        public void Build()
        {
            GameObject canvasGo = new GameObject("Knucklebones_HUD_Canvas");
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvasGo.GetComponent<RectTransform>();

            // Vinyet en altta (diğer arayüz öğeleri üstünde kalır).
            BuildVignette(root);

            // Nişan noktası
            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.75f));
            dot.GetComponent<Image>().raycastTarget = false;

            // Skor / tur bilgisi (sağ üst; sol üst ortak görev panelinin)
            _scoreText = TrainingHUDBuilder.CreateText(
                "ScoreText", root, "", 32f, FontStyles.Bold, new Color(1f, 0.93f, 0.78f, 1f),
                TextAlignmentOptions.TopRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-30f, -24f), new Vector2(620f, 120f));

            _turnText = TrainingHUDBuilder.CreateText(
                "TurnText", root, "", 30f, FontStyles.Bold, new Color(0.98f, 0.78f, 0.35f, 1f),
                TextAlignmentOptions.Top,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(700f, 50f));

            // Kontrol ipucu
            _controlsText = TrainingHUDBuilder.CreateText(
                "ControlsHint", root,
                "Fare / Sağ Çubuk: Nişan Al  •  Sol Tık / RT (basılı tut, bırak): Aşığı Fırlat  •  H / Menu: Kurallar  •  Tab / View: Çıkış",
                22f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.82f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(1500f, 40f));

            BuildPowerBar(root);

            // Etkileşim istemi (Chapter II bahçe geçişi: "[E] Kapıdan geç")
            _promptText = TrainingHUDBuilder.CreateText(
                "PromptText", root, "", 32f, FontStyles.Bold, new Color(1f, 0.92f, 0.70f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -120f), new Vector2(900f, 50f));
            _promptText.gameObject.SetActive(false);

            // Banner (ortada, sıcak yazı)
            _bannerText = TrainingHUDBuilder.CreateText(
                "BannerText", root, "", 68f, FontStyles.Bold, Color.white,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 190f), new Vector2(1400f, 140f));
            _bannerText.alpha = 0f;

            // Altyazı
            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 120f), new Vector2(1200f, 120f), new Color(0f, 0f, 0f, 0.62f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 36f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _subtitlePanel.SetActive(false);

            // Tam ekran kararma (divana geçiş) ve ara yazı (bahçe geçişi). En son eklenir: her şeyin üstünde kalır.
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

        /// <summary>Ekranı siyaha karartır (0 = açık, 1 = tamamen siyah).</summary>
        public void SetFade01(float value01)
        {
            if (_fadeImage == null) return;
            _fadeImage.color = new Color(0f, 0f, 0f, Mathf.Clamp01(value01));
        }

        /// <summary>Karartmanın üstünde ortada duran ara yazı.</summary>
        public void SetCaption(string text, float alpha01)
        {
            if (_captionText == null) return;
            if (text != null) _captionText.text = text;
            _captionText.alpha = Mathf.Clamp01(alpha01);
        }

        private void BuildVignette(RectTransform root)
        {
            const int size = 256;
            _vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _vignetteTexture.wrapMode = TextureWrapMode.Clamp;
            _vignetteTexture.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.35f, d));
                    pixels[y * size + x] = new Color32(6, 3, 4, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            _vignetteTexture.SetPixels32(pixels);
            _vignetteTexture.Apply(false, false);

            Sprite sprite = Sprite.Create(
                _vignetteTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);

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

        private void BuildPowerBar(RectTransform root)
        {
            RectTransform bg = TrainingHUDBuilder.CreatePanel(
                "PowerBarBg", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 70f), new Vector2(440f, 30f), new Color(0.06f, 0.07f, 0.10f, 0.85f));
            bg.GetComponent<Image>().raycastTarget = false;
            _powerRoot = bg.gameObject;

            // Doluluk
            _powerFill = TrainingHUDBuilder.CreatePanel(
                "PowerFill", bg,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.96f, 0.66f, 0.20f, 0.85f));
            _powerFill.offsetMin = new Vector2(3f, 3f);
            _powerFill.offsetMax = new Vector2(3f, -3f);
            _powerFill.GetComponent<Image>().raycastTarget = false;

            // İyi bölge (uyarlanır zorlukla genişler; SetSweetZone)
            _sweetZone = TrainingHUDBuilder.CreatePanel(
                "PowerSweetSpot", bg,
                new Vector2(0.45f, 0f), new Vector2(0.70f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.35f, 0.9f, 0.45f, 0.45f));
            _sweetZone.offsetMin = Vector2.zero;
            _sweetZone.offsetMax = Vector2.zero;
            _sweetZone.GetComponent<Image>().raycastTarget = false;

            TrainingHUDBuilder.CreateText(
                "PowerLabel", bg, "GÜÇ — yeşildeyken bırak", 18f, FontStyles.Bold, Color.white,
                TextAlignmentOptions.Center,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 2f), new Vector2(0f, 24f));

            _powerRoot.SetActive(false);
            SetPower(0f);
        }

        // ---------------- Genel arayüz ----------------

        public void SetScore(string text)
        {
            if (_scoreText != null) _scoreText.text = text;
        }

        /// <summary>Alttaki kontrol ipucu satırını değiştirir (bahçe geçişinde yürüme kontrolleri).</summary>
        public void SetControlsHint(string text)
        {
            if (_controlsText != null) _controlsText.text = text ?? string.Empty;
        }

        /// <summary>Ortanın altında etkileşim istemi; null/boş gizler.</summary>
        public void SetPrompt(string text)
        {
            if (_promptText == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show) _promptText.text = text;
            if (_promptText.gameObject.activeSelf != show) _promptText.gameObject.SetActive(show);
        }

        public void SetTurn(string text)
        {
            if (_turnText != null) _turnText.text = text;
        }

        public void SetPowerVisible(bool visible)
        {
            if (_powerRoot != null) _powerRoot.SetActive(visible);
        }

        public void SetSweetZone(float min01, float max01)
        {
            if (_sweetZone == null) return;
            _sweetZone.anchorMin = new Vector2(Mathf.Clamp01(min01), 0f);
            _sweetZone.anchorMax = new Vector2(Mathf.Clamp01(max01), 1f);
            _sweetZone.offsetMin = Vector2.zero;
            _sweetZone.offsetMax = Vector2.zero;
        }

        public void SetPower(float value01)
        {
            if (_powerFill == null) return;
            float v = Mathf.Clamp01(value01);
            _powerFill.anchorMax = new Vector2(v, 1f);
            _powerFill.offsetMin = new Vector2(3f, 3f);
            _powerFill.offsetMax = new Vector2(-3f, -3f);
        }

        public void ShowBanner(string text, Color color, float duration)
        {
            if (_bannerText == null) return;
            _bannerText.text = text;
            _bannerColor = color;
            _bannerDuration = Mathf.Max(0.3f, duration);
            _bannerTimer = _bannerDuration;
            _bannerText.color = color;
        }

        public void ShowSubtitle(string speaker, string line)
        {
            if (_subtitleText == null) return;
            _subtitleText.text = "<color=#F2C46B><b>" + speaker + "</b></color>\n" + line;
            _subtitlePanel.SetActive(true);
        }

        public void HideSubtitle()
        {
            if (_subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        /// <summary>0 = hiç karartma, 1 = tam vinyet (en fazla ~0.58 alfa).</summary>
        public void SetVignette01(float value01)
        {
            if (_vignetteImage == null) return;
            Color c = _vignetteImage.color;
            c.a = Mathf.Clamp01(value01) * VignetteMaxAlpha;
            _vignetteImage.color = c;
        }

        /// <summary>Kenar kararmasını doğrudan alfa olarak ayarlar (en fazla VignetteStrong).</summary>
        public void SetVignetteAlpha(float alpha)
        {
            if (_vignetteImage == null) return;
            Color c = _vignetteImage.color;
            c.a = Mathf.Clamp(alpha, 0f, VignetteStrongAlpha);
            _vignetteImage.color = c;
        }

        public void Tick(float dt)
        {
            if (_bannerText == null || _bannerTimer <= 0f) return;
            _bannerTimer -= dt;
            float remaining = Mathf.Max(0f, _bannerTimer);
            float a = Mathf.Clamp01(remaining / 0.5f);
            Color c = _bannerColor;
            c.a = a;
            _bannerText.color = c;
        }
    }
}
