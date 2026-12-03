# Level 2: Megalophobia (fear of very large things)

You stand at the edge of an empty plaza in a city built for giants. Beyond the plaza a
**Sentinel** crawls over the city: a head with two hands and no body, bigger than the buildings
(about 130 times your height, some 230 m). Its chin rests on the rooftops and its hands grip the roofs
beside it; it moves hand over hand, and every time a hand comes down on a roof you hear and feel the
thud. It peers down into the streets. A pigeon sits on the bollard in front of you.

**Stay completely still until the countdown runs out.** If you move your head or your hands, the
pigeon shrieks and bursts into the air. The Sentinel stops, turns towards you and comes, hand over hand
and faster, growing as it closes in (to 150 times your height), until it sinks into the plaza in front
of you and its face, with two glowing eyes, fills the sky. Then the grab: the face leans down over
you, one palm comes over the top and blots out the sky, the other closes in from the front, the
fingers curl, and everything goes black.

![Street view at the start](Docs~/street-view.jpg)

![The Sentinel between the buildings, seen from the street](Docs~/sentinel-far.jpg)

![Its head and hands resting on the rooftops](Docs~/sentinel-rooftops.jpg)

![Arrived: its face fills the sky](Docs~/sentinel-arrived.jpg)

![The grab: the face leans in, a palm over the top](Docs~/grab-face.jpg)

- **Movement:** none. Head and hands are watched for movement; the camera is never moved by the level.
- **Win (default):** stay still for the whole countdown (2 minutes).
- **Caught (default):** you lose this attempt. Press **A** / trigger to try again.
- **Leave:** hold **B** or **Y** for about a second, at any time.
- **Rule switch:** tick **Caught Counts As Win** to make being caught count as facing the fear (a win).
  The team still has to decide which rule the final game uses (see *Open questions*).

## Try it

