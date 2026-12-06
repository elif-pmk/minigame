using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using Game.Story;
using MiniGames.HaremWalk;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.PrinceRoom
{
    /// <summary>
    /// Şehzadenin Odası — Uyku Vakti (Chapter I'in son adımı).
    /// Aşık Kemiği'nden sonra gece: Lala şehzadeyi odasına bırakır, "hayırlı geceler" der ve kapıyı örter.
    /// Oyuncu odada dolaşıp oyuncaklarına bakabilir; yatağa bakıp E / X ile yatınca kamera yatağa iner,
    /// kandiller kısılır, son bir düşünce, göz kapakları ağırlaşır ve Rüya Alemi'ne geçilir (ilk kâbusun öncesi).
    /// Her şey çalışma zamanında kurulur; sahnede sadece kamera ve bu bileşen vardır.
    /// Chapter II modları ("prince_room_mode" PlayerPrefs, açılışta okunup silinir):
    ///  - ch2_morning: "Altı yıl sonra" → ağabey kapıdan uyandırır → [E] Odadan çık → HaremWalk sabah rotası → Okçuluk.
    ///  - ch2_night:   Lala "senden iyi bey olur" → yorgandaki ağabeyin eski yayı → [E] Yat → Kabus 2 (NightmarePalace).
    ///  - ch2_dawn:    ordu yola çıkar, pencereden son bakış → kararma → karanlıkta "Dört yıl sonra" → Chapter III: Otağ (WarCouncil).
    /// Hikâye hiçbir noktada hub'a dönmez; hub'a yalnızca Tab / View (geliştirici kısayolu) ile dönülür.
    /// </summary>
    public class PrinceRoomManager : MonoBehaviour
    {
        public const string PrefsKey = "prince_room_slept";

        /// <summary>
        /// Sahneler arası mod: "ch2_morning" (Chapter II sabahı, NightmareStable bırakır) ya da "ch2_night"
        /// (Chapter II gecesi, DivanCall bırakır). Açılışta okunur ve silinir; yoksa Chapter I gecesi.
        /// </summary>
        public const string ModeKey = "prince_room_mode";

        private enum Mode
        {
            ChapterOne,
            Ch2Morning,
            Ch2Night,
            Ch2Dawn
        }

        private enum State
        {
            Intro,
            Free,
            LyingDown,
            Leaving
        }

        private enum Target
        {
            None,
            Bed,
            Horse,
            Sword,
            Window,
            Door,
            Bow
        }

        private Mode _mode = Mode.ChapterOne;
        private bool Ch2 => _mode != Mode.ChapterOne;
        private PrinceRoomLala _brother;   // Chapter II sabahı: kapıdaki büyük ağabey
        private Transform _bow;            // Chapter II gecesi: ağabeyin yatağa bıraktığı eski yayı
        private bool _bowTaken;

        [Header("Oyuncu (çocuk şehzade)")]
        public float eyeHeight = 1.38f;
        public float walkSpeed = 2.6f;
        public float sprintSpeed = 3.8f;
        public float interactDistance = 1.9f;
        public float bedInteractDistance = 2.7f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        private PrinceRoomEnvironment _env;
        private PrinceRoomHud _hud;
        private PrinceRoomAudio _audio;
        private PrinceRoomLala _lala;
        // Keçe rig'ler (yer tutucu figürlerin 3D görselleri gizlenir; yürüme/konuşma mantığı aynen sürer)
        private FeltCharacterView _lalaFelt, _brotherFelt;

        private FirstPersonController _player;
        private Vector3 _lastPlayerPos;
        private const float PlayerRadius = 0.28f;
        // Alçak yoklama: yatak, sandık, mangal gibi alçak eşyalara da çarpılsın (halı/minder NC_ olduğu için takılmaz).
        private const float PlayerProbeHeight = 0.5f;

        private State _state = State.Intro;
        private bool _lalaSpoken;   // Lala sözünü bitirdi (oyuncaklar artık altyazısını bölmez)
        private bool _lalaDone;     // Lala gitti, kapı kapandı (yatağa yatılabilir)
        private bool _toyBusy;
        private bool _leaving;
        private Target _looked = Target.None;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            ReadMode();

            _env = gameObject.AddComponent<PrinceRoomEnvironment>();
            _env.Build();
            // Hikâye gün saati: Ch1 / Ch2 gecesi = gece (harem yürüyüşünün gece başından koyu), Ch2 sabahı = erken sabah,
            // Kabus 2 sonrası = şafak.
            _env.ApplyTimeOfDay(_mode == Mode.Ch2Morning ? StoryTimeOfDay.Stage.EarlyMorning
                : (_mode == Mode.Ch2Dawn ? StoryTimeOfDay.Stage.Dawn : StoryTimeOfDay.Stage.Night));

            SetupCamera();
            SetupPlayer();
            BuildDoorwayBarrier();

            _audio = new PrinceRoomAudio();
            _audio.Build(transform, _env.WindowCenter, _env.CenterLampPos);
            if (_mode == Mode.Ch2Morning || _mode == Mode.Ch2Dawn)
            {
                // Sabah / şafak: kandil çıtırtısı ve cırcır böcekleri yok.
                _audio.SetCrackleLevel(0f);
                _audio.SetCricketsVolume(0f);
            }

            _hud = new PrinceRoomHud();
            _hud.Build();
            _hud.SetFadeImmediate(1f);

            if (_mode == Mode.Ch2Dawn)
            {
                _audio.StartMehter(transform, _env.WindowCenter, 0f);
                BuildBrotherBow();
                StartCoroutine(DawnRoutine());
                return;
            }

            if (_mode == Mode.Ch2Morning)
            {
                _brother = PrinceRoomLala.CreateBrother(transform, _env.LalaPos, _env.BedApproach);
                // Ağabey (Chapter I'in küçük ağabeyi, altı yıl sonra; ~1.78) → Abi2. Erken sabah, oda loş.
                _brotherFelt = FeltCharacters.Attach(_brother.transform, FeltCharacterId.Abi2, 1.78f);
                if (_brotherFelt != null) _brotherFelt.SetBrightness(0.85f);
                StartCoroutine(MorningRoutine());
                return;
            }

            _lala = PrinceRoomLala.Create(transform, _env.LalaPos, _env.Spawn);
            // Lala kapıda ayakta → bottom = 0: otomatik tam boy LalaAyakta. Gece, kandil ışığı.
            _lalaFelt = FeltCharacters.Attach(_lala.transform, FeltCharacterId.Lala, 1.78f);
            if (_lalaFelt != null) _lalaFelt.SetBrightness(0.6f);
            if (_mode == Mode.Ch2Night) BuildBrotherBow();

            StartCoroutine(FlowRoutine());
        }

        private void ReadMode()
        {
            string m = PlayerPrefs.GetString(ModeKey, string.Empty);
            if (PlayerPrefs.HasKey(ModeKey))
            {
                PlayerPrefs.DeleteKey(ModeKey);
                PlayerPrefs.Save();
            }
            _mode = m == "ch2_morning" ? Mode.Ch2Morning
                : (m == "ch2_night" ? Mode.Ch2Night : (m == "ch2_dawn" ? Mode.Ch2Dawn : Mode.ChapterOne));
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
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
            mainCamera.backgroundColor = MiniGames.DivanCall.ChapterOneFelt.Wool(_env.TimeOfDay.SkyColor);
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.fieldOfView = 68f;
            UnityEngine.Rendering.Volume vol = StoryTimeOfDay.ApplyPostFx(mainCamera, _env.TimeOfDay);
            // Keçe: gece kandil ışıltısı için biraz daha bloom ve vinyet; gündüz daha sade.
            bool night = _env.TimeOfDay.BelowHorizon;
            MiniGames.DivanCall.ChapterOneFelt.TunePostFx(vol, -6f, night ? 4f : 3f, night ? 0.3f : 0.24f, night ? 0.3f : 0.22f);
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("PR_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            // Chapter II: altı yıl geçti, şehzade artık delikanlı (göz hizası yükselir).
            if (Ch2) eyeHeight = Mathf.Max(eyeHeight, 1.56f);
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            // Serbest odada zıplanır; yatarken / ara sahnede girdi zaten kilitli.
            _player.jumpVelocity = FirstPersonController.StoryJumpVelocity;
            // Çocuk boyu: adımlar daha kısa ve sık hissettirsin.
            _player.headBobAmount = 0.035f;
            _player.headSwayAmount = 0.03f;

            if (_mode == Mode.Ch2Morning)
            {
                // Sabah yataktan kalkılır: ayaklar yatağın önünde, yüz kapıya dönük (kamerayı MorningRoutine sürer).
                _player.Initialize(mainCamera, _env.BedApproach, YawTowards(_env.BedApproach, _env.LalaPos));
                _lastPlayerPos = _player.transform.position;
                LockPlayer(true);
                return;
            }

            if (_mode == Mode.Ch2Dawn)
            {
                // Şafak: yataktan kalkılır; yüz pencereye dönük (kamerayı DawnRoutine sürer).
                _player.Initialize(mainCamera, _env.BedApproach, YawTowards(_env.BedApproach, _env.WindowCenter));
                _lastPlayerPos = _player.transform.position;
                LockPlayer(true);
                return;
            }

            Vector3 toBed = _env.BedApproach - _env.Spawn;
            toBed.y = 0f;
            float yaw = toBed.sqrMagnitude > 0.01f ? Mathf.Atan2(toBed.x, toBed.z) * Mathf.Rad2Deg : 0f;
            _player.Initialize(mainCamera, _env.Spawn, yaw);
            _lastPlayerPos = _player.transform.position;
            LockPlayer(true);
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------

        private IEnumerator FlowRoutine()
        {
            // Oyuncu koridordan yürüyüp kapıyı açarak geldi (HaremWalk): ara yazı yok, sadece kısa açılma
            _hud.SetGameplayUiVisible(false);
            _hud.FadeTo(0f, 0.9f);
            yield return new WaitForSeconds(0.6f);

            // Nasıl oynanır kartı yok: geçiş sahnesi, görev paneli ve ipuçları yeterli.
            _hud.SetGameplayUiVisible(true);
            ObjectiveHUD.Set("Lala'yı dinle", "Kapıda seni uğurluyor.");

            yield return LalaRoutine();

            _lalaDone = true;
            if (_mode == Mode.Ch2Night && !_bowTaken)
            {
                ObjectiveHUD.Set("Uyku vakti — yatağına yat", "Yorganın üstünde bir şey duruyor.");
            }
            else
            {
                ObjectiveHUD.Set("Uyku vakti — yatağına yat", "Yorgana bak ve E / X'e bas.\nİstersen önce odanda biraz dolaş.");
            }
        }

        private IEnumerator LalaRoutine()
        {
            yield return new WaitForSeconds(0.3f);

            // Lala arkadan seslenir; şehzade ona döner (kısa, kilitli), sonra serbest kalır.
            LalaTalk(true);
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerLala + "“Şehzadem… Hayırlı geceler.”", 3.2f, false);
            yield return TurnPlayerTowards(_lala.transform.position, 1.4f);
            LockPlayer(false);
            _state = State.Free;
            yield return LineWait(1.8f);
            if (_mode == Mode.Ch2Night)
            {
                // Chapter II sonu: baba ve büyük ağabey şafakta sefere çıkıyor; Lala'nın övgüsü (senaryo: "senden iyi bey olur").
                yield return Say(PrinceRoomHud.SpeakerLala +
                    "“Baban da ağabeyin de şafakta yola çıkıyor. Saray bu gece erken sustu.”", 4.4f, 4.6f);
                yield return Say(PrinceRoomHud.SpeakerLala +
                    "“Kim ne derse desin, şehzadem… senden iyi bey olur. Ben bilirim.”", 4.4f, 4.6f);
            }
            else
            {
                yield return Say(PrinceRoomHud.SpeakerLala +
                    "“Bugün bahçede kardeşlerini güzel yendin. Baban şafakta yola çıkıyor; duysa memnun olurdu.”", 4.4f, 4.6f);
                yield return Say(PrinceRoomHud.SpeakerLala +
                    "“Kandili çok yakma, erkenden uyu. Ben kapının dışındayım.”", 3.8f, 4.0f);
            }
            LalaTalk(false);
            _lalaSpoken = true;

            // Kapı oyuncunun içinden geçmesin: oyuncu odanın içinde ve kanadın dönüş alanının dışında olana kadar bekle.
            float waited = 0f;
            bool nudged = false;
            while (!PlayerClearOfDoor())
            {
                waited += Time.deltaTime;
                if (!nudged && waited > 5f)
                {
                    nudged = true;
                    LalaTalk(true);
                    _hud.ShowSubtitle(PrinceRoomHud.SpeakerLala + "“Haydi şehzadem, içeri geç de kapıyı örteyim.”", 3.5f);
                    ObjectiveHUD.Set("Odana geç", "Lala kapıyı örtmek için bekliyor.");
                }
                if (nudged && waited > 8.5f) LalaTalk(false);
                yield return null;
            }
            LalaTalk(false);
            if (nudged) ObjectiveHUD.Set("Lala'yı dinle", "Kapıda seni uğurluyor.");

            // Lala döner, koridora birkaç adım atar; kapı ağır ağır kapanır.
            yield return _lala.WalkTo(_env.LalaLeave, 1.1f);
            _audio.PlayAt("door_creak", _env.DoorClosedCenter, 0.8f);
            yield return _env.CloseDoorRoutine(2.1f);
            _audio.PlayAt("door_latch", _env.DoorClosedCenter, 1f);
            if (_lala != null) Destroy(_lala.gameObject);

            yield return new WaitForSeconds(0.8f);
            if (_state == State.Free)
            {
                _hud.ShowSubtitle(PrinceRoomHud.SpeakerThought + (_mode == Mode.Ch2Night
                    ? "<i>Yarın bu saatte ağabeyim yollarda olacak. Neden içim rahatladı?</i>"
                    : "<i>Kapı kapanınca oda birden büyüdü sanki.</i>"), 3.6f);
            }
        }

        private IEnumerator TurnPlayerTowards(Vector3 point, float seconds)
        {
            Vector3 to = point - _player.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) yield break;
            float from = _player.Yaw;
            float target = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
                _player.Initialize(mainCamera, _player.transform.position, Mathf.LerpAngle(from, target, k));
                yield return null;
            }
        }

        private bool PlayerClearOfDoor()
        {
            if (_player == null) return true;
            if (_state != State.Free) return true; // yatarken zaten odanın içindeyiz
            Vector3 p = _player.transform.position;
            Vector3 inward = PrinceRoomEnvironment.Flat(_env.BedApproach - _env.DoorClosedCenter);
            Vector3 fromDoor = p - _env.DoorClosedCenter;
            fromDoor.y = 0f;
            bool inside = Vector3.Dot(fromDoor, inward) > 0.45f;
            bool clearOfLeaf = FlatDistance(p, _env.DoorHinge) > 1.55f;
            return inside && clearOfLeaf;
        }

        // ------------------------------------------------------------------
        // Update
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

            if (_state == State.Free)
            {
                UpdateInteraction();
            }
            UpdateObjectiveMarker();
        }

        /// <summary>Görev işaretçisi: yalnızca serbest gezinirken ve fiziksel hedef varken (duvar arkasında da görünür).</summary>
        private void UpdateObjectiveMarker()
        {
            Vector3 p;
            if (_state == State.Free && !_toyBusy && TryGetObjectivePoint(out p)) ObjectiveMarker.Show(p);
            else if (ObjectiveMarker.Visible) ObjectiveMarker.Hide();
        }

        private bool TryGetObjectivePoint(out Vector3 p)
        {
            p = Vector3.zero;
            if (_env == null || !_lalaDone) return false;
            if (_mode == Mode.Ch2Dawn) { p = _env.WindowCenter + Vector3.up * 0.5f; return true; }
            if (_mode == Mode.Ch2Morning) { p = _env.DoorClosedCenter + Vector3.up * 1.0f; return true; }
            if (_mode == Mode.Ch2Night && !_bowTaken && _bow != null) { p = ObjectCenter(_bow) + Vector3.up * 0.45f; return true; }
            p = _env.BedCenter + Vector3.up * 0.6f;
            return true;
        }

        /// <summary>Kapı boşluğuna görünmez bir engel: oyuncu açık kapıdan koridora / haritanın dışına çıkamasın.</summary>
        private void BuildDoorwayBarrier()
        {
            Vector3 inward = PrinceRoomEnvironment.Flat(_env.BedApproach - _env.DoorClosedCenter);
            Vector3 axis = Mathf.Abs(inward.x) > Mathf.Abs(inward.z)
                ? new Vector3(Mathf.Sign(inward.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(inward.z));
            if (Vector3.Angle(inward, axis) < 25f) inward = axis;
            GameObject go = new GameObject("PR_DoorwayBarrier");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(_env.DoorClosedCenter.x, 1.5f, _env.DoorClosedCenter.z) - inward * 0.05f;
            go.transform.rotation = Quaternion.LookRotation(inward, Vector3.up);
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(1.7f, 3f, 0.2f);
        }

        private void LateUpdate()
        {
            if (_state == State.Free || _state == State.Intro)
            {
                ResolvePlayerCollision();
            }
        }

        private void UpdateInteraction()
        {
            _looked = _toyBusy ? Target.None : FindLookedTarget();
            if (_looked == Target.None)
            {
                _hud.SetPrompt(null);
                return;
            }

            _hud.SetPrompt(PromptFor(_looked));
            if (!GameInput.InteractPressed || MissionBriefing.BlocksInput) return;

            switch (_looked)
            {
                case Target.Bed:
                    StartCoroutine(LieDownRoutine());
                    break;
                case Target.Horse:
                    StartCoroutine(ToyRoutine(_env.ToyHorse, 10f, 0.05f, HorseThought()));
                    break;
                case Target.Sword:
                    StartCoroutine(ToyRoutine(_env.WoodenSword, 6f, 0.07f, SwordThought()));
                    break;
                case Target.Window:
                    if (_mode == Mode.Ch2Dawn) StartCoroutine(DawnWindowRoutine());
                    else StartCoroutine(ThoughtOnlyRoutine(WindowThought()));
                    break;
                case Target.Door:
                    StartCoroutine(LeaveRoomRoutine());
                    break;
                case Target.Bow:
                    StartCoroutine(BowRoutine());
                    break;
            }
        }

        private string HorseThought()
        {
            switch (_mode)
            {
                case Mode.Ch2Morning: return "Ağabeyim kaldır diyor. Kaldırmayacağım; bu at benim.";
                case Mode.Ch2Night: return "Tahta atım. Ağabeyim sabah kaldır dedi; şimdi kendisi gidiyor.";
                default: return "Tahta atım… Ahırdaki taylar bundan çok daha güzel. Yarın yine onları görmeye gitsem keşke.";
            }
        }

        private string SwordThought()
        {
            switch (_mode)
            {
                case Mode.Ch2Morning: return "Bugün gerçeğiyle talim var. Bu, onun yanında tüy gibi kalır.";
                case Mode.Ch2Night: return "Bugün elime gerçeğini verdiler. Elim hâlâ titriyor.";
                default: return "Ağabeylerimin kılıçları gibi değil. Babam bir gün bunu gerçeğiyle değiştirecek… istesem de, istemesem de.";
            }
        }

        private string WindowThought()
        {
            switch (_mode)
            {
                case Mode.Ch2Morning: return "Ahırın damı buradan görünüyor. Oraya en son ne zaman gittim?";
                case Mode.Ch2Night: return "Avluda meşaleler yanıyor, atlar eyerleniyor… Şafakta gidecekler.";
                default: return "Ay ne kadar parlak. Ahırdaki o hasta at… şimdi uyuyabiliyor mudur?";
            }
        }

        private static string PromptFor(Target t)
        {
            switch (t)
            {
                case Target.Bed: return GameInput.Hint("[E] Yat", "[X] Yat");
                case Target.Horse: return GameInput.Hint("[E] Tahta at", "[X] Tahta at");
                case Target.Sword: return GameInput.Hint("[E] Tahta kılıç", "[X] Tahta kılıç");
                case Target.Window: return GameInput.Hint("[E] Pencereden bak", "[X] Pencereden bak");
                case Target.Door: return GameInput.Hint("[E] Odadan çık", "[X] Odadan çık");
                case Target.Bow: return GameInput.Hint("[E] Yayı al", "[X] Yayı al");
                default: return null;
            }
        }

        private Target FindLookedTarget()
        {
            if (mainCamera == null || _player == null || !_lalaSpoken) return Target.None;
            Vector3 camPos = mainCamera.transform.position;
            Vector3 camFwd = mainCamera.transform.forward;
            Vector3 pp = _player.transform.position;

            Target best = Target.None;
            float bestScore = 0f;

            if (_mode == Mode.Ch2Dawn)
            {
                // Şafak: tek hedef pencere.
                Consider(Target.Window, _env.WindowCenter, 2.6f, 0.82f);
                return best;
            }
            if (_mode == Mode.Ch2Morning)
            {
                // Sabah yatak yok; ağabey konuşunca kapı (açık) çıkış olur.
                Consider(Target.Door, _env.DoorClosedCenter, 2.2f, 0.6f);
            }
            else if (_mode == Mode.Ch2Night && !_bowTaken && _bow != null)
            {
                // Önce yorganın üstündeki yay (yatağa yatmadan görülsün).
                Consider(Target.Bow, ObjectCenter(_bow), bedInteractDistance, 0.75f);
            }
            else if (_lalaDone)
            {
                Consider(Target.Bed, _env.BedCenter, bedInteractDistance, 0.8f);
            }
            if (_env.ToyHorse != null) Consider(Target.Horse, ObjectCenter(_env.ToyHorse), interactDistance, 0.9f);
            if (_env.WoodenSword != null) Consider(Target.Sword, ObjectCenter(_env.WoodenSword), interactDistance, 0.9f);
            Consider(Target.Window, _env.WindowCenter, 2.4f, 0.86f);
            return best;

            void Consider(Target t, Vector3 point, float maxFlat, float minDot)
            {
                if (FlatDistance(pp, point) > maxFlat) return;
                Vector3 to = point - camPos;
                if (to.sqrMagnitude < 0.0001f) return;
                float dot = Vector3.Dot(camFwd, to.normalized);
                if (dot < minDot) return;
                float score = dot - minDot;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = t;
                }
            }
        }

        private static Vector3 ObjectCenter(Transform t)
        {
            Renderer r = t.GetComponent<Renderer>();
            if (r != null) return r.bounds.center;
            Renderer[] rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return t.position;
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b.center;
        }

        // ------------------------------------------------------------------
        // Küçük anlar
        // ------------------------------------------------------------------

        private IEnumerator ToyRoutine(Transform toy, float wiggleDeg, float hop, string thought)
        {
            if (toy == null) yield break;
            _toyBusy = true;
            _hud.SetPrompt(null);
            _audio.PlayAt("wood_toy", toy.position, 0.9f);
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerThought + "<i>" + thought + "</i>", 5.2f);

            Vector3 basePos = toy.position;
            Quaternion baseRot = toy.rotation;
            float dur = 1.3f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                float fall = 1f - k;
                toy.position = basePos + Vector3.up * (Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3f)) * hop * fall);
                toy.rotation = Quaternion.AngleAxis(Mathf.Sin(k * Mathf.PI * 4f) * wiggleDeg * fall, Vector3.up) * baseRot;
                yield return null;
            }
            toy.position = basePos;
            toy.rotation = baseRot;

            yield return new WaitForSeconds(0.6f);
            _toyBusy = false;
        }

        private IEnumerator ThoughtOnlyRoutine(string thought)
        {
            _toyBusy = true;
            _hud.SetPrompt(null);
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerThought + "<i>" + thought + "</i>", 4.8f);
            yield return new WaitForSeconds(1.5f);
            _toyBusy = false;
        }

        // ------------------------------------------------------------------
        // Chapter II sabahı: ağabey uyandırır, oda kapısından talimhaneye
        // ------------------------------------------------------------------

        private IEnumerator MorningRoutine()
        {
            _state = State.Intro;
            _hud.SetGameplayUiVisible(false);

            // Yatakta, yastıkta uyanırken (PrinceRoom'un uyku pozunun aynısı).
            Transform cam = mainCamera.transform;
            Vector3 lieDir = (_env.BedLook - _env.BedEye).normalized;
            Quaternion lieRot = Quaternion.LookRotation(lieDir, Vector3.up) * Quaternion.Euler(0f, 0f, -14f);
            cam.position = _env.BedEye;
            cam.rotation = lieRot;

            // Gerçek bir zaman atlaması: karanlıkta tek, sade bir başlık.
            yield return new WaitForSeconds(0.8f);
            TitleCardSkip card = new TitleCardSkip(); // sol tık kartın tamamını geçer (hızlı söner)
            _hud.ShowCard("Altı yıl sonra", "", 1.4f);
            yield return card.Wait(3.2f);
            _hud.HideCard(card.Fade(1.2f));
            yield return card.Wait(1.4f);
            if (card.Skipped) _hud.HideCard(TitleCardSkip.QuickFade);

            // Ağabey kapıdan seslenir; gözler aralanır, kapanır, açılır.
            BrotherTalk(true);
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerBrother + "“Kalk. Güneş çoktan doğdu.”", 3.0f);
            _hud.FadeTo(0.45f, 0.9f);
            yield return new WaitForSeconds(1.1f);
            _hud.FadeTo(0.8f, 0.6f);
            yield return new WaitForSeconds(0.7f);
            _hud.FadeTo(0f, 1.2f);
            yield return new WaitForSeconds(1.1f);
            BrotherTalk(false);
            _audio.Play("rustle", 0.9f);

            // Doğrul, yatağın kenarına otur, ayağa kalk ve kapıdaki ağabeye dön.
            Vector3 roomward = PrinceRoomEnvironment.Flat(_env.BedApproach - _env.BedCenter);
            Vector3 sitPos = new Vector3(_env.BedCenter.x, 0f, _env.BedCenter.z) + roomward * 0.35f + Vector3.up * 1.15f;
            Vector3 brotherHead = _brother.transform.position + Vector3.up * 1.7f;
            Quaternion sitRot = Quaternion.LookRotation((brotherHead - sitPos).normalized, Vector3.up);
            yield return MoveCamera(cam.position, cam.rotation, sitPos, sitRot, 1.6f);

            Vector3 feet = _player.transform.position;
            float yaw = YawTowards(feet, _brother.transform.position);
            Vector3 standPos = feet + Vector3.up * eyeHeight;
            Quaternion standRot = Quaternion.Euler(0f, yaw, 0f);
            yield return MoveCamera(sitPos, sitRot, standPos, standRot, 1.1f);
            _player.Initialize(mainCamera, feet, yaw);
            _lastPlayerPos = _player.transform.position;

            _hud.SetGameplayUiVisible(true);
            LockPlayer(false);
            _state = State.Free;
            ObjectiveHUD.Set("Ağabeyini dinle", "Kapıda bekliyor.");

            BrotherTalk(true);
            yield return Say(PrinceRoomHud.SpeakerBrother +
                "“Talimhanede bekliyorum. Geç kalırsan okları sen toplarsın.”", 3.8f, 4.0f);
            yield return Say(PrinceRoomHud.SpeakerBrother +
                "“Bir de şu tahta atı artık kaldır. Çocuk değilsin.”", 3.4f, 3.6f);
            BrotherTalk(false);
            _lalaSpoken = true;
            _lalaDone = true;
            ObjectiveHUD.Set("Talimhaneye git", "Odadan çık; ağabeyin bekliyor.\nİstersen önce odana bir göz at.");

            // Ağabey koridora çıkar ve gözden kaybolur (kapı açık kalır).
            yield return _brother.WalkTo(_env.LalaLeave, 1.5f);
            Vector3 away = _env.LalaLeave + PrinceRoomEnvironment.Flat(_env.LalaLeave - _env.LalaPos) * 2.5f;
            float t = 0f;
            Coroutine walk = StartCoroutine(_brother.WalkTo(away, 1.5f));
            while (t < 4f)
            {
                t += Time.deltaTime;
                Vector3 to = _brother.transform.position + Vector3.up * 1.5f - cam.position;
                if (Vector3.Dot(cam.forward, to.normalized) < 0.45f) break; // bakmıyorken kaybolsun
                yield return null;
            }
            if (walk != null) StopCoroutine(walk);
            if (_brother != null) Destroy(_brother.gameObject);
            _brother = null;
        }

        // ------------------------------------------------------------------
        // Chapter II kapanışı: şafak, ordu yola çıkıyor, pencereden son bakış
        // ------------------------------------------------------------------

        private IEnumerator DawnRoutine()
        {
            _state = State.Intro;
            _hud.SetGameplayUiVisible(false);

            Transform cam = mainCamera.transform;
            Vector3 lieDir = (_env.BedLook - _env.BedEye).normalized;
            Quaternion lieRot = Quaternion.LookRotation(lieDir, Vector3.up) * Quaternion.Euler(0f, 0f, -14f);
            cam.position = _env.BedEye;
            cam.rotation = lieRot;

            // Karanlıkta ani bir davul darbesi; irkilerek uyanılır.
            yield return new WaitForSeconds(0.6f);
            _audio.SetMehterVolume(0.22f);
            _hud.FadeTo(0.35f, 0.5f);
            yield return new WaitForSeconds(0.5f);
            _hud.FadeTo(0f, 1.0f);
            yield return new WaitForSeconds(1.4f);
            _audio.Play("rustle", 0.9f);
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerThought + "<i>Davul sesi… Şafak sökmemiş bile.</i>", 3.4f);

            // Doğrul, yatağın kenarına otur, ayağa kalk, yüzünü pencereye dön.
            Vector3 roomward = PrinceRoomEnvironment.Flat(_env.BedApproach - _env.BedCenter);
            Vector3 sitPos = new Vector3(_env.BedCenter.x, 0f, _env.BedCenter.z) + roomward * 0.35f + Vector3.up * 1.15f;
            Quaternion sitRot = Quaternion.LookRotation((_env.WindowCenter - sitPos).normalized, Vector3.up);
            yield return MoveCamera(cam.position, cam.rotation, sitPos, sitRot, 1.6f);

            Vector3 feet = _player.transform.position;
            float yaw = YawTowards(feet, _env.WindowCenter);
            Vector3 standPos = feet + Vector3.up * eyeHeight;
            Quaternion standRot = Quaternion.Euler(0f, yaw, 0f);
            yield return MoveCamera(sitPos, sitRot, standPos, standRot, 1.1f);
            _player.Initialize(mainCamera, feet, yaw);
            _lastPlayerPos = _player.transform.position;

            _hud.SetGameplayUiVisible(true);
            LockPlayer(false);
            _state = State.Free;
            _lalaSpoken = true;
            _lalaDone = true;
            ObjectiveHUD.Set("Pencereye git", "Dışarıdan davul sesi geliyor.");
        }

        private IEnumerator DawnWindowRoutine()
        {
            if (_leaving || _state != State.Free) yield break;
            _state = State.Leaving;
            _toyBusy = true;
            LockPlayer(true);
            _hud.SetPrompt(null);
            _hud.SetGameplayUiVisible(false);
            ObjectiveHUD.Hide();

            // Ordu pencerenin dışındaki yoldan geçer; kamera pencere çerçevesinin hemen arkasına, dışarıya doğru süzülür.
            Vector3 outward = _env.WindowOutward;
            Vector3 right = Vector3.Cross(Vector3.up, outward);
            List<Transform> army = BuildDawnArmy(outward, right);

            Vector3 camTo = _env.WindowCenter - outward * 0.8f;
            camTo.y = Mathf.Max(1.2f, _env.WindowCenter.y);
            Vector3 lookAt = _env.WindowCenter + outward * 8.5f;
            lookAt.y = 1.5f;
            Quaternion rotTo = Quaternion.LookRotation((lookAt - camTo).normalized, Vector3.up);
            Coroutine march = StartCoroutine(MarchDawnArmy(army, right, 0.7f));
            yield return MoveCamera(mainCamera.transform.position, mainCamera.transform.rotation, camTo, rotTo, 1.4f);
            _audio.SetMehterVolume(0.32f);

            yield return Say(PrinceRoomHud.SpeakerThought + "<i>Gidiyorlar.</i>", 2.8f, 3.4f);
            yield return Say(PrinceRoomHud.SpeakerThought + "<i>Babam önde. Ağabeyim… dönüp bakmadı.</i>", 4.4f, 5.0f);
            yield return Say(PrinceRoomHud.SpeakerThought + "<i>Bu ev artık bana emanet. Ben istemedim ki.</i>", 4.6f, 5.2f);
            if (march != null) StopCoroutine(march);

            // Yavaş kararma; davul uzaklaşıp söner.
            _hud.HideSubtitle();
            _hud.FadeTo(1f, 3.2f);
            float t = 0f;
            float v0 = _audio.MehterVolume;
            while (t < 3.4f)
            {
                t += Time.deltaTime;
                _audio.SetMehterVolume(Mathf.Lerp(v0, 0f, Mathf.Clamp01(t / 3.4f)));
                yield return null;
            }

            // Chapter I → II geçişindeki gibi: bölüm sonu kartı yok; karanlıkta tek, sade bir zaman atlaması başlığı,
            // ardından Chapter III'ün ilk sahnesi (Otağ — Savaş Masası). Hub'a dönülmez.
            yield return new WaitForSeconds(0.8f);
            TitleCardSkip card = new TitleCardSkip(); // sol tık kartın tamamını geçer (hızlı söner)
            _hud.ShowCard("Dört yıl sonra", "", 1.4f);
            yield return card.Wait(3.2f);
            _hud.HideCard(card.Fade(1.2f));
            yield return card.Wait(1.4f);
            if (card.Skipped) _hud.HideCard(TitleCardSkip.QuickFade);

            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GoToChapterThree();
        }

        // ------------------------------------------------------------------
        // Şafak: pencerenin dışından geçen ordu (baba + ağabey atlı, arkalarında sancak ve yürüyen askerler)
        // ------------------------------------------------------------------

        private List<Transform> BuildDawnArmy(Vector3 outward, Vector3 right)
        {
            Vector3 origin = _env.WindowCenter;
            float depth = 8.5f;
            // Dışarıda görüşü kapatan bir şey varsa (dış duvar vb.) ordu onun önünde geçsin.
            RaycastHit hit;
            if (Physics.Raycast(origin, outward, out hit, depth + 2f, ~0, QueryTriggerInteraction.Ignore) && hit.distance > 2.5f)
            {
                depth = Mathf.Max(3.5f, hit.distance - 1.5f);
            }
            Vector3 center = origin + outward * depth;
            center.y = _env.Spawn.y;

            GameObject rootGo = new GameObject("PR_DawnArmy");
            rootGo.transform.SetParent(transform, false);
            var hosts = new List<Transform>();

            // Zemin / yol: pencerenin dışında boş kalmasın (çarpışmasız, hafif kendi ışığı: şafakta da seçilsin).
            Material road = TrainingVisualUtils.CreateMaterial(new Color(0.46f, 0.40f, 0.31f), 0.05f, 0f, new Color(0.20f, 0.17f, 0.13f));
            Material verge = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.34f, 0.24f), 0.05f, 0f, new Color(0.08f, 0.10f, 0.07f));
            Vector3 groundCenter = origin + outward * 22f;
            groundCenter.y = _env.Spawn.y - 0.06f;
            GameObject ground = TrainingVisualUtils.CreatePart("DawnGround", PrimitiveType.Cube, rootGo.transform,
                groundCenter, Vector3.zero, new Vector3(70f, 0.1f, 70f), verge);
            ground.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);
            GameObject path = TrainingVisualUtils.CreatePart("DawnRoad", PrimitiveType.Cube, rootGo.transform,
                center + Vector3.up * -0.03f, Vector3.zero, new Vector3(70f, 0.1f, 5.5f), road);
            path.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);
            // yol, pencere duvarına paralel uzanır (yürüyüş yönü = right)
            path.transform.localScale = new Vector3(5.5f, 0.1f, 70f);
            path.transform.rotation = Quaternion.LookRotation(right, Vector3.up);

            // Baba (önde, atlı) ve ağabey (biraz geride, atlı); sağa doğru ilerliyorlar.
            AddRider(rootGo.transform, hosts, center, outward, right, -3.4f, 0f, FeltCharacterId.At3, FeltCharacterId.Baba);
            AddRider(rootGo.transform, hosts, center, outward, right, -6.0f, 0.5f, FeltCharacterId.At4, FeltCharacterId.Abi2Zirh);
            // Sancak + yürüyen askerler arkada
            AddFootSoldier(rootGo.transform, hosts, center, outward, right, -8.6f, -0.2f, FeltCharacterId.Genc, true);
            AddFootSoldier(rootGo.transform, hosts, center, outward, right, -9.9f, 0.9f, FeltCharacterId.Buyuk, false);
            AddFootSoldier(rootGo.transform, hosts, center, outward, right, -10.8f, -0.8f, FeltCharacterId.Genc, false);
            AddFootSoldier(rootGo.transform, hosts, center, outward, right, -12.0f, 0.3f, FeltCharacterId.Buyuk, false);
            return hosts;
        }

        private static Transform NewHost(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        private static void AddRider(Transform root, List<Transform> hosts, Vector3 center, Vector3 outward, Vector3 right,
            float lateral, float depthOffset, FeltCharacterId horse, FeltCharacterId rider)
        {
            Vector3 pos = center + right * lateral + outward * depthOffset;
            Transform horseHost = NewHost(root, "DawnHorse", pos);
            horseHost.rotation = Quaternion.LookRotation(right, Vector3.up);
            FeltCharacterView hv = FeltCharacters.AttachSideways(horseHost, horse, 2.05f, -outward, right, 20f);
            if (hv != null) hv.SetBrightness(1.1f);
            hosts.Add(horseHost);

            // Binici: atın sırtında (yarı boy yukarıdan), izleyiciye bakar.
            Transform riderHost = NewHost(root, "DawnRider", pos - outward * 0.12f);
            FeltCharacterView rv = FeltCharacters.Attach(riderHost, rider, 2.9f, 1.15f);
            if (rv != null) rv.SetBrightness(1.1f);
            hosts.Add(riderHost);
        }

        private static void AddFootSoldier(Transform root, List<Transform> hosts, Vector3 center, Vector3 outward, Vector3 right,
            float lateral, float depthOffset, FeltCharacterId id, bool banner)
        {
            Vector3 pos = center + right * lateral + outward * depthOffset;
            Transform host = NewHost(root, "DawnSoldier", pos);
            FeltCharacterView v = FeltCharacters.Attach(host, id, 1.8f);
            if (v != null) v.SetBrightness(1.1f);
            if (banner)
            {
                Material pole = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.20f, 0.10f), 0.2f);
                Material cloth = TrainingVisualUtils.CreateMaterial(new Color(0.70f, 0.10f, 0.10f), 0.1f, 0f, new Color(0.28f, 0.03f, 0.03f));
                TrainingVisualUtils.CreatePart("BannerPole", PrimitiveType.Cylinder, host, right * 0.45f + Vector3.up * 1.6f,
                    Vector3.zero, new Vector3(0.05f, 1.6f, 0.05f), pole);
                GameObject flag = TrainingVisualUtils.CreatePart("BannerCloth", PrimitiveType.Cube, host,
                    right * 0.45f - right * 0.0f + Vector3.up * 2.65f - outward * 0.0f, Vector3.zero, new Vector3(0.9f, 0.7f, 0.03f), cloth);
                flag.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);
                flag.transform.position = host.position + right * 0.9f + Vector3.up * 2.65f;
            }
            hosts.Add(host);
        }

        private IEnumerator MarchDawnArmy(List<Transform> army, Vector3 right, float speed)
        {
            while (true)
            {
                Vector3 step = right * (speed * Time.deltaTime);
                for (int i = 0; i < army.Count; i++)
                {
                    if (army[i] != null) army[i].position += step;
                }
                yield return null;
            }
        }

        // Chapter III'ün şu an var olan ilk sahnesi: Otağ — Savaş Masası (WarCouncil; anahtar beklemez).
        private const string ChapterThreeDefResource = "MiniGames/WarCouncil_Def";
        private const string ChapterThreeSceneFallback = "WarCouncil_Scene";
        private const string ChapterThreeIdFallback = "war_council";

        private static void GoToChapterThree()
        {
            string scene = ChapterThreeSceneFallback;
            string id = ChapterThreeIdFallback;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(ChapterThreeDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                if (!string.IsNullOrEmpty(def.miniGameId)) id = def.miniGameId;
            }
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[PrinceRoom] Chapter III sahnesi Build Settings'te yok: " + scene
                    + " — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
        }

        private IEnumerator LeaveRoomRoutine()
        {
            if (_leaving || _state != State.Free) yield break;
            _state = State.Leaving;
            LockPlayer(true);
            _hud.SetGameplayUiVisible(false);
            _hud.HideSubtitle();
            ObjectiveHUD.Set("Talimhaneye gidiyorsun", "");

            // Kapıya doğru birkaç adım, ekran kısa sürede kararır.
            Transform cam = mainCamera.transform;
            Vector3 from = cam.position;
            Quaternion fromRot = cam.rotation;
            Vector3 doorway = _env.DoorClosedCenter;
            doorway.y = from.y;
            Vector3 to = Vector3.Lerp(from, doorway, 0.75f);
            Vector3 dir = doorway - from;
            dir.y = 0f;
            Quaternion toRot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : fromRot;
            _hud.FadeTo(1f, 1.0f);
            yield return MoveCamera(from, fromRot, to, toRot, 1.1f);
            yield return new WaitForSeconds(0.25f);

            ObjectiveHUD.Hide();
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Harem koridoru, sabah rotası: oda kapısı → avlu → bahçe kapısı → saray bahçesi → abinin kapısı → Okçuluk (talimhane).
            string scene;
            string id;
            HaremWalkRoute.ResolveFromDefinition(HaremWalkRoute.TrainingFallbackId, HaremWalkRoute.TrainingFallbackScene,
                out scene, out id);
            HaremWalkRoute.Go(HaremWalkRoute.Route.ToTraining, scene, id);
        }

        // ------------------------------------------------------------------
        // Chapter II gecesi: ağabeyin eski yayı (yorganın üstünde)
        // ------------------------------------------------------------------

        private void BuildBrotherBow()
        {
            // Yorganın üst yüzünü bul (yoksa yatak merkezinin biraz üstü).
            Vector3 top = _env.BedCenter + Vector3.up * 0.15f;
            RaycastHit hit;
            if (Physics.Raycast(_env.BedCenter + Vector3.up * 1.2f, Vector3.down, out hit, 2f, ~0, QueryTriggerInteraction.Ignore))
            {
                top = hit.point + Vector3.up * 0.03f;
            }

            Material wood = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.20f, 0.10f), 0.35f);
            Material grip = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.12f, 0.10f), 0.15f);
            Material cord = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.84f, 0.74f), 0.05f);

            GameObject root = new GameObject("PR_BrotherBow");
            root.transform.SetParent(transform, false);
            root.transform.position = top;
            // Yorganın üstüne yatırılmış: boyu yatağın uzun kenarı boyunca, kolları duvara, kirişi odaya dönük.
            Vector3 roomward = PrinceRoomEnvironment.Flat(_env.BedApproach - _env.BedCenter);
            root.transform.rotation = Quaternion.LookRotation(-roomward, Vector3.up) * Quaternion.Euler(0f, 0f, 90f);

            // Çift kıvrımlı (Türk yayı) gövde: ortada kabza, iki kol geriye kıvrılır.
            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cube, root.transform, Vector3.zero, Vector3.zero, new Vector3(0.05f, 0.14f, 0.045f), grip);
            for (int s = -1; s <= 1; s += 2)
            {
                TrainingVisualUtils.CreatePart("LimbIn", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, s * 0.2f, -0.03f), new Vector3(s * -18f, 0f, 0f), new Vector3(0.035f, 0.28f, 0.03f), wood);
                TrainingVisualUtils.CreatePart("LimbOut", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, s * 0.44f, -0.05f), new Vector3(s * 12f, 0f, 0f), new Vector3(0.03f, 0.24f, 0.025f), wood);
                TrainingVisualUtils.CreatePart("Tip", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, s * 0.58f, -0.01f), new Vector3(s * 40f, 0f, 0f), new Vector3(0.025f, 0.08f, 0.022f), wood);
            }
            TrainingVisualUtils.CreatePart("String", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0f, -0.03f), Vector3.zero, new Vector3(0.006f, 0.6f, 0.006f), cord);

            foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            _bow = root.transform;
            _env.FeltifyLate(_bow);   // keçe yay
        }

        private IEnumerator BowRoutine()
        {
            if (_bow == null) yield break;
            _toyBusy = true;
            _bowTaken = true;
            _hud.SetPrompt(null);
            _audio.PlayAt("wood_toy", _bow.position, 0.6f);
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerThought +
                "<i>Ağabeyimin eski yayı. Yatağıma bırakmış. Ne bir not var, ne bir söz.</i>", 5.2f);

            // Yay kalkar (eline alırsın) ve gözden çıkar.
            Vector3 p0 = _bow.position;
            Quaternion r0 = _bow.rotation;
            Vector3 p1 = mainCamera.transform.position + mainCamera.transform.forward * 0.55f - Vector3.up * 0.25f;
            Quaternion r1 = Quaternion.LookRotation(mainCamera.transform.forward, Vector3.up);
            float t = 0f;
            while (t < 0.8f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.8f));
                _bow.position = Vector3.Lerp(p0, p1, k);
                _bow.rotation = Quaternion.Slerp(r0, r1, k);
                yield return null;
            }
            yield return new WaitForSeconds(1.6f); // yay elde tutulur (satır beklemesi değil)
            Destroy(_bow.gameObject);
            _bow = null;

            // İlk iç ses satırının kalan süresi: tıkla söndürülürse hemen ikinci satıra geçilir.
            yield return WaitWhileSubtitle(3.0f);
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerThought +
                "<i>Talimde ıskaladığım her oku saydı. Yine de bunu bana bıraktı.</i>", 4.4f);
            yield return new WaitForSeconds(1.5f);
            _toyBusy = false;
            if (_lalaDone)
            {
                ObjectiveHUD.Set("Uyku vakti — yatağına yat", "Yorgana bak ve E / X'e bas.");
            }
        }

        /// <summary>Lala konuşur / susar (yer tutucu figür + keçe rig birlikte).</summary>
        private void LalaTalk(bool talking)
        {
            if (_lala != null) _lala.SetTalking(talking);
            if (_lalaFelt != null) _lalaFelt.SetTalking(talking);
        }

        /// <summary>Ağabey konuşur / susar (yer tutucu figür + keçe rig birlikte).</summary>
        private void BrotherTalk(bool talking)
        {
            if (_brother != null) _brother.SetTalking(talking);
            if (_brotherFelt != null) _brotherFelt.SetTalking(talking);
        }

        private static float YawTowards(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f;
        }

        // ------------------------------------------------------------------
        // Yatma ve rüyaya geçiş
        // ------------------------------------------------------------------

        private IEnumerator LieDownRoutine()
        {
            _state = State.LyingDown;
            LockPlayer(true);
            _hud.SetGameplayUiVisible(false);
            _hud.HideSubtitle();
            ObjectiveHUD.Set("İyi uykular", "");
            _audio.Play("rustle", 0.9f);

            Transform cam = mainCamera.transform;
            Vector3 startPos = cam.position;
            Quaternion startRot = cam.rotation;

            // 1) Yatağın kenarına otur: yorganın üstüne, odaya dönük, aşağı bakarak.
            Vector3 roomward = PrinceRoomEnvironment.Flat(_env.BedApproach - _env.BedCenter);
            Vector3 sitPos = new Vector3(_env.BedCenter.x, 0f, _env.BedCenter.z) + roomward * 0.35f + Vector3.up * 1.05f;
            Quaternion sitRot = Quaternion.LookRotation((_env.BedEye - sitPos).normalized + Vector3.down * 0.3f, Vector3.up);
            yield return MoveCamera(startPos, startRot, sitPos, sitRot, 1.3f);

            // 2) Yastığa uzan: başı yastıkta, gözü nişin penceresine (ay ışığına) dönük, hafif yan.
            Vector3 lieDir = (_env.BedLook - _env.BedEye).normalized;
            Quaternion lieRot = Quaternion.LookRotation(lieDir, Vector3.up) * Quaternion.Euler(0f, 0f, -14f);
            yield return MoveCamera(sitPos, sitRot, _env.BedEye, lieRot, 1.9f);

            // Nefes: kamera çok hafif iner kalkar
            Coroutine breathe = StartCoroutine(BreatheRoutine(_env.BedEye, lieRot));

            _env.DimLamps(0.16f, 5.5f);
            StartCoroutine(FadeAmbience(5.5f));
            yield return new WaitForSeconds(1.2f);

            if (_mode == Mode.Ch2Night)
            {
                // Chapter I'deki iç sesin tekrarı (motif), ardından kardeş katli korkusu.
                yield return Say(PrinceRoomHud.SpeakerThought +
                    "<i>Lala “senden iyi bey olur” dedi. Neden sevinemedim ki?</i>", 5f, 5.3f);
                yield return Say(PrinceRoomHud.SpeakerThought +
                    "<i>Bir gün babamın yerine ağabeyim geçecek. Geçince… bize ne yapacak?</i>", 4.6f, 4.9f);
                _audio.Play("breath", 0.6f);
                yield return Say(PrinceRoomHud.SpeakerThought +
                    "<i>Koridordaki çocuk: “Abin seni öldürecek.” Saçma. …Değil mi?</i>", 4.6f, 4.8f);
            }
            else
            {
                yield return Say(PrinceRoomHud.SpeakerThought +
                    "<i>Lala “Aferin şehzadem” dedi. Kardeşim ağlıyordu ama… Neden sevinemedim ki?</i>", 5f, 5.3f);
                _audio.Play("breath", 0.6f);
                yield return Say(PrinceRoomHud.SpeakerThought +
                    "<i>Ahırdaki o at… sabaha kadar dayanır mı acaba?</i>", 4f, 4.2f);
            }
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerThought + "<i>Gözlerim… kapanıyor…</i>", 3f);

            // Göz kapakları ağırlaşır: yarı kapan, aralan, kapan.
            _hud.FadeTo(0.6f, 1.3f);
            yield return new WaitForSeconds(1.5f);
            _hud.FadeTo(0.2f, 0.7f);
            yield return new WaitForSeconds(0.9f);
            _hud.FadeTo(0.82f, 1.5f);
            yield return new WaitForSeconds(1.7f);
            _hud.FadeTo(0.45f, 0.8f);
            yield return new WaitForSeconds(1.0f);
            _hud.HideSubtitle();
            _hud.FadeTo(1f, 2.4f);
            yield return new WaitForSeconds(2.8f);

            if (breathe != null) StopCoroutine(breathe);
            _audio.SetCricketsVolume(0f);

            ObjectiveHUD.Hide();
            // Ara yazı yok: gözler kapandıktan sonra kısa bir sessiz karanlık, ardından doğrudan kâbus.
            yield return new WaitForSeconds(1.2f);

            PlayerPrefs.SetInt(PrefsKey, 1);
            PlayerPrefs.Save();
            _state = State.Leaving;
            _leaving = true;
            if (_mode == Mode.Ch2Night)
            {
                GoToNightmare(PalaceNightmareDefResource, PalaceNightmareSceneFallback, PalaceNightmareIdFallback);
            }
            else
            {
                GoToNightmare(NightmareDefResource, NightmareSceneFallback, NightmareIdFallback);
            }
        }

        // Uyuyunca rüya alemine değil, doğrudan kâbusa geçilir:
        // Chapter I → Kabus 1 (Ahırdaki Karabasan), Chapter II gecesi → Kabus 2 (Kardeşleri Topla).
        private const string NightmareDefResource = "MiniGames/NightmareStable_Def";
        private const string NightmareSceneFallback = "NightmareStable_Scene";
        private const string NightmareIdFallback = "nightmare_stable";
        private const string PalaceNightmareDefResource = "MiniGames/NightmarePalace_Def";
        private const string PalaceNightmareSceneFallback = "NightmarePalace_Scene";
        private const string PalaceNightmareIdFallback = "nightmare_palace";

        private static void GoToNightmare(string defResource, string sceneFallback, string idFallback)
        {
            string scene = sceneFallback;
            string id = idFallback;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(defResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                id = def.miniGameId;
            }

            // Hikâye hiçbir durumda hub'a (Rüya Alemi dahil) düşmez: sahne Build Settings'te yoksa yalnızca uyarılır.
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[PrinceRoom] Kâbus sahnesi Build Settings'te yok: " + scene
                    + " — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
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

        private IEnumerator BreatheRoutine(Vector3 basePos, Quaternion baseRot)
        {
            Transform cam = mainCamera.transform;
            float t = 0f;
            while (true)
            {
                t += Time.deltaTime;
                // nefes yavaşladıkça (uyku) periyot uzar
                float period = Mathf.Lerp(3.4f, 5.2f, Mathf.Clamp01(t / 14f));
                float s = Mathf.Sin(t * 2f * Mathf.PI / period);
                cam.position = basePos + Vector3.up * (s * 0.012f);
                cam.rotation = baseRot * Quaternion.Euler(s * 0.6f, 0f, 0f);
                yield return null;
            }
        }

        private IEnumerator FadeAmbience(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(t / seconds);
                _audio.SetCrackleLevel(0.25f + 0.75f * k);
                _audio.SetCricketsVolume(0.18f + 0.14f * k);
                yield return null;
            }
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
                // Zıplarken de alçak eşyalar (yatak, sandık) geçilmesin: yoklama hep zemin hizasından.
                Vector3 origin = new Vector3(pos.x, _env.Spawn.y + PlayerProbeHeight, pos.z);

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

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------

        /// <summary>
        /// Akışın beklediği bir altyazı satırı: <paramref name="showSeconds"/> ekranda kalır, akış
        /// <paramref name="waitSeconds"/> bekler; sol tık (DialogueInput) beklemeyi bitirir ve satırı söndürür
        /// (sıradaki satır gelirse onun yerini alır).
        /// </summary>
        private IEnumerator Say(string text, float showSeconds, float waitSeconds)
        {
            _hud.ShowSubtitle(text, showSeconds, false);
            yield return LineWait(waitSeconds);
        }

        /// <summary>Ekrandaki (Say ile açılmış) satırın bekleyişi; tıkla geçilirse altyazı söner.</summary>
        private IEnumerator LineWait(float seconds)
        {
            DialogueInput.MarkLineActive();
            yield return null;
            float t = 0f;
            while (t < seconds)
            {
                if (DialogueInput.TryConsumeAdvance())
                {
                    _hud.HideSubtitle();
                    yield break;
                }
                t += Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>Kendi zamanlayıcısıyla duran (tıkla sönebilen) altyazı açıkken en fazla <paramref name="maxSeconds"/> bekler.</summary>
        private IEnumerator WaitWhileSubtitle(float maxSeconds)
        {
            float t = 0f;
            while (t < maxSeconds && _hud.SubtitleVisible)
            {
                t += Time.deltaTime;
                yield return null;
            }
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
            MiniGameSession.ReturnToHub();
        }
    }
}
