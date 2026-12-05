using System.Collections;
using Game.Core;
using UnityEngine;

namespace MiniGames.DivanCouncil
{
    public enum DivanGameAct
    {
        Act1_DivanDecrees,
        TransitionToBazaar,
        Act2_BazaarEavesdrop,
        Act3_PickpocketDefense,
        Act4_Summary
    }

    /// <summary>
    /// Divan Kararları &amp; Çarşı (Elif). Akış:
    ///  1. Divan: tahtın önünden beş arz okunur; [1]/[2] (kolda Yukarı/Sağ ya da fareyle) karar mühürlenir. Arzı sunan devlet
    ///     adamı eğilip konuşur, mühür basılınca vezirler başını eğer; sağ üstteki terazide halk / asker / hazine ağırlıkları kayar.
    ///  2. Tebdil-i kıyafet: ortada sakin bir ara yazı, [E] ile çarşıya inilir (kararma).
    ///  3. Çarşı (gün batımı): halkın arasında yürünür, konuşan ikililere [E] ile kulak verilir; satırlar sırayla, konuşanın
    ///     adı renkli altyazıyla gelir. İki konuşmadan sonra yaşlı adamın kesesi çalınır; takılan oyuncuya iç sesle yol gösterilir.
    ///  4. Yankesiciler: hamlenin geldiği yön (A/W/D, kolda sol çubuk; Space / sol tık / RT ya da A gelen yöne) savuşturulur.
    ///     Kaptırdıkça hamleler yavaşlar ve savuşturma penceresi genişler; kavga her durumda biter.
    ///  5. Son: sonuç paneli yok. Yankesiciler dağılır, yaşlı adam teşekkür eder, ortada tek satır (yöneticinin halk gözündeki adı);
    ///     ardından [E] saraya dön / [R] baştan.
    /// Girdi yalnızca Game.Core.GameInput üzerinden okunur.
    /// </summary>
    public class DivanCouncilManager : MonoBehaviour
    {
        [Header("Oyun Ayarları")]
        public int startingStatValue = 50;
        public int requiredConversationsBeforeIncident = 2;
        public int pickpocketLungeCount = 6;
        public float pickpocketLungeDuration = 1.55f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public DivanBazaarEnvironment environment;
        public Camera mainCamera;

        private const int PurseMax = 100;
        private const int StealAmount = 20;
        private const float StuckHintSeconds = 30f;

        private FirstPersonController _fpsPlayer;
        private AudioSource _sfx;
        private AudioSource _bed;
        private DivanCouncilHud _hud;

        // Oyun Durumu
        private DivanGameAct _act = DivanGameAct.Act1_DivanDecrees;
        private DivanDecree[] _decrees;
        private BazaarConversation[] _conversations;
        private int _currentDecreeIndex;
        private float _decisionCooldown;

        private int _peopleTrust;
        private int _armyMorale;
        private int _treasury;
        private bool _choseBreadHelp;
        private bool _choseGuildHelp;
        private bool _choseAqueductHelp;

        private int _listenedCount;
        private bool _incidentUnlocked;
        private bool _incidentPending;
        private int _nearestConvIndex = -1;
        private bool _nearIncident;
        private bool _isTransitioning;
        private Coroutine _conversationRoutine;
        private float _stuckTimer;
        private int _stuckHints;

        // Yankesici savunması
        private int _playerPurseCoins = PurseMax;
        private int _lungesResolved;
        private int _lungesParried;
        private int _steals;
        private int _activeThiefIndex = -1;
        private float _lungeTimer;
        private float _currentLungeDuration;
        private float _betweenLungesTimer;
        private float _cameraShake;
        private float _camYawOffset;
        private Vector2 _prevMove;

        // Son
        private float _summaryTimer;
        private bool _summaryReady;

        private void Start()
        {
            SetupCameraAndPlayer();
            BuildEnvironmentIfNeeded();
            SetupAudio();

            _hud = new DivanCouncilHud();
            _hud.Build(ChooseDecreeOption, pickpocketLungeCount);

            // Ortak "Nasıl oynanır [H]" kartı (kendiliğinden açılmaz)
            MissionBriefing.Show(
                "DİVAN KARARLARI VE ÇARŞI",
                "Divan'da devlet işlerine mühür bas; sonra kılık değiştirip çarşıya in ve halkın ne dediğini dinle.",
                new[]
                {
                    "Divan'a gelen beş arzı oku; [1] ya da [2] ile (kolda Yukarı / Sağ) kararını mühürle. Sağ üstteki terazi halkın, askerin ve hazinenin hâlini gösterir.",
                    "Tebdil-i kıyafet çarşıya inince konuşan ikililerin yanına git ve [E] (kolda X) ile kulak ver.",
                    "Yaşlı adamın kesesine uzanan yankesiciye [E] ile müdahale et; etrafını saran çetenin uzanan elini geldiği yönden savuştur: [A] / [W] / [D] (kolda sol çubuk) ya da [Space] / sol tık (kolda A / RT)."
                },
                "Divan: 1 / 2  •  Çarşı: WASD + Fare, E Kulak ver  •  Savunma: A / W / D ya da Space  •  H Kart  •  R Baştan  •  Tab Çıkış");

            StartNewGame();
        }

