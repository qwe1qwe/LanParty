using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Nachts auf Socken zum Kühlschrank. Geht das Licht an, muss jeder stillstehen – auch wer gerade geschubst wurde.</summary>
    public sealed class MamaKommt : WalkGame
    {
        public const byte KBasket = 1, KChair = 2, KBox = 3, KPlant = 4, KToy = 5;

        public enum Lamp : byte { Dark, Warn, Light }

        public const int EvLamp = 10, EvCaught = 11, EvSqueak = 12, EvDone = 13, CueLamp = 10, CueCaught = 11, CueSqueak = 12,
            CueDone = 13;

        public const byte FlagDone = 8, FlagShame = 16;
        public const float Z0 = -48f, Goal = 46f, Duration = 90f;

        public readonly BlockWorld World = new BlockWorld();

        public struct Rug
        {
            public V2 C, H;
            public byte Kind;
        }

        public readonly List<Rug> Rugs = new List<Rug>();
        public readonly List<V2> Ducks = new List<V2>();
        private readonly List<int> _duckAt = new List<int>();
        public Lamp Light;
        public int LampSince, LampEnd;
        public float Noise;
        public int FirstDone;
        public readonly int[] DoneTick = new int[32], Caught = new int[32], Shame = new int[32];
        public readonly float[] Far = new float[32];
        private float _hush;

        public override float HardLimit => 110f;
        protected override float NetMinY => -4f;
        protected override float NetMaxY => 28f;

        protected override void Build()
        {
            int n = Setup.Count;
            World.HalfX = 4.2f + n * 0.2f;
            World.HalfZ = 51f;

            Tune.Speed = 7.2f;
            Tune.Accel = 17f;
            Tune.Friction = 9f;
            Tune.CanJump = false;
            Tune.DashSpeed = 11.5f;
            Tune.DashTicks = 8;
            Tune.DashCooldown = 80;
            Tune.Knock = 10.5f;
            Tune.KnockLift = 2.4f;
            Tune.KnockStun = 12;

            for (float z = -41f; z < 43f; z += 4.6f)
            {
                int k = 1 + Rng.Range(0, 1 + (int)(World.HalfX / 3.4f));
                for (int i = 0; i < k; i++)
                {
                    float x = Rng.Range(-World.HalfX + 0.9f, World.HalfX - 0.9f), zz = z + Rng.Range(-1.3f, 1.3f);
                    if (!World.Free(new V2(x, zz), 1.35f)) continue;
                    byte kind = (byte)Rng.Range(1, 6);

                    if (kind == KBox) World.Box(x, zz, 0.7f, 0.6f, 1.1f, kind);
                    else
                        World.Cyl(x, zz, kind == KBasket ? 0.75f : kind == KPlant ? 0.5f : 0.62f, kind == KChair ? 1.7f : 1.1f, kind,
                            Rng.Range(0f, 6f));
                }
                if (Rng.Chance(0.55f))
                {
                    float rx = Rng.Range(-World.HalfX + 1.6f, World.HalfX - 1.6f);
                    Rugs.Add(new Rug
                    {
                        C = new V2(rx, z + 2.2f), H = new V2(Rng.Range(1.3f, 2.2f), Rng.Range(1.1f, 1.8f)),
                        Kind = (byte)Rng.Range(0, 4)
                    });
                }
                if (Rng.Chance(0.7f))
                {
                    var d = new V2(Rng.Range(-World.HalfX + 0.6f, World.HalfX - 0.6f), z + Rng.Range(1.2f, 3.2f));
                    if (World.Free(d, 0.5f))
                    {
                        Ducks.Add(d);
                        _duckAt.Add(0);
                    }
                }
            }
        }

        protected override void Walls(ref V3 p, ref V3 v) => World.Resolve(ref p, ref v, Tune.Radius, 0.1f);

        protected override float GripAt(in V3 p)
        {
            foreach (var r in Rugs)
                if (MathF.Abs(p.X - r.C.X) < r.H.X && MathF.Abs(p.Z - r.C.Y) < r.H.Y) return 4.2f;
            return 1f;
        }

        protected override void ServerStart()
        {
            var order = (int[])Setup.Slots.Clone();
            Dice.Shuffle(order);
            int per = Math.Max(3, (int)(World.HalfX * 2 / 1.15f));

            for (int i = 0; i < order.Length; i++)
                Spawn(order[i], new V3(-World.HalfX + (i % per + 0.75f) * (World.HalfX * 2 / (per + 0.5f)), 0, Z0 - (i / per) * 1.1f + 0.4f), 0);
            LampEnd = 150;
        }

        protected override byte GameFlags(int s) => (byte)((DoneTick[s] > 0 ? FlagDone : 0) | (Lasts(Shame[s]) ? FlagShame : 0));
        protected override bool CanShove(int a, int v) => DoneTick[a] == 0 && DoneTick[v] == 0;

        public override void OnInput(int slot, in InputFrame f)
        {
            if (DoneTick[slot] == 0) base.OnInput(slot, f);
        }

        protected override void OnServerTick()
        {
            const float dt = Proto.Dt;
            int open = 0, run = 0;
            foreach (int s in Setup.Slots)
            {
                if (DoneTick[s] > 0) continue;
                ref Body b = ref Bodies[s];
                if (Host.IsOnline(s) || Host.IsBot(s)) open++;
                Far[s] = MathF.Max(Far[s], b.Pos.Z);
                float sp = b.Vel.Flat.Len;
                if (sp > 3.6f) run++;

                for (int i = 0; i < Ducks.Count; i++)
                    if (Tick > _duckAt[i] && sp > 1.2f && V2.SqrDist(Ducks[i], b.Pos.Flat) < 0.42f)
                    {
                        _duckAt[i] = Tick + 150;
                        Noise += 0.34f;
                        var w = Ev(EvSqueak);
                        w.Byte(i);
                        w.Byte(s);
                        Send(w);
                    }
                if (Light == Lamp.Light && Tick > LampSince + 13 && sp > 0.75f && Shame[s] <= Tick) Catch(s);
                if (b.Pos.Z >= Goal)
                {
                    DoneTick[s] = Math.Max(1, Tick);
                    int place = 0;
                    foreach (int o in Setup.Slots)
                        if (DoneTick[o] > 0) place++;
                    if (FirstDone == 0) FirstDone = Tick;

                    PutBack(s,
                        new V3(-World.HalfX + 0.8f + (place - 1) % 8 * ((World.HalfX * 2 - 1.6f) / 7f), 0, Goal + 2.4f + (place - 1) / 8 * 0.8f),
                        Mx.Pi);
                    var w = Ev(EvDone);
                    w.Byte(s);
                    w.Int(Tick);
                    w.Byte(place);
                    Send(w);
                }
            }
            Noise = MathF.Max(0, Noise + (Light == Lamp.Dark ? 0.05f + 0.37f * run / Math.Max(1, open) : -0.9f) * dt);
            if (Light == Lamp.Dark)
            {
                _hush += dt;
                if (_hush > 1.5f && (Noise >= 1f || Dice.Chance(0.0018f) && Noise > 0.35f))
                    Switch(Lamp.Warn, Dice.Range(34, 58));
            }
            else if (Tick >= LampEnd)
            {
                if (Light == Lamp.Warn) Switch(Lamp.Light, Dice.Range(85, 160));
                else
                {
                    Noise = Dice.Range(0f, 0.3f);
                    _hush = 0;
                    Switch(Lamp.Dark, 0);
                }
            }
            if (open == 0 || Time > Duration || FirstDone > 0 && Tick > FirstDone + 60 * 22) Finish();
        }

        private void Switch(Lamp l, int ticks)
        {
            Light = l;
            LampSince = Tick;
            LampEnd = Tick + ticks;
            var w = Ev(EvLamp);
            w.Byte((byte)l);
            w.Int(LampSince);
            w.Int(LampEnd);
            Send(w);
        }

        private void Catch(int s)
        {
            Caught[s]++;
            Shame[s] = Tick + 70;
            ref Body b = ref Bodies[s];
            float z = MathF.Max(Z0, b.Pos.Z - 15f);
            V2 p = new V2(b.Pos.X, z);
            for (int t = 0; t < 30 && !World.Free(p, 0.6f); t++)
                p = new V2(Dice.Range(-World.HalfX + 0.7f, World.HalfX - 0.7f), z + Dice.Range(-1f, 1f));

            var w = Ev(EvCaught);
            w.Byte(s);
            w.V3(b.Pos);
            w.Byte(LastShoveTick[s] > Tick - 60 && LastShover[s] >= 0 ? LastShover[s] : 255);
            Send(w);
            PutBack(s, new V3(p, 0), 0);
            Bodies[s].StunT = 60;
            Bodies[s].Flags |= Body.Stun;
        }

        public override void WriteSnapshot(NetWriter w)
        {
            base.WriteSnapshot(w);
            w.Q8(Noise, 0, 1.3f);
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            base.ReadSnapshot(r, tick);
            Noise = r.Q8(0, 1.3f);
            foreach (int s in Setup.Slots)
                if (Alive[s]) Far[s] = MathF.Max(Far[s], Tracks[s].Last.Pos.Z);
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvLamp:
                    Light = (Lamp)r.Byte();
                    LampSince = r.Int();
                    LampEnd = r.Int();
                    Cue(CueLamp, -1, V3.Zero, (int)Light);
                    break;
                case EvCaught:
                    {
                        int s = r.Byte();
                        var p = r.V3();
                        int by = r.Byte();
                        Caught[s % 32]++;
                        Cue(CueCaught, s, p, 0, by == 255 ? -1 : by);
                        break;
                    }
                case EvSqueak:
                    {
                        int i = r.Byte(), s = r.Byte();
                        if (i < Ducks.Count) Cue(CueSqueak, s, new V3(Ducks[i], 0), i);
                        break;
                    }
                case EvDone:
                    {
                        int s = r.Byte();
                        DoneTick[s % 32] = r.Int();
                        int place = r.Byte();
                        if (s == LocalSlot) Mine.Stop();
                        Cue(CueDone, s, PosOf(s), place);
                        break;
                    }
                default: base.OnEvent(type, r); break;
            }
        }

        public override void WriteOwn(NetWriter w, int slot)
        {
            if (Has(slot) && DoneTick[slot] > 0) w.Bool(false);
            else base.WriteOwn(w, slot);
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            w.Byte((byte)Light);
            w.Int(LampSince);
            w.Int(LampEnd);
            foreach (int s in Setup.Slots)
            {
                w.Int(DoneTick[s]);
                w.Byte(Caught[s]);
            }
        }

        public override void ReadFull(NetReader r)
        {
            Light = (Lamp)r.Byte();
            LampSince = r.Int();
            LampEnd = r.Int();
            foreach (int s in Setup.Slots)
            {
                DoneTick[s] = r.Int();
                Caught[s] = r.Byte();
            }
        }

        private readonly int[] _react = new int[32];
        private readonly float[] _lane = new float[32];
        private readonly int[] _laneAt = new int[32];

        public override void BotThink(int slot, ref InputFrame f)
        {
            f.Set(InputFrame.B, false);
            if (DoneTick[slot] > 0) return;
            ref Body b = ref Bodies[slot];

            if (Light == Lamp.Dark) _react[slot] = 0;
            else if (_react[slot] == 0) _react[slot] = Tick + Dice.Range(6, 34 - Host.BotSkill * 9);
            bool stop = Light != Lamp.Dark && Tick >= _react[slot];
            if (stop)
            {
                V2 v = b.Vel.Flat;
                f.SetMove(v.Len > 0.6f && Light == Lamp.Warn ? -v.Norm * 0.8f : V2.Zero);
                return;
            }
            if (Tick >= _laneAt[slot])
            {
                _laneAt[slot] = Tick + Dice.Range(40, 160);
                _lane[slot] = Dice.Range(-World.HalfX + 1f, World.HalfX - 1f);
            }
            V2 dir = new V2((_lane[slot] - b.Pos.X) * 0.25f, 1f).Norm;
            foreach (var d in Ducks)
            {
                V2 q = d - b.Pos.Flat;
                if (q.Y > 0 && q.Y < 2.4f && MathF.Abs(q.X) < 0.7f) dir = new V2(q.X > 0 ? -0.8f : 0.8f, 1f).Norm;
            }
            float speed = Noise > 0.75f && Host.BotSkill > 0 ? 0.42f : 1f;
            Walk(ref f, World.Steer(b.Pos.Flat, dir, 1.9f) * speed);
            if (Noise > 0.6f && b.DashCd == 0 && Dice.Chance(0.012f * (Host.BotSkill + 1)))
                foreach (int o in Setup.Slots)
                    if (o != slot && DoneTick[o] == 0 && V2.Dist(Bodies[o].Pos.Flat, b.Pos.Flat) < 1.9f)
                    {
                        Walk(ref f, (Bodies[o].Pos.Flat - b.Pos.Flat).Norm);
                        f.Set(InputFrame.B, true);
                        break;
                    }
        }

        public override bool Busy(int slot) => Alive[slot] && DoneTick[slot] == 0;

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                if (DoneTick[s] > 0) sheet.Set(s, 1e7 - DoneTick[s], Secs(DoneTick[s] * Proto.Dt));
                else
                    sheet.Set(s, Bodies[s].Pos.Z, $"{Mx.Clamp((Bodies[s].Pos.Z - Z0) / (Goal - Z0), 0, 1) * 100:0} % geschafft");
            foreach (int s in Setup.Slots)
                if (DoneTick[s] > 0 && Caught[s] == 0) sheet.Bonus(s, 2, "Nie erwischt");
        }
    }
}
