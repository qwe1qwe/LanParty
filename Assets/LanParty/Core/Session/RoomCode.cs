using System.Text;

namespace LanParty.Core
{
    /// <summary>
    /// Raumcode ohne Server im Internet: Der Code enthält die LAN-Adresse des Hosts, den Port und die Raumnummer in
    /// verwürfelter Form plus Prüfsumme. Er funktioniert damit auch dort, wo Rundrufe (Broadcasts) blockiert sind.
    /// 192.168.x.x ergibt 5 Zeichen, 172.16–31.x.x 6, 10.x.x.x 7, alles andere 9.
    /// </summary>
    public static class RoomCode
    {
        private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";    // ohne I, O, 0, 1

        public static string Encode(uint ip, int port, int room)
        {
            int p = port - Proto.DefaultPort;
            if (p < 0 || p >= Proto.PortRange || room < 0 || room > 7) return "";

            ulong host;
            int bits;
            int len;
            uint kind;

            if (ip >> 16 == 0xC0A8)
            {
                host = ip & 0xFFFF;
                bits = 16;
                len = 5;
                kind = 0;
            }
            else if (ip >> 20 == 0xAC1)
            {
                host = ip & 0xFFFFF;
                bits = 20;
                len = 6;
                kind = 1;
            }
            else if (ip >> 24 == 10)
            {
                host = ip & 0xFFFFFF;
                bits = 24;
                len = 7;
                kind = 2;
            }
            else
            {
                host = ip;
                bits = 32;
                len = 9;
                kind = 3;
            }
            ulong v = (host << 6) | (uint)(p << 3) | (uint)room;
            int payload = bits + 6, total = len * 5;
            ulong check = Check(v, kind) & ((1ul << (total - payload)) - 1);
            v = Mix((check << payload) | v, total);
            var sb = new StringBuilder();
            for (int i = len - 1; i >= 0; i--) sb.Append(Alphabet[(int)((v >> (i * 5)) & 31)]);
            return sb.ToString();
        }

        public static bool TryDecode(string code, out uint ip, out int port, out int room)
        {
            ip = 0;
            port = 0;
            room = 0;
            code = Normalize(code);
            int len = code.Length;
            int bits;
            uint kind;
            uint prefix;

            switch (len)
            {
                case 5:
                    bits = 16;
                    kind = 0;
                    prefix = 0xC0A80000;
                    break;
                case 6:
                    bits = 20;
                    kind = 1;
                    prefix = 0xAC100000;
                    break;
                case 7:
                    bits = 24;
                    kind = 2;
                    prefix = 0x0A000000;
                    break;
                case 9:
                    bits = 32;
                    kind = 3;
                    prefix = 0;
                    break;
                default: return false;
            }
            ulong v = 0;
            foreach (char c in code)
            {
                int k = Alphabet.IndexOf(c);
                if (k < 0) return false;
                v = (v << 5) | (uint)k;
            }

            int payload = bits + 6, total = len * 5;
            v = Unmix(v, total);
            ulong data = v & ((1ul << payload) - 1);

            if (v >> payload != (Check(data, kind) & ((1ul << (total - payload)) - 1))) return false;
            room = (int)(data & 7);
            port = Proto.DefaultPort + (int)((data >> 3) & 7);
            ip = prefix | (uint)(data >> 6);
            return true;
        }

        // ---------------------------------------------------------------- Online (Unity Relay)

        /// <summary>Kennung vor Relay-Codes. Mit ihr sind sie acht Zeichen lang und mit keinem LAN-Code zu verwechseln.</summary>
        private const string OnlinePrefix = "WW";

        public static string FromRelay(string relayCode) => OnlinePrefix + Normalize(relayCode);

        /// <summary>Ist das ein Online-Code? Ohne die Kennung wird er auch erkannt, solange er kein gültiger LAN-Code ist.</summary>
        public static bool TryRelay(string code, out string relayCode)
        {
            relayCode = Normalize(code);
            if (relayCode.Length == 8 && relayCode.StartsWith(OnlinePrefix, System.StringComparison.Ordinal))
            {
                relayCode = relayCode.Substring(2);
                return true;
            }
            return relayCode.Length == 6 && !TryDecode(relayCode, out _, out _, out _);
        }

        /// <summary>Großschreibung, Leerzeichen/Bindestriche raus, leicht verwechselbare Zeichen ersetzen.</summary>
        public static string Normalize(string s)
        {
            var sb = new StringBuilder();
            if (s == null) return "";
            foreach (char raw in s.ToUpperInvariant())
            {
                char c = raw == '0' ? 'O' : raw == '1' ? 'I' : raw;
                if (c == 'O') c = 'Q';
                if (c == 'I') c = 'L';
                if (Alphabet.IndexOf(c) >= 0) sb.Append(c);
            }
            return sb.ToString();
        }

        private static ulong Check(ulong v, uint kind)
        {
            ulong h = v * 0x9E3779B97F4A7C15ul + kind * 0x632BE5ABul + 0x51;
            h ^= h >> 29;
            h *= 0xBF58476D1CE4E5B9ul;
            return h ^ (h >> 32);
        }

        // Umkehrbare Verwürfelung auf 'bits' Bit, damit benachbarte IPs ganz verschieden aussehen.
        private static ulong Mix(ulong v, int bits)
        {
            ulong m = (1ul << bits) - 1;
            int s = bits / 2;
            v = (v * 0xD1342543DE82EF95ul + 0x2545F491ul) & m;
            v ^= v >> s;
            v = (v * 0xD1342543DE82EF95ul + 0x5DEECE66ul) & m;
            return v ^ (v >> s);
        }

        private static ulong Unmix(ulong v, int bits)
        {
            ulong m = (1ul << bits) - 1;
            int s = bits / 2;
            ulong inv = Inverse(0xD1342543DE82EF95ul);

            v = UnShift(v, s, bits);
            v = ((v - 0x5DEECE66ul) * inv) & m;
            v = UnShift(v, s, bits);
            return ((v - 0x2545F491ul) * inv) & m;
        }

        private static ulong UnShift(ulong v, int s, int bits)
        {
            ulong r = v;
            for (int i = s; i < bits; i += s) r = v ^ (r >> s);
            return r & ((1ul << bits) - 1);
        }

        private static ulong Inverse(ulong a)
        {
            ulong x = a;
            for (int i = 0; i < 6; i++) x *= 2 - a * x;
            return x;
        }

        public static uint ParseIp(string s)
        {
            var p = (s ?? "").Split('.');
            if (p.Length != 4) return 0;
            uint v = 0;

            foreach (var x in p)
            {
                if (!byte.TryParse(x, out byte b)) return 0;
                v = (v << 8) | b;
            }
            return v;
        }

        public static string IpText(uint ip) => $"{ip >> 24}.{(ip >> 16) & 255}.{(ip >> 8) & 255}.{ip & 255}";
    }
}