        public void BuildEnvironmentIfNeeded()
        {
            if (environment == null) environment = FindAnyObjectByType<DivanBazaarEnvironment>();
            if (environment == null)
            {
                GameObject envGo = new GameObject("DivanBazaarEnvironment");
                envGo.transform.SetParent(transform, false);
                environment = envGo.AddComponent<DivanBazaarEnvironment>();
            }
            environment.BuildIfNeeded(mainCamera);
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

            GameObject playerGo = new GameObject("FPS_BazaarPlayer");
            _fpsPlayer = playerGo.AddComponent<FirstPersonController>();
            _fpsPlayer.walkSpeed = 4.6f;
            _fpsPlayer.sprintSpeed = 7.2f;
            _fpsPlayer.worldBoundaryRadius = 500f;
            _fpsPlayer.SetInputLocked(true);
        }

        private void SetupAudio()
        {
            _sfx = GetComponent<AudioSource>();
            if (_sfx == null) _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;

            _bed = gameObject.AddComponent<AudioSource>();
            _bed.playOnAwake = false;
            _bed.spatialBlend = 0f;
            _bed.loop = true;
        }

        private void PlayBed(string key, float volume)
        {
            if (_bed == null) return;
            AudioClip clip = DivanCouncilAudio.GetClip(key);
            if (_bed.clip != clip)
            {
                _bed.clip = clip;
                _bed.Play();
            }
            else if (!_bed.isPlaying)
            {
                _bed.Play();
            }
            _bed.volume = volume;
        }

        // ------------------------------------------------------------------
        // Başlangıç / 1. Perde: Divan
        // ------------------------------------------------------------------
        public void StartNewGame()
        {
            StopAllCoroutines();
            _conversationRoutine = null;
            _isTransitioning = false;
            if (_hud != null)
            {
                _hud.SetFadeImmediate(0f);
                _hud.HideCaption();
                _hud.HideSubtitle();
                _hud.SetFightVisible(false);
                _hud.ResetParryPips();
                _hud.SetPrompt(null);
            }

            _decrees = DivanCouncilData.CreateDecrees();
            _currentDecreeIndex = 0;
            _decisionCooldown = 0f;

            _peopleTrust = startingStatValue;
            _armyMorale = startingStatValue;
            _treasury = startingStatValue;
            _choseBreadHelp = false;
            _choseGuildHelp = false;
            _choseAqueductHelp = false;

            _listenedCount = 0;
            _incidentUnlocked = false;
            _incidentPending = false;
            _nearestConvIndex = -1;
            _nearIncident = false;
            _stuckTimer = 0f;
            _stuckHints = 0;

            _playerPurseCoins = PurseMax;
            _lungesResolved = 0;
            _lungesParried = 0;
            _steals = 0;
            _activeThiefIndex = -1;
            _cameraShake = 0f;
            _camYawOffset = 0f;
            _summaryTimer = 0f;
            _summaryReady = false;

            environment.ResetBazaar();
            EnterAct1Divan();
        }

        private void EnterAct1Divan()
        {
            _act = DivanGameAct.Act1_DivanDecrees;
            _fpsPlayer.SetInputLocked(true);
            environment.ApplyDivanLightingMode();
            PlayBed("divan_room", 0.6f);

            mainCamera.transform.position = environment.DivanSeatCameraPos;
            mainCamera.transform.LookAt(environment.DivanSeatLookTarget);

            _hud.SetCrosshair(false);
            _hud.SetSubtitleY(452f);
            _hud.SetCardVisible(true);
            _hud.SetScales(_peopleTrust, _armyMorale, _treasury, true);
            _hud.SetScalesVisible(true);

            ObjectiveHUD.Set("Divan'a gelen arzları karara bağla", "Arz 1 / " + _decrees.Length);
            DisplayCurrentDecree();
        }

