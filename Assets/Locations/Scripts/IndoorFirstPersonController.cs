using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Game.Locations
{
    /// <summary>
    /// İç mekânlı mini oyunlar için birinci şahıs kontrolcüsü.
    /// <see cref="Game.Core.FirstPersonController"/> ile aynı genel API'ye sahiptir (Initialize, SetInputLocked,
    /// UnlockCursor, Yaw, WorldPosition, ForwardFlat ve aynı ayar alanları); farkları:
    ///   - Oyun kolu desteği (sol çubuk yürüyüş, sağ çubuk bakış) — girdiyi <see cref="GameInput"/> üzerinden okur.
    ///   - Q/E ile dönüş YOK (bu tuşlar etkileşimle çakışıyordu).
    /// Duvar çarpışmasını bu sınıf yapmaz; onu kullanan oyun kendi LateUpdate'inde çözer.
    /// </summary>
    public class IndoorFirstPersonController : MonoBehaviour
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
        public float minPitch = -65f;
        public float maxPitch = 65f;

        [Header("Kamera")]
        public Camera playerCamera;

        private float _yaw;
        private float _pitch;
        private float _verticalVelocity;
        private float _headBobPhase;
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

            // Oyun kolu ile bakış (imleç kilidinden bağımsız)
            Vector2 padLook = GameInput.GamepadLook;
            if (padLook.sqrMagnitude > 0f)
            {
                _yaw += padLook.x * dt;
                _pitch = Mathf.Clamp(_pitch - padLook.y * 0.7f * dt, minPitch, maxPitch);
            }

            Vector2 move = GameInput.Move;
            bool sprintHeld = GameInput.SprintHeld;
            bool jumpPressed = jumpVelocity > 0f && GameInput.JumpPressed;

            Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 moveDir = (yawRot * Vector3.forward) * move.y + (yawRot * Vector3.right) * move.x;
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

            if (isGrounded && isMoving)
            {
                _headBobPhase += dt * (sprintHeld ? 12.5f : 8.5f);
            }

            SyncCamera(isMoving, sprintHeld, isGrounded);
        }

        private void SyncCamera(bool isMoving, bool isSprinting, bool isGrounded)
        {
            if (playerCamera == null) return;
            float bobAmp = (isGrounded && isMoving) ? (isSprinting ? 0.055f : 0.032f) : 0f;
            float bobY = Mathf.Sin(_headBobPhase) * bobAmp;

            playerCamera.transform.position = transform.position + new Vector3(0f, eyeHeight + bobY, 0f);
            playerCamera.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }

        private void SyncCameraImmediate()
        {
            if (playerCamera == null) return;
            playerCamera.transform.position = transform.position + new Vector3(0f, eyeHeight, 0f);
            playerCamera.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }
    }
}
