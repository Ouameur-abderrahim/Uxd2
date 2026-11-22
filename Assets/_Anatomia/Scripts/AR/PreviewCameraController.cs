using UnityEngine;

namespace Anatomia.AR
{
    /// <summary>
    /// Orbit camera for the non-AR 3D mode (desktop development preview and "3D view" on devices):
    /// orbit, zoom, pan, smooth focus on a selected organ, reset.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PreviewCameraController : MonoBehaviour
    {
        [SerializeField] float m_OrbitSpeed = 0.25f;   // degrees per pixel
        [SerializeField] float m_PanSpeed = 0.0015f;   // fraction of distance per pixel
        [SerializeField] Vector2 m_PitchLimits = new Vector2(-75f, 80f);
        [SerializeField] Vector2 m_DistanceLimits = new Vector2(0.12f, 7f);
        [SerializeField] float m_Smoothing = 10f;

        Camera m_Camera;
        Vector3 m_Target, m_TargetGoal;
        float m_Yaw, m_YawGoal;
        float m_Pitch = 8f, m_PitchGoal = 8f;
        float m_Distance = 1f, m_DistanceGoal = 1f;
        Bounds m_HomeBounds;
        bool m_HasHome;
        Vector2 m_ViewOffset, m_ViewOffsetGoal;
        float m_Zoom = 1f, m_ZoomGoal = 1f;

        public Camera Camera => m_Camera != null ? m_Camera : (m_Camera = GetComponent<Camera>());

        void Awake() => m_Camera = GetComponent<Camera>();

        /// <summary>Frames the whole model from the front.</summary>
        public void Frame(Bounds bounds, bool instant = false)
        {
            m_HomeBounds = bounds;
            m_HasHome = true;
            m_TargetGoal = bounds.center;
            m_YawGoal = 0f;
            m_PitchGoal = 8f;
            m_DistanceGoal = FitDistance(bounds, 1.15f);
            if (instant) Snap();
        }

        public enum ViewPreset { Front, Back, Left, Right, Top, Bottom }

        /// <summary>Yaw/pitch of an anatomical view. "Left" shows the patient's left side.</summary>
        public static Vector2 PresetAngles(ViewPreset preset)
        {
            switch (preset)
            {
                case ViewPreset.Back: return new Vector2(180f, 5f);
                // Patient's left is -X: the camera goes to -X and looks towards +X.
                case ViewPreset.Left: return new Vector2(-90f, 5f);
                case ViewPreset.Right: return new Vector2(90f, 5f);
                case ViewPreset.Top: return new Vector2(0f, 80f);
                case ViewPreset.Bottom: return new Vector2(0f, -75f);
                default: return new Vector2(0f, 8f);
            }
        }

        public void SetView(ViewPreset preset)
        {
            var a = PresetAngles(preset);
            m_YawGoal = a.x;
            m_PitchGoal = Mathf.Clamp(a.y, m_PitchLimits.x, m_PitchLimits.y);
            if (m_HasHome)
            {
                m_TargetGoal = m_HomeBounds.center;
                m_DistanceGoal = FitDistance(m_HomeBounds, 1.15f);
            }
        }

        public void ResetView(bool instant = false)
        {
            if (m_HasHome) Frame(m_HomeBounds, instant);
        }

        /// <summary>Smoothly centres the camera on an organ and fits it on screen.</summary>
        public void Focus(Bounds bounds)
        {
            m_TargetGoal = bounds.center;
            m_DistanceGoal = Mathf.Clamp(FitDistance(bounds, 1.6f), m_DistanceLimits.x, m_DistanceLimits.y);
        }

        /// <summary>
        /// Moves the framed model inside the part of the screen left free by UI panels.
        /// <paramref name="offset"/> is a fraction of the screen (x > 0 = right, y > 0 = up);
        /// <paramref name="zoom"/> &gt; 1 moves the camera back.
        /// </summary>
        public void SetViewport(Vector2 offset, float zoom = 1f)
        {
            m_ViewOffsetGoal = offset;
            m_ZoomGoal = Mathf.Clamp(zoom, 0.5f, 2f);
        }

        float FitDistance(Bounds b, float margin)
        {
            float vHalf = Camera.fieldOfView * Mathf.Deg2Rad * 0.5f;
            float hHalf = Mathf.Atan(Mathf.Tan(vHalf) * Camera.aspect);
            float dv = Mathf.Max(0.01f, b.extents.y) * margin / Mathf.Tan(vHalf);
            float dh = Mathf.Max(0.01f, Mathf.Max(b.extents.x, b.extents.z)) * margin / Mathf.Tan(hHalf);
            return Mathf.Clamp(Mathf.Max(dv, dh) + b.extents.z, m_DistanceLimits.x, m_DistanceLimits.y);
        }

        public void Orbit(Vector2 deltaPixels)
        {
            m_YawGoal += deltaPixels.x * m_OrbitSpeed;
            m_PitchGoal = Mathf.Clamp(m_PitchGoal - deltaPixels.y * m_OrbitSpeed, m_PitchLimits.x, m_PitchLimits.y);
        }

        public void Yaw(float degrees) => m_YawGoal += degrees;

        public void Pitch(float degrees) => m_PitchGoal = Mathf.Clamp(m_PitchGoal + degrees, m_PitchLimits.x, m_PitchLimits.y);

        public float YawAngle => m_YawGoal;
        public float PitchAngle => m_PitchGoal;

        public void Zoom(float pinchFactor)
        {
            if (pinchFactor <= 0f) return;
            m_DistanceGoal = Mathf.Clamp(m_DistanceGoal / pinchFactor, m_DistanceLimits.x, m_DistanceLimits.y);
        }

        public void Pan(Vector2 deltaPixels)
        {
            var t = transform;
            m_TargetGoal -= (t.right * deltaPixels.x + t.up * deltaPixels.y) * m_PanSpeed * m_Distance;
        }

        void Snap()
        {
            m_Target = m_TargetGoal; m_Yaw = m_YawGoal; m_Pitch = m_PitchGoal; m_Distance = m_DistanceGoal;
            m_ViewOffset = m_ViewOffsetGoal; m_Zoom = m_ZoomGoal;
            ApplyTransform();
        }

        void LateUpdate()
        {
            float k = 1f - Mathf.Exp(-m_Smoothing * Time.unscaledDeltaTime);
            m_Target = Vector3.Lerp(m_Target, m_TargetGoal, k);
            m_Yaw = Mathf.Lerp(m_Yaw, m_YawGoal, k);
            m_Pitch = Mathf.Lerp(m_Pitch, m_PitchGoal, k);
            m_Distance = Mathf.Lerp(m_Distance, m_DistanceGoal, k);
            m_ViewOffset = Vector2.Lerp(m_ViewOffset, m_ViewOffsetGoal, k);
            m_Zoom = Mathf.Lerp(m_Zoom, m_ZoomGoal, k);
            ApplyTransform();
        }

        void ApplyTransform()
        {
            // Yaw 0 looks at the model from +Z (the model's anterior side faces +Z).
            var rot = Quaternion.Euler(m_Pitch, m_Yaw + 180f, 0f);
            float d = m_Distance * m_Zoom;
            float h = 2f * d * Mathf.Tan(Camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            float w = h * Camera.aspect;
            // Looking at a point offset opposite to the desired screen offset moves the model on screen.
            var look = m_Target - rot * Vector3.right * (m_ViewOffset.x * w) - rot * Vector3.up * (m_ViewOffset.y * h);
            transform.SetPositionAndRotation(look - rot * Vector3.forward * d, rot);
        }
    }
}
