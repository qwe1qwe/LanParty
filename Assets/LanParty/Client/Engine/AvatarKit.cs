using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;

namespace LanParty.Client
{
    /// <summary>Modelle aller Körperformen, Augen, Hüte und Accessoires – komplett im Code gebaut.</summary>
    public static class AvatarKit
    {
        public struct BodyShape
        {
            public Mesh Mesh;
            public Vector3 Face, Hat;
            public float HatScale, HandX, HandY;
            public bool Feet;
            public float Back;

            /// <summary>Wie weit die Körperoberfläche vor der Gesichtsebene liegt (Raster, siehe Bulge).</summary>
            public float[] Front;

            /// <summary>Wölbung an der Stelle (x, y) relativ zur Gesichtsmitte.</summary>
            public float Bulge(float x, float y)
            {
                float u = Mathf.Clamp((x + GridW) / (2 * GridW), 0, .9999f) * (GridX - 1), v = Mathf.Clamp(-y / GridH, 0, .9999f) * (GridY - 1);
                int i = (int)u, j = (int)v;
                float top = Mathf.Lerp(Front[j * GridX + i], Front[j * GridX + i + 1], u - i);
                float low = Mathf.Lerp(Front[(j + 1) * GridX + i], Front[(j + 1) * GridX + i + 1], u - i);
                return Mathf.Lerp(top, low, v - j);
            }
        }

        // Raster für die Wölbung: x von -GridW bis +GridW, y von 0 (Augenhöhe) bis -GridH
        private const int GridX = 13, GridY = 13;
        private const float GridW = .33f, GridH = .42f;

        /// <summary>Baut ein Gesicht; ab dem Punkt mouth folgt alles, was auf der Körperoberfläche liegen muss.</summary>
        private delegate MeshKit FaceBuilder(out int mouth);

        public static BodyShape[] Bodies;

        /// <summary>Gesichter je Körperform und Augenart: Der Mund schmiegt sich an den jeweiligen Körper.</summary>
        public static Mesh[,] Faces;

        /// <summary>Schnurrbart, Wangenrot und Zunge je Körperform (andere Einträge sind leer).</summary>
        public static Mesh[,] FaceExtras;
        public static Mesh[] Hats, Extras;
        public static Mesh Hand, Foot, Propeller;

        private static MeshKit K => new MeshKit();
        private static Vector2 P(float x, float y) => new Vector2(x, y);

