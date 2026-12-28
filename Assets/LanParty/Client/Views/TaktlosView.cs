using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Discobühne mit allen Tänzern, rechts die Pfeilbahn. Zeitmaß ist die laufende Musik.</summary>
    public sealed class TaktlosView : GameView
    {
        private Taktlos G => (Taktlos)Game;

        private static Mesh _stage, _tile, _ball;
        private float _time = -99;
        private bool _started;
        private byte[] _hit;
        private int _combo, _best, _first;
        private readonly float[] _laneFlash = new float[4], _laneHit = new float[4];
        private Taktlos.Judge _judge;
        private float _judgeAt = -9;
        private readonly float[] _mood = new float[32], _trip = new float[32];
        private readonly Vector3[] _at = new Vector3[32];
        private float _lastSrc, _score;
        private int _late, _early;

        private static readonly Mood Disco = new Mood
        {
            SkyTop = 0x0C0620, SkyMid = 0x2A1156, SkyLow = 0x0C0620, Sun = 0xFFE6FF, AmbTop = 0xA88CF0, AmbLow = 0x5A3A8C,
            Fog = 0x1A0C3A,
            Rim = 0xFF7FE0, SunPower = .62f, AmbPower = .5f, FogDensity = .012f, FogStart = 24, RimPower = .4f, Bloom = .75f,
            Threshold = .9f,
            Vignette = .7f, SunDir = new Vector3(-.3f, -1, .5f)
        };

        public override Mood Mood => Disco;
        public override string Music => null;
        private float View => _time - Settings.AudioOffset / 1000f;
        private float Beat => Mathf.Max(0, _time) * G.Song.Bpm / 60f;

        private static void Prepare()
        {
            if (_stage != null) return;
            var k = new MeshKit();
            k.Paint(0x2A1A5E).At(0, -.7f, 2).Box(34, 1.1f, 20, .2f);
            k.Paint(0x1A1040).At(0, -1.6f, 0).Box(90, .8f, 70, .1f);
            k.Paint(0x35205E).At(0, 6, 13).Box(60, 16, .6f, .1f);
            for (int i = 0; i < 9; i++)
                for (int j = 0; j < 4; j++)
                    k.Paint(Conv.Hue(i / 9f + j * .1f, .8f, .6f), 0, .16f).At(-16 + i * 4, 1.5f + j * 3, 12.55f).Box(3.2f, 2.2f, .2f, .2f);
            foreach (int s in new[] { -1, 1 })
            {
                k.At(s * 14.8f, -.15f, 5, s * 18);
                Props.Speaker(k, 2.6f, s < 0 ? 0xFF4FD8 : 0x35E0FF);
                k.At(s * 14.8f, 4f, 5, s * 18);
                Props.Speaker(k, 1.7f, s < 0 ? 0xFFD93B : 0x8CF23B);
            }
            k.Paint(0x8A80B8).At(0, 11, 1).Rot(0, 0, 90).Move(0, -17, 0).Cyl(.16f, .16f, 34, 10, .02f);
            k.At(0, 11.8f, 1).Rot(0, 0, 90).Move(0, -17, 0).Cyl(.16f, .16f, 34, 10, .02f);
            for (int i = -8; i <= 8; i++)
                k.At(i * 2, 11.4f, 1, 0).Rot(0, 0, i % 2 == 0 ? 45 : -45).Box(.12f, 1.1f, .12f, .02f, 1);
            for (int i = -3; i <= 3; i++)
            {
                k.Paint(0x1B1238).At(i * 4.4f, 10.4f, 1).Rot(24, i * -9, 0).Cyl(.5f, .32f, .9f, 14, .05f);
                k.Paint(Conv.Hue(i / 7f + .5f, .6f, 1), 0, 2.4f).At(i * 4.4f, 10.4f, 1).Rot(24, i * -9, 0).Cyl(.44f, .44f, .03f, 14, 0);
            }
            _stage = k.Build("Disco");
            _tile = new MeshKit().Paint(0xFFFFFF, 1).Box(1.9f, .24f, 1.9f, .1f, 2).Build("Tanzplatte");
            k = new MeshKit();
            for (int y = 0; y < 9; y++)
            {
                float a = (y + .5f) / 9 * Mathf.PI;
                int n = Mathf.Max(4, Mathf.RoundToInt(Mathf.Sin(a) * 18));
                for (int i = 0; i < n; i++)
                {
                    float b = i * 6.2832f / n;
                    var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    k.Paint((i + y) % 3 == 0 ? 0xFFFFFF : 0xC5D2F0, 0, (i * 7 + y * 3) % 5 == 0 ? .9f : .1f).Home();
                    k.M = Matrix4x4.TRS(d, Quaternion.LookRotation(d), Vector3.one);
                    k.Box(.3f, .3f, .06f, .03f, 1);
                }
            }
            _ball = k.Build("Discokugel");
        }

        public override void Begin()
        {
            Prepare();
            _hit = new byte[G.Song.Times.Length];
            int n = Game.Setup.Count, me = Me, i = 0;
            int cols = n <= 8 ? Mathf.Max(3, n) : n <= 18 ? 6 : 8;
            foreach (int s in Game.Setup.Slots)
            {
                if (s == me)
                {
                    _at[s] = new Vector3(0, 0, -3.2f);
                    continue;
                }
                int row = i / cols, col = i % cols;
                int inRow = Mathf.Min(cols, n - (me >= 0 ? 1 : 0) - row * cols);
                _at[s] = new Vector3((col - (inRow - 1) / 2f) * (n > 18 ? 2.1f : 2.5f) + (row % 2) * .5f, row * .35f, -.6f + row * 2.1f);
                i++;
            }
            _started = false;
            _first = 0;
        }

        public override void End() { }

        public override void Frame()
        {
            float server = G.SongTime(Tick);
            var src = Sound.MusicSource;
            bool fast = S.Speed == GameSpeed.Fast;    // beim Vorspulen schweigt die Musik, die Noten laufen nach der Serverzeit
            if (!_started)
            {
                _time = server;
                if (server >= 0 && S.Phase == Phase.Playing)
                {
                    Sound.Music(G.Song.Clip, false, .02f, 1.25f);
                    src = Sound.MusicSource;
                    if (src != null && src.clip != null && server > .03f && server < G.Song.Length) src.time = server;
                    _started = true;
                    _lastSrc = -1;
                }
            }
            else if (!S.Paused)
            {
                _time += fast ? Dt * GameSpeed.Fast : Dt;
                if (!fast && src != null && src.isPlaying && src.time > 0)
                {
                    if (Mathf.Abs(src.time - _lastSrc) > .0001f)
                    {
                        _lastSrc = src.time;
                        float d = src.time - _time;
                        _time += Mathf.Abs(d) > .08f ? d : d * .12f;
                    }
                    if (Mathf.Abs(src.time - server) > .22f && server < G.Song.Length - 1)
                    {
                        src.time = Mathf.Max(0, server);
                        _time = server;
                    }
                }
                else
                {
                    float d = server - _time;
                    _time += Mathf.Abs(d) > .1f ? d : d * .1f;
                }
            }

            if (src != null)
            {
                if ((S.Paused || fast) && src.isPlaying) src.Pause();
                else if (!S.Paused && !fast && _started && !src.isPlaying && server < G.Song.Length - 1 && server > 0)
                    src.UnPause();
            }
            if (Me >= 0 && Live && !App.I.PauseOpen)
                for (int l = 0; l < 4; l++)
                    if (In.ArrowDown[l]) Press(l);
            while (Me >= 0 && _first < _hit.Length && View > G.Song.Times[_first] + Taktlos.WinOkay)
            {
                if (_hit[_first] == 0)
                {
                    _hit[_first] = 9;
                    Judged(Taktlos.Judge.Miss);
                }
                _first++;
            }
            Stage();
        }

        private void Press(int lane)
        {
            _laneFlash[lane] = 1;
            float now = View;
            int pick = -1;
            float best = Taktlos.WinOkay;
            for (int i = _first; i < _hit.Length && G.Song.Times[i] < now + .3f; i++)
            {
                if (G.Song.Lanes[i] != lane || _hit[i] != 0) continue;
                float d = Mathf.Abs(now - G.Song.Times[i]);
                if (d < best)
                {
                    best = d;
                    pick = i;
                }
            }
            if (pick < 0)
            {
                Net.Command(w => w.Byte(1));
                Sound.Play("notemiss", .5f);
                Judged(Taktlos.Judge.Stray);
                return;
            }

            float off = now - G.Song.Times[pick];
            var j = Taktlos.Rate(off);
            _hit[pick] = (byte)j;
            if (j != Taktlos.Judge.Perfect)
            {
                if (off > 0) _late++;
                else _early++;
            }
            Net.Command(w =>
            {
                w.Byte(0);
                w.UShort(pick);
                w.Short(Mathf.RoundToInt(off * 1000));
            });
            _laneHit[lane] = 1;
            Sound.Play("note", .22f, 1 + lane * .06f, 0);
            Judged(j);
        }

        private void Judged(Taktlos.Judge j)
        {
            _judge = j;
            _judgeAt = T;
            if (j == Taktlos.Judge.Miss || j == Taktlos.Judge.Stray)
            {
                if (_combo >= 10) Sound.Play("lose", .4f);
                _combo = 0;
            }
            else
            {
                _combo++;
                _best = Mathf.Max(_best, _combo);
                if (_combo % 25 == 0)
                {
                    Sound.Play("cheer", .4f);
                    Fx.Confetti(_at[Me] + Vector3.up * 2, 40, 8);
                }
            }
        }

        private void Stage()
        {
            float beat = Beat, frac = Mathf.Repeat(beat, 1), pulse = Mathf.Exp(-frac * 5);
            Gfx.Static(_stage);
            int ib = Mathf.FloorToInt(beat);
            for (int x = 0; x < 13; x++)
                for (int z = 0; z < 7; z++)
                {
                    int h = (x * 7 + z * 13 + ib * 5) % 11;
                    bool lit = h < 5;
                    var c = Conv.Hue((x + z) * .05f + ib * .09f + h * .02f, .75f, lit ? 1 : .32f);
                    Gfx.Draw(_tile, new Vector3((x - 6) * 2, -.13f, -5.4f + z * 2), Quaternion.identity, Vector3.one, c,
                        lit ? .25f + pulse * .75f : .02f);
                }

            var bp = new Vector3(0, 8.6f, 1);
            Gfx.Draw(_ball, bp, Quaternion.Euler(0, T * 40, 0), Vector3.one * 1.15f, Color.white.A(0), pulse * .4f);
            for (int i = 0; i < 26; i++)
            {
                float a = i * 2.39996f + T * .5f, d = 3 + i % 7 * 1.7f;
                Gfx.Decal(new Vector3(Mathf.Cos(a) * d * 1.4f, .02f, Mathf.Sin(a) * d * .7f + 1), .7f, .7f, Conv.Hue(i / 26f, .35f, 1).A(.5f),
                    Gfx.Shape.Soft, 0, true, 0, 1.6f);
            }
            for (int i = -3; i <= 3; i++)
            {
                var from = new Vector3(i * 4.4f, 10.3f, 1);
                var to = new Vector3(Mathf.Sin(T * .9f + i) * 9, 0, 1 + Mathf.Cos(T * .7f + i * 1.3f) * 4);
                var dir = to - from;
                var m = Matrix4x4.TRS((from + to) / 2, Quaternion.LookRotation(Vector3.Cross(dir, W.Cam.transform.right), -dir),
                    new Vector3(2.6f, dir.magnitude, 1));
                Gfx.Panel(m, Conv.Hue(i / 7f + .5f + ib * .07f, .7f, 1).A(.10f + pulse * .07f), Gfx.Shape.Soft, true, 1.3f);
                Gfx.Decal(to + Vector3.up * .03f, 3.4f, 3.4f, Conv.Hue(i / 7f + .5f + ib * .07f, .6f, 1).A(.35f), Gfx.Shape.Soft, 0, true, 0, 1.2f);
            }

            foreach (int s in Game.Setup.Slots)
            {
                if (Player(s) == null) continue;
                bool me = IsMe(s);
                int cb = me ? _combo : G.Combo[s];
                _mood[s] = Mathf.Lerp(_mood[s], Mathf.Clamp01(.35f + cb / 24f), 1 - Mathf.Exp(-3 * Dt));
                _trip[s] = Mathf.Max(0, _trip[s] - Dt * 2.4f);
                var a = ActorPose.At(_at[s], 180);
                a.Dance = _time > 0 ? _mood[s] * (1 - _trip[s]) : .15f;
                a.Beat = beat + (s % 2) * .5f;
                a.Stun = _trip[s] > .3f ? 1 : 0;
                a.Cheer = cb >= 20 && ib % 4 == s % 4 ? 1 : 0;
                a.Scale = me ? 1.35f : 1;
                if (me) a.Edge = Conv.Hex(0xFFF3B0);
                a.Blink = Mathf.Repeat(T + s, 3) < .1f;
                Actors.Draw(Look(s), a, T);
                Actors.Blob(_at[s] + Vector3.up * .01f, 0);
                if (cb >= 15)
                {
                    float q = T * 3 + s;
                    Gfx.Sprite(_at[s] + new Vector3(Mathf.Cos(q) * .7f, 1.2f + Mathf.Sin(q * 1.7f) * .5f, Mathf.Sin(q) * .7f), .4f, Pal.Gold.A(.9f),
                        Gfx.Shape.Star, 2);
                }
            }
            W.Fov = 40;
            float sway = Mathf.Sin(T * .25f) * 1.2f;
            W.Aim(new Vector3(2.9f + sway, 4.2f + pulse * .06f, -15.5f), new Vector3(2.9f, 2.7f, 0), Dt, 5);
        }

        protected override void OnCue(in Cue c)
        {
            if (c.Type != 1 || IsMe(c.Slot)) return;
            var j = (Taktlos.Judge)(int)c.Value;
            if (j == Taktlos.Judge.Miss || j == Taktlos.Judge.Stray) _trip[c.Slot] = .7f;
            else if (j == Taktlos.Judge.Perfect && Random.value < .3f)
                Fx.Stars(_at[c.Slot] + Vector3.up * 1.8f, Pal.Gold, 2, 2, .1f);
        }

        private static readonly string[] Words = { "", "Perfekt!", "Super", "Okay", "Verpasst", "Daneben" };
        private static readonly Color[] Cols = { Color.white, Pal.Yellow, Pal.Lime, Pal.Cyan, Pal.Red, Pal.Red };

        public override void Hud(Painter p)
        {
            Ranking(p, s => new RankRow { Key = G.Score[s], Text = G.Score[s].ToString() }, 9, 130);
            p.Circle(38, 70, 9, Pal.Pink);
            p.Circle(62, 65, 9, Pal.Pink);
            p.Rect(43, 42, 5, 29, Pal.Pink);
            p.Rect(67, 37, 5, 29, Pal.Pink);
            p.Quad(new Vector2(43, 42), new Vector2(72, 36), new Vector2(72, 46), new Vector2(43, 52), Pal.Pink);
            p.Text(G.Song.Name, 90, 60, 34, Color.white, Align.Left, Typeface.Title, 6);
            float len = G.Song.Length;
            p.Bar(26, 94, 292, 12, Mathf.Clamp01(_time / len), Pal.Pink, Pal.Night.A(.7f));

            const float lane = 128;
            float hw = lane * 4, x0 = p.W - 70 - hw, hitY = 826;
            float beat = Beat, pulse = Mathf.Exp(-Mathf.Repeat(beat, 1) * 5);
            p.RectV(x0 - 14, 0, hw + 28, 1080, Pal.Night.A(.55f), Pal.Night.A(.86f));
            p.Rect(x0 - 18, 0, 6, 1080, Pal.Pink.A(.6f + pulse * .4f));
            p.Rect(x0 + hw + 12, 0, 6, 1080, Pal.Cyan.A(.6f + pulse * .4f));
            for (int i = 1; i < 4; i++) p.Rect(x0 + i * lane - 1, 0, 2, 1080, Color.white.A(.08f));
            const float speed = 520;

            for (int i = 0; i < 9; i++)
            {
                float bt = (Mathf.Floor(View * G.Song.Bpm / 60f) + i) * 60f / G.Song.Bpm;
                float y = hitY - (bt - View) * speed;
                if (y > 0 && y < 1080) p.Rect(x0, y - 1.5f, hw, 3, Color.white.A(.09f));
            }
            for (int l = 0; l < 4; l++)
            {
                _laneFlash[l] = Mathf.Max(0, _laneFlash[l] - Dt * 7);
                _laneHit[l] = Mathf.Max(0, _laneHit[l] - Dt * 4);
                float cx = x0 + (l + .5f) * lane;
                var c = Icons.ArrowColor(l);
                if (_laneFlash[l] > 0) p.RectV(cx - lane / 2, hitY - 420, lane, 420, c.A(0), c.A(.3f * _laneFlash[l]));
                float s = 47 * (1 + pulse * .05f - _laneFlash[l] * .12f);
                p.Circle(cx, hitY, 58, Pal.Night.A(.75f));
                p.Ring(cx, hitY, 58, 5, Conv.Mix(c, Color.white, _laneFlash[l] * .6f).A(.55f + _laneFlash[l] * .45f));
                Icons.Arrow(p, l, cx, hitY, s * .8f, Conv.Mix(Conv.Hex(0x6A5AA0), Color.white, _laneFlash[l]));
                if (_laneHit[l] > 0) p.Ring(cx, hitY, 58 + (1 - _laneHit[l]) * 60, 12 * _laneHit[l], c.A(_laneHit[l]));
            }
            for (int i = Mathf.Max(0, _first - 6); i < _hit.Length; i++)
            {
                float dt = G.Song.Times[i] - View;
                if (dt > 1.8f) break;
                int st = _hit[i];
                if (st != 0 && st != 9) continue;
                float y = hitY - dt * speed;
                if (y > 1130) continue;
                int l = G.Song.Lanes[i];
                float cx = x0 + (l + .5f) * lane;
                var c = st == 9 ? Conv.Hex(0x5A4F78) : Icons.ArrowColor(l);
                p.Push();
                if (st == 9) p.Alpha(.6f);
                p.Circle(cx, y, 54, Pal.Ink);
                p.Circle(cx, y, 49, Conv.Mix(c, Color.black, .28f));
                p.Circle(cx, y - 3, 45, c);
                Icons.Arrow(p, l, cx, y - 2, 37, Color.white);
                p.Pop();
            }
            float ja = T - _judgeAt;
            float mx = x0 + hw / 2;
            if (ja < .7f && _judge != Taktlos.Judge.None)
            {
                float k = Ease.OutBack(ja / .14f);
                p.Push();
                p.Alpha(Mathf.Clamp01((.7f - ja) * 4));
                p.ScaleAt(mx, 950, k);
                p.Title(Words[(int)_judge], mx, 950, 58, Cols[(int)_judge]);
                p.Pop();
            }
            if (_combo >= 4)
            {
                float k = 1 + Mathf.Clamp01(1 - ja * 6) * .2f;
                p.Push();
                float sx = x0 - 150;
                p.ScaleAt(sx, 780, k);
                p.Title(_combo.ToString(), sx, 780, 130, _combo >= 40 ? Pal.Pink : _combo >= 20 ? Pal.Gold : Color.white);
                p.Text("Serie", sx, 864, 32, Pal.Soft, Align.Center, null, 5, Pal.Night);
                p.Pop();
            }

            if (Me < 0) Hint(p, "Du bist nächste Runde dabei.", 1, Pal.Soft);
            else
            {
                _score = Mathf.Lerp(_score, G.Score[Me], 1 - Mathf.Exp(-8 * Dt));
                p.Text(Mathf.RoundToInt(_score).ToString(), mx, 1034, 46, Pal.Yellow, Align.Center, Typeface.Title, 6);
                if (_time < 4)
                    p.Text("Pfeiltasten oder WASD", mx, 480, 34, Color.white, Align.Center, null, 6, Pal.Night);
                int d = _late - _early;
                if (_late + _early > 14 && Mathf.Abs(d) > (_late + _early) * .7f)
                    p.Text(d > 0
                            ? "Du bist oft etwas zu spät (Ton-Versatz in den Einstellungen)"
                            : "Du bist oft etwas zu früh (Ton-Versatz in den Einstellungen)",
                        26, 1050, 22, Pal.Dim);
            }
        }
    }
}
