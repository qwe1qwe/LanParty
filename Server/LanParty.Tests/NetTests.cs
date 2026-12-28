using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading;
using LanParty.Core;
using LanParty.Net;

namespace LanParty.Tests
{
    /// <summary>Ein echter Client mit eigenem UDP-Socket, der statt eines Menschen eine kleine KI hat.</summary>
    internal sealed class Robot
    {
        public readonly GameClient Net;
        public readonly PlayerProfile Profile;
        private readonly Random _r;
        private ushort _seq;
        private InputFrame _f;
        private int _cooldown;
        public int Corrections;
        public ServerHost Hosting;
        private int _lastVoteRound = -1;

        public Robot(string name, int seed)
        {
            _r = new Random(seed);
            Profile = new PlayerProfile { Name = name, Avatar = Avatar.Random(new Rng(seed)) };
            Net = new GameClient(Profile) { TakeOver = TakeOver };
        }

        private int TakeOver(SessionState s)
        {
            Hosting = new ServerHost(new ServerConfig
            {
                OwnerHash = Room.HashToken(Profile.Token), Restore = s.Clone(),
                Log = m => Console.WriteLine("      [neuer Host] " + m)
            });
            return Hosting.Start() ? Hosting.Port : 0;
        }

        /// <summary>Ein Takt: Nachrichten holen, abstimmen, bereit melden, Eingaben schicken.</summary>
        public void Tick()
        {
            Net.Poll();
            var s = Net.Session;
            if (Net.State != GameClient.Mode.Online || s == null) return;
            var g = Net.Game;
            if (g != null && g.Cues.Count > 0) g.Cues.Clear();

            if (s.Phase == Phase.Voting && _lastVoteRound != s.Round)
            {
                _lastVoteRound = s.Round;
                int v = _r.Next(3);
                if (s.VoteOptions[v] != 255) Net.SendByte(Msg.Vote, v);
            }
            if ((s.Phase == Phase.Rules || s.Phase == Phase.Results || s.Phase == Phase.Standings) && Net.Me != null && !Net.Me.Ready
                    && _r.Next(30) == 0)
                Net.SendBool(Msg.Ready, true);
            if (g == null || !(s.Phase == Phase.Playing || s.Phase == Phase.Lobby)) return;
            if (_r.Next(20) == 0) _f.SetMove(new V2((float)_r.NextDouble() * 2 - 1, (float)_r.NextDouble() * 2 - 1));
            if (_r.Next(15) == 0) _f.SetAim((float)_r.NextDouble() * 6.28f, (float)_r.NextDouble() * 0.4f - 0.1f);
            _f.Buttons = (byte)(_r.Next(12) == 0 ? _r.Next(16) : _f.Buttons & _r.Next(256));
            _f.Seq = _seq++;
            Net.SendInput(_f);

            Predict(g);
            if (--_cooldown > 0) return;
            _cooldown = 20 + _r.Next(40);
            Commands(g);
        }

        private void Predict(Minigame g)
        {
            switch (g)
            {
                case WalkGame w:
                    w.Mine.Step(_f);
                    Corrections += w.Mine.Corrections;
                    w.Mine.Corrections = 0;
                    break;
                case SchreibtischGP c: c.Mine.Step(_f); break;
                case Kurvenkoller k: k.Mine.Step(_f); break;
                case Huehnerhaufen h: h.Mine.Step(_f); break;
                case Sturzflug f: f.Mine.Step(_f); break;
            }
        }

