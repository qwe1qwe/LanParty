using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using LanParty.Core;
using LiteNetLib;

namespace LanParty.Net
{
    /// <summary>Wer sich verbindet. Das Token ist geheim und identifiziert den Spieler beim Wiederverbinden.</summary>
    public sealed class PlayerProfile
    {
        public string Name = "Spieler";
        public Avatar Avatar;
        public string Token = Guid.NewGuid().ToString("N");
    }

    /// <summary>
    /// Clientseite: verbindet sich, hält eine Kopie des Raumzustands und des Minispiels und kümmert sich selbstständig um
    /// Wiederverbindung und Host-Übernahme. Wird einmal je Bild über <see cref="Poll"/> versorgt.
    /// </summary>
    public sealed class GameClient : INetEventListener, IDisposable
    {
        public enum Mode { Idle, Connecting, Online, Recovering, Lost }

        public Mode State { get; private set; } = Mode.Idle;
        public string Error { get; private set; } = "";
        public Reject LastReject { get; private set; }
        public string StatusText { get; private set; } = "";
        public SessionState Session { get; private set; }
        public Minigame Game { get; private set; }
        public int MySlot { get; private set; } = -1;
        public PlayerInfo Me => Session?.Get(MySlot);
        public bool IsLeader => Me != null && Me.Leader;
        public int StateVersion { get; private set; }
        public int Ping => _peer?.Ping ?? 0;

        public readonly Queue<string> Toasts = new Queue<string>();

        public struct EmoteEvent
        {
            public int Slot, Emote;
        }

        public readonly Queue<EmoteEvent> Emotes = new Queue<EmoteEvent>();

        /// <summary>Wird aufgerufen, wenn dieser Client die Partie als neuer Host fortsetzen soll. Rückgabe: Port des neuen Servers oder 0.</summary>
        public Func<SessionState, int> TakeOver;
        public readonly PlayerProfile Profile;

        private readonly NetManager _net;
        private NetPeer _peer;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly NetReader _reader = new NetReader();
        private readonly NetWriter _w = new NetWriter(256);
        private LanSearch _search;
        private double _phaseAt, _connectStarted, _recoverStart, _nextTry;
        private string _wantCode;
        private IPAddress _wantIp;
        private int _wantPort;
        private bool _pendingDirect;
        private IPEndPoint _lastServer;
        private int _lastIndex;
        private int _rank;
        private bool _closing, _tookOver;
        private double _offset;
        private bool _offsetValid;
        private int _speed = 1;
        private int _lastTick;
        private double _lastTickAt;
        private readonly InputFrame[] _recent = new InputFrame[4];
        private int _recentCount;
        private byte _recentInstance;

        public double Now => _clock.Elapsed.TotalSeconds;

        public GameClient(PlayerProfile profile)
        {
            Profile = profile;
            _net = new NetManager(this)
            {
                AutoRecycle = true, IPv6Enabled = false, UpdateTime = 5, DisconnectTimeout = 6000, PingInterval = 700,
                MaxConnectAttempts = 8,
                ReconnectDelay = 400, MtuDiscovery = false, MtuOverride = 1400
            };
            _net.Start();
        }

        public void Dispose()
        {
            StopSearch();
            _net.Stop();
        }

        // ---------------------------------------------------------------- Verbinden

        public void Join(IPEndPoint ep, JoinMode mode, int index)
        {
            Begin();
            StatusText = $"Verbinde mit {ep} …";
            Connect(ep, mode, index);
        }

