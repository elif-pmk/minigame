using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using UnityEngine;

namespace MiniGames.NightmareFather
{
    /// <summary>
    /// Kâbus 3 — Layık (Chapter III sonu). Babanın ruhu bizi kovalar; sarayın bozulmuş parçaları (divan, harem
    /// koridoru, ahır, ziyafet sofrası, mabeyn) birbirine açılır. Yakalanmak oyun sonu değildir: kısa bir donma,
    /// babanın cümlesi ("Bana layık olamadın." …), bizim cevabımız ("Elimden geleni yaptım."), bir itilme ve devam.
    /// Her parçanın bir ana sahnesi vardır: o parçada yakalanırsan orada, hiç yakalanmadan son kapıya varırsan
    /// ruh kapının önünde belirir ve orada söylenir. Son kapı yine divana açılır; kaçacak yer kalmaz. Oyuncu
    /// durup ona döndüğünde [E] itiraf gelir: "Ben bunu hiç istemedim." Ruh son kez bakar, uzaklaşır, yere çöker.
    /// Sessizlik, kararma, ardından doğrudan final sahnesi (FinalOffice). Hub'a hiç dönülmez (Tab yalnızca geliştirici kısayolu).
    /// </summary>
    public class NightmareFatherManager : MonoBehaviour
    {
        public const string SceneName = "NightmareFather_Scene";
        public const string MiniGameId = "nightmare_father";
        public const string PrefsDone = "ch3_nightmare_done";
        public const string PrefsCaught = "nightmare3_caught_count";
        private const string BattleOutcomeKey = "ch3_battle_outcome";

        private const string FinalDefResource = "MiniGames/FinalOffice_Def";
        private const string FinalSceneFallback = "FinalOffice_Scene";
        private const string FinalIdFallback = "final_office";

        private enum GameState
        {
            Intro,
            Playing,
            Beat,
            Transition,
            Final,
            Confession
        }

        [Header("Oyuncu")]
        public float eyeHeight = 1.6f;
        public float walkSpeed = 3.5f;
        public float sprintSpeed = 5.6f;
        [Tooltip("Tam nefesle kaç saniye koşulabilir.")]
        public float sprintSeconds = 4.5f;

        [Header("Ruh")]
        public float spiritFarSpeed = 2.3f;
        public float spiritNearSpeed = 4.6f;
        public float spiritBlindSpeed = 1.3f;
        public float catchDistance = 1.25f;

        [Header("Atmosfer")]
        public Color fogColor = new Color(0.03f, 0.018f, 0.055f, 1f);
        public float fogStart = 2f;
        public float fogEnd = 16f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        // Dünya
        private NightmareFatherWorld.Zone[] _zones;
        private int _zoneIndex;
        private int _exitIndex;
        private readonly bool[] _beatDone = new bool[5];

        // Aktörler
        private FirstPersonController _player;
        private NightmareFatherSpirit _spirit;
        private NightmareFatherHud _hud;
        private NightmareFatherAudio _audio;
        private Vector3 _lastPlayerPos;
        private const float PlayerRadius = 0.3f;
        private const float PlayerProbeHeight = 0.9f;

        // Durum
        private GameState _state = GameState.Intro;
        private bool _leaving;
        private float _time;
        private int _catches;
        private int _repeatLine;
        private int _sealCount;
        private int _threadSeed;
        private float _breath = 1f;
        private bool _exhausted;
        private bool _exhaustedOnce;
        private float _stingCooldown;
        private float _finalTimer;
        private int _finalHints;
        private bool _confessReady;

        // Kolaylaşan kovalamaca: her yakalanışta ruh biraz yavaşlar, itilme sonrası nefes payı uzar.
        private static readonly float[] SpeedMul = { 1f, 0.9f, 0.83f, 0.77f, 0.72f };
        private static readonly float[] RespawnGrace = { 2.5f, 3.5f, 4.5f, 5.5f, 6.5f };
        private int Assist => Mathf.Clamp(_catches, 0, SpeedMul.Length - 1);

        // Konuşanlar
        private const string SpeakerFather = "<color=#9C8CD8><b>Baban</b></color> <size=26><i>(gölge)</i></size>\n";
        private const string SpeakerHero = "<color=#F2D27A><b>Bey</b></color>\n";

        private static readonly string[] RepeatFatherLines =
        {
            "“Deden zamanında kimse aç yatmazdı.”",
            "“Otur. Sen otur zaten.”",
            "“Yine mi kaçıyorsun?”",
            "“Bak. Şuradaki. Ona kimse bakmıyor.”",
            "“Arkana bakma. Önüne bak.”"
        };

