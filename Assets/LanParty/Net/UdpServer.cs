#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using LanParty.Core;
using LiteNetLib;

namespace LanParty.Net
{
    /// <summary>UDP-Zugang des Servers: LAN, Direktverbindung und die Antworten auf die LAN-Suche.</summary>
    internal sealed class UdpServer : IServerTransport, ICrashable, INetEventListener
    {
        private sealed class UdpPeer : Peer
        {
            public NetPeer Net;
            public NetManager Owner;

            public override int Ping => Net?.Ping ?? 0;

            public override void Send(byte[] data, int length, bool reliable)
            {
                if (Net == null || Net.ConnectionState != ConnectionState.Connected) return;
                // Passt ein Zustand einmal nicht in ein Paket, geht er zuverlässig (dann darf er zerteilt werden).
                var m = reliable || length > Net.GetMaxSinglePacketSize(DeliveryMethod.Sequenced)
                    ? DeliveryMethod.ReliableOrdered
                    : DeliveryMethod.Sequenced;
                Net.Send(data, 0, length, 0, m);
            }

            public override void Close(Reject why)
            {
                if (Net == null) return;
                Net.Tag = null;
                Owner.DisconnectPeer(Net, new[] { (byte)why });
            }
        }

        /// <summary>Belegte Ports gehören beim Durchprobieren dazu und sollen nicht als Ausnahme im Protokoll stehen.</summary>
        private sealed class Quiet : INetLogger
        {
            public void WriteNet(NetLogLevel level, string str, params object[] args) { }

            public static readonly Quiet Instance = new Quiet();
        }

        private readonly ServerHost _host;
        private readonly NetManager _net;

        public UdpServer(ServerHost host)
        {
            _host = host;
            _net = new NetManager(this)
            {
                AutoRecycle = true, UnconnectedMessagesEnabled = true, BroadcastReceiveEnabled = true, IPv6Enabled = false,
                UpdateTime = 5,
                DisconnectTimeout = 6000, PingInterval = 700, MtuDiscovery = false, MtuOverride = 1400
            };
        }

        /// <summary>Öffnet den ersten freien Port. Rückgabe 0: alle belegt.</summary>
        public int Start(int port, int tries)
        {
            lock (Quiet.Instance)
            {
                var log = NetDebug.Logger;
                NetDebug.Logger = Quiet.Instance;
                int found = 0;
                for (int i = 0; i < tries && found == 0; i++)
                    if (_net.Start(port + i)) found = port + i;
                NetDebug.Logger = log;
                return found;
            }
        }

        public void Poll() => _net.PollEvents();
        public void Flush() => _net.TriggerUpdate();

        public void Stop()
        {
            _net.PollEvents();
            Thread.Sleep(60);    // die Abschiedspakete sollen noch raus
            _net.Stop();
        }

        public void Crash() => _net.Stop(false);

        public void OnConnectionRequest(ConnectionRequest request)
        {
            var peer = new UdpPeer { Owner = _net };
            var why = _host.Admit(request.Data.GetRemainingBytes(), LanInfo.ToUInt(request.RemoteEndPoint.Address), peer);
            if (why != Reject.None)
            {
                request.Reject(new[] { (byte)why });
                return;
            }
            peer.Net = request.Accept();
            if (peer.Net == null) _host.Lost(peer);
            else peer.Net.Tag = peer;
        }

        public void OnPeerConnected(NetPeer peer)
        {
            if (peer.Tag is Peer p) _host.Connected(p);
        }

        public void OnPeerDisconnected(NetPeer peer, DisconnectInfo info)
        {
            if (peer.Tag is Peer p) _host.Lost(p);
        }

        public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod method)
        {
            if (peer.Tag is Peer p) _host.Received(p, reader.RawData, reader.Position, reader.AvailableBytes);
        }

        public void OnNetworkReceiveUnconnected(IPEndPoint from, NetPacketReader reader, UnconnectedMessageType type)
        {
            try
            {
                var r = new NetReader(reader.RawData, reader.Position, reader.AvailableBytes);
                if (r.Str(16) != Proto.AppId || r.Byte() != LanSearch.Query) return;
                var w = _host.WriteInfo(r.UInt());
                _net.SendUnconnectedMessage(w.Data, 0, w.Length, from);
            }
            catch (ProtocolException)
            { }
        }

        public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) { }
        public void OnNetworkLatencyUpdate(NetPeer peer, int latency) { }
    }
}
#endif
