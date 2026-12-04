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
        public float keyboardTurnSpeed = 110f;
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

            // WASD + Yön Tuşları hareket
            float forwardIn = 0f;
            float strafeIn = 0f;
            bool sprintHeld = false;
            bool jumpPressed = false;

            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) forwardIn += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) forwardIn -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) strafeIn += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) strafeIn -= 1f;

                if (kb.qKey.isPressed) _yaw -= keyboardTurnSpeed * dt;
                if (kb.eKey.isPressed) _yaw += keyboardTurnSpeed * dt;

                sprintHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
            }

            Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 moveDir = (yawRot * Vector3.forward) * forwardIn + (yawRot * Vector3.right) * strafeIn;
            bool isMoving = moveDir.sqrMagnitude > 0.001f;
            float speed = isMoving ? (sprintHeld ? sprintSpeed : walkSpeed) : 0f;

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

            // Hafif doğal yürüme kafa salınımı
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
