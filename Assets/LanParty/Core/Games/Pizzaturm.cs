using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Pizzakartons stapeln: Der Karton schwingt hin und her, ein Tastendruck setzt ihn ab. Überstand wird abgeschnitten.</summary>
    public sealed class Pizzaturm : Minigame
    {
        public struct Layer
        {
            public float X, Z, W, D;
            public bool Perfect;
        }

        public sealed class Tower
        {
            public readonly List<Layer> Layers = new List<Layer>();
            public int Height, Perfects, Streak, BestStreak, Misses;
            public float Clock;    // Clock: Spielzeit, zu der der aktuelle Karton losfuhr

            public Layer Top => Layers[Layers.Count - 1];
        }

        public const int EvDrop = 10, CueDrop = 1, CuePerfect = 2, CueMiss = 3;
        public const float Duration = 50f, Start = 3.2f, Amp = 4.2f, Tol = 0.11f, Settle = 0.16f, MissPause = 0.9f;
        public readonly Tower[] Towers = new Tower[32];
        private readonly float[] _botDrop = new float[32];

        public override float HardLimit => 60f;
        public override int SnapshotEvery => Proto.MaxSnapshotGap;

        protected override void Build()
        {
            foreach (int s in Setup.Slots)
            {
                var t = new Tower();
                t.Layers.Add(new Layer { W = Start, D = Start });
                Towers[s] = t;
            }
        }

        /// <summary>true = der Karton pendelt entlang X, sonst entlang Z.</summary>
        public static bool AlongX(int height) => height % 2 == 0;
        public static float Period(int height) => MathF.Max(1.15f, 2.7f - height * 0.045f);

        /// <summary>Auslenkung des schwingenden Kartons, t Sekunden nach seinem Start (Dreieckswelle, Beginn am Rand).</summary>
        public static float Swing(int height, float t)
        {
            float p = Period(height), k = Mx.Mod(t / p + 0.25f, 1f);
            float tri = k < 0.5f ? 1f - 4f * MathF.Abs(k - 0.25f) : -1f + 4f * MathF.Abs(k - 0.75f);
            return tri * Amp * ((height / 2) % 2 == 0 ? 1 : -1);
        }

        public enum Outcome { Cut, Perfect, Miss }

        /// <summary>Karton t Sekunden nach dem Start absetzen. Dieselbe Rechnung läuft beim Spieler (sofort) und auf dem Server (verbindlich).</summary>
        public static Outcome Drop(Tower tw, float t, out Layer placed, out Layer scrap)
        {
            var top = tw.Top;
            float off = Swing(tw.Height, t);
            bool x = AlongX(tw.Height);
            float size = x ? top.W : top.D;

            placed = top;
            scrap = default;
            float a = MathF.Abs(off);

            if (a < Tol)
            {
                tw.Streak++;
                tw.Perfects++;
                tw.BestStreak = Math.Max(tw.BestStreak, tw.Streak);
                placed.Perfect = true;

                if (tw.Streak >= 3)
                {
                    placed.W = MathF.Min(Start, placed.W + 0.16f);
                    placed.D = MathF.Min(Start, placed.D + 0.16f);
                }
                tw.Layers.Add(placed);
                tw.Height++;
                tw.Clock += t + Settle;
                return Outcome.Perfect;
            }
            placed.Perfect = false;
            if (a > size - 0.12f)
            {
                scrap = top;
                if (x) scrap.X += off;
                else scrap.Z += off;

                tw.Streak = 0;
                tw.Misses++;
                tw.Clock += t + MissPause;

                for (int i = 0; i < 2 && tw.Layers.Count > 1; i++)
                {
                    tw.Layers.RemoveAt(tw.Layers.Count - 1);
                    tw.Height--;
                }
                return Outcome.Miss;
            }
            tw.Streak = 0;
            float keep = size - a;
            scrap = top;
            if (x)
            {
                placed.W = keep;
                placed.X = top.X + off / 2;
                scrap.W = a;
                scrap.X = top.X + MathF.Sign(off) * (size + a) / 2;
            }
            else
            {
                placed.D = keep;
                placed.Z = top.Z + off / 2;
                scrap.D = a;
                scrap.Z = top.Z + MathF.Sign(off) * (size + a) / 2;
            }
            tw.Layers.Add(placed);
            tw.Height++;
            tw.Clock += t + Settle;
            return Outcome.Cut;
        }

        public override void OnCommand(int slot, NetReader r)
        {
            int height = r.UShort();
            float t = r.Float();
            if (!Has(slot) || Tick < 0 || Finished) return;
            var tw = Towers[slot];
            if (height != tw.Height || t < 0) return;
            // Die gemeldete Zeit muss zur Serverzeit passen (Netzwerklaufzeit eingerechnet).
            float claimed = tw.Clock + t;
            if (claimed > Time + 0.12f || claimed < Time - 0.5f) t = MathF.Max(0, Time - tw.Clock);
            Apply(slot, t);
        }

        private void Apply(int slot, float t)
        {
            var o = Drop(Towers[slot], t, out _, out _);
            var w = Ev(EvDrop);
            w.Byte(slot);
            w.Float(t);
            w.Byte((byte)o);
            w.UShort(Towers[slot].Height);
            Send(w);
        }

        public override void ServerTick()
        {
            if (Time >= Duration) Finish();
        }

        public override void OnEvent(int type, NetReader r)
        {
            if (type != EvDrop) return;
            int s = r.Byte();
            float t = r.Float();
            var o = (Outcome)r.Byte();
            int h = r.UShort();

            if (s == LocalSlot && Local)
            {
                if (Expect.Count == 0 || Expect.Dequeue() != h) WantResync = true;
                return;
            }    // eigene Züge sind schon sichtbar
            var tw = Towers[s];
            if (tw == null) return;
            var res = Drop(tw, t, out var placed, out var scrap);
            Cue(res == Outcome.Perfect ? CuePerfect : res == Outcome.Miss ? CueMiss : CueDrop, s, new V3(scrap.X, tw.Height, scrap.Z),
                scrap.W * 100 + scrap.D);
            if (tw.Height != h) WantResync = true;
        }

        /// <summary>Client zeigt eigene Züge sofort an und ignoriert das Echo des Servers.</summary>
        public bool Local;
        public bool WantResync;

        /// <summary>Turmhöhen nach den eigenen, noch unbestätigten Zügen.</summary>
        public readonly Queue<int> Expect = new Queue<int>();

        public override void WriteFull(NetWriter w, int slot)
        {
            foreach (int s in Setup.Slots)
            {
                var t = Towers[s];
                w.UShort(t.Height);
                w.Float(t.Clock);
                w.Byte(Math.Min(255, t.Perfects));
                w.Byte(Math.Min(255, t.Streak));
                w.Byte(Math.Min(255, t.BestStreak));

                int keep = Math.Min(16, t.Layers.Count);
                w.Byte(keep);
                for (int i = t.Layers.Count - keep; i < t.Layers.Count; i++)
                {
                    var l = t.Layers[i];
                    w.Float(l.X);
                    w.Float(l.Z);
                    w.Float(l.W);
                    w.Float(l.D);
                    w.Bool(l.Perfect);
                }
            }
        }

        public override void ReadFull(NetReader r)
        {
            WantResync = false;
            Expect.Clear();
            foreach (int s in Setup.Slots)
            {
                var t = Towers[s];
                t.Height = r.UShort();
                t.Clock = r.Float();
                t.Perfects = r.Byte();
                t.Streak = r.Byte();
                t.BestStreak = r.Byte();
                int keep = r.Byte();

                var top = new List<Layer>();
                for (int i = 0; i < keep; i++)
                    top.Add(new Layer { X = r.Float(), Z = r.Float(), W = r.Float(), D = r.Float(), Perfect = r.Bool() });
                t.Layers.Clear();
                int missing = t.Height + 1 - keep;
                for (int i = 0; i < missing; i++) t.Layers.Add(new Layer { W = Start, D = Start });
                t.Layers.AddRange(top);
                if (t.Layers.Count == 0) t.Layers.Add(new Layer { W = Start, D = Start });
            }
        }

        public override void BotThink(int slot, ref InputFrame f)
        {
            if (Tick < 1) return;
            var tw = Towers[slot];
            float t = Time - tw.Clock;
            if (t < 0)
            {
                _botDrop[slot] = 0;
                return;
            }

            if (_botDrop[slot] <= 0)
            {
                // Nächster Nulldurchgang plus menschlicher Fehler
                float p = Period(tw.Height);
                float sigma = 0.075f - Host.BotSkill * 0.022f;
                float err = (Dice.Float() + Dice.Float() + Dice.Float() - 1.5f) * sigma * 1.4f;
                _botDrop[slot] = MathF.Max(0.05f, p * (Dice.Chance(0.5f) ? 0.25f : 0.75f) + err);
            }
            if (t >= _botDrop[slot])
            {
                _botDrop[slot] = 0;
                Apply(slot, t);
            }
        }

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                sheet.Set(s, Towers[s].Height * 1000 + Towers[s].Perfects,
                    $"{N(Towers[s].Height, "Karton", "Kartons")} · {Towers[s].Perfects}× perfekt");
            sheet.BonusForMax(Setup.Slots, s => Towers[s].BestStreak, 4, 2, "Perfekte Serie");
        }
    }
}
