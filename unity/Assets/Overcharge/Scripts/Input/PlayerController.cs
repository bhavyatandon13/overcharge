using UnityEngine;
using UnityEngine.InputSystem;

namespace Overcharge
{
    /// <summary>
    /// Turns keyboard, gamepad or touch input into a KartInputState for the player's kart.
    /// Touch: the kart accelerates by itself; hold the on-screen buttons to steer, drift and brake.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public KartController kart;
        public KartRacer racer;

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
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                steer += gp.leftStick.x.ReadValue();
                throttle = Mathf.Max(throttle, gp.rightTrigger.ReadValue());
                brake = Mathf.Max(brake, gp.leftTrigger.ReadValue());
                if (gp.rightShoulder.isPressed) drift = true;
            }

            if (TouchState.Visible)
            {
                steer += TouchState.Steer;
                if (TouchState.Brake) brake = 1f; else throttle = 1f; // auto-accelerate unless braking
                if (TouchState.Drift) drift = true;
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
