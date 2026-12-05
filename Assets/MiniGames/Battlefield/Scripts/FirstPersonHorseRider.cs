using System;
using Game.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Birinci şahıs at sürme (kendi içinde; başka sahnede de kullanılabilir — ör. ileride "Şafak Sürüşü").
    ///  - W / sol çubuk ileri: tırıs; + Shift (L3 / B): dörtnal; S: yavaşla / dur; A-D ya da fare: yön.
    ///  - At bakılan yöne döner (dönüş hızı dörtnalda azalır). Durduğunda yerinde yavaşça döner.
    ///  - Kamera atın adımına göre iner-kalkar: tırısta kısa sert sekme, dörtnalda yuvarlak üç vuruşlu salınım.
    ///    Yana yatma (roll) yok; yalnızca çok hafif baş öne-arka (pitch). Dörtnalda görüş açısı genişler.
    ///  - Önde atın boynu, yelesi, kulakları ve dizgin tutan eller görünür.
    ///  - lookOnly: at yerinde durur, binici yalnızca bakar (komuta tepesi). allowZoom: sağ tık / LT ile dikkatle bak.
    ///  - jumpEnabled (varsayılan kapalı): Space / A ile küçük sıçrama (Şafak Sürüşü'ndeki kütük/dere atlayışları için).
    ///  - AutoTarget: sahne akışı atı bir noktaya sürer; AssistTarget/AssistWeight: oyuncu yönü kaybederse hafifçe yönlendirir.
    /// Zemin yüksekliği GroundHeight (x, z) ile verilir; verilmezse y = 0.
    /// Girdi Game.Core.GameInput üzerinden okunur (yalnızca fare bakışı doğrudan Mouse.current.delta).
    /// </summary>
    public class FirstPersonHorseRider : MonoBehaviour
    {
        [Header("Kamera")]
        public Camera rideCamera;
        public float eyeHeight = 2.42f;
        public float mouseSensitivity = 0.14f;
        public float minPitch = -55f;
        public float maxPitch = 40f;
        public float baseFov = 70f;
        public float gallopFov = 78f;
        public float zoomFov = 30f;
        public bool allowZoom;

        [Header("Yürüyüşler (m/sn)")]
        public float trotSpeed = 5.2f;
        public float gallopSpeed = 11.5f;
        public float acceleration = 3.0f;
        public float deceleration = 4.2f;
        public float turnRateSlow = 105f;
        public float turnRateFast = 70f;
        public float keyboardTurnSpeed = 80f;

        [Header("Sıçrama (isteğe bağlı)")]
        public bool jumpEnabled;
        public float jumpVelocity = 4.6f;
        public float gravity = 16f;

        [Header("Davranış")]
        public bool lookOnly;
        public float lookOnlyYawLimit = 150f;
        public bool inputLocked;
        /// <summary>1 = oyuncu bir şey yapmasa da at tırısta ilerler (sahne akışının "at kendiliğinden yürüdü" anı).</summary>
        public int minimumGait;

        [Header("Görünüm")]
        public Color coatColor = new Color(0.72f, 0.72f, 0.70f);   // Kır
        public Color maneColor = new Color(0.22f, 0.21f, 0.21f);
        public Color sleeveColor = new Color(0.48f, 0.10f, 0.10f);

        public Func<float, float, float> GroundHeight;
        public Func<Vector3, Vector3> ClampPosition;

        [NonSerialized] public Vector3? AutoTarget;
        [NonSerialized] public float AutoSpeed = 5f;
        [NonSerialized] public Vector3 AssistTarget;
        [NonSerialized] public float AssistWeight;
        [NonSerialized] public float SpeedMultiplier = 1f;

        public float Speed { get; private set; }
        public float HorseYaw { get; private set; }
        public float LookYaw { get; private set; }
        public float Pitch { get; private set; }
        public bool IsGalloping => Speed > (trotSpeed + gallopSpeed) * 0.5f;
        public bool ForwardHeld { get; private set; }
        public Vector3 Forward => Quaternion.Euler(0f, HorseYaw, 0f) * Vector3.forward;
        public Vector3 LookForward => Quaternion.Euler(0f, LookYaw, 0f) * Vector3.forward;

        private Transform _visual;
        private Transform _neck;
        private Transform _head;
        private Transform _hands;
        private float _phase;
        private float _bobBlend;
        private float _vy;
        private float _yOffset;
        private float _kickPitch, _kickYaw;
        private float _shake;
        private float _fov;
        private float _lastMouseTime = -10f;
        private AudioSource _hooves;

        public void Initialize(Camera cam, Vector3 position, float yaw)
        {
            rideCamera = cam != null ? cam : Camera.main;
            HorseYaw = LookYaw = yaw;
            Pitch = 0f;
            Vector3 p = position;
            p.y = Ground(p.x, p.z);
            transform.position = p;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _fov = baseFov;
            if (_visual == null) BuildVisual();
            if (_hooves == null) BuildAudio();
            SyncCamera(0f, 0f, 0f);
        }

        /// <summary>Darbe anında kameranın kısa sarsılması (derece).</summary>
        public void Kick(float pitchDeg, float yawDeg)
        {
            _kickPitch += pitchDeg;
            _kickYaw += yawDeg;
        }

        public void Shake(float amount)
        {
            _shake = Mathf.Max(_shake, amount);
        }

        public void SetVisualVisible(bool on)
        {
            if (_visual != null) _visual.gameObject.SetActive(on);
            if (_hooves != null) _hooves.mute = !on;
        }

        /// <summary>Bakışı (ve durmuşsa atı) verilen yöne çevirir.</summary>
        public void SetYaw(float yaw, bool alsoHorse)
        {
            LookYaw = yaw;
            if (alsoHorse) HorseYaw = yaw;
        }

        public void SetPitch(float pitch)
        {
            Pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        private float Ground(float x, float z)
        {
            return GroundHeight != null ? GroundHeight(x, z) : 0f;
        }

        private void OnDisable()
        {
            if (_hooves != null) _hooves.volume = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            bool briefing = MissionBriefing.IsOpen;

            // --- Bakış ---
            Vector2 look = Vector2.zero;
            if (!inputLocked && !briefing)
            {
                Mouse mouse = Mouse.current;
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                if (mouse != null && mouse.leftButton.wasPressedThisFrame && !MissionBriefing.BlocksInput)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
                {
                    look = mouse.delta.ReadValue() * mouseSensitivity * (_fov / baseFov);
                }
                Vector2 pad = GameInput.GamepadLook;
                if (pad.sqrMagnitude > 0f) look += new Vector2(pad.x * dt, pad.y * 0.7f * dt) * (_fov / baseFov);
            }
            if (look.sqrMagnitude > 0.0001f) _lastMouseTime = Time.time;
            LookYaw += look.x;
            Pitch = Mathf.Clamp(Pitch - look.y, minPitch, maxPitch);

            // --- Sürüş girdisi ---
            Vector2 move = (!inputLocked && !briefing && !lookOnly) ? GameInput.Move : Vector2.zero;
            bool sprint = !inputLocked && !briefing && GameInput.SprintHeld;
            ForwardHeld = move.y > 0.3f;
            if (!lookOnly && Mathf.Abs(move.x) > 0.1f) LookYaw += move.x * keyboardTurnSpeed * dt;

            float targetSpeed;
            if (AutoTarget.HasValue)
            {
                Vector3 to = AutoTarget.Value - transform.position;
                to.y = 0f;
                float dist = to.magnitude;
                targetSpeed = dist > 0.8f ? Mathf.Min(AutoSpeed, dist * 1.2f) : 0f;
                if (dist > 0.3f)
                {
                    float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    HorseYaw = Mathf.MoveTowardsAngle(HorseYaw, want, turnRateSlow * dt);
                }
                if (Time.time - _lastMouseTime > 0.6f) LookYaw = Mathf.MoveTowardsAngle(LookYaw, HorseYaw, 50f * dt);
            }
            else if (lookOnly)
            {
                targetSpeed = 0f;
                float rel = Mathf.Clamp(Mathf.DeltaAngle(HorseYaw, LookYaw), -lookOnlyYawLimit, lookOnlyYawLimit);
                LookYaw = HorseYaw + rel;
            }
            else
            {
                if (move.y > 0.1f) targetSpeed = sprint ? gallopSpeed : trotSpeed * Mathf.Lerp(0.55f, 1f, move.y);
                else if (move.y < -0.1f) targetSpeed = 0f;
                else targetSpeed = minimumGait >= 1 ? trotSpeed : 0f;
                if (minimumGait >= 1 && targetSpeed < trotSpeed && move.y >= -0.1f) targetSpeed = trotSpeed;

                // yardım: yönünü kaybedince hedefe doğru hafifçe çekilir
                if (AssistWeight > 0f && Speed > 0.5f)
                {
                    Vector3 to = AssistTarget - transform.position;
                    to.y = 0f;
                    if (to.sqrMagnitude > 4f)
                    {
                        float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                        LookYaw += Mathf.DeltaAngle(LookYaw, want) * Mathf.Clamp01(AssistWeight * dt * 1.2f);
                    }
                }

                float rate = Mathf.Lerp(turnRateSlow, turnRateFast, Mathf.InverseLerp(trotSpeed, gallopSpeed, Speed));
                if (Speed < 0.4f) rate = 55f;
                HorseYaw = Mathf.MoveTowardsAngle(HorseYaw, LookYaw, rate * dt);
                // bakış atın önünden fazla ayrılmasın (at boynu hep önde kalsın)
                float rel = Mathf.DeltaAngle(HorseYaw, LookYaw);
                if (Mathf.Abs(rel) > 100f) LookYaw = HorseYaw + Mathf.Sign(rel) * 100f;
            }
            targetSpeed *= Mathf.Clamp(SpeedMultiplier, 0.2f, 1.2f);
            SpeedMultiplier = Mathf.MoveTowards(SpeedMultiplier, 1f, dt * 0.8f);

            float accel = targetSpeed > Speed ? acceleration : deceleration;
            Speed = Mathf.MoveTowards(Speed, targetSpeed, accel * dt);

            // --- Konum ---
            Vector3 pos = transform.position;
            pos += Forward * (Speed * dt);
            if (ClampPosition != null) pos = ClampPosition(pos);
            float ground = Ground(pos.x, pos.z);
            if (jumpEnabled && !inputLocked && !briefing && _yOffset <= 0.001f && Speed > 2.5f && GameInput.JumpPressed) _vy = jumpVelocity;
            if (_vy > 0f || _yOffset > 0f)
            {
                _yOffset += _vy * dt;
                _vy -= gravity * dt;
                if (_yOffset <= 0f)
                {
                    _yOffset = 0f;
                    _vy = 0f;
                    Shake(0.35f);
                }
            }
            pos.y = ground + _yOffset;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, HorseYaw, 0f);

            // --- Yürüyüş salınımı ---
            float gallopK = Mathf.InverseLerp(trotSpeed, gallopSpeed, Speed);
            float moving = Mathf.Clamp01(Speed / 1.2f);
            _bobBlend = Mathf.Lerp(_bobBlend, moving, 1f - Mathf.Exp(-6f * dt));
            float freq = Mathf.Lerp(Mathf.Lerp(1.6f, 2.6f, Mathf.Clamp01(Speed / trotSpeed)), 2.15f, gallopK);
            _phase += dt * freq * Mathf.PI * 2f;
            float trotBob = (Mathf.Abs(Mathf.Sin(_phase)) - 0.63f) * 0.075f;
            float gallopBob = (Mathf.Sin(_phase) + 0.35f * Mathf.Sin(_phase * 2f + 0.8f)) * 0.06f;
            float bob = Mathf.Lerp(trotBob, gallopBob, gallopK) * _bobBlend;
            float nod = (Mathf.Lerp(0.45f, 1.3f, gallopK) * Mathf.Sin(_phase + 0.9f)) * _bobBlend;

            // --- Görüş açısı ---
            float fovTarget = Mathf.Lerp(baseFov, gallopFov, gallopK);
            if (allowZoom && lookOnly && !inputLocked && !briefing && GameInput.SecondaryHeld) fovTarget = zoomFov;
            _fov = Mathf.Lerp(_fov, fovTarget, 1f - Mathf.Exp(-5f * dt));

            // --- Sarsıntı ---
            _kickPitch = Mathf.Lerp(_kickPitch, 0f, 1f - Mathf.Exp(-9f * dt));
            _kickYaw = Mathf.Lerp(_kickYaw, 0f, 1f - Mathf.Exp(-9f * dt));
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 2.2f);

            // --- At görünümü ---
            if (_visual != null)
            {
                _visual.localPosition = new Vector3(0f, bob * 0.8f, 0f);
                if (_neck != null) _neck.localRotation = Quaternion.Euler(-35f + Mathf.Sin(_phase + 0.4f) * (2f + gallopK * 6f) * _bobBlend + Mathf.Sin(Time.time * 0.5f) * 1.5f, 0f, 0f);
                if (_head != null) _head.localRotation = Quaternion.Euler(72f + Mathf.Sin(_phase) * 4f * _bobBlend, Mathf.Sin(Time.time * 0.31f) * 3f * (1f - _bobBlend), 0f);
                if (_hands != null) _hands.localPosition = new Vector3(0f, bob * 0.3f + Mathf.Sin(_phase) * 0.015f * _bobBlend, 0f);
            }

            // --- Ses ---
            if (_hooves != null)
            {
                float vol = Mathf.Clamp01(Speed / 3f) * Mathf.Lerp(0.35f, 0.6f, gallopK);
                _hooves.volume = Mathf.MoveTowards(_hooves.volume, briefing ? 0f : vol, dt * 2f);
                _hooves.pitch = Mathf.Lerp(0.8f, 1.25f, gallopK) * Mathf.Lerp(0.85f, 1f, Mathf.Clamp01(Speed / trotSpeed));
                if (_hooves.volume > 0.01f && !_hooves.isPlaying) _hooves.Play();
            }

            SyncCamera(bob, nod, dt);
        }

        private void SyncCamera(float bob, float nod, float dt)
        {
            if (rideCamera == null) return;
            Vector3 p = transform.position + Vector3.up * (eyeHeight + bob) - Forward * 0.05f;
            float sp = 0f, sy = 0f;
            if (_shake > 0f)
            {
                sp = (Mathf.PerlinNoise(Time.time * 23f, 0.3f) - 0.5f) * _shake * 3f;
                sy = (Mathf.PerlinNoise(0.7f, Time.time * 23f) - 0.5f) * _shake * 3f;
            }
            rideCamera.transform.position = p;
            rideCamera.transform.rotation = Quaternion.Euler(Pitch + nod + _kickPitch + sp, LookYaw + _kickYaw + sy, 0f);
            rideCamera.fieldOfView = _fov > 1f ? _fov : baseFov;
        }

        // ------------------------------------------------------------------
        // Görünüm: boyun, yele, kulaklar, dizgin, eller
        // ------------------------------------------------------------------
        private void BuildVisual()
        {
            Material coat = BattlefieldMaterials.Get(coatColor, 0.2f);
            Material mane = BattlefieldMaterials.Get(maneColor, 0.1f);
            Material leather = BattlefieldMaterials.Get(new Color(0.24f, 0.15f, 0.09f), 0.25f);
            Material saddle = BattlefieldMaterials.Get(new Color(0.50f, 0.10f, 0.10f), 0.2f);
            Material sleeve = BattlefieldMaterials.Get(sleeveColor, 0.15f);
            Material glove = BattlefieldMaterials.Get(new Color(0.30f, 0.20f, 0.12f), 0.2f);
            Material gold = BattlefieldMaterials.Get(new Color(0.82f, 0.66f, 0.30f), 0.6f, 0.7f);

            _visual = new GameObject("HorseFP").transform;
            _visual.SetParent(transform, false);

            // gövdenin önü (aşağı bakınca görünür) + eyer kaşı
            TrainingVisualUtils.CreatePart("Withers", PrimitiveType.Capsule, _visual, new Vector3(0f, 1.32f, 0.35f), new Vector3(90f, 0f, 0f), new Vector3(0.6f, 0.75f, 0.62f), coat);
            TrainingVisualUtils.CreatePart("SaddleFront", PrimitiveType.Cube, _visual, new Vector3(0f, 1.62f, 0.05f), new Vector3(-10f, 0f, 0f), new Vector3(0.5f, 0.12f, 0.3f), saddle);
            TrainingVisualUtils.CreatePart("Pommel", PrimitiveType.Cylinder, _visual, new Vector3(0f, 1.72f, 0.16f), Vector3.zero, new Vector3(0.07f, 0.06f, 0.07f), gold);

            _neck = new GameObject("Neck").transform;
            _neck.SetParent(_visual, false);
            _neck.localPosition = new Vector3(0f, 1.42f, 0.55f);
            _neck.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            TrainingVisualUtils.CreatePart("NeckMesh", PrimitiveType.Cube, _neck, new Vector3(0f, 0f, 0.5f), Vector3.zero, new Vector3(0.3f, 0.42f, 1.05f), coat);
            TrainingVisualUtils.CreatePart("NeckTop", PrimitiveType.Capsule, _neck, new Vector3(0f, 0.12f, 0.48f), new Vector3(90f, 0f, 0f), new Vector3(0.27f, 0.52f, 0.25f), coat);
            for (int i = 0; i < 6; i++)
            {
                float z = 0.08f + i * 0.17f;
                TrainingVisualUtils.CreatePart("Mane" + i, PrimitiveType.Cube, _neck, new Vector3(i % 2 == 0 ? -0.06f : -0.1f, 0.24f, z),
                    new Vector3(0f, 0f, -25f - (i % 3) * 8f), new Vector3(0.06f, 0.16f, 0.19f), mane);
            }

            _head = new GameObject("Head").transform;
            _head.SetParent(_neck, false);
            _head.localPosition = new Vector3(0f, 0.02f, 1.0f);
            _head.localRotation = Quaternion.Euler(72f, 0f, 0f);
            TrainingVisualUtils.CreatePart("Skull", PrimitiveType.Cube, _head, new Vector3(0f, 0f, 0.28f), Vector3.zero, new Vector3(0.24f, 0.28f, 0.62f), coat);
            TrainingVisualUtils.CreatePart("Muzzle", PrimitiveType.Cube, _head, new Vector3(0f, -0.03f, 0.6f), Vector3.zero, new Vector3(0.2f, 0.22f, 0.14f), mane);
            TrainingVisualUtils.CreatePart("Forelock", PrimitiveType.Cube, _head, new Vector3(0f, 0.15f, 0.08f), new Vector3(30f, 0f, 0f), new Vector3(0.1f, 0.05f, 0.18f), mane);
            TrainingVisualUtils.CreatePart("EarL", PrimitiveType.Cube, _head, new Vector3(-0.08f, 0.2f, 0.0f), new Vector3(-28f, 0f, -12f), new Vector3(0.06f, 0.17f, 0.07f), coat);
            TrainingVisualUtils.CreatePart("EarR", PrimitiveType.Cube, _head, new Vector3(0.08f, 0.2f, 0.0f), new Vector3(-28f, 0f, 12f), new Vector3(0.06f, 0.17f, 0.07f), coat);
            TrainingVisualUtils.CreatePart("Browband", PrimitiveType.Cube, _head, new Vector3(0f, 0.12f, 0.12f), Vector3.zero, new Vector3(0.26f, 0.04f, 0.04f), gold);
            TrainingVisualUtils.CreatePart("Noseband", PrimitiveType.Cube, _head, new Vector3(0f, 0.0f, 0.44f), Vector3.zero, new Vector3(0.255f, 0.04f, 0.04f), leather);

            // dizginler: atın ağzından binicinin ellerine
            _hands = new GameObject("Hands").transform;
            _hands.SetParent(_visual, false);
            Vector3 handL = new Vector3(-0.15f, 1.86f, 0.38f), handR = new Vector3(0.15f, 1.86f, 0.38f);
            Vector3 bitL = new Vector3(-0.13f, 1.7f, 1.78f), bitR = new Vector3(0.13f, 1.7f, 1.78f);
            Rein(_hands, handL, bitL, leather);
            Rein(_hands, handR, bitR, leather);
            TrainingVisualUtils.CreatePart("FistL", PrimitiveType.Cube, _hands, handL, new Vector3(10f, 0f, 0f), new Vector3(0.1f, 0.1f, 0.12f), glove);
            TrainingVisualUtils.CreatePart("FistR", PrimitiveType.Cube, _hands, handR, new Vector3(10f, 0f, 0f), new Vector3(0.1f, 0.1f, 0.12f), glove);
            TrainingVisualUtils.CreatePart("SleeveL", PrimitiveType.Cube, _hands, handL + new Vector3(-0.04f, 0.04f, -0.24f), new Vector3(-12f, 8f, 0f), new Vector3(0.13f, 0.13f, 0.36f), sleeve);
            TrainingVisualUtils.CreatePart("SleeveR", PrimitiveType.Cube, _hands, handR + new Vector3(0.04f, 0.04f, -0.24f), new Vector3(-12f, -8f, 0f), new Vector3(0.13f, 0.13f, 0.36f), sleeve);
        }

        private static void Rein(Transform parent, Vector3 a, Vector3 b, Material m)
        {
            Vector3 mid = (a + b) * 0.5f + Vector3.down * 0.06f;
            Vector3 d = b - a;
            GameObject go = TrainingVisualUtils.CreatePart("Rein", PrimitiveType.Cube, parent, mid, Vector3.zero, new Vector3(0.025f, 0.012f, d.magnitude), m);
            go.transform.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        // ------------------------------------------------------------------
        // Nal sesi (prosedürel döngü)
        // ------------------------------------------------------------------
        private void BuildAudio()
        {
            GameObject go = new GameObject("Hooves");
            go.transform.SetParent(transform, false);
            _hooves = go.AddComponent<AudioSource>();
            _hooves.clip = HoofClip();
            _hooves.loop = true;
            _hooves.playOnAwake = false;
            _hooves.spatialBlend = 0f;
            _hooves.volume = 0f;
        }

        private static AudioClip _hoofClip;

        /// <summary>Bir adım döngüsü (dört nal vuruşu, toprak zemin): kısa, boğuk "tok" + hafif gürültü.</summary>
        public static AudioClip HoofClip()
        {
            if (_hoofClip != null) return _hoofClip;
            const int sr = 44100;
            float dur = 0.46f;
            int n = Mathf.FloorToInt(sr * dur);
            float[] data = new float[n];
            System.Random rng = new System.Random(3);
            float[] hits = { 0f, 0.09f, 0.2f, 0.27f };
            float[] amps = { 0.9f, 0.65f, 0.8f, 0.55f };
            for (int h = 0; h < hits.Length; h++)
            {
                int start = Mathf.FloorToInt(hits[h] * sr);
                int len = Mathf.FloorToInt(sr * 0.09f);
                float f = 95f + h * 12f;
                float lp = 0f;
                for (int j = 0; j < len && start + j < n; j++)
                {
                    float t = (float)j / sr;
                    float e = Mathf.Exp(-t * 55f);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * 0.25f;
                    float v = Mathf.Sin(2f * Mathf.PI * f * t) * 0.7f + lp * 0.8f;
                    data[start + j] += v * e * amps[h] * 0.6f;
                }
            }
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            _hoofClip = AudioClip.Create("SFX_Hooves", n, 1, sr, false);
            _hoofClip.SetData(data, 0);
            return _hoofClip;
        }
    }
}
