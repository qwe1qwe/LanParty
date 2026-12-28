using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Weide von schräg oben: eine Herde, in der sich die Spieler verstecken.</summary>
    public sealed class SchafImSchafspelzView : GameView
    {
        private SchafImSchafspelz G => (SchafImSchafspelz)Game;

        private static Mesh _wool, _head, _legs, _clover, _bag;
        private Mesh _meadow;
        private float[] _phase, _yaw, _down;
        private Vector3[] _pos;
        private int _mine = -2;
        private float _showUntil;
        private readonly List<Splat> _splats = new List<Splat>();
        private readonly List<Bag> _bags = new List<Bag>();
        private Vector2 _cursor;
        private float _lastPoints = -1;

        private struct Splat
        {
            public Vector3 P;
            public Color C;
            public float At, Yaw, Size;
        }

        private struct Bag
        {
            public Vector3 To;
            public Color C;
            public float At;
            public int Hit;
            public int By;
        }

        private static readonly Mood Meadow = new Mood
        {
            SkyTop = 0x7CCBFF, SkyMid = 0xDDF3FF, SkyLow = 0x9FD67A, Sun = 0xFFF3CF, AmbTop = 0xBCD8FF, AmbLow = 0x7FA860,
            Fog = 0xDDF3FF,
            FogDensity = 0, SunPower = .95f, AmbPower = .48f, Bloom = .25f, SunDir = new Vector3(-.6f, -.85f, .35f)
        };

        public override Mood Mood => Meadow;
        public override string Music => "sneaky";

        private static void Prepare()
        {
            if (_wool != null) return;
            var k = new MeshKit();
            var r = new Rng(9);
            k.Paint(0xFFFDF6, 1).Move(0, .66f, 0).Ellipsoid(.42f, .36f, .56f, 14, 9);
            for (int i = 0; i < 26; i++)
            {
                float phi = Mathf.Acos(1 - 2 * (i + .5f) / 26f), th = 2.39996f * i;
                var d = new Vector3(Mathf.Cos(th) * Mathf.Sin(phi) * .4f, Mathf.Cos(phi) * .33f, Mathf.Sin(th) * Mathf.Sin(phi) * .54f);
                k.Home().Move(d.x, .66f + d.y, d.z).Sphere(r.Range(.17f, .23f), 8, 6);
            }
            k.Home().Move(0, .78f, -.62f).Sphere(.14f, 8, 6);
            _wool = k.Build("Wolle");

            k = new MeshKit();
            k.Paint(0x3A2F45).Move(0, 0, .16f).Ellipsoid(.17f, .19f, .25f, 12, 8);
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0x3A2F45).Home().Move(s * .2f, .06f, .06f).Rot(0, 0, s * -28).Ellipsoid(.14f, .05f, .07f, 8, 5);
                k.Paint(0xFFFFFF).Home().Move(s * .1f, .07f, .31f).Sphere(.06f, 8, 6);
                k.Paint(0x17121F).Home().Move(s * .1f, .07f, .355f).Sphere(.032f, 6, 5);
            }
            k.Paint(0xFFFDF6, 1).Home().Move(0, .17f, .05f).Sphere(.13f, 8, 6);
            k.Home().Move(.08f, .15f, .12f).Sphere(.09f, 7, 5);
            k.Home().Move(-.08f, .15f, .1f).Sphere(.09f, 7, 5);
            _head = k.Build("Schafskopf");

            k = new MeshKit();
            foreach (int s in new[] { -1, 1 })
                k.Paint(0x3A2F45).Home().Move(s * .2f, -.4f, 0).Cyl(.065f, .06f, .42f, 7, .02f);
            _legs = k.Build("Schafsbeine");

            k = new MeshKit();
            r = new Rng(5);
            for (int i = 0; i < 26; i++)
            {
                float a = i * 2.4f, d = Mathf.Sqrt(i / 26f) * 1.45f;
                float x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d, h = r.Range(.12f, .3f);
                for (int l = 0; l < 3; l++)
                    k.Paint(i % 3 == 0 ? 0x3FC24A : 0x58D653).Home().Move(x, h, z).Rot(0, l * 120 + i * 30, 0).Move(0, 0, .11f).Rot(-14, 0, 0)
                        .Ellipsoid(.1f, .025f, .12f, 7, 4);
                if (i % 3 == 0)
                    k.Paint(i % 2 == 0 ? 0xFFFFFF : 0xFFC2E2, 0, .15f).Home().Move(x + .1f, h + .16f, z).Sphere(.09f, 7, 5);
            }
            _clover = k.Build("Klee");
            _bag = new MeshKit().Paint(0xFFFFFF, 1).Sphere(.3f, 10, 8).Paint(0xFFFFFF).Home().Move(0, .3f, 0).Cyl(.07f, .13f, .16f, 8, .02f)
                .Build("Farbbeutel");
        }

        public override void Begin()
        {
            Prepare();
            int n = G.Count;
            _phase = new float[n];
            _yaw = new float[n];
            _down = new float[n];
            _pos = new Vector3[n];
            float X = G.HX, Z = G.HZ;
            var k = new MeshKit();
            var r = new Rng(Game.Setup.Seed ^ 3);
            k.Paint(0x76C653).At(0, -.5f, 0).Box(260, 1, 200, .1f);
            for (int i = -5; i <= 5; i++)
                k.Paint(i % 2 == 0 ? 0x86D65E : 0x7DCD58).At(i * (2 * X / 11), .01f, 0).Box(2 * X / 11 + .02f, .02f, 2 * Z, 0);

            foreach (int s in new[] { -1, 1 })
            {
                k.At(0, 0, s * (Z + .5f));
                Props.Fence(k, 2 * X + 1);
                k.At(s * (X + .5f), 0, 0, 90);
                Props.Fence(k, 2 * Z + 1);
            }
            for (int i = 0; i < 170; i++)
            {
                float x = r.Range(-X * 1.7f, X * 1.7f), z = r.Range(-Z * 2.1f, Z * 2.2f);
                bool inside = Mathf.Abs(x) < X && Mathf.Abs(z) < Z;
                k.At(x, 0, z);
                if (i % 3 == 0)
                    Props.Flower(k, new[] { 0xFFFFFF, 0xFFE14A, 0xFF8FC0, 0xA98BFF }[r.Range(0, 4)], inside ? .8f : 1.3f);
                else Props.Grass(k, 0x5FB445, inside ? .8f : 1.4f);
            }
            for (int i = 0; i < 30; i++)
            {
                float a = r.Range(0f, 6.28f);
                float x = Mathf.Cos(a) * (X + r.Range(3f, 13f)), z = Mathf.Sin(a) * (Z + r.Range(3.5f, 12f));
                if (Mathf.Abs(x) < X + 2 && Mathf.Abs(z) < Z + 2.5f || z < -Z && Mathf.Abs(x) < X * .8f) continue;
                k.At(x, 0, z, r.Range(0, 360));
                if (i % 5 == 0) Props.Rock(k, r.Range(.7f, 1.6f), 0xAEB4C2, i);
                else Props.RoundTree(k, r.Range(.9f, 1.4f), i % 3 == 0 ? 0x4FAE3E : 0x66C64C);
            }
            // Scheune und Tränke
            k.At(X * .45f, 0, Z + 7, 0);
            k.Paint(0xD8402E).Push().Move(0, 2.2f, 0).Box(8, 4.4f, 5, .1f).Pop();
            k.Paint(0x8A5A4A).Push().Move(0, 5f, 0).Rot(38, 0, 0).Box(9, .3f, 4.4f, .1f).Pop();
            k.Paint(0xFFF5E6).Push().Move(0, 1.6f, -2.55f).Box(3, 3.2f, .15f, .05f).Pop();
            k.Paint(0xB03020).Push().Move(0, 1.6f, -2.62f).Rot(0, 0, 45).Box(.3f, 3.6f, .1f, .03f).Pop();
            k.Push().Move(0, 1.6f, -2.62f).Rot(0, 0, -45).Box(.3f, 3.6f, .1f, .03f).Pop();
            k.At(-X * .6f, .3f, Z + 3);
            k.Paint(0x8A5A3A).Box(4, .8f, 1.4f, .1f);
            k.Paint(0x58C8F0).Move(0, .38f, 0).Box(3.6f, .1f, 1.1f, .02f);
            _meadow = k.Build("Weide");
            W.Ortho = true;
        }

        public override void End()
        {
            W.Ortho = false;
            Object.Destroy(_meadow);
        }

        public override void Read(ref InputFrame f)
        {
            f.SetMove(In.Move);
            f.Set(InputFrame.A, In.A);
            f.Set(InputFrame.B, In.B);
        }

        public override void Frame()
        {
            float pw = Screen.width * 1080f / Mathf.Max(1, Screen.height), X = G.HX, Z = G.HZ;
            const float pitch = 50;
            float sin = Mathf.Sin(pitch * Mathf.Deg2Rad);
            float k = Mathf.Min((pw - 340 - 40) / (2 * X + 2), 900 / ((2 * Z + 2) * sin + 1.5f));
            W.Ortho = true;
            W.OrthoSize = 540 / k;
            var q = Quaternion.Euler(pitch, 0, 0);
            var c = new Vector3(-((340 + pw - 20) / 2 - pw / 2) / k, 0, 0) + q * new Vector3(0, 22 / k, 0);
            W.Set(c - q * Vector3.forward * 70, q, Dt);
            Gfx.Static(_meadow);

            if (G.MySheep != _mine)
            {
                _mine = G.MySheep;
                _showUntil = T + 4;
                if (_mine >= 0 && Live) Sound.Play("respawn", .6f);
            }
            if (In.D) _showUntil = Mathf.Max(_showUntil, T + .15f);
            for (int i = 0; i < G.Clovers.Length; i++)
            {
                var cl = G.Clovers[i];
                float s = cl.Back > 0 ? 0 : 1;
                s = Ui.Anim("klee" + i, s, 9);
                if (s > .02f)
                {
                    Gfx.Draw(_clover, cl.Pos.Ground(.02f), i * 77 + cl.Gen * 50, s, Color.white.A(0), 0, 0, false);
                    Gfx.Decal(cl.Pos.Ground(.04f), 4.2f * s, 4.2f * s, Conv.Hex(0xE8FFB0).A(.3f), Gfx.Shape.Soft, 0, true);
                }
            }
            for (int i = _splats.Count - 1; i >= 0; i--)
            {
                var s = _splats[i];
                float a = T - s.At;
                if (a > 25)
                {
                    _splats.RemoveAt(i);
                    continue;
                }
                float e = Ease.OutBack(a / .2f) * s.Size;
                var col = s.C.A(Mathf.Clamp01((25 - a) / 4) * .9f);
                Gfx.Decal(s.P, 1.5f * e, 1.5f * e, col, Gfx.Shape.Disc, s.Yaw, false, .05f);
                for (int j = 0; j < 6; j++)
                {
                    float an = (s.Yaw + j * 60 + j * j * 17) * Mathf.Deg2Rad, d = (.75f + j % 3 * .22f) * e;
                    Gfx.Decal(s.P + new Vector3(Mathf.Cos(an) * d, 0, Mathf.Sin(an) * d), .42f * e, .42f * e, col, Gfx.Shape.Disc, 0, false, .05f);
                }
            }
            for (int i = 0; i < G.Count; i++)
            {
                var o = G.Tracks[i].Sample(RTick);
                if (!o.Valid) continue;
                int mode = o.Flags & 3;
                bool painted = (o.Flags & 4) != 0;
                float v = o.Vel.Flat.Len;
                _yaw[i] = Mathf.LerpAngle(_yaw[i], o.Yaw * Mathf.Rad2Deg, 1 - Mathf.Exp(-12 * Dt));
                _phase[i] += Dt * (3 + v * 3.2f) * (v > .3f ? 1 : 0);
                float walk = Mathf.Clamp01(v / 2f), bob = Mathf.Abs(Mathf.Sin(_phase[i])) * .07f * walk;
                _down[i] = Mathf.Lerp(_down[i], mode == 2 ? 1 : 0, 1 - Mathf.Exp(-9 * Dt));
                var p = o.Pos.U();
                _pos[i] = p;
                bool dizzy = mode == 3;
                var tint = painted ? Conv.Hex(0xFF5FB4) : Color.white;
                var root = Matrix4x4.TRS(p + Vector3.up * bob,
                    Quaternion.Euler(0, _yaw[i], dizzy ? Mathf.Sin(T * 13 + i) * 14 : Mathf.Sin(_phase[i]) * 3 * walk), Vector3.one * 1.22f);
                Gfx.Draw(_wool, root, tint);
                var head = root
                    * Matrix4x4.TRS(new Vector3(0, Mathf.Lerp(.86f, .3f, _down[i]) + (_down[i] > .5f ? Mathf.Sin(T * 14 + i) * .03f : 0),
                            .52f + _down[i] * .12f),
                        Quaternion.Euler(_down[i] * 50, dizzy ? Mathf.Sin(T * 9) * 30 : Mathf.Sin(T * .7f + i * 1.9f) * 14 * (1 - _down[i]), 0),
                        Vector3.one);
                Gfx.Draw(_head, head, tint);
                float sw = Mathf.Sin(_phase[i]) * 26 * walk;
                Gfx.Draw(_legs, root * Matrix4x4.TRS(new Vector3(0, .42f, .28f), Quaternion.Euler(sw, 0, 0), Vector3.one), Color.white.A(0));
                Gfx.Draw(_legs, root * Matrix4x4.TRS(new Vector3(0, .42f, -.3f), Quaternion.Euler(-sw, 0, 0), Vector3.one), Color.white.A(0));
                if (Settings.Outlines)
                {
                    Gfx.Outline(_wool, root, Conv.Hex(0x5A4A5E));
                    Gfx.Outline(_head, head, Conv.Hex(0x1B1230));
                }

                if (dizzy)
                    for (int j = 0; j < 3; j++)
                    {
                        float an = T * 5 + j * 2.1f;
                        Gfx.Draw(Gfx.StarMesh, p + new Vector3(Mathf.Cos(an) * .55f, 1.7f, Mathf.Sin(an) * .55f), Quaternion.Euler(0, T * 200, 0),
                            Vector3.one * .13f, Pal.Yellow, .5f, 0, false);
                    }
            }
            // Fliegende Farbbeutel
            for (int i = _bags.Count - 1; i >= 0; i--)
            {
                var b = _bags[i];
                float a = (T - b.At) / .22f;
                if (a >= 1)
                {
                    _bags.RemoveAt(i);
                    var col = b.C;
                    _splats.Add(new Splat
                    {
                        P = b.To + Vector3.up * (.03f + _splats.Count % 20 * .002f), C = col, At = T, Yaw = Random.Range(0, 360),
                        Size = b.Hit >= 0 ? 1.1f : .9f
                    });
                    Fx.Drops(b.To + Vector3.up * .5f, col, 16, 5, .16f, 0);
                    Sound.At("splat", b.To, .7f, 1, 200);
                    if (b.Hit >= 0) Sound.At("baa" + (1 + b.Hit % 3), b.To, .8f, 1, 200);
                    continue;
                }
                var from = W.Cam.transform.position + W.Cam.transform.rotation * new Vector3(0, -W.OrthoSize * 1.1f, 30);
                Gfx.Draw(_bag, Vector3.Lerp(from, b.To, a) + Vector3.up * Mathf.Sin(a * Mathf.PI) * 3, Quaternion.Euler(T * 700, T * 300, 0),
                    Vector3.one * Mathf.Lerp(2.4f, 1, a), b.C, .2f);
            }
            _cursor = AimPoint();
            if (Live && Tick > 60 && Me >= 0 && Fire && !App.I.PauseOpen)
            {
                if (G.MyAmmo > 0 && G.MyDizzy <= 0)
                {
                    var g = W.GroundPoint(_cursor, .4f);
                    Net.Command(w =>
                    {
                        w.Float(g.x);
                        w.Float(g.z);
                    });
                    Sound.Play("throw", .7f);
                }
                else Sound.Play("wrong", .5f);
            }
            if (G.MyEat > .02f && Live) Sound.Loop("munch", .5f);
        }

        protected override void OnCue(in Cue c)
        {
            switch (c.Type)
            {
                case SchafImSchafspelz.CueShot:
                    _bags.Add(new Bag { To = new Vector3(c.Pos.X, .05f, c.Pos.Z), C = ColorOf(c.Slot), At = T, Hit = (int)c.Value, By = c.Slot });
                    if (IsMe(c.Slot) && c.Value >= 0) _lastPoints = T;
                    break;
                case SchafImSchafspelz.CueCaught:
                    {
                        var p = c.Pos.U();
                        Sound.Play(IsMe(c.Other) ? "caught" : "found", IsMe(c.Slot) || IsMe(c.Other) ? .9f : .35f);
                        Fx.Text(p + Vector3.up * 1.5f, Name(c.Other) + "!", ColorOf(c.Other), 44);
                        Fx.Stars(p + Vector3.up, Pal.Yellow, 9);
                        Feed($"{Name(c.Slot)} enttarnt {Name(c.Other)}", ColorOf(c.Slot));
                        if (IsMe(c.Other))
                        {
                            W.Shake(.4f);
                            Banner("Enttarnt!", Pal.Red);
                        }
                        else if (IsMe(c.Slot)) Banner("Volltreffer! +3", Pal.Lime, 80);
                        break;
                    }
                case SchafImSchafspelz.CueEaten:
                    Sound.Play("pop", .4f, 1.2f);
                    Fx.Crumbs(new Vector3(c.Pos.X, .3f, c.Pos.Z), Conv.Hex(0x58D653), 8, 3);
                    break;
            }
        }

        public override void Hud(Painter p)
        {
            Timer(p, SchafImSchafspelz.Duration - Seconds);
            Ranking(p, s => new RankRow { Key = G.Points[s], Text = G.Points[s] + " P." }, 10);
            int m = G.MySheep;
            if (m >= 0 && m < G.Count)
            {
                var s = W.ToScreen(_pos[m] + Vector3.up * 1.5f);
                float show = Ui.Anim("ichpfeil", T < _showUntil ? 1 : 0, 9);
                if (show > .02f)
                {
                    float b = Mathf.Abs(Mathf.Sin(T * 5)) * 14;
                    p.Push();
                    p.Alpha(show);
                    p.Title("Das bist du!", s.x, s.y - 70 - b, 32, Pal.Yellow);
                    p.Tri(s.x - 20, s.y - 44 - b, s.x + 20, s.y - 44 - b, s.x, s.y - 12 - b, Pal.Ink);
                    p.Tri(s.x - 14, s.y - 41 - b, s.x + 14, s.y - 41 - b, s.x, s.y - 18 - b, Pal.Yellow);
                    p.Pop();
                }
                if (G.MyEat > .01f)
                {
                    p.Arc(s.x, s.y - 30, 24, 9, 0, 360, Pal.Night.A(.7f));
                    p.Arc(s.x, s.y - 30, 24, 9, 0, 360 * G.MyEat, Pal.Lime);
                }
            }

            if (Me < 0)
            {
                Hint(p, "Du bist nächste Runde dabei.", 1, Pal.Soft);
                return;
            }
            if (G.MyDizzy > 0) Hint(p, "Enttarnt! Du schlüpfst gleich in ein anderes Schaf …", 1, Pal.Orange);
            else if (Seconds < 8) Hint(p, "Leertaste auf dem Klee halten = fressen. Klick = Farbbeutel.");

            // Fadenkreuz und Vorrat
            float r = 26;
            var cc = G.MyAmmo > 0 ? ColorOf(Me) : Pal.Dim;
            p.Ring(_cursor.x, _cursor.y, r + 2, 7, Pal.Ink.A(.7f));
            p.Ring(_cursor.x, _cursor.y, r, 3.5f, Color.white);
            p.Circle(_cursor.x, _cursor.y, 5, cc);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90 * Mathf.Deg2Rad;
                p.Line(_cursor.x + Mathf.Cos(a) * (r - 6), _cursor.y + Mathf.Sin(a) * (r - 6), _cursor.x + Mathf.Cos(a) * (r + 9),
                    _cursor.y + Mathf.Sin(a) * (r + 9), 4, Color.white);
            }
            float bx = p.W / 2 - (SchafImSchafspelz.MaxAmmo - 1) * 38;
            p.Rect(bx - 48, 900, 96 + (SchafImSchafspelz.MaxAmmo - 1) * 76, 66, Pal.Night.A(.7f), 33);
            for (int i = 0; i < SchafImSchafspelz.MaxAmmo; i++)
            {
                float x = bx + i * 76;
                bool on = i < G.MyAmmo;
                p.Circle(x, 933, 22, Pal.PanelLite.A(.5f));
                if (on)
                {
                    p.Circle(x, 936, 21, ColorOf(Me));
                    p.Rect(x - 7, 908, 14, 12, Color.white, 3);
                    p.Circle(x - 7, 929, 6, Color.white.A(.5f));
                }
                else if (i == G.MyAmmo) p.Arc(x, 933, 19, 6, 0, 360 * G.MyReload, Color.white.A(.8f));
            }
        }
    }
}
