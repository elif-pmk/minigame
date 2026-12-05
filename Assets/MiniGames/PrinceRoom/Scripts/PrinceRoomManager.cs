using System.Collections;
using Game.Core;
using Game.Locations;
using UnityEngine;

namespace MiniGames.PrinceRoom
{
    /// <summary>
    /// Şehzadenin Odası — Uyku Vakti (Chapter I'in son adımı).
    /// Aşık Kemiği'nden sonra gece: Lala şehzadeyi odasına bırakır, "hayırlı geceler" der ve kapıyı örter.
    /// Oyuncu odada dolaşıp oyuncaklarına bakabilir; yatağa bakıp E / X ile yatınca kamera yatağa iner,
    /// kandiller kısılır, son bir düşünce, göz kapakları ağırlaşır ve Rüya Alemi'ne geçilir (ilk kâbusun öncesi).
    /// Her şey çalışma zamanında kurulur; sahnede sadece kamera ve bu bileşen vardır.
    /// </summary>
    public class PrinceRoomManager : MonoBehaviour
    {
        public const string PrefsKey = "prince_room_slept";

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
            Window
        }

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
            _env = gameObject.AddComponent<PrinceRoomEnvironment>();
            _env.Build();

            SetupCamera();
            SetupPlayer();

            _audio = new PrinceRoomAudio();
            _audio.Build(transform, _env.WindowCenter, _env.CenterLampPos);

            _hud = new PrinceRoomHud();
            _hud.Build();
            _hud.SetFadeImmediate(1f);

            _lala = PrinceRoomLala.Create(transform, _env.LalaPos, _env.Spawn);

            StartCoroutine(FlowRoutine());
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
            mainCamera.backgroundColor = PrinceRoomEnvironment.NightColor;
            mainCamera.nearClipPlane = 0.03f;
            mainCamera.fieldOfView = 68f;
            LocationAtmosphere.ApplyPostFx(mainCamera, LocationAtmosphere.PostFx.Warm);
        }

        private void SetupPlayer()
        {
            GameObject playerGo = new GameObject("PR_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.eyeHeight = eyeHeight;
            _player.walkSpeed = walkSpeed;
            _player.sprintSpeed = sprintSpeed;
            _player.jumpVelocity = 0f;
            // Çocuk boyu: adımlar daha kısa ve sık hissettirsin.
            _player.headBobAmount = 0.035f;
            _player.headSwayAmount = 0.03f;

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

            ObjectiveHUD.Set("Uyku vakti", "Odana geldin. Lala arkandan geliyor.");
            yield return MissionBriefing.ShowAndWait(
                "UYKU VAKTİ",
                "Gün bitti, odana geldin. Yarın yine erkenden kalkacaksın.",
                new[]
                {
                    "İstersen önce odanda dolaş: tahta atına, tahta kılıcına ya da pencereye bakıp <b>E / X</b>'e bas.",
                    "Hazır olunca yatağına git, yorgana bak ve <b>E / X</b> ile yat."
                },
                GameInput.Hint(
                    "Yürü: WASD   •   Bak: Fare   •   Etkileşim / Yat: E   •   Kart: H   •   Çıkış: Tab",
                    "Yürü: Sol çubuk   •   Bak: Sağ çubuk   •   Etkileşim / Yat: X   •   Kart: Menu   •   Çıkış: View"));

            _hud.SetGameplayUiVisible(true);
            ObjectiveHUD.Set("Lala'yı dinle", "Kapıda seni uğurluyor.");

            yield return LalaRoutine();

            _lalaDone = true;
            ObjectiveHUD.Set("Uyku vakti — yatağına yat", "Yorgana bak ve E / X'e bas.\nİstersen önce odanda biraz dolaş.");
        }

        private IEnumerator LalaRoutine()
        {
            yield return new WaitForSeconds(0.3f);

            // Lala arkadan seslenir; şehzade ona döner (kısa, kilitli), sonra serbest kalır.
            _lala.SetTalking(true);
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerLala + "“Şehzadem… Hayırlı geceler.”", 3.2f);
            yield return TurnPlayerTowards(_lala.transform.position, 1.4f);
            LockPlayer(false);
            _state = State.Free;
            yield return new WaitForSeconds(1.8f);
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerLala +
                "“Bugün bahçede kardeşlerini güzel yendin. Baban duysa memnun olur.”", 4.4f);
            yield return new WaitForSeconds(4.6f);
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerLala +
                "“Kandili çok yakma, erkenden uyu. Ben kapının dışındayım.”", 3.8f);
            yield return new WaitForSeconds(4.0f);
            _lala.SetTalking(false);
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
                    _lala.SetTalking(true);
                    _hud.ShowSubtitle(PrinceRoomHud.SpeakerLala + "“Haydi şehzadem, içeri geç de kapıyı örteyim.”", 3.5f);
                    ObjectiveHUD.Set("Odana geç", "Lala kapıyı örtmek için bekliyor.");
                }
                if (nudged && waited > 8.5f) _lala.SetTalking(false);
                yield return null;
            }
            _lala.SetTalking(false);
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
                _hud.ShowSubtitle(PrinceRoomHud.SpeakerThought + "<i>Kapı kapanınca oda birden büyüdü sanki.</i>", 3.6f);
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
                    StartCoroutine(ToyRoutine(_env.ToyHorse, 10f, 0.05f,
                        "Tahta atım… Ahırdaki taylar bundan çok daha güzel. Yarın yine onları görmeye gitsem keşke."));
                    break;
                case Target.Sword:
                    StartCoroutine(ToyRoutine(_env.WoodenSword, 6f, 0.07f,
                        "Ağabeylerimin kılıçları gibi değil. Babam bir gün bunu gerçeğiyle değiştirecek… istesem de, istemesem de."));
                    break;
                case Target.Window:
                    StartCoroutine(ThoughtOnlyRoutine(
                        "Ay ne kadar parlak. Ahırdaki o hasta at… şimdi uyuyabiliyor mudur?"));
                    break;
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

            if (_lalaDone) Consider(Target.Bed, _env.BedCenter, bedInteractDistance, 0.8f);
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

            _hud.ShowSubtitle(PrinceRoomHud.SpeakerThought +
                "<i>Lala “Aferin şehzadem” dedi. Kardeşim ağlıyordu ama… Neden sevinemedim ki?</i>", 5f);
            yield return new WaitForSeconds(5.3f);
            _hud.ShowSubtitle(PrinceRoomHud.SpeakerThought +
                "<i>Ahırdaki o at… sabaha kadar dayanır mı acaba?</i>", 4f);
            _audio.Play("breath", 0.6f);
            yield return new WaitForSeconds(4.2f);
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
            _hud.ShowCard("Ve o gece…", "…şehzade ilk kez o rüyayı gördü.", 1.4f);
            yield return new WaitForSeconds(4.2f);
            _hud.HideCard(1.2f);
            yield return new WaitForSeconds(1.4f);

            PlayerPrefs.SetInt(PrefsKey, 1);
            PlayerPrefs.Save();
            _state = State.Leaving;
            _leaving = true;
            MiniGameSession.TravelToRealm(MiniGameSession.DreamWorldSceneName);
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
