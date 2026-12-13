using System;

namespace Survivors.Protocol
{
    /// <summary>Пакет зіпсований або чужий. Такий пакет просто відкидаємо.</summary>
    public sealed class ProtocolException : Exception
    {
        public ProtocolException(string message) : base(message) { }
    }

    /// <summary>Пише значення довільної бітової ширини, молодші біти першими. Пара до Java BitWriter.</summary>
    public sealed class BitWriter
    {
        private readonly byte[] buffer;
        private readonly int start;
        private ulong scratch;
        private int scratchBits;
        private int position;

        public BitWriter(byte[] buffer, int offset)
        {
            this.buffer = buffer;
            start = position = offset;
        }

        public void Write(int value, int bits)
        {
            scratch |= ((ulong)(uint)value & ((1UL << bits) - 1)) << scratchBits;
            scratchBits += bits;
            while (scratchBits >= 8)
            {
                buffer[position++] = (byte)scratch;
                scratch >>= 8;
                scratchBits -= 8;
            }
        }

        /// <summary>Дописує останній неповний байт і повертає, скільки байтів зайняв увесь запис.</summary>
        public int Flush()
        {
            if (scratchBits > 0)
            {
                buffer[position++] = (byte)scratch;
                scratch = 0;
                scratchBits = 0;
            }
            return position - start;
        }
    }

    /// <summary>Читає те, що записав BitWriter. Ніколи не виходить за межі пакета.</summary>
    public sealed class BitReader
    {
        private readonly byte[] buffer;
        private readonly int limit;
        private ulong scratch;
        private int scratchBits;
        private int position;

        public BitReader(byte[] buffer, int offset, int length)
        {
            this.buffer = buffer;
            position = offset;
            limit = offset + length;
        }

        public int Read(int bits)
        {
            while (scratchBits < bits)
            {
                if (position >= limit) throw new ProtocolException("read past the end of the packet");
                scratch |= (ulong)buffer[position++] << scratchBits;
                scratchBits += 8;
            }
            int value = (int)(uint)(scratch & ((1UL << bits) - 1));
            scratch >>= bits;
            scratchBits -= bits;
            return value;
        }

        public int ReadSigned(int bits)
        {
            int shift = 32 - bits;
            return Read(bits) << shift >> shift;
        }

        public bool ReadBool() => Read(1) != 0;

        public float ReadFloat() => BitConverter.Int32BitsToSingle(Read(32));
    }

    /// <summary>Байт-вирівняний little-endian запис для повідомлень без бітового пакування.</summary>
    public sealed class ByteWriter
    {
        public readonly byte[] Data;
        public int Position;

        public ByteWriter(byte[] data, int position = 0)
        {
            Data = data;
            Position = position;
        }

        public void U8(int v) => Data[Position++] = (byte)v;
        public void U16(int v) { U8(v); U8(v >> 8); }
        public void I32(int v) { U16(v); U16(v >> 16); }
        public void I64(long v) { I32((int)v); I32((int)(v >> 32)); }

        public void Bytes(byte[] v)
        {
            Buffer.BlockCopy(v, 0, Data, Position, v.Length);
            Position += v.Length;
        }
    }

    public sealed class ByteReader
    {
        private readonly byte[] data;
        private readonly int limit;
        public int Position { get; private set; }

        public ByteReader(byte[] data, int offset, int length)
        {
            this.data = data;
            Position = offset;
            limit = offset + length;
        }

        public ByteReader(byte[] data) : this(data, 0, data.Length) { }

        public int Remaining => limit - Position;

        public int U8()
        {
            if (Position >= limit) throw new ProtocolException("payload too short");
            return data[Position++];
        }

        public int U16() => U8() | U8() << 8;
        public int I32() => U16() | U16() << 16;
        public long I64() => (uint)I32() | (long)I32() << 32;
        public float F32() => BitConverter.Int32BitsToSingle(I32());

        public byte[] Bytes(int length)
        {
            if (Remaining < length) throw new ProtocolException("payload too short");
            var result = new byte[length];
            Buffer.BlockCopy(data, Position, result, 0, length);
            Position += length;
            return result;
        }

        public string ShortString() => System.Text.Encoding.UTF8.GetString(Bytes(U8()));
    }
}
