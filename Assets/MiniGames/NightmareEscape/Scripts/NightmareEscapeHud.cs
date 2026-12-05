using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.NightmareEscape
{
    /// <summary>
    /// Kabustan Kaçış arayüzü — Yalın'ın kâbuslarıyla aynı sade dil (skor/deneme panosu ve "Tekrar Dene" menüsü yok):
    ///  - Görev sol üstte ortak <see cref="ObjectiveHUD"/>'da; burada yalnızca nişan noktası, etkileşim ipucu,
    ///    altyazı (iç ses), takip yakınlığıyla koyulaşan ve kalp atışıyla nabız gibi atan vinyet,
    ///  - taht salonunda: altta ince mürekkep çizgi + üstünde ilerleyen küçük pirinç baklava (hamlenin yaklaşması) ve
    ///    üç küçük karşılama baklavası,
    ///  - renkli kararma (siyah: kâbus / sıcak beyaz: uyanış), karanlıkta orta metin ve sonda sakin bir ara yazı.
    /// MonoBehaviour değildir; manager kurar ve Tick ile günceller.
    /// </summary>
    public class NightmareEscapeHud
    {
        private const float VignetteMaxAlpha = 0.85f;
        private const float TrackWidth = 560f;

        private RectTransform _root;
        private Image _vignette;
        private Image _hurt;
        private Image _dot;
        private TextMeshProUGUI _prompt;
        private TextMeshProUGUI _controls;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private Image _fade;
        private TextMeshProUGUI _centerText;
        private TextMeshProUGUI _captionTitle;
        private TextMeshProUGUI _captionLine;

        private GameObject _parryRoot;
        private RectTransform _parryMarker;
        private Image _parryMarkerImage;
        private RectTransform _parryWindow;
        private Image[] _pips;

        private float _subtitleTimer;
        private float _vignetteBase;
        private float _pulse;
        private float _hurtAlpha;
        private Color _fadeColor = Color.black;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;
        private float _centerAlpha;
        private float _centerTarget;
        private float _centerSpeed = 1f;
        private float _captionAlpha;
        private float _captionTarget;
        private string _lastPrompt = "";

        public void Build()
        {
            GameObject canvasGo = new GameObject("NightmareEscape_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            _root = canvasGo.GetComponent<RectTransform>();

            _vignette = BuildVignette("Vignette", new Color32(6, 0, 8, 255), 0.32f);
            _hurt = BuildVignette("HurtVignette", new Color32(60, 4, 10, 255), 0.0f);

            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", _root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(5f, 5f), new Color(1f, 1f, 1f, 0.4f));
            _dot = dot.GetComponent<Image>();
            _dot.raycastTarget = false;

            _prompt = Text("InteractPrompt", _root, 32f, FontStyles.Bold, new Color(1f, 0.9f, 0.72f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(1100f, 60f));
            _prompt.gameObject.SetActive(false);

            BuildParry();

            _controls = Text("ControlsHint", _root, 19f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.5f),
                new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(1600f, 34f));
            _controls.alignment = TextAlignmentOptions.Bottom;

            // Altyazı (iç ses)
            RectTransform sub = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", _root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 92f), new Vector2(1300f, 130f), new Color(0f, 0f, 0f, 0.5f));
            sub.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = sub.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", sub, "", 31f, FontStyles.Normal, Color.white, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(26f, 8f, 26f, 8f);
            _subtitleText.lineSpacing = 6f;
            TrainingVisualUtils.EnsureTurkishFontSupport(_subtitleText);
            _subtitlePanel.SetActive(false);

            // Kararma (en üstte; orta metin ve ara yazı onun da üstünde)
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", _root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fade = fade.GetComponent<Image>();
            _fade.raycastTarget = false;

            _centerText = Text("CenterText", _root, 40f, FontStyles.Italic, new Color(0.92f, 0.88f, 0.84f, 1f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 200f));
            _centerText.alpha = 0f;

            _captionTitle = Text("CaptionTitle", _root, 46f, FontStyles.Normal, new Color(0.96f, 0.9f, 0.78f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1400f, 70f));
            _captionLine = Text("CaptionLine", _root, 27f, FontStyles.Italic, new Color(0.9f, 0.86f, 0.8f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1300f, 120f));
            _captionTitle.alpha = 0f;
            _captionLine.alpha = 0f;
        }

        private TextMeshProUGUI Text(string name, RectTransform parent, float size, FontStyles style, Color color,
            Vector2 anchor, Vector2 pos, Vector2 sizeDelta)
        {
            TextMeshProUGUI t = TrainingHUDBuilder.CreateText(name, parent, "", size, style, color, TextAlignmentOptions.Center,
                anchor, anchor, new Vector2(0.5f, anchor.y), pos, sizeDelta);
            t.raycastTarget = false;
            TrainingVisualUtils.EnsureTurkishFontSupport(t);
            return t;
        }

        private Image BuildVignette(string name, Color32 tint, float alpha)
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1.32f, Mathf.Sqrt(u * u + v * v)));
                    px[y * size + x] = new Color32(tint.r, tint.g, tint.b, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            RectTransform rt = TrainingHUDBuilder.CreatePanel(name, _root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.white);
            Image img = rt.GetComponent<Image>();
            img.sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, alpha);
            return img;
        }

        private void BuildParry()
        {
            GameObject rootGo = new GameObject("ParryRoot", typeof(RectTransform));
            RectTransform rt = rootGo.GetComponent<RectTransform>();
            rt.SetParent(_root, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 250f);
            rt.sizeDelta = new Vector2(TrackWidth + 40f, 70f);
            _parryRoot = rootGo;

            // ince mürekkep çizgi
            Image line = TrainingHUDBuilder.CreatePanel("Track", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 14f), new Vector2(TrackWidth, 2f), new Color(0.9f, 0.84f, 0.74f, 0.4f)).GetComponent<Image>();
            line.raycastTarget = false;

            // karşılama anı: çizginin sonunda biraz daha açık bir bölüm
            _parryWindow = TrainingHUDBuilder.CreatePanel("Window", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1f, 0.5f),
                new Vector2(TrackWidth * 0.5f, 14f), new Vector2(TrackWidth * 0.4f, 4f), new Color(0.98f, 0.86f, 0.6f, 0.55f));
            _parryWindow.GetComponent<Image>().raycastTarget = false;

            _parryMarker = TrainingHUDBuilder.CreatePanel("Marker", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(-TrackWidth * 0.5f, 14f), new Vector2(13f, 13f), new Color(0.86f, 0.66f, 0.3f, 1f));
            _parryMarker.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _parryMarkerImage = _parryMarker.GetComponent<Image>();
            _parryMarkerImage.raycastTarget = false;

            _pips = new Image[3];
            for (int i = 0; i < _pips.Length; i++)
            {
                RectTransform p = TrainingHUDBuilder.CreatePanel("Pip" + i, rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                    new Vector2((i - 1) * 30f, 50f), new Vector2(11f, 11f), new Color(0.2f, 0.17f, 0.2f, 0.9f));
                p.localRotation = Quaternion.Euler(0f, 0f, 45f);
                _pips[i] = p.GetComponent<Image>();
                _pips[i].raycastTarget = false;
            }
            _parryRoot.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Genel
        // ------------------------------------------------------------------

        public void SetControls(string text)
        {
            if (_controls != null) _controls.text = text ?? "";
        }

        public void SetCrosshair(bool visible)
        {
            if (_dot != null) _dot.enabled = visible;
        }

        public void SetPrompt(string text)
        {
            if (_prompt == null) return;
            bool visible = !string.IsNullOrEmpty(text);
            if (visible && text != _lastPrompt)
            {
                _prompt.text = text;
                _lastPrompt = text;
            }
            if (_prompt.gameObject.activeSelf != visible) _prompt.gameObject.SetActive(visible);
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

        /// <summary>Takip yakınlığı (0..1): kenarlar koyulaşır.</summary>
        public void SetDread(float value01)
        {
            _vignetteBase = Mathf.Clamp01(value01);
        }

        /// <summary>Kalp atışında vinyet bir an daralır.</summary>
        public void Pulse(float strength)
        {
            _pulse = Mathf.Max(_pulse, Mathf.Clamp01(strength));
        }

        /// <summary>Darbe yeme / yakalanma: kenarlarda koyu kızıl bir an.</summary>
        public void Hurt(float strength)
        {
            _hurtAlpha = Mathf.Max(_hurtAlpha, Mathf.Clamp01(strength));
        }

        public void FadeTo(Color color, float targetAlpha, float seconds)
        {
            _fadeColor = color;
            _fadeTarget = Mathf.Clamp01(targetAlpha);
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / Mathf.Max(0.05f, seconds);
        }

        public void SetFadeImmediate(Color color, float alpha)
        {
            _fadeColor = color;
            _fadeAlpha = Mathf.Clamp01(alpha);
            _fadeTarget = _fadeAlpha;
            ApplyFade();
        }

        public bool FadeDone => Mathf.Approximately(_fadeAlpha, _fadeTarget);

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

        /// <summary>Sonda sakin ara yazı (sonuç paneli yerine).</summary>
        public void ShowCaption(string title, string line)
        {
            if (_captionTitle == null) return;
            _captionTitle.text = title;
            _captionLine.text = line;
            _captionTarget = 1f;
        }

        public void HideCaption()
        {
            _captionTarget = 0f;
        }

        // ------------------------------------------------------------------
        // Taht salonu: karşılama
        // ------------------------------------------------------------------

        public void SetParryVisible(bool visible)
        {
            if (_parryRoot != null && _parryRoot.activeSelf != visible) _parryRoot.SetActive(visible);
        }

        /// <summary>progress 0..1 (hamlenin yaklaşması), windowStart 0..1 (karşılama anının başladığı yer), ready: anın içinde mi.</summary>
        public void SetParry(float progress, float windowStart, bool ready)
        {
            if (_parryMarker == null) return;
            float x = Mathf.Lerp(-TrackWidth * 0.5f, TrackWidth * 0.5f, Mathf.Clamp01(progress));
            _parryMarker.anchoredPosition = new Vector2(x, 14f);
            float s = ready ? 17f : 12f;
            _parryMarker.sizeDelta = new Vector2(s, s);
            _parryMarkerImage.color = ready ? new Color(1f, 0.88f, 0.56f, 1f) : new Color(0.7f, 0.55f, 0.32f, 0.9f);
            _parryWindow.sizeDelta = new Vector2(TrackWidth * (1f - Mathf.Clamp01(windowStart)), ready ? 5f : 3f);
        }

        public void SetParryPips(int landed)
        {
            if (_pips == null) return;
            for (int i = 0; i < _pips.Length; i++)
            {
                _pips[i].color = i < landed ? new Color(0.92f, 0.76f, 0.42f, 1f) : new Color(0.2f, 0.17f, 0.2f, 0.9f);
            }
        }

        // ------------------------------------------------------------------
        // Tick
        // ------------------------------------------------------------------

        public void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                if (_subtitleTimer <= 0f && _subtitlePanel != null) _subtitlePanel.SetActive(false);
            }

            _pulse = Mathf.MoveTowards(_pulse, 0f, dt * 3.2f);
            if (_vignette != null)
            {
                float a = Mathf.Lerp(0.3f, 1f, _vignetteBase) + _pulse * 0.25f * _vignetteBase;
                _vignette.color = new Color(1f, 1f, 1f, Mathf.Clamp01(a) * VignetteMaxAlpha);
            }

            _hurtAlpha = Mathf.MoveTowards(_hurtAlpha, 0f, dt * 1.1f);
            if (_hurt != null) _hurt.color = new Color(1f, 1f, 1f, _hurtAlpha * 0.9f);

            if (!Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                ApplyFade();
            }

            if (_centerText != null && !Mathf.Approximately(_centerAlpha, _centerTarget))
            {
                _centerAlpha = Mathf.MoveTowards(_centerAlpha, _centerTarget, _centerSpeed * dt);
                _centerText.alpha = _centerAlpha;
            }

            if (_captionTitle != null && !Mathf.Approximately(_captionAlpha, _captionTarget))
            {
                _captionAlpha = Mathf.MoveTowards(_captionAlpha, _captionTarget, dt * 0.6f);
                _captionTitle.alpha = _captionAlpha;
                _captionLine.alpha = _captionAlpha;
            }
        }

        private void ApplyFade()
        {
            if (_fade != null) _fade.color = new Color(_fadeColor.r, _fadeColor.g, _fadeColor.b, _fadeAlpha);
        }
    }
}
