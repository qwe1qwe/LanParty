using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Ein Lied mit Notenblatt. Audiodatei und Noten stammen aus demselben Generator (Tools/musik) und passen exakt zusammen.</summary>
    public sealed class Song
    {
        public string Name, Clip;
        public float Bpm, Length;
        public float[] Times;
        public byte[] Lanes;    // 0 links, 1 runter, 2 hoch, 3 rechts
    }

    /// <summary>Rhythmusspiel: Pfeile im Takt drücken. Alle tanzen gleichzeitig auf der Bühne.</summary>
    public sealed class Taktlos : Minigame
    {
        public enum Judge : byte { None, Perfect, Good, Okay, Miss, Stray }

        public const float Lead = 2.2f, WinPerfect = 0.045f, WinGood = 0.09f, WinOkay = 0.14f, Late = 0.5f;
        public Song Song;

        public readonly int[] Score = new int[32], Combo = new int[32], BestCombo = new int[32], Perfects = new int[32],
            Misses = new int[32];

        public readonly Judge[] LastJudge = new Judge[32];
        public readonly byte[] JudgeCount = new byte[32];
        private readonly byte[][] _judged = new byte[32][];
        private readonly int[] _cursor = new int[32];
        private readonly int[] _botNote = new int[32];

        public override int SnapshotEvery => Proto.MaxSnapshotGap;
        public override float HardLimit => 120f;

        protected override void Build()
        {
            Song = SongBook.All[Rng.Range(0, SongBook.All.Length)];
            foreach (int s in Setup.Slots) _judged[s] = new byte[Song.Times.Length];
        }

        /// <summary>Position im Lied (Sekunden); negativ im Vorlauf.</summary>
        public float SongTime(float tick) => tick * Proto.Dt - Lead;

        public static Judge Rate(float offset)
        {
            float a = MathF.Abs(offset);
            return a <= WinPerfect ? Judge.Perfect : a <= WinGood ? Judge.Good : a <= WinOkay ? Judge.Okay : Judge.Miss;
        }

        /// <summary>Befehl: 0 = Treffer (Note, Abweichung), 1 = Fehlgriff.</summary>
        public override void OnCommand(int slot, NetReader r)
        {
            if (!Has(slot)) return;
            if (r.Byte() == 1)
            {
                Combo[slot] = 0;
                Score[slot] = Math.Max(0, Score[slot] - 20);
                Show(slot, Judge.Stray);
                return;
            }
            int note = r.UShort();
            float off = r.Short() / 1000f;
            if (note >= Song.Times.Length || _judged[slot][note] != 0) return;
            float now = SongTime(Tick);
            // Plausibel? Der behauptete Zeitpunkt darf nicht in der Zukunft und nicht zu lange zurück liegen.
            float at = Song.Times[note] + off;
            if (at > now + 0.12f || at < now - Late) return;
            var j = Rate(off);
            if (j == Judge.Miss) return;

            _judged[slot][note] = (byte)j;
            Advance(slot, now);
            Show(slot, j);
        }

        private void Show(int slot, Judge j)
        {
            LastJudge[slot] = j;
            JudgeCount[slot]++;
        }

        private void Advance(int slot, float now)
        {
            var t = Song.Times;
            var js = _judged[slot];
            while (_cursor[slot] < t.Length)
            {
                int i = _cursor[slot];
                var j = (Judge)js[i];
                if (j == Judge.None)
                {
                    if (now < t[i] + Late) return;
                    j = Judge.Miss;
                    js[i] = (byte)j;
                    Show(slot, j);
                }
                _cursor[slot]++;
                if (j == Judge.Miss)
                {
                    Combo[slot] = 0;
                    Misses[slot]++;
                    continue;
                }
                Combo[slot]++;
                BestCombo[slot] = Math.Max(BestCombo[slot], Combo[slot]);
                if (j == Judge.Perfect) Perfects[slot]++;

                int b = j == Judge.Perfect ? 100 : j == Judge.Good ? 65 : 35;
                Score[slot] += (int)(b * (1f + Math.Min(Combo[slot], 40) / 40f));
            }
        }

        public override void ServerTick()
        {
            float now = SongTime(Tick);
            foreach (int s in Setup.Slots) Advance(s, now);
            if (now > Song.Length) Finish();
        }

        public override void WriteSnapshot(NetWriter w)
        {
            foreach (int s in Setup.Slots)
            {
                w.UShort(Math.Min(65535, Score[s] / 2));
                w.Byte(Math.Min(255, Combo[s]));
                w.Byte(Math.Min(255, BestCombo[s]));
                w.Byte((int)LastJudge[s] | (JudgeCount[s] << 3));
            }
        }

        public override void ReadSnapshot(NetReader r, int tick)
        {
            foreach (int s in Setup.Slots)
            {
                Score[s] = r.UShort() * 2;
                Combo[s] = r.Byte();
                BestCombo[s] = r.Byte();
                int b = r.Byte();
                var j = (Judge)(b & 7);
                byte c = (byte)(b >> 3);

                if (c != JudgeCount[s])
                {
                    JudgeCount[s] = c;
                    LastJudge[s] = j;
                    Cue(1, s, V3.Zero, (int)j);
                }
            }
        }

        public override void BotThink(int slot, ref InputFrame f)
        {
            float now = SongTime(Tick);
            var t = Song.Times;
            while (_botNote[slot] < t.Length && now >= t[_botNote[slot]])
            {
                int i = _botNote[slot]++;
                float r = Dice.Float();
                float sk = Host.BotSkill * 0.13f + ((slot * 7) % 5) * 0.02f;

                if (_judged[slot][i] != 0) continue;
                var j = r < 0.30f + sk * 1.6f ? Judge.Perfect : r < 0.68f + sk ? Judge.Good : r < 0.86f + sk * 0.5f ? Judge.Okay : Judge.None;
                if (j == Judge.None) continue;
                _judged[slot][i] = (byte)j;
                Advance(slot, now);
                Show(slot, j);
            }
        }

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots) sheet.Set(s, Score[s], $"{Score[s]} Punkte · Serie {BestCombo[s]}");
            foreach (int s in Setup.Slots)
                if (BestCombo[s] == Song.Times.Length) sheet.Bonus(s, 3, "Komplett fehlerfrei");
            sheet.BonusForMax(Setup.Slots, s => BestCombo[s], 12, 2, "Längste Serie");
        }
    }
}