        private void Commands(Minigame g)
        {
            switch (g)
            {
                case Pizzaturm p:
                    {
                        var t = p.Towers[Net.MySlot];
                        if (t == null) break;
                        float at = (float)(Net.ServerTick * Proto.Dt) - t.Clock;
                        if (at > 0.05f)
                            Net.Command(w =>
                            {
                                w.UShort(t.Height);
                                w.Float(at);
                            });
                        break;
                    }
                case PixelPicasso q:
                    if (q.State == PixelPicasso.Stage.Draw)
                        Net.Command(w =>
                        {
                            w.Byte(0);
                            w.Byte(4);
                            for (int i = 0; i < 4; i++)
                            {
                                w.Byte(_r.Next(144));
                                w.Byte(_r.Next(11));
                            }
                        });
                    break;
                case Fahndung f:
                    if (f.Current != null)
                    {
                        var pos = f.PosAt(f.Current.Crowd[f.Current.Target], f.SceneTime((float)Net.ServerTick));
                        Net.Command(w =>
                        {
                            w.Float(pos.X);
                            w.Float(pos.Y);
                            w.Int((int)Net.ServerTick);
                        });
                    }
                    break;
                case Kruemelgolf k:
                    Net.Command(w =>
                    {
                        w.Float((float)_r.NextDouble() * 6.28f);
                        w.Float((float)_r.NextDouble());
                    });
                    break;
                case SchafImSchafspelz s:
                    Net.Command(w =>
                    {
                        w.Float((float)_r.NextDouble() * 20 - 10);
                        w.Float((float)_r.NextDouble() * 10 - 5);
                    });
                    break;
                case Taktlos t:
                    {
                        float now = t.SongTime((float)Net.ServerTick);
                        int i = Array.FindIndex(t.Song.Times, x => x > now - 0.05f);
                        if (i >= 0 && Math.Abs(t.Song.Times[i] - now) < 0.13f)
                            Net.Command(w =>
                            {
                                w.Byte(0);
                                w.UShort(i);
                                w.Short((int)((now - t.Song.Times[i]) * 1000));
                            });
                        break;
                    }
            }
        }
    }

    internal static class NetTests
    {
        internal static bool Until(Func<bool> done, Action tick, double seconds)
        {
            var sw = Stopwatch.StartNew();
            double next = 0;
            while (!done())
            {
                if (sw.Elapsed.TotalSeconds > seconds) return false;
                if (sw.Elapsed.TotalSeconds >= next)
                {
                    next += 1.0 / 60;
                    tick();
                }
                else Thread.Sleep(1);
            }
            return true;
        }

        /// <summary>Ganze Partie mit echten Sockets: ein Server im eigenen Thread, n Clients.</summary>
        public static bool FullSession(int players, int rounds, uint mask, float maxSeconds)
        {
            Console.WriteLine($"-- {players} Clients, {rounds} Runden über UDP");
            bool ok = true;
            void Check(string what, bool good)
            {
                Console.WriteLine((good ? "  ok   " : "  FEHL ") + what);
                ok &= good;
            }

            var bots = Enumerable.Range(0, players).Select(i => new Robot("Robo" + i, 100 + i)).ToList();
            var errors = new List<string>();
            var server = new ServerHost(new ServerConfig
            {
                OwnerHash = Room.HashToken(bots[0].Profile.Token),
                Settings = new RoomSettings { Rounds = (byte)rounds, GameMask = mask, VoteSeconds = 5 },
                Log = m =>
                {
                    if (m.Contains("FEHLER") || m.Contains("Ungültig"))
                        lock (errors) errors.Add(m);
                    if (m.Contains("Runde ") || m.Contains("Fertig") || m.Contains("Finale"))
                        Console.WriteLine("      " + m);
                }
            });
            Check("Server startet", server.Start());
            void All()
            {
                foreach (var b in bots) b.Tick();
            }

            bots[0].Net.Join(new IPEndPoint(IPAddress.Loopback, server.Port), JoinMode.ByIndex, 0);
            Check("Host verbunden", Until(() => bots[0].Net.State == GameClient.Mode.Online && bots[0].Net.Session != null, All, 5));
            Check("Host ist Chef", bots[0].Net.IsLeader);

            foreach (var b in bots.Skip(1))
                b.Net.Join(new IPEndPoint(IPAddress.Loopback, server.Port), JoinMode.ByIndex, 0);
            Check($"Alle {players} in der Lobby",
                Until(() => bots.All(b => b.Net.Session != null && b.Net.Session.Players.Count == players), All, 10));
            Check("Jede Farbe nur einmal", bots[0].Net.Session.Players.Select(p => p.Avatar.Color).Distinct().Count() == players);

            Until(() => false, All, 1.0);
            bots[0].Net.SendSimple(Msg.Start);
            float worst = 0;
            var cpu = Process.GetCurrentProcess();

            bool done = Until(() => bots.All(b => b.Net.Session != null && b.Net.Session.Phase == Phase.Podium), () =>
            {
                All();
                worst = Math.Max(worst, server.LoadPercent);
            }, maxSeconds);
            Check("Partie bis zum Finale gespielt", done);
            var s0 = bots[0].Net.Session;
            Check($"Alle Clients haben denselben Endstand ({string.Join(", ", s0.Ranking().Take(3).Select(p => p.Name + " " + p.Score))} …)",
                bots.All(b => b.Net.Session.Players.Count == players
                    && b.Net.Session.Players.All(p => s0.Get(p.Slot) != null && s0.Get(p.Slot).Score == p.Score)));

            Check($"Punkte = Summe der Runden", s0.Players.All(p => s0.History.Sum(h => h.Points[p.Slot]) == p.Score));
            Check("Keine Serverfehler", errors.Count == 0);
            foreach (var e in errors.Take(5)) Console.WriteLine("         " + e);
            Console.WriteLine($"       Serverlast höchstens {worst:0.0} % eines Kerns, {server.BytesOut / 1024 / 1024} MB gesendet");

            foreach (var b in bots) b.Net.Dispose();
            server.Stop(Reject.RoomClosed);
            return ok;
        }

