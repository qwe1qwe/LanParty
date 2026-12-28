#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using LanParty.Core;
using LiteNetLib;

namespace LanParty.Net
{
    // UDP: Beitritt im LAN per Adresse oder Raumcode, Wiederverbinden und Host-Übernahme.
    public sealed partial class GameClient
    {
        partial void StartLan() => _lan = new LanSide(this);

        public void Join(IPEndPoint ep, JoinMode mode, int index)
        {
            Begin();
            StatusText = $"Verbinde mit {ep} …";
            ((LanSide)_lan).Connect(ep, mode, index);
        }

        /// <summary>Beitritt per LAN-Raumcode: Rundruf und gezielte Anfrage laufen parallel, die erste Antwort gewinnt.</summary>
        public bool JoinCode(string code)
        {
            Begin();
            code = RoomCode.Normalize(code);
            if (RoomCode.TryDecode(code, out uint ip, out int port, out int room))
            {
                StatusText = $"Suche Raum {code} …";
                _lastIndex = room;
                ((LanSide)_lan).Find(LanInfo.ToAddress(ip), port, code);
                return true;
            }
            Fail("Diesen Raumcode gibt es nicht – bitte prüfen.");
            return false;
        }

        /// <summary>Beitritt per IP-Adresse, optional mit Port ("192.168.1.20" oder "192.168.1.20:27750").</summary>
        public bool JoinAddress(string text)
        {
            Begin();
            text = (text ?? "").Trim();
            int port = 0;
            int c = text.LastIndexOf(':');
            if (c > 0)
            {
                int.TryParse(text.Substring(c + 1), out port);
                text = text.Substring(0, c);
            }

            if (!IPAddress.TryParse(text, out var ip))
            {
                try
                {
                    foreach (var a in Dns.GetHostAddresses(text))
                        if (a.AddressFamily == AddressFamily.InterNetwork)
                        {
                            ip = a;
                            break;
                        }
                }
                catch (Exception)
                { }
            }
            if (ip == null)
            {
                Fail("Diese Adresse kenne ich nicht.");
                return false;
            }
            if (port > 0)
            {
                ((LanSide)_lan).Connect(new IPEndPoint(ip, port), JoinMode.Any, 0);
                StatusText = $"Verbinde mit {ip}:{port} …";
                return true;
            }
            ((LanSide)_lan).Find(ip, Proto.DefaultPort, null);
            StatusText = $"Suche Server auf {ip} …";
            return true;
        }

        private sealed class LanSide : ILanSide, INetEventListener
        {
            private readonly GameClient _c;
            private readonly NetManager _net;
            private NetPeer _peer;
            private LanSearch _search;
            private string _wantCode;
            private IPAddress _wantIp;
            private int _wantPort;
            private bool _pendingDirect;
            private IPEndPoint _lastServer;
            private bool _closing;
            private int _rank;

            public LanSide(GameClient client)
            {
                _c = client;
                _net = new NetManager(this)
                {
                    AutoRecycle = true, IPv6Enabled = false, UpdateTime = 5, DisconnectTimeout = 6000, PingInterval = 700,
                    MaxConnectAttempts = 8,
                    ReconnectDelay = 400, MtuDiscovery = false, MtuOverride = 1400
                };
                _net.Start();
            }

            public int? Ping => _peer?.Ping;
            public bool Ready => _peer != null && _peer.ConnectionState == ConnectionState.Connected;

            public void Dispose()
            {
                StopSearch();
                _net.Stop();
            }

            public void Find(IPAddress ip, int port, string code)
            {
                _wantCode = code;
                _wantIp = ip;
                _wantPort = port;
                _pendingDirect = true;
                _search = new LanSearch();
                _search.Probe(ip);
            }

            public void Connect(IPEndPoint ep, JoinMode mode, int index)
            {
                Drop();
                _lastServer = ep;
                _c._lastIndex = index;
                var w = _c.Hello(mode, index);
                _peer = _net.Connect(ep, new ReadOnlySpan<byte>(w.Data, 0, w.Length)) as NetPeer;
                _c._connectStarted = _c.Now;
            }

            public void Drop()
            {
                if (_peer == null) return;
                var p = _peer;
                _peer = null;
                _net.DisconnectPeer(p);
            }

            public void StopSearch()
            {
                _search?.Dispose();
                _search = null;
                _wantCode = null;
                _pendingDirect = false;
            }

            public void Poll()
            {
                _net.PollEvents();
                _search?.Poll();
            }

