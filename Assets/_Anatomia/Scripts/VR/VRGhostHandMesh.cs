using System.Collections.Generic;
using Anatomia.WebcamXR.HandTracking;
using UnityEngine;

namespace Anatomia.VR
{
    /// <summary>
    /// Builds a smooth, volumetric hand mesh from the 21 hand joints (world space): tapered finger
    /// segments, rounded joints and a thick palm. Rebuilt every frame into one mesh, so the
    /// hologram material (depth pre-pass) shows a single translucent volume. Pure geometry, no
    /// MonoBehaviour.
    /// </summary>
    public class VRGhostHandMesh
    {
        const int Ring = 12;           // segments around a finger
        const int SphereRings = 6;

        // finger chains (joint indices) and their radius at the base / tip, for an adult-size hand
        static readonly int[][] Fingers =
        {
            new[] { HandJoint.ThumbCmc, HandJoint.ThumbMcp, HandJoint.ThumbIp, HandJoint.ThumbTip },
            new[] { HandJoint.IndexMcp, HandJoint.IndexPip, HandJoint.IndexDip, HandJoint.IndexTip },
            new[] { HandJoint.MiddleMcp, HandJoint.MiddlePip, HandJoint.MiddleDip, HandJoint.MiddleTip },
            new[] { HandJoint.RingMcp, HandJoint.RingPip, HandJoint.RingDip, HandJoint.RingTip },
            new[] { HandJoint.PinkyMcp, HandJoint.PinkyPip, HandJoint.PinkyDip, HandJoint.PinkyTip },
        };
        static readonly float[] BaseRadius = { 0.0115f, 0.0095f, 0.0098f, 0.0092f, 0.0082f };
        static readonly float[] TipRadius = { 0.0082f, 0.0068f, 0.0070f, 0.0066f, 0.0058f };
        // palm outline, wrist side first
        static readonly int[] Palm = { HandJoint.Wrist, HandJoint.ThumbCmc, HandJoint.IndexMcp, HandJoint.MiddleMcp, HandJoint.RingMcp, HandJoint.PinkyMcp };
        const float PalmEdgeRadius = 0.0125f, PalmHalfThickness = 0.0105f, WristRadius = 0.017f;
        /// <summary>Reference wrist → middle-knuckle length of the radii above (metres).</summary>
        public const float ReferencePalmLength = 0.085f;

        readonly List<Vector3> m_Vertices = new List<Vector3>(4096);
        readonly List<Vector3> m_Normals = new List<Vector3>(4096);
        readonly List<int> m_Triangles = new List<int>(12000);

        public Mesh Mesh { get; } = new Mesh { name = "Ghost hand" };

        public VRGhostHandMesh() { Mesh.MarkDynamic(); }

        /// <summary>Rebuilds the mesh. <paramref name="joints"/> are world positions; <paramref name="toLocal"/> maps them into the renderer's space.</summary>
        public void Build(IReadOnlyList<Vector3> joints, Matrix4x4 toLocal)
        {
            m_Vertices.Clear(); m_Normals.Clear(); m_Triangles.Clear();
            var p = new Vector3[HandJoint.Count];
            for (int i = 0; i < HandJoint.Count; i++) p[i] = toLocal.MultiplyPoint3x4(joints[i]);
            // radii follow the hand's size (the scale between world and renderer space is 1 here)
            float s = Vector3.Distance(p[HandJoint.Wrist], p[HandJoint.MiddleMcp]) / ReferencePalmLength;
            s = Mathf.Clamp(s, 0.4f, 2.5f);

            for (int f = 0; f < Fingers.Length; f++)
            {
                var chain = Fingers[f];
                for (int j = 0; j < chain.Length; j++)
                {
                    float t = j / (float)(chain.Length - 1);
                    float r = Mathf.Lerp(BaseRadius[f], TipRadius[f], t) * s;
                    Sphere(p[chain[j]], r);
                    if (j + 1 < chain.Length)
                    {
                        float r2 = Mathf.Lerp(BaseRadius[f], TipRadius[f], (j + 1) / (float)(chain.Length - 1)) * s;
                        Tube(p[chain[j]], p[chain[j + 1]], r, r2);
                    }
                }
            }
            // palm: rounded outline + two faces, plus a wrist stub
            for (int i = 0; i < Palm.Length; i++)
            {
                var a = p[Palm[i]]; var b = p[Palm[(i + 1) % Palm.Length]];
                Tube(a, b, PalmEdgeRadius * s, PalmEdgeRadius * s);
                Sphere(a, PalmEdgeRadius * s);
            }
            PalmFaces(p, PalmHalfThickness * s);
            var wrist = p[HandJoint.Wrist];
            var forearm = wrist + (wrist - p[HandJoint.MiddleMcp]).normalized * 0.035f * s;
            Tube(forearm, wrist, WristRadius * s * 0.95f, WristRadius * s);
            Sphere(wrist, PalmEdgeRadius * s * 1.15f);

            Mesh.Clear();
            Mesh.SetVertices(m_Vertices);
            Mesh.SetNormals(m_Normals);
            Mesh.SetTriangles(m_Triangles, 0, true);
        }

