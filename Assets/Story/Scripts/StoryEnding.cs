using System.Collections;
using Game.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Story
{
    /// <summary>
    /// Hikâyenin sonu: zincirin son adımının sahnesinde (Final · FinalOffice_Scene) MiniGameSession.ReturnToHub çağrılınca
    /// (sonuç ekranında tıklama / Enter ya da Tab) hub'a dönülmez; ekran siyaha kararır, ses kısılır ve ana menü
    /// (MainMenu_Scene) açılır. Sunum modu açık da kapalı da aynı. Diğer sahnelerdeki Tab → hub kısayolu değişmez.
    /// Otomatik kayıt olduğu gibi kalır (son adım): "Devam Et" finali yeniden oynatır, "Yeni Oyun" baştan başlatır.
    /// Bağlantı: PresentationMode'un ReturnToHubOverride işleyicisi önce <see cref="TryReturnToMenu"/>'yü sorar.
    /// </summary>
    public static class StoryEnding
    {
        // Game.MainMenu.StorySave.MainMenuSceneName ile aynı.
        public const string MainMenuSceneName = "MainMenu_Scene";

        private static bool _leaving;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _leaving = false;
        }

        /// <summary>Etkin sahne hikâyenin son adımının sahnesi mi?</summary>
        public static bool InFinalScene()
        {
            int last = StorySteps.Count - 1;
            if (last < 0) return false;
            string final = StorySteps.SceneName(last);
            return !string.IsNullOrEmpty(final) && SceneManager.GetActiveScene().name == final;
        }

        /// <summary>
        /// Son sahnedeysek ana menüye kararan bir geçiş başlatır ve true döner (hub'a dönülmez); değilse false.
        /// </summary>
        public static bool TryReturnToMenu()
        {
            if (!InFinalScene()) return false;
            if (_leaving) return true;
            if (!Application.CanStreamedLevelBeLoaded(MainMenuSceneName))
            {
                Debug.LogWarning("[StoryEnding] Ana menü sahnesi Build Settings'te yok: " + MainMenuSceneName +
                                 " (MiniGames > Build Settings'i Otomatik Senkronize Et).");
                return false;
            }

            _leaving = true;
            GameObject go = new GameObject("StoryEnding_Fade");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<StoryEndingFader>();
            return true;
        }

        internal static void Finished()
        {
            _leaving = false;
        }
    }

    /// <summary>Siyaha kararma + ses kısma, ardından ana menüyü yükler (menü kendi karartısıyla açılır).</summary>
    public class StoryEndingFader : MonoBehaviour
    {
        private Image _black;

        private void Awake()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6000;

            GameObject img = new GameObject("Black");
            img.transform.SetParent(transform, false);
            RectTransform rt = img.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _black = img.AddComponent<Image>();
            _black.color = new Color(0f, 0f, 0f, 0f);
            _black.raycastTarget = true; // kararırken tıklamalar alttaki sahneye gitmesin
        }

        private void Start()
        {
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            float startVolume = AudioListener.volume;
            float startAlpha = _black.color.a;

            for (float t = 0f; t < FadeDuration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / FadeDuration);
                _black.color = new Color(0f, 0f, 0f, Mathf.Lerp(startAlpha, 1f, k));
                AudioListener.volume = Mathf.Lerp(startVolume, 0f, k);
                yield return null;
            }
            _black.color = Color.black;

            // Duraklatma menüsündeki "Ana Menü" gibi: zaman ve ses normale, imleç serbest.
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MiniGameSession.ClearSavedReturnPosition();

            SceneManager.LoadScene(StoryEnding.MainMenuSceneName);

            // Menü kendi siyah perdesiyle açılıp aydınlanır; birkaç kare bekleyip bu perdeyi kaldır.
            yield return null;
            AudioListener.volume = startVolume;
            yield return null;
            StoryEnding.Finished();
            Destroy(gameObject);
        }

        private const float FadeDuration = 1.1f;
    }
}
