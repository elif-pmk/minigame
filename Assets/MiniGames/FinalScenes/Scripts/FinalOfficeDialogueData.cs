using UnityEngine;

namespace MiniGames.FinalScenes
{
    public enum ToastKind
    {
        Corporate = 0,
        CorporateUrgent = 1,
        PersonalMessage = 2,
        MissedCall = 3
    }

    public struct NotificationToast
    {
        public ToastKind Kind;
        public string Sender;
        public string Body;
    }

    public struct CorporateQuestion
    {
        public string AppName;
        public string Sender;
        public string Badge;
        public string Prompt;
        public string[] Options;
        /// <summary>Oyuncu bu soruyu işaretledikten hemen sonra ekrana düşen iş + ailevi/kişisel bildirimler.</summary>
        public NotificationToast[] AfterAnswerToasts;
    }

    public struct ManagerLine
    {
        public string Text;
        public float Duration;
        public bool DarkenVignette;
    }

    /// <summary>
    /// Final sahnesi ("600 yıl sonra...") için tüm diyaloglar, plaza/angarya soruları,
    /// sorulardan sonra ekrana yağan ailevi/kişisel sıkıntılar + kurumsal bildirimler,
    /// oyundaki kahramanın kişiliğine göre masa eşyası düşünceleri ve gayipten gelen final sorusu.
    /// </summary>
    public static class FinalOfficeDialogueData
    {
        public const string TimeJumpTitle = "600 yıl sonra…";
        public const string TimeJumpSubtitle = "";

        public const string SpeakerManager = "<color=#8CC4FF><b>Müdür</b></color>\n";
        public const string SpeakerThought = "<color=#C7D2E6><i>İç Ses</i></color>\n";

        public static readonly ManagerLine[] ManagerLines = new ManagerLine[]
        {
            new ManagerLine
            {
                Text = "“Günaydın… ya da iyi akşamlar mı demeliyim, saate bakmadım bile. Harika görünüyorsun.”",
                Duration = 4.2f,
                DarkenVignette = false
            },
            new ManagerLine
            {
                Text = "“Çok vaktini almayacağım, ufak bir aksiyonumuz var. Üst yönetim üçüncü çeyrek verimlilik raporunu sabahki sync’te öne çekti.”",
                Duration = 5.0f,
                DarkenVignette = false
            },
            new ManagerLine
            {
                Text = "“Geçen dönemin 47 sayfalık ham tablosunu yeni kurumsal şablona geçirip, yönetici özetini revize edip, bir de sunum deck’ine aktarman lazım.”",
                Duration = 5.4f,
                DarkenVignette = false
            },
            new ManagerLine
            {
                Text = "“Biliyorum teknik olarak senin scope’unda değil ama ekipte bu işi senin kadar sahiplenecek kimse yok. Senden beklentimiz büyük…”",
                Duration = 5.0f,
                DarkenVignette = true
            },
            new ManagerLine
            {
                Text = "“EOD’ye kadar drive’a atarsan süper olur. Hadi kolay gelsin, güveniyorum sana!”",
                Duration = 4.2f,
                DarkenVignette = true
            }
        };

