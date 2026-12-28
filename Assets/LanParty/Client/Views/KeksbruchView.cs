using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Keksetagen über einer Schüssel Milch, Verfolgerkamera.</summary>
    public sealed class KeksbruchView : WalkView
    {
        private Keksbruch G => (Keksbruch)Game;

        private static readonly Mesh[] Cookie = new Mesh[4];
        private static Mesh _shard, _scenery;
        private static Material _milk;
        private static Mesh _pool;
        private static readonly Mesh[] Floaties = new Mesh[3];
        private float[] _wobble;
        private float[] _spin;
        private int _floor;
        // Jede Etage hat ihre eigene Sorte, damit man sofort sieht, wo man steht.
        private static readonly int[] Dough = { 0xE0A458, 0xFF9CC2, 0x8A5232, 0xA9CF78 }, Chips = { 0x54301C, 0xFFF3F8, 0xF7E3C4, 0x4C7A3A };

        private static readonly Mood Kitchen = new Mood
        {
            SkyTop = 0x58BFF2, SkyMid = 0xFFF0D8, SkyLow = 0xFFD7B0, Sun = 0xFFF1D8, AmbTop = 0xBFD2F5, AmbLow = 0xC79C86,
            Fog = 0xFFEBD4,
            FogDensity = .006f, FogStart = 40, SunPower = .86f, AmbPower = .5f, Clouds = .7f, Bloom = .3f
        };

        public override Mood Mood => Kitchen;
        public override string Music => "action";
        public override bool LockCursor => true;
        protected override bool OrbitCam => true;

        private static void Prepare()
        {
            if (_pool != null) return;
            for (int f = 0; f < 4; f++)
            {
                var k = new MeshKit();
                var edge = Conv.Mix(Conv.Hex(Dough[f]), Conv.Hex(0x5A2E14), .28f);
                float r = Keksbruch.Size * .985f, h = Keksbruch.Thick;

                k.Paint(edge).Push().Move(0, -h, 0).Rot(0, 30, 0).Cyl(r * .9f, r, h * .82f, 6, .07f).Pop();
                k.Paint(Dough[f]).Push().Move(0, -h * .42f, 0).Rot(0, 30, 0).Cyl(r, r * .94f, h * .42f, 6, .09f).Pop();

                var rnd = new Rng(11 + f);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 2.4f, d = r * (.14f + .085f * i);
                    float x = Mathf.Cos(a) * d * .92f, z = Mathf.Sin(a) * d * .92f;
                    k.Paint(Chips[f]).Push().Move(x, -.01f, z).Rot(rnd.Range(-20f, 20f), rnd.Range(0f, 180f), 0);
                    if (f == 1) k.Box(.2f, .06f, .06f, .02f, 1);
                    else k.Ellipsoid(.1f, .055f, .09f, 7, 5);
                    k.Pop();
                }
                Cookie[f] = k.Build("Keks " + f);
            }
            _shard = new MeshKit().Paint(0xFFFFFF, 1).Rot(0, 15, 0).Move(0, -.3f, .42f).Cyl(.56f, .5f, .42f, 3, .05f).Build("Krümel");
            _milk = Gfx.Liquid(0xE6E0F2, 0xFFFDF8, 0xFFFFFF, .5f, .22f, .5f, .22f, .06f);
            _pool = Gfx.Plane(110, 110, 60, 60);

            Floaties[0] = new MeshKit().Paint(0xFFF7F2).Cyl(.8f, .8f, 1.1f, 18, .25f).Build("Marshmallow");
            var o = new MeshKit().Paint(0xF2B04A).Torus(1f, .38f, 22, 10);
            Floaties[1] = o.Build("Frühstücksring");
            var b = new MeshKit().Paint(0xE8304A).Lathe(new[]
                {
                    new Vector2(0, -.9f), new Vector2(.45f, -.5f), new Vector2(.72f, .1f), new Vector2(.55f, .45f), new Vector2(0, .55f)
                },
                16);
            b.Paint(0x3FA84A);
            for (int i = 0; i < 6; i++)
                b.Push().Rot(0, i * 60, 0).Move(0, .52f, .3f).Rot(15, 0, 0).Ellipsoid(.12f, .05f, .32f, 8, 5).Pop();
            Floaties[2] = b.Build("Erdbeere");

            // Schüsselrand, Löffel, Milchtüte, Müslischachtel
            var s = new MeshKit();
            s.Paint(0x4F8CFF).At(0, Keksbruch.MilkY + 5, 0).Torus(66, 3f, 72, 10);
            s.Paint(0xFFFFFF).At(0, Keksbruch.MilkY + 1.5f, 0).Torus(66, 3.4f, 72, 8);
            for (int i = 0; i < 36; i++)
                s.Paint(0xFFD23B).Home().Rot(0, i * 10, 0).Move(0, Keksbruch.MilkY + 5.4f, -63.2f).Sphere(1.05f, 10, 7);

            s.Paint(0xD5DBEA).At(-34, Keksbruch.MilkY - .5f, 30, 40).Rot(-34, 0, 0).Push().Move(0, 0, 20).Capsule(1.5f, 1, 10).Pop().Rot(90, 0, 0)
                .Capsule(1.2f, 62, 12);
            s.Paint(0xD5DBEA).At(-34, Keksbruch.MilkY + .4f, 30, 40).Rot(-20, 0, 0).Ellipsoid(7, 2.2f, 10, 20, 12);

            s.At(52, Keksbruch.MilkY, 64, -24);
            s.Paint(0xFFFFFF).Push().Move(0, 21, 0).Box(22, 42, 22, .8f).Pop();
            s.Paint(0x3D8BFF).Push().Move(0, 12, 0).Box(22.4f, 16, 22.4f, .8f).Pop();
            s.Paint(0xE8EEF8).Push().Move(0, 46, 0).Rot(0, 0, 0).Box(22, 9, 4, .8f).Pop();
            s.Paint(0xFFFFFF).Push().Move(-2, 13, -11.4f).Ellipsoid(5, 4, .4f, 16, 8).Pop();
            s.Paint(0x2B2145).Push().Move(-4, 14.5f, -11.8f).Sphere(.8f, 8, 6).Pop();
            s.Push().Move(0, 14.5f, -11.8f).Sphere(.8f, 8, 6).Pop();

            s.At(-62, Keksbruch.MilkY, 58, 28);
            s.Paint(0xFF8A2E).Push().Move(0, 25, 0).Box(30, 50, 9, .8f).Pop();
            s.Paint(0xFFE14A).Push().Move(0, 32, -4.6f).Rot(90, 0, 0).Cyl(10, 10, .5f, 5, .1f).Pop();
            s.Paint(0xFFFFFF).Push().Move(0, 12, -4.7f).Box(22, 7, .4f, .2f).Pop();
            _scenery = s.Build("Frühstückstisch");
        }

        public override void Begin()
        {
            base.Begin();
            Prepare();
            _wobble = new float[G.Damage.Length];
            _spin = new float[G.CellCount];
            var r = new Rng(77);
            for (int i = 0; i < _spin.Length; i++) _spin[i] = r.Range(0, 6) * 60;
            CamPitch = 26;
            W.Fov = 58;
        }

        public override void Frame()
        {
            UpdatePoses();
            Gfx.Static(_scenery);
            Gfx.Static(_pool, _milk, Matrix4x4.Translate(new Vector3(0, Keksbruch.MilkY - .4f, 0)), false);

            for (int i = 0; i < 16; i++)
            {
                float a = i * .79f + 2, r = 22 + i * 37 % 31;
                float bob = Mathf.Sin(T * 1.1f + i) * .25f;
                Gfx.Draw(Floaties[i % 3], new Vector3(Mathf.Cos(a + T * .012f) * r, Keksbruch.MilkY + bob - .1f, Mathf.Sin(a + T * .012f) * r),
                    Quaternion.Euler(Mathf.Sin(T + i) * 9, i * 50 + T * 8, Mathf.Cos(T * .9f + i) * 9), Vector3.one * (1.3f + i % 4 * .4f),
                    Color.white.A(0));
            }
            int tgt = CameraTarget(s => WG.Alive[s]);
            Vector3 at = tgt >= 0 && Poses[tgt].Valid ? Shown[tgt] : tgt >= 0 ? Shown[tgt] : new Vector3(0, G.FloorY(0), 0);
            _floor = Mathf.Min(G.FloorOf(at.y + .4f), G.Floors - 1);
            bool top = _floor == 0;
            if (!top) CamPitch = Mathf.Min(CamPitch, Mathf.MoveTowards(CamPitch, 30, Dt * 70));
            OrbitCamera(at, 8.8f, 1.5f, 5, top ? 62 : 30, 12);

            int cells = G.CellCount;
            float tick = RTick;
            var cam = W.Cam.transform.position;

            for (int f = 0; f < G.Floors; f++)
            {
                float y = G.FloorY(f);
                var mesh = Cookie[(f + 4 - G.Floors) % 4];
                for (int c = 0; c < cells; c++)
                {
                    int i = f * cells + c;
                    byte d = G.Damage[i];
                    if (_wobble[i] > 0) _wobble[i] = Mathf.Max(0, _wobble[i] - Dt * 3);
                    var p = G.Cells[c].Ground(y);

                    if (d < 2)
                    {
                        float w = _wobble[i];
                        if (w > 0) p.y -= Mathf.Sin(w * 9) * .06f * w;
                        Gfx.Draw(mesh, p, Quaternion.Euler(w > 0 ? Mathf.Sin(w * 30) * 3 * w : 0, _spin[c], 0), Vector3.one, Color.white.A(0));
                        if (d == 1) Cracks(p, _spin[c], Conv.Hex(0x5A3018), f);
                        continue;
                    }
                    float age = (Tick - G.CrackAt[i]) * Proto.Dt;
                    if (age > 1.5f) continue;
                    if (age < Keksbruch.CrackTicks * Proto.Dt)
                    {
                        float sh = .045f;
                        p += new Vector3(Mathf.Sin(T * 71 + c) * sh, -age * .22f, Mathf.Cos(T * 63 + c * 2) * sh);
                        Gfx.Draw(mesh, p, Quaternion.Euler(Mathf.Sin(T * 40 + c) * 3, _spin[c], Mathf.Cos(T * 37 + c) * 3), Vector3.one,
                            Color.white.A(0), 0, .18f + .18f * Mathf.Sin(T * 30));
                        Cracks(p, _spin[c], Conv.Hex(0x5A3018), f);
                        Cracks(p, _spin[c] + 37, Conv.Hex(0x5A3018), f);
                    }
                    else
                    {
                        float q = age - Keksbruch.CrackTicks * Proto.Dt;
                        for (int k = 0; k < 3; k++)
                        {
                            float a = (k * 120 + _spin[c]) * Mathf.Deg2Rad;
                            var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                            Gfx.Draw(_shard, p + dir * q * 1.3f + Vector3.down * (q * 1.5f + 11 * q * q),
                                Quaternion.Euler(q * 190 * (k + 1), k * 120 + _spin[c], q * 120), Vector3.one * Mathf.Clamp01(1.3f - q),
                                Conv.Hex(Dough[(f + 4 - G.Floors) % 4]));
                        }
                    }
                }
            }
            DrawActors();
        }

        private static void Cracks(Vector3 p, float yaw, Color c, int seed)
        {
            for (int i = 0; i < 3; i++)
            {
                var q = Quaternion.Euler(0, yaw + i * 63 + seed * 20, 0);
                Gfx.Draw(Gfx.CubeMesh, p + q * new Vector3(.06f * i, .006f, .08f), q, new Vector3(.045f, .014f, 1.35f - i * .25f), c, 0, 0, false);
            }
        }

        protected override float GroundY(Vector3 p)
        {
            int c = G.CellAt(new V2(p.x, p.z));
            if (c < 0) return -999;
            for (int f = 0; f < G.Floors; f++)
            {
                float y = G.FloorY(f);
                if (y <= p.y + .3f && G.Solid(f, c)) return y;
            }
            return -999;
        }

        protected override void Tweak(int slot, ref ActorPose a)
        {
            if (Shown[slot].y < Keksbruch.MilkY + 5 || a.VelY < -11) a.Fall = 1;
        }

        protected override void OnCue(in Cue c)
        {
            if (c.Type == Keksbruch.CueCrack)
            {
                int i = (int)c.Value;
                if (i < _wobble.Length) _wobble[i] = 1;
                bool near = (c.Pos.U() - W.Cam.transform.position).sqrMagnitude < 420;
                if (!near) return;
                var col = Conv.Hex(Dough[(i / G.CellCount + 4 - G.Floors) % 4]);
                if (c.Other >= 2)
                {
                    Sound.At("crumble", c.Pos.U(), .4f);
                    Fx.Crumbs(c.Pos.U(), col, 6, 2.4f);
                }
                else
                {
                    Sound.At("crack", c.Pos.U(), .35f);
                    Fx.Crumbs(c.Pos.U() + Vector3.up * .1f, col, 3, 1.5f, .08f);
                }
            }
            else
            {
                base.OnCue(c);
                if (c.Type == WalkGame.CueOut)
                {
                    var p = new Vector3(c.Pos.X, Keksbruch.MilkY, c.Pos.Z);
                    Sound.At("splash", p, IsMe(c.Slot) ? 1 : .55f, 1, 60);
                    Fx.Drops(p, Color.white, 26, 9, .3f, Keksbruch.MilkY - 1);
                    Fx.Ring(p, Color.white, 7, .8f);
                }
            }
        }

        public override void Hud(Painter p)
        {
            DrawTags(p);
            Pill(p, $"Noch {WG.AliveCount} von {Game.Setup.Count}");
            int tgt = CameraTarget(s => WG.Alive[s]);

            // Etagenanzeige: kleiner Keksstapel
            float x = p.W - 128, y = 960 - G.Floors * 58;
            for (int f = 0; f < G.Floors; f++)
            {
                bool on = f == _floor;
                float k = Ui.Anim("etage" + f, on ? 1 : 0, 12);
                int kind = (f + 4 - G.Floors) % 4;
                p.Rect(x - 52 - k * 10, y + f * 58 + 6, 104 + k * 20, 38, Conv.Mix(Conv.Hex(Dough[kind]), Color.black, .35f), 19);
                p.Rect(x - 52 - k * 10, y + f * 58, 104 + k * 20, 38, Conv.Hex(Dough[kind]), 19);
                int whole = 0;
                for (int c = 0; c < G.CellCount; c++)
                    if (G.Damage[f * G.CellCount + c] < 2) whole++;
                p.Text(Mathf.RoundToInt(100f * whole / G.CellCount) + " %", x, y + f * 58 + 19, 24, f == 2 ? Color.white : Pal.Ink, Align.Center);
                if (on) p.Tri(x - 88, y + f * 58 + 8, x - 88, y + f * 58 + 30, x - 70, y + f * 58 + 19, Pal.Yellow);
            }
            p.RectV(x - 62, 966, 124, 34, Color.white, Conv.Hex(0xDCD6EC), 17);
            p.Text("Milch", x, 983, 22, Pal.Ink, Align.Center);

            if (Watching(s => WG.Alive[s]) && Live)
                SpectateBar(p, tgt, Me < 0 ? "Du bist nächste Runde dabei." : "In die Milch getunkt!");
            else if (Seconds > 0 && Seconds < 6) Hint(p, "In Bewegung bleiben! Risse halten noch genau einen Tritt.");
        }
    }
}
