using LanParty.Core;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;

namespace LanParty.Client
{
    /// <summary>Brücke zwischen den Typen der Spiellogik und Unity.</summary>
    public static class Conv
    {
        public static Vector3 U(this V3 v) => new Vector3(v.X, v.Y, v.Z);
        public static Vector2 U(this V2 v) => new Vector2(v.X, v.Y);

        /// <summary>Bodenkoordinate (X/Z) auf Höhe y.</summary>
        public static Vector3 Ground(this V2 v, float y = 0) => new Vector3(v.X, y, v.Y);
        public static V3 Core(this Vector3 v) => new V3(v.x, v.y, v.z);
        public static V2 Core(this Vector2 v) => new V2(v.x, v.y);

        public static Color Hex(int rgb, float a = 1f) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
        public static Color A(this Color c, float a) => new Color(c.r, c.g, c.b, a);
        public static Color Mul(this Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, c.a);

        public static Color Mix(Color a, Color b, float t) => new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t,
                a.a + (b.a - a.a) * t);

        public static Color Hue(float h, float s = 0.8f, float v = 1f)
        {
            h = Mx.Mod(h, 1f) * 6f;
            int i = (int)h;
            float f = h - i, p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f));

            switch (i % 6)
            {
                case 0: return new Color(v, t, p);
                case 1: return new Color(q, v, p);
                case 2: return new Color(p, v, t);
                case 3: return new Color(p, q, v);
                case 4: return new Color(t, p, v);
                default: return new Color(v, p, q);
            }
        }

        public static Color PlayerColor(int colorIndex) => Hex(Avatar.Colors[colorIndex % Avatar.Colors.Length]);

        /// <summary>Weiß oder Dunkel – je nachdem, was auf der Farbe besser lesbar ist.</summary>
        public static Color Ink(Color c) => c.r * 0.35f + c.g * 0.55f + c.b * 0.12f > 0.62f ? Hex(0x2B2145) : Color.white;
    }

    /// <summary>Bewegungskurven für Oberfläche und Effekte.</summary>
    public static class Ease
    {
        public static float OutBack(float t)
        {
            t = Mx.Clamp01(t);
            const float c = 1.70158f;
            float u = t - 1;
            return 1 + (c + 1) * u * u * u + c * u * u;
        }

        public static float OutCubic(float t)
        {
            t = 1 - Mx.Clamp01(t);
            return 1 - t * t * t;
        }

        public static float InCubic(float t)
        {
            t = Mx.Clamp01(t);
            return t * t * t;
        }

        public static float OutElastic(float t)
        {
            t = Mx.Clamp01(t);
            return t <= 0 ? 0 : t >= 1 ? 1 : Mathf.Pow(2, -10 * t) * Mathf.Sin((t * 10 - 0.75f) * (2 * Mathf.PI / 3)) + 1;
        }

        public static float OutBounce(float t)
        {
            t = Mx.Clamp01(t);
            const float n = 7.5625f, d = 2.75f;

            if (t < 1 / d) return n * t * t;
            if (t < 2 / d)
            {
                t -= 1.5f / d;
                return n * t * t + 0.75f;
            }
            if (t < 2.5f / d)
            {
                t -= 2.25f / d;
                return n * t * t + 0.9375f;
            }
            t -= 2.625f / d;
            return n * t * t + 0.984375f;
        }

        public static float Smooth(float t) => Mx.Smooth(t);

        /// <summary>0→1→0 im Verlauf von t (0..1).</summary>
        public static float Pulse(float t) => t <= 0 || t >= 1 ? 0 : Mathf.Sin(t * Mathf.PI);
    }
}