        private static readonly string[] RepeatHeroLines =
        {
            "“Yapıyorum, baba…”",
            "“Elimden geleni yapıyorum.”",
            "“Elimden… gelen bu.”"
        };

        private static readonly string[] SealLines =
        {
            "Kapı mühürlendi. …Başka bir kapı yanıyor.",
            "Bu da kapandı.",
            "Mühür. Yine başka bir kapı.",
            "Kapılar yer değiştiriyor."
        };

        private static readonly string[] ZoneEntryLines =
        {
            null,
            "Haremin koridoru… ama kapılar yanlış yerde.",
            "Ahır. Akça'nın bölmesi boş.",
            "Selamlık. Sofra hâlâ kurulu. İki kadeh, yan yana.",
            "Mabeyn. Tepeden ipler sarkıyor; her birinin ucunda bir mühür."
        };

        private struct Line
        {
            public string Text;
            public float Seconds;
            public bool Father;

            public Line(string text, float seconds, bool father)
            {
                Text = text;
                Seconds = seconds;
                Father = father;
            }
        }

        // ------------------------------------------------------------------
        // Ruhun okuduğu oyuncu bilgileri
        // ------------------------------------------------------------------

        public Vector3 PlayerPosition => _player != null ? Flat(_player.transform.position) : Vector3.zero;

        public Vector3 PlayerEyePosition => mainCamera != null
            ? mainCamera.transform.position
            : PlayerPosition + Vector3.up * eyeHeight;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            _zones = NightmareFatherWorld.Build(transform);
            ConfigureAtmosphere();
            SetupCamera();
            SetupPlayer();

            _spirit = NightmareFatherSpirit.Create(this, transform);
            _spirit.farSpeed = spiritFarSpeed;
            _spirit.nearSpeed = spiritNearSpeed;
            _spirit.blindSpeed = spiritBlindSpeed;
            ApplyDifficulty();

            _audio = gameObject.AddComponent<NightmareFatherAudio>();
            _audio.Build();

            _hud = new NightmareFatherHud();
            _hud.Build();
            _hud.SetFadeImmediate(1f);

            MissionBriefing.Show(
                "KÂBUS — LAYIK",
                "Babanın ruhu seni kovalıyor. Sarayın bozulmuş odaları birbirine açılıyor.",
                new[]
                {
                    "Yanan kapıya koş. Kapılar mühürlenip yer değiştirir; sıradaki yanan kapıyı bul.",
                    "Ruh seni görürken yaklaştıkça hızlanır. Sütunların, duvarların ardına geçince yavaşlar.",
                    "Koşmak nefesini tüketir; nefesin kesilince yürümek zorundasın.",
                    "Yakalanmak oyunun sonu değil. Dinle; sonra kaç."
                },
                GameInput.Hint(
                    "Yürü: WASD  •  Bak: Fare  •  Koş: Shift  •  Etkileşim: E  •  Çıkış: Tab",
                    "Yürü: Sol çubuk  •  Bak: Sağ çubuk  •  Koş: L3 / B  •  Etkileşim: X  •  Çıkış: View"));

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            StartCoroutine(IntroRoutine());
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void ConfigureAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.04f, 0.075f, 1f);
            RenderSettings.reflectionIntensity = 0.15f;
            RenderSettings.skybox = null;

