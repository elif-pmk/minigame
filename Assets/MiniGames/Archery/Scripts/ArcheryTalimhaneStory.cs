using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using TMPro;
using UnityEngine;

namespace MiniGames.Archery
{
    /// <summary>
    /// Okçuluk İdmanı — Talimhane sunumu. Hem hub'dan (portal) hem hikâyeden açılışta kullanılır:
    /// hub modunda (<see cref="IsStory"/> false) yalnızca mekân + hedef yerleşimi + kuşluk ışığı kurulur (ağabey, yürüyüş ve
    /// altyazı yorumları yok; mekân yüklenemezse bileşen kaldırılır ve Elif'in arenası kullanılır).
    /// Hikâye modunda (Chapter II, PlayerPrefs "story_chain" = "ch2"):
    /// Elif'in ilkel küp arenası yerine Blender'da üretilmiş "Talimhane" mekânını yükler, Elif'in hedef tahtasını
    /// Talimhane'nin ilk hedef sehpasının yerine koyar (mekândaki sehpa gizlenir), oyuncu saray bahçesinden gelip güney
    /// kapısının içinden (MK_PlayerSpawn) atış çizgisine (MK_ArcheryStand) yürür (<see cref="WalkInRoutine"/>), sabah ışığı + LocationAtmosphere ortamını kurar ve ağabeyi yanda izlettirir (kısa altyazılarla yorum yapar).
    /// Puanlama ve kasıtlı ıskalama Elif'in yöneticisinde aynen kalır; bu sınıf yalnızca küçük kancalarla çağrılır.
    /// Mekân yüklenemezse <see cref="UsesLocation"/> false olur: Elif'in arenası kurulur, ağabey yine yanda durur.
    /// Not: FBX eksen dönüşümüne güvenilmez; Talimhane ekseni MK_DuelPlayer / MK_DuelOpponent / MK_ArcheryStand
    /// işaretçilerinden çıkarılır ve Talimhane.py'deki Blender koordinatları <see cref="B"/> ile Unity'ye çevrilir.
    /// </summary>
    public class ArcheryTalimhaneStory : MonoBehaviour
    {
        public const string LocationName = "Talimhane";

        // Talimhane.py (Blender metre): hedef sehpaları, atış yeri, düello halkası
        private static readonly Vector2 BlenderStand = new Vector2(-15.0f, -7.0f);
        private static readonly Vector2 BlenderTarget1 = new Vector2(-3.0f, -8.6f);
        private static readonly Vector2 BlenderRingPlayer = new Vector2(-1.5f, 0f);
        private static readonly Vector2 BlenderBrotherWatch = new Vector2(-11.0f, -5.9f);

        private const string Speaker = "<color=#F2CF7A><b>Ağabeyin:</b></color> ";

        public bool UsesLocation { get; private set; }

        /// <summary>Hikâye zincirinden mi gelindi (ağabey, yürüyüş, yorumlar). Hub'da false.</summary>
        public bool IsStory { get; private set; } = true;

        private ArcheryMiniGameManager _manager;
        private Vector3 _origin;
        private Vector3 _right = Vector3.right;
        private Vector3 _fwd = Vector3.forward;
        private float _scale = 1f;

        private Vector3 _standPos;
        private Vector3 _targetPos;
        private ArcheryStoryBrother _brother;
        private FeltCharacterView _brotherFelt;   // ağabeyin 2D keçe görünümü (Abi2)
        private Camera _cam;

        // Altyazı
        private CanvasGroup _subGroup;
        private TextMeshProUGUI _subText;
        private float _subTimer;
        private readonly Queue<string> _subQueue = new Queue<string>();

        // Bahçeden (abinin kapısından) gelip güney kapısından giriş: atış yerine yürüyüş
        private static readonly Vector2 BlenderPlayerSpawn = new Vector2(0f, -9.8f);   // MK_PlayerSpawn, güney kapının içi
        private Vector3 _shootCamPos;
        private Quaternion _shootCamRot = Quaternion.identity;
        private FirstPersonController _walker;
        private Vector3 _lastWalkPos;
        private const float WalkerRadius = 0.3f;
        private const float WalkerProbeHeight = 0.9f;
        private Transform _locRoot;                 // yalnızca mekânın kendi collider'ları yürüyüşü engeller
        private Vector3 _spawnMarkerPos;
        private bool _hasSpawnMarker;
        private bool _walkerGhost;                  // takılma koruması: çarpışma çözümü kapatıldı
        private float _stuckTime;

        /// <summary>Yürüyüş sırasında Tab ile hub'a dönüldüyse true (yönetici turu başlatmaz).</summary>
        public bool LeftDuringWalk { get; private set; }

        private int _roundsStarted;
        private int _missStreak;
        private readonly Dictionary<string, int> _lineCursor = new Dictionary<string, int>();

        // ------------------------------------------------------------------
        // Kurulum (yöneticinin Start'ından)
        // ------------------------------------------------------------------
        public static ArcheryTalimhaneStory Create(ArcheryMiniGameManager manager)
        {
            return Create(manager, true);
        }

