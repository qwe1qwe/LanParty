using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Wimmelbild: Auf dem Steckbrief ist jemand abgebildet, der sich in der Menge versteckt. Wer ihn zuerst anklickt, kassiert am meisten.</summary>
    public sealed class Fahndung : Minigame
    {
        public enum Move : byte { Still, Drift, Bounce, Swirl }

        public struct Person
        {
            public Avatar Look;
            public V2 Pos, Vel;
            public float Phase, Amp;
        }

        public sealed class Scene
        {
            public Avatar Wanted;
            public int Target;
            public Person[] Crowd;
            public Move Mode;
            public bool Dark;
            public float Scale;
        }

        public const int EvRound = 10, EvFound = 11, EvReveal = 12, EvWrong = 13;
        public const int CueRound = 1, CueFound = 2, CueReveal = 3, CueWrong = 4;
        public const float W = 160f, H = 80f;
        public const int RoundCount = 7, PosterTicks = 110, SearchTicks = 60 * 11, RevealTicks = 125, PenaltyTicks = 80;

        public int RoundNo = -1, StartTick, EndTick;
        public bool Revealed;
        public Scene Current;
        public readonly int[] Score = new int[32], FoundAt = new int[32], Firsts = new int[32], Finds = new int[32];
        private readonly int[] _lock = new int[32];
        private int _foundCount;
        private int _nextAt;
        private readonly int[] _botAt = new int[32];
        private int _sceneSeed;
        public int MyLock;

        public override int SnapshotEvery => Proto.MaxSnapshotGap;
        public override float HardLimit => 130f;
        protected override void Build() { }

        public static float RadiusFor(float scale) => 4.1f * scale;

        public V2 PosAt(in Person p, float t)
        {
            switch (Current.Mode)
            {
                case Move.Drift:
                    return new V2(Mx.Mod(p.Pos.X + p.Vel.X * t + 6, W + 12) - 6, Mx.Mod(p.Pos.Y + p.Vel.Y * t + 6, H + 12) - 6);
                case Move.Bounce: return new V2(Fold(p.Pos.X + p.Vel.X * t, 4, W - 4), Fold(p.Pos.Y + p.Vel.Y * t, 4, H - 4));
                case Move.Swirl: return p.Pos + new V2(MathF.Sin(t * p.Vel.X + p.Phase), MathF.Cos(t * p.Vel.Y + p.Phase * 1.7f)) * p.Amp;
                default: return p.Pos;
            }
        }

        private static float Fold(float v, float a, float b)
        {
            float s = b - a;
            float m = Mx.Mod(v - a, 2 * s);
            return a + (m > s ? 2 * s - m : m);
        }

        /// <summary>Szene aus Startwert und Runde aufbauen – Server und Clients erhalten exakt dieselbe Menge.</summary>
        public static Scene MakeScene(int seed, int round)
        {
            var r = new Rng(seed * 31 + round * 7919);
            var sc = new Scene();
            int[] counts = { 28, 60, 80, 70, 120, 95, 150 };
            int n = counts[Math.Min(round, counts.Length - 1)];
            sc.Mode = round == 0 ? Move.Still
                : round == 1 ? Move.Still
                : round == 2 ? Move.Drift
                : round == 3 ? Move.Bounce
                : round == 4 ? Move.Still
                : round == 5 ? Move.Swirl
                : (Move)r.Range(1, 4);
            sc.Dark = round == 4;
            sc.Scale = round == 0 ? 1.45f : n > 110 ? 0.88f : 1.08f;

            var w = Avatar.Random(r);
            w.Color = (byte)r.Range(0, 16);
            if (w.Hat == 0) w.Hat = 1;
            sc.Wanted = w;

            sc.Crowd = new Person[n];
            float rad = RadiusFor(sc.Scale);
            for (int i = 0; i < n; i++)
            {
                Avatar a;
                do
                {
                    a = Avatar.Random(r);
                    a.Color = (byte)r.Range(0, 16);
                    // Doppelgänger, die sich nur in ein oder zwei Merkmalen unterscheiden
                    if (r.Chance(0.25f + round * 0.07f))
                    {
                        a = w;
                        int k = r.Range(0, 3);
                        if (k == 0) a.Color = (byte)r.Range(0, 16);
                        else if (k == 1) a.Hat = (byte)r.Range(1, Avatar.Hats.Length);
                        else
                        {
                            a.Eyes = (byte)r.Range(0, Avatar.EyeStyles.Length);
                            a.Shape = (byte)r.Range(0, Avatar.Shapes.Length);
                        }
                    }
                }
                while (a.Color == w.Color && a.Hat == w.Hat && (a.Shape == w.Shape || a.Eyes == w.Eyes));
                sc.Crowd[i] = new Person
                {
                    Look = a, Pos = Place(r, sc, i, n, rad), Vel = VelFor(r, sc.Mode, round), Phase = r.Range(0f, 6f),
                    Amp = r.Range(3f, 9f)
                };
            }
            // Die gesuchte Person liegt immer ganz oben, damit sie nie komplett verdeckt ist.
            sc.Target = n - 1;
            sc.Crowd[sc.Target].Look = w;
            var tp = sc.Crowd[sc.Target].Pos;
            sc.Crowd[sc.Target].Pos = new V2(Mx.Clamp(tp.X, 10, W - 10), Mx.Clamp(tp.Y, 8, H - 10));
            if (sc.Mode == Move.Drift) sc.Crowd[sc.Target].Vel *= 0.7f;
            return sc;
        }

        private static V2 Place(Rng r, Scene sc, int i, int n, float rad)
        {
            V2 best = V2.Zero;
            float bd = -1;
            int tries = sc.Mode == Move.Still ? 12 : 4;

            for (int t = 0; t < tries; t++)
            {
                var p = new V2(r.Range(rad, W - rad), r.Range(rad, H - rad));
                float d = 1e9f;
                for (int k = 0; k < i; k++) d = MathF.Min(d, V2.SqrDist(p, sc.Crowd[k].Pos));
                if (d > bd)
                {
                    bd = d;
                    best = p;
                }
            }
            return best;
        }

        private static V2 VelFor(Rng r, Move m, int round)
        {
            float s = 7f + round * 1.6f;
            if (m == Move.Drift)
                return new V2((round % 2 == 0 ? 1 : -1) * r.Range(s * 0.7f, s * 1.3f), r.Range(-2f, 2f));
            if (m == Move.Bounce) return V2.FromAngle(r.Range(0f, Mx.Tau)) * r.Range(s, s * 1.8f);
            return new V2(r.Range(0.8f, 1.9f), r.Range(0.8f, 1.9f));
        }

        public float SceneTime(float tick) => MathF.Max(0, (tick - StartTick) * Proto.Dt);

        private void Begin(int round)
        {
            RoundNo = round;
            StartTick = Tick + PosterTicks;
            EndTick = StartTick + SearchTicks;
            Revealed = false;
            _foundCount = 0;
            _sceneSeed = Setup.Seed;

            Current = MakeScene(_sceneSeed, round);
            Array.Clear(FoundAt, 0, 32);
            Array.Clear(_lock, 0, 32);

            foreach (int s in Setup.Slots)
                _botAt[s] = StartTick + (int)(60 * (1.6f + round * 0.35f + Dice.Range(0f, 9f - Host.BotSkill * 2.2f)));
            var w = Ev(EvRound);
            w.Byte(round);
            w.Int(StartTick);
            w.Int(EndTick);
            Send(w);
        }

        public override void OnCommand(int slot, NetReader r)
        {
            float x = r.Float(), y = r.Float();
            int at = r.Int();
            if (!Has(slot) || Current == null || Revealed || FoundAt[slot] > 0 || Tick < StartTick || Tick < _lock[slot])
                return;
            // Der Klickzeitpunkt darf höchstens 0,35 s zurückliegen.
            at = Mx.Clamp(at, Tick - 21, Tick);
            var p = PosAt(Current.Crowd[Current.Target], SceneTime(at));
            if (V2.Dist(p, new V2(x, y)) < RadiusFor(Current.Scale) * 1.1f) Found(slot, at);
            else
            {
                _lock[slot] = Tick + PenaltyTicks;
                Score[slot] = Math.Max(0, Score[slot] - 5);
                var w = Ev(EvWrong);
                w.Byte(slot);
                w.Int(_lock[slot]);
                Send(w);
            }
        }

        private void Found(int slot, int at)
        {
            FoundAt[slot] = Math.Max(at, StartTick + 1);
            Finds[slot]++;
            _foundCount++;

            float t = (FoundAt[slot] - StartTick) * Proto.Dt;
            int pts = (int)MathF.Round(Mx.Clamp(100f - t * 7f, 20f, 100f))
                + (_foundCount == 1 ? 25 : _foundCount == 2 ? 12 : _foundCount == 3 ? 6 : 0);
            if (_foundCount == 1) Firsts[slot]++;
            Score[slot] += pts;
            var w = Ev(EvFound);
            w.Byte(slot);
            w.Int(FoundAt[slot]);
            w.UShort(Score[slot]);
            w.Byte(pts);
            w.Byte(_foundCount);
            Send(w);

            // Haben die meisten gefunden, läuft für den Rest nur noch kurz die Zeit.
            if (_foundCount * 5 >= Setup.Count * 3 && EndTick > Tick + 180)
            {
                EndTick = Tick + 180;
                var e = Ev(EvReveal);
                e.Bool(false);
                e.Int(EndTick);
                Send(e);
            }
        }

        public override void ServerTick()
        {
            if (RoundNo < 0)
            {
                Begin(0);
                return;
            }
            if (!Revealed)
            {
                int waiting = 0;
                foreach (int s in Setup.Slots)
                    if (FoundAt[s] == 0 && (Host.IsOnline(s) || Host.IsBot(s))) waiting++;
                if (Tick >= EndTick || (waiting == 0 && Tick > StartTick))
                {
                    Revealed = true;
                    _nextAt = Tick + RevealTicks;
                    EndTick = Tick;
                    var w = Ev(EvReveal);
                    w.Bool(true);
                    w.Int(Tick);
                    Send(w);
                }
            }
            else if (Tick >= _nextAt)
            {
                if (RoundNo + 1 >= RoundCount) Finish();
                else Begin(RoundNo + 1);
            }
        }

        public override void OnEvent(int type, NetReader r)
        {
            switch (type)
            {
                case EvRound:
                    RoundNo = r.Byte();
                    StartTick = r.Int();
                    EndTick = r.Int();
                    Revealed = false;
                    Current = MakeScene(Setup.Seed, RoundNo);
                    Array.Clear(FoundAt, 0, 32);
                    MyLock = 0;
                    Cue(CueRound, -1, V3.Zero, RoundNo);
                    break;
                case EvFound:
                    {
                        int s = r.Byte();
                        FoundAt[s % 32] = r.Int();
                        Score[s % 32] = r.UShort();
                        int pts = r.Byte();
                        int order = r.Byte();
                        Finds[s % 32]++;
                        if (order == 1) Firsts[s % 32]++;
                        Cue(CueFound, s, V3.Zero, pts, order);
                        break;
                    }
                case EvReveal:
                    {
                        bool done = r.Bool();
                        EndTick = r.Int();
                        if (done)
                        {
                            Revealed = true;
                            Cue(CueReveal);
                        }
                        break;
                    }
                case EvWrong:
                    {
                        int s = r.Byte();
                        int until = r.Int();
                        if (s == LocalSlot) MyLock = until;
                        Score[s % 32] = Math.Max(0, Score[s % 32] - 5);
                        Cue(CueWrong, s);
                        break;
                    }
            }
        }

        public override void WriteFull(NetWriter w, int slot)
        {
            w.Byte(RoundNo < 0 ? 255 : RoundNo);
            w.Int(StartTick);
            w.Int(EndTick);
            w.Bool(Revealed);
            foreach (int s in Setup.Slots)
            {
                w.UShort(Score[s]);
                w.Int(FoundAt[s]);
            }
        }

        public override void ReadFull(NetReader r)
        {
            int k = r.Byte();
            RoundNo = k == 255 ? -1 : k;
            StartTick = r.Int();
            EndTick = r.Int();
            Revealed = r.Bool();
            if (RoundNo >= 0) Current = MakeScene(Setup.Seed, RoundNo);

            foreach (int s in Setup.Slots)
            {
                Score[s] = r.UShort();
                FoundAt[s] = r.Int();
            }
        }

        public override void BotThink(int slot, ref InputFrame f)
        {
            if (Current == null || Revealed || FoundAt[slot] > 0 || Tick < _botAt[slot] || Tick < _lock[slot] || Tick < StartTick)
                return;
            if (Dice.Chance(0.14f - Host.BotSkill * 0.05f))
            {
                _botAt[slot] = Tick + Dice.Range(90, 220);
                _lock[slot] = Tick + PenaltyTicks;
                Score[slot] = Math.Max(0, Score[slot] - 5);
                var w = Ev(EvWrong);
                w.Byte(slot);
                w.Int(_lock[slot]);
                Send(w);
                return;
            }
            Found(slot, Tick);
        }

        public override bool Busy(int slot) => Current == null || Revealed || FoundAt[slot] == 0;

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
                sheet.Set(s, Score[s], $"{N(Score[s], "Punkt", "Punkte")} · {Finds[s]}/{RoundCount} gefunden");
            sheet.BonusForMax(Setup.Slots, s => Firsts[s], 2, 2, "Adlerauge");
        }
    }
}
