using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace LanParty.Core
{
    /// <summary>Verbindung des Raums nach außen (Netzwerk oder Test).</summary>
    public interface IRoomLink
    {
        void Send(int slot, NetWriter w, bool reliable);
        void Disconnect(int slot, Reject why);
        int PingOf(int slot);
    }

    /// <summary>
    /// Ein Spielraum auf dem Server: Spielerliste, Rundenablauf, Abstimmung, Punkte und das laufende Minispiel.
    /// Läuft unverändert im Host-Spiel und im Dedicated Server. Alles passiert in einem Thread über <see cref="Tick"/>.
    /// </summary>
    public sealed class Room : IGameHost
    {
        private sealed class Seat
        {
            public ulong TokenHash;
            public int GoneSince;
            public int NextEmote;

            /// <summary>Live: Begrüßung ist raus – erst ab jetzt bekommt der Client Zustände und Ereignisse.</summary>
            public bool Connected, Live;
            public readonly InputBuffer In = new InputBuffer();
            public InputFrame Bot;
        }

        public readonly SessionState S;

        public Minigame Game { get; private set; }
        public int Clock { get; private set; }

        public Action<string> Log = _ => { };

        public int EmptySince { get; private set; }

        private readonly IRoomLink _link;
        private readonly Rng _rng;
        private readonly Seat[] _seats = new Seat[Proto.MaxPlayers];

        private readonly NetWriter _state = new NetWriter(4096), _shared = new NetWriter(1400), _packet = new NetWriter(1400),
            _msg = new NetWriter(1024), _event = new NetWriter(1024);

        private readonly NetReader _reader = new NetReader();
        private bool _dirty = true, _muted, _sendFullAll;
        private int _phaseEnd, _phaseStart, _nextId = 1, _lastGame = -1;
        private readonly int[] _playCount = new int[256];
        private ulong _leaderHash;
        private readonly ulong _hostHash;    // Spieler, auf dessen Rechner dieser Raum läuft (0 = Dedicated Server)

        public Room(IRoomLink link, string code, bool dedicated, RoomSettings settings, ulong leaderHash, int seed)
        {
            _link = link;
            _rng = new Rng(seed);
            _leaderHash = leaderHash;
            _hostHash = dedicated ? 0 : leaderHash;

            for (int i = 0; i < _seats.Length; i++) _seats[i] = new Seat();
            S = new SessionState
            {
                RoomCode = code, Dedicated = dedicated, Settings = settings ?? new RoomSettings(), SessionKey = _rng.NextUInt() | 1u
            };
            S.Settings.Sanitize();
            EnterLobby(false);
        }

        /// <summary>Raum aus dem letzten bekannten Zustand wieder aufbauen (Host-Übernahme).</summary>
        public Room(IRoomLink link, string code, SessionState old, ulong leaderHash, int seed)
            : this(link, code, false, old.Settings, leaderHash, seed)
        {
            S.Players.Clear();
            S.SessionKey = old.SessionKey;
            foreach (var p in old.Players)
            {
                p.Online = p.Bot;
                p.Leader = false;
                p.Ready = p.Bot;
                S.Players.Add(p);
                _nextId = Math.Max(_nextId, p.Id + 1);

                var seat = _seats[p.Slot];
                seat.TokenHash = p.TokenHash;
                seat.GoneSince = 0;
            }
            S.History.AddRange(old.History);
            foreach (var h in S.History) _playCount[h.GameId]++;
            if (old.Phase == Phase.Lobby || old.Phase == Phase.Podium)
            {
                CreateGame(MinigameRegistry.LobbyId);
                return;
            }
            S.Round = old.Phase >= Phase.Results ? old.Round : (byte)Math.Max(0, old.Round - 1);
            // Kurz warten, bis alle wieder da sind, dann mit einer Abstimmung weitermachen.
            Game = null;
            StartVoting();
            SetPhaseTime(25f);
        }

        public static ulong HashToken(string token)
        {
            using (var sha = SHA256.Create())
            {
                var h = sha.ComputeHash(Encoding.UTF8.GetBytes("lanparty:" + token));
                return BitConverter.ToUInt64(h, 0);
            }
        }

        // ---------------------------------------------------------------- Spieler

        public Reject TryJoin(string name, Avatar avatar, ulong tokenHash, uint address, out int slot)
        {
            slot = -1;
            name = Names.Clean(name, Proto.MaxNameLength, "Spieler");
            foreach (var old in S.Players)
            {
                if (old.Bot || _seats[old.Slot].TokenHash != tokenHash) continue;
                if (_seats[old.Slot].Connected) _link.Disconnect(old.Slot, Reject.Replaced);
                slot = old.Slot;
                old.Online = true;
                old.Address = address;
                old.Name = UniqueName(name, slot);
                old.Avatar = avatar.Sanitized();
                FixColor(old);

                Occupy(slot, tokenHash);
                Log($"{old.Name} ist wieder da (Platz {slot})");
                Toast($"{old.Name} ist wieder da!");
                return Reject.None;
            }
            if (S.Settings.Locked && S.HumanCount > 0) return Reject.RoomLocked;
            slot = FreeSlot();
            if (slot < 0 && !S.InGame)
            {
                var bot = S.Players.FindLast(p => p.Bot);
                if (bot != null)
                {
                    RemovePlayer(bot.Slot);
                    slot = FreeSlot();
                }
            }
            if (slot < 0)
            {
                var gone = S.Players.Find(p => !p.Bot && !p.Online);
                if (gone != null && !S.InGame)
                {
                    RemovePlayer(gone.Slot);
                    slot = FreeSlot();
                }
            }
            if (slot < 0) return Reject.RoomFull;
            var me = new PlayerInfo
            {
                Slot = (byte)slot, Id = (ushort)_nextId++, Name = UniqueName(name, slot), Avatar = avatar.Sanitized(), Online = true,
                TokenHash = tokenHash, Address = address
            };
            S.Players.Add(me);
            FixColor(me);
            Occupy(slot, tokenHash);
            AdjustBots();

            Log($"{me.Name} ist beigetreten (Platz {slot}, {S.HumanCount} Spieler)");
            Toast($"{me.Name} ist dabei!");
            return Reject.None;
        }

        private void Occupy(int slot, ulong hash)
        {
            var seat = _seats[slot];
            seat.TokenHash = hash;
            seat.Connected = true;
            seat.Live = false;
            seat.In.Reset();
            seat.GoneSince = 0;

            PickLeader();
            SyncLobbyGame(slot);
            _dirty = true;
        }

        public void ShowOnlineCode(string code)
        {
            if (S.OnlineCode == code) return;
            S.OnlineCode = code;
            _dirty = true;
        }

        /// <summary>Nach dem Beitritt: Zustand und laufendes Spiel schicken.</summary>
        public void Welcome(int slot)
        {
            _seats[slot].Live = true;
            _msg.Reset();
            _msg.Byte((byte)Msg.Welcome);
            _msg.Byte(slot);
            _msg.Int(Proto.Version);
            _link.Send(slot, _msg, true);

            WriteState();
            _link.Send(slot, _state, true);
            SendFull(slot);
        }

        public void OnDisconnected(int slot) => Gone(slot, "hat die Verbindung verloren – der Platz bleibt frei.");

        private void Gone(int slot, string why)
        {
            var p = S.Get(slot);
            var seat = _seats[slot];
            if (p == null || !seat.Connected) return;

            seat.Connected = seat.Live = false;
            seat.GoneSince = Clock;
            p.Online = false;
            p.Ready = false;
            _dirty = true;
            Log($"{p.Name} ist weg");

            if (S.Phase == Phase.Lobby) RemovePlayer(slot);
            else Toast(p.Name + " " + why);
            Game?.OnPlayerLeft(slot);
            PickLeader();
        }

        /// <summary>Bewusst verlassen. Wer es sich in derselben Partie anders überlegt, bekommt Platz und Punkte zurück.</summary>
        private void Leave(int slot)
        {
            _link.Disconnect(slot, Reject.None);
            Gone(slot, "ist gegangen.");
        }

        private void RemovePlayer(int slot)
        {
            var p = S.Get(slot);
            if (p == null) return;

            S.Players.Remove(p);
            S.Votes[slot] = -1;
            _seats[slot].TokenHash = 0;
            _seats[slot].Connected = _seats[slot].Live = false;
            SyncLobbyGame(-1);
            PickLeader();
            _dirty = true;
        }

        private int FreeSlot()
        {
            for (int i = 0; i < Proto.MaxPlayers; i++)
                if (S.Get(i) == null) return i;
            return -1;
        }

        private string UniqueName(string name, int slot)
        {
            string n = name;
            int k = 2;
            while (S.Players.Exists(p => p.Slot != slot && string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase)))
            {
                string suf = " " + k++;
                n = name.Length + suf.Length > Proto.MaxNameLength ? name.Substring(0, Proto.MaxNameLength - suf.Length) + suf : name + suf;
            }
            return n;
        }

        /// <summary>Jede Farbe gibt es nur einmal; Bots weichen Menschen.</summary>
        private void FixColor(PlayerInfo me)
        {
            var other = S.Players.Find(p => p != me && p.Avatar.Color == me.Avatar.Color);
            if (other == null) return;
            var mover = other.Bot && !me.Bot ? other : me;
            for (int i = 1; i < Avatar.Colors.Length; i++)
            {
                byte c = (byte)((mover.Avatar.Color + i) % Avatar.Colors.Length);
                if (!S.Players.Exists(p => p.Avatar.Color == c))
                {
                    mover.Avatar.Color = c;
                    return;
                }
            }
        }

        private void PickLeader()
        {
            PlayerInfo lead = S.Players.Find(p => p.Online && !p.Bot && _seats[p.Slot].TokenHash == _leaderHash && _leaderHash != 0);
            if (lead == null) lead = S.Players.Find(p => p.Leader && p.Online && !p.Bot);
            if (lead == null)
                foreach (var p in S.Players)
                    if (p.Online && !p.Bot && (lead == null || p.Id < lead.Id)) lead = p;
            S.HostSlot = -1;
            foreach (var p in S.Players)
            {
                p.Leader = p == lead;
                if (_hostHash != 0 && _seats[p.Slot].TokenHash == _hostHash) S.HostSlot = (sbyte)p.Slot;
            }
            _dirty = true;
        }

        private void AdjustBots()
        {
            if (S.InGame) return;
            int humans = 0;
            foreach (var p in S.Players)
                if (!p.Bot) humans++;
            int want = Math.Min(S.Settings.Bots, Proto.MaxPlayers - humans), have = S.Players.Count - humans;
            while (have > want)
            {
                var b = S.Players.FindLast(p => p.Bot);
                RemovePlayer(b.Slot);
                have--;
            }
            while (have < want)
            {
                int slot = FreeSlot();
                if (slot < 0) break;
                string name = null;

                for (int i = 0; i < 60 && name == null; i++)
                {
                    var n = _rng.Pick(Names.BotNames);
                    if (!S.Players.Exists(p => p.Name == n)) name = n;
                }
                var bot = new PlayerInfo
                {
                    Slot = (byte)slot, Id = (ushort)_nextId++, Name = name ?? "Bot " + slot, Avatar = Avatar.Random(_rng), Bot = true,
                    Online = true,
                    Ready = true
                };
                S.Players.Add(bot);
                FixColor(bot);
                _seats[slot].Bot = default;
                SyncLobbyGame(slot);
                have++;
            }
            _dirty = true;
        }

        public bool IsOnline(int slot)
        {
            var p = S.Get(slot);
            return p != null && p.Online && !p.Bot;
        }

        public bool IsBot(int slot)
        {
            var p = S.Get(slot);
            return p != null && p.Bot;
        }

        public int BotSkill => S.Settings.BotSkill;

        // ---------------------------------------------------------------- Nachrichten

        public void OnMessage(int slot, byte[] data, int off, int len)
        {
            var p = S.Get(slot);
            if (p == null) return;
            var r = _reader;
            r.Set(data, off, len);
            var seat = _seats[slot];
            var type = (Msg)r.Byte();

            switch (type)
            {
                case Msg.Input:
                    {
                        int n = r.Byte();
                        if (n > 8) throw new ProtocolException("Zu viele Eingaben");
                        for (int i = 0; i < n; i++) seat.In.Push(InputFrame.Read(r));
                        break;
                    }
                case Msg.Command:
                    {
                        byte inst = r.Byte();
                        if (Game != null && inst == S.GameInstance && (S.Phase == Phase.Playing || S.Phase == Phase.Lobby) && !S.Paused)
                            Game.OnCommand(slot, r);
                        break;
                    }
                case Msg.Profile:
                    {
                        string n = r.Str(64);
                        var a = Avatar.Read(r);
                        p.Name = UniqueName(Names.Clean(n, Proto.MaxNameLength, "Spieler"), slot);
                        p.Avatar = a;
                        FixColor(p);
                        _dirty = true;
                        break;
                    }
                case Msg.Ready: p.Ready = r.Bool(); _dirty = true; break;
                case Msg.Vote:
                    {
                        int v = r.Byte();
                        if (S.Phase == Phase.Voting && v < 3 && S.VoteOptions[v] != 255)
                        {
                            S.Votes[slot] = (sbyte)v;
                            _dirty = true;
                        }
                        break;
                    }
                case Msg.Emote:
                    {
                        byte e = r.Byte();
                        if (Clock < seat.NextEmote) break;
                        seat.NextEmote = Clock + 24;
                        _msg.Reset();
                        _msg.Byte((byte)Msg.EmoteShown);
                        _msg.Byte(slot);
                        _msg.Byte(e);
                        Broadcast(_msg, true);
                        break;
                    }
                case Msg.LeaveRoom: Leave(slot); break;
                case Msg.WantFullState: SendFull(slot); break;
                case Msg.Speed: ChangeSpeed(p, r.Byte()); break;
                default: if (p.Leader) LeaderMessage(type, r); break;
            }
        }

        private void LeaderMessage(Msg type, NetReader r)
        {
            switch (type)
            {
                case Msg.Settings:
                    {
                        var s = RoomSettings.Read(r);
                        if (S.Phase != Phase.Lobby)
                        {
                            s.Bots = S.Settings.Bots;
                            s.Rounds = (byte)Math.Max((int)s.Rounds, (int)S.Round);
                        }
                        S.Settings = s;
                        AdjustBots();
                        _dirty = true;
                        break;
                    }
                case Msg.Kick:
                    {
                        int k = r.Byte();
                        var t = S.Get(k);
                        if (t == null || t.Leader) break;
                        Toast($"{t.Name} wurde entfernt.");
                        if (t.Bot)
                        {
                            if (S.Phase == Phase.Lobby)
                            {
                                S.Settings.Bots = (byte)Math.Max(0, S.Settings.Bots - 1);
                                RemovePlayer(k);
                            }
                        }
                        else
                        {
                            _seats[k].TokenHash = 0;
                            _link.Disconnect(k, Reject.Kicked);
                            OnDisconnected(k);
                        }
                        break;
                    }
                case Msg.GiveLeader:
                    {
                        int k = r.Byte();
                        var t = S.Get(k);
                        if (t == null || t.Bot || !t.Online) break;
                        _leaderHash = _seats[k].TokenHash;
                        PickLeader();
                        Toast($"{t.Name} ist jetzt Chef im Raum.");
                        break;
                    }
                case Msg.Start: if (S.Phase == Phase.Lobby && S.OnlineCount >= Proto.MinPlayers) StartSession(); break;
                case Msg.BackToLobby: if (S.Phase != Phase.Lobby) EnterLobby(true); break;
                case Msg.Pause:
                    S.Paused = r.Bool() && S.Phase != Phase.Lobby;
                    if (!S.Paused)
                        foreach (var s in _seats) s.In.Reset();
                    _dirty = true;
                    break;
                case Msg.SkipPhase:
                    if (S.Phase == Phase.Voting || S.Phase == Phase.Rules || S.Phase == Phase.Results || S.Phase == Phase.Standings)
                        _phaseEnd = Math.Min(_phaseEnd, Clock + 20);
                    _dirty = true;
                    break;
            }
        }

        private void Broadcast(NetWriter w, bool reliable)
        {
            foreach (var p in S.Players)
                if (!p.Bot && _seats[p.Slot].Live) _link.Send(p.Slot, w, reliable);
        }

        private void Toast(string t)
        {
            _msg.Reset();
            _msg.Byte((byte)Msg.Toast);
            _msg.Str(t, 200);
            Broadcast(_msg, true);
        }

        /// <summary>Ereignisse des Minispiels gehen zuverlässig und in Reihenfolge raus.</summary>
        public void SendEvent(int slot, NetWriter w)
        {
            if (_muted || Game == null) return;
            FlushState(true);    // Zustand immer vor Ereignissen, die sich darauf beziehen
            _event.Reset();
            _event.Byte((byte)Msg.GameEvent);
            _event.Byte(S.GameInstance);
            _event.Append(w);

            if (slot < 0) Broadcast(_event, true);
            else if (_seats[slot].Live) _link.Send(slot, _event, true);
        }

        // ---------------------------------------------------------------- Ablauf

        private void SetPhase(Phase p, float seconds)
        {
            S.Phase = p;
            _phaseStart = Clock;
            SetPhaseTime(seconds);
            foreach (var x in S.Players) x.Ready = x.Bot;
            _dirty = true;
        }

        private void SetPhaseTime(float seconds)
        {
            S.PhaseMsTotal = (int)(seconds * 1000);
            _phaseEnd = seconds <= 0 ? int.MaxValue : Clock + (int)(seconds * Proto.TickRate);
            _dirty = true;
        }

        private float InPhase => (Clock - _phaseStart) * Proto.Dt;

        private void EnterLobby(bool cleanup)
        {
            S.Paused = false;
            S.OnlyBots = false;
            S.Speed = GameSpeed.Normal;
            S.Round = 0;
            S.Results.Clear();
            S.GameId = MinigameRegistry.LobbyId;
            S.VoteOptions[0] = S.VoteOptions[1] = S.VoteOptions[2] = 255;

            for (int i = S.Players.Count - 1; i >= 0; i--)
            {
                var p = S.Players[i];
                if (!p.Online) RemovePlayer(p.Slot);
                else
                {
                    p.Score = 0;
                    p.Wins = 0;
                }
            }
            SetPhase(Phase.Lobby, 0);
            foreach (var p in S.Players) p.Ready = p.Bot;
            CreateGame(MinigameRegistry.LobbyId);
            if (cleanup)
            {
                S.History.Clear();
                AdjustBots();
            }
        }

        private void StartSession()
        {
            S.History.Clear();
            S.Round = 0;
            foreach (var p in S.Players)
            {
                p.Score = 0;
                p.Wins = 0;
            }
            Array.Clear(_playCount, 0, _playCount.Length);
            _lastGame = -1;

            Log($"Partie startet: {S.OnlineCount} Spieler, {S.Settings.Rounds} Runden");
            StartVoting();
        }

        private void StartVoting()
        {
            S.Round++;
            Game = null;
            S.GameId = 255;
            S.Results.Clear();
            S.Votes = SessionState.NewVotes();
            PickOptions();
            SetPhase(Phase.Voting, S.Settings.VoteSeconds);
        }

        private void PickOptions()
        {
            var pool = new List<int>();
            for (int i = 0; i < MinigameRegistry.Count; i++)
                if ((S.Settings.GameMask & (1u << i)) != 0) pool.Add(i);
            if (pool.Count > 3) pool.Remove(_lastGame);    // das letzte Spiel pausiert, wenn genug Auswahl da ist
            _rng.Shuffle(pool);
            pool.Sort((a, b) => _playCount[a].CompareTo(_playCount[b]));
            // Selten Gespieltes zuerst, innerhalb gleicher Häufigkeit zufällig
            var groups = new List<int>();
            foreach (int c in pool)
                if (groups.Count < 3) groups.Add(c);
            _rng.Shuffle(groups);
            for (int i = 0; i < 3; i++) S.VoteOptions[i] = (byte)(i < groups.Count ? groups[i] : 255);
        }

        private void CloseVoting()
        {
            var count = new int[3];
            foreach (var p in S.Players)
                if (p.Online && S.Votes[p.Slot] >= 0) count[S.Votes[p.Slot]]++;
            int max = Math.Max(count[0], Math.Max(count[1], count[2]));
            var top = new List<int>();
            for (int i = 0; i < 3; i++)
                if (S.VoteOptions[i] != 255 && count[i] == max) top.Add(i);
            int win = S.VoteOptions[_rng.Pick(top)];
            S.GameId = (byte)win;
            _lastGame = win;
            _playCount[win]++;
            SetPhase(Phase.Reveal, 4.2f);
            Log($"Runde {S.Round}: {MinigameRegistry.Get(win).Name}");
        }

        private uint ActiveMask()
        {
            uint m = 0;
            foreach (var p in S.Players)
                if (p.Online) m |= 1u << p.Slot;
            return m;
        }

        private void CreateGame(byte id)
        {
            S.GameId = id;
            S.GameInstance++;
            S.GameSeed = (int)(_rng.NextUInt() & 0x7fffffff);
            S.GamePlayers = ActiveMask();

            Game = MinigameRegistry.Create(id);
            _muted = true;
            try
            {
                Game.Init(GameSetup.Make(id, S.GameInstance, S.GameSeed, S.GamePlayers), this);
            }
            finally
            {
                _muted = false;
            }
            foreach (var seat in _seats)
            {
                seat.In.Reset();
                seat.Bot = default;
            }
            _dirty = true;
            _sendFullAll = true;
        }

        /// <summary>Lobby-Spielplatz an die Spielerliste anpassen.</summary>
        private void SyncLobbyGame(int joined)
        {
            if (!(Game is LobbyGame lobby)) return;
            S.GamePlayers = ActiveMask();
            lobby.Setup = GameSetup.Make(MinigameRegistry.LobbyId, S.GameInstance, S.GameSeed, S.GamePlayers);
            if (joined >= 0 && lobby.Has(joined)) lobby.Drop(joined);
            _dirty = true;
        }

        public void Tick()
        {
            Clock++;
            if (S.HumanCount > 0) EmptySince = Clock;
            if (S.Phase == Phase.Lobby && Clock % 60 == 0)
                for (int i = S.Players.Count - 1; i >= 0; i--)
                {
                    var p = S.Players[i];
                    if (!p.Online && Clock - _seats[p.Slot].GoneSince > 25 * 60) RemovePlayer(p.Slot);
                }
            if (S.Paused)
            {
                _phaseEnd = _phaseEnd == int.MaxValue ? _phaseEnd : _phaseEnd + 1;
                _phaseStart++;
                FlushState(false);
                return;
            }
            TickPhase();
            TickGame();
            if (Clock % 120 == 0)
                foreach (var p in S.Players)
                    if (!p.Bot && p.Online)
                    {
                        ushort ms = (ushort)Mx.Clamp(_link.PingOf(p.Slot), 0, 9999);
                        if (Math.Abs(ms - p.Ping) > 2)
                        {
                            p.Ping = ms;
                            _dirty = true;
                        }
                    }
            FlushState(false);
        }

        private bool AllReady()
        {
            bool any = false;
            foreach (var p in S.Players)
                if (p.Online && !p.Bot)
                {
                    any = true;
                    if (!p.Ready) return false;
                }
            return any;
        }

        private void TickPhase()
        {
            bool over = Clock >= _phaseEnd;
            switch (S.Phase)
            {
                case Phase.Voting:
                    // Haben alle Menschen gewählt, geht es sofort weiter. Bots stimmen nicht ab.
                    if (InPhase > 2f && _phaseEnd > Clock + 90)
                    {
                        bool all = S.HumanCount > 0;
                        foreach (var p in S.Players)
                            if (!p.Bot && p.Online && S.Votes[p.Slot] < 0) all = false;
                        if (all)
                        {
                            _phaseEnd = Clock + 90;
                            _dirty = true;
                        }
                    }
                    if (over) CloseVoting();
                    break;
                case Phase.Reveal:
                    if (over)
                    {
                        CreateGame(S.GameId);
                        SetPhase(Phase.Rules, 22f);
                    }
                    break;
                case Phase.Rules:
                    if (AllReady() && InPhase > 1.5f && _phaseEnd > Clock + 45)
                    {
                        _phaseEnd = Clock + 45;
                        _dirty = true;
                    }
                    if (over) SetPhase(Phase.Countdown, 3f);
                    break;
                case Phase.Countdown: break;    // endet mit dem Spieltakt 0
                case Phase.Outro: if (over) ShowResults(); break;
                case Phase.Results:
                    if (AllReady() && InPhase > 3.5f) over = true;
                    if (over) SetPhase(Phase.Standings, 9f);
                    break;
                case Phase.Standings:
                    if (AllReady() && InPhase > 2.5f) over = true;
                    if (over)
                    {
                        if (S.Round >= S.Settings.Rounds)
                        {
                            Game = null;
                            S.GameId = 255;
                            SetPhase(Phase.Podium, 0);
                            Log("Finale");
                        }
                        else StartVoting();
                    }
                    break;
                case Phase.Podium: if (InPhase > 240f) EnterLobby(true); break;
            }
        }

        private void TickGame()
        {
            if (Game == null) return;
            if (_sendFullAll) SendFullToAll();
            WatchOnlyBots();
            if (S.Speed == GameSpeed.Skip)
            {
                SkipAhead();
                return;
            }
            for (int i = 0; i < S.Speed; i++)
            {
                StepGame();
                if (S.Speed > GameSpeed.Normal) WatchOnlyBots();    // sobald wieder jemand dran ist, zurück auf normales Tempo
            }
            int every = S.Phase == Phase.Playing || S.Phase == Phase.Lobby ? Game.SnapshotEvery : Proto.MaxSnapshotGap;
            if (S.Phase != Phase.Reveal && Clock % every == 0) SendSnapshots();
        }

        /// <summary>Ein Spieltakt: Countdown oder Simulation, danach prüfen, ob Schluss ist.</summary>
        private void StepGame()
        {
            bool live = S.Phase == Phase.Playing || S.Phase == Phase.Lobby;
            if (S.Phase == Phase.Countdown)
            {
                Game.Tick++;
                if (Game.Tick >= 0)
                {
                    SetPhase(Phase.Playing, 0);
                    Log("Los!");
                    live = true;
                }
            }
            else if (live) Game.Tick++;
            if (live)
            {
                try
                {
                    foreach (int s in Game.Setup.Slots) DriveInputs(s);
                    Game.ServerTick();
                }
                catch (Exception e)
                {
                    Log("FEHLER im Minispiel: " + e);
                    GameError = e;
                    S.Results.Clear();
                    SetPhase(Phase.Outro, 1f);
                }
                if (!Game.Endless && S.Phase == Phase.Playing && (Game.Finished || Game.Time > Game.HardLimit))
                {
                    SetPhase(Phase.Outro, 2.8f);
                    Log($"Fertig nach {Game.Time:0.0} s");
                }
            }
            else
                foreach (int s in Game.Setup.Slots)
                {
                    var seat = _seats[s];
                    seat.In.BeginTick();
                    int n = 0;
                    while (seat.In.Next(n, out _)) n++;
                    Game.Ack[s] = seat.In.LastSeq;
                }
        }

        private void SendFullToAll()
        {
            FlushState(true);
            _sendFullAll = false;
            foreach (var p in S.Players)
                if (_seats[p.Slot].Live) SendFull(p.Slot);
        }

        // ---------------------------------------------------------------- Vorspulen und Überspringen

        /// <summary>Hat im laufenden Spiel kein anwesender Mensch mehr etwas zu tun?</summary>
        private bool HumansDone(out bool othersBusy)
        {
            othersBusy = false;
            if (Game == null || Game.Endless || S.Phase != Phase.Playing) return false;
            foreach (int s in Game.Setup.Slots)
            {
                if (!Game.Busy(s)) continue;
                if (IsOnline(s)) return false;
                othersBusy = true;
            }
            return true;
        }

        /// <summary>
        /// Angeboten wird das Vorspulen, solange noch Bots spielen. Läuft es einmal, dann auch über die Pausen zwischen zwei
        /// Durchgängen hinweg – bis ein Mensch wieder an der Reihe oder das Spiel vorbei ist.
        /// </summary>
        private void WatchOnlyBots()
        {
            bool now = HumansDone(out bool others) && (others || S.Speed != GameSpeed.Normal);
            if (now == S.OnlyBots) return;
            S.OnlyBots = now;
            S.Speed = GameSpeed.Normal;
            _dirty = true;
        }

        private void ChangeSpeed(PlayerInfo who, byte speed)
        {
            if (!S.OnlyBots || S.Speed == GameSpeed.Skip || speed == S.Speed) return;
            if (speed != GameSpeed.Normal && speed != GameSpeed.Fast && speed != GameSpeed.Skip) return;
            S.Speed = speed;
            _dirty = true;
            if (S.HumanCount > 1 && speed != GameSpeed.Normal)
                Toast(who.Name + (speed == GameSpeed.Skip ? " überspringt den Rest." : " spult vor."));
        }

        /// <summary>
        /// Rechnet so lange weiter, bis das Spiel vorbei ist oder ein Mensch wieder an der Reihe ist – mit denselben Schritten wie
        /// sonst, nur ohne Übertragung. Höchstens 8 ms je Servertakt, damit andere Räume nicht stocken.
        /// </summary>
        private void SkipAhead()
        {
            long until = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 125;
            _muted = true;
            do StepGame();
            while (HumansDone(out _) && Stopwatch.GetTimestamp() < until);
            _muted = false;
            if (HumansDone(out _)) return;
            WatchOnlyBots();
            SendFullToAll();    // die Clients haben den Zwischenteil nicht gesehen
        }

        /// <summary>Letzter Fehler eines Minispiels (für Tests).</summary>
        public Exception GameError;

        private void DriveInputs(int s)
        {
            var seat = _seats[s];
            if (IsBot(s))
            {
                Game.BotThink(s, ref seat.Bot);
                Game.OnInput(s, seat.Bot);
                seat.Bot.Seq++;
                return;
            }
            seat.In.BeginTick();
            int n = 0;
            while (seat.In.Next(n, out var f))
            {
                Game.OnInput(s, f);
                n++;
            }
            if (n == 0 && (seat.In.Silent(out var idle) || !seat.Connected)) Game.OnInput(s, idle);
            Game.Ack[s] = seat.In.LastSeq;
        }

        private void SendSnapshots()
        {
            if (S.HumanCount == 0) return;
            _shared.Reset();
            Game.WriteSnapshot(_shared);
            foreach (var p in S.Players)
            {
                if (p.Bot || !_seats[p.Slot].Live) continue;
                _packet.Reset();
                _packet.Byte((byte)Msg.Snapshot);
                _packet.Byte(S.GameInstance);
                _packet.Int(Game.Tick);
                _packet.UShort(Game.Ack[p.Slot]);

                Game.WriteOwn(_packet, p.Slot);
                _packet.Append(_shared);
                _link.Send(p.Slot, _packet, false);
            }
        }

        private void SendFull(int slot)
        {
            if (Game == null || !_seats[slot].Connected) return;
            _event.Reset();
            _event.Byte((byte)Msg.GameFull);
            _event.Byte(S.GameInstance);
            _event.Int(Game.Tick);
            Game.WriteFull(_event, slot);
            _link.Send(slot, _event, true);
        }

        // ---------------------------------------------------------------- Punkte

        public static int PointsFor(int rank) => rank switch { 1 => 10, 2 => 7, 3 => 5, 4 => 4, 5 => 3, _ => rank <= 10 ? 2 : 1 };

        private void ShowResults()
        {
            var sheet = new ResultSheet();
            var rec = new RoundRecord { GameId = S.GameId };
            S.Results.Clear();

            if (GameError == null)
            {
                Game.CollectResults(sheet);
                var list = new List<ResultSheet.Entry>();
                foreach (int s in Game.Setup.Slots)
                {
                    if (S.Get(s) == null) continue;
                    if (sheet.BySlot[s] == null) sheet.Set(s, double.MinValue, "–");
                    list.Add(sheet.BySlot[s]);
                }
                list.Sort((a, b) => a.Key != b.Key ? b.Key.CompareTo(a.Key) : a.Slot.CompareTo(b.Slot));
                int rank = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    if (i == 0 || e.Key != list[i - 1].Key) rank = i + 1;
                    var p = S.Get(e.Slot);
                    bool here = p.Online;

                    var row = new ResultRow
                    {
                        Slot = (byte)e.Slot, Rank = (byte)rank, Points = (byte)(here ? PointsFor(rank) : 0),
                        Bonus = (byte)(here ? e.Bonus : 0),
                        Detail = here ? e.Detail : "Verbindung weg", BonusText = here ? e.BonusText : ""
                    };
                    S.Results.Add(row);
                    p.Score += row.Points + row.Bonus;
                    if (rank == 1 && here) p.Wins++;
                    rec.Points[e.Slot] = (byte)(row.Points + row.Bonus);
                }
            }
            GameError = null;
            S.History.Add(rec);
            SetPhase(Phase.Results, 13f);
        }

        // ---------------------------------------------------------------- Zustand verschicken

        private void WriteState()
        {
            S.PhaseMsLeft = _phaseEnd == int.MaxValue ? -1 : Math.Max(0, (int)((long)(_phaseEnd - Clock) * 1000 / Proto.TickRate));
            _state.Reset();
            _state.Byte((byte)Msg.State);
            S.Write(_state);
        }

        private int _lastFlush;

        private void FlushState(bool now)
        {
            if (!_dirty || (!now && Clock - _lastFlush < 3)) return;
            _dirty = false;
            _lastFlush = Clock;
            WriteState();
            Broadcast(_state, true);
        }

        /// <summary>Alle trennen, z. B. wenn der Host das Spiel beendet.</summary>
        public void Close(Reject why)
        {
            FlushState(true);
            foreach (var p in new List<PlayerInfo>(S.Players))
                if (!p.Bot && _seats[p.Slot].Connected)
                {
                    _seats[p.Slot].Connected = false;
                    _link.Disconnect(p.Slot, why);
                }
        }
    }
}