        /// <summary>storyMode false: hub sunumu (yalnızca mekân, hedef ve ışık).</summary>
        public static ArcheryTalimhaneStory Create(ArcheryMiniGameManager manager, bool storyMode)
        {
            ArcheryTalimhaneStory story = manager.gameObject.AddComponent<ArcheryTalimhaneStory>();
            story._manager = manager;
            story.IsStory = storyMode;
            story.Build();
            return story;
        }

        /// <summary>Blender koordinatını (x doğu, y kuzey, z yukarı; metre) Unity dünya konumuna çevirir.</summary>
        public Vector3 B(float x, float y, float z = 0f)
        {
            return _origin + _right * (x * _scale) + _fwd * (y * _scale) + Vector3.up * (z * _scale);
        }

        private Vector3 B(Vector2 p)
        {
            return B(p.x, p.y);
        }

        private void Build()
        {
            UsesLocation = TryLoadLocation();
            if (!UsesLocation && !IsStory) return;   // hub + mekân yok: yönetici bileşeni kaldırır, Elif'in arenası kurulur
            SetupLighting();

            if (UsesLocation)
            {
                _standPos = B(BlenderStand);
                _targetPos = B(BlenderTarget1);
                PlaceElifTarget();
                if (IsStory)
                {
                    Vector3 watch = B(BlenderBrotherWatch);
                    _brother = ArcheryStoryBrother.Create(transform, watch, _standPos);
                }
            }
            else
            {
                // Elif'in arenası: hedef (0,0,0), atış çizgisi z = -targetDistance. Ağabey çizginin önünde, solda.
                float d = _manager.targetDistance;
                _standPos = new Vector3(0f, 0f, -d);
                _targetPos = Vector3.zero;
                _brother = ArcheryStoryBrother.Create(transform, new Vector3(-2.9f, 0f, -d + 3.6f), _standPos);
            }
            AttachBrotherFelt();
        }

        /// <summary>Ağabeyin (Ch II'deki küçük abi, büyümüş hâli) 3D yer tutucusuna 2D keçe rig'i takar.</summary>
        private void AttachBrotherFelt()
        {
            if (_brother == null) return;
            // yer tutucu ~1.85 m (ölçek 1.03, börk dahil); kuşluk ışığı → tam parlaklık
            _brotherFelt = FeltCharacters.Attach(_brother.transform, FeltCharacterId.Abi2, 1.85f);
        }

        private bool TryLoadLocation()
        {
            LoadedLocation loc = LocationLoader.Load(LocationName);
            if (loc == null || loc.Root == null) return false;

            Transform a = loc.Marker("DuelPlayer");
            Transform b = loc.Marker("DuelOpponent");
            Transform stand = loc.Marker("ArcheryStand");
            if (a == null || b == null || stand == null)
            {
                Destroy(loc.Root);
                return false;
            }

            Vector3 axis = b.position - a.position;
            axis.y = 0f;
            if (axis.sqrMagnitude < 0.25f)
            {
                Destroy(loc.Root);
                return false;
            }
            _scale = axis.magnitude / 3.0f;                       // Blender: DuelPlayer x=-1.5, DuelOpponent x=+1.5
            _right = axis.normalized;                              // Blender +X (doğu)
            _origin = (a.position + b.position) * 0.5f;            // Blender (0, 0)
            _origin.y = a.position.y;
            _fwd = Vector3.Cross(_right, Vector3.up);
            if (Vector3.Dot(stand.position - _origin, _fwd) > 0f) _fwd = -_fwd;   // atış yeri Blender y=-7 (güney)
            _fwd.Normalize();

            // Elif'in tahtası ilk sehpanın yerine geçer; mekândaki sehpa gizlenir (diğer ikisi dekor olarak kalır).
            Transform t1 = loc.Find("ArcheryTarget_01");
            if (t1 != null) t1.gameObject.SetActive(false);

            _locRoot = loc.Root.transform;
            Transform spawnMk = loc.Marker("PlayerSpawn");
            _hasSpawnMarker = spawnMk != null;
            if (_hasSpawnMarker) _spawnMarkerPos = spawnMk.position;
            return true;
        }

        private void PlaceElifTarget()
        {
            ArcheryTarget target = _manager.target;
            if (target == null) target = FindAnyObjectByType<ArcheryTarget>();
            if (target == null)
            {
                GameObject go = new GameObject("ArcheryTarget");
                go.transform.SetParent(_manager.transform, false);
                target = go.AddComponent<ArcheryTarget>();
            }

            // Tahta yerel -Z'ye (atıcıya) bakar: ileri yönü atış yerinden hedefe doğru.
            Vector3 dir = _targetPos - _standPos;
            dir.y = 0f;
            target.transform.position = _targetPos;
            target.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            _manager.target = target;
        }

