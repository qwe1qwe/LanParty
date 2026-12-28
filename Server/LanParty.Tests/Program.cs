using System;

namespace LanParty.Tests
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string what = args.Length > 0 ? args[0] : "all";
            bool ok = true;
            if (what == "all" || what == "basics")
            {
                Console.WriteLine("== Grundlagen");
                ok &= SimTests.Basics();
            }
            if (what == "all" || what == "games")
            {
                Console.WriteLine("== Minispiele mit Bots (ohne Netzwerk)");
                ok &= SimTests.Games(args.Length > 1 ? args[1] : null);
            }
            if (what == "all" || what == "links")
            {
                Console.WriteLine("== Netzwerk: LAN, Relay-Strom und direkter Draht gemischt");
                ok &= LinkTests.Mixed();
            }
            if (what == "web")
            {
                Console.WriteLine("== Browserzugang eines laufenden Servers");
                ok &= LinkTests.Web(args[1], args.Length > 2 ? int.Parse(args[2]) : 6);
            }
            if (what == "all" || what == "special")
            {
                Console.WriteLine("== Netzwerk: Sonderfälle");
                ok &= NetTests.Special();
            }
            if (what == "all" || what == "bots")
            {
                Console.WriteLine("== Netzwerk: nur noch Bots");
                ok &= NetTests.OnlyBots(args.Length > 1 ? args[1] : null);
            }
            if (what == "all" || what == "net")
            {
                Console.WriteLine("== Netzwerk: ganze Partien");
                int n = args.Length > 1 ? int.Parse(args[1]) : 32, r = args.Length > 2 ? int.Parse(args[2]) : 3;
                uint mask = args.Length > 3 ? Convert.ToUInt32(args[3], 16) : 0xFFFFFFFF;
                ok &= NetTests.FullSession(n, r, mask, 60 + r * 170);
            }
            Console.WriteLine(ok ? "ALLES OK" : "ES GIBT FEHLER");
            return ok ? 0 : 1;
        }
    }
}
