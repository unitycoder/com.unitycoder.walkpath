# Walk Path for Unity

<img width="1260" height="384" alt="image" src="https://github.com/user-attachments/assets/9752505f-993b-450d-ada9-99e04c3b1480" />

Simple waypoint-based movement for characters, animals, cameras and other GameObjects in Unity. Create walking paths by clicking directly in the Scene view, automatically follow uneven terrain and control movement through Timeline without manually editing splines or animation keyframes.

Designed for cinematic trailers, cutscenes, background characters and scripted movement.

No Cinemachine, Unity Splines or NavMesh required.

## Features

- Click-to-place waypoints directly on terrain and other colliders.
- Automatically smoothed curves or straight path segments.
- Move, insert, delete and reverse waypoints with Undo support.
- Open and closed paths with distance-based movement.
- Constant speed in m/s, km/h or mph.
- Normalized path position from 0 to 1.
- Live Edit Mode position, grounding and locomotion preview while editing waypoints.
- Stop, Loop and Ping Pong end behavior.
- Ground snapping, optional slope alignment and automatic movement rotation.
- Automatic idle, walk and run animations with speed-dependent playback.
- Support for existing Animator Controllers and humanoid or generic animal rigs.
- Custom Timeline track with movement clips, easing, pauses and editor preview.
- Runtime scripting API and full C# source included.

## Installation

### Unity Package Manager

1. Open **Window > Package Manager**.
2. Click **+ > Install package from git URL**.
3. Paste the following URL and click **Install**:

```text
https://github.com/unitycoder/com.unitycoder.walkpath.git
```

Alternatively, add the following dependency to your project's `Packages/manifest.json`:

```json
"com.unitycoder.walkpath": "https://github.com/unitycoder/com.unitycoder.walkpath.git"
```

### Requirements

- Unity 6 (6000.0 or newer; designed for use with Unity 6.7).
- Timeline 1.8.7 or a compatible newer version, resolved automatically by Package Manager.
- Ground colliders for surface-based waypoint placement and grounding.

## Quick Start

1. Select your character or animal and add the **Walk Path Follower** component to its movement root.
2. Click **Create Path From Character** to create a separate path starting at the character's position.
3. In the path Inspector, click **Place Points in Scene**.
4. Click on the terrain to add waypoints. Press **Escape** when finished.
5. Return to the follower and set Movement to **Constant Speed**. Set Speed to `5` and Speed Unit to **Kilometers Per Hour**, for example.
6. Enable **Stay Grounded** and configure the Ground Layers if the character should follow the terrain.
7. Optionally assign walking, idle and running animation clips.
8. Enter Play mode.

Keep the path GameObject separate from the moving character. Multiple followers can share the same path.

## Path Editing

| Action | Control |
| --- | --- |
| Add waypoint | Click in Scene view with Place Points enabled |
| Quick append | Shift-click outside placement mode |
| Insert waypoint | Shift-click during placement mode, after the selected point |
| Move waypoint | Exit placement mode, select a numbered point and drag its position handle |
| Delete waypoint | Select a point and press Delete or click Delete Selected |
| Finish placement | Escape |
| Edit coordinates | Expand Waypoint coordinates in the Inspector |

Choose **Smooth** for automatically generated curves or **Straight** for linear segments. Adjust Corner Smoothness to control the curve shape and enable **Close Path** to connect the last waypoint back to the first.

The Inspector displays the approximate path length in meters. Waypoints are stored in local space, so moving the path GameObject moves the entire path.

Placement uses physics colliders. If placement on colliders is disabled or no collider is hit, the point is placed on a horizontal plane at the last waypoint's height (or the path object's height).

## Movement Modes

| Mode | Description |
| --- | --- |
| Constant Speed | Automatically moves along the path at the specified speed. |
| Normalized Position | Control or animate the position between 0 (start) and 1 (end). |
| Timeline | Control movement with a dedicated Walk Path Track. |

Speed is distance-based rather than dependent on waypoint spacing. Negative speeds support reverse movement. Stop, Loop and Ping Pong determine what happens at the path ends.

### Continuous loops

In the follower inspector, choose Constant Speed and click **Enable Continuous Loop**. This enables **Close Path** on the assigned path and selects **Loop** under **At Path End**. The closing segment is included in the path length; there is no need to duplicate the first waypoint. Use at least three waypoints for a circuit.

You can also configure these settings independently. Loop on an open path jumps back to the start; Close Path with Stop travels one circuit and stops. A shared path's Close Path setting affects all its followers.

### Live Preview in Edit Mode

1. Select the follower, choose Constant Speed or Normalized Position, and enable **Live Preview** below the Position slider.
2. Drag Position to scrub along the path. Grounding and orientation are applied using the same pose calculation as runtime.
3. Enable **Preview Animation** to sample locomotion by distance. Choose Animation Clips mode and assign a non-legacy, in-place walk clip to a character or animal with an Animator. A run clip is selected at higher configured speeds; an idle clip can be shown at zero constant speed. Animator Controller state machines are not evaluated by this preview.
4. Click Edit Path. The preview remains active while editing waypoints, and the path Inspector provides a Position slider and Stop Live Preview button.
5. Turn Live Preview off to restore the original pose, or click **Snap Character to Position** in the follower Inspector to commit the position and rotation with Undo. The normalized Position value remains editable and is saved normally.

Only one follower can be previewed at a time. The preview stops when entering Play Mode, saving or closing a scene, or recompiling scripts. You can also stop it via **Tools > Walk Path > Stop Live Preview**. Stop Timeline/Animation window preview before using Live Preview. For Timeline-driven followers, use Timeline's own preview instead. Live Preview is a scrubbed pose, not automatic walking playback; locomotion sampling selects a single clip rather than the runtime blend.

