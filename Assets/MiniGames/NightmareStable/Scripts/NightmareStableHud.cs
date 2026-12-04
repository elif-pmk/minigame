using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.NightmareStable
{
    /// <summary>
    /// Kabus ahırı arayüzü (minimal): temizlik/kovma sayaçları, görev satırı, at korku çubukları,
    /// etkileşim ipucu, basılı tutma halkası, altyazı, banner, vinyet ve ekran kararması.
    /// MonoBehaviour değildir; manager oluşturur ve Tick ile günceller.
    /// </summary>
    public class NightmareStableHud
    {
        private const float VignetteMaxAlpha = 0.82f;

        private Canvas _canvas;
        private Image _vignetteImage;
        private TextMeshProUGUI _countersText;
        private TextMeshProUGUI _objectiveText;
        private GameObject _horsePanel;
        private TextMeshProUGUI[] _horseNames;
        private RectTransform[] _horseFills;
        private Image[] _horseFillImages;
        private TextMeshProUGUI[] _horseStatus;
        private string[] _horseLabels;
        private TextMeshProUGUI _promptText;
        private GameObject _ringRoot;
        private Image _ringFill;
        private Image _fadeImage;
        private TextMeshProUGUI _bannerText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;

        private float _subtitleTimer;
        private float _bannerTimer;
        private float _bannerDuration = 1f;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;
        private float _vignetteCurrent;
        private float _vignetteTarget;

        private string _lastCounters = "";
        private string _lastPrompt = "";

        public void Build(string[] horseLabels)
        {
            GameObject canvasGo = new GameObject("NightmareStable_HUD_Canvas");
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;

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
                Vector2.zero, new Vector2(5f, 5f), new Color(0.85f, 0.82f, 0.95f, 0.55f));
            dot.GetComponent<Image>().raycastTarget = false;

            // Sayaçlar + görev (sol üst)
            _countersText = TrainingHUDBuilder.CreateText(
                "CountersText", root, "", 30f, FontStyles.Bold, new Color(0.86f, 0.82f, 0.92f, 1f),
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(30f, -24f), new Vector2(700f, 90f));
            _objectiveText = TrainingHUDBuilder.CreateText(
                "ObjectiveText", root, "", 24f, FontStyles.Italic, new Color(0.70f, 0.66f, 0.80f, 0.95f),
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(30f, -110f), new Vector2(800f, 60f));

            BuildHorsePanel(root, horseLabels);

            // Etkileşim ipucu
            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", root, "", 34f, FontStyles.Bold, new Color(0.92f, 0.88f, 1f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -120f), new Vector2(800f, 60f));
            _promptText.gameObject.SetActive(false);

            BuildHoldRing(root);

            // Kontrol ipucu
            TrainingHUDBuilder.CreateText(
                "ControlsHint", root,
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  Shift / L3: Koş  •  F / X: Al, Temizle  •  Sol Tık / RT: Dürt  •  Tab / View: Çıkış",
                20f, FontStyles.Normal, new Color(0.8f, 0.78f, 0.88f, 0.6f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(1600f, 40f));

            // Ekran kararması (bundan sonra eklenenler karartmanın üstünde kalır).
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;

            // Banner
            _bannerText = TrainingHUDBuilder.CreateText(
                "BannerText", root, "", 46f, FontStyles.Bold, Color.white,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 220f), new Vector2(1500f, 110f));
            _bannerText.alpha = 0f;

            // Altyazı
            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 96f), new Vector2(1300f, 140f), new Color(0f, 0f, 0f, 0.6f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 34f, FontStyles.Normal, new Color(0.94f, 0.92f, 0.97f, 1f),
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
                    pixels[y * size + x] = new Color32(4, 2, 8, (byte)Mathf.RoundToInt(a * 255f));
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

        private void BuildHorsePanel(RectTransform root, string[] labels)
        {
            int n = labels != null ? labels.Length : 0;
            _horseLabels = new string[n];
            _horseNames = new TextMeshProUGUI[n];
            _horseFills = new RectTransform[n];
            _horseFillImages = new Image[n];
            _horseStatus = new TextMeshProUGUI[n];

            _horsePanel = new GameObject("HorsePanel", typeof(RectTransform));
            RectTransform panel = _horsePanel.GetComponent<RectTransform>();
            panel.SetParent(root, false);
            panel.anchorMin = new Vector2(1f, 1f);
            panel.anchorMax = new Vector2(1f, 1f);
            panel.pivot = new Vector2(1f, 1f);
            panel.anchoredPosition = new Vector2(-30f, -24f);
            panel.sizeDelta = new Vector2(420f, 40f + n * 42f);

            TrainingHUDBuilder.CreateText(
                "HorseTitle", panel, "Atlar", 24f, FontStyles.Bold, new Color(0.75f, 0.70f, 0.85f, 0.9f),
                TextAlignmentOptions.TopRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(0f, 34f));

            for (int i = 0; i < n; i++)
            {
                _horseLabels[i] = labels[i];
                float y = -40f - i * 42f;

                _horseNames[i] = TrainingHUDBuilder.CreateText(
                    "HorseName_" + i, panel, labels[i], 24f, FontStyles.Bold, new Color(0.85f, 0.82f, 0.9f, 1f),
                    TextAlignmentOptions.MidlineLeft,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, y), new Vector2(100f, 34f));

                RectTransform bg = TrainingHUDBuilder.CreatePanel(
                    "HorseBarBg_" + i, panel,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(104f, y - 8f), new Vector2(200f, 18f), new Color(0.05f, 0.04f, 0.08f, 0.85f));
                bg.GetComponent<Image>().raycastTarget = false;

                RectTransform fill = TrainingHUDBuilder.CreatePanel(
                    "HorseFill_" + i, bg,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, Vector2.zero, new Color(0.7f, 0.65f, 0.5f, 0.9f));
                fill.offsetMin = new Vector2(2f, 2f);
                fill.offsetMax = new Vector2(-2f, -2f);
                _horseFills[i] = fill;
                _horseFillImages[i] = fill.GetComponent<Image>();
                _horseFillImages[i].raycastTarget = false;

                _horseStatus[i] = TrainingHUDBuilder.CreateText(
                    "HorseStatus_" + i, panel, "", 20f, FontStyles.Italic, new Color(0.8f, 0.5f, 0.55f, 1f),
                    TextAlignmentOptions.MidlineLeft,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(312f, y), new Vector2(110f, 34f));
            }

            _horsePanel.SetActive(false);
        }

        private void BuildHoldRing(RectTransform root)
        {
            const int size = 128;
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
                    // 0.74..0.96 arası halka, kenarları yumuşak.
                    float a = Mathf.Clamp01((d - 0.74f) * 40f) * Mathf.Clamp01((0.96f - d) * 40f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            Sprite ring = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);

            _ringRoot = new GameObject("HoldRing", typeof(RectTransform));
            RectTransform rr = _ringRoot.GetComponent<RectTransform>();
            rr.SetParent(root, false);
            rr.anchorMin = new Vector2(0.5f, 0.5f);
            rr.anchorMax = new Vector2(0.5f, 0.5f);
            rr.pivot = new Vector2(0.5f, 0.5f);
            rr.anchoredPosition = Vector2.zero;
            rr.sizeDelta = new Vector2(72f, 72f);

            RectTransform bgRt = TrainingHUDBuilder.CreatePanel(
                "RingBg", rr, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.15f));
            Image bg = bgRt.GetComponent<Image>();
            bg.sprite = ring;
            bg.raycastTarget = false;

            RectTransform fillRt = TrainingHUDBuilder.CreatePanel(
                "RingFill", rr, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.82f, 0.74f, 1f, 0.95f));
            _ringFill = fillRt.GetComponent<Image>();
            _ringFill.sprite = ring;
            _ringFill.type = Image.Type.Filled;
            _ringFill.fillMethod = Image.FillMethod.Radial360;
            _ringFill.fillOrigin = (int)Image.Origin360.Top;
            _ringFill.fillClockwise = true;
            _ringFill.fillAmount = 0f;
            _ringFill.raycastTarget = false;

            _ringRoot.SetActive(false);
        }

        // ---------------- Genel arayüz ----------------

        public void SetCounters(int cleaned, int cleanTotal, int kicks, int kickTotal, bool showKicks)
        {
            if (_countersText == null) return;
            string s = "Temizlenen: " + cleaned + "/" + cleanTotal;
            if (showKicks) s += "\nKovuldu: " + Mathf.Min(kicks, kickTotal) + "/" + kickTotal;
            if (s == _lastCounters) return;
            _lastCounters = s;
            _countersText.text = s;
        }

        public void SetObjective(string text)
        {
            if (_objectiveText != null && _objectiveText.text != text) _objectiveText.text = text;
        }

        public void SetHorsePanelVisible(bool visible)
        {
            if (_horsePanel != null && _horsePanel.activeSelf != visible) _horsePanel.SetActive(visible);
        }

        public void SetHorse(int index, float fear01, bool collapsed, bool ridden)
        {
            if (_horseFills == null || index < 0 || index >= _horseFills.Length) return;
            float v = collapsed ? 1f : Mathf.Clamp01(fear01);
            _horseFills[index].anchorMax = new Vector2(v, 1f);
            _horseFills[index].offsetMin = new Vector2(2f, 2f);
            _horseFills[index].offsetMax = new Vector2(-2f, -2f);

            Color c;
            if (collapsed) c = new Color(0.25f, 0.22f, 0.26f, 0.9f);
            else c = Color.Lerp(new Color(0.72f, 0.68f, 0.52f, 0.9f), new Color(0.85f, 0.18f, 0.22f, 0.95f), v);
            _horseFillImages[index].color = c;

            string label = _horseLabels[index];
            string nameText;
            if (collapsed) nameText = "<s>" + label + "</s>";
            else if (ridden) nameText = "<color=#C58CFF>" + label + "</color>";
            else nameText = label;
            if (_horseNames[index].text != nameText) _horseNames[index].text = nameText;

            string status = collapsed ? "yığıldı" : (ridden ? "titriyor" : "");
            if (_horseStatus[index].text != status) _horseStatus[index].text = status;
        }

        /// <summary>Boş ya da null ise ipucu gizlenir.</summary>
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

        /// <summary>0 veya altı: halka gizli.</summary>
        public void SetHoldProgress(float progress01)
        {
            if (_ringRoot == null) return;
            bool show = progress01 > 0.001f;
            if (_ringRoot.activeSelf != show) _ringRoot.SetActive(show);
            if (show) _ringFill.fillAmount = Mathf.Clamp01(progress01);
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

        /// <summary>0 = hiç kararma, 1 = tam vinyet. Değer yumuşakça hedefe kayar.</summary>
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
                if (_subtitleTimer <= 0f && _subtitlePanel != null)
                {
                    _subtitlePanel.SetActive(false);
                }
            }

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= dt;
                float a = Mathf.Clamp01(_bannerTimer / Mathf.Min(0.6f, _bannerDuration));
                _bannerText.alpha = a;
            }

            if (_fadeImage != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }

            if (_vignetteImage != null)
            {
                _vignetteCurrent = Mathf.MoveTowards(_vignetteCurrent, _vignetteTarget, dt * 0.6f);
                Color c = _vignetteImage.color;
                c.a = _vignetteCurrent * VignetteMaxAlpha;
                _vignetteImage.color = c;
            }
        }
    }
}
