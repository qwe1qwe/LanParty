using System.Collections.Generic;
using LanParty.Core;
using LanParty.Net;
using LanParty.Online;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;

namespace LanParty.Client
{
    /// <summary>Oberfläche innerhalb eines Raums: Lobby, Abstimmung, Regeln, Countdown, Ergebnisse, Rangliste, Finale und Pausenmenü.</summary>
    public sealed class RoomUi
    {
        private readonly App _app;

        private GameClient Net => _app.Net;
        private SessionState S => _app.Net.Session;

        private float _t, _dt, _age;
        private Phase _phase = (Phase)255;
        private byte _round = 255;
        private int _count = -1, _spinAt = -1;
        private bool _options, _confirmClose;
        private float _optAge, _pauseAge;
        private readonly Podium _podium = new Podium();
        private int _settle = -1;

        private struct Bubble
        {
            public int Slot, Emote;
            public float At, X;
        }

        private readonly List<Bubble> _bubbles = new List<Bubble>();

        private struct Toast
        {
            public string Text;
            public float At;
        }

        private readonly List<Toast> _toasts = new List<Toast>();
        private int _resultShown;
        private float _copied = -9;

        public RoomUi(App app)
        {
            _app = app;
        }

        /// <summary>Phasen, in denen das Minispiel nicht zu sehen ist.</summary>
        public bool HidesGame => S.Phase == Phase.Voting || S.Phase == Phase.Reveal || S.Phase == Phase.Rules || S.Phase == Phase.Podium;
        public bool AnyMe => Net.Me != null;

        public void Frame(Painter p, GameView view, float dt)
        {
            _dt = dt;
            _t += dt;
            if (_phase != S.Phase || _round != S.Round)
            {
                Enter(S.Phase);
                _phase = S.Phase;
                _round = S.Round;
            }
            _age = Net.PhaseAge;

            while (Net.Toasts.Count > 0)
            {
                _toasts.Add(new Toast { Text = Net.Toasts.Dequeue(), At = _t });
                Sound.Play("toast", .5f);
                if (_toasts.Count > 4) _toasts.RemoveAt(0);
            }
            while (Net.Emotes.Count > 0)
            {
                var e = Net.Emotes.Dequeue();
                _bubbles.Add(new Bubble { Slot = e.Slot, Emote = e.Emote, At = _t, X = Random.Range(0f, 1f) });
                Sound.Play("emote", .5f, .85f + e.Emote * .06f);
                if (_bubbles.Count > 30) _bubbles.RemoveAt(0);
            }
            switch (S.Phase)
            {
                case Phase.Lobby:
                    if (_app.Menus.Dressing)
                    {
                        _app.Menus.DressFrame(p, dt);
                        break;
                    }
                    if (view != null)
                    {
                        view.Hud(p);
                        Fx.DrawText(p);
                    }
                    Lobby(p);
                    break;
                case Phase.Voting: World.I.ShowSky = false; Voting(p, false); break;
                case Phase.Reveal: World.I.ShowSky = false; Voting(p, true); break;
                case Phase.Rules: World.I.ShowSky = false; Rules(p); break;
                case Phase.Countdown:
                case Phase.Playing:
                case Phase.Outro:
                    if (view != null)
                    {
                        Fx.DrawText(p);
                        view.Hud(p);
                        view.DrawCommon(p);
                    }
                    if (S.Phase == Phase.Countdown) Countdown(p);
                    if (S.Phase == Phase.Playing && _age < .9f) Big(p, "LOS!", _age / .9f, Pal.Lime);
                    if (S.Phase == Phase.Outro) Outro(p);
                    BotsOnly(p);
                    break;
                case Phase.Results:
                    if (view != null) p.Rect(0, 0, p.W, 1080, Pal.Night.A(.62f * Ease.OutCubic(_age / .4f)));
                    Results(p);
                    break;
                case Phase.Standings:
                    if (view != null) p.Rect(0, 0, p.W, 1080, Pal.Night.A(.7f));
                    Standings(p);
                    break;
                case Phase.Podium: _podium.Frame(p, S, dt, _age); PodiumButtons(p); break;
            }
            World.I.Post.Dim = Ui.Anim("dim", _app.PauseOpen ? .25f : 0, 10);
        }

        private void Enter(Phase ph)
        {
            _count = -1;
            _spinAt = -1;
            _resultShown = 0;
            _settle = -1;

            switch (ph)
            {
                case Phase.Voting: Sound.Music("vote"); Sound.Play("card", .8f); break;
                case Phase.Rules: Sound.Music("vote", true, .8f, .7f); break;
                case Phase.Results: Sound.Music("results"); Sound.Play(BestOfMine() ? "fanfare" : "applause", .8f); break;
                case Phase.Podium: _podium.Start(S); Sound.Music(null); break;
                case Phase.Countdown: Sound.Music(null, true, .3f); break;
                case Phase.Playing: if (_app.View != null) Sound.Music(_app.View.Music, true, .3f, _app.View.MusicScale); break;
                case Phase.Lobby: Sound.Music("lobby"); break;
                case Phase.Outro: Sound.Play("whistle", .8f); Sound.Duck(.2f); break;
            }
        }

        private bool BestOfMine()
        {
            foreach (var r in S.Results)
                if (r.Slot == Net.MySlot) return r.Rank == 1;
            return false;
        }

        private MinigameInfo Info => MinigameRegistry.Get(S.GameId);

        // ---------------------------------------------------------------- Lobby

