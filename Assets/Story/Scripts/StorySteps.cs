using System;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using HaremRoute = global::MiniGames.HaremWalk.HaremWalkRoute;
using Mabeyn = global::MiniGames.MabeynWalk.MabeynRoute;

namespace Game.Story
{
    /// <summary>
    /// Hikâyenin tam sırası (Chapter I → II → III): her sahne / mod ayrı bir adım.
    ///  - <see cref="Launch"/>: adımın zincirde gördüğü PlayerPrefs mod anahtarlarını (story_chain, prince_room_mode, divan_mode,
    ///    knucklebones_mode, mabeyn_*; HaremWalk rotası) aynen kurar, eskimiş anahtarları siler ve sahneyi açar. Adımın sahnesi
    ///    Build Settings'te yoksa sonraki var olan adıma geçilir.
    ///  - <see cref="CurrentIndex"/>: oynanan adım (bilinmiyorsa -1). MiniGameSession.EnterMiniGame bildirimi anında
    ///    sahne adı + o an bekleyen mod anahtarları adımla eşleştirilir; sahne yüklenince <see cref="StepStarted"/> ateşlenir.
    ///  - <see cref="IsTransition"/>: saf geçiş adımları (Mabeyn, Harem yürüyüşleri — Ch2 sabahı hariç —, Ch2 bahçe geçişi).
    ///    Sunum modunda TryLaunch bunları atlar (listede kalırlar: kayıtlardaki adım numaraları değişmez).
    /// Sahnelerin kendi zincir kodu değişmedi; burası yalnızca o kodun yaptığını taklit eder.
    /// </summary>
    public static class StorySteps
    {
        // Zincirin kullandığı mod anahtarları (her Launch'ta önce temizlenir).
        private const string KStoryChain = "story_chain";
        private const string KPrinceRoom = "prince_room_mode";
        private const string KDivan = "divan_mode";
        private const string KKnucklebones = "knucklebones_mode";

        private static readonly string[] TrackedKeys =
        {
            KStoryChain, KPrinceRoom, KDivan, KKnucklebones, Mabeyn.FromKey, Mabeyn.ToKey, Mabeyn.CtxKey
        };

        private static readonly string[] ClearedKeys =
        {
            KStoryChain, KPrinceRoom, KDivan, KKnucklebones,
            Mabeyn.FromKey, Mabeyn.ToKey, Mabeyn.NextSceneKey, Mabeyn.NextIdKey, Mabeyn.CtxKey
        };

        // Otağ'ın Meydan'a bıraktığı plan (Meydan adımı dışında temizlenir; Meydan'a doğrudan gelinirse varsayılan plan).
        private static readonly string[] WarPlanKeys =
        {
            "ch3_war_attack", "ch3_war_enemy_guess", "ch3_war_enemy_actual", "ch3_war_archers",
            "ch3_war_sipahi", "ch3_war_azap", "ch3_war_akinci", "ch3_war_scouts_used"
        };

        private enum Kind { Direct, Mabeyn, HaremWalk, HaremToMabeyn }

        private sealed class Step
        {
            public string Title;
            public int Chapter;
            public string Scene;           // sahnede ilk yüklenen (yürüyüşlerde yürüyüş sahnesi)
            public Kind Kind;
            public string[] Set;           // anahtar, değer, anahtar, değer…  (Launch öncesi kurulur)
            public bool DefaultForScene;   // sahne anahtarsız açılınca oynanan adım
            public bool IsTransition;      // saf geçiş (yürüyüş / bahçe geçişi): sunum modunda atlanır
            // Mabeyn / HaremWalk ayrıntısı
            public string From, To, Ctx, NextScene;
            public HaremRoute.Route Route;
        }

        private static readonly Step[] Steps = BuildSteps();

        private static int _launchIndex = -1;
        private static int _pendingIndex = -1;
        private static string _pendingScene;

        public static int Count => Steps.Length;

        /// <summary>Oynanan adım; bilinmiyorsa -1 (hub sahnelerinde -1'e döner).</summary>
        public static int CurrentIndex { get; private set; } = -1;

        /// <summary>Bir adımın sahnesi yüklenince (sahnenin Awake'lerinden sonra) adım numarasıyla ateşlenir.</summary>
        public static event Action<int> StepStarted;

        public static string Title(int index)
        {
            return Valid(index) ? Steps[index].Title : string.Empty;
        }

        public static int Chapter(int index)
        {
            return Valid(index) ? Steps[index].Chapter : 0;
        }

