using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    public struct Hen
    {
        public V2 Pos, Vel;
        public ushort T;
        public byte Held, Safe, Push;    // T: Schritte seit dem Start – daraus folgt die Kameraposition

        public void Write(NetWriter w)
        {
            w.V2(Pos);
            w.V2(Vel);
            w.UShort(T);
            w.Byte(Held);
            w.Byte(Safe);
            w.Byte(Push);
        }

        public static Hen Read(NetReader r) => new Hen
            {
                Pos = r.V2(), Vel = r.V2(), T = r.UShort(), Held = r.Byte(), Safe = r.Byte(), Push = r.Byte()
            };

        public static bool Same(Hen a, Hen b) => (a.Pos - b.Pos).SqrLen < 1e-4f && (a.Vel - b.Vel).SqrLen < 1e-2f && a.T == b.T;
    }

    /// <summary>Hühner flattern durch einen immer schnelleren Hindernislauf. Hindernisse töten nicht – sie schieben einen aus dem Bild.</summary>
    public sealed class Huehnerhaufen : Minigame
    {
        public struct Obstacle
        {
            public float X0, X1, Y0, Y1, Amp, Freq, Phase;
            public byte Kind;
        }    // Kind: 0 Heu/Turm, 1 hängend, 2 schwebend, 3 Windmühle

        public struct Corn
        {
            public V2 Pos;
            public bool Taken;
        }

        public const int EvOut = 10, EvCorn = 11, EvStomp = 12, EvLife = 13, CueOut = 1, CueCorn = 2, CueStomp = 3, CueLife = 4;
        public const float Rad = 0.55f, Ground = 1.3f, Ceil = 18f, View = 32f;
        public Obstacle[] Obstacles;
        public Corn[] Corns;
        public readonly Hen[] Hens = new Hen[32];
        public readonly bool[] Alive = new bool[32];
        public readonly int[] OutTick = new int[32], Lives = new int[32], Grains = new int[32], Stomps = new int[32];
        public int MaxLives;
        public readonly Track[] Tracks = new Track[32];
        public readonly Predictor<Hen> Mine;
        private readonly int[] _back = new int[32];

        public override float HardLimit => 110f;

        public Huehnerhaufen()
        {
            for (int i = 0; i < 32; i++) Tracks[i] = new Track { SnapDistance = 6 };
            Mine = new Predictor<Hen>(StepHen, h => new V3(h.Pos.X, h.Pos.Y, 0));
        }

        public static float CamSpeed(float t) => 6.4f + 0.13f * t;
        public static float CamX(float t) => 6.4f * t + 0.065f * t * t;

        protected override void Build()
        {
            int n = Setup.Count;
            MaxLives = n <= 5 ? 2 : 1;
            foreach (int s in Setup.Slots) Lives[s] = MaxLives;

            var o = new List<Obstacle>();
            var c = new List<Corn>();
            float x = 34f;
            float end = CamX(100f);
            int i = 0;
            float wide = Mx.Lerp(0f, 1.3f, n / 32f);

            while (x < end)
            {
                float hard = Mx.Clamp01(i / 38f);
                float gap = Mx.Lerp(7.4f, 4.3f, hard) + wide;
                float mid = Rng.Range(Ground + gap * 0.5f + 0.6f, Ceil - gap * 0.5f - 0.6f);
                float w = Rng.Range(1.5f, 2.8f);

                float amp = Rng.Chance(0.12f + hard * 0.5f) ? Rng.Range(0.8f, 1.4f + hard * 1.6f) : 0f, fr = Rng.Range(0.9f, 1.6f),
                    ph = Rng.Range(0f, 6f);
                int type = Rng.Range(0, 10);
                if (type < 6)
                {
                    o.Add(new Obstacle { X0 = x, X1 = x + w, Y0 = -6, Y1 = mid - gap / 2, Amp = amp, Freq = fr, Phase = ph });
                    o.Add(new Obstacle { X0 = x, X1 = x + w, Y0 = mid + gap / 2, Y1 = Ceil + 6, Amp = amp, Freq = fr, Phase = ph, Kind = 1 });
                }
                else if (type < 8)
                {
                    float y1 = Rng.Range(4.5f, 8f), h = Rng.Range(1.6f, 2.6f);
                    for (int k = 0; k < 2; k++)
                        o.Add(new Obstacle
                        {
                            X0 = x + k * 1.2f, X1 = x + k * 1.2f + w + 1f, Y0 = y1 + k * 7f - h / 2, Y1 = y1 + k * 7f + h / 2,
                            Amp = MathF.Max(amp, 1f), Freq = fr, Phase = ph + k * 2f, Kind = 2
                        });
                }
                else
                {
                    bool low = Rng.Chance(0.5f);
                    float h = Rng.Range(7f, 10.5f) - wide;
                    if (low) o.Add(new Obstacle { X0 = x, X1 = x + w + 2f, Y0 = -6, Y1 = h });
                    else o.Add(new Obstacle { X0 = x, X1 = x + w + 2f, Y0 = Ceil - h + 1f, Y1 = Ceil + 6, Kind = 1 });
                }
                if (Rng.Chance(0.6f))
                    for (int k = 0; k < 3; k++)
                        c.Add(new Corn { Pos = new V2(x + w + 3.4f + k * 1.1f, Mx.Clamp(mid + Rng.Range(-1f, 1f), 3f, 16f)) });
                x += w + Mx.Lerp(9.5f, 12.5f, hard) + Rng.Range(0f, 2.5f);
                i++;
            }
            Obstacles = o.ToArray();
            Corns = c.ToArray();
        }

        public static float Shift(in Obstacle o, float t) => o.Amp == 0 ? 0 : MathF.Sin(t * o.Freq + o.Phase) * o.Amp;

        public void StepHen(ref Hen h, in InputFrame f)
        {
            const float dt = Proto.Dt;
            h.T++;
            float t = h.T * dt;
            byte pressed = (byte)(f.Buttons & ~h.Held);
            h.Held = f.Buttons;
            if (h.Safe > 0) h.Safe--;

            float cam = CamX(t), cs = CamSpeed(t);
            bool ground = h.Pos.Y <= Ground + Rad + 0.02f;
            float rel = f.MoveX / 127f * 4.6f + (ground ? -2.2f : 0f) + (h.Push > 0 ? 4.5f : 0f);
            if (h.Push > 0) h.Push--;

            if (h.Pos.X > cam + View - 5f) rel = MathF.Min(rel, -1f);
            h.Vel.X = Mx.Approach(h.Vel.X, cs + rel, 34f * dt);
            if ((pressed & InputFrame.A) != 0) h.Vel.Y = 8.3f;
            h.Vel.Y = MathF.Max(h.Vel.Y - 23f * dt, -15f);
            h.Pos += h.Vel * dt;

            if (h.Pos.Y < Ground + Rad)
            {
                h.Pos.Y = Ground + Rad;
                if (h.Vel.Y < 0) h.Vel.Y = 0;
            }
            if (h.Pos.Y > Ceil - Rad)
            {
                h.Pos.Y = Ceil - Rad;
                if (h.Vel.Y > 0) h.Vel.Y = -1f;
            }
            if (h.Safe > 0) return;
            for (int i = 0; i < Obstacles.Length; i++)
            {
                ref Obstacle o = ref Obstacles[i];
                if (o.X1 < h.Pos.X - 2f) continue;
                if (o.X0 > h.Pos.X + 2f)
                {
                    if (o.X0 > h.Pos.X + 8f) break;
                    continue;
                }

                float s = Shift(o, t);
                float cx = Mx.Clamp(h.Pos.X, o.X0, o.X1), cy = Mx.Clamp(h.Pos.Y, o.Y0 + s, o.Y1 + s);
                V2 d = h.Pos - new V2(cx, cy);
                float l2 = d.SqrLen;
                if (l2 >= Rad * Rad) continue;

                V2 nn;
                float depth;
                if (l2 > 1e-8f)
                {
                    float l = MathF.Sqrt(l2);
                    nn = d / l;
                    depth = Rad - l;
                }
                else
                {
                    float a = h.Pos.X - o.X0, b = o.X1 - h.Pos.X, c = h.Pos.Y - (o.Y0 + s), e = o.Y1 + s - h.Pos.Y;
                    float m = MathF.Min(MathF.Min(a, b), MathF.Min(c, e));
                    nn = m == a ? new V2(-1, 0) : m == b ? new V2(1, 0) : m == c ? new V2(0, -1) : new V2(0, 1);
                    depth = m + Rad;
                }
                h.Pos += nn * depth;
                float into = V2.Dot(h.Vel, nn);
                if (into < 0) h.Vel -= nn * (into * 1.15f);
            }
        }

        protected override void ServerStart()
        {
            for (int i = 0; i < Setup.Count; i++)
            {
                int s = Setup.Slots[i];
                Hens[s] = new Hen { Pos = new V2(6f + (i % 8) * 1.7f, 5f + (i / 8) * 2.4f + (i % 2) * 0.9f), Vel = new V2(6.4f, 0), Safe = 60 };
                Alive[s] = true;
            }
        }

        public override void OnInput(int slot, in InputFrame f)
        {
            if (!Alive[slot] || Tick < 0 || _back[slot] > 0) return;
            ref Hen h = ref Hens[slot];
            if (h.T > Tick + 12) return;
            StepHen(ref h, f);
        }

        public override void ServerTick()
        {
            float cam = CamX(Time);
            var sl = Setup.Slots;
            for (int i = 0; i < sl.Length; i++)
                for (int j = i + 1; j < sl.Length; j++)
                {
                    int a = sl[i], b = sl[j];
                    if (!Alive[a] || !Alive[b] || _back[a] > 0 || _back[b] > 0) continue;
                    ref Hen A = ref Hens[a];
                    ref Hen B = ref Hens[b];
                    if (A.Safe > 0 || B.Safe > 0) continue;

                    V2 d = B.Pos - A.Pos;
                    float l2 = d.SqrLen;
                    if (l2 >= 4 * Rad * Rad) continue;
                    float l = MathF.Sqrt(l2);
                    V2 n = l > 1e-4f ? d / l : V2.Up;
                    float pen = 2 * Rad - l;
                    A.Pos -= n * (pen * 0.5f);
                    B.Pos += n * (pen * 0.5f);

                    if (MathF.Abs(n.Y) > 0.72f)
                    {
                        int up = n.Y > 0 ? b : a, dn = n.Y > 0 ? a : b;
                        if (Hens[up].Vel.Y - Hens[dn].Vel.Y < -1.5f)
                        {
                            Hens[up].Vel.Y = 9.5f;
                            Hens[dn].Vel.Y = -11f;
                            Stomps[up]++;
                            var w = Ev(EvStomp);
                            w.Byte(up);
                            w.Byte(dn);
                            Send(w);
                        }
                    }
                    else
                    {
                        float rv = V2.Dot(B.Vel - A.Vel, n);
                        if (rv < 0)
                        {
                            float imp = rv * 0.9f;
                            A.Vel += n * imp;
                            B.Vel -= n * imp;
                        }
                        A.Vel -= n * 1.6f;
                        B.Vel += n * 1.6f;
                    }
                }
            int alive = 0;
            foreach (int s in sl)
            {
                if (!Alive[s]) continue;
                ref Hen h = ref Hens[s];
                if (_back[s] > 0)
                {
                    if (Tick >= _back[s])
                    {
                        _back[s] = 0;
                        h = new Hen { Pos = new V2(cam + 11f, 14f), Vel = new V2(CamSpeed(Time), 0), T = (ushort)Tick, Safe = 110 };
                    }
                    alive++;
                    continue;
                }
                for (int k = 0; k < Corns.Length; k++)
                {
                    if (Corns[k].Taken) continue;
                    float dx = Corns[k].Pos.X - h.Pos.X;
                    if (dx > 2f) break;
                    if (dx < -2f || V2.SqrDist(Corns[k].Pos, h.Pos) > 1.1f) continue;

                    Corns[k].Taken = true;
                    Grains[s]++;
                    h.Push = 26;
                    var w = Ev(EvCorn);
                    w.UShort(k);
                    w.Byte(s);
                    Send(w);
                }
                if (h.Pos.X < cam - 1.3f)
                {
                    if (--Lives[s] > 0)
                    {
                        _back[s] = Tick + 80;
                        var w = Ev(EvLife);
                        w.Byte(s);
                        w.Byte(Lives[s]);
                        Send(w);
                    }
                    else
                    {
                        Alive[s] = false;
                        OutTick[s] = Tick;
                        var w = Ev(EvOut);
                        w.Byte(s);
                        w.Float(h.Pos.Y);
                        Send(w);
                        continue;
                    }
                }
                alive++;
            }
            if (alive == 0 || alive == 1 && Setup.Count > 1 || Time > 85f) Finish();
        }

        public override void WriteSnapshot(NetWriter w)
        {
            uint m = 0;
            foreach (int s in Setup.Slots)
                if (Alive[s] && _back[s] == 0) m |= 1u << s;
            int bx = (int)CamX(Time) - 8;
            w.UInt(m);
            w.Int(bx);

            foreach (int s in Setup.Slots)
                if ((m & (1u << s)) != 0)
                {
                    ref Hen h = ref Hens[s];
                    w.Q16(h.Pos.X, bx, bx + 60);
                    w.Q16(h.Pos.Y, 0, 20);
                    w.Q8(h.Vel.Y, -16, 12);
                    w.Byte((h.Safe > 0 ? 1 : 0) | (h.Push > 0 ? 2 : 0) | (Lives[s] << 4));
                }
        }

        public readonly bool[] Shown = new bool[32];
        public readonly float[] VelY = new float[32];

        public override void ReadSnapshot(NetReader r, int tick)
        {
            uint m = r.UInt();
            int bx = r.Int();
            foreach (int s in Setup.Slots)
            {
                bool on = (m & (1u << s)) != 0;
                if (on && !Shown[s]) Tracks[s].Clear();
                Shown[s] = on;
                if (!on) continue;
                var p = new V3(r.Q16(bx, bx + 60), r.Q16(0, 20), 0);
                VelY[s] = r.Q8(-16, 12);
                byte f = r.Byte();
                Lives[s] = f >> 4;
                Alive[s] = true;
                Tracks[s].Add(tick, new Pose { Pos = p, Flags = f });
            }
        }

        public override void WriteOwn(NetWriter w, int slot)
        {
            bool on = Has(slot) && Alive[slot] && _back[slot] == 0;
            w.Bool(on);
            if (on) Hens[slot].Write(w);
        }

        public override void ReadOwn(NetReader r, int tick, ushort ack)
        {
            if (!r.Bool())
            {
                Mine.Stop();
                return;
            }
            Mine.Correct(Hen.Read(r), ack, Hen.Same);
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvOut:
                    {
                        int s = r.Byte();
                        float y = r.Float();
                        Alive[s % 32] = false;
                        OutTick[s % 32] = Tick;
                        if (s == LocalSlot) Mine.Stop();
                        Cue(CueOut, s, new V3(0, y, 0));
                        break;
                    }
                case EvLife:
                    {
                        int s = r.Byte();
                        Lives[s % 32] = r.Byte();
                        Cue(CueLife, s, Tracks[s % 32].Last.Pos);
                        break;
                    }
                case EvCorn:
                    {
                        int k = r.UShort();
                        int s = r.Byte();
                        if (k < Corns.Length)
                        {
                            Corns[k].Taken = true;
                            Cue(CueCorn, s, new V3(Corns[k].Pos.X, Corns[k].Pos.Y, 0));
                        }
                        Grains[s % 32]++;
                        break;
                    }
                case EvStomp:
                    {
                        int a = r.Byte(), b = r.Byte();
                        Stomps[a % 32]++;
                        Cue(CueStomp, a, Tracks[a % 32].Last.Pos, 0, b);
                        break;
                    }
            }
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            w.UShort(Corns.Length);
            foreach (var c in Corns) w.Bool(c.Taken);
            uint m = 0;
            foreach (int s in Setup.Slots)
                if (Alive[s]) m |= 1u << s;
            w.UInt(m);
            foreach (int s in Setup.Slots)
            {
                w.UShort(OutTick[s]);
                w.UShort(Grains[s]);
            }
        }

        public override void ReadFull(NetReader r)
        {
            int n = r.UShort();
            for (int i = 0; i < n; i++)
            {
                bool t = r.Bool();
                if (i < Corns.Length) Corns[i].Taken = t;
            }
            uint m = r.UInt();
            foreach (int s in Setup.Slots) Alive[s] = (m & (1u << s)) != 0;
            foreach (int s in Setup.Slots)
            {
                OutTick[s] = r.UShort();
                Grains[s] = r.UShort();
            }
        }

        private readonly float[] _aim = new float[32];
        private readonly int[] _think = new int[32];

        public override void BotThink(int slot, ref InputFrame f)
        {
            if (!Alive[slot]) return;
            ref Hen h = ref Hens[slot];
            if (Tick >= _think[slot])
            {
                _think[slot] = Tick + Dice.Range(4, 13 - Host.BotSkill * 3);
                float lo = Ground + 1f, hi = Ceil - 1f, near = 1e9f;
                float t = h.T * Proto.Dt;

                foreach (var o in Obstacles)
                {
                    if (o.X1 < h.Pos.X - 0.8f) continue;
                    if (o.X0 > h.Pos.X + 11f) break;
                    near = MathF.Min(near, o.X0);
                }
                foreach (var o in Obstacles)
                {
                    if (o.X1 < h.Pos.X - 0.8f) continue;
                    if (o.X0 > near + 3.6f) break;
                    float s = Shift(o, t + MathF.Max(0, o.X0 - h.Pos.X) / MathF.Max(4f, h.Vel.X));

                    if (o.Kind == 1) hi = MathF.Min(hi, o.Y0 + s);
                    else if (o.Kind == 0) lo = MathF.Max(lo, o.Y1 + s);
                    else
                    {
                        float c = (o.Y0 + o.Y1) * 0.5f + s;
                        if (h.Pos.Y > c) lo = MathF.Max(lo, o.Y1 + s);
                        else hi = MathF.Min(hi, o.Y0 + s);
                    }
                }
                _aim[slot] = Mx.Lerp(lo, hi, 0.36f) + Dice.Range(-1.3f, 1.3f) * (1.2f - Host.BotSkill * 0.4f);
            }
            float cam = CamX(h.T * Proto.Dt);
            bool flap = h.Pos.Y < _aim[slot] && h.Vel.Y < 1.5f;
            f.Set(InputFrame.A, flap && !f.Has(InputFrame.A));
            f.SetMove(new V2(h.Pos.X < cam + 15f ? 1f : h.Pos.X > cam + 21f ? -0.6f : 0f, 0));
        }

        public override bool Busy(int slot) => Alive[slot];

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                sheet.Set(s, Alive[s] ? 1e6 + Lives[s] + Grains[s] * 0.01 : OutTick[s],
                    Alive[s] ? "Letztes Huhn im Bild" : $"{CamX(OutTick[s] * Proto.Dt):0} m geflattert");
            sheet.BonusForMax(Setup.Slots, s => Grains[s], 4, 2, "Maiskönig");
        }
    }
}
