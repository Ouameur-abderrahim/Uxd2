using System;
using System.Collections.Generic;
using Unity.InferenceEngine;
using UnityEngine;

namespace Anatomia.WebcamXR.HandTracking
{
    /// <summary>
    /// Two-stage hand landmark pipeline running the BlazeHand ONNX models with Unity Inference
    /// Engine: palm detection (letterboxed 192×192) → rotated hand crop → 21 landmarks (224×224).
    /// Hands are tracked from frame to frame with landmark-based ROIs; the detector only runs when
    /// fewer hands than requested are tracked. Not a MonoBehaviour, so it can be tested on images.
    /// </summary>
    public sealed class BlazeHandPipeline : IDisposable
    {
        readonly Worker m_Detector;
        readonly Worker m_Landmarker;
        readonly Vector4[] m_Anchors;
        readonly float[] m_DetInput = new float[BlazeHandDecoder.DetectorSize * BlazeHandDecoder.DetectorSize * 3];
        readonly float[] m_LmInput = new float[BlazeHandDecoder.LandmarkSize * BlazeHandDecoder.LandmarkSize * 3];
        readonly List<HandRoi> m_Tracked = new List<HandRoi>();
        readonly List<int> m_TrackIds = new List<int>();
        int m_NextId = 1, m_Frame;

        public int MaxHands = 2;
        public float DetectionThreshold = 0.5f;
        public float PresenceThreshold = 0.5f;
        /// <summary>When at least one hand is tracked, look for new hands every N frames.</summary>
        public int RedetectInterval = 6;
        public BackendType Backend { get; }
        /// <summary>Input value range of each model: false = [0,1], true = [-1,1].</summary>
        public bool DetectorSignedInput, LandmarkSignedInput;
        /// <summary>
        /// ROI size relative to the palm box. MediaPipe documents 2.6; with this detector export the
        /// decoded palm box is tighter, and 3.6 was measured to give a reliable crop (presence 0.08 at
        /// 2.6 vs 0.96 at 4.0 on the reference image, see HandTrackingModelTests).
        /// </summary>
        public float PalmRoiScale = 3.6f;

        static void ToSigned(float[] a) { for (int i = 0; i < a.Length; i++) a[i] = a[i] * 2f - 1f; }

        public BlazeHandPipeline(ModelAsset detector, ModelAsset landmarker, string anchorsCsv, BackendType backend)
        {
            if (detector == null || landmarker == null) throw new ArgumentNullException(detector == null ? nameof(detector) : nameof(landmarker));
            Backend = backend;
            m_Detector = new Worker(ModelLoader.Load(detector), backend);
            m_Landmarker = new Worker(ModelLoader.Load(landmarker), backend);
            m_Anchors = BlazeHandDecoder.ParseAnchors(anchorsCsv);
            if (m_Anchors.Length != BlazeHandDecoder.AnchorCount)
                Debug.LogWarning($"[Anatomia] BlazeHand anchors: {m_Anchors.Length} (expected {BlazeHandDecoder.AnchorCount}).");
        }

        public static BackendType PreferredBackend => SystemInfo.supportsComputeShaders ? BackendType.GPUCompute : BackendType.CPU;

        public void ResetTracking() { m_Tracked.Clear(); m_TrackIds.Clear(); }

        /// <summary>Runs the palm detector only (for tests / diagnostics). Results in image pixels.</summary>
        public List<PalmDetection> DetectPalms(HandImage img)
        {
            var lb = HandImageOps.LetterboxToTensor(img, BlazeHandDecoder.DetectorSize, m_DetInput);
            if (DetectorSignedInput) ToSigned(m_DetInput);
            float[] boxes, scores;
            using (var input = new Tensor<float>(new TensorShape(1, BlazeHandDecoder.DetectorSize, BlazeHandDecoder.DetectorSize, 3), m_DetInput))
            {
                m_Detector.Schedule(input);
                boxes = (m_Detector.PeekOutput("Identity") as Tensor<float>).DownloadToArray();
                scores = (m_Detector.PeekOutput("Identity_1") as Tensor<float>).DownloadToArray();
            }
            var dets = BlazeHandDecoder.WeightedNms(BlazeHandDecoder.Decode(boxes, scores, m_Anchors, DetectionThreshold), 0.3f, MaxHands);
            // letterbox-normalized → image pixels
            for (int i = 0; i < dets.Count; i++)
            {
                var d = dets[i];
                var c = HandImageOps.LetterboxToImage(lb, d.Center);
                var size = d.Size * lb.Size / lb.Scale;
                var kps = new Vector2[d.Keypoints.Length];
                for (int k = 0; k < kps.Length; k++) kps[k] = HandImageOps.LetterboxToImage(lb, d.Keypoints[k]);
                dets[i] = new PalmDetection { Score = d.Score, Center = c, Size = size, Keypoints = kps };
            }
            return dets;
        }

