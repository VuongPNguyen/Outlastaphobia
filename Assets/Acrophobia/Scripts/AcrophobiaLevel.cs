// Outlastaphobia - Level 1: Acrophobia (fear of heights).
// Ride a construction hoist to level 57, then walk a plank across the gap to the beacon.

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Outlastaphobia.Acrophobia
{
    public enum LevelState { Calibrating, Riding, Walking, Fallen, Won, Quit }

    public enum LevelResult { ReachedGoal, Quit }

    /// <summary>
    /// Runs the level from start to finish and is the only thing other systems need to talk to.
    ///
    /// Hooks for the rest of the game:
    ///   onReachedGoal / onPlayerQuit   UnityEvents, wire them up in the Inspector
    ///   AcrophobiaLevel.Finished       static C# event with the result
    ///   Begin(), Quit()                call these from your own UI if you turn the built-in input off
    ///   ElapsedSeconds, FallCount      for a results screen
    ///
    /// The player walks for real. Nothing here moves them with a joystick; the level only watches where
    /// their head is. If the head is no longer above a WalkZone, they have stepped off the plank.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class AcrophobiaLevel : MonoBehaviour
    {
        [Header("Layout")]
        [Tooltip("Where the player stands at the start (inside the hoist), facing along the plank.")]
        public Transform startPoint;
        public Transform plankStart;
        public Transform plankEnd;
        [Tooltip("Every area the player may stand on. Leaving all of them means falling.")]
        public WalkZone[] walkZones;
        [Tooltip("Standing here wins the level.")]
        public WalkZone goalZone;

        [Header("Parts")]
        public HoistElevator hoist;
        public PlankSway plank;
        public HeightAmbience ambience;
        public GoalBeacon beacon;
        [Tooltip("Optional. What a gust may do to the player (push to the edge, never off it).")]
        public GustPush gustPush;
        [Tooltip("Optional. Loose objects that fall off the edge when the plank cracks.")]
        public FallingDebris debris;
        public BirdFlock birds;
        public ScreenFader fader;
        public HeadMessage message;
        public CalibrationGuide guide;
        [Tooltip("Marker shown at the start point after a fall.")]
        public GameObject returnMarker;

        [Header("Start")]
        [Tooltip("Skip the 'find a spot' step and start the ride immediately (e.g. when a hub places the player).")]
        public bool skipCalibration;
        [Tooltip("Line the play space up with the level when the ride begins. Turn off if another system positions the player.")]
        public bool alignPlayerOnBegin = true;
        [Tooltip("The level starts by itself after the player has stood still this long. 0 = button only.")]
        public float holdStillSeconds = 4f;
        [Tooltip("Total length of floor the player needs in front of them, shown in the start message.")]
        public float requiredWalkMetres = 3f;

        [Header("Falling")]
        [Tooltip("How long the head may be off every walk zone before it counts as a fall.")]
        public float fallGraceSeconds = 0.3f;
        [Tooltip("How far the view drops while fading to black. Keep it short: long falls cause nausea.")]
        public float fallDropDistance = 3f;
        public float fallDropSeconds = 0.4f;
        [Tooltip("How close to the start point the player must walk back to before trying again.")]
        public float returnRadius = 0.4f;

        [Header("Finish")]
        [Tooltip("Scene loaded after winning or quitting. Ignored if empty or not in the build's scene list.")]
        public string returnSceneName = "MuseumHub";
        public float returnDelaySeconds = 7f;
        [Tooltip("Show the simple built-in result text. Turn off once the shared success / quit screens exist.")]
        public bool showResultMessages = true;
        [Tooltip("Hold B / Y (or Esc) to give up. Turn off if a shared quit button handles it and calls Quit().")]
        public bool handleQuitInput = true;
        public float quitHoldSeconds = 1.2f;

        [Header("Player (optional overrides)")]
        [Tooltip("Leave empty to use the OVRCameraRig (or main camera) found in the scene.")]
        public Transform headOverride;
        public Transform rigRootOverride;

        [Header("Events")]
        public UnityEvent onLevelStarted = new UnityEvent();
        public UnityEvent onFell = new UnityEvent();
        public UnityEvent onReachedGoal = new UnityEvent();
        public UnityEvent onPlayerQuit = new UnityEvent();

        /// <summary>Raised once when the level ends, whichever way it ends.</summary>
        public static event Action<AcrophobiaLevel, LevelResult> Finished;

        public LevelState State { get; private set; } = LevelState.Calibrating;
        /// <summary>Time since the gate opened, in seconds (stops when the level ends).</summary>
        public float ElapsedSeconds { get; private set; }
        public int FallCount { get; private set; }
        /// <summary>0 at the hoist end of the plank, 1 at the far end.</summary>
        public float Progress01 { get; private set; }

        PlayerRigRef rig;

        /// <summary>The player's head and rig root, once the level has found them.</summary>
        public PlayerRigRef Rig => rig;
        float stateTime;
        float unsupportedTime;
        float quitHeldTime;
        float stillTime;
        Vector3 stillPosition;
        float stillYaw;
        int shownCountdown = -1;
        bool gustBeatDone, birdBeatDone, joltBeatDone;
        bool dropping;
        Vector3 rootBeforeDrop;

        const float MinCalibrationSeconds = 2.5f;

        void Start()
        {
            rig = PlayerRigRef.Find(headOverride, rigRootOverride);
            if (rig == null)
            {
                Debug.LogError("[Acrophobia] No player head found. Add an OVRCameraRig (or a camera tagged MainCamera) to the scene.");
                enabled = false;
                return;
            }

            fader.AttachTo(rig.head);
            message.SetHead(rig.head);
            hoist.ResetToBottom();
            ambience.gustsEnabled = false;
            ambience.SetTargets(0f, 1f, 0f);
            if (returnMarker != null) returnMarker.SetActive(false);
            fader.SetImmediate(1f, Color.black);

            if (skipCalibration)
            {
                guide.Show(false);
                Begin();
            }
            else
            {
                EnterCalibration();
            }
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Lines the level up with the player and starts the hoist ride.</summary>
        public void Begin()
        {
            if (State != LevelState.Calibrating || rig == null) return;

            if (alignPlayerOnBegin)
            {
                if (skipCalibration) rig.Align(rig.head.position, rig.head.forward, startPoint);
                else rig.Align(guide.transform.position, guide.transform.forward, startPoint);
            }

            StartCoroutine(RideRoutine());
        }

        /// <summary>The player gives up. Fades out, raises onPlayerQuit and returns to the hub if it can.</summary>
        public void Quit()
        {
            if (State == LevelState.Won || State == LevelState.Quit) return;
            StopAllCoroutines();
            RestoreAfterDrop();
            if (gustPush != null) gustPush.Release();
            StartCoroutine(QuitRoutine());
        }

        public void ForgiveStep() => unsupportedTime = -1f;

        // ------------------------------------------------------------------ per-frame logic

        void Update()
        {
            if (rig == null) return;
            stateTime += Time.deltaTime;

            if (State == LevelState.Walking || State == LevelState.Fallen) ElapsedSeconds += Time.deltaTime;

            if (handleQuitInput && State != LevelState.Won && State != LevelState.Quit)
            {
                quitHeldTime = AcroInput.QuitHeld() ? quitHeldTime + Time.deltaTime : 0f;
                if (quitHeldTime >= quitHoldSeconds)
                {
                    Quit();
                    return;
                }
            }

            switch (State)
            {
                case LevelState.Calibrating: UpdateCalibration(); break;
                case LevelState.Walking: UpdateWalking(); break;
            }
        }

        void EnterCalibration()
        {
            SetState(LevelState.Calibrating);
            guide.Show(true);
            guide.Follow(rig.head, rig.root.position.y, true);
            stillPosition = rig.head.position;
            stillYaw = rig.head.eulerAngles.y;
            stillTime = 0f;
            shownCountdown = -1;
            message.Show(CalibrationText(-1));
        }

        void UpdateCalibration()
        {
            if (skipCalibration) return;
            guide.Follow(rig.head, rig.root.position.y, false);

            // Standing still (and looking one way) for a few seconds starts the level without any button.
            Vector3 p = rig.head.position;
            float yaw = rig.head.eulerAngles.y;
            Vector2 moved = new Vector2(p.x - stillPosition.x, p.z - stillPosition.z);
            if (moved.magnitude > 0.12f || Mathf.Abs(Mathf.DeltaAngle(yaw, stillYaw)) > 12f)
            {
                stillPosition = p;
                stillYaw = yaw;
                stillTime = 0f;
            }
            else
            {
                stillTime += Time.deltaTime;
            }

            bool ready = stateTime >= MinCalibrationSeconds;
            bool heldStill = holdStillSeconds > 0f && stillTime >= holdStillSeconds;
            if (ready && (heldStill || AcroInput.ConfirmPressed()))
            {
                Begin();
                return;
            }

            int countdown = -1;
            if (holdStillSeconds > 0f && ready)
            {
                float remaining = holdStillSeconds - stillTime;
                if (remaining <= 3f) countdown = Mathf.Max(1, Mathf.CeilToInt(remaining));
            }
            if (countdown != shownCountdown)
            {
                shownCountdown = countdown;
                message.SetText(CalibrationText(countdown));
            }
        }

        string CalibrationText(int countdown)
        {
            string text =
                "<size=130%><b>ACROPHOBIA</b></size>\n" +
                "<size=80%>fear of heights</size>\n\n" +
                "Stand at one end of your play space.\n" +
                "Turn until the glowing path (" + requiredWalkMetres.ToString("0.0") + " m)\nfits inside it.\n\n";
            if (countdown > 0) text += "<b>Starting in " + countdown + "...</b>";
            else if (holdStillSeconds > 0f) text += "Then hold still, or press A / trigger.";
            else text += "Then press A / trigger.";
            return text;
        }

        IEnumerator RideRoutine()
        {
            SetState(LevelState.Riding);
            message.Hide();
            guide.Show(false);
            ambience.SetTargets(0.12f, 1f, 0.05f);

            fader.FadeTo(0f, 1.6f);
            yield return hoist.Ride();

            SetState(LevelState.Walking);
            unsupportedTime = 0f;
            ambience.gustsEnabled = true;
            hoist.OpenGate(2.4f, true);
            onLevelStarted.Invoke();
        }

        void UpdateWalking()
        {
            Vector3 head = rig.head.position;

            if (goalZone != null && goalZone.Contains(head))
            {
                StartCoroutine(WinRoutine());
                return;
            }

            bool supported = false;
            for (int i = 0; i < walkZones.Length; i++)
            {
                if (walkZones[i] != null && walkZones[i].Contains(head))
                {
                    supported = true;
                    break;
                }
            }

            if (!supported)
            {
                unsupportedTime += Time.deltaTime;
                if (unsupportedTime >= fallGraceSeconds)
                {
                    StartCoroutine(FallRoutine());
                    return;
                }
            }
            else
            {
                unsupportedTime = 0f;
            }

            // Where along the plank is the player?
            Vector3 a = plankStart.position;
            Vector3 b = plankEnd.position;
            Vector3 along = b - a;
            float raw = Vector3.Dot(head - a, along) / along.sqrMagnitude;
            Progress01 = Mathf.Clamp01(raw);
            bool onPlank = raw > 0f && raw < 1f;
            float middle = Mathf.Sin(Progress01 * Mathf.PI);              // 0 at the ends, 1 mid-plank
            float lookDown = Mathf.Clamp01(Vector3.Dot(rig.head.forward, Vector3.down));

            float gate = hoist.GateOpen01;
            float exposure, muffle, tension;
            if (raw <= 0f)
            {
                // Still inside the hoist: the open gate lets some of the wind in.
                exposure = Mathf.Lerp(0.12f, 0.45f, gate);
                muffle = 1f - gate * 0.85f;
                tension = 0.2f * gate + 0.25f * lookDown * gate;
            }
            else if (raw < 1f)
            {
                exposure = Mathf.Lerp(0.75f, 1f, middle);
                muffle = 0f;
                tension = 0.45f + 0.4f * middle + 0.3f * lookDown;
            }
            else
            {
                // Solid ground on the far side.
                exposure = 0.6f;
                muffle = 0f;
                tension = 0.3f;
            }
            ambience.SetTargets(exposure, muffle, tension);

            plank.Gust = ambience.Gust;
            plank.SetLoad(onPlank, Progress01, head);

            // Three scripted moments so the crossing has a rhythm: gust, birds, crack.
            if (onPlank)
            {
                if (!gustBeatDone && Progress01 > 0.22f)
                {
                    gustBeatDone = true;
                    ambience.TriggerGust(1f);
                }
                if (!birdBeatDone && Progress01 > 0.45f && birds != null)
                {
                    birdBeatDone = true;
                    Vector3 mid = birds.transform.InverseTransformPoint(Vector3.Lerp(a, b, 0.5f));
                    birds.FlyBy(mid + new Vector3(-14f, -2.2f, -3f), mid + new Vector3(16f, -3.5f, 4f), 4.5f);
                }
                if (!joltBeatDone && Progress01 > 0.68f)
                {
                    joltBeatDone = true;
                    plank.Jolt(head);
                    if (debris != null) debris.Drop();
                }
            }
        }

        IEnumerator FallRoutine()
        {
            SetState(LevelState.Fallen);
            FallCount++;
            ambience.gustsEnabled = false;
            ambience.SetTargets(1f, 0f, 1f);
            ambience.PlayFall();
            AcroHaptics.Pulse(0.8f, 0.35f);
            onFell.Invoke();

            // A very short drop while the view goes black. No long fall: that is what makes people sick.
            if (gustPush != null) gustPush.Release(); // the wind lets go first, so the play space ends up where it was
            rootBeforeDrop = rig.root.position;
            dropping = true;
            fader.FadeTo(1f, fallDropSeconds * 0.85f, Color.black);
            float t = 0f;
            while (t < fallDropSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / fallDropSeconds);
                rig.root.position = rootBeforeDrop + Vector3.down * (fallDropDistance * k * k);
                yield return null;
            }
            fader.SetImmediate(1f, Color.black);
            RestoreAfterDrop();

            // In the dark: close the gate again and show the way back to the start.
            hoist.SetGate(0f);
            plank.SetLoad(false, 0f, rig.head.position);
            ambience.SetTargets(0.08f, 1f, 0.35f);
            yield return new WaitForSeconds(0.6f);

            guide.SnapTo(startPoint);
            guide.Show(true);
            if (returnMarker != null) returnMarker.SetActive(true);
            message.Show("<size=130%><b>You fell.</b></size>\n\nWalk back to the glowing ring\nto try again.");

            while (FlatDistance(rig.head.position, startPoint.position) > returnRadius) yield return null;

            message.Hide();
            guide.Show(false);
            if (returnMarker != null) returnMarker.SetActive(false);
            yield return fader.FadeTo(0f, 1f);

            SetState(LevelState.Walking);
            unsupportedTime = 0f;
            ambience.gustsEnabled = true;
            hoist.OpenGate(1.6f, true);
        }

        void RestoreAfterDrop()
        {
            if (!dropping) return;
            dropping = false;
            rig.root.position = rootBeforeDrop;
        }

        IEnumerator WinRoutine()
        {
            SetState(LevelState.Won);
            Progress01 = 1f;
            if (gustPush != null) gustPush.Release();
            plank.SetLoad(false, 1f, rig.head.position);
            ambience.gustsEnabled = false;
            ambience.SetTargets(0.35f, 0f, 0f);
            ambience.PlaySuccess();
            if (beacon != null) beacon.SetReached(true);
            AcroHaptics.Pulse(0.5f, 0.3f);

            if (showResultMessages)
            {
                int seconds = Mathf.RoundToInt(ElapsedSeconds);
                string falls = FallCount == 1 ? "1 fall" : FallCount + " falls";
                message.Show("<size=130%><b>YOU OUTLASTED IT</b></size>\n\n" +
                             "Time  " + (seconds / 60) + ":" + (seconds % 60).ToString("00") + "\n" + falls);
            }

            onReachedGoal.Invoke();
            Finished?.Invoke(this, LevelResult.ReachedGoal);
            yield return ReturnRoutine();
        }

        IEnumerator QuitRoutine()
        {
            SetState(LevelState.Quit);
            hoist.SkipToTop(); // stops the motor if the player quit during the ride
            ambience.gustsEnabled = false;
            ambience.SetTargets(0f, 1f, 0f);
            guide.Show(false);
            if (returnMarker != null) returnMarker.SetActive(false);
            yield return fader.FadeTo(1f, 0.6f, Color.black);

            if (showResultMessages)
                message.Show("<size=130%><b>You stepped away.</b></size>\n\nThat still took courage.");
            else
                message.Hide();

            onPlayerQuit.Invoke();
            Finished?.Invoke(this, LevelResult.Quit);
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

        void SetState(LevelState next)
        {
            State = next;
            stateTime = 0f;
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
