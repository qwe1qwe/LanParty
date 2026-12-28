using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Badewanne mit Schwimminseln. Jede trägt nur eine bestimmte Zahl Figuren – bei Überladung geht sie samt Fracht unter.</summary>
    public sealed class VollBesetzt : WalkGame
    {
        public sealed class Island
        {
            public V2 C;
            public float R;
            public int Cap;
            public byte Kind;
            public bool Sunk;
            public int On;
        }

        public enum Stage : byte { Rise, Count, Wave, Calm }

        public const int EvRound = 10, EvWave = 11, CueRound = 10, CueWave = 11, CueSink = 12, CueLost = 13, CueSafe = 14;
        public const float Top = 0.32f;
        public readonly BlockWorld World = new BlockWorld();
        public readonly List<Island> Islands = new List<Island>();
        public Stage State;
        public int StateEnd, RoundNo;
        public readonly int[] Lives = new int[32], Survived = new int[32];
        public int MaxLives;

        public override float HardLimit => 170f;

        protected override void Build()
        {
            int n = Setup.Count;
            World.HalfX = 9.5f + n * 0.36f;
            World.HalfZ = 6.2f + n * 0.22f;
            MaxLives = n <= 4 ? 3 : n <= 12 ? 2 : 1;
            Tune.Speed = 6.2f;
            Tune.Jump = 7.6f;
            Tune.DashCooldown = 55;
            Tune.Knock = 14.5f;

            foreach (int s in Setup.Slots) Lives[s] = MaxLives;
        }

        protected override void ServerStart()
        {
            for (int i = 0; i < Setup.Count; i++)
                Spawn(Setup.Slots[i], new V3(RingSpot(i, Setup.Count, MathF.Min(World.HalfZ - 1.5f, 1.5f + Setup.Count * 0.2f)), 0), 0);
            State = Stage.Calm;
            StateEnd = 30;
        }

        protected override float GroundAt(in V3 p, float maxY)
        {
            if (Top <= maxY)
                foreach (var i in Islands)
                    if (!i.Sunk && V2.SqrDist(p.Flat, i.C) < i.R * i.R) return Top;
            return 0f;
        }

        protected override void Walls(ref V3 p, ref V3 v) => World.Resolve(ref p, ref v, Tune.Radius, Tune.StepUp);
        protected override float SpeedAt(in V3 p) => p.Y < Top * 0.6f ? 0.8f : 1f;    // im Wasser watet man langsamer
        protected override byte ExtraOf(int slot) => (byte)Lives[slot];

        public int IslandAt(V2 p)
        {
            for (int i = 0; i < Islands.Count; i++)
                if (!Islands[i].Sunk && V2.SqrDist(p, Islands[i].C) < Islands[i].R * Islands[i].R) return i;
            return -1;
        }

        private void Census()
        {
            foreach (var i in Islands) i.On = 0;
            foreach (int s in Setup.Slots)
                if (Alive[s])
                {
                    int k = IslandAt(Bodies[s].Pos.Flat);
                    if (k >= 0) Islands[k].On++;
                }
        }

        protected override void OnServerTick()
        {
            if (Tick < StateEnd) return;
            int alive = AliveCount;
            switch (State)
            {
                case Stage.Calm:
                    if (alive <= 1 && Setup.Count > 1 || alive == 0 || RoundNo >= 14)
                    {
                        Finish();
                        return;
                    }
                    NewRound(alive);
                    break;
                case Stage.Count: Wave(); break;
                case Stage.Wave:
                    State = Stage.Calm;
                    StateEnd = Tick + 40;
                    Islands.Clear();
                    var w = Ev(EvRound);
                    w.Byte((byte)State);
                    w.Int(StateEnd);
                    w.Byte(RoundNo);
                    w.Byte(0);
                    Send(w);
                    break;
            }
        }

        private void NewRound(int alive)
        {
            RoundNo++;
            float share = MathF.Max(0.45f, 0.86f - RoundNo * 0.05f);
            int seats = Mx.Clamp((int)MathF.Round(alive * share), 1, Math.Max(1, alive - 1));
            Islands.Clear();
            var caps = new List<int>();
            int left = seats;
            int maxCap = Mx.Clamp(1 + alive / 3, 1, 7);
            while (left > 0)
            {
                int c = Math.Min(left, Dice.Range(1, maxCap + 1));
                caps.Add(c);
                left -= c;
                if (caps.Count >= 14)
                {
                    caps[0] += left;
                    left = 0;
                }
            }
            foreach (int c in caps)
            {
                float r = 0.95f + 0.52f * MathF.Sqrt(c);
                V2 p = V2.Zero;
                for (int t = 0; t < 80; t++)
                {
                    p = new V2(Dice.Range(-World.HalfX + r + 0.3f, World.HalfX - r - 0.3f),
                        Dice.Range(-World.HalfZ + r + 0.3f, World.HalfZ - r - 0.3f));
                    float gap = t < 50 ? 1.2f : 0.2f;
                    if (Islands.TrueForAll(i => V2.Dist(i.C, p) > i.R + r + gap)) break;
                }
                Islands.Add(new Island { C = p, R = r, Cap = c, Kind = (byte)Dice.Range(0, 5) });
            }
            State = Stage.Count;
            StateEnd = Tick + (int)(60 * MathF.Max(4.2f, 7.4f - RoundNo * 0.35f));
            WriteRound();
        }

        private void WriteRound()
        {
            var w = Ev(EvRound);
            WriteState(w);
            Send(w);
        }

        private void WriteState(NetWriter w)
        {
            w.Byte((byte)State);
            w.Int(StateEnd);
            w.Byte(RoundNo);
            w.Byte(Islands.Count);

            foreach (var i in Islands)
            {
                w.V2(i.C);
                w.Float(i.R);
                w.Byte(i.Cap);
                w.Byte(i.Kind);
                w.Bool(i.Sunk);
            }
        }

        private void ReadState(NetReader r)
        {
            State = (Stage)r.Byte();
            StateEnd = r.Int();
            RoundNo = r.Byte();
            int n = r.Byte();
            Islands.Clear();

            for (int i = 0; i < n; i++)
                Islands.Add(new Island { C = r.V2(), R = r.Float(), Cap = r.Byte(), Kind = r.Byte(), Sunk = r.Bool() });
        }

        private void Wave()
        {
            Census();
            State = Stage.Wave;
            StateEnd = Tick + 130;
            uint lost = 0;
            int sunk = 0;
            foreach (int s in Setup.Slots)
            {
                if (!Alive[s]) continue;
                int k = IslandAt(Bodies[s].Pos.Flat);
                if (k >= 0 && Islands[k].On <= Islands[k].Cap)
                {
                    Survived[s]++;
                    continue;
                }
                lost |= 1u << s;
            }
            for (int i = 0; i < Islands.Count; i++)
                if (Islands[i].On > Islands[i].Cap)
                {
                    Islands[i].Sunk = true;
                    sunk |= 1 << i;
                }
            var w = Ev(EvWave);
            w.UInt(lost);
            w.UShort(sunk);
            w.Int(StateEnd);
            Send(w);

            foreach (int s in Setup.Slots)
            {
                if ((lost & (1u << s)) == 0) continue;
                if (--Lives[s] <= 0) Eliminate(s);
                else
                {
                    ref Body b = ref Bodies[s];
                    b.StunT = 70;
                    b.Vel = new V3(b.Pos.Flat.Norm * -5f, 8f);
                    b.Flags = Body.Stun;
                }
            }
            if (AliveCount == 0) StateEnd = Tick + 60;
        }

        public override void OnEvent(int type, NetReader r)
        {
            if (type == EvRound)
            {
                ReadState(r);
                Cue(CueRound, -1, V3.Zero, (int)State);
            }
            else if (type == EvWave)
            {
                uint lost = r.UInt();
                int sunk = r.UShort();
                State = Stage.Wave;
                StateEnd = r.Int();

                Cue(CueWave);
                for (int i = 0; i < Islands.Count; i++)
                    if ((sunk & (1 << i)) != 0)
                    {
                        Islands[i].Sunk = true;
                        Cue(CueSink, -1, new V3(Islands[i].C, 0), i);
                    }
                foreach (int s in Setup.Slots)
                    if (Alive[s])
                    {
                        if ((lost & (1u << s)) != 0)
                        {
                            Lives[s]--;
                            Cue(CueLost, s, PosOf(s));
                        }
                        else
                        {
                            Survived[s]++;
                            Cue(CueSafe, s, PosOf(s));
                        }
                    }
            }
            else base.OnEvent(type, r);
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            WriteState(w);
            foreach (int s in Setup.Slots)
            {
                w.Byte(Math.Max(0, Lives[s]));
                w.Byte(Survived[s]);
            }
        }

        public override void ReadFull(NetReader r)
        {
            ReadState(r);
            foreach (int s in Setup.Slots)
            {
                Lives[s] = r.Byte();
                Survived[s] = r.Byte();
            }
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            base.ReadSnapshot(r, tick);
            foreach (int s in Setup.Slots)
                if (Alive[s]) Lives[s] = Tracks[s].Last.Extra;
        }

        private readonly int[] _goal = new int[32], _think = new int[32];

        public override void BotThink(int slot, ref InputFrame f)
        {
            ref Body b = ref Bodies[slot];
            f.Set(InputFrame.A, false);
            f.Set(InputFrame.B, false);

            if (State != Stage.Count || Islands.Count == 0)
            {
                Walk(ref f, b.Pos.Flat.Len > 3 ? -b.Pos.Flat.Norm * 0.5f : V2.Zero);
                _goal[slot] = -1;
                return;
            }
            float left = (StateEnd - Tick) * Proto.Dt;
            if (Tick >= _think[slot] || _goal[slot] < 0 || _goal[slot] >= Islands.Count)
            {
                _think[slot] = Tick + Dice.Range(12, 40 - Host.BotSkill * 8);
                Census();

                int here = IslandAt(b.Pos.Flat);
                float best = -1e9f;
                int pick = 0;

                for (int i = 0; i < Islands.Count; i++)
                {
                    var isl = Islands[i];
                    int on = isl.On - (here == i ? 1 : 0);
                    float d = MathF.Max(0, V2.Dist(isl.C, b.Pos.Flat) - isl.R);
                    float v = -d * 0.35f + (on < isl.Cap ? 4f + (isl.Cap - on) * 0.4f : -2.5f * (on - isl.Cap + 1))
                        + Dice.Range(0f, 2.4f - Host.BotSkill * 0.8f);
                    if (d / Tune.Speed > left) v -= 5f;
                    if (here == i) v += 1.2f;
                    if (v > best)
                    {
                        best = v;
                        pick = i;
                    }
                }
                _goal[slot] = pick;
            }
            var g = Islands[_goal[slot]];
            V2 to = g.C - b.Pos.Flat;
            bool onIt = to.Len < g.R * 0.75f;
            Walk(ref f, onIt ? to * 0.3f : to.Norm);
            if (onIt && g.On > g.Cap && b.DashCd == 0 && Dice.Chance(0.05f + Host.BotSkill * 0.05f))
                foreach (int o in Setup.Slots)
                    if (o != slot && Alive[o] && V2.Dist(Bodies[o].Pos.Flat, b.Pos.Flat) < 1.8f)
                    {
                        Walk(ref f, (Bodies[o].Pos.Flat - b.Pos.Flat).Norm);
                        f.Set(InputFrame.B, true);
                        break;
                    }
        }

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                sheet.Set(s, Alive[s] ? 1e6 + Lives[s] : OutTick[s] / 60 * 60, N(Survived[s], "Welle", "Wellen") + " überstanden");
            sheet.BonusForMax(Setup.Slots, s => Bumps[s], 3, 2, "Rempelkönig");
        }
    }
}
