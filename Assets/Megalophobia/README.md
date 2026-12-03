# Level 2: Megalophobia (fear of very large things)

You stand at the edge of an empty plaza in a city built for giants. Out in the plaza, a **Sentinel**
patrols: a huge head with two floating hands and no body. Already four times your height, it moves
slowly between the buildings. A pigeon sits on the bollard in front of you.

**Stay completely still until the countdown runs out.** If you move your head or your hands, the
pigeon shrieks and bursts into the air. The Sentinel stops, turns towards you and comes. It grows as
it closes in, until it is eight times your height. Then its hands close around you and everything
goes black.

![Street view at the start](Docs~/street-view.jpg)

![The Sentinel patrolling the plaza](Docs~/sentinel-far.jpg)

![Arrived: eight times the player's height](Docs~/sentinel-arrived.jpg)

- **Movement:** none. Head and hands are watched for movement; the camera is never moved by the level.
- **Win (default):** stay still for the whole countdown (45 s).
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
  off → Sentinel turns, approaches and grows → grab → black → result → retry; staying still wins;
  holding B/Y (Esc) leaves.
- **Automated playtest:** **Tools > Outlastaphobia > Megalophobia > Run Automated Playtest** plays four
  scenarios at 3x speed (about 3 minutes): default rules, caught-counts-as-win, quit during the
  countdown, and leaving after being caught. That is 46 checks, all passing. It confirms the growth
  reaches exactly 8x and that the player rig never moves. No errors from the level are logged.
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
    Sentinel.cs              patrol, turn, approach + growth, grab; Footstep event
    SentinelHand.cs          finger curl for the floating hands
    StartleBird.cs           the pigeon on the bollard (idle, shriek, fly off, reset)
    MegalophobiaAmbience.cs  sound mix (drone, wind, hum, heartbeat, one-shots)
    QuakeFeedback.cs         heavy step -> rumble, vignette pulse, rocking props, dust
    ShakeProp.cs             damped rocking of a lamp or a hanging sign
    EdgeVignette.cs          darkens the edges of the view (instead of camera shake)
    DesktopMotionDebug.cs    H key = fake hand movement in the desktop preview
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
  - `endureSeconds` (45)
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
  - `patrolHeightMultiplier` (4x)
  - `finalHeightMultiplier` (8x)
  - `growthExponent` (how late the growth happens)
  - `approachSeconds` (12)
  - `stopDistance`
  - `grabSeconds`
  - `turnSeconds`
  - `patrolSpeed`
  - waypoints
  - step intervals and strength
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
  can they keep still for 45 s without it feeling unfair? The usual knobs are `headSpeedThreshold`,
  `handSpeedThreshold` and `sustainSeconds`.
- **Hand tracking:** detection follows the controller anchors. Behaviour with hand tracking instead
  of controllers has not been checked.
- **Comfort:**
  - the edge vignette's strength (it reaches ~0.9 during the last steps)
  - the rumble strength
  - how the final grab feels when the hands close in around the head (camera near plane is 5 cm)
- **Scale:** whether 4x and 8x of the measured height read as intended, and whether the height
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