            public void Send(NetWriter w, bool reliable) =>
                _peer.Send(w.Data, 0, w.Length, 0, reliable ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable);

            public void Flush(bool wait)
            {
                _net.TriggerUpdate();
                if (wait) System.Threading.Thread.Sleep(30);    // die Abmeldung soll vor dem Trennen raus
            }

            public void PollConnecting(double t)
            {
                if (_search != null && _peer == null)
                {
                    var hit = _wantCode != null ? _search.Rooms.Find(r => !r.CanCreate && r.Code == _wantCode) : _search.At(_wantIp);
                    if (hit != null)
                    {
                        StopSearch();
                        if (!hit.Compatible)
                        {
                            _c.Fail(RejectText.Of(Reject.WrongVersion));
                            return;
                        }
                        Connect(hit.EndPoint, hit.CanCreate ? JoinMode.Create : JoinMode.ByIndex, hit.Index);
                        return;
                    }
                    if (_pendingDirect && t > 2.5)
                    {
                        _pendingDirect = false;
                        Connect(new IPEndPoint(_wantIp, _wantPort), _wantCode != null ? JoinMode.ByIndex : JoinMode.Any, _c._lastIndex);
                        return;
                    }
                }
                if (t > 9)
                    _c.Fail(_wantCode != null
                        ? $"Raum {_wantCode} antwortet nicht. Läuft der Host noch, und lässt seine Firewall das Spiel zu?"
                        : "Keine Antwort. Läuft der Host noch, und lässt seine Firewall das Spiel zu?");
            }

            public bool StartRecovery(bool closing)
            {
                _closing = closing;
                var s = _c.Session;
                // Wer über das Internet dabei ist, hat keine LAN-Adresse und kann nicht übernehmen.
                var heirs = new List<PlayerInfo>();
                foreach (var p in s.Players)
                    if (!p.Bot && (p.Online || p.Slot == _c.MySlot) && p.Slot != s.HostSlot && p.Address != 0)
                        heirs.Add(p);

                heirs.Sort((a, b) => a.Id.CompareTo(b.Id));
                _rank = heirs.FindIndex(p => p.Slot == _c.MySlot);
                if (closing && heirs.Count < 2) return false;

                _peer = null;
                StopSearch();
                _search = new LanSearch();
                _search.Probe(_lastServer.Address);
                foreach (var p in heirs) _search.Probe(LanInfo.ToAddress(p.Address));
                return true;
            }

            public void PollRecovery(double t)
            {
                if (_peer != null)
                {
                    if (_c.Now - _c._connectStarted > 5) Drop();
                    return;
                }
                var hit = _search?.Rooms.Find(r => !r.CanCreate && r.SessionKey == _c.Session.SessionKey);
                if (hit != null && _c.Now > _c._nextTry)
                {
                    _c._nextTry = _c.Now + 1.5;
                    Connect(hit.EndPoint, JoinMode.ByIndex, hit.Index);
                    return;
                }
                double myTurn = (_closing ? 0.6 : 7.0) + Math.Max(0, _rank) * 4.0;
                if (_c._tookOver || _rank < 0 || t <= myTurn || _c.TakeOver == null) return;
                _c._tookOver = true;
                int port = _c.TakeOver(_c.Session);
                if (port <= 0) return;
                _c.StatusText = "Du bist jetzt der Host!";
                _c._recoverStart = _c.Now;
                Connect(new IPEndPoint(IPAddress.Loopback, port), JoinMode.ByIndex, 0);
            }

            public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod)
            {
                if (peer == _peer) _c.OnMessage(reader.RawData, reader.Position, reader.AvailableBytes);
            }

            public void OnPeerDisconnected(NetPeer peer, DisconnectInfo info)
            {
                if (peer != _peer) return;
                _peer = null;
                var why = info.AdditionalData != null && info.AdditionalData.AvailableBytes > 0 ? (Reject)info.AdditionalData.GetByte() : Reject.None;
                if (_c.State == Mode.Connecting && _search != null && _wantCode != null && why == Reject.None) return;    // Suche läuft noch
                _c.OnGone(why, "");
            }

            public void OnPeerConnected(NetPeer peer) { }
            public void OnConnectionRequest(ConnectionRequest request) => request.RejectForce();
            public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) { }
            public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) { }
            public void OnNetworkLatencyUpdate(NetPeer peer, int latency) { }
        }
    }
}
#endif
