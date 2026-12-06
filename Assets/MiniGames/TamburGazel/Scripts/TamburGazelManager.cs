using System.Collections;
using System.Collections.Generic;
using System.Text;
using Game.Core;
using MiniGames.Karakterler;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MiniGames.TamburGazel
{
    /// <summary>
    /// TAMBUR VE GAZEL — Lala'nın dershanesinde kuşluk vakti ders faslı.
    /// Perde 1: Tambur (ritim oyunu; zorlanınca kolaylaşır, gerekirse geçilir).
    /// Perde 2: Gazel (tamamen isteğe bağlı; puan yok, yalnızca Lala'nın yorumu değişir).
    /// Sonuç: "saray fısıltısı" + itibar; PlayerPrefs'e yazılır.
    /// Hikâye zinciri (Ahır → Tambur ve Gazel → Saklambaç): sonuç kartından sonra oyuncu ayağa kalkar, odada
    /// birinci şahıs yürür ve kapıdan çıkınca Saklambaç'a geçilir. Tab / View her an hub'a döndürür.
    /// Sahnede yalnızca kamera ve bu bileşen bulunur; geri kalan her şey çalışma zamanında kurulur.
    /// </summary>
    public class TamburGazelManager : MonoBehaviour
    {
        public const string PrefsMoodKey = "tambur_gazel_mood";
        public const string PrefsScoreKey = "tambur_gazel_score";
        public const string PrefsAccuracyKey = "tambur_gazel_accuracy";
        public const string PrefsReputationKey = "tambur_gazel_reputation";

        /// <summary>TrainingHUDBuilder'ın üst çubuğu ekranın üst ~106 pikselini kaplıyor; GÖREV paneli altına iner.</summary>
        private const float ObjectiveTopOffset = 92f;

        private const string RhythmObjective = "Lala'nın tamburuna eşlik et";
        private const string GazelObjective = "İstersen gazeli tamamla — ya da geç";
        private const string ExitObjective = "Odadan çık";

        // Hikâye zincirinde sıradaki oyun (Saklambaç). Değerler önce Def asset'inden okunur.
        private const string NextDefResource = "MiniGames/HideAndSeek_Def";
        private const string NextSceneFallback = "HideAndSeek_Scene";
        private const string NextIdFallback = "hide_and_seek";

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        [Header("Kamera")]
        public float seatedEyeHeight = 0.92f;
        public float musicFov = 55f;
        public float paperFov = 50f;
        public float lookAroundYaw = 9f;
        public float lookAroundPitch = 5f;

        [Header("Ses")]
        [Range(0f, 1f)] public float droneVolume = 0.10f;

        private enum Phase
        {
            Intro,
            Rhythm,
            RhythmOutro,
            ToDesk,
            Gazel,
            Outro,
            Result,
            StandUp,
            ExitRoom,
            Leaving
        }

        [Header("Odadan Çıkış (hikâye zinciri)")]
        public float exitEyeHeight = 1.5f;
        public float exitWalkSpeed = 2.6f;
        public float exitSprintSpeed = 4.2f;
        public float exitTriggerDistance = 0.9f;

        private FirstPersonController _player;
        private Vector3 _lastPlayerPos;
        private Image _fadeImage;
        private float _exitDetailTimer;
        private string _exitDetail;
        private const float PlayerRadius = 0.28f;
        private const float PlayerProbeHeight = 0.9f;

        private static readonly Color LalaTitleColor = new Color(0.98f, 0.82f, 0.48f, 1f);

        private Phase _phase = Phase.Intro;
        private LalaStudyEnvironment _env;
        private LalaFigure _lala;
        private FeltCharacterView _lalaFelt;      // Lala'nın keçe rig'i (minderde oturan)
        private float _lalaTalkUntil = -1f;
        private TamburRhythmGame _rhythm;
        private GazelPanel _gazel;
        private TrainingHUDRefs _hud;
        private AudioSource _sfx;
        private AudioSource _drone;

        private Vector3 _musicEye;
        private Quaternion _musicLookRot;
        private Vector3 _writingEye;
        private Quaternion _writingLookRot;
        private Quaternion _paperLookRot;
        private bool _cameraScripted;
        private Vector2 _lookOffset;

        private Quaternion _tamburBaseRot;
        private float _tamburPulse;
        private int _hitCountForNod;

        private TamburResult _rhythmResult;
        private bool _hasRhythmResult;
        private float _feedbackTimer;
        private int _lineSkips;

        private string _rhythmHintKey;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------
        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            TamburFelt.BeginScene();
            BuildEnvironment();
            SetupCamera();
            ApplyFeltLook();
            SetupAudio();
            BuildUI();

            StartCoroutine(IntroSequence());
        }

        private void BuildEnvironment()
        {
            GameObject studyGo = new GameObject("LalaStudy_Root");
            studyGo.transform.SetParent(transform, false);
            _env = studyGo.AddComponent<LalaStudyEnvironment>();
            _env.Build();

            _musicEye = _env.MusicSeat + Vector3.up * seatedEyeHeight;
            _lala = LalaFigure.Create(studyGo.transform, _env.LalaSeat, _musicEye);
            // Keçe Lala (oturan rig): kök minderin üstünde; görselin altı minder hizası, başın üstü ~1.1 m
            // (bottom 0 verilirse yardımcı ayakta-bel kipine geçer, o yüzden küçük pozitif değer).
            _lalaFelt = FeltCharacters.Attach(_lala.transform, FeltCharacterId.Lala, 1.1f, 0.02f);
            if (_lalaFelt != null) _lalaFelt.SetBrightness(0.9f);   // iç mekân, kısık kandiller
            _musicLookRot = SafeLookRotation(_lala.HeadWorldPosition - Vector3.up * 0.05f - _musicEye, Vector3.up);

            _writingEye = _env.WritingSeat + Vector3.up * seatedEyeHeight;
            _writingLookRot = SafeLookRotation(_env.PaperCenter - _writingEye, Vector3.up);

            // Kâğıda tepeden bakış: ekranın üstü, minderden kâğıda doğru olan yatay yön
            Vector3 deskFwd = _env.PaperCenter - _env.WritingSeat;
            deskFwd.y = 0f;
            if (deskFwd.sqrMagnitude < 0.0001f) deskFwd = Vector3.forward;
            _paperLookRot = SafeLookRotation(_env.PaperCenter - _env.PaperView, deskFwd.normalized);

            if (_env.Tambur != null)
            {
                _tamburBaseRot = _env.Tambur.localRotation;
            }
        }

        private static Quaternion SafeLookRotation(Vector3 forward, Vector3 up)
        {
            if (forward.sqrMagnitude < 0.000001f) return Quaternion.identity;
            return Quaternion.LookRotation(forward.normalized, up);
        }

        private void SetupCamera()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            if (mainCamera == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            // Hikâye gün saati (geç sabah): cumbadan görünen gök ve PostFx StoryTimeOfDay'den.
            mainCamera.backgroundColor = LalaStudyEnvironment.TimeOfDayPreset.SkyColor;
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.farClipPlane = 200f;
            mainCamera.fieldOfView = musicFov;
            mainCamera.transform.SetPositionAndRotation(_musicEye, _musicLookRot);
            _postFx = Game.Locations.StoryTimeOfDay.ApplyPostFx(mainCamera, LalaStudyEnvironment.TimeOfDayPreset);
        }

        private UnityEngine.Rendering.Volume _postFx;

        /// <summary>
        /// KEÇE DİORAMA: Lala'nın dershanesi ve eşyaları mat keçe; cumbadan görünen dışarısı katmanlı keçe tepeler ve gök;
        /// yumuşak gölge, keçe post-process; yazı rahlesi ve yazı minderine dikiş izleri.
        /// </summary>
        private void ApplyFeltLook()
        {
            Transform root = _env != null ? _env.transform : transform;
            FeltWorld.Options opt = new FeltWorld.Options { tint = new Color(1f, 0.99f, 0.96f, 1f) };
            TamburFelt.FeltifyScene(opt, 0.6f);

            Game.Locations.StoryTimeOfDay.Preset p = LalaStudyEnvironment.TimeOfDayPreset;
            Color amb = p.Ambient * 0.56f;
            TamburFelt.Ambient(new Color(amb.r * 1.03f, amb.g, amb.b * 0.95f, 1f), p.SkyBoost * 0.95f, 0.58f);
            FeltWorld.SoftenLights(0.52f, 0.08f);
            TamburFelt.TunePostFx(_postFx, -6f, 3f, 0.28f, 0.25f, new Color(1f, 0.98f, 0.95f, 1f));

            Bounds area = TamburFelt.AreaBounds(root);
            TamburFelt.BuildSkyDrum(area, p, mainCamera, 150f, 5, 1.2f);

            Physics.SyncTransforms();
            Color cream = new Color(0.93f, 0.88f, 0.76f);
            string[] heroes = { "WritingDesk", "WritingCushion" };
            for (int i = 0; i < heroes.Length; i++)
            {
                Transform t = FindDeep(root, heroes[i]);
                TamburFelt.Stitches st = new TamburFelt.Stitches(null);
                TamburFelt.TopRect(st, t, 0.035f, 0.06f);
                st.Build("Kece_Dikis_" + heroes[i], TamburFelt.ThreadFor(t, cream));
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private void SetupAudio()
        {
            TamburSynth.Prewarm();

            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;

            _drone = gameObject.AddComponent<AudioSource>();
            _drone.playOnAwake = false;
            _drone.spatialBlend = 0f;
            _drone.loop = true;
            _drone.clip = TamburSynth.GetDrone();
            _drone.volume = droneVolume;
            _drone.Play();
        }

        private void BuildUI()
        {
            _hud = TrainingHUDBuilder.BuildHUD(
                "TAMBUR VE GAZEL",
                GameInput.Hint("Lala'yı dinle...  •  Tab: Ana Dünyaya Dön", "Lala'yı dinle...  •  View: Ana Dünyaya Dön"),
                "Ana Dünyaya Dön [Tab]",
                OnRestartPressed,
                ReturnToMainWorld);

            _hud.ScoreText.text = "Ders Faslı";
            _hud.AttemptsText.text = "Lala'nın Dershanesi";
            _hud.HistoryText.text = "Perde 1: Tambur  •  Perde 2: Gazel (isteğe bağlı)";

            // Üstteki tam genişlik çubuğun altına insin
            ObjectiveHUD.TopOffset = ObjectiveTopOffset;

            _rhythm = gameObject.AddComponent<TamburRhythmGame>();
            _rhythm.Initialize(_hud, _sfx);
            _rhythm.NoteHit += OnNoteHit;
            _rhythm.MelodyBroken += OnMelodyBroken;
            _rhythm.Eased += OnRhythmEased;
            _rhythm.Finished += OnRhythmFinished;

            _gazel = gameObject.AddComponent<GazelPanel>();
            _gazel.Initialize(_hud.RootRect);
            _gazel.Chosen += OnGazelChosen;
            _gazel.Completed += OnGazelCompleted;

            // Lala konuşma bandı ve sonuç kartı, oyun panellerinin üstünde çizilsin
            _hud.FeedbackGroup.transform.SetAsLastSibling();
            _hud.SummaryPanel.transform.SetAsLastSibling();

            PrepareSummaryCard();
        }

        private void PrepareSummaryCard()
        {
            RectTransform card = _hud.SummaryTitleText.rectTransform.parent as RectTransform;
            if (card != null)
            {
                card.sizeDelta = new Vector2(940f, 640f);
            }

            _hud.SummaryTitleText.rectTransform.sizeDelta = new Vector2(880f, 52f);
            _hud.SummaryScoreText.fontSize = 40f;
            _hud.SummaryScoreText.rectTransform.sizeDelta = new Vector2(880f, 60f);

            RectTransform details = _hud.SummaryDetailsText.rectTransform;
            details.anchoredPosition = new Vector2(0f, -36f);
            details.sizeDelta = new Vector2(870f, 350f);
            _hud.SummaryDetailsText.enableAutoSizing = true;
            _hud.SummaryDetailsText.fontSizeMin = 14f;
            _hud.SummaryDetailsText.fontSizeMax = 22f;

            TextMeshProUGUI restartLabel = _hud.SummaryRestartButton.GetComponentInChildren<TextMeshProUGUI>();
            if (restartLabel != null)
            {
                restartLabel.text = GameInput.Hint("Gazeli Yeniden Yaz [R]", "Gazeli Yeniden Yaz [Y]");
                restartLabel.fontSize = 19f;
            }
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------
        private IEnumerator IntroSequence()
        {
            _phase = Phase.Intro;
            yield return new WaitForSeconds(0.5f);

            yield return MissionBriefing.ShowAndWait(
                "TAMBUR VE GAZEL",
                "Ders faslı: Lala dem tutuyor, sen tamburla ona eşlik edeceksin.",
                new[]
                {
                    "Notalar tellerden aşağı akar; vuruş çizgisine geldiklerinde o telin tuşuna bas.",
                    "Zorlanırsan dert etme: melodi koparsa parça her seferinde daha yavaş ve kolay başlar, istersen geçebilirsin.",
                    "Sonra yazı rahlesine geçersin. Gazel tamamen isteğe bağlı: istersen boşluklara kelime seç, istersen geç. Puan yok, yalnızca Lala'nın yorumu değişir."
                },
                GameInput.Hint(
                    "Tellere bas: D F J K  •  Baştan al: R  •  Gazelde kelime: 1-4 / fare, geç: G  •  Çıkış: Tab",
                    "Tellere bas: LT LB RB RT  •  Baştan al: Y  •  Gazelde kelime: yön tuşları, geç: B  •  Çıkış: View"));

            SayLala("Ders vakti, şehzadem. Hicaz'dan bir taksim geçelim.", 3.4f);
            _lala.Nod();
            yield return WaitLine(3.0f);

            SayLala(GameInput.Hint(
                "Ben dem tutarım, sen tellere bas. D, F, J, K — notayı çizgide yakala.",
                "Ben dem tutarım, sen tellere bas. LT, LB, RB, RT — notayı çizgide yakala."), 4.2f);
            _lala.Nod(0.7f);
            yield return WaitLine(1.4f);

            StartRhythm();
        }

        private void StartRhythm()
        {
            _phase = Phase.Rhythm;
            ObjectiveHUD.Set(RhythmObjective, "Doğru vuruş: 0");
            _rhythmHintKey = null;
            UpdateRhythmControlsHint();
            _rhythm.StartRun();
        }

        /// <summary>Ritim perdesinin alt ipucu; geç seçeneği açılınca ve aygıt değişince güncellenir.</summary>
        private void UpdateRhythmControlsHint()
        {
            if (_hud == null) return;
            bool canSkip = _rhythm != null && _rhythm.CanSkip;
            bool pad = GameInput.UsingGamepad;
            string key = (canSkip ? "s" : "-") + (pad ? "p" : "k");
            if (key == _rhythmHintKey) return;
            _rhythmHintKey = key;

            _hud.ControlsHintText.text = pad
                ? "LT LB RB RT: Tellere Bas  •  Y: Baştan Al" + (canSkip ? "  •  A: Geç, Devam Et" : "") + "  •  View: Ana Dünyaya Dön"
                : "D F J K: Tellere Bas  •  R: Baştan Al" + (canSkip ? "  •  Enter: Geç, Devam Et" : "") + "  •  Tab: Ana Dünyaya Dön";
        }

        private void OnNoteHit(int degree)
        {
            _tamburPulse = 1f;
            _hitCountForNod++;
            if (_hitCountForNod % 10 == 0 && _lala != null)
            {
                _lala.Nod(0.8f);
            }
        }

        private void OnMelodyBroken(int breaks, bool continuingAnyway)
        {
            if (continuingAnyway)
            {
                SayLala("Yeter bu kadar şehzadem, devam edelim. Tel yarın da burada.", 3.2f);
                ObjectiveHUD.SetDetail("Lala devam etmeye karar verdi");
            }
            else if (breaks == 1)
            {
                SayLala("Baştan alalım şehzadem. Ben biraz yavaşlıyorum; acele etme, tel eli dinler.", 3.4f);
                ObjectiveHUD.SetDetail("Baştan, daha yavaş  •  " + GameInput.Hint("Enter: Geç", "A: Geç"));
            }
            else
            {
                SayLala("Dert etme, bir kez daha — bu sefer daha da ağır çalacağım. İstersen geçebiliriz de.", 3.6f);
                ObjectiveHUD.SetDetail("Baştan, daha da kolay  •  " + GameInput.Hint("Enter: Geç", "A: Geç"));
            }
            if (_lala != null) _lala.Nod(1.1f);
            _rhythmHintKey = null;
        }

        private void OnRhythmEased()
        {
            SayLala("Yavaş al şehzadem, ben de temposunu düşürüyorum.", 2.6f);
            if (_lala != null) _lala.Nod(0.9f);
        }

        private void OnRhythmFinished(TamburResult result)
        {
            if (_phase != Phase.Rhythm) return;
            _rhythmResult = result;
            _hasRhythmResult = true;
            StartCoroutine(RhythmOutroSequence(result));
        }

        private IEnumerator RhythmOutroSequence(TamburResult result)
        {
            _phase = Phase.RhythmOutro;
            _hud.ControlsHintText.text = GameInput.Hint("Tab: Ana Dünyaya Dön", "View: Ana Dünyaya Dön");
            PlaySfx("round_complete", 0.55f);

            int hits = result.Perfect + result.Good;
            _hud.ScoreText.text = "Tambur Tamam";
            _hud.AttemptsText.text = "Doğru vuruş: " + hits + " / " + result.Total + "   •   En İyi Kombo: " + result.MaxCombo;
            ObjectiveHUD.Set("Tambur faslı bitti", "Doğru vuruş: " + hits + " / " + result.Total);

            string line;
            if (result.Skipped)
            {
                line = result.Restarts >= TamburRhythmGame.MaxBreaksBeforeContinue
                    ? "Tamburu bugünlük asalım. Her yiğidin bir yoğurt yiyişi var; seninki kalemde olabilir."
                    : "Peki şehzadem, tamburu bırakalım. Gönül zorla çalmaz.";
            }
            else if (result.Accuracy >= 0.8f)
            {
                line = "Teller dile geldi şehzadem. Baban da gençliğinde böyle çalardı.";
            }
            else if (result.Accuracy >= 0.5f)
            {
                line = "Fena değil. Tel de at gibidir; sert tutarsan huysuzlanır.";
            }
            else
            {
                line = "Melodi yarım kaldı ama gönül tamam. Gel, kalemle devam edelim.";
            }

            SayLala(line, 3.6f);
            if (_lala != null) _lala.Nod();
            // Tek satır (3.6 sn); 1.2 sn'de tambur paneli kapanır. Tıkla geçilirse panel yine kapanır, kalan süre atlanır.
            int skipsBefore = _lineSkips;
            yield return WaitLine(1.2f);
            _rhythm.SetVisible(false);
            if (_lineSkips == skipsBefore) yield return WaitLine(2.4f);

            SayLala("Şimdi istersen kalemi al. Gönlünde ne varsa kağıda dök — dökmezsen de olur.", 3.4f);
            yield return WaitLine(1.0f);

            ObjectiveHUD.Hide();
            yield return MoveToDesk();

            yield return MissionBriefing.ShowAndWait(
                "GAZEL (İSTEĞE BAĞLI)",
                "Lala dört beyitlik bir gazel hazırlamış; her beyitte bir boşluk var.",
                new[]
                {
                    "İstersen her boşluk için gönlüne yatan kelimeyi seç. Doğru ya da yanlış yok, puan yok.",
                    "Seçtiğin kelimelerin havası (hüzün, özlem, gizli öfke) yalnızca Lala'nın yorumunu ve saraydaki fısıltıyı değiştirir.",
                    "Canın istemezse istediğin an \"Gazeli Geç\" de; oyun aynen devam eder."
                },
                GameInput.Hint(
                    "Kelime seç: 1-4 ya da fareyle tıkla  •  Gazeli geç: G  •  Baştan yaz: R  •  Çıkış: Tab",
                    "Kelime seç: yön tuşları (Yukarı, Sağ, Aşağı, Sol)  •  Gazeli geç: B  •  Baştan yaz: Y  •  Çıkış: View"));

            StartGazel();
        }

        private IEnumerator MoveToDesk()
        {
            _phase = Phase.ToDesk;
            _cameraScripted = true;
            _hud.ControlsHintText.text = "Yazı rahlesine geçiliyor...";

            if (_lala != null) _lala.FaceTowards(_writingEye, false);

            Transform cam = mainCamera.transform;
            Vector3 startPos = cam.position;
            Quaternion startRot = cam.rotation;
            float startFov = mainCamera.fieldOfView;

            // 1) Minderden kalkıp yazı minderine yürür gibi (ayağa kalkan bir yay)
            Vector3 control = (startPos + _writingEye) * 0.5f + Vector3.up * 0.7f;
            const float walkDuration = 2.6f;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / walkDuration;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                cam.position = QuadraticBezier(startPos, control, _writingEye, k);
                cam.rotation = Quaternion.Slerp(startRot, _writingLookRot, k);
                yield return null;
            }

            // 2) Kâğıdın üstüne eğilir
            const float leanDuration = 1.4f;
            t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / leanDuration;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                cam.position = Vector3.Lerp(_writingEye, _env.PaperView, k);
                cam.rotation = Quaternion.Slerp(_writingLookRot, _paperLookRot, k);
                mainCamera.fieldOfView = Mathf.Lerp(startFov, paperFov, k);
                yield return null;
            }

            cam.SetPositionAndRotation(_env.PaperView, _paperLookRot);
            mainCamera.fieldOfView = paperFov;
        }

        private static Vector3 QuadraticBezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        private void StartGazel()
        {
            _phase = Phase.Gazel;
            _hud.ControlsHintText.text = GameInput.Hint(
                "1-4 / Fare: Kelime Seç  •  G: Gazeli Geç  •  R: Baştan Yaz  •  Tab: Ana Dünyaya Dön",
                "Yön Tuşları: Kelime Seç  •  B: Gazeli Geç  •  Y: Baştan Yaz  •  View: Ana Dünyaya Dön");
            _hud.SummaryPanel.SetActive(false);
            _gazel.Begin();
            ObjectiveHUD.Set(GazelObjective, "Beyit 1 / " + GazelData.Beyits.Length);
            UpdateGazelHud();

            SayLala("Dört beyit. Redif hazır: \"kaldı bana\". Boşlukları gönlüne göre doldur — ya da hiç doldurma.", 4.2f);
        }

        private void OnGazelChosen(int beyitIndex, GazelOption option)
        {
            // Kalemle birlikte kısa bir tel sesi: her ruh halinin kendi perdesi (tuhaf kelimede pes bir perde)
            int degree;
            switch (option.Mood)
            {
                case GazelMood.Huzun: degree = 1; break;
                case GazelMood.Ozlem: degree = 4; break;
                case GazelMood.GizliOfke: degree = 6; break;
                default: degree = 0; break;
            }
            if (_sfx != null) _sfx.PlayOneShot(TamburSynth.GetPluck(degree), 0.35f);

            SayLala(GazelData.LalaReaction(option, beyitIndex), 2.8f);
            if (_lala != null) _lala.Nod(option.BreaksRhyme ? 1.2f : 0.7f);
            UpdateGazelHud();
        }

        private void UpdateGazelHud()
        {
            if (_hud == null || _gazel == null) return;

            int done = _gazel.ChosenOptions.Count;
            int total = GazelData.Beyits.Length;
            int current = Mathf.Min(done + 1, total);
            _hud.ScoreText.text = "Perde 2: Gazel";
            _hud.AttemptsText.text = "İsteğe bağlı  •  Beyit " + current + " / " + total;
            ObjectiveHUD.SetDetail("Beyit " + current + " / " + total + "  •  " + GameInput.Hint("[G] Geç", "[B] Geç"));

            if (done == 0)
            {
                _hud.HistoryText.text = "Kalemin ucunda henüz bir şey yok.";
                return;
            }

            StringBuilder sb = new StringBuilder("Kelimeler: ");
            for (int i = 0; i < done; i++)
            {
                if (i > 0) sb.Append("  •  ");
                sb.Append(_gazel.ChosenOptions[i].Word);
            }
            _hud.HistoryText.text = sb.ToString();
        }

        private void OnGazelCompleted(List<GazelMood> choices, bool skipped)
        {
            StartCoroutine(OutroSequence(choices, skipped));
        }

        private IEnumerator OutroSequence(List<GazelMood> choices, bool skipped)
        {
            _phase = Phase.Outro;
            _hud.ControlsHintText.text = GameInput.Hint("Tab: Ana Dünyaya Dön", "View: Ana Dünyaya Dön");
            ObjectiveHUD.Hide();

            GazelMoodResult result = GazelData.GetResultFor(choices, skipped);
            SaveResult(result);

            string line;
            if (skipped && choices.Count == 0)
            {
                line = "Peki şehzadem, kalem bugün sussun. Bazen en güzel beyit söylenmeyendir.";
            }
            else if (skipped)
            {
                line = "Yarım gazel de gazeldir şehzadem. Mürekkebi kurusun, bakalım saray ne diyecek...";
            }
            else
            {
                line = "Mürekkebi kurusun şehzadem. Bakalım saray ne diyecek...";
            }

            SayLala(line, 3.0f);
            if (_lala != null) _lala.Nod();
            yield return WaitLine(3.4f);

            // Sonuç menüsü yok: Lala gazelin havasına göre tek cümleyle karşılık verir, sonra doğrudan odadan çıkış başlar.
            string reaction = result.LalaFinalLine;
            if (!string.IsNullOrEmpty(reaction))
            {
                float dur = Mathf.Clamp(reaction.Length * 0.055f, 3.6f, 9f);
                SayLala(reaction, dur);
                if (_lala != null) _lala.Nod(1.2f);
                yield return WaitLine(dur + 0.3f);
            }

            yield return ExitRoomSequence();
        }

        private void SaveResult(GazelMoodResult result)
        {
            int score = _hasRhythmResult ? _rhythmResult.Score : 0;
            float accuracy = _hasRhythmResult ? _rhythmResult.Accuracy : 0f;

            PlayerPrefs.SetString(PrefsMoodKey, result.PrefsValue);
            PlayerPrefs.SetInt(PrefsScoreKey, score);
            PlayerPrefs.SetFloat(PrefsAccuracyKey, accuracy);
            PlayerPrefs.SetString(PrefsReputationKey, result.Reputation);
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------
        private void Update()
        {
            if (_phase == Phase.Leaving) return;
            HandleGlobalShortcuts();
            UpdateFeedbackFade();
            UpdateTamburWobble();
            if (_phase == Phase.Rhythm) UpdateRhythmControlsHint();
            if (_phase == Phase.ExitRoom) UpdateExitRoom();
        }

        private void LateUpdate()
        {
            if (_phase == Phase.ExitRoom) ResolvePlayerCollision();
            if (mainCamera == null || _cameraScripted) return;

            if (_phase == Phase.Intro || _phase == Phase.Rhythm || _phase == Phase.RhythmOutro)
            {
                // Oturuyoruz: hareket kilitli, fareyle çok hafif etrafa bakılabilir
                Vector2 target = Vector2.zero;
                Mouse mouse = Mouse.current;
                if (mouse != null && Screen.width > 0 && Screen.height > 0)
                {
                    Vector2 p = mouse.position.ReadValue();
                    float nx = Mathf.Clamp(p.x / Screen.width, 0f, 1f) * 2f - 1f;
                    float ny = Mathf.Clamp(p.y / Screen.height, 0f, 1f) * 2f - 1f;
                    target = new Vector2(nx * lookAroundYaw, -ny * lookAroundPitch);
                }
                Gamepad pad = Gamepad.current;
                if (pad != null && pad.rightStick.ReadValue().sqrMagnitude > 0.04f)
                {
                    Vector2 stick = pad.rightStick.ReadValue();
                    target = new Vector2(stick.x * lookAroundYaw, -stick.y * lookAroundPitch);
                }
                _lookOffset = Vector2.Lerp(_lookOffset, target, Time.deltaTime * 3f);

                Quaternion rot = Quaternion.AngleAxis(_lookOffset.x, Vector3.up) * _musicLookRot * Quaternion.Euler(_lookOffset.y, 0f, 0f);
                mainCamera.transform.SetPositionAndRotation(_musicEye, rot);
            }
        }

        private void HandleGlobalShortcuts()
        {
            if (GameInput.ExitPressed)
            {
                ReturnToMainWorld();
                return;
            }

            // "Nasıl oynanır?" kartı açıkken / kapandığı karede oyun girdisi işlenmesin
            if (MissionBriefing.BlocksInput) return;

            if (GameInput.RetryPressed)
            {
                OnRestartPressed();
                return;
            }

            if (GameInput.ConfirmPressed)
            {
                if (_phase == Phase.Rhythm && _rhythm != null && _rhythm.CanSkip)
                {
                    SayLala("Peki şehzadem, geçelim.", 2.0f);
                    _rhythm.SkipToEnd();
                }
            }
        }

        private void OnRestartPressed()
        {
            switch (_phase)
            {
                case Phase.Rhythm:
                    _feedbackTimer = 0f;
                    if (_hud != null) _hud.FeedbackGroup.alpha = 0f;
                    _rhythm.StartRun();
                    break;

                case Phase.Gazel:
                    _gazel.Stop();
                    _hud.SummaryPanel.SetActive(false);
                    StartGazel();
                    break;
            }
        }

        private void UpdateTamburWobble()
        {
            if (_env == null || _env.Tambur == null) return;
            if (_tamburPulse > 0f)
            {
                _tamburPulse = Mathf.Max(0f, _tamburPulse - Time.deltaTime * 5f);
                float angle = Mathf.Sin(Time.time * 45f) * 1.2f * _tamburPulse;
                _env.Tambur.localRotation = _tamburBaseRot * Quaternion.Euler(0f, 0f, angle);
            }
        }

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------
        // ------------------------------------------------------------------
        // Odadan çıkış (hikâye zinciri: Saklambaç'a geçiş)
        // ------------------------------------------------------------------
        private IEnumerator ExitRoomSequence()
        {
            _phase = Phase.StandUp;
            _cameraScripted = true;
            _hud.SummaryPanel.SetActive(false);
            if (_gazel != null)
            {
                _gazel.Stop();
                _gazel.SetVisible(false);
            }
            _hud.ScoreText.text = "Ders Faslı Bitti";
            _hud.AttemptsText.text = "Lala'nın Dershanesi";
            _hud.ControlsHintText.text = "Ayağa kalkılıyor...";

            SayLala("Haydi şehzadem, bugünlük bu kadar. Kardeşin kapının önünde seni bekliyor; saklambaç diye tutturmuş.", 4.8f);
            if (_lala != null) _lala.Nod();

            // Yazı minderinden kalkış noktası: minderin kâğıda ters yönünde, yarım adım geride.
            Vector3 seat = new Vector3(_env.WritingSeat.x, 0f, _env.WritingSeat.z);
            Vector3 away = seat - new Vector3(_env.PaperCenter.x, 0f, _env.PaperCenter.z);
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f) away = new Vector3(_env.ExitPoint.x, 0f, _env.ExitPoint.z) - seat;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.back;
            Vector3 stand = seat + away * 0.55f;

            Vector3 toDoor = _env.ExitPoint - stand;
            toDoor.y = 0f;
            float yaw = toDoor.sqrMagnitude > 0.0001f ? Mathf.Atan2(toDoor.x, toDoor.z) * Mathf.Rad2Deg : 0f;
            Vector3 eye = stand + Vector3.up * exitEyeHeight;
            Quaternion eyeRot = Quaternion.Euler(0f, yaw, 0f);
            if (_lala != null) _lala.FaceTowards(eye, false);

            // Kamera kâğıttan doğrulup kapıya döner.
            Transform cam = mainCamera.transform;
            Vector3 startPos = cam.position;
            Quaternion startRot = cam.rotation;
            float startFov = mainCamera.fieldOfView;
            Vector3 control = (startPos + eye) * 0.5f + Vector3.up * 0.35f;
            const float duration = 1.8f;
            for (float t = 0f; t < 1f;)
            {
                t += Time.deltaTime / duration;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                cam.position = QuadraticBezier(startPos, control, eye, k);
                cam.rotation = Quaternion.Slerp(startRot, eyeRot, k);
                mainCamera.fieldOfView = Mathf.Lerp(startFov, 68f, k);
                yield return null;
            }

            GameObject playerGo = new GameObject("TG_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = exitEyeHeight;
            _player.walkSpeed = exitWalkSpeed;
            _player.sprintSpeed = exitSprintSpeed;
            _player.jumpVelocity = FirstPersonController.StoryJumpVelocity;   // oturma bitti: serbest yürüme, zıplama açık
            _player.worldBoundaryRadius = 14f;                                 // oda dışına sızma emniyeti
            _player.Initialize(mainCamera, stand, yaw);
            _lastPlayerPos = _player.transform.position;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            _phase = Phase.ExitRoom;
            _exitDetail = ExitDetail();
            ObjectiveHUD.Set(ExitObjective, _exitDetail);
            ObjectiveMarker.Show(_env.ExitPoint + Vector3.up * 1.6f);
            _hud.ControlsHintText.text = GameInput.Hint(
                "WASD: Yürü  •  Fare: Bak  •  Shift: Koş  •  Tab: Ana Dünyaya Dön",
                "Sol Çubuk: Yürü  •  Sağ Çubuk: Bak  •  L3 / B: Koş  •  View: Ana Dünyaya Dön");
        }

        private void UpdateExitRoom()
        {
            if (_player == null || _env == null || MissionBriefing.BlocksInput) return;

            Vector3 pp = _player.transform.position;
            Vector3 doorAxis = _env.ExitPoint - _env.DoorInside;
            doorAxis.y = 0f;
            bool passedDoor = doorAxis.sqrMagnitude > 0.0001f
                              && Vector3.Dot(new Vector3(pp.x - _env.DoorInside.x, 0f, pp.z - _env.DoorInside.z), doorAxis.normalized) > doorAxis.magnitude
                              && FlatDistance(pp, _env.ExitPoint) < 2.5f;
            if (FlatDistance(pp, _env.ExitPoint) <= exitTriggerDistance || passedDoor)
            {
                StartCoroutine(LeaveToNextSequence());
                return;
            }

            _exitDetailTimer -= Time.unscaledDeltaTime;
            if (_exitDetailTimer <= 0f)
            {
                _exitDetailTimer = 0.25f;
                string d = ExitDetail();
                if (d != _exitDetail)
                {
                    _exitDetail = d;
                    ObjectiveHUD.SetDetail(d);
                }
            }
        }

        /// <summary>Kapının mesafesi ve oyuncuya göre yönü.</summary>
        private string ExitDetail()
        {
            if (_player == null || mainCamera == null || _env == null) return "Kapı güney duvarında";
            Vector3 pp = _player.transform.position;
            float d = FlatDistance(pp, _env.ExitPoint);
            Vector3 fwd = mainCamera.transform.forward;
            fwd.y = 0f;
            Vector3 to = _env.ExitPoint - pp;
            to.y = 0f;
            string dir = "ileride";
            if (fwd.sqrMagnitude > 0.0001f && to.sqrMagnitude > 0.0001f)
            {
                float a = Vector3.SignedAngle(fwd, to, Vector3.up);
                if (Mathf.Abs(a) <= 35f) dir = "ileride";
                else if (Mathf.Abs(a) >= 135f) dir = "arkanda";
                else dir = a > 0f ? "sağında" : "solunda";
            }
            return "Kemerli kapı: " + Mathf.Max(1, Mathf.RoundToInt(d)) + " m, " + dir + "  •  Saklambaç seni bekliyor";
        }

        private IEnumerator LeaveToNextSequence()
        {
            _phase = Phase.Leaving;
            if (_player != null) _player.SetInputLocked(true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ObjectiveHUD.Hide();
            ObjectiveMarker.Hide();
            if (_drone != null) _drone.volume = droneVolume * 0.5f;

            EnsureFadeOverlay();
            const float duration = 1.2f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (_fadeImage != null) _fadeImage.color = new Color(0f, 0f, 0f, t / duration);
                yield return null;
            }
            if (_fadeImage != null) _fadeImage.color = Color.black;

            string scene = NextSceneFallback;
            string id = NextIdFallback;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(NextDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                id = def.miniGameId;
            }

            // Lala'nın kapısı Mabeyn avlusuna açılır; oradan harem kapısıyla Saklambaç'a (her kapı tek yere açılır).
            // Mabeyn sahnesi yoksa MabeynRoute doğrudan Saklambaç'a geçer (hub'a asla).
            MiniGames.MabeynWalk.MabeynRoute.Go(MiniGames.MabeynWalk.MabeynRoute.Lala, MiniGames.MabeynWalk.MabeynRoute.Harem,
                scene, id, MiniGames.MabeynWalk.MabeynRoute.Ch1Day);
        }

        private void EnsureFadeOverlay()
        {
            if (_fadeImage != null) return;
            GameObject canvasGo = new GameObject("TG_Fade_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;
            RectTransform root = canvasGo.GetComponent<RectTransform>();
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;
        }

        /// <summary>FirstPersonController duvarlarla çarpışmaz; odanın mesh collider'larına karşı kayarak çözülür.</summary>
        private void ResolvePlayerCollision()
        {
            if (_player == null) return;

            Vector3 cur = _player.transform.position;
            Vector3 move = cur - _lastPlayerPos;
            move.y = 0f;
            if (move.sqrMagnitude < 0.0000001f)
            {
                _lastPlayerPos = cur;
                return;
            }

            Vector3 pos = _lastPlayerPos;
            Vector3 remaining = move;
            for (int iter = 0; iter < 3; iter++)
            {
                float len = remaining.magnitude;
                if (len < 0.0001f) break;
                Vector3 dir = remaining / len;
                Vector3 origin = new Vector3(pos.x, cur.y + PlayerProbeHeight, pos.z);

                RaycastHit hit;
                if (Physics.SphereCast(origin, PlayerRadius, dir, out hit, len + 0.02f, ~0, QueryTriggerInteraction.Ignore))
                {
                    float travel = Mathf.Max(0f, hit.distance - 0.02f);
                    pos += dir * travel;
                    remaining -= dir * travel;
                    Vector3 n = hit.normal;
                    n.y = 0f;
                    if (n.sqrMagnitude > 0.0001f)
                    {
                        n.Normalize();
                        remaining -= Vector3.Dot(remaining, n) * n;
                    }
                }
                else
                {
                    pos += remaining;
                    remaining = Vector3.zero;
                    break;
                }
            }

            Vector3 resolved = new Vector3(pos.x, cur.y, pos.z);
            Vector3 delta = resolved - cur;
            if (delta.sqrMagnitude > 0.0000001f)
            {
                _player.transform.position = resolved;
                if (mainCamera != null) mainCamera.transform.position += delta;
            }
            _lastPlayerPos = resolved;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void SayLala(string line, float duration)
        {
            if (_hud == null) return;
            _hud.FeedbackTitleText.text = "Lala";
            _hud.FeedbackTitleText.color = LalaTitleColor;
            _hud.FeedbackSubtitleText.text = "\"" + line + "\"";
            _hud.FeedbackGroup.alpha = 1f;
            _feedbackTimer = Mathf.Max(1f, duration);
            _lalaTalkUntil = Time.time + Mathf.Max(1f, duration) * 0.85f;
        }

        private void UpdateFeedbackFade()
        {
            if (_lalaFelt != null) _lalaFelt.SetTalking(Time.time < _lalaTalkUntil && _feedbackTimer > 0f);
            if (_hud == null || _hud.FeedbackGroup == null) return;
            // Lala'nın satırı tam görünürken sol tık satırı geçer: hızla söner, bekleyen akış (WaitLine) devam eder.
            // (Ritim tellere klavye/pad ile basılır, gazel butonları UI'dır — sol tık oyun girdisi değil.)
            if (_feedbackTimer > 0.6f && DialogueInput.TryConsumeAdvance())
            {
                _feedbackTimer = 0.25f;
                _lalaTalkUntil = Time.time;   // satır geçildi: keçe Lala'nın konuşma jesti de biter
                _lineSkips++;
            }
            if (_feedbackTimer > 0f)
            {
                _feedbackTimer -= Time.deltaTime;
                if (_feedbackTimer < 0.6f)
                {
                    _hud.FeedbackGroup.alpha = Mathf.Clamp01(_feedbackTimer / 0.6f);
                }
            }
        }

        /// <summary>
        /// Lala satırının ekranda kalma beklemesi: <paramref name="seconds"/> kadar bekler; satır bu arada sol tıkla
        /// geçilirse (UpdateFeedbackFade tıkı tüketir) hemen biter.
        /// </summary>
        private IEnumerator WaitLine(float seconds)
        {
            int skips = _lineSkips;
            float t = 0f;
            while (t < seconds && _lineSkips == skips)
            {
                t += Time.deltaTime;
                yield return null;
            }
        }

        private void PlaySfx(string key, float volume)
        {
            if (_sfx == null) return;
            AudioClip clip = TrainingVisualUtils.GetProceduralSfx(key);
            if (clip != null)
            {
                _sfx.PlayOneShot(clip, volume);
            }
        }

        public void ReturnToMainWorld()
        {
            MiniGameSession.ReturnToHub();
        }
    }
}