        void PalmFaces(Vector3[] p, float half)
        {
            var c = Vector3.zero;
            foreach (int j in Palm) c += p[j];
            c /= Palm.Length;
            var n = Vector3.Cross(p[HandJoint.IndexMcp] - p[HandJoint.Wrist], p[HandJoint.PinkyMcp] - p[HandJoint.Wrist]);
            if (n.sqrMagnitude < 1e-10f) return;
            n.Normalize();
            for (int side = -1; side <= 1; side += 2)
            {
                var offset = n * (half * side);
                int start = m_Vertices.Count;
                m_Vertices.Add(c + offset); m_Normals.Add(n * side);
                foreach (int j in Palm) { m_Vertices.Add(p[j] + offset); m_Normals.Add(n * side); }
                for (int i = 0; i < Palm.Length; i++)
                {
                    int a = start + 1 + i, b = start + 1 + (i + 1) % Palm.Length;
                    if (side > 0) { m_Triangles.Add(start); m_Triangles.Add(a); m_Triangles.Add(b); }
                    else { m_Triangles.Add(start); m_Triangles.Add(b); m_Triangles.Add(a); }
                }
            }
        }

        static void Basis(Vector3 axis, out Vector3 u, out Vector3 v)
        {
            u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            v = Vector3.Cross(axis, u);
        }

        void Tube(Vector3 a, Vector3 b, float ra, float rb)
        {
            var axis = b - a;
            float len = axis.magnitude;
            if (len < 1e-5f) return;
            axis /= len;
            Basis(axis, out var u, out var v);
            int start = m_Vertices.Count;
            float slope = (ra - rb) / len; // tapered: normals tilt towards the thinner end
            for (int end = 0; end < 2; end++)
            {
                var c = end == 0 ? a : b; float r = end == 0 ? ra : rb;
                for (int i = 0; i < Ring; i++)
                {
                    float ang = i * Mathf.PI * 2f / Ring;
                    var dir = u * Mathf.Cos(ang) + v * Mathf.Sin(ang);
                    m_Vertices.Add(c + dir * r);
                    m_Normals.Add((dir + axis * slope).normalized);
                }
            }
            for (int i = 0; i < Ring; i++)
            {
                int i0 = start + i, i1 = start + (i + 1) % Ring, j0 = i0 + Ring, j1 = i1 + Ring;
                m_Triangles.Add(i0); m_Triangles.Add(j0); m_Triangles.Add(i1);
                m_Triangles.Add(i1); m_Triangles.Add(j0); m_Triangles.Add(j1);
            }
        }

        void Sphere(Vector3 c, float r)
        {
            int start = m_Vertices.Count;
            for (int y = 0; y <= SphereRings; y++)
            {
                float phi = y * Mathf.PI / SphereRings;
                float sy = Mathf.Cos(phi), sr = Mathf.Sin(phi);
                for (int i = 0; i <= Ring; i++)
                {
                    float ang = i * Mathf.PI * 2f / Ring;
                    var n = new Vector3(Mathf.Cos(ang) * sr, sy, Mathf.Sin(ang) * sr);
                    m_Vertices.Add(c + n * r);
                    m_Normals.Add(n);
                }
            }
            int row = Ring + 1;
            for (int y = 0; y < SphereRings; y++)
                for (int i = 0; i < Ring; i++)
                {
                    int a = start + y * row + i, b = a + row;
                    m_Triangles.Add(a); m_Triangles.Add(a + 1); m_Triangles.Add(b);
                    m_Triangles.Add(a + 1); m_Triangles.Add(b + 1); m_Triangles.Add(b);
                }
        }
    }
}
