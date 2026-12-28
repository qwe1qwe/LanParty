# LAN PARTY

Partyspiel für 2 bis 32 Leute im lokalen Netz: 16 Minispiele, Abstimmung vor jeder Runde, Gesamtwertung, Siegerehrung.
Kein Konto, kein Internet, kein externer Server. Unity 6 (6000.0.58f2), C#, Windows.

## Loslegen

1. `Build.cmd` doppelklicken. Der Unity-Editor muss dafür geschlossen sein. Ergebnis: `Build\LanParty\LanParty.exe`.
2. Den Ordner `Build\LanParty` auf alle Rechner kopieren oder von einer Freigabe starten.
3. Eine Person klickt **Spiel hosten**, alle anderen **Beitreten**.

Beim ersten Hosten fragt die Windows-Firewall. **Private Netzwerke zulassen**, sonst findet euch niemand.

Beitreten geht auf drei Wegen:

- Raum aus der Liste anklicken (automatische Suche im LAN),
- Raumcode eintippen (steht in der Lobby oben links; funktioniert auch, wenn das Netz keine Rundrufe durchlässt),
- IP-Adresse direkt eingeben, bei Bedarf mit Port (`192.168.1.20:27750`).

Im Editor: Projekt öffnen, Szene `Assets/LanParty/Boot.unity`, Play. Den Build gibt es dort auch im Menü **LAN PARTY**.

## So läuft eine Partie

Lobby → Abstimmung über drei zufällige Spiele → Regeln → Countdown → Spiel → Ergebnis → Gesamtstand → nächste Runde, am Ende die Siegerehrung.

| Platz | 1 | 2 | 3 | 4 | 5 | 6–10 | ab 11 |
|---|---|---|---|---|---|---|---|
| Punkte | 10 | 7 | 5 | 4 | 3 | 2 | 1 |

Dazu kommen Bonuspunkte, jedes Spiel nennt seine Bonusregel vorab. Alles rechnet der Server.

- Bei Gleichstand in der Abstimmung entscheidet das Los. Das letzte Spiel steht nicht sofort wieder zur Wahl.
- Der Chef (Krone) stellt Runden, Bots, Abstimmungszeit und die Auswahl der Minispiele ein, kann Leute entfernen und den Raum abschließen.
- Bots füllen auf Wunsch auf bis zu 32 auf. Abstimmen dürfen nur Menschen.
- Spielen nur noch Bots, weil alle Menschen ausgeschieden oder fertig sind, kann jeder vierfach vorspulen oder den Rest überspringen. Auch übersprungene Spiele rechnet der Server ganz zu Ende.
- Wer mitten in einer Runde dazukommt, schaut zu und spielt ab der nächsten mit.
- Verbindung weg? Das Spiel verbindet sich selbst wieder, Platz und Punkte bleiben erhalten.
- Verlässt der Host das Spiel oder stürzt sein Rechner ab, übernimmt automatisch ein anderer, und die Partie läuft mit denselben Punkten weiter.

**Tasten:** WASD, Maus, Leertaste, Shift; die genaue Belegung steht vor jedem Spiel. `Tab` zeigt jederzeit die Gesamtwertung, `Esc` das Pausenmenü. Sind nur noch Bots übrig, spult `V` vor und `U` überspringt (Controller: `RB` und `Y`). Controller gehen in allen Spielen, mit der Maus malt und zielt es sich aber leichter.

## Die 16 Minispiele

| Spiel | Ansicht | Worum es geht |
|---|---|---|
| Keksbruch | 3D, Verfolgerkamera | Der zweite Tritt lässt den Keks zerfallen. Wer in die Milch fällt, ist raus. |
| Voll besetzt! | 3D, Schrägsicht | Schwimminseln tragen nur so viele, wie draufsteht. Dann kommt die Welle. |
| Kurvenkoller | 2D, Draufsicht | Die eigene Linie wächst von allein. Nirgends anecken. |
| Schreibtisch-GP | 3D, Rennkamera | Miniautorennen mit Drift-Turbo und Überraschungstüten. |
| Schaf im Schafspelz | 2,5D, von oben | Unauffällig grasen und die anderen Spieler in der Herde enttarnen. |
| Schneeballschlacht | 3D, Ego-Perspektive | Drei Treffer, und du bist ein Schneemann. |
| Pizzaturm | 3D, isometrisch | Kartons im richtigen Moment stapeln. |
| Pixel-Picasso | 2D, Leinwand | Bild merken, aus dem Kopf nachmalen, danach Galerie. |
| Fahndung | 2D, Wimmelbild | Die gesuchte Figur in der Menge finden. |
| Taktlos | 3D-Bühne mit Notenbahn | Rhythmusspiel mit vier Tasten. |
| Heiße Kartoffel | 3D, Draufsicht | Weitergeben, bevor sie platzt. |
| Krümelgolf | 3D, Vogelperspektive | Minigolf, aber alle gleichzeitig. |
| Der Boden ist Lava | 2,5D, Seitenansicht | Klettern, während die Lava steigt. |
| Hühnerhaufen | 2D, seitlicher Lauf | Flattern, bis das Bild dich abhängt. |
| Mama kommt! | 3D, Verfolgerkamera | Auf Socken zum Kühlschrank. Bei Licht stillstehen. |
| Sturzflug | 3D, Blick nach unten | Durch Ringe fallen, Reißleine so spät wie möglich. |