        /// <summary>Diagnostics: presence score of the landmark model for a given ROI.</summary>
        public float PresenceFor(HandImage img, HandRoi roi) { RunLandmarks(img, roi, out var h, true); return m_LastPresence; }
        float m_LastPresence;

        bool RunLandmarks(HandImage img, HandRoi roi, out HandData hand, bool diagnostics = false)
        {
            hand = null;
            HandImageOps.CropToTensor(img, roi, BlazeHandDecoder.LandmarkSize, m_LmInput);
            if (LandmarkSignedInput) ToSigned(m_LmInput);
            float[] lm; float presence, handedness;
            using (var input = new Tensor<float>(new TensorShape(1, BlazeHandDecoder.LandmarkSize, BlazeHandDecoder.LandmarkSize, 3), m_LmInput))
            {
                m_Landmarker.Schedule(input);
                lm = (m_Landmarker.PeekOutput("Identity") as Tensor<float>).DownloadToArray();
                presence = BlazeHandDecoder.ToProbability((m_Landmarker.PeekOutput("Identity_1") as Tensor<float>).DownloadToArray()[0]);
                handedness = BlazeHandDecoder.ToProbability((m_Landmarker.PeekOutput("Identity_2") as Tensor<float>).DownloadToArray()[0]);
            }
            m_LastPresence = presence;
            if (diagnostics || presence < PresenceThreshold) return false;
            var px = BlazeHandDecoder.MapLandmarks(lm, roi);
            hand = new HandData { Confidence = presence, Handedness = handedness };
            for (int i = 0; i < HandJoint.Count; i++)
                hand.Landmarks[i] = new Vector3(px[i].x / img.Width, px[i].y / img.Height, px[i].z / img.Width);
            // keep the pixel landmarks for the next ROI
            hand.Timestamp = img.Timestamp;
            m_LastPx = px;
            return true;
        }

        Vector3[] m_LastPx;

        /// <summary>Processes one frame and returns the hands found (normalized image coordinates).</summary>
        public List<HandData> Process(HandImage img)
        {
            m_Frame++;
            var hands = new List<HandData>();
            var nextRois = new List<HandRoi>();
            var nextIds = new List<int>();

            // 1) track existing hands
            for (int i = 0; i < m_Tracked.Count; i++)
            {
                if (RunLandmarks(img, m_Tracked[i], out var hand))
                {
                    hand.TrackId = m_TrackIds[i];
                    hands.Add(hand);
                    nextRois.Add(BlazeHandDecoder.RoiFromLandmarks(m_LastPx));
                    nextIds.Add(m_TrackIds[i]);
                }
            }

            // 2) detect new hands when needed
            bool detect = nextRois.Count < MaxHands && (nextRois.Count == 0 || m_Frame % Mathf.Max(1, RedetectInterval) == 0);
            if (detect)
            {
                foreach (var palm in DetectPalms(img))
                {
                    if (nextRois.Count >= MaxHands) break;
                    // skip palms already covered by a tracked hand
                    bool covered = false;
                    foreach (var r in nextRois) if (Vector2.Distance(r.Center, palm.Center) < r.Size * 0.35f) { covered = true; break; }
                    if (covered) continue;
                    var roi = BlazeHandDecoder.RoiFromPalm(palm.Center, Mathf.Max(palm.Size.x, palm.Size.y), palm.Keypoints[0], palm.Keypoints[2], PalmRoiScale);
                    if (RunLandmarks(img, roi, out var hand))
                    {
                        hand.TrackId = m_NextId++;
                        hands.Add(hand);
                        nextRois.Add(BlazeHandDecoder.RoiFromLandmarks(m_LastPx));
                        nextIds.Add(hand.TrackId);
                    }
                }
            }
            m_Tracked.Clear(); m_Tracked.AddRange(nextRois);
            m_TrackIds.Clear(); m_TrackIds.AddRange(nextIds);
            return hands;
        }

        public void Dispose()
        {
            m_Detector?.Dispose();
            m_Landmarker?.Dispose();
        }
    }
}
