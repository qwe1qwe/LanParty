using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Glühende Kartoffeln per Berührung loswerden, bevor sie platzen.</summary>
    public sealed class HeisseKartoffel : WalkGame
    {
        public const byte KPot = 1, KBoard = 2, KMill = 3, KMug = 4, KButter = 5;

        public struct Spud
        {
            public int Holder, Fuse, Total, LockUntil, From;
        }

        public const int EvPass = 10, EvBoom = 11, EvDeal = 12;
        public const int CuePass = 10, CueBoom = 11, CueDeal = 12;
        public const byte FlagHot = 8;
        public readonly BlockWorld World = new BlockWorld();
        public readonly List<Spud> Spuds = new List<Spud>();
        public readonly List<V3> Butter = new List<V3>();    // X, Z, Radius: rutschige Stellen
        public readonly int[] Lives = new int[32], Passes = new int[32], Safe = new int[32];
        public int MaxLives;
        private int _dealAt = 60;
        private int _wave;

        public override float HardLimit => 200f;

        protected override void Build()
        {
            int n = Setup.Count;
            World.HalfX = 9f + n * 0.4f;
            World.HalfZ = 6.4f + n * 0.27f;
            MaxLives = n <= 3 ? 3 : n <= 10 ? 2 : 1;

            Tune.Speed = 6.6f;
            Tune.CanJump = false;
            Tune.DashCooldown = 70;
            Tune.DashSpeed = 14f;
            Tune.Knock = 9.5f;
            Tune.KnockStun = 10;

            foreach (int s in Setup.Slots) Lives[s] = MaxLives;
            int m = 4 + n / 3;
            byte[] kinds = { KPot, KMill, KMug, KBoard };
            for (int i = 0; i < m; i++)
            {
                for (int t = 0; t < 40; t++)
                {
                    var p = new V2(Rng.Range(-World.HalfX + 2.4f, World.HalfX - 2.4f), Rng.Range(-World.HalfZ + 2.2f, World.HalfZ - 2.2f));
                    byte k = kinds[i % kinds.Length];
                    float r = k == KPot ? 1.3f : k == KBoard ? 1.6f : 0.85f;

                    if (p.Len < 2.2f || !World.Free(p, r + 1.3f)) continue;
                    if (k == KBoard)
                    {
                        bool q = Rng.Chance(0.5f);
                        World.Box(p.X, p.Y, q ? 1.7f : 0.5f, q ? 0.5f : 1.7f, 1.3f, k);
                    }
                    else World.Cyl(p.X, p.Y, r, k == KPot ? 1.5f : 2f, k, Rng.Range(0f, 6f));
                    break;
                }
            }
            for (int i = 0; i < 2 + n / 8; i++)
            {
                var p = World.RandomFree(Rng, 1.7f);
                Butter.Add(new V3(p.X, p.Y, Rng.Range(1.5f, 2.3f)));
            }
        }

        protected override void Walls(ref V3 p, ref V3 v) => World.Resolve(ref p, ref v, Tune.Radius, 0.1f);

        protected override float GripAt(in V3 p)
        {
            foreach (var b in Butter)
                if (V2.SqrDist(p.Flat, new V2(b.X, b.Y)) < b.Z * b.Z) return 0.09f;
            return 1f;
        }

        protected override void ServerStart()
        {
            for (int i = 0; i < Setup.Count; i++)
            {
                V2 p = V2.FromHeading(i * Mx.Tau / Setup.Count);
                p = new V2(p.X * World.HalfX * 0.72f, p.Y * World.HalfZ * 0.72f);
                for (int t = 0; t < 60 && !World.Free(p, 0.6f); t++) p = p * 0.985f + Dice.InCircle(0.35f);
                Spawn(Setup.Slots[i], new V3(p, 0), (-p).Heading);
            }
        }

        private bool Hot(int slot)
        {
            foreach (var s in Spuds)
                if (s.Holder == slot) return true;
            return false;
        }

        public int SpudOf(int slot)
        {
            for (int i = 0; i < Spuds.Count; i++)
                if (Spuds[i].Holder == slot) return i;
            return -1;
        }

        // Wer die Kartoffel hat, ist etwas schneller – sonst holt man niemanden ein. Server und Vorhersage lesen das aus derselben Liste.
        private int _stepSlot = -1;

        protected override float SpeedAt(in V3 p)
        {
            int s = IsServer ? _stepSlot : LocalSlot;
            return s >= 0 && Hot(s) ? 1.13f : 1f;
        }

        public override void OnInput(int slot, in InputFrame f)
        {
            _stepSlot = slot;
            base.OnInput(slot, f);
            _stepSlot = -1;
        }

        protected override byte GameFlags(int slot) => (byte)((Hot(slot) ? FlagHot : 0) | (Lasts(Safe[slot]) ? 16 : 0));
        protected override byte ExtraOf(int slot) => (byte)Lives[slot];

        protected override void OnTouch(int a, int b)
        {
            TryPass(a, b);
            TryPass(b, a);
        }

        protected override void OnShoved(int attacker, int victim)
        {
            TryPass(attacker, victim);
        }

        private void TryPass(int from, int to)
        {
            int i = SpudOf(from);
            if (i < 0 || Hot(to) || !Alive[to] || Safe[to] > Tick) return;

            var s = Spuds[i];
            if (Tick < s.LockUntil) return;
            if (s.From == to && Tick < s.LockUntil + 26) return;

            s.From = from;
            s.Holder = to;
            s.LockUntil = Tick + 22;
            Spuds[i] = s;
            Passes[from]++;

            Bodies[to].StunT = Math.Max(Bodies[to].StunT, (byte)10);
            var w = Ev(EvPass);
            w.Byte(i);
            w.Byte(from);
            w.Byte(to);
            Send(w);
        }

        protected override void OnServerTick()
        {
            int alive = AliveCount;
            if (alive <= 1 && Setup.Count > 1 || alive == 0)
            {
                Finish();
                return;
            }
            if (Spuds.Count == 0)
            {
                if (Tick >= _dealAt) Deal(alive);
                return;
            }
            bool any = false;
            for (int i = 0; i < Spuds.Count; i++)
            {
                var s = Spuds[i];
                if (s.Holder < 0) continue;
                if (!Alive[s.Holder])
                {
                    s.Holder = -1;
                    Spuds[i] = s;
                    continue;
                }
                if (Tick >= s.Fuse)
                {
                    Boom(i);
                    s = Spuds[i];
                }
                any |= s.Holder >= 0;
            }
            if (!any)
            {
                Spuds.Clear();
                _dealAt = Tick + 100;
            }
        }

        private void Deal(int alive)
        {
            _wave++;
            int count = Math.Max(1, (alive + 1) / 4);
            var pool = new List<int>();
            foreach (int s in Setup.Slots)
                if (Alive[s]) pool.Add(s);
            Dice.Shuffle(pool);

            for (int i = 0; i < Math.Min(count, pool.Count); i++)
            {
                int len = (int)(60 * MathF.Max(5.5f, Dice.Range(8f, 12.5f) - _wave * 0.4f));
                Spuds.Add(new Spud { Holder = pool[i], Fuse = Tick + len, Total = len, LockUntil = Tick + 35, From = -1 });
            }
            var w = Ev(EvDeal);
            WriteSpuds(w);
            Send(w);
        }

        private void Boom(int i)
        {
            var s = Spuds[i];
            int h = s.Holder;
            V3 at = Bodies[h].Pos;
            s.Holder = -1;
            Spuds[i] = s;
            Lives[h]--;

            var w = Ev(EvBoom);
            w.Byte(i);
            w.Byte(h);
            w.V3(at);
            w.Byte(Math.Max(0, Lives[h]));
            Send(w);

            foreach (int o in Setup.Slots)
            {
                if (!Alive[o] || o == h) continue;
                V2 d = Bodies[o].Pos.Flat - at.Flat;
                float l = d.Len;
                if (l > 4.2f) continue;

                Bodies[o].Vel = new V3(d.Norm * (12f * (1.15f - l / 4.2f)), 4.5f);
                Bodies[o].StunT = 20;
                Bodies[o].Flags = Body.Stun;
            }
            if (Lives[h] <= 0) Eliminate(h);
            else
            {
                Bodies[h].StunT = 60;
                Bodies[h].Vel = new V3(0, 9f, 0);
                Bodies[h].Flags = Body.Stun;
                Safe[h] = Tick + 110;
            }
        }

        private void WriteSpuds(NetWriter w)
        {
            w.Byte(Spuds.Count);
            foreach (var s in Spuds)
            {
                w.Byte(s.Holder < 0 ? 255 : s.Holder);
                w.Int(s.Fuse);
                w.Int(s.Total);
            }
        }

        private void ReadSpuds(NetReader r)
        {
            Spuds.Clear();
            int n = r.Byte();
            for (int i = 0; i < n; i++)
            {
                int h = r.Byte();
                Spuds.Add(new Spud { Holder = h == 255 ? -1 : h, Fuse = r.Int(), Total = r.Int() });
            }
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            WriteSpuds(w);
            foreach (int s in Setup.Slots)
            {
                w.Byte(Math.Max(0, Lives[s]));
                w.UShort(Passes[s]);
            }
        }

        public override void ReadFull(NetReader r)
        {
            ReadSpuds(r);
            foreach (int s in Setup.Slots)
            {
                Lives[s] = r.Byte();
                Passes[s] = r.UShort();
            }
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            base.ReadSnapshot(r, tick);
            foreach (int s in Setup.Slots)
                if (Alive[s]) Lives[s] = Tracks[s].Last.Extra;
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvPass:
                    {
                        int i = r.Byte(), a = r.Byte(), b = r.Byte();
                        if (i < Spuds.Count)
                        {
                            var s = Spuds[i];
                            s.Holder = b;
                            Spuds[i] = s;
                        }
                        if (a < 32) Passes[a]++;
                        Cue(CuePass, a, PosOf(b), 0, b);
                        break;
                    }
                case EvBoom:
                    {
                        int i = r.Byte(), h = r.Byte();
                        var p = r.V3();
                        Lives[h % 32] = r.Byte();
                        if (i < Spuds.Count)
                        {
                            var s = Spuds[i];
                            s.Holder = -1;
                            Spuds[i] = s;
                        }
                        Cue(CueBoom, h, p);
                        break;
                    }
                case EvDeal:
                    ReadSpuds(r);
                    foreach (var s in Spuds)
                        if (s.Holder >= 0) Cue(CueDeal, s.Holder, PosOf(s.Holder));
                    break;
                default: base.OnEvent(type, r); break;
            }
        }

        private readonly V2[] _dir = new V2[32];
        private readonly int[] _think = new int[32];

        public override void BotThink(int slot, ref InputFrame f)
        {
            ref Body b = ref Bodies[slot];
            f.Set(InputFrame.B, false);
            if (Tick < _think[slot])
            {
                Walk(ref f, _dir[slot]);
                return;
            }
            _think[slot] = Tick + Dice.Range(5, 16 - Host.BotSkill * 4);
            V2 pos = b.Pos.Flat, want;
            if (Hot(slot))
            {
                int best = -1;
                float bd = 1e9f;
                foreach (int o in Setup.Slots)
                    if (o != slot && Alive[o] && !Hot(o))
                    {
                        float d = V2.Dist(Bodies[o].Pos.Flat, pos);
                        if (d < bd)
                        {
                            bd = d;
                            best = o;
                        }
                    }

                if (best < 0) want = V2.Zero;
                else
                {
                    V2 lead = Bodies[best].Pos.Flat + Bodies[best].Vel.Flat * MathF.Min(0.4f, bd * 0.06f);
                    want = (lead - pos).Norm;
                    if (bd < 3.6f && b.DashCd == 0 && Dice.Chance(0.2f + Host.BotSkill * 0.15f))
                        f.Set(InputFrame.B, true);
                }
            }
            else
            {
                V2 flee = V2.Zero;
                float near = 99;
                foreach (var s in Spuds)
                    if (s.Holder >= 0)
                    {
                        V2 d = pos - Bodies[s.Holder].Pos.Flat;
                        float l = d.Len;
                        near = MathF.Min(near, l);
                        if (l < 7f) flee += d.Norm * (7f - l);
                    }

                want = flee.Len > 0.4f ? flee.Norm - pos * (0.6f / World.HalfX)
                    : Dice.Chance(0.3f) ? Dice.InCircle(1f)
                    : _dir[slot] * 0.6f - pos * (0.3f / World.HalfX);
                if (near < 2.2f && b.DashCd == 0 && Dice.Chance(0.12f * Host.BotSkill)) f.Set(InputFrame.B, true);
            }
            _dir[slot] = want.Len < 0.1f ? V2.Zero : World.Steer(pos, want);
            Walk(ref f, _dir[slot]);
        }

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                sheet.Set(s, Alive[s] ? 1e6 + Lives[s] : OutTick[s] / 30, Alive[s] ? "Finger verschont" : Secs(OutTick[s] * Proto.Dt) + " überlebt");
            sheet.BonusForMax(Setup.Slots, s => Passes[s], 3, 2, "Kartoffelkurier");
        }
    }
}
