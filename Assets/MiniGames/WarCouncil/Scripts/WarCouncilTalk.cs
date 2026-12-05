using System.Collections;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.WarCouncil
{
    /// <summary>
    /// Otağdaki konuşmalar: kısa altyazı sırası, komutanların bakışı, raporlara ve taşlara yorumlar (Alp Ağa temkinli, Turgut
    /// hücumdan yana, Lala yarım cümleler), aralarda tartışma. Ağabeyin zehirlenmesi yalnızca kulak misafiri olunan, yarım
    /// kalan sözlerde geçer; hiçbir zaman görev ya da çözülecek bir soru olmaz:
    ///  - Alp Ağa ile Turgut baş başa fısıldaşır; bey yaklaşınca susarlar ("…şerbeti kim getirdi…", "Savaştan sonra, şehzadem.").
    ///  - Sakacı su döker, duraksar; bey herkesin ne içtiğine baktığını fark eder (isteğe bağlı: suyu Lala önce tadar).
    ///  - Turgut "Kimi Gülbahar Hatun diyor, kimi Nigâr Hatun. Kimi de…" der ve beye bakıp susar.
    ///  - Şafakta iki nefer fısıldaşır, şehzade çıkınca susar (WarCouncilManager.OutroRoutine).
    /// 2026-12-05 (kullanıcı kararı: baba savaşta ölür): baba masanın başında makamda oturur, az konuşur, kararı oğluna bırakır
    /// (WarCouncilFather.cs). Kahraman veliahttır: herkes ona "şehzadem", babaya "beyim" der.
    /// Satır beklemeleri Game.Core.DialogueInput ile: sol tık satırı geçirir (sıradaki satırlar dahil).
    /// Hiçbir söz planın doğru ya da yanlış olduğunu söylemez.
    /// </summary>
    public partial class WarCouncilManager
    {
        private class Line
        {
            public string Speaker;
            public WarFigure Who;
            public string Text;
            public float Seconds;
            public System.Action OnStart;
        }

        private readonly List<Line> _queue = new List<Line>();
        private float _busyUntil;
        private bool _queuedLineShowing; // ekrandaki satır sıradan mı geldi (sol tıkla Update'te geçilir)
        private WarFigure _speaker;
        private float _placementOpenedAt;

        // Bakış
        private bool _huddle = true;
        private readonly Dictionary<WarFigure, float> _gazeUntil = new Dictionary<WarFigure, float>();
        private readonly Dictionary<WarFigure, Vector3> _gazePoint = new Dictionary<WarFigure, Vector3>();

        // Yan olaylar
        private bool _eavesdropDone, _gossipDone, _servantDone, _drinking, _fatherLineDone;
        private bool _commentFires, _commentVillage;
        private readonly HashSet<ScoutId> _scoutCommented = new HashSet<ScoutId>();
        private float _nextCommentAt;
        private float _nextChatterAt;
        private int _chatterIndex;
        private float _huddleTalkTimer;
        private bool _asideRunning;

        private static readonly Vector3 TurgutHuddlePos = new Vector3(-2.05f, 0f, -0.5f);

        // ------------------------------------------------------------------
        // Altyazı sırası
        // ------------------------------------------------------------------

        private static float Duration(string text)
        {
            return Mathf.Clamp(1.8f + text.Length * 0.055f, 2.6f, 7.5f);
        }

        private void Enqueue(string speaker, WarFigure who, string text, float seconds = -1f, System.Action onStart = null)
        {
            _queue.Add(new Line { Speaker = speaker, Who = who, Text = text, Seconds = seconds > 0f ? seconds : Duration(text), OnStart = onStart });
        }

        private void ProcessQueue()
        {
            // Sıradan gelen satır ekrandayken sol tık onu geçirir
            if (_queuedLineShowing && Time.time < _busyUntil && DialogueInput.TryConsumeAdvance()) SkipLine();
            if (_queue.Count == 0 || Time.time < _busyUntil) return;
            Line l = _queue[0];
            _queue.RemoveAt(0);
            if (l.OnStart != null) l.OnStart();
            Say(l.Speaker, l.Who, l.Text, l.Seconds);
            _queuedLineShowing = true;
        }

        private void Say(string speaker, WarFigure who, string text, float seconds)
        {
            _hud.ShowSubtitle(speaker + text, seconds);
            _busyUntil = Time.time + seconds;
            _queuedLineShowing = false;
            if (_speaker != null && _speaker != who) FeltStopTalk(_speaker);
            _speaker = who;
            if (who != null) who.TalkFor(seconds - 0.4f);
            FeltTalk(who, seconds - 0.4f);
        }

        private IEnumerator SayWait(string speaker, WarFigure who, string text, float seconds = -1f)
        {
            while (Time.time < _busyUntil) yield return null;
            float s = seconds > 0f ? seconds : Duration(text);
            Say(speaker, who, text, s);
            yield return LineWait(s + 0.25f);
        }

        /// <summary>Satır bekleme (DialogueInput): sol tıkla erken biter; geçilen satırın altyazısı kapanır.</summary>
        private IEnumerator LineWait(float seconds)
        {
            float start = Time.time;
            yield return DialogueInput.Wait(seconds);
            if (Time.time - start < seconds - 0.02f) SkipLine();
        }

        private void SkipLine()
        {
            _queuedLineShowing = false;
            if (Time.time < _busyUntil)
            {
                _busyUntil = Time.time;
                if (_speaker != null) _speaker.StopTalking();
                FeltStopTalk(_speaker);
                _hud.HideSubtitle();
            }
        }

        private bool Idle()
        {
            return _queue.Count == 0 && Time.time >= _busyUntil + 0.6f && !_asideRunning && _reading < 0;
        }

        // ------------------------------------------------------------------
        // Bakış
        // ------------------------------------------------------------------

        private void GazeOverride(WarFigure f, Vector3 point, float seconds)
        {
            if (f == null) return;
            _gazeUntil[f] = Time.time + seconds;
            _gazePoint[f] = point;
        }

        private void UpdateGaze()
        {
            if (mainCamera == null) return;
            Vector3 cam = mainCamera.transform.position;
            Vector3 focus = _held != null ? _held.T.position : _env.MapCenter;
            Gaze(_alp, cam, _huddle ? _turgut.HeadPosition : focus);
            Gaze(_turgut, cam, _huddle ? _alp.HeadPosition : focus);
            Gaze(_lala, cam, cam);
            if (_father != null) Gaze(_father, cam, _phase == Phase.Dawn ? cam : focus);
            Gaze(_scout, cam, _env.MapCenter);
            Gaze(_servant, cam, _env.CupHome);
        }

        private void Gaze(WarFigure f, Vector3 cam, Vector3 idle)
        {
            if (f == null) return;
            if (_gazeUntil.TryGetValue(f, out float until) && Time.time < until)
            {
                f.SetLookAt(true, _gazePoint[f]);
                return;
            }
            bool speaking = f == _speaker && Time.time < _busyUntil;
            f.SetLookAt(true, speaking ? cam : idle);
        }

        // ------------------------------------------------------------------
        // Açılış
        // ------------------------------------------------------------------

        private IEnumerator OpeningTalk()
        {
            yield return new WaitForSeconds(0.6f);
            yield return SayWait(WarCouncilHud.SpeakerLala, _lala, "Raporlar masada, şehzadem. Gece boyu geldiler.");
            yield return FatherOpeningRoutine();
            yield return SayWait(WarCouncilHud.SpeakerThought, null, "<i>Babamın masası. Babamın adamları. Hepsi bana bakıyor; babam da.</i>", 4.0f);
        }

        // ------------------------------------------------------------------
        // Rapor ve taş yorumları
        // ------------------------------------------------------------------

        private void CommentOnNote(IntelNote n)
        {
            if (n.Initial && n.Region == WarRegions.Tepe && !_commentFires)
            {
                _commentFires = true;
                Enqueue(WarCouncilHud.SpeakerAlp, _alp, "Ateş saymak kolaydır, şehzadem. Ateşin başındaki adamı saymak zor. Karaca bu oyunu bilir.");
                Enqueue(WarCouncilHud.SpeakerTurgut, _turgut, "Ya da ateş neredeyse adam da oradadır. Bazen iş bu kadar basittir.");
            }
            else if (n.Initial && n.Region == WarRegions.Koy && !_commentVillage)
            {
                _commentVillage = true;
                Enqueue(WarCouncilHud.SpeakerLala, _lala, "Korkmuş adam her sesi düşman sanır, şehzadem. Ama bazen düşman gerçekten oradadır.");
            }

            if (n.HasScout && !_scoutCommented.Contains(n.Scout))
            {
                _scoutCommented.Add(n.Scout);
                switch (n.Scout)
                {
                    case ScoutId.KaraHasan:
                        Enqueue(WarCouncilHud.SpeakerAlp, _alp, "Hasan'ı babanızın gençliğinden bilirim. Gördüğünü söyler, fazlasını söylemez.");
                        break;
                    case ScoutId.DeliBayram:
                        Enqueue(WarCouncilHud.SpeakerTurgut, _turgut, "Bayram mı? Bu eri tanırım, abartır. Üç atlıyı bölük yapar.");
                        break;
                    default:
                        Enqueue(WarCouncilHud.SpeakerLala, _lala, "Mehmed genç; gözü keskin ama sabrı az. Yarısını görür, yarısını tahmin eder.");
                        break;
                }
            }
        }

        private void OnPlaced(WarPiece p, string region)
        {
            if (!_placementOpen) OpenPlacement();
            if (!_fatherLineDone && region != WarRegions.Yedek)
            {
                _fatherLineDone = true;
                _nextCommentAt = Time.time + 6f;
                // Baba masanın başında oturur ama söze karışmaz; şehzade ister istemez ona bakar.
                Enqueue(WarCouncilHud.SpeakerLala, _lala, "<i>(alçak sesle)</i> Babana bakma, şehzadem. Sana bıraktı.", 3.2f,
                    () => { if (_father != null) GazeOverride(_lala, _father.HeadPosition, 2.0f); });
                return;
            }
            if (Time.time < _nextCommentAt || _queue.Count > 1) return;

            List<Line> opts = new List<Line>();
            bool ford = region == WarRegions.GecitBati || region == WarRegions.GecitDogu;
            string k = p.Key;
            if (k == "hucum")
            {
                if (ford)
                {
                    Opt(opts, true, "Geçitten! Doğrudan, şehzadem! Su diz boyu.");
                    Opt(opts, false, "Geçidi seçtiysek tez geçmeli. Suda oyalanan ölür.");
                }
                else if (region == WarRegions.Tepe)
                {
                    Opt(opts, false, "Tepeye yüklenmek pahalıdır, şehzadem. Ama alınırsa vadi bizimdir.");
                    Opt(opts, true, "Tepeye mi? Yokuşta at yorulur… ama olsun!");
                }
                else if (region == WarRegions.Koru)
                {
                    Opt(opts, true, "Korudan, arkalarından! Hah!");
                    Opt(opts, false, "Koruda saf tutulmaz, şehzadem. Savaş dağılır, kimse kimseyi görmez.");
                }
            }
            else if (k == "dusman")
            {
                if (region == WarRegions.Kamp)
                {
                    Opt(opts, true, "Ordugâhta uyuyorlar, size söylüyorum!");
                    Opt(opts, false, "Ateşe bakan ateşi görür, şehzadem.");
                }
                else if (region == WarRegions.Tepe)
                {
                    Opt(opts, false, "Ben de öyle düşünürdüm. …Düşünürdüm.");
                    Opt(opts, true, "Tepe mi? Karaca o kadar sabırlı değil.");
                }
                else if (region == WarRegions.Koru)
                {
                    opts.Add(new Line { Speaker = WarCouncilHud.SpeakerLala, Who = _lala, Text = "Köylülerin duyduğu sesler…" });
                    Opt(opts, true, "Bizim yakada, koruda mı? O kadar cüretkâr mı?");
                }
                else if (ford)
                {
                    Opt(opts, true, "O hâlde onları suda karşılarız!");
                    Opt(opts, false, "Geçidi tutan ırmağı tutar. Karaca bunu bilir.");
                }
            }
            else if (region == WarRegions.Yedek)
            {
                if (k == "akinci") Opt(opts, true, "Akıncı yedekte mi? Akıncı beklemez, şehzadem, salınır!");
                else Opt(opts, false, "Yedek iyidir. İlk hücum hep yanlış yere gider.");
            }
            else if (k == "sipahi")
            {
                if (ford)
                {
                    Opt(opts, false, "Sipahiyi suya sokma, şehzadem. Suda at ağırlaşır.");
                    Opt(opts, true, "Sipahi geçidi bir hamlede alır!");
                }
                else if (region == WarRegions.Koru) Opt(opts, false, "Ağaç arasında mızrak işe yaramaz, şehzadem.");
                else Opt(opts, true, "Sipahi tepeye çıkarsa vadiyi görür. Görmek yarı zaferdir.");
            }
            else if (k == "okcu")
            {
                if (region == WarRegions.Tepe)
                {
                    Opt(opts, false, "Tepede okçu, iyi. Tepeyi önce biz tutarsak.");
                    Opt(opts, true, "Okçu tepede bekler, savaş aşağıda biter.");
                }
                else if (ford) Opt(opts, true, "Okçular geçidin başında; suya gireni tek tek alırlar.");
                else Opt(opts, false, "Koruda okçu ok atamaz, şehzadem; dal tutar.");
            }
            else if (k == "azap")
            {
                if (region == WarRegions.Koru) Opt(opts, false, "Azaplar koruda iyi saklanır. Ama koruda düşman varsa ilk onlar görür.");
                else if (ford) Opt(opts, false, "Azaplar geçidi tutar, şehzadem. Kazık çaksınlar.");
                else Opt(opts, true, "Yayayı tepeye mi? Çıkana kadar savaş biter, şehzadem.");
            }
            else if (k == "akinci")
            {
                if (region == WarRegions.Koru) Opt(opts, true, "Akıncı korudan dolanır, arkalarına çıkar. Bana bırakın!");
                else if (ford) Opt(opts, true, "Akıncıyı bana verin, şehzadem; gün ağarmadan karşı yakaya geçeriz!");
                else Opt(opts, false, "Akıncıyı tepeye koyarsan dizginini kim tutar, şehzadem?");
            }

            if (opts.Count == 0) return;
            Line pick = opts[Random.Range(0, opts.Count)];
            Enqueue(pick.Speaker, pick.Who, pick.Text);
            _nextCommentAt = Time.time + 7f;
        }

        private void Opt(List<Line> opts, bool turgut, string text)
        {
            opts.Add(new Line
            {
                Speaker = turgut ? WarCouncilHud.SpeakerTurgut : WarCouncilHud.SpeakerAlp,
                Who = turgut ? _turgut : _alp,
                Text = text
            });
        }

        // ------------------------------------------------------------------
        // Yan olaylar ve tartışma
        // ------------------------------------------------------------------

        private void UpdateAsides()
        {
            // Açılışta Alp Ağa ile Turgut baş başa fısıldaşır
            if (_huddle)
            {
                _huddleTalkTimer -= Time.deltaTime;
                if (_huddleTalkTimer <= 0f)
                {
                    _huddleTalkTimer = Random.Range(1.4f, 2.6f);
                    if (Random.value < 0.5f) { _turgut.TalkFor(1.2f); FeltTalk(_turgut, 1.2f); }
                    else { _alp.TalkFor(1.0f); FeltTalk(_alp, 1.0f); }
                }
            }

            if (!_eavesdropDone && _player != null)
            {
                Vector3 pp = _player.transform.position;
                float d = Mathf.Min(Flat(pp, _alp.transform.position), Flat(pp, _turgut.transform.position));
                if ((d < 2.5f || _sceneTime > 40f) && !_asideRunning)
                {
                    _eavesdropDone = true;
                    StartCoroutine(EavesdropRoutine());
                    return;
                }
            }

            if (!_servantDone && !_asideRunning && _sceneTime > 70f && (!_placementOpen || Time.time > _placementOpenedAt + 15f) && Idle())
            {
                _servantDone = true;
                StartCoroutine(ServantRoutine());
                return;
            }

            if (!_gossipDone && _placementOpen && _servantDone && !_asideRunning && Time.time > _placementOpenedAt + 45f && Idle())
            {
                _gossipDone = true;
                StartCoroutine(GossipRoutine());
                return;
            }

            // Ara ara tartışma (sırayla; tükenince susarlar)
            if (_placementOpen && Idle() && Time.time >= _nextChatterAt && _held == null)
            {
                if (_nextChatterAt <= 0f)
                {
                    _nextChatterAt = Time.time + 14f;
                    return;
                }
                _nextChatterAt = Time.time + Random.Range(18f, 25f);
                Chatter();
            }
        }

        private void Chatter()
        {
            switch (_chatterIndex++)
            {
                case 0:
                    Enqueue(WarCouncilHud.SpeakerTurgut, _turgut, "Bekleyen kaybeder, şehzadem. Değil mi, beyim?", -1f,
                        () => { if (_father != null) GazeOverride(_turgut, _father.HeadPosition, 2.5f); });
                    if (_father != null)
                        Enqueue(WarCouncilHud.SpeakerFather, _father, "Ona sor.", 2.2f, () => _father.Nod(0.8f));
                    break;
                case 1: Enqueue(WarCouncilHud.SpeakerAlp, _alp, "Acele işe şeytan karışır. Babanız hep böyle der."); break;
                case 2: Enqueue(WarCouncilHud.SpeakerAlp, _alp, "Karaca yaşlı kurttur. Ateşi bir yerde yakar, sürüyü başka yerde tutar."); break;
                case 3: Enqueue(WarCouncilHud.SpeakerTurgut, _turgut, "Geçidi tutan ırmağı tutar, ırmağı tutan vadiyi!"); break;
                case 4:
                    Enqueue(WarCouncilHud.SpeakerAlp, _alp, "Ağabeyiniz bu masada hep sağımda dururdu.", 3.4f, () => _alp.LookDown(4f));
                    break;
                case 5: Enqueue(WarCouncilHud.SpeakerLala, _lala, "Kim ne derse desin, karar senin, şehzadem. Ben yalnızca yaşlıyım."); break;
                case 6: Enqueue(WarCouncilHud.SpeakerAlp, _alp, "Yedeksiz savaşa giren, ikinci saatte dua eder."); break;
                case 7: Enqueue(WarCouncilHud.SpeakerTurgut, _turgut, "Sabaha kadar düşünürsek sabah bizi düşünmez, şehzadem."); break;
                case 8:
                    if (_father != null)
                        Enqueue(WarCouncilHud.SpeakerFather, _father, "<i>(öksürür)</i> …Devam edin.", 2.6f, () => _father.Cough(1.6f));
                    break;
            }
        }

        private IEnumerator EavesdropRoutine()
        {
            _asideRunning = true;
            while (Time.time < _busyUntil) yield return null;
            Say(WarCouncilHud.SpeakerTurgut, _turgut, "<i>(alçak sesle)</i> …şerbeti kim getirdi, onu da konuşan yok. O gece sofrada—", 3.8f);
            yield return LineWait(3.0f);
            _huddle = false;
            _turgut.StopTalking();
            FeltStopTalk(_turgut);
            _alp.FacePoint(_env.MapCenter, false);
            _turgut.FacePoint(_env.MapCenter, false);
            GazeOverride(_alp, mainCamera.transform.position, 3.5f);
            GazeOverride(_turgut, mainCamera.transform.position, 1.6f);
            yield return new WaitForSeconds(0.9f);
            _turgut.LookDown(2.6f);
            Say(WarCouncilHud.SpeakerAlp, _alp, "Şehzadem.", 1.6f);
            yield return LineWait(1.9f);
            Say(WarCouncilHud.SpeakerAlp, _alp, "Savaştan sonra, şehzadem. Önce savaş.", 3.2f);
            yield return LineWait(3.5f);
            // Turgut masanın doğusundaki yerine geçer (direğin kuzeyinden dolanarak)
            _turgut.WalkPath(new[] { new Vector3(-1.7f, 0f, 0.6f), new Vector3(1.7f, 0f, 0.6f), _env.TurgutPos }, 1.2f);
            Say(WarCouncilHud.SpeakerThought, null, "<i>Sustular. Ben yaklaşınca hep susuyorlar.</i>", 3.6f);
            yield return LineWait(3.8f);
            float guard = 0f;
            while (_turgut.IsWalking && guard < 8f)
            {
                guard += Time.deltaTime;
                yield return null;
            }
            _turgut.FacePoint(_env.MapCenter, false);
            _asideRunning = false;
        }

        private IEnumerator GossipRoutine()
        {
            _asideRunning = true;
            GazeOverride(_turgut, _alp.HeadPosition, 3.6f);
            Say(WarCouncilHud.SpeakerTurgut, _turgut, "<i>(Alp Ağa'ya)</i> Ordugâhta kimi Gülbahar Hatun diyor, kimi Nigâr Hatun. Kimi de…", 4.2f);
            yield return LineWait(3.8f);
            GazeOverride(_turgut, mainCamera.transform.position, 1.4f);
            yield return new WaitForSeconds(1.2f);
            _turgut.LookDown(2.6f);
            GazeOverride(_alp, _turgut.HeadPosition, 3f);
            Say(WarCouncilHud.SpeakerAlp, _alp, "Kimi de çenesini tutar, Turgut.", 2.8f);
            yield return LineWait(3.2f);
            Say(WarCouncilHud.SpeakerThought, null, "<i>Kimi de… Bitirmedi. Bitirmesine gerek yok.</i>", 3.6f);
            yield return LineWait(3.8f);
            _asideRunning = false;
        }

        private IEnumerator ServantRoutine()
        {
            _asideRunning = true;
            _servant.transform.position = _env.DoorInside;
            _servant.SetVisible(true);
            _audio.Play("flap", 0.35f);
            Vector3[] inPath = { new Vector3(-1.3f, 0f, 1.6f), new Vector3(-2.35f, 0f, -1.6f), _env.ServantPour };
            _servant.WalkPath(inPath, 1.1f);
            float guard = 0f;
            while (_servant.IsWalking && guard < 15f)
            {
                guard += Time.deltaTime;
                yield return null;
            }
            _servant.FacePoint(_env.CupHome, false);
            yield return new WaitForSeconds(0.4f);
            _servant.HoldArm(true);
            yield return new WaitForSeconds(0.5f);
            _audio.Play("pour", 0.8f);
            yield return new WaitForSeconds(1.3f);
            _env.SetCupFilled(true);
            _servant.HoldArm(false);

            // Duraksar: önce beye, sonra Lala'ya bakar
            GazeOverride(_servant, mainCamera.transform.position, 1.5f);
            yield return new WaitForSeconds(1.4f);
            GazeOverride(_servant, _lala.HeadPosition, 1.3f);
            yield return new WaitForSeconds(1.2f);
            while (Time.time < _busyUntil) yield return null;
            Say(WarCouncilHud.SpeakerThought, null, "<i>Eli titriyor. Herkes ne içtiğime bakıyor… ya da kime ne içirdiğime.</i>", 4.6f);
            _servant.Bow(1.2f);
            yield return LineWait(1.2f);

            if (_env.CupCollider != null) _env.CupCollider.enabled = true;
            _asideRunning = false;

            Vector3[] outPath = { new Vector3(-2.35f, 0f, -1.6f), new Vector3(-1.3f, 0f, 1.6f), _env.DoorInside, _env.DoorOutside + Vector3.right * 2f };
            _servant.WalkPath(outPath, 1.2f);
            guard = 0f;
            while (_servant.IsWalking && guard < 15f)
            {
                guard += Time.deltaTime;
                yield return null;
            }
            _servant.SetVisible(false);
        }

        private IEnumerator DrinkRoutine()
        {
            if (_drinking) yield break;
            _drinking = true;
            _asideRunning = true;
            if (_env.CupCollider != null) _env.CupCollider.enabled = false;
            _hud.SetPrompt(null);
            LockPlayer(true, true);
            _queue.Clear();

            yield return SayWait(WarCouncilHud.SpeakerLala, _lala, "Dur, şehzadem.", 1.6f);
            _lala.SetBlockerEnabled(false);
            Vector3 lalaHome = _lala.transform.position;
            _lala.WalkPath(new[] { new Vector3(-1.25f, 0f, -2.6f) }, 1.1f);
            float guard = 0f;
            while (_lala.IsWalking && guard < 6f)
            {
                guard += Time.deltaTime;
                yield return null;
            }
            _lala.FacePoint(_env.CupHome, false);
            _lala.HoldArm(true);
            yield return new WaitForSeconds(0.5f);
            yield return MoveCup(() => _lala.HandPosition + Vector3.down * 0.03f, 0.5f);
            Say(WarCouncilHud.SpeakerLala, _lala, "Önce ben. Yaşlı adamın boğazı çabuk kurur.", 3.0f);
            yield return MoveCup(() => _lala.HeadPosition + _lala.transform.forward * 0.12f + Vector3.down * 0.08f, 0.7f);
            yield return HoldCup(() => _lala.HeadPosition + _lala.transform.forward * 0.12f + Vector3.down * 0.08f, 1.2f);
            yield return MoveCup(() => _lala.HandPosition + Vector3.down * 0.03f, 0.5f);
            yield return new WaitForSeconds(0.5f);
            yield return MoveCup(() => _env.CupHome, 0.5f);
            _lala.HoldArm(false);
            _lala.WalkPath(new[] { lalaHome }, 1.0f);
            while (Time.time < _busyUntil) yield return null;

            // Bey içer
            yield return MoveCup(() => mainCamera.transform.position + mainCamera.transform.forward * 0.22f - mainCamera.transform.up * 0.07f, 0.6f);
            _audio.Play("pour", 0.25f);
            yield return HoldCup(() => mainCamera.transform.position + mainCamera.transform.forward * 0.22f - mainCamera.transform.up * 0.07f, 1.1f);
            _env.SetCupFilled(false);
            yield return MoveCup(() => _env.CupHome, 0.6f);
            _env.Cup.position = _env.CupHome;
            yield return SayWait(WarCouncilHud.SpeakerThought, null, "<i>Su. Yalnızca su.</i>", 2.8f);

            guard = 0f;
            while (_lala.IsWalking && guard < 6f)
            {
                guard += Time.deltaTime;
                yield return null;
            }
            _lala.FacePoint(_env.MapCenter, false);
            _lala.SetBlockerEnabled(true);
            if (_phase == Phase.Council) LockPlayer(false);
            Progress();
            _asideRunning = false;
        }

        private IEnumerator MoveCup(System.Func<Vector3> target, float seconds)
        {
            Vector3 from = _env.Cup.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, seconds))
            {
                _env.Cup.position = Vector3.Lerp(from, target(), Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            _env.Cup.position = target();
        }

        private IEnumerator HoldCup(System.Func<Vector3> target, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                _env.Cup.position = target();
                yield return null;
            }
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
