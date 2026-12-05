using System;
using Game.Core;
using MiniGames.HaremWalk;
using UnityEngine;

namespace MiniGames.MabeynWalk
{
    /// <summary>
    /// Mabeyn Avlusu geçişinin sözleşmesi. Saray kapı haritasında her kapı tek bir yere açılır:
    ///   harem → HaremCorridor (Door_Entrance, haremin cümle kapısı)   divan → DivanRoom
    ///   lala  → LalaStudy (Lala'nın ders odası)                       dis   → saray dışı (ahır / av dönüşü)
    /// Çağıran oyun <see cref="Go"/> ile "nereden geldin / nereye gidiyorsun / sonra hangi sahne" bilgisini PlayerPrefs'e
    /// yazar ve MabeynWalk'u açar; MabeynWalk açılışta anahtarları okur ve siler (<see cref="Consume"/>).
    /// PlayerPrefs: mabeyn_from, mabeyn_to (harem|divan|lala|dis), mabeyn_next_scene, mabeyn_next_id,
    /// mabeyn_ctx (ch1_day | ch1_evening | ch2_day | ch2_evening; yoksa ch1_day).
    /// (HaremWalkRoute.EnterMabeyn aynı anahtarları yazar.)
    /// </summary>
    public static class MabeynRoute
    {
        public const string SceneName = "MabeynWalk_Scene";
        public const string MiniGameId = "mabeyn_walk";
        public const string DefResource = "MiniGames/MabeynWalk_Def";

        public const string FromKey = "mabeyn_from";
        public const string ToKey = "mabeyn_to";
        public const string NextSceneKey = "mabeyn_next_scene";
        public const string NextIdKey = "mabeyn_next_id";
        public const string CtxKey = "mabeyn_ctx";

        public const string Harem = "harem";
        public const string Divan = "divan";
        public const string Lala = "lala";
        public const string Dis = "dis";

        public const string Ch1Day = "ch1_day";
        public const string Ch1Evening = "ch1_evening";
        public const string Ch2Day = "ch2_day";
        public const string Ch2Evening = "ch2_evening";

        private const string HaremWalkScene = "HaremWalk_Scene";

        public struct Request
        {
            public bool Pending;      // anahtarlar gerçekten bırakılmış mıydı (portal / editör açılışında false)
            public string From;
            public string To;
            public string NextScene;
            public string NextId;
            public string Ctx;
        }

        /// <summary>
        /// Mabeyn avlusundan geçişi başlatır. MabeynWalk Build Settings'te yoksa anahtar bırakmadan doğrudan
        /// <paramref name="nextScene"/>'e (ya da verilmişse <paramref name="fallback"/>'e) geçer; zincir takılmaz.
        /// </summary>
        public static void Go(string from, string to, string nextScene, string nextId, string ctx, Action fallback = null)
        {
            string scene = SceneName;
            string id = MiniGameId;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(DefResource);
            if (def != null)
            {
                if (!string.IsNullOrEmpty(def.sceneName)) scene = def.sceneName;
                if (!string.IsNullOrEmpty(def.miniGameId)) id = def.miniGameId;
            }

            // Sunum modu: avlu oynanmaz, avlu çıkışının (MabeynWalkManager.GoToNext → EnterNext) yaptığı gibi doğrudan
            // sıradaki sahne. Avlu hiçbir anahtar bırakmaz; HaremWalk hedefi de EnterNext'te zincirlenip atlanır.
            if (HaremWalkRoute.SkipTransitions)
            {
                EnterNext(nextScene, nextId);
                return;
            }

            if (Application.CanStreamedLevelBeLoaded(scene))
            {
                PlayerPrefs.SetString(FromKey, Normalize(from, Dis));
                PlayerPrefs.SetString(ToKey, Normalize(to, Harem));
                PlayerPrefs.SetString(NextSceneKey, nextScene ?? string.Empty);
                PlayerPrefs.SetString(NextIdKey, nextId ?? string.Empty);
                PlayerPrefs.SetString(CtxKey, string.IsNullOrEmpty(ctx) ? Ch1Day : ctx);
                PlayerPrefs.Save();
                MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                    MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
                return;
            }

            Debug.LogWarning("[MabeynWalk] " + scene + " Build Settings'te yok — doğrudan sonraki sahneye geçiliyor: " + nextScene);
            if (fallback != null)
            {
                fallback();
                return;
            }
            EnterNext(nextScene, nextId);
        }

