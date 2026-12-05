using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Game.Story;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.MainMenu
{
    /// <summary>Bir kayıt yuvasının içeriği (JSON olarak saklanır).</summary>
    [Serializable]
    public class StorySaveData
    {
        /// <summary>1 = yalnızca adım; 2 = adım + seçim anlık görüntüsü (<see cref="choices"/>).</summary>
        public int version = StorySave.CurrentVersion;
        /// <summary>StorySteps sırasındaki adım (StorySteps.Launch ile yeniden başlatılır).</summary>
        public int stepIndex;
        /// <summary>Kaydedildiği andaki bölüm ve adım başlığı (yalnızca liste gösterimi için).</summary>
        public int chapter;
        public string stepTitle;
        /// <summary>Kaydedildiği andaki sahne (bilgi amaçlı).</summary>
        public string sceneName;
        /// <summary>Yerel saat, DateTime.Ticks.</summary>
        public long savedAtTicks;
        /// <summary>
        /// (v2) Kayıt anındaki hikâye seçimleri / sonuçları (<see cref="StorySave.ChoiceKeys"/>). Yalnızca o an PlayerPrefs'te
        /// bulunan anahtarlar yazılır; listede olup burada olmayan anahtar yüklemede silinir.
        /// </summary>
        public List<SavedChoice> choices = new List<SavedChoice>();
    }

    /// <summary>Kaydedilmiş tek bir PlayerPrefs değeri. type: "int" | "float" | "string"; value değişmez kültürle metin.</summary>
    [Serializable]
    public class SavedChoice
    {
        public string key;
        public string type;
        public string value;
    }

    /// <summary>
    /// Hikâye kayıt sistemi.
    ///   Yuva 0 = otomatik kayıt (her hikâye adımı başladığında StorySteps.StepStarted ile yazılır),
    ///   Yuva 1..3 = elle kayıt (duraklatma menüsünden "Kaydet").
    /// Dosyalar: Application.persistentDataPath/Saves/autosave.json, slot1.json … slot3.json.
    /// Her kayıt adım sırasıyla birlikte oyuncunun seçimlerini (<see cref="ChoiceKeys"/>) de taşır. Yükleme: önce seçimler
    /// geri yazılır (listede olup kayıtta olmayanlar silinir), sonra StorySteps.TryLaunch(stepIndex) mod anahtarlarını kurar
    /// ve sahneyi açar. Yeni Oyun: listedeki tüm anahtarlar silinir. Sunum modu açıkken hiçbir kayıt yazılmaz/silinmez.
    /// </summary>
    public static class StorySave
    {
        public const int AutoSlot = 0;
        public const int ManualSlotCount = 3;
        public const string MainMenuSceneName = "MainMenu_Scene";
        public const int CurrentVersion = 2;

        private enum PrefType { Int, Float, String }

        private struct ChoiceKey
        {
            public readonly string Key;
            public readonly PrefType Type;

            public ChoiceKey(string key, PrefType type)
            {
                Key = key;
                Type = type;
            }
        }

        /// <summary>
        /// Kayda giren hikâye sonucu / seçim anahtarları (yazan → okuyan). Zincir mod anahtarları (story_chain,
        /// prince_room_mode, divan_mode, knucklebones_mode, mabeyn_*) StorySteps'e aittir, ayarlar (presentation_mode…)
        /// oyuncuya aittir; ikisi de burada YOKTUR. Yeni bir sahne kalıcı sonuç yazarsa buraya eklenmeli.
        /// </summary>
        private static readonly ChoiceKey[] ChoiceKeys =
        {
            // I · Ahır (StableManager) → FinalOffice kişiselleştirmesi
            new ChoiceKey("stable_animals_loved", PrefType.Int),
            new ChoiceKey("stable_comforted_dying_horse", PrefType.Int),
            // I · Tambur ve Gazel (TamburGazelManager) → (şimdilik yalnızca sonuç kaydı)
            new ChoiceKey("tambur_gazel_mood", PrefType.String),
            new ChoiceKey("tambur_gazel_score", PrefType.Int),
            new ChoiceKey("tambur_gazel_accuracy", PrefType.Float),
            new ChoiceKey("tambur_gazel_reputation", PrefType.String),
            // I · Saklambaç (HideAndSeekManager) → SageTea
            new ChoiceKey("hideseek_found", PrefType.Int),
            // I · Adaçayı (SageTeaManager) → FinalOffice
            new ChoiceKey("sage_tea_done", PrefType.Int),
            // I · Divan (DivanCallChapterOne) / II · Divan akşam (DivanCallManager)
            new ChoiceKey("divan_call_ch1_done", PrefType.Int),
            new ChoiceKey("divan_call_done", PrefType.Int),
            // Şehzadenin Odası (PrinceRoomManager)
            new ChoiceKey("prince_room_slept", PrefType.Int),
            // I · Kâbus: Ahır (NightmareStableManager)
            new ChoiceKey("nightmare1_horses_saved", PrefType.Int),
            new ChoiceKey("nightmare1_saw_mother", PrefType.Int),
            // II · Av (BoarChaseManager)
            new ChoiceKey("boarchase_rescued_by_brother", PrefType.Int),
            // II · Kâbus: Kardeşler (NightmarePalaceManager)
            new ChoiceKey("nightmare2_caught_count", PrefType.Int),
            // III · Otağ (WarCouncilManager) → Meydan (BattlefieldPlan.ReadAndClear, Start'ta okur ve siler).
            // StorySteps bunları Meydan dışındaki adımlarda zaten siler; Meydan adımının kaydında plan korunur.
            new ChoiceKey("ch3_war_attack", PrefType.String),
            new ChoiceKey("ch3_war_enemy_guess", PrefType.String),
            new ChoiceKey("ch3_war_enemy_actual", PrefType.String),
            new ChoiceKey("ch3_war_archers", PrefType.String),
            new ChoiceKey("ch3_war_sipahi", PrefType.String),
            new ChoiceKey("ch3_war_azap", PrefType.String),
            new ChoiceKey("ch3_war_akinci", PrefType.String),
            new ChoiceKey("ch3_war_scouts_used", PrefType.Int),
            new ChoiceKey("ch3_war_council_done", PrefType.Int),
            // III · Meydan (BattlefieldManager) → Kâbus: Baba (NightmareFatherManager)
            new ChoiceKey("ch3_battle_done", PrefType.Int),
            new ChoiceKey("ch3_battle_outcome", PrefType.String),
            // III · Kâbus: Baba (NightmareFatherManager)
            new ChoiceKey("ch3_nightmare_done", PrefType.Int),
            new ChoiceKey("nightmare3_caught_count", PrefType.Int),
            // Final (FinalOfficeManager)
            new ChoiceKey("final_office_completed", PrefType.Int),
            new ChoiceKey("final_office_answer", PrefType.String),
        };

        // Adım başındaki seçimler (StepStarted'da alınır). Elle kayıt aynı adımı yazıyorsa bu kullanılır: yükleme adımı
        // baştan oynatır, o yüzden adımın içinde yazılan/silinen anahtarlar (ör. Meydan'ın Start'ta sildiği plan) kayda girmez.
        private static List<SavedChoice> _stepStartChoices;
        private static int _stepStartIndex = -1;

        /// <summary>Sunum modu açık mı? Açıkken kayıt yazılmaz ve silinmez (mevcut kayıtlar sunum boyunca aynen kalır).</summary>
        public static bool SavingDisabled
        {
            get
            {
                try { return PresentationMode.Enabled; }
                catch { return false; }
            }
        }

        public const string SavingDisabledNote = "Sunum modunda kayıt yapılmaz";

        private static string Directory => Path.Combine(Application.persistentDataPath, "Saves");

        private static string PathFor(int slot)
        {
            return Path.Combine(Directory, slot == AutoSlot ? "autosave.json" : "slot" + slot + ".json");
        }

        // BeforeSceneLoad: StorySteps kendi statiklerini SubsystemRegistration'da sıfırlasa bile abonelik ondan sonra yapılır
        // ve ilk sahnenin adımı da kaçmaz.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            _stepStartChoices = null;
            _stepStartIndex = -1;
            StorySteps.StepStarted -= OnStepStarted;
            StorySteps.StepStarted += OnStepStarted;
        }

        // Sahnenin Awake'lerinden sonra, Start'larından önce: adımın kendi yazdıkları henüz yoktur.
        private static void OnStepStarted(int index)
        {
            _stepStartChoices = CaptureChoices();
            _stepStartIndex = index;
            if (SavingDisabled) return;
            Write(AutoSlot, index);
        }

        public static string SlotName(int slot)
        {
            return slot == AutoSlot ? "Otomatik Kayıt" : "Kayıt " + slot;
        }

        /// <summary>Adımı ve seçimleri yuvaya yazar. Başarılıysa true. Sunum modunda hiçbir şey yazmaz (false).</summary>
        public static bool Write(int slot, int stepIndex)
        {
            if (stepIndex < 0 || slot < 0 || slot > ManualSlotCount) return false;
            if (SavingDisabled) return false;
            List<SavedChoice> choices = stepIndex == _stepStartIndex && _stepStartChoices != null
                ? new List<SavedChoice>(_stepStartChoices)
                : CaptureChoices();
            StorySaveData data = new StorySaveData
            {
                version = CurrentVersion,
                stepIndex = stepIndex,
                chapter = SafeChapter(stepIndex),
                stepTitle = SafeTitle(stepIndex),
                sceneName = SceneManager.GetActiveScene().name,
                savedAtTicks = DateTime.Now.Ticks,
                choices = choices
            };

            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                string path = PathFor(slot);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StorySave] Kayıt yazılamadı (" + SlotName(slot) + "): " + e.Message);
                return false;
            }
        }

        /// <summary>Yuvayı okur; boşsa ya da bozuksa null.</summary>
        public static StorySaveData Read(int slot)
        {
            try
            {
                string path = PathFor(slot);
                if (!File.Exists(path)) return null;
                StorySaveData data = JsonUtility.FromJson<StorySaveData>(File.ReadAllText(path));
                if (data == null || data.stepIndex < 0) return null;
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StorySave] Kayıt okunamadı (" + SlotName(slot) + "): " + e.Message);
                return null;
            }
        }

        /// <summary>Yuvayı siler. Sunum modunda silmez (false).</summary>
        public static bool Delete(int slot)
        {
            if (SavingDisabled) return false;
            try
            {
                string path = PathFor(slot);
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StorySave] Kayıt silinemedi (" + SlotName(slot) + "): " + e.Message);
                return false;
            }
        }

        /// <summary>Kayıt hâlâ var olan bir adımı mı gösteriyor? (Adım listesi kısalmışsa false.)</summary>
        public static bool CanLoad(StorySaveData data)
        {
            if (data == null || data.stepIndex < 0) return false;
            int count;
            try { count = StorySteps.Count; }
            catch { return false; }
            return data.stepIndex < count;
        }

        public static bool HasLoadableAutosave => CanLoad(Read(AutoSlot));

        /// <summary>Yuvayı yükler: seçimleri geri yazar, zamanı normale döndürür ve adımı başlatır.</summary>
        public static bool Load(int slot)
        {
            StorySaveData data = Read(slot);
            if (!CanLoad(data)) return false;
            // v1 kayıtlarında seçim yok: mevcut değerler korunur (silmek, eski kayıtla devam edenin seçimlerini yok ederdi).
            if (data.version >= 2) RestoreChoices(data.choices);
            return LaunchStep(data.stepIndex);
        }

        /// <summary>Yeni oyun: tüm seçimleri siler, ilk adımı açar. (Otomatik kayıt, adım başlayınca üzerine yazılır.)</summary>
        public static bool StartNewGame()
        {
            ClearChoices();
            return LaunchStep(0);
        }

        // ------------------------------------------------------------------
        // Seçim anlık görüntüsü
        // ------------------------------------------------------------------

        private static List<SavedChoice> CaptureChoices()
        {
            List<SavedChoice> list = new List<SavedChoice>(ChoiceKeys.Length);
            for (int i = 0; i < ChoiceKeys.Length; i++)
            {
                ChoiceKey k = ChoiceKeys[i];
                if (!PlayerPrefs.HasKey(k.Key)) continue;
                string value;
                string type;
                switch (k.Type)
                {
                    case PrefType.Int:
                        type = "int";
                        value = PlayerPrefs.GetInt(k.Key, 0).ToString(CultureInfo.InvariantCulture);
                        break;
                    case PrefType.Float:
                        type = "float";
                        value = PlayerPrefs.GetFloat(k.Key, 0f).ToString("R", CultureInfo.InvariantCulture);
                        break;
                    default:
                        type = "string";
                        value = PlayerPrefs.GetString(k.Key, string.Empty);
                        break;
                }
                list.Add(new SavedChoice { key = k.Key, type = type, value = value });
            }
            return list;
        }

        /// <summary>Listedeki anahtarları kayıttakilerle eşitler: kayıtta olan yazılır, olmayan silinir.</summary>
        private static void RestoreChoices(List<SavedChoice> saved)
        {
            Dictionary<string, SavedChoice> byKey = new Dictionary<string, SavedChoice>();
            if (saved != null)
            {
                for (int i = 0; i < saved.Count; i++)
                {
                    SavedChoice c = saved[i];
                    if (c != null && !string.IsNullOrEmpty(c.key)) byKey[c.key] = c;
                }
            }

            for (int i = 0; i < ChoiceKeys.Length; i++)
            {
                ChoiceKey k = ChoiceKeys[i];
                SavedChoice c;
                if (!byKey.TryGetValue(k.Key, out c))
                {
                    PlayerPrefs.DeleteKey(k.Key);
                    continue;
                }
                string v = c.value ?? string.Empty;
                // Tür, kayıttaki değil listedeki türdür (okuyan sahneler o türle okur); çevrilemezse anahtar silinir.
                switch (k.Type)
                {
                    case PrefType.Int:
                        int iv;
                        if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv)) PlayerPrefs.SetInt(k.Key, iv);
                        else PlayerPrefs.DeleteKey(k.Key);
                        break;
                    case PrefType.Float:
                        float fv;
                        if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) PlayerPrefs.SetFloat(k.Key, fv);
                        else PlayerPrefs.DeleteKey(k.Key);
                        break;
                    default:
                        PlayerPrefs.SetString(k.Key, v);
                        break;
                }
            }
            PlayerPrefs.Save();
        }

        private static void ClearChoices()
        {
            for (int i = 0; i < ChoiceKeys.Length; i++) PlayerPrefs.DeleteKey(ChoiceKeys[i].Key);
            PlayerPrefs.Save();
            _stepStartChoices = null;
            _stepStartIndex = -1;
        }

        private static bool LaunchStep(int index)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            try
            {
                // TryLaunch = Launch + "açılacak adım kaldı mı" bilgisi (sahnesi build'de olmayan adımları atlar).
                return StorySteps.TryLaunch(index);
            }
            catch (Exception e)
            {
                Debug.LogError("[StorySave] Hikâye adımı başlatılamadı (" + index + "): " + e);
                return false;
            }
        }

        /// <summary>"II. Bölüm — Şehzadenin Odası" biçiminde kısa açıklama.</summary>
        public static string Describe(StorySaveData data)
        {
            if (data == null) return "Boş";
            string title = CleanTitle(data.stepTitle);
            if (string.IsNullOrEmpty(title)) title = "Adım " + (data.stepIndex + 1);
            return ChapterLabel(data.chapter) + " — " + title;
        }

        /// <summary>StorySteps başlıkları "II · Oda (sabah)" biçimindedir; bölüm zaten ayrıca yazıldığı için ön ek atılır.</summary>
        public static string CleanTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return string.Empty;
            int dot = title.IndexOf(" · ", StringComparison.Ordinal);
            if (dot > 0 && dot <= 4) return title.Substring(dot + 3).Trim();
            return title.Trim();
        }

        public static string DateText(StorySaveData data)
        {
            if (data == null || data.savedAtTicks <= 0) return string.Empty;
            try
            {
                return new DateTime(data.savedAtTicks).ToString("dd.MM.yyyy  HH:mm", CultureInfo.InvariantCulture);
            }
            catch
            {
                return string.Empty;
            }
        }

        public static string ChapterLabel(int chapter)
        {
            if (chapter <= 0) return "Başlangıç";
            return Roman(chapter) + ". Bölüm";
        }

        public static string CurrentStepDescription()
        {
            int index = SafeCurrentIndex();
            if (index < 0) return string.Empty;
            return ChapterLabel(SafeChapter(index)) + " — " + CleanTitle(SafeTitle(index));
        }

        public static int SafeCurrentIndex()
        {
            try { return StorySteps.CurrentIndex; }
            catch { return -1; }
        }

        private static int SafeChapter(int index)
        {
            try { return StorySteps.Chapter(index); }
            catch { return 0; }
        }

        private static string SafeTitle(int index)
        {
            try { return StorySteps.Title(index) ?? string.Empty; }
            catch { return string.Empty; }
        }

        private static string Roman(int n)
        {
            if (n <= 0 || n >= 40) return n.ToString(CultureInfo.InvariantCulture);
            string[] tens = { "", "X", "XX", "XXX" };
            string[] ones = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX" };
            return tens[n / 10] + ones[n % 10];
        }
    }
}
