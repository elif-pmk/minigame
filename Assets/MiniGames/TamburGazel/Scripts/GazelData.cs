using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.TamburGazel
{
    public enum GazelMood
    {
        Huzun = 0,
        Ozlem = 1,
        GizliOfke = 2,
        KafiyeBozuk = 3 // "yanlış" seçenek: kafiyeyi bozar, Lala yeniden seçtirir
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
    /// Her boşluk için üç "doğru" seçenek (Hüzün / Özlem / Gizli Öfke) + kafiyeyi bozan bir tuzak.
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
