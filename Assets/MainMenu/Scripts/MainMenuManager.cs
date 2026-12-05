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

        private void Awake()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Camera cam = Camera.main;
            if (cam != null)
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

            // Zemin: mürekkep lacivert, üstte hafif aydınlık, altta koyulaşan bant
            MenuUi.Stretch(canvas, "Background", MenuUi.Ink, false);
            RectTransform glow = MenuUi.Stretch(canvas, "UpperGlow", new Color(0.10f, 0.12f, 0.20f, 0.45f), false);
            glow.anchorMin = new Vector2(0f, 0.55f);
            RectTransform floor = MenuUi.Stretch(canvas, "LowerShade", new Color(0f, 0f, 0f, 0.35f), false);
            floor.anchorMax = new Vector2(1f, 0.22f);
            // İnce altın çerçeve (dört ince çizgi)
            Color frameColor = new Color(MenuUi.GoldDim.r, MenuUi.GoldDim.g, MenuUi.GoldDim.b, 0.40f);
            FrameLine(canvas, "FrameTop", new Vector2(0f, 1f), new Vector2(1f, 1f), frameColor);
            FrameLine(canvas, "FrameBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), frameColor);
            FrameLine(canvas, "FrameLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), frameColor);
            FrameLine(canvas, "FrameRight", new Vector2(1f, 0f), new Vector2(1f, 1f), frameColor);

            RectTransform contentRt = MenuUi.Stretch(canvas, "Content", new Color(0f, 0f, 0f, 0f), false);
            _content = contentRt.gameObject.AddComponent<CanvasGroup>();

            // Başlık
            TextMeshProUGUI title = MenuUi.Text(contentRt, "Title", gameTitle, 124f, FontStyles.Normal, MenuUi.Gold,
                TextAlignmentOptions.Center);
            title.characterSpacing = 14f;
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(1400f, 160f));
            TextMeshProUGUI subtitle = MenuUi.Text(contentRt, "Subtitle", gameSubtitle, 30f, FontStyles.Italic,
                MenuUi.Parchment, TextAlignmentOptions.Center);
            subtitle.characterSpacing = 4f;
            Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -352f), new Vector2(1200f, 44f));
            RectTransform orn = MenuUi.Ornament(contentRt, "TitleOrnament", 560f);
            Place(orn, new Vector2(0.5f, 1f), new Vector2(0f, -400f), new Vector2(560f, 18f));

            // Buton sütunu
            _mainColumn = MenuUi.Rect(contentRt, "MainColumn");
            Place(_mainColumn, new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(520f, 420f));
            VerticalLayoutGroup v = _mainColumn.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 14f;
            v.childAlignment = TextAnchor.UpperCenter;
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

            _lastSaveInfo = MenuUi.Text(contentRt, "LastSave", "", 22f, FontStyles.Italic, MenuUi.Muted,
                TextAlignmentOptions.Center);
            Place(_lastSaveInfo.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1400f, 36f));

            _controls = MenuUi.Text(contentRt, "Controls", "", 19f, FontStyles.Normal,
                new Color(MenuUi.Muted.r, MenuUi.Muted.g, MenuUi.Muted.b, 0.8f), TextAlignmentOptions.Center);
            Place(_controls.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(1600f, 30f));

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