        /// <summary>Adımda ilk yüklenen sahnenin adı.</summary>
        public static string SceneName(int index)
        {
            return Valid(index) ? Steps[index].Scene : string.Empty;
        }

        /// <summary>
        /// Adım saf bir geçiş mi (Mabeyn avlusu, Harem yürüyüşü, Chapter II bahçe geçişi)? Sunum modunda bu adımlar
        /// oynanmaz; listede kalırlar ki kayıtlardaki adım numaraları değişmesin.
        /// </summary>
        public static bool IsTransition(int index)
        {
            return Valid(index) && Steps[index].IsTransition;
        }

        /// <summary>Adımın sahnesi Build Settings'te var mı?</summary>
        public static bool IsAvailable(int index)
        {
            return Valid(index) && Application.CanStreamedLevelBeLoaded(Steps[index].Scene);
        }

        /// <summary>
        /// Adımı zincirde nasıl açılıyorsa öyle açar (mod anahtarları + sahne). Sahnesi yoksa sonraki var olan adıma geçer.
        /// </summary>
        public static void Launch(int index)
        {
            TryLaunch(index);
        }

        /// <summary><see cref="Launch"/> ile aynı; açılacak adım kalmadıysa false döner.</summary>
        public static bool TryLaunch(int index)
        {
            if (index < 0) index = 0;
            bool skipTransitions = PresentationMode.SkipTransitions;
            while (index < Steps.Length)
            {
                // Sunum modu: geçiş adımı yerine sıradaki gerçek adım. Gerçek adımların Set'i, atlanan geçişin
                // bırakacağı anahtarları zaten içerir (divan_mode=ch1, story_chain=ch2, prince_room_mode=ch2_night…).
                if (skipTransitions && Steps[index].IsTransition)
                {
                    index++;
                    continue;
                }
                if (Application.CanStreamedLevelBeLoaded(Steps[index].Scene)) break;
                Debug.LogWarning("[StorySteps] " + Steps[index].Title + " atlandı: " + Steps[index].Scene
                    + " Build Settings'te yok.");
                index++;
            }
            if (index >= Steps.Length)
            {
                Debug.LogWarning("[StorySteps] Açılacak adım kalmadı (hikâyenin sonu).");
                return false;
            }

            Step s = Steps[index];
            for (int i = 0; i < ClearedKeys.Length; i++) PlayerPrefs.DeleteKey(ClearedKeys[i]);
            if (s.Scene != "Battlefield_Scene")
            {
                for (int i = 0; i < WarPlanKeys.Length; i++) PlayerPrefs.DeleteKey(WarPlanKeys[i]);
            }
            if (s.Set != null)
            {
                for (int i = 0; i + 1 < s.Set.Length; i += 2) PlayerPrefs.SetString(s.Set[i], s.Set[i + 1]);
            }
            PlayerPrefs.Save();

            _launchIndex = index;
            switch (s.Kind)
            {
                case Kind.Mabeyn:
                    Mabeyn.Go(s.From, s.To, s.NextScene, Mabeyn.IdForScene(s.NextScene), s.Ctx);
                    break;
                case Kind.HaremToMabeyn:
                    HaremRoute.EnterMabeyn(s.From, s.To, s.NextScene, Mabeyn.IdForScene(s.NextScene), s.Ctx);
                    break;
                case Kind.HaremWalk:
                    HaremRoute.Go(s.Route, s.NextScene, Mabeyn.IdForScene(s.NextScene));
                    break;
                default:
                    MiniGameSession.EnterMiniGame(s.Scene, Mabeyn.IdForScene(s.Scene), MiniGameSession.ReturnSceneName,
                        MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
                    break;
            }
            _launchIndex = -1;
            return true;
        }

        /// <summary>Sahne adına göre en olası adım (önce şu anki adım, sonra sahnenin varsayılanı, sonra ilk eşleşen).</summary>
        public static int GuessIndexForScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return -1;
            if (Valid(CurrentIndex) && Steps[CurrentIndex].Scene == sceneName) return CurrentIndex;
            int first = -1;
            for (int i = 0; i < Steps.Length; i++)
            {
                if (Steps[i].Scene != sceneName) continue;
                if (Steps[i].DefaultForScene) return i;
                if (first < 0) first = i;
            }
            return first;
        }

