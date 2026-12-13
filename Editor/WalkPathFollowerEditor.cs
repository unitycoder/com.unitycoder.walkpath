using UnityEditor;
using UnityEngine;

namespace UnityCoder.WalkPath.Editor
{
    [CustomEditor(typeof(WalkPathFollower))]
    public sealed class WalkPathFollowerEditor : UnityEditor.Editor
    {
        private bool advancedGround;
        private bool advancedRotation;
        private WalkPathFollower Follower => (WalkPathFollower)target;
        private void Field(string name) => EditorGUILayout.PropertyField(serializedObject.FindProperty(name));
        public override void OnInspectorGUI()
        {
            var f = Follower;
            serializedObject.Update();
            Field("path");
            if (f.path == null)
            {
                if (GUILayout.Button("Create Path From Character", GUILayout.Height(28))) { serializedObject.ApplyModifiedProperties(); CreatePath(); return; }
            }
            else if (GUILayout.Button("Edit Path")) { Selection.activeGameObject = f.path.gameObject; return; }
            var assignedPath = serializedObject.FindProperty("path").objectReferenceValue as WalkPath;
            if (assignedPath != null)
            {
                var pathObject = new SerializedObject(assignedPath);
                pathObject.Update();
                EditorGUILayout.PropertyField(pathObject.FindProperty("closed"),
                    new GUIContent("Close Path", "Connect the last waypoint to the first. Changes the shared path for all followers."));
                if (pathObject.ApplyModifiedProperties()) { assignedPath.Invalidate(); WalkPathLivePreview.RequestRefresh(); SceneView.RepaintAll(); }
            }
            EditorGUILayout.Space(); EditorGUILayout.LabelField("Movement", EditorStyles.boldLabel);
            Field("movement");
            var mode = (MovementMode)serializedObject.FindProperty("movement").enumValueIndex;
            if (mode != MovementMode.Timeline)
            {
                Field("position");
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    bool active = WalkPathLivePreview.IsActive(f);
                    using (new EditorGUI.DisabledScope(!active && !WalkPathLivePreview.CanStart(f)))
                    {
                        bool next = EditorGUILayout.Toggle(new GUIContent("Live Preview", "Preview position, grounding and animation without entering Play mode."), active);
                        if (next != active)
                        {
                            serializedObject.ApplyModifiedProperties();
                            if (next) WalkPathLivePreview.Start(f); else WalkPathLivePreview.Stop();
                            serializedObject.Update();
                        }
                    }
                    if (WalkPathLivePreview.IsActive(f))
                    {
                        WalkPathLivePreview.PreviewAnimation = EditorGUILayout.Toggle("Preview Animation", WalkPathLivePreview.PreviewAnimation);
                        EditorGUILayout.HelpBox("Drag Position or edit the path. Disable Live Preview to restore the original pose. Animation Clips mode is required for animated preview.", MessageType.Info);
                    }
                    else if (AnimationMode.InAnimationMode() && WalkPathLivePreview.Active == null)
                        EditorGUILayout.HelpBox("Stop Timeline or Animation window preview before starting Live Preview.", MessageType.Info);
                }
            }
            if (mode == MovementMode.ConstantSpeed)
            {
                Field("speed"); Field("speedUnit");
                var end = serializedObject.FindProperty("endBehavior");
                EditorGUILayout.PropertyField(end, new GUIContent("At Path End", "Stop, Loop continuously, or Ping Pong between endpoints."));
                if (assignedPath != null)
                {
                    if (end.enumValueIndex != (int)PathEnd.Loop || !assignedPath.closed)
                    {
                        if (GUILayout.Button("Enable Continuous Loop"))
                        {
                            var pathObject = new SerializedObject(assignedPath);
                            pathObject.Update();
                            pathObject.FindProperty("closed").boolValue = true;
                            pathObject.ApplyModifiedProperties();
                            assignedPath.Invalidate();
                            WalkPathLivePreview.RequestRefresh();
                            end.enumValueIndex = (int)PathEnd.Loop;
                            SceneView.RepaintAll();
                        }
                    }
                    if (end.enumValueIndex == (int)PathEnd.Loop)
                        EditorGUILayout.HelpBox(assignedPath.closed ? "Continuous laps: the character walks back to the first waypoint without teleporting." : "Open path: Loop jumps from the end back to the start. Enable Close Path for continuous laps.", assignedPath.closed ? MessageType.Info : MessageType.Warning);
                }
                Field("playOnStart");
                EditorGUILayout.LabelField("Speed in m/s", f.SpeedMetersPerSecond.ToString("0.00"));
                if (f.path != null && Mathf.Abs(f.SpeedMetersPerSecond) > 0.001f)
                    EditorGUILayout.LabelField("Full path travel time", (f.path.Length / Mathf.Abs(f.SpeedMetersPerSecond)).ToString("0.00") + " s");
            }
            else if (mode == MovementMode.NormalizedPosition)
                EditorGUILayout.HelpBox("Keyframe Position (0 to 1) in a regular Animation Track for play-mode movement, or use SetPosition from a script. For edit-mode scrubbing use Walk Path Track.", MessageType.Info);
            else EditorGUILayout.HelpBox("Add a Walk Path Track in Timeline, bind this follower, then add a Walk Path Clip. Resize the clip to control travel duration.", MessageType.Info);
            EditorGUILayout.Space(); EditorGUILayout.LabelField("Orientation", EditorStyles.boldLabel);
            Field("faceMovement");
            if (serializedObject.FindProperty("faceMovement").boolValue)
            {
                advancedRotation = EditorGUILayout.Foldout(advancedRotation, "Advanced orientation", true);
                if (advancedRotation) { Field("directionLookAhead"); Field("rotationOffset"); }
            }
            EditorGUILayout.Space(); EditorGUILayout.LabelField("Ground", EditorStyles.boldLabel);
            Field("stayGrounded");
            if (serializedObject.FindProperty("stayGrounded").boolValue)
            {
                Field("groundLayers"); Field("groundOffset"); Field("alignToGround");
                advancedGround = EditorGUILayout.Foldout(advancedGround, "Raycast settings", true);
                if (advancedGround) { Field("probeHeight"); Field("probeDepth"); }
            }
            EditorGUILayout.Space(); EditorGUILayout.LabelField("Animation", EditorStyles.boldLabel);
            Field("locomotion");
            var animationMode = (LocomotionMode)serializedObject.FindProperty("locomotion").enumValueIndex;
            if (animationMode != LocomotionMode.None)
            {
                Field("animator");
                if (animationMode == LocomotionMode.AnimatorParameters)
                {
                    Field("speedParameter"); Field("movingParameter"); Field("animatorDamping");
                    EditorGUILayout.HelpBox("Animator Controller: Speed (float, m/s) and Moving (bool) are optional. For edit-mode animated Timeline previews use Animation Clips or a separate Animation Track.", MessageType.Info);
                }
                else
                {
                    Field("idleClip"); Field("walkClip"); Field("runClip"); Field("walkReferenceSpeed");
                    if (serializedObject.FindProperty("runClip").objectReferenceValue != null) Field("runReferenceSpeed");
                    Field("humanoidFootIK");
                    EditorGUILayout.HelpBox("Assign a looping, non-legacy, in-place walk clip. Idle and run are optional. No Animator Controller required. A child Animator is recommended; do not animate it using a second track at the same time.", MessageType.Info);
                    var clip = serializedObject.FindProperty("walkClip").objectReferenceValue as AnimationClip;
                    if (clip == null || clip.legacy) EditorGUILayout.HelpBox("A non-legacy walk clip is required in this mode.", MessageType.Warning);
                }
            }
            if (serializedObject.ApplyModifiedProperties() && WalkPathLivePreview.IsActive(f)) WalkPathLivePreview.RequestRefresh();
            if (f.path != null && f.path.IsValid && !Application.isPlaying && mode != MovementMode.Timeline)
            {
                using (new EditorGUI.DisabledScope(AnimationMode.InAnimationMode() && WalkPathLivePreview.Active == null))
                if (GUILayout.Button("Snap Character to Position"))
                {
                    if (WalkPathLivePreview.Active != null) WalkPathLivePreview.Stop();
                    if (AnimationMode.InAnimationMode()) return;
                    Undo.RecordObject(f.transform, "Snap to walk path"); f.PreviewPosition();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(f.transform); SceneView.RepaintAll();
                }
            }
            if (Application.isPlaying && mode == MovementMode.ConstantSpeed)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(f.IsPlaying ? "Pause" : "Play")) { if (f.IsPlaying) f.Pause(); else f.Play(); }
                    if (GUILayout.Button("Restart")) f.Restart();
                }
                EditorGUILayout.LabelField("Current speed", f.CurrentSpeed.ToString("0.00") + " m/s");
                Repaint();
            }
            if (f.path != null && f.path.transform.IsChildOf(f.transform)) EditorGUILayout.HelpBox("The path must not be parented under the moving character.", MessageType.Error);
        }
        private void CreatePath()
        {
            var f = Follower;
            var go = new GameObject(f.gameObject.name + " Walk Path");
            Undo.RegisterCreatedObjectUndo(go, "Create character walk path");
            go.transform.position = f.transform.position;
            var path = Undo.AddComponent<WalkPath>(go);
            Undo.RecordObject(path, "Set first waypoint"); path.AddPoint(f.transform.position); EditorUtility.SetDirty(path);
            Undo.RecordObject(f, "Assign walk path"); f.path = path;
            PrefabUtility.RecordPrefabInstancePropertyModifications(f);
            EditorUtility.SetDirty(f); Selection.activeGameObject = go;
        }
    }
}
