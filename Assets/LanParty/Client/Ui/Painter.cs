using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanParty.Client
{
    public enum Align { Left, Center, Right }

    /// <summary>
    /// 2D-Zeichenfläche für Menüs, HUD und die 2D-Spiele. Die Ebene ist immer 1080 Einheiten hoch (Breite je nach
    /// Seitenverhältnis), Ursprung oben links. Alles landet in einem Netz, das ein <see cref="PaintCanvas"/> auf einem Unity-Canvas ausgibt.
    /// </summary>
    public sealed class Painter
    {
        public const float H = 1080f;
        public float W = 1920f;
        private float _px = 1f;
        private readonly List<Vector3> _v = new List<Vector3>(8192);
        private readonly List<Color32> _c = new List<Color32>(8192);

        private readonly List<Vector4> _a = new List<Vector4>(8192), _b = new List<Vector4>(8192), _clipUv = new List<Vector4>(8192),
            _at = new List<Vector4>(8192);

        private readonly List<int> _t = new List<int>(12288);

        private struct State
        {
            public float A, B, C, D, X, Y, Alpha;
            public Vector4 Clip;
        }

        private State _s;
        private readonly Stack<State> _stack = new Stack<State>();
        private static readonly Vector4 NoClip = new Vector4(-1e6f, -1e6f, 1e6f, 1e6f);

        public int VertexCount => _v.Count;

        public void Begin(int screenW, int screenH)
        {
            _v.Clear();
            _c.Clear();
            _a.Clear();
            _b.Clear();
            _clipUv.Clear();
            _at.Clear();
            _t.Clear();
            _stack.Clear();
            _px = Mathf.Max(1, screenH) / H;
            W = Mathf.Max(1, screenW) / _px;
            _s = new State { A = 1, D = 1, Alpha = 1, Clip = NoClip };
        }

        public void Fill(Mesh m)
        {
            m.Clear();
            m.indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(_v);
            m.SetColors(_c);
            m.SetUVs(0, _a);
            m.SetUVs(1, _b);
            m.SetUVs(2, _clipUv);
            m.SetUVs(3, _at);
            m.SetTriangles(_t, 0, false);
            m.bounds = new Bounds(Vector3.zero, new Vector3(1e5f, 1e5f, 1e5f));
        }

        // ---------------------------------------------------------------- Zustand

        public void Push() => _stack.Push(_s);
        public void Pop() => _s = _stack.Pop();
        public void Alpha(float a) => _s.Alpha *= Mathf.Clamp01(a);
        public float CurrentAlpha => _s.Alpha;

        public void Move(float x, float y)
        {
            _s.X += _s.A * x + _s.C * y;
            _s.Y += _s.B * x + _s.D * y;
        }

        public void Scale(float sx, float sy)
        {
            _s.A *= sx;
            _s.B *= sx;
            _s.C *= sy;
            _s.D *= sy;
        }

        public void Scale(float s) => Scale(s, s);

        /// <summary>Drehen in Grad, im Uhrzeigersinn.</summary>
        public void Turn(float deg)
        {
            float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            float a = _s.A, b = _s.B, cc = _s.C, d = _s.D;
            _s.A = a * c + cc * s;
            _s.B = b * c + d * s;
            _s.C = -a * s + cc * c;
            _s.D = -b * s + d * c;
        }

        /// <summary>Um einen Punkt skalieren (und drehen).</summary>
        public void ScaleAt(float x, float y, float s, float deg = 0)
        {
            Move(x, y);
            if (deg != 0) Turn(deg);
            Scale(s);
            Move(-x, -y);
        }

        public void Clip(float x, float y, float w, float h)
        {
            var p = Map(x, y);
            var q = Map(x + w, y + h);
            var c = _s.Clip;
            _s.Clip = new Vector4(Mathf.Max(c.x, Mathf.Min(p.x, q.x)), Mathf.Max(c.y, Mathf.Min(p.y, q.y)), Mathf.Min(c.z, Mathf.Max(p.x, q.x)),
                Mathf.Min(c.w, Mathf.Max(p.y, q.y)));
        }

        /// <summary>Lokale Koordinate → Bildschirmebene.</summary>
        public Vector2 Map(float x, float y) => new Vector2(_s.A * x + _s.C * y + _s.X, _s.B * x + _s.D * y + _s.Y);
        private float UnitScale => Mathf.Sqrt(Mathf.Abs(_s.A * _s.D - _s.B * _s.C));

        // ---------------------------------------------------------------- Eckpunkte

        private void Vert(float x, float y, in Color c, in Vector4 a, in Vector4 b)
        {
            float px = _s.A * x + _s.C * y + _s.X, py = _s.B * x + _s.D * y + _s.Y;
            _v.Add(new Vector3(px * _px, (H - py) * _px, 0));
            _c.Add(new Color(c.r, c.g, c.b, c.a * _s.Alpha));
            _a.Add(a);
            _b.Add(b);
            _clipUv.Add(_s.Clip);
            _at.Add(new Vector4(px, py, 0, 0));
        }

        private void QuadIdx()
        {
            int i = _v.Count - 4;
            _t.Add(i);
            _t.Add(i + 1);
            _t.Add(i + 2);
            _t.Add(i);
            _t.Add(i + 2);
            _t.Add(i + 3);
        }

        private void Shape(float cx, float cy, float ex, float ey, float hx, float hy, in Color top, in Color bottom, in Vector4 b)
        {
            Vert(cx - ex, cy - ey, top, new Vector4(-ex, -ey, hx, hy), b);
            Vert(cx + ex, cy - ey, top, new Vector4(ex, -ey, hx, hy), b);
            Vert(cx + ex, cy + ey, bottom, new Vector4(ex, ey, hx, hy), b);
            Vert(cx - ex, cy + ey, bottom, new Vector4(-ex, ey, hx, hy), b);
            QuadIdx();
        }

        // ---------------------------------------------------------------- Formen

        public void Rect(float x, float y, float w, float h, Color c, float radius = 0) => RectV(x, y, w, h, c, c, radius);

        /// <summary>Rechteck mit senkrechtem Farbverlauf.</summary>
        public void RectV(float x, float y, float w, float h, Color top, Color bottom, float radius = 0)
        {
            if (w <= 0 || h <= 0) return;
            float p = 1f / (_px * Mathf.Max(0.001f, UnitScale));
            Shape(x + w / 2, y + h / 2, w / 2 + p, h / 2 + p, w / 2, h / 2, top, bottom, new Vector4(radius, 0, 0, 0));
        }

        public void Frame(float x, float y, float w, float h, Color c, float thick, float radius = 0)
        {
            float p = 1f / _px;
            Shape(x + w / 2, y + h / 2, w / 2 + p, h / 2 + p, w / 2, h / 2, c, c, new Vector4(radius, thick, 0, 0));
        }

        /// <summary>Weicher Schatten oder Lichtschein.</summary>
        public void Shadow(float x, float y, float w, float h, Color c, float radius, float blur) =>
            Shape(x + w / 2, y + h / 2, w / 2 + blur, h / 2 + blur, w / 2, h / 2, c, c, new Vector4(radius + blur * 0.5f, 0, blur, 0));

        public void Circle(float x, float y, float r, Color c) => Rect(x - r, y - r, r * 2, r * 2, c, r);

        public void Ellipse(float x, float y, float rx, float ry, Color c)
        {
            Push();
            Move(x, y);
            Scale(rx, ry);
            float p = 1f / (_px * Mathf.Max(0.01f, Mathf.Min(rx, ry)));
            Shape(0, 0, 1 + p, 1 + p, 1, 1, c, c, new Vector4(1, 0, 0, 0));
            Pop();
        }

        public void Ring(float x, float y, float r, float thick, Color c) => Frame(x - r, y - r, r * 2, r * 2, c, thick, r);

        /// <summary>Kreisbogen ab 'from' (Grad, 0 = oben, im Uhrzeigersinn) über 'sweep' Grad.</summary>
        public void Arc(float x, float y, float r, float thick, float from, float sweep, Color c)
        {
            if (sweep <= 0.1f) return;
            sweep = Mathf.Min(sweep, 360);
            float mid = (from + sweep / 2 - 90) * Mathf.Deg2Rad, half = sweep >= 359.5f ? 3.2f : sweep / 2 * Mathf.Deg2Rad, e = r + thick;
            Shape(x, y, e, e, r, thick, c, c, new Vector4(mid, half, 0, 2));
        }

        public void Line(float x0, float y0, float x1, float y1, float thick, Color c)
        {
            float dx = x1 - x0, dy = y1 - y0, l = Mathf.Sqrt(dx * dx + dy * dy);
            Push();
            Move((x0 + x1) / 2, (y0 + y1) / 2);
            Turn(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
            Rect(-l / 2 - thick / 2, -thick / 2, l + thick, thick, c, thick / 2);
            Pop();
        }

        public void Line(Vector2 a, Vector2 b, float thick, Color c) => Line(a.x, a.y, b.x, b.y, thick, c);

        private static readonly Vector4 Plain = new Vector4(0, 0, 0, 4);

        /// <summary>Ausgefülltes, konvexes Vieleck mit weicher Kante.</summary>
        public void Poly(IList<Vector2> p, Color c)
        {
            int n = p.Count;
            if (n < 3) return;
            float w = 0.9f / (_px * Mathf.Max(0.001f, UnitScale));
            float area = 0;
            for (int i = 0; i < n; i++)
            {
                var u = p[i];
                var v = p[(i + 1) % n];
                area += u.x * v.y - v.x * u.y;
            }
            float sg = area > 0 ? 1 : -1;
            int s = _v.Count;
            var clear = new Color(c.r, c.g, c.b, 0);

            for (int i = 0; i < n; i++)
            {
                Vector2 a = p[(i + n - 1) % n], b = p[i], d = p[(i + 1) % n];
                var e1 = (b - a).normalized;
                var e2 = (d - b).normalized;
                var m = new Vector2(e1.y + e2.y, -(e1.x + e2.x)) * sg;
                float l = m.magnitude;
                m = l > 0.05f ? m / l : new Vector2(e1.y, -e1.x) * sg;
                float k = Mathf.Min(3f, 1f / Mathf.Max(0.3f, Vector2.Dot(m, new Vector2(e1.y, -e1.x) * sg)));
                Vert(b.x - m.x * w * 0.5f * k, b.y - m.y * w * 0.5f * k, c, Vector4.zero, Plain);
                Vert(b.x + m.x * w * 0.5f * k, b.y + m.y * w * 0.5f * k, clear, Vector4.zero, Plain);
            }
            for (int i = 1; i < n - 1; i++)
            {
                _t.Add(s);
                _t.Add(s + i * 2);
                _t.Add(s + i * 2 + 2);
            }
            for (int i = 0; i < n; i++)
            {
                int a = s + i * 2, b = s + (i + 1) % n * 2;
                _t.Add(a);
                _t.Add(a + 1);
                _t.Add(b + 1);
                _t.Add(a);
                _t.Add(b + 1);
                _t.Add(b);
            }
        }

        private readonly List<Vector2> _tmp = new List<Vector2>();

        public void Tri(float x0, float y0, float x1, float y1, float x2, float y2, Color c)
        {
            _tmp.Clear();
            _tmp.Add(new Vector2(x0, y0));
            _tmp.Add(new Vector2(x1, y1));
            _tmp.Add(new Vector2(x2, y2));
            Poly(_tmp, c);
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            _tmp.Clear();
            _tmp.Add(a);
            _tmp.Add(b);
            _tmp.Add(c);
            _tmp.Add(d);
            Poly(_tmp, col);
        }

        /// <summary>Stern (nicht konvex, daher als Fächer um die Mitte).</summary>
        public void Star(float x, float y, float r, Color c, float deg = 0, int points = 5, float inner = 0.5f)
        {
            for (int i = 0; i < points; i++)
            {
                float a = (deg - 90 + i * 360f / points) * Mathf.Deg2Rad, h = Mathf.PI / points;
                Tri(x, y, x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r, x + Mathf.Cos(a + h) * r * inner, y + Mathf.Sin(a + h) * r * inner, c);
                Tri(x, y, x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r, x + Mathf.Cos(a - h) * r * inner, y + Mathf.Sin(a - h) * r * inner, c);
            }
        }

        /// <summary>Bild aus dem Avatar-Atlas (uv: x0, y0, x1, y1).</summary>
        public void Sprite(Vector4 uv, float x, float y, float w, float h, Color tint, float tintAmount = 0, float brighten = 0, bool flip = false)
        {
            var b = new Vector4(tintAmount, brighten, 0, 3);
            float u0 = flip ? uv.z : uv.x, u1 = flip ? uv.x : uv.z;
            Vert(x, y, tint, new Vector4(u0, uv.w, 0, 0), b);
            Vert(x + w, y, tint, new Vector4(u1, uv.w, 0, 0), b);
            Vert(x + w, y + h, tint, new Vector4(u1, uv.y, 0, 0), b);
            Vert(x, y + h, tint, new Vector4(u0, uv.y, 0, 0), b);
            QuadIdx();
        }

        // ---------------------------------------------------------------- Text

        /// <summary>Text; y ist die optische Mitte der Großbuchstaben. outline in Einheiten der Ebene.</summary>
        public void Text(string s, float x, float y, float size, Color c, Align align = Align.Left, Typeface face = null, float outline = 0,
            Color? outlineColor = null, float spacing = 0, float maxWidth = 0)
        {
            if (string.IsNullOrEmpty(s) || c.a <= 0) return;
            face = face ?? Typeface.Body;
            if (maxWidth > 0)
            {
                float w = face.Width(s, size, spacing);
                if (w > maxWidth)
                {
                    if (w > maxWidth * 1.35f) s = face.Fit(s, size * 0.74f, maxWidth);
                    size *= Mathf.Max(0.74f, maxWidth / w);
                }
            }

            if (align != Align.Left)
            {
                float w = face.Width(s, size, spacing);
                x -= align == Align.Center ? w / 2 : w;
            }
            float baseY = y + face.Cap * size * 0.5f;
            if (outline > 0)
            {
                float o = Mathf.Min(outline / size / Typeface.Spread * 0.5f, 0.47f);
                var oc = outlineColor ?? Conv.Hex(0x1B1036);
                Glyphs(s, x, baseY, size, oc, face, new Vector4(0.5f - o, 0, 0, 1), spacing);
            }
            Glyphs(s, x, baseY, size, c, face, new Vector4(0.5f, 0, 0, 1), spacing);
        }

        private void Glyphs(string s, float x, float y, float size, Color c, Typeface face, Vector4 mode, float spacing)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (i > 0) x += face.Kern(s[i - 1], ch) * size;
                var g = face.Get(ch);
                if (g.Ink)
                {
                    float gx = x + g.X * size, gy = y - g.Y * size, gw = g.W * size, gh = g.H * size;
                    Vert(gx, gy, c, new Vector4(g.Uv.x, g.Uv.w, 0, 0), mode);
                    Vert(gx + gw, gy, c, new Vector4(g.Uv.z, g.Uv.w, 0, 0), mode);
                    Vert(gx + gw, gy + gh, c, new Vector4(g.Uv.z, g.Uv.y, 0, 0), mode);
                    Vert(gx, gy + gh, c, new Vector4(g.Uv.x, g.Uv.y, 0, 0), mode);
                    QuadIdx();
                }

                x += (g.Adv + spacing) * size;
            }
        }

        /// <summary>Überschrift in der Comicschrift mit Kontur und Schlagschatten.</summary>
        public void Title(string s, float x, float y, float size, Color c, Align align = Align.Center, float outline = -1, Color? outlineColor = null,
            float maxWidth = 0)
        {
            if (maxWidth > 0)
            {
                float w = Typeface.Title.Width(s, size);
                if (w > maxWidth) size *= maxWidth / w;
            }
            float o = outline < 0 ? size * 0.085f : outline;
            var oc = outlineColor ?? Conv.Hex(0x1B1036);
            Text(s, x, y + size * 0.07f, size, oc, align, Typeface.Title, o, oc);
            Text(s, x, y, size, c, align, Typeface.Title, o, oc);
        }

        /// <summary>Mehrzeiliger Text; y = Mitte der ersten Zeile. Rückgabe: belegte Höhe.</summary>
        public float Paragraph(string s, float x, float y, float width, float size, Color c, Align align = Align.Left, float lineHeight = 1.32f,
            Typeface face = null)
        {
            var lines = (face ?? Typeface.Body).Wrap(s, size, width);
            foreach (var l in lines)
            {
                Text(l, align == Align.Left ? x : align == Align.Center ? x + width / 2 : x + width, y, size, c, align, face);
                y += size * lineHeight;
            }
            return lines.Count * size * lineHeight;
        }

        // ---------------------------------------------------------------- Vorgefertigte Bausteine

        /// <summary>Karte mit Schatten, Fläche und heller Oberkante – Grundelement aller Menüs.</summary>
        public void Card(float x, float y, float w, float h, Color fill, float radius = 26, Color? edge = null, float edgeThick = 4)
        {
            Shadow(x + 4, y + 12, w - 8, h, Conv.Hex(0x0A0418, 0.55f), radius, 22);
            RectV(x, y, w, h, Conv.Mix(fill, Color.white, 0.07f).A(fill.a), Conv.Mix(fill, Color.black, 0.10f).A(fill.a), radius);
            if (edge.HasValue) Frame(x, y, w, h, edge.Value, edgeThick, radius);
            else Frame(x, y, w, h, new Color(1, 1, 1, 0.10f), 2.5f, radius);
        }

        public void Bar(float x, float y, float w, float h, float value, Color fill, Color back)
        {
            Rect(x, y, w, h, back, h / 2);
            value = Mathf.Clamp01(value);
            if (value > 0.001f)
            {
                float fw = Mathf.Max(h, w * value);
                RectV(x, y, fw, h, Conv.Mix(fill, Color.white, 0.25f), fill, h / 2);
            }
        }

        /// <summary>Taste in Tastaturoptik; Rückgabe: Breite.</summary>
        public float KeyCap(string label, float x, float y, float size, bool draw = true)
        {
            float w = Mathf.Max(size * 1.5f, Typeface.Body.Width(label, size) + size * 0.9f), h = size * 1.5f;
            if (!draw) return w;
            Rect(x, y - h / 2 + size * 0.14f, w, h, Conv.Hex(0x9A93BE), size * 0.32f);
            RectV(x, y - h / 2 - size * 0.04f, w, h, Color.white, Conv.Hex(0xDAD6F0), size * 0.32f);
            Text(label, x + w / 2, y - size * 0.02f, size, Conv.Hex(0x2B2145), Align.Center);
            return w;
        }
    }

    /// <summary>Gibt das Netz des Painters auf einem Unity-Canvas aus.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PaintCanvas : MonoBehaviour
    {
        private CanvasRenderer _r;
        private Mesh _mesh;
        private Material _mat;
        public readonly Painter Painter = new Painter();

        public static PaintCanvas Create(Transform parent)
        {
            var go = new GameObject("Oberfläche");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 100;
            c.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2
                | AdditionalCanvasShaderChannels.TexCoord3;

            var pg = new GameObject("Zeichenfläche", typeof(RectTransform), typeof(CanvasRenderer));
            pg.transform.SetParent(go.transform, false);
            var rt = (RectTransform)pg.transform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            return pg.AddComponent<PaintCanvas>();
        }

        private void Awake()
        {
            _r = GetComponent<CanvasRenderer>();
            _r.cullTransparentMesh = false;
            _mesh = new Mesh { name = "Oberfläche" };
            _mesh.MarkDynamic();
            _mat = new Material(Gfx.Find("Paint"));
            _mat.SetTexture("_MainTex", Typeface.Atlas);
        }

        public void SetSprites(Texture t) => _mat.SetTexture("_Sprites", t);

        public void Present()
        {
            Painter.Fill(_mesh);
            _r.SetMesh(_mesh);
            _r.materialCount = 1;
            _r.SetMaterial(_mat, 0);
            _r.SetTexture(Typeface.Atlas);
            _r.SetColor(Color.white);
        }
    }
}
