using System.Collections.Generic;
using LanParty.Core;
using LanParty.Net;
using LanParty.Online;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;

namespace LanParty.Client
{
    /// <summary>Alles vor dem Betreten eines Raums: Hauptmenü, Hosten, Beitreten, Figur, Einstellungen.</summary>
    public sealed class Menus
    {
        public enum Page { Main, Host, Join, Avatar, Options }

        private readonly App _app;

        public Page Current { get; private set; } = Page.Main;

        private Page _backTo = Page.Main;
        private float _age, _t;
        private string _error = "";
        private float _errorAt = -99;
        private string _code = "", _addr = "";
        private RoomSettings _host = new RoomSettings();
        private RoomSearch _search;
        private readonly Avatar[] _crowd = new Avatar[9];
        private float _spin = 200;
        private float _pose;
        private float _scroll;

        public Menus(App app)
        {
            _app = app;
            var r = new Rng(System.Environment.TickCount);
            for (int i = 0; i < _crowd.Length; i++)
            {
                _crowd[i] = Avatar.Random(r);
                _crowd[i].Color = (byte)((i * 5 + 3) % 32);
            }
            _addr = Settings.LastAddress;
            _host.RoomName = Settings.RoomName;
            _host.Rounds = (byte)Settings.LastRounds;
            _host.Bots = (byte)Settings.LastBots;
        }

        /// <summary>Der Figuren-Editor ist mitten in der Lobby offen.</summary>
        public bool Dressing { get; private set; }

        public void Dress()
        {
            Go(Page.Avatar);
            Dressing = true;
            _pose = .8f;
            World.I.Snap();
            // Der Server vergibt eine andere Farbe, wenn die gewünschte schon weg war
            var me = _app.Net.Session.Players.Find(o => o.Slot == _app.Net.MySlot);
            if (me != null) Settings.Look.Color = me.Avatar.Color;
        }

        /// <summary>Zurück in die Lobby. Alle Änderungen gelten längst.</summary>
        public void Undress()
        {
            Go(Page.Main);
            Settings.Save();
            World.I.Snap();
        }

        public void DressFrame(Painter p, float dt)
        {
            _age += dt;
            _t += dt;
            Scene(dt);
            Ui.Fit(p, 1720, () => AvatarPage(p));
        }

        /// <summary>Farben anderer Menschen im Raum. Bots machen Platz.</summary>
        private bool Taken(int color) =>
            Dressing && _app.Net.Session.Players.Exists(o => !o.Bot && o.Slot != _app.Net.MySlot && o.Avatar.Color == color);

        public void Go(Page p)
        {
            Dressing = false;
            if (p == Page.Options && Current != Page.Options) _backTo = Current;
            Current = p;
            _age = 0;
            Ui.StopEdit();
            Ui.Focus(null);
            if (p == Page.Join)
            {
                if (_search == null) _search = WebPage.Search();
            }
            else if (_search != null)
            {
                _search.Dispose();
                _search = null;
            }
            if (p == Page.Main && !_app.InRoom)
            {
                Sound.Music("menu");
                World.I.Apply(Mood.Cellar);
                World.I.Snap();
            }
        }

        public void Error(string e)
        {
            _error = e;
            _errorAt = _t;
            Sound.Play("ui_error");
        }

        public void Frame(Painter p, float dt)
        {
            _age += dt;
            _t += dt;
            if (Sound.MusicName != "menu")
            {
                Sound.Music("menu");
                World.I.Apply(Mood.Cellar);
            }
            if (_app.Net.State == GameClient.Mode.Lost && _app.Net.Error.Length > 0 && _error != _app.Net.Error)
            {
                Error(_app.Net.Error);
                _app.Net.Leave();
            }

            Scene(dt);
            if (Settings.Name.Length == 0 && Current == Page.Main)
            {
                Current = Page.Avatar;
                _age = 0;
            }
            switch (Current)
            {
                case Page.Main: Main(p); break;
                case Page.Host: HostPage(p); break;
                case Page.Join: Ui.Fit(p, 1600, () => JoinPage(p)); break;
                case Page.Avatar: Ui.Fit(p, 1720, () => AvatarPage(p)); break;
                case Page.Options: OptionsPage(p, _age, () => Go(_backTo)); break;
            }
            if (Current != Page.Main && !Ui.Editing && In.Back && _app.Net.State != GameClient.Mode.Connecting)
            {
                Sound.Play("ui_back");
                if (Current != Page.Avatar || Settings.Name.Length > 0)
                    Go(Current == Page.Options ? _backTo : Page.Main);
            }
        }

