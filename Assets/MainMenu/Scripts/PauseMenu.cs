using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.MainMenu
{
    /// <summary>
    /// Hikâye sahnelerinde Esc ile açılan duraklatma menüsü: Devam / Kaydet (yuvaya) / Ana Menü.
    /// Tek ve küresel: [RuntimeInitializeOnLoadMethod] ile DontDestroyOnLoad bir nesne olarak kurulur; sahnelere elle eklenmez.
    /// Açıkken Time.timeScale = 0, ses durur, imleç serbest; kapanınca zaman ölçeği ve imlecin (FirstPersonController'ın
    /// kilitli/serbest) durumu Esc'ye basılmadan önceki haline döner. Ana menü sahnesinde açılmaz.
    /// Hub butonu bilerek yoktur. (Tab sunum moduna / çıkışa aittir; burada yalnızca Esc kullanılır.)
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static PauseMenu Instance { get; private set; }

        /// <summary>Duraklatma menüsü açık mı? Oyun kodu isterse kendi girdisini bununla susturabilir.</summary>
        public static bool IsPaused => Instance != null && Instance._paused;

        private bool _built;
        private bool _paused;
        private float _prevTimeScale = 1f;
        private bool _prevAudioPaused;
        private CursorLockMode _lastLock = CursorLockMode.None;
        private bool _lastVisible = true;
        private CursorLockMode _restoreLock;
        private bool _restoreVisible;
        private bool _restoreCursorPending;
        private float _openedAt;

        private RectTransform _canvas;
        private CanvasGroup _rootGroup;
        private RectTransform _rootCard;
        private TextMeshProUGUI _where;
        private TextMeshProUGUI _controls;
        private MenuButton _resume;
        private MenuButton _save;
        private TextMeshProUGUI _saveNote;
        private MenuButton _mainMenu;
        private ConfirmDialog _confirm;
        private SaveSlotsPanel _slots;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("PauseMenu (global)");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PauseMenu>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_paused)
            {
                Time.timeScale = _prevTimeScale <= 0f ? 1f : _prevTimeScale;
                AudioListener.pause = false;
            }
            if (Instance == this) Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Duraklatılmışken sahne değişirse (ör. Ana Menü) oyun donuk kalmasın.
            if (_paused && mode == LoadSceneMode.Single) ForceClose(1f);
        }

        // ------------------------------------------------------------------
        // Girdi
        // ------------------------------------------------------------------

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;

            if (!_paused)
            {
                if (esc && CanPause()) Open();
                return;
            }

            if (_controls != null) _controls.text = MenuUi.ControlsHint();
            // Sunum modu menü açıkken F8 ile değişebilir.
            bool presenting = StorySave.SavingDisabled;
            if (_saveNote.gameObject.activeSelf != presenting)
            {
                _saveNote.gameObject.SetActive(presenting);
                _save.SetInteractable(!presenting && StorySave.SafeCurrentIndex() >= 0);
                if (presenting && _slots.IsOpen) CloseSlots();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_rootCard);
            }
            bool back = MenuUi.BackPressed() && Time.unscaledTime - _openedAt > 0.1f;

            if (_confirm.IsOpen)
            {
                if (back) _confirm.Cancel();
                else _confirm.Tick();
                return;
            }

            if (_slots.IsOpen)
            {
                if (back) CloseSlots();
                else _slots.Tick();
                return;
            }

            if (back)
            {
                Resume();
                return;
            }

            MenuUi.KeepSelection(_resume.Button);
        }

        private void LateUpdate()
        {
            if (_restoreCursorPending)
            {
                // Aynı karede FirstPersonController da Esc'yi görüp imleci serbest bırakmış olabilir; en son biz yazarız.
                _restoreCursorPending = false;
                Cursor.lockState = _restoreLock;
                Cursor.visible = _restoreVisible;
            }

            if (!_paused)
            {
                // Esc'ye basılmadan önceki kareden kalan imleç durumu (FPS kontrolcüsü Esc'de imleci serbest bırakır).
                _lastLock = Cursor.lockState;
                _lastVisible = Cursor.visible;
            }
        }

        private static bool CanPause()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.name == StorySave.MainMenuSceneName) return false;
            if (MissionBriefing.IsOpen) return false; // "Nasıl oynanır" kartı zaten oyunu durduruyor
            return true;
        }

        // ------------------------------------------------------------------
        // Aç / kapa
        // ------------------------------------------------------------------

        public void Open()
        {
            if (_paused) return;
            EnsureBuilt();
            TrainingHUDBuilder.EnsureEventSystem();

            _paused = true;
            _openedAt = Time.unscaledTime;
            _prevTimeScale = Time.timeScale;
            _prevAudioPaused = AudioListener.pause;
            _restoreLock = _lastLock;
            _restoreVisible = _lastVisible;
            _restoreCursorPending = false;

            Time.timeScale = 0f;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            string where = StorySave.CurrentStepDescription();
            _where.text = string.IsNullOrEmpty(where) ? string.Empty : where;
            _where.gameObject.SetActive(!string.IsNullOrEmpty(where));
            bool presenting = StorySave.SavingDisabled;
            bool canSave = !presenting && StorySave.SafeCurrentIndex() >= 0;
            _save.SetInteractable(canSave);
            _saveNote.gameObject.SetActive(presenting);

            _canvas.gameObject.SetActive(true);
            _rootCard.gameObject.SetActive(true);
            _rootGroup.interactable = true;
            _rootGroup.alpha = 1f;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_rootCard);
            WireRoot();
            MenuUi.Select(_resume.Button);
        }

        public void Resume()
        {
            if (!_paused) return;
            _paused = false;
            _slots.Close();
            _canvas.gameObject.SetActive(false);
            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }
            Time.timeScale = _prevTimeScale <= 0f ? 1f : _prevTimeScale;
            AudioListener.pause = _prevAudioPaused;
            Cursor.lockState = _restoreLock;
            Cursor.visible = _restoreVisible;
            _restoreCursorPending = true;
        }

        private void ForceClose(float timeScale)
        {
            _paused = false;
            if (_slots != null) _slots.Close();
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            Time.timeScale = timeScale;
            AudioListener.pause = false;
            _restoreCursorPending = false;
        }

        private void OpenSlots()
        {
            if (StorySave.SafeCurrentIndex() < 0 || StorySave.SavingDisabled) return;
            _rootGroup.interactable = false;
            _rootCard.gameObject.SetActive(false);
            _slots.Open();
        }

        private void CloseSlots()
        {
            _slots.Close();
            _rootCard.gameObject.SetActive(true);
            _rootGroup.interactable = true;
            WireRoot();
            MenuUi.Select(MenuUi.IsUsable(_save.Button) ? _save.Button : _resume.Button);
        }

        private void AskMainMenu()
        {
            string note = Game.Story.PresentationMode.Enabled
                ? "Sunum modunda kayıt yapılmaz; otomatik kayıt değişmedi."
                : "Bu adımın başından itibaren otomatik kayıttan devam edebilirsin.";
            _confirm.Show("Ana menüye dönülsün mü?\n<size=80%><color=#9A9DA8>" + note + "</color></size>",
                "Ana Menü", "Vazgeç", GoToMainMenu);
        }

        private void GoToMainMenu()
        {
            ForceClose(1f);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (Application.CanStreamedLevelBeLoaded(StorySave.MainMenuSceneName))
            {
                SceneManager.LoadScene(StorySave.MainMenuSceneName);
            }
            else
            {
                Debug.LogWarning("[PauseMenu] Ana menü sahnesi Build Settings'te yok: " + StorySave.MainMenuSceneName +
                                 " (MiniGames > Build Settings'i Otomatik Senkronize Et).");
            }
        }

        private void WireRoot()
        {
            MenuUi.WireGrid(new List<Selectable[]>
            {
                new Selectable[] { _resume.Button },
                new Selectable[] { _save.Button },
                new Selectable[] { _mainMenu.Button }
            });
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            _canvas = MenuUi.CreateCanvas(transform, "PauseMenu_Canvas", 2000);
            MenuUi.Stretch(_canvas, "Dim", MenuUi.Overlay, true);

            RectTransform content = MenuUi.Stretch(_canvas, "Content", new Color(0f, 0f, 0f, 0f), false);
            _rootGroup = content.gameObject.AddComponent<CanvasGroup>();

            _rootCard = MenuUi.Card(content, "PauseCard", 620f, 60, 46, 16f);
            TextMeshProUGUI title = MenuUi.Text(_rootCard, "Title", "Duraklatıldı", 50f, FontStyles.Normal, MenuUi.Gold,
                TextAlignmentOptions.Center);
            title.characterSpacing = 8f;
            _where = MenuUi.Text(_rootCard, "Where", "", 24f, FontStyles.Italic, MenuUi.Parchment,
                TextAlignmentOptions.Center);
            MenuUi.Ornament(_rootCard, "Ornament", 380f);

            _resume = MenuUi.Button(_rootCard, "Resume", "Devam", 460f, 64f, 30f, Resume);
            _save = MenuUi.Button(_rootCard, "Save", "Kaydet", 460f, 64f, 30f, OpenSlots);
            _saveNote = MenuUi.Text(_rootCard, "SaveNote", StorySave.SavingDisabledNote, 20f, FontStyles.Italic,
                MenuUi.Muted, TextAlignmentOptions.Center);
            _saveNote.gameObject.SetActive(false);
            _mainMenu = MenuUi.Button(_rootCard, "MainMenu", "Ana Menü", 460f, 64f, 30f, AskMainMenu);

            _controls = MenuUi.Text(_canvas, "Controls", "", 19f, FontStyles.Normal,
                new Color(MenuUi.Muted.r, MenuUi.Muted.g, MenuUi.Muted.b, 0.8f), TextAlignmentOptions.Center);
            RectTransform crt = _controls.rectTransform;
            crt.anchorMin = new Vector2(0.5f, 0f);
            crt.anchorMax = new Vector2(0.5f, 0f);
            crt.anchoredPosition = new Vector2(0f, 60f);
            crt.sizeDelta = new Vector2(1600f, 30f);

            // Yuva paneli ayrı bir katmanda (kök kartın CanvasGroup'u kilitlenince o da kilitlenmesin);
            // onay penceresi en üstte ve açıkken yuva panelini kilitler.
            RectTransform slotsHost = MenuUi.Stretch(_canvas, "SlotsHost", new Color(0f, 0f, 0f, 0f), false);
            CanvasGroup slotsGroup = slotsHost.gameObject.AddComponent<CanvasGroup>();
            RectTransform dialogHost = MenuUi.Stretch(_canvas, "DialogHost", new Color(0f, 0f, 0f, 0f), false);
            _confirm = new ConfirmDialog(dialogHost, slotsGroup);
            _slots = new SaveSlotsPanel(slotsHost, SaveSlotsPanel.Mode.Save, _confirm, CloseSlots,
                currentStep: StorySave.SafeCurrentIndex);

            _canvas.gameObject.SetActive(false);
        }
    }
}
