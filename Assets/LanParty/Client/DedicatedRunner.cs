using System;
using LanParty.Core;
using LanParty.Net;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>
    /// Dedicated Server direkt aus der Spiel-EXE: LanParty.exe -batchmode -nographics -dedicated [-port 27750] [-rooms 4] [-servername "Mein Server"]
    /// Es läuft dieselbe Serverklasse wie beim Hosten und wie im .NET-Server.
    /// </summary>
    public sealed class DedicatedRunner : MonoBehaviour
    {
        private ServerHost _server;

        public static bool Wanted(string[] args) => Array.IndexOf(args, "-dedicated") >= 0;

        public static void Create()
        {
            var go = new GameObject("Dedicated Server");
            DontDestroyOnLoad(go);
            go.AddComponent<DedicatedRunner>();
        }

        private void Awake()
        {
            var a = Environment.GetCommandLineArgs();
            string Get(string k, string d)
            {
                int i = Array.IndexOf(a, k);
                return i >= 0 && i + 1 < a.Length ? a[i + 1] : d;
            }

            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.targetFrameRate = 10;
            QualitySettings.vSyncCount = 0;
            AudioListener.volume = 0;
            int.TryParse(Get("-port", Proto.DefaultPort.ToString()), out int port);
            int.TryParse(Get("-rooms", "4"), out int rooms);

            _server = new ServerHost(new ServerConfig
            {
                Dedicated = true, Port = port, ExactPort = true, MaxRooms = Mathf.Clamp(rooms, 1, 8),
                Name = Get("-servername", Environment.MachineName), PublicIp = RoomCode.ParseIp(Get("-publicip", "")),
                Log = Log
            });
            ServerConsole.Open(() => _server.Stop(Reject.ServerClosing));
            if (!_server.Start())
            {
                Log(_server.Error);
                Application.Quit(1);
                return;
            }
            Log("Räume entstehen, sobald jemand im Spiel unter „Beitreten“ diesen Server auswählt.");
        }

        /// <summary>Befehle eines Launchers wie PlayBunch, dieselben wie beim .NET-Server.</summary>
        private void Update()
        {
            while (ServerConsole.ReadCommand() is { } command)
                switch (command.ToLowerInvariant())
                {
                    case "": break;
                    case "status": ServerConsole.Write(_server.Status()); break;
                    case "stop": case "exit": case "quit": Log("Server wird beendet …"); Application.Quit(); return;
                    default: ServerConsole.Write("Befehle: status, stop"); break;
                }
        }

        private static void Log(string message)
        {
            string line = DateTime.Now.ToString("HH:mm:ss ") + message;
            ServerConsole.Write(line);
            Debug.Log(line);
        }

        private void OnApplicationQuit() => _server?.Stop(Reject.ServerClosing);
    }
}
