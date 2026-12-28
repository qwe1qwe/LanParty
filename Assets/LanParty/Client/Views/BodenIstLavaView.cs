using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Seitenansicht: ein endlos hohes Kinderzimmerregal über steigender Lava.</summary>
    public sealed class BodenIstLavaView : WalkView
    {
        private BodenIstLava G => (BodenIstLava)Game;

        private static Mesh _wall, _shelf, _crumble, _cushion, _ice, _candy, _front, _bracket;
        private static readonly Mesh[] Toys = new Mesh[8];
        private static Material _lava;
        private Mesh _surface;
        private float _camY = 4, _lavaY = -7;
        private readonly float[] _squash = new float[2048], _face = new float[32];
        private float _bubble;

        private static readonly Mood Room = new Mood
        {
            SkyTop = 0x3A2A78, SkyMid = 0x5A3A9A, SkyLow = 0xFF6A2A, Sun = 0xFFF0D8, AmbTop = 0xC4B4F0, AmbLow = 0xE0805A,
            Fog = 0x5A3A9A,
            FogDensity = 0, SunPower = .8f, AmbPower = .52f, Bloom = .5f, Rim = 0xFFB080, RimPower = .3f,
            SunDir = new Vector3(-.4f, -.8f, .8f)
        };

        public override Mood Mood => Room;
        public override string Music => "action";

        private static void Prepare()
        {
            if (_wall != null) return;
            var k = new MeshKit();
            const float H = 16;
            k.Tinted(1).At(0, H / 2, 5.6f).Box(90, H, .4f, 0);
            for (int i = -22; i <= 22; i++)
                k.Tinted(i % 2 == 0 ? .93f : 1.06f).At(i * 2, H / 2, 5.36f).Box(1.9f, H, .06f, 0);
            var r = new Rng(6);
            for (int i = 0; i < 34; i++)
            {
                k.Paint(new[] { 0xFFE27A, 0xFFFFFF, 0xFF9CC8, 0x9CE8FF }[i % 4], 0, .12f).At(r.Range(-26f, 26f), r.Range(.5f, H - .5f), 5.28f)
                    .Rot(0, 180, r.Range(0f, 70f));
                if (i % 3 == 0) k.Extrude(MeshKit.Star(.42f, .2f, 5), .06f, .01f);
                else if (i % 3 == 1) k.Rot(90, 0, 0).Cyl(.3f, .3f, .06f, 14, .01f);
                else k.Extrude(MeshKit.RoundRect(.6f, .6f, .14f), .06f, .01f);
            }
            _wall = k.Build("Tapete");

            // Bretter: Länge 2 (Half 1), Oberkante y = 0
            k = new MeshKit();
            k.Paint(0xC98A52).Move(0, -.17f, 0).Box(2, .34f, 1.9f, .07f, 2);
            k.Paint(0xE0A86E).Home().Move(0, -.02f, 0).Box(1.96f, .06f, 1.82f, .02f);
            _shelf = k.Build("Regalbrett");
            k = new MeshKit();
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0x6A4A8A).Home().Move(s * .55f, -.5f, 1.3f).Box(.14f, .6f, .9f, .05f);
            }
            _bracket = k.Build("Winkel");
            k = new MeshKit();
            for (int i = 0; i < 4; i++)
                k.Paint(i % 2 == 0 ? 0xB89A7A : 0xA88866).Home().Move(-.75f + i * .5f, -.15f, 0).Rot(0, 0, (i % 2) * 5 - 2.5f)
                    .Box(.47f, .3f, 1.8f, .05f, 2);
            for (int i = 0; i < 3; i++)
                k.Paint(0x4A3222).Home().Move(-.5f + i * .5f, .012f, 0).Rot(0, 18 - i * 14, 0).Box(.07f, .02f, 1.8f, 0);
            _crumble = k.Build("Morsches Brett");
            k = new MeshKit();
            k.Paint(0xFF6FAE).Move(0, -.34f, 0).Box(2, .72f, 1.9f, .33f, 4);
            foreach (int a in new[] { -1, 1 })
                foreach (int b in new[] { -1, 1 })
                    k.Paint(0xFFE27A).Home().Move(a * .93f, -.34f, b * .85f).Sphere(.13f, 8, 6);
            k.Paint(0xFFFFFF).Home().Move(0, .012f, 0)
                .Extrude(new[] { new Vector2(0, 0) + new Vector2(-.01f, 0), new Vector2(.01f, 0), new Vector2(0, .01f) }, .01f, 0);
            k.Home().Paint(0xFFC2DE).Move(0, 0, 0).Cyl(.36f, .36f, .05f, 18, .02f);
            _cushion = k.Build("Kissen");
            k = new MeshKit();
            k.Paint(0x9FE4FF, 0, .12f).Move(0, -.2f, 0).Box(2, .4f, 1.9f, .1f, 2);
            k.Paint(0xFFFFFF, 0, .25f).Home().Move(0, .005f, 0).Box(1.9f, .05f, 1.75f, .02f);
            for (int i = 0; i < 5; i++)
                k.Paint(0xC8F2FF, 0, .15f).Home().Move(-.8f + i * .4f, -.36f, -.8f).Rot(180, 0, 0).Cone(.08f, .3f + i % 2 * .2f, 7);
            _ice = k.Build("Eisbrett");

            k = new MeshKit();
            k.Paint(0xFF3B6E).Sphere(.26f, 12, 8);
            k.Paint(0xFFFFFF).Home().Rot(90, 0, 0).Torus(.2f, .06f, 14, 6);
            foreach (int s in new[] { -1, 1 })
                k.Paint(0xFF7FA8).Home().Move(s * .36f, 0, 0).Rot(0, 0, s * 90).Cone(.17f, .26f, 8);
            _candy = k.Build("Bonbon");
            k = new MeshKit();
            for (int i = 0; i < 12; i++)
                k.Paint(Conv.Mix(Conv.Hex(0xF0500E), Conv.Hex(0x7A1008), i / 11f), 0, .62f - i * .04f).Home()
                    .Quad(new Vector3(-45, -i * 2.2f - 2.2f, 0), new Vector3(-45, -i * 2.2f, 0), new Vector3(45, -i * 2.2f, 0),
                        new Vector3(45, -i * 2.2f - 2.2f, 0));
            _front = k.Build("Lavafront");
            _lava = Gfx.Liquid(0xC8260A, 0xFF7A18, 0xFFE05A, .9f, .3f, .55f, .3f, 1.1f);

            for (int i = 0; i < 8; i++)
            {
                k = new MeshKit();
                switch (i)
                {
                    case 0:
                        Props.Book(k, .5f, 1.5f, 1f, 0x35A8E8);
                        k.Move(.55f, 0, 0);
                        Props.Book(k, .4f, 1.3f, 1f, 0xFFB02E);
                        k.Move(.5f, 0, 0).Rot(0, 0, 14);
                        Props.Book(k, .4f, 1.4f, 1f, 0xE0527A);
                        break;
                    case 1:
                        Props.Blocks(k, .8f, 0x57C24A);
                        k.Move(.1f, .8f, 0).Rot(0, 25, 0);
                        Props.Blocks(k, .7f, 0xFF5A5A);
                        break;
                    case 2: Props.Ball(k.Move(0, .55f, 0), .55f, 0xFF7A3C, 0xFFFFFF); break;
                    case 3: Props.DuckToy(k.Rot(0, 90, 0), 1.2f); break;
                    case 4: Props.Plant(k, 1.1f); break;
                    case 5: Props.Lamp(k, 1.4f, 0xFFC93B, .8f); break;
                    case 6:
                        k.Paint(0xB87A4A).Move(0, .5f, 0).Sphere(.5f, 14, 10);
                        k.Move(0, .72f, 0).Sphere(.38f, 14, 10);
                        foreach (int s in new[] { -1, 1 }) k.Push().Move(s * .3f, .3f, 0).Sphere(.14f, 8, 6).Pop();
                        k.Paint(0xF0D0A0).Push().Move(0, -.05f, -.3f).Sphere(.17f, 9, 7).Pop();
                        k.Paint(0x2B1A12).Push().Move(0, 0, -.46f).Sphere(.05f, 6, 5).Pop();
                        foreach (int s in new[] { -1, 1 })
                            k.Push().Move(s * .14f, .1f, -.34f).Sphere(.045f, 6, 5).Pop();
                        break;
                    default: Props.Mug(k, 0x8B6DFF, 1.2f); break;
                }
                Toys[i] = k.Build("Spielzeug " + i);
            }
        }

        public override void Begin()
        {
            base.Begin();
            Prepare();
            _surface = Gfx.Plane(46, 5, 80, 8);
        }

        public override void End() => Object.Destroy(_surface);

        public override void Read(ref InputFrame f)
        {
            float x = In.Move.X;
            f.SetMove(new V2(Mathf.Abs(x) < .2f ? 0 : x, 0));
            if (Mathf.Abs(x) > .2f) f.SetAim(x > 0 ? Mathf.PI / 2 : -Mathf.PI / 2);
            f.Set(InputFrame.A, In.A || In.Move.Y > .55f);
            f.Set(InputFrame.B, In.B);
        }

        protected override float GroundY(Vector3 p)
        {
            int i = G.PlatformAt(p.Core(), p.y + .2f);
            return i < 0 ? -999 : G.Platforms[i].Y;
        }

        protected override void Tweak(int s, ref ActorPose a)
        {
            float want = Mathf.Sin(Poses[s].Yaw) >= 0 ? 122 : 238;
            _face[s] = _face[s] == 0 ? want : Mathf.Lerp(_face[s], want, 1 - Mathf.Exp(-16 * Dt));
            a.Yaw = _face[s];
            if (a.Pos.y < _lavaY + 2.2f) a.Fall = Mathf.Clamp01(1 - (a.Pos.y - _lavaY) / 2.2f);
        }

        public override void Frame()
        {
            UpdatePoses();
            var lt = G.LavaTrack.Sample(RTick);
            _lavaY = lt.Valid ? lt.Pos.Y : G.Lava;
            int tgt = CameraTarget(s => WG.Alive[s]);
            float asp = Screen.width / (float)Mathf.Max(1, Screen.height), pw = asp * 1080;
            float half = Mathf.Max(8.4f, (G.HX + 1.2f) * 1080 / (pw - 460));
            const float D = 40;
            W.Fov = 2 * Mathf.Atan(half / D) * Mathf.Rad2Deg;
            float py = tgt >= 0 ? Shown[tgt].y : 0;
            float want = Mathf.Max(py + half * .2f, _lavaY + half * .62f);
            want = Mathf.Min(want, py + half * .62f);
            _camY = Mathf.Lerp(_camY, want, 1 - Mathf.Exp(-5 * Dt));
            float cx = -half * (340 - 120) / 1080f;
            W.Set(new Vector3(cx, _camY + 2.4f, -D), Quaternion.LookRotation(new Vector3(0, -2.4f, D)), Dt);

            const float H = 16;
            int m0 = Mathf.FloorToInt((_camY - half * 1.6f) / H);
            for (int m = m0; m <= m0 + 3; m++)
                Gfx.Draw(_wall, new Vector3(0, m * H, 0), Quaternion.identity, Vector3.one, Conv.Hue(.72f + m * .055f, .42f, .78f), 0, 0, false);

            float lo = _camY - half * 1.35f, hi = _camY + half * 1.35f;
            int r0 = Mathf.Clamp(Mathf.FloorToInt(lo / BodenIstLava.RowGap) - 1, 0, BodenIstLava.Rows - 1),
                r1 = Mathf.Clamp(Mathf.CeilToInt(hi / BodenIstLava.RowGap) + 1, 0, BodenIstLava.Rows - 1);
            for (int i = G.RowStart[r0]; i < G.RowStart[r1 + 1]; i++)
            {
                var q = G.Platforms[i];
                float sq = _squash[i % 2048] = Mathf.Max(0, _squash[i % 2048] - Dt * 4);
                var p = new Vector3(q.X, q.Y, 0);
                var s = new Vector3(q.Half, 1, 1);
                switch (q.Kind)
                {
                    case BodenIstLava.Kind.Shelf:
                        Gfx.Draw(_shelf, p, Quaternion.identity, s, Color.white.A(0));
                        Gfx.Draw(_bracket, p, Quaternion.identity, new Vector3(q.Half, 1, 1), Color.white.A(0));
                        if (i > 0 && i % 3 == 0 && q.Half > 1.3f)
                            Gfx.Draw(Toys[i / 3 % 8], p + new Vector3((i % 5 - 2) * .2f * q.Half, 0, 1.75f), i * 40 % 60 - 30, 1, Color.white.A(0));
                        break;
                    case BodenIstLava.Kind.Cushion:
                        Gfx.Draw(_cushion, p + Vector3.down * sq * .12f, Quaternion.identity, new Vector3(q.Half * (1 + sq * .1f), 1 - sq * .4f, 1),
                            Color.white.A(0), 0, sq * .3f);
                        break;
                    case BodenIstLava.Kind.Ice: Gfx.Draw(_ice, p, Quaternion.identity, s, Color.white.A(0)); break;
                    case BodenIstLava.Kind.Crumble:
                        {
                            int c = G.CrumbleAt[i];
                            float age = c == 0 ? -1 : (Tick - c) * Proto.Dt, brk = BodenIstLava.CrumbleTicks * Proto.Dt,
                                back = BodenIstLava.CrumbleBack * Proto.Dt;
                            if (age >= 0 && age < brk)
                            {
                                p += new Vector3(Mathf.Sin(T * 70) * .06f, 0, 0);
                                Gfx.Draw(_crumble, p, Quaternion.Euler(0, 0, Mathf.Sin(T * 50) * 2), s, Color.white.A(0), 0, .15f);
                            }
                            else if (age >= brk && age < back)
                            {
                                float f = age - brk;
                                if (f < 1.4f)
                                    for (int k = 0; k < 2; k++)
                                        Gfx.Draw(_crumble, p + new Vector3((k - .5f) * q.Half, -14 * f * f, 0),
                                            Quaternion.Euler(f * 120, 0, (k == 0 ? 1 : -1) * f * 160), new Vector3(q.Half * .5f, 1, 1),
                                            Color.white.A(0));
                            }
                            else
                                Gfx.Draw(_crumble, p, Quaternion.identity, s * Mathf.Clamp01(age < 0 ? 1 : (age - back) * 5), Color.white.A(0));
                            break;
                        }
                }
            }
            foreach (var c in G.Candies)
                if (!c.Taken && c.Pos.Y > lo && c.Pos.Y < hi)
                {
                    Gfx.Draw(_candy, new Vector3(c.Pos.X, c.Pos.Y + Mathf.Sin(T * 3 + c.Pos.X) * .1f, 0), Quaternion.Euler(0, T * 120, 16),
                        Vector3.one * 1.15f, Color.white.A(0), .15f);
                    Gfx.Sprite(new Vector3(c.Pos.X, c.Pos.Y, .4f), 1.7f, Pal.Pink.A(.3f));
                }
            // Seitenleisten des Regals, Messlatte
            foreach (int s in new[] { -1, 1 })
                Gfx.Draw(Gfx.CubeMesh, new Vector3(s * (G.HX + .3f), _camY, .4f), Quaternion.identity, new Vector3(.55f, half * 3, 2.6f),
                    Conv.Hex(0x8A5A9A));
            for (int y = Mathf.CeilToInt(lo / 5) * 5; y < hi; y += 5)
                foreach (int s in new[] { -1, 1 })
                    Gfx.Draw(Gfx.CubeMesh, new Vector3(s * (G.HX + .3f), y, -.95f), Quaternion.identity, new Vector3(.62f, .1f, .1f),
                        y % 10 == 0 ? Pal.Yellow : Color.white, .4f, 0, false);
            if (_lavaY > lo - 6)
            {
                Gfx.Draw(_front, new Vector3(0, _lavaY - .28f, -4.97f), Quaternion.identity, Vector3.one, Color.white.A(0), 0, 0, false);
                Gfx.Static(_surface, _lava, Matrix4x4.TRS(new Vector3(0, _lavaY, 0), Quaternion.identity, Vector3.one), false);
                for (int i = 0; i < 9; i++)
                    Gfx.Sprite(new Vector3((i - 4) * 5f, _lavaY + .6f, -4), 9, Conv.Hex(0xFF6A1A).A(.16f + .05f * Mathf.Sin(T * 2 + i)),
                        Gfx.Shape.Soft, 1.3f);
                _bubble += Dt;
                if (_bubble > .12f)
                {
                    _bubble = 0;
                    var b = new Vector3(Random.Range(-G.HX, G.HX), _lavaY + .1f, Random.Range(-3f, 3f));
                    if (Random.value < .5f) Fx.Sparks(b, Conv.Hex(0xFFB03A), 2, 3.5f, .3f, 1.2f, 3);
                    else Fx.Bubbles(b, Conv.Hex(0xFFC04A), 1, .2f, .35f);
                }
                float near = Mathf.Clamp01(1 - (py - _lavaY) / 14);
                Sound.Loop("lava_loop", .1f + near * .45f);
            }
            DrawActors();
            foreach (int s in Game.Setup.Slots)
                if (Visible(s))
                {
                    var q = Poses[s];
                    if (q.Vel.Y > 15.5f)
                    {
                        int i = G.PlatformAt(new V3(q.Pos.X, q.Pos.Y, 0), q.Pos.Y + .3f);
                        if (i >= 0 && G.Platforms[i].Kind == BodenIstLava.Kind.Cushion && Mathf.Abs(q.Pos.Y - G.Platforms[i].Y) < 1.2f
                                && _squash[i % 2048] < .2f)
                        {
                            _squash[i % 2048] = 1;
                            Sound.At("boing", Shown[s], IsMe(s) ? .8f : .3f, 1, 60);
                        }
                    }
                }
        }

        protected override void OnCue(in Cue c)
        {
            switch (c.Type)
            {
                case BodenIstLava.CueCrumble:
                    Sound.At("crack", c.Pos.U(), .5f, 1, 60);
                    Fx.Crumbs(c.Pos.U(), Conv.Hex(0xA88866), 8, 2.5f, .16f, .8f);
                    break;
                case BodenIstLava.CueCandy:
                    Sound.At("candy", c.Pos.U(), IsMe(c.Slot) ? .9f : .3f, 1, 60);
                    Fx.Stars(c.Pos.U(), Pal.Pink, 5, 3);
                    if (IsMe(c.Slot)) Fx.Text(c.Pos.U(), "Mjam!", Pal.Pink, 36);
                    break;
                case BodenIstLava.CueLife:
                    {
                        Sound.At("out", c.Pos.U(), .7f, 1, 60);
                        var p = c.Pos.U();
                        Fx.Puff(p, Conv.Hex(0xFF8A2E), 12, 4, .5f);
                        if (IsMe(c.Slot))
                        {
                            Banner("Heiße Füße! Noch ein Leben", Pal.Orange, 72);
                            W.Shake(.5f);
                        }
                        break;
                    }
                default:
                    base.OnCue(c);
                    if (c.Type == WalkGame.CueOut)
                    {
                        var p = new Vector3(c.Pos.X, _lavaY + .3f, 0);
                        Sound.At("splash", p, .7f, .7f, 60);
                        Fx.Sparks(p, Conv.Hex(0xFFB03A), 26, 9, .45f, 1);
                        Fx.Puff(p, Conv.Hex(0xFF7A1E), 10, 4, .6f);
                    }
                    break;
            }
        }

        public override void Hud(Painter p)
        {
            DrawTags(p, 1, null, 90);
            Pill(p, $"Noch {WG.AliveCount} von {Game.Setup.Count}");
            float H(int s) => WG.Alive[s] ? Mathf.Max(0, WG.PosOf(s).Y) : -1000 + G.OutTick[s] * .01f;
            Ranking(p, s => new RankRow { Key = H(s), Text = WG.Alive[s] ? Mathf.FloorToInt(H(s) / 2) + " m" : "Lava", Out = !WG.Alive[s] }, 9);

            // Höhenleiste rechts: Lava unten, Spitze oben
            float top = _lavaY + 12;
            foreach (int s in Game.Setup.Slots)
                if (Visible(s)) top = Mathf.Max(top, Shown[s].y + 2);
            float x = p.W - 74, y0 = 990, h = 760;
            float Y(float v) => y0 - (v - _lavaY) / (top - _lavaY) * h;
            p.Rect(x - 9, y0 - h, 18, h, Pal.Night.A(.7f), 9);
            p.RectV(x - 9, y0 - 46, 18, 46, Pal.Orange, Pal.Red, 9);
            Icons.Flame(p, x, y0 + 8, 24);
            foreach (int s in Game.Setup.Slots)
                if (Visible(s) && !IsMe(s)) Ui.Face(Look(s), x + (s % 2 == 0 ? -16 : 16), Y(Shown[s].y), 14);
            if (Me >= 0 && Visible(Me))
            {
                float y = Y(Shown[Me].y);
                Ui.Face(Look(Me), x, y, 24);
                p.Ring(x, y, 27, 4, Pal.Yellow);
                p.Text(Mathf.Max(0, Mathf.FloorToInt(Shown[Me].y / 2)) + " m", x - 40, y, 28, Pal.Yellow, Align.Right, Typeface.Title, 5);
                float gap = Shown[Me].y - _lavaY;
                if (gap < 5 && Live)
                {
                    float a = (1 - gap / 5) * .6f;
                    p.RectV(0, 760, p.W, 320, Pal.Red.A(0), Conv.Hex(0xFF4A10).A(a));
                }
            }

            if (Me >= 0 && G.MaxLives > 1) Hearts(p, p.W / 2, 1026, G.Lives[Me], G.MaxLives);
            int tgt = CameraTarget(s => WG.Alive[s]);
            if (Watching(s => WG.Alive[s]) && Live)
                SpectateBar(p, tgt, Me < 0 ? "Du bist nächste Runde dabei." : "Du warst zu nah an der Lava.");
            else if (Seconds > 0 && Seconds < 5) Hint(p, "Nach oben! Leertaste gedrückt halten springt höher.");
        }
    }
}
