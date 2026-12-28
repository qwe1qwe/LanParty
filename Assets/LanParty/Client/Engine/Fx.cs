using System.Collections.Generic;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Partikel und kurze Effekte. Eigene, leichte Simulation – gezeichnet wird über <see cref="Gfx"/>.</summary>
    public static class Fx
    {
        public enum Kind : byte { Puff, Spark, Confetti, Drop, Star, Ring, Bubble, Crumb, Flash }

        private struct P
        {
            public Kind K;
            public Vector3 Pos, Vel, Rot, Spin;
            public Color C;
            public float Life, Age, Size, Grav, Drag, Floor;
        }

        private static readonly List<P> _p = new List<P>(2048);
        private const int Max = 2600;

        private struct Pop
        {
            public string Text;
            public Vector3 Pos;
            public Color C;
            public float Age, Size;
        }

        private static readonly List<Pop> _pops = new List<Pop>();

        public static void Clear()
        {
            _p.Clear();
            _pops.Clear();
        }

        private static void Add(in P p)
        {
            if (_p.Count < Max) _p.Add(p);
        }

        private static Vector3 Rnd => Random.insideUnitSphere;

        /// <summary>Weiche Comicwölkchen, z. B. beim Landen.</summary>
        public static void Puff(Vector3 at, Color c, int n = 8, float speed = 2.2f, float size = .28f, float life = .55f)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * 6.28f / n + Random.value;
                Add(new P
                {
                    K = Kind.Puff, Pos = at + Rnd * .1f,
                    Vel = new Vector3(Mathf.Cos(a), .35f + Random.value * .5f, Mathf.Sin(a)) * speed * Random.Range(.5f, 1.1f), C = c,
                    Life = life * Random.Range(.7f, 1.2f), Size = size * Random.Range(.6f, 1.2f), Drag = 4.5f, Floor = -999
                });
            }
        }

        public static void Sparks(Vector3 at, Color c, int n = 14, float speed = 6, float size = .22f, float life = .5f, float grav = 9)
        {
            for (int i = 0; i < n; i++)
                Add(new P
                {
                    K = Kind.Spark, Pos = at, Vel = Random.onUnitSphere * speed * Random.Range(.35f, 1f) + Vector3.up * speed * .3f, C = c,
                    Life = life * Random.Range(.6f, 1.2f), Size = size * Random.Range(.5f, 1.1f), Grav = grav, Drag = 1.5f, Floor = -999
                });
        }

        public static void Stars(Vector3 at, Color c, int n = 7, float speed = 5, float size = .16f)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * 6.28f / n;
                Add(new P
                {
                    K = Kind.Star, Pos = at,
                    Vel = new Vector3(Mathf.Cos(a) * speed, speed * .8f + Random.value * 2, Mathf.Sin(a) * speed) * .7f,
                    C = c, Life = .8f, Size = size, Grav = 14, Drag = 1, Rot = Rnd * 180, Spin = Rnd * 500, Floor = -999
                });
            }
        }

        public static void Drops(Vector3 at, Color c, int n = 18, float speed = 6, float size = .13f, float floor = -999)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Rnd;
                d.y = Mathf.Abs(d.y) + .6f;
                Add(new P
                {
                    K = Kind.Drop, Pos = at, Vel = d * speed * Random.Range(.4f, 1f), C = c, Life = Random.Range(.6f, 1.1f),
                    Size = size * Random.Range(.5f, 1.3f), Grav = 17, Floor = floor
                });
            }
        }

        public static void Crumbs(Vector3 at, Color c, int n = 10, float speed = 3, float size = .12f, float spread = .5f)
        {
            for (int i = 0; i < n; i++)
                Add(new P
                {
                    K = Kind.Crumb, Pos = at + Rnd * spread, Vel = Rnd * speed + Vector3.up * speed * .35f, C = c,
                    Life = Random.Range(.6f, 1.2f),
                    Size = size * Random.Range(.5f, 1.4f), Grav = 16, Rot = Rnd * 180, Spin = Rnd * 400, Floor = -999
                });
        }

        public static void Bubbles(Vector3 at, Color c, int n = 10, float spread = .6f, float size = .16f)
        {
            for (int i = 0; i < n; i++)
                Add(new P
                {
                    K = Kind.Bubble, Pos = at + Rnd * spread,
                    Vel = new Vector3(Random.Range(-.4f, .4f), Random.Range(.8f, 2.4f), Random.Range(-.4f, .4f)), C = c,
                    Life = Random.Range(.7f, 1.6f), Size = size * Random.Range(.4f, 1.3f), Drag = .6f, Floor = -999
                });
        }

        public static void Confetti(Vector3 at, int n = 60, float speed = 9, float spread = .3f)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Rnd;
                d.y = Mathf.Abs(d.y) + .5f;
                Add(new P
                {
                    K = Kind.Confetti, Pos = at + Rnd * spread, Vel = d * speed * Random.Range(.4f, 1f),
                    C = Conv.Hue(Random.value, .75f, 1f),
                    Life = Random.Range(1.6f, 3.2f), Size = Random.Range(.12f, .2f), Grav = 6.5f, Drag = 1.8f, Rot = Rnd * 180,
                    Spin = Rnd * 620,
                    Floor = -999
                });
            }
        }

        public static void Rain(Vector3 center, Vector3 half, int n)
        {
            for (int i = 0; i < n; i++)
                Add(new P
                {
                    K = Kind.Confetti,
                    Pos = center + new Vector3(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y), Random.Range(-half.z, half.z)),
                    Vel = new Vector3(Random.Range(-.6f, .6f), -1.2f, Random.Range(-.6f, .6f)), C = Conv.Hue(Random.value, .75f, 1f),
                    Life = Random.Range(2.5f, 5f), Size = Random.Range(.12f, .2f), Grav = 1.2f, Drag = .9f, Rot = Rnd * 180, Spin = Rnd * 420,
                    Floor = -999
                });
        }

        /// <summary>Sich ausbreitender Ring auf dem Boden.</summary>
        public static void Ring(Vector3 at, Color c, float size = 3, float life = .45f) =>
            Add(new P { K = Kind.Ring, Pos = at, C = c, Life = life, Size = size, Floor = -999 });

        public static void Flash(Vector3 at, Color c, float size = 4, float life = .22f) =>
            Add(new P { K = Kind.Flash, Pos = at, C = c, Life = life, Size = size, Floor = -999 });

        public static void Boom(Vector3 at)
        {
            Flash(at, Conv.Hex(0xFFE9A8), 9, .3f);
            Ring(at, Conv.Hex(0xFFB03B), 8, .5f);
            Puff(at, Conv.Hex(0x4A3A5A), 16, 6, .8f, .95f);
            Puff(at, Conv.Hex(0xFF8A2E), 12, 4.5f, .7f, .6f);
            Sparks(at, Conv.Hex(0xFFD23B), 30, 11, .3f, .7f);
            if (World.I != null) World.I.Shake(.55f);
        }

        /// <summary>Aufsteigender Text in der Welt („+3").</summary>
        public static void Text(Vector3 at, string s, Color c, float size = 40)
        {
            if (_pops.Count < 40) _pops.Add(new Pop { Text = s, Pos = at, C = c, Size = size });
        }

        public static void Update(float dt)
        {
            for (int i = _p.Count - 1; i >= 0; i--)
            {
                var p = _p[i];
                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    _p[i] = _p[_p.Count - 1];
                    _p.RemoveAt(_p.Count - 1);
                    continue;
                }
                p.Vel.y -= p.Grav * dt;
                p.Vel *= Mathf.Max(0, 1 - p.Drag * dt);
                if (p.K == Kind.Confetti)
                    p.Vel += new Vector3(Mathf.Sin(p.Age * 5 + p.Rot.x) * 2.4f, 0, Mathf.Cos(p.Age * 4 + p.Rot.y) * 2.4f) * dt;
                p.Pos += p.Vel * dt;
                if (p.Pos.y < p.Floor)
                {
                    p.Pos.y = p.Floor;
                    p.Vel = Vector3.zero;
                }
                p.Rot += p.Spin * dt;
                _p[i] = p;
                float t = p.Age / p.Life;

                switch (p.K)
                {
                    case Kind.Puff:
                        {
                            float s = p.Size * Mathf.Sin(Mathf.Clamp01(t * 1.15f + .12f) * Mathf.PI) * 1.05f;
                            if (s > .01f)
                                Gfx.Draw(Gfx.LowBall, p.Pos, Quaternion.identity, new Vector3(s, s, s), p.C.A(1), .15f, 0, false);
                            break;
                        }
                    case Kind.Spark: Gfx.Sprite(p.Pos, p.Size * (1 - t) * 2, p.C.A(1), Gfx.Shape.Soft, 3.2f); break;
                    case Kind.Confetti:
                        {
                            float s = p.Size * Mathf.Clamp01((1 - t) * 5);
                            Gfx.Draw(Gfx.ConfettiMesh, p.Pos, Quaternion.Euler(p.Rot), new Vector3(s, s, s), p.C.A(1), .25f, 0, false);
                            break;
                        }
                    case Kind.Drop:
                        {
                            float s = p.Size * Mathf.Clamp01((1 - t) * 3);
                            Gfx.Draw(Gfx.LowBall, p.Pos, Quaternion.identity, new Vector3(s, s, s), p.C.A(1), .1f, 0, false);
                            break;
                        }
                    case Kind.Star:
                        {
                            float s = p.Size * Mathf.Clamp01((1 - t) * 4);
                            Gfx.Draw(Gfx.StarMesh, p.Pos, Quaternion.Euler(p.Rot), new Vector3(s, s, s), p.C.A(1), .7f, 0, false);
                            break;
                        }
                    case Kind.Crumb:
                        {
                            float s = p.Size * Mathf.Clamp01((1 - t) * 4);
                            Gfx.Draw(Gfx.CubeMesh, p.Pos, Quaternion.Euler(p.Rot), new Vector3(s, s, s), p.C.A(1), 0, 0, false);
                            break;
                        }
                    case Kind.Bubble:
                        Gfx.Sprite(p.Pos, p.Size * 2 * Mathf.Clamp01(t * 8) * (t > .9f ? 1.4f : 1), p.C.A(t > .9f ? .4f : .9f), Gfx.Shape.Ring, 1.4f,
                            true, .22f);
                        break;
                    case Kind.Ring:
                        {
                            float s = p.Size * Ease.OutCubic(t);
                            Gfx.Decal(p.Pos + new Vector3(0, .05f, 0), s, s, p.C.A((1 - t) * .9f), Gfx.Shape.Ring, 0, true, .18f, 1.6f);
                            break;
                        }
                    case Kind.Flash: Gfx.Sprite(p.Pos, p.Size * (.6f + t), p.C.A(1 - t), Gfx.Shape.Soft, 4); break;
                }
            }
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                var q = _pops[i];
                q.Age += dt;
                if (q.Age > 1.15f) _pops.RemoveAt(i);
                else _pops[i] = q;
            }
        }

        public static void DrawText(Painter g)
        {
            foreach (var q in _pops)
            {
                var s = World.I.ToScreen(q.Pos + Vector3.up * (.4f + Ease.OutCubic(q.Age / 1.1f) * 1.1f));
                if (s.z <= 0) continue;
                float k = Ease.OutBack(q.Age / .22f), a = Mathf.Clamp01((1.15f - q.Age) * 3.5f);
                g.Push();
                g.Alpha(a);
                g.Title(q.Text, s.x, s.y, q.Size * k, q.C);
                g.Pop();
            }
        }
    }
}
