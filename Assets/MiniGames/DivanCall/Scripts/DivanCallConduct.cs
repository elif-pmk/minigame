using System.Collections;
using Game.Core;
using UnityEngine;

namespace MiniGames.DivanCall
{
    /// <summary>
    /// Divanda şehzadenin davranışları ve küçük sürprizler (her iki bölüm). Hepsi sahne içi tepkidir: altyazı, baş
    /// çevirme, kapıkulunun adım atması, Lala'nın kolundan tutması. Oyun hiç bitmez, akış hep ilerler.
    ///  - Halıda koşmak → Lala tıslar, kapıkulları teberini oynatır; tekrarında İmparator laf atar (Ch1 güler, Ch2 soğuk).
    ///  - Lala önden yürürken onu geçmek → Lala kolundan tutar; tekrarında bir divan ağası / vezir söylenir.
    ///  - İmparator inince eğilmemek (8 sn E yok, sırt dönmek, uzaklaşmak) → divan susar, kalp atışı, babanın bakışı;
    ///    Ch1 İmparator güler geçer ve çenesini kaldırır, Ch2 "Babanın terbiyesi bu mu?" — sonunda Lala seni eğdirir
    ///    ("istemesen de olur": tören yine de yapılır).
    ///  - Basamaklardan tahta doğru yürümek → kapıkulu öne çıkar, Lala geri çeker; Ch2 İmparator: "Tahta bu kadar mı meraklısın?"
    ///  - Sürprizler: İmparatora uzun uzun bakmak, köşedeki tekir (yalnız Ch1, E ile sevilir), kâtibin kâğıdı (E),
    ///    zıplamak, dönüşte boş tahta bakmak.
    /// Kayıt <see cref="DivanConduct"/> içinde tutulur; babanın veda sözüne bir sitem, Lala'nın çıkış sözüne ve Ch2'de
    /// birkaç satıra (İmparatorun ilk sözü, vezir sonrası iç ses, ağabeyin omuz sözü) akla yatkın biçimde yansır.
    /// </summary>
    public partial class DivanCallManager
    {
        private const float HopVelocity = 2.8f; // ~0.15 m: sadece "zıpladım" hissi

        private struct DivanConduct
        {
            public int Runs;
            public int RunsBeforeBow;
            public bool EmperorRemarkedRun;
            public int LalaPasses;
            public int StepTries;
            public bool RefusedBow;
            public bool StaredAtEmperor;
            public bool PettedCat;
            public bool ReadScribePaper;
            public int Jumps;
            public bool SawEmptyThrone;

            /// <summary>Kaç farklı türde terbiyesizlik yapıldı (Lala'nın çıkış sözü için).</summary>
            public int Misdeeds =>
                (RunsBeforeBow > 0 ? 1 : 0) + (LalaPasses > 0 ? 1 : 0) + (StepTries > 0 ? 1 : 0) +
                (RefusedBow ? 1 : 0) + (Jumps > 0 ? 1 : 0);
        }

        private enum Curiosity
        {
            None,
            Cat,
            Paper
        }

        private DivanConduct _conduct;
        private bool _interlude;   // eğilmeme sahnesi: normal akış ve davranış takibi durur
        private int _lookEpoch;    // büyük akış adımlarında artar; eski "bakış geri dönsün" istekleri iptal olur
        private DivanCat _cat;
        private Curiosity _curiosity;

        private Vector3 _conductPrevPos;
        private bool _conductPrevValid;
        private float _runTime, _calmTime;
        private bool _runCounted;
        private float _passTime, _passCooldown;
        private float _stepTime, _stepCooldown;
        private float _stareTime;
        private float _readyTime, _nearIdleTime, _turnedTime, _readyMaxProgress;

        private string LalaLeadLine => _ch1
            ? "“Arkamdan gel, şehzadem. Halının ucuna, basamakların önüne kadar. Ben ne yaparsam sen de onu yap.”"
            : "“Arkamdan gel. Halının ucuna, basamakların önüne kadar. Ben ne yaparsam sen de onu yap.”";

        private float MurmurBase => _stage == Stage.Return ? 0.02f : (_emperorRisen ? 0.04f : 0.34f);

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        /// <summary>Chapter I: İmparatorun tekiri, sol sütun dizisinin dibinde kıvrılmış yatar.</summary>
        private void CreateCuriosities(Transform root)
        {
            if (!_ch1) return;
            Vector3[] spots = { B(-3.0f, 10.2f), B(3.0f, 10.2f), B(-2.6f, 6.2f), B(2.6f, 6.2f) };
            Vector3 spot = spots[0];
            for (int i = 0; i < spots.Length; i++)
            {
                if (!Physics.CheckSphere(spots[i] + Vector3.up * 0.25f, 0.22f, ~0, QueryTriggerInteraction.Ignore))
                {
                    spot = spots[i];
                    break;
                }
            }
            _cat = DivanCat.Create(root, spot, B(0f, spot == spots[0] || spot == spots[1] ? 10.2f : 6.2f));
        }

        // ------------------------------------------------------------------
        // Her kare (WalkIn / Return, oyuncu serbestken)
        // ------------------------------------------------------------------

        private void UpdateConduct(float dt)
        {
            if (_player == null || _cine || _interlude || _leaving || MissionBriefing.IsOpen || dt <= 0f)
            {
                _conductPrevValid = false;
                return;
            }

            Vector3 pos = _player.transform.position;
            if (!_conductPrevValid)
            {
                _conductPrevPos = pos;
                _conductPrevValid = true;
                return;
            }
            Vector3 d = pos - _conductPrevPos;
            bool wasGrounded = _conductPrevPos.y < 0.02f;
            _conductPrevPos = pos;
            d.y = 0f;

            UpdateRunning(dt, d.magnitude / dt);
            if (wasGrounded && GameInput.JumpPressed && !MissionBriefing.BlocksInput) OnHop();

            if (_stage == Stage.WalkIn && !_bowStarted)
            {
                UpdateLalaPass(dt);
                UpdateStepTries(dt);
                UpdateStare(dt);
            }
            else if (_stage == Stage.Return)
            {
                UpdateEmptyThrone();
            }
        }

