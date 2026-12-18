using UnityEngine;
using UnityEngine.InputSystem;

namespace Overcharge
{
    /// <summary>
    /// Turns keyboard, gamepad or touch input into a KartInputState for the player's kart.
    /// Touch: the kart accelerates by itself; hold the on-screen buttons to steer, drift and brake.
    /// Keyboard: WASD/arrows, Space = drift, E = item, Q = Overdrive, R = respawn, Esc = pause.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public KartController kart;
        public KartRacer racer;
        public KartItems items;

        void Update()
        {
            float steer = 0f, throttle = 0f, brake = 0f;
            bool drift = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle = 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) brake = 1f;
                if (kb.spaceKey.isPressed) drift = true;
                if (kb.rKey.wasPressedThisFrame && racer != null) racer.Respawn();
                if (kb.eKey.wasPressedThisFrame && items != null) items.UseItem();
                if (kb.qKey.wasPressedThisFrame && items != null) items.TryOverdrive();
                if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame) Hud.TogglePause();

                // Someone is using the keyboard on a laptop that also reports a touchscreen: hide the touch pad.
                if (!Application.isMobilePlatform && kb.anyKey.wasPressedThisFrame) TouchState.Visible = false;
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                steer += gp.leftStick.x.ReadValue();
                throttle = Mathf.Max(throttle, gp.rightTrigger.ReadValue());
                brake = Mathf.Max(brake, gp.leftTrigger.ReadValue());
                if (gp.rightShoulder.isPressed) drift = true;
                if (gp.buttonSouth.wasPressedThisFrame && items != null) items.UseItem();
                if (gp.buttonNorth.wasPressedThisFrame && items != null) items.TryOverdrive();
                if (gp.startButton.wasPressedThisFrame) Hud.TogglePause();
            }

            // A real finger on the screen switches the touch controls on (desktop browsers report a touchscreen
            // device even without one, so we only trust an actual touch).
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.wasPressedThisFrame) TouchState.Visible = true;

            if (TouchState.Visible)
            {
                TiltSteering.Start();
                steer += TouchState.Steer + TiltSteering.Steer(); // buttons and tilt both work
                if (TouchState.Brake) brake = 1f; else throttle = 1f; // auto-accelerate unless braking
                if (TouchState.Drift) drift = true;
                if (TouchState.ItemTapped) { TouchState.ItemTapped = false; if (items != null) items.UseItem(); }
                if (TouchState.OverdriveTapped) { TouchState.OverdriveTapped = false; if (items != null) items.TryOverdrive(); }
            }

            kart.input = new KartInputState
            {
                throttle = throttle,
                brake = brake,
                steer = Mathf.Clamp(steer, -1f, 1f),
                drift = drift,
            };
        }
    }
}
