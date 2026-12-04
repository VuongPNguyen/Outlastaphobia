// Outlastaphobia - Megalophobia level: automated play-through in the Editor.
// Menu: Tools > Outlastaphobia > Megalophobia > Run Automated Playtest
// Command line (exits with 0 on success, 1 on failure):
//   Unity -batchmode -projectPath <project> -executeMethod Outlastaphobia.Megalophobia.EditorTools.MegalophobiaPlaytest.RunFromCommandLine
// It enters Play mode, drives the desktop rig's head from code (DesktopWalkRig.scripted) and checks that
// every path through the level behaves: walking about far from the pigeon is fine, creeping up on it is
// fine, moving quickly near it (head or hand) or coming right up to it gets you caught, retrying puts you
// back at the start with the pigeon on a new perch, outlasting the countdown wins, quitting works, the
// "caught counts as win" rule, the original "any movement" rule, and the Sentinel's stares and hand gestures. Timings are shortened for the test; nothing in the scene is saved.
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
        static readonly Func<IEnumerator>[] Scenarios = { DefaultRules, SentinelBehaviour, CaughtCountsAsWin, AnyMovementRule, QuitDuringCountdown, QuitAfterCaught };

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
        static IEnumerator Setup(bool caughtCountsAsWin, bool anyMovementAlerts = false, float endureSeconds = 8f)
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
            Check(rig.level.ambience != null && rig.level.vignette != null && rig.level.birds != null && rig.level.birds.Length >= 4 && rig.level.subtitle != null && rig.level.message != null,
                "atmosphere is wired (ambience, vignette, " + (rig.level.birds != null ? rig.level.birds.Length : 0) + " pigeons, subtitles)");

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
            rig.level.endureSeconds = endureSeconds;
            rig.level.anyMovementAlerts = anyMovementAlerts;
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
            yield return Wait(rig.level.motionGraceSeconds + 0.3f);
        }

        static Transform Head => rig.level.PlayerHead;

        static Vector3 Flat(Vector3 v)
        {
            return new Vector3(v.x, 0f, v.z);
        }

        /// <summary>The pigeon the scenarios walk up to (the others are spread out, at least a few metres away).</summary>
        static StartleBird Bird => rig.level.birds[0];

        static float BirdDistance => Flat(Bird.transform.position - Head.position).magnitude;

        /// <summary>Puts the head at a world position at once (a tracking jump: the level must ignore it).</summary>
        static void JumpTo(Vector3 world)
        {
            Vector3 local = Head.parent.InverseTransformPoint(world);
            rig.walk.headLocalPosition = new Vector3(local.x, 0f, local.z);
        }

        /// <summary>Jumps the head to 'distance' metres from the pigeon, on the start's side, and lets it settle.</summary>
        static IEnumerator JumpNearBird(float distance)
        {
            Vector3 bird = Bird.transform.position;
            Vector3 away = Flat(rig.level.startPoint.position - bird);
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            JumpTo(bird + away.normalized * distance);
            yield return Wait(0.5f);
        }

        /// <summary>Walks the head through the world, in a direction worked out every frame.</summary>
        static IEnumerator WalkWorld(Func<Vector3> direction, float speed, float seconds, Func<bool> stopWhen = null)
        {
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                if (stopWhen != null && stopWhen()) yield break;
                Vector3 d = Flat(direction());
                if (d.sqrMagnitude > 1e-6f)
                    rig.walk.headLocalPosition += Head.parent.InverseTransformDirection(d.normalized) * (speed * Time.deltaTime);
                yield return null;
            }
        }

        static Vector3 TowardBird()
        {
            return Bird.transform.position - Head.position;
        }

        // ------------------------------------------------------------------ scenarios

        static IEnumerator DefaultRules()
        {
            Debug.Log(Tag + "--- Scenario: default rules (walk about, creep, startle the pigeon -> caught -> retry -> outlast -> win)");
            yield return Setup(false, false, 25f); // long enough for all the walking about
            if (rig.level == null) yield break;

            Check(rig.level.State == MegalophobiaState.Endure && rig.level.AttemptCount == 1, "countdown started (attempt 1)");
            Check(!rig.detector.Armed, "the any-movement detector is off under the default rule");
            float playerHeight = rig.level.PlayerHeight;
            Check(playerHeight > 1.5f && playerHeight < 2.0f, "player height measured from the head (" + playerHeight.ToString("0.00") + " m)");
            Check(Mathf.Abs(rig.sentinel.CurrentHeight - playerHeight * rig.sentinel.patrolHeightMultiplier) < 0.05f,
                "Sentinel is " + rig.sentinel.patrolHeightMultiplier + "x the player while patrolling");
            StartleBird bird = Bird;
            float closest = float.MaxValue;
            var perchesUsed = new System.Collections.Generic.HashSet<int>();
            foreach (StartleBird b in rig.level.birds)
            {
                closest = Mathf.Min(closest, Flat(b.transform.position - rig.level.startPoint.position).magnitude);
                perchesUsed.Add(b.PerchIndex);
            }
            Check(bird.PerchIndex >= 0 && closest >= bird.minDistance - 0.01f && perchesUsed.Count == rig.level.birds.Length,
                rig.level.birds.Length + " pigeons on different perches, the nearest " + closest.ToString("0.0") + " m from the start");
            Check(rig.sentinel.watchTarget == Head, "the Sentinel knows where the player's head is (to stare at it)");
            float giantDistance = Flat(rig.sentinel.HeadPosition - Head.position).magnitude;
            Check(giantDistance > 40f && giantDistance < 230f, "the Sentinel prowls close round the player (" + giantDistance.ToString("0") + " m away)");
            yield return PastGrace();
            Check(rig.level.subtitle.Visible && rig.level.subtitle.Text.Length > 0, "the rules come up as a subtitle (\"" + rig.level.subtitle.Text.Split('\n')[0] + "\")");

            Transform root = rig.level.PlayerRigRoot;

            // Standing, swaying, looking round: nothing happens.
            yield return Sway(rig.walk, 1.5f);
            float yaw0 = rig.walk.yaw;
            float until = Time.time + 1f;
            while (Time.time < until)
            {
                rig.walk.yaw += 180f * Time.deltaTime;
                yield return null;
            }
            rig.walk.yaw = yaw0;
            Check(rig.level.State == MegalophobiaState.Endure, "swaying and turning the head are ignored");

            // Walking briskly and waving a hand, far from the pigeon: nothing happens.
            yield return WalkWorld(() => -TowardBird(), 1.1f, 2f);
            rig.detector.InjectMotion(MotionSource.RightHand, 2f, 1f);
            yield return Wait(1.2f);
            Check(rig.level.State == MegalophobiaState.Endure && rig.level.BirdNervous01 < 0.01f,
                "walking (1.1 m/s) and waving a hand far from the pigeon (" + BirdDistance.ToString("0.0") + " m) are ignored");

            // A tracking jump to 3.5 m from it is ignored; standing that close makes it a little nervous.
            yield return JumpNearBird(3.5f);
            Check(rig.level.State == MegalophobiaState.Endure, "a tracking jump to 3.5 m from the pigeon is ignored");
            Check(rig.level.BirdNervous01 > 0.05f && bird.Nervous01 > 0.05f, "standing 3.5 m from the pigeon makes it nervous (" + rig.level.BirdNervous01.ToString("0.00") + ")");

            // Creeping up on it slowly (0.3 m/s) to 1.7 m is fine.
            yield return WalkWorld(TowardBird, 0.3f, 6f, () => BirdDistance <= 1.7f);
            Check(rig.level.State == MegalophobiaState.Endure, "creeping up to " + BirdDistance.ToString("0.0") + " m at 0.3 m/s does not startle it (state " + rig.level.State + ", source " + rig.level.LastAlertSource + ", head speed " + rig.level.HeadWorldSpeed.ToString("0.00") + ")");
            Check(rig.level.BirdNervous01 > 0.3f, "...but it is very nervous (" + rig.level.BirdNervous01.ToString("0.00") + ")");

            // A quick step beside it startles it.
            Vector3 rootPosition = root.position;
            Quaternion rootRotation = root.rotation;
            yield return WalkWorld(() => Vector3.Cross(Vector3.up, TowardBird()), 1.0f, 0.8f, () => rig.level.State != MegalophobiaState.Endure);
            Check(rig.level.State == MegalophobiaState.Alert, "a quick step (1 m/s) near the pigeon alerts the Sentinel");
            Check(rig.level.LastAlertSource == MotionSource.Head && rig.level.AlertCount == 1, "alert came from the head, alert count 1");
            Check(rig.level.StartledBird != null && rig.level.StartledBird.HasFlown, "the pigeon shrieked and flew off");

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
            Check(rig.sentinel.jaw == null || rig.sentinel.jaw.localEulerAngles.x > 8f, "its jaw has dropped open (" + (rig.sentinel.jaw != null ? rig.sentinel.jaw.localEulerAngles.x.ToString("0.0") : "-") + " deg)");

            yield return WaitFor(() => rig.level.State == MegalophobiaState.Lost, 10f, "being caught");
            Check(rig.level.Result == MegalophobiaResult.Lose && caughtCount == 1, "caught: Result is Lose and onCaught fired");
            Check(finishedCount == 0, "Finished is not raised while the player can still try again");
            Check(rig.level.fader.Alpha > 0.99f, "the screen is black after the grab");
            Check(Vector3.Distance(root.position, rootPosition) < 0.0001f && Quaternion.Angle(root.rotation, rootRotation) < 0.01f,
                "the player rig never moved or turned during the alert, approach and grab");

            // Try again: back at the start, the pigeon on a different perch.
            int firstPerch = bird.PerchIndex;
            yield return Wait(1.2f);
            rig.level.Retry();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Endure, 5f, "the second attempt");
            Check(rig.level.AttemptCount == 2 && rig.sentinel.State == SentinelState.Patrolling, "retry: attempt 2, Sentinel back on patrol");
            Check(!bird.HasFlown && bird.PerchIndex != firstPerch, "retry: the pigeon is back, on a different perch (" + firstPerch + " -> " + bird.PerchIndex + ")");
            float offStart = Flat(Head.position - rig.level.startPoint.position).magnitude;
            Check(offStart < 0.05f, "retry: the player is back at the start point (" + offStart.ToString("0.00") + " m off)");
            Check(Mathf.Abs(rig.sentinel.HeightMultiplier - rig.sentinel.patrolHeightMultiplier) < 0.001f, "retry: Sentinel back to patrol size");
            Check(Mathf.Abs(rig.level.RemainingSeconds - rig.level.endureSeconds) < 0.5f, "retry: the countdown starts again from the top");
            yield return PastGrace();

            // A quick hand movement near the pigeon startles it too.
            yield return JumpNearBird(3f);
            Check(rig.level.State == MegalophobiaState.Endure, "standing 3 m from the pigeon is fine");
            rig.detector.InjectMotion(MotionSource.RightHand, 1.6f, 0.6f);
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Alert, 1.5f, "a hand movement near the pigeon to alert the Sentinel");
            Check(rig.level.LastAlertSource == MotionSource.RightHand && rig.level.AlertCount == 2, "alert came from the right hand, alert count 2");
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Lost, 20f, "being caught again");
            yield return Wait(1.2f);
            rig.level.Retry();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Endure, 5f, "the third attempt");

            // Outlast it.
            yield return Sway(rig.walk, rig.level.endureSeconds + 0.5f);
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Won, 3f, "winning by outlasting it");
            Check(rig.level.Result == MegalophobiaResult.Win && survivedCount == 1, "survived: Result is Win and onSurvived fired");
            yield return Wait(0.5f);
            Check(rig.level.message.Visible && rig.level.message.Text.Contains("TIME'S UP") && !rig.level.subtitle.Visible,
                "time's up: big text in the middle of the view, no subtitle");
            Check(finishedCount == 1 && finishedResult == MegalophobiaResult.Win, "Finished raised once with Win");
            Check(rig.level.AlertCount == 2 && rig.level.ElapsedSeconds > rig.level.endureSeconds, "stats: alert count 2, elapsed " + rig.level.ElapsedSeconds.ToString("0.0") + " s");
        }

        static IEnumerator SentinelBehaviour()
        {
            Debug.Log(Tag + "--- Scenario: the Sentinel stares, its eyes follow, its hands drum, brush and probe");
            yield return Setup(false, false, 60f);
            if (rig.level == null) yield break;
            Sentinel sentinel = rig.sentinel;

            // A stare: the head turns to the player and tilts, the lips part, the eyes lock on.
            int stares = sentinel.StareCount;
            sentinel.BeginStare(4f);
            Check(sentinel.IsStaring && sentinel.StareCount == stares + 1, "it starts staring");
            yield return Wait(3f);
            Vector3 toPlayer = Head.position - sentinel.head.position;
            float headOff = Vector3.Angle(sentinel.head.forward, toPlayer);
            Check(headOff < 30f, "while staring its face is turned to the player (" + headOff.ToString("0") + " deg off)");
            float tilt = Mathf.Abs(Mathf.DeltaAngle(0f, sentinel.head.localEulerAngles.z));
            Check(tilt > 8f, "...with its head tilted (" + tilt.ToString("0") + " deg)");
            Check(sentinel.jaw == null || sentinel.jaw.localEulerAngles.x > 3f, "...and its lips parted (" + (sentinel.jaw != null ? sentinel.jaw.localEulerAngles.x.ToString("0.0") : "-") + " deg)");
            bool eyesOk = sentinel.EyesOnPlayer;
            if (sentinel.eyeballs != null)
                foreach (Transform eye in sentinel.eyeballs)
                    if (eye != null && Vector3.Angle(eye.forward, Head.position - eye.position) > 8f) eyesOk = false;
            Check(eyesOk, "...and both eyes are on the player");
            yield return WaitFor(() => !sentinel.IsStaring, 4f, "the stare to end");
            yield return Wait(0.4f);
            Check(sentinel.EyesOnPlayer, "its eyes keep following the player for a moment after the stare");

            // Hand gestures. Each must finish and the hand must step back down onto a roof.
            int taps = 0;
            Action<Vector3, float> onStep = (p, strength) => { if (strength < 0.1f) taps++; };
            sentinel.Footstep += onStep;
            foreach (HandGesture gesture in new[] { HandGesture.Drum, HandGesture.Brush, HandGesture.Probe })
            {
                bool rightHand = gesture != HandGesture.Brush;
                int before = sentinel.GestureCount;
                yield return WaitFor(() => sentinel.StartGesture(rightHand, gesture), 6f, "a free hand for the " + gesture + " gesture");
                Check(sentinel.GestureCount == before + 1, gesture + ": started");
                yield return Wait(5.5f);
            }
            sentinel.Footstep -= onStep;
            Check(taps >= 12, "drumming, brushing and probing make small thuds (" + taps + ")");
            Check(rig.level.State == MegalophobiaState.Endure, "none of this gives the player away");

            rig.level.Quit();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Quit, 2f, "quitting");
            yield return Wait(0.8f);
        }

        static IEnumerator CaughtCountsAsWin()
        {
            Debug.Log(Tag + "--- Scenario: caught counts as win (coming right up to the pigeon)");
            yield return Setup(true);
            if (rig.level == null) yield break;
            yield return PastGrace();
            yield return JumpNearBird(2.2f);
            yield return WalkWorld(TowardBird, 0.3f, 6f, () => rig.level.State != MegalophobiaState.Endure);
            Check(rig.level.LastAlertSource == MotionSource.NearBird, "creeping right up to the pigeon startles it (it fled at " + BirdDistance.ToString("0.0") + " m)");
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Won, 20f, "the grab to end the level");
            Check(rig.level.Result == MegalophobiaResult.Win && caughtCount == 1 && survivedCount == 0, "caught with the option on: Result is Win, onCaught fired, onSurvived did not");
            Check(finishedCount == 1 && finishedResult == MegalophobiaResult.Win, "Finished raised once with Win");
        }

        static IEnumerator AnyMovementRule()
        {
            Debug.Log(Tag + "--- Scenario: the original rule (any movement alerts)");
            yield return Setup(false, true);
            if (rig.level == null) yield break;
            Check(rig.detector.Armed && rig.detector.InGrace, "detector armed, in its grace time");
            yield return WalkHead(rig.walk, Vector3.right, 0.6f, 0.4f);
            Check(rig.level.State == MegalophobiaState.Endure, "moving during the grace time is ignored");
            yield return WaitFor(() => !rig.detector.InGrace, 5f, "the grace time to end");
            yield return Sway(rig.walk, 1.5f);
            Check(rig.level.State == MegalophobiaState.Endure, "natural sway is ignored");
            yield return WalkHead(rig.walk, -Head.parent.InverseTransformDirection(Flat(TowardBird()).normalized), 0.6f, 0.6f);
            Check(rig.level.State == MegalophobiaState.Alert && rig.level.LastAlertSource == MotionSource.Head, "a step away from the pigeon alerts it under this rule");
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Lost, 20f, "being caught");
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
            yield return JumpNearBird(3.5f);
            yield return WalkWorld(TowardBird, 1.1f, 2f, () => rig.level.State != MegalophobiaState.Endure);
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Lost, 20f, "being caught");
            rig.level.Quit();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Quit, 2f, "leaving");
            yield return Wait(1f);
            Check(rig.level.Result == MegalophobiaResult.Lose && finishedCount == 1 && finishedResult == MegalophobiaResult.Lose,
                "leaving after being caught: Finished raised once with Lose");
        }
    }
}
