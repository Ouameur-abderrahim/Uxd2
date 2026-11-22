using UnityEngine;

namespace Anatomia.Simulation
{
    /// <summary>Pure timing helpers of the animation player (unit tested).</summary>
    public static class AnimationMath
    {
        /// <summary>Local progress 0..1 inside the window [phase, phase + duty] of a cycle (wraps), or -1 outside.</summary>
        public static float Window(float t01, float phase, float duty)
        {
            t01 = Mathf.Repeat(t01, 1f);
            duty = Mathf.Clamp(duty, 0.0001f, 1f);
            if (duty >= 0.9999f) return Mathf.Repeat(t01 - phase, 1f);
            float u = Mathf.Repeat(t01 - phase, 1f);
            return u <= duty ? u / duty : -1f;
        }

        /// <summary>
        /// Activation 0..1. A full-cycle window rises and falls once (cosine); a shorter window
        /// is a single bump (sine), like a contraction.
        /// </summary>
        public static float Envelope(float u, float duty)
        {
            if (u < 0f) return 0f;
            if (duty >= 0.9999f) return 0.5f - 0.5f * Mathf.Cos(u * Mathf.PI * 2f);
            return Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
        }

        /// <summary>Highlight of item <paramref name="index"/> of <paramref name="count"/> when a front is at <paramref name="front01"/>.</summary>
        public static float Wave(float front01, int index, int count)
        {
            if (front01 < 0f || count <= 0) return 0f;
            float x = front01 * count - (index + 0.5f);
            return Mathf.Exp(-x * x * 1.6f);
        }

        /// <summary>Parameter (0..1) of particle <paramref name="k"/> along the path, or -1 when not visible.</summary>
        public static float ParticleParam(float u, int k, int count, float gap = 0.15f)
        {
            if (u < 0f) return -1f;
            float p = u * (1f + (count - 1) * gap) - k * gap;
            return p >= 0f && p <= 1f ? p : -1f;
        }

        /// <summary>Point at parameter <paramref name="p"/> (0..1, by arc length) along a polyline.</summary>
        public static Vector3 AlongPolyline(Vector3[] points, float p)
        {
            if (points == null || points.Length == 0) return Vector3.zero;
            if (points.Length == 1) return points[0];
            float total = 0f;
            for (int i = 1; i < points.Length; i++) total += Vector3.Distance(points[i - 1], points[i]);
            if (total <= 1e-6f) return points[0];
            float d = Mathf.Clamp01(p) * total;
            for (int i = 1; i < points.Length; i++)
            {
                float seg = Vector3.Distance(points[i - 1], points[i]);
                if (d <= seg || i == points.Length - 1) return Vector3.Lerp(points[i - 1], points[i], seg > 0f ? Mathf.Clamp01(d / seg) : 0f);
                d -= seg;
            }
            return points[points.Length - 1];
        }
    }
}