        public static bool Special()
        {
            bool ok = true;
            void Check(string what, bool good)
            {
                Console.WriteLine((good ? "  ok   " : "  FEHL ") + what);
                ok &= good;
            }

            Console.WriteLine("-- Raumcode, LAN-Suche, Rauswurf, Wiederverbindung, Host-Übernahme");
            var bots = Enumerable.Range(0, 5).Select(i => new Robot("Spieler" + i, 300 + i)).ToList();
            void All()
            {
                foreach (var b in bots) b.Tick();
            }

            var server = new ServerHost(new ServerConfig
            {
                OwnerHash = Room.HashToken(bots[0].Profile.Token),
                Settings = new RoomSettings { Rounds = 3, VoteSeconds = 5, GameMask = 1 << 1 }
            });
            Check("Server startet", server.Start());
            bots[0].Net.Join(new IPEndPoint(IPAddress.Loopback, server.Port), JoinMode.ByIndex, 0);
            Until(() => bots[0].Net.Session != null, All, 5);

            string code = server.FirstRoomCode;
            Check($"Beitritt per Raumcode {code}",
                bots[1].Net.JoinCode(code.ToLowerInvariant()) && Until(() => bots[1].Net.State == GameClient.Mode.Online, All, 6));
            var watch = Stopwatch.StartNew();
            Check("Beitritt per IP-Adresse", bots[2].Net.JoinAddress("127.0.0.1")
                    && Until(() => bots[2].Net.State == GameClient.Mode.Online, All, 6));
            Check($"… und zwar sofort ({watch.Elapsed.TotalSeconds:0.00} s)", watch.Elapsed.TotalSeconds < 1);

            using (var search = new LanSearch())
                Check("LAN-Suche findet den Raum", Until(() => search.Rooms.Any(r => r.Code == code && r.Humans == 3), () =>
                {
                    All();
                    search.Poll();
                }, 5));
            bots[3].Net.Join(new IPEndPoint(IPAddress.Loopback, server.Port), JoinMode.ByIndex, 0);
            bots[4].Net.Join(new IPEndPoint(IPAddress.Loopback, server.Port), JoinMode.ByIndex, 0);
            Check("Alle fünf da", Until(() => bots.All(b => b.Net.Session?.Players.Count == 5), All, 5));

            bots[1].Net.SendByte(Msg.Kick, bots[2].Net.MySlot);
            Until(() => false, All, 0.4);
            Check("Nur der Chef darf rauswerfen", bots[2].Net.State == GameClient.Mode.Online);
            bots[0].Net.SendByte(Msg.Kick, bots[2].Net.MySlot);
            Check("Rauswurf durch den Chef",
                Until(() => bots[2].Net.State == GameClient.Mode.Lost && bots[2].Net.LastReject == Reject.Kicked, All, 3));

            var alien = new GameClient(new PlayerProfile());
            alien.JoinCode("AAAAA");
            Check("Falscher Raumcode wird abgelehnt", alien.State == GameClient.Mode.Lost);
            alien.Dispose();
            bots.RemoveAt(2);

            var settings = bots[0].Net.Session.Settings;
            settings.Locked = true;
            bots[0].Net.SendSettings(settings);
            Until(() => bots[1].Net.Session.Settings.Locked, All, 2);
            var late = new GameClient(new PlayerProfile { Name = "Zu spät" });
            late.Join(new IPEndPoint(IPAddress.Loopback, server.Port), JoinMode.ByIndex, 0);
            Check("Abgeschlossener Raum lässt niemanden mehr rein", Until(() =>
            {
                late.Poll();
                return late.State == GameClient.Mode.Lost && late.LastReject == Reject.RoomLocked;
            }, All, 4));
            late.Dispose();

            bots[0].Net.SendSimple(Msg.Start);
            Check("Spiel läuft", Until(() => bots.All(b => b.Net.Session?.Phase == Phase.Playing), All, 40));
            Until(() => false, All, 2);

            // Verbindung hart kappen und mit demselben Token zurückkommen
            var lost = bots[3];
            int slot = lost.Net.MySlot;
            string name = lost.Net.Me.Name;
            lost.Net.Dispose();
            bots.RemoveAt(3);
            Check("Ausfall wird bemerkt", Until(() => bots[0].Net.Session.Get(slot)?.Online == false, All, 10));

            var back = new Robot(name, 999);
            back.Profile.Token = lost.Profile.Token;
            bots.Add(back);
            back.Net.Join(new IPEndPoint(IPAddress.Loopback, server.Port), JoinMode.ByIndex, 0);
            Check("Wiederverbinden auf denselben Platz",
                Until(() => back.Net.State == GameClient.Mode.Online && back.Net.MySlot == slot && back.Net.Game != null, All, 5));

            back.Net.Leave();
            Check("Freiwilliges Verlassen wird bemerkt", Until(() => bots[0].Net.Session.Get(slot)?.Online == false, All, 5));
            back.Net.Join(new IPEndPoint(IPAddress.Loopback, server.Port), JoinMode.ByIndex, 0);
            Check("Wer zurückkommt, sitzt wieder auf seinem Platz",
                Until(() => back.Net.State == GameClient.Mode.Online && back.Net.MySlot == slot && back.Net.Me?.Name == name, All, 5));

            Check("Runde endet mit Punkten", Until(() => bots[0].Net.Session.Phase >= Phase.Results, All, 120));
            Until(() => false, All, 0.5);
            var score = bots[1].Net.Session.Players.ToDictionary(p => p.Name, p => p.Score);
            uint key = bots[1].Net.Session.SessionKey;

            // Host geht: der nächste Spieler übernimmt
            var host = bots[0];
            bots.RemoveAt(0);
            host.Net.Leave();
            server.Stop(Reject.ServerClosing);
            host.Net.Dispose();
            Check("Host-Übernahme nach Verlassen",
                Until(() => bots.All(b => b.Net.State == GameClient.Mode.Online && b.Net.Session?.OnlineCount == bots.Count), All, 25));
            Check("Partie und Punkte sind erhalten",
                bots[0].Net.Session.SessionKey == key && bots[0].Net.Session.Players.All(p => score[p.Name] == p.Score));

            var newHost = bots.Find(b => b.Hosting != null);
            Check("Genau einer hostet", bots.Count(b => b.Hosting != null) == 1);
            Check("Spiel geht weiter", Until(() => bots.All(b => b.Net.Session?.Phase == Phase.Playing), All, 60));

            // Absturz des neuen Hosts mitten im Spiel
            bots.Remove(newHost);
            newHost.Hosting.Crash();
            newHost.Net.Dispose();
            Check("Übernahme nach Absturz des Hosts",
                Until(() => bots.All(b => b.Net.State == GameClient.Mode.Online && b.Net.Session?.OnlineCount == bots.Count), All, 40));
            Check("Punkte weiterhin erhalten", bots[0].Net.Session.Players.All(p => score[p.Name] == p.Score));

            foreach (var b in bots)
            {
                b.Net.Dispose();
                b.Hosting?.Stop(Reject.RoomClosed);
            }
            // Abstimmung mit Bots: Es zählt nur die Stimme des Menschen
            var small = new ServerHost(new ServerConfig { Settings = new RoomSettings { RoomName = "Bots", Bots = 6, VoteSeconds = 30 } });
            small.Start();
            var solo = new GameClient(new PlayerProfile { Name = "Solo" });
            solo.Join(new IPEndPoint(IPAddress.Loopback, small.Port), JoinMode.ByIndex, 0);
            Until(() => solo.Session?.Players.Count == 7, solo.Poll, 6);
            solo.SendSimple(Msg.Start);
            Until(() => solo.Session.Phase == Phase.Voting, solo.Poll, 5);
            Until(() => false, solo.Poll, 4);
            Check("Bots stimmen nicht ab", solo.Session.Phase == Phase.Voting && solo.Session.Votes.All(v => v < 0));
            int wish = solo.Session.VoteOptions[2];
            solo.SendByte(Msg.Vote, 2);
            Check("Nach der letzten menschlichen Stimme geht es sofort weiter",
                Until(() => solo.Session.Phase == Phase.Reveal, solo.Poll, 4) && solo.Session.GameId == wish);
            solo.Dispose();
            small.Stop(Reject.RoomClosed);

            // Dedicated Server mit mehreren Räumen
            var ded = new ServerHost(new ServerConfig { Dedicated = true, MaxRooms = 3, Name = "Testserver", Port = Proto.DefaultPort });
            Check("Dedicated Server startet", ded.Start());
            var a = new Robot("Anna", 1);
            var c = new Robot("Carl", 2);
            var d = new Robot("Dora", 3);
            void Three()
            {
                a.Tick();
                c.Tick();
                d.Tick();
            }

            a.Net.Join(new IPEndPoint(IPAddress.Loopback, ded.Port), JoinMode.Create, 0);
            Until(() => a.Net.Session != null, Three, 5);
            c.Net.Join(new IPEndPoint(IPAddress.Loopback, ded.Port), JoinMode.Create, 0);
            Until(() => c.Net.Session != null, Three, 5);
            Check("Zwei getrennte Räume",
                a.Net.Session.RoomCode != c.Net.Session.RoomCode && a.Net.IsLeader && c.Net.IsLeader && a.Net.Session.Dedicated);

            Check($"Beitritt in Raum 2 per Code {c.Net.Session.RoomCode}",
                d.Net.JoinCode(c.Net.Session.RoomCode) && Until(() => d.Net.Session?.HumanCount == 2, Three, 6));
            a.Net.Dispose();
            c.Net.Dispose();
            d.Net.Dispose();
            ded.Stop(Reject.RoomClosed);
            return ok;
        }