        private void DisplayCurrentDecree()
        {
            DivanDecree d = _decrees[_currentDecreeIndex];
            string keyA = GameInput.Hint("[1]", "[Yukarı]");
            string keyB = GameInput.Hint("[2]", "[Sağ]");
            _hud.SetDecree(
                "ARZ  " + (_currentDecreeIndex + 1) + " / " + _decrees.Length,
                d.Petitioner,
                d.Title,
                d.DocumentBody,
                "<color=#E9C27A>" + keyA + "</color>  " + d.OptionA.Label,
                Consequence(d.OptionA),
                "<color=#E9C27A>" + keyB + "</color>  " + d.OptionB.Label,
                Consequence(d.OptionB));

            ObjectiveHUD.SetDetail("Arz " + (_currentDecreeIndex + 1) + " / " + _decrees.Length);
            environment.PresentDecree(PresenterFor(d.Id));
            PlaySfx("parchment", 0.7f);
        }

        /// <summary>Arzı kim sunar: 0 Kadı (halk, çarşı, su), 1 Yeniçeri Ağası (asker), 2 Defterdar (hazine, kervan).</summary>
        private static int PresenterFor(string id)
        {
            switch (id)
            {
                case "garrison_pay": return 1;
                case "caravan_bandits": return 2;
                case "aqueduct_repair": return 2;
                default: return 0;
            }
        }

        /// <summary>Kararın sonucu oklar ve sayılar yerine kısa, sözlü bir satır: "halk sevinir · hazine erir".</summary>
        private static string Consequence(DecreeOption o)
        {
            string s = string.Empty;
            s = AppendEffect(s, o.PeopleDelta, "halk sevinir", "halk kırılır");
            s = AppendEffect(s, o.ArmyDelta, "asker hoşnut olur", "asker küser");
            s = AppendEffect(s, o.TreasuryDelta, "hazine dolar", "hazine erir");
            return s;
        }

        private static string AppendEffect(string s, int delta, string up, string down)
        {
            if (Mathf.Abs(delta) < 8) return s;
            string part = delta > 0 ? up : down;
            return string.IsNullOrEmpty(s) ? part : s + "  ·  " + part;
        }

        public void ChooseDecreeOption(bool choseA)
        {
            if (_act != DivanGameAct.Act1_DivanDecrees || MissionBriefing.BlocksInput || _decisionCooldown > 0f) return;

            DivanDecree d = _decrees[_currentDecreeIndex];
            DecreeOption opt = choseA ? d.OptionA : d.OptionB;

            _peopleTrust = Mathf.Clamp(_peopleTrust + opt.PeopleDelta, 0, 100);
            _armyMorale = Mathf.Clamp(_armyMorale + opt.ArmyDelta, 0, 100);
            _treasury = Mathf.Clamp(_treasury + opt.TreasuryDelta, 0, 100);

            if (d.Id == "bread_shortage") _choseBreadHelp = choseA;
            else if (d.Id == "bazaar_guilds") _choseGuildHelp = choseA;
            else if (d.Id == "aqueduct_repair") _choseAqueductHelp = choseA;

            environment.PlaySealStampReaction();
            PlaySfx("seal_stamp", 0.9f);
            _hud.ShowSubtitle(DivanCouncilHud.SpeakerThought + opt.OutcomeNote, 4.2f);
            _hud.SetScales(_peopleTrust, _armyMorale, _treasury, false);
            _decisionCooldown = 0.6f;

            _currentDecreeIndex++;
            if (_currentDecreeIndex < _decrees.Length)
            {
                DisplayCurrentDecree();
            }
            else
            {
                EnterTransition();
            }
        }

        private void EnterTransition()
        {
            _act = DivanGameAct.TransitionToBazaar;
            _hud.SetCardVisible(false);
            _hud.SetSubtitleY(100f);
            _hud.ShowCaption("Tebdil-i Kıyafet",
                "Divan dağıldı. Vezirlerin sözü bir yana; sokaktaki halk bizi gerçekte nasıl görüyor?\n" +
                "Saraydan uzaklaşıp sade bir kaftanla çarşıya iniyorsun. Esnafın, halkın kendi aralarında konuştuklarına kulak ver.");
            ObjectiveHUD.Set("Tebdil-i kıyafet çarşıya in", GameInput.Hint("[E] Çarşıya in", "[X] Çarşıya in"));
        }

        private IEnumerator TransitionToAct2Routine()
        {
            if (_isTransitioning) yield break;
            _isTransitioning = true;
            _hud.HideCaption();
            _hud.SetPrompt(null);

            _hud.FadeTo(1f, 0.7f);
            yield return new WaitForSeconds(0.75f);
            EnterAct2BazaarImmediate();
            yield return new WaitForSeconds(0.25f);
            _hud.FadeTo(0f, 1.1f);
            yield return new WaitForSeconds(0.6f);

            _isTransitioning = false;
            _hud.ShowSubtitle(DivanCouncilHud.SpeakerThought + "Kimse beni tanımıyor. Konuşanların yanına sokulup kulak vereyim.", 4.5f);
        }

