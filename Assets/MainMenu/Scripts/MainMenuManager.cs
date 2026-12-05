using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Story;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.MainMenu
{
    /// <summary>
    /// Ana menü (MainMenu_Scene). Sahnede yalnızca kamera ve bu bileşenin durduğu başlatıcı nesne vardır;
    /// bütün arayüz burada kodla kurulur.
    ///   Devam Et        → son otomatik kayıt (yoksa gizli)
    ///   Yeni Oyun       → hikâyenin 0. adımı (otomatik kayıt varsa onay ister)
    ///   Kayıtlı Oyunlar → otomatik + 3 elle kayıt; yükle / sil
    ///   Sunum Modu      → Game.Story.PresentationMode.Enabled aç/kapa
    ///   Çıkış
    /// Hub'a giden bir buton bilerek yoktur: hikâye hiçbir zaman hub'a gitmez.
    /// </summary>
    public class MainMenuManager : MonoBehaviour
    {
        [Tooltip("Ekrandaki oyun adı (yer tutucu).")]
        public string gameTitle = "Şehzade";

        [Tooltip("Başlığın altındaki küçük satır.")]
        public string gameSubtitle = "istenmeyen bir miras";

        private CanvasGroup _content;
        private CanvasGroup _fader;
        private RectTransform _mainColumn;
        private MenuButton _continue;
        private MenuButton _newGame;
        private MenuButton _savedGames;
        private MenuButton _presentation;
        private MenuButton _quit;
        private TextMeshProUGUI _lastSaveInfo;
        private TextMeshProUGUI _controls;
        private ConfirmDialog _confirm;
        private SaveSlotsPanel _slots;
        private bool _launching;
        private MenuBarnBackdrop _backdrop;

        private void Awake()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Camera cam = Camera.main;
            // Arka plan: Ahır (koridor, sağda sevilebilen at ve tay). Kurulamazsa eski düz lacivert zemin.
            _backdrop = MenuBarnBackdrop.Create(transform, cam);
            if (_backdrop == null && cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = MenuUi.Ink;
            }

            TrainingHUDBuilder.EnsureEventSystem();
            Build();
        }

        private void Start()
        {
            RefreshMain();
            SelectMainDefault();
            StartCoroutine(Fade(1f, 0f, 0.9f));
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Build()
        {
            RectTransform canvas = MenuUi.CreateCanvas(transform, "MainMenu_Canvas", 100);

            bool scenic = _backdrop != null;
            if (scenic)
            {
                // Ahır görünür: yalnızca solda (yazıların arkasında) ve altta koyulaşan geçiş.
                RectTransform leftShade = Gradient(canvas, "LeftShade", true, new Color(0.02f, 0.025f, 0.05f, 0.86f));
                leftShade.anchorMax = new Vector2(0.58f, 1f);
                RectTransform bottomShade = Gradient(canvas, "BottomShade", false, new Color(0.01f, 0.01f, 0.02f, 0.55f));
                bottomShade.anchorMax = new Vector2(1f, 0.2f);
            }
            else
            {
                // Zemin: mürekkep lacivert, üstte hafif aydınlık, altta koyulaşan bant
                MenuUi.Stretch(canvas, "Background", MenuUi.Ink, false);
                RectTransform glow = MenuUi.Stretch(canvas, "UpperGlow", new Color(0.10f, 0.12f, 0.20f, 0.45f), false);
                glow.anchorMin = new Vector2(0f, 0.55f);
                RectTransform floor = MenuUi.Stretch(canvas, "LowerShade", new Color(0f, 0f, 0f, 0.35f), false);
                floor.anchorMax = new Vector2(1f, 0.22f);
            }
            // İnce altın çerçeve (dört ince çizgi)
            Color frameColor = new Color(MenuUi.GoldDim.r, MenuUi.GoldDim.g, MenuUi.GoldDim.b, 0.40f);
            FrameLine(canvas, "FrameTop", new Vector2(0f, 1f), new Vector2(1f, 1f), frameColor);
            FrameLine(canvas, "FrameBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), frameColor);
            FrameLine(canvas, "FrameLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), frameColor);
            FrameLine(canvas, "FrameRight", new Vector2(1f, 0f), new Vector2(1f, 1f), frameColor);

            RectTransform contentRt = MenuUi.Stretch(canvas, "Content", new Color(0f, 0f, 0f, 0f), false);
            _content = contentRt.gameObject.AddComponent<CanvasGroup>();

            // Başlık
            // Ahır arka planında her şey solda (sağda at ile tay var); düz zeminde ortada.
            TextAlignmentOptions align = scenic ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            TextMeshProUGUI title = MenuUi.Text(contentRt, "Title", gameTitle, 124f, FontStyles.Normal, MenuUi.Gold, align);
            title.characterSpacing = 14f;
            TextMeshProUGUI subtitle = MenuUi.Text(contentRt, "Subtitle", gameSubtitle, 30f, FontStyles.Italic,
                MenuUi.Parchment, align);
            subtitle.characterSpacing = 4f;
            RectTransform orn = MenuUi.Ornament(contentRt, "TitleOrnament", scenic ? 460f : 560f);
            _mainColumn = MenuUi.Rect(contentRt, "MainColumn");
            if (scenic)
            {
                title.outlineWidth = 0.12f;
                title.outlineColor = new Color32(12, 9, 6, 170);
                PlaceLeft(title.rectTransform, new Vector2(0f, 1f), new Vector2(LeftMargin, -215f), new Vector2(1000f, 160f));
                PlaceLeft(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(LeftMargin + 6f, -312f), new Vector2(900f, 44f));
                PlaceLeft(orn, new Vector2(0f, 1f), new Vector2(LeftMargin, -360f), new Vector2(460f, 18f));
                PlaceLeft(_mainColumn, new Vector2(0f, 0.5f), new Vector2(LeftMargin, -120f), new Vector2(520f, 420f));
            }
            else
            {
                Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(1400f, 160f));
                Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -352f), new Vector2(1200f, 44f));
                Place(orn, new Vector2(0.5f, 1f), new Vector2(0f, -400f), new Vector2(560f, 18f));
                Place(_mainColumn, new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(520f, 420f));
            }

            // Buton sütunu
            VerticalLayoutGroup v = _mainColumn.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 14f;
            v.childAlignment = scenic ? TextAnchor.UpperLeft : TextAnchor.UpperCenter;
            v.childControlWidth = false;
            v.childControlHeight = false;
            v.childForceExpandWidth = false;
            v.childForceExpandHeight = false;

            _continue = MenuUi.Button(_mainColumn, "Continue", "Devam Et", 460f, 64f, 30f, OnContinue);
            _newGame = MenuUi.Button(_mainColumn, "NewGame", "Yeni Oyun", 460f, 64f, 30f, OnNewGame);
            _savedGames = MenuUi.Button(_mainColumn, "SavedGames", "Kayıtlı Oyunlar", 460f, 64f, 30f, OnSavedGames);
            _presentation = MenuUi.Button(_mainColumn, "PresentationMode", "Sunum Modu: Kapalı", 460f, 64f, 26f,
                OnTogglePresentation);
            _quit = MenuUi.Button(_mainColumn, "Quit", "Çıkış", 460f, 64f, 30f, OnQuit);

            _lastSaveInfo = MenuUi.Text(contentRt, "LastSave", "", 22f, FontStyles.Italic,
                scenic ? MenuUi.Parchment : MenuUi.Muted, align);
            _controls = MenuUi.Text(contentRt, "Controls", "", 19f, FontStyles.Normal,
                new Color(MenuUi.Muted.r, MenuUi.Muted.g, MenuUi.Muted.b, 0.8f), align);
            if (scenic)
            {
                PlaceLeft(_lastSaveInfo.rectTransform, new Vector2(0f, 0f), new Vector2(LeftMargin, 150f), new Vector2(1000f, 36f));
                PlaceLeft(_controls.rectTransform, new Vector2(0f, 0f), new Vector2(LeftMargin, 78f), new Vector2(1000f, 30f));
            }
            else
            {
                Place(_lastSaveInfo.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1400f, 36f));
                Place(_controls.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(1600f, 30f));
            }

            // Kayıtlı oyunlar paneli ve onay penceresi (içerikle kardeş: açıkken alttakiler kilitlenir)
            RectTransform panelHost = MenuUi.Stretch(canvas, "PanelHost", new Color(0f, 0f, 0f, 0f), false);
            CanvasGroup panelGroup = panelHost.gameObject.AddComponent<CanvasGroup>();
            panelGroup.blocksRaycasts = true;
            RectTransform dialogHost = MenuUi.Stretch(canvas, "DialogHost", new Color(0f, 0f, 0f, 0f), false);
            _confirm = new ConfirmDialog(dialogHost, panelGroup);
            _slots = new SaveSlotsPanel(panelHost, SaveSlotsPanel.Mode.Load, _confirm, CloseSavedGames,
                onLoad: slot => StartCoroutine(LaunchAfterFade(() => StorySave.Load(slot))));

            // Açılışta karadan aydınlanma
            RectTransform fadeRt = MenuUi.Stretch(canvas, "Fader", Color.black, true);
            _fader = fadeRt.gameObject.AddComponent<CanvasGroup>();
            _fader.alpha = 1f;
            _fader.blocksRaycasts = false;
        }

        /// <summary>Kenardan 36 px içeride, 2 px kalınlığında çerçeve çizgisi.</summary>
        private static void FrameLine(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            const float inset = 36f;
            const float thick = 2f;
            RectTransform rt = MenuUi.Stretch(parent, name, color, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            bool horizontal = anchorMin.y == anchorMax.y;
            if (horizontal)
            {
                float y = anchorMin.y > 0.5f ? -inset : inset;
                rt.offsetMin = new Vector2(inset, y - thick * 0.5f);
                rt.offsetMax = new Vector2(-inset, y + thick * 0.5f);
            }
            else
            {
                float x = anchorMin.x > 0.5f ? -inset : inset;
                rt.offsetMin = new Vector2(x - thick * 0.5f, inset);
                rt.offsetMax = new Vector2(x + thick * 0.5f, -inset);
            }
        }

        private const float LeftMargin = 130f;

        /// <summary>Sol kenarı verilen noktada duran yerleşim (pivot solda, dikeyde ortada).</summary>
        private static void PlaceLeft(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        /// <summary>
        /// Tek renkli, bir yönde saydamlaşan katman. horizontal: soldan sağa (sol koyu); değilse aşağıdan yukarı (alt koyu).
        /// </summary>
        private static RectTransform Gradient(Transform parent, string name, bool horizontal, Color color)
        {
            const int n = 256;
            Texture2D tex = new Texture2D(horizontal ? n : 1, horizontal ? 1 : n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / (n - 1);
                // Koyu kısım geniş tutulur, sonra yumuşakça söner.
                float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, k));
                Color c = new Color(color.r, color.g, color.b, color.a * a);
                if (horizontal) tex.SetPixel(i, 0, c);
                else tex.SetPixel(0, i, c);
            }
            tex.Apply(false, true);
            RectTransform rt = MenuUi.Stretch(parent, name, Color.white, false);
            Image img = rt.GetComponent<Image>();
            img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            img.type = Image.Type.Simple;
            return rt;
        }

        private static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        // ------------------------------------------------------------------
        // Durum
        // ------------------------------------------------------------------

        private void RefreshMain()
        {
            StorySaveData auto = StorySave.Read(StorySave.AutoSlot);
            bool canContinue = StorySave.CanLoad(auto);
            _continue.SetVisible(canContinue);
            _lastSaveInfo.text = canContinue
                ? "Son kayıt:  " + StorySave.Describe(auto) + "   ·   " + StorySave.DateText(auto)
                : string.Empty;

            bool anySave = canContinue;
            for (int s = 1; s <= StorySave.ManualSlotCount && !anySave; s++) anySave = StorySave.Read(s) != null;
            _savedGames.SetInteractable(true);
            _savedGames.SetLabel(anySave ? "Kayıtlı Oyunlar" : "Kayıtlı Oyunlar  (boş)");

            _presentation.SetLabel("Sunum Modu: " + (SafePresentation() ? "Açık" : "Kapalı"));

            LayoutRebuilder.ForceRebuildLayoutImmediate(_mainColumn);
            MenuUi.WireGrid(new List<Selectable[]>
            {
                new Selectable[] { _continue.Button },
                new Selectable[] { _newGame.Button },
                new Selectable[] { _savedGames.Button },
                new Selectable[] { _presentation.Button },
                new Selectable[] { _quit.Button }
            });
        }

        private Selectable MainDefault()
        {
            return MenuUi.IsUsable(_continue.Button) ? _continue.Button : _newGame.Button;
        }

        private void SelectMainDefault()
        {
            MenuUi.Select(MainDefault());
        }

        private static bool SafePresentation()
        {
            try { return PresentationMode.Enabled; }
            catch { return false; }
        }

        // ------------------------------------------------------------------
        // Girdi
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_backdrop != null) _backdrop.Interactive = !_launching && !_confirm.IsOpen && !_slots.IsOpen;
            if (_launching) return;
            _controls.text = MenuUi.ControlsHint();
            // Sunum modu F8 ile de değişebilir; etiket hep güncel kalsın.
            string presLabel = "Sunum Modu: " + (SafePresentation() ? "Açık" : "Kapalı");
            if (_presentation.Label.text != presLabel) _presentation.SetLabel(presLabel);

            if (_confirm.IsOpen)
            {
                if (MenuUi.BackPressed()) _confirm.Cancel();
                else _confirm.Tick();
                return;
            }

            if (_slots.IsOpen)
            {
                if (MenuUi.BackPressed()) CloseSavedGames();
                else _slots.Tick();
                return;
            }

            MenuUi.KeepSelection(MainDefault());
        }

        // ------------------------------------------------------------------
        // Butonlar
        // ------------------------------------------------------------------

        private void OnContinue()
        {
            if (_launching) return;
            if (!StorySave.CanLoad(StorySave.Read(StorySave.AutoSlot)))
            {
                RefreshMain();
                SelectMainDefault();
                return;
            }
            StartCoroutine(LaunchAfterFade(() => StorySave.Load(StorySave.AutoSlot)));
        }

        private void OnNewGame()
        {
            if (_launching) return;
            if (StorySave.Read(StorySave.AutoSlot) != null)
            {
                string autoLine = SafePresentation()
                    ? "Sunum modu açık: otomatik kayıt değişmeyecek.\n"
                    : "Otomatik kayıt, ilk adım başladığında üzerine yazılacak.\n";
                _confirm.Show("Yeni bir oyun başlatılsın mı?\n" + autoLine +
                              "<size=80%><color=#9A9DA8>Elle kaydettiğin yuvalar korunur.</color></size>",
                    "Yeni Oyun", "Vazgeç", StartNew);
            }
            else
            {
                StartNew();
            }
        }

        private void StartNew()
        {
            StartCoroutine(LaunchAfterFade(StorySave.StartNewGame));
        }

        private void OnSavedGames()
        {
            if (_launching) return;
            _content.interactable = false;
            _content.alpha = 0.25f;
            _slots.Open();
        }

        private void CloseSavedGames()
        {
            _slots.Close();
            _content.interactable = true;
            _content.alpha = 1f;
            RefreshMain();
            MenuUi.Select(MenuUi.IsUsable(_savedGames.Button) ? _savedGames.Button : MainDefault());
        }

        private void OnTogglePresentation()
        {
            try
            {
                PresentationMode.Enabled = !PresentationMode.Enabled;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[MainMenu] Sunum modu değiştirilemedi: " + e.Message);
            }
            _presentation.SetLabel("Sunum Modu: " + (SafePresentation() ? "Açık" : "Kapalı"));
        }

        private void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------
        // Geçiş
        // ------------------------------------------------------------------

        private IEnumerator LaunchAfterFade(System.Func<bool> launch)
        {
            _launching = true;
            _content.interactable = false;
            _fader.blocksRaycasts = true;
            yield return Fade(0f, 1f, 0.6f);
            bool ok = launch();
            if (!ok)
            {
                // Sahne açılamadıysa menüye geri dön.
                _launching = false;
                _content.interactable = true;
                _fader.blocksRaycasts = false;
                yield return Fade(1f, 0f, 0.4f);
                RefreshMain();
                SelectMainDefault();
            }
        }

        private IEnumerator Fade(float from, float to, float duration)
        {
            float t = 0f;
            _fader.alpha = from;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                _fader.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            _fader.alpha = to;
        }
    }
}
