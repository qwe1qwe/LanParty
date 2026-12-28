using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Vom Host einstellbare Regeln einer Partie.</summary>
    public sealed class RoomSettings
    {
        public static readonly int[] RoundChoices = { 3, 5, 10, 15, 20 };
        public byte Rounds = 5;
        public byte Bots;
        public byte BotSkill = 1;    // 0 = Schlafmütze, 1 = Normal, 2 = Zockt seit 3 Tagen
        public byte VoteSeconds = 15;
        public bool Locked;
        public uint GameMask = 0xFFFFFFFF;    // welche Minispiele zur Wahl stehen
        public string RoomName = "LAN-Party";

        public void Write(NetWriter w)
        {
            w.Byte(Rounds);
            w.Byte(Bots);
            w.Byte(BotSkill);
            w.Byte(VoteSeconds);
            w.Bool(Locked);
            w.UInt(GameMask);
            w.Str(RoomName, 48);
        }

        public static RoomSettings Read(NetReader r)
        {
            var s = new RoomSettings
            {
                Rounds = r.Byte(), Bots = r.Byte(), BotSkill = r.Byte(), VoteSeconds = r.Byte(), Locked = r.Bool(),
                GameMask = r.UInt(),
                RoomName = r.Str(48)
            };
            s.Sanitize();
            return s;
        }

        public void Sanitize()
        {
            Rounds = (byte)Mx.Clamp((int)Rounds, 1, 50);
            Bots = (byte)Mx.Clamp((int)Bots, 0, Proto.MaxPlayers - 1);
            BotSkill = (byte)Mx.Clamp((int)BotSkill, 0, 2);
            VoteSeconds = (byte)Mx.Clamp((int)VoteSeconds, 5, 60);
            uint all = MinigameRegistry.Count >= 32 ? uint.MaxValue : (1u << MinigameRegistry.Count) - 1u;    // mehr als 32 Spiele passen nicht in die Maske
            GameMask &= all;
            if (GameMask == 0) GameMask = all;
            RoomName = Names.Clean(RoomName, 24, "LAN-Party");
        }
    }

    public sealed class PlayerInfo
    {
        public byte Slot;
        public ushort Id;
        public string Name = "";
        public Avatar Avatar;
        public bool Bot, Online, Leader, Ready;
        public ushort Ping;
        public int Score;
        public byte Wins;
        public ulong TokenHash;

        /// <summary>Vom Server gesehene IP – wird nur für die Host-Übernahme gebraucht.</summary>
        public uint Address;

        public void Write(NetWriter w)
        {
            w.Byte(Slot);
            w.UShort(Id);
            w.Str(Name, 64);
            Avatar.Write(w);

            w.Byte((Bot ? 1 : 0) | (Online ? 2 : 0) | (Leader ? 4 : 0) | (Ready ? 8 : 0));
            w.UShort(Ping);
            w.Int(Score);
            w.Byte(Wins);
            w.ULong(TokenHash);
            w.UInt(Address);
        }

        public static PlayerInfo Read(NetReader r)
        {
            var p = new PlayerInfo { Slot = r.Byte(), Id = r.UShort(), Name = r.Str(64), Avatar = Avatar.Read(r) };
            if (p.Slot >= Proto.MaxPlayers) throw new ProtocolException("Ungültiger Platz");
            int f = r.Byte();
            p.Bot = (f & 1) != 0;
            p.Online = (f & 2) != 0;
            p.Leader = (f & 4) != 0;
            p.Ready = (f & 8) != 0;

            p.Ping = r.UShort();
            p.Score = r.Int();
            p.Wins = r.Byte();
            p.TokenHash = r.ULong();
            p.Address = r.UInt();

            return p;
        }
    }

    /// <summary>Ergebniszeile eines Spielers nach einem Minispiel.</summary>
    public sealed class ResultRow
    {
        public byte Slot, Rank, Points, Bonus;
        public string Detail = "", BonusText = "";

        public void Write(NetWriter w)
        {
            w.Byte(Slot);
            w.Byte(Rank);
            w.Byte(Points);
            w.Byte(Bonus);
            w.Str(Detail, 64);
            w.Str(BonusText, 64);
        }

        public static ResultRow Read(NetReader r) => new ResultRow
            {
                Slot = r.Byte(), Rank = r.Byte(), Points = r.Byte(), Bonus = r.Byte(), Detail = r.Str(64), BonusText = r.Str(64)
            };
    }

    /// <summary>Punkte einer gespielten Runde (für Rangliste und Finale).</summary>
    public sealed class RoundRecord
    {
        public byte GameId;
        public byte[] Points = new byte[Proto.MaxPlayers];

        public void Write(NetWriter w)
        {
            w.Byte(GameId);
            w.Bytes(Points, 0, Points.Length);
        }

        public static RoundRecord Read(NetReader r) => new RoundRecord { GameId = r.Byte(), Points = r.Bytes(Proto.MaxPlayers) };
    }

    /// <summary>
    /// Kompletter Zustand eines Raums. Der Server schickt ihn nach jeder Änderung vollständig – dadurch kann kein Client
    /// durch verlorene Teiländerungen aus dem Tritt geraten, und Wiederverbinden ist kein Sonderfall.
    /// </summary>
    public sealed class SessionState
    {
        public string RoomCode = "";

        /// <summary>Code für den Beitritt übers Internet (Unity Relay); leer, wenn der Raum nur im LAN erreichbar ist.</summary>
        public string OnlineCode = "";
        public bool Dedicated;

        /// <summary>Bleibt bei einer Host-Übernahme gleich – daran erkennen Clients ihre Partie wieder.</summary>
        public uint SessionKey;

        /// <summary>Platz des Spielers, auf dessen Rechner der Raum läuft; -1 beim Dedicated Server.</summary>
        public sbyte HostSlot = -1;
        public RoomSettings Settings = new RoomSettings();
        public Phase Phase;
        public bool Paused;

        /// <summary>Im laufenden Spiel sind nur noch Bots beschäftigt: Vorspulen und Überspringen sind erlaubt.</summary>
        public bool OnlyBots;
        public byte Speed = GameSpeed.Normal;
        public int PhaseMsLeft, PhaseMsTotal;
        public byte Round;
        public byte[] VoteOptions = { 255, 255, 255 };
        public sbyte[] Votes = NewVotes();
        public byte GameId = 255;
        public byte GameInstance;
        public int GameSeed;
        public uint GamePlayers;    // Bitmaske der Teilnehmer der laufenden Runde
        public readonly List<PlayerInfo> Players = new List<PlayerInfo>();
        public readonly List<ResultRow> Results = new List<ResultRow>();
        public readonly List<RoundRecord> History = new List<RoundRecord>();

        public static sbyte[] NewVotes()
        {
            var v = new sbyte[Proto.MaxPlayers];
            for (int i = 0; i < v.Length; i++) v[i] = -1;
            return v;
        }

        public PlayerInfo Get(int slot)
        {
            foreach (var p in Players)
                if (p.Slot == slot) return p;
            return null;
        }

        public PlayerInfo Leader
        {
            get
            {
                foreach (var p in Players)
                    if (p.Leader) return p;
                return null;
            }
        }

        public int OnlineCount
        {
            get
            {
                int n = 0;
                foreach (var p in Players)
                    if (p.Online || p.Bot) n++;
                return n;
            }
        }

        public int HumanCount
        {
            get
            {
                int n = 0;
                foreach (var p in Players)
                    if (p.Online && !p.Bot) n++;
                return n;
            }
        }

        public bool InGame => Phase >= Phase.Countdown && Phase <= Phase.Outro;

        public void Write(NetWriter w)
        {
            w.Str(RoomCode, 16);
            w.Str(OnlineCode, 16);
            w.Bool(Dedicated);
            w.UInt(SessionKey);
            w.SByte(HostSlot);
            Settings.Write(w);

            w.Byte((byte)Phase);
            w.Bool(Paused);
            w.Bool(OnlyBots);
            w.Byte(Speed);
            w.Int(PhaseMsLeft);
            w.Int(PhaseMsTotal);
            w.Byte(Round);

            for (int i = 0; i < 3; i++) w.Byte(VoteOptions[i]);
            w.Byte(GameId);
            w.Byte(GameInstance);
            w.Int(GameSeed);
            w.UInt(GamePlayers);

            w.Byte(Players.Count);
            foreach (var p in Players)
            {
                p.Write(w);
                w.SByte(Votes[p.Slot]);
            }
            w.Byte(Results.Count);
            foreach (var x in Results) x.Write(w);
            w.Byte(History.Count);
            foreach (var h in History) h.Write(w);
        }

        public static SessionState Read(NetReader r)
        {
            var s = new SessionState
            {
                RoomCode = r.Str(16), OnlineCode = r.Str(16), Dedicated = r.Bool(), SessionKey = r.UInt(), HostSlot = r.SByte(),
                Settings = RoomSettings.Read(r),
                Phase = (Phase)r.Byte(), Paused = r.Bool(), OnlyBots = r.Bool(), Speed = r.Byte(), PhaseMsLeft = r.Int(),
                PhaseMsTotal = r.Int(),
                Round = r.Byte()
            };
            for (int i = 0; i < 3; i++) s.VoteOptions[i] = r.Byte();
            s.GameId = r.Byte();
            s.GameInstance = r.Byte();
            s.GameSeed = r.Int();
            s.GamePlayers = r.UInt();

            int n = r.Byte();
            if (n > Proto.MaxPlayers) throw new ProtocolException("Zu viele Spieler");
            for (int i = 0; i < n; i++)
            {
                var p = PlayerInfo.Read(r);
                s.Players.Add(p);
                s.Votes[p.Slot] = r.SByte();
            }
            n = r.Byte();
            for (int i = 0; i < n; i++) s.Results.Add(ResultRow.Read(r));
            n = r.Byte();
            for (int i = 0; i < n; i++) s.History.Add(RoundRecord.Read(r));
            return s;
        }

        public SessionState Clone()
        {
            var w = new NetWriter(4096);
            Write(w);
            return Read(new NetReader(w.Data, 0, w.Length));
        }

        /// <summary>Spieler nach Punkten sortiert (Gleichstand: mehr Rundensiege, dann Beitrittsreihenfolge).</summary>
        public List<PlayerInfo> Ranking()
        {
            var l = new List<PlayerInfo>(Players);
            l.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Wins != b.Wins ? b.Wins.CompareTo(a.Wins) : a.Id.CompareTo(b.Id));
            return l;
        }
    }

    public static class Names
    {
        /// <summary>Entfernt Steuerzeichen und begrenzt die Länge.</summary>
        public static string Clean(string s, int max, string fallback)
        {
            if (string.IsNullOrEmpty(s)) return fallback;
            var sb = new System.Text.StringBuilder();
            foreach (char c in s)
            {
                if (char.IsControl(c) || char.IsSurrogate(c)) continue;
                if (sb.Length >= max) break;
                sb.Append(c);
            }
            string t = sb.ToString().Trim();
            return t.Length == 0 ? fallback : t;
        }

        public static readonly string[] BotNames =
        {
            "Bot Brezel", "Bot Knödel", "Bot Radler", "Bot Kabel", "Bot Lüfter", "Bot Toast", "Bot Gurke", "Bot Senf",
            "Bot Pixel", "Bot Krümel", "Bot Nacho", "Bot Socke", "Bot Muffin", "Bot Waffel", "Bot Käse", "Bot Turbo",
            "Bot Döner", "Bot Spätzle", "Bot Joystick", "Bot Popcorn", "Bot Banane", "Bot Zocki", "Bot Möhre", "Bot Kuddel",
            "Bot Salami", "Bot Pudding", "Bot Flauschi", "Bot Ping", "Bot Pong", "Bot Keks", "Bot Zwiebel", "Bot Wurst"
        };
    }
}