        private static List<Vector3> ArcPath(float r, float from, float to, int n, float sy = 1)
        {
            var l = new List<Vector3>();
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad;
                l.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * sy, 0));
            }
            return l;
        }

        public static void Init()
        {
            Bodies = new[]
            {
                Shape("Bohne", K.Tinted().Lathe(Smooth(new[]
                {
                    P(0, 0), P(.28f, .02f), P(.41f, .13f), P(.455f, .33f), P(.44f, .6f), P(.41f, .84f), P(.35f, 1.03f), P(.24f, 1.165f),
                    P(.11f, 1.225f), P(0, 1.24f)
                }), 28), new BodyShape
                {
                    Face = new Vector3(0, .84f, .385f), Hat = new Vector3(0, 1.17f, 0), HatScale = 1, HandX = .56f, HandY = .52f,
                    Feet = true,
                    Back = .42f
                }),
                Shape("Würfel", K.Tinted().Move(0, .52f, 0).Box(.88f, 1.02f, .78f, .17f, 4), new BodyShape
                {
                    Face = new Vector3(0, .64f, .385f),
                    Hat = new Vector3(0, .98f, 0), HatScale = 1.1f, HandX = .58f, HandY = .46f, Feet = true, Back = .38f
                }),
                Shape("Birne", K.Tinted().Lathe(Smooth(new[]
                {
                    P(0, 0), P(.32f, .02f), P(.49f, .15f), P(.53f, .35f), P(.47f, .58f), P(.37f, .8f), P(.315f, .98f), P(.24f, 1.13f),
                    P(.12f, 1.215f), P(0, 1.235f)
                }), 28), new BodyShape
                {
                    Face = new Vector3(0, .9f, .31f), Hat = new Vector3(0, 1.15f, 0), HatScale = .86f, HandX = .62f, HandY = .46f,
                    Feet = true,
                    Back = .46f
                }),
                Shape("Geist", K.Tinted().Lathe(Smooth(new[]
                {
                    P(0, .12f), P(.28f, .1f), P(.42f, -.04f), P(.475f, -.02f), P(.47f, .12f), P(.445f, .45f), P(.43f, .8f),
                    P(.365f, 1.02f), P(.25f, 1.17f), P(.11f, 1.235f), P(0, 1.25f)
                }), 48, (a, y) => 1 + .085f * Mathf.Sin(a * 7) * Mathf.Clamp01(1 - y / .45f)), new BodyShape
                {
                    Face = new Vector3(0, .82f, .40f), Hat = new Vector3(0, 1.18f, 0), HatScale = 1, HandX = .56f, HandY = .56f,
                    Feet = false,
                    Back = .43f
                }),
                Shape("Kugel", K.Tinted().Move(0, .56f, 0).Ellipsoid(.57f, .56f, .54f, 28, 20), new BodyShape
                {
                    Face = new Vector3(0, .64f, .515f),
                    Hat = new Vector3(0, 1.06f, 0), HatScale = 1.02f, HandX = .7f, HandY = .46f, Feet = true, Back = .52f
                }),
                Shape("Toast", Toast(), new BodyShape
                {
                    Face = new Vector3(0, .62f, .235f), Hat = new Vector3(0, 1.10f, 0), HatScale = 1, HandX = .6f, HandY = .46f,
                    Feet = true, Back = .22f
                })
            };
            Hand = K.Tinted(.97f).Ellipsoid(.125f, .115f, .125f, 12, 8).Build("Hand");
            Foot = K.Tinted(.6f).Move(0, .085f, .04f).Ellipsoid(.145f, .095f, .215f, 14, 8).Build("Fuß");

            BuildFaces();
            Hats = BuildHats();
            Extras = BuildExtras();

            Propeller = K.Paint(0x3D6BFF).Move(.17f, 0, 0).Rot(18, 0, 0).Ellipsoid(.17f, .015f, .06f, 12, 6).Home().Paint(0xFFC21A).Move(-.17f, 0, 0)
                .Rot(-18, 0, 0).Ellipsoid(.17f, .015f, .06f, 12, 6).Home().Paint(0xFF3B4E).Sphere(.035f, 10, 6).Build("Propeller");
        }

        /// <summary>Rundet ein Drehprofil: drei Zwischenpunkte je Abschnitt (Catmull-Rom), sonst sieht man in Großaufnahme Ecken.</summary>
        private static List<Vector2> Smooth(IList<Vector2> p)
        {
            var l = new List<Vector2>();
            for (int i = 0; i + 1 < p.Count; i++)
            {
                Vector2 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Count - 1, i + 2)];
                for (int j = 0; j < 4; j++)
                {
                    float t = j / 4f, t2 = t * t, t3 = t2 * t;
                    var q = .5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (3 * b - a - 3 * c + d) * t3);
                    l.Add(new Vector2(Mathf.Max(0, q.x), q.y));
                }
            }
            l.Add(p[p.Count - 1]);
            return l;
        }

        /// <summary>Körper bauen und dabei merken, wie sich seine Vorderseite wölbt.</summary>
        private static BodyShape Shape(string name, MeshKit k, BodyShape s)
        {
            s.Front = new float[GridX * GridY];
            for (int j = 0; j < GridY; j++)
                for (int i = 0; i < GridX; i++)
                {
                    float x = (i / (GridX - 1f) * 2 - 1) * GridW, y = -j / (GridY - 1f) * GridH;
                    s.Front[j * GridX + i] = k.FrontAt(x, s.Face.y + y, s.Face.z) - s.Face.z;
                }
            s.Mesh = k.Build(name);
            return s;
        }

        private static void BuildFaces()
        {
            var eyes = new FaceBuilder[] { EyesNormal, EyesHappy, EyesSleepy, EyesAngry, EyesCyclops, EyesCrazy, EyesHuge, EyesShades };
            Faces = new Mesh[Bodies.Length, eyes.Length];
            FaceExtras = new Mesh[Bodies.Length, Avatar.Extras.Length];
            for (int b = 0; b < Bodies.Length; b++)
            {
                for (int e = 0; e < eyes.Length; e++)
                {
                    var k = eyes[e](out int mouth);
                    Faces[b, e] = k.Relief(mouth, Bodies[b].Bulge).Build($"Gesicht {Avatar.EyeStyles[e]} / {Avatar.Shapes[b]}");
                }
                FaceExtras[b, 1] = Moustache().Relief(0, Bodies[b].Bulge).Build("Schnurrbart");
                FaceExtras[b, 6] = Blush().Relief(0, Bodies[b].Bulge).Build("Wangenrot");
                FaceExtras[b, 7] = Tongue().Relief(0, Bodies[b].Bulge).Build("Zunge");
            }
        }

        private static MeshKit Toast()
        {
            var l = new List<Vector2> { P(-.36f, .02f), P(.36f, .02f), P(.41f, .07f), P(.41f, .66f) };
            for (int i = 0; i <= 6; i++)
            {
                float a = -20 + i * 35f;
                l.Add(new Vector2(.27f + Mathf.Cos(a * Mathf.Deg2Rad) * .215f, .87f + Mathf.Sin(a * Mathf.Deg2Rad) * .215f));
            }
            for (int i = 0; i <= 6; i++)
            {
                float a = -10 + i * 35f;
                l.Add(new Vector2(-.27f + Mathf.Cos(a * Mathf.Deg2Rad) * .215f, .87f + Mathf.Sin(a * Mathf.Deg2Rad) * .215f));
            }
            l.Add(P(-.41f, .66f));
            l.Add(P(-.41f, .07f));

            // Überstände zwischen den beiden Höckern entfernen
            var o = new List<Vector2>();
            foreach (var p in l)
                if (!(Mathf.Abs(p.x) < .1f && p.y < .97f && p.y > .5f)) o.Add(p);
            var inner = new List<Vector2>();
            foreach (var p in o) inner.Add(new Vector2(p.x * .84f, (p.y - .52f) * .86f + .52f));
            return K.Tinted(.66f).Extrude(o, .40f, .05f).Tinted(1).Extrude(inner, .455f, .03f);
        }

        // ---- Gesichter (z zeigt nach vorn) ----
        private static MeshKit White(MeshKit k) => k.Paint(0xFFFFFF, 0, .12f);
        private static MeshKit Black(MeshKit k) => k.Paint(0x1A1226);

        private static MeshKit Eye(MeshKit k, float x, float y, float r, float pupil, float px = 0, float py = 0)
        {
            White(k).At(x, y, 0).Ellipsoid(r, r * 1.18f, r * .5f, 18, 12);
            Black(k).At(x + px, y + py, r * .34f).Ellipsoid(pupil, pupil * 1.15f, r * .28f, 14, 8);
            k.Paint(0xFFFFFF, 0, .5f).At(x + px + pupil * .35f, y + py + pupil * .45f, r * .58f).Ellipsoid(pupil * .3f, pupil * .3f, .012f, 8, 6);
            return k.Home();
        }

        private static MeshKit Smile(MeshKit k, float y = -.19f, float r = .09f, float from = 205, float to = 335)
        {
            Black(k).At(0, y + r * .5f, .02f).Tube(ArcPath(r, from, to, 10), .018f, 6);
            return k.Home();
        }

        private static MeshKit EyesNormal(out int mouth)
        {
            var k = K;
            Eye(k, -.15f, 0, .105f, .055f, .012f);
            Eye(k, .15f, 0, .105f, .055f, -.012f);
            mouth = k.V.Count;
            return Smile(k);
        }

        private static MeshKit EyesHappy(out int mouth)
        {
            var k = K;
            foreach (int s in new[] { -1, 1 })
                Black(k).At(s * .155f, -.045f, .025f).Tube(ArcPath(.085f, 20, 160, 10, 1.15f), .022f, 8);
            k.Home();
            mouth = k.V.Count;
            Black(k).At(0, -.13f, .01f).Extrude(HalfDisc(.10f), .05f, .01f);
            k.Paint(0xFF6F86).At(0, -.185f, .03f).Ellipsoid(.05f, .03f, .015f, 10, 6);
            return k.Home();
        }

        private static List<Vector2> HalfDisc(float r)
        {
            var l = new List<Vector2>();
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.PI + i * Mathf.PI / 10;
                l.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            return l;
        }

        private static MeshKit EyesSleepy(out int mouth)
        {
            var k = K;
            foreach (int s in new[] { -1, 1 })
            {
                Eye(k, s * .15f, 0, .105f, .05f, 0, -.045f);
                k.Tinted(.86f).At(s * .15f, .052f, .006f).Ellipsoid(.114f, .082f, .062f, 16, 10);
            }
            mouth = k.V.Count;
            foreach (int s in new[] { -1, 1 })
                k.Paint(0x8E7BB8).At(s * .15f, -.14f, .004f).Rot(0, 0, s * 8).Box(.13f, .016f, .02f, .008f);
            Black(k).At(0, -.19f, .02f).Ellipsoid(.03f, .036f, .02f, 10, 8);
            return k.Home();
        }

        private static MeshKit EyesAngry(out int mouth)
        {
            var k = K;
            foreach (int s in new[] { -1, 1 })
            {
                Eye(k, s * .145f, 0, .1f, .05f, -s * .02f, -.01f);
                Black(k).At(s * .15f, .115f, .05f).Rot(0, 0, s * 24).Box(.2f, .05f, .05f, .02f);
            }
            mouth = k.V.Count;
            Black(k).At(0, -.225f, .02f).Tube(ArcPath(.078f, 25, 155, 8), .018f, 6);
            return k.Home();
        }

        private static MeshKit EyesCyclops(out int mouth)
        {
            var k = K;
            Eye(k, 0, .01f, .185f, .085f);
            k.Paint(0x35C46A).At(0, .01f, .058f).Ellipsoid(.115f, .125f, .042f, 18, 10);
            Black(k).At(0, .01f, .068f).Ellipsoid(.062f, .072f, .045f, 14, 8);
            k.Paint(0xFFFFFF, 0, .5f).At(.035f, .05f, .105f).Ellipsoid(.022f, .022f, .012f, 8, 6);
            k.Home();
            mouth = k.V.Count;
            return Smile(k, -.235f);
        }

        private static MeshKit EyesCrazy(out int mouth)
        {
            var k = K;
            Eye(k, -.16f, .02f, .135f, .032f, .03f, .02f);
            Eye(k, .155f, -.01f, .09f, .06f, -.01f, -.02f);
            mouth = k.V.Count;
            Black(k).At(.01f, -.19f, .02f).Rot(0, 0, -8).Box(.17f, .055f, .03f, .02f);
            White(k).At(-.02f, -.183f, .04f).Rot(0, 0, -8).Box(.045f, .034f, .02f, .006f);
            return k.Home();
        }

        private static MeshKit EyesHuge(out int mouth)
        {
            var k = K;
            Eye(k, -.165f, .02f, .155f, .1f, .015f);
            Eye(k, .165f, .02f, .155f, .1f, -.015f);
            mouth = k.V.Count;
            return Smile(k, -.225f, .06f);
        }

        private static MeshKit EyesShades(out int mouth)
        {
            var k = K;
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0x15101F).At(s * .165f, 0, .045f).Rot(0, 0, 0).Extrude(MeshKit.RoundRect(.27f, .17f, .06f), .05f, .015f);
                k.Paint(0x6FD8FF, 0, .3f).At(s * .165f - .05f, .03f, .074f).Rot(0, 0, -28).Box(.022f, .1f, .006f, .003f);
            }
            k.Paint(0x15101F).At(0, .045f, .05f).Box(.1f, .03f, .04f, .01f);
            foreach (int s in new[] { -1, 1 }) k.At(s * .33f, .03f, -.09f).Box(.03f, .035f, .3f, .01f);
            mouth = k.V.Count;
            Black(k).At(.03f, -.17f, .02f).Tube(ArcPath(.07f, 200, 310, 8), .018f, 6);
            return k.Home();
        }

        // ---- Hüte (Ursprung = Scheitel, y nach oben) ----
        private static MeshKit Dome(MeshKit k, float r, float h, float below)
        {
            var l = new List<Vector2> { P(r * 1.02f, -below) };
            for (int i = 0; i <= 8; i++)
            {
                float a = i * Mathf.PI / 16;
                l.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * h));
            }
            return k.Lathe(l, 26);
        }

        private static Mesh[] BuildHats()
        {
            var h = new Mesh[Avatar.Hats.Length];
            MeshKit k;

            k = K;
            k.Paint(0x2B2740).At(0, -.33f, 0).Rot(90, 0, 0).Torus(.455f, .042f, 24, 10, -180, 0);
            k.Home();
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0x2B2740).At(s * .4f, -.36f, 0).Rot(0, 0, -s * 90).Cyl(.155f, .135f, .11f, 20, .03f);
                k.Paint(s < 0 ? 0xFF4FD8 : 0x35E8FF, 0, 1.6f).At(s * .505f, -.36f, 0).Rot(0, 0, -s * 90).Cyl(.085f, .08f, .015f, 18, .005f);
            }
            k.Paint(0x2B2740).Home()
                .Tube(new[]
                {
                    new Vector3(-.45f, -.42f, .05f), new Vector3(-.44f, -.5f, .22f), new Vector3(-.3f, -.54f, .4f),
                    new Vector3(-.17f, -.53f, .47f)
                }, .02f, 6);
            k.Paint(0xFF4FD8, 0, .8f).At(-.15f, -.53f, .475f).Sphere(.042f, 10, 6);
            h[1] = k.Home().Build("Headset");

            k = K;
            Dome(k.Paint(0xFF3B4E), .375f, .3f, .17f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60 * Mathf.Deg2Rad;
                var path = new List<Vector3>();
                for (int j = 0; j <= 8; j++)
                {
                    float b = j * Mathf.PI / 16;
                    path.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(b) * .378f, Mathf.Sin(b) * .305f, Mathf.Sin(a) * Mathf.Cos(b) * .378f));
                }
                k.Paint(i % 2 == 0 ? 0xFFC21A : 0x3D6BFF).Tube(path, .03f, 6, false);
            }
            k.Paint(0x3D6BFF).At(0, -.14f, .37f).Rot(8, 0, 0).Ellipsoid(.27f, .03f, .19f, 18, 6);
            k.Paint(0xE8E8F2).At(0, .28f, 0).Cyl(.018f, .018f, .16f, 8, .004f);
            h[2] = k.Home().Build("Propellerkappe");

            k = K;
            k.Paint(0x8B4DFF).At(0, -.1f, 0).Cone(.26f, .62f, 24);
            for (int i = 0; i < 5; i++)
                k.Paint(i % 2 == 0 ? 0xFFE93B : 0x35E8C8).At(0, -.02f + i * .11f, 0)
                    .Torus(.238f * (1 - (i * .11f + .08f) / .62f) + .012f, .022f, 24, 6);
            k.Paint(0xFF4FA8).At(0, .53f, 0).Sphere(.085f, 12, 8);
            for (int i = 0; i < 6; i++)
                k.At(Mathf.Cos(i) * .06f, .54f + (i % 3) * .02f, Mathf.Sin(i) * .06f).Sphere(.045f, 8, 5);
            h[3] = k.Home().Build("Partyhut");

            k = K;
            k.Paint(0xFFC928, 0, .06f).Lathe(new[]
                {
                    P(.30f, -.12f), P(.335f, -.12f), P(.335f, -.12f), P(.345f, .1f), P(.36f, .1f), P(.30f, .1f), P(.30f, .1f), P(.29f, -.12f)
                },
                28);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 360f / 7;
                k.Paint(0xFFC928, 0, .06f).Home().Rot(0, a, 0).Move(0, .08f, .325f).Rot(-6, 0, 0).Cone(.085f, .24f, 10);
                k.Paint(i % 2 == 0 ? 0xFF3B6E : 0x35C8FF, 0, .4f).Home().Rot(0, a, 0).Move(0, .33f, .3f).Sphere(.038f, 8, 6);
                k.Home().Rot(0, a + 25.7f, 0).Move(0, -.01f, .345f).Ellipsoid(.035f, .045f, .02f, 8, 6);
            }
            h[4] = k.Home().Build("Krone");

            k = K;
            Dome(k.Paint(0xAEB6C9), .385f, .31f, .16f);
            k.Paint(0xC98A3A).At(0, -.13f, 0).Torus(.385f, .042f, 28, 8);
            k.Home().Rot(0, 90, 0).Rot(90, 0, 0).Torus(.375f, .035f, 16, 6, 180, 360);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Paint(0xC98A3A).At(s * .36f, .03f, 0).Rot(0, 0, -s * 78).Cyl(.105f, .09f, .06f, 14);
                k.Paint(0xFFF2D6).Home();
                var pth = new List<Vector3>();
                for (int i = 0; i <= 5; i++)
                {
                    float t = i / 5f;
                    k.At(s * (.40f + .2f * t - .02f * t * t), .04f + .34f * t * t + .02f * t, 0).Sphere(.09f * (1 - t * .82f), 12, 8);
                }
            }
            h[5] = k.Home().Build("Wikingerhelm");

            k = K;
            k.Paint(0x2A2438).At(0, -.08f, 0).Cyl(.46f, .47f, .045f, 28, .02f);
            k.At(0, -.06f, 0).Cyl(.275f, .305f, .56f, 26, .03f);
            k.Paint(0xE8315A).At(0, -.03f, 0).Cyl(.287f, .29f, .1f, 26, .01f);
            h[6] = k.Home().Build("Zylinder");

            k = K;
            k.Paint(0xFFFFFF).At(0, -.13f, 0).Cyl(.31f, .33f, .28f, 26, .02f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2 * Mathf.PI / 7;
                k.At(Mathf.Cos(a) * .22f, .26f, Mathf.Sin(a) * .22f).Ellipsoid(.2f, .17f, .2f, 14, 9);
            }
            k.At(0, .34f, 0).Ellipsoid(.27f, .19f, .27f, 16, 10);
            h[7] = k.Home().Build("Kochmütze");

            k = K;
            k.Paint(0x4A2E86).At(0, -.1f, 0)
                .Lathe(new[] { P(0, 0), P(.56f, -.02f), P(.59f, 0), P(.56f, .025f), P(.31f, .05f), P(.31f, .05f), P(.27f, .16f), P(.19f, .34f) }, 28);
            k.At(.03f, .22f, -.02f).Rot(-8, 0, -14).Cyl(.195f, .11f, .22f, 20, .03f);
            k.At(.10f, .41f, -.05f).Rot(-14, 0, -40).Cone(.115f, .3f, 18);
            k.Paint(0xFF9A2E).At(0, -.04f, 0).Cyl(.313f, .29f, .085f, 28, .01f);
            k.Paint(0xFFE066, 0, .2f).At(0, 0, .305f).Rot(-8, 0, 0).Box(.13f, .105f, .03f, .02f);
            h[8] = k.Home().Build("Hexenhut");

            k = K;
            k.Paint(0xA8672F).At(0, -.06f, 0);
            {
                var l = new List<Vector2>();
                k.Push().Scale(1.05f, 1, .8f)
                    .Lathe(new[] { P(0, 0), P(.5f, -.02f), P(.6f, .035f), P(.62f, .06f), P(.58f, .055f), P(.45f, .02f), P(0, .03f) }, 30, (a, y) => 1)
                    .Pop();
            }
            foreach (int s in new[] { -1, 1 })
                k.At(s * .52f, .03f, 0).Rot(0, 0, s * 38).Ellipsoid(.14f, .03f, .34f, 16, 8);
            k.At(0, -.05f, 0).Scale(1, 1, .88f).Lathe(new[] { P(.32f, 0), P(.315f, .16f), P(.28f, .3f), P(.2f, .36f), P(.1f, .315f), P(0, .3f) }, 24);
            k.Paint(0x5A3216).At(0, 0, 0).Scale(1, 1, .88f).Cyl(.327f, .322f, .06f, 24, .01f);
            h[9] = k.Home().Build("Cowboyhut");

            k = K;
            Dome(k.Paint(0xFF5A6E), .39f, .34f, .13f);
            for (int i = 0; i < 3; i++)
                k.Paint(i % 2 == 0 ? 0xFFFFFF : 0x3DC8FF).At(0, .05f + i * .1f, 0)
                    .Torus(.386f * Mathf.Sqrt(1 - Mathf.Pow((.05f + i * .1f) / .34f, 2)), .024f, 26, 6);
            k.Paint(0xFFFFFF).At(0, -.12f, 0).Torus(.385f, .065f, 28, 8);
            for (int i = 0; i < 9; i++)
                k.At(Mathf.Cos(i * 2.4f) * .06f, .38f + (i % 3) * .035f, Mathf.Sin(i * 2.4f) * .06f).Sphere(.075f, 8, 6);
            h[10] = k.Home().Build("Pudelmütze");

            k = K;
            foreach (int s in new[] { -1, 1 })
            {
                k.Tinted(.92f).At(s * .24f, -.07f, 0).Rot(0, 0, -s * 16).Scale(1, 1, .55f).Cone(.165f, .36f, 16);
                k.Paint(0xFF9FC0).At(s * .24f, -.05f, .045f).Rot(0, 0, -s * 16).Scale(1, 1, .5f).Cone(.105f, .26f, 14);
            }
            h[11] = k.Home().Build("Katzenohren");

            k = K;
            foreach (int s in new[] { -1, 1 })
            {
                float lean = s < 0 ? 8 : -14;
                k.Paint(0xFFFFFF).At(s * .15f, .2f, 0).Rot(0, 0, lean).Ellipsoid(.1f, .3f, .055f, 14, 12);
                k.Paint(0xFF9FC0).At(s * .15f, .19f, .03f).Rot(0, 0, lean).Ellipsoid(.055f, .22f, .04f, 12, 10);
            }
            k.Paint(0xFFFFFF).At(.27f, .46f, .03f).Rot(30, 0, -75).Ellipsoid(.085f, .15f, .05f, 12, 10);
            h[12] = k.Home().Build("Hasenohren");

            k = K;
            k.Paint(0xFF6A1F).At(0, -.08f, 0).Box(.66f, .05f, .66f, .02f);
            k.At(0, -.06f, 0).Cyl(.25f, .05f, .62f, 24, .015f);
            k.Paint(0xFFFFFF, 0, .1f).At(0, .1f, 0).Cyl(.205f, .165f, .12f, 24, .006f);
            k.At(0, .32f, 0).Cyl(.134f, .1f, .1f, 24, .006f);
            h[13] = k.Home().Build("Pylon");

            k = K;
            k.Home().Move(0, .08f, 0).Rot(78, 12, 0).Paint(0xFFC94A).Extrude(new[] { P(-.36f, .3f), P(0, -.48f), P(.36f, .3f) }, .06f, .02f);
            k.Paint(0xC9772E);
            {
                var c = new List<Vector3>();
                for (int i = 0; i <= 8; i++)
                {
                    float t = i / 8f * 2 - 1;
                    c.Add(new Vector3(t * .37f, .33f - .02f * t * t, 0));
                }
                k.Tube(c, .058f, 8);
            }
            foreach (var q in new[] { P(-.12f, .14f), P(.14f, .1f), P(0, -.12f) })
            {
                k.Push().Paint(0xD8352E).Move(q.x, q.y, -.035f).Rot(90, 0, 0).Cyl(.075f, .075f, .02f, 14, .006f).Pop();
            }
            k.Paint(0x3FA84A);
            foreach (var q in new[] { P(.03f, .2f), P(-.06f, -.0f), P(.07f, -.2f) })
                k.Push().Move(q.x, q.y, -.035f).Ellipsoid(.03f, .018f, .012f, 8, 6).Pop();
            h[14] = k.Home().Build("Pizzastück");

            k = K;
            k.Paint(0xC9672E).At(0, -.06f, 0).Cyl(.17f, .225f, .2f, 20, .02f);
            k.At(0, .1f, 0).Cyl(.25f, .25f, .055f, 20, .02f);
            k.Paint(0x4A2E1E).At(0, .145f, 0).Cyl(.2f, .2f, .012f, 18, .004f);
            k.Paint(0x3FB85A).At(0, .14f, 0).Capsule(.115f, .44f, 16);
            foreach (int s in new[] { -1, 1 })
            {
                float y = s < 0 ? .3f : .37f;
                k.At(s * .16f, y, 0).Rot(0, 0, 90).Move(0, -.06f, 0).Capsule(.05f, .12f, 10);
                k.At(s * .21f, y - .02f, 0).Capsule(.052f, .17f, 10);
            }
            k.Paint(0xFF6FB0).At(0, .59f, 0);
            for (int i = 0; i < 5; i++)
                k.At(Mathf.Cos(i * 1.257f) * .045f, .585f, Mathf.Sin(i * 1.257f) * .045f).Ellipsoid(.04f, .025f, .04f, 8, 6);
            h[15] = k.Home().Build("Kaktus");

            k = K;
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0x2B2740).Home()
                    .Tube(new[]
                    {
                        new Vector3(s * .12f, -.03f, 0), new Vector3(s * .17f, .14f, 0), new Vector3(s * .26f, .3f, .02f),
                        new Vector3(s * .3f, .36f, .04f)
                    }, .018f, 6);
                k.Paint(0x8CFF5A, 0, 1.4f).At(s * .31f, .4f, .05f).Sphere(.075f, 14, 10);
            }
            h[16] = k.Home().Build("Antennen");

            k = K;
            k.Paint(0xFFE98A, 0, 1.5f).At(0, .26f, 0).Rot(8, 0, 0).Torus(.27f, .038f, 36, 10);
            h[17] = k.Home().Build("Heiligenschein");

            k = K;
            k.Paint(0xFFD52E).At(0, .06f, -.02f).Ellipsoid(.2f, .145f, .25f, 18, 12);
            k.At(0, .13f, -.24f).Rot(-40, 0, 0).Ellipsoid(.075f, .04f, .1f, 10, 6);
            k.At(0, .28f, .13f).Sphere(.135f, 16, 11);
            foreach (int s in new[] { -1, 1 })
            {
                k.At(s * .185f, .08f, -.04f).Rot(0, s * 8, 0).Ellipsoid(.04f, .085f, .14f, 10, 8);
                k.Paint(0x1A1226).At(s * .06f, .315f, .235f).Sphere(.024f, 8, 6);
                k.Paint(0xFFD52E);
            }
            k.Paint(0xFF8A1F).At(0, .265f, .275f).Ellipsoid(.06f, .024f, .062f, 10, 6);
            h[18] = k.Home().Build("Badeente");

            k = K;
            k.Paint(0xFFF3A8, 0, 1.3f).At(0, .33f, 0).Ellipsoid(.2f, .21f, .2f, 18, 14);
            k.At(0, .1f, 0).Cyl(.095f, .16f, .14f, 18, .01f);
            k.Paint(0xAEB6C9).At(0, -.03f, 0).Cyl(.09f, .1f, .15f, 16, .01f);
            for (int i = 0; i < 3; i++) k.At(0, .01f + i * .042f, 0).Torus(.098f, .014f, 18, 6);
            h[19] = k.Home().Build("Glühbirne");
            return h;
        }

        // ---- Accessoires (Ursprung = Gesicht bzw. Körpermitte, siehe Actors) ----
        private static MeshKit Moustache()
        {
            var k = K;
            foreach (int s in new[] { -1, 1 })
            {
                k.Paint(0x5A3216).At(s * .075f, -.115f, .035f).Rot(0, 0, s * 12).Ellipsoid(.095f, .042f, .035f, 14, 8);
                k.At(s * .175f, -.1f, .02f).Rot(0, 0, s * 42).Ellipsoid(.055f, .024f, .024f, 10, 6);
            }
            return k.Home();
        }

        private static MeshKit Blush()
        {
            var k = K;
            foreach (int s in new[] { -1, 1 })
                k.Paint(0xFF7F9E, 0, .1f).At(s * .275f, -.115f, .0f).Rot(0, s * 28, 0).Ellipsoid(.062f, .042f, .02f, 12, 8);
            return k.Home();
        }

        private static MeshKit Tongue()
        {
            var k = K;
            k.Paint(0xFF5F86).At(.025f, -.225f, .04f).Rot(18, 0, 6).Ellipsoid(.05f, .078f, .022f, 12, 9);
            k.Paint(0xD83A62).At(.025f, -.215f, .062f).Rot(18, 0, 6).Box(.008f, .085f, .006f, .002f);
            return k.Home();
        }

        private static Mesh[] BuildExtras()
        {
            var e = new Mesh[Avatar.Extras.Length];
            MeshKit k;

            k = K;
            foreach (int s in new[] { -1, 1 })
                k.Paint(0xE8315A).At(s * .19f, 0, .03f).Rot(0, 0, s * 90).Scale(1, 1, .5f).Cone(.1f, .19f, 12);
            k.Paint(0xB01E45).At(0, 0, .04f).Sphere(.045f, 10, 8);
            e[2] = k.Home().Build("Fliege");

            k = K;
            k.Paint(0xFF4F6E).At(0, 0, 0).Scale(1, 1.3f, 1).Torus(1f, .16f, 28, 10);
            e[3] = k.Home().Build("Schal");

            k = K;
            k.Paint(0x3D6BFF).At(0, 0, -.17f).Box(.5f, .56f, .3f, .1f, 3);
            k.Paint(0x2A4AC8).At(0, -.1f, -.33f).Box(.36f, .24f, .08f, .035f, 2);
            k.Paint(0xFFC21A).At(0, -.03f, -.375f).Box(.07f, .035f, .02f, .008f);
            foreach (int s in new[] { -1, 1 }) k.Paint(0x2A4AC8).At(s * .2f, .04f, .0f).Box(.07f, .5f, .1f, .03f);
            e[4] = k.Home().Build("Rucksack");

            k = K;
            {
                var a = new List<Vector2>();
                for (int i = 0; i <= 10; i++)
                {
                    float t = i / 10f;
                    a.Add(new Vector2(Mathf.Lerp(.34f, .52f, t), .34f - t * .92f));
                }
                k.Paint(0xC21E45);
                int seg = 14;
                for (int i = 0; i < 10; i++)
                    for (int j = 0; j < seg; j++)
                    {
                        Vector3 Pt(int r, int c)
                        {
                            float u = c / (float)seg * 2 - 1, t = r / 10f, w = Mathf.Lerp(.30f, .50f, t);
                            return new Vector3(u * w, .36f - t * .92f, -Mathf.Lerp(.05f, .26f, t) - (1 - u * u) * .07f
                                    + Mathf.Sin(u * 7) * .022f * t);
                        }
                        var p0 = Pt(i, j);
                        var p1 = Pt(i, j + 1);
                        var p2 = Pt(i + 1, j + 1);
                        var p3 = Pt(i + 1, j);
                        k.Quad(p0, p1, p2, p3);
                        k.Quad(p1, p0, p3, p2);
                    }
                k.Paint(0xFFC928).At(0, .36f, -.03f).Rot(0, 0, 90).Move(0, -.3f, 0).Capsule(.035f, .6f, 8);
            }
            e[5] = k.Home().Build("Umhang");

            return e;
        }
    }
}
