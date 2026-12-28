using System;
using System.Collections.Generic;
using LanParty.Core;
using LanParty.Net;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;
using Pose = LanParty.Core.Pose;

namespace LanParty.Client
{
    /// <summary>
    /// Darstellung und Steuerung eines Minispiels. Die Regeln stehen in der zugehörigen Klasse in Core/Games; hier wird
    /// nur gezeichnet, gehört und Eingabe weitergereicht. Neue Spiele: ableiten und in <see cref="Views"/> eintragen.
    /// </summary>
    public abstract class GameView
    {
        public Minigame Game;

        protected GameClient Net => App.I.Net;
        protected SessionState S => Net.Session;
        protected World W => World.I;

        protected float Dt, T;

        protected int Me => Game.LocalSlot;
        public virtual Mood Mood => Mood.Day;
        public virtual string Music => "party";
        public virtual float MusicScale => 1;

        /// <summary>Mauszeiger einfangen (Kamera folgt der Maus).</summary>
        public virtual bool LockCursor => false;

        /// <summary>Rein zweidimensionales Spiel: die 3D-Kamera zeigt nichts.</summary>
        public virtual bool Flat => false;

        /// <summary>true, solange Eingaben zählen.</summary>
        public bool Live => S != null && (S.Phase == Phase.Playing || S.Phase == Phase.Lobby) && !S.Paused;
        protected float Tick => (float)Net.ServerTick;
        protected float RTick => Net.RenderTick;

        /// <summary>Spielzeit in Sekunden, im Countdown 0.</summary>
        protected float Seconds => Mathf.Max(0, Tick * Proto.Dt);

        public virtual void Begin() { }
        public virtual void End() { }

        /// <summary>Eingabe eines Simulationsschritts; danach folgt sofort <see cref="Predict"/>.</summary>
        public virtual void Read(ref InputFrame f) { }

        /// <summary>Wie Read, aber mit losgelassenen Tasten (Pausenmenü offen).</summary>
        public void Read(ref InputFrame f, bool idle)
        {
            Read(ref f);
            if (idle)
            {
                f.MoveX = f.MoveY = 0;
                f.Buttons = 0;
            }
        }

        public virtual void Predict(in InputFrame f) { }
        public virtual void Frame() { }
        public virtual void Hud(Painter p) { }
        protected virtual void OnCue(in Cue c) { }

        public float Alpha;    // Anteil des angebrochenen Simulationsschritts

        public void Run(float dt)
        {
            Dt = dt;
            T += dt;
            foreach (var c in Game.Cues.ToArray()) OnCue(c);
            Game.Cues.Clear();
            Frame();
        }

        // ---- Spieler ----
        protected PlayerInfo Player(int slot) => S?.Get(slot);
        protected string Name(int slot) => Player(slot)?.Name ?? "?";
        protected Avatar Look(int slot) => Player(slot)?.Avatar ?? default;
        protected Color ColorOf(int slot) => Conv.PlayerColor(Look(slot).Color);
        protected bool IsMe(int slot) => slot == Me && Me >= 0;

        // ---- HUD-Bausteine ----
        private struct Note
        {
            public string Text;
            public Color C;
            public float At;
            public float Size;
        }

        private Note _banner;
        private readonly List<Note> _feed = new List<Note>();

        /// <summary>Höhe der Einblendung; Ansichten mit eigener Schrift an dieser Stelle weichen aus.</summary>
        protected virtual float BannerY => 330;

        /// <summary>Große kurze Einblendung in der Bildmitte.</summary>
        protected void Banner(string text, Color c, float size = 92) => _banner = new Note { Text = text, C = c, At = T, Size = size };

        /// <summary>Kurze Meldung am rechten Rand.</summary>
        protected void Feed(string text, Color c)
        {
            _feed.Add(new Note { Text = text, C = c, At = T });
            if (_feed.Count > 6) _feed.RemoveAt(0);
        }

