using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Küchentisch von oben: glühende Kartoffeln wandern von Kopf zu Kopf.</summary>
    public sealed class HeisseKartoffelView : WalkView
    {
        private HeisseKartoffel G => (HeisseKartoffel)Game;

        private static Mesh _spud, _butter, _mash;
        private Mesh _table;
        private readonly float[] _hop = new float[32];
        private readonly int[] _from = new int[32];
        private float _beep;

        private struct Mash
        {
            public Vector3 P;
            public float Yaw, At;
        }

        private readonly List<Mash> _mashes = new List<Mash>();
        private float _steam;

        private static readonly Mood Kitchen = new Mood
        {
            SkyTop = 0xFFD9A0, SkyMid = 0xFFEFD6, SkyLow = 0xE8B887, Sun = 0xFFF0D2, AmbTop = 0xDCCBE8, AmbLow = 0xB88A6E,
            Fog = 0xFFEFD6,
            FogDensity = .003f, FogStart = 60, SunPower = .88f, AmbPower = .5f, Bloom = .42f, SunDir = new Vector3(-.5f, -1, .35f)
        };

        public override Mood Mood => Kitchen;
        public override string Music => "action";
        protected override Color Dust => Conv.Hex(0xFFF6E0);

        private static void Prepare()
        {
            if (_spud != null) return;
            var k = new MeshKit();
            var r = new Rng(8);
            k.Paint(0xE8A85A, .85f).Scale(1, .78f, .86f).Sphere(.44f, 16, 11);
            for (int i = 0; i < 9; i++)
            {
                var d = Quaternion.Euler(r.Range(0f, 360f), r.Range(0f, 360f), 0) * Vector3.up;
                k.Home().Paint(0xE8A85A, .85f).Move(d.x * .32f, d.y * .24f, d.z * .28f).Sphere(r.Range(.12f, .19f), 8, 6);
                k.Home().Paint(0x8A4E22, .4f).Move(d.x * .45f, d.y * .35f, d.z * .39f).Sphere(.035f, 6, 4);
            }
            _spud = k.Build("Kartoffel");
            k = new MeshKit();
            k.Paint(0xFFE27A).Home().Scale(1, .05f, 1).Sphere(.98f, 26, 6);
            for (int i = 0; i < 11; i++)
            {
                float a = i * .571f;
                k.Paint(0xFFE27A).Home().Move(Mathf.Cos(a) * .82f, 0, Mathf.Sin(a) * .82f).Scale(1, .1f, 1).Sphere(r.Range(.2f, .34f), 10, 5);
            }
            k.Paint(0xFFF6C8).Home().Move(-.25f, .045f, .3f).Rot(0, 30, 0).Scale(1, .1f, .4f).Sphere(.3f, 10, 5);
            _butter = k.Build("Butterfleck");
            k = new MeshKit();
            for (int i = 0; i < 12; i++)
            {
                float a = i * 2.4f, d = Mathf.Sqrt(i / 12f) * 1.3f;
                k.Paint(i % 3 == 0 ? 0xFFF0B8 : 0xF7DC8A).Home().Move(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d).Scale(1, .3f, 1)
                    .Sphere(r.Range(.22f, .45f), 9, 6);
            }
            _mash = k.Build("Kartoffelbrei");
        }

        public override void Begin()
        {
            base.Begin();
            Prepare();
            float X = G.World.HalfX, Z = G.World.HalfZ;
            var k = new MeshKit();
            var r = new Rng(Game.Setup.Seed ^ 17);
            for (int i = 0; i < 40; i++)
                for (int j = 0; j < 30; j++)
                    k.Paint((i + j) % 2 == 0 ? 0xE9F1F4 : 0xB9D6DE).At((i - 20) * 5f, -9, (j - 13) * 5f).Box(4.95f, .3f, 4.95f, .05f, 1);

            // Tisch mit Tischdecke im Karomuster
            k.Paint(0x9A5E36).At(0, -.75f, 0).Box(2 * X + 3, 1f, 2 * Z + 3, .35f, 3);
            k.Paint(0xB8764A).At(0, -.24f, 0).Box(2 * X + 2.4f, .12f, 2 * Z + 2.4f, .06f);
            int nx = Mathf.RoundToInt(X * 2 / 1.5f), nz = Mathf.RoundToInt(Z * 2 / 1.5f);
            float cx = 2 * X / nx, cz = 2 * Z / nz;
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz; z++)
                    k.Paint(x % 2 == 0 ? (z % 2 == 0 ? 0xE85A5A : 0xF2938F) : (z % 2 == 0 ? 0xF2938F : 0xFFF3EA)).Home()
                        .Floor(-X + (x + .5f) * cx, -Z + (z + .5f) * cz, cx / 2, cz / 2, -.01f);
            k.Paint(0xFFF7F0).At(0, -.1f, 0).Box(2 * X + .5f, .16f, 2 * Z + .5f, .05f);

            // Rand: Reling aus Nudelhölzern und Kochlöffeln
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0xD9A066).At(0, .22f, s * (Z + .55f)).Rot(0, 0, 90).Move(0, -X - .4f, 0).Cyl(.3f, .3f, 2 * X + .8f, 14, .1f);
                k.At(s * (X + .55f), .22f, 0).Rot(90, 0, 0).Move(0, -Z - .4f, 0).Cyl(.3f, .3f, 2 * Z + .8f, 14, .1f);
                foreach (int q in new[] { -1, 1 })
                    k.Paint(0xE8604A).At(s * (X + .55f), .3f, q * (Z + .55f)).Sphere(.55f, 14, 10);
            }
            foreach (var b in G.World.Items)
            {
                k.At(b.C.X, 0, b.C.Y, b.Spin * 57);
                float R = b.H.X;
                switch (b.Kind)
                {
                    case HeisseKartoffel.KPot:
                        {
                            k.Paint(0x3F8FE0).Lathe(new[]
                            {
                                new Vector2(0, 0), new Vector2(R * .94f, 0), new Vector2(R, .12f), new Vector2(R, 1.3f),
                                new Vector2(R * 1.06f, 1.42f), new Vector2(R * .98f, 1.46f), new Vector2(R * .88f, 1.36f),
                                new Vector2(R * .88f, 1.1f), new Vector2(0, 1.1f)
                            }, 26);
                            k.Paint(0xE8632E).Push().Move(0, 1.12f, 0).Cyl(R * .87f, R * .87f, .05f, 24, 0).Pop();
                            for (int i = 0; i < 6; i++)
                            {
                                float a = i * 2.2f;
                                k.Paint(i % 2 == 0 ? 0xFFB02E : 0x57C24A).Push().Move(Mathf.Cos(a) * R * .5f, 1.18f, Mathf.Sin(a) * R * .5f)
                                    .Sphere(.16f, 8, 6).Pop();
                            }
                            foreach (int s in new[] { -1, 1 })
                                k.Paint(0x2B2740).Push().Move(s * (R + .14f), 1.05f, 0).Rot(90, 0, 0).Torus(.24f, .08f, 14, 7).Pop();
                            k.Paint(0xC98A4E).Push().Move(R * .4f, 1.5f, .2f).Rot(18, 0, -34).Capsule(.08f, 1.5f, 8).Pop();
                            break;
                        }
                    case HeisseKartoffel.KBoard:
                        {
                            bool ax = b.H.X > b.H.Y;
                            k.At(b.C.X, 0, b.C.Y);
                            k.Paint(0xD9A066).Push().Move(0, .65f, 0).Box(b.H.X * 2, 1.3f, b.H.Y * 2, .12f, 3).Pop();
                            k.Paint(0xF2C48A).Push().Move(0, 1.31f, 0).Box(b.H.X * 1.86f, .04f, b.H.Y * 1.7f, .02f).Pop();
                            for (int i = -2; i <= 2; i++)
                                k.Paint(i % 2 == 0 ? 0xFF4B3E : 0x57C24A).Push().Move(ax ? i * .6f : 0, 1.42f, ax ? 0 : i * .6f)
                                    .Ellipsoid(.2f, .12f, .2f, 10, 7).Pop();
                            break;
                        }
                    case HeisseKartoffel.KMill:
                        k.Paint(0x7A4426).Lathe(new[]
                        {
                            new Vector2(0, 0), new Vector2(R, 0), new Vector2(R, .2f), new Vector2(R * .7f, .5f),
                            new Vector2(R * .62f, 1f),
                            new Vector2(R * .8f, 1.5f), new Vector2(R * .82f, 1.65f), new Vector2(R * .5f, 1.72f),
                            new Vector2(0, 1.72f)
                        }, 20);
                        k.Push().Move(0, 1.95f, 0).Sphere(R * .5f, 14, 10).Pop();
                        k.Paint(0xE8EDF5).Push().Move(0, 1.7f, 0).Cyl(R * .56f, R * .56f, .08f, 18, .02f).Pop();
                        k.Push().Move(0, 2.4f, 0).Sphere(.12f, 8, 6).Pop();
                        break;
                    case HeisseKartoffel.KMug:
                        Props.Mug(k, new[] { 0x35C8A8, 0xFF7FB0, 0xFFC93B, 0x8B6DFF }[Mathf.Abs((int)(b.Spin * 7)) % 4], R / .34f * .82f);
                        break;
                }
            }
            // Deko neben dem Tisch
            k.At(-X - 7, -8.8f, Z + 6, 20);
            Props.Fridge(k, 0xFFB7A0, 6);
            k.At(X + 8, -8.8f, Z + 5);
            Props.Plant(k, 7);
            k.Paint(0xF5E6D0).At(0, 4, Z + 16).Box(140, 30, 1, .1f);
            k.Paint(0x8AD0F0, 0, .3f).At(3, 7, Z + 15.4f).Box(16, 9, .3f, .2f);
            k.Paint(0xFFFFFF).At(3, 7, Z + 15.2f).Box(.5f, 9, .3f, .05f);
            k.At(3, 7, Z + 15.2f).Box(16, .5f, .3f, .05f);
            _table = k.Build("Küchentisch");
            _mashes.Clear();
        }

        public override void End() => Object.Destroy(_table);
        private float Heat(in HeisseKartoffel.Spud s) => Mathf.Clamp01(1 - (s.Fuse - Tick) / Mathf.Max(1, s.Total));

        protected override void Tweak(int s, ref ActorPose a)
        {
            int i = G.SpudOf(s);
            if (i >= 0)
            {
                a.Cheer = 1;
                a.Glow = .12f;
                a.Edge = IsMe(s) ? Conv.Hex(0xFFF3B0) : Conv.Hex(0xFF4B1F);
                a.Roll += Mathf.Sin(T * 26) * 4;
            }
            if ((Poses[s].Flags & 16) != 0) a.Flash = .3f + .3f * Mathf.Sin(T * 18);
        }

        public override void Frame()
        {
            UpdatePoses();
            Gfx.Static(_table);
            foreach (var b in G.Butter)
                Gfx.Draw(_butter, new Vector3(b.X, .015f, b.Y), Quaternion.Euler(0, b.X * 50, 0), new Vector3(b.Z, 1, b.Z), Color.white.A(0), 0, 0,
                    false);
            for (int i = _mashes.Count - 1; i >= 0; i--)
            {
                var m = _mashes[i];
                float a = T - m.At;
                if (a > 12)
                {
                    _mashes.RemoveAt(i);
                    continue;
                }
                float e = Ease.OutBack(a / .25f) * Mathf.Clamp01((12 - a) * .6f);
                Gfx.Draw(_mash, m.P, Quaternion.Euler(0, m.Yaw, 0), new Vector3(1.4f * e, .8f, 1.4f * e), Color.white.A(0), 0, 0, false);
            }

            DrawActors();
            _steam += Dt;
            bool puff = _steam > .09f;
            if (puff) _steam = 0;
            float mine = -1;

            for (int i = 0; i < G.Spuds.Count && i < 32; i++)
            {
                var s = G.Spuds[i];
                if (s.Holder < 0 || !WG.Alive[s.Holder]) continue;
                _hop[i] = Mathf.Min(1, _hop[i] + Dt * 5);
                float h = Heat(s);
                var to = Shown[s.Holder] + Vector3.up * 2.25f;
                var p = to;
                if (_hop[i] < 1 && _from[i] >= 0)
                {
                    var a = Shown[_from[i]] + Vector3.up * 2.25f;
                    p = Vector3.Lerp(a, to, _hop[i]) + Vector3.up * Mathf.Sin(_hop[i] * Mathf.PI) * 1.6f;
                }

                float left = (s.Fuse - Tick) * Proto.Dt;
                float rate = Mathf.Lerp(3, 24, h * h);
                float pulse = .5f + .5f * Mathf.Sin(T * rate);
                float sc = 1 + h * .35f + pulse * .12f * (h + .3f);
                var c = Conv.Mix(Conv.Hex(0xFFA03A), Conv.Hex(0xFF1E12), h);
                Gfx.Draw(_spud, p + new Vector3(0, Mathf.Abs(Mathf.Sin(T * 9)) * .08f, 0), Quaternion.Euler(T * 60, T * 90, 0), Vector3.one * sc, c,
                    .25f + h * .6f + pulse * h * .7f, pulse * h * .35f);
                Gfx.Sprite(p, 2.1f + h * .9f + pulse * .4f, c.A(.24f + h * .22f), Gfx.Shape.Soft, 1.5f);
                Gfx.Decal(Shown[s.Holder] + Vector3.up * .04f, 4.2f, 4.2f, Conv.Hex(0xFF3A10).A(.45f + pulse * .35f), Gfx.Shape.Soft);
                if (puff) Fx.Puff(p + Vector3.up * .4f, Conv.Hex(0xFFF1E0), 1, .8f, .16f, .6f);
                if (IsMe(s.Holder)) mine = left;
            }
            if (mine >= 0)
            {
                Sound.Loop("sizzle", .5f);
                _beep -= Dt;
                if (_beep <= 0)
                {
                    _beep = Mathf.Clamp(mine * .1f, .09f, .8f);
                    Sound.Play("tick", .8f, 1.5f - Mathf.Clamp01(mine / 10) * .5f);
                }
            }
            FrameArena(G.World.HalfX + 1.2f, G.World.HalfZ + 1.1f, 57, 36, Me >= 0 && Visible(Me) ? Shown[Me] * .03f : Vector3.zero);
        }

        protected override void OnCue(in Cue c)
        {
            switch (c.Type)
            {
                case HeisseKartoffel.CueDeal:
                    for (int i = 0; i < G.Spuds.Count && i < 32; i++)
                    {
                        _hop[i] = 1;
                        _from[i] = -1;
                    }
                    Sound.Play("sizzle", .6f);
                    if (IsMe(c.Slot)) Banner("Du hast sie!", Pal.Red);
                    Fx.Flash(c.Pos.U() + Vector3.up * 2, Pal.Orange, 5);
                    break;
                case HeisseKartoffel.CuePass:
                    {
                        int i = G.SpudOf(c.Other);
                        if (i >= 0 && i < 32)
                        {
                            _hop[i] = 0;
                            _from[i] = c.Slot;
                        }
                        Sound.At("pass", c.Pos.U(), IsMe(c.Slot) || IsMe(c.Other) ? 1 : .4f, 1, 60);
                        Fx.Sparks(c.Pos.U() + Vector3.up * 1.8f, Pal.Orange, 10, 5);
                        if (IsMe(c.Other))
                        {
                            W.Shake(.3f);
                            Banner("Heiß! Heiß! Heiß!", Pal.Red, 80);
                        }
                        else if (IsMe(c.Slot)) Fx.Text(Shown[Me] + Vector3.up * 2, "Weg damit!", Pal.Lime, 44);
                        break;
                    }
                case HeisseKartoffel.CueBoom:
                    {
                        var p = c.Pos.U();
                        Sound.At("boom", p, 1, 1, 90);
                        Fx.Boom(p + Vector3.up * .8f);
                        Fx.Crumbs(p + Vector3.up, Conv.Hex(0xF7DC8A), 26, 9, .3f, .4f);
                        _mashes.Add(new Mash { P = p + Vector3.up * .02f, Yaw = Random.Range(0, 360), At = T });
                        if (IsMe(c.Slot))
                        {
                            W.Shake(1);
                            if (G.Lives[Me] > 0)
                                Banner("Kartoffelbrei! Noch " + (G.Lives[Me] == 1 ? "ein Leben" : G.Lives[Me] + " Leben"), Pal.Orange, 70);
                        }
                        else Feed("Bei " + Name(c.Slot) + " hat's gekracht", ColorOf(c.Slot));
                        break;
                    }
                default: base.OnCue(c); break;
            }
        }

        public override void Hud(Painter p)
        {
            DrawTags(p, 1, null, 90);
            Pill(p, $"Noch {WG.AliveCount} von {Game.Setup.Count}");
            Ranking(p, s => new RankRow
            {
                Key = G.Lives[s] * 1000 + G.OutTick[s], Text = G.MaxLives > 1 && WG.Alive[s] ? G.Lives[s] + " Leben" : G.Passes[s] + "× weg",
                Out = !WG.Alive[s]
            }, 9);
            for (int i = 0; i < G.Spuds.Count; i++)
            {
                var s = G.Spuds[i];
                if (s.Holder < 0 || !WG.Alive[s.Holder]) continue;
                var q = W.ToScreen(Shown[s.Holder] + Vector3.up * 3.3f);
                float h = Heat(s);
                p.Arc(q.x, q.y, 20, 9, 0, 360, Pal.Night.A(.7f));
                p.Arc(q.x, q.y, 20, 9, 0, 360 * (1 - h), h > .7f ? Pal.Red : Pal.Orange);
            }

            bool hot = Me >= 0 && WG.Alive[Me] && G.SpudOf(Me) >= 0;
            float v = Ui.Anim("heiss", hot ? 1 : 0, 8);
            if (v > .01f)
            {
                float a = v * (.45f + .2f * Mathf.Sin(T * 9));
                var r = Conv.Hex(0xFF2A10);
                p.RectV(0, 0, p.W, 190, r.A(a), r.A(0));
                p.RectV(0, 890, p.W, 190, r.A(0), r.A(a));
                if (hot) p.Title("Gib sie weiter!", p.W / 2, 150, 64, Pal.Yellow);
            }
            if (Me >= 0 && G.MaxLives > 1) Hearts(p, p.W / 2, 1024, G.Lives[Me], G.MaxLives);
            if (Watching(s => WG.Alive[s]) && Live)
                Hint(p, Me < 0 ? "Du bist nächste Runde dabei." : "Autsch. Jetzt gibt's Kartoffelbrei.", 1, Pal.Soft);
        }
    }
}
