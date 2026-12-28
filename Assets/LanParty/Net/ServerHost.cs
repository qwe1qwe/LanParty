using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using LanParty.Core;
using LiteNetLib;

namespace LanParty.Net
{
    public sealed class ServerConfig
    {
        public int Port = Proto.DefaultPort;

        /// <summary>true: genau dieser Port oder Fehler; false: bei Belegung die nächsten Ports probieren.</summary>
        public bool ExactPort;
        public string Name = "LAN-Party";
        public bool Dedicated;
        public int MaxRooms = 1;

        /// <summary>Host im Spiel: dieser Spieler ist Chef des ersten Raums.</summary>
        public ulong OwnerHash;
        public RoomSettings Settings;

        /// <summary>Gesetzt bei einer Host-Übernahme.</summary>
        public SessionState Restore;

        /// <summary>Adresse, die in Raumcodes steht (0 = automatisch).</summary>
        public uint PublicIp;
        public Action<string> Log = _ => { };
    }

    /// <summary>
    /// Netzwerkserver mit einem oder mehreren Räumen. Läuft in einem eigenen Thread – im Spiel des Hosts genauso wie im
    /// Dedicated Server. Auch der Host selbst verbindet sich ganz normal per UDP, es gibt also keinen Sonderweg.
    /// </summary>
    public sealed class ServerHost : INetEventListener, IDisposable
    {
        private sealed class Hosted : IRoomLink
        {
            public int Index;
            public Room Room;
            public readonly NetPeer[] Peers = new NetPeer[Proto.MaxPlayers];
            public ServerHost Owner;

            public void Send(int slot, NetWriter w, bool reliable)
            {
                var p = Peers[slot];
                if (p == null || p.ConnectionState != ConnectionState.Connected) return;
                // Passt ein Zustand einmal nicht in ein Paket, geht er zuverlässig (dann darf er zerteilt werden).
                var m = reliable || w.Length > p.GetMaxSinglePacketSize(DeliveryMethod.Sequenced)
                    ? DeliveryMethod.ReliableOrdered
                    : DeliveryMethod.Sequenced;
                p.Send(w.Data, 0, w.Length, 0, m);
                Owner.BytesOut += w.Length;
            }

            public void Disconnect(int slot, Reject why)
            {
                var p = Peers[slot];
                if (p == null) return;
                Peers[slot] = null;
                p.Tag = null;
                Owner._net.DisconnectPeer(p, new[] { (byte)why });
            }

            public int PingOf(int slot) => Peers[slot]?.Ping ?? 0;
        }

        private sealed class Tag
        {
            public Hosted Room;
            public int Slot;
        }

        public readonly ServerConfig Config;

        public int Port { get; private set; }
        public string Error { get; private set; }

        public long BytesOut;

        public float LoadPercent { get; private set; }

        private readonly NetManager _net;
        private readonly List<Hosted> _rooms = new List<Hosted>();
        private Thread _thread;
        private volatile bool _stop;
        private volatile Reject _closeReason = Reject.ServerClosing;
        private readonly Random _seed = new Random();
        private readonly NetWriter _info = new NetWriter(512);

        public ServerHost(ServerConfig c)
        {
            Config = c;
            _net = new NetManager(this)
            {
                AutoRecycle = true, UnconnectedMessagesEnabled = true, BroadcastReceiveEnabled = true, IPv6Enabled = false,
                UpdateTime = 5,
                DisconnectTimeout = 6000, PingInterval = 700, MtuDiscovery = false, MtuOverride = 1400
            };
        }

        /// <summary>Belegte Ports gehören beim Durchprobieren dazu und sollen nicht als Ausnahme im Protokoll stehen.</summary>
        private sealed class Quiet : INetLogger
        {
            public void WriteNet(NetLogLevel level, string str, params object[] args) { }

            public static readonly Quiet Instance = new Quiet();
        }

