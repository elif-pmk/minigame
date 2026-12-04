using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.TamburGazel
{
    public enum TamburJudgement
    {
        Perfect,
        Good,
        Miss
    }

    public struct TamburResult
    {
        public int Score;
        public int Perfect;
        public int Good;
        public int Miss;
        public int Total;       // bu turdaki nota sayısı (kolaylaştırmada azalabilir)
        public int MaxCombo;
        public int Restarts;    // melodinin kaç kez koptuğu
        public int EaseLevel;   // 0 = normal, arttıkça daha kolay
        public bool Skipped;    // oyuncu geçti ya da Lala "yeter, devam edelim" dedi
        public float Accuracy;  // 0..1
    }

    /// <summary>
    /// PERDE 1 — Tambur ritim oyunu. 4 şeritli nota yolu (D F J K / LT LB RB RT), prosedürel taksim.
    /// Doğru vuruşta ilgili perde çalar; oyuncu melodiyi gerçekten çalmış olur.
    ///
    /// Kimse beceri yüzünden takılı kalmaz:
    ///  • Melodi her koptuğunda parça daha kolay başlar (geniş vuruş penceresi, yavaş tempo, daha az nota, az ceza).
    ///  • Aynı tur içinde art arda çok nota kaçarsa tempo yavaşlar, pencere genişler.
    ///  • İlk koptuktan sonra oyuncu istediği an geçebilir; <see cref="MaxBreaksBeforeContinue"/> kez koparsa Lala kendiliğinden devam ettirir.
    /// </summary>
    public class TamburRhythmGame : MonoBehaviour
    {
        // ---- Zamanlama pencereleri (saniye, "parça zamanı" cinsinden) ----
        public const float PerfectWindow = 0.075f;
        public const float GoodWindow = 0.150f;
        public const float ApproachTime = 1.7f;
        public const float LeadInTime = 2.4f;

        // ---- Melodi çubuğu ----
        public const float MelodyMax = 100f;
        public const float MelodyPerfectGain = 4f;
        public const float MelodyGoodGain = 2f;
        public const float RestartDelay = 3.0f;
        public const float GiveUpDelay = 2.6f;

        /// <summary>Melodi bu kadar koparsa Lala "Yeter bu kadar, devam edelim" der ve oyun devam eder.</summary>
        public const int MaxBreaksBeforeContinue = 3;

        // ---- Kolaylaştırma basamakları (indeks = melodinin kaç kez koptuğu, en fazla 3) ----
        private static readonly float[] EaseWindowScale = { 1.00f, 1.35f, 1.70f, 2.00f };
        private static readonly float[] EaseTempo = { 1.00f, 0.86f, 0.74f, 0.66f };
        private static readonly float[] EaseMissPenalty = { 12f, 8f, 5f, 3f };
        private static readonly float[] EaseGhostPenalty = { 3f, 1.5f, 0f, 0f };
        private static readonly float[] EaseMinNoteGap = { 0f, 0f, 0.32f, 0.45f }; // bu aralıktan sık notalar seyreltilir

        // ---- Tur içi yardım: art arda bu kadar nota kaçarsa bir basamak kolaylaşır ----
        private const int MissStreakForAssist = 4;
        private const int MaxAssistSteps = 2;

        private static readonly string[] LaneKeyLabels = { "D", "F", "J", "K" };
        private static readonly string[] LanePadLabels = { "LT", "LB", "RB", "RT" };

        private static readonly Color[] LaneColors =
        {
            new Color(0.88f, 0.46f, 0.30f, 1f),
            new Color(0.93f, 0.74f, 0.32f, 1f),
            new Color(0.46f, 0.78f, 0.66f, 1f),
            new Color(0.58f, 0.58f, 0.92f, 1f)
        };

        /// <summary>
        /// Taksim: her ifade kendi temposunda (BPM). "derece:vuruş" (derece 0..7 dizideki perde), "r:vuruş" = es.
        /// Yavaş başlar, giderek hızlanır, Re'de karar verir. Toplam ~46 sn + giriş.
        /// </summary>
        private static readonly TaksimPhrase[] Taksim =
        {
            // 1) Giriş — ağır, durağı tanıtır
            new TaksimPhrase(60f, "0:2 2:1 1:1 0:2 r:1 3:1 2:1 1:1 0:2 r:1"),
            // 2) Sol-La'ya yükseliş
            new TaksimPhrase(72f, "2:1 3:1 4:2 5:1 4:1 3:1 2:1 1:1 2:1 3:2 r:1"),
            // 3) Tiz bölge, Do# ile gerilim
            new TaksimPhrase(84f, "4:1 5:1 6:1 7:2 6:1 5:1 4:1 5:0.5 4:0.5 3:1 2:1 r:1"),
            // 4) İnici koşu — hızlanır
            new TaksimPhrase(96f, "7:1 6:0.5 5:0.5 4:1 3:0.5 2:0.5 1:1 2:0.5 3:0.5 4:1 5:0.5 4:0.5 3:1 2:1 1:1 0:2"),
            // 5) Karar
            new TaksimPhrase(100f, "4:1 3:0.5 2:0.5 3:1 2:0.5 1:0.5 2:1 1:1 0:3")
        };

        private class TaksimPhrase
        {
            public readonly float Bpm;
            public readonly string Notes;

            public TaksimPhrase(float bpm, string notes)
            {
                Bpm = bpm;
                Notes = notes;
            }
        }

        private class NoteRuntime
        {
            public float Time;
            public int Degree;
            public int Lane;
            public bool Judged;
            public bool Missed;
            public RectTransform Visual;
            public Image Image;
        }

        // ---- Olaylar ----
        public event Action<int> NoteHit;              // derece
        public event Action<int, bool> MelodyBroken;   // (kaçıncı kopuş, oyun artık kendiliğinden devam edecek mi)
        public event Action Eased;                     // tur içinde zorlanınca tempo yavaşladı
        public event Action<TamburResult> Finished;    // parça bitti (ya da geçildi)

        // ---- Dış referanslar ----
        private TrainingHUDRefs _hud;
        private AudioSource _sfx;

        // ---- UI ----
        private const float PanelWidth = 460f;
        private const float PanelHeight = 560f;
        private const float HitLineY = 92f;
        private const float TravelTopY = PanelHeight - 58f;
        private const float LaneSpacing = 100f;

        private RectTransform _panel;
        private RectTransform _notesRoot;
        private readonly Image[] _lanePads = new Image[4];
        private readonly TextMeshProUGUI[] _laneKeyTexts = new TextMeshProUGUI[4];
        private readonly float[] _laneFlash = new float[4];
        private Image _melodyFill;
        private TextMeshProUGUI _judgeText;
        private TextMeshProUGUI _centerText;
        private TextMeshProUGUI _easeText;
        private float _judgeTimer;
        private bool _keyLabelsGamepad;

        // ---- Durum ----
        private readonly List<NoteRuntime> _allNotes = new List<NoteRuntime>();
        private readonly List<NoteRuntime> _runNotes = new List<NoteRuntime>();
        private readonly List<NoteRuntime>[] _laneNotes =
        {
            new List<NoteRuntime>(), new List<NoteRuntime>(), new List<NoteRuntime>(), new List<NoteRuntime>()
        };
        private readonly int[] _laneNext = new int[4];

        private float _songTime;
        private float _lastNoteTime;
        private bool _running;
        private bool _waitingRestart;
        private float _melody;
        private int _score;
        private int _combo;
        private int _maxCombo;
        private int _perfect;
        private int _good;
        private int _miss;
        private int _restarts;
        private int _missStreak;
        private int _assistSteps;
        private float _tempo = 1f;
        private Coroutine _restartRoutine;

        public bool IsRunning => _running;
        public int Restarts => _restarts;

        /// <summary>0 = normal; melodi her koptuğunda bir artar (en fazla 3).</summary>
        public int EaseLevel => Mathf.Clamp(_restarts, 0, EaseTempo.Length - 1);

        /// <summary>Oyuncu bu perdeyi geçebilir mi? (melodi en az bir kez koptuysa)</summary>
        public bool CanSkip => _restarts >= 1 && (_running || _waitingRestart);

        private static float Speed => (TravelTopY - HitLineY) / ApproachTime;

        private float WindowScale => EaseWindowScale[EaseLevel] * (1f + 0.2f * _assistSteps);
        private float PerfectWindowNow => PerfectWindow * WindowScale;
        private float GoodWindowNow => GoodWindow * WindowScale;
        private float TargetTempo => EaseTempo[EaseLevel] * (1f - 0.08f * _assistSteps);
        private float MissPenaltyNow => EaseMissPenalty[EaseLevel] * (1f - 0.25f * _assistSteps);
        private float GhostPenaltyNow => _assistSteps > 0 ? EaseGhostPenalty[EaseLevel] * 0.5f : EaseGhostPenalty[EaseLevel];

        public void Initialize(TrainingHUDRefs hud, AudioSource sfx)
        {
            _hud = hud;
            _sfx = sfx;
            BuildChart();
            BuildUI(hud.RootRect);
            SetVisible(false);
        }

        // ------------------------------------------------------------------
        // Nota haritası
        // ------------------------------------------------------------------
        private void BuildChart()
        {
            _allNotes.Clear();

            float t = 0f;
            foreach (TaksimPhrase phrase in Taksim)
            {
                float beat = 60f / Mathf.Max(1f, phrase.Bpm);
                string[] tokens = phrase.Notes.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string token in tokens)
                {
                    string[] parts = token.Split(':');
                    if (parts.Length != 2) continue;

                    float beats;
                    if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out beats))
                    {
                        beats = 1f;
                    }

                    if (parts[0] != "r")
                    {
                        int degree;
                        if (int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out degree))
                        {
                            degree = Mathf.Clamp(degree, 0, TamburSynth.DegreeCount - 1);
                            _allNotes.Add(new NoteRuntime
                            {
                                Time = t,
                                Degree = degree,
                                Lane = DegreeToLane(degree)
                            });
                        }
                    }
                    t += beats * beat;
                }
            }
        }

        /// <summary>Bu tur çalınacak notaları seçer: kolaylaştırma basamağına göre sık notalar seyreltilir.</summary>
        private void BuildRunNotes()
        {
            _runNotes.Clear();
            for (int l = 0; l < 4; l++) _laneNotes[l].Clear();

            float minGap = EaseMinNoteGap[EaseLevel];
            float lastKept = float.NegativeInfinity;
            for (int i = 0; i < _allNotes.Count; i++)
            {
                NoteRuntime n = _allNotes[i];
                bool isLast = i == _allNotes.Count - 1;
                if (!isLast && n.Time - lastKept < minGap) continue;
                if (isLast && _runNotes.Count > 0 && n.Time - lastKept < minGap)
                {
                    // Karar notası her zaman çalınsın: ondan önceki sık notayı çıkar
                    NoteRuntime prev = _runNotes[_runNotes.Count - 1];
                    _runNotes.RemoveAt(_runNotes.Count - 1);
                    _laneNotes[prev.Lane].Remove(prev);
                }
                _runNotes.Add(n);
                _laneNotes[n.Lane].Add(n);
                lastKept = n.Time;
            }

            _lastNoteTime = _runNotes.Count > 0 ? _runNotes[_runNotes.Count - 1].Time : 0f;
        }

        /// <summary>Pes perdeler solda, tiz perdeler sağda: 0-1 → D, 2-3 → F, 4-5 → J, 6-7 → K.</summary>
        private static int DegreeToLane(int degree)
        {
            return Mathf.Clamp(degree / 2, 0, 3);
        }

        // ------------------------------------------------------------------
        // UI
        // ------------------------------------------------------------------
        private void BuildUI(RectTransform hudRoot)
        {
            _panel = TrainingHUDBuilder.CreatePanel(
                "TamburLanePanel",
                hudRoot,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 74f),
                new Vector2(PanelWidth, PanelHeight),
                new Color(0.10f, 0.07f, 0.05f, 0.80f));
            _panel.GetComponent<Image>().raycastTarget = false;

            // Tambur sapı gibi koyu ahşap iç şerit
            RectTransform neck = MakeRect("Neck", _panel, new Vector2(0f, PanelHeight * 0.5f - 6f), new Vector2(PanelWidth - 40f, PanelHeight - 70f),
                new Color(0.17f, 0.11f, 0.07f, 0.9f));

            // Perde bağları (yatay ince çizgiler)
            for (int i = 0; i < 7; i++)
            {
                float y = HitLineY + 40f + i * 56f;
                MakeRect("Fret_" + i, _panel, new Vector2(0f, y), new Vector2(PanelWidth - 50f, 2f), new Color(0.55f, 0.42f, 0.25f, 0.35f));
            }

            // Teller
            for (int l = 0; l < 4; l++)
            {
                float x = LaneX(l);
                MakeRect("String_" + l, _panel, new Vector2(x, (HitLineY - 30f + TravelTopY) * 0.5f),
                    new Vector2(3f, TravelTopY - HitLineY + 30f), new Color(0.84f, 0.70f, 0.36f, 0.75f));
            }

            // Notalar bu kökün altında (tellerin üstünde çizilsin)
            GameObject notesGo = new GameObject("Notes");
            notesGo.transform.SetParent(_panel, false);
            _notesRoot = notesGo.AddComponent<RectTransform>();
            _notesRoot.anchorMin = Vector2.zero;
            _notesRoot.anchorMax = Vector2.one;
            _notesRoot.offsetMin = Vector2.zero;
            _notesRoot.offsetMax = Vector2.zero;

            // Vuruş çizgisi
            MakeRect("HitLine", _panel, new Vector2(0f, HitLineY), new Vector2(PanelWidth - 30f, 4f), new Color(0.98f, 0.92f, 0.78f, 0.95f));

            // Şerit pedleri + tuş etiketleri
            for (int l = 0; l < 4; l++)
            {
                RectTransform pad = MakeRect("Pad_" + l, _panel, new Vector2(LaneX(l), HitLineY), new Vector2(82f, 26f), DimLaneColor(l));
                _lanePads[l] = pad.GetComponent<Image>();

                _laneKeyTexts[l] = TrainingHUDBuilder.CreateText(
                    "Key_" + l,
                    _panel,
                    LaneKeyLabels[l],
                    30f,
                    FontStyles.Bold,
                    new Color(0.95f, 0.90f, 0.80f, 0.95f),
                    TextAlignmentOptions.Center,
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(LaneX(l), HitLineY - 48f),
                    new Vector2(80f, 40f));
            }

            // Melodi çubuğu (üstte)
            TrainingHUDBuilder.CreateText(
                "MelodyLabel",
                _panel,
                "MELODİ",
                17f,
                FontStyles.Bold,
                new Color(0.95f, 0.85f, 0.60f, 1f),
                TextAlignmentOptions.Left,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                new Vector2(-160f, PanelHeight - 22f),
                new Vector2(110f, 26f));

            RectTransform melodyBg = MakeRect("MelodyBg", _panel, new Vector2(40f, PanelHeight - 22f), new Vector2(330f, 16f),
                new Color(0.05f, 0.04f, 0.03f, 0.95f));

            RectTransform fillRt = TrainingHUDBuilder.CreatePanel(
                "MelodyFill",
                melodyBg,
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0.5f),
                new Vector2(2f, 0f),
                new Vector2(326f, -4f),
                new Color(0.93f, 0.74f, 0.30f, 1f));
            _melodyFill = fillRt.GetComponent<Image>();
            _melodyFill.raycastTarget = false;

            // Kolaylaştırma etiketi (melodi çubuğunun altında)
            _easeText = TrainingHUDBuilder.CreateText(
                "EaseText",
                _panel,
                "",
                16f,
                FontStyles.Italic,
                new Color(0.70f, 0.88f, 0.74f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, PanelHeight - 46f),
                new Vector2(420f, 24f));

            // Vuruş değerlendirme yazısı (Tam / İyi / Kaçtı)
            _judgeText = TrainingHUDBuilder.CreateText(
                "JudgeText",
                _panel,
                "",
                34f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, HitLineY + 62f),
                new Vector2(420f, 50f));

            // Ortadaki büyük yazı (geri sayım / "Baştan" vb.)
            _centerText = TrainingHUDBuilder.CreateText(
                "CenterText",
                _panel,
                "",
                40f,
                FontStyles.Bold,
                new Color(1f, 0.92f, 0.70f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, PanelHeight * 0.55f),
                new Vector2(420f, 120f));

            neck.SetAsFirstSibling();
            RefreshKeyLabels(true);
        }

        private void RefreshKeyLabels(bool force)
        {
            bool pad = Game.Core.GameInput.UsingGamepad;
            if (!force && pad == _keyLabelsGamepad) return;
            _keyLabelsGamepad = pad;
            for (int l = 0; l < 4; l++)
            {
                if (_laneKeyTexts[l] != null) _laneKeyTexts[l].text = pad ? LanePadLabels[l] : LaneKeyLabels[l];
            }
        }

        private static float LaneX(int lane)
        {
            return (lane - 1.5f) * LaneSpacing;
        }

        private static Color DimLaneColor(int lane)
        {
            Color c = LaneColors[lane] * 0.45f;
            c.a = 0.85f;
            return c;
        }

        private static RectTransform MakeRect(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
        {
            RectTransform rt = TrainingHUDBuilder.CreatePanel(
                name,
                parent,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                pos,
                size,
                color);
            rt.GetComponent<Image>().raycastTarget = false;
            return rt;
        }

        private void CreateNoteVisuals()
        {
            for (int i = 0; i < _allNotes.Count; i++)
            {
                NoteRuntime n = _allNotes[i];
                if (n.Visual == null)
                {
                    RectTransform rt = MakeRect("Note_" + i, _notesRoot, new Vector2(LaneX(n.Lane), -100f), new Vector2(74f, 22f), LaneColors[n.Lane]);
                    n.Visual = rt;
                    n.Image = rt.GetComponent<Image>();
                }
                n.Image.color = LaneColors[n.Lane];
                n.Visual.gameObject.SetActive(false);
            }
        }

        private void HideAllNotes()
        {
            foreach (NoteRuntime n in _allNotes)
            {
                if (n.Visual != null) n.Visual.gameObject.SetActive(false);
            }
        }

        public void SetVisible(bool visible)
        {
            if (_panel != null)
            {
                _panel.gameObject.SetActive(visible);
            }
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------
        /// <summary>Parçayı baştan başlatır (sayaçlar sıfırlanır; kopuş sayısı ve dolayısıyla kolaylaştırma korunur).</summary>
        public void StartRun()
        {
            if (_restartRoutine != null)
            {
                StopCoroutine(_restartRoutine);
                _restartRoutine = null;
            }

            foreach (NoteRuntime n in _allNotes)
            {
                n.Judged = false;
                n.Missed = false;
            }
            for (int l = 0; l < 4; l++)
            {
                _laneNext[l] = 0;
                _laneFlash[l] = 0f;
            }

            _assistSteps = 0;
            _missStreak = 0;
            BuildRunNotes();
            CreateNoteVisuals();

            _tempo = TargetTempo;
            _songTime = -LeadInTime;
            _melody = MelodyMax;
            _score = 0;
            _combo = 0;
            _maxCombo = 0;
            _perfect = 0;
            _good = 0;
            _miss = 0;
            _judgeTimer = 0f;
            _waitingRestart = false;
            _running = true;

            if (_judgeText != null) _judgeText.text = "";
            SetVisible(true);
            UpdateMelodyBar();
            UpdateEaseText();
            UpdateHud();
        }

        public void Stop()
        {
            _running = false;
            _waitingRestart = false;
            if (_restartRoutine != null)
            {
                StopCoroutine(_restartRoutine);
                _restartRoutine = null;
            }
        }

        /// <summary>Perdeyi olduğu yerde bitirir ve oyunu devam ettirir (ceza yok).</summary>
        public void SkipToEnd()
        {
            if (!_running && !_waitingRestart) return;
            Stop();
            HideAllNotes();
            FinishRun(true);
        }

        private void Update()
        {
            UpdateLaneFlash();
            UpdateJudgeFade();
            RefreshKeyLabels(false);

            if (!_running)
            {
                return;
            }

            _tempo = Mathf.MoveTowards(_tempo, TargetTempo, Time.deltaTime * 0.25f);
            _songTime += Time.deltaTime * _tempo;

            UpdateCenterText();
            HandleInput();
            if (!_running) return;

            CheckPassiveMisses();
            if (!_running) return;

            UpdateNoteVisuals();

            if (_songTime > _lastNoteTime + GoodWindowNow + 1.0f)
            {
                FinishRun(false);
            }
        }

        private void UpdateCenterText()
        {
            if (_centerText == null) return;

            if (_songTime < 0f)
            {
                int count = Mathf.CeilToInt(-_songTime / (LeadInTime / 3f));
                count = Mathf.Clamp(count, 1, 3);
                _centerText.text = count.ToString();
            }
            else if (_songTime < 0.6f)
            {
                _centerText.text = "Çal!";
            }
            else
            {
                _centerText.text = "";
            }
        }

        private void HandleInput()
        {
            if (MissionBriefing.BlocksInput) return;

            for (int l = 0; l < 4; l++)
            {
                if (Game.Core.GameInput.LanePressed(l))
                {
                    OnLanePressed(l);
                    if (!_running) return;
                }
            }
        }

        private void OnLanePressed(int lane)
        {
            _laneFlash[lane] = 1f;

            List<NoteRuntime> list = _laneNotes[lane];
            int idx = _laneNext[lane];
            NoteRuntime candidate = idx < list.Count ? list[idx] : null;

            if (candidate != null && Mathf.Abs(candidate.Time - _songTime) <= GoodWindowNow)
            {
                float dt = Mathf.Abs(candidate.Time - _songTime);
                Judge(candidate, dt <= PerfectWindowNow ? TamburJudgement.Perfect : TamburJudgement.Good);
            }
            else
            {
                // Boşa basma: boğuk tık, küçük ceza (kolaylaştıkça ceza kalkar)
                PlayClip(TamburSynth.GetMutedTick(), 0.45f);
                if (_songTime >= 0f)
                {
                    _combo = 0;
                    float ghost = GhostPenaltyNow;
                    if (ghost > 0f) ChangeMelody(-ghost);
                    UpdateHud();
                }
            }
        }

        private void CheckPassiveMisses()
        {
            float window = GoodWindowNow;
            for (int l = 0; l < 4; l++)
            {
                List<NoteRuntime> list = _laneNotes[l];
                while (_laneNext[l] < list.Count && list[_laneNext[l]].Time + window < _songTime)
                {
                    Judge(list[_laneNext[l]], TamburJudgement.Miss);
                    if (!_running) return;
                }
            }
        }

        private void Judge(NoteRuntime note, TamburJudgement judgement)
        {
            note.Judged = true;
            _laneNext[note.Lane]++;

            switch (judgement)
            {
                case TamburJudgement.Perfect:
                    _perfect++;
                    _combo++;
                    _missStreak = 0;
                    _score += Mathf.RoundToInt(300f * (1f + Mathf.Min(_combo, 20) * 0.05f));
                    ChangeMelody(MelodyPerfectGain);
                    ShowJudge("TAM", new Color(1f, 0.86f, 0.36f, 1f));
                    PlayClip(TamburSynth.GetPluck(note.Degree), 0.95f);
                    if (note.Visual != null) note.Visual.gameObject.SetActive(false);
                    NoteHit?.Invoke(note.Degree);
                    break;

                case TamburJudgement.Good:
                    _good++;
                    _combo++;
                    _missStreak = 0;
                    _score += Mathf.RoundToInt(150f * (1f + Mathf.Min(_combo, 20) * 0.05f));
                    ChangeMelody(MelodyGoodGain);
                    ShowJudge("İYİ", new Color(0.62f, 0.88f, 1f, 1f));
                    PlayClip(TamburSynth.GetPluck(note.Degree), 0.75f);
                    if (note.Visual != null) note.Visual.gameObject.SetActive(false);
                    NoteHit?.Invoke(note.Degree);
                    break;

                default:
                    _miss++;
                    _combo = 0;
                    _missStreak++;
                    note.Missed = true;
                    if (note.Image != null) note.Image.color = new Color(0.55f, 0.18f, 0.16f, 0.55f);
                    ShowJudge("KAÇTI", new Color(1f, 0.42f, 0.36f, 1f));
                    ChangeMelody(-MissPenaltyNow);
                    if (_running) TryAssist();
                    break;
            }

            if (_combo > _maxCombo) _maxCombo = _combo;
            UpdateHud();
        }

        /// <summary>Art arda çok nota kaçtıysa tur içinde tempoyu düşür, pencereyi genişlet.</summary>
        private void TryAssist()
        {
            if (_missStreak < MissStreakForAssist || _assistSteps >= MaxAssistSteps) return;
            _missStreak = 0;
            _assistSteps++;
            UpdateEaseText();
            Eased?.Invoke();
        }

        private void ChangeMelody(float delta)
        {
            _melody = Mathf.Clamp(_melody + delta, 0f, MelodyMax);
            UpdateMelodyBar();

            if (_melody <= 0f && _running)
            {
                BreakMelody();
            }
        }

        private void BreakMelody()
        {
            _running = false;
            _waitingRestart = true;
            _restarts++;

            HideAllNotes();

            bool giveUp = _restarts >= MaxBreaksBeforeContinue;
            if (_centerText != null) _centerText.text = giveUp ? "Yeter bu kadar..." : "Melodi koptu...\n<size=60%>Daha yavaş baştan alıyoruz</size>";

            MelodyBroken?.Invoke(_restarts, giveUp);
            _restartRoutine = StartCoroutine(giveUp ? ContinueAfterDelay() : RestartAfterDelay());
        }

        private IEnumerator RestartAfterDelay()
        {
            yield return new WaitForSeconds(RestartDelay);
            _restartRoutine = null;
            if (_waitingRestart)
            {
                StartRun();
            }
        }

        private IEnumerator ContinueAfterDelay()
        {
            yield return new WaitForSeconds(GiveUpDelay);
            _restartRoutine = null;
            if (_waitingRestart)
            {
                _waitingRestart = false;
                FinishRun(true);
            }
        }

        private void FinishRun(bool skipped)
        {
            _running = false;
            _waitingRestart = false;
            if (_centerText != null) _centerText.text = "";

            int total = Mathf.Max(1, _runNotes.Count);
            TamburResult result = new TamburResult
            {
                Score = _score,
                Perfect = _perfect,
                Good = _good,
                Miss = _miss,
                Total = _runNotes.Count,
                MaxCombo = _maxCombo,
                Restarts = _restarts,
                EaseLevel = EaseLevel,
                Skipped = skipped,
                Accuracy = Mathf.Clamp01((_perfect + _good * 0.5f) / total)
            };

            Finished?.Invoke(result);
        }

        // ------------------------------------------------------------------
        // Görsel güncellemeler
        // ------------------------------------------------------------------
        private void UpdateNoteVisuals()
        {
            float speed = Speed;
            for (int i = 0; i < _runNotes.Count; i++)
            {
                NoteRuntime n = _runNotes[i];
                if (n.Visual == null) continue;

                if (n.Judged && !n.Missed)
                {
                    if (n.Visual.gameObject.activeSelf) n.Visual.gameObject.SetActive(false);
                    continue;
                }

                float y = HitLineY + (n.Time - _songTime) * speed;
                bool visible = y <= TravelTopY && y >= 8f;
                if (n.Visual.gameObject.activeSelf != visible)
                {
                    n.Visual.gameObject.SetActive(visible);
                }
                if (visible)
                {
                    n.Visual.anchoredPosition = new Vector2(LaneX(n.Lane), y);
                }
            }
        }

        private void UpdateLaneFlash()
        {
            for (int l = 0; l < 4; l++)
            {
                if (_lanePads[l] == null) continue;
                if (_laneFlash[l] > 0f)
                {
                    _laneFlash[l] = Mathf.Max(0f, _laneFlash[l] - Time.deltaTime * 6f);
                }
                _lanePads[l].color = Color.Lerp(DimLaneColor(l), Color.Lerp(LaneColors[l], Color.white, 0.35f), _laneFlash[l]);
            }
        }

        private void ShowJudge(string label, Color color)
        {
            if (_judgeText == null) return;
            _judgeText.text = _combo >= 3 ? label + "  <size=70%>x" + _combo + "</size>" : label;
            _judgeText.color = color;
            _judgeTimer = 0.7f;
        }

        private void UpdateJudgeFade()
        {
            if (_judgeText == null) return;
            if (_judgeTimer > 0f)
            {
                _judgeTimer -= Time.deltaTime;
                Color c = _judgeText.color;
                c.a = Mathf.Clamp01(_judgeTimer / 0.35f);
                _judgeText.color = c;
            }
        }

        private void UpdateMelodyBar()
        {
            if (_melodyFill == null) return;
            float ratio = _melody / MelodyMax;
            _melodyFill.rectTransform.sizeDelta = new Vector2(326f * ratio, -4f);
            _melodyFill.color = Color.Lerp(new Color(0.80f, 0.25f, 0.20f, 1f), new Color(0.93f, 0.74f, 0.30f, 1f), ratio);
        }

        private void UpdateEaseText()
        {
            if (_easeText == null) return;
            int steps = EaseLevel + _assistSteps;
            _easeText.text = steps <= 0 ? "" : "Tempo yavaşladı  •  Kolaylık " + steps;
        }

        private void UpdateHud()
        {
            if (_hud == null) return;
            int hits = _perfect + _good;
            _hud.ScoreText.text = "Perde 1: Tambur";
            _hud.AttemptsText.text = "Kombo: " + _combo + "   •   En İyi: " + _maxCombo;
            _hud.HistoryText.text = "Tam: " + _perfect + "   İyi: " + _good + "   Kaçtı: " + _miss;
            // Melodi koptuğunda yöneticinin yazdığı mesaj ezilmesin: yalnızca çalarken güncelle
            if (_running)
            {
                string detail = "Doğru vuruş: " + hits + " / " + _runNotes.Count;
                if (CanSkip) detail += "  •  " + Game.Core.GameInput.Hint("Enter: Geç", "A: Geç");
                ObjectiveHUD.SetDetail(detail);
            }
        }

        private void PlayClip(AudioClip clip, float volume)
        {
            if (_sfx != null && clip != null)
            {
                _sfx.PlayOneShot(clip, volume);
            }
        }
    }
}