        /// <summary>Verbindungsanzeige und Fehlermeldungen liegen über allem.</summary>
        public void Overlay(Painter p)
        {
            if (_app.Net.State == GameClient.Mode.Connecting)
            {
                Ui.Layer();
                p.Rect(0, 0, p.W, 1080, Pal.Night.A(.72f));
                float x = p.W / 2;
                p.Card(x - 380, 400, 760, 290, Pal.Panel);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45 + _t * 260;
                    p.Circle(x + Mathf.Cos(a * Mathf.Deg2Rad) * 34, 478 + Mathf.Sin(a * Mathf.Deg2Rad) * 34, 4 + i * .9f,
                        Pal.Yellow.A(.25f + i * .1f));
                }
                p.Text(_app.Net.StatusText.Length > 0 ? _app.Net.StatusText : "Verbinde …", x, 560, 32, Color.white, Align.Center, null, 0, null, 0,
                    700);
                if (Ui.Button("abbruch", x - 130, 600, 260, 62, "Abbrechen", BtnStyle.Quiet) || In.Back)
                    _app.LeaveRoom();
            }
            float e = _t - _errorAt;
            if (e < 6 && _error.Length > 0)
            {
                float o = Ease.OutBack(e / .3f) * Mathf.Clamp01((6 - e) * 3);
                var lines = Typeface.Body.Wrap(_error, 30, 860);
                float h = 56 + lines.Count * 38;
                p.Card(p.W / 2 - 480, -h + (h + 34) * o, 960, h, Pal.Red);
                for (int i = 0; i < lines.Count; i++)
                    p.Text(lines[i], p.W / 2, -h + (h + 34) * o + 47 + i * 38, 30, Color.white, Align.Center);
            }
        }

        // ---------------------------------------------------------------- 3D-Hintergrund
        private static readonly Vector3 Stage = new Vector3(2.9f, 0, -2.6f);