        // ------------------------------------------------------------------
        // 2. Perde: Çarşı
        // ------------------------------------------------------------------
        private void EnterAct2BazaarImmediate()
        {
            _act = DivanGameAct.Act2_BazaarEavesdrop;
            environment.ApplyBazaarLightingMode();
            PlayBed("bazaar_murmur", 0.42f);
            _hud.SetScalesVisible(false);

            _conversations = DivanCouncilData.BuildBazaarConversations(
                _peopleTrust, _armyMorale, _treasury,
                _choseBreadHelp, _choseGuildHelp, _choseAqueductHelp);

            _hud.SetCrosshair(true);
            _fpsPlayer.SetInputLocked(false);
            _fpsPlayer.Initialize(mainCamera, DivanBazaarEnvironment.BazaarPlayerSpawn, 0f);
            _stuckTimer = 0f;

            ObjectiveHUD.Set("Çarşıda halka kulak ver", "Kulak verilen konuşma: 0 / " + requiredConversationsBeforeIncident);
        }

        private void UpdateAct2Bazaar(float dt)
        {
            Vector3 p = _fpsPlayer.transform.position;
            p.x = Mathf.Clamp(p.x, -15.2f, 15.2f);
            p.z = Mathf.Clamp(p.z, DivanBazaarEnvironment.BazaarCenter.z - 15.2f, DivanBazaarEnvironment.BazaarCenter.z + 15.2f);
            _fpsPlayer.transform.position = p;

            _nearestConvIndex = -1;
            float bestDist = 3.6f;
            for (int i = 0; i < environment.ConversationPositions.Length; i++)
            {
                float d = Vector2.Distance(
                    new Vector2(p.x, p.z),
                    new Vector2(environment.ConversationPositions[i].x, environment.ConversationPositions[i].z));
                if (d < bestDist)
                {
                    bestDist = d;
                    _nearestConvIndex = i;
                }
            }

            _nearIncident = false;
            if (_incidentUnlocked)
            {
                float incDist = Vector2.Distance(
                    new Vector2(p.x, p.z),
                    new Vector2(DivanBazaarEnvironment.IncidentAnchor.x, DivanBazaarEnvironment.IncidentAnchor.z + 2.0f));
                if (incDist < 4.5f) _nearIncident = true;
            }

            if (_nearIncident)
            {
                _hud.SetPrompt(GameInput.Hint("[E] Yankesiciye müdahale et", "[X] Yankesiciye müdahale et"));
            }
            else if (_nearestConvIndex >= 0 && _conversationRoutine == null)
            {
                string who = _conversations[_nearestConvIndex].SpeakerGroupTitle;
                _hud.SetPrompt(GameInput.Hint("[E] Kulak ver", "[X] Kulak ver") + "  <size=75%><color=#D9C7A0>" + who + "</color></size>");
            }
            else
            {
                _hud.SetPrompt(null);
            }

            if (GameInput.InteractPressed)
            {
                if (_nearIncident) EnterAct3PickpocketDefense();
                else if (_nearestConvIndex >= 0 && _conversationRoutine == null) ListenToConversation(_nearestConvIndex);
            }

            UpdateStuckHint(dt);
        }

        private void ListenToConversation(int idx)
        {
            BazaarConversation c = _conversations[idx];
            if (!c.Listened)
            {
                c.Listened = true;
                _conversations[idx] = c;
                _listenedCount++;
                environment.MarkConversationListened(idx);
                if (!_incidentUnlocked)
                {
                    ObjectiveHUD.SetDetail("Kulak verilen konuşma: " + Mathf.Min(_listenedCount, requiredConversationsBeforeIncident) + " / " + requiredConversationsBeforeIncident);
                }
            }
            _stuckTimer = 0f;
            PlaySfx("eavesdrop", 0.6f);
            if (!_incidentUnlocked && _listenedCount >= requiredConversationsBeforeIncident) _incidentPending = true;
            _conversationRoutine = StartCoroutine(ConversationRoutine(idx));
        }

        private IEnumerator ConversationRoutine(int idx)
        {
            BazaarConversation c = _conversations[idx];
            string[] lines = { c.Line1, c.Line2 };
            for (int i = 0; i < lines.Length; i++)
            {
                float secs = Mathf.Clamp(2.2f + lines[i].Length * 0.045f, 3.6f, 6.2f);
                environment.PlayConversationLine(idx, i, secs - 0.4f);
                _hud.ShowSubtitle(FormatSpokenLine(lines[i]), secs);
                yield return new WaitForSeconds(secs);
            }
            _conversationRoutine = null;

            if (_incidentPending && !_incidentUnlocked)
            {
                yield return new WaitForSeconds(0.5f);
                UnlockIncident();
            }
        }

