# Level 1: Acrophobia (fear of heights)

A construction hoist carries you up the outside of an unfinished tower. At level 57 the landing
bridge is missing: one scaffold plank crosses the gap, 200 m above the street. Walk across to the
beacon on the far side.

![The hoist gate opens onto the plank](Docs~/gate-opens.jpg)

![Looking down from the plank](Docs~/looking-down.jpg)

![The street at the foot of the tower](Docs~/street-level.jpg)

- **Movement:** the left thumbstick, stepping in place, or really walking (the first 3 m). These come
  from the team's shared rig in `Assets/Interaction`.
- **Win:** reach the slab on the far side. The plank is 6 m long and 30 cm wide.
- **Wind:** a gust slides you sideways, at most as far as the plank's edge. It never pushes you off,
  and while it blows the thumbstick cannot carry you off sideways either. Only leaning or stepping
  off with your own body makes you fall.
- **Lose:** press **A**, **B**, **X** or **Y** to give up (this comes from the team's shared intro
  panel in `Assets/Interaction`; without it, hold **B** or **Y** for about a second).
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
stand at one end of your play space, turn until the path fits, then press **Start** on the panel.
The level lines itself up with where you are standing.

**Tip for the demo:** put a real board on the floor (or mark a 30 cm strip with tape) and start
standing at its end, facing along it. The virtual plank will sit on the real one.

## Status (6 Dec)

- Daylight version: photo sky, photographed building fronts, streets with moving traffic, baked
  building shadows, and real-time shadows near the player.
- Played start to finish in the Editor by a scripted test with the project's mobile (Quest)
  quality settings: ride, gusts at the plank's edge, falling and walking back, winning.
- **The daylight version has not been tried on a headset yet.** First things to check there: frame
  rate when looking straight down, and whether the 6 m crossing feels the right length.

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
  Shaders/   8 custom shaders
  Art/       photo textures (CC0), see Art/CREDITS.md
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
| `PlankSway` | Bends and twists the plank under you, dips with each step, plays the creaks |
| `GustPush` | Lets a gust slide the player sideways, but never past the plank's edge |
| `FallingDebris` | Drops a bucket and offcuts off the edge when the plank cracks; they fall for 6 seconds |
| `HeightAmbience` | Wind, city, heartbeat, gusts, controller rumble |
| `GoalBeacon`, `BirdFlock` | The beacon and the birds |
| `ScreenFader`, `HeadMessage`, `CalibrationGuide` | Fade to black, floating text, the glowing path |
| `DesktopWalkRig` | Keyboard and mouse stand-in when no headset is connected |

Custom shaders (`Outlastaphobia/...`): **Photo Sky** (the sky photo, with haze at the horizon),
**City Facade** (buildings: facade photo, baked shadows, sky reflected in the glass), **City Ground**
(streets: road photo, crossings, pavements, trees, parks, car parks and moving cars), **Wire Mesh**
(cage, fence, lattice), **Wind Cloth** (flag, tarp, tape), **Soft Sprite** (cloud wisps, wind
streaks, glows), **Overlay Color** and **Overlay Guide** (things that must show on top of the
black fade).

How the city is drawn cheaply enough for a Quest:

- All buildings are **one mesh** (7 materials), the street level is **one quad**. The cars, trees and
  road markings are computed in the street shader, so there are no objects or scripts for them.
- City shadows are **baked** by the builder into one texture (`CityShadow.exr`). Each texel stores the
  height below which that spot is in shadow, so one texture read shades streets, roofs and walls.
- Only things near the player (hoist, plank, the top slab) use real-time shadows.

Particle systems: cloud wisps and circling birds far below, and wind streaks around the plank that
thicken during a gust.

## Tuning

On `AcrophobiaLevel`: fall grace time, how far the view drops when you fall, hold-still time,
quit hold time. On `PlankSway`: sag, twist, creak spacing. On `HeightAmbience`: gust interval.

The sun's direction (`SunDirection` at the top of the builder) must stay at the height of the sun
in the sky photo (48 degrees). You can turn it round the compass; the builder turns the sky photo to
match and re-bakes the city shadows.

The plank's size and the head tolerance are constants at the top of
`Editor/AcrophobiaLevelBuilder.cs` (`PlankLength`, `PlankWidth`, `HeadTolerance`). Change them and
rebuild. **For a smaller room, shorten `PlankLength`.**

## Assets used

- **Photo textures:** sky from Poly Haven, building fronts, road, concrete, steel and timber from
  ambientCG. All CC0. The list, with links and what we changed, is in `Art/CREDITS.md`.
- **Sounds:** none from outside. Every sound is synthesised by `AcrophobiaAudioSynth` (regenerate
  with `Tools > Outlastaphobia > Acrophobia > Regenerate Sounds`).
- **Geometry:** Unity primitives and meshes generated by the builder. The player rig and controller
  models are the Meta XR SDK's own prefabs.
