using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Core
{
    /// <summary>
    /// Klavye/fare ve oyun kolu (gamepad) girdisini tek yerden okuyan ortak yardımcı.
    /// Hub sahneleri ve tüm mini oyunlar girdiyi buradan okur;
    /// böylece hepsi aynı tuş düzenini paylaşır.
    ///
    /// Tuş düzeni (klavye / Xbox kolu adlarıyla):
    ///   Yürü        : WASD, yön tuşları   / sol çubuk
    ///   Bak         : fare                / sağ çubuk
    ///   Koş         : Shift               / sol çubuğa basma (L3) ya da B
    ///   Etkileşim   : F                   / X
    ///   Saldır/Fırlat: sol fare, Space    / RT ya da A
    ///   İkincil     : sağ fare            / LT
    ///   Onayla      : Enter               / A
    ///   Yeniden     : R                   / Y
    ///   Çıkış       : Tab                 / View (Back/Select)
    ///   Ritim şeritleri 1-4: D F J K      / LT LB RB RT
    ///   Seçenek 1-4 : 1 2 3 4             / yön tuşları Yukarı, Sağ, Aşağı, Sol
    /// </summary>
    public static class GameInput
    {
        public const float StickDeadzone = 0.18f;

        /// <summary>Sağ çubukla bakış hızı (derece/sn).</summary>
        public static float GamepadLookSpeed = 150f;

        private static bool _lastUsedGamepad;

        /// <summary>En son kullanılan aygıt oyun kolu muydu? (ipuçlarını seçmek için)</summary>
        public static bool UsingGamepad
        {
            get
            {
                Gamepad pad = Gamepad.current;
                if (pad == null)
                {
                    _lastUsedGamepad = false;
                    return false;
                }

                Keyboard kb = Keyboard.current;
                Mouse mouse = Mouse.current;
                bool kbmActive = (kb != null && kb.anyKey.wasPressedThisFrame)
                    || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.delta.ReadValue().sqrMagnitude > 4f));
                bool padActive = pad.leftStick.ReadValue().sqrMagnitude > 0.1f
                    || pad.rightStick.ReadValue().sqrMagnitude > 0.1f
                    || pad.buttonSouth.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame
                    || pad.buttonNorth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
                    || pad.rightTrigger.wasPressedThisFrame || pad.leftTrigger.wasPressedThisFrame
                    || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame
                    || pad.dpad.ReadValue().sqrMagnitude > 0.1f;

                if (padActive) _lastUsedGamepad = true;
                else if (kbmActive) _lastUsedGamepad = false;
                return _lastUsedGamepad;
            }
        }

        /// <summary>Aktif aygıta göre ipucu metni seçer: Hint("[E] Al", "[X] Al").</summary>
        public static string Hint(string keyboardText, string gamepadText)
        {
            return UsingGamepad ? gamepadText : keyboardText;
        }

        // ------------------------------------------------------------------
        // Hareket / bakış
        // ------------------------------------------------------------------

        /// <summary>x = sağa/sola, y = ileri/geri; uzunluk en fazla 1.</summary>
        public static Vector2 Move
        {
            get
            {
                Vector2 v = Vector2.zero;
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1f;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1f;
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1f;
                }

                Gamepad pad = Gamepad.current;
                if (pad != null)
                {
                    Vector2 stick = pad.leftStick.ReadValue();
                    if (stick.magnitude > StickDeadzone) v += stick;
                }

                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        /// <summary>Sağ çubuk bakışı, derece/sn cinsinden (x = yaw, y = yukarı pozitif). Kol yoksa sıfır.</summary>
        public static Vector2 GamepadLook
        {
            get
            {
                Gamepad pad = Gamepad.current;
                if (pad == null) return Vector2.zero;
                Vector2 stick = pad.rightStick.ReadValue();
                float mag = stick.magnitude;
                if (mag < StickDeadzone) return Vector2.zero;
                // Küçük hareketlerde hassas, tam itişte hızlı (karesel eğri)
                float scaled = Mathf.InverseLerp(StickDeadzone, 1f, mag);
                return stick / mag * (scaled * scaled * GamepadLookSpeed);
            }
        }

        public static bool SprintHeld
        {
            get
            {
                Keyboard kb = Keyboard.current;
                Gamepad pad = Gamepad.current;
                return (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed))
                    || (pad != null && (pad.leftStickButton.isPressed || pad.buttonEast.isPressed));
            }
        }

        public static bool JumpPressed
        {
            get
            {
                Keyboard kb = Keyboard.current;
                Gamepad pad = Gamepad.current;
                return (kb != null && kb.spaceKey.wasPressedThisFrame)
                    || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            }
        }

        // ------------------------------------------------------------------
        // Eylemler
        // ------------------------------------------------------------------

        public static bool InteractPressed
        {
            get
            {
                Keyboard kb = Keyboard.current;
                Gamepad pad = Gamepad.current;
                return (kb != null && kb.eKey.wasPressedThisFrame)
                    || (pad != null && pad.buttonWest.wasPressedThisFrame);
            }
        }

        public static bool InteractHeld
        {
            get
            {
                Keyboard kb = Keyboard.current;
                Gamepad pad = Gamepad.current;
                return (kb != null && kb.eKey.isPressed)
                    || (pad != null && pad.buttonWest.isPressed);
            }
        }

        /// <summary>Kol üzerinden saldırı/fırlatma basıldı mı (RT ya da A)?</summary>
        public static bool GamepadAttackPressed
        {
            get
            {
                Gamepad pad = Gamepad.current;
                return pad != null && (pad.rightTrigger.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame);
            }
        }

        public static bool GamepadAttackReleased
        {
            get
            {
                Gamepad pad = Gamepad.current;
                return pad != null && (pad.rightTrigger.wasReleasedThisFrame || pad.buttonSouth.wasReleasedThisFrame);
            }
        }

        /// <summary>Sol fare ya da koldan RT/A. (Space dahil değil; isteyen oyun ayrıca ekler.)</summary>
        public static bool AttackPressed
        {
            get
            {
                Mouse mouse = Mouse.current;
                return (mouse != null && mouse.leftButton.wasPressedThisFrame) || GamepadAttackPressed;
            }
        }

        public static bool AttackReleased
        {
            get
            {
                Mouse mouse = Mouse.current;
                return (mouse != null && mouse.leftButton.wasReleasedThisFrame) || GamepadAttackReleased;
            }
        }

        /// <summary>İkincil eylem basılı mı (ör. arkaya bakma, nişan): sağ fare / LT.</summary>
        public static bool SecondaryHeld
        {
            get
            {
                Mouse mouse = Mouse.current;
                Gamepad pad = Gamepad.current;
                return (mouse != null && mouse.rightButton.isPressed)
                    || (pad != null && pad.leftTrigger.isPressed);
            }
        }

        /// <summary>Saldırı basılı tutuluyor mu: sol fare / RT ya da A.</summary>
        public static bool AttackHeld
        {
            get
            {
                Mouse mouse = Mouse.current;
                Gamepad pad = Gamepad.current;
                return (mouse != null && mouse.leftButton.isPressed)
                    || (pad != null && (pad.rightTrigger.isPressed || pad.buttonSouth.isPressed));
            }
        }

        public static bool ExitPressed
        {
            get
            {
                Keyboard kb = Keyboard.current;
                Gamepad pad = Gamepad.current;
                return (kb != null && kb.tabKey.wasPressedThisFrame)
                    || (pad != null && pad.selectButton.wasPressedThisFrame);
            }
        }

        public static bool ConfirmPressed
        {
            get
            {
                Keyboard kb = Keyboard.current;
                Gamepad pad = Gamepad.current;
                return (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            }
        }

        public static bool RetryPressed
        {
            get
            {
                Keyboard kb = Keyboard.current;
                Gamepad pad = Gamepad.current;
                return (kb != null && kb.rKey.wasPressedThisFrame)
                    || (pad != null && pad.buttonNorth.wasPressedThisFrame);
            }
        }

        /// <summary>Ritim şeridi (0-3): D F J K / LT LB RB RT.</summary>
        public static bool LanePressed(int lane)
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            switch (lane)
            {
                case 0:
                    return (kb != null && kb.dKey.wasPressedThisFrame) || (pad != null && pad.leftTrigger.wasPressedThisFrame);
                case 1:
                    return (kb != null && kb.fKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
                case 2:
                    return (kb != null && kb.jKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
                case 3:
                    return (kb != null && kb.kKey.wasPressedThisFrame) || (pad != null && pad.rightTrigger.wasPressedThisFrame);
                default:
                    return false;
            }
        }

        /// <summary>Seçenek (0-3): 1 2 3 4 / yön tuşları Yukarı, Sağ, Aşağı, Sol.</summary>
        public static bool OptionPressed(int option)
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            switch (option)
            {
                case 0:
                    return (kb != null && (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame))
                        || (pad != null && pad.dpad.up.wasPressedThisFrame);
                case 1:
                    return (kb != null && (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame))
                        || (pad != null && pad.dpad.right.wasPressedThisFrame);
                case 2:
                    return (kb != null && (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame))
                        || (pad != null && pad.dpad.down.wasPressedThisFrame);
                case 3:
                    return (kb != null && (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame))
                        || (pad != null && pad.dpad.left.wasPressedThisFrame);
                default:
                    return false;
            }
        }
    }
}
