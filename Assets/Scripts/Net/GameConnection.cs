using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Survivors.Protocol;

namespace Survivors
{
    public enum ConnectionState { Connecting, Connected, Denied, Disconnected, TimedOut }

    /// <summary>
    /// UDP-з'єднання з ігровим сервером: handshake, підтвердження пакетів, надійні повідомлення, ping.
    /// Про саму гру нічого не знає — віддає розібрані снапшоти й повідомлення через події.
    ///
    /// <para>Окремого потоку немає: сокет неблокуючий, Poll викликається щокадру з головного потоку.</para>
    /// </summary>
    public sealed class GameConnection : IDisposable
    {
        private const double HandshakeResend = 0.25, HandshakeTimeout = 10, PingInterval = 0.5, SilenceTimeout = 5;
        private const int ConnectRequestSize = 1000; // сервер вимагає «важкий» перший пакет: захист від amplification
        private const int SioUdpConnReset = -1744830452;

        public event Action<Snapshot> SnapshotReceived;
        public event Action<int, ByteReader> MessageReceived;

        public ConnectionState State { get; private set; } = ConnectionState.Connecting;
        public DisconnectReason Reason { get; private set; }
        public ConnectAccept Accept { get; private set; }
        public float RttMillis { get; private set; }
        public long BytesReceived { get; private set; }
        public long BytesSent { get; private set; }
        public int MissingBaseline => decoder?.MissingBaseline ?? 0;

        private readonly Socket socket;
        private readonly byte[] token;
        private readonly byte[] receiveBuffer = new byte[2048];
        private readonly byte[] sendBuffer = new byte[Packet.MaxSize];
        private readonly ReceivedPackets received = new ReceivedPackets();
        private readonly ReliableChannel reliable = new ReliableChannel();
        private readonly FragmentAssembler fragments = new FragmentAssembler();
        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private SnapshotDecoder decoder;
        private byte[] cookie;
        private int nextSequence = 1, pingId;
        private double lastHandshake = double.NegativeInfinity, lastPing, lastHeard;

        public GameConnection(string host, int port, byte[] connectToken)
        {
            token = connectToken;
            IPAddress address = IPAddress.TryParse(host, out IPAddress ip) ? ip
                : Array.Find(Dns.GetHostAddresses(host), a => a.AddressFamily == AddressFamily.InterNetwork)
                  ?? throw new SocketException((int)SocketError.HostNotFound);
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            try
            {
                // Без цього Windows після «port unreachable» сипле помилками на кожне читання сокета.
                socket.IOControl(SioUdpConnReset, new byte[] { 0 }, null);
            }
            catch (Exception)
            {
                // Не Windows — там такої поведінки й немає.
            }
            socket.Connect(address, port); // чужі пакети після цього відсіює сама ОС
        }

        private double Now => clock.Elapsed.TotalSeconds;

        /// <summary>Розбирає все, що прийшло, і надсилає службові пакети. Викликати щокадру.</summary>
        public void Poll()
        {
            while (State == ConnectionState.Connecting || State == ConnectionState.Connected)
            {
                int length;
                try
                {
                    if (socket.Available == 0) break;
                    length = socket.Receive(receiveBuffer);
                }
                catch (SocketException)
                {
                    break; // UDP: вважаємо, що пакет загубився; справжній розрив покаже тиша
                }
                BytesReceived += length;
                try
                {
                    Handle(length);
                }
                catch (ProtocolException)
                {
                    // Зіпсований пакет — пропускаємо.
                }
            }

            if (State == ConnectionState.Connecting) Handshake();
            else if (State == ConnectionState.Connected) Maintain();
        }

        public void Send(int reliableType, byte[] data) => reliable.Enqueue(reliableType, data);

        public void SendInput(int lastSnapshotTick, int newestViewTick, int firstSeq, IReadOnlyList<InputCommand> commands)
        {
            ByteWriter w = BeginSequenced(PacketType.Input, out _);
            var bits = new BitWriter(sendBuffer, w.Position);
            InputMessage.Write(bits, lastSnapshotTick, newestViewTick, firstSeq, commands);
            w.Position += bits.Flush();
            Finish(w);
        }

        public void Dispose()
        {
            if (State == ConnectionState.Connected)
            {
                // Підтвердження не чекаємо, тож надсилаємо тричі: раптом один загубиться.
                for (int i = 0; i < 3; i++)
                {
                    ByteWriter w = BeginSequenced(PacketType.Disconnect, out _);
                    w.U8((int)DisconnectReason.ClientQuit);
                    Finish(w);
                }
                State = ConnectionState.Disconnected;
            }
            socket.Close();
        }

