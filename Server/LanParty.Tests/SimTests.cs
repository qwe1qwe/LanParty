using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LanParty.Core;

namespace LanParty.Tests
{
    /// <summary>Lässt Minispiele ohne Netzwerk und so schnell wie möglich mit Bots laufen – inklusive eines mitlesenden Clients.</summary>
    internal sealed class SimRun : IGameHost
    {
        public Minigame Server, Client;
        public int Skill = 1;
        public int MaxSnapshot, MaxEvent, Events;
        public long EventBytes;
        public double Millis;

        /// <summary>In diesem Zeitraum bekommt der Client nichts mit – wie beim Überspringen oder nach einem Verbindungsabriss.</summary>
        public float GapFrom = float.MaxValue, GapTo = float.MaxValue;
        private readonly NetWriter _snap = new NetWriter(2048);

        public bool IsOnline(int slot) => true;
        public bool IsBot(int slot) => true;
        public int BotSkill => Skill;

        private readonly List<byte[]> _queue = new List<byte[]>();
        private bool _muted;

        public void SendEvent(int slot, NetWriter w)
        {
            if (_muted) return;
            Events++;
            EventBytes += w.Length;
            MaxEvent = Math.Max(MaxEvent, w.Length);
            if (slot < 0 || slot == Client.LocalSlot) _queue.Add(w.ToArray());
        }

        public ResultSheet Run(byte game, int players, int seed, Action<SimRun> each = null)
        {
            uint mask = players >= 32 ? 0xFFFFFFFF : (1u << players) - 1;
            _muted = true;
            Server = MinigameRegistry.Create(game);
            Client = MinigameRegistry.Create(game);
            Client.LocalSlot = 0;

            Server.Init(GameSetup.Make(game, 1, seed, mask), this);
            Client.Init(GameSetup.Make(game, 1, seed, mask), null);
            _muted = false;

            var full = new NetWriter(4096);
            Server.WriteFull(full, 0);
            Client.ReadFull(new NetReader(full.Data, 0, full.Length));
            var inputs = new InputFrame[32];
            var sw = Stopwatch.StartNew();
            double serverTime = 0;

            Server.Tick = -30;
            while (!Server.Finished && Server.Time < Server.HardLimit)
            {
                double t0 = sw.Elapsed.TotalMilliseconds;
                Server.Tick++;
                if (Server.Tick >= 0)
                {
                    foreach (int s in Server.Setup.Slots)
                    {
                        Server.BotThink(s, ref inputs[s]);
                        Server.OnInput(s, inputs[s]);
                        inputs[s].Seq++;
                    }
                    Server.ServerTick();
                }
                serverTime += sw.Elapsed.TotalMilliseconds - t0;
                if (Server.Time >= GapFrom)
                {
                    _queue.Clear();
                    if (Server.Time < GapTo && !Server.Finished) continue;
                    GapFrom = float.MaxValue;
                    CatchUp();
                }
                Client.Tick = Server.Tick;
                foreach (var e in _queue)
                {
                    var r = new NetReader(e);
                    int type = r.Byte();
                    Client.OnEvent(type, r);
                    if (r.Left != 0)
                        throw new Exception($"Ereignis {type} nicht vollständig gelesen ({r.Left} Bytes übrig)");
                }
                _queue.Clear();
                if (Server.Tick % Server.SnapshotEvery == 0)
                {
                    _snap.Reset();
                    Server.WriteOwn(_snap, 0);
                    Server.WriteSnapshot(_snap);
                    MaxSnapshot = Math.Max(MaxSnapshot, _snap.Length);

                    var r = new NetReader(_snap.Data, 0, _snap.Length);
                    Client.ReadOwn(r, Server.Tick, inputs[0].Seq);
                    Client.ReadSnapshot(r, Server.Tick);
                    if (r.Left != 0) throw new Exception($"Snapshot nicht vollständig gelesen ({r.Left} Bytes übrig)");
                }
                if (Client.Cues.Count > 0) Client.Cues.Clear();
                each?.Invoke(this);
            }
            Millis = serverTime;
            var sheet = new ResultSheet();
            Server.CollectResults(sheet);
            return sheet;
        }

        /// <summary>Der volle Zustand muss genügen, um einen Client mit alten Daten wieder auf den Stand des Servers zu bringen.</summary>
        private void CatchUp()
        {
            var server = new NetWriter(4096);
            var client = new NetWriter(4096);
            Server.WriteFull(server, 0);
            Client.Tick = Server.Tick;
            var r = new NetReader(server.Data, 0, server.Length);
            Client.ReadFull(r);
            if (r.Left != 0) throw new Exception($"Voller Zustand nicht vollständig gelesen ({r.Left} Bytes übrig)");
            Client.WriteFull(client, 0);
            if (!server.ToArray().SequenceEqual(client.ToArray()))
                throw new Exception("Client ist nach einer Lücke nicht auf dem Stand des Servers");
        }
    }

