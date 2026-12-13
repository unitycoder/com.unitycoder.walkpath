using UnityEditor;
using UnityEngine;

namespace UnityCoder.WalkPath.Editor
{
    [CustomEditor(typeof(WalkPath))]
    public sealed class WalkPathEditor : UnityEditor.Editor
    {
        private bool placing;
        private bool useSurface = true;
        private bool showCoordinates;
        private int selected = -1;
        private WalkPath Path => (WalkPath)target;

        [MenuItem("GameObject/Walk Path/Create Path", false, 10)]
        private static void CreatePathMenu(MenuCommand command)
        {
            var parent = command.context as GameObject;
            var go = new GameObject("Walk Path");
            Undo.RegisterCreatedObjectUndo(go, "Create walk path");
            if (parent != null) GameObjectUtility.SetParentAndAlign(go, parent);
            else if (SceneView.lastActiveSceneView != null) go.transform.position = SceneView.lastActiveSceneView.pivot;
            Undo.AddComponent<WalkPath>(go);
            Selection.activeGameObject = go;
        }

        public override void OnInspectorGUI()
        {
            WalkPath path = Path;
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("shape"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("closed"),
                new GUIContent("Close Path", "Connect the last waypoint back to the first."));
            if (serializedObject.FindProperty("closed").boolValue)
                EditorGUILayout.HelpBox("The last waypoint connects back to the first. Set the follower to Loop for continuous laps.", MessageType.Info);
            if (path.shape == PathShape.Smooth)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("cornerSmoothness"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("samplesPerSegment"));
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("showWhenUnselected"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("pathColor"));
            if (serializedObject.ApplyModifiedProperties()) { path.Invalidate(); WalkPathLivePreview.RequestRefresh(); SceneView.RepaintAll(); }
            selected = Mathf.Clamp(selected, -1, path.PointCount - 1);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Path Editing", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Length", path.Length.ToString("0.00") + " m");
            EditorGUILayout.LabelField("Waypoints", path.PointCount.ToString());
            var preview = WalkPathLivePreview.Active;
            if (preview != null && preview.path == path)
            {
                EditorGUILayout.LabelField("Live Preview", preview.name);
                using (var followerObject = new SerializedObject(preview))
                {
                    EditorGUILayout.PropertyField(followerObject.FindProperty("position"));
                    if (followerObject.ApplyModifiedProperties()) WalkPathLivePreview.RequestRefresh();
                }
                if (GUILayout.Button("Stop Live Preview")) WalkPathLivePreview.Stop();
            }
            bool next = GUILayout.Toggle(placing, placing ? "Finish placing points (Esc)" : "Place Points in Scene", "Button", GUILayout.Height(30));
            if (placing != next) { placing = next; SceneView.RepaintAll(); if (placing && SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.Focus(); }
            useSurface = EditorGUILayout.Toggle("Place on colliders", useSurface);
            EditorGUILayout.HelpBox(placing ? "Left-click in Scene view to append points. Shift-click inserts after the selected point. Esc finishes. Alt-drag or middle mouse navigates." : "Click a numbered waypoint to select it, then drag its position handle. Shift-click also appends points without entering placement mode. Delete removes a selected point.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add Point"))
                {
                    Vector3 p = path.PointCount == 0 ? path.transform.position : path.GetPoint(path.PointCount - 1) + (path.PointCount > 1 ? (path.GetPoint(path.PointCount - 1) - path.GetPoint(path.PointCount - 2)).normalized : path.transform.forward) * 2f;
                    Change("Add waypoint", () => { path.AddPoint(p); selected = path.PointCount - 1; });
                }
                using (new EditorGUI.DisabledScope(selected < 0))
                    if (GUILayout.Button("Insert After"))
                    {
                        int index = selected + 1;
                        Vector3 p = index < path.PointCount ? Vector3.Lerp(path.GetPoint(selected), path.GetPoint(index), 0.5f)
                            : path.closed && path.PointCount > 1 ? Vector3.Lerp(path.GetPoint(selected), path.GetPoint(0), 0.5f)
                            : path.GetPoint(selected) + path.transform.forward * 2f;
                        Change("Insert waypoint", () => { path.InsertPoint(index, p); selected = index; });
                    }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(selected < 0))
                    if (GUILayout.Button("Delete Selected")) DeleteSelected();
                using (new EditorGUI.DisabledScope(path.PointCount < 2))
                    if (GUILayout.Button("Reverse")) Change("Reverse waypoints", () => { path.ReversePoints(); selected = -1; });
                if (GUILayout.Button("Clear") && EditorUtility.DisplayDialog("Clear path?", "Remove all waypoints?", "Clear", "Cancel"))
                    Change("Clear waypoints", () => { path.ClearPoints(); selected = -1; });
            }
            showCoordinates = EditorGUILayout.Foldout(showCoordinates, "Waypoint coordinates", true);
            if (showCoordinates)
            {
                for (int i = 0; i < path.PointCount; i++)
                {
                    int index = i;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Toggle(selected == i, (i + 1).ToString(), "Button", GUILayout.Width(30))) { if (selected != i) { selected = i; SceneView.RepaintAll(); } }
                        Vector3 previous = path.GetPoint(i);
                        EditorGUI.BeginChangeCheck();
                        Vector3 p = EditorGUILayout.Vector3Field(string.Empty, previous);
                        if (EditorGUI.EndChangeCheck()) Change("Move waypoint", () => path.SetPoint(index, p));
                    }
                }
            }
            if (!path.IsValid) EditorGUILayout.HelpBox("Place at least two distinct waypoints to make a usable path.", MessageType.Warning);
            else if (path.closed && path.PointCount < 3) EditorGUILayout.HelpBox("Use at least three waypoints for a circuit without a U-turn.", MessageType.Info);
        }

        private void OnSceneGUI()
        {
            WalkPath path = Path;
            Event e = Event.current;
            int control = GUIUtility.GetControlID(FocusType.Passive);
            bool add = placing || e.shift;
            if (e.type == EventType.Layout && add && !e.alt) HandleUtility.AddDefaultControl(control);
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape && placing)
            { placing = false; e.Use(); Repaint(); SceneView.RepaintAll(); return; }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Delete && selected >= 0 && !placing && !EditorGUIUtility.editingTextField)
            { DeleteSelected(); e.Use(); return; }
            if (add && !e.alt && !e.control && !e.command && GUIUtility.hotControl == 0)
            {
                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                if (TryPlace(ray, out Vector3 p))
                {
                    Handles.color = path.pathColor;
                    Handles.DrawWireDisc(p, Vector3.up, HandleUtility.GetHandleSize(p) * 0.12f);
                    if (path.PointCount > 0) Handles.DrawDottedLine(path.GetPoint(path.PointCount - 1), p, 4f);
                    if (e.type == EventType.MouseDown && e.button == 0)
                    {
                        bool insert = placing && e.shift && selected >= 0;
                        Change("Place waypoint", () =>
                        {
                            if (insert) { path.InsertPoint(selected + 1, p); selected++; }
                            else { path.AddPoint(p); selected = path.PointCount - 1; }
                        });
                        e.Use(); return;
                    }
                }
                if (e.type == EventType.MouseMove) SceneView.RepaintAll();
            }
            for (int i = 0; i < path.PointCount; i++)
            {
                Vector3 p = path.GetPoint(i);
                float size = HandleUtility.GetHandleSize(p);
                Handles.color = i == selected ? Color.yellow : path.pathColor;
                if (placing || e.shift) Handles.SphereHandleCap(0, p, Quaternion.identity, size * 0.09f, EventType.Repaint);
                else if (Handles.Button(p, Quaternion.identity, size * 0.09f, size * 0.12f, Handles.SphereHandleCap)) { selected = i; Repaint(); }
                Handles.Label(p + Vector3.up * size * 0.14f, (i + 1).ToString());
            }
            if (!placing && selected >= 0 && selected < path.PointCount)
            {
                Vector3 p = path.GetPoint(selected);
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.PositionHandle(p, Quaternion.identity);
                if (EditorGUI.EndChangeCheck()) Change("Move waypoint", () => path.SetPoint(selected, moved));
            }
        }
        private bool TryPlace(Ray ray, out Vector3 point)
        {
            if (useSurface && Physics.Raycast(ray, out RaycastHit hit, 100000f, ~0, QueryTriggerInteraction.Ignore)) { point = hit.point; return true; }
            float y = Path.PointCount > 0 ? Path.GetPoint(Path.PointCount - 1).y : Path.transform.position.y;
            Plane plane = new Plane(Vector3.up, new Vector3(0f, y, 0f));
            if (plane.Raycast(ray, out float distance)) { point = ray.GetPoint(distance); return true; }
            point = default; return false;
        }
        private void DeleteSelected()
        {
            if (selected < 0 || selected >= Path.PointCount) return;
            Change("Delete waypoint", () => { Path.RemovePoint(selected); selected = Mathf.Min(selected, Path.PointCount - 1); });
        }
        private void Change(string label, System.Action action)
        {
            Undo.RecordObject(Path, label);
            action(); Path.Invalidate(); WalkPathLivePreview.RequestRefresh(); EditorUtility.SetDirty(Path);
            PrefabUtility.RecordPrefabInstancePropertyModifications(Path);
            Repaint(); SceneView.RepaintAll();
        }
    }
}
