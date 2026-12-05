using System;
using System.Collections.Generic;
using UnityEngine;

namespace Anatomia.Simulation
{
    [Serializable]
    public class RibEntry
    {
        [Range(1, 12)] public int index = 1;
        public BodySide side;
        public Transform rib;
        [Tooltip("Costal cartilage attached to this rib (ribs 1–10). Moves rigidly with the rib.")]
        public Transform cartilage;
    }

    /// <summary>
    /// Rigid rib kinematics. Each rib rotates about its own costovertebral axis (rib head → neck),
    /// estimated from the mesh: upper ribs, whose necks point laterally, produce a "pump-handle"
    /// elevation of the sternum; lower ribs, whose necks point backwards, produce a "bucket-handle"
    /// widening of the chest. Rib pivots are at the rib head (set by Tools/Blender/export_thorax.py).
    /// </summary>
    public class RibCageMotion : MonoBehaviour
    {
        [SerializeField] List<RibEntry> m_Ribs = new List<RibEntry>();
        [SerializeField] Transform m_Sternum;
        [Tooltip("Relative excursion of ribs 1..12 (first rib and floating ribs move less).")]
        [SerializeField] float[] m_Gains = { 0.35f, 0.8f, 0.95f, 1f, 1f, 1f, 1f, 0.95f, 0.9f, 0.85f, 0.55f, 0.45f };

        class RibState
        {
            public RibEntry Entry;
            public Quaternion RestRot;
            public Vector3 RestPos;
            public Vector3 AxisLocal;
            public float Sign = 1f;
            public Vector3 CartRestPos;
            public Quaternion CartRestRot;
        }

        readonly List<RibState> m_States = new List<RibState>();
        Vector3 m_SternumRestPos;
        Vector3 m_SternumDirParent;
        bool m_Ready;

        public IReadOnlyList<RibEntry> Ribs => m_Ribs;
        public Transform Sternum => m_Sternum;
        public bool IsReady => m_Ready;

        public void Configure(List<RibEntry> ribs, Transform sternum) { m_Ribs = ribs; m_Sternum = sternum; }

        public void Init(Transform root, ThoraxFrame frame)
        {
            m_States.Clear();
            foreach (var e in m_Ribs)
            {
                if (e == null || e.rib == null) continue;
                var st = new RibState
                {
                    Entry = e,
                    RestRot = e.rib.localRotation,
                    RestPos = e.rib.localPosition
                };
                if (e.cartilage != null) { st.CartRestPos = e.cartilage.localPosition; st.CartRestRot = e.cartilage.localRotation; }
                ComputeAxis(root, frame, st);
                m_States.Add(st);
            }

            if (m_Sternum != null)
            {
                m_SternumRestPos = m_Sternum.localPosition;
                var dirRoot = (frame.Anterior * 0.85f + frame.Up * 0.5f).normalized;
                var parent = m_Sternum.parent;
                var world = root.TransformVector(dirRoot);
                m_SternumDirParent = parent != null ? parent.InverseTransformVector(world) : world;
            }
            m_Ready = true;
        }

        void ComputeAxis(Transform root, ThoraxFrame frame, RibState st)
        {
            var rib = st.Entry.rib;
            var mf = rib.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            Vector3 axis = Vector3.zero;
            Vector3 testPoint = Vector3.zero;

            if (mesh != null && mesh.isReadable)
            {
                var v = mesh.vertices;
                float maxD = 0f;
                foreach (var p in v) maxD = Mathf.Max(maxD, p.magnitude);
                int count = 0;
                foreach (var p in v)
                {
                    float d = p.magnitude;
                    if (d > maxD * 0.04f && d < maxD * 0.16f) { axis += p / d; count++; }
                }
                if (count > 0) axis /= count;
                if (axis.sqrMagnitude > 1e-6f)
                {
                    axis.Normalize();
                    float best = -1f;
                    foreach (var p in v)
                    {
                        float off = (p - axis * Vector3.Dot(p, axis)).sqrMagnitude;
                        if (off > best) { best = off; testPoint = p; }
                    }
                }
            }

            if (axis.sqrMagnitude < 1e-6f)
            {
                // Fallback: lateral axis (pure pump handle).
                axis = rib.InverseTransformDirection(root.TransformDirection(frame.Lateral)).normalized;
                testPoint = rib.InverseTransformDirection(root.TransformDirection(frame.Anterior)) * 0.1f;
            }
            st.AxisLocal = axis;

            // Choose the rotation sign that elevates the rib shaft during inspiration.
            float before = root.InverseTransformPoint(rib.TransformPoint(testPoint)).y;
            rib.localRotation = st.RestRot * Quaternion.AngleAxis(5f, axis);
            float after = root.InverseTransformPoint(rib.TransformPoint(testPoint)).y;
            rib.localRotation = st.RestRot;
            st.Sign = after >= before ? 1f : -1f;
        }

        float Gain(int index)
        {
            int i = Mathf.Clamp(index - 1, 0, m_Gains.Length - 1);
            return m_Gains.Length > 0 ? m_Gains[i] : 1f;
        }

        /// <param name="angleDeg">Peak rib rotation for this frame (already scaled by the breathing amount).</param>
        /// <param name="sternumShift">Sternum displacement in model-root units (metres at scale 1).</param>
        public void Apply(float angleDeg, float sternumShift)
        {
            if (!m_Ready) return;
            foreach (var st in m_States)
            {
                var e = st.Entry;
                if (e.rib == null) continue;
                var q = Quaternion.AngleAxis(angleDeg * Gain(e.index) * st.Sign, st.AxisLocal);
                e.rib.localRotation = st.RestRot * q;
                if (e.cartilage != null)
                {
                    var rParent = st.RestRot * q * Quaternion.Inverse(st.RestRot);
                    e.cartilage.localPosition = st.RestPos + rParent * (st.CartRestPos - st.RestPos);
                    e.cartilage.localRotation = rParent * st.CartRestRot;
                }
            }
            if (m_Sternum != null) m_Sternum.localPosition = m_SternumRestPos + m_SternumDirParent * sternumShift;
        }

        public void ResetPose() => Apply(0f, 0f);
    }
}
