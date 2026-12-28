using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Badewanne von schräg oben mit Schwimminseln und Welle.</summary>
    public sealed class VollBesetztView : WalkView
    {
        private VollBesetzt G => (VollBesetzt)Game;

        private static readonly Mesh[] Floats = new Mesh[5];
        private static Mesh _duck, _wave, _foam;
        private static Material _water;
        private Mesh _tub, _surface;
        private float _waveAt = -9, _roundAt = -9;
        private readonly float[] _dip = new float[32], _sunkAt = new float[32];
        private readonly int[] _on = new int[32];
        private int _beep;

        private static readonly Mood Bath = new Mood
        {
            SkyTop = 0x9FE3F5, SkyMid = 0xE9FBFF, SkyLow = 0xBFE9F2, Sun = 0xFFF8E8, AmbTop = 0xC4E4FF, AmbLow = 0x86AEC4,
            Fog = 0xDDF7FF,
            FogDensity = .004f, FogStart = 60, SunPower = .82f, AmbPower = .54f, Bloom = .28f,
            SunDir = new Vector3(-.35f, -1, .4f)
        };

        public override Mood Mood => Bath;
        public override string Music => "party";
        protected override Color Dust => Conv.Hex(0xE6FBFF);

        private static void Prepare()
        {
            if (_duck != null) return;
            float h = VollBesetzt.Top;
            _water = Gfx.Liquid(0x2FA9D6, 0x6FDCF0, 0xF4FFFF, .5f, .34f, .8f, .06f, .05f);

            // 0 Donut, 1 Melone, 2 Seerose, 3 Pizza, 4 Rettungsring (alle mit Radius 1, Standfläche in Höhe h)
            var k = new MeshKit();
            k.Paint(0xE8B46A).Push().Move(0, h * .2f, 0).Scale(1, .55f, 1).Torus(.72f, .28f, 34, 10).Pop();
            k.Paint(0xFF7FB8).Push().Move(0, h * .3f, 0).Scale(1, .55f, 1).Torus(.72f, .27f, 34, 10).Pop();
            k.Paint(0xFFB7D8).Push().Move(0, h * .55f, 0).Cyl(.6f, .6f, h * .45f, 28, .02f).Pop();
            for (int i = 0; i < 26; i++)
            {
                float a = i * 2.4f, r = .62f + i % 4 * .06f;
                k.Paint(new[] { 0xFFFFFF, 0xFFE14A, 0x5CE0FF, 0x8CF23B }[i % 4]).Push().Move(Mathf.Cos(a) * r, h * 1.02f + .06f, Mathf.Sin(a) * r)
                    .Rot(0, i * 40, 0).Box(.1f, .03f, .035f, .01f, 1).Pop();
            }
            Floats[0] = k.Build("Donut");

            k = new MeshKit();
            k.Paint(0x2E9A4A).Cyl(.92f, 1f, h * .95f, 34, .06f);
            k.Paint(0xE9FFD8).Push().Move(0, h * .9f, 0).Cyl(.93f, .9f, h * .07f, 34, .01f).Pop();
            k.Paint(0xFF5468).Push().Move(0, h * .94f, 0).Cyl(.84f, .82f, h * .07f, 34, .01f).Pop();
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2.4f, r = .2f + .043f * i;
                k.Paint(0x2B1A22).Push().Move(Mathf.Cos(a) * r, h * 1.01f, Mathf.Sin(a) * r).Rot(0, -a * 57, 0).Ellipsoid(.05f, .012f, .028f, 8, 5)
                    .Pop();
            }
            Floats[1] = k.Build("Melone");

            k = new MeshKit();
            k.Paint(0x57C24A).Cyl(.86f, 1f, h * .95f, 30, .05f);
            k.Paint(0x7FE066).Push().Move(0, h * .93f, 0).Cyl(.88f, .86f, h * .07f, 30, .01f).Pop();
            k.Paint(0x45A83C);
            for (int i = 0; i < 9; i++)
                k.Push().Rot(0, i * 40, 0).Move(0, h * .995f, .45f).Box(.03f, .012f, .75f, .004f, 1).Pop();
            Floats[2] = k.Build("Seerose");

            k = new MeshKit();
            k.Paint(0xD08A3E).Cyl(.95f, 1f, h, 32, .08f);
            k.Paint(0xFFD05A).Push().Move(0, h * .93f, 0).Cyl(.86f, .84f, h * .09f, 32, .01f).Pop();
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f, r = .16f + .072f * i;
                k.Paint(0xD8352E).Push().Move(Mathf.Cos(a) * r, h * 1.0f, Mathf.Sin(a) * r).Cyl(.12f, .12f, h * .05f, 14, .01f).Pop();
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i * 2.4f + 1, r = .2f + .1f * i;
                k.Paint(0x3FA84A).Push().Move(Mathf.Cos(a) * r, h * 1.02f, Mathf.Sin(a) * r).Rot(0, i * 60, 0).Ellipsoid(.07f, .015f, .035f, 8, 5)
                    .Pop();
            }
            Floats[3] = k.Build("Pizza");

            k = new MeshKit();
            for (int i = 0; i < 8; i++)
                k.Paint(i % 2 == 0 ? 0xFF4B3E : 0xFFFFFF).Push().Move(0, h * .25f, 0).Scale(1, .62f, 1).Torus(.76f, .24f, 6, 10, i * 45, i * 45 + 45)
                    .Pop();
            k.Paint(0xFFE9B8).Push().Move(0, h * .6f, 0).Cyl(.68f, .68f, h * .4f, 28, .02f).Pop();
            k.Paint(0xE0B97A);
            for (int i = -3; i <= 3; i++)
            {
                float l = Mathf.Sqrt(.44f - i * i * .036f) * 1.95f;
                k.Push().Move(i * .19f, h * 1.005f, 0).Box(.03f, .015f, l, .004f, 1).Pop();
                k.Push().Move(0, h * 1.005f, i * .19f).Box(l, .015f, .03f, .004f, 1).Pop();
            }
            Floats[4] = k.Build("Rettungsring");

            k = new MeshKit();
            Props.DuckToy(k, 1);
            _duck = k.Build("Quietscheente");

            // Welle: ein langer, vorn eingerollter Wulst
            k = new MeshKit();
            var sec = new[]
            {
                new Vector2(-4.5f, 0), new Vector2(-2.8f, .9f), new Vector2(-1.3f, 2.3f), new Vector2(.1f, 3.3f), new Vector2(1.2f, 3.4f),
                new Vector2(1.9f, 2.9f), new Vector2(1.7f, 2.3f), new Vector2(1.0f, 1.9f), new Vector2(.9f, 1.1f), new Vector2(1.5f, .3f),
                new Vector2(2.3f, 0)
            };
            for (int i = 0; i < sec.Length - 1; i++)
            {
                k.Paint(i >= 3 && i <= 5 ? 0xF2FFFF : i == 2 ? 0x8FE8F5 : 0x35B4DC, 0, i >= 3 && i <= 5 ? .15f : .05f);
                for (int s = 0; s < 14; s++)
                {
                    float z0 = -.5f + s / 14f, z1 = -.5f + (s + 1) / 14f;
                    float b0 = Mathf.Sin(s * 1.7f) * .16f, b1 = Mathf.Sin((s + 1) * 1.7f) * .16f;
                    Vector3 Q(Vector2 v, float z, float b) => new Vector3(v.x + b * v.y, v.y * (1 + b * .5f), z);
                    k.Quad(Q(sec[i], z0, b0), Q(sec[i], z1, b1), Q(sec[i + 1], z1, b1), Q(sec[i + 1], z0, b0));
                }
            }
            _wave = k.Build("Welle");

            k = new MeshKit();
            var r2 = new Rng(4);
            for (int i = 0; i < 9; i++)
                k.Paint(0xFFFFFF, 0, .12f).Home().Move(r2.Range(-.8f, .8f), r2.Range(0f, .35f), r2.Range(-.5f, .5f))
                    .Sphere(r2.Range(.25f, .55f), 9, 6);
            _foam = k.Build("Schaum");
        }

        public override void Begin()
        {
            base.Begin();
            Prepare();
            float X = G.World.HalfX + 1.2f, Z = G.World.HalfZ + 1.2f;
            _surface = Gfx.Plane(X + 1, Z + 1, 70, 44);
            var k = new MeshKit();

            // Wannenrand: runder Wulst als Rahmen, dahinter Fliesenwand mit Armatur
            k.Paint(0xFFFFFF);
            k.At(0, -1f, Z + 1).Box(2 * X + 4, 4.4f, 1.6f, .7f, 4);
            k.At(0, -1.6f, -Z - 1).Box(2 * X + 4, 3.4f, 1.6f, .7f, 4);
            foreach (int s in new[] { -1, 1 }) k.At(s * (X + 1), -1.2f, 0).Box(1.6f, 4f, 2 * Z + 3.4f, .7f, 4);
            k.Paint(0xBFEAF5).At(0, -3, 0).Box(2 * X + 60, .4f, 2 * Z + 60, .1f);
            float wz = Z + 9;

            for (int x = -16; x <= 16; x++)
                for (int y = 0; y < 7; y++)
                    k.Paint((x + y) % 5 == 0 ? 0x8FDDEE : (x * 3 + y) % 7 == 0 ? 0xFFD3E4 : 0xE4F8FD).At(x * 3.05f, -1.4f + y * 3.05f, wz)
                        .Box(2.95f, 2.95f, .5f, .12f, 1);
            k.Paint(0xCFE9F2).At(0, 6, wz + .3f).Box(110, 26, .3f, 0);

            k.Paint(0xC9D4E4).At(0, 0, wz - 1).Rot(-90, 0, 0).Capsule(.8f, 4, 14);
            k.At(0, 5.4f, wz - .6f).Rot(-90, 0, 0).Cyl(.9f, .9f, 4f, 18, .2f);
            k.At(0, 5.4f, wz - 4.5f).Rot(180, 0, 0).Cyl(.9f, .75f, 2.2f, 18, .1f);
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0xC9D4E4).At(s * 3.6f, 5.4f, wz - .6f).Rot(-90, 0, 0).Cyl(.5f, .5f, 1.4f, 14, .1f);
                k.Paint(s < 0 ? 0xFF5A5A : 0x4A9CFF).At(s * 3.6f, 5.4f, wz - 2).Rot(-90, 0, 0).Cyl(1f, 1f, .5f, 6, .15f);
            }

            // Shampooflaschen und Schwamm auf dem Rand
            int n = 0;
            foreach (var (x, c, c2) in new[]
            {
                (-.72f, 0xFF7FB8, 0xFFFFFF), (-.6f, 0x7ED957, 0x2E8F5A), (.62f, 0xFFB52E, 0xE8604A), (.76f, 0x8B6DFF, 0xFFE14A)
            })
            {
                float hh = 4 + n++ % 2;
                k.Paint(c).At(x * X, 1.2f, Z + 1.2f).Cyl(1, .9f, hh, 18, .25f);
                k.Paint(c2).At(x * X, 1.2f + hh, Z + 1.2f).Cyl(.45f, .45f, .9f, 14, .1f);
                k.Paint(0xFFFFFF).At(x * X, 1.2f + hh * .35f, Z + .32f).Box(1.1f, 1.4f, .2f, .08f);
            }
            k.Paint(0xFFE14A).At(X + 1, 1.3f, Z * .4f, 20).Box(1.5f, .8f, 2.4f, .2f);
            k.Paint(0x4FC3D9).At(X + 1, 1.8f, Z * .4f, 20).Box(1.52f, .3f, 2.42f, .1f);
            _tub = k.Build("Badewanne");
            for (int i = 0; i < 32; i++)
            {
                _dip[i] = 0;
                _sunkAt[i] = -9;
            }
        }

        protected override float GroundY(Vector3 p) => G.IslandAt(new V2(p.x, p.z)) >= 0 ? VollBesetzt.Top : -999;

        protected override void Tweak(int s, ref ActorPose a)
        {
            int k = G.IslandAt(new V2(a.Pos.x, a.Pos.z));
            if (k >= 0 && k < 32) a.Pos.y += _dip[k];
            else if (a.Pos.y < .2f)
            {
                a.Pos.y -= .16f;
                a.NoFeet = false;
            }
        }

        public override void Frame()
        {
            UpdatePoses();
            float X = G.World.HalfX, Z = G.World.HalfZ, w = T - _waveAt;
            Gfx.Static(_tub);
            float rise = w < 2 ? Mathf.Sin(Mathf.Clamp01(w / 2) * Mathf.PI) * .35f : 0;
            Gfx.Static(_surface, _water, Matrix4x4.Translate(new Vector3(0, .1f + rise, 0)), false);

            for (int i = 0; i < 32; i++) _on[i] = 0;
            foreach (int s in Game.Setup.Slots)
                if (Visible(s))
                {
                    int k = G.IslandAt(new V2(Shown[s].x, Shown[s].z));
                    if (k >= 0 && k < 32) _on[k]++;
                }
            float left = (G.StateEnd - Tick) * Proto.Dt;
            for (int i = 0; i < G.Islands.Count && i < 32; i++)
            {
                var isl = G.Islands[i];
                int over = _on[i] - isl.Cap;
                float appear = Ease.OutBack((T - _roundAt - i * .05f) / .45f);
                float want = over > 0 ? -.12f - .05f * over : -.02f * _on[i];
                if (isl.Sunk) want = -3;
                _dip[i] = Mathf.Lerp(_dip[i], want, 1 - Mathf.Exp(-(isl.Sunk ? 3 : 7) * Dt));
                if (_dip[i] < -2.6f) continue;
                float b = Mathf.Sin(T * 1.6f + i * 1.3f) * .02f;
                var tilt = Quaternion.Euler(Mathf.Sin(T * 1.2f + i) * 1.6f + (over > 0 ? Mathf.Sin(T * 23) * 2.5f : 0), i * 47,
                    Mathf.Cos(T * 1.1f + i) * 1.6f + (isl.Sunk ? 24 : 0));
                Gfx.Draw(Floats[isl.Kind % 5], isl.C.Ground(_dip[i] + b), tilt, new Vector3(isl.R * appear, 1, isl.R * appear), Color.white.A(0), 0,
                    over > 0 ? .15f + .15f * Mathf.Sin(T * 14) : 0);

                var rc = over > 0 ? Pal.Red : over == 0 ? Pal.Lime : Color.white;
                Gfx.Decal(isl.C.Ground(.24f + rise), isl.R * 2.6f * appear, isl.R * 2.6f * appear, rc.A(isl.Sunk ? 0 : .5f), Gfx.Shape.Ring, 0, true,
                    .1f, 1.1f);
            }

            // Die Welle kündigt sich links an und rollt dann durch
            float wx = float.NaN;
            if (G.State == VollBesetzt.Stage.Count && left < 1.1f && left > -.5f) wx = -X - 9 + (1.1f - left) * 3.4f;
            else if (w < 1.25f) wx = Mathf.Lerp(-X - 5.3f, X + 9, w / 1.25f);
            if (!float.IsNaN(wx))
            {
                Gfx.Draw(_wave, new Vector3(wx, -.2f, 0), Quaternion.identity, new Vector3(1, 1, Z * 2 + 3), Color.white.A(0));
                if (w < 1.25f)
                    for (int i = 0; i < 2; i++)
                        Fx.Drops(new Vector3(wx + 1.5f, 2.8f, Random.Range(-Z, Z)), Color.white, 3, 5, .22f, .1f);
            }

            float dx = Mathf.Sin(T * .1f) * X * .5f;
            Gfx.Draw(_duck, new Vector3(dx, .15f + Mathf.Sin(T * 1.3f) * .08f + rise, Z + .1f),
                Quaternion.Euler(0, 90 + (Mathf.Cos(T * .1f) < 0 ? 180 : 0) + Mathf.Sin(T) * 5, Mathf.Sin(T * 1.3f) * 4), Vector3.one * 1.6f,
                Color.white.A(0));
            for (int i = 0; i < 26; i++)
            {
                float a = i * .2417f + .1f;
                var c = new Vector3(Mathf.Cos(a * 6.283f) * (X + .7f), .15f + rise, Mathf.Sin(a * 6.283f) * (Z + .6f));
                c.x = Mathf.Clamp(c.x * 1.25f, -X - .5f, X + .5f);
                c.z = Mathf.Clamp(c.z * 1.25f, -Z - .4f, Z + .4f);
                Gfx.Draw(_foam, c + Vector3.up * Mathf.Sin(T + i) * .04f, i * 50, .9f + i % 3 * .3f, Color.white.A(0));
            }

            DrawActors();
            FrameArena(X + 1.3f, Z + 1.2f, 54, 36, Me >= 0 && Visible(Me) ? Shown[Me] * .03f : Vector3.zero);
            if (G.State == VollBesetzt.Stage.Count)
            {
                int s = Mathf.CeilToInt(left);
                if (s != _beep && s <= 3 && s > 0)
                {
                    _beep = s;
                    Sound.Play("tick", .9f, 1.2f);
                }
            }
        }

        protected override void OnCue(in Cue c)
        {
            switch (c.Type)
            {
                case VollBesetzt.CueRound:
                    if ((VollBesetzt.Stage)(int)c.Value == VollBesetzt.Stage.Count)
                    {
                        _roundAt = T;
                        for (int i = 0; i < 32; i++) _dip[i] = 0;
                        Sound.Play("pop", .8f);
                        Banner("Welle " + G.RoundNo + "!", Pal.Cyan, 84);
                    }
                    break;
                case VollBesetzt.CueWave:
                    _waveAt = T;
                    Sound.Play("wave", 1);
                    W.Shake(.35f);
                    break;
                case VollBesetzt.CueSink:
                    Sound.At("sink", c.Pos.U(), .9f, 1, 80);
                    Fx.Bubbles(c.Pos.U() + Vector3.up * .3f, Color.white, 18, 1.3f, .3f);
                    Fx.Ring(c.Pos.U(), Color.white, 7, .8f);
                    break;
                case VollBesetzt.CueLost:
                    Sound.At("splash", c.Pos.U(), IsMe(c.Slot) ? 1 : .5f, 1, 80);
                    Fx.Drops(c.Pos.U(), Conv.Hex(0xBFF2FF), 16, 7, .2f, 0);
                    if (IsMe(c.Slot))
                    {
                        Sound.Play("hurt", .7f);
                        if (G.Lives[Me] > 0)
                            Banner("Weggespült! Noch " + (G.Lives[Me] == 1 ? "ein Leben" : G.Lives[Me] + " Leben"), Pal.Orange, 70);
                    }
                    break;
                case VollBesetzt.CueSafe:
                    if (IsMe(c.Slot))
                    {
                        Sound.Play("yay", .5f);
                        Fx.Text(c.Pos.U() + Vector3.up * 1.6f, "Trocken!", Pal.Lime, 40);
                    }
                    break;
                default: base.OnCue(c); break;
            }
        }

        public override void Hud(Painter p)
        {
            float left = (G.StateEnd - Tick) * Proto.Dt;
            DrawTags(p, 1, null, 80);
            if (G.State == VollBesetzt.Stage.Count)
                for (int i = 0; i < G.Islands.Count && i < 32; i++)
                {
                    var isl = G.Islands[i];
                    if (isl.Sunk) continue;
                    var s = W.ToScreen(isl.C.Ground(.4f) + new Vector3(0, 2.5f, isl.R * .3f));
                    int n = _on[i];
                    var c = n > isl.Cap ? Pal.Red : n == isl.Cap ? Pal.Lime : Pal.Yellow;
                    float k = Ease.OutBack((T - _roundAt - i * .05f) / .4f) * (n > isl.Cap ? 1 + Mathf.Sin(T * 14) * .06f : 1);
                    p.Push();
                    p.ScaleAt(s.x, s.y, k);
                    p.Tri(s.x - 12, s.y + 24, s.x + 12, s.y + 24, s.x, s.y + 44, Pal.Night.A(.85f));
                    p.Rect(s.x - 46, s.y - 28, 92, 56, Pal.Night.A(.85f), 20);
                    p.Frame(s.x - 46, s.y - 28, 92, 56, c, 4, 20);
                    p.Text(n + "/" + isl.Cap, s.x, s.y, 38, c, Align.Center, Typeface.Title);
                    p.Pop();
                }
            if (G.State == VollBesetzt.Stage.Count) Timer(p, left, "bis zur Welle");
            else Pill(p, $"Noch {WG.AliveCount} von {Game.Setup.Count}");
            Ranking(p, s => new RankRow
            {
                Key = G.Lives[s] * 100 + G.Survived[s], Text = Game.Setup.Count > 12 ? G.Survived[s] + " W." : (G.Lives[s] + " Leben"),
                Out = !WG.Alive[s]
            });
            if (Me >= 0 && G.MaxLives > 1) Hearts(p, p.W / 2, 1020, G.Lives[Me], G.MaxLives);
            if (Watching(s => WG.Alive[s]) && Live)
                Hint(p, Me < 0 ? "Du bist nächste Runde dabei." : "Ausgespült. Der Stöpsel war's.", 1, Pal.Soft);
            else if (G.RoundNo == 1 && left > 2)
                p.Text("Das Schild zeigt, wie viele die Insel trägt.", p.W / 2, 160, 28, Color.white, Align.Center, null, 5, Pal.Night);
        }
    }
}
