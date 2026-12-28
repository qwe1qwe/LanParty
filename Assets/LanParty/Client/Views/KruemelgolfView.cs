using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Minigolf aus der Vogelperspektive: Bahnen aus Süßkram, Zielen durch Ziehen.</summary>
    public sealed class KruemelgolfView : GameView
    {
        private Kruemelgolf G => (Kruemelgolf)Game;

        private Mesh _course;
        private int _built = -1;
        private static Mesh _mill, _mover, _bumper, _flag;
        private static Material _water;
        private Mesh _pool;
        private bool _drag;
        private Vector2 _dragFrom;
        private float _angle, _power, _charge;
        private bool _charging;
        private readonly float[] _bump = new float[64];
        private readonly Vector3[] _pos = new Vector3[32];
        private readonly float[] _sunk = new float[32];
        private float _shotAt = -9;
        private readonly List<Vector3> _path = new List<Vector3>();
        private float _courseAt, _endAt = -9;
        private readonly Quaternion[] _spin = new Quaternion[32];
        private static Mesh _ballMesh;

        private static readonly Mood Picnic = new Mood
        {
            SkyTop = 0x7CCBFF, SkyMid = 0xE6F6FF, SkyLow = 0xBFE89A, Sun = 0xFFF4DA, AmbTop = 0xC6DAFF, AmbLow = 0x9AA878,
            Fog = 0xE6F6FF,
            FogDensity = 0, SunPower = .92f, AmbPower = .5f, Bloom = .28f, SunDir = new Vector3(-.55f, -1, .35f)
        };

        public override Mood Mood => Picnic;
        public override string Music => "sneaky";

        private static void Prepare()
        {
            if (_mill != null) return;
            var k = new MeshKit();
            for (int i = 0; i < 4; i++)
            {
                k.Home().Rot(0, i * 90, 0);
                k.Paint(0xE8EDF8).Push().Move(1.1f, .3f, 0).Box(2.3f, .22f, .16f, .06f).Pop();
                for (int j = 0; j < 3; j++) k.Push().Move(2.0f, .3f, (j - 1) * .1f).Box(.6f, .22f, .05f, .02f).Pop();
                k.Paint(i % 2 == 0 ? 0xFF4F7E : 0xFFD93B).Push().Move(.9f, .3f, 0).Box(.7f, .3f, .24f, .08f).Pop();
            }
            k.Paint(0xFF5A3C).Home().Cyl(.34f, .24f, .75f, 16, .08f);
            k.Paint(0xFFFFFF).Home().Move(0, .8f, 0).Sphere(.17f, 12, 8);
            _mill = k.Build("Gabelmühle");

            k = new MeshKit();
            k.Paint(0x6A3A20).Move(0, .3f, 0).Box(.84f, .6f, 2.5f, .1f, 3);
            k.Paint(0xFFF0DC).Home().Move(0, .32f, 0).Box(.9f, .16f, 2.54f, .05f);
            for (int i = -2; i <= 2; i++)
                k.Paint(0x4A2612).Home().Move(0, .6f, i * .48f).Ellipsoid(.2f, .05f, .14f, 10, 5);
            _mover = k.Build("Schieber");
            k = new MeshKit();
            k.Paint(0xFFF1E0).Cyl(.2f, .24f, .36f, 14, .05f);
            k.Paint(0xFF4656).Home().Move(0, .34f, 0).Scale(1, .62f, 1).Sphere(.46f, 18, 11);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.047f;
                k.Paint(0xFFFFFF).Home().Move(Mathf.Cos(a) * .27f, .55f, Mathf.Sin(a) * .27f).Sphere(.07f, 7, 5);
            }
            _bumper = k.Build("Prellpilz");
            k = new MeshKit();
            k.Paint(0xF0CFA0).Cyl(.035f, .035f, 1.9f, 8, .01f);
            k.Paint(0xFF4656).Home().Move(.38f, 1.6f, 0)
                .Extrude(new[] { new Vector2(-.36f, -.24f), new Vector2(.36f, 0), new Vector2(-.36f, .24f) }, .04f, .01f);
            _flag = k.Build("Fähnchen");
            _water = Gfx.Liquid(0x3FA0E0, 0x7FD8F5, 0xFFFFFF, .55f, .9f, .7f, .02f, .06f);
            k = new MeshKit();
            k.Tinted().Sphere(1, 18, 12);
            k.Paint(0xFFFFFF).Home().Move(0, .62f, 0).Scale(1, .5f, 1).Sphere(.72f, 14, 7);
            _ballMesh = k.Build("Golfball");
        }

        public override void Begin()
        {
            Prepare();
            _built = -1;
            _pool = Gfx.Plane(13, 6.5f, 52, 26);
            for (int i = 0; i < 32; i++) _spin[i] = Quaternion.identity;
        }

        public override void End()
        {
            Object.Destroy(_course);
            Object.Destroy(_pool);
        }

        private void Build()
        {
            _built = G.CourseNo;
            _courseAt = T;
            if (_course != null) Object.Destroy(_course);
            System.Array.Clear(_sunk, 0, 32);
            var k = new MeshKit();
            var r = new Rng(Game.Setup.Seed + _built * 31);
            int W0 = Kruemelgolf.W, H0 = Kruemelgolf.H;
            int seed = _built + Game.Setup.Seed % 3;
            int[] wallA = { 0x7A4426, 0xFF9CC2, 0xF2C48A }, wallB = { 0x8A5030, 0xFFB7D4, 0xE8B070 };
            int wa = wallA[Mathf.Abs(seed) % 3], wb = wallB[Mathf.Abs(seed) % 3];

            // Picknickdecke und Wiese
            k.Paint(0x86D068).At(0, -1.4f, 0).Box(200, 1, 140, .1f);
            for (int x = -11; x <= 11; x++)
                for (int z = -7; z <= 7; z++)
                    k.Paint((x + z) % 2 == 0 ? 0xFFFFFF : x % 2 == 0 ? 0x5AA0F0 : 0x8CC0F8).Home().Floor(x * 2, z * 2, 1, 1, -.86f);
            k.Paint(0x5AA0F0).At(0, -.9f, 0).Box(47, .06f, 31, .02f);
            k.Paint(0xC98A4E).At(0, -.45f, 0).Box(W0 + .5f, .8f, H0 + .5f, .2f, 3);

            for (int row = 0; row < H0; row++)
                for (int c = 0; c < W0; c++)
                {
                    char ch = G.Map[row * W0 + c];
                    var p = Kruemelgolf.CellPos(c, row);
                    float x = p.X, z = p.Y;
                    bool alt = (c + row) % 2 == 0;
                    if (ch == '#')
                    {
                        k.Paint(alt ? wa : wb).At(x, .22f, z).Box(.99f, .62f, .99f, .1f, 2);
                        k.Paint(Conv.Mix(Conv.Hex(wa), Color.white, .18f)).At(x, .52f, z).Box(.62f, .1f, .62f, .05f, 1);
                        continue;
                    }

                    if (ch == '~')
                    {
                        k.Paint(0x2E7FC0).Home().Floor(x, z, .5f, .5f, -.3f);
                        continue;
                    }
                    int col = ch == 's' ? 0xFFF3DC : ch == 'i' ? 0xC8F0FF : alt ? 0x6FD36A : 0x64C75F;
                    if (ch == 'T') col = alt ? 0xA8E89A : 0x9CE08E;
                    k.Paint(col).Home().Floor(x, z, .5f, .5f, 0);

                    if (ch == 's')
                        for (int i = 0; i < 5; i++)
                            k.Paint(0xFFFFFF).At(x + r.Range(-.4f, .4f), .01f, z + r.Range(-.4f, .4f), r.Range(0, 90))
                                .Box(.09f, .06f, .09f, .015f, 1);
                    else if (ch == 'i')
                    {
                        k.Paint(0xFFFFFF, 0, .2f).At(x + r.Range(-.2f, .2f), .012f, z + r.Range(-.2f, .2f), 45).Box(.5f, .004f, .05f, 0);
                    }
                    else if (ch == '>' || ch == '<' || ch == '^' || ch == 'v')
                    {
                        k.Paint(0xFFB02E).Home().Floor(x, z, .5f, .5f, .006f);
                    }
                    else if (ch >= '1' && ch <= '4')
                    {
                        float s = .5f;
                        Vector2[] tri = ch == '1' ? new[] { new Vector2(-s, -s), new Vector2(s, -s), new Vector2(-s, s) }
                            : ch == '2' ? new[] { new Vector2(-s, -s), new Vector2(s, -s), new Vector2(s, s) }
                            : ch == '3' ? new[] { new Vector2(s, -s), new Vector2(s, s), new Vector2(-s, s) }
                            : new[] { new Vector2(-s, -s), new Vector2(s, s), new Vector2(-s, s) };
                        k.Paint(wa).At(x, .21f, z).Rot(90, 0, 0);
                        k.Extrude(tri, .62f, .04f);
                    }
                }
            // Deko rund um die Bahn
            void Around(System.Action a, float need)
            {
                for (int i = 0; i < 60; i++)
                {
                    float x = r.Range(-24f, 24f), z = r.Range(-13f, 13.5f);
                    if (Mathf.Abs(x) < W0 / 2f + need && Mathf.Abs(z) < H0 / 2f + need || z < -9 && Mathf.Abs(x) < 9)
                        continue;
                    k.At(x, -.85f, z, r.Range(0, 360));
                    a();
                    return;
                }
            }
            int[] pal = { 0xFF7FB0, 0x35C8A8, 0xFFC93B, 0x8B6DFF, 0xFF5A3C };
            for (int i = 0; i < 3; i++) Around(() => Props.Mug(k, pal[r.Range(0, 5)], 4.4f), 2.4f);
            Around(() =>
            {
                k.Scale(6);
                Props.PizzaBox(k, 1, true);
            }, 4);
            for (int i = 0; i < 3; i++) Around(() => Props.Can(k, pal[r.Range(0, 5)], 6), 1.4f);
            for (int i = 0; i < 26; i++)
                Around(() =>
                {
                    if (i % 2 == 0) Props.Flower(k, pal[i % 5], 2.4f);
                    else Props.Grass(k, 0x5FB445, 2.6f);
                }, 5);
            for (int i = 0; i < 4; i++)
                Around(() =>
                {
                    k.Paint(0xE8304A).Push().Move(0, .5f, 0).Sphere(.8f, 14, 10).Pop();
                    k.Paint(0x3FA84A).Move(0, 1.2f, 0).Box(.5f, .1f, .5f, .04f);
                }, 1.2f);
            _course = k.Build("Bahn " + _built);
        }

        private bool Ready =>
            Me >= 0 && Live && !G.Pause && Tick >= G.CourseStart && G.States[Me] != 2 && G.Tracks[Me].Last.Valid && Speed(Me) < .45f
                && T - _shotAt > .25f;

        private float Speed(int s)
        {
            var q = G.Tracks[s].Sample((float)G.Tracks[s].LastTick);
            return q.Vel.Len;
        }

        private void Shoot()
        {
            if (_power < .03f) return;
            float a = _angle, w0 = _power;
            Net.Command(w =>
            {
                w.Float(a);
                w.Float(w0);
            });
            _shotAt = T;
        }

        private void Control()
        {
            if (!Ready || App.I.PauseOpen)
            {
                _drag = false;
                _charging = false;
                _power = 0;
                return;
            }
            if (In.Pad)
            {
                if (In.Move.SqrLen > .1f) _angle = Mathf.Atan2(In.Move.Y, In.Move.X);
                if (In.A)
                {
                    _charging = true;
                    _charge += Dt;
                    _power = .5f - .5f * Mathf.Cos(_charge * 2.4f);
                }
                else if (_charging)
                {
                    _charging = false;
                    Shoot();
                    _power = 0;
                    _charge = 0;
                }
                else _charge = 0;
                return;
            }
            if (In.Click)
            {
                _drag = true;
                _dragFrom = In.Pointer;
            }
            if (!_drag)
            {
                var b0 = W.ToScreen(_pos[Me]);
                var d0 = In.Pointer - new Vector2(b0.x, b0.y);
                _power = 0;
                if (d0.sqrMagnitude > 100) _angle = Mathf.Atan2(-d0.y, d0.x);
                return;
            }
            if (In.AltDown)
            {
                _drag = false;
                _power = 0;
                return;
            }
            var d = _dragFrom - In.Pointer;
            float l = d.magnitude;
            _power = Mathf.Clamp01((l - 12) / 300);
            if (l > 12) _angle = Mathf.Atan2(-d.y, d.x);
            if (!In.ClickHeld)
            {
                _drag = false;
                Shoot();
                _power = 0;
            }
        }

        public override void Frame()
        {
            if (_built != G.CourseNo) Build();
            float time = Tick * Proto.Dt, rt = RTick * Proto.Dt;
            Gfx.Static(_course);
            Gfx.Static(_pool, _water, Matrix4x4.Translate(new Vector3(0, -.12f, 0)), false);
            foreach (int s in Game.Setup.Slots)
            {
                var q = G.Tracks[s].Sample(RTick);
                var p = q.Pos.U();
                p.y = .19f;
                var d = p - _pos[s];
                if (d.sqrMagnitude < 1 && d.sqrMagnitude > 1e-8f)
                    _spin[s] = Quaternion.AngleAxis(d.magnitude / .2f * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, d.normalized)) * _spin[s];
                _pos[s] = p;
            }
            Control();

            foreach (var m in G.Mills)
                Gfx.Draw(_mill, m.Ground(0), Quaternion.Euler(0, -Kruemelgolf.MillAngle(rt) * Mathf.Rad2Deg, 0), Vector3.one, Color.white.A(0));
            foreach (var m in G.Movers)
                Gfx.Draw(_mover, (m + new V2(0, Kruemelgolf.MoverOffset(rt, m))).Ground(0), 0, 1, Color.white.A(0));
            for (int i = 0; i < G.Bumpers.Count; i++)
            {
                _bump[i % 64] = Mathf.Max(0, _bump[i % 64] - Dt * 5);
                float b = _bump[i % 64];
                Gfx.Draw(_bumper, G.Bumpers[i].Ground(0), Quaternion.identity, new Vector3(1 + b * .25f, 1 - b * .3f, 1 + b * .25f), Color.white.A(0),
                    0, b * .4f);
            }

            for (int i = 0; i < Kruemelgolf.W * Kruemelgolf.H; i++)
            {
                char ch = G.Map[i];
                if (ch != '>' && ch != '<' && ch != '^' && ch != 'v') continue;
                var p = Kruemelgolf.CellPos(i % Kruemelgolf.W, i / Kruemelgolf.W);
                float yaw = ch == '>' ? 90 : ch == '<' ? -90 : ch == '^' ? 0 : 180;
                float k = Mathf.Repeat(T * 2.4f - (ch == '>' ? p.X : ch == '<' ? -p.X : ch == '^' ? p.Y : -p.Y) * .5f, 1);
                var qy = Quaternion.Euler(0, yaw, 0);
                foreach (int s in new[] { -1, 1 })
                    Gfx.Draw(Gfx.CubeMesh, p.Ground(.02f) + qy * new Vector3(s * .14f, 0, .05f), qy * Quaternion.Euler(0, s * -42, 0),
                        new Vector3(.12f, .02f, .46f), Color.white.A(1), .3f + Mathf.Exp(-k * 4) * 1.4f, 0, false);
            }
            // Loch und Fahne
            var hole = G.Hole.Ground(.012f);
            Gfx.Decal(hole, .82f, .82f, Conv.Hex(0x1B1230).A(1), Gfx.Shape.Disc, 0, false, .04f);
            Gfx.Decal(hole + Vector3.up * .004f, .95f, .95f, Color.white.A(.9f), Gfx.Shape.Ring, 0, false, .09f);
            Gfx.Draw(_flag, hole, Quaternion.Euler(0, Mathf.Sin(T * 2) * 14, 0), Vector3.one * 1.15f, Color.white.A(0));
            float ring = Mathf.Repeat(T * .7f, 1);
            Gfx.Decal(hole + Vector3.up * .01f, 1 + ring * 2.4f, 1 + ring * 2.4f, Pal.Yellow.A((1 - ring) * .7f), Gfx.Shape.Ring, 0, true, .07f,
                1.2f);

            foreach (int s in Game.Setup.Slots)
            {
                bool me = IsMe(s);
                if (G.States[s] == 2)
                {
                    _sunk[s] = Mathf.Min(1, _sunk[s] + Dt * 4);
                    if (_sunk[s] >= 1) continue;
                }
                var p = _pos[s] + Vector3.down * _sunk[s] * .5f;
                float r = me ? .235f : .2f;
                var m = Matrix4x4.TRS(p + Vector3.up * (r - .19f), _spin[s], Vector3.one * r);
                Gfx.Draw(_ballMesh, m, ColorOf(s), .05f);
                if (Settings.Outlines) Gfx.Outline(_ballMesh, m, me ? Conv.Hex(0xFFF3B0) : Actors.Ink, me ? 1 : 0);
                if (me && G.States[s] != 2)
                    Gfx.Decal(_pos[s] + Vector3.down * .17f, .95f + Mathf.Sin(T * 6) * .08f, .95f + Mathf.Sin(T * 6) * .08f,
                        Pal.Yellow.A(Ready ? .95f : .3f), Gfx.Shape.Ring, 0, false, .11f);
            }
            Aim();
            FrameArena(Kruemelgolf.W / 2f + .3f, Kruemelgolf.H / 2f + .4f, 64, 34, Vector3.zero, 340, 112, 80);
        }

        /// <summary>Voraussichtlicher Weg des Balls – dieselbe Physik wie auf dem Server, ohne Mitspieler.</summary>
        private void Aim()
        {
            _path.Clear();
            if (!Ready) return;
            float pow = _power > .02f ? _power : 0;
            var b = new Kruemelgolf.GBall { Pos = new V2(_pos[Me].x, _pos[Me].z), State = 1 };
            var dir = V2.FromAngle(_angle);
            if (pow <= 0)
            {
                for (int i = 1; i <= 4; i++)
                    Gfx.Decal((b.Pos + dir * (.4f + i * .22f)).Ground(.05f), .13f, .13f, Color.white.A(.75f), Gfx.Shape.Disc, 0, false, .05f);
                return;
            }

            b.Vel = dir * Kruemelgolf.ShotSpeed(pow);
            float time = Tick * Proto.Dt;
            var col = Conv.Mix(Pal.Lime, Pal.Red, pow);
            int hits = 0;
            float gone = 0;
            var last = b.Pos;
            for (int i = 0; i < 170; i++)
            {
                float bonk = G.StepBall(ref b, time, out bool holed, out bool wet);
                time += Proto.Dt;
                gone += V2.Dist(last, b.Pos);
                last = b.Pos;
                if (bonk > .5f) hits++;
                if (gone > .42f)
                {
                    gone = 0;
                    _path.Add(b.Pos.Ground(.05f));
                }
                if (holed || wet || hits > 1 || b.Vel.Len < .15f || _path.Count > 26) break;
            }
            for (int i = 0; i < _path.Count; i++)
            {
                float f = 1 - i / (float)(_path.Count + 3);
                Gfx.Decal(_path[i], .2f * (.6f + f * .5f), .2f * (.6f + f * .5f), Conv.Mix(col, Color.white, .35f).A(.35f + f * .6f), Gfx.Shape.Disc,
                    0, false, .05f);
            }

            var back = _pos[Me] - dir.Ground() * (.35f + pow * 1.7f);
            Gfx.Rod(back + Vector3.up * .1f, _pos[Me] + Vector3.up * .1f - dir.Ground() * .3f, .045f, col, .3f, false);
        }

        protected override void OnCue(in Cue c)
        {
            var p = c.Pos.U() + Vector3.up * .2f;
            switch (c.Type)
            {
                case Kruemelgolf.CueShot:
                    Sound.At("putt", p, IsMe(c.Slot) ? .9f : .3f, .85f + c.Value * .35f, 60);
                    if (IsMe(c.Slot)) Fx.Puff(p, Color.white, 4, 1, .12f, .3f);
                    break;
                case Kruemelgolf.CueBonk:
                    Sound.At("bonk", p, (IsMe(c.Slot) ? .8f : .25f) * Mathf.Clamp01(c.Value / 9), 1, 60);
                    for (int i = 0; i < G.Bumpers.Count; i++)
                        if ((G.Bumpers[i].Ground() - p).sqrMagnitude < 1.1f)
                        {
                            _bump[i % 64] = 1;
                            Sound.At("boing", p, .5f, 1.2f, 60);
                        }
                    break;
                case Kruemelgolf.CueSplash:
                    Sound.At("splash", p, IsMe(c.Slot) ? .8f : .3f, 1.2f, 60);
                    Fx.Drops(p, Conv.Hex(0x9FE4FF), 12, 4, .1f, -.2f);
                    if (IsMe(c.Slot)) Fx.Text(p + Vector3.up * .5f, "Platsch! +1 Schlag", Pal.Orange, 40);
                    break;
                case Kruemelgolf.CueHoled:
                    {
                        int k = (int)c.Value;
                        bool me = IsMe(c.Slot);
                        Sound.At("hole", p, me ? 1 : .5f, 1, 60);
                        Fx.Confetti(p, me ? 60 : 16, me ? 7 : 4);
                        Fx.Ring(p, ColorOf(c.Slot), 4);
                        string s = k == 1 ? "Hole-in-one!" : k + " Schläge";
                        if (me)
                        {
                            Banner(s, k == 1 ? Pal.Gold : Pal.Lime);
                            if (k == 1) Sound.Play("fanfare", .8f);
                            else Sound.Play("yay", .6f);
                        }
                        else if (k == 1) Feed($"{Name(c.Slot)}: {s}", ColorOf(c.Slot));
                        break;
                    }
                case Kruemelgolf.CueCourse: Sound.Play("card", .7f); break;
                case Kruemelgolf.CueEnd: _endAt = T; Sound.Play("whistle", .6f); break;
            }
        }

        public override void Hud(Painter p)
        {
            Ranking(p, s => new RankRow
            {
                Key = -G.TotalTime[s] + (G.States[s] == 2 || G.Pause ? 5000 : 0),
                Text = G.States[s] == 2 ? Fmt(G.TotalTime[s]) : G.Strokes[s] + (G.Strokes[s] == 1 ? " Schlag" : " Schl.")
            }, 10, 190);
            p.Rect(20, 20, 302, 152, Pal.Night.A(.7f), 26);
            p.Text($"Bahn {G.CourseNo + 1} von {G.CourseCount}", 171, 50, 26, Pal.Soft, Align.Center);
            p.Title(G.CourseName, 171, 92, 36, Color.white, Align.Center, 0, null, 280);
            if (Me >= 0)
                p.Text(G.States[Me] == 2
                        ? "Im Loch: " + Fmt(G.LastTime[Me])
                        : $"{G.Strokes[Me]} {(G.Strokes[Me] == 1 ? "Schlag" : "Schläge")} · +{G.Strokes[Me] * 2} s",
                    171, 140, 25, Pal.Yellow, Align.Center);
            foreach (int s in Game.Setup.Slots)
                if (!IsMe(s) && G.States[s] == 1)
                {
                    var q = W.ToScreen(_pos[s]);
                    p.Text(Name(s), q.x, q.y - 24, 17, Color.white.A(.85f), Align.Center, null, 3.5f, Conv.Mix(ColorOf(s), Pal.Ink, .7f));
                }

            if (!G.Pause) Timer(p, (G.CourseEnd - Tick) * Proto.Dt);
            if (Tick < G.CourseStart && G.CourseNo > 0)
                p.Title(G.CourseName, p.W / 2 + 150, 480, 110 * Ease.OutBack((T - _courseAt) / .4f), Pal.Yellow);
            if (Me < 0)
            {
                Hint(p, "Du bist nächste Runde dabei.", 1, Pal.Soft);
                return;
            }

            if (G.Pause)
            {
                int n = Mathf.Min(10, Game.Setup.Count);
                var l = new List<int>(Game.Setup.Slots);
                l.Sort((a, b) => Shown(G.LastTime[a]).CompareTo(Shown(G.LastTime[b])));
                float k = Ease.OutBack((T - _endAt) / .4f), x = p.W / 2 + 150;
                p.Push();
                p.ScaleAt(x, 540, k);
                float h = 150 + n * 58;
                p.Card(x - 330, 540 - h / 2, 660, h, Pal.Panel.A(.96f));
                p.Title("Bahn " + (G.CourseNo + 1) + " geschafft", x, 540 - h / 2 + 56, 46, Pal.Yellow);
                for (int i = 0; i < n; i++)
                {
                    int s = l[i];
                    float y = 540 - h / 2 + 128 + i * 58;
                    bool me = IsMe(s);
                    p.Rect(x - 300, y - 24, 600, 50, me ? Pal.Yellow : Color.white.A(.07f), 14);
                    p.Text((i + 1).ToString(), x - 268, y, 28, me ? Pal.Ink : Pal.Place(i + 1), Align.Center, Typeface.Title);
                    Ui.Face(Look(s), x - 216, y, 21, false);
                    p.Text(Name(s), x - 184, y, 27, me ? Pal.Ink : Color.white, Align.Left, null, 0, null, 0, 260);
                    p.Text(G.LastTime[s] < 0 ? "nicht im Loch" : Fmt(G.LastTime[s]), x + 276, y, 26,
                        me ? Pal.Ink : G.LastTime[s] < 0 ? Pal.Orange : Pal.Yellow, Align.Right);
                }
                p.Pop();
            }
            else if (G.States[Me] == 2) Hint(p, "Eingelocht! Die anderen krümeln noch.", 1, Pal.Lime);
            else if (Ready && G.Strokes[Me] == 0 && _power <= 0)
                Hint(p,
                    In.Pad ? "Zielen mit dem Stick, A halten und loslassen." : "Maus drücken, nach hinten ziehen, loslassen. Rechtsklick bricht ab.");
            if (_power > .02f)
            {
                var q = W.ToScreen(_pos[Me]);
                p.Bar(q.x - 50, q.y + 30, 100, 14, _power, Conv.Mix(Pal.Lime, Pal.Red, _power), Pal.Night.A(.75f));
            }
        }

        private static float Shown(float t) => t < 0 ? 1000 - t : t;
        private static string Fmt(float t) => Mathf.Abs(t).ToString("0.0").Replace('.', ',') + " s";
    }
}
