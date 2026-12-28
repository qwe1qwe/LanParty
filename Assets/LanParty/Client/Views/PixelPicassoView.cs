using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>2D-Atelier: Motiv merken, nachpixeln, Galerie bestaunen.</summary>
    public sealed class PixelPicassoView : GameView
    {
        private PixelPicasso G => (PixelPicasso)Game;

        private const int N = PixelPicasso.Size;
        private int _color = 2;
        private bool _fill, _down;
        private readonly Dictionary<int, byte> _out = new Dictionary<int, byte>();
        private float _sendAt, _stageAt;
        private readonly float[] _pop = new float[N * N];
        private Vector2 _last;
        private int _tick = -1, _shown;

        public override Mood Mood => Mood.Cellar;
        public override string Music => "sneaky";
        public override bool Flat => true;

        public override void Begin()
        {
            _stageAt = T;
            W.ShowSky = false;
        }

        private float Left => Mathf.Max(0, (G.StageEnd - Tick) * Proto.Dt);
        private static Color C(int i) => Conv.Hex(PixelMotive.Palette[i]);

        public override void Frame()
        {
            W.ShowSky = false;
            if (_out.Count > 0 && T > _sendAt)
            {
                _sendAt = T + .05f;
                var l = new List<KeyValuePair<int, byte>>(_out);
                _out.Clear();
                for (int i = 0; i < l.Count; i += 100)
                {
                    int from = i, n = Mathf.Min(100, l.Count - i);
                    Net.Command(w =>
                    {
                        w.Byte(0);
                        w.Byte(n);
                        for (int j = 0; j < n; j++)
                        {
                            w.Byte(l[from + j].Key);
                            w.Byte(l[from + j].Value);
                        }
                    });
                }
            }
            for (int i = 0; i < _pop.Length; i++) _pop[i] = Mathf.Max(0, _pop[i] - Dt * 6);
        }

        protected override void OnCue(in Cue c)
        {
            _stageAt = T;
            _shown = 0;
            var st = (PixelPicasso.Stage)(int)c.Value;
            if (st == PixelPicasso.Stage.Draw)
            {
                Sound.Play("whistle", .5f);
                _out.Clear();
            }
            else if (st == PixelPicasso.Stage.Gallery) Sound.Play("reveal", .8f);
            else Sound.Play("card", .7f);
        }

        private static void Picture(Painter p, byte[] px, float x, float y, float size, bool grid = false)
        {
            p.Rect(x, y, size, size, Color.white);
            float c = size / N;
            for (int r = 0; r < N; r++)
                for (int i = 0; i < N;)
                {
                    int v = px[r * N + i], n = 1;
                    if (v == 0)
                    {
                        i++;
                        continue;
                    }
                    while (i + n < N && px[r * N + i + n] == v) n++;
                    p.Rect(x + i * c - .3f, y + r * c - .3f, c * n + .6f, c + .6f, C(v));
                    i += n;
                }
            if (grid)
                for (int i = 0; i <= N; i++)
                {
                    float t = i % 6 == 0 ? 3 : 1.4f;
                    var l = Conv.Hex(0xB9B2D0, i % 6 == 0 ? .9f : .55f);
                    p.Rect(x + i * c - t / 2, y, t, size, l);
                    p.Rect(x, y + i * c - t / 2, size, t, l);
                }
        }

        private static void FrameBox(Painter p, float x, float y, float s, float w, Color c)
        {
            p.Shadow(x - w, y - w + 14, s + 2 * w, s + 2 * w, Color.black.A(.35f), 10, 22);
            p.RectV(x - w, y - w, s + 2 * w, s + 2 * w, Conv.Mix(c, Color.white, .2f), Conv.Mix(c, Color.black, .2f), w * .45f);
            p.Frame(x - w, y - w, s + 2 * w, s + 2 * w, Conv.Mix(c, Color.white, .5f).A(.6f), 3, w * .45f);
            p.Rect(x - 3, y - 3, s + 6, s + 6, Conv.Mix(c, Color.black, .5f));
        }

        private void Studio(Painter p)
        {
            p.RectV(0, 0, p.W, 860, Conv.Hex(0xFFE9C9), Conv.Hex(0xFFD2A6));
            for (int i = 0; i < 14; i++) p.Rect(i * p.W / 13 - 40, 0, 34, 840, Color.white.A(.13f));
            p.RectV(0, 840, p.W, 240, Conv.Hex(0xB06E46), Conv.Hex(0x8A4E32));
            for (int i = 0; i < 9; i++) p.Rect(0, 846 + i * 27, p.W, 2.5f, Conv.Hex(0x7A4228, .5f));
            p.Rect(0, 826, p.W, 18, Color.white.A(.85f));
            var r = new Rng(12);
            for (int i = 0; i < 26; i++)
            {
                float x = r.Range(0f, p.W), y = r.Range(870f, 1070f), s = r.Range(8f, 26f);
                var c = C(2 + i % 8).A(.75f);
                p.Ellipse(x, y, s, s * .5f, c);
                p.Ellipse(x + s * 1.2f, y + s * .3f, s * .35f, s * .2f, c);
            }
        }

        private static void Easel(Painter p, float x, float y, float s)
        {
            var w = Conv.Hex(0x9A6238);
            var d = Conv.Hex(0x74451F);
            p.Line(x + s * .5f, y - 70, x + s * .5f, 1000, 20, d);
            p.Line(x + s * .12f, y + s, x - 40, 1050, 24, w);
            p.Line(x + s * .88f, y + s, x + s + 40, 1050, 24, w);
            p.Rect(x - 50, y + s + 24, s + 100, 26, w, 10);
        }

        public override void Hud(Painter p)
        {
            Studio(p);
            float age = T - _stageAt;
            int left = Mathf.CeilToInt(Left);
            switch (G.State)
            {
                case PixelPicasso.Stage.Look:
                    {
                        float s = 640, x = p.W / 2 - s / 2, y = 170;
                        Easel(p, x, y, s);
                        FrameBox(p, x, y, s, 34, Conv.Hex(0xE8A93A));
                        if (S.Phase >= Phase.Playing) Picture(p, G.Target, x, y, s);
                        else
                        {
                            p.Rect(x, y, s, s, Conv.Hex(0x4A2E7E));
                            for (int i = 0; i < 9; i++) p.Rect(x + i * s / 9, y, s / 18, s, Color.white.A(.06f));
                            p.Title("?", p.W / 2, y + s / 2, 320, Pal.Yellow);
                        }
                        p.Title("Gut merken!", p.W / 2, 84, 84, Pal.Yellow);
                        if (S.Phase >= Phase.Playing)
                            p.Title($"„{G.TargetName}“", p.W / 2, y + s + 78, 58, Color.white);
                        p.Text($"Bild {G.RoundNo + 1} von {PixelPicasso.RoundCount}", p.W - 60, 60, 30, Pal.Ink, Align.Right);
                        if (S.Phase >= Phase.Playing)
                        {
                            p.Arc(p.W - 180, 220, 90, 26, 0, 360, Pal.Night.A(.25f));
                            p.Arc(p.W - 180, 220, 90, 26, 0, 360 * Mathf.Clamp01(Left / (PixelPicasso.LookTicks / 60f)),
                                left <= 2 ? Pal.Red : Pal.Pink);
                            p.Title(left.ToString(), p.W - 180, 216, 90, Color.white);
                            if (left != _tick && left <= 3)
                            {
                                _tick = left;
                                Sound.Play("tick", .8f);
                            }
                        }
                        break;
                    }
                case PixelPicasso.Stage.Draw: Draw(p, age); break;
                case PixelPicasso.Stage.Gallery: Gallery(p, age); break;
            }
        }

        private void Set(int cell, int col)
        {
            var cv = G.Canvas[Me];
            if (cv[cell] == col) return;
            cv[cell] = (byte)col;
            _out[cell] = (byte)col;
            _pop[cell] = 1;
            G.Done[Me] = false;
        }

        private void Flood(int start, int col)
        {
            var cv = G.Canvas[Me];
            int old = cv[start];
            if (old == col) return;
            var q = new Stack<int>();
            q.Push(start);
            while (q.Count > 0)
            {
                int c = q.Pop();
                if (cv[c] != old) continue;
                Set(c, col);
                int x = c % N, y = c / N;
                if (x > 0) q.Push(c - 1);
                if (x < N - 1) q.Push(c + 1);
                if (y > 0) q.Push(c - N);
                if (y < N - 1) q.Push(c + N);
            }
            Sound.Play("splat", .6f, 1.2f);
        }

        private void Draw(Painter p, float age)
        {
            float s = 768, x = p.W / 2 - s / 2 - 60, y = 184, c = s / N;
            Easel(p, x, y, s);
            FrameBox(p, x, y, s, 26, Conv.Hex(0xC98A4E));
            bool play = Me >= 0 && Live;
            var aim = AimPoint();
            int cx = Mathf.FloorToInt((aim.x - x) / c), cy = Mathf.FloorToInt((aim.y - y) / c);
            bool on = cx >= 0 && cy >= 0 && cx < N && cy < N && !App.I.PauseOpen;

            if (Me < 0)
            {
                p.Rect(x, y, s, s, Color.white);
                p.Paragraph("Du bist nächste Runde dabei. Gleich hängen alle Werke in der Galerie.", x + 80, y + 330, s - 160, 40, Pal.Ink,
                    Align.Center);
                Timer(p, Left);
                return;
            }
            if (play && on)
            {
                bool held = In.C, erase = In.AltHeld || In.Pad && In.D;
                if ((held || erase) && _color >= 0)
                {
                    int col = erase ? 0 : _color;
                    if (_fill && !erase)
                    {
                        if (!_down) Flood(cy * N + cx, col);
                    }
                    else
                    {
                        var from = _down ? _last : new Vector2(cx, cy);
                        int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(cx - from.x), Mathf.Abs(cy - from.y))));
                        bool any = false;
                        for (int i = 0; i <= n; i++)
                        {
                            int px = Mathf.RoundToInt(Mathf.Lerp(from.x, cx, i / (float)n)),
                                py = Mathf.RoundToInt(Mathf.Lerp(from.y, cy, i / (float)n));
                            if (G.Canvas[Me][py * N + px] != col) any = true;
                            Set(py * N + px, col);
                        }
                        if (any) Sound.Play(erase || col == 0 ? "erase" : "paint", .5f, 1 + _color * .03f);
                    }
                    _last = new Vector2(cx, cy);
                    _down = true;
                }
                else _down = false;
            }
            else _down = false;
            Picture(p, G.Canvas[Me], x, y, s, true);
            for (int i = 0; i < N * N; i++)
                if (_pop[i] > 0)
                {
                    float k = _pop[i] * 5;
                    p.Rect(x + i % N * c - k, y + i / N * c - k, c + 2 * k, c + 2 * k, C(G.Canvas[Me][i]).A(.8f), 6);
                }
            if (on)
            {
                p.Frame(x + cx * c, y + cy * c, c, c, Pal.Ink, 5, 6);
                p.Rect(x + cx * c + 5, y + cy * c + 5, c - 10, c - 10, C(_color).A(.55f), 4);
            }

            // Palette
            float px0 = x + s + 70, py0 = 180;
            p.Shadow(px0 - 20, py0 + 6, 250, 600, Color.black.A(.35f), 60, 18);
            p.RectV(px0 - 20, py0 - 10, 250, 600, Conv.Hex(0xE2A56C), Conv.Hex(0xC47E45), 70);
            for (int i = 1; i < PixelMotive.Palette.Length; i++)
            {
                int k = i - 1;
                float bx = px0 + 52 + k % 2 * 104, by = py0 + 58 + k / 2 * 92;
                if (Ui.Hit("farb" + i, bx - 44, by - 42, 88, 84, out float ho, out _) || In.Digit == i % 10 && play)
                {
                    _color = i;
                    Sound.Play("pop", .7f, .8f + i * .05f);
                }
                bool sel = _color == i;
                float r = 34 + ho * 4 + (sel ? 6 : 0);
                p.Circle(bx, by + 5, r, Color.black.A(.25f));
                p.Circle(bx, by, r, C(i));
                p.Ellipse(bx - r * .3f, by - r * .4f, r * .3f, r * .16f, Color.white.A(.5f));
                if (sel) p.Ring(bx, by, r + 7, 6, Color.white);
                p.Text((i % 10).ToString(), bx + r * .8f, by + r * .7f, 19, Color.white, Align.Center, null, 4, Pal.Ink);
            }
            if (Ui.Hit("farb0", px0 + 10, py0 + 502, 190, 62, out float h0, out _))
            {
                _color = 0;
                _fill = false;
                Sound.Play("erase", .6f);
            }
            p.Rect(px0 + 10, py0 + 502, 190, 62, Conv.Mix(Color.white, Pal.Pink, h0 * .3f), 18);
            if (_color == 0) p.Frame(px0 + 6, py0 + 498, 198, 70, Pal.Ink, 5, 20);
            p.Text("Radierer", px0 + 105, py0 + 533, 28, Pal.Ink, Align.Center);

            if (Ui.Button("eimer", px0 - 10, 796, 230, 62, _fill ? "Farbeimer: an" : "Farbeimer", _fill ? BtnStyle.Good : BtnStyle.Normal, true, 25))
                _fill = !_fill;
            if (Ui.Button("leeren", px0 - 10, 872, 230, 56, "Alles weg", BtnStyle.Quiet, true, 24, "erase"))
            {
                System.Array.Clear(G.Canvas[Me], 0, N * N);
                _out.Clear();
                G.Done[Me] = false;
                Net.Command(w => w.Byte(1));
            }
            bool done = G.Done[Me];
            if (Ui.Button("fertigbild", px0 - 30, 946, 270, 86, done ? "Abgegeben" : "Fertig!", done ? BtnStyle.Good : BtnStyle.Primary, true, 0,
                        "ready")
                    && !done)
            {
                G.Done[Me] = true;
                if (_out.Count > 0)
                {
                    _sendAt = 0;
                    Frame();
                }
                Net.Command(w => w.Byte(2));
            }

            Timer(p, Left);
            p.Title($"„{G.TargetName}“ aus dem Kopf", x + s / 2, 128, 40, Color.white);
            int ready = 0;
            foreach (int o in Game.Setup.Slots)
                if (G.Done[o]) ready++;
            float fx = 60;
            p.Text("Schon fertig", 40, 186, 28, Pal.Ink);
            int q = 0;
            foreach (int o in Game.Setup.Slots)
                if (Player(o) != null)
                {
                    float ax = fx + q % 4 * 74, ay = 246 + q / 4 * 74;
                    Ui.Face(Look(o), ax, ay, 31, true, G.Done[o] ? 1 : .3f);
                    if (G.Done[o])
                    {
                        p.Circle(ax + 22, ay + 22, 13, Pal.Night);
                        Icons.Check(p, ax + 22, ay + 22, 13, Pal.Lime);
                    }
                    q++;
                }
            p.Text(In.Pad ? "RT malt, LT radiert, Steuerkreuz und A wählen die Farbe" : "Rechte Maustaste radiert", x + s / 2, 1052, 24, Color.white,
                Align.Center, null, 5, Pal.Ink);
        }

        private readonly List<int> _order = new List<int>();

        private void Gallery(Painter p, float age)
        {
            _order.Clear();
            foreach (int s in Game.Setup.Slots)
                if (Player(s) != null) _order.Add(s);
            _order.Sort((a, b) => G.Percent[a] != G.Percent[b] ? G.Percent[b].CompareTo(G.Percent[a]) : a.CompareTo(b));
            int n = _order.Count;
            float o = 250;
            Ui.SlideIn(age, 0, -300, 0);
            FrameBox(p, 70, 200, o, 20, Conv.Hex(0xE8A93A));
            Picture(p, G.Target, 70, 200, o);
            p.Title("Das Original", 70 + o / 2, 512, 38, Color.white);
            p.Title($"„{G.TargetName}“", 70 + o / 2, 562, 34, Pal.Yellow);
            p.Pop();
            p.Title("Galerie der LAN", p.W / 2 + 100, 74, 78, Pal.Yellow);
            if (Me >= 0)
            {
                float k = Ease.OutBack((age - 1.2f) / .4f);
                if (k > 0)
                {
                    p.Push();
                    p.ScaleAt(195, 720, k);
                    p.Rect(70, 640, o, 170, Pal.Night.A(.8f), 26);
                    p.Text("Dein Bild", 195, 676, 27, Pal.Soft, Align.Center);
                    p.Title(G.Percent[Me] + " %", 195, 748, 78, G.Percent[Me] >= 80 ? Pal.Lime : G.Percent[Me] >= 50 ? Pal.Yellow : Pal.Orange);
                    p.Pop();
                }
            }

            float ax = 400, aw = p.W - 440, ay = 140, ah = 800;
            int cols = 1;
            float cell = 0;
            for (int c = 1; c <= 11; c++)
            {
                int rows = Mx.CeilDiv(n, c);
                float s = Mathf.Min(aw / c - 40, ah / rows - 84);
                if (s > cell)
                {
                    cell = s;
                    cols = c;
                }
            }
            cell = Mathf.Min(cell, 300);
            int rw = Mx.CeilDiv(n, cols);
            float gx = aw / cols, gy = ah / rw;
            for (int i = 0; i < n; i++)
            {
                float at = .25f + (n - 1 - i) * Mathf.Min(.12f, 1.8f / n), k = Ease.OutBack((age - at) / .3f);
                if (k <= 0) continue;
                if (n - i > _shown)
                {
                    _shown = n - i;
                    Sound.Play("pop", .5f, .8f + .5f * (n - i) / n);
                }
                int s = _order[i];
                float x = ax + (i % cols + .5f) * gx - cell / 2, y = ay + i / cols * gy + 12;
                bool me = IsMe(s), first = G.Percent[s] == G.Percent[_order[0]] && G.Percent[s] > 0;
                float w = Mathf.Clamp(cell * .07f, 7, 18);
                p.Push();
                p.ScaleAt(x + cell / 2, y + cell / 2, k, (i * 37 % 5 - 2) * .7f);
                FrameBox(p, x, y, cell, w, first ? Pal.Gold : me ? Pal.Pink : Conv.Hex(0x8A5A3A));
                Picture(p, G.Canvas[s], x, y, cell);
                float f = Mathf.Clamp(cell * .14f, 16, 30);
                p.Text(Name(s), x + cell / 2, y + cell + w + f * .75f, f, me ? Pal.Yellow : Color.white, Align.Center, null, 4, Pal.Ink, 0, gx - 8);
                float bw = f * 3.1f;
                p.Rect(x + cell - bw + w * .6f, y + cell - f * 1.1f, bw, f * 1.5f, first ? Pal.Gold : Pal.Night, f * .5f);
                p.Text(G.Percent[s] + " %", x + cell - bw / 2 + w * .6f, y + cell - f * .35f, f,
                    first ? Pal.Ink : G.Percent[s] >= 80 ? Pal.Lime : Color.white, Align.Center, Typeface.Title);
                if (first) Icons.Crown(p, x + cell / 2, y - w - 14, 22, Pal.Gold);
                p.Pop();
            }
        }
    }
}
