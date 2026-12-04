# Level 2: Megalophobia (fear of very large things)

You stand at the edge of an empty plaza in a city built for giants. All round the plaza a
**Sentinel** crawls over the city: a head with two hands and no body, bigger than the buildings
(about 130 times your height, some 230 m). Its face is almost human, and that is the problem: pale waxy
skin, lidless eyes a little too big and too far apart with tiny pupils, a smile far too wide that shows
every tooth while the eyes do not smile at all, a jaw that drops like a puppet's, long thin fingers
with long nails.

It never stops looking down into the streets. Its chin rests on the rooftops and its hands grip the
roofs; it moves hand over hand (every hand coming down is a thud you hear and feel), rises up over the
roofs now and then to survey the city, and jerks its head from street to street. It never goes far:
it **prowls round you**, on the rooftops at the edge of the plaza, 70–200 m away, in front of you, at
your side, sometimes right behind you, and it follows you if you walk off. Every so often it **stares straight at you**: the head turns and tilts, the lips part,
the eyes lock on and follow you for a moment after it looks away. It groans, breathes slowly and
heavily, clicks its teeth. Its idle hands drum their fingertips on a roof, sweep slowly across the
rooftops (with a grinding scrape) or poke a finger down into a street.

**Outlast it until the countdown runs out.** You may walk about (slowly). Six pigeons are spread over
the plaza, on benches, planters, a bin, a bollard, lamp heads or pecking on the paving, never within
10 m of where you start. Move quickly near any of them (a fast step, a quick hand) or come right up to
one, and it shrieks and bursts into the air (the rest of the flock takes off with it). The
Sentinel stops, turns towards you and comes, hand over hand and faster, growing as it closes in (to
150 times your height), until it sinks into the plaza in front of you and its face fills the sky, jaw
hanging open. Then the grab: the face leans down over you, one palm comes over the top and blots out
the sky, the other closes in from the front, the fingers curl, and everything goes black.

![Street view at the start](Docs~/street-view.jpg)

There is no panel or HUD. The rules, warnings (*"Careful... a pigeon"*, *"It is looking at you..."*)
and the time left (every half minute, then the last ten seconds) come up as big subtitles for a few
seconds and fade away. When time is up, or when it catches you, the result appears as large text in
the middle of the view.

![A subtitle](Docs~/subtitle.jpg)