        /// <summary>
        /// Avludan çıkınca sonraki sahneyi açar. HaremWalk'a harem kapısından girilir (kol A → şehzadenin odası);
        /// diğer sahneler Def / verilen ad ile açılır. Hub'a asla dönülmez.
        /// </summary>
        public static void EnterNext(string nextScene, string nextId)
        {
            if (nextScene == HaremWalkScene)
            {
                HaremWalkRoute.Go(HaremWalkRoute.Route.FromEntranceToPrinceRoom,
                    HaremWalkRoute.PrinceRoomFallbackScene, HaremWalkRoute.PrinceRoomFallbackId);
                return;
            }
            if (string.IsNullOrEmpty(nextScene))
            {
                Debug.LogError("[MabeynWalk] Sonraki sahne adı boş — zincir burada duruyor (hub'a dönülmez).");
                return;
            }
            // Hikâye hiçbir durumda hub'a düşmez: sahne Build Settings'te yoksa yalnızca hata yazılır.
            if (!Application.CanStreamedLevelBeLoaded(nextScene))
            {
                Debug.LogError("[MabeynWalk] Sonraki sahne Build Settings'te yok: " + nextScene
                    + " — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }
            string id = string.IsNullOrEmpty(nextId) ? IdForScene(nextScene) : nextId;
            MiniGameSession.EnterMiniGame(nextScene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
        }

        /// <summary>Bekleyen isteği okur ve anahtarları siler. Anahtar yoksa varsayılan: dış kapı → divan, Ch1 gündüz.</summary>
        public static Request Consume()
        {
            Request r = new Request();
            r.Pending = PlayerPrefs.HasKey(FromKey) || PlayerPrefs.HasKey(ToKey);
            r.From = Normalize(PlayerPrefs.GetString(FromKey, Dis), Dis);
            r.To = Normalize(PlayerPrefs.GetString(ToKey, Divan), Divan);
            r.NextScene = PlayerPrefs.GetString(NextSceneKey, string.Empty);
            r.NextId = PlayerPrefs.GetString(NextIdKey, string.Empty);
            r.Ctx = PlayerPrefs.GetString(CtxKey, Ch1Day);
            if (r.Ctx != Ch1Day && r.Ctx != Ch1Evening && r.Ctx != Ch2Day && r.Ctx != Ch2Evening) r.Ctx = Ch1Day;
            if (r.To == r.From) r.To = r.From == Divan ? Harem : Divan;

            string[] keys = { FromKey, ToKey, NextSceneKey, NextIdKey, CtxKey };
            bool any = false;
            for (int i = 0; i < keys.Length; i++)
            {
                if (!PlayerPrefs.HasKey(keys[i])) continue;
                PlayerPrefs.DeleteKey(keys[i]);
                any = true;
            }
            if (any) PlayerPrefs.Save();
            return r;
        }

        /// <summary>Resources/MiniGames altındaki MiniGameDefinition'lardan sahne adı eşleşenin id'si.</summary>
        public static string IdForScene(string sceneName)
        {
            MiniGameDefinition[] all = Resources.LoadAll<MiniGameDefinition>("MiniGames");
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].sceneName == sceneName && !string.IsNullOrEmpty(all[i].miniGameId))
                    {
                        return all[i].miniGameId;
                    }
                }
            }
            return sceneName;
        }

        /// <summary>Kapının ekranda görünen adı.</summary>
        public static string GateTitle(string gate)
        {
            switch (gate)
            {
                case Harem: return "Harem Kapısı";
                case Divan: return "Divan Kapısı";
                case Lala: return "Lala'nın Odası";
                default: return "Dış Kapı";
            }
        }

        private static string Normalize(string gate, string fallback)
        {
            if (gate == Harem || gate == Divan || gate == Lala || gate == Dis) return gate;
            return fallback;
        }
    }
}
