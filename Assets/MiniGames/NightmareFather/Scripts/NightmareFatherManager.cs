using System.Collections;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.NightmareFather
{
    /// <summary>
    /// Kâbus 3 — Layık (Chapter III sonu). Baba bugün meydanda düştü; bu, o gecenin rüyası. Tek mekân: babanın divanı,
    /// gece. Babanın ruhu divanda bizi arar ve kovalar; saklanma yoktur, yalnızca kaçılır (Shift: koş). Her tur kısa:
    /// ruh görürse kovalar, süre dolunca (<see cref="findAfterSeconds"/>) yerini hep bilir ve hızlanarak yetişir; tur
    /// başından <see cref="minCatchSeconds"/> geçmeden yakalamaz. Tam iki yakalanma:
    ///  1. "Bana layık olamadın." → "Elimden geleni yapıyorum, baba."
    ///  2. "Uğruna öldüğüm beyliğe layık olmadın." → (bağırır) "Hiçbir zaman bey ya da kral olmak istemedim ki!"
    /// İlkinden sonra bey kapının dibine itilir, ruh yine tahtın gölgesinden kalkar. Bağırıştan sonra baba gider (gölgesine
    /// çöker), sessizlik; karanlıktan atımız Kır gelir (2D keçe at), önümüzde durur: "Beni neden ihmal ettin?" Kararma →
    /// doğrudan FinalOffice. Hub'a hiç dönülmez (Tab yalnızca geliştirici kısayolu). Bütün sözler sol tıkla geçer (DialogueInput).
    /// </summary>
    public class NightmareFatherManager : MonoBehaviour
    {
        public const string SceneName = "NightmareFather_Scene";
        public const string MiniGameId = "nightmare_father";
        public const string PrefsDone = "ch3_nightmare_done";
        public const string PrefsCaught = "nightmare3_caught_count";

        private const string FinalDefResource = "MiniGames/FinalOffice_Def";
        private const string FinalSceneFallback = "FinalOffice_Scene";
        private const string FinalIdFallback = "final_office";

        private const int TotalCatches = 2;

        private enum GameState
        {
            Intro,
            Playing,
            Beat,
            Ending
        }

        [Header("Oyuncu")]
        public float eyeHeight = 1.6f;
        public float walkSpeed = 3.2f;
        public float sprintSpeed = 5.2f;
        public float catchDistance = 1.2f;

        [Header("Tur")]
        [Tooltip("Turun kaçıncı saniyesinde ruh oyuncunun yerini 'bilir' ve hep peşine düşer (tur başına).")]
        public float[] findAfterSeconds = { 26f, 20f };
        [Tooltip("Tur başından bu kadar saniye geçmeden yakalama olmaz (ruh yetişse de bırakır, yine kaçılabilir).")]
        public float minCatchSeconds = 12f;

        [Header("Sahne Referansları (Boşsa Otomatik Kurulur)")]
        public Camera mainCamera;

        private static readonly Color FogColor = new Color(0.075f, 0.065f, 0.13f, 1f);

        private NightmareFatherWorld _world;
        private FirstPersonController _player;
        private NightmareFatherSpirit _spirit;
        private FeltCharacterView _spiritFelt;   // babanın ruhunun 2D keçe görünümü (Baba, soluk / saydam)
        private float _spiritTalkUntil;
        private NightmareFatherHud _hud;
        private NightmareFatherAudio _audio;
        private Vector3 _lastPlayerPos;
        private const float PlayerRadius = 0.3f;
        private const float PlayerProbeHeight = 1.0f;

        private GameState _state = GameState.Intro;
        private bool _leaving;
        private float _time;
        private int _round;
        private float _roundTime;
        private bool _huntStarted;
        private bool _fragmentShown;
        private int _catches;
        private float _stingCooldown;
        private float _eye;
        private bool _camTrack;
        private Vector3? _camFixed;
        private Transform _camFollow;            // bakış takibi (atın başı); boşsa ruhun başı
        private float _shakeUntil;
        private float _shakeStrength;
        private Transform _horse;                // atımız Kır (yer tutucu kök; keçe at rig'i bunun altında)
        private FeltCharacterView _horseFelt;
        private AudioSource _hoofSource;

        private const string SpeakerFather = "<color=#9C8CD8><b>Baban</b></color> <size=26><i>(gölge)</i></size>\n";
        private const string SpeakerHero = "<color=#F2D27A><b>Bey</b></color>\n";
        private const string SpeakerHeroShout = "<color=#F2D27A><b>Bey</b></color> <size=26><i>(bağırır)</i></size>\n";
        private const string SpeakerHorse = "<color=#E6E1D6><b>Kır</b></color> <size=26><i>(atın)</i></size>\n";

        private static readonly string[] CatchFatherLines =
        {
            "“Bana layık olamadın.”",
            "“Uğruna öldüğüm beyliğe layık olmadın.”"
        };

        private const string HeroAnswer = "“Elimden geleni yapıyorum, baba.”";
        private const string HeroShout = "<size=135%><b>“Hiçbir zaman bey ya da kral olmak istemedim ki!”</b></size>";
        private const string HorseLine = "“Beni neden ihmal ettin?”";

        // Ararken tek bir söz (tur başına).
        private static readonly string[] SearchFragments =
        {
            "“Neredesin, oğul?”",
            "“Kaçma benden.”"
        };

        // Turun başında iç ses (ilk tur girişte).
        private static readonly string[] RoundStartInner =
        {
            null,
            "Yine kapının dibindeyim. Kaç."
        };

        // ------------------------------------------------------------------
        // Ruhun okuduğu oyuncu bilgileri
        // ------------------------------------------------------------------

        public Vector3 PlayerPosition => _player != null ? Ground(_player.transform.position) : Vector3.zero;

        public Vector3 PlayerEyePosition => mainCamera != null
            ? mainCamera.transform.position
            : PlayerPosition + Vector3.up * eyeHeight;

        /// <summary>Saklanma kaldırıldı (2026-12-05): oyuncu hiçbir yere saklanamaz, her zaman null. Ruhun AI'ı bunu okur.</summary>
        public NightmareFatherWorld.HideSpot PlayerHideSpot => null;

        public bool PlayerRunning => _state == GameState.Playing
                                     && GameInput.SprintHeld && GameInput.Move.sqrMagnitude > 0.01f;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Start()
        {
            _world = NightmareFatherWorld.Build(transform);
            ConfigureAtmosphere();
            SetupCamera();
            SetupPlayer();

            _spirit = NightmareFatherSpirit.Create(this, _world, transform);
            AttachSpiritFelt();

            _audio = gameObject.AddComponent<NightmareFatherAudio>();
            _audio.Build();

            _hud = new NightmareFatherHud();
            _hud.Build();
            _hud.SetFadeImmediate(1f);

            MissionBriefing.Show(
                "KÂBUS — LAYIK",
                "Gece. Babanın divanı. Ruhu seni arıyor.",
                new[]
                {
                    "Saklanacak yer yok. Kaç: sütunların, minderlerin, tahtın çevresinden dolan.",
                    "Adımları yaklaştıkça yükselir; elindeki kandilin soğuk ışığı duvarlarda gezer.",
                    "Seni görürse kovalar. Görüş hattını kes; ama er geç yetişir.",
                    "Yakalanmak oyunun sonu değil. Dinle."
                },
                GameInput.Hint(
                    "Yürü: WASD  •  Bak: Fare  •  Koş: Shift  •  Sözü geç: Sol tık  •  Çıkış: Tab",
                    "Yürü: Sol çubuk  •  Bak: Sağ çubuk  •  Koş: L3 / B  •  Çıkış: View"));

            LockCursor();
            StartCoroutine(IntroRoutine());
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>
        /// Okunaklı gece: üç tonlu mor-lacivert ortam (karaya yakın değil), açık ama hafif sis, soğuk ay dolgusu
        /// (gölgesiz yönlü ışık). Asıl ay huzmeleri, kubbe ışığı ve kandiller dünyada (<see cref="NightmareFatherWorld"/>).
        /// </summary>
        private void ConfigureAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 9f;
            RenderSettings.fogEndDistance = 52f;
            LocationAtmosphere.SetAmbient(new Color(0.15f, 0.14f, 0.25f), 1.35f, 0.45f);
            RenderSettings.reflectionIntensity = 0.3f;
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
                GameObject moonGo = new GameObject("NF_MoonFill");
                moon = moonGo.AddComponent<Light>();
                moon.type = LightType.Directional;
            }
            moon.color = new Color(0.50f, 0.56f, 0.92f, 1f);
            moon.intensity = 0.22f;
            moon.shadows = LightShadows.None;
            moon.transform.rotation = Quaternion.LookRotation((-_world.Right * 0.8f + Vector3.down * 0.6f).normalized, Vector3.up);
            RenderSettings.sun = moon;

            // Keçe: lifler karanlıkta da seçilsin diye ortam biraz kalkar (mor-lacivert kâbus tonu korunur), gölgeler yumuşak,
            // yansıma neredeyse yok; sis keçe kömür-mor (saf siyah değil).
            NightmareFatherFeltSky.WarmAmbient(0.04f, 1.22f);
            RenderSettings.fogColor = new Color(0.095f, 0.085f, 0.15f, 1f);
            FeltWorld.SoftenLights(0.5f, 0.08f);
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
            mainCamera.farClipPlane = 80f;
            mainCamera.fieldOfView = 70f;
            UnityEngine.Rendering.Volume post = LocationAtmosphere.ApplyPostFx(mainCamera, new LocationAtmosphere.PostFx
            {
                Bloom = 0.65f, BloomThreshold = 0.95f, Vignette = 0.22f, Exposure = 0.45f,
                Contrast = 8f, Saturation = -12f, Tint = new Color(0.9f, 0.92f, 1f, 1f)
            });
            // keçe kâbus: kontrast düşük (lifler sertleşmesin), doygunluk kısık, kalın vinyet, kandil/ruh ışığı hafif parlar
            NightmareFatherFeltSky.TunePost(post, -10f, 4f, 0.32f, 0.42f, 0.95f);
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color(0.075f, 0.068f, 0.125f, 1f);
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("NF_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _eye = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = FirstPersonController.StoryJumpVelocity;
            _player.worldBoundaryRadius = 1000f;
            TeleportPlayer(_world.PlayerStart, YawOf(_world.Forward));
            LockPlayer(true);
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------

        private IEnumerator IntroRoutine()
        {
            _state = GameState.Intro;
            ObjectiveHUD.Hide();
            ObjectiveMarker.Hide();   // kaçış: kaçılacak fiziksel hedef yok, işaretçi gösterilmez
            _world.SetWallShadow(1f, 0f);
            _audio.SetDroneLevel(0.3f);
            _hud.FadeTo(0f, 2.5f);
            yield return new WaitForSeconds(1.8f);

            yield return Say(Inner("Divan. Gece. Babamın tahtı boş."), 3.2f);
            yield return Say(Inner("Bugün meydanda düştü. Mezarının toprağı daha kurumadı."), 4f);
            yield return Say(Inner("Tahtın ardında bir gölge. Kavuklu, dimdik. Yüzü yok."), 3.6f);

            // Gölge duvardan kopar: tahtın önünde yerden doğrulur.
            _world.SetWallShadow(0f, 1.6f);
            _audio.PlaySting();
            _spirit.Emerge(_world.SpiritRise, PlayerPosition - _world.SpiritRise, 1.6f, false, 0f);
            yield return new WaitForSeconds(1.5f);
            yield return Say(SpeakerFather + "“Oğul.”", 2.4f, true);

            _hud.ShowSubtitle(Inner("Kaç."), 2.4f);
            ObjectiveHUD.Show();
            ObjectiveHUD.Set("Kaç.");
            StartRound(0);
            _spirit.BeginSearch(1.2f);
        }

        private void StartRound(int round)
        {
            _round = round;
            _roundTime = 0f;
            _huntStarted = false;
            _fragmentShown = false;
            LockPlayer(false);
            _state = GameState.Playing;
        }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_leaving) return;
            float dt = Time.deltaTime;
            _time += dt;
            if (_spiritFelt != null) _spiritFelt.SetTalking(Time.time < _spiritTalkUntil);
            _stingCooldown -= dt;
            bool briefingBlocks = MissionBriefing.BlocksInput;

            if (!briefingBlocks && GameInput.ExitPressed)
            {
                LeaveGame();
                return;
            }

            if (_state == GameState.Playing && !briefingBlocks) UpdatePlaying(dt);
            else _hud.SetPrompt(null);

            UpdateEye(dt);
            UpdateAmbience(dt);
            _world.Tick(_time, dt);
            // Say dışında gösterilen serbest altyazılar ("Saklan.", tur başı iç sesi, babanın arama sözleri): sol tık söndürür.
            if (!_sayActive && _hud.SubtitleVisible && DialogueInput.TryConsumeAdvance()) _hud.HideSubtitle();
            _hud.Tick(dt);
        }

        private void LateUpdate()
        {
            ResolvePlayerCollision();

            if (_camTrack && mainCamera != null && _spirit != null)
            {
                Vector3 target = _camFixed ?? (_camFollow != null
                    ? _camFollow.position
                    : _spirit.HeadPosition + Vector3.down * 0.15f);
                Vector3 d = target - mainCamera.transform.position;
                if (d.sqrMagnitude > 0.001f)
                {
                    Quaternion want = Quaternion.LookRotation(d.normalized, Vector3.up);
                    mainCamera.transform.rotation = Quaternion.Slerp(mainCamera.transform.rotation, want,
                        1f - Mathf.Exp(-Time.deltaTime * 4f));
                }
            }

            // Bağırış anında kısa, sönümlenen kamera sarsıntısı.
            if (mainCamera != null && Time.time < _shakeUntil)
            {
                float k = Mathf.Clamp01((_shakeUntil - Time.time) / 0.6f) * _shakeStrength;
                float pitch = (Mathf.PerlinNoise(Time.time * 28f, 1.7f) - 0.5f) * 2f * k;
                float yaw = (Mathf.PerlinNoise(4.3f, Time.time * 28f) - 0.5f) * 2f * k;
                mainCamera.transform.rotation *= Quaternion.Euler(pitch, yaw, 0f);
            }
        }

        private void UpdatePlaying(float dt)
        {
            _roundTime += dt;

            if (!_huntStarted && _roundTime >= findAfterSeconds[Mathf.Clamp(_round, 0, findAfterSeconds.Length - 1)])
            {
                _huntStarted = true;
                _spirit.BeginHunt();
                _audio.PlaySting();
            }

            if (!_fragmentShown && _roundTime >= 13f && _spirit.IsVisible && !_spirit.IsChasing)
            {
                _fragmentShown = true;
                _spirit.Speak();
                _spiritTalkUntil = Time.time + 3f;
                _hud.ShowSubtitle(SpeakerFather + SearchFragments[Mathf.Clamp(_round, 0, SearchFragments.Length - 1)], 3f);
            }

            // Yakalanma: tur başından minCatchSeconds geçmeden olmaz (ruh hemen yetişse bile kaçmaya fırsat kalsın).
            if (_spirit.IsActive && _roundTime >= minCatchSeconds
                && FlatDistance(_spirit.GroundPosition, PlayerPosition) <= catchDistance)
            {
                StartCoroutine(CatchRoutine());
            }
        }

        /// <summary>Göz yüksekliği: zemin (taht basamakları) + boy.</summary>
        private void UpdateEye(float dt)
        {
            if (_player == null) return;
            float target = eyeHeight + _world.FloorHeight(PlayerPosition);
            _eye = Mathf.MoveTowards(_eye, target, dt * 2.4f);
            _player.eyeHeight = _eye;
        }

        // ------------------------------------------------------------------
        // Yakalanma
        // ------------------------------------------------------------------

        private IEnumerator CatchRoutine()
        {
            _state = GameState.Beat;
            _hud.SetPrompt(null);
            _hud.HideSubtitle();
            int index = Mathf.Clamp(_catches, 0, TotalCatches - 1);
            _catches++;

            LockPlayer(true);
            _audio.PlayCaught();
            _hud.SetFadeImmediate(0.75f);
            _hud.FadeTo(0.12f, 0.5f);

            // Bey ayakta, ruh tam önünde.
            Vector3 pp = PlayerPosition;
            Vector3 dir = Flat(_spirit.GroundPosition - pp);
            if (dir.sqrMagnitude < 0.01f) dir = _player.ForwardFlat;
            dir.Normalize();
            _eye = eyeHeight + _world.FloorHeight(pp);
            _player.eyeHeight = _eye;
            TeleportPlayer(pp, YawOf(dir));
            _spirit.PlaceAt(pp + dir * 1.55f, -dir);
            _spirit.Confront(PlayerPosition);
            _spirit.SetHeadLook(PlayerEyePosition);
            _camFixed = null;
            _camTrack = true;

            yield return new WaitForSeconds(0.8f);
            yield return Say(SpeakerFather + CatchFatherLines[index], 3.4f, true);

            if (_catches < TotalCatches)
            {
                yield return Say(SpeakerHero + HeroAnswer, 3.2f);
                _hud.HideSubtitle();
                yield return ReleaseRoutine();
            }
            else
            {
                yield return ShoutRoutine();
                yield return EndingRoutine();
            }
        }

        /// <summary>
        /// İkinci yakalanış: bey artık cevap vermez, bağırır. Büyük / kalın altyazı, kısa kamera sarsıntısı, ekranda kısa
        /// karartı-parlama ve ses vurgusu; ruh üstüne eğilmeyi bırakır.
        /// </summary>
        private IEnumerator ShoutRoutine()
        {
            _audio.PlayShout();
            _shakeStrength = 1.4f;
            _shakeUntil = Time.time + 0.6f;
            _hud.SetFadeImmediate(0.35f);   // kısa bir karartı-parlama: söz ekrana çarpsın
            _hud.FadeTo(0f, 0.5f);
            _spirit.SetLoom(false);
            yield return Say(SpeakerHeroShout + HeroShout, 3.6f);
            _hud.HideSubtitle();
        }

        /// <summary>Bey kapının dibine itilir; ruh yine tahtın gölgesinden kalkar ve aramaya başlar.</summary>
        private IEnumerator ReleaseRoutine()
        {
            _audio.PlayPass();
            _hud.FadeTo(1f, 0.8f);
            yield return new WaitForSeconds(0.9f);

            _camTrack = false;
            _spirit.SetHiddenImmediate();
            _eye = eyeHeight;
            _player.eyeHeight = _eye;
            TeleportPlayer(_world.PlayerStart, YawOf(_world.Forward));
            _world.SetWallShadow(1f, 0f);
            yield return new WaitForSeconds(0.6f);

            int next = _round + 1;
            _hud.FadeTo(0f, 1.2f);
            string inner = RoundStartInner[Mathf.Clamp(next, 0, RoundStartInner.Length - 1)];
            if (inner != null) _hud.ShowSubtitle(Inner(inner), 2.8f);
            StartRound(next);

            yield return new WaitForSeconds(1.2f);
            if (_state != GameState.Playing) yield break;
            _world.SetWallShadow(0f, 1.6f);
            _spirit.Emerge(_world.SpiritRise, PlayerPosition - _world.SpiritRise, 1.6f, true, 2.6f);
        }

        // ------------------------------------------------------------------
        // Son: baba gider, sessizlik, atımız Kır gelir ("Beni neden ihmal ettin?"), kararma → Final
        // ------------------------------------------------------------------

        private IEnumerator EndingRoutine()
        {
            _state = GameState.Ending;
            ObjectiveHUD.Hide();
            _hud.SetPrompt(null);

            // Baba gider: bir an daha bakar, sonra duvardaki gölgesine çöker ve gölge de silinir.
            _spirit.SetHeadLook(null);
            _world.SetWallShadow(1f, 1.6f);
            _audio.PlayPass();
            _spirit.Sink(2.4f);
            yield return new WaitForSeconds(2.6f);
            _camTrack = false;
            _world.SetWallShadow(0f, 2.2f);
            _audio.Silence();
            yield return new WaitForSeconds(1.6f);

            // Sessizlik. Sonra karanlıktan, babanın gittiği yerden atımız gelir.
            Vector3 pp = PlayerPosition;
            Vector3 look = _player != null ? _player.ForwardFlat : _world.Forward;
            if (look.sqrMagnitude < 0.01f) look = _world.Forward;
            look.Normalize();
            Vector3 stop = Ground(_world.ClampInside(pp + look * 2.3f, 0.8f));
            Vector3 from = Ground(_world.ClampInside(pp + look * 9f, 0.8f));
            if (FlatDistance(from, stop) < 3f) from = Ground(_world.ClampInside(stop + look * 6f, 0.8f));
            SpawnHorse(from, stop);
            _camFollow = _horse != null ? _horse.Find("Look") : null;
            _camTrack = true;

            yield return HorseWalkRoutine(from, stop, 1.15f);
            if (_horseFelt != null) _horseFelt.PlayAnimal(FeltAnimalMode.Idle);
            yield return new WaitForSeconds(0.6f);

            yield return Say(SpeakerHorse + HorseLine, 3.8f);
            _hud.HideSubtitle();
            yield return new WaitForSeconds(1.2f);

            _hud.FadeTo(1f, 2.4f);
            yield return new WaitForSeconds(2.8f);

            PlayerPrefs.SetInt(PrefsDone, 1);
            PlayerPrefs.SetInt(PrefsCaught, _catches);   // = 2
            PlayerPrefs.Save();
            GoToFinal();
        }

        /// <summary>
        /// Atımız Kır (Chapter I'de ahırdaki kır tay; yetişkinlikte kahramanın kendi atı — docs/senaryo-yetiskinlik.md):
        /// boş bir yer tutucu köke kameraya dönen 2D keçe at (At3, beyaz-kır) takılır. Kök yürüdükçe rig kendiliğinden
        /// yürüme hareketini oynar, başı gidiş yönüne aynalanır. Rüya olduğu için hafif soluk ve yarı saydam belirir.
        /// </summary>
        private void SpawnHorse(Vector3 from, Vector3 stop)
        {
            GameObject go = new GameObject("NF_Horse_Kir");
            go.transform.SetParent(transform, false);
            go.transform.position = from;
            Vector3 dir = Flat(stop - from);
            if (dir.sqrMagnitude > 0.0001f) go.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            _horse = go.transform;
            Transform lookAt = new GameObject("Look").transform;   // kamera atın başına (göz hizasının biraz altı) bakar
            lookAt.SetParent(_horse, false);
            lookAt.localPosition = new Vector3(0f, 1.45f, 0f);
            _horseFelt = FeltCharacters.AttachAnimal(_horse, FeltCharacterId.At3, 2.15f);
            if (_horseFelt != null)
            {
                _horseFelt.SetTint(new Color(0.86f, 0.88f, 1f));
                _horseFelt.SetBrightness(0.7f);
                _horseFelt.SetAlpha(0f);
            }
            _hoofSource = NightmareFatherAudio.Add3DSource(go, 1.5f, 22f, 0.8f);
        }

        /// <summary>At yavaşça yürüyerek gelir (belirerek), hedefte durur. Toynak sesi adım başına.</summary>
        private IEnumerator HorseWalkRoutine(Vector3 from, Vector3 stop, float speed)
        {
            if (_horse == null) yield break;
            float dist = FlatDistance(from, stop);
            float duration = Mathf.Clamp(dist / Mathf.Max(0.1f, speed), 2f, 9f);
            float t = 0f;
            float stepAccum = 0f;
            Vector3 last = from;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                float eased = 1f - (1f - k) * (1f - k);   // sona doğru yavaşlar
                Vector3 p = Vector3.Lerp(from, stop, eased);
                p.y = (_world != null ? _world.GroundY + _world.FloorHeight(p) : p.y);
                _horse.position = p;
                if (_horseFelt != null) _horseFelt.SetAlpha(Mathf.Clamp01(t / 1.6f) * 0.92f);

                stepAccum += FlatDistance(p, last);
                last = p;
                if (stepAccum > 0.7f && _hoofSource != null)
                {
                    stepAccum = 0f;
                    _hoofSource.pitch = Random.Range(1.35f, 1.5f);
                    _hoofSource.PlayOneShot(NightmareFatherAudio.StepClip, 0.7f);
                }
                yield return null;
            }
            _horse.position = stop;
            if (_horseFelt != null) _horseFelt.SetAlpha(0.92f);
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
            if (Application.CanStreamedLevelBeLoaded(scene))
            {
                MiniGameSession.EnterMiniGame(scene, id, MiniGameSession.ReturnSceneName,
                    MiniGameSession.SavedReturnPosition, MiniGameSession.SavedReturnYaw);
                return;
            }

            // Sahne Build Settings'te yoksa EnterMiniGame yalnızca uyarı yazıp hiçbir şey yapmaz: ekran kararmış halde
            // kalırdı. Editörde sahneyi yolundan yine de aç; build'de açık bir hata yaz ve kararmayı geri aç.
            Debug.LogError("[NightmareFather] Final sahnesi Build Settings'te yok: " + scene
                + " — MiniGames > Build Settings'i Otomatik Senkronize Et.");
#if UNITY_EDITOR
            string[] guids = UnityEditor.AssetDatabase.FindAssets(scene + " t:Scene");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                if (System.IO.Path.GetFileNameWithoutExtension(path) != scene) continue;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path,
                    new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
                return;
            }
