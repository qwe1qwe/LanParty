using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanParty.Client
{
    /// <summary>
    /// Baut Netze aus einfachen Körpern. Farben stecken in den Eckpunkten; Alpha steuert, wie stark die Spielerfarbe
    /// einwirkt (1 = voll einfärbbar, 0 = feste Farbe). Alle Modelle des Spiels entstehen hier – es gibt keine Importdateien.
    /// </summary>
    public sealed class MeshKit
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<Color32> C = new List<Color32>();
        public readonly List<Vector4> UV = new List<Vector4>();
        public readonly List<int> T = new List<int>();
        private readonly Stack<Matrix4x4> _stack = new Stack<Matrix4x4>();
        public Matrix4x4 M = Matrix4x4.identity;
        public Color Col = Color.white;

        /// <summary>Selbstleuchten der folgenden Körper (0 = aus).</summary>
        public float Glow;

        // ---- Zustand ----
        public MeshKit Paint(int rgb, float tint = 0, float glow = 0)
        {
            Col = Conv.Hex(rgb, tint);
            Glow = glow;
            return this;
        }

        public MeshKit Paint(Color c, float tint = 0, float glow = 0)
        {
            Col = new Color(c.r, c.g, c.b, tint);
            Glow = glow;
            return this;
        }

        /// <summary>Folgende Körper übernehmen die Spielerfarbe, abgedunkelt um f.</summary>
        public MeshKit Tinted(float f = 1f)
        {
            Col = new Color(f, f, f, 1);
            Glow = 0;
            return this;
        }

        public MeshKit Push()
        {
            _stack.Push(M);
            return this;
        }

        public MeshKit Pop()
        {
            M = _stack.Pop();
            return this;
        }

        public MeshKit Move(float x, float y, float z)
        {
            M = M * Matrix4x4.Translate(new Vector3(x, y, z));
            return this;
        }

        public MeshKit Rot(float x, float y, float z)
        {
            M = M * Matrix4x4.Rotate(Quaternion.Euler(x, y, z));
            return this;
        }

        public MeshKit Scale(float x, float y, float z)
        {
            M = M * Matrix4x4.Scale(new Vector3(x, y, z));
            return this;
        }

        public MeshKit Scale(float s) => Scale(s, s, s);

        public MeshKit At(float x, float y, float z, float yaw = 0)
        {
            M = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, yaw, 0), Vector3.one);
            return this;
        }

        public MeshKit Home()
        {
            M = Matrix4x4.identity;
            return this;
        }

        // ---- Grundelemente ----
        public int Vert(Vector3 p, Vector3 n)
        {
            V.Add(M.MultiplyPoint3x4(p));
            var q = M.inverse.transpose.MultiplyVector(n);
            N.Add(q.normalized);
            C.Add(Col);
            UV.Add(new Vector4(0, 0, Glow, 0));
            return V.Count - 1;
        }

        // Für viele Punkte mit gleicher Matrix wird die Normalenmatrix nur einmal berechnet.
        private Matrix4x4 _nm;
        private bool _flip;

        private void Begin()
        {
            _nm = M.inverse.transpose;
            _flip = M.determinant < 0;
        }

        private int Fast(Vector3 p, Vector3 n)
        {
            V.Add(M.MultiplyPoint3x4(p));
            N.Add(_nm.MultiplyVector(n).normalized);
            C.Add(Col);
            UV.Add(new Vector4(0, 0, Glow, 0));
            return V.Count - 1;
        }

        private void Tri(int a, int b, int c)
        {
            T.Add(a);
            if (_flip)
            {
                T.Add(c);
                T.Add(b);
            }
            else
            {
                T.Add(b);
                T.Add(c);
            }
        }

        /// <summary>Ebenes Viereck, Eckpunkte im Uhrzeigersinn (von vorn gesehen).</summary>
        public MeshKit Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Quad(a, b, c, d, Vector3.Cross(b - a, c - a).normalized);

        /// <summary>Wie oben, aber mit vorgegebener Normale – nötig, wenn das Viereck auch einmal gefaltet sein kann (Kurveninnenseiten).</summary>
        public MeshKit Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            Begin();
            int i = Fast(a, n);
            Fast(b, n);
            Fast(c, n);
            Fast(d, n);
            Tri(i, i + 1, i + 2);
            Tri(i, i + 2, i + 3);
            return this;
        }

        /// <summary>Boden-Rechteck mit Blick nach oben.</summary>
        public MeshKit Floor(float cx, float cz, float hx, float hz, float y = 0) =>
            Quad(new Vector3(cx - hx, y, cz - hz), new Vector3(cx - hx, y, cz + hz), new Vector3(cx + hx, y, cz + hz),
                new Vector3(cx + hx, y, cz - hz));

        /// <summary>Quader mit abgerundeten Kanten, Mitte im Ursprung.</summary>
        public MeshKit Box(float w, float h, float d, float r = 0.06f, int seg = 2)
        {
            float hx = w / 2, hy = h / 2, hz = d / 2;
            r = Mathf.Min(r, Mathf.Min(hx, Mathf.Min(hy, hz)));
            Begin();

            if (r <= 0.001f || seg < 1)
            {
                Quad(new Vector3(-hx, hy, -hz), new Vector3(-hx, hy, hz), new Vector3(hx, hy, hz), new Vector3(hx, hy, -hz));
                Quad(new Vector3(-hx, -hy, hz), new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz), new Vector3(hx, -hy, hz));
                Quad(new Vector3(-hx, -hy, -hz), new Vector3(-hx, hy, -hz), new Vector3(hx, hy, -hz), new Vector3(hx, -hy, -hz));

                Quad(new Vector3(hx, -hy, hz), new Vector3(hx, hy, hz), new Vector3(-hx, hy, hz), new Vector3(-hx, -hy, hz));
                Quad(new Vector3(-hx, -hy, hz), new Vector3(-hx, hy, hz), new Vector3(-hx, hy, -hz), new Vector3(-hx, -hy, -hz));
                Quad(new Vector3(hx, -hy, -hz), new Vector3(hx, hy, -hz), new Vector3(hx, hy, hz), new Vector3(hx, -hy, hz));
                return this;
            }
            // Kugelnetz, dessen Achtel in die Ecken geschoben werden
            int lat = seg * 2 + 1, lon = seg * 4 + 4;
            int start = V.Count;
            var core = new Vector3(hx - r, hy - r, hz - r);

            for (int i = 0; i <= lat; i++)
            {
                bool up = i <= seg;
                float a = (up ? i : i - 1) * Mathf.PI / (2 * seg);
                for (int j = 0; j < lon; j++)
                {
                    int q = j / (seg + 1), k = j % (seg + 1);
                    float b = (q + k / (float)seg) * Mathf.PI / 2;
                    var n = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));

                    float sx = q == 0 || q == 3 ? 1 : -1, sz = q < 2 ? 1 : -1;
                    Fast(new Vector3(core.x * sx, core.y * (up ? 1 : -1), core.z * sz) + n * r, n);
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int a = start + i * lon + j, b = start + i * lon + (j + 1) % lon, c = a + lon, e = b + lon;
                    Tri(a, b, e);
                    Tri(a, e, c);
                }
            Fan(start, lon, true);
            Fan(start + lat * lon, lon, false);
            return this;
        }

        private void Fan(int first, int count, bool up)
        {
            for (int j = 1; j < count - 1; j++)
                if (up) Tri(first, first + j + 1, first + j);
                else Tri(first, first + j, first + j + 1);
        }

        public MeshKit Sphere(float r, int lon = 16, int lat = 10) => Ellipsoid(r, r, r, lon, lat);

        public MeshKit Ellipsoid(float rx, float ry, float rz, int lon = 16, int lat = 10)
        {
            Push();
            Scale(rx, ry, rz);
            Begin();
            int start = V.Count;

            for (int i = 0; i <= lat; i++)
            {
                float a = i * Mathf.PI / lat;
                for (int j = 0; j <= lon; j++)
                {
                    float b = j * 2 * Mathf.PI / lon;
                    var n = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    Fast(n, n);
                }
            }
            Grid(start, lat, lon);
            Pop();
            return this;
        }

        private void Grid(int start, int rows, int cols)
        {
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                {
                    int a = start + i * (cols + 1) + j, b = a + 1, c = a + cols + 1, d = c + 1;
                    Tri(a, b, d);
                    Tri(a, d, c);
                }
        }

        /// <summary>Drehkörper um Y. profile: (Radius, Höhe) von unten nach oben; weiche Normalen, scharfe Kanten durch doppelte Punkte.</summary>
        public MeshKit Lathe(IList<Vector2> profile, int seg = 20, System.Func<float, float, float> wobble = null)
        {
            Begin();
            int rows = profile.Count, start = V.Count;
            for (int i = 0; i < rows; i++)
            {
                Vector2 p = profile[i], a = i > 0 ? profile[i - 1] : p, b = i < rows - 1 ? profile[i + 1] : p;
                if ((p - a).sqrMagnitude < 1e-8f) a = p;
                if ((p - b).sqrMagnitude < 1e-8f) b = p;
                var d = b - a;
                if (d.sqrMagnitude < 1e-9f) d = Vector2.up;
                d.Normalize();
                var n2 = new Vector2(d.y, -d.x);

                for (int j = 0; j <= seg; j++)
                {
                    float t = j * 2 * Mathf.PI / seg, c = Mathf.Cos(t), s = Mathf.Sin(t), r = p.x * (wobble != null ? wobble(t, p.y) : 1f);
                    Fast(new Vector3(r * c, p.y, r * s), new Vector3(n2.x * c, n2.y, n2.x * s));
                }
            }
            for (int i = 0; i < rows - 1; i++)
            {
                if ((profile[i] - profile[i + 1]).sqrMagnitude < 1e-8f) continue;
                for (int j = 0; j < seg; j++)
                {
                    int a = start + i * (seg + 1) + j, b = a + 1, c = a + seg + 1, d = c + 1;
                    Tri(a, c, d);
                    Tri(a, d, b);
                }
            }
            return this;
        }

        /// <summary>Zylinder bzw. Kegelstumpf auf dem Boden (y = 0..h) mit gerundeten Kanten.</summary>
        public MeshKit Cyl(float r0, float r1, float h, int seg = 20, float bevel = 0.04f)
        {
            bevel = Mathf.Min(bevel, Mathf.Min(h * 0.45f, Mathf.Max(0.001f, Mathf.Min(r0, r1 <= 0 ? r0 : r1) * 0.6f)));
            var l = new List<Vector2>
            {
                new Vector2(0, 0), new Vector2(Mathf.Max(0, r0 - bevel), 0), new Vector2(Mathf.Max(0, r0 - bevel), 0),
                new Vector2(r0 - bevel * 0.3f, bevel * 0.3f), new Vector2(r0, bevel)
            };
            if (r1 > 0.001f)
            {
                l.Add(new Vector2(r1, h - bevel));
                l.Add(new Vector2(r1 - bevel * 0.3f, h - bevel * 0.3f));
                l.Add(new Vector2(Mathf.Max(0, r1 - bevel), h));
                l.Add(new Vector2(Mathf.Max(0, r1 - bevel), h));
                l.Add(new Vector2(0, h));
            }
            else l.Add(new Vector2(0, h));
            return Lathe(l, seg);
        }

        public MeshKit Cone(float r, float h, int seg = 18) => Cyl(r, 0, h, seg, 0.02f);

        public MeshKit Capsule(float r, float h, int seg = 18)
        {
            var l = new List<Vector2>();
            for (int i = 0; i <= 6; i++)
            {
                float a = -Mathf.PI / 2 + i * Mathf.PI / 12;
                l.Add(new Vector2(Mathf.Cos(a) * r, r + Mathf.Sin(a) * r));
            }
            for (int i = 0; i <= 6; i++)
            {
                float a = i * Mathf.PI / 12;
                l.Add(new Vector2(Mathf.Cos(a) * r, h - r + Mathf.Sin(a) * r));
            }
            return Lathe(l, seg);
        }

        public MeshKit Torus(float R, float r, int seg = 24, int ring = 10, float from = 0, float to = 360)
        {
            Begin();
            int start = V.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = (from + (to - from) * i / seg) * Mathf.Deg2Rad;
                var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j <= ring; j++)
                {
                    float b = j * 2 * Mathf.PI / ring;
                    var n = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    Fast(c * R + n * r, n);
                }
            }

            for (int i = 0; i < seg; i++)
                for (int j = 0; j < ring; j++)
                {
                    int a = start + i * (ring + 1) + j, b = a + 1, c = a + ring + 1, d = c + 1;
                    Tri(a, b, d);
                    Tri(a, d, c);
                }
            return this;
        }

        /// <summary>Prisma aus einem Umriss in der X/Y-Ebene (gegen den Uhrzeigersinn), Dicke entlang Z, leicht gefaste Kanten.</summary>
        public MeshKit Extrude(IList<Vector2> outline, float depth, float bevel = 0.03f)
        {
            Begin();
            int n = outline.Count;
            var tris = Triangulate(outline);
            float hz = depth / 2;
            bevel = Mathf.Min(bevel, hz);
            var inner = new Vector2[n];

            for (int i = 0; i < n; i++)
            {
                Vector2 a = outline[(i + n - 1) % n], b = outline[i], c = outline[(i + 1) % n];
                var d1 = (b - a).normalized;
                var d2 = (c - b).normalized;
                var m = new Vector2(-d1.y - d2.y, d1.x + d2.x);
                float l = m.magnitude;
                m = l > 1e-4f ? m / l : new Vector2(-d1.y, d1.x);
                inner[i] = b + m * bevel;
            }
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? -hz : hz;
                var nn = new Vector3(0, 0, side == 0 ? -1 : 1);
                int s = V.Count;
                for (int i = 0; i < n; i++) Fast(new Vector3(inner[i].x, inner[i].y, z), nn);

                for (int i = 0; i < tris.Count; i += 3)
                    if (side == 0) Tri(s + tris[i], s + tris[i + 2], s + tris[i + 1]);
                    else Tri(s + tris[i], s + tris[i + 1], s + tris[i + 2]);
            }
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n;
                Vector2 a = outline[i], b = outline[k];
                var d = (b - a).normalized;
                var nn = new Vector3(d.y, -d.x, 0);
                float z = hz - bevel;
                int s = V.Count;
                var fz = (nn + new Vector3(0, 0, -1)).normalized;
                var bz = (nn + new Vector3(0, 0, 1)).normalized;

                Fast(new Vector3(inner[i].x, inner[i].y, -hz), fz);
                Fast(new Vector3(inner[k].x, inner[k].y, -hz), fz);
                Fast(new Vector3(b.x, b.y, -z), fz);
                Fast(new Vector3(a.x, a.y, -z), fz);
                Tri(s, s + 1, s + 2);
                Tri(s, s + 2, s + 3);

                s = V.Count;
                Fast(new Vector3(a.x, a.y, -z), nn);
                Fast(new Vector3(b.x, b.y, -z), nn);
                Fast(new Vector3(b.x, b.y, z), nn);
                Fast(new Vector3(a.x, a.y, z), nn);
                Tri(s, s + 1, s + 2);
                Tri(s, s + 2, s + 3);

                s = V.Count;
                Fast(new Vector3(a.x, a.y, z), bz);
                Fast(new Vector3(b.x, b.y, z), bz);
                Fast(new Vector3(inner[k].x, inner[k].y, hz), bz);
                Fast(new Vector3(inner[i].x, inner[i].y, hz), bz);
                Tri(s, s + 1, s + 2);
                Tri(s, s + 2, s + 3);
            }
            return this;
        }

        /// <summary>Flacher Umriss mit weicher Kante, wahlweise nur die obere Fläche.</summary>
        public static List<Vector2> RoundRect(float w, float h, float r, int seg = 4)
        {
            var l = new List<Vector2>();
            float hx = w / 2 - r, hy = h / 2 - r;
            var c = new[] { new Vector2(hx, hy), new Vector2(-hx, hy), new Vector2(-hx, -hy), new Vector2(hx, -hy) };

            for (int q = 0; q < 4; q++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = (q + i / (float)seg) * Mathf.PI / 2;
                    l.Add(c[q] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
            return l;
        }

        public static List<Vector2> Star(float outer, float inner, int points, float phase = 90)
        {
            var l = new List<Vector2>();
            for (int i = 0; i < points * 2; i++)
            {
                float a = (phase + i * 180f / points) * Mathf.Deg2Rad;
                l.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? outer : inner));
            }
            return l;
        }

        public static List<Vector2> Circle(float r, int seg)
        {
            var l = new List<Vector2>();
            for (int i = 0; i < seg; i++)
            {
                float a = i * 2 * Mathf.PI / seg;
                l.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            return l;
        }

        /// <summary>Schlauch entlang eines Pfads.</summary>
        public MeshKit Tube(IList<Vector3> path, float r, int ring = 8, bool caps = true)
        {
            Begin();
            int start = V.Count, n = path.Count;
            var side = Vector3.zero;

            for (int i = 0; i < n; i++)
            {
                // Querrichtung von Punkt zu Punkt mitführen, damit sich der Schlauch in Kurven nicht verdreht
                var d = (path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                if (i == 0)
                {
                    side = Vector3.Cross(Vector3.up, d);
                    if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(Vector3.right, d);
                }
                else side -= d * Vector3.Dot(side, d);
                side.Normalize();
                var u = Vector3.Cross(d, side);

                for (int j = 0; j <= ring; j++)
                {
                    float b = j * 2 * Mathf.PI / ring;
                    var nn = side * Mathf.Cos(b) + u * Mathf.Sin(b);
                    Fast(path[i] + nn * r, nn);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < ring; j++)
                {
                    int a = start + i * (ring + 1) + j, b = a + 1, c = a + ring + 1, e = c + 1;
                    Tri(a, e, c);
                    Tri(a, b, e);
                }
            if (caps)
            {
                Push();
                var m = M;
                M = m * Matrix4x4.Translate(path[0]);
                Sphere(r, ring, 6);
                M = m * Matrix4x4.Translate(path[n - 1]);
                Sphere(r, ring, 6);
                Pop();
            }
            return this;
        }

        private static List<int> Triangulate(IList<Vector2> p)
        {
            var res = new List<int>();
            var idx = new List<int>();
            float area = 0;
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[i];
                var b = p[(i + 1) % p.Count];
                area += a.x * b.y - b.x * a.y;
                idx.Add(i);
            }
            if (area < 0) idx.Reverse();
            int guard = 0;

            while (idx.Count > 2 && guard++ < 4000)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    Vector2 a = p[ia], b = p[ib], c = p[ic];
                    if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) <= 1e-9f) continue;
                    bool ok = true;

                    foreach (int k in idx)
                    {
                        if (k == ia || k == ib || k == ic) continue;
                        if (Inside(p[k], a, b, c))
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (!ok) continue;
                    res.Add(ia);
                    res.Add(ib);
                    res.Add(ic);
                    idx.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;
            }
            return res;
        }

        private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y), d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y),
                d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        public MeshKit Append(MeshKit o)
        {
            int s = V.Count;
            V.AddRange(o.V);
            N.AddRange(o.N);
            C.AddRange(o.C);
            UV.AddRange(o.UV);
            foreach (int i in o.T) T.Add(i + s);
            return this;
        }

        /// <summary>Vorderste Fläche an der Stelle (x, y), von vorn gesehen (+z). Ohne Treffer: none.</summary>
        public float FrontAt(float x, float y, float none)
        {
            float best = float.NegativeInfinity;
            for (int i = 0; i < T.Count; i += 3)
            {
                Vector3 a = V[T[i]], b = V[T[i + 1]], c = V[T[i + 2]];
                float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                if (Mathf.Abs(d) < 1e-9f) continue;
                float u = ((b.y - c.y) * (x - c.x) + (c.x - b.x) * (y - c.y)) / d;
                float v = ((c.y - a.y) * (x - c.x) + (a.x - c.x) * (y - c.y)) / d;
                if (u < -1e-4f || v < -1e-4f || u + v > 1.0001f) continue;
                best = Mathf.Max(best, u * a.z + v * b.z + (1 - u - v) * c.z);
            }
            return float.IsNegativeInfinity(best) ? none : best;
        }

        /// <summary>Verschiebt alle Punkte ab der Nummer from nach vorn oder hinten, je nach Stelle (x, y).</summary>
        public MeshKit Relief(int from, System.Func<float, float, float> depth)
        {
            for (int i = from; i < V.Count; i++)
            {
                var p = V[i];
                p.z += depth(p.x, p.y);
                V[i] = p;
            }
            return this;
        }

        public Mesh Build(string name = "Netz")
        {
            var m = new Mesh { name = name, indexFormat = V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(V);
            m.SetNormals(N);
            m.SetColors(C);
            m.SetUVs(0, UV);
            m.SetTriangles(T, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