        private void Lobby(Painter p)
        {
            var s = S;
            bool lead = Net.IsLeader;
            float lx = 24;
            Ui.SlideIn(_age, 0, -480, 0);
            bool local = s.RoomCode.Length > 0, row = !s.Dedicated && (local || s.OnlineCode.Length == 0);
            float down = row ? 50 : 0;
            p.Card(lx, 24, 452, 158 + down, Pal.Panel.A(.95f));
            p.Text(s.Settings.RoomName, lx + 26, 56, 27, Pal.Soft, Align.Left, null, 0, null, 0, 300);
            p.Text(local ? "Raumcode" : "Online-Code", lx + 426, 56, 22, Pal.Dim, Align.Right);
            string code = local ? s.RoomCode : s.OnlineCode.Length > 0 ? s.OnlineCode : "–";
            p.Title(code, lx + 26, 118, 80, Pal.Yellow, Align.Left, -1, null, 286);
            if (Ui.Button("kopieren", lx + 328, 92, 104, 52, _t - _copied < 1.5f ? "Kopiert" : "Kopieren", BtnStyle.Quiet, true, 20))
            {
                WebPage.Copy(WebPage.Invite(code));
                _copied = _t;
            }
            if (_app.Server != null && _app.Server.Port > 0)
                p.Text("IP " + LanParty.Core.RoomCode.IpText(LanInfo.BestAddress())
                        + (_app.Server.Port != Proto.DefaultPort ? ":" + _app.Server.Port : ""),
                    lx + 26, 164, 20, Pal.Dim);
            else if (s.Dedicated) p.Text("Dedicated Server", lx + 26, 164, 20, Pal.Lime);
            else if (!local && code.Length > 1)
                p.Text("Beitritt mit diesem Code von überall", lx + 26, 164, 20, Pal.Dim);
            if (row) OnlineRow(p, lx, 188, s.OnlineCode);
            p.Pop();

            int n = s.Players.Count, cols = n > 12 ? 2 : 1, rows = Mx.CeilDiv(Mathf.Max(n, 1), cols);
            float rh = cols == 1 ? 50 : 41, ph = 74 + rows * rh + 14;
            Ui.SlideIn(_age, 1, -480, 0);
            p.Card(lx, 200 + down, 452, ph, Pal.Panel.A(.95f));
            p.Title($"{s.HumanCount} Spieler" + (n > s.HumanCount ? $" + {n - s.HumanCount} Bots" : ""), lx + 26, 238 + down, 34, Color.white,
                Align.Left);

            for (int i = 0; i < n; i++)
            {
                var pl = s.Players[i];
                float w = cols == 1 ? 412 : 204, x = lx + 20 + i / rows * 208, y = 268 + down + i % rows * rh;
                float k = Ui.Anim("lp" + pl.Id, 1, 12);
                bool me = pl.Slot == Net.MySlot;
                p.Push();
                p.Alpha(k);
                p.Move((1 - k) * -60, 0);
                p.Rect(x, y, w, rh - 5, (me ? Pal.Yellow : Color.white).A(me ? .22f : .06f), 13);
                Ui.Face(pl.Avatar, x + 23, y + (rh - 5) / 2, (rh - 9) / 2, true);
                p.Text(pl.Name, x + 50, y + (rh - 5) / 2, cols == 1 ? 25 : 20, pl.Bot ? Pal.Dim : Color.white, Align.Left, null, 0, null, 0,
                    w - (cols == 1 ? 160 : 82));
                float rx = x + w - 22, ry = y + (rh - 5) / 2;
                if (pl.Leader) Icons.Crown(p, rx, ry, 11, Pal.Gold);
                else if (pl.Ready) Icons.Check(p, rx, ry, 17, Pal.Lime);
                if (cols == 1 && !pl.Bot && !pl.Leader)
                {
                    Icons.Wifi(p, rx - 52, ry, 20, pl.Ping);
                }

                if (lead && !pl.Leader && Ui.Hit("kick" + pl.Id, x, y, w, rh - 5, out float ho, out _))
                {
                    Net.SendByte(Msg.Kick, pl.Slot);
                    Sound.Play("ui_back");
                }
                else if (lead && !pl.Leader && Ui.Anim("kick" + pl.Id + "~h", Ui.FocusId == "kick" + pl.Id ? 1 : 0) > .5f)
                {
                    p.Rect(x, y, w, rh - 5, Pal.Red.A(.88f), 13);
                    p.Text(pl.Bot ? "Bot entfernen" : "Rauswerfen", x + w / 2, ry, cols == 1 ? 24 : 19, Color.white, Align.Center);
                }
                p.Pop();
            }
            p.Pop();
            Settings2(p, lead);
            BottomBar(p, lead);
        }

        private void Settings2(Painter p, bool lead)
        {
            var st = S.Settings;
            float x = p.W - 476, y = 24;
            bool ch = false;
            Ui.SlideIn(_age, 2, 480, 0);
            p.Card(x, y, 452, 372, Pal.Panel.A(.95f));
            p.Title(lead ? "Regeln" : "Regeln (Chef stellt ein)", x + 26, y + 40, 32, Color.white, Align.Left);
            float yy = y + 72;
            int d = Ui.Choice("r1", x + 16, yy, 420, "Runden", st.Rounds.ToString(), lead, 52);
            if (d != 0)
            {
                int i = System.Array.IndexOf(RoomSettings.RoundChoices, st.Rounds);
                st.Rounds = (byte)RoomSettings.RoundChoices[Mathf.Clamp((i < 0 ? 1 : i) + d, 0, 4)];
                ch = true;
            }
            yy += 58;
            d = Ui.Choice("r2", x + 16, yy, 420, "Bots", st.Bots == 0 ? "Keine" : st.Bots.ToString(), lead, 52);
            if (d != 0)
            {
                st.Bots = (byte)Mathf.Clamp(st.Bots + d, 0, 31);
                ch = true;
            }
            yy += 58;
            d = Ui.Choice("r3", x + 16, yy, 420, "Bot-Stärke", new[] { "Lahm", "Normal", "Stark" }[st.BotSkill], lead, 52);
            if (d != 0)
            {
                st.BotSkill = (byte)Mathf.Clamp(st.BotSkill + d, 0, 2);
                ch = true;
            }
            yy += 58;
            d = Ui.Choice("r4", x + 16, yy, 420, "Abstimmung", st.VoteSeconds + " s", lead, 52);
            if (d != 0)
            {
                st.VoteSeconds = (byte)Mathf.Clamp(st.VoteSeconds + d * 5, 5, 60);
                ch = true;
            }
            yy += 58;
            bool locked = st.Locked;
            if (Ui.Toggle("r5", x + 16, yy, 420, "Raum abschließen", ref locked, lead))
            {
                st.Locked = locked;
                ch = true;
            }
            p.Pop();

            Ui.SlideIn(_age, 3, 480, 0);
            y = 414;
            p.Card(x, y, 452, 428, Pal.Panel.A(.95f));
            int on = 0;
            for (int i = 0; i < MinigameRegistry.Count; i++)
                if ((st.GameMask & (1u << i)) != 0) on++;
            p.Title("Minispiele", x + 26, y + 38, 32, Color.white, Align.Left);
            p.Text($"{on} von {MinigameRegistry.Count}", x + 426, y + 38, 24, Pal.Yellow, Align.Right);
            string tip = null;

            // Vier Spalten für 16 Spiele; kommen weitere dazu, werden die Kacheln kleiner
            int cols = MinigameRegistry.Count <= 16 ? 4 : MinigameRegistry.Count <= 25 ? 5 : 6;
            float size = 4f / cols, tw = 97 * size, th = 74 * size;
            for (int i = 0; i < MinigameRegistry.Count; i++)
            {
                var g = MinigameRegistry.Get(i);
                float gx = x + 22 + i % cols * 103 * size, gy = y + 68 + i / cols * 80 * size;
                bool sel = (st.GameMask & (1u << i)) != 0;
                bool fire = Ui.Hit("topf" + i, gx, gy, tw, th, out float ho, out _);
                if (fire && lead)
                {
                    uint m = st.GameMask ^ (1u << i);
                    if (m != 0)
                    {
                        st.GameMask = m;
                        ch = true;
                        Sound.Play("ui_click", .7f, sel ? .85f : 1.2f);
                    }
                }
                if (ho > .5f) tip = g.Name + " – " + g.Tagline;
                p.Push();
                p.ScaleAt(gx + tw / 2, gy + th / 2, 1 + ho * .06f);
                if (!sel) p.Alpha(.32f);
                p.RectV(gx, gy, tw, th, Conv.Hex(g.ColorA), Conv.Hex(g.ColorB), 16 * size);
                Icons.Game(p, i, gx + tw / 2, gy + th / 2, 29 * size, ho > .3f ? _t : 1.2f);
                p.Pop();
                if (!sel) Icons.Cross(p, gx + tw - 15 * size, gy + 15 * size, 14 * size, Pal.Red);
            }
            p.Text(tip ?? (lead ? "Anklicken nimmt ein Spiel heraus" : ""), x + 226, y + 404, 21, tip != null ? Color.white : Pal.Dim, Align.Center,
                null, 0, null, 0, 420);
            p.Pop();
            if (ch && lead) Net.SendSettings(st);
        }