        /// <summary>"Fırıncı: "…"" → konuşanın adı renkli ayrı satırda, söz altında.</summary>
        private static string FormatSpokenLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return string.Empty;
            int colon = line.IndexOf(": ");
            if (colon <= 0 || colon > 40) return line;
            string who = line.Substring(0, colon).Trim();
            string said = line.Substring(colon + 2).Trim();
            return "<color=#D9C7A0><b>" + who + "</b></color>\n" + said;
        }

        private void UnlockIncident()
        {
            _incidentUnlocked = true;
            _incidentPending = false;
            _stuckTimer = 0f;
            environment.SetIncidentActive(true);
            PlaySfx("shout_alert", 0.8f);
            ObjectiveHUD.Set("Yaşlı adama yardım et", "Kuzeyde, kahvecinin önünde");
            _hud.ShowSubtitle(DivanCouncilHud.SpeakerElder + "\"İmdat! Kesemi çaldı! Durdurun şu yankesiciyi!\"", 4.8f);
        }

        /// <summary>Kimse takılı kalmasın: bir süre ilerleme olmazsa iç sesle yol gösterilir, işaret büyür.</summary>
        private void UpdateStuckHint(float dt)
        {
            if (_conversationRoutine != null) return;
            _stuckTimer += dt;
            if (_stuckTimer < StuckHintSeconds) return;
            _stuckTimer = 0f;
            _stuckHints++;

            if (_incidentUnlocked)
            {
                _hud.ShowSubtitle(DivanCouncilHud.SpeakerThought + "Yaşlı adamın sesi kuzeyden, kahvecinin önünden geliyor.", 4.5f);
                return;
            }

            int idx = environment.NearestUnlistenedConversation(_fpsPlayer.transform.position);
            if (idx < 0) return;
            environment.BoostConversationMarker(idx);
            string where = idx == 0 ? "fırının önünde" : (idx == 1 ? "kumaşçının önünde" : "şadırvanın yanında");
            _hud.ShowSubtitle(DivanCouncilHud.SpeakerThought + "Şurada, " + where + " iki kişi bir şey konuşuyor.", 4.5f);
        }

        // ------------------------------------------------------------------
        // 3. Perde: Yankesiciler
        // ------------------------------------------------------------------
        private void EnterAct3PickpocketDefense()
        {
            _act = DivanGameAct.Act3_PickpocketDefense;
            _fpsPlayer.SetInputLocked(true);
            _hud.SetPrompt(null);
            _hud.SetCrosshair(false);
            _hud.SetFightVisible(true);
            _hud.SetSubtitleY(210f);
            _hud.ResetParryPips();
            _hud.SetPurse(_playerPurseCoins, PurseMax);
            _hud.SetThreat(-1, 0f);

            if (environment.IncidentMarker != null) environment.IncidentMarker.gameObject.SetActive(false);
            environment.RevealAllPickpockets(true);
            environment.SetFightStaging(true);

            mainCamera.transform.position = FightCameraBase();
            mainCamera.transform.LookAt(DivanBazaarEnvironment.IncidentAnchor + new Vector3(0f, 1.42f, 3.8f));

            _lungesResolved = 0;
            _lungesParried = 0;
            _steals = 0;
            _activeThiefIndex = -1;
            _betweenLungesTimer = 2.2f;
            _camYawOffset = 0f;
            _prevMove = GameInput.Move;
            _hud.SetParryPip(0, 3);

            ObjectiveHUD.Set("Keseni yankesicilerden koru", "Savuşturulan: 0 / " + pickpocketLungeCount);
            PlaySfx("shout_alert", 0.75f);
            _hud.ShowSubtitle(DivanCouncilHud.SpeakerThief + "\"Kahramanlık taslayan bir yabancı... O zaman senin keseni de alalım!\"", 3.4f);
            _hud.SetFightCue("Etrafını sardılar. Uzanan eli geldiği yandan savuştur.", false);
        }

        private static Vector3 FightCameraBase()
        {
            return DivanBazaarEnvironment.IncidentAnchor + new Vector3(0f, 1.66f, -0.45f);
        }

        /// <summary>Kaptırdıkça kolaylaşır: hamle yavaşlar, savuşturma penceresi erkene açılır.</summary>
        private float Ease01 => Mathf.Clamp01(_steals / 3f);

        private float ParryWindowStart => Mathf.Lerp(0.2f, 0.06f, Ease01);

