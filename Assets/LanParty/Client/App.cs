using System;
using System.Net;
using LanParty.Core;
using LanParty.Net;
using LanParty.Online;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;

namespace LanParty.Client
{
    /// <summary>
    /// Einstiegspunkt. Baut sich nach dem Laden der (leeren) Startszene selbst auf, hält Verbindung und Server und ruft
    /// jedes Bild Eingabe → Netzwerk → Ansicht → Oberfläche → Ausgabe in fester Reihenfolge auf.
    /// </summary>
    public sealed class App : MonoBehaviour
    {
        public static App I;

        public GameClient Net { get; private set; }
        public ServerHost Server { get; private set; }
        public PaintCanvas Canvas { get; private set; }
        public Menus Menus { get; private set; }
        public RoomUi Room { get; private set; }
        public GameView View { get; private set; }

        public bool PauseOpen;
        public float Transition = 1;
        private float _acc;
        private ushort _seq = 1;
        private Minigame _viewGame;
        private Phase _lastPhase;
        private float _dt;
        private bool _wasInRoom;

        /// <summary>true, solange man in einem Raum ist (oder die Verbindung gerade gerettet wird).</summary>
        public bool InRoom => Net != null && (Net.State == GameClient.Mode.Online || Net.State == GameClient.Mode.Recovering) && Net.Session != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (I != null) return;
            Application.runInBackground = true;
            if (DedicatedRunner.Wanted(Environment.GetCommandLineArgs()))
            {
                DedicatedRunner.Create();
                return;
            }
            var go = new GameObject("LAN PARTY");
            DontDestroyOnLoad(go);
            go.AddComponent<App>();
        }

        private void Awake()
        {
            I = this;
            Settings.Load();
            Settings.ApplyGraphics();
            Typeface.Load();
            Gfx.Init();
            AvatarKit.Init();
            World.Create(transform);
            IconAtlas.Init(transform);
            Sound.Init(transform);
            Canvas = PaintCanvas.Create(transform);
            Canvas.SetSprites(IconAtlas.Texture);
            Net = new GameClient(MakeProfile()) { TakeOver = TakeOver };
            Menus = new Menus(this);
            Room = new RoomUi(this);
            ReadArgs(WebPage.Active ? WebPage.Arguments() : Environment.GetCommandLineArgs());
            SelfTest.StartIfWanted(Environment.GetCommandLineArgs());
        }

        private string _autoJoin;
        private float _autoJoinUntil;

        /// <summary>Mit -join gestartet: Der Server fährt womöglich gerade erst hoch, deshalb eine Weile weiter anklopfen.</summary>
        private void AutoJoin()
        {
            if (_autoJoin == null || Net.State == GameClient.Mode.Connecting) return;
            bool noAnswer = Net.State == GameClient.Mode.Lost && Net.LastReject == Reject.None;
#if !UNITY_WEBGL || UNITY_EDITOR
            if (noAnswer && Time.realtimeSinceStartup < _autoJoinUntil && Net.JoinAddress(_autoJoin)) return;
#endif
            _autoJoin = null;
        }