        /// <summary>Beitritt per Raumcode: Rundruf und gezielte Anfrage laufen parallel, die erste Antwort gewinnt.</summary>
        public bool JoinCode(string code)
        {
            Begin();
            _wantCode = RoomCode.Normalize(code);
            StatusText = $"Suche Raum {_wantCode} …";
            _search = new LanSearch();

            if (RoomCode.TryDecode(_wantCode, out uint ip, out int port, out int room))
            {
                _wantIp = LanInfo.ToAddress(ip);
                _wantPort = port;
                _lastIndex = room;
                _pendingDirect = true;
                _search.Probe(_wantIp);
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

            IPAddress ip = null;
            if (!IPAddress.TryParse(text, out ip))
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
                Connect(new IPEndPoint(ip, port), JoinMode.Any, 0);
                StatusText = $"Verbinde mit {ip}:{port} …";
                return true;
            }
            _wantCode = null;
            _wantIp = ip;
            _wantPort = Proto.DefaultPort;
            _pendingDirect = true;
            _search = new LanSearch();
            _search.Probe(ip);
            StatusText = $"Suche Server auf {ip} …";
            return true;
        }

        private void Begin()
        {
            StopSearch();
            DropPeer();
            State = Mode.Connecting;
            Error = "";
            LastReject = Reject.None;
            Session = null;
            Game = null;
            MySlot = -1;
            _connectStarted = Now;
            _wantCode = null;
            _wantIp = null;
            _pendingDirect = false;
            _tookOver = false;
        }

        private void Fail(string why)
        {
            StopSearch();
            DropPeer();
            State = Mode.Lost;
            Error = why;
            Session = null;
            Game = null;
            MySlot = -1;
        }

        private void Connect(IPEndPoint ep, JoinMode mode, int index)
        {
            DropPeer();
            _lastServer = ep;
            _lastIndex = index;
            var w = new NetWriter(256);
            w.Str(Proto.AppId);
            w.Int(Proto.Version);
            w.Byte((byte)mode);
            w.Byte(index);
            w.Str(Profile.Name, 64);
            Profile.Avatar.Write(w);
            w.Str(Profile.Token);

            _peer = _net.Connect(ep, new ReadOnlySpan<byte>(w.Data, 0, w.Length)) as NetPeer;
            _connectStarted = Now;
        }

        private void DropPeer()
        {
            if (_peer == null) return;
            var p = _peer;
            _peer = null;
            _net.DisconnectPeer(p);
        }

        private void StopSearch()
        {
            _search?.Dispose();
            _search = null;
        }

        /// <summary>Raum bewusst verlassen (Platz wird frei).</summary>
        public void Leave()
        {
            if (State == Mode.Online && _peer != null)
            {
                SendSimple(Msg.LeaveRoom);
                _net.TriggerUpdate();
                System.Threading.Thread.Sleep(30);
            }
            StopSearch();
            DropPeer();
            State = Mode.Idle;
            Session = null;
            Game = null;
            MySlot = -1;
            Error = "";
        }

        // ---------------------------------------------------------------- Takt

        public void Poll()
        {
            _net.PollEvents();
            _search?.Poll();
            if (State == Mode.Connecting) PollConnecting();
            else if (State == Mode.Recovering) PollRecovery();
            if (Game != null) Game.Tick = (int)Math.Floor(ServerTick);
        }

        private void PollConnecting()
        {
            double t = Now - _connectStarted;
            if (_search != null && _peer == null)
            {
                var hit = _wantCode != null ? _search.Rooms.Find(r => !r.CanCreate && r.Code == _wantCode) : _search.At(_wantIp);
                if (hit != null)
                {
                    StopSearch();
                    if (!hit.Compatible)
                    {
                        Fail(RejectText.Of(Reject.WrongVersion));
                        return;
                    }
                    Connect(hit.EndPoint, hit.CanCreate ? JoinMode.Create : JoinMode.ByIndex, hit.Index);
                    return;
                }
                if (_pendingDirect && t > 2.5)
                {
                    _pendingDirect = false;
                    Connect(new IPEndPoint(_wantIp, _wantPort), _wantCode != null ? JoinMode.ByIndex : JoinMode.Any, _lastIndex);
                    return;
                }
            }
            if (t > 9)
                Fail(_wantCode != null
                    ? $"Raum {_wantCode} antwortet nicht. Läuft der Host noch, und lässt seine Firewall das Spiel zu?"
                    : "Keine Antwort. Läuft der Host noch, und lässt seine Firewall das Spiel zu?");
        }

