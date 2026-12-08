// Outlastaphobia - Megalophobia level: walking round the plaza with the left thumbstick.

using System;
using Outlastaphobia.Acrophobia;
using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// Lets the player walk round the plaza on a headset: left stick moves (in the direction the head faces,
    /// at walking pace or slower; push the stick only a little to creep), right stick turns in snaps.
    /// It moves the rig root, and keeps the head inside the plaza. The level turns it on only while the
    /// player is free to move (Allow Move).
    /// Nothing happens while the keyboard-and-mouse preview (DesktopWalkRig) is driving the head: there,
    /// WASD walks (Shift to creep).
    /// </summary>
    public class StickLocomotion : MonoBehaviour
    {
        [Tooltip("Fastest walking speed, m/s (stick pushed all the way).")]
        public float maxSpeed = 1.4f;
        [Tooltip("Stick travel ignored around the centre, 0..1.")]
        public float deadZone = 0.15f;
        [Tooltip("How quickly the speed follows the stick, m/s per second.")]
        public float acceleration = 5f;
        [Tooltip("Turn in steps with the right stick.")]
        public bool snapTurn = true;
        public float snapAngle = 30f;
        [Tooltip("The head is kept inside this rectangle (world x and z).")]
        public Vector2 boundsMin = new Vector2(-60f, -15f);
        public Vector2 boundsMax = new Vector2(60f, 60f);

        /// <summary>The level allows walking only during the countdown.</summary>
        public bool AllowMove { get; set; }

        /// <summary>Current walking speed from the stick, m/s.</summary>
        public float Speed { get; private set; }

        public Func<Vector2> ReadTurn = RightStick;
        public Func<bool> TurnConnected = RightConnected;

        Transform head, rigRoot;
        Vector3 velocity;
        bool snapReady = true;

        public void Bind(Transform playerHead, Transform playerRigRoot)
        {
            head = playerHead;
            rigRoot = playerRigRoot;
        }

        public static Vector2 RightStick()
        {
            Vector2 stick = OVRInput.Get(OVRInput.RawAxis2D.RThumbstick);
            return stick != Vector2.zero ? stick : OVRInput.Get(OVRInput.RawAxis2D.RThumbstick, OVRInput.Controller.Touch);
        }

        public static bool RightConnected() => OVRInput.IsControllerConnected(OVRInput.Controller.RTouch);

        public static int SnapStep(Vector2 stick, bool connected, ref bool ready)
        {
            float x = Mathf.Abs(stick.x);
            if (!connected || x < 0.3f)
            {
                ready = true;
                return 0;
            }
            if (!ready || x <= 0.8f || x <= Mathf.Abs(stick.y)) return 0;
            ready = false;
            return stick.x > 0f ? 1 : -1;
        }

        public void Turn(float angle)
        {
            if (head == null || rigRoot == null) return;
            rigRoot.RotateAround(head.position, Vector3.up, angle);
            velocity = Quaternion.Euler(0f, angle, 0f) * velocity;
            var detector = GetComponent<MotionDetector>();
            if (detector != null) detector.Forget();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (DesktopWalkRig.Active || head == null || rigRoot == null || dt <= 0f)
            {
                Speed = 0f;
                velocity = Vector3.zero;
                return;
            }

            Vector2 stick = AllowMove ? OVRInput.Get(OVRInput.RawAxis2D.LThumbstick) : Vector2.zero;
            float amount = stick.magnitude;
            stick = amount < deadZone ? Vector2.zero : stick / amount * Mathf.Clamp01((amount - deadZone) / (1f - deadZone));

            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 want = (forward * stick.y + right * stick.x) * maxSpeed;
            velocity = Vector3.MoveTowards(velocity, want, acceleration * dt);

            Vector3 next = head.position + velocity * dt;
            next.x = Mathf.Clamp(next.x, boundsMin.x, boundsMax.x);
            next.z = Mathf.Clamp(next.z, boundsMin.y, boundsMax.y);
            Vector3 delta = next - head.position;
            delta.y = 0f;
            rigRoot.position += delta;
            Speed = delta.magnitude / dt;

            if (!snapTurn) return;
            int step = SnapStep(ReadTurn(), AllowMove && TurnConnected(), ref snapReady);
            if (step != 0) Turn(step * snapAngle);
        }
    }
}
