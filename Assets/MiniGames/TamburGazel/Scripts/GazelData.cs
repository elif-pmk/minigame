using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.TamburGazel
{
    public enum GazelMood
    {
        Huzun = 0,
        Ozlem = 1,
        GizliOfke = 2,
        KafiyeBozuk = 3 // "tuhaf" seçenek: kafiyeye oturmaz ama yine de yazılır; sadece Lala'nın yorumu değişir
    }

    public class GazelOption
    {
        public readonly string Word;
        public readonly GazelMood Mood;

        public GazelOption(string word, GazelMood mood)
        {
            Word = word;
            Mood = mood;
        }

        public bool BreaksRhyme => Mood == GazelMood.KafiyeBozuk;
    }

    public class GazelBeyit
    {
        public readonly string Line1;
        public readonly string Line2Prefix;
        public readonly string Line2Suffix;
        public readonly GazelOption[] Options;

        public GazelBeyit(string line1, string line2Prefix, string line2Suffix, params GazelOption[] options)
        {
            Line1 = line1;
            Line2Prefix = line2Prefix;
            Line2Suffix = line2Suffix;
            Options = options;
        }
    }

    public class GazelMoodResult
    {
        public GazelMood Mood;
        public string MoodName;
        public string PrefsValue;
        public string Reputation;
        public string Whisper;
        public string LalaFinalLine;
        public Color Color;
    }

    /// <summary>
    /// Şehzadenin gazeli. Redif: "kaldı bana". Kafiye: "-an".
    /// Her boşluk için üç kafiyeli seçenek (Hüzün / Özlem / Gizli Öfke) + kafiyeye oturmayan tuhaf bir kelime.
    /// Puan / doğru-yanlış yoktur: hangi kelime seçilirse seçilsin (ya da gazel geçilse de) oyun devam eder,
    /// yalnızca Lala'nın yorumu ve saray fısıltısı değişir.
    /// Mahlas: Sükuti ("susan, sükût eden").
    /// </summary>
    public static class GazelData
    {
        public const string Mahlas = "Sükuti";
        public const string Title = "Gazel";
        public const string Redif = "kaldı bana";

        public static readonly GazelBeyit[] Beyits =
        {
            // 1 — Matla: taşınan isim
            new GazelBeyit(
                "Babamdan bir ad ile bir de nişan kaldı bana",
                "Bu ağır mirastan yalnız",
                Redif,
                new GazelOption("hicran", GazelMood.Ozlem),
                new GazelOption("keder", GazelMood.KafiyeBozuk),
                new GazelOption("tufan", GazelMood.GizliOfke),
                new GazelOption("figan", GazelMood.Huzun)),

            // 2 — Babanın gölgesi
            new GazelBeyit(
                "Gölgesi düştü yoluma, görmedim gün yüzünü",
                "Taht değil, taç değil, bir",
                Redif,
                new GazelOption("meydan", GazelMood.GizliOfke),
                new GazelOption("viran", GazelMood.Huzun),
                new GazelOption("gölge", GazelMood.KafiyeBozuk),
                new GazelOption("kervan", GazelMood.Ozlem)),

            // 3 — Ahırdaki atlara özlem
            new GazelBeyit(
                "Ahırda taylar kişner, bekler beni her seher",
                "Dörtnala koşmak yerine bir",
                Redif,
                new GazelOption("hasret", GazelMood.KafiyeBozuk),
                new GazelOption("seyran", GazelMood.Ozlem),
                new GazelOption("hazan", GazelMood.Huzun),
                new GazelOption("isyan", GazelMood.GizliOfke)),

            // 4 — Makta (mahlas beyti): söylenemeyen şey
            new GazelBeyit(
                "Dilin diyemediğini yazdın ey " + Mahlas,
                "Kalemin ucunda bir",
                Redif,
                new GazelOption("liman", GazelMood.Ozlem),
                new GazelOption("yatağan", GazelMood.GizliOfke),
                new GazelOption("duman", GazelMood.Huzun),
                new GazelOption("sır", GazelMood.KafiyeBozuk))
        };

        public static Color MoodColor(GazelMood mood)
        {
            switch (mood)
            {
                case GazelMood.Huzun: return new Color(0.20f, 0.33f, 0.55f, 1f);     // mavi mürekkep
                case GazelMood.Ozlem: return new Color(0.55f, 0.42f, 0.10f, 1f);     // eski altın
                case GazelMood.GizliOfke: return new Color(0.58f, 0.10f, 0.10f, 1f); // koyu kızıl
                default: return new Color(0.35f, 0.32f, 0.30f, 1f);
            }
        }

        public static string MoodColorHex(GazelMood mood)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(MoodColor(mood));
        }

        public static string MoodName(GazelMood mood)
        {
            switch (mood)
            {
                case GazelMood.Huzun: return "Hüzün";
                case GazelMood.Ozlem: return "Özlem";
                case GazelMood.GizliOfke: return "Gizli Öfke";
                default: return "-";
            }
        }

        /// <summary>
        /// Çoğunluk ruh halini belirler. Eşitlikte son (mahlas) beytin ruh hali kazanır —
        /// 4 seçim / 3 ruh halinde eşitlik yalnızca 2-2 olabilir ve son beyit o ikisinden biridir.
        /// </summary>
        public static GazelMood ResolveMood(IList<GazelMood> choices)
        {
            int[] counts = new int[3];
            for (int i = 0; i < choices.Count; i++)
            {
                int m = (int)choices[i];
                if (m >= 0 && m < 3) counts[m]++;
            }

            int best = Mathf.Max(counts[0], Mathf.Max(counts[1], counts[2]));
            if (choices.Count > 0)
            {
                GazelMood last = choices[choices.Count - 1];
                int lastIdx = (int)last;
                if (lastIdx >= 0 && lastIdx < 3 && counts[lastIdx] == best)
                {
                    return last;
                }
            }

            for (int m = 0; m < 3; m++)
            {
                if (counts[m] == best) return (GazelMood)m;
            }
            return GazelMood.Huzun;
        }

        /// <summary>Seçimler arasında en az bir ruh hali (Hüzün / Özlem / Gizli Öfke) taşıyan kelime var mı?</summary>
        public static bool HasAnyMood(IList<GazelMood> choices)
        {
            if (choices == null) return false;
            for (int i = 0; i < choices.Count; i++)
            {
                int m = (int)choices[i];
                if (m >= 0 && m < 3) return true;
            }
            return false;
        }

        /// <summary>Seçimlere göre sonucu verir; hiç ruh hali yoksa (gazel geçildi ya da hep tuhaf kelimeler) "Sükût" sonucu döner.</summary>
        public static GazelMoodResult GetResultFor(IList<GazelMood> choices, bool skipped)
        {
            if (!HasAnyMood(choices))
            {
                return GetSilenceResult(skipped);
            }
            return GetResult(ResolveMood(choices));
        }

        /// <summary>Gazel yazılmadığında (ya da kafiyesiz kaldığında) bile saray bir şey fısıldar — ceza yok.</summary>
        public static GazelMoodResult GetSilenceResult(bool skipped)
        {
            GazelMoodResult r = new GazelMoodResult
            {
                Mood = GazelMood.KafiyeBozuk,
                MoodName = "Sükût",
                PrefsValue = "sukut",
                Reputation = "Sır",
                Color = new Color(0.62f, 0.58f, 0.52f, 1f)
            };
            if (skipped)
            {
                r.Whisper = "O gece şehzadenin kâğıdı boş kaldı.\n"
                          + "Saray, susan şehzadenin ne düşündüğünü merak edip durdu.";
                r.LalaFinalLine = "Mahlasın boşuna Sükuti değil şehzadem. Söylenmeyen söz de bir cevaptır.";
            }
            else
            {
                r.Whisper = "Gazelin kafiyesi kimseye benzemedi; dilden dile dolaşırken herkes başka türlü okudu.\n"
                          + "Şehzade tuhaf ama kendine has yazıyormuş derler.";
                r.LalaFinalLine = "Kafiye aksasa da gönül aksamadı şehzadem. Şairlerin en iyisi kuralı bilip bozanıdır.";
            }
            return r;
        }

        /// <summary>Kelime seçilince Lala'nın tepkisi (puan değil; sadece sohbet). beyitIndex ile çeşitlenir.</summary>
        public static string LalaReaction(GazelOption option, int beyitIndex)
        {
            if (option == null) return string.Empty;
            int v = Mathf.Abs(beyitIndex) % 2;
            switch (option.Mood)
            {
                case GazelMood.Huzun:
                    return v == 0
                        ? "\"" + option.Word + "\"... Ah şehzadem, içim burkuldu. Güzel düştü."
                        : "Hüzün yakışıyor kalemine. \"" + option.Word + "\" yerine oturdu.";
                case GazelMood.Ozlem:
                    return v == 0
                        ? "\"" + option.Word + "\" — uzaklara bakan bir kelime. Hoş."
                        : "Özlem kokuyor bu satır şehzadem. Devam et.";
                case GazelMood.GizliOfke:
                    return v == 0
                        ? "\"" + option.Word + "\"! Kalemin keskinmiş şehzadem... Beğendim."
                        : "Satır arasında bir kıvılcım var. Saray bunu duyar, iyi düşün.";
                default:
                    return v == 0
                        ? "\"" + option.Word + "\" mi? Heh... Kafiye biraz topalladı ama cesaretine hayran kaldım."
                        : "Bu \"" + option.Word + "\" redife pek oturmadı şehzadem, ama şiir senin. Yazdık gitti!";
            }
        }

        public static GazelMoodResult GetResult(GazelMood mood)
        {
            GazelMoodResult r = new GazelMoodResult { Mood = mood, MoodName = MoodName(mood), Color = MoodColor(mood) };
            switch (mood)
            {
                case GazelMood.Ozlem:
                    r.PrefsValue = "ozlem";
                    r.Reputation = "Merak";
                    r.Whisper = "Beyitler kapı kapı dolaştı; kimin için yazıldığını kimse çözemedi.\n"
                              + "Şehzade uzak bir yeri özlüyormuş derler.";
                    r.LalaFinalLine = "Bırak merak etsinler şehzadem. Ne düşündüğü bilinmeyen lorda kimse kolay el kaldırmaz. "
                                    + "Özlemin, kalkanın olsun.";
                    break;

                case GazelMood.GizliOfke:
                    r.PrefsValue = "gizli_ofke";
                    r.Reputation = "Tehlike";
                    r.Whisper = "Satırlar dilden dile geçtikçe keskinleşti.\n"
                              + "Şehzade'nin satır aralarında bıçak varmış derler. Ağabeyi de duymuş.";
                    r.LalaFinalLine = "Bıçağı kınında taşımayı da öğreneceksin şehzadem... "
                                    + "Ama iyi bilenmiş. Bir lordun elinde fena silah değil.";
                    break;

                default:
                    r.PrefsValue = "huzun";
                    r.Reputation = "Şefkat";
                    r.Whisper = "Gazel o gece dershaneden harem dairesine kadar elden ele geçti.\n"
                              + "Şehzade'nin gazeli haremde ağlatmış derler.";
                    r.LalaFinalLine = "Gözyaşı da bir kılıçtır şehzadem. Bugün haremi ağlatan kalem, yarın divanı yumuşatır. "
                                    + "İyi bir lord bunu bilir.";
                    break;
            }
            return r;
        }
    }
}