        public static readonly CorporateQuestion[] CorporateQuestions = new CorporateQuestion[]
        {
            new CorporateQuestion
            {
                AppName = "İnsan Kaynakları Portalı",
                Sender = "İK — Zorunlu Haftalık Anket",
                Badge = "ZORUNLU",
                Prompt = "Dosyalara erişmeden önce haftalık ‘Çalışan Mutluluğu ve Bağlılığı’ anketini doldurmalısınız.\n\nŞirket kültürümüzü tek bir ifadeyle nasıl tanımlarsınız?",
                Options = new string[]
                {
                    "Dinamik ve çevik",
                    "Aile gibiyiz",
                    "Çözüm odaklı",
                    "Sinerjik ve vizyoner"
                },
                AfterAnswerToasts = new NotificationToast[]
                {
                    new NotificationToast
                    {
                        Kind = ToastKind.PersonalMessage,
                        Sender = "Sevgilim • Mesaj",
                        Body = "Bu akşam sinemaya gidelim demiştin, 19:45 seansı yaklaşıyor. Çıkabileceksin değil mi?"
                    }
                }
            },
            new CorporateQuestion
            {
                AppName = "PlazaChat — Acil Mesaj",
                Sender = "Müdür (Çevrimiçi)",
                Badge = "ACİL",
                Prompt = "Selam, o 47 sayfalık rapordaki 3. sütunun rengini ‘kurumsal lacivert’ yerine ‘güven veren gece mavisi’ yapar mısın? Paydaşlar aksiyon bekliyor.",
                Options = new string[]
                {
                    "Hemen hallediyorum",
                    "Tabii, önceliğime aldım",
                    "Şu an üzerindeyim",
                    "Gün sonuna hazır"
                },
                AfterAnswerToasts = new NotificationToast[]
                {
                    new NotificationToast
                    {
                        Kind = ToastKind.PersonalMessage,
                        Sender = "Annem • Mesaj",
                        Body = "Yavrum başım yine çok ağrıyor. Eve gelirken eczaneden ilacımı almayı unutma lütfen."
                    },
                    new NotificationToast
                    {
                        Kind = ToastKind.Corporate,
                        Sender = "Müdür • PlazaChat",
                        Body = "2 dakikalık quick call müsait misin?"
                    }
                }
            },
            new CorporateQuestion
            {
                AppName = "Kurumsal Takvim",
                Sender = "Üst Yönetim Asistanlığı",
                Badge = "19:30",
                Prompt = "Yeni Zorunlu Davet: ‘Toplantıların Verimliliğini Değerlendirme Ön Toplantısı’ (Bugün 19:30 — Mesai dışı).\n\nKatılım durumunuzu onaylayın.",
                Options = new string[]
                {
                    "Katılıyorum",
                    "Memnuniyetle",
                    "Ajandama aldım",
                    "Kesinlikle oradayım"
                },
                AfterAnswerToasts = new NotificationToast[]
                {
                    new NotificationToast
                    {
                        Kind = ToastKind.PersonalMessage,
                        Sender = "Kardeşim • Mesaj",
                        Body = "Abi okuldan çıkış zili çaldı, kapının önündeyim. Beni almaya gelmiyor musun?"
                    },
                    new NotificationToast
                    {
                        Kind = ToastKind.PersonalMessage,
                        Sender = "Sevgilim • Mesaj",
                        Body = "Mesajlarıma niye bakmıyorsun? Sinema salonunun önündeyim, film başlamak üzere…"
                    }
                }
            },
            new CorporateQuestion
            {
                AppName = "Operasyon & Evrak Takip",
                Sender = "Finans Otomasyon",
                Badge = "GECİKTİ",
                Prompt = "Geçen ayın gider fişlerinin kopyasının yedeğini PDF’ten Excel’e, Excel’den tekrar PDF’e çevirip ıslak imzalı olarak tarattın mı?",
                Options = new string[]
                {
                    "Hemen yapıyorum",
                    "Tekrar taratıyorum",
                    "Aksiyona aldım",
                    "Kontrol edip dönüyorum"
                },
                AfterAnswerToasts = new NotificationToast[]
                {
                    new NotificationToast
                    {
                        Kind = ToastKind.MissedCall,
                        Sender = "Cevapsız Arama — Annem (2)",
                        Body = "Eczane kapanmadan yetişebilecek misin yavrum? Ağrım hiç geçmedi…"
                    },
                    new NotificationToast
                    {
                        Kind = ToastKind.PersonalMessage,
                        Sender = "Kardeşim • Mesaj",
                        Body = "Yağmur başladı abi, okulun önünde ıslanıyorum. Neredesin?"
                    },
                    new NotificationToast
                    {
                        Kind = ToastKind.CorporateUrgent,
                        Sender = "KPI & Yönetim Kurulu CC",
                        Body = "Rapor_SON_FINAL_v4.xlsx hâlâ yüklenmedi. Direktörü CC’ye eklemeyi unutma."
                    }
                }
            },
            new CorporateQuestion
            {
                AppName = "PlazaChat — Grup Kanalı (#acil-revize)",
                Sender = "Müdür + 14 kişi sizi etiketledi",
                Badge = "99+",
                Prompt = "Bu rapor biter bitmez gelecek yılın yol haritasının ön taslağının yönetici özetini de tek slayta sığdırabilir misin? Hafta sonu müsait misin?",
                Options = new string[]
                {
                    "Tabii, hallederim",
                    "Ekip için hazırım",
                    "Planıma ekledim",
                    "Sorun değil, bende"
                },
                AfterAnswerToasts = new NotificationToast[]
                {
                    new NotificationToast
                    {
                        Kind = ToastKind.PersonalMessage,
                        Sender = "Babam • Mesaj",
                        Body = "Yine mi iş yerindesin? Akşam yemeğinde konuşacağız, seni bekliyoruz."
                    },
                    new NotificationToast
                    {
                        Kind = ToastKind.PersonalMessage,
                        Sender = "Sevgilim • Mesaj",
                        Body = "Biletleri iptal ettim. Bu akşam da yalnız dönüyorum."
                    }
                }
            }
        };

