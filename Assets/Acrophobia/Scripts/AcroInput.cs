// Outlastaphobia - Acrophobia level: controller / keyboard input and controller rumble.

using UnityEngine;
using UnityEngine.InputSystem;

namespace Outlastaphobia.Acrophobia
{
    /// <summary>Buttons the level listens to. Works with Touch controllers and with a keyboard in the Editor.</summary>
    public static class AcroInput
    {
        const OVRInput.RawButton ConfirmButtons =
            OVRInput.RawButton.A | OVRInput.RawButton.X | OVRInput.RawButton.RIndexTrigger | OVRInput.RawButton.LIndexTrigger;

        const OVRInput.RawButton QuitHoldButtons = OVRInput.RawButton.B | OVRInput.RawButton.Y;

        /// <summary>A / X / either trigger, or Space / Enter on the keyboard.</summary>
        public static bool ConfirmPressed()
        {
            if (OVRInput.GetDown(ConfirmButtons)) return true;
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame);
        }

        /// <summary>True while the "I want out" input is held: B or Y on a controller, or Escape on the keyboard.</summary>
        public static bool QuitHeld()
        {
            if (OVRInput.Get(QuitHoldButtons)) return true;
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.escapeKey.isPressed;
        }
    }

    /// <summary>
    /// Mixes the rumble requested by different parts of the level (hoist motor, wind, one-off pulses)
    /// and sends the strongest one to both Touch controllers every frame.
    /// </summary>
    public class AcroHaptics : MonoBehaviour
    {
        public enum Layer { Hoist = 0, Wind = 1 }

        static AcroHaptics instance;

        readonly float[] layers = new float[2];
        float pulseAmplitude;
        float pulseUntil;
        float lastSent;

        static AcroHaptics Instance
        {
            get
            {
                if (instance == null && Application.isPlaying)
                {
                    var go = new GameObject("Acrophobia Haptics");
                    instance = go.AddComponent<AcroHaptics>();
                }
                return instance;
            }
        }

        /// <summary>A continuous rumble for one source. Set it back to 0 when the source stops.</summary>
        public static void SetLayer(Layer layer, float amplitude)
        {
            // Never create the helper just to say "no rumble": this is also called while the scene is closing.
            AcroHaptics haptics = amplitude > 0.001f ? Instance : instance;
            if (haptics != null) haptics.layers[(int)layer] = Mathf.Clamp01(amplitude);
        }

        /// <summary>A short one-off rumble.</summary>
        public static void Pulse(float amplitude, float seconds)
        {
            if (amplitude <= 0.001f) return;
            AcroHaptics haptics = Instance;
            if (haptics == null) return;
            haptics.pulseAmplitude = Mathf.Clamp01(amplitude);
            haptics.pulseUntil = Time.unscaledTime + seconds;
        }

        void LateUpdate()
        {
            float amplitude = Time.unscaledTime < pulseUntil ? pulseAmplitude : 0f;
            for (int i = 0; i < layers.Length; i++) amplitude = Mathf.Max(amplitude, layers[i]);

            // Only talk to the controllers while something is (or just was) rumbling.
            if (amplitude > 0.001f || lastSent > 0.001f) Send(amplitude);
            lastSent = amplitude;
        }

        void OnDisable()
        {
            if (lastSent > 0.001f) Send(0f);
            lastSent = 0f;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        static void Send(float amplitude)
        {
            float frequency = amplitude > 0.001f ? 0.5f : 0f;
            OVRInput.SetControllerVibration(frequency, amplitude, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(frequency, amplitude, OVRInput.Controller.RTouch);
        }
    }
}
