using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using LanParty.Core;
using LanParty.Net;

namespace LanParty.Tests
{
    /// <summary>WebSocket-Client für Tests; im Browser übernimmt das ein kleines JavaScript.</summary>
    internal sealed class SocketDialer : IDialer
    {
        private readonly ClientWebSocket _socket = new ClientWebSocket();
        private readonly ConcurrentQueue<byte[]> _in = new ConcurrentQueue<byte[]>();
        private readonly BlockingCollection<byte[]> _out = new BlockingCollection<byte[]>();
        private volatile bool _open, _closed;

        public SocketDialer(Uri uri) => Task.Run(() => Run(uri));

        public bool Open => _open && !_closed;
        public bool Closed => _closed && _in.IsEmpty;
        public string Problem { get; private set; } = "";
        public void Poll() { }
        public bool TryReceive(out byte[] message) => _in.TryDequeue(out message);

        public void Send(byte[] data, int length, bool reliable)
        {
            if (!_out.IsAddingCompleted) _out.Add(data.AsSpan(0, length).ToArray());
        }

        public void Close() => _out.CompleteAdding();

        private async Task Run(Uri uri)
        {
            try
            {
                await _socket.ConnectAsync(uri, CancellationToken.None);
                _open = true;
                var send = Task.Run(async () =>
                {
                    foreach (var m in _out.GetConsumingEnumerable())
                        await _socket.SendAsync(m, WebSocketMessageType.Binary, true, CancellationToken.None);
                    await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                });
                var buffer = new byte[Proto.MaxPlayers * 8192];
                int at = 0;
                while (true)
                {
                    var r = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer, at, buffer.Length - at), CancellationToken.None);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    at += r.Count;
                    if (!r.EndOfMessage) continue;
                    _in.Enqueue(buffer.AsSpan(0, at).ToArray());
                    at = 0;
                }
            }
            catch (Exception e)
            {
                Problem = e.Message;
            }
            _closed = true;
        }
    }

    internal static class LinkTests
    {
        /// <summary>UDP, direkter Draht und der Datenstrom von Unity Relay gemeinsam in einem Raum.</summary>
        public static bool Mixed()
        {
            bool ok = true;
            void Check(string what, bool good)
            {
                Console.WriteLine((good ? "  ok   " : "  FEHL ") + what);
                ok &= good;
            }

            Check("Datenstrom setzt Nachrichten jeder Länge wieder zusammen", Stream());
            string code = RoomCode.FromRelay("6789BC");
            Check("Online-Code wird erkannt", RoomCode.TryRelay(code.ToLowerInvariant(), out string relay) && relay == "6789BC");
            Check("LAN-Code gilt nicht als Online-Code",
                !RoomCode.TryRelay(RoomCode.Encode(0xC0A80114, Proto.DefaultPort, 0), out _)
                    && !RoomCode.TryRelay(RoomCode.Encode(0xAC100114, Proto.DefaultPort, 0), out _));

            var bots = Enumerable.Range(0, 6).Select(i => new Robot("Mix" + i, 500 + i)).ToList();
            var errors = new List<string>();
            var server = new ServerHost(new ServerConfig
            {
                OwnerHash = Room.HashToken(bots[0].Profile.Token),
                Settings = new RoomSettings { Rounds = 2, VoteSeconds = 5 },
                Log = m =>
                {
                    if (m.Contains("FEHLER") || m.Contains("Ungültig"))
                        lock (errors) errors.Add(m);
                }
            });
            server.Start();
            server.OnlineCode = code;
            void All()
            {
                foreach (var b in bots) b.Tick();
            }

            bots[0].Net.Join(new IPEndPoint(IPAddress.Loopback, server.Port), JoinMode.ByIndex, 0);
            NetTests.Until(() => bots[0].Net.Session != null, All, 5);
            bots[1].Net.Join(new IPEndPoint(IPAddress.Loopback, server.Port), JoinMode.ByIndex, 0);
            var pipes = new List<PipeDialer>();
            for (int i = 2; i < 4; i++) bots[i].Net.Join(() => new LocalLink(server.Links), JoinMode.Any, 0, "");
            for (int i = 4; i < 6; i++)
                bots[i].Net.Join(() =>
                {
                    var p = new PipeDialer(server.Links);
                    pipes.Add(p);
                    return p;
                }, JoinMode.Any, 0, "");
            Check("Alle drei Wege führen in denselben Raum", NetTests.Until(() => bots.All(b => b.Net.Session?.Players.Count == 6), All, 8));
            Check("Der Online-Code steht im Raum", bots.All(b => b.Net.Session.OnlineCode == code));

            bots[0].Net.SendSimple(Msg.Start);
            Check("Spiel läuft bei allen", NetTests.Until(() => bots.All(b => b.Net.Session.Phase == Phase.Playing && b.Net.Game != null), All, 60));
            NetTests.Until(() => false, All, 3);
            int behind = bots.Max(b => (int)Math.Abs(b.Net.ServerTick - bots[0].Net.ServerTick));
            Check($"Uhren laufen gleich (Abstand {behind} Takte)", behind <= 6);

            int slot = bots[4].Net.MySlot;
            pipes[0].Cut();
            Check("Abriss wird bemerkt", NetTests.Until(() => bots[4].Net.State == GameClient.Mode.Recovering, All, 4));
            Check("… und die Verbindung kommt auf denselben Platz zurück",
                NetTests.Until(() => bots[4].Net.State == GameClient.Mode.Online, All, 10) && bots[4].Net.MySlot == slot);

            bots[3].Net.Leave();
            Check("Verlassen kommt an", NetTests.Until(() => bots[0].Net.Session.Players.Count(p => p.Online) == 5, All, 4));
            Check("Runde endet", NetTests.Until(() => bots[0].Net.Session.Phase >= Phase.Results, All, 200));

            // Host geht: Wer im LAN ist, macht weiter, die anderen erfahren es sofort
            server.Stop(Reject.ServerClosing);
            Check("Host weg: Online-Spieler bekommen Bescheid",
                NetTests.Until(() => bots[2].Net.State == GameClient.Mode.Lost && bots[5].Net.State == GameClient.Mode.Lost, All, 4));
            Check("Keine Fehler auf dem Server", errors.Count == 0);
            foreach (var e in errors.Take(4)) Console.WriteLine("      " + e);
            foreach (var b in bots)
            {
                b.Net.Dispose();
                b.Hosting?.Stop(Reject.RoomClosed);
            }
            return ok;
        }

        private static bool Stream()
        {
            var r = new Random(5);
            var a = new StreamOut();
            var b = new StreamIn();
            var want = new List<byte[]>();
            var got = new List<byte[]>();
            var buffer = new byte[1200];
            for (int i = 0; i < 400; i++)
            {
                var m = new byte[1 + r.Next(i % 9 == 0 ? 9000 : 60)];
                r.NextBytes(m);
                want.Add(m);
                a.Add(m);
                for (int k = 0; k < 2 && !a.Empty; k++)
                {
                    int n = a.Peek(buffer, 1 + r.Next(1200));
                    if (r.Next(3) == 0) continue;    // Versand abgelehnt: dasselbe Stück kommt noch einmal
                    b.Feed(buffer, n, got.Add);
                    a.Advance(n);
                }
            }
            while (!a.Empty)
            {
                int n = a.Peek(buffer, 700);
                b.Feed(buffer, n, got.Add);
                a.Advance(n);
            }
            return got.Count == want.Count && got.Zip(want, (x, y) => x.AsSpan().SequenceEqual(y)).All(x => x);
        }

        /// <summary>Wie Unity Relay: zuverlässige Nachrichten als zerstückelter Strom, unzuverlässige einzeln und manchmal gar nicht.</summary>
        private sealed class PipeDialer : IDialer
        {
            private sealed class Far : ILink
            {
                public PipeDialer Near;

                public void Send(byte[] d, int n, bool reliable) => Near.Carry(d, n, reliable, Near._toClient, Near._clientIn, Near._inbox.Enqueue);
                public void Close() => Near._closed = true;
            }

            private readonly LinkHub _hub;
            private readonly Far _far;
            private readonly StreamOut _toClient = new StreamOut(), _toServer = new StreamOut();
            private readonly StreamIn _clientIn = new StreamIn(), _serverIn = new StreamIn();
            private readonly ConcurrentQueue<byte[]> _inbox = new ConcurrentQueue<byte[]>();
            private readonly Random _r = new Random(9);
            private volatile bool _closed, _cut;

            public PipeDialer(LinkHub hub)
            {
                _hub = hub;
                _far = new Far { Near = this };
                hub.Opened(_far);
            }

            public void Cut() => _cut = true;

            private void Carry(byte[] d, int n, bool reliable, StreamOut stream, StreamIn target, Action<byte[]> arrive)
            {
                if (_cut || _closed) return;
                var copy = d.AsSpan(0, n).ToArray();
                if (!reliable)
                {
                    lock (_r)
                        if (_r.Next(20) == 0) return;
                    arrive(copy);
                    return;
                }
                var part = new byte[1000];
                stream.Add(copy);
                while (!stream.Empty)
                {
                    int k = stream.Peek(part, part.Length);
                    target.Feed(part, k, arrive);
                    stream.Advance(k);
                }
            }

            public bool Open => !_closed && !_cut;
            public bool Closed => (_closed || _cut) && _inbox.IsEmpty;
            public string Problem => "";
            public void Poll() { }
            public bool TryReceive(out byte[] message) => _inbox.TryDequeue(out message);
            public void Send(byte[] d, int n, bool reliable) => Carry(d, n, reliable, _toServer, _serverIn, m => _hub.Received(_far, m));

            public void Close()
            {
                _closed = true;
                _hub.Closed(_far);
            }
        }

        /// <summary>Spielt über WebSockets gegen einen laufenden Server mit Webseite, z. B. den Docker-Container.</summary>
        public static bool Web(string address, int players)
        {
            bool ok = true;
            void Check(string what, bool good)
            {
                Console.WriteLine((good ? "  ok   " : "  FEHL ") + what);
                ok &= good;
            }

            var site = new Uri(address);
            var ws = new UriBuilder(site) { Scheme = site.Scheme == "https" ? "wss" : "ws", Path = "/ws" }.Uri;
            using (var http = new HttpClient())
            {
                var rooms = FoundRoom.ReadAll(new NetReader(http.GetByteArrayAsync(new Uri(site, "/rooms")).Result), out _);
                Check("Server gibt Auskunft über seine Räume", rooms.Any(r => r.Dedicated && r.Compatible));
                Check("Startseite wird ausgeliefert", http.GetAsync(site).Result.IsSuccessStatusCode);
            }
            var bots = Enumerable.Range(0, players).Select(i => new Robot("Web" + i, 700 + i)).ToList();
            void All()
            {
                foreach (var b in bots) b.Tick();
            }

            bots[0].Net.Join(() => new SocketDialer(ws), JoinMode.Create, 0, "");
            Check("Browserspieler eröffnet einen Raum", NetTests.Until(() => bots[0].Net.Session != null, All, 8));
            int index = -1;
            using (var http = new HttpClient())
                NetTests.Until(() =>
                {
                    var hit = FoundRoom.ReadAll(new NetReader(http.GetByteArrayAsync(new Uri(site, "/rooms")).Result), out _).Find(r => r.Leader
                        == bots[0].Net.Me?.Name);
                    index = hit?.Index ?? -1;
                    return index >= 0;
                }, All, 5);
            Check("Der Raum steht in der Liste", index >= 0);
            foreach (var b in bots.Skip(1)) b.Net.Join(() => new SocketDialer(ws), JoinMode.ByIndex, index, "");
            Check($"{players} Browserspieler im Raum", NetTests.Until(() => bots.All(b => b.Net.Session?.HumanCount == players), All, 10));
            bots[0].Net.SendSettings(new RoomSettings { RoomName = "Webtest", Rounds = 1, Bots = 4, VoteSeconds = 5 });
            NetTests.Until(() => bots[0].Net.Session.Players.Count == players + 4, All, 5);
            bots[0].Net.SendSimple(Msg.Start);
            Check("Spiel läuft", NetTests.Until(() => bots.All(b => b.Net.Session.Phase == Phase.Playing && b.Net.Game != null), All, 60));
            Check("Runde endet mit Ergebnis", NetTests.Until(() => bots.All(b => b.Net.Session.Phase >= Phase.Results), All, 200));
            foreach (var b in bots)
            {
                b.Net.Leave();
                b.Net.Dispose();
            }
            return ok;
        }
    }
}
