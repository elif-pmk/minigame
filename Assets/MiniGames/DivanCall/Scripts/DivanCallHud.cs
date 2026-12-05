using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.DivanCall
{
    /// <summary>
    /// Divan sahnesinin arayüzü: nişan noktası, etkileşim ipucu, altyazı (konuşan adı renkli), sinema şeritleri
    /// (konuşma boyunca üstte ve altta ince siyah bant) ve ekran kararması. MonoBehaviour değildir; manager kurar ve
    /// Tick ile günceller. Bütün yazılar TrainingHUDBuilder ile kurulur (Türkçe font desteği orada eklenir).
    /// </summary>
    public class DivanCallHud
    {
        public const string SpeakerLala = "<color=#A8D8B0><b>Lala</b></color>\n";
        public const string SpeakerThought = "<color=#B9C8FF><i>Şehzade (içinden)</i></color>\n";
        public const string SpeakerEmperor = "<color=#F2D27A><b>İmparator</b></color>\n";
        public const string SpeakerFather = "<color=#E89A8A><b>Baban</b></color>\n";
        // Chapter II: evde kalan tek ağabey = Chapter I'in küçük ağabeyi (lacivert kaftan) — aynı renk
        public const string SpeakerBrother = "<color=#9DB8F0><b>Ağabeyin</b></color>\n";
        // Chapter I: iki ağabey (büyük = yeşil kaftan, babayla sefere gider; küçük = lacivert kaftan, evde kalır)
        public const string SpeakerElderBrother = "<color=#9FD49A><b>Büyük ağabeyin</b></color>\n";
        public const string SpeakerYoungerBrother = "<color=#9DB8F0><b>Küçük ağabeyin</b></color>\n";
        public const string SpeakerScribe = "<color=#D9C7A0><b>Kâtip</b></color>\n";
        public const string SpeakerAga = "<color=#C9B79A><b>Divan ağası</b></color>\n";
        public const string SpeakerVizier = "<color=#8FD0CF><b>Vezir</b></color>\n";
        public const string SpeakerDivan = "<color=#D8C8B0><b>Divan</b></color>\n";

        private TextMeshProUGUI _promptText;
        private TextMeshProUGUI _controlsText;
        private Image _dot;
        private Image _fadeImage;
        private RectTransform _barTop;
        private RectTransform _barBottom;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;

        private float _subtitleTimer;
        private int _subtitleId;
        private bool _subtitleHeld;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;
        private float _bars;
        private float _barsTarget;

        private const float BarHeight = 72f;

        public float FadeAlpha => _fadeAlpha;
        public int CurrentSubtitleId => _subtitleId;

        public void Build()
        {
            GameObject canvasGo = new GameObject("DivanCall_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvasGo.GetComponent<RectTransform>();

            // Sinema şeritleri (en altta: altyazı ve ipuçları üstlerinde kalır)
            _barTop = TrainingHUDBuilder.CreatePanel(
                "CinemaBarTop", root,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 0f), new Color(0f, 0f, 0f, 1f));
            _barTop.GetComponent<Image>().raycastTarget = false;
            _barBottom = TrainingHUDBuilder.CreatePanel(
                "CinemaBarBottom", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 0f), new Color(0f, 0f, 0f, 1f));
            _barBottom.GetComponent<Image>().raycastTarget = false;

            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.55f));
            _dot = dot.GetComponent<Image>();
            _dot.raycastTarget = false;

            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", root, "", 36f, FontStyles.Bold, new Color(1f, 0.93f, 0.72f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(800f, 60f));
            _promptText.gameObject.SetActive(false);

            _controlsText = TrainingHUDBuilder.CreateText(
                "ControlsHint", root,
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  E / X: Etkileşim  •  H / Menu: Kart  •  Tab / View: Çıkış",
                22f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.75f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(1500f, 40f));

            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 100f), new Vector2(1300f, 150f), new Color(0f, 0f, 0f, 0.62f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 34f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(24f, 8f, 24f, 8f);
            _subtitlePanel.SetActive(false);

            // Ekran kararması (en üstte)
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;
        }

        public void SetPrompt(string text)
        {
            if (_promptText == null) return;
            bool visible = !string.IsNullOrEmpty(text);
            if (visible && _promptText.text != text) _promptText.text = text;
            if (_promptText.gameObject.activeSelf != visible) _promptText.gameObject.SetActive(visible);
        }

        /// <summary>Nişan noktası ve tuş ipucu satırı (sinematik anlarda gizlenir).</summary>
        public void SetGameplayUiVisible(bool visible)
        {
            if (_dot != null) _dot.enabled = visible;
            if (_controlsText != null) _controlsText.gameObject.SetActive(visible);
            if (!visible) SetPrompt(null);
        }

        /// <summary>Sinema şeritlerini yavaşça açar/kapatır.</summary>
        public void SetCinematic(bool on)
        {
            _barsTarget = on ? 1f : 0f;
        }

        /// <summary>
        /// Altyazı gösterir; dönen kimlik <see cref="HideSubtitle(int)"/> / <see cref="ReleaseSubtitle"/> içindir.
        /// held=true: satırı bir coroutine bekliyor (sol tıkla geçmeyi o yapar; Tick tığı tüketmez).
        /// held=false: kendiliğinden sönen satır; Tick sol tıkla (DialogueInput) erken söndürür.
        /// </summary>
        public int ShowSubtitle(string text, float seconds, bool held = false)
        {
            _subtitleId++;
            _subtitleHeld = held;
            if (_subtitleText == null) return _subtitleId;
            _subtitleText.text = text;
            _subtitlePanel.SetActive(true);
            _subtitleTimer = seconds;
            return _subtitleId;
        }

        public void HideSubtitle()
        {
            _subtitleTimer = 0f;
            _subtitleHeld = false;
            if (_subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        /// <summary>Yalnızca hâlâ ekrandaki satır bu kimlikteyse gizler (araya başka satır girdiyse dokunmaz).</summary>
        public void HideSubtitle(int id)
        {
            if (id == _subtitleId) HideSubtitle();
        }

        /// <summary>Satırı bekleyen coroutine bıraktı; kalan süresi Tick'te sol tıkla geçilebilir.</summary>
        public void ReleaseSubtitle(int id)
        {
            if (id == _subtitleId) _subtitleHeld = false;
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

        /// <summary>Her kare. Kendiliğinden sönen (held olmayan) satır sol tıkla geçildiyse true döner.</summary>
        public bool Tick(float dt)
        {
            bool skipped = false;
            if (_subtitleTimer > 0f)
            {
                if (!_subtitleHeld && DialogueInput.TryConsumeAdvance())
                {
                    HideSubtitle();
                    skipped = true;
                }
                else
                {
                    _subtitleTimer -= dt;
                    if (_subtitleTimer <= 0f && _subtitlePanel != null)
                    {
                        _subtitlePanel.SetActive(false);
                    }
                }
            }

            if (_fadeImage != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }

            if (!Mathf.Approximately(_bars, _barsTarget))
            {
                _bars = Mathf.MoveTowards(_bars, _barsTarget, dt * 1.4f);
                float h = Mathf.SmoothStep(0f, 1f, _bars) * BarHeight;
                if (_barTop != null) _barTop.sizeDelta = new Vector2(0f, h);
                if (_barBottom != null) _barBottom.sizeDelta = new Vector2(0f, h);
            }
            return skipped;
        }
    }
}
