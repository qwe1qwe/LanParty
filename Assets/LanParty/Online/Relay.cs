using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LanParty.Core;
using LanParty.Net;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace LanParty.Online
{
    /// <summary>
    /// Unity Relay: Host und Mitspieler verbinden sich beide nach außen mit einem Vermittler von Unity. Es braucht weder eine
    /// Portfreigabe noch einen eigenen Server, nur den Code. PCs sprechen dabei DTLS, Browser WebSockets; beide passen zusammen.
    /// Alles hier läuft im Hauptthread, nur Send und Close dürfen aus dem Serverthread kommen.
    /// </summary>
    internal static class Relay
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        private static readonly bool Sockets = true;
#else
        private static readonly bool Sockets = false;
#endif
        public static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// <summary>Im Browser lässt sich die Laufzeit zu den Rechenzentren nicht messen, dort entscheidet die Zeitzone.</summary>
        public static async Task<string> Region()
        {
            if (!Sockets) return null;    // auf dem PC sucht das SDK selbst die schnellste aus
            double hours = DateTimeOffset.Now.Offset.TotalHours;
            string near = hours <= -3 ? "us" : hours <= 4 ? "europe" : "asia";
            foreach (var r in await RelayService.Instance.ListRegionsAsync())
                if (r.Id.StartsWith(near, StringComparison.OrdinalIgnoreCase)) return r.Id;
            return null;
        }

        public static RelayServerData Data(List<RelayServerEndpoint> endpoints, byte[] id, byte[] mine, byte[] host, byte[] key)
        {
            string kind = Sockets ? "wss" : "dtls";
            var ep = endpoints.Find(e => e.ConnectionType == kind) ?? throw new InvalidOperationException("Relay bietet kein " + kind + " an");
            return new RelayServerData(ep.Host, (ushort)ep.Port, id, mine, host, key, ep.Secure, Sockets);
        }

        public static NetworkDriver Driver(RelayServerData data, out NetworkPipeline sure, out NetworkPipeline fast)
        {
            var settings = new NetworkSettings();
            settings.WithNetworkConfigParameters(connectTimeoutMS: 1000, maxConnectAttempts: 12, disconnectTimeoutMS: 9000, heartbeatTimeoutMS: 500,
                sendQueueCapacity: 1024, receiveQueueCapacity: 1024);
            settings.WithReliableStageParameters(windowSize: 64);
            settings.WithRelayParameters(ref data);
            // Kein „Sockets ? … : …": Im Browser fehlt UDPNetworkInterface im Paket ganz, der Code ließe sich nicht übersetzen
#if UNITY_WEBGL && !UNITY_EDITOR
            var driver = NetworkDriver.Create(new WebSocketNetworkInterface(), settings);
#else
            var driver = NetworkDriver.Create(new UDPNetworkInterface(), settings);
#endif
            settings.Dispose();
            sure = driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
            fast = driver.CreatePipeline(typeof(UnreliableSequencedPipelineStage));
            if (driver.Bind(NetworkEndpoint.AnyIpv4) == 0) return driver;
            driver.Dispose();
            throw new InvalidOperationException("Kein Netzwerkzugang");
        }

        /// <summary>Aus einer Ausnahme der Unity-Dienste einen Satz machen, mit dem man etwas anfangen kann.</summary>
        public static string Explain(Exception e)
        {
            Debug.LogWarning("[Relay] " + e);
            if (e is RelayServiceException r)
                switch (r.Reason)
                {
                    case RelayExceptionReason.JoinCodeNotFound:
                    case RelayExceptionReason.AllocationNotFound:
                    case RelayExceptionReason.EntityNotFound:
                    case RelayExceptionReason.InvalidRequest:
                        return "Diesen Online-Raum gibt es nicht (mehr). Bitte den Code prüfen.";
                    case RelayExceptionReason.RateLimited: return "Zu viele Versuche. Bitte kurz warten.";
                    case RelayExceptionReason.NetworkError: return "Keine Verbindung zum Internet.";
                }
            if (e is RequestFailedException q && q.ErrorCode == CommonErrorCodes.TransportError)
                return "Keine Verbindung zum Internet.";
            return "Unity Relay ist gerade nicht erreichbar.";
        }
    }

    /// <summary>
    /// Eine Verbindung über den Vermittler. Zuverlässiges läuft als Datenstrom in Stücken, weil eine Übertragung nur etwa ein Kilobyte
    /// fasst; Momentaufnahmen gehen einzeln und dürfen verloren gehen.
    /// </summary>
    internal sealed class Wire
    {
        public NetworkConnection Connection;
        private readonly StreamOut _out = new StreamOut();
        private readonly StreamIn _in = new StreamIn();
        private readonly Queue<byte[]> _loose = new Queue<byte[]>();
        private readonly byte[] _buffer = new byte[2048];

        public bool Empty
        {
            get
            {
                lock (_out) return _out.Empty && _loose.Count == 0;
            }
        }

        public void Queue(byte[] data, int length, bool reliable)
        {
            var copy = new byte[length];
            Buffer.BlockCopy(data, 0, copy, 0, length);
            lock (_out)
            {
                if (reliable) _out.Add(copy);
                else
                {
                    if (_loose.Count > 8) _loose.Dequeue();    // veraltete Momentaufnahmen braucht niemand
                    _loose.Enqueue(copy);
                }
            }
        }

        public void Flush(NetworkDriver driver, NetworkPipeline sure, NetworkPipeline fast)
        {
            lock (_out)
            {
                while (!_out.Empty)
                {
                    if (driver.BeginSend(sure, Connection, out var w) != 0) break;
                    int n = _out.Peek(_buffer, Math.Min(_buffer.Length, w.Capacity));
                    w.WriteBytes(new Span<byte>(_buffer, 0, n));
                    if (driver.EndSend(w) < 0) break;    // Fenster voll: dasselbe Stück beim nächsten Mal
                    _out.Advance(n);
                }
                while (_loose.Count > 0)
                {
                    if (driver.BeginSend(fast, Connection, out var w) != 0) break;
                    var m = _loose.Dequeue();
                    if (m.Length > w.Capacity)
                    {
                        driver.AbortSend(w);
                        _out.Add(m);    // passt in kein Paket, dann eben zuverlässig
                        continue;
                    }
                    w.WriteBytes(new Span<byte>(m));
                    driver.EndSend(w);
                }
            }
        }

        public void Receive(ref DataStreamReader r, bool stream, Action<byte[]> message)
        {
            var data = new byte[r.Length];
            r.ReadBytes(new Span<byte>(data));
            if (stream) _in.Feed(data, data.Length, message);
            else message(data);
        }
    }

    /// <summary>Macht den eigenen Server übers Internet erreichbar. Er läuft weiter auf diesem Rechner, auch das LAN bleibt offen.</summary>
    public sealed class RelayHost : IDisposable
    {
        private sealed class Guest : ILink
        {
            public readonly Wire Wire = new Wire();
            public volatile bool Closing;
            public float CloseAt = -1;

            public void Send(byte[] data, int length, bool reliable) => Wire.Queue(data, length, reliable);
            public void Close() => Closing = true;
        }

        public enum Mode { Opening, Ready, Failed }

        public Mode State { get; private set; } = Mode.Opening;
        public string Problem { get; private set; } = "";

        private readonly ServerHost _server;
        private readonly List<Guest> _guests = new List<Guest>();
        private NetworkDriver _driver;
        private NetworkPipeline _sure, _fast;
        private bool _disposed;

        public RelayHost(ServerHost server)
        {
            _server = server;
            Open();
        }

        private async void Open()
        {
            try
            {
                await Relay.SignIn();
                var a = await RelayService.Instance.CreateAllocationAsync(Proto.MaxPlayers - 1, await Relay.Region());
                if (_disposed) return;
                // Zuerst anmelden, dann erst den Code verteilen: Ohne Host verfällt die Zuteilung nach wenigen Sekunden.
                _driver = Relay.Driver(Relay.Data(a.ServerEndpoints, a.AllocationIdBytes, a.ConnectionData, a.ConnectionData, a.Key), out _sure,
                    out _fast);
                if (_driver.Listen() != 0) throw new InvalidOperationException("Relay nimmt keine Verbindungen an");
                string code = await RelayService.Instance.GetJoinCodeAsync(a.AllocationId);
                if (_disposed) return;
                _server.OnlineCode = RoomCode.FromRelay(code);
                State = Mode.Ready;
            }
            catch (Exception e)
            {
                if (!_disposed) Fail(Relay.Explain(e));
            }
        }

        private void Fail(string why)
        {
            _server.OnlineCode = "";
            Problem = why;
            State = Mode.Failed;
            Drop();
        }

        private void Drop()
        {
            foreach (var g in _guests) _server.Links.Closed(g);
            _guests.Clear();
            if (_driver.IsCreated) _driver.Dispose();
        }

        /// <summary>Einmal je Bild.</summary>
        public void Poll()
        {
            if (!_driver.IsCreated) return;
            _driver.ScheduleUpdate().Complete();
            if (_driver.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid)
            {
                Fail("Die Online-Verbindung ist abgerissen.");
                return;
            }

            NetworkConnection c;
            while ((c = _driver.Accept()) != default)
            {
                var g = new Guest();
                g.Wire.Connection = c;
                _guests.Add(g);
                _server.Links.Opened(g);
            }
            for (int i = _guests.Count - 1; i >= 0; i--)
                if (!Serve(_guests[i])) _guests.RemoveAt(i);
            Flush();
        }

        private bool Serve(Guest g)
        {
            NetworkEvent.Type e;
            while ((e = _driver.PopEventForConnection(g.Wire.Connection, out var r, out var pipe)) != NetworkEvent.Type.Empty)
            {
                if (e == NetworkEvent.Type.Disconnect)
                {
                    _server.Links.Closed(g);
                    return false;
                }
                if (e != NetworkEvent.Type.Data) continue;
                try
                {
                    g.Wire.Receive(ref r, pipe == _sure, m => _server.Links.Received(g, m));
                }
                catch (ProtocolException)
                {
                    _driver.Disconnect(g.Wire.Connection);
                    _server.Links.Closed(g);
                    return false;
                }
            }
            if (!g.Closing || !g.Wire.Empty) return true;
            // Der Abschied soll noch ankommen, bevor die Leitung gekappt wird.
            if (g.CloseAt < 0) g.CloseAt = Time.realtimeSinceStartup + .3f;
            if (Time.realtimeSinceStartup < g.CloseAt) return true;
            _driver.Disconnect(g.Wire.Connection);
            return false;
        }

        /// <summary>Am Ende des Bildes noch einmal, damit nichts bis zum nächsten warten muss.</summary>
        public void Flush()
        {
            if (!_driver.IsCreated) return;
            foreach (var g in _guests) g.Wire.Flush(_driver, _sure, _fast);
            _driver.ScheduleFlushSend().Complete();
        }

        public bool Idle => _guests.Count == 0;

        public void Dispose()
        {
            _disposed = true;
            Drop();
        }
    }

    /// <summary>Clientseite: mit einem Code dem Raum eines anderen beitreten.</summary>
    public sealed class RelayDialer : IDialer
    {
        private readonly Wire _wire = new Wire();
        private readonly Queue<byte[]> _inbox = new Queue<byte[]>();
        private NetworkDriver _driver;
        private NetworkPipeline _sure, _fast;
        private bool _connected, _closed;

        public RelayDialer(string relayCode) => Dial(relayCode);

        public bool Open => _connected && !_closed;
        public bool Closed => _closed && _inbox.Count == 0;
        public string Problem { get; private set; } = "";

        private async void Dial(string code)
        {
            try
            {
                await Relay.SignIn();
                var a = await RelayService.Instance.JoinAllocationAsync(code);
                if (_closed) return;
                _driver = Relay.Driver(Relay.Data(a.ServerEndpoints, a.AllocationIdBytes, a.ConnectionData, a.HostConnectionData, a.Key), out _sure,
                    out _fast);
                _wire.Connection = _driver.Connect();
            }
            catch (Exception e)
            {
                if (!_closed) Problem = Relay.Explain(e);
                End();
            }
        }

        public void Poll()
        {
            if (!_driver.IsCreated) return;
            _driver.ScheduleUpdate().Complete();
            NetworkEvent.Type e;
            while ((e = _driver.PopEventForConnection(_wire.Connection, out var r, out var pipe)) != NetworkEvent.Type.Empty)
                switch (e)
                {
                    case NetworkEvent.Type.Connect: _connected = true; break;
                    case NetworkEvent.Type.Data:
                        try
                        {
                            _wire.Receive(ref r, pipe == _sure, _inbox.Enqueue);
                        }
                        catch (ProtocolException)
                        {
                            End();
                            return;
                        }
                        break;
                    case NetworkEvent.Type.Disconnect:
                        if (!_connected) Problem = "Der Host antwortet nicht. Ist der Raum noch offen?";
                        End();
                        return;
                }
            if (_connected) Flush();
        }

        private void Flush()
        {
            _wire.Flush(_driver, _sure, _fast);
            _driver.ScheduleFlushSend().Complete();
        }

        public bool TryReceive(out byte[] message)
        {
            message = _inbox.Count > 0 ? _inbox.Dequeue() : null;
            return message != null;
        }

        public void Send(byte[] data, int length, bool reliable)
        {
            if (!Open) return;
            _wire.Queue(data, length, reliable);
            Flush();
        }

        public void Close()
        {
            if (_driver.IsCreated && _connected)
            {
                _driver.Disconnect(_wire.Connection);
                _driver.ScheduleFlushSend().Complete();
            }
            End();
        }

        private void End()
        {
            _closed = true;
            if (_driver.IsCreated) _driver.Dispose();
        }
    }
}
