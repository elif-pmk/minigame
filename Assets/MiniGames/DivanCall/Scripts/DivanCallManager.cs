using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniGames.DivanCall
{
    /// <summary>
    /// Divan — Sefere Çağrı (Chapter II'nin son hikâye sahnesi).
    /// Av dönüşü, akşamüstü. Lala şehzadeyi babasının divanına getirir: İmparator baldakenli koltukta, bey baba
    /// tahtında, ağabey (altı yıl önceki küçük ağabey) basamak dibinde; babayla sefere gidip dönmeyen büyük ağabeyin yeri boş. Oyuncu halıda yürür, İmparator inince E / X ile
    /// eteğini öper. İmparator babayı ve ağabeyi sefere çağırır, "küçük şehzade sarayda kalsın" der. Vezirin yarım kalan
    /// "Nizam-ı âlem için…" sözü, babanın "bu ev sana emanet"i, ağabeyin omza konan eli ve iki anlamlı "Ben dönünce de
    /// göreceğiz"i, yerde bir an örümcek bacaklarına dönen gölge kardeş katli korkusunu söylemeden kurar.
    /// Divan dağılır, akşam olur; oyuncu kapıdan çıkar → Şehzadenin Odası Chapter II gecesi olarak açılsın diye
    /// "prince_room_mode" = "ch2_night" yazılır ve akşam harem yürüyüşüyle odaya gidilir (orada uyuyunca Kabus 2).
    /// Başarısızlık yok; 25 sn takılınca Lala ipucu verir ve hedef halkası büyür. Davranışlar (koşma, Lala'yı geçme, eğilmeme,
    /// basamaklar) ve küçük sürprizler DivanCallConduct.cs'te; tepkiler sahne içidir, oyun hiç bitmez. Tab / View: hub'a dön.
    /// Her şey çalışma zamanında kurulur; sahnede sadece kamera ve bu bileşen vardır.
    /// </summary>
    public partial class DivanCallManager : MonoBehaviour
    {
        public const string NextModeKey = "prince_room_mode";
        public const string NextModeValue = "ch2_night";
        public const string DonePrefsKey = "divan_call_done";

        private enum Stage
        {
            Intro,
            WalkIn,
            Ceremony,
            Return,
            Leaving
        }

        [Header("Oyuncu (genç şehzade)")]
        public float eyeHeight = 1.52f;
        public float walkSpeed = 2.7f;
        public float sprintSpeed = 4.0f;
        public float bowDistance = 1.5f;
        public float hintDelay = 25f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        private DivanCallEnvironment _env;
        private DivanCallHud _hud;
        private DivanCallAudio _audio;
        private DivanShadowLegs _shadow;

        private FirstPersonController _player;
        private Vector3 _lastPlayerPos;
        private const float PlayerRadius = 0.28f;
        private const float PlayerProbeHeight = 0.5f;

        // Figürler
        private DivanFigure _emperor, _father, _brother, _vizier, _scribe, _lala;
        private readonly DivanFigure[] _guards = new DivanFigure[4];
        private readonly List<DivanFigure> _notables = new List<DivanFigure>();
        private readonly List<int> _notableSide = new List<int>();
        private readonly List<float> _notableY = new List<float>();
        private readonly List<DivanFigure> _leavers = new List<DivanFigure>();
        private readonly bool[] _guardBowed = new bool[4];

        private Stage _stage = Stage.Intro;
        private bool _emperorRisen;
        private bool _emperorReady;
        private bool _bowStarted;
        private bool _leaving;
        private bool _thoughtFather, _thoughtThrone;
        private float _busyUntil;
        private float _stageTimer;
        private float _bestProgress;
        private float _scribeTimer = 2f;
        private DivanFigure _lastSpeaker;

        // Sinematik kamera: oyuncu yürüyemez ama konuşana bakarken fareyle biraz etrafa bakabilir.
        private bool _cine;
        private bool _camOverride;
        private DivanFigure _lookFigure;
        private Vector3 _lookPoint;
        private float _offYaw, _offPitch, _lookIdle;
        private float _bowPitch;
        private float _camDip;
        private float _shake;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            ReadModeKey(); // "divan_mode"="ch1" → Chapter I sürümü (DivanCallChapterOne.cs); yoksa Chapter II aynen
            SetupCamera();

            _env = gameObject.AddComponent<DivanCallEnvironment>();
            // Hikâye gün saati: Ch1 gün batımından hemen önce girilir (Mabeyn'den), Ch2 altın saatte (av dönüşü).
            _env.Build(mainCamera, _ch1 ? StoryTimeOfDay.Stage.PreSunset : StoryTimeOfDay.Stage.GoldenHour);

            SetupPlayer();

            _audio = new DivanCallAudio();
            _audio.Build(transform, B(0f, 12f, 3f), B(-2.5f, 17.9f, 2.6f), B(7.5f, 6f, 5f));

            _hud = new DivanCallHud();
            _hud.Build();
            _hud.SetFadeImmediate(1f);

            _shadow = DivanShadowLegs.Create(transform);
            CreateFigures();
            // Keçe diorama: salon, eşyalar, kedi ve figürlerin taşıdığı eşyalar keçeye çevrilir (gölge bacakları hariç).
            _env.ApplyFelt(_shadow != null ? _shadow.transform : null);

            StartCoroutine(_ch1 ? FlowRoutineCh1() : FlowRoutine());
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private Vector3 B(float x, float y, float z = 0f)
        {
            return _env.B(x, y, z);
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
            mainCamera.backgroundColor = DivanCallEnvironment.DuskColor;
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.farClipPlane = 120f;
            mainCamera.fieldOfView = 66f;
            // PostFx'i DivanCallEnvironment kurar (gün saatine göre; gün batımında güncellenir).
        }

        private void SetupPlayer()
        {
            if (_ch1) eyeHeight = Ch1EyeHeight; // Chapter I: şehzade çocuk
            GameObject playerGo = new GameObject("DC_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = HopVelocity; // küçük bir sıçrama (Lala'nın iç çekişi için, bkz. DivanCallConduct)
            _player.headBobAmount = 0.04f;
            _player.headSwayAmount = 0.035f;

            _player.Initialize(mainCamera, _env.Spawn, YawTowards(_env.Spawn, _env.Kneel));
            _lastPlayerPos = _player.transform.position;
            LockPlayer(true);
        }

        private void CreateFigures()
        {
            Transform root = new GameObject("DC_Figures").transform;
            root.SetParent(transform, false);

            // İmparator baldakenli koltukta, bey baba tahtında oturuyor; salona bakıyorlar.
            _emperor = DivanFigure.Create("Emperor", DivanFigureStyle.Emperor, _env.EmperorSeat, root);
            _emperor.SitAt(_env.EmperorSeat, B(3.45f, 8f));
            AttachFelt(_emperor, FeltCharacterId.Buyuk, true);   // İmparator: ayrı rig yok, taç babada → Büyük
            _father = DivanFigure.Create("Father", DivanFigureStyle.Lord, _env.FatherSeat, root, 0, _ch1);
            _father.SitAt(_env.FatherSeat, B(0f, 8f));
            AttachFelt(_father, FeltCharacterId.Baba, true);

            // Vezir İmparatorun yanında ayakta
            _vizier = DivanFigure.Create("Vizier", DivanFigureStyle.Vizier, B(2.15f, 20.95f, 0.8f), root);
            _vizier.FacePoint(B(0.8f, 12f), true);
            AttachFelt(_vizier, FeltCharacterId.Buyuk);

            // Ağabey (küçük ağabey: lacivert kaftan, kırmızı börk, hançer) basamak dibinde, tahta dönük.
            // Chapter II'de kısa sakallı, 1.78; sağındaki (büyük ağabeyin) yer boş.
            _brother = DivanFigure.Create("YoungerBrother", DivanFigureStyle.YoungerBrother, _env.BrotherPos, root, 0, _ch1);
            _brother.FacePoint(B(-1.4f, 23f), true);
            _brother.AddBlocker(0.3f);
            AttachFelt(_brother, FeltCharacterId.Abi2);   // küçük ağabey (Ch1 genç, Ch2 kısa sakallı) → Abi2
            if (_ch1) CreateElderBrotherCh1(root); // Chapter I: o yer boş değil, büyük ağabey orada

            // Kâtip rahlesinin başında bağdaş kurmuş
            _scribe = DivanFigure.Create("Scribe", DivanFigureStyle.Scribe, _env.ScribeSeat, root);
            _scribe.SitAt(_env.ScribeSeat, _env.ScribeFace, true);
            AttachFelt(_scribe, FeltCharacterId.Buyuk, true);   // kâğıt rahlenin üstünde (çevrede), figürün parçası değil

            // Kapıkulları: sütun diplerinde, halıya dönük, teberli
            for (int i = 0; i < 4; i++)
            {
                Vector3 g = _env.Guards[i];
                _guards[i] = DivanFigure.Create("Kapikulu_" + (i + 1), DivanFigureStyle.Kapikulu, g, root);
                Vector3 across = g - _env.Right * Vector3.Dot(g - B(0f, 0f), _env.Right);
                _guards[i].FacePoint(across, true);
                _guards[i].AddBlocker(0.3f);
                AttachFelt(_guards[i], FeltCharacterId.Genc);
            }

            // Divan ağaları sedirlerde (revak arkası)
            int v = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 2; k++)
                {
                    float y = 10f + 4f * k;
                    DivanFigure n = DivanFigure.Create("Aga_" + v, DivanFigureStyle.Notable, B(side * 6.42f, y, 0.48f), root, v);
                    n.SitAt(B(side * 6.42f, y, 0.48f), B(0f, y + 0.5f));
                    AttachFelt(n, FeltCharacterId.Buyuk, true);
                    _notables.Add(n);
                    _notableSide.Add(side);
                    _notableY.Add(y);
                    v++;
                }
            }

            // Lala oyuncunun sağ arkasında (kapının hemen içi)
            _lala = DivanFigure.Create("Lala", DivanFigureStyle.Lala, _env.LalaStart, root);
            _lala.FacePoint(_env.Spawn + _env.Forward * 3f, true);
            AttachFelt(_lala, FeltCharacterId.Lala);   // ayakta (bottom = 0): otomatik tam boy LalaAyakta

            CreateCuriosities(root); // Chapter I: İmparatorun tekiri (bkz. DivanCallConduct)
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------

        private IEnumerator FlowRoutine()
        {
            // Oyuncu av dönüşü divanın kapısından yeni girmiş gibi: ara yazı yok, kısa açılma.
            _hud.SetGameplayUiVisible(false);
            _hud.FadeTo(0f, 1.2f);
            yield return MissionBriefing.ShowAndWait(
                "DİVAN — SEFERE ÇAĞRI",
                "Av dönüşü, akşamüstü. Lala seni babanın divanına çağırdı. İmparator orada.",
                new[]
                {
                    "Lala'nın ardından halıda yürü, tahtın önündeki basamaklara kadar git.",
                    "İmparator inince önünde dur ve E / X ile eteğini öp.",
                    "Söylenenleri dinle.",
                    "Divan dağılınca kapıdan çık; Lala seni odana götürecek."
                },
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  E / X: Etkileşim  •  Tab / View: Çıkış");
            ObjectiveHUD.Set("Divana gir", "Lala seni çağırdı.");
            _env.AdvanceTimeOfDay(0.3f, 50f);   // altın saat yavaşça alçalır
            yield return new WaitForSeconds(0.7f);

            yield return SayWait(DivanCallHud.SpeakerLala, _lala, "“Av tozu hâlâ üstünde, şehzadem… Neyse. Bekletmeyelim.”", 3.4f, 0.1f);

            _lala.WalkPath(new[] { B(1.0f, 3.0f), B(1.0f, 15.0f), B(1.9f, 15.7f) }, 1.35f);
            Say(DivanCallHud.SpeakerLala, _lala, LalaLeadLine, 5.0f);

            _hud.SetGameplayUiVisible(true);
            LockPlayer(false);
            _stage = Stage.WalkIn;
            _stageTimer = 0f;
            ObjectiveHUD.Set("Halıda yürü, basamakların önüne git", "İmparator babanın yanında, baldakenli koltukta oturuyor.");
            _env.ShowObjective(_env.Kneel);
            StartCoroutine(OverheardRoutine());
        }

        /// <summary>Oyuncu halıda yürürken uzaktan duyulanlar ve boş yer.</summary>
        private IEnumerator OverheardRoutine()
        {
            float t = 0f;
            while (Progress() < 3.5f && t < 7f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            yield return WaitNotBusy();
            if (!_emperorRisen)
            {
                yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“…Düşman nehri geçti, Bey. Sınır boyunda üç palanka düştü.”", 4.2f, 0.3f);
            }
            if (!_emperorRisen)
            {
                yield return SayWait(DivanCallHud.SpeakerFather, _father, "“Haber dün gece geldi, hünkârım. Sipahi atını eyerledi bile.”", 4.0f, 0.4f);
            }

            t = 0f;
            while (Progress() < 7.5f && t < 6f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            yield return WaitNotBusy();
            if (_stage == Stage.WalkIn && !_bowStarted && !_interlude)
            {
                Say(DivanCallHud.SpeakerThought, null,
                    "<i>Ağabeyimin yanındaki yer boş. Altı yıl önce orada büyük ağabeyim dururdu.</i>", 5f);
            }
        }

        /// <summary>İmparator kalkar, divan da kalkar; İmparator basamakları inip ilk basamakta durur.</summary>
        private IEnumerator EmperorRiseRoutine()
        {
            _emperorRisen = true;
            // Gün saati: Ch1'de İmparator ayağa kalkıp indiğinde GÜN BATIMI; Ch2'de güneş alçalır, batış konuşmalarda.
            if (_ch1) _env.AdvanceTimeOfDay(1f, 6f);
            else _env.AdvanceTimeOfDay(0.5f, 8f);
            _lookEpoch++;
            _audio.PlayAt("thump", _guards[3] != null ? _guards[3].transform.position : B(3.3f, 16f), 0.9f);
            _audio.SetMurmur(0.04f, 1.6f);
            yield return new WaitForSeconds(0.5f);

            Say(DivanCallHud.SpeakerLala, _lala, "“Hünkâr kalkıyor. Dur, başını eğ.”", 3f);
            _lala.Bow(1.8f, 0.7f);

            _emperor.RiseTo(B(3.45f, 21.35f, 1.08f), 1.3f);
            yield return new WaitForSeconds(0.35f);
            _father.RiseTo(B(-0.65f, 21.25f, 0.8f), 1.1f);
            for (int i = 0; i < _notables.Count; i++)
            {
                _notables[i].RiseTo(B(_notableSide[i] * 5.75f, _notableY[i]), 1.0f + i * 0.15f);
            }
            for (int i = 0; i < 4; i++)
            {
                if (_guards[i] != null) _guards[i].Bow(1.6f, 0.5f);
            }
            _brother.Bow(1.6f, 0.6f);
            if (_elder != null) _elder.Bow(1.6f, 0.6f);
            _vizier.Bow(1.6f, 0.8f);
            yield return new WaitForSeconds(1.2f);

            _emperor.WalkPath(new[]
            {
                B(3.1f, 20.75f, 0.8f), B(0.6f, 20.1f, 0.8f), B(0.25f, 19.65f, 0.8f), B(0f, 18.65f, 0.2f)
            }, 0.9f);
            _emperor.SetLookAt(true, _player.transform.position);
            yield return new WaitForSeconds(0.6f);
            _father.WalkPath(new[] { B(-0.9f, 20.1f, 0.8f), B(-1.15f, 19.65f, 0.8f), B(-1.25f, 18.75f, 0.2f) }, 0.75f);
            yield return new WaitForSeconds(0.9f);
            _vizier.WalkPath(new[] { B(1.5f, 20.0f, 0.8f), B(1.4f, 19.65f, 0.8f), B(1.35f, 19.1f, 0.4f) }, 0.7f);

            _brother.SetLookAt(true, B(0f, 18.65f));
            if (_elder != null) _elder.SetLookAt(true, B(0f, 18.65f));
            for (int i = 0; i < _notables.Count; i++) _notables[i].SetLookAt(true, B(0f, 18.6f));

            float t = 0f;
            while ((_emperor.IsWalking || _father.IsWalking) && t < 12f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _emperor.StopWalking();
            _emperor.transform.position = B(0f, 18.65f, 0.2f);
            _emperor.SetLookAt(false, Vector3.zero);
            _emperor.FacePoint(_env.Kneel, false);
            _emperor.AddBlocker(0.25f); // basamak koruyucusuyla çakışmasın (oyuncu en fazla basamak kenarına gelir)
            _father.SetLookAt(true, B(0f, 17f));
            _vizier.SetLookAt(true, B(0f, 17f));

            _emperorReady = true;
            _stageTimer = 0f;
            _lookEpoch++;
            ResetRefusalWatch();
            if (!_bowStarted)
            {
                ObjectiveHUD.Set("İmparatorun önünde eğil", "Basamakların önünde dur ve E / X ile eteğini öp.");
                _env.ShowRing(_env.Kneel, true);
            }
        }

        /// <summary>Etek öpme: oyuncu diz çöker, eteği dudağına ve alnına götürür, kalkar.</summary>
        private IEnumerator BowRoutine()
        {
            _bowStarted = true;
            _lookEpoch++;
            _stage = Stage.Ceremony;
            LockPlayer(true, true);
            _hud.SetPrompt(null);
            _hud.SetGameplayUiVisible(false);
            _hud.HideSubtitle();
            _hud.SetCinematic(true);
            _env.HideRing();
            ObjectiveHUD.Set("İmparatorun huzurunda", "");
            BeginCine(_emperor);
            _camOverride = true;

            Transform cam = mainCamera.transform;
            Vector3 head = _emperor.HeadPosition;
            Vector3 hem = _emperor.HemPosition;

            // 1) Diz çökme noktasına süzül ve İmparatora dön
            Vector3 startPlayer = _player.transform.position;
            Vector3 kneel = _env.Kneel;
            Vector3 camFrom = cam.position;
            Quaternion rotFrom = cam.rotation;
            float t = 0f;
            const float glide = 0.8f;
            while (t < glide)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / glide));
                _player.transform.position = Vector3.Lerp(startPlayer, kneel, k);
                Vector3 eye = _player.transform.position + Vector3.up * eyeHeight;
                cam.position = Vector3.Lerp(camFrom, eye, k);
                cam.rotation = Quaternion.Slerp(rotFrom, Quaternion.LookRotation(head - eye, Vector3.up), k);
                yield return null;
            }
            _lastPlayerPos = _player.transform.position;

            // 2) Diz çök
            _audio.Play("rustle", 0.9f);
            Vector3 eyeStand = kneel + Vector3.up * eyeHeight;
            float kneelScale = _ch1 ? Ch1KneelScale : 1f; // çocuk diz çökünce göz daha alçakta
            Vector3 kneelEye = kneel + _env.Forward * 0.3f + Vector3.up * (0.66f * kneelScale);
            yield return MoveCamera(eyeStand, cam.rotation, kneelEye, Quaternion.LookRotation(hem - kneelEye, Vector3.up), 1.1f);

            // 3) Eteği dudağa, sonra alna götür
            Vector3 kissEye = kneel + _env.Forward * 0.5f + Vector3.up * (0.42f * kneelScale);
            Quaternion kissRot = Quaternion.LookRotation((hem + Vector3.down * 0.05f) - kissEye, Vector3.up);
            yield return MoveCamera(kneelEye, cam.rotation, kissEye, kissRot, 0.7f);
            yield return new WaitForSeconds(0.45f);
            Quaternion foreheadRot = kissRot * Quaternion.Euler(14f, 0f, 0f);
            yield return MoveCamera(kissEye, kissRot, kissEye + Vector3.down * 0.04f, foreheadRot, 0.45f);
            yield return new WaitForSeconds(0.35f);
            _audio.Play("rustle", 0.6f);

            // 4) Kalk, başını kaldır: İmparatorun yüzü
            yield return MoveCamera(cam.position, cam.rotation, eyeStand, Quaternion.LookRotation(head - eyeStand, Vector3.up), 1.4f);
            _camOverride = false;

            StartCoroutine(_ch1 ? SpeechRoutineCh1() : SpeechRoutine());
        }

        private IEnumerator SpeechRoutine()
        {
            _env.AdvanceTimeOfDay(1f, 40f);   // konuşmalar sürerken güneş batar
            yield return new WaitForSeconds(0.4f);
            _emperor.SetLookAt(true, _player.transform.position);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, _conduct.RefusedBow
                ? "“Kalk, şehzade. Geç de olsa eğilmeyi biliyormuşsun.”"
                : "“Kalk, şehzade. Boyun babanın omzuna yetişmiş.”", 3.8f, 0.5f);

            // Babaya döner: sefer
            _emperor.SetLookAt(true, _father.transform.position);
            yield return new WaitForSeconds(0.5f);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Bey. Sınır boyları yanıyor. Ordu ay dönmeden yola çıkar.”", 4.6f, 0.2f);
            _audio.SetMehter(0.2f, 8f);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Sancağınla, kılıcınla, sipahinle gelirsin.”", 3.6f, 0.3f);
            _father.Bow(1.6f, 0.9f);
            yield return SayWait(DivanCallHud.SpeakerFather, _father, "“Ferman hünkârımındır.”", 3.0f, 0.6f);

            // Ağabeye döner
            _emperor.SetLookAt(true, _brother.transform.position);
            yield return new WaitForSeconds(0.5f);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor,
                "“Oğlun da gelsin, Bey. Talimhanede adı çıkmış; bakalım cenk meydanında da çıkacak mı.”", 5.2f, 0.3f);
            _brother.WalkTo(_env.BrotherPos + _env.Forward * 0.35f, 0.8f);
            yield return new WaitForSeconds(0.5f);
            _brother.Bow(1.3f, 0.55f);
            yield return SayWait(DivanCallHud.SpeakerBrother, _brother, "“Başım üstüne, hünkârım. Bu kılıç bugünü bekliyordu.”", 4.0f, 0.4f);

            // Sessizlik: İmparator şehzadeye bakar
            _emperor.SetLookAt(true, _player.transform.position);
            LookAtFigure(_emperor);
            _audio.Play("heart", 0.75f);
            yield return new WaitForSeconds(1.6f);
            yield return SayWait(DivanCallHud.SpeakerThought, null,
                "<i>Bana bakıyor… Beni de mi? Daha bugün ormanda bir domuzdan kaçtım…</i>", 4.4f, 0.6f, false);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Küçük şehzade sarayda kalsın.”", 3.0f, 0.9f);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Bir ocağın bütün oğulları aynı sefere çıkmaz.”", 4.2f, 0.4f);
            yield return SayWait(DivanCallHud.SpeakerThought, null, "<i>Kalıyorum. Sevinmem gerekirdi…</i>", 3.4f, 0.4f, false);

            // Herkese
            _emperor.SetLookAt(false, Vector3.zero);
            _emperor.FacePoint(B(0f, 10f), false);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor,
                "“Unutmayın: Taht da memleket de kimsenin malı değildir. Biz ona emanetiz; o hepimizden önce gelir.”", 5.8f, 0.3f);

            // Yarım kalan söz
            _vizier.SetLookAt(true, _emperor.transform.position);
            yield return SayWait(DivanCallHud.SpeakerVizier, _vizier, "“Elbette hünkârım. Nizam-ı âlem için kimi zaman…”", 3.3f, 0f);
            _emperor.SetLookAt(true, _vizier.transform.position);
            _emperor.Point(1.6f);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Sırası değil, Paşa.”", 2.6f, 0.2f);
            _vizier.Bow(1.4f, 0.8f);
            yield return SayWait(DivanCallHud.SpeakerThought, null, _conduct.ReadScribePaper
                ? "<i>Nizam-ı âlem… Kâtibin kâğıdında da bu söz yazıyordu. Mürekkebi daha kurumamıştı.</i>"
                : "<i>Nizam-ı âlem… Lala'nın kitabında görmüştüm bu sözü. Sayfanın gerisini bana okutmamıştı.</i>", 5.2f, 0.4f, false);

            _emperor.SetLookAt(false, Vector3.zero);
            _emperor.FacePoint(B(0f, 10f), false);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Sabah namazından sonra yola revan olunur. Allah yâr ve yardımcımız olsun.”", 4.4f, 0.2f);
            _audio.PlayAt("thump", _guards[2] != null ? _guards[2].transform.position : B(-3.3f, 16f), 0.9f);
            _audio.SetMurmur(0.16f, 0.6f);
            yield return SayWait(DivanCallHud.SpeakerDivan, null, "“Âmin… Âmin…”", 2.2f, 0.3f, false);
            _audio.SetMurmur(0.03f, 1.2f);

            yield return ProcessionRoutine();
        }

        /// <summary>İmparator çıkar, baba son sözünü söyler, ağabey omza el koyar, divan dağılır.</summary>
        private IEnumerator ProcessionRoutine()
        {
            // Herkes eğilir; İmparator halıdan kapıya yürür, kapıkulları ve vezir ardından.
            _father.Bow(2.2f, 1f);
            _brother.Bow(2.2f, 1f);
            _lala.Bow(2.2f, 1f);
            for (int i = 0; i < _notables.Count; i++) _notables[i].Bow(2.2f, 0.9f);
            StartCoroutine(CameraBow(2.0f));

            _emperor.SetBlockerEnabled(false);
            _emperor.WalkPath(ExitPath(B(0.95f, 18.15f), 1.0f), 1.0f);
            _leavers.Add(_emperor);
            _audio.Play("steps", 0.45f);
            LookAtFigure(_emperor);
            yield return new WaitForSeconds(1.1f);
            for (int g = 2; g < 4; g++)
            {
                if (_guards[g] == null) continue;
                _guards[g].SetBlockerEnabled(false);
                Vector3 start = _guards[g].transform.position;
                Vector3 joinA = B(g == 2 ? -0.9f : 2.6f, g == 2 ? 15.0f : 14.6f);
                List<Vector3> path = new List<Vector3> { joinA };
                path.AddRange(ExitPath(B(g == 2 ? -0.7f : 1.0f, 13.0f), g == 2 ? -0.6f : 1.0f));
                _guards[g].WalkPath(path, 1.0f);
                _leavers.Add(_guards[g]);
            }
            yield return new WaitForSeconds(0.8f);
            _vizier.SetLookAt(false, Vector3.zero);
            List<Vector3> vp = new List<Vector3> { B(1.4f, 18.3f) };
            vp.AddRange(ExitPath(B(1.0f, 15.0f), 1.0f));
            _vizier.WalkPath(vp, 0.95f);
            _leavers.Add(_vizier);
            yield return new WaitForSeconds(1.8f);
            _audio.SetMurmur(0.12f, 2f); // İmparator çıkınca fısıltılar başlar

            // Baba şehzadeye döner
            _father.SetLookAt(false, Vector3.zero);
            _father.WalkTo(B(-0.35f, 18.3f), 0.8f);
            LookAtFigure(_father);
            float t = 0f;
            while (_father.IsWalking && t < 4f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _father.SetLookAt(true, _player.transform.position);
            yield return new WaitForSeconds(0.4f);
            yield return SayWait(DivanCallHud.SpeakerFather, _father, "“Oğlum.”", 1.8f, 0.4f);
            string reproach = FatherReproach();
            if (reproach != null)
            {
                yield return SayWait(DivanCallHud.SpeakerFather, _father, reproach, 4.0f, 0.5f);
            }
            yield return SayWait(DivanCallHud.SpeakerFather, _father,
                "“Ben yokken bu ev sana emanet. Annene de kardeşlerine de sen bakacaksın.”", 5.0f, 0.2f);
            _father.Nod(1.0f);
            yield return new WaitForSeconds(0.8f);
            _father.SetLookAt(false, Vector3.zero);
            List<Vector3> fp = new List<Vector3> { B(0.9f, 18.3f) };
            fp.AddRange(ExitPath(B(1.0f, 15.0f), 1.0f));
            _father.WalkPath(fp, 1.0f);
            _leavers.Add(_father);
            _audio.Play("steps", 0.35f);

            // Divan ağaları da yan revaklardan çıkar
            for (int i = 0; i < _notables.Count; i++)
            {
                int side = _notableSide[i];
                _notables[i].SetLookAt(false, Vector3.zero);
                _notables[i].WalkPath(new[]
                {
                    B(side * 5.7f, 1.6f), B(side * 1.0f, 0.7f), B(side * 0.4f, -1.2f), B(0f, -3.6f)
                }, 0.85f + i * 0.06f);
                _leavers.Add(_notables[i]);
            }
            yield return new WaitForSeconds(1.6f);

            // Ağabey yaklaşır, elini omza koyar
            _brother.SetLookAt(false, Vector3.zero);
            _brother.WalkTo(_env.Kneel - _env.Right * 0.62f + _env.Forward * 0.05f, 0.8f);
            LookAtFigure(_brother);
            t = 0f;
            while (_brother.IsWalking && t < 3f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _brother.SetLookAt(true, _player.transform.position);
            yield return new WaitForSeconds(0.35f);
            _brother.HoldArm(true, -64f);
            yield return new WaitForSeconds(0.45f);
            _audio.Play("grip", 0.8f);
            _camDip = 0.035f;
            _shake = 0.2f;
            yield return SayWait(DivanCallHud.SpeakerBrother, _brother, "“Duydun babamı.”", 2.4f, 0.2f);
            if (_conduct.StepTries > 0)
            {
                // Basamaklara yürüdüğünü o da gördü: el omuzda biraz daha sıkılaşır.
                _audio.Play("grip", 0.9f);
                _shake = 0.18f;
                yield return SayWait(DivanCallHud.SpeakerBrother, _brother, "“Bir de… o basamaklardan uzak dur.”", 3.2f, 0.4f);
            }
            yield return SayWait(DivanCallHud.SpeakerBrother, _brother, "“Ben dönene kadar kardeşlerine göz kulak ol…”", 3.8f, 0.5f);
            _audio.Play("grip", 1f);
            _camDip = 0.06f;
            _shake = 0.25f;
            yield return SayWait(DivanCallHud.SpeakerBrother, _brother, "“…Ben dönünce de göreceğiz.”", 3.6f, 0.4f);

            // Ağabey gider; gölgesi yerde bir an…
            _brother.HoldArm(false);
            _camDip = 0f;
            _brother.SetLookAt(false, Vector3.zero);
            _brother.SetBlockerEnabled(false);
            List<Vector3> bp = new List<Vector3> { B(-0.9f, 16.6f) };
            bp.AddRange(ExitPath(B(-0.9f, 14.0f), -0.8f));
            _brother.WalkPath(bp, 1.0f);
            _leavers.Add(_brother);
            LookAtFigure(_brother);
            yield return new WaitForSeconds(1.5f);

            Vector3 feet = _player.transform.position;
            StartCoroutine(FollowFloorBetween(_brother, 2.2f));
            yield return new WaitForSeconds(0.35f);
            _env.DipFlames(0.95f);
            _audio.Play("sting", 0.85f);
            yield return _shadow.Play(_brother.transform, feet, 0.55f, 0.35f, 0.6f);
            yield return new WaitForSeconds(0.4f);
            LookAtFigure(_brother);
            yield return SayWait(DivanCallHud.SpeakerThought, null, "<i>Göreceğiz… Neyi?</i>", 3.0f, 0.8f, false);

            // Lala gelir
            _lala.SetLookAt(false, Vector3.zero);
            _lala.WalkTo(_env.Kneel + _env.Right * 0.85f - _env.Forward * 0.75f, 1.0f);
            LookAtFigure(_lala);
            t = 0f;
            while (_lala.IsWalking && t < 4f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _lala.SetLookAt(true, _player.transform.position);
            yield return SayWait(DivanCallHud.SpeakerLala, _lala, LalaExitLine(), 4.0f, 0.3f);

            // Akşam: güneş batar, divan boşalır
            _env.SetDusk(1f, 12f);
            _audio.SetMurmur(0.02f, 5f);
            _audio.SetMehter(0.15f, 6f);
            _lala.SetLookAt(false, Vector3.zero);
            _lala.WalkPath(new[] { B(0.95f, 3.4f), B(1.0f, 2.1f) }, 0.95f); // açık kapı kanadının önünde bekler

            yield return EndCineRoutine();
            _stage = Stage.Return;
            _stageTimer = 0f;
            _bestProgress = -Progress(); // dönüşte ilerleme kapıya doğru (ölçü ters)
            ObjectiveHUD.Set("Odana dön", "Akşam oldu. Divanın kapısından çık; Lala kapıda bekliyor.");
            _env.ShowObjective(B(0f, 1.0f));
        }

        private List<Vector3> ExitPath(Vector3 first, float laneX)
        {
            return new List<Vector3> { first, B(laneX, 3.0f), B(laneX * 0.4f, 0.4f), B(0f, -3.6f) };
        }

        private IEnumerator LeaveRoutine()
        {
            _stage = Stage.Leaving;
            LockPlayer(true, true);
            _hud.SetGameplayUiVisible(false);
            _hud.SetPrompt(null);
            _env.HideRing();
            _hud.FadeTo(1f, 1.6f);
            _audio.SetMurmur(0f, 1.6f);
            _audio.SetMehter(0.05f, 1.6f);
            yield return SayFor(DivanCallHud.SpeakerThought, null, "<i>Nizam-ı âlem için… Gerisini bilmek istemiyorum.</i>", 3.8f, 4.0f, false);
            while (_hud.FadeAlpha < 0.999f) yield return null; // satır geçilse de kararma tamamlansın
            _hud.HideSubtitle();
            ObjectiveHUD.Hide();
            yield return new WaitForSeconds(0.4f);

            PlayerPrefs.SetInt(DonePrefsKey, 1);
            PlayerPrefs.SetString(NextModeKey, NextModeValue);
            PlayerPrefs.Save();
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            // Divanın kapısı Mabeyn avlusuna açılır; avludan harem kapısıyla harem koridoruna (kol A → şehzadenin odası).
            // Mabeyn sahnesi yoksa eski akış: akşam harem yürüyüşü → Şehzadenin Odası.
            MiniGames.MabeynWalk.MabeynRoute.Go(MiniGames.MabeynWalk.MabeynRoute.Divan, MiniGames.MabeynWalk.MabeynRoute.Harem,
                "HaremWalk_Scene", "harem_walk", MiniGames.MabeynWalk.MabeynRoute.Ch2Evening,
                () => MiniGames.HaremWalk.HaremWalkRoute.Go(
                    MiniGames.HaremWalk.HaremWalkRoute.Route.ToPrinceRoom, "PrinceRoom_Scene", "prince_room"));
        }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_hud != null && _hud.Tick(dt))
            {
                // Kendiliğinden sönen satır sol tıkla geçildi: sıradaki satır/tepki beklemesin.
                _busyUntil = Time.time;
                if (_lastSpeaker != null) { _lastSpeaker.StopTalking(); FeltStopTalking(_lastSpeaker); }
            }
            if (_audio != null) _audio.Tick(dt);
            UpdateLeavers();
            UpdateScribe(dt);
            UpdateFelt();
            if (_cat != null) _cat.Tick(dt, _player != null ? _player.transform.position : Vector3.zero);
            if (_leaving) return;

            if (GameInput.ExitPressed && !MissionBriefing.IsOpen)
            {
                LeaveToHub();
                return;
            }

            switch (_stage)
            {
                case Stage.WalkIn:
                    UpdateWalkIn(dt);
                    break;
                case Stage.Return:
                    UpdateReturn(dt);
                    break;
            }
            if (_stage == Stage.WalkIn || _stage == Stage.Return) UpdateConduct(dt);
        }

        private void UpdateWalkIn(float dt)
        {
            if (_interlude) return; // eğilmeme sahnesi sürüyor (bkz. DivanCallConduct)
            float p = Progress();
            TrackProgress(p, dt);

            if (!_emperorRisen && (p > 10.5f || _stageTimer > 16f))
            {
                StartCoroutine(EmperorRiseRoutine());
            }

            bool canBow = _emperorReady && FlatDistance(_player.transform.position, _env.Kneel) < bowDistance && LookingAt(_emperor.HeadPosition, 0.35f);
            string curiosity = canBow ? null : CuriosityPrompt();
            _hud.SetPrompt(canBow ? GameInput.Hint("[E] İmparatorun eteğini öp", "[X] İmparatorun eteğini öp") : curiosity);
            if (canBow && GameInput.InteractPressed && !MissionBriefing.BlocksInput)
            {
                StartCoroutine(BowRoutine());
                return;
            }
            if (curiosity != null && GameInput.InteractPressed && !MissionBriefing.BlocksInput)
            {
                DoCuriosity();
            }

            if (UpdateRefusalWatch(dt, p)) return;

            if (_stageTimer > hintDelay)
            {
                _stageTimer = 0f;
                if (_emperorReady)
                {
                    Say(DivanCallHud.SpeakerLala, _lala, "“Hünkârın önünde eğil, şehzadem. Eteğini öp.”", 3.6f);
                    ObjectiveHUD.Set("İmparatorun önünde eğil", "Halının ucundaki parlayan halkada dur, İmparatora bak ve E / X'e bas.");
                    _env.ShowRing(_env.Kneel, true, true);
                }
                else
                {
                    Say(DivanCallHud.SpeakerLala, _lala, "“Şehzadem, halının ucuna, basamakların önüne gel. Hünkârı bekletme.”", 4f);
                    _env.ShowRing(_env.Kneel, true, true);
                }
            }
        }

        private void UpdateReturn(float dt)
        {
            float p = Progress();
            TrackProgress(-p, dt);

            // Lala kapıya varınca şehzadeyi bekler
            if (_lala != null && !_lala.IsWalking) _lala.SetLookAt(true, _player.transform.position);

            string curiosity = CuriosityPrompt();
            _hud.SetPrompt(curiosity);
            if (curiosity != null && GameInput.InteractPressed && !MissionBriefing.BlocksInput)
            {
                DoCuriosity();
            }

            // Kapıdaki kapıkulları geçerken hafifçe eğilir
            for (int i = 0; i < 2; i++)
            {
                if (_guards[i] == null || _guardBowed[i]) continue;
                if (FlatDistance(_player.transform.position, _guards[i].transform.position) < 3.6f)
                {
                    _guardBowed[i] = true;
                    _guards[i].Bow(1.2f, 0.45f);
                }
            }

            if (!_thoughtFather && p < 12f && Time.time > _busyUntil)
            {
                _thoughtFather = true;
                Say(DivanCallHud.SpeakerThought, null, _ch1 ? Ch1ReturnThought1 : "<i>Ya babam dönmezse?</i>", _ch1 ? 4.4f : 3.4f);
            }
            else if (_thoughtFather && !_thoughtThrone && p < 7.5f && Time.time > _busyUntil)
            {
                _thoughtThrone = true;
                Say(DivanCallHud.SpeakerThought, null, _ch1 ? Ch1ReturnThought2 :
                    "<i>Taht ağabeyime kalırsa… o zaman küçükleri ne yapar? Beni ne yapar?</i>", 5f);
            }

            Vector3 local = _player.transform.position - B(0f, 0f);
            float x = Vector3.Dot(local, _env.Right);
            if (p < 1.3f && Mathf.Abs(x) < 1.8f)
            {
                StartCoroutine(_ch1 ? LeaveRoutineCh1() : LeaveRoutine());
                return;
            }

            if (_stageTimer > hintDelay)
            {
                _stageTimer = 0f;
                Say(DivanCallHud.SpeakerLala, _lala, "“Kapı bu tarafta, şehzadem. Gel.”", 3.2f);
                ObjectiveHUD.Set("Odana dön", "Halıdan kapıya yürü; Lala kapının yanında bekliyor.");
                _env.ShowRing(B(0f, 1.0f), true, true);
            }
        }

        /// <summary>İlerleme olunca ipucu sayacı sıfırlanır.</summary>
        private void TrackProgress(float p, float dt)
        {
            if (MissionBriefing.IsOpen) return;
            _stageTimer += dt;
            if (p > _bestProgress + 0.6f)
            {
                _bestProgress = p;
                _stageTimer = 0f;
            }
        }

        private void UpdateLeavers()
        {
            if (_env == null) return;
            Vector3 exit = B(0f, -3.6f);
            for (int i = _leavers.Count - 1; i >= 0; i--)
            {
                DivanFigure f = _leavers[i];
                if (f == null)
                {
                    _leavers.RemoveAt(i);
                    continue;
                }
                if (!f.IsWalking && FlatDistance(f.transform.position, exit) < 0.3f)
                {
                    f.gameObject.SetActive(false);
                    _leavers.RemoveAt(i);
                }
            }
        }

        private void UpdateScribe(float dt)
        {
            if (_scribe == null) return;
            _scribeTimer -= dt;
            if (_scribeTimer <= 0f)
            {
                // Kâtip yazar: başı rahleye eğilir kalkar
                _scribe.Nod(0.7f);
                _scribeTimer = 2.5f + Random.value * 2.5f;
            }
        }

        private void LateUpdate()
        {
            if (!_cine && (_stage == Stage.WalkIn || _stage == Stage.Return))
            {
                ResolvePlayerCollision();
            }
            if (_cine && !_camOverride)
            {
                UpdateCineCamera(Time.deltaTime);
            }
        }

        // ------------------------------------------------------------------
        // Sinematik kamera
        // ------------------------------------------------------------------

        private void BeginCine(DivanFigure look)
        {
            _cine = true;
            _lookFigure = look;
            _offYaw = _offPitch = 0f;
            _lookIdle = 0f;
        }

        private void LookAtFigure(DivanFigure f)
        {
            if (f == null) return;
            _lookFigure = f;
        }

        private void LookAtPoint(Vector3 p)
        {
            _lookFigure = null;
            _lookPoint = p;
        }

        private void UpdateCineCamera(float dt)
        {
            if (mainCamera == null || _player == null) return;
            Transform cam = mainCamera.transform;
            Vector3 eye = _player.transform.position + Vector3.up * (eyeHeight - _camDip);

            Vector3 target = _lookFigure != null && _lookFigure.gameObject.activeInHierarchy ? _lookFigure.HeadPosition : _lookPoint;
            Vector3 to = target - eye;
            if (to.sqrMagnitude < 0.0001f) to = cam.forward;
            Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
            Vector3 e = look.eulerAngles;
            float pitch = Mathf.DeltaAngle(0f, e.x);
            float yaw = e.y;

            // Serbest bakış payı (yürünemez, ama baş biraz çevrilebilir); boşta kalınca konuşana geri döner.
            Vector2 input = Vector2.zero;
            Mouse mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked) input += mouse.delta.ReadValue() * 0.1f;
            input += GameInput.GamepadLook * (dt * 0.6f);
            if (MissionBriefing.IsOpen) input = Vector2.zero;
            if (input.sqrMagnitude > 0.0001f)
            {
                _lookIdle = 0f;
                _offYaw = Mathf.Clamp(_offYaw + input.x, -40f, 40f);
                _offPitch = Mathf.Clamp(_offPitch - input.y, -25f, 25f);
            }
            else
            {
                _lookIdle += dt;
                if (_lookIdle > 1.6f)
                {
                    float k = 1f - Mathf.Exp(-dt * 1.2f);
                    _offYaw = Mathf.Lerp(_offYaw, 0f, k);
                    _offPitch = Mathf.Lerp(_offPitch, 0f, k);
                }
            }

            Quaternion want = Quaternion.Euler(Mathf.Clamp(pitch + _offPitch + _bowPitch, -70f, 70f), yaw + _offYaw, 0f);
            cam.rotation = Quaternion.Slerp(cam.rotation, want, 1f - Mathf.Exp(-dt * 4f));

            Vector3 shake = Vector3.zero;
            if (_shake > 0f)
            {
                _shake = Mathf.Max(0f, _shake - dt);
                float a = _shake * 0.03f;
                shake = new Vector3((Mathf.PerlinNoise(Time.time * 25f, 0f) - 0.5f) * a, (Mathf.PerlinNoise(0f, Time.time * 25f) - 0.5f) * a, 0f);
            }
            cam.position = Vector3.Lerp(cam.position, eye, 1f - Mathf.Exp(-dt * 8f)) + shake;
        }

        /// <summary>Oyuncu da başını eğer (İmparator geçerken).</summary>
        private IEnumerator CameraBow(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                _bowPitch = Mathf.Sin(Mathf.Clamp01(t / seconds) * Mathf.PI) * 24f;
                yield return null;
            }
            _bowPitch = 0f;
        }

        /// <summary>Bakışı ağabeyle oyuncunun arasındaki zemine indirir (gölgesi görünsün diye).</summary>
        private IEnumerator FollowFloorBetween(DivanFigure f, float seconds)
        {
            float t = 0f;
            while (t < seconds && f != null)
            {
                t += Time.deltaTime;
                Vector3 a = f.transform.position;
                Vector3 b = _player.transform.position;
                LookAtPoint(Vector3.Lerp(b, a, 0.55f));
                yield return null;
            }
        }

        private IEnumerator EndCineRoutine()
        {
            // Bakışı yatay hizaya getir ki kontrol geri verildiğinde kamera sıçramasın
            Vector3 fwd = mainCamera.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = _env.Forward;
            fwd.Normalize();
            LookAtPoint(_player.transform.position + Vector3.up * eyeHeight + fwd * 6f);
            _hud.SetCinematic(false);
            yield return new WaitForSeconds(0.6f);

            Vector3 f2 = mainCamera.transform.forward;
            f2.y = 0f;
            float yaw = f2.sqrMagnitude > 0.001f ? Mathf.Atan2(f2.x, f2.z) * Mathf.Rad2Deg : _player.Yaw;
            _cine = false;
            _camDip = 0f;
            _player.Initialize(mainCamera, _player.transform.position, yaw);
            _lastPlayerPos = _player.transform.position;
            _hud.SetGameplayUiVisible(true);
            LockPlayer(false);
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

        // ------------------------------------------------------------------
        // Konuşma yardımcıları
        // ------------------------------------------------------------------

        /// <summary>Kendiliğinden sönen satır (beklenmez). Sol tıkla erken söner (HUD Tick → DialogueInput).</summary>
        private void Say(string speaker, DivanFigure who, string text, float seconds, bool lookAtSpeaker = true)
        {
            ShowLine(speaker, who, text, seconds, lookAtSpeaker, false);
        }

        private int ShowLine(string speaker, DivanFigure who, string text, float seconds, bool lookAtSpeaker, bool held)
        {
            int id = _hud.ShowSubtitle(speaker + text, seconds, held);
            _busyUntil = Time.time + seconds;
            _lastSpeaker = who;
            if (who != null)
            {
                who.TalkFor(seconds - 0.4f);
                FeltTalkFor(who, seconds - 0.4f);
                if (_cine && lookAtSpeaker) LookAtFigure(who);
            }
            return id;
        }

        /// <summary>Satırı gösterir ve süresi + ara kadar bekler; sol tıkla satır geçilir (ara kısalır).</summary>
        private IEnumerator SayWait(string speaker, DivanFigure who, string text, float seconds, float gap, bool lookAtSpeaker = true)
        {
            bool skipped = false;
            yield return SayFor(speaker, who, text, seconds, seconds, lookAtSpeaker, s => skipped = s);
            float g = skipped ? Mathf.Min(gap, 0.15f) : gap;
            if (g > 0f) yield return new WaitForSeconds(g);
        }

        /// <summary>
        /// Satırı <paramref name="seconds"/> boyunca gösterir, akışı <paramref name="wait"/> kadar bekletir; sol tıkla
        /// bekleme biter ve satır söner (araya başka satır girdiyse ona dokunmaz). wait &lt; seconds ise satırın kalan
        /// süresi HUD'da kendiliğinden sönen satır olarak sürer (yine tıkla geçilebilir).
        /// </summary>
        private IEnumerator SayFor(string speaker, DivanFigure who, string text, float seconds, float wait,
            bool lookAtSpeaker = true, System.Action<bool> onDone = null)
        {
            int id = ShowLine(speaker, who, text, seconds, lookAtSpeaker, true);
            DialogueInput.MarkLineActive();
            yield return null; // satırı açan kare tığı geçirmesin
            bool skipped = false;
            float t = 0f;
            while (t < wait)
            {
                if (DialogueInput.TryConsumeAdvance())
                {
                    skipped = true;
                    break;
                }
                t += Time.deltaTime;
                yield return null;
            }
            if (skipped && _hud.CurrentSubtitleId == id)
            {
                _hud.HideSubtitle(id);
                if (Time.time < _busyUntil) _busyUntil = Time.time;
                if (who != null) { who.StopTalking(); FeltStopTalking(who); }   // satır geçildi: keçe jest de biter
            }
            else
            {
                _hud.ReleaseSubtitle(id);
            }
            onDone?.Invoke(skipped);
        }

        private IEnumerator WaitNotBusy()
        {
            while (Time.time < _busyUntil) yield return null;
        }

        // ------------------------------------------------------------------
        // Oyuncu çarpışması (FirstPersonController duvarlarla çarpışmaz)
        // ------------------------------------------------------------------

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

            // Son güvenlik ağı: duvar/kapı aralığından sızıp salon dışına çıkılamasın (salon yerel eksenlerinde sınır).
            {
                Vector3 o = B(0f, 0f);
                float sc = Mathf.Max(0.001f, (B(0f, 1f) - o).magnitude);
                Vector3 rel = pos - o;
                float lx = Mathf.Clamp(Vector3.Dot(rel, _env.Right) / sc, -6.3f, 6.3f);
                float lz = Mathf.Clamp(Vector3.Dot(rel, _env.Forward) / sc, -0.15f, 23.2f);
                Vector3 flat = o + _env.Right * (lx * sc) + _env.Forward * (lz * sc);
                pos = new Vector3(flat.x, pos.y, flat.z);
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

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------

        /// <summary>Oyuncunun salon ekseni boyunca ilerlemesi (Blender y: kapı 0, basamak dibi ~18).</summary>
        private float Progress()
        {
            if (_player == null || _env == null) return 0f;
            Vector3 d = _player.transform.position - B(0f, 0f);
            return Vector3.Dot(d, _env.Forward) / Mathf.Max(0.001f, (B(0f, 1f) - B(0f, 0f)).magnitude);
        }

        private bool LookingAt(Vector3 point, float minDot)
        {
            if (mainCamera == null) return false;
            Vector3 to = point - mainCamera.transform.position;
            if (to.sqrMagnitude < 0.0001f) return true;
            return Vector3.Dot(mainCamera.transform.forward, to.normalized) > minDot;
        }

        /// <summary>locked: yürüyüş ve fareyle bakış kapanır. keepCursor: sinematikte imleç gizli/kilitli kalsın
        /// (fareyle serbest bakış payı okunabilsin).</summary>
        private void LockPlayer(bool locked, bool keepCursor = false)
        {
            if (_player == null) return;
            _player.SetInputLocked(locked);
            if (!locked || keepCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private static float YawTowards(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ------------------------------------------------------------------
        // Keçe karakterler: 2D rig'ler DivanFigure yer tutucularına takılır (3D görselleri gizlenir; yürüme, eğilme,
        // oturup kalkma, collider ve HeadPosition aynen çalışır).
        // ------------------------------------------------------------------

        private class FeltEntry
        {
            public DivanFigure Figure;
            public FeltCharacterView View;
            public float BaseY;      // rig kökünün ayakta iken (host yerel) yüksekliği
            public bool CanSit;      // oturan / kalkan figür: rig, figürün çöküşü kadar aşağı iner
            public float TalkUntil;
        }

        private readonly Dictionary<DivanFigure, FeltEntry> _felt = new Dictionary<DivanFigure, FeltEntry>();
        private float _feltBrightness = -1f;

        /// <summary>
        /// Figürün boyunda (Height: üslup + Ch1 'young' boyu) ayakta duran keçe rig takar. canSit: figür oturuyorsa
        /// (İmparator, baba, ağalar, kâtip) rig her kare figürün oturuşundaki çöküş kadar aşağı kaydırılır; böylece baş
        /// oturan figürün başı hizasında kalır, bacaklar koltuğun / sedirin / zeminin arkasında kalır. Kalkınca kendiliğinden
        /// ayağa döner.
        /// </summary>
        private void AttachFelt(DivanFigure f, FeltCharacterId id, bool canSit = false)
        {
            if (f == null) return;
            FeltCharacterView v = FeltCharacters.Attach(f.transform, id, f.Height);
            if (v == null) return;
            _felt[f] = new FeltEntry { Figure = f, View = v, BaseY = v.transform.localPosition.y, CanSit = canSit };
            if (canSit) ApplyFeltSeat(_felt[f]);
        }

        private void FeltTalkFor(DivanFigure f, float seconds)
        {
            FeltEntry e;
            if (f == null || !_felt.TryGetValue(f, out e)) return;
            e.TalkUntil = Mathf.Max(e.TalkUntil, Time.time + Mathf.Max(0.2f, seconds));
        }

        private void FeltStopTalking(DivanFigure f)
        {
            FeltEntry e;
            if (f != null && _felt.TryGetValue(f, out e)) e.TalkUntil = 0f;
        }

        private void FeltWave(DivanFigure f, float seconds)
        {
            FeltEntry e;
            if (f == null || !_felt.TryGetValue(f, out e) || e.View == null) return;
            e.View.Wave(seconds);
        }

        private void UpdateFelt()
        {
            if (_felt.Count == 0) return;
            // Işıksız sprite'lar salonda parlamasın: altın saatte hafif, alacakaranlıkta (kandiller baskın) daha loş.
            float bright = 0.88f;
            if (_env != null) bright = Mathf.Lerp(0.88f, 0.6f, Mathf.Clamp01(_env.CurrentPreset().Lamps));
            bool brightChanged = Mathf.Abs(bright - _feltBrightness) > 0.005f;
            if (brightChanged) _feltBrightness = bright;

            foreach (FeltEntry e in _felt.Values)
            {
                if (e.View == null || e.Figure == null) continue;
                if (brightChanged) e.View.SetBrightness(bright);
                e.View.SetTalking(Time.time < e.TalkUntil);
                if (e.CanSit) ApplyFeltSeat(e);
            }
        }

        /// <summary>DivanFigure oturunca görseli boyunun 0.46'sı kadar iner; aynı çöküşü baş yüksekliğinden okuyup rig'e uygular.</summary>
        private static void ApplyFeltSeat(FeltEntry e)
        {
            float h = e.Figure.Height;
            Transform ft = e.Figure.transform;
            float drop = Mathf.Clamp(h * 0.93f - (e.Figure.HeadPosition.y - ft.position.y), 0f, h * 0.46f);
            float hs = Mathf.Approximately(ft.lossyScale.y, 0f) ? 1f : ft.lossyScale.y;
            Vector3 lp = e.View.transform.localPosition;
            lp.y = e.BaseY - drop / hs;
            e.View.transform.localPosition = lp;
        }

        private void LeaveToHub()
        {
            if (_leaving) return;
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MiniGameSession.ReturnToHub();
        }
    }
}
