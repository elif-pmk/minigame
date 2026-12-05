using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Core
{
    /// <summary>
    /// Mini-game'e hangi ana sahneden (Ana Dünya veya Rüya Alemi) girildiğini ve oyuncunun
    /// dönüş pozisyonunu hafızada tutan hafif statik oturum yöneticisi.
    /// </summary>
    public static class MiniGameSession
    {
        public const string MainWorldSceneName = "MainWorld_Scene";
        public const string DreamWorldSceneName = "DreamWorld_Scene";

        public static string ReturnSceneName { get; private set; } = MainWorldSceneName;
        public static bool HasSavedReturnPosition { get; private set; }
        public static Vector3 SavedReturnPosition { get; private set; }
        public static float SavedReturnYaw { get; private set; }
        public static string ActiveMiniGameId { get; private set; } = string.Empty;

        /// <summary>
        /// (Yalnızca bildirim.) EnterMiniGame sahneyi yüklemeden hemen önce (sahne adı, mini-game id) ile çağrılır.
        /// Hikâye adımı takibi (Game.Story.StorySteps) için; davranışı değiştirmez.
        /// </summary>
        public static event System.Action<string, string> MiniGameEntering;

        /// <summary>
        /// İsteğe bağlı: ReturnToHub çağrıldığında önce bu sorulur; true dönerse hub'a dönülmez (çağıran başka yere
        /// gitmiştir). Atanmamışsa ya da false dönerse davranış aynen eskisi gibidir. (Sunum modu: Game.Story.PresentationMode.)
        /// </summary>
        public static System.Func<bool> ReturnToHubOverride;

        public static void EnterMiniGame(string sceneName, string miniGameId, string fromSceneName, Vector3 returnPosition, float returnYaw)
        {
            ReturnSceneName = string.IsNullOrEmpty(fromSceneName) ? MainWorldSceneName : fromSceneName;
            SavedReturnPosition = returnPosition;
            SavedReturnYaw = returnYaw;
            HasSavedReturnPosition = true;
            ActiveMiniGameId = miniGameId ?? string.Empty;

            System.Action<string, string> entering = MiniGameEntering;
            if (entering != null)
            {
                try { entering(sceneName, ActiveMiniGameId); }
                catch (System.Exception e) { Debug.LogException(e); }
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                SceneManager.LoadScene(sceneName);
            }
            else
            {
                Debug.LogWarning("[MiniGameSession] Sahne Build Settings'te bulunamadı: " + sceneName);
            }
        }

        public static void TravelToRealm(string realmSceneName)
        {
            HasSavedReturnPosition = false;
            ActiveMiniGameId = string.Empty;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (Application.CanStreamedLevelBeLoaded(realmSceneName))
            {
                SceneManager.LoadScene(realmSceneName);
            }
            else
            {
                Debug.LogWarning("[MiniGameSession] Alem sahnesi Build Settings'te bulunamadı: " + realmSceneName);
            }
        }

        public static void ReturnToHub()
        {
            System.Func<bool> redirect = ReturnToHubOverride;
            if (redirect != null && redirect()) return;

            string target = string.IsNullOrEmpty(ReturnSceneName) ? MainWorldSceneName : ReturnSceneName;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (Application.CanStreamedLevelBeLoaded(target))
            {
                SceneManager.LoadScene(target);
            }
            else if (Application.CanStreamedLevelBeLoaded(MainWorldSceneName))
            {
                SceneManager.LoadScene(MainWorldSceneName);
            }
            else
            {
                Debug.LogWarning("[MiniGameSession] Dönüş sahnesi Build Settings'te bulunamadı: " + target);
            }
        }

        public static void ClearSavedReturnPosition()
        {
            HasSavedReturnPosition = false;
        }
    }
}
