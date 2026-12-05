using System;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.PickpocketAndPlague
{
    /// <summary>
    /// Yankesici ve Veba'nın sade arayüzü (TrainingHUDBuilder'ın skor çubuğu / sonuç paneli yerine Yalın'ın oyunlarındaki dil):
    ///  - nişan noktası, ortanın altında [E] istemi,
    ///  - altta sıcak, koyu bir altyazı şeridi (konuşan adı renkli küçük satır, söz altında),
    ///  - karar anında altyazının üstünde aynı tonda ince bir seçenek şeridi: "[1] …" satırları, altında soluk italik açıklama
    ///    (fareyle de tıklanır; büyük düğme / renkli kart yok),
    ///  - kararmanın üstünde ortada sakin ara yazı (başlık + tek satır),
    ///  - alt kenarda küçük kontrol satırı, en üstte kararma.
    /// Görev paneli ortak <see cref="ObjectiveHUD"/>'dadır. MonoBehaviour değildir; yönetici kurar ve Tick ile günceller.
    /// </summary>
    public class PickpocketPlagueHud
    {
        private static readonly Color Strip = new Color(0.07f, 0.05f, 0.03f, 0.66f);
        private static readonly Color Cream = new Color(0.98f, 0.94f, 0.84f, 1f);
        private static readonly Color Brass = new Color(0.93f, 0.76f, 0.40f, 1f);
        private static readonly Color Dim = new Color(0.86f, 0.80f, 0.68f, 0.78f);

        private Image _dot;
        private TextMeshProUGUI _prompt;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private float _subtitleTimer;

        private GameObject _choicePanel;
        private TextMeshProUGUI _choiceTitle;
        private readonly TextMeshProUGUI[] _choiceLabels = new TextMeshProUGUI[3];
        private readonly GameObject[] _choiceRows = new GameObject[3];
        private Action<int> _onChoice;

        private TextMeshProUGUI _captionTitle;
        private TextMeshProUGUI _captionLine;
        private float _captionAlpha, _captionTarget;

        private TextMeshProUGUI _controls;
        private Image _fade;
        private float _fadeAlpha, _fadeTarget, _fadeSpeed = 1f;

        public float FadeAlpha => _fadeAlpha;
        public bool SubtitleVisible => _subtitleTimer > 0f;
        public bool ChoiceVisible => _choicePanel != null && _choicePanel.activeSelf;

        public void Build()
        {
            TrainingHUDBuilder.EnsureEventSystem();

            GameObject canvasGo = new GameObject("PickpocketPlague_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            RectTransform root = canvasGo.GetComponent<RectTransform>();

            RectTransform dot = Panel("CrosshairDot", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(5f, 5f), new Color(1f, 1f, 1f, 0.55f));
            _dot = dot.GetComponent<Image>();

            _prompt = Text("InteractPrompt", root, "", 34f, FontStyles.Bold, new Color(1f, 0.95f, 0.72f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(1100f, 56f));
            _prompt.outlineWidth = 0.15f;
            _prompt.outlineColor = new Color32(20, 12, 6, 170);
            _prompt.gameObject.SetActive(false);

            // Kontrol satırı
            RectTransform controlsBar = Panel("ControlsHintBar", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(1500f, 36f), new Color(0.06f, 0.04f, 0.02f, 0.45f));
            _controls = Text("ControlsHint", controlsBar, "", 19f, FontStyles.Normal, new Color(1f, 0.97f, 0.9f, 0.82f),
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Altyazı şeridi
            RectTransform sub = Panel("SubtitlePanel", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 64f), new Vector2(1300f, 124f), Strip);
            _subtitlePanel = sub.gameObject;
            _subtitleText = Text("SubtitleText", sub, "", 30f, FontStyles.Normal, Cream, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(28f, 8f, 28f, 8f);
            _subtitleText.lineSpacing = 4f;
            _subtitlePanel.SetActive(false);

            // Seçenek şeridi (altyazının üstünde)
            RectTransform choice = Panel("ChoicePanel", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 200f), new Vector2(1060f, 300f), Strip);
            _choicePanel = choice.gameObject;
            Panel("ChoiceRule", choice, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -54f), new Vector2(980f, 1f), new Color(0.93f, 0.76f, 0.40f, 0.35f));
            _choiceTitle = Text("ChoiceTitle", choice, "", 26f, FontStyles.Italic, Brass, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(1000f, 40f));
            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                Button btn = TrainingHUDBuilder.CreateButton("Choice_" + i, choice, "",
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -66f - i * 76f), new Vector2(1000f, 70f), new Color(0.98f, 0.94f, 0.84f, 0.04f),
                    () => { if (_onChoice != null) _onChoice(captured); });
                _choiceRows[i] = btn.gameObject;
                TextMeshProUGUI label = btn.GetComponentInChildren<TextMeshProUGUI>();
                TrainingVisualUtils.EnsureTurkishFontSupport(label);
                label.fontSize = 24f;
                label.fontStyle = FontStyles.Normal;
                label.color = Cream;
                label.alignment = TextAlignmentOptions.Left;
                label.margin = new Vector4(26f, 4f, 20f, 4f);
                label.lineSpacing = 2f;
                _choiceLabels[i] = label;
            }
            _choicePanel.SetActive(false);

            // Kararma + ara yazı (kararmanın üstünde)
            RectTransform fade = Panel("Fade", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0f, 0f, 0f, 0f));
            _fade = fade.GetComponent<Image>();

            _captionTitle = Text("CaptionTitle", root, "", 46f, FontStyles.Italic, Cream, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 46f), new Vector2(1400f, 70f));
            _captionTitle.outlineWidth = 0.14f;
            _captionTitle.outlineColor = new Color32(20, 12, 6, 200);
            _captionLine = Text("CaptionLine", root, "", 26f, FontStyles.Normal, new Color(0.98f, 0.94f, 0.84f, 0.95f),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -14f), new Vector2(1400f, 90f));
            _captionLine.outlineWidth = 0.14f;
            _captionLine.outlineColor = new Color32(20, 12, 6, 190);
            _captionTitle.alpha = 0f;
            _captionLine.alpha = 0f;
        }

        // ------------------------------------------------------------------
        public void SetPrompt(string text)
        {
            if (_prompt == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show && _prompt.text != text) _prompt.text = text;
            if (_prompt.gameObject.activeSelf != show) _prompt.gameObject.SetActive(show);
        }

        public void SetCrosshairVisible(bool visible)
        {
            if (_dot != null) _dot.enabled = visible;
        }

        public void SetControlsHint(string text)
        {
            if (_controls != null) _controls.text = text ?? string.Empty;
        }

        /// <summary>Altyazı: speaker boşsa iç ses (italik). Konuşan adı küçük, renkli üst satırda.</summary>
        public void ShowSubtitle(string speaker, string line, float seconds, string speakerHex = "E8C27A")
        {
            if (_subtitleText == null) return;
            if (string.IsNullOrEmpty(speaker))
            {
                _subtitleText.text = "<i>" + line + "</i>";
            }
            else
            {
                _subtitleText.text = "<size=22><color=#" + speakerHex + ">" + speaker + "</color></size>\n" + line;
            }
            _subtitlePanel.SetActive(true);
            _subtitleTimer = seconds;
        }

        public void HideSubtitle()
        {
            _subtitleTimer = 0f;
            if (_subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        /// <summary>Seçenek şeridini açar. options[i] = (ana satır, soluk açıklama). keys: istem önekleri ("[1]" / "[Yukarı]").</summary>
        public void ShowChoices(string title, string[] mains, string[] notes, string[] keys, Action<int> onChoice)
        {
            if (_choicePanel == null) return;
            _onChoice = onChoice;
            _choiceTitle.text = title ?? string.Empty;
            int n = Mathf.Min(3, mains.Length);
            for (int i = 0; i < 3; i++)
            {
                bool on = i < n;
                _choiceRows[i].SetActive(on);
                if (!on) continue;
                string note = notes != null && i < notes.Length && !string.IsNullOrEmpty(notes[i])
                    ? "\n<size=19><i><color=#D9CDB0>" + notes[i] + "</color></i></size>"
                    : string.Empty;
                _choiceLabels[i].text = "<color=#EEC267>" + keys[i] + "</color>  " + mains[i] + note;
            }
            RectTransform rt = _choicePanel.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1060f, 76f + n * 76f);
            _choicePanel.SetActive(true);
        }

        public void HideChoices()
        {
            _onChoice = null;
            if (_choicePanel != null) _choicePanel.SetActive(false);
        }

        public void ShowCaption(string title, string line)
        {
            if (_captionTitle == null) return;
            _captionTitle.text = title ?? string.Empty;
            _captionLine.text = line ?? string.Empty;
            _captionTarget = 1f;
        }

        public void HideCaption()
        {
            _captionTarget = 0f;
        }

        public void SetFadeImmediate(float a)
        {
            _fadeAlpha = _fadeTarget = Mathf.Clamp01(a);
            if (_fade != null) _fade.color = new Color(0f, 0f, 0f, _fadeAlpha);
        }

        public void FadeTo(float target, float seconds)
        {
            _fadeTarget = Mathf.Clamp01(target);
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / Mathf.Max(0.05f, seconds);
        }

        public void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                if (_subtitleTimer <= 0f && _subtitlePanel != null) _subtitlePanel.SetActive(false);
            }

            if (_fade != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fade.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }

            if (_captionTitle != null && !Mathf.Approximately(_captionAlpha, _captionTarget))
            {
                _captionAlpha = Mathf.MoveTowards(_captionAlpha, _captionTarget, dt * 1.4f);
                _captionTitle.alpha = _captionAlpha;
                _captionLine.alpha = _captionAlpha;
            }
        }

        // ------------------------------------------------------------------
        private static RectTransform Panel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot,
            Vector2 pos, Vector2 size, Color color)
        {
            RectTransform rt = TrainingHUDBuilder.CreatePanel(name, parent, aMin, aMax, pivot, pos, size, color);
            rt.GetComponent<Image>().raycastTarget = false;
            return rt;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, string content, float size, FontStyles style, Color color,
            TextAlignmentOptions align, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta)
        {
            TextMeshProUGUI t = TrainingHUDBuilder.CreateText(name, parent, content, size, style, color, align, aMin, aMax, pivot, pos, sizeDelta);
            TrainingVisualUtils.EnsureTurkishFontSupport(t);
            return t;
        }
    }
}
