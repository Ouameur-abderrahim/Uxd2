using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.WebcamXR.HandTracking
{
    /// <summary>
    /// Visual feedback for hand tracking, drawn with UI Toolkit over the webcam image: hand
    /// skeletons, the interaction cursor coloured by gesture (open / pinch / grab) and a two-hand link.
    /// </summary>
    public class GestureDebugOverlay : VisualElement
    {
        GestureRecognitionManager m_Manager;
        public bool ShowSkeleton { get; set; } = true;

        static readonly Color Open = new Color(0.3f, 0.9f, 1f), Pinch = new Color(1f, 0.85f, 0.2f), Fist = new Color(1f, 0.45f, 0.35f);

        public GestureDebugOverlay()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            generateVisualContent += Draw;
        }

        public void Bind(GestureRecognitionManager manager) => m_Manager = manager;

        public void Refresh() => MarkDirtyRepaint();

        Vector2 ToPanel(Vector2 viewport) => new Vector2(viewport.x * contentRect.width, (1f - viewport.y) * contentRect.height);

        static Color ColorOf(HandGesture g) => g == HandGesture.Pinch ? Pinch : g == HandGesture.Fist ? Fist : Open;

        void Draw(MeshGenerationContext ctx)
        {
            if (m_Manager == null || m_Manager.Provider == null || !m_Manager.Provider.IsRunning) return;
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            foreach (var h in m_Manager.Hands)
            {
                var c = ColorOf(m_Manager.GestureOf(h.TrackId));
                if (ShowSkeleton)
                {
                    p.strokeColor = new Color(c.r, c.g, c.b, 0.75f);
                    p.lineWidth = 3f;
                    var b = HandJoint.Bones;
                    for (int i = 0; i + 1 < b.Length; i += 2)
                    {
                        p.BeginPath();
                        p.MoveTo(ToPanel(h.Viewport[b[i]]));
                        p.LineTo(ToPanel(h.Viewport[b[i + 1]]));
                        p.Stroke();
                    }
                    p.fillColor = Color.white;
                    foreach (var v in h.Viewport)
                    {
                        p.BeginPath();
                        p.Arc(ToPanel(v), 3.5f, Angle.Degrees(0f), Angle.Degrees(360f));
                        p.Fill();
                    }
                }
            }
            if (m_Manager.TwoHandActive && m_Manager.Hands.Count >= 2)
            {
                p.strokeColor = Fist; p.lineWidth = 4f;
                p.BeginPath();
                p.MoveTo(ToPanel(m_Manager.Hands[0].PalmCenter));
                p.LineTo(ToPanel(m_Manager.Hands[1].PalmCenter));
                p.Stroke();
            }
            if (m_Manager.HasCursor)
            {
                var c = ColorOf(m_Manager.PrimaryGesture);
                var pos = ToPanel(m_Manager.Cursor);
                p.strokeColor = c; p.lineWidth = 4f;
                p.BeginPath(); p.Arc(pos, m_Manager.PrimaryGesture == HandGesture.Pinch ? 10f : 18f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();
                p.fillColor = c;
                p.BeginPath(); p.Arc(pos, 4f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
            }
        }
    }
}
