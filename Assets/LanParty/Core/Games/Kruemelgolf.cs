using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Speed-Minigolf: Alle schlagen gleichzeitig. Zeit zählt, jeder Schlag kostet zwei Sekunden extra, und Bälle rempeln sich weg.</summary>
    public sealed class Kruemelgolf : Minigame
    {
        public struct GBall
        {
            public V2 Pos, Vel, Last;
            public byte State;
            public int Strokes;
        }    // State: 0 am Abschlag, 1 unterwegs, 2 im Loch

        public const int EvShot = 10, EvHoled = 11, EvSplash = 12, EvCourse = 13, EvEnd = 14, EvBonk = 15;
        public const int CueShot = 1, CueHoled = 2, CueSplash = 3, CueCourse = 4, CueEnd = 5, CueBonk = 6;
        public const float R = 0.17f, HoleR = 0.34f, MaxShot = 17f, PenaltyPerStroke = 2f;
        public const int CourseTicks = 60 * 38, PauseTicks = 60 * 5, W = GolfCourses.W, H = GolfCourses.H;

        public int[] Order;
        public int CourseNo;
        public char[] Map;
        public V2 Hole;
        public string CourseName;
        public int CourseStart, CourseEnd;
        public bool Pause;
        public readonly GBall[] Balls = new GBall[32];
        public readonly float[] TotalTime = new float[32], LastTime = new float[32];
        public readonly int[] TotalStrokes = new int[32], Aces = new int[32];
        public readonly Track[] Tracks = new Track[32];
        public readonly byte[] States = new byte[32], Strokes = new byte[32];
        public float[] Dist;
        private int _next;
        public readonly List<V2> Mills = new List<V2>(), Movers = new List<V2>(), Bumpers = new List<V2>();

        public int CourseCount => Setup.Count > 10 ? 2 : 3;
        public override float HardLimit => 170f;

        public Kruemelgolf()
        {
            for (int i = 0; i < 32; i++) Tracks[i] = new Track { SnapDistance = 2.5f };
        }

        protected override void Build()
        {
            var l = new List<int>();
            for (int i = 1; i < GolfCourses.All.Length; i++) l.Add(i);
            Rng.Shuffle(l);

            Order = new[] { Rng.Chance(0.4f) ? 0 : l[2], l[0], l[1] };
            LoadCourse(0, 0);
        }

        public static V2 CellPos(int c, int r) => new V2(c - (W - 1) * 0.5f, (H - 1) * 0.5f - r);

        public char CellAt(V2 p)
        {
            int c = (int)MathF.Floor(p.X + W * 0.5f), r = (int)MathF.Floor(H * 0.5f - p.Y);
            return c < 0 || r < 0 || c >= W || r >= H ? '#' : Map[r * W + c];
        }

        private void LoadCourse(int no, int start)
        {
            CourseNo = no;
            CourseStart = start;
            CourseEnd = start + CourseTicks;
            Pause = false;
            _next = 0;

            var (name, rows) = GolfCourses.All[Order[no]];
            CourseName = name;
            Map = new char[W * H];
            Mills.Clear();
            Movers.Clear();
            Bumpers.Clear();
            var tees = new List<V2>();

            for (int r = 0; r < H; r++)
                for (int c = 0; c < W; c++)
                {
                    char k = rows[r][c];
                    Map[r * W + c] = k;
                    var p = CellPos(c, r);

                    if (k == 'H') Hole = p;
                    else if (k == 'w') Mills.Add(p);
                    else if (k == 'm') Movers.Add(p);
                    else if (k == 'o') Bumpers.Add(p);
                    else if (k == 'T') tees.Add(p);
                }
            BuildDistances();
            for (int i = 0; i < Setup.Count; i++)
            {
                int s = Setup.Slots[i];
                var t = tees[(i * 5) % tees.Count];
                int sub = i / tees.Count;

                Balls[s] = new GBall { Pos = t + new V2((sub % 2) * 0.4f - 0.2f, (sub / 2) * 0.4f - 0.2f) };
                Balls[s].Last = Balls[s].Pos;
                States[s] = 0;
                Strokes[s] = 0;
                LastTime[s] = 0;

                Tracks[s].Clear();
                Tracks[s].Add(start - 1, new Pose { Pos = new V3(Balls[s].Pos, 0) });
            }
        }

        private void BuildDistances()
        {
            Dist = new float[W * H];
            for (int i = 0; i < Dist.Length; i++) Dist[i] = 999f;

            var q = new Queue<int>();
            int hc = 0;
            for (int i = 0; i < Map.Length; i++)
                if (Map[i] == 'H') hc = i;

            Dist[hc] = 0;
            q.Enqueue(hc);
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                int c = i % W, r = i / W;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nc = c + dx, nr = r + dy;
                        if (nc < 0 || nr < 0 || nc >= W || nr >= H) continue;

                        if (Solid(Map[nr * W + nc]) || Solid(Map[r * W + nc]) || Solid(Map[nr * W + c])) continue;
                        float d = Dist[i] + (dx != 0 && dy != 0 ? 1.414f : 1f) + (Map[nr * W + nc] == '~' ? 6f : 0f);
                        int k = nr * W + nc;
                        if (d < Dist[k] - 1e-4f)
                        {
                            Dist[k] = d;
                            q.Enqueue(k);
                        }
                    }
            }
        }

        private static bool Solid(char k) => k == '#';

        public float DistAt(V2 p)
        {
            int c = Mx.Clamp((int)MathF.Floor(p.X + W * 0.5f), 0, W - 1), r = Mx.Clamp((int)MathF.Floor(H * 0.5f - p.Y), 0, H - 1);
            float d = Dist[r * W + c];
            return d < 1.6f ? V2.Dist(p, Hole) : d;
        }

        public static float MillAngle(float t) => t * 1.15f;
        public static float MoverOffset(float t, V2 at) => MathF.Sin(t * 1.55f + at.X) * 2.9f;

        /// <summary>Ein Schritt Ballphysik. Rückgabe: Stärke des härtesten Bandenkontakts.</summary>
        public float StepBall(ref GBall b, float time, out bool holed, out bool wet)
        {
            const float dt = Proto.Dt;
            holed = wet = false;
            float bonk = 0;
            float sp = b.Vel.Len;

            if (sp < 1e-3f && Mills.Count == 0 && Movers.Count == 0)
            {
                b.Vel = V2.Zero;
                return 0;
            }
            int n = 1 + (int)(sp * dt / 0.09f);
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                b.Pos += b.Vel * h;
                int cc = (int)MathF.Floor(b.Pos.X + W * 0.5f), rr = (int)MathF.Floor(H * 0.5f - b.Pos.Y);
                for (int r = rr - 1; r <= rr + 1; r++)
                    for (int c = cc - 1; c <= cc + 1; c++)
                    {
                        if (c < 0 || r < 0 || c >= W || r >= H) continue;
                        char k = Map[r * W + c];
                        var p = CellPos(c, r);

                        if (k == '#') bonk = MathF.Max(bonk, HitBox(ref b, p, 0.5f, 0.5f, V2.Zero));
                        else if (k >= '1' && k <= '4')
                        {
                            V2 d = b.Pos - p;
                            if (MathF.Abs(d.X) > 0.5f + R || MathF.Abs(d.Y) > 0.5f + R) continue;
                            V2 nn = k == '1' ? new V2(0.7071f, 0.7071f)
                                : k == '2' ? new V2(-0.7071f, 0.7071f)
                                : k == '3' ? new V2(-0.7071f, -0.7071f)
                                : new V2(0.7071f, -0.7071f);
                            float s = V2.Dot(d, nn);
                            if (s < R)
                            {
                                b.Pos += nn * (R - s);
                                bonk = MathF.Max(bonk, Bounce(ref b, nn, V2.Zero, 0.82f));
                            }
                        }
                        else if (k == 'o')
                        {
                            V2 d = b.Pos - p;
                            float l = d.Len;
                            if (l >= 0.42f + R) continue;
                            V2 nn = l > 1e-4f ? d / l : V2.Right;
                            b.Pos = p + nn * (0.42f + R);

                            float into = V2.Dot(b.Vel, nn);
                            if (into < 0)
                            {
                                b.Vel -= nn * (into * 2f);
                                if (b.Vel.Len < 8.5f) b.Vel = (b.Vel.Norm * 0.4f + nn * 0.6f).Norm * 8.5f;
                                bonk = 9f;
                            }
                        }
                    }
                foreach (var m in Movers)
                {
                    float o = MoverOffset(time, m);
                    bonk = MathF.Max(bonk, HitBox(ref b, m + new V2(0, o), 0.42f, 1.25f, new V2(0, MathF.Cos(time * 1.55f + m.X) * 1.55f * 2.9f)));
                }
                foreach (var m in Mills)
                    for (int a = 0; a < 4; a++)
                    {
                        V2 arm = V2.FromAngle(MillAngle(time) + a * Mx.Pi * 0.5f);
                        float d = Mx.PointSegment(b.Pos, m, m + arm * 2.3f, out V2 q);
                        if (d >= R + 0.13f) continue;

                        V2 nn = d > 1e-4f ? (b.Pos - q) / d : arm.Perp;
                        b.Pos = q + nn * (R + 0.13f);
                        V2 rel = q - m;
                        bonk = MathF.Max(bonk, Bounce(ref b, nn, rel.Perp * 1.15f, 0.7f));
                    }
                V2 dh = b.Pos - Hole;
                float dl = dh.Len;
                sp = b.Vel.Len;

                if (dl < HoleR * 0.8f && sp < 8.5f)
                {
                    b.Pos = Hole;
                    b.Vel = V2.Zero;
                    holed = true;
                    return bonk;
                }
                if (dl < HoleR && sp > 0.1f) b.Vel -= dh.Norm * (9f * h * 6f);    // Lochkante zieht den Ball an
            }
            char cell = CellAt(b.Pos);
            if (cell == '~')
            {
                wet = true;
                return bonk;
            }
            V2 push = cell == '>' ? new V2(1, 0) : cell == '<' ? new V2(-1, 0) : cell == '^' ? new V2(0, 1) : cell == 'v' ? new V2(0, -1) : V2.Zero;
            if (push != V2.Zero && V2.Dot(b.Vel, push) < 12f) b.Vel += push * (30f * dt);
            sp = b.Vel.Len;
            float dec = cell == 's' ? 15f : cell == 'i' ? 0.35f : 2.1f + sp * 0.26f;

            float ns = sp - dec * dt;
            b.Vel = ns <= 0.05f ? V2.Zero : b.Vel * (ns / sp);
            return bonk;
        }

        private static float Bounce(ref GBall b, V2 n, V2 wall, float e)
        {
            V2 rel = b.Vel - wall;
            float into = V2.Dot(rel, n);
            if (into >= 0) return 0;
            b.Vel -= n * (into * (1f + e));
            return -into;
        }

        private static float HitBox(ref GBall b, V2 c, float hx, float hy, V2 vel)
        {
            V2 d = b.Pos - c;
            var q = new V2(Mx.Clamp(d.X, -hx, hx), Mx.Clamp(d.Y, -hy, hy));
            V2 e = d - q;
            float l2 = e.SqrLen;
            if (l2 >= R * R) return 0;
            V2 n;
            float depth;

            if (l2 > 1e-8f)
            {
                float l = MathF.Sqrt(l2);
                n = e / l;
                depth = R - l;
            }
            else
            {
                float dx = hx - MathF.Abs(d.X), dy = hy - MathF.Abs(d.Y);
                if (dx < dy)
                {
                    n = new V2(d.X < 0 ? -1 : 1, 0);
                    depth = dx + R;
                }
                else
                {
                    n = new V2(0, d.Y < 0 ? -1 : 1);
                    depth = dy + R;
                }
            }
            b.Pos += n * depth;
            return Bounce(ref b, n, vel, 0.8f);
        }

        public static float ShotSpeed(float power) => 1.6f + (MaxShot - 1.6f) * MathF.Pow(Mx.Clamp01(power), 1.35f);

        public override void OnCommand(int slot, NetReader r)
        {
            float a = r.Float(), p = r.Float();
            Shoot(slot, a, p);
        }

        private bool Shoot(int slot, float angle, float power)
        {
            if (!Has(slot) || Pause || Tick < CourseStart) return false;
            ref GBall b = ref Balls[slot];
            if (b.State == 2 || b.Vel.Len > 0.6f) return false;

            b.Last = b.Pos;
            b.Vel = V2.FromAngle(angle) * ShotSpeed(power);
            b.State = 1;
            b.Strokes++;

            var w = Ev(EvShot);
            w.Byte(slot);
            w.Q8(power, 0, 1);
            w.V2(b.Pos);
            Send(w);
            return true;
        }

        public override void ServerTick()
        {
            if (Pause)
            {
                if (Tick < _next) return;
                if (CourseNo + 1 >= CourseCount)
                {
                    Finish();
                    return;
                }
                LoadCourse(CourseNo + 1, Tick + 60);
                var w = Ev(EvCourse);
                w.Byte(CourseNo);
                w.Int(CourseStart);
                Send(w);
                return;
            }
            if (Tick < CourseStart) return;
            var sl = Setup.Slots;
            float time = Tick * Proto.Dt;
            bool open = false;

            foreach (int s in sl)
            {
                ref GBall b = ref Balls[s];
                if (b.State == 2) continue;
                open |= Host.IsOnline(s) || Host.IsBot(s);

                if (b.State == 0) continue;
                float bonk = StepBall(ref b, time, out bool holed, out bool wet);
                if (bonk > 3.5f)
                {
                    var e = Ev(EvBonk);
                    e.Byte(s);
                    e.Q8(bonk, 0, 20);
                    Send(e);
                }
                if (wet)
                {
                    var e = Ev(EvSplash);
                    e.Byte(s);
                    e.V2(b.Pos);
                    Send(e);
                    b.Pos = b.Last;
                    b.Vel = V2.Zero;
                    b.Strokes++;
                }
                if (holed)
                {
                    b.State = 2;
                    float t = (Tick - CourseStart) * Proto.Dt + b.Strokes * PenaltyPerStroke;
                    LastTime[s] = t;
                    TotalTime[s] += t;
                    TotalStrokes[s] += b.Strokes;
                    if (b.Strokes == 1) Aces[s]++;

                    var e = Ev(EvHoled);
                    e.Byte(s);
                    e.Byte(b.Strokes);
                    e.Float(t);
                    Send(e);
                }
            }
            for (int i = 0; i < sl.Length; i++)
                for (int j = i + 1; j < sl.Length; j++)
                {
                    ref GBall a = ref Balls[sl[i]];
                    ref GBall b = ref Balls[sl[j]];
                    if (a.State != 1 || b.State != 1) continue;

                    V2 d = b.Pos - a.Pos;
                    float l2 = d.SqrLen;
                    if (l2 >= 4 * R * R) continue;
                    float l = MathF.Sqrt(l2);
                    V2 n = l > 1e-4f ? d / l : V2.Right;
                    float pen = 2 * R - l;

                    a.Pos -= n * (pen * 0.5f);
                    b.Pos += n * (pen * 0.5f);
                    float rel = V2.Dot(b.Vel - a.Vel, n);
                    if (rel >= 0) continue;
                    float imp = rel * 0.95f;
                    a.Vel += n * imp;
                    b.Vel -= n * imp;

                    if (-rel > 3f)
                    {
                        var e = Ev(EvBonk);
                        e.Byte(sl[i]);
                        e.Q8(-rel, 0, 20);
                        Send(e);
                    }
                }
            if (Tick < CourseEnd && open) return;
            foreach (int s in sl)
            {
                ref GBall b = ref Balls[s];
                if (b.State == 2) continue;

                float t = CourseTicks * Proto.Dt + b.Strokes * PenaltyPerStroke + 8f + MathF.Min(DistAt(b.Pos), 40f) * 0.25f;
                LastTime[s] = -t;
                TotalTime[s] += t;
                TotalStrokes[s] += b.Strokes;
            }
            Pause = true;
            _next = Tick + PauseTicks;
            var z = Ev(EvEnd);
            foreach (int s in sl)
            {
                z.Float(LastTime[s]);
                z.Float(TotalTime[s]);
            }
            Send(z);
        }

        public override void WriteSnapshot(NetWriter w)
        {
            foreach (int s in Setup.Slots)
            {
                ref GBall b = ref Balls[s];
                w.Q16(b.Pos.X, -14, 14);
                w.Q16(b.Pos.Y, -14, 14);
                w.Byte(b.State | (Math.Min(b.Strokes, 63) << 2));
            }
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            foreach (int s in Setup.Slots)
            {
                var p = new V2(r.Q16(-14, 14), r.Q16(-14, 14));
                int f = r.Byte();
                States[s] = (byte)(f & 3);
                Strokes[s] = (byte)(f >> 2);
                Balls[s].Pos = p;
                Tracks[s].Add(tick, new Pose { Pos = new V3(p, 0), Flags = States[s] });
            }
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvShot:
                    {
                        int s = r.Byte();
                        float p = r.Q8(0, 1);
                        var at = r.V2();
                        Cue(CueShot, s, new V3(at, 0), p);
                        break;
                    }
                case EvHoled:
                    {
                        int s = r.Byte();
                        int k = r.Byte();
                        float t = r.Float();
                        LastTime[s % 32] = t;
                        TotalTime[s % 32] += t;
                        Cue(CueHoled, s, new V3(Hole, 0), k);
                        break;
                    }
                case EvSplash:
                    {
                        int s = r.Byte();
                        var p = r.V2();
                        Cue(CueSplash, s, new V3(p, 0));
                        break;
                    }
                case EvBonk:
                    {
                        int s = r.Byte();
                        float v = r.Q8(0, 20);
                        Cue(CueBonk, s, Tracks[s % 32].Last.Pos, v);
                        break;
                    }
                case EvCourse:
                    {
                        int no = r.Byte();
                        int st = r.Int();
                        LoadCourse(Math.Min(no, Order.Length - 1), st);
                        Cue(CueCourse, -1, V3.Zero, no);
                        break;
                    }
                case EvEnd:
                    foreach (int s in Setup.Slots)
                    {
                        LastTime[s] = r.Float();
                        TotalTime[s] = r.Float();
                    }
                    Pause = true;
                    Cue(CueEnd);
                    break;
            }
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            w.Byte(CourseNo);
            w.Int(CourseStart);
            w.Bool(Pause);
            foreach (int s in Setup.Slots)
            {
                w.Float(TotalTime[s]);
                w.Float(LastTime[s]);
            }
        }

        public override void ReadFull(NetReader r)
        {
            int no = r.Byte();
            int st = r.Int();
            LoadCourse(Math.Min(no, Order.Length - 1), st);
            Pause = r.Bool();
            foreach (int s in Setup.Slots)
            {
                TotalTime[s] = r.Float();
                LastTime[s] = r.Float();
            }
        }

        private readonly int[] _botAt = new int[32];

        public override void BotThink(int slot, ref InputFrame f)
        {
            if (Pause || Tick < CourseStart + 20)
            {
                _botAt[slot] = 0;
                return;
            }
            ref GBall b = ref Balls[slot];
            if (b.State == 2 || b.Vel.Len > 0.3f)
            {
                _botAt[slot] = 0;
                return;
            }
            if (_botAt[slot] == 0)
            {
                _botAt[slot] = Tick + Dice.Range(25, 100 - Host.BotSkill * 20);
                return;
            }
            if (Tick < _botAt[slot]) return;
            _botAt[slot] = 0;

            // Mehrere Schläge im Kopf durchspielen und den besten nehmen
            float best = 1e9f, ba = 0, bp = 0.5f;
            int tries = 14 + Host.BotSkill * 8;
            float direct = MathF.Atan2(Hole.Y - b.Pos.Y, Hole.X - b.Pos.X);

            for (int i = 0; i < tries; i++)
            {
                float a = i == 0 ? direct : i < tries / 3 ? direct + Dice.Range(-0.25f, 0.25f) : Dice.Range(0f, Mx.Tau),
                    p = Dice.Range(0.12f, 1f);
                var t = b;
                t.Vel = V2.FromAngle(a) * ShotSpeed(p);
                float time = Tick * Proto.Dt;
                float score = -1;

                for (int k = 0; k < 260; k++)
                {
                    StepBall(ref t, time, out bool holed, out bool wet);
                    time += Proto.Dt;
                    if (holed)
                    {
                        score = 0;
                        break;
                    }
                    if (wet)
                    {
                        score = 60;
                        break;
                    }
                    if (t.Vel.SqrLen < 0.01f) break;
                }
                if (score < 0) score = DistAt(t.Pos);
                if (score < best)
                {
                    best = score;
                    ba = a;
                    bp = p;
                }
            }
            float err = 0.05f - Host.BotSkill * 0.016f;
            Shoot(slot, ba + Dice.Range(-err, err), bp * Dice.Range(1 - err, 1 + err));
        }

        public override bool Busy(int slot) => Balls[slot].State != 2;

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
            {
                sheet.Set(s, -TotalTime[s], $"{Secs(TotalTime[s])} · {N(TotalStrokes[s], "Schlag", "Schläge")}");
                if (Aces[s] > 0) sheet.Bonus(s, 3, "Hole-in-one!");
            }
        }
    }
}
