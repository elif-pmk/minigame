using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Cenk Meydanı (Chapter III): veliaht şehzade ilk savaşını yönetir — önce komuta tepesinden emir verir, sonra hat yarılınca
    /// (isterse) kendisi hücuma kalkar. Birinci şahıs; kaybetme yok, sonuç değişir, oyun hep devam eder.
    /// 2026-12-05 kullanıcı kararı ("Baba savaşta ölsün."): yaşlı bey de meydandadır (BattlefieldFather.cs). Komutayı oğluna
    /// bırakmıştır; hat yarılınca ilk o atılır ve düşman bozulduğu anda düşer (her sonuçta). Savaş sonrası yürüyüşte şehzade
    /// babasının örtülü naaşını bulur; Alp Ağa ilk kez "Beyim." der — kahraman burada bey olur. Ondan önce herkes ona "şehzadem" der.
    ///
    /// Akış:
    ///  1. Şafak, komuta tepesinde atın üstünde (BattlefieldManager.cs): Alp Ağa gelir, saflar plana göre dizilidir, Lala konuşur.
    ///  2. Komuta (BattlefieldCommand.cs): 1-4 / yön tuşlarıyla bölüklere emir; sancaktar bayrakla işaret verir, mehter
    ///     ritmi değişir. Zamanlama önemli: düşman suya girince ok, suda saplanınca sipahi. Plan zorluğu değiştirir.
    ///  3. Hat yarılır (her zaman; yeri plana bağlı): azap dağılır, Turgut kuşatılır. Baba "Turgut'u orada bırakmam." deyip
    ///     önden iner, Alp Ağa "Beyim! Durun—!", sonra şehzadeye "Şehzadem, kalın burada!" — W ile babanın ardından hücum
    ///     (asıl yol) ya da E ile tepede kal; 20 sn beklenirse Lala "Baban gitti, şehzadem." der, at kendiliğinden yürür.
    ///  4. Hücum (BattlefieldCharge.cs): atla yokuş aşağı, sol tıkla kılıç; Turgut'a yetişince düşman bozulur. Ölüm yok.
    ///  5. Sonrası (BattlefieldAftermath.cs): duman, sessizlik; yaya olarak ölüler arasından yürü, askerlerin fısıltıları
    ///     (zehir meselesi; çözülmez), ırmak kıyısında babanın örtülü naaşı, Alp Ağa'nın "Beyim."i, kayıp raporu, elçi ya da
    ///     geri çekilen düşman, iç ses: "Ağırmış."
    ///  Satır beklemeleri Game.Core.DialogueInput ile (sol tık satırı geçirir; hücumda kapalı).
    ///     Sonra PlayerPrefs ch3_battle_done=1, ch3_battle_outcome (iyi | agir | pahali). Hub'a dönülmez: ekran kararır ve
    ///     Kâbus 3'e (NightmareFather) geçilir (EndOfStoryRoutine).
    /// Tab / View (geliştirici kısayolu) her an hub'a döndürür.
    /// </summary>
    public partial class BattlefieldManager : MonoBehaviour
    {
        public const string PrefsDone = "ch3_battle_done";
        public const string PrefsOutcome = "ch3_battle_outcome";

        public Camera mainCamera;

        // Bayrak renkleri (sancaktar aynı renkle işaret verir)
        private static readonly Color ColArchers = new Color(0.92f, 0.76f, 0.20f);
        private static readonly Color ColSipahi = new Color(0.75f, 0.08f, 0.08f);
        private static readonly Color ColAzap = new Color(0.16f, 0.48f, 0.24f);
        private static readonly Color ColAkinci = new Color(0.93f, 0.91f, 0.85f);
        private static readonly Color ColKaraca = new Color(0.12f, 0.13f, 0.24f);

        private BattlefieldPlan _plan;
        private BattlefieldWorld.Built _world;
        private BattlefieldHud _hud;
        private BattlefieldAudio _audio;
        private FirstPersonHorseRider _rider;
        private BattlefieldSword _sword;
        private FirstPersonController _walker;
        private Transform _figRoot;
        private Transform _bannerRoot;

        private BattlefieldRider _alp, _lala, _herald, _turgut;
        private BattlefieldBanner _beylik;
        private TroopUnit _archers, _sipahi, _azap, _akinci, _guards;
        private TroopUnit _enemy, _enemyCav, _flank, _breach, _stragglers;
        private readonly List<TroopUnit> _units = new List<TroopUnit>();

        private bool _leaving;
        private float _todT;          // 0 şafak → 1 erken sabah
        private float _todTarget;
        private float _todSpeed = 0.004f;
        private float _mist = 1f;
        private float _mistTarget = 1f;
        private bool _inAftermath;

        private struct Line
        {
            public string Speaker;
            public string Text;
            public float Dur;
            public BattlefieldRider Who;
        }

        private readonly Queue<Line> _callouts = new Queue<Line>();
        private float _calloutGap;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------
        private void Start()
        {
            _plan = BattlefieldPlan.ReadAndClear();
            Debug.Log("[Battlefield] Plan: saldırı=" + _plan.Attack + " tahmin=" + _plan.Guess + " gerçek=" + _plan.Actual
                      + " geçiş=" + _plan.Crossing + " kalite=" + _plan.Quality.ToString("0.00") + (_plan.FromCouncil ? "" : " (varsayılan)"));

            SetupCamera();
            _world = BattlefieldWorld.Build(transform, mainCamera);
            ApplyTimeOfDay();

            _figRoot = new GameObject("BF_Figures").transform;
            _figRoot.SetParent(transform, false);
            _bannerRoot = new GameObject("BF_Banners").transform;
            _bannerRoot.SetParent(transform, false);

            _audio = new BattlefieldAudio();
            _audio.Build(transform, BattlefieldWorld.Ground(0f, -46f) + Vector3.up * 3f, BattlefieldWorld.Ground(0f, 40f));

            _hud = new BattlefieldHud();
            _hud.Build();
            _hud.SetFadeImmediate(1f);

            SetupRider();
            CreateCommandFigures();
            CreateArmies();

            StartCoroutine(Flow());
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
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.farClipPlane = 420f;
            mainCamera.fieldOfView = 70f;
        }

        private void SetupRider()
        {
            GameObject go = new GameObject("BF_Rider");
            go.transform.SetParent(transform, false);
            _rider = go.AddComponent<FirstPersonHorseRider>();
            _rider.GroundHeight = BattlefieldWorld.Height;
            _rider.ClampPosition = ClampRide;
            _rider.lookOnly = true;
            _rider.allowZoom = true;
            _rider.Initialize(mainCamera, BattlefieldWorld.CommandSpot, 0f);
            _rider.SetPitch(6f);
            _sword = BattlefieldSword.Create(mainCamera, _rider);
            _sword.OnStrike += OnSwordStrike;
        }

        private static Vector3 ClampRide(Vector3 p)
        {
            // ırmağa girme (geçitler dahil; hücum bizim yakada geçer), vadiden çıkma
            float maxZ = BattlefieldWorld.RiverZ(p.x) - 7.5f;
            if (p.z > maxZ) p.z = maxZ;
            Vector2 c = new Vector2(p.x, p.z - 10f);
            float r = c.magnitude;
            if (r > 130f)
            {
                c = c / r * 130f;
                p.x = c.x;
                p.z = c.y + 10f;
            }
            return p;
        }

        private void CreateCommandFigures()
        {
            Vector3 spot = BattlefieldWorld.CommandSpot;
            // Alp Ağa arkadan gelir (sahnenin başında yolda), Lala solda, sancaktar sağda
            _alp = BattlefieldRider.Create("AlpAga", RiderStyle.AlpAga, spot + new Vector3(-14f, 0f, -16f), 30f, _figRoot);
            _lala = BattlefieldRider.Create("Lala", RiderStyle.Lala, spot + new Vector3(-2.6f, 0f, -2.8f), 10f, _figRoot);
            _herald = BattlefieldRider.Create("Sancaktar", RiderStyle.Herald, spot + new Vector3(3.0f, 0f, -0.8f), -5f, _figRoot);
            // keçe: Alp Ağa (yaşlı, doru at), Lala (oturan rig, kır at), sancaktar / ulak (genç, yağız at)
            AttachFeltRider(_alp, FeltCharacterId.Buyuk, FeltCharacterId.At2);
            AttachFeltRider(_lala, FeltCharacterId.Lala, FeltCharacterId.At3);
            AttachFeltRider(_herald, FeltCharacterId.Genc, FeltCharacterId.At4);

            // Beyliğin büyük sancağı (tepeye dikili)
            _beylik = BattlefieldBanner.Create("BeylikSancagi", _bannerRoot, new Color(0.58f, 0.08f, 0.08f), new Color(0.88f, 0.72f, 0.3f), 6.5f);
            _beylik.transform.position = BattlefieldWorld.Ground(spot.x + 5.5f, spot.z - 3.5f);

            CreateFather();
        }

        private Vector3 UnitSpot(string region, Vector3 localOffset)
        {
            Vector3 a = BattlefieldWorld.RegionAnchor(region);
            if (region == BattlefieldPlan.Yedek)
            {
                // yedekler tepenin eteğinde, yan yana
                return BattlefieldWorld.Ground(a.x + localOffset.x * 1.4f, a.z + localOffset.z * 0.4f);
            }
            return BattlefieldWorld.Ground(a.x + localOffset.x, a.z + localOffset.z);
        }

        private void CreateArmies()
        {
            _archers = new TroopUnit("Okcular", false, TroopKind.Archer, 36, 12, 1.3f, UnitSpot(_plan.Archers, new Vector3(0f, 0f, -8f)), 0f,
                new Color(0.62f, 0.46f, 0.22f), new Color(0.88f, 0.84f, 0.74f), Color.gray, ColArchers, _bannerRoot, 11);
            _sipahi = new TroopUnit("Sipahi", false, TroopKind.Lancer, 24, 8, 2.0f, UnitSpot(_plan.Sipahi, new Vector3(-12f, 0f, -14f)), 0f,
                new Color(0.55f, 0.10f, 0.10f), new Color(0.80f, 0.65f, 0.30f), new Color(0.36f, 0.22f, 0.13f), ColSipahi, _bannerRoot, 12);
            _azap = new TroopUnit("Azap", false, TroopKind.Spear, 60, 20, 1.1f, UnitSpot(_plan.Azap, new Vector3(0f, 0f, 4f)), 0f,
                new Color(0.34f, 0.40f, 0.22f), new Color(0.62f, 0.14f, 0.10f), Color.gray, ColAzap, _bannerRoot, 13);
            _akinci = new TroopUnit("Akinci", false, TroopKind.HorseArcher, 24, 8, 2.0f, UnitSpot(_plan.Akinci, new Vector3(12f, 0f, -14f)), 0f,
                new Color(0.60f, 0.56f, 0.46f), new Color(0.30f, 0.22f, 0.15f), new Color(0.50f, 0.30f, 0.15f), ColAkinci, _bannerRoot, 14);
            _guards = new TroopUnit("Muhafiz", false, TroopKind.Lancer, 8, 4, 2.2f, BattlefieldWorld.CommandSpot + new Vector3(0f, 0f, -10f), 0f,
                new Color(0.50f, 0.10f, 0.10f), new Color(0.85f, 0.70f, 0.30f), new Color(0.20f, 0.14f, 0.10f), ColSipahi, null, 15);

            Vector3 camp = BattlefieldWorld.CampCenter + new Vector3(0f, 0f, -12f);
            _enemy = new TroopUnit("Karaca", true, TroopKind.Shield, 80, 16, 1.15f, camp, 180f,
                new Color(0.18f, 0.20f, 0.32f), new Color(0.10f, 0.10f, 0.12f), Color.gray, ColKaraca, _bannerRoot, 21);
            _enemyCav = new TroopUnit("KaracaAtli", true, TroopKind.Lancer, 16, 8, 2.0f, camp + new Vector3(0f, 0f, 9f), 180f,
                new Color(0.26f, 0.20f, 0.30f), new Color(0.12f, 0.12f, 0.14f), new Color(0.18f, 0.14f, 0.12f), ColKaraca, null, 22);
            _flank = new TroopUnit("KaracaKoru", true, TroopKind.Spear, 24, 8, 1.2f, new Vector3(-84f, 0f, 30f), 90f,
                new Color(0.22f, 0.22f, 0.30f), new Color(0.12f, 0.11f, 0.12f), Color.gray, ColKaraca, _bannerRoot, 23);
            _breach = new TroopUnit("KaracaYarma", true, TroopKind.Shield, 22, 8, 1.2f, new Vector3(0f, 0f, 40f), 180f,
                new Color(0.18f, 0.20f, 0.32f), new Color(0.10f, 0.10f, 0.12f), Color.gray, ColKaraca, null, 24);
            _stragglers = new TroopUnit("KaracaDagınık", true, TroopKind.Spear, 10, 5, 2f, new Vector3(0f, 0f, 20f), 180f,
                new Color(0.20f, 0.22f, 0.32f), new Color(0.10f, 0.10f, 0.12f), Color.gray, ColKaraca, null, 25);
            _flank.SetAllHidden(true);
            _breach.SetAllHidden(true);
            _stragglers.SetAllHidden(true);

            _units.Add(_archers); _units.Add(_sipahi); _units.Add(_azap); _units.Add(_akinci); _units.Add(_guards);
            _units.Add(_enemy); _units.Add(_enemyCav); _units.Add(_flank); _units.Add(_breach); _units.Add(_stragglers);

            // Koru'ya konan bölük batıya (ormana/ovaya) bakar
            if (_plan.Archers == BattlefieldPlan.Koru) _archers.Yaw = 30f;
            if (_plan.Azap == BattlefieldPlan.Koru) _azap.Yaw = -40f;

            // Turgut akıncılarının önünde
            _turgut = BattlefieldRider.Create("Turgut", RiderStyle.Turgut, _akinci.Center + new Vector3(0f, 0f, 4f), 0f, _figRoot);
            AttachFeltRider(_turgut, FeltCharacterId.Genc, FeltCharacterId.At1);   // al at
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------
        private void Update()
        {
            float dt = Time.deltaTime;
            if (!_leaving && GameInput.ExitPressed && !MissionBriefing.IsOpen)
            {
                LeaveToHub();
                return;
            }

            _hud.Tick(dt);
            _audio.Tick(dt);
            TickCallouts(dt);

            if (!_inAftermath)
            {
                _todT = Mathf.MoveTowards(_todT, _todTarget, _todSpeed * dt);
                _mist = Mathf.MoveTowards(_mist, _mistTarget, 0.01f * dt);
                ApplyTimeOfDay();
            }
            BattlefieldWorld.TickMist(_world, mainCamera, Time.time, _mist);

            if (_commandActive) CommandTick(dt);
            if (_chargeActive)
            {
                ChargeTick(dt);
                HandleSwordInput();
            }
            if (_walkActive) WalkTick(dt);
            FatherTick(dt);
            UpdateFelt();
            TickVolleys(dt);

            float t = Time.time;
            for (int i = 0; i < _units.Count; i++) _units[i].Tick(dt, t);
            if (_turgut != null && _turgutFollows && !_inAftermath && _akinci != null)
            {
                Vector3 tp = _akinci.LiveCenter() + _akinci.Forward * 3.5f;
                if ((tp - _turgut.transform.position).sqrMagnitude > 4f) _turgut.RideTo(tp, Mathf.Max(2.5f, _turgutSpeed));
            }
        }

        private void LateUpdate()
        {
            float t = Time.time;
            for (int i = 0; i < _units.Count; i++) _units[i].Render(t);
            RenderVolleys();
            RenderAftermath();
        }

        private void ApplyTimeOfDay()
        {
            StoryTimeOfDay.Preset p = StoryTimeOfDay.Lerp(StoryTimeOfDay.Stage.Dawn, StoryTimeOfDay.Stage.EarlyMorning, Mathf.SmoothStep(0f, 1f, _todT));
            BattlefieldWorld.ApplyTime(_world, mainCamera, p, Mathf.Lerp(0.75f, 0.55f, _todT));
        }

        private void TickCallouts(float dt)
        {
            if (_calloutGap > 0f) _calloutGap -= dt;
            // sıradan gelen söz ekrandayken sol tık onu geçirir
            if (_calloutShowing && _hud.SubtitleVisible && DialogueInput.TryConsumeAdvance())
            {
                _calloutShowing = false;
                _hud.HideSubtitle();
                FeltStopTalk(_calloutWho);
            }
            if (_hud.SubtitleVisible || _calloutGap > 0f || _callouts.Count == 0) return;
            Line l = _callouts.Dequeue();
            _hud.Say(l.Speaker, l.Text, l.Dur);
            _calloutShowing = true;
            if (l.Who != null) l.Who.Talk(l.Dur * 0.8f);
            _calloutWho = l.Who;
            FeltTalk(l.Who, l.Dur * 0.8f);
            _calloutGap = 0.35f;
        }

        private bool _calloutShowing;

        /// <summary>Akış içindeki satır (sıra dışı): sıradaki söz geçirmesini kapatır.</summary>
        private void ShowLine(string speaker, string text, float dur)
        {
            _hud.Say(speaker, text, dur);
            _calloutShowing = false;
        }

        /// <summary>Satır bekleme (DialogueInput): sol tıkla erken biter, geçilen satırın altyazısı kapanır.</summary>
        private IEnumerator LineWait(float seconds)
        {
            float start = Time.time;
            yield return DialogueInput.Wait(seconds);
            if (Time.time - start < seconds - 0.02f) _hud.HideSubtitle();
        }

        /// <summary>Komuta anında kısa söz (sıraya girer; acil olan sırayı temizler).</summary>
        private void Callout(string speaker, string text, float dur, BattlefieldRider who = null, bool urgent = false)
        {
            if (urgent)
            {
                _callouts.Clear();
                _hud.HideSubtitle();
                _calloutGap = 0f;
            }
            if (_callouts.Count > 3) return;
            _callouts.Enqueue(new Line { Speaker = speaker, Text = text, Dur = dur, Who = who });
        }

        private IEnumerator SayWait(string speaker, string text, float dur, BattlefieldRider who = null, float gap = 0.35f)
        {
            ShowLine(speaker, text, dur);
            if (who != null) who.Talk(dur * 0.85f);
            FeltTalk(who, dur * 0.85f);
            yield return LineWait(dur + gap);
            FeltStopTalk(who);
        }

        private void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------
        private IEnumerator Flow()
        {
            yield return DawnPhase();
            yield return CommandPhase();
            yield return BreakPhase();
            if (_charged) yield return ChargePhase();
            else yield return StayPhase();
            yield return AftermathPhase();
            Finish();
        }

        private IEnumerator DawnPhase()
        {
            LockCursor();
            _hud.SetCinematic(true);
            _hud.SetControls("");
            _audio.SetWind(0.32f);
            _audio.SetMehter(0.22f);
            _todTarget = 0.15f;
            _hud.FadeTo(0f, 3.2f);
            _hud.Caption("Sınır ırmağı — şafak", 4.5f);
            yield return new WaitForSeconds(1.5f);

            MissionBriefing.Show(
                "CENK MEYDANI",
                "Karaca Bey sınır ırmağını geçmek üzere. Baban yanında, ama emri ilk kez sen veriyorsun. Saflar savaş meclisinde kararlaştırdığın gibi dizildi.",
                new[]
                {
                    "Komuta tepesinden ovayı izle. Sağ tık / LT ile dikkatle bak.",
                    "Bölüklere emir ver: 1 Okçular ateş, 2 Sipahi hücum, 3 Azap hattı tut, 4 Akıncı kanattan dolan / geri çekil.",
                    "Zamanlama önemli: düşman suya girince ok, suda saplanınca sipahi. Bölüklerin hâli sancaklarından okunur.",
                    "Hat yarılırsa karar senin. Hücumda W / Shift ile sür, fareyle yön ver, sol tıkla kılıç savur.",
                    "Savaş bitince meydanı yürüyerek geç; Alp Ağa ırmak kıyısında bekliyor."
                },
                "1-4 / Yön tuşları: Emir  •  Fare / Sağ çubuk: Bak  •  Sağ tık / LT: Dikkatle bak  •  H / Menu: Kart  •  Tab / View: Çıkış");
            ObjectiveHUD.Set("Şafak — komuta tepesi", "Saflar dizildi. Ordu emrini bekliyor.");

            // Alp Ağa arkadan atını sürüp gelir
            Vector3 spot = BattlefieldWorld.CommandSpot;
            _alp.RidePath(new[] { spot + new Vector3(-8f, 0f, -8f), spot + new Vector3(-3.2f, 0f, -0.6f) }, 3.2f);
            float wait = 0f;
            while (_alp.IsMoving && wait < 8f)
            {
                wait += Time.deltaTime;
                yield return null;
            }
            _alp.FacePoint(spot + new Vector3(0f, 0f, 30f));

            yield return SayWait(BattlefieldHud.SpeakerAlp, "“Beyim. Şehzadem. Saflar dediğiniz gibi dizildi.”", 3.2f, _alp);
            yield return SayWait(BattlefieldHud.SpeakerAlp, DeploymentLine(), 5.6f, _alp);
            yield return SayWait(BattlefieldHud.SpeakerAlp, ScoutLine(), 4.6f, _alp);
            _lala.FacePoint(_rider.transform.position);
            yield return SayWait(BattlefieldHud.SpeakerLala, "“Bu tepede ağabeyin duracaktı… Şimdi sen duruyorsun, şehzadem.”", 4.2f, _lala);
            yield return FatherDawnRoutine();
            _lala.FacePoint(spot + new Vector3(0f, 0f, 30f));
            _herald.FacePoint(_rider.transform.position);
            yield return SayWait(BattlefieldHud.SpeakerHerald, "“Emrinizi bayrakla gösteririm, şehzadem. Mehter duyurur.”", 3.4f, _herald);
            _herald.FacePoint(spot + new Vector3(0f, 0f, 30f));
            _hud.SetCinematic(false);
        }

        private string DeploymentLine()
        {
            return "“Okçular " + BattlefieldPlan.At(_plan.Archers) + ", azap " + BattlefieldPlan.At(_plan.Azap) + ". Sipahi "
                   + BattlefieldPlan.At(_plan.Sipahi) + ", Turgut'un akıncıları " + BattlefieldPlan.At(_plan.Akinci) + ".”";
        }

        private string ScoutLine()
        {
            if (_plan.Scouts <= 0) return "“Gözcü yollamadık. Irmağın öte yanı sis… Gözümüz kulağımız açık olsun, şehzadem.”";
            if (_plan.Scouts == 1) return "“Gözcümüz döndü. Kampta ateş çokmuş; nereden geçecekleri belli değil.”";
            return "“Gözcüler döndü. Gece kampta at kişnemesi çokmuş… Yola çıkınca ilk biz duyarız, şehzadem.”";

        }

        // ------------------------------------------------------------------
        // Bitiş
        // ------------------------------------------------------------------
        private string ComputeOutcome()
        {
            int initial = _archers.Initial + _sipahi.Initial + _azap.Initial + _akinci.Initial;
            int dead = _archers.DeadCount + _sipahi.DeadCount + _azap.DeadCount + _akinci.DeadCount;
            float loss = initial > 0 ? dead / (float)initial : 0f;
            if (_stayed) loss += 0.04f;
            _lossFraction = loss;
            if (loss < 0.15f) return "iyi";
            if (loss < 0.30f) return "pahali";
            return "agir";
        }

        private float _lossFraction;
        private string _outcome = "pahali";

        private void Finish()
        {
            PlayerPrefs.SetInt(PrefsDone, 1);
            PlayerPrefs.SetString(PrefsOutcome, _outcome);
            PlayerPrefs.Save();
            StartCoroutine(EndOfStoryRoutine());
        }

        private const string NextDefResource = "MiniGames/NightmareFather_Def";
        private const string NextFallbackScene = "NightmareFather_Scene";
        private const string NextFallbackId = "nightmare_father";

        /// <summary>
        /// Savaşın sonu: ekran kararır, ses söner, bey o gece uyur → Kâbus 3: Babanın Ruhu (NightmareFather).
        /// Hub'a hiçbir durumda dönülmez; sahne Build Settings'te yoksa yalnızca hata yazılır ve yine de denenir.
        /// Kutu, düğme ya da menü yok. Tab / View geliştirici kısayolu olarak kalır.
        /// </summary>
        private IEnumerator EndOfStoryRoutine()
        {
            ObjectiveHUD.Hide();
            _hud.HideSubtitle();
            _hud.SetPrompt(null);
            _hud.SetOrders(null);
            _hud.SetControls("");
            _hud.SetDot(false);
            _hud.FadeTo(1f, 0.6f);
            _audio.SetWind(0f);
            _audio.SetFire(0f);
            yield return new WaitForSeconds(2.4f);
            GoToNightmare();
        }

        private void GoToNightmare()
        {
            if (_leaving) return;
            _leaving = true;
            ObjectiveHUD.Hide();
            string scene = NextFallbackScene;
            string id = NextFallbackId;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(NextDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                if (!string.IsNullOrEmpty(def.miniGameId)) id = def.miniGameId;
            }
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[Battlefield] " + scene + " Build Settings'te yok — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
        }

        private void LeaveToHub()
        {
            if (_leaving) return;
            _leaving = true;
            ObjectiveHUD.Hide();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MiniGameSession.ReturnToHub();
        }

        private static float YawTo(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
