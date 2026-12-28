using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Alle Spieler stecken in einer Herde gleich aussehender Schafe. Unauffällig Klee fressen – und andere enttarnen.</summary>
    public sealed class SchafImSchafspelz : Minigame
    {
        public struct Sheep
        {
            public V2 Pos, Vel;
            public float Yaw;
            public byte Mode;    // 0 steht, 1 läuft, 2 frisst, 3 benommen
            public int Until;
            public V2 Dir;
            public bool Trot;
            public int Paint;
            public int Owner;
        }

        public struct Clover
        {
            public V2 Pos;
            public byte Gen;
            public int Back;
        }

        public const int EvShot = 10, EvCaught = 11, EvEaten = 12, EvClover = 13, EvPoints = 14;
        public const int CueShot = 1, CueCaught = 2, CueEaten = 3, CueInnocent = 4;
        public const float WalkSpeed = 2.3f, TrotSpeed = 4.6f, CloverR = 1.7f, EatSeconds = 1.8f;
        public const int MaxAmmo = 3, ReloadTicks = 60 * 9;

        public float HX, HZ;
        public int Count;    // Schafe insgesamt
        public Sheep[] Flock;
        public Clover[] Clovers;
        public readonly int[] SheepOf = new int[32];    // geheim: nur Server; Client kennt nur das eigene

        public readonly int[] Points = new int[32], Ammo = new int[32], Unmasked = new int[32], CaughtBy = new int[32],
            Eaten = new int[32];

        private readonly int[] _reload = new int[32], _eat = new int[32], _eatAt = new int[32], _dizzy = new int[32];
        private readonly InputFrame[] _in = new InputFrame[32];

        // Client
        public Track[] Tracks;
        public int MySheep = -1;
        public float MyEat;
        public int MyAmmo = MaxAmmo;
        public float MyReload;
        public float MyDizzy;

        public override int SnapshotEvery => 3;
        public override float HardLimit => 110f;

        public const float Duration = 90f;

        protected override void Build()
        {
            int n = Setup.Count;
            HX = 15f + n * 0.36f;
            HZ = HX * 0.54f;
            Count = 26 + n * 3;

            Flock = new Sheep[Count];
            Tracks = new Track[Count];
            for (int i = 0; i < Count; i++) Tracks[i] = new Track();

            Clovers = new Clover[4 + n / 4];
            for (int i = 0; i < 32; i++)
            {
                Ammo[i] = MaxAmmo;
                SheepOf[i] = -1;
            }
        }

        protected override void ServerStart()
        {
            var idx = new List<int>();
            for (int i = 0; i < Count; i++)
            {
                idx.Add(i);
                Flock[i] = new Sheep
                {
                    Pos = new V2(Dice.Range(-HX + 1, HX - 1), Dice.Range(-HZ + 1, HZ - 1)), Yaw = Dice.Range(-3f, 3f), Owner = -1,
                    Until = Dice.Range(10, 120)
                };
            }
            Dice.Shuffle(idx);
            for (int i = 0; i < Setup.Count; i++)
            {
                SheepOf[Setup.Slots[i]] = idx[i];
                Flock[idx[i]].Owner = Setup.Slots[i];
            }
            for (int i = 0; i < Clovers.Length; i++) Clovers[i] = new Clover { Pos = NewCloverSpot(i) };
        }

        private V2 NewCloverSpot(int self)
        {
            V2 p = V2.Zero;
            for (int t = 0; t < 40; t++)
            {
                p = new V2(Dice.Range(-HX + 2, HX - 2), Dice.Range(-HZ + 2, HZ - 2));
                bool ok = true;
                for (int i = 0; i < Clovers.Length; i++)
                    if (i != self && V2.Dist(Clovers[i].Pos, p) < 5f) ok = false;
                if (ok) break;
            }
            return p;
        }

        public int CloverAt(V2 p)
        {
            for (int i = 0; i < Clovers.Length; i++)
                if (Clovers[i].Back == 0 && V2.SqrDist(p, Clovers[i].Pos) < CloverR * CloverR) return i;
            return -1;
        }

        public override void OnInput(int slot, in InputFrame f)
        {
            _in[slot] = f;
        }

        /// <summary>Kommando: Farbbeutel auf eine Stelle der Wiese werfen.</summary>
        public override void OnCommand(int slot, NetReader r)
        {
            var p = new V2(r.Float(), r.Float());
            if (Tick < 60 || !Has(slot) || Ammo[slot] <= 0 || _dizzy[slot] > Tick) return;
            Throw(slot, p);
        }

        private void Throw(int slot, V2 p)
        {
            Ammo[slot]--;
            if (_reload[slot] == 0) _reload[slot] = Tick + ReloadTicks;
            int hit = -1;
            float best = 1.15f * 1.15f;
            for (int i = 0; i < Count; i++)
            {
                if (i == SheepOf[slot]) continue;
                float d = V2.SqrDist(Flock[i].Pos, p);
                if (d < best)
                {
                    best = d;
                    hit = i;
                }
            }
            var w = Ev(EvShot);
            w.Byte(slot);
            w.V2(p);
            w.UShort(hit < 0 ? 65535 : hit);
            w.Int(Tick);
            Send(w);

            if (hit < 0) return;
            int o = Flock[hit].Owner;
            if (o >= 0)
            {
                Points[slot] += 3;
                Points[o] = Math.Max(0, Points[o] - 1);
                Unmasked[slot]++;
                CaughtBy[o]++;

                var c = Ev(EvCaught);
                c.Byte(slot);
                c.Byte(o);
                c.UShort(hit);
                Send(c);

                // Enttarnt: Der Spieler schlüpft nach kurzer Benommenheit in ein anderes Schaf.
                Flock[hit].Owner = -1;
                Flock[hit].Mode = 3;
                Flock[hit].Until = Tick + 150;
                Flock[hit].Vel = V2.Zero;
                Flock[hit].Paint = Tick + 600;

                _dizzy[o] = Tick + 170;
                SheepOf[o] = -1;
                _eat[o] = 0;
            }
            else
            {
                Points[slot] = Math.Max(0, Points[slot] - 1);
                Flock[hit].Paint = Tick + 720;
                Flock[hit].Mode = 3;
                Flock[hit].Until = Tick + 60;
                Flock[hit].Vel = V2.Zero;
            }
        }

        public override void ServerTick()
        {
            const float dt = Proto.Dt;
            for (int i = 0; i < Clovers.Length; i++)
                if (Clovers[i].Back > 0 && Tick >= Clovers[i].Back)
                {
                    Clovers[i].Back = 0;
                    Clovers[i].Gen++;
                    Clovers[i].Pos = NewCloverSpot(i);
                    var w = Ev(EvClover);
                    WriteClovers(w);
                    Send(w);
                }
            foreach (int s in Setup.Slots)
            {
                if (_reload[s] > 0 && Tick >= _reload[s])
                {
                    Ammo[s]++;
                    _reload[s] = Ammo[s] < MaxAmmo ? Tick + ReloadTicks : 0;
                }
                if (SheepOf[s] < 0 && Tick >= _dizzy[s])
                {
                    int pick = -1;
                    for (int t = 0; t < 200 && pick < 0; t++)
                    {
                        int k = Dice.Range(0, Count);
                        if (Flock[k].Owner < 0 && Flock[k].Paint < Tick && Flock[k].Mode != 3) pick = k;
                    }
                    if (pick >= 0)
                    {
                        SheepOf[s] = pick;
                        Flock[pick].Owner = s;
                    }
                }
            }
            for (int i = 0; i < Count; i++)
            {
                ref Sheep a = ref Flock[i];
                if (a.Mode == 3)
                {
                    if (Tick >= a.Until)
                    {
                        a.Mode = 0;
                        a.Until = Tick + 20;
                    }
                    else continue;
                }
                V2 want;
                bool eat;
                if (a.Owner >= 0)
                {
                    var f = _in[a.Owner];
                    want = f.Move.SqrLen > 0.05f ? f.Move.Norm : V2.Zero;
                    eat = f.Has(InputFrame.A) && want == V2.Zero;
                    a.Trot = f.Has(InputFrame.B);
                }
                else
                {
                    if (Tick >= a.Until) Decide(ref a);
                    want = a.Mode == 1 ? a.Dir : V2.Zero;
                    eat = a.Mode == 2;
                }
                float sp = a.Trot ? TrotSpeed : WalkSpeed;
                a.Vel = Mx.Approach(a.Vel, want * sp, 14f * dt);
                a.Pos += a.Vel * dt;
                if (want != V2.Zero) a.Yaw = Mx.ApproachAngle(a.Yaw, want.Heading, 6f * dt);
                if (a.Owner >= 0) a.Mode = (byte)(eat ? 2 : want != V2.Zero ? 1 : 0);
                if (MathF.Abs(a.Pos.X) > HX - 0.7f)
                {
                    a.Pos.X = MathF.Sign(a.Pos.X) * (HX - 0.7f);
                    if (a.Owner < 0) a.Until = Math.Min(a.Until, Tick + 12);
                }
                if (MathF.Abs(a.Pos.Y) > HZ - 0.7f)
                {
                    a.Pos.Y = MathF.Sign(a.Pos.Y) * (HZ - 0.7f);
                    if (a.Owner < 0) a.Until = Math.Min(a.Until, Tick + 12);
                }
                if (a.Owner >= 0) Feed(a.Owner, a.Pos, eat);
            }
            // sanftes Auseinanderrücken
            for (int i = 0; i < Count; i++)
                for (int j = i + 1; j < Count; j++)
                {
                    V2 d = Flock[j].Pos - Flock[i].Pos;
                    float l2 = d.SqrLen;
                    if (l2 > 1.0f || l2 < 1e-6f) continue;

                    float l = MathF.Sqrt(l2);
                    V2 p = d * ((1f - l) * 0.12f / l);
                    Flock[i].Pos -= p;
                    Flock[j].Pos += p;
                }
            if (Tick % 30 == 0)
            {
                var w = Ev(EvPoints);
                foreach (int s in Setup.Slots) w.Byte(Math.Min(255, Points[s]));
                Send(w);
            }
            if (Time > Duration) Finish();
        }

        private void Feed(int slot, V2 pos, bool eating)
        {
            int c = CloverAt(pos);
            if (!eating || c < 0)
            {
                if (_eat[slot] > 0) _eat[slot] -= 2;
                return;
            }
            if (_eatAt[slot] != c)
            {
                _eatAt[slot] = c;
                _eat[slot] = 0;
            }
            if (++_eat[slot] < EatSeconds * 60) return;
            _eat[slot] = 0;
            Points[slot] += 2;
            Eaten[slot]++;

            Consume(c, slot);
        }

        private void Consume(int c, int slot)
        {
            Clovers[c].Back = Tick + 120;
            var w = Ev(EvEaten);
            w.Byte(c);
            w.Int(Clovers[c].Back);
            Send(w);

            if (slot >= 0)
            {
                var p = Ev(EvPoints);
                foreach (int s in Setup.Slots) p.Byte(Math.Min(255, Points[s]));
                Send(p);
            }
        }

        /// <summary>Verhalten der echten Schafe – absichtlich so ruckartig wie Tastatursteuerung.</summary>
        private void Decide(ref Sheep a)
        {
            float r = Dice.Float();
            a.Trot = false;
            int c = CloverAt(a.Pos);
            if (a.Mode == 2 && c >= 0 && Dice.Chance(0.10f)) Consume(c, -1);
            if (r < 0.50f)
            {
                a.Mode = 1;
                V2 goal = Dice.Chance(0.35f) ? Clovers[Dice.Range(0, Clovers.Length)].Pos - a.Pos : Dice.InCircle(1f);
                float oct = MathF.Round(MathF.Atan2(goal.Y, goal.X) / (Mx.Pi / 4)) * (Mx.Pi / 4);
                a.Dir = V2.FromAngle(oct);
                a.Until = Tick + Dice.Range(18, 150);
                a.Trot = Dice.Chance(0.10f);
            }
            else if (r < 0.78f)
            {
                a.Mode = 2;
                a.Until = Tick + Dice.Range(50, 190);
            }
            else
            {
                a.Mode = 0;
                a.Until = Tick + Dice.Range(15, 110);
            }
        }

        public override void WriteSnapshot(NetWriter w)
        {
            for (int i = 0; i < Count; i++)
            {
                ref Sheep a = ref Flock[i];
                w.Q16(a.Pos.X, -32, 32);
                w.Q16(a.Pos.Y, -32, 32);

                w.Byte((((int)MathF.Round(Mx.Mod(a.Yaw, Mx.Tau) / Mx.Tau * 32f) & 31) << 3) | (Lasts(a.Paint) ? 4 : 0) | a.Mode);
            }
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            for (int i = 0; i < Count; i++)
            {
                var p = new Pose { Pos = new V3(r.Q16(-32, 32), 0, r.Q16(-32, 32)) };
                int b = r.Byte();

                p.Yaw = Mx.Wrap((b >> 3) / 32f * Mx.Tau);
                p.Flags = (byte)(b & 7);
                Tracks[i].Add(tick, p);
            }
        }

        public override void WriteOwn(NetWriter w, int slot)
        {
            if (!Has(slot))
            {
                w.UShort(65535);
                w.Byte(0);
                w.Byte(0);
                w.Byte(0);
                w.Byte(0);
                return;
            }
            w.UShort(SheepOf[slot] < 0 ? 65535 : SheepOf[slot]);
            w.Byte((int)(255 * Mx.Clamp01(_eat[slot] / (EatSeconds * 60))));
            w.Byte(Ammo[slot]);

            w.Byte(_reload[slot] > 0 ? (int)(255 * Mx.Clamp01(1f - (_reload[slot] - Tick) / (float)ReloadTicks)) : 0);
            w.Byte(Lasts(_dizzy[slot]) ? Math.Min(255, _dizzy[slot] - Tick) : 0);
        }

        public override void ReadOwn(NetReader r, int tick, ushort ack)
        {
            int k = r.UShort();
            MySheep = k == 65535 ? -1 : k;
            MyEat = r.Byte() / 255f;
            MyAmmo = r.Byte();
            MyReload = r.Byte() / 255f;
            MyDizzy = r.Byte() / 60f;
        }

        private void WriteClovers(NetWriter w)
        {
            foreach (var c in Clovers)
            {
                w.V2(c.Pos);
                w.Byte(c.Gen);
                w.Int(c.Back);
            }
        }

        private void ReadClovers(NetReader r)
        {
            for (int i = 0; i < Clovers.Length; i++)
                Clovers[i] = new Clover { Pos = r.V2(), Gen = r.Byte(), Back = r.Int() };
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            WriteClovers(w);
            foreach (int s in Setup.Slots) w.Byte(Math.Min(255, Points[s]));
        }

        public override void ReadFull(NetReader r)
        {
            ReadClovers(r);
            foreach (int s in Setup.Slots) Points[s] = r.Byte();
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvShot:
                    {
                        int s = r.Byte();
                        var p = r.V2();
                        int hit = r.UShort();
                        r.Int();
                        Cue(CueShot, s, new V3(p, 0), hit == 65535 ? -1 : hit);
                        break;
                    }
                case EvCaught:
                    {
                        int s = r.Byte(), o = r.Byte(), k = r.UShort();
                        Unmasked[s % 32]++;
                        CaughtBy[o % 32]++;
                        Cue(CueCaught, s, k < Count ? Tracks[k].Last.Pos : V3.Zero, k, o);
                        break;
                    }
                case EvEaten:
                    {
                        int c = r.Byte();
                        int back = r.Int();
                        if (c < Clovers.Length)
                        {
                            Clovers[c].Back = back;
                            Cue(CueEaten, -1, new V3(Clovers[c].Pos, 0), c);
                        }
                        break;
                    }
                case EvClover: ReadClovers(r); break;
                case EvPoints:
                    foreach (int s in Setup.Slots) Points[s] = r.Byte();
                    break;
            }
        }

        // ---- Bots ----
        private readonly int[] _botUntil = new int[32], _botMode = new int[32];
        private readonly V2[] _botDir = new V2[32];
        private readonly int[] _suspect = new int[32], _suspectAt = new int[32];

        public override void BotThink(int slot, ref InputFrame f)
        {
            int me = SheepOf[slot];
            if (me < 0)
            {
                f.SetMove(V2.Zero);
                return;
            }
            V2 pos = Flock[me].Pos;
            if (Tick >= _botUntil[slot])
            {
                float r = Dice.Float();
                int c = CloverAt(pos);
                if (c >= 0)
                {
                    _botMode[slot] = 2;
                    _botUntil[slot] = Tick + Dice.Range(115, 150);
                }
                else if (r < 0.72f)
                {
                    _botMode[slot] = 1;
                    int near = 0;
                    for (int i = 1; i < Clovers.Length; i++)
                        if (Clovers[i].Back == 0 && V2.Dist(Clovers[i].Pos, pos) < V2.Dist(Clovers[near].Pos, pos))
                            near = i;

                    V2 g = Dice.Chance(0.7f) ? Clovers[near].Pos - pos : Dice.InCircle(1f);
                    float oct = MathF.Round(MathF.Atan2(g.Y, g.X) / (Mx.Pi / 4)) * (Mx.Pi / 4);
                    _botDir[slot] = V2.FromAngle(oct);
                    _botUntil[slot] = Tick + Dice.Range(20, 110);
                }
                else
                {
                    _botMode[slot] = Dice.Range(0, 3);
                    if (_botMode[slot] == 1) _botMode[slot] = 0;
                    _botUntil[slot] = Tick + Dice.Range(20, 90);
                }
            }
            if (_botMode[slot] == 1 && CloverAt(pos) >= 0 && Dice.Chance(0.08f)) _botUntil[slot] = Tick;
            f.SetMove(_botMode[slot] == 1 ? _botDir[slot] : V2.Zero);
            f.Set(InputFrame.A, _botMode[slot] == 2);
            f.Set(InputFrame.B, false);

            // Verdacht: Wer stand am Klee, als er verschwand?
            for (int i = 0; i < Clovers.Length; i++)
                if (Clovers[i].Back == Tick + 119 && Dice.Chance(0.25f + Host.BotSkill * 0.2f) && Tick > 300)
                {
                    int best = -1;
                    float bd = 9f;
                    for (int k = 0; k < Count; k++)
                    {
                        if (k == me || Flock[k].Mode != 2) continue;
                        float d = V2.SqrDist(Flock[k].Pos, Clovers[i].Pos);
                        if (d < bd)
                        {
                            bd = d;
                            best = k;
                        }
                    }

                    if (best >= 0)
                    {
                        _suspect[slot] = best;
                        _suspectAt[slot] = Tick + Dice.Range(30, 90);
                    }
                }
            if (_suspectAt[slot] > 0 && Tick >= _suspectAt[slot])
            {
                _suspectAt[slot] = 0;
                if (Ammo[slot] > 0 && _dizzy[slot] <= Tick)
                    Throw(slot, Flock[_suspect[slot]].Pos + Dice.InCircle(0.3f));
            }
        }

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                sheet.Set(s, Points[s], $"{N(Points[s], "Punkt", "Punkte")} · {Eaten[s]}× Klee");
            sheet.BonusForMax(Setup.Slots, s => Unmasked[s], 2, 2, "Meisterdetektiv");
        }
    }
}
