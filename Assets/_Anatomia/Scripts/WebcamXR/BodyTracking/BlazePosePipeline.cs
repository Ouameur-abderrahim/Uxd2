using System;
using Anatomia.WebcamXR.HandTracking;
using Unity.InferenceEngine;
using UnityEngine;

namespace Anatomia.WebcamXR.BodyTracking
{
    /// <summary>
    /// Two-stage single-person body pipeline running the BlazePose ONNX models with Unity Inference
    /// Engine: person detection (letterboxed 224×224) → rotated body crop → 33 landmarks (256×256)
    /// with metric world coordinates. Once found, the person is tracked from frame to frame with the
    /// landmark model's alignment points; the detector only runs when tracking is lost.
    /// Not a MonoBehaviour, so it can be tested on images.
    /// </summary>
    public sealed class BlazePosePipeline : IDisposable
    {
        readonly Worker m_Detector;
        readonly Worker m_Landmarker;
        readonly Vector4[] m_Anchors;
        readonly float[] m_DetInput = new float[BlazePoseDecoder.DetectorSize * BlazePoseDecoder.DetectorSize * 3];
        readonly float[] m_LmInput = new float[BlazePoseDecoder.LandmarkSize * BlazePoseDecoder.LandmarkSize * 3];
        readonly float[] m_Visibility = new float[PoseJoint.ModelCount];
        HandRoi? m_Tracked;

        public float DetectionThreshold = 0.5f;
        public float PresenceThreshold = 0.5f;
        public BackendType Backend { get; }
        public bool IsTracking => m_Tracked.HasValue;

        public BlazePosePipeline(ModelAsset detector, ModelAsset landmarker, string anchorsCsv, BackendType backend)
        {
            if (detector == null || landmarker == null) throw new ArgumentNullException(detector == null ? nameof(detector) : nameof(landmarker));
            Backend = backend;
            m_Detector = new Worker(ModelLoader.Load(detector), backend);
            m_Landmarker = new Worker(ModelLoader.Load(landmarker), backend);
            m_Anchors = BlazePoseDecoder.ParseAnchors(anchorsCsv);
            if (m_Anchors.Length != BlazePoseDecoder.AnchorCount)
                Debug.LogWarning($"[Anatomia] BlazePose anchors: {m_Anchors.Length} (expected {BlazePoseDecoder.AnchorCount}).");
        }

        public void ResetTracking() => m_Tracked = null;

        /// <summary>Runs the person detector only. Returns the ROI in image pixels, or null.</summary>
        public HandRoi? DetectPerson(HandImage img, out float score)
        {
            score = 0f;
            var lb = HandImageOps.LetterboxToTensor(img, BlazePoseDecoder.DetectorSize, m_DetInput);
            float[] boxes, scores;
            using (var input = new Tensor<float>(new TensorShape(1, BlazePoseDecoder.DetectorSize, BlazePoseDecoder.DetectorSize, 3), m_DetInput))
            {
                m_Detector.Schedule(input);
                boxes = (m_Detector.PeekOutput("Identity") as Tensor<float>).DownloadToArray();
                scores = (m_Detector.PeekOutput("Identity_1") as Tensor<float>).DownloadToArray();
            }
            var best = BlazePoseDecoder.Best(BlazePoseDecoder.Decode(boxes, scores, m_Anchors, DetectionThreshold));
            if (!best.HasValue) return null;
            score = best.Value.Score;
            var hip = HandImageOps.LetterboxToImage(lb, best.Value.Keypoints[0]);
            var radius = HandImageOps.LetterboxToImage(lb, best.Value.Keypoints[1]);
            return BlazePoseDecoder.RoiFromAlignment(hip, radius);
        }

        bool RunLandmarks(HandImage img, HandRoi roi, out PoseData pose, out HandRoi next)
        {
            pose = null; next = roi;
            HandImageOps.CropToTensor(img, roi, BlazePoseDecoder.LandmarkSize, m_LmInput);
            float[] lm, world; float presence;
            using (var input = new Tensor<float>(new TensorShape(1, BlazePoseDecoder.LandmarkSize, BlazePoseDecoder.LandmarkSize, 3), m_LmInput))
            {
                m_Landmarker.Schedule(input);
                presence = BlazeHandDecoder.ToProbability((m_Landmarker.PeekOutput("Identity_1") as Tensor<float>).DownloadToArray()[0]);
                if (presence < PresenceThreshold) return false;
                lm = (m_Landmarker.PeekOutput("Identity") as Tensor<float>).DownloadToArray();
                world = (m_Landmarker.PeekOutput("Identity_4") as Tensor<float>).DownloadToArray();
            }
            var px = BlazePoseDecoder.MapLandmarks(lm, roi, m_Visibility);
            pose = new PoseData { Confidence = presence, Timestamp = img.Timestamp };
            for (int i = 0; i < PoseJoint.Count; i++)
            {
                pose.Landmarks[i] = new Vector3(px[i].x / img.Width, px[i].y / img.Height, px[i].z / img.Width);
                pose.World[i] = new Vector3(world[i * 3], world[i * 3 + 1], world[i * 3 + 2]);
                pose.Visibility[i] = m_Visibility[i];
            }
            next = BlazePoseDecoder.RoiFromAlignment(px[PoseJoint.AlignCenter], px[PoseJoint.AlignRadius]);
            return true;
        }

        /// <summary>Processes one frame; returns the person (normalized image coordinates) or null.</summary>
        public PoseData Process(HandImage img)
        {
            if (m_Tracked.HasValue && RunLandmarks(img, m_Tracked.Value, out var tracked, out var nextRoi))
            {
                m_Tracked = nextRoi;
                return tracked;
            }
            m_Tracked = null;
            var roi = DetectPerson(img, out _);
            if (!roi.HasValue) return null;
            if (!RunLandmarks(img, roi.Value, out var pose, out var roiNext)) return null;
            m_Tracked = roiNext;
            return pose;
        }

        public void Dispose()
        {
            m_Detector?.Dispose();
            m_Landmarker?.Dispose();
        }
    }
}