    internal static class SimTests
    {
        public static bool Games(string only)
        {
            bool ok = true;
            Console.WriteLine("Spiel              Spieler  Dauer    ms/Takt  Snapshot  Ereignisse      Ergebnis");
            foreach (var info in MinigameRegistry.All)
            {
                if (only != null && info.Key != only) continue;
                foreach (int n in new[] { 2, 3, 8, 16, 32 })
                    for (int seed = 1; seed <= 2; seed++)
                    {
                        var run = new SimRun { Skill = seed % 3, GapFrom = 6 + 5 * seed, GapTo = 14 + 8 * seed };
                        try
                        {
                            var sheet = run.Run(info.Id, n, 1000 * n + seed);
                            var rows = sheet.BySlot.Where(e => e != null).OrderByDescending(e => e.Key).ToList();
                            if (rows.Count != n) throw new Exception("Ergebnis unvollständig");

                            int places = rows.Select(r => r.Key).Distinct().Count();
                            string bonus = string.Join("; ", rows.Where(r => r.Bonus > 0).Select(r => "+" + r.Bonus + " " + r.BonusText).Take(2));
                            if (seed == 1 || only != null)
                                Console.WriteLine($"{info.Name,-20} {n,3}   {run.Server.Time,6:0.0}s  {run.Millis / Math.Max(1, run.Server.Tick),7:0.000}  {run.MaxSnapshot,6} B  {run.Events,5} / {run.EventBytes / 1024.0 / Math.Max(1, run.Server.Time),5:0.0} kB/s  {places,2} Plätze | 1.: {rows[0].Detail} | letzter: {rows[^1].Detail} | {bonus}");
                            if (run.MaxSnapshot > 1100)
                            {
                                Console.WriteLine("  !! Snapshot zu groß");
                                ok = false;
                            }
                            if (run.Server.Time < 15)
                            {
                                Console.WriteLine("  !! sehr kurz");
                            }
                        }
                        catch (Exception e)
                        {
                            ok = false;
                            Console.WriteLine($"{info.Name} mit {n} Spielern: FEHLER {e}");
                        }
                    }
            }
            return ok;
        }

        public static bool Basics()
        {
            bool ok = true;
            void Check(string what, bool good)
            {
                Console.WriteLine((good ? "  ok   " : "  FEHL ") + what);
                ok &= good;
            }

            var rng = new Rng(7);
            bool all = true;
            var seen = new HashSet<string>();
            int typos = 0, caught = 0;

            for (int i = 0; i < 200000; i++)
            {
                uint ip = (i % 4) switch
                {
                    0 => 0xC0A80000 | (rng.NextUInt() & 0xFFFF),
                    1 => 0xAC100000 | (rng.NextUInt() & 0xFFFFF),
                    2 => 0x0A000000 | (rng.NextUInt() & 0xFFFFFF),
                    _ => rng.NextUInt()
                };
                int port = Proto.DefaultPort + rng.Range(0, 8), room = rng.Range(0, 8);
                string c = RoomCode.Encode(ip, port, room);
                if (!RoomCode.TryDecode(c, out uint ip2, out int p2, out int r2) || ip2 != ip || p2 != port || r2 != room)
                {
                    all = false;
                    Console.WriteLine($"{RoomCode.IpText(ip)}:{port}/{room} -> {c}");
                    break;
                }
                if (i < 40000)
                {
                    var arr = c.ToCharArray();
                    int k = rng.Range(0, arr.Length);
                    char was = arr[k];
                    arr[k] = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"[rng.Range(0, 32)];
                    if (arr[k] != was)
                    {
                        typos++;
                        if (!RoomCode.TryDecode(new string(arr), out _, out _, out _)) caught++;
                    }
                }
            }
            Check("Raumcodes: 200.000 Adressen hin und zurück", all);
            Check($"Raumcodes: {caught * 100 / typos} % der Tippfehler erkannt", caught * 100 / typos > 80);
            Console.WriteLine("       Beispiele: "
                + string.Join(", ",
                    new[] { "192.168.1.20", "192.168.1.21", "10.0.0.5", "172.16.4.2", "87.12.4.9" }.Select(a => a + " = "
                        + RoomCode.Encode(RoomCode.ParseIp(a), Proto.DefaultPort, 0))));
            Check("Punkteverteilung", Enumerable.Range(1, 12).Select(Room.PointsFor).SequenceEqual(new[] { 10, 7, 5, 4, 3, 2, 2, 2, 2, 2, 1, 1 }));
            var a1 = new Rng(5);
            var a2 = new Rng(5);
            Check("Zufall ist reproduzierbar", Enumerable.Range(0, 1000).All(_ => a1.NextUInt() == a2.NextUInt()));

            bool threw = false;
            try
            {
                new NetReader(new byte[] { 1, 2 }).Int();
            }
            catch (ProtocolException)
            {
                threw = true;
            }
            Check("Zu kurze Pakete werden erkannt", threw);

            Check("Jedes Spiel hält die Uhr der Clients in Gang",
                MinigameRegistry.All.All(g => g.Create().SnapshotEvery is >= 1 and <= Proto.MaxSnapshotGap));

            Check("Pixelbild ist sich selbst 100 % ähnlich",
                Enumerable.Range(0, PixelMotive.All.Length).All(i => PixelPicasso.Compare(PixelMotive.Cells(i), PixelMotive.Cells(i)) == 100));
            Check("Leere Leinwand zählt 0 %", PixelPicasso.Compare(PixelMotive.Cells(0), new byte[144]) == 0);
            return ok;
        }
    }
}
