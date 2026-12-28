using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using LanParty.Core;
using LanParty.Net;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>
    /// Selbsttest der fertigen EXE: LanParty.exe -selftest "C:\Temp\Test" [-bots 31] [-only keksbruch,lava]
    /// Läuft durch Menüs und alle Minispiele, legt Bildschirmfotos ab, misst Bildraten und schreibt bericht.txt.
    /// </summary>
    public sealed class SelfTest : MonoBehaviour
    {
        private readonly StringBuilder _log = new StringBuilder();
        private string _dir;
        private string _only;
        private int _bots = 31;
        private int _errors;

        // Messung
        private bool _measure;
        private float _sum;
        private float _worst;
        private int _frames;
        private float _nextInput;

        // Steht oder springt die Spieluhr, ruckelt das Bild trotz hoher Bildrate. Geprüft wird in Schritten von 0,1 s.
        private double _clockTick;
        private float _clockTime;
        private int _clockSteps;
        private int _clockBad;

        private static App A => App.I;

        /// <summary>Während des Selbsttests bleibt die Maus frei, damit man nebenher weiterarbeiten kann.</summary>
        public static bool Running { get; private set; }

        public static void StartIfWanted(string[] args)
        {
            int i = Array.IndexOf(args, "-selftest");
            if (i < 0) return;
            var test = new GameObject("Selbsttest").AddComponent<SelfTest>();
            DontDestroyOnLoad(test.gameObject);
            test._dir = i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal)
                ? args[i + 1]
                : Path.Combine(Application.persistentDataPath, "Selbsttest");
            int b = Array.IndexOf(args, "-bots");
            if (b >= 0 && b + 1 < args.Length && int.TryParse(args[b + 1], out int bots))
                test._bots = Mathf.Clamp(bots, 1, 31);
            int o = Array.IndexOf(args, "-only");
            if (o >= 0 && o + 1 < args.Length) test._only = args[o + 1];
        }

        private void Start()
        {
            Directory.CreateDirectory(_dir);
            Application.logMessageReceived += OnLog;
            Running = true;
            AudioListener.volume = 0;
            Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
            QualitySettings.vSyncCount = 0;    // ohne Bildsynchronisation messen
            Application.targetFrameRate = -1;
            Line($"LAN PARTY {Application.version}, Unity {Application.unityVersion}, {DateTime.Now:yyyy-MM-dd HH:mm}");
            Line($"{SystemInfo.operatingSystem} | {SystemInfo.processorType} | {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})");
            Line($"Fenster 1600 x 900, Instancing {(SystemInfo.supportsInstancing ? "ja" : "NEIN")}");
            if (Settings.Name.Length == 0)
            {
                Settings.Name = "Testperson";
                A.ProfileChanged();
            }
            StartCoroutine(Run());
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
        }

        private void Update()
        {
            if (!_measure)
            {
                _clockTime = 0;
                _clockTick = A.Net.ServerTick;
                return;
            }
            float dt = Time.unscaledDeltaTime;
            _sum += dt;
            _frames++;
            _worst = Mathf.Max(_worst, dt);

            _clockTime += dt;
            if (_clockTime < .1f) return;
            double tick = A.Net.ServerTick, share = (tick - _clockTick) / (_clockTime * Proto.TickRate);
            _clockSteps++;
            if (share < .6 || share > 1.4) _clockBad++;
            _clockTick = tick;
            _clockTime = 0;
        }

        // ---------------------------------------------------------------- Ablauf

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(2f);
            if (_only == null) yield return MenuTour();
            for (int id = 0; id < MinigameRegistry.Count; id++)
            {
                var info = MinigameRegistry.Get(id);
                if (_only != null && Array.IndexOf(_only.Split(','), info.Key) < 0) continue;
                yield return PlayOne(id, info, id == 0 && _only == null);
            }
            if (_only == null || _only == "server") yield return DedicatedServer();
            Line(_errors == 0 ? "ERGEBNIS: keine Fehler" : $"ERGEBNIS: {_errors} Fehler");
            yield return new WaitForSecondsRealtime(.5f);
            Application.Quit(_errors == 0 ? 0 : 1);
        }

        private IEnumerator MenuTour()
        {
            yield return Shot("01_hauptmenue");
            yield return Page(Menus.Page.Host, "02_hosten");
            yield return Page(Menus.Page.Join, "03_beitreten");
            yield return Page(Menus.Page.Avatar, "04_figur");
            yield return Page(Menus.Page.Options, "05_einstellungen");
            A.Menus.Go(Menus.Page.Main);
        }

        private IEnumerator Page(Menus.Page page, string file)
        {
            A.Menus.Go(page);
            yield return new WaitForSecondsRealtime(1f);
            yield return Shot(file);
        }

        /// <summary>
        /// Hostet einen Raum nur mit diesem Spiel, spielt neun Sekunden mit Zufallseingaben und verlässt ihn wieder.
        /// wholeRound: zusätzlich Lobby, Abstimmung, Ergebnis, Gesamtstand und Siegerehrung abfotografieren.
        /// </summary>
        private IEnumerator PlayOne(int id, MinigameInfo info, bool wholeRound)
        {
            var room = new RoomSettings
            {
                RoomName = "Selbsttest", Bots = (byte)_bots, GameMask = 1u << id, Rounds = (byte)(wholeRound ? 1 : 5), VoteSeconds = 5
            };
            if (!A.Host(room))
            {
                Fail("Hosten fehlgeschlagen: " + A.HostError);
                yield break;
            }
            yield return Until(() => A.InRoom && A.Net.Session.Players.Count > _bots, 8);
            if (wholeRound)
            {
                yield return new WaitForSecondsRealtime(2f);
                yield return Shot("06_lobby");
                A.PauseOpen = true;
                yield return new WaitForSecondsRealtime(.8f);
                yield return Shot("06_pause");
                A.PauseOpen = false;
            }
            A.Net.SendSimple(Msg.Start);
            yield return Until(() => At(Phase.Voting), 5);
            if (wholeRound)
            {
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Shot("07_abstimmung");
                yield return Until(() => At(Phase.Reveal), 15, true);
                yield return new WaitForSecondsRealtime(3.1f);
                yield return Shot("07_auslosung");
            }
            string file = $"{id + 10}_{info.Key}_";
            yield return Until(() => At(Phase.Rules), 25, true);
            yield return new WaitForSecondsRealtime(1f);
            yield return Shot(file + "a_regeln");
            yield return Until(() => At(Phase.Countdown), 15, true);
            if (wholeRound)
            {
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Shot("07_countdown");
            }
            yield return Until(() => At(Phase.Playing), 10);
            yield return new WaitForSecondsRealtime(1f);
            yield return Measure(info, file);
            if (wholeRound)
            {
                // Die Testfigur scheidet bald aus; danach Vorspulen und Überspringen mitprüfen
                yield return Until(() => A.Net.Session.OnlyBots || !At(Phase.Playing), 200);
                if (At(Phase.Playing))
                {
                    A.Net.SendByte(Msg.Speed, GameSpeed.Fast);
                    yield return new WaitForSecondsRealtime(1.5f);
                    yield return Shot("08_nur_noch_bots");
                    A.Net.SendByte(Msg.Speed, GameSpeed.Skip);
                }
                yield return Until(() => At(Phase.Outro) || At(Phase.Results), 60);
                yield return new WaitForSecondsRealtime(.6f);
                yield return Shot("08_abpfiff");
                yield return Until(() => At(Phase.Results), 15);
                yield return new WaitForSecondsRealtime(3f);
                yield return Shot("08_ergebnis");
                yield return Until(() => At(Phase.Standings), 15, true);
                yield return new WaitForSecondsRealtime(2.4f);
                yield return Shot("09_gesamtstand");
                yield return Until(() => At(Phase.Podium), 15, true);
                yield return new WaitForSecondsRealtime(5f);
                yield return Shot("26_siegerehrung_a");
                yield return new WaitForSecondsRealtime(9f);
                yield return Shot("27_siegerehrung_b");
            }
            A.LeaveRoom(false);
            yield return new WaitForSecondsRealtime(.6f);
        }

        /// <summary>Startet dieselbe EXE als Dedicated Server, sucht sie im LAN, eröffnet dort einen Raum und spielt kurz.</summary>
        private IEnumerator DedicatedServer()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            yield break;
