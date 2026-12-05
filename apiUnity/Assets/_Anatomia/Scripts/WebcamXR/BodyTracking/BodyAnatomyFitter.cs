using System;
using Anatomia.Anatomy;
using UnityEngine;

namespace Anatomia.WebcamXR.BodyTracking
{
    /// <summary>
    /// "Corps réel" mode of Webcam XR: lays the anatomy over the person facing the webcam, live.
    /// Each frame the BlazePose shoulders and hips are projected through the webcam background
    /// (mirroring and cropping included), the depth is estimated from the metric shoulder width,
    /// and <see cref="BodyFitMath"/> gives the anchor transform that <see cref="WebcamAnatomyOverlay"/>
    /// then follows. Hands, mouse and touch keep working on top (pinch to select an organ).
    /// </summary>
    public class BodyAnatomyFitter : MonoBehaviour
    {
        [SerializeField] BodyPoseTracker m_Tracker;
        [SerializeField] WebcamAnatomyOverlay m_Overlay;
        [SerializeField] WebcamBackground m_Background;
        [SerializeField] WebcamManager m_Webcam;
        [SerializeField] Camera m_Camera;
        [SerializeField] Transform m_ModelAnchor;
        [SerializeField, Range(0.2f, 0.9f)] float m_MinVisibility = 0.5f;
        [Tooltip("Fallback distance (m) when the shoulder width cannot be measured.")]
        [SerializeField] float m_DefaultDepth = 1.4f;
        [SerializeField] Vector2 m_DepthLimits = new Vector2(0.45f, 3.5f);

        Func<AnatomyModel> m_ModelGetter;
        AnatomyModel m_CalibratedModel;
        BodyCalibration m_Calibration;
        float m_Depth;
        int m_LastFrame = -1;

        public bool Enabled { get; private set; }
        /// <summary>True when a person is currently tracked and the anatomy is laid on them.</summary>
        public bool PersonInView { get; private set; }
        public BodyPoseTracker Tracker => m_Tracker;
        /// <summary>Estimated distance (m) between the camera and the tracked person.</summary>
        public float Depth => m_Depth > 0f ? m_Depth : m_DefaultDepth;

        public void SetModelGetter(Func<AnatomyModel> getter) => m_ModelGetter = getter;

        public void Configure(BodyPoseTracker tracker, WebcamAnatomyOverlay overlay, WebcamBackground background, WebcamManager webcam, Camera cam, Transform anchor)
        {
            m_Tracker = tracker; m_Overlay = overlay; m_Background = background; m_Webcam = webcam; m_Camera = cam; m_ModelAnchor = anchor;
        }

        /// <summary>Starts laying the model on the person. Returns false if the model has no usable skeleton.</summary>
        public bool Begin(IWebcamFrameSource frames)
        {
            var model = m_ModelGetter?.Invoke();
            if (!Calibrate(model)) { Debug.Log("[Anatomia] Body fit: the active model has no humerus to calibrate on."); return false; }
            if (m_Tracker == null || !m_Tracker.StartTracking(frames)) return false;
            Enabled = true; PersonInView = false; m_Depth = m_DefaultDepth; m_LastFrame = -1;
            return true;
        }

        public void End()
        {
            Enabled = false; PersonInView = false;
            m_Tracker?.StopTracking();
            m_Overlay?.StopFollow();
        }

        bool Calibrate(AnatomyModel model)
        {
            m_CalibratedModel = null;
            if (model == null || !BodyFitMath.TryCalibrate(model, m_ModelAnchor, out m_Calibration)) return false;
            m_CalibratedModel = model;
            Debug.Log($"[Anatomia] Body fit calibrated: shoulders {m_Calibration.ShoulderWidth:0.000} m apart, torso {m_Calibration.TorsoLength:0.000} m (hips from bones: {m_Calibration.HasHips}).");
            return true;
        }

        void Update()
        {
            if (!Enabled || m_Tracker == null || m_Overlay == null || m_Camera == null || m_Background == null) return;
            var model = m_ModelGetter?.Invoke();
            if (model != m_CalibratedModel && !Calibrate(model)) { End(); return; }
            if (m_Tracker.FrameId == m_LastFrame) return;
            m_LastFrame = m_Tracker.FrameId;
            var pose = m_Tracker.Pose;
            PersonInView = pose != null && TryMeasure(pose, out var measure) && Apply(measure);
        }

