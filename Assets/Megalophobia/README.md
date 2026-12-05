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

**There is no text, no HUD and no countdown on screen.** The view fades in on the plaza. Three pigeons
are pecking right by your feet (1–4 m away, on the bollards, the paving or the shelter bench). The
first quick movement (a step, a quick turn of the head, a quick hand) startles one: it shrieks and
bursts into the air, the others with it. (If you stand perfectly still, one flies off by itself after a
minute.)

**From that moment you have one minute with it.** The Sentinel stops, turns towards you and comes,
hand over hand, growing as it closes in (to 150 times your height). On the way it bends down and
**snatches at you**: a hand rises, slams down just short of you and claws shut on nothing, nearer every
time. You can still walk, slowly (0.7 m/s with the stick), but only inside an invisible wall round the
start (20 × 22 m of open plaza, right under where it comes down), and it follows you: there is no
getting away. Your heartbeat starts slow and faint (about 55 bpm) and ends racing and pounding (about 160 bpm),
with a pulse in the controllers. At the end its face fills the sky, jaw hanging open; the face leans
down over you, one palm comes over the top and blots out the sky, the other closes in from the front,
the fingers curl, and everything goes black. That is the end of the level.

![Street view at the start](Docs~/street-view.jpg)

![The Sentinel between the buildings, seen from the street](Docs~/sentinel-far.jpg)

![It stops and stares at you, head tilted (zoomed in)](Docs~/sentinel-stare.jpg)

![Its head and hands resting on the rooftops](Docs~/sentinel-rooftops.jpg)

![A hand gripping a roof](Docs~/hand-on-roof.jpg)

![Arrived: its face fills the sky](Docs~/sentinel-arrived.jpg)

![Its face up close](Docs~/face-close.jpg)

![The grab: the face leans in, a palm over the top](Docs~/grab-face.jpg)

- **Movement:** walk on foot (room scale) or with the **left stick** (right stick snap-turns). An
  invisible wall (`PlayAreaWall`, x −10…10, z −8…14 round the start) keeps you in the open plaza
  whatever moves you: the stick, the keyboard, or walking in the room (the play space is shifted back). While it hunts you the stick is limited to `huntMaxSpeed` (0.7 m/s); once the grab
  starts you cannot walk.
- **The end:** being caught ends the level (`Result` = `Win`: you faced it). There is no retry.
- **Leave:** hold **B** or **Y** for about a second, at any time (`Result` = `Quit`).
- **Rule switch:** **Any Movement Alerts** brings back the original rule: any movement of the head or
  hands gives you away.

## Try it

