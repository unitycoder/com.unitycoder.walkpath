using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace UnityCoder.WalkPath.Editor
{
    // One temporary preview session. It deliberately survives selecting a path instead of
    // its follower, but does not compete with Timeline or the Animation window.
    [InitializeOnLoad]
    internal static class WalkPathLivePreview
    {
        private static WalkPathFollower follower;
        private static AnimationModeDriver driver;
        private static PlayableGraph graph;
        private static AnimationClip graphClip;
        private static Animator graphAnimator;
        private static AnimationClipPlayable clipPlayable;
        private static readonly List<RootProperty> rootProperties = new List<RootProperty>();
        private static double nextUpdate;
        private static bool forceUpdate;
        private static bool previewAnimation = true;
        private static Quaternion originalLocalRotation;
        private static float lastTime;
        private static bool lastFootIK;
        private static bool sampled;

        private struct RootProperty
        {
            public EditorCurveBinding binding;
            public PropertyModification modification;
            public bool keepOverride;
        }

        static WalkPathLivePreview()
        {
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
            EditorSceneManager.sceneSaving += (scene, path) => Stop();
            EditorSceneManager.sceneClosing += (scene, removingScene) => Stop();
            Undo.undoRedoPerformed += RequestRefresh;
        }

        public static WalkPathFollower Active => follower;
        public static bool IsActive(WalkPathFollower target) => follower != null && follower == target;
        public static bool CanStart(WalkPathFollower target) => target != null && target.isActiveAndEnabled &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorUtility.IsPersistent(target) &&
            target.gameObject.scene.IsValid() && target.gameObject.scene.isLoaded &&
            target.movement != MovementMode.Timeline && target.path != null && target.path.IsValid &&
            !target.path.transform.IsChildOf(target.transform) &&
            (!AnimationMode.InAnimationMode() || (driver != null && AnimationMode.InAnimationMode(driver)));

        public static bool PreviewAnimation
        {
            get => previewAnimation;
            set { if (previewAnimation != value) { previewAnimation = value; RequestRefresh(); } }
        }

        public static void Start(WalkPathFollower target)
        {
            if (IsActive(target) || !CanStart(target)) return;
            Stop();
            if (AnimationMode.InAnimationMode()) return;
            follower = target;
            originalLocalRotation = target.transform.localRotation;
            try
            {
                CaptureRoot(target.transform);
                driver = ScriptableObject.CreateInstance<AnimationModeDriver>();
                driver.hideFlags = HideFlags.HideAndDontSave;
                AnimationMode.StartAnimationMode(driver);
                if (!AnimationMode.InAnimationMode(driver)) { Stop(); return; }
                sampled = false;
                RequestRefresh();
            }
            catch (Exception ex) { Stop(); Debug.LogException(ex); }
        }

        public static void RequestRefresh() { forceUpdate = true; nextUpdate = 0d; }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) Stop();
        }

        [MenuItem("Tools/Walk Path/Stop Live Preview")]
        public static void Stop()
        {
            bool hadSession = driver != null || follower != null;
            follower = null;
            try
            {
                DestroyGraph();
                if (driver != null && AnimationMode.InAnimationMode(driver))
                    AnimationMode.StopAnimationMode(driver);
            }
            finally
            {
                if (driver != null) UnityEngine.Object.DestroyImmediate(driver);
                driver = null;
                rootProperties.Clear();
                sampled = false;
                if (hadSession) SceneView.RepaintAll();
            }
        }

        [MenuItem("Tools/Walk Path/Stop Live Preview", true)]
        private static bool ValidateStop() => follower != null;

        private static void CaptureRoot(Transform root)
        {
            rootProperties.Clear();
            Vector3 position = root.localPosition;
            Quaternion rotation = root.localRotation;
            string[] names = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z",
                "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
            float[] values = { position.x, position.y, position.z, rotation.x, rotation.y, rotation.z, rotation.w };
            using (var serialized = new SerializedObject(root))
            {
                for (int i = 0; i < names.Length; i++)
                {
                    string name = names[i];
                    var property = serialized.FindProperty(name) ?? serialized.FindProperty(i < 3 ? "m_LocalPosition" : "m_LocalRotation");
                    rootProperties.Add(new RootProperty
                    {
                        binding = EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), name),
                        modification = new PropertyModification { target = root, propertyPath = name,
                            value = values[i].ToString("R", CultureInfo.InvariantCulture) },
                        keepOverride = property != null && property.prefabOverride
                    });
                }
            }
        }

        private static void DestroyGraph()
        {
            if (graph.IsValid()) graph.Destroy();
            graph = default;
            graphClip = null;
            graphAnimator = null;
        }

        private static void EnsureGraph(Animator animator, AnimationClip clip)
        {
            if (graph.IsValid() && graphAnimator == animator && graphClip == clip) return;
            DestroyGraph();
            if (animator == null || clip == null) return;
            graph = PlayableGraph.Create("Walk Path Live Preview");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            clipPlayable = AnimationClipPlayable.Create(graph, clip);
            var output = AnimationPlayableOutput.Create(graph, "Preview", animator);
            output.SetSourcePlayable(clipPlayable);
            graphAnimator = animator;
            graphClip = clip;
        }

        private static bool Usable(AnimationClip clip) => clip != null && !clip.legacy && clip.length > 0f;

        private static void GetAnimation(out Animator animator, out AnimationClip clip, out float time)
        {
            animator = null; clip = null; time = 0f;
            if (!previewAnimation || follower.locomotion != LocomotionMode.AnimationClips || !Usable(follower.walkClip)) return;
            Animator a = follower.ResolveAnimator();
            if (a == null || !a.isActiveAndEnabled || !a.transform.IsChildOf(follower.transform)) return;
            float referenceSpeed = Mathf.Max(0.01f, follower.walkReferenceSpeed);
            clip = follower.walkClip;
            float speed = Mathf.Abs(follower.SpeedMetersPerSecond);
            if (follower.movement == MovementMode.ConstantSpeed && speed < 0.01f && Usable(follower.idleClip))
            { clip = follower.idleClip; animator = a; return; }
            if (follower.movement == MovementMode.ConstantSpeed && Usable(follower.runClip) &&
                speed >= (referenceSpeed + Mathf.Max(referenceSpeed + 0.01f, follower.runReferenceSpeed)) * 0.5f)
            { clip = follower.runClip; referenceSpeed = Mathf.Max(0.01f, follower.runReferenceSpeed); }
            animator = a;
            time = Mathf.Repeat(Mathf.Clamp01(follower.position) * follower.path.Length / referenceSpeed, clip.length);
        }

        private static void Update()
        {
            if (driver == null) return;
            if (!CanStart(follower) || !AnimationMode.InAnimationMode(driver)) { Stop(); return; }
            if (!forceUpdate && EditorApplication.timeSinceStartup < nextUpdate) return;
            nextUpdate = EditorApplication.timeSinceStartup + 1d / 30d;
            try
            {
                if (!follower.TryGetPreviewPose(out Vector3 point, out Quaternion rotation)) { Stop(); return; }
                Transform root = follower.transform;
                if (!follower.faceMovement)
                    rotation = root.parent != null ? root.parent.rotation * originalLocalRotation : originalLocalRotation;
                GetAnimation(out Animator animator, out AnimationClip clip, out float time);
                bool needsSample = forceUpdate || !sampled || graphClip != clip || graphAnimator != animator ||
                    !Mathf.Approximately(time, lastTime) || follower.humanoidFootIK != lastFootIK ||
                    (root.position - point).sqrMagnitude > 1e-10f || Quaternion.Angle(root.rotation, rotation) > 0.01f;
                forceUpdate = false;
                if (!needsSample) return;
                EnsureGraph(animator, clip);
                AnimationMode.BeginSampling();
                try
                {
                    // Preserve the original root, even if the walking clip also animates it.
                    foreach (RootProperty property in rootProperties)
                        AnimationMode.AddPropertyModification(property.binding, property.modification, property.keepOverride);
                    if (graph.IsValid())
                    {
                        clipPlayable.SetApplyFootIK(follower.humanoidFootIK);
                        clipPlayable.SetTime(time);
                        AnimationMode.SamplePlayableGraph(graph, 0, time);
                    }
                    root.SetPositionAndRotation(point, rotation);
                }
                finally { AnimationMode.EndSampling(); }
                lastTime = time;
                lastFootIK = follower.humanoidFootIK;
                sampled = true;
                SceneView.RepaintAll();
            }
            catch (Exception ex) { Stop(); Debug.LogException(ex); }
        }
    }
}
