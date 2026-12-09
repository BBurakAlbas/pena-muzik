using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Riff
{
    // Klavye + gamepad girişlerini tek yerde toplar (Input System, yeni API).
    public static class GameInput
    {
        public static Vector2 Move
        {
            get
            {
                var v = Vector2.zero;
                var k = Keyboard.current;
                if (k != null)
                {
                    if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1;
                    if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1;
                    if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1;
                    if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1;
                }
                var g = Gamepad.current;
                if (g != null) v += g.leftStick.ReadValue();
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        public static bool Run => Held(Key.LeftShift) || (Gamepad.current?.rightTrigger.isPressed ?? false);
        public static bool Interact => Down(Key.E) || Pad(g => g.buttonSouth);
        public static bool Punch => Down(Key.F) || Down(Key.Space) || Pad(g => g.buttonWest);
        public static bool Cycle => Down(Key.Q) || Pad(g => g.buttonNorth);
        public static bool Pause => Down(Key.Escape) || Pad(g => g.startButton);
        public static float Zoom => Mouse.current?.scroll.ReadValue().y ?? 0f;

        static bool Held(Key key) => Keyboard.current != null && Keyboard.current[key].isPressed;
        static bool Down(Key key) => Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
        static bool Pad(System.Func<Gamepad, ButtonControl> f) => Gamepad.current != null && f(Gamepad.current).wasPressedThisFrame;
    }
}
