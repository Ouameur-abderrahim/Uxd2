using UnityEngine;

namespace Anatomia.WebcamXR
{
    /// <summary>
    /// Shows the webcam image behind the 3D model: a quad parented to the camera, near its far
    /// plane, sized to the view ("cover" keeps the camera aspect ratio and crops; "fit" letterboxes),
    /// with mirroring and the camera's rotation/flip metadata applied.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class WebcamBackground : MonoBehaviour
    {
        [SerializeField] WebcamManager m_Webcam;
        [SerializeField] Camera m_Camera;
        [SerializeField] bool m_Cover = true;
        [SerializeField, Range(0f, 0.8f)] float m_Dim = 0.08f;

        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        static readonly int UVScaleOffset = Shader.PropertyToID("_UVScaleOffset");
        static readonly int Rotation = Shader.PropertyToID("_Rotation");
        static readonly int Dim = Shader.PropertyToID("_Dim");

        MeshRenderer m_Renderer;
        Material m_Material;
        Vector2 m_UVScale = new Vector2(-1f, 1f);

        public bool Cover { get => m_Cover; set => m_Cover = value; }

        public void Configure(WebcamManager webcam, Camera cam) { m_Webcam = webcam; m_Camera = cam; }

        void Awake()
        {
            m_Renderer = GetComponent<MeshRenderer>();
            var mf = GetComponent<MeshFilter>();
            if (mf.sharedMesh == null) mf.sharedMesh = BuildQuad();
            if (m_Renderer.sharedMaterial != null) m_Material = new Material(m_Renderer.sharedMaterial);
            else m_Material = new Material(Shader.Find("Anatomia/WebcamBackground"));
            m_Renderer.sharedMaterial = m_Material;
            m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "WebcamQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            return m;
        }

        /// <summary>UV scale so the image keeps its aspect ratio on a screen of the given aspect.</summary>
        public static Vector2 ComputeUVScale(float imageAspect, float screenAspect, bool cover, bool mirror)
        {
            var s = Vector2.one;
            if (imageAspect <= 0f || screenAspect <= 0f) return s;
            float r = screenAspect / imageAspect;
            if (cover) { if (r > 1f) s.y = 1f / r; else s.x = r; }
            else { if (r > 1f) s.x = r; else s.y = 1f / r; }
            if (mirror) s.x = -s.x;
            return s;
        }

        /// <summary>
        /// Camera-image point (normalized, x right, y down, as delivered to vision code) → viewport
        /// point (0..1, y up) where it is displayed, taking mirroring and cropping into account.
        /// </summary>
        public Vector2 ImageToViewport(Vector2 image)
        {
            // Vision code receives upright top-down rows, i.e. uv = (x, 1 - y) before any vertical flip.
            var uv = new Vector2(image.x, 1f - image.y);
            var s = new Vector2(m_UVScale.x, Mathf.Abs(m_UVScale.y));
            return new Vector2((uv.x - 0.5f) / s.x + 0.5f, (uv.y - 0.5f) / s.y + 0.5f);
        }

        void LateUpdate()
        {
            bool show = m_Webcam != null && m_Webcam.HasFrame && m_Camera != null;
            m_Renderer.enabled = show;
            if (!show) return;
            var tex = m_Webcam.Texture;
            if (tex.wrapMode != TextureWrapMode.Clamp) tex.wrapMode = TextureWrapMode.Clamp;
            int rot = m_Webcam.RotationAngle;
            bool sideways = rot % 180 != 0;
            float imageAspect = sideways ? (float)tex.height / tex.width : (float)tex.width / tex.height;
            var scale = ComputeUVScale(imageAspect, m_Camera.aspect, m_Cover, m_Webcam.Mirror);
            if (m_Webcam.VerticallyMirrored) scale.y = -scale.y;
            m_UVScale = scale;
            m_Material.SetTexture(MainTex, tex);
            m_Material.SetVector(UVScaleOffset, new Vector4(scale.x, scale.y, 0f, 0f));
            m_Material.SetFloat(Rotation, -rot);
            m_Material.SetFloat(Dim, m_Dim);

            // Fill the view near the far plane (the shader ignores depth anyway).
            float d = m_Camera.farClipPlane * 0.9f;
            float h = 2f * d * Mathf.Tan(m_Camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            transform.SetParent(m_Camera.transform, false);
            transform.localPosition = new Vector3(0f, 0f, d);
            transform.localRotation = Quaternion.identity;
            transform.localScale = new Vector3(h * m_Camera.aspect, h, 1f);
        }

        void OnDestroy()
        {
            if (m_Material != null) { if (Application.isPlaying) Destroy(m_Material); else DestroyImmediate(m_Material); }
        }
    }
}