        // ---- Koşma --------------------------------------------------------

        private void UpdateRunning(float dt, float speed)
        {
            bool running = GameInput.SprintHeld && speed > walkSpeed * 1.15f;
            if (running)
            {
                _runTime += dt;
                _calmTime = 0f;
            }
            else
            {
                _calmTime += dt;
                if (_calmTime > 1.2f)
                {
                    _runTime = 0f;
                    _runCounted = false;
                }
            }
            if (!_runCounted && _runTime > 0.45f)
            {
                _runCounted = true;
                OnRun();
            }
        }

        private void OnRun()
        {
            _conduct.Runs++;
            bool beforeBow = _stage == Stage.WalkIn && !_bowStarted;
            if (beforeBow) _conduct.RunsBeforeBow++;
            int n = _conduct.Runs;
            ShiftTebers();
            if (n == 1)
            {
                Say(DivanCallHud.SpeakerLala, _lala, _ch1 ? "“Şşt! Koşma, şehzadem!”" : "“Koşma, şehzadem! Divandasın.”", 2.6f);
            }
            else if (n == 2 && beforeBow && FigureFree(_emperor))
            {
                StartCoroutine(EmperorRunRemark());
            }
            else if (n <= 3)
            {
                string line = _stage == Stage.Return
                    ? (_ch1 ? "“Hünkâr gitti diye mi koşuyorsun şimdi, şehzadem?”" : "“Hünkâr gitti, gözler gitmedi, şehzadem. Yavaş.”")
                    : (_ch1 ? "“Yine mi, şehzadem?”" : "“Şehzadem… yeter.”");
                Say(DivanCallHud.SpeakerLala, _lala, line, 3.0f);
            }
        }

        private IEnumerator EmperorRunRemark()
        {
            _conduct.EmperorRemarkedRun = true;
            Vector3 pp = PlayerHead();
            StartCoroutine(Glance(_emperor, pp, 3.4f));
            StartCoroutine(Glance(_father, pp, 4.0f));
            if (_ch1)
            {
                Say(DivanCallHud.SpeakerEmperor, _emperor, "“Bu aslan da sefere koşuyor galiba.”", 3.2f);
                StartCoroutine(Chuckle());
                yield return new WaitForSeconds(3.4f);
                if (CanReactWalkIn()) Say(DivanCallHud.SpeakerThought, null, "<i>Herkes güldü. Babam gülmedi.</i>", 3.0f);
            }
            else
            {
                _audio.SetMurmur(0f, 0.3f);
                Say(DivanCallHud.SpeakerEmperor, _emperor, "“Divanda koşulmaz, şehzade.”", 3.0f);
                _audio.Play("heart", 0.6f);
                yield return new WaitForSeconds(3.2f);
                _audio.SetMurmur(MurmurBase, 1.5f);
            }
        }

        // ---- Lala'yı geçmek -----------------------------------------------

        private void UpdateLalaPass(float dt)
        {
            if (_lala == null || !_lala.IsWalking || _emperorRisen)
            {
                _passTime = 0f;
                return;
            }
            // Lala kapıdan çıkıp önüne geçene kadar (ilk ~2 m) sayılmaz; sonra 1.5 m'den fazla öne geçmek "geçmek"tir.
            float lp = ProgressOf(_lala.transform.position);
            _passTime = lp > 2.5f && Progress() > lp + 1.5f ? _passTime + dt : 0f;
            if (_passTime > 0.6f && Time.time > _passCooldown)
            {
                _passTime = 0f;
                _passCooldown = Time.time + 5f;
                _conduct.LalaPasses++;
                if (_conduct.LalaPasses == 1) StartCoroutine(SleeveGrab());
                else if (_conduct.LalaPasses == 2) StartCoroutine(SecondPassRoutine());
            }
        }

        private IEnumerator SleeveGrab()
        {
            _lala.HoldArm(true, -85f);
            _audio.Play("grip", 0.7f);
            _shake = Mathf.Max(_shake, 0.15f);
            StartCoroutine(NudgePlayer(-_env.Forward, 0.5f, 0.3f));
            Say(DivanCallHud.SpeakerLala, _lala, _ch1 ? "“Benim arkamdan, şehzadem.”" : "“Benim arkamdan, şehzadem. Bunu da mı unuttun?”", 3.0f);
            yield return new WaitForSeconds(0.9f);
            if (_lala != null) _lala.HoldArm(false);
        }

        private IEnumerator SecondPassRoutine()
        {
            Vector3 pp = PlayerHead();
            if (_ch1)
            {
                DivanFigure aga = NearestNotable();
                StartCoroutine(Glance(aga, pp, 3f));
                Say(DivanCallHud.SpeakerAga, aga, "“Maşallah… lalasını geride bıraktı.”", 3.0f);
                StartCoroutine(Chuckle());
                yield return new WaitForSeconds(3.1f);
                if (CanReactWalkIn())
                {
                    Say(DivanCallHud.SpeakerLala, _lala, "“Şehzadem… bari hünkârın önüne benden önce varma.”", 3.4f);
                }
            }
            else
            {
                StartCoroutine(Glance(_vizier, pp, 3f));
                Say(DivanCallHud.SpeakerVizier, _vizier, "“Lalası yetişemiyor şehzadeye.”", 2.8f);
                yield return new WaitForSeconds(3.0f);
                if (CanReactWalkIn())
                {
                    Say(DivanCallHud.SpeakerLala, _lala, "“Altı yıldır öğretiyorum… Divanda lala önden yürür, şehzadem.”", 3.8f);
                }
            }
        }

