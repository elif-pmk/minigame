using System.Collections;
using System.Collections.Generic;
using Game.Core;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.WarCouncil
{
    /// <summary>
    /// 0) Ordugâh girişi (WarCouncilCamp.cs; 2026-12-05 kullanıcı kararı: Chapter III seferde başlar): "Dört yıl sonra"dan sonra
    ///    akşamüstü ordugâhta açılır; oyuncu otağa yürür, yolda askerlerden ağabeyin ölümünü öğrenir (iki konuşma yolda kaçınılmaz,
    ///    gerisi isteğe bağlı [E] Konuş, en fazla iki soru), kapıda Lala karşılar, [E] Otağa gir → içeri yürür → meclis.
    ///    Sonda şafak: otağdan çıkılır, fısıltı, [E] Atına bin → kararma → Battlefield.
    /// Otağ — Savaş Masası (Chapter III). Sınır ırmağının kıyısındaki ordugâh, savaştan önceki gece. Veliaht şehzade (oyuncu)
    /// babasının komutanlarıyla (Alp Ağa, Turgut, Lala; bir de keşif eri) boyalı vadi haritasının başında. 2026-12-05 kullanıcı
    /// kararı ("Baba savaşta ölsün."): yaşlı bey seferi kendisi yönetir; masanın başında makamda oturur, az konuşur ve kararı
    /// oğluna bırakır ("Sen söyle."); mühürde "Ben de atlanacağım" der, şafakta atının üstünde önden gider (WarCouncilFather.cs).
    /// Masa başı bir çıkarım oyunu:
    ///  1) Masadaki keşif raporlarını oku (bak + E). İstersen bir bölgeye bakıp E ile keşif eri gönder (3 er); er bir süre sonra
    ///     yeni bir kâğıtla döner. Raporlar kısmen çelişkilidir; erlerin kimi güvenilir, kimi abartır (komutanlar söyler).
    ///  2) Tahta taşları (sipahi, okçu, azap, akıncı) E ile al, bölgeye bakıp E ile koy; kırmızı sancakla hücum yerini, kara
    ///     sancakla düşmanın ana gücünü sandığın yeri işaretle. Komutanlar çatışır; hiçbir seçenek doğru diye işaretlenmez.
    ///  3) Mühre bas: plan PlayerPrefs'e yazılır (ch3_war_*). Kısa söz, otağdan çık (E), şafak → Battlefield.
    /// Düşmanın gerçek yeri açılışta ağırlıklı seçilir (WarIntel); raporu iyi okuyan çoğunlukla bilir, kimse emin olamaz.
    /// Başarısızlık / skor / tekrar menüsü yok; takılınca Lala ipucu verir, hedef hafifçe nabız atar. Ağabeyin zehirlenmesi
    /// yalnızca kulak misafiri olunan yarım sözlerde geçer, hiçbir zaman görev olmaz (WarCouncilTalk.cs). Tab / View: hub.
    /// Her şey çalışma zamanında kurulur; sahnede yalnızca kamera ve bu bileşen vardır.
    /// </summary>
    public partial class WarCouncilManager : MonoBehaviour
    {
        // Savaş sahnesinin okuduğu anahtarlar
        public const string KeyAttack = "ch3_war_attack";
        public const string KeyEnemyGuess = "ch3_war_enemy_guess";
        public const string KeyEnemyActual = "ch3_war_enemy_actual";
        public const string KeyArchers = "ch3_war_archers";
        public const string KeySipahi = "ch3_war_sipahi";
        public const string KeyAzap = "ch3_war_azap";
        public const string KeyAkinci = "ch3_war_akinci";
        public const string KeyScoutsUsed = "ch3_war_scouts_used";
        public const string KeyDone = "ch3_war_council_done";

        public const string NextDefResource = "MiniGames/Battlefield_Def";
        public const string NextFallbackScene = "Battlefield_Scene";
        public const string NextFallbackId = "battlefield";

        private enum Phase
        {
            Camp,   // ordugâh girişi (akşamüstü, dışarıda)
            Intro,
            Council,
            Sealed,
            Leave,
            Outro,
            Dawn    // şafak: otağdan çık, atına bin
        }

        [Header("Oyuncu (genç bey)")]
        public float eyeHeight = 1.66f;
        public float walkSpeed = 2.4f;
        public float sprintSpeed = 3.6f;
        public float interactRange = 3.0f;
        public float hintDelay = 25f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        private WarCouncilEnvironment _env;
        private WarCouncilHud _hud;
        private WarCouncilAudio _audio;
        private WarIntel _intel;

        private FirstPersonController _player;
        private Vector3 _lastPlayerPos;
        private const float PlayerRadius = 0.28f;
        private const float PlayerProbeHeight = 0.5f;

        private WarFigure _alp, _turgut, _lala, _scout, _servant;
        private WarFigure _whisperA, _whisperB;
        private readonly List<WarFigure> _campSoldiers = new List<WarFigure>();

        private Phase _phase = Phase.Camp;
        private bool _leaving;
        private bool _locked;
        private bool _placementOpen;
        private float _sceneTime;

        // Notlar
        private readonly List<IntelNote> _notes = new List<IntelNote>();
        private int _reading = -1;
        private int _initialRead;

        // Keşif
        private class PendingScout
        {
            public ScoutId Scout;
            public string Region;
            public float ReadyAt;
        }
        private readonly List<PendingScout> _pending = new List<PendingScout>();
        private bool _messengerBusy;
        private int _scoutsSent;

        // Taşlar
        private WarPiece _held;
        private string _heldFrom;
        private Vector3[] _pieceTargets;
        private bool _sealWarned;

        // İpucu / nabız
        private float _lastProgress;
        private Transform _pulse;
        private Vector3 _pulseBaseScale;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            SetupCamera();
            _env = gameObject.AddComponent<WarCouncilEnvironment>();
            _env.Build(mainCamera);
            _env.GoDusk();
            _intel = new WarIntel();

            SetupPlayer();

            _audio = new WarCouncilAudio();
            _audio.Build(transform, new Vector3(0f, 2.05f, -0.55f));

            _hud = new WarCouncilHud();
            _hud.Build();
            _hud.SetFadeImmediate(1f);

            CreateFigures();
            CreateFather();

            _pieceTargets = new Vector3[_env.Pieces.Count];
            for (int i = 0; i < _env.Pieces.Count; i++) _pieceTargets[i] = _env.Pieces[i].T.position;

            foreach (IntelNote n in _intel.InitialNotes()) PlaceNote(n);

            _lastProgress = 0f;
            CreateCampFigures();
            StartCoroutine(CampIntroRoutine());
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
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.farClipPlane = 120f;
            mainCamera.fieldOfView = 66f;
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("WC_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = FirstPersonController.StoryJumpVelocity;
            _player.headBobAmount = 0.03f;
            _player.headSwayAmount = 0.03f;
            _player.Initialize(mainCamera, _env.CampSpawn, _env.CampSpawnYaw);
            _lastPlayerPos = _player.transform.position;
            LockPlayer(true);
        }

        private void CreateFigures()
        {
            Transform root = new GameObject("WC_Figures").transform;
            root.SetParent(transform, false);
            Vector3 map = _env.MapCenter;

            _alp = WarFigure.Create("AlpAga", WarFigureStyle.AlpAga, _env.AlpPos, root);
            // Açılışta Turgut, Alp Ağa'nın yanında; başlarını yaklaştırmış alçak sesle konuşuyorlar (bkz. WarCouncilTalk:
            // kulak misafiri). Sonra masanın doğusundaki yerine geçer.
            _turgut = WarFigure.Create("Turgut", WarFigureStyle.Turgut, TurgutHuddlePos, root);
            _alp.FacePoint(TurgutHuddlePos, true);
            _turgut.FacePoint(_env.AlpPos, true);
            _alp.AddBlocker();
            _turgut.AddBlocker();
            AttachFelt(_alp, FeltCharacterId.Buyuk);      // yaşlı sipahi komutanı
            AttachFelt(_turgut, FeltCharacterId.Genc);    // genç akıncı beyi

            // Lala ordugâh girişinde otağın kapısında bekler; beyle birlikte içeri girip yerine (LalaPos) geçer.
            _lala = WarFigure.Create("Lala", WarFigureStyle.Lala, _env.LalaDoorPos, root);
            _lala.FacePoint(_env.LalaDoorPos + Vector3.forward * 5f, true);
            _lala.AddBlocker();
            AttachFelt(_lala, FeltCharacterId.Lala);      // ayakta → tam boy LalaAyakta

            _scout = WarFigure.Create("KesifEri", WarFigureStyle.Scout, _env.ScoutIdle, root);
            _scout.FacePoint(map, true);
            _scout.AddBlocker(0.25f);
            AttachFelt(_scout, FeltCharacterId.Genc);

            _servant = WarFigure.Create("Sakaci", WarFigureStyle.Servant, _env.DoorOutside + Vector3.forward * 3f, root);
            AttachFelt(_servant, FeltCharacterId.Buyuk);  // ibrik görünür kalır
            _servant.SetVisible(false);

            // Dışarıda (yalnızca şafakta görünür): fısıldaşan iki nefer + ateş başındakiler
            _whisperA = WarFigure.Create("Nefer_A", WarFigureStyle.Soldier, new Vector3(1.9f, 0f, 7.5f), root, 0);
            _whisperB = WarFigure.Create("Nefer_B", WarFigureStyle.Soldier, new Vector3(2.6f, 0f, 8.0f), root, 1);
            AttachFelt(_whisperA, FeltCharacterId.Genc);
            AttachFelt(_whisperB, FeltCharacterId.Genc);
            _whisperA.FacePoint(_whisperB.transform.position, true);
            _whisperB.FacePoint(_whisperA.transform.position, true);
            Vector3[] fireSpots = { new Vector3(-4.0f, 0f, 10.4f), new Vector3(-5.2f, 0f, 9.0f), new Vector3(5.6f, 0f, 12.8f), new Vector3(-1.5f, 0f, 17.8f) };
            Vector3[] fires = { new Vector3(-4.5f, 0f, 9.5f), new Vector3(-4.5f, 0f, 9.5f), new Vector3(5f, 0f, 12f), new Vector3(-2f, 0f, 17f) };
            for (int i = 0; i < fireSpots.Length; i++)
            {
                WarFigure s = WarFigure.Create("Nefer_Ates_" + i, WarFigureStyle.Soldier, fireSpots[i], root, i + 2);
                s.FacePoint(fires[i], true);
                AttachFelt(s, FeltCharacterId.Genc);
                s.SetVisible(false); // akşamüstü ateş başlarında ordugâh girişinin kişileri durur; bunlar şafakta görünür
                _campSoldiers.Add(s);
            }
            _whisperA.AddBlocker();
            _whisperB.AddBlocker();
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------

        private IEnumerator IntroRoutine()
        {
            _phase = Phase.Intro;
            _sceneTime = 0f; // meclisin zamanlayıcıları (fısıltı, yerleştirme) ordugâh girişinden sonra başlar
            _hud.SetGameplayUiVisible(false);
            _hud.FadeTo(0f, 1.6f);
            yield return MissionBriefing.ShowAndWait(
                "OTAĞ — SAVAŞ MASASI",
                "Sınır ırmağının kıyısındaki ordugâh, savaştan önceki gece. Karaca Bey ırmağı geçti. Baban masanın başında, komutanları çevresinde; kararı sana bıraktı.",
                new[]
                {
                    "Masadaki keşif raporlarını oku: kâğıda bak, E / X.",
                    "İstersen haritada bir bölgeye bakıp E ile keşif eri gönder. Üç er var; dönmeleri biraz sürer.",
                    "Tahta taşları E ile al, haritada bir bölgeye bakıp E ile koy.",
                    "Kırmızı sancakla hücum yerini, kara sancakla Karaca'nın asıl gücünü sandığın yeri işaretle.",
                    "Hazırsan masadaki mühre bas. Sonra otağdan çık."
                },
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  E / X: Al, koy, oku  •  H / Menu: Kart  •  Tab / View: Çıkış");

            ObjectiveHUD.Set("Raporları oku", "Haritadaki kâğıtlara bak, E / X ile oku (0/3).");
            yield return new WaitForSeconds(1.2f);
            _hud.SetGameplayUiVisible(true);
            LockPlayer(false);
            _phase = Phase.Council;
            _lastProgress = Time.time;
            StartCoroutine(OpeningTalk());
        }

        private void OpenPlacement()
        {
            if (_placementOpen) return;
            _placementOpen = true;
            _placementOpenedAt = Time.time;
            Enqueue(WarCouncilHud.SpeakerAlp, _alp, "Üç keşif eri hazır, şehzadem. Haritada bir yere bakıp gönderin; dönmeleri biraz sürer.");
            UpdateObjective();
        }

        private void UpdateObjective()
        {
            if (_phase != Phase.Council) return;
            if (!_placementOpen)
            {
                ObjectiveHUD.Set("Raporları oku", "Haritadaki kâğıtlara bak, E / X ile oku (" + _initialRead + "/3).");
                return;
            }
            WarPiece hucum = PieceByKey("hucum");
            WarPiece dusman = PieceByKey("dusman");
            string scouts = "Keşif eri: " + _intel.ScoutsLeft + " kaldı" + (_pending.Count > 0 ? " (" + _pending.Count + " er yolda)" : "");
            if (!SealReady())
            {
                string h = hucum.Region == WarRegions.Yedek ? "—" : WarRegions.DisplayName(hucum.Region);
                string d = dusman.Region == WarRegions.Yedek ? "—" : WarRegions.DisplayName(dusman.Region);
                ObjectiveHUD.Set("Planı kur", "Taşları al ve haritaya koy. Hücum: " + h + "  •  Düşman: " + d + "\n" + scouts);
            }
            else
            {
                ObjectiveHUD.Set("Planı mühürle", "Hazırsan masadaki mühre bas. Taşları hâlâ oynatabilirsin.\n" + scouts);
            }
        }

        private bool SealReady()
        {
            WarPiece hucum = PieceByKey("hucum");
            WarPiece dusman = PieceByKey("dusman");
            return WarRegions.IsBattle(hucum.Region) && dusman.Region != WarRegions.Yedek;
        }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            _sceneTime += dt;
            if (_hud != null) _hud.Tick(dt);
            if (_audio != null) _audio.Tick(dt);
            if (_leaving) return;

            if (GameInput.ExitPressed && !MissionBriefing.IsOpen)
            {
                LeaveToHub();
                return;
            }

            ProcessQueue();
            UpdateFelt();
            UpdateFather();
            UpdateGaze();
            UpdatePulse();
            UpdateObjectiveMarker();

            if (_reading >= 0)
            {
                _hud.SetPrompt(null);
                if ((GameInput.InteractPressed || GameInput.ConfirmPressed || DialogueInput.TryConsumeAdvance())
                    && !MissionBriefing.BlocksInput) CloseNote(); // sol tık da notu kapatır
                return;
            }

            switch (_phase)
            {
                case Phase.Camp:
                    UpdateCamp();
                    break;
                case Phase.Dawn:
                    UpdateDawn();
                    break;
                case Phase.Council:
                    UpdateCouncil();
                    UpdateScouts();
                    UpdateAsides();
                    UpdateHint();
                    break;
                case Phase.Leave:
                    UpdateLeave();
                    UpdateHint();
                    break;
                default:
                    _hud.SetPrompt(null);
                    break;
            }
        }

        private void UpdateCouncil()
        {
            if (!_placementOpen && (_initialRead >= 3 || _sceneTime > 75f)) OpenPlacement();
            if (_locked)
            {
                _hud.SetPrompt(null);
                return;
            }

            if (_held != null)
            {
                UpdateHolding();
                return;
            }

            _env.HighlightRegion(null, true);
            WarInteractable target = FindTarget();
            string prompt = null;
            if (target != null)
            {
                switch (target.Kind)
                {
                    case WarInteractKind.Note:
                    {
                        IntelNote n = _notes[target.Index];
                        prompt = Hint("Raporu oku — " + n.Author + (n.Read ? " (okundu)" : ""));
                        if (Pressed()) OpenNote(target.Index);
                        break;
                    }
                    case WarInteractKind.Piece:
                    {
                        WarPiece p = _env.Pieces[target.Index];
                        prompt = Hint("Al: " + p.Name + (p.Region != WarRegions.Yedek ? " (" + WarRegions.DisplayName(p.Region) + ")" : ""));
                        if (Pressed()) PickUp(p);
                        break;
                    }
                    case WarInteractKind.Region:
                    {
                        string id = target.Id;
                        _env.HighlightRegion(id, true);
                        if (!WarRegions.Scoutable(id))
                        {
                            prompt = WarRegions.DisplayName(id);
                        }
                        else if (IsPendingRegion(id))
                        {
                            prompt = WarRegions.DisplayName(id) + " — er yolda";
                        }
                        else if (_intel.ScoutsLeft > 0)
                        {
                            prompt = Hint("Keşif eri gönder: " + WarRegions.DisplayName(id) + " (" + _intel.ScoutsLeft + " er kaldı)");
                            if (Pressed()) SendScout(id);
                        }
                        else
                        {
                            prompt = WarRegions.DisplayName(id) + " — keşif eri kalmadı";
                        }
                        break;
                    }
                    case WarInteractKind.Seal:
                        if (!SealReady())
                        {
                            prompt = "Mühür — önce hücum ve düşman sancaklarını koy";
                        }
                        else
                        {
                            prompt = Hint("Planı mühürle");
                            if (Pressed()) TrySeal();
                        }
                        break;
                    case WarInteractKind.Cup:
                        prompt = Hint("Su iç");
                        if (Pressed()) StartCoroutine(DrinkRoutine());
                        break;
                }
            }
            _hud.SetPrompt(prompt);
        }

        private void UpdateHolding()
        {
            string region = RegionUnderAim(out Vector3 aim, out bool onTable);
            bool valid = region != null && Accepts(_held, region);
            _env.HighlightRegion(region, valid);
            string prompt;
            if (region == null) prompt = _held.Name + " — haritada bir yere bak  •  " + Hint("Geri koy");
            else if (!valid) prompt = WarRegions.DisplayName(region) + ": " + _held.Name + " buraya konmaz";
            else prompt = Hint("Koy: " + _held.Name + " → " + WarRegions.DisplayName(region));
            _hud.SetPrompt(prompt);

            if (Pressed())
            {
                if (region == null) Place(_held, _heldFrom);
                else if (valid) Place(_held, region);
            }
        }

        private static bool Accepts(WarPiece p, string region)
        {
            if (region == WarRegions.Yedek) return true;
            if (!p.IsMarker) return WarRegions.IsBattle(region);
            if (p.Key == "hucum") return WarRegions.IsBattle(region);
            return WarRegions.IsBattle(region) || region == WarRegions.Kamp;
        }

        private void UpdateLeave()
        {
            WarInteractable target = _locked ? null : FindTarget();
            if (target != null && target.Kind == WarInteractKind.Flap)
            {
                _hud.SetPrompt(Hint("Otağdan çık"));
                if (Pressed()) StartCoroutine(OutroRoutine());
            }
            else
            {
                _hud.SetPrompt(null);
            }
        }

        private void LateUpdate()
        {
            if (!_locked && (_phase == Phase.Council || _phase == Phase.Leave || _phase == Phase.Camp || _phase == Phase.Dawn)) ResolvePlayerCollision();

            float k = 1f - Mathf.Exp(-12f * Time.deltaTime);
            for (int i = 0; i < _env.Pieces.Count; i++)
            {
                WarPiece p = _env.Pieces[i];
                if (p == _held) continue;
                p.T.position = Vector3.Lerp(p.T.position, _pieceTargets[i], k);
            }
            if (_held != null && mainCamera != null)
            {
                RegionUnderAim(out Vector3 aim, out bool onTable);
                Vector3 target = onTable ? aim + Vector3.up * 0.06f
                    : mainCamera.transform.position + mainCamera.transform.forward * 0.55f - mainCamera.transform.up * 0.12f;
                _held.T.position = Vector3.Lerp(_held.T.position, target, 1f - Mathf.Exp(-18f * Time.deltaTime));
            }
        }

        // ------------------------------------------------------------------
        // Bakış / hedef
        // ------------------------------------------------------------------

        private WarInteractable FindTarget()
        {
            if (mainCamera == null) return null;
            Ray ray = new Ray(mainCamera.transform.position, mainCamera.transform.forward);
            RaycastHit[] hits = Physics.RaycastAll(ray, interactRange, ~0, QueryTriggerInteraction.Collide);
            float solid = interactRange;
            for (int i = 0; i < hits.Length; i++)
            {
                if (!hits[i].collider.isTrigger && hits[i].distance < solid) solid = hits[i].distance;
            }
            WarInteractable best = null, bestRegion = null;
            float bestD = float.MaxValue, bestRegionD = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                if (!hits[i].collider.isTrigger || hits[i].distance > solid + 0.02f) continue;
                WarInteractable wi = hits[i].collider.GetComponent<WarInteractable>();
                if (wi == null || !wi.isActiveAndEnabled) continue;
                if (wi.Kind == WarInteractKind.Region)
                {
                    if (hits[i].distance < bestRegionD) { bestRegionD = hits[i].distance; bestRegion = wi; }
                }
                else if (hits[i].distance < bestD)
                {
                    bestD = hits[i].distance;
                    best = wi;
                }
            }
            return best != null ? best : bestRegion;
        }

        /// <summary>Bakışın masa yüzeyini kestiği nokta ve oradaki bölge (yoksa null).</summary>
        private string RegionUnderAim(out Vector3 point, out bool onTable)
        {
            point = Vector3.zero;
            onTable = false;
            if (mainCamera == null) return null;
            Vector3 o = mainCamera.transform.position;
            Vector3 d = mainCamera.transform.forward;
            float planeY = WarCouncilEnvironment.TableTop + 0.012f;
            if (d.y > -0.05f) return null;
            float t = (planeY - o.y) / d.y;
            if (t <= 0f || t > interactRange + 0.6f) return null;
            point = o + d * t;
            if (Mathf.Abs(point.x) > WarCouncilEnvironment.TableHalfX
                || Mathf.Abs(point.z - WarCouncilEnvironment.TableCenterZ) > WarCouncilEnvironment.TableHalfZ) return null;
            onTable = true;
            foreach (KeyValuePair<string, MapRegion> kv in _env.Regions)
            {
                MapRegion r = kv.Value;
                if (Mathf.Abs(point.x - r.Center.x) <= r.Half.x && Mathf.Abs(point.z - r.Center.z) <= r.Half.y) return r.Id;
            }
            return null;
        }

        private bool Pressed()
        {
            return GameInput.InteractPressed && !MissionBriefing.BlocksInput;
        }

        private static string Hint(string action)
        {
            return GameInput.Hint("[E] " + action, "[X] " + action);
        }

        // ------------------------------------------------------------------
        // Notlar
        // ------------------------------------------------------------------

        private void PlaceNote(IntelNote n)
        {
            int index = _env.AddNote(n.Region);
            while (_notes.Count <= index) _notes.Add(null);
            _notes[index] = n;
        }

        private void OpenNote(int index)
        {
            IntelNote n = _notes[index];
            _reading = index;
            LockPlayer(true, true);
            _audio.Play("paper", 0.8f);
            _hud.ShowNote(n.Author + " — " + WarRegions.DisplayName(n.Region), "“" + n.Text + "”", GameInput.Hint("[E] Kapat", "[X] Kapat"));
            if (!n.Read)
            {
                n.Read = true;
                _env.SetNoteRead(index);
                if (n.Initial) _initialRead++;
                Progress();
            }
            if (_pulse != null && _pulse == _env.NoteTransform(index)) ClearPulse();
        }

        private void CloseNote()
        {
            if (_reading < 0) return;
            IntelNote n = _notes[_reading];
            _reading = -1;
            _hud.HideNote();
            _audio.Play("paper", 0.4f);
            LockPlayer(false);
            CommentOnNote(n);
            UpdateObjective();
        }

        // ------------------------------------------------------------------
        // Keşif
        // ------------------------------------------------------------------

        private bool IsPendingRegion(string id)
        {
            for (int i = 0; i < _pending.Count; i++) if (_pending[i].Region == id) return true;
            return false;
        }

        private void SendScout(string region)
        {
            if (!_intel.TryTakeScout(out ScoutId s)) return;
            _scoutsSent++;
            _pending.Add(new PendingScout { Scout = s, Region = region, ReadyAt = Time.time + Random.Range(14f, 19f) });
            Progress();
            string name = WarIntel.ScoutName(s);
            if (!_messengerBusy) StartCoroutine(DispatchRoutine(name, region));
            else Enqueue(WarCouncilHud.SpeakerScout, _scout, "Baş üstüne, şehzadem. " + name + " gidiyor.");
            UpdateObjective();
        }

        private IEnumerator DispatchRoutine(string name, string region)
        {
            _messengerBusy = true;
            _scout.Bow(1.0f);
            yield return new WaitForSeconds(0.9f);
            _scout.WalkPath(new[] { _env.DoorInside }, 1.6f);
            while (_scout.IsWalking) yield return null;
            _audio.Play("flap", 0.35f);
            Enqueue(WarCouncilHud.SpeakerScout, _scout, "(dışarıya) " + name + "! " + WarRegions.Dative(region) + "! Çabuk!");
            yield return new WaitForSeconds(1.6f);
            _scout.WalkPath(new[] { _env.ScoutIdle }, 1.4f);
            while (_scout.IsWalking) yield return null;
            _scout.FacePoint(_env.MapCenter, false);
            _messengerBusy = false;
        }

        private void UpdateScouts()
        {
            if (_messengerBusy || _pending.Count == 0) return;
            for (int i = 0; i < _pending.Count; i++)
            {
                if (Time.time >= _pending[i].ReadyAt)
                {
                    PendingScout p = _pending[i];
                    _pending.RemoveAt(i);
                    StartCoroutine(DeliverRoutine(p));
                    return;
                }
            }
        }

        private IEnumerator DeliverRoutine(PendingScout p)
        {
            _messengerBusy = true;
            _scout.WalkPath(new[] { _env.DoorInside }, 1.6f);
            while (_scout.IsWalking) yield return null;
            _audio.Play("flap", 0.4f);
            yield return new WaitForSeconds(1.0f); // kâğıdı alır
            _scout.WalkPath(new[] { _env.ScoutDeliver }, 1.5f);
            while (_scout.IsWalking) yield return null;
            _scout.FacePoint(_env.Regions[p.Region].Center, false);
            _scout.Point(1.6f);
            yield return new WaitForSeconds(0.7f);
            IntelNote note = _intel.Report(p.Scout, p.Region);
            PlaceNote(note);
            _audio.Play("paper", 0.7f);
            Enqueue(WarCouncilHud.SpeakerScout, _scout, WarIntel.ScoutName(p.Scout) + " döndü, şehzadem. " + WarRegions.Ablative(p.Region) + " haber var.");
            UpdateObjective();
            yield return new WaitForSeconds(1.2f);
            _scout.WalkPath(new[] { _env.ScoutIdle }, 1.4f);
            while (_scout.IsWalking) yield return null;
            _scout.FacePoint(_env.MapCenter, false);
            _messengerBusy = false;
        }

        // ------------------------------------------------------------------
        // Taşlar
        // ------------------------------------------------------------------

        private WarPiece PieceByKey(string key)
        {
            for (int i = 0; i < _env.Pieces.Count; i++) if (_env.Pieces[i].Key == key) return _env.Pieces[i];
            return null;
        }

        private void PickUp(WarPiece p)
        {
            _held = p;
            _heldFrom = p.Region;
            p.Col.enabled = false;
            _audio.Play("wood", 0.5f);
            if (_pulse == p.T) ClearPulse();
        }

        private void Place(WarPiece p, string region)
        {
            string from = _heldFrom;
            p.Region = region;
            p.Col.enabled = true;
            _held = null;
            _heldFrom = null;
            _env.HighlightRegion(null, true);
            Layout(from);
            Layout(region);
            _audio.Play("wood", 0.9f);
            if (region != from)
            {
                Progress();
                OnPlaced(p, region);
            }
            UpdateObjective();
        }

        /// <summary>Bölgedeki taşları yuvalarına dizer.</summary>
        private void Layout(string region)
        {
            if (string.IsNullOrEmpty(region)) return;
            int unitIndex = 0;
            for (int i = 0; i < _env.Pieces.Count; i++)
            {
                WarPiece p = _env.Pieces[i];
                if (p.Region != region || p == _held) continue;
                _pieceTargets[i] = _env.SlotFor(region, p, p.IsMarker ? 0 : unitIndex);
                if (!p.IsMarker) unitIndex++;
            }
        }

        // ------------------------------------------------------------------
        // Mühür → çıkış → şafak
        // ------------------------------------------------------------------

        private void TrySeal()
        {
            if (_pending.Count > 0 && !_sealWarned)
            {
                _sealWarned = true;
                Enqueue(WarCouncilHud.SpeakerAlp, _alp, "Erler daha dönmedi, şehzadem. Yine de mühürleyecek misiniz?");
                return;
            }
            StartCoroutine(SealRoutine());
        }

        private IEnumerator SealRoutine()
        {
            _phase = Phase.Sealed;
            ClearPulse();
            _hud.SetPrompt(null);
            _env.HighlightRegion(null, true);
            LockPlayer(true, true);
            _queue.Clear();
            _huddle = false;
            float wait = 0f;
            while (_asideRunning && wait < 8f)
            {
                wait += Time.deltaTime;
                yield return null;
            }
            _queue.Clear();

            // Mühür kâğıda iner
            Vector3 up = _env.Seal.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
            {
                _env.Seal.position = up + Vector3.down * 0.012f * Mathf.Sin(t * Mathf.PI) + Vector3.up * 0.04f * (1f - t);
                yield return null;
            }
            _env.Seal.position = up;
            _audio.Play("seal", 1f);
            WritePlan();
            ObjectiveHUD.Hide();
            yield return new WaitForSeconds(0.8f);

            yield return FatherSealRoutine();
            _alp.Nod(1.0f);
            WarPiece akinci = PieceByKey("akinci");
            WarPiece hucum = PieceByKey("hucum");
            string turgutLine = akinci.Region == hucum.Region ? "Akıncı önde! İşte bu, şehzadem!"
                : akinci.Region == WarRegions.Yedek ? "Akıncı yedekte… Peki, şehzadem. Emir sizin."
                : "Baş üstüne, şehzadem. Atlar eğerli.";
            yield return SayWait(WarCouncilHud.SpeakerTurgut, _turgut, turgutLine);
            yield return SayWait(WarCouncilHud.SpeakerHero, null, "Gün ağarmadan atlanın.");
            yield return FatherRidesTooRoutine();

            // Komutanlar eğilip çıkar; Lala kapının yanında bekler
            _alp.Bow(1.4f);
            _turgut.Bow(1.4f);
            yield return new WaitForSeconds(1.2f);
            _alp.SetBlockerEnabled(false);
            _turgut.SetBlockerEnabled(false);
            _alp.WalkPath(new[] { new Vector3(-2.4f, 0f, -0.9f), new Vector3(-2.0f, 0f, 2.2f), _env.DoorInside, _env.DoorOutside + Vector3.forward * 2f }, 1.3f);
            if (_turgut.transform.position.x < 0f) // hâlâ Alp Ağa'nın yanında (mühür çok erken basıldı)
                _turgut.WalkPath(new[] { new Vector3(-1.6f, 0f, 2.4f), _env.DoorInside, _env.DoorOutside + Vector3.forward * 3f }, 1.5f);
            else
                _turgut.WalkPath(new[] { new Vector3(2.4f, 0f, -0.4f), new Vector3(1.9f, 0f, 2.4f), _env.DoorInside, _env.DoorOutside + Vector3.forward * 3f }, 1.5f);
            _lala.SetBlockerEnabled(false);
            _lala.WalkPath(new[] { new Vector3(-2.3f, 0f, -2.6f), new Vector3(-2.2f, 0f, 2.0f), new Vector3(-1.0f, 0f, _env.DoorZ - 1.0f) }, 1.0f);
            StartCoroutine(HideWhenOut(_alp));
            StartCoroutine(HideWhenOut(_turgut));

            yield return SayWait(WarCouncilHud.SpeakerThought, null, "<i>Doğru mu, yanlış mı… sabah belli olacak. Babam haritaya bakıyor; bana değil.</i>", 4.2f);

            _phase = Phase.Leave;
            _env.SetFlapInteractable(true);
            _lala.SetBlockerEnabled(true);
            LockPlayer(false);
            _lastProgress = Time.time;
            ObjectiveHUD.Set("Otağdan çık", "Kapı perdesi kuzeyde; ordu seni bekliyor.");
        }

        private IEnumerator HideWhenOut(WarFigure f)
        {
            while (f.IsWalking) yield return null;
            f.SetVisible(false);
        }

        private void WritePlan()
        {
            WarPiece hucum = PieceByKey("hucum");
            WarPiece dusman = PieceByKey("dusman");
            string attack = WarRegions.IsBattle(hucum.Region) ? hucum.Region : WarRegions.GecitBati;
            string guess = dusman.Region != WarRegions.Yedek ? dusman.Region : WarRegions.Kamp;
            PlayerPrefs.SetString(KeyAttack, attack);
            PlayerPrefs.SetString(KeyEnemyGuess, guess);
            PlayerPrefs.SetString(KeyEnemyActual, _intel.Actual);
            PlayerPrefs.SetString(KeyArchers, UnitRegion("okcu"));
            PlayerPrefs.SetString(KeySipahi, UnitRegion("sipahi"));
            PlayerPrefs.SetString(KeyAzap, UnitRegion("azap"));
            PlayerPrefs.SetString(KeyAkinci, UnitRegion("akinci"));
            PlayerPrefs.SetInt(KeyScoutsUsed, _scoutsSent);
            PlayerPrefs.SetInt(KeyDone, 1);
            PlayerPrefs.Save();
        }

        private string UnitRegion(string key)
        {
            WarPiece p = PieceByKey(key);
            return p != null && WarRegions.AcceptsUnit(p.Region) ? p.Region : WarRegions.Yedek;
        }

        private IEnumerator OutroRoutine()
        {
            _phase = Phase.Outro;
            ClearPulse();
            _hud.SetPrompt(null);
            _hud.SetGameplayUiVisible(false);
            ObjectiveHUD.Hide();
            LockPlayer(true, true);
            _audio.Play("flap", 0.9f);
            _hud.FadeTo(1f, 1.2f);
            yield return new WaitForSeconds(1.4f);

            // Bir saatlik dinlenme (kararma = geçen zaman). Gün ağarır; perde açıktır, oyuncu kendi yürüyerek çıkar.
            _env.GoDawn();
            SetFeltLight(FeltDawn);
            _audio.SetDawn();
            _lala.SetVisible(false);
            ShowDawnCamp();
            PlaceFatherForDawn();

            _player.Initialize(mainCamera, _env.DoorInside, 0f);
            _lastPlayerPos = _player.transform.position;
            _whisperA.FacePoint(_whisperB.transform.position, true);
            _whisperB.FacePoint(_whisperA.transform.position, true);
            _hud.FadeTo(0f, 2.0f);
            yield return new WaitForSeconds(1.0f);
            _hud.SetGameplayUiVisible(true);
            LockPlayer(false);
            _phase = Phase.Dawn;
            _lastProgress = Time.time;
        }

        private void GoToBattlefield()
        {
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            string scene = NextFallbackScene;
            string id = NextFallbackId;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(NextDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                if (!string.IsNullOrEmpty(def.miniGameId)) id = def.miniGameId;
            }
            // Hikâye hiçbir durumda hub'a düşmez: sahne Build Settings'te yoksa yalnızca uyarılır.
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[WarCouncil] " + scene + " Build Settings'te yok — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
        }

        // ------------------------------------------------------------------
        // İpucu ve nabız (kimse takılı kalmaz)
        // ------------------------------------------------------------------

        private void Progress()
        {
            _lastProgress = Time.time;
        }

        private void UpdateHint()
        {
            if (Time.time - _lastProgress < hintDelay || _held != null || _locked || _asideRunning) return;
            _lastProgress = Time.time - hintDelay * 0.4f; // bir süre sonra yine hatırlatır
            if (_phase == Phase.Leave)
            {
                Enqueue(WarCouncilHud.SpeakerLala, _lala, "Ordu seni bekliyor, şehzadem. Kapı burada.");
                SetPulse(_env.Flap);
                return;
            }
            if (!_placementOpen)
            {
                for (int i = 0; i < _notes.Count; i++)
                {
                    if (_notes[i] != null && _notes[i].Initial && !_notes[i].Read)
                    {
                        Enqueue(WarCouncilHud.SpeakerLala, _lala, "Raporlar masada, şehzadem. Kâğıtlara bir bak.");
                        SetPulse(_env.NoteTransform(i));
                        return;
                    }
                }
                return;
            }
            WarPiece hucum = PieceByKey("hucum");
            WarPiece dusman = PieceByKey("dusman");
            if (!WarRegions.IsBattle(hucum.Region))
            {
                Enqueue(WarCouncilHud.SpeakerLala, _lala, "Nereden vuracağını işaretle, şehzadem. Kırmızı sancak yedek tablasında.");
                SetPulse(hucum.T);
            }
            else if (dusman.Region == WarRegions.Yedek)
            {
                Enqueue(WarCouncilHud.SpeakerLala, _lala, "Karaca'nın asıl gücü nerede sanıyorsun? Kara sancağı oraya koy.");
                SetPulse(dusman.T);
            }
            else
            {
                Enqueue(WarCouncilHud.SpeakerLala, _lala, "Ne zaman istersen, şehzadem. Mühür önünde.");
                SetPulse(_env.Seal);
            }
        }

        // Ortak görev işaretçisi: zarflar tek tek gösterilmez (bulmaca); masa / mühür / kapı / at gösterilir.
        private bool _markerOn;
        private Vector3 _markerPos;

        private void UpdateObjectiveMarker()
        {
            Vector3? target = null;
            bool quiet = !_locked && _reading < 0 && !_campBeat && !_asideRunning && !_leaving && !MissionBriefing.IsOpen;
            if (quiet && _player != null)
            {
                Vector3 p = _player.transform.position;
                switch (_phase)
                {
                    case Phase.Camp:
                        if (_entering) target = _env.DoorInside + Vector3.up * 1.7f;
                        else if (_enterOpen) target = _env.DoorOutside + Vector3.up * 2.0f;
                        else if (_beatADone || !_beatA) target = _env.DoorOutside + Vector3.up * 2.4f;
                        break;
                    case Phase.Council:
                        if (!_placementOpen || !SealReady()) target = _env.MapCenter + Vector3.up * 0.45f;
                        else if (_env.Seal != null) target = _env.Seal.position + Vector3.up * 0.4f;
                        break;
                    case Phase.Leave:
                        target = _env.DoorInside + Vector3.up * 1.7f;
                        break;
                    case Phase.Dawn:
                        if (_horseReady) target = _env.KirPos + Vector3.up * 2.4f;
                        else if (!_dawnWhisperStarted) target = _env.DoorInside + Vector3.up * 1.7f;
                        break;
                }
            }
            if (!target.HasValue)
            {
                if (_markerOn) { ObjectiveMarker.Hide(); _markerOn = false; }
                return;
            }
            if (!_markerOn || (target.Value - _markerPos).sqrMagnitude > 0.0004f)
            {
                ObjectiveMarker.Show(target.Value);
                _markerPos = target.Value;
                _markerOn = true;
            }
            ObjectiveMarker.Urgency = Mathf.Clamp01((Time.time - _lastProgress) / hintDelay);
        }

        private void SetPulse(Transform t)
        {
            ClearPulse();
            if (t == null) return;
            _pulse = t;
            _pulseBaseScale = t.localScale;
        }

        private void ClearPulse()
        {
            if (_pulse != null) _pulse.localScale = _pulseBaseScale;
            _pulse = null;
        }

        private void UpdatePulse()
        {
            if (_pulse == null) return;
            float s = 1f + 0.18f * (0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
            _pulse.localScale = _pulseBaseScale * s;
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
                // Zıplarken engelin üstünden geçilmesin: prob yüksekliği zemine göre sabit (zıplama y'sini hesaba katma).
                Vector3 origin = new Vector3(pos.x, PlayerProbeHeight, pos.z);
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

            // Güvenlik: dışarıdayken ordugâhın içinde, meclis boyunca çadırın içinde kal
            Vector3 flat = new Vector3(pos.x, 0f, pos.z);
            if (_phase == Phase.Camp || _phase == Phase.Dawn)
            {
                flat.x = Mathf.Clamp(flat.x, WarCouncilEnvironment.CampMinX, WarCouncilEnvironment.CampMaxX);
                flat.z = Mathf.Clamp(flat.z, WarCouncilEnvironment.CampMinZ, WarCouncilEnvironment.CampMaxZ);
            }
            else
            {
                float maxR = WarCouncilEnvironment.TentRadius * 0.9f - PlayerRadius;
                if (flat.magnitude > maxR) flat = flat.normalized * maxR;
            }
            Vector3 resolved = new Vector3(flat.x, cur.y, flat.z);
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

        /// <summary>locked: yürüyüş ve fareyle bakış kapanır. keepCursor: imleç gizli/kilitli kalsın.</summary>
        private void LockPlayer(bool locked, bool keepCursor = false)
        {
            _locked = locked;
            if (_player == null) return;
            _player.SetInputLocked(locked);
            if (!locked || keepCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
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
