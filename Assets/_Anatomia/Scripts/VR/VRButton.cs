using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Anatomia.VR
{
    /// <summary>Visual role of a world-space button (same palette as the 2D app).</summary>
    public enum VRButtonStyle { Secondary, Primary, Accent, Danger }

    /// <summary>Large world-space target with independent hover feedback for both hands.</summary>
    public class VRButton : MonoBehaviour
    {
        public event Action Pressed;
        TextMesh m_Text;
        MeshRenderer m_Back, m_Shadow;
        BoxCollider m_Collider;
        Mesh m_Mesh, m_ShadowMesh;
        MaterialPropertyBlock m_Colors;
        VRButtonStyle m_Style;
        bool m_On, m_Interactable = true;
        int m_HoverPointers;
        Vector2 m_Size;
        float m_PressUntil;

        public string Label
        {
            get => m_Text != null ? m_Text.text : "";
            set { if (m_Text != null) { m_Text.text = value; FitLabel(); } }
        }
        public bool On { get => m_On; set { m_On = value; Refresh(); } }
        public bool Interactable => m_Interactable;
        public VRButtonStyle Style { get => m_Style; set { m_Style = value; Refresh(); } }

        // Palette (matches Anatomia.uss): idle, hover, on/selected, label colours.
        static readonly Color Ink = new Color(0.19f, 0.15f, 0.30f);
        static readonly Color Primary = new Color(0.443f, 0.267f, 0.769f);   // #7144C4
        static readonly Color PrimaryDark = new Color(0.314f, 0.188f, 0.573f); // #503092
        static readonly Color Accent = new Color(0.071f, 0.482f, 0.412f);    // #127B69
        static readonly Color Danger = new Color(0.871f, 0.294f, 0.314f);    // #DE4B50
        static readonly Color Lavender = new Color(0.957f, 0.941f, 0.988f);  // #F4F0FC
        static readonly Color PressedColor = new Color(0.09f, 0.62f, 0.41f);

        static Color Idle(VRButtonStyle s) => s == VRButtonStyle.Primary ? Primary : s == VRButtonStyle.Accent ? Accent : s == VRButtonStyle.Danger ? Danger : Lavender;
        static Color Hover(VRButtonStyle s) => s == VRButtonStyle.Secondary ? new Color(0.85f, 0.80f, 0.96f) : Color.Lerp(Idle(s), Color.white, 0.18f);

        public static VRButton Create(Transform parent, string label, Vector3 localPos, Vector2 size, Font font, Material material, Action onPress)
            => Create(parent, label, localPos, size, font, material, onPress, VRButtonStyle.Secondary);

        public static VRButton Create(Transform parent, string label, Vector3 localPos, Vector2 size, Font font, Material material, Action onPress, VRButtonStyle style)
        {
            var go = new GameObject("VRButton_" + label);
            go.layer = 5; // Built-in UI layer: ray queries do not compete with hundreds of organ meshes.
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var b = go.AddComponent<VRButton>();
            b.m_Size = size;
            b.m_Style = style;
            b.m_Mesh = RoundedRect(size, Mathf.Min(0.018f, size.y * 0.22f));
            go.AddComponent<MeshFilter>().sharedMesh = b.m_Mesh;
            b.m_Back = go.AddComponent<MeshRenderer>();
            b.m_Back.sharedMaterial = material;
            b.m_Back.shadowCastingMode = ShadowCastingMode.Off;
            b.m_Back.receiveShadows = false;
            // soft drop shadow, slightly below and behind the face
            var shadow = new GameObject("Shadow");
            shadow.layer = go.layer;
            shadow.transform.SetParent(go.transform, false);
            shadow.transform.localPosition = new Vector3(0f, -0.006f, 0.004f);
            b.m_ShadowMesh = RoundedRect(size + new Vector2(0.006f, 0.004f), Mathf.Min(0.02f, size.y * 0.24f));
            shadow.AddComponent<MeshFilter>().sharedMesh = b.m_ShadowMesh;
            b.m_Shadow = shadow.AddComponent<MeshRenderer>();
            b.m_Shadow.sharedMaterial = material;
            b.m_Shadow.shadowCastingMode = ShadowCastingMode.Off;
            b.m_Shadow.receiveShadows = false;
            b.m_Shadow.sortingOrder = -1;
            var sp = new MaterialPropertyBlock();
            sp.SetColor("_BaseColor", new Color(0.08f, 0.05f, 0.16f, 0.28f));
            sp.SetColor("_Color", new Color(0.08f, 0.05f, 0.16f, 0.28f));
            b.m_Shadow.SetPropertyBlock(sp);
            b.m_Collider = go.AddComponent<BoxCollider>();
            b.m_Collider.size = new Vector3(size.x, size.y, 0.012f);
            go.AddComponent<VRButtonTarget>().Button = b;
            var text = new GameObject("Label");
            text.transform.SetParent(go.transform, false);
            text.transform.localPosition = new Vector3(0f, 0f, -0.008f);
            b.m_Text = text.AddComponent<TextMesh>();
            b.m_Text.font = font;
            text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            text.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            text.GetComponent<MeshRenderer>().sortingOrder = 1;
            b.m_Text.fontSize = 64;
            b.m_Text.anchor = TextAnchor.MiddleCenter;
            b.m_Text.alignment = TextAlignment.Center;
            b.m_Text.richText = false;
            b.Label = label;
            if (onPress != null) b.Pressed += onPress;
            b.Refresh();
            return b;
        }

        void FitLabel()
        {
            m_Text.transform.localScale = Vector3.one;
            m_Text.characterSize = 0.008f;
            var bounds = m_Text.GetComponent<MeshRenderer>().localBounds;
            float scale = Mathf.Min(1f, (m_Size.x - 0.024f) / Mathf.Max(0.001f, bounds.size.x),
                (m_Size.y - 0.018f) / Mathf.Max(0.001f, bounds.size.y));
            m_Text.transform.localScale = Vector3.one * scale;
        }

        public void SetInteractable(bool enabled)
        {
            m_Interactable = enabled;
            if (m_Collider != null) m_Collider.enabled = enabled;
            if (!enabled) m_HoverPointers = 0;
            Refresh();
        }

        public void SetHover(bool hover, int pointer = 0)
        {
            int bit = 1 << Mathf.Clamp(pointer, 0, 2); // 0 left, 1 right controller, 2 webcam hand cursor
            m_HoverPointers = hover ? m_HoverPointers | bit : m_HoverPointers & ~bit;
            Refresh();
        }

        public void Press()
        {
            if (!m_Interactable || !isActiveAndEnabled) return;
            m_PressUntil = Time.unscaledTime + 0.16f;
            Refresh();
            Pressed?.Invoke();
        }

        void Update()
        {
            if (m_PressUntil <= 0 || Time.unscaledTime < m_PressUntil) return;
            m_PressUntil = 0;
            Refresh();
        }

        void OnDisable() { m_HoverPointers = 0; m_PressUntil = 0; Refresh(); }

        void Refresh()
        {
            if (m_Back == null) return;
            if (m_Colors == null) m_Colors = new MaterialPropertyBlock();
            bool hover = m_HoverPointers != 0;
            Color c;
            if (!m_Interactable) c = new Color(0.86f, 0.85f, 0.89f);
            else if (m_PressUntil > 0) c = PressedColor;
            else if (m_On) c = hover ? Color.Lerp(PrimaryDark, Primary, 0.5f) : PrimaryDark;
            else c = hover ? Hover(m_Style) : Idle(m_Style);
            m_Colors.SetColor("_BaseColor", c);
            m_Colors.SetColor("_Color", c);
            m_Back.SetPropertyBlock(m_Colors);
            if (m_Shadow != null) m_Shadow.enabled = m_Interactable;
            bool darkFace = m_Interactable && (m_On || m_PressUntil > 0 || m_Style != VRButtonStyle.Secondary);
            if (m_Text != null) m_Text.color = darkFace ? Color.white : m_Interactable ? Ink : new Color(0.55f, 0.52f, 0.60f);
        }

        /// <summary>Flat rounded rectangle centred on the origin (facing −Z), used by buttons and panels.</summary>
        public static Mesh RoundedRect(Vector2 size, float radius, int segments = 6)
        {
            radius = Mathf.Clamp(radius, 0.0005f, Mathf.Min(size.x, size.y) * 0.5f);
            int perimeter = 4 * (segments + 1);
            var vertices = new Vector3[perimeter + 1];
            var triangles = new int[perimeter * 3];
            for (int corner = 0; corner < 4; corner++)
            {
                float sx = corner == 0 || corner == 3 ? 1 : -1;
                float sy = corner < 2 ? 1 : -1;
                var center = new Vector2(sx * (size.x * 0.5f - radius), sy * (size.y * 0.5f - radius));
                for (int j = 0; j <= segments; j++)
                {
                    float angle = (corner * 90f + j * 90f / segments) * Mathf.Deg2Rad;
                    int i = corner * (segments + 1) + j;
                    vertices[i + 1] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    triangles[i * 3] = 0;
                    triangles[i * 3 + 1] = (i + 1) % perimeter + 1;
                    triangles[i * 3 + 2] = i + 1;
                }
            }
            var mesh = new Mesh { name = "VR rounded target", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy()
        {
            foreach (var mesh in new[] { m_Mesh, m_ShadowMesh })
            {
                if (mesh == null) continue;
                if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            }
        }
    }
}