        private void BottomBar(Painter p, bool lead)
        {
            Ui.SlideIn(_age, 4, 0, 160);
            float cx = p.W / 2;
            bool ready = Net.Me != null && Net.Me.Ready;
            int wait = 0;
            foreach (var q in S.Players)
                if (!q.Bot && q.Online && !q.Ready && !q.Leader) wait++;
            string note = "";
            var nc = Pal.Soft;

            if (lead)
            {
                bool can = S.OnlineCount >= 2;
                if (Ui.Button("start", cx - 190, 958, 380, 92, "Spiel starten", BtnStyle.Primary, can, 0, "ui_confirm"))
                    Net.SendSimple(Msg.Start);
                note = !can ? "Mindestens zwei Mitspieler nötig – Bots zählen auch" : wait > 0 ? $"{wait} noch nicht bereit" : "Alle bereit!";
                if (can && wait == 0) nc = Pal.Lime;
            }
            else
            {
                if (Ui.Button("bereit", cx - 170, 958, 340, 92, ready ? "Bereit!" : "Bin bereit", ready ? BtnStyle.Good : BtnStyle.Primary, true, 0,
                        "ready"))
                    Net.SendBool(Msg.Ready, !ready);
                note = "Der Chef startet das Spiel";
            }
            if (Ui.Button("figur2", cx - 440, 970, 230, 70, "Neuer Look", BtnStyle.Normal, true, 28, "pickup"))
                _app.Menus.Dress();
            if (Ui.Button("raus", cx + 210, 970, 210, 70, "Verlassen", BtnStyle.Quiet, true, 28, "ui_back"))
            {
                if (_app.Server != null && S.HumanCount > 1)
                {
                    _app.PauseOpen = true;
                    _confirmClose = true;
                }
                else _app.LeaveRoom();
            }
            string all = note + "   ·   WASD laufen, Leertaste springen, Shift rempeln";
            float nw = Typeface.Body.Width(all, 23) + 44, tx = cx - nw / 2;
            p.Rect(tx, 906, nw, 40, Pal.Night.A(.72f), 20);
            p.Text(note, tx + 22, 926, 23, nc);
            p.Text(all.Substring(note.Length), tx + 22 + Typeface.Body.Width(note, 23), 926, 23, Pal.Dim);
            p.Pop();
            EmoteBar(p, 962);
        }

        // ---------------------------------------------------------------- Abstimmung

        private void Backdrop(Painter p, Color a, Color b)
        {
            p.RectV(0, 0, p.W, 1080, a, b);
            for (int i = -2; i < 16; i++)
            {
                float x = i * 190 + Mathf.Repeat(_t * 26, 190);
                p.Quad(new Vector2(x, 0), new Vector2(x + 95, 0), new Vector2(x - 405, 1080), new Vector2(x - 500, 1080), Color.white.A(.035f));
            }
            for (int i = 0; i < 18; i++)
            {
                float sx = Mathf.Repeat(i * 257.3f + _t * (8 + i % 5 * 5), p.W + 120) - 60,
                    sy = 1130 - Mathf.Repeat(i * 137.7f + _t * (22 + i % 4 * 9), 1220), s = 9 + i % 4 * 7;
                p.Push();
                p.Move(sx, sy);
                p.Turn(_t * (20 + i * 3));
                if (i % 3 == 0) p.Star(0, 0, s, Color.white.A(.13f));
                else if (i % 3 == 1) p.Rect(-s * .7f, -s * .7f, s * 1.4f, s * 1.4f, Color.white.A(.09f), s * .3f);
                else p.Ring(0, 0, s, s * .32f, Color.white.A(.12f));
                p.Pop();
            }
        }

        private readonly int[] _votes = new int[3];

