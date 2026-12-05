using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.Core
{
    /// <summary>
    /// "Nasıl oynanır?" kartı. Oyun başında kendiliğinden AÇILMAZ: <see cref="ShowAndWait"/> / <see cref="Show"/> içeriği
    /// kaydeder ve ekranın sol altında "Nasıl oynanır [H]" butonu belirir. H (oyun kolunda Menu/Start) ya da butona
    /// tıklamak kartı açar/kapatır. Kart açıkken oyun durur (Time.timeScale = 0); Enter / A ya da "Kapat" da kapatır.
    /// (G tuşu Tambur ve Gazel'de "Gazeli Geç" olduğu için H kullanılıyor.)
    ///
    /// Kullanım (coroutine içinde):
    ///   yield return MissionBriefing.ShowAndWait(
    ///       "AŞIK KEMİĞİ",
    ///       "Saray bahçesinde kardeşinle aşık oynuyorsun.",
    ///       new[] { "Halkanın içindeki aşıklara kendi aşığını fırlat.", "Halkanın dışına çıkan her aşık sana puan." },
    ///       "Nişan: Fare  •  Güç: Sol tık basılı tut, bırak");
    ///
    /// Oyunun kendi Update girdisi kart açıkken / kapandığı karede tepki vermesin diye <see cref="BlocksInput"/> kontrol edilebilir.
    /// </summary>
    public static class MissionBriefing
    {
        internal class Content
        {
            public string Title;
            public string Intro;
            public string[] Steps;
            public string Controls;
        }

        private static MissionBriefingDriver _driver;
        private static Content _last;
        private static int _closedFrame = -10;

        public static bool IsOpen => _driver != null && _driver.IsOpen;

        /// <summary>Kart açıksa ya da bu/önceki karede kapandıysa true: aynı tuş basışı oyuna geçmesin.</summary>
        public static bool BlocksInput => IsOpen || Time.frameCount - _closedFrame <= 1;

        /// <summary>Bu sahnede gösterilmiş bir kart var mı (H ile yeniden açılabilir mi)?</summary>
        public static bool HasBriefing => _driver != null && _last != null;

        /// <summary>Kartın içeriğini kaydeder ve "Nasıl oynanır [H]" butonunu gösterir; kartı açmaz.
        /// onClosed (geriye uyumluluk için) hemen çağrılır.</summary>
        public static void Show(string title, string intro, string[] steps, string controls, Action onClosed = null)
        {
            _last = new Content { Title = title, Intro = intro, Steps = steps, Controls = controls };
            EnsureDriver();
            _driver.SetHelpButtonVisible(true);
            ObjectiveHUD.RefreshHelp();
            onClosed?.Invoke();
        }

        /// <summary>İçeriği kaydeder ve beklemeden döner (eski çağrılar değişmeden çalışsın diye coroutine).</summary>
        public static IEnumerator ShowAndWait(string title, string intro, string[] steps, string controls)
        {
            Show(title, intro, steps, controls);
            yield break;
        }

        /// <summary>Kartı kodla açar (ör. bir öğretici anında). İçerik yoksa bir şey yapmaz.</summary>
        public static void OpenNow()
        {
            ReopenLast();
        }

        internal static void MarkClosed()
        {
            _closedFrame = Time.frameCount;
        }

        internal static void ReopenLast()
        {
            if (_last == null || _driver == null || _driver.IsOpen) return;
            _driver.Open(_last, null);
        }

        private static void EnsureDriver()
        {
            if (_driver != null) return;
            GameObject go = new GameObject("MissionBriefing");
            _driver = go.AddComponent<MissionBriefingDriver>();
            _driver.Build();
        }

        internal static string BuildSteps(string[] steps)
        {
            if (steps == null || steps.Length == 0) return string.Empty;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < steps.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append("<color=#F5C75C><b>").Append(i + 1).Append(".</b></color>  ").Append(steps[i]);
            }
            return sb.ToString();
        }

        /// <summary>Kartın sahnedeki görünümü ve girdisi.</summary>
        public class MissionBriefingDriver : MonoBehaviour
        {
            private GameObject _overlay;
            private TextMeshProUGUI _title;
            private TextMeshProUGUI _intro;
            private TextMeshProUGUI _steps;
            private TextMeshProUGUI _controls;
            private TextMeshProUGUI _buttonLabel;
            private GameObject _helpButton;
            private TextMeshProUGUI _helpLabel;
            private CanvasGroup _group;
            private Action _onClosed;
            private float _prevTimeScale = 1f;
            private CursorLockMode _prevLock;
            private bool _prevVisible;
            private float _openedAt;

            public bool IsOpen { get; private set; }

            public void Build()
            {
                TrainingHUDBuilder.EnsureEventSystem();

                Canvas canvas = gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 500;
                CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
                gameObject.AddComponent<GraphicRaycaster>();

                RectTransform root = (RectTransform)transform;
                RectTransform overlay = TrainingHUDBuilder.CreatePanel("Overlay", root, Vector2.zero, Vector2.one,
                    new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.02f, 0.02f, 0.03f, 0.92f));
                _overlay = overlay.gameObject;
                _group = _overlay.AddComponent<CanvasGroup>();

                RectTransform card = TrainingHUDBuilder.CreatePanel("Card", overlay, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080f, 600f),
                    new Color(0.10f, 0.09f, 0.08f, 0.98f));
                VerticalLayoutGroup layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(64, 64, 48, 44);
                layout.spacing = 18f;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                ContentSizeFitter fitter = card.gameObject.AddComponent<ContentSizeFitter>();
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                // Üst altın çizgi
                RectTransform topLine = TrainingHUDBuilder.CreatePanel("TopLine", card, new Vector2(0f, 1f),
                    new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 6f),
                    new Color(0.96f, 0.78f, 0.36f, 1f));
                topLine.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

                _title = Line(card, "Title", 52f, FontStyles.Bold, new Color(0.97f, 0.83f, 0.45f), TextAlignmentOptions.Center);
                _intro = Line(card, "Intro", 25f, FontStyles.Italic, new Color(0.86f, 0.84f, 0.80f), TextAlignmentOptions.Center);
                TextMeshProUGUI howHeader = Line(card, "HowHeader", 20f, FontStyles.Bold,
                    new Color(0.96f, 0.78f, 0.36f), TextAlignmentOptions.Left);
                howHeader.text = "NE YAPMALISIN?";
                howHeader.characterSpacing = 6f;
                _steps = Line(card, "Steps", 26f, FontStyles.Normal, Color.white, TextAlignmentOptions.Left);
                _steps.lineSpacing = 18f;
                _controls = Line(card, "Controls", 20f, FontStyles.Normal, new Color(0.72f, 0.76f, 0.82f), TextAlignmentOptions.Center);

                // Buton satırı
                GameObject rowGo = new GameObject("ButtonRow");
                rowGo.transform.SetParent(card, false);
                rowGo.AddComponent<RectTransform>();
                LayoutElement rowLe = rowGo.AddComponent<LayoutElement>();
                rowLe.preferredHeight = 76f;
                rowLe.minHeight = 76f;
                Button btn = TrainingHUDBuilder.CreateButton("ContinueBtn", rowGo.transform, "Devam Et",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(340f, 66f), new Color(0.22f, 0.52f, 0.34f, 1f), Close);
                _buttonLabel = btn.GetComponentInChildren<TextMeshProUGUI>();
                _buttonLabel.fontSize = 26f;

                _overlay.SetActive(false);

                // Sol altta her zaman duran "Nasıl oynanır [H]" butonu (kart kapalıyken görünür)
                Button help = TrainingHUDBuilder.CreateButton("HowToPlayBtn", root, "Nasıl oynanır",
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 28f),
                    new Vector2(300f, 54f), new Color(0.10f, 0.09f, 0.08f, 0.82f), Toggle);
                _helpButton = help.gameObject;
                _helpLabel = help.GetComponentInChildren<TextMeshProUGUI>();
                _helpLabel.fontSize = 22f;
                _helpLabel.color = new Color(0.97f, 0.83f, 0.45f);
                _helpButton.SetActive(false);
            }

            internal void SetHelpButtonVisible(bool visible)
            {
                if (_helpButton == null) return;
                _helpButton.SetActive(visible && !IsOpen);
                if (visible) _helpLabel.text = GameInput.Hint("Nasıl oynanır  [H]", "Nasıl oynanır  [Menu]");
            }

            /// <summary>Kart açıksa kapatır, kapalıysa açar.</summary>
            public void Toggle()
            {
                if (IsOpen) Close();
                else ReopenLast();
            }

            private static TextMeshProUGUI Line(Transform parent, string name, float size, FontStyles style, Color color,
                TextAlignmentOptions align)
            {
                GameObject go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<RectTransform>();
                TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
                TrainingVisualUtils.EnsureTurkishFontSupport(tmp);
                tmp.fontSize = size;
                tmp.fontStyle = style;
                tmp.color = color;
                tmp.alignment = align;
                tmp.textWrappingMode = TextWrappingModes.Normal;
                tmp.raycastTarget = false;
                return tmp;
            }

            internal void Open(Content c, Action onClosed)
            {
                _title.text = c.Title ?? string.Empty;
                _intro.text = c.Intro ?? string.Empty;
                _intro.gameObject.SetActive(!string.IsNullOrEmpty(c.Intro));
                _steps.text = BuildSteps(c.Steps);
                _controls.text = c.Controls ?? string.Empty;
                _controls.gameObject.SetActive(!string.IsNullOrEmpty(c.Controls));
                _buttonLabel.text = GameInput.Hint("Kapat  [H]", "Kapat  [Menu]");
                if (_helpButton != null) _helpButton.SetActive(false);

                _onClosed = onClosed;
                if (!IsOpen)
                {
                    _prevTimeScale = Time.timeScale;
                    _prevLock = Cursor.lockState;
                    _prevVisible = Cursor.visible;
                }
                IsOpen = true;
                _openedAt = Time.unscaledTime;
                Time.timeScale = 0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                _overlay.SetActive(true);
                _group.alpha = 0f;
            }

            public void Close()
            {
                if (!IsOpen) return;
                IsOpen = false;
                _overlay.SetActive(false);
                Time.timeScale = _prevTimeScale <= 0f ? 1f : _prevTimeScale;
                Cursor.lockState = _prevLock;
                Cursor.visible = _prevVisible;
                if (_helpButton != null) _helpButton.SetActive(_last != null);
                MarkClosed();
                Action cb = _onClosed;
                _onClosed = null;
                cb?.Invoke();
            }

            private void Update()
            {
                Keyboard kb = Keyboard.current;
                Gamepad pad = Gamepad.current;
                bool toggle = (kb != null && kb.hKey.wasPressedThisFrame)
                              || (pad != null && pad.startButton.wasPressedThisFrame);

                if (IsOpen)
                {
                    _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.unscaledDeltaTime * 5f);
                    // Açıldığı anki tuş basışıyla hemen kapanmasın.
                    if (Time.unscaledTime - _openedAt > 0.2f && (toggle || GameInput.ConfirmPressed))
                    {
                        Close();
                    }
                    return;
                }

                // Duraklatma menüsü açıkken (timeScale 0) kart açılmasın: kapanınca zamanı 1'e çekip
                // duraklatma menüsünün altında oyunu yürütüyordu.
                if (toggle && Time.timeScale > 0f) ReopenLast();
            }

            private void OnDestroy()
            {
                // Sahne kapanırken oyun duraklatılmış kalmasın.
                if (IsOpen) Time.timeScale = _prevTimeScale <= 0f ? 1f : _prevTimeScale;
            }
        }
    }
}