        private void Scene(float dt)
        {
            var w = World.I;
            Gfx.Static(Cellar.Room);
            Cellar.Glow(_t);
            w.Ortho = false;
            bool av = Current == Page.Avatar;
            float cx = av ? -.2f : Mathf.Sin(_t * .16f) * 1.6f;
            w.Fov = av ? 42 : 50;
            w.Aim(av ? new Vector3(0, 2.0f, -7.2f) : new Vector3(cx * .7f, 3.6f, -8.1f),
                av ? new Vector3(0, 1.35f, 0) : new Vector3(cx * .3f - .3f, 1.7f, 0), dt, 5);

            if (!av)
                for (int i = 0; i < _crowd.Length; i++)
                {
                    float beat = _t * 100 / 60f;
                    float ang = i * 6.283f / _crowd.Length + _t * .11f;
                    float r = 3.4f + (i % 3) * 1.3f;
                    var pos = new Vector3(Mathf.Cos(ang) * r * 1.35f - .3f, .05f, Mathf.Sin(ang) * r * .6f + 4.4f);
                    var q = ActorPose.At(pos, 180 + Mathf.Sin(_t * .7f + i) * 30);
                    if (i % 3 != 2)
                    {
                        q.Dance = 1;
                        q.Beat = beat + i * .5f;
                    }
                    else
                    {
                        q.Yaw = -ang * Mathf.Rad2Deg;
                        q.Speed = .7f;
                        q.Phase = _t * 9 + i;
                    }
                    q.Blink = Mathf.Repeat(_t + i * .7f, 3) < .12f;
                    Actors.Draw(_crowd[i], q, _t);
                    Actors.Blob(pos, 0);
                }
            // Eigene Figur auf einer kleinen Drehbühne
            float px = av ? 0 : Stage.x, pz = av ? 0 : Stage.z;
            if (av)
            {
                if (In.ClickHeld && Mathf.Abs(In.Pointer.x - World.I.ToScreen(new Vector3(0, 1, 0)).x) < 300)
                    _spin -= In.PointerDelta.x * .5f;
                else _spin = Mathf.LerpAngle(_spin, 180 + Mathf.Sin(_t * .6f) * 16, 1 - Mathf.Exp(-2 * dt));
            }
            else _spin = 180 + 12 + Mathf.Sin(_t * .8f) * 14;
            _pose = Mathf.MoveTowards(_pose, 0, dt);
            var basePos = new Vector3(px, 0, pz);
            Gfx.Draw(Gfx.DiscMesh, basePos + Vector3.up * .05f, Quaternion.identity, new Vector3(1.25f, 2.4f, 1.25f), Pal.PanelLite.A(1));
            for (int i = 0; i < 16; i++)
            {
                float a = (i * 22.5f + _t * 40) * Mathf.Deg2Rad;
                Gfx.Draw(Gfx.LowBall, basePos + new Vector3(Mathf.Cos(a) * 1.2f, .22f, Mathf.Sin(a) * 1.2f), 0, .06f, Conv.Hue(i / 16f, .7f, 1), 2.4f,
                    0, false);
            }

            var me = ActorPose.At(basePos + Vector3.up * .29f, _spin);
            me.Scale = av ? 1.25f : 1.15f;
            me.Cheer = Mathf.Clamp01(_pose * 3);
            if (_pose > 0)
            {
                me.Pos.y += Mathf.Abs(Mathf.Sin(_pose * 9)) * .35f;
                me.Squash = Mathf.Sin(_pose * 18) * .08f;
            }
            else if (!av)
            {
                me.Dance = .6f;
                me.Beat = _t * 100 / 60f;
            }
            me.Blink = Mathf.Repeat(_t, 3.4f) < .12f;
            Actors.Draw(Settings.Look, me, _t);
            Actors.Blob(basePos + Vector3.up * .28f, 0, 1.3f);
        }

        // ---------------------------------------------------------------- Hauptmenü

        public static void Wobble(Painter p, string s, float x, float y, float size, Color a, Color b, float t, float age = 9)
        {
            for (int i = 0; i < s.Length; i++)
            {
                float w = Typeface.Title.Width(s[i].ToString(), size),
                    k = Ease.OutBack(Mathf.Clamp01((age - i * .05f) / .45f));
                if (k > 0)
                {
                    p.Push();
                    p.ScaleAt(x + w / 2, y, k, Mathf.Sin(t * 2.1f + i * .8f) * 3.2f);
                    p.Title(s[i].ToString(), x + w / 2, y + Mathf.Sin(t * 2.6f + i * .7f) * 6, size,
                        Conv.Mix(a, b, s.Length > 1 ? i / (s.Length - 1f) : 0), Align.Center, size * .075f);
                    p.Pop();
                }
                x += w + size * .035f;
            }
        }

