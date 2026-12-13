using System;

namespace Survivors.Protocol
{
    public static class Quantization
    {
        public static float Position(int q) => (q - 32768) / 64f;
        public static float Velocity(int q) => (q - 1024) / 32f;
        public static float Angle(int q, int bits) => (float)(q * (2 * Math.PI) / (1 << bits));
        public static float Fraction(int q, int bits) => q / (float)((1 << bits) - 1);
    }

    /// <summary>Як читати снапшоти. Сервер повідомляє це один раз, прапорцями в CONNECT_ACCEPT.</summary>
    public readonly struct SnapshotFormat
    {
        public readonly bool Quantized, ProjectileEvents;

        public SnapshotFormat(bool quantized, bool projectileEvents)
        {
            Quantized = quantized;
            ProjectileEvents = projectileEvents;
        }

        public static SnapshotFormat FromFlags(int flags) => new SnapshotFormat((flags & 1) != 0, (flags & 8) != 0);
    }

    public enum EntityKind { Enemy, Projectile, Pickup }

    /// <summary>
    /// Сутності одного типу, впорядковані за слотом. Значення зберігаються такими, як прийшли з мережі:
    /// наступний delta-снапшот рахується саме від них, тож округляти їх тут не можна.
    /// </summary>
    public sealed class EntityTable
    {
        public const int X = 0, Y = 1, Heading = 2, Health = 3;

        public readonly EntityKind Kind;
        public readonly int FieldCount;
        public int Count { get; private set; }

        private int[] slots, generations, tags, values;

        public EntityTable(EntityKind kind, int capacity)
        {
            Kind = kind;
            FieldCount = kind == EntityKind.Enemy ? 4 : kind == EntityKind.Projectile ? 3 : 2;
            capacity = Math.Max(4, capacity);
            slots = new int[capacity];
            generations = new int[capacity];
            tags = new int[capacity];
            values = new int[capacity * FieldCount];
        }

        public int Slot(int i) => slots[i];
        public int Generation(int i) => generations[i];
        /// <summary>Тип ворога чи снаряда або цінність кристала.</summary>
        public int Tag(int i) => tags[i];
        public int Raw(int i, int field) => values[i * FieldCount + field];
        internal void SetRaw(int i, int field, int value) => values[i * FieldCount + field] = value;

        internal int Add(int slot, int generation, int tag)
        {
            if (Count == slots.Length)
            {
                Array.Resize(ref slots, Count * 2);
                Array.Resize(ref generations, Count * 2);
                Array.Resize(ref tags, Count * 2);
                Array.Resize(ref values, Count * 2 * FieldCount);
            }
            slots[Count] = slot;
            generations[Count] = generation;
            tags[Count] = tag;
            return Count++;
        }

        internal void AddFrom(EntityTable other, int i)
        {
            int index = Add(other.slots[i], other.generations[i], other.tags[i]);
            Array.Copy(other.values, i * FieldCount, values, index * FieldCount, FieldCount);
        }

        private int HeadingBits => Kind == EntityKind.Enemy ? 6 : 8;

        internal int FieldBits(int field, SnapshotFormat f)
        {
            if (field <= Y) return f.Quantized ? 16 : 32;
            if (field == Heading) return f.Quantized ? HeadingBits : 32;
            return f.Quantized ? 5 : 16;
        }

        public float PosX(int i, SnapshotFormat f) => Position(Raw(i, X), f);
        public float PosY(int i, SnapshotFormat f) => Position(Raw(i, Y), f);

        public float HeadingRadians(int i, SnapshotFormat f) => f.Quantized
            ? Quantization.Angle(Raw(i, Heading), HeadingBits)
            : BitConverter.Int32BitsToSingle(Raw(i, Heading));

        public float HealthFraction(int i, SnapshotFormat f) => Quantization.Fraction(Raw(i, Health), f.Quantized ? 5 : 16);

        private static float Position(int raw, SnapshotFormat f) =>
            f.Quantized ? Quantization.Position(raw) : BitConverter.Int32BitsToSingle(raw);
    }

