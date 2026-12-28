using System;

namespace LanParty.Core
{
    /// <summary>Spielplatz während der Lobby: LAN-Keller mit Tischen, Matratze zum Hüpfen und einem Fußball.</summary>
    public sealed class LobbyGame : WalkGame
    {
        public const byte KDesk = 1, KSofa = 2, KFridge = 3, KCrate = 4, KBed = 5, KTower = 6;
        public const int EvKick = 10, EvGoal = 11, CueKick = 10, CueGoal = 11;
        public readonly BlockWorld World = new BlockWorld { HalfX = 17, HalfZ = 11 };
        public V3 Ball = new V3(0, 0.6f, 0), BallVel;
        public readonly Track BallTrack = new Track { SnapDistance = 6 };
        public const float BallR = 0.6f;
        public int GoalsL, GoalsR;
        private int _ballReset;

        public override bool Endless => true;
        protected override float NetRange => 32f;

        protected override void Build()
        {
            Tune.Speed = 7f;
            Tune.DashCooldown = 45;
            World.Box(-9, 9.4f, 4.4f, 1.1f, 1.05f, KDesk);
            World.Box(3, 9.4f, 4.4f, 1.1f, 1.05f, KDesk);
            World.Box(-9, -9.4f, 4.4f, 1.1f, 1.05f, KDesk);
            World.Box(3, -9.4f, 4.4f, 1.1f, 1.05f, KDesk);
            World.Box(12.4f, 9.3f, 2.4f, 1.2f, 0.8f, KSofa);
            World.Box(-15.6f, -9.4f, 0.9f, 0.9f, 2.6f, KFridge);
            World.Box(12.6f, -9f, 2.6f, 1.6f, 0.5f, KBed);
            World.Box(-15.4f, 9.4f, 1.1f, 1.1f, 1.1f, KCrate);
            World.Cyl(9.4f, -9.6f, 0.8f, 1.5f, KTower);
        }

        protected override void ServerStart()
        {
            foreach (int s in Setup.Slots) Drop(s);
            Tick = 0;
        }

        /// <summary>Neuen Spieler in den Keller fallen lassen.</summary>
        public void Drop(int slot)
        {
            var p = World.RandomFree(Dice, 1.2f);
            Spawn(slot, new V3(p, 6f), Dice.Range(-3f, 3f));
            Bodies[slot].Flags = 0;
        }

        protected override float GroundAt(in V3 p, float maxY) => World.Ground(p, maxY);
        protected override void Walls(ref V3 p, ref V3 v) => World.Resolve(ref p, ref v, Tune.Radius, Tune.StepUp);

        protected override void AfterBody(ref Body b, in InputFrame f)
        {
            // Matratze: wer drauf landet, hüpft
            if (b.OnGround && MathF.Abs(b.Pos.Y - 0.5f) < 0.05f && b.Pos.X > 10f && b.Pos.Z < -7f)
            {
                b.Vel.Y = 13f;
                b.Flags &= unchecked((byte)~Body.Ground);
            }
        }

