using System;
using System.Diagnostics;
using Anatomia.WebcamXR.HandTracking;
using Unity.InferenceEngine;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Anatomia.WebcamXR.BodyTracking
{
    /// <summary>
    /// Runs <see cref="BlazePosePipeline"/> on webcam frames and exposes a temporally smoothed pose
    /// of the person in front of the camera. Models: BlazePose ONNX (Apache-2.0) published by Unity
    /// on Hugging Face, derived from Google MediaPipe Pose Landmarker. GPU when available, else CPU.
    /// </summary>
    public class BodyPoseTracker : MonoBehaviour
    {
        [SerializeField] ModelAsset m_DetectorModel;
        [SerializeField] ModelAsset m_LandmarkModel;
        [SerializeField] TextAsset m_Anchors;
        [SerializeField, Range(0.1f, 0.95f)] float m_DetectionThreshold = 0.5f;
        [SerializeField, Range(0.1f, 0.95f)] float m_PresenceThreshold = 0.5f;
        [Tooltip("Seconds the last pose is kept after the person is lost (avoids flicker).")]
        [SerializeField] float m_HoldTime = 0.6f;

        BlazePosePipeline m_Pipeline;
        IWebcamFrameSource m_Source;
        readonly HandImage m_Image = new HandImage(1, 1);
        readonly OneEuroFilter2[] m_Filters = new OneEuroFilter2[PoseJoint.Count];
        PoseData m_Pose;
        float m_LastSeen = -10f, m_LastTime, m_AvgMs;

        public HandTrackingStatus Status { get; private set; } = HandTrackingStatus.Idle;
        public string StatusKey => "body.status." + Status.ToString().ToLowerInvariant();
        public bool IsRunning => Status == HandTrackingStatus.Running;
        /// <summary>Smoothed pose of the tracked person, or null when nobody is in view.</summary>
        public PoseData Pose => m_Pose != null && Time.realtimeSinceStartup - m_LastSeen <= m_HoldTime ? m_Pose : null;
        public bool HasPerson => Pose != null;
        public int FrameId { get; private set; }
        public float LastProcessMs => m_AvgMs;
        public bool HasModels => m_DetectorModel != null && m_LandmarkModel != null && m_Anchors != null;

        public void Configure(ModelAsset detector, ModelAsset landmarker, TextAsset anchors)
        {
            m_DetectorModel = detector; m_LandmarkModel = landmarker; m_Anchors = anchors;
        }

        void Awake()
        {
            for (int i = 0; i < m_Filters.Length; i++) m_Filters[i] = new OneEuroFilter2 { MinCutoff = 1.0f, Beta = 4f };
            if (!HasModels) Status = HandTrackingStatus.Unavailable;
        }

        public bool StartTracking(IWebcamFrameSource source)
        {
            if (!HasModels) { Status = HandTrackingStatus.Unavailable; return false; }
            m_Source = source;
            if (m_Pipeline == null)
            {
                Status = HandTrackingStatus.Loading;
                try
                {
                    m_Pipeline = new BlazePosePipeline(m_DetectorModel, m_LandmarkModel, m_Anchors.text, BlazeHandPipeline.PreferredBackend)
                    {
                        DetectionThreshold = m_DetectionThreshold, PresenceThreshold = m_PresenceThreshold
                    };
                    Debug.Log("[Anatomia] Body tracking pipeline ready (backend " + m_Pipeline.Backend + ").");
                }
                catch (Exception e)
                {
                    Debug.LogError("[Anatomia] Body tracking failed to load: " + e.Message);
                    Status = HandTrackingStatus.Error;
                    return false;
                }
            }
            ResetState();
            Status = source != null ? HandTrackingStatus.Running : HandTrackingStatus.NoCamera;
            return Status == HandTrackingStatus.Running;
        }

        public void StopTracking()
        {
            ResetState();
            if (Status == HandTrackingStatus.Running || Status == HandTrackingStatus.NoCamera) Status = HandTrackingStatus.Idle;
        }

        void ResetState()
        {
            m_Pose = null; m_LastSeen = -10f;
            m_Pipeline?.ResetTracking();
            foreach (var f in m_Filters) f?.Reset();
        }

        /// <summary>Processes one image synchronously (tests and diagnostics).</summary>
        public PoseData ProcessImage(HandImage img) => m_Pipeline?.Process(img);

        void Update()
        {
            if (Status != HandTrackingStatus.Running || m_Source == null || m_Pipeline == null) return;
            if (!m_Source.HasNewFrame || !m_Source.TryGetFrame(m_Image)) return;
            var sw = Stopwatch.StartNew();
            PoseData raw;
            try { raw = m_Pipeline.Process(m_Image); }
            catch (Exception e)
            {
                Debug.LogError("[Anatomia] Body tracking error: " + e.Message);
                Status = HandTrackingStatus.Error;
                return;
            }
            sw.Stop();
            m_AvgMs = Mathf.Lerp(m_AvgMs <= 0f ? (float)sw.Elapsed.TotalMilliseconds : m_AvgMs, (float)sw.Elapsed.TotalMilliseconds, 0.1f);
            FrameId++;
            if (raw == null)
            {
                if (Time.realtimeSinceStartup - m_LastSeen > m_HoldTime) foreach (var f in m_Filters) f.Reset();
                return;
            }
            float now = Time.realtimeSinceStartup;
            float dt = m_Pose != null ? Mathf.Clamp(now - m_LastTime, 1e-3f, 0.5f) : 1f / 30f;
            bool fresh = m_Pose == null || now - m_LastSeen > m_HoldTime;
            var smoothed = raw.Clone();
            for (int i = 0; i < PoseJoint.Count; i++)
            {
                var p = m_Filters[i].Filter(raw.Landmarks[i], dt);
                smoothed.Landmarks[i] = new Vector3(p.x, p.y, raw.Landmarks[i].z);
                if (!fresh)
                {
                    smoothed.World[i] = Vector3.Lerp(m_Pose.World[i], raw.World[i], 0.35f);
                    smoothed.Visibility[i] = Mathf.Lerp(m_Pose.Visibility[i], raw.Visibility[i], 0.5f);
                }
            }
            m_Pose = smoothed;
            m_LastSeen = m_LastTime = now;
        }

        void OnDestroy()
        {
            m_Pipeline?.Dispose();
            m_Pipeline = null;
        }
    }
}
