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
        [Tooltip("Adımlarla yana sallanma genliği (metre).")]
        public float headSwayAmount = 0.045f;
        [Tooltip("Her adımdaki aşağı-yukarı iniş genliği (metre).")]
        public float headBobAmount = 0.05f;
        [Tooltip("Adımlarla kameranın yana yatma açısı (derece).")]
        public float headRollDegrees = 1.1f;

        private float _yaw;
        private float _pitch;
        private float _verticalVelocity;
        private float _headBobPhase;
        private float _bobBlend;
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

        public void SetInputLocked(bool locked)
        {
            _inputLocked = locked;
            if (locked)
            {
                UnlockCursor();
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

        private void Update()
        {
            if (_inputLocked) return;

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

            // Yürüme efekti: adım ritminde yana sallanma + hafif yatma; durunca yumuşakça söner.
            bool walking = isGrounded && isMoving;
            float targetBlend = walking ? (sprintHeld ? 1.45f : 1f) * moveAmount : 0f;
            _bobBlend = Mathf.MoveTowards(_bobBlend, targetBlend, dt * (walking ? 4f : 3f));
            if (walking)
            {
                // Bir tam faz (2π) = iki adım (sol + sağ).
                _headBobPhase += dt * (sprintHeld ? 6.6f : 4.6f) * Mathf.PI * 0.5f * (0.6f + 0.4f * moveAmount);
            }
            else if (_bobBlend <= 0.001f)
            {
                _headBobPhase = 0f;
            }

            SyncCamera();
        }

        private void SyncCamera()
        {
            if (playerCamera == null) return;
            float k = headBobEnabled ? _bobBlend : 0f;
            float sway = Mathf.Sin(_headBobPhase) * headSwayAmount * k;                 // yana
            float bobY = -Mathf.Abs(Mathf.Cos(_headBobPhase)) * headBobAmount * k       // her adımda aşağı-yukarı
                         + headBobAmount * 0.5f * k;
            float roll = -Mathf.Sin(_headBobPhase) * headRollDegrees * k;              // adımla birlikte yatma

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
