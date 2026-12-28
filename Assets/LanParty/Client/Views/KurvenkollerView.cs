using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Leuchtlinien auf dunklem Grund, ganze Arena im Blick.</summary>
    public sealed class KurvenkollerView : GameView
    {
        private Kurvenkoller G => (Kurvenkoller)Game;

        private Mesh _field;
        private readonly int[] _baked = new int[32];
        private int _version = -1;
        private readonly List<Mesh> _old = new List<Mesh>();
        private int _used;
        private readonly Mesh _live = new Mesh { name = "Frische Linien" };
        private readonly MeshKit _kit = new MeshKit();
        private float _k;
        private readonly List<Vector3> _own = new List<Vector3>();
        private float _heatAt;
        private float _flash;
        private readonly Vector3[] _heads = new Vector3[32];
        private readonly float[] _dead = new float[32];

        private static readonly Mood Neon = new Mood
        {
            SkyTop = 0x080418, SkyMid = 0x0E0726, SkyLow = 0x080418, Sun = 0xFFFFFF, AmbTop = 0xFFFFFF, AmbLow = 0xFFFFFF,
            Fog = 0x080418,
            FogDensity = 0, SunPower = 0, AmbPower = .55f, RimPower = 0, Bloom = .85f, Threshold = .8f, Vignette = .5f,
            ShadowStrength = 0,
            SunDir = Vector3.down
        };

        public override Mood Mood => Neon;
        public override string Music => "neon";

        public override void Begin()
        {
            float w = G.W, h = G.H;
            var k = new MeshKit();
            k.Paint(0x120A33).Home().Floor(w / 2, h / 2, w / 2, h / 2, -.2f);
            for (float x = 10; x < w; x += 10) k.Paint(0x2C2078).Floor(x, h / 2, .1f, h / 2, -.15f);
            for (float y = 10; y < h; y += 10) k.Floor(w / 2, y, w / 2, .1f, -.15f);
            int seg = 40;
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg, d = 1f / seg;
                k.Paint(Conv.Hue(a * .5f + .5f, .75f, 1), 0, 1.6f);
                k.Floor(w * (a + d / 2), -.5f, w * d / 2 + .02f, .5f, .3f);
                k.Paint(Conv.Hue(a * .5f, .75f, 1), 0, 1.6f);
                k.Floor(w * (a + d / 2), h + .5f, w * d / 2 + .02f, .5f, .3f);
                if (i % 2 == 0)
                {
                    k.Paint(Conv.Hue(.5f - a * .5f + .02f, .75f, 1), 0, 1.6f);
                    k.Floor(-.5f, h * (a + d), .5f, h * d + .02f, .3f);
                    k.Paint(Conv.Hue(1 - a * .5f, .75f, 1), 0, 1.6f);
                    k.Floor(w + .5f, h * (a + d), .5f, h * d + .02f, .3f);
                }
            }
            _field = k.Build("Neonfeld");
            for (int i = 0; i < 32; i++) _dead[i] = -9;
            _live.MarkDynamic();
        }

        public override void End()
        {
            foreach (var m in _old) Object.Destroy(m);
            Object.Destroy(_live);
            Object.Destroy(_field);
            W.Ortho = false;
        }

        public override void Read(ref InputFrame f) => f.SetMove(new V2(In.Move.X, 0));

        public override void Predict(in InputFrame f)
        {
            if (G.Running && Tick >= 0 && !G.Frozen(Mathf.FloorToInt(Tick)) && G.Mine.Active)
            {
                G.Mine.Step(f);
                var c = G.Mine.Current;
                _own.Add(new Vector3(c.Pos.X, Kurvenkoller.GapAt(c) ? -1 : Kurvenkoller.RadiusOf(c), c.Pos.Y));
                if (_own.Count > 60) _own.RemoveAt(0);
            }
        }

        // ---- Linien als Netze: fertige Abschnitte werden einmal gebacken, nur die frischen Enden je Bild neu gebaut ----
        private void Strip(int slot, int from, int to, bool tip)
        {
            var t = G.Trails[slot];
            var col = ColorOf(slot);
            bool first = true;
            Vector3 pl = default, pr = default;
            for (int i = Mathf.Max(0, from); i <= to && i < t.Count; i++)
            {
                var d = t[i];
                if (d.Gap || i == 0 || t[i - 1].Gap)
                {
                    if (!d.Gap) Dot(d.Pos.U(), d.Rad / 20f, col);
                    first = true;
                    if (d.Gap) continue;
                }

                var a = t[Mathf.Max(0, i - 1)].Pos.U();
                var b = t[Mathf.Min(t.Count - 1, i + 1)].Pos.U();
                if (i + 1 < t.Count && t[i + 1].Gap) b = d.Pos.U();
                if (i > 0 && t[i - 1].Gap) a = d.Pos.U();
                Edge(d.Pos.U(), a, b, d.Rad / 20f, col, ref first, ref pl, ref pr);
                if (i + 1 >= t.Count || t[i + 1].Gap) Dot(d.Pos.U(), d.Rad / 20f, col);
            }
        }

        private void Edge(Vector2 p, Vector2 a, Vector2 b, float r, Color c, ref bool first, ref Vector3 pl, ref Vector3 pr)
        {
            var dir = (b - a).normalized;
            if (dir.sqrMagnitude < .5f) dir = Vector2.right;
            var n = new Vector2(-dir.y, dir.x) * r;
            var l = new Vector3(p.x + n.x, .2f, p.y + n.y);
            var q = new Vector3(p.x - n.x, .2f, p.y - n.y);
            if (!first)
            {
                _kit.Paint(c, 0, 1.35f - .75f * (c.r * .3f + c.g * .59f + c.b * .11f));
                int i0 = _kit.Vert(pl, Vector3.up), i1 = _kit.Vert(l, Vector3.up), i2 = _kit.Vert(q, Vector3.up),
                    i3 = _kit.Vert(pr, Vector3.up);
                _kit.T.Add(i0);
                _kit.T.Add(i1);
                _kit.T.Add(i2);
                _kit.T.Add(i0);
                _kit.T.Add(i2);
                _kit.T.Add(i3);
            }
            first = false;
            pl = l;
            pr = q;
        }

        private void Dot(Vector2 p, float r, Color c)
        {
            _kit.Paint(c, 0, 1.35f - .75f * (c.r * .3f + c.g * .59f + c.b * .11f));
            int m = _kit.Vert(new Vector3(p.x, .2f, p.y), Vector3.up);
            for (int i = 0; i < 10; i++)
            {
                float a = -i * .628318f;
                _kit.Vert(new Vector3(p.x + Mathf.Cos(a) * r, .2f, p.y + Mathf.Sin(a) * r), Vector3.up);
            }
            for (int i = 0; i < 10; i++)
            {
                _kit.T.Add(m);
                _kit.T.Add(m + 1 + i);
                _kit.T.Add(m + 1 + (i + 1) % 10);
            }
        }

        private void Fill(Mesh m)
        {
            m.Clear();
            m.indexFormat = _kit.V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.SetVertices(_kit.V);
            m.SetNormals(_kit.N);
            m.SetColors(_kit.C);
            m.SetUVs(0, _kit.UV);
            m.SetTriangles(_kit.T, 0);
            m.RecalculateBounds();
        }

        private void ResetKit()
        {
            _kit.V.Clear();
            _kit.N.Clear();
            _kit.C.Clear();
            _kit.UV.Clear();
            _kit.T.Clear();
            _kit.Home();
        }

        public override void Frame()
        {
            if (_version != G.TrailVersion)
            {
                _version = G.TrailVersion;
                System.Array.Clear(_baked, 0, 32);
                _used = 0;
                _own.Clear();
            }
            float pw = Screen.width * 1080f / Mathf.Max(1, Screen.height);
            float left = 356, right = pw - 24;
            _k = Mathf.Min((right - left) / (G.W + 3), 930f / (G.H + 3));
            W.Ortho = true;
            W.OrthoSize = 540 / _k;
            float cx = G.W / 2 - ((left + right) / 2 - pw / 2) / _k, cz = G.H / 2 + (553 - 540) / _k;
            W.Set(new Vector3(cx, 60, cz), Quaternion.Euler(90, 0, 0), Dt);
            if (_flash > 0) _flash -= Dt * 2;
            W.Post.Aberration = 0;

            bool bake = false;
            foreach (int s in Game.Setup.Slots)
                if (G.Trails[s].Count - _baked[s] > 60) bake = true;
            if (bake)
            {
                ResetKit();
                foreach (int s in Game.Setup.Slots)
                {
                    int to = G.Trails[s].Count - 24;
                    if (to <= _baked[s] + 4) continue;
                    Strip(s, _baked[s], to, false);
                    _baked[s] = to;
                }
                if (_used >= _old.Count) _old.Add(new Mesh { name = "Linien" });
                Fill(_old[_used++]);
            }
            ResetKit();
            foreach (int s in Game.Setup.Slots)
            {
                var t = G.Trails[s];
                var tr = G.HeadTracks[s];
                bool mine = IsMe(s) && G.Mine.Active;
                if (mine)
                {
                    var v = G.Mine.View(Alpha);
                    _heads[s] = new Vector3(v.X, .4f, v.Y);
                }
                else if (!tr.Empty)
                {
                    var q = tr.Sample(RTick).Pos;
                    _heads[s] = new Vector3(q.X, .4f, q.Y);
                }

                if (t.Count == 0) continue;
                int hidden = mine || !G.Alive[s] ? 0 : Mathf.Clamp(Mathf.CeilToInt((tr.LastTick - RTick) / 2f), 0, 20);
                int end = t.Count - 1 - hidden;
                Strip(s, _baked[s], end, true);
                if (!G.Alive[s] || end < 0 || t[end].Gap) continue;
                var c = ColorOf(s);
                bool first = false;
                var last = t[end];
                Vector2 lp = last.Pos.U(), hp = new Vector2(_heads[s].x, _heads[s].z);
                float r = last.Rad / 20f;
                Vector3 pl = default, pr = default;
                first = true;

                if (mine)
                {
                    int best = _own.Count;
                    float bd = 9;
                    for (int i = 0; i < _own.Count; i++)
                    {
                        float d = (new Vector2(_own[i].x, _own[i].z) - lp).sqrMagnitude;
                        if (d <= bd)
                        {
                            bd = d;
                            best = i;
                        }
                    }
                    var prev = lp;
                    Edge(lp, lp, best + 1 < _own.Count ? new Vector2(_own[best + 1].x, _own[best + 1].z) : hp, r, c, ref first, ref pl, ref pr);
                    for (int i = best + 1; i < _own.Count; i++)
                    {
                        if (_own[i].y < 0) break;
                        var q = new Vector2(_own[i].x, _own[i].z);
                        Edge(q, prev, q, _own[i].y, c, ref first, ref pl, ref pr);
                        prev = q;
                    }
                }
                else
                {
                    Edge(lp, lp, hp, r, c, ref first, ref pl, ref pr);
                    Edge(hp, lp, hp, r, c, ref first, ref pl, ref pr);
                }
            }

            Fill(_live);
            Gfx.Static(_field, null, null, false);
            for (int i = 0; i < _used; i++) Gfx.Static(_old[i], null, null, false);
            if (_kit.V.Count > 0) Gfx.Static(_live, null, null, false);

            foreach (int s in Game.Setup.Slots)
                if (G.Alive[s])
                {
                    bool me = IsMe(s);
                    byte fl = G.HeadFlags[s];
                    float r = Mathf.Max(1.15f, (G.HeadTracks[s].Last.Extra / 20f) * 1.5f);
                    Gfx.Draw(Gfx.DiscMesh, _heads[s], Quaternion.identity, new Vector3(r, 1, r), Color.white.A(1), .9f, 0, false);
                    Gfx.Sprite(_heads[s] + Vector3.up, r * 6, ColorOf(s).A(me ? .8f : .4f), Gfx.Shape.Soft, 1.5f);
                    if ((fl & 2) != 0)
                        Gfx.Sprite(_heads[s] + Vector3.up, r * 6.5f, Color.white.A(.8f), Gfx.Shape.Ring, 1.2f, true, .1f);
                    if (me)
                        Gfx.Sprite(_heads[s] + Vector3.up, 9 + Mathf.Sin(T * 7), Color.white.A(.55f), Gfx.Shape.Ring, 1.3f, true, .07f);
                }
        }

        protected override void OnCue(in Cue c)
        {
            var p = new Vector3(c.Pos.X, .5f, c.Pos.Y);
            switch (c.Type)
            {
                case Kurvenkoller.CueDead:
                    _dead[c.Slot] = T;
                    Sound.Play("zap", IsMe(c.Slot) ? 1 : .45f);
                    Fx.Sparks(p, ColorOf(c.Slot), 26, 26, 2.2f, .55f, 0);
                    Fx.Flash(p, ColorOf(c.Slot), 22, .3f);
                    if (IsMe(c.Slot))
                    {
                        W.Shake(.8f);
                        Banner("Autsch!", Pal.Red);
                    }
                    else if (Game.Setup.Count <= 8) Feed(Name(c.Slot) + " ist rausgeflogen", ColorOf(c.Slot));
                    break;
                case Kurvenkoller.CueTake:
                    {
                        var k = (Kurvenkoller.Item)(int)c.Value;
                        bool good = k <= Kurvenkoller.Item.Slow || k == Kurvenkoller.Item.Erase;
                        Sound.Play(k == Kurvenkoller.Item.Erase ? "erase" : good || IsMe(c.Slot) ? "pickup" : "powerbad", .8f);
                        Fx.Flash(p, good ? Pal.Lime : Pal.Red, 16, .3f);
                        if (k == Kurvenkoller.Item.Erase)
                        {
                            _flash = 1;
                            Feed(Name(c.Slot) + " wischt alles weg", ColorOf(c.Slot));
                        }
                        else if (!good) Feed($"{Name(c.Slot)}: {ItemNames[(int)k]} für alle anderen", ColorOf(c.Slot));
                        else if (IsMe(c.Slot)) Feed(ItemNames[(int)k] + "!", Pal.Lime);
                        break;
                    }
                case Kurvenkoller.CueHeat:
                    _heatAt = T;
                    if (c.Value > 1)
                    {
                        Sound.Play("count", .7f);
                        Banner("Durchgang " + (int)c.Value, Pal.Cyan);
                    }
                    break;
                case Kurvenkoller.CueHeatEnd:
                    Sound.Play(c.Slot >= 0 && IsMe(c.Slot) ? "yay" : "applause", .6f);
                    if (c.Slot >= 0)
                        Banner(IsMe(c.Slot) ? "Durchgang gewonnen!" : Name(c.Slot) + " gewinnt den Durchgang", ColorOf(c.Slot), 74);
                    break;
            }
        }

        private static readonly string[] ItemNames = { "Geist", "Dünn", "Schnecke", "Raser", "Verdreht", "Dick", "Radierer" };

        private static void Symbol(Painter p, int k, float x, float y, float r)
        {
            var w = Color.white;
            switch (k)
            {
                case 0:
                    p.Circle(x, y - r * .1f, r * .5f, w);
                    p.Rect(x - r * .5f, y - r * .1f, r, r * .5f, w);
                    for (int i = -1; i <= 1; i++) p.Circle(x + i * r * .33f, y + r * .42f, r * .17f, w);
                    p.Circle(x - r * .18f, y - r * .12f, r * .1f, Pal.Ink);
                    p.Circle(x + r * .18f, y - r * .12f, r * .1f, Pal.Ink);
                    break;
                case 1:
                    p.Line(x - r * .55f, y, x + r * .55f, y, r * .12f, w);
                    p.Tri(x, y - r * .2f, x - r * .18f, y - r * .5f, x + r * .18f, y - r * .5f, w);
                    p.Tri(x, y + r * .2f, x - r * .18f, y + r * .5f, x + r * .18f, y + r * .5f, w);
                    break;
                case 2:
                    p.Arc(x - r * .05f, y - r * .08f, r * .3f, r * .16f, 0, 360, w);
                    p.Circle(x - r * .05f, y - r * .08f, r * .1f, w);
                    p.Rect(x - r * .6f, y + r * .24f, r * 1.1f, r * .2f, w, r * .1f);
                    p.Line(x + r * .42f, y + r * .3f, x + r * .56f, y - r * .22f, r * .14f, w);
                    break;
                case 3:
                    p.Tri(x + r * .15f, y - r * .65f, x - r * .42f, y + r * .12f, x + r * .05f, y + r * .12f, w);
                    p.Tri(x - r * .15f, y + r * .65f, x + r * .42f, y - r * .12f, x - r * .05f, y - r * .12f, w);
                    break;
                case 4:
                    p.Line(x - r * .45f, y - r * .22f, x + r * .3f, y - r * .22f, r * .14f, w);
                    p.Tri(x + r * .6f, y - r * .22f, x + r * .25f, y - r * .48f, x + r * .25f, y + r * .04f, w);
                    p.Line(x + r * .45f, y + r * .24f, x - r * .3f, y + r * .24f, r * .14f, w);
                    p.Tri(x - r * .6f, y + r * .24f, x - r * .25f, y - r * .02f, x - r * .25f, y + r * .5f, w);
                    break;
                case 5: p.Rect(x - r * .58f, y - r * .24f, r * 1.16f, r * .48f, w, r * .24f); break;
                case 6:
                    p.Push();
                    p.Move(x, y);
                    p.Turn(-28);
                    p.Rect(-r * .5f, -r * .28f, r, r * .56f, w, r * .1f);
                    p.Rect(-r * .5f, -r * .28f, r * .4f, r * .56f, Conv.Hex(0xFF7FA8), r * .1f);
                    p.Pop();
                    break;
            }
        }

        private static bool Good(int k) => k <= 2 || k == 6;

        public override void Hud(Painter p)
        {
            foreach (var i in G.Items)
            {
                var s = W.ToScreen(new Vector3(i.Pos.X, .3f, i.Pos.Y));
                float r = Kurvenkoller.ItemR * _k * (1 + Mathf.Sin(T * 5 + i.Id) * .05f);
                r = Mathf.Max(r, 17);
                var c = i.Kind == Kurvenkoller.Item.Erase ? Pal.Cyan : Good((int)i.Kind) ? Conv.Hex(0x2FB84A) : Pal.Red;
                p.Shadow(s.x - r, s.y - r, r * 2, r * 2, c.A(.6f), r, 14);
                p.Circle(s.x, s.y, r, c);
                p.Ring(s.x, s.y, r, 2.5f, Color.white);
                Symbol(p, (int)i.Kind, s.x, s.y, r);
            }
            float age = Tick - G.HeatStart;
            bool frozen = G.Running && G.Frozen(Mathf.FloorToInt(Tick));
            foreach (int s in Game.Setup.Slots)
            {
                if (!G.Alive[s]) continue;
                var h = W.ToScreen(_heads[s]);
                if (frozen || age < 200)
                {
                    float a = Mathf.Clamp01((200 - age) / 40f);
                    p.Text(IsMe(s) ? "Du" : Name(s), h.x, h.y - 26, IsMe(s) ? 30 : 20, IsMe(s) ? Pal.Yellow : ColorOf(s).A(a), Align.Center, null, 4,
                        Pal.Night.A(a));
                }
                if (frozen)
                {
                    float an = G.Heads[s].Ang;
                    var d = new Vector2(Mathf.Cos(an), -Mathf.Sin(an));
                    var n = new Vector2(-d.y, d.x);
                    float l = (IsMe(s) ? 56 : 34) + Mathf.Sin(T * 9) * 5;
                    Vector2 o = h;
                    var c = IsMe(s) ? Pal.Yellow : ColorOf(s);
                    p.Line(o + d * 14, o + d * (l - 8), IsMe(s) ? 7 : 4, c);
                    p.Tri(o.x + d.x * (l + 8), o.y + d.y * (l + 8), o.x + d.x * (l - 12) + n.x * 11, o.y + d.y * (l - 12) + n.y * 11,
                        o.x + d.x * (l - 12) - n.x * 11, o.y + d.y * (l - 12) - n.y * 11, c);
                }
            }

            if (G.Mine.Active && Me >= 0)
            {
                var h = G.Mine.Current;
                var s = W.ToScreen(_heads[Me]);
                int n = 0;
                void Fxs(int k, int left, int full)
                {
                    if (left <= 0) return;
                    float x = s.x + 34 + n++ * 34, y = s.y - 34;
                    var c = Good(k) ? Pal.Lime : Pal.Red;
                    p.Circle(x, y, 13, Pal.Night.A(.8f));
                    Symbol(p, k, x, y, 13);
                    p.Arc(x, y, 14, 4, 0, 360f * left / full, c);
                }
                Fxs(0, h.Ghost, 200);
                Fxs(1, h.Thin, 420);
                Fxs(2, h.Slow, 300);
                Fxs(3, h.Fast, 170);
                Fxs(4, h.Reverse, 230);
                Fxs(5, h.Thick, 260);
            }
            Ranking(p, s => new RankRow { Key = G.Score[s], Text = G.Score[s] + " P.", Out = false }, 12);
            int alive = 0;
            foreach (int s in Game.Setup.Slots)
                if (G.Alive[s]) alive++;
            p.Title("Durchgang " + G.Heat, 170, 56, 40, Color.white);
            p.Text($"{alive} noch unterwegs", 170, 100, 25, Pal.Soft, Align.Center);

            float lx = 370, ly = 1048;
            for (int i = 0; i < 7; i++)
            {
                var c = i == 6 ? Pal.Cyan : Good(i) ? Conv.Hex(0x2FB84A) : Pal.Red;
                p.Circle(lx + 14, ly, 14, c);
                Symbol(p, i, lx + 14, ly, 14);
                p.Text(ItemNames[i], lx + 36, ly, 22, Pal.Soft);
                lx += 58 + Typeface.Body.Width(ItemNames[i], 22);
            }
            p.Text("Grün hilft dir, Rot trifft alle anderen", p.W - 28, ly, 22, Pal.Dim, Align.Right);
            if (_flash > 0) p.Rect(0, 0, p.W, 1080, Color.white.A(_flash * .35f));
            if (Me < 0) Hint(p, "Du bist nächste Runde dabei.", 1, Pal.Soft);
        }
    }
}
