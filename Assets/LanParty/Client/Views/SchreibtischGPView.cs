using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Spielzeugautos auf dem Schreibtisch, Kamera hinter dem eigenen Wagen.</summary>
    public sealed class SchreibtischGPView : GameView
    {
        private SchreibtischGP G => (SchreibtischGP)Game;

        private static Mesh _car, _wheel, _bag, _pad, _jam, _flame;
        private Mesh _world;
        private readonly Vector3[] _pos = new Vector3[32];
        private readonly float[] _yaw = new float[32], _roll = new float[32], _spin = new float[32], _speed = new float[32];
        private readonly byte[] _fl = new byte[32];
        private float _camYaw, _fov = 60;
        private bool _camInit;
        private float _lapAt = -9;
        private int _lapTime;
        private Vector2[] _map;
        private float _smoke;
        private float _itemAt = -9;
        private int _place = 1;

        private static readonly Mood Desk = new Mood
        {
            SkyTop = 0x3A2A78, SkyMid = 0xFF9E6B, SkyLow = 0x6A3A5A, Sun = 0xFFE2B8, AmbTop = 0xBFA8E8, AmbLow = 0x8A5E50,
            Fog = 0xF0A07A,
            FogDensity = .0055f, FogStart = 60, SunPower = .95f, AmbPower = .5f, Bloom = .45f, Rim = 0xFFC8A0,
            SunDir = new Vector3(-.6f, -.8f, .5f)
        };

        private static readonly Color[] Bokeh =
        {
            Conv.Hex(0xFFD08A), Conv.Hex(0xFF7FB0), Conv.Hex(0x8FD0FF), Conv.Hex(0xFFE9B0), Conv.Hex(0xC79AFF)
        };

        public override Mood Mood => Desk;
        public override string Music => "action";

        private static void Prepare()
        {
            if (_car != null) return;
            var k = new MeshKit();
            k.Tinted().Home().Move(0, .42f, 0).Box(1.15f, .42f, 2.3f, .17f, 3);
            k.Tinted(.92f).Home().Move(0, .52f, .72f).Box(1.0f, .3f, .85f, .13f, 3);
            k.Tinted(.8f).Home().Move(0, .62f, -.95f).Box(1.02f, .26f, .4f, .1f, 2);
            k.Paint(0x2B2145).Home().Move(0, .64f, -.18f).Box(.84f, .12f, .9f, .05f);
            k.Paint(0xBFEFFF, 0, .1f).Home().Move(0, .8f, .33f).Rot(-28, 0, 0).Box(.88f, .34f, .05f, .02f);
            k.Paint(0xFFFFFF).Home().Move(0, .655f, .72f).Rot(8, 0, 0).Box(.24f, .06f, .87f, .02f);
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0xFFF6C8, 0, 1.1f).Home().Move(s * .36f, .5f, 1.16f).Ellipsoid(.13f, .1f, .05f, 10, 7);
                k.Paint(0xFF3040, 0, .9f).Home().Move(s * .4f, .52f, -1.16f).Box(.2f, .1f, .04f, .02f);
                k.Paint(0x2B2145).Home().Move(s * .4f, .86f, -1.05f).Box(.07f, .4f, .1f, .02f);
                k.Paint(0xC9CEDB).Home().Move(s * .25f, .3f, -1.2f).Rot(90, 0, 0).Cyl(.07f, .07f, .12f, 10, .01f);
            }
            k.Tinted().Home().Move(0, 1.06f, -1.08f).Rot(-9, 0, 0).Box(1.24f, .07f, .36f, .03f);
            _car = k.Build("Flitzer");

            k = new MeshKit();
            k.Paint(0x1F1A33).Rot(0, 0, 90).Move(0, -.13f, 0).Cyl(.29f, .29f, .26f, 18, .06f);
            foreach (int s in new[] { -1, 1 })
                k.Paint(0xE8EDF8).Home().Rot(0, 0, 90).Move(0, s * .125f - .02f, 0).Cyl(.15f, .15f, .05f, 5, .01f);
            _wheel = k.Build("Rad");

            k = new MeshKit();
            k.Paint(0xF2C98A).Box(1.1f, 1.25f, .8f, .06f);
            k.Paint(0xE0AE68).Home().Move(0, .66f, 0).Box(1.12f, .12f, .5f, .04f);
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0xFF4FA8, 0, .4f).Home().Rot(0, s > 0 ? 180 : 0, 0).Move(0, .12f, -.41f).Rot(0, 0, 0).Torus(.19f, .06f, 14, 6, 90, 360);
                k.Home().Rot(0, s > 0 ? 180 : 0, 0).Move(0, -.18f, -.41f).Box(.11f, .2f, .06f, .02f);
                k.Home().Rot(0, s > 0 ? 180 : 0, 0).Move(0, -.4f, -.41f).Sphere(.07f, 8, 6);
            }
            _bag = k.Build("Überraschungstüte");

            k = new MeshKit();
            for (int i = 0; i < 3; i++)
            {
                k.Paint(0x35E8FF, 0, 1.6f);
                float z = -1.1f + i * 1.0f;
                k.Home().Quad(new Vector3(-1.4f, .05f, z - .5f), new Vector3(0, .05f, z + .5f), new Vector3(0, .05f, z + .05f),
                    new Vector3(-1.4f, .05f, z - .95f));
                k.Quad(new Vector3(0, .05f, z + .05f), new Vector3(0, .05f, z + .5f), new Vector3(1.4f, .05f, z - .5f),
                    new Vector3(1.4f, .05f, z - .95f));
            }
            _pad = k.Build("Turbofeld");

            k = new MeshKit();
            var r = new Rng(3);
            k.Paint(0xD81E4A).Home().Scale(1, .12f, 1).Sphere(1.2f, 18, 8);
            for (int i = 0; i < 9; i++)
            {
                float a = i * .7f;
                k.Home().Move(Mathf.Cos(a) * 1.1f, .02f, Mathf.Sin(a) * 1.1f).Scale(1, .2f, 1).Sphere(r.Range(.25f, .5f), 10, 6);
            }
            k.Paint(0xFF7A9A).Home().Move(-.3f, .13f, .3f).Scale(1, .15f, .6f).Sphere(.3f, 8, 5);
            _jam = k.Build("Marmelade");
            _flame = new MeshKit().Paint(0xFFB02E, 0, 2.2f).Rot(-90, 0, 0).Cone(.17f, .9f, 10).Paint(0xFFF6B0, 0, 2.6f).Home().Rot(-90, 0, 0)
                .Move(0, -.01f, 0).Cone(.1f, .5f, 8).Build("Turboflamme");
        }

        public override void Begin()
        {
            Prepare();
            var t = G.Track;
            var k = new MeshKit();
            var rnd = new Rng(Game.Setup.Seed ^ 991);

            // Tischplatte aus Brettern
            for (int i = 0; i < 12; i++)
                k.Paint(Conv.Mix(Conv.Hex(0xA8683C), Conv.Hex(0x8A5230), (i * 5 % 7) / 7f)).At(0, -1.05f, -104 + i * 19).Box(260, 2, 18.8f, .12f, 1);
            for (int i = 0; i < 60; i++)
                k.Paint(0x7A4628).At(rnd.Range(-120f, 120f), -.045f, rnd.Range(-100f, 100f)).Box(rnd.Range(6f, 22f), .02f, .18f, 0);
            // Fahrbahn, Randsteine, Mittelstreifen, Ziellinie
            int n = t.N;
            for (int i = 0; i < n; i++)
            {
                int j = t.Wrap(i + 1);
                float h = t.Half[i];
                Vector3 A(int s, float side, float y) => t.At(s, side).Ground(y);
                k.Home().Paint((i / 3) % 2 == 0 ? 0x3D3762 : 0x39335C)
                    .Quad(A(i, -h, .012f), A(j, -h, .012f), A(j, h, .012f), A(i, h, .012f), Vector3.up);
                if (i % 6 < 3)
                    k.Paint(0xF4EEFF).Quad(A(i, -.13f, .026f), A(j, -.13f, .026f), A(j, .13f, .026f), A(i, .13f, .026f));
                foreach (int s in new[] { -1, 1 })
                {
                    var p = Vector3.Lerp(A(i, s * (h + .42f), 0), A(j, s * (h + .42f), 0), .5f);
                    var d = A(j, s * (h + .42f), 0) - A(i, s * (h + .42f), 0);
                    k.Paint(i / 2 % 2 == 0 ? 0xFF4656 : 0xFFFFFF).Home();
                    k.M = Matrix4x4.TRS(p + Vector3.up * .16f, Quaternion.LookRotation(d.normalized), Vector3.one);
                    k.Box(.8f, .44f, d.magnitude + .12f, .12f, 2);
                }
            }
            for (int x = -4; x < 4; x++)
                for (int z = 0; z < 2; z++)
                {
                    float w = t.Half[0] / 4;
                    k.Home().Paint((x + z) % 2 == 0 ? 0xFFFFFF : 0x1B1230);
                    Vector3 B(float sx, float fz) => t.At(0, sx).Ground(.03f) + t.Dir[0].Ground() * fz;
                    k.Quad(B(x * w, z * .9f), B(x * w, z * .9f + .9f), B(x * w + w, z * .9f + .9f), B(x * w + w, z * .9f));
                }
            // Zielbogen aus Bleistiften
            float yaw = t.Dir[0].Heading * Mathf.Rad2Deg;
            var c0 = t.P[0];
            foreach (int s in new[] { -1, 1 })
            {
                var q = t.At(0, s * (t.Half[0] + 1.6f));
                k.At(q.X, 3.4f, q.Y, yaw).Rot(0, 0, 90);
                Props.Pencil(k, 7.4f, .42f, s < 0 ? 0xFF4FA8 : 0x35C8FF);
            }
            k.Paint(0xFFD93B).At(c0.X, 6.6f, c0.Y, yaw).Box(t.Half[0] * 2 + 4.6f, 1.9f, .3f, .1f);
            for (int i = 0; i < 24; i++)
                k.Paint(i % 2 == 0 ? 0xFFFFFF : 0x1B1230).At(c0.X, 7.7f, c0.Y, yaw).Move((i - 11.5f) * (t.Half[0] * 2 + 4) / 24, 0, 0)
                    .Box((t.Half[0] * 2 + 4) / 24, .4f, .32f, 0);

            // Kram auf dem Tisch, mit Abstand zur Strecke
            float Away(V2 p)
            {
                float b = 1e9f;
                foreach (var q in t.P) b = Mathf.Min(b, V2.SqrDist(p, q));
                return Mathf.Sqrt(b) - t.Half[0];
            }
            var used = new List<Vector3>();
            bool Place(float need, float range, out V2 at)
            {
                for (int i = 0; i < 400; i++)
                {
                    at = new V2(rnd.Range(-range, range), rnd.Range(-range * .74f, range * .74f));
                    var a = at;
                    if (Away(at) < need + 1.4f || used.Exists(u => (new Vector2(u.x, u.y) - a.U()).magnitude < u.z + need + .8f))
                        continue;
                    used.Add(new Vector3(at.X, at.Y, need));
                    return true;
                }
                at = V2.Zero;
                return false;
            }

            int[] pal = { 0x35C8FF, 0xFF4FA8, 0x8CF23B, 0xFFB02E, 0x8B6DFF, 0xFF5A3C, 0x35E8C8 };
            int C() => pal[rnd.Range(0, pal.Length)];
            V2 v;
            for (int i = 0; i < 3; i++)
                if (Place(11, 78, out v))
                {
                    k.At(v.X, 0, v.Y, v.Heading * Mathf.Rad2Deg);
                    k.Scale(1);
                    Props.Monitor(k, C(), 20, .9f);
                }
            for (int i = 0; i < 3; i++)
                if (Place(7, 72, out v))
                {
                    k.At(v.X, 0, v.Y, rnd.Range(0, 360));
                    k.Scale(1, 1, 1);
                    k.Scale(13);
                    Props.Keyboard(k, 1, 0x2A2340, true, i * .3f);
                }
            for (int i = 0; i < 5; i++)
                if (Place(3.6f, 70, out v))
                {
                    k.At(v.X, 0, v.Y, rnd.Range(0, 360));
                    Props.Mug(k, C(), 7);
                }
            for (int i = 0; i < 7; i++)
                if (Place(1.8f, 66, out v))
                {
                    k.At(v.X, 0, v.Y, rnd.Range(0, 360));
                    Props.Can(k, C(), 11);
                }
            for (int i = 0; i < 4; i++)
                if (Place(6.5f, 72, out v))
                {
                    k.At(v.X, 0, v.Y, rnd.Range(0, 360));
                    k.Scale(11);
                    Props.PizzaBox(k, 1, i % 2 == 0);
                }
            for (int i = 0; i < 5; i++)
                if (Place(5.5f, 74, out v))
                {
                    float y = 0;
                    for (int b = 0; b < 1 + rnd.Range(0, 3); b++)
                    {
                        k.At(v.X, y, v.Y, rnd.Range(0, 360));
                        float bh = rnd.Range(1.1f, 2f);
                        Props.Book(k, 7, bh, 9.4f, C());
                        y += bh;
                    }
                }
            for (int i = 0; i < 9; i++)
                if (Place(3.2f, 70, out v))
                {
                    k.At(v.X, .4f, v.Y, rnd.Range(0, 360));
                    Props.Pencil(k, 9, .4f, C());
                }
            for (int i = 0; i < 3; i++)
                if (Place(3, 74, out v))
                {
                    k.At(v.X, 0, v.Y);
                    Props.Plant(k, 8, C());
                }
            for (int i = 0; i < 2; i++)
                if (Place(5, 76, out v))
                {
                    k.At(v.X, 0, v.Y);
                    Props.Lamp(k, 22, C(), 1.4f);
                }
            for (int i = 0; i < 2; i++)
                if (Place(5, 70, out v))
                {
                    k.At(v.X, 0, v.Y, rnd.Range(0, 360));
                    Props.Mouse(k, C(), 17);
                }
            for (int i = 0; i < 3; i++)
                if (Place(3, 70, out v))
                {
                    k.At(v.X, 0, v.Y, rnd.Range(0, 360));
                    Props.DuckToy(k, 4);
                }
            for (int i = 0; i < 14; i++)
                if (Place(1.2f, 66, out v))
                {
                    k.At(v.X, 0, v.Y, rnd.Range(0, 90));
                    Props.Blocks(k, 2.1f, C());
                }

            _world = k.Build("Schreibtisch");
            _map = new Vector2[n];
            for (int i = 0; i < n; i++) _map[i] = t.P[i].U();
            _camInit = false;
        }

        public override void End() => Object.Destroy(_world);

        public override void Read(ref InputFrame f)
        {
            var m = In.Move;
            float gas = m.Y;
            if (In.TriggerGas != 0) gas = In.TriggerGas;
            f.MoveX = (sbyte)Mathf.RoundToInt(Mathf.Clamp(In.Pad ? m.X : System.Math.Sign(m.X), -1, 1) * 127);
            f.MoveY = (sbyte)Mathf.RoundToInt((Mathf.Abs(gas) > .3f ? Mathf.Sign(gas) : 0) * 127);
            f.Set(InputFrame.A, In.A);
            f.Set(InputFrame.B, In.B || In.C && !In.Pad);
        }

        public override void Predict(in InputFrame f)
        {
            if (Tick >= 0) G.Mine.Step(f);
        }

        public override void Frame()
        {
            Gfx.Static(_world);
            G.Mine.Relax(Dt);
            _smoke += Dt;
            bool puff = _smoke > .035f;
            if (puff) _smoke = 0;

            foreach (int s in Game.Setup.Slots)
            {
                Vector3 p;
                float yaw;
                byte fl;
                if (IsMe(s) && G.Mine.Active)
                {
                    var c = G.Mine.Current;
                    p = G.Mine.View(Alpha).U();
                    yaw = c.Yaw * Mathf.Rad2Deg;
                    fl = (byte)((c.Drift ? 1 : 0) | (c.Boost > 0 ? 2 : 0) | (c.Spin > 0 ? 4 : 0) | (c.Hop > 0 ? 8 : 0));
                    _speed[s] = c.Vel.Len;
                }
                else
                {
                    var q = G.Tracks[s].Sample(RTick);
                    if (!q.Valid)
                    {
                        var c = G.Cars[s];
                        q.Pos = new V3(c.Pos, 0);
                        q.Yaw = c.Yaw;
                    }
                    p = q.Pos.U();
                    yaw = q.Yaw * Mathf.Rad2Deg;
                    fl = q.Flags;
                    _speed[s] = q.Vel.Flat.Len;
                }

                float dy = Mathf.DeltaAngle(_yaw[s], yaw);
                _roll[s] = Mathf.Lerp(_roll[s], Mathf.Clamp(dy / Mathf.Max(Dt, .004f) * .05f, -9, 9), 1 - Mathf.Exp(-8 * Dt));
                _yaw[s] = IsMe(s) ? yaw : Mathf.LerpAngle(_yaw[s], yaw, 1 - Mathf.Exp(-22 * Dt));
                if ((fl & 8) != 0) p.y = .28f;
                p.y = Mathf.Lerp(_pos[s].y, p.y, 1 - Mathf.Exp(-24 * Dt));
                _pos[s] = p;
                _fl[s] = fl;
                Car(s, puff);
            }
            // Turbofelder, Tüten, Marmelade
            foreach (var q in G.Pads)
            {
                var at = G.Track.At(q.Seg, q.Side);
                Gfx.Draw(_pad, at.Ground(.01f + Mathf.Repeat(T * 2, 1) * .01f),
                    Quaternion.Euler(0, G.Track.Dir[G.Track.Wrap(q.Seg)].Heading * Mathf.Rad2Deg, 0), Vector3.one, Color.white.A(0),
                    Mathf.Sin(T * 9) * .4f + .3f, 0, false);
            }
            for (int i = 0; i < G.Boxes.Count; i++)
            {
                float back = (Tick - G.BoxBack[i]) * Proto.Dt;
                float s = Ease.OutBack(back / .35f);
                if (s <= .01f) continue;
                Gfx.Draw(_bag, G.Track.At(G.Boxes[i].Seg, G.Boxes[i].Side).Ground(1.05f + Mathf.Sin(T * 3 + i) * .13f),
                    Quaternion.Euler(0, T * 90 + i * 25, Mathf.Sin(T * 2 + i) * 8), Vector3.one * s, Color.white.A(0));
            }
            foreach (var j in G.Puddles)
                Gfx.Draw(_jam, j.Pos.Ground(.02f), j.Id * 70, 1f + Mathf.Sin(T * 3 + j.Id) * .03f, Color.white.A(0), .05f, 0, false);
            int tgt = Me >= 0 ? Me : Leader();
            var cp = _pos[tgt];
            if (!_camInit)
            {
                _camYaw = _yaw[tgt];
                _camInit = true;
            }
            bool spin = (_fl[tgt] & 4) != 0;
            if (!spin)
                _camYaw = Mathf.LerpAngle(_camYaw, _yaw[tgt], 1 - Mathf.Exp(-((_fl[tgt] & 1) != 0 ? 3.4f : 6.5f) * Dt));
            bool boost = (_fl[tgt] & 2) != 0;
            _fov = Mathf.Lerp(_fov, 58 + (boost ? 13 : 0) + _speed[tgt] * .12f, 1 - Mathf.Exp(-5 * Dt));
            W.Fov = _fov;
            W.Post.Aberration = Mathf.Lerp(W.Post.Aberration, boost ? .014f : 0, 1 - Mathf.Exp(-6 * Dt));
            var cq = Quaternion.Euler(0, _camYaw, 0);
            W.Set(cp + cq * new Vector3(0, 4.7f, -8.6f), Quaternion.LookRotation(cq * new Vector3(0, -3.6f, 13f)), Dt);
            for (int i = 0; i < 44; i++)
            {
                float an = i * .1428f + i % 3 * .05f;
                Gfx.Sprite(new Vector3(Mathf.Cos(an) * 260, 26 + i * 37 % 90, Mathf.Sin(an) * 260), 14 + i % 5 * 7, Bokeh[i % 5].A(.16f),
                    Gfx.Shape.Disc, 1.1f);
            }

            if (Me >= 0)
            {
                float v = _speed[Me];
                Sound.Loop("engine_loop", Live && !G.Done(Me) ? .32f : .12f, .55f + v / 26f);
                if ((_fl[Me] & 1) != 0) Sound.Loop("drift_loop", .4f, .9f + v / 90f);
            }
        }

        private int Leader()
        {
            int b = Game.Setup.Slots[0];
            foreach (int s in Game.Setup.Slots)
                if (G.Progress[s] > G.Progress[b]) b = s;
            return b;
        }

        private void Car(int s, bool puff)
        {
            var q = Quaternion.Euler(0, _yaw[s], -_roll[s]);
            var p = _pos[s];
            bool me = IsMe(s), drift = (_fl[s] & 1) != 0, boost = (_fl[s] & 2) != 0, spin = (_fl[s] & 4) != 0;
            float vib = _speed[s] > 1 ? Mathf.Sin(T * 47 + s) * .012f : Mathf.Sin(T * 30 + s) * .006f;
            var m = Matrix4x4.TRS(p + Vector3.up * vib, q, Vector3.one);
            Gfx.Draw(_car, m, ColorOf(s));
            if (Settings.Outlines) Gfx.Outline(_car, m, me ? Conv.Hex(0xFFF3B0) : Actors.Ink, me ? .7f : 0);
            _spin[s] += _speed[s] * Dt * 190;
            float steer = me ? In.Move.X * 24 : Mathf.Clamp(_roll[s] * 3, -24, 24);
            for (int i = 0; i < 4; i++)
            {
                var wp = new Vector3(i % 2 == 0 ? -.6f : .6f, .28f, i < 2 ? .72f : -.74f);
                Gfx.Draw(_wheel, m * Matrix4x4.TRS(wp, Quaternion.Euler(0, i < 2 ? steer : 0, 0) * Quaternion.Euler(_spin[s], 0, 0), Vector3.one),
                    Color.white.A(0));
            }

            var a = ActorPose.At(p + q * new Vector3(0, .42f + vib, -.22f), _yaw[s]);
            a.Rot = q;
            a.Scale = .78f;
            a.NoFeet = true;
            a.Lean = -4;
            a.Reach = 0;
            a.Roll = _roll[s] * 1.4f;
            a.Stun = spin ? 1 : 0;
            a.Cheer = G.Done(s) ? 1 : 0;
            a.Carry = spin || G.Done(s) ? 0 : .25f;
            if (me) a.LookX = In.Move.X;
            Actors.Draw(Look(s), a, T);
            Actors.Blob(p, p.y, 3);

            if (boost)
                foreach (int i in new[] { -1, 1 })
                {
                    float l = .8f + Mathf.Sin(T * 60 + i) * .25f;
                    Gfx.Draw(_flame, m * Matrix4x4.TRS(new Vector3(i * .25f, .3f, -1.28f), Quaternion.identity, new Vector3(1, 1, l)),
                        Color.white.A(0), 0, 0, false);
                }
            if (drift && puff && (p - W.Cam.transform.position).sqrMagnitude < 2500)
            {
                var bp = p + q * new Vector3(Random.value < .5f ? -.6f : .6f, .1f, -.8f);
                Fx.Puff(bp, Conv.Hex(0xF2ECFF), 1, .8f, .3f, .5f);
                if (me)
                {
                    float c = G.Mine.Current.Charge;
                    Fx.Sparks(bp, c > 1.2f ? Pal.Pink : c > .55f ? Pal.Orange : Pal.Cyan, 2, 4, .2f, .3f);
                }
            }
        }

        protected override void OnCue(in Cue c)
        {
            var p = c.Pos.U();
            if (c.Type != SchreibtischGP.CueBox) p = new Vector3(c.Pos.X, .8f, c.Pos.Z);
            switch (c.Type)
            {
                case SchreibtischGP.CueUse:
                    switch ((SchreibtischGP.Item)(int)c.Value)
                    {
                        case SchreibtischGP.Item.Espresso:
                            Sound.At("boost", p, IsMe(c.Slot) ? .9f : .5f);
                            Fx.Puff(p, Conv.Hex(0xFFE9C8), 9, 3);
                            break;
                        case SchreibtischGP.Item.Jam: Sound.At("splat", p, .7f); break;
                        case SchreibtischGP.Item.Horn:
                            Sound.At("horn", p, .9f, 1, 50);
                            Fx.Ring(p, Pal.Yellow, 18, .5f);
                            Fx.Ring(p, Color.white, 11, .4f);
                            if ((p - W.Cam.transform.position).magnitude < 25) W.Shake(.35f);
                            break;
                    }
                    break;
                case SchreibtischGP.CueLap:
                    if (IsMe(c.Slot))
                    {
                        _lapAt = T;
                        _lapTime = (int)c.Value;
                        Sound.Play("lap", .8f);
                        if (G.Lap[Me] == SchreibtischGP.Laps - 1) Banner("Letzte Runde!", Pal.Orange);
                    }
                    break;
                case SchreibtischGP.CueFinish:
                    Feed($"{Name(c.Slot)} ist im Ziel", ColorOf(c.Slot));
                    if (IsMe(c.Slot))
                    {
                        Sound.Play("fanfare", .9f);
                        Banner("Platz " + G.PlaceOf(Me) + "!", Pal.Yellow, 120);
                        Fx.Confetti(_pos[Me] + Vector3.up * 2, 90, 11);
                    }
                    break;
                case SchreibtischGP.CueSpin:
                    Sound.At("spinout", _pos[c.Slot], IsMe(c.Slot) ? .9f : .45f);
                    Fx.Stars(_pos[c.Slot] + Vector3.up, Pal.Yellow, 7);
                    if (IsMe(c.Slot)) W.Shake(.5f);
                    break;
                case SchreibtischGP.CueBox:
                    {
                        p = new Vector3(c.Pos.X, .9f, c.Pos.Z);
                        Sound.At("box", p, IsMe(c.Slot) ? .8f : .35f);
                        Fx.Crumbs(p, Conv.Hex(0xF2C98A), 8, 4, .2f);
                        if (IsMe(c.Slot)) _itemAt = T;
                        break;
                    }
            }
        }

        public static void ItemIcon(Painter p, SchreibtischGP.Item it, float x, float y, float r)
        {
            if (it == SchreibtischGP.Item.Espresso)
            {
                p.Rect(x - r * .5f, y - r * .2f, r * .85f, r * .75f, Color.white, r * .2f);
                p.Arc(x + r * .38f, y + r * .12f, r * .2f, r * .1f, 0, 180, Color.white);
                p.Rect(x - r * .4f, y - r * .14f, r * .65f, r * .16f, Conv.Hex(0x6A3A1C), r * .08f);
                p.Rect(x - r * .7f, y + r * .58f, r * 1.25f, r * .12f, Color.white, r * .06f);
                for (int i = -1; i <= 1; i++)
                    p.Line(x - r * .08f + i * r * .24f, y - r * .35f, x + i * r * .24f, y - r * .72f, r * .08f, Color.white.A(.7f));
            }
            else if (it == SchreibtischGP.Item.Jam)
            {
                p.Rect(x - r * .48f, y - r * .3f, r * .96f, r * .95f, Conv.Hex(0xD81E4A), r * .18f);
                p.Rect(x - r * .55f, y - r * .55f, r * 1.1f, r * .3f, Color.white, r * .1f);
                p.Rect(x - r * .34f, y + r * .0f, r * .68f, r * .36f, Conv.Hex(0xFFF1D0), r * .06f);
                p.Circle(x, y + r * .18f, r * .11f, Conv.Hex(0xD81E4A));
            }
            else if (it == SchreibtischGP.Item.Horn)
            {
                p.Circle(x - r * .45f, y + r * .1f, r * .26f, Conv.Hex(0xFF5A3C));
                p.Quad(new Vector2(x - r * .3f, y - r * .02f), new Vector2(x - r * .3f, y + r * .22f), new Vector2(x + r * .45f, y + r * .55f),
                    new Vector2(x + r * .45f, y - r * .35f), Pal.Gold);
                p.Ellipse(x + r * .45f, y + r * .1f, r * .14f, r * .46f, Conv.Mix(Pal.Gold, Color.white, .5f));
            }
        }

        private static readonly string[] Names = { "", "Espresso", "Marmelade", "Hupe" };

        public override void Hud(Painter p)
        {
            foreach (int s in Game.Setup.Slots)
                if (!IsMe(s)) Tag(p, s, _pos[s] + Vector3.up * 2.5f, 1, null, 60);
            Ranking(p,
                s => new RankRow
                {
                    Key = G.Done(s) ? 1e7 - G.FinishTick[s] : G.Progress[s], Text = G.Done(s) ? "Ziel" : "R" + Mathf.Clamp(G.Lap[s] + 1, 1, 3)
                },
                6, 230);

            int f = Me >= 0 ? Me : Leader();
            int lap = Mathf.Clamp(G.Lap[f] + 1, 1, SchreibtischGP.Laps);
            p.Rect(20, 20, 302, 190, Pal.Night.A(.7f), 26);
            int pl = G.PlaceOf(f);
            if (pl != _place && Live)
            {
                _place = pl;
            }
            float pk = Ui.Anim("platz" + pl, 1, 9, .4f);
            float px = pl > 9 ? 118 : 128;
            p.Title(pl + ".", px, 98, (pl > 9 ? 108 : 128) * Mathf.Lerp(.7f, 1, pk), Pal.Place(pl), Align.Center, 9);
            p.Text("von " + Game.Setup.Count, 304, 124, 27, Pal.Soft, Align.Right);
            p.Text($"Runde {lap}/{SchreibtischGP.Laps}", 171, 184, 29, Color.white, Align.Center);

            float la = T - _lapAt;
            if (la < 3)
            {
                p.Push();
                p.Alpha(Mathf.Clamp01((3 - la) * 2));
                p.Text("Rundenzeit " + (_lapTime * Proto.Dt).ToString("0.00").Replace('.', ',') + " s", p.W / 2, 150, 40, Pal.Cyan, Align.Center,
                    Typeface.Title, 7);
                p.Pop();
            }
            // Tüteninhalt
            if (Me >= 0)
            {
                float x = p.W - 118, y = 118;
                var it = G.Holding[Me];
                float roll = T - _itemAt;
                p.Circle(x, y, 78, Pal.Night.A(.72f));
                p.Ring(x, y, 78, 7, it != SchreibtischGP.Item.None ? Pal.Yellow : Pal.PanelLite);
                if (it != SchreibtischGP.Item.None)
                {
                    if (roll < .6f) ItemIcon(p, (SchreibtischGP.Item)(1 + (int)(roll * 18) % 3), x, y, 50);
                    else
                    {
                        ItemIcon(p, it, x, y, 54 * (1 + Mathf.Sin(T * 6) * .04f));
                        p.Text(Names[(int)it], x, y + 100, 26, Color.white, Align.Center, null, 5);
                        p.Text(In.Pad ? "X" : "Shift", x, y + 130, 22, Pal.Yellow, Align.Center, null, 4);
                    }
                }
            }
            Map(p, p.W - 350, 730, 326, 326);
            if (Me >= 0 && G.Mine.Active && !G.Done(Me))
            {
                var c = G.Mine.Current;
                if (c.Drift)
                {
                    float k = Mathf.Clamp01(c.Charge / 1.6f);
                    p.Bar(p.W / 2 - 130, 980, 260, 20, k, c.Charge > 1.2f ? Pal.Pink : c.Charge > .55f ? Pal.Orange : Pal.Cyan, Pal.Night.A(.7f));
                    p.Text(c.Charge > .55f ? "Loslassen für Turbo!" : "Driften …", p.W / 2, 955, 26, Color.white, Align.Center, null, 5);
                }
                int seg = c.Seg;
                float dir = Vector2.Dot(new Vector2(Mathf.Sin(c.Yaw), Mathf.Cos(c.Yaw)), G.Track.Dir[seg].U());
                if (dir < -.45f && Live && c.Spin == 0) p.Title("Falsche Richtung!", p.W / 2, 420, 80, Pal.Red);
            }
            if (Seconds > 0 && Seconds < 7 && Me >= 0)
                Hint(p, "Leertaste halten + lenken = Drift. Je länger, desto mehr Turbo.");
            if (Me >= 0 && G.Done(Me) && Live) Hint(p, "Geschafft! Die anderen fahren noch.", 1, Pal.Lime);
        }

        private void Map(Painter p, float x, float y, float w, float h)
        {
            Vector2 M(Vector2 v) => new Vector2(x + w / 2 + v.x * w / 136f, y + h / 2 - v.y * h / 136f);
            p.Rect(x, y, w, h, Pal.Night.A(.55f), 34);
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < _map.Length; i += 3)
                    p.Line(M(_map[i]), M(_map[(i + 3) % _map.Length]), pass == 0 ? 17 : 11, pass == 0 ? Pal.Night : Pal.PanelLite);
            var st = M(_map[0]);
            p.Rect(st.x - 9, st.y - 9, 18, 18, Color.white, 4);
            foreach (int s in Game.Setup.Slots)
                if (!IsMe(s))
                {
                    var m = M(new Vector2(_pos[s].x, _pos[s].z));
                    p.Circle(m.x, m.y, 7, Pal.Night);
                    p.Circle(m.x, m.y, 5.5f, ColorOf(s));
                }
            if (Me >= 0)
            {
                var m = M(new Vector2(_pos[Me].x, _pos[Me].z));
                p.Push();
                p.Move(m.x, m.y);
                p.Turn(_yaw[Me]);
                p.Tri(0, -17, -12, 11, 12, 11, Pal.Night);
                p.Tri(0, -13, -8.5f, 8, 8.5f, 8, Pal.Yellow);
                p.Pop();
            }
        }
    }
}