        public void DrawCommon(Painter p)
        {
            float a = T - _banner.At;
            if (_banner.Text != null && a < 1.7f)
            {
                float s = Ease.OutBack(a / .25f) * (1 + a * .03f);
                p.Push();
                p.Alpha(Mathf.Clamp01((1.7f - a) * 3));
                p.ScaleAt(p.W / 2, BannerY, s, Mathf.Sin(a * 9) * 1.5f * Mathf.Clamp01(1 - a));
                p.Title(_banner.Text, p.W / 2, BannerY, _banner.Size, _banner.C, Align.Center, -1, null, p.W - 200);
                p.Pop();
            }

            float y = 230;
            for (int i = _feed.Count - 1; i >= 0; i--)
            {
                var n = _feed[i];
                float age = T - n.At;
                if (age > 4)
                {
                    _feed.RemoveAt(i);
                    continue;
                }
            }
            foreach (var n in _feed)
            {
                float age = T - n.At, o = Ease.OutCubic(age / .25f);
                float w = Typeface.Body.Width(n.Text, 25) + 36;
                p.Push();
                p.Alpha(Mathf.Clamp01((4 - age) * 2) * o);
                p.Rect(p.W - 24 - w + (1 - o) * 80, y - 20, w, 40, Pal.Night.A(.72f), 14);
                p.Text(n.Text, p.W - 42 + (1 - o) * 80, y, 25, n.C, Align.Right);
                p.Pop();
                y += 46;
            }
        }

        /// <summary>Uhr oben in der Mitte; unter 10 s pulsiert sie rot und tickt.</summary>
        protected void Timer(Painter p, float left, string label = null)
        {
            left = Mathf.Max(0, left);
            bool hot = left < 10 && Live;
            float beat = hot ? 1 - Mathf.Repeat(left, 1) : 0;
            float s = 1 + (hot ? Mathf.Exp(-beat * 6) * .16f : 0);
            float x = p.W / 2;
            string t = left >= 60 ? $"{(int)(left / 60)}:{(int)left % 60:00}" : Mathf.CeilToInt(left).ToString();
            if (hot && Mathf.CeilToInt(left) != _lastTick)
            {
                _lastTick = Mathf.CeilToInt(left);
                if (left > .05f) Sound.Play("tick", .8f, left < 4 ? 1.3f : 1);
            }

            p.Push();
            p.ScaleAt(x, 58, s);
            p.Rect(x - 82, 20, 164, 76, Pal.Night.A(.78f), 26);
            p.Frame(x - 82, 20, 164, 76, (hot ? Pal.Red : Color.white).A(.35f), 3, 26);
            p.Title(t, x, 57, 54, hot ? Pal.Red : Color.white);
            p.Pop();
            if (label != null) p.Text(label, x, 118, 24, Pal.Soft, Align.Center, null, 5, Pal.Night);
        }

        private int _lastTick;

        protected struct RankRow
        {
            public int Slot;
            public double Key;
            public string Text;
            public bool Out;
        }

        private readonly List<RankRow> _rows = new List<RankRow>();

        /// <summary>Kompakte Live-Rangliste links; bei vielen Spielern nur die Spitze und die eigene Zeile.</summary>
        protected void Ranking(Painter p, Func<int, RankRow> row, int max = 8, float top = 150, float left = 0)
        {
            _rows.Clear();
            foreach (int s in Game.Setup.Slots)
                if (Player(s) != null)
                {
                    var r = row(s);
                    r.Slot = s;
                    _rows.Add(r);
                }
            _rows.Sort((a, b) => a.Out != b.Out ? a.Out.CompareTo(b.Out) : a.Key != b.Key ? b.Key.CompareTo(a.Key) : a.Slot.CompareTo(b.Slot));
            int mine = _rows.FindIndex(r => IsMe(r.Slot));
            float y = top;
            int place = 0;
            double last = double.NaN;
            p.Push();
            p.Move(left, 0);

            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (r.Key != last || r.Out) place = i + 1;
                last = r.Key;
                bool show = i < max || i == mine;
                if (!show) continue;
                if (i == mine && i > max)
                {
                    p.Text("· · ·", 60, y + 6, 26, Pal.Soft.A(.7f), Align.Left);
                    y += 26;
                }
                float yy = Ui.Anim("rk" + r.Slot, y, 12, y);
                bool me = i == mine;
                p.Push();
                p.Alpha(r.Out ? .5f : 1);
                p.Rect(20, yy, 302, 42, me ? Pal.Yellow.A(.92f) : Pal.Night.A(.62f), 13);
                var ink = me ? Pal.Ink : Color.white;
                p.Text(place.ToString(), 44, yy + 21, 24, me ? Pal.Ink : Pal.Place(place), Align.Center, Typeface.Title);
                Ui.Face(Look(r.Slot), 84, yy + 21, 18, false);
                p.Text(Name(r.Slot), 108, yy + 21, 23, ink, Align.Left, null, 0, null, 0, 118);
                p.Text(r.Text, 310, yy + 21, 23, me ? Pal.Ink : Pal.Yellow, Align.Right, null, 0, null, 0, 84);
                if (r.Out) p.Line(36, yy + 21, 226, yy + 21, 3, ink.A(.7f));
                p.Pop();
                y += 47;
            }
            p.Pop();
        }