        private void Main(Painter p)
        {
            p.RectV(0, 0, 900, 1080, Pal.Night.A(.0f), Pal.Night.A(0));
            p.Shadow(-300, -100, 760, 1280, Pal.Night.A(.82f), 0, 330);
            Wobble(p, "LAN", 96, 150, 170, Pal.Yellow, Pal.Orange, _t, _age);
            Wobble(p, "PARTY", 96, 300, 170, Pal.Pink, Pal.Cyan, _t + 1, _age - .15f);
            Ui.SlideIn(_age, 5, -60, 0);
            p.Text("16 Minispiele. 32 Leute. Null Anmeldung.", 102, 405, 31, Pal.Soft, Align.Left, null, 5, Pal.Night);
            p.Pop();
            float y = 462;
            int n = 6;

            void Btn(string id, string text, BtnStyle st, float h, System.Action act)
            {
                Ui.SlideIn(_age, n++, -300, 0);
                if (Ui.Button(id, 96, y, 470, h, text, st)) act();
                p.Pop();
                y += h + 18;
            }
            Btn("host", "Spiel hosten", BtnStyle.Primary, 96, () => Go(Page.Host));
            Btn("join", "Beitreten", BtnStyle.Good, 96, () => Go(Page.Join));
            Btn("figur", "Meine Figur", BtnStyle.Normal, 76, () => Go(Page.Avatar));
            Btn("opt", "Einstellungen", BtnStyle.Normal, 76, () => Go(Page.Options));
            if (!WebPage.Active) Btn("quit", "Beenden", BtnStyle.Quiet, 62, () => _app.Quit());

            var s = World.I.ToScreen(Stage + Vector3.up * .1f);
            p.Title(Settings.Name, s.x, s.y + 74, 46, Color.white, Align.Center, 5, null, 420);
            p.Text("Version " + Application.version, p.W - 24, 1052, 20, Pal.Dim, Align.Right);
        }

        private void Header(Painter p, string title, string sub, bool back = true)
        {
            Ui.SlideIn(_age, 0, 0, -120);
            p.Title(title, p.W / 2, 86, 84, Pal.Yellow);
            if (sub != null) p.Text(sub, p.W / 2, 156, 28, Pal.Soft, Align.Center, null, 4, Pal.Night);
            p.Pop();
            if (back && Ui.Button("zurueck", 40, 44, 190, 66, "‹ Zurück", BtnStyle.Quiet, true, 28, "ui_back"))
                Go(Page.Main);
        }

        // ---------------------------------------------------------------- Hosten

        private void HostPage(Painter p)
        {
            Header(p, "Spiel hosten",
                WebPage.Active
                    ? "Dieser Browser-Tab ist der Server. Die anderen kommen mit dem Online-Code rein."
                    : "Dein Rechner ist der Server. Alle im selben Netz können beitreten, mit „Online“ auch übers Internet.");
            float x = p.W / 2 - 430, y = 210;
            Ui.SlideIn(_age, 1, 0, 200);
            p.Card(x, y, 860, 712, Pal.Panel.A(.96f));
            p.Text("Name des Raums", x + 40, y + 52, 28, Pal.Soft);
            string rn = _host.RoomName;
            Ui.TextField("raumname", x + 40, y + 78, 780, 74, ref rn, 24, "z. B. Kellerkinder 2026");
            _host.RoomName = rn;
            float yy = y + 182;

            int d = Ui.Choice("runden", x + 40, yy, 780, "Runden", _host.Rounds.ToString());
            if (d != 0)
            {
                int i = System.Array.IndexOf(RoomSettings.RoundChoices, _host.Rounds);
                _host.Rounds = (byte)RoomSettings.RoundChoices[Mathf.Clamp((i < 0 ? 1 : i) + d, 0, RoomSettings.RoundChoices.Length - 1)];
            }
            yy += 72;

            d = Ui.Choice("bots", x + 40, yy, 780, "Bots zum Auffüllen", _host.Bots == 0 ? "Keine" : _host.Bots.ToString());
            if (d != 0) _host.Bots = (byte)Mathf.Clamp(_host.Bots + d, 0, 31);
            yy += 72;
            d = Ui.Choice("skill", x + 40, yy, 780, "Bot-Stärke", SkillNames[_host.BotSkill]);
            if (d != 0) _host.BotSkill = (byte)Mathf.Clamp(_host.BotSkill + d, 0, 2);
            yy += 72;
            if (!WebPage.Active)
                Ui.Toggle("online", x + 40, yy, 780, "Online spielbar (Unity Relay)", ref Settings.HostOnline);
            yy += WebPage.Active ? 16 : 88;

            p.Paragraph(WebPage.Active
                    ? "Alles lässt sich in der Lobby noch ändern. Lass diesen Tab offen und im Vordergrund – wechselst du weg, bremst der Browser das Spiel für alle."
                    : "Alles lässt sich in der Lobby noch ändern. Fragt Windows nach der Firewall, bitte für private Netzwerke zulassen – sonst findet dich niemand.",
                x + 44, yy, 772, 24, Pal.Dim);
            if (Ui.Button("los", x + 230, y + 602, 400, 88, "Raum öffnen", BtnStyle.Primary, true, 0, "ui_confirm"))
            {
                if (string.IsNullOrWhiteSpace(_host.RoomName)) _host.RoomName = Settings.Name + "s Party";
                Settings.RoomName = _host.RoomName;
                Settings.LastRounds = _host.Rounds;
                Settings.LastBots = _host.Bots;
                Settings.Save();
                if (!_app.Host(_host, Settings.HostOnline)) Error(_app.HostError);
            }
            p.Pop();
        }