#endif
            _leaving = false;
            if (_hud != null) _hud.FadeTo(0f, 0.8f);
        }

        // ------------------------------------------------------------------
        // Söz, atmosfer
        // ------------------------------------------------------------------

        private bool _sayActive; // Say bir satırı bekliyor (tığı o tüketir; serbest altyazı geçişi beklemede)

        /// <summary>Altyazıyı gösterir ve süre kadar bekler (sol tık geçirir).</summary>
        private IEnumerator Say(string text, float seconds, bool father = false)
        {
            if (father) _spirit.Speak();
            if (father) _spiritTalkUntil = Time.time + seconds;
            _hud.ShowSubtitle(text, seconds + 0.3f);
            _sayActive = true;
            float shown = Time.time;
            yield return DialogueInput.Wait(seconds);
            _sayActive = false;
            if (Time.time - shown < seconds - 0.05f) _hud.HideSubtitle(); // tıkla geçilen satır ekranda asılı kalmasın
            if (father) _spiritTalkUntil = 0f;   // satır geçilince jest de biter
        }

        /// <summary>
        /// Babanın ruhuna 2D keçe Baba takar: 3D yer tutucunun "Body"si (kaftan, yüzsüz baş, kavuk) gizlenir, eldeki soğuk
        /// kandil (ışığı ruhun yaklaştığını haber verir) görünür kalır. Rig Body'nin çocuğu: Body gizlenince (ruh yere
        /// çökünce) rig de gizlenir; kök ölçeği yerden doğrulmayı / yakalarken büyümeyi aynen uygular. Ruh olduğu için
        /// gece salonunda soluk, saydam ve soğuk tonlu.
        /// </summary>
        private void AttachSpiritFelt()
        {
            if (_spirit == null) return;
            Transform body = _spirit.transform.Find("Body");
            if (body == null) return;
            // Ruh gizli başlar (kök ölçeği y ≈ 0): rig doğru boyda kurulsun diye kurulum anında ölçek 1 alınır.
            Transform root = _spirit.transform;
            Vector3 saved = root.localScale;
            root.localScale = Vector3.one;
            _spiritFelt = FeltCharacters.Attach(body, FeltCharacterId.Baba, 2.6f, 0f, true, body.Find("HandLamp"));
            root.localScale = saved;
            if (_spiritFelt == null) return;
            _spiritFelt.SetTint(new Color(0.78f, 0.84f, 1f));
            _spiritFelt.SetBrightness(0.45f);
            _spiritFelt.SetAlpha(0.72f);
        }

        /// <summary>Ruh seni ilk gördüğü anda kısa bir sızı (sık tekrarlanmaz).</summary>
        public void OnSpiritSpotted()
        {
            if (_state != GameState.Playing || _stingCooldown > 0f) return;
            _stingCooldown = 6f;
            _audio.PlaySting();
        }

        private void UpdateAmbience(float dt)
        {
            float threat = 0f;
            if (_state == GameState.Playing && _spirit != null && _spirit.IsVisible)
            {
                float d = FlatDistance(_spirit.GroundPosition, PlayerPosition);
                threat = 1f - Mathf.Clamp01((d - 1.5f) / 14f);
                if (_spirit.IsChasing) threat = Mathf.Max(threat, 0.5f);
            }
            else if (_state == GameState.Beat)
            {
                threat = 0.8f;
            }
            _audio.Tick(threat, dt);
            _hud.SetVignette01(0.2f + threat * 0.5f);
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
            if (move.sqrMagnitude < 0.0000001f || move.sqrMagnitude > 4f)
            {
                _lastPlayerPos = cur;
                return;
            }

            // Yoklama, durulan basamağın üstünden: basamaklar takılmaz, taht ve sütunlar takılır.
            // Zıplarken yoklama yükselmesin (minder/sütun dibi zıplayarak aşılmasın): zemin seviyesine sabit.
            float probeY = _world.GroundY + _world.FloorHeight(cur) + PlayerProbeHeight;
            Vector3 pos = _lastPlayerPos;
            Vector3 remaining = move;
            for (int iter = 0; iter < 3; iter++)
            {
                float len = remaining.magnitude;
                if (len < 0.0001f) break;
                Vector3 dir = remaining / len;
                Vector3 origin = new Vector3(pos.x, probeY, pos.z);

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
            // Son güvence: salon dışına (duvar/kapı aralığı/zıplayarak) sızılamaz.
            resolved = _world.ClampInside(resolved, 0.45f);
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
            position.y = _world != null ? _world.GroundY : 0f;
            _player.Initialize(mainCamera, position, yaw);
            _lastPlayerPos = position;
        }

        private void LockPlayer(bool locked)
        {
            if (_player == null) return;
            _player.SetInputLocked(locked);
            LockCursor();   // kilitli ara sahnelerde de imleç görünmesin
        }

        private static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private static string Inner(string text)
        {
            return "<i><color=#BFB6C8>" + text + "</color></i>";
        }

        private static float YawOf(Vector3 dir)
        {
            return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }

        private Vector3 Ground(Vector3 v)
        {
            v.y = _world != null ? _world.GroundY : 0f;
            return v;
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
