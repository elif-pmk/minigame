using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.BoarChase
{
    /// <summary>
    /// Domuz Kovalamacası arayüzü — TrainingHUDBuilder'ın başlık çubuğu / skor satırları / sonuç paneli ve kırmızı
    /// çerçeve yerine Yalın'ın oyunlarıyla (ve yeni Okçuluk / Kılıç ile) aynı sade dil:
    ///  - Kısa geri bildirim: ortanın üstünde italik tek satır ve altında küçük anlatı satırı (birkaç saniyede söner).
    ///  - Kovalamaca sonu: sonuç paneli, puan, "Tekrar Dene" menüsü yok; ortada sakin bir ara yazı (hub) ve görev
    ///    panelindeki [E] / [R] istemi. Hikâyede ara yazı da yok: ağabey ve atlı ulak altyazıyla konuşur.
    ///  - Nefes: alt ortada ince pirinç çizgi; yalnızca nefes azalınca belirir.
    ///  - Alt kenarda küçük kontrol satırı, en üstte kararma (geçişler).
    /// Tehlike hissi ekrana boya çalarak değil, post-process vinyetiyle verilir (yönetici ayarlar).
    /// MonoBehaviour değildir; yönetici kurar ve Tick ile günceller.
    /// </summary>
    public class BoarChaseHud
    {
        private const float BreathWidth = 300f;

        public static readonly Color Cream = new Color(0.98f, 0.94f, 0.84f, 1f);
        public static readonly Color Brass = new Color(0.93f, 0.76f, 0.40f, 1f);
        public static readonly Color Rust = new Color(0.90f, 0.58f, 0.42f, 1f);
        public static readonly Color Calm = new Color(0.86f, 0.90f, 0.78f, 1f);

        public RectTransform Root { get; private set; }

        private CanvasGroup _toastGroup;
        private TextMeshProUGUI _toastTitle;
        private TextMeshProUGUI _toastSub;
        private float _toastTimer;
        private float _toastDuration;

        private TextMeshProUGUI _captionTitle;
        private TextMeshProUGUI _captionLine;
        private float _captionAlpha;
        private float _captionTarget;

        private CanvasGroup _breathGroup;
        private RectTransform _breathFill;
        private Image _breathFillImg;
        private float _breathAlpha;
        private bool _breathAllowed = true;

        private CanvasGroup _controlsGroup;
        private TextMeshProUGUI _controlsText;
        private float _controlsTarget = 1f;
        private Image _fade;

        public void Build()
        {
            TrainingHUDBuilder.EnsureEventSystem();

            GameObject canvasGo = new GameObject("BoarChase_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            Root = canvasGo.GetComponent<RectTransform>();

            BuildToast();
            BuildCaption();
            BuildBreath();

            RectTransform controlsBar = Panel("ControlsHintBar", Root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1500f, 36f), new Color(0.06f, 0.04f, 0.02f, 0.45f));
            _controlsGroup = controlsBar.gameObject.AddComponent<CanvasGroup>();
            _controlsGroup.blocksRaycasts = false;
            _controlsText = Text("ControlsHint", controlsBar, "", 19f, FontStyles.Normal, new Color(1f, 0.97f, 0.9f, 0.82f),
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        /// <summary>Kararma en sona eklenir (her şeyin, ağabeyin altyazı şeridinin de üstünde).</summary>
        public void BuildFade()
        {
            if (_fade != null || Root == null) return;
            RectTransform fade = Panel("Fade", Root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fade = fade.GetComponent<Image>();
        }

        private void BuildToast()
        {
            RectTransform t = new GameObject("Toast", typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(Root, false);
            t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.5f);
            t.pivot = new Vector2(0.5f, 0.5f);
            t.anchoredPosition = new Vector2(0f, 200f);
            t.sizeDelta = new Vector2(1100f, 110f);
            _toastGroup = t.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;

            _toastTitle = Text("ToastTitle", t, "", 32f, FontStyles.Italic, Brass, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1000f, 46f));
            _toastTitle.outlineWidth = 0.16f;
            _toastTitle.outlineColor = new Color32(20, 12, 6, 190);
            _toastSub = Text("ToastSub", t, "", 22f, FontStyles.Italic, new Color(0.98f, 0.94f, 0.84f, 0.92f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(1000f, 56f));
            _toastSub.outlineWidth = 0.14f;
            _toastSub.outlineColor = new Color32(20, 12, 6, 170);
        }

        private void BuildCaption()
        {
            _captionTitle = Text("CaptionTitle", Root, "", 46f, FontStyles.Italic, Cream, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1300f, 70f));
            _captionTitle.outlineWidth = 0.14f;
            _captionTitle.outlineColor = new Color32(20, 12, 6, 200);
            _captionLine = Text("CaptionLine", Root, "", 26f, FontStyles.Normal, new Color(0.98f, 0.94f, 0.84f, 0.95f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(1300f, 96f));
            _captionLine.outlineWidth = 0.14f;
            _captionLine.outlineColor = new Color32(20, 12, 6, 190);
            _captionTitle.alpha = 0f;
            _captionLine.alpha = 0f;
        }

        private void BuildBreath()
        {
            RectTransform root = new GameObject("Breath", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(Root, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 64f);
            root.sizeDelta = new Vector2(BreathWidth + 140f, 22f);
            _breathGroup = root.gameObject.AddComponent<CanvasGroup>();
            _breathGroup.alpha = 0f;
            _breathGroup.blocksRaycasts = false;

            RectTransform track = Panel("BreathTrack", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(BreathWidth, 3f), new Color(0.06f, 0.04f, 0.02f, 0.6f));
            _breathFill = Panel("BreathFill", track, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(BreathWidth, 3f), Brass);
            _breathFillImg = _breathFill.GetComponent<Image>();

            TextMeshProUGUI label = Text("BreathLabel", root, "nefes", 17f, FontStyles.Italic, new Color(0.98f, 0.94f, 0.84f, 0.8f),
                TextAlignmentOptions.Right, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-BreathWidth * 0.5f - 12f, 1f), new Vector2(120f, 22f));
            label.outlineWidth = 0.12f;
            label.outlineColor = new Color32(20, 12, 6, 160);
        }

        // ------------------------------------------------------------------
        public void ShowToast(string title, string sub, Color titleColor, float duration = 2.4f)
        {
            if (_toastTitle == null) return;
            _toastTitle.text = title ?? string.Empty;
            _toastTitle.color = titleColor;
            _toastSub.text = sub ?? string.Empty;
            _toastDuration = Mathf.Max(0.5f, duration);
            _toastTimer = _toastDuration;
            _toastGroup.alpha = 0f;
        }

        public void HideToast()
        {
            _toastTimer = 0f;
            if (_toastGroup != null) _toastGroup.alpha = 0f;
        }

        public void ShowCaption(string title, string line)
        {
            if (_captionTitle == null) return;
            _captionTitle.text = title ?? string.Empty;
            _captionLine.text = line ?? string.Empty;
            _captionTarget = 1f;
        }

        public void HideCaption(bool instant = false)
        {
            _captionTarget = 0f;
            if (instant && _captionTitle != null)
            {
                _captionAlpha = 0f;
                _captionTitle.alpha = 0f;
                _captionLine.alpha = 0f;
            }
        }

        public void SetControlsHint(string text)
        {
            if (_controlsText != null) _controlsText.text = text ?? string.Empty;
        }

        public void SetControlsVisible(bool visible)
        {
            _controlsTarget = visible ? 1f : 0f;
        }

        /// <summary>Nefes çizgisi: stamina 0..1. Yalnızca nefes azalmışken (ya da depar sürerken) belirir.</summary>
        public void SetBreath(float stamina, bool sprinting)
        {
            if (_breathFill == null) return;
            float v = Mathf.Clamp01(stamina);
            _breathFill.sizeDelta = new Vector2(BreathWidth * v, 3f);
            _breathFillImg.color = v > 0.25f ? Brass : Color.Lerp(new Color(0.62f, 0.30f, 0.20f, 1f), Brass, v / 0.25f);
            float target = _breathAllowed && (v < 0.97f || sprinting) ? 1f : 0f;
            _breathAlpha = Mathf.MoveTowards(_breathAlpha, target, Time.deltaTime * (target > 0f ? 4f : 1.5f));
            _breathGroup.alpha = _breathAlpha;
        }

        public void SetBreathAllowed(bool allowed)
        {
            _breathAllowed = allowed;
            if (!allowed && _breathGroup != null)
            {
                _breathAlpha = 0f;
                _breathGroup.alpha = 0f;
            }
        }

        public void SetFade01(float v)
        {
            if (_fade == null) BuildFade();
            if (_fade != null) _fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(v));
        }

        public void Tick(float dt)
        {
            if (_toastGroup != null)
            {
                if (_toastTimer > 0f)
                {
                    _toastTimer -= dt;
                    float elapsed = _toastDuration - _toastTimer;
                    _toastGroup.alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.2f), Mathf.Clamp01(_toastTimer / 0.7f));
                }
                else if (_toastGroup.alpha > 0f)
                {
                    _toastGroup.alpha = 0f;
                }
            }

            if (_captionTitle != null && !Mathf.Approximately(_captionAlpha, _captionTarget))
            {
                _captionAlpha = Mathf.MoveTowards(_captionAlpha, _captionTarget, dt * 1.2f);
                _captionTitle.alpha = _captionAlpha;
                _captionLine.alpha = _captionAlpha;
            }

            if (_controlsGroup != null && !Mathf.Approximately(_controlsGroup.alpha, _controlsTarget))
            {
                _controlsGroup.alpha = Mathf.MoveTowards(_controlsGroup.alpha, _controlsTarget, dt * 2f);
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
            t.raycastTarget = false;
            return t;
        }
    }
}
