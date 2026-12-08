// Outlastaphobia - Megalophobia level: notices when the player moves their head or hands.

using System;
using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    public enum MotionSource { None, Head, LeftHand, RightHand, HeadTurn, NearBird }

    /// <summary>
    /// Watches the head and both hands and decides when the player has "moved".
    ///
    /// It works on SPEED, not on accumulated distance: a person standing still in a headset still sways
    /// a few centimetres, and that must never count. A sensor only trips after its (smoothed) speed has
    /// stayed above its threshold for sustainSeconds. Positions are measured in the rig's tracking space,
    /// so moving the rig itself (the one alignment during the intro) never looks like the player moving.
    /// Speeds that are physically implausible (a hand lost by tracking and found again somewhere else)
    /// are ignored instead of counted.
    /// </summary>
    [DefaultExecutionOrder(-5)]
    public class MotionDetector : MonoBehaviour
    {
        [Header("Thresholds")]
        [Tooltip("Head speed (m/s) that counts as moving.")]
        public float headSpeedThreshold = 0.3f;
        [Tooltip("Hand speed (m/s) that counts as moving.")]
        public float handSpeedThreshold = 0.5f;
        [Tooltip("Head turn speed (degrees/s) that counts as moving. 0 = turning the head never counts.")]
        public float headTurnThreshold = 0f;
        [Tooltip("How long a speed must stay above its threshold before it counts, in seconds.")]
        public float sustainSeconds = 0.2f;

        [Header("Filtering")]
        [Tooltip("Speeds above this (m/s) are treated as tracking glitches and ignored.")]
        public float maxPlausibleSpeed = 8f;
        [Tooltip("Time constant of the speed smoothing, in seconds. Filters out tracking jitter.")]
        public float smoothingSeconds = 0.06f;
        [Tooltip("Watch the hands as well as the head.")]
        public bool watchHands = true;

        [Header("Optional overrides (leave empty to use the OVRCameraRig)")]
        public Transform headOverride;
        public Transform leftHandOverride;
        public Transform rightHandOverride;
        [Tooltip("Space the positions are measured in. Defaults to the OVRCameraRig's tracking space.")]
        public Transform trackingSpaceOverride;

        /// <summary>Raised once when a sensor trips while armed. The detector disarms itself.</summary>
        public event Action<MotionSource> Moved;

        public bool Armed { get; private set; }
        public bool InGrace => Armed && Time.time < graceEndsAt;
        public MotionSource LastSource { get; private set; }

        public float HeadSpeed => sensors[0].speed;
        public float LeftHandSpeed => sensors[1].speed;
        public float RightHandSpeed => sensors[2].speed;
        public float HeadTurnSpeed => headTurn.speed;

        /// <summary>
        /// How close the player is to tripping a sensor, 0..1 (1 = at a threshold). Useful for feedback
        /// such as a warning or a darker vignette before anything actually happens.
        /// </summary>
        public float Agitation01 { get; private set; }

        class Sensor
        {
            public MotionSource source;
            public Transform target;
            public Vector3 lastPosition;
            public Quaternion lastRotation;
            public bool hasLast;
            public float speed;
            public float aboveTime;
            public float injectedSpeed;
            public float injectedUntil;
        }

        readonly Sensor[] sensors =
        {
            new Sensor { source = MotionSource.Head },
            new Sensor { source = MotionSource.LeftHand },
            new Sensor { source = MotionSource.RightHand },
        };
        readonly Sensor headTurn = new Sensor { source = MotionSource.HeadTurn };

        Transform trackingSpace;
        float graceEndsAt;
        bool resolved;

        /// <summary>Starts watching. Nothing counts during the first graceSeconds.</summary>
        public void Arm(float graceSeconds)
        {
            Resolve();
            Armed = true;
            graceEndsAt = Time.time + Mathf.Max(0f, graceSeconds);
            LastSource = MotionSource.None;
            ResetSensor(headTurn);
            foreach (Sensor s in sensors) ResetSensor(s);
        }

        public void Forget()
        {
            headTurn.hasLast = false;
            foreach (Sensor s in sensors) s.hasLast = false;
        }

        public void Disarm()
        {
            Armed = false;
        }

        /// <summary>
        /// Pretends a sensor is moving at 'speed' for 'seconds'. Used by the desktop preview (there are no
        /// tracked hands without a headset) and by automated tests.
        /// </summary>
        public void InjectMotion(MotionSource source, float speed, float seconds)
        {
            Sensor s = source == MotionSource.HeadTurn ? headTurn : Find(source);
            if (s == null) return;
            s.injectedSpeed = speed;
            s.injectedUntil = Time.time + seconds;
        }

        Sensor Find(MotionSource source)
        {
            foreach (Sensor s in sensors)
                if (s.source == source) return s;
            return null;
        }

        void Resolve()
        {
            if (resolved) return;
            resolved = true;

            var rig = FindAnyObjectByType<OVRCameraRig>();
            sensors[0].target = headOverride != null ? headOverride : rig != null ? rig.centerEyeAnchor : null;
            sensors[1].target = leftHandOverride != null ? leftHandOverride : rig != null ? rig.leftHandAnchor : null;
            sensors[2].target = rightHandOverride != null ? rightHandOverride : rig != null ? rig.rightHandAnchor : null;
            trackingSpace = trackingSpaceOverride != null ? trackingSpaceOverride : rig != null ? rig.trackingSpace : null;

            if (sensors[0].target == null && Camera.main != null) sensors[0].target = Camera.main.transform;
            if (sensors[0].target == null)
                Debug.LogWarning("[Megalophobia] MotionDetector found no head to watch. Add an OVRCameraRig or a camera tagged MainCamera.");
            if (trackingSpace == null && sensors[0].target != null) trackingSpace = sensors[0].target.parent;
            headTurn.target = sensors[0].target;
        }

        static void ResetSensor(Sensor s)
        {
            s.hasLast = false;
            s.speed = 0f;
            s.aboveTime = 0f;
        }

        void Update()
        {
            Resolve();
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float smoothing = smoothingSeconds > 0f ? 1f - Mathf.Exp(-dt / smoothingSeconds) : 1f;

            SampleLinear(sensors[0], dt, smoothing);
            if (watchHands)
            {
                SampleLinear(sensors[1], dt, smoothing);
                SampleLinear(sensors[2], dt, smoothing);
            }
            else
            {
                ResetSensor(sensors[1]);
                ResetSensor(sensors[2]);
            }
            SampleAngular(headTurn, dt, smoothing);

            float agitation = Ratio(sensors[0].speed, headSpeedThreshold);
            if (watchHands)
            {
                agitation = Mathf.Max(agitation, Ratio(sensors[1].speed, handSpeedThreshold));
                agitation = Mathf.Max(agitation, Ratio(sensors[2].speed, handSpeedThreshold));
            }
            if (headTurnThreshold > 0f) agitation = Mathf.Max(agitation, Ratio(headTurn.speed, headTurnThreshold));
            Agitation01 = Mathf.Clamp01(agitation);

            if (!Armed) return;
            if (InGrace)
            {
                foreach (Sensor s in sensors) s.aboveTime = 0f;
                headTurn.aboveTime = 0f;
                return;
            }

            if (Check(sensors[0], headSpeedThreshold, dt)) return;
            if (watchHands && (Check(sensors[1], handSpeedThreshold, dt) || Check(sensors[2], handSpeedThreshold, dt))) return;
            if (headTurnThreshold > 0f) Check(headTurn, headTurnThreshold, dt);
        }

        static float Ratio(float speed, float threshold)
        {
            return threshold > 0f ? speed / threshold : 0f;
        }

        void SampleLinear(Sensor s, float dt, float smoothing)
        {
            float raw = 0f;
            if (s.target != null)
            {
                Vector3 p = trackingSpace != null ? trackingSpace.InverseTransformPoint(s.target.position) : s.target.position;
                if (s.hasLast)
                {
                    raw = (p - s.lastPosition).magnitude / dt;
                    if (raw > maxPlausibleSpeed) raw = s.speed; // a tracking jump, not a movement: keep the old reading
                }
                s.lastPosition = p;
                s.hasLast = true;
            }
            if (Time.time < s.injectedUntil) raw = Mathf.Max(raw, s.injectedSpeed);
            s.speed = Mathf.Lerp(s.speed, raw, smoothing);
        }

        void SampleAngular(Sensor s, float dt, float smoothing)
        {
            float raw = 0f;
            if (s.target != null)
            {
                Quaternion r = trackingSpace != null ? Quaternion.Inverse(trackingSpace.rotation) * s.target.rotation : s.target.rotation;
                if (s.hasLast) raw = Quaternion.Angle(s.lastRotation, r) / dt;
                s.lastRotation = r;
                s.hasLast = true;
            }
            if (Time.time < s.injectedUntil) raw = Mathf.Max(raw, s.injectedSpeed);
            s.speed = Mathf.Lerp(s.speed, raw, smoothing);
        }

        bool Check(Sensor s, float threshold, float dt)
        {
            if (threshold <= 0f) return false;
            s.aboveTime = s.speed > threshold ? s.aboveTime + dt : 0f;
            if (s.aboveTime < sustainSeconds) return false;

            Armed = false;
            LastSource = s.source;
            Moved?.Invoke(s.source);
            return true;
        }
    }
}
