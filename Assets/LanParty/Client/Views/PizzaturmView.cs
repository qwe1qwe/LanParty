using System.Collections.Generic;
using LanParty.Core;
using LanParty.Net;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Isometrischer Blick auf den eigenen Kartonturm, dahinter wachsen die Türme der anderen.</summary>
    public sealed class PizzaturmView : GameView
    {
        private Pizzaturm G => (Pizzaturm)Game;

        private const float H = .62f;
        private static Mesh _box, _city, _pallet, _cloud, _back;
        private float _camY, _syncAt;
        private readonly Vector3[] _at = new Vector3[32];
        private readonly float[] _pop = new float[32];
        private Mood _mood;

        private struct Scrap
        {
            public Vector3 P, V, Size;
            public Quaternion Q;
            public Vector3 Spin;
            public Color C;
            public float Age;
        }

        private readonly List<Scrap> _scraps = new List<Scrap>();

        private static readonly Mood Dusk = new Mood
        {
            SkyTop = 0x4A3FA8, SkyMid = 0xFF9A7A, SkyLow = 0xFFC48A, Sun = 0xFFE0B0, AmbTop = 0xB0A8F0, AmbLow = 0x9A6A78,
            Fog = 0xFFB08A,
            FogDensity = 0, SunPower = .9f, AmbPower = .52f, Bloom = .4f, Rim = 0xFFC0D8, SunDir = new Vector3(-.75f, -1, .15f)
        };

        private static readonly int[] TopC = { 0x5A48B8, 0x2F5FC8, 0x141A52, 0x070718 }, LowC = { 0xFF9E72, 0x8FD0F5, 0x4A5AB8, 0x2A1A5E };

        public override Mood Mood => Dusk;
        public override string Music => "party";

        private static void Prepare()
        {
            if (_box != null) return;
            var k = new MeshKit();
            k.Tinted().Box(1, 1, 1, .045f, 1);
            k.Paint(0xFFFFFF, .35f).Home().Move(0, .5f, 0).Box(.9f, .03f, .9f, .01f, 1);
            k.Paint(0xC9772E).Home().Move(0, .52f, 0).Cyl(.31f, .31f, .02f, 22, 0);
            k.Paint(0xFFC94A).Home().Move(0, .532f, 0).Cyl(.265f, .265f, .02f, 22, 0);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.047f, d = i == 0 ? 0 : .16f;
                k.Paint(0xD8352E).Home().Move(Mathf.Cos(a) * d, .545f, Mathf.Sin(a) * d).Cyl(.045f, .045f, .02f, 9, 0);
            }
            _box = k.Build("Karton");

            k = new MeshKit();
            k.Paint(0x6A5A94).Box(4.6f, .3f, 4.6f, .1f);
            k.Paint(0xE8B878).Home().Move(0, .22f, 0).Box(3.7f, .16f, 3.7f, .04f);
            for (int i = -2; i <= 2; i++) k.Paint(0xC9945A).Home().Move(i * .75f, .32f, 0).Box(.55f, .06f, 3.7f, .02f);
            _pallet = k.Build("Palette");
            k = new MeshKit();
            Props.Cloud(k, 1, 0xFFFFFF, .2f);
            _cloud = k.Build("Wolke");

            k = new MeshKit();
            var r = new Rng(31);
            k.Paint(0x4F437E).Move(12, -1.05f, 12).Box(200, 1.6f, 200, .1f);
            for (int x = -9; x <= 12; x++)
                for (int z = -9; z <= 12; z++)
                    k.Paint((x + z) % 2 == 0 ? 0x5C4F92 : 0x564A8A).At(x * 6, -.3f, z * 6).Box(5.8f, .2f, 5.8f, .08f, 1);
            int[] wall = { 0x6E5AA8, 0x8A5A9A, 0x5A6AB0, 0xA8607A, 0x4F4A90 };
            for (int i = 0; i < 90; i++)
            {
                float u = r.Range(-52f, 52f), v = r.Range(38f, 88f);
                float x = (u + v) * .7071f, z = (v - u) * .7071f, w = r.Range(3.5f, 6.5f), h = r.Range(5f, 24f) + (v - 38) * .25f;
                k.Paint(wall[i % 5]).At(x, h / 2 - .4f, z).Box(w, h, w, .15f, 1);
                k.Paint(Conv.Mix(Conv.Hex(wall[i % 5]), Color.black, .25f)).At(x, h - .2f, z).Box(w + .3f, .5f, w + .3f, .1f, 1);
                for (float y = 1.4f; y < h - 1; y += 1.7f)
                    for (int c = 0; c < 3; c++)
                    {
                        if (r.Chance(.35f)) continue;
                        int g = r.Chance(.3f) ? 0x8FE8FF : 0xFFE08A;
                        float o = (c - 1) * w * .28f;
                        k.Paint(g, 0, .9f).At(x + o, y, z - w / 2 - .02f).Box(w * .16f, .9f, .05f, 0);
                        if (r.Chance(.35f)) continue;
                        k.At(x - w / 2 - .02f, y, z + o).Box(.05f, .9f, w * .16f, 0);
                    }
            }
            _city = k.Build("Stadt");

            // Himmel als großes Viereck mit Verlauf (die Kamera ist orthografisch)
            var m = new Mesh { name = "Himmelsverlauf" };
            m.SetVertices(new List<Vector3>
            {
                new Vector3(-1, -1, 0), new Vector3(-1, 0, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0),
                new Vector3(1, -1, 0)
            });
            var n = new List<Vector3>();
            for (int i = 0; i < 6; i++) n.Add(Vector3.back);
            m.SetNormals(n);
            var lo = new Color32(0, 0, 0, 255);
            var hi = new Color32(255, 255, 255, 255);
            m.SetColors(new List<Color32> { hi, hi, hi, hi, hi, hi });
            m.SetUVs(0, new List<Vector4> { Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero });
            m.SetTriangles(new List<int> { 0, 1, 4, 0, 4, 5, 1, 2, 3, 1, 3, 4 }, 0);
            m.RecalculateBounds();
            _back = m;
        }

        public override void Begin()
        {
            Prepare();
            G.Local = true;
            int me = Me >= 0 ? Me : Game.Setup.Slots[0];
            _at[me] = Vector3.zero;
            int i = 0;
            var fwd = new Vector3(.7071f, 0, .7071f);
            var side = new Vector3(.7071f, 0, -.7071f);
            int[] perRow = { 4, 5, 6, 7, 8, 8 };
            int row = 0, inRow = 0;
            foreach (int s in Game.Setup.Slots)
            {
                if (s == me) continue;
                int n = Mathf.Min(perRow[row], Game.Setup.Count - 1 - (i - inRow));
                float u = (inRow - (n - 1) / 2f) * 7.4f;
                if (row == 0) u += inRow < n / 2f ? -3.7f * (n % 2 == 0 ? 1 : 0) : 3.7f * (n % 2 == 0 ? 1 : 0);
                _at[s] = fwd * (row == 0 ? 3.5f : 3.5f + row * 7.5f) + side * u;
                if (row == 0 && Mathf.Abs(u) < 4) _at[s] += side * 7.4f;
                i++;
                inRow++;
                if (inRow >= perRow[row])
                {
                    row = Mathf.Min(row + 1, perRow.Length - 1);
                    inRow = 0;
                }
            }
            W.Ortho = true;
            _camY = 3;
            _mood = Dusk.With(m => { });
        }

        public override void End() => W.Ortho = false;
        private float Now => Seconds;

        public override void Frame()
        {
            bool want = In.ADown || In.CDown;
            if (want && Live && Me >= 0 && !App.I.PauseOpen && Tick > 0) Press();
            if (G.WantResync && T > _syncAt)
            {
                _syncAt = T + 1;
                Net.SendSimple(Msg.WantFullState);
            }

            int me = Me >= 0 ? Me : BestSlot();
            float top = G.Towers[me].Height * H;
            _camY = Mathf.Lerp(_camY, Mathf.Max(top + 1.6f, 3.4f), 1 - Mathf.Exp(-4 * Dt));
            float hNow = _camY / H;
            W.Ortho = true;
            W.OrthoSize = 9.4f;
            var q = Quaternion.Euler(30, 45, 0);
            float pw = Screen.width / (float)Mathf.Max(1, Screen.height);
            var focus = _at[me] + Vector3.up * _camY;
            W.Set(focus - q * Vector3.forward * 70 + q * new Vector3(-1.2f, 0, 0), q, Dt);

            // Je höher der Turm, desto dunkler wird der Himmel
            float f = Mathf.Clamp(hNow / 15f, 0, 2.999f);
            int a = (int)f;
            float t = f - a;
            var hiC = Conv.Mix(Conv.Hex(TopC[a]), Conv.Hex(TopC[a + 1]), t);
            var loC = Conv.Mix(Conv.Hex(LowC[a]), Conv.Hex(LowC[a + 1]), t);
            Sky(q, hiC, loC, Mathf.Clamp01((hNow - 20) / 15));
            if (_camY < 40) Gfx.Static(_city);
            for (int i = 0; i < 22; i++)
            {
                float y = 10 + i * 3.1f;
                float u = Mathf.Repeat(i * 13.7f + T * (.5f + i % 3 * .25f), 60) - 30;
                var p = new Vector3(.7071f, 0, .7071f) * (18 + i % 4 * 9) + new Vector3(.7071f, 0, -.7071f) * u + Vector3.up * y;
                if (Mathf.Abs(y - _camY - 10) < 26)
                    Gfx.Draw(_cloud, p, 45, 1.3f + i % 3 * .6f, Color.white.A(0), 0, 0, false);
            }

            foreach (int s in Game.Setup.Slots) Tower(s);
            for (int i = _scraps.Count - 1; i >= 0; i--)
            {
                var c = _scraps[i];
                c.Age += Dt;
                if (c.Age > 2.2f)
                {
                    _scraps.RemoveAt(i);
                    continue;
                }
                c.V += Vector3.down * 22 * Dt;
                c.P += c.V * Dt;
                c.Q = Quaternion.Euler(c.Spin * Dt) * c.Q;
                _scraps[i] = c;
                Gfx.Draw(_box, c.P, c.Q, c.Size, c.C);
            }
        }

        private void Sky(Quaternion q, Color hi, Color lo, float stars)
        {
            var c = W.Cam.transform;
            var m = Matrix4x4.TRS(c.position + c.forward * 190, c.rotation, new Vector3(30, 11, 1));
            Gfx.Draw(_back, m, lo.A(1), .75f, 0, false);
            for (int i = 0; i < 9; i++)
                Gfx.Panel(Matrix4x4.TRS(c.position + c.forward * (189 - i * .1f) + c.up * (9.5f - i * 1.6f), c.rotation, new Vector3(60, 8, 1)),
                    hi.A(.3f), Gfx.Shape.Soft, false);
            if (stars > .01f)
                for (int i = 0; i < 60; i++)
                {
                    float u = Mathf.Repeat(i * 7.13f, 34) - 17, v = Mathf.Repeat(i * 4.37f - _camY * .25f, 20) - 10;
                    Gfx.Sprite(c.position + c.forward * 185 + c.right * u + c.up * v, .12f + i % 3 * .08f,
                        Color.white.A(stars * (.6f + .4f * Mathf.Sin(T * 3 + i))), Gfx.Shape.Soft, 2.5f);
                }
        }

        private int BestSlot()
        {
            int b = Game.Setup.Slots[0];
            foreach (int s in Game.Setup.Slots)
                if (G.Towers[s].Height > G.Towers[b].Height) b = s;
            return b;
        }

        private Color Shade(int slot, int layer)
        {
            var c = ColorOf(slot);
            return Conv.Mix(c, layer % 2 == 0 ? Color.white : Conv.Hex(0xE3B27A), layer % 2 == 0 ? .12f : .55f);
        }

        private void Tower(int s)
        {
            var tw = G.Towers[s];
            var o = _at[s];
            bool me = IsMe(s);
            if (_camY < 26) Gfx.Draw(_pallet, o + Vector3.down * .35f, 0, 1, Color.white.A(0));
            int n = tw.Layers.Count;
            _pop[s] = Mathf.Max(0, _pop[s] - Dt * 5);
            int from = Mathf.Max(0, Mathf.Min(n - 1, Mathf.FloorToInt((_camY - 14) / H)));
            for (int i = from; i < n; i++)
            {
                var l = tw.Layers[i];
                bool top = i == n - 1;
                float sq = top ? _pop[s] : 0;
                Gfx.Draw(_box, o + new Vector3(l.X, (i + .5f) * H - sq * .06f, l.Z), Quaternion.identity,
                    new Vector3(l.W * (1 + sq * .05f), H * (1 - sq * .2f), l.D * (1 + sq * .05f)), Shade(s, i), l.Perfect && top ? sq * .5f : 0,
                    l.Perfect ? sq * .6f : 0);
                if (me && Settings.Outlines)
                    Gfx.Outline(_box, Matrix4x4.TRS(o + new Vector3(l.X, (i + .5f) * H, l.Z), Quaternion.identity, new Vector3(l.W, H, l.D)),
                        Actors.Ink, -.2f);
            }

            var t = tw.Top;
            float topY = n * H;
            float clock = Now - tw.Clock;
            if (!me) clock -= .1f;
            bool on = clock >= 0 && Now > 0 && (S.Phase == Phase.Playing);
            if (on)
            {
                float sw = Pizzaturm.Swing(tw.Height, clock);
                bool x = Pizzaturm.AlongX(tw.Height);
                float drop = Mathf.Clamp01(clock / .15f);
                var p = o + new Vector3(t.X + (x ? sw : 0), topY + H * .5f + .05f + (1 - drop) * 1.2f, t.Z + (x ? 0 : sw));
                Gfx.Draw(_box, p, Quaternion.identity, new Vector3(t.W, H, t.D), Shade(s, tw.Height + 1), me ? .1f : 0);
                if (me)
                {
                    if (Settings.Outlines)
                        Gfx.Outline(_box, Matrix4x4.TRS(p, Quaternion.identity, new Vector3(t.W, H, t.D)), Conv.Hex(0xFFF3B0), .4f);
                    Gfx.Draw(Gfx.CubeMesh, o + new Vector3(t.X, topY + .01f, t.Z), Quaternion.identity,
                        x ? new Vector3(9, .02f, .05f) : new Vector3(.05f, .02f, 9), Color.white.A(1), .3f, 0, false, Mat.Alpha, .35f);
                }
            }

            // Figur daneben feuert den Turm an
            var a = ActorPose.At(o + (me ? new Vector3(-4.1f, 0, .2f) : new Vector3(-2.6f, 0, -2.6f)), 225);
            a.Scale = me ? 1.25f : 1;
            a.Cheer = _pop[s] > .05f ? 1 : 0;
            if (_camY < 14) Actors.Draw(Look(s), a, T);
        }

        private void Press()
        {
            var tw = G.Towers[Me];
            float t = Now - tw.Clock;
            if (t < 0) return;
            int h = tw.Height;
            int layers = tw.Layers.Count;
            var before = tw.Top;
            var res = Pizzaturm.Drop(tw, t, out var placed, out var scrap);
            G.Expect.Enqueue(tw.Height);
            Net.Command(w =>
            {
                w.UShort(h);
                w.Float(t);
            });
            Show(Me, res, scrap, h);
        }

        private void Show(int s, Pizzaturm.Outcome res, Pizzaturm.Layer scrap, int height)
        {
            var o = _at[s];
            bool me = IsMe(s);
            var tw = G.Towers[s];
            float y = (height + 1.5f) * H;
            if (scrap.W > .01f && scrap.D > .01f && _scraps.Count < 60)
            {
                var dir = new Vector3(scrap.X - tw.Top.X, 0, scrap.Z - tw.Top.Z).normalized;
                _scraps.Add(new Scrap
                {
                    P = o + new Vector3(scrap.X, y, scrap.Z), V = dir * 2.5f, Size = new Vector3(scrap.W, H, scrap.D),
                    Q = Quaternion.identity,
                    Spin = new Vector3(dir.z * 140, 0, dir.x * -140), C = Shade(s, height + 1)
                });
            }

            switch (res)
            {
                case Pizzaturm.Outcome.Perfect:
                    _pop[s] = 1;
                    if (me)
                    {
                        Sound.Play("perfect", .9f, Mathf.Pow(1.0595f, Mathf.Min(tw.Streak, 14)), 0);
                        var p = o + new Vector3(tw.Top.X, tw.Height * H, tw.Top.Z);
                        Fx.Ring(p, Pal.Yellow, 9, .5f);
                        Fx.Stars(p, Pal.Yellow, 6, 4);
                        Fx.Text(p + Vector3.up, tw.Streak > 1 ? $"Perfekt ×{tw.Streak}" : "Perfekt!", tw.Streak >= 3 ? Pal.Pink : Pal.Yellow, 50);
                    }
                    break;
                case Pizzaturm.Outcome.Cut:
                    _pop[s] = .7f;
                    if (me)
                    {
                        Sound.Play("box", .8f, 1.05f);
                        W.Shake(.05f);
                    }
                    break;
                case Pizzaturm.Outcome.Miss:
                    {
                        for (int i = 0; i < 2; i++)
                            _scraps.Add(new Scrap
                            {
                                P = o + new Vector3(tw.Top.X, (tw.Layers.Count + i + .5f) * H, tw.Top.Z),
                                V = new Vector3(Random.Range(-3f, 3f), 2, Random.Range(-3f, 3f)),
                                Size = new Vector3(tw.Top.W, H, tw.Top.D),
                                Q = Quaternion.identity, Spin = Random.insideUnitSphere * 260, C = Shade(s, tw.Height + i)
                            });
                        if (me)
                        {
                            Sound.Play("topple", .9f);
                            W.Shake(.45f);
                            Fx.Text(o + Vector3.up * tw.Height * H, "Daneben!", Pal.Red, 52);
                        }
                        break;
                    }
            }
        }

        protected override void OnCue(in Cue c)
        {
            if (IsMe(c.Slot)) return;
            int w = Mathf.FloorToInt(c.Value / 100);
            var scrap = new Pizzaturm.Layer { X = c.Pos.X, Z = c.Pos.Z, W = c.Value / 100f, D = 1 };
            float whole = Mathf.Floor(c.Value / 100f);
            scrap.W = Mathf.Max(.2f, whole);
            scrap.D = Mathf.Clamp(c.Value - whole * 100, .2f, 3.2f);
            if (c.Type == Pizzaturm.CuePerfect) scrap.W = 0;
            Show(c.Slot,
                c.Type == Pizzaturm.CuePerfect ? Pizzaturm.Outcome.Perfect
                    : c.Type == Pizzaturm.CueMiss ? Pizzaturm.Outcome.Miss
                    : Pizzaturm.Outcome.Cut,
                scrap, (int)c.Pos.Y - 1);
        }

        public override void Hud(Painter p)
        {
            Timer(p, Pizzaturm.Duration - Seconds);
            Ranking(p, s => new RankRow { Key = G.Towers[s].Height * 1000 + G.Towers[s].Perfects, Text = G.Towers[s].Height.ToString() }, 10);
            foreach (int s in Game.Setup.Slots)
                if (!IsMe(s))
                {
                    var q = W.ToScreen(_at[s] + Vector3.up * ((G.Towers[s].Layers.Count + 2.2f) * H));
                    if (q.y > 100 && q.y < 1060 && q.x > 340)
                    {
                        p.Text(Name(s), q.x, q.y, 22, Color.white, Align.Center, null, 4, Pal.Night);
                        p.Text(G.Towers[s].Height.ToString(), q.x, q.y - 28, 30, Pal.Yellow, Align.Center, Typeface.Title, 5);
                    }
                }

            if (Me < 0)
            {
                Hint(p, "Du bist nächste Runde dabei.", 1, Pal.Soft);
                return;
            }
            var tw = G.Towers[Me];
            p.Rect(p.W - 300, 24, 260, 340, Pal.Night.A(.55f), 34);
            p.Title(tw.Height.ToString(), p.W - 170, 130, 150, Color.white);
            p.Text("Kartons", p.W - 170, 226, 30, Pal.Soft, Align.Center, null, 5, Pal.Night);
            for (int i = 0; i < 3; i++)
            {
                bool on = tw.Streak > i;
                p.Star(p.W - 226 + i * 56, 290, 25, Pal.Ink.A(.8f));
                p.Star(p.W - 226 + i * 56, 290, 20, on ? Pal.Yellow : Pal.PanelLite);
            }
            p.Text(tw.Streak >= 3 ? "Dein Stapel wächst!" : "3× perfekt = breiter", p.W - 170, 336, 23, tw.Streak >= 3 ? Pal.Pink : Pal.Soft,
                Align.Center, null, 4, Pal.Night);
            if (Seconds < 5) Hint(p, "Leertaste oder Klick, wenn der Karton genau darüber ist.");
        }
    }
}
