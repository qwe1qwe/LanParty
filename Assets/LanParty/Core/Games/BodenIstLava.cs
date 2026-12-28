using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>2,5D-Kletterei durchs Kinderzimmer: Die Lava steigt, Möbel bröckeln, und schubsen ist ausdrücklich erlaubt.</summary>
    public sealed class BodenIstLava : WalkGame
    {
        public enum Kind : byte { Shelf, Crumble, Cushion, Ice }

        public struct Platform
        {
            public float X, Y, Half;
            public Kind Kind;
        }

        public struct Candy
        {
            public V2 Pos;
            public bool Taken;
        }

        public const int EvCrumble = 10, EvCandy = 11, EvLife = 12, CueCrumble = 10, CueCandy = 11, CueLife = 12, CueBounce = 13;
        public const float RowGap = 2.6f, Duration = 80f;
        public const int CrumbleTicks = 34, CrumbleBack = 230, Rows = 104;

        public float HX;
        public Platform[] Platforms;
        public int[] RowStart;
        public int[] CrumbleAt;
        public Candy[] Candies;
        public float Lava = -7f;
        public readonly Track LavaTrack = new Track { SnapDistance = 100 };
        public readonly int[] Lives = new int[32], Sweets = new int[32];
        public readonly float[] BestY = new float[32];
        public int MaxLives;

        public override float HardLimit => 100f;
        protected override float NetMinY => -16f;
        protected override float NetMaxY => 300f;

        protected override void Build()
        {
            int n = Setup.Count;
            HX = 8.5f + n * 0.26f;
            MaxLives = n <= 5 ? 2 : 1;

            Tune.Speed = 8.2f;
            Tune.Accel = 80f;
            Tune.Friction = 70f;
            Tune.AirAccel = 46f;
            Tune.Jump = 14.2f;
            Tune.Gravity = 32f;
            Tune.Turn = 40f;

            Tune.DashSpeed = 17f;
            Tune.DashTicks = 8;
            Tune.DashCooldown = 70;
            Tune.Knock = 12f;
            Tune.KnockLift = 5f;
            Tune.KnockStun = 14;

            foreach (int s in Setup.Slots) Lives[s] = MaxLives;
            var l = new List<Platform>();
            var c = new List<Candy>();
            RowStart = new int[Rows + 1];

            l.Add(new Platform { X = 0, Y = 0, Half = HX, Kind = Kind.Shelf });
            for (int row = 1; row < Rows; row++)
            {
                RowStart[row] = l.Count;
                float y = row * RowGap + Rng.Range(-0.2f, 0.2f);
                float hard = Mx.Clamp01(row / 60f);

                int k = Math.Max(2, (int)MathF.Round(HX * 2 / Mx.Lerp(6.2f, 8.0f, hard)));
                float cell = HX * 2 / k;
                int skip = k > 3 && Rng.Chance(0.35f + hard * 0.3f) ? Rng.Range(0, k) : -1;

                for (int i = 0; i < k; i++)
                {
                    if (i == skip) continue;
                    float half = Rng.Range(1.15f, 2.2f) * Mx.Lerp(1f, 0.72f, hard);
                    float x = -HX + (i + 0.5f) * cell + Rng.Range(-0.5f, 0.5f) * MathF.Max(0, cell - half * 2);

                    float r = Rng.Float();
                    var kind = row < 3 ? Kind.Shelf
                        : r < 0.13f + hard * 0.25f ? Kind.Crumble
                        : r < 0.24f + hard * 0.28f ? Kind.Cushion
                        : r < 0.34f + hard * 0.36f ? Kind.Ice
                        : Kind.Shelf;
                    l.Add(new Platform { X = x, Y = y, Half = kind == Kind.Cushion ? MathF.Max(1.1f, half * 0.8f) : half, Kind = kind });
                    if (Rng.Chance(0.16f))
                        c.Add(new Candy { Pos = new V2(x + Rng.Range(-half, half) * 0.6f, y + 1.1f) });
                }
            }
            RowStart[Rows] = l.Count;
            RowStart[0] = 0;
            Platforms = l.ToArray();
            CrumbleAt = new int[Platforms.Length];
            Candies = c.ToArray();
        }

        public bool Gone(int i)
        {
            int c = CrumbleAt[i];
            return c != 0 && Tick - c >= CrumbleTicks && Tick - c < CrumbleBack;
        }

        public int PlatformAt(in V3 p, float maxY)
        {
            int row = Mx.Clamp((int)MathF.Floor((maxY + 0.3f) / RowGap), 0, Rows - 1);
            for (int r = row; r >= Math.Max(0, row - 2); r--)
                for (int i = RowStart[r]; i < RowStart[r + 1]; i++)
                {
                    ref Platform q = ref Platforms[i];
                    if (q.Y <= maxY && MathF.Abs(p.X - q.X) < q.Half + 0.22f && !Gone(i) && q.Y > p.Y - RowGap * 2.5f)
                        return i;
                }
            return -1;
        }

        protected override float GroundAt(in V3 p, float maxY)
        {
            int i = PlatformAt(p, maxY);
            return i < 0 ? NoGround : Platforms[i].Y;
        }

        protected override float GripAt(in V3 p)
        {
            int i = PlatformAt(p, p.Y + 0.05f);
            return i >= 0 && Platforms[i].Kind == Kind.Ice ? 0.12f : 1f;
        }

        protected override void Walls(ref V3 p, ref V3 v)
        {
            p.Z = 0;
            v.Z = 0;
            float m = HX - Tune.Radius;
            if (p.X > m)
            {
                p.X = m;
                if (v.X > 0) v.X = 0;
            }
            else if (p.X < -m)
            {
                p.X = -m;
                if (v.X < 0) v.X = 0;
            }
        }

        protected override void ServerStart()
        {
            var order = (int[])Setup.Slots.Clone();
            Dice.Shuffle(order);
            for (int i = 0; i < order.Length; i++)
                Spawn(order[i], new V3(Mx.Lerp(-HX + 1, HX - 1, order.Length == 1 ? 0.5f : i / (float)(order.Length - 1)), 0, 0),
                    i % 2 == 0 ? Mx.Pi / 2 : -Mx.Pi / 2);
        }

        /// <summary>Kissen katapultieren: läuft im gemeinsamen Schritt, damit die Vorhersage stimmt.</summary>
        protected override void AfterBody(ref Body b, in InputFrame f)
        {
            if (!b.OnGround) return;
            int i = PlatformAt(b.Pos, b.Pos.Y + 0.05f);
            if (i >= 0 && Platforms[i].Kind == Kind.Cushion && MathF.Abs(Platforms[i].Y - b.Pos.Y) < 0.05f)
            {
                b.Vel.Y = 19.5f;
                b.Flags &= unchecked((byte)~Body.Ground);
                b.Coyote = 0;
            }
        }

        public override void OnInput(int slot, in InputFrame f)
        {
            var g = f;
            g.MoveY = 0;
            base.OnInput(slot, g);
        }

        protected override void OnServerTick()
        {
            float top = 0;
            int alive = 0;
            foreach (int s in Setup.Slots)
                if (Alive[s])
                {
                    alive++;
                    top = MathF.Max(top, Bodies[s].Pos.Y);
                    BestY[s] = MathF.Max(BestY[s], Bodies[s].Pos.Y);
                }
            float speed = 0.8f + 2.3f * Mx.Clamp01(Time / 64f);
            if (Time < 3f) speed = 0.5f;
            if (top - Lava > 21f) speed += (top - Lava - 21f) * 0.28f;

            Lava += speed * Proto.Dt;
            foreach (int s in Setup.Slots)
            {
                if (!Alive[s]) continue;
                ref Body b = ref Bodies[s];
                if (b.OnGround)
                {
                    int i = PlatformAt(b.Pos, b.Pos.Y + 0.05f);
                    if (i >= 0 && Platforms[i].Kind == Kind.Crumble && (CrumbleAt[i] == 0 || Tick - CrumbleAt[i] >= CrumbleBack))
                    {
                        CrumbleAt[i] = Tick;
                        var w = Ev(EvCrumble);
                        w.UShort(i);
                        w.Int(Tick);
                        Send(w);
                    }
                }
                for (int k = 0; k < Candies.Length; k++)
                {
                    if (Candies[k].Taken) continue;
                    V2 d = Candies[k].Pos - new V2(b.Pos.X, b.Pos.Y + 0.7f);
                    if (MathF.Abs(d.Y) > 1.1f || MathF.Abs(d.X) > 0.8f) continue;

                    Candies[k].Taken = true;
                    Sweets[s]++;
                    var w = Ev(EvCandy);
                    w.UShort(k);
                    w.Byte(s);
                    Send(w);
                }
                if (b.Pos.Y + 0.25f > Lava) continue;
                if (--Lives[s] <= 0)
                {
                    Eliminate(s);
                    continue;
                }
                int row = Mx.Clamp((int)((Lava + 8.5f) / RowGap), 1, Rows - 1), pick = RowStart[row];
                for (int i = RowStart[row]; i < RowStart[row + 1]; i++)
                    if (Platforms[i].Kind == Kind.Shelf) pick = i;

                PutBack(s, new V3(Platforms[pick].X, Platforms[pick].Y + 0.5f, 0), b.Yaw);
                var e = Ev(EvLife);
                e.Byte(s);
                e.Byte(Lives[s]);
                Send(e);
            }
            if (alive == 0 || (alive == 1 && Setup.Count > 1) || Time > Duration) Finish();
        }

        protected override byte ExtraOf(int slot) => (byte)Lives[slot];

        public override void WriteSnapshot(NetWriter w)
        {
            base.WriteSnapshot(w);
            w.Float(Lava);
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            base.ReadSnapshot(r, tick);
            Lava = r.Float();
            LavaTrack.Add(tick, new Pose { Pos = new V3(0, Lava, 0) });
            foreach (int s in Setup.Slots)
                if (Alive[s]) Lives[s] = Tracks[s].Last.Extra;
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvCrumble:
                    {
                        int i = r.UShort();
                        int t = r.Int();
                        if (i < CrumbleAt.Length)
                        {
                            CrumbleAt[i] = t;
                            Cue(CueCrumble, -1, new V3(Platforms[i].X, Platforms[i].Y, 0), i);
                        }
                        break;
                    }
                case EvCandy:
                    {
                        int k = r.UShort();
                        int s = r.Byte();
                        if (k < Candies.Length)
                        {
                            Candies[k].Taken = true;
                            Cue(CueCandy, s, new V3(Candies[k].Pos.X, Candies[k].Pos.Y, 0));
                        }
                        Sweets[s % 32]++;
                        break;
                    }
                case EvLife:
                    {
                        int s = r.Byte();
                        Lives[s % 32] = r.Byte();
                        Cue(CueLife, s, PosOf(s));
                        break;
                    }
                default: base.OnEvent(type, r); break;
            }
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            w.UShort(CrumbleAt.Length);
            foreach (int c in CrumbleAt) w.UShort(c);
            w.UShort(Candies.Length);
            foreach (var c in Candies) w.Bool(c.Taken);
        }

        public override void ReadFull(NetReader r)
        {
            int n = r.UShort();
            for (int i = 0; i < n; i++)
            {
                int c = r.UShort();
                if (i < CrumbleAt.Length) CrumbleAt[i] = c;
            }
            n = r.UShort();
            for (int i = 0; i < n; i++)
            {
                bool t = r.Bool();
                if (i < Candies.Length) Candies[i].Taken = t;
            }
        }

        private readonly int[] _goal = new int[32], _think = new int[32], _wait = new int[32];

        public override void BotThink(int slot, ref InputFrame f)
        {
            ref Body b = ref Bodies[slot];
            f.Set(InputFrame.B, false);
            int row = Mx.Clamp((int)MathF.Round(b.Pos.Y / RowGap), 0, Rows - 2);
            if (b.OnGround && Tick >= _think[slot])
            {
                _think[slot] = Tick + Dice.Range(30, 70);
                int best = -1;
                float bs = 1e9f;

                for (int i = RowStart[row + 1]; i < RowStart[row + 2]; i++)
                {
                    float d = MathF.Abs(Platforms[i].X - b.Pos.X);
                    float v = d + (Platforms[i].Kind == Kind.Crumble ? 1.5f : 0f) + (Gone(i) ? 50 : 0) + Dice.Range(0f, 3f - Host.BotSkill);
                    if (v < bs)
                    {
                        bs = v;
                        best = i;
                    }
                }
                _goal[slot] = best;
                _wait[slot] = Tick + Dice.Range(0, 16 - Host.BotSkill * 6);
            }
            if (_goal[slot] <= 0 || _goal[slot] >= Platforms.Length)
            {
                f.SetMove(V2.Zero);
                return;
            }
            var g = Platforms[_goal[slot]];
            float dx = g.X - b.Pos.X;
            bool under = MathF.Abs(dx) < g.Half + 3.2f;

            f.SetMove(new V2(MathF.Abs(dx) < g.Half * 0.4f ? 0 : MathF.Sign(dx), 0));
            f.SetAim(dx > 0 ? Mx.Pi / 2 : -Mx.Pi / 2);
            bool jump = b.OnGround ? under && Tick >= _wait[slot] && !f.Has(InputFrame.A) : b.Vel.Y > 0 && b.Pos.Y < g.Y + 0.4f;
            f.Set(InputFrame.A, jump);
            if (b.OnGround && MathF.Abs(b.Pos.Y - g.Y) < 0.2f) _think[slot] = Math.Min(_think[slot], Tick);
            if (Dice.Chance(0.004f + Host.BotSkill * 0.003f)) f.Set(InputFrame.B, true);
        }

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                sheet.Set(s, Alive[s] ? 1e6 + Lives[s] * 1000 + BestY[s] : OutTick[s] + BestY[s] * 0.001, $"{BestY[s]:0} m hoch");
            sheet.BonusForMax(Setup.Slots, s => Sweets[s], 3, 2, "Naschkatze");
        }
    }
}