        // ------------------------------------------------------------------
        // Takip
        // ------------------------------------------------------------------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            CurrentIndex = -1;
            _launchIndex = -1;
            _pendingIndex = -1;
            _pendingScene = null;
            MiniGameSession.MiniGameEntering -= OnEntering;
            MiniGameSession.MiniGameEntering += OnEntering;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // EnterMiniGame anında: anahtarlar henüz sahne tarafından okunmamıştır.
        private static void OnEntering(string sceneName, string miniGameId)
        {
            int idx = -1;
            if (Valid(_launchIndex) && Steps[_launchIndex].Scene == sceneName) idx = _launchIndex;
            if (idx < 0) idx = Match(sceneName, true);
            if (idx < 0) idx = Match(sceneName, false);
            _pendingIndex = idx;
            _pendingScene = idx >= 0 ? sceneName : null;
        }

        private static int Match(string sceneName, bool strictKeys)
        {
            int first = -1;
            for (int i = 0; i < Steps.Length; i++)
            {
                if (Steps[i].Scene != sceneName) continue;
                if (strictKeys && !KeysMatch(Steps[i])) continue;
                if (i > CurrentIndex) return i;
                if (first < 0) first = i;
            }
            return first;
        }

        private static bool KeysMatch(Step s)
        {
            for (int k = 0; k < TrackedKeys.Length; k++)
            {
                string key = TrackedKeys[k];
                string expected = Expected(s, key);
                bool has = PlayerPrefs.HasKey(key);
                if (expected == null)
                {
                    if (has) return false;
                }
                else if (!has || PlayerPrefs.GetString(key, string.Empty) != expected)
                {
                    return false;
                }
            }
            return true;
        }

