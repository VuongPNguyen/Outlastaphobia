// Outlastaphobia - Megalophobia level: the Sentinel, a giant head with two hands, bigger than the city.

using System;
using System.Collections;
using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    public enum SentinelState { Patrolling, Turning, Approaching, Grabbing, Holding }

    /// <summary>
    /// The giant. It has no body: a head and two hands, bigger than the buildings.
    ///
    /// It is tied to the city so its size reads: the head rides just above the rooftops below it, and
    /// the hands rest on the roofs (or the plaza) and move one at a time, hand over hand, like something
    /// enormous crawling over the city. Every time a hand comes down there is a heavy thud (Footstep).
    /// Rooftop heights come from the CityHeightField the builder fills in, so neither the head nor the
    /// hands go into a building.
    ///
    /// When it notices the player it turns, crawls towards them and grows (Approach), stopping with its
    /// face over the plaza. The grab (Grab): the face leans in and looks down at the player, one hand
    /// comes down from above and covers the sky, the other closes in front, and the fingers curl round.
    ///
    /// Size: at scale 1 the model is Base Height tall, so its size in metres is always
    /// PlayerHeight * HeightMultiplier (Patrol Height Multiplier while patrolling, growing to Final Height
    /// Multiplier as it arrives). The player's camera is never touched here.
    /// </summary>
    public class Sentinel : MonoBehaviour
    {
        [Header("Parts")]
        [Tooltip("Child that holds the head and the hands.")]
        public Transform model;
        public Transform head;
        public SentinelHand leftHand;
        public SentinelHand rightHand;
        [Tooltip("Eye renderers. Their colour changes when the Sentinel notices the player.")]
        public Renderer[] eyes;
        [ColorUsage(false, true)] public Color calmEyeColor = new Color(0.9f, 0.85f, 0.7f) * 0.6f;
        [ColorUsage(false, true)] public Color alertEyeColor = new Color(1f, 0.25f, 0.12f) * 3f;

        [Header("Size")]
        [Tooltip("Height of the model at scale 1 (model units).")]
        public float baseHeight = 1.78f;
        [Tooltip("Size while patrolling, as a multiple of the player's height.")]
        public float patrolHeightMultiplier = 130f;
        [Tooltip("Size when it reaches the player, as a multiple of the player's height.")]
        public float finalHeightMultiplier = 150f;
        [Tooltip("Shape of the growth over the approach. 1 = grows evenly with distance, >1 = most of the growth happens at the end.")]
        public float growthExponent = 1.6f;

        [Header("Ground (what the head and hands rest on)")]
        [Tooltip("Rooftop heights of the city. Where it has no data (or it is missing) the ground is at height 0.")]
        public CityHeightField city;
        [Tooltip("Half the height of the skull, in model units: the head stays this far (plus the clearance) above what is under it.")]
        public float headHalfHeight = 0.53f;
        [Tooltip("Gap between the bottom of the head and the rooftops below it, in model units.")]
        public float headClearance = 0.04f;
        [Tooltip("Radius around the head that is checked for rooftops, in model units.")]
        public float headFootprint = 0.45f;
        [Tooltip("Seconds the head takes to rise or sink to a new rooftop height.")]
        public float altitudeSmoothing = 1.2f;

        [Header("Patrol")]
        [Tooltip("Points the head moves between (only x and z are used).")]
        public Transform[] waypoints;
        [Tooltip("Patrol speed in m/s.")]
        public float patrolSpeed = 6f;
        [Tooltip("How fast it turns while patrolling, in degrees per second.")]
        public float patrolTurnRate = 16f;
        [Tooltip("Pause at each waypoint, in seconds.")]
        public float waypointPause = 4f;
        [Tooltip("How far the head looks left and right while patrolling, in degrees.")]
        public float lookAroundAngle = 35f;
        [Tooltip("Seconds for one full left-right look.")]
        public float lookAroundPeriod = 8f;
        [Tooltip("How far the head tilts down while patrolling, in degrees: it searches the streets below.")]
        public float patrolLookDownAngle = 28f;
        [Tooltip("Slow up-down drift of the head, in model units.")]
        public float hoverBob = 0.012f;
        public float hoverPeriod = 5f;

        [Header("Hands (hand over hand)")]
        [Tooltip("How far each hand rests to the side of the head, in model units.")]
        public float handSideOffset = 0.5f;
        [Tooltip("Side offset multiplier when it has arrived: the hands come in so they land on the plaza, not on the buildings beside it.")]
        public float arrivedHandSpread = 0.6f;
        [Tooltip("How far ahead of the head the hands rest, in model units.")]
        public float handForwardOffset = 0.22f;
        [Tooltip("A hand is moved once it is this far from where it should rest, in model units.")]
        public float handStepDistance = 0.2f;
        [Tooltip("Seconds to lift a hand and put it down again.")]
        public float handStepSeconds = 1.1f;
        [Tooltip("How far from its usual spot a hand may go to find a roof near the height of the chin, in model units.")]
        public float handSearchRadius = 0.25f;
        [Tooltip("How high a hand is lifted between rooftops, in model units.")]
        public float handLift = 0.12f;
        [Tooltip("Finger curl of a hand resting on a roof.")]
        [Range(0f, 1f)] public float plantedCurl = 0.1f;
        [Tooltip("Strength of a hand landing while patrolling, 0..1 (far away: heard more than felt).")]
        public float patrolStepStrength = 0.12f;

        [Header("Alert")]
        [Tooltip("Seconds to turn and face the player after being alerted.")]
        public float turnSeconds = 1.6f;
        [Tooltip("The farthest the head may turn away from the body to look at the player, in degrees.")]
        public float maxHeadAngle = 75f;

        [Header("Approach")]
        [Tooltip("Seconds from the end of the turn until it reaches the player.")]
        public float approachSeconds = 12f;
        [Tooltip("Where the head stops, as a horizontal distance from the player in model units (multiplied by the final scale).")]
        public float stopDistance = 0.45f;
        [Tooltip("World direction from the player in which it comes to rest: over the open plaza, so it can sink right down.")]
        public Vector3 arrivalDirection = Vector3.forward;

        [Header("Grab")]
        [Tooltip("Seconds for the whole grab: face leans in, a hand covers the sky, the other closes in front.")]
        public float grabSeconds = 6.5f;
        [Tooltip("Where the face comes to, in model units from the player's eyes: this far towards the Sentinel...")]
        public float grabFaceForward = 0.45f;
        [Tooltip("...and this far up. It looks down at the player from there.")]
        public float grabFaceUp = 0.52f;
        [Tooltip("Gap between the player's head and the palm that comes down from above, in metres.")]
        public float palmAboveGap = 1.2f;
        [Tooltip("Gap between the player's eyes and the palm that closes in front, in metres.")]
        public float palmFrontGap = 1.0f;

        /// <summary>A heavy thud (a hand coming down): world position and strength 0..1.</summary>
        public event Action<Vector3, float> Footstep;

        public SentinelState State { get; private set; } = SentinelState.Patrolling;

        /// <summary>Player's height in metres; the level sets it once the player has been measured.</summary>
        public float PlayerHeight { get; set; } = 1.75f;

        public float HeightMultiplier { get; private set; }

        /// <summary>The Sentinel's size in metres.</summary>
        public float CurrentHeight => PlayerHeight * HeightMultiplier;

        /// <summary>0 when the approach starts, 1 when it has reached the player.</summary>
        public float Proximity01 { get; private set; }

        /// <summary>World position of the centre of the head.</summary>
        public Vector3 HeadPosition => headPos;

        // A hand is either resting (planted) or being moved from one rest to the next.
        class HandState
        {
            public SentinelHand hand;
            public float side;              // -1 left, +1 right
            public Vector3 position;        // current world position of the palm centre
            public Quaternion rotation;
            public bool stepping;
            public float t;
            public Vector3 from, to;
            public Quaternion fromRotation, toRotation;
            public float arc;
            public float landStrength;
        }

        bool initialised;
        Vector3 startPosition;
        Quaternion startRotation;
        Vector3 headLocal;                  // head centre in the model, model units
        Vector3 headPos;                    // world position of the head centre
        float yaw;
        float altitudeVelocity;
        HandState left, right;
        int waypointIndex;
        float pauseLeft;
        Transform lookTarget;
        bool posedByGrab;
        float landStrength;
        MaterialPropertyBlock eyeBlock;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        float Scale => PlayerHeight * HeightMultiplier / Mathf.Max(0.01f, baseHeight);

        void Awake()
        {
            Initialise();
            ResetToPatrol();
        }

        void Initialise()
        {
            if (initialised) return;
            initialised = true;
            startPosition = transform.position;
            startRotation = transform.rotation;
            headLocal = head != null ? head.localPosition : new Vector3(0f, 1.25f, 0f);
            left = new HandState { hand = leftHand, side = -1f };
            right = new HandState { hand = rightHand, side = 1f };
            eyeBlock = new MaterialPropertyBlock();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Puts the Sentinel back where it started, patrolling, at patrol size.</summary>
        public void ResetToPatrol()
        {
            Initialise();
            StopAllCoroutines();
            SetHeightMultiplier(patrolHeightMultiplier);
            yaw = startRotation.eulerAngles.y;
            Vector3 xz = Flat(startPosition, 0f);
            headPos = new Vector3(xz.x, HeadRestY(xz), xz.z);
            altitudeVelocity = 0f;
            waypointIndex = 0;
            pauseLeft = 0f;
            lookTarget = null;
            posedByGrab = false;
            Proximity01 = 0f;
            PlantHandsNow();
            if (head != null) head.localRotation = Quaternion.Euler(patrolLookDownAngle, 0f, 0f);
            SetEyes(calmEyeColor);
            State = SentinelState.Patrolling;
            ApplyPose();
        }

        public void SetHeightMultiplier(float multiplier)
        {
            HeightMultiplier = Mathf.Max(0.01f, multiplier);
            transform.localScale = Vector3.one * Scale;
        }

        /// <summary>Stops patrolling, looks at the target and turns to face it.</summary>
        public IEnumerator TurnToward(Transform target)
        {
            State = SentinelState.Turning;
            lookTarget = target;
            SetEyes(alertEyeColor);

            float from = yaw;
            float to = YawToward(target.position);
            float t = 0f;
            while (t < turnSeconds)
            {
                t += Time.deltaTime;
                yaw = Mathf.LerpAngle(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / turnSeconds)));
                yield return null;
            }
            yaw = to;
        }

        /// <summary>Crawls at the player hand over hand, sinking to the plaza and growing as it comes.</summary>
        public IEnumerator Approach(Transform playerHead)
        {
            State = SentinelState.Approaching;
            lookTarget = playerHead;
            Proximity01 = 0f;

            Vector3 player = Flat(playerHead.position, 0f);
            Vector3 startXZ = Flat(headPos, 0f);
            float finalScale = PlayerHeight * finalHeightMultiplier / Mathf.Max(0.01f, baseHeight);
            Vector3 endXZ = player + ArrivalDirection() * (stopDistance * finalScale);

            float t = 0f;
            float duration = Mathf.Max(0.1f, approachSeconds);
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                float eased = k * k * (3f - 2f * k); // starts slowly, keeps coming, settles at the end
                Proximity01 = eased;
                SetHeightMultiplier(Mathf.Lerp(patrolHeightMultiplier, finalHeightMultiplier, Mathf.Pow(Proximity01, growthExponent)));

                Vector3 xz = Vector3.Lerp(startXZ, endXZ, eased);
                headPos.x = xz.x;
                headPos.z = xz.z;
                // Sinks quicker than it rises while patrolling: it is coming down for you.
                headPos.y = Mathf.SmoothDamp(headPos.y, HeadRestY(xz), ref altitudeVelocity, altitudeSmoothing * 0.6f);
                yaw = YawToward(playerHead.position);
                landStrength = Mathf.Lerp(0.3f, 1f, Proximity01);
                yield return null;
            }
            Proximity01 = 1f;
            SetHeightMultiplier(finalHeightMultiplier);
        }

        /// <summary>
        /// The grab. 'progress' is called every frame with 0..1, so the level can fade out in time with it.
        /// </summary>
        public IEnumerator Grab(Transform playerHead, Action<float> progress)
        {
            State = SentinelState.Grabbing;
            lookTarget = playerHead;
            GrabSetup g = BeginGrab(playerHead.position);

            float t = 0f;
            float duration = Mathf.Max(0.1f, grabSeconds);
            float last = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                EvaluateGrab(g, k, false);
                // Heavy beats: the hand passes over, the hand comes down above, the front hand closes.
                foreach (float beat in new[] { 0.38f, 0.72f, 0.86f })
                    if (last < beat && k >= beat) Footstep?.Invoke(playerHead.position, beat < 0.5f ? 0.8f : 1f);
                last = k;
                progress?.Invoke(k);
                yield return null;
            }
            EvaluateGrab(g, 1f, false);
            progress?.Invoke(1f);
            State = SentinelState.Holding;
        }

        // ------------------------------------------------------------------ previews (Editor tools)

        /// <summary>Poses it as it is when it has just arrived in front of the player (for preview images).</summary>
        public void PoseArrived(Vector3 playerEye)
        {
            Initialise();
            SetHeightMultiplier(finalHeightMultiplier);
            Proximity01 = 1f;
            Vector3 xz = Flat(playerEye, 0f) + ArrivalDirection() * (stopDistance * Scale);
            headPos = new Vector3(xz.x, HeadRestY(xz), xz.z);
            yaw = YawToward(playerEye);
            PlantHandsNow();
            AimHead(playerEye, true);
            SetEyes(alertEyeColor);
            ApplyPose();
        }

        /// <summary>Poses it part-way through the grab, k = 0..1 (for preview images). Call PoseArrived first.</summary>
        public void PoseGrab(Vector3 playerEye, float k)
        {
            GrabSetup g = BeginGrab(playerEye);
            EvaluateGrab(g, k, true);
            AimHead(playerEye, true);
            ApplyPose();
        }

        // ------------------------------------------------------------------ the grab

        struct GrabSetup
        {
            public Vector3 eye, towardSentinel, right;
            public Vector3 headStart, faceClose, faceBack;
            public Vector3 aboveFrom, aboveHigh, aboveLow, aboveControl;
            public Vector3 frontFrom, frontClose, frontControl;
            public Quaternion aboveFromRotation, aboveRotation, frontFromRotation, frontRotation;
            public HandState above, front;
        }

        GrabSetup BeginGrab(Vector3 eye)
        {
            posedByGrab = true;
            float s = Scale;
            var g = new GrabSetup { eye = eye };
            Vector3 f = Flat(headPos - eye, 0f);
            g.towardSentinel = f.sqrMagnitude > 0.0001f ? f.normalized : -Forward();
            // The Sentinel's right, as it faces the player.
            g.right = Vector3.Cross(Vector3.up, -g.towardSentinel).normalized;
            Vector3 F = g.towardSentinel, up = Vector3.up;

            g.headStart = headPos;
            g.faceClose = eye + F * (grabFaceForward * s) + up * (grabFaceUp * s);
            g.faceBack = eye + F * ((grabFaceForward + 0.14f) * s) + up * (grabFaceUp * s); // pulls back a little to watch

            // Its right hand comes over the top and down: palm down, fingers pointing across the player.
            g.above = right;
            g.above.stepping = false;
            g.aboveFrom = right.position;
            g.aboveFromRotation = right.rotation;
            g.aboveHigh = eye + F * (0.06f * s) + up * (0.3f * s);
            g.aboveLow = eye + up * (palmAboveGap + 0.05f * s);
            g.aboveRotation = Quaternion.LookRotation(Vector3.down, -g.right);
            g.aboveControl = Vector3.Lerp(g.aboveFrom, g.aboveHigh, 0.5f) + g.right * (0.35f * s) + up * (0.25f * s);

            // Its left hand closes in front of the player: palm towards them, fingers up.
            g.front = left;
            g.front.stepping = false;
            g.frontFrom = left.position;
            g.frontFromRotation = left.rotation;
            float palmCentreUp = Mathf.Max(0.27f * s, eye.y); // keep the heel of the hand above the plaza
            g.frontClose = new Vector3(eye.x, 0f, eye.z) + F * (palmFrontGap + 0.05f * s) + up * palmCentreUp;
            g.frontRotation = Quaternion.LookRotation(-F, up);
            g.frontControl = Vector3.Lerp(g.frontFrom, g.frontClose, 0.5f) - g.right * (0.3f * s) + up * (0.15f * s);
            return g;
        }

        void EvaluateGrab(GrabSetup g, float k, bool immediateCurl)
        {
            // 1. The face leans in and looks down at the player, then pulls back a little to watch.
            float lean = Smooth(0f, 0.45f, k);
            float back = Smooth(0.5f, 0.8f, k);
            headPos = Vector3.Lerp(Vector3.Lerp(g.headStart, g.faceClose, lean), g.faceBack, back);
            yaw = YawToward(g.eye);

            // 2. One hand comes over the top and down: the sky goes.
            float over = Smooth(0.05f, 0.4f, k);
            float down = Smooth(0.4f, 0.74f, k);
            Vector3 overPos = Bezier(g.aboveFrom, g.aboveControl, g.aboveHigh, over);
            g.above.position = Vector3.Lerp(overPos, g.aboveLow, down);
            g.above.rotation = Quaternion.Slerp(g.aboveFromRotation, g.aboveRotation, Smooth(0.05f, 0.35f, k));

            // 3. The other closes in front, last of all.
            float shut = Smooth(0.5f, 0.86f, k);
            g.front.position = Bezier(g.frontFrom, g.frontControl, g.frontClose, shut);
            g.front.rotation = Quaternion.Slerp(g.frontFromRotation, g.frontRotation, Smooth(0.5f, 0.75f, k));

            // 4. The fingers curl round.
            SetCurl(g.above.hand, Mathf.Lerp(plantedCurl, 1f, Smooth(0.6f, 0.95f, k)), immediateCurl);
            SetCurl(g.front.hand, Mathf.Lerp(plantedCurl, 1f, Smooth(0.75f, 1f, k)), immediateCurl);
        }

        static void SetCurl(SentinelHand hand, float curl, bool immediate)
        {
            if (hand == null) return;
            if (immediate) hand.SetCurlImmediate(curl);
            else hand.TargetCurl = curl;
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            switch (State)
            {
                case SentinelState.Patrolling:
                    landStrength = patrolStepStrength;
                    Patrol();
                    UpdateHands();
                    break;
                case SentinelState.Turning:
                    UpdateHands();
                    break;
                case SentinelState.Approaching:
                    UpdateHands();
                    break;
            }
        }

        void LateUpdate()
        {
            if (lookTarget != null) AimHead(lookTarget.position, false);
            else LookAround();
            ApplyPose();
        }

        void Patrol()
        {
            if (waypoints != null && waypoints.Length > 0)
            {
                if (pauseLeft > 0f)
                {
                    pauseLeft -= Time.deltaTime;
                }
                else
                {
                    Transform wp = waypoints[waypointIndex % waypoints.Length];
                    if (wp == null)
                    {
                        waypointIndex++;
                    }
                    else
                    {
                        Vector3 to = Flat(wp.position - headPos, 0f);
                        if (to.magnitude < 2f)
                        {
                            waypointIndex = (waypointIndex + 1) % waypoints.Length;
                            pauseLeft = waypointPause;
                        }
                        else
                        {
                            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                            yaw = Mathf.MoveTowardsAngle(yaw, want, patrolTurnRate * Time.deltaTime);
                            // Only drifts forward once it is roughly facing the way it is going.
                            float facing = Mathf.Clamp01(Vector3.Dot(Forward(), to.normalized));
                            Vector3 move = to.normalized * Mathf.Min(to.magnitude, patrolSpeed * facing * facing * Time.deltaTime);
                            headPos += move;
                        }
                    }
                }
            }
            // Ride over the rooftops, looking a little ahead so it rises before a tall building, not into it.
            Vector3 xz = Flat(headPos, 0f);
            float rest = Mathf.Max(HeadRestY(xz), HeadRestY(xz + Forward() * (0.35f * Scale)));
            headPos.y = Mathf.SmoothDamp(headPos.y, rest, ref altitudeVelocity, altitudeSmoothing);
            // Never below what is directly under it, even while catching up.
            headPos.y = Mathf.Max(headPos.y, HeadRestY(xz) - headClearance * Scale * 0.5f);
        }

        void LookAround()
        {
            if (head == null) return;
            float yawOffset = Mathf.Sin(Time.time * Mathf.PI * 2f / Mathf.Max(0.1f, lookAroundPeriod)) * lookAroundAngle;
            float pitch = patrolLookDownAngle + 5f * Mathf.Sin(Time.time * 0.37f);
            Quaternion target = Quaternion.Euler(pitch, yawOffset, 0f);
            head.localRotation = Quaternion.Slerp(head.localRotation, target, 1f - Mathf.Exp(-1.5f * Time.deltaTime));
        }

        void AimHead(Vector3 target, bool immediate)
        {
            if (head == null || head.parent == null) return;
            Vector3 dir = target - headPos;
            if (dir.sqrMagnitude < 0.0001f) return;
            Quaternion world = Quaternion.LookRotation(dir.normalized, Vector3.up);
            Quaternion local = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * world; // the model has no rotation of its own
            local = Quaternion.RotateTowards(Quaternion.identity, local, maxHeadAngle);
            head.localRotation = immediate ? local : Quaternion.Slerp(head.localRotation, local, 1f - Mathf.Exp(-4f * Time.deltaTime));
        }

        /// <summary>Places the root so the head is at headPos, and puts the hands where they are.</summary>
        void ApplyPose()
        {
            float s = Scale;
            float bob = Application.isPlaying ? Mathf.Sin(Time.time * Mathf.PI * 2f / Mathf.Max(0.1f, hoverPeriod)) * hoverBob : 0f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.position = headPos - transform.rotation * ((headLocal + Vector3.up * bob) * s);
            if (model != null) model.localPosition = Vector3.up * bob;
            foreach (HandState h in new[] { left, right })
                if (h != null && h.hand != null) h.hand.transform.SetPositionAndRotation(h.position, h.rotation);
        }

        // ------------------------------------------------------------------ hands

        void PlantHandsNow()
        {
            foreach (HandState h in new[] { left, right })
            {
                if (h == null) continue;
                h.stepping = false;
                ChooseRest(IdealHandXZ(h.side), h.side, out h.position, out h.rotation);
                if (h.hand != null) h.hand.SetCurlImmediate(plantedCurl);
            }
        }

        void UpdateHands()
        {
            if (posedByGrab) return;
            float s = Scale;
            HandState[] hands = { left, right };

            // Start a step with the hand that is furthest from where it should be, one at a time
            // (the second may start once the first is half-way).
            HandState mover = null;
            float worst = handStepDistance * s;
            foreach (HandState h in hands)
            {
                if (h == null || h.stepping) continue;
                HandState other = h == left ? right : left;
                if (other != null && other.stepping && other.t < 0.5f) continue;
                float d = Flat(h.position - IdealHandXZ(h.side), 0f).magnitude - handSearchRadius * s * 0.5f;
                if (d > worst)
                {
                    worst = d;
                    mover = h;
                }
            }
            if (mover != null) StartStep(mover);

            foreach (HandState h in hands)
            {
                if (h == null || !h.stepping) continue;
                h.t += Time.deltaTime / Mathf.Max(0.1f, handStepSeconds);
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(h.t));
                h.position = Vector3.Lerp(h.from, h.to, e) + Vector3.up * (h.arc * Mathf.Sin(e * Mathf.PI));
                h.rotation = Quaternion.Slerp(h.fromRotation, h.toRotation, e);
                if (h.t >= 1f)
                {
                    h.stepping = false;
                    h.position = h.to;
                    h.rotation = h.toRotation;
                    Footstep?.Invoke(h.to, Mathf.Clamp01(h.landStrength));
                }
            }
        }

        void StartStep(HandState h)
        {
            float s = Scale;
            // Reach a little past where it should be, so it does not have to step again straight away.
            Vector3 ideal = IdealHandXZ(h.side);
            Vector3 lead = Flat(ideal - h.position, 0f);
            if (lead.sqrMagnitude > 0.0001f) ideal += lead.normalized * (0.06f * s);
            h.from = h.position;
            h.fromRotation = h.rotation;
            ChooseRest(ideal, h.side, out h.to, out h.toRotation);
            // Lift high enough to clear whatever is between the two rests.
            Vector3 mid = Vector3.Lerp(h.from, h.to, 0.5f);
            float between = SurfaceHeight(mid.x, mid.z) + 0.06f * s;
            h.arc = handLift * s + Mathf.Max(0f, between - Mathf.Max(h.from.y, h.to.y));
            h.t = 0f;
            h.stepping = true;
            h.landStrength = landStrength;
        }

        Vector3 IdealHandXZ(float side)
        {
            float s = Scale;
            Vector3 fwd = Forward();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float spread = handSideOffset * Mathf.Lerp(1f, arrivedHandSpread, Proximity01);
            return Flat(headPos, 0f) + right * (side * spread * s) + fwd * (handForwardOffset * s);
        }

        /// <summary>
        /// Where a hand should come down near 'ideal': it prefers a roof close to the height of the chin,
        /// so the hands grip the tops of the buildings the head is peering over instead of resting far below.
        /// </summary>
        void ChooseRest(Vector3 ideal, float side, out Vector3 position, out Quaternion rotation)
        {
            float s = Scale;
            float chin = headPos.y - headHalfHeight * s;
            PlantPose(ideal, side, out position, out rotation);
            float best = RestScore(position.y, chin, 0f, s);
            float reach = handSearchRadius * s;
            for (int ring = 1; ring <= 2; ring++)
            {
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f + ring * 0.4f;
                    Vector3 candidate = ideal + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (reach * ring / 2f);
                    PlantPose(candidate, side, out Vector3 p, out Quaternion q);
                    float score = RestScore(p.y, chin, reach * ring / 2f, s);
                    if (score < best)
                    {
                        best = score;
                        position = p;
                        rotation = q;
                    }
                }
            }
        }

        static float RestScore(float height, float chin, float offset, float s)
        {
            // Being well below the chin is bad; a little below is ideal; above the chin is worse still.
            float below = chin - 0.08f * s - height;
            float miss = below >= 0f ? below : -below * 2f;
            return miss / s + offset / s * 0.6f;
        }

        /// <summary>A hand resting palm-down on whatever is highest under it (roof or plaza).</summary>
        void PlantPose(Vector3 xz, float side, out Vector3 position, out Quaternion rotation)
        {
            float s = Scale;
            Vector3 fwd = Forward();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 fingers = (fwd + right * (side * 0.25f)).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, fingers);
            // Palm centre, fingertips, heel and both edges.
            float top = SurfaceHeight(xz.x, xz.z);
            foreach (Vector3 o in new[] { fingers * 0.4f, -fingers * 0.25f, across * 0.16f, -across * 0.16f, fingers * 0.2f + across * 0.12f, fingers * 0.2f - across * 0.12f })
            {
                Vector3 p = xz + o * s;
                top = Mathf.Max(top, SurfaceHeight(p.x, p.z));
            }
            position = new Vector3(xz.x, top + 0.055f * s, xz.z);
            rotation = Quaternion.LookRotation(Vector3.down, fingers); // palm (+Z) down, fingers (+Y) forward
        }

        // ------------------------------------------------------------------ ground

        /// <summary>Height of the highest thing under (x, z): a roof, or the ground (0).</summary>
        float SurfaceHeight(float x, float z)
        {
            return city != null ? Mathf.Max(0f, city.Sample(x, z)) : 0f;
        }

        /// <summary>
        /// Height for the head centre so the rounded underside of the head clears every roof under it.
        /// Away from the middle the underside curves up, so a tall building near the edge of the head
        /// lifts it less than one right under it: the head settles down among the roofs.
        /// </summary>
        float HeadRestY(Vector3 xz)
        {
            float s = Scale;
            float radius = headFootprint * s;
            float half = headHalfHeight * s;
            float need = SurfaceHeight(xz.x, xz.z) + half;
            foreach (float ring in new[] { 0.35f, 0.7f, 1f })
            {
                float r = radius * ring;
                float lift = half * Mathf.Sqrt(Mathf.Max(0f, 1f - ring * ring * 0.92f)); // underside height above the centre's bottom at this radius
                for (int i = 0; i < 8; i++)
                {
                    float a = (i + ring) * Mathf.PI / 4f;
                    need = Mathf.Max(need, SurfaceHeight(xz.x + Mathf.Cos(a) * r, xz.z + Mathf.Sin(a) * r) + lift);
                }
            }
            return need + headClearance * s;
        }

        // ------------------------------------------------------------------ helpers

        void SetEyes(Color color)
        {
            if (eyes == null) return;
            if (eyeBlock == null) eyeBlock = new MaterialPropertyBlock();
            foreach (Renderer r in eyes)
            {
                if (r == null) continue;
                r.GetPropertyBlock(eyeBlock);
                eyeBlock.SetColor(EmissionId, color);
                r.SetPropertyBlock(eyeBlock);
            }
        }

        Vector3 ArrivalDirection()
        {
            Vector3 d = Flat(arrivalDirection, 0f);
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
        }

        Vector3 Forward()
        {
            return Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        }

        float YawToward(Vector3 target)
        {
            Vector3 d = Flat(target - headPos, 0f);
            return d.sqrMagnitude < 0.0001f ? yaw : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        static float Smooth(float from, float to, float k)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - from) / Mathf.Max(0.0001f, to - from)));
        }

        static Vector3 Bezier(Vector3 a, Vector3 control, Vector3 b, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * control + t * t * b;
        }

        static Vector3 Flat(Vector3 v, float y)
        {
            return new Vector3(v.x, y, v.z);
        }

        void OnDrawGizmosSelected()
        {
            if (waypoints == null) return;
            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.9f);
            for (int i = 0; i < waypoints.Length; i++)
            {
                Transform a = waypoints[i], b = waypoints[(i + 1) % waypoints.Length];
                if (a == null || b == null) continue;
                Gizmos.DrawLine(a.position, b.position);
                Gizmos.DrawWireSphere(a.position, 5f);
            }
        }
    }
}
