using LanParty.Core;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;

namespace LanParty.Client
{
    /// <summary>Kleine Zeichnungen für Karten, Items und Emotes – aus Grundformen, ohne Bilddateien.</summary>
    public static class Icons
    {
        public static readonly string[] EmoteNames = { "Lachen", "Herz", "Wut", "Schock", "Cool", "Weinen", "Daumen", "Pizza" };

        private static Color H(int c, float a = 1) => Conv.Hex(c, a);

        public static void Emote(Painter p, int id, float x, float y, float r)
        {
            p.Push();
            p.Move(x, y);
            p.Scale(r / 50f);
            var ink = H(0x3A1C10);

            if (id == 1)
            {
                Heart(p, 0, 0, 44, H(0xFF3B5E));
                p.Pop();
                return;
            }
            if (id == 6)
            {
                p.Rect(-12, -8, 44, 46, H(0xFFD03B), 14);
                p.Push();
                p.Turn(-14);
                p.Rect(-14, -46, 22, 48, H(0xFFD03B), 11);
                p.Pop();
                for (int i = 0; i < 3; i++) p.Rect(8, -4 + i * 14, 26, 3, H(0xD9962A), 1.5f);
                p.Rect(-36, -4, 20, 42, H(0x3D6BFF), 6);
                p.Pop();
                return;
            }
            if (id == 7)
            {
                p.Tri(-40, -30, 40, -30, 0, 46, H(0xFFC94A));
                p.Rect(-46, -42, 92, 18, H(0xC9772E), 9);
                p.Circle(-14, -10, 9, H(0xD8352E));
                p.Circle(16, -12, 9, H(0xD8352E));
                p.Circle(0, 14, 8, H(0xD8352E));
                p.Pop();
                return;
            }
            var face = id == 2 ? H(0xFF5A3B) : H(0xFFD93B);
            p.Circle(0, 3, 46, Conv.Mix(face, Color.black, .25f));
            p.Circle(0, 0, 46, face);
            p.Ellipse(-14, -26, 16, 8, Color.white.A(.35f));

            switch (id)
            {
                case 0:
                    p.Arc(-17, -6, 10, 6, -90, 180, ink);
                    p.Arc(17, -6, 10, 6, -90, 180, ink);
                    p.Push();
                    p.Clip(-40, 6, 80, 50);
                    p.Circle(0, 6, 24, ink);
                    p.Pop();
                    p.Ellipse(0, 22, 13, 7, H(0xFF5F86));
                    p.Ellipse(-34, 2, 6, 9, H(0x5AD1FF));
                    p.Ellipse(34, 2, 6, 9, H(0x5AD1FF));
                    break;
                case 2:
                    p.Line(-30, -18, -8, -8, 7, ink);
                    p.Line(30, -18, 8, -8, 7, ink);
                    p.Circle(-17, 0, 6, ink);
                    p.Circle(17, 0, 6, ink);
                    p.Arc(0, 30, 14, 6, -60, 120, ink);
                    break;
                case 3:
                    p.Circle(-17, -8, 11, Color.white);
                    p.Circle(17, -8, 11, Color.white);
                    p.Circle(-17, -8, 5, ink);
                    p.Circle(17, -8, 5, ink);
                    p.Ellipse(0, 22, 11, 14, ink);
                    break;
                case 4:
                    p.Rect(-36, -18, 32, 20, ink, 7);
                    p.Rect(4, -18, 32, 20, ink, 7);
                    p.Rect(-8, -16, 16, 5, ink, 2);
                    p.Line(-30, -4, -20, -14, 4, Color.white.A(.6f));
                    p.Line(10, -4, 20, -14, 4, Color.white.A(.6f));
                    p.Arc(4, 8, 18, 6, 110, 110, ink);
                    break;
                case 5:
                    p.Arc(-17, -10, 9, 5, 90, 180, ink);
                    p.Arc(17, -10, 9, 5, 90, 180, ink);
                    p.Arc(0, 32, 14, 6, -60, 120, ink);
                    float t = Mathf.Repeat(Time.unscaledTime * 1.6f, 1);
                    p.Ellipse(-19, 4 + t * 24, 6, 9, H(0x3BB8FF, 1 - t * .6f));
                    p.Ellipse(19, 4 + Mathf.Repeat(t + .5f, 1) * 24, 6, 9, H(0x3BB8FF, .8f));
                    break;
            }
            p.Pop();
        }