        private static string DirKey(int dir)
        {
            switch (dir)
            {
                case 0: return GameInput.Hint("[A]", "[sol çubuk sola]");
                case 2: return GameInput.Hint("[D]", "[sol çubuk sağa]");
                default: return GameInput.Hint("[W]", "[sol çubuk yukarı]");
            }
        }

        private static string DirName(int dir)
        {
            return dir == 0 ? "Soldan" : (dir == 2 ? "Sağdan" : "Önden");
        }

        private void UpdateAct3PickpocketDefense(float dt)
        {
            // Kamera: hafifçe saldırana döner, darbede sarsılır
            float yawGoal = _activeThiefIndex < 0 ? 0f : (_activeThiefIndex - 1) * 9f;
            _camYawOffset = Mathf.MoveTowards(_camYawOffset, yawGoal, dt * 30f);
            Vector3 camPos = FightCameraBase();
            if (_cameraShake > 0f)
            {
                _cameraShake = Mathf.Max(0f, _cameraShake - dt * 1.8f);
                camPos += new Vector3((Random.value - 0.5f) * _cameraShake * 0.3f, (Random.value - 0.5f) * _cameraShake * 0.3f, 0f);
            }
            mainCamera.transform.position = camPos;
            Vector3 look = DivanBazaarEnvironment.IncidentAnchor + new Vector3(0f, 1.42f, 3.8f) - FightCameraBase();
            mainCamera.transform.rotation = Quaternion.Euler(0f, _camYawOffset, 0f) * Quaternion.LookRotation(look.normalized, Vector3.up);

            // Yön girdisi: GameInput.Move'un kenar geçişi (A/W/D, yön tuşları, sol çubuk)
            Vector2 move = GameInput.Move;
            int pressedDir = -1;
            if (move.x < -0.6f && _prevMove.x >= -0.6f) pressedDir = 0;
            else if (move.x > 0.6f && _prevMove.x <= 0.6f) pressedDir = 2;
            else if (move.y > 0.6f && _prevMove.y <= 0.6f) pressedDir = 1;
            _prevMove = move;
            bool genericParry = GameInput.JumpPressed || GameInput.AttackPressed;

            if (_activeThiefIndex < 0)
            {
                _betweenLungesTimer -= dt;
                _hud.SetThreat(-1, 0f);
                if (_betweenLungesTimer <= 0f)
                {
                    if (_lungesResolved >= pickpocketLungeCount)
                    {
                        FinishMiniGame();
                        return;
                    }

                    _activeThiefIndex = Random.Range(0, 3);
                    _lungeTimer = 0f;
                    _currentLungeDuration = pickpocketLungeDuration * (1f + 0.5f * Ease01);
                    PlaySfx("lunge_whoosh", 0.45f);
                    string generic = GameInput.Hint("Space / sol tık", "A / RT");
                    _hud.SetFightCue(DirName(_activeThiefIndex) + " kesene uzanıyor  " + DirKey(_activeThiefIndex) +
                        (_steals >= 2 ? "  <size=80%><color=#D9C7A0>(" + generic + " da olur)</color></size>" : string.Empty), true);
                }
                return;
            }

            _lungeTimer += dt;
            float progress = Mathf.Clamp01(_lungeTimer / _currentLungeDuration);
            environment.SetPickpocketLungeProgress(_activeThiefIndex, progress, true);
            _hud.SetThreat(_activeThiefIndex, progress);

            if (pressedDir >= 0 || genericParry)
            {
                bool correctDir = genericParry || pressedDir == _activeThiefIndex;
                if (correctDir && progress >= ParryWindowStart)
                {
                    ResolveParry();
                }
                else if (!correctDir)
                {
                    ApplyPickpocketSteal("Yanlış yana döndün; öbür taraftan kesene yirmi akçe kaptılar.");
                }
                else
                {
                    ApplyPickpocketSteal("Erken davrandın; boşluğu kolladı, kesenden yirmi akçe kaptı.");
                }
                return;
            }

            if (progress >= 1f)
            {
                ApplyPickpocketSteal("Geç kaldın; yankesici kesenden yirmi akçe kaptı.");
            }
        }

        private void ResolveParry()
        {
            _hud.SetParryPip(_lungesResolved, 1);
            _lungesParried++;
            _lungesResolved++;
            _cameraShake = 0.18f;
            environment.ShovePickpocket(_activeThiefIndex);
            PlaySfx("shove_parry", 0.9f);
            _hud.ShowToast("Savuşturdun.", null, DivanCouncilHud.GoodColor, 1.4f);
            EndActiveLunge();
        }

