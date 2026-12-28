using System;
using System.Collections.Generic;
using System.Diagnostics;
using LanParty.Core;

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
    public sealed partial class GameClient : IDisposable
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
        public int Ping => _lan?.Ping ?? _rtt;

        public readonly Queue<string> Toasts = new Queue<string>();

        public struct EmoteEvent
        {
            public int Slot, Emote;
        }

        public readonly Queue<EmoteEvent> Emotes = new Queue<EmoteEvent>();

        /// <summary>Wird aufgerufen, wenn dieser Client die Partie als neuer Host fortsetzen soll. Rückgabe: Port des neuen Servers oder 0.</summary>
        public Func<SessionState, int> TakeOver;
        public readonly PlayerProfile Profile;

        private ILanSide _lan;    // UDP; fehlt im Browser
        private IDialer _link;    // Relay, WebSocket oder direkter Draht
        private Func<IDialer> _redial;
        private bool _greeted;
        private double _heard, _nextPing, _pingSent;
        private int _rtt;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly NetReader _reader = new NetReader();
        private readonly NetWriter _w = new NetWriter(256);
        private double _phaseAt, _connectStarted, _recoverStart, _nextTry;
        private int _lastIndex;
        private bool _tookOver;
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
            StartLan();
        }

        partial void StartLan();

        public void Dispose()
        {
            DropPeer();
            _lan?.Dispose();
        }

        /// <summary>Der UDP-Teil des Clients steht in GameClient.Lan.cs und entfällt im Browser.</summary>
        private interface ILanSide : IDisposable
        {
            int? Ping { get; }
            bool Ready { get; }
            void Poll();
            void PollConnecting(double seconds);
            void PollRecovery(double seconds);

            /// <summary>false: Über LAN lässt sich diese Partie nicht retten.</summary>
            bool StartRecovery(bool closing);
            void Send(NetWriter w, bool reliable);
            void Flush(bool wait);
            void Drop();
            void StopSearch();
        }

        // ---------------------------------------------------------------- Verbinden

        private void Begin()
        {
            _lan?.StopSearch();
            DropPeer();
            State = Mode.Connecting;
            Error = "";
            LastReject = Reject.None;
            Session = null;
            Game = null;
            MySlot = -1;
            _connectStarted = Now;
            _tookOver = false;
            _redial = null;
        }

        /// <summary>Über eine fertige Verbindung beitreten (Relay, WebSocket, direkter Draht). redial baut sie nach einem Abriss neu auf.</summary>
        public void Join(Func<IDialer> redial, JoinMode mode, int index, string status)
        {
            Begin();
            StatusText = status;
            _redial = redial;
            _mode = mode;
            _lastIndex = index;
            Dial();
        }

        private JoinMode _mode;

        private void Dial()
        {
            DropPeer();
            _link = _redial();
            _greeted = false;
            _connectStarted = _heard = Now;
        }

        private NetWriter Hello(JoinMode mode, int index)
        {
            var w = new NetWriter(256);
            w.Str(Proto.AppId);
            w.Int(Proto.Version);
            w.Byte((byte)mode);
            w.Byte(index);
            w.Str(Profile.Name, 64);
            Profile.Avatar.Write(w);
            w.Str(Profile.Token);
            return w;
        }

        private void Fail(string why)
        {
            _lan?.StopSearch();
            DropPeer();
            State = Mode.Lost;
            Error = why;
            Session = null;
            Game = null;
            MySlot = -1;
        }

        private void DropPeer()
        {
            _lan?.Drop();
            if (_link == null) return;
            var l = _link;
            _link = null;
            if (l.Open) l.Send(new[] { Frame.Bye, (byte)0 }, 2, true);
            l.Close();
        }

        /// <summary>Raum bewusst verlassen (Platz wird frei).</summary>
        public void Leave()
        {
            if (State == Mode.Online)
            {
                SendSimple(Msg.LeaveRoom);
                if (_link == null) _lan?.Flush(true);
            }
            _lan?.StopSearch();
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
            _lan?.Poll();
            if (_link != null) PollLink();
            if (State == Mode.Connecting)
            {
                double t = Now - _connectStarted;
                if (_redial == null) _lan?.PollConnecting(t);
                else if (t > 20) Fail("Keine Antwort. Ist der Raum noch offen?");
            }
            else if (State == Mode.Recovering) PollRecovery();
            if (Game != null) Game.Tick = (int)Math.Floor(ServerTick);
        }

        /// <summary>Verbindung ohne UDP: anmelden, sobald sie steht, Nachrichten auspacken, Lebenszeichen austauschen.</summary>
        private void PollLink()
        {
            var link = _link;
            link.Poll();
            if (link.Open && !_greeted)
            {
                _greeted = true;
                _heard = Now;
                var w = Hello(_mode, _lastIndex);
                link.Send(Frame.Pack(Frame.Hello, w.Data, w.Length), w.Length + 1, true);
            }
            while (link == _link && link.TryReceive(out var m))
            {
                _heard = Now;
                if (m.Length == 0) continue;
                switch (m[0])
                {
                    case Frame.Data: OnMessage(m, 1, m.Length - 1); break;
                    case Frame.Ping: link.Send(new[] { Frame.Pong }, 1, true); break;
                    case Frame.Pong: _rtt = (int)((Now - _pingSent) * 1000); break;
                    case Frame.Bye: OnGone(m.Length > 1 ? (Reject)m[1] : Reject.None, ""); return;
                }
            }
            if (link != _link) return;
            if (link.Closed || _greeted && Now - _heard > Frame.Timeout) OnGone(Reject.None, link.Problem);
            else if (_greeted && Now > _nextPing)
            {
                _nextPing = Now + Frame.PingEvery;
                _pingSent = Now;
                link.Send(new[] { Frame.Ping }, 1, true);
            }
        }

        // ---------------------------------------------------------------- Wiederverbinden / Host-Übernahme

        private void StartRecovery(bool closing)
        {
            if (Session == null || Me == null)
            {
                Fail("Verbindung verloren.");
                return;
            }
            if (_redial == null ? _lan == null || !_lan.StartRecovery(closing) : closing)
            {
                Fail("Der Host hat das Spiel verlassen.");
                return;
            }
            State = Mode.Recovering;
            _recoverStart = Now;
            _nextTry = _redial == null ? 0 : Now + 1;
            StatusText = closing ? "Host ist weg – neuer Host wird gesucht …" : "Verbindung verloren – verbinde neu …";
        }

        private void PollRecovery()
        {
            double t = Now - _recoverStart;
            if (_redial == null) _lan?.PollRecovery(t);
            else if (_link == null)
            {
                if (Now > _nextTry) Dial();
            }
            else if (Now - _connectStarted > 10) DropPeer();
            if (State == Mode.Recovering && t > 30) Fail("Die Verbindung ist verloren gegangen.");
        }

        /// <summary>Die Verbindung ist weg, mit oder ohne Angabe von Gründen.</summary>
        private void OnGone(Reject why, string problem)
        {
            DropPeer();
            LastReject = why;
            if (State == Mode.Recovering)
            {
                _nextTry = Now + 2;
                if (why == Reject.Kicked || why == Reject.RoomClosed || why == Reject.RoomNotFound && _redial != null)
                    Fail(RejectText.Of(why));
                return;
            }
            if (State == Mode.Connecting)
            {
                Fail(why != Reject.None ? RejectText.Of(why)
                    : problem.Length > 0 ? problem
                    : "Keine Antwort vom Host. Ist die Adresse richtig und lässt die Firewall das Spiel zu?");
                return;
            }
            if (State != Mode.Online) return;
            if (why == Reject.ServerClosing) StartRecovery(true);
            else if (why != Reject.None) Fail(RejectText.Of(why));
            else StartRecovery(false);
        }

        // ---------------------------------------------------------------- Senden

        private void Send(NetWriter w, bool reliable = true)
        {
            if (_link != null)
            {
                if (_link.Open && _greeted)
                    _link.Send(Frame.Pack(Frame.Data, w.Data, w.Length), w.Length + 1, reliable);
            }
            else if (_lan != null && _lan.Ready) _lan.Send(w, reliable);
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
            _lan?.Flush(false);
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

        private void OnMessage(byte[] data, int offset, int length)
        {
            var r = _reader;
            r.Set(data, offset, length);

            try
            {
                switch ((Msg)r.Byte())
                {
                    case Msg.Welcome:
                        MySlot = r.Byte();
                        State = Mode.Online;
                        _lan?.StopSearch();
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
    }
}
