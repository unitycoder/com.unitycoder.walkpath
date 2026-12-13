using System.Collections.Generic;
using UnityEngine;

namespace UnityCoder.WalkPath
{
    public enum PathShape { Smooth, Straight }
    public enum PathEnd { Stop, Loop, PingPong }
    public enum SpeedUnit { MetersPerSecond, KilometersPerHour, MilesPerHour }

    public static class PathMath
    {
        public static float ToMetersPerSecond(float speed, SpeedUnit unit)
        {
            switch (unit)
            {
                case SpeedUnit.KilometersPerHour: return speed / 3.6f;
                case SpeedUnit.MilesPerHour: return speed * 0.44704f;
                default: return speed;
            }
        }

        public static float Wrap(float distance, float length, PathEnd end, out float direction)
        {
            direction = 1f;
            if (length <= 0.00001f) return 0f;
            if (end == PathEnd.Loop) return Mathf.Repeat(distance, length);
            if (end == PathEnd.PingPong)
            {
                float phase = Mathf.Repeat(distance, length * 2f);
                direction = phase < length ? 1f : -1f;
                return phase < length ? phase : length * 2f - phase;
            }
            return Mathf.Clamp(distance, 0f, length);
        }
    }

    [AddComponentMenu("Walk Path/Walk Path")]
    [DisallowMultipleComponent]
    public sealed class WalkPath : MonoBehaviour
    {
        [SerializeField] private List<Vector3> waypoints = new List<Vector3>();
        public PathShape shape = PathShape.Smooth;
        public bool closed;
        [Range(0f, 1f)] public float cornerSmoothness = 0.65f;
        [Range(4, 128)] public int samplesPerSegment = 32;
        public bool showWhenUnselected = true;
        public Color pathColor = new Color(0.2f, 0.85f, 1f, 1f);

        private readonly List<Vector3> samples = new List<Vector3>();
        private readonly List<float> distances = new List<float>();
        private Matrix4x4 lastMatrix;
        private bool dirty = true;
        private float length;
        private PathShape lastShape;
        private bool lastClosed;
        private float lastSmoothness;
        private int lastSteps;

        public int PointCount => waypoints.Count;
        public float Length { get { EnsureCache(); return length; } }
        public int SampleCount { get { EnsureCache(); return samples.Count; } }
        public bool IsValid => PointCount >= 2 && Length > 0.00001f;
        public Vector3 GetPoint(int index) => transform.TransformPoint(waypoints[index]);
        public Vector3 GetSample(int index) { EnsureCache(); return samples[index]; }
        public void AddPoint(Vector3 world) { waypoints.Add(transform.InverseTransformPoint(world)); Invalidate(); }
        public void InsertPoint(int index, Vector3 world) { waypoints.Insert(index, transform.InverseTransformPoint(world)); Invalidate(); }
        public void SetPoint(int index, Vector3 world) { waypoints[index] = transform.InverseTransformPoint(world); Invalidate(); }
        public void RemovePoint(int index) { waypoints.RemoveAt(index); Invalidate(); }
        public void ClearPoints() { waypoints.Clear(); Invalidate(); }
        public void ReversePoints() { waypoints.Reverse(); Invalidate(); }
        public void Invalidate() { dirty = true; }
        private void OnValidate() { Invalidate(); }
        private void OnEnable() { Invalidate(); }

        private Vector3 Point(int index)
        {
            if (closed) index = (index % PointCount + PointCount) % PointCount;
            else index = Mathf.Clamp(index, 0, PointCount - 1);
            return GetPoint(index);
        }

