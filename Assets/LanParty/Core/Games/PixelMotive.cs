namespace LanParty.Core
{
    /// <summary>Selbst gezeichnete 12×12-Motive für Pixel-Picasso.</summary>
    public static class PixelMotive
    {
        public const int Size = 12;

        /// <summary>. weiß, k schwarz, r rot, o orange, y gelb, g grün, b blau, c hellblau, m rosa, n braun, a grau</summary>
        public const string Letters = ".kroygbcmna";

        public static readonly int[] Palette =
        {
            0xFFFFFF, 0x2B2438, 0xFF3B4E, 0xFF8A1F, 0xFFD93B, 0x2FC94F, 0x3563FF, 0x5AD1FF, 0xFF8FC4, 0x9A5A2C, 0x9AA3B8
        };

        public static readonly (string Name, string[] Rows)[] All =
        {
            ("Herz", new[]
            {
                "............",
                "..rr....rr..",
                ".rrrr..rrrr.",
                "rrmmrrrrrrrr",
                "rrmrrrrrrrrr",
                "rrrrrrrrrrrr",
                "rrrrrrrrrrrr",
                ".rrrrrrrrrr.",
                "..rrrrrrrr..",
                "...rrrrrr...",
                "....rrrr....",
                ".....rr....."
            }),
            ("Gespenst", new[]
            {
                "...aaaaaa...",
                "..acccccca..",
                ".acccccccca.",
                ".ackkcckkca.",
                ".ackkcckkca.",
                ".acccccccca.",
                ".accmkkmcca.",
                ".accckkccca.",
                ".acccccccca.",
                ".acccccccca.",
                ".acaccaacca.",
                "..a.aa..aa.."
            }),
            ("Fliegenpilz", new[]
            {
                "............",
                "....rrrr....",
                "..rr..rrrr..",
                ".rrr..rr..r.",
                ".rrrrrrr..r.",
                "rr..rrrrrrrr",
                "rr..rrrr..rr",
                "rrrrrrrr..rr",
                "...yyyyyy...",
                "...ykyyky...",
                "...yyyyyy...",
                "gggggggggggg"
            }),
            ("Badeente", new[]
            {
                "............",
                "...yyyy.....",
                "..yyyyyy....",
                "..ykyyyy....",
                "oooyyyyy....",
                "oooyyyyy...y",
                "...yyyy...yy",
                "..yyyyyyyyyy",
                ".yyyyooyyyyy",
                ".yyyyyyyyyy.",
                "cccccccccccc",
                "bcbbcbbcbbcb"
            }),
            ("Katze", new[]
            {
                ".k........k.",
                ".kk......kk.",
                ".kok....kok.",
                ".kookkkkook.",
                ".kooooooook.",
                "koogoooogook",
                "kookoooookok",
                "koooommooook",
                ".kookookook.",
                ".kookkkkook.",
                "..kooooook..",
                "...kkkkkk..."
            }),
            ("Pizzastück", new[]
            {
                "nnnnnnnnnnnn",
                "nnoooooooonn",
                ".yyyyyyyyyy.",
                ".yrryyyyyyy.",
                "..rryygyrr..",
                "..yyyyyyrr..",
                "...ygyyyy...",
                "...yyrryy...",
                "....yrry....",
                "....yyyy....",
                ".....yy.....",
                ".....yy....."
            }),
            ("Kaktus", new[]
            {
                ".....mm.....",
                "....mggm....",
                "....gggg....",
                "g...gggg....",
                "gg..gggg..g.",
                "gg..gggg.gg.",
                "gggggggg.gg.",
                ".ggggggggggg",
                "....gggggg..",
                "...nnnnnn...",
                "...noooon...",
                "....nnnn...."
            }),
            ("Roboter", new[]
            {
                ".....r......",
                ".....k......",
                "..aaaaaaaa..",
                "..accaacca..",
                "..acbaabca..",
                "..aaaaaaaa..",
                "..akkkkkka..",
                "..aaaaaaaa..",
                "....aaaa....",
                "bbbbbbbbbbbb",
                "b.bbryygbb.b",
                "a.bbbbbbbb.a"
            }),
            ("Fisch", new[]
            {
                "............",
                "............",
                "...oooooo..o",
                "..oooooooooo",
                ".ookooyoooo.",
                "oo..ooyoooo.",
                "oooooyyooo..",
                ".ooooyoooooo",
                "..oooooooooo",
                "...oooooo..o",
                "....yy......",
                "............"
            }),
            ("Rakete", new[]
            {
                ".....rr.....",
                "....rrrr....",
                "....aaaa....",
                "...aabbaa...",
                "...abccba...",
                "...aabbaa...",
                "...aaaaaa...",
                "...aaaaaa...",
                "..raaaaaar..",
                ".rraaaaaarr.",
                ".rr.oyyo.rr.",
                "....yooy...."
            }),
            ("Eistüte", new[]
            {
                "....mmmm....",
                "...mmmmmm...",
                "..mm.mmmmm..",
                "..mmmmmmrm..",
                ".cccccccccc.",
                ".ccccrccccc.",
                ".cccccccccc.",
                "..oooooooo..",
                "..onoonono..",
                "...oonoon...",
                "....noon....",
                ".....oo....."
            }),
            ("Kirschen", new[]
            {
                ".......ggg..",
                "......ngggg.",
                ".....n.ngg..",
                "....n...n...",
                "...n....n...",
                "..n......n..",
                ".rrr....rrr.",
                "rrrrr..rrrrr",
                "r.rrr..r.rrr",
                "rrrrr..rrrrr",
                ".rrr....rrr.",
                "............"
            }),
            ("Burger", new[]
            {
                "............",
                "...oooooo...",
                "..ooyooyoo..",
                ".ooooooyooo.",
                ".oyoooooooo.",
                "gggggggggggg",
                ".rrrrrrrrrr.",
                "nnnnnnnnnnnn",
                "yynnyyynnyyy",
                ".oooooooooo.",
                ".oooooooooo.",
                "............"
            }),
            ("Krone", new[]
            {
                "............",
                "r....rr....r",
                "y....yy....y",
                "yy..yyyy..yy",
                "yyyyyyyyyyyy",
                "yyyyyyyyyyyy",
                "yybyyrryybyy",
                "yyyyyrryyyyy",
                "yyyyyyyyyyyy",
                "oooooooooooo",
                "yyyyyyyyyyyy",
                "............"
            }),
            ("Bombe", new[]
            {
                "........oy..",
                ".......no.r.",
                "......n.....",
                "....kkk.....",
                "..kkkkkkk...",
                ".kk..kkkkk..",
                ".k..kkkkkk..",
                "kk.kkkkkkkk.",
                "kkkkkkkkkkk.",
                ".kkkkkkkkk..",
                ".kkkkkkkkk..",
                "..kkkkkkk..."
            }),
            ("Pinguin", new[]
            {
                "...kkkkkk...",
                "..kkkkkkkk..",
                "..k..kk..k..",
                "..k.kkkk.k..",
                "..kk.oo.kk..",
                ".kk..oo..kk.",
                "kkk......kkk",
                "k.k......k.k",
                "k.k......k.k",
                "..kk....kk..",
                "...kkkkkk...",
                "..ooo..ooo.."
            }),
            ("Haus", new[]
            {
                ".....rr..aa.",
                "....rrrr.aa.",
                "...rrrrrraa.",
                "..rrrrrrrra.",
                ".rrrrrrrrrr.",
                "rrrrrrrrrrrr",
                ".yyyyyyyyyy.",
                ".yccyyyynny.",
                ".yccyyyynny.",
                ".yyyyyyynny.",
                ".yyyyyyynny.",
                "gggggggggggg"
            }),
            ("Schnecke", new[]
            {
                "............",
                ".k.k........",
                ".k.k..mmmm..",
                ".oooommmmmm.",
                "okookmmrrmmm",
                "ooookmrmmrmm",
                ".oookmrmrrmm",
                ".ooooomrmmmm",
                "..ooooommmm.",
                "..oooooooooo",
                ".ooooooooooo",
                "............"
            }),
            ("Blume", new[]
            {
                "....mmm.....",
                "..mmmmmmm...",
                "..mmyyymm...",
                ".mmmyyymmm..",
                "..mmyyymm...",
                "..mmmmmmm...",
                "....mgm.....",
                ".gg..g..gg..",
                "..gg.g.gg...",
                "...ggggg....",
                ".....g......",
                "nnnnnnnnnnnn"
            }),
            ("Kaffeetasse", new[]
            {
                "...a..a.....",
                "..a..a..a...",
                "...a..a.....",
                "............",
                ".bbbbbbbb...",
                ".bnnnnnnbbb.",
                ".bbbbbbbb.b.",
                ".bbyybbbb.b.",
                ".bbyybbbbb..",
                ".bbbbbbbb...",
                "..bbbbbb....",
                "aaaaaaaaaa.."
            }),
            ("Alien", new[]
            {
                "..g......g..",
                "...g....g...",
                "..gggggggg..",
                ".gg.gggg.gg.",
                ".gk.gggg.kg.",
                "gggggggggggg",
                "g.gggggggg.g",
                "g.gkkkkkkg.g",
                "..ggrrrrgg..",
                "...gggggg...",
                "..gg....gg..",
                ".gg......gg."
            }),
            ("Möhre", new[]
            {
                ".......g.gg.",
                "........ggg.",
                ".......ggggg",
                "......oogg..",
                ".....oooog..",
                "....oonooo..",
                "...oooooo...",
                "..ooonoo....",
                ".ooooo......",
                ".oonoo......",
                "ooo.........",
                "oo.........."
            }),
            ("Gamepad", new[]
            {
                "............",
                "............",
                "..kkkkkkkk..",
                ".kkakkkkrkk.",
                ".kaaakkbkgk.",
                "kkkakkkkykkk",
                "kkkkkkkkkkkk",
                "kkkkaakaakkk",
                "kkkaakkkaakk",
                "kkk......kkk",
                ".kk......kk.",
                "............"
            }),
            ("Zaubertrank", new[]
            {
                ".....nn.....",
                "....nnnn....",
                "....aaaa....",
                ".....ca.....",
                "....caca....",
                "...c....a...",
                "..cggggggca.",
                ".cggyggggga.",
                ".cgggggygga.",
                ".cgygggggga.",
                "..cgggggga..",
                "...aaaaaa..."
            })
        };

        private static byte[][] _cells;

        public static byte[] Cells(int motif)
        {
            if (_cells == null)
            {
                var all = new byte[All.Length][];
                for (int m = 0; m < All.Length; m++)
                {
                    var c = new byte[Size * Size];
                    var rows = All[m].Rows;
                    for (int y = 0; y < Size; y++)
                        for (int x = 0; x < Size; x++)
                            c[y * Size + x] = (byte)System.Math.Max(0, Letters.IndexOf(rows[y][x]));
                    all[m] = c;
                }
                _cells = all;
            }
            return _cells[motif];
        }
    }
}
