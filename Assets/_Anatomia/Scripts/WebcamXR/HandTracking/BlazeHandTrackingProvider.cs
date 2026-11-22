using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.InferenceEngine;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Anatomia.WebcamXR.HandTracking
{
    /// <summary>
    /// <see cref="IHandTrackingProvider"/> running <see cref="BlazeHandPipeline"/> on webcam frames.
    /// Models: BlazeHand ONNX (Apache-2.0) published by Unity on Hugging Face, derived from Google
    /// MediaPipe Hand Landmarker. Runs on the GPU (compute shaders) when available, else on the CPU.
    /// </summary>
    public class BlazeHandTrackingProvider : MonoBehaviour, IHandTrackingProvider
    {
        [SerializeField] ModelAsset m_DetectorModel;
        [SerializeField] ModelAsset m_LandmarkModel;
        [SerializeField] TextAsset m_Anchors;
        [SerializeField, Range(1, 2)] int m_MaxHands = 2;
        [SerializeField, Range(0.1f, 0.95f)] float m_DetectionThreshold = 0.55f;
        [SerializeField, Range(0.1f, 0.95f)] float m_PresenceThreshold = 0.6f;

        BlazeHandPipeline m_Pipeline;
        IWebcamFrameSource m_Source;
        HandImage m_Image = new HandImage(1, 1);
        readonly List<HandData> m_Hands = new List<HandData>();
        float m_AvgMs;

        public HandTrackingStatus Status { get; private set; } = HandTrackingStatus.Idle;
        public string StatusKey => "hands.status." + Status.ToString().ToLowerInvariant();
        public bool IsRunning => Status == HandTrackingStatus.Running;
        public IReadOnlyList<HandData> Hands => m_Hands;
        public int FrameId { get; private set; }
        public float LastProcessMs => m_AvgMs;
        public bool HasModels => m_DetectorModel != null && m_LandmarkModel != null && m_Anchors != null;

        public void Configure(ModelAsset detector, ModelAsset landmarker, TextAsset anchors)
        {
            m_DetectorModel = detector; m_LandmarkModel = landmarker; m_Anchors = anchors;
        }

        void Awake()
        {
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
                    m_Pipeline = new BlazeHandPipeline(m_DetectorModel, m_LandmarkModel, m_Anchors.text, BlazeHandPipeline.PreferredBackend)
                    {
                        MaxHands = m_MaxHands, DetectionThreshold = m_DetectionThreshold, PresenceThreshold = m_PresenceThreshold
                    };
                    Debug.Log("[Anatomia] Hand tracking pipeline ready (backend " + m_Pipeline.Backend + ").");
                }
                catch (Exception e)
                {
                    Debug.LogError("[Anatomia] Hand tracking failed to load: " + e.Message);
                    Status = HandTrackingStatus.Error;
                    return false;
                }
            }
            m_Pipeline.ResetTracking();
            Status = source != null ? HandTrackingStatus.Running : HandTrackingStatus.NoCamera;
            return Status == HandTrackingStatus.Running;
        }

        public void StopTracking()
        {
            m_Hands.Clear();
            m_Pipeline?.ResetTracking();
            if (Status == HandTrackingStatus.Running || Status == HandTrackingStatus.NoCamera) Status = HandTrackingStatus.Idle;
        }

        void Update()
        {
            if (Status != HandTrackingStatus.Running || m_Source == null || m_Pipeline == null) return;
            if (!m_Source.HasNewFrame) return;
            if (!m_Source.TryGetFrame(m_Image)) return;
            var sw = Stopwatch.StartNew();
            try
            {
                var hands = m_Pipeline.Process(m_Image);
                m_Hands.Clear();
                m_Hands.AddRange(hands);
            }
            catch (Exception e)
            {
                Debug.LogError("[Anatomia] Hand tracking error: " + e.Message);
                Status = HandTrackingStatus.Error;
                return;
            }
            sw.Stop();
            m_AvgMs = Mathf.Lerp(m_AvgMs <= 0f ? (float)sw.Elapsed.TotalMilliseconds : m_AvgMs, (float)sw.Elapsed.TotalMilliseconds, 0.1f);
            FrameId++;
        }

        void OnDestroy()
        {
            m_Pipeline?.Dispose();
            m_Pipeline = null;
        }
    }
}