        // ---------------------------------------------------------------- Wiederverbinden / Host-Übernahme

        private void StartRecovery(bool closing)
        {
            _closing = closing;
            var s = Session;
            if (s == null || Me == null)
            {
                Fail("Verbindung verloren.");
                return;
            }

            var heirs = new List<PlayerInfo>();
            foreach (var p in s.Players)
                if (!p.Bot && (p.Online || p.Slot == MySlot) && p.Slot != s.HostSlot) heirs.Add(p);

            heirs.Sort((a, b) => a.Id.CompareTo(b.Id));
            _rank = heirs.FindIndex(p => p.Slot == MySlot);
            if (closing && heirs.Count < 2)
            {
                Fail("Der Host hat das Spiel verlassen.");
                return;
            }

            State = Mode.Recovering;
            _recoverStart = Now;
            _nextTry = 0;
            _peer = null;
            StopSearch();
            _search = new LanSearch();
            _search.Probe(_lastServer.Address);

            foreach (var p in heirs)
                if (p.Address != 0) _search.Probe(LanInfo.ToAddress(p.Address));
            StatusText = closing ? "Host ist weg – neuer Host wird gesucht …" : "Verbindung verloren – verbinde neu …";
        }

        private void PollRecovery()
        {
            double t = Now - _recoverStart;
            if (_peer != null)
            {
                if (Now - _connectStarted > 5) DropPeer();
                return;
            }
            var hit = _search.Rooms.Find(r => !r.CanCreate && r.SessionKey == Session.SessionKey);
            if (hit != null && Now > _nextTry)
            {
                _nextTry = Now + 1.5;
                Connect(hit.EndPoint, JoinMode.ByIndex, hit.Index);
                return;
            }
            double myTurn = (_closing ? 0.6 : 7.0) + Math.Max(0, _rank) * 4.0;
            if (!_tookOver && _rank >= 0 && t > myTurn && TakeOver != null)
            {
                _tookOver = true;
                int port = TakeOver(Session);
                if (port > 0)
                {
                    StatusText = "Du bist jetzt der Host!";
                    _recoverStart = Now;
                    Connect(new IPEndPoint(IPAddress.Loopback, port), JoinMode.ByIndex, 0);
                    return;
                }
            }
            if (t > 30) Fail("Die Verbindung ist verloren gegangen.");
        }

        // ---------------------------------------------------------------- Senden

        private bool Ready => _peer != null && _peer.ConnectionState == ConnectionState.Connected;

        private void Send(NetWriter w, bool reliable = true)
        {
            if (Ready)
                _peer.Send(w.Data, 0, w.Length, 0, reliable ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable);
        }

        public void SendSimple(Msg m)
        {
            _w.Reset();
            _w.Byte((byte)m);
            Send(_w);
        }

        public void SendByte(Msg m, int v)
        {
            _w.Reset();
            _w.Byte((byte)m);
            _w.Byte(v);
            Send(_w);
        }

        public void SendBool(Msg m, bool v) => SendByte(m, v ? 1 : 0);

        public void SendProfile()
        {
            _w.Reset();
            _w.Byte((byte)Msg.Profile);
            _w.Str(Profile.Name, 64);
            Profile.Avatar.Write(_w);
            Send(_w);
        }

        public void SendSettings(RoomSettings s)
        {
            _w.Reset();
            _w.Byte((byte)Msg.Settings);
            s.Write(_w);
            Send(_w);
        }

