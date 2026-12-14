using System;
using System.Collections.Generic;

namespace Survivors.Protocol
{
    /// <summary>Одна команда гравця — те, що він натискав протягом одного тіку.</summary>
    public struct InputCommand
    {
        public const int Fire = 1;
        public const int AimSteps = 4096;

        public int MoveX; // -127..127
        public int MoveY;
        public int Aim;   // 0..4095 — повне коло
        public int Buttons;
        /// <summary>Тік світу, який гравець бачив на екрані. За ним сервер робить lag compensation.</summary>
        public int ViewTick;

        public static int AimFromRadians(double radians)
        {
            int steps = (int)Math.Round(radians / (2 * Math.PI) * AimSteps);
            return (steps % AimSteps + AimSteps) % AimSteps;
        }

        public static float AimToRadians(int aim) => (float)(aim * (2 * Math.PI / AimSteps));
    }

    public static class InputMessage
    {
        public const int MaxCommands = 4;

        public static void Write(BitWriter w, int lastSnapshotTick, int newestViewTick, int firstSeq,
            IReadOnlyList<InputCommand> commands)
        {
            w.Write(lastSnapshotTick, 32);
            w.Write(newestViewTick, 32);
            w.Write(firstSeq, 32);
            w.Write(commands.Count, 3);
            foreach (InputCommand c in commands)
            {
                w.Write(c.MoveX, 8);
                w.Write(c.MoveY, 8);
                w.Write(c.Aim, 12);
                w.Write(c.Buttons, 4);
                w.Write(Math.Max(0, Math.Min(63, newestViewTick - c.ViewTick)), 6);
            }
        }
    }

    public sealed class ConnectAccept
    {
        public readonly int SessionKey, ClientIndex, EntityId, TickRate, SnapshotInterval, ServerTick, Flags;
        public readonly float ArenaHalfSize;
        public readonly int MapHash;
        /// <summary>Порожня — арена без перешкод.</summary>
        public readonly string MapName;

        public ConnectAccept(ByteReader r)
        {
            SessionKey = r.I32();
            ClientIndex = r.U8();
            EntityId = r.U16();
            TickRate = r.U8();
            SnapshotInterval = r.U8();
            ServerTick = r.I32();
            Flags = r.U16();
            ArenaHalfSize = r.F32();
            MapHash = r.I32();
            MapName = r.ShortString();
            if (TickRate == 0 || SnapshotInterval == 0) throw new ProtocolException("bad CONNECT_ACCEPT");
        }
    }

    public static class ReliableType
    {
        public const int MatchState = 0x01, PlayerJoined = 0x02, PlayerLeft = 0x03, WaveStarted = 0x04,
            LevelUpOffer = 0x05, UpgradeApplied = 0x06, MatchEnd = 0x07, Chests = 0x08, ChestOpened = 0x09,
            UpgradeChoice = 0x81, ClientReady = 0x82;
    }

    public enum MatchPhase { WaitingForPlayers, Countdown, Running, Ended }

    public sealed class LevelUpOffer
    {
        public readonly int OfferId;
        public readonly int[] UpgradeIds = new int[3];

        public LevelUpOffer(ByteReader r)
        {
            OfferId = r.U16();
            for (int i = 0; i < UpgradeIds.Length; i++) UpgradeIds[i] = r.U16();
        }
    }

    /// <summary>Хто є в матчі. Сервер надсилає це про кожного гравця, і про нас теж.</summary>
    public readonly struct PlayerJoined
    {
        public readonly int ClientIndex, Hero;
        /// <summary>Куплена зброя і амулет; 0 — немає. Потрібні лише для вигляду.</summary>
        public readonly int Weapon, Amulet;
        /// <summary>Швидкість героя без апгрейдів, м/с. Числа балансу знає лише сервер.</summary>
        public readonly float MoveSpeed;
        /// <summary>Темп (с), дальність (м) і половина дуги (рад) основної зброї; дуга 0 — не ближній бій.</summary>
        public readonly float WeaponCooldown, WeaponReach, WeaponHalfArc;
        public readonly string Name;

        public PlayerJoined(ByteReader r)
        {
            ClientIndex = r.U8();
            Hero = r.U8();
            Weapon = r.U8();
            Amulet = r.U8();
            MoveSpeed = r.F32();
            WeaponCooldown = r.F32();
            WeaponReach = r.F32();
            WeaponHalfArc = r.F32();
            Name = r.ShortString();
            if (ClientIndex > 3) throw new ProtocolException("bad PLAYER_JOINED");
        }
    }