#else
            const int port = Proto.DefaultPort + Proto.PortRange - 1;
            string exe = Application.dataPath.Replace("_Data", ".exe");
            if (!File.Exists(exe))
            {
                Line("Dedicated Server: übersprungen (keine EXE)");
                yield break;
            }
            string arguments = $"-batchmode -nographics -dedicated -port {port} -rooms 2 -servername Selbsttest -logFile \"{Path.Combine(_dir, "server.log")}\"";
            // Ein- und Ausgabe umgeleitet, genau wie beim Start aus einem Launcher
            var start = new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using (var process = Process.Start(start))
            {
                var output = new StringBuilder();
                process.OutputDataReceived += (_, e) => { lock (output) output.AppendLine(e.Data); };
                process.BeginOutputReadLine();
                var search = new LanSearch();
                yield return Until(() =>
                {
                    search.Poll();
                    return search.Rooms.Exists(r => r.Dedicated && r.EndPoint.Port == port);
                }, 25);
                search.Dispose();
                A.Net.Join(new IPEndPoint(IPAddress.Loopback, port), JoinMode.Create, 0);
                yield return Until(() => A.InRoom && A.Net.IsLeader && A.Net.Session.Dedicated, 8);
                if (A.InRoom)
                {
                    A.Net.SendSettings(new RoomSettings { RoomName = "Selbsttest", Bots = 11, GameMask = 1u << 2, Rounds = 5, VoteSeconds = 5 });
                    yield return Until(() => A.Net.Session.Players.Count == 12, 5);
                    A.Net.SendSimple(Msg.Start);
                    yield return Until(() => At(Phase.Playing), 45, true);
                    yield return new WaitForSecondsRealtime(3f);
                    yield return Shot("28_dedicated");
                    Line($"Dedicated Server: Raum {A.Net.Session.RoomCode}, {A.Net.Session.Players.Count} Spieler, {(A.Net.Game != null ? "Spiel läuft" : "KEIN SPIEL")}");
                    A.LeaveRoom(false);
                }
                yield return new WaitForSecondsRealtime(.5f);
                process.StandardInput.WriteLine("status");
                process.StandardInput.Flush();
                yield return new WaitForSecondsRealtime(1f);
                process.StandardInput.WriteLine("stop");
                process.StandardInput.Flush();
                yield return Until(() => process.HasExited, 8);
                bool answered;
                lock (output) answered = output.ToString().Contains("Räumen offen");
                Line($"Dedicated Server über Launcher-Befehle: status {(answered ? "ok" : "FEHLT")}, stop {(process.HasExited ? "ok" : "FEHLT")}");
                if (!answered) Fail("Der Dedicated Server beantwortet keine Befehle.");
                if (process.HasExited) yield break;
                Fail("Der Dedicated Server beendet sich nicht auf Befehl.");
                process.Kill();
            }