        /// <summary>Befehl an das laufende Minispiel; der Inhalt wird vom Aufrufer geschrieben.</summary>
        public void Command(Action<NetWriter> write)
        {
            if (Game == null) return;
            _w.Reset();
            _w.Byte((byte)Msg.Command);
            _w.Byte(Game.Setup.Instance);
            write(_w);
            Send(_w);
        }

        /// <summary>Eingabe dieses Takts schicken – die letzten drei fahren als Sicherheit gegen Paketverlust mit.</summary>
        public void SendInput(in InputFrame f)
        {
            if (Game == null) return;
            if (_recentInstance != Game.Setup.Instance)
            {
                _recentInstance = Game.Setup.Instance;
                _recentCount = 0;
            }

            for (int i = 3; i > 0; i--) _recent[i] = _recent[i - 1];
            _recent[0] = f;
            _recentCount = Math.Min(4, _recentCount + 1);

            _w.Reset();
            _w.Byte((byte)Msg.Input);
            _w.Byte(_recentCount);
            for (int i = _recentCount - 1; i >= 0; i--) _recent[i].Write(_w);
            Send(_w, false);
            _net.TriggerUpdate();
        }

        // ---------------------------------------------------------------- Zeit

        /// <summary>Geschätzter Spieltakt des Servers.</summary>
        public double ServerTick
        {
            get
            {
                if (!_offsetValid) return _lastTick;
                double e = Now * Proto.TickRate * _speed + _offset;
                return Math.Min(e, _lastTick + (Proto.MaxSnapshotGap + 9) * _speed);    // reißt der Strom ab, bleibt die Zeit bald stehen
            }
        }

        /// <summary>Takt, zu dem fremde Figuren gezeichnet werden (leicht in der Vergangenheit).</summary>
        public float RenderTick => (float)(ServerTick - (Game != null ? Game.SnapshotEvery + 1.6 : 3.6) * _speed);

        public float PhaseLeft =>
            Session == null || Session.PhaseMsLeft < 0
                ? 0
                : Math.Max(0, Session.PhaseMsLeft / 1000f - (Session.Paused ? 0 : (float)(Now - _phaseAt)));

        public float PhaseAge => (float)(Now - PhaseSince);
        public double PhaseSince { get; private set; }

        /// <summary>Beim Vorspulen vergeht die Spielzeit schneller; die Uhr läuft dann entsprechend mit.</summary>
        private void SetClockSpeed(byte speed)
        {
            int factor = speed == GameSpeed.Fast ? speed : 1;
            if (factor == _speed) return;
            double now = ServerTick;
            _speed = factor;
            _offset = now - Now * Proto.TickRate * _speed;
            if (factor == 1) _offsetValid = false;    // zurück auf normal: mit dem nächsten Paket neu stellen
            _lastTick = Math.Max(_lastTick, (int)now);
        }

        private void SyncClock(int tick)
        {
            double sample = tick - Now * Proto.TickRate * _speed;
            if (!_offsetValid || Math.Abs(sample - _offset) > 20 * _speed)
            {
                _offset = sample;
                _offsetValid = true;
            }
            else _offset += (sample - _offset) * (sample > _offset ? 0.2 : 0.02);
            _lastTick = Math.Max(tick, _lastTick - 30 > tick ? tick : _lastTick);
            _lastTickAt = Now;
        }

        // ---------------------------------------------------------------- Empfangen

