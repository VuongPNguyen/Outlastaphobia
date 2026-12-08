// Outlastaphobia - Megalophobia level: automated play-through in the Editor.
// Menu: Tools > Outlastaphobia > Megalophobia > Run Automated Playtest
// Command line (exits with 0 on success, 1 on failure):
//   Unity -batchmode -projectPath <project> -executeMethod Outlastaphobia.Megalophobia.EditorTools.MegalophobiaPlaytest.RunFromCommandLine
// It enters Play mode, drives the desktop rig's head from code (DesktopWalkRig.scripted) and checks that
// every path through the level behaves: there is no text, standing still is fine, a quick step next to
// the pigeons starts the hunt, the hunt lasts Hunt Seconds and always ends with the grab (the giant
// follows a player who walks off, snatches at them on the way, the heartbeat speeds up), a pigeon flies
// off by itself if the player never moves, quitting works, the original "any movement" rule, and the
// Sentinel's stares and hand gestures. Timings are shortened for the test; nothing in the scene is saved.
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
        static readonly Func<IEnumerator>[] Scenarios = { TheHunt, SentinelBehaviour, PigeonFliesByItself, AnyMovementRule, QuitBeforeNoticed };

        static readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
        static bool started;
        static int failures;
        static int checks;
        static readonly List<string> loggedErrors = new List<string>();
        static double startedAt;

        // Things the scenarios observe.
        static MegalophobiaResult finishedResult;
        static int finishedCount;
        static int alertedCount, caughtCount, quitCount;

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

        /// <summary>Loads the scene fresh, shortens the timings and waits until the player is in the plaza.</summary>
        static IEnumerator Setup(float huntSeconds, bool anyMovementAlerts = false, float maxExploreSeconds = 0f)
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
            Check(rig.level.ambience != null && rig.level.ambience.heartBeatClip != null && rig.level.vignette != null && rig.level.birds != null && rig.level.birds.Length >= 2,
                "atmosphere is wired (ambience with a heartbeat, vignette, " + (rig.level.birds != null ? rig.level.birds.Length : 0) + " pigeons)");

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
            rig.level.introSeconds = 0.5f;
            rig.level.huntSeconds = huntSeconds;
            rig.level.anyMovementAlerts = anyMovementAlerts;
            rig.level.maxExploreSeconds = maxExploreSeconds;
            rig.level.motionGraceSeconds = 1f;
            rig.level.caughtHoldSeconds = 0.4f;
            rig.level.returnSceneName = "";
            rig.sentinel.grabSeconds = 2f;

            finishedCount = 0;
            finishedResult = MegalophobiaResult.None;
            alertedCount = caughtCount = quitCount = 0;
            rig.level.onAlerted.AddListener(() => alertedCount++);
            rig.level.onCaught.AddListener(() => caughtCount++);
            rig.level.onPlayerQuit.AddListener(() => quitCount++);

            yield return WaitFor(() => rig.level.State == MegalophobiaState.Explore, 10f, "the plaza to fade in");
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

        static float worstContact;
        static string worstWhere = "";

        /// <summary>Records the deepest the Sentinel's head or hands go into roofs, the ground or each other.</summary>
        static void TrackContacts()
        {
            rig.sentinel.measureContacts = true;
            float d = rig.sentinel.LastPenetration;
            if (d > worstContact)
            {
                worstContact = d;
                worstWhere = rig.sentinel.LastPenetrationWhere + " at " + rig.sentinel.State;
            }
        }

        static int VisibleTexts()
        {
            int n = 0;
            foreach (TMPro.TMP_Text t in UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
                if (t.isActiveAndEnabled && t.text.Length > 0) n++;
            return n;
        }

        // ------------------------------------------------------------------ scenarios

        static IEnumerator TheHunt()
        {
            Debug.Log(Tag + "--- Scenario: stand still, a quick step startles a pigeon, the hunt (walking off), the grab");
            const float hunt = 30f;
            yield return Setup(hunt);
            if (rig.level == null) yield break;
            MegalophobiaLevel level = rig.level;
            Sentinel sentinel = rig.sentinel;
            MegalophobiaAmbience ambience = level.ambience;

            Check(VisibleTexts() == 0, "no text anywhere: no title, no subtitles, no countdown");
            float playerHeight = level.PlayerHeight;
            Check(playerHeight > 1.5f && playerHeight < 2.0f, "player height measured from the head (" + playerHeight.ToString("0.00") + " m)");
            Check(Mathf.Abs(sentinel.CurrentHeight - playerHeight * sentinel.patrolHeightMultiplier) < 0.05f,
                "Sentinel is " + sentinel.patrolHeightMultiplier + "x the player while prowling");
            float nearest = float.MaxValue, farthest = 0f;
            var perches = new HashSet<int>();
            foreach (StartleBird b in level.birds)
            {
                float d = Flat(b.transform.position - level.startPoint.position).magnitude;
                nearest = Mathf.Min(nearest, d);
                farthest = Mathf.Max(farthest, d);
                perches.Add(b.PerchIndex);
            }
            Check(perches.Count == level.birds.Length && nearest >= 1.1f && farthest <= level.birdAlarmRadius,
                level.birds.Length + " pigeons on different spots right by the start (" + nearest.ToString("0.0") + "-" + farthest.ToString("0.0") + " m)");
            float giantDistance = Flat(sentinel.HeadPosition - Head.position).magnitude;
            Check(giantDistance > 40f && giantDistance < 230f, "the Sentinel prowls close round the player (" + giantDistance.ToString("0") + " m away)");
            Check(!level.HuntStarted && level.HuntElapsedSeconds == 0f && ambience.Heart01 == 0f, "no clock and no heartbeat before it notices you");

            // Standing still (a little sway, looking round slowly): nothing happens. Meanwhile the giant
            // prowls; nothing of it may go into the roofs.
            worstContact = 0f;
            worstWhere = "";
            yield return PastGrace();
            float swayUntil = Time.time + 3f;
            Vector3 origin = rig.walk.headLocalPosition;
            while (Time.time < swayUntil)
            {
                float t = Time.time;
                rig.walk.headLocalPosition = origin + new Vector3(Mathf.Sin(t * 2.1f) * 0.01f, 0f, Mathf.Sin(t * 1.3f) * 0.008f);
                TrackContacts();
                yield return null;
            }
            rig.walk.headLocalPosition = origin;
            Check(level.State == MegalophobiaState.Explore, "standing still next to the pigeons is fine");

            level.locomotion.Turn(45f);
            yield return Wait(0.5f);
            level.locomotion.Turn(-45f);
            yield return Wait(0.5f);
            Check(level.State == MegalophobiaState.Explore && !level.HuntStarted && alertedCount == 0,
                "snap turning while standing still does not startle a pigeon or alert the giant");

            // One quick step: a pigeon shrieks, they all fly, and the hunt begins.
            Transform root = level.PlayerRigRoot;
            yield return WalkHead(rig.walk, Vector3.right, 0.7f, 0.5f);
            Check(level.State == MegalophobiaState.Alert && level.HuntStarted, "a single quick step (0.7 m/s) startles a pigeon and the hunt starts");
            Check(level.StartledBird != null && level.StartledBird.HasFlown && alertedCount == 1, "the pigeon shrieked and flew off; onAlerted fired");
            yield return Wait(1.5f);
            bool allFlown = true;
            foreach (StartleBird b in level.birds) allFlown &= b.HasFlown;
            Check(allFlown, "the rest of the pigeons took off with it");
            Check(level.locomotion != null && level.locomotion.AllowMove && level.locomotion.maxSpeed <= level.huntMaxSpeed + 0.001f,
                "the player can still walk, but slowly (" + (level.locomotion != null ? level.locomotion.maxSpeed.ToString("0.0") : "-") + " m/s)");
            Check(sentinel.approachSeconds > hunt * 0.6f, "the approach fills the hunt (" + sentinel.approachSeconds.ToString("0.0") + " s of " + hunt + ")");

            // The heartbeat starts slow and faint.
            yield return Wait(1.5f);
            int beatsEarly = ambience.HeartBeats;
            float earlyInterval = ambience.LastBeatInterval;
            Check(beatsEarly >= 1 && earlyInterval > 0.75f, "a slow heartbeat starts (" + beatsEarly + " beats, " + (earlyInterval > 0f ? (60f / earlyInterval).ToString("0") : "-") + " bpm)");

            // Walk off sideways during the approach; it follows. Count snatches and heavy thuds near the player.
            yield return WaitFor(() => level.State == MegalophobiaState.Approach, 6f, "the approach");
            int steps = 0;
            float strongest = 0f, closestThud = float.MaxValue;
            Action<Vector3, float> onStep = (p, strength) =>
            {
                steps++;
                strongest = Mathf.Max(strongest, strength);
                if (strength > 0.9f) closestThud = Mathf.Min(closestThud, Flat(p - Head.position).magnitude);
            };
            sentinel.Footstep += onStep;
            Vector3 headAtApproach = Head.position;
            float lastHeight = sentinel.CurrentHeight;
            bool grewSteadily = true;
            float darkestEdges = 0f;
            // Try to run far off to the side: the invisible wall stops the player at the edge of the area.
            float walkUntil = Time.time + 8f;
            bool wallPushed = false;
            float farthestX = float.MinValue;
            while (level.State == MegalophobiaState.Approach)
            {
                if (Time.time < walkUntil)
                    rig.walk.headLocalPosition += Head.parent.InverseTransformDirection(Vector3.right) * (2.5f * Time.deltaTime);
                if (level.wall != null) wallPushed |= level.wall.Pushing;
                farthestX = Mathf.Max(farthestX, Head.position.x);
                TrackContacts();
                float h = sentinel.CurrentHeight;
                if (h < lastHeight - 0.001f) grewSteadily = false;
                lastHeight = h;
                if (level.vignette != null) darkestEdges = Mathf.Max(darkestEdges, level.vignette.Intensity);
                yield return null;
            }
            sentinel.Footstep -= onStep;
            float walked = Flat(Head.position - headAtApproach).magnitude;
            Check(walked > 2f, "the player walked " + walked.ToString("0.0") + " m during the approach");
            Check(level.wall != null && wallPushed && farthestX <= level.wall.max.x + 0.05f,
                "an invisible wall stops the player at the edge of the area (x never past " + farthestX.ToString("0.00") + ")");
            float lateInterval = ambience.LastBeatInterval;
            Check(lateInterval > 0f && lateInterval < 0.5f && ambience.HeartBeats > beatsEarly + 10,
                "the heartbeat has sped up (" + (60f / Mathf.Max(0.01f, lateInterval)).ToString("0") + " bpm, " + ambience.HeartBeats + " beats)");
            Check(grewSteadily, "the Sentinel only grows during the approach");
            Check(sentinel.SnatchCount >= 2, "it snatched at the player on the way (" + sentinel.SnatchCount + " times, nearest slam " + (closestThud < float.MaxValue ? closestThud.ToString("0") + " m" : "-") + ")");
            Check(steps >= 3 && strongest > 0.9f, "heavy thuds during the approach (" + steps + ", strongest " + strongest.ToString("0.00") + ")");
            if (level.vignette != null)
                Check(darkestEdges > 0.3f, "the edges of the view darken as it comes (" + darkestEdges.ToString("0.00") + ")");
            float ratio = sentinel.CurrentHeight / playerHeight;
            Check(Mathf.Abs(ratio - sentinel.finalHeightMultiplier) < 0.05f, "on arrival the Sentinel is " + ratio.ToString("0.00") + "x the player's height");
            float expected = sentinel.stopDistance * playerHeight * sentinel.finalHeightMultiplier / sentinel.baseHeight;
            float arrived = Flat(sentinel.HeadPosition - Head.position).magnitude;
            Check(Mathf.Abs(arrived - expected) < expected * 0.15f, "it followed the player: its face stops right over them (" + arrived.ToString("0") + " m, expected " + expected.ToString("0") + ")");
            Check(sentinel.jaw == null || sentinel.jaw.localEulerAngles.x > 8f, "its jaw has dropped open");
            Check(level.locomotion == null || !level.locomotion.AllowMove, "no walking once the hands close");

            while (level.State == MegalophobiaState.Grab)
            {
                TrackContacts();
                yield return null;
            }
            Check(worstContact < 0.5f, "nothing goes through anything (head, hands, roofs, ground): worst " + worstContact.ToString("0.00") + " m" + (worstContact > 0f ? " (" + worstWhere + ")" : ""));
            yield return WaitFor(() => level.State == MegalophobiaState.Caught, 10f, "being caught");
            Check(Mathf.Abs(level.HuntElapsedSeconds - hunt) < 1.5f, "the hunt lasted " + level.HuntElapsedSeconds.ToString("0.0") + " s (Hunt Seconds " + hunt + ")");
            Check(level.Result == MegalophobiaResult.Win && caughtCount == 1, "caught: the level is over, Result is Win (faced it), onCaught fired");
            Check(level.fader.Alpha > 0.99f, "the screen is black after the grab");
            yield return WaitFor(() => finishedCount == 1, 3f, "Finished");
            Check(finishedResult == MegalophobiaResult.Win, "Finished raised once with Win");
            Check(VisibleTexts() == 0, "no result text either");
        }

        static IEnumerator SentinelBehaviour()
        {
            Debug.Log(Tag + "--- Scenario: the Sentinel stares, its eyes follow, its hands drum, brush and probe");
            yield return Setup(120f);
            if (rig.level == null) yield break;
            Sentinel sentinel = rig.sentinel;
            worstContact = 0f;
            worstWhere = "";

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
                float until = Time.time + 5.5f;
                while (Time.time < until)
                {
                    TrackContacts();
                    yield return null;
                }
            }
            sentinel.Footstep -= onStep;
            Check(worstContact < 0.5f, "its hands and head stay out of the roofs while it gestures: worst " + worstContact.ToString("0.00") + " m" + (worstContact > 0f ? " (" + worstWhere + ")" : ""));
            Check(taps >= 12, "drumming, brushing and probing make small thuds (" + taps + ")");
            Check(rig.level.State == MegalophobiaState.Explore, "none of this gives the player away");

            rig.level.Quit();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Quit, 2f, "quitting");
            yield return Wait(0.8f);
        }

        static IEnumerator PigeonFliesByItself()
        {
            Debug.Log(Tag + "--- Scenario: the player never moves; a pigeon flies off by itself, then quit during the hunt");
            yield return Setup(120f, false, 5f);
            if (rig.level == null) yield break;
            yield return WaitFor(() => rig.level.State != MegalophobiaState.Explore, 8f, "a pigeon to fly off by itself");
            Check(rig.level.HuntStarted && rig.level.LastAlertSource == MotionSource.None && rig.level.ExploreSeconds >= 4.9f,
                "after " + rig.level.ExploreSeconds.ToString("0.0") + " s of standing still a pigeon flew off by itself and the hunt began");
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Approach, 6f, "the approach");
            yield return Wait(2f);
            rig.level.Quit();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Quit, 2f, "quitting");
            yield return Wait(1f);
            Check(rig.level.Result == MegalophobiaResult.Quit && quitCount == 1 && caughtCount == 0, "quitting mid-hunt: Result is Quit, onPlayerQuit fired");
            Check(finishedCount == 1 && finishedResult == MegalophobiaResult.Quit, "Finished raised once with Quit");
            Check(rig.level.ambience.Heart01 == 0f, "the heartbeat stops");
        }

        static IEnumerator AnyMovementRule()
        {
            Debug.Log(Tag + "--- Scenario: the original rule (any movement alerts)");
            yield return Setup(120f, true);
            if (rig.level == null) yield break;
            Check(rig.detector.Armed && rig.detector.InGrace, "detector armed, in its grace time");
            yield return WalkHead(rig.walk, Vector3.right, 0.6f, 0.4f);
            Check(rig.level.State == MegalophobiaState.Explore, "moving during the grace time is ignored");
            yield return WaitFor(() => !rig.detector.InGrace, 5f, "the grace time to end");
            yield return Sway(rig.walk, 1.5f);
            Check(rig.level.State == MegalophobiaState.Explore, "natural sway is ignored");
            yield return WalkHead(rig.walk, Vector3.back, 0.6f, 0.6f);
            Check(rig.level.State == MegalophobiaState.Alert && rig.level.LastAlertSource == MotionSource.Head, "a step alerts it under this rule");
            rig.level.Quit();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Quit, 2f, "quitting");
            yield return Wait(0.8f);
        }

        static IEnumerator QuitBeforeNoticed()
        {
            Debug.Log(Tag + "--- Scenario: quit before it notices you");
            yield return Setup(120f);
            if (rig.level == null) yield break;
            yield return Wait(1.5f);
            rig.level.Quit();
            yield return WaitFor(() => rig.level.State == MegalophobiaState.Quit, 2f, "quitting");
            yield return Wait(1f);
            Check(rig.level.Result == MegalophobiaResult.Quit && quitCount == 1 && !rig.level.HuntStarted, "quit: Result is Quit and onPlayerQuit fired");
            Check(finishedCount == 1 && finishedResult == MegalophobiaResult.Quit, "Finished raised once with Quit");
        }
    }
}
