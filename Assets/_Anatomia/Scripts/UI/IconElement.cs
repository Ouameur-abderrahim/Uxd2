using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.UI
{
    /// <summary>
    /// Resolution-independent vector icons drawn with Painter2D (no textures, no font glyph
    /// dependencies). Colour follows the USS 'color' property. Icons are designed on a 24×24 grid.
    /// Usage in UXML: &lt;Anatomia.UI.IconElement icon="play" class="icon" /&gt;
    /// </summary>
    [UxmlElement]
    public partial class IconElement : VisualElement
    {
        string m_Icon = "info";

        [UxmlAttribute]
        public string icon
        {
            get => m_Icon;
            set { m_Icon = value; MarkDirtyRepaint(); }
        }

        [UxmlAttribute]
        public float strokeWidth { get; set; } = 2f;

        public IconElement()
        {
            AddToClassList("icon");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public IconElement(string iconName) : this() { icon = iconName; }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            float size = Mathf.Min(r.width, r.height);
            float s = size / 24f;
            var o = new Vector2(r.x + (r.width - size) * 0.5f, r.y + (r.height - size) * 0.5f);
            var p = ctx.painter2D;
            var c = resolvedStyle.color;
            p.strokeColor = c;
            p.fillColor = c;
            p.lineWidth = strokeWidth * s;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            new Pen(p, o, s).Draw(m_Icon);
        }

        /// <summary>Small drawing helper working in 24×24 icon space.</summary>
        readonly struct Pen
        {
            readonly Painter2D p; readonly Vector2 o; readonly float s;
            public Pen(Painter2D painter, Vector2 origin, float scale) { p = painter; o = origin; s = scale; }

            Vector2 P(float x, float y) => o + new Vector2(x, y) * s;

            void Line(params float[] xy)
            {
                p.BeginPath();
                p.MoveTo(P(xy[0], xy[1]));
                for (int i = 2; i + 1 < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1]));
                p.Stroke();
            }

            void Poly(bool fill, params float[] xy)
            {
                p.BeginPath();
                p.MoveTo(P(xy[0], xy[1]));
                for (int i = 2; i + 1 < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1]));
                p.ClosePath();
                if (fill) p.Fill(); else p.Stroke();
            }

            void Circle(float x, float y, float rad, bool fill = false)
            {
                p.BeginPath();
                p.Arc(P(x, y), rad * s, Angle.Degrees(0f), Angle.Degrees(360f));
                p.ClosePath();
                if (fill) p.Fill(); else p.Stroke();
            }

            void Arc(float x, float y, float rad, float a0, float a1)
            {
                p.BeginPath();
                p.Arc(P(x, y), rad * s, Angle.Degrees(a0), Angle.Degrees(a1));
                p.Stroke();
            }

            void Curve(float x0, float y0, float c1x, float c1y, float c2x, float c2y, float x1, float y1)
            {
                p.BeginPath();
                p.MoveTo(P(x0, y0));
                p.BezierCurveTo(P(c1x, c1y), P(c2x, c2y), P(x1, y1));
                p.Stroke();
            }

            void Star(bool fill)
            {
                var pts = new float[20];
                for (int i = 0; i < 10; i++)
                {
                    float a = (-90f + i * 36f) * Mathf.Deg2Rad;
                    float rad = i % 2 == 0 ? 9.5f : 4.2f;
                    pts[i * 2] = 12f + Mathf.Cos(a) * rad;
                    pts[i * 2 + 1] = 12.6f + Mathf.Sin(a) * rad;
                }
                Poly(fill, pts);
            }

            void Lung(bool left)
            {
                float m = left ? 1f : -1f; // mirror around x = 12
                float X(float x) => 12f + (x - 12f) * m;
                p.BeginPath();
                p.MoveTo(P(X(10.5f), 8f));
                p.BezierCurveTo(P(X(7f), 6.5f), P(X(3.5f), 11f), P(X(3.5f), 16.5f));
                p.BezierCurveTo(P(X(3.5f), 20f), P(X(6f), 21f), P(X(9f), 19.5f));
                p.BezierCurveTo(P(X(10.5f), 18.8f), P(X(10.5f), 17f), P(X(10.5f), 15f));
                p.ClosePath();
                p.Stroke();
            }

            public void Draw(string name)
            {
                switch (name)
                {
                    case "back": Line(15, 5, 8, 12, 15, 19); break;
                    case "forward": Line(9, 5, 16, 12, 9, 19); break;
                    case "close": Line(6, 6, 18, 18); Line(18, 6, 6, 18); break;
                    case "check": Line(5, 12.5f, 10, 17.5f, 19, 7); break;
                    case "cross": Line(6.5f, 6.5f, 17.5f, 17.5f); Line(17.5f, 6.5f, 6.5f, 17.5f); break;
                    case "play": Poly(true, 8, 5, 19, 12, 8, 19); break;
                    case "pause": Poly(true, 7, 5, 10.5f, 5, 10.5f, 19, 7, 19); Poly(true, 13.5f, 5, 17, 5, 17, 19, 13.5f, 19); break;
                    case "reset": Arc(12, 12, 7, -60, 250); Poly(true, 15.2f, 2.8f, 19.8f, 6.4f, 14.2f, 8.4f); break;
                    case "layers":
                        Poly(false, 12, 4, 21, 8.5f, 12, 13, 3, 8.5f);
                        Line(3, 12.5f, 12, 17, 21, 12.5f);
                        Line(3, 16.5f, 12, 21, 21, 16.5f);
                        break;
                    case "label":
                        Poly(false, 4, 5, 13, 5, 20, 12, 13, 19, 4, 19);
                        Circle(8.5f, 12, 1.4f, true);
                        break;
                    case "tour": Line(6, 21, 6, 4); Poly(true, 6, 4, 18, 7.5f, 6, 11); break;
                    case "quiz":
                        Circle(12, 12, 9.5f);
                        Curve(9, 9.5f, 9, 5.5f, 15.5f, 5.5f, 15, 9.5f);
                        Curve(15, 9.5f, 14.7f, 11.5f, 12, 11.5f, 12, 14);
                        Circle(12, 17.3f, 1.1f, true);
                        break;
                    case "lungs":
                        Line(12, 3, 12, 11);
                        Line(12, 11, 10.5f, 13);
                        Line(12, 11, 13.5f, 13);
                        Lung(true); Lung(false);
                        break;
                    case "eye":
                        Curve(2.5f, 12, 6, 5.5f, 18, 5.5f, 21.5f, 12);
                        Curve(2.5f, 12, 6, 18.5f, 18, 18.5f, 21.5f, 12);
                        Circle(12, 12, 3);
                        break;
                    case "eye-off":
                        Curve(2.5f, 12, 6, 5.5f, 18, 5.5f, 21.5f, 12);
                        Curve(2.5f, 12, 6, 18.5f, 18, 18.5f, 21.5f, 12);
                        Line(4, 20, 20, 4);
                        break;
                    case "isolate":
                        Circle(12, 12, 8.5f); Circle(12, 12, 3.2f, true);
                        break;
                    case "ghost":
                        Circle(12, 12, 8.5f);
                        Line(7, 17, 17, 7); Line(5, 13, 13, 5); Line(11, 19, 19, 11);
                        break;
                    case "focus":
                        Line(4, 9, 4, 4, 9, 4); Line(15, 4, 20, 4, 20, 9);
                        Line(20, 15, 20, 20, 15, 20); Line(9, 20, 4, 20, 4, 15);
                        Circle(12, 12, 2.6f, true);
                        break;
                    case "star": Star(true); break;
                    case "star-empty": Star(false); break;
                    case "globe":
                        Circle(12, 12, 9);
                        Line(3, 12, 21, 12);
                        Curve(12, 3, 7, 7, 7, 17, 12, 21);
                        Curve(12, 3, 17, 7, 17, 17, 12, 21);
                        break;
                    case "info":
                        Circle(12, 12, 9.5f);
                        Line(12, 11, 12, 17);
                        Circle(12, 7.6f, 1.1f, true);
                        break;
                    case "ar":
                        Poly(false, 12, 3, 19, 7, 19, 15, 12, 19, 5, 15, 5, 7);
                        Line(5, 7, 12, 11, 19, 7); Line(12, 11, 12, 19);
                        Line(2, 21, 22, 21);
                        break;
                    case "cube":
                        Poly(false, 12, 3, 20, 7.5f, 20, 16.5f, 12, 21, 4, 16.5f, 4, 7.5f);
                        Line(4, 7.5f, 12, 12, 20, 7.5f); Line(12, 12, 12, 21);
                        break;
                    case "home": Line(3.5f, 11, 12, 4, 20.5f, 11); Line(6, 9.5f, 6, 20, 18, 20, 18, 9.5f); Line(10, 20, 10, 14, 14, 14, 14, 20); break;
                    case "trophy":
                        Line(7, 4, 17, 4, 17, 9);
                        Curve(17, 9, 17, 15, 7, 15, 7, 9); Line(7, 9, 7, 4);
                        Curve(7, 6, 3, 6, 3, 11, 7.5f, 11.5f); Curve(17, 6, 21, 6, 21, 11, 16.5f, 11.5f);
                        Line(12, 14.5f, 12, 18); Line(8, 20, 16, 20);
                        break;
                    case "bone":
                        Line(7.5f, 16.5f, 16.5f, 7.5f);
                        Circle(6, 15.2f, 2.2f); Circle(8.8f, 18, 2.2f);
                        Circle(15.2f, 6, 2.2f); Circle(18, 8.8f, 2.2f);
                        break;
                    case "heart":
                        p.BeginPath();
                        p.MoveTo(P(12, 20));
                        p.BezierCurveTo(P(3, 14), P(2, 8), P(7, 5.5f));
                        p.BezierCurveTo(P(9.5f, 4.3f), P(11.5f, 5.7f), P(12, 7.5f));
                        p.BezierCurveTo(P(12.5f, 5.7f), P(14.5f, 4.3f), P(17, 5.5f));
                        p.BezierCurveTo(P(22, 8), P(21, 14), P(12, 20));
                        p.ClosePath(); p.Stroke();
                        break;
                    case "brain":
                        Circle(8.5f, 9, 4.5f); Circle(15.5f, 9, 4.5f);
                        Circle(8, 15, 4); Circle(16, 15, 4);
                        Line(12, 5, 12, 19);
                        break;
                    case "stomach":
                        Line(9, 3, 9, 7);
                        Curve(9, 7, 4, 9, 6, 20, 13, 19);
                        Curve(13, 19, 19, 18, 21, 12, 17, 8);
                        Curve(17, 8, 14, 6, 12, 8, 11, 10);
                        Line(13, 19, 14.5f, 21.5f);
                        break;
                    case "muscle":
                        Curve(4, 17, 4, 11, 9, 6, 13, 5);
                        Curve(13, 5, 15, 5, 15.5f, 8, 13, 8.5f);
                        Curve(13, 8.5f, 12, 11, 15, 12, 18, 11);
                        Curve(18, 11, 21, 13, 20, 18, 16, 19);
                        Line(16, 19, 4, 19, 4, 17);
                        break;
                    case "phone":
                        Poly(false, 7, 3, 17, 3, 17, 21, 7, 21);
                        Line(10.5f, 18, 13.5f, 18);
                        break;
                    case "move":
                        Line(12, 3, 12, 21); Line(3, 12, 21, 12);
                        Line(9.5f, 5.5f, 12, 3, 14.5f, 5.5f); Line(9.5f, 18.5f, 12, 21, 14.5f, 18.5f);
                        Line(5.5f, 9.5f, 3, 12, 5.5f, 14.5f); Line(18.5f, 9.5f, 21, 12, 18.5f, 14.5f);
                        break;
                    case "lock":
                        Poly(false, 5.5f, 11, 18.5f, 11, 18.5f, 20.5f, 5.5f, 20.5f);
                        Arc(12, 11, 4.5f, 180, 360);
                        break;
                    case "chart":
                        Line(4, 4, 4, 20, 20, 20);
                        Line(8, 16, 8, 12); Line(12, 16, 12, 8); Line(16, 16, 16, 11);
                        break;
                    case "speed":
                        Arc(12, 14, 8.5f, 180, 360);
                        Line(12, 14, 16.5f, 8.5f);
                        Circle(12, 14, 1.4f, true);
                        break;
                    case "sparkle":
                        Poly(true, 12, 3, 13.8f, 10.2f, 21, 12, 13.8f, 13.8f, 12, 21, 10.2f, 13.8f, 3, 12, 10.2f, 10.2f);
                        break;
                    case "kidney":
                        Curve(12, 5, 6, 2, 3, 9, 5, 15); Curve(5, 15, 6.5f, 20, 12, 21, 13, 17);
                        Curve(13, 17, 13.5f, 14.5f, 10.5f, 13, 11.5f, 10); Curve(11.5f, 10, 12.5f, 8, 14, 7.5f, 12, 5);
                        Line(13, 12.5f, 19, 12.5f, 19, 21);
                        break;
                    case "gland":
                        Curve(12, 4, 7, 4, 6, 10, 9, 13); Curve(9, 13, 11, 15, 11, 19, 12, 20);
                        Curve(12, 4, 17, 4, 18, 10, 15, 13); Curve(15, 13, 13, 15, 13, 19, 12, 20);
                        Circle(12, 9, 1.4f, true);
                        break;
                    case "shield":
                        Line(12, 3, 19.5f, 6, 19.5f, 11); Curve(19.5f, 11, 19.5f, 16, 16, 19, 12, 21);
                        Line(12, 3, 4.5f, 6, 4.5f, 11); Curve(4.5f, 11, 4.5f, 16, 8, 19, 12, 21);
                        Line(8.5f, 12, 11, 14.5f, 15.5f, 9.5f);
                        break;
                    case "hand":
                        Line(8, 13, 8, 5.5f); Line(11, 11, 11, 3.5f); Line(14, 11, 14, 4.5f); Line(17, 12, 17, 7);
                        Curve(17, 12, 17, 18, 15, 21, 11.5f, 21); Curve(11.5f, 21, 8, 21, 6, 18, 4.5f, 13.5f);
                        Line(4.5f, 13.5f, 6, 12.5f, 8, 14);
                        break;
                    case "body":
                        Circle(12, 4.5f, 2.3f);
                        Line(12, 7.5f, 12, 14); Line(6, 9.5f, 12, 8.5f, 18, 9.5f); Line(8.5f, 21, 12, 14, 15.5f, 21);
                        break;
                    case "search": Circle(10.5f, 10.5f, 6); Line(15, 15, 20, 20); break;
                    case "camera":
                        Poly(false, 3, 7.5f, 15, 7.5f, 15, 17.5f, 3, 17.5f);
                        Poly(false, 15, 11, 21, 7.5f, 21, 17.5f, 15, 14);
                        break;
                    case "vr":
                        Poly(false, 3, 8, 21, 8, 21, 17, 15, 17, 13.5f, 14.5f, 10.5f, 14.5f, 9, 17, 3, 17);
                        Circle(8, 12.2f, 1.8f); Circle(16, 12.2f, 1.8f);
                        break;
                    case "desktop":
                        Poly(false, 3, 4.5f, 21, 4.5f, 21, 16, 3, 16);
                        Line(12, 16, 12, 20); Line(8, 20, 16, 20);
                        break;
                    case "explode":
                        Poly(false, 9.5f, 9.5f, 14.5f, 9.5f, 14.5f, 14.5f, 9.5f, 14.5f);
                        Line(3.5f, 3.5f, 7, 7); Line(3.5f, 3.5f, 6.5f, 3.5f); Line(3.5f, 3.5f, 3.5f, 6.5f);
                        Line(20.5f, 3.5f, 17, 7); Line(20.5f, 3.5f, 17.5f, 3.5f); Line(20.5f, 3.5f, 20.5f, 6.5f);
                        Line(3.5f, 20.5f, 7, 17); Line(3.5f, 20.5f, 6.5f, 20.5f); Line(3.5f, 20.5f, 3.5f, 17.5f);
                        Line(20.5f, 20.5f, 17, 17); Line(20.5f, 20.5f, 17.5f, 20.5f); Line(20.5f, 20.5f, 20.5f, 17.5f);
                        break;
                    case "dna":
                        Curve(7, 3, 7, 9, 17, 9, 17, 12); Curve(17, 12, 17, 15, 7, 15, 7, 21);
                        Curve(17, 3, 17, 9, 7, 9, 7, 12); Curve(7, 12, 7, 15, 17, 15, 17, 21);
                        Line(8.5f, 5.5f, 15.5f, 5.5f); Line(8.5f, 18.5f, 15.5f, 18.5f);
                        break;
                    case "ear":
                        Curve(8, 9, 8, 3, 18, 3, 18, 10); Curve(18, 10, 18, 14, 13, 14, 13, 18);
                        Curve(13, 18, 13, 21, 9, 21, 8.5f, 19); Curve(11, 9.5f, 11, 7, 15, 7, 15, 10);
                        break;
                    case "nerve":
                        Circle(12, 5, 2.5f); Line(12, 7.5f, 12, 21);
                        Line(12, 11, 7, 15, 5, 20); Line(12, 11, 17, 15, 19, 20); Line(12, 15, 9, 21); Line(12, 15, 15, 21);
                        break;
                    case "tree":
                        Line(5, 4, 5, 20); Line(5, 7, 10, 7); Line(5, 13, 10, 13); Line(5, 19, 10, 19);
                        Line(13, 7, 20, 7); Line(13, 13, 20, 13); Line(13, 19, 20, 19);
                        break;
                    case "views":
                        Poly(false, 12, 3, 20, 7.5f, 12, 12, 4, 7.5f);
                        Line(4, 7.5f, 4, 16.5f, 12, 21, 20, 16.5f, 20, 7.5f); Line(12, 12, 12, 21);
                        break;
                    case "pulse": Line(2.5f, 12, 7, 12, 9.5f, 6, 13, 18, 15.5f, 9, 17, 12, 21.5f, 12); break;
                    case "history": Circle(12, 12, 8.5f); Line(12, 7, 12, 12, 15.5f, 14); break;
                    case "keyboard":
                        Poly(false, 2.5f, 7, 21.5f, 7, 21.5f, 17, 2.5f, 17);
                        Line(6, 10.5f, 6.1f, 10.5f); Line(9.5f, 10.5f, 9.6f, 10.5f); Line(13, 10.5f, 13.1f, 10.5f); Line(16.5f, 10.5f, 16.6f, 10.5f);
                        Line(7.5f, 14, 16.5f, 14);
                        break;
                    default: Circle(12, 12, 8); break;
                }
            }
        }
    }
}