## Dedicated Server (optional)

Ein eigener Server ist nicht nötig, jeder Rechner kann hosten. Wenn du trotzdem einen willst, gibt es drei gleichwertige Wege. Räume legt man im Spiel unter **Beitreten** an.

**Windows, ohne weitere Installation:** `Build\LanParty\Dedicated Server starten.bat`

**.NET 8 oder neuer** (Windows oder Linux):

```
dotnet run -c Release --project Server/LanParty.Server -- --port 27750 --rooms 4 --name "Kellerserver"
```

**Docker** (Linux):

```
cd Server
docker compose up -d --build
```

Einstellungen stehen in `Server/.env`. Der Container nutzt das Host-Netzwerk, damit die automatische Suche funktioniert. Der Server speichert nichts, deshalb gibt es keinen Datenordner.

## Netzwerk

| | |
|---|---|
| Protokoll | UDP |
| Port | 27750, ist er belegt der nächste freie bis 27757 |
| Suche | Rundruf an dieselben Ports |
| Bandbreite | rund 10 kB/s je Spieler, beim Host mit 32 Spielern etwa 300 kB/s |

In mehreren Subnetzen oder VLANs klappt die automatische Suche nicht, Raumcode und IP-Adresse schon. Wer Hosts auch nach einem Ausfall wechseln lassen will, sollte die Ports auf allen Rechnern freigeben.

Startparameter der EXE:

| Parameter | Wirkung |
|---|---|
| `-name Julian` | Spielername |
| `-join 192.168.1.20` oder `-join 192.168.1.20:27750` | direkt beitreten; antwortet der Server noch nicht, wird 25 Sekunden lang weiter versucht |
| `-code K7QPX` | per Raumcode beitreten |
| `-host` | sofort einen Raum öffnen |
| `-dedicated -port 27750 -rooms 4 -servername "Name"` | Dedicated Server, zusammen mit `-batchmode -nographics` |
| `-selftest <Ordner>` | Selbsttest mit Bildschirmfotos und Bericht |

## PlayBunch

`PlayBunch/lan-party.json` ist die fertige Konfiguration für den JSON-Tab im Admin-UI, daneben liegen Cover, Banner, Logo und Icon. Name, Beitritt und Dedicated Server laufen über die Startparameter oben.

In den Ordner `files` des Spiels kommt der **Inhalt** von `Build\LanParty`, ohne `Server.log`. Danach im Admin-UI neu einlesen.

Startet ein Launcher den Server mit umgeleiteter Ein- und Ausgabe, öffnet sich kein Fenster. Er schreibt dann auf die Standardausgabe und versteht die Befehle `status` und `stop`.

## GitHub-Build

`.github/workflows/build.yml` testet die Spiellogik, baut die Windows-Version, signiert sie und legt ein Release mit ZIP an. Ein Tag `v1.2.3` ergibt ein normales Release, ein Start von Hand unter *Actions* eine Vorabversion.

Einmalig nach dem Anlegen des Repos: `powershell -ExecutionPolicy Bypass -File Tools\setup-secrets.ps1`. Das Unity-Konto braucht eine Personal-Lizenz und darf keine Zwei-Faktor-Anmeldung haben.

## Aufbau

```
Assets/LanParty/Core      Spiellogik, Räume, Protokoll – reines C# ohne Unity
Assets/LanParty/Net       Server, Client, LAN-Suche (auf LiteNetLib)
Assets/LanParty/Client    Darstellung, Eingabe, Menüs, Ton
Assets/LanParty/Editor    Build-Menü und Importregeln
Server/LanParty.Server    Dedicated Server für die Konsole
Server/LanParty.Tests     automatische Tests
Tools                     Build-Skript, Generatoren für Musik, Geräusche und Schriftatlas
```

Der Server simuliert jedes Spiel mit 60 Takten pro Sekunde und schickt 30-mal pro Sekunde den Stand. Clients senden nur Eingaben, berechnen die eigene Figur voraus und zeigen die anderen geglättet. Auch der Host verbindet sich ganz normal per UDP mit seinem eigenen Server, es gibt also nur einen Weg durch den Code.

Modelle, Musik und Geräusche entstehen vollständig im Code. Deshalb ist die Szene leer: `App.cs` baut beim Start alles auf.

## Neues Minispiel hinzufügen

**1. Logik** in `Core/Games/Gong.cs`. Sie läuft auf dem Server; `Build` läuft überall mit demselben Zufall.

