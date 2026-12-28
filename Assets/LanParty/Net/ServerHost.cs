using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using LanParty.Core;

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

        /// <summary>UDP für LAN und Direktverbindung. Im Browser gibt es das nicht.</summary>
        public bool Udp = true;

        /// <summary>false: kein eigener Thread, der Aufrufer ruft <see cref="ServerHost.Pump"/> in jedem Bild auf (Browser).</summary>
        public bool Threaded = true;
        public Action<string> Log = _ => { };
    }

    /// <summary>
    /// Netzwerkserver mit einem oder mehreren Räumen. Läuft in einem eigenen Thread – im Spiel des Hosts genauso wie im
    /// Dedicated Server. Spieler kommen über UDP (LAN) oder über <see cref="Links"/> (Unity Relay, WebSocket); im Raum macht das
    /// keinen Unterschied.
    /// </summary>
    public sealed class ServerHost : IDisposable
    {
        private sealed class Hosted : IRoomLink
        {
            public int Index;
            public Room Room;
            public readonly Peer[] Peers = new Peer[Proto.MaxPlayers];
            public ServerHost Owner;

            public void Send(int slot, NetWriter w, bool reliable)
            {
                var p = Peers[slot];
                if (p == null) return;
                p.Send(w.Data, w.Length, reliable);
                Owner.BytesOut += w.Length;
            }

            public void Disconnect(int slot, Reject why)
            {
                var p = Peers[slot];
                if (p == null) return;
                Peers[slot] = null;
                p.Room = null;
                p.Close(why);
            }

            public int PingOf(int slot) => Peers[slot]?.Ping ?? 0;
        }

        public readonly ServerConfig Config;

        public int Port { get; private set; }
        public string Error { get; private set; }

        public long BytesOut;

        public float LoadPercent { get; private set; }

        /// <summary>Hier melden sich alle Verbindungen an, die nicht über UDP kommen.</summary>
        public readonly LinkHub Links = new LinkHub();

        private readonly List<IServerTransport> _transports = new List<IServerTransport>();
        private readonly List<Hosted> _rooms = new List<Hosted>();
        private Thread _thread;
        private volatile bool _stop;
        private volatile Reject _closeReason = Reject.ServerClosing;
        private readonly Random _seed = new Random();
        private readonly NetWriter _info = new NetWriter(512);
        private readonly Stopwatch _sw = Stopwatch.StartNew();
        private double _next, _infoAt;
        private volatile byte[] _describe = new byte[0];
        private volatile string _onlineCode = "";

        public ServerHost(ServerConfig c)
        {
            Config = c;
            Links.Host = this;
            _transports.Add(Links);
        }

        public bool Start()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (Config.Udp)
            {
                var udp = new UdpServer(this);
                Port = udp.Start(Config.Port, Config.ExactPort ? 1 : Proto.PortRange);
                if (Port == 0)
                {
                    Error = $"UDP-Port {Config.Port} ist belegt.";
                    return false;
                }
                _transports.Add(udp);
            }
#endif
            if (!Config.Dedicated || Config.Restore != null)
                OpenRoom(Config.OwnerHash, Config.Settings, Config.Restore);
            Config.Log($"Server läuft {(Port > 0 ? "auf UDP-Port " + Port : "ohne UDP")} ({(Config.Dedicated ? "Dedicated, bis zu " + Config.MaxRooms + " Räume" : "Host im Spiel")})");
            if (!Config.Threaded) return true;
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
            string code = Port > 0 ? RoomCode.Encode(Config.PublicIp != 0 ? Config.PublicIp : LanInfo.BestAddress(), Port, idx) : "";
            int seed = _seed.Next();

            h.Room = restore != null ? new Room(h, code, restore, owner, seed) : new Room(h, code, Config.Dedicated, settings, owner, seed);
            if (Config.Dedicated) h.Room.S.Dedicated = true;
            h.Room.S.OnlineCode = _onlineCode;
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
            Shutdown();
            FineTimer.Leave();
        }

        private void Shutdown()
        {
            foreach (var r in _rooms) r.Room.Close(_closeReason);
            foreach (var t in _transports) t.Stop();
        }

        /// <summary>Ohne eigenen Thread: alle fälligen Takte nachholen. Höchstens sechs je Bild, damit ein Hänger nicht nachwirkt.</summary>
        public void Pump()
        {
            if (_stop || Config.Threaded) return;
            double now = _sw.Elapsed.TotalSeconds;
            if (now - _next > 0.25) _next = now;
            for (int i = 0; i < 6 && _next <= now; i++)
            {
                _next += 1.0 / Proto.TickRate;
                Step();
            }
        }

        /// <summary>Code, unter dem dieser Server über Unity Relay erreichbar ist; leer = nur im LAN. Darf aus jedem Thread kommen.</summary>
        public string OnlineCode { get => _onlineCode; set => _onlineCode = value ?? ""; }

        /// <summary>Ein Servertakt. Fehler eines Raums reißen die anderen nicht mit.</summary>
        public void Step()
        {
            try
            {
                foreach (var t in _transports) t.Poll();
            }
            catch (Exception e)
            {
                Config.Log("FEHLER: " + e);
            }
            for (int i = _rooms.Count - 1; i >= 0; i--)
            {
                var r = _rooms[i];
                r.Room.ShowOnlineCode(_onlineCode);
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
            foreach (var t in _transports) t.Flush();
            if (_sw.Elapsed.TotalSeconds < _infoAt) return;
            _infoAt = _sw.Elapsed.TotalSeconds + 1;
            _describe = WriteInfo(0).ToArray();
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
            if (!Config.Threaded) Shutdown();
        }

        public void Dispose()
        {
            if (!_stop) Stop(Reject.ServerClosing);
        }

        /// <summary>Nur für Tests: Absturz ohne Abschied.</summary>
        public void Crash()
        {
            _stop = true;
            _rooms.Clear();
            _thread?.Join(500);
            foreach (var t in _transports)
                if (t is ICrashable c) c.Crash();
            _thread = null;
        }

        public IEnumerable<Room> RoomsForTest
        {
            get
            {
                foreach (var r in _rooms) yield return r.Room;
            }
        }

        // ---------------------------------------------------------------- Spieler, unabhängig vom Verbindungsweg

        /// <summary>Beitrittswunsch prüfen und einen Platz vergeben. Danach folgt <see cref="Connected"/>, sobald die Verbindung steht.</summary>
        internal Reject Admit(byte[] hello, uint address, Peer peer)
        {
            try
            {
                var r = new NetReader(hello);
                if (r.Str(16) != Proto.AppId) return Reject.BadData;
                if (r.Int() != Proto.Version) return Reject.WrongVersion;
                var mode = (JoinMode)r.Byte();
                int index = r.Byte();
                string name = r.Str(64);
                var avatar = Avatar.Read(r);
                ulong token = Room.HashToken(r.Str(64));
                Hosted room;

                if (mode == JoinMode.Create)
                {
                    room = OpenRoom(token, null, null);
                    if (room == null) return Reject.NoFreeRoom;
                }
                else
                    room = _rooms.Find(x => x.Index == index) ?? (mode == JoinMode.Any && _rooms.Count > 0 ? _rooms[0] : null);
                if (room == null && mode == JoinMode.Any && Config.Dedicated) room = OpenRoom(token, null, null);
                if (room == null) return Reject.RoomNotFound;

                var why = room.Room.TryJoin(name, avatar, token, address, out int slot);
                if (why != Reject.None) return why;
                peer.Room = room;
                peer.Slot = slot;
                room.Peers[slot] = peer;
                return Reject.None;
            }
            catch (Exception e)
            {
                if (!(e is ProtocolException)) Config.Log("FEHLER beim Beitritt: " + e);
                return Reject.BadData;
            }
        }

        private static bool Seated(Peer peer, out Hosted room)
        {
            room = peer.Room as Hosted;
            return room != null && room.Peers[peer.Slot] == peer;
        }

        internal void Connected(Peer peer)
        {
            if (Seated(peer, out var room)) room.Room.Welcome(peer.Slot);
        }

        internal void Lost(Peer peer)
        {
            if (!Seated(peer, out var room)) return;
            room.Peers[peer.Slot] = null;
            room.Room.OnDisconnected(peer.Slot);
        }

        internal void Received(Peer peer, byte[] data, int offset, int length)
        {
            if (!Seated(peer, out var room)) return;
            try
            {
                room.Room.OnMessage(peer.Slot, data, offset, length);
            }
            catch (Exception e)
            {
                // Was auch immer ein Client schickt: Es darf höchstens ihn selbst die Verbindung kosten.
                Config.Log($"Ungültige Daten von Platz {peer.Slot}: {(e is ProtocolException ? e.Message : e.ToString())}");
                room.Disconnect(peer.Slot, Reject.BadData);
                room.Room.OnDisconnected(peer.Slot);
            }
        }

        /// <summary>Selbstauskunft wie in der LAN-Suche, höchstens eine Sekunde alt. Darf aus jedem Thread gelesen werden.</summary>
        public byte[] Describe() => _describe;

        internal NetWriter WriteInfo(uint nonce)
        {
            _info.Reset();
            _info.Str(Proto.AppId);
            _info.Byte(FoundRoom.Answer);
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
            return _info;
        }
    }

    public enum JoinMode : byte { Any, ByIndex, Create }
}
