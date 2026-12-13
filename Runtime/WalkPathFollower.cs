using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace UnityCoder.WalkPath
{
    public enum MovementMode { ConstantSpeed, NormalizedPosition, Timeline }
    public enum LocomotionMode { None, AnimatorParameters, AnimationClips }

    [AddComponentMenu("Walk Path/Walk Path Follower")]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class WalkPathFollower : MonoBehaviour
    {
        public WalkPath path;
        public MovementMode movement = MovementMode.ConstantSpeed;
        [Range(0f, 1f)] public float position;
        public float speed = 5f;
        public SpeedUnit speedUnit = SpeedUnit.KilometersPerHour;
        public PathEnd endBehavior = PathEnd.Stop;
        public bool playOnStart = true;
        public bool faceMovement = true;
        [Min(0.001f)] public float directionLookAhead = 0.3f;
        public Vector3 rotationOffset;
        public bool stayGrounded = true;
        public LayerMask groundLayers = ~0;
        [Min(0.01f)] public float probeHeight = 3f;
        [Min(0.01f)] public float probeDepth = 10f;
        public float groundOffset;
        public bool alignToGround;
        public LocomotionMode locomotion = LocomotionMode.AnimatorParameters;
        public Animator animator;
        public string speedParameter = "Speed";
        public string movingParameter = "Moving";
        [Min(0f)] public float animatorDamping = 0.1f;
        public AnimationClip idleClip;
        public AnimationClip walkClip;
        public AnimationClip runClip;
        [Min(0.01f)] public float walkReferenceSpeed = 1.4f;
        [Min(0.01f)] public float runReferenceSpeed = 3.5f;
        public bool humanoidFootIK;

        private readonly RaycastHit[] groundHits = new RaycastHit[16];
        private float rawDistance, previousPosition, travelPhase, idleTime, lastDirection = 1f;
        private float previousLength;
        private bool playing, initialized;
        private WalkPath lastPath;
        private MovementMode lastMode;
        private PlayableGraph animationGraph;
        private AnimationMixerPlayable animationMixer;
        private AnimationClipPlayable idlePlayable, walkPlayable, runPlayable;
        private Animator graphAnimator;
        private AnimationClip graphIdle, graphWalk, graphRun;
        private Animator controlledAnimator;
        private bool previousRootMotion;
        private bool hasSpeedParameter, hasMovingParameter;
        private string cachedSpeedParameter, cachedMovingParameter;
        private RuntimeAnimatorController cachedController;
        private bool parametersCached;
        public float CurrentSpeed { get; private set; }
        public bool IsPlaying => playing;
        public float SpeedMetersPerSecond => PathMath.ToMetersPerSecond(speed, speedUnit);
        public Animator ResolveAnimator() => animator != null ? animator : GetComponentInChildren<Animator>(true);

        private void OnEnable()
        {
            initialized = false;
            playing = playOnStart;
        }
        private void OnDisable() { ReleaseAnimation(); initialized = false; }
        private void OnDestroy() { ReleaseAnimation(); }

        public void Play() { playing = true; }
        public void Pause() { playing = false; }
        public void Restart() { SetPosition(0f); Play(); }
        public void SetPosition(float normalized)
        {
            position = Mathf.Clamp01(normalized);
            previousPosition = position;
            rawDistance = path != null ? position * path.Length : 0f;
            travelPhase = 0f;
            if (path != null && path.IsValid && !path.transform.IsChildOf(transform)) ApplyPose(rawDistance, lastDirection, 0f, 0f, 0f, Application.isPlaying, 0f);
        }

        private void LateUpdate()
        {
            if (movement == MovementMode.Timeline) return;
            if (path == null || !path.IsValid || path.transform.IsChildOf(transform)) { ReleaseAnimation(); CurrentSpeed = 0f; initialized = false; return; }
            float len = path.Length;
            if (!initialized || lastPath != path || lastMode != movement)
            {
                initialized = true; lastPath = path; lastMode = movement;
                rawDistance = position * len; previousPosition = position; previousLength = len;
            }
            if (!Mathf.Approximately(previousLength, len))
            {
                if (previousLength > 0.00001f) rawDistance *= len / previousLength;
                previousLength = len;
            }
            float dt = Time.deltaTime;
            float distance, actualSpeed = 0f;
            idleTime += dt;
            if (movement == MovementMode.ConstantSpeed)
            {
                // Editing the normalized position at runtime also seeks the follower.
                if (!Mathf.Approximately(position, previousPosition)) rawDistance = position * len;
                float old = rawDistance;
                float velocity = playing ? SpeedMetersPerSecond : 0f;
                rawDistance += velocity * dt;
                if (endBehavior == PathEnd.Stop) rawDistance = Mathf.Clamp(rawDistance, 0f, len);
                distance = PathMath.Wrap(rawDistance, len, endBehavior, out float wrapDirection);
                if (dt > 0f) actualSpeed = Mathf.Abs(rawDistance - old) / dt;
                if (Mathf.Abs(velocity) > 0.0001f) lastDirection = Mathf.Sign(velocity) * wrapDirection;
                // Keep the unwrapped coordinate small during long-running loops.
                if (endBehavior == PathEnd.Loop) rawDistance = Mathf.Repeat(rawDistance, len);
                if (endBehavior == PathEnd.PingPong) rawDistance = Mathf.Repeat(rawDistance, len * 2f);
                position = distance / len;
            }
            else
            {
                position = Mathf.Clamp01(position);
                distance = position * len;
                float delta = (position - previousPosition) * len;
                if (Mathf.Abs(delta) > 0.00001f) lastDirection = Mathf.Sign(delta);
                if (dt > 0f) actualSpeed = Mathf.Abs(delta) / dt;
                rawDistance = distance;
            }
            previousPosition = position;
            travelPhase += actualSpeed * dt;
            ApplyPose(distance, lastDirection, actualSpeed, travelPhase, idleTime, true, dt);
        }

        public void EvaluateTimeline(float distance, float direction, float metersPerSecond, float phaseDistance, double time)
        {
            if (!isActiveAndEnabled || movement != MovementMode.Timeline || path == null || !path.IsValid || path.transform.IsChildOf(transform)) return;
            // Do not write the serialized position during Timeline preview.
            if (Application.isPlaying) position = Mathf.Clamp01(distance / path.Length);
            if (!Application.isPlaying && stayGrounded) Physics.SyncTransforms();
            ApplyPose(distance, direction, metersPerSecond, phaseDistance, (float)time, true, 0f);
        }

        public void PreviewPosition()
        {
            if (path == null || !path.IsValid || path.transform.IsChildOf(transform)) return;
            if (TryGetPreviewPose(out Vector3 point, out Quaternion rotation))
                transform.SetPositionAndRotation(point, rotation);
        }

        // Shared by runtime, Timeline and the editor's non-destructive live preview.
        public bool TryGetPreviewPose(out Vector3 point, out Quaternion rotation)
        {
            point = transform.position;
            rotation = transform.rotation;
            if (path == null || !path.IsValid || path.transform.IsChildOf(transform)) return false;
            if (stayGrounded && !Application.isPlaying) Physics.SyncTransforms();
            float direction = movement == MovementMode.ConstantSpeed && SpeedMetersPerSecond < 0f ? -1f : 1f;
            EvaluatePose(Mathf.Clamp01(position) * path.Length, direction, out point, out rotation);
            return true;
        }

        private void EvaluatePose(float distance, float direction, out Vector3 point, out Quaternion rotation)
        {
            point = path.EvaluateDistance(distance);
            Vector3 normal = Vector3.up;
            if (stayGrounded && TryGround(point, out RaycastHit hit))
            {
                point.y = hit.point.y + groundOffset;
                if (alignToGround) normal = hit.normal;
            }
            rotation = transform.rotation;
            if (faceMovement)
            {
                Vector3 tangent = path.EvaluateTangent(distance, directionLookAhead) * (direction < 0f ? -1f : 1f);
                // Grounded characters remain upright unless slope alignment is enabled.
                if (stayGrounded) tangent = Vector3.ProjectOnPlane(tangent, normal);
                if (tangent.sqrMagnitude > 1e-8f && Vector3.Cross(tangent, normal).sqrMagnitude > 1e-8f)
                    rotation = Quaternion.LookRotation(tangent, normal) * Quaternion.Euler(rotationOffset);
            }
        }

        private void ApplyPose(float distance, float direction, float metersPerSecond, float phaseDistance, float time, bool animate, float dt)
        {
            CurrentSpeed = metersPerSecond;
            EvaluatePose(distance, direction, out Vector3 point, out Quaternion rotation);
            // Sample animation first; the path owns the movement root, not root motion.
            if (animate) UpdateAnimation(metersPerSecond, phaseDistance, time, dt);
            transform.SetPositionAndRotation(point, rotation);
        }

        private bool TryGround(Vector3 point, out RaycastHit best)
        {
            best = default;
            Vector3 origin = point + Vector3.up * Mathf.Max(0.01f, probeHeight);
            float rayLength = Mathf.Max(0.01f, probeHeight) + Mathf.Max(0.01f, probeDepth);
            // Use the object's physics scene, including local physics scenes.
            var physicsScene = gameObject.scene.GetPhysicsScene();
            int count = physicsScene.Raycast(origin, Vector3.down, groundHits, rayLength, groundLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = groundHits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance < nearest) { best = hit; nearest = hit.distance; }
            }
            // NonAlloc results are unordered and can be truncated if the buffer fills.
            if (count == groundHits.Length && physicsScene.Equals(Physics.defaultPhysicsScene))
            {
                foreach (RaycastHit hit in Physics.RaycastAll(origin, Vector3.down, rayLength, groundLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
                    if (hit.distance < nearest) { best = hit; nearest = hit.distance; }
                }
            }
            return best.collider != null;
        }

        private void UpdateAnimation(float velocity, float phase, float time, float dt)
        {
            Animator a = ResolveAnimator();
            if (locomotion == LocomotionMode.None || a == null || !a.isActiveAndEnabled)
            { ReleaseAnimation(); return; }
            if (locomotion == LocomotionMode.AnimatorParameters && !Application.isPlaying) return;
            if (locomotion == LocomotionMode.AnimatorParameters && a.runtimeAnimatorController == null) { ReleaseAnimation(); return; }
            if (controlledAnimator != a)
            {
                ReleaseAnimation(); controlledAnimator = a; previousRootMotion = a.applyRootMotion;
                if (a.applyRootMotion) a.applyRootMotion = false;
            }
            if (locomotion == LocomotionMode.AnimatorParameters)
            {
                DestroyClipGraph();
                if (!parametersCached || cachedController != a.runtimeAnimatorController || cachedSpeedParameter != speedParameter || cachedMovingParameter != movingParameter)
                {
                    parametersCached = true; cachedController = a.runtimeAnimatorController;
                    cachedSpeedParameter = speedParameter; cachedMovingParameter = movingParameter;
                    hasSpeedParameter = false; hasMovingParameter = false;
                    foreach (AnimatorControllerParameter p in a.parameters)
                    {
                        if (p.name == speedParameter && p.type == AnimatorControllerParameterType.Float) hasSpeedParameter = true;
                        if (p.name == movingParameter && p.type == AnimatorControllerParameterType.Bool) hasMovingParameter = true;
                    }
                }
                if (hasSpeedParameter)
                {
                    if (dt > 0f && animatorDamping > 0f) a.SetFloat(speedParameter, velocity, animatorDamping, dt);
                    else a.SetFloat(speedParameter, velocity);
                }
                if (hasMovingParameter) a.SetBool(movingParameter, velocity > 0.01f);
                return;
            }
            if (walkClip == null || walkClip.legacy) { DestroyClipGraph(); return; }
            if (!animationGraph.IsValid() || graphAnimator != a || graphIdle != idleClip || graphWalk != walkClip || graphRun != runClip)
            {
                DestroyClipGraph(); graphAnimator = a; graphIdle = idleClip; graphWalk = walkClip; graphRun = runClip;
                animationGraph = PlayableGraph.Create("Walk Path Locomotion");
                animationGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                animationMixer = AnimationMixerPlayable.Create(animationGraph, 3);
                var output = AnimationPlayableOutput.Create(animationGraph, "Locomotion", a);
                output.SetSourcePlayable(animationMixer);
                idlePlayable = ConnectClip(idleClip, 0);
                walkPlayable = ConnectClip(walkClip, 1);
                runPlayable = ConnectClip(runClip, 2);
                animationGraph.Play();
            }
            bool idle = velocity < 0.01f && idlePlayable.IsValid();
            float runWeight = runPlayable.IsValid() ? Mathf.InverseLerp(walkReferenceSpeed, Mathf.Max(walkReferenceSpeed + 0.01f, runReferenceSpeed), velocity) : 0f;
            animationMixer.SetInputWeight(0, idle ? 1f : 0f);
            animationMixer.SetInputWeight(1, idle ? 0f : 1f - runWeight);
            animationMixer.SetInputWeight(2, idle ? 0f : runWeight);
            SampleClip(idlePlayable, idleClip, time);
            SampleClip(walkPlayable, walkClip, phase / Mathf.Max(0.01f, walkReferenceSpeed));
            SampleClip(runPlayable, runClip, phase / Mathf.Max(0.01f, runReferenceSpeed));
            animationGraph.Evaluate(0f);
        }

        private AnimationClipPlayable ConnectClip(AnimationClip clip, int port)
        {
            if (clip == null || clip.legacy) return default;
            var p = AnimationClipPlayable.Create(animationGraph, clip);
            p.SetApplyFootIK(humanoidFootIK);
            p.SetSpeed(0d);
            animationGraph.Connect(p, 0, animationMixer, port);
            return p;
        }
        private void SampleClip(AnimationClipPlayable playable, AnimationClip clip, float time)
        {
            if (!playable.IsValid() || clip == null || clip.length <= 0f) return;
            playable.SetApplyFootIK(humanoidFootIK);
            playable.SetTime(Mathf.Repeat(time, clip.length));
        }
        private void DestroyClipGraph()
        {
            if (animationGraph.IsValid()) animationGraph.Destroy();
            animationGraph = default;
        }
        public void ReleaseAnimation()
        {
            DestroyClipGraph();
            if (controlledAnimator != null && controlledAnimator.applyRootMotion != previousRootMotion)
                controlledAnimator.applyRootMotion = previousRootMotion;
            controlledAnimator = null; parametersCached = false;
        }
    }
}
