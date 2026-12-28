using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;

namespace LanParty.Client
{
    /// <summary>2D-Wimmelbild mit Steckbrief, in einer Runde nur mit Taschenlampe.</summary>
    public sealed class FahndungView : GameView
    {
        private Fahndung G => (Fahndung)Game;

        private float _roundAt = -9, _revealAt = -9, _foundAt = -9, _wrongAt = -9;
        private Vector2 _wrong, _aim;
        private int _pts, _order;
        private readonly List<Vector3> _finders = new List<Vector3>();
        private float _x, _y, _k;

        public override Mood Mood => Mood.Cellar;
        public override string Music => "sneaky";
        public override bool Flat => true;

        private static readonly (int A, int B, int C)[] Looks =
        {
            (0x8FE06A, 0x5FC24A, 0xB6F08A), (0xFFE3A0, 0xF5C56A, 0xFFF3C8), (0x7AD0FF, 0x4AA0F0, 0xB8E8FF), (0xFFB0D8, 0xF07AB8, 0xFFD6EC),
            (0x4A4A8A, 0x2E2E66, 0x6A6AB8), (0xC8A8FF, 0x9A72F0, 0xE2D0FF), (0xFFB07A, 0xF07A4A, 0xFFD0A8)
        };

        public override void Begin()
        {
            W.ShowSky = false;
        }

        private Vector2 Px(V2 p) => new Vector2(_x + p.X * _k, _y + (Fahndung.H - p.Y) * _k);
        private V2 Field(Vector2 s) => new V2((s.x - _x) / _k, Fahndung.H - (s.y - _y) / _k);
        private bool Mine => Me >= 0 && G.FoundAt[Me] > 0;

        public override void Frame()
        {
            W.ShowSky = false;
            _aim = AimPoint();
            if (Me < 0 || !Live || G.Current == null || !Fire || App.I.PauseOpen) return;
            if (G.Revealed || Mine || Tick < G.StartTick) return;
            if (Tick < G.MyLock)
            {
                Sound.Play("ui_error", .4f);
                return;
            }
            var f = Field(_aim);
            if (f.X < -2 || f.Y < -2 || f.X > Fahndung.W + 2 || f.Y > Fahndung.H + 2) return;
            int t = Mathf.FloorToInt(Tick);
            Net.Command(w =>
            {
                w.Float(f.X);
                w.Float(f.Y);
                w.Int(t);
            });
            _wrong = _aim;
        }

        protected override void OnCue(in Cue c)
        {
            switch (c.Type)
            {
                case Fahndung.CueRound:
                    _roundAt = T;
                    _finders.Clear();
                    Sound.Play("card", .8f);
                    break;
                case Fahndung.CueFound:
                    _finders.Add(new Vector3(c.Slot, T, c.Value));
                    if (IsMe(c.Slot))
                    {
                        _foundAt = T;
                        _pts = (int)c.Value;
                        _order = c.Other;
                        Sound.Play("found", .9f);
                    }
                    else Sound.Play("pop", .35f, 1.3f);
                    break;
                case Fahndung.CueReveal: _revealAt = T; Sound.Play("reveal", .7f); break;
                case Fahndung.CueWrong:
                    if (IsMe(c.Slot))
                    {
                        _wrongAt = T;
                        Sound.Play("wrong", .8f);
                    }
                    break;
            }
        }

        private void Poster(Painter p, float cx, float cy, float s, float turn)
        {
            var w = G.Current.Wanted;
            p.Push();
            p.ScaleAt(cx, cy, s, turn);
            float x = cx - 170, y = cy - 230;
            p.Shadow(x + 6, y + 14, 340, 460, Color.black.A(.5f), 8, 20);
            p.RectV(x, y, 340, 460, Conv.Hex(0xFFF0CC), Conv.Hex(0xEBCB92), 6);
            p.Frame(x + 12, y + 12, 316, 436, Conv.Hex(0x7A4A2A), 5, 4);
            p.Circle(cx, y + 6, 13, Pal.Red);
            p.Circle(cx - 3, y + 2, 4, Color.white.A(.7f));
            p.Text("GESUCHT", cx, y + 60, 60, Conv.Hex(0x5A2E1A), Align.Center, Typeface.Title);
            p.Rect(x + 40, y + 102, 260, 260, Conv.Mix(Conv.PlayerColor(w.Color), Color.white, .72f), 8);
            p.Sprite(IconAtlas.Get(w, true), x + 45, y + 104, 250, 250, Color.white);
            p.Frame(x + 40, y + 102, 260, 260, Conv.Hex(0x7A4A2A), 4, 8);
            string t = Avatar.ColorNames[w.Color] + ", " + Avatar.Hats[w.Hat];
            p.Text(t, cx, y + 392, 28, Conv.Hex(0x5A2E1A), Align.Center, null, 0, null, 0, 300);
            p.Text("Belohnung: Ruhm", cx, y + 426, 22, Conv.Hex(0x9A6A42), Align.Center);
            p.Pop();
        }

