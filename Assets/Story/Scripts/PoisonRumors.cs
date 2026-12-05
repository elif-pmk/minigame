using System.Collections.Generic;

namespace Game.Story
{
    /// <summary>
    /// Chapter III "Zehir Muamması" için hazır söylenti satırları (yalnızca statik veri).
    /// Ağabeyin zehirlenmesi hiçbir zaman çözülmez; bu satırlar sahnelerde kulağa çalınan
    /// fısıltılar, yarım cümleler ve kaçamak cevaplar olarak kullanılır. Görev işareti ya da
    /// "ipucu toplandı" arayüzü yoktur. Tasarım: docs/senaryo-zehir.md
    ///
    /// Aşamalar (stage): "ch3_early" (yas ve kuşanma, Karaca haberinden önce),
    ///                   "ch3_war" (Karaca haberi, otağ, savaş),
    ///                   "ch3_after_war" (savaş dönüşü).
    /// Konuşanlar (speakerId): lala, anne, kardes, uvey_kardes, gulbahar, nigar, kahya, serbetci,
    ///   harem_agasi, hasan, alp_aga, turgut, asker, cariye, hekim, baba, ic_ses, kamp,
    ///   asci, saka, seyis (son üçü yalnızca ch3_war; WarCouncil'in ordugâh girişi).
    /// Not (2026-12-05): Ziyafet / haber / kuşanma / baba yatağı sahneleri oynanmaz; Chapter III seferde başlar ve oyuncu
    ///   ağabeyin ölümünü ordugâhtaki askerlerden öğrenir. ch3_early satırları yine de bu sahnelerde kullanılabilir.
    ///   Yeni satırlar dizilerin SONUNA eklenir (sahneler sıra numarasıyla okur).
    /// Not (2026-12-05, kullanıcı kararı: "Baba savaşta ölsün."): Baba yatalak değildir; yaşına rağmen seferi kendisi yönetir
    ///   ve Karaca'ya karşı meydanda düşer. ch3_early / ch3_war boyunca kahraman VELİAHTTIR ("şehzadem"; "bey" = baba);
    ///   ch3_after_war'da kahraman beydir ("beyim") ve baba ölüdür: "baba" ch3_after_war satırları yalnızca kâbus / hatıra sesidir.
    ///   Kaçamak cevaplar (Deflect) savaştan önceki konuşmalar için yazılmıştır ("şehzadem").
    /// Şüphe değerleri: "gulbahar" | "nigar" | "sen" | "kimse" | "karaca".
    /// </summary>
    public static class PoisonRumors
    {
        public const string StageEarly = "ch3_early";
        public const string StageWar = "ch3_war";
        public const string StageAfterWar = "ch3_after_war";

        public static readonly string[] Stages = { StageEarly, StageWar, StageAfterWar };

        static readonly string[] Empty = new string[0];
        static readonly System.Random Rng = new System.Random();

        // speakerId -> stage -> satırlar
        static readonly Dictionary<string, Dictionary<string, string[]>> LinesTable =
            new Dictionary<string, Dictionary<string, string[]>>
        {
            ["lala"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Ağzına ne koyduğuna dikkat et şehzadem. Gerisini sonra konuşuruz.",
                    "Kim yaptı diye sorma. Sorarsan cevap verirler; doğrusunu değil.",
                    "Şerbetini önce ben tadarım. Yaşlıyım, kaybım az.",
                    "Konuşsunlar. Saray konuşmadan duramaz.",
                },
                [StageWar] = new[]
                {
                    "Otağda kimse zehirden söz etmez. Kılıçtan söz eder. İyi.",
                    "Karaca'nın adamı mı? Olabilir. Herkes olabilir şehzadem.",
                    "Askerin gözü senin elinde. Kadehine değil, kılıcına baksınlar.",
                },
                [StageAfterWar] = new[]
                {
                    "Meydandan döndün. Bir süre seni değil, Karaca'yı konuşurlar.",
                    "Sorma demiştim. Hâlâ sorma.",
                    "Ağabeyin de şerbeti soğuk severdi.",
                },
            },