    public struct PlayerState
    {
        public const int Alive = 0, Downed = 1, Dead = 2;

        public int ClientIndex, Aim, Hp, MaxHp, State, Level, Xp, XpToNext;
        public float X, Y, VelX, VelY;
    }

    public sealed class Snapshot
    {
        public int Tick, LastProcessedInput, EventFrom;
        public SnapshotFormat Format;
        public PlayerState[] Players;
        public GameEvent[] Events;
        public readonly EntityTable[] Tables = new EntityTable[3];

        public EntityTable Enemies => Tables[(int)EntityKind.Enemy];
        public EntityTable Projectiles => Tables[(int)EntityKind.Projectile];
        public EntityTable Pickups => Tables[(int)EntityKind.Pickup];
    }

    /// <summary>
    /// Розбирає снапшоти і пам'ятає останні 32: delta-снапшот описує лише зміни відносно одного з них.
    /// </summary>
    public sealed class SnapshotDecoder
    {
        private const int OpUpdate = 0, OpDespawn = 2; // 1 і 3 — SPAWN

        private static readonly Snapshot Empty = CreateEmpty();

        private readonly SnapshotFormat format;
        private readonly Snapshot[] recent = new Snapshot[32];
        private int next;

        /// <summary>Скільки снапшотів не вдалося прочитати, бо потрібного baseline у нас немає.</summary>
        public int MissingBaseline { get; private set; }

        public SnapshotDecoder(SnapshotFormat format) => this.format = format;

        /// <summary>null — baseline утрачено. Це не помилка: сервер закодує наступний від того, що ми підтвердили.</summary>
        public Snapshot Decode(BitReader r)
        {
            var s = new Snapshot { Tick = r.Read(32), Format = format };
            int baselineTick = r.Read(32);
            s.LastProcessedInput = r.Read(32);
            s.EventFrom = r.Read(16);
            Snapshot baseline = baselineTick == 0 ? Empty : Find(baselineTick);
            if (baseline == null)
            {
                MissingBaseline++;
                return null;
            }
            s.Players = ReadPlayers(r);
            s.Events = new GameEvent[r.Read(8)];
            for (int i = 0; i < s.Events.Length; i++) s.Events[i] = GameEvent.Read(r);
            for (int k = 0; k < s.Tables.Length; k++)
            {
                EntityTable old = baseline.Tables[k];
                s.Tables[k] = new EntityTable((EntityKind)k, old.Count + 16);
                if ((EntityKind)k != EntityKind.Projectile || !format.ProjectileEvents) ReadSection(r, old, s.Tables[k]);
            }
            recent[next] = s;
            next = (next + 1) % recent.Length;
            return s;
        }

        private Snapshot Find(int tick)
        {
            foreach (Snapshot s in recent)
                if (s != null && s.Tick == tick) return s;
            return null;
        }

        private static PlayerState[] ReadPlayers(BitReader r)
        {
            int count = r.Read(3);
            if (count > 4) throw new ProtocolException("bad player count " + count);
            var players = new PlayerState[count];
            for (int i = 0; i < count; i++)
            {
                var p = new PlayerState { ClientIndex = r.Read(2) };
                bool exact = r.ReadBool(); // власного гравця сервер ніколи не квантує
                r.Read(16);                // entityId
                p.X = exact ? r.ReadFloat() : Quantization.Position(r.Read(16));
                p.Y = exact ? r.ReadFloat() : Quantization.Position(r.Read(16));
                p.VelX = exact ? r.ReadFloat() : Quantization.Velocity(r.Read(11));
                p.VelY = exact ? r.ReadFloat() : Quantization.Velocity(r.Read(11));
                p.Aim = r.Read(12);
                p.Hp = r.Read(10);
                p.MaxHp = r.Read(10);
                p.State = r.Read(3);
                p.Level = r.Read(6);
                p.Xp = r.Read(16);
                p.XpToNext = r.Read(16);
                players[i] = p;
            }
            return players;
        }

