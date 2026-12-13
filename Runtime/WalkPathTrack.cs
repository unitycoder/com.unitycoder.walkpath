using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace UnityCoder.WalkPath
{
    [TrackColor(0.18f, 0.7f, 0.85f)]
    [TrackClipType(typeof(WalkPathClip))]
    [TrackBindingType(typeof(WalkPathFollower))]
    public sealed class WalkPathTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            var playable = ScriptPlayable<WalkPathMixer>.Create(graph, inputCount);
            var entries = new List<WalkPathMixer.Entry>();
            foreach (TimelineClip clip in GetClips())
                if (clip.asset is WalkPathClip asset) entries.Add(new WalkPathMixer.Entry { asset = asset, clip = clip });
            playable.GetBehaviour().entries = entries;
            return playable;
        }

        public override void GatherProperties(PlayableDirector director, IPropertyCollector driver)
        {
            var follower = director.GetGenericBinding(this) as WalkPathFollower;
            if (follower != null)
            {
                driver.AddFromComponent(follower.gameObject, follower.transform);
                Animator a = follower.ResolveAnimator();
                if (a != null && follower.locomotion == LocomotionMode.AnimationClips)
                {
                    // Register skeletal transforms and clip properties for restoration after preview.
                    foreach (Transform bone in a.GetComponentsInChildren<Transform>(true))
                        driver.AddFromComponent(bone.gameObject, bone);
                    driver.AddFromName(a, "m_ApplyRootMotion");
                    if (follower.idleClip != null) driver.AddFromClip(a.gameObject, follower.idleClip);
                    if (follower.walkClip != null) driver.AddFromClip(a.gameObject, follower.walkClip);
                    if (follower.runClip != null) driver.AddFromClip(a.gameObject, follower.runClip);
                }
            }
            base.GatherProperties(director, driver);
        }
    }

    public sealed class WalkPathMixer : PlayableBehaviour
    {
        internal struct Entry { public WalkPathClip asset; public TimelineClip clip; public double start => clip.start; public double duration => clip.duration; }
        internal List<Entry> entries;
        private WalkPathFollower follower;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            var next = playerData as WalkPathFollower;
            if (follower != next && follower != null) follower.ReleaseAnimation();
            follower = next;
            if (follower == null || follower.path == null || !follower.path.IsValid || entries == null || entries.Count == 0) return;
            double time = playable.GetTime();
            // A gap holds the previous endpoint, or the first start before the first clip.
            // Last-started clip wins if clips overlap; blending is intentionally not supported.
            Entry selected = entries[0];
            foreach (Entry entry in entries)
            {
                if (selected.start > time)
                {
                    if (entry.start < selected.start) selected = entry;
                }
                else if (entry.start <= time && entry.start >= selected.start) selected = entry;
            }
            double local = Math.Max(0d, Math.Min(selected.duration, time - selected.start));
            bool active = time >= selected.start && time < selected.start + selected.duration;
            selected.asset.Evaluate(follower.path.Length, follower.path.closed, local, selected.duration, out float distance, out float direction, out float velocity, out float phase);
            // Use an absolute path-distance gait phase so adjacent clips are easier to join.
            bool multiLap = selected.asset.travel == TimelineTravel.FromTo && follower.path.closed && selected.asset.additionalLaps > 0;
            if (!multiLap && (selected.asset.travel != TimelineTravel.ConstantSpeed || selected.asset.endBehavior == PathEnd.Stop)) phase = distance;
            if (!active) velocity = 0f;
            follower.EvaluateTimeline(distance, direction, velocity, phase, time);
        }
        public override void OnGraphStop(Playable playable) { if (follower != null) follower.ReleaseAnimation(); }
        public override void OnPlayableDestroy(Playable playable) { if (follower != null) follower.ReleaseAnimation(); follower = null; }
    }
}