```csharp
using System;

namespace LanParty.Core
{
    /// <summary>Wer nach dem Gong zuerst die Leertaste drückt, gewinnt. Zu früh ist auch daneben.</summary>
    public sealed class Gong : Minigame
    {
        public int GongAt;
        private readonly int[] _pressed = new int[32];

        protected override void Build() => GongAt = Rng.Range(120, 420);

        public override void OnInput(int slot, in InputFrame f)
        {
            if (_pressed[slot] == 0 && f.Has(InputFrame.A)) _pressed[slot] = Math.Max(1, Tick);
        }

        public override void BotThink(int slot, ref InputFrame f) => f.Set(InputFrame.A, Tick > GongAt + 10 + slot % 7);

        public override void ServerTick()
        {
            if (Tick > GongAt + 180) Finish();
        }

        // Hat kein Mensch mehr etwas zu tun, darf vorgespult werden
        public override bool Busy(int slot) => _pressed[slot] == 0;

        public override void CollectResults(ResultSheet sheet)
        {
            foreach (int s in Setup.Slots)
            {
                int late = _pressed[s] - GongAt;
                bool ok = _pressed[s] > 0 && late >= 0;
                sheet.Set(s, ok ? 1000 - late : 0, ok ? Secs(late * Proto.Dt) : _pressed[s] > 0 ? "zu früh" : "geschlafen");
            }
        }
    }
}
```

**2. Eintrag** am Ende der Liste in `Core/Games/MinigameRegistry.cs` (Name, Regeln, Steuerung, Farben, `Create = () => new Gong()`). Regelseite, Abstimmung und Lobby übernehmen ihn von selbst.

**3. Ansicht** in `Client/Views/GongView.cs`, dazu eine Zeile in `Views.cs`.

```csharp
using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    public sealed class GongView : GameView
    {
        private Gong G => (Gong)Game;
        public override bool Flat => true;

        public override void Read(ref InputFrame f) => f.Set(InputFrame.A, In.A);

        public override void Hud(Painter p)
        {
            bool now = Tick >= G.GongAt;
            p.Rect(0, 0, p.W, 1080, now ? Pal.Lime : Pal.Night);
            p.Title(now ? "GONG!" : "Warten …", p.W / 2, 540, 160, Color.white);
        }
    }
}
```

**4. Testen**, ganz ohne Unity: `dotnet run -c Release --project Server/LanParty.Tests -- games gong`

Für Spiele mit laufenden Figuren gibt es `WalkGame` und `WalkView`: Bewegung, Sprung, Rempeln, Vorhersage und Übertragung sind dort schon drin. Vorbilder: `VollBesetzt` (kurz) und `Keksbruch`. Ein eigenes Symbol kommt in `Client/Ui/Icons.cs`, ohne erscheint ein Fragezeichen. Höchstens 32 Minispiele passen in die Auswahl. Alle Rechner brauchen denselben Stand; nach Änderungen am Protokoll `Proto.Version` erhöhen.

## Tests

```
cd Server
dotnet run -c Release --project LanParty.Tests -- basics      Grundlagen
dotnet run -c Release --project LanParty.Tests -- games       alle Minispiele mit 2 bis 32 Bots
dotnet run -c Release --project LanParty.Tests -- special     Beitritt, Wiederverbinden, Host-Wechsel, Dedicated Server
dotnet run -c Release --project LanParty.Tests -- bots        Vorspulen und Überspringen in jedem Spiel, Lauf der Spieluhr
dotnet run -c Release --project LanParty.Tests -- net 32 16   32 echte Netzwerk-Clients, 16 Runden (etwa 20 Minuten)
```

`Selbsttest.cmd` spielt die fertige EXE durch: Menüs, alle 16 Spiele mit 32 Spielern, Siegerehrung, Dedicated Server. Bericht und Bilder landen in `Build\Selbsttest`.

### Was geprüft ist

- Build mit Unity 6000.0.58f2 ohne Compiler- und Shaderfehler, Selbsttest der EXE ohne Fehler
- Alle 16 Spiele mit 32 Netzwerk-Clients auf einem Rechner; am Ende haben alle denselben Punktestand
- Vorspulen und Überspringen in allen 16 Spielen
- Beitritt per Suche, Code und IP, abgeschlossener Raum, Rauswurf, Wiederverbinden, Host-Wechsel nach Verlassen und nach Absturz, mehrere Räume

### Was noch nicht geprüft ist

- **Echte LAN-Party:** Bisher liefen alle Clients auf einem Rechner. Mehrere PCs, WLAN und fremde Firewalls stehen aus.
- **Spielgefühl:** Schwierigkeit und Dauer sind mit Bots eingestellt, nicht mit Menschen.
- **Controller:** Die Belegung (Xbox-Schema) ist eingebaut, aber mit keinem echten Gerät getestet.
- **Klang:** Musik und Geräusche sind nur technisch geprüft, nicht angehört. Trifft man bei Taktlos dauernd zu früh oder zu spät, hilft der Regler „Ton-Versatz“ in den Einstellungen.
- **Docker:** Image und Compose-Datei liefen mit einem Ersatz-Basisimage, nicht mit dem Original von Microsoft.

## Lizenzen

Fremde Bestandteile sind nur LiteNetLib (MIT) und die Schriften Titan One und Baloo 2 (SIL OFL). Die Texte stehen in `THIRD-PARTY-NOTICES.txt` und liegen auch neben der EXE.
