using Anatomia.Core;
using UnityEngine;

namespace Anatomia.Anatomy
{
    /// <summary>
    /// One selectable mesh of the anatomical model. Several OrganViews can share the same
    /// OrganData (e.g. the 3 lobes of the right lung, the 24 ribs).
    /// Visual state is driven exclusively by <see cref="AnatomyModel"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class OrganView : MonoBehaviour
    {
        [SerializeField] OrganData m_Organ;
        [Tooltip("Optional name of this specific part, e.g. 'Lobe supérieur'.")]
        [SerializeField] LocalizedText m_PartName;
        [SerializeField] MeshRenderer m_Renderer;
        [SerializeField] Collider m_Collider;
        [Tooltip("Labels for this organ are anchored on this part.")]
        [SerializeField] bool m_IsLabelAnchor;
        [Tooltip("System this part belongs to in this model (used by the per-system visibility filter).")]
        [SerializeField] AnatomySystemId m_System;
        [Tooltip("Stable part key from the model manifest, e.g. 'L', 'R', 'superior', 'L03'.")]
        [SerializeField] string m_PartKey;

        Material m_Material;
        Vector3 m_RestLocalPosition;
        bool m_RestCaptured;

        public OrganData Organ => m_Organ;
        public LocalizedText PartName => m_PartName;
        public MeshRenderer Renderer => m_Renderer;
        public Collider Collider => m_Collider;
        public bool IsLabelAnchor => m_IsLabelAnchor;
        public Material Material => m_Material;
        public AnatomySystemId System => m_System;
        public string PartKey => m_PartKey;

        public void Configure(OrganData organ, MeshRenderer meshRenderer, Collider col, LocalizedText partName, bool labelAnchor)
        {
            m_Organ = organ;
            m_Renderer = meshRenderer;
            m_Collider = col;
            m_PartName = partName;
            m_IsLabelAnchor = labelAnchor;
            m_System = organ != null ? organ.system : default;
        }

        public void SetAtlasInfo(AnatomySystemId system, string partKey)
        {
            m_System = system;
            m_PartKey = partKey;
        }

        /// <summary>Rest local position, captured once (used by the exploded view).</summary>
        public Vector3 RestLocalPosition
        {
            get { if (!m_RestCaptured) { m_RestLocalPosition = transform.localPosition; m_RestCaptured = true; } return m_RestLocalPosition; }
        }

        /// <summary>Creates the per-part material instance from the shared organ material.</summary>
        public void InitMaterial(Material template)
        {
            if (m_Renderer == null) m_Renderer = GetComponent<MeshRenderer>();
            if (m_Renderer == null || template == null) return;
            m_Material = new Material(template) { name = template.name + "_" + name };
            if (m_Organ != null) m_Material.SetColor(OrganShader.BaseColor, m_Organ.color);
            m_Renderer.sharedMaterial = m_Material;
        }

        public void ApplyVisual(bool visible, float alpha, float highlight)
        {
            if (m_Renderer != null) m_Renderer.enabled = visible;
            if (m_Collider != null) m_Collider.enabled = visible;
            if (m_Material != null && visible) OrganShader.Apply(m_Material, alpha, highlight);
        }

        public Bounds WorldBounds => m_Renderer != null ? m_Renderer.bounds : new Bounds(transform.position, Vector3.zero);

        void OnDestroy()
        {
            if (m_Material == null) return;
            if (Application.isPlaying) Destroy(m_Material); else DestroyImmediate(m_Material);
        }
    }

    /// <summary>Property ids and render-state helpers for the Anatomia/Organ shader.</summary>
    public static class OrganShader
    {
        public const string ShaderName = "Anatomia/Organ";
        public static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public static readonly int Alpha = Shader.PropertyToID("_Alpha");
        public static readonly int Highlight = Shader.PropertyToID("_Highlight");
        public static readonly int HighlightColor = Shader.PropertyToID("_HighlightColor");
        public static readonly int ZWrite = Shader.PropertyToID("_ZWrite");

        public const int OpaqueQueue = 2000;
        public const int TransparentQueue = 3000;

        public static void Apply(Material m, float alpha, float highlight)
        {
            bool opaque = alpha >= 0.995f;
            m.SetFloat(Alpha, Mathf.Clamp01(alpha));
            m.SetFloat(Highlight, Mathf.Clamp01(highlight));
            m.SetFloat(ZWrite, opaque ? 1f : 0f);
            m.renderQueue = opaque ? OpaqueQueue : TransparentQueue;
        }
    }
}