1. Open `Assets/Scenes/Megalophobia.unity` and press **Play**.
2. No headset? It runs with keyboard and mouse (the Acrophobia level's desktop rig):
   `WASD` moves your head (that counts as moving!), hold right mouse to look around, `Space` confirm,
   hold `Esc` to leave. Press **`H`** to pretend you moved a hand.
3. To play it on a Quest, add the scene to the build with
   **Tools > Outlastaphobia > Megalophobia > Add Level To Build Settings**.
   (Not done yet in this branch, because it changes `ProjectSettings/EditorBuildSettings.asset`.)

**Meta XR Simulator:** activate it (**Window › Meta › Meta XR Simulator › Activate** or the toolbar
button) and press Play. When a headset or the simulator is running, `XRHeadsetHandover` switches the
keyboard preview off and lets the headset drive the head (the reused `DesktopWalkRig` checks for a
headset too early in the Editor and would otherwise freeze the view). Deactivate the simulator to get
the keyboard preview back.

The player needs only enough room to stand. The play space is lined up with the start point once at the
beginning, while the screen is still black, and never moved after that.

### What counts as moving

Detection is speed-based (`MotionDetector`). It watches the head and both controllers in tracking
space, so the level itself can never set it off.

| | Default | Field |
|---|---|---|
| Head moves faster than | 0.3 m/s | `headSpeedThreshold` |
| A hand moves faster than | 0.5 m/s | `handSpeedThreshold` |
| ...for at least | 0.2 s | `sustainSeconds` |
| Ignored at the start of each attempt | 3 s | `motionGraceSeconds` (on the level) |
| Turning the head | not counted | `headTurnThreshold` (deg/s, 0 = off) |
| Tracking glitches (jumps faster than) | 8 m/s ignored | `maxPlausibleSpeed` |

Normal breathing and sway, looking around, small hand drift, a single jerk shorter than 0.2 s and
tracking jumps are all ignored. A real step, a reach or a quick hand movement is caught. The edges of
the view start to darken, and the countdown text says *"Too much movement!"*, when the player is close
to the limit.

## Status (3 Dec)

- The whole loop plays in the Editor with the desktop preview: intro → countdown → move → bird flies
  off → Sentinel turns, comes down and grows → grab → black → result → retry; staying still wins;
  holding B/Y (Esc) leaves.
- **Automated playtest:** **Tools > Outlastaphobia > Megalophobia > Run Automated Playtest** plays four
  scenarios at 3x speed (about 3 minutes): default rules, caught-counts-as-win, quit during the
  countdown, and leaving after being caught. That is 46 checks, all passing. It confirms the growth
  reaches exactly the final size and that the player rig never moves. No errors from the level are logged.
- **Shaders:** **Tools > Outlastaphobia > Megalophobia > Check Shaders For Android** compiles every
  shader the level uses for Android (Vulkan and GLES3) with each material's keywords. 124 programs, 0
  errors.
- **Not yet tried on a real headset.** See *Needs testing on a headset* below.

## How it connects to the rest of the game

Everything goes through the `MegalophobiaLevel` component on `Megalophobia_Level/Level Logic`
(namespace `Outlastaphobia.Megalophobia`).

| What you need | Use |
|---|---|
| Know when the player survives the countdown | `onSurvived` (UnityEvent) |
| Know when the player is caught | `onCaught` (UnityEvent). Raised on every catch, whichever rule is on |
| Know when the player leaves | `onPlayerQuit` (UnityEvent) |
| Other moments | `onLevelStarted` (countdown starts), `onAlerted` (the bird gave the player away) |
| One callback for the end, from code | `MegalophobiaLevel.Finished += (level, result) => ...`, raised once per play |
| How it ended | `Result`: `Win`, `Lose` or `Quit` (`None` while playing) |
| Numbers for a results screen | `ElapsedSeconds` (time spent in attempts), `AlertCount`, `AttemptCount` |
| Where the level is | `State` (`Intro`, `Endure`, `Alert`, `Approach`, `Grab`, `Lost`, `Won`, `Quit`), `RemainingSeconds` |
| Your own retry / quit buttons | `Retry()`, `Quit()` (and untick **Handle Quit Input**) |
| Go back to the hub afterwards | **Return Scene Name** (default `MuseumHub`); only used if that scene is in the build list |

When `Finished` is raised:

- after winning (`Win`)
- after being caught with **Caught Counts As Win** on (`Win`)
- after leaving (`Quit`, or `Lose` when the player leaves from the "caught" screen)

With the default rule, being caught does **not** raise `Finished`, because the player can still try
again.

Things you will probably want to change when the shared pieces exist:

- **Shared player prefab:** delete `Megalophobia_Player` and drop yours in. The level finds any
  `OVRCameraRig` (or a camera tagged MainCamera) through `PlayerRigRef`. If it picks the wrong thing,
  set **Head Override** and **Rig Root Override** on the level, and the matching overrides on
  `MotionDetector`.
- **Shared success / quit screens:** untick **Show Result Messages** and react to the events.
- **Hub already explained the level:** tick **Skip Intro**.

## What is in here

```
Assets/Megalophobia/
  Scripts/   runtime (namespace Outlastaphobia.Megalophobia)
    MegalophobiaLevel.cs     state machine, rules, events, results, retry/quit
    MotionDetector.cs        head/hand speed detection with grace time and glitch filter
    Sentinel.cs              rooftop crawl, turn, approach + growth, grab; Footstep event per hand landing
    SentinelHand.cs          finger curl for the hands
    CityHeightField.cs       rooftop height grid the builder fills in; keeps the head and hands on top
    StartleBird.cs           the pigeon on the bollard (idle, shriek, fly off, reset)
    MegalophobiaAmbience.cs  sound mix (drone, wind, hum, heartbeat, one-shots)
    QuakeFeedback.cs         heavy step -> rumble, vignette pulse, rocking props, dust
    ShakeProp.cs             damped rocking of a lamp or a hanging sign
    EdgeVignette.cs          darkens the edges of the view (instead of camera shake)
    DesktopMotionDebug.cs    H key = fake hand movement in the desktop preview
    XRHeadsetHandover.cs     hands the head to a headset / the XR Simulator in the Editor
  Editor/    tools (namespace Outlastaphobia.Megalophobia.EditorTools)
    MegalophobiaLevelBuilder*.cs   builds the whole scene (menu: Build Megalophobia Level)
    MegalophobiaAudioSynth.cs      synthesises the level's sounds (menu: Regenerate Sounds)
    MegalophobiaPlaytest.cs        automated play-through (menu: Run Automated Playtest)
    MegalophobiaShaderCheck.cs     Android shader compile check
    MegalophobiaPreviewCapture.cs  renders the images in Docs~
  Shaders/   OverlayVignette.shader ("Outlastaphobia/Overlay Vignette")
  Docs~/     images for this README (ignored by Unity)
Assets/Scenes/Megalophobia.unity      the generated scene
Assets/Scenes/Megalophobia/           generated materials, textures, meshes and sounds
```

The scene is generated. **Tools > Outlastaphobia > Megalophobia > Build Megalophobia Level** rebuilds
only `Megalophobia_Level` and `Megalophobia_Player`; anything else you add to the scene is kept.

## Tuning

Everything is a field in the Inspector.

- **Level Logic › MegalophobiaLevel:**
  - `endureSeconds` (120)
  - `motionGraceSeconds` (3)
  - intro length
  - `shriekToTurnSeconds`
  - `alertPauseSeconds`
  - `grabFadeStart`
  - `caughtHoldSeconds`
  - `caughtCountsAsWin`
  - `playerHeightOverride` (0 = measure from the headset: eye height + 10 cm)
  - `returnSceneName`
  - `returnDelaySeconds`
  - `quitHoldSeconds`
- **Level Logic › MotionDetector:** the thresholds in the table above, and `watchHands`.
- **Sentinel:**
  - `patrolHeightMultiplier` (130x) and `finalHeightMultiplier` (150x)
  - `headClearance` and `headFootprint` (how the head sits on the roofs; it never goes into a building)
  - `patrolLookDownAngle` (28°)
  - `growthExponent` (how late the growth happens)
  - `approachSeconds` (12), `stopDistance` and `arrivalDirection` (where it comes to rest)
  - hands: `handSideOffset`, `handStepDistance`, `handStepSeconds`, `handLift`, `handSearchRadius`,
    `patrolStepStrength`
  - grab: `grabSeconds` (6.5), `grabFaceForward`, `grabFaceUp`, `palmAboveGap`, `palmFrontGap`
  - `turnSeconds`
  - `patrolSpeed`
  - waypoints
- **Level Logic › QuakeFeedback:**
  - `hapticStrength`
  - `vignetteStrength`
  - `propThreshold`
  - `dustAtFullStrength`
- **Level Logic › EdgeVignette:** `pulseDecay`, `baselineSpeed`. The look is set by the `Overlay_Vignette`
  material (inner/outer radius).
- **Atmosphere › Startle Bird:** `chirpInterval`, `flyDirection`, `flySpeed`.

## Assets used

Nothing third-party. Every model is built from primitives by the builder, and every texture and the
level's own sounds are generated in code.

**Reused from the Acrophobia level, referenced in place, not copied, not modified:**

| What | Used for |
|---|---|
| `ScreenFader` | fade to/from black |
| `HeadMessage` | intro, result and countdown text |
| `PlayerRigRef` | finds and aligns the player rig |
| `AcroInput` | A/trigger confirm, hold B/Y to leave |
| `AcroHaptics` | controller rumble |
| `DesktopWalkRig` | keyboard-and-mouse preview |
| `BirdFlock` | the flock circling overhead |
| Shader `Outlastaphobia/Dusk Sky` | sky |
| Shaders `City Building` and `City Ground` | the giant city and its streets |
| Shader `Soft Sprite` | lamp halos, dust |
| Shader `Overlay Color` | fade, text backdrop |
| Sound `wind_low_loop.wav` | empty-street wind |
| Sound `heartbeat_loop.wav` | heartbeat |
| Sound `wing_flutter.wav` | the pigeon taking off |
| Sound `success_chime.wav` | win |

The sounds are in `Assets/Scenes/Acrophobia/Audio/`.

The scripts live in namespace `Outlastaphobia.Acrophobia` and the default assembly, so this level
depends on that folder. If either level changes them, both are affected. Moving them to a shared folder
(e.g. `Assets/Shared/`) is a team decision and has not been done.

**Also used:**

- Meta XR SDK: `OVRCameraRig`, `OVRControllerPrefab`, `OVRInput`
- TextMeshPro: *Distance Field Overlay* shader, default font
- URP *Lit* for the props, the Sentinel and the bird

## Needs testing on a headset

- **Detection thresholds:** do people trip it by accident (breathing, nerves, looking around), and
  can they keep still for 2 minutes without it feeling unfair? The usual knobs are `headSpeedThreshold`,
  `handSpeedThreshold` and `sustainSeconds`.
- **Hand tracking:** detection follows the controller anchors. Behaviour with hand tracking instead
  of controllers has not been checked.
- **Comfort:**
  - the edge vignette's strength (it reaches ~0.9 during the last steps)
  - the rumble strength
  - how the final grab feels when the hands close in around the head (camera near plane is 5 cm)
- **Scale:** whether the size (130x crawling on the roofs, 150x on arrival) reads as intended,
  whether players notice it above the skyline without being told to look up, and whether the height
  measurement (eye height + 10 cm) is right for seated players.
- **Performance:** frame rate on Quest with the city mesh, fog and the two overlays.
- **Sound mix:** levels and 3D falloff of the hum and the steps.
- **The 0.2 s sustain:** whether it hides real movements on a headset's tracking.

## Open questions and unfinished work

- **The win/lose rule needs team confirmation.** The default is "surviving the countdown wins; being
  caught loses and you can retry". The alternative is one tick away (`caughtCountsAsWin`).
- **Not in the build list yet**, and the hub has no door to this level. The menu item is there; run it
  when the team agrees.
- **Greybox art:**
  - the Sentinel, the bird and the props are built from primitives
  - the sounds are synthesised placeholders
- **Editor noise, not caused by this level:**
  - Entering Play mode with a headset connected over Link makes the OpenXR package's build-profile
    hook rewrite `ProjectSettings/BuildProfileUtilityOpenXR.asset`, `ProjectSettings.asset` and
    `Assets/XR/Settings/OpenXR Package Settings.asset`, and log *"OpenXRFeature.enabled cannot be
    changed while OpenXR is running"*. Do not commit those changes by accident.
  - In batch mode, the Meta SDK's telemetry plugin sometimes crashes Unity on exit.
