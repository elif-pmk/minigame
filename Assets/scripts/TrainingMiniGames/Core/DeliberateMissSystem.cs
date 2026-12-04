using System;
using UnityEngine;

namespace TrainingMiniGames.Core
{
    public enum SabotageType
    {
        None,
        PerfectDenied,
        ForcedDeliberateMiss
    }

    public struct DeliberateMissDecision
    {
        public SabotageType SabotageType;
        public int RawScore;
        public int FinalScore;
        public string NarrativeReason;

        public bool DidIntervene => SabotageType != SabotageType.None;
    }

    [Serializable]
    public class DeliberateMissConfig
    {
        [Tooltip("Kasıtlı ıskalama mekaniğini aktif eder. Aktifken en yüksek puan asla alınamaz.")]
        public bool enforceDeliberateMiss = true;

        [Tooltip("Tek atış/darbede alınabilecek en yüksek puanı (Mükemmel / Tam İsabet) her zaman engeller.")]
        public bool blockSingleAttemptMaxScore = true;

        [Tooltip("Her turda garanti edilecek minimum kasıtlı ıskalama (0 puan) sayısı.")]
        [Min(1)]
        public int guaranteedDeliberateMissesPerRound = 1;

        [Tooltip("Oyuncu art arda yüksek puan aldığında erken kasıtlı ıskalama tetikleme eşiği (0-1 arası skor oranı).")]
        [Range(0.4f, 0.9f)]
        public float highScoreInterventionRatio = 0.65f;

        [Tooltip("Oyuncunun teorik maksimum puanın en fazla yüzde kaçına ulaşabileceğini sınırlar (asla 1.0 olamaz).")]
        [Range(0.5f, 0.85f)]
        public float maxReachableScoreRatio = 0.78f;

        [Tooltip("Kasıtlı ıskalama / sapma gerçekleştiğinde ekranda anlatısal açıklama gösterir.")]
        public bool showNarrativeFeedback = true;
    }

    /// <summary>
    /// En yüksek puanın (ne tek atışta ne toplamda) asla alınamamasını matematiksel olarak garanti eden
    /// kasıtlı ıskalama (deliberate miss) karar sistemi.
    /// </summary>
    public class DeliberateMissEvaluator
    {
        private static readonly string[] ArcheryPerfectDeniedReasons =
        {
            "Bileğin son anda hafifçe titredi — ok merkezden kaydı.",
            "Ani bir rüzgâr esintisi oku altın halkadan uzaklaştırdı.",
            "Kiriş parmağından milimetrik kaydı, tam isabet kaçtı.",
            "Nefesini yanlış anda verdin; ok merkezin hemen dışına saplandı."
        };

        private static readonly string[] ArcheryForcedMissReasons =
        {
            "Son anda nişanı kasıtlı olarak bozdun — ok hedefi sıyırıp geçti!",
            "Gözünü hedeften kaçırdın; ok boşluğa uçtu.",
            "Bilerek erken bıraktın — bu atış tamamen boşa gitti!"
        };

        private static readonly string[] SwordPerfectDeniedReasons =
        {
            "Bileğin tam temas anında gevşedi — darbe mükemmel olmadı.",
            "Kılıcın kabzası avucunda hafifçe döndü, vuruş zayıfladı.",
            "Son salisede tereddüt ettin; darbe kuklanın kenarına çarptı.",
            "Omuz açını tam kilitlemedin — kusursuz vuruş kaçtı."
        };

        private static readonly string[] SwordForcedMissReasons =
        {
            "Kılıcı tam vuracakken kasıtlı olarak geri çektin — ıska!",
            "Bileğini bilerek yana kırdın; darbe havayı yardı!",
            "Son anda hamleni kestin — kuklaya hiç dokunmadın!"
        };

        private int _totalAttempts;
        private int _maxSingleScore;
        private int _attemptsTaken;
        private int _currentTotalScore;
        private int _forcedMissesTriggered;
        private int _naturalOrForcedMissCount;
        private int _highStreak;
        private int _scheduledMissIndex;
        private readonly System.Random _rng = new System.Random();

        public int TheoreticalMaxTotal => _totalAttempts * _maxSingleScore;
        public int AbsoluteScoreCeiling { get; private set; }
        public int ForcedMissesTriggered => _forcedMissesTriggered;
        public int PerfectDenialsTriggered { get; private set; }

