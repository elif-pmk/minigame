using System;

namespace MiniGames.DivanCouncil
{
    public struct DecreeOption
    {
        public string Label;
        public string HintTag;
        public string OutcomeNote;
        public int PeopleDelta;
        public int ArmyDelta;
        public int TreasuryDelta;
    }

    public struct DivanDecree
    {
        public string Id;
        public string Title;
        public string Petitioner;
        public string DocumentBody;
        public DecreeOption OptionA;
        public DecreeOption OptionB;
    }

    public struct BazaarConversation
    {
        public string SpeakerGroupTitle;
        public string Line1;
        public string Line2;
        public bool Listened;
    }

    public static class DivanCouncilData
    {
        public static DivanDecree[] CreateDecrees()
        {
            return new DivanDecree[]
            {
                new DivanDecree
                {
                    Id = "bread_shortage",
                    Title = "BUĞDAY VE EKMEK DARLIĞI",
                    Petitioner = "Şehir Kadısı & Fırıncılar Loncası",
                    DocumentBody = "Kurak geçen yaz yüzünden un ambarları yarıya indi. Fırıncılar ekmek fiyatını artırmak istiyor; mahallelerde uzun kuyruklar oluştu.",
                    OptionA = new DecreeOption
                    {
                        Label = "Devlet Ambarını Aç, Fiyatı Sabitle",
                        HintTag = "Halk ↑  •  Hazine ↓",
                        OutcomeNote = "Ambarlar halka açıldı; ekmek fiyatı sabitlendi ancak hazineden yüklü alım yapıldı.",
                        PeopleDelta = 18,
                        ArmyDelta = 4,
                        TreasuryDelta = -16
                    },
                    OptionB = new DecreeOption
                    {
                        Label = "Un Tüccarına Ek Vergi Koy, Hazineyi Koru",
                        HintTag = "Hazine ↑  •  Halk ↓",
                        OutcomeNote = "Hazineye vergi aktı fakat fırıncılar artışı ekmeğe yansıttı; sokakta homurdanmalar başladı.",
                        PeopleDelta = -15,
                        ArmyDelta = -3,
                        TreasuryDelta = 18
                    }
                },
                new DivanDecree
                {
                    Id = "garrison_pay",
                    Title = "SINIR GARNİZONU ULUFE TALEBİ",
                    Petitioner = "Yeniçeri Ağası",
                    DocumentBody = "Kuzey geçidindeki kış nöbeti ağır geçiyor. Askerler ulufelerine zam ve yeni zırh takviyesi talep ediyor; aksi halde disiplin zayıflayabilir.",
                    OptionA = new DecreeOption
                    {
                        Label = "Ulufeyi Artır ve Zırh Gönder",
                        HintTag = "Asker ↑  •  Hazine ↓",
                        OutcomeNote = "Kışlalarda sevinç var; askerlerin sadakati ve morali yükseldi.",
                        PeopleDelta = 2,
                        ArmyDelta = 20,
                        TreasuryDelta = -18
                    },
                    OptionB = new DecreeOption
                    {
                        Label = "Hazineyi Koru, Sadece Nöbet İzni Ver",
                        HintTag = "Hazine ↑  •  Asker ↓",
                        OutcomeNote = "Hazine rahatladı ama sınır garnizonunda soğuk bir kırgınlık oluştu.",
                        PeopleDelta = 5,
                        ArmyDelta = -16,
                        TreasuryDelta = 14
                    }
                },
                new DivanDecree
                {
                    Id = "bazaar_guilds",
                    Title = "ÇARŞI ESNAFI VE LONCA KİRALARI",
                    Petitioner = "Büyük Tüccarlar & Çarşı Kethüdası",
                    DocumentBody = "Büyük tüccarlar çarşıdaki dükkân kiralarını iki katına çıkarmak için ferman istiyor. Küçük esnaf ise kepenk kapatma tehlikesiyle karşı karşıya.",
                    OptionA = new DecreeOption
                    {
                        Label = "Küçük Esnafı Koru, Kiraları Dondur",
                        HintTag = "Halk ↑  •  Hazine ↓",
                        OutcomeNote = "Çarşı esnafı derin bir nefes aldı; lonca vergileri bir miktar azaldı.",
                        PeopleDelta = 16,
                        ArmyDelta = 0,
                        TreasuryDelta = -10
                    },
                    OptionB = new DecreeOption
                    {
                        Label = "Büyük Tüccara İzin Ver, Payını Al",
                        HintTag = "Hazine ↑  •  Halk ↓",
                        OutcomeNote = "Hazineye yüksek kira payı girdi ama küçük dükkânlar birer birer zor duruma düştü.",
                        PeopleDelta = -16,
                        ArmyDelta = 4,
                        TreasuryDelta = 20
                    }
                },
                new DivanDecree
                {
                    Id = "caravan_bandits",
                    Title = "KERVAN YOLLARINDA EŞKIYA BASKINI",
                    Petitioner = "Defterdar & Kervanbaşı",
                    DocumentBody = "Orman geçidinde üç ticaret kervanı soyuldu. Çarşıya baharat ve kumaş gelişi aksadı; halk hem fiyatlardan hem güvensizlikten dertli.",
                    OptionA = new DecreeOption
                    {
                        Label = "Askeri Devriye Çıkar, Yolları Temizle",
                        HintTag = "Halk ↑  •  Asker ↓  •  Hazine ↓",
                        OutcomeNote = "Geçitler güvene alındı, kervanlar yeniden akmaya başladı ancak birlikler yoruldu.",
                        PeopleDelta = 14,
                        ArmyDelta = -8,
                        TreasuryDelta = -10
                    },
                    OptionB = new DecreeOption
                    {
                        Label = "Kervanlardan Özel Koruma Haracı Al",
                        HintTag = "Asker ↑  •  Hazine ↑  •  Halk ↓",
                        OutcomeNote = "Özel muhafızlar ödüllendirildi ve hazine doldu, fakat mallar çarşıda daha da pahalandı.",
                        PeopleDelta = -12,
                        ArmyDelta = 12,
                        TreasuryDelta = 14
                    }
                },
                new DivanDecree
                {
                    Id = "aqueduct_repair",
                    Title = "ŞEHİR SU KEMERİ ONARIMI",
                    Petitioner = "Mimarbaşı",
                    DocumentBody = "Eski su kemerinde büyük bir çatlak belirdi. Onarılmazsa yaz gelmeden çarşı ve mahalle çeşmeleri kuruyacak; fakat onarım masrafı yüksek.",
                    OptionA = new DecreeOption
                    {
                        Label = "Hazineyi Aç, Kemeri Hemen Onar",
                        HintTag = "Halk ↑  •  Hazine ↓",
                        OutcomeNote = "Ustalar işe koyuldu; mahalle çeşmeleri yeniden gürül gürül akmaya başladı.",
                        PeopleDelta = 18,
                        ArmyDelta = 4,
                        TreasuryDelta = -16
                    },
                    OptionB = new DecreeOption
                    {
                        Label = "Onarımı Ertele, Kışla Surlarını Güçlendir",
                        HintTag = "Asker ↑  •  Halk ↓",
                        OutcomeNote = "Kışla surları sağlamlaştı ama halk çeşme başında uzun saatler beklemek zorunda kaldı.",
                        PeopleDelta = -16,
                        ArmyDelta = 14,
                        TreasuryDelta = 4
                    }
                }
            };
        }

