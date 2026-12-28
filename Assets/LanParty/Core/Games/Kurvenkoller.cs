using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Kopf einer Linie. Exakter Zustand für Server und Vorhersage.</summary>
    public struct CurveHead
    {
        public V2 Pos;
        public float Ang;
        public int Dist;    // Dist: gefahrene Schritte (steuert die Lücken)
        public short Fast, Slow, Thin, Thick, Reverse, Ghost;    // Restlaufzeiten der Effekte in Schritten

        public void Write(NetWriter w)
        {
            w.V2(Pos);
            w.Float(Ang);
            w.Int(Dist);
            w.Short(Fast);
            w.Short(Slow);
            w.Short(Thin);
            w.Short(Thick);
            w.Short(Reverse);
            w.Short(Ghost);
        }

        public static CurveHead Read(NetReader r) => new CurveHead
            {
                Pos = r.V2(), Ang = r.Float(), Dist = r.Int(), Fast = r.Short(), Slow = r.Short(), Thin = r.Short(),
                Thick = r.Short(),
                Reverse = r.Short(), Ghost = r.Short()
            };

        public static bool Same(CurveHead a, CurveHead b) =>
            (a.Pos - b.Pos).SqrLen < 1e-4f && MathF.Abs(a.Ang - b.Ang) < 1e-3f && a.Dist == b.Dist && a.Ghost == b.Ghost && a.Fast == b.Fast
                && a.Slow == b.Slow && a.Reverse == b.Reverse && a.Thin == b.Thin;
    }

    /// <summary>„Achtung, Kurve!“ in Neon: Linien ziehen, Lücken nutzen, nirgends anecken. Mehrere kurze Durchgänge.</summary>
    public sealed class Kurvenkoller : Minigame
    {
        public enum Item : byte { Ghost, Thin, Slow, Fast, Reverse, Thick, Erase }

        public struct Pickup
        {
            public byte Id;
            public Item Kind;
            public V2 Pos;
        }

        public struct Dot
        {
            public V2 Pos;
            public byte Rad;
            public bool Gap;
        }

        public const int EvPoints = 10, EvDead = 11, EvItem = 12, EvTake = 13, EvHeat = 14, EvHeatEnd = 15;
        public const int CueDead = 1, CueTake = 2, CueHeat = 3, CueHeatEnd = 4;
        public const float Speed = 21f, Turn = 2.95f, ItemR = 3.1f;

        public float W, H;
        public readonly CurveHead[] Heads = new CurveHead[32];
        public readonly bool[] Alive = new bool[32];
        public readonly int[] Score = new int[32], HeatWins = new int[32];
        public readonly List<Dot>[] Trails = new List<Dot>[32];    // Client: komplette Linien für die Darstellung
        public readonly List<Pickup> Items = new List<Pickup>();
        public int Heat, HeatStart, HeatEnd;
        public bool Running;
        public int TrailVersion;    // zählt hoch, wenn alle Linien gelöscht wurden
        public readonly Predictor<CurveHead> Mine;

        private const float Cell = 0.25f;
        private int _gw, _gh;
        private byte[] _own;
        private ushort[] _when;
        private readonly InputFrame[] _in = new InputFrame[32];
        private byte _nextItem;
        private int _nextItemAt;
        private int _deadThisHeat;

        public override int SnapshotEvery => 2;
        public override float HardLimit => 200f;

        public Kurvenkoller()
        {
            Mine = new Predictor<CurveHead>(StepHead, h => new V3(h.Pos.X, h.Pos.Y, 0));
            for (int i = 0; i < 32; i++) Trails[i] = new List<Dot>();
        }

        protected override void Build()
        {
            float k = 1f + (Setup.Count - 2) / 30f * 0.95f;
            W = 160f * k;
            H = 86f * k;
            foreach (int s in Setup.Slots) Alive[s] = false;
        }

        public static float RadiusOf(in CurveHead h) => h.Thin > 0 ? 0.35f : h.Thick > 0 ? 1.7f : 0.75f;
        public static bool GapAt(in CurveHead h) => h.Ghost > 0 || h.Dist < 30 || h.Dist % 165 > 148;

        /// <summary>Ein Schritt eines Linienkopfes – identisch auf Server und Client.</summary>
        public static void StepHead(ref CurveHead h, in InputFrame f)
        {
            float steer = Mx.Clamp(f.MoveX / 127f, -1f, 1f);
            if (h.Reverse > 0) steer = -steer;
            float speed = Speed * (h.Fast > 0 ? 1.65f : 1f) * (h.Slow > 0 ? 0.62f : 1f);
            float turn = Turn * (h.Thin > 0 ? 1.35f : 1f) * (h.Fast > 0 ? 1.15f : 1f);
            h.Ang = Mx.Wrap(h.Ang - steer * turn * Proto.Dt);
            h.Pos += V2.FromAngle(h.Ang) * (speed * Proto.Dt);
            h.Dist++;
            if (h.Fast > 0) h.Fast--;
            if (h.Slow > 0) h.Slow--;
            if (h.Thin > 0) h.Thin--;
            if (h.Thick > 0) h.Thick--;
            if (h.Reverse > 0) h.Reverse--;
            if (h.Ghost > 0) h.Ghost--;
        }

        protected override void ServerStart()
        {
            _gw = (int)(W / Cell) + 1;
            _gh = (int)(H / Cell) + 1;
            _own = new byte[_gw * _gh];
            _when = new ushort[_gw * _gh];

            StartHeat(0);
        }

        private void StartHeat(int at)
        {
            Heat++;
            HeatStart = at;
            Running = true;
            _deadThisHeat = 0;
            Items.Clear();
            Array.Clear(_own, 0, _own.Length);

            _nextItemAt = at + 200;
            HeatEnd = 0;
            var sl = (int[])Setup.Slots.Clone();
            Dice.Shuffle(sl);
            // Startplätze im Raster, Blickrichtung zur Mitte
            int cols = Math.Max(2, (int)MathF.Ceiling(MathF.Sqrt(sl.Length * W / H))), rows = Mx.CeilDiv(sl.Length, cols);
            for (int i = 0; i < sl.Length; i++)
            {
                float x = (i % cols + 0.5f + Dice.Range(-0.2f, 0.2f)) / cols * (W - 24) + 12,
                    y = (i / cols + 0.5f + Dice.Range(-0.2f, 0.2f)) / rows * (H - 20) + 10;
                var p = new V2(x, y);
                V2 c = new V2(W / 2, H / 2) - p;
                float a = c.Len < 6 ? Dice.Range(0f, Mx.Tau) : MathF.Atan2(c.Y, c.X) + Dice.Range(-0.9f, 0.9f);
                Heads[sl[i]] = new CurveHead { Pos = p, Ang = Mx.Wrap(a) };
                Alive[sl[i]] = true;
            }
            var w = Ev(EvHeat);
            WriteHeat(w);
            Send(w);
        }

        private void WriteHeat(NetWriter w)
        {
            w.Byte(Heat);
            w.Int(HeatStart);
            foreach (int s in Setup.Slots)
            {
                w.Bool(Alive[s]);
                Heads[s].Write(w);
            }
        }

        /// <summary>Alle stehen eine Sekunde still, damit jeder seine Linie findet.</summary>
        public bool Frozen(int tick) => tick < HeatStart + (Heat > 1 ? 90 : 40);

        public override void OnInput(int slot, in InputFrame f)
        {
            _in[slot] = f;
            if (!Alive[slot] || !Running || Frozen(Tick)) return;
            ref CurveHead h = ref Heads[slot];
            V2 from = h.Pos;
            StepHead(ref h, f);
            float rad = RadiusOf(h);
            if (h.Pos.X < rad || h.Pos.Y < rad || h.Pos.X > W - rad || h.Pos.Y > H - rad)
            {
                Kill(slot);
                return;
            }
            if (h.Ghost <= 0 && HitsTrail(slot, h, rad))
            {
                Kill(slot);
                return;
            }
            if (!GapAt(h)) Stamp(slot, from, h.Pos, rad);
            for (int i = Items.Count - 1; i >= 0; i--)
                if (V2.SqrDist(Items[i].Pos, h.Pos) < (ItemR + rad) * (ItemR + rad))
                {
                    Take(slot, Items[i]);
                    Items.RemoveAt(i);
                    break;
                }
        }

        private bool HitsTrail(int slot, in CurveHead h, float rad)
        {
            for (int k = -2; k <= 2; k++)
            {
                V2 p = h.Pos + V2.FromAngle(h.Ang + k * 0.55f) * (rad + 0.15f);
                int x = (int)(p.X / Cell), y = (int)(p.Y / Cell);
                if (x < 0 || y < 0 || x >= _gw || y >= _gh) return true;

                int c = y * _gw + x;
                int o = _own[c];
                if (o == 0) continue;

                if (o - 1 == slot && (ushort)((ushort)h.Dist - _when[c]) < 16 + rad * 6) continue;    // frische eigene Spur
                return true;
            }
            return false;
        }

        private void Stamp(int slot, V2 a, V2 b, float rad)
        {
            int n = Math.Max(1, (int)(V2.Dist(a, b) / (rad * 0.6f)) + 1);
            int R = (int)MathF.Ceiling(rad / Cell);
            for (int i = 0; i <= n; i++)
            {
                V2 p = V2.Lerp(a, b, i / (float)n);
                int cx = (int)(p.X / Cell), cy = (int)(p.Y / Cell);
                for (int y = -R; y <= R; y++)
                    for (int x = -R; x <= R; x++)
                    {
                        if ((x * x + y * y) * Cell * Cell > rad * rad) continue;
                        int gx = cx + x, gy = cy + y;
                        if (gx < 0 || gy < 0 || gx >= _gw || gy >= _gh) continue;
                        int c = gy * _gw + gx;
                        if (_own[c] == 0)
                        {
                            _own[c] = (byte)(slot + 1);
                            _when[c] = (ushort)Heads[slot].Dist;
                        }
                    }
            }
        }

        private void Kill(int slot)
        {
            Alive[slot] = false;
            _deadThisHeat++;
            foreach (int s in Setup.Slots)
                if (Alive[s]) Score[s]++;
            var w = Ev(EvDead);
            w.Byte(slot);
            w.V2(Heads[slot].Pos);
            Send(w);
        }

        private void Take(int slot, Pickup p)
        {
            void Give(int s, Item k)
            {
                ref CurveHead h = ref Heads[s];
                switch (k)
                {
                    case Item.Ghost: h.Ghost = 200; break;
                    case Item.Thin: h.Thin = 420; h.Thick = 0; break;
                    case Item.Slow: h.Slow = 300; h.Fast = 0; break;
                    case Item.Fast: h.Fast = 170; h.Slow = 0; break;
                    case Item.Reverse: h.Reverse = 230; break;
                    case Item.Thick: h.Thick = 260; h.Thin = 0; break;
                }
            }
            if (p.Kind == Item.Erase) Array.Clear(_own, 0, _own.Length);
            else if (p.Kind <= Item.Slow) Give(slot, p.Kind);
            else
                foreach (int s in Setup.Slots)
                    if (s != slot && Alive[s]) Give(s, p.Kind);
            var w = Ev(EvTake);
            w.Byte(slot);
            w.Byte(p.Id);
            w.Byte((byte)p.Kind);
            w.V2(p.Pos);
            Send(w);
        }

        public override void ServerTick()
        {
            if (!Running)
            {
                if (Tick < HeatEnd) return;
                if (Heat >= 6 || Time > (Setup.Count <= 4 ? 70f : 62f))
                {
                    Finish();
                    return;
                }
                StartHeat(Tick);
                return;
            }
            if (Tick >= _nextItemAt)
            {
                _nextItemAt = Tick + Dice.Range(110, 210);
                if (Items.Count < 3 + Setup.Count / 5)
                {
                    var p = new Pickup
                    {
                        Id = _nextItem++, Kind = (Item)Dice.Range(0, 7), Pos = new V2(Dice.Range(10, W - 10), Dice.Range(10, H - 10))
                    };
                    Items.Add(p);
                    var w = Ev(EvItem);
                    w.Byte(p.Id);
                    w.Byte((byte)p.Kind);
                    w.V2(p.Pos);
                    Send(w);
                }
            }
            if (Tick % 2 == 0)
            {
                var w = Ev(EvPoints);
                w.Int(Tick);
                uint mask = 0;

                foreach (int s in Setup.Slots)
                    if (Alive[s]) mask |= 1u << s;
                w.UInt(mask);
                foreach (int s in Setup.Slots)
                    if (Alive[s])
                    {
                        ref CurveHead h = ref Heads[s];
                        w.Q16(h.Pos.X, 0, W);
                        w.Q16(h.Pos.Y, 0, H);
                        w.Byte((byte)(RadiusOf(h) * 20f));
                        w.Byte((GapAt(h) ? 1 : 0) | (h.Ghost > 0 ? 2 : 0) | (h.Reverse > 0 ? 4 : 0) | (h.Fast > 0 ? 8 : 0) | (h.Slow > 0 ? 16 : 0));
                    }
                Send(w);
            }
            int left = 0, last = -1;
            foreach (int s in Setup.Slots)
                if (Alive[s])
                {
                    left++;
                    last = s;
                }
            if (left <= 1 && (Setup.Count > 1 || left == 0) || Tick - HeatStart > 60 * 55)
            {
                Running = false;
                HeatEnd = Tick + 130;
                if (left == 1) HeatWins[last]++;
                var w = Ev(EvHeatEnd);
                w.Byte(left == 1 ? last : 255);
                foreach (int s in Setup.Slots) w.UShort(Score[s]);
                Send(w);
            }
        }

        // ---- Client ----
        public readonly Track[] HeadTracks = MakeTracks();
        public readonly byte[] HeadFlags = new byte[32];

        private static Track[] MakeTracks()
        {
            var t = new Track[32];
            for (int i = 0; i < 32; i++) t[i] = new Track { SnapDistance = 5 };
            return t;
        }

        public override void WriteOwn(NetWriter w, int slot)
        {
            bool on = Has(slot) && Alive[slot] && Running;
            w.Bool(on);
            if (on)
            {
                w.Bool(Frozen(Tick));
                Heads[slot].Write(w);
            }
        }

        public override void ReadOwn(NetReader r, int tick, ushort ack)
        {
            if (!r.Bool())
            {
                Mine.Stop();
                return;
            }
            bool frozen = r.Bool();
            var h = CurveHead.Read(r);
            if (frozen) Mine.Reset(h, (ushort)(ack + 1));
            else Mine.Correct(h, ack, CurveHead.Same);
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvPoints:
                    {
                        int t = r.Int();
                        uint mask = r.UInt();
                        foreach (int s in Setup.Slots)
                        {
                            if ((mask & (1u << s)) == 0) continue;
                            var p = new V2(r.Q16(0, W), r.Q16(0, H));
                            byte rad = r.Byte(), fl = r.Byte();
                            if (!Frozen(t)) Trails[s].Add(new Dot { Pos = p, Rad = rad, Gap = (fl & 1) != 0 });
                            HeadFlags[s] = fl;
                            HeadTracks[s].Add(t, new Pose { Pos = new V3(p.X, p.Y, 0), Flags = fl, Extra = rad });
                        }
                        break;
                    }
                case EvDead:
                    {
                        int s = r.Byte();
                        var p = r.V2();
                        Alive[s % 32] = false;
                        if (s == LocalSlot) Mine.Stop();
                        foreach (int o in Setup.Slots)
                            if (Alive[o]) Score[o]++;
                        Cue(CueDead, s, new V3(p.X, p.Y, 0));
                        break;
                    }
                case EvItem: Items.Add(new Pickup { Id = r.Byte(), Kind = (Item)r.Byte(), Pos = r.V2() }); break;
                case EvTake:
                    {
                        int s = r.Byte();
                        byte id = r.Byte();
                        var k = (Item)r.Byte();
                        var p = r.V2();
                        Items.RemoveAll(i => i.Id == id);

                        if (k == Item.Erase) ClearTrails();
                        Cue(CueTake, s, new V3(p.X, p.Y, 0), (int)k);
                        break;
                    }
                case EvHeat:
                    {
                        ReadHeat(r);
                        ClearTrails();
                        Items.Clear();
                        Cue(CueHeat, -1, V3.Zero, Heat);
                        break;
                    }
                case EvHeatEnd:
                    {
                        int win = r.Byte();
                        foreach (int s in Setup.Slots) Score[s] = r.UShort();
                        Running = false;
                        if (win < 32) HeatWins[win]++;
                        Cue(CueHeatEnd, win < 32 ? win : -1);
                        break;
                    }
            }
        }

        private void ReadHeat(NetReader r)
        {
            Heat = r.Byte();
            HeatStart = r.Int();
            Running = true;

            foreach (int s in Setup.Slots)
            {
                Alive[s] = r.Bool();
                Heads[s] = CurveHead.Read(r);
                HeadTracks[s].Clear();
                var h = Heads[s];
                HeadTracks[s].Add(HeatStart - 200, new Pose { Pos = new V3(h.Pos.X, h.Pos.Y, 0) });
            }
        }

        private void ClearTrails()
        {
            foreach (var t in Trails) t.Clear();
            TrailVersion++;
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            WriteHeat(w);
            w.Bool(Running);
            foreach (int s in Setup.Slots) w.UShort(Score[s]);

            w.Byte(Items.Count);
            foreach (var i in Items)
            {
                w.Byte(i.Id);
                w.Byte((byte)i.Kind);
                w.V2(i.Pos);
            }
        }

        public override void ReadFull(NetReader r)
        {
            ReadHeat(r);
            Running = r.Bool();
            foreach (int s in Setup.Slots) Score[s] = r.UShort();

            Items.Clear();
            int n = r.Byte();
            for (int i = 0; i < n; i++) Items.Add(new Pickup { Id = r.Byte(), Kind = (Item)r.Byte(), Pos = r.V2() });

            ClearTrails();
        }

        public override void BotThink(int slot, ref InputFrame f)
        {
            if (!Alive[slot] || !Running) return;
            if ((Tick + slot * 3) % (7 - Host.BotSkill * 2) != 0) return;
            ref CurveHead h = ref Heads[slot];
            float best = -1;
            float pick = 0;
            for (int k = -1; k <= 1; k++)
            {
                float free = Probe(slot, h, k, 0);
                float free2 = MathF.Max(Probe(slot, h, k, -1), Probe(slot, h, k, 1));
                float v = MathF.Max(free, free2 * 0.8f) + (k == 0 ? 3f : 0f) + Dice.Range(0f, 9f - Host.BotSkill * 3f);
                if (v > best)
                {
                    best = v;
                    pick = k;
                }
            }
            if (h.Reverse > 0 && Host.BotSkill > 0) pick = -pick;
            f.SetMove(new V2(pick, 0));
        }

        /// <summary>Wie weit kommt der Bot, wenn er erst in Richtung a und dann in Richtung b lenkt?</summary>
        private float Probe(int slot, CurveHead h, float a, float b)
        {
            float rad = RadiusOf(h) + 0.4f;
            float d = 0;
            float look = 26f + Host.BotSkill * 14f;
            while (d < look)
            {
                float steer = d < 10 ? a : b;
                h.Ang -= steer * Turn / Speed * 1.2f;
                h.Pos += V2.FromAngle(h.Ang) * 1.2f;
                d += 1.2f;

                if (h.Pos.X < rad || h.Pos.Y < rad || h.Pos.X > W - rad || h.Pos.Y > H - rad) return d;
                for (int k = -1; k <= 1; k++)
                {
                    V2 p = h.Pos + V2.FromAngle(h.Ang + k * 1.2f) * rad;
                    int x = (int)(p.X / Cell), y = (int)(p.Y / Cell);
                    if (x < 0 || y < 0 || x >= _gw || y >= _gh) return d;
                    int c = y * _gw + x;
                    if (_own[c] != 0 && !(_own[c] - 1 == slot && d < 3)) return d;
                }
            }
            return d;
        }

        public override bool Busy(int slot) => Alive[slot];

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
            {
                sheet.Set(s, Score[s], N(Score[s], "Punkt", "Punkte") + " aus " + N(Heat, "Durchgang", "Durchgängen"));
                if (HeatWins[s] > 0 && Setup.Count > 2)
                    sheet.Bonus(s, Math.Min(2, HeatWins[s]), HeatWins[s] == 1 ? "Durchgang gewonnen" : HeatWins[s] + " Durchgänge gewonnen");
            }
        }
    }
}
