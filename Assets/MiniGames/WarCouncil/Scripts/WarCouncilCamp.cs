using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Story;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.WarCouncil
{
    /// <summary>
    /// Ordugâh girişi ve şafak (Chapter III'ün açılışı; 2026-12-05 kullanıcı kararı: ziyafet, haber ve kılıç kuşanma sahneleri
    /// oynanmaz, bölüm seferde başlar, ağabeyin ölümü askerlerden öğrenilir. İkinci karar: "Baba savaşta ölsün." — baba yatalak
    /// değildir; yaşına rağmen seferi kendisi yönetir, kahraman veliahttır ve meydanda babası düşünce bey olur).
    ///  - "Dört yıl sonra"dan sonra akşamüstü ordugâhın kuzey ucunda açılır (ırmağa, Karaca'nın ateşlerine bakarak). Görev: "Otağa git".
    ///  - Yolda iki kaçınılmaz konuşma: ateş başında fısıldaşan iki nefer (yaşlı bey oğlunu gömüp bu yaşta sefere çıktı, attan
    ///    inerken öksürüyordu; küçüğü veliaht yaptı; veliaht ziyafette şerbetten sonra gece yarısı kıvranıp sabahı görmedi, hekimin
    ///    "yemekten dokundu"su; şehzade yaklaşınca "Sus. Şehzade geçiyor."), otağ kapısında su getiren çocuğun önce kendisi
    ///    içmesi ve yarım kalan "kimi Gülbahar, kimi Nigâr…"; kapıda Lala babanın öksürüğünü söyler.
    ///    Kahraman kadeh değişimini yalnızca iç sesle, tek bir hatırlanan sözle bilir.
    ///  - İsteğe bağlı [E] Konuş (konuşma başına en fazla iki soru, [1] / [2]; ikinci soruya çoğunlukla kaçamak cevap): yaşlı sipahi,
    ///    hekim, aşçı, saka çocuğu, üvey kardeşler, kapıda Lala; bir de akıncı ateşinin yanından geçerken fısıltı.
    ///  - Kapıda Lala karşılar → [E] Otağa gir → perde açılır, Lala önden girer, oyuncu yürüyerek girer → çok kısa kararma (ışık
    ///    gece iç mekânına döner) → meclis (IntroRoutine, değişmedi).
    ///  - Şafak: oyuncu otağdan kendi yürüyerek çıkar → iki neferin fısıltısı (yaşlı bey ön safta duracak) → baba atının üstünde
    ///    bekler, iki söz söyler, önden ırmağa sürer → "Atına bin" → [E] Atına bin → kararma → Battlefield.
    /// Zehir hiçbir zaman görev olmaz ve hiçbir satır cevabı vermez (docs/senaryo-zehir.md).
    /// </summary>
    public partial class WarCouncilManager
    {
        private const float CampHintDelay = 32f;

        private class CampTalk
        {
            public string Key;
            public WarFigure Who;
            public WarFigure Who2;
            public bool Enabled = true;
            public bool Greeted;
            public bool Open;
            public readonly List<Line> Greeting = new List<Line>();
            public readonly string[] Questions = new string[2];
            public readonly List<Line>[] Answers = { new List<Line>(), new List<Line>() };
            public readonly bool[] Asked = new bool[2];
            public bool Exhausted => Asked[0] && Asked[1];
        }

        private readonly Dictionary<string, CampTalk> _talks = new Dictionary<string, CampTalk>();
        private CampTalk _activeTalk;
        private readonly List<WarFigure> _prologueFigures = new List<WarFigure>();

        private WarFigure _gA1, _gA2, _oldSipahi, _hekim, _cook, _boy, _brother1, _brother2, _akinci1, _akinci2, _seyis;

        private bool _campBeat;
        private bool _beatA, _beatADone, _beatB, _beatBDone, _akinciDone, _brothersBehindDone;
        private bool _enterOpen, _entering, _councilStarting;
        private float _campBest = float.MaxValue;

        private bool _dawnWhisperStarted, _dawnWhisperDone, _horseReady, _seyisGreeted;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private static string R(string id, string stage, int index)
        {
            string[] lines = PoisonRumors.Lines(id, stage);
            return index >= 0 && index < lines.Length ? lines[index] : string.Empty;
        }

        private static Line L(string speaker, WarFigure who, string text, System.Action onStart = null)
        {
            return new Line { Speaker = speaker, Who = who, Text = text, Seconds = Duration(text), OnStart = onStart };
        }

        private WarFigure CampFigure(string name, WarFigureStyle style, Vector3 pos, Transform root, int variant, Vector3 face)
        {
            WarFigure f = WarFigure.Create(name, style, pos, root, variant);
            f.FacePoint(face, true);
            f.AddBlocker();
            _prologueFigures.Add(f);
            return f;
        }

        private void CreateCampFigures()
        {
            Transform root = new GameObject("WC_CampFigures").transform;
            root.SetParent(transform, false);
            const string W = PoisonRumors.StageWar;
            const string E = PoisonRumors.StageEarly;

            Vector3 fire = _env.GossipFire;
            _gA1 = CampFigure("Nefer_Fisilti_A", WarFigureStyle.Soldier, new Vector3(-0.7f, 0f, 18.1f), root, 3, fire);
            _gA2 = CampFigure("Nefer_Fisilti_B", WarFigureStyle.Soldier, new Vector3(-3.0f, 0f, 17.9f), root, 4, fire);

            Vector3 sipahiFire = new Vector3(5f, 0f, 12f);
            _oldSipahi = CampFigure("YasliSipahi", WarFigureStyle.Soldier, new Vector3(6.0f, 0f, 11.0f), root, 0, sipahiFire);

            Vector3 hs = _env.HekimStation;
            _hekim = CampFigure("Hekim", WarFigureStyle.Hekim, hs, root, 0, hs + new Vector3(0.9f, 0f, 0.9f));

            Vector3 cp = _env.CauldronPos;
            _cook = CampFigure("Asci", WarFigureStyle.Cook, cp + new Vector3(1.1f, 0f, 0.4f), root, 0, cp);

            Vector3 bp = _env.BarrelPos;
            _boy = CampFigure("SakaCocugu", WarFigureStyle.Boy, bp + new Vector3(0.2f, 0f, 0.95f), root, 0, bp);

            Vector3 horses = new Vector3(-4.5f, 0f, 13.9f);
            _brother1 = CampFigure("UveyKardes_1", WarFigureStyle.Noble, new Vector3(-1.9f, 0f, 11.9f), root, 0, horses);
            _brother2 = CampFigure("UveyKardes_2", WarFigureStyle.Noble, new Vector3(-2.8f, 0f, 11.1f), root, 1, horses);

            Vector3 akFire = _env.AkinciFire;
            _akinci1 = CampFigure("Akinci_A", WarFigureStyle.Soldier, akFire + new Vector3(-1.0f, 0f, 0.8f), root, 5, akFire);
            _akinci2 = CampFigure("Akinci_B", WarFigureStyle.Soldier, akFire + new Vector3(0.9f, 0f, 1.0f), root, 6, akFire);

            // Keçe rig'ler (eşleme: WarCouncilFelt.cs)
            AttachFelt(_gA1, FeltCharacterId.Genc);
            AttachFelt(_gA2, FeltCharacterId.Genc);
            AttachFelt(_oldSipahi, FeltCharacterId.Buyuk);   // yaşlı asker
            AttachFelt(_hekim, FeltCharacterId.Buyuk);
            AttachFelt(_cook, FeltCharacterId.Buyuk);
            AttachFelt(_boy, FeltCharacterId.Cocuk);         // saka çocuğu, ibrik görünür
            AttachFelt(_brother1, FeltCharacterId.Genc);     // üvey kardeşler (yetişkin)
            AttachFelt(_brother2, FeltCharacterId.Genc);
            AttachFelt(_akinci1, FeltCharacterId.Genc);
            AttachFelt(_akinci2, FeltCharacterId.Genc);

            // Şafakta Kır'ı tutan seyis (ordugâh girişinde görünmez). 2D Kır yanını otağ kapısına (batıya) gösterdiği için
            // seyis atın başında, kapı tarafında durur (doğu yanında dursa düz keçe atın arkasında kalırdı).
            _seyis = WarFigure.Create("Seyis", WarFigureStyle.Scout, _env.KirPos + new Vector3(-0.9f, 0f, 1.4f), root, 0);
            _seyis.FacePoint(_env.KirPos + new Vector3(0f, 0f, 1.0f), true);
            _seyis.AddBlocker();
            AttachFelt(_seyis, FeltCharacterId.Genc);
            _seyis.SetVisible(false);

            // --- Konuşmalar ---
            CampTalk t = NewTalk("sipahi", _oldSipahi);
            t.Greeting.Add(L(WarCouncilHud.SpeakerOldSipahi, _oldSipahi, R("asker", W, 6)));
            t.Questions[0] = "Babamı en son ne zaman gördün?";
            t.Answers[0].Add(L(WarCouncilHud.SpeakerOldSipahi, _oldSipahi, R("asker", W, 7)));
            t.Questions[1] = "O gece ziyafette miydin?";
            t.Answers[1].Add(L(WarCouncilHud.SpeakerOldSipahi, _oldSipahi, R("asker", W, 8)));
            t.Answers[1].Add(L(WarCouncilHud.SpeakerOldSipahi, _oldSipahi, PoisonRumors.Deflect("asker"), () => _oldSipahi.LookDown(3f)));

            t = NewTalk("hekim", _hekim);
            t.Greeting.Add(L(WarCouncilHud.SpeakerHekim, _hekim, R("hekim", W, 0)));
            t.Greeting.Add(L(WarCouncilHud.SpeakerHekim, _hekim, R("hekim", W, 2)));
            t.Questions[0] = "Ağaşehzademin başındaydın. Ne gördün?";
            t.Answers[0].Add(L(WarCouncilHud.SpeakerHekim, _hekim, R("hekim", E, 0)));
            t.Answers[0].Add(L(WarCouncilHud.SpeakerThought, null, "<i>" + R("ic_ses", E, 1) + "</i>"));
            t.Questions[1] = "“Yemekten dokundu” demişsin. Öyle mi?";
            t.Answers[1].Add(L(WarCouncilHud.SpeakerHekim, _hekim, R("hekim", W, 1)));
            t.Answers[1].Add(L(WarCouncilHud.SpeakerHekim, _hekim, PoisonRumors.Deflect("hekim"), () => _hekim.LookDown(3f)));

            t = NewTalk("asci", _cook);
            t.Greeting.Add(L(WarCouncilHud.SpeakerCook, _cook, R("asci", W, 0)));
            t.Questions[0] = "Ziyafetin yemeğini kim pişirdi?";
            t.Answers[0].Add(L(WarCouncilHud.SpeakerCook, _cook, R("asci", W, 1)));
            t.Questions[1] = "Kadehleri kim taşıdı?";
            t.Answers[1].Add(L(WarCouncilHud.SpeakerCook, _cook, R("asci", W, 2)));
            t.Answers[1].Add(L(WarCouncilHud.SpeakerCook, _cook, PoisonRumors.Deflect("asci"), () => _cook.LookDown(2.5f)));

            t = NewTalk("saka", _boy);
            t.Enabled = false; // kapıdaki sahneden sonra açılır
            t.Greeting.Add(L(WarCouncilHud.SpeakerBoy, _boy, "Şehzadem… su ister misiniz? Ben önce içtim.", () => _boy.Bow(1.2f)));
            t.Questions[0] = "Suyu neden önce sen içiyorsun?";
            t.Answers[0].Add(L(WarCouncilHud.SpeakerBoy, _boy, R("saka", W, 0)));
            t.Questions[1] = "Korkmuyor musun?";
            t.Answers[1].Add(L(WarCouncilHud.SpeakerBoy, _boy, R("saka", W, 1)));

            t = NewTalk("kardesler", _brother1);
            t.Who2 = _brother2;
            t.Greeting.Add(L(WarCouncilHud.SpeakerHalfBrother, _brother1, R("uvey_kardes", W, 0)));
            t.Questions[0] = "Ağaşehzademin ölümüne ne dersiniz?";
            t.Answers[0].Add(L(WarCouncilHud.SpeakerHalfBrother, _brother2, R("uvey_kardes", E, 1)));
            t.Answers[0].Add(L(WarCouncilHud.SpeakerThought, null, "<i>" + R("ic_ses", E, 4) + "</i>"));
            t.Questions[1] = "Anneniz ne diyor?";
            t.Answers[1].Add(L(WarCouncilHud.SpeakerHalfBrother, _brother1, R("uvey_kardes", E, 3)));
            t.Answers[1].Add(L(WarCouncilHud.SpeakerHalfBrother, _brother2, PoisonRumors.Deflect("uvey_kardes")));

            t = NewTalk("lala", _lala);
            t.Enabled = false; // kapıda karşıladıktan sonra
            t.Greeted = true;
            t.Questions[0] = "Ordugâh ne konuşuyor, Lala?";
            t.Answers[0].Add(L(WarCouncilHud.SpeakerLala, _lala, R("lala", E, 1)));
            t.Questions[1] = "Sen kimden şüpheleniyorsun?";
            t.Answers[1].Add(L(WarCouncilHud.SpeakerLala, _lala, PoisonRumors.Deflect("lala"), () => _lala.LookDown(2.5f)));

            SetTalkEnabled("saka", false);
            SetTalkEnabled("lala", false);
        }

        private CampTalk NewTalk(string key, WarFigure who)
        {
            CampTalk t = new CampTalk { Key = key, Who = who };
            WarCouncilEnvironment.AddTalkTrigger(who, key);
            _talks[key] = t;
            return t;
        }

        private void SetTalkEnabled(string key, bool on)
        {
            CampTalk t;
            if (!_talks.TryGetValue(key, out t)) return;
            t.Enabled = on;
            Transform tr = t.Who != null ? t.Who.transform.Find("Interact_talk_" + key) : null;
            if (tr != null) tr.gameObject.SetActive(on);
            if (!on && _activeTalk == t)
            {
                t.Open = false;
                _activeTalk = null;
            }
        }

        // ------------------------------------------------------------------
        // Açılış: "Dört yıl sonra" kararmasından ordugâha
        // ------------------------------------------------------------------

        private IEnumerator CampIntroRoutine()
        {
            _phase = Phase.Camp;
            _hud.SetGameplayUiVisible(false);
            _hud.FadeTo(0f, 2.4f);
            yield return new WaitForSeconds(1.6f);
            LockPlayer(false);
            yield return SayWait(WarCouncilHud.SpeakerThought, null, "<i>Irmağın öbür yakasında Karaca'nın ateşleri. Bu yakada babamınkiler.</i>", 4.0f);
            yield return SayWait(WarCouncilHud.SpeakerThought, null, "<i>Ağabeyimin yerine ben geldim. Kimse sormadı.</i>", 3.4f);
            ObjectiveHUD.Set("Otağa git", "Baban ve beyler seni bekliyor. Otağ, ordugâhın ortasındaki kırmızı kuşaklı büyük çadır.");
            _hud.SetGameplayUiVisible(true);
            _campBest = Flat(_player.transform.position, _env.DoorOutside);
            Progress();
        }

        // ------------------------------------------------------------------
        // Ordugâh: güncelleme
        // ------------------------------------------------------------------

        private bool QueueQuiet()
        {
            return _queue.Count == 0 && Time.time >= _busyUntil;
        }

        private IEnumerator WaitQuiet()
        {
            while (!QueueQuiet()) yield return null;
        }

        private void UpdateCamp()
        {
            Vector3 p = _player.transform.position;

            if (_entering)
            {
                _hud.SetPrompt(null);
                if (!_councilStarting && p.z < _env.DoorZ - 0.9f && Mathf.Abs(p.x) < 2.5f) StartCoroutine(StartCouncilRoutine());
                UpdateCampHint();
                return;
            }

            // Kaçınılmaz konuşmalar (yolun üstünde)
            if (!_beatA && (p.z < 27f || Flat(p, _env.GossipFire) < 9f)) StartCoroutine(BeatARoutine());
            if (_beatADone && !_beatB && Flat(p, _env.DoorOutside) < 10f) StartCoroutine(BeatBRoutine());
            // İsteğe bağlı: akıncı ateşi
            if (!_akinciDone && !_campBeat && Flat(p, _env.AkinciFire) < 7f && QueueQuiet()) StartCoroutine(AkinciRoutine());

            float d = Flat(p, _env.DoorOutside);
            if (d < _campBest - 1.5f)
            {
                _campBest = d;
                Progress();
            }

            UpdateTalkState(p);
            UpdateCampGaze(p);

            string prompt = null;
            bool talkReady = TalkReady();
            if (_activeTalk != null && _activeTalk.Open && talkReady && !_activeTalk.Exhausted && !_locked)
            {
                prompt = OptionsPrompt(_activeTalk);
                for (int i = 0; i < 2; i++)
                {
                    if (!_activeTalk.Asked[i] && GameInput.OptionPressed(i) && !MissionBriefing.BlocksInput)
                    {
                        Ask(_activeTalk, i);
                        prompt = null;
                        break;
                    }
                }
            }

            WarInteractable target = _locked ? null : FindTarget();
            if (prompt == null && target != null)
            {
                if (target.Kind == WarInteractKind.Enter && _enterOpen)
                {
                    prompt = Hint("Otağa gir");
                    if (Pressed()) StartCoroutine(EnterRoutine());
                }
                else if (target.Kind == WarInteractKind.Talk)
                {
                    CampTalk t;
                    if (_talks.TryGetValue(target.Id, out t) && t.Enabled && !t.Exhausted && !(t.Open && t == _activeTalk) && talkReady)
                    {
                        prompt = Hint("Konuş");
                        if (Pressed()) OpenTalk(t);
                    }
                }
            }
            _hud.SetPrompt(prompt);
            UpdateCampHint();
        }

        private bool TalkReady()
        {
            return !_campBeat && QueueQuiet();
        }

        private static string OptionsPrompt(CampTalk t)
        {
            string s = string.Empty;
            for (int i = 0; i < 2; i++)
            {
                if (t.Asked[i] || string.IsNullOrEmpty(t.Questions[i])) continue;
                string key = i == 0 ? GameInput.Hint("[1] ", "[Yukarı] ") : GameInput.Hint("[2] ", "[Sağ] ");
                s += (s.Length > 0 ? "\n" : string.Empty) + key + t.Questions[i];
            }
            return s.Length > 0 ? s : null;
        }

        private void OpenTalk(CampTalk t)
        {
            if (_activeTalk != null && _activeTalk != t) _activeTalk.Open = false;
            _activeTalk = t;
            t.Open = true;
            Vector3 p = _player.transform.position;
            t.Who.FacePoint(p, false);
            if (t.Who2 != null) t.Who2.FacePoint(p, false);
            if (!t.Greeted)
            {
                t.Greeted = true;
                for (int i = 0; i < t.Greeting.Count; i++) EnqueueLine(t.Greeting[i]);
            }
            Progress();
        }

        private void Ask(CampTalk t, int i)
        {
            t.Asked[i] = true;
            Enqueue(WarCouncilHud.SpeakerHero, null, t.Questions[i]);
            for (int k = 0; k < t.Answers[i].Count; k++) EnqueueLine(t.Answers[i][k]);
            Progress();
        }

        private void EnqueueLine(Line l)
        {
            if (l == null || string.IsNullOrEmpty(l.Text) || l.Text == "<i></i>") return;
            _queue.Add(new Line { Speaker = l.Speaker, Who = l.Who, Text = l.Text, Seconds = l.Seconds, OnStart = l.OnStart });
        }

        private void UpdateTalkState(Vector3 p)
        {
            if (_activeTalk == null) return;
            if (Flat(p, _activeTalk.Who.transform.position) > 4.5f)
            {
                CampTalk left = _activeTalk;
                left.Open = false;
                _activeTalk = null;
                // Üvey kardeşler arkadan bir şey söyler (bir kez)
                if (left.Key == "kardesler" && left.Greeted && !_brothersBehindDone)
                {
                    _brothersBehindDone = true;
                    Enqueue(WarCouncilHud.SpeakerHalfBrother, _brother2, "<i>(arkandan)</i> " + R("uvey_kardes", PoisonRumors.StageEarly, 2));
                }
            }
        }

        private void UpdateCampGaze(Vector3 p)
        {
            if (mainCamera == null) return;
            Vector3 cam = mainCamera.transform.position;
            foreach (KeyValuePair<string, CampTalk> kv in _talks)
            {
                CampTalk t = kv.Value;
                if (t.Key == "lala" || !t.Enabled) continue;
                bool near = Flat(p, t.Who.transform.position) < 4f;
                t.Who.SetLookAt(near, cam);
                if (t.Who2 != null) t.Who2.SetLookAt(near, cam);
            }
        }

        // ------------------------------------------------------------------
        // Kaçınılmaz konuşma A: ateş başında iki nefer
        // ------------------------------------------------------------------

        private IEnumerator BeatARoutine()
        {
            _beatA = true;
            yield return WaitQuiet();
            _campBeat = true;
            const string W = PoisonRumors.StageWar;
            _gA1.SetLookAt(true, _gA2.HeadPosition);
            _gA2.SetLookAt(true, _gA1.HeadPosition);
            yield return SayWait(WarCouncilHud.SpeakerSoldiers, _gA1, R("asker", W, 2));
            yield return SayWait(WarCouncilHud.SpeakerSoldiers, _gA2, R("asker", W, 3));
            yield return SayWait(WarCouncilHud.SpeakerSoldiers, _gA1, R("asker", W, 4));
            yield return SayWait(WarCouncilHud.SpeakerSoldiers, _gA2, R("asker", W, 5), 3.6f);
            // Bey yaklaşınca: ani sessizlik
            Vector3 cam = mainCamera.transform.position;
            _gA1.SetLookAt(true, cam);
            yield return SayWait(WarCouncilHud.SpeakerSoldiers, _gA1, R("asker", PoisonRumors.StageEarly, 2), 2.2f);
            _gA2.SetLookAt(true, mainCamera.transform.position);
            _gA1.LookDown(3.5f);
            _gA2.LookDown(3.5f);
            yield return new WaitForSeconds(1.0f);
            yield return SayWait(WarCouncilHud.SpeakerThought, null, "<i>" + R("ic_ses", W, 2) + "</i>", 4.6f);
            _gA1.SetLookAt(false, Vector3.zero);
            _gA2.SetLookAt(false, Vector3.zero);
            _campBeat = false;
            _beatADone = true;
            Progress();
        }

        // ------------------------------------------------------------------
        // Kaçınılmaz konuşma B: otağ kapısı (su getiren çocuk, yarım cümle, Lala)
        // ------------------------------------------------------------------

        private IEnumerator BeatBRoutine()
        {
            _beatB = true;
            yield return WaitQuiet();
            _campBeat = true;
            const string W = PoisonRumors.StageWar;
            _lala.FacePoint(_player.transform.position, false);

            // Çocuk ibrikten önce kendisi içer
            _boy.FacePoint(_env.DoorOutside + Vector3.forward * 3f, false);
            _boy.HoldArm(true);
            _boy.SetLookAt(true, _boy.HeadPosition + Vector3.up * 1.5f + _boy.transform.forward * 0.3f);
            yield return SayWait(WarCouncilHud.SpeakerSoldiers, _whisperA, R("kamp", W, 0));
            _boy.HoldArm(false);
            _boy.SetLookAt(false, Vector3.zero);
            StartCoroutine(BoyIntoTentRoutine());

            yield return SayWait(WarCouncilHud.SpeakerSoldiers, _whisperB, R("kamp", W, 3), 3.8f);
            _whisperA.SetLookAt(true, mainCamera.transform.position);
            yield return SayWait(WarCouncilHud.SpeakerSoldiers, _whisperA, "Sus.", 1.6f);
            _whisperB.SetLookAt(true, mainCamera.transform.position);
            _whisperA.LookDown(3.2f);
            _whisperB.LookDown(3.2f);
            yield return new WaitForSeconds(1.2f);
            _whisperA.SetLookAt(false, Vector3.zero);
            _whisperB.SetLookAt(false, Vector3.zero);

            _lala.FacePoint(_player.transform.position, false);
            yield return SayWait(WarCouncilHud.SpeakerLala, _lala, "Geldin mi, şehzadem. Baban içeride; Alp Ağa'yla Turgut haritayı açmışlar.");
            _lala.LookDown(2.6f);
            yield return SayWait(WarCouncilHud.SpeakerLala, _lala, "Öksürüğü artmış. Hekim 'yatsın' dedi; dinlemedi.", 3.4f);

            yield return SayWait(WarCouncilHud.SpeakerLala, _lala, R("lala", PoisonRumors.StageEarly, 0));

            ObjectiveHUD.Set("Otağa gir", "Beyler içeride seni bekliyor.");
            _env.SetEnterInteractable(true);
            _enterOpen = true;
            SetTalkEnabled("lala", true);
            _campBeat = false;
            _beatBDone = true;
            Progress();
        }

        private IEnumerator BoyIntoTentRoutine()
        {
            Vector3 home = _boy.transform.position;
            _boy.SetBlockerEnabled(false);
            _boy.WalkPath(new[] { new Vector3(-1.4f, 0f, _env.DoorZ + 2.9f), _env.DoorOutside + new Vector3(0.2f, 0f, 0.2f) }, 1.3f);
            float guard = 0f;
            while (_boy.IsWalking && guard < 8f)
            {
                guard += Time.deltaTime;
                yield return null;
            }
            _audio.Play("flap", 0.3f);
            _boy.SetVisible(false);
            yield return new WaitForSeconds(7f);
            if (_phase != Phase.Camp || _entering) yield break;
            _boy.transform.position = home;
            _boy.FacePoint(_env.BarrelPos, true);
            _boy.SetVisible(true);
            _audio.Play("flap", 0.25f);
            SetTalkEnabled("saka", true);
        }

        // ------------------------------------------------------------------
        // İsteğe bağlı fısıltı: akıncı ateşi
        // ------------------------------------------------------------------

        private IEnumerator AkinciRoutine()
        {
            _akinciDone = true;
            _campBeat = true;
            _akinci1.SetLookAt(true, _akinci2.HeadPosition);
            _akinci2.SetLookAt(true, _akinci1.HeadPosition);
            yield return SayWait(WarCouncilHud.SpeakerAkinci, _akinci1, R("asker", PoisonRumors.StageWar, 1));
            yield return SayWait(WarCouncilHud.SpeakerAkinci, _akinci2, R("kamp", PoisonRumors.StageWar, 4));
            _akinci1.SetLookAt(true, mainCamera.transform.position);
            yield return SayWait(WarCouncilHud.SpeakerAkinci, _akinci1, PoisonRumors.Deflect("kamp"), 2.0f);
            _akinci1.LookDown(3f);
            _akinci2.LookDown(3f);
            yield return new WaitForSeconds(0.8f);
            _akinci1.SetLookAt(false, Vector3.zero);
            _akinci2.SetLookAt(false, Vector3.zero);
            _campBeat = false;
            Progress();
        }

        // ------------------------------------------------------------------
        // Otağa giriş
        // ------------------------------------------------------------------

        private IEnumerator EnterRoutine()
        {
            if (_entering) yield break;
            _entering = true;
            _enterOpen = false;
            _env.SetEnterInteractable(false);
            SetTalkEnabled("lala", false);
            ClearPulse();
            _hud.SetPrompt(null);
            _audio.Play("flap", 0.8f);
            _env.OpenFlap();
            _env.SetDoorBlocked(false);
            Progress();

            _lala.SetBlockerEnabled(false);
            _lala.WalkPath(new[]
            {
                new Vector3(-0.3f, 0f, _env.DoorZ + 0.8f), _env.DoorInside + new Vector3(-0.3f, 0f, 0f),
                new Vector3(-2.2f, 0f, 2.0f), new Vector3(-2.3f, 0f, -2.6f), _env.LalaPos
            }, 1.3f);
            yield return SayWait(WarCouncilHud.SpeakerLala, _lala, "Buyur, şehzadem.", 1.8f);
        }

        private IEnumerator StartCouncilRoutine()
        {
            _councilStarting = true;
            LockPlayer(true, true);
            _hud.SetPrompt(null);
            ClearPulse();
            ObjectiveHUD.Hide();
            _activeTalk = null;
            _queue.Clear();
            _hud.FadeTo(1f, 0.25f);
            yield return new WaitForSeconds(0.3f);

            // Perde arkada kapanır; ışık gece iç mekânına döner
            _env.GoInterior();
            SetFeltLight(FeltInterior);
            _lala.StopWalking();
            _lala.transform.position = _env.LalaPos;
            _lala.FacePoint(_env.MapCenter, true);
            _lala.SetBlockerEnabled(true);
            _lastPlayerPos = _player.transform.position;
            _hud.FadeTo(0f, 0.5f);
            _entering = false;
            yield return IntroRoutine();
        }

        // ------------------------------------------------------------------
        // İpucu (kimse takılı kalmaz)
        // ------------------------------------------------------------------

        private void UpdateCampHint()
        {
            if (Time.time - _lastProgress < CampHintDelay || _campBeat || !QueueQuiet() || _locked) return;
            _lastProgress = Time.time - CampHintDelay * 0.35f;
            if (_entering)
            {
                Enqueue(WarCouncilHud.SpeakerLala, _lala, "İçeri gir, şehzadem. Seni bekliyoruz.");
                SetPulse(_env.Flap);
            }
            else if (_beatBDone && _enterOpen)
            {
                Enqueue(WarCouncilHud.SpeakerLala, _lala, "Kapı burada, şehzadem. Gir de beyler ayağa kalksın.");
                SetPulse(_env.Flap);
            }
            else
            {
                _lala.Point(2.0f);
                Enqueue(WarCouncilHud.SpeakerLala, _lala, "<i>(uzaktan)</i> Şehzadem! Otağ burada; kırmızı kuşaklı çadır.");
            }
        }

        // ------------------------------------------------------------------
        // Şafak: otağdan çık, fısıltı, atına bin
        // ------------------------------------------------------------------

        private void ShowDawnCamp()
        {
            for (int i = 0; i < _prologueFigures.Count; i++) _prologueFigures[i].SetVisible(false);
            for (int i = 0; i < _campSoldiers.Count; i++) _campSoldiers[i].SetVisible(true);
            _seyis.SetVisible(true);
            foreach (string key in new List<string>(_talks.Keys)) SetTalkEnabled(key, false);
            _activeTalk = null;
        }

        private void UpdateDawn()
        {
            Vector3 p = _player.transform.position;
            if (!_dawnWhisperStarted && p.z > _env.DoorZ + 0.3f) StartCoroutine(DawnWhisperRoutine());

            float ds = Flat(p, _seyis.transform.position);
            if (mainCamera != null) _seyis.SetLookAt(ds < 6f, mainCamera.transform.position);
            if (_dawnWhisperDone && !_seyisGreeted && ds < 5f && QueueQuiet())
            {
                _seyisGreeted = true;
                _seyis.Bow(1.2f);
                Enqueue(WarCouncilHud.SpeakerSeyis, _seyis, R("seyis", PoisonRumors.StageWar, 0));
                Progress();
            }

            string prompt = null;
            WarInteractable target = _locked ? null : FindTarget();
            if (_horseReady && target != null && target.Kind == WarInteractKind.Horse)
            {
                prompt = Hint("Atına bin");
                if (Pressed()) StartCoroutine(MountRoutine());
            }
            _hud.SetPrompt(prompt);
            UpdateDawnHint();
        }

        private IEnumerator DawnWhisperRoutine()
        {
            _dawnWhisperStarted = true;
            Progress();
            yield return SayWait(WarCouncilHud.SpeakerSoldiers, _whisperA, "…" + R("asker", PoisonRumors.StageWar, 9));
            yield return SayWait(WarCouncilHud.SpeakerSoldiers, _whisperB, "Ağabeyi yaşasaydı, yanında o dururdu. Şerbeti de—");
            _whisperA.SetLookAt(true, mainCamera.transform.position);
            yield return SayWait(WarCouncilHud.SpeakerSoldiers, _whisperA, "Sus! Şehzade çıktı.", 2.4f);
            _whisperA.Bow(1.6f);
            _whisperB.Bow(1.6f);
            yield return new WaitForSeconds(1.0f);
            yield return DawnFatherRoutine();
            ObjectiveHUD.Set("Atına bin", "Kır, seyisin yanında bekliyor.");
            _env.SetKirInteractable(true);
            _horseReady = true;
            _dawnWhisperDone = true;
            Progress();
        }

        private void UpdateDawnHint()
        {
            if (Time.time - _lastProgress < hintDelay + 5f || !QueueQuiet() || _locked) return;
            _lastProgress = Time.time - hintDelay * 0.4f;
            if (!_dawnWhisperStarted)
            {
                Enqueue(WarCouncilHud.SpeakerSeyis, _seyis, "<i>(dışarıdan)</i> Gün ağardı, şehzadem. Atlar eğerli.");
                SetPulse(_env.Flap);
            }
            else if (_horseReady)
            {
                Enqueue(WarCouncilHud.SpeakerSeyis, _seyis, "Şehzadem! Kır burada.");
                SetPulse(_env.KirSaddle);
            }
        }

        private IEnumerator MountRoutine()
        {
            if (!_horseReady) yield break;
            _horseReady = false;
            _phase = Phase.Outro;
            ClearPulse();
            _env.SetKirInteractable(false);
            _hud.SetPrompt(null);
            _hud.SetGameplayUiVisible(false);
            ObjectiveHUD.Hide();
            LockPlayer(true, true);
            _seyis.HoldArm(true);

            // Eğere çıkış: kamera atın sırtına yükselir, ırmağa (kuzeye) döner
            Transform cam = mainCamera.transform;
            Vector3 fromPos = cam.position;
            Quaternion fromRot = cam.rotation;
            Vector3 toPos = _env.KirPos + new Vector3(0f, 2.55f, -0.05f);
            Quaternion toRot = Quaternion.Euler(4f, 0f, 0f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.5f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                cam.position = Vector3.Lerp(fromPos, toPos, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.15f;
                cam.rotation = Quaternion.Slerp(fromRot, toRot, k);
                yield return null;
            }
            cam.position = toPos;
            cam.rotation = toRot;
            _seyis.HoldArm(false);
            _hud.SetCinematic(true);
            yield return SayWait(WarCouncilHud.SpeakerThought, null, "<i>Babam önde. Bu yükü ben istemedim… ama atı ben süreceğim.</i>", 4.4f);


            _hud.FadeTo(1f, 2.2f);
            _audio.FadeAll();
            yield return new WaitForSeconds(2.5f);
            GoToBattlefield();
        }
    }
}