        private void ApplyPickpocketSteal(string message)
        {
            _hud.SetParryPip(_lungesResolved, 2);
            _playerPurseCoins = Mathf.Max(0, _playerPurseCoins - StealAmount);
            _lungesResolved++;
            _steals++;
            _cameraShake = 0.32f;
            _hud.Flash(0.22f);
            environment.SnatchPickpocket(_activeThiefIndex);
            PlaySfx("coin_steal", 0.8f);
            _hud.ShowToast("Kese hafifledi.", message, DivanCouncilHud.BadColor, 2.2f);
            _hud.SetPurse(_playerPurseCoins, PurseMax);
            EndActiveLunge();
        }

        private void EndActiveLunge()
        {
            environment.ResetAllPickpocketPoses();
            _activeThiefIndex = -1;
            _betweenLungesTimer = Mathf.Lerp(0.9f, 1.4f, Ease01);
            _hud.SetThreat(-1, 0f);
            _hud.SetFightCue(_lungesResolved < pickpocketLungeCount ? "Gözünü dört aç; sıradaki geliyor..." : string.Empty, false);
            if (_lungesResolved < pickpocketLungeCount) _hud.SetParryPip(_lungesResolved, 3);
            ObjectiveHUD.SetDetail("Savuşturulan: " + _lungesParried + " / " + pickpocketLungeCount);
        }

        // ------------------------------------------------------------------
        // Son
        // ------------------------------------------------------------------
        private void FinishMiniGame()
        {
            _act = DivanGameAct.Act4_Summary;
            _hud.SetFightVisible(false);
            _hud.SetThreat(-1, 0f);
            _hud.SetSubtitleY(100f);
            environment.ScatterPickpockets();
            environment.SetFightStaging(false);
            environment.ElderComesToThank();
            PlaySfx("victory", 0.75f);
            PlayBed("bazaar_murmur", 0.3f);

            _hud.ShowSubtitle(DivanCouncilHud.SpeakerElder + "\"Sağ olasın yiğit yabancı. Keşke saraydakiler de senin gibi halkın içine inse...\"", 5.5f);
            ObjectiveHUD.Hide();
            _summaryTimer = 0f;
            _summaryReady = false;
            StartCoroutine(SummaryRoutine());
        }

        private IEnumerator SummaryRoutine()
        {
            yield return new WaitForSeconds(5.2f);
            string reputation = DivanCouncilData.EvaluateRulerReputation(_peopleTrust, _armyMorale, _treasury);
            string purse = _playerPurseCoins >= PurseMax
                ? "Yaşlı adamın kesesi kurtarıldı; senin kesenden tek akçe eksilmedi."
                : "Yaşlı adamın kesesi kurtarıldı; senin kesende " + _playerPurseCoins + " akçe kaldı.";
            _hud.ShowCaption(reputation, purse);
            _hud.SetScales(_peopleTrust, _armyMorale, _treasury, true);
            _hud.SetScalesVisible(true);
            yield return new WaitForSeconds(2.2f);

            _summaryReady = true;
            ObjectiveHUD.Show();
            ObjectiveHUD.Set("Saraya dön", GameInput.Hint("[E] Saraya dön  •  [R] Baştan", "[X] Saraya dön  •  [Y] Baştan"));
        }

        private IEnumerator ReturnToPalaceRoutine()
        {
            _isTransitioning = true;
            _hud.HideCaption();
            _hud.FadeTo(1f, 1.0f);
            if (_bed != null) StartCoroutine(FadeBed(0f, 1.0f));
            yield return new WaitForSeconds(1.1f);
            MiniGameSession.ReturnToHub();
        }

        private IEnumerator FadeBed(float target, float seconds)
        {
            float start = _bed.volume;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                _bed.volume = Mathf.Lerp(start, target, t / seconds);
                yield return null;
            }
            _bed.volume = target;
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------
        private void Update()
        {
            float dt = Time.deltaTime;
            if (_hud != null) _hud.Tick(dt);
            if (MissionBriefing.BlocksInput) return;

            if (GameInput.ExitPressed)
            {
                MiniGameSession.ReturnToHub();
                return;
            }
            if (GameInput.RetryPressed && !_isTransitioning)
            {
                StartNewGame();
                return;
            }

            UpdateControlsHint();
            if (_isTransitioning) return;
            if (_decisionCooldown > 0f) _decisionCooldown -= dt;

            switch (_act)
            {
                case DivanGameAct.Act1_DivanDecrees:
                    IdleSeatCamera();
                    if (GameInput.OptionPressed(0)) ChooseDecreeOption(true);
                    else if (GameInput.OptionPressed(1)) ChooseDecreeOption(false);
                    break;
                case DivanGameAct.TransitionToBazaar:
                    IdleSeatCamera();
                    _hud.SetPrompt(GameInput.Hint("[E] Çarşıya in", "[X] Çarşıya in"));
                    if (GameInput.InteractPressed || GameInput.ConfirmPressed || GameInput.JumpPressed)
                    {
                        StartCoroutine(TransitionToAct2Routine());
                    }
                    break;
                case DivanGameAct.Act2_BazaarEavesdrop:
                    UpdateAct2Bazaar(dt);
                    break;
                case DivanGameAct.Act3_PickpocketDefense:
                    UpdateAct3PickpocketDefense(dt);
                    break;
                case DivanGameAct.Act4_Summary:
                    UpdateSummaryCamera(dt);
                    _hud.SetPrompt(_summaryReady ? GameInput.Hint("[E] Saraya dön", "[X] Saraya dön") : null);
                    if (_summaryReady && (GameInput.InteractPressed || GameInput.ConfirmPressed))
                    {
                        _hud.SetPrompt(null);
                        StartCoroutine(ReturnToPalaceRoutine());
                    }
                    break;
            }
        }

