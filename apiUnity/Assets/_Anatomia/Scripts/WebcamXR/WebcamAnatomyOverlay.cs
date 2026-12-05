using UnityEngine;

namespace Anatomia.WebcamXR
{
    /// <summary>
    /// Manual placement of the anatomy model over the live webcam image. The camera is fixed (a
    /// webcam provides no pose); the model is moved in front of it: rotate (yaw/pitch), translate in
    /// the image plane, push/pull in depth and scale. Used by mouse/keyboard, touch and hand gestures.
    /// </summary>
    public class WebcamAnatomyOverlay : MonoBehaviour
    {
        [SerializeField] Camera m_Camera;
        [SerializeField] Transform m_ModelAnchor;
        [SerializeField] float m_DefaultDistance = 1.6f;
        [SerializeField] float m_DefaultScale = 0.55f;
        [SerializeField] Vector2 m_ScaleLimits = new Vector2(0.08f, 2f);
        [SerializeField] Vector2 m_DistanceLimits = new Vector2(0.4f, 4f);
        [SerializeField] float m_RotateSpeed = 0.3f;      // degrees per pixel
        [SerializeField] float m_Smoothing = 14f;
        [Tooltip("Approximate vertical field of view of a laptop webcam.")]
        [SerializeField] float m_WebcamFov = 45f;

        Vector3 m_Offset, m_OffsetGoal;     // camera space: x right, y up, z forward (distance)
        float m_Yaw, m_YawGoal, m_Pitch, m_PitchGoal;
        float m_Scale, m_ScaleGoal;
        float m_ModelHeight = 1.75f;
        bool m_Active;

        public bool Active => m_Active;
        public float Scale => m_ScaleGoal;
        public float Yaw => m_YawGoal;
        public Vector3 Offset => m_OffsetGoal;

        public void Configure(Camera cam, Transform anchor) { m_Camera = cam; m_ModelAnchor = anchor; }

        /// <summary>Starts controlling the anchor. <paramref name="modelHeight"/> = unscaled model height (m).</summary>
        public void Activate(float modelHeight)
        {
            m_ModelHeight = Mathf.Max(0.1f, modelHeight);
            m_Active = true;
            if (m_Camera != null)
            {
                m_Camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                m_Camera.fieldOfView = m_WebcamFov;
            }
            ResetPlacement(true);
        }

        /// <summary>
        /// Starts body-follow control without touching the camera (VR simulation: the head camera
        /// keeps its pose). The anchor stays where it is until a follow target arrives.
        /// </summary>
        public void ActivateFollowOnly()
        {
            m_Active = true;
            if (m_ModelAnchor != null) { m_CurPos = m_ModelAnchor.position; m_CurRot = m_ModelAnchor.rotation; m_CurScale = m_ModelAnchor.localScale; }
        }

        public void Deactivate() { m_Active = false; StopFollow(); }

        // ---------------- body follow (driven by BodyAnatomyFitter) ----------------
        bool m_Following, m_FollowSnap;
        Vector3 m_FollowPos, m_FollowPivot, m_FollowScale = Vector3.one;
        Quaternion m_FollowRot = Quaternion.identity;
        Vector3 m_CurPos, m_CurScale = Vector3.one;
        Quaternion m_CurRot = Quaternion.identity;
        float m_FollowScaleMul = 1f;
        Vector3 m_FollowShift;   // camera space, metres

        /// <summary>True while the anatomy is laid over the detected person.</summary>
        public bool Following => m_Following;

        /// <summary>
        /// Drives the anchor towards a body-fitted pose (world space). <paramref name="pivot"/> is the
        /// torso point the user's scale adjustment keeps fixed. Manual moves and scaling then act as a
        /// fine calibration on top of the tracked pose; the orientation always comes from the real
        /// body (the person turns, the anatomy turns), so rotate inputs are ignored while following.
        /// </summary>
        public void SetFollowTarget(Vector3 position, Quaternion rotation, Vector3 scale, Vector3 pivot)
        {
            if (!m_Following) { m_Following = true; m_FollowSnap = true; }
            m_FollowPos = position; m_FollowRot = rotation; m_FollowScale = scale; m_FollowPivot = pivot;
        }

        public void StopFollow()
        {
            if (!m_Following) return;
            m_Following = false;
            // hand back to manual placement where the body was, upright and unmirrored
            if (m_Camera != null && m_ModelAnchor != null)
            {
                var local = m_Camera.transform.InverseTransformPoint(m_ModelAnchor.position);
                m_ScaleGoal = m_Scale = Mathf.Clamp(Mathf.Abs(m_ModelAnchor.localScale.y), m_ScaleLimits.x, m_ScaleLimits.y);
                m_OffsetGoal = m_Offset = new Vector3(local.x, local.y, Mathf.Clamp(local.z, m_DistanceLimits.x, m_DistanceLimits.y));
                m_YawGoal = m_Yaw = 0f; m_PitchGoal = m_Pitch = 0f;
                Apply();
            }
        }

        void ResetFollowAdjust() { m_FollowScaleMul = 1f; m_FollowShift = Vector3.zero; }

        public void ResetPlacement(bool instant = false)
        {
            ResetFollowAdjust();
            if (m_Following) return;
            // Fit ~80 % of the image height at the default distance.
            float visibleH = 2f * m_DefaultDistance * Mathf.Tan(m_WebcamFov * Mathf.Deg2Rad * 0.5f);
            m_ScaleGoal = Mathf.Clamp(Mathf.Min(m_DefaultScale, visibleH * 0.8f / m_ModelHeight), m_ScaleLimits.x, m_ScaleLimits.y);
            m_OffsetGoal = new Vector3(0f, -0.5f * m_ModelHeight * m_ScaleGoal, m_DefaultDistance);
            m_YawGoal = 0f; m_PitchGoal = 0f;
            if (instant) { m_Offset = m_OffsetGoal; m_Yaw = 0f; m_Pitch = 0f; m_Scale = m_ScaleGoal; Apply(); }
        }

