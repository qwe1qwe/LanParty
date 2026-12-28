using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>Welche Tasten ein Minispiel benutzt – die Oberfläche zeigt sie in der Regelerklärung an.</summary>
    public struct ControlHint
    {
        public string Keys, Pad, Action;

        public ControlHint(string keys, string pad, string action)
        {
            Keys = keys;
            Pad = pad;
            Action = action;
        }
    }

    /// <summary>Steckbrief eines Minispiels für Voting, Regelerklärung und Ergebnisanzeige.</summary>
    public sealed class MinigameInfo
    {
        public byte Id;
        public string Key;    // technischer Name, z. B. "keksbruch"
        public string Name;
        public string Tagline;
        public string Perspective;    // "3D · Verfolger", "2D · Draufsicht" ...
        public string[] Rules;
        public ControlHint[] Controls;
        public string BonusRule;
        public int ColorA, ColorB;    // Farbverlauf für Karten und Titel
        public Func<Minigame> Create;
    }

    /// <summary>Alles, was Server und Clients brauchen, um dieselbe Partie aufzubauen.</summary>
    public sealed class GameSetup
    {
        public byte GameId, Instance;
        public int Seed;
        public uint Mask;
        public int[] Slots;    // teilnehmende Plätze, aufsteigend

        public int Count => Slots.Length;
        public bool Has(int slot) => slot >= 0 && slot < 32 && (Mask & (1u << slot)) != 0;
        public int IndexOf(int slot) => Array.IndexOf(Slots, slot);

        public static GameSetup Make(byte game, byte instance, int seed, uint mask)
        {
            var l = new List<int>();
            for (int i = 0; i < Proto.MaxPlayers; i++)
                if ((mask & (1u << i)) != 0) l.Add(i);
            return new GameSetup { GameId = game, Instance = instance, Seed = seed, Mask = mask, Slots = l.ToArray() };
        }
    }

    /// <summary>Was ein Minispiel vom Server braucht. Wird vom Raum bzw. in Tests implementiert.</summary>
    public interface IGameHost
    {
        void SendEvent(int slot, NetWriter w);    // slot -1 = an alle
        bool IsOnline(int slot);
        bool IsBot(int slot);
        int BotSkill { get; }
    }

    /// <summary>Ein Moment im Spiel, auf den die Darstellung mit Sound/Partikeln reagiert.</summary>
    public struct Cue
    {
        public int Type, Slot, Other;
        public V3 Pos;
        public float Value;
    }

    /// <summary>Ergebnis eines Spielers: höherer Schlüssel = besser, gleicher Schlüssel = geteilter Platz.</summary>
    public sealed class ResultSheet
    {
        public sealed class Entry
        {
            public int Slot;
            public double Key;
            public string Detail = "";
            public int Bonus;
            public string BonusText = "";
        }

        public readonly Entry[] BySlot = new Entry[Proto.MaxPlayers];

        public void Set(int slot, double key, string detail)
        {
            var e = BySlot[slot] ??= new Entry { Slot = slot };
            e.Key = key;
            e.Detail = detail;
        }

        public void Bonus(int slot, int points, string text)
        {
            var e = BySlot[slot];
            if (e == null || points <= 0) return;
            e.Bonus = Math.Min(e.Bonus + points, 3);
            e.BonusText = e.BonusText.Length == 0 ? text : e.BonusText + ", " + text;
        }

        /// <summary>Bonus für den oder die Spieler mit dem höchsten Wert; bei mehr als maxShare Gleichen gibt es nichts.</summary>
        public void BonusForMax(int[] slots, Func<int, float> value, float min, int points, string text, int maxShare = 2)
        {
            float best = float.MinValue;
            int n = 0;
            foreach (int s in slots)
            {
                float v = value(s);
                if (v > best)
                {
                    best = v;
                    n = 1;
                }
                else if (v == best) n++;
            }
            if (best < min || n > maxShare) return;
            foreach (int s in slots)
                if (value(s) == best) Bonus(s, points, text);
        }
    }

    /// <summary>
    /// Gemeinsame Basis aller Minispiele. Dieselbe Klasse läuft auf dem Server (rechnet und entscheidet) und auf jedem
    /// Client (empfängt den Zustand). Neue Spiele: ableiten, in <see cref="MinigameRegistry"/> eintragen, Ansicht schreiben.
    /// </summary>
    public abstract class Minigame
    {
        public GameSetup Setup;
        public Rng Rng;    // levelbildender Zufall: auf Server und Client identisch
        public Rng Dice;    // Zufall nur für den Server (Bots, Items ...)
        public IGameHost Host;    // nur auf dem Server gesetzt

        public bool IsServer => Host != null;

        public int LocalSlot = -1;    // nur Client: eigener Platz (-1 = Zuschauer)

        /// <summary>Spieltakt: negativ während des Countdowns, 0 = LOS.</summary>
        public int Tick = -Proto.CountdownTicks;

        public float Time => Tick * Proto.Dt;
        public bool Finished { get; protected set; }

        /// <summary>Zuletzt verarbeitete Eingabe je Spieler (für die Vorhersage auf dem Client).</summary>
        public readonly ushort[] Ack = new ushort[Proto.MaxPlayers];
        public readonly List<Cue> Cues = new List<Cue>();

        /// <summary>
        /// Alle wie viele Takte ein Snapshot verschickt wird (2 = 30 pro Sekunde), höchstens <see cref="Proto.MaxSnapshotGap"/>.
        /// Auch Spiele ohne eigene Daten brauchen Snapshots: Sie stellen die Uhr der Clients.
        /// </summary>
        public virtual int SnapshotEvery => 2;

        /// <summary>Spiel läuft endlos ohne Ergebnis (Lobby-Spielplatz).</summary>
        public virtual bool Endless => false;

        /// <summary>Nach dieser Zeit beendet der Server das Spiel in jedem Fall.</summary>
        public virtual float HardLimit => 180f;

        public void Init(GameSetup setup, IGameHost host)
        {
            Setup = setup;
            Host = host;
            Rng = new Rng(setup.Seed);
            Dice = new Rng(setup.Seed ^ 0x5bd1e995);

            Build();
            if (IsServer) ServerStart();
        }

        /// <summary>Level aufbauen – läuft auf Server und Client mit gleichem Startwert.</summary>
        protected abstract void Build();
        protected virtual void ServerStart() { }

        /// <summary>Ein Simulationsschritt, nur auf dem Server und nur nach dem Countdown.</summary>
        public abstract void ServerTick();

        /// <summary>Genau eine Eingabe eines Spielers (60 pro Sekunde).</summary>
        public virtual void OnInput(int slot, in InputFrame f) { }

        /// <summary>Zuverlässiger Einzelbefehl (Klick, Pinselstrich, Schlag ...).</summary>
        public virtual void OnCommand(int slot, NetReader r) { }
        public virtual void OnPlayerLeft(int slot) { }

        /// <summary>Bot-Entscheidung; f enthält die letzte Eingabe des Bots.</summary>
        public virtual void BotThink(int slot, ref InputFrame f) { }

        public virtual void WriteSnapshot(NetWriter w) { }
        public virtual void WriteOwn(NetWriter w, int slot) { }
        public virtual void ReadSnapshot(NetReader r, int tick) { }
        public virtual void ReadOwn(NetReader r, int tick, ushort ack) { }
        public virtual void OnEvent(int type, NetReader r) { }

        /// <summary>Zustand, der sonst nur über Ereignisse käme – für Nachzügler und Wiederverbinder.</summary>
        public virtual void WriteFull(NetWriter w, int slot) { }
        public virtual void ReadFull(NetReader r) { }

        public abstract void CollectResults(ResultSheet sheet);

        /// <summary>
        /// Hat dieser Spieler gerade noch etwas zu tun? Ausgeschiedene und Fertige nicht. Sind nur noch Bots beschäftigt,
        /// darf vorgespult oder übersprungen werden.
        /// </summary>
        public virtual bool Busy(int slot) => true;

        // ---- Helfer für abgeleitete Klassen ----
        private readonly NetWriter _ev = new NetWriter(256);

        protected NetWriter Ev(int type)
        {
            _ev.Reset();
            _ev.Byte(type);
            return _ev;
        }

        protected void Send(NetWriter w) => Host?.SendEvent(-1, w);
        protected void SendTo(int slot, NetWriter w) => Host?.SendEvent(slot, w);

        protected void Cue(int type, int slot = -1, V3 pos = default, float value = 0, int other = -1)
        {
            if (Cues.Count < 400)
                Cues.Add(new Cue { Type = type, Slot = slot, Pos = pos, Value = value, Other = other });
        }

        protected void Finish() => Finished = true;

        /// <summary>Läuft ein Effekt mit Endtakt t noch? (0 = nie gestartet; wichtig, weil der Takt im Countdown negativ ist)</summary>
        protected bool Lasts(int t) => t > 0 && t > Tick;
        public bool Has(int slot) => Setup.Has(slot);

        protected static string Secs(float s) => s >= 60 ? $"{(int)(s / 60)}:{s % 60:00.0}".Replace('.', ',') : $"{s:0.0} s".Replace('.', ',');
        protected static string N(int n, string one, string many) => n == 1 ? "1 " + one : n + " " + many;
    }

    /// <summary>
    /// Verzeichnis aller Minispiele. Die Reihenfolge bestimmt die Id im Netzwerk – neue Spiele hinten anhängen.
    /// </summary>
    public static partial class MinigameRegistry
    {
        private static MinigameInfo[] _all;

        public static MinigameInfo[] All
        {
            get
            {
                if (_all != null) return _all;
                var l = Entries();
                for (int i = 0; i < l.Length; i++) l[i].Id = (byte)i;
                return _all = l;
            }
        }

        public static int Count => All.Length;
        public static MinigameInfo Get(int id) => id >= 0 && id < All.Length ? All[id] : null;

        /// <summary>Id des Lobby-Spielplatzes – kein Minispiel, nutzt aber dieselbe Technik.</summary>
        public const byte LobbyId = 250;

        public static Minigame Create(byte id) => id == LobbyId ? new LobbyGame() : Get(id)?.Create();
    }
}