        private void Voting(Painter p, bool reveal)
        {
            Backdrop(p, Conv.Hex(0x4A2AA8), Conv.Hex(0x1C0E48));
            float left = Net.PhaseLeft;
            Ui.SlideIn(_age, 0, 0, -120);
            p.Title(reveal ? "Trommelwirbel …" : "Was spielen wir?", p.W / 2, 82, 88, Pal.Yellow);
            p.Text($"Runde {S.Round} von {S.Settings.Rounds}", p.W / 2, 150, 30, Pal.Soft, Align.Center);
            p.Pop();
            if (!reveal)
            {
                float f = S.PhaseMsTotal > 0 ? left / (S.PhaseMsTotal / 1000f) : 0;
                p.Arc(p.W - 110, 100, 46, 13, 0, 360, Pal.Night.A(.6f));
                p.Arc(p.W - 110, 100, 46, 13, 0, 360 * f, left < 5 ? Pal.Red : Pal.Cyan);
                p.Title(Mathf.CeilToInt(left).ToString(), p.W - 110, 98, 46, Color.white);
                int c = Mathf.CeilToInt(left);
                if (c != _count && c <= 5 && c > 0)
                {
                    _count = c;
                    Sound.Play("tick", .7f);
                }
            }

            for (int i = 0; i < 3; i++) _votes[i] = 0;
            foreach (var q in S.Players)
                if (S.Votes[q.Slot] >= 0 && S.Votes[q.Slot] < 3 && q.Online) _votes[S.Votes[q.Slot]]++;
            int win = -1;
            for (int i = 0; i < 3; i++)
                if (S.VoteOptions[i] == S.GameId) win = i;
            int hot = -1;
            bool done = false;
            int opts = 0;
            foreach (var o in S.VoteOptions)
                if (o != 255) opts++;
            float w = Mathf.Min(520, (p.W - 200) / 3 - 40), gap = 44, total = opts * w + (opts - 1) * gap;
            int column = 0;

            if (reveal && win >= 0)
            {
                float T = 2.5f, k = Mathf.Clamp01(_age / T);
                int steps = opts > 1 ? 3 * 6 + win : win;
                int cur = Mathf.FloorToInt(Ease.OutCubic(k) * (steps + .999f));
                hot = opts > 1 ? cur % 3 : win;
                if (S.VoteOptions[hot] == 255) hot = win;
                if (cur != _spinAt)
                {
                    _spinAt = cur;
                    if (k < 1) Sound.Play("spin", .8f, .9f + k * .4f);
                }
                done = k >= 1;
                if (done && _settle != S.Round)
                {
                    _settle = S.Round;
                    Sound.Play("chosen", 1);
                    hot = win;
                }
                if (done) hot = win;
            }
            for (int i = 0; i < 3; i++)
            {
                var g = MinigameRegistry.Get(S.VoteOptions[i]);
                if (g == null) continue;
                float x = p.W / 2 - total / 2 + column++ * (w + gap), y = 206, h = 650;
                bool mine = Net.MySlot >= 0 && S.Votes[Net.MySlot] == i;
                float ho = 0;
                Ui.SlideIn(reveal ? 9 : _age, 1 + i * 2, 0, 500);
                if (!reveal && Ui.Hit("wahl" + i, x, y, w, h, out ho, out _))
                {
                    Net.SendByte(Msg.Vote, i);
                    Sound.Play("ui_confirm", .8f);
                }
                if (!reveal && In.Digit == i + 1)
                {
                    Net.SendByte(Msg.Vote, i);
                    Sound.Play("ui_confirm", .8f);
                }

                float sel = reveal ? (hot == i ? 1 : 0) : mine ? .55f : 0;
                float ss = Ui.Anim("wk" + i, sel, 16), fade = done && i != win ? Ui.Anim("wf" + i, .22f, 6, 1) : Ui.Anim("wf" + i, 1, 30, 1);
                float zoom = 1 + ho * .025f + ss * .045f + (done && i == win ? Ease.Pulse(Mathf.Clamp01((_age - 2.5f) * 2.2f)) * .07f : 0);
                p.Alpha(fade);
                p.ScaleAt(x + w / 2, y + h / 2, zoom, done && i == win ? Mathf.Sin(_t * 5) * 1.2f : 0);
                Color a = Conv.Hex(g.ColorA), b = Conv.Hex(g.ColorB);

                p.Shadow(x, y + 16, w, h, Conv.Hex(0x080212, .6f), 34, 30);
                p.RectV(x, y, w, h, a, b, 34);
                p.Push();
                p.Clip(x, y, w, h);
                for (int r = 0; r < 12; r++)
                {
                    float an = r * 30 + _t * 8;
                    p.Push();
                    p.Move(x + w / 2, y + 205);
                    p.Turn(an);
                    p.Tri(0, 0, 60, -460, -60, -460, Color.white.A(.055f));
                    p.Pop();
                }
                p.Pop();
                Icons.Game(p, g.Id, x + w / 2, y + 205, 158 + ss * 10, _t + i);
                p.Title(g.Name, x + w / 2, y + 408, 56, Color.white, Align.Center, 5, null, w - 40);
                p.Text(g.Tagline, x + w / 2, y + 460, 28, Color.white, Align.Center, null, 0, null, 0, w - 50);
                float tw = Typeface.Body.Width(g.Perspective, 21) + 34;
                p.Rect(x + w / 2 - tw / 2, y + 486, tw, 36, Pal.Night.A(.45f), 18);
                p.Text(g.Perspective, x + w / 2, y + 504, 21, Color.white, Align.Center);
                if (ss > .02f) p.Frame(x - 5, y - 5, w + 10, h + 10, Pal.Yellow.A(ss * 1.8f), 9, 38);

                int v = _votes[i], per = 8, k2 = 0;
                float fr = v > 16 ? 18 : 23;
                foreach (var q in S.Players)
                {
                    if (S.Votes[q.Slot] != i || !q.Online) continue;
                    int row = k2 / per, col = k2 % per;
                    int inRow = Mathf.Min(per, v - row * per);
                    float fx = x + w / 2 + (col - (inRow - 1) / 2f) * (fr * 2 + 8), fy = y + 556 + row * (fr * 2 + 2) - (v > 16 ? 12 : 0);
                    float pop = Ease.OutBack(Ui.Anim("vf" + S.Round + "_" + q.Slot + "_" + i, 1, 9));
                    Ui.Face(q.Avatar, fx, fy, fr * pop);
                    k2++;
                }
                if (!reveal)
                {
                    p.Circle(x + 34, y + 34, 25, Pal.Night.A(.55f));
                    p.Text((i + 1).ToString(), x + 34, y + 34, 28, Color.white, Align.Center, Typeface.Title);
                }
                if (v > 0)
                {
                    p.Rect(x + w - 86, y + 14, 72, 44, Pal.Yellow, 22);
                    p.Text(v.ToString(), x + w - 50, y + 36, 32, Pal.Ink, Align.Center, Typeface.Title);
                }
                p.Pop();
            }
            if (!reveal)
            {
                int open = 0;
                foreach (var q in S.Players)
                    if (!q.Bot && q.Online && S.Votes[q.Slot] < 0) open++;
                p.Text(open > 0 ? $"{open} {(open == 1 ? "Stimme fehlt" : "Stimmen fehlen")} noch" : "Alle haben abgestimmt!", p.W / 2, 924, 30,
                    Pal.Soft, Align.Center);
                p.Text("Klicken oder 1 / 2 / 3 drücken – bei Gleichstand entscheidet das Los", p.W / 2, 966, 24, Pal.Dim, Align.Center);
            }
        }

        // ---------------------------------------------------------------- Regeln

        private void Rules(Painter p)
        {
            var g = Info;
            if (g == null) return;
            Color a = Conv.Hex(g.ColorA), b = Conv.Hex(g.ColorB);
            Backdrop(p, Conv.Mix(a, Pal.Night, .25f), Conv.Mix(b, Pal.Night, .5f));
            Ui.Fit(p, 1720, () => RuleSheet(p, g, a, b));
        }

        private void RuleSheet(Painter p, MinigameInfo g, Color a, Color b)
        {
            float cx = p.W / 2, x = cx - 830;
            Ui.SlideIn(_age, 0, -500, 0);
            p.Shadow(x, 206, 560, 560, Pal.Night.A(.5f), 44, 30);
            p.RectV(x, 190, 560, 560, a, b, 44);
            p.Frame(x, 190, 560, 560, Color.white.A(.35f), 6, 44);
            Icons.Game(p, g.Id, x + 280, 460, 215, _t);
            p.Pop();

            Ui.SlideIn(_age, 0, 0, -160);
            Menus.Wobble(p, g.Name, cx - Typeface.Title.Width(g.Name, 104) / 2 - g.Name.Length * 1.8f, 92, 104, Color.white, Pal.Yellow, _t, _age);
            p.Pop();
            float rx = cx - 220, y = 190;
            Ui.SlideIn(_age, 2, 500, 0);
            p.Card(rx, y, 1050, 290, Pal.Night.A(.72f));
            float yy = y + 54;
            for (int i = 0; i < g.Rules.Length; i++)
            {
                p.Circle(rx + 52, yy, 21, Pal.Yellow);
                p.Text((i + 1).ToString(), rx + 52, yy, 27, Pal.Ink, Align.Center, Typeface.Title);
                float hh = p.Paragraph(g.Rules[i], rx + 92, yy, 920, 30, Color.white, Align.Left, 1.2f);
                yy += Mathf.Max(68, hh + 24);
            }
            p.Pop();

            Ui.SlideIn(_age, 4, 500, 0);
            y = 500;
            float ch = 70 + g.Controls.Length * 58;
            p.Card(rx, y, 1050, ch, Pal.Night.A(.72f));
            p.Text("Steuerung", rx + 36, y + 38, 27, Pal.Cyan);
            yy = y + 86;
            foreach (var c in g.Controls)
            {
                string keys = In.Pad && c.Pad != "–" ? c.Pad : c.Keys;
                float w = p.KeyCap(keys, rx + 36, yy, 26);
                p.Text(c.Action, rx + 36 + w + 24, yy, 28, Color.white);
                yy += 58;
            }
            p.Pop();
            Ui.SlideIn(_age, 5, 0, 200);
            if (!string.IsNullOrEmpty(g.BonusRule))
            {
                float tw = Typeface.Body.Width("Bonus: " + g.BonusRule, 25) + 56;
                p.Rect(x + 280 - tw / 2, 776, tw, 48, Pal.Gold.A(.92f), 24);
                p.Text("Bonus: " + g.BonusRule, x + 280, 800, 25, Pal.Ink, Align.Center);
            }
            p.Pop();
            ReadyRow(p, 906, "Verstanden!", true);
        }