        public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod)
        {
            if (peer != _peer) return;
            var r = _reader;
            r.Set(reader.RawData, reader.Position, reader.AvailableBytes);

            try
            {
                switch ((Msg)r.Byte())
                {
                    case Msg.Welcome:
                        MySlot = r.Byte();
                        State = Mode.Online;
                        StopSearch();
                        StatusText = "";
                        _tookOver = false;
                        break;
                    case Msg.State: OnState(SessionState.Read(r)); break;
                    case Msg.Snapshot:
                        {
                            byte inst = r.Byte();
                            if (Game == null || Game.Setup.Instance != inst) return;
                            int tick = r.Int();
                            SyncClock(tick);
                            ushort ack = r.UShort();
                            Game.ReadOwn(r, tick, ack);
                            Game.ReadSnapshot(r, tick);
                            break;
                        }
                    case Msg.GameEvent:
                        {
                            byte inst = r.Byte();
                            if (Game == null || Game.Setup.Instance != inst) return;
                            Game.OnEvent(r.Byte(), r);
                            break;
                        }
                    case Msg.GameFull:
                        {
                            byte inst = r.Byte();
                            if (Game == null || Game.Setup.Instance != inst) return;
                            int tick = r.Int();
                            _offsetValid = false;
                            _lastTick = tick;
                            SyncClock(tick);
                            Game.Tick = tick;
                            Game.ReadFull(r);
                            break;
                        }
                    case Msg.EmoteShown: Emotes.Enqueue(new EmoteEvent { Slot = r.Byte(), Emote = r.Byte() }); break;
                    case Msg.Toast: Toasts.Enqueue(r.Str(200)); break;
                }
            }
            catch (ProtocolException)
            { /* beschädigtes Paket ignorieren, der nächste Zustand kommt sofort */
            }
        }

        private void OnState(SessionState s)
        {
            if (Session == null || Session.Phase != s.Phase || Session.Round != s.Round) PhaseSince = Now;
            Session = s;
            SetClockSpeed(s.Speed);
            _phaseAt = Now;
            StateVersion++;
            bool wants = s.GameId != 255 && (s.Phase == Phase.Lobby || s.Phase >= Phase.Rules && s.Phase <= Phase.Standings);

            if (!wants)
            {
                Game = null;
                return;
            }
            if (Game == null || Game.Setup.Instance != s.GameInstance || Game.Setup.GameId != s.GameId)
            {
                var g = MinigameRegistry.Create(s.GameId);
                if (g == null) return;
                var setup = GameSetup.Make(s.GameId, s.GameInstance, s.GameSeed, s.GamePlayers);
                g.LocalSlot = setup.Has(MySlot) ? MySlot : -1;
                g.Init(setup, null);
                Game = g;
                _offsetValid = false;
                _lastTick = g.Tick;
            }
            else if (Game.Setup.Mask != s.GamePlayers)
            {
                Game.Setup = GameSetup.Make(s.GameId, s.GameInstance, s.GameSeed, s.GamePlayers);
                Game.LocalSlot = Game.Setup.Has(MySlot) ? MySlot : -1;
            }
        }

        public void OnPeerDisconnected(NetPeer peer, DisconnectInfo info)
        {
            if (peer != _peer) return;
            _peer = null;
            var why = Reject.None;
            if (info.AdditionalData != null && info.AdditionalData.AvailableBytes > 0)
                why = (Reject)info.AdditionalData.GetByte();
            LastReject = why;

            if (State == Mode.Recovering)
            {
                if (why == Reject.Kicked || why == Reject.RoomClosed) Fail(RejectText.Of(why));
                return;
            }
            if (State == Mode.Connecting)
            {
                if (_search != null && _wantCode != null && why == Reject.None) return;    // Suche läuft noch
                Fail(why != Reject.None
                    ? RejectText.Of(why)
                    : "Keine Antwort vom Host. Ist die Adresse richtig und lässt die Firewall das Spiel zu?");
                return;
            }
            if (State != Mode.Online) return;
            if (why == Reject.ServerClosing) StartRecovery(true);
            else if (why != Reject.None) Fail(RejectText.Of(why));
            else if (info.Reason == DisconnectReason.RemoteConnectionClose) StartRecovery(false);
            else StartRecovery(false);
        }

        public void OnPeerConnected(NetPeer peer) { }
        public void OnConnectionRequest(ConnectionRequest request) => request.RejectForce();
        public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) { }
        public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) { }
        public void OnNetworkLatencyUpdate(NetPeer peer, int latency) { }
    }
}
