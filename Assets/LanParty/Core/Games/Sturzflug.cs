using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    public struct Faller
    {
        public V2 Pos, Vel;
        public float Alt, Fall;
        public byte Mode;
        public byte Dizzy, Held;
        public ushort T;
        public float OpenAlt;    // Mode: 0 Fall, 1 Schirm, 2 gelandet, 3 Platsch

        public void Write(NetWriter w)
        {
            w.V2(Pos);
            w.V2(Vel);
            w.Float(Alt);
            w.Float(Fall);
            w.Byte(Mode);
            w.Byte(Dizzy);
            w.Byte(Held);
            w.UShort(T);
            w.Float(OpenAlt);
        }

        public static Faller Read(NetReader r) => new Faller
            {
                Pos = r.V2(), Vel = r.V2(), Alt = r.Float(), Fall = r.Float(), Mode = r.Byte(), Dizzy = r.Byte(), Held = r.Byte(),
                T = r.UShort(),
                OpenAlt = r.Float()
            };

        public static bool Same(Faller a, Faller b) =>
            (a.Pos - b.Pos).SqrLen < 1e-4f && MathF.Abs(a.Alt - b.Alt) < 1e-2f && (a.Vel - b.Vel).SqrLen < 1e-2f && a.Mode == b.Mode
                && a.Dizzy == b.Dizzy;
    }

    /// <summary>Fallschirmsprung mit Blick nach unten: Ringe treffen, Ballons ausweichen und die Reißleine so spät wie möglich ziehen.</summary>
    public sealed class Sturzflug : Minigame
    {
        public struct Ring
        {
            public V2 C;
            public float Alt, R;
            public bool Gold;
            public int Taken;
        }

        public struct Drifter
        {
            public V2 C;
            public float Alt, R;
            public byte Kind;
            public float Sway;
        }    // 0 Heißluftballon, 1 Vogelschwarm, 2 Wolke (harmlos)

        public const int EvRing = 10, EvHit = 11, EvOpen = 12, EvLand = 13, EvJump = 14, CueRing = 1, CueHit = 2, CueOpen = 3, CueLand = 4,
            CueJump = 5;

        public const float StartAlt = 1150f, FallSpeed = 38f, DiveSpeed = 58f, ChuteMax = 260f, SafeAlt = 26f, Rad = 0.9f;
        public const int Jumps = 2, JumpTicks = 60 * 40;

        public float Radius;
        public Ring[] Rings;
        public Drifter[] Drifters;
        public int JumpNo, JumpStart;
        public bool Pause;
        private int _next;
        public readonly Faller[] F = new Faller[32];
        public readonly int[] Points = new int[32], RingCount = new int[32];
        public readonly float[] BestOpen = new float[32];
        private readonly int[] _ringAt = new int[32];
        public readonly Track[] Tracks = new Track[32];
        public readonly Predictor<Faller> Mine;

        public override float HardLimit => 110f;

        public Sturzflug()
        {
            for (int i = 0; i < 32; i++) Tracks[i] = new Track { SnapDistance = 40 };
            Mine = new Predictor<Faller>(StepFaller, f => new V3(f.Pos.X, f.Alt, f.Pos.Y));
        }

        protected override void Build()
        {
            Radius = 17f + Setup.Count * 0.5f;
            MakeCourse(0);
        }

        private void MakeCourse(int jump)
        {
            var r = new Rng(Setup.Seed * 17 + jump * 101);
            var rings = new List<Ring>();
            var dr = new List<Drifter>();
            V2 at = r.InCircle(Radius * 0.4f);

            for (float a = StartAlt - 90f; a > ChuteMax + 40f; a -= 44f)
            {
                at += r.InCircle(Radius * 0.75f);
                if (at.Len > Radius * 0.78f) at = at.Norm * (Radius * 0.78f);
                bool gold = r.Chance(0.2f);

                rings.Add(new Ring { C = at, Alt = a, R = gold ? 2.3f : 3.5f, Gold = gold });
                int extra = 1 + Setup.Count / 9;
                for (int i = 0; i < extra; i++)
                {
                    V2 c = V2.Zero;
                    for (int t = 0; t < 12; t++)
                    {
                        c = r.InCircle(Radius * 0.88f);
                        if (rings.TrueForAll(q => q.Alt != a || V2.Dist(q.C, c) > 8f)) break;
                    }
                    bool g2 = r.Chance(0.12f);
                    rings.Add(new Ring { C = c, Alt = a, R = g2 ? 2.3f : 3.5f, Gold = g2 });
                }
                int n = 1 + Setup.Count / 10;
                for (int i = 0; i < n; i++)
                    dr.Add(new Drifter
                    {
                        C = r.InCircle(Radius), Alt = a - 22f, R = r.Range(2.6f, 3.8f), Kind = (byte)(r.Chance(0.6f) ? 0 : 1),
                        Sway = r.Range(0f, 6f)
                    });
                if (r.Chance(0.75f))
                    dr.Add(new Drifter { C = r.InCircle(Radius * 1.3f), Alt = a - 10f, R = r.Range(6f, 12f), Kind = 2 });
            }
            Rings = rings.ToArray();
            Drifters = dr.ToArray();
        }

        public static V2 DrifterPos(in Drifter d, float t) =>
            d.Kind == 1 ? d.C + V2.FromAngle(t * 0.8f + d.Sway) * 5f : d.C + new V2(MathF.Sin(t * 0.5f + d.Sway) * 1.5f, 0);

        protected override void ServerStart()
        {
            Place(0);
        }

        private void Place(int start)
        {
            JumpStart = start;
            for (int i = 0; i < Setup.Count; i++)
            {
                int s = Setup.Slots[i];
                int ring = i < 8 ? 0 : i < 20 ? 1 : 2;
                int inRing = ring == 0 ? Math.Min(8, Setup.Count) : ring == 1 ? 12 : 12;
                F[s] = new Faller { Pos = V2.FromHeading(i * Mx.Tau / inRing + ring) * (4f + ring * 3.6f), Alt = StartAlt, Fall = 6f };
                _ringAt[s] = 0;
            }
        }

        public void StepFaller(ref Faller f, in InputFrame i)
        {
            const float dt = Proto.Dt;
            f.T++;
            byte pressed = (byte)(i.Buttons & ~f.Held);
            f.Held = i.Buttons;
            if (f.Mode >= 2)
            {
                f.Vel = V2.Zero;
                return;
            }

            V2 move = i.Move;
            if (f.Dizzy > 0)
            {
                f.Dizzy--;
                move *= 0.15f;
            }
            if (f.Mode == 0)
            {
                bool dive = i.Has(InputFrame.B);
                f.Fall = Mx.Approach(f.Fall, dive ? DiveSpeed : FallSpeed, 34f * dt);
                f.Vel = Mx.Approach(f.Vel, move * (dive ? 11f : 15.5f), 42f * dt);

                if ((pressed & InputFrame.A) != 0 && f.Alt < ChuteMax)
                {
                    f.Mode = 1;
                    f.OpenAlt = f.Alt;
                }
            }
            else
            {
                f.Fall = Mx.Approach(f.Fall, 7.5f, 95f * dt);
                f.Vel = Mx.Approach(f.Vel, move * 7f, 14f * dt);
            }
            f.Pos += f.Vel * dt;
            f.Alt -= f.Fall * dt;
            float l = f.Pos.Len;
            if (l > Radius)
            {
                V2 n = f.Pos / l;
                f.Pos = n * Radius;
                float o = V2.Dot(f.Vel, n);
                if (o > 0) f.Vel -= n * o;
            }

            if (f.Alt <= 0)
            {
                f.Alt = 0;
                f.Mode = (byte)(f.Mode == 1 && f.Fall < 21f ? 2 : 3);
                f.Vel = V2.Zero;
            }
        }

        /// <summary>Bonus für spätes Öffnen: 0 in 260 m Höhe, 12 kurz vor dem Boden.</summary>
        public static int ChuteBonus(float alt) => (int)MathF.Round(12f * MathF.Pow(1f - Mx.Clamp01((alt - SafeAlt) / (ChuteMax - SafeAlt)), 2.2f));
        public static int LandBonus(float dist) => dist < 1.6f ? 5 : dist < 4f ? 3 : dist < 7f ? 1 : 0;

        public override void OnInput(int slot, in InputFrame i)
        {
            if (!Has(slot) || Pause || Tick < JumpStart) return;
            ref Faller f = ref F[slot];
            if (f.Mode >= 2) return;
            byte was = f.Mode;
            float from = f.Alt;
            StepFaller(ref f, i);

            while (_ringAt[slot] < Rings.Length && Rings[_ringAt[slot]].Alt >= f.Alt)
            {
                int k = _ringAt[slot]++;
                ref Ring r = ref Rings[k];
                if (r.Alt > from + 0.01f || V2.Dist(f.Pos, r.C) > r.R + 0.35f) continue;

                int pts = (r.Gold ? 3 : 1) + (r.Taken == 0 && Setup.Count > 1 ? 1 : 0);
                r.Taken++;
                Points[slot] += pts;
                RingCount[slot]++;
                var w = Ev(EvRing);
                w.UShort(k);
                w.Byte(slot);
                w.Byte(pts);
                Send(w);
            }
            if (f.Mode == 0 && f.Dizzy == 0)
                foreach (var d in Drifters)
                {
                    if (d.Kind == 2 || MathF.Abs(d.Alt - f.Alt) > d.R + 0.8f) continue;
                    V2 q = f.Pos - DrifterPos(d, Time);
                    if (q.Len > d.R + 0.5f) continue;
                    f.Dizzy = 55;
                    f.Vel = q.Norm * 14f;
                    f.Fall = 14f;
                    Points[slot] = Math.Max(0, Points[slot] - 1);
                    var w = Ev(EvHit);
                    w.Byte(slot);
                    w.Byte(d.Kind);
                    Send(w);
                    break;
                }
            if (was == 0 && f.Mode == 1)
            {
                var w = Ev(EvOpen);
                w.Byte(slot);
                w.Float(f.OpenAlt);
                Send(w);
            }
            if (f.Mode >= 2)
            {
                int pts = 0;
                if (f.Mode == 2)
                {
                    pts = ChuteBonus(f.OpenAlt) + LandBonus(f.Pos.Len);
                    if (BestOpen[slot] == 0 || f.OpenAlt < BestOpen[slot]) BestOpen[slot] = f.OpenAlt;
                }
                else pts = -5;

                Points[slot] = Math.Max(0, Points[slot] + pts);
                var w = Ev(EvLand);
                w.Byte(slot);
                w.Bool(f.Mode == 2);
                w.Float(f.OpenAlt);
                w.SByte(pts);
                w.UShort(Points[slot]);
                Send(w);
            }
        }

        public override void ServerTick()
        {
            if (Pause)
            {
                if (Tick < _next) return;
                if (JumpNo + 1 >= Jumps)
                {
                    Finish();
                    return;
                }
                JumpNo++;
                MakeCourse(JumpNo);
                Place(Tick + 90);
                Pause = false;
                var w = Ev(EvJump);
                w.Byte(JumpNo);
                w.Int(JumpStart);
                Send(w);
                return;
            }
            var sl = Setup.Slots;
            bool open = false;
            for (int i = 0; i < sl.Length; i++)
            {
                ref Faller a = ref F[sl[i]];
                if (a.Mode < 2 && (Host.IsOnline(sl[i]) || Host.IsBot(sl[i]))) open = true;
                if (a.Mode != 0) continue;

                for (int j = i + 1; j < sl.Length; j++)
                {
                    ref Faller b = ref F[sl[j]];
                    if (b.Mode != 0 || MathF.Abs(a.Alt - b.Alt) > 1.6f) continue;
                    V2 d = b.Pos - a.Pos;
                    float l = d.Len;
                    if (l >= Rad * 2) continue;
                    V2 n = l > 1e-3f ? d / l : V2.Right;
                    a.Pos -= n * ((Rad * 2 - l) * 0.5f);
                    b.Pos += n * ((Rad * 2 - l) * 0.5f);
                    float rv = V2.Dot(b.Vel - a.Vel, n);
                    if (rv < 0)
                    {
                        a.Vel += n * (rv * 1.1f);
                        b.Vel -= n * (rv * 1.1f);
                    }
                }
            }
            if (!open || Tick > JumpStart + JumpTicks)
            {
                Pause = true;
                _next = Tick + 150;
            }
        }

        public override void WriteSnapshot(NetWriter w)
        {
            foreach (int s in Setup.Slots)
            {
                ref Faller f = ref F[s];
                w.Q16(f.Pos.X, -40, 40);
                w.Q16(f.Pos.Y, -40, 40);
                w.Q16(f.Alt, -10, 1300);
                w.Byte(f.Mode | (f.Dizzy > 0 ? 4 : 0) | (f.Fall > FallSpeed + 6 ? 8 : 0));
            }
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            foreach (int s in Setup.Slots)
            {
                var p = new Pose { Pos = new V3(r.Q16(-40, 40), 0, r.Q16(-40, 40)) };
                p.Pos.Y = r.Q16(-10, 1300);
                p.Flags = r.Byte();
                Tracks[s].Add(tick, p);
            }
        }

        public override void WriteOwn(NetWriter w, int slot)
        {
            bool on = Has(slot) && !Pause;
            w.Bool(on);
            if (on)
            {
                w.Bool(Tick < JumpStart);
                F[slot].Write(w);
            }
        }

        public override void ReadOwn(NetReader r, int tick, ushort ack)
        {
            if (!r.Bool())
            {
                Mine.Stop();
                return;
            }
            bool wait = r.Bool();
            var f = Faller.Read(r);
            if (wait) Mine.Reset(f, (ushort)(ack + 1));
            else Mine.Correct(f, ack, Faller.Same);
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvRing:
                    {
                        int k = r.UShort();
                        int s = r.Byte(), pts = r.Byte();
                        Points[s % 32] += pts;
                        RingCount[s % 32]++;
                        if (k < Rings.Length)
                        {
                            Rings[k].Taken++;
                            Cue(CueRing, s, new V3(Rings[k].C.X, Rings[k].Alt, Rings[k].C.Y), pts, k);
                        }
                        break;
                    }
                case EvHit:
                    {
                        int s = r.Byte(), k = r.Byte();
                        Points[s % 32] = Math.Max(0, Points[s % 32] - 1);
                        Cue(CueHit, s, Tracks[s % 32].Last.Pos, k);
                        break;
                    }
                case EvOpen:
                    {
                        int s = r.Byte();
                        float a = r.Float();
                        Cue(CueOpen, s, Tracks[s % 32].Last.Pos, a);
                        break;
                    }
                case EvLand:
                    {
                        int s = r.Byte();
                        bool ok = r.Bool();
                        float a = r.Float();
                        int pts = r.SByte();
                        Points[s % 32] = r.UShort();
                        if (ok && (BestOpen[s % 32] == 0 || a < BestOpen[s % 32])) BestOpen[s % 32] = a;
                        Cue(CueLand, s, Tracks[s % 32].Last.Pos, pts, ok ? 1 : 0);
                        break;
                    }
                case EvJump:
                    JumpNo = r.Byte();
                    JumpStart = r.Int();
                    MakeCourse(JumpNo);
                    foreach (var t in Tracks) t.Clear();
                    Cue(CueJump, -1, V3.Zero, JumpNo);
                    break;
            }
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            w.Byte(JumpNo);
            w.Int(JumpStart);
            foreach (int s in Setup.Slots) w.UShort(Points[s]);
        }

        public override void ReadFull(NetReader r)
        {
            JumpNo = r.Byte();
            JumpStart = r.Int();
            MakeCourse(JumpNo);
            foreach (int s in Setup.Slots) Points[s] = r.UShort();
        }

        private readonly float[] _open = new float[32];
        private readonly V2[] _off = new V2[32];
        private readonly int[] _openJump = new int[32];

        public override void BotThink(int slot, ref InputFrame f)
        {
            ref Faller me = ref F[slot];
            if (me.Mode >= 2) return;
            if (_openJump[slot] != JumpNo + 1)
            {
                _openJump[slot] = JumpNo + 1;
                float g = 0;
                for (int i = 0; i < 3; i++) g += Dice.Float();
                _open[slot] = MathF.Max(16f, SafeAlt + 12f + g * (62f - Host.BotSkill * 15f) - 14f);
            }

            if (Dice.Chance(0.02f)) _off[slot] = Dice.InCircle(4.2f - Host.BotSkill * 1.2f);
            V2 goal = V2.Zero;
            float bd = 1e9f;

            if (me.Mode == 0)
                foreach (var r in Rings)
                {
                    if (r.Alt > me.Alt - 6f || r.Alt < me.Alt - 60f) continue;
                    float d = V2.Dist(r.C, me.Pos) - (r.Gold ? 5f : 0f);
                    if (d < bd)
                    {
                        bd = d;
                        goal = r.C + _off[slot];
                    }
                }
            V2 to = goal - me.Pos - me.Vel * 0.18f;
            V2 mv = to.Len < 0.6f ? V2.Zero : to.ClampLen(4f) / 4f;
            if (me.Mode == 0)
                foreach (var d in Drifters)
                    if (d.Kind != 2 && d.Alt < me.Alt && d.Alt > me.Alt - 34f)
                    {
                        V2 q = me.Pos - DrifterPos(d, Time);
                        if (q.Len < d.R + 2.2f) mv = q.Norm;
                    }
            f.SetMove(mv);
            f.Set(InputFrame.A, me.Mode == 0 && me.Alt < _open[slot] && !f.Has(InputFrame.A));
            f.Set(InputFrame.B, me.Mode == 0 && bd < 1.5f && Dice.Chance(0.5f));
        }

        public override bool Busy(int slot) => F[slot].Mode < 2;    // 2 gelandet, 3 aufgeschlagen

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                sheet.Set(s, Points[s], $"{N(Points[s], "Punkt", "Punkte")} · {N(RingCount[s], "Ring", "Ringe")}");
            sheet.BonusForMax(Setup.Slots, s => BestOpen[s] > 0 ? 1000f - BestOpen[s] : 0f, 1, 2, "Eiserne Nerven", 1);
        }
    }
}