        /// <summary>Bereit-Knopf mit Porträts aller Spieler, die schon fertig sind.</summary>
        private void ReadyRow(Painter p, float y, string label, bool countdown)
        {
            float cx = p.W / 2;
            bool rd = Net.Me != null && Net.Me.Ready;
            int humans = 0;
            foreach (var q in S.Players)
                if (!q.Bot && q.Online) humans++;
            Ui.SlideIn(_age, 6, 0, 200);
            if (Ui.Button("ok", cx - 190, y, 380, 84, rd ? "Warte auf andere …" : label, rd ? BtnStyle.Good : BtnStyle.Primary, !rd, 0, "ready"))
                Net.SendBool(Msg.Ready, true);
            if (countdown)
            {
                float f = S.PhaseMsTotal > 0 ? Net.PhaseLeft / (S.PhaseMsTotal / 1000f) : 0;
                p.Bar(cx - 190, y + 102, 380, 10, f, Pal.Cyan, Pal.Night.A(.6f));
            }
            int i = 0;
            float r = humans > 16 ? 19 : 25;
            foreach (var q in S.Players)
            {
                if (q.Bot || !q.Online) continue;
                float side = i % 2 == 0 ? -1 : 1;
                float fx = cx + side * (230 + i / 2 * (r * 2 + 9));
                if (Mathf.Abs(fx - cx) < p.W / 2 - 40)
                {
                    Ui.Face(q.Avatar, fx, y + 42, r, true, q.Ready ? 1 : .35f);
                    if (q.Ready)
                    {
                        p.Circle(fx + r * .7f, y + 42 + r * .7f, 11, Pal.Night);
                        Icons.Check(p, fx + r * .7f, y + 42 + r * .7f, 11, Pal.Lime);
                    }
                }
                i++;
            }
            p.Pop();
        }

        // ---------------------------------------------------------------- Im Spiel

        private void Big(Painter p, string s, float k, Color c)
        {
            if (k >= 1 || k < 0) return;
            float z = k < .25f ? Mathf.Lerp(2.4f, 1, Ease.OutCubic(k / .25f)) : 1 + (k - .25f) * .12f;
            p.Push();
            p.Alpha(Mathf.Clamp01(k * 9) * Mathf.Clamp01((1 - k) * 4));
            p.ScaleAt(p.W / 2, 460, z, (1 - Mathf.Clamp01(k * 4)) * -8);
            p.Title(s, p.W / 2, 460, 260, c);
            p.Pop();
        }

        private void Countdown(Painter p)
        {
            float tick = -(float)Net.ServerTick * Proto.Dt;
            int n = Mathf.CeilToInt(tick);
            if (n < 1 || n > 3) return;
            if (n != _count)
            {
                _count = n;
                Sound.Play("count", .9f, 1 + (3 - n) * .06f);
            }
            Big(p, n.ToString(), 1 - (tick - (n - 1)), n == 3 ? Pal.Cyan : n == 2 ? Pal.Pink : Pal.Orange);
            if (Info != null) p.Title(Info.Name, p.W / 2, 700, 62, Color.white);
        }

        private void Outro(Painter p)
        {
            float k = Mathf.Clamp01(_age / .35f);
            p.Rect(0, 400, p.W * Ease.OutCubic(k), 170, Pal.Night.A(.8f));
            p.Push();
            p.Move((1 - Ease.OutBack(k)) * -900, 0);
            p.Title("FERTIG!", p.W / 2, 484, 140, Pal.Yellow);
            p.Pop();
        }

        // ---------------------------------------------------------------- Ergebnis und Rangliste

        private void Results(Painter p)
        {
            var rows = S.Results;
            int n = rows.Count;
            var g = Info;
            Ui.SlideIn(_age, 0, 0, -140);
            p.Title(g != null ? g.Name : "Ergebnis", p.W / 2, 76, 78, Pal.Yellow);
            p.Text($"Runde {S.Round} von {S.Settings.Rounds}", p.W / 2, 136, 28, Pal.Soft, Align.Center);
            p.Pop();
            int cols = n > 11 ? 2 : 1, per = Mx.CeilDiv(Mathf.Max(1, n), cols);
            float rh = Mathf.Min(66, 740f / per), w = cols == 1 ? 1180 : Mathf.Min(900, p.W / 2 - 40),
                x0 = p.W / 2 - (cols * w + (cols - 1) * 20) / 2;

            // Von hinten nach vorn aufdecken, damit es spannend bleibt
            float gap = Mathf.Min(.16f, 1.6f / Mathf.Max(1, n));
            for (int i = 0; i < n; i++)
            {
                var r = rows[i];
                float at = .3f + (n - 1 - i) * gap;
                float k = Mathf.Clamp01((_age - at) / .3f);
                if (k <= 0) continue;
                if (n - i > _resultShown)
                {
                    _resultShown = n - i;
                    Sound.Play("points", .6f, .8f + .7f * (n - i) / n);
                }
                var pl = S.Get(r.Slot);
                if (pl == null) continue;
                bool me = r.Slot == Net.MySlot;
                float x = x0 + i / per * (w + 20) + (1 - Ease.OutBack(k)) * (i / per == 0 ? -200 : 200), y = 178 + i % per * rh, h = rh - 7,
                    f = Mathf.Min(30, h * .48f);
                p.Push();
                p.Alpha(k);
                p.Rect(x, y, w, h, me ? Pal.Yellow : r.Rank <= 3 ? Conv.Mix(Pal.Place(r.Rank), Pal.Panel, .62f) : Pal.Panel.A(.92f), h * .3f);
                var ink = me ? Pal.Ink : Color.white;
                p.Title(r.Rank.ToString(), x + 42, y + h / 2, f * 1.35f, me ? Color.white : Pal.Place(r.Rank));
                Ui.Face(pl.Avatar, x + 104, y + h / 2, h * .46f, true);
                p.Text(pl.Name, x + 104 + h * .62f, y + h / 2, f, ink, Align.Left, null, 0, null, 0, w * .27f);
                float right = x + w - 24;
                int pts = Mathf.RoundToInt(r.Points * Ease.OutCubic((_age - at - .2f) / .5f));
                p.Title("+" + pts, right, y + h / 2, f * 1.25f, me ? Color.white : Pal.Lime, Align.Right);
                float dx = right - 100;
                if (r.Bonus > 0)
                {
                    float bw = Typeface.Body.Width("+" + r.Bonus, f * .9f) + 24;
                    float bk = Ease.OutBack((_age - at - .55f) / .3f);
                    if (bk > 0)
                    {
                        if (_age - at - .55f < _dt * 1.5f && r.Bonus > 0 && me) Sound.Play("bonus", .8f);
                        p.Push();
                        p.ScaleAt(dx - bw / 2, y + h / 2, bk);
                        p.Rect(dx - bw, y + h * .2f, bw, h * .6f, Pal.Gold, h * .3f);
                        p.Text("+" + r.Bonus, dx - bw / 2, y + h / 2, f * .9f, Pal.Ink, Align.Center);
                        p.Pop();
                        if (cols == 1)
                            p.Text(r.BonusText, dx - bw - 14, y + h / 2, f * .72f, me ? Pal.Ink : Pal.Gold, Align.Right, null, 0, null, 0, 230);
                        dx -= bw + (cols == 1 ? 14 + Mathf.Min(230, Typeface.Body.Width(r.BonusText, f * .72f)) : 0) + 14;
                    }
                }
                p.Text(r.Detail, x + 104 + h * .62f + w * .28f, y + h / 2, f * .82f, me ? Pal.Ink : Pal.Soft, Align.Left, null, 0, null, 0,
                    Mathf.Max(60, dx - (x + 104 + h * .62f + w * .28f) - 10));
                p.Pop();
            }
            if (_age > 1.6f) ReadyRow(p, 946, "Weiter", false);
            EmoteBar(p, 954);
        }