        protected void Hearts(Painter p, float cx, float y, int have, int max)
        {
            for (int i = 0; i < max; i++)
            {
                float x = cx + (i - (max - 1) / 2f) * 58;
                bool on = i < have;
                float k = Ui.Anim("herz" + i, on ? 1 : .72f, 10, 1);
                Icons.Heart(p, x, y, 25 * k + 2, Pal.Ink.A(.85f));
                Icons.Heart(p, x, y, 21 * k, on ? Pal.Red : Conv.Hex(0x5A4A7E));
            }
        }

        /// <summary>Kleines Schild oben in der Mitte (Restspieler, Etappe ...).</summary>
        protected void Pill(Painter p, string text, float y = 58, float size = 36, Color? c = null)
        {
            float w = Typeface.Title.Width(text, size) + 64;
            p.Rect(p.W / 2 - w / 2, y - size * .95f, w, size * 1.9f, Pal.Night.A(.78f), size * .8f);
            p.Frame(p.W / 2 - w / 2, y - size * .95f, w, size * 1.9f, Color.white.A(.16f), 3, size * .8f);
            p.Title(text, p.W / 2, y - 1, size, c ?? Color.white, Align.Center, 0);
        }

        /// <summary>Hinweis unten in der Mitte.</summary>
        protected void Hint(Painter p, string text, float alpha = 1, Color? c = null)
        {
            if (alpha <= .01f) return;
            float w = Typeface.Body.Width(text, 30) + 60;
            p.Push();
            p.Alpha(alpha);
            p.Rect(p.W / 2 - w / 2, 978, w, 58, Pal.Night.A(.78f), 22);
            p.Text(text, p.W / 2, 1007, 30, c ?? Color.white, Align.Center);
            p.Pop();
        }

        /// <summary>Namensschild über einer Figur. Eigene Figur bekommt einen Pfeil.</summary>
        protected void Tag(Painter p, int slot, Vector3 head, float alpha = 1, string extra = null, float maxDist = 45)
        {
            var s = W.ToScreen(head);
            if (s.z < .5f || s.x < -100 || s.x > p.W + 100) return;
            bool me = IsMe(slot);
            if (!me && s.z > maxDist) return;
            float k = Mathf.Clamp(11f / Mathf.Max(4, s.z) * (W.Ortho ? 1.1f : 1), .55f, 1.05f);
            if (W.Ortho) k = .8f;
            if (!me) alpha *= Mathf.Clamp01((maxDist - s.z) / 8f);
            p.Push();
            p.Alpha(alpha);
            if (me)
            {
                float b = Mathf.Abs(Mathf.Sin(T * 4)) * 9;
                p.Tri(s.x - 15, s.y - 26 - b, s.x + 15, s.y - 26 - b, s.x, s.y - 4 - b, Pal.Ink);
                p.Tri(s.x - 11, s.y - 24 - b, s.x + 11, s.y - 24 - b, s.x, s.y - 9 - b, Pal.Yellow);
                p.Text(extra ?? "", s.x, s.y - 46 - b, 28, Pal.Yellow, Align.Center, Typeface.Title, 5);
            }
            else
            {
                p.Text(Name(slot), s.x, s.y - 12, 26 * k, Color.white, Align.Center, null, 4.5f * k, Conv.Mix(ColorOf(slot), Pal.Ink, .72f));
                if (extra != null)
                    p.Text(extra, s.x, s.y - 40 * k, 26 * k, Pal.Yellow, Align.Center, Typeface.Title, 4.5f * k);
            }
            p.Pop();
        }