        public static readonly string[] SkillNames = { "Schlafmütze", "Normal", "Zockt seit 3 Tagen" };

        // ---------------------------------------------------------------- Beitreten und LAN-Suche

        private void JoinPage(Painter p)
        {
            Header(p, "Beitreten", null);
            _search?.Poll();
            float cx = p.W / 2;
            Ui.SlideIn(_age, 1, -300, 0);
            float x = cx - 760;
            p.Card(x, 190, 560, 430, Pal.Panel.A(.96f));
            p.Title("Raumcode", x + 280, 246, 46, Color.white);
            p.Text(WebPage.Active ? "Online-Code oder Raum auf dieser Seite" : "LAN oder online, steht oben links in der Lobby", x + 280, 296, 24,
                Pal.Soft, Align.Center);
            bool go = Ui.TextField("code", x + 50, 330, 460, 118, ref _code, 9, "K7QPX", true, 70, true);
            if (Ui.Button("codego", x + 130, 482, 300, 82, "Los!", BtnStyle.Primary, _code.Length >= 5, 0, "ui_confirm") || go && _code.Length >= 5)
                if (!_app.JoinCode(_code))
                {
                    Error(_app.Net.Error);
                    _app.Net.Leave();
                }
            p.Pop();
#if !UNITY_WEBGL || UNITY_EDITOR
            Ui.SlideIn(_age, 2, -300, 0);
            p.Card(x, 650, 560, 230, Pal.PanelDark.A(.96f));
            p.Text("Oder direkt per IP-Adresse", x + 40, 700, 28, Pal.Soft);
            bool go2 = Ui.TextField("addr", x + 40, 734, 340, 72, ref _addr, 40, "192.168.1.20", false, 30);
            if (Ui.Button("addrgo", x + 396, 734, 126, 72, "Verbinden", BtnStyle.Normal, _addr.Length > 3, 24) || go2 && _addr.Length > 3)
            {
                Settings.LastAddress = _addr;
                Settings.Save();
                if (!_app.Net.JoinAddress(_addr))
                {
                    Error(_app.Net.Error);
                    _app.Net.Leave();
                }
            }
            p.Pop();
#endif
            Ui.SlideIn(_age, 3, 300, 0);
            float rx = cx - 160, rw = 920;
            p.Card(rx, 190, rw, 690, Pal.Panel.A(.96f));
            p.Title(WebPage.Active ? "Räume auf dieser Seite" : "Spiele im LAN", rx + 36, 246, 46, Color.white, Align.Left);
            float dots = Mathf.Repeat(_t * 1.5f, 1);
            for (int i = 0; i < 3; i++)
                p.Ring(rx + rw - 60, 246, 8 + (dots + i) * 12, 3, Pal.Cyan.A((1 - (dots + i) / 3f) * .8f));
            p.Circle(rx + rw - 60, 246, 6, Pal.Cyan);

            var rooms = _search != null ? _search.Rooms : new List<FoundRoom>();
            if (rooms.Count == 0)
            {
                p.Text("Suche läuft …", rx + rw / 2, 470, 38, Color.white, Align.Center);
                p.Paragraph(WebPage.Active
                        ? "Noch nichts gefunden. Läuft auf dieser Seite kein Server, kannst du selbst hosten oder einem Online-Raum per Code beitreten."
                        : "Noch nichts gefunden. Wenn ein Raum offen ist und hier nicht auftaucht, gib den Raumcode ein – der funktioniert auch, wenn das Netz keine Rundrufe durchlässt.",
                    rx + 130, 530, rw - 260, 26, Pal.Soft, Align.Center);
            }

            float yy = 300 - _scroll;
            if (In.Wheel != 0) _scroll = Mathf.Clamp(_scroll - In.Wheel * 60, 0, Mathf.Max(0, rooms.Count * 112 - 560));
            p.Push();
            p.Clip(rx, 296, rw, 570);

            foreach (var r in rooms)
            {
                if (yy > 180 && yy < 880) RoomRow(p, r, rx + 24, yy, rw - 48);
                yy += 112;
            }
            p.Pop();
            p.Pop();
        }