        /// <summary>
        /// Divan'da verilen kararlara göre çarşıdaki esnaf ve halkın gerçek dedikodularını dinamik üretir.
        /// </summary>
        public static BazaarConversation[] BuildBazaarConversations(
            int peopleTrust,
            int armyMorale,
            int treasury,
            bool choseBreadHelp,
            bool choseGuildHelp,
            bool choseAqueductHelp)
        {
            string breadLine1 = choseBreadHelp
                ? "Fırıncı: \"Duydun mu komşu? Saray ambarları açmış, un fiyatı düşmüş!\""
                : "Fırıncı: \"Ekmeği küçültmek zorunda kaldım; saray vergiyi artırdıkça halk bize kızıyor.\"";
            string breadLine2 = peopleTrust >= 60
                ? "Müşteri: \"İlk defa saraydan halden anlayan bir karar çıktı. Allah razı olsun.\""
                : "Müşteri: \"Saraydakiler bizim derdimizi nereden bilecek... Çarşıya bir kez inseler keşke.\"";

            string guildLine1 = choseGuildHelp
                ? "Kumaşçı: \"Kiralar dondurulmasa bu ay kepenk indiriyordum, ucuz atlattık.\""
                : "Kumaşçı: \"Büyük tüccarlar her yeri aldı; biz küçük esnafın nefes alacak hali kalmadı.\"";
            string guildLine2 = treasury < 35
                ? "Baharatçı: \"Halk memnun ama hazine epey zayıflamış diyorlar, umarım vergi gelmez.\""
                : (treasury >= 65
                    ? "Baharatçı: \"Devlet kasası dolup taşıyormuş ama bizim keseye pek yansıdığı yok!\""
                    : "Baharatçı: \"Dengeyi tutturmaya çalışıyorlar gibi, yine de sokakta dikkatli olmak lazım.\"");

            string fountainLine1 = choseAqueductHelp
                ? "Çeşme Başındaki İhtiyar: \"Şükür su kemeri onarıldı, çeşmeler gürül gürül akıyor.\""
                : "Çeşme Başındaki İhtiyar: \"Kemer hâlâ çatlak, kova doldurmak için sabahtan beri sıradayız.\"";
            string fountainLine2 = armyMorale >= 60
                ? "Emekli Asker: \"Kışlada moraller yerinde, nöbetçiler sağlam ama çarşıda yankesici türedi!\""
                : "Emekli Asker: \"Askerin de tadı yok bu ara... Baksana çarşıda hırsızlar bile cirit atıyor.\"";

            return new BazaarConversation[]
            {
                new BazaarConversation
                {
                    SpeakerGroupTitle = "Fırıncı & Müşteri",
                    Line1 = breadLine1,
                    Line2 = breadLine2,
                    Listened = false
                },
                new BazaarConversation
                {
                    SpeakerGroupTitle = "Kumaşçı & Baharatçı",
                    Line1 = guildLine1,
                    Line2 = guildLine2,
                    Listened = false
                },
                new BazaarConversation
                {
                    SpeakerGroupTitle = "Emekli Asker & İhtiyar",
                    Line1 = fountainLine1,
                    Line2 = fountainLine2,
                    Listened = false
                }
            };
        }

        public static string EvaluateRulerReputation(int peopleTrust, int armyMorale, int treasury)
        {
            if (peopleTrust >= 68 && armyMorale >= 45 && treasury >= 35)
                return "Halkın Gönlünü Kazanan Adil Yönetici";
            if (peopleTrust >= 65 && treasury < 35)
                return "Cömert ama Hazineyi Zorlayan Yönetici";
            if (treasury >= 65 && peopleTrust < 45)
                return "Sert Vergici — Hazine Dolu, Sokak Huzursuz";
            if (armyMorale >= 65 && peopleTrust < 45)
                return "Demir Yumruk — Ordu Güçlü, Halk Mesafeli";
            return "Denge Arayan Temkinli Yönetici";
        }
    }
}