![Time's up](Docs~/result-text.jpg)

![The Sentinel between the buildings, seen from the street](Docs~/sentinel-far.jpg)

![It stops and stares at you, head tilted (zoomed in)](Docs~/sentinel-stare.jpg)

![Its head and hands resting on the rooftops](Docs~/sentinel-rooftops.jpg)

![A hand gripping a roof](Docs~/hand-on-roof.jpg)

![Arrived: its face fills the sky](Docs~/sentinel-arrived.jpg)

![Its face up close](Docs~/face-close.jpg)

![The grab: the face leans in, a palm over the top](Docs~/grab-face.jpg)

- **Movement:** walk on foot (room scale) or with the **left stick** (push gently to creep; right stick
  snap-turns). Kept inside the plaza. Locked from the moment a pigeon flies.
- **Win (default):** outlast the countdown (2 minutes) without startling a pigeon.
- **Caught (default):** you lose this attempt. Press **A** / trigger to try again: you are put back at
  the start and the pigeons land on different perches.
- **Leave:** hold **B** or **Y** for about a second, at any time.
- **Rule switches:**
  - **Caught Counts As Win** makes being caught count as facing the fear (a win). The team still has to
    decide which rule the final game uses (see *Open questions*).
  - **Any Movement Alerts** brings back the original rule: stand completely still; any movement of the
    head or hands gives you away (walking is then off).

## Try it

1. Open `Assets/Scenes/Megalophobia.unity` and press **Play**.
2. No headset? It runs with keyboard and mouse (the Acrophobia level's desktop rig):
   `WASD` walks (hold `Shift` to creep past the pigeon), hold right mouse to look around, `Space`
   confirm, hold `Esc` to leave. Press **`H`** to pretend you moved a hand quickly.
3. To play it on a Quest, add the scene to the build with
   **Tools > Outlastaphobia > Megalophobia > Add Level To Build Settings**.
   (Not done yet in this branch, because it changes `ProjectSettings/EditorBuildSettings.asset`.)

**Meta XR Simulator:** activate it (**Window › Meta › Meta XR Simulator › Activate** or the toolbar
button) and press Play. When a headset or the simulator is running, `XRHeadsetHandover` switches the
keyboard preview off and lets the headset drive the head (the reused `DesktopWalkRig` checks for a
headset too early in the Editor and would otherwise freeze the view). Deactivate the simulator to get
the keyboard preview back.

The player needs only enough room to stand. The play space is lined up with the start point while the
screen is black (at the beginning and before each retry). Otherwise the level never moves it; only the
player's own stick walking (`StickLocomotion`) does, and only during the countdown.

### What startles the pigeon

The level measures how fast the head moves through the world (walking on foot and with the stick both
count), averaged over a quarter of a second, and how fast the controllers move (`MotionDetector`).

| | Default | Field (on `MegalophobiaLevel`) |
|---|---|---|
| Too close, however slowly | 1.3 m | `birdPanicRadius` |
| Speed matters inside | 5.5 m | `birdAlarmRadius` |
| Head (walking) faster than | 0.75 m/s | `birdStartleSpeed` |
| A hand faster than | 1.1 m/s | `birdHandStartleSpeed` |
| ...for at least | 0.25 s | `birdSustainSeconds` |
| Ignored at the start of each attempt | 3 s | `motionGraceSeconds` |
| Tracking jumps (over 1 m in a frame) | ignored | |

These apply to the nearest pigeon. Far from the pigeons anything goes. As you come closer to one it
gets nervous: it stops pecking, crouches, jerks its head about and twitches its wings; the edges of the
view darken and a subtitle warns *"Careful... a pigeon"* / *"The pigeon is about to fly!"*. Creeping
past at a slow walk is fine. Each attempt the pigeons land on perches picked at random from 34 spots
all round the start (in front, at the sides and behind), at least 10 m from it
(`StartleBird.minDistance`) and, where possible, 8 m apart (`StartleBird.spacing`).

With **Any Movement Alerts** on, the original speed thresholds on `MotionDetector` apply instead
(head 0.3 m/s, hands 0.5 m/s, for 0.2 s; head turns and tracking glitches ignored).

## Status (3 Dec)

- The whole loop plays in the Editor with the desktop preview: intro → countdown → walk about → startle
  the pigeon → Sentinel turns, comes down and grows → grab → black → result → retry (back at the start,
  new perch); outlasting it wins; holding B/Y (Esc) leaves.
- **Automated playtest:** **Tools > Outlastaphobia > Megalophobia > Run Automated Playtest** plays six
  scenarios at 3x speed: default rules (walking far from the pigeon, creeping up to it, a quick step and a
  quick hand near it, retry), the Sentinel's stare, eyes and hand gestures, caught-counts-as-win (coming
  right up to the pigeon), the original any-movement rule, quit during the countdown, and leaving after
  being caught. 76 checks, all passing. No errors from the level are logged.
- **Shaders:** **Tools > Outlastaphobia > Megalophobia > Check Shaders For Android** compiles every
  shader the level uses for Android (Vulkan and GLES3) with each material's keywords. 128 programs, 0
  errors.
- **The Sentinel model** is about 217k triangles (head 60k, teeth, jaw, eyes, two hands with 15 jointed
  finger segments each), one material for skin and one for the eyes.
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
    Sentinel.cs              rooftop crawl, survey, glances, stares, eyes, jaw, voice, hand gestures,
                             turn, approach + growth, grab; Footstep event per hand landing / tap
    SentinelHand.cs          three-joint finger curl, per-finger offsets and twitching
    StickLocomotion.cs       left-stick walking / right-stick snap turn on a headset
    CityHeightField.cs       rooftop height grid the builder fills in; keeps the head and hands on top
    StartleBird.cs           a pigeon (random perch, idle, nervous, shriek, fly off, reset)
    HeadCaption.cs           big subtitle / centre text with no panel, fades in and out
    MegalophobiaAmbience.cs  sound mix (drone, wind, hum, heartbeat, one-shots)
    QuakeFeedback.cs         heavy step -> rumble, vignette pulse, rocking props, dust
    ShakeProp.cs             damped rocking of a lamp or a hanging sign
    EdgeVignette.cs          darkens the edges of the view (instead of camera shake)
    DesktopMotionDebug.cs    H key = fake hand movement in the desktop preview
    XRHeadsetHandover.cs     hands the head to a headset / the XR Simulator in the Editor
  Editor/    tools (namespace Outlastaphobia.Megalophobia.EditorTools)
    MegalophobiaLevelBuilder*.cs   builds the whole scene (menu: Build Megalophobia Level)
    SentinelSculpt.cs              sculpts the Sentinel's face, jaw, teeth, eyes and hands (signed
                                   distance fields meshed with surface nets, colour and shading baked in)
    MegalophobiaAudioSynth.cs      synthesises the level's sounds (menu: Regenerate Sounds)
    MegalophobiaPlaytest.cs        automated play-through (menu: Run Automated Playtest)
    MegalophobiaShaderCheck.cs     Android shader compile check
    MegalophobiaPreviewCapture.cs  renders the images in Docs~
  Shaders/   OverlayVignette.shader ("Outlastaphobia/Overlay Vignette")
             GiantSkin.shader ("Outlastaphobia/Giant Skin": waxy, backlit skin from vertex colours)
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
  - the pigeon: `birdPanicRadius`, `birdAlarmRadius`, `birdStartleSpeed`, `birdHandStartleSpeed`,
    `birdSustainSeconds`
  - `anyMovementAlerts` (off)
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
- **Level Logic › MotionDetector:** the any-movement thresholds, and `watchHands`.
- **Level Logic › StickLocomotion:** `maxSpeed` (1.4 m/s), `deadZone`, `acceleration`, `snapTurn`,
  `snapAngle`, the plaza bounds.
