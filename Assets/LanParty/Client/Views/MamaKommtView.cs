using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Nächtlicher Flur bis zum Kühlschrank. Geht die Lampe an, wird aus Blau schlagartig Gelb.</summary>
    public sealed class MamaKommtView : WalkView
    {
        private MamaKommt G => (MamaKommt)Game;

        private static Mesh _duck, _mama, _door, _bulb;
        private Mesh _hall;
        private float _lit, _warn, _camZ = -48, _camX;
        private readonly float[] _duckSq = new float[64];
        private bool _sneak;
        private int _tock;

        private static readonly Mood Night = new Mood
        {
            SkyTop = 0x060A24, SkyMid = 0x101A48, SkyLow = 0x060A24, Sun = 0xA8C4FF, AmbTop = 0x7C94E8, AmbLow = 0x3A3A78,
            Fog = 0x0A1034,
            Rim = 0x8FB4FF, SunPower = .34f, AmbPower = .30f, FogDensity = .028f, FogStart = 16, RimPower = .6f, Bloom = .8f,
            Threshold = .85f,
            Vignette = .95f, SunDir = new Vector3(-.5f, -1, .5f), ShadowStrength = .6f
        };

        private static readonly Mood Lamp = new Mood
        {
            SkyTop = 0x4A3A28, SkyMid = 0xFFE2A8, SkyLow = 0x8A6A48, Sun = 0xFFEBC0, AmbTop = 0xFFE4C0, AmbLow = 0xA88262,
            Fog = 0xF2C98C,
            Rim = 0xFFF0D0, SunPower = .84f, AmbPower = .48f, FogDensity = .004f, FogStart = 45, FogMax = .5f, RimPower = .2f,
            Bloom = .5f,
            Threshold = 1f, Vignette = .5f, SunDir = new Vector3(.15f, -1, .35f), ShadowStrength = .8f
        };

        protected override float BannerY => 400;
        public override Mood Mood => Night;
        public override string Music => "sneaky";
        public override float MusicScale => .8f;
        protected override Color Dust => Conv.Hex(0x8FA0D8);

        private static void Prepare()
        {
            if (_duck != null) return;
            var k = new MeshKit();
            Props.DuckToy(k, .62f);
            _duck = k.Build("Quietscheente");
            k = new MeshKit();
            k.Paint(0x8A5A3A).Move(1.1f, 2.2f, 0).Box(2.2f, 4.4f, .16f, .05f);
            k.Paint(0x74472C).Home().Move(1.1f, 3.2f, -.09f).Box(1.5f, 1.6f, .05f, .04f);
            k.Home().Move(1.1f, 1.1f, -.09f).Box(1.5f, 1.5f, .05f, .04f);
            k.Paint(0xFFD050).Home().Move(1.95f, 2.1f, -.16f).Sphere(.12f, 10, 7);
            _door = k.Build("Schlafzimmertür");
            k = new MeshKit();
            k.Paint(0xFFF2C8, 0, 1.2f).Sphere(.34f, 14, 10);
            k.Paint(0x5A4A6A).Home().Move(0, .36f, 0).Cyl(.16f, .1f, .3f, 12, .03f);
            k.Home().Move(0, .6f, 0).Cyl(.03f, .03f, 1.4f, 6, 0);
            _bulb = k.Build("Flurlampe");

            // Mama: Bademantel, Lockenwickler, verschränkte Arme
            k = new MeshKit();
            k.Paint(0xFF8FB8).Lathe(new[]
            {
                new Vector2(0, 0), new Vector2(.86f, 0), new Vector2(.82f, .25f), new Vector2(.6f, 1.3f), new Vector2(.66f, 2.0f),
                new Vector2(.5f, 2.45f), new Vector2(0, 2.55f)
            }, 22);
            k.Paint(0xFFF0F6).Home().Move(0, 1.3f, 0).Torus(.6f, .07f, 24, 8);
            k.Paint(0xF5C9A8).Home().Move(0, 2.95f, 0).Sphere(.52f, 18, 12);
            k.Paint(0x7A4A2E).Home().Move(0, 3.12f, .1f).Scale(1.08f, .9f, 1.02f).Sphere(.52f, 16, 11);
            for (int i = 0; i < 7; i++)
            {
                float a = (i - 3) * .42f;
                k.Paint(i % 2 == 0 ? 0x8FE0FF : 0xFFE27A).Home().Move(Mathf.Sin(a) * .5f, 3.42f + Mathf.Cos(a) * .12f, -.12f).Rot(90, 0, 0)
                    .Capsule(.12f, .3f, 9);
            }
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0xFFFFFF).Home().Move(s * .18f, 3.0f, -.46f).Sphere(.12f, 10, 7);
                k.Paint(0x1B1230).Home().Move(s * .17f, 2.98f, -.56f).Sphere(.055f, 8, 6);
                k.Paint(0x5A3020).Home().Move(s * .19f, 3.15f, -.5f).Rot(0, 0, s * 22).Box(.26f, .06f, .06f, .02f);
                k.Paint(0xFF8FB8).Home().Move(s * .5f, 1.95f, -.32f).Rot(0, s * 38, s * 62).Capsule(.17f, .72f, 10);
                k.Paint(0xF07AA8).Home().Move(s * .3f, .1f, -.5f).Ellipsoid(.24f, .16f, .38f, 12, 8);
            }
            k.Paint(0xF5C9A8).Home().Move(.16f, 1.86f, -.66f).Sphere(.15f, 9, 7);
            k.Home().Move(-.2f, 1.78f, -.68f).Sphere(.15f, 9, 7);
            k.Paint(0xC03A4A).Home().Move(0, 2.72f, -.5f).Box(.24f, .05f, .05f, .02f);
            _mama = k.Build("Mama");
        }

        public override void Begin()
        {
            base.Begin();
            Prepare();
            float X = G.World.HalfX;
            var k = new MeshKit();
            var r = new Rng(Game.Setup.Seed ^ 71);
            int boards = Mathf.CeilToInt(X * 2 / .7f);
            for (int i = 0; i < boards; i++)
            {
                float x = -X + (i + .5f) * X * 2 / boards;
                for (int j = 0; j < 9; j++)
                    k.Paint(Conv.Mix(Conv.Hex(0xC48A5A), Conv.Hex(0xA8704A), r.Float())).At(x, -.1f, -56 + j * 13f + i % 3 * 3)
                        .Box(X * 2 / boards - .03f, .2f, 12.96f, .03f, 1);
            }

            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0x8FA8E0).At(s * (X + .5f), 3, 0).Box(1, 6, 116, .05f);
                for (int i = 0; i < 58; i++)
                    k.Paint(i % 2 == 0 ? 0x9AB2E8 : 0x86A0DA).At(s * (X - .005f), 3.6f, -57 + i * 2).Box(.03f, 4.8f, 1.96f, 0);
                k.Paint(0xF4EEE6).At(s * (X - .05f), .55f, 0).Box(.14f, 1.1f, 116, .04f);
                k.At(s * (X - .1f), 1.16f, 0).Box(.22f, .1f, 116, .03f);
                for (int i = 0; i < 12; i++)
                {
                    float z = -46 + i * 8.2f;
                    if ((i + (s > 0 ? 1 : 0)) % 3 == 0)
                    {
                        k.Paint(0xF4EEE6).At(s * (X - .06f), 2.1f, z).Box(.16f, 4.2f, 2.6f, .05f);
                        k.Paint(0x9A6444).At(s * (X - .12f), 2f, z).Box(.12f, 3.9f, 2.2f, .05f);
                        k.Paint(0xFFD050).At(s * (X - .24f), 2f, z - .85f).Sphere(.1f, 8, 6);
                    }
                    else
                    {
                        int c = new[] { 0xFF8FB0, 0x7FD8C8, 0xFFD36A, 0xC79AFF }[(i + (s > 0 ? 2 : 0)) % 4];
                        k.Paint(0x6A4430).At(s * (X - .06f), 3.2f, z).Box(.12f, 1.5f, 1.9f, .04f);
                        k.Paint(0xFFF8EC).At(s * (X - .13f), 3.2f, z).Box(.03f, 1.24f, 1.6f, 0);
                        k.Paint(c).At(s * (X - .15f), 3.15f, z).Rot(0, 0, 90).Cyl(.36f, .36f, .03f, i % 2 == 0 ? 5 : 18, 0);
                    }
                }
            }
            foreach (var g in G.Rugs)
            {
                int[] a = { 0xE0526A, 0x3FA88A, 0xF0A83A, 0x7A5AD0 }, b = { 0xFFD8C0, 0xD8FFE8, 0xFFF0C0, 0xE2D4FF };
                k.Paint(a[g.Kind]).At(g.C.X, .015f, g.C.Y).Box(g.H.X * 2, .05f, g.H.Y * 2, .03f);
                k.Paint(b[g.Kind]).At(g.C.X, .03f, g.C.Y).Box(g.H.X * 1.6f, .04f, g.H.Y * 1.5f, .02f);
                k.Paint(a[g.Kind]).At(g.C.X, .042f, g.C.Y).Box(g.H.X * 1.2f, .04f, g.H.Y * 1f, .02f);
                for (int i = 0; i < 9; i++)
                    foreach (int s in new[] { -1, 1 })
                        k.Paint(b[g.Kind]).At(g.C.X + (i - 4) * g.H.X * .235f, .01f, g.C.Y + s * (g.H.Y + .08f)).Box(.07f, .02f, .22f, 0);
            }
            foreach (var b in G.World.Items)
            {
                k.At(b.C.X, 0, b.C.Y, b.Spin * 57);
                float R = b.H.X;
                switch (b.Kind)
                {
                    case MamaKommt.KBasket:
                        k.Paint(0xF0F4FF).Lathe(new[]
                        {
                            new Vector2(0, 0), new Vector2(R * .78f, 0), new Vector2(R, .95f), new Vector2(R * 1.05f, 1.05f),
                            new Vector2(R * .92f, 1.05f), new Vector2(R * .86f, .8f), new Vector2(0, .8f)
                        }, 18);
                        for (int i = 0; i < 6; i++)
                        {
                            float a = i * 1.05f;
                            k.Paint(new[] { 0xFF6F91, 0x5AA8FF, 0xFFE27A }[i % 3]).Push().Move(Mathf.Cos(a) * .3f, .95f, Mathf.Sin(a) * .3f)
                                .Rot(0, i * 60, 12).Ellipsoid(.32f, .14f, .22f, 9, 6).Pop();
                        }
                        break;
                    case MamaKommt.KChair:
                        k.Paint(0xE8604A).Push().Move(0, .72f, 0).Box(1f, .14f, 1f, .05f).Pop();
                        k.Push().Move(0, 1.35f, .44f).Box(1f, 1.1f, .12f, .05f).Pop();
                        for (int i = 0; i < 4; i++)
                            k.Paint(0x8A5230).Push().Move(i % 2 == 0 ? -.4f : .4f, 0, i < 2 ? -.4f : .4f).Cyl(.06f, .06f, .7f, 8, .02f).Pop();
                        break;
                    case MamaKommt.KBox:
                        k.At(b.C.X, 0, b.C.Y);
                        k.Paint(0xD8A468).Push().Move(0, .55f, 0).Box(1.4f, 1.1f, 1.2f, .05f).Pop();
                        k.Paint(0xF2D9A8).Push().Move(0, 1.1f, 0).Box(.24f, .02f, 1.22f, 0).Pop();
                        k.Paint(0xB8824A).Push().Move(0, .6f, -.61f).Box(.6f, .4f, .02f, 0).Pop();
                        break;
                    case MamaKommt.KPlant: Props.Plant(k, 1.6f, 0x5AA8C8); break;
                    default:
                        for (int i = 0; i < 4; i++)
                            k.Paint(new[] { 0xFF5A6A, 0xFFC93B, 0x5AD078, 0x5AA8FF }[i]).Push().Move(0, .14f + i * .27f, 0)
                                .Torus(R * (.86f - i * .15f), .14f, 20, 8).Pop();
                        k.Paint(0xFFFFFF).Push().Move(0, 1.2f, 0).Sphere(.2f, 10, 7).Pop();
                        break;
                }
            }
            // Küche am Ende: Rückwand mit Tür zum Schlafzimmer, Kühlschrank, Zielstreifen
            k.Paint(0x7F96D8).At(0, 3, 52.2f).Box(X * 2 + 2, 6, .6f, .05f);
            for (int x = 0; x < Mathf.CeilToInt(X * 2); x++)
                for (int z = 0; z < 6; z++)
                    k.Paint((x + z) % 2 == 0 ? 0xFFFFFF : 0xE86A7A).At(-X + x + .5f, -.03f, 46.5f + z).Box(.97f, .1f, .97f, .02f, 1);
            for (int x = 0; x < Mathf.CeilToInt(X * 2) * 2; x++)
                for (int z = 0; z < 2; z++)
                    k.Paint((x + z) % 2 == 0 ? 0xFFFFFF : 0x1B1230).At(-X + x * .5f + .25f, .03f, 45.4f + z * .5f).Box(.5f, .02f, .5f, 0);
            float fx = X * .45f;
            k.At(fx, 0, 51.2f);
            Props.Fridge(k, 0xF2F6FF, 1.5f, true);
            k.Paint(0xFFF2D0, 0, .8f).At(-X * .45f, 2.2f, 51.86f).Box(2.4f, 4.5f, .1f, 0);
            k.Paint(0xF4EEE6).At(-X * .45f, 4.55f, 51.8f).Box(2.9f, .3f, .3f, .05f);
            foreach (int s in new[] { -1, 1 }) k.At(-X * .45f + s * 1.35f, 2.2f, 51.8f).Box(.3f, 4.6f, .3f, .05f);
            _hall = k.Build("Flur");
            _camZ = MamaKommt.Z0;
            _lit = 0;
        }

        public override void End() => Object.Destroy(_hall);

        public override void Read(ref InputFrame f)
        {
            base.Read(ref f);
            _sneak = In.D;
            if (_sneak) f.SetMove(In.Move * .38f);
            f.Set(InputFrame.D, false);
        }

        protected override void Tweak(int s, ref ActorPose a)
        {
            bool done = G.DoneTick[s] > 0;
            if (done)
            {
                a.Cheer = Mathf.Repeat(T * .7f + s * .3f, 1) < .5f ? 1 : 0;
                a.Yaw = 180;
            }
            else
            {
                float v = ShownVel[s].magnitude;
                a.Sneak = v > .4f && v < 3.4f ? 1 : 0;
                if (IsMe(s) && _sneak) a.Sneak = 1;
                if (G.Light != MamaKommt.Lamp.Dark && v < .3f)
                {
                    a.Sneak = .4f;
                    a.Stun = (Poses[s].Flags & Body.Stun) != 0 ? a.Stun : 0;
                }
            }
            if ((Poses[s].Flags & MamaKommt.FlagShame) != 0) a.Flash = .25f + .25f * Mathf.Sin(T * 20);
        }

        public override void Frame()
        {
            UpdatePoses();
            bool light = G.Light == MamaKommt.Lamp.Light, warn = G.Light == MamaKommt.Lamp.Warn;
            _lit = Mathf.MoveTowards(_lit, light ? 1 : 0, Dt * (light ? 11 : 3));
            _warn = Mathf.MoveTowards(_warn, warn || light ? 1 : 0, Dt * 4);
            float flick = warn && Mathf.Repeat(T * 7, 1) < .3f ? .22f : 0;
            W.Apply(Mood.Blend(Night, Lamp, Mathf.Max(_lit, flick)));
            Gfx.Static(_hall);
            float X = G.World.HalfX;

            for (int i = 0; i < G.Ducks.Count; i++)
            {
                float q = _duckSq[i % 64] = Mathf.Max(0, _duckSq[i % 64] - Dt * 3);
                var d = G.Ducks[i];
                if (Mathf.Abs(d.Y - _camZ) > 60) continue;
                Gfx.Draw(_duck, d.Ground(0), Quaternion.Euler(0, i * 77, 0), new Vector3(1 + q * .3f, 1 - q * .55f, 1 + q * .3f), Color.white.A(0), 0,
                    q * .3f);
            }
            for (int i = 0; i < 7; i++)
            {
                var p = new Vector3(0, 5.2f, -42 + i * 15);
                Gfx.Draw(_bulb, p, Quaternion.Euler(Mathf.Sin(T * 1.2f + i) * 2, 0, Mathf.Cos(T + i) * 2), Vector3.one, Color.white.A(0),
                    _lit * 2.5f + flick * 3 - .9f * (1 - _lit), 0, false);
                if (_lit > .02f) Gfx.Sprite(p, 4.5f * _lit, Conv.Hex(0xFFE6A8).A(.32f * _lit), Gfx.Shape.Soft, 1.2f);
            }
            // Schlafzimmertür und Mama
            float open = Mathf.Max(_warn * .35f, _lit);
            var hinge = new Vector3(-X * .45f - 1.1f, 0, 51.6f);
            Gfx.Draw(_door, hinge, Quaternion.Euler(0, open * 105, 0), Vector3.one, Color.white.A(0));
            if (open > .02f)
            {
                Gfx.Sprite(new Vector3(-X * .45f, 2.2f, 51.2f), 6 * open, Conv.Hex(0xFFE9B0).A(.4f * open * (1 - _lit * .7f)), Gfx.Shape.Soft, 1.5f);
                Gfx.Decal(new Vector3(-X * .45f, .06f, 49), 3 + open * 3, 9, Conv.Hex(0xFFE6A0).A(.4f * open * (1 - _lit * .75f)), Gfx.Shape.Soft, 0,
                    true);
            }
            if (_lit > .02f)
            {
                float e = Ease.OutBack(_lit);
                Gfx.Draw(_mama, new Vector3(-X * .45f + .3f, 0, 50.6f - e * 1.4f),
                    Quaternion.Euler(0, Mathf.Sin(T * 2.4f) * 22, Mathf.Sin(T * 9) * 1.5f), Vector3.one * (1.15f * e),
                    Color.white.A(0));
            }

            Gfx.Sprite(new Vector3(X * .45f, 2, 49.6f), 8 + Mathf.Sin(T * 2) * .4f, Conv.Hex(0xCFEFFF).A(.26f * (1 - _lit * .85f)), Gfx.Shape.Soft,
                1.6f);
            Gfx.Decal(new Vector3(X * .45f, .07f, 47), 7, 8, Conv.Hex(0xBFE8FF).A(.5f * (1 - _lit * .8f)), Gfx.Shape.Soft, 0, true, 0, 1.2f);
            for (int i = 0; i < 6; i++)
            {
                float z = -44 + i * 17;
                Gfx.Decal(new Vector3(X * .3f, .05f, z), 2.6f, 5f, Conv.Hex(0x9FBEFF).A(.28f * (1 - _lit)), Gfx.Shape.Fade, 24, true);
            }

            DrawActors();
            int tgt = CameraTarget(s => WG.Alive[s]);
            var c = tgt >= 0 ? Shown[tgt] : new Vector3(0, 0, _camZ);
            bool fin = tgt >= 0 && G.DoneTick[tgt] > 0;
            if (Me < 0)
            {
                float lead = MamaKommt.Z0;
                foreach (int s in Game.Setup.Slots)
                    if (Visible(s) && G.DoneTick[s] == 0) lead = Mathf.Max(lead, Shown[s].z);
                c = new Vector3(0, 0, lead - 3);
            }
            float k = 1 - Mathf.Exp(-7 * Dt);
            if (Mathf.Abs(c.z - _camZ) > 12) k = 1 - Mathf.Exp(-3 * Dt);
            _camZ = Mathf.Lerp(_camZ, fin ? 45 : c.z, k);
            _camX = Mathf.Lerp(_camX, c.x * .72f, k);
            W.Fov = 54;
            W.Aim(new Vector3(_camX, 6.1f, _camZ - 8.6f), new Vector3(_camX * .96f, .8f, _camZ + 4.6f), Dt, 14);
            if (warn)
            {
                int q = Mathf.FloorToInt(Tick / 10);
                if (q != _tock)
                {
                    _tock = q;
                    Sound.Play("tick", .7f, 1.4f);
                }
            }
        }

        protected override void OnCue(in Cue c)
        {
            switch (c.Type)
            {
                case MamaKommt.CueLamp:
                    {
                        var l = (MamaKommt.Lamp)(int)c.Value;
                        if (l == MamaKommt.Lamp.Warn)
                        {
                            Sound.Play("door", .9f);
                        }
                        else if (l == MamaKommt.Lamp.Light)
                        {
                            Sound.Play("switch", 1);
                            Sound.Play("mama", .9f);
                            W.Shake(.2f);
                        }
                        else Sound.Play("switch", .6f, .8f);
                        break;
                    }
                case MamaKommt.CueCaught:
                    {
                        var p = c.Pos.U();
                        Sound.At("caught", p, IsMe(c.Slot) ? .9f : .35f, 1, 50);
                        Fx.Puff(p + Vector3.up * .5f, Color.white, 14, 3.5f, .4f);
                        Fx.Text(p + Vector3.up * 1.6f, "!", Pal.Red, 80);
                        if (IsMe(c.Slot))
                        {
                            Banner("Erwischt! Ab ins Bett.", Pal.Red, 80);
                            W.Shake(.5f);
                            if (c.Other >= 0) Feed(Name(c.Other) + " hat dich geschubst!", ColorOf(c.Other));
                        }
                        else if (IsMe(c.Other)) Fx.Text(p + Vector3.up * 2.4f, "Hehe.", Pal.Lime, 40);
                        break;
                    }
                case MamaKommt.CueSqueak:
                    _duckSq[(int)c.Value % 64] = 1;
                    Sound.At("squeak", c.Pos.U(), IsMe(c.Slot) ? 1 : .5f, 1, 45);
                    Fx.Ring(c.Pos.U(), Pal.Yellow, 4);
                    break;
                case MamaKommt.CueDone:
                    {
                        int place = (int)c.Value;
                        if (IsMe(c.Slot))
                        {
                            Sound.Play("fanfare", .8f);
                            Banner(place == 1 ? "Erster am Kühlschrank!" : $"Platz {place}!", Pal.Yellow);
                            Fx.Confetti(new Vector3(0, 3, 47), 70, 8);
                        }
                        else
                        {
                            Sound.Play("yay", .3f);
                            Feed($"{Name(c.Slot)} ist am Kühlschrank ({place}.)", ColorOf(c.Slot));
                        }
                        break;
                    }
                default: base.OnCue(c); break;
            }
        }

        public override void Hud(Painter p)
        {
            DrawTags(p, 1, null, 26);
            float left = MamaKommt.Duration - Seconds;
            if (G.FirstDone > 0 || AnyDone(out int first) && (G.FirstDone = first) > 0)
                left = Mathf.Min(left, 22 - (Tick - G.FirstDone) * Proto.Dt);
            Timer(p, left);
            float Prog(int s) => G.DoneTick[s] > 0 ? 1 : Mathf.Clamp01((WG.PosOf(s).Z - MamaKommt.Z0) / (MamaKommt.Goal - MamaKommt.Z0));
            Ranking(p, s => new RankRow
            {
                Key = G.DoneTick[s] > 0 ? 1e6 - G.DoneTick[s] : Prog(s),
                Text = G.DoneTick[s] > 0 ? "Satt" : Mathf.RoundToInt(Prog(s) * 100) + " %"
            }, 8);

            // Lärmpegel
            float nx = p.W / 2 - 190, ny = 134;
            float n = Ui.Anim("laerm", Mathf.Clamp01(G.Noise), 8);
            p.Rect(nx - 16, ny - 24, 412, 48, Pal.Night.A(.72f), 24);
            p.Text("Lärm", nx + 4, ny, 24, Pal.Soft);
            p.Bar(nx + 74, ny - 9, 300, 18, n, n > .75f ? Pal.Red : n > .45f ? Pal.Orange : Pal.Lime, Pal.Ink);
            for (int i = 0; i < 3; i++)
                if (n > .25f + i * .25f) p.Arc(nx - 40 - i * 2, ny, 14 + i * 11, 4, 225, 90, Pal.Yellow.A(.9f));
            if (G.Light == MamaKommt.Lamp.Warn)
            {
                float k = 1 + Mathf.Sin(T * 22) * .05f;
                p.Push();
                p.ScaleAt(p.W / 2, 250, k);
                p.Title("Schritte!", p.W / 2, 250, 90, Pal.Yellow);
                p.Pop();
            }
            else if (_lit > .1f)
            {
                float a = _lit;
                p.Frame(8, 8, p.W - 16, 1064, Pal.Red.A(a), 16, 30);
                p.Push();
                p.ScaleAt(p.W / 2, 250, Ease.OutBack(Mathf.Clamp01(_lit)));
                p.Title("KEINEN MUCKS!", p.W / 2, 250, 104, Pal.Red);
                p.Pop();
            }

            float x = p.W - 70, y0 = 960, h = 640;
            p.Rect(x - 8, y0 - h, 16, h, Pal.Night.A(.7f), 8);
            p.Rect(x - 24, y0 - h - 66, 48, 66, Color.white, 9);
            p.Rect(x - 24, y0 - h - 40, 48, 4, Conv.Hex(0x9AA8C8));
            p.Rect(x + 11, y0 - h - 58, 5, 13, Conv.Hex(0x9AA8C8));
            p.Rect(x + 11, y0 - h - 30, 5, 18, Conv.Hex(0x9AA8C8));
            foreach (int s in Game.Setup.Slots)
                if (Player(s) != null && !IsMe(s) && G.DoneTick[s] == 0)
                    Ui.Face(Look(s), x + (s % 2 == 0 ? -17 : 17), y0 - Prog(s) * h, 14);
            if (Me >= 0)
            {
                float y = y0 - Prog(Me) * h;
                Ui.Face(Look(Me), x, y, 24);
                p.Ring(x, y, 27, 4, Pal.Yellow);
            }

            if (Me < 0) Hint(p, "Du bist nächste Runde dabei.", 1, Pal.Soft);
            else if (G.DoneTick[Me] > 0) Hint(p, "Kühlschrank geplündert. Jetzt gemütlich zuschauen.", 1, Pal.Lime);
            else if (Seconds < 6) Hint(p, "Bei Licht stillstehen! Socken rutschen – rechtzeitig bremsen.");
            if (_sneak && Me >= 0 && G.DoneTick[Me] == 0)
                p.Text("schleicht …", p.W / 2, 1040, 26, Pal.Soft, Align.Center, null, 5, Pal.Night);
        }

        private bool AnyDone(out int first)
        {
            first = 0;
            foreach (int s in Game.Setup.Slots)
                if (G.DoneTick[s] > 0 && (first == 0 || G.DoneTick[s] < first)) first = G.DoneTick[s];
            return first > 0;
        }
    }
}
