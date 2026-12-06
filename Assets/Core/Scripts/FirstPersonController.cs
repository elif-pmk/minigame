using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Game.Core
{
    /// <summary>
    /// Tüm proje genelinde (Ana Dünya, Rüya Alemi ve FPS mini-game'ler) ortak kullanılan
    /// New Input System uyumlu Birinci Şahıs (First-Person View) yürüyüş/koşu kontrolcüsü.
    /// </summary>
    public class FirstPersonController : MonoBehaviour
    {
        /// <summary>
        /// Hikâye sahnelerinde Space ile boş alanda zıplama hızı (yaklaşık 0.55 m tepe; iç mekânlarda kafa tavana değmez).
        /// Sahneler zıplamayı kapatmak yerine <c>jumpVelocity = StoryJumpVelocity</c> kullanır.
        /// </summary>
        public const float StoryJumpVelocity = 5.0f;

        [Header("Hareket Ayarları")]
        public float eyeHeight = 1.66f;
        public float walkSpeed = 6.5f;
        public float sprintSpeed = 11.0f;
        public float jumpVelocity = 7.8f;
        public float gravity = 22f;
        public float worldBoundaryRadius = 85f;

        [Header("Bakış Ayarları")]
        public float mouseSensitivity = 0.16f;
        [Tooltip("Kullanılmıyor: Q/E ile dönüş kaldırıldı (etkileşim tuşlarıyla çakışıyordu). Eski sahne verisi bozulmasın diye duruyor.")]
        public float keyboardTurnSpeed = 110f;
        public float minPitch = -65f;
        public float maxPitch = 65f;

        [Header("Kamera")]
        public Camera playerCamera;

        [Header("Yürüme Efekti (kafa sallanması)")]
        public bool headBobEnabled = true;
        [Tooltip("Adımlarla yana sallanma genliği (metre). Sarhoş hissi vermesin diye en fazla 0.012 uygulanır.")]
        public float headSwayAmount = 0.008f;
        [Tooltip("Her adımdaki aşağı-yukarı iniş genliği (metre, tepe-tepe).")]
        public float headBobAmount = 0.025f;
        [Tooltip("Adımlarla kameranın yana yatma açısı (derece). Sarhoş hissi vermesin diye en fazla 0.3 uygulanır.")]
        public float headRollDegrees = 0f;

        private const float MaxHeadSway = 0.012f;
        private const float MaxHeadRoll = 0.3f;

        private float _yaw;
        private float _pitch;
        private float _verticalVelocity;
        private float _headBobPhase;
        private float _bobBlend;
        private float _stepRate;
        private bool _inputLocked;

        public float Yaw => _yaw;
        public Vector3 WorldPosition => transform.position;
        public Vector3 ForwardFlat => Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;

        public void Initialize(Camera cam, Vector3 spawnPos, float startYaw)
        {
            playerCamera = cam != null ? cam : Camera.main;
            transform.position = spawnPos;
            _yaw = startYaw;
            _pitch = 0f;
            _verticalVelocity = 0f;
            SyncCameraImmediate();
        }

        /// <summary>Oyuncu yerde mi (zemin her zaman y=0)?</summary>
        public bool IsGrounded => transform.position.y <= 0.001f && _verticalVelocity <= 0f;

        /// <summary>
        /// Dikey hızı sıfırlar (ör. WindowVault oyuncuyu taşıdıktan sonra aynı karede başlamış bir zıplama
        /// inişte ikinci bir sekme yapmasın).
        /// </summary>
        public void ResetVerticalVelocity()
        {
            _verticalVelocity = 0f;
        }

        /// <summary>Girdi kilitli mi?</summary>
        public bool IsInputLocked => _inputLocked;

        /// <summary>Kilit "yumuşak" mı (sol tıkla geri alınabilir)? Kilitli değilken false.</summary>
        public bool IsSoftLocked => _inputLocked && _softLock;

        /// <summary>
        /// Oyuncu kontrolü sol tıkla geri aldığında (yumuşak kilit açıldı) çağrılır. Sahne kendi "kilitli" bayrağını
        /// buna göre güncelleyebilir. Her sahne yüklenişinde temizlenir.
        /// </summary>
        public static event System.Action<FirstPersonController> ControlRecovered;

        private bool _softLock;
        private float _lockedAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ControlRecovered = null;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoadedClear;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoadedClear;
        }

        private static void OnSceneLoadedClear(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
        {
            if (m == UnityEngine.SceneManagement.LoadSceneMode.Single) ControlRecovered = null;
        }

        /// <summary>
        /// Eski davranış: SERT kilit (sinematik, diyalog, seçim paneli…). Sol tık bu kilidi asla açmaz;
        /// yalnızca sahne SetInputLocked(false) ile açar.
        /// </summary>
        public void SetInputLocked(bool locked)
        {
            SetInputLocked(locked, false);
        }

        /// <summary>
        /// <paramref name="softLock"/> true: YUMUŞAK kilit (kararmadan açılış, giriş bekleyişi gibi gerçekte hiçbir
        /// sinematiğin gerektirmediği kilitler). Ekranda bir diyalog satırı yokken (<see cref="DialogueInput.IsLineActive"/>),
        /// sol tık oyun girdisi değilken (<see cref="DialogueInput.Suppressed"/>), kart / duraklatma yokken sol tık bu
        /// kilidi açar ve imleci kilitler. Sert kilit üstüne yumuşak kilit istenirse sert kalır (sahne açana dek).
        /// </summary>
        public void SetInputLocked(bool locked, bool softLock)
        {
            if (locked)
            {
                // Zaten sert kilitliyken yumuşak kilit istemek kilidi gevşetmez.
                bool keepHard = _inputLocked && !_softLock;
                if (!_inputLocked) _lockedAt = Time.unscaledTime;
                _softLock = softLock && !keepHard;
                _inputLocked = true;
                UnlockCursor();
            }
            else
            {
                _inputLocked = false;
                _softLock = false;
            }
        }

        public void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnDisable()
        {
            UnlockCursor();
        }

        /// <summary>
        /// Yumuşak kilitte sol tıkla kontrolü geri alma. Gerçek bir sinematik / diyalog bu kilide ihtiyaç duymuyorsa çalışır:
        /// satır ekranda değil, sol tık oyun girdisi değil, kart / duraklatma (timeScale 0) yok, UI'ye tıklanmadı,
        /// kilit en az 0.4 sn'dir sürüyor (kilitlendiği karedeki tık kilidi hemen açmasın).
        /// </summary>
        private bool TryRecoverFromSoftLock()
        {
            if (!_softLock) return false;
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return false;
            if (Time.timeScale <= 0f || MissionBriefing.BlocksInput) return false;
            if (DialogueInput.Suppressed || DialogueInput.IsLineActive) return false;
            if (Time.unscaledTime - _lockedAt < 0.4f) return false;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;

            _inputLocked = false;
            _softLock = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ControlRecovered?.Invoke(this);
            return true;
        }

        private void Update()
        {
            if (_inputLocked && !TryRecoverFromSoftLock()) return;

            float dt = Time.deltaTime;
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                UnlockCursor();
            }

            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUI)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }

            // Fare ile bakış
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw += delta.x * mouseSensitivity;
                _pitch = Mathf.Clamp(_pitch - delta.y * mouseSensitivity, minPitch, maxPitch);
            }

            // Oyun kolu ile bakış (sağ çubuk; imleç kilidinden bağımsız)
            Vector2 padLook = GameInput.GamepadLook;
            if (padLook.sqrMagnitude > 0f)
            {
                _yaw += padLook.x * dt;
                _pitch = Mathf.Clamp(_pitch - padLook.y * 0.7f * dt, minPitch, maxPitch);
            }

            // Hareket: WASD / yön tuşları / sol çubuk (ortak GameInput üzerinden)
            Vector2 moveIn = GameInput.Move;
            bool sprintHeld = GameInput.SprintHeld;
            bool jumpPressed = jumpVelocity > 0f && GameInput.JumpPressed;

            Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 moveDir = (yawRot * Vector3.forward) * moveIn.y + (yawRot * Vector3.right) * moveIn.x;
            float moveAmount = Mathf.Clamp01(moveDir.magnitude);
            bool isMoving = moveAmount > 0.03f;
            float speed = isMoving ? (sprintHeld ? sprintSpeed : walkSpeed) * moveAmount : 0f;

            Vector3 pos = transform.position;
            if (isMoving)
            {
                Vector3 step = moveDir.normalized * (speed * dt);
                pos.x += step.x;
                pos.z += step.z;
            }

            // Zıplama & Yerçekimi
            bool isGrounded = pos.y <= 0.001f;
            if (isGrounded && jumpPressed)
            {
                _verticalVelocity = jumpVelocity;
                isGrounded = false;
            }

            if (!isGrounded || _verticalVelocity > 0f)
            {
                pos.y += _verticalVelocity * dt;
                _verticalVelocity -= gravity * dt;
                if (pos.y <= 0f)
                {
                    pos.y = 0f;
                    _verticalVelocity = 0f;
                    isGrounded = true;
                }
            }

            // Dünya sınırı
            float maxR = Mathf.Max(10f, worldBoundaryRadius);
            float distSq = pos.x * pos.x + pos.z * pos.z;
            if (distSq > maxR * maxR)
            {
                float dist = Mathf.Sqrt(distSq);
                pos.x = (pos.x / dist) * maxR;
                pos.z = (pos.z / dist) * maxR;
            }

            transform.position = pos;

            // Yürüme efekti: adım ritminde hafif aşağı-yukarı iniş; durunca / havadayken yumuşakça söner.
            bool walking = isGrounded && isMoving;
            float targetBlend = walking ? (sprintHeld ? 1.2f : 1f) * moveAmount : 0f;
            _bobBlend = Mathf.Lerp(_bobBlend, targetBlend, 1f - Mathf.Exp(-(walking ? 6f : 8f) * dt));
            if (walking)
            {
                // Bir tam faz (2π) = iki adım (sol + sağ). Tempo değişimi yumuşatılır (koşuya geçişte sıçrama olmasın).
                float targetRate = (sprintHeld ? 6.6f : 4.6f) * Mathf.PI * 0.5f * (0.6f + 0.4f * moveAmount);
                _stepRate = _stepRate <= 0f ? targetRate : Mathf.Lerp(_stepRate, targetRate, 1f - Mathf.Exp(-6f * dt));
                _headBobPhase += dt * _stepRate;
            }
            else if (_bobBlend <= 0.001f)
            {
                _headBobPhase = 0f;
                _stepRate = 0f;
            }

            SyncCamera();
        }

        private void SyncCamera()
        {
            if (playerCamera == null) return;
            float b = headBobEnabled ? _bobBlend : 0f;
            // Başlarken/dururken yumuşak giriş-çıkış (smoothstep); 1 üstü (koşu) doğrusal devam eder.
            float k = b < 1f ? b * b * (3f - 2f * b) : b;
            // Dikey iniş adım frekansında: ayak basışında (faz 0, π) en alçak, ayak üstünde (π/2) en yüksek.
            // s = sin² pürüzsüz; 1-(1-s)² ile tepe geniş, basış çukuru kısa ama yumuşak. Ortalama (5/8) çıkarılır.
            // (Eski -|cos| tepede sivri kırılma yapıyordu.)
            float s = Mathf.Sin(_headBobPhase);
            s *= s;
            float bobY = ((1f - (1f - s) * (1f - s)) - 0.625f) * headBobAmount * k;
            // Yana sallanma ve yatma adım çiftinin frekansında, çok küçük ve üst sınırlı; koşuda büyümez.
            float sideK = Mathf.Min(k, 1f);
            float sway = Mathf.Sin(_headBobPhase) * Mathf.Min(headSwayAmount, MaxHeadSway) * sideK;
            float roll = -Mathf.Sin(_headBobPhase) * Mathf.Min(headRollDegrees, MaxHeadRoll) * sideK;

            Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 offset = yawRot * new Vector3(sway, eyeHeight + bobY, 0f);
            playerCamera.transform.position = transform.position + offset;
            playerCamera.transform.rotation = Quaternion.Euler(_pitch, _yaw, roll);
        }

        private void SyncCameraImmediate()
        {
            if (playerCamera == null) return;
            playerCamera.transform.position = transform.position + new Vector3(0f, eyeHeight, 0f);
            playerCamera.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }
    }
}
