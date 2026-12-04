// Outlastaphobia - Level 2: Megalophobia (fear of giant things).
// Outlast the Sentinel watching over an empty giant city. Startle the pigeon, and it comes for you.

using System;
using System.Collections;
using Outlastaphobia.Acrophobia;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Outlastaphobia.Megalophobia
{
    public enum MegalophobiaState { Intro, Endure, Alert, Approach, Grab, Lost, Won, Quit }

    public enum MegalophobiaResult { None, Win, Lose, Quit }

    /// <summary>
    /// Runs the level from start to finish and is the only thing other systems need to talk to.
    ///
    ///   Intro -> Endure --(the pigeon was startled)--> Alert -> Approach -> Grab -> Lost (or Won, see Caught Counts As Win)
    ///              \--(timer ran out)--> Won
    ///
    /// During the countdown the player may look round and walk (on foot, or with the left stick). Pigeons
    /// perch here and there on the plaza, away from the start: moving quickly near one (head or hands), or
    /// coming right up to it, startles it, and its shriek gives the player away. Creeping past slowly is fine.
    /// There is no panel or HUD: short lines appear as big subtitles for a few seconds and fade away, and
    /// the result comes up as large text in the middle of the view.
    /// (Any Movement Alerts brings back the original rule: any movement of the head or hands gives the
    /// player away.)
    ///   Holding B / Y (Esc on a keyboard) leaves the level from any state except Won.
    ///   From Lost, A / trigger (Space) starts another attempt.
    ///
    /// Hooks for the rest of the game:
    ///   onSurvived / onCaught / onPlayerQuit   UnityEvents, wire them up in the Inspector
    ///   MegalophobiaLevel.Finished             static C# event with the result
    ///   Quit(), Retry()                        call these from your own UI if you turn the built-in input off
    ///   ElapsedSeconds, AlertCount, Result     for a results screen
    ///
    /// The level itself never moves the player's camera during play. The rig is lined up with the start
    /// point while the screen is black (at the beginning and before each retry); otherwise only the
    /// player moves it (StickLocomotion), and only during the countdown.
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
        [Tooltip("Large text in the middle of the view: the title, the alert and the result.")]
        public HeadCaption message;
        [Tooltip("Subtitle-style text a little below the middle of the view: tips, warnings and the time left.")]
        public HeadCaption subtitle;
        [Tooltip("Optional: sound mix (drone, hum, heartbeat, one-shots).")]
        public MegalophobiaAmbience ambience;
        [Tooltip("Optional: darkens the edges of the view as the giant gets closer.")]
        public EdgeVignette vignette;
        [Tooltip("The pigeons: startling any of them gives the player away.")]
        public StartleBird[] birds = new StartleBird[0];
        [Tooltip("Optional: walking with the thumbstick on a headset.")]
        public StickLocomotion locomotion;

        [Header("Intro")]
        [Tooltip("Start the countdown straight away, without the intro text (e.g. when the hub already explained the level).")]
        public bool skipIntro;
        [Tooltip("Line the play space up with the start point at the beginning (while the screen is black).")]
        public bool alignPlayerOnBegin = true;
        [Tooltip("How long the title stays up, in seconds. A / trigger skips it after Intro Min Seconds.")]
        public float introSeconds = 4f;
        public float introMinSeconds = 1.5f;
        [Tooltip("How long each subtitle stays up, in seconds.")]
        public float subtitleSeconds = 4f;

        [Header("Endure")]
        [Tooltip("How long the player has to stay still to win, in seconds.")]
        public float endureSeconds = 120f;
        [Tooltip("At the start of every attempt, movement is ignored for this long, in seconds.")]
        public float motionGraceSeconds = 3f;
        [Tooltip("Off (default): the player may walk about; only startling the pigeon gives them away. " +
                 "On: any movement of the head or hands gives them away (the original rule; walking is then off too).")]
        public bool anyMovementAlerts;

        [Header("The pigeons")]
        [Tooltip("Inside this distance (metres) moving too quickly startles a pigeon.")]
        public float birdAlarmRadius = 5.5f;
        [Tooltip("Coming closer than this (metres) always startles it, however slowly.")]
        public float birdPanicRadius = 1.3f;
        [Tooltip("Head speed (m/s, walking included) that startles it inside the alarm radius. Creep slower than this.")]
        public float birdStartleSpeed = 0.75f;
        [Tooltip("Hand speed (m/s) that startles it inside the alarm radius.")]
        public float birdHandStartleSpeed = 1.1f;
        [Tooltip("How long a speed must stay too high before it counts, in seconds.")]
        public float birdSustainSeconds = 0.25f;

        [Header("Alert")]
        [Tooltip("Delay between the bird's shriek and the Sentinel starting to turn, in seconds.")]
        public float shriekToTurnSeconds = 0.35f;
        [Tooltip("Pause between the Sentinel facing the player and starting to come, in seconds.")]
        public float alertPauseSeconds = 0.8f;

        [Header("Grab")]
        [Tooltip("Point of the grab (0..1) at which the screen starts fading to black.")]
        [Range(0f, 1f)] public float grabFadeStart = 0.82f;
        [Tooltip("Seconds of black after the hands have closed, before the result is shown.")]
        public float caughtHoldSeconds = 1.2f;

        [Header("Rules")]
        [Tooltip("Off: being caught loses (the player can try again). On: being caught counts as facing the fear and wins.")]
        public bool caughtCountsAsWin;

        [Header("Player")]
        [Tooltip("Player height in metres. 0 = measure it from the headset at the start.")]
        public float playerHeightOverride;
        [Tooltip("Leave empty to use the OVRCameraRig (or main camera) found in the scene.")]
        public Transform headOverride;
        public Transform rigRootOverride;

        [Header("Finish")]
        [Tooltip("Scene loaded after the level ends. Ignored if empty or not in the build's scene list.")]
        public string returnSceneName = "MuseumHub";
        public float returnDelaySeconds = 7f;
        [Tooltip("Show the simple built-in result text. Turn off once the shared success / quit screens exist.")]
        public bool showResultMessages = true;
        [Tooltip("Hold B / Y (or Esc) to leave. Turn off if a shared quit button calls Quit().")]
        public bool handleQuitInput = true;
        public float quitHoldSeconds = 1.2f;

        [Header("Events")]
        public UnityEvent onLevelStarted = new UnityEvent();
        public UnityEvent onAlerted = new UnityEvent();
        public UnityEvent onSurvived = new UnityEvent();
        public UnityEvent onCaught = new UnityEvent();
        public UnityEvent onPlayerQuit = new UnityEvent();

        /// <summary>Raised once when the level ends, whichever way it ends.</summary>
        public static event Action<MegalophobiaLevel, MegalophobiaResult> Finished;

        public MegalophobiaState State { get; private set; } = MegalophobiaState.Intro;
        /// <summary>Win, Lose or Quit once decided; None while an attempt is running.</summary>
        public MegalophobiaResult Result { get; private set; } = MegalophobiaResult.None;
        /// <summary>Time spent in attempts (countdown, alert, approach, grab), in seconds, over all attempts.</summary>
        public float ElapsedSeconds { get; private set; }
        /// <summary>How many times the player has given themselves away.</summary>
        public int AlertCount { get; private set; }
        /// <summary>Attempts started (1 for the first).</summary>
        public int AttemptCount { get; private set; }
        /// <summary>Seconds left on the countdown of the current attempt.</summary>
        public float RemainingSeconds { get; private set; }
        /// <summary>Player height in metres, as used to size the Sentinel.</summary>
        public float PlayerHeight { get; private set; }
        /// <summary>What gave the player away last time.</summary>
        public MotionSource LastAlertSource { get; private set; }
        /// <summary>How nervous the most nervous pigeon is, 0..1 (0 when the player is far from them all).</summary>
        public float BirdNervous01 { get; private set; }
        /// <summary>The pigeon that gave the player away last time (null if it was not a pigeon).</summary>
        public StartleBird StartledBird { get; private set; }
        /// <summary>Speed of the player's head in the world (walking included), m/s.</summary>
        public float HeadWorldSpeed { get; private set; }
        /// <summary>The player's head (for tests and other systems).</summary>
        public Transform PlayerHead => rig != null ? rig.head : null;
        public Transform PlayerRigRoot => rig != null ? rig.root : null;

        PlayerRigRef rig;
        float stateTime;
        float quitHeldTime;
        bool grabFading;
        bool grabSoundPlayed;
        float graceUntil;
        // Subtitles waiting their turn (the tips at the start), and when the subtitle is free again.
        readonly System.Collections.Generic.Queue<string> subtitleQueue = new System.Collections.Generic.Queue<string>();
        float subtitleFreeAt;
        float nextNervousLine, nextStareLine, nextMovementLine;
        bool wasStaring;
        int lastAnnounced;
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
            if (message != null) message.SetHead(rig.head);
            if (subtitle != null) subtitle.SetHead(rig.head);
            detector.Disarm();
            detector.Moved += OnMoved;
            if (locomotion != null) locomotion.Bind(rig.head, rig.root);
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

        /// <summary>Starts another attempt after being caught.</summary>
        public void Retry()
        {
            if (State != MegalophobiaState.Lost) return;
            StopAllCoroutines();
            StartCoroutine(RetryRoutine());
        }

        /// <summary>The player leaves. Fades out, raises onPlayerQuit and Finished, returns to the hub if it can.</summary>
        public void Quit()
        {
            if (State == MegalophobiaState.Won || State == MegalophobiaState.Quit) return;
            StopAllCoroutines();
            StartCoroutine(QuitRoutine());
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (rig == null) return;
            stateTime += Time.deltaTime;

            bool inAttempt = State == MegalophobiaState.Endure || State == MegalophobiaState.Alert ||
                             State == MegalophobiaState.Approach || State == MegalophobiaState.Grab;
            if (inAttempt) ElapsedSeconds += Time.deltaTime;

            if (handleQuitInput && State != MegalophobiaState.Won && State != MegalophobiaState.Quit)
            {
                quitHeldTime = AcroInput.QuitHeld() ? quitHeldTime + Time.deltaTime : 0f;
                if (quitHeldTime >= quitHoldSeconds)
                {
                    quitHeldTime = 0f;
                    Quit();
                    return;
                }
            }

            switch (State)
            {
                case MegalophobiaState.Endure: UpdateEndure(); break;
                case MegalophobiaState.Lost:
                    if (stateTime > 1f && AcroInput.ConfirmPressed()) Retry();
                    break;
            }
            UpdateMood();
        }

        /// <summary>Sets the sound mix and the vignette from the current state.</summary>
        void UpdateMood()
        {
            float danger = 0f, tension = 0f, edge = 0f;
            switch (State)
            {
                case MegalophobiaState.Intro:
                    tension = 0.1f;
                    break;
                case MegalophobiaState.Endure:
                {
                    float progress = endureSeconds > 0f ? 1f - RemainingSeconds / endureSeconds : 1f;
                    float agitation = anyMovementAlerts ? (detector.InGrace ? 0f : detector.Agitation01) : BirdNervous01;
                    float watched = sentinel.IsStaring ? 0.3f : sentinel.EyesOnPlayer ? 0.12f : 0f;
                    tension = 0.15f + 0.2f * progress + 0.4f * agitation + watched;
                    edge = 0.06f + 0.35f * agitation; // the edges darken as the player gets close to giving themselves away
                    // A light tunnel while walking with the stick, for comfort.
                    if (locomotion != null) edge += 0.3f * Mathf.Clamp01(locomotion.Speed / Mathf.Max(0.1f, locomotion.maxSpeed));
                    break;
                }
                case MegalophobiaState.Alert:
                    danger = 0.2f;
                    tension = 0.75f;
                    edge = 0.2f;
                    break;
                case MegalophobiaState.Approach:
                    danger = sentinel.Proximity01;
                    tension = 0.65f + 0.35f * sentinel.Proximity01;
                    edge = 0.15f + 0.45f * sentinel.Proximity01;
                    break;
                case MegalophobiaState.Grab:
                    danger = 1f;
                    tension = 1f;
                    edge = 0.35f; // keep the face and the hands visible; the fade does the rest
                    break;
                case MegalophobiaState.Lost:
                case MegalophobiaState.Quit:
                    tension = 0.2f;
                    break;
            }
            if (ambience != null) ambience.SetTargets(danger, tension);
            if (vignette != null) vignette.Baseline = edge;
        }

        void UpdateEndure()
        {
            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - Time.deltaTime);
            WatchBird();
            if (State != MegalophobiaState.Endure) return;
            UpdateSubtitles();
            if (RemainingSeconds <= 0f) StartCoroutine(SurvivedRoutine());
        }

        /// <summary>The pigeon notices a player who moves quickly near it, or comes right up to it.</summary>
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
            if (State != MegalophobiaState.Endure) return;
            LastAlertSource = source;
            StartledBird = culprit;
            StartCoroutine(CaughtSequence());
        }

        /// <summary>Lands every pigeon on a new perch, spread out over the plaza.</summary>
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
            if (!skipIntro && message != null)
            {
                message.Show(TitleText());
                fader.FadeTo(0f, 2f);
                float t = 0f;
                while (t < introSeconds && !(t >= introMinSeconds && AcroInput.ConfirmPressed()))
                {
                    t += Time.deltaTime;
                    yield return null;
                }
                message.Hide();
            }
            else
            {
                yield return fader.FadeTo(0f, 1.2f);
            }

            BeginAttempt();
            if (!skipIntro)
                foreach (string line in IntroLines()) subtitleQueue.Enqueue(line);
            onLevelStarted.Invoke();
        }

        void BeginAttempt()
        {
            SetState(MegalophobiaState.Endure);
            AttemptCount++;
            Result = MegalophobiaResult.None;
            RemainingSeconds = endureSeconds;
            grabFading = false;
            grabSoundPlayed = false;
            graceUntil = Time.time + motionGraceSeconds;
            hasLastHead = false;
            birdAbove = 0f;
            if (anyMovementAlerts) detector.Arm(motionGraceSeconds);
            else detector.Disarm();
            if (locomotion != null) locomotion.AllowMove = !anyMovementAlerts;
            sentinel.watchTarget = rig.head;
            StartledBird = null;
            subtitleQueue.Clear();
            subtitleFreeAt = 0f;
            nextNervousLine = nextStareLine = nextMovementLine = 0f;
            wasStaring = false;
            lastAnnounced = Mathf.CeilToInt(endureSeconds);
            if (subtitle != null) subtitle.Hide(true);
        }

        IEnumerator CaughtSequence()
        {
            // Alert: something gave the player away. The bird shrieks and bursts into the air; the Sentinel
            // stops and turns to face the player.
            SetState(MegalophobiaState.Alert);
            AlertCount++;
            detector.Disarm();
            if (locomotion != null) locomotion.AllowMove = false; // frozen: there is no running from it
            BirdNervous01 = 0f;
            subtitleQueue.Clear();
            if (subtitle != null) subtitle.Hide();
            StartCoroutine(ScatterBirds(StartledBird, rig.head.position));
            onAlerted.Invoke();
            yield return new WaitForSeconds(shriekToTurnSeconds);
            if (message != null) message.Flash("<b>IT HEARD YOU</b>", 2.2f);
            if (ambience != null) ambience.PlayAlert();
            yield return sentinel.TurnToward(rig.head);
            yield return new WaitForSeconds(alertPauseSeconds);

            // Approach: it comes straight at the player, growing all the way.
            SetState(MegalophobiaState.Approach);
            yield return sentinel.Approach(rig.head);

            // Grab: the hands close around the player and the view goes black.
            SetState(MegalophobiaState.Grab);
            yield return sentinel.Grab(rig.head, OnGrabProgress);
            if (ambience != null) ambience.SetMaster(0.25f);
            if (vignette != null) vignette.Clear();
            if (!grabFading) yield return fader.FadeTo(1f, 0.3f, Color.black);
            yield return new WaitForSeconds(caughtHoldSeconds);

            onCaught.Invoke();
            if (caughtCountsAsWin)
            {
                SetState(MegalophobiaState.Won);
                Result = MegalophobiaResult.Win;
                if (showResultMessages)
                    message.Show("<size=130%><b>YOU FACED IT</b></size>\n" +
                                 "<size=60%>It held you in its hands, and you are still here.\n" + StatsText() + "</size>");
                Finished?.Invoke(this, Result);
                yield return ReturnRoutine();
                yield break;
            }

            SetState(MegalophobiaState.Lost);
            Result = MegalophobiaResult.Lose;
            if (showResultMessages)
                message.Show("<size=130%><b>IT CAUGHT YOU</b></size>\n" +
                             "<size=60%>Press A / trigger to try again.  Hold B / Y to leave.\n" + StatsText() + "</size>");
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

        IEnumerator RetryRoutine()
        {
            if (message != null) message.Hide(true);
            // Back to the start point (the player may have walked off), while the screen is still black.
            if (alignPlayerOnBegin && startPoint != null) rig.Align(rig.head.position, rig.head.forward, startPoint);
            sentinel.ResetToPatrol();
            ResetBirds();
            if (ambience != null) ambience.SetMaster(1f);
            Result = MegalophobiaResult.None;
            yield return new WaitForSeconds(0.4f);
            BeginAttempt(); // the grace time covers the fade-in
            yield return fader.FadeTo(0f, 1.2f);
        }

        IEnumerator SurvivedRoutine()
        {
            SetState(MegalophobiaState.Won);
            Result = MegalophobiaResult.Win;
            RemainingSeconds = 0f;
            detector.Disarm();
            if (locomotion != null) locomotion.AllowMove = false;
            sentinel.watchTarget = null;
            subtitleQueue.Clear();
            if (subtitle != null) subtitle.Hide();
            AcroHaptics.Pulse(0.4f, 0.25f);
            if (ambience != null) ambience.PlaySuccess();
            if (vignette != null) vignette.Clear();

            if (showResultMessages)
                message.Show("<size=130%><b>TIME'S UP</b></size>\n<b>YOU OUTLASTED IT</b>\n" +
                             "<size=60%>You stood your ground for " + FormatTime(endureSeconds) + ".\n" + StatsText() + "</size>");
            onSurvived.Invoke();
            Finished?.Invoke(this, Result);
            yield return ReturnRoutine();
        }

        IEnumerator QuitRoutine()
        {
            // Leaving from the "caught" screen keeps the Lose result; leaving mid-attempt is a Quit.
            Result = State == MegalophobiaState.Lost ? MegalophobiaResult.Lose : MegalophobiaResult.Quit;
            SetState(MegalophobiaState.Quit);
            detector.Disarm();
            if (locomotion != null) locomotion.AllowMove = false;
            subtitleQueue.Clear();
            if (subtitle != null) subtitle.Hide(true);
            if (ambience != null) ambience.SetMaster(0f);
            yield return fader.FadeTo(1f, 0.6f, Color.black);
            if (vignette != null) vignette.Clear();

            if (showResultMessages) message.Show("<size=130%><b>You stepped away.</b></size>\n<size=60%>That still took courage.</size>");
            else if (message != null) message.Hide(true);

            onPlayerQuit.Invoke();
            Finished?.Invoke(this, Result);
            yield return ReturnRoutine();
        }

        IEnumerator ReturnRoutine()
        {
            if (string.IsNullOrEmpty(returnSceneName) || !Application.CanStreamedLevelBeLoaded(returnSceneName))
                yield break; // nothing to go back to yet: stay here and let the events decide what happens

            yield return new WaitForSeconds(returnDelaySeconds);
            yield return fader.FadeTo(1f, 0.8f, Color.black);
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

        string TitleText()
        {
            return "<size=130%><b>MEGALOPHOBIA</b></size>\n<size=55%>fear of giant things</size>";
        }

        /// <summary>The rules, shown one subtitle at a time once the countdown has started.</summary>
        string[] IntroLines()
        {
            if (anyMovementAlerts)
                return new[]
                {
                    "Something enormous watches over this city.",
                    "Stay completely still for " + FormatTime(endureSeconds) + ".",
                    "If it sees you move, it will come for you.",
                };
            return new[]
            {
                "Something enormous watches this city.\nOutlast it for " + FormatTime(endureSeconds) + ".",
                "Pigeons peck around the plaza.\nStartle one, and the giant will hear it.",
                "<size=80%>Left stick: walk. Push gently to creep.\nHold B / Y to leave.</size>",
            };
        }

        /// <summary>
        /// Shows the next subtitle when one is due: the tips from the start, warnings when a pigeon gets
        /// nervous or the giant stares, and the time left at a few moments. Each one fades after a few seconds.
        /// </summary>
        void UpdateSubtitles()
        {
            if (subtitle == null) return;
            float now = Time.time;

            // Time left: every half minute, then the last ten seconds.
            int left = Mathf.CeilToInt(RemainingSeconds);
            if (left < lastAnnounced)
            {
                lastAnnounced = left;
                if (left > 0 && left <= 5) Say("<size=140%><b>" + left + "</b></size>", 0.8f, true);
                else if (left == 10) Say("<b>10 seconds</b>", 2f, true);
                else if (left > 0 && left % 30 == 0) Say("<b>" + FormatTime(left) + "</b> left", 2.5f, false);
            }

            if (anyMovementAlerts)
            {
                if (!detector.InGrace && detector.Agitation01 > 0.6f && now >= nextMovementLine)
                {
                    nextMovementLine = now + 5f;
                    Say("<color=#FF7A5C>Too much movement!</color>", 2f, true);
                }
            }
            else if (BirdNervous01 > 0.6f && now >= nextNervousLine)
            {
                nextNervousLine = now + 5f;
                Say("<color=#FF7A5C>The pigeon is about to fly!</color>", 2f, true);
            }
            else if (BirdNervous01 > 0.25f && now >= nextNervousLine)
            {
                nextNervousLine = now + 6f;
                Say("<color=#FFC27A>Careful... a pigeon</color>", 2.2f, true);
            }

            bool staring = sentinel.IsStaring;
            if (staring && !wasStaring && now >= nextStareLine)
            {
                nextStareLine = now + 15f;
                Say("It is looking at you...", 2.5f, false);
            }
            wasStaring = staring;

            if (subtitleQueue.Count > 0 && now >= subtitleFreeAt)
                Say(subtitleQueue.Dequeue(), subtitleSeconds, false);
        }

        /// <summary>Shows a subtitle. 'urgent' ones replace whatever is showing; others wait for a free moment.</summary>
        void Say(string text, float seconds, bool urgent)
        {
            if (subtitle == null) return;
            if (!urgent && Time.time < subtitleFreeAt)
            {
                subtitleQueue.Enqueue(text);
                return;
            }
            subtitle.Flash(text, seconds);
            subtitleFreeAt = Time.time + seconds + subtitle.fadeSeconds + 0.3f;
        }

        string StatsText()
        {
            string alerts = AlertCount == 1 ? "1 time" : AlertCount + " times";
            return "It noticed you " + alerts + ".";
        }

        static string FormatTime(float seconds)
        {
            int s = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        void SetState(MegalophobiaState next)
        {
            State = next;
            stateTime = 0f;
        }
    }
}
