using System;
using System.Text;

namespace LanParty.Core
{
    /// <summary>Ungültige oder abgeschnittene Netzwerkdaten.</summary>
    public sealed class ProtocolException : Exception
    {
        public ProtocolException(string m) : base(m) { }
    }

    /// <summary>Kompakter Schreibpuffer (Little Endian) mit Helfern für quantisierte Werte.</summary>
    public sealed class NetWriter
    {
        public byte[] Data;
        public int Length;

        public NetWriter(int capacity = 256)
        {
            Data = new byte[capacity];
        }

        public NetWriter Reset()
        {
            Length = 0;
            return this;
        }

        private void Need(int n)
        {
            if (Length + n > Data.Length) Array.Resize(ref Data, Math.Max(Data.Length * 2, Length + n));
        }

        public void Byte(int v)
        {
            Need(1);
            Data[Length++] = (byte)v;
        }

        public void SByte(int v) => Byte((byte)(sbyte)Mx.Clamp(v, -127, 127));
        public void Bool(bool v) => Byte(v ? 1 : 0);

        public void UShort(int v)
        {
            Need(2);
            Data[Length++] = (byte)v;
            Data[Length++] = (byte)(v >> 8);
        }

        public void Short(int v) => UShort((ushort)(short)Mx.Clamp(v, short.MinValue, short.MaxValue));

        public void UInt(uint v)
        {
            Need(4);
            Data[Length++] = (byte)v;
            Data[Length++] = (byte)(v >> 8);
            Data[Length++] = (byte)(v >> 16);
            Data[Length++] = (byte)(v >> 24);
        }

        public void Int(int v) => UInt((uint)v);

        public void ULong(ulong v)
        {
            UInt((uint)v);
            UInt((uint)(v >> 32));
        }

        public void Float(float v) => UInt((uint)BitConverter.SingleToInt32Bits(v));

        /// <summary>Wert aus [min,max] mit 16 Bit Auflösung.</summary>
        public void Q16(float v, float min, float max) => UShort((int)MathF.Round(Mx.InvLerp(min, max, v) * 65535f));

        /// <summary>Wert aus [min,max] mit 8 Bit Auflösung.</summary>
        public void Q8(float v, float min, float max) => Byte((int)MathF.Round(Mx.InvLerp(min, max, v) * 255f));
        public void Angle8(float rad) => Byte((int)MathF.Round(Mx.Mod(rad, Mx.Tau) / Mx.Tau * 256f) & 255);
        public void Angle16(float rad) => UShort((int)MathF.Round(Mx.Mod(rad, Mx.Tau) / Mx.Tau * 65536f) & 65535);

        public void V2(V2 v)
        {
            Float(v.X);
            Float(v.Y);
        }

        public void V3(V3 v)
        {
            Float(v.X);
            Float(v.Y);
            Float(v.Z);
        }

        public void Str(string s, int maxBytes = 255)
        {
            byte[] b = Encoding.UTF8.GetBytes(s ?? "");
            int n = Math.Min(b.Length, maxBytes);
            while (n > 0 && n < b.Length && (b[n] & 0xC0) == 0x80) n--;    // nicht mitten im UTF-8-Zeichen abschneiden
            UShort(n);
            Bytes(b, 0, n);
        }

        public void Bytes(byte[] src, int off, int n)
        {
            Need(n);
            Buffer.BlockCopy(src, off, Data, Length, n);
            Length += n;
        }

        public void Append(NetWriter o) => Bytes(o.Data, 0, o.Length);

        public byte[] ToArray()
        {
            var a = new byte[Length];
            Buffer.BlockCopy(Data, 0, a, 0, Length);
            return a;
        }
    }

    /// <summary>Lesepuffer mit strikter Längenprüfung – kaputte Pakete werfen eine ProtocolException statt Unsinn zu liefern.</summary>
    public sealed class NetReader
    {
        public byte[] Data;
        public int Pos, End;

        public NetReader()
        {
            Data = Array.Empty<byte>();
        }

        public NetReader(byte[] d, int off, int len)
        {
            Set(d, off, len);
        }

        public NetReader(byte[] d)
        {
            Set(d, 0, d.Length);
        }

        public void Set(byte[] d, int off, int len)
        {
            Data = d;
            Pos = off;
            End = off + len;
        }

        public int Left => End - Pos;

        private void Need(int n)
        {
            if (n < 0 || Pos + n > End) throw new ProtocolException("Paket zu kurz");
        }

        public byte Byte()
        {
            Need(1);
            return Data[Pos++];
        }

        public sbyte SByte() => (sbyte)Byte();
        public bool Bool() => Byte() != 0;

        public ushort UShort()
        {
            Need(2);
            int v = Data[Pos] | (Data[Pos + 1] << 8);
            Pos += 2;
            return (ushort)v;
        }

        public short Short() => (short)UShort();

        public uint UInt()
        {
            Need(4);
            uint v = (uint)(Data[Pos] | (Data[Pos + 1] << 8) | (Data[Pos + 2] << 16) | (Data[Pos + 3] << 24));
            Pos += 4;
            return v;
        }

        public int Int() => (int)UInt();

        public ulong ULong()
        {
            ulong a = UInt();
            return a | ((ulong)UInt() << 32);
        }

        public float Float()
        {
            float f = BitConverter.Int32BitsToSingle(Int());
            if (float.IsNaN(f) || float.IsInfinity(f)) throw new ProtocolException("Ungültige Zahl");
            return f;
        }

        public float Q16(float min, float max) => min + (max - min) * (UShort() / 65535f);
        public float Q8(float min, float max) => min + (max - min) * (Byte() / 255f);
        public float Angle8() => Mx.Wrap(Byte() / 256f * Mx.Tau);
        public float Angle16() => Mx.Wrap(UShort() / 65536f * Mx.Tau);

        public V2 V2()
        {
            float x = Float();
            return new V2(x, Float());
        }

        public V3 V3()
        {
            float x = Float(), y = Float();
            return new V3(x, y, Float());
        }

        public string Str(int maxBytes = 1024)
        {
            int n = UShort();
            if (n > maxBytes) throw new ProtocolException("Text zu lang");
            Need(n);
            string s = Encoding.UTF8.GetString(Data, Pos, n);
            Pos += n;
            return s;
        }

        public byte[] Bytes(int n)
        {
            Need(n);
            var b = new byte[n];
            Buffer.BlockCopy(Data, Pos, b, 0, n);
            Pos += n;
            return b;
        }
    }
}
