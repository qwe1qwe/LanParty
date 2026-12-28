using System;
using System.Collections.Generic;
using System.Net;
using LanParty.Core;

namespace LanParty.Net
{
    /// <summary>Ein gefundener Raum (oder ein leerer Dedicated Server mit freiem Platz).</summary>
    public sealed class FoundRoom
    {
        /// <summary>null: ein Raum auf dem Server, von dem die Browserversion geladen wurde.</summary>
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

        internal const byte Answer = 2;

        /// <summary>Liest die Selbstauskunft eines Servers (<see cref="ServerHost.Describe"/>).</summary>
        public static List<FoundRoom> ReadAll(NetReader r, out uint nonce)
        {
            var list = new List<FoundRoom>();
            nonce = 0;
            if (r.Str(16) != Proto.AppId || r.Byte() != Answer) return list;
            nonce = r.UInt();
            int version = r.Int();
            string server = r.Str(48);
            bool ded = r.Bool();
            int free = r.Byte();
            int n = r.Byte();
            if (n > 8) return list;

            for (int i = 0; i < n; i++)
                list.Add(new FoundRoom
                {
                    Server = server, Dedicated = ded, Version = version, Index = r.Byte(), Code = r.Str(16), Name = r.Str(48),
                    Humans = r.Byte(), Bots = r.Byte(), Phase = (Phase)r.Byte(), Round = r.Byte(), Rounds = r.Byte(),
                    Locked = r.Bool(), SessionKey = r.UInt(), Leader = r.Str(64)
                });
            if (ded && free > 0)
                list.Add(new FoundRoom { Server = server, Dedicated = true, CanCreate = true, Version = version, Index = 255, Name = server });
            return list;
        }
    }

    /// <summary>Liste offener Räume: per Rundruf im LAN oder im Browser vom eigenen Webserver.</summary>
    public abstract class RoomSearch : IDisposable
    {
        public readonly List<FoundRoom> Rooms = new List<FoundRoom>();

        public abstract void Poll();
        public abstract void Dispose();
    }
}
