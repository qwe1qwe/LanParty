using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using LanParty.Core;
using LanParty.Net;

namespace LanParty.Server
{
    /// <summary>
    /// Dedicated Server ohne Unity. Er benutzt exakt denselben Code wie der Host im Spiel.
    /// Einstellungen kommen von der Kommandozeile oder aus Umgebungsvariablen (für Docker).
    /// </summary>
    internal static class Program
    {
        private static readonly ManualResetEventSlim Done = new ManualResetEventSlim();

        private static int Main(string[] args)
        {
            if (Array.Exists(args, a => a == "-h" || a == "--help" || a == "/?"))
            {
                Help();
                return 0;
            }
            if (!TryRead(args, out var config, out int webPort, out string webRoot, out string problem))
            {
                Console.Error.WriteLine(problem);
                Console.Error.WriteLine("Hilfe: --help");
                return 2;
            }

            var server = new ServerHost(config);
            if (!server.Start())
            {
                Console.Error.WriteLine(server.Error);
                return 1;
            }
            WebHost web = null;
            if (webPort > 0)
                try
                {
                    web = WebHost.Start(server, webPort, webRoot, Log);
                }
                catch (Exception e)
                {
                    Console.Error.WriteLine($"Webserver startet nicht: {e.Message}");
                    server.Stop(Reject.ServerClosing);
                    return 1;
                }
            Log("Räume entstehen, sobald jemand im Spiel unter „Beitreten“ diesen Server auswählt.");

            using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Quit);
            using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Quit);
            if (!Console.IsInputRedirected) new Thread(() => ReadCommands(server)) { IsBackground = true }.Start();

            Done.Wait();
            Log("Server wird beendet …");
            server.Stop(Reject.ServerClosing);
            web?.Dispose();
            return 0;
        }

        private static void Quit(PosixSignalContext context)
        {
            context.Cancel = true;    // geordnet beenden statt sofort sterben
            Done.Set();
        }

        private static void ReadCommands(ServerHost server)
        {
            Console.WriteLine("Befehle: status, stop");
            while (Console.ReadLine() is { } line)
                switch (line.Trim().ToLowerInvariant())
                {
                    case "": break;
                    case "status": Console.WriteLine(server.Status()); break;
                    case "stop": case "exit": case "quit": Done.Set(); return;
                    default: Console.WriteLine("Befehle: status, stop"); break;
                }
        }

        private static bool TryRead(string[] args, out ServerConfig config, out int webPort, out string webRoot, out string problem)
        {
            config = null;
            webPort = 0;
            webRoot = Env("LANPARTY_WEB_ROOT", System.IO.Path.Combine(AppContext.BaseDirectory, "web"));
            string web = Env("LANPARTY_WEB_PORT", "0");
            string port = Env("LANPARTY_PORT", Proto.DefaultPort.ToString(CultureInfo.InvariantCulture));
            string rooms = Env("LANPARTY_ROOMS", "4");
            string name = Env("LANPARTY_NAME", Environment.MachineName);
            string publicIp = Env("LANPARTY_PUBLIC_IP", "");

            for (int i = 0; i < args.Length; i++)
            {
                if (i + 1 >= args.Length)
                {
                    problem = $"Zu {args[i]} fehlt ein Wert oder die Option ist unbekannt.";
                    return false;
                }
                switch (args[i])
                {
                    case "--port": port = args[++i]; break;
                    case "--rooms": rooms = args[++i]; break;
                    case "--name": name = args[++i]; break;
                    case "--public-ip": publicIp = args[++i]; break;
                    case "--web-port": web = args[++i]; break;
                    case "--web-root": webRoot = args[++i]; break;
                    default: problem = "Unbekannte Option: " + args[i]; return false;
                }
            }

            if (!int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out int portNumber) || portNumber < 1 || portNumber > 65535)
            {
                problem = $"Ungültiger Port: {port}";
                return false;
            }
            if (!int.TryParse(web, NumberStyles.None, CultureInfo.InvariantCulture, out webPort) || webPort > 65535)
            {
                problem = $"Ungültiger Web-Port: {web}";
                return false;
            }
            if (!int.TryParse(rooms, NumberStyles.None, CultureInfo.InvariantCulture, out int roomCount) || roomCount < 1 || roomCount > 8)
            {
                problem = $"Räume: 1 bis 8, nicht {rooms}";
                return false;
            }
            uint ip = RoomCode.ParseIp(publicIp);
            if (publicIp.Length > 0 && ip == 0)
            {
                problem = $"Keine gültige IPv4-Adresse: {publicIp}";
                return false;
            }

            problem = null;
            config = new ServerConfig
            {
                Dedicated = true,
                ExactPort = true,
                Port = portNumber,
                MaxRooms = roomCount,
                Name = name,
                PublicIp = ip,
                Log = Log
            };
            return true;
        }

        private static string Env(string key, string fallback)
        {
            string value = Environment.GetEnvironmentVariable(key);
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        }

        private static void Log(string message) => Console.WriteLine($"{DateTime.Now:HH:mm:ss} {message}");

        private static void Help()
        {
            Console.WriteLine($@"LAN PARTY – Dedicated Server

  --port <Zahl>        UDP-Port, Standard {Proto.DefaultPort}      (LANPARTY_PORT)
  --rooms <1-8>        gleichzeitige Räume, Standard 4   (LANPARTY_ROOMS)
  --name <Text>        Name in der Serversuche           (LANPARTY_NAME)
  --public-ip <IPv4>   Adresse, die im Raumcode steht    (LANPARTY_PUBLIC_IP)
                       Nur nötig, wenn der Server seine LAN-Adresse nicht selbst
                       kennt, z. B. in Docker ohne Host-Netzwerk.
  --web-port <Zahl>    Browserversion auf diesem TCP-Port, 0 = aus   (LANPARTY_WEB_PORT)
  --web-root <Ordner>  Ordner mit dem WebGL-Build, Standard web      (LANPARTY_WEB_ROOT)

Damit das Spiel den Server von allein findet, muss der Port zwischen {Proto.DefaultPort} und {Proto.DefaultPort + Proto.PortRange - 1} liegen.
Andere Ports gehen auch, dann aber nur über Raumcode oder IP:Port.");
        }
    }
}
