using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Ego-Perspektive: Schneebälle formen, werfen, ausweichen. Drei Treffer machen aus jedem einen Schneemann.</summary>
    public sealed class Schneeballschlacht : WalkGame
    {
        public const byte KWallLow = 1, KWallHigh = 2, KTree = 3, KIgloo = 4, KCrate = 5, KSnowman = 6;

        public struct Ball
        {
            public ushort Id;
            public int Owner;
            public V3 Pos, Vel;
            public int Born;
        }

        public const int EvThrow = 10, EvHit = 11, EvFreeze = 12, EvThaw = 13, EvScore = 14;
        public const int CueThrow = 10, CueHit = 11, CueFreeze = 12, CueThaw = 13, CueSplat = 14;
        public const byte FlagFrozen = 8, FlagShield = 16, FlagReload = 32, FlagThrow = 64;
        public const float Eye = 1.35f, BallSpeed = 27f, BallGravity = 13f, Duration = 90f;
        public const int MaxAmmo = 4, MaxWarmth = 3, Cooldown = 22, FormTicks = 34, FreezeTicks = 170, ShieldTicks = 100;

        public readonly BlockWorld World = new BlockWorld();

        public readonly int[] Points = new int[32], Warmth = new int[32], Ammo = new int[32], Freezes = new int[32], Hits = new int[32],
            Frozen = new int[32], Headshots = new int[32];

        private readonly int[] _cool = new int[32], _form = new int[32], _shield = new int[32], _throwFlag = new int[32];
        public readonly List<Ball> Balls = new List<Ball>();
        private ushort _nextBall;

        // Client
        public int MyAmmo = MaxAmmo;
        public float MyForm;

        protected override bool SolidPlayers => true;
        public override float HardLimit => 110f;

        protected override void Build()
        {
            int n = Setup.Count;
            World.HalfX = 13f + n * 0.55f;
            World.HalfZ = 10f + n * 0.42f;

            Tune.FaceAim = true;
            Tune.Speed = 6.3f;
            Tune.Jump = 7.8f;
            Tune.Gravity = 22f;
            Tune.DashSpeed = 12.5f;
            Tune.DashTicks = 11;
            Tune.DashCooldown = 90;

            Tune.Knock = 7f;
            Tune.KnockStun = 8;
            Tune.KnockLift = 2f;
            Tune.StepUp = 0.45f;

            // punktsymmetrisch bestücken, damit kein Startplatz bevorzugt ist
            void Twin(Action<float, float> put, float x, float z)
            {
                put(x, z);
                put(-x, -z);
            }
            int walls = 5 + n / 2;
            for (int i = 0; i < walls; i++)
            {
                var p = Spot(2.4f);
                if (p == V2.Zero) continue;

                bool alongX = Rng.Chance(0.5f);
                float len = Rng.Range(1.3f, 2.5f);
                bool high = Rng.Chance(0.35f);

                Twin((x, z) => World.Box(x, z, alongX ? len : 0.42f, alongX ? 0.42f : len, high ? 2.3f : 1.05f, high ? KWallHigh : KWallLow), p.X,
                    p.Y);
            }
            for (int i = 0; i < 3 + n / 4; i++)
            {
                var p = Spot(1.5f);
                if (p != V2.Zero)
                {
                    float s = Rng.Range(0f, 6f);
                    Twin((x, z) => World.Cyl(x, z, 0.5f, 4.5f, KTree, s), p.X, p.Y);
                }
            }
            for (int i = 0; i < 1 + n / 10; i++)
            {
                var p = Spot(3.2f);
                if (p != V2.Zero) Twin((x, z) => World.Cyl(x, z, 1.7f, 1.6f, KIgloo, 0), p.X, p.Y);
            }
            for (int i = 0; i < 2 + n / 6; i++)
            {
                var p = Spot(1.4f);
                if (p != V2.Zero) Twin((x, z) => World.Box(x, z, 0.6f, 0.6f, 0.8f, KCrate), p.X, p.Y);
            }
            for (int i = 0; i < 1 + n / 8; i++)
            {
                var p = Spot(1.4f);
                if (p != V2.Zero) Twin((x, z) => World.Cyl(x, z, 0.55f, 1.7f, KSnowman, 1f), p.X, p.Y);
            }
        }

        private V2 Spot(float pad)
        {
            for (int t = 0; t < 40; t++)
            {
                var p = new V2(Rng.Range(-World.HalfX + 2f, World.HalfX - 2f), Rng.Range(-World.HalfZ + 2f, World.HalfZ - 2f));
                if (p.Len > pad + 0.6f && World.Free(p, pad) && World.Free(-p, pad)) return p;
            }
            return V2.Zero;
        }

        protected override float GroundAt(in V3 p, float maxY) => World.Ground(p, maxY);
        protected override void Walls(ref V3 p, ref V3 v) => World.Resolve(ref p, ref v, Tune.Radius, Tune.StepUp);

        protected override void ServerStart()
        {
            for (int i = 0; i < Setup.Count; i++)
            {
                int s = Setup.Slots[i];
                V2 p = V2.FromHeading(i * Mx.Tau / Setup.Count);
                p = new V2(p.X * (World.HalfX - 2.2f), p.Y * (World.HalfZ - 2.2f));

                for (int t = 0; t < 30 && !World.Free(p, 0.6f); t++) p = p * 0.97f + Dice.InCircle(0.5f);
                Spawn(s, new V3(p, 0), (-p).Heading);
                Warmth[s] = MaxWarmth;
                Ammo[s] = MaxAmmo;
                _shield[s] = 60;
            }
        }

        protected override byte GameFlags(int s) => (byte)((Lasts(Frozen[s]) ? FlagFrozen : 0) | (Lasts(_shield[s]) ? FlagShield : 0)
                | (_form[s] > 0 ? FlagReload : 0) | (Lasts(_throwFlag[s]) ? FlagThrow : 0));

        protected override byte ExtraOf(int s) => (byte)Warmth[s];
        protected override float KnockScale(int victim) => Lasts(Frozen[victim]) ? 1.4f : 1f;

        public override void OnInput(int slot, in InputFrame f)
        {
            if (!Alive[slot] || Tick < 0) return;
            var g = f;
            if (Lasts(Frozen[slot]))
            {
                g.SetMove(V2.Zero);
                g.Buttons = 0;
            }
            // Beim Formen läuft man langsamer (gilt auch für die Vorhersage: der Client dämpft die Eingabe genauso).
            StepBody(ref Bodies[slot], g);
            AfterStep(slot, g);
        }

        protected override void AfterStep(int s, in InputFrame f)
        {
            if (Lasts(Frozen[s])) return;
            if (_cool[s] > 0) _cool[s]--;
            bool forming = (f.Has(InputFrame.D) || Ammo[s] == 0) && Ammo[s] < MaxAmmo && !f.Has(InputFrame.C);
            if (forming)
            {
                if (++_form[s] >= FormTicks)
                {
                    _form[s] = 0;
                    Ammo[s]++;
                }
            }
            else _form[s] = 0;
            if (!f.Has(InputFrame.C) || _cool[s] > 0) return;
            if (Ammo[s] <= 0) return;
            Ammo[s]--;
            _cool[s] = Cooldown;
            _form[s] = 0;
            _throwFlag[s] = Tick + 14;
            _shield[s] = 0;

            Throw(s, f.Yaw, f.Pitch, (byte)(f.Seq & 255));
        }

        public static V3 AimDir(float yaw, float pitch)
        {
            float c = MathF.Cos(pitch);
            return new V3(MathF.Sin(yaw) * c, MathF.Sin(pitch), MathF.Cos(yaw) * c);
        }

        public static V3 Muzzle(in V3 feet, float yaw) =>
            feet + new V3(MathF.Sin(yaw) * 0.45f + MathF.Cos(yaw) * 0.22f, Eye - 0.08f, MathF.Cos(yaw) * 0.45f - MathF.Sin(yaw) * 0.22f);

        /// <summary>Startgeschwindigkeit: leicht nach oben und so gedreht, dass der Ball ins Fadenkreuz fliegt.</summary>
        public static V3 BallVel(in V3 feet, float yaw, float pitch)
        {
            V3 eye = feet + new V3(0, Eye, 0), aim = eye + AimDir(yaw, pitch) * 16f;
            V3 d = (aim - Muzzle(feet, yaw)).Norm;
            return d * BallSpeed + new V3(0, 2.6f, 0);
        }

        private void Throw(int s, float yaw, float pitch, byte tag)
        {
            var feet = Bodies[s].Pos;
            var b = new Ball { Id = _nextBall++, Owner = s, Pos = Muzzle(feet, yaw), Vel = BallVel(feet, yaw, pitch), Born = Tick };
            Balls.Add(b);
            var w = Ev(EvThrow);
            w.UShort(b.Id);
            w.Byte(s);
            w.V3(b.Pos);
            w.V3(b.Vel);
            w.Int(Tick);
            w.Byte(tag);
            Send(w);
        }

        /// <summary>Flug eines Balls um einen Schritt; true = Aufschlag auf Boden oder Hindernis.</summary>
        public bool Fly(ref Ball b, out V3 normal)
        {
            const float dt = Proto.Dt;
            b.Vel.Y -= BallGravity * dt;
            normal = V3.Up;

            for (int k = 0; k < 2; k++)
            {
                b.Pos += b.Vel * (dt * 0.5f);
                if (b.Pos.Y < 0.05f) return true;
                if (World.Hits(b.Pos, 0.1f, out normal)) return true;
                if (MathF.Abs(b.Pos.X) > World.HalfX + 1.5f || MathF.Abs(b.Pos.Z) > World.HalfZ + 1.5f) return true;
            }
            return Tick - b.Born > 240;
        }

        protected override void OnServerTick()
        {
            for (int i = Balls.Count - 1; i >= 0; i--)
            {
                var b = Balls[i];
                bool gone = Fly(ref b, out _);
                int victim = -1;

                if (!gone)
                    foreach (int s in Setup.Slots)
                    {
                        if (s == b.Owner || !Alive[s] || Lasts(_shield[s]) || Lasts(Frozen[s])) continue;
                        V3 d = b.Pos - Bodies[s].Pos;
                        if (d.Y < -0.1f || d.Y > 1.85f || d.Flat.SqrLen > 0.62f * 0.62f) continue;
                        victim = s;
                        break;
                    }
                if (victim >= 0)
                {
                    HitPlayer(b, victim);
                    gone = true;
                }
                if (gone) Balls.RemoveAt(i);
                else Balls[i] = b;
            }
            foreach (int s in Setup.Slots)
            {
                if (Frozen[s] == 0 || Lasts(Frozen[s])) continue;
                Frozen[s] = 0;
                Warmth[s] = MaxWarmth;
                Ammo[s] = MaxAmmo;
                _shield[s] = Tick + ShieldTicks;

                V2 best = V2.Zero;
                float bd = -1;
                for (int t = 0; t < 14; t++)
                {
                    var p = World.RandomFree(Dice, 0.7f);
                    float near = 99;
                    foreach (int o in Setup.Slots)
                        if (o != s && Alive[o]) near = MathF.Min(near, V2.Dist(Bodies[o].Pos.Flat, p));
                    if (near > bd)
                    {
                        bd = near;
                        best = p;
                    }
                }
                PutBack(s, new V3(best, 0), (-best).Heading);
                var w = Ev(EvThaw);
                w.Byte(s);
                Send(w);
            }
            if (Time >= Duration) Finish();
        }

        private void HitPlayer(in Ball b, int v)
        {
            bool head = b.Pos.Y - Bodies[v].Pos.Y > 1.12f;
            int a = b.Owner;
            int dmg = head ? 2 : 1;

            Warmth[v] = Math.Max(0, Warmth[v] - dmg);
            Points[a] += dmg;
            Hits[a]++;
            if (head) Headshots[a]++;

            var w = Ev(EvHit);
            w.UShort(b.Id);
            w.Byte(a);
            w.Byte(v);
            w.Bool(head);
            w.V3(b.Pos);
            w.Byte(Warmth[v]);
            Send(w);

            ref Body body = ref Bodies[v];
            body.Vel.Flat += b.Vel.Flat.Norm * 3.4f;
            if (Warmth[v] > 0) return;
            Points[a] += 2;
            Freezes[a]++;
            Frozen[v] = Tick + FreezeTicks;
            _form[v] = 0;

            var z = Ev(EvFreeze);
            z.Byte(a);
            z.Byte(v);
            Send(z);
        }

        public override void WriteSnapshot(NetWriter w)
        {
            base.WriteSnapshot(w);
            foreach (int s in Setup.Slots) w.Byte(Math.Min(255, Points[s]));
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            base.ReadSnapshot(r, tick);
            foreach (int s in Setup.Slots)
            {
                Points[s] = r.Byte();
                if (Alive[s]) Warmth[s] = Tracks[s].Last.Extra;
            }
        }

        public override void WriteOwn(NetWriter w, int slot)
        {
            base.WriteOwn(w, slot);
            w.Byte(Has(slot) ? Ammo[slot] : 0);
            w.Byte(Has(slot) ? _form[slot] : 0);
            w.Bool(Has(slot) && Lasts(Frozen[slot]));
        }

        public bool IAmFrozen;

        public override void ReadOwn(NetReader r, int tick, ushort ack)
        {
            base.ReadOwn(r, tick, ack);
            MyAmmo = r.Byte();
            MyForm = r.Byte() / (float)FormTicks;
            IAmFrozen = r.Bool();
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvThrow:
                    {
                        var b = new Ball { Id = r.UShort(), Owner = r.Byte(), Pos = r.V3(), Vel = r.V3(), Born = r.Int() };
                        byte tag = r.Byte();
                        if (Balls.Count < 200) Balls.Add(b);
                        Cue(CueThrow, b.Owner, b.Pos, tag, b.Id);
                        break;
                    }
                case EvHit:
                    {
                        ushort id = r.UShort();
                        int a = r.Byte(), v = r.Byte();
                        bool head = r.Bool();
                        var p = r.V3();
                        Warmth[v % 32] = r.Byte();
                        Balls.RemoveAll(b => b.Id == id);
                        if (a < 32) Hits[a]++;
                        Cue(CueHit, a, p, head ? 1 : 0, v);
                        break;
                    }
                case EvFreeze:
                    {
                        int a = r.Byte(), v = r.Byte();
                        Freezes[a % 32]++;
                        Cue(CueFreeze, a, PosOf(v), 0, v);
                        break;
                    }
                case EvThaw:
                    {
                        int s = r.Byte();
                        Cue(CueThaw, s, PosOf(s));
                        break;
                    }
                default: base.OnEvent(type, r); break;
            }
        }

        // ---- Bots ----
        private readonly V2[] _goal = new V2[32];
        private readonly int[] _think = new int[32], _target = new int[32];
        private readonly float[] _errY = new float[32], _errP = new float[32];
        private readonly bool[] _strafe = new bool[32];

        public override void BotThink(int s, ref InputFrame f)
        {
            ref Body b = ref Bodies[s];
            f.Set(InputFrame.C, false);
            f.Set(InputFrame.A, false);
            f.Set(InputFrame.B, false);

            if (Tick >= _think[s])
            {
                _think[s] = Tick + Dice.Range(24, 60);
                _goal[s] = World.RandomFree(Dice, 1f);
                _target[s] = -1;
                float bd = 26f * 26f;
                _strafe[s] = Dice.Chance(0.5f);

                foreach (int o in Setup.Slots)
                {
                    if (o == s || !Alive[o] || Lasts(Frozen[o]) || Lasts(_shield[o])) continue;
                    float d = (Bodies[o].Pos - b.Pos).SqrLen;
                    if (d < bd && World.Clear(b.Pos + new V3(0, Eye, 0), Bodies[o].Pos + new V3(0, 1f, 0)))
                    {
                        bd = d;
                        _target[s] = o;
                    }
                }
                float e = 0.085f - Host.BotSkill * 0.028f;
                _errY[s] = Dice.Range(-e, e);
                _errP[s] = Dice.Range(-e, e) * 0.6f;
            }
            float yaw = b.Yaw, pitch = 0;
            V2 dir = _goal[s] - b.Pos.Flat;
            int t = _target[s];
            if (t >= 0 && Alive[t] && Frozen[t] <= Tick)
            {
                V3 d = Bodies[t].Pos + Bodies[t].Vel * ((Bodies[t].Pos - b.Pos).Len / BallSpeed * 0.8f) + new V3(0, 0.95f, 0)
                    - (b.Pos + new V3(0, Eye, 0));
                float dist = d.Flat.Len;
                yaw = d.Flat.Heading + _errY[s];
                float tof = dist / BallSpeed;

                pitch = MathF.Atan2(d.Y + 0.5f * BallGravity * tof * tof - 2.6f * tof, dist) + _errP[s];
                float turn = Mx.ApproachAngle(b.Yaw, yaw, 0.16f);
                f.SetAim(turn, pitch);
                if (MathF.Abs(Mx.AngleDelta(turn, yaw)) < 0.07f && Ammo[s] > 0 && Dice.Chance(0.05f + Host.BotSkill * 0.03f))
                    f.Set(InputFrame.C, true);
                if (dist < 9f) dir = d.Flat.Norm.Perp * (_strafe[s] ? 1 : -1) - d.Flat.Norm * 0.3f;
            }
            else f.SetAim(Mx.ApproachAngle(b.Yaw, dir.Heading, 0.12f));
            f.SetMove(dir.Len < 0.7f ? V2.Zero : World.Steer(b.Pos.Flat, dir));
            f.Set(InputFrame.D, Ammo[s] < 2 || t < 0);
            if (Dice.Chance(0.004f)) f.Set(InputFrame.A, true);
            if (Dice.Chance(0.003f)) f.Set(InputFrame.B, true);
        }

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                sheet.Set(s, Points[s], $"{N(Points[s], "Punkt", "Punkte")} · {N(Freezes[s], "Schneemann", "Schneemänner")}");
            sheet.BonusForMax(Setup.Slots, s => Headshots[s], 2, 2, "Scharfschütze");
        }
    }
}
