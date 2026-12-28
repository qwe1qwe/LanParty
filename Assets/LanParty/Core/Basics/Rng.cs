using System;
using System.Collections.Generic;

namespace LanParty.Core
{
    /// <summary>
    /// Deterministischer Zufallsgenerator (xoshiro-ähnlich, 32 Bit). Server und Clients erzeugen aus demselben
    /// Startwert exakt dieselben Level – System.Random wäre zwischen .NET und Unity/Mono nicht garantiert gleich.
    /// </summary>
    public sealed class Rng
    {
        private uint _a, _b, _c, _d;

        public Rng(int seed)
        {
            uint z = (uint)seed;
            _a = Split(ref z);
            _b = Split(ref z);
            _c = Split(ref z);
            _d = Split(ref z) | 1;
        }

        private static uint Split(ref uint s)
        {
            s += 0x9E3779B9;
            uint z = s;
            z = (z ^ (z >> 16)) * 0x85EBCA6B;
            z = (z ^ (z >> 13)) * 0xC2B2AE35;
            return z ^ (z >> 16);
        }

        public uint NextUInt()
        {
            uint r = _b * 5;
            r = ((r << 7) | (r >> 25)) * 9;
            uint t = _b << 9;
            _c ^= _a;
            _d ^= _b;
            _b ^= _c;
            _a ^= _d;
            _c ^= t;
            _d = (_d << 11) | (_d >> 21);

            return r;
        }

        /// <summary>[0, 1)</summary>
        public float Float() => (NextUInt() >> 8) * (1f / 16777216f);
        public float Range(float a, float b) => a + (b - a) * Float();

        /// <summary>[a, b) – obere Grenze ausgeschlossen</summary>
        public int Range(int a, int b) => b <= a ? a : a + (int)(NextUInt() % (uint)(b - a));
        public bool Chance(float p) => Float() < p;
        public float Sign() => (NextUInt() & 1) == 0 ? -1f : 1f;

        public V2 InCircle(float r)
        {
            float a = Float() * Mx.Tau;
            float d = r * MathF.Sqrt(Float());
            return V2.FromAngle(a) * d;
        }

        public T Pick<T>(IList<T> list) => list[Range(0, list.Count)];

        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Range(0, i + 1);
                T t = list[i];
                list[i] = list[j];
                list[j] = t;
            }
        }
    }
}