        private void RoomRow(Painter p, FoundRoom r, float x, float y, float w)
        {
            string id = "raum" + r.EndPoint + r.Index;
            bool fire = Ui.Hit(id, x, y, w, 98, out float ho, out _, r.Compatible);
            p.Rect(x, y, w, 98, Color.white.A(.06f + ho * .1f), 22);
            if (ho > .01f) p.Frame(x, y, w, 98, Pal.Yellow.A(ho), 3, 22);
            if (r.CanCreate)
            {
                p.Circle(x + 50, y + 49, 28, Pal.Lime.A(.9f));
                p.Text("+", x + 50, y + 47, 44, Pal.Ink, Align.Center, Typeface.Title);
                p.Text(r.Name, x + 98, y + 34, 32, Color.white, Align.Left, null, 0, null, 0, w - 380);
                p.Text("Dedicated Server – neuen Raum eröffnen", x + 98, y + 68, 24, Pal.Soft);
            }
            else
            {
                p.Circle(x + 50, y + 49, 28, Pal.PanelLite);
                p.Text(r.Humans.ToString(), x + 50, y + 49, 28, Pal.Yellow, Align.Center, Typeface.Title);
                p.Text(r.Name, x + 98, y + 34, 32, Color.white, Align.Left, null, 0, null, 0, w - 420);
                string state = r.Phase == Phase.Lobby ? "In der Lobby" : $"Runde {r.Round} von {r.Rounds}";
                p.Text($"{(r.Leader.Length > 0 ? r.Leader : r.Server)} · {r.Humans} Spieler{(r.Bots > 0 ? $" + {r.Bots} Bots" : "")} · {state}",
                    x + 98, y + 68, 24, Pal.Soft, Align.Left, null, 0, null, 0, w - 330);
            }

            if (!r.Compatible) p.Text("Andere Version", x + w - 24, y + 49, 26, Pal.Red, Align.Right);
            else
            {
                if (!r.CanCreate) p.Text(r.Code, x + w - 24, y + 34, 28, Pal.Yellow, Align.Right, Typeface.Title);
                if (r.Dedicated)
                    p.Text("Dedicated", x + w - 24, y + (r.CanCreate ? 49 : 70), 20, Pal.Lime, Align.Right);
                else if (r.EndPoint != null)
                    p.Text(r.EndPoint.Address.ToString(), x + w - 24, y + 70, 20, Pal.Dim, Align.Right);
            }
            if (fire)
            {
                Sound.Play("ui_confirm");
                _app.Join(r);
            }
        }

        // ---------------------------------------------------------------- Figur

