using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Hindernis: Quader (achsparallel) oder Zylinder. Kind sagt der Darstellung, was dort steht.</summary>
    public struct Block
    {
        public V2 C;    // Mitte am Boden
        public V2 H;    // halbe Ausdehnung (bei Zylindern: H.X = Radius)
        public float Y0, Y1;    // Unter- und Oberkante
        public bool Round;
        public byte Kind;
        public float Spin;    // nur Optik: Drehung des Modells
    }

    /// <summary>Einfache Kollisionswelt aus Quadern und Zylindern plus Arenabegrenzung.</summary>
    public sealed class BlockWorld
    {
        public readonly List<Block> Items = new List<Block>();
        public float HalfX = 10, HalfZ = 10;
        public bool RoundArena;
        public bool Fenced = true;

        public void Box(float x, float z, float hx, float hz, float height, byte kind, float spin = 0, float y0 = 0) =>
            Items.Add(new Block { C = new V2(x, z), H = new V2(hx, hz), Y0 = y0, Y1 = y0 + height, Kind = kind, Spin = spin });

        public void Cyl(float x, float z, float r, float height, byte kind, float spin = 0, float y0 = 0) =>
            Items.Add(new Block { C = new V2(x, z), H = new V2(r, r), Y0 = y0, Y1 = y0 + height, Round = true, Kind = kind, Spin = spin });

        /// <summary>Ist die Stelle frei (mit Abstand pad)?</summary>
        public bool Free(V2 p, float pad)
        {
            foreach (var b in Items)
            {
                if (b.Round)
                {
                    if (V2.SqrDist(p, b.C) < (b.H.X + pad) * (b.H.X + pad)) return false;
                }
                else if (MathF.Abs(p.X - b.C.X) < b.H.X + pad && MathF.Abs(p.Y - b.C.Y) < b.H.Y + pad) return false;
            }
            return Inside(p, pad);
        }

        public bool Inside(V2 p, float pad) =>
            RoundArena ? p.SqrLen < (HalfX - pad) * (HalfX - pad) : MathF.Abs(p.X) < HalfX - pad && MathF.Abs(p.Y) < HalfZ - pad;

        public V2 RandomFree(Rng rng, float pad)
        {
            for (int i = 0; i < 60; i++)
            {
                var p = RoundArena ? rng.InCircle(HalfX - pad) : new V2(rng.Range(-HalfX + pad, HalfX - pad), rng.Range(-HalfZ + pad, HalfZ - pad));
                if (Free(p, pad)) return p;
            }
            return V2.Zero;
        }

        /// <summary>Höchste Standfläche unter p, die nicht über maxY liegt.</summary>
        public float Ground(in V3 p, float maxY, float baseY = 0f)
        {
            float g = baseY <= maxY ? baseY : -1000f;
            foreach (var b in Items)
            {
                if (b.Y1 > maxY || b.Y1 <= g) continue;
                bool over = b.Round
                    ? V2.SqrDist(p.Flat, b.C) < (b.H.X + 0.12f) * (b.H.X + 0.12f)
                    : MathF.Abs(p.X - b.C.X) < b.H.X + 0.12f && MathF.Abs(p.Z - b.C.Y) < b.H.Y + 0.12f;
                if (over) g = b.Y1;
            }
            return g;
        }

        /// <summary>Schiebt eine Figur aus Hindernissen heraus. Kanten bis stepUp werden als Stufe behandelt.</summary>
        public void Resolve(ref V3 p, ref V3 v, float r, float stepUp, float height = 1.5f)
        {
            foreach (var b in Items)
            {
                if (p.Y + stepUp >= b.Y1 || p.Y + height <= b.Y0) continue;
                V2 q = p.Flat, n;
                float depth;
                if (b.Round)
                {
                    V2 d = q - b.C;
                    float min = b.H.X + r, l2 = d.SqrLen;
                    if (l2 >= min * min) continue;

                    float l = MathF.Sqrt(l2);
                    n = l > 1e-4f ? d / l : new V2(1, 0);
                    depth = min - l;
                }
                else
                {
                    V2 d = q - b.C;
                    var c = new V2(Mx.Clamp(d.X, -b.H.X, b.H.X), Mx.Clamp(d.Y, -b.H.Y, b.H.Y));
                    V2 e = d - c;
                    float l2 = e.SqrLen;
                    if (l2 > 1e-8f)
                    {
                        if (l2 >= r * r) continue;
                        float l = MathF.Sqrt(l2);
                        n = e / l;
                        depth = r - l;
                    }
                    else    // Mittelpunkt steckt im Quader: über die nächste Seite hinaus
                    {
                        float dx = b.H.X - MathF.Abs(d.X), dz = b.H.Y - MathF.Abs(d.Y);
                        if (dx < dz)
                        {
                            n = new V2(d.X < 0 ? -1 : 1, 0);
                            depth = dx + r;
                        }
                        else
                        {
                            n = new V2(0, d.Y < 0 ? -1 : 1);
                            depth = dz + r;
                        }
                    }
                }
                p.Flat = q + n * depth;
                float into = V2.Dot(v.Flat, n);
                if (into < 0) v.Flat -= n * into;
            }
            if (!Fenced) return;
            if (RoundArena)
            {
                float max = HalfX - r, l = p.Flat.Len;
                if (l > max)
                {
                    V2 n = p.Flat / l;
                    p.Flat = n * max;
                    float o = V2.Dot(v.Flat, n);
                    if (o > 0) v.Flat -= n * o;
                }
            }
            else
            {
                if (p.X > HalfX - r)
                {
                    p.X = HalfX - r;
                    if (v.X > 0) v.X = 0;
                }
                else if (p.X < -HalfX + r)
                {
                    p.X = -HalfX + r;
                    if (v.X < 0) v.X = 0;
                }
                if (p.Z > HalfZ - r)
                {
                    p.Z = HalfZ - r;
                    if (v.Z > 0) v.Z = 0;
                }
                else if (p.Z < -HalfZ + r)
                {
                    p.Z = -HalfZ + r;
                    if (v.Z < 0) v.Z = 0;
                }
            }
        }

        /// <summary>Liegt ein Punkt in einem Hindernis (für Wurfgeschosse)?</summary>
        public bool Hits(in V3 p, float r, out V3 normal)
        {
            normal = V3.Up;
            foreach (var b in Items)
            {
                if (p.Y - r > b.Y1 || p.Y + r < b.Y0) continue;
                V2 d = p.Flat - b.C;
                if (b.Round)
                {
                    if (d.SqrLen < (b.H.X + r) * (b.H.X + r))
                    {
                        normal = p.Y > b.Y1 - 0.1f ? V3.Up : new V3(d.Norm, 0);
                        return true;
                    }
                }
                else if (MathF.Abs(d.X) < b.H.X + r && MathF.Abs(d.Y) < b.H.Y + r)
                {
                    if (p.Y > b.Y1 - 0.1f) normal = V3.Up;
                    else if (b.H.X - MathF.Abs(d.X) < b.H.Y - MathF.Abs(d.Y)) normal = new V3(MathF.Sign(d.X), 0, 0);
                    else normal = new V3(0, 0, MathF.Sign(d.Y));
                    return true;
                }
            }
            return false;
        }

        /// <summary>Freie Sichtlinie auf Höhe y? (grob abgetastet)</summary>
        public bool Clear(V3 a, V3 b, float step = 0.4f)
        {
            V3 d = b - a;
            float l = d.Len;
            int n = Math.Max(1, (int)(l / step));

            for (int i = 1; i < n; i++)
                if (Hits(a + d * (i / (float)n), 0.05f, out _)) return false;
            return true;
        }

        /// <summary>Lenkt eine Laufrichtung um Hindernisse herum (für Bots).</summary>
        public V2 Steer(V2 pos, V2 dir, float look = 1.6f, float r = 0.55f)
        {
            if (dir.SqrLen < 1e-4f) return dir;
            dir = dir.Norm;
            if (Free(pos + dir * look, r) && Free(pos + dir * (look * 0.5f), r * 0.8f)) return dir;
            for (int i = 1; i <= 5; i++)
            {
                float a = i * 0.5f;
                var l = dir.Rotate(a);
                if (Free(pos + l * look, r)) return l;
                var q = dir.Rotate(-a);
                if (Free(pos + q * look, r)) return q;
            }
            return -dir;
        }
    }
}
