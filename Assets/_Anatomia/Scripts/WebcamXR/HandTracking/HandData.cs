using System;
using UnityEngine;

namespace Anatomia.WebcamXR.HandTracking
{
    /// <summary>MediaPipe hand landmark indices (21 points).</summary>
    public static class HandJoint
    {
        public const int Wrist = 0, ThumbCmc = 1, ThumbMcp = 2, ThumbIp = 3, ThumbTip = 4;
        public const int IndexMcp = 5, IndexPip = 6, IndexDip = 7, IndexTip = 8;
        public const int MiddleMcp = 9, MiddlePip = 10, MiddleDip = 11, MiddleTip = 12;
        public const int RingMcp = 13, RingPip = 14, RingDip = 15, RingTip = 16;
        public const int PinkyMcp = 17, PinkyPip = 18, PinkyDip = 19, PinkyTip = 20;
        public const int Count = 21;

        public static readonly int[] Tips = { ThumbTip, IndexTip, MiddleTip, RingTip, PinkyTip };
        public static readonly int[] Pips = { ThumbIp, IndexPip, MiddlePip, RingPip, PinkyPip };

        /// <summary>Bone pairs for drawing the skeleton.</summary>
        public static readonly int[] Bones =
        {
            0,1, 1,2, 2,3, 3,4, 0,5, 5,6, 6,7, 7,8, 5,9, 9,10, 10,11, 11,12,
            9,13, 13,14, 14,15, 15,16, 13,17, 0,17, 17,18, 18,19, 19,20
        };
    }

    /// <summary>
    /// One detected hand. Landmarks are in normalized image coordinates of the (unmirrored) camera
    /// frame: x in [0,1] left→right, y in [0,1] top→bottom, z relative depth (same scale as x).
    /// </summary>
    [Serializable]
    public class HandData
    {
        public Vector3[] Landmarks = new Vector3[HandJoint.Count];
        /// <summary>Hand presence confidence 0..1.</summary>
        public float Confidence;
        /// <summary>Probability that this is a right hand (as seen by the model on the unmirrored image).</summary>
        public float Handedness;
        public int TrackId;
        public float Timestamp;

        public HandData Clone()
        {
            var h = (HandData)MemberwiseClone();
            h.Landmarks = (Vector3[])Landmarks.Clone();
            return h;
        }

        public Vector2 Center
        {
            get
            {
                Vector2 c = Vector2.zero;
                foreach (var l in Landmarks) c += (Vector2)l;
                return c / Landmarks.Length;
            }
        }
    }
}