        private void AvatarPage(Painter p)
        {
            bool first = Settings.Name.Length == 0 && !Ui.Editing;
            Header(p, Dressing ? "Neuer Look" : "Meine Figur",
                Dressing ? "Die anderen sehen jede Änderung sofort. Startet die Partie, bist du automatisch dabei."
                    : Settings.FirstRun ? "Willkommen! Gib dir einen Namen und such dir was Schickes aus."
                    : null,
                Settings.Name.Length > 0 && !Dressing);
            float cx = p.W / 2;
            string n = Settings.Name;
            Ui.SlideIn(_age, 1, 0, 120);
            Ui.TextField("name", cx - 240, 852, 480, 84, ref n, Proto.MaxNameLength, "Dein Name", false, 42, true);
            if (n != Settings.Name)
            {
                Settings.Name = n.TrimStart();
                _app.ProfileChanged();
            }
            if (first && _age > .4f && _age < .5f) Ui.Edit("name");
            if (Ui.Button("fertig", cx - 150, 956, 300, 82, "Fertig", BtnStyle.Primary, Settings.Name.Trim().Length > 0, 0, "ui_confirm"))
            {
                Settings.Name = Names.Clean(Settings.Name, Proto.MaxNameLength, "Spieler");
                Settings.FirstRun = false;
                Settings.Save();
                _app.ProfileChanged();
                if (Dressing) Undress();
                else Go(Page.Main);
            }
            p.Pop();

            var a = Settings.Look;
            Ui.SlideIn(_age, 2, -260, 0);
            float x = cx - 830, y = 200;
            p.Card(x, y, 520, 560, Pal.Panel.A(.96f));
            byte Row(int i, string label, byte v, string[] names)
            {
                int d = Ui.Choice("av" + i, x + 24, y + 30 + i * 78, 472, label, names[v]);
                if (d != 0)
                {
                    _pose = .5f;
                    Sound.Play("pop", .8f, 1 + i * .06f);
                }
                return (byte)((v + d + names.Length) % names.Length);
            }

            a.Shape = Row(0, "Form", a.Shape, Avatar.Shapes);
            a.Hat = Row(1, "Hut", a.Hat, Avatar.Hats);
            a.Eyes = Row(2, "Augen", a.Eyes, Avatar.EyeStyles);
            a.Extra = Row(3, "Extra", a.Extra, Avatar.Extras);
            if (Ui.Button("zufall", x + 90, y + 386, 340, 82, "Überrasch mich!", BtnStyle.Good, true, 0, "pickup"))
            {
                var c = a.Color;
                a = Avatar.Random(new Rng(Random.Range(0, 1 << 30)));
                a.Color = c;
                _pose = 1.2f;
            }
            p.Text("Ziehen dreht die Figur", x + 260, y + 508, 24, Pal.Dim, Align.Center);
            p.Pop();

            Ui.SlideIn(_age, 3, 260, 0);
            x = cx + 310;
            p.Card(x, y, 520, 560, Pal.Panel.A(.96f));
            p.Text("Farbe", x + 34, y + 48, 32, Color.white);
            p.Text(Avatar.ColorNames[a.Color], x + 486, y + 48, 28, Pal.Yellow, Align.Right);
            for (int i = 0; i < 32; i++)
            {
                float bx = x + 60 + i % 6 * 80, by = y + 112 + i / 6 * 74;
                bool taken = Taken(i);
                float ho = 0;
                if (!taken && Ui.Hit("farbe" + i, bx - 34, by - 32, 68, 64, out ho, out _))
                {
                    a.Color = (byte)i;
                    _pose = .35f;
                    Sound.Play("pop", .8f, .8f + i * .02f);
                }
                var c = taken ? Conv.Mix(Conv.PlayerColor(i), Pal.Panel, .72f) : Conv.PlayerColor(i);
                float r = 26 + ho * 4;
                p.Circle(bx, by + 4, r, Conv.Mix(c, Color.black, .45f));
                p.Circle(bx, by, r, c);
                if (taken) Icons.Cross(p, bx, by, 15, Color.white.A(.5f));
                if (a.Color == i)
                {
                    p.Ring(bx, by, r + 7, 5, Color.white);
                    Icons.Check(p, bx, by, 20, Conv.Ink(c));
                }
            }
            p.Text(Dressing ? "Durchgestrichene Farben hat schon jemand." : "Im Raum ist jede Farbe nur einmal vergeben.", x + 260, y + 526, 22,
                Pal.Dim, Align.Center);
            p.Pop();

            if (!a.Equals(Settings.Look))
            {
                Settings.Look = a;
                _app.ProfileChanged();
            }
        }

