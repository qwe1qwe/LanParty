using System;

namespace LanParty.Core
{
    /// <summary>2D-Vektor der Spiellogik. Bewusst unabhängig von Unity, damit der Server ohne Engine läuft.</summary>
    public struct V2 : IEquatable<V2>
    {
        public float X, Y;

        public V2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public static readonly V2 Zero = new V2(0, 0);
        public static readonly V2 One = new V2(1, 1);
        public static readonly V2 Up = new V2(0, 1);
        public static readonly V2 Right = new V2(1, 0);

        public static V2 operator +(V2 a, V2 b) => new V2(a.X + b.X, a.Y + b.Y);
        public static V2 operator -(V2 a, V2 b) => new V2(a.X - b.X, a.Y - b.Y);
        public static V2 operator -(V2 a) => new V2(-a.X, -a.Y);
        public static V2 operator *(V2 a, float f) => new V2(a.X * f, a.Y * f);
        public static V2 operator *(float f, V2 a) => new V2(a.X * f, a.Y * f);
        public static V2 operator /(V2 a, float f) => new V2(a.X / f, a.Y / f);
        public static bool operator ==(V2 a, V2 b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(V2 a, V2 b) => !(a == b);

        public float SqrLen => X * X + Y * Y;
        public float Len => MathF.Sqrt(X * X + Y * Y);

        public V2 Norm
        {
            get
            {
                float l = Len;
                return l > 1e-6f ? new V2(X / l, Y / l) : Zero;
            }
        }

        public V2 Perp => new V2(-Y, X);

        /// <summary>Winkel im Bogenmaß; 0 = +Y (vorwärts), im Uhrzeigersinn positiv – passend zu Unitys Y-Drehung.</summary>
        public float Heading => MathF.Atan2(X, Y);

        public V2 ClampLen(float max)
        {
            float l2 = SqrLen;
            return l2 > max * max ? this * (max / MathF.Sqrt(l2)) : this;
        }

        public V2 Rotate(float rad)
        {
            float c = MathF.Cos(rad), s = MathF.Sin(rad);
            return new V2(X * c - Y * s, X * s + Y * c);
        }

        public static V2 FromHeading(float rad) => new V2(MathF.Sin(rad), MathF.Cos(rad));
        public static V2 FromAngle(float rad) => new V2(MathF.Cos(rad), MathF.Sin(rad));
        public static float Dot(V2 a, V2 b) => a.X * b.X + a.Y * b.Y;
        public static float Cross(V2 a, V2 b) => a.X * b.Y - a.Y * b.X;
        public static float Dist(V2 a, V2 b) => (a - b).Len;
        public static float SqrDist(V2 a, V2 b) => (a - b).SqrLen;
        public static V2 Lerp(V2 a, V2 b, float t) => new V2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

        public bool Equals(V2 o) => this == o;
        public override bool Equals(object o) => o is V2 v && this == v;
        public override int GetHashCode() => X.GetHashCode() * 397 ^ Y.GetHashCode();
        public override string ToString() => $"({X:0.##}, {Y:0.##})";
    }

    /// <summary>3D-Vektor, Y zeigt nach oben (wie in Unity).</summary>
    public struct V3 : IEquatable<V3>
    {
        public float X, Y, Z;

        public V3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public V3(V2 flat, float y)
        {
            X = flat.X;
            Y = y;
            Z = flat.Y;
        }

        public static readonly V3 Zero = new V3(0, 0, 0);
        public static readonly V3 Up = new V3(0, 1, 0);

        /// <summary>Projektion auf den Boden (X/Z).</summary>
        public V2 Flat
        {
            get => new V2(X, Z);
            set
            {
                X = value.X;
                Z = value.Y;
            }
        }

        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator -(V3 a) => new V3(-a.X, -a.Y, -a.Z);
        public static V3 operator *(V3 a, float f) => new V3(a.X * f, a.Y * f, a.Z * f);
        public static V3 operator *(float f, V3 a) => new V3(a.X * f, a.Y * f, a.Z * f);
        public static V3 operator /(V3 a, float f) => new V3(a.X / f, a.Y / f, a.Z / f);
        public static bool operator ==(V3 a, V3 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z;
        public static bool operator !=(V3 a, V3 b) => !(a == b);

        public float SqrLen => X * X + Y * Y + Z * Z;
        public float Len => MathF.Sqrt(SqrLen);

        public V3 Norm
        {
            get
            {
                float l = Len;
                return l > 1e-6f ? this / l : Zero;
            }
        }

        public static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public static float Dist(V3 a, V3 b) => (a - b).Len;
        public static V3 Lerp(V3 a, V3 b, float t) => new V3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

        public bool Equals(V3 o) => this == o;
        public override bool Equals(object o) => o is V3 v && this == v;
        public override int GetHashCode() => (X.GetHashCode() * 397 ^ Y.GetHashCode()) * 397 ^ Z.GetHashCode();
        public override string ToString() => $"({X:0.##}, {Y:0.##}, {Z:0.##})";
    }

    /// <summary>Kleine Mathe-Helfer.</summary>
    public static class Mx
    {
        public const float Pi = 3.14159265f;
        public const float Tau = 6.2831853f;
        public const float Deg = Pi / 180f;

        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float InvLerp(float a, float b, float v) => MathF.Abs(b - a) < 1e-9f ? 0 : Clamp01((v - a) / (b - a));
        public static float Approach(float v, float target, float step) => v < target ? MathF.Min(v + step, target) : MathF.Max(v - step, target);

        public static V2 Approach(V2 v, V2 target, float step)
        {
            V2 d = target - v;
            float l = d.Len;
            return l <= step || l < 1e-6f ? target : v + d * (step / l);
        }

        public static float Wrap(float a)
        {
            a %= Tau;
            if (a > Pi) a -= Tau;
            else if (a < -Pi) a += Tau;
            return a;
        }

        public static float AngleDelta(float from, float to) => Wrap(to - from);
        public static float LerpAngle(float a, float b, float t) => a + Wrap(b - a) * t;

        public static float ApproachAngle(float a, float target, float step)
        {
            float d = Wrap(target - a);
            return MathF.Abs(d) <= step ? target : a + MathF.Sign(d) * step;
        }

        public static float Smooth(float t)
        {
            t = Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        /// <summary>Framerate-unabhängige Glättung.</summary>
        public static float Damp(float a, float b, float lambda, float dt) => Lerp(a, b, 1 - MathF.Exp(-lambda * dt));
        public static int CeilDiv(int a, int b) => (a + b - 1) / b;

        public static float Mod(float a, float m)
        {
            float r = a % m;
            return r < 0 ? r + m : r;
        }

        /// <summary>Kürzester Abstand eines Punktes zu einer Strecke; liefert auch den Lotfußpunkt.</summary>
        public static float PointSegment(V2 p, V2 a, V2 b, out V2 closest)
        {
            V2 ab = b - a;
            float l2 = ab.SqrLen;
            float t = l2 < 1e-9f ? 0 : Clamp01(V2.Dot(p - a, ab) / l2);
            closest = a + ab * t;
            return V2.Dist(p, closest);
        }
    }
}