        private Vector3 EvaluateSegment(int segment, float t)
        {
            Vector3 a = Point(segment), b = Point(segment + 1);
            if (shape == PathShape.Straight || (b - a).sqrMagnitude < 1e-10f) return Vector3.Lerp(a, b, t);
            // Hermite tangents with a length limit to reduce overshoot at unevenly spaced points.
            Vector3 prev = Point(segment - 1), next = Point(segment + 2);
            float chord = Vector3.Distance(a, b);
            Vector3 m0 = !closed && segment == 0 ? b - a : (b - prev) * 0.5f;
            Vector3 m1 = !closed && segment == PointCount - 2 ? b - a : (next - a) * 0.5f;
            m0 = Vector3.ClampMagnitude(m0, chord) * Mathf.Clamp01(cornerSmoothness);
            m1 = Vector3.ClampMagnitude(m1, chord) * Mathf.Clamp01(cornerSmoothness);
            float t2 = t * t, t3 = t2 * t;
            return (2f*t3 - 3f*t2 + 1f)*a + (t3 - 2f*t2 + t)*m0
                + (-2f*t3 + 3f*t2)*b + (t3 - t2)*m1;
        }

        private void EnsureCache()
        {
            Matrix4x4 matrix = transform.localToWorldMatrix;
            if (!dirty && matrix.Equals(lastMatrix) && lastShape == shape && lastClosed == closed
                && lastSmoothness == cornerSmoothness && lastSteps == samplesPerSegment) return;
            lastShape = shape; lastClosed = closed; lastSmoothness = cornerSmoothness; lastSteps = samplesPerSegment;
            dirty = false;
            lastMatrix = matrix;
            samples.Clear(); distances.Clear(); length = 0f;
            if (PointCount == 0) return;
            samples.Add(GetPoint(0)); distances.Add(0f);
            int segments = PointCount < 2 ? 0 : (closed ? PointCount : PointCount - 1);
            int steps = shape == PathShape.Straight ? 1 : Mathf.Clamp(samplesPerSegment, 4, 128);
            for (int i = 0; i < segments; i++)
            {
                for (int j = 1; j <= steps; j++)
                {
                    Vector3 p = EvaluateSegment(i, (float)j / steps);
                    float delta = Vector3.Distance(samples[samples.Count - 1], p);
                    if (delta <= 0.000001f) continue;
                    length += delta;
                    samples.Add(p); distances.Add(length);
                }
            }
        }

        public Vector3 EvaluatePosition(float normalized) => EvaluateDistance(Mathf.Clamp01(normalized) * Length);
        public Vector3 EvaluateDistance(float distance)
        {
            EnsureCache();
            if (samples.Count == 0) return transform.position;
            if (samples.Count == 1 || distance <= 0f) return samples[0];
            if (distance >= length) return samples[samples.Count - 1];
            int index = distances.BinarySearch(distance);
            if (index >= 0) return samples[index];
            int hi = ~index, lo = hi - 1;
            float t = (distance - distances[lo]) / (distances[hi] - distances[lo]);
            return Vector3.LerpUnclamped(samples[lo], samples[hi], t);
        }

        public Vector3 EvaluateTangent(float distance, float lookAhead = 0.25f)
        {
            float len = Length;
            if (len <= 0.00001f) return transform.forward;
            float step = Mathf.Clamp(lookAhead, 0.001f, len * 0.25f);
            float a = distance - step, b = distance + step;
            if (closed) { a = Mathf.Repeat(a, len); b = Mathf.Repeat(b, len); }
            Vector3 v = EvaluateDistance(b) - EvaluateDistance(a);
            return v.sqrMagnitude > 1e-10f ? v.normalized : transform.forward;
        }

        private void OnDrawGizmos() { if (showWhenUnselected) DrawPath(); }
        private void OnDrawGizmosSelected() { if (!showWhenUnselected) DrawPath(); }
        private void DrawPath()
        {
            EnsureCache();
            Gizmos.color = pathColor;
            for (int i = 1; i < samples.Count; i++) Gizmos.DrawLine(samples[i-1], samples[i]);
            for (int i = 0; i < PointCount; i++) Gizmos.DrawSphere(GetPoint(i), 0.08f);
        }
    }
}
