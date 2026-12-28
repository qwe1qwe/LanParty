using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Exakter Zustand einer laufenden Figur. Reine Daten, damit Server und Client denselben Schritt rechnen können.</summary>
    public struct Body
    {
        public V3 Pos, Vel;
        public float Yaw;
        public byte Flags;    // siehe Konstanten unten
        public byte DashT, DashCd, StunT, Coyote, JumpBuf, Held;

        public const byte Ground = 1, Dash = 2, Stun = 4;

        public bool OnGround => (Flags & Ground) != 0;

        public void Write(NetWriter w)
        {
            w.V3(Pos);
            w.V3(Vel);
            w.Float(Yaw);
            w.Byte(Flags);
            w.Byte(DashT);
            w.Byte(DashCd);
            w.Byte(StunT);
            w.Byte(Coyote);
            w.Byte(JumpBuf);
            w.Byte(Held);
        }

        public static Body Read(NetReader r) => new Body
            {
                Pos = r.V3(), Vel = r.V3(), Yaw = r.Float(), Flags = r.Byte(), DashT = r.Byte(), DashCd = r.Byte(), StunT = r.Byte(),
                Coyote = r.Byte(), JumpBuf = r.Byte(), Held = r.Byte()
            };

        public static bool Same(Body a, Body b) =>
            (a.Pos - b.Pos).SqrLen < 1e-5f && (a.Vel - b.Vel).SqrLen < 1e-3f && a.DashT == b.DashT && a.StunT == b.StunT && a.DashCd == b.DashCd;
    }

    /// <summary>Laufgefühl einer Figur – jedes Spiel stellt sich seine eigene Mischung ein.</summary>
    public sealed class WalkTuning
    {
        public float Speed = 6.5f, Accel = 70f, Friction = 60f, AirAccel = 26f, Turn = 16f;
        public float Jump = 9.2f, Gravity = 26f, Radius = 0.45f, StepUp = 0.35f;
        public float DashSpeed = 15f, DashLift = 0f;
        public int DashTicks = 9, DashCooldown = 60;
        public bool CanJump = true, CanDash = true, FaceAim;

        /// <summary>Wucht, mit der ein Rempler das Opfer wegschleudert.</summary>
        public float Knock = 13f, KnockLift = 3.2f;
        public int KnockStun = 16;
    }

    /// <summary>Basis für alle Spiele mit frei laufenden Figuren: Bewegung, Springen, Rempeln, Netzwerkzustand, Vorhersage.</summary>
    public abstract class WalkGame : Minigame
    {
        public const int EvBump = 1, EvOut = 2, EvBack = 3;
        public const int CueBump = 1, CueOut = 2, CueBack = 3;

        public readonly WalkTuning Tune = new WalkTuning();
        public readonly Body[] Bodies = new Body[Proto.MaxPlayers];
        public readonly bool[] Alive = new bool[Proto.MaxPlayers];
        public readonly int[] OutTick = new int[Proto.MaxPlayers];
        public readonly int[] Bumps = new int[Proto.MaxPlayers];
        protected readonly int[] LastShover = new int[Proto.MaxPlayers];
        protected readonly int[] LastShoveTick = new int[Proto.MaxPlayers];
        private readonly int[] _bumpLock = new int[Proto.MaxPlayers];

        // Client
        public readonly Track[] Tracks = new Track[Proto.MaxPlayers];
        public readonly Predictor<Body> Mine;

        /// <summary>Koordinatenbereich für die Übertragung (± Meter).</summary>
        protected virtual float NetRange => 64f;
        protected virtual float NetMinY => -24f;
        protected virtual float NetMaxY => 40f;

        protected WalkGame()
        {
            for (int i = 0; i < Proto.MaxPlayers; i++)
            {
                Tracks[i] = new Track();
                LastShover[i] = -1;
            }
            Mine = new Predictor<Body>(StepOwn, b => b.Pos);
        }

        public int AliveCount
        {
            get
            {
                int n = 0;
                foreach (int s in Setup.Slots)
                    if (Alive[s]) n++;
                return n;
            }
        }

        // ---- Welt: von den Spielen überschrieben ----
        protected const float NoGround = -1000f;

        /// <summary>Höchster Boden unter der Figur, der nicht höher als maxY liegt.</summary>
        protected virtual float GroundAt(in V3 p, float maxY) => 0f;
        protected virtual void Walls(ref V3 p, ref V3 v) { }
        protected virtual float SpeedAt(in V3 p) => 1f;

        /// <summary>1 = normaler Halt, kleiner = rutschig.</summary>
        protected virtual float GripAt(in V3 p) => 1f;

        // ---- Bewegung ----
        public void StepBody(ref Body b, in InputFrame f)
        {
            const float dt = Proto.Dt;
            var t = Tune;
            bool stunned = b.StunT > 0;
            if (b.StunT > 0) b.StunT--;
            if (b.DashCd > 0) b.DashCd--;
            byte pressed = (byte)(f.Buttons & ~b.Held);
            b.Held = f.Buttons;
            bool ground = b.OnGround;
            V2 move = stunned ? V2.Zero : f.Move;

            if (t.FaceAim) b.Yaw = f.Yaw;
            else if (move.SqrLen > 0.01f) b.Yaw = Mx.ApproachAngle(b.Yaw, move.Heading, t.Turn * dt);

            float grip = ground ? GripAt(b.Pos) : 1f;
            V2 v = b.Vel.Flat;
            if (b.DashT > 0)
            {
                b.DashT--;
                if (b.DashT == 0) v = v.ClampLen(t.Speed * 1.15f);
            }
            else if (stunned) v = Mx.Approach(v, V2.Zero, (ground ? 22f * grip : 3f) * dt);
            else
            {
                V2 want = move * (t.Speed * (ground ? SpeedAt(b.Pos) : 1f));
                float a = !ground ? t.AirAccel : want.SqrLen > 0.01f ? t.Accel * grip : t.Friction * grip;
                v = Mx.Approach(v, want, a * dt);
            }

            if ((pressed & InputFrame.A) != 0) b.JumpBuf = 7;
            else if (b.JumpBuf > 0) b.JumpBuf--;
            if (ground) b.Coyote = 7;
            else if (b.Coyote > 0) b.Coyote--;
            if (t.CanJump && !stunned && b.JumpBuf > 0 && b.Coyote > 0)
            {
                b.Vel.Y = t.Jump;
                b.JumpBuf = 0;
                b.Coyote = 0;
                ground = false;
            }
            if (t.CanDash && !stunned && b.DashCd == 0 && (pressed & InputFrame.B) != 0)
            {
                V2 dir = move.SqrLen > 0.05f ? move.Norm : V2.FromHeading(b.Yaw);
                v = dir * t.DashSpeed;
                b.DashT = (byte)t.DashTicks;
                b.DashCd = (byte)Math.Min(t.DashCooldown, 255);

                if (t.DashLift > 0)
                {
                    b.Vel.Y = MathF.Max(b.Vel.Y, t.DashLift);
                    ground = false;
                }
            }

            float g = t.Gravity;
            if (b.Vel.Y > 0 && t.CanJump && (f.Buttons & InputFrame.A) == 0 && !stunned) g *= 1.9f;    // kurz tippen = kleiner Hüpfer
            b.Vel.Y = MathF.Max(b.Vel.Y - g * dt, -30f);
            b.Vel.Flat = v;
            float fromY = b.Pos.Y;
            b.Pos += b.Vel * dt;
            Walls(ref b.Pos, ref b.Vel);

            float gh = GroundAt(b.Pos, MathF.Max(fromY, b.Pos.Y) + t.StepUp);
            if (b.Vel.Y <= 0.01f && b.Pos.Y <= gh + (ground ? 0.12f : 0f))
            {
                b.Pos.Y = gh;
                b.Vel.Y = 0;
                ground = true;
            }
            else ground = false;

            b.Flags = (byte)((ground ? Body.Ground : 0) | (b.DashT > 0 ? Body.Dash : 0) | (b.StunT > 0 ? Body.Stun : 0));
            AfterBody(ref b, f);
        }

        /// <summary>Spielspezifische Ergänzung des Schritts (Trampolin o. Ä.) – läuft auf dem Server und in der Vorhersage.</summary>
        protected virtual void AfterBody(ref Body b, in InputFrame f) { }

        private void StepOwn(ref Body b, in InputFrame f)
        {
            StepBody(ref b, f);
            // Grobe Trennung von den sichtbaren Mitspielern, damit man lokal nicht durch sie hindurchläuft.
            foreach (int s in Setup.Slots)
            {
                if (s == LocalSlot || !Alive[s] || Tracks[s].Empty || !SolidPlayers) continue;
                var o = Tracks[s].Last.Pos;
                Separate(ref b.Pos, o, 0.5f);
            }
        }

        protected virtual bool SolidPlayers => true;

        private void Separate(ref V3 a, in V3 b, float share)
        {
            if (MathF.Abs(a.Y - b.Y) > 1.2f) return;
            V2 d = a.Flat - b.Flat;
            float min = Tune.Radius * 2f;
            float l2 = d.SqrLen;

            if (l2 >= min * min) return;
            float l = MathF.Sqrt(l2);
            V2 n = l > 1e-4f ? d / l : new V2(1, 0);
            a.Flat += n * ((min - l) * share);
        }

        // ---- Server ----
        public override void OnInput(int slot, in InputFrame f)
        {
            if (!Alive[slot] || Tick < 0) return;
            StepBody(ref Bodies[slot], f);
            AfterStep(slot, f);
        }

        /// <summary>Nur Server, nach jedem Schritt eines Spielers.</summary>
        protected virtual void AfterStep(int slot, in InputFrame f) { }

        public override void ServerTick()
        {
            CollidePlayers();
            OnServerTick();
        }

        protected abstract void OnServerTick();

        /// <summary>Trennt überlappende Figuren und verteilt Rempler.</summary>
        protected void CollidePlayers()
        {
            var sl = Setup.Slots;
            float min = Tune.Radius * 2f;
            for (int i = 0; i < sl.Length; i++)
            {
                int a = sl[i];
                if (!Alive[a]) continue;
                for (int j = i + 1; j < sl.Length; j++)
                {
                    int b = sl[j];
                    if (!Alive[b]) continue;
                    ref Body A = ref Bodies[a];
                    ref Body B = ref Bodies[b];
                    if (MathF.Abs(A.Pos.Y - B.Pos.Y) > 1.2f) continue;
                    V2 d = B.Pos.Flat - A.Pos.Flat;
                    float reach = min + ((A.DashT > 0 || B.DashT > 0) ? 0.25f : 0f);
                    float l2 = d.SqrLen;
                    if (l2 >= reach * reach) continue;
                    float l = MathF.Sqrt(l2);
                    V2 n = l > 1e-4f ? d / l : new V2(0, 1);
                    if (A.DashT > 0 && Tick > _bumpLock[b] && CanShove(a, b)) Shove(a, b, n);
                    else if (B.DashT > 0 && Tick > _bumpLock[a] && CanShove(b, a)) Shove(b, a, -n);
                    if (l < min && SolidPlayers)
                    {
                        float push = (min - l) * 0.5f;
                        A.Pos.Flat -= n * push;
                        B.Pos.Flat += n * push;
                        Walls(ref A.Pos, ref A.Vel);
                        Walls(ref B.Pos, ref B.Vel);
                    }
                    OnTouch(a, b);
                }
            }
        }

        protected virtual bool CanShove(int attacker, int victim) => true;
        protected virtual void OnTouch(int a, int b) { }
        protected virtual float KnockScale(int victim) => 1f;

        private void Shove(int attacker, int victim, V2 dir)
        {
            ref Body A = ref Bodies[attacker];
            ref Body V = ref Bodies[victim];
            V2 push = (A.Vel.Flat.Norm * 0.6f + dir * 0.4f).Norm * (Tune.Knock * KnockScale(victim));
            V.Vel = new V3(push, Tune.KnockLift);
            V.StunT = (byte)Tune.KnockStun;
            V.DashT = 0;

            V.Flags = (byte)((V.Flags | Body.Stun) & ~Body.Ground);
            A.Vel.Flat *= 0.35f;
            A.DashT = 0;
            _bumpLock[victim] = Tick + 20;
            LastShover[victim] = attacker;
            LastShoveTick[victim] = Tick;
            Bumps[attacker]++;

            var w = Ev(EvBump);
            w.Byte(attacker);
            w.Byte(victim);
            Send(w);

            OnShoved(attacker, victim);
        }

        protected virtual void OnShoved(int attacker, int victim) { }

        protected void Spawn(int slot, V3 pos, float yaw)
        {
            Bodies[slot] = new Body { Pos = pos, Yaw = yaw, Flags = Body.Ground };
            Alive[slot] = true;
            OutTick[slot] = 0;
        }

        protected void Eliminate(int slot)
        {
            if (!Alive[slot]) return;
            Alive[slot] = false;
            OutTick[slot] = Math.Max(Tick, 1);

            var w = Ev(EvOut);
            w.Byte(slot);
            Send(w);
        }

        /// <summary>Figur nach einem Fehltritt wieder ins Spiel setzen (Teleport, alle Clients wissen Bescheid).</summary>
        protected void PutBack(int slot, V3 pos, float yaw)
        {
            Bodies[slot] = new Body { Pos = pos, Yaw = yaw, Flags = Body.Ground, Held = Bodies[slot].Held };
            var w = Ev(EvBack);
            w.Byte(slot);
            w.V3(pos);
            Send(w);
        }

        /// <summary>Schlüssel für die Rangliste bei Ausscheidungsspielen: wer länger lebt, liegt vorn.</summary>
        public override bool Busy(int slot) => Alive[slot];

        protected double SurvivalKey(int slot) => Alive[slot] ? 1e6 : OutTick[slot];

        // ---- Netzwerk ----
        protected virtual byte ExtraOf(int slot) => 0;
        protected virtual byte GameFlags(int slot) => 0;    // Bits ab 8
        protected virtual bool Hidden(int slot) => false;

        public override void WriteSnapshot(NetWriter w)
        {
            uint mask = 0;
            foreach (int s in Setup.Slots)
                if (Alive[s] && !Hidden(s)) mask |= 1u << s;
            w.UInt(mask);
            foreach (int s in Setup.Slots)
            {
                if ((mask & (1u << s)) == 0) continue;
                ref Body b = ref Bodies[s];
                w.Q16(b.Pos.X, -NetRange, NetRange);
                w.Q16(b.Pos.Y, NetMinY, NetMaxY);
                w.Q16(b.Pos.Z, -NetRange, NetRange);

                w.Angle8(b.Yaw);
                w.Byte((b.Flags & 7) | (GameFlags(s) & ~7));
                w.Byte(ExtraOf(s));
            }
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            uint mask = r.UInt();
            foreach (int s in Setup.Slots)
            {
                bool on = (mask & (1u << s)) != 0;
                if (!on)
                {
                    Alive[s] = false;
                    continue;
                }
                if (!Alive[s])
                {
                    Alive[s] = true;
                    Tracks[s].Clear();
                }
                var p = new Pose
                {
                    Pos = new V3(r.Q16(-NetRange, NetRange), r.Q16(NetMinY, NetMaxY), r.Q16(-NetRange, NetRange)), Yaw = r.Angle8(),
                    Flags = r.Byte(),
                    Extra = r.Byte()
                };
                Tracks[s].Add(tick, p);
            }
        }

        public override void WriteOwn(NetWriter w, int slot)
        {
            bool on = Has(slot) && Alive[slot];
            w.Bool(on);
            if (on) Bodies[slot].Write(w);
        }

        public override void ReadOwn(NetReader r, int tick, ushort ack)
        {
            if (!r.Bool())
            {
                Mine.Stop();
                return;
            }
            var b = Body.Read(r);
            Mine.Correct(b, ack, Body.Same);
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvBump:
                    {
                        int a = r.Byte(), v = r.Byte();
                        Cue(CueBump, a, PosOf(v), 0, v);
                        break;
                    }
                case EvOut:
                    {
                        int s = r.Byte();
                        Cue(CueOut, s, PosOf(s));
                        Alive[s % 32] = false;
                        if (s == LocalSlot) Mine.Stop();
                        break;
                    }
                case EvBack:
                    {
                        int s = r.Byte();
                        var p = r.V3();
                        Tracks[s % 32].Clear();
                        Cue(CueBack, s, p);
                        break;
                    }
            }
        }

        /// <summary>Letzte bekannte Position (Client).</summary>
        public V3 PosOf(int slot)
        {
            if (slot < 0 || slot >= 32) return V3.Zero;
            if (IsServer) return Bodies[slot].Pos;
            if (slot == LocalSlot && Mine.Active) return Mine.Current.Pos;
            return Tracks[slot].Last.Pos;
        }

        // ---- Bot-Helfer ----
        protected static void Walk(ref InputFrame f, V2 dir)
        {
            f.SetMove(dir);
            if (dir.SqrLen > 0.01f) f.SetAim(dir.Heading);
        }

        /// <summary>Bei kleinen Schritten gleichmäßig verteilte Startplätze im Kreis.</summary>
        protected static V2 RingSpot(int i, int n, float r) => V2.FromHeading(i * Mx.Tau / Math.Max(1, n)) * r;
    }
}