        public void ResetRound(int totalAttempts, int maxSingleScore, DeliberateMissConfig config)
        {
            _totalAttempts = Mathf.Max(1, totalAttempts);
            _maxSingleScore = Mathf.Max(2, maxSingleScore);
            _attemptsTaken = 0;
            _currentTotalScore = 0;
            _forcedMissesTriggered = 0;
            _naturalOrForcedMissCount = 0;
            _highStreak = 0;
            PerfectDenialsTriggered = 0;

            float clampedRatio = Mathf.Clamp(config.maxReachableScoreRatio, 0.4f, 0.85f);
            int computedCeiling = Mathf.FloorToInt(TheoreticalMaxTotal * clampedRatio);
            // En yüksek puandan kesinlikle en az bir tam atış kadar düşük olmasını garanti et
            AbsoluteScoreCeiling = Mathf.Min(computedCeiling, TheoreticalMaxTotal - _maxSingleScore);
            AbsoluteScoreCeiling = Mathf.Max(0, AbsoluteScoreCeiling);

            // Tur ortası ile son atış arasında kasıtlı bir ıskalama anı planla
            int minIdx = Mathf.Clamp(_totalAttempts / 2, 1, _totalAttempts - 1);
            _scheduledMissIndex = _rng.Next(minIdx, _totalAttempts);
        }

        /// <summary>
        /// Ham performansı değerlendirir; gerekirse mükemmel vuruşu düşürür veya tam kasıtlı ıskalama uygular.
        /// </summary>
        public DeliberateMissDecision EvaluateAttempt(
            int rawScore,
            int downgradedScoreIfPerfect,
            bool isArchery,
            DeliberateMissConfig config)
        {
            int attemptIndex = _attemptsTaken;
            int remainingAfterThis = Mathf.Max(0, _totalAttempts - 1 - attemptIndex);

            var decision = new DeliberateMissDecision
            {
                SabotageType = SabotageType.None,
                RawScore = rawScore,
                FinalScore = rawScore,
                NarrativeReason = string.Empty
            };

            if (config == null || !config.enforceDeliberateMiss)
            {
                CommitAttempt(decision.FinalScore);
                return decision;
            }

            // Zaten doğal olarak ıskaladıysa müdahaleye gerek yok
            if (rawScore <= 0)
            {
                CommitAttempt(0);
                return decision;
            }

            int requiredMisses = Mathf.Max(1, config.guaranteedDeliberateMissesPerRound);
            int missesStillNeeded = Mathf.Max(0, requiredMisses - _naturalOrForcedMissCount);

            bool mustForceMissNow = false;

            // 1) Kalan atış sayısı gereken garanti ıskalama sayısına eşit/küçükse zorunlu kasıtlı ıskalama
            if (missesStillNeeded > 0 && remainingAfterThis < missesStillNeeded)
            {
                mustForceMissNow = true;
            }
            // 2) Planlanan kasıtlı ıskalama indeksine gelindiyse ve oyuncu yüksek vuruyorsa
            else if (missesStillNeeded > 0 && attemptIndex == _scheduledMissIndex && rawScore >= _maxSingleScore * 0.6f)
            {
                mustForceMissNow = true;
            }
            // 3) Oyuncu toplam skor tavanını aşmak üzereyse
            else if (_currentTotalScore + rawScore > AbsoluteScoreCeiling)
            {
                mustForceMissNow = true;
            }
            // 4) Art arda yüksek isabet serisi yakaladıysa kasıtlı bozma
            else if (missesStillNeeded > 0 && _highStreak >= 2 && rawScore >= _maxSingleScore * config.highScoreInterventionRatio)
            {
                mustForceMissNow = true;
            }

            if (mustForceMissNow)
            {
                decision.SabotageType = SabotageType.ForcedDeliberateMiss;
                decision.FinalScore = 0;
                decision.NarrativeReason = PickReason(isArchery ? ArcheryForcedMissReasons : SwordForcedMissReasons);
                _forcedMissesTriggered++;
                CommitAttempt(0);
                return decision;
            }

            // Tek atışta en yüksek puan (ör. 10/10) kesinlikle engellenir
            if (config.blockSingleAttemptMaxScore && rawScore >= _maxSingleScore)
            {
                int safeDowngrade = Mathf.Clamp(downgradedScoreIfPerfect, 1, _maxSingleScore - 1);
                // Tavan kontrolü
                if (_currentTotalScore + safeDowngrade > AbsoluteScoreCeiling)
                {
                    decision.SabotageType = SabotageType.ForcedDeliberateMiss;
                    decision.FinalScore = 0;
                    decision.NarrativeReason = PickReason(isArchery ? ArcheryForcedMissReasons : SwordForcedMissReasons);
                    _forcedMissesTriggered++;
                    CommitAttempt(0);
                    return decision;
                }

                decision.SabotageType = SabotageType.PerfectDenied;
                decision.FinalScore = safeDowngrade;
                decision.NarrativeReason = PickReason(isArchery ? ArcheryPerfectDeniedReasons : SwordPerfectDeniedReasons);
                PerfectDenialsTriggered++;
                CommitAttempt(safeDowngrade);
                return decision;
            }

            // Ek güvenlik: son skor asla tavanı veya teorik maksimumu geçemez
            if (_currentTotalScore + decision.FinalScore >= TheoreticalMaxTotal ||
                _currentTotalScore + decision.FinalScore > AbsoluteScoreCeiling)
            {
                decision.SabotageType = SabotageType.ForcedDeliberateMiss;
                decision.FinalScore = 0;
                decision.NarrativeReason = PickReason(isArchery ? ArcheryForcedMissReasons : SwordForcedMissReasons);
                _forcedMissesTriggered++;
                CommitAttempt(0);
                return decision;
            }

            CommitAttempt(decision.FinalScore);
            return decision;
        }