        /// <summary>Tahtta oturan hükümdarın bakışı: çok hafif nefes salınımı.</summary>
        private void IdleSeatCamera()
        {
            float t = Time.time;
            Vector3 pos = environment.DivanSeatCameraPos + new Vector3(0f, Mathf.Sin(t * 0.9f) * 0.006f, 0f);
            mainCamera.transform.position = pos;
            Quaternion baseRot = Quaternion.LookRotation((environment.DivanSeatLookTarget - environment.DivanSeatCameraPos).normalized, Vector3.up);
            mainCamera.transform.rotation = baseRot * Quaternion.Euler(Mathf.Sin(t * 0.21f) * 0.35f, Mathf.Sin(t * 0.17f) * 0.6f, 0f);
        }

        private void UpdateSummaryCamera(float dt)
        {
            _summaryTimer += dt;
            _cameraShake = 0f;
            _camYawOffset = Mathf.MoveTowards(_camYawOffset, 0f, dt * 20f);
            mainCamera.transform.position = FightCameraBase();
            Vector3 look = DivanBazaarEnvironment.IncidentAnchor + new Vector3(0f, 1.42f, 3.8f) - FightCameraBase();
            Quaternion target = Quaternion.LookRotation(look.normalized, Vector3.up);
            if (environment.ElderlyManTransform != null)
            {
                Vector3 toElder = environment.ElderlyManTransform.position + Vector3.up * 1.45f - FightCameraBase();
                target = Quaternion.Slerp(target, Quaternion.LookRotation(toElder.normalized, Vector3.up), Mathf.Clamp01(_summaryTimer / 2f) * 0.8f);
            }
            mainCamera.transform.rotation = Quaternion.Slerp(mainCamera.transform.rotation, target, dt * 2.5f);
        }

        private void UpdateControlsHint()
        {
            string text;
            switch (_act)
            {
                case DivanGameAct.Act1_DivanDecrees:
                    text = GameInput.Hint("1 / 2 ya da tıkla: Karar  •  H: Nasıl oynanır  •  R: Baştan  •  Tab: Çıkış",
                        "Yukarı / Sağ: Karar  •  Menu: Nasıl oynanır  •  Y: Baştan  •  View: Çıkış");
                    break;
                case DivanGameAct.TransitionToBazaar:
                    text = GameInput.Hint("E / Enter: Çarşıya in  •  Tab: Çıkış", "X / A: Çarşıya in  •  View: Çıkış");
                    break;
                case DivanGameAct.Act2_BazaarEavesdrop:
                    text = GameInput.Hint("WASD: Yürü  •  Fare: Bak (tıkla)  •  E: Kulak ver  •  H: Nasıl oynanır  •  Tab: Çıkış",
                        "Sol çubuk: Yürü  •  Sağ çubuk: Bak  •  X: Kulak ver  •  Menu: Nasıl oynanır  •  View: Çıkış");
                    break;
                case DivanGameAct.Act3_PickpocketDefense:
                    text = GameInput.Hint("A / W / D: Uzanan eli o yandan savuştur  •  Space / Sol tık: Gelen yöne savuştur",
                        "Sol çubuk sola / yukarı / sağa: Savuştur  •  A / RT: Gelen yöne savuştur");
                    break;
                default:
                    text = GameInput.Hint("E: Saraya dön  •  R: Baştan  •  Tab: Çıkış", "X: Saraya dön  •  Y: Baştan  •  View: Çıkış");
                    break;
            }
            _hud.SetControls(text);
        }

        private void PlaySfx(string key, float volume)
        {
            if (_sfx == null) return;
            AudioClip clip = DivanCouncilAudio.GetClip(key);
            if (clip != null) _sfx.PlayOneShot(clip, volume);
        }
    }
}
