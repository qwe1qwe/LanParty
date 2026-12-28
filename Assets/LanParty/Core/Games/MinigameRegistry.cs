namespace LanParty.Core
{
    public static partial class MinigameRegistry
    {
        private static ControlHint K(string keys, string pad, string action) => new ControlHint(keys, pad, action);

        private static MinigameInfo[] Entries() => new[]
            {
                new MinigameInfo
                {
                    Key = "keksbruch",
                    Name = "Keksbruch",
                    Tagline = "Unter dir bröselt's!",
                    Perspective = "3D · Verfolgerkamera",
                    ColorA = 0xFFB65C,
                    ColorB = 0xB8602E,
                    Rules = new[]
                    {
                        "Erster Tritt: Risse. Zweiter Tritt: Keks weg. Stehen bleiben zählt auch.",
                        "Mehrere Etagen – danach kommt nur noch Milch.",
                        "Wer als Letzter trocken ist, gewinnt."
                    },
                    Controls = new[]
                    {
                        K("WASD", "L-Stick", "Laufen"), K("Leertaste", "A", "Springen"), K("Shift / rechte Maustaste", "X", "Hechtsprung & Rempeln"),
                        K("Maus", "R-Stick", "Umsehen")
                    },
                    BonusRule = "+2 für die meisten zerbröselten Kekse",
                    Create = () => new Keksbruch()
                },
                new MinigameInfo
                {
                    Key = "vollbesetzt",
                    Name = "Voll besetzt!",
                    Tagline = "Badewanne mit begrenzten Plätzen",
                    Perspective = "3D · Schrägsicht",
                    ColorA = 0x5AD8FF,
                    ColorB = 0x2A6CF0,
                    Rules = new[]
                    {
                        "Auf jeder Schwimminsel steht, wie viele sie trägt.",
                        "Kommt die Welle, musst du auf einer Insel stehen, die nicht überladen ist.",
                        "Zu voll? Dann schubs jemanden runter."
                    },
                    Controls = new[]
                    {
                        K("WASD", "L-Stick", "Laufen"), K("Leertaste", "A", "Springen"), K("Shift / rechte Maustaste", "X", "Schubsen")
                    },
                    BonusRule = "+2 für die meisten Rempler (mind. 3)",
                    Create = () => new VollBesetzt()
                },
                new MinigameInfo
                {
                    Key = "kurvenkoller",
                    Name = "Kurvenkoller",
                    Tagline = "Nirgends anecken!",
                    Perspective = "2D · Draufsicht",
                    ColorA = 0xFF4FD8,
                    ColorB = 0x5B2BE0,
                    Rules = new[]
                    {
                        "Deine Linie wächst von allein – du lenkst nur.",
                        "Berührst du eine Linie oder den Rand, bist du raus. Lücken sind erlaubt!",
                        "Mehrere Durchgänge: Jeder Gegner, den du überlebst, bringt einen Punkt."
                    },
                    Controls = new[] { K("A / D oder ← / →", "L-Stick", "Lenken") },
                    BonusRule = "+1 je gewonnenem Durchgang (max. 2)",
                    Create = () => new Kurvenkoller()
                },
                new MinigameInfo
                {
                    Key = "schreibtischgp",
                    Name = "Schreibtisch-GP",
                    Tagline = "Miniautos auf dem LAN-Tisch",
                    Perspective = "3D · Rennkamera",
                    ColorA = 0xFF5A4E,
                    ColorB = 0xB01E5A,
                    Rules = new[]
                    {
                        "Drei Runden, wer zuerst ankommt, gewinnt.",
                        "Driften lädt Turbo auf – loslassen zündet ihn.",
                        "Tüten einsammeln: Espresso, Marmelade oder Hupe."
                    },
                    Controls = new[]
                    {
                        K("W / S", "RT / LT", "Gas / Bremse"), K("A / D", "L-Stick", "Lenken"), K("Leertaste halten", "A", "Driften"),
                        K("Shift / linke Maustaste", "X", "Item einsetzen")
                    },
                    BonusRule = "+2 für die schnellste Runde",
                    Create = () => new SchreibtischGP()
                },
                new MinigameInfo
                {
                    Key = "schafspelz",
                    Name = "Schaf im Schafspelz",
                    Tagline = "Wer ist hier echt?",
                    Perspective = "2,5D · Weide von oben",
                    ColorA = 0x8BE05A,
                    ColorB = 0x2E8F5A,
                    Rules = new[]
                    {
                        "Du bist ein Schaf unter vielen. Nur du siehst deinen Pfeil – und den auch nur kurz.",
                        "Friss unbemerkt Klee (+2). Enttarne Mitspieler mit Farbbeuteln (+3).",
                        "Ein echtes Schaf getroffen? Minus 1. Benimm dich also schafmäßig."
                    },
                    Controls = new[]
                    {
                        K("WASD", "L-Stick", "Trotten"), K("Leertaste halten", "A", "Fressen"), K("Shift", "B", "Traben"),
                        K("Maus + Klick", "R-Stick + RT", "Farbbeutel werfen"), K("Strg / rechte Maustaste", "LT", "Wo bin ich noch mal?")
                    },
                    BonusRule = "+2 für die meisten Enttarnungen (mind. 2)",
                    Create = () => new SchafImSchafspelz()
                },
                new MinigameInfo
                {
                    Key = "schneeball",
                    Name = "Schneeballschlacht",
                    Tagline = "Drei Treffer, ein Schneemann",
                    Perspective = "3D · Ego-Perspektive",
                    ColorA = 0xBFEFFF,
                    ColorB = 0x4A8FE0,
                    Rules = new[]
                    {
                        "Treffer: 1 Punkt. Kopftreffer: 2. Wer jemanden einfriert, bekommt 2 extra.",
                        "Du hast höchstens 4 Schneebälle – forme rechtzeitig neue.",
                        "Eingefroren? Nach drei Sekunden taust du woanders wieder auf."
                    },
                    Controls = new[]
                    {
                        K("WASD + Maus", "Sticks", "Bewegen & Zielen"), K("Linke Maustaste", "RT", "Werfen"),
                        K("R / rechte Maustaste halten", "LT", "Schneeball formen"), K("Leertaste / Shift", "A / X", "Springen / Ausweichen")
                    },
                    BonusRule = "+2 für die meisten Kopftreffer (mind. 2)",
                    Create = () => new Schneeballschlacht()
                },
                new MinigameInfo
                {
                    Key = "pizzaturm",
                    Name = "Pizzaturm",
                    Tagline = "Der Lieferdienst war da",
                    Perspective = "3D · Isometrisch",
                    ColorA = 0xFFC53D,
                    ColorB = 0xE04A2E,
                    Rules = new[]
                    {
                        "Drück im richtigen Moment, um den Karton abzusetzen.",
                        "Was übersteht, wird abgeschnitten. Daneben? Zwei Kartons weg.",
                        "Ab drei perfekten Treffern in Folge wird dein Stapel wieder breiter."
                    },
                    Controls = new[] { K("Leertaste / Klick", "A", "Karton absetzen") },
                    BonusRule = "+2 für die längste perfekte Serie (mind. 4)",
                    Create = () => new Pizzaturm()
                },
                new MinigameInfo
                {
                    Key = "pixelpicasso",
                    Name = "Pixel-Picasso",
                    Tagline = "Malen aus dem Gedächtnis",
                    Perspective = "2D · Leinwand",
                    ColorA = 0xFF8FC4,
                    ColorB = 0x7A4DFF,
                    Rules = new[]
                    {
                        "Präg dir das Bild ein – nach sechs Sekunden ist es weg.",
                        "Male es so genau wie möglich nach.",
                        "Zwei Bilder, danach hängt alles in der Galerie."
                    },
                    Controls = new[]
                    {
                        K("Linke Maustaste", "R-Stick + RT", "Malen"), K("Rechte Maustaste", "LT", "Radieren"),
                        K("1–9 / Mausrad", "Steuerkreuz + A", "Farbe wählen"), K("Enter", "Steuerkreuz + A", "Fertig")
                    },
                    BonusRule = "+3 für ein perfektes Bild",
                    Create = () => new PixelPicasso()
                },
                new MinigameInfo
                {
                    Key = "fahndung",
                    Name = "Fahndung",
                    Tagline = "Irgendwo da drin ist er",
                    Perspective = "2D · Wimmelbild",
                    ColorA = 0xFFE066,
                    ColorB = 0xC2571A,
                    Rules = new[]
                    {
                        "Schau dir den Steckbrief an und finde die Person in der Menge.",
                        "Je schneller der Klick, desto mehr Punkte. Die ersten drei bekommen extra.",
                        "Falscher Klick: 5 Punkte weg und kurz gesperrt."
                    },
                    Controls = new[] { K("Maus + Klick", "R-Stick + RT", "Verhaften") },
                    BonusRule = "+2 für die meisten Erstfunde (mind. 2)",
                    Create = () => new Fahndung()
                },
                new MinigameInfo
                {
                    Key = "taktlos",
                    Name = "Taktlos",
                    Tagline = "Tanzen kann hier keiner",
                    Perspective = "3D-Bühne · Notenbahn",
                    ColorA = 0x3BF5C8,
                    ColorB = 0x7A2BE0,
                    Rules = new[]
                    {
                        "Drück die Pfeile genau dann, wenn sie die Linie erreichen.",
                        "Lange Serien verdoppeln deine Punkte.",
                        "Wildes Drücken kostet Punkte und die Serie."
                    },
                    Controls = new[] { K("← ↓ ↑ → oder A S W D", "Steuerkreuz / ABXY", "Pfeile") },
                    BonusRule = "+2 für die längste Serie, +3 fehlerfrei",
                    Create = () => new Taktlos()
                },
                new MinigameInfo
                {
                    Key = "kartoffel",
                    Name = "Heiße Kartoffel",
                    Tagline = "Bloß weg damit!",
                    Perspective = "3D · Draufsicht",
                    ColorA = 0xFF9A3D,
                    ColorB = 0xC22E2E,
                    Rules = new[]
                    {
                        "Wer eine glühende Kartoffel hat, rennt zu jemand anderem und gibt sie per Berührung weiter.",
                        "Platzt sie bei dir, verlierst du ein Leben.",
                        "Butterflecken sind rutschig. Sehr rutschig."
                    },
                    Controls = new[] { K("WASD", "L-Stick", "Laufen"), K("Shift / Leertaste", "X", "Hechten & Rempeln") },
                    BonusRule = "+2 für die meisten Übergaben (mind. 3)",
                    Create = () => new HeisseKartoffel()
                },
                new MinigameInfo
                {
                    Key = "kruemelgolf",
                    Name = "Krümelgolf",
                    Tagline = "Minigolf, aber alle gleichzeitig",
                    Perspective = "3D · Vogelperspektive",
                    ColorA = 0x7BE86A,
                    ColorB = 0x12909C,
                    Rules = new[]
                    {
                        "Alle schlagen gleichzeitig. Bälle dürfen sich wegrempeln.",
                        "Es zählt die Zeit bis ins Loch plus 2 Sekunden je Schlag.",
                        "Wasser kostet einen Strafschlag."
                    },
                    Controls = new[] { K("Maus ziehen & loslassen", "L-Stick + A halten", "Zielen und schlagen") },
                    BonusRule = "+3 für ein Hole-in-one",
                    Create = () => new Kruemelgolf()
                },
                new MinigameInfo
                {
                    Key = "lava",
                    Name = "Der Boden ist Lava",
                    Tagline = "Kinderzimmer-Klettern",
                    Perspective = "2,5D · Seitenansicht",
                    ColorA = 0xFF7A2E,
                    ColorB = 0x8E1E3A,
                    Rules = new[]
                    {
                        "Die Lava steigt – klettere, so schnell du kannst.",
                        "Rissige Bretter brechen, Kissen katapultieren dich, Eis ist rutschig.",
                        "Schubsen erlaubt. Der Letzte über der Lava gewinnt."
                    },
                    Controls = new[]
                    {
                        K("A / D", "L-Stick", "Laufen"), K("Leertaste / W", "A", "Springen (halten = höher)"), K("Shift", "X", "Schubsen")
                    },
                    BonusRule = "+2 für die meisten Bonbons (mind. 3)",
                    Create = () => new BodenIstLava()
                },
                new MinigameInfo
                {
                    Key = "huehner",
                    Name = "Hühnerhaufen",
                    Tagline = "Flattern, bis das Bild weg ist",
                    Perspective = "2D · Seitlicher Lauf",
                    ColorA = 0xFFD54A,
                    ColorB = 0x3BA0E0,
                    Rules = new[]
                    {
                        "Bleib im Bild! Hindernisse schieben dich zurück.",
                        "Auf andere Hühner springen gibt Schwung – und drückt sie runter.",
                        "Mais schiebt dich ein Stück nach vorn."
                    },
                    Controls = new[] { K("Leertaste / Klick", "A", "Flattern"), K("A / D", "L-Stick", "Bremsen / Beschleunigen") },
                    BonusRule = "+2 für den meisten Mais (mind. 4)",
                    Create = () => new Huehnerhaufen()
                },
                new MinigameInfo
                {
                    Key = "mama",
                    Name = "Mama kommt!",
                    Tagline = "Auf Socken zum Kühlschrank",
                    Perspective = "3D · Verfolgerkamera",
                    ColorA = 0x8F7BFF,
                    ColorB = 0x1E2A6E,
                    Rules = new[]
                    {
                        "Schleich nachts zum Kühlschrank. Geht das Licht an: Keinen Mucks!",
                        "Wer sich bewegt, muss zurück. Socken rutschen, Teppiche bremsen.",
                        "Rennen macht Lärm und weckt Mama früher. Schubsen ist fies, aber erlaubt."
                    },
                    Controls = new[]
                    {
                        K("WASD", "L-Stick", "Laufen"), K("Strg halten", "LT", "Schleichen"), K("Shift / Leertaste", "X", "Schubsen")
                    },
                    BonusRule = "+2, wenn du nie erwischt wirst",
                    Create = () => new MamaKommt()
                },
                new MinigameInfo
                {
                    Key = "sturzflug",
                    Name = "Sturzflug",
                    Tagline = "Reißleine? Gleich …",
                    Perspective = "3D · Blick nach unten",
                    ColorA = 0x7FD8FF,
                    ColorB = 0x3A3FD0,
                    Rules = new[]
                    {
                        "Flieg durch die Ringe: Gold zählt 3, der Erste bekommt 1 extra.",
                        "Ballons und Vögel bringen dich ins Trudeln.",
                        "Zieh die Reißleine so spät wie möglich – aber nicht zu spät!"
                    },
                    Controls = new[]
                    {
                        K("WASD", "L-Stick", "Steuern"), K("Shift halten", "X", "Sturzflug"), K("Leertaste", "A", "Reißleine (unter 260 m)")
                    },
                    BonusRule = "+2 für die tiefste Öffnung",
                    Create = () => new Sturzflug()
                }
            };
    }
}
