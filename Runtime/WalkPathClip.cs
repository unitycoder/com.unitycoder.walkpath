using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace UnityCoder.WalkPath
{
    public enum TimelineTravel { FromTo, ConstantSpeed, Hold }

    [Serializable]
    public sealed class WalkPathClip : PlayableAsset, ITimelineClipAsset
    {
        public TimelineTravel travel = TimelineTravel.FromTo;
        [Range(0f, 1f)] public float startPosition;
        [Range(0f, 1f)] public float endPosition = 1f;
        [Tooltip("Signed speed. Negative values travel backwards.")] public float speed = 5f;
        public SpeedUnit speedUnit = SpeedUnit.KilometersPerHour;
        public PathEnd endBehavior = PathEnd.Stop;
        [Min(0), Tooltip("Extra complete laps in From To mode. Requires a closed path. Direction follows Start and End Position; equal positions travel forward.")]
        public int additionalLaps;
        [Tooltip("Progress over the clip duration. X is normalized time, Y is normalized travel.")]
        public AnimationCurve easing = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        public override double duration => 5d;
        public ClipCaps clipCaps => ClipCaps.None;
        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);

        internal void Evaluate(float length, bool closed, double localTime, double duration, out float distance, out float direction, out float velocity, out float phase)
        {
            float start = Mathf.Clamp01(startPosition) * length;
            float t = Mathf.Clamp((float)localTime, 0f, Mathf.Max(0f, (float)duration));
            direction = 1f; velocity = 0f; phase = 0f; distance = start;
            if (travel == TimelineTravel.Hold || length <= 0.00001f) return;
            if (travel == TimelineTravel.ConstantSpeed)
            {
                float v = PathMath.ToMetersPerSecond(speed, speedUnit);
                float raw = start + v * t;
                distance = PathMath.Wrap(raw, length, endBehavior, out float wrapDirection);
                direction = (v < 0f ? -1f : 1f) * wrapDirection;
                velocity = Mathf.Abs(v);
                phase = Mathf.Abs(raw - start);
                if (endBehavior == PathEnd.Stop)
                {
                    phase = Mathf.Abs(distance - start);
                    if ((v >= 0f && raw >= length) || (v < 0f && raw <= 0f)) velocity = 0f;
                }
                return;
            }
            float seconds = Mathf.Max(0.00001f, (float)duration);
            float u = Mathf.Clamp01(t / seconds);
            float end = Mathf.Clamp01(endPosition) * length;
            int laps = closed ? Mathf.Max(0, additionalLaps) : 0;
            if (laps > 0) end += (end < start ? -1f : 1f) * length * laps;
            float progress = Progress(u);
            float rawDistance = Mathf.Lerp(start, end, progress);
            distance = laps > 0 ? Mathf.Repeat(rawDistance, length) : rawDistance;
            float a = Mathf.Max(0f, u - 0.001f), b = Mathf.Min(1f, u + 0.001f);
            float derivative = (end - start) * (Progress(b) - Progress(a)) / Mathf.Max(0.00001f, (b - a) * seconds);
            direction = Mathf.Abs(derivative) > 0.00001f ? Mathf.Sign(derivative) : (end < start ? -1f : 1f);
            velocity = Mathf.Abs(derivative);
            phase = laps > 0 ? start + Mathf.Abs(rawDistance - start) : Mathf.Abs(distance - start);
        }
        private float Progress(float t) => easing == null || easing.length == 0 ? t : Mathf.Clamp01(easing.Evaluate(t));
    }

}
