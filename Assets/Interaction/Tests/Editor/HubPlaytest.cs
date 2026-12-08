using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Outlastaphobia.Interaction.EditorTools
{
    public static class HubPlaytest
    {
        static IEnumerator steps;
        static float resumeAt;
        static int failures;
        static double deadline;
        static readonly List<string> errors = new List<string>();

        public static void Run()
        {
            HubPlayerBuilder.Build();
            WalkInPlaceBuilder.Build();
            LevelIntroBuilder.Build();
            EditorSceneManager.OpenScene("Assets/Scenes/MuseumHub.unity");
            deadline = EditorApplication.timeSinceStartup + 900;
            Application.logMessageReceived += (text, trace, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(text);
            };
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup > deadline) { Check(false, "timed out"); Finish(); return; }
            if (!EditorApplication.isPlaying || Time.time < resumeAt) return;
            if (steps == null) steps = Steps();
            if (!steps.MoveNext()) { Finish(); return; }
            resumeAt = Time.time + (float)steps.Current;
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            foreach (string e in errors) Debug.Log("PLAYTEST console error: " + e);
            Debug.Log($"PLAYTEST DONE failures={failures} consoleErrors={errors.Count}");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        static void Check(bool ok, string what)
        {
            if (!ok) failures++;
            Debug.Log("PLAYTEST " + (ok ? "PASS " : "FAIL ") + what);
        }

        static string Level => SceneManager.GetActiveScene().name;

        static IEnumerator Steps()
        {
            yield return 2f;
            var rig = Object.FindAnyObjectByType<OVRCameraRig>();
            Debug.Log("PLAYTEST INFO desktop preview active = " + Outlastaphobia.Acrophobia.DesktopWalkRig.Active);
            rig.enabled = false;
            Vector3 head = rig.centerEyeAnchor.position;
            Check(GameObject.Find("Preview Player (replace with OVRCameraRig)") == null, "preview player disabled");
            Check(Object.FindObjectsByType<Camera>().Length >= 1 && Object.FindObjectsByType<AudioListener>().Length == 1, "one audio listener");
            Check(Mathf.Abs(head.y - 1.68f) < 0.05f && Mathf.Abs(head.z + 8.8f) < 0.1f, "head at spawn, eye height " + head);
            Check(GameObject.Find("Interaction_ComingSoon") != null, "coming soon rope present");
            Check(Screen == null, "no result screen on first load");
            foreach (string sign in new[] { "Acrophobia", "Megalophobia", "Start" })
            {
                var root = GameObject.Find("Interaction_Sign_" + sign);
                var texts = root.GetComponentsInChildren<TMPro.TextMeshPro>();
                bool fits = true;
                foreach (var t in texts) { t.ForceMeshUpdate(); fits &= !t.isTextOverflowing; Debug.Log($"PLAYTEST INFO sign {sign} {t.name} size {t.fontSize:F2}"); }
                Transform top = root.transform.Find("Top");
                Check(texts.Length == (sign == "Start" ? 1 : 5) && fits && -top.forward.y > 0.5f, sign + " sign text fits, top tilted up");
            }

            Shot("hubstart");
            Renderer feature = Canvas("Exhibit_Feature (Phobia 1)");
            Transform c = feature.transform;
            Transform hand = rig.leftHandAnchor;
            Vector3 home = hand.position;

            hand.position = c.position - c.forward * 0.45f;
            yield return 1.5f;
            Check(Level == "MuseumHub" && Glow("Megalophobia"), "near hand glows, no load");
            hand.position = home;
            yield return 1f;
            Check(!Glow("Megalophobia"), "glow off when hand leaves");

            CheckDirection(rig);
            Vector3 front = PaintingEntry.FrontOf(c, Vector3.zero);
            Check(PaintingEntry.ZoneOf(c, Vector3.zero, c.position + front * 0.1f) == PaintingEntry.Zone.Inside
                && PaintingEntry.ZoneOf(c, Vector3.zero, c.position - front * 0.25f) == PaintingEntry.Zone.Inside
                && PaintingEntry.ZoneOf(c, Vector3.zero, c.position + front * 0.28f) == PaintingEntry.Zone.Inside
                && PaintingEntry.ZoneOf(c, Vector3.zero, c.position + front * 0.5f) == PaintingEntry.Zone.Near
                && PaintingEntry.ZoneOf(c, Vector3.zero, c.position + front * 0.7f) == PaintingEntry.Zone.Away
                && PaintingEntry.ZoneOf(c, Vector3.zero, c.position - front * 0.5f) == PaintingEntry.Zone.Away
                && Vector3.Dot(front, Vector3.back) > 0.9f, "painting zones measured from the room side");
            CheckHands(rig);

            var walker0 = Object.FindAnyObjectByType<HubPlayer>();
            Object.FindAnyObjectByType<Outlastaphobia.Acrophobia.DesktopWalkRig>().enabled = false;
            Transform eyes = rig.centerEyeAnchor;
            Transform body = walker0.transform;
            Vector3 spawn = body.position;
            eyes.localRotation = Quaternion.identity;
            walker0.ReadStick = () => Vector2.up;
            yield return 0.2f;
            Vector3 a = body.position;
            float t0 = Time.time;
            yield return 0.5f;
            float speed = Vector3.Distance(a, body.position) / (Time.time - t0);
            var dark = body.GetComponent<Outlastaphobia.Megalophobia.EdgeVignette>();
            Check(Mathf.Abs(speed - 1.4f) < 0.08f && dark.Intensity > 0.65f, $"stick walk {speed:F2} m/s, vignette {dark.Intensity:F2}");
            eyes.localRotation = Quaternion.Euler(0f, 60f, 0f);
            yield return 0.2f;
            float glance = walker0.Heading;
            yield return 2.5f;
            Check(glance > 1f && glance < 25f && walker0.Heading > 50f, $"glance barely steers ({glance:F0}), turning does ({walker0.Heading:F0})");
            walker0.ReadStick = () => Vector2.zero;
            yield return 0.1f;
            a = body.position;
            yield return 0.6f;
            Check(Vector3.Distance(a, body.position) < 0.001f && dark.Intensity < 0.02f, "stops at once, vignette clears");
            walker0.ReadStick = () => Vector2.one * 0.1f;
            yield return 0.3f;
            Check(Vector3.Distance(a, body.position) < 0.001f, "deadzone");
            walker0.ReadStick = () => Vector2.zero;
            body.position = spawn;
            eyes.localRotation = Quaternion.identity;

            var comfort = Object.FindAnyObjectByType<RigComfort>();
            Check(comfort != null && Vector3.Angle(comfort.facing.forward, Vector3.forward) < 1f, "hub front faces the centre painting");
            yield return 0.2f;
            Vector3 rest0 = eyes.localPosition;
            Vector3 stood = eyes.position;
            eyes.localPosition = rest0 + new Vector3(0.8f, 0f, -0.5f);
            eyes.localRotation = Quaternion.Euler(0f, 130f, 0f);
            comfort.Recentered();
            yield return 0.3f;
            Check(Flat(stood, eyes.position) < 0.02f && Facing(eyes, comfort), "hub recenter: same spot, faces the front");
            eyes.localPosition = new Vector3(0f, 0.3f, 0f);
            comfort.Regained();
            yield return 0.5f;
            Check(comfort.Offset == 0f, "a brief low head changes nothing");
            yield return 1f;
            Check(Mathf.Abs(Height(eyes) - 1.6f) < 0.02f, $"lost floor lifts the head to {Height(eyes):F2} m");
            eyes.localPosition = new Vector3(0f, 1.68f, 0f);
            yield return 0.2f;
            Check(comfort.Offset == 0f && Mathf.Abs(Height(eyes) - 1.68f) < 0.02f, "floor back: correction removed");
            yield return 5f;
            eyes.localPosition = new Vector3(0f, 0.3f, 0f);
            yield return 1.5f;
            Check(comfort.Offset == 0f, "crouching later is left alone");
            eyes.localPosition = rest0;
            eyes.localRotation = Quaternion.identity;
            body.SetPositionAndRotation(spawn, Quaternion.identity);

            hand.position = c.position;
            yield return 0.3f;
            hand.position = home;
            yield return 0.08f;
            Check(Object.FindAnyObjectByType<PaintingEntry>().paintings[0].held > 0.2f, "short dropout keeps the hold");
            yield return 0.6f;
            Check(Object.FindAnyObjectByType<PaintingEntry>().paintings[0].held == 0f, "long dropout resets the hold");
            home = hand.position;

            hand.position = c.position;
            yield return 0.25f;
            hand.position = home;
            yield return 1.5f;
            Check(Level == "MuseumHub", "quarter-second touch does not load");

            CheckSnap();
            var door = Object.FindAnyObjectByType<PaintingEntry>();
            door.Connected = side => true;
            bool pull = false;
            door.TriggerDown = side => pull && side == OVRInput.Controller.RTouch;
            Transform pointer = rig.rightControllerAnchor;
            Vector3 rest = pointer.position;
            pointer.rotation = Quaternion.LookRotation(Canvas("Exhibit_West (Phobia 3)").transform.position - pointer.position);
            pull = true;
            yield return 1f;
            Check(Level == "MuseumHub" && !Glow("Megalophobia") && !Glow("Acrophobia") && door.rightRay.enabled && door.leftRay.enabled,
                "both rays show; Exhibit III does not glow and the trigger does nothing");
            pull = false;
            pointer.rotation = Quaternion.LookRotation(c.position - pointer.position);
            yield return 0.2f;
            Check(Glow("Megalophobia") && !Glow("Acrophobia"), "pointing at the centre painting makes it glow");
            pointer.rotation = Quaternion.LookRotation(Canvas("Exhibit_East (Phobia 2)").transform.position - pointer.position);
            yield return 0.2f;
            Check(Glow("Acrophobia") && !Glow("Megalophobia"), "pointing at the east painting makes it glow");
            pointer.rotation = Quaternion.identity;
            door.Connected = side => false;
            yield return 0.2f;
            Check(!door.rightRay.enabled, "no ray without a controller");

            hand.position = Canvas("Exhibit_West (Phobia 3)").transform.position;
            yield return 2.5f;
            Check(Level == "MuseumHub", "Exhibit III does nothing");

            hand.position = Canvas("Exhibit_East (Phobia 2)").transform.position;
            yield return 4f;
            Check(Level == "Acrophobia" && PaintingEntry.LastLevel == "Acrophobia", "east painting loads " + Level);

            var acro = Object.FindAnyObjectByType<Outlastaphobia.Acrophobia.AcrophobiaLevel>();
            var intro = Object.FindAnyObjectByType<LevelIntro>();
            Check(intro != null && intro.IsOpen && !acro.enabled && AudioListener.pause && Camera.allCameras[0].cullingMask == 32
                && IntroText(intro).Contains("Needs about 3 m of clear floor."), "Level 1 intro shown, level hidden and waiting");
            ShotIntro("intro1");
            ClickStart(intro);
            yield return 0.5f;
            Check(!intro.IsOpen && acro.enabled && !AudioListener.pause
                && acro.State == Outlastaphobia.Acrophobia.LevelState.Calibrating, "Start leads to Level 1 setup");
            Check(intro.Current == intro.setupPanel && !acro.message.Visible && acro.holdStillSeconds == 0f
                && IntroText(intro).Contains("Press A, B, X, Y or Menu to leave"), "setup panel replaces head text");
            yield return 5f;
            Check(intro.Current == intro.setupPanel && acro.State == Outlastaphobia.Acrophobia.LevelState.Calibrating, "setup panel stays, no auto-start");
            var eye = Object.FindAnyObjectByType<OVRCameraRig>().centerEyeAnchor;
            eye.Rotate(0f, 25f, 0f, Space.World);
            Object.FindAnyObjectByType<RigComfort>().Recentered();
            yield return 0.3f;
            Check(Vector3.Angle(Vector3.ProjectOnPlane(intro.setupPanel.position - eye.position, Vector3.up),
                Vector3.ProjectOnPlane(eye.forward, Vector3.up)) < 5f, "open panel is back in front after a recenter");
            ShotIntro("setup");
            Check(!acro.showResultMessages && acro.returnDelaySeconds <= 2f, "Level 1 result text off, short return");
            bool click = true;
            intro.LeaveClicked = () => { bool c = click; click = false; return c; };
            yield return 0.2f;
            Check(acro.State == Outlastaphobia.Acrophobia.LevelState.Quit && intro.Current == null, "one click leaves from the setup panel");
            yield return 8f;
            CheckScreen("Exhibit_East (Phobia 2)", "You left Acrophobia", "Leaving is always okay.");
            rig = Object.FindAnyObjectByType<OVRCameraRig>();
            rig.enabled = false;
            rig.leftHandAnchor.position = Canvas("Exhibit_Feature (Phobia 1)").transform.position;
            yield return 2.5f;
            Check(Level == "MuseumHub", "paintings blocked while screen open");
            rig.leftHandAnchor.position = Vector3.zero;
            ClickContinue(rig);
            yield return 0.5f;
            Check(!Object.FindAnyObjectByType<PaintingEntry>().resultScreen.IsOpen && LevelResults.Pending == LevelResults.Outcome.None, "Continue closes screen");

            rig.leftHandAnchor.position = Canvas("Exhibit_East (Phobia 2)").transform.position;
            yield return 4f;
            ClickStart(Object.FindAnyObjectByType<LevelIntro>());
            yield return 0.5f;
            ForceWin();
            yield return 9f;
            CheckScreen("Exhibit_East (Phobia 2)", "Level 1 complete", "You outlasted Acrophobia");
            rig = Object.FindAnyObjectByType<OVRCameraRig>();
            rig.enabled = false;
            ClickContinue(rig);
            yield return 0.5f;

            rig.rightHandAnchor.position = Canvas("Exhibit_Feature (Phobia 1)").transform.position;
            yield return 4f;
            Check(Level == "Megalophobia" && PaintingEntry.LastLevel == "Megalophobia", "centre painting loads " + Level);
            var mega = Object.FindAnyObjectByType<Outlastaphobia.Megalophobia.MegalophobiaLevel>();
            var stick = Object.FindAnyObjectByType<Outlastaphobia.Megalophobia.StickLocomotion>();
            intro = Object.FindAnyObjectByType<LevelIntro>();
            Check(intro != null && intro.IsOpen && !mega.enabled && !stick.enabled && IntroText(intro).Contains("endure one minute"), "Level 2 intro shown, level waiting");
            ShotIntro("intro2");
            ClickStart(intro);
            yield return 0.5f;
            Check(mega.enabled && stick.enabled && mega.State == Outlastaphobia.Megalophobia.MegalophobiaState.Intro || mega.State == Outlastaphobia.Megalophobia.MegalophobiaState.Explore, "Start begins Level 2: " + mega.State);
            Check(stick != null && stick.snapTurn && stick.snapAngle == 45f, "Level 2 snap turn on, 45 degrees");
            intro.LeaveLevel();
            yield return 6f;
            CheckScreen("Exhibit_Feature (Phobia 1)", "You left Megalophobia", "Leaving is always okay.");
            rig = Object.FindAnyObjectByType<OVRCameraRig>();
            rig.enabled = false;
            ClickContinue(rig);
            yield return 0.5f;
            Object.FindAnyObjectByType<PaintingEntry>().EnterLevel("Megalophobia");
            yield return 4f;
            ClickStart(Object.FindAnyObjectByType<LevelIntro>());
            yield return 0.5f;
            ForceWin();
            yield return 20f;
            CheckScreen("Exhibit_Feature (Phobia 1)", "Level 2 complete", "You outlasted Megalophobia");

            SceneManager.LoadScene("Acrophobia");
            yield return 2f;
            var level = Object.FindAnyObjectByType<Outlastaphobia.Acrophobia.AcrophobiaLevel>();
            var walker = Object.FindAnyObjectByType<WalkInPlace>();
            var desk = Object.FindAnyObjectByType<Outlastaphobia.Acrophobia.DesktopWalkRig>();
            Check(walker != null && desk != null, "walk in place present in Level 1");
            var walkRig = Object.FindAnyObjectByType<OVRCameraRig>();
            walkRig.enabled = false;
            desk.enabled = false;
            Transform walkHead = walkRig.centerEyeAnchor;
            walkHead.localPosition = new Vector3(0f, 1.68f, 0f);
            walkHead.localRotation = Quaternion.identity;
            for (float end = Time.time + 1f; Time.time < end;) { Bob(walkHead, 0f); yield return 0f; }
            Check(walker.Steps == 0, "no steps before Walking");
            ClickStart(Object.FindAnyObjectByType<LevelIntro>());
            yield return 0.5f;
            var plankStick = walker.GetComponent<HubPlayer>();
            plankStick.ReadStick = () => Vector2.up;
            Vector3 still = walkRig.transform.root.position;
            yield return 0.5f;
            Check(Vector3.Distance(still, walkRig.transform.root.position) < 0.001f, "no stick walking before the plank walk");
            plankStick.ReadStick = () => Vector2.zero;
            intro = Object.FindAnyObjectByType<LevelIntro>();
            TouchButton(walkRig, intro.setupButton, true);
            yield return 0f; yield return 0f;
            TouchButton(walkRig, intro.setupButton, false);
            yield return 0.1f;
            Check(intro.Current == null && level.State == Outlastaphobia.Acrophobia.LevelState.Riding, "touching Continue starts the ride: " + level.State);
            walkRig.leftControllerAnchor.localPosition = Vector3.zero;
            for (float end = Time.time + 90f; Time.time < end && level.State != Outlastaphobia.Acrophobia.LevelState.Walking;) yield return 0.2f;
            Check(level.State == Outlastaphobia.Acrophobia.LevelState.Walking, "reached Walking: " + level.State);
            yield return 0.5f;
            int before = walker.Steps;
            Transform walkRoot = walkRig.transform.root;
            Vector3 start = walkRoot.position;
            yield return 1f;
            Check(walker.Steps == before && Vector3.Distance(walkRoot.position, start) < 0.01f, "standing still does not move");
            float began = Time.time;
            while (Time.time < began + 1f) { Bob(walkHead, (Time.time - began) * 2f); yield return 0f; }
            walkHead.localPosition = new Vector3(0f, 1.68f, 0f);
            yield return 0.5f;
            Vector3 moved = walkRoot.position - start;
            moved.y = 0f;
            int steps = walker.Steps - before;
            Check(steps >= 1 && steps <= 2 && Mathf.Abs(moved.magnitude - steps * 0.4f) < 0.05f
                && Vector3.Angle(moved, Vector3.ProjectOnPlane(walkHead.forward, Vector3.up)) < 10f, $"bob walks: {steps} steps, {moved.magnitude:F2} m, {level.State}");
            before = walker.Steps;
            began = Time.time;
            while (Time.time < began + 0.9f) { Bob(walkHead, (Time.time - began) * 2f, (Time.time - began) * 0.8f); yield return 0f; }
            Check(walker.Steps == before, "real walking adds no steps");

            walkHead.localPosition = new Vector3(0f, 1.68f, 0f);
            yield return 0.5f;
            comfort = Object.FindAnyObjectByType<RigComfort>();
            int standing = level.FallCount;
            stood = walkHead.position;
            Quaternion looked = walkHead.localRotation;
            walkHead.localPosition = new Vector3(1.2f, 1.68f, 0f);
            walkHead.localRotation = Quaternion.Euler(0f, 100f, 0f);
            comfort.Recentered();
            yield return 0.8f;
            Check(level.FallCount == standing && level.State == Outlastaphobia.Acrophobia.LevelState.Walking
                && Flat(stood, walkHead.position) < 0.02f && Facing(walkHead, comfort)
                && Vector3.Angle(comfort.facing.forward, Vector3.ProjectOnPlane(level.startPoint.forward, Vector3.up)) < 1f,
                "Level 1 recenter on the plank: no fall, faces the beacon");
            walkHead.localPosition = new Vector3(1.2f, 0.3f, 0f);
            comfort.Regained();
            yield return 1.5f;
            Check(level.FallCount == standing && Mathf.Abs(Height(walkHead) - 1.6f) < 0.02f, "Level 1 lost floor: lifted, no fall");
            walkHead.localPosition = new Vector3(1.2f, 1.68f, 0f);
            yield return 0.2f;
            Check(comfort.Offset == 0f, "Level 1 floor back");
            walkHead.localRotation = looked;
            Vector3 from = walkRoot.position;
            plankStick.ReadStick = () => Vector2.up;
            yield return 0.5f;
            Vector3 walked = walkRoot.position - from;
            Check(walked.magnitude > 0.4f && Mathf.Abs(walked.y) < 0.001f
                && walkRoot.GetComponentInChildren<Outlastaphobia.Megalophobia.EdgeVignette>() == null
                && walker.GetComponent<Outlastaphobia.Megalophobia.EdgeVignette>().Intensity > 0.4f, $"Level 1 stick walk {walked.magnitude:F2} m with vignette");
            plankStick.ReadStick = () => Vector2.zero;
            yield return 0.2f;
            int fallsBefore = level.FallCount;
            Transform plankEyes = walkRig.centerEyeAnchor;
            Vector3 eyeAt = plankEyes.position;
            float yawBefore = plankEyes.eulerAngles.y;
            plankStick.TurnConnected = () => true;
            plankStick.ReadTurn = () => Vector2.right;
            yield return 0.5f;
            Check(Mathf.Abs(Mathf.DeltaAngle(yawBefore, plankEyes.eulerAngles.y) - 45f) < 0.5f && Vector3.Distance(eyeAt, plankEyes.position) < 0.01f,
                "one snap turn per flick on the plank, head stays put");
            plankStick.ReadTurn = () => Vector2.zero;
            yield return 0.1f;
            plankStick.ReadTurn = () => Vector2.left;
            yield return 0.5f;
            Check(level.FallCount == fallsBefore && level.State == Outlastaphobia.Acrophobia.LevelState.Walking
                && Mathf.Abs(Mathf.DeltaAngle(yawBefore, plankEyes.eulerAngles.y)) < 0.5f, "snap turning on the plank is not a fall");
            plankStick.ReadTurn = () => Vector2.zero;

            plankStick.ReadStick = () => Vector2.left;
            int falls = level.FallCount;
            for (float end = Time.time + 6f; Time.time < end && level.FallCount == falls;) yield return 0.1f;
            Check(level.FallCount > falls, "stick walking off the plank falls");
            plankStick.ReadStick = () => Vector2.zero;
            yield return 1f;
            intro = Object.FindAnyObjectByType<LevelIntro>();
            Check(intro.Current == intro.fallPanel && !level.message.Visible, "fall panel shown");
            ShotIntro("fall");
            yield return 3f;
            Check(intro.Current == intro.fallPanel && level.State == Outlastaphobia.Acrophobia.LevelState.Fallen, "fall panel stays");
            Vector3 back = level.startPoint.position - walkHead.position;
            back.y = 0f;
            walkHead.rotation = Quaternion.LookRotation(back);
            yield return 2f;
            float far = Flat(walkHead.position, level.startPoint.position);
            Vector3 offset = intro.fallPanel.position - walkHead.position;
            plankStick.ReadStick = () => Vector2.up;
            yield return 0.3f;
            plankStick.ReadStick = () => Vector2.zero;
            yield return 0.1f;
            float nearer = Flat(walkHead.position, level.startPoint.position);
            Check(intro.Current == intro.fallPanel && far - nearer > 0.25f, $"stick walks toward the ring with the fall panel open: {far:F2} -> {nearer:F2} m");
            Check(Vector3.Distance(offset, intro.fallPanel.position - walkHead.position) < 0.05f, $"fall panel travels with the player: off by {Vector3.Distance(offset, intro.fallPanel.position - walkHead.position):F3} m");
            if (level.State == Outlastaphobia.Acrophobia.LevelState.Fallen)
            {
                from = walkRoot.position;
                int stepped = walker.Steps;
                Vector3 local = walkHead.localPosition;
                began = Time.time;
                while (Time.time < began + 0.5f)
                {
                    walkHead.localPosition = local + Vector3.down * (0.015f * (1f - Mathf.Cos((Time.time - began) * 4f * Mathf.PI)));
                    yield return 0f;
                }
                walkHead.localPosition = local;
                yield return 0.4f;
                Check(walker.Steps > stepped && Vector3.Distance(from, walkRoot.position) > 0.3f, "walk in place works with the fall panel open");
            }
            ClickButton(intro.fallButton, "fall Continue");
            yield return 0.2f;
            Check(intro.Current == null, "Continue closes the fall panel: " + level.State);
            if (level.State == Outlastaphobia.Acrophobia.LevelState.Fallen)
            {
                Vector3 toStart = level.startPoint.position - walkHead.position;
                toStart.y = 0f;
                walkHead.rotation = Quaternion.LookRotation(toStart);
                plankStick.ReadStick = () => Vector2.up;
                for (float end = Time.time + 10f; Time.time < end && level.State == Outlastaphobia.Acrophobia.LevelState.Fallen;) yield return 0.05f;
                plankStick.ReadStick = () => Vector2.zero;
                Check(level.State == Outlastaphobia.Acrophobia.LevelState.Walking, "stick walking back to the ring resumes");
            }

            SceneManager.LoadScene("MuseumHub");
            yield return 2f;
            if (Screen != null) { ClickContinue(Object.FindAnyObjectByType<OVRCameraRig>()); yield return 0.2f; }
            foreach ((string exhibit, string name) in new[] { ("Exhibit_East (Phobia 2)", "Acrophobia"), ("Exhibit_Feature (Phobia 1)", "Megalophobia") })
                for (int run = 1; run <= 3; run++)
                {
                    rig = Object.FindAnyObjectByType<OVRCameraRig>();
                    rig.enabled = false;
                    rig.leftHandAnchor.position = Canvas(exhibit).transform.position;
                    yield return 4f;
                    Check(Level == name, $"replay {run}: painting loads {name} ({Level})");
                    if (Level != name) break;
                    yield return 1f;
                    intro = Object.FindAnyObjectByType<LevelIntro>();
                    if (run == 2)
                    {
                        ClickStart(intro);
                        yield return 1f;
                        ForceWin();
                        yield return name == "Acrophobia" ? 9f : 20f;
                    }
                    else
                    {
                        intro.LeaveLevel();
                        yield return 8f;
                    }
                    Check(Screen != null, $"replay {run}: result screen back in hub");
                    if (Screen == null) break;
                    rig = Object.FindAnyObjectByType<OVRCameraRig>();
                    rig.enabled = false;
                    var screen = Screen;
                    rig.centerEyeAnchor.Rotate(0f, 150f, 0f, Space.World);
                    yield return 2.5f;
                    Vector3 ahead = screen.transform.position - rig.centerEyeAnchor.position;
                    Check(Vector3.Angle(Vector3.ProjectOnPlane(ahead, Vector3.up), Vector3.ProjectOnPlane(rig.centerEyeAnchor.forward, Vector3.up)) < 10f, "screen follows when turned away");
                    TouchButton(rig, screen.continueButton, false);
                    yield return 0.1f;
                    Check(screen.IsOpen, "tip already behind the button does not press");
                    TouchButton(rig, screen.continueButton, true);
                    yield return 0f; yield return 0f;
                    TouchButton(rig, screen.continueButton, false);
                    yield return 0.7f;
                    Check(!screen.IsOpen, "touch presses Continue");
                    rig.leftControllerAnchor.localPosition = Vector3.zero;
                }

            SceneManager.LoadScene("Megalophobia");
            yield return 2f;
            intro = Object.FindAnyObjectByType<LevelIntro>();
            var cityWalker = Object.FindAnyObjectByType<WalkInPlace>();
            walkRig = Object.FindAnyObjectByType<OVRCameraRig>();
            walkRig.enabled = false;
            Object.FindAnyObjectByType<Outlastaphobia.Acrophobia.DesktopWalkRig>().enabled = false;
            walkHead = walkRig.centerEyeAnchor;
            walkHead.localPosition = new Vector3(0f, 1.68f, 0f);
            walkHead.localRotation = Quaternion.identity;
            for (float end = Time.time + 1f; Time.time < end;) { Bob(walkHead, Time.time * 2f); yield return 0f; }
            Check(cityWalker != null && cityWalker.Steps == 0, "Level 2: no steps behind the Start panel");
            walkHead.localPosition = new Vector3(0f, 1.68f, 0f);
            ClickStart(intro);
            var city = Object.FindAnyObjectByType<Outlastaphobia.Megalophobia.MegalophobiaLevel>();
            yield return 5f;
            Check(city.State == Outlastaphobia.Megalophobia.MegalophobiaState.Explore, "Level 2 exploring: " + city.State);
            comfort = Object.FindAnyObjectByType<RigComfort>();
            float tall = city.PlayerHeight;
            stood = walkHead.position;
            walkHead.localPosition = new Vector3(1.5f, 1.68f, 1f);
            walkHead.localRotation = Quaternion.Euler(0f, 100f, 0f);
            comfort.Recentered();
            yield return 1.5f;
            Check(!city.HuntStarted && Flat(stood, walkHead.position) < 0.02f && Facing(walkHead, comfort), "Level 2 recenter: nobody alerted, faces the front");
            walkHead.localPosition = new Vector3(1.5f, 0.3f, 1f);
            comfort.Regained();
            yield return 1.5f;
            Check(!city.HuntStarted && Mathf.Abs(city.PlayerHeight - 1.7f) < 0.03f, $"Level 2 lost floor: height {city.PlayerHeight:F2} m, nobody alerted");
            walkHead.localPosition = new Vector3(1.5f, 1.68f, 1f);
            yield return 1.5f;
            Check(!city.HuntStarted && comfort.Offset == 0f && Mathf.Abs(city.PlayerHeight - 1.78f) < 0.03f, $"Level 2 floor back: height {city.PlayerHeight:F2} m, was {tall:F2}");
            walkHead.localPosition = new Vector3(0f, 1.68f, 0f);
            walkHead.localRotation = Quaternion.identity;
            comfort.Recentered();
            yield return 1.5f;
            var turner = city.locomotion;
            float cityYaw = walkHead.eulerAngles.y;
            turner.TurnConnected = () => true;
            turner.ReadTurn = () => Vector2.right;
            yield return 1f;
            turner.ReadTurn = () => Vector2.zero;
            Check(Mathf.Abs(Mathf.DeltaAngle(cityYaw, walkHead.eulerAngles.y) - 45f) < 0.5f && !city.HuntStarted && cityWalker.Steps == 0,
                "Level 2 snap turn: 45 degrees, nobody alerted");
            Vector3 cityStart = walkRig.transform.root.position;
            began = Time.time;
            while (Time.time < began + 1.5f) { Bob(walkHead, (Time.time - began) * 2f); yield return 0f; }
            walkHead.localPosition = new Vector3(0f, 1.68f, 0f);
            yield return 0.5f;
            Check(cityWalker.Steps >= 1 && Vector3.Distance(cityStart, walkRig.transform.root.position) > 0.3f && city.HuntStarted,
                $"Level 2 walk in place: {cityWalker.Steps} steps, alerted {city.HuntStarted}");
        }

        static void CheckSnap()
        {
            bool ready = true;
            System.Func<float, float, bool, int> flick = (x, y, on) => Outlastaphobia.Megalophobia.StickLocomotion.SnapStep(new Vector2(x, y), on, ref ready);
            Check(flick(0.7f, 0f, true) == 0 && flick(0.85f, 0.9f, true) == 0 && flick(0.9f, 0f, true) == 1 && flick(0.9f, 0f, true) == 0
                && flick(0.5f, 0f, true) == 0 && flick(0.9f, 0f, true) == 0 && flick(0f, 0f, true) == 0 && flick(-0.9f, 0f, true) == -1
                && flick(-0.9f, 0f, false) == 0 && ready, "snap turn input rules");
        }

        static void TouchButton(OVRCameraRig rig, UnityEngine.UI.Button button, bool front)
        {
            Transform b = button.transform;
            Transform hand = rig.leftControllerAnchor;
            hand.rotation = b.rotation;
            hand.position = b.position + b.forward * (front ? -0.04f : 0.03f) - b.forward * 0.05f;
        }

        static void ForceWin()
        {
            var acrophobia = Object.FindAnyObjectByType<Outlastaphobia.Acrophobia.AcrophobiaLevel>();
            if (acrophobia != null) acrophobia.StartCoroutine(WinAcrophobia(acrophobia));
            var city = Object.FindAnyObjectByType<Outlastaphobia.Megalophobia.MegalophobiaLevel>();
            if (city == null) return;
            city.huntSeconds = 0f;
            city.shriekToTurnSeconds = 0f;
            city.alertPauseSeconds = 0f;
            city.caughtHoldSeconds = 0.5f;
            city.sentinel.turnSeconds = 0.5f;
            city.sentinel.grabSeconds = 2f;
            city.maxExploreSeconds = 0.01f;
        }

        static IEnumerator WinAcrophobia(Outlastaphobia.Acrophobia.AcrophobiaLevel level)
        {
            if (level.State == Outlastaphobia.Acrophobia.LevelState.Calibrating)
            {
                level.hoist.rideSeconds = 0.1f;
                level.Begin();
            }
            while (level.State == Outlastaphobia.Acrophobia.LevelState.Calibrating || level.State == Outlastaphobia.Acrophobia.LevelState.Riding)
                yield return null;
            if (level.State != Outlastaphobia.Acrophobia.LevelState.Walking) yield break;
            var rig = Outlastaphobia.Acrophobia.PlayerRigRef.Find(level.headOverride, level.rigRootOverride);
            Vector3 offset = level.goalZone.transform.position - rig.head.position;
            offset.y = 0f;
            rig.root.position += offset;
        }

        static float Height(Transform eyes) => eyes.position.y - eyes.root.position.y;

        static bool Facing(Transform eyes, RigComfort comfort) =>
            Vector3.Angle(Vector3.ProjectOnPlane(eyes.forward, Vector3.up), comfort.facing.forward) < 1f;

        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        static string IntroText(LevelIntro intro)
        {
            string all = "";
            foreach (var t in intro.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                t.ForceMeshUpdate();
                if (t.isTextOverflowing) Check(false, "intro text overflows: " + t.name);
                all += t.text + "\n";
            }
            return all;
        }

        static void Shot(string name)
        {
            var camera = Object.FindAnyObjectByType<OVRCameraRig>().centerEyeAnchor.GetComponent<Camera>();
            var target = new RenderTexture(1200, 1200, 24);
            var before = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1200, 1200, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1200, 1200), 0, 0);
            System.IO.File.WriteAllBytes("Logs/" + name + ".png", image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = before;
        }

        static void ShotIntro(string name)
        {
            var camera = Object.FindAnyObjectByType<OVRCameraRig>().centerEyeAnchor.GetComponent<Camera>();
            var target = new RenderTexture(1000, 1000, 24);
            var before = camera.targetTexture;
            camera.targetTexture = target;
            UnityEngine.Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1000, 1000, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1000, 1000), 0, 0);
            System.IO.File.WriteAllBytes("Logs/" + name + ".png", image.EncodeToPNG());
            int gold = 0;
            foreach (Color32 c in image.GetPixels32())
                if (c.r > 120 && c.r < 200 && c.g > 90 && c.g < 170 && c.b > 40 && c.b < 100) gold++;
            Check(gold > 1000, $"{name} panel is visible ({gold} gold pixels)");
            RenderTexture.active = null;
            camera.targetTexture = before;
        }

        static void ClickStart(LevelIntro intro) => ClickButton(intro.startButton, "Start");

        static void ClickButton(UnityEngine.UI.Button button, string name)
        {
            var target = button.transform;
            var data = new UnityEngine.EventSystems.OVRPointerEventData(UnityEngine.EventSystems.EventSystem.current);
            Vector3 from = Object.FindAnyObjectByType<OVRCameraRig>().centerEyeAnchor.position + Vector3.down * 0.4f;
            data.worldSpaceRay = new Ray(from, target.position - from);
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(data, hits);
            bool hit = button.interactable && hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(target);
            Check(hit, "ray hits " + name);
            if (hit) UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        }

        static bool Glow(string level)
        {
            var entry = Object.FindAnyObjectByType<PaintingEntry>();
            return System.Array.Find(entry.paintings, p => p.sceneName == level).glow.activeSelf;
        }

        static void CheckDirection(OVRCameraRig rig)
        {
            var probe = new GameObject("probe").transform;
            bool ok = true;
            foreach (float pitch in new[] { 0f, 60f, 85f, 89.9f, -85f, -89.9f })
            {
                probe.rotation = Quaternion.Euler(pitch, 40f, 0f);
                ok &= Mathf.Abs(Mathf.DeltaAngle(HubPlayer.HeadYaw(probe, 78f), 40f)) < 1f;
            }
            Object.Destroy(probe.gameObject);
            Check(ok, "head yaw stable looking up and down");
        }

        static void CheckHands(OVRCameraRig rig)
        {
            bool ok = true;
            foreach ((Transform anchor, string side) in new[] { (rig.leftHandAnchor, "HandLeft"), (rig.rightHandAnchor, "HandRight") })
            {
                var h = anchor.GetComponentInChildren<OVRHand>(true);
                if (h == null) { ok = false; continue; }
                var so = new SerializedObject(h);
                var skeleton = new SerializedObject(h.GetComponent<OVRSkeleton>());
                SerializedProperty type = so.FindProperty("HandType");
                SerializedProperty bones = skeleton.FindProperty("_skeletonType");
                SerializedProperty mesh = new SerializedObject(h.GetComponent<OVRMesh>()).FindProperty("_meshType");
                Debug.Log($"PLAYTEST INFO {side}: {type.enumNames[type.enumValueIndex]} / {bones.enumNames[bones.enumValueIndex]} / {mesh.enumNames[mesh.enumValueIndex]} show {h.m_showState}");
                ok &= type.enumNames[type.enumValueIndex] == side && bones.enumNames[bones.enumValueIndex].EndsWith(side)
                    && mesh.enumNames[mesh.enumValueIndex].EndsWith(side) && !skeleton.FindProperty("_updateRootPose").boolValue;
            }
            Check(ok, "tracked hands under both hand anchors");
            bool pads = false;
            foreach (Transform t in Object.FindObjectsByType<Transform>())
                pads |= t.name.StartsWith("TeleportPad (placeholder)");
            Check(!pads, "teleport pads hidden");
        }

        static void Bob(Transform head, float cycles, float z = 0f) =>
            head.localPosition = new Vector3(0f, 1.68f - 0.015f * (1f - Mathf.Cos(cycles * 2f * Mathf.PI)), z);

        static ResultScreen Screen
        {
            get
            {
                var entry = Object.FindAnyObjectByType<PaintingEntry>();
                return entry != null && entry.resultScreen.IsOpen ? entry.resultScreen : null;
            }
        }

        static void CheckScreen(string exhibit, string title, string lead)
        {
            var screen = Screen;
            Check(Level == "MuseumHub" && screen != null && screen.title.text == title && screen.lead.text == lead,
                $"screen '{title}' in {Level}");
            if (screen == null) return;
            var rig = Object.FindAnyObjectByType<OVRCameraRig>();
            CheckInFront(rig, exhibit);
            Vector3 off = screen.transform.position - rig.centerEyeAnchor.position;
            off.y = 0f;
            Check(Mathf.Abs(off.magnitude - 0.6f) < 0.05f, "screen 0.6 m ahead, in reach");
        }

        static void ClickContinue(OVRCameraRig rig)
        {
            var screen = Screen;
            var target = screen.continueButton.transform;
            var data = new UnityEngine.EventSystems.OVRPointerEventData(UnityEngine.EventSystems.EventSystem.current);
            Vector3 from = rig.centerEyeAnchor.position + Vector3.down * 0.4f;
            data.worldSpaceRay = new Ray(from, target.position - from);
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(data, hits);
            bool hit = hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(target);
            Check(hit, "controller ray hits Continue");
            if (hit) UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        }

        static void CheckInFront(OVRCameraRig rig, string exhibit)
        {
            Transform c = Canvas(exhibit).transform;
            Transform head = rig.centerEyeAnchor;
            Vector3 off = head.position - c.position;
            off.y = 0f;
            Vector3 look = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            Check(Mathf.Abs(off.magnitude - 1.75f) < 0.1f && Vector3.Angle(look, c.forward) < 5f && Vector3.Angle(-off, c.forward) < 5f,
                $"returned in front of {exhibit}: dist {off.magnitude:F2}, head {head.position}");
        }

        static Renderer Canvas(string exhibit) => GameObject.Find(exhibit).transform.Find("Canvas").GetComponent<Renderer>();
    }
}