        // ---- Basamaklar / taht --------------------------------------------

        private void UpdateStepTries(float dt)
        {
            float p = Progress();
            float x = Lateral();
            bool pushing = GameInput.Move.sqrMagnitude > 0.1f && Vector3.Dot(_player.ForwardFlat, _env.Forward) > 0.3f;
            bool towardThrone = p > 17.95f && (!_emperorReady || Mathf.Abs(x) > 0.9f) && pushing;
            _stepTime = towardThrone ? _stepTime + dt : Mathf.Max(0f, _stepTime - dt);
            if (_stepTime > 0.6f && Time.time > _stepCooldown)
            {
                _stepTime = 0f;
                _stepCooldown = Time.time + 6f;
                StartCoroutine(StepTryRoutine(x));
            }
        }

        private IEnumerator StepTryRoutine(float x)
        {
            _conduct.StepTries++;
            int n = _conduct.StepTries;
            Vector3 pp = PlayerHead();

            // Lala kolundan çeker, kapıkulu teberiyle öne çıkar
            _audio.Play("grip", 0.85f);
            _shake = Mathf.Max(_shake, 0.2f);
            Vector3 back = B(0f, 17.0f) - _player.transform.position;
            StartCoroutine(NudgePlayer(back, 0.8f, 0.35f));
            StartCoroutine(GuardStepIn(x >= 0f ? 3 : 2));
            StartCoroutine(Glance(_lala, pp, 3f));

            if (_ch1)
            {
                if (n == 1)
                {
                    Say(DivanCallHud.SpeakerLala, _lala, "“Şehzadem! Oraya çıkılmaz!”", 2.6f);
                    yield return new WaitForSeconds(2.8f);
                    if (CanReactWalkIn() && FigureFree(_emperor))
                    {
                        StartCoroutine(Glance(_emperor, pp, 3.6f));
                        Say(DivanCallHud.SpeakerEmperor, _emperor, "“Bırak, Lala. Babasının tahtını merak etmiş.”", 3.4f);
                        StartCoroutine(Chuckle());
                        yield return new WaitForSeconds(3.6f);
                        if (CanReactWalkIn())
                        {
                            StartCoroutine(Glance(_father, pp, 2.6f));
                            Say(DivanCallHud.SpeakerFather, _father, "“Oğlum… yerinde dur.”", 2.6f);
                        }
                    }
                }
                else if (FigureFree(_emperor))
                {
                    StartCoroutine(Glance(_emperor, pp, 3f));
                    Say(DivanCallHud.SpeakerEmperor, _emperor, "“Taht kaçmıyor, küçük. Sabret.”", 3.2f);
                    StartCoroutine(Chuckle());
                    if (FigureFree(_father)) _father.Bow(1.2f, 0.4f); // utanır
                }
                else
                {
                    Say(DivanCallHud.SpeakerLala, _lala, "“Şehzadem!”", 1.8f);
                }
            }
            else
            {
                if (n == 1)
                {
                    Say(DivanCallHud.SpeakerLala, _lala, "“Şehzadem, ne yapıyorsun?!”", 2.4f);
                    _audio.SetMurmur(0f, 0.3f);
                    _audio.Play("heart", 0.8f);
                    yield return new WaitForSeconds(2.6f);
                    if (CanReactWalkIn() && FigureFree(_emperor))
                    {
                        StartCoroutine(Glance(_emperor, pp, 4f));
                        StartCoroutine(Glance(_vizier, pp, 4f));
                        StartCoroutine(Glance(_brother, pp, 4.5f));
                        Say(DivanCallHud.SpeakerEmperor, _emperor, "“Tahta bu kadar mı meraklısın?”", 3.4f);
                        yield return new WaitForSeconds(3.6f);
                        if (CanReactWalkIn())
                        {
                            Say(DivanCallHud.SpeakerThought, null, "<i>Kimse kıpırdamıyor. Ağabeyim de bana bakıyor.</i>", 3.2f);
                            yield return new WaitForSeconds(3.2f);
                        }
                    }
                    _audio.SetMurmur(MurmurBase, 1.5f);
                }
                else
                {
                    Say(DivanCallHud.SpeakerLala, _lala, "“Yeter, şehzadem.”", 2.0f);
                }
            }
        }