        public static void Heart(Painter p, float x, float y, float s, Color c)
        {
            p.Circle(x - s * .42f, y - s * .22f, s * .47f, c);
            p.Circle(x + s * .42f, y - s * .22f, s * .47f, c);
            p.Quad(new Vector2(x, y - s * .28f), new Vector2(x + s * .83f, y + .02f * s), new Vector2(x, y + s * .88f),
                new Vector2(x - s * .83f, y + .02f * s), c);
            p.Ellipse(x - s * .46f, y - s * .36f, s * .14f, s * .1f, Color.white.A(.55f));
        }

        public static void Crown(Painter p, float x, float y, float s, Color c)
        {
            p.Quad(new Vector2(x - s, y + s * .55f), new Vector2(x - s * 1.05f, y - s * .45f), new Vector2(x - s * .42f, y + s * .12f),
                new Vector2(x - s * .3f, y + s * .55f), c);
            p.Quad(new Vector2(x + s, y + s * .55f), new Vector2(x + s * 1.05f, y - s * .45f), new Vector2(x + s * .42f, y + s * .12f),
                new Vector2(x + s * .3f, y + s * .55f), c);
            p.Tri(x - s * .6f, y + s * .55f, x, y - s * .8f, x + s * .6f, y + s * .55f, c);
            p.Rect(x - s, y + s * .4f, s * 2, s * .32f, c, s * .1f);
            p.Circle(x, y - s * .8f, s * .15f, c);
            p.Circle(x - s * 1.05f, y - s * .5f, s * .13f, c);
            p.Circle(x + s * 1.05f, y - s * .5f, s * .13f, c);
        }

        public static void Check(Painter p, float x, float y, float s, Color c, float thick = .28f)
        {
            p.Line(x - s * .55f, y + s * .05f, x - s * .12f, y + s * .48f, s * thick, c);
            p.Line(x - s * .12f, y + s * .48f, x + s * .62f, y - s * .42f, s * thick, c);
        }

        public static void Cross(Painter p, float x, float y, float s, Color c, float thick = .26f)
        {
            p.Line(x - s * .5f, y - s * .5f, x + s * .5f, y + s * .5f, s * thick, c);
            p.Line(x - s * .5f, y + s * .5f, x + s * .5f, y - s * .5f, s * thick, c);
        }

        public static void Wifi(Painter p, float x, float y, float s, int ping)
        {
            var c = ping < 30 ? Pal.Lime : ping < 90 ? Pal.Yellow : Pal.Red;
            int n = ping < 30 ? 3 : ping < 90 ? 2 : 1;
            for (int i = 0; i < 3; i++)
                p.Rect(x + i * s * .36f, y + s * .5f - (i + 1) * s * .33f, s * .25f, (i + 1) * s * .33f, i < n ? c : Color.white.A(.18f), s * .06f);
        }

