using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Requisiten für die Kulissen. Jede Funktion baut ein Modell an der aktuellen Position des MeshKit (Boden = y 0).</summary>
    public static class Props
    {
        private static Vector2 P(float x, float y) => new Vector2(x, y);

        /// <summary>Hilfe: Teil relativ zur aktuellen Matrix bauen und Matrix danach zurücksetzen.</summary>
        private static MeshKit In(MeshKit k, float x, float y, float z, float rx = 0, float ry = 0, float rz = 0)
        {
            k.Push();
            k.Move(x, y, z);
            if (rx != 0 || ry != 0 || rz != 0) k.Rot(rx, ry, rz);
            return k;
        }

        public static void Monitor(MeshKit k, int screen, float w = 1.5f, float glow = 1.1f, int frame = 0x231B3A)
        {
            float h = w * .6f;
            In(k.Paint(frame), 0, .03f, 0).Box(w * .45f, .05f, w * .26f, .02f).Pop();
            In(k, 0, .22f, .03f).Box(w * .08f, .4f, .06f, .02f).Pop();
            In(k, 0, .3f + h / 2, 0).Box(w, h, .09f, .035f).Pop();
            In(k.Paint(screen, 0, glow), 0, .3f + h / 2, -.046f).Box(w * .93f, h * .88f, .01f, 0).Pop();

            // Andeutung eines Spiels auf dem Bildschirm
            In(k.Paint(Conv.Mix(Conv.Hex(screen), Color.white, .45f), 0, glow), -w * .2f, .3f + h * .4f, -.054f).Box(w * .26f, h * .3f, .006f,
                0).Pop();
            In(k.Paint(Conv.Mix(Conv.Hex(screen), Color.black, .4f), 0, glow * .6f), w * .17f, .3f + h * .62f, -.054f).Box(w * .34f, h * .1f, .006f,
                0).Pop();
            In(k, w * .12f, .3f + h * .42f, -.054f).Box(w * .24f, h * .08f, .006f, 0).Pop();
        }

        public static void Keyboard(MeshKit k, float w = 1f, int body = 0x2A2340, bool rgb = true, float hue = 0)
        {
            In(k.Paint(body), 0, .035f, 0, -3).Box(w, .05f, w * .34f, .02f).Pop();
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 12; c++)
                {
                    if (rgb) k.Paint(Conv.Hue(hue + c / 12f, .65f, 1f), 0, .5f);
                    else k.Paint(0xEDE9FA);
                    In(k, (c - 5.5f) * w * .078f, .07f + r * .004f, (r - 1.5f) * w * .075f).Box(w * .064f, .03f, w * .06f, .008f, 1).Pop();
                }
        }

        public static void Mouse(MeshKit k, int c = 0x2A2340, float s = 1)
        {
            In(k.Paint(c), 0, .05f * s, 0).Ellipsoid(.1f * s, .07f * s, .17f * s, 14, 8).Pop();
            In(k.Paint(0x35E8FF, 0, 1.2f), 0, .115f * s, .08f * s).Ellipsoid(.015f * s, .012f * s, .03f * s, 8, 6).Pop();
        }

        public static void Mug(MeshKit k, int c, float s = 1, int fill = 0x5A3216)
        {
            k.Push();
            k.Scale(s);
            k.Paint(c).Lathe(new[] { P(0, 0), P(.3f, 0), P(.33f, .04f), P(.34f, .75f), P(.32f, .78f), P(.29f, .75f), P(.29f, .66f), P(0, .66f) }, 24);
            k.Paint(fill).Push().Move(0, .665f, 0).Cyl(.285f, .285f, .01f, 20, 0).Pop();
            k.Paint(c).Push().Move(.36f, .4f, 0).Rot(90, 0, 0).Torus(.19f, .05f, 18, 8, -100, 100).Pop();
            k.Pop();
        }

        public static void Can(MeshKit k, int c, float s = 1)
        {
            k.Push();
            k.Scale(s);
            k.Paint(0xC9CEDB).Cyl(.13f, .13f, .5f, 18, .03f);
            k.Paint(c, 0, .08f).Push().Move(0, .05f, 0).Cyl(.134f, .134f, .4f, 18, .005f).Pop();
            k.Paint(0xFFFFFF, 0, .2f).Push().Move(0, .18f, 0).Cyl(.1365f, .1365f, .12f, 18, .002f).Pop();
            k.Pop();
        }

        public static void PizzaBox(MeshKit k, float w = 1f, bool open = false)
        {
            In(k.Paint(0xE3B27A), 0, .055f, 0).Box(w, .11f, w, .015f).Pop();
            In(k.Paint(0xD8352E), 0, .113f, 0).Cyl(w * .3f, w * .3f, .004f, 24, 0).Pop();
            if (!open) return;
            In(k.Paint(0xF0C48C), 0, .11f, w * .5f, -115).Move(0, .02f, w * .5f).Box(w, .03f, w, .01f).Pop();
            Pizza(In(k, 0, .11f, 0), w * .43f);
            k.Pop();
        }

        public static MeshKit Pizza(MeshKit k, float r)
        {
            k.Paint(0xC9772E).Cyl(r, r, .05f, 28, .02f);
            k.Paint(0xFFC94A).Push().Move(0, .03f, 0).Cyl(r * .88f, r * .88f, .035f, 26, .01f).Pop();
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.4f, d = r * (.2f + .08f * i);
                k.Paint(0xD8352E).Push().Move(Mathf.Cos(a) * d, .06f, Mathf.Sin(a) * d).Cyl(r * .13f, r * .13f, .015f, 12, .004f).Pop();
            }
            return k;
        }

        public static void Tower(MeshKit k, int accent, float s = 1, int body = 0x1E1833)
        {
            k.Push();
            k.Scale(s);
            In(k.Paint(body), 0, .62f, 0).Box(.52f, 1.24f, 1.1f, .04f).Pop();
            In(k.Paint(accent, 0, 1.3f), -.262f, .62f, 0).Box(.006f, 1.02f, .9f, 0).Pop();
            for (int i = 0; i < 2; i++)
            {
                In(k.Paint(accent, 0, 1.8f), 0, .42f + i * .44f, -.556f, 90).Torus(.16f, .022f, 24, 8).Pop();
                In(k.Paint(0x3A3058), 0, .42f + i * .44f, -.553f, 90).Cyl(.05f, .05f, .02f, 12, .005f).Pop();
            }
            In(k.Paint(0xFFFFFF, 0, 1.5f), .16f, 1.14f, -.555f).Box(.05f, .05f, .01f, .005f).Pop();
            k.Pop();
        }

        public static void Chair(MeshKit k, int c)
        {
            In(k.Paint(0x1B1530), 0, .04f, 0);
            for (int i = 0; i < 5; i++) k.Push().Rot(0, i * 72, 0).Move(0, 0, .22f).Box(.07f, .05f, .44f, .02f).Pop();
            k.Pop();
            In(k, 0, .05f, 0).Cyl(.04f, .04f, .42f, 10, .01f).Pop();
            In(k.Paint(c), 0, .53f, 0).Box(.62f, .14f, .6f, .06f).Pop();
            In(k, 0, 1.02f, -.29f, -8).Box(.58f, .95f, .13f, .06f).Pop();
            In(k.Paint(0x1B1530), 0, 1.02f, -.22f, -8).Box(.2f, .85f, .06f, .03f).Pop();
            In(k, 0, 1.38f, -.27f, -8).Box(.36f, .16f, .1f, .04f).Pop();
        }

        public static void Desk(MeshKit k, float w, float d, int top = 0x8A5A3A, float h = 1.05f)
        {
            In(k.Paint(top), 0, h - .05f, 0).Box(w, .1f, d, .03f).Pop();
            k.Paint(0x2A2340);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    In(k, x * (w / 2 - .1f), 0, z * (d / 2 - .1f)).Cyl(.05f, .05f, h - .1f, 8, .01f).Pop();
        }

        public static void Fridge(MeshKit k, int c = 0xE8EEF5, float s = 1, bool open = false)
        {
            k.Push();
            k.Scale(s);
            In(k.Paint(c), 0, 1.3f, 0).Box(1.5f, 2.6f, 1.3f, .1f).Pop();
            if (!open)
            {
                In(k.Paint(Conv.Mix(Conv.Hex(c), Color.white, .3f)), 0, 1.9f, -.67f).Box(1.44f, 1.28f, .06f, .05f).Pop();
                In(k, 0, .66f, -.67f).Box(1.44f, 1.14f, .06f, .05f).Pop();
                In(k.Paint(0x8E9AB5), .58f, 1.6f, -.74f).Capsule(.03f, .5f, 8).Pop();
                In(k, .58f, .75f, -.74f).Capsule(.03f, .4f, 8).Pop();
                foreach (var (x, y, col) in new[] { (-.4f, 2.1f, 0xFF4656), (-.2f, 1.95f, 0xFFD93B), (-.45f, 1.8f, 0x35C8FF) })
                    In(k.Paint(col), x, y, -.705f).Box(.12f, .12f, .02f, .01f).Pop();
            }
            else
            {
                In(k.Paint(0xFFFFFF, 0, 1.4f), 0, 1.3f, -.655f).Box(1.3f, 2.36f, .01f, 0).Pop();
                for (int i = 0; i < 4; i++)
                {
                    In(k.Paint(0xBFD8E8), 0, .45f + i * .55f, -.7f).Box(1.3f, .04f, .16f, .01f).Pop();
                    for (int j = 0; j < 4; j++)
                    {
                        int col = new[] { 0xFF4656, 0x8CF23B, 0xFFD93B, 0xFF9A2E, 0x35C8FF }[(i * 3 + j) % 5];
                        In(k.Paint(col, 0, .3f), -.45f + j * .3f, .47f + i * .55f, -.72f).Cyl(.09f, .08f, .24f + (j % 2) * .1f, 10, .02f).Pop();
                    }
                }
                In(k.Paint(c), -.78f, 1.3f, -1.3f, 0, 84).Box(1.4f, 2.5f, .12f, .05f).Pop();
            }
            k.Pop();
        }

        public static void Sofa(MeshKit k, float w, int c)
        {
            var d = Conv.Mix(Conv.Hex(c), Color.black, .2f);
            In(k.Paint(c), 0, .35f, 0).Box(w, .5f, 1.3f, .14f, 3).Pop();
            In(k.Paint(d), 0, .85f, .5f).Box(w, .95f, .4f, .16f, 3).Pop();
            for (int s = -1; s <= 1; s += 2)
                In(k.Paint(d), s * (w / 2 - .12f), .55f, 0).Box(.4f, .75f, 1.35f, .15f, 3).Pop();
            int n = Mathf.Max(2, Mathf.RoundToInt(w / 1.4f));
            for (int i = 0; i < n; i++)
                In(k.Paint(Conv.Mix(Conv.Hex(c), Color.white, .12f)), (i + .5f - n / 2f) * (w - .7f) / n, .66f, -.1f).Box((w - .8f) / n, .22f, 1f,
                    .09f, 3).Pop();
        }

        public static void Plant(MeshKit k, float s = 1, int pot = 0xE07A5A)
        {
            k.Push();
            k.Scale(s);
            k.Paint(pot).Cyl(.22f, .3f, .45f, 18, .03f);
            k.Paint(0x4A2E1E).Push().Move(0, .43f, 0).Cyl(.26f, .26f, .02f, 16, 0).Pop();
            for (int i = 0; i < 9; i++)
            {
                float a = i * 137.5f, t = 18 + (i % 3) * 16;
                k.Paint(i % 2 == 0 ? 0x3FB85A : 0x2E9A4A).Push().Move(0, .45f, 0).Rot(0, a, 0).Rot(t, 0, 0).Move(0, .42f, 0)
                    .Ellipsoid(.09f, .42f, .03f, 10, 8).Pop();
            }
            k.Pop();
        }

        public static void Speaker(MeshKit k, float s = 1, int glow = 0xFF4FD8)
        {
            k.Push();
            k.Scale(s);
            In(k.Paint(0x1B1530), 0, .8f, 0).Box(.9f, 1.6f, .8f, .06f).Pop();
            foreach (var (y, r) in new[] { (.52f, .33f), (1.18f, .2f) })
            {
                In(k.Paint(0x3A3058), 0, y, -.4f, -90).Lathe(new[] { P(r, 0), P(r, .03f), P(r * .85f, .035f), P(r * .3f, -.08f), P(0, -.05f) },
                    24).Pop();
                In(k.Paint(glow, 0, 1.4f), 0, y, -.415f, 90).Torus(r * 1.02f, .02f, 28, 6).Pop();
            }
            k.Pop();
        }

        public static void Crate(MeshKit k, float s, int c = 0xB8763A)
        {
            var d = Conv.Mix(Conv.Hex(c), Color.black, .25f);
            In(k.Paint(c), 0, s / 2, 0).Box(s, s, s, .04f * s).Pop();
            k.Paint(d);
            for (int f = 0; f < 4; f++)
            {
                k.Push().Rot(0, f * 90, 0);
                foreach (float y in new[] { .07f, .93f })
                    In(k, 0, s * y, -s * .505f).Box(s * 1.0f, s * .13f, s * .03f, .01f).Pop();
                In(k, 0, s * .5f, -s * .505f, 0, 0, 42).Box(s * 1.05f, s * .11f, s * .025f, .01f).Pop();
                k.Pop();
            }
        }

        public static void BeerCrate(MeshKit k, int c = 0x2E7A3A)
        {
            In(k.Paint(c), 0, .28f, 0).Box(.9f, .56f, .62f, .04f).Pop();
            In(k.Paint(Conv.Mix(Conv.Hex(c), Color.black, .5f)), 0, .57f, 0).Box(.8f, .02f, .52f, 0).Pop();
            for (int x = 0; x < 5; x++)
                for (int z = 0; z < 3; z++)
                {
                    In(k.Paint(0x6A3A16), (x - 2) * .155f, .5f, (z - 1) * .165f).Cyl(.05f, .02f, .2f, 10, .01f).Pop();
                    In(k.Paint(0xFFD93B), (x - 2) * .155f, .69f, (z - 1) * .165f).Cyl(.026f, .026f, .025f, 8, .004f).Pop();
                }
        }

        public static void Tree(MeshKit k, float s, bool snow, int leaf = 0x2E8F5A, float lift = 0)
        {
            k.Push();
            k.Scale(s);
            k.Paint(0x6A4426).Cyl(.2f, .15f, .9f + lift, 10, .02f);
            for (int i = 0; i < 3; i++)
            {
                float y = .7f + lift + i * .85f, r = 1.15f - i * .28f;
                k.Paint(leaf).Push().Move(0, y, 0).Lathe(new[] { P(0, .1f), P(r, 0), P(r * .97f, .06f), P(r * .35f, .85f), P(0, 1.25f) }, 14).Pop();
                if (snow)
                    k.Paint(0xFFFFFF).Push().Move(0, y + .1f, 0)
                        .Lathe(new[] { P(r * .8f, .13f), P(r * .72f, .22f), P(r * .3f, .87f), P(0, 1.2f) }, 14).Pop();
            }
            k.Pop();
        }

        public static void RoundTree(MeshKit k, float s, int leaf = 0x5FC24A)
        {
            k.Push();
            k.Scale(s);
            k.Paint(0x7A4E2A).Cyl(.18f, .13f, 1.4f, 10, .02f);
            foreach (var (x, y, z, r) in new[]
            {
                (0f, 2f, 0f, .85f), (.5f, 1.7f, .2f, .55f), (-.5f, 1.75f, -.15f, .6f), (.1f, 1.8f, -.5f, .55f), (-.1f, 2.5f, .1f, .55f)
            })
                k.Paint(leaf).Push().Move(x, y, z).Sphere(r, 14, 10).Pop();
            k.Pop();
        }

        public static void Snowman(MeshKit k)
        {
            k.Paint(0xFFFFFF).Push().Move(0, .5f, 0).Sphere(.56f, 18, 12).Pop();
            k.Push().Move(0, 1.18f, 0).Sphere(.4f, 16, 11).Pop();
            k.Push().Move(0, 1.7f, 0).Sphere(.29f, 16, 11).Pop();
            k.Paint(0x1B1530);
            foreach (int s in new[] { -1, 1 }) k.Push().Move(s * .1f, 1.76f, -.26f).Sphere(.035f, 8, 6).Pop();
            for (int i = 0; i < 3; i++)
                k.Push().Move(0, 1.02f + i * .14f, -.38f + Mathf.Abs(i - 1) * .02f).Sphere(.035f, 8, 6).Pop();
            k.Paint(0xFF8A1F).Push().Move(0, 1.69f, -.27f).Rot(-90, 0, 0).Cone(.05f, .3f, 10).Pop();
            k.Paint(0x2B2740).Push().Move(0, 1.92f, 0).Cyl(.3f, .3f, .04f, 18, .01f).Pop();
            k.Push().Move(0, 1.94f, 0).Cyl(.2f, .2f, .3f, 18, .02f).Pop();
            k.Paint(0xE8315A).Push().Move(0, 1.42f, 0).Torus(.3f, .06f, 20, 8).Pop();
        }

        public static void Cloud(MeshKit k, float s, int c = 0xFFFFFF, float glow = .25f)
        {
            k.Push();
            k.Scale(s);
            k.Paint(c, 0, glow);
            foreach (var (x, y, z, r) in new[]
            {
                (0f, 0f, 0f, 1f), (.95f, -.15f, .1f, .72f), (-.95f, -.12f, -.1f, .76f), (.4f, .42f, .15f, .68f), (-.35f, .36f, -.05f, .74f),
                (1.6f, -.35f, 0f, .42f), (-1.62f, -.35f, .05f, .44f)
            })
                k.Push().Move(x, y, z).Ellipsoid(r, r * .8f, r * .85f, 14, 9).Pop();
            k.Pop();
        }

        public static void Balloon(MeshKit k, int a, int b)
        {
            for (int i = 0; i < 12; i++)
            { }
            var l = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f;
                float ang = Mathf.Lerp(-Mathf.PI / 2 * .82f, Mathf.PI / 2, t);
                l.Add(P(Mathf.Cos(ang), Mathf.Sin(ang) * 1.12f));
            }
            k.Paint(a).Lathe(l, 28);
            for (int i = 0; i < 4; i++)
            {
                k.Paint(b).Push().Rot(0, i * 45, 0).Rot(90, 0, 0).Scale(1.005f, 1, 1.125f).Torus(1f, .035f, 40, 6).Pop();
            }
            k.Paint(b).Push().Move(0, .1f, 0).Torus(1.0f, .06f, 32, 8).Pop();
            k.Paint(0x8A5A3A).Push().Move(0, -1.75f, 0).Box(.5f, .4f, .5f, .06f).Pop();
            k.Paint(0x5A3A22);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    k.Tube(new[] { new Vector3(x * .22f, -1.55f, z * .22f), new Vector3(x * .42f, -.92f, z * .42f) }, .015f, 5, false);
        }

        public static void Book(MeshKit k, float w, float h, float d, int c)
        {
            In(k.Paint(c), 0, h / 2, 0).Box(w, h, d, .02f).Pop();
            In(k.Paint(0xFFF6E0), w * .02f, h / 2, 0).Box(w * .98f, h * .78f, d * .965f, .005f).Pop();
            In(k.Paint(Conv.Mix(Conv.Hex(c), Color.white, .5f)), 0, h * 1.002f, 0).Box(w * .5f, .006f, d * .12f, 0).Pop();
        }

        public static void Pencil(MeshKit k, float len, float r, int c)
        {
            k.Push().Rot(0, 0, 90).Move(0, -len / 2, 0);
            k.Paint(0xFF8FA8).Cyl(r, r, len * .06f, 12, r * .3f);
            k.Paint(0xC9CEDB).Push().Move(0, len * .055f, 0).Cyl(r * 1.04f, r * 1.04f, len * .04f, 12, .005f).Pop();
            k.Paint(c).Push().Move(0, len * .095f, 0).Cyl(r, r, len * .745f, 6, .005f).Pop();
            k.Paint(0xF0CFA0).Push().Move(0, len * .84f, 0).Cyl(r * .98f, r * .3f, len * .11f, 12, .003f).Pop();
            k.Paint(0x2B2145).Push().Move(0, len * .95f, 0).Cone(r * .3f, len * .05f, 10).Pop();
            k.Pop();
        }

        public static void Fence(MeshKit k, float len, int c = 0xF5EBD8)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt(len / .8f));
            k.Paint(c);
            foreach (float y in new[] { .35f, .75f }) In(k, 0, y, 0).Box(len, .1f, .06f, .02f).Pop();
            for (int i = 0; i <= n; i++)
            {
                float x = -len / 2 + i * len / n;
                In(k, x, .5f, 0).Box(.14f, 1f, .1f, .03f).Pop();
                In(k, x, 1f, 0, 0, 45).Cone(.1f, .14f, 4).Pop();
            }
        }

        public static void Flower(MeshKit k, int c, float s = 1)
        {
            k.Push();
            k.Scale(s);
            k.Paint(0x3FA84A).Cyl(.02f, .02f, .3f, 6, .003f);
            k.Paint(c);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.257f;
                k.Push().Move(Mathf.Cos(a) * .07f, .32f, Mathf.Sin(a) * .07f).Ellipsoid(.055f, .025f, .055f, 8, 5).Pop();
            }
            k.Paint(0xFFD93B, 0, .2f).Push().Move(0, .335f, 0).Sphere(.04f, 8, 6).Pop();
            k.Pop();
        }

        public static void Grass(MeshKit k, int c, float s = 1)
        {
            k.Paint(c);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72;
                k.Push().Rot(0, a, 0).Rot(18, 0, 0).Scale(s).Cone(.04f, .3f, 5).Pop();
            }
        }

        public static void Rock(MeshKit k, float s, int c, int seed)
        {
            var r = new Rng(seed);
            k.Push().Rot(0, r.Range(0f, 360f), 0).Scale(s * r.Range(.8f, 1.2f), s * r.Range(.5f, .8f), s).Paint(c).Move(0, .3f, 0).Sphere(.7f, 7, 5)
                .Pop();
        }

        public static void Lamp(MeshKit k, float h, int c, float glow = 2)
        {
            k.Paint(0x2A2340).Cyl(.25f, .22f, .06f, 16, .02f);
            k.Cyl(.025f, .025f, h, 8, .005f);
            In(k.Paint(c, 0, glow), 0, h, 0).Lathe(new[] { P(.34f, -.05f), P(.2f, .3f), P(.18f, .3f), P(.31f, -.04f) }, 20).Pop();
            In(k.Paint(0xFFF6D0, 0, glow * 1.6f), 0, h + .05f, 0).Sphere(.1f, 10, 8).Pop();
        }

        public static void DuckToy(MeshKit k, float s = 1)
        {
            k.Push();
            k.Scale(s);
            k.Paint(0xFFD52E);
            k.Push().Move(0, .28f, 0).Ellipsoid(.4f, .28f, .5f, 20, 13).Pop();
            k.Push().Move(0, .42f, -.46f).Rot(-42, 0, 0).Ellipsoid(.15f, .08f, .2f, 12, 8).Pop();
            k.Push().Move(0, .72f, .26f).Sphere(.27f, 18, 12).Pop();
            foreach (int i in new[] { -1, 1 })
            {
                k.Paint(0xF2B81E).Push().Move(i * .37f, .33f, -.06f).Rot(0, i * 10, 0).Ellipsoid(.08f, .17f, .28f, 12, 8).Pop();
                k.Paint(0x1A1226).Push().Move(i * .12f, .79f, .47f).Sphere(.045f, 10, 7).Pop();
            }
            k.Paint(0xFF8A1F).Push().Move(0, .69f, .55f).Ellipsoid(.12f, .05f, .13f, 12, 7).Pop();
            k.Pop();
        }

        public static void Ball(MeshKit k, float r, int a, int b)
        {
            k.Paint(a).Sphere(r, 24, 16);
            for (int i = 0; i < 12; i++)
            {
                float phi = Mathf.Acos(1 - 2 * (i + .5f) / 12f), th = Mathf.PI * (1 + Mathf.Sqrt(5)) * i;
                var d = new Vector3(Mathf.Cos(th) * Mathf.Sin(phi), Mathf.Cos(phi), Mathf.Sin(th) * Mathf.Sin(phi));
                var q = Quaternion.FromToRotation(Vector3.up, d);
                k.Push();
                k.M = k.M * Matrix4x4.TRS(d * r * .93f, q, Vector3.one);
                k.Paint(b).Cyl(r * .34f, r * .3f, r * .085f, 5, .004f);
                k.Pop();
            }
        }

        public static void Blocks(MeshKit k, float s, int c, string letter = null)
        {
            var col = Conv.Hex(c);
            In(k.Paint(c), 0, s / 2, 0).Box(s, s, s, s * .08f, 3).Pop();
            for (int f = 0; f < 4; f++)
                k.Paint(Conv.Mix(col, Color.white, .35f)).Push().Rot(0, f * 90, 0).Move(0, s / 2, -s * .5f).Box(s * .7f, s * .7f, s * .03f, s * .02f)
                    .Pop();
        }
    }

    /// <summary>Der LAN-Keller: Kulisse für Hauptmenü und Lobby.</summary>
    public static class Cellar
    {
        private static Mesh _room, _ball;

        public static Mesh BallMesh
        {
            get
            {
                if (_ball == null)
                {
                    var k = new MeshKit();
                    Props.Ball(k, LobbyGame.BallR, 0xFFFFFF, 0x2B2145);
                    _ball = k.Build("Fußball");
                }
                return _ball;
            }
        }

        private static readonly int[] Screens = { 0x35C8FF, 0xFF4FA8, 0x8CF23B, 0xFFB02E, 0x8B6DFF, 0x35E8C8 };

        public static Mesh Room
        {
            get
            {
                if (_room == null) _room = Build();
                return _room;
            }
        }

        private static Mesh Build()
        {
            var k = new MeshKit();
            const float X = 17, Z = 11;

            // Boden mit Fliesen, Teppich und Spielfeldlinien
            for (int x = 0; x < 17; x++)
                for (int z = 0; z < 11; z++)
                    k.Paint((x + z) % 2 == 0 ? 0x4A3A86 : 0x43347A).At(-X + 1 + x * 2, -.1f, -Z + 1 + z * 2).Box(1.97f, .2f, 1.97f, .03f, 1);
            k.Paint(0x7A3FA8).At(0, .012f, 0).Box(17, .03f, 9.6f, .015f);
            k.Paint(0x9A5AD0).At(0, .02f, 0).Box(16.2f, .03f, 8.8f, .015f);
            k.Paint(0x6B3A9C).At(0, .028f, 0).Box(15.8f, .03f, 8.4f, .015f);
            k.Paint(0xE9D8FF, 0, .15f).At(0, .047f, 0).Box(.1f, .004f, 8.4f, 0);
            k.At(0, .046f, 0).Torus(1.6f, .05f, 40, 4);

            // Wände
            k.Paint(0x3A2C70).At(0, 3, Z + .5f).Box(2 * X + 2, 6.2f, 1, .05f);
            k.At(-X - .5f, 3, 0).Box(1, 6.2f, 2 * Z + 2, .05f);
            k.At(X + .5f, 3, 0).Box(1, 6.2f, 2 * Z + 2, .05f);
            k.Paint(0x2A1E58).At(0, .3f, Z - .03f).Box(2 * X, .6f, .1f, .02f);
            for (int s = -1; s <= 1; s += 2) k.At(s * (X - .03f), .3f, 0).Box(.1f, .6f, 2 * Z, .02f);

            for (int r = 0; r < 7; r++)
                for (int i = 0; i < 12; i++)
                    if ((r * 7 + i * 5) % 6 == 0)
                        k.Paint(0x44358A).At(-X + 1.4f + i * 2.9f + (r % 2) * 1.4f, 1.1f + r * .72f, Z - .02f).Box(1.3f, .5f, .06f, .03f);
            // LED-Streifen
            for (int i = 0; i < 34; i++)
                k.Paint(Conv.Hue(i / 34f, .7f, 1f), 0, 2.2f).At(-X + .5f + i, 5.4f, Z - .08f).Box(1.0f, .1f, .08f, 0);
            for (int i = 0; i < 22; i++)
            {
                k.Paint(Conv.Hue(i / 22f + .3f, .7f, 1f), 0, 2f).At(-X + .08f, 5.4f, -Z + .5f + i).Box(.08f, .1f, 1.0f, 0);
                k.Paint(Conv.Hue(i / 22f + .8f, .7f, 1f), 0, 2f).At(X - .08f, 5.4f, -Z + .5f + i).Box(.08f, .1f, 1.0f, 0);
            }
            // Tore links und rechts
            for (int s = -1; s <= 1; s += 2)
            {
                int c = s < 0 ? 0xFF4FA8 : 0x35E0FF;
                k.Paint(c, 0, 1.1f);
                foreach (int z in new[] { -1, 1 }) k.At(s * (X - .15f), 0, z * 2.6f).Cyl(.11f, .11f, 2.6f, 12, .03f);
                k.At(s * (X - .15f), 2.6f, 0).Rot(90, 0, 0).Move(0, -2.6f, 0).Cyl(.11f, .11f, 5.2f, 12, .03f);
                k.Paint(0x1B1238).At(s * (X + .02f), 1.3f, 0).Box(.1f, 2.6f, 5.2f, 0);
                for (int i = 1; i < 9; i++)
                    k.Paint(0xBFB0F0).At(s * (X - .04f), 1.3f, -2.6f + i * .58f).Box(.02f, 2.6f, .03f, 0);
                for (int i = 1; i < 5; i++) k.At(s * (X - .04f), i * .52f, 0).Box(.02f, .03f, 5.2f, 0);
            }
            // Tische mit Rechnern (oben Blick nach unten, unten Blick nach oben)
            int n = 0;
            foreach (var (cx, cz, yaw) in new[] { (-9f, 9.4f, 0f), (3f, 9.4f, 0f), (-9f, -9.4f, 180f), (3f, -9.4f, 180f) })
            {
                k.At(cx, 0, cz, yaw);
                Props.Desk(k, 8.8f, 2.2f);
                for (int i = 0; i < 3; i++)
                {
                    float x = -2.9f + i * 2.9f;
                    int c = Screens[n++ % 6];
                    k.At(cx, 1.05f, cz, yaw).Move(x, 0, .55f);
                    Props.Monitor(k, c, 1.5f);
                    k.At(cx, 1.05f, cz, yaw).Move(x, 0, -.35f);
                    Props.Keyboard(k, .95f, 0x2A2340, true, n * .17f);
                    k.At(cx, 1.05f, cz, yaw).Move(x + .72f, 0, -.35f);
                    Props.Mouse(k);
                    k.At(cx, 1.05f, cz, yaw).Move(x - 1.02f, 0, .1f + (i % 2) * .3f);
                    if (i % 3 == 0) Props.Can(k, c);
                    else if (i % 3 == 1) Props.Mug(k, Screens[(n + 2) % 6], .55f);
                    else
                    {
                        k.Rot(0, 20, 0);
                        Props.PizzaBox(k, .8f);
                    }
                }
            }

            k.At(12.4f, 0, 9.3f, 0);
            Props.Sofa(k, 4.8f, 0xE05A7A);
            k.At(-15.6f, 0, -9.4f, 180);
            Props.Fridge(k, 0xE8EEF5, 1);
            k.Home();
            k.Paint(0x35C8D8).At(12.6f, .24f, -9f).Box(5.2f, .48f, 3.2f, .16f, 3);
            k.Paint(0xBFF5FF).At(12.6f, .42f, -9f).Box(4.8f, .17f, 2.9f, .08f, 3);
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 3; j++) k.Paint(0x35C8D8).At(10.7f + i * .95f, .505f, -10f + j).Sphere(.07f, 8, 5);
            k.At(-15.4f, 0, 9.4f, 14);
            Props.Crate(k, 1.9f);
            k.At(-15.2f, 1.1f, 9.3f, -10);
            Props.BeerCrate(k);
            k.At(9.4f, 0, -9.6f, 0);
            k.Paint(0xE3B27A);
            for (int i = 0; i < 11; i++)
            {
                k.At(9.4f + ((i * 37) % 7 - 3) * .02f, i * .125f, -9.6f, (i * 53) % 30 - 15);
                Props.PizzaBox(k, 1.15f);
            }

            k.At(8.6f, 0, 9.8f, 160);
            Props.Speaker(k, 1.2f, 0x35E0FF);
            k.At(-14.2f, 0, 10f, 200);
            Props.Speaker(k, 1.1f);
            k.At(16f, 0, 6.6f);
            Props.Plant(k, 1.6f);
            k.At(-16.1f, 0, 5.6f);
            Props.Plant(k, 1.3f, 0x3D6BFF);
            k.At(-3f, 1.05f, 9.5f, 20);
            Props.Tower(k, 0xFF4FD8, .95f);
            k.At(-3f, 1.05f, -9.5f, 200);
            Props.Tower(k, 0x35E8C8, .95f);

            // Poster und Kabel
            foreach (var (x, y, c1, c2) in new[]
            {
                (-6f, 3.6f, 0xFF4FA8, 0xFFD93B), (-3.4f, 3.4f, 0x35C8FF, 0xFFFFFF), (6.6f, 3.6f, 0x8CF23B, 0x7A3FFF)
            })
            {
                k.Paint(c1, 0, .15f).At(x, y, Z - .05f).Rot(0, 0, (x * 7 % 5)).Box(1.7f, 2.2f, .05f, .02f);
                k.Paint(c2, 0, .2f).At(x, y + .1f, Z - .09f).Rot(90, 0, 0).Cyl(.55f, .55f, .02f, 5, 0);
            }
            for (int i = 0; i < 6; i++)
            {
                var pts = new List<Vector3>();
                float z0 = i % 2 == 0 ? 8.2f : -8.2f, x0 = -13 + i * 5.2f;
                for (int j = 0; j <= 14; j++)
                    pts.Add(new Vector3(x0 + j * .42f, .05f, z0 + Mathf.Sin(j * .9f + i) * .35f));
                k.Home().Paint(new[] { 0xFF9A2E, 0x35C8FF, 0x8CF23B }[i % 3]).Tube(pts, .045f, 6);
            }
            return k.Build("LAN-Keller");
        }

        /// <summary>Leuchtende Akzente, die mit der Zeit wandern.</summary>
        public static void Glow(float t)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = t * .35f + i * 1.05f;
                var c = Conv.Hue(i / 6f + t * .03f, .8f, 1f);
                Gfx.Decal(new Vector3(Mathf.Cos(a) * 9, .055f, Mathf.Sin(a * 1.3f) * 5), 5.5f, 5.5f, c.A(.13f), Gfx.Shape.Soft, 0, true, 0, 1.3f);
            }
        }
    }
}
