using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Mehrere Etagen aus Keksen. Der erste Tritt macht Risse, der zweite lässt den Keks zerfallen. Wer in die Milch fällt, ist raus.</summary>
    public sealed class Keksbruch : WalkGame
    {
        public const int EvCrack = 10, CueCrack = 10, CueFloor = 11;
        public const int CrackTicks = 30, StandTicks = 45;
        public int Floors = 3;
        public const float Size = 1.12f, FloorGap = 7.5f, MilkY = -5f, Thick = 0.55f;
        private static readonly float Sqrt3 = MathF.Sqrt(3f);

        public int Rings;
        public V2[] Cells;    // Mittelpunkte, für alle Etagen gleich
        private int[] _index;    // (q,r) -> Zelle
        private int[] _q, _r;
        public int[] CrackAt;    // je Etage*Zelle: Takt, ab dem der Keks zerfällt, 0 = noch ganz
        public byte[] Damage;    // 0 = heil, 1 = angeknackst, 2 = zerfällt
        private readonly int[] _on = new int[32], _onSince = new int[32];
        public readonly int[] Broken = new int[32];
        private readonly List<int> _batch = new List<int>();
        private readonly int[] _plan = new int[32];
        private readonly V2[] _planDir = new V2[32];

        public float FloorY(int floor) => (Floors - 1 - floor) * FloorGap;
        public int CellCount => Cells.Length;
        public override float HardLimit => 130f;

        protected override void Build()
        {
            Floors = Setup.Count > 8 ? 4 : 3;
            Tune.Speed = 6.8f;
            Tune.Jump = 9.4f;
            Tune.DashSpeed = 13f;
            Tune.DashCooldown = 90;
            Tune.Knock = 9f;
            Tune.KnockStun = 10;

            Rings = Mx.Clamp(3 + (int)MathF.Ceiling(MathF.Sqrt(Setup.Count) * 1.05f), 4, 9);
            var cells = new List<V2>();
            var qs = new List<int>();
            var rs = new List<int>();

            int side = Rings * 2 + 1;
            _index = new int[side * side];
            for (int i = 0; i < _index.Length; i++) _index[i] = -1;
            for (int q = -Rings; q <= Rings; q++)
                for (int r = -Rings; r <= Rings; r++)
                {
                    if (Math.Abs(q + r) > Rings) continue;
                    _index[(q + Rings) * side + r + Rings] = cells.Count;
                    cells.Add(new V2(Size * Sqrt3 * (q + r * 0.5f), Size * 1.5f * r));
                    qs.Add(q);
                    rs.Add(r);
                }
            Cells = cells.ToArray();
            _q = qs.ToArray();
            _r = rs.ToArray();

            CrackAt = new int[Cells.Length * Floors];
            Damage = new byte[Cells.Length * Floors];
        }

        /// <summary>Radius der Keksplatten (für Kamera und Kulisse).</summary>
        public float ArenaRadius => Rings * Size * Sqrt3 + Size;

        public int CellAt(V2 p)
        {
            float qf = (Sqrt3 / 3f * p.X - p.Y / 3f) / Size, rf = 2f / 3f * p.Y / Size, sf = -qf - rf;
            int q = (int)MathF.Round(qf), r = (int)MathF.Round(rf), s = (int)MathF.Round(sf);
            float dq = MathF.Abs(q - qf), dr = MathF.Abs(r - rf), ds = MathF.Abs(s - sf);
            if (dq > dr && dq > ds) q = -r - s;
            else if (dr > ds) r = -q - s;
            return Cell(q, r);
        }

        private int Cell(int q, int r) =>
            Math.Abs(q) > Rings || Math.Abs(r) > Rings || Math.Abs(q + r) > Rings ? -1 : _index[(q + Rings) * (Rings * 2 + 1) + r + Rings];

        public bool Solid(int floor, int cell)
        {
            if (cell < 0) return false;
            int c = CrackAt[floor * Cells.Length + cell];
            return c == 0 || Tick - c < CrackTicks;
        }

        public int FloorOf(float y)
        {
            for (int f = 0; f < Floors; f++)
                if (y > FloorY(f) - 1.2f) return f;
            return Floors;
        }

        protected override float GroundAt(in V3 p, float maxY)
        {
            int cell = CellAt(p.Flat);
            if (cell < 0) return NoGround;
            for (int f = 0; f < Floors; f++)
            {
                float y = FloorY(f);
                if (y <= maxY && Solid(f, cell)) return y;
            }
            return NoGround;
        }

        protected override void ServerStart()
        {
            // Start auf der obersten Etage, gleichmäßig verteilt
            var free = new List<int>();
            for (int i = 0; i < Cells.Length; i++) free.Add(i);
            Dice.Shuffle(free);
            var used = new List<V2>();
            foreach (int s in Setup.Slots)
            {
                float want = 4.2f;
                int pick = free[0];
                while (want > 0.5f)
                {
                    int k = free.FindIndex(c => used.TrueForAll(u => V2.Dist(u, Cells[c]) > want));
                    if (k >= 0)
                    {
                        pick = free[k];
                        free.RemoveAt(k);
                        break;
                    }
                    want *= 0.8f;
                }
                used.Add(Cells[pick]);
                Spawn(s, new V3(Cells[pick], FloorY(0)), Dice.Range(-3f, 3f));
            }
        }

        protected override void OnServerTick()
        {
            _batch.Clear();
            if (Tick > 90)
                foreach (int s in Setup.Slots)
                {
                    if (!Alive[s] || !Bodies[s].OnGround) continue;
                    int f = FloorOf(Bodies[s].Pos.Y), c = CellAt(Bodies[s].Pos.Flat);
                    if (f >= Floors || c < 0) continue;
                    int k = f * Cells.Length + c + 1;
                    // Schaden gibt es beim Betreten und noch einmal, wenn man zu lange stehen bleibt.
                    if (_on[s] != k)
                    {
                        _on[s] = k;
                        _onSince[s] = Tick;
                    }
                    else if (Tick - _onSince[s] < StandTicks) continue;
                    else _onSince[s] = Tick;
                    if (Crack(f, c, 1)) Broken[s]++;
                }
            // Nach einer Minute zerfallen die Kekse von selbst, damit jede Partie ein Ende findet.
            int late = Tick - 60 * 60;
            if (late > 0 && Tick % Math.Max(1, 12 - late / 200) == 0)
                for (int k = 0; k < 1 + late / 500; k++) Crack(Dice.Range(0, Floors), Dice.Range(0, Cells.Length), 2);
            if (_batch.Count > 0)
            {
                var w = Ev(EvCrack);
                w.Int(Tick);
                w.Byte(Math.Min(_batch.Count, 255));

                for (int i = 0; i < Math.Min(_batch.Count, 255); i++) w.UShort(_batch[i] | (Damage[_batch[i]] << 13));
                Send(w);
            }
            foreach (int s in Setup.Slots)
                if (Alive[s] && Bodies[s].Pos.Y < MilkY) Eliminate(s);
            int left = AliveCount;
            if (left == 0 || (left == 1 && Setup.Count > 1)) Finish();
        }

        /// <summary>Keks beschädigen; true, wenn er dadurch zerfällt.</summary>
        private bool Crack(int floor, int cell, int amount)
        {
            int i = floor * Cells.Length + cell;
            if (Damage[i] >= 2) return false;
            Damage[i] = (byte)Math.Min(2, Damage[i] + amount);
            if (Damage[i] == 2) CrackAt[i] = Tick;
            if (!_batch.Contains(i)) _batch.Add(i);
            return Damage[i] == 2;
        }

        public override void OnEvent(int type, NetReader r)
        {
            if (type != EvCrack)
            {
                base.OnEvent(type, r);
                return;
            }
            int t = r.Int(), n = r.Byte();
            for (int i = 0; i < n; i++)
            {
                int k = r.UShort();
                byte dmg = (byte)(k >> 13);
                k &= 0x1FFF;
                if (k >= CrackAt.Length) continue;

                Damage[k] = dmg;
                if (dmg >= 2) CrackAt[k] = t;
                Cue(CueCrack, -1, new V3(Cells[k % Cells.Length], FloorY(k / Cells.Length)), k, dmg);
            }
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            w.UShort(CrackAt.Length);
            foreach (int c in CrackAt) w.UShort(c);
            foreach (byte d in Damage) w.Byte(d);
        }

        public override void ReadFull(NetReader r)
        {
            int n = r.UShort();
            for (int i = 0; i < n; i++)
            {
                int c = r.UShort();
                if (i < CrackAt.Length) CrackAt[i] = c;
            }
            for (int i = 0; i < n; i++)
            {
                byte d = r.Byte();
                if (i < Damage.Length) Damage[i] = d;
            }
        }

        public override void BotThink(int slot, ref InputFrame f)
        {
            ref Body b = ref Bodies[slot];
            int floor = FloorOf(b.Pos.Y);
            if (floor >= Floors)
            {
                f.SetMove(V2.Zero);
                return;
            }
            if (Tick >= _plan[slot])
            {
                _plan[slot] = Tick + 8 + Dice.Range(0, 10 - Host.BotSkill * 4);
                float best = -1e9f;
                V2 dir = V2.Zero;
                for (int k = 0; k < 12; k++)
                {
                    var d = V2.FromAngle(k * Mx.Tau / 12f + 0.1f);
                    float score = Dice.Range(0f, 1.6f - Host.BotSkill * 0.5f);
                    for (int st = 1; st <= 5; st++)
                    {
                        int c = CellAt(b.Pos.Flat + d * (st * 1.5f));
                        if (c < 0)
                        {
                            score -= 2.5f / st;
                            continue;
                        }
                        int cr = CrackAt[floor * Cells.Length + c];
                        score += cr != 0 ? -1.4f / st : Damage[floor * Cells.Length + c] == 0 ? 1.5f / st : 0.7f / st;
                    }
                    score += V2.Dot(d, _planDir[slot]) * 0.4f;
                    if (score > best)
                    {
                        best = score;
                        dir = d;
                    }
                }
                _planDir[slot] = dir;
            }
            Walk(ref f, _planDir[slot]);
            int next = CellAt(b.Pos.Flat + _planDir[slot] * 1.0f);
            f.Set(InputFrame.A, b.OnGround && (next < 0 || !Solid(floor, next)) || (f.Has(InputFrame.A) && b.Vel.Y > 0));
            f.Set(InputFrame.B, Dice.Chance(0.003f));
        }

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                sheet.Set(s, SurvivalKey(s), Alive[s] ? "Trocken geblieben!" : Secs(OutTick[s] * Proto.Dt) + " überlebt");
            sheet.BonusForMax(Setup.Slots, s => Broken[s], 5, 2, "Krümelkönig");
        }
    }
}