        /// <summary>Spielen nur noch Bots, darf vorgespult und übersprungen werden – geprüft in jedem Spiel, je vier gleichzeitig.</summary>
        public static bool OnlyBots(string only)
        {
            Console.WriteLine("-- Nur noch Bots im Spiel: vorspulen und überspringen");
            var games = MinigameRegistry.All.Where(g => only == null || g.Key == only).ToList();
            var lines = new string[games.Count];
            int next = -1;
            var threads = Enumerable.Range(0, Math.Min(4, games.Count))
                .Select(_ => new Thread(() =>
                {
                    int i;
                    while ((i = Interlocked.Increment(ref next)) < games.Count)
                    {
                        string bad;
                        try
                        {
                            bad = SkipBots(games[i], out string info);
                            lines[i] = $"{games[i].Name,-20} {bad ?? info}";
                        }
                        catch (Exception e)
                        {
                            bad = lines[i] = $"{games[i].Name}: {e}";
                        }
                        lines[i] = (bad == null ? "  ok   " : "  FEHL ") + lines[i];
                        Console.WriteLine(lines[i]);
                    }
                }))
                .ToList();
            threads.ForEach(t => t.Start());
            threads.ForEach(t => t.Join());
            bool ok = lines.All(l => l.StartsWith("  ok"));

            if (only == null)
            {
                string bad = RejoinAfterSkip();
                Console.WriteLine(bad == null
                    ? "  ok   Ausgeschieden, übersprungen, im nächsten Durchgang wieder dabei"
                    : "  FEHL Nächster Durchgang nach dem Überspringen: " + bad);
                ok &= bad == null;
            }
            return ok;
        }