#endif

        }

        private IEnumerator Measure(MinigameInfo info, string file)
        {
            _sum = _worst = 0;
            _frames = _clockSteps = _clockBad = 0;
            In.Auto = _measure = true;
            float start = Time.unscaledTime;
            int shots = 0;
            while (At(Phase.Playing) && Time.unscaledTime - start < 9f)
            {
                Pilot();
                float t = Time.unscaledTime - start;
                if (shots == 0 && t > 1.5f || shots == 1 && t > 7f)
                {
                    _measure = false;    // das Speichern des Bildes soll die Messung nicht verfälschen
                    yield return Shot(file + (shots++ == 0 ? "b" : "c"));
                    _measure = true;
                }
                yield return null;
            }
            In.Auto = _measure = false;
            float fps = _frames / Mathf.Max(.01f, _sum);
            float uneven = 100f * _clockBad / Mathf.Max(1, _clockSteps);
            Line(string.Format(CultureInfo.InvariantCulture,
                "{0,-22} {1,6:0} Bilder/s im Mittel, längstes Bild {2,5:0} ms, Spieluhr zu {3:0} % unruhig, {4} Spieler", info.Name, fps,
                _worst * 1000, uneven, _bots + 1));
            if (uneven > 10) Fail($"{info.Name}: Die Spieluhr läuft ungleichmäßig.");
        }

        /// <summary>Zufällige, aber plausible Eingaben, damit auch Vorhersage und Kamera etwas zu tun haben.</summary>
        private void Pilot()
        {
            if (Time.unscaledTime < _nextInput) return;
            _nextInput = Time.unscaledTime + UnityEngine.Random.Range(.2f, .6f);
            float angle = UnityEngine.Random.value * Mathf.PI * 2;
            In.AutoMove = new V2(Mathf.Cos(angle), Mathf.Sin(angle));
            In.AutoLook = new Vector2(UnityEngine.Random.Range(-1.5f, 1.5f), UnityEngine.Random.Range(-.4f, .4f));
            In.AutoA = UnityEngine.Random.value < .35f;
            In.AutoB = UnityEngine.Random.value < .12f;
            In.AutoC = UnityEngine.Random.value < .3f;
        }

        // ---------------------------------------------------------------- Helfer

        private static bool At(Phase phase) => A.InRoom && A.Net.Session.Phase == phase;

        private IEnumerator Shot(string file)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, file + ".png"));
            yield return null;
            yield return null;
        }

        /// <summary>Wartet auf eine Bedingung; mit skip überspringt der Host nebenbei die Zwischenphasen.</summary>
        private IEnumerator Until(Func<bool> done, float seconds, bool skip = false)
        {
            float end = Time.unscaledTime + seconds;
            float next = 0;
            while (!done() && Time.unscaledTime < end)
            {
                if (skip && Time.unscaledTime > next)
                {
                    next = Time.unscaledTime + .4f;
                    A.Net.SendSimple(Msg.SkipPhase);
                }
                yield return null;
            }
            if (!done())
                Fail("Zeitüberschreitung in Phase " + (A.Net.Session != null ? A.Net.Session.Phase.ToString() : "ohne Raum"));
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            Fail($"{type}: {message}\n{stack}");
        }

        private void Fail(string message)
        {
            if (++_errors <= 40) Line("  !! " + message);
        }

        private void Line(string text)
        {
            _log.AppendLine(text);
            try
            {
                File.WriteAllText(Path.Combine(_dir, "bericht.txt"), _log.ToString(), Encoding.UTF8);
            }
            catch (IOException)
            {
                // Datei gerade in einem Editor offen: beim nächsten Schreiben ist alles wieder dabei
            }
        }
    }
}