        private static string Expected(Step s, string key)
        {
            if (s.Set != null)
            {
                for (int i = 0; i + 1 < s.Set.Length; i += 2)
                {
                    if (s.Set[i] == key) return s.Set[i + 1];
                }
            }
            if (s.Kind == Kind.Mabeyn || s.Kind == Kind.HaremToMabeyn)
            {
                if (key == Mabeyn.FromKey) return s.From;
                if (key == Mabeyn.ToKey) return s.To;
                if (key == Mabeyn.CtxKey) return s.Ctx;
            }
            return null;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            string name = scene.name;
            int idx;
            if (_pendingIndex >= 0 && name == _pendingScene)
            {
                idx = _pendingIndex;
            }
            else if (name == MiniGameSession.MainWorldSceneName || name == MiniGameSession.DreamWorldSceneName)
            {
                _pendingIndex = -1;
                _pendingScene = null;
                CurrentIndex = -1;
                return;
            }
            else
            {
                idx = GuessIndexForScene(name);
            }
            _pendingIndex = -1;
            _pendingScene = null;
            if (idx < 0) return; // hikâye dışı sahne (ana menü vb.): son adım korunur

            CurrentIndex = idx;
            Action<int> h = StepStarted;
            if (h != null)
            {
                try { h(idx); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        private static bool Valid(int index)
        {
            return index >= 0 && index < Steps.Length;
        }

        // ------------------------------------------------------------------
        // Adım listesi (zincir kodundan çıkarıldı; bkz. docs/team/yalin.md)
        // ------------------------------------------------------------------

        private static Step[] BuildSteps()
        {
            const string walk = "HaremWalk_Scene";
            const string room = "PrinceRoom_Scene";
            const string divan = "DivanCall_Scene";
            var l = new List<Step>();

            // ---- Chapter I ----
            l.Add(Direct(1, "I · Ahır", "Stable_Scene", true));
            l.Add(MabeynStep(1, "I · Mabeyn (dış kapı → Lala)", Mabeyn.Dis, Mabeyn.Lala, Mabeyn.Ch1Day, "TamburGazel_Scene"));
            l.Add(Direct(1, "I · Tambur ve Gazel", "TamburGazel_Scene", true));
            l.Add(MabeynStep(1, "I · Mabeyn (Lala → harem)", Mabeyn.Lala, Mabeyn.Harem, Mabeyn.Ch1Day, "HideAndSeek_Scene"));
            l.Add(Direct(1, "I · Saklambaç", "HideAndSeek_Scene", true));
            l.Add(Direct(1, "I · Adaçayı", "SageTea_Scene", true));
            l.Add(Walk(1, "I · Harem (gündüz)", HaremRoute.Route.ToGarden, "Knucklebones_Scene", true));
            l.Add(Direct(1, "I · Aşık Kemiği", "Knucklebones_Scene", true));
            l.Add(Walk(1, "I · Harem (akşam)", HaremRoute.Route.ToHaremEntrance, divan, false, KDivan, "ch1"));
            Step m = MabeynStep(1, "I · Mabeyn (harem → divan)", Mabeyn.Harem, Mabeyn.Divan, Mabeyn.Ch1Evening, divan, KDivan, "ch1");
            m.Kind = Kind.HaremToMabeyn;
            l.Add(m);
            l.Add(Direct(1, "I · Divan", divan, false, KDivan, "ch1"));
            l.Add(MabeynStep(1, "I · Mabeyn (divan → harem)", Mabeyn.Divan, Mabeyn.Harem, Mabeyn.Ch1Evening, walk));
            l.Add(Walk(1, "I · Harem (gece)", HaremRoute.Route.FromEntranceToPrinceRoom, room, false));
            l.Add(Direct(1, "I · Şehzadenin Odası", room, true));
            l.Add(Direct(1, "I · Kâbus: Ahır", "NightmareStable_Scene", true));

            // ---- Chapter II ----
            l.Add(Direct(2, "II · Oda (sabah)", room, false, KPrinceRoom, "ch2_morning"));
            Step morning = Walk(2, "II · Harem (sabah)", HaremRoute.Route.ToTraining, "ArcheryTraining_Scene", false);
            morning.IsTransition = false; // sunum modunda kısaltılmış oynanır: yalnızca üvey kardeşlerin fısıltısı → Okçuluk
            l.Add(morning);
            Step garden = Direct(2, "II · Saray bahçesi", "Knucklebones_Scene", false, KKnucklebones, "ch2_pass");
            garden.IsTransition = true; // yalnızca yürüyerek geçiş (oyun yok)
            l.Add(garden);
            l.Add(Direct(2, "II · Okçuluk", "ArcheryTraining_Scene", true, KStoryChain, "ch2"));
            l.Add(Direct(2, "II · Kılıç", "SwordTraining_Scene", true, KStoryChain, "ch2"));
            l.Add(Direct(2, "II · Av", "BoarChase_Scene", true, KStoryChain, "ch2"));
            l.Add(MabeynStep(2, "II · Mabeyn (dış kapı → divan)", Mabeyn.Dis, Mabeyn.Divan, Mabeyn.Ch2Evening, divan));
            l.Add(Direct(2, "II · Divan (akşam)", divan, true));
            l.Add(MabeynStep(2, "II · Mabeyn (divan → harem)", Mabeyn.Divan, Mabeyn.Harem, Mabeyn.Ch2Evening, walk,
                KPrinceRoom, "ch2_night"));
            l.Add(Walk(2, "II · Harem (gece)", HaremRoute.Route.FromEntranceToPrinceRoom, room, false, KPrinceRoom, "ch2_night"));
            l.Add(Direct(2, "II · Oda (gece)", room, false, KPrinceRoom, "ch2_night"));
            l.Add(Direct(2, "II · Kâbus: Kardeşler", "NightmarePalace_Scene", true));
            l.Add(Direct(2, "II · Oda (şafak)", room, false, KPrinceRoom, "ch2_dawn"));

            // ---- Chapter III ----
            l.Add(Direct(3, "III · Otağ", "WarCouncil_Scene", true));
            l.Add(Direct(3, "III · Meydan", "Battlefield_Scene", true));
            l.Add(Direct(3, "III · Kâbus: Baba", "NightmareFather_Scene", true));

            // ---- Final (Eylül'ün FinalScenes'i; anahtar beklemez) — son adım ----
            l.Add(Direct(4, "Final · 600 yıl sonra", "FinalOffice_Scene", true));

            // Mabeyn sahnesi anahtarsız açılınca ilk Mabeyn adımı sayılır.
            for (int i = 0; i < l.Count; i++)
            {
                if (l[i].Scene == Mabeyn.SceneName) { l[i].DefaultForScene = true; break; }
            }
            return l.ToArray();
        }

        private static Step Direct(int chapter, string title, string scene, bool isDefault, params string[] set)
        {
            return new Step
            {
                Chapter = chapter, Title = title, Scene = scene, Kind = Kind.Direct, Set = set, DefaultForScene = isDefault
            };
        }

        private static Step MabeynStep(int chapter, string title, string from, string to, string ctx, string next,
            params string[] set)
        {
            return new Step
            {
                Chapter = chapter, Title = title, Scene = Mabeyn.SceneName, Kind = Kind.Mabeyn, Set = set,
                From = from, To = to, Ctx = ctx, NextScene = next, IsTransition = true
            };
        }

        private static Step Walk(int chapter, string title, HaremRoute.Route route, string target, bool isDefault,
            params string[] set)
        {
            return new Step
            {
                Chapter = chapter, Title = title, Scene = HaremRoute.SceneName, Kind = Kind.HaremWalk, Set = set,
                Route = route, NextScene = target, DefaultForScene = isDefault, IsTransition = true
            };
        }
    }
}