        protected override void OnServerTick()
        {
            const float dt = Proto.Dt;
            if (_ballReset > 0)
            {
                if (--_ballReset == 0)
                {
                    Ball = new V3(0, 5f, 0);
                    BallVel = V3.Zero;
                }
                return;
            }
            BallVel.Y -= 20f * dt;
            BallVel.Flat *= 1f - 0.55f * dt;
            Ball += BallVel * dt;
            float g = World.Ground(Ball, Ball.Y + 0.2f) + BallR;
            if (Ball.Y < g)
            {
                Ball.Y = g;
                if (BallVel.Y < -1.5f) BallVel.Y *= -0.68f;
                else BallVel.Y = 0;
            }
            // Banden
            if (MathF.Abs(Ball.X) > World.HalfX - BallR)
            {
                if (MathF.Abs(Ball.Z) < 2.6f && Ball.Y < 2.6f)
                {
                    bool right = Ball.X > 0;
                    if (right) GoalsL++;
                    else GoalsR++;

                    var e = Ev(EvGoal);
                    e.Bool(right);
                    e.Byte(GoalsL);
                    e.Byte(GoalsR);
                    Send(e);
                    _ballReset = 100;
                }
                Ball.X = MathF.Sign(Ball.X) * (World.HalfX - BallR);
                BallVel.X *= -0.75f;
            }
            if (MathF.Abs(Ball.Z) > World.HalfZ - BallR)
            {
                Ball.Z = MathF.Sign(Ball.Z) * (World.HalfZ - BallR);
                BallVel.Z *= -0.75f;
            }
            var tmp = Ball;
            tmp.Y -= BallR;
            var vel = BallVel;
            World.Resolve(ref tmp, ref vel, BallR, 0.05f, 1.2f);

            if ((tmp.Flat - Ball.Flat).SqrLen > 1e-6f)
            {
                V2 n = (tmp.Flat - Ball.Flat).Norm;
                float into = V2.Dot(BallVel.Flat, n);
                if (into < 0) BallVel.Flat -= n * (into * 1.7f);
                Ball.Flat = tmp.Flat;
            }
            foreach (int s in Setup.Slots)
            {
                if (!Alive[s]) continue;
                ref Body b = ref Bodies[s];
                V3 d = Ball - (b.Pos + new V3(0, 0.6f, 0));
                float min = BallR + Tune.Radius + 0.1f;
                if (d.SqrLen > min * min) continue;
                V3 n = d.Norm;
                float power = b.DashT > 0 ? 19f : MathF.Max(5f, b.Vel.Flat.Len * 1.35f);
                float into = V3.Dot(BallVel - b.Vel, n);
                if (into < power * 0.5f)
                {
                    BallVel = new V3(n.Flat.Norm * power + b.Vel.Flat * 0.3f, MathF.Max(BallVel.Y, b.DashT > 0 ? 6f : 2.5f));
                    var e = Ev(EvKick);
                    e.Byte(s);
                    e.Bool(b.DashT > 0);
                    Send(e);
                }
                Ball = b.Pos + new V3(0, 0.6f, 0) + n * min;
            }
            float sp = BallVel.Len;
            if (sp > 26f) BallVel *= 26f / sp;
        }

        public override void WriteSnapshot(NetWriter w)
        {
            base.WriteSnapshot(w);
            w.Q16(Ball.X, -32, 32);
            w.Q16(Ball.Y, -2, 30);
            w.Q16(Ball.Z, -32, 32);
            w.Byte(GoalsL);
            w.Byte(GoalsR);
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            base.ReadSnapshot(r, tick);
            BallTrack.Add(tick, new Pose { Pos = new V3(r.Q16(-32, 32), r.Q16(-2, 30), r.Q16(-32, 32)) });
            GoalsL = r.Byte();
            GoalsR = r.Byte();
        }

        public override void OnEvent(int type, NetReader r)
        {
            if (type == EvKick)
            {
                int s = r.Byte();
                bool hard = r.Bool();
                Cue(CueKick, s, BallTrack.Last.Pos, hard ? 1 : 0);
            }
            else if (type == EvGoal)
            {
                bool right = r.Bool();
                GoalsL = r.Byte();
                GoalsR = r.Byte();
                Cue(CueGoal, -1, BallTrack.Last.Pos, right ? 1 : 0);
            }
            else base.OnEvent(type, r);
        }

        private readonly V2[] _goal = new V2[32];
        private readonly int[] _until = new int[32];

        public override void BotThink(int slot, ref InputFrame f)
        {
            ref Body b = ref Bodies[slot];
            if (Tick > _until[slot])
            {
                _goal[slot] = Dice.Chance(0.55f) ? Ball.Flat : World.RandomFree(Dice, 1f);
                _until[slot] = Tick + Dice.Range(50, 200);
            }
            V2 d = _goal[slot] - b.Pos.Flat;
            Walk(ref f, d.Len < 0.6f ? V2.Zero : World.Steer(b.Pos.Flat, d) * 0.85f);
            f.Set(InputFrame.A, Dice.Chance(0.006f));
            f.Set(InputFrame.B, Dice.Chance(0.005f));
        }

        public override void CollectResults(ResultSheet sheet) { }
    }
}
