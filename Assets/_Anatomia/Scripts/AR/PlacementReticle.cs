using UnityEngine;

namespace Anatomia.AR
{
    /// <summary>
    /// Flat placement ring shown on detected surfaces. The ring mesh is generated procedurally
    /// (no external asset) and gently pulses to invite a tap.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PlacementReticle : MonoBehaviour
    {
        [SerializeField] float m_Radius = 0.12f;
        [SerializeField] float m_Thickness = 0.012f;
        [SerializeField] int m_Segments = 64;
        [SerializeField] float m_PulseAmplitude = 0.06f;

        void Awake()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf.sharedMesh == null) mf.sharedMesh = BuildRing(m_Radius, m_Thickness, m_Segments);
        }

        void Update()
        {
            float s = 1f + Mathf.Sin(Time.time * 3f) * m_PulseAmplitude;
            transform.localScale = new Vector3(s, 1f, s);
        }

        public static Mesh BuildRing(float radius, float thickness, int segments)
        {
            segments = Mathf.Max(8, segments);
            var mesh = new Mesh { name = "ReticleRing" };
            var v = new Vector3[(segments + 1) * 2 + 4];
            var tris = new int[segments * 6 + 6];
            float inner = radius - thickness, y = 0.002f;
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d * inner + Vector3.up * y;
                v[i * 2 + 1] = d * radius + Vector3.up * y;
                if (i < segments)
                {
                    int t = i * 6, b = i * 2;
                    tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }
            // Small forward-pointing triangle showing where the model will face.
            int o = (segments + 1) * 2;
            v[o] = new Vector3(-0.025f, y, inner - 0.01f);
            v[o + 1] = new Vector3(0f, y, inner - 0.045f + 0.06f);
            v[o + 2] = new Vector3(0.025f, y, inner - 0.01f);
            v[o + 3] = Vector3.zero;
            int tt = segments * 6;
            tris[tt] = o; tris[tt + 1] = o + 1; tris[tt + 2] = o + 2;
            tris[tt + 3] = o; tris[tt + 4] = o + 2; tris[tt + 5] = o + 1;
            mesh.vertices = v;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