        /// <summary>Зливає baseline зі змінами. Обидва списки впорядковані за слотом, тож вистачає одного проходу.</summary>
        private void ReadSection(BitReader r, EntityTable old, EntityTable result)
        {
            int count = r.Read(16);
            int b = 0, slot = -1;
            for (int k = 0; k < count; k++)
            {
                int gap = !r.ReadBool() ? r.Read(4) : !r.ReadBool() ? r.Read(8) : r.Read(16);
                slot += 1 + gap;
                if (slot > 0xFFFF) throw new ProtocolException("entity index out of range");
                while (b < old.Count && old.Slot(b) < slot) result.AddFrom(old, b++);
                bool known = b < old.Count && old.Slot(b) == slot;

                int op = r.Read(2);
                if ((op == OpUpdate || op == OpDespawn) && !known)
                    throw new ProtocolException("slot " + slot + " is missing in the baseline");
                if (op == OpUpdate)
                {
                    int mask = r.Read(old.FieldCount);
                    int i = result.Add(slot, old.Generation(b), old.Tag(b));
                    for (int f = 0; f < old.FieldCount; f++)
                    {
                        int value = old.Raw(b, f);
                        if ((mask & (1 << f)) != 0) value = ReadChanged(r, old, f, value);
                        result.SetRaw(i, f, value);
                    }
                }
                else if (op == OpDespawn)
                {
                    r.Read(2); // причина
                }
                else
                {
                    int i = result.Add(slot, r.Read(6), r.Read(4));
                    for (int f = 0; f < result.FieldCount; f++) result.SetRaw(i, f, r.Read(result.FieldBits(f, format)));
                }
                if (known) b++;
            }
            while (b < old.Count) result.AddFrom(old, b++);
        }

        private int ReadChanged(BitReader r, EntityTable table, int field, int old)
        {
            // Малий зсув позиції їде у 7 бітах замість 16 — так рухається більшість ворогів.
            if (format.Quantized && field <= EntityTable.Y) return r.ReadBool() ? old + r.ReadSigned(7) : r.Read(16);
            return r.Read(table.FieldBits(field, format));
        }

        private static Snapshot CreateEmpty()
        {
            var s = new Snapshot();
            for (int k = 0; k < s.Tables.Length; k++) s.Tables[k] = new EntityTable((EntityKind)k, 4);
            return s;
        }
    }

    /// <summary>Складає великий снапшот із фрагментів. Недозібраний старий кидаємо, щойно прийшов новіший.</summary>
    public sealed class FragmentAssembler
    {
        private const int DataSize = Packet.MaxPayload - 6;

        private readonly byte[] buffer = new byte[64 * DataSize];
        private readonly bool[] received = new bool[64];
        private int tick = -1, count, receivedCount, length;

        /// <summary>Повертає зібраний снапшот або null, якщо ще не всі частини тут.</summary>
        public BitReader Accept(byte[] packet, int packetLength)
        {
            var r = new ByteReader(packet, Packet.HeaderSize, packetLength - Packet.HeaderSize);
            int fragmentTick = r.I32(), index = r.U8(), fragments = r.U8(), size = r.Remaining;
            if (fragments == 0 || fragments > 64 || index >= fragments || size == 0 || size > DataSize
                || (index < fragments - 1 && size != DataSize)) throw new ProtocolException("bad fragment");
            if (fragmentTick < tick) return null;
            if (fragmentTick > tick)
            {
                tick = fragmentTick;
                count = fragments;
                receivedCount = 0;
                Array.Clear(received, 0, received.Length);
            }
            if (fragments != count || received[index]) return null;
            Buffer.BlockCopy(packet, r.Position, buffer, index * DataSize, size);
            received[index] = true;
            receivedCount++;
            if (index == count - 1) length = index * DataSize + size;
            return receivedCount == count ? new BitReader(buffer, 0, length) : null;
        }
    }
}
