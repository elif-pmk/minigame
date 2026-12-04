using System.Collections;
using System.Collections.Generic;
using System.Text;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniGames.TamburGazel
{
    /// <summary>
    /// TAMBUR VE GAZEL — Lala'nın dershanesinde akşam faslı.
    /// Perde 1: Tambur (ritim oyunu; zorlanınca kolaylaşır, gerekirse geçilir).
    /// Perde 2: Gazel (tamamen isteğe bağlı; puan yok, yalnızca Lala'nın yorumu değişir).
    /// Sonuç: "saray fısıltısı" + itibar; PlayerPrefs'e yazılır, ardından ana dünyaya dönülür.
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
            Result
        }

        private static readonly Color LalaTitleColor = new Color(0.98f, 0.82f, 0.48f, 1f);

        private Phase _phase = Phase.Intro;
        private LalaStudyEnvironment _env;
        private LalaFigure _lala;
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

        private string _rhythmHintKey;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------
        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            BuildEnvironment();
            SetupCamera();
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
            mainCamera.backgroundColor = LalaStudyEnvironment.DuskSkyColor;
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.farClipPlane = 200f;
            mainCamera.fieldOfView = musicFov;
            mainCamera.transform.SetPositionAndRotation(_musicEye, _musicLookRot);
            Game.Locations.LocationAtmosphere.ApplyPostFx(mainCamera, Game.Locations.LocationAtmosphere.PostFx.Warm);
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

            _hud.ScoreText.text = "Akşam Faslı";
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
                "Akşam faslı: Lala dem tutuyor, sen tamburla ona eşlik edeceksin.",
                new[]
                {
                    "Notalar tellerden aşağı akar; vuruş çizgisine geldiklerinde o telin tuşuna bas.",
                    "Zorlanırsan dert etme: melodi koparsa parça her seferinde daha yavaş ve kolay başlar, istersen geçebilirsin.",
                    "Sonra yazı rahlesine geçersin. Gazel tamamen isteğe bağlı: istersen boşluklara kelime seç, istersen geç. Puan yok, yalnızca Lala'nın yorumu değişir."
                },
                GameInput.Hint(
                    "Tellere bas: D F J K  •  Baştan al: R  •  Gazelde kelime: 1-4 / fare, geç: G  •  Çıkış: Tab",
                    "Tellere bas: LT LB RB RT  •  Baştan al: Y  •  Gazelde kelime: yön tuşları, geç: B  •  Çıkış: View"));

            SayLala("Akşam faslı, şehzadem. Hicaz'dan bir taksim geçelim.", 3.4f);
            _lala.Nod();
            yield return new WaitForSeconds(3.0f);

            SayLala(GameInput.Hint(
                "Ben dem tutarım, sen tellere bas. D, F, J, K — notayı çizgide yakala.",
                "Ben dem tutarım, sen tellere bas. LT, LB, RB, RT — notayı çizgide yakala."), 4.2f);
            _lala.Nod(0.7f);
            yield return new WaitForSeconds(1.4f);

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
            yield return new WaitForSeconds(1.2f);
            _rhythm.SetVisible(false);
            yield return new WaitForSeconds(2.4f);

            SayLala("Şimdi istersen kalemi al. Gönlünde ne varsa kağıda dök — dökmezsen de olur.", 3.4f);
            yield return new WaitForSeconds(1.0f);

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
            yield return new WaitForSeconds(3.2f);

            ShowResult(result);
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

        private void ShowResult(GazelMoodResult result)
        {
            _phase = Phase.Result;
            ObjectiveHUD.Hide();
            _hud.ControlsHintText.text = GameInput.Hint(
                "Enter: Ana Dünyaya Dön  •  R: Gazeli Yeniden Yaz  •  Tab: Çıkış",
                "A: Ana Dünyaya Dön  •  Y: Gazeli Yeniden Yaz  •  View: Çıkış");
            _hud.FeedbackGroup.alpha = 0f;
            _feedbackTimer = 0f;

            Color moodTint = Color.Lerp(result.Color, Color.white, 0.5f);
            _hud.SummaryTitleText.text = "SARAY FISILTISI";
            _hud.SummaryScoreText.text = "Gazelin havası: " + result.MoodName;
            _hud.SummaryScoreText.color = moodTint;

            StringBuilder sb = new StringBuilder();
            sb.Append("<i>").Append(result.Whisper).Append("</i>\n\n");

            IReadOnlyList<GazelOption> chosen = _gazel.ChosenOptions;
            if (chosen.Count > 0)
            {
                sb.Append("Kelimeler: ");
                for (int i = 0; i < chosen.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(Color.Lerp(GazelData.MoodColor(chosen[i].Mood), Color.white, 0.45f)))
                      .Append('>').Append(chosen[i].Word).Append("</color>");
                }
                sb.Append('\n');
            }
            else
            {
                sb.Append("Kâğıt boş kaldı.\n");
            }

            sb.Append("Saraydaki adın: <b>").Append(result.Reputation).Append("</b>");
            if (_hasRhythmResult)
            {
                sb.Append("   •   Tambur: ")
                  .Append(_rhythmResult.Skipped ? "Lala'yla birlikte çalındı" : "fasıl tamamlandı");
            }
            sb.Append("\n\n");

            sb.Append("<color=#E8C98A><b>Lala:</b></color> \"").Append(result.LalaFinalLine).Append("\"");

            _hud.SummaryDetailsText.text = sb.ToString();
            _hud.SummaryPanel.SetActive(true);
            if (_lala != null) _lala.Nod(1.2f);
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------
        private void Update()
        {
            HandleGlobalShortcuts();
            UpdateFeedbackFade();
            UpdateTamburWobble();
            if (_phase == Phase.Rhythm) UpdateRhythmControlsHint();
        }

        private void LateUpdate()
        {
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
                else if (_phase == Phase.Result)
                {
                    ReturnToMainWorld();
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
                case Phase.Result:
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
        private void SayLala(string line, float duration)
        {
            if (_hud == null) return;
            _hud.FeedbackTitleText.text = "Lala";
            _hud.FeedbackTitleText.color = LalaTitleColor;
            _hud.FeedbackSubtitleText.text = "\"" + line + "\"";
            _hud.FeedbackGroup.alpha = 1f;
            _feedbackTimer = Mathf.Max(1f, duration);
        }

        private void UpdateFeedbackFade()
        {
            if (_hud == null || _hud.FeedbackGroup == null) return;
            if (_feedbackTimer > 0f)
            {
                _feedbackTimer -= Time.deltaTime;
                if (_feedbackTimer < 0.6f)
                {
                    _hud.FeedbackGroup.alpha = Mathf.Clamp01(_feedbackTimer / 0.6f);
                }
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
