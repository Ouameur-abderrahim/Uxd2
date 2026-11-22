using UnityEngine;

namespace Anatomia.Simulation
{
    public enum DeformMode { Lung, Diaphragm, Airway }
    public enum BodySide { Center, Left, Right }

    /// <summary>
    /// CPU vertex deformation for soft respiratory structures. Displacement fields are precomputed
    /// once (unit descent + unit expansion, per vertex) from the anatomy, then blended each frame:
    ///   v = rest + down * descent + expand * expansion
    /// The collider keeps the rest mesh, so selection is unaffected.
    /// Requires the source mesh to be Read/Write enabled (set by the model importer settings).
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class BreathingDeformer : MonoBehaviour
    {
        [SerializeField] DeformMode m_Mode;
        [SerializeField] BodySide m_Side;

        Mesh m_SourceMesh;
        Mesh m_Mesh;
        Vector3[] m_Rest, m_Down, m_Expand, m_Work;
        float m_LastDescent = float.NaN, m_LastExpand = float.NaN;

        public DeformMode Mode => m_Mode;
        public BodySide Side => m_Side;
        public bool IsReady => m_Mesh != null;

        public void Configure(DeformMode mode, BodySide side) { m_Mode = mode; m_Side = side; }

        /// <summary>Bounds of the rest mesh in <paramref name="root"/> space (from vertices: accurate).</summary>
        public bool TryGetRootBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            var mf = GetComponent<MeshFilter>();
            var mesh = m_SourceMesh != null ? m_SourceMesh : mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return false;
            var toRoot = root.worldToLocalMatrix * transform.localToWorldMatrix;
            var verts = mesh.vertices;
            if (verts.Length == 0) return false;
            bounds = new Bounds(toRoot.MultiplyPoint3x4(verts[0]), Vector3.zero);
            for (int i = 1; i < verts.Length; i++) bounds.Encapsulate(toRoot.MultiplyPoint3x4(verts[i]));
            return true;
        }

        public void Init(Transform root, ThoraxFrame frame, Bounds region)
        {
            var mf = GetComponent<MeshFilter>();
            m_SourceMesh = mf.sharedMesh;
            if (m_SourceMesh == null || !m_SourceMesh.isReadable)
            {
                Debug.LogWarning($"[Anatomia] BreathingDeformer on '{name}' needs a readable mesh (enable Read/Write on the model).", this);
                return;
            }

            m_Mesh = Instantiate(m_SourceMesh);
            m_Mesh.name = m_SourceMesh.name + "_breathing";
            m_Mesh.MarkDynamic();
            mf.sharedMesh = m_Mesh;

            m_Rest = m_Mesh.vertices;
            int n = m_Rest.Length;
            m_Down = new Vector3[n];
            m_Expand = new Vector3[n];
            m_Work = new Vector3[n];

            var toRoot = root.worldToLocalMatrix * transform.localToWorldMatrix;
            var toLocal = toRoot.inverse;

            float hMin = region.min.y, hMax = region.max.y;
            Vector3 c = region.center;
            float sideSign = Mathf.Sign(Vector3.Dot(c - frame.SpineCenter, frame.Lateral));
            if (sideSign == 0f) sideSign = 1f;
            float halfWidth = 1e-4f, antMin = float.MaxValue, antMax = float.MinValue, halfHoriz = 1e-4f;
            for (int k = 0; k < 8; k++)
            {
                var corner = new Vector3((k & 1) == 0 ? region.min.x : region.max.x, (k & 2) == 0 ? region.min.y : region.max.y, (k & 4) == 0 ? region.min.z : region.max.z);
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(Vector3.Dot(corner - frame.SpineCenter, frame.Lateral)));
                float a = Vector3.Dot(corner, frame.Anterior);
                antMin = Mathf.Min(antMin, a); antMax = Mathf.Max(antMax, a);
                halfHoriz = Mathf.Max(halfHoriz, Vector3.ProjectOnPlane(corner - c, frame.Up).magnitude);
            }

