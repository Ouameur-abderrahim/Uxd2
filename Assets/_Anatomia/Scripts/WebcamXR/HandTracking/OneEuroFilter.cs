using UnityEngine;

namespace Anatomia.WebcamXR.HandTracking
{
    /// <summary>
    /// One Euro filter (Casiez et al., 2012): adaptive low-pass filter, smooth at low speed and
    /// responsive at high speed. Used for temporal smoothing of hand landmarks.
    /// </summary>
    public class OneEuroFilter2
    {
        public float MinCutoff = 1.2f, Beta = 8f, DCutoff = 1f;
        Vector2 m_X, m_Dx;
        bool m_Init;

        static float Alpha(float cutoff, float dt)
        {
            float tau = 1f / (2f * Mathf.PI * cutoff);
            return 1f / (1f + tau / Mathf.Max(1e-4f, dt));
        }

        public void Reset() => m_Init = false;

        public Vector2 Filter(Vector2 x, float dt)
        {
            if (!m_Init) { m_Init = true; m_X = x; m_Dx = Vector2.zero; return x; }
            var dx = (x - m_X) / Mathf.Max(1e-4f, dt);
            m_Dx = Vector2.Lerp(m_Dx, dx, Alpha(DCutoff, dt));
            float cutoff = MinCutoff + Beta * m_Dx.magnitude;
            m_X = Vector2.Lerp(m_X, x, Alpha(cutoff, dt));
            return m_X;
        }
    }
}