        /// <summary>Zuschauerhinweis, wenn man ausgeschieden ist oder erst später dazukam.</summary>
        protected void SpectateBar(Painter p, int target, string why)
        {
            string t = target >= 0 ? $"{why}  Du siehst {Name(target)} zu." : why;
            Hint(p, t, 1, Pal.Soft);
            if (target >= 0)
                p.Text("A / D: anderen Spieler ansehen", p.W / 2, 1056, 22, Pal.Dim, Align.Center, null, 4, Pal.Night);
        }

        private Vector2 _aim = new Vector2(960, 540);

        /// <summary>
        /// Schräge Draufsicht, bei der ein Feld von 2·hx × 2·hz Metern vollständig neben der Rangliste und unter der Kopfzeile
        /// Platz hat – egal bei welchem Seitenverhältnis. follow lässt das Bild ein wenig mit der eigenen Figur mitgehen.
        /// </summary>
        protected void FrameArena(float hx, float hz, float pitch, float fov, Vector3 follow, float leftUi = 336, float topUi = 112,
            float bottomUi = 34, float rightUi = 24)
        {
            float w = Screen.width * 1080f / Mathf.Max(1, Screen.height), tv = Mathf.Tan(fov * .5f * Mathf.Deg2Rad), th = tv * w / 1080f,
                sin = Mathf.Sin(pitch * Mathf.Deg2Rad), cos = Mathf.Cos(pitch * Mathf.Deg2Rad);
            float l = -1 + 2 * leftUi / w, r = 1 - 2 * rightUi / w, b = -1 + bottomUi / 540f, t = 1 - topUi / 540f, ox = 0, oy = 0, lo = 1,
                hi = 400;
            for (int i = 0; i < 26; i++)
            {
                float d = (lo + hi) / 2;
                ox = oy = 0;
                float x0 = 0, x1 = 0, y0 = 0, y1 = 0;
                for (int k = 0; k < 4; k++)
                {
                    float dn = d - hz * cos, df = d + hz * cos;
                    if (dn < .5f) break;
                    x0 = (-hx - ox) / (dn * th);
                    x1 = (hx - ox) / (dn * th);
                    y0 = (-hz * sin - oy) / (dn * tv);
                    y1 = (hz * sin - oy) / (df * tv);
                    ox += ((x0 + x1) - (l + r)) * .5f * dn * th;
                    oy += ((y0 + y1) - (b + t)) * .5f * d * tv;
                }

                bool fits = d - hz * cos > .5f && x1 - x0 <= r - l && y1 - y0 <= t - b;
                if (fits) hi = d;
                else lo = d;
            }
            W.Fov = fov;
            var q = Quaternion.Euler(pitch, 0, 0);
            var off = q * new Vector3(ox, oy, 0) + follow;
            W.Aim(off - q * Vector3.forward * hi, off, Dt, 4);
        }

        /// <summary>Zeigerposition auf der 2D-Ebene: Maus oder – mit Controller – vom rechten Stick bewegt.</summary>
        protected Vector2 AimPoint()
        {
            if (LanParty.Client.In.Pad)
            {
                var l = LanParty.Client.In.Look;
                _aim += new Vector2(l.x, -l.y) * 7;
                float w = Screen.width * 1080f / Mathf.Max(1, Screen.height);
                _aim = new Vector2(Mathf.Clamp(_aim.x, 0, w), Mathf.Clamp(_aim.y, 0, 1080));
            }
            else _aim = LanParty.Client.In.Pointer;
            return _aim;
        }

        /// <summary>Klick oder rechter Trigger in diesem Bild.</summary>
        protected static bool Fire => LanParty.Client.In.CDown;

        private int _spec = -1;
        private float _specAt;

        /// <summary>Wem folgt die Kamera? Sich selbst, solange man dabei ist, sonst einem anderen (umschaltbar).</summary>
        protected int CameraTarget(Func<int, bool> alive)
        {
            if (Me >= 0 && alive(Me)) return Me;
            var l = new List<int>();
            foreach (int s in Game.Setup.Slots)
                if (alive(s) && Player(s) != null) l.Add(s);
            if (l.Count == 0) return Me >= 0 ? Me : Game.Setup.Count > 0 ? Game.Setup.Slots[0] : -1;
            int i = l.IndexOf(_spec);
            if (i < 0)
            {
                i = 0;
                _spec = l[0];
            }
            if (T > _specAt && Mathf.Abs(LanParty.Client.In.Move.X) > .6f)
            {
                i = (i + (LanParty.Client.In.Move.X > 0 ? 1 : l.Count - 1)) % l.Count;
                _spec = l[i];
                _specAt = T + .3f;
            }
            return _spec;
        }

