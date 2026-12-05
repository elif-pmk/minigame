using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Game.Core
{
    /// <summary>
    /// Diyaloğu sol tıkla hızlı geçirme: tüm sahnelerin ortak kullandığı tek giriş noktası.
    ///
    /// Kullanım:
    ///   yield return DialogueInput.Wait(seconds);      // satır süresi kadar bekler, sol tık gelirse hemen biter
    ///   if (DialogueInput.TryConsumeAdvance()) {...}  // kendi bekleme döngüsünde (her karede çağır)
    ///
    /// Bir tık yalnızca BİR satırı geçirir (aynı karede ikinci kez tüketilemez).
    /// Sol tığın oyun girdisi olduğu anlarda (ok atma, kılıç, aşık fırlatma, hücum…) sahne
    /// <see cref="Suppressed"/> = true yapar; her sahne yüklenişinde false'a döner.
    /// "Nasıl oynanır" kartı açıkken / kapandığı karede, duraklatmada (timeScale 0) ve imleç serbestken
    /// bir UI öğesinin (buton vb.) üstüne tıklanınca satır geçmez.
    ///
    /// <see cref="IsLineActive"/>: şu an bir satır bekleniyor mu (Wait ya da TryConsumeAdvance son karelerde çağrıldı mı).
    /// FirstPersonController'ın "sol tıkla kontrolü geri al" kurtarması bunu okur: satır sürerken tık yalnızca satırı geçirir.
    /// </summary>
    public static class DialogueInput
    {
        /// <summary>true iken sol tık diyaloğu geçirmez (oyun sol tığı kendisi kullanıyor).</summary>
        public static bool Suppressed;

        private static int _consumedFrame = -1;
        private static int _activeFrame = -100;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Suppressed = false;
            _consumedFrame = -1;
            _activeFrame = -100;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                Suppressed = false;
                _activeFrame = -100;
            }
        }

        /// <summary>Bir diyalog satırı şu an ekranda bekleniyor mu (son 2 kare içinde Wait / TryConsumeAdvance çalıştı mı)?</summary>
        public static bool IsLineActive => Time.frameCount - _activeFrame <= 2;

        /// <summary>Kendi zamanlayıcısıyla satır gösteren kod, satır ekrandayken her karede çağırabilir (TryConsumeAdvance zaten çağırır).</summary>
        public static void MarkLineActive()
        {
            _activeFrame = Time.frameCount;
        }

        /// <summary>Bu karede sol tık basıldı mı (tüketmeden bakar).</summary>
        public static bool AdvancePressedRaw
        {
            get
            {
                if (Suppressed || Time.timeScale <= 0f) return false;
                if (MissionBriefing.BlocksInput) return false;
                Mouse m = Mouse.current;
                if (m == null || !m.leftButton.wasPressedThisFrame) return false;
                // İmleç serbestken bir butonun / panelin üstüne tıklamak satırı geçirmesin (seçim panelleri vb.).
                if (Cursor.lockState != CursorLockMode.Locked && EventSystem.current != null
                    && EventSystem.current.IsPointerOverGameObject())
                {
                    return false;
                }
                return true;
            }
        }

        /// <summary>Sol tık bu karede basıldıysa ve henüz tüketilmediyse tüketir ve true döner.</summary>
        public static bool TryConsumeAdvance()
        {
            MarkLineActive();
            if (_consumedFrame == Time.frameCount) return false;
            if (!AdvancePressedRaw) return false;
            _consumedFrame = Time.frameCount;
            return true;
        }

        /// <summary>
        /// Satır bekleme: <paramref name="seconds"/> kadar bekler, sol tıkla erken biter.
        /// İlk karede tık dinlenmez (satırı açan tık aynı satırı geçirmesin).
        /// </summary>
        public static IEnumerator Wait(float seconds)
        {
            MarkLineActive();
            yield return null;
            float t = 0f;
            while (t < seconds)
            {
                if (TryConsumeAdvance()) yield break;
                t += Time.deltaTime;
                yield return null;
            }
        }
    }
}
