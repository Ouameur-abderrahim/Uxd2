using System;
using System.Collections.Generic;
using UnityEngine;

namespace Anatomia.WebcamXR.HandTracking
{
    /// <summary>Geometric features of one hand, independent of hand size and distance.</summary>
    public struct HandFeatures
    {
        /// <summary>Thumb tip ↔ index tip distance divided by palm size (≈0.1 when pinching, &gt;0.5 open).</summary>
        public float Pinch;
        /// <summary>Mean fingertip ↔ wrist distance of the 4 fingers divided by palm size (≈0.9 fist, ≈1.9 open).</summary>
        public float Extension;
        public int ExtendedFingers;
        public float PalmSize;
    }

    /// <summary>A hand after smoothing, in viewport coordinates (0..1, y up) of the displayed image.</summary>
    public class ProcessedHand
    {
        public int TrackId;
        public float Confidence;
        public Vector2[] Viewport = new Vector2[HandJoint.Count];
        /// <summary>Relative depth of each joint (BlazeHand z, image-width units; negative = closer to the camera than the wrist).</summary>
        public float[] Depth = new float[HandJoint.Count];
        public HandFeatures Features;
        public Vector2 PalmCenter;   // viewport
        public Vector2 PinchPoint;   // viewport, between thumb and index tips
        public float LastSeen;
    }

    /// <summary>
    /// Smooths raw landmarks (One Euro filter per joint), maps them from camera-image space to the
    /// displayed viewport (mirroring and "cover" cropping of the background) and extracts features.
    /// </summary>
    public class HandLandmarkProcessor
    {
        class Track
        {
            public OneEuroFilter2[] Filters = new OneEuroFilter2[HandJoint.Count];
            public ProcessedHand Hand = new ProcessedHand();
            public Track() { for (int i = 0; i < Filters.Length; i++) Filters[i] = new OneEuroFilter2(); }
        }

        readonly Dictionary<int, Track> m_Tracks = new Dictionary<int, Track>();
        readonly List<ProcessedHand> m_Current = new List<ProcessedHand>();
        readonly List<int> m_Remove = new List<int>();

        /// <summary>Image (normalized, y down) → viewport (y up). Defaults to a mirrored full-frame mapping.</summary>
        public Func<Vector2, Vector2> ImageToViewport = img => new Vector2(1f - img.x, 1f - img.y);
        /// <summary>Image aspect (width / height), used to measure distances in an isotropic space.</summary>
        public float ImageAspect = 16f / 9f;
        public float MinCutoff = 1.2f, Beta = 8f;

        public IReadOnlyList<ProcessedHand> Hands => m_Current;

        public static HandFeatures ComputeFeatures(Vector3[] lm, float aspect)
        {
            Vector2 P(int i) => new Vector2(lm[i].x * aspect, lm[i].y);
            var f = new HandFeatures();
            f.PalmSize = Mathf.Max(1e-4f, Vector2.Distance(P(HandJoint.Wrist), P(HandJoint.MiddleMcp)));
            f.Pinch = Vector2.Distance(P(HandJoint.ThumbTip), P(HandJoint.IndexTip)) / f.PalmSize;
            float sum = 0f;
            for (int k = 1; k < 5; k++)
            {
                float tip = Vector2.Distance(P(HandJoint.Tips[k]), P(HandJoint.Wrist));
                float pip = Vector2.Distance(P(HandJoint.Pips[k]), P(HandJoint.Wrist));
                sum += tip / f.PalmSize;
                if (tip > pip * 1.12f) f.ExtendedFingers++;
            }
            f.Extension = sum / 4f;
            return f;
        }

        public void Process(IReadOnlyList<HandData> hands, float now, float dt)
        {
            m_Current.Clear();
            if (hands != null)
            {
                foreach (var h in hands)
                {
                    if (!m_Tracks.TryGetValue(h.TrackId, out var t)) { t = new Track(); m_Tracks[h.TrackId] = t; }
                    var ph = t.Hand;
                    ph.TrackId = h.TrackId;
                    ph.Confidence = h.Confidence;
                    ph.LastSeen = now;
                    var smoothed = new Vector3[HandJoint.Count];
                    for (int i = 0; i < HandJoint.Count; i++)
                    {
                        var f = t.Filters[i];
                        f.MinCutoff = MinCutoff; f.Beta = Beta;
                        var s = f.Filter(h.Landmarks[i], dt);
                        smoothed[i] = new Vector3(s.x, s.y, h.Landmarks[i].z);
                        ph.Viewport[i] = ImageToViewport(s);
                        ph.Depth[i] = h.Landmarks[i].z;
                    }
                    ph.Features = ComputeFeatures(smoothed, ImageAspect);
                    ph.PalmCenter = (ph.Viewport[HandJoint.Wrist] + ph.Viewport[HandJoint.IndexMcp] + ph.Viewport[HandJoint.MiddleMcp] + ph.Viewport[HandJoint.PinkyMcp]) * 0.25f;
                    ph.PinchPoint = (ph.Viewport[HandJoint.ThumbTip] + ph.Viewport[HandJoint.IndexTip]) * 0.5f;
                    m_Current.Add(ph);
                }
            }
            // forget tracks unseen for a while (their filters must restart)
            m_Remove.Clear();
            foreach (var kv in m_Tracks) if (now - kv.Value.Hand.LastSeen > 1f) m_Remove.Add(kv.Key);
            foreach (var id in m_Remove) m_Tracks.Remove(id);
        }
    }
}
