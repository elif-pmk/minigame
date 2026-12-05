using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.SwordTraining
{
    /// <summary>
    /// Kılıç İdmanı arayüzü (TrainingHUDBuilder'ın skor çubuğu / sonuç paneli yerine, Yalın'ın oyunlarıyla aynı sade dil):
    ///  - Zamanlama: asıl işaret kuklanın / ağabeyin açık yerindeki parıltıdır; altta yalnızca ince, mürekkep renkli bir çizgi
    ///    ve üstünde gidip gelen küçük pirinç baklava (ortası = en iyi an). Renkli bant, puan lejandı yok.
    ///  - Darbe sırası: altı küçük baklava; vurulan darbe pirinç, sıyıran soluk, boşa giden koyu.
    ///  - Kısa geri bildirim: ortanın üstünde italik tek satır ("Temiz vuruş.") ve altında küçük anlatı satırı.
    ///  - Tur sonu: sonuç paneli yok; ortada sakin bir ara yazı, ardından görev panelindeki [E] / [R] istemi.
    ///  - Alt kenarda küçük kontrol satırı, en üstte kararma (geçişler).
    /// MonoBehaviour değildir; yönetici kurar ve Tick ile günceller.
    /// </summary>
    public class SwordHud
    {
        private const float TrackWidth = 440f;

        private static readonly Color Ink = new Color(0.06f, 0.04f, 0.02f, 0.55f);
        private static readonly Color Cream = new Color(0.98f, 0.94f, 0.84f, 1f);
        private static readonly Color Brass = new Color(0.93f, 0.76f, 0.40f, 1f);
        private static readonly Color BrassDim = new Color(0.66f, 0.53f, 0.32f, 1f);
        private static readonly Color MissDark = new Color(0.36f, 0.16f, 0.11f, 1f);
        private static readonly Color PipEmpty = new Color(0.98f, 0.94f, 0.84f, 0.22f);

        public RectTransform Root { get; private set; }

        private GameObject _timingRoot;
        private CanvasGroup _timingGroup;
        private RectTransform _track;
        private RectTransform _goodBand;
        private Image _goodBandImg;
        private RectTransform _marker;
        private Image _markerImg;
        private RectTransform _ghost;
        private TextMeshProUGUI _dirText;

        private Image[] _pips;
        private RectTransform _pipRow;

        private CanvasGroup _toastGroup;
        private TextMeshProUGUI _toastTitle;
        private TextMeshProUGUI _toastSub;
        private float _toastTimer;
        private float _toastDuration;

        private TextMeshProUGUI _captionTitle;
        private TextMeshProUGUI _captionLine;
        private float _captionAlpha;
        private float _captionTarget;

        private TextMeshProUGUI _controlsText;
        private Image _fade;

        public float TrackHalfWidth => TrackWidth * 0.5f;

        public void Build(int strikes)
        {
            TrainingHUDBuilder.EnsureEventSystem();

            GameObject canvasGo = new GameObject("Sword_HUD_Canvas");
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

            BuildTiming(strikes);
            BuildToast();
            BuildCaption();

            RectTransform controlsBar = Panel("ControlsHintBar", Root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1500f, 36f), new Color(0.06f, 0.04f, 0.02f, 0.45f));
            _controlsText = Text("ControlsHint", controlsBar, "", 19f, FontStyles.Normal, new Color(1f, 0.97f, 0.9f, 0.82f),
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        /// <summary>Kararma en sona eklenir (her şeyin üstünde). Hikâye arayüzü eklendikten sonra çağrılır.</summary>
        public void BuildFade()
        {
            if (_fade != null) return;
            RectTransform fade = Panel("Fade", Root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fade = fade.GetComponent<Image>();
        }

        private void BuildTiming(int strikes)
        {
            RectTransform root = new GameObject("TimingCue", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(Root, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 62f);
            root.sizeDelta = new Vector2(TrackWidth + 80f, 96f);
            _timingRoot = root.gameObject;
            _timingGroup = _timingRoot.AddComponent<CanvasGroup>();
            _timingGroup.blocksRaycasts = false;
            _timingGroup.interactable = false;

            // İnce mürekkep çizgi
            _track = Panel("Track", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 14f), new Vector2(TrackWidth, 4f), new Color(0.06f, 0.04f, 0.02f, 0.6f));
            // "İyi an" bölgesi: çizgi üstünde biraz daha açık, sıcak bir kesim (kolaylaştıkça genişler)
            _goodBand = Panel("GoodWindow", _track, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(TrackWidth * 0.3f, 4f), new Color(0.98f, 0.86f, 0.6f, 0.55f));
            _goodBandImg = _goodBand.GetComponent<Image>();
            // Uçlarda ve ortada küçük çentikler
            for (int s = -1; s <= 1; s++)
            {
                float h = s == 0 ? 12f : 8f;
                Panel("Tick", _track, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(s * TrackWidth * 0.5f, 0f), new Vector2(2f, h), new Color(0.98f, 0.9f, 0.7f, s == 0 ? 0.7f : 0.35f));
            }
            // Basılan yerin soluk izi (kasıtlı ıskalama kaymasını belli eder)
            _ghost = Diamond("PressedGhost", _track, 10f, new Color(1f, 0.95f, 0.85f, 0.3f));
            _ghost.gameObject.SetActive(false);
            // Gidip gelen pirinç baklava
            _marker = Diamond("Marker", _track, 14f, Brass);
            _markerImg = _marker.GetComponent<Image>();

            // Yön satırı (çizginin üstünde)
            _dirText = Text("DirectionCue", root, "", 22f, FontStyles.Normal, Cream, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(700f, 30f));
            _dirText.outlineWidth = 0.15f;
            _dirText.outlineColor = new Color32(20, 12, 6, 170);

            // Darbe sırası baklavaları
            _pipRow = new GameObject("StrikePips", typeof(RectTransform)).GetComponent<RectTransform>();
            _pipRow.SetParent(root, false);
            _pipRow.anchorMin = _pipRow.anchorMax = new Vector2(0.5f, 0f);
            _pipRow.pivot = new Vector2(0.5f, 0f);
            _pipRow.anchoredPosition = new Vector2(0f, 62f);
            _pipRow.sizeDelta = new Vector2(300f, 20f);
            int n = Mathf.Max(1, strikes);
            _pips = new Image[n];
            float spacing = 22f;
            for (int i = 0; i < n; i++)
            {
                RectTransform pip = Diamond("Pip_" + i, _pipRow, 9f, PipEmpty);
                pip.anchoredPosition = new Vector2((i - (n - 1) * 0.5f) * spacing, 0f);
                _pips[i] = pip.GetComponent<Image>();
            }
        }

        private void BuildToast()
        {
            RectTransform t = new GameObject("Toast", typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(Root, false);
            t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.5f);
            t.pivot = new Vector2(0.5f, 0.5f);
            t.anchoredPosition = new Vector2(0f, 190f);
            t.sizeDelta = new Vector2(1100f, 110f);
            _toastGroup = t.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;

            _toastTitle = Text("ToastTitle", t, "", 34f, FontStyles.Italic | FontStyles.Bold, Brass, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1000f, 48f));
            _toastTitle.outlineWidth = 0.16f;
            _toastTitle.outlineColor = new Color32(20, 12, 6, 190);
            _toastSub = Text("ToastSub", t, "", 23f, FontStyles.Italic, new Color(0.98f, 0.94f, 0.84f, 0.92f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1000f, 56f));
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
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(1300f, 80f));
            _captionLine.outlineWidth = 0.14f;
            _captionLine.outlineColor = new Color32(20, 12, 6, 190);
            _captionTitle.alpha = 0f;
            _captionLine.alpha = 0f;
        }

        // ------------------------------------------------------------------
        // Zamanlama
        // ------------------------------------------------------------------
        public void SetTimingVisible(bool visible)
        {
            if (_timingRoot != null) _timingRoot.SetActive(visible);
        }

        public void SetDirection(string text)
        {
            if (_dirText != null) _dirText.text = text ?? string.Empty;
        }

        /// <summary>İyi an bölgesinin yarı genişliği (0..1, imleç biriminde).</summary>
        public void SetGoodWindow(float halfWidth01)
        {
            if (_goodBand != null) _goodBand.sizeDelta = new Vector2(TrackWidth * Mathf.Clamp01(halfWidth01), 4f);
        }

        /// <summary>İmleç konumu (-1..1) ve o anki parlaklık (0..1): baklava iyi anda büyür ve açılır.</summary>
        public void SetMarker(float pos, float glow)
        {
            if (_marker == null) return;
            _marker.anchoredPosition = new Vector2(pos * TrackWidth * 0.5f, 0f);
            float s = 14f + 6f * glow;
            _marker.sizeDelta = new Vector2(s, s);
            if (_markerImg != null) _markerImg.color = Color.Lerp(BrassDim, new Color(1f, 0.93f, 0.7f, 1f), glow);
            if (_goodBandImg != null) _goodBandImg.color = new Color(0.98f, 0.86f, 0.6f, 0.35f + 0.4f * glow);
        }

        /// <summary>Yalnızca konum (kayma sırasında renk ShowGhost'taki gibi kalır).</summary>
        public void SetMarkerPosition(float pos)
        {
            if (_marker != null) _marker.anchoredPosition = new Vector2(pos * TrackWidth * 0.5f, 0f);
        }

        /// <summary>Kasıtlı ıskalama: baklava kayarken ilk basılan yer soluk iz olarak kalır.</summary>
        public void ShowGhost(float pos, bool forcedMiss)
        {
            if (_ghost == null) return;
            _ghost.anchoredPosition = new Vector2(pos * TrackWidth * 0.5f, 0f);
            _ghost.gameObject.SetActive(true);
            if (_markerImg != null) _markerImg.color = forcedMiss ? MissDark : BrassDim;
        }

        public void HideGhost()
        {
            if (_ghost != null) _ghost.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Darbe sırası
        // ------------------------------------------------------------------
        public void ResetPips()
        {
            if (_pips == null) return;
            for (int i = 0; i < _pips.Length; i++)
            {
                _pips[i].color = PipEmpty;
                _pips[i].rectTransform.sizeDelta = new Vector2(9f, 9f);
            }
        }

        public void SetPip(int index, int score)
        {
            if (_pips == null || index < 0 || index >= _pips.Length) return;
            Color c = score >= 7 ? Brass : (score > 0 ? BrassDim : MissDark);
            _pips[index].color = c;
            float s = score >= 7 ? 12f : 10f;
            _pips[index].rectTransform.sizeDelta = new Vector2(s, s);
        }

        /// <summary>Sıradaki darbe: baklava hafifçe büyür.</summary>
        public void MarkCurrentPip(int index)
        {
            if (_pips == null || index < 0 || index >= _pips.Length) return;
            _pips[index].color = new Color(0.98f, 0.94f, 0.84f, 0.55f);
            _pips[index].rectTransform.sizeDelta = new Vector2(11f, 11f);
        }

        // ------------------------------------------------------------------
        // Geri bildirim / ara yazı / kontroller / kararma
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

        public void HideCaption()
        {
            _captionTarget = 0f;
        }

        public void SetControlsHint(string text)
        {
            if (_controlsText != null) _controlsText.text = text ?? string.Empty;
        }

        public void SetFade01(float v)
        {
            if (_fade == null) BuildFade();
            _fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(v));
        }

        public static Color ToastColorFor(int score)
        {
            return score >= 7 ? Brass : (score > 0 ? new Color(0.9f, 0.8f, 0.62f, 1f) : new Color(0.86f, 0.7f, 0.62f, 1f));
        }

        public void Tick(float dt)
        {
            if (_toastGroup != null)
            {
                if (_toastTimer > 0f)
                {
                    _toastTimer -= dt;
                    float elapsed = _toastDuration - _toastTimer;
                    float a = Mathf.Min(Mathf.Clamp01(elapsed / 0.15f), Mathf.Clamp01(_toastTimer / 0.6f));
                    _toastGroup.alpha = a;
                }
                else if (_toastGroup.alpha > 0f)
                {
                    _toastGroup.alpha = 0f;
                }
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

        private static RectTransform Diamond(string name, Transform parent, float size, Color color)
        {
            RectTransform rt = Panel(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(size, size), color);
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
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
