// Outlastaphobia - Level 2: Megalophobia (fear of giant things).
// Stand still in an empty giant city while the Sentinel patrols. Move, and it comes for you.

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
    ///   Intro -> Endure --(player moved)--> Alert -> Approach -> Grab -> Lost (or Won, see Caught Counts As Win)
    ///              \--(timer ran out)--> Won
    ///   Holding B / Y (Esc on a keyboard) leaves the level from any state except Won.
    ///   From Lost, A / trigger (Space) starts another attempt.
    ///
    /// Hooks for the rest of the game:
    ///   onSurvived / onCaught / onPlayerQuit   UnityEvents, wire them up in the Inspector
    ///   MegalophobiaLevel.Finished             static C# event with the result
    ///   Quit(), Retry()                        call these from your own UI if you turn the built-in input off
    ///   ElapsedSeconds, AlertCount, Result     for a results screen
    ///
    /// The player's camera is never moved or rotated during play. The only change to the rig is one
    /// alignment with the start point while the screen is still black at the very beginning.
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
        [Tooltip("Large panel for the intro and the results.")]
        public HeadMessage message;
        [Tooltip("Small panel low in the view for the countdown.")]
        public HeadMessage hud;
        [Tooltip("Optional: sound mix (drone, hum, heartbeat, one-shots).")]
        public MegalophobiaAmbience ambience;
        [Tooltip("Optional: darkens the edges of the view as the giant gets closer.")]
        public EdgeVignette vignette;
        [Tooltip("Optional: the bird whose shriek gives the player away.")]
        public StartleBird bird;

        [Header("Intro")]
        [Tooltip("Start the countdown straight away, without the intro text (e.g. when the hub already explained the level).")]
        public bool skipIntro;
        [Tooltip("Line the play space up with the start point at the beginning (while the screen is black).")]
        public bool alignPlayerOnBegin = true;
        [Tooltip("How long the intro text stays up, in seconds. A / trigger skips it after Intro Min Seconds.")]
        public float introSeconds = 9f;
        public float introMinSeconds = 2.5f;

        [Header("Endure")]
        [Tooltip("How long the player has to stay still to win, in seconds.")]
        public float endureSeconds = 120f;
        [Tooltip("At the start of every attempt, movement is ignored for this long, in seconds.")]
        public float motionGraceSeconds = 3f;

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
        /// <summary>The player's head (for tests and other systems).</summary>
        public Transform PlayerHead => rig != null ? rig.head : null;
        public Transform PlayerRigRoot => rig != null ? rig.root : null;

        PlayerRigRef rig;
        float stateTime;
        float quitHeldTime;
        bool grabFading;
        bool grabSoundPlayed;
        string shownHud;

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
            if (hud != null) hud.SetHead(rig.head);
            detector.Disarm();
            detector.Moved += OnMoved;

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
                    float agitation = detector.InGrace ? 0f : detector.Agitation01;
                    tension = 0.15f + 0.25f * progress + 0.4f * agitation;
                    edge = 0.06f + 0.35f * agitation; // the edges darken as the player gets close to moving too much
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
            ShowHud(HudText());
            if (RemainingSeconds <= 0f) StartCoroutine(SurvivedRoutine());
        }

        void OnMoved(MotionSource source)
        {
            if (State != MegalophobiaState.Endure) return;
            LastAlertSource = source;
            StartCoroutine(CaughtSequence());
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
                message.Show(IntroText());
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
            detector.Arm(motionGraceSeconds);
            shownHud = null;
            ShowHud(HudText());
        }

        IEnumerator CaughtSequence()
        {
            // Alert: something gave the player away. The bird shrieks and bursts into the air; the Sentinel
            // stops and turns to face the player.
            SetState(MegalophobiaState.Alert);
            AlertCount++;
            detector.Disarm();
            HideHud();
            if (bird != null) bird.Startle();
            onAlerted.Invoke();
            yield return new WaitForSeconds(shriekToTurnSeconds);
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
                    message.Show("<size=130%><b>YOU FACED IT</b></size>\n\n" +
                                 "It held you in its hands,\nand you are still here.\n\n" + StatsText());
                Finished?.Invoke(this, Result);
                yield return ReturnRoutine();
                yield break;
            }

            SetState(MegalophobiaState.Lost);
            Result = MegalophobiaResult.Lose;
            if (showResultMessages)
                message.Show("<size=130%><b>IT CAUGHT YOU</b></size>\n\n" +
                             "Press A / trigger to try again.\nHold B / Y to leave.\n\n" + StatsText());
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
            if (message != null) message.Hide();
            sentinel.ResetToPatrol();
            if (bird != null) bird.ResetToPerch();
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
            HideHud();
            AcroHaptics.Pulse(0.4f, 0.25f);
            if (ambience != null) ambience.PlaySuccess();
            if (vignette != null) vignette.Clear();

            if (showResultMessages)
                message.Show("<size=130%><b>YOU OUTLASTED IT</b></size>\n\n" +
                             "You stood your ground\nfor " + FormatTime(endureSeconds) + ".\n\n" + StatsText());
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
            HideHud();
            if (ambience != null) ambience.SetMaster(0f);
            yield return fader.FadeTo(1f, 0.6f, Color.black);
            if (vignette != null) vignette.Clear();

            if (showResultMessages) message.Show("<size=130%><b>You stepped away.</b></size>\n\nThat still took courage.");
            else if (message != null) message.Hide();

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

        string IntroText()
        {
            return "<size=130%><b>MEGALOPHOBIA</b></size>\n" +
                   "<size=80%>fear of giant things</size>\n\n" +
                   "Something enormous watches over this city.\n" +
                   "Stay completely still for " + FormatTime(endureSeconds) + ".\n" +
                   "If it notices you move, it will come for you.\n\n" +
                   "<size=80%>Hold B / Y at any time to leave.</size>";
        }

        string HudText()
        {
            if (detector.InGrace) return "<size=80%>Get still...</size>\n<b>" + FormatTime(RemainingSeconds) + "</b>";
            string text = "<size=80%>Stay still...</size>\n<b>" + FormatTime(RemainingSeconds) + "</b>";
            if (detector.Agitation01 > 0.6f) text = "<size=80%><color=#FF7A5C>Too much movement!</color></size>\n<b>" + FormatTime(RemainingSeconds) + "</b>";
            return text;
        }

        string StatsText()
        {
            string alerts = AlertCount == 1 ? "1 time" : AlertCount + " times";
            return "<size=80%>It noticed you " + alerts + ".</size>";
        }

        void ShowHud(string text)
        {
            if (hud == null || text == shownHud) return;
            if (!hud.Visible) hud.Show(text);
            else hud.SetText(text);
            shownHud = text;
        }

        void HideHud()
        {
            if (hud != null) hud.Hide();
            shownHud = null;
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
