using UnityEditor;
using UnityEngine;

namespace UnityCoder.WalkPath.Editor
{
    [CustomEditor(typeof(WalkPathClip))]
    public sealed class WalkPathClipEditor : UnityEditor.Editor
    {
        private void Field(string name) => EditorGUILayout.PropertyField(serializedObject.FindProperty(name));
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            Field("travel"); Field("startPosition");
            var mode = (TimelineTravel)serializedObject.FindProperty("travel").enumValueIndex;
            switch (mode)
            {
                case TimelineTravel.FromTo:
                    Field("endPosition"); Field("easing");
                    EditorGUILayout.HelpBox("Resize the Timeline clip to change the travel time. Linear easing gives constant speed along the path.", MessageType.Info);
                    break;
                case TimelineTravel.ConstantSpeed:
                    Field("speed"); Field("speedUnit"); Field("endBehavior");
                    EditorGUILayout.HelpBox("Clip length controls how long movement lasts. Negative speed moves backwards.", MessageType.Info);
                    break;
                case TimelineTravel.Hold:
                    EditorGUILayout.HelpBox("Stand at Start Position for this clip's duration.", MessageType.Info);
                    break;
            }
            serializedObject.ApplyModifiedProperties();
        }
    }
}
