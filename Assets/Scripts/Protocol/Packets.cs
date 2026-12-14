namespace Survivors.Protocol
{
    public enum PacketType : byte
    {
        ConnectRequest = 0x01,
        Challenge = 0x02,
        ChallengeResponse = 0x03,
        ConnectAccept = 0x04,
        ConnectDeny = 0x05,
        Disconnect = 0x06,
        Ping = 0x10,
        Pong = 0x11,
        Input = 0x20,
        Snapshot = 0x30,
        SnapshotFragment = 0x31,
        Reliable = 0x40,
    }

    public enum DisconnectReason
    {
        Unknown, InvalidToken, TokenExpired, MatchFull, NotInRoster, VersionMismatch,
        Timeout, Kicked, ServerShutdown, MatchEnded, ClientQuit, ServerFull,
    }

    /// <summary>Порівняння 16-бітних номерів, які обертаються по колу: після 65535 іде 0.</summary>
    public static class Sequence
    {
        public static int Next(int s) => (s + 1) & 0xFFFF;
        public static int Distance(int newer, int older) => (newer - older) & 0xFFFF;

        public static bool IsNewer(int a, int b)
        {
            int diff = Distance(a, b);
            return diff != 0 && diff < 0x8000;
        }
    }

    public readonly struct PacketHeader
    {
        public readonly PacketType Type;
        public readonly int SessionKey;
        public readonly int Sequence;
        public readonly int Ack;
        public readonly int AckBits;

        public PacketHeader(PacketType type, int sessionKey = 0, int sequence = 0, int ack = 0, int ackBits = 0)
        {
            Type = type;
            SessionKey = sessionKey;
            Sequence = sequence;
            Ack = ack;
            AckBits = ackBits;
        }
    }

    /// <summary>Заголовок (20 байт) і CRC32 пакета. Формат — NETWORK_PROTOCOL.md §2 у репозиторії сервера.</summary>
    public static class Packet
    {
        public const int ProtocolId = 0x5341;
        public const int Version = 4;
        public const int MaxSize = 1200;
        public const int HeaderSize = 20;
        public const int MaxPayload = MaxSize - HeaderSize;
        private const int CrcOffset = 4;

        private static readonly uint[] CrcTable = BuildCrcTable();

        /// <summary>Пише заголовок у початок буфера. CRC ставить Seal, коли весь пакет готовий.</summary>
        public static ByteWriter Begin(byte[] buffer, in PacketHeader h)
        {
            var w = new ByteWriter(buffer);
            w.U16(ProtocolId);
            w.U8(Version);
            w.U8((int)h.Type);
            w.I32(0);
            w.I32(h.SessionKey);
            w.U16(h.Sequence);
            w.U16(h.Ack);
            w.I32(h.AckBits);
            return w;
        }

        public static void Seal(byte[] buffer, int length) =>
            new ByteWriter(buffer, CrcOffset).I32((int)Crc(buffer, length));

        public static PacketHeader ReadHeader(byte[] data, int length)
        {
            if (length < HeaderSize || length > MaxSize) throw new ProtocolException("bad packet size " + length);
            var r = new ByteReader(data, 0, length);
            if (r.U16() != ProtocolId) throw new ProtocolException("bad protocol id");
            if (r.U8() != Version) throw new ProtocolException("unsupported protocol version");
            var type = (PacketType)r.U8();
            if (r.I32() != (int)Crc(data, length)) throw new ProtocolException("CRC mismatch");
            return new PacketHeader(type, r.I32(), r.U16(), r.U16(), r.I32());
        }

        /// <summary>CRC рахується з «сіллю» (id і версія протоколу), а саме поле CRC вважається нулями.</summary>
        private static uint Crc(byte[] data, int length)
        {
            uint crc = 0xFFFFFFFF;
            crc = CrcStep(crc, ProtocolId & 0xFF);
            crc = CrcStep(crc, ProtocolId >> 8);
            crc = CrcStep(crc, Version);
            for (int i = 0; i < length; i++)
            {
                bool crcField = i >= CrcOffset && i < CrcOffset + 4;
                crc = CrcStep(crc, crcField ? (byte)0 : data[i]);
            }
            return ~crc;
        }

        /// <summary>Один байт CRC32 (як java.util.zip.CRC32): починаємо з 0xFFFFFFFF, наприкінці інвертуємо.</summary>
        internal static uint CrcStep(uint crc, int b) => CrcTable[(crc ^ (uint)b) & 0xFF] ^ (crc >> 8);

        private static uint[] BuildCrcTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
                table[i] = c;
            }
            return table;
        }
    }
}
