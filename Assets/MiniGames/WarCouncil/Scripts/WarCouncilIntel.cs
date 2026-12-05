using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.WarCouncil
{
    /// <summary>Haritadaki bölgelerin kimlikleri (PlayerPrefs'e bu değerler yazılır) ve ekranda görünen adları.</summary>
    public static class WarRegions
    {
        public const string GecitBati = "gecit_bati";
        public const string GecitDogu = "gecit_dogu";
        public const string Tepe = "tepe";
        public const string Koru = "koru";
        public const string Kamp = "kamp";
        public const string Koy = "koy";
        public const string Yedek = "yedek";

        /// <summary>Hücum edilebilecek ve düşman ana gücünün bulunabileceği yerler.</summary>
        public static readonly string[] Battle = { GecitBati, GecitDogu, Tepe, Koru };

        public static string DisplayName(string id)
        {
            switch (id)
            {
                case GecitBati: return "Batı Geçidi";
                case GecitDogu: return "Doğu Geçidi";
                case Tepe: return "Tepe";
                case Koru: return "Koru";
                case Kamp: return "Düşman Ordugâhı";
                case Koy: return "Köy";
                case Yedek: return "Yedek";
                default: return id;
            }
        }

        /// <summary>Yönelme hâli ("Tepeye!", "Batı Geçidine!").</summary>
        public static string Dative(string id)
        {
            switch (id)
            {
                case GecitBati: return "Batı Geçidine";
                case GecitDogu: return "Doğu Geçidine";
                case Tepe: return "Tepeye";
                case Koru: return "Koruya";
                case Kamp: return "Ordugâha";
                case Koy: return "Köye";
                default: return DisplayName(id);
            }
        }

        /// <summary>Ayrılma hâli ("Tepeden haber var").</summary>
        public static string Ablative(string id)
        {
            switch (id)
            {
                case GecitBati: return "Batı Geçidinden";
                case GecitDogu: return "Doğu Geçidinden";
                case Tepe: return "Tepeden";
                case Koru: return "Korudan";
                case Kamp: return "Ordugâhtan";
                case Koy: return "Köyden";
                default: return DisplayName(id);
            }
        }

        public static bool IsBattle(string id)
        {
            return id == GecitBati || id == GecitDogu || id == Tepe || id == Koru;
        }

        /// <summary>Birlik taşı konabilir mi (savaş yerleri + yedek).</summary>
        public static bool AcceptsUnit(string id)
        {
            return IsBattle(id) || id == Yedek;
        }

        /// <summary>Keşif eri gönderilebilir mi.</summary>
        public static bool Scoutable(string id)
        {
            return IsBattle(id) || id == Kamp || id == Koy;
        }
    }

    public enum ScoutId
    {
        KaraHasan,   // güvenilir: gördüğünü söyler
        YorukMehmed, // genç; gözü keskin, sabrı az (bazen tahmin eder)
        DeliBayram   // abartır
    }

    public class IntelNote
    {
        public string Author;
        public string Region;
        public string Text;
        public bool HasScout;
        public ScoutId Scout;
        public bool Initial;
        public bool Read;
    }

    /// <summary>
    /// Düşmanın gerçek yerleşimi ve keşif raporları. Gerçek yer sahne açılışında ağırlıklı olarak seçilir; raporlar ona göre
    /// üretilir: güvenilir erler çoğunlukla doğruyu söyler (ama hiçbiri kesin değildir), Deli Bayram abartır. Raporu iyi okuyan
    /// çoğunlukla doğru yeri bulur; kimse emin olamaz. Hiçbir rapor ya da komutan sözü "doğru cevap" diye işaretlenmez.
    /// </summary>
    public class WarIntel
    {
        public string Actual { get; private set; }

        private readonly List<ScoutId> _order = new List<ScoutId>();
        private int _next;

        public int ScoutsLeft => _order.Count - _next;

        public WarIntel()
        {
            Actual = PickActual();
            _order.Add(ScoutId.KaraHasan);
            _order.Add(ScoutId.YorukMehmed);
            _order.Add(ScoutId.DeliBayram);
            for (int i = _order.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                ScoutId t = _order[i];
                _order[i] = _order[j];
                _order[j] = t;
            }
        }

        private static string PickActual()
        {
            // Karaca Bey'in alışkanlıkları: ya tepenin ardında bekler ya da gece geçip koruya saklanır; geçitler daha az olası.
            string[] ids = { WarRegions.Tepe, WarRegions.Koru, WarRegions.GecitBati, WarRegions.GecitDogu };
            float[] w = { 3f, 3f, 2f, 2f };
            float total = 0f;
            for (int i = 0; i < w.Length; i++) total += w[i];
            float r = Random.value * total;
            for (int i = 0; i < w.Length; i++)
            {
                if (r < w[i]) return ids[i];
                r -= w[i];
            }
            return WarRegions.Tepe;
        }

        public static string ScoutName(ScoutId s)
        {
            switch (s)
            {
                case ScoutId.KaraHasan: return "Kara Hasan";
                case ScoutId.YorukMehmed: return "Yörük Mehmed";
                default: return "Deli Bayram";
            }
        }

        /// <summary>Sıradaki keşif erini verir (her er bir kez gider).</summary>
        public bool TryTakeScout(out ScoutId scout)
        {
            if (_next >= _order.Count)
            {
                scout = ScoutId.KaraHasan;
                return false;
            }
            scout = _order[_next++];
            return true;
        }

        // ------------------------------------------------------------------
        // Başlangıç raporları (masada hazır duran üç kâğıt)
        // ------------------------------------------------------------------

        public List<IntelNote> InitialNotes()
        {
            List<IntelNote> list = new List<IntelNote>();

            // 1) Ateşler: her zaman gelir. Tepe gerçekten doluysa doğrudur; değilse Karaca'nın oyalaması olabilir.
            list.Add(new IntelNote
            {
                Author = "Gece nöbetçisi",
                Region = WarRegions.Tepe,
                Text = "Tepenin ardında ateşler çok. Saydım, şaşırdım; kırktan fazla.",
                Initial = true
            });

            // 2) "Geçitte at izi yok": hangi geçit, kim yazdı?
            string ford;
            ScoutId author;
            bool actualIsFord = Actual == WarRegions.GecitBati || Actual == WarRegions.GecitDogu;
            if (actualIsFord && Random.value < 0.5f)
            {
                ford = Actual;               // yanlış rapor: Bayram geçide hiç gitmemiş olabilir
                author = ScoutId.DeliBayram;
            }
            else
            {
                if (actualIsFord) ford = Actual == WarRegions.GecitBati ? WarRegions.GecitDogu : WarRegions.GecitBati;
                else ford = Random.value < 0.5f ? WarRegions.GecitBati : WarRegions.GecitDogu;
                author = Random.value < 0.5f ? ScoutId.KaraHasan : ScoutId.YorukMehmed;
            }
            list.Add(new IntelNote
            {
                Author = ScoutName(author),
                HasScout = true,
                Scout = author,
                Region = ford,
                Text = (ford == WarRegions.GecitBati ? "Batı geçidinde" : "Doğu geçidinde") + " at izi yok. Çamur düz, kimse geçmemiş.",
                Initial = true
            });

            // 3) Köylüler: belirsiz, her zaman aynı.
            list.Add(new IntelNote
            {
                Author = "Köy kethüdası",
                Region = WarRegions.Koy,
                Text = "Köylüler gece sesler duymuş. Kimi ırmaktan der, kimi korudan. Kapılarını açmaya korkmuşlar.",
                Initial = true
            });
            return list;
        }

        // ------------------------------------------------------------------
        // Keşif raporu
        // ------------------------------------------------------------------

        public IntelNote Report(ScoutId scout, string region)
        {
            string text;
            if (scout == ScoutId.DeliBayram)
            {
                bool loud = region == WarRegions.Kamp || region == WarRegions.Koy || region == Actual || Random.value < 0.55f;
                text = loud ? Exaggerated(region) : Negative(region);
            }
            else
            {
                float pTrue = scout == ScoutId.KaraHasan ? 0.9f : 0.75f;
                bool truthful = Random.value < pTrue;
                if (region == WarRegions.Kamp)
                {
                    bool east = Actual == WarRegions.Tepe || Actual == WarRegions.GecitDogu;
                    if (!truthful) east = !east;
                    text = "Ordugâha yaklaştım. Ateşler yanıyor ama at ahırları yarı boş. Taze izler "
                           + (east ? "doğuya, tepeye doğru" : "batıya, ırmağa doğru") + " gidiyor.";
                }
                else if (region == WarRegions.Koy)
                {
                    string about = Actual;
                    if (!truthful)
                    {
                        do
                        {
                            about = WarRegions.Battle[Random.Range(0, WarRegions.Battle.Length)];
                        } while (about == Actual);
                    }
                    text = VillageText(about);
                }
                else
                {
                    bool there = region == Actual;
                    bool says = truthful ? there : !there;
                    text = says ? Positive(region) : Negative(region);
                }
                if (scout == ScoutId.YorukMehmed && Random.value < 0.4f)
                {
                    text += " Ama sis vardı; çok yaklaşamadım.";
                }
            }

            return new IntelNote
            {
                Author = ScoutName(scout),
                HasScout = true,
                Scout = scout,
                Region = region,
                Text = text
            };
        }

        private static string Positive(string region)
        {
            switch (region)
            {
                case WarRegions.Tepe:
                    return "Tepenin arka yamacına dolandım. Atlar bağlı, eğerleri üstünde. Sırtta gözcüler var.";
                case WarRegions.Koru:
                    return "Korunun içinde taze kırık dallar, yaş gübre. Ağaçların arasında bir an demir parladı.";
                case WarRegions.GecitBati:
                    return "Batı geçidinin karşı yakasında kalkanlar dizilmiş. Suyun içine kazık çakıyorlar.";
                default:
                    return "Doğu geçidinde ayak izi çok, çamur bulanık. Karşı yakada sessiz bir kalabalık var; ateş yakmıyorlar.";
            }
        }

        private static string Negative(string region)
        {
            switch (region)
            {
                case WarRegions.Tepe:
                    return "Tepenin ardına dolandım. Ateşler yanıyor ama başlarında üç beş çoban var. Ateşlerin çoğu boşuna yanıyor.";
                case WarRegions.Koru:
                    return "Korunun içine kadar girdim, şehzadem. Kuş bile kıpırdamıyor; adam yok. Yalnızca eski bir kömürcü izi.";
                case WarRegions.GecitBati:
                    return "Batı geçidi boş. Su diz boyu; karşıda iki nöbetçi var, uyukluyorlar.";
                case WarRegions.GecitDogu:
                    return "Doğu geçidinde at izi yok. Çamur düz, kimse geçmemiş.";
                case WarRegions.Kamp:
                    return "Ordugâh sessiz, şehzadem. Ateşler var, adam var. Kaç kişi, bilemedim.";
                default:
                    return "Köy sessiz. Kimse bir şey görmemiş.";
            }
        }

        private static string Exaggerated(string region)
        {
            switch (region)
            {
                case WarRegions.Kamp:
                    return "Ordugâh dolu, şehzadem! Hepsi orada, sabahı bekliyorlar. Binlerce!";
                case WarRegions.Koy:
                    return "Köylüler her yerden ses duymuş, şehzadem! Her yerden! Ben de duydum!";
                case WarRegions.Tepe:
                    return "Tepenin ardı dolu, şehzadem! Yüzlerce atlı… belki bin! Mızrakları ay ışığında gördüm!";
                case WarRegions.Koru:
                    return "Koru dolu, şehzadem! Her ağacın ardında bir adam! Yüzlerce!";
                case WarRegions.GecitBati:
                    return "Batı geçidi dolu, şehzadem! Yüzlerce kalkan, suyun içine kadar!";
                default:
                    return "Doğu geçidi dolu, şehzadem! Yüzlerce atlı, belki bin!";
            }
        }

        private static string VillageText(string about)
        {
            switch (about)
            {
                case WarRegions.Koru:
                    return "Köylülerle konuştum. Gece korudan nal sesi, kişneme duymuşlar. Bir çocuk \"ağaçlar yürüdü\" diyor.";
                case WarRegions.GecitBati:
                    return "Köylüler gece batı geçidinden su şıpırtısı duymuş; çok adam suya girip çıkmış gibi.";
                case WarRegions.GecitDogu:
                    return "Köylüler doğudan, ırmak tarafından sesler duymuş. Uzak ama çok.";
                default:
                    return "Köylüler korudan ses duymamış. Yalnızca tepe tarafında ateşler görmüşler; bütün gece.";
            }
        }
    }
}
