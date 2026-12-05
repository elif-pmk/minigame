using Game.Core;
using MiniGames.HaremWalk;
using UnityEngine;

namespace MiniGames.DivanCall
{
    /// <summary>
    /// Divan sahnesine hikâye zincirinden girmek için tek satırlık yardımcılar.
    ///  - <see cref="EnterChapterOne"/>: Aşık Kemiği'nden sonra (Chapter I). "divan_mode"="ch1" bırakır ve DivanCall'u açar;
    ///    divan bitince akşam harem yürüyüşüyle Şehzadenin Odası'na (Chapter I gecesi, anahtarsız) gidilir.
    /// Chapter II girişi (Domuz Kovalamacası sonu) anahtarsızdır ve değişmedi.
    /// </summary>
    public static class DivanCallEntry
    {
        public const string DefResource = "MiniGames/DivanCall_Def";
        public const string FallbackScene = "DivanCall_Scene";
        public const string FallbackId = "divan_call";

        /// <summary>
        /// Chapter I divanını açar (oturum: <see cref="MiniGameSession.ReturnSceneName"/> / kayıtlı dönüş konumu korunur).
        /// DivanCall sahnesi Build Settings'te yoksa eski akışa düşer: akşam harem yürüyüşü → Şehzadenin Odası.
        /// </summary>
        public static void EnterChapterOne()
        {
            string scene = FallbackScene;
            string id = FallbackId;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(DefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                if (!string.IsNullOrEmpty(def.miniGameId)) id = def.miniGameId;
            }

            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogWarning("[DivanCall] " + scene + " Build Settings'te yok — doğrudan akşam harem yürüyüşüne geçiliyor.");
                if (PlayerPrefs.HasKey(DivanCallManager.ModeKey))
                {
                    PlayerPrefs.DeleteKey(DivanCallManager.ModeKey);
                    PlayerPrefs.Save();
                }
                string room;
                string roomId;
                HaremWalkRoute.ResolveFromDefinition(HaremWalkRoute.PrinceRoomFallbackId, HaremWalkRoute.PrinceRoomFallbackScene,
                    out room, out roomId);
                HaremWalkRoute.Go(HaremWalkRoute.Route.ToPrinceRoom, room, roomId);
                return;
            }

            PlayerPrefs.SetString(DivanCallManager.ModeKey, DivanCallManager.ModeCh1);
            PlayerPrefs.Save();
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
        }
    }
}
