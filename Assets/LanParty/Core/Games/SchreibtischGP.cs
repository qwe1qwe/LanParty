using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Rundkurs als abgetastete Mittellinie.</summary>
    public sealed class RaceTrack
    {
        public V2[] P, Dir;    // Mittellinie und Fahrtrichtung
        public float[] Half;    // halbe Fahrbahnbreite
        public float Step;    // Abstand der Stützpunkte

        public int N => P.Length;

        public string Name;

        private static readonly (string, float[])[] Layouts =
        {
            ("Kabelkanal", new float[]
            {
                -46, -20, -20, -30, 14, -30, 38, -24, 48, -6, 34, 8, 12, 2, -4, 10, 6, 24, 30, 26, 40, 38, 18, 44, -14, 40, -30, 26, -22, 8, -40,
                2, -54, -6
            }),
            ("Mauspad-Ring", new float[]
            {
                -40, -28, -8, -34, 24, -32, 50, -22, 52, 2, 30, 6, 22, 20, 40, 34, 20, 44, -6, 34, -12, 16, -30, 14, -36, 32, -54, 30, -58, 6,
                -52, -14
            }),
            ("Kaffeefleck", new float[]
            {
                -50, -24, -26, -34, -2, -24, 16, -34, 42, -32, 54, -12, 40, 0, 50, 18, 36, 34, 12, 30, 4, 12, -12, 10, -18, 28, -38, 38, -56, 24,
                -46, 6, -58, -8
            })
        };

        public static RaceTrack Make(Rng rng, int players)
        {
            var (name, raw) = Layouts[rng.Range(0, Layouts.Length)];
            bool mirror = rng.Chance(0.5f), reverse = rng.Chance(0.5f);
            int n = raw.Length / 2;
            var c = new V2[n];
            for (int i = 0; i < n; i++)
            {
                int k = reverse ? n - 1 - i : i;
                c[i] = new V2(raw[k * 2] * (mirror ? -1 : 1), raw[k * 2 + 1]) * 1.12f;
            }
            var fine = new List<V2>();
            for (int i = 0; i < n; i++)
                for (int s = 0; s < 40; s++)
                    fine.Add(Catmull(c[(i + n - 1) % n], c[i], c[(i + 1) % n], c[(i + 2) % n], s / 40f));
            float len = 0;
            for (int i = 0; i < fine.Count; i++) len += V2.Dist(fine[i], fine[(i + 1) % fine.Count]);
            int N = (int)(len / 1.5f);
            var t = new RaceTrack { Name = name, Step = len / N, P = new V2[N], Dir = new V2[N], Half = new float[N] };
            float acc = 0;
            int f = 0;
            for (int i = 0; i < N; i++)
            {
                float want = i * t.Step;
                while (true)
                {
                    float d = V2.Dist(fine[f % fine.Count], fine[(f + 1) % fine.Count]);
                    if (acc + d >= want || f > fine.Count * 2)
                    {
                        t.P[i] = V2.Lerp(fine[f % fine.Count], fine[(f + 1) % fine.Count], d < 1e-5f ? 0 : (want - acc) / d);
                        break;
                    }
                    acc += d;
                    f++;
                }
            }
            float half = 4.6f + players * 0.05f;
            for (int i = 0; i < N; i++)
            {
                t.Dir[i] = (t.P[(i + 1) % N] - t.P[(i + N - 1) % N]).Norm;
                t.Half[i] = half;
            }
            return t;
        }

        private static V2 Catmull(V2 a, V2 b, V2 c, V2 d, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3) * 0.5f;
        }

        public int Wrap(int i)
        {
            i %= N;
            return i < 0 ? i + N : i;
        }

        /// <summary>Nächster Stützpunkt, gesucht in der Umgebung von from.</summary>
        public int Nearest(V2 p, int from, int span = 8)
        {
            int best = from;
            float bd = 1e9f;
            for (int k = -span; k <= span; k++)
            {
                int i = Wrap(from + k);
                float d = V2.SqrDist(p, P[i]);
                if (d < bd)
                {
                    bd = d;
                    best = i;
                }
            }
            return best;
        }

        public float Side(V2 p, int seg) => V2.Cross(p - P[seg], Dir[seg]);    // >0 = rechts der Mittellinie
        public V2 At(int seg, float side) => P[Wrap(seg)] - Dir[Wrap(seg)].Perp * side;
    }

    public struct Car
    {
        public V2 Pos, Vel;
        public float Yaw;
        public short Seg;
        public int Prog;    // Prog: gefahrene Stützpunkte seit Start
        public short Boost, Spin, Hop, HitCd;
        public float Charge;
        public bool Drift;
        public byte Held;

        public void Write(NetWriter w)
        {
            w.V2(Pos);
            w.V2(Vel);
            w.Float(Yaw);
            w.Short(Seg);
            w.Int(Prog);
            w.Short(Boost);
            w.Short(Spin);
            w.Short(Hop);
            w.Short(HitCd);
            w.Float(Charge);
            w.Bool(Drift);
            w.Byte(Held);
        }

        public static Car Read(NetReader r) => new Car
            {
                Pos = r.V2(), Vel = r.V2(), Yaw = r.Float(), Seg = r.Short(), Prog = r.Int(), Boost = r.Short(), Spin = r.Short(),
                Hop = r.Short(),
                HitCd = r.Short(), Charge = r.Float(), Drift = r.Bool(), Held = r.Byte()
            };

        public static bool Same(Car a, Car b) =>
            (a.Pos - b.Pos).SqrLen < 1e-4f && (a.Vel - b.Vel).SqrLen < 1e-2f && MathF.Abs(Mx.Wrap(a.Yaw - b.Yaw)) < 1e-3f && a.Boost == b.Boost
                && a.Spin == b.Spin;
    }

    /// <summary>Miniautos rasen über den LAN-Tisch: Driften lädt Turbo, Überraschungstüten bringen Espresso, Marmelade oder die Hupe.</summary>
    public sealed class SchreibtischGP : Minigame
    {
        public enum Item : byte { None, Espresso, Jam, Horn }

        public struct Puddle
        {
            public byte Id;
            public V2 Pos;
            public int Born;
        }

        public const int EvItem = 10, EvUse = 11, EvPuddleGone = 12, EvLap = 13, EvFinish = 14, EvSpin = 15, EvBox = 16;
        public const int CueItem = 1, CueUse = 2, CueLap = 3, CueFinish = 4, CueSpin = 5, CueBox = 6;
        public const int Laps = 3;
        public const float CarR = 0.95f, MaxSpeed = 25f;

        public RaceTrack Track;
        public readonly Car[] Cars = new Car[32];
        public readonly int[] FinishTick = new int[32], LapStart = new int[32], BestLap = new int[32], Lap = new int[32];
        public readonly Item[] Holding = new Item[32];
        public readonly int[] Progress = new int[32];

        public struct Pad
        {
            public int Seg;
            public float Side;
        }

        public readonly List<Pad> Pads = new List<Pad>(), Boxes = new List<Pad>();
        public readonly int[] BoxBack = new int[64];
        public readonly List<Puddle> Puddles = new List<Puddle>();
        public readonly Track[] Tracks = new Track[32];
        public readonly Predictor<Car> Mine;
        private byte _puddleId;
        private int _firstFinish;

        public override float HardLimit => 150f;

        public SchreibtischGP()
        {
            for (int i = 0; i < 32; i++) Tracks[i] = new Track { SnapDistance = 8 };
            Mine = new Predictor<Car>(StepCar, c => new V3(c.Pos, 0));
        }

        protected override void Build()
        {
            Track = RaceTrack.Make(Rng, Setup.Count);
            int pads = 5;
            for (int i = 0; i < pads; i++)
                Pads.Add(new Pad { Seg = (int)((i + 0.55f) * Track.N / pads) + Rng.Range(-8, 9), Side = Rng.Range(-2.6f, 2.6f) });
            int rows = 4;
            for (int i = 0; i < rows; i++)
            {
                int seg = (int)((i + 0.2f) * Track.N / rows) + 10;
                for (int k = -2; k <= 2; k++) Boxes.Add(new Pad { Seg = Track.Wrap(seg), Side = k * 1.75f });
            }
            // Startaufstellung: Viererreihen hinter der Linie, Reihenfolge ausgelost
            var order = (int[])Setup.Slots.Clone();
            Rng.Shuffle(order);
            for (int i = 0; i < order.Length; i++)
            {
                int seg = -3 - (i / 4) * 2;
                float side = (i % 4 - 1.5f) * 2.25f;
                int w = Track.Wrap(seg);

                Cars[order[i]] = new Car { Pos = Track.At(seg, side), Yaw = Track.Dir[w].Heading, Seg = (short)w, Prog = seg };
                Progress[order[i]] = seg;
            }
        }

        public bool Done(int slot) => FinishTick[slot] > 0;

        /// <summary>Ein Fahrschritt. Knopf A = Driften, B = Item (nur Server).</summary>
        public void StepCar(ref Car c, in InputFrame f)
        {
            const float dt = Proto.Dt;
            float gas = f.MoveY / 127f, steer = f.MoveX / 127f;
            bool drift = f.Has(InputFrame.A);
            if (c.Prog >= Laps * Track.N)
            {
                gas = 0.25f;
                steer = 0;
                drift = false;
            }    // nach dem Ziel ausrollen
            if (c.HitCd > 0) c.HitCd--;
            if (c.Hop > 0) c.Hop--;
            V2 fwd = V2.FromHeading(c.Yaw), right = new V2(fwd.Y, -fwd.X);
            float vf = V2.Dot(c.Vel, fwd), vs = V2.Dot(c.Vel, right);
            bool boost = c.Boost > 0;
            if (boost) c.Boost--;
            if (c.Spin > 0)
            {
                c.Spin--;
                c.Yaw += 15f * dt;
                c.Vel *= 1f - 2.4f * dt;
                c.Drift = false;
                c.Charge = 0;
            }
            else
            {
                float max = MaxSpeed * (boost ? 1.42f : 1f);
                if (gas > 0 || boost)
                    vf = vf < max
                        ? MathF.Min(max, vf + (boost ? 46f : 21f * gas * (1.15f - vf / (max * 1.05f)) + 3f) * dt)
                        : Mx.Approach(vf, max, 16f * dt);
                else if (gas < 0) vf = MathF.Max(-8f, vf - (vf > 0 ? 38f : 14f) * -gas * dt);
                else vf = Mx.Approach(vf, 0, 7f * dt);
                bool canDrift = drift && vf > 10f && MathF.Abs(steer) > 0.15f;
                if (drift && !c.Drift && canDrift)
                {
                    c.Drift = true;
                    c.Hop = 10;
                }
                else if (c.Drift && (!drift || vf < 8f))
                {
                    c.Drift = false;
                    if (c.Charge > 0.55f)
                        c.Boost = (short)Math.Max(c.Boost, (int)(24 + 46 * MathF.Min(c.Charge, 1.6f)));
                    c.Charge = 0;
                }
                if (c.Drift) c.Charge += MathF.Abs(steer) * dt;
                float k = Mx.Clamp(vf / 9f, -1f, 1f) * (1f - 0.28f * Mx.Clamp01((vf - 14f) / 16f));
                c.Yaw = Mx.Wrap(c.Yaw + steer * (c.Drift ? 3.15f : 2.35f) * k * dt);
                vs *= MathF.Exp(-(c.Drift ? 2.6f : 9.5f) * dt);
                fwd = V2.FromHeading(c.Yaw);
                right = new V2(fwd.Y, -fwd.X);
                c.Vel = fwd * vf + right * vs;
            }
            c.Pos += c.Vel * dt;
            // Fahrbahnrand
            int seg = Track.Nearest(c.Pos, c.Seg, 6);
            int delta = seg - c.Seg;
            if (delta > Track.N / 2) delta -= Track.N;
            else if (delta < -Track.N / 2) delta += Track.N;
            c.Prog += delta;
            c.Seg = (short)seg;
            float side = Track.Side(c.Pos, seg), lim = Track.Half[seg] - CarR * 0.75f;
            if (MathF.Abs(side) > lim)
            {
                V2 n = -Track.Dir[seg].Perp * MathF.Sign(side);    // zeigt nach außen
                c.Pos -= n * (MathF.Abs(side) - lim);
                float o = V2.Dot(c.Vel, n);
                if (o > 0) c.Vel -= n * (o * 1.35f);
                c.Vel *= 1f - 1.3f * dt;
                // sanft in Fahrtrichtung drehen, damit man nicht an der Bande klebt
                float want = Track.Dir[seg].Heading;
                if (MathF.Abs(Mx.AngleDelta(c.Yaw, want)) < 1.3f) c.Yaw = Mx.ApproachAngle(c.Yaw, want, 1.5f * dt);
            }
            foreach (var p in Pads)
            {
                int ps = Track.Wrap(p.Seg);
                int ds = Math.Abs(seg - ps);
                if (ds > 2) continue;

                if (MathF.Abs(side - p.Side) < 1.6f) c.Boost = (short)Math.Max((int)c.Boost, 42);
            }
        }

        public override void OnInput(int slot, in InputFrame f)
        {
            if (!Has(slot)) return;
            ref Car c = ref Cars[slot];
            byte pressed = (byte)(f.Buttons & ~c.Held);
            c.Held = f.Buttons;

            StepCar(ref c, f);
            if (Done(slot)) return;
            Progress[slot] = c.Prog;
            int lap = c.Prog < 0 ? 0 : c.Prog / Track.N;
            if (lap > Lap[slot])
            {
                int t = Tick - LapStart[slot];
                Lap[slot] = lap;
                LapStart[slot] = Tick;
                if (BestLap[slot] == 0 || t < BestLap[slot]) BestLap[slot] = t;

                if (lap >= Laps)
                {
                    FinishTick[slot] = Math.Max(1, Tick);
                    if (_firstFinish == 0) _firstFinish = Tick;

                    var e = Ev(EvFinish);
                    e.Byte(slot);
                    e.Int(Tick);
                    Send(e);
                }
                else
                {
                    var e = Ev(EvLap);
                    e.Byte(slot);
                    e.Byte(lap);
                    e.Int(t);
                    Send(e);
                }
            }
            if ((pressed & InputFrame.B) != 0 && Holding[slot] != Item.None) Use(slot);
        }

        private void Use(int slot)
        {
            var it = Holding[slot];
            Holding[slot] = Item.None;
            ref Car c = ref Cars[slot];

            var w = Ev(EvUse);
            w.Byte(slot);
            w.Byte((byte)it);
            w.V2(c.Pos);

            switch (it)
            {
                case Item.Espresso: c.Boost = 110; w.Byte(0); break;
                case Item.Jam:
                    var p = new Puddle { Id = _puddleId++, Pos = c.Pos - V2.FromHeading(c.Yaw) * 2.6f, Born = Tick };
                    Puddles.Add(p);
                    w.Byte(p.Id);
                    w.V2(p.Pos);

                    if (Puddles.Count > 40)
                    {
                        var g = Ev2(EvPuddleGone);
                        g.Byte(Puddles[0].Id);
                        Send(g);
                        Puddles.RemoveAt(0);
                    }
                    break;
                case Item.Horn:
                    w.Byte(0);
                    foreach (int o in Setup.Slots)
                    {
                        if (o == slot || Done(o)) continue;
                        V2 d = Cars[o].Pos - c.Pos;
                        float l = d.Len;
                        if (l > 9f) continue;

                        Cars[o].Vel += d.Norm * (17f * (1.2f - l / 9f));
                        if (l < 5.5f) Spin(o);
                    }
                    break;
            }
            Send(w);
        }

        private readonly NetWriter _ev2 = new NetWriter(16);

        private NetWriter Ev2(int t)
        {
            _ev2.Reset();
            _ev2.Byte(t);
            return _ev2;
        }

        private void Spin(int slot)
        {
            ref Car c = ref Cars[slot];
            if (c.Spin > 0 || c.HitCd > 0) return;

            c.Spin = 46;
            c.HitCd = 130;
            c.Boost = 0;
            var w = Ev2(EvSpin);
            w.Byte(slot);
            Send(w);
        }

        public override void ServerTick()
        {
            var sl = Setup.Slots;
            for (int i = 0; i < sl.Length; i++)
                for (int j = i + 1; j < sl.Length; j++)
                {
                    ref Car a = ref Cars[sl[i]];
                    ref Car b = ref Cars[sl[j]];
                    if (Done(sl[i]) || Done(sl[j])) continue;

                    V2 d = b.Pos - a.Pos;
                    float l2 = d.SqrLen;
                    if (l2 > 4 * CarR * CarR) continue;

                    float l = MathF.Sqrt(l2);
                    V2 n = l > 1e-3f ? d / l : V2.Right;
                    float pen = 2 * CarR - l;

                    a.Pos -= n * (pen * 0.5f);
                    b.Pos += n * (pen * 0.5f);
                    float rel = V2.Dot(b.Vel - a.Vel, n);
                    if (rel < 0)
                    {
                        float imp = rel * 0.8f;
                        a.Vel += n * imp;
                        b.Vel -= n * imp;
                    }
                }
            foreach (int s in sl)
            {
                if (Done(s)) continue;
                ref Car c = ref Cars[s];
                for (int i = Puddles.Count - 1; i >= 0; i--)
                    if (Tick - Puddles[i].Born > 25 && V2.SqrDist(Puddles[i].Pos, c.Pos) < 2.4f && c.HitCd == 0)
                    {
                        Spin(s);
                        var g = Ev(EvPuddleGone);
                        g.Byte(Puddles[i].Id);
                        Send(g);
                        Puddles.RemoveAt(i);
                        break;
                    }
                if (Holding[s] == Item.None)
                    for (int i = 0; i < Boxes.Count; i++)
                        if (Tick >= BoxBack[i] && V2.SqrDist(Track.At(Boxes[i].Seg, Boxes[i].Side), c.Pos) < 1.9f)
                        {
                            BoxBack[i] = Tick + 150;
                            float r = Dice.Float();
                            Holding[s] = r < 0.42f ? Item.Espresso : r < 0.78f ? Item.Jam : Item.Horn;

                            var w = Ev(EvBox);
                            w.Byte(i);
                            w.Int(BoxBack[i]);
                            w.Byte(s);
                            w.Byte((byte)Holding[s]);
                            Send(w);
                            break;
                        }
            }
            int open = 0;
            foreach (int s in sl)
                if (!Done(s)) open++;
            if (open == 0 || (_firstFinish > 0 && Tick > _firstFinish + 60 * 18) || Time > 125f) Finish();
        }

        /// <summary>Aktuelle Platzierung (1 = vorn).</summary>
        public int PlaceOf(int slot)
        {
            int p = 1;
            foreach (int o in Setup.Slots)
            {
                if (o == slot) continue;
                if (Done(o) ? !Done(slot) || FinishTick[o] < FinishTick[slot] : !Done(slot) && Progress[o] > Progress[slot])
                    p++;
            }
            return p;
        }

        public override void WriteSnapshot(NetWriter w)
        {
            foreach (int s in Setup.Slots)
            {
                ref Car c = ref Cars[s];
                w.Q16(c.Pos.X, -80, 80);
                w.Q16(c.Pos.Y, -80, 80);
                w.Angle8(c.Yaw);
                w.Short(c.Prog);

                w.Byte((c.Drift ? 1 : 0) | (c.Boost > 0 ? 2 : 0) | (c.Spin > 0 ? 4 : 0) | (c.Hop > 0 ? 8 : 0) | ((int)Holding[s] << 4));
            }
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            foreach (int s in Setup.Slots)
            {
                var p = new Pose { Pos = new V3(r.Q16(-80, 80), 0, r.Q16(-80, 80)), Yaw = r.Angle8() };
                Progress[s] = r.Short();
                p.Flags = r.Byte();

                Holding[s] = (Item)((p.Flags >> 4) & 3);
                Tracks[s].Add(tick, p);
            }
        }

        public override void WriteOwn(NetWriter w, int slot)
        {
            bool on = Has(slot);
            w.Bool(on);
            if (on) Cars[slot].Write(w);
        }

        public override void ReadOwn(NetReader r, int tick, ushort ack)
        {
            if (!r.Bool())
            {
                Mine.Stop();
                return;
            }
            Mine.Correct(Car.Read(r), ack, Car.Same);
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvBox:
                    {
                        int i = r.Byte();
                        int back = r.Int();
                        int s = r.Byte();
                        var k = (Item)r.Byte();
                        if (i < Boxes.Count)
                        {
                            BoxBack[i] = back;
                            Cue(CueBox, s, new V3(Track.At(Boxes[i].Seg, Boxes[i].Side), 0), i, (int)k);
                        }
                        Holding[s % 32] = k;
                        break;
                    }
                case EvUse:
                    {
                        int s = r.Byte();
                        var it = (Item)r.Byte();
                        var at = r.V2();
                        byte id = r.Byte();

                        if (it == Item.Jam) Puddles.Add(new Puddle { Id = id, Pos = r.V2(), Born = Tick });
                        Holding[s % 32] = Item.None;
                        Cue(CueUse, s, new V3(at, 0), (int)it);
                        break;
                    }
                case EvPuddleGone:
                    {
                        byte id = r.Byte();
                        Puddles.RemoveAll(p => p.Id == id);
                        break;
                    }
                case EvLap:
                    {
                        int s = r.Byte();
                        int lap = r.Byte();
                        int t = r.Int();
                        Lap[s % 32] = lap;
                        if (BestLap[s % 32] == 0 || t < BestLap[s % 32]) BestLap[s % 32] = t;
                        Cue(CueLap, s, V3.Zero, t);
                        break;
                    }
                case EvFinish:
                    {
                        int s = r.Byte();
                        FinishTick[s % 32] = r.Int();
                        Lap[s % 32] = Laps;
                        Cue(CueFinish, s, Tracks[s % 32].Last.Pos);
                        break;
                    }
                case EvSpin:
                    {
                        int s = r.Byte();
                        Cue(CueSpin, s, Tracks[s % 32].Last.Pos);
                        break;
                    }
            }
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            w.Byte(Puddles.Count);
            foreach (var p in Puddles)
            {
                w.Byte(p.Id);
                w.V2(p.Pos);
            }
            for (int i = 0; i < Boxes.Count; i++) w.Int(BoxBack[i]);
            foreach (int s in Setup.Slots)
            {
                w.Int(FinishTick[s]);
                w.Byte(Lap[s]);
            }
        }

        public override void ReadFull(NetReader r)
        {
            Puddles.Clear();
            int n = r.Byte();
            for (int i = 0; i < n; i++) Puddles.Add(new Puddle { Id = r.Byte(), Pos = r.V2() });

            for (int i = 0; i < Boxes.Count; i++) BoxBack[i] = r.Int();
            foreach (int s in Setup.Slots)
            {
                FinishTick[s] = r.Int();
                Lap[s] = r.Byte();
            }
        }

        private readonly float[] _lane = new float[32];
        private readonly int[] _laneAt = new int[32];

        public override void BotThink(int slot, ref InputFrame f)
        {
            ref Car c = ref Cars[slot];
            if (Tick >= _laneAt[slot])
            {
                _laneAt[slot] = Tick + Dice.Range(40, 140);
                _lane[slot] = Dice.Range(-2.8f, 2.8f);
            }
            int look = 5 + (int)(c.Vel.Len * 0.24f);
            V2 goal = Track.At(c.Seg + look, _lane[slot]);
            float d = Mx.AngleDelta(c.Yaw, (goal - c.Pos).Heading);
            float far = MathF.Abs(Mx.AngleDelta(Track.Dir[c.Seg].Heading, Track.Dir[Track.Wrap(c.Seg + look + 8)].Heading));
            float skill = 0.86f + Host.BotSkill * 0.06f + (slot % 5) * 0.012f;
            float gas = c.Vel.Len > MaxSpeed * skill * (far > 1.1f ? 0.82f : 1f) ? 0f : 1f;
            f.SetMove(V2.Zero);
            f.MoveX = (sbyte)(Mx.Clamp(d * 2.4f, -1f, 1f) * 127f);
            f.MoveY = (sbyte)(gas * 127f);

            f.Set(InputFrame.A, Host.BotSkill > 0 && far > 0.9f && MathF.Abs(d) > 0.25f);
            bool use = Holding[slot] != Item.None && Dice.Chance(0.012f);
            f.Set(InputFrame.B, use);
        }

        public override bool Busy(int slot) => !Done(slot);

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                if (Done(s)) sheet.Set(s, 1e7 - FinishTick[s], Secs(FinishTick[s] * Proto.Dt));
                else sheet.Set(s, Progress[s], $"Runde {Math.Min(Laps, Lap[s] + 1)} von {Laps}");
            sheet.BonusForMax(Setup.Slots, s => BestLap[s] > 0 ? 100000 - BestLap[s] : 0, 1, 2, "Schnellste Runde", 1);
        }
    }
}
