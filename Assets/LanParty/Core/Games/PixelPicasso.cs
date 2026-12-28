using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Bild kurz ansehen, dann aus dem Gedächtnis nachpixeln. Danach hängt alles in der Galerie.</summary>
    public sealed class PixelPicasso : Minigame
    {
        public enum Stage : byte { Look, Draw, Gallery }

        public const int EvStage = 10, EvGallery = 11, CueStage = 1;
        public const int Size = PixelMotive.Size, Cells = Size * Size, RoundCount = 2;
        public const int LookTicks = 60 * 6, DrawTicks = 60 * 32, GalleryTicks = 60 * 8;

        public int[] Motifs;
        public Stage State = Stage.Look;
        public int StageEnd, RoundNo;
        public readonly byte[][] Canvas = new byte[32][];
        public readonly int[] Percent = new int[32], Total = new int[32], Best = new int[32];
        public readonly bool[] Done = new bool[32];
        private readonly List<int>[] _botPlan = new List<int>[32];
        private readonly int[] _botNext = new int[32];

        public override float HardLimit => 120f;
        public override int SnapshotEvery => Proto.MaxSnapshotGap;

        protected override void Build()
        {
            var pool = new List<int>();
            for (int i = 0; i < PixelMotive.All.Length; i++) pool.Add(i);
            Rng.Shuffle(pool);

            Motifs = new[] { pool[0], pool[1] };
            foreach (int s in Setup.Slots) Canvas[s] = new byte[Cells];
            StageEnd = LookTicks;
        }

        public byte[] Target => PixelMotive.Cells(Motifs[Math.Min(RoundNo, RoundCount - 1)]);
        public string TargetName => PixelMotive.All[Motifs[Math.Min(RoundNo, RoundCount - 1)]].Name;

        /// <summary>Befehle: 0 = Felder malen (Anzahl, dann Feld/Farbe), 1 = alles löschen, 2 = fertig.</summary>
        public override void OnCommand(int slot, NetReader r)
        {
            if (!Has(slot) || State != Stage.Draw) return;
            int k = r.Byte();
            if (k == 0)
            {
                int n = r.Byte();
                for (int i = 0; i < n; i++)
                {
                    int c = r.Byte(), col = r.Byte();
                    if (c < Cells && col < PixelMotive.Palette.Length) Canvas[slot][c] = (byte)col;
                }
                Done[slot] = false;
            }
            else if (k == 1)
            {
                Array.Clear(Canvas[slot], 0, Cells);
                Done[slot] = false;
            }
            else if (k == 2) Done[slot] = true;
        }

        /// <summary>Ähnlichkeit in Prozent. Kleine Verschiebungen kosten nur wenig, falsche Farbe zählt halb.</summary>
        public static int Compare(byte[] motif, byte[] canvas)
        {
            float best = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    float got = 0, max = 0, wrong = 0;
                    for (int y = 0; y < Size; y++)
                        for (int x = 0; x < Size; x++)
                        {
                            int m = motif[y * Size + x];
                            int sx = x + dx, sy = y + dy;
                            int c = sx < 0 || sy < 0 || sx >= Size || sy >= Size ? 0 : canvas[sy * Size + sx];
                            if (m != 0)
                            {
                                max += 1;
                                if (c == m) got += 1;
                                else if (c != 0) got += 0.4f;
                            }
                            else if (c != 0) wrong += 0.6f;
                        }
                    float v = (got - wrong) / MathF.Max(1, max) - (dx != 0 || dy != 0 ? 0.04f : 0f);
                    best = MathF.Max(best, v);
                }
            return Mx.Clamp((int)MathF.Round(best * 100f), 0, 100);
        }

        public override void ServerTick()
        {
            if (Tick < StageEnd)
            {
                if (State == Stage.Draw && Tick % 10 == 0 && StageEnd - Tick > 90)
                {
                    bool all = true;
                    foreach (int s in Setup.Slots)
                        if (!Done[s] && (Host.IsOnline(s) || Host.IsBot(s))) all = false;
                    if (all) StageEnd = Tick + 30;
                }
                return;
            }
            if (State == Stage.Look)
            {
                State = Stage.Draw;
                StageEnd = Tick + DrawTicks;
                foreach (int s in Setup.Slots)
                {
                    Array.Clear(Canvas[s], 0, Cells);
                    Done[s] = false;
                }
            }
            else if (State == Stage.Draw)
            {
                State = Stage.Gallery;
                StageEnd = Tick + GalleryTicks;
                foreach (int s in Setup.Slots)
                {
                    Percent[s] = Compare(Target, Canvas[s]);
                    Total[s] += Percent[s];
                    Best[s] = Math.Max(Best[s], Percent[s]);
                }
                var g = Ev(EvGallery);
                WriteGallery(g);
                Send(g);
            }
            else
            {
                if (++RoundNo >= RoundCount)
                {
                    Finish();
                    return;
                }
                State = Stage.Look;
                StageEnd = Tick + LookTicks;
            }
            var w = Ev(EvStage);
            w.Byte((byte)State);
            w.Int(StageEnd);
            w.Byte(RoundNo);
            Send(w);
        }

        private void WriteGallery(NetWriter w)
        {
            foreach (int s in Setup.Slots)
            {
                w.Byte(Percent[s]);
                w.Byte(Total[s]);
                for (int i = 0; i < Cells; i += 2) w.Byte(Canvas[s][i] | (Canvas[s][i + 1] << 4));
            }
        }

        private void ReadGallery(NetReader r)
        {
            foreach (int s in Setup.Slots)
            {
                Percent[s] = r.Byte();
                Total[s] = r.Byte();
                for (int i = 0; i < Cells; i += 2)
                {
                    int b = r.Byte();
                    Canvas[s][i] = (byte)Math.Min(b & 15, 10);
                    Canvas[s][i + 1] = (byte)Math.Min(b >> 4, 10);
                }
            }
        }

        public override void OnEvent(int type, NetReader r)
        {
            if (type == EvGallery) ReadGallery(r);
            else if (type == EvStage)
            {
                State = (Stage)r.Byte();
                StageEnd = r.Int();
                RoundNo = r.Byte();

                if (State == Stage.Draw)
                    foreach (int s in Setup.Slots)
                    {
                        Array.Clear(Canvas[s], 0, Cells);
                        Done[s] = false;
                    }
                Cue(CueStage, -1, V3.Zero, (int)State);
            }
        }

        public override void WriteSnapshot(NetWriter w)
        {
            w.Int(StageEnd);
            uint m = 0;
            foreach (int s in Setup.Slots)
                if (Done[s]) m |= 1u << s;
            w.UInt(m);
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            StageEnd = r.Int();
            uint m = r.UInt();
            foreach (int s in Setup.Slots)
                if (s != LocalSlot) Done[s] = (m & (1u << s)) != 0;
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            w.Byte((byte)State);
            w.Int(StageEnd);
            w.Byte(RoundNo);
            WriteGallery(w);
        }

        public override void ReadFull(NetReader r)
        {
            State = (Stage)r.Byte();
            StageEnd = r.Int();
            RoundNo = r.Byte();
            ReadGallery(r);
        }

        public override void BotThink(int slot, ref InputFrame f)
        {
            if (State != Stage.Draw)
            {
                _botPlan[slot] = null;
                return;
            }
            if (_botPlan[slot] == null)
            {
                var l = new List<int>();
                var m = Target;
                for (int i = 0; i < Cells; i++)
                    if (m[i] != 0) l.Add(i);

                if (Dice.Chance(0.5f)) Dice.Shuffle(l);
                _botPlan[slot] = l;
                _botNext[slot] = Tick + Dice.Range(20, 90);
            }
            if (Tick < _botNext[slot]) return;
            var plan = _botPlan[slot];
            if (plan.Count == 0)
            {
                Done[slot] = true;
                return;
            }

            _botNext[slot] = Tick + Dice.Range(5, 26 - Host.BotSkill * 6);
            int c = plan[0];
            plan.RemoveAt(0);

            float slip = 0.34f - Host.BotSkill * 0.1f;
            int col = Target[c];
            if (Dice.Chance(slip * 0.5f)) return;
            if (Dice.Chance(slip * 0.35f)) c = Mx.Clamp(c + Dice.Range(-1, 2), 0, Cells - 1);
            if (Dice.Chance(slip * 0.4f)) col = Dice.Range(1, PixelMotive.Palette.Length);
            Canvas[slot][c] = (byte)col;
        }

        public override bool Busy(int slot) => State != Stage.Draw || !Done[slot];

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots) sheet.Set(s, Total[s], $"Ø {Total[s] / (float)RoundCount:0} % getroffen");
            foreach (int s in Setup.Slots)
                if (Best[s] == 100) sheet.Bonus(s, 3, "Meisterwerk: 100 %");
        }
    }
}
