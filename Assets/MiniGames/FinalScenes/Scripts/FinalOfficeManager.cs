using System.Collections;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// Final Sahnesi ("600 yıl sonra...") yöneticisi.
    /// Akış:
    ///   1. "600 yıl sonra..." geçiş kartı.
    ///   2. Modern plaza ofisi: kahramanın kişiselleştirilmiş masasını keşfet (fok biblosu, tahta at,
    ///      şiir defteri, çiftlik fotoğrafı, kulaklık, kardeşin çizimi / pano, soğumuş kahve) ve [E] ile otur.
    ///   3. Müdür gelir, plaza jargonuyla angarya işi kitler ve gider.
    ///   4. Monitörde bitmeyen plaza soruları çıkar; her soruyu işaretledikten sonra ekranda sevgili
    ///      ("sinemaya gidelim"), anne ("eczaneden ilaç"), kardeş ("okuldan al"), baba ve iş bildirimleri yığılır.
    ///   5. Tam dorukta her şey bıçak gibi kesilir; ofis kararır.
    ///   6. Gayipten gelen soru: "Şu an ne yapıyorsun?" (4 şık).
    ///   7. Hangi şık seçilirse seçilsin: "Peki bunu neden yapıyorsun?" ve sahne biter.
    /// </summary>
    public class FinalOfficeManager : MonoBehaviour
    {
        public const string PrefsCompletedKey = "final_office_completed";
        public const string PrefsAnswerKey = "final_office_answer";

        private enum State
        {
            Intro,
            FreeExplore,
            SittingDown,
            ManagerVisit,
            CorporateQuestions,
            VoidMoment,
            Ended
        }

        private enum LookTarget
        {
            None,
            Desk,
            Seal,
            WoodenHorse,
            Notebook,
            PhotoFrame,
            Headphones,
            Pinboard,
            Coffee,
            Window,
            Clock
        }

        [Header("Oyuncu (Yetişkin Ofis Çalışanı)")]
        public float eyeHeight = 1.66f;
        public float walkSpeed = 2.8f;
        public float sprintSpeed = 4.2f;
        public float interactDistance = 2.5f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        private FinalOfficeEnvironment _env;
        private FinalOfficeHud _hud;
        private FinalOfficeAudio _audio;
        private OfficeManagerFigure _manager;
        private FeltCharacterView _managerFelt;   // keçe müdür (Ofis rig)
        private FirstPersonController _player;

        private State _state = State.Intro;
        private LookTarget _looked = LookTarget.None;
        private Vector3 _lastPlayerPos;
        private const float PlayerRadius = 0.28f;
        private const float PlayerProbeHeight = 0.65f;

        private bool _inspectBusy;
        private bool _seatedTriggered;
        private bool _leaving;
        private int _pendingChoice = -1;

        private void Start()
        {
            _env = gameObject.AddComponent<FinalOfficeEnvironment>();
            _env.Build();

            _audio = gameObject.GetComponent<FinalOfficeAudio>();
            if (_audio == null) _audio = gameObject.AddComponent<FinalOfficeAudio>();
            _audio.Initialize();
            _audio.ConfigureSpatial(_env.TypingSoundPoints, _env.RingingPhonePos);

            SetupCamera();
            SetupPlayer();

            _hud = new FinalOfficeHud();
            _hud.Build();
            _hud.SetFadeImmediate(1f);
            _hud.SetGameplayUiVisible(false);

            StartCoroutine(FlowRoutine());
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ObjectiveHUD.Hide();
        }

        private void SetupCamera()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = FinalOfficeEnvironment.SkyBackdropColor;
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.fieldOfView = 66f;

            // Keçe plaza: soğukluğu ışık ve palet taşır, post-process değil. Keçe renkleri boyalı yündür; doygunluğu
            // fazla kırınca keçe gri karton gibi görünür, kontrast yükselince lif dokusu sertleşir. Bu yüzden doygunluk
            // hafif, kontrast düşük; biraz daha belirgin vinyet sahneye "kutudaki diorama" hissi verir.
            LocationAtmosphere.PostFx coldPlaza = new LocationAtmosphere.PostFx
            {
                Bloom = 0.25f,
                BloomThreshold = 1.0f,
                Vignette = 0.26f,
                Exposure = 0.08f,
                Contrast = 3f,
                Saturation = -6f,
                Tint = new Color(0.96f, 0.985f, 1f, 1f)
            };
            LocationAtmosphere.ApplyPostFx(mainCamera, coldPlaza);
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("FO_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = 0f;
            _player.headBobAmount = 0.032f;
            _player.headSwayAmount = 0.028f;

            Vector3 toDesk = _env.DeskInteractPoint - _env.PlayerSpawn;
            toDesk.y = 0f;
            float yaw = toDesk.sqrMagnitude > 0.01f ? Mathf.Atan2(toDesk.x, toDesk.z) * Mathf.Rad2Deg : 0f;
            _player.Initialize(mainCamera, _env.PlayerSpawn, yaw);
            _lastPlayerPos = _player.transform.position;
            LockPlayer(true);
        }

        // ------------------------------------------------------------------
        // Ana Akış
        // ------------------------------------------------------------------

        private IEnumerator FlowRoutine()
        {
            // 1) Zaman atlaması: "600 yıl sonra..."
            ObjectiveHUD.Hide();
            yield return new WaitForSeconds(0.55f);
            _hud.ShowCard(FinalOfficeDialogueData.TimeJumpTitle, FinalOfficeDialogueData.TimeJumpSubtitle, 1.2f);
            yield return new WaitForSeconds(3.1f);
            _hud.HideCard(1.0f);
            yield return new WaitForSeconds(1.1f);

            // 2) Plaza ofisine açılış
            _audio.StartOfficeAmbience();
            _hud.FadeTo(0f, 1.4f);
            yield return new WaitForSeconds(0.9f);

            _state = State.FreeExplore;
            LockPlayer(false);
            _hud.SetGameplayUiVisible(true);
            MissionBriefing.Show(
                "FİNAL — 600 YIL SONRA",
                "Akşamüstü, bir plaza katı. Mesai bitti ama kimse kalkmıyor. Masan seni bekliyor.",
                new[]
                {
                    "İstersen önce masandaki eşyalara bak: fok biblosu, tahta at, defter, fotoğraf, pano, kahve.",
                    "Hazır olunca monitöre bak ve E / X ile otur.",
                    "Ekrandaki soruları 1-4 tuşlarıyla, fareyle ya da yön tuşlarıyla yanıtla."
                },
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  E / X: Etkileşim  •  1-4 / Yön tuşları: Yanıt  •  Tab / View: Çıkış");
            ObjectiveHUD.Set(
                "Masana geç",
                "Bilgisayara bakıp " + GameInput.Hint("[E]", "[X]") + " ile otur.\nİstersen önce masandaki kişisel eşyalarına göz at.");

            while (!_seatedTriggered)
            {
                yield return null;
            }

            // 3) Masaya yumuşak kamera geçişi
            yield return SitAtDeskRoutine();

            // 4) Müdür gelir ve angarya işi kitler
            yield return ManagerVisitRoutine();

            // 5) Bitmeyen plaza soruları + her sorudan sonra yağan ailevi sıkıntılar ve iş bildirimleri
            yield return CorporateQuestionsRoutine();

            // 6) Kesilme + Gayipten gelen soru + "Peki bunu neden yapıyorsun?" + Bitiş
            yield return VoidFinaleRoutine();
        }

        private IEnumerator SitAtDeskRoutine()
        {
            _state = State.SittingDown;
            LockPlayer(true);
            _hud.SetGameplayUiVisible(false);
            _hud.HideSubtitle();
            _audio.PlayChairSit();

            Transform cam = mainCamera.transform;
            Vector3 fromPos = cam.position;
            Quaternion fromRot = cam.rotation;

            Vector3 lookTarget = _env.MonitorLookPoint + new Vector3(-0.08f, -0.02f, 0f);
            Quaternion toRot = Quaternion.LookRotation((lookTarget - _env.SeatedEyePos).normalized, Vector3.up);
            yield return MoveCamera(fromPos, fromRot, _env.SeatedEyePos, toRot, 1.15f);
            yield return new WaitForSeconds(0.45f);
        }

        private IEnumerator ManagerVisitRoutine()
        {
            _state = State.ManagerVisit;
            ObjectiveHUD.Set("Müdürü dinle", "Masanın yanına yaklaşıyor.");

            _manager = OfficeManagerFigure.Create(transform, _env.ManagerSpawnPos, _env.ManagerWaypointPos);
            _manager.Footstep = p => _audio.PlayFootstep(p);
            // keçe müdür: Ofis rig'i (baş ~1.80 m); kupa ve tablet kostüm parçası sayılıp gizlenir. Akşam floresanı → hafif loş.
            _managerFelt = FeltCharacters.Attach(_manager.transform, FeltCharacterId.Ofis, 1.80f);
            if (_managerFelt != null) _managerFelt.SetBrightness(0.85f);

            yield return _manager.WalkTo(_env.ManagerWaypointPos, 1.85f);

            Vector3 managerHeadLook = _env.ManagerStopPos + Vector3.up * 1.56f;
            Quaternion lookMgr = Quaternion.LookRotation((managerHeadLook - _env.SeatedEyePos).normalized, Vector3.up);
            Coroutine camTurn = StartCoroutine(MoveCamera(
                mainCamera.transform.position, mainCamera.transform.rotation,
                _env.SeatedEyePos, lookMgr, 1.1f));

            yield return _manager.WalkTo(_env.ManagerStopPos, 1.45f);
            yield return _manager.TurnToPoint(_env.SeatedEyePos, 0.4f);
            yield return camTurn;

            _manager.SetTalking(true);
            if (_managerFelt != null) _managerFelt.SetTalking(true);
            string skipHint = GameInput.Hint("[Enter / Tıkla] Devam", "[A] Devam");

            ManagerLine[] lines = FinalOfficeDialogueData.ManagerLines;
            for (int i = 0; i < lines.Length; i++)
            {
                ManagerLine line = lines[i];
                _hud.ShowSubtitle(FinalOfficeDialogueData.SpeakerManager + line.Text, line.Duration + 0.5f, skipHint);
                if (line.DarkenVignette)
                {
                    _hud.SetVignette(0.32f, 1.6f);
                }

                yield return WaitForDialogueLine(line.Duration);
            }

            _manager.SetTalking(false);
            if (_managerFelt != null) _managerFelt.SetTalking(false);
            _hud.HideSubtitle();
            yield return new WaitForSeconds(0.35f);

            StartCoroutine(ManagerLeaveRoutine());
            Quaternion backToMonitor = Quaternion.LookRotation(
                (_env.MonitorLookPoint - _env.SeatedEyePos).normalized, Vector3.up);
            yield return MoveCamera(
                mainCamera.transform.position, mainCamera.transform.rotation,
                _env.SeatedEyePos, backToMonitor, 1.0f);
            yield return new WaitForSeconds(0.35f);
        }

        private IEnumerator ManagerLeaveRoutine()
        {
            if (_manager == null) yield break;
            yield return _manager.WalkTo(_env.ManagerWaypointPos, 1.5f);
            yield return _manager.WalkTo(_env.ManagerSpawnPos, 1.8f);
            if (_manager != null) Destroy(_manager.gameObject);
        }

        private IEnumerator CorporateQuestionsRoutine()
        {
            _state = State.CorporateQuestions;
            ObjectiveHUD.Set("İşi yetiştir", "Ekrandaki kurumsal bildirimleri yanıtla.");
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Bildirimler iki yığında birikir: solda telefon (aile), sağda masaüstü (iş). Konumları HUD belirler.
            int pushed = 0;
            CorporateQuestion[] questions = FinalOfficeDialogueData.CorporateQuestions;
            for (int q = 0; q < questions.Length; q++)
            {
                float k = (float)q / (questions.Length - 1);
                _pendingChoice = -1;
                bool shake = q >= 2;
                _audio.PlayNotification(1f + q * 0.04f);
                _hud.ShowCorporateQuestion(questions[q], idx => _pendingChoice = idx, shake, q);

                _hud.SetVignette(Mathf.Lerp(0.25f, 0.7f, k), 0.9f);
                // Ofisin öbür masalarından gelen uzak pingler her soruda sıklaşır
                _audio.SetPressure(Mathf.Lerp(0.15f, 0.8f, k));

                while (_pendingChoice < 0)
                {
                    yield return null;
                }

                // Gönderildi işaretini bir an görsün
                yield return new WaitForSeconds(0.3f);

                // İşaretlenen sorudan hemen sonra ailevi sıkıntılar + iş bildirimleri düşer; aralar giderek kısalır
                NotificationToast[] toasts = questions[q].AfterAnswerToasts;
                if (toasts != null && toasts.Length > 0)
                {
                    float gap = Mathf.Lerp(0.75f, 0.45f, k);
                    for (int t = 0; t < toasts.Length; t++)
                    {
                        _hud.PushNotification(toasts[t]);
                        _audio.PlayToast(toasts[t].Kind, 1f + (pushed % 4) * 0.03f);
                        pushed++;
                        yield return new WaitForSeconds(t < toasts.Length - 1 ? gap : gap + 0.5f);
                    }
                }
                else
                {
                    yield return new WaitForSeconds(0.35f);
                }
            }

            // Son taşma: kardeş, anne vazgeçerken müdür yeni toplantı ekler... pingler artık neredeyse üst üste
            _hud.SetVignette(0.9f, 1.0f);
            _audio.SetPressure(1f);
            NotificationToast[] finalToasts = FinalOfficeDialogueData.FinalOverloadToasts;
            for (int i = 0; i < finalToasts.Length; i++)
            {
                _hud.PushNotification(finalToasts[i]);
                _audio.PlayToast(finalToasts[i].Kind, 1.04f + i * 0.03f);
                yield return new WaitForSeconds(Mathf.Lerp(0.6f, 0.4f, (float)i / Mathf.Max(1, finalToasts.Length - 1)));
            }

            // Oyuncunun son mesajları okuyabilmesi için kısa ama ağır bir an (pingler sürüyor)
            yield return new WaitForSeconds(2.2f);
        }

        private IEnumerator VoidFinaleRoutine()
        {
            _state = State.VoidMoment;

            // ANİ KESİLME — bütün kurumsal gürültü, bildirimler ve ışıklar bıçak gibi kesilir
            _hud.HideCorporateQuestion();
            _hud.ClearSpamToasts();
            _hud.HideSubtitle();
            _hud.SetVignette(0f, 0f);
            ObjectiveHUD.Hide();

            _env.SetLightsLevel(0f, 0f);
            if (mainCamera != null) mainCamera.backgroundColor = Color.black;
            _hud.SetFadeImmediate(0.94f);
            _audio.PlayBlackoutCut();
            HideHelpButton();

            // Bir süre hiçbir şey: sessizlik ve karanlık
            yield return new WaitForSeconds(2.4f);

            // Gayipten gelen soru: "Şu an ne yapıyorsun?"
            _audio.PlayVoidQuestion();
            yield return FadeAction(a => _hud.SetVoidQuestionAlpha(a), 0f, 1f, 1.4f);
            yield return new WaitForSeconds(0.95f);

            // 4 şık belirir: Oyun oynuyorum / Emin değilim / Çalışıyorum / Çalışmaya çalışıyorum
            _pendingChoice = -1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _hud.EnableVoidOptions(idx => _pendingChoice = idx);
            yield return FadeAction(a => _hud.SetVoidOptionsAlpha(a), 0f, 1f, 1.1f);

            while (_pendingChoice < 0)
            {
                yield return null;
            }

            string chosenText = (_pendingChoice >= 0 && _pendingChoice < FinalOfficeDialogueData.VoidOptions.Length)
                ? FinalOfficeDialogueData.VoidOptions[_pendingChoice]
                : "";

            yield return new WaitForSeconds(0.35f);
            StartCoroutine(FadeAction(a => _hud.SetVoidOptionsAlpha(a), 1f, 0f, 0.85f));
            yield return FadeAction(a => _hud.SetVoidQuestionAlpha(a), 1f, 0f, 1.0f);
            _hud.FadeTo(1f, 0.9f);
            yield return new WaitForSeconds(1.65f);

            // Son vuruş: "Peki bunu neden yapıyorsun?"
            _audio.PlayVoidPunchline();
            yield return FadeAction(a => _hud.SetPunchlineAlpha(a), 0f, 1f, 1.5f);
            yield return new WaitForSeconds(4.6f);
            yield return FadeAction(a => _hud.SetPunchlineAlpha(a), 1f, 0f, 1.8f);
            yield return new WaitForSeconds(1.1f);

            PlayerPrefs.SetInt(PrefsCompletedKey, 1);
            PlayerPrefs.SetString(PrefsAnswerKey, chosenText);
            PlayerPrefs.Save();

            _state = State.Ended;
            yield return FadeAction(a => _hud.SetEndAlpha(a), 0f, 1f, 1.3f);
        }

        // ------------------------------------------------------------------
        // Update & Etkileşim
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_hud != null) _hud.Tick(dt);
            if (_leaving) return;

            if (GameInput.ExitPressed && !MissionBriefing.IsOpen)
            {
                LeaveToHub();
                return;
            }

            if (_state == State.FreeExplore)
            {
                UpdateExplorationInteraction();
            }
            else if (_state == State.CorporateQuestions && _hud.IsCorporateQuestionActive)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (GameInput.OptionPressed(i))
                    {
                        _hud.SelectCorporateOption(i);
                        break;
                    }
                }
            }
            else if (_state == State.VoidMoment && _hud.IsVoidOptionsActive)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (GameInput.OptionPressed(i))
                    {
                        _hud.SelectVoidOption(i);
                        break;
                    }
                }
            }
            else if (_state == State.Ended)
            {
                if (GameInput.ConfirmPressed || WasLeftClicked())
                {
                    LeaveToHub();
                }
            }
        }

        private void LateUpdate()
        {
            if (_state == State.FreeExplore)
            {
                ResolvePlayerCollision();
            }
        }

        private void UpdateExplorationInteraction()
        {
            _looked = _inspectBusy ? LookTarget.None : FindLookTarget();
            if (_looked == LookTarget.None)
            {
                _hud.SetPrompt(null);
                return;
            }

            _hud.SetPrompt(PromptFor(_looked));
            if (!GameInput.InteractPressed || MissionBriefing.BlocksInput) return;

            switch (_looked)
            {
                case LookTarget.Desk:
                    _seatedTriggered = true;
                    break;
                case LookTarget.Seal:
                    StartCoroutine(InspectSealRoutine());
                    break;
                case LookTarget.WoodenHorse:
                    StartCoroutine(InspectWoodenHorseRoutine());
                    break;
                case LookTarget.Notebook:
                    StartCoroutine(ShowThoughtRoutine(FinalOfficeDialogueData.GetNotebookThought(), 5.0f));
                    break;
                case LookTarget.PhotoFrame:
                    StartCoroutine(ShowThoughtRoutine(FinalOfficeDialogueData.GetPhotoThought(), 5.0f));
                    break;
                case LookTarget.Headphones:
                    StartCoroutine(ShowThoughtRoutine(FinalOfficeDialogueData.GetHeadphonesThought(), 4.8f));
                    break;
                case LookTarget.Pinboard:
                    StartCoroutine(ShowThoughtRoutine(FinalOfficeDialogueData.GetPinboardThought(), 5.2f));
                    break;
                case LookTarget.Coffee:
                    StartCoroutine(ShowThoughtRoutine(FinalOfficeDialogueData.GetCoffeeThought(), 4.8f));
                    break;
                case LookTarget.Window:
                    StartCoroutine(ShowThoughtRoutine(FinalOfficeDialogueData.GetWindowThought(), 4.6f));
                    break;
                case LookTarget.Clock:
                    StartCoroutine(ShowThoughtRoutine(FinalOfficeDialogueData.GetClockThought(), 4.6f));
                    break;
            }
        }

        private IEnumerator InspectSealRoutine()
        {
            _inspectBusy = true;
            _hud.SetPrompt(null);
            _audio.PlaySealInteract();
            if (_env.SealFigurine != null) _env.SealFigurine.PlayHappyWiggle();
            _hud.ShowSubtitle(FinalOfficeDialogueData.SpeakerThought + "<i>" + FinalOfficeDialogueData.GetSealThought() + "</i>", 5.2f);
            yield return new WaitForSeconds(1.2f);
            _inspectBusy = false;
        }

        private IEnumerator InspectWoodenHorseRoutine()
        {
            _inspectBusy = true;
            _hud.SetPrompt(null);
            _hud.ShowSubtitle(FinalOfficeDialogueData.SpeakerThought + "<i>" + FinalOfficeDialogueData.GetWoodenHorseThought() + "</i>", 5.2f);

            Transform horse = _env.WoodenHorseTransform;
            if (horse != null)
            {
                Quaternion baseRot = horse.localRotation;
                float t = 0f;
                while (t < 1.1f)
                {
                    t += Time.deltaTime;
                    float k = Mathf.Clamp01(t / 1.1f);
                    float rock = Mathf.Sin(k * Mathf.PI * 4f) * 10f * (1f - k);
                    horse.localRotation = baseRot * Quaternion.Euler(rock, 0f, 0f);
                    yield return null;
                }
                horse.localRotation = baseRot;
            }
            else
            {
                yield return new WaitForSeconds(1.0f);
            }

            _inspectBusy = false;
        }

        private IEnumerator ShowThoughtRoutine(string text, float seconds)
        {
            _inspectBusy = true;
            _hud.SetPrompt(null);
            _hud.ShowSubtitle(FinalOfficeDialogueData.SpeakerThought + "<i>" + text + "</i>", seconds);
            yield return new WaitForSeconds(1.1f);
            _inspectBusy = false;
        }

        private LookTarget FindLookTarget()
        {
            if (mainCamera == null || _player == null) return LookTarget.None;
            Vector3 camPos = mainCamera.transform.position;
            Vector3 camFwd = mainCamera.transform.forward;
            Vector3 pp = _player.transform.position;

            LookTarget best = LookTarget.None;
            float bestScore = 0f;

            if (_env.SealFigurine != null)
            {
                Consider(LookTarget.Seal, _env.SealFigurine.GetLookCenter(), 2.2f, 0.96f, 0.09f);
            }
            Consider(LookTarget.WoodenHorse, _env.WoodenHorseInteractPoint, 2.2f, 0.97f, 0.08f);
            Consider(LookTarget.Notebook, _env.NotebookInteractPoint, 2.1f, 0.96f, 0.07f);
            Consider(LookTarget.PhotoFrame, _env.PhotoInteractPoint, 2.3f, 0.96f, 0.06f);
            Consider(LookTarget.Headphones, _env.HeadphonesInteractPoint, 2.2f, 0.96f, 0.06f);
            Consider(LookTarget.Pinboard, _env.PinboardInteractPoint, 2.5f, 0.95f, 0.05f);
            Consider(LookTarget.Coffee, _env.CoffeeInteractPoint, 2.2f, 0.95f, 0.04f);
            Consider(LookTarget.Desk, _env.DeskInteractPoint, interactDistance, 0.85f, 0f);
            Consider(LookTarget.Window, _env.WindowInteractPoint, 3.6f, 0.86f, 0f);
            Consider(LookTarget.Clock, _env.ClockInteractPoint, 6.2f, 0.96f, 0f);

            return best;

            void Consider(LookTarget target, Vector3 point, float maxFlat, float minDot, float bonus)
            {
                if (FlatDistance(pp, point) > maxFlat) return;
                Vector3 to = point - camPos;
                if (to.sqrMagnitude < 0.0001f) return;
                float dot = Vector3.Dot(camFwd, to.normalized);
                if (dot < minDot) return;
                float score = (dot - minDot) + bonus;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = target;
                }
            }
        }

        private static string PromptFor(LookTarget target)
        {
            switch (target)
            {
                case LookTarget.Desk: return GameInput.Hint("[E] Masana otur", "[X] Masana otur");
                case LookTarget.Seal: return GameInput.Hint("[E] Fok biblosu", "[X] Fok biblosu");
                case LookTarget.WoodenHorse: return GameInput.Hint("[E] Tahta at", "[X] Tahta at");
                case LookTarget.Notebook: return GameInput.Hint("[E] Şiir defteri", "[X] Şiir defteri");
                case LookTarget.PhotoFrame: return GameInput.Hint("[E] Çiftlik fotoğrafı", "[X] Çiftlik fotoğrafı");
                case LookTarget.Headphones: return GameInput.Hint("[E] Kulaklık", "[X] Kulaklık");
                case LookTarget.Pinboard: return GameInput.Hint("[E] Pano notları", "[X] Pano notları");
                case LookTarget.Coffee: return GameInput.Hint("[E] Kahve ve adaçayı", "[X] Kahve ve adaçayı");
                case LookTarget.Window: return GameInput.Hint("[E] Pencereden bak", "[X] Pencereden bak");
                case LookTarget.Clock: return GameInput.Hint("[E] Saate bak", "[X] Saate bak");
                default: return null;
            }
        }

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------

        private IEnumerator WaitForDialogueLine(float maxSeconds)
        {
            float elapsed = 0f;
            while (elapsed < maxSeconds)
            {
                elapsed += Time.deltaTime;
                if (elapsed > 0.65f && (GameInput.ConfirmPressed || WasSpaceOrClickPressed()))
                {
                    yield break;
                }
                yield return null;
            }
        }

        // Girdi yalnızca GameInput üzerinden (Space = JumpPressed; oyuncu bu sahnede zıplamıyor)
        private static bool WasSpaceOrClickPressed()
        {
            if (MissionBriefing.BlocksInput) return false;
            return GameInput.JumpPressed || GameInput.AttackPressed;
        }

        private static bool WasLeftClicked()
        {
            if (MissionBriefing.BlocksInput) return false;
            return GameInput.AttackPressed;
        }

        /// <summary>Karanlıkta "Nasıl oynanır [H]" düğmesi görünmesin: kartın sürücüsünü kapatır (sahneyle birlikte yok olur).</summary>
        private static void HideHelpButton()
        {
            MissionBriefing.MissionBriefingDriver driver = FindAnyObjectByType<MissionBriefing.MissionBriefingDriver>();
            if (driver != null && !MissionBriefing.IsOpen) driver.gameObject.SetActive(false);
        }

        private IEnumerator MoveCamera(Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot, float seconds)
        {
            Transform cam = mainCamera.transform;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
                cam.position = Vector3.Lerp(fromPos, toPos, k);
                cam.rotation = Quaternion.Slerp(fromRot, toRot, k);
                yield return null;
            }
            cam.position = toPos;
            cam.rotation = toRot;
        }

        private static IEnumerator FadeAction(System.Action<float> setter, float from, float to, float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
                setter(Mathf.Lerp(from, to, k));
                yield return null;
            }
            setter(to);
        }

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

            pos.x = Mathf.Clamp(pos.x, -4.6f, 4.6f);
            pos.z = Mathf.Clamp(pos.z, -4.0f, 4.9f);

            Vector3 resolved = new Vector3(pos.x, cur.y, pos.z);
            Vector3 delta = resolved - cur;
            if (delta.sqrMagnitude > 0.0000001f)
            {
                _player.transform.position = resolved;
                if (mainCamera != null) mainCamera.transform.position += delta;
            }
            _lastPlayerPos = resolved;
        }

        private void LockPlayer(bool locked)
        {
            if (_player == null) return;
            _player.SetInputLocked(locked);
            if (!locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void LeaveToHub()
        {
            if (_leaving) return;
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ObjectiveHUD.Hide();
            MiniGameSession.ReturnToHub();
        }
    }
}
