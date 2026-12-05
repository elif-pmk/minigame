using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.PrinceRoom
{
    /// <summary>
    /// Şehzadenin Odası arayüzü: nişan noktası, etkileşim ipucu, altyazı (Lala / iç ses), ekran kararması ve
    /// kararmanın üstünde duran ara yazı kartı. MonoBehaviour değildir; manager kurar ve Tick ile günceller.
    /// </summary>
    public class PrinceRoomHud
    {
        public const string SpeakerLala = "<color=#A8D8B0><b>Lala</b></color>\n";
        public const string SpeakerThought = "<color=#B9C8FF><i>Şehzade (içinden)</i></color>\n";
        public const string SpeakerBrother = "<color=#F2CF7A><b>Ağabeyin</b></color>\n";

        private TextMeshProUGUI _promptText;
        private TextMeshProUGUI _controlsText;
        private Image _dot;
        private Image _fadeImage;
        private TextMeshProUGUI _cardTitle;
        private TextMeshProUGUI _cardBody;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;

        private float _subtitleTimer;
        private bool _subtitleClickSkips = true;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;
        private float _cardAlpha;
        private float _cardTarget;
        private float _cardSpeed = 1f;

        public float FadeAlpha => _fadeAlpha;

        public void Build()
        {
            GameObject canvasGo = new GameObject("PrinceRoom_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvasGo.GetComponent<RectTransform>();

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
                new Vector2(0f, -110f), new Vector2(700f, 60f));
            _promptText.gameObject.SetActive(false);

            _controlsText = TrainingHUDBuilder.CreateText(
                "ControlsHint", root,
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  E / X: Etkileşim, Yat  •  H / Menu: Kart  •  Tab / View: Çıkış",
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

            // Ekran kararması (bundan sonra eklenenler karartmanın üstünde kalır)
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;

            // Ara yazı kartı (karanlığın üstünde)
            _cardTitle = TrainingHUDBuilder.CreateText(
                "CardTitle", root, "", 64f, FontStyles.Bold, new Color(0.96f, 0.88f, 0.68f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 50f), new Vector2(1500f, 100f));
            _cardBody = TrainingHUDBuilder.CreateText(
                "CardBody", root, "", 34f, FontStyles.Italic, new Color(0.86f, 0.86f, 0.95f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -40f), new Vector2(1400f, 140f));
            _cardTitle.alpha = 0f;
            _cardBody.alpha = 0f;
        }

        public void SetPrompt(string text)
        {
            if (_promptText == null) return;
            bool visible = !string.IsNullOrEmpty(text);
            if (visible && _promptText.text != text) _promptText.text = text;
            if (_promptText.gameObject.activeSelf != visible) _promptText.gameObject.SetActive(visible);
        }

        /// <summary>Nişan noktası ve tuş ipucu satırı (yatınca gizlenir).</summary>
        public void SetGameplayUiVisible(bool visible)
        {
            if (_dot != null) _dot.enabled = visible;
            if (_controlsText != null) _controlsText.gameObject.SetActive(visible);
            if (!visible) SetPrompt(null);
        }

        /// <summary>
        /// Altyazı gösterir. <paramref name="clickSkips"/> true (varsayılan): kendi zamanlayıcısıyla duran, akışı
        /// beklemeyen satır — ekrandayken sol tık (DialogueInput) onu hemen söndürür. false: satırı bir coroutine
        /// bekliyor (PrinceRoomManager.Say) ve tık orada tüketiliyor; burada tüketilmez.
        /// </summary>
        public void ShowSubtitle(string text, float seconds, bool clickSkips = true)
        {
            if (_subtitleText == null) return;
            _subtitleText.text = text;
            _subtitlePanel.SetActive(true);
            _subtitleTimer = seconds;
            _subtitleClickSkips = clickSkips;
        }

        public void HideSubtitle()
        {
            _subtitleTimer = 0f;
            if (_subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        /// <summary>Altyazı şu an ekranda mı?</summary>
        public bool SubtitleVisible => _subtitlePanel != null && _subtitlePanel.activeSelf;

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

        public void ShowCard(string title, string body, float fadeSeconds)
        {
            if (_cardTitle == null) return;
            _cardTitle.text = title ?? string.Empty;
            _cardBody.text = body ?? string.Empty;
            _cardTarget = 1f;
            _cardSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
        }

        public void HideCard(float fadeSeconds)
        {
            _cardTarget = 0f;
            _cardSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
        }

        public void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
            {
                // Akışı beklemeyen satır: sol tık satırı geçer (söndürür).
                if (_subtitleClickSkips && DialogueInput.TryConsumeAdvance())
                {
                    _subtitleTimer = 0f;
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

            if (_cardTitle != null && !Mathf.Approximately(_cardAlpha, _cardTarget))
            {
                _cardAlpha = Mathf.MoveTowards(_cardAlpha, _cardTarget, _cardSpeed * dt);
                _cardTitle.alpha = _cardAlpha;
                _cardBody.alpha = _cardAlpha;
            }
        }
    }
}
