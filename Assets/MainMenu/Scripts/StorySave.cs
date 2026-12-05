using System;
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
        public int version = 1;
        /// <summary>StorySteps sırasındaki adım (StorySteps.Launch ile yeniden başlatılır).</summary>
        public int stepIndex;
        /// <summary>Kaydedildiği andaki bölüm ve adım başlığı (yalnızca liste gösterimi için).</summary>
        public int chapter;
        public string stepTitle;
        /// <summary>Kaydedildiği andaki sahne (bilgi amaçlı).</summary>
        public string sceneName;
        /// <summary>Yerel saat, DateTime.Ticks.</summary>
        public long savedAtTicks;
    }

    /// <summary>
    /// Hikâye kayıt sistemi.
    ///   Yuva 0 = otomatik kayıt (her hikâye adımı başladığında StorySteps.StepStarted ile yazılır),
    ///   Yuva 1..3 = elle kayıt (duraklatma menüsünden "Kaydet").
    /// Dosyalar: Application.persistentDataPath/Saves/autosave.json, slot1.json … slot3.json.
    /// Yükleme yalnızca adım sırasını kullanır: StorySteps.Launch(stepIndex) gerekli anahtarları kurar ve sahneyi açar.
    /// </summary>
    public static class StorySave
    {
        public const int AutoSlot = 0;
        public const int ManualSlotCount = 3;
        public const string MainMenuSceneName = "MainMenu_Scene";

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
            StorySteps.StepStarted -= OnStepStarted;
            StorySteps.StepStarted += OnStepStarted;
        }

        private static void OnStepStarted(int index)
        {
            Write(AutoSlot, index);
        }

        public static string SlotName(int slot)
        {
            return slot == AutoSlot ? "Otomatik Kayıt" : "Kayıt " + slot;
        }

        /// <summary>Adımı yuvaya yazar. Başarılıysa true.</summary>
        public static bool Write(int slot, int stepIndex)
        {
            if (stepIndex < 0 || slot < 0 || slot > ManualSlotCount) return false;
            StorySaveData data = new StorySaveData
            {
                stepIndex = stepIndex,
                chapter = SafeChapter(stepIndex),
                stepTitle = SafeTitle(stepIndex),
                sceneName = SceneManager.GetActiveScene().name,
                savedAtTicks = DateTime.Now.Ticks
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

        public static void Delete(int slot)
        {
            try
            {
                string path = PathFor(slot);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StorySave] Kayıt silinemedi (" + SlotName(slot) + "): " + e.Message);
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

        /// <summary>Yuvayı yükler: zamanı normale döndürür ve adımı başlatır.</summary>
        public static bool Load(int slot)
        {
            StorySaveData data = Read(slot);
            if (!CanLoad(data)) return false;
            return LaunchStep(data.stepIndex);
        }

        /// <summary>Yeni oyun: ilk adım. (Otomatik kayıt, adım başlayınca üzerine yazılır.)</summary>
        public static bool StartNewGame()
        {
            return LaunchStep(0);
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
