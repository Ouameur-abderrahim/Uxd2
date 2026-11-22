using Anatomia.Anatomy;
using UnityEngine;

namespace Anatomia.WebcamXR.BodyTracking
{
    /// <summary>Joint positions of the anatomy model in its anchor space at scale 1 (metres).</summary>
    public struct BodyCalibration
    {
        public Vector3 LeftShoulder, RightShoulder, LeftHip, RightHip;
        public bool HasHips;
        public Vector3 MidShoulder => (LeftShoulder + RightShoulder) * 0.5f;
        public Vector3 MidHip => (LeftHip + RightHip) * 0.5f;
        public float ShoulderWidth => Vector3.Distance(LeftShoulder, RightShoulder);
        public float TorsoLength => Vector3.Distance(MidShoulder, MidHip);
    }

    /// <summary>Measured joints of the real person, in camera space (x right, y up, z forward; metres).</summary>
    public struct BodyMeasure
    {
        public Vector3 LeftShoulder, RightShoulder, LeftHip, RightHip;
        public bool HasHips;
        /// <summary>Optional torso up direction (camera space) from the metric 3D landmarks; zero = unknown.
        /// Keeps the fit upright when the person turns sideways and the hips are out of frame.</summary>
        public Vector3 Up;
    }

    /// <summary>Transform of the model anchor (camera space) that overlays the anatomy on the person.</summary>
    public struct BodyFit
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Scale;
        public float UniformScale => Mathf.Abs(Scale.y);
    }

    /// <summary>
    /// Pure maths that lays the anatomy over a person seen by a webcam (unit tested). The model is
    /// calibrated on its own skeleton (humeral heads → shoulders, femoral heads → hips); the person's
    /// joints come from BlazePose. With a mirrored (selfie) display the anatomy is mirrored too, so
    /// the user's heart appears on the same side as in a real mirror.
    /// </summary>
    public static class BodyFitMath
    {
        /// <summary>Model coordinates of shoulders and hips from the atlas bones (parts "humerus__L/R", "femur__L/R").</summary>
        public static bool TryCalibrate(AnatomyModel model, Transform anchor, out BodyCalibration cal)
        {
            cal = default;
            if (model == null || anchor == null) return false;
            bool ls = false, rs = false, lh = false, rh = false;
            var toAnchor = anchor.worldToLocalMatrix;
            foreach (var part in model.Parts)
            {
                if (part == null || part.Organ == null || part.Renderer == null) continue;
                string id = part.Organ.id;
                if (id != "humerus" && id != "femur") continue;
                var mf = part.Renderer.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                // anchor-local space = model space at scale 1, whatever the anchor's current scale or mirroring
                var b = TransformBounds(mf.sharedMesh.bounds, toAnchor * part.Renderer.transform.localToWorldMatrix);
                bool left = part.PartKey == "L" || (part.PartKey != "R" && b.center.x < 0f); // patient's left is −X
                if (id == "humerus")
                {
                    // shoulder joint ≈ top of the humerus, slightly below its head
                    var p = new Vector3(b.center.x, b.max.y - 0.025f, b.center.z);
                    if (left) { cal.LeftShoulder = p; ls = true; } else { cal.RightShoulder = p; rs = true; }
                }
                else
                {
                    var p = new Vector3(b.center.x, b.max.y - 0.04f, b.center.z);
                    if (left) { cal.LeftHip = p; lh = true; } else { cal.RightHip = p; rh = true; }
                }
            }
            if (!(ls && rs)) return false;
            cal.HasHips = lh && rh;
            if (!cal.HasHips)
            {
                // anthropometric fallback: hips ≈ 1.1 shoulder widths below the shoulders, 0.6 as wide
                float w = cal.ShoulderWidth;
                cal.LeftHip = cal.LeftShoulder + new Vector3(0.2f * w, -1.1f * w, 0f);
                cal.RightHip = cal.RightShoulder + new Vector3(-0.2f * w, -1.1f * w, 0f);
            }
            return cal.ShoulderWidth > 0.05f;
        }

        static Bounds TransformBounds(Bounds b, Matrix4x4 m)
        {
            var c = b.center; var e = b.extents;
            var result = new Bounds(m.MultiplyPoint3x4(c + new Vector3(-e.x, -e.y, -e.z)), Vector3.zero);
            for (int i = 1; i < 8; i++)
                result.Encapsulate(m.MultiplyPoint3x4(c + new Vector3((i & 1) != 0 ? e.x : -e.x, (i & 2) != 0 ? e.y : -e.y, (i & 4) != 0 ? e.z : -e.z)));
            return result;
        }

        /// <summary>
        /// Depth (metres) of a person whose shoulders are seen along the two camera-space directions,
        /// given their metric shoulder width measured in the image plane.
        /// </summary>
        public static float EstimateDepth(Vector3 dirLeft, Vector3 dirRight, float shoulderWidthMetres)
        {
            if (dirLeft.z <= 1e-4f || dirRight.z <= 1e-4f) return 0f;
            var a = dirLeft / dirLeft.z; var b = dirRight / dirRight.z;
            float w1 = Vector2.Distance(a, b);
            return w1 > 1e-4f ? shoulderWidthMetres / w1 : 0f;
        }

        /// <summary>Computes the anchor transform (camera space) laying the model on the measured body.</summary>
        public static bool TryFit(BodyCalibration cal, BodyMeasure m, bool mirrored, out BodyFit fit)
        {
            fit = default;
            float sigma = mirrored ? -1f : 1f;
            var L = m.LeftShoulder - m.RightShoulder;               // towards the person's left
            if (L.sqrMagnitude < 1e-6f || cal.ShoulderWidth < 1e-4f) return false;
            var ms = (m.LeftShoulder + m.RightShoulder) * 0.5f;
            var mh = (m.LeftHip + m.RightHip) * 0.5f;
            Vector3 up;
            if (m.HasHips) up = ms - mh;
            else if (m.Up.sqrMagnitude > 1e-6f) up = m.Up;
            else
            {
                up = Vector3.Cross(new Vector3(L.x, L.y, 0f), Vector3.forward);
                if (up.y < 0f) up = -up;
            }
            if (up.sqrMagnitude < 1e-6f) return false;
            var x = (-sigma * L).normalized;
            var y = up - Vector3.Dot(up, x) * x;
            if (y.sqrMagnitude < 1e-6f) return false;
            y.Normalize();
            var z = Vector3.Cross(x, y);
            var rot = Quaternion.LookRotation(z, y);

            float sw = L.magnitude / cal.ShoulderWidth;
            float s = sw;
            if (m.HasHips && cal.TorsoLength > 1e-3f)
            {
                float st = (ms - mh).magnitude / cal.TorsoLength;
                s = 0.5f * (sw + st);
            }
            var scale = new Vector3(sigma * s, s, s);
            Vector3 target, local;
            if (m.HasHips) { target = (ms + mh) * 0.5f; local = (cal.MidShoulder + cal.MidHip) * 0.5f; }
            else { target = ms; local = cal.MidShoulder; }
            fit = new BodyFit { Rotation = rot, Scale = scale, Position = target - rot * Vector3.Scale(scale, local) };
            return true;
        }
    }
}
