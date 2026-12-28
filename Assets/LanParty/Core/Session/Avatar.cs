namespace LanParty.Core
{
    /// <summary>Aussehen einer Spielfigur. Fünf Bytes, damit es in jede Statusmeldung passt.</summary>
    public struct Avatar
    {
        public byte Shape, Color, Hat, Eyes, Extra;

        public static readonly string[] Shapes = { "Bohne", "Würfel", "Birne", "Geist", "Kugel", "Toast" };

        public static readonly string[] Hats =
        {
            "Ohne", "Headset", "Propellerkappe", "Partyhut", "Krone", "Wikingerhelm", "Zylinder", "Kochmütze",
            "Hexenhut", "Cowboyhut", "Pudelmütze", "Katzenohren", "Hasenohren", "Pylon", "Pizzastück", "Kaktus",
            "Antennen", "Heiligenschein", "Badeente", "Glühbirne"
        };

        public static readonly string[] EyeStyles = { "Normal", "Fröhlich", "Müde", "Grimmig", "Zyklop", "Durchgeknallt", "Riesig", "Sonnenbrille" };
        public static readonly string[] Extras = { "Nichts", "Schnurrbart", "Fliege", "Schal", "Rucksack", "Umhang", "Wangenrot", "Zunge" };

        /// <summary>32 klar unterscheidbare Farben (0xRRGGBB) – im Raum ist jede Farbe nur einmal vergeben.</summary>
        public static readonly int[] Colors =
        {
            0xFF3B4E, 0x3D6BFF, 0xFFC21A, 0x2FD651, 0xFF4FA8, 0x22D8F5, 0xFF8A1F, 0x8B4DFF,
            0xA6F02C, 0xF7F7FF, 0x9A5A2C, 0xE03DF2, 0x12909C, 0xFFB3C4, 0x4A4F66, 0xFFE93B,
            0x2EE8A5, 0xA3203F, 0xB4DEFF, 0xCDBDFF, 0x1E8A4A, 0xFFCBA0, 0x2A3F9E, 0xD2F5AE,
            0x8A8A1E, 0xF5BCF5, 0x3BA0FF, 0x5A2A9E, 0xB9C0D4, 0xAEF2DD, 0x8E2A78, 0xFFF2B8
        };

        public static readonly string[] ColorNames =
        {
            "Tomate", "Blau", "Käse", "Grün", "Pink", "Türkis", "Orange", "Violett",
            "Limette", "Weiß", "Schoko", "Magenta", "Petrol", "Rosé", "Anthrazit", "Zitrone",
            "Minze", "Kirsche", "Babyblau", "Lavendel", "Wald", "Pfirsich", "Marine", "Pistazie",
            "Olive", "Orchidee", "Himmel", "Pflaume", "Silber", "Meerschaum", "Beere", "Vanille"
        };

        public static Avatar Random(Rng r) => new Avatar
            {
                Shape = (byte)r.Range(0, Shapes.Length), Color = (byte)r.Range(0, Colors.Length),
                Hat = (byte)r.Range(1, Hats.Length),
                Eyes = (byte)r.Range(0, EyeStyles.Length), Extra = (byte)(r.Chance(0.5f) ? 0 : r.Range(1, Extras.Length))
            };

        public Avatar Sanitized() => new Avatar
            {
                Shape = (byte)(Shape % Shapes.Length), Color = (byte)(Color % Colors.Length), Hat = (byte)(Hat % Hats.Length),
                Eyes = (byte)(Eyes % EyeStyles.Length), Extra = (byte)(Extra % Extras.Length)
            };

        public void Write(NetWriter w)
        {
            w.Byte(Shape);
            w.Byte(Color);
            w.Byte(Hat);
            w.Byte(Eyes);
            w.Byte(Extra);
        }

        public static Avatar Read(NetReader r) =>
            new Avatar { Shape = r.Byte(), Color = r.Byte(), Hat = r.Byte(), Eyes = r.Byte(), Extra = r.Byte() }.Sanitized();
    }
}
