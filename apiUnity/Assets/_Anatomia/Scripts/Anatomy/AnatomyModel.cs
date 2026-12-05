using System.Collections.Generic;
using Anatomia.Core;
using UnityEngine;

namespace Anatomia.Anatomy
{
    /// <summary>
    /// Root controller of an anatomical model: selection, highlighting, isolation,
    /// per-organ visibility/transparency and per-layer visibility/opacity.
    /// All visual state is recomputed in one place (<see cref="ApplyAll"/>) so states never conflict.
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyModel : MonoBehaviour
    {
        [SerializeField] AnatomySystemData m_System;
        [SerializeField] Material m_OrganMaterial;
        [SerializeField] List<OrganView> m_Parts = new List<OrganView>();
        [Tooltip("Opacity applied to an organ made 'transparent' from the info panel.")]
        [SerializeField, Range(0.05f, 0.9f)] float m_GhostAlpha = 0.25f;
        [Tooltip("Parts more transparent than this are ignored by picking, so users can tap through them.")]
        [SerializeField, Range(0f, 1f)] float m_PickAlphaThreshold = 0.35f;
        [SerializeField] Color m_HighlightColor = new Color(0.25f, 0.85f, 1f, 1f);

        readonly Dictionary<AnatomyLayer, bool> m_LayerVisible = new Dictionary<AnatomyLayer, bool>();
        readonly Dictionary<AnatomyLayer, float> m_LayerOpacity = new Dictionary<AnatomyLayer, float>();
        readonly HashSet<OrganData> m_Hidden = new HashSet<OrganData>();
        readonly HashSet<OrganData> m_Ghosted = new HashSet<OrganData>();
        readonly List<OrganData> m_Organs = new List<OrganData>();
        readonly RaycastHit[] m_Hits = new RaycastHit[64];
        readonly HashSet<AnatomySystemId> m_HiddenSystems = new HashSet<AnatomySystemId>();
        readonly HashSet<AnatomySystemId> m_Restricted = new HashSet<AnatomySystemId>();
        readonly Dictionary<AnatomySystemId, float> m_SystemOpacity = new Dictionary<AnatomySystemId, float>();
        readonly List<AnatomySystemId> m_SystemsPresent = new List<AnatomySystemId>();
        readonly HashSet<OrganData> m_Forced = new HashSet<OrganData>();
        readonly Dictionary<OrganView, float> m_AnimHighlight = new Dictionary<OrganView, float>();
        readonly Dictionary<OrganView, Color> m_AnimColor = new Dictionary<OrganView, Color>();
        float m_Explode;
        Vector3 m_ExplodeCenterLocal;
        bool m_ExplodeCenterReady;

        OrganData m_Selected;
        OrganData m_Isolated;
        OrganData m_Hint; // used to reveal the correct answer in identification challenges
        bool m_Initialized;
        float m_HighlightTime;

        public AnatomySystemData System => m_System;
        public IReadOnlyList<OrganView> Parts => m_Parts;
        public IReadOnlyList<OrganData> Organs { get { EnsureInit(); return m_Organs; } }
        public OrganData Selected => m_Selected;
        public OrganData Isolated => m_Isolated;
        public IReadOnlyList<AnatomySystemId> SystemsPresent { get { EnsureInit(); return m_SystemsPresent; } }
        public float Explode => m_Explode;
        public Color HighlightColor => m_HighlightColor;

        public void Configure(AnatomySystemData system, Material organMaterial, List<OrganView> parts)
        {
            m_System = system;
            m_OrganMaterial = organMaterial;
            m_Parts = parts;
        }

        void Awake() => EnsureInit();

        public void EnsureInit()
        {
            if (m_Initialized) return;
            m_Initialized = true;
            m_Parts.RemoveAll(p => p == null);
            foreach (var part in m_Parts)
            {
                part.InitMaterial(m_OrganMaterial);
                if (part.Material != null) part.Material.SetColor(OrganShader.HighlightColor, m_HighlightColor);
                if (part.Organ != null && !m_Organs.Contains(part.Organ)) m_Organs.Add(part.Organ);
                if (!m_SystemsPresent.Contains(part.System)) m_SystemsPresent.Add(part.System);
            }
            m_SystemsPresent.Sort();
            if (m_Parts.Count == 0) Debug.LogWarning($"[Anatomia] AnatomyModel '{name}' has no OrganView parts.", this);
            foreach (var layer in AnatomyLayers.All) { m_LayerVisible[layer] = true; m_LayerOpacity[layer] = 1f; }
            ApplyAll();
        }

        void Update()
        {
            if (m_Selected == null && m_Hint == null && m_AnimHighlight.Count == 0) return;
            m_HighlightTime += Time.deltaTime;
            ApplyAll(false);
        }

        // ---------------- Selection ----------------

        public void Select(OrganData organ, OrganView part = null)
        {
            if (organ != null && IsRestricted(organ)) { organ = null; part = null; }
            EnsureInit();
            if (organ != null && !m_Organs.Contains(organ)) return;
            m_Selected = organ;
            m_HighlightTime = 0f;
            ApplyAll();
            EventBus<OrganSelectedEvent>.Publish(new OrganSelectedEvent { Organ = organ, Part = part });
        }

        public void ClearSelection() { if (m_Selected != null) Select(null); }

        public void SetHint(OrganData organ) { m_Hint = organ; m_HighlightTime = 0f; ApplyAll(); }

        // ---------------- Organ visibility ----------------

        public bool IsHidden(OrganData organ) => m_Hidden.Contains(organ);
        public bool IsGhosted(OrganData organ) => m_Ghosted.Contains(organ);

        public void SetHidden(OrganData organ, bool hidden)
        {
            if (organ == null) return;
            if (hidden) { m_Hidden.Add(organ); if (m_Isolated == organ) m_Isolated = null; }
            else m_Hidden.Remove(organ);
            NotifyChanged();
        }

        public void SetGhosted(OrganData organ, bool ghosted)
        {
            if (organ == null) return;
            if (ghosted) m_Ghosted.Add(organ); else m_Ghosted.Remove(organ);
            NotifyChanged();
        }

        /// <summary>Shows only <paramref name="organ"/> (null = leave isolation).</summary>
        public void Isolate(OrganData organ)
        {
            if (IsRestricted(organ)) organ = null; // isolating a restricted organ would show an empty body
            m_Isolated = organ;
            if (organ != null) m_Hidden.Remove(organ);
            NotifyChanged();
        }

        public void ToggleIsolate(OrganData organ) => Isolate(m_Isolated == organ ? null : organ);

        // ---------------- Layers ----------------

        public bool IsLayerVisible(AnatomyLayer layer) => !m_LayerVisible.TryGetValue(layer, out var v) || v;
        public float GetLayerOpacity(AnatomyLayer layer) => m_LayerOpacity.TryGetValue(layer, out var v) ? v : 1f;

        public bool HasLayer(AnatomyLayer layer)
        {
            foreach (var o in Organs) if (o.layer == layer) return true;
            return false;
        }

        public void SetLayerVisible(AnatomyLayer layer, bool visible)
        {
            m_LayerVisible[layer] = visible;
            NotifyChanged();
        }

        public void SetLayerOpacity(AnatomyLayer layer, float opacity)
        {
            m_LayerOpacity[layer] = Mathf.Clamp01(opacity);
            NotifyChanged();
        }

        /// <summary>Restores every organ and layer to fully visible and opaque.</summary>
        public void ShowAll()
        {
            m_Hidden.Clear();
            m_Ghosted.Clear();
            m_Isolated = null;
            m_HiddenSystems.Clear();
            m_SystemOpacity.Clear();
            m_Forced.Clear();
            foreach (var layer in AnatomyLayers.All) { m_LayerVisible[layer] = true; m_LayerOpacity[layer] = 1f; }
            NotifyChanged();
        }

        /// <summary>Full reset: visibility + selection + hint.</summary>
        public void ResetState()
        {
            m_Hint = null;
            ShowAll();
            ClearSelection();
        }

        // ---------------- Queries ----------------

        public bool IsOrganVisible(OrganData organ)
        {
            if (IsRestricted(organ)) return false;
            if (EffectiveAlpha(organ) <= 0.01f) return false;
            if (m_HiddenSystems.Count == 0 || m_Isolated == organ) return true;
            foreach (var p in m_Parts) if (p.Organ == organ && PartAlpha(p) > 0.01f) return true;
            return false;
        }

        /// <summary>Final opacity of one mesh part: organ state × system filter.</summary>
        public float PartAlpha(OrganView part)
        {
            if (part == null || m_Restricted.Contains(part.System)) return 0f;
            float a = EffectiveAlpha(part.Organ);
            if (a <= 0f || m_Isolated == part.Organ) return a;
            if (m_HiddenSystems.Contains(part.System) && !m_Forced.Contains(part.Organ)) return 0f;
            return a * GetSystemOpacity(part.System);
        }

        // ---------------- Systems ----------------

        /// <summary>True when the model contains the system and it is not restricted (restricted systems are not offered).</summary>
        public bool HasSystem(AnatomySystemId id) { EnsureInit(); return m_SystemsPresent.Contains(id) && !m_Restricted.Contains(id); }
        public bool IsSystemVisible(AnatomySystemId id) => !m_HiddenSystems.Contains(id) && !m_Restricted.Contains(id);

        /// <summary>
        /// Systems that must never be shown, selected or picked, whatever the other settings (isolate,
        /// forced organs, hints, ShowAll). Used for child-appropriate content: the reproductive system
        /// is restricted while the anatomy is laid over a real person's webcam image.
        /// </summary>
        public void SetRestrictedSystems(params AnatomySystemId[] ids)
        {
            m_Restricted.Clear();
            if (ids != null) foreach (var id in ids) m_Restricted.Add(id);
            if (m_Selected != null && IsRestricted(m_Selected)) m_Selected = null;
            if (m_Isolated != null && IsRestricted(m_Isolated)) m_Isolated = null;
            if (m_Hint != null && IsRestricted(m_Hint)) m_Hint = null;
            NotifyChanged();
        }

        public bool IsSystemRestricted(AnatomySystemId id) => m_Restricted.Contains(id);

        /// <summary>True when every mesh part of the organ belongs to a restricted system.</summary>
        public bool IsRestricted(OrganData organ)
        {
            if (organ == null || m_Restricted.Count == 0) return false;
            bool any = false;
            foreach (var p in m_Parts)
            {
                if (p == null || p.Organ != organ) continue;
                if (!m_Restricted.Contains(p.System)) return false;
                any = true;
            }
            return any || m_Restricted.Contains(organ.system);
        }
        public float GetSystemOpacity(AnatomySystemId id) => m_SystemOpacity.TryGetValue(id, out var v) ? v : 1f;

        public void SetSystemVisible(AnatomySystemId id, bool visible)
        {
            if (visible) m_HiddenSystems.Remove(id); else m_HiddenSystems.Add(id);
            if (!visible && m_Isolated != null && m_Isolated.system == id) m_Isolated = null;
            NotifyChanged();
        }

        public void SetSystemOpacity(AnatomySystemId id, float opacity)
        {
            m_SystemOpacity[id] = Mathf.Clamp01(opacity);
            NotifyChanged();
        }

        /// <summary>Shows only the given systems (all systems when the list is empty).</summary>
        public void ShowOnlySystems(params AnatomySystemId[] ids)
        {
            m_HiddenSystems.Clear();
            if (ids != null && ids.Length > 0)
                foreach (var s in SystemsPresent)
                    if (global::System.Array.IndexOf(ids, s) < 0) m_HiddenSystems.Add(s);
            NotifyChanged();
        }

        /// <summary>Organs kept visible even when their system is hidden (e.g. two muscles over the skeleton).</summary>
        public void SetForcedVisible(IEnumerable<OrganData> organs)
        {
            m_Forced.Clear();
            if (organs != null) foreach (var o in organs) if (o != null) m_Forced.Add(o);
            NotifyChanged();
        }

        public IEnumerable<OrganView> PartsOf(OrganData organ)
        {
            foreach (var p in m_Parts) if (p != null && p.Organ == organ) yield return p;
        }

        // ---------------- Exploded view ----------------

        /// <summary>0 = assembled, 1 = fully exploded (parts pushed away from the body axis).</summary>
        public void SetExplode(float amount)
        {
            EnsureInit();
            amount = Mathf.Clamp01(amount);
            if (!m_ExplodeCenterReady)
            {
                if (TryGetAllBounds(out var all)) m_ExplodeCenterLocal = transform.InverseTransformPoint(all.center);
                m_ExplodeCenterReady = true;
            }
            m_Explode = amount;
            foreach (var p in m_Parts)
            {
                if (p == null) continue;
                var t = p.transform;
                var rest = p.RestLocalPosition;
                if (amount <= 0f) { t.localPosition = rest; continue; }
                var parent = t.parent != null ? t.parent : transform;
                var restWorld = parent.TransformPoint(rest);
                var c = transform.InverseTransformPoint(restWorld) - m_ExplodeCenterLocal;
                // Radial in the horizontal plane, gentler vertically, in model space.
                var dir = new Vector3(c.x * 1.6f, c.y * 0.35f, c.z * 1.6f + 0.04f * Mathf.Sign(c.z == 0f ? 1f : c.z));
                var worldOffset = transform.TransformVector(dir * amount);
                t.localPosition = rest + parent.InverseTransformVector(worldOffset);
            }
            EventBus<AnatomyStateChangedEvent>.Publish(default);
        }

        // ---------------- Animation overlay ----------------

        /// <summary>Highlight driven by an educational animation (0 removes it). Does not change selection state.</summary>
        public void SetAnimationHighlight(OrganView part, float amount, Color color)
        {
            if (part == null) return;
            if (amount <= 0.001f) { m_AnimHighlight.Remove(part); m_AnimColor.Remove(part); }
            else { m_AnimHighlight[part] = Mathf.Clamp01(amount); m_AnimColor[part] = color; }
        }

        public void ClearAnimationHighlights()
        {
            if (m_AnimHighlight.Count == 0) return;
            m_AnimHighlight.Clear();
            m_AnimColor.Clear();
            ApplyAll();
        }

        public float EffectiveAlpha(OrganData organ)
        {
            if (organ == null) return 0f;
            if (m_Isolated != null && organ != m_Isolated) return 0f;
            if (m_Hidden.Contains(organ)) return 0f;
            if (m_Isolated == organ) return 1f;
            if (!IsLayerVisible(organ.layer)) return 0f;
            float a = GetLayerOpacity(organ.layer);
            if (m_Ghosted.Contains(organ)) a *= m_GhostAlpha;
            return a;
        }

        public bool TryGetOrganBounds(OrganData organ, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var p in m_Parts)
            {
                if (p.Organ != organ || p.Renderer == null) continue;
                if (!any) { bounds = p.WorldBounds; any = true; }
                else bounds.Encapsulate(p.WorldBounds);
            }
            return any;
        }

