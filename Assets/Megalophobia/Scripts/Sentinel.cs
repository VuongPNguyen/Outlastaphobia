// Outlastaphobia - Megalophobia level: the Sentinel, a giant head with two hands, bigger than the city.

using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Outlastaphobia.Megalophobia
{
    public enum SentinelState { Patrolling, Turning, Approaching, Grabbing, Holding }

    public enum HandGesture { None, Drum, Brush, Probe }

    /// <summary>
    /// The giant. It has no body: a nearly human face and two hands, bigger than the buildings.
    ///
    /// It is tied to the city so its size reads: the head rides just above the rooftops below it, and
    /// the hands rest on the roofs (or the plaza) and move one at a time, hand over hand, like something
    /// enormous crawling over the city. Every time a hand comes down there is a heavy thud (Footstep).
    /// Rooftop heights come from the CityHeightField the builder fills in, so neither the head nor the
    /// hands go into a building.
    ///
    /// It is never still, and it is always looking down at the city:
    ///   - the head scans the streets in sudden jerks, holds, tilts;
    ///   - it prowls round the player (Orbit Centre / the player's head), never far away, at the edge of
    ///     the open plaza: in front, at the sides, sometimes right behind them;
    ///   - at every stop it rises up on the rooftops and looks down over the plaza;
    ///   - every so often it turns to the player and stares, tilting its head, lips parting over its teeth;
    ///     its eyes follow the player whenever the player is in front of its face, and keep following for a
    ///     moment after the head has turned away;
    ///   - the hands drum on a roof, brush across the rooftops, or reach down into a street, searching;
    ///   - it breathes, groans and clicks its teeth (3D sound from the head).
    /// None of this gives the player away: only the level decides when it is alerted.
    ///
    /// When it notices the player it turns, crawls towards them and grows (Approach), stopping with its
    /// face over the plaza. The grab (Grab): the face leans in and looks down at the player, its jaw drops,
    /// one hand comes down from above and covers the sky, the other closes in front, and the fingers curl round.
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
        [Tooltip("The jaw, a child of the head; it opens by rotating about its local X axis.")]
        public Transform jaw;
        [Tooltip("The eyeballs (children of the head, looking along their local +Z). They follow what it looks at.")]
        public Transform[] eyeballs;
        public SentinelHand leftHand;
        public SentinelHand rightHand;
        [Tooltip("Eye renderers. Their irises glow brighter when the Sentinel notices the player.")]
        public Renderer[] eyes;
        [ColorUsage(false, true)] public Color calmEyeColor = new Color(0.35f, 0.33f, 0.28f) * 0.25f;
        [ColorUsage(false, true)] public Color alertEyeColor = new Color(0.85f, 0.8f, 0.66f) * 0.55f; // pale, wet irises, not a monster glow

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
        [Tooltip("Half the height of the head, in model units: the head stays this far (plus the clearance) above what is under it.")]
        public float headHalfHeight = 0.55f;
        [Tooltip("Gap between the bottom of the head and the rooftops below it, in model units.")]
        public float headClearance = 0.04f;
        [Tooltip("Radius around the head that is checked for rooftops, in model units.")]
        public float headFootprint = 0.42f;
        [Tooltip("Seconds the head takes to rise or sink to a new rooftop height.")]
        public float altitudeSmoothing = 1.2f;

        [Header("Patrol")]
        [Tooltip("Points the head moves between (only x and z are used).")]
        public Transform[] waypoints;
        [Tooltip("Patrol speed in m/s.")]
        public float patrolSpeed = 6f;
        [Tooltip("How fast it turns while patrolling, in degrees per second.")]
        public float patrolTurnRate = 16f;
        [Tooltip("Pause at each waypoint, in seconds. It rises up and surveys the city while it waits.")]
        public float waypointPause = 11f;
        [Tooltip("How far the head looks left and right while scanning the streets, in degrees.")]
        public float lookAroundAngle = 55f;
        [Tooltip("How far the head tilts down while patrolling, in degrees: it searches the streets below.")]
        public float patrolLookDownAngle = 24f;
        [Tooltip("Seconds between the head's jerky changes of where it looks (random in this range).")]
        public Vector2 glanceInterval = new Vector2(1.6f, 4.5f);
        [Tooltip("Slow up-down drift of the head (breathing), in model units.")]
        public float hoverBob = 0.012f;
        [Tooltip("Seconds per breath.")]
        public float hoverPeriod = 5f;

        [Header("Prowling round the player")]
        [Tooltip("Patrol round this point (the player's start) instead of following Waypoints. Once Watch Target " +
                 "(the player's head) is set, it prowls round that instead, so it follows a player who walks about.")]
        public Transform orbitCentre;
        [Tooltip("Distance of its head from the player, in metres (random in this range; further where the plaza is in the way).")]
        public Vector2 orbitRadius = new Vector2(70f, 140f);
        [Tooltip("How far round the player it moves to its next stop, in degrees (random in this range, either way).")]
        public Vector2 orbitStep = new Vector2(40f, 110f);
        [Tooltip("Chance that it goes the way that brings it round in front of the player, 0..1.")]
        [Range(0f, 1f)] public float orbitFrontBias = 0.6f;
        [Tooltip("The open plaza (world x and z): its head never goes over it while it prowls, it stays on the roofs round it.")]
        public Vector2 keepOutMin = new Vector2(-95f, -40f);
        public Vector2 keepOutMax = new Vector2(95f, 160f);

        [Header("Looming")]
        [Tooltip("How high it rises above the rooftops while it surveys the city from a waypoint, in model units.")]
        public float surveyRise = 0.3f;
        [Tooltip("Seconds to rise up or sink back down.")]
        public float surveyRiseSeconds = 2.8f;
        [Tooltip("Extra downward tilt of the head while it is risen up, in degrees.")]
        public float surveyLookDown = 14f;

        [Header("Staring at the player")]
        [Tooltip("The player's head. While this is set it will now and then turn and stare at it. The level sets it.")]
        public Transform watchTarget;
        [Tooltip("Seconds between stares (random in this range).")]
        public Vector2 stareInterval = new Vector2(12f, 22f);
        [Tooltip("How long a stare lasts, in seconds (random in this range).")]
        public Vector2 stareDuration = new Vector2(4.5f, 7.5f);
        [Tooltip("How far it tilts its head to one side while it stares, in degrees.")]
        public float stareTilt = 22f;
        [Tooltip("Seconds the eyes keep following the player after the head has turned away.")]
        public float eyeLingerSeconds = 2f;
        [Tooltip("The farthest the eyes turn in their sockets, in degrees.")]
        public float maxEyeAngle = 30f;

        [Header("Jaw (degrees open)")]
        public float jawStareAngle = 6f;
        public float jawApproachAngle = 16f;
        public float jawGrabAngle = 32f;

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
        [Range(0f, 1f)] public float plantedCurl = 0.06f;
        [Tooltip("Strength of a hand landing while patrolling, 0..1 (far away: heard more than felt).")]
        public float patrolStepStrength = 0.12f;

        [Header("Hand gestures")]
        [Tooltip("Seconds between gestures: drumming its fingers on a roof, brushing across the rooftops, reaching into a street.")]
        public Vector2 gestureInterval = new Vector2(5f, 10f);
        [Tooltip("Strength of each fingertip tap while drumming, 0..1.")]
        public float drumStrength = 0.06f;

        [Header("Voice (optional)")]
        [Tooltip("3D source on the head for groans, breaths and clicks.")]
        public AudioSource voice;
        [Tooltip("Looping breath on the head.")]
        public AudioSource breath;
        [Tooltip("3D source moved to the hand that is brushing the rooftops.")]
        public AudioSource handAudio;
        public AudioClip[] groans;
        public AudioClip inhale;
        public AudioClip teethClick;
        public AudioClip roofScrape;
        [Tooltip("Seconds between groans while patrolling (random in this range).")]
        public Vector2 groanInterval = new Vector2(10f, 20f);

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

        /// <summary>A heavy thud (a hand coming down, or a fingertip): world position and strength 0..1.</summary>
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

        /// <summary>True while it is turned towards the player, staring.</summary>
        public bool IsStaring => State == SentinelState.Patrolling && stareLeft > 0f;

        /// <summary>True while its eyes are on the player (staring, alerted, or the player is in front of its face).</summary>
        public bool EyesOnPlayer { get; private set; }

        /// <summary>How many stares and hand gestures it has made (for tests).</summary>
        public int StareCount { get; private set; }
        public int GestureCount { get; private set; }

        // A hand is either resting (planted), being moved from one rest to the next, or gesturing.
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

            public HandGesture gesture;
            public float gestureTime, gestureSeconds;
            public Vector3 g0, g1;
            public Quaternion gRotation;
            public bool contact;
        }

        bool initialised;
        Vector3 startPosition;
        Quaternion startRotation;
        Vector3 headLocal;                  // head centre in the model, model units
        Vector3 headPos;                    // world position of the head centre
        float yaw;
        float altitudeVelocity;
        float rise, riseVelocity;           // extra height while surveying, in model units
        HandState left, right;
        int waypointIndex;
        float pauseLeft;
        Vector3 orbitPoint;
        bool hasOrbitPoint;
        Transform lookTarget;
        bool posedByGrab;
        float landStrength;
        MaterialPropertyBlock eyeBlock;

        // Where the head looks while scanning.
        float scanYaw, scanPitch, scanRoll, headRate = 3f, nextGlance;
        // Staring.
        float stareLeft, stareTime, stareTiltSign = 1f, nextStare, eyeLingerUntil;
        Vector3 eyeSaccade;
        float nextSaccade;
        // Jaw.
        float jawAngle, grabJaw;
        // Sound and gestures.
        float nextGroan, nextGesture, clickAt = -1f;
        int clicksLeft;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        float Scale => PlayerHeight * HeightMultiplier / Mathf.Max(0.01f, baseHeight);

        void Awake()
        {
            Initialise();
            ResetToPatrol();
            if (breath != null && breath.clip != null)
            {
                breath.loop = true;
                breath.time = Random.Range(0f, breath.clip.length * 0.9f);
                breath.Play();
            }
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
            rise = riseVelocity = 0f;
            waypointIndex = 0;
            pauseLeft = 0f;
            hasOrbitPoint = false;
            if (orbitCentre != null)
            {
                // Starts somewhere in front of the player's start, already close, looking towards them.
                Vector3 c = orbitCentre.position;
                Vector3 fwd = Flat(orbitCentre.forward, 0f);
                float baseAngle = fwd.sqrMagnitude > 1e-4f ? Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg : 0f;
                Vector3 p = OrbitPointAt(c, baseAngle + Random.Range(-45f, 45f));
                headPos = new Vector3(p.x, HeadRestY(Flat(p, 0f)), p.z);
                yaw = YawToward(c);
            }
            lookTarget = null;
            posedByGrab = false;
            Proximity01 = 0f;
            foreach (HandState h in new[] { left, right })
            {
                h.gesture = HandGesture.None;
                if (h.hand != null) h.hand.ClearFingerOffsets();
            }
            PlantHandsNow();
            scanYaw = 0f;
            scanPitch = patrolLookDownAngle;
            scanRoll = 0f;
            if (head != null) head.localRotation = Quaternion.Euler(patrolLookDownAngle, 0f, 0f);
            stareLeft = 0f;
            eyeLingerUntil = 0f;
            float now = Application.isPlaying ? Time.time : 0f;
            nextStare = now + Random.Range(stareInterval.x * 0.5f, stareInterval.y * 0.7f);
            nextGlance = now + 1f;
            nextGroan = now + Random.Range(3f, groanInterval.x);
            nextGesture = now + Random.Range(2f, gestureInterval.x);
            clickAt = -1f;
            jawAngle = 0f;
            SetJaw(0f);
            if (handAudio != null) handAudio.Stop();
            SetEyes(calmEyeColor);
            State = SentinelState.Patrolling;
            ApplyPose();
        }

        public void SetHeightMultiplier(float multiplier)
        {
            HeightMultiplier = Mathf.Max(0.01f, multiplier);
            transform.localScale = Vector3.one * Scale;
        }

        /// <summary>Turns to the player and stares for 'seconds' (it also does this by itself while patrolling).</summary>
        public void BeginStare(float seconds)
        {
            if (State != SentinelState.Patrolling || watchTarget == null) return;
            stareLeft = Mathf.Max(0.5f, seconds);
            stareTime = 0f;
            stareTiltSign = Random.value < 0.5f ? -1f : 1f;
            StareCount++;
            if (Random.value < 0.5f) Say(inhale, 0.9f, Random.Range(0.85f, 1f));
            else Say(RandomGroan(), 0.85f, Random.Range(0.8f, 0.95f));
            if (Random.value < 0.7f)
            {
                clickAt = Time.time + Random.Range(1.6f, 2.6f);
                clicksLeft = Random.Range(2, 4);
            }
        }

        /// <summary>Starts a hand gesture now (it also makes them by itself). Returns false if that hand is busy.</summary>
        public bool StartGesture(bool rightHandGesture, HandGesture gesture)
        {
            HandState h = rightHandGesture ? right : left;
            if (State != SentinelState.Patrolling || posedByGrab || h == null || h.hand == null || h.gesture != HandGesture.None || h.stepping || gesture == HandGesture.None)
                return false;
            BeginGesture(h, gesture);
            return true;
        }

        /// <summary>Stops patrolling, looks at the target and turns to face it.</summary>
        public IEnumerator TurnToward(Transform target)
        {
            State = SentinelState.Turning;
            lookTarget = target;
            stareLeft = 0f;
            CancelGestures();
            SetEyes(alertEyeColor);
            headRate = 7f; // the head snaps round
            Say(RandomGroan(), 1f, 0.75f);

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
            headRate = 4f;

            Vector3 player = Flat(playerHead.position, 0f);
            Vector3 startXZ = Flat(headPos, 0f);
            float finalScale = PlayerHeight * finalHeightMultiplier / Mathf.Max(0.01f, baseHeight);
            Vector3 endXZ = player + ArrivalDirection() * (stopDistance * finalScale);
            float startRise = rise;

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
                rise = Mathf.Lerp(startRise, 0f, Smooth(0f, 0.4f, k));
                // Sinks quicker than it rises while patrolling: it is coming down for you.
                headPos.y = Mathf.SmoothDamp(headPos.y, HeadRestY(xz) + rise * Scale, ref altitudeVelocity, altitudeSmoothing * 0.6f);
                yaw = YawToward(playerHead.position);
                landStrength = Mathf.Lerp(0.3f, 1f, Proximity01);
                yield return null;
            }
            Proximity01 = 1f;
            rise = 0f;
            SetHeightMultiplier(finalHeightMultiplier);
        }

        /// <summary>
        /// The grab. 'progress' is called every frame with 0..1, so the level can fade out in time with it.
        /// </summary>
        public IEnumerator Grab(Transform playerHead, Action<float> progress)
        {
            State = SentinelState.Grabbing;
            lookTarget = playerHead;
            headRate = 5f;
            GrabSetup g = BeginGrab(playerHead.position);
            Say(RandomGroan(), 1f, 0.7f);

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

        /// <summary>Poses it on patrol, staring at a point (for preview images).</summary>
        public void PoseStaring(Vector3 target, float tilt, float jawOpen)
        {
            Initialise();
            Quaternion local = AimLocal(target) * Quaternion.Euler(0f, 0f, tilt);
            if (head != null) head.localRotation = local;
            ApplyPose();
            SetJaw(jawOpen);
            AimEyes(target, true);
        }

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
            if (head != null) head.localRotation = AimLocal(playerEye) * Quaternion.Euler(0f, 0f, 10f);
            SetEyes(alertEyeColor);
            ApplyPose();
            SetJaw(jawApproachAngle);
            AimEyes(playerEye, true);
        }

        /// <summary>Poses it part-way through the grab, k = 0..1 (for preview images). Call PoseArrived first.</summary>
        public void PoseGrab(Vector3 playerEye, float k)
        {
            GrabSetup g = BeginGrab(playerEye);
            EvaluateGrab(g, k, true);
            ApplyPose();
            if (head != null) head.localRotation = AimLocal(playerEye) * Quaternion.Euler(0f, 0f, 14f);
            SetJaw(grabJaw);
            AimEyes(playerEye, true);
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

            foreach (HandState h in new[] { left, right })
            {
                h.gesture = HandGesture.None;
                if (h.hand != null) h.hand.ClearFingerOffsets();
            }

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
            // 1. The face leans in and looks down at the player, its jaw dropping, then pulls back a little to watch.
            float lean = Smooth(0f, 0.45f, k);
            float back = Smooth(0.5f, 0.8f, k);
            headPos = Vector3.Lerp(Vector3.Lerp(g.headStart, g.faceClose, lean), g.faceBack, back);
            yaw = YawToward(g.eye);
            grabJaw = Mathf.Lerp(jawApproachAngle, jawGrabAngle, Smooth(0.05f, 0.4f, k));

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
                    UpdateAttention();
                    Patrol();
                    UpdateHands();
                    UpdateVoice();
                    break;
                case SentinelState.Turning:
                case SentinelState.Approaching:
                    UpdateHands();
                    break;
            }
            UpdateClicks();
        }

        void LateUpdate()
        {
            Vector3 focus;
            if (lookTarget != null)
            {
                float tilt = State == SentinelState.Turning ? 0f : Mathf.Lerp(4f, 12f, Proximity01);
                AimHeadTowards(AimLocal(lookTarget.position) * Quaternion.Euler(0f, 0f, tilt));
                focus = lookTarget.position;
                EyesOnPlayer = true;
            }
            else
            {
                AimHeadTowards(Attend());
                focus = EyeFocus();
            }
            ApplyPose();
            UpdateJaw();
            AimEyes(focus, false);
        }

        // ------------------------------------------------------------------ attention: where it looks

        void UpdateAttention()
        {
            if (stareLeft > 0f)
            {
                stareTime += Time.deltaTime;
                stareLeft -= Time.deltaTime;
                if (stareLeft <= 0f || watchTarget == null)
                {
                    stareLeft = 0f;
                    eyeLingerUntil = Time.time + eyeLingerSeconds;
                    nextStare = Time.time + Random.Range(stareInterval.x, stareInterval.y);
                    nextGlance = Time.time + 0.4f; // the head turns away first; the eyes stay a little longer
                }
            }
            else if (watchTarget != null && Time.time >= nextStare)
            {
                BeginStare(Random.Range(stareDuration.x, stareDuration.y));
            }
        }

        /// <summary>The head's target rotation (local) while patrolling.</summary>
        Quaternion Attend()
        {
            if (IsStaring && watchTarget != null)
            {
                headRate = 1.7f; // turns to you slowly, deliberately
                float tilt = stareTilt * stareTiltSign * Smooth(0.8f, 3.5f, stareTime);
                return AimLocal(watchTarget.position) * Quaternion.Euler(0f, 0f, tilt);
            }

            if (Time.time >= nextGlance) PickGlance();
            // Tiny restless movement while it holds a look.
            float n1 = Mathf.PerlinNoise(Time.time * 0.35f, 1.3f) - 0.5f;
            float n2 = Mathf.PerlinNoise(4.1f, Time.time * 0.3f) - 0.5f;
            float pitch = scanPitch + surveyLookDown * Mathf.Clamp01(rise / Mathf.Max(0.01f, surveyRise)) + n1 * 4f;
            return Quaternion.Euler(pitch, scanYaw + n2 * 5f, scanRoll);
        }

        void PickGlance()
        {
            nextGlance = Time.time + Random.Range(glanceInterval.x, glanceInterval.y);
            if (Random.value < 0.3f)
            {
                // A slow drift to a nearby spot.
                headRate = 0.9f;
                scanYaw = Mathf.Clamp(scanYaw + Random.Range(-18f, 18f), -lookAroundAngle, lookAroundAngle);
                scanPitch = Mathf.Clamp(scanPitch + Random.Range(-6f, 8f), patrolLookDownAngle - 10f, patrolLookDownAngle + 26f);
            }
            else
            {
                // A sudden jerk of the head to somewhere else, like a bird.
                headRate = 7f;
                scanYaw = Random.Range(-lookAroundAngle, lookAroundAngle);
                scanPitch = patrolLookDownAngle + Random.Range(-8f, 24f);
                scanRoll = Random.value < 0.25f ? Random.Range(-24f, 24f) : Random.Range(-8f, 8f);
            }
        }

        Vector3 EyeFocus()
        {
            EyesOnPlayer = false;
            if (head == null) return headPos + Forward() * 100f;
            if (watchTarget != null)
            {
                Vector3 toPlayer = watchTarget.position - headPos;
                bool inFront = Vector3.Angle(head.forward, toPlayer) < maxEyeAngle + 10f;
                if (IsStaring || Time.time < eyeLingerUntil || inFront)
                {
                    EyesOnPlayer = true;
                    return watchTarget.position;
                }
            }
            // Otherwise little darting movements around where the head points.
            if (Time.time >= nextSaccade)
            {
                nextSaccade = Time.time + Random.Range(0.35f, 1.4f);
                eyeSaccade = Random.insideUnitSphere * 0.25f;
            }
            return headPos + (head.forward + eyeSaccade).normalized * (Scale * 2f);
        }

        void AimHeadTowards(Quaternion local)
        {
            if (head == null) return;
            float dt = Application.isPlaying ? Time.deltaTime : 1f;
            head.localRotation = Quaternion.Slerp(head.localRotation, local, 1f - Mathf.Exp(-headRate * dt));
        }

        /// <summary>The head rotation (relative to the body) that looks at 'target', no further round than Max Head Angle.</summary>
        Quaternion AimLocal(Vector3 target)
        {
            Vector3 dir = target - headPos;
            if (dir.sqrMagnitude < 0.0001f) return Quaternion.identity;
            Quaternion world = Quaternion.LookRotation(dir.normalized, Vector3.up);
            Quaternion local = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * world; // the model has no rotation of its own
            return Quaternion.RotateTowards(Quaternion.identity, local, maxHeadAngle);
        }

        void AimEyes(Vector3 target, bool immediate)
        {
            if (eyeballs == null || head == null) return;
            float dt = Application.isPlaying ? Time.deltaTime : 1f;
            foreach (Transform eye in eyeballs)
            {
                if (eye == null) continue;
                Vector3 dir = target - eye.position;
                if (dir.sqrMagnitude < 1e-6f) continue;
                Quaternion want = Quaternion.LookRotation(dir.normalized, head.up);
                // No further round than the socket allows.
                Quaternion rest = head.rotation;
                want = Quaternion.RotateTowards(rest, want, maxEyeAngle);
                eye.rotation = immediate ? want : Quaternion.Slerp(eye.rotation, want, 1f - Mathf.Exp(-20f * dt));
            }
        }

        void UpdateJaw()
        {
            if (jaw == null) return;
            float target = 0f;
            switch (State)
            {
                case SentinelState.Patrolling:
                    target = IsStaring ? jawStareAngle * Smooth(1f, 3f, stareTime) : 0f;
                    break;
                case SentinelState.Turning:
                    target = jawStareAngle;
                    break;
                case SentinelState.Approaching:
                    target = Mathf.Lerp(jawStareAngle, jawApproachAngle, Proximity01);
                    break;
                case SentinelState.Grabbing:
                case SentinelState.Holding:
                    target = grabJaw;
                    break;
            }
            // It breathes through its mouth: the lips part a little on every breath.
            target += 1.2f * (0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / Mathf.Max(0.1f, hoverPeriod)));
            jawAngle = Mathf.Lerp(jawAngle, target, 1f - Mathf.Exp(-3f * Time.deltaTime));
            SetJaw(jawAngle);
        }

        void SetJaw(float degrees)
        {
            if (jaw != null) jaw.localRotation = Quaternion.Euler(degrees, 0f, 0f);
        }

        // ------------------------------------------------------------------ patrol

        void Patrol()
        {
            bool staring = IsStaring;
            if (pauseLeft > 0f)
            {
                pauseLeft -= Time.deltaTime;
            }
            else if (staring && watchTarget != null)
            {
                // It stops to stare, turning its whole body if the player is too far round for the head.
                float want = YawToward(watchTarget.position);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, want)) > maxHeadAngle - 20f)
                    yaw = Mathf.MoveTowardsAngle(yaw, want, patrolTurnRate * Time.deltaTime);
            }
            else if (orbitCentre != null)
            {
                Prowl();
            }
            else if (waypoints != null && waypoints.Length > 0)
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

            // At a stop it rises up on the rooftops and looks down over the city; it also rises a
            // little to stare.
            float riseTarget = pauseLeft > surveyRiseSeconds ? surveyRise : 0f;
            if (staring) riseTarget = Mathf.Max(riseTarget, surveyRise * 0.6f);
            rise = Mathf.SmoothDamp(rise, riseTarget, ref riseVelocity, surveyRiseSeconds * 0.45f);

            // Ride over the rooftops, looking a little ahead so it rises before a tall building, not into it.
            Vector3 xz = Flat(headPos, 0f);
            float rest = Mathf.Max(HeadRestY(xz), HeadRestY(xz + Forward() * (0.35f * Scale))) + rise * Scale;
            headPos.y = Mathf.SmoothDamp(headPos.y, rest, ref altitudeVelocity, altitudeSmoothing);
            // Never below what is directly under it, even while catching up.
            headPos.y = Mathf.Max(headPos.y, HeadRestY(xz) - headClearance * Scale * 0.5f);
        }

        /// <summary>The point it prowls round: the player's head once known, else the start.</summary>
        Vector3 OrbitCentre => watchTarget != null ? watchTarget.position : orbitCentre.position;

        /// <summary>Moves round the player from stop to stop, keeping off the open plaza.</summary>
        void Prowl()
        {
            Vector3 c = OrbitCentre;
            if (hasOrbitPoint)
            {
                // The player walked off: the stop it was heading for is now too far (or too close).
                float d = Flat(orbitPoint - c, 0f).magnitude;
                if (d > Mathf.Max(orbitRadius.y, ExitDistance(c, orbitPoint - c)) * 1.35f + 20f || d < orbitRadius.x * 0.6f)
                    hasOrbitPoint = false;
            }
            if (!hasOrbitPoint) PickOrbitPoint(c);

            Vector3 to = Flat(orbitPoint - headPos, 0f);
            if (to.magnitude < 2f)
            {
                hasOrbitPoint = false;
                pauseLeft = waypointPause;
                return;
            }
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            yaw = Mathf.MoveTowardsAngle(yaw, want, patrolTurnRate * Time.deltaTime);
            float facing = Mathf.Clamp01(Vector3.Dot(Forward(), to.normalized));
            headPos += to.normalized * Mathf.Min(to.magnitude, patrolSpeed * facing * facing * Time.deltaTime);
            // Never over the open plaza: slide along its edge, on the roofs.
            Vector3 fromCentre = Flat(headPos - c, 0f);
            float exit = ExitDistance(c, fromCentre);
            if (fromCentre.magnitude < exit)
            {
                Vector3 dir = fromCentre.sqrMagnitude > 1e-4f ? fromCentre.normalized : Flat(-Forward(), 0f).normalized;
                Vector3 p = Flat(c, 0f) + dir * exit;
                headPos.x = p.x;
                headPos.z = p.z;
            }
        }

        void PickOrbitPoint(Vector3 c)
        {
            Vector3 from = Flat(headPos - c, 0f);
            float current = from.sqrMagnitude > 1e-4f ? Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg : 0f;
            // "In front" is the way the player's start faces (where they look most of the time).
            Vector3 fwd = orbitCentre != null ? Flat(orbitCentre.forward, 0f) : Vector3.forward;
            float front = fwd.sqrMagnitude > 1e-4f ? Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg : 0f;
            float towardFront = Mathf.Sign(Mathf.DeltaAngle(current, front));
            if (towardFront == 0f) towardFront = 1f;
            float sign = Random.value < orbitFrontBias ? towardFront : -towardFront;
            float angle = current + sign * Random.Range(orbitStep.x, orbitStep.y);
            orbitPoint = OrbitPointAt(c, angle);
            hasOrbitPoint = true;
        }

        /// <summary>A point round 'c' in the direction 'angle' (degrees from +Z), off the plaza and not too far.</summary>
        Vector3 OrbitPointAt(Vector3 c, float angle)
        {
            Vector3 dir = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), 0f, Mathf.Cos(angle * Mathf.Deg2Rad));
            float exit = ExitDistance(c, dir);
            float r = Random.Range(Mathf.Max(orbitRadius.x, exit + 5f), Mathf.Max(orbitRadius.y, exit + 40f));
            return Flat(c, 0f) + dir * r;
        }

        /// <summary>How far from 'c', along 'dir', the open plaza (Keep Out) ends. 0 if 'c' is outside it.</summary>
        float ExitDistance(Vector3 c, Vector3 dir)
        {
            if (keepOutMax.x <= keepOutMin.x || keepOutMax.y <= keepOutMin.y) return 0f;
            if (c.x <= keepOutMin.x || c.x >= keepOutMax.x || c.z <= keepOutMin.y || c.z >= keepOutMax.y) return 0f;
            dir = Flat(dir, 0f);
            if (dir.sqrMagnitude < 1e-6f) return 0f;
            dir.Normalize();
            float tx = dir.x > 1e-5f ? (keepOutMax.x - c.x) / dir.x : dir.x < -1e-5f ? (keepOutMin.x - c.x) / dir.x : float.MaxValue;
            float tz = dir.z > 1e-5f ? (keepOutMax.y - c.z) / dir.z : dir.z < -1e-5f ? (keepOutMin.y - c.z) / dir.z : float.MaxValue;
            return Mathf.Min(tx, tz);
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

        // ------------------------------------------------------------------ voice

        void UpdateVoice()
        {
            if (Time.time < nextGroan) return;
            nextGroan = Time.time + Random.Range(groanInterval.x, groanInterval.y);
            if (!IsStaring) Say(RandomGroan(), Random.Range(0.6f, 0.9f), Random.Range(0.85f, 1.05f));
        }

        void UpdateClicks()
        {
            if (clickAt < 0f || Time.time < clickAt) return;
            Say(teethClick, 1f, Random.Range(0.9f, 1.1f));
            clicksLeft--;
            clickAt = clicksLeft > 0 ? Time.time + Random.Range(0.16f, 0.3f) : -1f;
        }

        AudioClip RandomGroan()
        {
            if (groans == null || groans.Length == 0) return null;
            return groans[Random.Range(0, groans.Length)];
        }

        void Say(AudioClip clip, float volume, float pitch)
        {
            if (voice == null || clip == null) return;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, volume);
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

            if (State == SentinelState.Patrolling) MaybeStartGesture();
            foreach (HandState h in hands)
                if (h != null && h.gesture != HandGesture.None) UpdateGesture(h);

            // Start a step with the hand that is furthest from where it should be, one at a time
            // (the second may start once the first is half-way).
            HandState mover = null;
            float worst = handStepDistance * s;
            foreach (HandState h in hands)
            {
                if (h == null || h.stepping || h.gesture != HandGesture.None) continue;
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

        // ------------------------------------------------------------------ hand gestures

        void MaybeStartGesture()
        {
            if (Time.time < nextGesture) return;
            if (left.gesture != HandGesture.None || right.gesture != HandGesture.None || left.stepping || right.stepping) return;
            // Mostly while it has stopped (surveying or staring); now and then on the move.
            bool still = pauseLeft > 3.5f || IsStaring;
            nextGesture = Time.time + Random.Range(gestureInterval.x, gestureInterval.y);
            if (!still && Random.value > 0.3f) return;

            HandState h = Random.value < 0.5f ? left : right;
            if (h.hand == null) return;
            float r = Random.value;
            BeginGesture(h, r < 0.4f ? HandGesture.Drum : r < 0.75f ? HandGesture.Brush : HandGesture.Probe);
        }

        void BeginGesture(HandState h, HandGesture gesture)
        {
            float s = Scale;
            h.gesture = gesture;
            h.gestureTime = 0f;
            h.g0 = h.position;
            h.gRotation = h.rotation;
            h.contact = false;
            GestureCount++;
            Vector3 fwd = Forward();
            Vector3 rightDir = Vector3.Cross(Vector3.up, fwd);
            switch (gesture)
            {
                case HandGesture.Drum:
                    h.gestureSeconds = 3.4f;
                    break;
                case HandGesture.Brush:
                    // Sweep across the rooftops in front of its face, from the outside in.
                    h.gestureSeconds = 3.8f;
                    h.g1 = Flat(headPos, 0f) + fwd * (0.34f * s) - rightDir * (h.side * 0.06f * s);
                    break;
                case HandGesture.Probe:
                {
                    // Find the lowest point (a street) in reach in front, on this hand's side.
                    h.gestureSeconds = 5f;
                    Vector3 best = Flat(headPos, 0f) + fwd * (0.4f * s);
                    float lowest = float.MaxValue;
                    for (int i = 0; i < 16; i++)
                    {
                        Vector3 c = Flat(headPos, 0f) + fwd * (Random.Range(0.3f, 0.55f) * s) + rightDir * (h.side * Random.Range(0.05f, 0.4f) * s);
                        float height = SurfaceHeight(c.x, c.z);
                        if (height < lowest)
                        {
                            lowest = height;
                            best = c;
                        }
                    }
                    h.g1 = best;
                    break;
                }
            }
        }

        void UpdateGesture(HandState h)
        {
            float s = Scale;
            float dt = Time.deltaTime;
            float before = h.gestureTime;
            h.gestureTime += dt;
            float k = Mathf.Clamp01(h.gestureTime / h.gestureSeconds);
            SentinelHand hand = h.hand;

            switch (h.gesture)
            {
                case HandGesture.Drum:
                {
                    // The heel of the hand lifts, the fingertips rest on the roof and tap, little finger to
                    // index, three times: impatient, enormous.
                    float lift = Smooth(0f, 0.12f, k) * (1f - Smooth(0.88f, 1f, k));
                    h.position = h.g0 + Vector3.up * (0.05f * s * lift);
                    h.rotation = h.gRotation * Quaternion.Euler(24f * lift, 0f, 0f);
                    for (int f = 0; f < 4; f++)
                    {
                        float offset = 0f;
                        for (int round = 0; round < 3; round++)
                        {
                            float start = 0.5f + round * 0.8f + (3 - f) * 0.1f;
                            float tt = h.gestureTime - start;
                            if (tt >= 0f && tt <= 0.14f) offset = 0.55f * Mathf.Sin(Mathf.PI * tt / 0.14f);
                            float impact = start + 0.07f;
                            if (before < impact && h.gestureTime >= impact)
                                Footstep?.Invoke(Fingertip(h, f), drumStrength);
                        }
                        if (hand != null) hand.SetFingerOffset(f, offset);
                    }
                    break;
                }
                case HandGesture.Brush:
                {
                    // Lifts, then drags its fingertips across the rooftops in front of its face.
                    float lift = Smooth(0f, 0.18f, k);
                    float sweep = Smooth(0.15f, 0.88f, k);
                    Vector3 a = Flat(h.g0, 0f), b = Flat(h.g1, 0f);
                    Vector3 control = Vector3.Lerp(a, b, 0.5f) + Forward() * (0.12f * s);
                    Vector3 xz = Bezier(a, control, b, sweep);
                    float hover = Mathf.Lerp(0.15f, 0.045f, Smooth(0.12f, 0.28f, k));
                    hover = Mathf.Lerp(hover, 0.13f, Smooth(0.86f, 1f, k));
                    Vector3 target = new Vector3(xz.x, MaxSurfaceAround(xz, 0.12f * s) + hover * s, xz.z);
                    h.position = Vector3.Lerp(h.g0, target, lift);
                    Vector3 dir = Flat(Bezier(a, control, b, Mathf.Min(1f, sweep + 0.05f)) - xz, 0f);
                    Vector3 fingers = dir.sqrMagnitude > 1e-4f ? Vector3.Slerp(Forward(), dir.normalized, 0.5f) : Forward();
                    h.rotation = Quaternion.Slerp(h.gRotation, Quaternion.LookRotation(Vector3.down, fingers) * Quaternion.Euler(14f, 0f, 0f), lift);
                    if (hand != null) hand.TargetCurl = 0.32f;

                    bool touching = k > 0.22f && k < 0.84f;
                    if (touching && !h.contact)
                    {
                        h.contact = true;
                        Footstep?.Invoke(h.position, drumStrength * 1.5f);
                        if (handAudio != null && roofScrape != null)
                        {
                            handAudio.clip = roofScrape;
                            handAudio.loop = true;
                            handAudio.Play();
                        }
                    }
                    if (handAudio != null && handAudio.isPlaying && handAudio.clip == roofScrape)
                    {
                        handAudio.transform.position = h.position;
                        handAudio.volume = touching ? Mathf.Lerp(handAudio.volume, 1f, 1f - Mathf.Exp(-6f * dt)) : Mathf.MoveTowards(handAudio.volume, 0f, dt * 2f);
                    }
                    break;
                }
                case HandGesture.Probe:
                {
                    // Rises, turns its fingers down over a street and pokes one long finger down into it,
                    // feeling about, then draws it back.
                    Vector3 above = new Vector3(h.g1.x, MaxSurfaceAround(h.g1, 0.16f * s) + 0.24f * s, h.g1.z);
                    float travel = Smooth(0f, 0.25f, k);
                    Vector3 p = Bezier(h.g0, Vector3.Lerp(h.g0, above, 0.5f) + Vector3.up * (0.12f * s), above, travel);
                    float lower = Smooth(0.25f, 0.45f, k) * (1f - Smooth(0.78f, 0.96f, k));
                    h.position = p + Vector3.down * (0.12f * s * lower);
                    Vector3 palmFacing = Flat(headPos - h.position, 0f);
                    if (palmFacing.sqrMagnitude < 1e-4f) palmFacing = -Forward();
                    h.rotation = Quaternion.Slerp(h.gRotation, Quaternion.LookRotation(palmFacing.normalized, Vector3.down), Smooth(0f, 0.22f, k));
                    float wiggle = Mathf.Sin(h.gestureTime * 9f) * Smooth(0.45f, 0.5f, k) * (1f - Smooth(0.72f, 0.78f, k));
                    if (hand != null)
                    {
                        float fold = 0.8f * Smooth(0f, 0.2f, k) * (1f - Smooth(0.9f, 1f, k));
                        hand.SetFingerOffset(0, -0.1f + 0.3f * wiggle);
                        for (int f = 1; f < 4; f++) hand.SetFingerOffset(f, fold);
                        hand.SetFingerOffset(4, fold * 0.6f);
                    }
                    if (before < 0.45f * h.gestureSeconds && h.gestureTime >= 0.45f * h.gestureSeconds)
                        Footstep?.Invoke(Fingertip(h, 0), drumStrength);
                    break;
                }
            }

            if (k >= 1f) EndGesture(h);
        }

        /// <summary>Ends a gesture: the fingers relax and the hand steps back down onto a roof.</summary>
        void EndGesture(HandState h)
        {
            h.gesture = HandGesture.None;
            if (h.hand != null)
            {
                h.hand.ClearFingerOffsets();
                h.hand.TargetCurl = plantedCurl;
            }
            if (handAudio != null && handAudio.clip == roofScrape) handAudio.Stop();
            StartStep(h);
        }

        void CancelGestures()
        {
            foreach (HandState h in new[] { left, right })
                if (h != null && h.gesture != HandGesture.None) EndGesture(h);
        }

        Vector3 Fingertip(HandState h, int finger)
        {
            float x = finger switch { 0 => 0.105f, 1 => 0.035f, 2 => -0.035f, _ => -0.105f } * -h.side;
            return h.position + h.rotation * (new Vector3(x, 0.5f, 0.05f) * Scale);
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
            float chin = headPos.y - rise * s - headHalfHeight * s;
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
            foreach (Vector3 o in new[] { fingers * 0.55f, fingers * 0.35f, -fingers * 0.3f, across * 0.16f, -across * 0.16f, fingers * 0.2f + across * 0.12f, fingers * 0.2f - across * 0.12f })
            {
                Vector3 p = xz + o * s;
                top = Mathf.Max(top, SurfaceHeight(p.x, p.z));
            }
            position = new Vector3(xz.x, top + 0.06f * s, xz.z);
            rotation = Quaternion.LookRotation(Vector3.down, fingers); // palm (+Z) down, fingers (+Y) forward
        }

        // ------------------------------------------------------------------ ground

        /// <summary>Height of the highest thing under (x, z): a roof, or the ground (0).</summary>
        float SurfaceHeight(float x, float z)
        {
            return city != null ? Mathf.Max(0f, city.Sample(x, z)) : 0f;
        }

        float MaxSurfaceAround(Vector3 xz, float radius)
        {
            float top = SurfaceHeight(xz.x, xz.z);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                top = Mathf.Max(top, SurfaceHeight(xz.x + Mathf.Cos(a) * radius, xz.z + Mathf.Sin(a) * radius));
            }
            return top;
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
