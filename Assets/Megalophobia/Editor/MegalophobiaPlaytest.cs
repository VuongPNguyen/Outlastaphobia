// Outlastaphobia - Megalophobia level: automated play-through in the Editor.
// Menu: Tools > Outlastaphobia > Megalophobia > Run Automated Playtest
// Command line (exits with 0 on success, 1 on failure):
//   Unity -batchmode -projectPath <project> -executeMethod Outlastaphobia.Megalophobia.EditorTools.MegalophobiaPlaytest.RunFromCommandLine
// It enters Play mode, drives the desktop rig's head from code (DesktopWalkRig.scripted) and checks that
// every path through the level behaves: standing still wins, moving gets you caught, retrying works,
// small or brief movements and head turns are ignored, tracking jumps are ignored, quitting works, and the
// "caught counts as win" rule. Timings are shortened for the test; nothing in the scene is saved.
// If a headset is connected (e.g. over Link), XR is shut down for the test so the desktop rig is used.

using System;
using System.Collections;
using System.Collections.Generic;
using Outlastaphobia.Acrophobia;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;

namespace Outlastaphobia.Megalophobia.EditorTools
{
    [InitializeOnLoad]
    public static class MegalophobiaPlaytest
    {
        const string ScenePath = "Assets/Scenes/Megalophobia.unity";
        const string RunningKey = "Megalophobia.Playtest.Running";
        const string ExitKey = "Megalophobia.Playtest.ExitWhenDone";
        const string IndexKey = "Megalophobia.Playtest.Scenario";
        const string FailuresKey = "Megalophobia.Playtest.Failures";
        const string ChecksKey = "Megalophobia.Playtest.Checks";
        const string Tag = "[Megalophobia Playtest] ";
        const float TimeScale = 3f;
        const double RealTimeLimit = 240.0; // per scenario

        // Each scenario runs in its own Play session, starting the scene the normal way. (Loading the scene
        // again from inside Play mode would not do: the desktop rig only takes over when the scene is the
        // one Play mode started in.)
        static readonly Func<IEnumerator>[] Scenarios = { DefaultRules, CaughtCountsAsWin, QuitDuringCountdown, QuitAfterCaught };

        static readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
        static bool started;
        static int failures;
        static int checks;
        static readonly List<string> loggedErrors = new List<string>();
        static double startedAt;

        // Things the scenarios observe.
        static MegalophobiaResult finishedResult;
        static int finishedCount;
        static int survivedCount, caughtCount, quitCount;

        static MegalophobiaPlaytest()
        {
            if (SessionState.GetBool(RunningKey, false)) Hook();
        }

        [MenuItem("Tools/Outlastaphobia/Megalophobia/Run Automated Playtest")]
        public static void RunMenu()
        {
            Begin(false);
        }

        public static void RunFromCommandLine()
        {
            Begin(true);
        }

