using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using LanParty.Core;
using LiteNetLib;

namespace LanParty.Net
{
    /// <summary>Ein im LAN gefundener Raum (oder ein leerer Dedicated Server mit freiem Platz).</summary>
    public sealed class FoundRoom
    {
        public IPEndPoint EndPoint;
        public string Server = "", Code = "", Name = "", Leader = "";
        public bool Dedicated, Locked, CanCreate;
        public int Index, Humans, Bots, Round, Rounds, Version;
        public Phase Phase;
        public uint SessionKey;
        public int Ping;
        public double Seen;

        public bool Compatible => Version == Proto.Version;
        public FoundRoom Copy() => (FoundRoom)MemberwiseClone();
    }

    /// <summary>Sucht Server per Rundruf auf allen Netzwerkkarten und allen Spielports. Eigener Socket, unabhängig von einer Verbindung.</summary>
    public sealed class LanSearch : INetEventListener, IDisposable
    {
        public const byte Query = 1, Answer = 2;
        public readonly List<FoundRoom> Rooms = new List<FoundRoom>();
        private readonly NetManager _net;
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private double _nextQuery;
        private uint _nonce = 1;
        private readonly Dictionary<uint, double> _sent = new Dictionary<uint, double>();
        private readonly List<IPAddress> _extra = new List<IPAddress>();
        private readonly List<FoundRoom> _direct = new List<FoundRoom>();    // Antworten der gezielt abgefragten Adressen
        private readonly NetWriter _w = new NetWriter(64);

        public bool Running => _net.IsRunning;

        public LanSearch()
        {
            _net = new NetManager(this) { AutoRecycle = true, UnconnectedMessagesEnabled = true, IPv6Enabled = false };
            _net.Start();
        }

        public void Dispose()
        {
            _net.Stop();
        }

        /// <summary>Zusätzliche Adresse gezielt abfragen (Direktverbindung, anderes Subnetz).</summary>
        public void Probe(IPAddress a)
        {
            if (a != null && !_extra.Contains(a))
            {
                _extra.Add(a);
                _nextQuery = 0;
            }
        }

        /// <summary>
        /// Was genau unter dieser Adresse antwortet: ein laufender Raum, sonst ein leerer Dedicated Server. In <see cref="Rooms"/>
        /// steht ein Server mit mehreren Netzwerkkarten nur einmal und womöglich unter einer anderen Adresse.
        /// </summary>
        public FoundRoom At(IPAddress a) =>
            _direct.Find(r => !r.CanCreate && r.EndPoint.Address.Equals(a)) ?? _direct.Find(r => r.EndPoint.Address.Equals(a));

        public void Poll()
        {
            _net.PollEvents();
            double now = _clock.Elapsed.TotalSeconds;
            Rooms.RemoveAll(r => now - r.Seen > 5);

            if (now < _nextQuery) return;
            _nextQuery = now + 1.0;
            _nonce++;
            _sent[_nonce] = now;
            if (_sent.Count > 30) _sent.Clear();

            _w.Reset();
            _w.Str(Proto.AppId);
            _w.Byte(Query);
            _w.UInt(_nonce);

            foreach (var t in LanInfo.SearchTargets()) Ask(t);
            foreach (var t in _extra) Ask(t);
        }

        private void Ask(IPAddress t)
        {
            for (int i = 0; i < Proto.PortRange; i++)
                try
                {
                    _net.SendUnconnectedMessage(_w.Data, 0, _w.Length, new IPEndPoint(t, Proto.DefaultPort + i));
                }
                catch (Exception)
                { }
        }

        public void OnNetworkReceiveUnconnected(IPEndPoint from, NetPacketReader reader, UnconnectedMessageType type)
        {
            try
            {
                var r = new NetReader(reader.RawData, reader.Position, reader.AvailableBytes);
                if (r.Str(16) != Proto.AppId || r.Byte() != Answer) return;
                uint nonce = r.UInt();
                double now = _clock.Elapsed.TotalSeconds;
                int ping = _sent.TryGetValue(nonce, out double t) ? (int)((now - t) * 1000) : 0;

                int version = r.Int();
                string server = r.Str(48);
                bool ded = r.Bool();
                int free = r.Byte();
                int n = r.Byte();
                if (n > 8) return;

                for (int i = 0; i < n; i++)
                {
                    var f = new FoundRoom
                    {
                        EndPoint = from, Server = server, Dedicated = ded, Version = version, Index = r.Byte(), Code = r.Str(16),
                        Name = r.Str(48),
                        Humans = r.Byte(), Bots = r.Byte(), Phase = (Phase)r.Byte(), Round = r.Byte(), Rounds = r.Byte(),
                        Locked = r.Bool(),
                        SessionKey = r.UInt(), Leader = r.Str(64), Ping = ping, Seen = now
                    };
                    Merge(f);
                }
                if (ded && free > 0)
                    Merge(new FoundRoom
                    {
                        EndPoint = from, Server = server, Dedicated = true, CanCreate = true, Version = version, Index = 255,
                        Name = server,
                        Ping = ping, Seen = now
                    });
            }
            catch (ProtocolException)
            { }
        }

        private void Merge(FoundRoom f)
        {
            if (_extra.Contains(f.EndPoint.Address))
            {
                _direct.RemoveAll(o => o.EndPoint.Equals(f.EndPoint) && o.Index == f.Index);
                _direct.Add(f.Copy());
            }
            // Derselbe Server antwortet evtl. über mehrere Netzwerkkarten – über den Sitzungsschlüssel zusammenfassen.
            int i = Rooms.FindIndex(o => o.CanCreate == f.CanCreate
                && (f.CanCreate
                    ? o.EndPoint.Equals(f.EndPoint) || o.Server == f.Server && o.EndPoint.Port == f.EndPoint.Port
                    : o.SessionKey == f.SessionKey));
            if (i < 0)
            {
                Rooms.Add(f);
                return;
            }
            if (IPAddress.IsLoopback(f.EndPoint.Address) && !IPAddress.IsLoopback(Rooms[i].EndPoint.Address))
                f.EndPoint = Rooms[i].EndPoint;
            Rooms[i] = f;
        }

        public void OnConnectionRequest(ConnectionRequest request) => request.RejectForce();
        public void OnPeerConnected(NetPeer peer) { }
        public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo) { }
        public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) { }
        public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod) { }
        public void OnNetworkLatencyUpdate(NetPeer peer, int latency) { }
    }
}