    /// <summary>Що було в сундуку, крім золота. Діє на всю живу команду.</summary>
    public enum ChestBonus { Heal, Experience, Fury }

    public sealed class ChestOpened
    {
        public readonly int Spot, ClientIndex, Gold;
        public readonly ChestBonus Bonus;

        public ChestOpened(ByteReader r)
        {
            Spot = r.U8();
            ClientIndex = r.U8();
            Gold = r.U16();
            Bonus = (ChestBonus)r.U8();
            if (ClientIndex > 3) throw new ProtocolException("bad CHEST_OPENED");
        }
    }

    public enum MatchOutcome { Victory, Defeat, Aborted }

    public sealed class MatchEnd
    {
        public struct PlayerResult
        {
            public int ClientIndex, Kills, Experience, Level;
            public long DamageDealt, DamageReceived, SurvivalMillis;
        }

        public readonly MatchOutcome Outcome;
        public readonly int Waves, TotalKilled, ChestGold;
        public readonly long DurationMillis;
        public readonly PlayerResult[] Players;

        public MatchEnd(ByteReader r)
        {
            Outcome = (MatchOutcome)r.U8();
            Waves = r.U16();
            DurationMillis = r.I64();
            TotalKilled = r.I32();
            r.I32(); // скільки ворогів з'явилося — клієнт не показує
            ChestGold = r.I32();
            Players = new PlayerResult[r.U8()];
            for (int i = 0; i < Players.Length; i++)
            {
                Players[i] = new PlayerResult
                {
                    ClientIndex = r.U8(), Kills = r.I32(), DamageDealt = r.I64(), DamageReceived = r.I64(),
                    Experience = r.I32(), Level = r.U8(), SurvivalMillis = r.I64(),
                };
                r.U8(); // фінальний статус
            }
        }
    }

    public enum GameEventType
    {
        ProjectileSpawn = 1, ProjectileDespawn, Hit, PlayerDowned, PlayerRevived, EnemyKilled, PlayerDied, Hitscan,
        MeleeSwing,
    }

    /// <summary>
    /// Одноразова подія зі снапшота. Одна структура на всі типи: заповнені лише поля, що стосуються Type.
    /// </summary>
    public struct GameEvent
    {
        public GameEventType Type;
        public int Slot;        // снаряд або ціль удару
        public int Generation, Archetype, SpawnTick, Aim, Damage;
        public int PlayerIndex; // власник, вбивця або той, з ким це сталося
        public float X, Y, Length;
        public bool TargetIsPlayer, Crit;

        public static GameEvent Read(BitReader r)
        {
            var e = new GameEvent { Type = (GameEventType)r.Read(4) };
            switch (e.Type)
            {
                case GameEventType.ProjectileSpawn:
                    e.Slot = r.Read(16);
                    e.Generation = r.Read(6);
                    e.Archetype = r.Read(4);
                    e.X = Quantization.Position(r.Read(16));
                    e.Y = Quantization.Position(r.Read(16));
                    e.Aim = r.Read(12);
                    e.SpawnTick = r.Read(32);
                    e.PlayerIndex = r.Read(2);
                    break;
                case GameEventType.ProjectileDespawn:
                    e.Slot = r.Read(16);
                    r.Read(2); // причина
                    break;
                case GameEventType.Hit:
                    e.TargetIsPlayer = r.ReadBool();
                    e.Slot = r.Read(16);
                    e.Damage = r.Read(12);
                    e.Crit = r.ReadBool();
                    break;
                case GameEventType.EnemyKilled:
                    e.Slot = r.Read(16);
                    e.PlayerIndex = r.Read(2);
                    break;
                case GameEventType.PlayerDowned:
                case GameEventType.PlayerRevived:
                case GameEventType.PlayerDied:
                    e.PlayerIndex = r.Read(2);
                    break;
                case GameEventType.Hitscan:
                    e.PlayerIndex = r.Read(2);
                    e.Aim = r.Read(12);
                    e.Length = r.Read(10) * 0.05f;
                    break;
                case GameEventType.MeleeSwing:
                    e.PlayerIndex = r.Read(2);
                    e.Aim = r.Read(12);
                    break;
                default:
                    throw new ProtocolException("unknown event type " + (int)e.Type);
            }
            return e;
        }
    }
}
