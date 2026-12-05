# Level 1: Acrophobia (fear of heights)

A construction hoist carries you up the outside of an unfinished tower. At level 57 the landing
bridge is missing: one scaffold plank crosses the gap, 200 m above the street. Walk across to the
beacon on the far side.

![The hoist gate opens onto the plank](Docs~/gate-opens.jpg)

![Looking down from the plank](Docs~/looking-down.jpg)

- **Movement:** real walking only. Nothing moves you with a joystick.
- **Win:** reach the slab on the far side.
- **Lose:** hold **B** or **Y** for about a second to give up.
- **Falling:** step off the plank and the view drops briefly, fades to black, and a glowing ring
  shows where to walk back to. Then you try again. Falls are counted.

## Try it

1. Open `Assets/Scenes/Acrophobia.unity` and press **Play**.
2. No headset? It runs with keyboard and mouse:
   `WASD` walk, hold right mouse to look, `Shift` slow, `Space` confirm, hold `Esc` to give up.
3. To play it on a Quest, add the scene to the build with
   **Tools > Outlastaphobia > Acrophobia > Add Level To Build Settings**.

You need about **3 m of clear floor in a straight line** (plus normal elbow room either side).
At the start the screen is black and a glowing path shows exactly how much floor the level needs:
stand at one end of your play space, turn until the path fits, then hold still for 4 seconds (or
press A / trigger). The level lines itself up with where you are standing.

**Tip for the demo:** put a real board on the floor (or mark a 30 cm strip with tape) and start
standing at its end, facing along it. The virtual plank will sit on the real one.

## Status (28 Nov)

- Played start to finish in the Editor with the keyboard-and-mouse preview: calibration, ride,
  crossing, falling and walking back, winning, giving up. Checked with the project's mobile
  (Quest) quality settings.
- Builds for Quest as a single-scene test build: all scripts and all 8 shaders compile for Android.
- **Not yet tried on a real headset.** First things to check there: frame rate, whether the fall
  feels comfortable, and whether `HeadTolerance` (how far your head may lean past the plank)
  feels fair.

## How it connects to the rest of the game

Everything goes through the `AcrophobiaLevel` component on `Acrophobia_Level/Level Logic`.

| What you need | Use |
|---|---|
| Know when the player wins | `onReachedGoal` (UnityEvent) |
| Know when the player gives up | `onPlayerQuit` (UnityEvent) |
| One callback for both, from code | `AcrophobiaLevel.Finished += (level, result) => ...` |
| Numbers for a results screen | `ElapsedSeconds`, `FallCount` |
| Start the ride from your own UI | `Begin()` |
| Your own quit button | `Quit()` (and untick **Handle Quit Input**) |
| Go back to the hub afterwards | **Return Scene Name** (default `MuseumHub`); only used if that scene is in the build list |

Things you will probably want to change when the shared pieces exist:

- **Shared player prefab:** delete `Acrophobia_Player` and drop yours in. The level finds any
  `OVRCameraRig` (or a camera tagged MainCamera) by itself. If it picks the wrong thing, set
  **Head Override** and **Rig Root Override**.
- **Shared success / quit screens:** untick **Show Result Messages** and react to the events.
- **Hub teleports the player in:** tick **Skip Calibration**. The ride then starts immediately and
  the level lines itself up with wherever the player is standing and facing.

## What is in here

```
Assets/Acrophobia/
  Scripts/   level logic (namespace Outlastaphobia.Acrophobia)
  Shaders/   8 custom shaders, all procedural
  Editor/    the scene builder and the sound generator
Assets/Scenes/Acrophobia.unity
Assets/Scenes/Acrophobia/   generated materials, textures, meshes and sounds
```

The scene is **generated**: `Tools > Outlastaphobia > Acrophobia > Build Acrophobia Level` rebuilds
`Acrophobia_Level` and `Acrophobia_Player` from scratch (other objects in the scene are left
alone). If you hand-edit things under those two objects, a rebuild will overwrite them, so either
change the builder or put your additions outside them.

Main scripts:

| Script | Job |
|---|---|
| `AcrophobiaLevel` | The level's state machine: calibrate, ride, walk, fall, win, quit |
| `WalkZone` | A rectangle of solid ground. Head above none of them = fell off |
| `HoistElevator` | The ride up and the gate |
| `PlankSway` | Bends and twists the plank under you, plays the creaks |
| `HeightAmbience` | Wind, city, heartbeat, gusts, controller rumble |
| `GoalBeacon`, `BirdFlock` | The beacon and the birds |
| `ScreenFader`, `HeadMessage`, `CalibrationGuide` | Fade to black, floating text, the glowing path |
| `DesktopWalkRig` | Keyboard and mouse stand-in when no headset is connected |

Custom shaders (`Outlastaphobia/...`): **Dusk Sky** (sky, sun, clouds, stars), **City Building**
(lit windows), **City Ground** (streets with moving car lights), **Wire Mesh** (cage, fence,
lattice), **Wind Cloth** (flag, tarp, tape), **Soft Sprite** (mist, wind streaks, light glows),
**Overlay Color** and **Overlay Guide** (things that must show on top of the black fade).

Particle systems: drifting mist far below, and wind streaks around the plank that thicken during
a gust.

## Tuning

On `AcrophobiaLevel`: fall grace time, how far the view drops when you fall, hold-still time,
quit hold time. On `PlankSway`: sag, twist, creak spacing. On `HeightAmbience`: gust interval.

The sun casts no real-time shadows on purpose: it sits 9 degrees above the horizon, and at that
angle the mobile shadow map covers every lit surface in stripes.

The plank's size and the head tolerance are constants at the top of
`Editor/AcrophobiaLevelBuilder.cs` (`PlankLength`, `PlankWidth`, `HeadTolerance`). Change them and
rebuild. **For a smaller room, shorten `PlankLength`.**

## Assets used

None from outside the project. All geometry is Unity primitives or meshes generated by the builder,
all textures are generated, and every sound is synthesised by `AcrophobiaAudioSynth` (regenerate
with `Tools > Outlastaphobia > Acrophobia > Regenerate Sounds`). The player rig and controller
models are the Meta XR SDK's own prefabs.