        private static ServerHost BotRoom(MinigameInfo game, List<string> errors)
        {
            var host = new ServerHost(new ServerConfig
            {
                Settings = new RoomSettings { RoomName = game.Name, Bots = 7, Rounds = 2, GameMask = 1u << game.Id, VoteSeconds = 5 },
                Log = m =>
                {
                    if (m.Contains("FEHLER") || m.Contains("Ungültig"))
                        lock (errors) errors.Add(m);
                }
            });
            host.Start();
            return host;
        }

        /// <summary>Mensch startet die Partie und drückt sich bis zum LOS durch.</summary>
        private static bool StartGame(GameClient c, int port)
        {
            c.Join(new IPEndPoint(IPAddress.Loopback, port), JoinMode.ByIndex, 0);
            if (!Until(() => c.Session?.Players.Count == 8, c.Poll, 8)) return false;
            c.SendSimple(Msg.Start);
            if (!Until(() => c.Session.Phase == Phase.Voting, c.Poll, 8)) return false;
            c.SendByte(Msg.Vote, 0);
            if (!Until(() => c.Session.Phase == Phase.Rules, c.Poll, 20)) return false;
            c.SendBool(Msg.Ready, true);
            return Until(() => c.Session.Phase == Phase.Playing, c.Poll, 30);
        }

