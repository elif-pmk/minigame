using Game.Core;
using UnityEngine;

namespace MiniGames.HaremWalk
{
    /// <summary>
    /// Harem koridoru yürüyüşünün hangi rotada açılacağını sahneler arası taşıyan küçük statik sınıf.
    ///  - ToGarden:     Adaçayı'ndan sonra (gündüz) annenin odası kapısı → koridor → avlu → bahçe kapısı → Aşık Kemiği.
    ///  - ToPrinceRoom: Aşık Kemiği'nden sonra (akşam) bahçe kapısı → avlu → koridor → şehzadenin odası → PrinceRoom.
    ///    (Chapter II akşamı da bu rotayı kullanır: DivanCall "prince_room_mode"="ch2_night" bırakıp çağırır.)
    ///  - ToTraining:   Chapter II sabahı, şehzadenin odası kapısı → koridor → avlu → bahçe kapısı → saray bahçesi
    ///    (Aşık Kemiği sahnesi, geçiş modu) → abinin kapısı → Okçuluk (talimhane). Bkz. <see cref="EnterTrainingThroughGarden"/>.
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
            ToTraining = 2,
            /// <summary>Chapter I akşamı (Aşık Kemiği'nden sonra): bahçe kapısı → avlu → kemer → kol A → harem ana kapısı (Door_Entrance) → Mabeyn (harem→divan).</summary>
            ToHaremEntrance = 3,
            /// <summary>Mabeyn'den harem ana kapısından (Door_Entrance) girip kol A'yı kuzeye yürü → şehzadenin odası kapısı → PrinceRoom.</summary>
            FromEntranceToPrinceRoom = 4
        }

        // Mabeyn avlusu sözleşmesi (MabeynWalk okur ve siler). Derleme bağımlılığı olmasın diye burada yerel kopya.
        public const string MabeynFromKey = "mabeyn_from";
        public const string MabeynToKey = "mabeyn_to";
        public const string MabeynNextSceneKey = "mabeyn_next_scene";
        public const string MabeynNextIdKey = "mabeyn_next_id";
        public const string MabeynCtxKey = "mabeyn_ctx";
        public const string MabeynFallbackScene = "MabeynWalk_Scene";
        public const string MabeynFallbackId = "mabeyn_walk";

        /// <summary>
        /// Mabeyn avlusunu açar (from: harem|divan|lala|dis, to: aynı). Mabeyn sahnesi yoksa doğrudan son sahneye geçer.
        /// </summary>
        public static void EnterMabeyn(string from, string to, string nextScene, string nextId, string ctx)
        {
            string scene = MabeynFallbackScene;
            string id = MabeynFallbackId;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>("MiniGames/MabeynWalk_Def");
            if (def != null)
            {
                if (!string.IsNullOrEmpty(def.sceneName)) scene = def.sceneName;
                if (!string.IsNullOrEmpty(def.miniGameId)) id = def.miniGameId;
            }

            if (!SkipTransitions && Application.CanStreamedLevelBeLoaded(scene))
            {
                PlayerPrefs.SetString(MabeynFromKey, from);
                PlayerPrefs.SetString(MabeynToKey, to);
                PlayerPrefs.SetString(MabeynNextSceneKey, nextScene ?? string.Empty);
                PlayerPrefs.SetString(MabeynNextIdKey, nextId ?? string.Empty);
                PlayerPrefs.SetString(MabeynCtxKey, ctx ?? string.Empty);
                PlayerPrefs.Save();
                MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                    MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
                return;
            }

            if (!SkipTransitions)
            {
                Debug.LogWarning("[HaremWalk] " + scene + " Build Settings'te yok — doğrudan sonraki sahneye geçiliyor: " + nextScene);
            }
            EnterDirect(nextScene, nextId);
        }

        /// <summary>
        /// Sunum modunda saf geçiş sahneleri (Mabeyn avlusu, Harem yürüyüşü, Chapter II bahçe geçişi) atlanır:
        /// bu sınıf ve <c>MabeynRoute</c> yürüyüş sahnesini açmak yerine "sahne yok" yolundan doğrudan sıradaki gerçek
        /// sahneye geçer; yürüyüşün bırakacağı anahtarlar (ör. story_chain=ch2) yine yazılır. Kapalıyken etkisizdir.
        /// </summary>
        public static bool SkipTransitions => global::Game.Story.PresentationMode.SkipTransitions;

        /// <summary>
        /// Zincirde sıradaki sahneyi doğrudan açar. Hikâye hiçbir durumda hub'a düşmez: sahne Build Settings'te yoksa
        /// yalnızca hata yazılır (MiniGames > Build Settings'i Otomatik Senkronize Et).
        /// </summary>
        public static void EnterDirect(string scene, string id)
        {
            if (string.IsNullOrEmpty(scene))
            {
                Debug.LogError("[HaremWalk] Sıradaki sahne adı boş — zincir burada duruyor (hub'a dönülmez).");
                return;
            }
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[HaremWalk] " + scene + " Build Settings'te yok — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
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

        /// <summary>Aşık Kemiği'ne "oyun yok, bahçeden talimhaneye geç" bilgisi (KnucklebonesManager okuyup siler).</summary>
        public const string GardenPassKey = "knucklebones_mode";
        public const string GardenPassCh2 = "ch2_pass";

        private static bool _pending;
        private static Route _route = Route.ToGarden;
        private static string _targetScene;
        private static string _targetId;

        /// <summary>
        /// Rotayı ayarlar ve yürüyüş sahnesini açar. Yürüyüş sahnesi Build Settings'te yoksa doğrudan hedefe,
        /// hub'a asla dönülmez (EnterDirect).
        /// </summary>
        public static void Go(Route route, string targetScene, string targetId)
        {
            _pending = true;
            _route = route;
            _targetScene = targetScene;
            _targetId = targetId;

            // Sunum modunda yalnızca Ch2 sabahı (ToTraining) oynanır: kısaltılmış hâli, üvey kardeşlerin fısıltısı
            // (HaremWalkManager.PresentationWhisper). Diğer rotalar atlanır.
            bool skip = SkipTransitions && route != Route.ToTraining;
            if (!skip && Application.CanStreamedLevelBeLoaded(SceneName))
            {
                MiniGameSession.EnterMiniGame(SceneName, MiniGameId, MiniGameSession.ReturnSceneName,
                    MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
                return;
            }

            // Sunum modu ya da yürüyüş sahnesi yok: yürüyüşün çıkışıyla aynı yere (HaremWalkManager.GoToTarget).
            _pending = false;
            if (!SkipTransitions)
            {
                Debug.LogWarning("[HaremWalk] " + SceneName + " Build Settings'te yok — doğrudan hedefe geçiliyor: " + targetScene);
            }
            if (route == Route.ToHaremEntrance)
            {
                EnterMabeyn("harem", "divan", targetScene, targetId, "ch1_evening");
                return;
            }
            if (route == Route.ToTraining)
            {
                EnterTrainingThroughGarden(targetScene, targetId);
                return;
            }
            EnterDirect(targetScene, targetId);
        }

        /// <summary>
        /// Chapter II sabahı, harem bahçe kapısından sonra: talimhane bahçenin (Aşık Kemiği mekânı) ardında, abinin
        /// kapısının ötesindedir. Aşık Kemiği sahnesi geçiş modunda açılır ("knucklebones_mode"="ch2_pass"; oyun yok,
        /// oyuncu bahçeyi yürüyerek geçer ve "story_chain"="ch2"yi kendisi bırakıp Okçuluk'u açar). Bahçe sahnesi
        /// Build Settings'te yoksa doğrudan Okçuluk'a (anahtar burada bırakılır), hub'a asla dönülmez.
        /// </summary>
        public static void EnterTrainingThroughGarden(string trainingScene, string trainingId)
        {
            string garden;
            string gardenId;
            ResolveFromDefinition(GardenFallbackId, GardenFallbackScene, out garden, out gardenId);
            if (!SkipTransitions && !string.IsNullOrEmpty(garden) && Application.CanStreamedLevelBeLoaded(garden))
            {
                PlayerPrefs.SetString(GardenPassKey, GardenPassCh2);
                PlayerPrefs.Save();
                MiniGameSession.EnterMiniGame(garden, gardenId, MiniGameSession.ReturnSceneName,
                    MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
                return;
            }

            // Sunum modu ya da bahçe sahnesi yok: bahçe çıkışının (KnucklebonesManager.EnterArcheryFromGarden) yaptığı gibi
            // "story_chain"="ch2" bırakılır, Okçuluk açılır. Bahçe anahtarı (knucklebones_mode) yazılmaz.
            if (!SkipTransitions) Debug.LogWarning("[HaremWalk] Bahçe sahnesi (" + garden + ") yok — doğrudan Okçuluk'a geçiliyor.");
            if (PlayerPrefs.HasKey(GardenPassKey)) PlayerPrefs.DeleteKey(GardenPassKey);
            PlayerPrefs.SetString(StoryChainKey, StoryChainCh2);
            PlayerPrefs.Save();
            EnterDirect(trainingScene, trainingId);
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
                else if (route == Route.ToHaremEntrance)
                {
                    ResolveFromDefinition("divan_call", "DivanCall_Scene", out targetScene, out targetId);
                }
                else
                {
                    ResolveFromDefinition(PrinceRoomFallbackId, PrinceRoomFallbackScene, out targetScene, out targetId);
                }
            }
            if (string.IsNullOrEmpty(targetId))
            {
                targetId = route == Route.ToGarden ? GardenFallbackId
                    : (route == Route.ToTraining ? TrainingFallbackId
                    : (route == Route.ToHaremEntrance ? "divan_call" : PrinceRoomFallbackId));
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