        /// <summary>Titelbild eines Minispiels für die Voting-Karten; (x, y) = Mitte, s = halbe Größe.</summary>
        public static void Game(Painter p, int id, float x, float y, float s, float t)
        {
            p.Push();
            p.Move(x, y);
            p.Scale(s / 100f);
            var ink = Pal.Ink;

            switch (MinigameRegistry.Get(id)?.Key)
            {
                case "keksbruch":
                    Cookie(p, -34, -18, 46, 1);
                    Cookie(p, 44, 10, 44, 2);
                    p.Push();
                    p.Move(-10, 58 + Mathf.Sin(t * 3) * 5);
                    p.Turn(14 + Mathf.Sin(t * 2) * 8);
                    Cookie(p, 0, 0, 34, 3);
                    p.Pop();
                    for (int i = 0; i < 5; i++) p.Circle(-60 + i * 30, 88 + Mathf.Sin(t * 4 + i) * 5, 4, H(0x9A5A2C));
                    break;
                case "vollbesetzt":
                    for (int i = 0; i < 4; i++) p.Arc(-75 + i * 50, 78, 28, 9, 90, 180, Color.white.A(.7f));
                    p.Ellipse(0, 40, 74, 34, H(0xD93A5A));
                    p.Ellipse(0, 32, 74, 34, H(0xFF5F7E));
                    p.Ellipse(0, 32, 40, 17, H(0x2A6CF0));
                    p.Title("3", 0, 30, 50, Color.white);
                    Duck(p, 0, -34 + Mathf.Sin(t * 2.4f) * 6, .9f);
                    break;
                case "kurvenkoller":
                    {
                        Snake(p, H(0x35E8FF), 0, t);
                        Snake(p, H(0xFFE93B), 2.1f, t);
                        Snake(p, H(0xFF4FA8), 4.2f, t);
                        break;
                    }
                case "schreibtischgp":
                    p.Push();
                    p.Turn(-10);
                    p.Rect(-66, -14, 132, 44, H(0xB01E3A), 18);
                    p.Rect(-62, -20, 124, 42, H(0xFF4656), 18);
                    p.Rect(-28, -48, 64, 40, H(0xFF4656), 16);
                    p.Rect(-20, -42, 22, 24, H(0xBFEFFF), 6);
                    p.Rect(8, -42, 20, 24, H(0xBFEFFF), 6);
                    p.Circle(-36, 28, 19, ink);
                    p.Circle(38, 28, 19, ink);
                    p.Circle(-36, 28, 8, Color.white);
                    p.Circle(38, 28, 8, Color.white);
                    p.Pop();
                    for (int i = 0; i < 3; i++)
                        p.Line(-100 - 14 * Mathf.Repeat(t * 3 + i * .3f, 1), -8 + i * 20, -78, -8 + i * 20, 5, Color.white.A(.7f));
                    break;
                case "schafspelz":
                    Sheep(p, -30, 12, .95f, false);
                    Sheep(p, 44, 34, .72f, true);
                    p.Circle(-62, 74, 7, H(0x9BF23B));
                    p.Circle(-52, 68, 7, H(0x9BF23B));
                    p.Circle(-52, 80, 7, H(0x9BF23B));
                    break;
                case "schneeball":
                    p.Circle(0, 40, 50, Color.white);
                    p.Circle(0, -26, 34, Color.white);
                    p.Circle(-11, -34, 5, ink);
                    p.Circle(11, -34, 5, ink);
                    p.Tri(0, -26, 0, -16, 34, -18, Pal.Orange);
                    p.Circle(0, 24, 5, ink);
                    p.Circle(0, 46, 5, ink);
                    p.Rect(-26, -78, 52, 24, ink, 4);
                    p.Rect(-40, -58, 80, 9, ink, 4);
                    p.Circle(64 - 20 * Mathf.Repeat(t, 1), -60 + 30 * Mathf.Repeat(t, 1), 13, Color.white);
                    break;
                case "pizzaturm":
                    for (int i = 0; i < 5; i++)
                    {
                        float dx = i == 4 ? Mathf.Sin(t * 2.4f) * 34 : (i * 37 % 13) - 6;
                        Box(p, dx, 66 - i * 30, 62);
                    }
                    break;
                case "pixelpicasso":
                    {
                        var c = PixelMotive.Cells(0);
                        float u = 13;
                        p.Rect(-88, -88, 176, 176, H(0x9A5A2C), 10);
                        p.Rect(-80, -80, 160, 160, Color.white, 4);
                        for (int i = 0; i < 144; i++)
                            if (c[i] != 0 && i < 144 * Mathf.Repeat(t * .35f, 1.5f))
                                p.Rect(-78 + i % 12 * u, -78 + i / 12 * u, u + .5f, u + .5f, H(PixelMotive.Palette[c[i]]));
                        break;
                    }
                case "fahndung":
                    p.Rect(-66, -88, 132, 176, H(0xF5E3B8), 6);
                    p.Title("GESUCHT", 0, -66, 25, H(0x8A3B1C), Align.Center, 0);
                    p.Rect(-46, -48, 92, 88, H(0xDDBF85), 4);
                    p.Sprite(IconAtlas.Get(new Avatar { Shape = 0, Color = 5, Hat = 6, Eyes = 5, Extra = 1 }, true), -46, -48, 92, 92, Color.white);
                    p.Title("???", 0, 62, 26, H(0x8A3B1C), Align.Center, 0);
                    p.Ring(38 + Mathf.Cos(t * 1.6f) * 18, 30 + Mathf.Sin(t * 1.6f) * 18, 30, 9, ink);
                    p.Line(60 + Mathf.Cos(t * 1.6f) * 18, 52 + Mathf.Sin(t * 1.6f) * 18, 82 + Mathf.Cos(t * 1.6f) * 18, 74 + Mathf.Sin(t * 1.6f) * 18,
                        13, ink);
                    break;
                case "taktlos":
                    for (int i = 0; i < 4; i++)
                    {
                        float yy = Mathf.Repeat(t * .55f + i * .29f, 1);
                        Arrow(p, i, -66 + i * 44, 88 - yy * 170, 19, ArrowColor(i).A(Mathf.Clamp01(yy * 5)));
                        Arrow(p, i, -66 + i * 44, -74, 19, Color.white.A(.35f));
                    }
                    break;
                case "kartoffel":
                    {
                        float w = 1 + Mathf.Sin(t * 12) * .03f;
                        p.Push();
                        p.Scale(w);
                        p.Shadow(-50, -34, 100, 84, Pal.Orange.A(.7f), 50, 34);
                        p.Push();
                        p.Turn(-12);
                        p.Ellipse(0, 10, 66, 46, H(0xA8541E));
                        p.Ellipse(0, 4, 64, 44, H(0xD98A3A));
                        p.Ellipse(-24, -12, 7, 4, H(0x8A4A1C));
                        p.Ellipse(26, 14, 8, 4, H(0x8A4A1C));
                        p.Ellipse(10, -20, 5, 3, H(0x8A4A1C));
                        p.Pop();
                        p.Pop();
                        for (int i = 0; i < 3; i++)
                            Flame(p, -36 + i * 36, -44 - Mathf.Abs(Mathf.Sin(t * 5 + i)) * 12, 18);
                        break;
                    }
                case "kruemelgolf":
                    p.Ellipse(0, 60, 86, 28, H(0x2E8F4A));
                    p.Ellipse(0, 56, 86, 28, H(0x5BD46A));
                    p.Ellipse(22, 56, 18, 7, ink);
                    p.Line(22, 54, 22, -70, 6, Color.white);
                    {
                        float f = Mathf.Sin(t * 4) * 5;
                        p.Tri(24, -72, 24, -30, 78, -52 + f, Pal.Red);
                    }
                    {
                        float b = Mathf.Repeat(t * .7f, 1);
                        p.Circle(-76 + b * 96, 44 - Mathf.Sin(b * 3.14f) * 46, 12, Color.white);
                    }
                    break;
                case "lava":
                    for (int i = 0; i < 3; i++) p.Rect(-80 + i * 46, 24 - i * 44, 68, 16, H(0xB8763A), 6);
                    p.Rect(-100, 58, 200, 60, H(0xFF5A1F), 0);
                    for (int i = 0; i < 6; i++)
                        p.Circle(-84 + i * 34, 62 + Mathf.Sin(t * 3 + i * 1.3f) * 7, 20, H(i % 2 == 0 ? 0xFF8A2E : 0xFF5A1F));
                    {
                        float j = Mathf.Abs(Mathf.Sin(t * 2.6f));
                        p.Sprite(IconAtlas.Get(new Avatar { Shape = 0, Color = 8, Hat = 11, Eyes = 6 }), 0, -70 - j * 34, 62, 62, Color.white);
                    }
                    break;
                case "huehner": Chicken(p, -8, Mathf.Sin(t * 4) * 12, 1.25f, Color.white, t, true); break;
                case "mama":
                    p.Rect(-88, -88, 176, 176, H(0x161040), 14);
                    p.Rect(-6, -66, 74, 154, H(0xFFE9A0), 4);
                    p.Tri(-6, 88, 68, 88, -88, 88, H(0xFFE9A0, .5f));
                    p.Ellipse(32, 34, 25, 54, ink);
                    p.Circle(32, -26, 20, ink);
                    p.Circle(32, -48, 11, ink);
                    p.Circle(24, -28, 3.5f, Pal.Red);
                    p.Circle(40, -28, 3.5f, Pal.Red);
                    p.Title("!", -46, -20, 70, Pal.Yellow);
                    break;
                case "sturzflug":
                    p.Quad(new Vector2(-58, -30), new Vector2(0, 40), new Vector2(0, 40), new Vector2(58, -30), Color.white.A(.25f));
                    for (int i = 0; i < 4; i++)
                    {
                        float a0 = -70 + i * 35;
                        p.Arc(0, -26, 34, 66, a0, 36, i % 2 == 0 ? Pal.Red : Color.white);
                    }
                    p.Line(-60, -24, 0, 48, 3, ink);
                    p.Line(60, -24, 0, 48, 3, ink);
                    p.Line(0, -24, 0, 48, 3, ink);
                    p.Sprite(IconAtlas.Get(new Avatar { Shape = 4, Color = 6, Hat = 0, Eyes = 5 }), -30, 34, 60, 60, Color.white);
                    break;
                default: p.Title("?", 0, 0, 120, Color.white); break;
            }
            p.Pop();
        }