        /// <summary>Oyuncunun tarafındaki iç kapıkulu teberiyle bir adım öne çıkar, sonra yerine döner.</summary>
        private IEnumerator GuardStepIn(int g)
        {
            DivanFigure guard = _guards[g];
            if (!FigureFree(guard)) yield break;
            Vector3 home = _env.Guards[g];
            Vector3 to = B(g == 2 ? -2.4f : 2.4f, 16.95f);
            guard.WalkTo(to, 1.7f);
            _audio.PlayAt("thump", home, 0.6f);
            float t = 0f;
            while (guard.IsWalking && t < 2f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            guard.SetLookAt(true, PlayerHead());
            _audio.PlayAt("thump", guard.transform.position, 0.8f);
            yield return new WaitForSeconds(2.6f);
            if (guard == null || _leavers.Contains(guard)) yield break;
            guard.WalkTo(home, 1.1f);
            t = 0f;
            while (guard.IsWalking && t < 3f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            if (guard != null && !_leavers.Contains(guard) && !guard.IsWalking) RestoreLook(guard);
        }

        // ---- İmparatora dik dik bakmak ------------------------------------

        private void UpdateStare(float dt)
        {
            if (_conduct.StaredAtEmperor || _emperor == null || _emperor.IsWalking)
            {
                _stareTime = 0f;
                return;
            }
            bool staring = LookingAt(_emperor.HeadPosition, 0.985f) && FlatDistance(_player.transform.position, _emperor.transform.position) < 20f;
            _stareTime = staring ? _stareTime + dt : Mathf.Max(0f, _stareTime - dt * 2f);
            if (_stareTime > 4.5f && Time.time > _busyUntil)
            {
                _conduct.StaredAtEmperor = true;
                StartCoroutine(StareRoutine());
            }
        }

        private IEnumerator StareRoutine()
        {
            StartCoroutine(Glance(_emperor, PlayerHead(), 3.6f));
            if (_ch1)
            {
                Say(DivanCallHud.SpeakerEmperor, _emperor, "“Ne bakıyorsun öyle, küçük?”", 2.8f);
                StartCoroutine(Chuckle());
                yield return new WaitForSeconds(3.0f);
                if (CanReactWalkIn())
                {
                    Say(DivanCallHud.SpeakerThought, null, "<i>Sakalı babamınkinden de uzun… Kavuğu da.</i>", 3.4f);
                    yield return new WaitForSeconds(3.5f);
                }
            }
            else
            {
                Say(DivanCallHud.SpeakerEmperor, _emperor, "“Bir şey mi soracaksın, şehzade?”", 3.0f);
                yield return new WaitForSeconds(3.2f);
                if (CanReactWalkIn())
                {
                    Say(DivanCallHud.SpeakerThought, null, "<i>Soracağım şey burada sorulmaz.</i>", 3.0f);
                    yield return new WaitForSeconds(3.1f);
                }
            }
            if (CanReactWalkIn() && _emperorReady)
            {
                Say(DivanCallHud.SpeakerLala, _lala, "“Bakma öyle, şehzadem. Eğil.”", 2.6f);
            }
        }

        // ---- Zıplamak ------------------------------------------------------

        private void OnHop()
        {
            _conduct.Jumps++;
            int n = _conduct.Jumps;
            if (n == 1)
            {
                Say(DivanCallHud.SpeakerLala, _lala, _ch1 ? "“Ah, şehzadem… Divanda sıçranmaz.”" : "“…Hâlâ çocuk musun, şehzadem?”", 2.8f);
            }
            else if (n == 2)
            {
                if (_ch1 && _stage == Stage.WalkIn)
                {
                    DivanFigure aga = NearestNotable();
                    StartCoroutine(Glance(aga, PlayerHead(), 2.5f));
                    Say(DivanCallHud.SpeakerAga, aga, "“Tay gibi maşallah.”", 2.4f);
                    StartCoroutine(Chuckle());
                }
                else
                {
                    ShiftTebers();
                    Say(DivanCallHud.SpeakerLala, _lala, "“Şehzadem. Lütfen.”", 2.0f);
                }
            }
        }

        // ---- Dönüşte boş taht ----------------------------------------------

        private void UpdateEmptyThrone()
        {
            if (_conduct.SawEmptyThrone || Time.time < _busyUntil) return;
            if (Progress() > 16.4f && LookingAt(_env.FatherSeat + Vector3.up * 0.6f, 0.93f))
            {
                _conduct.SawEmptyThrone = true;
                Say(DivanCallHud.SpeakerThought, null, _ch1
                    ? "<i>Babamın tahtı boş. Otursam ayaklarım yere değmez herhalde.</i>"
                    : "<i>Boş taht… “Kimsenin malı değildir” dedi. Öyleyse neden herkes ona bakıyor?</i>", 4.6f);
            }
        }

        // ------------------------------------------------------------------
        // E ile bakılabilenler: kedi, kâtibin kâğıdı
        // ------------------------------------------------------------------

        private Vector3 PaperPos
        {
            get
            {
                Vector3 seat = B(-2.85f, 16.75f);
                Vector3 f = _env.ScribeFace - seat;
                f.y = 0f;
                float s = (B(0f, 1f) - B(0f, 0f)).magnitude;
                return seat + f.normalized * (0.58f * s) + Vector3.up * (0.39f * s);
            }
        }

        private string CuriosityPrompt()
        {
            _curiosity = Curiosity.None;
            if (_player == null || _cine || _interlude || MissionBriefing.IsOpen) return null;
            Vector3 pp = _player.transform.position;
            if (_cat != null && FlatDistance(pp, _cat.transform.position) < 1.5f && LookingAt(_cat.transform.position + Vector3.up * 0.15f, 0.75f))
            {
                _curiosity = Curiosity.Cat;
                return GameInput.Hint("[E] Kediyi sev", "[X] Kediyi sev");
            }
            if (!_conduct.ReadScribePaper && _scribe != null && FlatDistance(pp, PaperPos) < 1.7f && LookingAt(PaperPos, 0.8f))
            {
                _curiosity = Curiosity.Paper;
                return GameInput.Hint("[E] Kâtibin kâğıdına göz at", "[X] Kâtibin kâğıdına göz at");
            }
            return null;
        }

        private void DoCuriosity()
        {
            switch (_curiosity)
            {
                case Curiosity.Cat:
                    _cat.Pet();
                    _audio.Play("rustle", 0.3f);
                    if (!_conduct.PettedCat)
                    {
                        _conduct.PettedCat = true;
                        StartCoroutine(CatRoutine());
                    }
                    break;
                case Curiosity.Paper:
                    StartCoroutine(PaperRoutine());
                    break;
            }
            _curiosity = Curiosity.None;
        }

        private IEnumerator CatRoutine()
        {
            bool emperorHere = _stage == Stage.WalkIn && !_bowStarted && FigureFree(_emperor);
            StartCoroutine(Glance(_lala, PlayerHead(), 3f));
            Say(DivanCallHud.SpeakerLala, _lala, emperorHere
                ? "“Hünkârın kedisi o, şehzadem…”"
                : "“Hünkârın kedisi o, şehzadem… Sahibi gitti, o kaldı.”", 3.2f);
            if (!emperorHere) yield break;
            yield return new WaitForSeconds(3.3f);
            if (!CanReactWalkIn() || !FigureFree(_emperor)) yield break;
            StartCoroutine(Glance(_emperor, PlayerHead(), 3.8f));
            _emperor.Nod(0.8f);
            Say(DivanCallHud.SpeakerEmperor, _emperor, "“Bırak, Lala. Tekir kimseye yüz vermez… demek bu çocuğu sevdi.”", 4.0f);
        }

        private IEnumerator PaperRoutine()
        {
            _conduct.ReadScribePaper = true;
            StartCoroutine(Glance(_scribe, PlayerHead(), 4f));
            _scribe.HoldArm(true, -40f); // eliyle kâğıdı örter
            if (_ch1)
            {
                Say(DivanCallHud.SpeakerThought, null, "<i>Kıvrım kıvrım harfler… Okuyabildiğim tek kelime: “sefer”.</i>", 4.0f);
                yield return new WaitForSeconds(4.1f);
                Say(DivanCallHud.SpeakerScribe, _scribe, "“Mürekkebe dokunma, şehzadem. Daha kurumadı.”", 3.0f);
            }
            else
            {
                Say(DivanCallHud.SpeakerThought, null, "<i>“…nizam-ı âlem için…” Gerisini göremeden kâtip eliyle kâğıdı örttü.</i>", 4.4f);
                yield return new WaitForSeconds(4.5f);
                Say(DivanCallHud.SpeakerScribe, _scribe, "“Ferman hünkârındır, şehzadem.”", 2.8f);
            }
            yield return new WaitForSeconds(2.0f);
            if (_scribe != null) _scribe.HoldArm(false);
        }

        // ------------------------------------------------------------------
        // Eğilmemek
        // ------------------------------------------------------------------

        private void ResetRefusalWatch()
        {
            _readyTime = 0f;
            _nearIdleTime = 0f;
            _turnedTime = 0f;
            _readyMaxProgress = Progress();
        }

        /// <summary>İmparator hazırken eğilmeme belirtilerini izler; eşik aşılınca sahneyi başlatır (true döner).</summary>
        private bool UpdateRefusalWatch(float dt, float p)
        {
            if (!_emperorReady || _bowStarted || _conduct.RefusedBow || _interlude || MissionBriefing.IsOpen) return false;
            _readyTime += dt;
            _readyMaxProgress = Mathf.Max(_readyMaxProgress, p);
            float d = FlatDistance(_player.transform.position, _env.Kneel);
            if (d < 2.6f) _nearIdleTime += dt;
            bool facingAway = d < 5f && !LookingAt(_emperor.HeadPosition, 0f);
            _turnedTime = facingAway ? _turnedTime + dt : 0f;
            bool walkedAway = _readyMaxProgress - p > 2.4f && d > 2.6f;
            bool turnedBack = _turnedTime > 3f;
            bool refused = _nearIdleTime > 8f || turnedBack || walkedAway || _readyTime > 18f;
            if (!refused || Time.time < _busyUntil) return false;
            StartCoroutine(RefusalRoutine(walkedAway || turnedBack));
            return true;
        }

        private IEnumerator RefusalRoutine(bool turnedAway)
        {
            _conduct.RefusedBow = true;
            _interlude = true;
            _lookEpoch++;
            _env.HideRing();
            _hud.SetPrompt(null);
            _hud.SetGameplayUiVisible(false);
            _hud.HideSubtitle();
            _hud.SetCinematic(true);
            LockPlayer(true, true);
            BeginCine(_father);

            // Divan susar; herkes şehzadeye bakar
            _audio.SetMurmur(0f, 0.5f);
            Vector3 pp = PlayerHead();
            _father.SetLookAt(true, pp);
            _vizier.SetLookAt(true, pp);
            _emperor.SetLookAt(true, pp);
            _brother.SetLookAt(true, pp);
            if (_elder != null) _elder.SetLookAt(true, pp);
            for (int i = 0; i < _notables.Count; i++) _notables[i].SetLookAt(true, pp);
            yield return new WaitForSeconds(0.6f);
            _audio.Play("heart", 0.9f);
            yield return new WaitForSeconds(1.4f);
            yield return SayWait(DivanCallHud.SpeakerThought, null, turnedAway
                ? "<i>Herkes bana bakıyor. Babam da.</i>"
                : "<i>Divan sustu. Babam bana bakıyor.</i>", 3.0f, 0.2f, false);
            LookAtFigure(_emperor);

            if (_ch1)
            {
                // Hoşgörü: İmparator güler geçer, çenesinden tutup başını kaldırır
                _emperor.SetLookAt(true, _father.transform.position);
                yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Çocuktur, Bey. Utanıyor.”", 3.0f, 0.2f);
                _audio.SetMurmur(0.12f, 0.4f);
                _father.Bow(1.2f, 0.5f);
                yield return SayWait(DivanCallHud.SpeakerFather, _father, "“Bağışlayın, hünkârım.”", 2.4f, 0.2f);
                _audio.SetMurmur(0.04f, 1.2f);
                yield return LalaUshersToKneel(false);

                _emperor.SetLookAt(true, _player.transform.position);
                LookAtFigure(_emperor);
                _bowPitch = 30f; // yere bakıyor
                yield return new WaitForSeconds(0.5f);
                _emperor.HoldArm(true, -70f);
                yield return new WaitForSeconds(0.5f);
                _audio.Play("rustle", 0.5f);
                float t = 0f;
                while (t < 1.2f)
                {
                    t += Time.deltaTime;
                    _bowPitch = Mathf.Lerp(30f, -4f, Mathf.SmoothStep(0f, 1f, t / 1.2f));
                    yield return null;
                }
                yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Kaldır başını, küçük. Aslan yavrusu yere bakmaz… ama hünkârına eğilir.”", 4.6f, 0.2f);
                _emperor.HoldArm(false);
                _bowPitch = 0f;
                yield return SayWait(DivanCallHud.SpeakerLala, _lala, "“Haydi şehzadem. Ben nasıl eğildiysem sen de öyle.”", 3.2f, 0.1f);
            }
            else
            {
                // Soğuk: İmparatorun sözü babaya, vezir sırıtır, baba bembeyaz; Lala eğdirir
                _emperor.SetLookAt(true, _father.transform.position);
                yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Babanın terbiyesi bu mu?”", 3.2f, 0.5f);
                _vizier.SetLookAt(true, _father.transform.position);
                _vizier.Nod(0.8f);
                LookAtFigure(_vizier);
                yield return SayWait(DivanCallHud.SpeakerThought, null, "<i>Vezir bıyık altından gülüyor.</i>", 2.8f, 0.1f, false);
                LookAtFigure(_father);
                _father.Bow(2.0f, 1f);
                yield return SayWait(DivanCallHud.SpeakerFather, _father, "“…Affınıza sığınırım, hünkârım.”", 3.0f, 0.3f);
                yield return SayWait(DivanCallHud.SpeakerThought, null, "<i>Babamın yüzü bembeyaz.</i>", 2.6f, 0.2f, false);
                yield return LalaUshersToKneel(true);
                yield return SayWait(DivanCallHud.SpeakerLala, _lala, "“Eğil, şehzadem. Hemen.”", 2.4f, 0.1f);
            }

            // Bakışlar yerine; tören kaldığı yerden (istemesen de)
            _father.SetLookAt(true, B(0f, 17f));
            _vizier.SetLookAt(true, B(0f, 17f));
            _brother.SetLookAt(true, B(0f, 18.65f));
            if (_elder != null) _elder.SetLookAt(true, B(0f, 18.65f));
            for (int i = 0; i < _notables.Count; i++) _notables[i].SetLookAt(true, B(0f, 18.6f));
            _emperor.SetLookAt(false, Vector3.zero);
            _emperor.FacePoint(_env.Kneel, false);
            _audio.SetMurmur(0.04f, 1.2f);
            _interlude = false;
            StartCoroutine(BowRoutine());
        }

        /// <summary>Lala yanına gelir ve kolundan tutup şehzadeyi halının ucuna, diz çökme yerine götürür.</summary>
        private IEnumerator LalaUshersToKneel(bool firm)
        {
            _lala.SetLookAt(false, Vector3.zero);
            _lala.WalkTo(_env.Kneel + _env.Right * 0.75f - _env.Forward * 0.45f, firm ? 1.5f : 1.2f);
            LookAtFigure(_lala);
            yield return new WaitForSeconds(0.5f);
            _audio.Play("grip", firm ? 1f : 0.6f);
            _shake = firm ? 0.25f : 0.12f;

            Vector3 from = _player.transform.position;
            Vector3 to = _env.Kneel;
            float dur = Mathf.Clamp(FlatDistance(from, to) / 1.4f, 0.6f, 4f);
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                _player.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur)));
                yield return null;
            }
            _lastPlayerPos = _player.transform.position;
            float w = 0f;
            while (_lala.IsWalking && w < 3f)
            {
                w += Time.deltaTime;
                yield return null;
            }
            _lala.SetLookAt(true, _player.transform.position);
            LookAtFigure(_emperor);
        }

        // ------------------------------------------------------------------
        // Sonraki sözlere yansıma
        // ------------------------------------------------------------------

        /// <summary>Babanın vedasından önce, davranışa göre tek bir sitem (yoksa null).</summary>
        private string FatherReproach()
        {
            if (_ch1)
            {
                if (_conduct.RefusedBow) return "“Bir daha hünkârın önünde başını dik tutma.”";
                if (_conduct.StepTries > 0) return "“O basamaklar oyun yeri değil, oğlum.”";
                if (_conduct.EmperorRemarkedRun) return "“Divanda koşulmaz. Hünkâr güldü diye sen de gülme.”";
                if (_conduct.LalaPasses > 1) return "“Lalanın önüne geçme. Yolu o bilir.”";
                return null;
            }
            if (_conduct.RefusedBow) return "“Bugün beni hünkârın önünde yere baktırdın.”";
            if (_conduct.StepTries > 0) return "“O basamaklara bir daha bakma bile. Duyan olur.”";
            if (_conduct.EmperorRemarkedRun) return "“Divanda koştun. Herkes gördü.”";
            if (_conduct.LalaPasses > 1) return "“Lalan sana altı yıl verdi. Önüne geçme.”";
            return null;
        }

        /// <summary>Lala'nın "odana dönelim" sözü, günün gidişatına göre.</summary>
        private string LalaExitLine()
        {
            if (_ch1)
            {
                if (_conduct.RefusedBow) return "“Haydi şehzadem… Bir dahaki sefere ben eğilince sen de eğil, olur mu?”";
                if (_conduct.Misdeeds >= 3) return "“Haydi şehzadem. Bugünlük bu kadar yaramazlık yeter; odana dönelim.”";
                if (_conduct.PettedCat) return "“Haydi şehzadem. Tekir'e de veda ettin; akşam oldu, odana dönelim.”";
                return "“Haydi şehzadem. Akşam oldu, odana dönelim.”";
            }
            if (_conduct.RefusedBow) return "“Haydi. Bugün divanda benim terbiyem konuşuldu, şehzadem.”";
            if (_conduct.Misdeeds >= 3) return "“Haydi şehzadem. Altı yıl… ve bugün hepsini unuttun.”";
            if (_conduct.ReadScribePaper) return "“Haydi şehzadem. Kâtibin kâğıdında ne gördüysen unut. Odana dönelim.”";
            return "“Haydi şehzadem. Akşam oldu, odana dönelim.”";
        }

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------

        private bool CanReactWalkIn()
        {
            return _stage == Stage.WalkIn && !_bowStarted && !_interlude && !_leaving;
        }

        private static bool FigureFree(DivanFigure f)
        {
            return f != null && f.gameObject.activeInHierarchy && !f.IsWalking;
        }

        private Vector3 PlayerHead()
        {
            return _player != null ? _player.transform.position + Vector3.up * eyeHeight : Vector3.zero;
        }

        private float ProgressOf(Vector3 worldPos)
        {
            Vector3 d = worldPos - B(0f, 0f);
            return Vector3.Dot(d, _env.Forward) / Mathf.Max(0.001f, (B(0f, 1f) - B(0f, 0f)).magnitude);
        }

        private float Lateral()
        {
            Vector3 d = _player.transform.position - B(0f, 0f);
            return Vector3.Dot(d, _env.Right) / Mathf.Max(0.001f, (B(1f, 0f) - B(0f, 0f)).magnitude);
        }

        private DivanFigure NearestNotable()
        {
            DivanFigure best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < _notables.Count; i++)
            {
                if (_notables[i] == null || !_notables[i].gameObject.activeInHierarchy) continue;
                float d = FlatDistance(_notables[i].transform.position, _player.transform.position);
                if (d < bd)
                {
                    bd = d;
                    best = _notables[i];
                }
            }
            return best;
        }

        /// <summary>Kapıkulları teberini oynatır: en yakın ikisi başıyla işaret eder, birinin teberi yere vurur.</summary>
        private void ShiftTebers()
        {
            Vector3 pp = _player.transform.position;
            int best = -1, second = -1;
            float bd = float.MaxValue, sd = float.MaxValue;
            for (int i = 0; i < _guards.Length; i++)
            {
                if (!FigureFree(_guards[i])) continue;
                float d = FlatDistance(_guards[i].transform.position, pp);
                if (d < bd)
                {
                    second = best;
                    sd = bd;
                    best = i;
                    bd = d;
                }
                else if (d < sd)
                {
                    second = i;
                    sd = d;
                }
            }
            if (best >= 0)
            {
                _guards[best].Nod(0.6f);
                StartCoroutine(Glance(_guards[best], PlayerHead(), 1.8f));
                _audio.PlayAt("thump", _guards[best].transform.position, 0.35f);
            }
            if (second >= 0) _guards[second].Nod(0.6f);
        }

        private IEnumerator Chuckle()
        {
            _audio.SetMurmur(MurmurBase + 0.1f, 0.3f);
            yield return new WaitForSeconds(1.1f);
            _audio.SetMurmur(MurmurBase, 1.2f);
        }

        /// <summary>Figür bir süre verilen noktaya döner, sonra (akış o arada ilerlemediyse) eski bakışına döner.</summary>
        private IEnumerator Glance(DivanFigure f, Vector3 at, float seconds)
        {
            if (!FigureFree(f)) yield break;
            int epoch = _lookEpoch;
            f.SetLookAt(true, at);
            yield return new WaitForSeconds(seconds);
            if (f == null || epoch != _lookEpoch || f.IsWalking || _interlude || _cine) yield break;
            RestoreLook(f);
        }

        private void RestoreLook(DivanFigure f)
        {
            if (f == _emperor)
            {
                if (!_emperorRisen) f.SetLookAt(true, B(3.45f, 8f));
                else if (_emperorReady)
                {
                    f.SetLookAt(false, Vector3.zero);
                    f.FacePoint(_env.Kneel, false);
                }
                return;
            }
            if (f == _father)
            {
                f.SetLookAt(true, _emperorRisen ? B(0f, 17f) : B(0f, 8f));
                return;
            }
            if (f == _vizier)
            {
                f.SetLookAt(true, _emperorRisen ? B(0f, 17f) : B(0.8f, 12f));
                return;
            }
            if (f == _brother)
            {
                f.SetLookAt(true, _emperorRisen ? B(0f, 18.65f) : B(-1.4f, 23f));
                return;
            }
            if (f == _elder)
            {
                f.SetLookAt(true, _emperorRisen ? B(0f, 18.65f) : B(1.4f, 23f));
                return;
            }
            if (f == _scribe)
            {
                f.SetLookAt(true, _env.ScribeFace);
                return;
            }
            int ni = _notables.IndexOf(f);
            if (ni >= 0)
            {
                f.SetLookAt(true, _emperorRisen ? B(0f, 18.6f) : B(0f, _notableY[ni] + 0.5f));
                return;
            }
            for (int i = 0; i < _guards.Length; i++)
            {
                if (_guards[i] != f) continue;
                Vector3 g = _env.Guards[i];
                f.SetLookAt(true, g - _env.Right * Vector3.Dot(g - B(0f, 0f), _env.Right));
                return;
            }
            f.SetLookAt(false, Vector3.zero);
        }

        /// <summary>Oyuncuyu yumuşakça iter (kol çekme); çarpışmayı LateUpdate'teki çözücü halleder.</summary>
        private IEnumerator NudgePlayer(Vector3 dir, float dist, float seconds)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) yield break;
            dir.Normalize();
            float t = 0f, done = 0f;
            while (t < seconds)
            {
                if (_cine || _interlude || _player == null || (_stage != Stage.WalkIn && _stage != Stage.Return)) yield break;
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds)) * dist;
                _player.transform.position += dir * (k - done);
                done = k;
                yield return null;
            }
        }
    }

    /// <summary>
    /// Chapter I sürprizi: İmparatorun tekiri. Kıvrılmış yatar, kuyruğu sallanır, yakına gelince başını kaldırıp bakar;
    /// sevilince mırlar gibi gözlerini kısıp başını eline sürter (kafa sallantısı, kuyruk hızlanır). Collider'ı yoktur.
    /// </summary>
    public class DivanCat : MonoBehaviour
    {
        private Transform _head;
        private Transform _tail;
        private float _purr;
        private float _seed;

        public static DivanCat Create(Transform parent, Vector3 groundPos, Vector3 faceToward)
        {
            GameObject go = new GameObject("Tekir");
            go.transform.SetParent(parent, true);
            go.transform.position = groundPos;
            Vector3 f = faceToward - groundPos;
            f.y = 0f;
            if (f.sqrMagnitude > 0.0001f) go.transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
            DivanCat c = go.AddComponent<DivanCat>();
            c._seed = Random.value * 10f;
            c.Build();
            return c;
        }

        private void Build()
        {
            Material fur = TrainingVisualUtils.CreateMaterial(new Color(0.46f, 0.38f, 0.29f), 0.08f);
            Material stripe = TrainingVisualUtils.CreateMaterial(new Color(0.26f, 0.20f, 0.15f), 0.08f);
            Material eye = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.62f, 0.18f), 0.8f, 0f, new Color(0.08f, 0.1f, 0.02f));
            Material pink = TrainingVisualUtils.CreateMaterial(new Color(0.75f, 0.50f, 0.48f), 0.3f);

            // Kıvrılmış gövde (yatay kapsül) + sırt çizgileri
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Capsule, transform, new Vector3(0f, 0.09f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.17f, 0.18f, 0.15f), fur, true);
            for (int i = -1; i <= 1; i++)
            {
                TrainingVisualUtils.CreatePart("Stripe", PrimitiveType.Cube, transform, new Vector3(0f, 0.165f, i * 0.07f), Vector3.zero, new Vector3(0.1f, 0.012f, 0.025f), stripe, true);
            }
            // Ön patiler
            for (int s = -1; s <= 1; s += 2)
            {
                TrainingVisualUtils.CreatePart("Paw", PrimitiveType.Sphere, transform, new Vector3(s * 0.04f, 0.025f, 0.17f), Vector3.zero, new Vector3(0.045f, 0.035f, 0.07f), fur, true);
            }

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(transform, false);
            headGo.transform.localPosition = new Vector3(0f, 0.12f, 0.17f);
            _head = headGo.transform;
            TrainingVisualUtils.CreatePart("Skull", PrimitiveType.Sphere, _head, new Vector3(0f, 0.03f, 0.02f), Vector3.zero, new Vector3(0.12f, 0.1f, 0.11f), fur, true);
            TrainingVisualUtils.CreatePart("Muzzle", PrimitiveType.Sphere, _head, new Vector3(0f, 0.01f, 0.07f), Vector3.zero, new Vector3(0.055f, 0.04f, 0.04f), fur, true);
            TrainingVisualUtils.CreatePart("Nose", PrimitiveType.Sphere, _head, new Vector3(0f, 0.022f, 0.09f), Vector3.zero, Vector3.one * 0.012f, pink, true);
            for (int s = -1; s <= 1; s += 2)
            {
                TrainingVisualUtils.CreatePart("Ear", PrimitiveType.Cube, _head, new Vector3(s * 0.035f, 0.085f, 0.01f), new Vector3(0f, 0f, 45f), new Vector3(0.03f, 0.03f, 0.012f), stripe, true);
                TrainingVisualUtils.CreatePart("Eye", PrimitiveType.Sphere, _head, new Vector3(s * 0.026f, 0.04f, 0.068f), Vector3.zero, new Vector3(0.018f, 0.014f, 0.01f), eye, true);
            }

            GameObject tailGo = new GameObject("Tail");
            tailGo.transform.SetParent(transform, false);
            tailGo.transform.localPosition = new Vector3(0.03f, 0.04f, -0.15f);
            _tail = tailGo.transform;
            TrainingVisualUtils.CreatePart("TailPart", PrimitiveType.Capsule, _tail, new Vector3(0.09f, 0f, -0.04f), new Vector3(0f, 0f, 90f), new Vector3(0.035f, 0.11f, 0.035f), stripe, true);
        }

        /// <summary>Sevilince: birkaç saniye mırlar.</summary>
        public void Pet()
        {
            _purr = 3.5f;
        }

        public void Tick(float dt, Vector3 playerPos)
        {
            if (_head == null) return;
            _purr = Mathf.Max(0f, _purr - dt);
            float time = Time.time + _seed;

            // Kuyruk: yavaş sallanır, mırlarken hızlanır
            float tailSpeed = _purr > 0f ? 6f : 1.4f;
            if (_tail != null) _tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * tailSpeed) * (_purr > 0f ? 30f : 18f), 0f);

            // Baş: yakında oyuncu varsa ona döner, yoksa hafifçe kıpırdar; mırlarken ele sürtünür
            Vector3 to = playerPos - _head.position;
            to.y = 0f;
            float yaw = Mathf.Sin(time * 0.5f) * 8f;
            float pitch = 8f;
            if (to.sqrMagnitude < 9f && to.sqrMagnitude > 0.0001f)
            {
                Vector3 local = transform.InverseTransformDirection(to.normalized);
                yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -70f, 70f);
                pitch = -10f;
            }
            if (_purr > 0f)
            {
                pitch = -18f + Mathf.Sin(time * 9f) * 6f;
                yaw += Mathf.Sin(time * 4.5f) * 12f;
            }
            _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(pitch, yaw, 0f), 1f - Mathf.Exp(-dt * 5f));
        }
    }
}
