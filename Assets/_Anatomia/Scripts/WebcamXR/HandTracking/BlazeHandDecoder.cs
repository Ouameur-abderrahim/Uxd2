using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Anatomia.WebcamXR.HandTracking
{
    /// <summary>A palm found by the detector, in normalized letterbox-input coordinates (y down).</summary>
    public struct PalmDetection
    {
        public float Score;
        public Vector2 Center;
        public Vector2 Size;
        public Vector2[] Keypoints; // 7 points: 0 wrist, 2 middle-finger MCP, ...
    }

    /// <summary>
    /// Pure post-processing of the MediaPipe-derived BlazeHand models (palm detector 192×192 with
    /// 2016 SSD anchors; landmark model 224×224 with 21×3 outputs). Re-implemented from the public
    /// MediaPipe model documentation; unit tested.
    /// </summary>
    public static class BlazeHandDecoder
    {
        public const int DetectorSize = 192;
        public const int LandmarkSize = 224;
        public const int AnchorCount = 2016;
        public const int BoxStride = 18;

        public static Vector4[] ParseAnchors(string csv)
        {
            var list = new List<Vector4>(AnchorCount);
            foreach (var raw in csv.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var p = line.Split(',');
                if (p.Length < 4) continue;
                list.Add(new Vector4(
                    float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture),
                    float.Parse(p[2], CultureInfo.InvariantCulture), float.Parse(p[3], CultureInfo.InvariantCulture)));
            }
            return list.ToArray();
        }

        public static float Sigmoid(float x) => 1f / (1f + Mathf.Exp(-Mathf.Clamp(x, -80f, 80f)));

        /// <summary>Converts a model output that may be a logit or a probability into a probability.</summary>
        public static float ToProbability(float v) => v < 0f || v > 1f ? Sigmoid(v) : v;

        public static List<PalmDetection> Decode(float[] boxes, float[] scores, Vector4[] anchors, float minScore = 0.5f)
        {
            var result = new List<PalmDetection>();
            int n = Mathf.Min(anchors.Length, scores.Length);
            for (int i = 0; i < n; i++)
            {
                float score = Sigmoid(scores[i]);
                if (score < minScore) continue;
                var a = anchors[i];
                int o = i * BoxStride;
                var d = new PalmDetection
                {
                    Score = score,
                    Center = new Vector2(boxes[o] / DetectorSize * a.z + a.x, boxes[o + 1] / DetectorSize * a.w + a.y),
                    Size = new Vector2(boxes[o + 2] / DetectorSize * a.z, boxes[o + 3] / DetectorSize * a.w),
                    Keypoints = new Vector2[7]
                };
                for (int k = 0; k < 7; k++)
                    d.Keypoints[k] = new Vector2(boxes[o + 4 + k * 2] / DetectorSize * a.z + a.x, boxes[o + 5 + k * 2] / DetectorSize * a.w + a.y);
                result.Add(d);
            }
            return result;
        }

        public static float IoU(PalmDetection a, PalmDetection b)
        {
            Vector2 amin = a.Center - a.Size * 0.5f, amax = a.Center + a.Size * 0.5f;
            Vector2 bmin = b.Center - b.Size * 0.5f, bmax = b.Center + b.Size * 0.5f;
            float ix = Mathf.Max(0f, Mathf.Min(amax.x, bmax.x) - Mathf.Max(amin.x, bmin.x));
            float iy = Mathf.Max(0f, Mathf.Min(amax.y, bmax.y) - Mathf.Max(amin.y, bmin.y));
            float inter = ix * iy;
            float union = a.Size.x * a.Size.y + b.Size.x * b.Size.y - inter;
            return union > 0f ? inter / union : 0f;
        }

        /// <summary>Weighted non-maximum suppression (MediaPipe style), best first.</summary>
        public static List<PalmDetection> WeightedNms(List<PalmDetection> detections, float iouThreshold = 0.3f, int maxResults = 2)
        {
            var remaining = new List<PalmDetection>(detections);
            remaining.Sort((x, y) => y.Score.CompareTo(x.Score));
            var output = new List<PalmDetection>();
            while (remaining.Count > 0 && output.Count < maxResults)
            {
                var best = remaining[0];
                var cluster = new List<PalmDetection>();
                for (int i = remaining.Count - 1; i >= 0; i--)
                    if (IoU(best, remaining[i]) > iouThreshold) { cluster.Add(remaining[i]); remaining.RemoveAt(i); }
                float w = 0f; var c = Vector2.zero; var s = Vector2.zero; var kps = new Vector2[7];
                foreach (var d in cluster)
                {
                    w += d.Score; c += d.Center * d.Score; s += d.Size * d.Score;
                    for (int k = 0; k < 7; k++) kps[k] += d.Keypoints[k] * d.Score;
                }
                if (w <= 0f) continue;
                for (int k = 0; k < 7; k++) kps[k] /= w;
                output.Add(new PalmDetection { Score = best.Score, Center = c / w, Size = s / w, Keypoints = kps });
            }
            return output;
        }

        /// <summary>Rotation (radians, image coords y-down) that maps the crop's "up" onto wrist→middle-finger.</summary>
        public static float RotationFrom(Vector2 wrist, Vector2 middleMcp)
        {
            var d = middleMcp - wrist;
            return Mathf.Atan2(d.y, d.x) + Mathf.PI * 0.5f;
        }

        /// <summary>Hand ROI from a palm detection already converted to image pixels.</summary>
        public static HandRoi RoiFromPalm(Vector2 centerPx, float sizePx, Vector2 wristPx, Vector2 middleMcpPx, float scale = 2.6f)
        {
            float rot = RotationFrom(wristPx, middleMcpPx);
            float size = sizePx * scale;
            var roi = new HandRoi { Center = centerPx, Size = size, Rotation = rot };
            roi.Center = roi.CropToImage(new Vector2(0.5f, 0.5f - 0.5f / scale)); // shift towards the fingers (half a palm)
            return roi;
        }

        /// <summary>Hand ROI for the next frame from the current landmarks (image pixels).</summary>
        public static HandRoi RoiFromLandmarks(Vector3[] lmPx)
        {
            float rot = RotationFrom(lmPx[HandJoint.Wrist], lmPx[HandJoint.MiddleMcp]);
            float cos = Mathf.Cos(-rot), sin = Mathf.Sin(-rot);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var p in lmPx)
            {
                var l = new Vector2(cos * p.x - sin * p.y, sin * p.x + cos * p.y);
                min = Vector2.Min(min, l); max = Vector2.Max(max, l);
            }
            var cl = (min + max) * 0.5f;
            float c2 = Mathf.Cos(rot), s2 = Mathf.Sin(rot);
            var center = new Vector2(c2 * cl.x - s2 * cl.y, s2 * cl.x + c2 * cl.y);
            float size = Mathf.Max(max.x - min.x, max.y - min.y) * 2.0f;
            var roi = new HandRoi { Center = center, Size = size, Rotation = rot };
            roi.Center = roi.CropToImage(new Vector2(0.5f, 0.5f - 0.1f / 2.0f));
            return roi;
        }

        /// <summary>Landmark model output (63 floats, crop pixels) → image pixels.</summary>
        public static Vector3[] MapLandmarks(float[] raw, HandRoi roi)
        {
            var lm = new Vector3[HandJoint.Count];
            float zScale = roi.Size / LandmarkSize;
            for (int i = 0; i < HandJoint.Count; i++)
            {
                var p = roi.CropToImage(new Vector2(raw[i * 3] / LandmarkSize, raw[i * 3 + 1] / LandmarkSize));
                lm[i] = new Vector3(p.x, p.y, raw[i * 3 + 2] * zScale);
            }
            return lm;
        }
    }
}