        public override void Hud(Painter p)
        {
            p.RectV(0, 0, p.W, 1080, Conv.Hex(0x3A2A7A), Conv.Hex(0x1C1248));
            var sc = G.Current;
            float left = 352;
            _k = Mathf.Min((p.W - left - 28) / Fahndung.W, 860 / Fahndung.H);
            _x = left + (p.W - left - 28 - Fahndung.W * _k) / 2;
            _y = 150 + (870 - Fahndung.H * _k) / 2;
            float w = Fahndung.W * _k, h = Fahndung.H * _k;
            Ranking(p, s => new RankRow { Key = G.Score[s], Text = G.Score[s].ToString() }, 7, 30);
            if (sc == null)
            {
                p.Rect(_x, _y, w, h, Conv.Hex(0x2A1C5E), 30);
                return;
            }

            var look = Looks[Mathf.Clamp(G.RoundNo, 0, 6)];
            float t = G.SceneTime(Tick);
            bool search = Tick >= G.StartTick, over = G.Revealed;
            p.Shadow(_x, _y + 8, w, h, Color.black.A(.5f), 30, 26);
            p.RectV(_x, _y, w, h, Conv.Hex(look.A), Conv.Hex(look.B), 30);
            p.Push();
            p.Clip(_x, _y, w, h);
            var rnd = new Rng(G.RoundNo * 77 + 5);
            for (int i = 0; i < 60; i++)
            {
                float a = rnd.Range(0f, w), b = rnd.Range(0f, h), r = rnd.Range(6f, 26f);
                var c = Conv.Hex(look.C, .5f);
                if (G.RoundNo % 3 == 0)
                {
                    p.Tri(_x + a - r * .4f, _y + b, _x + a, _y + b - r * 1.2f, _x + a + r * .4f, _y + b, c);
                }
                else if (G.RoundNo % 3 == 1) p.Circle(_x + a, _y + b, r * .6f, c);
                else p.Star(_x + a, _y + b, r * .7f, c, a);
            }

            float rad = Fahndung.RadiusFor(sc.Scale) * _k;
            float appear = Mathf.Clamp01((Tick - G.StartTick) / 20f);
            if (search)
                for (int i = 0; i < sc.Crowd.Length; i++)
                {
                    var q = sc.Crowd[i];
                    if (over && i == sc.Target) continue;
                    Person(p, q, t, rad, i, over ? .28f : 1, appear, i);
                }
            if (search)
            {
                var tg = sc.Crowd[sc.Target];
                var tp = Px(G.PosAt(tg, G.SceneTime(over ? G.EndTick : Tick)));
                if (over)
                {
                    float ra = T - _revealAt, z = 1 + Ease.OutBack(ra / .4f) * .55f;
                    for (int i = 0; i < 14; i++)
                    {
                        p.Push();
                        p.Move(tp.x, tp.y);
                        p.Turn(i * 25.7f + T * 40);
                        p.Tri(-12, -rad * 1.2f, 12, -rad * 1.2f, 0, -rad * (2.6f + .3f * Mathf.Sin(T * 6 + i)), Pal.Yellow.A(.8f));
                        p.Pop();
                    }
                    p.Circle(tp.x, tp.y, rad * 1.7f * Ease.OutCubic(ra / .3f), Color.white.A(.9f));
                    Person(p, tg, G.SceneTime(G.EndTick), rad * z, sc.Target, 1, 1, sc.Target);
                }
                else
                {
                    Person(p, tg, t, rad, sc.Target, 1, appear, sc.Target);
                    if (Mine)
                    {
                        float fa = T - _foundAt;
                        p.Ring(tp.x, tp.y, rad * (1.25f + Mathf.Sin(T * 6) * .06f), 9, Pal.Lime);
                        p.Ring(tp.x, tp.y, rad * (1.25f + fa * 3), 6, Pal.Lime.A(Mathf.Clamp01(1 - fa * 2)));
                    }
                }
            }
            // Taschenlampe: alles außerhalb des Lichtkegels bleibt dunkel
            if (sc.Dark && search && !over && !Mine && Me >= 0)
            {
                float lr = 150 + Mathf.Sin(T * 13) * 2;
                p.Ring(_aim.x, _aim.y, lr + 2600, 2600, Conv.Hex(0x070512, .975f));
                for (int i = 0; i < 5; i++) p.Ring(_aim.x, _aim.y, lr + 2, 12 + i * 11, Conv.Hex(0x070512, .16f));
                p.Circle(_aim.x, _aim.y, lr, Conv.Hex(0xFFF1B0, .12f));
            }
            p.Pop();
            p.Frame(_x, _y, w, h, Color.white.A(.35f), 5, 30);

            // Steckbrief fliegt vom Zentrum an die Seite
            float pt = (Tick - (G.StartTick - Fahndung.PosterTicks)) * Proto.Dt, fly = Ease.Smooth((pt - 1.25f) / .5f);
            float inn = Ease.OutBack(pt / .4f);
            if (pt < 0) inn = 0;
            float px = Mathf.Lerp(_x + w / 2, 176, fly), py = Mathf.Lerp(_y + h / 2, 800, fly), ps = Mathf.Lerp(1.45f, .9f, fly) * inn;
            if (inn > 0) Poster(p, px, py, ps, Mathf.Lerp(-4, 3, fly));
            if (fly < 1 && pt > 0)
                p.Title($"Fall {G.RoundNo + 1} von {Fahndung.RoundCount}", _x + w / 2, _y - 40, 54, Pal.Yellow);

            if (search && !over) Timer(p, (G.EndTick - Tick) * Proto.Dt);
            if (search) p.Title($"Fall {G.RoundNo + 1}/{Fahndung.RoundCount}", _x + 80, 90, 40, Pal.Soft);
            if (sc.Dark && search && !over)
                p.Text("Stromausfall! Nimm die Taschenlampe.", _x + w - 10, 96, 27, Pal.Yellow, Align.Right);

            if (Mine && !over)
            {
                float k = Ease.OutBack((T - _foundAt) / .35f);
                p.Push();
                p.ScaleAt(_x + w / 2, 1040, k);
                p.Title($"Gefunden! +{_pts}" + (_order <= 3 ? $"  ·  {_order}. am Tatort" : ""), _x + w / 2, 1040, 46, Pal.Lime);
                p.Pop();
            }
            else if (Me >= 0 && search && !over && Tick < G.MyLock)
                Hint(p, "Falsche Person! Kurz durchatmen …", 1, Pal.Red);
            if (over)
            {
                int n = 0;
                foreach (int s in Game.Setup.Slots)
                    if (G.FoundAt[s] > 0) n++;
                p.Title(Mine ? "Fall gelöst!" : Me >= 0 ? "Entwischt!" : "Da war's!", _x + w / 2, 80, 70, Mine ? Pal.Lime : Pal.Orange);
                p.Text($"{n} von {Game.Setup.Count} haben es gesehen", _x + w / 2, 1046, 30, Color.white, Align.Center);
            }

            // Wer hat schon gefunden?
            float fy = _y + 40;
            int fi = 0;
            foreach (var f in _finders)
            {
                float a = T - f.y;
                if (a > 3.2f || fi > 7) continue;
                fi++;
                float o = Ease.OutBack(a / .3f) * Mathf.Clamp01((3.2f - a) * 3);
                p.Push();
                p.Alpha(o);
                string s = $"{Name((int)f.x)}  +{(int)f.z}";
                float fw = Typeface.Body.Width(s, 24) + 76;
                p.Rect(_x + w - fw - 16, fy - 21, fw, 42, Pal.Night.A(.8f), 21);
                Ui.Face(Look((int)f.x), _x + w - fw + 8, fy, 18);
                p.Text(s, _x + w - 32, fy, 24, Color.white, Align.Right);
                p.Pop();
                fy += 48;
            }

            if (Me < 0) Hint(p, "Du bist nächste Runde dabei.", 1, Pal.Soft);
            else if (search && !over && !Mine)
            {
                bool lk = Tick < G.MyLock;
                float wob = lk ? Mathf.Sin((T - _wrongAt) * 40) * 8 * Mathf.Clamp01(1 - (T - _wrongAt) * 2) : 0;
                float ax = _aim.x + wob, ay = _aim.y;
                var c = lk ? Pal.Red : Color.white;
                p.Ring(ax, ay, 34, 13, Pal.Ink);
                p.Line(ax + 27, ay + 27, ax + 58, ay + 58, 17, Pal.Ink);
                p.Ring(ax, ay, 31, 7, c);
                p.Line(ax + 27, ay + 27, ax + 56, ay + 56, 10, c);
                if (lk)
                    p.Arc(ax, ay, 44, 6, 0, 360 * Mathf.Clamp01((G.MyLock - Tick) / Fahndung.PenaltyTicks), Pal.Red);
            }
            float wa = T - _wrongAt;
            if (wa < .6f)
            {
                p.Push();
                p.Alpha(1 - wa / .6f);
                Icons.Cross(p, _wrong.x, _wrong.y, 44 + wa * 30, Pal.Red);
                p.Pop();
            }
        }

        private void Person(Painter p, in Fahndung.Person q, float t, float r, int i, float alpha, float appear, int order)
        {
            var c = Px(G.PosAt(q, t));
            if (c.x < _x - r * 2 || c.x > _x + Fahndung.W * _k + r * 2) return;
            float bob = Mathf.Abs(Mathf.Sin(T * 3.2f + i * 1.7f)) * r * .07f;
            float k = appear >= 1 ? 1 : Ease.OutBack(Mathf.Clamp01(appear * 1.6f - i % 10 * .06f));
            if (k <= 0) return;
            p.Push();
            p.Alpha(alpha);
            p.Ellipse(c.x, c.y + r * .86f, r * .62f, r * .2f, Color.black.A(.22f));
            p.Sprite(IconAtlas.Get(q.Look), c.x - r * 1.12f * k, c.y - r * 1.2f * k - bob, r * 2.24f * k, r * 2.24f * k, Color.white, 0, 0, i % 2
                    == 0);
            p.Pop();
        }
    }
}
