using System;
using UnityEngine;

namespace Anatomia.WebcamXR.BodyTracking
{
    /// <summary>MediaPipe / BlazePose body landmark indices (33 points).</summary>
    public static class PoseJoint
    {
        public const int Nose = 0;
        public const int LeftEye = 2, RightEye = 5, LeftEar = 7, RightEar = 8;
        public const int LeftShoulder = 11, RightShoulder = 12;
        public const int LeftElbow = 13, RightElbow = 14;
        public const int LeftWrist = 15, RightWrist = 16;
        public const int LeftHip = 23, RightHip = 24;
        public const int LeftKnee = 25, RightKnee = 26;
        public const int LeftAnkle = 27, RightAnkle = 28;
        public const int Count = 33;
        /// <summary>Auxiliary alignment points of the landmark model (hip centre, full-body radius point).</summary>
        public const int AlignCenter = 33, AlignRadius = 34;
        /// <summary>Total points produced by the landmark model (33 + 6 auxiliary).</summary>
        public const int ModelCount = 39;

        /// <summary>Bone pairs for drawing the skeleton.</summary>
        public static readonly int[] Bones =
        {
            11,12, 11,13, 13,15, 12,14, 14,16, 11,23, 12,24, 23,24, 23,25, 25,27, 24,26, 26,28, 0,11, 0,12
        };
    }

    /// <summary>
    /// One detected person. "Left"/"right" are the person's own sides. <see cref="Landmarks"/> are in
    /// normalized image coordinates of the unmirrored camera frame (x 0..1 left→right, y 0..1 top→bottom,
    /// z relative depth); <see cref="World"/> are metric, hip-centred (x right in the image, y down,
    /// z away from the camera) as produced by the landmark model.
    /// </summary>
    [Serializable]
    public class PoseData
    {
        public Vector3[] Landmarks = new Vector3[PoseJoint.Count];
        public Vector3[] World = new Vector3[PoseJoint.Count];
        /// <summary>Probability (0..1) that each landmark is visible (not occluded / inside the frame).</summary>
        public float[] Visibility = new float[PoseJoint.Count];
        public float Confidence;
        public float Timestamp;

        public bool IsVisible(int joint, float threshold = 0.5f) => Visibility[joint] >= threshold;

        public PoseData Clone()
        {
            var p = (PoseData)MemberwiseClone();
            p.Landmarks = (Vector3[])Landmarks.Clone();
            p.World = (Vector3[])World.Clone();
            p.Visibility = (float[])Visibility.Clone();
            return p;
        }
    }
}
