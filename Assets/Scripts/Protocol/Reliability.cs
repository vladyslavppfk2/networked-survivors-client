using System;
using System.Collections.Generic;

namespace Survivors.Protocol
{
    /// <summary>Які пакети ми отримали: найновіший номер і 32 біти про попередні. Їде в кожному нашому заголовку.</summary>
    public sealed class ReceivedPackets
    {
        private bool any;
        public int Ack { get; private set; }
        public int AckBits { get; private set; }

        /// <summary>false — дублікат або надто старий пакет, його треба пропустити.</summary>
        public bool OnReceived(int sequence)
        {
            if (!any)
            {
                any = true;
                Ack = sequence;
                return true;
            }
            if (Sequence.IsNewer(sequence, Ack))
            {
                int diff = Sequence.Distance(sequence, Ack);
                int bits = diff >= 32 ? 0 : AckBits << diff;
                if (diff <= 32) bits |= 1 << (diff - 1);
                AckBits = bits;
                Ack = sequence;
                return true;
            }
            int behind = Sequence.Distance(Ack, sequence);
            if (behind == 0 || behind > 32) return false;
            int bit = 1 << (behind - 1);
            if ((AckBits & bit) != 0) return false;
            AckBits |= bit;
            return true;
        }
    }

    public sealed class ReliableMessage
    {
        public int Id, Type;
        public byte[] Data;
        public double LastSent = double.NegativeInfinity;
    }

    /// <summary>
    /// Надійні повідомлення поверх UDP: повторюємо, доки пакет із ними не підтвердять,
    /// а на прийомі відкидаємо дублікати й відновлюємо порядок.
    /// </summary>
    public sealed class ReliableChannel
    {
        private const int Window = 256;

        private readonly List<ReliableMessage> pending = new List<ReliableMessage>();
        private readonly Dictionary<int, List<ReliableMessage>> sentInPacket = new Dictionary<int, List<ReliableMessage>>();
        private readonly Dictionary<int, ReliableMessage> outOfOrder = new Dictionary<int, ReliableMessage>();
        private int nextSendId, nextReceiveId;

        public void Enqueue(int type, byte[] data)
        {
            pending.Add(new ReliableMessage { Id = nextSendId, Type = type, Data = data });
            nextSendId = Sequence.Next(nextSendId);
        }

        /// <summary>Повідомлення, які час (повторно) надіслати. Порожній список — пакет не потрібен.</summary>
        public List<ReliableMessage> CollectDue(double now, double resendAfter)
        {
            var due = new List<ReliableMessage>();
            int bytes = 1;
            foreach (ReliableMessage m in pending)
            {
                if (now - m.LastSent < resendAfter) continue;
                bytes += 5 + m.Data.Length;
                if (due.Count == 32 || bytes > Packet.MaxPayload) break;
                m.LastSent = now;
                due.Add(m);
            }
            return due;
        }

        public void Write(ByteWriter w, List<ReliableMessage> messages, int packetSequence)
        {
            w.U8(messages.Count);
            foreach (ReliableMessage m in messages)
            {
                w.U16(m.Id);
                w.U8(m.Type);
                w.U16(m.Data.Length);
                w.Bytes(m.Data);
            }
            sentInPacket[packetSequence] = messages;
        }

        public void OnPacketAcked(int sequence)
        {
            if (!sentInPacket.TryGetValue(sequence, out List<ReliableMessage> messages)) return;
            foreach (ReliableMessage m in messages) pending.Remove(m);
            sentInPacket.Remove(sequence);
        }

        /// <summary>Розбирає пакет RELIABLE і віддає повідомлення, для яких уже прийшли всі попередні.</summary>
        public void Receive(ByteReader r, Action<int, ByteReader> deliver)
        {
            int count = r.U8();
            for (int i = 0; i < count; i++)
            {
                var m = new ReliableMessage { Id = r.U16(), Type = r.U8() };
                m.Data = r.Bytes(r.U16());
                if (Sequence.Distance(m.Id, nextReceiveId) < Window) outOfOrder[m.Id] = m;
            }
            while (outOfOrder.TryGetValue(nextReceiveId, out ReliableMessage next))
            {
                outOfOrder.Remove(nextReceiveId);
                nextReceiveId = Sequence.Next(nextReceiveId);
                deliver(next.Type, new ByteReader(next.Data));
            }
        }
    }
}