        // ---------------------------------------------------------------- Einstellungen (auch im Pausenmenü)

        public static void OptionsPage(Painter p, float age, System.Action back) => Ui.Fit(p, 1560, () => OptionsBody(p, age, back));

        private static void OptionsBody(Painter p, float age, System.Action back)
        {
            float cx = p.W / 2;
            Ui.SlideIn(age, 0, 0, -120);
            p.Title("Einstellungen", cx, 86, 84, Pal.Yellow);
            p.Pop();
            if (Ui.Button("optzurueck", 40, 44, 190, 66, "‹ Zurück", BtnStyle.Quiet, true, 28, "ui_back"))
            {
                Settings.Save();
                back();
                return;
            }
            bool gfx = false, any = false;

            Ui.SlideIn(age, 1, -260, 0);
            float x = cx - 740, y = 190;
            p.Card(x, y, 720, 640, Pal.Panel.A(.97f));
            p.Title("Ton & Steuerung", x + 36, y + 54, 42, Color.white, Align.Left);
            float yy = y + 104;
            any |= Ui.Slider("musik", x + 24, yy, 672, "Musik", ref Settings.Music, 0, 1, Mathf.RoundToInt(Settings.Music * 100) + " %", .05f);
            yy += 72;
            if (Ui.Slider("sound", x + 24, yy, 672, "Geräusche", ref Settings.Sound, 0, 1, Mathf.RoundToInt(Settings.Sound * 100) + " %", .05f))
            {
                any = true;
                Sound.Play("pickup");
            }
            yy += 72;
            any |= Ui.Slider("maus", x + 24, yy, 672, "Mausempfindlichkeit", ref Settings.MouseSpeed, .2f, 3, Settings.MouseSpeed.ToString("0.0"),
                .1f);
            yy += 72;
            any |= Ui.Toggle("inv", x + 24, yy, 672, "Maus-Y umkehren", ref Settings.InvertY);
            yy += 72;
            float off = Settings.AudioOffset;
            if (Ui.Slider("offset", x + 24, yy, 672, "Taktlos: Ton-Versatz", ref off, -200, 200, $"{off:+0;-0;0} ms", 10))
            {
                Settings.AudioOffset = (int)off;
                any = true;
            }
            yy += 78;
            p.Paragraph("Nur nötig, wenn deine Treffer bei Taktlos immer zu früh oder zu spät sind (z. B. mit Funkkopfhörern).", x + 40, yy, 640, 22,
                Pal.Dim);
            p.Pop();

            Ui.SlideIn(age, 2, 260, 0);
            x = cx + 20;
            p.Card(x, y, 720, 640, Pal.Panel.A(.97f));
            p.Title("Bild", x + 36, y + 54, 42, Color.white, Align.Left);
            yy = y + 104;
            gfx |= Ui.Toggle("voll", x + 24, yy, 672, "Vollbild", ref Settings.Fullscreen, !WebPage.Active);
            yy += 72;
            gfx |= Ui.Toggle("vsync", x + 24, yy, 672, "V-Sync", ref Settings.VSync);
            yy += 72;
            gfx |= Ui.Toggle("schatten", x + 24, yy, 672, "Schatten", ref Settings.Shadows);
            yy += 72;
            any |= Ui.Toggle("bloom", x + 24, yy, 672, "Leuchteffekte", ref Settings.Bloom);
            yy += 72;
            any |= Ui.Toggle("kontur", x + 24, yy, 672, "Comic-Konturen", ref Settings.Outlines);
            yy += 72;
            any |= Ui.Toggle("wackeln", x + 24, yy, 672, "Kamerawackeln", ref Settings.ScreenShake);
            p.Pop();
            if (gfx) Settings.ApplyGraphics();
            if (gfx || any) Settings.Save();
        }
    }
}
