using Game.Core;
using UnityEngine;

namespace MiniGames.HaremWalk
{
    /// <summary>
    /// Harem koridoru yürüyüşünün hangi rotada açılacağını sahneler arası taşıyan küçük statik sınıf.
    ///  - ToGarden:     Adaçayı'ndan sonra (gündüz) annenin odası kapısı → koridor → avlu → bahçe kapısı → Aşık Kemiği.
    ///  - ToPrinceRoom: Aşık Kemiği'nden sonra (akşam) bahçe kapısı → avlu → koridor → şehzadenin odası → PrinceRoom.
    ///    (Chapter II akşamı da bu rotayı kullanır: DivanCall "prince_room_mode"="ch2_night" bırakıp çağırır.)
    ///  - ToTraining:   Chapter II sabahı, şehzadenin odası kapısı → koridor → avlu → bahçe kapısı → Okçuluk (talimhane).
    /// Çağıran oyun <see cref="Go"/> ile rotayı ayarlar ve yürüyüş sahnesini açar. Sahne portalla ya da editörde
    /// doğrudan açılırsa (bekleyen rota yoksa) varsayılan gündüz rotası kullanılır; hedef Knucklebones_Def'ten okunur.
    /// </summary>
    public static class HaremWalkRoute
    {
        public enum Route
        {
            ToGarden = 0,
            ToPrinceRoom = 1,
            /// <summary>Chapter II sabahı: şehzadenin odası kapısı → koridor → avlu → bahçe kapısı → talimhane (Okçuluk).</summary>
            ToTraining = 2
        }

        public const string SceneName = "HaremWalk_Scene";
        public const string MiniGameId = "harem_walk";

        // Varsayılan hedefler (ilgili *_Def.asset bulunamazsa).
        public const string GardenFallbackScene = "Knucklebones_Scene";
        public const string GardenFallbackId = "knucklebones";
        public const string PrinceRoomFallbackScene = "PrinceRoom_Scene";
        public const string PrinceRoomFallbackId = "prince_room";
        public const string TrainingFallbackScene = "ArcheryTraining_Scene";
        public const string TrainingFallbackId = "archery_training";

        /// <summary>
        /// Elif'in talim/av oyunlarına "hikâyeden geliyorsun" bilgisi (Chapter II). Oyun açılırken okuyup siler;
        /// anahtar yoksa oyun hub portalından açılmış gibi davranır (bitince ReturnToHub).
        /// </summary>
        public const string StoryChainKey = "story_chain";
        public const string StoryChainCh2 = "ch2";

        private static bool _pending;
        private static Route _route = Route.ToGarden;
        private static string _targetScene;
        private static string _targetId;

        /// <summary>
        /// Rotayı ayarlar ve yürüyüş sahnesini açar. Yürüyüş sahnesi Build Settings'te yoksa doğrudan hedefe,
        /// o da yoksa hub'a geçer (zincir hiçbir durumda takılı kalmaz).
        /// </summary>
        public static void Go(Route route, string targetScene, string targetId)
        {
            _pending = true;
            _route = route;
            _targetScene = targetScene;
            _targetId = targetId;

            if (Application.CanStreamedLevelBeLoaded(SceneName))
            {
                MiniGameSession.EnterMiniGame(SceneName, MiniGameId, MiniGameSession.ReturnSceneName,
                    MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
                return;
            }

            _pending = false;
            Debug.LogWarning("[HaremWalk] " + SceneName + " Build Settings'te yok — doğrudan hedefe geçiliyor: " + targetScene);
            if (!string.IsNullOrEmpty(targetScene) && Application.CanStreamedLevelBeLoaded(targetScene))
            {
                if (route == Route.ToTraining)
                {
                    PlayerPrefs.SetString(StoryChainKey, StoryChainCh2);
                    PlayerPrefs.Save();
                }
                MiniGameSession.EnterMiniGame(targetScene, targetId, MiniGameSession.ReturnSceneName,
                    MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
                return;
            }
            MiniGameSession.ReturnToHub();
        }

        /// <summary>
        /// Yürüyüş sahnesi açılırken bir kez çağrılır: bekleyen rotayı verir ve temizler. Bekleyen rota yoksa
        /// gündüz rotası + Aşık Kemiği hedefi döner.
        /// </summary>
        public static void Consume(out Route route, out string targetScene, out string targetId)
        {
            if (_pending)
            {
                route = _route;
                targetScene = _targetScene;
                targetId = _targetId;
            }
            else
            {
                route = Route.ToGarden;
                targetScene = null;
                targetId = null;
            }
            _pending = false;

            if (string.IsNullOrEmpty(targetScene))
            {
                if (route == Route.ToGarden)
                {
                    ResolveFromDefinition(GardenFallbackId, GardenFallbackScene, out targetScene, out targetId);
                }
                else if (route == Route.ToTraining)
                {
                    ResolveFromDefinition(TrainingFallbackId, TrainingFallbackScene, out targetScene, out targetId);
                }
                else
                {
                    ResolveFromDefinition(PrinceRoomFallbackId, PrinceRoomFallbackScene, out targetScene, out targetId);
                }
            }
            if (string.IsNullOrEmpty(targetId))
            {
                targetId = route == Route.ToGarden ? GardenFallbackId
                    : (route == Route.ToTraining ? TrainingFallbackId : PrinceRoomFallbackId);
            }
        }

        /// <summary>Resources/MiniGames altındaki MiniGameDefinition'lardan id'si eşleşenin sahnesini okur.</summary>
        public static void ResolveFromDefinition(string miniGameId, string fallbackScene, out string sceneName, out string id)
        {
            sceneName = fallbackScene;
            id = miniGameId;
            MiniGameDefinition[] all = Resources.LoadAll<MiniGameDefinition>("MiniGames");
            if (all == null) return;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].miniGameId == miniGameId && !string.IsNullOrEmpty(all[i].sceneName))
                {
                    sceneName = all[i].sceneName;
                    return;
                }
            }
        }
    }
}