        public bool Start()
        {
            lock (Quiet.Instance)
            {
                var log = NetDebug.Logger;
                NetDebug.Logger = Quiet.Instance;
                for (int i = 0; i < (Config.ExactPort ? 1 : Proto.PortRange) && Port == 0; i++)
                    if (_net.Start(Config.Port + i)) Port = Config.Port + i;
                NetDebug.Logger = log;
            }
            if (Port == 0)
            {
                Error = $"UDP-Port {Config.Port} ist belegt.";
                return false;
            }
            if (!Config.Dedicated || Config.Restore != null)
                OpenRoom(Config.OwnerHash, Config.Settings, Config.Restore);
            Config.Log($"Server läuft auf UDP-Port {Port} ({(Config.Dedicated ? "Dedicated, bis zu " + Config.MaxRooms + " Räume" : "Host im Spiel")})");
            _thread = new Thread(Run) { IsBackground = true, Name = "LanParty-Server", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
            return true;
        }

        public string FirstRoomCode
        {
            get
            {
                lock (_rooms) return _rooms.Count > 0 ? _rooms[0].Room.S.RoomCode : "";
            }
        }

        private Hosted OpenRoom(ulong owner, RoomSettings settings, SessionState restore)
        {
            int idx = 0;
            while (_rooms.Exists(r => r.Index == idx)) idx++;
            if (idx >= Math.Min(8, Math.Max(1, Config.MaxRooms))) return null;

            var h = new Hosted { Index = idx, Owner = this };
            uint ip = Config.PublicIp != 0 ? Config.PublicIp : LanInfo.BestAddress();
            string code = RoomCode.Encode(ip, Port, idx);
            int seed = _seed.Next();

            h.Room = restore != null ? new Room(h, code, restore, owner, seed) : new Room(h, code, Config.Dedicated, settings, owner, seed);
            if (Config.Dedicated) h.Room.S.Dedicated = true;
            h.Room.Log = m => Config.Log($"[{(code.Length > 0 ? code : "Raum " + idx)}] {m}");
            lock (_rooms) _rooms.Add(h);
            Config.Log($"Raum {code} geöffnet");
            return h;
        }

        private void Run()
        {
            FineTimer.Enter();
            var sw = Stopwatch.StartNew();
            double next = 0;
            double busy = 0, mark = 0;
            const double step = 1.0 / Proto.TickRate;

            while (!_stop)
            {
                double now = sw.Elapsed.TotalSeconds;
                if (now < next)
                {
                    double wait = next - now;
                    if (wait > 0.002) Thread.Sleep(1);
                    else Thread.Yield();
                    continue;
                }
                if (now - next > 0.25) next = now;    // nach einem Hänger nicht alles nachholen
                next += step;
                Step();
                busy += sw.Elapsed.TotalSeconds - now;

                if (now - mark > 1)
                {
                    LoadPercent = (float)(busy / (now - mark) * 100);
                    busy = 0;
                    mark = now;
                }
            }
            foreach (var r in _rooms) r.Room.Close(_closeReason);
            _net.PollEvents();
            Thread.Sleep(60);
            _net.Stop();
            FineTimer.Leave();
        }

        /// <summary>Ein Servertakt. Fehler eines Raums reißen die anderen nicht mit.</summary>
        public void Step()
        {
            try
            {
                _net.PollEvents();
            }
            catch (Exception e)
            {
                Config.Log("FEHLER: " + e);
            }
            for (int i = _rooms.Count - 1; i >= 0; i--)
            {
                var r = _rooms[i];
                try
                {
                    r.Room.Tick();
                }
                catch (Exception e)
                {
                    Config.Log("FEHLER: " + e);
                }
                // Dedicated: verwaiste Räume nach 90 s schließen
                if (Config.Dedicated && r.Room.Clock - r.Room.EmptySince > 90 * Proto.TickRate)
                {
                    r.Room.Close(Reject.RoomClosed);
                    lock (_rooms) _rooms.RemoveAt(i);
                    Config.Log($"Raum {r.Room.S.RoomCode} geschlossen (leer)");
                }
            }
            _net.TriggerUpdate();
        }

        /// <summary>Kurzer Zustandsbericht für die Konsole des Dedicated Servers.</summary>
        public string Status()
        {
            var sb = new StringBuilder();
            lock (_rooms)
            {
                int humans = 0;
                foreach (var h in _rooms) humans += h.Room.S.HumanCount;
                sb.Append($"{humans} Spieler, {_rooms.Count} von {Config.MaxRooms} Räumen offen, Auslastung {LoadPercent:0.0} %");
                foreach (var h in _rooms)
                {
                    var s = h.Room.S;
                    sb.Append($"\n  {s.RoomCode}  \"{s.Settings.RoomName}\"  {s.HumanCount} Spieler, {s.OnlineCount - s.HumanCount} Bots, Phase {s.Phase}, Runde {s.Round}/{s.Settings.Rounds}");
                }
            }
            return sb.ToString();
        }

        /// <summary>Server beenden. Mit ServerClosing dürfen die Clients die Partie weiterführen, mit RoomClosed ist Schluss.</summary>
        public void Stop(Reject reason)
        {
            _closeReason = reason;
            _stop = true;
            if (_thread != null && _thread != Thread.CurrentThread) _thread.Join(1500);
            _thread = null;
        }

        public void Dispose()
        {
            if (_thread != null) Stop(Reject.ServerClosing);
        }

        /// <summary>Nur für Tests: Absturz ohne Abschied.</summary>
        public void Crash()
        {
            _stop = true;
            _rooms.Clear();
            _net.Stop(false);
            _thread?.Join(500);
            _thread = null;
        }

        public IEnumerable<Room> RoomsForTest
        {
            get
            {
                foreach (var r in _rooms) yield return r.Room;
            }
        }

        // ---- LiteNetLib ----
        public void OnConnectionRequest(ConnectionRequest request)
        {
            Reject why = Reject.BadData;
            try
            {
                var r = new NetReader(request.Data.GetRemainingBytes());
                if (r.Str(16) != Proto.AppId)
                {
                    Deny(request, Reject.BadData);
                    return;
                }
                if (r.Int() != Proto.Version)
                {
                    Deny(request, Reject.WrongVersion);
                    return;
                }
                var mode = (JoinMode)r.Byte();
                int index = r.Byte();
                string name = r.Str(64);
                var avatar = Avatar.Read(r);
                ulong token = Room.HashToken(r.Str(64));
                Hosted room = null;

                if (mode == JoinMode.Create)
                {
                    room = OpenRoom(token, null, null);
                    if (room == null)
                    {
                        Deny(request, Reject.NoFreeRoom);
                        return;
                    }
                }
                else
                    room = _rooms.Find(x => x.Index == index) ?? (mode == JoinMode.Any && _rooms.Count > 0 ? _rooms[0] : null);
                if (room == null && mode == JoinMode.Any && Config.Dedicated) room = OpenRoom(token, null, null);
                if (room == null)
                {
                    Deny(request, Reject.RoomNotFound);
                    return;
                }
                uint ip = LanInfo.ToUInt(request.RemoteEndPoint.Address);
                why = room.Room.TryJoin(name, avatar, token, ip, out int slot);
                if (why != Reject.None)
                {
                    Deny(request, why);
                    return;
                }
                var peer = request.Accept();
                if (peer == null)
                {
                    room.Room.OnDisconnected(slot);
                    return;
                }
                peer.Tag = new Tag { Room = room, Slot = slot };
                room.Peers[slot] = peer;
            }
            catch (Exception e)
            {
                if (!(e is ProtocolException)) Config.Log("FEHLER beim Beitritt: " + e);
                Deny(request, Reject.BadData);
            }
        }

        private static void Deny(ConnectionRequest q, Reject why) => q.Reject(new[] { (byte)why });

        public void OnPeerConnected(NetPeer peer)
        {
            if (peer.Tag is Tag t && t.Room.Peers[t.Slot] == peer) t.Room.Room.Welcome(t.Slot);
        }

        public void OnPeerDisconnected(NetPeer peer, DisconnectInfo info)
        {
            if (peer.Tag is Tag t && t.Room.Peers[t.Slot] == peer)
            {
                t.Room.Peers[t.Slot] = null;
                t.Room.Room.OnDisconnected(t.Slot);
            }
        }

        public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod method)
        {
            if (!(peer.Tag is Tag t) || t.Room.Peers[t.Slot] != peer) return;
            try
            {
                t.Room.Room.OnMessage(t.Slot, reader.RawData, reader.Position, reader.AvailableBytes);
            }
            catch (Exception e)
            {
                // Was auch immer ein Client schickt: Es darf höchstens ihn selbst die Verbindung kosten.
                Config.Log($"Ungültige Daten von Platz {t.Slot}: {(e is ProtocolException ? e.Message : e.ToString())}");
                t.Room.Disconnect(t.Slot, Reject.BadData);
                t.Room.Room.OnDisconnected(t.Slot);
            }
        }

