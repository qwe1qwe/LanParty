using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Freier Fall mit Blick nach unten; am Schirm schwenkt die Kamera nach hinten.</summary>
    public sealed class SturzflugView : GameView
    {
        private Sturzflug G => (Sturzflug)Game;

        private static Mesh _land, _ring, _balloonA, _balloonB, _bird, _chute, _cloud;
        private readonly Vector3[] _pos = new Vector3[32], _vel = new Vector3[32];
        private readonly byte[] _fl = new byte[32];
        private readonly float[] _open = new float[32];
        private float _chuteView, _fov = 62, _landAt = -9;
        private int _landPts;
        private bool _landOk;
        private float _openAlt;
        private readonly Vector3[] _streak = new Vector3[70];
        private float _ringAt = -9;
        private int _ringRow;

        private static readonly Mood Sky = new Mood
        {
            SkyTop = 0x2F7FE6, SkyMid = 0xBFE6FF, SkyLow = 0x9CCBEE, Sun = 0xFFF6E0, AmbTop = 0xBFD8FF, AmbLow = 0x7F9A78,
            Fog = 0xA8D6F8,
            FogDensity = .0008f, FogStart = 120, FogMax = .45f, SunPower = .92f, AmbPower = .5f, Bloom = .32f,
            SunDir = new Vector3(-.45f, -1, .3f),
            ShadowStrength = 0
        };

        public override Mood Mood => Sky;
        public override string Music => "action";

        private static void Prepare()
        {
            if (_land != null) return;
            var k = new MeshKit();
            var r = new Rng(404);
            int[] f = { 0x7CC65A, 0x92D266, 0x68B44C, 0xD8C860, 0xB8D868, 0xE6B85A, 0x5EA84A };
            const float C = 34;
            k.Paint(0x86C862).Home().Floor(0, 0, 4000, 4000, -1.5f);
            for (int x = -26; x <= 26; x++)
                for (int z = -26; z <= 26; z++)
                {
                    float cx = x * C, cz = z * C;
                    if ((x * x + z * z) * C * C > 860 * 860) continue;
                    int c = f[r.Range(0, f.Length)];
                    k.Paint(c).Home().Floor(cx, cz, C / 2, C / 2, 0);
                    if (r.Chance(.45f))
                        for (int i = 0; i < 5; i++)
                        {
                            bool ax = (x + z) % 2 == 0;
                            k.Paint(Conv.Mix(Conv.Hex(c), Color.black, .09f));
                            if (ax) k.Floor(cx + (i - 2) * 6.6f, cz, 1.3f, C / 2, .05f);
                            else k.Floor(cx, cz + (i - 2) * 6.6f, C / 2, 1.3f, .05f);
                        }
                }

            for (int i = 0; i < 46; i++)
            {
                float z0 = -780 + i * 34, x0 = Mathf.Sin(i * .33f) * 90 + 130, x1 = Mathf.Sin((i + 1) * .33f) * 90 + 130;
                k.Paint(0x4FB4E8).Home()
                    .Quad(new Vector3(x0 - 13, .12f, z0), new Vector3(x1 - 13, .12f, z0 + 34), new Vector3(x1 + 13, .12f, z0 + 34),
                        new Vector3(x0 + 13, .12f, z0));
            }
            k.Paint(0x8A8498).Home().Floor(-62, 0, 4, 800, .14f);
            for (int i = -24; i < 24; i++) k.Paint(0xFFFFFF).Floor(-62, i * 32, .35f, 6, .18f);
            k.Paint(0x8A8498).Floor(0, 96, 800, 4, .13f);

            for (int i = 0; i < 260; i++)
            {
                float a = r.Range(0f, 6.28f), d = 34 + 560 * Mathf.Sqrt(r.Float());
                float x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d;
                float rx = Mathf.Sin((z + 780) / 34 * .33f) * 90 + 130;
                if (Mathf.Abs(x - rx) < 22 || Mathf.Abs(x + 62) < 9 || Mathf.Abs(z - 96) < 9) continue;
                if (i % 4 == 0)
                {
                    int c = new[] { 0xE8604A, 0xF0A04A, 0x7A8AE0, 0xD05A8A }[i / 4 % 4];
                    k.Paint(0xFFF4E4).At(x, 2, z, i * 37).Box(7, 4, 6, .1f, 1);
                    k.Paint(c).At(x, 4.4f, z, i * 37).Rot(0, 0, 0).Box(7.8f, 1.2f, 6.8f, .5f, 1);
                    k.Paint(Conv.Mix(Conv.Hex(c), Color.white, .15f)).At(x, 5.2f, z, i * 37).Box(7.6f, .5f, 2.4f, .2f, 1);
                }
                else
                {
                    k.Paint(i % 3 == 0 ? 0x3F8F3E : 0x4FA548).At(x, 2, z).Sphere(r.Range(2.4f, 4.2f), 9, 6);
                }
            }
            int[] tc = { 0xFFFFFF, 0xFF4656, 0xFFFFFF, 0xFFD93B };
            float[] tr = { 9.5f, 7f, 4f, 1.6f };
            for (int i = 0; i < 4; i++) k.Paint(tc[i], 0, .1f).At(0, .2f + i * .05f, 0).Cyl(tr[i], tr[i], .05f, 40, 0);
            _land = k.Build("Landschaft");

            k = new MeshKit();
            k.Tinted().Torus(1, .085f, 44, 9);
            k.Paint(0xFFFFFF, 0, .3f);
            for (int i = 0; i < 8; i++) k.Home().Rot(0, i * 45, 0).Move(0, 0, 1).Sphere(.13f, 9, 6);
            _ring = k.Build("Flugring");
            k = new MeshKit();
            Props.Balloon(k, 0xFF5A6A, 0xFFF2DC);
            _balloonA = k.Build("Ballon rot");
            k = new MeshKit();
            Props.Balloon(k, 0x4FA8FF, 0xFFE27A);
            _balloonB = k.Build("Ballon blau");
            k = new MeshKit();
            k.Paint(0x4A5670).Scale(.16f, .13f, .5f).Sphere(1, 9, 6);
            k.Paint(0xFFA02E).Home().Move(0, 0, .55f).Rot(90, 0, 0).Cone(.06f, .2f, 6);
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0x5A6888).Home()
                    .Quad(new Vector3(0, .05f, .25f), new Vector3(s * .9f, .22f, .1f), new Vector3(s * .9f, .22f, -.12f),
                        new Vector3(0, .05f, -.18f));
                k.Quad(new Vector3(0, .05f, -.18f), new Vector3(s * .9f, .22f, -.12f), new Vector3(s * .9f, .22f, .1f), new Vector3(0, .05f, .25f));
            }
            _bird = k.Build("Vogel");

            k = new MeshKit();
            for (int i = 0; i < 12; i++)
            {
                float a0 = i * 30 * Mathf.Deg2Rad, a1 = (i + 1) * 30 * Mathf.Deg2Rad;
                if (i % 2 == 0) k.Tinted();
                else k.Paint(0xFFFFFF);
                for (int j = 0; j < 5; j++)
                {
                    float t0 = j * 15 * Mathf.Deg2Rad, t1 = (j + 1) * 15 * Mathf.Deg2Rad;
                    Vector3 P(float a, float t) => new Vector3(Mathf.Cos(a) * Mathf.Sin(t) * 2.4f, Mathf.Cos(t) * 1.7f,
                            Mathf.Sin(a) * Mathf.Sin(t) * 2.4f);
                    k.Home().Quad(P(a1, t1), P(a0, t1), P(a0, t0), P(a1, t0));
                    k.Quad(P(a0, t1), P(a1, t1), P(a1, t0), P(a0, t0));
                }
            }
            k.Paint(0xF4F0FF);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60 * Mathf.Deg2Rad;
                k.Home().Tube(new[]
                {
                    new Vector3(Mathf.Cos(a) * 2.32f, .44f, Mathf.Sin(a) * 2.32f),
                    new Vector3(Mathf.Cos(a) * .2f, -2.4f, Mathf.Sin(a) * .2f)
                }, .025f, 5, false);
            }
            _chute = k.Build("Fallschirm");
            k = new MeshKit();
            Props.Cloud(k, 1, 0xFFFFFF, .3f);
            _cloud = k.Build("Wolke");
        }

        public override void Begin()
        {
            Prepare();
            for (int i = 0; i < _streak.Length; i++)
                _streak[i] = new Vector3(Random.Range(-15f, 15f), Random.Range(-30f, 12f), Random.Range(-12f, 12f));
            _chuteView = 0;
        }

        public override void Read(ref InputFrame f)
        {
            f.SetMove(In.Move);
            f.Set(InputFrame.A, In.A);
            f.Set(InputFrame.B, In.B);
        }

        public override void Predict(in InputFrame f)
        {
            if (!G.Pause && Tick >= G.JumpStart) G.Mine.Step(f);
        }

        public override void Frame()
        {
            G.Mine.Relax(Dt);
            foreach (int s in Game.Setup.Slots)
            {
                if (IsMe(s) && G.Mine.Active)
                {
                    var c = G.Mine.Current;
                    var v = G.Mine.View(Alpha);
                    _pos[s] = new Vector3(v.X, v.Y, v.Z);
                    _vel[s] = new Vector3(c.Vel.X, -c.Fall, c.Vel.Y);
                    _fl[s] = (byte)(c.Mode | (c.Dizzy > 0 ? 4 : 0) | (c.Fall > Sturzflug.FallSpeed + 6 ? 8 : 0));
                }
                else
                {
                    var q = G.Tracks[s].Sample(RTick);
                    if (!q.Valid)
                    {
                        var f0 = G.F[s];
                        _pos[s] = new Vector3(f0.Pos.X, Sturzflug.StartAlt, f0.Pos.Y);
                        continue;
                    }
                    _pos[s] = q.Pos.U();
                    _vel[s] = q.Vel.U();
                    _fl[s] = q.Flags;
                }
            }

            int tgt = Me >= 0 ? Me : Leader();
            var me = _pos[tgt];
            int mode = _fl[tgt] & 3;
            bool chute = mode >= 1;
            _chuteView = Mathf.Lerp(_chuteView, chute ? 1 : 0, 1 - Mathf.Exp(-3.2f * Dt));
            float fall = Mathf.Abs(_vel[tgt].y);
            bool wait = Tick < G.JumpStart;
            float cy = me.y;
            Gfx.Static(_land, null, null, false);

            float time = Tick * Proto.Dt;
            for (int i = 0; i < G.Rings.Length; i++)
            {
                var r = G.Rings[i];
                float d = cy - r.Alt;
                if (d < -14 || d > 330) continue;
                float near = Mathf.Clamp01(1 - d / 330);
                var c = r.Gold ? Pal.Gold : r.Taken > 0 ? Conv.Hex(0x7FB8E8) : Conv.Hex(0xFF5FA8);
                float pulse = r.Gold ? .5f + .3f * Mathf.Sin(T * 8) : .25f;
                Gfx.Draw(_ring, new Vector3(r.C.X, r.Alt, r.C.Y), Quaternion.Euler(0, T * 50 + i * 20, 0), new Vector3(r.R, r.R, r.R), c,
                    pulse + near * .3f, 0, false);
                if (r.Gold)
                    Gfx.Draw(Gfx.StarMesh, new Vector3(r.C.X, r.Alt, r.C.Y), Quaternion.Euler(90, T * 120, 0), Vector3.one * .7f, Pal.Gold, .8f, 0,
                        false);
            }
            // Peilung: Punkt, an dem man die nächste Ringebene durchfliegen würde
            if (!wait && mode == 0)
            {
                float next = -1;
                foreach (var r in G.Rings)
                    if (r.Alt < cy - 1.5f && r.Alt > next) next = r.Alt;
                if (next > 0 && cy - next < 60)
                {
                    float drop = (cy - next) / Mathf.Max(20, fall);
                    var at = new Vector3(me.x + _vel[tgt].x * drop * .25f, next, me.z + _vel[tgt].z * drop * .25f);
                    Gfx.Decal(at, 2.6f, 2.6f, Color.white.A(.95f), Gfx.Shape.Ring, 0, true, .12f, 1.6f);
                    Gfx.Decal(at, .7f, .7f, Color.white.A(.95f), Gfx.Shape.Disc, 0, true, .1f, 1.6f);
                }
            }
            for (int i = 0; i < G.Drifters.Length; i++)
            {
                var d = G.Drifters[i];
                float dy = cy - d.Alt;
                if (dy < -40 || dy > 420) continue;
                var p2 = Sturzflug.DrifterPos(d, time);
                var p = new Vector3(p2.X, d.Alt, p2.Y);
                if (d.Kind == 0)
                    Gfx.Draw(i % 2 == 0 ? _balloonA : _balloonB, p, Quaternion.Euler(Mathf.Sin(T + i) * 5, i * 60 + T * 9, 0), Vector3.one * d.R,
                        Color.white.A(0), 0, 0, false);
                else if (d.Kind == 1)
                {
                    float an = time * .8f + d.Sway;
                    for (int b = 0; b < 7; b++)
                    {
                        var o = new Vector3((b - 3) * .85f, Mathf.Sin(T * 5 + b) * .2f, -Mathf.Abs(b - 3) * .75f);
                        var q = Quaternion.Euler(0, -an * Mathf.Rad2Deg, 0);
                        float flap = Mathf.Sin(T * 13 + b * 1.3f);
                        Gfx.Draw(_bird, p + q * o * (d.R / 3f), q * Quaternion.Euler(0, 0, flap * 14), Vector3.one * (d.R / 2.4f), Color.white.A(0),
                            0, 0, false);
                    }
                }
                else
                    Gfx.Draw(_cloud, p, Quaternion.Euler(0, i * 40, 0), new Vector3(d.R * .55f, d.R * .4f, d.R * .55f), Color.white.A(0), 0, 0, false,
                        Mat.Alpha, Mathf.Clamp01(.62f * Mathf.Clamp01(Mathf.Abs(dy) / 24)));
            }
            foreach (int s in Game.Setup.Slots)
                if (Player(s) != null) Jumper(s, wait);
            // Zielkreis markieren
            float tp = Mathf.Repeat(T * .8f, 1);
            Gfx.Decal(new Vector3(0, .5f, 0), 20 + tp * 30, 20 + tp * 30, Pal.Yellow.A((1 - tp) * .8f), Gfx.Shape.Ring, 0, true, .06f, 1.4f);

            Vector3 lead = new Vector3(_vel[tgt].x, 0, _vel[tgt].z) * .05f;
            var offA = new Vector3(0, 12f, -3.6f);
            var offB = new Vector3(0, 7.5f, -13f);
            var cam = me + Vector3.Lerp(offA, offB, _chuteView) - lead;
            var look = me + Vector3.Lerp(new Vector3(0, -7, .4f), new Vector3(0, .6f, 3), _chuteView);
            if (cam.y < 2.2f) cam.y = 2.2f;
            _fov = Mathf.Lerp(_fov, wait ? 56 : 62 + Mathf.Clamp(fall - 38, 0, 22) * .55f, 1 - Mathf.Exp(-4 * Dt));
            W.Fov = _fov;
            var up = Vector3.Slerp(Vector3.forward, Vector3.up, Mathf.Clamp01(_chuteView * 1.2f));
            W.Set(cam, Quaternion.LookRotation(look - cam, up), Dt);
            W.Cam.farClipPlane = 1700;

            if (!wait && mode == 0)
            {
                for (int i = 0; i < _streak.Length; i++)
                {
                    var q = _streak[i];
                    q.y += fall * Dt * 1.1f;
                    if (q.y > 13) q = new Vector3(Random.Range(-15f, 15f), -34, Random.Range(-12f, 12f));
                    _streak[i] = q;
                    if (new Vector2(q.x, q.z).sqrMagnitude < 9) continue;
                    Gfx.Rod(me + q, me + q + Vector3.up * (1 + fall * .05f), .018f, Color.white, .5f, false);
                }
                W.Shake(Mathf.Clamp01((fall - 40) / 90) * .12f);
            }
            if (!wait)
                Sound.Loop("wind_loop", mode == 0 ? .18f + fall / 58f * .42f : mode == 1 ? .12f : .03f, .7f + fall / 80f);
        }

        public override void End() => W.Cam.farClipPlane = 900;

        private int Leader()
        {
            int b = Game.Setup.Slots[0];
            foreach (int s in Game.Setup.Slots)
                if (G.Points[s] > G.Points[b]) b = s;
            return b;
        }

        private void Jumper(int s, bool wait)
        {
            var p = _pos[s];
            int mode = _fl[s] & 3;
            bool dizzy = (_fl[s] & 4) != 0, dive = (_fl[s] & 8) != 0, me = IsMe(s);
            if (!me && Mathf.Abs(p.y - W.Cam.transform.position.y) > 330) return;
            var a = ActorPose.At(p, 0);
            a.Scale = 1.15f;
            a.Blink = Mathf.Repeat(T + s, 3) < .1f;
            if (me) a.Edge = Conv.Hex(0xFFF3B0);
            _open[s] = Mathf.MoveTowards(_open[s], mode == 1 ? 1 : 0, Dt * (mode == 1 ? 3 : 5));

            if (mode == 0)
            {
                var tilt = new Vector3(_vel[s].x * .035f, 0, _vel[s].z * .035f);
                var rot = Quaternion.LookRotation(Vector3.down + tilt, Vector3.forward + new Vector3(_vel[s].x * .02f, 0, 0));
                if (dizzy) rot = Quaternion.AngleAxis(T * 540, Vector3.up) * rot;
                if (dive)
                    rot = Quaternion.LookRotation(Vector3.down + Vector3.forward * .1f, Vector3.forward) * Quaternion.Euler(-62, 0, 0);
                a.Rot = rot;
                a.Fall = dive ? 0 : 1;
                a.Swim = dive ? 0 : 1;
                a.Stun = dizzy ? 1 : 0;
                a.Pos += rot * new Vector3(0, -.75f, 0) + Vector3.up * Mathf.Sin(T * 7 + s) * .12f;
                Actors.Draw(Look(s), a, T);
            }
            else if (mode == 1)
            {
                float e = Ease.OutBack(_open[s]);
                float sway = Mathf.Sin(T * 1.7f + s) * 5;
                a.Rot = Quaternion.Euler(_vel[s].z * -1.5f, 0, sway - _vel[s].x * 1.5f);
                a.Air = true;
                a.Carry = 1;
                Actors.Draw(Look(s), a, T);
                Gfx.Draw(_chute, p + Vector3.up * 3.3f, a.Rot.Value, new Vector3(e, .4f + .6f * e, e), ColorOf(s), .08f, 0, false);
            }
            else
            {
                a.Pos.y = .25f;
                a.Yaw = 180;
                if (mode == 2) a.Cheer = 1;
                else
                {
                    a.Rot = Quaternion.Euler(90, s * 40, 0);
                    a.Stun = 1;
                    a.Pos.y = .4f;
                }
                Actors.Draw(Look(s), a, T);
            }
        }

        protected override void OnCue(in Cue c)
        {
            var p = c.Pos.U();
            bool me = IsMe(c.Slot);
            switch (c.Type)
            {
                case Sturzflug.CueRing:
                    {
                        bool gold = c.Other < G.Rings.Length && G.Rings[c.Other].Gold;
                        if (me)
                        {
                            _ringRow = T - _ringAt < 2.2f ? _ringRow + 1 : 0;
                            _ringAt = T;
                            Sound.Play(gold ? "goldring" : "ring", .8f, 1 + Mathf.Min(_ringRow, 8) * .06f, 0);
                            Fx.Flash(p, gold ? Pal.Gold : Pal.Pink, 12, .25f);
                            Fx.Text(_pos[Me] + Vector3.forward * 1.5f, "+" + (int)c.Value, gold ? Pal.Gold : Pal.Pink, 60);
                        }
                        else if (Mathf.Abs(p.y - W.Cam.transform.position.y) < 90) Sound.At("ring", p, .25f, 1, 60);
                        break;
                    }
                case Sturzflug.CueHit:
                    Sound.At("bump", p, me ? 1 : .3f, 1, 60);
                    if (me)
                    {
                        Sound.Play(c.Value == 1 ? "squawk" : "boing", .7f);
                        W.Shake(.8f);
                        Banner("Rums! −1", Pal.Red, 80);
                    }
                    Fx.Stars(p, Pal.Yellow, 8, 8, .3f);
                    break;
                case Sturzflug.CueOpen:
                    Sound.At("chute", p, me ? 1 : .35f, 1, 70);
                    if (me)
                    {
                        _openAlt = c.Value;
                        W.Shake(.4f);
                        Banner($"Offen bei {c.Value:0} m", Pal.Cyan, 76);
                    }
                    break;
                case Sturzflug.CueLand:
                    {
                        bool ok = c.Other == 1;
                        var g = new Vector3(c.Pos.X, .4f, c.Pos.Z);
                        Sound.At(ok ? "land" : "splatground", g, me ? 1 : .4f, 1, 70);
                        if (ok) Fx.Puff(g, Conv.Hex(0xE8F0C8), 10, 4, .4f);
                        else
                        {
                            Fx.Puff(g, Conv.Hex(0xB89A6A), 18, 7, .8f, 1);
                            Fx.Crumbs(g, Conv.Hex(0x8A6A42), 16, 9, .4f);
                        }
                        if (me)
                        {
                            _landAt = T;
                            _landPts = (int)c.Value;
                            _landOk = ok;
                            if (ok)
                            {
                                Sound.Play("yay", .6f);
                                Fx.Confetti(g + Vector3.up, 40, 7);
                            }
                            else W.Shake(1.2f);
                        }
                        break;
                    }
                case Sturzflug.CueJump:
                    _chuteView = 0;
                    Banner("Sprung " + ((int)c.Value + 1), Pal.Yellow);
                    W.Snap();
                    break;
            }
        }

        public override void Hud(Painter p)
        {
            foreach (int s in Game.Setup.Slots)
                if (!IsMe(s) && Mathf.Abs(_pos[s].y - W.Cam.transform.position.y) < 70)
                    Tag(p, s, _pos[s] + ((_fl[s] & 3) == 1 ? Vector3.up * 5.4f : Vector3.forward * 1.5f), .9f, null, 80);
            Ranking(p, s => new RankRow { Key = G.Points[s], Text = G.Points[s] + " P." }, 10);
            p.Title($"Sprung {G.JumpNo + 1}/{Sturzflug.Jumps}", 170, 56, 40, Color.white);
            p.Text(G.JumpNo == 0 ? "Ringe sammeln!" : "Noch mal, mit Gefühl!", 170, 102, 24, Pal.Soft, Align.Center, null, 4, Pal.Night);

            int t = Me >= 0 ? Me : Leader();
            float alt = Mathf.Max(0, _pos[t].y);
            int mode = _fl[t] & 3;
            float x = p.W - 96, y0 = 1000, h = 820;
            float Y(float a) => y0 - Mathf.Clamp01(a / Sturzflug.StartAlt) * h;
            p.Rect(x - 13, y0 - h, 26, h, Pal.Night.A(.7f), 13);
            float cz = Y(Sturzflug.ChuteMax);
            p.RectV(x - 13, cz, 26, y0 - cz, Pal.Lime, Pal.Red, 13);
            p.Line(x - 24, cz, x + 24, cz, 4, Color.white);
            p.Text("260", x - 34, cz, 22, Color.white, Align.Right, null, 4, Pal.Night);
            foreach (int s in Game.Setup.Slots)
                if (!IsMe(s)) p.Circle(x + (s % 2 == 0 ? -6 : 6), Y(_pos[s].y), 6, ColorOf(s));
            if (Me >= 0)
            {
                float y = Y(alt);
                Ui.Face(Look(Me), x, y, 23);
                p.Ring(x, y, 26, 4, Pal.Yellow);
            }
            p.Title(Mathf.RoundToInt(alt) + " m", p.W - 200, 86, 66, alt < 60 && mode == 0 ? Pal.Red : Color.white);

            if (Me < 0)
            {
                Hint(p, "Du bist nächste Runde dabei.", 1, Pal.Soft);
                return;
            }
            if (Tick < G.JumpStart && G.JumpNo > 0)
                p.Title(Mathf.CeilToInt((G.JumpStart - Tick) * Proto.Dt).ToString(), p.W / 2, 460, 200, Pal.Yellow);
            if (mode == 0 && alt < Sturzflug.ChuteMax && Live)
            {
                float k = 1 + Mathf.Sin(T * (alt < 90 ? 26 : 12)) * .06f;
                var c = alt < 60 ? Pal.Red : alt < 130 ? Pal.Orange : Pal.Lime;
                p.Push();
                p.ScaleAt(p.W / 2, 190, k);
                p.Title(alt < 45 ? "JETZT!!!" : "Reißleine?", p.W / 2, 190, 96, c);
                p.Pop();
                p.Text($"{(In.Pad ? "A" : "Leertaste")} · jetzt +{Sturzflug.ChuteBonus(alt)} Punkte", p.W / 2, 270, 34, Color.white, Align.Center,
                    null, 6, Pal.Night);
            }
            else if (mode == 1) Hint(p, "In die Zielscheibe steuern: Mitte gibt 5 Punkte extra.");
            else if (Seconds > 0 && Seconds < 6) Hint(p, "WASD steuert, Shift macht den Sturzflug. Durch die Ringe!");

            float la = T - _landAt;
            if (la < 4.5f && mode >= 2)
            {
                float k = Ease.OutBack(la / .35f);
                p.Push();
                p.ScaleAt(p.W / 2, 400, k);
                p.Title(_landOk ? $"Gelandet! +{_landPts}" : "Platsch! −5", p.W / 2, 380, 110, _landOk ? Pal.Lime : Pal.Red);
                p.Text(_landOk ? $"Schirm offen bei {_openAlt:0} m" : "Die Reißleine war das Ding mit der Leine.", p.W / 2, 474, 36, Color.white,
                    Align.Center, null, 6, Pal.Night);
                p.Pop();
            }
        }
    }
}