        public bool TryGetVisibleBounds(out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var p in m_Parts)
            {
                if (p.Renderer == null || PartAlpha(p) <= 0.01f) continue;
                if (!any) { bounds = p.WorldBounds; any = true; }
                else bounds.Encapsulate(p.WorldBounds);
            }
            if (!any) any = TryGetAllBounds(out bounds);
            return any;
        }

        public bool TryGetAllBounds(out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var p in m_Parts)
            {
                if (p.Renderer == null) continue;
                if (!any) { bounds = p.WorldBounds; any = true; }
                else bounds.Encapsulate(p.WorldBounds);
            }
            return any;
        }

        /// <summary>Anchor point for an organ's label (the part flagged as label anchor, else the organ centre).</summary>
        public Vector3 GetLabelAnchor(OrganData organ)
        {
            foreach (var p in m_Parts)
                if (p.Organ == organ && p.IsLabelAnchor && p.Renderer != null) return p.WorldBounds.center;
            return TryGetOrganBounds(organ, out var b) ? b.center : transform.position;
        }

        /// <summary>Returns the closest visible, sufficiently opaque part hit by <paramref name="ray"/>.</summary>
        public bool TryPick(Ray ray, out OrganView part, float maxDistance = 100f)
        {
            part = null;
            int count = Physics.RaycastNonAlloc(ray, m_Hits, maxDistance, ~0, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = m_Hits[i];
                var view = hit.collider.GetComponent<OrganView>();
                if (view == null || view.Organ == null || !m_Parts.Contains(view)) continue;
                if (PartAlpha(view) < m_PickAlphaThreshold) continue;
                if (hit.distance < best) { best = hit.distance; part = view; }
            }
            return part != null;
        }

        // ---------------- Rendering ----------------

        void NotifyChanged()
        {
            ApplyAll();
            EventBus<AnatomyStateChangedEvent>.Publish(default);
        }

        void ApplyAll(bool force = true)
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(m_HighlightTime * 4.5f);
            foreach (var p in m_Parts)
            {
                if (p == null) continue;
                float alpha = PartAlpha(p);
                bool hinted = m_Hint != null && p.Organ == m_Hint;
                if (hinted && alpha < 0.6f && !m_Restricted.Contains(p.System)) alpha = 0.6f; // a hint must always be visible
                float highlight = p.Organ != null && (p.Organ == m_Selected || hinted) ? pulse : 0f;
                var color = m_HighlightColor;
                if (m_AnimHighlight.TryGetValue(p, out var anim) && anim > highlight)
                {
                    highlight = anim;
                    color = m_AnimColor[p];
                }
                if (p.Material != null) p.Material.SetColor(OrganShader.HighlightColor, color);
                p.ApplyVisual(alpha > 0.01f, alpha, highlight);
            }
        }
    }
}