        private readonly List<PlayerInfo> _old = new List<PlayerInfo>();
        private readonly Dictionary<int, int> _gain = new Dictionary<int, int>();

        private void Standings(Painter p)
        {
            var now = S.Ranking();
            int n = now.Count;
            if (n == 0) return;
            _gain.Clear();
            foreach (var r in S.Results) _gain[r.Slot] = r.Points + r.Bonus;
            _old.Clear();
            _old.AddRange(now);
            _old.Sort((a, b) =>
            {
                int sa = a.Score - Gain(a.Slot), sb = b.Score - Gain(b.Slot);
                return sa != sb ? sb.CompareTo(sa) : a.Id.CompareTo(b.Id);
            });
            Ui.SlideIn(_age, 0, 0, -140);
            p.Title(S.Round >= S.Settings.Rounds ? "Endstand … fast!" : "Gesamtstand", p.W / 2, 76, 80, Pal.Yellow);
            p.Text(S.Round >= S.Settings.Rounds
                    ? "Gleich kommt die Siegerehrung"
                    : $"Noch {S.Settings.Rounds - S.Round} {(S.Settings.Rounds - S.Round == 1 ? "Runde" : "Runden")}",
                p.W / 2, 138, 28, Pal.Soft, Align.Center);
            p.Pop();

            float mv = Ease.Smooth((_age - 1.0f) / .9f), cnt = Mathf.Clamp01((_age - .5f) / .7f);
            int cols = n > 12 ? 2 : 1, per = Mx.CeilDiv(n, cols);
            float rh = Mathf.Min(64, 740f / per), w = cols == 1 ? 1000 : Mathf.Min(880, p.W / 2 - 40),
                x0 = p.W / 2 - (cols * w + (cols - 1) * 24) / 2;
            int max = Mathf.Max(1, now[0].Score);
            Vector2 Pos(int i) => new Vector2(x0 + i / per * (w + 24), 178 + i % per * rh);

            for (int i = n - 1; i >= 0; i--)
            {
                var pl = now[i];
                int o = _old.IndexOf(pl);
                var a = Pos(o);
                var b = Pos(i);
                var q = Vector2.Lerp(a, b, mv);
                float h = rh - 7, f = Mathf.Min(29, h * .5f);
                bool me = pl.Slot == Net.MySlot;
                float k = Mathf.Clamp01((_age - o * .02f) / .25f);
                int score = pl.Score - Gain(pl.Slot) + Mathf.RoundToInt(Gain(pl.Slot) * cnt);
                p.Push();
                p.Alpha(k * (pl.Online ? 1 : .45f));
                if (o > i && mv > 0 && mv < 1) p.ScaleAt(q.x + w / 2, q.y + h / 2, 1 + Ease.Pulse(mv) * .04f);
                p.Rect(q.x, q.y, w, h, Pal.PanelDark.A(.92f), h * .3f);
                float bw = Mathf.Max(h * 1.5f, w * Mathf.Clamp01(score / (float)max));
                var c = Conv.PlayerColor(pl.Avatar.Color);
                p.RectV(q.x, q.y, bw, h, Conv.Mix(c, Pal.Panel, .35f).A(.85f), Conv.Mix(c, Pal.Night, .45f).A(.85f), h * .3f);
                if (me) p.Frame(q.x - 2, q.y - 2, w + 4, h + 4, Pal.Yellow, 4, h * .33f);
                int place = mv > .5f ? i + 1 : o + 1;
                p.Title(place.ToString(), q.x + 40, q.y + h / 2, f * 1.35f, Pal.Place(place));
                Ui.Face(pl.Avatar, q.x + 100, q.y + h / 2, h * .46f, true);
                p.Text(pl.Name, q.x + 100 + h * .65f, q.y + h / 2, f, Color.white, Align.Left, null, 4, Pal.Night.A(.8f), 0, w * .45f);
                if (o != i && mv > .6f)
                {
                    bool up = o > i;
                    float ax = q.x + w - 190;
                    var ac = up ? Pal.Lime : Pal.Red;
                    if (up) p.Tri(ax - 10, q.y + h / 2 + 8, ax, q.y + h / 2 - 10, ax + 10, q.y + h / 2 + 8, ac);
                    else p.Tri(ax - 10, q.y + h / 2 - 8, ax + 10, q.y + h / 2 - 8, ax, q.y + h / 2 + 10, ac);
                    p.Text(Mathf.Abs(o - i).ToString(), ax + 18, q.y + h / 2, f * .85f, ac);
                }
                if (pl.Wins > 0 && cols == 1)
                {
                    Icons.Crown(p, q.x + w - 290, q.y + h / 2, 11, Pal.Gold);
                    p.Text(pl.Wins + "×", q.x + w - 268, q.y + h / 2, f * .8f, Pal.Gold);
                }
                p.Title(score.ToString(), q.x + w - 28, q.y + h / 2, f * 1.3f, Color.white, Align.Right);
                p.Pop();
            }
            if (_age > 1.4f)
                ReadyRow(p, 946, S.Round >= S.Settings.Rounds ? "Zur Siegerehrung!" : "Nächste Runde", false);
            EmoteBar(p, 954);
        }

        private int Gain(int slot) => _gain.TryGetValue(slot, out int v) ? v : 0;

        private void PodiumButtons(Painter p)
        {
            if (_age < 10) return;
            Ui.SlideIn(_age - 10, 0, 0, 160);
            if (Net.IsLeader)
            {
                if (Ui.Button("nochmal", 40, 960, 420, 88, "Zurück in die Lobby", BtnStyle.Primary, true, 0, "ui_confirm"))
                    Net.SendSimple(Msg.BackToLobby);
            }
            else
                p.Text("Der Chef bringt euch gleich zurück in die Lobby.", 44, 1010, 27, Pal.Soft, Align.Left, null, 4, Pal.Night);
            p.Pop();
            EmoteBar(p, 962, true);
        }

        // ---------------------------------------------------------------- Emotes, Meldungen, Overlays

