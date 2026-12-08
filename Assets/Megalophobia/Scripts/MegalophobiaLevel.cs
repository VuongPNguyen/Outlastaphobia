// Outlastaphobia - Level 2: Megalophobia (fear of giant things).
// Something enormous watches over an empty giant city. Startle the pigeon at your feet, and for two
// a minute it comes for you, bending down, snatching, filling the sky, until it has you.

using System;
using System.Collections;
using Outlastaphobia.Acrophobia;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Outlastaphobia.Megalophobia
{
    public enum MegalophobiaState { Intro, Explore, Alert, Approach, Grab, Caught, Quit }

    public enum MegalophobiaResult { None, Win, Quit }

    /// <summary>
    /// Runs the level from start to finish and is the only thing other systems need to talk to.
    ///
    ///   Intro -> Explore --(a pigeon was startled)--> Alert -> Approach -> Grab -> Caught (the end)
    ///
    /// There is no text and no HUD at all. The screen fades in on the plaza; the giant prowls round the
    /// player on the rooftops. A pigeon pecks right next to where the player starts: the first quick
    /// movement (a step, a quick turn of the head, a hand) startles it, and its shriek gives the player away.
    /// (If the player stays perfectly still, it flies off by itself after Max Explore Seconds.)
    ///
    /// From that moment the hunt lasts Hunt Seconds (1 minute): the giant turns, crawls closer and
    /// closer, growing, bending down and snatching at the player, and ends with the grab. The player may
    /// still move (slowly, see Hunt Max Speed, and only inside the invisible wall round the plaza near the
    /// start), but it follows them: it always catches them. The heartbeat
    /// starts slow and faint and ends racing and pounding.
    ///   Being caught is the end of the level (Result = Win: the player faced it).
    ///   Holding B / Y (Esc on a keyboard) leaves the level at any time (Result = Quit).
    ///
    /// Hooks for the rest of the game:
    ///   onAlerted / onCaught / onPlayerQuit    UnityEvents, wire them up in the Inspector
    ///   MegalophobiaLevel.Finished             static C# event with the result
    ///   Quit()                                 call this from your own UI if you turn the built-in input off
    ///   HuntElapsedSeconds, HuntRemainingSeconds, Result
    ///
    /// The level itself never moves the player's camera during play. The rig is lined up with the start
    /// point while the screen is black; otherwise only the player moves it (StickLocomotion).
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class MegalophobiaLevel : MonoBehaviour
    {
        [Header("Layout")]
        [Tooltip("Where the player stands, facing the plaza.")]
        public Transform startPoint;

        [Header("Parts")]
        public Sentinel sentinel;
        public MotionDetector detector;
        public ScreenFader fader;
        [Tooltip("Optional: sound mix (drone, hum, heartbeat, one-shots).")]
        public MegalophobiaAmbience ambience;
        [Tooltip("Optional: darkens the edges of the view as the giant gets closer.")]
        public EdgeVignette vignette;
        [Tooltip("The pigeons: startling any of them gives the player away.")]
        public StartleBird[] birds = new StartleBird[0];
        [Tooltip("Optional: walking with the thumbstick on a headset.")]
        public StickLocomotion locomotion;
        [Tooltip("Optional: the invisible wall round the part of the plaza the player may use.")]
        public PlayAreaWall wall;

        [Header("Start")]
        [Tooltip("Line the play space up with the start point at the beginning (while the screen is black).")]
        public bool alignPlayerOnBegin = true;
        [Tooltip("Seconds of black before the plaza fades in.")]
        public float introSeconds = 1f;

        [Header("Before it notices you")]
        [Tooltip("At the start, movement is ignored for this long, in seconds (while the screen fades in).")]
        public float motionGraceSeconds = 3f;
        [Tooltip("If nothing has startled a pigeon after this many seconds, one flies off by itself (0 = never).")]
        public float maxExploreSeconds = 60f;
        [Tooltip("Off (default): only startling a pigeon gives the player away. " +
                 "On: any movement of the head or hands does (the original rule).")]
        public bool anyMovementAlerts;

        [Header("The pigeons")]
        [Tooltip("Inside this distance (metres) moving too quickly startles a pigeon.")]
        public float birdAlarmRadius = 4f;
        [Tooltip("Coming closer than this (metres) always startles it, however slowly.")]
        public float birdPanicRadius = 0.9f;
        [Tooltip("Head speed (m/s, walking included) that startles it inside the alarm radius.")]
        public float birdStartleSpeed = 0.4f;
        [Tooltip("Hand speed (m/s) that startles it inside the alarm radius.")]
        public float birdHandStartleSpeed = 0.8f;
        [Tooltip("How long a speed must stay too high before it counts, in seconds.")]
        public float birdSustainSeconds = 0.15f;

        [Header("The hunt")]
        [Tooltip("Seconds from the pigeon's shriek until the giant's hands have closed round the player.")]
        public float huntSeconds = 60f;
        [Tooltip("Delay between the bird's shriek and the Sentinel starting to turn, in seconds.")]
        public float shriekToTurnSeconds = 0.35f;
        [Tooltip("Pause between the Sentinel facing the player and starting to come, in seconds.")]
        public float alertPauseSeconds = 0.8f;
        [Tooltip("Fastest the player can walk with the stick while it hunts them, m/s (it follows anyway).")]
        public float huntMaxSpeed = 0.7f;

        [Header("Grab")]
        [Tooltip("Point of the grab (0..1) at which the screen starts fading to black.")]
        [Range(0f, 1f)] public float grabFadeStart = 0.82f;
        [Tooltip("Seconds of black after the hands have closed, before the level ends.")]
        public float caughtHoldSeconds = 2f;

        [Header("Player")]
        [Tooltip("Player height in metres. 0 = measure it from the headset at the start.")]
        public float playerHeightOverride;
        [Tooltip("Leave empty to use the OVRCameraRig (or main camera) found in the scene.")]
        public Transform headOverride;
        public Transform rigRootOverride;

        [Header("Finish")]
        [Tooltip("Scene loaded after the level ends. Ignored if empty or not in the build's scene list.")]
        public string returnSceneName = "MuseumHub";
        public float returnDelaySeconds = 3f;
        [Tooltip("Hold B / Y (or Esc) to leave. Turn off if a shared quit button calls Quit().")]
        public bool handleQuitInput = true;
        public float quitHoldSeconds = 1.2f;

        [Header("Events")]
        public UnityEvent onLevelStarted = new UnityEvent();
        public UnityEvent onAlerted = new UnityEvent();
        public UnityEvent onCaught = new UnityEvent();
        public UnityEvent onPlayerQuit = new UnityEvent();

        /// <summary>Raised once when the level ends, whichever way it ends.</summary>
        public static event Action<MegalophobiaLevel, MegalophobiaResult> Finished;

        public MegalophobiaState State { get; private set; } = MegalophobiaState.Intro;
        /// <summary>Win (caught: the player faced it) or Quit once decided; None while it is running.</summary>
        public MegalophobiaResult Result { get; private set; } = MegalophobiaResult.None;
        /// <summary>Seconds since the giant noticed the player (0 before).</summary>
        public float HuntElapsedSeconds { get; private set; }
        /// <summary>Seconds of the hunt left (Hunt Seconds before it starts).</summary>
        public float HuntRemainingSeconds => Mathf.Max(0f, huntSeconds - HuntElapsedSeconds);
        /// <summary>0 before the hunt, rising to 1 as the hands close.</summary>
        public float Hunt01 => HuntStarted ? Mathf.Clamp01(HuntElapsedSeconds / Mathf.Max(0.1f, huntSeconds)) : 0f;
        public bool HuntStarted { get; private set; }
        /// <summary>Seconds spent before the giant noticed the player.</summary>
        public float ExploreSeconds { get; private set; }
        /// <summary>Player height in metres, as used to size the Sentinel.</summary>
        public float PlayerHeight { get; private set; }
        /// <summary>What gave the player away (None if the pigeon flew off by itself).</summary>
        public MotionSource LastAlertSource { get; private set; }
        /// <summary>How nervous the most nervous pigeon is, 0..1 (0 when the player is far from them all).</summary>
        public float BirdNervous01 { get; private set; }
        /// <summary>The pigeon that gave the player away (null if it was not a pigeon).</summary>
        public StartleBird StartledBird { get; private set; }
        /// <summary>Speed of the player's head in the world (walking included), m/s.</summary>
        public float HeadWorldSpeed { get; private set; }
        /// <summary>The player's head (for tests and other systems).</summary>
        public Transform PlayerHead => rig != null ? rig.head : null;
        public Transform PlayerRigRoot => rig != null ? rig.root : null;

        PlayerRigRef rig;
        float quitHeldTime;
        bool grabFading;
        bool grabSoundPlayed;
        float graceUntil;
        float normalWalkSpeed;
        Vector3 lastHead;
        bool hasLastHead;
        float birdAbove;
        // Recent head positions: speed is measured over a short window, so uneven frames (and the rig
        // moving the head before or after this script runs) do not make it spike.
        readonly System.Collections.Generic.Queue<(float time, Vector3 position)> headTrail =
            new System.Collections.Generic.Queue<(float, Vector3)>();
        const float SpeedWindow = 0.25f;

        void Start()
        {
            rig = PlayerRigRef.Find(headOverride, rigRootOverride);
            if (rig == null)
            {
                Debug.LogError("[Megalophobia] No player head found. Add an OVRCameraRig (or a camera tagged MainCamera) to the scene.");
                enabled = false;
                return;
            }

            fader.AttachTo(rig.head);
            fader.SetImmediate(1f, Color.black);
            if (vignette != null) vignette.AttachTo(rig.head);
            detector.Disarm();
            detector.Moved += OnMoved;
            if (locomotion != null)
            {
                locomotion.Bind(rig.head, rig.root);
                normalWalkSpeed = locomotion.maxSpeed;
            }
            if (wall != null) wall.Bind(rig.head, rig.root);
            foreach (StartleBird b in birds)
                if (b != null && b.avoid == null) b.avoid = startPoint;
            ResetBirds();

            StartCoroutine(IntroRoutine());
        }

        void OnDestroy()
        {
            if (detector != null) detector.Moved -= OnMoved;
        }

        // ------------------------------------------------------------------ public API

        /// <summary>The player leaves. Fades out, raises onPlayerQuit and Finished, returns to the hub if it can.</summary>
        public void Quit()
        {
            if (State == MegalophobiaState.Caught || State == MegalophobiaState.Quit) return;
            StopAllCoroutines();
            StartCoroutine(QuitRoutine());
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (rig == null) return;
            float dt = Time.deltaTime;

            if (HuntStarted && (State == MegalophobiaState.Alert || State == MegalophobiaState.Approach || State == MegalophobiaState.Grab))
                HuntElapsedSeconds += dt;

            if (handleQuitInput && State != MegalophobiaState.Caught && State != MegalophobiaState.Quit)
            {
                quitHeldTime = AcroInput.QuitHeld() ? quitHeldTime + dt : 0f;
                if (quitHeldTime >= quitHoldSeconds)
                {
                    quitHeldTime = 0f;
                    Quit();
                    return;
                }
            }

            if (State == MegalophobiaState.Explore) UpdateExplore();
            UpdateMood();
        }

        void UpdateExplore()
        {
            ExploreSeconds += Time.deltaTime;
            WatchBird();
            if (State != MegalophobiaState.Explore) return;
            if (maxExploreSeconds > 0f && ExploreSeconds >= maxExploreSeconds) Alert(MotionSource.None);
        }

        /// <summary>Sets the sound mix, the heartbeat and the vignette from the current state.</summary>
        void UpdateMood()
        {
            float danger = 0f, tension = 0f, edge = 0f, heart = 0f;
            switch (State)
            {
                case MegalophobiaState.Intro:
                    tension = 0.1f;
                    break;
                case MegalophobiaState.Explore:
                {
                    float agitation = anyMovementAlerts ? (detector.InGrace ? 0f : detector.Agitation01) : BirdNervous01;
                    float watched = sentinel.IsStaring ? 0.3f : sentinel.EyesOnPlayer ? 0.12f : 0f;
                    tension = 0.15f + 0.4f * agitation + watched;
                    edge = 0.06f + 0.3f * agitation;
                    break;
                }
                case MegalophobiaState.Alert:
                case MegalophobiaState.Approach:
                case MegalophobiaState.Grab:
                {
                    // A minute of it: everything builds with the time it has been hunting you.
                    float hunt = Hunt01;
                    float near = Mathf.Max(hunt, sentinel.Proximity01);
                    danger = State == MegalophobiaState.Alert ? 0.15f : near;
                    tension = 0.55f + 0.45f * near;
                    edge = State == MegalophobiaState.Grab ? 0.35f : 0.12f + 0.45f * near;
                    // The heart starts slow and faint the moment it notices you, and ends racing.
                    heart = Mathf.Lerp(0.05f, 1f, Mathf.Pow(hunt, 1.15f));
                    break;
                }
                case MegalophobiaState.Caught:
                case MegalophobiaState.Quit:
                    tension = 0.1f;
                    break;
            }
            // A light tunnel while walking with the stick, for comfort.
            if (locomotion != null && locomotion.AllowMove && State != MegalophobiaState.Grab)
                edge += 0.3f * Mathf.Clamp01(locomotion.Speed / Mathf.Max(0.1f, normalWalkSpeed));
            if (ambience != null)
            {
                ambience.SetTargets(danger, tension);
                ambience.Heart01 = heart;
            }
            if (vignette != null) vignette.Baseline = edge;
        }

        /// <summary>The pigeons notice a player who moves quickly near them, or comes right up to one.</summary>
        void WatchBird()
        {
            float dt = Time.deltaTime;
            float now = Time.time;
            Vector3 headPosition = rig.head.position;
            // A jump of more than a metre in one frame is the tracking (or a teleport), not a movement.
            if (!hasLastHead || (headPosition - lastHead).magnitude > 1f) headTrail.Clear();
            lastHead = headPosition;
            hasLastHead = true;
            headTrail.Enqueue((now, headPosition));
            while (headTrail.Count > 2 && now - headTrail.Peek().time > SpeedWindow) headTrail.Dequeue();
            (float t0, Vector3 p0) = headTrail.Peek();
            float span = now - t0;
            HeadWorldSpeed = span > 0.05f ? Vector3.Distance(headPosition, p0) / span : 0f;

            BirdNervous01 = 0f;
            if (anyMovementAlerts) return;
            bool grace = Time.time < graceUntil;
            float headRatio = HeadWorldSpeed / Mathf.Max(0.01f, birdStartleSpeed);
            float handRatio = Mathf.Max(detector.LeftHandSpeed, detector.RightHandSpeed) / Mathf.Max(0.01f, birdHandStartleSpeed);
            float ratio = Mathf.Max(headRatio, handRatio);

            // The nearest pigeon within reach decides; every pigeon gets its own nervousness.
            StartleBird nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (StartleBird b in birds)
            {
                if (b == null || b.HasFlown) continue;
                Vector3 toBird = b.transform.position - headPosition;
                toBird.y = 0f;
                float distance = toBird.magnitude;
                b.Nervous01 = grace || distance > birdAlarmRadius ? 0f
                    : Mathf.Clamp01(0.45f * (1f - Mathf.InverseLerp(birdPanicRadius, birdAlarmRadius, distance)) + 0.6f * ratio);
                BirdNervous01 = Mathf.Max(BirdNervous01, b.Nervous01);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = b;
                }
            }
            if (grace || nearest == null || nearestDistance > birdAlarmRadius)
            {
                birdAbove = 0f;
                return;
            }
            if (nearestDistance < birdPanicRadius)
            {
                Alert(MotionSource.NearBird, nearest);
                return;
            }

            birdAbove = ratio > 1f ? birdAbove + dt : 0f;
            if (birdAbove >= birdSustainSeconds)
            {
                MotionSource source = headRatio >= handRatio ? MotionSource.Head
                    : detector.LeftHandSpeed > detector.RightHandSpeed ? MotionSource.LeftHand : MotionSource.RightHand;
                Alert(source, nearest);
            }
        }

        void OnMoved(MotionSource source)
        {
            if (anyMovementAlerts) Alert(source);
        }

        void Alert(MotionSource source, StartleBird culprit = null)
        {
            if (State != MegalophobiaState.Explore) return;
            LastAlertSource = source;
            StartledBird = culprit;
            StartCoroutine(HuntSequence());
        }

        /// <summary>Lands every pigeon on a perch, spread out round the start.</summary>
        void ResetBirds()
        {
            var taken = new System.Collections.Generic.List<Vector3>();
            foreach (StartleBird b in birds)
                if (b != null) b.ResetToPerch(taken);
        }

        /// <summary>The culprit shrieks and bursts away; the other pigeons take off a moment later.</summary>
        IEnumerator ScatterBirds(StartleBird culprit, Vector3 from)
        {
            if (culprit == null)
            {
                // Given away some other way: the nearest pigeon cries out.
                float best = float.MaxValue;
                foreach (StartleBird b in birds)
                {
                    if (b == null || b.HasFlown) continue;
                    float d = (b.transform.position - from).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        culprit = b;
                    }
                }
            }
            if (culprit != null) culprit.Startle(from);
            foreach (StartleBird b in birds)
            {
                if (b == null || b == culprit || b.HasFlown) continue;
                yield return new WaitForSeconds(UnityEngine.Random.Range(0.08f, 0.35f));
                b.Startle(from, false);
            }
        }

        // ------------------------------------------------------------------ the sequence

        IEnumerator IntroRoutine()
        {
            SetState(MegalophobiaState.Intro);

            // Give the headset a moment to report a real pose before lining the room up with the level.
            yield return new WaitForSeconds(0.3f);
            if (alignPlayerOnBegin && startPoint != null) rig.Align(rig.head.position, rig.head.forward, startPoint);
            MeasurePlayer();
            if (ambience != null) ambience.SetMaster(1f);
            yield return new WaitForSeconds(Mathf.Max(0f, introSeconds - 0.3f));

            SetState(MegalophobiaState.Explore);
            Result = MegalophobiaResult.None;
            grabFading = false;
            grabSoundPlayed = false;
            graceUntil = Time.time + motionGraceSeconds;
            hasLastHead = false;
            birdAbove = 0f;
            if (anyMovementAlerts) detector.Arm(motionGraceSeconds);
            else detector.Disarm();
            if (locomotion != null)
            {
                locomotion.maxSpeed = normalWalkSpeed;
                locomotion.AllowMove = !anyMovementAlerts;
            }
            sentinel.watchTarget = rig.head;
            onLevelStarted.Invoke();
            yield return fader.FadeTo(0f, 2f); // the grace time covers the fade-in
        }

        IEnumerator HuntSequence()
        {
            // Alert: the bird shrieks and bursts into the air; the Sentinel stops and turns to the player.
            // From now on the clock runs: Hunt Seconds until its hands close.
            SetState(MegalophobiaState.Alert);
            HuntStarted = true;
            HuntElapsedSeconds = 0f;
            detector.Disarm();
            BirdNervous01 = 0f;
            // The player may still move, but slowly: it follows them, there is no getting away.
            if (locomotion != null)
            {
                locomotion.maxSpeed = Mathf.Min(normalWalkSpeed, huntMaxSpeed);
                locomotion.AllowMove = true;
            }
            StartCoroutine(ScatterBirds(StartledBird, rig.head.position));
            onAlerted.Invoke();

            // The approach takes whatever is left of the minute after the turn, the pause and the grab.
            sentinel.approachSeconds = Mathf.Max(5f, huntSeconds - shriekToTurnSeconds - sentinel.turnSeconds - alertPauseSeconds - sentinel.grabSeconds);

            yield return new WaitForSeconds(shriekToTurnSeconds);
            if (ambience != null) ambience.PlayAlert();
            yield return sentinel.TurnToward(rig.head);
            yield return new WaitForSeconds(alertPauseSeconds);

            // Approach: it comes at the player, growing, bending down and snatching at them.
            SetState(MegalophobiaState.Approach);
            yield return sentinel.Approach(rig.head);

            // Grab: the hands close around the player and the view goes black.
            SetState(MegalophobiaState.Grab);
            if (locomotion != null) locomotion.AllowMove = false;
            yield return sentinel.Grab(rig.head, OnGrabProgress);
            if (ambience != null) ambience.SetMaster(0.25f);
            if (vignette != null) vignette.Clear();
            if (!grabFading) yield return fader.FadeTo(1f, 0.3f, Color.black);

            SetState(MegalophobiaState.Caught);
            Result = MegalophobiaResult.Win; // being caught is the end: the player faced it
            onCaught.Invoke();
            yield return new WaitForSeconds(caughtHoldSeconds);
            if (ambience != null) ambience.SetMaster(0f);
            Finished?.Invoke(this, Result);
            yield return ReturnRoutine();
        }

        void OnGrabProgress(float k)
        {
            // The crushing sound starts as the hand comes down over the player.
            if (!grabSoundPlayed && k >= 0.4f)
            {
                grabSoundPlayed = true;
                if (ambience != null) ambience.PlayGrab();
            }
            if (grabFading || k < grabFadeStart) return;
            grabFading = true;
            AcroHaptics.Pulse(1f, 0.9f);
            float remaining = Mathf.Max(0.3f, sentinel.grabSeconds * (1f - grabFadeStart));
            fader.FadeTo(1f, remaining, Color.black);
        }

        IEnumerator QuitRoutine()
        {
            Result = MegalophobiaResult.Quit;
            SetState(MegalophobiaState.Quit);
            detector.Disarm();
            if (locomotion != null) locomotion.AllowMove = false;
            if (ambience != null) ambience.SetMaster(0f);
            yield return fader.FadeTo(1f, 0.6f, Color.black);
            if (vignette != null) vignette.Clear();

            onPlayerQuit.Invoke();
            Finished?.Invoke(this, Result);
            yield return ReturnRoutine();
        }

        IEnumerator ReturnRoutine()
        {
            if (string.IsNullOrEmpty(returnSceneName) || !Application.CanStreamedLevelBeLoaded(returnSceneName))
                yield break; // nothing to go back to yet: stay here and let the events decide what happens

            yield return new WaitForSeconds(returnDelaySeconds);
            yield return fader.FadeTo(1f, 0.5f, Color.black);
            SceneManager.LoadScene(returnSceneName);
        }

        // ------------------------------------------------------------------ helpers

        void MeasurePlayer()
        {
            float height = playerHeightOverride;
            if (height <= 0f)
            {
                // Eye height above the rig floor, plus the top of the head.
                float eye = rig.head.position.y - rig.root.position.y;
                height = Mathf.Clamp(eye + 0.1f, 1.1f, 2.2f);
            }
            PlayerHeight = height;
            sentinel.PlayerHeight = height;
            sentinel.SetHeightMultiplier(sentinel.HeightMultiplier);
        }

        public void Resettle(float seconds)
        {
            graceUntil = Mathf.Max(graceUntil, Time.time + seconds);
            hasLastHead = false;
            birdAbove = 0f;
            if (detector != null) detector.Forget();
        }

        public void Remeasure()
        {
            if (PlayerHeight > 0f) MeasurePlayer();
        }

        void SetState(MegalophobiaState next)
        {
            State = next;
        }
    }
}