        public void OnNetworkReceiveUnconnected(IPEndPoint from, NetPacketReader reader, UnconnectedMessageType type)
        {
            try
            {
                var r = new NetReader(reader.RawData, reader.Position, reader.AvailableBytes);
                if (r.Str(16) != Proto.AppId || r.Byte() != LanSearch.Query) return;
                uint nonce = r.UInt();

                _info.Reset();
                _info.Str(Proto.AppId);
                _info.Byte(LanSearch.Answer);
                _info.UInt(nonce);
                _info.Int(Proto.Version);
                _info.Str(Config.Name, 48);
                _info.Bool(Config.Dedicated);
                _info.Byte(Config.Dedicated ? Math.Max(0, Math.Min(8, Config.MaxRooms) - _rooms.Count) : 0);
                _info.Byte(_rooms.Count);

                foreach (var h in _rooms)
                {
                    var s = h.Room.S;
                    _info.Byte(h.Index);
                    _info.Str(s.RoomCode, 16);
                    _info.Str(s.Settings.RoomName, 48);
                    _info.Byte(s.HumanCount);
                    _info.Byte(s.OnlineCount - s.HumanCount);
                    _info.Byte((byte)s.Phase);
                    _info.Byte(s.Round);
                    _info.Byte(s.Settings.Rounds);
                    _info.Bool(s.Settings.Locked);
                    _info.UInt(s.SessionKey);
                    _info.Str(s.Leader?.Name ?? "", 64);
                }
                _net.SendUnconnectedMessage(_info.Data, 0, _info.Length, from);
            }
            catch (ProtocolException)
            { }
        }

        public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) { }
        public void OnNetworkLatencyUpdate(NetPeer peer, int latency) { }
    }

    public enum JoinMode : byte { Any, ByIndex, Create }
}