        public void Rotate(Vector2 deltaPixels)
        {
            if (m_Following) return; // the real body drives the orientation
            m_YawGoal += deltaPixels.x * m_RotateSpeed;
            m_PitchGoal = Mathf.Clamp(m_PitchGoal - deltaPixels.y * m_RotateSpeed, -80f, 80f);
        }

        public void RotateYaw(float degrees) { if (!m_Following) m_YawGoal += degrees; }

        /// <summary>Moves the model in the image plane by a screen-space delta (pixels).</summary>
        public void MoveScreen(Vector2 deltaPixels)
        {
            if (m_Camera == null) return;
            float h = 2f * Depth * Mathf.Tan(m_Camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            float perPixel = h / Mathf.Max(1, Screen.height);
            if (m_Following) { m_FollowShift += new Vector3(deltaPixels.x * perPixel, deltaPixels.y * perPixel, 0f); return; }
            m_OffsetGoal.x += deltaPixels.x * perPixel;
            m_OffsetGoal.y += deltaPixels.y * perPixel;
        }

        /// <summary>Moves the model in the image plane by a normalized delta (fraction of the image).</summary>
        public void MoveNormalized(Vector2 delta01)
        {
            if (m_Camera == null) return;
            float h = 2f * Depth * Mathf.Tan(m_Camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            if (m_Following) { m_FollowShift += new Vector3(delta01.x * h * m_Camera.aspect, delta01.y * h, 0f); return; }
            m_OffsetGoal.x += delta01.x * h * m_Camera.aspect;
            m_OffsetGoal.y += delta01.y * h;
        }

        float Depth => m_Following && m_Camera != null ? Mathf.Max(0.2f, m_Camera.transform.InverseTransformPoint(m_FollowPivot).z) : m_OffsetGoal.z;

        public void MoveDepth(float metres)
        {
            if (!m_Following) m_OffsetGoal.z = Mathf.Clamp(m_OffsetGoal.z + metres, m_DistanceLimits.x, m_DistanceLimits.y);
        }

        public void ScaleBy(float factor)
        {
            if (factor <= 0f) return;
            if (m_Following) { m_FollowScaleMul = Mathf.Clamp(m_FollowScaleMul * factor, 0.5f, 2f); return; }
            m_ScaleGoal = Mathf.Clamp(m_ScaleGoal * factor, m_ScaleLimits.x, m_ScaleLimits.y);
        }

        void LateUpdate()
        {
            if (!m_Active) return;
            float k = 1f - Mathf.Exp(-m_Smoothing * Time.unscaledDeltaTime);
            if (m_Following) { ApplyFollow(k); return; }
            m_Offset = Vector3.Lerp(m_Offset, m_OffsetGoal, k);
            m_Yaw = Mathf.Lerp(m_Yaw, m_YawGoal, k);
            m_Pitch = Mathf.Lerp(m_Pitch, m_PitchGoal, k);
            m_Scale = Mathf.Lerp(m_Scale, m_ScaleGoal, k);
            Apply();
        }

        void ApplyFollow(float k)
        {
            if (m_Camera == null || m_ModelAnchor == null) return;
            var shift = m_Camera.transform.TransformVector(m_FollowShift);
            // user adjustments on top of the tracked pose: scale about the torso, then shift in the
            // image plane. The orientation is the real body's own (no manual turn).
            var pos = m_FollowPivot + (m_FollowPos - m_FollowPivot) * m_FollowScaleMul + shift;
            var rotGoal = m_FollowRot;
            var scale = m_FollowScale * m_FollowScaleMul;
            if (m_FollowSnap || Mathf.Sign(scale.x) != Mathf.Sign(m_CurScale.x))
            {
                m_FollowSnap = false;
                m_CurPos = pos; m_CurRot = rotGoal; m_CurScale = scale;
            }
            else
            {
                m_CurPos = Vector3.Lerp(m_CurPos, pos, k);
                m_CurRot = Quaternion.Slerp(m_CurRot, rotGoal, k);
                m_CurScale = Vector3.Lerp(m_CurScale, scale, k);
            }
            m_ModelAnchor.SetPositionAndRotation(m_CurPos, m_CurRot);
            m_ModelAnchor.localScale = m_CurScale;
        }

        void Apply()
        {
            if (m_Camera == null || m_ModelAnchor == null) return;
            var cam = m_Camera.transform;
            // The model's anterior side (+Z) faces the camera at yaw 0.
            var facing = Quaternion.LookRotation(-cam.forward, cam.up);
            var rot = facing * Quaternion.Euler(m_Pitch, m_Yaw, 0f);
            // Pivot around the model's mid-height so rotations look natural.
            var mid = Vector3.up * (0.5f * m_ModelHeight * m_Scale);
            var basePos = cam.position + cam.right * m_Offset.x + cam.up * (m_Offset.y + 0.5f * m_ModelHeight * m_Scale) + cam.forward * m_Offset.z;
            m_ModelAnchor.SetPositionAndRotation(basePos - rot * mid, rot);
            m_ModelAnchor.localScale = Vector3.one * m_Scale;
        }
    }
}