        protected bool Watching(Func<int, bool> alive) => Me < 0 || !alive(Me);
    }

    /// <summary>Gemeinsame Darstellung aller Spiele mit laufenden Figuren.</summary>
    public abstract class WalkView : GameView
    {
        protected WalkGame WG => (WalkGame)Game;

        protected readonly ActorAnim[] Anims = new ActorAnim[32];
        protected readonly Vector3[] Shown = new Vector3[32];
        protected readonly Vector3[] ShownVel = new Vector3[32];
        protected readonly Pose[] Poses = new Pose[32];
        protected float CamYaw, CamPitch = 22;
        private readonly float[] _outAt = new float[32];
        private readonly bool[] _dashPrev = new bool[32], _airPrev = new bool[32];

        protected WalkView()
        {
            for (int i = 0; i < 32; i++) Anims[i] = new ActorAnim();
        }

        public override void Begin()
        {
            for (int i = 0; i < 32; i++)
            {
                Anims[i].Reset();
                _outAt[i] = -99;
            }
        }

        /// <summary>Kamera dreht sich mit Maus/Stick um die Figur, Laufrichtung ist relativ dazu.</summary>
        protected virtual bool OrbitCam => false;

        public override void Read(ref InputFrame f)
        {
            var m = LanParty.Client.In.Move;
            if (OrbitCam)
            {
                float a = CamYaw * Mathf.Deg2Rad;
                var fwd = V2.FromHeading(a);
                var right = new V2(fwd.Y, -fwd.X);
                m = right * m.X + fwd * m.Y;
            }
            f.SetMove(m);
            if (m.SqrLen > .01f) f.SetAim(m.Heading);
            f.Set(InputFrame.A, LanParty.Client.In.A);
            f.Set(InputFrame.B, LanParty.Client.In.B || !WG.Tune.CanJump && LanParty.Client.In.A);
        }

        public override void Predict(in InputFrame f) => WG.Mine.Step(f);

        /// <summary>Positionen aller Figuren für dieses Bild bestimmen (eigene vorhergesagt, fremde interpoliert).</summary>
        protected void UpdatePoses()
        {
            WG.Mine.Relax(Dt);
            foreach (int s in Game.Setup.Slots)
            {
                Pose q;
                if (IsMe(s) && WG.Mine.Active)
                {
                    var b = WG.Mine.Current;
                    q = new Pose
                    {
                        Pos = WG.Mine.View(Alpha), Vel = b.Vel, Yaw = b.Yaw, Flags = (byte)(b.Flags | (WG.Tracks[s].Last.Flags & ~7)),
                        Extra = WG.Tracks[s].Last.Extra, Valid = true
                    };
                }
                else q = WG.Tracks[s].Sample(RTick);

                Poses[s] = q;
                if (!q.Valid) continue;
                Shown[s] = q.Pos.U();
                ShownVel[s] = q.Vel.U();
                bool dash = (q.Flags & Body.Dash) != 0, air = (q.Flags & Body.Ground) == 0;
                if (WG.Alive[s])
                {
                    if (dash && !_dashPrev[s])
                    {
                        Sound.At("dash", Shown[s], IsMe(s) ? .7f : .4f);
                        Fx.Puff(Shown[s] + Vector3.up * .3f, Color.white, 5, 2, .2f);
                    }
                    if (air && !_airPrev[s] && q.Vel.Y > 2 && WG.Tune.CanJump)
                        Sound.At("jump", Shown[s], IsMe(s) ? .6f : .28f, 1 + (s % 5) * .04f);
                    if (!air && _airPrev[s])
                    {
                        Sound.At("land", Shown[s], IsMe(s) ? .55f : .25f);
                        Fx.Puff(Shown[s], Dust, 5, 1.6f, .18f, .4f);
                    }
                }
                _dashPrev[s] = dash;
                _airPrev[s] = air;
            }
        }

        protected virtual Color Dust => Conv.Hex(0xF3E9DA);
        protected virtual void Tweak(int slot, ref ActorPose p) { }
        protected virtual float GroundY(Vector3 p) => 0;
        protected bool Visible(int s) => WG.Alive[s] && Poses[s].Valid;

        protected void DrawActors(bool blobs = true)
        {
            foreach (int s in Game.Setup.Slots)
            {
                if (!Visible(s) || Player(s) == null) continue;
                var q = Poses[s];
                var a = Anims[s].Step(Shown[s], q.Yaw, q.Vel.U(), (q.Flags & Body.Ground) != 0, WG.Tune.Speed, Dt);
                a.Dash = (q.Flags & Body.Dash) != 0;
                a.Stun = (q.Flags & Body.Stun) != 0 ? 1 : 0;
                a.Swim = 0;
                if (IsMe(s)) a.Edge = Conv.Hex(0xFFF3B0);
                Tweak(s, ref a);
                Actors.Draw(Look(s), a, T);
                if (a.Stun > 0)
                    for (int i = 0; i < 3; i++)
                    {
                        float an = T * 5 + i * 2.1f;
                        Gfx.Draw(Gfx.StarMesh, a.Pos + new Vector3(Mathf.Cos(an) * .55f, 1.75f, Mathf.Sin(an) * .55f),
                            Quaternion.Euler(0, T * 200, 0), Vector3.one * .13f, Pal.Yellow, .5f, 0, false);
                    }
                if (blobs)
                {
                    float g = GroundY(Shown[s]);
                    if (g > -500) Actors.Blob(new Vector3(Shown[s].x, g, Shown[s].z), Mathf.Max(0, Shown[s].y - g));
                }
            }
        }

        protected void DrawTags(Painter p, float alpha = 1, Func<int, string> extra = null, float dist = 40)
        {
            foreach (int s in Game.Setup.Slots)
                if (Visible(s) && Player(s) != null)
                    Tag(p, s, Shown[s] + Vector3.up * 1.95f, alpha, extra?.Invoke(s), dist);
        }

        protected override void OnCue(in Cue c)
        {
            if (c.Type == WalkGame.CueBump)
            {
                var at = c.Pos.U() + Vector3.up * .9f;
                Sound.At("bump", at, IsMe(c.Slot) || IsMe(c.Other) ? 1 : .5f);
                Fx.Stars(at, Pal.Yellow, 6, 5);
                Fx.Flash(at, Color.white, 2.2f, .14f);
                if (IsMe(c.Other))
                {
                    W.Shake(.4f);
                    Sound.Play("hurt", .6f);
                }
                else if (IsMe(c.Slot)) W.Shake(.16f);
            }
            else if (c.Type == WalkGame.CueOut)
            {
                _outAt[c.Slot] = T;
                Sound.At("out", c.Pos.U(), IsMe(c.Slot) ? .9f : .5f, 1 + (c.Slot % 6) * .05f);
                if (IsMe(c.Slot)) Banner("Raus!", Pal.Red);
                Feed(Name(c.Slot) + " ist raus", ColorOf(c.Slot));
            }
            else if (c.Type == WalkGame.CueBack)
            {
                Fx.Ring(c.Pos.U(), Pal.Cyan, 2.4f);
            }
        }

        /// <summary>Verfolgerkamera hinter der Figur; Maus oder Stick dreht.</summary>
        protected void OrbitCamera(Vector3 target, float dist, float height, float minPitch, float maxPitch, float speed = 14)
        {
            // Spielen nur noch Bots, ist der Mauszeiger frei und dreht die Kamera nicht mehr
            if ((Live || S.Phase == Phase.Countdown) && (LanParty.Client.In.Pad || !S.OnlyBots))
            {
                CamYaw += LanParty.Client.In.Look.x;
                CamPitch = Mathf.Clamp(CamPitch - LanParty.Client.In.Look.y, minPitch, maxPitch);
            }
            var q = Quaternion.Euler(CamPitch, CamYaw, 0);
            var look = target + Vector3.up * height;
            W.Aim(look - q * Vector3.forward * dist, look, Dt, speed);
        }
    }

    /// <summary>Zuordnung Minispiel → Ansicht.</summary>
    public static partial class Views
    {
        public static GameView Create(Minigame g)
        {
            var v = Make(g);
            if (v != null) v.Game = g;
            return v;
        }
    }
}
