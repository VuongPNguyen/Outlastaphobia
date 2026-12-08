using System;
using Outlastaphobia.Acrophobia;
using Outlastaphobia.Megalophobia;
using UnityEngine;

namespace Outlastaphobia.Interaction
{
    [RequireComponent(typeof(EdgeVignette))]
    public class HubPlayer : MonoBehaviour
    {
        [Header("Walking")]
        public float maxSpeed = 1.4f;
        [Tooltip("Metres per second per second.")]
        public float acceleration = 30f;
        [Tooltip("Stick travel ignored around the centre, 0..1.")]
        [Range(0f, 0.5f)] public float deadZone = 0.17f;
        [Tooltip("Head pitch past which the top of the head gives the direction, degrees.")]
        public float pitchLimit = 78f;
        [Tooltip("Fastest the walking direction follows the head while the stick is held, degrees per second.")]
        public float followDegreesPerSecond = 120f;
        [Tooltip("How eagerly the walking direction follows the head. Lower ignores glances more.")]
        public float followGain = 2f;
        [Tooltip("The head is kept inside this rectangle (world x and z).")]
        public Vector2 boundsMin = new Vector2(-3.6f, -9.6f);
        public Vector2 boundsMax = new Vector2(3.6f, 9.6f);

        [Header("Snap turn")]
        [Tooltip("Degrees per flick of the right stick.")]
        public float snapAngle = 45f;

        public Func<Vector2> ReadTurn = StickLocomotion.RightStick;
        public Func<bool> TurnConnected = StickLocomotion.RightConnected;
        public Func<bool> CanTurn = () => true;

        [Header("Comfort vignette")]
        [Tooltip("Edge darkening at full speed, 0..1.")]
        [Range(0f, 1f)] public float vignetteStrength = 0.75f;
        public float fadeInSeconds = 0.15f;
        public float fadeOutSeconds = 0.4f;

        public Func<Vector2> ReadStick = () =>
        {
            Vector2 stick = OVRInput.Get(OVRInput.RawAxis2D.LThumbstick);
            return stick != Vector2.zero ? stick : OVRInput.Get(OVRInput.RawAxis2D.LThumbstick, OVRInput.Controller.Touch);
        };
        public Func<bool> CanWalk = () => true;

        public float Heading { get; private set; }

        EdgeVignette vignette;
        DesktopWalkRig desktop;
        PlayerRigRef rig;
        Vector3 velocity, lastRoot;
        float darkness;
        bool pushing, turnReady = true;

        public static float HeadYaw(Transform head, float pitchLimit)
        {
            Vector3 forward = head.forward;
            if (Mathf.Abs(forward.y) > Mathf.Sin(pitchLimit * Mathf.Deg2Rad))
                forward = forward.y < 0f ? head.up : -head.up;
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        void Start()
        {
            vignette = GetComponent<EdgeVignette>();
            desktop = GetComponent<DesktopWalkRig>();
            rig = PlayerRigRef.Find(null, GetComponentInChildren<OVRCameraRig>(true) != null ? transform : null);
            if (rig == null)
            {
                Debug.LogError("[HubPlayer] No player head found.", this);
                enabled = false;
                return;
            }
            vignette.AttachTo(rig.head);
            lastRoot = rig.root.position;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || (desktop != null && desktop.enabled)) return;
            int step = StickLocomotion.SnapStep(ReadTurn(), TurnConnected() && CanTurn(), ref turnReady);
            if (step != 0) Turn(step * snapAngle);
            if (!CanWalk())
            {
                velocity = Vector3.zero;
                pushing = false;
                return;
            }

            Vector2 stick = ReadStick();
            float amount = stick.magnitude;
            Vector3 want = Vector3.zero;
            if (amount > deadZone)
            {
                float yaw = HeadYaw(rig.head, pitchLimit);
                if (!pushing) Heading = yaw;
                else
                {
                    float rate = Mathf.Min(followDegreesPerSecond, Mathf.Abs(Mathf.DeltaAngle(Heading, yaw)) * followGain);
                    Heading = Mathf.MoveTowardsAngle(Heading, yaw, rate * dt);
                }
                float push = Mathf.Clamp01((amount - deadZone) / (1f - deadZone));
                want = Quaternion.Euler(0f, Heading, 0f) * new Vector3(stick.x, 0f, stick.y) / amount * (push * maxSpeed);
            }
            pushing = amount > deadZone;
            velocity = Vector3.MoveTowards(velocity, want, acceleration * dt);

            Vector3 next = rig.head.position + velocity * dt;
            next.x = Mathf.Clamp(next.x, boundsMin.x, boundsMax.x);
            next.z = Mathf.Clamp(next.z, boundsMin.y, boundsMax.y);
            Vector3 delta = next - rig.head.position;
            delta.y = 0f;
            rig.root.position += delta;
        }

        void Turn(float angle)
        {
            Vector3 before = rig.root.position;
            rig.root.RotateAround(rig.head.position, Vector3.up, angle);
            lastRoot += rig.root.position - before;
            Heading += angle;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 moved = rig.root.position - lastRoot;
            lastRoot = rig.root.position;
            moved.y = 0f;
            float speed = moved.magnitude > 0.5f ? 0f : moved.magnitude / dt;
            float target = vignetteStrength * Mathf.Clamp01(speed / maxSpeed);
            float seconds = target > darkness ? fadeInSeconds : fadeOutSeconds;
            darkness = Mathf.MoveTowards(darkness, target, vignetteStrength / Mathf.Max(0.01f, seconds) * dt);
            vignette.Baseline = darkness;
        }
    }
}
