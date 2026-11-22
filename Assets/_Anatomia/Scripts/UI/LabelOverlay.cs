using System;
using System.Collections.Generic;
using Anatomia.Anatomy;
using Anatomia.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.UI
{
    /// <summary>
    /// Screen-space organ labels with leader lines, anchored to 3D points of the model.
    /// Labels are pushed to the left/right of the model and de-overlapped vertically.
    /// Never intercepts touches.
    /// </summary>
    public class LabelOverlay : VisualElement
    {
        class Entry
        {
            public OrganData Organ;
            public Label Label;
            public Vector2 Anchor;
            public Vector2 Pos;
            public bool Left;
            public bool Visible;
        }

        const float SideOffset = 64f;
        const float MinSpacing = 30f;

        readonly List<Entry> m_Entries = new List<Entry>();
        readonly List<Entry> m_Sorted = new List<Entry>();
        Color m_LineColor = new Color(1f, 1f, 1f, 0.85f);

        public bool IsShown { get; private set; }

        public LabelOverlay()
        {
            name = "label-overlay";
            AddToClassList("label-overlay");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += DrawLeaders;
        }

        public void SetShown(bool shown)
        {
            IsShown = shown;
            style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Repositions labels. <paramref name="textFor"/> returns null to hide an organ's label.</summary>
        public void Refresh(Camera cam, AnatomyModel model, Func<OrganData, string> textFor)
        {
            if (!IsShown || cam == null || model == null || panel == null) return;

            var organs = model.Organs;
            while (m_Entries.Count < organs.Count)
            {
                var l = new Label { pickingMode = PickingMode.Ignore };
                l.AddToClassList("organ-label");
                Add(l);
                m_Entries.Add(new Entry { Label = l });
            }

            Vector2 center = Vector2.zero;
            var size = layout.size;
            if (size.x <= 0f || size.y <= 0f) return;
            Vector2 ToPanel(Vector3 world)
            {
                var vp = cam.WorldToViewportPoint(world);
                return new Vector2(vp.x * size.x, (1f - vp.y) * size.y);
            }
            if (model.TryGetVisibleBounds(out var mb)) center = ToPanel(mb.center);

            for (int i = 0; i < m_Entries.Count; i++)
            {
                var e = m_Entries[i];
                e.Organ = i < organs.Count ? organs[i] : null;
                string text = e.Organ != null && model.IsOrganVisible(e.Organ) ? textFor?.Invoke(e.Organ) : null;
                Vector3 world = e.Organ != null ? model.GetLabelAnchor(e.Organ) : Vector3.zero;
                bool inFront = e.Organ != null && cam.WorldToViewportPoint(world).z > 0f;
                e.Visible = !string.IsNullOrEmpty(text) && inFront;
                e.Label.style.display = e.Visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!e.Visible) continue;
                e.Label.text = text;
                e.Anchor = ToPanel(world);
                e.Left = e.Anchor.x < center.x;
                e.Pos = new Vector2(e.Anchor.x + (e.Left ? -SideOffset : SideOffset), e.Anchor.y);
            }

            Spread(true);
            Spread(false);

            float w = layout.width;
            foreach (var e in m_Entries)
            {
                if (!e.Visible) continue;
                float lw = e.Label.resolvedStyle.width;
                if (float.IsNaN(lw) || lw <= 0f) lw = 90f;
                float lh = e.Label.resolvedStyle.height;
                if (float.IsNaN(lh) || lh <= 0f) lh = 26f;
                float x = e.Left ? e.Pos.x - lw : e.Pos.x;
                x = Mathf.Clamp(x, 4f, Mathf.Max(4f, w - lw - 4f));
                e.Label.style.left = x;
                e.Label.style.top = e.Pos.y - lh * 0.5f;
            }
            MarkDirtyRepaint();
        }

        void Spread(bool left)
        {
            m_Sorted.Clear();
            foreach (var e in m_Entries) if (e.Visible && e.Left == left) m_Sorted.Add(e);
            m_Sorted.Sort((a, b) => a.Pos.y.CompareTo(b.Pos.y));
            for (int i = 1; i < m_Sorted.Count; i++)
            {
                var prev = m_Sorted[i - 1];
                var cur = m_Sorted[i];
                if (cur.Pos.y - prev.Pos.y < MinSpacing) cur.Pos.y = prev.Pos.y + MinSpacing;
            }
        }

        void DrawLeaders(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            p.lineWidth = 1.5f;
            p.strokeColor = m_LineColor;
            p.fillColor = m_LineColor;
            foreach (var e in m_Entries)
            {
                if (!e.Visible) continue;
                p.BeginPath();
                p.MoveTo(e.Anchor);
                p.LineTo(e.Pos);
                p.Stroke();
                p.BeginPath();
                p.Arc(e.Anchor, 3.5f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
