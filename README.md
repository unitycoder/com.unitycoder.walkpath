# Walk Path for Unity

Simple waypoint-based movement for characters, animals, cameras and cinematic objects. Designed for Unity 6, including 6000.7 (Unity 6.7). No Cinemachine, Splines or NavMesh required. Timeline 1.8.7 or newer is the only package dependency.

## Installation

- Extract the ZIP and copy the `com.unitycoder.walkpath` folder into your project's `Packages` folder; or
- In Package Manager, select `+ > Install package from disk` and choose the extracted `package.json`; or
- Use `+ > Install package from tarball` with the supplied `.tgz`.

Unity resolves the Timeline dependency automatically. Runtime and Editor assemblies are separated. All C# source is included.

## Quick start

1. Select the character or animal's movement root and add **Walk Path Follower**.
2. Click **Create Path From Character**. A separate path is created with the first point at the character's position.
3. Click **Place Points in Scene** in the path Inspector and click on the terrain or other colliders to place additional points. Press Escape to finish.
4. Return to the character. Set movement to **Constant Speed**, set speed to 5 and speed unit to **Kilometers Per Hour**.
5. Enable **Stay Grounded** and select the ground layers. Keep the character's movement root at foot level or adjust Ground Offset.
6. Configure Animation as described below, then enter Play mode.

Do not parent the path under the moving character. A path may be shared by multiple followers.

### Path editor

| Action | Control |
| --- | --- |
| Append points | Click in Scene view with Place Points enabled |
| Quick append | Shift-click when placement mode is off |
| Insert point | Shift-click during placement mode, after the selected point |
| Select/move | Finish placing, click a numbered point, then drag the position handle |
| Delete | Select a point and press Delete or use Delete Selected |
| Finish | Escape |
| Edit numerically | Expand Waypoint coordinates (world-space values) |

Use Smooth for automatically generated Hermite curves, or Straight for linear segments. Corner Smoothness adjusts tangent strength; Samples Per Segment adjusts the precision of the distance lookup. Closed connects the final point back to the first. The Inspector displays the approximate 3D length in meters. Waypoints are serialized in local space, so moving the path object also moves the whole path.

When Place on Colliders is disabled, or the placement ray misses, clicks intersect a horizontal plane at the last waypoint's height (or the path object's height). Use Alt-drag or middle mouse to navigate while placing. Placement uses physics colliders, not rendered mesh geometry.

## Timeline: cinematic movement

1. Set the follower's Movement to **Timeline**.
2. Create or open a Timeline asset on a Playable Director.
3. In Timeline, add **Walk Path Track** (the menu may show it under the UnityCoder namespace), then drag the follower's GameObject into the track binding.
4. Right-click the track and add a **Walk Path Clip**. Select the clip.
5. Set Travel to **From To**, Start Position to 0 and End Position to 1. Resize the clip to the desired travel duration.
6. Enable Timeline Preview and scrub the playhead. The character position is evaluated from Timeline time rather than integrated frame by frame.

### Clip modes

- **From To:** Normalized start/end positions, with optional easing curve. The default linear curve gives approximately constant speed along the path. Set start higher than end for reverse traversal.
- **Constant Speed:** Set signed speed, unit and starting position. Clip duration determines the movement time; Stop, Loop or Ping Pong controls the path ends.
- **Hold:** Stay at Start Position, useful for pauses or conversations.

For example, on a 30 m path, a From To clip from 0 to 1 over 10 seconds travels at approximately 3 m/s (10.8 km/h). A Constant Speed clip at 5 km/h lasts 21.6 seconds for the entire 30 m path.

Clip gaps hold the previous endpoint, and the time before the first clip uses its start position. Make sure adjacent clips agree on their end/start positions to avoid jumps. Overlap blending, clip-in and time scaling are intentionally not supported; use clip duration or the easing curve instead. Use Hold clips for explicit stops. Set Timeline wrap mode to Hold if you want to keep the director at the end of playback.

## Animation

### Animation Clips (simplest for trailers)

