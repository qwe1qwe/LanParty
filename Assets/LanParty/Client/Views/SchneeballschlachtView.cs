using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Schneeballschlacht aus der Ego-Perspektive.</summary>
    public sealed class SchneeballschlachtView : WalkView
    {
        private Schneeballschlacht G => (Schneeballschlacht)Game;

        private static Mesh _hill, _snowBody, _flake;
        private Mesh _arena;
        private float _yaw, _pitch;
        private bool _aimed;
        private int _cool;
        private float _throwAt = -9, _hurtAt = -9, _markAt = -9, _bob;
        private bool _headshot;
        private float _formShow;
        private readonly Vector3[] _flakes = new Vector3[260];

        private sealed class Shot
        {
            public Schneeballschlacht.Ball B;
            public int At;
            public bool Local;
            public int Tag;
            public float Since;
        }

        private readonly List<Shot> _shots = new List<Shot>();

        private static readonly Mood Winter = new Mood
        {
            SkyTop = 0x3D8CE8, SkyMid = 0xC4E4FF, SkyLow = 0xDCEBFF, Sun = 0xFFEFD6, AmbTop = 0xAFCBFF, AmbLow = 0x93A0DC,
            Fog = 0xD3E7FF,
            FogDensity = .012f, FogStart = 26, SunPower = 1.02f, AmbPower = .55f, Clouds = .6f, Bloom = .3f, Rim = 0xFFFFFF,
            SunDir = new Vector3(-.7f, -.75f, .4f)
        };

        public override Mood Mood => Winter;
        public override string Music => "winter";
        public override bool LockCursor => Me >= 0;
        protected override Color Dust => Color.white;

        private static void Prepare()
        {
            if (_hill != null) return;
            var k = new MeshKit();
            var r = new Rng(21);
            for (int i = 0; i < 22; i++)
            {
                float a = i * .2856f, d = r.Range(92f, 120f), h = r.Range(16f, 34f);
                k.Paint(0xF4F8FF).At(Mathf.Cos(a) * d, -6, Mathf.Sin(a) * d).Ellipsoid(r.Range(24f, 36f), h, r.Range(20f, 30f), 14, 9);
            }
            for (int i = 0; i < 70; i++)
            {
                float a = r.Range(0f, 6.28f), d = r.Range(48f, 80f);
                k.At(Mathf.Cos(a) * d, -.4f, Mathf.Sin(a) * d);
                Props.Tree(k, r.Range(1.8f, 3.4f), true, i % 2 == 0 ? 0x2E7F5A : 0x3A9468);
            }
            k.Paint(0xFAFCFF).At(0, -.6f, 0).Cyl(130, 130, .55f, 48, .1f);
            _hill = k.Build("Winterlandschaft");
            k = new MeshKit();
            k.Paint(0xFFFFFF).Move(0, .5f, 0).Sphere(.62f, 16, 11);
            k.Paint(0x1B1530);
            for (int i = 0; i < 3; i++)
                k.Home().Move(0, .42f + i * .2f, .6f - Mathf.Abs(i - 1) * .04f).Sphere(.05f, 7, 5);
            _snowBody = k.Build("Eingefroren");
            _flake = new MeshKit().Paint(0xFFFFFF).Sphere(1, 6, 4).Build("Flocke");
        }

        public override void Begin()
        {
            base.Begin();
            Prepare();
            float X = G.World.HalfX, Z = G.World.HalfZ;
            var k = new MeshKit();
            var r = new Rng(Game.Setup.Seed ^ 5);
            k.Paint(0xF6FAFF).At(0, -.25f, 0).Box(2 * X + 6, .5f, 2 * Z + 6, .1f);
            for (int i = 0; i < 70; i++)
                k.Paint(i % 2 == 0 ? 0xE9F1FF : 0xFFFFFF).At(r.Range(-X, X), -.02f, r.Range(-Z, Z))
                    .Ellipsoid(r.Range(.6f, 2.2f), .07f, r.Range(.5f, 1.6f), 12, 5);

            // Schneewall als Arenagrenze
            foreach (int s in new[] { -1, 1 })
            {
                for (float x = -X - .8f; x <= X + .8f; x += 1.5f)
                    k.Paint(0xE8F0FF).At(x, r.Range(.35f, .7f), s * (Z + .75f)).Ellipsoid(1.1f, r.Range(1f, 1.5f), .8f, 10, 7);
                for (float z = -Z - .8f; z <= Z + .8f; z += 1.5f)
                    k.Paint(0xE8F0FF).At(s * (X + .75f), r.Range(.35f, .7f), z).Ellipsoid(.8f, r.Range(1f, 1.5f), 1.1f, 10, 7);
            }
            foreach (var b in G.World.Items)
            {
                k.At(b.C.X, b.Y0, b.C.Y);
                switch (b.Kind)
                {
                    case Schneeballschlacht.KWallLow:
                    case Schneeballschlacht.KWallHigh:
                        {
                            float h = b.Y1 - b.Y0;
                            int rows = Mathf.RoundToInt(h / .5f);
                            bool alongX = b.H.X > b.H.Y;
                            float len = (alongX ? b.H.X : b.H.Y) * 2, dep = (alongX ? b.H.Y : b.H.X) * 2;
                            if (!alongX) k.Rot(0, 90, 0);
                            int n = Mathf.Max(2, Mathf.RoundToInt(len / .85f));
                            for (int y = 0; y < rows; y++)
                                for (int i = 0; i < n + y % 2; i++)
                                {
                                    float w = len / n, x = -len / 2 + (i + .5f - y % 2 * .5f) * w, x0 = Mathf.Max(-len / 2, x - w / 2),
                                        x1 = Mathf.Min(len / 2, x + w / 2);
                                    if (x1 - x0 < .05f) continue;
                                    k.Paint((i * 7 + y * 3) % 4 == 0 ? 0xD5E6FF : 0xEAF3FF).Push().Move((x0 + x1) / 2, (y + .5f) * h / rows, 0)
                                        .Box(x1 - x0 - .03f, h / rows - .03f, dep, .09f, 2).Pop();
                                }
                            k.Paint(0xFFFFFF).Push().Move(0, h, 0).Box(len + .1f, .14f, dep + .12f, .07f, 2).Pop();
                            break;
                        }
                    case Schneeballschlacht.KTree: k.Rot(0, b.Spin * 60, 0); Props.Tree(k, 1.5f, true, 0x2E8F5A, .95f); break;
                    case Schneeballschlacht.KIgloo:
                        {
                            float R = b.H.X;
                            for (int y = 0; y < 5; y++)
                            {
                                float a0 = y * 17f * Mathf.Deg2Rad, a1 = (y + 1) * 17f * Mathf.Deg2Rad;
                                float rr = Mathf.Cos((a0 + a1) / 2) * R, yy = Mathf.Sin((a0 + a1) / 2) * 1.75f;
                                int n = Mathf.Max(5, 12 - y * 2);
                                for (int i = 0; i < n; i++)
                                    k.Paint((i + y) % 3 == 0 ? 0xCFE2FF : 0xEAF3FF).Push().Rot(0, (i + y % 2 * .5f) * 360f / n, 0).Move(0, yy, -rr)
                                        .Rot((a0 + a1) / 2 * Mathf.Rad2Deg, 0, 0).Box(rr * 6.1f / n, .52f, .3f, .08f, 2).Pop();
                            }
                            k.Paint(0xDCEAFF).Push().Move(0, .8f, 0).Ellipsoid(R * .9f, .95f, R * .9f, 18, 10).Pop();
                            k.Paint(0x24305E).Push().Move(0, .45f, -R - .03f).Ellipsoid(.5f, .62f, .12f, 14, 8).Pop();
                            break;
                        }
                    case Schneeballschlacht.KCrate:
                        Props.Crate(k, b.H.X * 2);
                        k.Paint(0xFFFFFF).Push().Move(0, .82f, 0).Box(b.H.X * 2.1f, .1f, b.H.X * 2.1f, .05f).Pop();
                        break;
                    case Schneeballschlacht.KSnowman: k.Rot(0, r.Range(0, 360), 0); Props.Snowman(k); break;
                }
            }
            _arena = k.Build("Schneearena");
            _aimed = false;
            for (int i = 0; i < _flakes.Length; i++)
                _flakes[i] = new Vector3(Random.Range(-14f, 14f), Random.Range(-4f, 10f), Random.Range(-14f, 14f));
            _shots.Clear();
        }

        public override void End() => Object.Destroy(_arena);

        public override void Read(ref InputFrame f)
        {
            if (!_aimed && WG.Mine.Active)
            {
                _yaw = WG.Mine.Current.Yaw;
                _pitch = 0;
                _aimed = true;
            }
            f.SetAim(_yaw, _pitch);
            if (G.IAmFrozen)
            {
                f.SetMove(V2.Zero);
                return;
            }

            var m = In.Move;
            var fwd = V2.FromHeading(_yaw);
            var right = new V2(fwd.Y, -fwd.X);
            bool form = (In.D || G.MyAmmo == 0) && G.MyAmmo < Schneeballschlacht.MaxAmmo && !In.C;
            f.SetMove((right * m.X + fwd * m.Y) * (form ? .55f : 1));
            f.Set(InputFrame.A, In.A);
            f.Set(InputFrame.B, In.B);
            f.Set(InputFrame.C, In.C);
            f.Set(InputFrame.D, In.D);
        }

        public override void Predict(in InputFrame f)
        {
            base.Predict(f);
            if (_cool > 0) _cool--;
            int open = 0;
            foreach (var s in _shots)
                if (s.Local && T - s.Since < .5f) open++;
            if (!f.Has(InputFrame.C) || _cool > 0 || G.MyAmmo - open <= 0 || !WG.Mine.Active || Tick < 1) return;

            // Eigener Wurf fliegt sofort; der Ball des Servers ersetzt ihn, sobald er da ist.
            _cool = Schneeballschlacht.Cooldown;
            _throwAt = T;
            var feet = WG.Mine.Current.Pos;
            _shots.Add(new Shot
            {
                Local = true,
                Tag = f.Seq & 255,
                Since = T,
                At = Mathf.FloorToInt(Tick),
                B = new Schneeballschlacht.Ball
                {
                    Id = 0, Owner = Me, Pos = Schneeballschlacht.Muzzle(feet, f.Yaw),
                    Vel = Schneeballschlacht.BallVel(feet, f.Yaw, f.Pitch),
                    Born = Mathf.FloorToInt(Tick)
                }
            });
            Sound.Play("throw", .7f);
        }

        public override void Frame()
        {
            if ((Live || S.Phase == Phase.Countdown) && LockCursor)
            {
                if (S.Phase == Phase.Countdown && !_aimed && WG.Mine.Active)
                {
                    _yaw = WG.Mine.Current.Yaw;
                    _aimed = true;
                }
                float slow = G.IAmFrozen ? .35f : 1;
                _yaw = Mx.Wrap(_yaw + In.Look.x * Mathf.Deg2Rad * slow);
                _pitch = Mathf.Clamp(_pitch + In.Look.y * Mathf.Deg2Rad * slow, -1.3f, 1.3f);
            }
            UpdatePoses();
            Gfx.Static(_hill, null, null, false);
            Gfx.Static(_arena);
            FlyBalls();
            W.Fov = 74;
            if (Me >= 0 && Visible(Me))
            {
                float sp = new Vector2(ShownVel[Me].x, ShownVel[Me].z).magnitude;
                bool g = (Poses[Me].Flags & Body.Ground) != 0;
                _bob += Dt * sp * 1.5f * (g ? 1 : 0);
                var eye = Shown[Me] + new Vector3(0, Schneeballschlacht.Eye + Mathf.Abs(Mathf.Sin(_bob)) * .05f * Mathf.Clamp01(sp / 5), 0);
                float hurt = Mathf.Clamp01(1 - (T - _hurtAt) / .35f);
                W.Set(eye,
                    Quaternion.Euler(-_pitch * Mathf.Rad2Deg - hurt * 4, _yaw * Mathf.Rad2Deg, Mathf.Sin(_bob) * .5f + hurt * 5
                            + (In.Move.X * -1.2f)),
                    Dt);
                if (!G.IAmFrozen) Hands(eye);
            }
            else
            {
                float a = T * .12f;
                W.Aim(new Vector3(Mathf.Cos(a) * G.World.HalfX * .9f, 11, Mathf.Sin(a) * G.World.HalfZ * .9f), new Vector3(0, .5f, 0), Dt, 3);
            }

            DrawActors();
            var cam = W.Cam.transform.position;
            for (int i = 0; i < _flakes.Length; i++)
            {
                var f = _flakes[i];
                f += new Vector3(Mathf.Sin(T * .8f + i) * .4f, -1.5f - i % 5 * .22f, .5f) * Dt;
                f.x = Mathf.Repeat(f.x - cam.x + 14, 28) - 14 + cam.x;
                f.y = Mathf.Repeat(f.y - cam.y + 4, 13) - 4 + cam.y;
                f.z = Mathf.Repeat(f.z - cam.z + 14, 28) - 14 + cam.z;
                _flakes[i] = f;
                if (f.y > .05f) Gfx.Draw(_flake, f, 0, .022f + i % 4 * .006f, Color.white.A(0), .35f, 0, false);
            }
        }

        protected override void Tweak(int s, ref ActorPose a)
        {
            var q = Poses[s];
            if (IsMe(s))
            {
                a.Alpha = 0;
                a.Pos = new Vector3(0, -500, 0);
                return;
            }
            bool frozen = (q.Flags & Schneeballschlacht.FlagFrozen) != 0;
            if ((q.Flags & Schneeballschlacht.FlagShield) != 0) a.Flash = .25f + .25f * Mathf.Sin(T * 16);
            if ((q.Flags & Schneeballschlacht.FlagReload) != 0) a.Sneak = .8f;
            if ((q.Flags & Schneeballschlacht.FlagThrow) != 0) a.Reach = 1;
            else if (!frozen && (q.Flags & Schneeballschlacht.FlagReload) == 0)
                Gfx.Draw(Gfx.LowBall, a.Pos + Quaternion.Euler(0, a.Yaw, 0) * new Vector3(.62f, .62f, .12f), 0, .13f, Color.white.A(0));

            if (frozen)
            {
                a.NoFeet = true;
                a.Speed = 0;
                a.Flash = .55f;
                a.Pos += Vector3.up * .3f + new Vector3(Mathf.Sin(T * 40 + s) * .015f, 0, 0);
                a.Scale = .92f;
                a.Stun = 0;
                a.Edge = Conv.Hex(0x6FA8FF);
                Gfx.Draw(_snowBody, a.Pos - Vector3.up * .3f, a.Yaw, 1, Color.white.A(0));
            }
        }

        private void Hands(Vector3 eye)
        {
            var c = W.Cam.transform;
            var col = ColorOf(Me);
            float t = T - _throwAt, sw = t < .28f ? Mathf.Sin(Mathf.Clamp01(t / .28f) * Mathf.PI) : 0;
            bool form = G.MyForm > 0;
            _formShow = Mathf.Lerp(_formShow, form ? 1 : 0, 1 - Mathf.Exp(-12 * Dt));
            float b = Mathf.Sin(_bob * 1) * .012f;
            Vector3 L(float x, float y, float z) => c.position + c.rotation * new Vector3(x, y, z);
            float press = Mathf.Sin(T * 22) * .012f * _formShow;
            var right = new Vector3(Mathf.Lerp(.34f, .1f, _formShow) - sw * .16f + press, -.27f + Mathf.Abs(b) + sw * .16f - _formShow * .02f,
                .52f + sw * .3f);
            var left = new Vector3(Mathf.Lerp(-.46f, -.1f, _formShow) - press, Mathf.Lerp(-.42f, -.29f, _formShow) - Mathf.Abs(b), .52f);
            void Hand(Vector3 p)
            {
                var m = Matrix4x4.TRS(L(p.x, p.y, p.z), c.rotation, Vector3.one * .46f);
                Gfx.Draw(AvatarKit.Hand, m, col, 0, 0, false);
                if (Settings.Outlines) Gfx.Outline(AvatarKit.Hand, m, Actors.Ink, -.4f);
            }

            Hand(right);
            Hand(left);
            bool ball = G.MyAmmo > 0 && t > .3f || form;
            if (ball)
            {
                float r = form ? .03f + .035f * G.MyForm : .066f;
                var p = form ? (left + right) / 2 + new Vector3(0, .055f, 0) : right + new Vector3(-.01f, .078f, .02f);
                Gfx.Draw(Gfx.BallMesh, L(p.x, p.y, p.z), 0, r, Color.white.A(0), .05f, 0, false);
            }
        }

        private void FlyBalls()
        {
            int now = Mathf.FloorToInt(Tick);
            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                var s = _shots[i];
                bool gone = false;
                V3 n = V3.Up;
                int guard = 0;
                while (s.At < now && guard++ < 90)
                {
                    s.At++;
                    if (G.Fly(ref s.B, out n))
                    {
                        gone = true;
                        break;
                    }
                }

                if (!s.Local && !G.Balls.Exists(b => b.Id == s.B.Id))
                {
                    _shots.RemoveAt(i);
                    continue;
                }
                if (s.Local && T - s.Since > .6f)
                {
                    _shots.RemoveAt(i);
                    continue;
                }

                if (gone)
                {
                    G.Balls.RemoveAll(b => b.Id == s.B.Id && !s.Local);
                    Splat(s.B.Pos.U(), n.U());
                    _shots.RemoveAt(i);
                    continue;
                }
                Gfx.Draw(Gfx.LowBall, s.B.Pos.U(), T * 500, .13f, Color.white.A(0), .05f);
                if (Random.value < Dt * 30) Fx.Puff(s.B.Pos.U(), Color.white, 1, .3f, .07f, .3f);
            }
        }

        private void Splat(Vector3 p, Vector3 n)
        {
            Sound.At("splat", p, .45f, 1.3f, 22);
            Fx.Puff(p + n * .1f, Color.white, 7, 1.8f, .15f, .4f);
            Fx.Drops(p + n * .1f, Color.white, 6, 3, .06f, 0);
        }

        protected override void OnCue(in Cue c)
        {
            switch (c.Type)
            {
                case Schneeballschlacht.CueThrow:
                    {
                        int id = c.Other;
                        var b = G.Balls.Find(q => q.Id == id);
                        if (b.Owner != c.Slot) break;
                        if (IsMe(c.Slot))
                        {
                            int tag = (int)c.Value;
                            var mine = _shots.Find(q => q.Local && q.Tag == tag);
                            if (mine != null)
                            {
                                mine.Local = false;
                                mine.B.Id = b.Id;
                                break;
                            }
                        }
                        else Sound.At("throw", b.Pos.U(), .35f, 1, 20);
                        _shots.Add(new Shot { B = b, At = b.Born });
                        break;
                    }
                case Schneeballschlacht.CueHit:
                    {
                        var p = c.Pos.U();
                        bool head = c.Value > 0;
                        Sound.At("snowhit", p, IsMe(c.Slot) || IsMe(c.Other) ? 1 : .4f);
                        if (!IsMe(c.Other))
                        {
                            Fx.Puff(p, Color.white, 12, 3, .22f, .5f);
                            Fx.Drops(p, Color.white, 12, 4, .08f, 0);
                        }
                        if (IsMe(c.Slot))
                        {
                            _markAt = T;
                            _headshot = head;
                            Sound.Play("points", .5f, head ? 1.3f : 1);
                            Fx.Text(p + Vector3.up * .3f, head ? "Kopftreffer! +2" : "+1", head ? Pal.Gold : Pal.Lime, head ? 46 : 38);
                        }
                        if (IsMe(c.Other))
                        {
                            _hurtAt = T;
                            W.Shake(.5f);
                            Sound.Play("hurt", .6f);
                        }
                        break;
                    }
                case Schneeballschlacht.CueFreeze:
                    {
                        var p = c.Pos.U() + Vector3.up;
                        Sound.At("freeze", p, IsMe(c.Slot) || IsMe(c.Other) ? 1 : .5f);
                        Fx.Puff(p, Conv.Hex(0xDDF0FF), 14, 3, .35f, .7f);
                        Fx.Stars(p, Conv.Hex(0xA8E0FF), 8);
                        Feed($"{Name(c.Slot)} friert {Name(c.Other)} ein", ColorOf(c.Slot));
                        if (IsMe(c.Other)) Banner("Eingefroren!", Conv.Hex(0x9FE0FF));
                        else if (IsMe(c.Slot)) Banner("Schneemann gebaut! +2", Pal.Lime, 70);
                        break;
                    }
                case Schneeballschlacht.CueThaw:
                    Sound.At("thaw", c.Pos.U(), IsMe(c.Slot) ? .9f : .4f);
                    if (IsMe(c.Slot))
                    {
                        _aimed = false;
                    }
                    break;
                default: base.OnCue(c); break;
            }
        }

        public override void Hud(Painter p)
        {
            foreach (int s in Game.Setup.Slots)
                if (!IsMe(s) && Visible(s) && Player(s) != null)
                {
                    var h = Shown[s] + Vector3.up * 2f;
                    var eye = W.Cam.transform.position;
                    if ((h - eye).sqrMagnitude < 900 && G.World.Clear(eye.Core(), (Shown[s] + Vector3.up).Core()))
                        Tag(p, s, h, 1, null, 30);
                }
            Timer(p, Schneeballschlacht.Duration - Seconds);
            Ranking(p, s => new RankRow { Key = G.Points[s], Text = G.Points[s] + " P." }, 8);
            if (Me < 0)
            {
                Hint(p, "Du bist nächste Runde dabei.", 1, Pal.Soft);
                return;
            }

            float cx = p.W / 2, cy = 540;
            float mk = T - _markAt;
            if (!G.IAmFrozen)
            {
                p.Circle(cx, cy, 6, Pal.Ink.A(.6f));
                p.Circle(cx, cy, 4, Color.white);
                p.Ring(cx, cy, 22, 5, Pal.Ink.A(.35f));
                p.Ring(cx, cy, 21, 2.5f, Color.white.A(.85f));
                if (G.MyForm > 0)
                {
                    p.Arc(cx, cy, 34, 8, 0, 360, Pal.Night.A(.5f));
                    p.Arc(cx, cy, 34, 8, 0, 360 * G.MyForm, Pal.Cyan);
                }
            }
            if (mk < .3f)
            {
                var c = _headshot ? Pal.Gold : Color.white;
                for (int i = 0; i < 4; i++)
                {
                    float a = (45 + i * 90) * Mathf.Deg2Rad, r = 16 + mk * 60;
                    p.Line(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, cx + Mathf.Cos(a) * (r + 18), cy + Mathf.Sin(a) * (r + 18), 7, c);
                }
            }

            // Wärme (Herzen), Vorrat und Frostrand
            Hearts(p, cx, 1010, G.IAmFrozen ? 0 : G.Warmth[Me], Schneeballschlacht.MaxWarmth);
            for (int i = 0; i < Schneeballschlacht.MaxAmmo; i++)
            {
                float x = p.W - 70 - i * 66, y = 1000;
                p.Circle(x, y + 3, 27, Pal.Ink.A(.6f));
                bool on = i < G.MyAmmo;
                p.Circle(x, y, 24, on ? Color.white : Pal.PanelLite.A(.6f));
                if (on) p.Circle(x + 5, y + 6, 15, Conv.Hex(0xD5E3FF));
            }
            p.Text(G.MyAmmo == 0 ? "Forme neue Bälle!" : "R: Bälle formen", p.W - 170, 950, 24, G.MyAmmo == 0 ? Pal.Orange : Color.white,
                Align.Center, null, 5);
            float fr = G.IAmFrozen ? 1 : Mathf.Clamp01(1 - (T - _hurtAt) / 1.2f) * .8f + (3 - G.Warmth[Me]) * .12f;
            if (fr > .01f)
            {
                var c = Conv.Hex(0xE6F4FF);
                float d = 260;
                p.RectV(0, 0, p.W, d, c.A(fr * .85f), c.A(0));
                p.RectV(0, 1080 - d, p.W, d, c.A(0), c.A(fr * .85f));
                for (int i = 0; i < 16; i++)
                {
                    float a = fr * .8f;
                    float x = i % 2 == 0 ? 0 : p.W, y = i * 72;
                    float s = i % 2 == 0 ? 1 : -1;
                    p.Tri(x, y - 60, x, y + 60, x + s * (110 + i * 53 % 120) * fr, y + 20, c.A(a * .75f));
                }
            }
            if (G.IAmFrozen) Hint(p, "Eingefroren – gleich taust du woanders wieder auf …", 1, Conv.Hex(0x9FE0FF));
        }
    }
}