        /// <summary>Son sorudan hemen sonra kırılma anında üst üste yağan final bildirimleri.</summary>
        public static readonly NotificationToast[] FinalOverloadToasts = new NotificationToast[]
        {
            new NotificationToast
            {
                Kind = ToastKind.PersonalMessage,
                Sender = "Kardeşim • Mesaj",
                Body = "Tamam abi, arkadaşın annesi bıraktı beni. Gelmene gerek kalmadı."
            },
            new NotificationToast
            {
                Kind = ToastKind.MissedCall,
                Sender = "Annem • Mesaj",
                Body = "Merak etme oğlum, komşudan rica ettim eczaneye gitti. Sen işini aksatma…"
            },
            new NotificationToast
            {
                Kind = ToastKind.CorporateUrgent,
                Sender = "Müdür • PlazaChat",
                Body = "Harikasın! Ekipte bu işi senden başka sahiplenen yok. Yarın 08:30 sync!"
            }
        };

        public const string VoidQuestion = "Şu an ne yapıyorsun?";

        public static readonly string[] VoidOptions = new string[]
        {
            "Oyun oynuyorum",
            "Emin değilim",
            "Çalışıyorum",
            "Çalışmaya çalışıyorum"
        };

        public const string VoidPunchline = "Peki bunu neden yapıyorsun?";

        // ------------------------------------------------------------------
        // Oyundaki kahramanın kişiliğine göre masa eşyası iç sesleri
        // (Hayvan sevgisi, şair/Sükuti ruhu, gizli müzik, anne şefkati, kardeş bağı)
        // ------------------------------------------------------------------

        public static string GetSealThought()
        {
            int animalsLoved = PlayerPrefs.GetInt("stable_animals_loved", 0);
            int comfortedHorse = PlayerPrefs.GetInt("stable_comforted_dying_horse", 0);

            if (comfortedHorse > 0)
            {
                return "Masadaki tek canlı şey bu küçük fok biblosu… Nedense içimde çok eski bir ahırın kokusu, bir atın sıcak nefesi yankılanıyor.";
            }
            if (animalsLoved > 0)
            {
                return "Bu gri masada bana gülümseyen tek şey bu küçük fok… Bir zamanlar en çok hayvanlarla ilgilenirken mutlu olurdum sanki.";
            }
            return "Bütün bu gri masada bana gülümseyen tek şey bu küçük fok biblosu. Neden bilmem, ona bakınca biraz nefes alabiliyorum.";
        }

        public static string GetWoodenHorseThought()
        {
            return "Küçük tahta bir at. Çocukluğumdan beri her taşındığımda koliden ilk bunu çıkarırım… Kır bir tayı hatırlatıyor nedense.";
        }

        public static string GetNotebookThought()
        {
            return "Şirket not defteri diye aldım ama arka sayfaları hep yarım kalmış şiir dizeleriyle dolu. Altına hep aynı takma adı yazıyorum: Sükuti.";
        }

        public static string GetPhotoThought()
        {
            return "Geçen yaz şehir dışındaki çiftlikte çektiğim fotoğraf… Atlar, köpekler, yeşil çayır. O gün telefonumu hiç açmamıştım.";
        }

        public static string GetHeadphonesThought()
        {
            return "Açık ofisin uğultusunu kesmek için takıyorum. Bazen sakin bir enstrümantal açıyorum, bazen hiçbir şey çalmıyor… sadece sessizlik.";
        }

        public static string GetPinboardThought()
        {
            return "Panoda kardeşimin çizdiği resim, bu akşamın sinema bileti notu ve annemin ilaç listesi… Hepsi tam gözümün önünde ama hâlâ yerimden kalkamadım.";
        }

        public static string GetCoffeeThought()
        {
            int sageDone = PlayerPrefs.GetInt("sage_tea_done", 0);
            if (sageDone > 0)
            {
                return "Karton bardaktaki kahve buz gibi olmuş. Yanındaki küçük adaçayı saksısına bakınca aklıma anneme demlediğim sıcak çay geldi…";
            }
            return "Karton bardaktaki kahve buz gibi olmuş. Yanındaki küçük adaçayı saksısına bile iki gündür su vermedim.";
        }

        public static string GetWindowThought()
        {
            return "Karşıdaki bütün camların arkasında aynı floresan ışığı, aynı ekranlar… Kimse dışarı bakmıyor.";
        }

        public static string GetClockThought()
        {
            return "Saat 18:47. Mesai çoktan bitmiş, kardeşim okuldan çıkalı olmuş ama kimsenin kalkmaya niyeti yok.";
        }
    }
}