## Timeline Integration

1. Set the follower's Movement mode to **Timeline**.
2. Open or create a Timeline on a Playable Director.
3. Add a **Walk Path Track**.
4. Drag the character with the Walk Path Follower component into the track binding.
5. Add a **Walk Path Clip** and select it.
6. Set Travel to **From To**, Start Position to `0` and End Position to `1`.
7. Resize the clip to control how long the character takes to complete the path.
8. Enable Timeline Preview and scrub the playhead.

### Clip Modes

| Mode | Description |
| --- | --- |
| From To | Move between two normalized positions, with optional easing and additional laps on closed paths. |
| Constant Speed | Move from a starting position at a specified speed and unit. |
| Hold | Stay at a fixed path position for the duration of the clip. |

For multiple laps in one Timeline clip, enable **Close Path** on the assigned path. Choose **From To**, set Start Position and End Position both to `0`, and set **Additional Laps** to the desired lap count. Alternatively, choose **Constant Speed** with **At Path End = Loop**; the character repeats the path until the clip ends. Additional Laps is ignored on open paths.


For example, a 30-meter path takes 10 seconds at 3 m/s, or 21.6 seconds at 5 km/h.

Positions are evaluated directly from Timeline time, allowing forward and backward scrubbing. Use multiple clips to walk, stop and continue along the same path. Clip gaps hold the previous endpoint. Match the start and end positions of adjacent clips to avoid jumps.

## Character and Animal Animation

### Animation Clips

The simplest option for cinematic sequences. No Animator Controller is required.

1. Set Locomotion to **Animation Clips**.
2. Assign an Animator, or leave it empty for automatic detection.
3. Assign an in-place, non-legacy Walk Clip.
4. Optionally assign Idle and Run clips.
5. Set Walk Reference Speed to the natural movement speed of the walk cycle in m/s (default: `1.4`). Set Run Reference Speed if using a run clip.

Animation playback rate and walk/run blending are adjusted based on movement speed to help reduce foot sliding. Direct clip playback is designed to support Timeline scrubbing. Without an Idle Clip, the walking pose freezes when movement stops.

Use a valid Humanoid Avatar for humanoid animation or matching Generic rigs for animals. Optional Humanoid Foot IK is available, but does not provide custom terrain foot placement.

### Animator Parameters

To use an existing Animator Controller, set Locomotion to **Animator Parameters** and configure a blend tree or transitions using the following default parameters:

| Parameter | Type | Description |
| --- | --- | --- |
| Speed | Float | Movement speed in m/s. |
| Moving | Bool | Whether the follower is moving. |

Parameter names are configurable. Animator Controller transitions are evaluated during Play mode rather than Timeline editor scrubbing.

### Independent Animation

Set Locomotion to **None** to use an independent animation system, an ordinary Timeline Animation Track, or to move objects without animation.

Recommended hierarchy:

```text
CharacterRoot (Walk Path Follower)
    VisualModel (Animator, rig, meshes)
Walk Path (separate GameObject)
```

Use in-place animations and avoid having multiple animation systems or root motion drive the same movement root. The plugin disables root motion while it controls the Animator.

## Grounding

Enable **Stay Grounded** to follow terrain and other surfaces using downward raycasts.

| Setting | Description |
| --- | --- |
| Ground Layers | Layers considered valid ground. |
| Ground Offset | Height offset for models with different pivot positions. |
| Probe Height / Depth | Vertical raycast range. |
| Align To Ground | Align the movement root with the surface normal. |
| Face Movement | Rotate the follower towards its movement direction. |
| Rotation Offset | Correct the orientation of models facing a different local axis. |

For upright humans, normally leave Align To Ground disabled. For four-legged animals, enabling it can help them follow slopes.

If no ground is detected, the follower uses the original path height. Grounding adjusts the movement root rather than individual feet.

## Scripting API

```csharp
using UnityEngine;
using UnityCoder.WalkPath;

public class WalkPathExample : MonoBehaviour
{
    public WalkPathFollower follower;

    void Start()
    {
        follower.movement = MovementMode.ConstantSpeed;
        follower.speed = 5f;
        follower.speedUnit = SpeedUnit.KilometersPerHour;
        follower.Play();
    }
}
```

Set a normalized position manually:

```csharp
follower.movement = MovementMode.NormalizedPosition;
follower.SetPosition(0.5f);
```

Playback controls:

```csharp
follower.Play();
follower.Pause();
follower.Restart();
```

Create paths programmatically using a `WalkPath` reference:

```csharp
path.ClearPoints();
path.AddPoint(new Vector3(0, 0, 0));
path.AddPoint(new Vector3(10, 0, 5));
path.AddPoint(new Vector3(20, 0, 15));
```

Additional path API: `InsertPoint`, `SetPoint`, `RemovePoint`, `ReversePoints`, `EvaluatePosition`, `EvaluateDistance`, `EvaluateTangent` and `Length`. Point arguments and evaluation results use world-space coordinates.

## Limitations

- No automatic obstacle avoidance, stair navigation or per-foot terrain IK.
- The movement root is positioned directly; avoid competing physics or movement scripts.
- Speed is calculated along the authored 3D path, not the final ground-projected surface.
- Timeline clip overlap blending, clip-in and time scaling are not supported.
- Unity compilation, player builds, and Timeline and Live Preview behavior have not been independently verified in the authoring environment.