        private void EmoteBar(Painter p, float y, bool right = false)
        {
            float s = 27, w = Icons.EmoteNames.Length * (s * 2 + 6), x = right ? p.W / 2 - w / 2 + 60 : p.W - 24 - w;
            if (!right && p.W < 1700) return;
            Ui.SlideIn(_age, 6, 0, 160);
            for (int i = 0; i < Icons.EmoteNames.Length; i++)
            {
                float ex = x + s + i * (s * 2 + 6), ey = y + 40;
                bool fire = Ui.Hit("emo" + i, ex - s, ey - s, s * 2, s * 2, out float ho, out _);
                if (fire || In.Digit == i + 1 && !Ui.Editing && S.Phase != Phase.Voting) Net.SendByte(Msg.Emote, i);
                p.Circle(ex, ey, s + ho * 3, Pal.Night.A(.7f));
                Icons.Emote(p, i, ex, ey, (s - 5) * (1 + ho * .18f));
            }
            p.Pop();
        }

        private void Bubbles(Painter p)
        {
            for (int i = _bubbles.Count - 1; i >= 0; i--)
            {
                var b = _bubbles[i];
                float a = _t - b.At;
                if (a > 2.6f)
                {
                    _bubbles.RemoveAt(i);
                    continue;
                }
                var pl = S.Get(b.Slot);
                if (pl == null) continue;
                float x = 90 + b.X * 300 + Mathf.Sin(a * 3 + b.X * 9) * 16, y = 900 - Ease.OutCubic(a / 2.6f) * 380,
                    k = Ease.OutBack(a / .25f);
                p.Push();
                p.Alpha(Mathf.Clamp01((2.6f - a) * 2));
                p.ScaleAt(x, y, k);
                Icons.Emote(p, b.Emote % 8, x, y, 42);
                Ui.Face(pl.Avatar, x + 38, y + 36, 21);
                p.Pop();
            }
        }

        /// <summary>Alles, was über Spiel und Menüs liegt.</summary>
        public void Overlay(Painter p)
        {
            Bubbles(p);
            float ty = 1010;
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                float a = _t - _toasts[i].At;
                if (a > 3.6f)
                {
                    _toasts.RemoveAt(i);
                    continue;
                }
            }
            if (S.Phase != Phase.Lobby)
                for (int i = _toasts.Count - 1; i >= 0; i--)
                {
                    ToastRow(p, _toasts[i], 24, ty);
                    ty -= 56;
                }
            else
                for (int i = _toasts.Count - 1; i >= 0; i--)
                {
                    ToastRow(p, _toasts[i], p.W / 2 - 200, 130 + (_toasts.Count - 1 - i) * 56);
                }

            if (In.Tab && !_app.PauseOpen && S.Phase >= Phase.Voting && S.Phase != Phase.Standings && S.Phase != Phase.Podium)
                Board(p);
            if (S.Paused) PizzaBreak(p);
            if (Net.State == GameClient.Mode.Recovering)
            {
                Ui.Layer();
                p.Rect(0, 0, p.W, 1080, Pal.Night.A(.7f));
                p.Card(p.W / 2 - 430, 420, 860, 210, Pal.Panel);
                p.Title(Net.StatusText, p.W / 2, 490, 44, Pal.Yellow, Align.Center, -1, null, 800);
                p.Text("Punkte und Runde bleiben erhalten.", p.W / 2, 560, 28, Pal.Soft, Align.Center);
            }

            if (_app.PauseOpen) Pause(p);
            else
            {
                _pauseAge = 0;
                _options = false;
                _confirmClose = false;
            }
        }

        private void ToastRow(Painter p, Toast t, float x, float y)
        {
            float a = _t - t.At, o = Ease.OutBack(a / .3f);
            float w = Typeface.Body.Width(t.Text, 25) + 48;
            p.Push();
            p.Alpha(Mathf.Clamp01((3.6f - a) * 2));
            p.Move((1 - o) * -80, 0);
            p.Rect(x, y - 23, w, 46, Pal.Night.A(.85f), 23);
            p.Frame(x, y - 23, w, 46, Pal.Cyan.A(.5f), 2.5f, 23);
            p.Text(t.Text, x + 24, y, 25, Color.white);
            p.Pop();
        }

        /// <summary>Rangliste, solange Tab gehalten wird – jederzeit verfügbar.</summary>
        private void Board(Painter p)
        {
            var l = S.Ranking();
            int n = l.Count, cols = n > 16 ? 2 : 1, per = Mx.CeilDiv(n, cols);
            float w = 560, rh = Mathf.Min(50, 780f / per), W = cols * w + 60, h = 110 + per * rh;
            float x = p.W / 2 - W / 2, y = 540 - h / 2;
            p.Card(x, y, W, h, Pal.Panel.A(.96f));
            p.Title("Rangliste", p.W / 2, y + 48, 44, Pal.Yellow);
            for (int i = 0; i < n; i++)
            {
                float rx = x + 30 + i / per * w, ry = y + 90 + i % per * rh;
                bool me = l[i].Slot == Net.MySlot;
                p.Rect(rx, ry, w - 10, rh - 5, me ? Pal.Yellow : Color.white.A(.06f), 12);
                var ink = me ? Pal.Ink : Color.white;
                p.Text((i + 1).ToString(), rx + 34, ry + rh / 2 - 2, 25, me ? Pal.Ink : Pal.Place(i + 1), Align.Center, Typeface.Title);
                Ui.Face(l[i].Avatar, rx + 82, ry + rh / 2 - 2, rh * .4f, false);
                p.Text(l[i].Name, rx + 114, ry + rh / 2 - 2, 25, ink, Align.Left, null, 0, null, 0, 270);
                p.Text(l[i].Score.ToString(), rx + w - 34, ry + rh / 2 - 2, 27, me ? Pal.Ink : Pal.Yellow, Align.Right, Typeface.Title);
            }
        }

        private float _copiedOnline = -9;

        /// <summary>Zweite Zeile unter dem Raumcode: Ist der Raum auch übers Internet erreichbar?</summary>
        private void OnlineRow(Painter p, float x, float y, string code)
        {
            var o = _app.Online;
            p.Rect(x + 26, y - 4, 400, 2, Color.white.A(.12f));
            if (code.Length > 0)
            {
                p.Text("Online", x + 26, y + 20, 22, Pal.Soft);
                p.Text(code, x + 108, y + 20, 32, Pal.Cyan, Align.Left, Typeface.Title);
                if (Ui.Button("kopieren2", x + 328, y, 104, 42, _t - _copiedOnline < 1.5f ? "Kopiert" : "Kopieren", BtnStyle.Quiet, true, 19))
                {
                    WebPage.Copy(WebPage.Invite(code));
                    _copiedOnline = _t;
                }
            }
            else if (_app.Server == null) p.Text("Nur im LAN erreichbar", x + 26, y + 20, 21, Pal.Dim);
            else if (o != null && o.State != RelayHost.Mode.Failed)
                p.Text("Online wird geöffnet …", x + 26, y + 20, 22, Pal.Soft);
            else
            {
                p.Text(o == null ? "Freunde von auswärts?" : o.Problem, x + 26, y + 20, o == null ? 21 : 17, o == null ? Pal.Dim : Pal.Red,
                    Align.Left, null, 0, null, 0, 265);
                if (Ui.Button("online", x + 300, y, 132, 42, o == null ? "Online öffnen" : "Nochmal", BtnStyle.Normal, true, 18))
                    _app.GoOnline();
            }
        }

        private float _botsOnly;    // Sekunden, seit kein Mensch mehr mitspielt