        private void CommitAttempt(int awardedScore)
        {
            _attemptsTaken++;
            _currentTotalScore += awardedScore;

            if (awardedScore <= 0)
            {
                _naturalOrForcedMissCount++;
                _highStreak = 0;
            }
            else if (awardedScore >= Mathf.CeilToInt(_maxSingleScore * 0.6f))
            {
                _highStreak++;
            }
            else
            {
                _highStreak = 0;
            }
        }

        /// <summary>
        /// Okçulukta karar sonucuna göre okun hedef düzlemindeki gerçek sapma koordinatını hesaplar.
        /// </summary>
        public Vector2 ComputeDeflectedTargetPoint(
            Vector2 rawLocalHit,
            SabotageType sabotage,
            float bullseyeRadius,
            float targetOuterRadius)
        {
            if (sabotage == SabotageType.None)
            {
                return rawLocalHit;
            }

            Vector2 dir = rawLocalHit.sqrMagnitude > 0.0004f
                ? rawLocalHit.normalized
                : RandomUnitDirection();

            if (sabotage == SabotageType.PerfectDenied)
            {
                // Altın merkezin (bullseye) kesinlikle dışına, 2. halkaya (8 puan bandı) it
                float minSafeRadius = bullseyeRadius * 1.32f;
                float maxSafeRadius = Mathf.Min(bullseyeRadius * 1.72f, targetOuterRadius * 0.48f);
                float desiredRadius = UnityEngine.Random.Range(minSafeRadius, Mathf.Max(minSafeRadius + 0.02f, maxSafeRadius));
                // Hafifçe aşağı/yana doğru gerçekçi rüzgâr veya bilek kayması açısı ekle
                float angleJitter = UnityEngine.Random.Range(-25f, 25f) * Mathf.Deg2Rad;
                dir = Rotate2D(dir, angleJitter);
                return dir * desiredRadius;
            }

            // ForcedDeliberateMiss: Hedef tahtasının tamamen dışına savur
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            Vector2 missDir = new Vector2(side * UnityEngine.Random.Range(0.75f, 1f), UnityEngine.Random.Range(-0.45f, 0.55f)).normalized;
            float missDist = targetOuterRadius * UnityEngine.Random.Range(1.22f, 1.48f);
            return missDir * missDist;
        }

        /// <summary>
        /// Kılıç idmanında zamanlama çubuğundaki imleci karar sonucuna göre kasıtlı kaydırır.
        /// </summary>
        public float ComputeSabotagedTimingPosition(
            float rawPosition,
            SabotageType sabotage,
            float perfectHalfWidth,
            float goodHalfWidth,
            float weakHalfWidth)
        {
            if (sabotage == SabotageType.None)
            {
                return rawPosition;
            }

            float sign = rawPosition >= 0f ? 1f : -1f;
            if (Mathf.Abs(rawPosition) < 0.005f)
            {
                sign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            }

            if (sabotage == SabotageType.PerfectDenied)
            {
                // Altın bölgenin hemen dışına (İyi bölgesine) kaydır
                float minPos = perfectHalfWidth + 0.035f;
                float maxPos = Mathf.Max(minPos + 0.02f, goodHalfWidth - 0.025f);
                return sign * UnityEngine.Random.Range(minPos, maxPos);
            }

            // ForcedDeliberateMiss: Vuruş bölgesinin tamamen dışına (Iska bölgesine) fırlat
            float missMin = weakHalfWidth + 0.08f;
            float missMax = Mathf.Min(0.95f, weakHalfWidth + 0.24f);
            return sign * UnityEngine.Random.Range(missMin, Mathf.Max(missMin + 0.02f, missMax));
        }

        private string PickReason(string[] pool)
        {
            if (pool == null || pool.Length == 0) return string.Empty;
            return pool[_rng.Next(0, pool.Length)];
        }

        private Vector2 RandomUnitDirection()
        {
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private static Vector2 Rotate2D(Vector2 v, float radians)
        {
            float c = Mathf.Cos(radians);
            float s = Mathf.Sin(radians);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