        Vector3 Direction(Vector3 imagePoint)
        {
            var vp = m_Background.ImageToViewport(new Vector2(imagePoint.x, imagePoint.y));
            var ray = m_Camera.ViewportPointToRay(new Vector3(vp.x, vp.y, 0f));
            return m_Camera.transform.InverseTransformDirection(ray.direction);
        }

        static Vector3 AtDepth(Vector3 dir, float depth) => dir / Mathf.Max(1e-4f, dir.z) * depth;

        // metric world landmark (x right, y down, z away; hip-centred) → camera space, mirrored like the display
        static Vector3 ToCamera(Vector3 w, bool mirrored) => new Vector3(mirrored ? -w.x : w.x, -w.y, w.z);

        bool TryMeasure(PoseData pose, out BodyMeasure m)
        {
            m = default;
            // Turning sideways hides the far shoulder: one visible shoulder is enough, BlazePose still
            // predicts the hidden one and the metric 3D landmarks give the turn.
            bool lv = pose.IsVisible(PoseJoint.LeftShoulder, m_MinVisibility), rv = pose.IsVisible(PoseJoint.RightShoulder, m_MinVisibility);
            if (!lv && !rv) return false;
            bool mirrored = m_Webcam != null && m_Webcam.Mirror;
            var dl = Direction(pose.Landmarks[PoseJoint.LeftShoulder]);
            var dr = Direction(pose.Landmarks[PoseJoint.RightShoulder]);
            var w = pose.World[PoseJoint.LeftShoulder] - pose.World[PoseJoint.RightShoulder];
            // Depth from the metric shoulder width seen in the image plane. Turned past ~60° that width
            // gets too small to be reliable: keep the last depth.
            float planar = new Vector2(w.x, w.y).magnitude;
            if (lv && rv && planar > 0.5f * w.magnitude && planar > 0.12f)
            {
                float depth = BodyFitMath.EstimateDepth(dl, dr, planar);
                if (depth > 0f) m_Depth = Mathf.Lerp(m_Depth <= 0f ? depth : m_Depth, Mathf.Clamp(depth, m_DepthLimits.x, m_DepthLimits.y), 0.25f);
            }
            if (m_Depth <= 0f) m_Depth = m_DefaultDepth;

            // shoulder midpoint from the image, shoulder axis from the metric 3D landmarks: stays correct
            // from facing the camera to side-on (and back to the camera)
            var mid = AtDepth(Direction((pose.Landmarks[PoseJoint.LeftShoulder] + pose.Landmarks[PoseJoint.RightShoulder]) * 0.5f), m_Depth);
            var axis = ToCamera(w, mirrored);
            m.LeftShoulder = mid + 0.5f * axis;
            m.RightShoulder = mid - 0.5f * axis;

            var wsMid = (pose.World[PoseJoint.LeftShoulder] + pose.World[PoseJoint.RightShoulder]) * 0.5f;
            var whMid = (pose.World[PoseJoint.LeftHip] + pose.World[PoseJoint.RightHip]) * 0.5f;
            m.Up = ToCamera(wsMid - whMid, mirrored);

            m.HasHips = pose.IsVisible(PoseJoint.LeftHip, m_MinVisibility) && pose.IsVisible(PoseJoint.RightHip, m_MinVisibility)
                        && pose.Landmarks[PoseJoint.LeftHip].y < 0.98f && pose.Landmarks[PoseJoint.RightHip].y < 0.98f;
            if (m.HasHips)
            {
                var hipMid = AtDepth(Direction((pose.Landmarks[PoseJoint.LeftHip] + pose.Landmarks[PoseJoint.RightHip]) * 0.5f), m_Depth)
                             + Vector3.forward * (whMid.z - wsMid.z);
                var hipAxis = ToCamera(pose.World[PoseJoint.LeftHip] - pose.World[PoseJoint.RightHip], mirrored);
                m.LeftHip = hipMid + 0.5f * hipAxis;
                m.RightHip = hipMid - 0.5f * hipAxis;
            }
            return true;
        }

        bool Apply(BodyMeasure m)
        {
            bool mirrored = m_Webcam != null && m_Webcam.Mirror;
            if (!BodyFitMath.TryFit(m_Calibration, m, mirrored, out var fit)) return false;
            var cam = m_Camera.transform;
            var pivotLocal = m.HasHips ? (m.LeftShoulder + m.RightShoulder + m.LeftHip + m.RightHip) * 0.25f : (m.LeftShoulder + m.RightShoulder) * 0.5f;
            m_Overlay.SetFollowTarget(cam.TransformPoint(fit.Position), cam.rotation * fit.Rotation, fit.Scale, cam.TransformPoint(pivotLocal));
            return true;
        }
    }
}
