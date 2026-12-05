using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Sessiz arayüz: altyazı (konuşanın adı renkli), etkileşim / seçim ipucu, ortada kısa başlık ("Sınır ırmağı — şafak"),
    /// sinema şeritleri, kararma, nişan noktası ve komuta anında alt kenarda dört emrin tek satırlık listesi (sayı, puan,
    /// moral çubuğu yok: moral sancaklarda görünür). Bütün yazılar TrainingHUDBuilder ile (Türkçe font desteği orada).
    /// </summary>
    public class BattlefieldHud
    {
        public const string SpeakerAlp = "<color=#E0B07A><b>Alp Ağa</b></color>\n";
        public const string SpeakerLala = "<color=#A8D8B0><b>Lala</b></color>\n";
        public const string SpeakerTurgut = "<color=#9DD0F0><b>Turgut</b></color>\n";
        public const string SpeakerHerald = "<color=#D8C8B0><b>Sancaktar</b></color>\n";
        public const string SpeakerSoldier = "<color=#C9C2B2><b>Bir asker</b></color>\n";
        public const string SpeakerSoldier2 = "<color=#B5AE9E><b>Öteki asker</b></color>\n";
        public const string SpeakerEnvoy = "<color=#9AA4C8><b>Karaca Bey'in elçisi</b></color>\n";
        public const string SpeakerThought = "<color=#B9C8FF><i>Bey (içinden)</i></color>\n";
        // 2026-12-05: babası meydanda düşene kadar kahraman veliahttır (iç sesi "Şehzade"); Alp Ağa'nın ilk "Beyim"inden sonra "Bey".
        public const string SpeakerThoughtPrince = "<color=#B9C8FF><i>Şehzade (içinden)</i></color>\n";
        public const string SpeakerFather = "<color=#E89A8A><b>Baban</b></color>\n";

        public const string SpeakerFatherMemory = "<color=#E89A8A><i>Baban (hatıra)</i></color>\n";
        public const string SpeakerChildMemory = "<color=#B9C8FF><i>Şehzade (hatıra)</i></color>\n";

        private TextMeshProUGUI _prompt;
        private TextMeshProUGUI _controls;
        private TextMeshProUGUI _caption;
        private TextMeshProUGUI _orders;
        private Image _dot;
        private Image _fade;
        private RectTransform _barTop, _barBottom;
        private GameObject _subPanel;
        private TextMeshProUGUI _subText;
        private TextMeshProUGUI _endTitle; // kararmanın üstünde, sade bölüm başlığı (hikâye sonu)

        private float _subTimer;
        private float _endTitleAlpha, _endTitleTarget;
        private float _fadeAlpha, _fadeTarget, _fadeSpeed = 1f;
        private float _bars, _barsTarget;
        private float _captionAlpha, _captionTarget, _captionTimer;
        private bool _captionQuick; // sol tıkla geçildi: hızlı söner
        private const float BarHeight = 64f;

        public float FadeAlpha => _fadeAlpha;
        public bool SubtitleVisible => _subTimer > 0f;

        public void Build()
        {
            GameObject canvasGo = new GameObject("Battlefield_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform root = canvasGo.GetComponent<RectTransform>();

            _barTop = TrainingHUDBuilder.CreatePanel("CinemaBarTop", root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, Vector2.zero, Color.black);
            _barTop.GetComponent<Image>().raycastTarget = false;
            _barBottom = TrainingHUDBuilder.CreatePanel("CinemaBarBottom", root, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, Vector2.zero, Color.black);
            _barBottom.GetComponent<Image>().raycastTarget = false;

            RectTransform dot = TrainingHUDBuilder.CreatePanel("CrosshairDot", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.5f));
            _dot = dot.GetComponent<Image>();
            _dot.raycastTarget = false;
            _dot.enabled = false;

            _caption = TrainingHUDBuilder.CreateText("Caption", root, "", 46f, FontStyles.Italic, new Color(1f, 0.95f, 0.86f, 0f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 120f), new Vector2(1400f, 80f));

            _prompt = TrainingHUDBuilder.CreateText("Prompt", root, "", 34f, FontStyles.Bold, new Color(1f, 0.93f, 0.72f, 1f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -120f), new Vector2(1200f, 60f));
            _prompt.gameObject.SetActive(false);

            _orders = TrainingHUDBuilder.CreateText("Orders", root, "", 26f, FontStyles.Normal, new Color(1f, 0.96f, 0.88f, 0.9f),
                TextAlignmentOptions.Bottom, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 52f), new Vector2(1700f, 40f));
            _orders.gameObject.SetActive(false);

            _controls = TrainingHUDBuilder.CreateText("ControlsHint", root, "", 21f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.7f),
                TextAlignmentOptions.Bottom, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(1700f, 36f));

            RectTransform sub = TrainingHUDBuilder.CreatePanel("SubtitlePanel", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 104f), new Vector2(1300f, 140f), new Color(0f, 0f, 0f, 0.6f));
            sub.GetComponent<Image>().raycastTarget = false;
            _subPanel = sub.gameObject;
            _subText = TrainingHUDBuilder.CreateText("SubtitleText", sub, "", 33f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _subText.margin = new Vector4(24f, 8f, 24f, 8f);
            _subPanel.SetActive(false);

            RectTransform fade = TrainingHUDBuilder.CreatePanel("Fade", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fade = fade.GetComponent<Image>();
            _fade.raycastTarget = false;

            // Kararmanın üstünde duran tek, sade başlık (Chapter I → II geçişindeki zaman atlaması başlığı gibi; kutu yok).
            _endTitle = TrainingHUDBuilder.CreateText("EndTitle", root, "", 52f, FontStyles.Normal, new Color(1f, 0.95f, 0.86f, 0f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1400f, 120f));
        }

        /// <summary>Karanlık ekranda sade bir başlık gösterir (kalıcı; kutu / buton / menü yok).</summary>
        public void ShowEndTitle(string text)
        {
            if (_endTitle == null) return;
            _endTitle.text = text ?? string.Empty;
            _endTitleTarget = 1f;
        }

        public void SetPrompt(string text)
        {
            if (_prompt == null) return;
            bool on = !string.IsNullOrEmpty(text);
            if (on && _prompt.text != text) _prompt.text = text;
            if (_prompt.gameObject.activeSelf != on) _prompt.gameObject.SetActive(on);
        }

        public void SetControls(string text)
        {
            if (_controls == null) return;
            string t = text ?? "";
            if (_controls.text != t) _controls.text = t;
            _controls.gameObject.SetActive(t.Length > 0);
        }

        public void SetOrders(string text)
        {
            if (_orders == null) return;
            bool on = !string.IsNullOrEmpty(text);
            if (on && _orders.text != text) _orders.text = text;
            if (_orders.gameObject.activeSelf != on) _orders.gameObject.SetActive(on);
        }

        public void SetDot(bool on)
        {
            if (_dot != null) _dot.enabled = on;
        }

        public void SetCinematic(bool on)
        {
            _barsTarget = on ? 1f : 0f;
        }

        public void Caption(string text, float seconds)
        {
            if (_caption == null) return;
            _caption.text = text;
            _captionTarget = 1f;
            _captionTimer = seconds;
            _captionQuick = false;
        }

        /// <summary>Yer / vakit yazısı ("Sınır ırmağı — şafak", "Kuşluk vakti") şu an ekranda mı (sönmeye başlamadı)?</summary>
        public bool CaptionVisible => _caption != null && _captionTimer > 0f;

        /// <summary>Yer / vakit yazısını hızlıca söndürür (sol tıkla geçme).</summary>
        public void HideCaption()
        {
            _captionTimer = 0f;
            _captionTarget = 0f;
            _captionQuick = true;
        }

        public void Say(string speaker, string line, float seconds)
        {
            if (_subText == null) return;
            _subText.text = speaker + line;
            _subPanel.SetActive(true);
            _subTimer = seconds;
        }

        public void HideSubtitle()
        {
            _subTimer = 0f;
            if (_subPanel != null) _subPanel.SetActive(false);
        }

        public void SetFadeImmediate(float a)
        {
            _fadeAlpha = _fadeTarget = Mathf.Clamp01(a);
            if (_fade != null) _fade.color = new Color(0f, 0f, 0f, _fadeAlpha);
        }

        public void FadeTo(float a, float seconds)
        {
            _fadeTarget = Mathf.Clamp01(a);
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / Mathf.Max(0.05f, seconds);
        }

        public void Tick(float dt)
        {
            if (_subTimer > 0f)
            {
                _subTimer -= dt;
                if (_subTimer <= 0f && _subPanel != null) _subPanel.SetActive(false);
            }
            if (_fade != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fade.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }
            if (!Mathf.Approximately(_bars, _barsTarget))
            {
                _bars = Mathf.MoveTowards(_bars, _barsTarget, dt * 1.4f);
                float h = Mathf.SmoothStep(0f, 1f, _bars) * BarHeight;
                if (_barTop != null) _barTop.sizeDelta = new Vector2(0f, h);
                if (_barBottom != null) _barBottom.sizeDelta = new Vector2(0f, h);
            }
            if (_caption != null)
            {
                if (_captionTimer > 0f)
                {
                    _captionTimer -= dt;
                    if (_captionTimer <= 0f) _captionTarget = 0f;
                }
                _captionAlpha = Mathf.MoveTowards(_captionAlpha, _captionTarget, dt * (_captionQuick ? 6f : 0.8f));
                Color c = _caption.color;
                c.a = _captionAlpha;
                _caption.color = c;
            }
            if (_endTitle != null && !Mathf.Approximately(_endTitleAlpha, _endTitleTarget))
            {
                _endTitleAlpha = Mathf.MoveTowards(_endTitleAlpha, _endTitleTarget, dt * 0.7f);
                Color e = _endTitle.color;
                e.a = _endTitleAlpha;
                _endTitle.color = e;
            }
        }
    }
}