        /// <summary>Anteil der Bilder, in denen die Uhr des Clients stockt oder springt, statt gleichmäßig zu laufen.</summary>
        private static double Stutter(GameClient c, double seconds)
        {
            int bad = 0, n = 0;
            double last = c.ServerTick, at = c.Now;
            Until(() => c.Session.Phase != Phase.Playing, () =>
            {
                c.Poll();
                double now = c.Now, tick = c.ServerTick, want = (now - at) * Proto.TickRate * c.Session.Speed;
                if (Math.Abs(tick - last - want) > want * 0.6) bad++;
                n++;
                last = tick;
                at = now;
            }, seconds);
            return bad / (double)Math.Max(1, n);
        }

        private static string SkipBots(MinigameInfo game, out string info)
        {
            info = null;
            var errors = new List<string>();
            var host = BotRoom(game, errors);
            var anna = new GameClient(new PlayerProfile { Name = "Anna" });
            var ben = new GameClient(new PlayerProfile { Name = "Ben" });
            void Both()
            {
                anna.Poll();
                ben.Poll();
            }

            try
            {
                if (!StartGame(anna, host.Port)) return "Partie startet nicht";
                anna.SendByte(Msg.Speed, GameSpeed.Skip);
                Until(() => false, anna.Poll, 0.4);
                if (anna.Session.OnlyBots || anna.Session.Speed != GameSpeed.Normal || anna.Session.Phase != Phase.Playing)
                    return "Überspringen geht, obwohl noch ein Mensch spielt";
                double stutter = Stutter(anna, 1.5);
                if (stutter > 0.15) return $"Die Spieluhr des Clients stockt in {stutter * 100:0} % der Bilder";

                // Ben kommt als Zuschauer dazu, danach geht Anna: jetzt spielen nur noch Bots
                ben.Join(new IPEndPoint(IPAddress.Loopback, host.Port), JoinMode.ByIndex, 0);
                if (!Until(() => ben.Session != null && ben.Game != null, Both, 5)) return "Zuschauer kommt nicht rein";
                anna.Leave();
                if (!Until(() => ben.Session.OnlyBots, Both, 5))
                    return "Es wird nicht gemeldet, dass nur noch Bots spielen";

                ben.SendByte(Msg.Speed, GameSpeed.Fast);
                if (!Until(() => ben.Session.Speed == GameSpeed.Fast, ben.Poll, 2))
                    return "Vorspulen wird nicht angenommen";
                double from = ben.ServerTick, at = ben.Now;
                double fast = Stutter(ben, 2);
                if (fast > 0.15) return $"Beim Vorspulen stockt die Uhr in {fast * 100:0} % der Bilder";
                double rate = (ben.ServerTick - from) / (ben.Now - at) / Proto.TickRate;
                if (ben.Session.Phase == Phase.Playing && (rate < 3.6 || rate > 4.4))
                    return $"Vorspulen läuft mit {rate:0.00}-fachem Tempo";

                double skipAt = ben.Now;
                if (ben.Session.Phase == Phase.Playing) ben.SendByte(Msg.Speed, GameSpeed.Skip);
                if (!Until(() => ben.Session.Phase != Phase.Playing, ben.Poll, 20))
                    return "Überspringen kommt nicht zum Ende";
                double took = ben.Now - skipAt;
                float length = ben.Game.Time;
                if (ben.Session.Phase != Phase.Outro || ben.Session.Speed != GameSpeed.Normal || ben.Session.OnlyBots)
                    return $"Falscher Zustand nach dem Überspringen ({ben.Session.Phase}, Tempo {ben.Session.Speed})";
                if (!Until(() => ben.Session.Phase == Phase.Results, ben.Poll, 8)) return "Keine Ergebnisse";

                var rows = ben.Session.Results.Where(r => ben.Session.Get(r.Slot).Bot).ToList();
                if (rows.Count != 7 || rows.Any(r => r.Rank < 1 || r.Rank > 8 || r.Points < 1 || r.Detail.Length == 0))
                    return "Ergebnisse unvollständig";
                if (errors.Count > 0) return errors[0];
                info = $"Uhr {stutter * 100:0}/{fast * 100:0} % unruhig, Tempo {rate:0.0}×, bei {length,5:0.0} s Spielzeit fertig, Überspringen dauerte {took:0.00} s, 1.: {rows.OrderBy(r => r.Rank).First().Detail}";
                return null;
            }
            finally
            {
                anna.Dispose();
                ben.Dispose();
                host.Stop(Reject.RoomClosed);
            }
        }

