using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Animierte Siegerehrung: Platz drei, zwei, eins – dann Konfetti und die ganze Tabelle.</summary>
    public sealed class Podium
    {
        private Mesh _stage;
        private List<PlayerInfo> _rank = new List<PlayerInfo>();
        private float _t;
        private int _step;
        private float _confetti;
        private static readonly float[] At = { 6.6f, 4.0f, 1.8f };
        private static readonly Vector3[] Spot = { new Vector3(0, 3.0f, 0), new Vector3(-3.1f, 2.1f, .2f), new Vector3(3.1f, 1.4f, .3f) };

        private static readonly Mood Look = new Mood
        {
            SkyTop = 0x1A1048, SkyMid = 0x5A2A9A, SkyLow = 0x1A1048, Sun = 0xFFF0DC, AmbTop = 0x9A86F0, AmbLow = 0x5A3A8C,
            Fog = 0x3A1F78,
            Rim = 0xFF9FE0, SunPower = .8f, AmbPower = .5f, FogDensity = .01f, FogStart = 26, Bloom = .6f, Threshold = .98f,
            Vignette = .6f,
            Rays = .5f, Stars = .8f, SunDir = new Vector3(-.3f, -1, .8f)
        };

        public void Start(SessionState s)
        {
            _rank = s.Ranking();
            _t = 0;
            _step = 0;
            _confetti = 0;
            Fx.Clear();
            World.I.Apply(Look);
            World.I.Snap();
            World.I.Ortho = false;
            Sound.Play("drumroll", .8f);
            if (_stage == null) _stage = Build();
        }

        private static Mesh Build()
        {
            var k = new MeshKit();
            k.Paint(0x4A2E9E).At(0, -.25f, 0).Cyl(13, 13, .25f, 60, .08f);
            k.Paint(0x5F3DBE).At(0, 0, 0).Cyl(11.6f, 11.6f, .06f, 60, .02f);
            for (int i = 0; i < 40; i++)
                k.Paint(Conv.Hue(i / 40f, .7f, 1), 0, 2.2f).Home().Rot(0, i * 9, 0).Move(0, .02f, -12.3f).Sphere(.13f, 8, 6);

            for (int s = 0; s < 3; s++)
            {
                var q = Spot[s];
                int n = Mathf.RoundToInt(q.y / .25f);
                for (int i = 0; i < n; i++)
                {
                    k.At(q.x + ((i * 37 + s * 11) % 7 - 3) * .035f, i * .25f, q.z + ((i * 53) % 5 - 2) * .03f, (i * 47 + s * 13) % 14 - 7);
                    k.Push();
                    k.Scale(2.3f);
                    Props.PizzaBox(k, 1.02f);
                    k.Pop();
                }
            }
            foreach (int s in new[] { -1, 1 })
            {
                k.At(s * 7.6f, 0, 3.2f, s * 24);
                Props.Speaker(k, 2.4f, s < 0 ? 0xFF4FD8 : 0x35E0FF);
                k.At(s * 9.8f, 0, 1.2f, s * 40);
                Props.Tower(k, s < 0 ? 0x8CF23B : 0xFFB02E, 2.6f);
                k.At(s * 6.2f, 0, 5.4f, s * 12);
                Props.Monitor(k, s < 0 ? 0x35C8FF : 0xFF4FA8, 4f, 1.3f);
            }
            k.Paint(0xFFD93B, 0, 1.4f).At(0, 7.6f, 6.4f).Rot(0, 180, 0).Extrude(MeshKit.Star(1.7f, .8f, 5), .5f, .12f);
            k.Paint(0xFF4FA8, 0, 1.2f).Home();
            for (int i = -6; i <= 6; i++)
                k.At(i * 1.15f, 6.1f - Mathf.Abs(i) * .12f, 6.6f).Rot(0, 0, i * 4).Box(.8f, .8f, .1f, .1f);
            return k.Build("Siegertreppe");
        }

        public void Frame(Painter p, SessionState s, float dt, float age)
        {
            _t += dt;
            if (age - _t > 1) _t = age;
            Gfx.Static(_stage);
            var w = World.I;
            w.Fov = 38;
            bool all = _t > At[0] + 1.6f;
            float orbit = Mathf.Sin(_t * .22f) * (all ? 2.4f : .8f);
            var look = all ? new Vector3(1.9f, 3.3f, 0) : _step >= 2 ? new Vector3(0, 3.6f, 0) : new Vector3(0, 2.7f, 0);
            w.Aim(look + new Vector3(orbit, all ? 2.4f : 1.2f, all ? -14.5f : _step >= 2 ? -8.5f : -12f), look, dt, 2.6f);

            for (int i = 2; i >= 0; i--)
                if (_step == 2 - i && _t > At[i])
                {
                    _step++;
                    if (i < _rank.Count)
                    {
                        var q = Spot[i];
                        Fx.Confetti(q + Vector3.up * 2, i == 0 ? 160 : 60, i == 0 ? 13 : 8);
                        Fx.Flash(q + Vector3.up, Color.white, 7, .3f);
                        Sound.Play(i == 0 ? "fanfare" : "chosen", 1);
                        Sound.Play("cheer", i == 0 ? .9f : .5f);
                        w.Shake(i == 0 ? .5f : .2f);
                        if (i == 0) Sound.Music("podium", true, 1.4f);
                        else Sound.Play("drumroll", .7f);
                    }
                    else if (i == 0) Sound.Music("podium");
                }
            if (_step >= 3)
            {
                _confetti -= dt;
                if (_confetti <= 0)
                {
                    _confetti = .12f;
                    Fx.Rain(new Vector3(0, 9, 0), new Vector3(8, .5f, 3), 4);
                }
            }
            for (int i = 0; i < _rank.Count; i++)
            {
                var pl = _rank[i];
                float beat = _t * 124 / 60f;
                if (i < 3)
                {
                    if (_t < At[i]) continue;
                    float k = Mathf.Clamp01((_t - At[i]) / .5f);
                    var q = ActorPose.At(Spot[i] + Vector3.up * (1 - Ease.OutBounce(k)) * 7, 180);
                    q.Air = k < .5f;
                    q.VelY = k < .5f ? -8 : 0;
                    q.Scale = i == 0 ? 1.55f : 1.3f;
                    q.Cheer = k >= 1 ? 1 : 0;
                    q.Dance = k >= 1 ? .7f : 0;
                    q.Beat = beat + i * .5f;
                    q.Pos.y += i == 0 && k >= 1 ? Mathf.Abs(Mathf.Sin(_t * 5)) * .25f : 0;
                    Actors.Draw(pl.Avatar, q, _t);
                    if (i == 0 && k >= 1)
                    {
                        float an = _t * 60;
                        for (int j = 0; j < 8; j++)
                        {
                            float a = (an + j * 45) * Mathf.Deg2Rad;
                            Gfx.Draw(Gfx.StarMesh,
                                Spot[0] + new Vector3(Mathf.Cos(a) * 1.5f, 1.3f + Mathf.Sin(_t * 3 + j) * .2f, Mathf.Sin(a) * 1.5f),
                                Quaternion.Euler(0, an * 2, 0), Vector3.one * .17f, Pal.Gold, 1.2f, 0, false);
                        }
                    }
                }
                else
                {
                    int m = i - 3;
                    int row = m / 10;
                    float a = (m % 10 - 4.5f) * .19f * (1 + row * .04f) + row * .06f;
                    float r = 7.2f + row * 1.5f;
                    var q = ActorPose.At(new Vector3(Mathf.Sin(a) * r, .06f, -Mathf.Cos(a) * r + 3.4f), a * Mathf.Rad2Deg * -.4f);
                    q.Yaw = -a * Mathf.Rad2Deg;
                    q.Dance = 1;
                    q.Beat = beat + (i % 2) * .5f;
                    q.Cheer = _step >= 3 && i % 3 == 0 ? 1 : 0;
                    q.Scale = .9f;
                    if (all) Actors.Draw(pl.Avatar, q, _t);
                    Actors.Blob(q.Pos, 0);
                    if (!all) Actors.Draw(pl.Avatar, q, _t);
                }
            }
            // Texte
            for (int i = 0; i < 3 && i < _rank.Count; i++)
                if (_t > At[i] + .4f)
                {
                    var sp = w.ToScreen(Spot[i] + Vector3.up * (i == 0 ? 3.5f : 3.0f));
                    float k = Ease.OutBack((_t - At[i] - .4f) / .35f);
                    p.Push();
                    p.ScaleAt(sp.x, sp.y, k);
                    if (i > 0 || !all) p.Title(_rank[i].Name, sp.x, sp.y, i == 0 ? 62 : 44, Pal.Place(i + 1));
                    p.Text(_rank[i].Score + (_rank[i].Score == 1 ? " Punkt" : " Punkte"), sp.x, sp.y + (i == 0 ? 48 : 38), i == 0 ? 32 : 26,
                        Color.white, Align.Center, null, 5, Pal.Night);
                    p.Pop();
                    if (i == 0) Icons.Crown(p, sp.x, sp.y - (all ? 4 : 66) + Mathf.Sin(_t * 3) * 6, 30 * k, Pal.Gold);
                }
            if (!all)
            {
                p.Title(_t < At[2] ? "Und der Sieger ist …" : _t < At[1] ? "Platz 3!" : _t < At[0] ? "Platz 2!" : "Champion der LAN!", p.W / 2, 100,
                    92, Pal.Yellow);
                return;
            }
            float t2 = _t - At[0] - 1.6f;
            int n = _rank.Count, cols = n > 18 ? 2 : 1, per = Mx.CeilDiv(n, cols);
            float cw = cols == 2 ? 292 : 440, rh = Mathf.Min(48, 850f / per);
            float x = p.W - 24 - cols * cw - 28;

            // Titel mittig über dem Platz, den die Tafel frei lässt
            Ui.SlideIn(t2, 0, 0, -140);
            p.Title("Champion der LAN: " + (n > 0 ? _rank[0].Name : ""), x / 2, 84, 74, Pal.Yellow, Align.Center, -1, null, x - 70);
            p.Pop();
            Ui.SlideIn(t2, 1, 600, 0);
            p.Card(x, 24, cols * cw + 28, 92 + per * rh, Pal.Panel.A(.9f));
            p.Title("Endstand", x + (cols * cw + 28) / 2, 66, 40, Color.white);

            for (int i = 0; i < n; i++)
            {
                float rx = x + 14 + i / per * cw, ry = 104 + i % per * rh, k = Ui.In01(t2, 3 + i, .05f, .3f);
                bool me = _rank[i].Slot == App.I.Net.MySlot;
                p.Push();
                p.Alpha(k);
                p.Rect(rx, ry, cw - 8, rh - 5, me ? Pal.Yellow : Color.white.A(.07f), 11);
                var ink = me ? Pal.Ink : Color.white;
                float f = cols == 2 ? 20 : 25;
                p.Text((i + 1).ToString(), rx + 24, ry + rh / 2 - 2, f, me ? Pal.Ink : Pal.Place(i + 1), Align.Center, Typeface.Title);
                Ui.Face(_rank[i].Avatar, rx + 60, ry + rh / 2 - 2, rh * .4f, false);
                p.Text(_rank[i].Name, rx + 84, ry + rh / 2 - 2, f, ink, Align.Left, null, 0, null, 0, cw - 176);
                p.Text(_rank[i].Score.ToString(), rx + cw - 24, ry + rh / 2 - 2, f, me ? Pal.Ink : Pal.Yellow, Align.Right, Typeface.Title);
                p.Pop();
            }
            p.Pop();
        }
    }
}
