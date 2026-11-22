using System.Collections.Generic;
using Anatomia.WebcamXR.HandTracking;
using UnityEngine;

namespace Anatomia.WebcamXR.BodyTracking
{
    /// <summary>A person found by the detector (normalized letterbox coordinates, y down).</summary>
    public struct PoseDetection
    {
        public float Score;
        public Vector2 Center;       // face box centre
        public Vector2 Size;         // face box size
        public Vector2[] Keypoints;  // 4 points: 0 hip centre, 1 full-body radius point, 2 upper-body centre, 3 upper-body radius point
    }

    /// <summary>
    /// Pure post-processing of the MediaPipe-derived BlazePose models: detector 224×224 (2254 SSD
    /// anchors, 12 values per anchor), landmark model 256×256 (39 points × 5 values + 39 × 3 metric
    /// world points). The rotated body ROI follows MediaPipe's rules (hip centre, radius ×2 ×1.25).
    /// Validated in Python against the reference image, then unit tested.
    /// </summary>
    public static class BlazePoseDecoder
    {
        public const int DetectorSize = 224;
        public const int LandmarkSize = 256;
        public const int AnchorCount = 2254;
        public const int BoxStride = 12;
        public const float RoiScale = 1.25f;

        public static Vector4[] ParseAnchors(string csv) => BlazeHandDecoder.ParseAnchors(csv);

        public static List<PoseDetection> Decode(float[] boxes, float[] scores, Vector4[] anchors, float minScore = 0.5f)
        {
            var result = new List<PoseDetection>();
            int n = Mathf.Min(anchors.Length, scores.Length);
            for (int i = 0; i < n; i++)
            {
                float score = BlazeHandDecoder.Sigmoid(scores[i]);
                if (score < minScore) continue;
                var a = anchors[i];
                int o = i * BoxStride;
                var d = new PoseDetection
                {
                    Score = score,
                    Center = new Vector2(boxes[o] / DetectorSize * a.z + a.x, boxes[o + 1] / DetectorSize * a.w + a.y),
                    Size = new Vector2(boxes[o + 2] / DetectorSize * a.z, boxes[o + 3] / DetectorSize * a.w),
                    Keypoints = new Vector2[4]
                };
                for (int k = 0; k < 4; k++)
                    d.Keypoints[k] = new Vector2(boxes[o + 4 + k * 2] / DetectorSize * a.z + a.x, boxes[o + 5 + k * 2] / DetectorSize * a.w + a.y);
                result.Add(d);
            }
            return result;
        }

        static float IoU(PoseDetection a, PoseDetection b)
        {
            Vector2 amin = a.Center - a.Size * 0.5f, amax = a.Center + a.Size * 0.5f;
            Vector2 bmin = b.Center - b.Size * 0.5f, bmax = b.Center + b.Size * 0.5f;
            float ix = Mathf.Max(0f, Mathf.Min(amax.x, bmax.x) - Mathf.Max(amin.x, bmin.x));
            float iy = Mathf.Max(0f, Mathf.Min(amax.y, bmax.y) - Mathf.Max(amin.y, bmin.y));
            float inter = ix * iy;
            float union = a.Size.x * a.Size.y + b.Size.x * b.Size.y - inter;
            return union > 0f ? inter / union : 0f;
        }

        /// <summary>Weighted non-maximum suppression; returns the best person (or null).</summary>
        public static PoseDetection? Best(List<PoseDetection> detections, float iouThreshold = 0.3f)
        {
            if (detections.Count == 0) return null;
            int bi = 0;
            for (int i = 1; i < detections.Count; i++) if (detections[i].Score > detections[bi].Score) bi = i;
            var best = detections[bi];
            float w = 0f; var c = Vector2.zero; var s = Vector2.zero; var kps = new Vector2[4];
            foreach (var d in detections)
            {
                if (IoU(best, d) <= iouThreshold) continue;
                w += d.Score; c += d.Center * d.Score; s += d.Size * d.Score;
                for (int k = 0; k < 4; k++) kps[k] += d.Keypoints[k] * d.Score;
            }
            if (w <= 0f) return best;
            for (int k = 0; k < 4; k++) kps[k] /= w;
            return new PoseDetection { Score = best.Score, Center = c / w, Size = s / w, Keypoints = kps };
        }

        /// <summary>
        /// Body ROI from two alignment points in image pixels (hip centre and full-body radius point):
        /// square of side 2·radius·1.25 centred on the hips, rotated so the body is upright.
        /// </summary>
        public static HandRoi RoiFromAlignment(Vector2 centerPx, Vector2 radiusPointPx, float scale = RoiScale)
        {
            var d = radiusPointPx - centerPx;
            float rot = Mathf.PI * 0.5f - Mathf.Atan2(-d.y, d.x);
            return new HandRoi { Center = centerPx, Size = 2f * d.magnitude * scale, Rotation = rot };
        }

        /// <summary>
        /// Landmark model outputs → image pixels. <paramref name="raw"/> is 39 × 5 (x, y, z in crop pixels,
        /// visibility and presence logits); returns 39 points (x, y, z in image pixels) and visibilities.
        /// </summary>
        public static Vector3[] MapLandmarks(float[] raw, HandRoi roi, float[] visibility)
        {
            var lm = new Vector3[PoseJoint.ModelCount];
            float zScale = roi.Size / LandmarkSize;
            for (int i = 0; i < PoseJoint.ModelCount; i++)
            {
                int o = i * 5;
                var p = roi.CropToImage(new Vector2(raw[o] / LandmarkSize, raw[o + 1] / LandmarkSize));
                lm[i] = new Vector3(p.x, p.y, raw[o + 2] * zScale);
                if (visibility != null && i < visibility.Length)
                    visibility[i] = Mathf.Min(BlazeHandDecoder.Sigmoid(raw[o + 3]), BlazeHandDecoder.Sigmoid(raw[o + 4]));
            }
            return lm;
        }
    }
}
