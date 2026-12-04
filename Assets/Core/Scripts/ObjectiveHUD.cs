using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// Tüm oyunlarda sol üstte duran ortak "GÖREV" paneli.
    /// Kullanım:
    ///   ObjectiveHUD.Set("Kardeşini bul", "Tur 1/3  •  Süre: 90 sn");
    ///   ObjectiveHUD.SetDetail("Bulunan: 2/3");      // yalnız alt satırı günceller
    ///   ObjectiveHUD.TopOffset = 120f;              // üstte tam genişlikte bir çubuk varsa altına iner
    ///   ObjectiveHUD.Hide();
    /// Panel sahneye özeldir; sahne değişince kendiliğinden yok olur, bir sonraki Set çağrısında yeniden kurulur.
    /// </summary>
    public static class ObjectiveHUD
    {
        private static Canvas _canvas;
        private static RectTransform _panel;
        private static TextMeshProUGUI _objectiveText;
        private static TextMeshProUGUI _detailText;
        private static TextMeshProUGUI _helpText;
        private static ObjectiveHUDView _view;
        private static float _topOffset;

        /// <summary>Panelin ekranın üstünden ne kadar aşağıda duracağı (1920x1080 referans pikseli).</summary>
        public static float TopOffset
        {
            get => _topOffset;
            set
            {
                _topOffset = value;
                if (_panel != null) _panel.anchoredPosition = new Vector2(28f, -28f - _topOffset);
            }
        }

        public static string CurrentObjective { get; private set; } = string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _topOffset = 0f;
            CurrentObjective = string.Empty;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // Her sahne kendi yerleşimini seçer: önceki sahnenin ofseti taşınmasın.
        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene,
            UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single) _topOffset = 0f;
        }

        /// <summary>Görevi değiştirir. Metin değiştiyse panel kısaca parlar (yeni görev vurgusu).</summary>
        public static void Set(string objective, string detail = null)
        {
            EnsureBuilt();
            objective = objective ?? string.Empty;
            bool changed = objective != CurrentObjective;
            CurrentObjective = objective;
            _objectiveText.text = objective;
            SetDetailInternal(detail);
            _canvas.gameObject.SetActive(true);
            RefreshHelp();
            if (changed && _view != null) _view.Pulse();
        }

        /// <summary>Sadece alt satırı (ilerleme, sayaç vb.) günceller; vurgu yapmaz.</summary>
        public static void SetDetail(string detail)
        {
            if (_canvas == null) return;
            SetDetailInternal(detail);
        }

        public static void Hide()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        public static void Show()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(true);
        }

        internal static void RefreshHelp()
        {
            if (_helpText == null) return;
            bool has = MissionBriefing.HasBriefing;
            _helpText.gameObject.SetActive(has);
            if (has) _helpText.text = GameInput.Hint("[H] Nasıl oynanır?", "[Menu] Nasıl oynanır?");
        }

        private static void SetDetailInternal(string detail)
        {
            bool has = !string.IsNullOrEmpty(detail);
            _detailText.gameObject.SetActive(has);
            if (has) _detailText.text = detail;
        }

        private static void EnsureBuilt()
        {
            if (_canvas != null) return;

            CurrentObjective = string.Empty;
            GameObject canvasGo = new GameObject("Objective_HUD_Canvas");
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 90;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Panel (yüksekliği içeriğe göre büyür)
            GameObject panelGo = new GameObject("ObjectivePanel");
            panelGo.transform.SetParent(canvasGo.transform, false);
            _panel = panelGo.AddComponent<RectTransform>();
            _panel.anchorMin = new Vector2(0f, 1f);
            _panel.anchorMax = new Vector2(0f, 1f);
            _panel.pivot = new Vector2(0f, 1f);
            _panel.anchoredPosition = new Vector2(28f, -28f - _topOffset);
            _panel.sizeDelta = new Vector2(470f, 100f);

            Image bg = panelGo.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.05f, 0.07f, 0.74f);
            bg.raycastTarget = false;

            VerticalLayoutGroup layout = panelGo.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(26, 18, 12, 14);
            layout.spacing = 3f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = panelGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            // Sol altın şerit (layout dışında)
            GameObject accentGo = new GameObject("Accent");
            accentGo.transform.SetParent(panelGo.transform, false);
            RectTransform accent = accentGo.AddComponent<RectTransform>();
            accent.anchorMin = new Vector2(0f, 0f);
            accent.anchorMax = new Vector2(0f, 1f);
            accent.pivot = new Vector2(0f, 0.5f);
            accent.anchoredPosition = Vector2.zero;
            accent.sizeDelta = new Vector2(6f, 0f);
            Image accentImg = accentGo.AddComponent<Image>();
            accentImg.color = new Color(0.96f, 0.78f, 0.36f, 1f);
            accentImg.raycastTarget = false;
            accentGo.AddComponent<LayoutElement>().ignoreLayout = true;

            CreateLine(panelGo.transform, "Header", "GÖREV", 17f, FontStyles.Bold,
                new Color(0.96f, 0.78f, 0.36f, 1f)).characterSpacing = 8f;
            _objectiveText = CreateLine(panelGo.transform, "Objective", "", 26f, FontStyles.Bold, Color.white);
            _detailText = CreateLine(panelGo.transform, "Detail", "", 20f, FontStyles.Normal,
                new Color(0.82f, 0.85f, 0.90f, 1f));
            _helpText = CreateLine(panelGo.transform, "Help", "", 15f, FontStyles.Italic,
                new Color(0.70f, 0.72f, 0.76f, 0.9f));

            _view = canvasGo.AddComponent<ObjectiveHUDView>();
            _view.Init(_panel, accentImg, bg);
        }

        private static TextMeshProUGUI CreateLine(Transform parent, string name, string text, float size,
            FontStyles style, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            TrainingVisualUtils.EnsureTurkishFontSupport(tmp);
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }

    /// <summary>ObjectiveHUD'un görsel geri bildirimi (yeni görevde kısa parlama). Zaman ölçeğinden bağımsızdır.</summary>
    public class ObjectiveHUDView : MonoBehaviour
    {
        private RectTransform _panel;
        private Image _accent;
        private Image _bg;
        private float _pulse;
        private Color _accentBase;
        private Color _bgBase;

        public void Init(RectTransform panel, Image accent, Image bg)
        {
            _panel = panel;
            _accent = accent;
            _bg = bg;
            _accentBase = accent.color;
            _bgBase = bg.color;
        }

        public void Pulse()
        {
            _pulse = 1f;
        }

        private void Update()
        {
            if (_panel == null) return;
            if (_pulse > 0f)
            {
                _pulse = Mathf.Max(0f, _pulse - Time.unscaledDeltaTime * 1.4f);
                float k = Mathf.Sin(_pulse * Mathf.PI * 0.5f);
                _panel.localScale = Vector3.one * (1f + 0.05f * k);
                _accent.color = Color.Lerp(_accentBase, Color.white, k * 0.6f);
                _bg.color = Color.Lerp(_bgBase, new Color(0.30f, 0.22f, 0.08f, 0.85f), k * 0.7f);
            }
        }
    }
}
