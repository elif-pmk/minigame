namespace MiniGames.PickpocketAndPlague
{
    public struct VerdictOption
    {
        public string Title;
        public string Subtitle;
        public int SupportPercent;
        public int OpposePercent;
        public string SupporterVoice;
        public string OpposerVoice;
    }

    public struct PlagueConsultOption
    {
        public string Label;
        public string Hint;
        public string OutcomeText;
        public int InfectionDelta; // Negatif = salgını azaltır
        public int SupportDelta;   // Pozitif = halk desteğini artırır
    }

    public struct PlagueConsultIssue
    {
        public string DoctorName;
        public string Title;
        public string Body;
        public PlagueConsultOption OptionA;
        public PlagueConsultOption OptionB;
    }

    public static class PickpocketPlagueData
    {
        public static VerdictOption[] CreateVerdicts()
        {
            return new VerdictOption[]
            {
                new VerdictOption
                {
                    Title = "Sert Ceza — Zindana At",
                    Subtitle = "Düzen yanlıları alkışlar, yoksullar tepki gösterir.",
                    SupportPercent = 58,
                    OpposePercent = 42,
                    SupporterVoice = "Tüccar: \"Helal olsun! Hırsıza göz açtırmayan güçlü bir yönetici!\"",
                    OpposerVoice = "Yoksul Vatandaş: \"Açlıktan çaldılar... Saray hiç merhamet bilmiyor!\""
                },
                new VerdictOption
                {
                    Title = "Adil Tazmin — Çarşıda Kamu Hizmeti",
                    Subtitle = "Keseyi iade ettirip zararını çalışarak ödetirsin.",
                    SupportPercent = 54,
                    OpposePercent = 46,
                    SupporterVoice = "Esnaf: \"Hakkı yerini buldu, kimsenin kanı dökülmeden ders verildi.\"",
                    OpposerVoice = "Kalabalıktan Bir Ses: \"Bu ceza ne hırsızı korkutur ne mağduru tatmin eder!\""
                },
                new VerdictOption
                {
                    Title = "Merhamet — Uyarıp İş Ver",
                    Subtitle = "Yoksul halk sevinir, esnaf güvenlikten endişelenir.",
                    SupportPercent = 52,
                    OpposePercent = 48,
                    SupporterVoice = "Yaşlı Kadın: \"Gönlü genişmiş! Kimliğini saklayıp halimizi gördü, affetti.\"",
                    OpposerVoice = "Kumaşçı: \"Hırsızı salarsan yarın hepimizin dükkânını soyarlar!\""
                }
            };
        }

        public static PlagueConsultIssue[] CreatePlagueConsultations()
        {
            return new PlagueConsultIssue[]
            {
                new PlagueConsultIssue
                {
                    DoctorName = "Hekimbaşı",
                    Title = "KARANTİNA TEDBİRİ",
                    Body = "Veba liman mahallesinden çarşıya sıçramak üzere! Hastalığın yayılmasını kesmek için acil karantina emri gerekiyor.",
                    OptionA = new PlagueConsultOption
                    {
                        Label = "Sıkı Mahalle Karantinası Uygula",
                        Hint = "Salgın ↓↓  •  Halk Sabrı ↓",
                        OutcomeText = "Giriş çıkışlar kapatıldı; yayılım hızla yavaşladı ama mahallede gerginlik arttı.",
                        InfectionDelta = -22,
                        SupportDelta = -6
                    },
                    OptionB = new PlagueConsultOption
                    {
                        Label = "Sadece Hasta Haneleri İzole Et",
                        Hint = "Salgın ↓  •  Halk Güveni ↑",
                        OutcomeText = "Çarşı açık kaldı, halk sakinleşti fakat bulaşma riski tamamen durmadı.",
                        InfectionDelta = -10,
                        SupportDelta = 8
                    }
                },
                new PlagueConsultIssue
                {
                    DoctorName = "Eczacıbaşı",
                    Title = "İLAÇ VE ŞİFA SEFERBERLİĞİ",
                    Body = "Saray ecza mahzenindeki şifalı otlar ve merhemler sınırlı. Halka dağıtım emri nasıl verilsin?",
                    OptionA = new PlagueConsultOption
                    {
                        Label = "Tüm Saray Ecza Deposunu Halka Aç",
                        Hint = "Salgın ↓↓  •  Halk Desteği ↑↑",
                        OutcomeText = "Saraydaki tüm ilaçlar halka açıldı; hastalar hızla iyileşmeye başladı.",
                        InfectionDelta = -20,
                        SupportDelta = 14
                    },
                    OptionB = new PlagueConsultOption
                    {
                        Label = "İlaçları Önce Görevli ve Askerlere Ayır",
                        Hint = "Salgın ↓  •  Halk Desteği ↓",
                        OutcomeText = "Saray ve düzen korundu ama mahallelerde ilaç kıtlığı tepki çekti.",
                        InfectionDelta = -10,
                        SupportDelta = -10
                    }
                },
                new PlagueConsultIssue
                {
                    DoctorName = "Karantina Tabibi",
                    Title = "YİYECEK VE AŞ DAĞITIMI",
                    Body = "Karantina yüzünden çalışamayan aileler açlık tehlikesiyle karşı karşıya. Erzak dağıtımını emretmeliyiz.",
                    OptionA = new PlagueConsultOption
                    {
                        Label = "Meydanlarda Ücretsiz Yiyecek & İlaç Dağıt",
                        Hint = "Salgın ↓  •  Halk Desteği ↑↑",
                        OutcomeText = "Halkın temel ihtiyacı karşılandı; evlerinden çıkmak zorunda kalmadılar.",
                        InfectionDelta = -14,
                        SupportDelta = 12
                    },
                    OptionB = new PlagueConsultOption
                    {
                        Label = "Sadece Kayıtlı Hanelere Kısıtlı Erzak Ver",
                        Hint = "Salgın ↓  •  Halk Desteği ↓",
                        OutcomeText = "Dağıtım düzenli ilerledi ama dışarıda kalan aileler öfkelendi.",
                        InfectionDelta = -8,
                        SupportDelta = -8
                    }
                }
            };
        }
    }
}