1. Open `Assets/Scenes/Megalophobia.unity` and press **Play**.
2. No headset? It runs with keyboard and mouse (the Acrophobia level's desktop rig):
   `WASD` walks (hold `Shift` to creep), hold right mouse to look around, `Space`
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
screen is black at the beginning. Otherwise the level never moves it; only the player's own stick
walking (`StickLocomotion`) does.

### What startles the pigeon

The level measures how fast the head moves through the world (walking on foot and with the stick both
count), averaged over a quarter of a second, and how fast the controllers move (`MotionDetector`).

| | Default | Field (on `MegalophobiaLevel`) |
|---|---|---|
| Too close, however slowly | 0.9 m | `birdPanicRadius` |
| Speed matters inside | 4 m | `birdAlarmRadius` |
| Head (walking) faster than | 0.4 m/s | `birdStartleSpeed` |
| A hand faster than | 0.8 m/s | `birdHandStartleSpeed` |
| ...for at least | 0.15 s | `birdSustainSeconds` |
| Ignored at the start (while the view fades in) | 3 s | `motionGraceSeconds` |
| A pigeon flies off by itself after | 60 s | `maxExploreSeconds` |
| Tracking jumps (over 1 m in a frame) | ignored | |

These apply to the nearest pigeon. Standing still and looking round slowly is fine; a step is not.
The pigeons land on spots picked at random from 11 next to the start
(`StartleBird.minDistance` 1.2 m from it, `spacing` 1.5 m apart).

With **Any Movement Alerts** on, the original speed thresholds on `MotionDetector` apply instead
(head 0.3 m/s, hands 0.5 m/s, for 0.2 s; head turns and tracking glitches ignored).

## Status (3 Dec)

- The whole loop plays in the Editor with the desktop preview: fade in → a step startles a pigeon →
  one minute: Sentinel turns, comes, snatches, grows, heartbeat speeds up → grab → black → end;
  holding B/Y (Esc) leaves.
- **Automated playtest:** **Tools > Outlastaphobia > Megalophobia > Run Automated Playtest** plays five
  scenarios at 3x speed (with a 30 s hunt): standing still then a quick step, the whole hunt while
  walking off (it follows, snatches, the heartbeat speeds up, it lasts exactly Hunt Seconds, no text
  anywhere), the Sentinel's stare, eyes and hand gestures, a pigeon flying off by itself then quitting
  mid-hunt, the original any-movement rule, and quitting before it notices you. 64 checks, all passing.
  No errors from the level are logged.
- **Shaders:** **Tools > Outlastaphobia > Megalophobia > Check Shaders For Android** compiles every
  shader the level uses for Android (Vulkan and GLES3) with each material's keywords. 128 programs, 0
  errors.
- **Nothing goes through anything.** Every frame, after it is posed, the Sentinel checks points on its
  real shapes (the outermost vertices of the face, the jaw, each palm and every finger segment, picked
  once at start) against the city's rooftop heights: the head is lifted out of any roof or the ground,
  a hand that would go into the head is moved out sideways (during the grab the face moves back
  instead), and each hand, fingers and all, is lifted out of roofs and the ground. No physics; a few
  hundred height lookups a frame. Switch: `resolveContacts`; gaps: `handGroundGap`, `handHeadGap`.
  The same real shapes are used beforehand, so little has to be fixed afterwards: the head's resting
  height, where a hand is put down, and a resting hand steps elsewhere before it grows into a building
  beside it. For the grab there has to be room: the face stops further off (`stopDistance` 0.8,
  `grabFaceForward` 0.72) so both hands fit between it and the player, and the plaza runs from
  z −30 to 150 (the city block behind the start and the one beyond the far end are left out), so
  the back of its head and the hand over the player are not over buildings. Not covered: the small
  street furniture (lamps, benches, bollards) is not in the height map, so a hand can pass a lamp post.
- **The Sentinel model** is about 217k triangles (head 60k, teeth, jaw, eyes, two hands with 15 jointed
  finger segments each), one material for skin and one for the eyes.
- **Not yet tried on a real headset.** See *Needs testing on a headset* below.

## How it connects to the rest of the game

Everything goes through the `MegalophobiaLevel` component on `Megalophobia_Level/Level Logic`
(namespace `Outlastaphobia.Megalophobia`).

| What you need | Use |
|---|---|
| Know when the player is caught (the end) | `onCaught` (UnityEvent) |
| Know when the player leaves | `onPlayerQuit` (UnityEvent) |
| Other moments | `onLevelStarted` (the plaza fades in), `onAlerted` (a pigeon gave the player away: the minute starts) |
| One callback for the end, from code | `MegalophobiaLevel.Finished += (level, result) => ...`, raised once per play |
| How it ended | `Result`: `Win` (caught: faced it) or `Quit` (`None` while playing) |
| Numbers | `ExploreSeconds` (before it noticed), `HuntElapsedSeconds`, `HuntRemainingSeconds`, `Hunt01` |
| Where the level is | `State` (`Intro`, `Endure`, `Alert`, `Approach`, `Grab`, `Lost`, `Won`, `Quit`), `RemainingSeconds` |
| Your own quit button | `Quit()` (and untick **Handle Quit Input**) |
| Go back to the hub afterwards | **Return Scene Name** (default `MuseumHub`); only used if that scene is in the build list |

When `Finished` is raised:

- after being caught, once the screen is black (`Win`)
- after leaving (`Quit`)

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
    MegalophobiaLevel.cs     state machine, rules, the two-minute hunt, events, quit
    MotionDetector.cs        head/hand speed detection with grace time and glitch filter
    Sentinel.cs              rooftop crawl, survey, glances, stares, eyes, jaw, voice, hand gestures,
                             turn, approach + growth, grab; Footstep event per hand landing / tap
    SentinelHand.cs          three-joint finger curl, per-finger offsets and twitching
    StickLocomotion.cs       left-stick walking / right-stick snap turn on a headset
    CityHeightField.cs       rooftop height grid the builder fills in; keeps the head and hands on top
    StartleBird.cs           a pigeon (random perch, idle, nervous, shriek, fly off, reset)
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
  - `huntSeconds` (60: from the shriek until the hands have closed), `huntMaxSpeed` (0.7 m/s)
  - `motionGraceSeconds` (3), `maxExploreSeconds` (60)
  - the pigeon: `birdPanicRadius`, `birdAlarmRadius`, `birdStartleSpeed`, `birdHandStartleSpeed`,
    `birdSustainSeconds`
  - `anyMovementAlerts` (off)
  - `introSeconds` (black before the fade-in)
  - `shriekToTurnSeconds`
  - `alertPauseSeconds`
  - `grabFadeStart`
  - `caughtHoldSeconds`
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
    plaza has faded in), `orbitRadius` (70–140 m, further where the plaza is in the way), `orbitStep`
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
- **Atmosphere › Startle Bird 1–3:** `perches`, `minDistance`, `spacing`, `chirpInterval`, `flySpeed`.
  The number of pigeons is `PigeonCount` in the builder.
- **Atmosphere › Audio › MegalophobiaAmbience:** the heartbeat: `heartRate` (52–165 bpm),
  `heartVolume`, `heartHapticsFrom`.
- **Sentinel › snatching during the approach:** `snatchInterval` (10 s early, 4 s late), `snatchFrom`,
  `snatchMiss` (fingertips land 30 m short at first, 3 m at the end). `approachSeconds` is set by the
  level from `huntSeconds`.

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
| Shader `Overlay Color` | fade |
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

- **The ending needs team confirmation.** Being caught always ends the level and counts as `Win`
  (the player faced it for a minute); there is no way to escape and no retry.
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