        /// <summary>Spielen nur noch Bots, kann man vorspulen oder den Rest überspringen.</summary>
        private void BotsOnly(Painter p)
        {
            _botsOnly = S.OnlyBots ? _botsOnly + _dt : 0;
            float k = Ui.Anim("nurbots", _botsOnly > .5f ? 1 : 0, 12);
            if (k < .02f) return;
            const float w = 1010, h = 84;
            float x = p.W / 2 - w / 2, y = 886 + (1 - k) * 60, cy = y + h / 2;
            p.Push();
            p.Alpha(k);
            p.Rect(x, y, w, h, Pal.Night.A(.86f), 28);
            p.Frame(x, y, w, h, Pal.Cyan.A(.45f), 2.5f, 28);

            if (S.Speed == GameSpeed.Skip)
                p.Text("Der Rest wird ausgerechnet …", p.W / 2, cy, 30, Pal.Yellow, Align.Center);
            else
            {
                // Erst nach einem Moment scharf, damit niemand versehentlich im letzten Sprung draufdrückt
                bool on = _botsOnly > 1f && !_app.PauseOpen && !S.Paused, fast = S.Speed == GameSpeed.Fast;
                p.Text(fast ? "Vierfaches Tempo" : "Nur noch Bots im Spiel", x + 32, cy, 29, fast ? Pal.Yellow : Color.white);
                float bx = x + 370;
                p.KeyCap(In.Pad ? "RB" : "V", bx, cy, 24);
                if (Ui.Button("vorspulen", bx + 60, y + 12, 236, 60, fast ? "Normales Tempo" : "Vorspulen", fast ? BtnStyle.Good : BtnStyle.Normal,
                            on, 26)
                        || on && In.FastDown)
                    Net.SendByte(Msg.Speed, fast ? GameSpeed.Normal : GameSpeed.Fast);
                bx += 320;
                p.KeyCap(In.Pad ? "Y" : "U", bx, cy, 24);
                if (Ui.Button("ueberspringen", bx + 50, y + 12, 236, 60, "Überspringen", BtnStyle.Primary, on, 26) || on && In.SkipDown)
                    Net.SendByte(Msg.Speed, GameSpeed.Skip);
            }
            p.Pop();
        }

        private void PizzaBreak(Painter p)
        {
            Ui.Layer();
            p.Rect(0, 0, p.W, 1080, Pal.Night.A(.82f));
            float cx = p.W / 2;
            p.Push();
            p.Move(cx, 400);
            p.Turn(_t * 14);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45, o = 14 + Mathf.Max(0, Mathf.Sin(_t * 1.4f - i * .5f)) * 34;
                p.Push();
                p.Turn(a);
                p.Move(0, -o);
                p.Tri(0, 0, -72, -180, 72, -180, Conv.Hex(0xFFC94A));
                p.Rect(-78, -200, 156, 32, Conv.Hex(0xC9772E), 16);
                p.Circle(-20, -126, 17, Conv.Hex(0xD8352E));
                p.Circle(24, -92, 15, Conv.Hex(0xD8352E));
                p.Pop();
            }
            p.Pop();
            p.Title("Pizza-Pause!", cx, 740, 120, Pal.Yellow);
            p.Text("Der Chef hat angehalten. Fettfinger bitte vor dem Weiterspielen abwischen.", cx, 828, 30, Pal.Soft, Align.Center);
            if (Net.IsLeader && !_app.PauseOpen
                    && Ui.Button("weiter", cx - 170, 890, 340, 88, "Weiter geht's", BtnStyle.Primary, true, 0, "ui_confirm"))
                Net.SendBool(Msg.Pause, false);
        }

        private void Pause(Painter p)
        {
            Ui.Layer();
            _pauseAge += _dt;
            p.Rect(0, 0, p.W, 1080, Pal.Night.A(.66f * Mathf.Clamp01(_pauseAge * 6)));
            if (_options)
            {
                _optAge += _dt;
                Menus.OptionsPage(p, _optAge, () => _options = false);
                return;
            }
            float cx = p.W / 2;
            bool host = _app.Server != null, lead = Net.IsLeader, game = S.Phase != Phase.Lobby;
            int n = 2 + (lead && game ? 2 : 0) + 1;
            float h = 210 + n * 92;
            float y = 540 - h / 2;
            float k = Ease.OutBack(_pauseAge / .28f);
            p.Push();
            p.ScaleAt(cx, 540, Mathf.Lerp(.8f, 1, k));
            p.Card(cx - 300, y, 600, h, Pal.Panel);

            if (_confirmClose)
            {
                p.Title("Und die anderen?", cx, y + 60, 50, Pal.Yellow);
                p.Paragraph("Das Spiel läuft auf deinem Rechner. Du kannst es an den nächsten Spieler übergeben – Punkte und Runde bleiben erhalten – oder den Raum für alle schließen.",
                    cx - 250, y + 122, 500, 26, Color.white, Align.Center);
                bool heir = !WebPage.Active && S.Players.Exists(o => !o.Bot && o.Online && o.Slot != Net.MySlot && o.Address != 0);
                if (Ui.Button("uebergabe", cx - 250, y + h - 278, 500, 76, heir ? "Übergeben und gehen" : "Übergabe geht nur im LAN",
                        BtnStyle.Primary, heir))
                    _app.LeaveRoom(true);
                if (Ui.Button("schliessen", cx - 250, y + h - 188, 500, 76, "Raum für alle schließen", BtnStyle.Danger))
                    _app.LeaveRoom(false);
                if (Ui.Button("doch", cx - 250, y + h - 98, 500, 66, "Doch bleiben", BtnStyle.Quiet))
                {
                    _confirmClose = false;
                    _app.PauseOpen = false;
                }
                p.Pop();
                return;
            }
            p.Title("Pause", cx, y + 62, 66, Pal.Yellow);
            p.Text("Für dich – die anderen spielen weiter", cx, y + 114, 23, Pal.Dim, Align.Center);
            float yy = y + 146;
            if (Ui.Button("p1", cx - 250, yy, 500, 78, "Weiterspielen", BtnStyle.Primary)) _app.PauseOpen = false;
            yy += 92;
            if (lead && game)
            {
                if (Ui.Button("p2", cx - 250, yy, 500, 78, S.Paused ? "Pizza-Pause beenden" : "Pizza-Pause für alle", BtnStyle.Good))
                {
                    Net.SendBool(Msg.Pause, !S.Paused);
                    _app.PauseOpen = false;
                }
                yy += 92;
                if (Ui.Button("p3", cx - 250, yy, 500, 78, "Alle zurück in die Lobby", BtnStyle.Normal))
                {
                    Net.SendSimple(Msg.BackToLobby);
                    _app.PauseOpen = false;
                }
                yy += 92;
            }
            if (Ui.Button("p4", cx - 250, yy, 500, 78, "Einstellungen", BtnStyle.Normal))
            {
                _options = true;
                _optAge = 0;
            }
            yy += 92;
            if (Ui.Button("p5", cx - 250, yy, 500, 78, "Raum verlassen", BtnStyle.Danger, true, 0, "ui_back"))
            {
                if (host && S.HumanCount > 1) _confirmClose = true;
                else _app.LeaveRoom();
            }
            p.Pop();
        }
    }
}