        /// <summary>Hikâye gün saati (Chapter II): Okçuluk kuşlukta, Kılıç öğleye doğru (StoryTimeOfDay).</summary>
        public const StoryTimeOfDay.Stage TimeOfDay = StoryTimeOfDay.Stage.MidMorning;

        private void SetupLighting()
        {
            // kuşluk (sabahın ortası): güneş (pusula: Talimhane'de _fwd = Blender kuzey), serin gökyüzü dolgusu, hafif pus.
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);
            RenderSettings.reflectionIntensity = 0.55f;

            Light sun = null;
            Light[] all = FindObjectsByType<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].type != LightType.Directional) continue;
                if (sun == null) sun = all[i];
                else all[i].enabled = false;
            }
            if (sun == null)
            {
                GameObject sunGo = new GameObject("Talimhane_Sun");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            StoryTimeOfDay.Apply(sun, tod, StoryTimeOfDay.YawOf(_fwd));
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;

            GameObject fillGo = new GameObject("Talimhane_Fill");
            fillGo.transform.SetParent(transform, false);
            Vector3 fillDir = -((_fwd * 0.6f + _right * 0.8f).normalized * 0.8f + Vector3.up * 0.6f);
            fillGo.transform.rotation = Quaternion.LookRotation(fillDir, Vector3.up);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            StoryTimeOfDay.ApplyFill(fill, tod);
            fill.shadows = LightShadows.None;
        }

        /// <summary>Yönetici kamerayı ve yayı kurduktan sonra: atış çizgisine al, mekân için kamera ayarları ve PostFx.</summary>
        public void AfterCameraSetup(Camera cam)
        {
            _cam = cam;
            if (cam == null) return;
            if (UsesLocation)
            {
                cam.transform.position = _standPos + Vector3.up * (1.72f * _scale);
                cam.transform.LookAt(_manager.target.TargetFaceCenter);
            }
            _shootCamPos = cam.transform.position;   // atış duruşu (WalkInRoutine sonunda kamera buraya süzülür)
            _shootCamRot = cam.transform.rotation;
            if (RenderSettings.skybox == null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = StoryTimeOfDay.Get(TimeOfDay).SkyColor;
            }
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 220f;
            StoryTimeOfDay.ApplyPostFx(cam, StoryTimeOfDay.Get(TimeOfDay));
            if (_brother != null) _brother.SetWatchTarget(_targetPos + Vector3.up * 1.6f, cam.transform);
        }

        /// <summary>HUD kurulunca: alt ortada (tuş ipucu şeridinin üstünde) altyazı şeridi.</summary>
        public void AttachHud(RectTransform root)
        {
            if (root == null || !IsStory) return;
            RectTransform bar = TrainingHUDBuilder.CreatePanel("StorySubtitle", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1180f, 60f), new Color(0.06f, 0.04f, 0.02f, 0.62f));
            bar.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            _subGroup = bar.gameObject.AddComponent<CanvasGroup>();
            _subGroup.alpha = 0f;
            _subGroup.blocksRaycasts = false;
            _subText = TrainingHUDBuilder.CreateText("StorySubtitleText", bar, string.Empty, 25f, FontStyles.Normal,
                new Color(0.97f, 0.95f, 0.90f, 1f), TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-30f, -8f));
            TrainingVisualUtils.EnsureTurkishFontSupport(_subText);
            _subText.enableAutoSizing = true;
            _subText.fontSizeMin = 16f;
            _subText.fontSizeMax = 25f;
        }

        // ------------------------------------------------------------------
        // Giriş yürüyüşü: oyuncu saray bahçesinden (abinin kapısı) gelir, Talimhane'nin güney kapısının hemen içinde
        // (MK_PlayerSpawn) kuzeye bakarak başlar, birinci şahıs yürüyüp atış yerine (MK_ArcheryStand) geçer.
        // Varınca hareket kilitlenir, kamera yöneticinin atış duruşuna süzülür; tur ancak ondan sonra başlar.
        // Mekân yoksa (UsesLocation false) hiç çalışmaz: eski doğrudan atış yeri davranışı.
        // ------------------------------------------------------------------
        public IEnumerator WalkInRoutine(GameObject[] hideWhileWalking)
        {
            if (!IsStory || !UsesLocation || _cam == null) yield break;

            if (hideWhileWalking != null)
            {
                for (int i = 0; i < hideWhileWalking.Length; i++)
                {
                    if (hideWhileWalking[i] != null) hideWhileWalking[i].SetActive(false);
                }
            }

            float shootFov = _cam.fieldOfView;
            Vector3 spawn = _hasSpawnMarker ? _spawnMarkerPos : B(BlenderPlayerSpawn);
            spawn.y = _origin.y;
            spawn = FindFreeSpawn(spawn);
            float yaw = Mathf.Atan2(_fwd.x, _fwd.z) * Mathf.Rad2Deg;   // kuzey: avlunun içine doğru

            GameObject go = new GameObject("Talimhane_Walker");
            _walker = go.AddComponent<FirstPersonController>();
            _walker.eyeHeight = 1.66f * _scale;
            _walker.walkSpeed = 3.2f;
            _walker.sprintSpeed = 5.0f;
            _walker.jumpVelocity = 0f;
            _cam.fieldOfView = 64f;
            _walker.Initialize(_cam, spawn, yaw);
            _walker.SetInputLocked(false);
            _lastWalkPos = _walker.transform.position;
            _walkerGhost = false;
            _stuckTime = 0f;
            if (Time.timeScale <= 0f && !MissionBriefing.IsOpen) Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            // Atış yerinde yerde hafif sıcak bir halka (nereye gidileceği seçilsin).
            Material ringMat = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.82f, 0.38f), 0.1f, 0f,
                new Color(0.55f, 0.38f, 0.10f));
            GameObject ring = TrainingVisualUtils.CreatePart("StandMarker", PrimitiveType.Cylinder, null,
                _standPos + Vector3.up * 0.02f, Vector3.zero, new Vector3(1.1f * _scale, 0.004f, 1.1f * _scale), ringMat);
            Collider rc = ring.GetComponent<Collider>();
            if (rc != null) Destroy(rc);

            if (_brother != null) _brother.SetFacingPlayer(true);
            ClearSubtitles();
            Say("Geç kaldın. Ok atmaya mı geldin, gezmeye mi?");
            ObjectiveHUD.Set("Atış yerine geç", "Ağabeyin atış çizgisinde bekliyor — batıda, yay sehpasının yanında.");

            float t = 0f;
            bool hinted = false;
            while (true)
            {
                if (GameInput.ExitPressed)
                {
                    LeftDuringWalk = true;
                    if (_walker != null) Destroy(_walker.gameObject);
                    _walker = null;
                    _manager.ReturnToMainWorld();
                    yield break;
                }

                t += Time.deltaTime;
                Vector3 p = _walker.transform.position;
                float dx = p.x - _standPos.x;
                float dz = p.z - _standPos.z;
                if (dx * dx + dz * dz < (1.5f * _scale) * (1.5f * _scale) || t > 90f) break;

                if (_brother != null) _brother.FacePoint(p);
                if (!hinted && t > 25f)
                {
                    hinted = true;
                    Say("Buraya! Atış çizgisine gel.");
                }
                ring.transform.localScale = new Vector3(1.1f * _scale, 0.004f, 1.1f * _scale) * (1f + 0.08f * Mathf.Sin(Time.time * 4f));
                yield return null;
            }

            // Kilitle; kamera atış duruşuna süzülür.
            _walker.SetInputLocked(true);
            Destroy(_walker.gameObject);
            _walker = null;
            Destroy(ring);
            if (_brother != null) _brother.SetFacingPlayer(false);

            Vector3 p0 = _cam.transform.position;
            Quaternion r0 = _cam.transform.rotation;
            float fov0 = _cam.fieldOfView;
            float dur = Mathf.Clamp(Vector3.Distance(p0, _shootCamPos) / 2.0f, 0.9f, 2.0f);
            float k = 0f;
            while (k < dur)
            {
                k += Time.deltaTime;
                float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / dur));
                _cam.transform.position = Vector3.Lerp(p0, _shootCamPos, s);
                _cam.transform.rotation = Quaternion.Slerp(r0, _shootCamRot, s);
                _cam.fieldOfView = Mathf.Lerp(fov0, shootFov, s);
                yield return null;
            }
            _cam.transform.position = _shootCamPos;
            _cam.transform.rotation = _shootCamRot;
            _cam.fieldOfView = shootFov;
            Cursor.lockState = CursorLockMode.None;   // okçuluk nişanı imleç konumuyla çalışır
            Cursor.visible = true;

            if (hideWhileWalking != null)
            {
                for (int i = 0; i < hideWhileWalking.Length; i++)
                {
                    if (hideWhileWalking[i] != null) hideWhileWalking[i].SetActive(true);
                }
            }
        }

        private void LateUpdate()
        {
            ResolveWalkerCollision();
        }

        /// <summary>FirstPersonController duvarlarla çarpışmaz: hareketi küre süpürmesiyle duvar / sehpa boyunca kaydırır.</summary>
        private void ResolveWalkerCollision()
        {
            if (_walker == null) return;
            Vector3 cur = _walker.transform.position;
            Vector3 move = cur - _lastWalkPos;
            move.y = 0f;
            if (_walkerGhost && !WalkerOverlaps(cur)) _walkerGhost = false;   // içinden çıktı: çarpışma yeniden açık
            if (move.sqrMagnitude < 0.0000001f || _walkerGhost)
            {
                _lastWalkPos = cur;
                return;
            }

            Vector3 pos = _lastWalkPos;
            Vector3 remaining = move;
            for (int iter = 0; iter < 3; iter++)
            {
                float len = remaining.magnitude;
                if (len < 0.0001f) break;
                Vector3 dir = remaining / len;
                Vector3 origin = new Vector3(pos.x, cur.y + WalkerProbeHeight, pos.z);
                RaycastHit hit;
                if (Physics.SphereCast(origin, WalkerRadius, dir, out hit, len + 0.02f, ~0, QueryTriggerInteraction.Ignore)
                    && IsWalkBlocker(hit))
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

            // Takılma koruması: oyuncu yürümeye çalışıyor ama çözüm onu her karede yerinde tutuyor VE gövdesi bir
            // collider'ın içine gömülü (başlangıçta iç içe doğma vb.) ise, içinden çıkana dek çarpışma çözümünü kapat.
            // Duvara yalnızca dayanmak (gömülü değil) bunu tetiklemez.
            Vector3 got = resolved - _lastWalkPos;
            got.y = 0f;
            if (move.sqrMagnitude > 0.000004f && got.sqrMagnitude < move.sqrMagnitude * 0.01f)
            {
                _stuckTime += Time.deltaTime;
                if (_stuckTime > 0.8f && WalkerOverlaps(_lastWalkPos))
                {
                    _walkerGhost = true;
                    _stuckTime = 0f;
                    Debug.LogWarning("[ArcheryTalimhaneStory] Yürüyüşte gömülü takılma (" + _lastWalkPos + "); içinden çıkana dek çarpışma kapalı.");
                    _lastWalkPos = cur;
                    return;
                }
            }
            else
            {
                _stuckTime = 0f;
            }

            Vector3 delta = resolved - cur;
            if (delta.sqrMagnitude > 0.0000001f)
            {
                _walker.transform.position = resolved;
                if (_cam != null) _cam.transform.position += delta;
            }
            _lastWalkPos = resolved;
        }

        /// <summary>Yalnızca mekânın kendi (statik) collider'ları engeller; başlangıçta iç içe kalınan (mesafe 0) temaslar engel sayılmaz.</summary>
        private bool IsWalkBlocker(RaycastHit hit)
        {
            if (hit.rigidbody != null || hit.collider == null) return false;
            if (hit.distance <= 0.0001f && hit.point == Vector3.zero) return false;   // ilk örtüşme: içinden çıkabilsin
            if (_locRoot != null && !hit.collider.transform.IsChildOf(_locRoot)) return false;
            return true;
        }

        private bool WalkerOverlaps(Vector3 feet)
        {
            Vector3 probe = new Vector3(feet.x, feet.y + WalkerProbeHeight, feet.z);
            Collider[] hits = Physics.OverlapSphere(probe, WalkerRadius * 0.9f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].attachedRigidbody != null) continue;
                if (_locRoot == null || hits[i].transform.IsChildOf(_locRoot)) return true;
            }
            return false;
        }

        /// <summary>Doğma noktası bir collider'la örtüşüyorsa atış yerine doğru (en çok ~4 m) boş yer arar.</summary>
        private Vector3 FindFreeSpawn(Vector3 spawn)
        {
            Vector3 toStand = _standPos - spawn;
            toStand.y = 0f;
            Vector3 step = toStand.sqrMagnitude > 0.01f ? toStand.normalized * 0.25f : _fwd * 0.25f;
            Vector3 p = spawn;
            for (int i = 0; i < 16; i++)
            {
                if (!WalkerOverlaps(p)) return p;
                p += step;
            }
            return spawn;
        }

        // ------------------------------------------------------------------
        // Kancalar (yöneticiden)
        // ------------------------------------------------------------------
        public void SayIntro()
        {
            if (!IsStory) return;
            Say("Altı yıldır aynı tahta. Bugün ortayı bul.");
            Say("Nefesini tut. Bırakırken kımıldama.");
        }

        public void OnRoundStarted()
        {
            _roundsStarted++;
            _missStreak = 0;
            if (_brother != null) _brother.SetFacingPlayer(false);
            if (_roundsStarted <= 1 || !IsStory) return;
            ClearSubtitles();
            Say(Pick("retry", "Bir tur daha. Bu sefer düşünerek at.", "Baştan. Acele etme.", "Topla oklarını. Yeniden."));
        }

        public void OnArrowLanded(int score, SabotageType sabotage, int arrowsRemaining)
        {
            if (_brother == null) return;
            string line = null;
            if (sabotage == SabotageType.ForcedDeliberateMiss)
            {
                _missStreak++;
                _brother.ShakeHead();
                line = Pick("forced", "Son anda bileğin kaydı. Hep aynı yerde.", "Yine mi? Bırakırken elin kaçıyor.",
                    "Gördün mü? Tam bırakacakken titriyorsun.");
            }
            else if (sabotage == SabotageType.PerfectDenied)
            {
                _brother.Nod();
                line = Pick("denied", "Ortaya kıl kadar kala… Kıl kadar da az değil.", "Az kaldı. Az kalmak da ıskalamaktır.");
            }
            else if (score <= 0)
            {
                _missStreak++;
                _brother.ShakeHead();
                line = _missStreak >= 2
                    ? Pick("miss2", "Okları toplayan uşaklara acıyorum.", "Bu gidişle kuşlar bile senden korkmaz.")
                    : Pick("miss", "Tahtayı bile bulamadın.", "Gözünü aç! Hedef orada, havada değil.");
            }
            else if (score <= 4)
            {
                _missStreak = 0;
                line = Pick("low", "Kenarı sıyırdın. Savaşta buna isabet denmez.", "Kolun düşüyor. Sonuna kadar ger.",
                    "Tahtaya değdi, o kadar.");
            }
            else if (score <= 6)
            {
                _missStreak = 0;
                _brother.Nod();
                line = Pick("mid", "Fena değil. Ama fena değil yetmez.", "Biraz daha içeri.");
            }
            else
            {
                _missStreak = 0;
                _brother.Nod();
                line = Pick("good", "Hah. Elin titremeyince oluyor işte.", "İyi. Bir daha yap da tesadüf olmadığını görelim.");
            }

            if (arrowsRemaining <= 0) return; // son okta tur sonu sözleri (OnRoundFinished) konuşur
            ClearSubtitles();
            Say(line);
        }

        public void OnRoundFinished()
        {
            ClearSubtitles();
            if (_brother != null) _brother.SetFacingPlayer(true);
            if (!IsStory) return;
            // Eskiden tur sonu panelinde yazan iki söz artık ağabeyin ağzından altyazıyla gelir (panel yok).
            Say("Yine ortayı bulamadın. Derdin yay değil, elin titriyor.");
            Say("Bırak şu yayı. Kılıcını al, kum avluya gel.");
        }

        /// <summary>[E] ile kum avluya geçilirken: ağabey halkaya doğru yürür, kamera o yana döner (kararma sürerken).</summary>
        public void OnLeavingToRing()
        {
            ClearSubtitles();
            Vector3 ring = UsesLocation ? B(BlenderRingPlayer) : _standPos + new Vector3(6f, 0f, 2f);
            if (_brother != null) _brother.WalkAway(ring);
            if (_cam != null) StartCoroutine(PanCameraTo(ring + Vector3.up * 1.4f, 0.9f));
        }

        public Vector3 MissLanding(Vector3 boardPoint)
        {
            // Iskalanan ok tahtanın birkaç metre gerisinde avlu toprağına saplanır.
            if (!UsesLocation)
            {
                boardPoint.z = 2.95f;   // Elif'in arenası: arkadaki ahşap siper
                return boardPoint;
            }
            Transform board = _manager.target != null ? _manager.target.BoardTransform : null;
            Vector3 fwd = board != null ? board.forward : _fwd;
            fwd.y = 0f;
            Vector3 p = boardPoint + fwd.normalized * (3.6f * _scale);
            p.y = _targetPos.y + 0.12f;
            return p;
        }

        // ------------------------------------------------------------------
        // Altyazı
        // ------------------------------------------------------------------
        private void Say(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            _subQueue.Enqueue(line);
            if (_subTimer <= 0f) ShowNext();
        }

        private void ClearSubtitles()
        {
            _subQueue.Clear();
            _subTimer = 0f;
            if (_subGroup != null) _subGroup.alpha = 0f;
        }

        private void ShowNext()
        {
            if (_subQueue.Count == 0 || _subText == null)
            {
                if (_subGroup != null) _subGroup.alpha = 0f;
                _subTimer = 0f;
                return;
            }
            string line = _subQueue.Dequeue();
            _subText.text = Speaker + "“" + line + "”";
            _subGroup.alpha = 1f;
            _subTimer = Mathf.Clamp(1.6f + line.Length * 0.055f, 2.2f, 5f);
            if (_brother != null) _brother.Talk(_subTimer * 0.8f);
        }

        private string Pick(string key, params string[] lines)
        {
            _lineCursor.TryGetValue(key, out int i);
            _lineCursor[key] = i + 1;
            return lines[i % lines.Length];
        }

        private void Update()
        {
            if (IsStory)
            {
                // Atış sırasında sol tık yayı gerer: satır geçmesin. Yürüyüşte ve tur sonunda sol tık satırı geçirir.
                DialogueInput.Suppressed = _manager != null && _manager.StoryShootingPhase;
                if (_subTimer > 0.35f && _subGroup != null && _subGroup.alpha > 0.5f && DialogueInput.TryConsumeAdvance())
                {
                    _subTimer = 0f;
                    if (_brother != null) _brother.Talk(0f);
                    ShowNext();
                }
            }

            // keçe ağabey: satır ekrandayken konuşma jesti; satır geçilince / bitince durur
            if (_brotherFelt != null) _brotherFelt.SetTalking(_subTimer > 0.35f);

            if (_subTimer > 0f)
            {
                _subTimer -= Time.deltaTime;
                if (_subTimer <= 0.35f && _subGroup != null && _subQueue.Count == 0)
                {
                    _subGroup.alpha = Mathf.Clamp01(_subTimer / 0.35f);
                }
                if (_subTimer <= 0f) ShowNext();
            }
        }

        private IEnumerator PanCameraTo(Vector3 lookPoint, float duration)
        {
            Quaternion from = _cam.transform.rotation;
            Vector3 d = lookPoint - _cam.transform.position;
            if (d.sqrMagnitude < 0.01f) yield break;
            Quaternion to = Quaternion.LookRotation(d.normalized, Vector3.up);
            float t = 0f;
            while (t < duration && _cam != null)
            {
                t += Time.deltaTime;
                _cam.transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
        }
    }

    /// <summary>
    /// Okçulukta yanda duran ağabey: kollarını kavuşturmuş, başı hedefe dönük; konuşurken oyuncuya bakar,
    /// iyi atışta başını sallar, ıskada iki yana sallar. (Görünüm PrinceRoomLala.CreateBrother'ın yerel kopyası;
    /// klasörler birbirine bağımlı olmasın diye buraya kopyalandı.)
    /// </summary>
    public class ArcheryStoryBrother : MonoBehaviour
    {
        private Transform _body;
        private Transform _head;
        private Vector3 _watchPoint;
        private Transform _player;
        private bool _facePlayer;
        private float _talkTimer;
        private float _nodTimer;
        private float _shakeTimer;
        private bool _walking;

        public static ArcheryStoryBrother Create(Transform parent, Vector3 position, Vector3 lookAt)
        {
            GameObject root = new GameObject("Agabey");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            root.transform.localScale = Vector3.one * 1.03f; // ~1.78 m
            ArcheryStoryBrother b = root.AddComponent<ArcheryStoryBrother>();
            b.BuildVisual();
            b.FacePoint(lookAt);
            b._watchPoint = lookAt + Vector3.up * 1.6f;
            return b;
        }

        private void BuildVisual()
        {
            // Chapter I'in küçük ağabeyi, altı yıl sonra (Divan / Ahır / Şehzadenin Odası ile aynı): lacivert kaftan,
            // kırmızı börk, kuşakta hançer, kısa sakal.
            Material robe = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.22f, 0.45f), 0.08f);
            Material inner = TrainingVisualUtils.CreateMaterial(new Color(0.85f, 0.75f, 0.50f), 0.08f);
            Material sash = TrainingVisualUtils.CreateMaterial(new Color(0.72f, 0.60f, 0.34f), 0.3f, 0.2f);
            Material skin = TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.56f, 0.44f), 0.15f);
            Material beard = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.14f, 0.10f), 0.05f);
            Material bork = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.12f, 0.12f), 0.15f);
            Material shoe = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.10f, 0.07f), 0.2f);
            Material steel = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.56f, 0.6f), 0.6f, 0.7f);

            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            _body = bodyGo.transform;

            TrainingVisualUtils.CreatePart("RobeLow", PrimitiveType.Cylinder, _body, new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(0.62f, 0.45f, 0.5f), robe);
            TrainingVisualUtils.CreatePart("RobeHigh", PrimitiveType.Cylinder, _body, new Vector3(0f, 1.12f, 0f), Vector3.zero, new Vector3(0.5f, 0.3f, 0.38f), robe);
            TrainingVisualUtils.CreatePart("InnerFront", PrimitiveType.Cube, _body, new Vector3(0f, 0.78f, 0.2f), Vector3.zero, new Vector3(0.16f, 1.2f, 0.06f), inner);
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, _body, new Vector3(0f, 0.95f, 0f), Vector3.zero, new Vector3(0.52f, 0.06f, 0.42f), sash);
            TrainingVisualUtils.CreatePart("Shoulders", PrimitiveType.Sphere, _body, new Vector3(0f, 1.38f, 0f), Vector3.zero, new Vector3(0.58f, 0.22f, 0.38f), robe);
            // kollar göğüste kavuşturulmuş
            for (int s = -1; s <= 1; s += 2)
            {
                TrainingVisualUtils.CreatePart("UpperArm", PrimitiveType.Capsule, _body, new Vector3(s * 0.29f, 1.2f, 0.06f), new Vector3(-20f, 0f, s * 6f), new Vector3(0.14f, 0.2f, 0.14f), robe);
                TrainingVisualUtils.CreatePart("ForeArm", PrimitiveType.Capsule, _body, new Vector3(s * 0.08f, 1.12f + s * 0.03f, 0.24f), new Vector3(0f, 0f, 90f), new Vector3(0.13f, 0.2f, 0.13f), robe);
                TrainingVisualUtils.CreatePart("Hand", PrimitiveType.Sphere, _body, new Vector3(-s * 0.2f, 1.13f + s * 0.03f, 0.25f), Vector3.zero, new Vector3(0.08f, 0.09f, 0.08f), skin);
                TrainingVisualUtils.CreatePart("Shoe", PrimitiveType.Cube, _body, new Vector3(s * 0.12f, 0.03f, 0.16f), Vector3.zero, new Vector3(0.12f, 0.06f, 0.26f), shoe);
            }
            // kuşakta hançer
            TrainingVisualUtils.CreatePart("DaggerHilt", PrimitiveType.Cube, _body, new Vector3(0.1f, 1.0f, 0.22f), new Vector3(0f, 0f, 25f), new Vector3(0.035f, 0.12f, 0.035f), sash);
            TrainingVisualUtils.CreatePart("DaggerSheath", PrimitiveType.Cube, _body, new Vector3(0.13f, 0.88f, 0.22f), new Vector3(0f, 0f, 25f), new Vector3(0.045f, 0.16f, 0.03f), steel);

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(_body, false);
            headGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            _head = headGo.transform;
            TrainingVisualUtils.CreatePart("Face", PrimitiveType.Sphere, _head, Vector3.zero, Vector3.zero, new Vector3(0.22f, 0.26f, 0.23f), skin);
            TrainingVisualUtils.CreatePart("Mustache", PrimitiveType.Cube, _head, new Vector3(0f, -0.04f, 0.11f), Vector3.zero, new Vector3(0.12f, 0.022f, 0.03f), beard);
            TrainingVisualUtils.CreatePart("Beard", PrimitiveType.Sphere, _head, new Vector3(0f, -0.1f, 0.07f), new Vector3(10f, 0f, 0f), new Vector3(0.17f, 0.12f, 0.12f), beard);
            TrainingVisualUtils.CreatePart("Bork", PrimitiveType.Cylinder, _head, new Vector3(0f, 0.15f, -0.01f), new Vector3(-6f, 0f, 0f), new Vector3(0.24f, 0.09f, 0.24f), bork);
            TrainingVisualUtils.CreatePart("BorkBand", PrimitiveType.Cylinder, _head, new Vector3(0f, 0.075f, 0f), Vector3.zero, new Vector3(0.25f, 0.02f, 0.25f), sash);
        }

        public void SetWatchTarget(Vector3 point, Transform player)
        {
            _watchPoint = point;
            _player = player;
            // Gövde atış hattına yarı dönük: hem hedefi hem atıcıyı görür.
            if (player != null) FacePoint(Vector3.Lerp(point, player.position, 0.5f));
        }

        public void SetFacingPlayer(bool on)
        {
            _facePlayer = on;
            if (_player == null || _walking) return;
            FacePoint(on ? _player.position : Vector3.Lerp(_watchPoint, _player.position, 0.5f));
        }

        public void Talk(float seconds) { _talkTimer = seconds; }
        public void Nod() { _nodTimer = 0.7f; _shakeTimer = 0f; }
        public void ShakeHead() { _shakeTimer = 0.8f; _nodTimer = 0f; }

        public void FacePoint(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        public void WalkAway(Vector3 target)
        {
            if (_walking) return;
            StartCoroutine(WalkRoutine(target, 1.5f));
        }

        private IEnumerator WalkRoutine(Vector3 target, float speed)
        {
            _walking = true;
            target.y = transform.position.y;
            FacePoint(target);
            float phase = 0f;
            float baseY = transform.position.y;
            while (Vector3.Distance(transform.position, target) > 0.1f)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
                phase += Time.deltaTime * 9f;
                Vector3 p = transform.position;
                p.y = baseY + Mathf.Abs(Mathf.Sin(phase)) * 0.04f;
                transform.position = p;
                yield return null;
            }
            _walking = false;
        }

        private void LateUpdate()
        {
            if (_head == null) return;
            // Bakış: konuşurken / tur sonunda oyuncuya, yoksa hedefe.
            Vector3 look = (_facePlayer || _talkTimer > 0f) && _player != null ? _player.position : _watchPoint;
            if (_walking) look = transform.position + transform.forward * 4f + Vector3.up * 1.7f;
            Vector3 dir = look - _head.position;
            Quaternion want = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : transform.rotation;
            // Baş gövdeye göre en fazla ~70° döner
            Quaternion local = Quaternion.Inverse(_body.rotation) * want;
            Vector3 e = local.eulerAngles;
            float yaw = Mathf.Clamp(Mathf.DeltaAngle(0f, e.y), -70f, 70f);
            float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -20f, 25f);

            if (_nodTimer > 0f)
            {
                _nodTimer -= Time.deltaTime;
                pitch += Mathf.Sin((0.7f - _nodTimer) * 18f) * 9f * Mathf.Clamp01(_nodTimer * 3f);
            }
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                yaw += Mathf.Sin((0.8f - _shakeTimer) * 20f) * 14f * Mathf.Clamp01(_shakeTimer * 3f);
            }
            if (_talkTimer > 0f)
            {
                _talkTimer -= Time.deltaTime;
                pitch += Mathf.Sin(Time.time * 11f) * 1.8f;
            }
            _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(pitch, yaw, 0f), Time.deltaTime * 6f);

            // nefes
            if (!_walking)
            {
                _body.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 1.6f) * 0.006f, 0f);
            }
        }
    }
}