        private static void Cookie(Painter p, float x, float y, float r, int seed)
        {
            p.Push();
            p.Move(x, y);
            Hex(p, 0, 6, r, H(0x8A4A1C));
            Hex(p, 0, 0, r, H(0xD99A52));
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.9f + seed;
                p.Circle(Mathf.Cos(a) * r * .5f, Mathf.Sin(a * 1.3f) * r * .5f, r * .12f, H(0x5A2E14));
            }
            p.Pop();
        }

        private static readonly Vector2[] _hex = new Vector2[6];

        public static void Hex(Painter p, float x, float y, float r, Color c)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60 + 30) * Mathf.Deg2Rad;
                _hex[i] = new Vector2(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r);
            }
            p.Poly(_hex, c);
        }

        public static void Duck(Painter p, float x, float y, float s)
        {
            p.Push();
            p.Move(x, y);
            p.Scale(s);
            p.Ellipse(0, 18, 38, 24, H(0xFFD52E));
            p.Tri(-34, 8, -52, -10, -16, 6, H(0xFFD52E));
            p.Circle(20, -14, 21, H(0xFFD52E));
            p.Ellipse(46, -10, 13, 6, Pal.Orange);
            p.Circle(26, -20, 4, Pal.Ink);
            p.Ellipse(-6, 18, 17, 11, H(0xF2B81E));
            p.Pop();
        }

        private static void Snake(Painter p, Color c, float ph, float t)
        {
            Vector2 last = Vector2.zero;
            for (int i = 0; i <= 26; i++)
            {
                float k = i / 26f;
                float a = ph + k * 3.6f + t * .5f;
                float r = 24 + 52 * Mathf.Abs(Mathf.Sin(k * 2.6f + ph));
                var q = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                if (i > 0 && i != 14) p.Line(last, q, 9, c);
                last = q;
            }
            p.Circle(last.x, last.y, 10, Color.white);
        }

        public static void Sheep(Painter p, float x, float y, float s, bool sus)
        {
            p.Push();
            p.Move(x, y);
            p.Scale(s);
            for (int i = 0; i < 4; i++) p.Rect(-34 + i * 18, 28, 9, 30, Pal.Ink, 4);
            for (int i = 0; i < 9; i++)
            {
                float a = i * .698f;
                p.Circle(Mathf.Cos(a) * 32, Mathf.Sin(a) * 20, 22, Color.white);
            }
            p.Ellipse(0, 0, 40, 28, Color.white);
            p.Ellipse(-42, -8, 17, 21, Pal.Ink);
            p.Circle(-48, -12, 5, Color.white);
            p.Circle(-37, -12, 5, Color.white);
            p.Circle(sus ? -46 : -49, -12, 2.4f, Pal.Ink);
            p.Circle(sus ? -35 : -38, -12, 2.4f, Pal.Ink);
            if (sus)
            {
                p.Line(-54, -22, -44, -18, 4, Pal.Red);
                p.Line(-31, -22, -41, -18, 4, Pal.Red);
            }
            p.Pop();
        }

        private static void Box(Painter p, float x, float y, float w)
        {
            var a = new Vector2(x, y - 18);
            var b = new Vector2(x + w, y);
            var c = new Vector2(x, y + 18);
            var d = new Vector2(x - w, y);
            p.Quad(d, c, c + new Vector2(0, 14), d + new Vector2(0, 14), H(0xC98A4A));
            p.Quad(c, b, b + new Vector2(0, 14), c + new Vector2(0, 14), H(0xA86A30));
            p.Quad(a, b, c, d, H(0xEAB877));
            p.Ellipse(x, y, w * .3f, 6, H(0xD8352E));
        }

        public static Color ArrowColor(int i) => i == 0 ? Pal.Pink : i == 1 ? Pal.Cyan : i == 2 ? Pal.Yellow : Pal.Lime;

        /// <summary>Pfeil: 0 links, 1 runter, 2 hoch, 3 rechts.</summary>
        public static void Arrow(Painter p, int dir, float x, float y, float s, Color c)
        {
            p.Push();
            p.Move(x, y);
            p.Turn(dir == 0 ? -90 : dir == 1 ? 180 : dir == 2 ? 0 : 90);
            p.Tri(0, -s, s * .95f, s * .1f, -s * .95f, s * .1f, c);
            p.Rect(-s * .38f, -s * .05f, s * .76f, s * .98f, c, s * .14f);
            p.Pop();
        }

        public static void Flame(Painter p, float x, float y, float s)
        {
            p.Circle(x, y + s * .3f, s * .7f, H(0xFF6A1F));
            p.Tri(x - s * .66f, y + s * .1f, x, y - s * 1.3f, x + s * .66f, y + s * .1f, H(0xFF6A1F));
            p.Circle(x, y + s * .45f, s * .42f, H(0xFFD93B));
            p.Tri(x - s * .4f, y + s * .3f, x, y - s * .5f, x + s * .4f, y + s * .3f, H(0xFFD93B));
        }

        /// <summary>Huhn in Seitenansicht (Blick nach rechts).</summary>
        public static void Chicken(Painter p, float x, float y, float s, Color body, float t, bool flap)
        {
            p.Push();
            p.Move(x, y);
            p.Scale(s);
            var dark = Conv.Mix(body, Pal.Ink, .22f);
            p.Line(-6, 34, -10, 50, 5, Pal.Orange);
            p.Line(10, 34, 8, 50, 5, Pal.Orange);
            p.Tri(-30, 2, -62, -26, -44, 18, dark);
            p.Tri(-30, 8, -66, -4, -36, 24, body);
            p.Ellipse(0, 10, 42, 32, body);
            p.Circle(28, -18, 22, body);
            p.Circle(22, -42, 8, Pal.Red);
            p.Circle(32, -44, 9, Pal.Red);
            p.Circle(41, -38, 7, Pal.Red);
            p.Tri(46, -22, 68, -14, 46, -8, Pal.Orange);
            p.Ellipse(46, -2, 6, 9, Pal.Red);
            p.Circle(35, -22, 7, Color.white);
            p.Circle(37, -22, 3.6f, Pal.Ink);
            float w = flap ? Mathf.Sin(t * 26) * 34 : 6;
            p.Push();
            p.Move(-4, 4);
            p.Turn(-w);
            p.Ellipse(-12, 4, 26, 14, dark);
            p.Pop();
            p.Pop();
        }
    }
}