            ["anne"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Oğlum, sofrada hiçbir şeye el sürme. Bana gel, ben pişiririm.",
                    "O kız geleli sarayın tadı kaçtı. Karnı büyüdükçe dili uzadı.",
                    "Benim otlarımı soruyorlarmış. Adaçayı, oğlum. Adaçayından kimse ölmez.",
                    "Sana kimse bir şey diyemez. Desinler bakalım.",
                },
                [StageWar] = new[]
                {
                    "Azığını ben hazırladım. Yolda başkasının ekmeğini yeme.",
                    "Nigâr'ın doğumu yaklaşmış. Herkes onun için dua ediyor. Duydun mu?",
                },
                [StageAfterWar] = new[]
                {
                    "Döndün. Şükür. Göster ellerini… Titremiyor.",
                    "Gülbahar'ın oğulları kapımın önünden susarak geçiyor. Eskiden gülerlerdi.",
                    "Bana öyle bakma. Ben bir şey bilmem. Bilsem de söylemem.",
                },
            },

            ["kardes"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Ağabey… herkes bir şey söylüyor. Ben dinlemiyorum.",
                    "O gece ahırdaydın, değil mi? Ben de öyle dedim onlara.",
                    "Saklambaçtaki yerimiz hâlâ duruyor. Orada kimse bir şey sormaz.",
                },
                [StageWar] = new[]
                {
                    "Ben de gelsem? Arkanı ben kollarım.",
                    "Askerler adını fısıldıyor. Kötü değil… sanırım.",
                },
                [StageAfterWar] = new[]
                {
                    "Sen yapmadın, değil mi? …Sormamam gerekiyordu. Unut.",
                    "Annem artık kendi elinden başka yemek yedirmiyor bana.",
                    "Nigâr Hatun'un çocuğu doğunca o da kardeşimiz olacak, değil mi?",
                },
            },

            ["uvey_kardes"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Babam ölünce yerine o geçecekti. Şimdi kim geçecek, bak.",
                    "Şerbetin tadı nasıldı şehzadem? Seninki tuhaf değil miydi?",
                    "Ahırdan gelir, ahıra gider. O gece de ahırdaymış. Kim görmüş?",
                    "Annemin adını bir daha ağzına alan olursa…",
                },
                [StageWar] = new[]
                {
                    "Ön safa kimi koyacaksın? Bizi mi?",
                    "Karaca'ya haber veren biri varsa, saraydadır.",
                },
                [StageAfterWar] = new[]
                {
                    "Sağ döndün. Herkes seninle sağ dönmüyor ama.",
                    "Annem bir şey yapmadı. Senin annen otlardan anlar; bizimki anlamaz.",
                    "Abin seni öldürecek demiştik. Yanılmışız.",
                },
            },

            ["gulbahar"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "İki oğul büyüttüm. Bir oğlu zehirlemek ne demek, bilirim.",
                    "Nigâr o gece başım dönüyor deyip erken kalktı. Başı mı dönüyordu?",
                    "Beni mi soruyorsun şehzadem? Sor. Sor da herkes duysun.",
                    "Ağabeyin oğullarımı korkuturdu. Ağlamadım diye mi suçluyum?",
                },
                [StageWar] = new[]
                {
                    "Oğullarımı ön safa koyma. Senden ricam bu kadar.",
                    "Karnındaki çocuk oğlan olursa sıra kimde, bir hesapla.",
                },
                [StageAfterWar] = new[]
                {
                    "Döndün. Oğullarım da döndü. Teşekkür mü etmeliyim?",
                    "Senin kadehini aldı, öyle mi? O hep senin olanı alırdı.",
                    "Beni uzak konağa göndermek istiyorlarmış. Gönder. Zehir orada da bulunur.",
                },
            },

            ["nigar"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "O gece kusuyordum. Hekime sorun. Gebe kadın zehir mi taşır?",
                    "Gülbahar Hatun ağlamadı. Bir damla bile.",
                    "Ağabeyin bana 'doğurduğun gün görürüz' demişti. Bunu da söylesinler.",
                    "Benim çocuğumu kimseden korumanıza gerek yok şehzadem. Sizden de.",
                },
                [StageWar] = new[]
                {
                    "Siz yokken bu harem bana dar gelecek. Kapımdan geçenleri sayıyorum.",
                    "Karaca'nın adamı mı? Keşke. O zaman herkes rahatlardı.",
                },
                [StageAfterWar] = new[]
                {
                    "Hekim her gün geliyor. Getirdiğini önce cariyem içiyor.",
                    "Gülbahar'ın oğulları sağ döndü. Ona kimse bir şey demiyor.",
                    "Siz de mi bana öyle bakıyorsunuz beyim?",
                },
            },

            ["kahya"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Şerbetçiyi kilere kapattık şehzadem. Ağlıyor, yemin ediyor.",
                    "Dışarıdan biri şehzadem. O gece çalgıcılar da gelmişti.",
                    "Bu işi uzatmayalım şehzadem. Uzadıkça kapıda konuşan çoğalır.",
                    "Kilerin anahtarı değişti. Kopyası yalnız sizde ve bende.",
                },
                [StageWar] = new[]
                {
                    "Karaca'nın ırmağı geçmesi tesadüf değil şehzadem. Bizi yasta yakaladı.",
                    "Ordunun azığını ben saydım, ben mühürledim. İçiniz rahat olsun.",
                },
                [StageAfterWar] = new[]
                {
                    "Çalgıcılardan biri Karaca'nın köyündenmiş. Söylemiştim beyim.",
                    "Şerbetçiyi salıverelim mi? Halk merak ediyor. Ya da etmiyor.",
                },
            },

            ["serbetci"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Hepsine aynı güğümden koydum şehzadem. Aynı güğümden!",
                    "Kadehleri ben dizmedim. Tepsi harem kapısından geldi.",
                    "Tepsiyi Nigâr Hatun'un cariyesi tuttu. Ben yalnız döktüm.",
                    "Otuz yıldır bu sarayda şerbet dökerim. Bir kere elim titremedi.",
                },
                [StageWar] = new[]
                {
                    "Kilerden çıkardılar ama mutfağa sokmuyorlar. Su taşıyorum.",
                },
                [StageAfterWar] = new[]
                {
                    "Kadehinizi ağabeyiniz aldı diyorlar. Ben görmedim beyim. Vallahi görmedim.",
                    "Şimdi her şerbeti üç kişi tadıyor. Bir ben tatmıyorum.",
                },
            },

            ["harem_agasi"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "O gece harem kapısından kim geçti, sormayın şehzadem. Hepsi geçti.",
                    "Gülbahar Hatun'un odasında kandil sabaha kadar yandı.",
                    "Ben bir şey demedim. Kandili söyledim, o kadar.",
                },
                [StageWar] = new[]
                {
                    "Hatunlar birbirinin yemeğini tattırıyor. Kimse aç değil, kimse tok değil.",
                },
                [StageAfterWar] = new[]
                {
                    "Nigâr Hatun'un cariyesi bu sabah ağlıyordu. Neden, bilmem.",
                    "Siz yokken harem sustu beyim. Siz dönünce yine başladı.",
                },
            },

            ["hasan"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Başın sağ olsun, şehzadem. Veliaht mı demeli artık, bilemedim.",
                    "Ambardaki sıçanotu kesesi biraz eksik gibi. Fareler… neyse. Fareler yemiştir.",
                    "O gece buradaydın, Kır'ın yanında. Ben gördüm. Gördüm, değil mi?",
                    "Zehir de yem gibidir şehzadem. Ölçüsünü bilen verir.",
                },
                [StageWar] = new[]
                {
                    "Kır'ı sefere mi alacaksın? Ürkektir. Ama senden ürkmez.",
                },
                [StageAfterWar] = new[]
                {
                    "Askerler at bırakırken konuşuyor. Artık sizi değil, Karaca'yı konuşuyorlar.",
                    "Sıçanotunu ambardan kaldırdım beyim. Kimse sormadı ama kaldırdım.",
                },
            },

            ["alp_aga"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Rahmetli askerin içinde büyüdü. Askerin içinde ölmeliydi; sofrada değil.",
                    "Şehzadem… veliaht şehzadem. Dilim alışmadı. Alışır mı, göreceğiz.",
                    "O gece sofradan erken kalktınız. Ahıra, dediler. Ahırda şahit olmaz.",
                    "Ahırcı şehzade veliaht oldu. Zehir kimin işine yaradıysa…",
                },
                [StageWar] = new[]
                {
                    "Otağda harita var şehzadem, kadeh yok. Burada herkes ne içtiğini bilir.",
                    "Babanız da ilk savaşından önce susardı. Siz de susuyorsunuz. İyi.",
                },
                [StageAfterWar] = new[]
                {
                    "Meydanda öne çıktınız beyim. Bunu askere ben anlatacağım.",
                    "Hâlâ konuşanlar var. Ben artık konuşmuyorum. Bu kadarını söyleyeyim.",
                },
            },

            ["turgut"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Kim yaptıysa yaptı şehzadem. Ölen öldü. Karaca sınırda bekliyor.",
                    "Bana sorarsanız Karaca'nın parmağı var. Ama bana kimse sormuyor.",
                    "Rahmetli bizi sevmezdi. Akıncıya 'çapulcu' derdi.",
                },
                [StageWar] = new[]
                {
                    "Karaca ırmağı yas gecesi geçti. Bunu ona biri haber verdi.",
                    "Siz zehri konuşun, ben atları hazırlayayım.",
                },
                [StageAfterWar] = new[]
                {
                    "Karacalı esir 'beyimiz zehirle iş görmez' dedi. Esir ne der ki?",
                    "Askerin dili döndü beyim. Artık 'bizim bey' diyorlar.",
                    "Kimin işine yaradığını herkes sayıyor. Ben saymıyorum.",
                },
            },

            ["asker"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Yeni veliaht ahırdan gelmiş derler. Atı iyi bilir bari.",
                    "Veliahdı şerbetle götürdüler. Kılıçla götüremezlerdi.",
                    "Sus. Şehzade geçiyor.",
                },
                [StageWar] = new[]
                {
                    "Şehzadenin kadehini Lala tadıyormuş. Bizimkini kim tadıyor?",
                    "Karşı yakadan bağırıyorlar: kardeş katili şehzade, diye.",
                    // Ordugâh (WarCouncil kamp girişi) — ateş başı fısıltısı (2-5), yaşlı sipahi (6-8)
                    "Yaşlı bey bu yaşta sefere çıkılmaz derdi. Oğlunu gömdü, kalktı geldi. Attan inerken öksürüyordu.",
                    "Küçüğü veliaht yaptı. Büyüğü toprağa gireli daha bir ay olmadı.",
                    "Veliahtlık ziyafetinde şerbet içmiş. Gece yarısı karnını tutup kalkmış, sabahı görmemiş.",
                    "Hekim 'yemekten dokundu' demiş. Yüksek sesle. Alçak sesle ne dediyse—",
                    "Babanız nasıl, şehzadem? Bütün gece öksürdü diyorlar.",
                    "Bu akşam, atının üstünde. Dizgini eskiden tek eliyle tutardı; bugün iki eliyle tuttu. Yarın ön safa çıkmasın, şehzadem.",
                    "O gece kapıda nöbetteydim şehzadem. Tepsiyi taşıyanı gördüm, yüzünü görmedim. Görmedim de diyeyim.",
                    // (9) şafak fısıltısı: babanın ön safa çıkması
                    "Yaşlı bey ön safta duracakmış. Hekim yalvarmış, dinlememiş.",
                },
                [StageAfterWar] = new[]
                {
                    "Yeni bey ön safta at sürdü. Gördüm. Zehirci ön safa çıkmaz.",
                    "Ben hâlâ derim ki… neyse. Demem.",
                },
            },

            ["cariye"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Gülbahar Hatun'un odasından o gece acı bir koku geliyordu.",
                    "Nigâr Hatun tepsiyi kendi cariyesine verdi. Gördüm. Ya da gördüm sandım.",
                    "Veliaht beyin kadehini almış diyorlar. Ben görmedim, Fatma görmüş.",
                },
                [StageWar] = new[]
                {
                    "Bey sefere çıkarken suyunu kendi doldurdu. Kimseye bırakmadı.",
                },
                [StageAfterWar] = new[]
                {
                    "Artık herkes kendi ibriğini taşıyor. Harem ibrikçi çarşısına döndü.",
                    "Hekim efendi Nigâr Hatun'a her gün gidiyor. Gülbahar Hatun'a hiç gitmiyor.",
                },
            },

            ["hekim"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Dudakları morarmıştı şehzadem. Karnı taş gibiydi. Gerisini söyleyemem.",
                    "Sıçanotu da olur, mantar da, bozuk et de. Ben hekimim, kadı değilim.",
                    "Bu sarayda bir şey yazarsam okuyan çok olur. Yazmadım.",
                },
                [StageWar] = new[]
                {
                    "Sefere hekim gerek şehzadem. Ama ilaçlarımı da önce biri tatsın.",
                    // Ordugâh (WarCouncil kamp girişi): "yüksek sesle" söylediği
                    "Herkesin duyacağı yerde 'yemekten dokundu' dedim şehzadem. Herkesin duyması gereken oydu.",
                    // (2) babanın göğsü
                    "Babanızın göğsü hırıltılı. 'Ata binmeyin' dedim; dinlemedi. Siz söyleyin, belki sizi dinler.",
                },
                [StageAfterWar] = new[]
                {
                    "Yaralılara baktım. Zehirden ölmek mi kötü, kılıçtan mı, bilmem.",
                    "Nigâr Hatun'un doğumu yakın. Her şeyi kendi elimle hazırlıyorum.",
                },
            },

            ["baba"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Kim yaptıysa yaptı. Sen içtiğine bak.",
                    "Arayan bulur, oğul. Bulduğunu cezalandırmak zorunda kalır.",
                    "Ambarın kapısını kapattırdın mı?",
                    "İki oğul gömdüm. Üçüncüsünü kendi elimle kuşattım.",
                },
                [StageWar] = new[]
                {
                    "Karaca benim zamanımda ırmağın öbür yakasında beklerdi.",
                    "Sen söyle.",
                    "Ağabeyin olsa taşları şimdiden dizmişti.",
                },
                // Baba meydanda ölür (2026-12-05): bu satırlar yalnızca kâbusta / hatırada duyulur.
                [StageAfterWar] = new[]
                {
                    "Döndün mü? …Hangin döndü?",
                    "Ağır mı?",
                    "Kimin yaptığını sorma bana. Ben de sormadım.",
                },
            },

            ["ic_ses"] = new Dictionary<string, string[]>
            {
                [StageEarly] = new[]
                {
                    "Kadehimi aldı. Her zaman alırdı.",
                    "Nefesim genişledi. Sonra bunu fark ettim.",
                    "Ahırdaydım. Hasan gördü. Gördü mü?",
                    "Bir gece onun yokluğunu düşlemiştim. Kimse bilmiyor. Ben biliyorum.",
                    "Ben yapmadım. Bunu bilmek neden yetmiyor?",
                },
                [StageWar] = new[]
                {
                    "Herkes ne içtiğime bakıyor. Ben de bakıyorum.",
                    "Karaca olsa iyi olurdu. Bunu düşündüğüm için utandım.",
                    // Ordugâh (WarCouncil kamp girişi): kahramanın tek hatırladığı söz
                    "“Seninki daha soğuk. Ver bakalım.” Kadehimi aldı. Her zaman alırdı.",
                },
                [StageAfterWar] = new[]
                {
                    "Meydanda kimse zehri sormadı. Orada ölüm açıktı.",
                    "Kimin için koymuşlardı? Benim için mi?",
                    "Bilmiyorum. Ömrüm boyunca da bilmeyeceğim.",
                },
            },

            // Kamp: isimsiz asker sesleri. Otağ (harp meclisi) için 3, savaş sonrası ateş başı için 5 satır.
            ["kamp"] = new Dictionary<string, string[]>
            {
                [StageWar] = new[]
                {
                    "Otağa su getiren çocuğa bak. Önce kendisi içiyor.",
                    "Karaca yas gecesi geçti ırmağı. Haberi biri vermiş.",
                    "Şehzade haritaya bakıyor, kadehine bakmıyor. Bakması lazım.",
                    // Ordugâh (WarCouncil kamp girişi): otağ kapısı (3), akıncı ateşi, arkadan (4)
                    "Haremde kimi Gülbahar Hatun der, kimi Nigâr Hatun. Ordugâhta da kimi—",
                    "Kimin işine yaradı, ona bakmalı. Bak bakalım kim veliaht oldu.",
                },
                [StageAfterWar] = new[]
                {
                    "Yeni bey ön safa çıktı. Zehirci ön safa çıkmaz.",
                    "Karacalı esir yemin etti, 'biz zehir bilmeyiz' diye. Esirin yemini olur mu?",
                    "Gülbahar Hatun'un oğulları da iyi dövüştü. Anneleri duysun.",
                    "Kimin yaptığını meydan söylemez. Meydan yalnız kimin kaldığını söyler.",
                    "Bu gece ateş başında kimse şerbet istemedi. Su yeter.",
                },
            },

            // Ordugâh aşçısı (WarCouncil kamp girişi; kazanın başında)
            ["asci"] = new Dictionary<string, string[]>
            {
                [StageWar] = new[]
                {
                    "Kazanı ben kaynatırım, kepçeyi ben tutarım. Beyin tasına başka el değmez.",
                    "Ziyafetin tepsisi haremin mutfağından gelmiş şehzadem. Benim kazanımdan değil.",
                    "Tepsiyi Nigâr Hatun'un cariyesi tuttu derler. Derler işte. Ben kazanın başındaydım.",
                },
            },

            // Saka çocuğu (otağa su taşıyan; suyu önce kendisi içer)
            ["saka"] = new Dictionary<string, string[]>
            {
                [StageWar] = new[]
                {
                    "Lala Ağa öyle buyurdu şehzadem. Ben içerim, bir şey olmazsa siz içersiniz.",
                    "Korkarım şehzadem. Ama bu su, şerbet değil.",
                },
            },

            // Seyis (şafakta beyin atı Kır'ı tutar)
            ["seyis"] = new Dictionary<string, string[]>
            {
                [StageWar] = new[]
                {
                    "Kır hazır, şehzadem. Bu sabah kimseyi yanına yaklaştırmadı; sizi bekledi.",
                },
            },
        };

        // speakerId -> varsayılan şüphe (ch3_early)
        static readonly Dictionary<string, string> SuspicionTable = new Dictionary<string, string>
        {
            ["lala"] = "kimse",
            ["anne"] = "nigar",
            ["kardes"] = "kimse",
            ["uvey_kardes"] = "sen",
            ["gulbahar"] = "nigar",
            ["nigar"] = "gulbahar",
            ["kahya"] = "karaca",
            ["serbetci"] = "nigar",
            ["harem_agasi"] = "gulbahar",
            ["hasan"] = "kimse",
            ["alp_aga"] = "sen",
            ["turgut"] = "karaca",
            ["asker"] = "sen",
            ["cariye"] = "gulbahar",
            ["hekim"] = "kimse",
            ["baba"] = "kimse",
            ["ic_ses"] = "sen",
            ["kamp"] = "karaca",
            ["asci"] = "nigar",
            ["saka"] = "kimse",
            ["seyis"] = "kimse",
        };

        // Aşamaya göre kayan şüpheler (yalnızca değişenler).
        static readonly Dictionary<string, Dictionary<string, string>> SuspicionShift =
            new Dictionary<string, Dictionary<string, string>>
        {
            ["kardes"] = new Dictionary<string, string> { [StageAfterWar] = "sen" },
            ["alp_aga"] = new Dictionary<string, string> { [StageAfterWar] = "kimse" },
            ["asker"] = new Dictionary<string, string> { [StageWar] = "sen", [StageAfterWar] = "karaca" },
            ["cariye"] = new Dictionary<string, string> { [StageAfterWar] = "nigar" },
            ["kamp"] = new Dictionary<string, string> { [StageWar] = "karaca", [StageAfterWar] = "kimse" },
        };

        // Kahraman bir şey sorduğunda alınan kaçamak cevap (konuşma başına en fazla bir iki soru).
        static readonly Dictionary<string, string> DeflectionTable = new Dictionary<string, string>
        {
            ["lala"] = "Sordun, ben de duymadım say şehzadem.",
            ["anne"] = "Çayın soğuyor oğlum.",
            ["kardes"] = "Bilmiyorum ağabey. Bilmek de istemiyorum.",
            ["uvey_kardes"] = "Bunu bize mi soruyorsun? Asıl biz sana soralım.",
            ["gulbahar"] = "Bana soracağına aynaya sor şehzadem.",
            ["nigar"] = "Başım dönüyor şehzadem. Sonra konuşalım.",
            ["kahya"] = "Bakarız şehzadem. Divan bekliyor.",
            ["serbetci"] = "Ben yalnız döktüm şehzadem. Yalnız döktüm.",
            ["harem_agasi"] = "Harem kapısı konuşmaz şehzadem. Ben de kapıyım.",
            ["hasan"] = "Kır'ın nalı gevşemiş, ona bir bakalım mı?",
            ["alp_aga"] = "Bunu bir askere sormazlar şehzadem.",
            ["turgut"] = "Ben atı bilirim şehzadem, kadehi bilmem.",
            ["asker"] = "Bir şey bilmeyiz şehzadem. Bilmeyiz.",
            ["cariye"] = "Duyduğumu söyledim, gördüğümü değil.",
            ["hekim"] = "Ölü konuşmaz şehzadem. Ben de onun hekimiydim.",
            ["baba"] = "Sen içtiğine bak.",
            ["ic_ses"] = "Sorsam ne olacak?",
            ["kamp"] = "Sus. Şehzade geliyor.",

            ["asci"] = "Kazan taşıyor şehzadem, kusura bakmayın.",
            ["saka"] = "Ben su taşırım şehzadem. Başka bir şey bilmem.",
            ["seyis"] = "Ben atı bilirim şehzadem.",
        };

        /// <summary>Konuşanın o aşamadaki bütün satırları. Yoksa boş dizi (null dönmez).</summary>
        public static string[] Lines(string speakerId, string stage)
        {
            if (speakerId == null || stage == null) return Empty;
            Dictionary<string, string[]> byStage;
            if (!LinesTable.TryGetValue(speakerId, out byStage)) return Empty;
            string[] lines;
            return byStage.TryGetValue(stage, out lines) ? lines : Empty;
        }

        /// <summary>Konuşanın o aşamadaki satırlarından rastgele biri. Yoksa boş metin.</summary>
        public static string Random(string speakerId, string stage)
        {
            string[] lines = Lines(speakerId, stage);
            if (lines.Length == 0) return string.Empty;
            lock (Rng) return lines[Rng.Next(lines.Length)];
        }

        /// <summary>Konuşanın varsayılan şüphesi: "gulbahar" | "nigar" | "sen" | "kimse" | "karaca".</summary>
        public static string Suspicion(string speakerId)
        {
            string s;
            return speakerId != null && SuspicionTable.TryGetValue(speakerId, out s) ? s : "kimse";
        }

        /// <summary>Aşamaya göre şüphe (savaştan sonra bazıları değişir).</summary>
        public static string Suspicion(string speakerId, string stage)
        {
            Dictionary<string, string> byStage;
            string s;
            if (speakerId != null && stage != null &&
                SuspicionShift.TryGetValue(speakerId, out byStage) &&
                byStage.TryGetValue(stage, out s))
                return s;
            return Suspicion(speakerId);
        }

        /// <summary>Kahraman soru sorduğunda verilen kaçamak cevap.</summary>
        public static string Deflect(string speakerId)
        {
            string s;
            return speakerId != null && DeflectionTable.TryGetValue(speakerId, out s) ? s : "Bilmem şehzadem.";
        }

        /// <summary>Tanımlı bütün konuşan kimlikleri.</summary>
        public static IEnumerable<string> Speakers
        {
            get { return LinesTable.Keys; }
        }
    }
}