        private void Handle(int length)
        {
            PacketHeader header = Packet.ReadHeader(receiveBuffer, length);
            var payload = new ByteReader(receiveBuffer, Packet.HeaderSize, length - Packet.HeaderSize);

            if (State == ConnectionState.Connecting)
            {
                switch (header.Type)
                {
                    case PacketType.Challenge:
                        cookie = payload.Bytes(24);
                        lastHandshake = double.NegativeInfinity; // відповідаємо одразу
                        break;
                    case PacketType.ConnectAccept:
                        Accept = new ConnectAccept(payload);
                        decoder = new SnapshotDecoder(SnapshotFormat.FromFlags(Accept.Flags));
                        State = ConnectionState.Connected;
                        lastHeard = Now;
                        Send(ReliableType.ClientReady, Array.Empty<byte>());
                        break;
                    case PacketType.ConnectDeny:
                        Reason = (DisconnectReason)payload.U8();
                        State = ConnectionState.Denied;
                        break;
                }
                return;
            }

            if (header.SessionKey != Accept.SessionKey || !received.OnReceived(header.Sequence)) return;
            lastHeard = Now;
            reliable.OnPacketAcked(header.Ack);
            for (int i = 0; i < 32; i++)
                if ((header.AckBits & (1 << i)) != 0) reliable.OnPacketAcked((header.Ack - 1 - i) & 0xFFFF);

            switch (header.Type)
            {
                case PacketType.Snapshot:
                    OnSnapshot(new BitReader(receiveBuffer, Packet.HeaderSize, length - Packet.HeaderSize));
                    break;
                case PacketType.SnapshotFragment:
                    BitReader complete = fragments.Accept(receiveBuffer, length);
                    if (complete != null) OnSnapshot(complete);
                    break;
                case PacketType.Reliable:
                    reliable.Receive(payload, (type, data) => MessageReceived?.Invoke(type, data));
                    break;
                case PacketType.Pong:
                    payload.U16();
                    long echo = payload.I64();
                    payload.I32(); // тік сервера: годинник ведемо за снапшотами
                    int processing = payload.I32();
                    float sample = Math.Max(0, (Micros() - echo - processing) / 1000f);
                    RttMillis = RttMillis == 0 ? sample : RttMillis + (sample - RttMillis) * 0.125f;
                    break;
                case PacketType.Disconnect:
                    Reason = (DisconnectReason)payload.U8();
                    State = ConnectionState.Disconnected;
                    break;
            }
        }

        private void OnSnapshot(BitReader bits)
        {
            Snapshot s = decoder.Decode(bits);
            if (s != null) SnapshotReceived?.Invoke(s);
        }

        private void Handshake()
        {
            if (Now > HandshakeTimeout)
            {
                State = ConnectionState.TimedOut;
                return;
            }
            if (Now - lastHandshake < HandshakeResend) return;
            lastHandshake = Now;
            ByteWriter w;
            if (cookie == null)
            {
                w = Packet.Begin(sendBuffer, new PacketHeader(PacketType.ConnectRequest));
                int payloadStart = w.Position;
                w.U16(token.Length);
                w.Bytes(token);
                while (w.Position < payloadStart + ConnectRequestSize) w.U8(0);
            }
            else
            {
                w = Packet.Begin(sendBuffer, new PacketHeader(PacketType.ChallengeResponse));
                w.Bytes(cookie);
                w.U16(token.Length);
                w.Bytes(token);
            }
            Finish(w);
        }

        private void Maintain()
        {
            if (Now - lastHeard > SilenceTimeout)
            {
                State = ConnectionState.TimedOut;
                return;
            }
            if (Now - lastPing >= PingInterval)
            {
                lastPing = Now;
                ByteWriter w = BeginSequenced(PacketType.Ping, out _);
                w.U16(pingId++);
                w.I64(Micros());
                Finish(w);
            }
            List<ReliableMessage> due = reliable.CollectDue(Now, Math.Max(0.1, RttMillis * 1.25 / 1000));
            if (due.Count > 0)
            {
                ByteWriter w = BeginSequenced(PacketType.Reliable, out int sequence);
                reliable.Write(w, due, sequence);
                Finish(w);
            }
        }

        private ByteWriter BeginSequenced(PacketType type, out int sequence)
        {
            sequence = nextSequence;
            nextSequence = Sequence.Next(nextSequence);
            return Packet.Begin(sendBuffer, new PacketHeader(type, Accept.SessionKey, sequence, received.Ack, received.AckBits));
        }

        private void Finish(ByteWriter w)
        {
            Packet.Seal(sendBuffer, w.Position);
            BytesSent += w.Position;
            try
            {
                socket.Send(sendBuffer, w.Position, SocketFlags.None);
            }
            catch (SocketException)
            {
                // Не відправилось — для UDP це те саме, що загубилось.
            }
        }

        private long Micros() => (long)(clock.Elapsed.TotalMilliseconds * 1000);
    }
}
