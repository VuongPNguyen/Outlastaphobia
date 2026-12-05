// Outlastaphobia - Megalophobia level: keyboard stand-in for hand movements in the desktop preview.

using Outlastaphobia.Acrophobia;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// Without a headset there are no tracked hands, so the hand sensors would never trip. Pressing H
    /// pretends the right hand jerks, so the whole sequence can be tested at a desk. Head movement needs
    /// no stand-in: walking with WASD (DesktopWalkRig) moves the head like a real step would.
    /// Only active when DesktopWalkRig is driving the head, so it never runs on a headset.
    /// </summary>
    public class DesktopMotionDebug : MonoBehaviour
    {
        public MotionDetector detector;
        [Tooltip("Speed reported for the fake hand movement, in m/s.")]
        public float simulatedSpeed = 1.5f;
        [Tooltip("How long the fake hand movement lasts, in seconds.")]
        public float simulatedSeconds = 0.5f;
        public bool showHelp = true;

        void Start()
        {
            if (!DesktopWalkRig.Active || detector == null) enabled = false;
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.hKey.wasPressedThisFrame)
                detector.InjectMotion(MotionSource.RightHand, simulatedSpeed, simulatedSeconds);
        }

        void OnGUI()
        {
            if (!showHelp) return;
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            GUI.Label(new Rect(12f, 30f, 900f, 24f),
                "Megalophobia:  H = pretend your hand moved  |  walking (or Shift-walking) counts as moving your head");
        }
    }
}
