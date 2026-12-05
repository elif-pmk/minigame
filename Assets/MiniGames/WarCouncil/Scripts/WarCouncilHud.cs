using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.WarCouncil
{
    /// <summary>
    /// Otağ sahnesinin sessiz arayüzü: nişan noktası, etkileşim ipucu (GameInput.Hint ile), kısa altyazı (konuşan adı renkli),
    /// okunan keşif raporu için kâğıt paneli, sinema şeritleri ve ekran kararması. Görev paneli ortak ObjectiveHUD'dadır.
    /// Skor paneli ya da menü yok. MonoBehaviour değildir; manager kurar ve Tick ile günceller.
    /// </summary>
    public class WarCouncilHud
    {
        public const string SpeakerAlp = "<color=#E8A07A><b>Alp Ağa</b></color>\n";
        public const string SpeakerTurgut = "<color=#8FB8F0><b>Turgut</b></color>\n";
        public const string SpeakerLala = "<color=#A8D8B0><b>Lala</b></color>\n";
        public const string SpeakerScout = "<color=#D9C7A0><b>Keşif eri</b></color>\n";
        public const string SpeakerServant = "<color=#C9B79A><b>Sakacı</b></color>\n";
        // 2026-12-05: baba sağ ve seferde; kahraman bu sahnede veliahttır (bey, Battlefield'da babası düşünce olur).
        public const string SpeakerHero = "<color=#F2D27A><b>Şehzade</b></color>\n";
        public const string SpeakerThought = "<color=#B9C8FF><i>Şehzade (içinden)</i></color>\n";
        public const string SpeakerFather = "<color=#E89A8A><b>Baban</b></color>\n";
        public const string SpeakerSoldiers = "<color=#B0A898><b>Askerler (fısıltı)</b></color>\n";
        // Ordugâh girişi
        public const string SpeakerOldSipahi = "<color=#C8B48A><b>Yaşlı sipahi</b></color>\n";
        public const string SpeakerHekim = "<color=#C4A8D8><b>Hekim</b></color>\n";
        public const string SpeakerCook = "<color=#D8B890><b>Aşçı</b></color>\n";
        public const string SpeakerBoy = "<color=#C9D9E8><b>Saka çocuğu</b></color>\n";
        public const string SpeakerHalfBrother = "<color=#9FC9B8><b>Üvey kardeş</b></color>\n";
        public const string SpeakerAkinci = "<color=#8FA8C8><b>Akıncılar (fısıltı)</b></color>\n";
        public const string SpeakerSeyis = "<color=#C9B79A><b>Seyis</b></color>\n";

        private TextMeshProUGUI _promptText;
        private TextMeshProUGUI _controlsText;
        private Image _dot;
        private Image _fadeImage;
        private RectTransform _barTop, _barBottom;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private GameObject _notePanel;
        private TextMeshProUGUI _noteTitle, _noteBody, _noteFooter;

        private float _subtitleTimer;
        private float _fadeAlpha, _fadeTarget, _fadeSpeed = 1f;
        private float _bars, _barsTarget;
        private const float BarHeight = 72f;

        public bool NoteOpen => _notePanel != null && _notePanel.activeSelf;
        public bool SubtitleVisible => _subtitleTimer > 0f;

        public void Build()
        {
            GameObject canvasGo = new GameObject("WarCouncil_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform root = canvasGo.GetComponent<RectTransform>();

            _barTop = TrainingHUDBuilder.CreatePanel("CinemaBarTop", root,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero, Color.black);
            _barTop.GetComponent<Image>().raycastTarget = false;
            _barBottom = TrainingHUDBuilder.CreatePanel("CinemaBarBottom", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero, Color.black);
            _barBottom.GetComponent<Image>().raycastTarget = false;

            RectTransform dot = TrainingHUDBuilder.CreatePanel("CrosshairDot", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f),
                new Color(1f, 1f, 1f, 0.55f));
            _dot = dot.GetComponent<Image>();
            _dot.raycastTarget = false;

            _promptText = TrainingHUDBuilder.CreateText("InteractPrompt", root, "", 32f, FontStyles.Bold,
                new Color(1f, 0.93f, 0.72f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(1100f, 110f));
            _promptText.gameObject.SetActive(false);

            _controlsText = TrainingHUDBuilder.CreateText("ControlsHint", root,
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  E / X: Etkileşim  •  H / Menu: Kart  •  Tab / View: Çıkış",
                22f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(1500f, 40f));

            RectTransform subPanel = TrainingHUDBuilder.CreatePanel("SubtitlePanel", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 100f), new Vector2(1300f, 140f), new Color(0f, 0f, 0f, 0.6f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText("SubtitleText", subPanel, "", 32f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(24f, 8f, 24f, 8f);
            _subtitlePanel.SetActive(false);

            // Keşif raporu: eski kâğıt rengi panel (ekranın sağında; harita görünür kalsın)
            RectTransform note = TrainingHUDBuilder.CreatePanel("NotePanel", root,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-70f, 60f), new Vector2(620f, 400f), new Color(0.86f, 0.79f, 0.62f, 0.97f));
            note.GetComponent<Image>().raycastTarget = false;
            RectTransform inner = TrainingHUDBuilder.CreatePanel("NoteInner", note,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, -24f),
                new Color(0.93f, 0.88f, 0.74f, 1f));
            inner.GetComponent<Image>().raycastTarget = false;
            _notePanel = note.gameObject;
            Color ink = new Color(0.22f, 0.14f, 0.08f, 1f);
            _noteTitle = TrainingHUDBuilder.CreateText("NoteTitle", inner, "", 28f, FontStyles.Bold, ink, TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(-56f, 50f));
            _noteBody = TrainingHUDBuilder.CreateText("NoteBody", inner, "", 30f, FontStyles.Italic, ink, TextAlignmentOptions.TopLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(-56f, -150f));
            _noteFooter = TrainingHUDBuilder.CreateText("NoteFooter", inner, "", 22f, FontStyles.Normal,
                new Color(0.40f, 0.30f, 0.20f, 1f), TextAlignmentOptions.BottomRight,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(-56f, 34f));
            _notePanel.SetActive(false);

            RectTransform fade = TrainingHUDBuilder.CreatePanel("Fade", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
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

        public void SetGameplayUiVisible(bool visible)
        {
            if (_dot != null) _dot.enabled = visible;
            if (_controlsText != null) _controlsText.gameObject.SetActive(visible);
            if (!visible) SetPrompt(null);
        }

        public void SetCinematic(bool on)
        {
            _barsTarget = on ? 1f : 0f;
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

        public void ShowNote(string title, string body, string footer)
        {
            if (_notePanel == null) return;
            _noteTitle.text = title;
            _noteBody.text = body;
            _noteFooter.text = footer;
            _notePanel.SetActive(true);
        }

        public void HideNote()
        {
            if (_notePanel != null) _notePanel.SetActive(false);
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
            if (!Mathf.Approximately(_bars, _barsTarget))
            {
                _bars = Mathf.MoveTowards(_bars, _barsTarget, dt * 1.4f);
                float h = Mathf.SmoothStep(0f, 1f, _bars) * BarHeight;
                if (_barTop != null) _barTop.sizeDelta = new Vector2(0f, h);
                if (_barBottom != null) _barBottom.sizeDelta = new Vector2(0f, h);
            }
        }
    }
}
