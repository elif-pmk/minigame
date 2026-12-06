using System.Collections;
using Game.Core;
using Game.Locations;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.PickpocketAndPlague
{
    public enum PickpocketPlagueAct
    {
        Act1_CrowdChase,
        Act2_IdentityAndVerdict,
        Act2B_CrowdReaction,
        Act3A_DoctorConsult,
        Act3B_ReliefDispatch,
        Act4_Summary
    }

    /// <summary>
    /// Yankesici Takibi ve Veba Salgını (Elif). Akış ve veriler aynı; sunum Yalın'ın oyunlarıyla aynı sade dilde:
    ///  1. Çarşı kalabalığında sarı külahlı yankesiciyi kovala (uzaklaşınca yavaşlar ve dönüp bakar; uzun sürerse bir sepete
    ///     takılır — kimse takılı kalmaz). [E] ile yakala.
    ///  2. Kısa kararma; meydan toplanır, kimliğini açıklarsın, halk eğilir. Altta ince seçenek şeridi: [1] [2] [3] hüküm.
    ///  2B. Biri destekler, biri karşı çıkar (iki ayrı ahali konuşur). Uzaktan tellal davulu → kararma, ara yazı: veba.
    ///  3A. Solgun, sisli, tütsü dumanlı veba mahallesi; üç hekim sırayla konuşur, [1] / [2] ile cevap verilir.
    ///  3B. Mahallede üç yardım yeri (fenerli direkler): aş kazanı, şifa çadırı, karantina hekim masası. [E] ile başlat:
    ///     ateş yanar, insanlar sıraya girer.
    ///  4. Sonuç paneli / puan / "Tekrar" yok: sakin tek satır ara yazı, ardından ana dünyaya dönüş.
    /// Girdi yalnızca <see cref="GameInput"/> üzerinden (klavye + oyun kolu).
    /// </summary>
    public class PickpocketPlagueManager : MonoBehaviour
    {
        [Header("Oyun Ayarları")]
        public float catchDistance = 2.8f;
        public float reliefInteractDistance = 3.8f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public PickpocketPlagueEnvironment environment;
        public Camera mainCamera;

        private const string DoctorHex = "9CC9C0";
        private const string CrowdHex = "E8C27A";

        private FirstPersonController _fpsPlayer;
        private AudioSource _audioSource;
        private PickpocketPlagueHud _hud;

        private Light _sun;
        private Light _fill;
        private Volume _postFx;
        private CameraClearFlags _origClearFlags;
        private Color _origBackground;

        // Oyun Durumu
        private PickpocketPlagueAct _act = PickpocketPlagueAct.Act1_CrowdChase;
        private VerdictOption[] _verdicts;
        private PlagueConsultIssue[] _consultations;
        private int _consultIndex;

        private string _chosenVerdictTitle = "";
        private int _publicSupport = 50;
        private int _publicOppose = 50;
        private int _plagueSeverity = 82;

        private bool[] _stationsDispatched = new bool[3];
        private int _dispatchedCount;
        private int _nearestStationIdx = -1;
        private float _chaseElapsed;
        private float _bumpCooldown;
        private bool _isTransitioning;
        private bool _awaitingVerdict;
        private bool _awaitingDoctor;
        private bool _chaseHintShown;
        private float _reliefIdle;

        private void Start()
        {
            BuildEnvironmentIfNeeded();
            SetupCameraAndPlayer();
            SetupAudio();
            SetupLighting();
            BuildHUD();

            MissionBriefing.Show(
                "YANKESİCİ TAKİBİ VE VEBA SALGINI",
                "Çarşı kalabalığında yankesiciyi yakala, halkın önünde hükmünü ver; ardından şehre düşen vebaya karşı hekimlerle tedbir al.",
                new[]
                {
                    "Yankesici kalabalığa karıştı: sarı külahlı, kısa kırmızı yelekli olan o. Shift ile koş, yaklaşınca [E] ile yakala.",
                    "Kimliğini açıkladıktan sonra [1], [2] ya da [3] ile hükmünü ver; meydanın iki ayrı sesini dinle.",
                    "Veba baş gösterince hekimlere [1] / [2] ile cevap ver; sonra mahalledeki üç yardım yerine (fenerli direkler) gidip [E] ile dağıtımı başlat."
                },
                "Yürü: WASD / Sol çubuk  •  Koş: Shift / L3  •  Bak: Fare / Sağ çubuk  •  Yakala, başlat: E / X  •  Karar: 1 2 3 / Yön tuşları  •  Çıkış: Tab / View");

            StartNewGame();
        }

        public void BuildEnvironmentIfNeeded()
        {
            if (environment == null) environment = FindAnyObjectByType<PickpocketPlagueEnvironment>();
            if (environment == null)
            {
                GameObject go = new GameObject("PickpocketPlagueEnvironment");
                go.transform.SetParent(transform, false);
                environment = go.AddComponent<PickpocketPlagueEnvironment>();
            }
            environment.BuildIfNeeded();
        }

        private void SetupCameraAndPlayer()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            mainCamera.fieldOfView = 62f;
            mainCamera.nearClipPlane = 0.05f;
            mainCamera.farClipPlane = 260f;
            _origClearFlags = mainCamera.clearFlags;
            _origBackground = mainCamera.backgroundColor;

            GameObject playerGo = new GameObject("FPS_ChasePlayer");
            _fpsPlayer = playerGo.AddComponent<FirstPersonController>();
            _fpsPlayer.walkSpeed = 4.2f;
            _fpsPlayer.sprintSpeed = 7.6f;
            _fpsPlayer.jumpVelocity = 0f;
            _fpsPlayer.worldBoundaryRadius = 500f;
        }

        private void SetupAudio()
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null) _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }

        private void SetupLighting()
        {
            _sun = RenderSettings.sun;
            if (_sun == null)
            {
                Light[] lights = FindObjectsByType<Light>();
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional) { _sun = lights[i]; break; }
                }
            }
            if (_sun == null)
            {
                GameObject sunGo = new GameObject("PP_Sun");
                _sun = sunGo.AddComponent<Light>();
                _sun.type = LightType.Directional;
            }
            _sun.shadowNormalBias = 0.4f;

            GameObject fillGo = new GameObject("PP_FillLight");
            fillGo.transform.SetParent(transform, false);
            _fill = fillGo.AddComponent<Light>();
            _fill.type = LightType.Directional;
            _fill.shadows = LightShadows.None;
        }

        private void BuildHUD()
        {
            _hud = new PickpocketPlagueHud();
            _hud.Build();
            ObjectiveHUD.TopOffset = 0f;
        }

        public void StartNewGame()
        {
            StopAllCoroutines();
            _isTransitioning = false;
            _awaitingVerdict = false;
            _awaitingDoctor = false;
            _hud.SetFadeImmediate(0f);
            _hud.HideCaption();
            _hud.HideChoices();

            _verdicts = PickpocketPlagueData.CreateVerdicts();
            _consultations = PickpocketPlagueData.CreatePlagueConsultations();
            _consultIndex = 0;

            _publicSupport = 50;
            _publicOppose = 50;
            _plagueSeverity = 82;
            _chaseElapsed = 0f;
            _chaseHintShown = false;
            _dispatchedCount = 0;
            for (int i = 0; i < _stationsDispatched.Length; i++) _stationsDispatched[i] = false;

            environment.ResetMarketChase();
            environment.ResetReliefMarkers();

            EnterAct1Chase();
        }

        // ------------------------------------------------------------------
        // 1. Kovalamaca
        // ------------------------------------------------------------------
        private void EnterAct1Chase()
        {
            _act = PickpocketPlagueAct.Act1_CrowdChase;
            SetAtmosphere(isPlague: false);
            environment.SetPlagueActive(false);

            _hud.HideSubtitle();
            _hud.SetPrompt(null);
            _hud.SetCrosshairVisible(true);

            _fpsPlayer.walkSpeed = 4.2f;
            _fpsPlayer.sprintSpeed = 7.6f;
            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, PickpocketPlagueEnvironment.MarketPlayerSpawn, 0f);

            ObjectiveHUD.Set("Yankesiciyi yakala", "Sarı külahlı olan — kalabalığa karıştı");
            _hud.ShowSubtitle(null, "Kalabalığın arasına karıştı. Altın keseyi bırakmadan onu yakalamalıyım.", 4.2f);
            SetControls();
        }

        private void UpdateAct1Chase(float dt)
        {
            _chaseElapsed += dt;
            if (_bumpCooldown > 0f) _bumpCooldown -= dt;

            // Zorluk düşer: yarım dakikadan sonra yankesici yorulur; uzun sürerse bir sepete takılır.
            environment.ThiefSpeedScale = Mathf.Lerp(1f, 0.72f, Mathf.InverseLerp(30f, 80f, _chaseElapsed));
            if (!_chaseHintShown && _chaseElapsed > 45f)
            {
                _chaseHintShown = true;
                _hud.ShowSubtitle(null, "Sarı külahı gözden kaçırmamalıyım… Koşarsam yetişirim.", 3.6f);
            }
            if (!environment.ThiefStumbled && _chaseElapsed > 90f)
            {
                environment.ThiefStumble();
                PlaySfx("crowd_bump", 0.6f);
                _hud.ShowSubtitle(null, "Bir sepete takılıp düştü — şimdi!", 3f);
            }

            Vector3 p = _fpsPlayer.transform.position;
            p.x = Mathf.Clamp(p.x, -15.5f, 15.5f);
            p.z = Mathf.Clamp(p.z, -15.5f, 15.5f);
            p = environment.ResolveObstacles(p, false);

            for (int i = 0; i < environment.Crowd.Count; i++)
            {
                Vector3 cPos = environment.Crowd[i].Transform.position;
                Vector2 diff = new Vector2(p.x - cPos.x, p.z - cPos.z);
                float d = diff.magnitude;
                if (d < 0.85f && d > 0.001f)
                {
                    Vector2 push = diff.normalized * (0.85f - d);
                    p.x += push.x;
                    p.z += push.y;
                    if (_bumpCooldown <= 0f)
                    {
                        _bumpCooldown = 0.6f;
                        PlaySfx("crowd_bump", 0.35f);
                    }
                }
            }
            _fpsPlayer.transform.position = p;

            float thiefDist = Vector2.Distance(
                new Vector2(p.x, p.z),
                new Vector2(environment.ThiefTransform.position.x, environment.ThiefTransform.position.z));

            if (thiefDist <= catchDistance)
            {
                _hud.SetPrompt(GameInput.Hint("[E]  Yankesiciyi yakala", "[X]  Yankesiciyi yakala"));
                if (GameInput.InteractPressed)
                {
                    StartCoroutine(VerdictRoutine());
                    return;
                }
            }
            else
            {
                _hud.SetPrompt(null);
            }

            string near = thiefDist < 5f ? "Hemen önünde" : (thiefDist < 11f ? "Yaklaşıyorsun" : "Kalabalığın içinde, uzakta");
            ObjectiveHUD.SetDetail("Sarı külahlı olan — " + near);
        }

        // ------------------------------------------------------------------
        // 2. Kimlik ve hüküm
        // ------------------------------------------------------------------
        private IEnumerator VerdictRoutine()
        {
            _act = PickpocketPlagueAct.Act2_IdentityAndVerdict;
            _isTransitioning = true;
            _fpsPlayer.SetInputLocked(true);
            _hud.SetPrompt(null);
            _hud.SetCrosshairVisible(false);
            PlaySfx("catch_thief", 0.9f);

            _hud.FadeTo(1f, 0.35f);
            yield return new WaitForSeconds(0.4f);

            environment.GatherCrowdForVerdict();
            environment.SetMarketAmbienceVolume(0.18f);
            mainCamera.transform.position = PickpocketPlagueEnvironment.VerdictAnchor + new Vector3(0f, 1.66f, -0.5f);
            mainCamera.transform.LookAt(new Vector3(0f, 1.1f, 2.2f));
            ObjectiveHUD.Set("Halkın önünde hüküm ver", "Kararın meydanı ikiye bölecek");

            _hud.FadeTo(0f, 0.7f);
            PlaySfx("crowd_gasp", 0.7f);
            yield return new WaitForSeconds(0.6f);

            _hud.ShowSubtitle(null, "Keseyi geri aldım. Kalabalık etrafıma toplandı; artık kim olduğumu söylemek zorundayım.", 4f);
            yield return new WaitForSeconds(4f);

            environment.CrowdBow();
            PlaySfx("crowd_hush", 0.6f);
            _hud.ShowSubtitle(null, "Bütün meydan gözlerini bana dikti. Yankesici hakkında hükmüm ne olacak?", 60f);
            yield return new WaitForSeconds(1.2f);

            string[] mains = new string[_verdicts.Length];
            string[] notes = new string[_verdicts.Length];
            for (int i = 0; i < _verdicts.Length; i++)
            {
                mains[i] = _verdicts[i].Title;
                notes[i] = _verdicts[i].Subtitle;
            }
            _hud.ShowChoices("Yankesici hakkında hükmün", mains, notes, OptionKeys(_verdicts.Length), ChooseVerdict);
            _awaitingVerdict = true;
            _isTransitioning = false;
        }

        public void ChooseVerdict(int index)
        {
            if (_act != PickpocketPlagueAct.Act2_IdentityAndVerdict || !_awaitingVerdict || MissionBriefing.BlocksInput) return;
            if (index < 0 || index >= _verdicts.Length) return;
            _awaitingVerdict = false;

            VerdictOption v = _verdicts[index];
            _chosenVerdictTitle = v.Title;
            _publicSupport = v.SupportPercent;
            _publicOppose = v.OpposePercent;

            _hud.HideChoices();
            _hud.HideSubtitle();
            PlaySfx("decision_knock", 0.8f);
            StartCoroutine(ReactionRoutine(v));
        }

        private IEnumerator ReactionRoutine(VerdictOption v)
        {
            _act = PickpocketPlagueAct.Act2B_CrowdReaction;
            _isTransitioning = true;
            ObjectiveHUD.Set("Meydanı dinle", v.Title);

            yield return new WaitForSeconds(0.8f);
            yield return SpeakCrowd(v.SupporterVoice, true);
            yield return SpeakCrowd(v.OpposerVoice, false);

            // Bir süre sonra… uzaktan tellal davulu: şehre veba düştü
            PlaySfx("plague_drum", 0.8f);
            ObjectiveHUD.Set("Saraya dön", "Şehirde veba baş gösterdi");
            _hud.FadeTo(1f, 1.4f);
            yield return new WaitForSeconds(1.5f);
            _hud.ShowCaption("Bir süre sonra…", "Şehirde veba baş gösterdi. Sarayda endişe büyüyor; hekimler seni bekliyor.");
            environment.SetPlagueActive(true);
            yield return new WaitForSeconds(3.8f);

            EnterAct3ADoctorConsultImmediate();
            _hud.HideCaption();
            yield return new WaitForSeconds(0.7f);
            _hud.FadeTo(0f, 1.6f);
            yield return new WaitForSeconds(1.2f);
            _isTransitioning = false;
            StartCoroutine(PresentConsult());
        }

        private IEnumerator SpeakCrowd(string voice, bool supporter)
        {
            SplitVoice(voice, out string speaker, out string line);
            PickpocketPlagueFigure figure = environment.CrowdVoice(supporter, speaker.Contains("Kadın"));
            if (figure != null) figure.TalkFor(3.6f);
            environment.FeltTalk(figure, 3.6f);
            _hud.ShowSubtitle(speaker, line, 4f, CrowdHex);
            yield return new WaitForSeconds(4.1f);
        }

        /// <summary>"Tüccar: \"…\"" biçimindeki veriyi konuşan ve söz olarak ayırır (veri değişmez).</summary>
        private static void SplitVoice(string voice, out string speaker, out string line)
        {
            speaker = string.Empty;
            line = voice ?? string.Empty;
            int colon = line.IndexOf(':');
            if (colon > 0 && colon < 40)
            {
                speaker = line.Substring(0, colon).Trim();
                line = line.Substring(colon + 1).Trim();
            }
        }

        // ------------------------------------------------------------------
        // 3A. Hekimler
        // ------------------------------------------------------------------
        private void EnterAct3ADoctorConsultImmediate()
        {
            _act = PickpocketPlagueAct.Act3A_DoctorConsult;
            SetAtmosphere(isPlague: true);

            mainCamera.transform.position = PickpocketPlagueEnvironment.PlagueDoctorCamPos;
            mainCamera.transform.LookAt(PickpocketPlagueEnvironment.PlagueDoctorLookTarget);

            _consultIndex = 0;
            ObjectiveHUD.Set("Hekimlerle salgını görüş", "Görüşme 1 / " + _consultations.Length);
            SetControls();
        }

        private IEnumerator PresentConsult()
        {
            PlagueConsultIssue c = _consultations[_consultIndex];
            PickpocketPlagueFigure doc = environment.DoctorFor(c.DoctorName);
            ObjectiveHUD.SetDetail("Görüşme " + (_consultIndex + 1) + " / " + _consultations.Length);

            if (doc != null)
            {
                yield return LookCamera(doc.transform.position + Vector3.up * 1.35f, 0.7f);
                doc.TalkFor(4.5f);
                environment.FeltTalk(doc, 4.5f);
            }
            PlaySfx("cough_" + (1 + (_consultIndex % 3)), 0.25f);
            _hud.ShowSubtitle(c.DoctorName, c.Body, 120f, DoctorHex);
            yield return new WaitForSeconds(1.4f);

            _hud.ShowChoices(TitleCase(c.Title),
                new[] { c.OptionA.Label, c.OptionB.Label },
                new[] { c.OptionA.Hint, c.OptionB.Hint },
                OptionKeys(2),
                i => ChooseDoctorOption(i == 0));
            _awaitingDoctor = true;
        }

        public void ChooseDoctorOption(bool choseA)
        {
            if (_act != PickpocketPlagueAct.Act3A_DoctorConsult || !_awaitingDoctor || MissionBriefing.BlocksInput) return;
            _awaitingDoctor = false;

            PlagueConsultIssue c = _consultations[_consultIndex];
            PlagueConsultOption opt = choseA ? c.OptionA : c.OptionB;

            _plagueSeverity = Mathf.Clamp(_plagueSeverity + opt.InfectionDelta, 10, 100);
            _publicSupport = Mathf.Clamp(_publicSupport + opt.SupportDelta, 0, 100);
            _publicOppose = 100 - _publicSupport;

            _hud.HideChoices();
            PlaySfx("decision_knock", 0.7f);
            PickpocketPlagueFigure doc = environment.DoctorFor(c.DoctorName);
            if (doc != null)
            {
                doc.Nod(0.9f);
                doc.TalkFor(3f);
                environment.FeltTalk(doc, 3f);
            }
            _hud.ShowSubtitle(c.DoctorName, opt.OutcomeText, 3.6f, DoctorHex);
            StartCoroutine(AfterConsultRoutine());
        }

        private IEnumerator AfterConsultRoutine()
        {
            yield return new WaitForSeconds(3.7f);
            _consultIndex++;
            if (_consultIndex < _consultations.Length)
            {
                StartCoroutine(PresentConsult());
            }
            else
            {
                StartCoroutine(EnterAct3BRoutine());
            }
        }

        private IEnumerator LookCamera(Vector3 target, float seconds)
        {
            Quaternion from = mainCamera.transform.rotation;
            Quaternion to = Quaternion.LookRotation(target - mainCamera.transform.position);
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                mainCamera.transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            mainCamera.transform.rotation = to;
        }

        // ------------------------------------------------------------------
        // 3B. Yardım yerleri
        // ------------------------------------------------------------------
        private IEnumerator EnterAct3BRoutine()
        {
            _isTransitioning = true;
            _hud.FadeTo(1f, 0.6f);
            yield return new WaitForSeconds(0.65f);

            _act = PickpocketPlagueAct.Act3B_ReliefDispatch;
            _hud.SetCrosshairVisible(true);
            _fpsPlayer.walkSpeed = 3.6f;
            _fpsPlayer.sprintSpeed = 6.2f;
            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, PickpocketPlagueEnvironment.PlaguePlayerSpawn, 0f);
            _reliefIdle = 0f;

            ObjectiveHUD.Set("Yiyecek ve ilaç dağıtımını başlat", "Fenerli üç yer  •  Başlayan: 0 / 3");
            SetControls();
            _hud.FadeTo(0f, 0.9f);
            yield return new WaitForSeconds(0.5f);
            _hud.ShowSubtitle(null, "Mahalledeki üç yardım yerine gidip aş ve ilaç dağıtımını bizzat başlatmalıyım.", 4.4f);
            _isTransitioning = false;
        }

        private void UpdateAct3BRelief(float dt)
        {
            Vector3 p = _fpsPlayer.transform.position;
            Vector3 c = PickpocketPlagueEnvironment.PlagueCenter;
            p.x = Mathf.Clamp(p.x, c.x - 14.2f, c.x + 14.2f);
            p.z = Mathf.Clamp(p.z, c.z - 13.2f, c.z + 12.2f);
            p = environment.ResolveObstacles(p, true);
            _fpsPlayer.transform.position = p;

            // Kimse takılı kalmasın: uzun süre bir şey başlatılmazsa yaklaşma mesafesi büyür ve iç ses yön gösterir.
            _reliefIdle += dt;
            float reach = reliefInteractDistance + Mathf.Lerp(0f, 1.8f, Mathf.InverseLerp(25f, 60f, _reliefIdle));

            _nearestStationIdx = -1;
            int nearestPending = -1;
            float best = reach;
            float bestAny = float.MaxValue;
            for (int i = 0; i < environment.ReliefStationPositions.Length; i++)
            {
                if (_stationsDispatched[i]) continue;
                float d = Vector2.Distance(
                    new Vector2(p.x, p.z),
                    new Vector2(environment.ReliefStationPositions[i].x, environment.ReliefStationPositions[i].z));
                if (d < bestAny)
                {
                    bestAny = d;
                    nearestPending = i;
                }
                if (d < best)
                {
                    best = d;
                    _nearestStationIdx = i;
                }
            }

            if (_reliefIdle > 40f && nearestPending >= 0 && !_hud.SubtitleVisible)
            {
                _reliefIdle = 26f;
                _hud.ShowSubtitle(null, "Fenerin yandığı yerde beni bekliyorlar: " + environment.ReliefStationNames[nearestPending] + ".", 4f);
            }

            if (_nearestStationIdx >= 0)
            {
                string name = environment.ReliefStationNames[_nearestStationIdx];
                _hud.SetPrompt(GameInput.Hint("[E]  " + name + " — dağıtımı başlat", "[X]  " + name + " — dağıtımı başlat"));
                if (GameInput.InteractPressed)
                {
                    DispatchReliefStation(_nearestStationIdx);
                }
            }
            else
            {
                _hud.SetPrompt(null);
            }
        }

        private void DispatchReliefStation(int idx)
        {
            _stationsDispatched[idx] = true;
            _dispatchedCount++;
            _reliefIdle = 0f;
            _plagueSeverity = Mathf.Clamp(_plagueSeverity - 12, 0, 100);
            _publicSupport = Mathf.Clamp(_publicSupport + 5, 0, 100);
            _publicOppose = 100 - _publicSupport;

            environment.MarkReliefStationDone(idx);
            _hud.SetPrompt(null);
            PlaySfx("dispatch_crate", 0.8f);
            ObjectiveHUD.SetDetail("Fenerli üç yer  •  Başlayan: " + _dispatchedCount + " / 3");

            string[] lines =
            {
                "Kazanın altı yakıldı; aş ve ekmek mahallelere taşınıyor.",
                "Şifa çadırında merhem ve otlar dağıtılmaya başladı.",
                "Karantina hekimi hasta haneleri deftere yazıyor; kapılar ayrılıyor."
            };
            _hud.ShowSubtitle(null, lines[Mathf.Clamp(idx, 0, lines.Length - 1)], 3.4f);

            if (_dispatchedCount >= _stationsDispatched.Length)
            {
                StartCoroutine(FinishRoutine());
            }
        }

        // ------------------------------------------------------------------
        // 4. Son
        // ------------------------------------------------------------------
        private IEnumerator FinishRoutine()
        {
            _act = PickpocketPlagueAct.Act4_Summary;
            _isTransitioning = true;
            yield return new WaitForSeconds(3.2f);

            _fpsPlayer.SetInputLocked(true);
            _hud.SetPrompt(null);
            _hud.SetCrosshairVisible(false);
            _hud.HideSubtitle();
            ObjectiveHUD.Hide();
            PlaySfx("end_tone", 0.7f);

            bool contained = _plagueSeverity <= 30;
            _hud.FadeTo(0.6f, 1.6f);
            yield return new WaitForSeconds(1.2f);
            _hud.ShowCaption(
                contained ? "Salgın kontrol altına alındı." : "Salgın güçlükle durduruldu.",
                "Kimliğini açıkladığın günden beri halk her kararını izliyor; salgın günlerindeki tutumun, tahtının kaderini belirledi.");
            yield return new WaitForSeconds(7f);

            _hud.HideCaption();
            _hud.FadeTo(1f, 1.4f);
            yield return new WaitForSeconds(1.6f);
            MiniGameSession.ReturnToHub();
        }

        // ------------------------------------------------------------------
        // Kare
        // ------------------------------------------------------------------
        private void Update()
        {
            if (MissionBriefing.BlocksInput) return;

            float dt = Time.deltaTime;
            if (_hud != null) _hud.Tick(dt);

            if (GameInput.ExitPressed)
            {
                MiniGameSession.ReturnToHub();
                return;
            }

            environment.UpdateMarketActors(dt, _fpsPlayer != null ? _fpsPlayer.transform.position : Vector3.zero);

            switch (_act)
            {
                case PickpocketPlagueAct.Act1_CrowdChase:
                    if (!_isTransitioning) UpdateAct1Chase(dt);
                    break;
                case PickpocketPlagueAct.Act2_IdentityAndVerdict:
                    if (_awaitingVerdict)
                    {
                        for (int i = 0; i < _verdicts.Length; i++)
                        {
                            if (GameInput.OptionPressed(i)) { ChooseVerdict(i); break; }
                        }
                    }
                    break;
                case PickpocketPlagueAct.Act3A_DoctorConsult:
                    if (_awaitingDoctor)
                    {
                        if (GameInput.OptionPressed(0)) ChooseDoctorOption(true);
                        else if (GameInput.OptionPressed(1)) ChooseDoctorOption(false);
                    }
                    break;
                case PickpocketPlagueAct.Act3B_ReliefDispatch:
                    if (!_isTransitioning) UpdateAct3BRelief(dt);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Atmosfer
        // ------------------------------------------------------------------
        private void SetAtmosphere(bool isPlague)
        {
            if (_postFx != null)
            {
                Destroy(_postFx.gameObject);
                _postFx = null;
            }

            if (!isPlague)
            {
                // Çarşı: kuşluk vakti, sıcak ve canlı (Yalın'ın gün saati tablosundan)
                StoryTimeOfDay.Preset p = StoryTimeOfDay.Get(StoryTimeOfDay.Stage.MidMorning);
                StoryTimeOfDay.Apply(_sun, p, 0f);
                StoryTimeOfDay.ApplyFog(p, 1.4f);
                ApplyFill(p, 1.2f);
                mainCamera.clearFlags = _origClearFlags;
                mainCamera.backgroundColor = _origBackground;
                StoryTimeOfDay.ApplyBackground(mainCamera, p);
                _postFx = StoryTimeOfDay.ApplyPostFx(mainCamera, p);
            }
            else
            {
                // Veba: bulutlu, alçak ve solgun ışık; yoğun yeşilimsi-gri sis; renkler çekilmiş, kenarlar koyu
                StoryTimeOfDay.Preset p = StoryTimeOfDay.Get(StoryTimeOfDay.Stage.LateAfternoon);
                p.Elevation = 24f;
                p.Azimuth = 230f;
                p.SunColor = new Color(0.86f, 0.85f, 0.76f);
                p.SunIntensity = 0.55f;
                p.ShadowStrength = 0.4f;
                p.Ambient = new Color(0.36f, 0.37f, 0.33f);
                p.SkyBoost = 1.25f;
                p.GroundScale = 0.5f;
                p.FillColor = new Color(0.70f, 0.74f, 0.70f);
                p.FillIntensity = 0.18f;
                p.FogColor = new Color(0.50f, 0.51f, 0.45f);
                p.FogDensity = 0.034f;
                p.SkyColor = new Color(0.52f, 0.53f, 0.49f);
                StoryTimeOfDay.Apply(_sun, p, 0f);
                ApplyFill(p, 1f);
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = p.SkyColor;
                _postFx = LocationAtmosphere.ApplyPostFx(mainCamera, new LocationAtmosphere.PostFx
                {
                    Bloom = 0.35f,
                    BloomThreshold = 1.0f,
                    Vignette = 0.34f,
                    Exposure = 0.0f,
                    Contrast = 6f,
                    Saturation = -38f,
                    Tint = new Color(0.94f, 0.97f, 0.90f, 1f)
                });
            }
            // keçe diorama: katmanlı keçe gök, gökle aynı tonda sis, yumuşak gölge, keçe post-process
            if (environment != null) environment.ApplyFeltAtmosphere(isPlague, _postFx, _sun);
        }

        private void ApplyFill(StoryTimeOfDay.Preset p, float scale)
        {
            if (_fill == null) return;
            _fill.transform.rotation = Quaternion.Euler(35f, p.Azimuth + 25f, 0f);
            StoryTimeOfDay.ApplyFill(_fill, p, scale);
        }

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------
        private void SetControls()
        {
            string kb;
            string pad;
            switch (_act)
            {
                case PickpocketPlagueAct.Act1_CrowdChase:
                    kb = "WASD: Yürü  •  Shift: Koş  •  Fare: Bak  •  E: Yakala  •  H: Nasıl oynanır  •  Tab: Çıkış";
                    pad = "Sol çubuk: Yürü  •  L3 / B: Koş  •  Sağ çubuk: Bak  •  X: Yakala  •  Menu: Nasıl oynanır  •  View: Çıkış";
                    break;
                case PickpocketPlagueAct.Act3B_ReliefDispatch:
                    kb = "WASD: Yürü  •  Shift: Koş  •  Fare: Bak  •  E: Dağıtımı başlat  •  H: Nasıl oynanır  •  Tab: Çıkış";
                    pad = "Sol çubuk: Yürü  •  L3 / B: Koş  •  Sağ çubuk: Bak  •  X: Dağıtımı başlat  •  Menu: Nasıl oynanır  •  View: Çıkış";
                    break;
                default:
                    kb = "1 / 2 / 3 ya da fare: Seç  •  H: Nasıl oynanır  •  Tab: Çıkış";
                    pad = "Yön tuşları: Seç  •  Menu: Nasıl oynanır  •  View: Çıkış";
                    break;
            }
            _hud.SetControlsHint(GameInput.Hint(kb, pad));
        }

        private static string[] OptionKeys(int n)
        {
            string[] pad = { "[Yukarı]", "[Sağ]", "[Aşağı]", "[Sol]" };
            string[] keys = new string[n];
            for (int i = 0; i < n; i++) keys[i] = GameInput.Hint("[" + (i + 1) + "]", pad[i]);
            return keys;
        }

        /// <summary>"KARANTİNA TEDBİRİ" → "Karantina tedbiri" (Türkçe büyük/küçük harf kurallarıyla).</summary>
        private static string TitleCase(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            // Kültür tablosuna güvenmeden: I → ı, İ → i, gerisi değişmez kurallı küçük harf.
            string lower = s.Replace('I', 'ı').Replace('İ', 'i').ToLowerInvariant();
            char first = lower[0];
            string head = first == 'i' ? "İ" : first == 'ı' ? "I" : char.ToUpperInvariant(first).ToString();
            return head + lower.Substring(1);
        }

        private void PlaySfx(string key, float volume)
        {
            if (_audioSource == null) return;
            AudioClip clip = PickpocketPlagueAudio.GetClip(key);
            if (clip != null) _audioSource.PlayOneShot(clip, volume);
        }
    }
}