            for (int i = 0; i < n; i++)
            {
                Vector3 p = toRoot.MultiplyPoint3x4(m_Rest[i]);
                float h = Mathf.InverseLerp(hMin, hMax, p.y);
                Vector3 down = Vector3.zero, expand = Vector3.zero;

                switch (m_Mode)
                {
                    case DeformMode.Lung:
                    {
                        // Base follows the diaphragm, apex stays anchored under the clavicle.
                        down = -frame.Up * Mathf.Pow(1f - h, 1.6f);
                        float s = Vector3.Dot(p - frame.SpineCenter, frame.Lateral);
                        float lateral = Mathf.Clamp01(Mathf.Abs(s) / halfWidth);
                        float ant = Mathf.InverseLerp(antMin, antMax, Vector3.Dot(p, frame.Anterior));
                        float apexDamp = 1f - 0.8f * BreathingCycle.Smooth(0.8f, 1f, h);
                        // Lower lobes widen laterally (bucket handle), upper lobes move forward (pump handle).
                        expand = (frame.Lateral * sideSign * lateral * (0.55f + 0.45f * (1f - h))
                                  + frame.Anterior * ant * (0.45f + 0.55f * h)) * apexDamp;
                        break;
                    }
                    case DeformMode.Diaphragm:
                    {
                        Vector3 horiz = Vector3.ProjectOnPlane(p - c, frame.Up);
                        float r = Mathf.Clamp01(horiz.magnitude / halfHoriz);
                        // Central tendon (top of the dome) descends most; costal/vertebral attachments stay put.
                        float w = BreathingCycle.Smooth(0.1f, 1f, h) * (1f - 0.6f * BreathingCycle.Smooth(0.55f, 1f, r));
                        down = -frame.Up * w;
                        if (horiz.sqrMagnitude > 1e-10f)
                            expand = horiz.normalized * BreathingCycle.Smooth(0.45f, 1f, r) * (1f - h) * 0.6f;
                        break;
                    }
                    case DeformMode.Airway:
                    {
                        down = -frame.Up * Mathf.Pow(1f - h, 1.3f) * 0.45f;
                        float s = Vector3.Dot(p - frame.SpineCenter, frame.Lateral);
                        expand = frame.Lateral * Mathf.Sign(s) * Mathf.Clamp01(Mathf.Abs(s) / halfWidth) * 0.35f * (1f - h);
                        break;
                    }
                }

                m_Down[i] = toLocal.MultiplyVector(down);
                m_Expand[i] = toLocal.MultiplyVector(expand);
            }

            // Enlarge bounds once so culling stays correct for the maximal pose.
            var b = m_Mesh.bounds;
            float pad = toLocal.MultiplyVector(new Vector3(0.08f, 0.08f, 0.08f)).magnitude;
            b.Expand(pad);
            m_Mesh.bounds = b;
            m_LastDescent = m_LastExpand = float.NaN;
        }

        public void Apply(float descent, float expansion)
        {
            if (m_Mesh == null) return;
            if (Mathf.Approximately(descent, m_LastDescent) && Mathf.Approximately(expansion, m_LastExpand)) return;
            m_LastDescent = descent; m_LastExpand = expansion;
            for (int i = 0; i < m_Rest.Length; i++)
                m_Work[i] = m_Rest[i] + m_Down[i] * descent + m_Expand[i] * expansion;
            m_Mesh.SetVertices(m_Work);
        }

        void OnDestroy()
        {
            if (m_Mesh != null)
            {
                var mf = GetComponent<MeshFilter>();
                if (mf != null && m_SourceMesh != null) mf.sharedMesh = m_SourceMesh;
                if (Application.isPlaying) Destroy(m_Mesh); else DestroyImmediate(m_Mesh);
            }
        }
    }
}