- Set Locomotion to **Animation Clips** and assign an Animator (auto-detected if left empty).
- Assign an in-place, non-legacy Walk Clip. Idle and Run are optional.
- Set Walk Reference Speed to the natural speed of the walk cycle in m/s; the default is 1.4. Set Run Reference Speed if using a run clip. Speed controls both playback rate and walk/run blend.
- Assign an idle clip if you want a moving idle pose while stopped. Without one, the walk pose freezes.
- Enable Humanoid Foot IK if appropriate. It is not a custom terrain foot-placement solver.

The plugin owns a manually evaluated animation graph in this mode and samples the clips by travel distance. It can evaluate during Timeline scrubbing. Use a valid Humanoid Avatar for humanoid clips, or the matching Generic rig for animal clips. Do not have a second animation track drive the same Animator. Root motion is disabled while the plugin controls the Animator. Bake root translations/rotations into pose where appropriate when importing clips.

Recommended hierarchy:

```
CharacterRoot (Walk Path Follower, at foot level)
    VisualModel (Animator, rig, skinned meshes)
Walk Path (separate GameObject)
```

### Animator Parameters

Use your existing Animator Controller. Create a float `Speed` in m/s and/or bool `Moving`, and configure a blend tree or transitions between idle, walk and run. Parameter names are configurable; missing parameters are ignored. Root motion is disabled during control. Parameters update during Play mode; controller transitions are not scrubbed in Edit mode. Use Animation Clips for direct preview or set Locomotion to None and use an ordinary Timeline Animation Track on the visual child.

### None

No animation is controlled. Use for cameras, props or independently animated characters. If using a separate animation track, disable root motion and keep root movement separate from visual animation.

## Grounding

Stay Grounded casts down from the sampled path point. Configure Ground Layers to include terrain/ground only, Ground Offset for pivots above feet, and Probe Height/Depth to cover elevation changes. Trigger and follower-descendant colliders are ignored. If no ground is hit, the follower uses the original path height. Align To Ground tilts the root with the surface normal; leave it off for upright humans. Rotation Offset corrects models with a non-Z-forward orientation.

The movement root is positioned directly, not moved by a Rigidbody or CharacterController. Disable other movement scripts, root-motion handlers and non-kinematic physics that move the same root. Grounding is not obstacle avoidance, stair navigation or per-foot IK. Speed is measured along the authored 3D curve; if raycast projection changes its elevation substantially, true ground travel speed may differ. Add more waypoints on steep terrain for accuracy. Looping an open path teleports between endpoints; enable Closed for continuous loops.

## Scripting

```csharp
using UnityCoder.WalkPath;

// follower is a WalkPathFollower reference.
follower.movement = MovementMode.ConstantSpeed;
follower.speed = 5f;
follower.speedUnit = SpeedUnit.KilometersPerHour;
follower.Play();
follower.Pause();
follower.Restart();

// Manually move to a normalized position.
follower.movement = MovementMode.NormalizedPosition;
follower.SetPosition(0.5f);

// Animate follower.position from 0 to 1 in play mode,
// or use Walk Path Track for editor Timeline scrubbing.
```

Path API: `AddPoint`, `InsertPoint`, `SetPoint`, `RemovePoint`, `ClearPoints`, `ReversePoints`, `EvaluatePosition`, `EvaluateDistance`, `EvaluateTangent`, `Length`. Point arguments and evaluation results are world-space coordinates.

## Smoke test checklist

- Create a plane with a collider and a separate uneven terrain. Place 3 or more waypoints and confirm the cyan path appears; test undo, insert, delete and reverse.
- Add a capsule or rig as a follower. Set Locomotion to None and verify movement at 1 m/s on a 10 m straight path takes approximately 10 seconds.
- Enable grounding and verify the root follows a collider's height. Test no-hit fallback and ground offsets.
- Test Stop, closed Loop, Ping Pong and negative speeds.
- Assign a rig and in-place clips; verify walking, stopping and the run blend. Test with both Generic and Humanoid rigs.
- Make a Timeline with From To, Hold and Constant Speed clips. Scrub forward/backward in Preview, resize the first clip, then play. Verify position and animation, and that stopping preview restores scene transforms.
- Test the same sequence in a player build. This source package has not been compiled or run inside Unity in the authoring environment.
