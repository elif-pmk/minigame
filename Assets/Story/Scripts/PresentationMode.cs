using System;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Story
{
    /// <summary>
    /// Sunum modu (canlı sunum için). Açıkken:
    ///  - Sol üst köşede küçük bir sayaç sahnede geçen süreyi (dd:ss) gösterir; her sahne açılışında 0'dan başlar.
    ///    Yanındaki yeşil sayaç sunumun toplam süresini tutar: mod açılınca 0'dan başlar, sahne geçişlerinde sıfırlanmaz,
    ///    yalnızca hikâye sahnelerinde ilerler (ana menüde / hub'da durur).
    ///  - Tab (oyun kolunda View) hikâyede bir sonraki adıma geçer (<see cref="StorySteps.Launch"/>(CurrentIndex + 1)).
    ///    Sahnelerin kendi Tab → hub kodu MiniGameSession.ReturnToHub'a gider; sunum modunda o çağrı da sonraki adıma
    ///    yönlenir (hub'a dönülmez).
    ///  - Geçiş sahneleri (Mabeyn avlusu, Harem yürüyüşleri, Chapter II bahçe geçişi) oynanmaz: hem Tab hem zincirin
    ///    kendi ilerleyişi doğrudan sıradaki gerçek sahneye geçer (bkz. <see cref="SkipTransitions"/>).
    ///  - F8 (geliştirici): sunum modunu açar / kapar, kısa "Sunum modu: açık/kapalı" yazısı.
    /// Kapalıyken hiçbir şey değişmez. Durum kaydedilmez (yalnızca oturumluk); oyun her açılışta kapalı başlar.
    /// </summary>
    public static class PresentationMode
    {
        /// <summary>Eski sürümlerin kalıcı anahtarı; artık yazılmaz, açılışta silinir.</summary>
        public const string LegacyPrefsKey = "presentation_mode";

        private static bool _enabled;
        private static float _lastAdvance = -10f;

        public static event Action<bool> EnabledChanged;

        /// <summary>Yalnızca bu oturum için (kaydedilmez); oyun her açılışta kapalı başlar.</summary>
        public static bool Enabled
        {
            get { return _enabled; }
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                Action<bool> h = EnabledChanged;
                if (h != null) h(value);
            }
        }

        /// <summary>
        /// Sunum modunda saf geçiş sahneleri (Mabeyn avlusu, Harem yürüyüşleri, Chapter II bahçe geçişi) oynanmaz:
        /// rota yardımcıları (MabeynRoute / HaremWalkRoute) yürüyüşü atlayıp doğrudan sıradaki gerçek sahneyi açar.
        /// </summary>
        public static bool SkipTransitions => _enabled;

        /// <summary>Sahne açıldığından beri geçen gerçek süre (sn; zaman ölçeğinden bağımsız).</summary>
        public static float SceneElapsed => PresentationModeRunner.SceneElapsed;

        /// <summary>Sunum modu açıldığından beri hikâye sahnelerinde geçen toplam gerçek süre (sn).</summary>
        public static float TotalElapsed => PresentationModeRunner.TotalElapsed;

        /// <summary>
        /// Hikâyede sonraki adıma geçer. Aynı tuş basışında hem bu sınıf hem sahnenin kendi Tab kodu çağırabileceği için
        /// kısa sürede gelen ikinci istek yutulur. Hikâye dışı bir sahnedeyse false döner.
        /// </summary>
        public static bool NextStep()
        {
            if (Time.unscaledTime - _lastAdvance < 0.75f) return true; // zaten geçiliyor

            // Etkin sahneyle tutarlı adım (CurrentIndex bu sahnedeyse o; değilse sahnenin varsayılan adımı).
            int cur = StorySteps.GuessIndexForScene(SceneManager.GetActiveScene().name);
            if (cur < 0) cur = StorySteps.CurrentIndex;
            if (cur < 0) return false;

            // Son adımda (Final) sonraki adım yok: Tab burada bir şey yapmaz; sahnenin kendi Tab / bitiş çağrısı
            // (ReturnToHub) StoryEnding ile ana menüye döner.
            if (cur >= StorySteps.Count - 1) return true;

            _lastAdvance = Time.unscaledTime;
            // Geçiş adımları (yürüyüşler, bahçe geçişi) TryLaunch'ta sunum modunda atlanır: sıradaki gerçek adım açılır.
            StorySteps.TryLaunch(cur + 1);
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _enabled = false;
            _lastAdvance = -10f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (PlayerPrefs.HasKey(LegacyPrefsKey))
            {
                PlayerPrefs.DeleteKey(LegacyPrefsKey);
                PlayerPrefs.Save();
            }
            MiniGameSession.ReturnToHubOverride = OnReturnToHub;
            PresentationModeRunner.Create();
        }

        /// <summary>Etkin sahne hikâye adımlarından birinin sahnesi mi? (Ana menü / hub / hikâye dışı oyunlarda false.)</summary>
        public static bool InStoryScene()
        {
            return StorySteps.GuessIndexForScene(SceneManager.GetActiveScene().name) >= 0;
        }

        private static bool OnReturnToHub()
        {
            // Hikâyenin son sahnesi (Final): sunum modu açık da kapalı da hub yerine ana menüye dönülür.
            if (StoryEnding.TryReturnToMenu()) return true;
            if (!Enabled || !InStoryScene()) return false;
            return NextStep();
        }
    }

    /// <summary>Sunum modunun sahneler arası yaşayan parçası: sayaç, Tab ve F8.</summary>
    public class PresentationModeRunner : MonoBehaviour
    {
        private static PresentationModeRunner _instance;
        private static float _sceneStart;

        private Canvas _canvas;
        private TextMeshProUGUI _timer;
        private TextMeshProUGUI _timerShadow;
        private TextMeshProUGUI _total;
        private TextMeshProUGUI _totalShadow;
        private TextMeshProUGUI _flash;
        private float _flashUntil;
        private int _shownSeconds = -1;
        private int _shownTotal = -1;
        private static float _totalSeconds;

        public static float SceneElapsed => Mathf.Max(0f, Time.unscaledTime - _sceneStart);
        public static float TotalElapsed => _totalSeconds;

        internal static void Create()
        {
            if (_instance != null) return;
            GameObject go = new GameObject("PresentationMode");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<PresentationModeRunner>();
        }

        internal static void Flash(string text)
        {
            if (_instance != null) _instance.ShowFlash(text);
        }

        private void Awake()
        {
            _sceneStart = Time.unscaledTime;
            BuildUi();
            SceneManager.sceneLoaded += OnSceneLoaded;
            PresentationMode.EnabledChanged += OnEnabledChanged;
            Apply();
        }

        /// <summary>Mod her açılışta (F8 ya da ana menü butonu) toplam sayaç 0'dan başlar.</summary>
        private void OnEnabledChanged(bool on)
        {
            if (!on) return;
            _totalSeconds = 0f;
            _shownTotal = -1;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            PresentationMode.EnabledChanged -= OnEnabledChanged;
            if (_instance == this) _instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            _sceneStart = Time.unscaledTime;
            _shownSeconds = -1;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f8Key.wasPressedThisFrame)
            {
                PresentationMode.Enabled = !PresentationMode.Enabled;
                _sceneStart = Time.unscaledTime;
                _shownSeconds = -1;
                ShowFlash(PresentationMode.Enabled ? "Sunum modu: açık" : "Sunum modu: kapalı");
            }

            bool on = PresentationMode.Enabled;
            if (on && GameInput.ExitPressed && PresentationMode.InStoryScene()) PresentationMode.NextStep();

            Apply();
            if (on)
            {
                if (PresentationMode.InStoryScene()) _totalSeconds += Time.unscaledDeltaTime;
                int total = Mathf.FloorToInt(_totalSeconds);
                if (total != _shownTotal)
                {
                    _shownTotal = total;
                    string tt = total >= 3600
                        ? (total / 3600) + ":" + (total / 60 % 60).ToString("00") + ":" + (total % 60).ToString("00")
                        : (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
                    _total.text = tt;
                    _totalShadow.text = tt;
                }

                int secs = Mathf.FloorToInt(SceneElapsed);
                if (secs != _shownSeconds)
                {
                    _shownSeconds = secs;
                    string t = (secs / 60).ToString("00") + ":" + (secs % 60).ToString("00");
                    _timer.text = t;
                    _timerShadow.text = t;
                }
            }

            if (_flash.gameObject.activeSelf)
            {
                float left = _flashUntil - Time.unscaledTime;
                if (left <= 0f) _flash.gameObject.SetActive(false);
                else
                {
                    Color c = _flash.color;
                    c.a = Mathf.Clamp01(left / 0.5f);
                    _flash.color = c;
                }
            }
        }

        private void Apply()
        {
            bool on = PresentationMode.Enabled;
            if (_timer.gameObject.activeSelf != on)
            {
                _timer.gameObject.SetActive(on);
                _timerShadow.gameObject.SetActive(on);
                _total.gameObject.SetActive(on);
                _totalShadow.gameObject.SetActive(on);
            }
        }

        private void ShowFlash(string text)
        {
            _flash.text = text;
            Color c = _flash.color;
            c.a = 1f;
            _flash.color = c;
            _flash.gameObject.SetActive(true);
            _flashUntil = Time.unscaledTime + 2f;
        }

        private void BuildUi()
        {
            GameObject canvasGo = new GameObject("PresentationMode_Canvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 5000;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Görev panelinin (sol üst, y = -28) üstündeki ince boşlukta, kutusuz küçük yazı.
            _timerShadow = MakeText(canvasGo.transform, "TimerShadow", 21f, new Color(0f, 0f, 0f, 0.7f),
                TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(13.5f, -3.5f), new Vector2(160f, 26f));
            _timer = MakeText(canvasGo.transform, "Timer", 21f, new Color(1f, 1f, 1f, 0.85f),
                TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(12f, -2f), new Vector2(160f, 26f));
            // Toplam süre: sahne sayacının sağında, yeşil.
            _totalShadow = MakeText(canvasGo.transform, "TotalShadow", 21f, new Color(0f, 0f, 0f, 0.7f),
                TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(91.5f, -3.5f), new Vector2(160f, 26f));
            _total = MakeText(canvasGo.transform, "Total", 21f, new Color(0.35f, 0.95f, 0.45f, 0.95f),
                TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(90f, -2f), new Vector2(160f, 26f));

            _flash = MakeText(canvasGo.transform, "Flash", 26f, new Color(1f, 0.93f, 0.75f, 1f),
                TextAlignmentOptions.Top, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(900f, 40f));
            _flash.gameObject.SetActive(false);
        }

        private static TextMeshProUGUI MakeText(Transform parent, string name, float size, Color color,
            TextAlignmentOptions align, Vector2 anchor, Vector2 pos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            TrainingVisualUtils.EnsureTurkishFontSupport(tmp);
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            tmp.text = string.Empty;
            return tmp;
        }
    }
}
