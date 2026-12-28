using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Papierschnitt-Bauernhof in 2D, das Bild läuft immer schneller nach rechts.</summary>
    public sealed class HuehnerhaufenView : GameView
    {
        private Huehnerhaufen G => (Huehnerhaufen)Game;

        private float _t, _k, _x0;
        private readonly float[] _flap = new float[32], _tilt = new float[32], _lastVy = new float[32];
        private readonly Vector2[] _px = new Vector2[32];
        private float _shake;

        private struct Feather
        {
            public Vector2 P, V;
            public Color C;
            public float Age, R;
        }

        private readonly System.Collections.Generic.List<Feather> _feathers = new System.Collections.Generic.List<Feather>();

        private struct Pop
        {
            public Vector2 P;
            public string S;
            public Color C;
            public float At;
        }

        private readonly System.Collections.Generic.List<Pop> _pops = new System.Collections.Generic.List<Pop>();

        public override Mood Mood => Mood.Cellar;
        public override string Music => "party";
        public override bool Flat => true;

        public override void Begin()
        {
            W.ShowSky = false;
        }

        public override void Read(ref InputFrame f)
        {
            float x = In.Move.X;
            f.SetMove(new V2(Mathf.Abs(x) < .25f ? 0 : x, 0));
            f.Set(InputFrame.A, In.A || In.C || In.Move.Y > .6f);
        }

        public override void Predict(in InputFrame f)
        {
            if (Tick >= 0)
            {
                bool was = (G.Mine.Current.Held & InputFrame.A) != 0;
                G.Mine.Step(f);
                if (G.Mine.Active && f.Has(InputFrame.A) && !was)
                {
                    _flap[Me] = 1;
                    Sound.Play("flap", .5f, 1, .08f);
                }
            }
        }

        private Vector2 Screen2(float x, float y) => new Vector2(_x0 + (x - Huehnerhaufen.CamX(_t)) * _k, 1080 - y * _k);

        public override void Frame()
        {
            W.ShowSky = false;
            float pw = Screen.width * 1080f / Mathf.Max(1, Screen.height);
            _k = Mathf.Min(pw / Huehnerhaufen.View, 1080 / 18.4f);
            _x0 = 0;
            float rt = RTick * Proto.Dt;
            _t = Mathf.Max(0, G.Mine.Active ? (G.Mine.Current.T - 1 + Alpha) * Proto.Dt : rt);
            G.Mine.Relax(Dt);
            float cam = Huehnerhaufen.CamX(_t), camR = Huehnerhaufen.CamX(Mathf.Max(0, rt));

            foreach (int s in Game.Setup.Slots)
            {
                Vector2 w;
                float vy;
                if (IsMe(s) && G.Mine.Active)
                {
                    var v = G.Mine.View(Alpha);
                    w = new Vector2(v.X, v.Y);
                    vy = G.Mine.Current.Vel.Y;
                }
                else
                {
                    var q = G.Tracks[s].Sample(RTick);
                    if (!q.Valid)
                    {
                        w = new Vector2(G.Hens[s].Pos.X, G.Hens[s].Pos.Y);
                        vy = 0;
                    }
                    else
                    {
                        w = new Vector2(q.Pos.X + cam - camR, q.Pos.Y);
                        vy = G.VelY[s];
                    }
                    if (vy > 6 && _lastVy[s] < 3) _flap[s] = 1;
                }
                _lastVy[s] = vy;
                _flap[s] = Mathf.Max(0, _flap[s] - Dt * 3.2f);
                _tilt[s] = Mathf.Lerp(_tilt[s], Mathf.Clamp(-vy * 3.2f, -30, 42), 1 - Mathf.Exp(-9 * Dt));
                _px[s] = Screen2(w.x, w.y);
            }
            _shake = Mathf.Max(0, _shake - Dt * 3);
            for (int i = _feathers.Count - 1; i >= 0; i--)
            {
                var f = _feathers[i];
                f.Age += Dt;
                f.V += new Vector2(Mathf.Sin(f.Age * 6 + f.R) * 300, 130) * Dt;
                f.V *= 1 - 1.6f * Dt;
                f.P += f.V * Dt;
                f.R += Dt * 90;
                if (f.Age > 1.8f) _feathers.RemoveAt(i);
                else _feathers[i] = f;
            }
        }

        private void Burst(Vector2 at, Color c, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * 6.28f, v = Random.Range(120f, 460f);
                _feathers.Add(new Feather
                {
                    P = at, V = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * v, C = i % 3 == 0 ? Color.white : c,
                    R = Random.Range(0, 360)
                });
            }
        }

        protected override void OnCue(in Cue c)
        {
            switch (c.Type)
            {
                case Huehnerhaufen.CueOut:
                    {
                        var at = new Vector2(30, 1080 - c.Pos.Y * _k);
                        Burst(at, ColorOf(c.Slot), 18);
                        Sound.Play("squawk", IsMe(c.Slot) ? 1 : .4f);
                        if (IsMe(c.Slot))
                        {
                            Banner("Aus dem Bild!", Pal.Red);
                            _shake = 1;
                        }
                        else Feed(Name(c.Slot) + " ist aus dem Bild", ColorOf(c.Slot));
                        break;
                    }
                case Huehnerhaufen.CueLife:
                    Burst(new Vector2(30, 1080 - c.Pos.Y * _k), ColorOf(c.Slot), 14);
                    Sound.Play("squawk", .7f);
                    if (IsMe(c.Slot)) Banner("Noch ein Versuch!", Pal.Orange);
                    break;
                case Huehnerhaufen.CueCorn:
                    Sound.Play("candy", IsMe(c.Slot) ? .8f : .2f);
                    if (IsMe(c.Slot)) _pops.Add(new Pop { P = _px[c.Slot], S = "Schub!", C = Pal.Yellow, At = T });
                    break;
                case Huehnerhaufen.CueStomp:
                    Sound.Play(Random.value < .5f ? "cluck1" : "cluck2", IsMe(c.Slot) || IsMe(c.Other) ? .8f : .3f);
                    if (IsMe(c.Slot) || IsMe(c.Other) || Random.value < .3f) Burst(_px[c.Other], ColorOf(c.Other), 4);
                    if (IsMe(c.Slot)) _pops.Add(new Pop { P = _px[c.Slot], S = "Hopp!", C = Pal.Lime, At = T });
                    else if (IsMe(c.Other))
                    {
                        _shake = .5f;
                        _pops.Add(new Pop { P = _px[Me], S = "Hey!", C = Pal.Red, At = T });
                    }
                    break;
            }
        }

        private static readonly Color Shade = new Color(.12f, .06f, .2f, .22f);

        private void Hills(Painter p, float speed, float baseY, float amp, float step, Color c, int seed)
        {
            float cam = Huehnerhaufen.CamX(_t) * speed;
            int i0 = Mathf.FloorToInt(cam / step) - 1;
            int n = Mathf.CeilToInt(p.W / (step * _k)) + 3;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    int q = i0 + i;
                    float r = (((q * 73 + seed * 31) % 17) + 17) % 17 / 17f;
                    float x = (q * step - cam) * _k, rx = step * _k * (.8f + r * .35f), ry = amp * (.65f + r * .6f);
                    p.Ellipse(x + (pass == 0 ? 0 : 0), baseY + (pass == 0 ? -7 : 0), rx, ry, pass == 0 ? Shade.A(.12f) : c);
                }
            p.Rect(0, baseY, p.W, 1080 - baseY, c);
        }

        public override void Hud(Painter p)
        {
            float cam = Huehnerhaufen.CamX(_t);
            p.Push();
            if (_shake > 0 && Settings.ScreenShake)
                p.Move(Mathf.Sin(T * 60) * 14 * _shake, Mathf.Cos(T * 53) * 10 * _shake);
            float dusk = Mathf.Clamp01(_t / 70);
            p.RectV(-20, -20, p.W + 40, 1120, Conv.Mix(Conv.Hex(0x6CC8FF), Conv.Hex(0x4A3A9A), dusk),
                Conv.Mix(Conv.Hex(0xE8F8FF), Conv.Hex(0xFF9A6A), dusk));

            // Sonne, Wolken, Hügel, Hof
            float sx = p.W * .74f, sy = 210 + dusk * 330;
            for (int i = 0; i < 12; i++)
            {
                p.Push();
                p.Move(sx, sy);
                p.Turn(i * 30 + T * 6);
                p.Tri(-26, -118, 26, -118, 0, -178, Conv.Mix(Pal.Yellow, Pal.Orange, dusk).A(.8f));
                p.Pop();
            }
            p.Circle(sx + 6, sy + 8, 104, Shade.A(.12f));
            p.Circle(sx, sy, 104, Conv.Mix(Conv.Hex(0xFFE46A), Conv.Hex(0xFF9A3A), dusk));
            for (int i = 0; i < 7; i++)
            {
                float w = p.W + 500, x = Mathf.Repeat(i * 367 - cam * _k * (.05f + i % 3 * .02f), w) - 250, y = 90 + i * 97 % 260,
                    s = .7f + i % 3 * .3f;
                for (int q = 0; q < 2; q++)
                {
                    var c = q == 0 ? Shade.A(.10f) : Color.white.A(.95f);
                    float o = q == 0 ? 8 : 0;
                    p.Ellipse(x + o, y + o, 100 * s, 34 * s, c);
                    p.Circle(x - 34 * s + o, y - 20 * s + o, 40 * s, c);
                    p.Circle(x + 26 * s + o, y - 30 * s + o, 50 * s, c);
                }
            }

            Hills(p, .12f, 830, 210, 7.5f, Conv.Mix(Conv.Hex(0xA8E08A), Conv.Hex(0x7A5AA8), dusk * .7f), 1);
            for (int i = 0; i < 5; i++)
            {
                float st = 21, bc = cam * .28f;
                int q = Mathf.FloorToInt(bc / st) + i;
                float x = (q * st - bc) * _k;
                if (q % 2 == 0) Barn(p, x, 850);
                else Mill(p, x, 850);
            }
            Hills(p, .4f, 930, 130, 5.5f, Conv.Mix(Conv.Hex(0x7CCB5E), Conv.Hex(0x5A4A8E), dusk * .6f), 2);

            for (int i = 0; i < G.Obstacles.Length; i++)
            {
                var o = G.Obstacles[i];
                if (o.X1 < cam - 3) continue;
                if (o.X0 > cam + p.W / _k + 2) break;
                Block(p, o, i);
            }
            foreach (var c in G.Corns)
            {
                if (c.Taken || c.Pos.X < cam - 1) continue;
                if (c.Pos.X > cam + p.W / _k + 1) break;
                var q = Screen2(c.Pos.X, c.Pos.Y);
                q.y += Mathf.Sin(T * 5 + c.Pos.X) * 5;
                Cob(p, q.x, q.y, 22);
            }
            float gy = 1080 - Huehnerhaufen.Ground * _k;
            p.Rect(-20, gy - 6, p.W + 40, 200, Shade);
            p.RectV(-20, gy, p.W + 40, 200, Conv.Mix(Conv.Hex(0x57B848), Conv.Hex(0x4A3A7E), dusk * .5f),
                Conv.Mix(Conv.Hex(0x3F9438), Conv.Hex(0x35286A), dusk * .5f));
            float gs = .9f;
            int g0 = Mathf.FloorToInt(cam / gs);
            for (int i = 0; i < p.W / (_k * gs) + 2; i++)
            {
                float x = ((g0 + i) * gs - cam) * _k;
                float h = 12 + ((g0 + i) * 37 % 11 + 11) % 11;
                p.Tri(x - 9, gy + 2, x + 9, gy + 2, x + 3, gy - h, Conv.Mix(Conv.Hex(0x57B848), Conv.Hex(0x4A3A7E), dusk * .5f));
            }

            foreach (int s in Game.Setup.Slots)
                if (!IsMe(s)) Hen(p, s);
            if (Me >= 0) Hen(p, Me);
            foreach (var f in _feathers)
            {
                p.Push();
                p.Move(f.P.x, f.P.y);
                p.Turn(f.R);
                p.Ellipse(0, 0, 5, 14, f.C.A(Mathf.Clamp01((1.8f - f.Age) * 2)));
                p.Pop();
            }
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                var q = _pops[i];
                float a = T - q.At;
                if (a > .8f)
                {
                    _pops.RemoveAt(i);
                    continue;
                }
                p.Push();
                p.Alpha(Mathf.Clamp01((.8f - a) * 4));
                p.Title(q.S, q.P.x, q.P.y - 50 - a * 70, 40 * Ease.OutBack(a / .2f), q.C);
                p.Pop();
            }

            // Roter Rand links: hier fliegt man raus
            float danger = 0;
            if (Me >= 0 && G.Alive[Me]) danger = Mathf.Clamp01(1 - _px[Me].x / 420);
            for (int i = 0; i < 9; i++)
                p.Tri(-2, i * 124 - 20, -2, i * 124 + 104, 26 + danger * 26 + Mathf.Sin(T * 5 + i) * 5, i * 124 + 42,
                    Pal.Red.A(.55f + danger * .45f));
            p.Pop();

            int alive = 0;
            foreach (int s in Game.Setup.Slots)
                if (G.Alive[s]) alive++;
            Pill(p, $"Noch {alive} von {Game.Setup.Count}");
            p.Text(Mathf.Max(0, Mathf.RoundToInt(cam)) + " m", p.W / 2, 122, 28, Color.white, Align.Center, Typeface.Title, 5);
            Ranking(p, s => new RankRow
            {
                Key = G.Alive[s] ? 1e6 + G.Lives[s] * 1000 + G.Grains[s] : G.OutTick[s], Text = G.Grains[s] + " Mais",
                Out = !G.Alive[s]
            }, 7, 40, p.W - 342);
            if (Me >= 0 && G.MaxLives > 1) Hearts(p, 110, 50, G.Lives[Me], G.MaxLives);
            if ((Me < 0 || !G.Alive[Me]) && Live)
                Hint(p, Me < 0 ? "Du bist nächste Runde dabei." : "Federn gelassen. Die anderen flattern noch.", 1, Pal.Soft);
            else if (Seconds < 5) Hint(p, "Leertaste flattert. Hindernisse schieben dich nach links aus dem Bild.");
        }

        private void Hen(Painter p, int s)
        {
            if (!G.Alive[s] || Player(s) == null || !G.Shown[s] && !(IsMe(s) && G.Mine.Active) && Tick > 5) return;
            var q = _px[s];
            bool me = IsMe(s);
            byte fl = G.Tracks[s].Last.Flags;
            float r = Huehnerhaufen.Rad * _k;
            if ((fl & 1) != 0 && Mathf.Repeat(T * 8, 1) < .4f) return;
            if ((fl & 2) != 0)
                for (int i = 1; i < 4; i++) p.Circle(q.x - i * 17, q.y, r * (.7f - i * .15f), Pal.Yellow.A(.35f));
            p.Push();
            p.Move(q.x, q.y);
            p.Turn(_tilt[s] * .6f);
            p.Push();
            p.Move(6, 8);
            p.Circle(0, 0, r * .92f, Shade);
            p.Pop();
            if (me)
            {
                p.Ring(0, 0, r * 1.42f, 5, Pal.Yellow.A(.9f));
            }
            Icons.Chicken(p, 0, 0, r / 34f, ColorOf(s), T + _flap[s] * 5, _flap[s] > .05f);
            p.Pop();
            if (!me)
                p.Text(Name(s), q.x, q.y - r * 1.75f, 19, Color.white, Align.Center, null, 4, Conv.Mix(ColorOf(s), Pal.Ink, .7f));
            else
            {
                float b = Mathf.Abs(Mathf.Sin(T * 5)) * 8;
                p.Tri(q.x - 15, q.y - r * 1.8f - 18 - b, q.x + 15, q.y - r * 1.8f - 18 - b, q.x, q.y - r * 1.8f + 2 - b, Pal.Yellow);
            }
        }

        private void Block(Painter p, in Huehnerhaufen.Obstacle o, int i)
        {
            float sh = Huehnerhaufen.Shift(o, _t);
            var a = Screen2(o.X0, o.Y1 + sh);
            var b = Screen2(o.X1, o.Y0 + sh);
            float w = b.x - a.x, y0 = a.y, y1 = b.y;
            if (o.Kind == 0)
            {
                y1 = Mathf.Min(y1, 1080 - Huehnerhaufen.Ground * _k + 20);
                float h = 92;
                p.Rect(a.x + 10, y0 + 10, w, y1 - y0, Shade, 16);
                int n = 0;
                for (float y = y0; y < y1; y += h, n++)
                {
                    float off = n == 0 ? 0 : (n * 13 + i * 7) % 9 - 4;
                    float hh = Mathf.Min(h, y1 - y + 14);
                    p.RectV(a.x + off, y, w, hh, Conv.Hex(n % 2 == 0 ? 0xFFD766 : 0xF7C94E), Conv.Hex(0xE8AE3A), 16);
                    for (int k = 0; k < 4; k++)
                        p.Rect(a.x + off + 12 + k * (w - 30) / 4, y + 14 + (k * 29 + n * 17) % 44, (w - 30) / 5, 5, Conv.Hex(0xC98A2A, .7f), 2.5f);
                    p.Rect(a.x + off, y + 40, w, 8, Conv.Hex(0xC2703A));
                }
                p.Rect(a.x - 7, y0 - 4, w + 14, 24, Conv.Hex(0xFFE58A), 12);
            }
            else if (o.Kind == 1)
            {
                y0 = Mathf.Max(y0, -20);
                p.Rect(a.x + 10, y0, w, y1 - y0 + 10, Shade, 14);
                p.RectV(a.x, y0, w, y1 - y0, Conv.Hex(0xB8764A), Conv.Hex(0x9A5E36), 14);
                for (float x = a.x + 26; x < a.x + w - 8; x += 34)
                    p.Rect(x, y0, 5, y1 - y0 - 12, Conv.Hex(0x7A4626, .6f));
                for (float y = y1 - 60; y > y0 - 60; y -= 150) p.Rect(a.x - 5, y, w + 10, 26, Conv.Hex(0x8A5230), 8);
                p.Rect(a.x - 8, y1 - 26, w + 16, 30, Conv.Hex(0xD0905C), 12);
                for (int k = 0; k < 2; k++) p.Circle(a.x + 16 + k * (w - 32), y1 - 11, 6, Conv.Hex(0x5A341E));
            }
            else
            {
                float cx = (a.x + b.x) / 2;
                for (int k = -1; k <= 1; k++)
                {
                    float bx = cx + k * w * .27f, by = y0 - 62 + Mathf.Abs(k) * 12 + Mathf.Sin(T * 2 + k) * 4;
                    p.Line(bx, by + 24, cx + k * w * .12f, y0 + 8, 3, Color.white.A(.8f));
                    p.Ellipse(bx + 5, by + 7, 25, 31, Shade);
                    var c = k == 0 ? Pal.Pink : k < 0 ? Pal.Cyan : Pal.Yellow;
                    p.Ellipse(bx, by, 25, 31, c);
                    p.Ellipse(bx - 8, by - 11, 6, 9, Color.white.A(.6f));
                }
                p.Rect(a.x + 8, y0 + 9, w, y1 - y0, Shade, 18);
                p.RectV(a.x, y0, w, y1 - y0, Conv.Hex(0xE0854A), Conv.Hex(0xC26A36), 18);
                p.Frame(a.x + 5, y0 + 5, w - 10, y1 - y0 - 10, Conv.Hex(0x8A4424), 9, 14);
                p.Line(a.x + 20, y0 + 20, b.x - 20, y1 - 20, 10, Conv.Hex(0x8A4424));
                p.Line(a.x + 20, y1 - 20, b.x - 20, y0 + 20, 10, Conv.Hex(0x8A4424));
            }
        }

        private static void Cob(Painter p, float x, float y, float r)
        {
            p.Push();
            p.Move(x, y);
            p.Turn(24);
            p.Ellipse(4, 6, r * .56f, r, Shade);
            p.Ellipse(0, 0, r * .56f, r, Conv.Hex(0xFFD02E));
            for (int i = 0; i < 4; i++)
                for (int j = -1; j <= 1; j++)
                    p.Circle(j * r * .3f, -r * .6f + i * r * .38f, r * .12f, Conv.Hex(0xFFF0A0));
            p.Ellipse(-r * .4f, r * .45f, r * .24f, r * .62f, Conv.Hex(0x6CC24A));
            p.Ellipse(r * .4f, r * .45f, r * .24f, r * .62f, Conv.Hex(0x57A83A));
            p.Pop();
        }

        private static void Barn(Painter p, float x, float y)
        {
            p.Rect(x + 8, y - 180, 260, 190, Shade);
            p.Rect(x, y - 190, 260, 200, Conv.Hex(0xE0523E));
            p.Poly(new[] { new Vector2(x - 26, y - 184), new Vector2(x + 40, y - 270), new Vector2(x + 220, y - 270), new Vector2(x + 286, y - 184) },
                Conv.Hex(0x8A3A3A));
            p.Rect(x + 84, y - 110, 92, 120, Color.white, 8);
            p.Rect(x + 92, y - 102, 76, 112, Conv.Hex(0xC2402E), 6);
            p.Line(x + 96, y - 98, x + 164, y + 4, 9, Color.white);
            p.Line(x + 164, y - 98, x + 96, y + 4, 9, Color.white);
            p.Circle(x + 130, y - 212, 22, Color.white);
            p.Circle(x + 130, y - 212, 15, Conv.Hex(0x5A2A3A));
        }

        private void Mill(Painter p, float x, float y)
        {
            p.Quad(new Vector2(x + 34, y - 230), new Vector2(x + 86, y - 230), new Vector2(x + 116, y + 10), new Vector2(x + 4, y + 10),
                Conv.Hex(0xFFF2DC));
            p.Circle(x + 60, y - 232, 34, Conv.Hex(0xE0523E));
            for (int i = 0; i < 4; i++)
            {
                p.Push();
                p.Move(x + 60, y - 226);
                p.Turn(i * 90 + T * 34);
                p.Rect(-5, -140, 10, 140, Conv.Hex(0x8A5A3A), 4);
                p.Rect(3, -138, 30, 108, Color.white.A(.92f), 4);
                p.Pop();
            }
            p.Circle(x + 60, y - 226, 11, Conv.Hex(0x5A3A2A));
            p.Rect(x + 44, y - 60, 32, 70, Conv.Hex(0x8A5A3A), 14);
        }
    }
}