        static void Begin(bool exitWhenDone)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning(Tag + "Exit Play mode first.");
                return;
            }
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetBool(ExitKey, exitWhenDone);
            SessionState.SetInt(IndexKey, 0);
            SessionState.SetInt(FailuresKey, 0);
            SessionState.SetInt(ChecksKey, 0);
            Hook();
            EditorApplication.EnterPlaymode();
        }

        static void Hook()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RunningKey, false)) return;
            if (SessionState.GetInt(IndexKey, 0) < Scenarios.Length)
            {
                EditorApplication.delayCall += EditorApplication.EnterPlaymode; // next scenario
                return;
            }

            int totalFailures = SessionState.GetInt(FailuresKey, 0);
            Debug.Log(Tag + (totalFailures == 0 ? "PASSED" : "FAILED") + ": " + SessionState.GetInt(ChecksKey, 0) +
                      " checks in " + Scenarios.Length + " scenarios, " + totalFailures + " failure(s).");
            SessionState.SetBool(RunningKey, false);
            EditorApplication.update -= Tick;
            if (SessionState.GetBool(ExitKey, false)) EditorApplication.Exit(totalFailures == 0 ? 0 : 1);
        }

        static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false) || !EditorApplication.isPlaying) return;

            if (!started)
            {
                int index = SessionState.GetInt(IndexKey, 0);
                if (index >= Scenarios.Length) return;
                started = true;
                failures = 0;
                checks = 0;
                loggedErrors.Clear();
                ignoredErrors.Clear();
                stack.Clear();
                startedAt = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                MegalophobiaLevel.Finished += OnFinished;
                Time.timeScale = TimeScale;
                stack.Push(Scenarios[index]());
            }

            if (EditorApplication.timeSinceStartup - startedAt > RealTimeLimit)
            {
                Fail("the scenario took longer than " + RealTimeLimit + " s (real time) and was stopped");
                End();
                return;
            }

            try
            {
                Step();
            }
            catch (Exception e)
            {
                Fail("exception in the playtest itself: " + e);
                End();
            }
        }

        /// <summary>Runs the coroutine stack until it yields null (wait a frame) or finishes.</summary>
        static void Step()
        {
            while (stack.Count > 0)
            {
                IEnumerator top = stack.Peek();
                if (!top.MoveNext())
                {
                    stack.Pop();
                    continue;
                }
                if (top.Current is IEnumerator nested)
                {
                    stack.Push(nested);
                    continue;
                }
                return; // yielded null: next editor tick
            }
            End();
        }

        static void End()
        {
            stack.Clear();
            XRHeadsetHandover.Suppress = false;
            Application.logMessageReceived -= OnLog;
            MegalophobiaLevel.Finished -= OnFinished;
            Time.timeScale = 1f;

            if (ignoredErrors.Count > 0)
                Debug.Log(Tag + "Editor-tooling errors seen during play, not counted (" + ignoredErrors.Count + "):\n  " + string.Join("\n  ", ignoredErrors));
            if (loggedErrors.Count > 0)
            {
                Debug.Log(Tag + "Errors logged during play (" + loggedErrors.Count + "):\n  " + string.Join("\n  ", loggedErrors));
                failures++;
            }
            Debug.Log(Tag + "Scenario done: " + checks + " checks, " + failures + " failure(s).");
            SessionState.SetInt(FailuresKey, SessionState.GetInt(FailuresKey, 0) + failures);
            SessionState.SetInt(ChecksKey, SessionState.GetInt(ChecksKey, 0) + checks);
            SessionState.SetInt(IndexKey, SessionState.GetInt(IndexKey, 0) + 1);
            started = false;
            EditorApplication.ExitPlaymode();
        }

        static readonly List<string> ignoredErrors = new List<string>();

        // Errors raised by Editor tooling rather than by anything in the scene. They are reported, not failed.
        static readonly string[] EditorNoise =
        {
            "BuildProfileUtilityOpenXR", // OpenXR's build-profile hook toggling features after a reload while XR runs
            "UnityEditor.Search.",       // Unity Search indexing on Editor start-up
            "OpenXRFeature.enabled cannot be changed while OpenXR is running", // same hook, logged without its stack
        };

        static void OnLog(string text, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (text.StartsWith(Tag)) return;
            foreach (string noise in EditorNoise)
            {
                if ((stackTrace != null && stackTrace.Contains(noise)) || text.Contains(noise))
                {
                    ignoredErrors.Add(type + ": " + text);
                    return;
                }
            }
            loggedErrors.Add(type + ": " + text + "\n" + stackTrace);
        }

        static void OnFinished(MegalophobiaLevel level, MegalophobiaResult result)
        {
            finishedCount++;
            finishedResult = result;
        }

        // ------------------------------------------------------------------ checks

        static void Check(bool condition, string what)
        {
            checks++;
            if (condition) Debug.Log(Tag + "ok   " + what);
            else Fail(what);
        }

        static void Fail(string what)
        {
            failures++;
            Debug.LogWarning(Tag + "FAIL " + what);
        }

        // ------------------------------------------------------------------ helpers (all in game time)

        static IEnumerator Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }

        static IEnumerator WaitFor(Func<bool> condition, float timeout, string what)
        {
            float until = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > until)
                {
                    Fail("timed out waiting for " + what);
                    yield break;
                }
                yield return null;
            }
        }

        /// <summary>Moves the head (in the rig's space) at 'speed' m/s for 'seconds'.</summary>
        static IEnumerator WalkHead(DesktopWalkRig walk, Vector3 direction, float speed, float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                walk.headLocalPosition += direction.normalized * (speed * Time.deltaTime);
                yield return null;
            }
        }

        /// <summary>A person "standing still": a centimetre of slow sway.</summary>
        static IEnumerator Sway(DesktopWalkRig walk, float seconds)
        {
            Vector3 origin = walk.headLocalPosition;
            float t0 = Time.time;
            while (Time.time - t0 < seconds)
            {
                float t = Time.time - t0;
                walk.headLocalPosition = origin + new Vector3(Mathf.Sin(t * 2.1f) * 0.01f, 0f, Mathf.Sin(t * 1.3f) * 0.008f);
                yield return null;
            }
            walk.headLocalPosition = origin;
        }

        class Rig
        {
            public MegalophobiaLevel level;
            public DesktopWalkRig walk;
            public Sentinel sentinel;
            public MotionDetector detector;
        }

        static Rig rig;

        /// <summary>Loads the scene fresh, shortens the timings and waits for the countdown to start.</summary>
        static IEnumerator Setup(bool caughtCountsAsWin)
        {
            yield return null;
            rig = new Rig
            {
                level = UnityEngine.Object.FindAnyObjectByType<MegalophobiaLevel>(),
                walk = UnityEngine.Object.FindAnyObjectByType<DesktopWalkRig>(),
                sentinel = UnityEngine.Object.FindAnyObjectByType<Sentinel>(),
                detector = UnityEngine.Object.FindAnyObjectByType<MotionDetector>(),
            };
            Check(rig.level != null && rig.walk != null && rig.sentinel != null && rig.detector != null, "scene has the level, desktop rig, Sentinel and detector");
            if (rig.level == null || rig.walk == null || rig.sentinel == null || rig.detector == null) yield break;
            // A headset or the Meta XR Simulator may be running; the test drives the head from the desktop rig.
            XRHeadsetHandover.Suppress = true;
            if (!rig.walk.enabled)
            {
                rig.walk.enabled = true;
                var cameraRig = rig.walk.GetComponentInChildren<OVRCameraRig>(true);
                if (cameraRig != null) cameraRig.enabled = false;
            }
            Check(rig.walk.isActiveAndEnabled, "the desktop rig drives the head");
            Check(rig.level.ambience != null && rig.level.vignette != null && rig.level.bird != null, "atmosphere is wired (ambience, vignette, bird)");

            // A headset connected over Link starts XR in Play mode. The desktop rig has already taken the
            // head, but stop XR anyway so nothing from the headset reaches the test.
            XRManagerSettings xr = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            if (xr != null && xr.activeLoader != null)
            {
                Debug.Log(Tag + "An XR device is running; stopping XR for the test.");
                xr.StopSubsystems();
                xr.DeinitializeLoader();
            }

            rig.walk.scripted = true;
            rig.level.introSeconds = 0.6f;
            rig.level.introMinSeconds = 0.3f;
            rig.level.endureSeconds = 8f;
            rig.level.motionGraceSeconds = 1f;
            rig.level.caughtHoldSeconds = 0.4f;
            rig.level.returnSceneName = "";
            rig.level.caughtCountsAsWin = caughtCountsAsWin;
            rig.sentinel.approachSeconds = 5f;
            rig.sentinel.grabSeconds = 2f;

            finishedCount = 0;
            finishedResult = MegalophobiaResult.None;
            survivedCount = caughtCount = quitCount = 0;
            rig.level.onSurvived.AddListener(() => survivedCount++);
            rig.level.onCaught.AddListener(() => caughtCount++);
            rig.level.onPlayerQuit.AddListener(() => quitCount++);

            yield return WaitFor(() => rig.level.State == MegalophobiaState.Endure, 10f, "the countdown to start");
        }

        static IEnumerator PastGrace()
        {
            yield return WaitFor(() => !rig.detector.InGrace, 5f, "the grace time to end");
        }

        // ------------------------------------------------------------------ scenarios

        static IEnumerator DefaultRules()
        {
            Debug.Log(Tag + "--- Scenario: default rules (move -> caught -> retry -> still -> win)");
            yield return Setup(false);
            if (rig.level == null) yield break;

            Check(rig.level.State == MegalophobiaState.Endure && rig.level.AttemptCount == 1, "countdown started (attempt 1)");
            Check(rig.detector.Armed && rig.detector.InGrace, "detector armed, in its grace time");
            float playerHeight = rig.level.PlayerHeight;
            Check(playerHeight > 1.5f && playerHeight < 2.0f, "player height measured from the head (" + playerHeight.ToString("0.00") + " m)");
            Check(Mathf.Abs(rig.sentinel.CurrentHeight - playerHeight * rig.sentinel.patrolHeightMultiplier) < 0.05f,
                "Sentinel is " + rig.sentinel.patrolHeightMultiplier + "x the player while patrolling");

            // Moving during the grace time is ignored.
            yield return WalkHead(rig.walk, Vector3.right, 0.6f, 0.4f);
            Check(rig.level.State == MegalophobiaState.Endure, "moving during the grace time is ignored");
            yield return PastGrace();

            Transform root = rig.level.PlayerRigRoot;
            Vector3 rootPosition = root.position;
            Quaternion rootRotation = root.rotation;

            // Standing still (a centimetre of sway) never counts.
            yield return Sway(rig.walk, 2f);
            Check(rig.level.State == MegalophobiaState.Endure, "natural sway while standing still is ignored");

            // Turning the head does not count by default.
            float yaw0 = rig.walk.yaw;
            float until = Time.time + 1f;
            while (Time.time < until)
            {
                rig.walk.yaw += 180f * Time.deltaTime;
                yield return null;
            }
            rig.walk.yaw = yaw0;
            Check(rig.level.State == MegalophobiaState.Endure, "turning the head (180 deg/s) is ignored by default");

            // A hand below its threshold, and a hand above it for less than the sustain time, are ignored.
            rig.detector.InjectMotion(MotionSource.RightHand, rig.detector.handSpeedThreshold * 0.8f, 1f);
            yield return Wait(1.2f);
            Check(rig.level.State == MegalophobiaState.Endure, "hand moving below its threshold is ignored");
            rig.detector.InjectMotion(MotionSource.LeftHand, 2f, rig.detector.sustainSeconds * 0.4f);
            yield return Wait(0.5f);
            Check(rig.level.State == MegalophobiaState.Endure, "a very short hand jerk (under the sustain time) is ignored");

            // A tracking jump (the head teleports 2 m in one frame) is ignored.
            rig.walk.headLocalPosition += new Vector3(2f, 0f, 0f);
            yield return Wait(0.6f);
            Check(rig.level.State == MegalophobiaState.Endure, "a tracking jump (2 m in one frame) is ignored");

            // A real step: the head moves at 0.6 m/s.
            yield return WalkHead(rig.walk, Vector3.forward, 0.6f, 0.6f);
            Check(rig.level.State == MegalophobiaState.Alert, "walking (0.6 m/s head) alerts the Sentinel");
            Check(rig.level.LastAlertSource == MotionSource.Head && rig.level.AlertCount == 1, "alert came from the head, alert count 1");
            if (rig.level.bird != null) Check(rig.level.bird.HasFlown, "the bird shrieked and flew off at the alert");

            // Count the giant's steps during the approach, and how strong they were.
            int steps = 0;
            float strongest = 0f;
            Action<Vector3, float> onStep = (p, strength) => { steps++; strongest = Mathf.Max(strongest, strength); };
            rig.sentinel.Footstep += onStep;
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Approach, 6f, "the approach");
            float lastHeight = rig.sentinel.CurrentHeight;
            bool grewSteadily = true;
            float darkestEdges = 0f;
            while (rig.level.State == MegalophobiaState.Approach)
            {
                float h = rig.sentinel.CurrentHeight;
                if (h < lastHeight - 0.001f) grewSteadily = false;
                lastHeight = h;
                if (rig.level.vignette != null) darkestEdges = Mathf.Max(darkestEdges, rig.level.vignette.Intensity);
                yield return null;
            }
            rig.sentinel.Footstep -= onStep;
            Check(grewSteadily, "the Sentinel only grows during the approach");
            Check(steps >= 3 && strongest > 0.6f, "heavy steps during the approach (" + steps + " steps, strongest " + strongest.ToString("0.00") + ")");
            if (rig.level.vignette != null)
                Check(darkestEdges > 0.3f, "the edges of the view darken as it comes (" + darkestEdges.ToString("0.00") + ")");
            float ratio = rig.sentinel.CurrentHeight / playerHeight;
            Check(Mathf.Abs(ratio - rig.sentinel.finalHeightMultiplier) < 0.05f, "on arrival the Sentinel is " + ratio.ToString("0.00") + "x the player's height");

            yield return WaitFor(() => rig.level.State == MegalophobiaState.Lost, 10f, "being caught");
            Check(rig.level.Result == MegalophobiaResult.Lose && caughtCount == 1, "caught: Result is Lose and onCaught fired");
            Check(finishedCount == 0, "Finished is not raised while the player can still try again");
            Check(rig.level.fader.Alpha > 0.99f, "the screen is black after the grab");
            Check(Vector3.Distance(root.position, rootPosition) < 0.0001f && Quaternion.Angle(root.rotation, rootRotation) < 0.01f,
                "the player rig never moved or turned during the alert, approach and grab");

            // Try again.
            yield return Wait(1.2f);
            rig.level.Retry();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Endure, 5f, "the second attempt");
            Check(rig.level.AttemptCount == 2 && rig.sentinel.State == SentinelState.Patrolling, "retry: attempt 2, Sentinel back on patrol");
            if (rig.level.bird != null) Check(!rig.level.bird.HasFlown, "retry: the bird is back on its bollard");
            Check(Mathf.Abs(rig.sentinel.HeightMultiplier - rig.sentinel.patrolHeightMultiplier) < 0.001f, "retry: Sentinel back to patrol size");
            Check(Mathf.Abs(rig.level.RemainingSeconds - rig.level.endureSeconds) < 0.5f, "retry: the countdown starts again from the top");
            yield return PastGrace();

            // A hand movement alerts it too.
            rig.detector.InjectMotion(MotionSource.RightHand, 1.2f, 0.5f);
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Alert, 1f, "a hand movement to alert the Sentinel");
            Check(rig.level.LastAlertSource == MotionSource.RightHand && rig.level.AlertCount == 2, "alert came from the right hand, alert count 2");
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Lost, 20f, "being caught again");
            yield return Wait(1.2f);
            rig.level.Retry();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Endure, 5f, "the third attempt");

            // Stand still to the end.
            yield return Sway(rig.walk, rig.level.endureSeconds + 0.5f);
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Won, 3f, "winning by standing still");
            Check(rig.level.Result == MegalophobiaResult.Win && survivedCount == 1, "survived: Result is Win and onSurvived fired");
            Check(finishedCount == 1 && finishedResult == MegalophobiaResult.Win, "Finished raised once with Win");
            Check(rig.level.AlertCount == 2 && rig.level.ElapsedSeconds > rig.level.endureSeconds, "stats: alert count 2, elapsed " + rig.level.ElapsedSeconds.ToString("0.0") + " s");
        }

        static IEnumerator CaughtCountsAsWin()
        {
            Debug.Log(Tag + "--- Scenario: caught counts as win");
            yield return Setup(true);
            if (rig.level == null) yield break;
            yield return PastGrace();
            yield return WalkHead(rig.walk, Vector3.left, 0.7f, 0.6f);
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Won, 20f, "the grab to end the level");
            Check(rig.level.Result == MegalophobiaResult.Win && caughtCount == 1 && survivedCount == 0, "caught with the option on: Result is Win, onCaught fired, onSurvived did not");
            Check(finishedCount == 1 && finishedResult == MegalophobiaResult.Win, "Finished raised once with Win");
        }

        static IEnumerator QuitDuringCountdown()
        {
            Debug.Log(Tag + "--- Scenario: quit during the countdown");
            yield return Setup(false);
            if (rig.level == null) yield break;
            yield return Wait(1.5f);
            rig.level.Quit();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Quit, 2f, "quitting");
            yield return Wait(1f);
            Check(rig.level.Result == MegalophobiaResult.Quit && quitCount == 1, "quit: Result is Quit and onPlayerQuit fired");
            Check(finishedCount == 1 && finishedResult == MegalophobiaResult.Quit, "Finished raised once with Quit");
        }

        static IEnumerator QuitAfterCaught()
        {
            Debug.Log(Tag + "--- Scenario: leave after being caught");
            yield return Setup(false);
            if (rig.level == null) yield break;
            yield return PastGrace();
            yield return WalkHead(rig.walk, Vector3.back, 0.7f, 0.6f);
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Lost, 20f, "being caught");
            rig.level.Quit();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Quit, 2f, "leaving");
            yield return Wait(1f);
            Check(rig.level.Result == MegalophobiaResult.Lose && finishedCount == 1 && finishedResult == MegalophobiaResult.Lose,
                "leaving after being caught: Finished raised once with Lose");
        }
    }
}