- **Sentinel:**
  - `patrolHeightMultiplier` (130x) and `finalHeightMultiplier` (150x)
  - `headClearance` and `headFootprint` (how the head sits on the roofs; it never goes into a building)
  - `patrolLookDownAngle` (24°), `lookAroundAngle`, `glanceInterval` (the jerky head turns)
  - prowling round the player: `orbitCentre` (the start point; it follows the player's head once the
    countdown starts), `orbitRadius` (70–140 m, further where the plaza is in the way), `orbitStep`
    (40–110° per move), `orbitFrontBias`, `keepOutMin`/`keepOutMax` (the open plaza its head stays off),
    `waypointPause` (11 s at each stop)
  - looming: `surveyRise`, `surveyRiseSeconds`, `surveyLookDown` (rising over the roofs at each stop)
  - staring: `stareInterval` (12–22 s), `stareDuration`, `stareTilt`, `eyeLingerSeconds`, `maxEyeAngle`
  - jaw: `jawStareAngle`, `jawApproachAngle`, `jawGrabAngle`
  - gestures: `gestureInterval` (5–10 s), `drumStrength`
  - voice: `groanInterval` (and the clips)
  - eyes: `calmEyeColor`, `alertEyeColor`
  - `growthExponent` (how late the growth happens)
  - `approachSeconds` (12), `stopDistance` and `arrivalDirection` (where it comes to rest)
  - hands: `handSideOffset`, `handStepDistance`, `handStepSeconds`, `handLift`, `handSearchRadius`,
    `patrolStepStrength`
  - grab: `grabSeconds` (6.5), `grabFaceForward`, `grabFaceUp`, `palmAboveGap`, `palmFrontGap`
  - `turnSeconds`
  - `patrolSpeed`
  - waypoints (only used if `orbitCentre` is empty)
- **Level Logic › QuakeFeedback:**
  - `hapticStrength`
  - `vignetteStrength`
  - `propThreshold`
  - `dustAtFullStrength`
- **Level Logic › EdgeVignette:** `pulseDecay`, `baselineSpeed`. The look is set by the `Overlay_Vignette`
  material (inner/outer radius).
- **Atmosphere › Startle Bird 1–6:** `perches`, `minDistance`, `spacing`, `chirpInterval`, `flySpeed`.
  The number of pigeons is `PigeonCount` in the builder.
- **Level Logic › MegalophobiaLevel:** `subtitleSeconds` (4 s per subtitle), `introSeconds` (title).
- **Level Logic › Centre Text / Subtitles (HeadCaption):** `distance`, `verticalOffset`, `fadeSeconds`;
  the font size is on the Text child.

## Assets used

Nothing third-party. Every model is built by the builder (the props from primitives, the Sentinel
sculpted in code), and every texture and the level's own sounds (including the giant's groans, breath,
teeth clicks and the scrape of its fingers on the roofs) are generated in code.

**Reused from the Acrophobia level, referenced in place, not copied, not modified:**

| What | Used for |
|---|---|
| `ScreenFader` | fade to/from black |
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
- URP *Lit* for the props and the bird

## Needs testing on a headset

- **The pigeon:** is the alarm radius readable (do players notice it getting nervous in time), and is
  creeping past it tense without feeling unfair? Knobs: `birdAlarmRadius`, `birdStartleSpeed`,
  `birdPanicRadius`.
- **Stick walking comfort:** speed, the light tunnel vignette while moving, snap turn.
- **Hand tracking:** detection follows the controller anchors. Behaviour with hand tracking instead
  of controllers has not been checked.
- **Comfort:**
  - the edge vignette's strength (it reaches ~0.9 during the last steps)
  - the rumble strength
  - how the final grab feels when the hands close in around the head (camera near plane is 5 cm)
- **Scale:** whether the size (130x crawling on the roofs, 150x on arrival) reads as intended,
  whether players notice it above the skyline without being told to look up, and whether the height
  measurement (eye height + 10 cm) is right for seated players.
- **Performance:** frame rate on Quest with the city mesh, the 217k-triangle Sentinel, fog and the two
  overlays.
- **Sound mix:** levels and 3D falloff of the hum and the steps.
- **The 0.2 s sustain:** whether it hides real movements on a headset's tracking.

## Open questions and unfinished work

- **The win/lose rule needs team confirmation.** The default is "surviving the countdown wins; being
  caught loses and you can retry". The alternative is one tick away (`caughtCountsAsWin`).
- **Not in the build list yet**, and the hub has no door to this level. The menu item is there; run it
  when the team agrees.
- **Greybox art:**
  - the bird and the props are built from primitives (the Sentinel is sculpted)
  - the sounds are synthesised placeholders
- **Editor noise, not caused by this level:**
  - Entering Play mode with a headset connected over Link makes the OpenXR package's build-profile
    hook rewrite `ProjectSettings/BuildProfileUtilityOpenXR.asset`, `ProjectSettings.asset` and
    `Assets/XR/Settings/OpenXR Package Settings.asset`, and log *"OpenXRFeature.enabled cannot be
    changed while OpenXR is running"*. Do not commit those changes by accident.
  - In batch mode, the Meta SDK's telemetry plugin sometimes crashes Unity on exit.
