using System;
using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.MainMenu
{
    /// <summary>
    /// Ana menü ve duraklatma menüsünün ortak görünümü: koyu lacivert / mürekkep zemin, sıcak altın yazı.
    /// Tüm arayüz kodla kurulur (sahnede yalnızca bir başlatıcı nesne durur).
    /// </summary>
    public static class MenuUi
    {
        public static readonly Color Ink = new Color(0.030f, 0.040f, 0.075f, 1f);
        public static readonly Color InkSoft = new Color(0.055f, 0.070f, 0.120f, 1f);
        public static readonly Color Panel = new Color(0.050f, 0.065f, 0.110f, 0.97f);
        public static readonly Color Overlay = new Color(0.015f, 0.020f, 0.040f, 0.86f);
        public static readonly Color Gold = new Color(0.93f, 0.77f, 0.44f, 1f);
        public static readonly Color GoldDim = new Color(0.62f, 0.51f, 0.31f, 1f);
        public static readonly Color Parchment = new Color(0.88f, 0.83f, 0.72f, 1f);
        public static readonly Color Muted = new Color(0.58f, 0.60f, 0.66f, 1f);

        private static readonly Color ButtonNormal = new Color(0.075f, 0.095f, 0.160f, 0.92f);
        private static readonly Color ButtonHot = new Color(0.300f, 0.230f, 0.110f, 0.97f);
        private static readonly Color ButtonPressed = new Color(0.420f, 0.320f, 0.150f, 1f);
        private static readonly Color ButtonDisabled = new Color(0.060f, 0.070f, 0.100f, 0.55f);

        public static RectTransform CreateCanvas(Transform parent, string name, int sortingOrder)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<RectTransform>();
        }

        public static RectTransform Stretch(Transform parent, string name, Color color, bool raycast)
        {
            RectTransform rt = Rect(parent, name);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return rt;
        }

        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            RectTransform rt = Rect(parent, name);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        /// <summary>Altın çerçeveli koyu kart (dikey düzenli, yüksekliği içeriğe göre büyür).</summary>
        public static RectTransform Card(Transform parent, string name, float width, int padX, int padY, float spacing)
        {
            RectTransform rt = Box(parent, name, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 200f), Panel);
            Outline outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.55f);
            outline.effectDistance = new Vector2(2f, -2f);
            VerticalLayoutGroup layout = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padX, padX, padY, padY);
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = rt.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, FontStyles style,
            Color color, TextAlignmentOptions align)
        {
            RectTransform rt = Rect(parent, name);
            TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            TrainingVisualUtils.EnsureTurkishFontSupport(tmp);
            tmp.text = text ?? string.Empty;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>İnce altın süs çizgisi + ortada küçük bir baklava.</summary>
        public static RectTransform Ornament(Transform parent, string name, float width)
        {
            RectTransform root = Rect(parent, name);
            root.sizeDelta = new Vector2(width, 18f);
            LayoutElement le = root.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 18f;
            le.minHeight = 18f;
            float half = width * 0.5f - 20f;
            Box(root, "Left", new Vector2(0.5f, 0.5f), new Vector2(-(half * 0.5f + 16f), 0f), new Vector2(half, 2f), GoldDim);
            Box(root, "Right", new Vector2(0.5f, 0.5f), new Vector2(half * 0.5f + 16f, 0f), new Vector2(half, 2f), GoldDim);
            RectTransform diamond = Box(root, "Diamond", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11f, 11f), Gold);
            diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
            return root;
        }

        public static MenuButton Button(Transform parent, string name, string label, float width, float height,
            float fontSize, Action onClick)
        {
            RectTransform rt = Rect(parent, name);
            rt.sizeDelta = new Vector2(width, height);
            LayoutElement le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;
            le.minHeight = height;

            Image img = rt.gameObject.AddComponent<Image>();
            img.color = Color.white;
            Outline outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.35f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            Button btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = ButtonNormal;
            cb.highlightedColor = ButtonHot;
            cb.selectedColor = ButtonHot;
            cb.pressedColor = ButtonPressed;
            cb.disabledColor = ButtonDisabled;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            TextMeshProUGUI tmp = Text(rt, "Label", label, fontSize, FontStyles.Normal, Gold, TextAlignmentOptions.Center);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.characterSpacing = 3f;
            RectTransform lrt = tmp.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(12f, 0f);
            lrt.offsetMax = new Vector2(-12f, 0f);

            MenuButton mb = new MenuButton { Button = btn, Label = tmp, Outline = outline };
            return mb;
        }

        /// <summary>Verilen seçilebilirleri satır/sütun ızgarası olarak bağlar (klavye ve oyun kolu gezinmesi).
        /// Etkin olmayan ya da gizli olanlar atlanır; dikeyde başa/sona sarar.</summary>
        public static void WireGrid(IList<Selectable[]> rows)
        {
            List<List<Selectable>> live = new List<List<Selectable>>();
            for (int r = 0; r < rows.Count; r++)
            {
                List<Selectable> row = new List<Selectable>();
                Selectable[] src = rows[r];
                if (src != null)
                {
                    for (int c = 0; c < src.Length; c++)
                    {
                        if (IsUsable(src[c])) row.Add(src[c]);
                    }
                }
                if (row.Count > 0) live.Add(row);
            }

            for (int r = 0; r < live.Count; r++)
            {
                List<Selectable> row = live[r];
                List<Selectable> up = live[(r - 1 + live.Count) % live.Count];
                List<Selectable> down = live[(r + 1) % live.Count];
                for (int c = 0; c < row.Count; c++)
                {
                    Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
                    nav.selectOnUp = up[Mathf.Min(c, up.Count - 1)];
                    nav.selectOnDown = down[Mathf.Min(c, down.Count - 1)];
                    nav.selectOnLeft = c > 0 ? row[c - 1] : null;
                    nav.selectOnRight = c < row.Count - 1 ? row[c + 1] : null;
                    row[c].navigation = nav;
                }
            }
        }

        public static bool IsUsable(Selectable s)
        {
            return s != null && s.gameObject.activeInHierarchy && s.IsInteractable();
        }

        public static void Select(Selectable s)
        {
            EventSystem es = EventSystem.current;
            if (es == null || s == null) return;
            es.SetSelectedGameObject(null);
            es.SetSelectedGameObject(s.gameObject);
        }

        /// <summary>Seçim kaybolduysa (ör. fareyle boşluğa tıklandı) ve klavye/kol ile gezinilmeye çalışılıyorsa
        /// varsayılan öğeyi yeniden seçer.</summary>
        public static void KeepSelection(Selectable fallback)
        {
            EventSystem es = EventSystem.current;
            if (es == null || fallback == null) return;
            GameObject cur = es.currentSelectedGameObject;
            if (cur != null && cur.activeInHierarchy)
            {
                Selectable sel = cur.GetComponent<Selectable>();
                if (sel != null && sel.IsInteractable()) return;
            }
            if (NavigationPressed()) Select(fallback);
        }

        public static bool NavigationPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame
                || kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame
                || kb.tabKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame))
            {
                return true;
            }
            Gamepad pad = Gamepad.current;
            return pad != null && (pad.dpad.ReadValue().sqrMagnitude > 0.25f
                || pad.leftStick.ReadValue().sqrMagnitude > 0.25f
                || pad.buttonSouth.wasPressedThisFrame);
        }

        /// <summary>Geri: Esc ya da oyun kolunda B.</summary>
        public static bool BackPressed()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && kb.escapeKey.wasPressedThisFrame)
                || (pad != null && pad.buttonEast.wasPressedThisFrame);
        }

        public static string ControlsHint()
        {
            return GameInput.Hint(
                "Yön tuşları / fare: seç     Enter: onayla     Esc: geri",
                "Sol çubuk / yön tuşları: seç     A: onayla     B: geri");
        }
    }

    public class MenuButton
    {
        public Button Button;
        public TextMeshProUGUI Label;
        public Outline Outline;

        public GameObject GameObject => Button.gameObject;

        public void SetLabel(string text)
        {
            Label.text = text;
        }

        public void SetInteractable(bool on)
        {
            Button.interactable = on;
            Label.color = on ? MenuUi.Gold : new Color(MenuUi.Muted.r, MenuUi.Muted.g, MenuUi.Muted.b, 0.6f);
            Outline.effectColor = new Color(MenuUi.Gold.r, MenuUi.Gold.g, MenuUi.Gold.b, on ? 0.35f : 0.12f);
        }

        public void SetVisible(bool on)
        {
            Button.gameObject.SetActive(on);
        }
    }

    /// <summary>Basit "Emin misin?" penceresi: ileti + iki buton. Açıkken alttaki menü etkileşime kapanır.</summary>
    public class ConfirmDialog
    {
        private readonly RectTransform _root;
        private readonly TextMeshProUGUI _message;
        private readonly MenuButton _yes;
        private readonly MenuButton _no;
        private readonly CanvasGroup _blocked;
        private Action _onYes;
        private Action _onNo;
        private Selectable _returnTo;

        public bool IsOpen => _root.gameObject.activeSelf;

        public ConfirmDialog(Transform parent, CanvasGroup blockWhileOpen)
        {
            _blocked = blockWhileOpen;
            _root = MenuUi.Stretch(parent, "ConfirmDialog", MenuUi.Overlay, true);
            RectTransform card = MenuUi.Card(_root, "Card", 760f, 56, 40, 26f);
            _message = MenuUi.Text(card, "Message", "", 30f, FontStyles.Normal, MenuUi.Parchment, TextAlignmentOptions.Center);
            MenuUi.Ornament(card, "Ornament", 420f);

            RectTransform row = MenuUi.Rect(card, "Buttons");
            HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 28f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 70f;
            le.minHeight = 70f;

            _yes = MenuUi.Button(row, "Yes", "Evet", 280f, 64f, 28f, () => Close(true));
            _no = MenuUi.Button(row, "No", "Vazgeç", 280f, 64f, 28f, () => Close(false));
            _root.gameObject.SetActive(false);
        }

        public void Show(string message, string yesLabel, string noLabel, Action onYes, Action onNo = null)
        {
            _message.text = message;
            _yes.SetLabel(yesLabel);
            _no.SetLabel(noLabel);
            _onYes = onYes;
            _onNo = onNo;
            EventSystem es = EventSystem.current;
            _returnTo = es != null && es.currentSelectedGameObject != null
                ? es.currentSelectedGameObject.GetComponent<Selectable>()
                : null;
            if (_blocked != null) _blocked.interactable = false;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            MenuUi.WireGrid(new List<Selectable[]> { new Selectable[] { _yes.Button, _no.Button } });
            // Yanlışlıkla onaylanmasın: varsayılan seçim "Vazgeç".
            MenuUi.Select(_no.Button);
        }

        /// <summary>Esc / B: pencereyi "hayır" ile kapatır.</summary>
        public void Cancel()
        {
            if (IsOpen) Close(false);
        }

        public void Tick()
        {
            if (IsOpen) MenuUi.KeepSelection(_no.Button);
        }

        private void Close(bool yes)
        {
            if (!IsOpen) return;
            _root.gameObject.SetActive(false);
            if (_blocked != null) _blocked.interactable = true;
            Action cb = yes ? _onYes : _onNo;
            _onYes = null;
            _onNo = null;
            if (_returnTo != null && _returnTo.gameObject.activeInHierarchy) MenuUi.Select(_returnTo);
            cb?.Invoke();
        }
    }
}