        private static string RejoinAfterSkip()
        {
            var game = MinigameRegistry.All.First(g => g.Key == "kurvenkoller");
            var errors = new List<string>();
            var host = BotRoom(game, errors);
            var solo = new GameClient(new PlayerProfile { Name = "Solo" });
            try
            {
                // Ohne Eingabe fährt man geradeaus in die Wand
                if (!StartGame(solo, host.Port)) return "Partie startet nicht";
                if (!Until(() => solo.Session.OnlyBots, solo.Poll, 40)) return "Ausscheiden wird nicht erkannt";
                var g = (Kurvenkoller)solo.Game;
                int heat = g.Heat;
                solo.SendByte(Msg.Speed, GameSpeed.Skip);
                if (!Until(() => solo.Session.Speed == GameSpeed.Normal && !solo.Session.OnlyBots, solo.Poll, 10))
                    return "Überspringen endet nicht";
                if (solo.Session.Phase != Phase.Playing) return "Spiel ist schon vorbei";
                if (!ReferenceEquals(g, solo.Game) || g.Heat != heat + 1 || !g.Alive[solo.MySlot])
                    return $"Durchgang {g.Heat} statt {heat + 1}";
                Until(() => false, solo.Poll, 0.5);
                double from = solo.ServerTick, at = solo.Now;
                Until(() => false, solo.Poll, 1);
                double rate = (solo.ServerTick - from) / (solo.Now - at) / Proto.TickRate;
                if (rate < 0.9 || rate > 1.1) return $"danach läuft das Spiel mit {rate:0.00}-fachem Tempo";
                return errors.Count > 0 ? errors[0] : null;
            }
            finally
            {
                solo.Dispose();
                host.Stop(Reject.RoomClosed);
            }
        }
    }
}
