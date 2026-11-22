using Anatomia.Core;
using UnityEngine;

namespace Anatomia.Simulation
{
    /// <summary>
    /// Pure breathing-cycle math. The cycle is split into an active inspiration (default 40 %)
    /// and a longer, passive expiration (60 %), i.e. an I:E ratio of 1:1.5 as in quiet breathing.
    /// </summary>
    public static class BreathingCycle
    {
        public const float DefaultInspiratoryFraction = 0.4f;
        public const float DefaultBreathsPerMinute = 14f; // typical for a 10–15 year old at rest

        /// <summary>Inflation amount in [0,1] for a cycle phase in [0,1).</summary>
        public static float Amount(float phase01, float inspiratoryFraction = DefaultInspiratoryFraction)
        {
            float t = Mathf.Repeat(phase01, 1f);
            float ti = Mathf.Clamp(inspiratoryFraction, 0.1f, 0.9f);
            if (t < ti) return 0.5f - 0.5f * Mathf.Cos(Mathf.PI * t / ti);
            return 0.5f + 0.5f * Mathf.Cos(Mathf.PI * (t - ti) / (1f - ti));
        }

        public static BreathingPhase Phase(float phase01, float inspiratoryFraction = DefaultInspiratoryFraction)
            => Mathf.Repeat(phase01, 1f) < Mathf.Clamp(inspiratoryFraction, 0.1f, 0.9f) ? BreathingPhase.Inspiration : BreathingPhase.Expiration;

        public static float CycleSeconds(float breathsPerMinute, float speed)
            => 60f / Mathf.Max(1f, breathsPerMinute) / Mathf.Max(0.05f, speed);

        /// <summary>GLSL-style smoothstep (Unity's Mathf.SmoothStep has different semantics).</summary>
        public static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>Anatomical axes of the thorax expressed in the model root space (root is upright, +Y = superior).</summary>
    public struct ThoraxFrame
    {
        public Vector3 Up;
        public Vector3 Anterior;
        public Vector3 Lateral;
        public Vector3 SpineCenter;
        public Vector3 SternumCenter;

        public static ThoraxFrame Compute(Vector3 spineCenter, Vector3 sternumCenter)
        {
            var up = Vector3.up;
            var ant = Vector3.ProjectOnPlane(sternumCenter - spineCenter, up);
            if (ant.sqrMagnitude < 1e-8f) ant = Vector3.forward;
            ant.Normalize();
            return new ThoraxFrame
            {
                Up = up,
                Anterior = ant,
                Lateral = Vector3.Cross(up, ant).normalized,
                SpineCenter = spineCenter,
                SternumCenter = sternumCenter
            };
        }
    }
}