            Light moon = null;
            Light[] lights = FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type != LightType.Directional) continue;
                if (moon == null) moon = lights[i];
                else lights[i].enabled = false;
            }
            if (moon == null)
            {
                GameObject moonGo = new GameObject("NF_Moon");
                moon = moonGo.AddComponent<Light>();
                moon.type = LightType.Directional;
            }
            moon.color = new Color(0.42f, 0.44f, 0.78f, 1f);
            moon.intensity = 0.1f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(58f, 150f, 0f);
            RenderSettings.sun = moon;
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
            mainCamera.nearClipPlane = 0.05f;
            mainCamera.farClipPlane = 60f;
            mainCamera.fieldOfView = 70f;
            LocationAtmosphere.ApplyPostFx(mainCamera, LocationAtmosphere.PostFx.Nightmare);
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = fogColor;
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("NF_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = 0f;
            _player.worldBoundaryRadius = 1000f;
            NightmareFatherWorld.Zone z = _zones[NightmareFatherWorld.ZoneDivan];
            TeleportPlayer(z.Spawn, z.SpawnYaw);
            LockPlayer(true);
        }

        private void ApplyDifficulty()
        {
            if (_spirit == null) return;
            _spirit.speedMultiplier = SpeedMul[Assist];
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------

        private IEnumerator IntroRoutine()
        {
            _state = GameState.Intro;
            NightmareFatherWorld.Zone divan = _zones[NightmareFatherWorld.ZoneDivan];
            EnterZone(NightmareFatherWorld.ZoneDivan, false);
            ObjectiveHUD.Hide();

            _audio.SetDroneLevel(0.34f);
            _hud.FadeTo(0f, 3f);
            yield return new WaitForSeconds(2.2f);

            _hud.ShowSubtitle(Inner("Divan. Gece. Taht boş."), 3.4f);
            yield return new WaitForSeconds(3.8f);
            _hud.ShowSubtitle(Inner("Tahtın ardındaki duvarda bir gölge. Kavuklu, dimdik. Yüzü yok."), 4.2f);
            yield return new WaitForSeconds(4.6f);

            _hud.ShowSubtitle(SpeakerFather + "“Oğul.”", 2.8f);
            yield return new WaitForSeconds(2.2f);

            // Gölge duvardan kopar: tahtın önünde yerden doğrulur.
            if (divan.WallShadow != null) divan.WallShadow.SetActive(false);
            _audio.PlaySting();
            _spirit.SetBounds(divan.Min + new Vector3(0.4f, 0f, 0.4f), divan.Max - new Vector3(0.4f, 0f, 0.4f));
            _spirit.Emerge(divan.Emerge, PlayerPosition - divan.Emerge, 1.6f, true, 3.2f);
            yield return new WaitForSeconds(1.2f);

            _hud.ShowSubtitle(Inner("Kaç."), 2.4f);
            OpenExit(0);
            ObjectiveHUD.Show();
            ObjectiveHUD.Set("Kaç — yanan kapıya git");
            LockPlayer(false);
            _state = GameState.Playing;
        }

        private void EnterZone(int index, bool final)
        {
            _zoneIndex = index;
            _exitIndex = 0;
            NightmareFatherWorld.Zone z = _zones[index];
            for (int i = 0; i < z.Exits.Count; i++)
            {
                if (z.Exits[i].State != NightmareFatherWorld.DoorState.Sealed)
                    z.Exits[i].SetState(NightmareFatherWorld.DoorState.Closed);
            }
            if (z.Entry != null) z.Entry.SetState(NightmareFatherWorld.DoorState.Sealed);
            _spirit.SetBounds(z.Min + new Vector3(0.4f, 0f, 0.4f), z.Max - new Vector3(0.4f, 0f, 0.4f));

            if (final)
            {
                for (int i = 0; i < z.Exits.Count; i++) z.Exits[i].SetState(NightmareFatherWorld.DoorState.Sealed);
                if (z.WallShadow != null) z.WallShadow.SetActive(true);
                TeleportPlayer(z.FinalSpawn, 0f);
            }
            else
            {
                TeleportPlayer(z.Spawn, z.SpawnYaw);
            }
        }

        private void OpenExit(int i)
        {
            NightmareFatherWorld.Zone z = _zones[_zoneIndex];
            _exitIndex = i;
            if (i >= 0 && i < z.Exits.Count) z.Exits[i].SetState(NightmareFatherWorld.DoorState.Open);
        }

        private NightmareFatherWorld.Door ActiveExit
        {
            get
            {
                NightmareFatherWorld.Zone z = _zones[_zoneIndex];
                if (_exitIndex < 0 || _exitIndex >= z.Exits.Count) return null;
                NightmareFatherWorld.Door d = z.Exits[_exitIndex];
                return d.State == NightmareFatherWorld.DoorState.Open ? d : null;
            }
        }

        private bool IsLastExit => _exitIndex >= _zones[_zoneIndex].Exits.Count - 1;

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_leaving) return;
            float dt = Time.deltaTime;
            _time += dt;
            _stingCooldown -= dt;
            bool briefingBlocks = MissionBriefing.BlocksInput;

            if (!briefingBlocks && GameInput.ExitPressed)
            {
                LeaveGame();
                return;
            }

            UpdateBreath(dt);

            if (!briefingBlocks)
            {
                if (_state == GameState.Playing) UpdatePlaying();
                else if (_state == GameState.Final) UpdateFinal(dt);
                else _hud.SetPrompt(null);
            }

            UpdateAmbience(dt);
            _hud.Tick(dt);
        }

        private void LateUpdate()
        {
            ResolvePlayerCollision();
        }

        private void UpdatePlaying()
        {
            Vector3 pp = PlayerPosition;
            _hud.SetPrompt(null);

            if (_spirit.AIEnabled && FlatDistance(_spirit.GroundPosition, pp) <= catchDistance)
            {
                StartCoroutine(CaughtRoutine());
                return;
            }

            NightmareFatherWorld.Door exit = ActiveExit;
            if (exit != null && exit.Contains(pp))
            {
                if (!IsLastExit) SealAndShift(exit);
                else StartCoroutine(ThresholdRoutine(exit));
            }
        }

        private void SealAndShift(NightmareFatherWorld.Door exit)
        {
            exit.SetState(NightmareFatherWorld.DoorState.Sealed);
            _audio.PlaySting();
            _hud.ShowSubtitle(Inner(SealLines[Mathf.Min(_sealCount, SealLines.Length - 1)]), 3f);
            _sealCount++;
            OpenExit(_exitIndex + 1);
        }

        /// <summary>Koşu nefesi: koşmak tüketir, tükenince yalnızca yürünür (nefes %40'a dolana dek).</summary>
        private void UpdateBreath(float dt)
        {
            if (_player == null) return;
            bool canRun = _state == GameState.Playing || _state == GameState.Final;
            bool moving = GameInput.Move.sqrMagnitude > 0.01f;
            bool running = canRun && moving && GameInput.SprintHeld && !_exhausted;

            if (running) _breath -= dt / Mathf.Max(0.5f, sprintSeconds);
            else _breath += dt * (moving ? 1f / 6f : 1f / 3.2f);
            _breath = Mathf.Clamp01(_breath);

            if (_breath <= 0f && !_exhausted)
            {
                _exhausted = true;
                if (!_exhaustedOnce && _state == GameState.Playing)
                {
                    _exhaustedOnce = true;
                    _hud.ShowSubtitle(Inner("Nefesim yetmiyor…"), 2.4f);
                }
            }
            if (_exhausted && _breath >= 0.4f) _exhausted = false;

            _player.sprintSpeed = _exhausted ? walkSpeed : sprintSpeed;
            _audio.SetBreathless(_exhausted ? 1f : Mathf.Clamp01((0.6f - _breath) / 0.6f));
        }

        // ------------------------------------------------------------------
        // Yakalanma ve ana sahneler
        // ------------------------------------------------------------------

        private IEnumerator CaughtRoutine()
        {
            _state = GameState.Beat;
            LockPlayer(true);
            _spirit.SetChase(false, 0f);
            _catches++;
            ApplyDifficulty();
            _audio.PlayCaught();

            // Bir an kararır; açıldığında yüzsüz gölge tam önünde.
            _hud.FadeTo(0.85f, 0.15f);
            yield return new WaitForSeconds(0.2f);
            Vector3 pp = PlayerPosition;
            Vector3 dir = _spirit.GroundPosition - pp;
            if (dir.sqrMagnitude < 0.01f) dir = _player.ForwardFlat;
            dir.Normalize();
            _spirit.PlaceAt(pp + dir * 1.9f, -dir);
            TeleportPlayer(pp, YawOf(dir));
            _hud.FadeTo(0.35f, 0.5f);

            if (!_beatDone[_zoneIndex])
            {
                _beatDone[_zoneIndex] = true;
                yield return PlayLines(BeatLines(_zoneIndex));
            }
            else
            {
                yield return PlayLines(new List<Line>
                {
                    new Line(RepeatFatherLines[_repeatLine % RepeatFatherLines.Length], 2.8f, true),
                    new Line(RepeatHeroLines[Mathf.Min(_catches - 1, RepeatHeroLines.Length - 1) % RepeatHeroLines.Length], 2.4f, false)
                });
                _repeatLine++;
            }

            // İtilme: gölge çöker, birkaç adım geride yeniden doğrulur; oyuncuya nefes payı kalır.
            _spirit.Sink(0.7f);
            _hud.FadeTo(0f, 0.8f);
            yield return new WaitForSeconds(0.8f);

            NightmareFatherWorld.Zone z = _zones[_zoneIndex];
            Vector3 back = PushBackPoint(z);
            _spirit.Emerge(back, PlayerPosition - back, 1.2f, true, RespawnGrace[Assist]);
            _breath = Mathf.Max(_breath, 0.6f);
            _exhausted = false;
            LockPlayer(false);
            _state = GameState.Playing;
        }

        /// <summary>Son kapıya yakalanmadan varıldıysa: ruh kapının önünde belirir, ana sahne orada geçer.</summary>
        private IEnumerator ThresholdRoutine(NightmareFatherWorld.Door exit)
        {
            _state = GameState.Beat;
            LockPlayer(true);

            if (!_beatDone[_zoneIndex])
            {
                _beatDone[_zoneIndex] = true;
                _spirit.SetHiddenImmediate();
                Vector3 at = exit.Center + exit.Inward * 1.1f;
                Vector3 pp = PlayerPosition;
                Vector3 toPlayer = pp - at;
                if (toPlayer.sqrMagnitude < 0.36f) at = pp - _player.ForwardFlat * -1.6f;
                _spirit.Emerge(at, pp - at, 0.45f, false, 0f);
                _audio.PlaySting();
                _hud.FadeTo(0.3f, 0.3f);
                Vector3 look = at - pp;
                if (look.sqrMagnitude > 0.01f) TeleportPlayer(pp, YawOf(look));
                yield return new WaitForSeconds(0.6f);
                _hud.ShowSubtitle(Inner("Önümde. Hep önümdeydi."), 2.2f);
                yield return new WaitForSeconds(2.4f);
                yield return PlayLines(BeatLines(_zoneIndex));
                _spirit.Sink(0.7f);
                yield return new WaitForSeconds(0.6f);
            }

            yield return TransitionRoutine();
        }

        private IEnumerator TransitionRoutine()
        {
            _state = GameState.Transition;
            LockPlayer(true);
            _audio.PlayPass();
            _hud.FadeTo(1f, 0.45f);
            yield return new WaitForSeconds(0.55f);
            _spirit.SetHiddenImmediate();

            int next = _zoneIndex + 1;
            if (next >= _zones.Length)
            {
                StartCoroutine(FinalRoutine());
                yield break;
            }

            EnterZone(next, false);
            yield return new WaitForSeconds(0.35f);
            _hud.FadeTo(0f, 0.8f);
            OpenExit(0);
            if (ZoneEntryLines[next] != null) _hud.ShowSubtitle(Inner(ZoneEntryLines[next]), 3.6f);
            LockPlayer(false);
            _state = GameState.Playing;

            // Ruh, arkanda kapının dibindeki gölgeden kalkar.
            yield return new WaitForSeconds(0.6f);
            if (_state == GameState.Playing && _zoneIndex == next)
            {
                NightmareFatherWorld.Zone z = _zones[next];
                _spirit.Emerge(z.Emerge, PlayerPosition - z.Emerge, 1.4f, true, RespawnGrace[Assist] + 0.5f);
            }
        }

        private List<Line> BeatLines(int zone)
        {
            List<Line> l = new List<Line>();
            switch (zone)
            {
                case NightmareFatherWorld.ZoneDivan:
                    l.Add(new Line("“Bana layık olamadın.”", 3.4f, true));
                    l.Add(new Line("“Elimden geleni yaptım, baba.”", 3f, false));
                    break;
                case NightmareFatherWorld.ZoneHarem:
                    l.Add(new Line("“Tahta layık olamadın.”", 3.2f, true));
                    l.Add(new Line(BattleReply(), 3.8f, false));
                    l.Add(new Line("“Karaca benim zamanımda ırmağın öbür yakasında beklerdi.”", 3.8f, true));
                    break;
                case NightmareFatherWorld.ZoneStable:
                    l.Add(new Line("“Halkına layık olmadın.”", 3.2f, true));
                    l.Add(new Line("“Elimden geleni yaptım! Her sabah divana oturdum, her arzuhali okudum.”", 4f, false));
                    l.Add(new Line("“Ambarın kapısını kapattırdın mı?”", 3.2f, true));
                    l.Add(new Line("“…Kapattırdım, baba.”", 2.6f, false));
                    l.Add(new Line(Inner("Bakmamıştım bile."), 2.6f, false));
                    break;
                case NightmareFatherWorld.ZoneFeast:
                    l.Add(new Line("“Ağabeyinin yerine layık olamadın.”", 3.4f, true));
                    l.Add(new Line("“Elimden… geleni yaptım. Onun yerine oturdum. Onun kılıcını taşıdım.”", 4f, false));
                    // Zehre tek değinme: olanı söyler, kimin yaptığını söylemez.
                    l.Add(new Line("“Kadehini o aldı. Sen ses etmedin.”", 3.6f, true));
                    l.Add(new Line(Inner("Etmedim. Hiç etmemiştim."), 2.8f, false));
                    break;
                default:
                    l.Add(new Line("“Olman gereken adam olamadın.”", 3.4f, true));
                    l.Add(new Line("“Elimden geleni yaptım! Daha ne yapayım, baba? Söyle, ne yapayım?”", 4f, false));
                    l.Add(new Line(Inner("Cevap vermedi. Hiç vermemişti."), 3f, false));
                    l.Add(new Line(Inner("…Ben neden kaçıyorum?"), 2.8f, false));
                    break;
            }
            return l;
        }

        private static string BattleReply()
        {
            string outcome = PlayerPrefs.GetString(BattleOutcomeKey, "");
            switch (outcome)
            {
                case "iyi":
                    return "“Elimden geleni yaptım. Karaca'yı ırmağın öbür yakasına sürdüm.”";
                case "pahali":
                    return "“Elimden geleni yaptım. Karaca'yı geri sürdüm… pahalıya da olsa.”";
                case "agir":
                    return "“Elimden geleni yaptım. Meydanda… elimden gelen buydu.”";
                default:
                    return "“Elimden geleni yaptım. Sınırı tuttum.”";
            }
        }

        private IEnumerator PlayLines(List<Line> lines)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                Line ln = lines[i];
                string text = ln.Text;
                if (ln.Father)
                {
                    _spirit.Speak();
                    _hud.AddThread(_threadSeed++);
                    text = SpeakerFather + text;
                }
                else if (!text.StartsWith("<i>"))
                {
                    text = SpeakerHero + text;
                }
                _hud.ShowSubtitle(text, ln.Seconds);
                yield return new WaitForSeconds(ln.Seconds + 0.35f);
            }
        }

        private Vector3 PushBackPoint(NightmareFatherWorld.Zone z)
        {
            Vector3 pp = PlayerPosition;
            NightmareFatherWorld.Door exit = ActiveExit;
            Vector3 toExit = exit != null ? Flat(exit.Center - pp) : Vector3.forward;
            if (toExit.sqrMagnitude < 0.01f) toExit = Vector3.forward;
            toExit.Normalize();

            // Aday noktalar: oyuncunun arkası, bölgenin köşeleri ve giriş. Kapı yönünde olmayan, ~9 m'ye en yakın olan.
            List<Vector3> c = new List<Vector3>
            {
                z.Clamp(pp - toExit * 9f, 0.6f),
                z.Clamp(pp - toExit * 7f + Vector3.Cross(Vector3.up, toExit) * 4f, 0.6f),
                z.Clamp(pp - toExit * 7f - Vector3.Cross(Vector3.up, toExit) * 4f, 0.6f),
                z.Emerge,
                new Vector3(z.Min.x + 0.8f, 0f, z.Min.z + 0.8f),
                new Vector3(z.Max.x - 0.8f, 0f, z.Min.z + 0.8f),
                new Vector3(z.Min.x + 0.8f, 0f, z.Max.z - 0.8f),
                new Vector3(z.Max.x - 0.8f, 0f, z.Max.z - 0.8f)
            };
            Vector3 best = c[0];
            float bestScore = float.MaxValue;
            for (int i = 0; i < c.Count; i++)
            {
                Vector3 d = Flat(c[i] - pp);
                float dist = d.magnitude;
                if (dist < 5f) continue;
                float toward = dist > 0.01f ? Vector3.Dot(d / dist, toExit) : 0f;
                float score = Mathf.Abs(dist - 9f) + (toward > 0.3f ? 20f : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c[i];
                }
            }
            return best;
        }

        // ------------------------------------------------------------------
        // Son: kaçacak yer kalmadı
        // ------------------------------------------------------------------

        private IEnumerator FinalRoutine()
        {
            _state = GameState.Transition;
            NightmareFatherWorld.Zone divan = _zones[NightmareFatherWorld.ZoneDivan];
            EnterZone(NightmareFatherWorld.ZoneDivan, true);
            yield return new WaitForSeconds(0.6f);
            _hud.FadeTo(0f, 1.2f);
            ObjectiveHUD.Set("Kaçacak yer kalmadı");
            _hud.ShowSubtitle(Inner("Yine divan. Kaçtığım her kapı buraya açılıyor."), 3.8f);
            LockPlayer(false);
            _state = GameState.Final;
            _finalTimer = 0f;
            _finalHints = 0;
            _confessReady = false;

            yield return new WaitForSeconds(3.2f);
            if (divan.WallShadow != null) divan.WallShadow.SetActive(false);
            _spirit.Emerge(divan.Emerge, PlayerPosition - divan.Emerge, 2.2f, false, 0f);
            _audio.SetDroneLevel(0.24f);
            yield return new WaitForSeconds(2.4f);
            _confessReady = true;
        }

        private void UpdateFinal(float dt)
        {
            _finalTimer += dt;
            if (!_confessReady)
            {
                _hud.SetPrompt(null);
                return;
            }

            // Ruh yavaşça yaklaşır; yakalamaz, önünde durur.
            Vector3 pp = PlayerPosition;
            Vector3 sp = _spirit.GroundPosition;
            Vector3 d = Flat(pp - sp);
            float dist = d.magnitude;
            if (dist > 2.6f) _spirit.WalkTo(pp - d / dist * 2.4f, 0.9f);
            else
            {
                _spirit.StopWalking();
                _spirit.FaceTowards(pp);
            }

            if (_finalHints == 0 && _finalTimer > 30f)
            {
                _finalHints = 1;
                _hud.ShowSubtitle(Inner("Ne zamandır kaçıyorum?"), 3f);
            }
            else if (_finalHints == 1 && _finalTimer > 55f)
            {
                _finalHints = 2;
                _hud.ShowSubtitle(Inner("Dur. Dön. Bak ona."), 3f);
            }

            bool facing = false;
            if (mainCamera != null && dist < 12f)
            {
                Vector3 to = _spirit.HeadPosition - mainCamera.transform.position;
                Vector3 fwd = mainCamera.transform.forward;
                to.y = 0f;
                fwd.y = 0f;
                facing = to.sqrMagnitude > 0.01f && Vector3.Dot(fwd.normalized, to.normalized) > 0.82f;
            }

            if (facing)
            {
                _hud.SetPrompt(GameInput.Hint("[E] Kaçma. Ona bak.", "[X] Kaçma. Ona bak."));
                if (GameInput.InteractPressed) StartCoroutine(ConfessionRoutine());
            }
            else
            {
                _hud.SetPrompt(null);
            }
        }

        private IEnumerator ConfessionRoutine()
        {
            _state = GameState.Confession;
            _hud.SetPrompt(null);
            LockPlayer(true);
            ObjectiveHUD.Hide();
            _spirit.StopWalking();

            Vector3 pp = PlayerPosition;
            Vector3 dir = Flat(_spirit.GroundPosition - pp);
            if (dir.sqrMagnitude < 0.01f) dir = _player.ForwardFlat;
            dir.Normalize();
            // Ruh adım adım gelir, oyuncunun önünde durur.
            _spirit.WalkTo(pp + dir * 2.3f, 0.8f);
            TeleportPlayer(pp, YawOf(dir));
            _audio.SetDroneLevel(0.16f);
            yield return new WaitForSeconds(1.6f);
            _spirit.StopWalking();
            _spirit.FaceTowards(PlayerPosition);
            _spirit.SetHeadLook(PlayerEyePosition);

            yield return PlayLines(new List<Line>
            {
                new Line("“Bana layık olamadın.”", 3.4f, true),
                new Line("“Elimden geleni yaptım, baba.”", 3.2f, false)
            });
            yield return new WaitForSeconds(1.4f);

            _hud.ShowSubtitle(SpeakerHero + "“…Ama ben bunu hiç istemedim.”", 4f);
            yield return new WaitForSeconds(4.6f);
            _hud.ShowSubtitle(SpeakerHero + "“Ne tahtı, ne kılıcı, ne mührü. Kimse bana ‘ister misin’ diye sormadı. Sen de sormadın.”", 5.4f);
            yield return new WaitForSeconds(5.8f);
            _hud.ReleaseThreads();
            _hud.ShowSubtitle(Inner("Ordu şafakta yola çıkarken içimden söylemiştim: ‘Ben istemedim ki.’ Şimdi ilk kez sesli söyledim."), 5.4f);
            yield return new WaitForSeconds(6f);

            // Baba son kez bakar. Söz yok.
            _audio.Silence();
            yield return new WaitForSeconds(3.2f);

            NightmareFatherWorld.Zone divan = _zones[NightmareFatherWorld.ZoneDivan];
            _spirit.SetHeadLook(null);
            _spirit.WalkTo(divan.ThroneFront, 0.7f);
            float t = 0f;
            while (!_spirit.ReachedWalkTarget() && t < 9f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _spirit.StopWalking();
            yield return new WaitForSeconds(0.8f);
            _spirit.SetHeadLook(PlayerEyePosition);   // omzunun üstünden son bir bakış
            yield return new WaitForSeconds(2.6f);
            _spirit.SetRimIntensity(0f);
            _spirit.Sink(3.2f);
            yield return new WaitForSeconds(3.8f);

            // Sessizlik. Taht boş, kandil sönük.
            yield return new WaitForSeconds(3f);
            _hud.FadeTo(1f, 4f);
            yield return new WaitForSeconds(5f);

            PlayerPrefs.SetInt(PrefsDone, 1);
            PlayerPrefs.SetInt(PrefsCaught, _catches);
            PlayerPrefs.Save();
            GoToFinal();
        }

        /// <summary>Kâbus bitince doğrudan final sahnesine (Eylül'ün FinalOffice'i) geçilir; hub'a asla dönülmez.</summary>
        private void GoToFinal()
        {
            if (_leaving) return;
            _leaving = true;
            string scene = FinalSceneFallback;
            string id = FinalIdFallback;
            MiniGameDefinition def = Resources.Load<MiniGameDefinition>(FinalDefResource);
            if (def != null && !string.IsNullOrEmpty(def.sceneName))
            {
                scene = def.sceneName;
                if (!string.IsNullOrEmpty(def.miniGameId)) id = def.miniGameId;
            }
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("[NightmareFather] Final sahnesi Build Settings'te yok: " + scene
                    + " — MiniGames > Build Settings'i Otomatik Senkronize Et.");
            }
            MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
        }

        // ------------------------------------------------------------------
        // Atmosfer
        // ------------------------------------------------------------------

        public void OnSpiritRegainedSight()
        {
            if (_state != GameState.Playing || _stingCooldown > 0f) return;
            _stingCooldown = 6f;
            _audio.PlaySting();
        }

        private void UpdateAmbience(float dt)
        {
            NightmareFatherWorld.Zone z = _zones[_zoneIndex];
            for (int i = 0; i < z.Lamps.Count; i++)
            {
                Light l = z.Lamps[i];
                if (l == null) continue;
                if (!_lampBase.ContainsKey(l)) _lampBase[l] = l.intensity;
                float n = Mathf.PerlinNoise(_time * 2.4f, i * 3.1f + _zoneIndex);
                l.intensity = _lampBase[l] * (0.65f + 0.5f * n);
            }
            for (int i = 0; i < z.Ropes.Count; i++)
            {
                Transform r = z.Ropes[i];
                if (r == null) continue;
                float ph = i * 1.37f;
                r.localRotation = Quaternion.Euler(4f * Mathf.Sin(_time * 0.6f + ph), 0f, 3f * Mathf.Sin(_time * 0.47f + ph * 1.3f));
            }

            float threat = 0f;
            if (_state == GameState.Playing && _spirit != null && _spirit.IsVisible)
            {
                float d = FlatDistance(_spirit.GroundPosition, PlayerPosition);
                threat = 1f - Mathf.Clamp01((d - 1.5f) / 13f);
                if (_spirit.HasSight) threat = Mathf.Max(threat, 0.3f);
            }
            else if (_state == GameState.Beat) threat = 0.8f;
            else if (_state == GameState.Final) threat = 0.35f;
            _audio.Tick(threat, dt);

            float breathVig = _exhausted ? 0.25f : Mathf.Clamp01(0.5f - _breath) * 0.4f;
            _hud.SetVignette01(0.3f + threat * 0.6f + breathVig);
        }

        private readonly Dictionary<Light, float> _lampBase = new Dictionary<Light, float>();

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
            // Işınlanma (bölge geçişi) çarpışma sayılmaz.
            if (move.sqrMagnitude > 4f)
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

        private void TeleportPlayer(Vector3 position, float yaw)
        {
            if (_player == null) return;
            position.y = 0f;
            _player.Initialize(mainCamera, position, yaw);
            _lastPlayerPos = position;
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

        private static string Inner(string text)
        {
            return "<i><color=#BFB6C8>" + text + "</color></i>";
        }

        private static float YawOf(Vector3 dir)
        {
            return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>Tab / View: geliştirici kısayolu (CLAUDE.md). Hikâye akışında kullanılmaz.</summary>
        private void LeaveGame()
        {
            if (_leaving) return;
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MiniGameSession.ReturnToHub();
        }
    }
}