        /// <summary>
        /// Raumcode aus LAN oder Internet, auch als kompletter Einladungslink. Im Browser zählen außerdem die Räume auf dem
        /// Server, von dem die Seite stammt.
        /// </summary>
        public bool JoinCode(string code)
        {
            int link = code.LastIndexOf("code=", StringComparison.OrdinalIgnoreCase);
            if (link >= 0) code = code.Substring(link + 5);
            if (RoomCode.TryRelay(code, out string relay))
            {
                Net.Join(() => new RelayDialer(relay), JoinMode.Any, 0, "Verbinde über das Internet …");
                return true;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            _wantedRoom = RoomCode.Normalize(code);
            _wantedUntil = Time.realtimeSinceStartup + 5;
            _roomSearch = WebPage.Search();
            return true;
#else
            return Net.JoinCode(code);
#endif

        }
#if UNITY_WEBGL && !UNITY_EDITOR
        private string _wantedRoom;
        private float _wantedUntil;
        private RoomSearch _roomSearch;

        private void FindWantedRoom()
        {
            if (_roomSearch == null) return;
            _roomSearch.Poll();
            var hit = _roomSearch.Rooms.Find(r => !r.CanCreate && r.Code == _wantedRoom);
            if (hit == null && Time.realtimeSinceStartup < _wantedUntil) return;
            _roomSearch.Dispose();
            _roomSearch = null;
            if (hit != null) Join(hit);
            else Menus.Error("Diesen Raum gibt es hier nicht. Aus dem Browser kommst du in Räume auf dieser Seite und in Online-Räume.");
        }
#endif
        public void Join(FoundRoom r)
        {
            var mode = r.CanCreate ? JoinMode.Create : JoinMode.ByIndex;
            int index = r.CanCreate ? 0 : r.Index;
#if UNITY_WEBGL && !UNITY_EDITOR
            Net.Join(WebPage.Dial, mode, index, "Verbinde …");
#else
            Net.Join(r.EndPoint, mode, index);
#endif

        }

        private static PlayerProfile MakeProfile() => new PlayerProfile
            {
                Name = string.IsNullOrWhiteSpace(Settings.Name) ? "Spieler" : Settings.Name, Avatar = Settings.Look,
                Token = Settings.Token
            };

        /// <summary>Name/Aussehen übernehmen, auch mitten im Raum.</summary>
        public void ProfileChanged()
        {
            Net.Profile.Name = string.IsNullOrWhiteSpace(Settings.Name) ? "Spieler" : Settings.Name;
            Net.Profile.Avatar = Settings.Look;
            if (InRoom) Net.SendProfile();
        }

        /// <summary>Startparameter, z. B. für Launcher: -name Max -join 192.168.1.20 | -code K7QPX | -host [-online]</summary>
        private void ReadArgs(string[] a)
        {
            string Get(string k)
            {
                int i = Array.IndexOf(a, k);
                return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
            }
            var name = Get("-name");
            if (!string.IsNullOrWhiteSpace(name))
            {
                Settings.Name = Names.Clean(name, Proto.MaxNameLength, "Spieler");
                ProfileChanged();
            }
            if (Get("-token") != null) Net.Profile.Token = Get("-token");
#if !UNITY_WEBGL || UNITY_EDITOR
            if (Get("-join") != null)
            {
                _autoJoin = Get("-join");
                _autoJoinUntil = Time.realtimeSinceStartup + 25;
                if (!Net.JoinAddress(_autoJoin)) _autoJoin = null;
            }
            else
#endif
            if (Get("-code") != null)
                JoinCode(Get("-code"));
            else if (Array.IndexOf(a, "-host") >= 0)
                Host(new RoomSettings { RoomName = Settings.RoomName }, Array.IndexOf(a, "-online") >= 0);
        }

        // ---------------------------------------------------------------- Hosten und Beenden

        public string HostError = "";

        /// <summary>Zugang übers Internet, solange dieser Rechner hostet; null = nur im LAN.</summary>
        public RelayHost Online { get; private set; }

        private RelayHost _leaving;    // verschickt nach dem Schließen noch die Abschiede
        private float _leavingUntil;

        public void GoOnline()
        {
            if (Server == null) return;
            Online?.Dispose();
            Online = new RelayHost(Server);
        }

        private void PollOnline()
        {
            Server?.Pump();
            Online?.Poll();
            if (_leaving == null) return;
            _leaving.Poll();
            if (!_leaving.Idle && Time.realtimeSinceStartup < _leavingUntil) return;
            _leaving.Dispose();
            _leaving = null;
        }

        public bool Host(RoomSettings s, bool online = false)
        {
            StopServer(Reject.RoomClosed);
            Server = new ServerHost(new ServerConfig
            {
                Settings = s, OwnerHash = LanParty.Core.Room.HashToken(Net.Profile.Token), Name = s.RoomName,
                Udp = !WebPage.Active, Threaded = !WebPage.Active,
                Log = m => Debug.Log("[Server] " + m)
            });
            if (!Server.Start())
            {
                HostError = Server.Error;
                Server = null;
                return false;
            }
            HostError = "";
#if UNITY_WEBGL && !UNITY_EDITOR
            Net.Join(() => new LocalLink(Server.Links), JoinMode.Any, 0, "Raum wird geöffnet …");
#else
            Net.Join(new IPEndPoint(IPAddress.Loopback, Server.Port), JoinMode.ByIndex, 0);
#endif
            if (online || WebPage.Active) GoOnline();
            return true;
        }

        private int TakeOver(SessionState s)
        {
            StopServer(Reject.RoomClosed);
            Server = new ServerHost(new ServerConfig
            {
                OwnerHash = LanParty.Core.Room.HashToken(Net.Profile.Token), Restore = s.Clone(),
                Name = s.Settings.RoomName,
                Log = m => Debug.Log("[Server] " + m)
            });
            if (Server.Start()) return Server.Port;
            Server = null;
            return 0;
        }

        private void StopServer(Reject why)
        {
            if (Server == null) return;
            Server.Stop(why);
            Server = null;
            if (Online == null) return;
            _leaving?.Dispose();
            _leaving = Online;
            _leavingUntil = Time.realtimeSinceStartup + 1.5f;
            Online = null;
        }

        /// <summary>Raum verlassen. Als Host: handOver = Partie an den nächsten Spieler übergeben, sonst für alle schließen.</summary>
        public void LeaveRoom(bool handOver = true)
        {
            PauseOpen = false;
            Net.Leave();
            StopServer(handOver ? Reject.ServerClosing : Reject.RoomClosed);
            Menus.Go(Menus.Page.Main);
        }

        public void Quit()
        {
            Net.Leave();
            StopServer(Reject.ServerClosing);
            Application.Quit();
        }

        private void OnApplicationQuit()
        {
            Net?.Leave();
            StopServer(Reject.ServerClosing);
            Net?.Dispose();
            for (int i = 0; i < 3 && _leaving != null; i++) _leaving.Poll();
            _leaving?.Dispose();
            _leaving = null;
        }

        // ---------------------------------------------------------------- Bildablauf

        private void Update()
        {
            _dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            In.Poll(_dt);
            PollOnline();
            Net.Poll();
            AutoJoin();
#if UNITY_WEBGL && !UNITY_EDITOR
            FindWantedRoom();
#endif
            if (_wasInRoom && !InRoom && Net.State != GameClient.Mode.Connecting)
            {
                PauseOpen = false;
                if (Net.State == GameClient.Mode.Lost) StopServer(Reject.RoomClosed);
                Menus.Go(Menus.Page.Main);
            }
            _wasInRoom = InRoom;
            Sound.Tempo = InRoom && Net.Session.Speed == GameSpeed.Fast ? 1.5f : 1;
            Sound.Update(_dt);
            SwitchView();
            bool view = InRoom && View != null && View.Game == Net.Game;
            if (Menus.Dressing && (!InRoom || Net.Session.Phase != Phase.Lobby)) Menus.Undress();
            if (Menus.Dressing && !PauseOpen && !Ui.Editing && (In.PauseDown || In.Back))
            {
                Menus.Undress();
                Sound.Play("ui_back", .7f);
            }
            else if (InRoom && In.PauseDown && !Ui.Editing)
            {
                PauseOpen = !PauseOpen;
                Sound.Play(PauseOpen ? "ui_click" : "ui_back", .7f);
            }

            Steps(view);
            var p = Canvas.Painter;
            p.Begin(Screen.width, Screen.height);
            Ui.BeginFrame(p, _dt);
            World.SkySpin += _dt * .006f;
            W.ShowSky = true;

            if (InRoom)
            {
                if (view && !Room.HidesGame && !Menus.Dressing)
                {
                    View.Alpha = Mathf.Clamp01(_acc * Proto.TickRate);
                    View.Run(_dt);
                }
                Room.Frame(p, view ? View : null, _dt);
            }
            else Menus.Frame(p, _dt);
            W.DrawSky();
            Fx.Update(_dt);
            if (InRoom) Room.Overlay(p);
            else Menus.Overlay(p);
            Transition = Mathf.Min(1, Transition + _dt * 1.9f);
            if (Transition < 1) Iris(p);
            Ui.EndFrame();
            Mouse(view);
        }

        private static World W => World.I;

        private void LateUpdate()
        {
            Online?.Flush();
            IconAtlas.Render();
            Gfx.Flush();
            Canvas.Present();
        }

        private void SwitchView()
        {
            var g = Net.Game;
            var ph = Net.Session?.Phase ?? Phase.Lobby;
            if (g == _viewGame)
            {
                if (View != null && ph != _lastPhase && ph == Phase.Countdown)
                {
                    W.Snap();
                    Transition = .45f;
                }
                _lastPhase = ph;
                return;
            }
            View?.End();
            View = null;
            _viewGame = g;
            _lastPhase = ph;
            Fx.Clear();
            if (g == null) return;
            View = Views.Create(g);
            if (View == null) return;
            W.Snap();
            W.Roll = 0;
            W.Ortho = false;
            W.Fov = 50;
            W.Apply(View.Mood);
            View.Begin();
            Transition = 0;
        }

        /// <summary>Feste 60 Schritte pro Sekunde: Eingabe lesen, lokal vorhersagen, an den Server schicken.</summary>
        private void Steps(bool view)
        {
            _acc += _dt;
            int n = 0;
            while (_acc >= Proto.Dt && n < 6)
            {
                _acc -= Proto.Dt;
                n++;
                if (!view || !View.Live || Net.State != GameClient.Mode.Online) continue;
                var f = new InputFrame { Seq = _seq++ };
                if (!PauseOpen && !Ui.Editing && !Menus.Dressing) View.Read(ref f);
                else View.Read(ref f, true);
                View.Predict(f);
                Net.SendInput(f);
            }
            if (n >= 6) _acc = 0;
        }

        private void Mouse(bool view)
        {
            bool grab = view && View.LockCursor && !PauseOpen && !SelfTest.Running && !Net.Session.OnlyBots && Application.isFocused
                && Net.Session.Phase >= Phase.Countdown && Net.Session.Phase <= Phase.Outro && !Net.Session.Paused;
            Cursor.lockState = grab ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !grab;
        }

        /// <summary>Kreisblende zwischen Szenen.</summary>
        private void Iris(Painter p)
        {
            float r = Ease.InCubic(Transition) * p.W * .62f + 1;
            float t = p.W;
            p.Ring(p.W / 2, Painter.H / 2, r + t, t, Pal.Night);
            if (r < 3) p.Rect(0, 0, p.W, Painter.H, Pal.Night);
        }
    }
}
