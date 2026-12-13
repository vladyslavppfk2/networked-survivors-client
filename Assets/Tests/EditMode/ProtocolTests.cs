using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Survivors.Protocol;
using UnityEngine;

/// <summary>
/// Перевіряє C#-протокол на еталонних даних, які записав Java-сервер. Файли у Tests/Vectors —
/// копії з shared-protocol/ репозиторію сервера.
/// </summary>
public class ProtocolTests
{
    private const string Vectors = "Assets/Tests/Vectors/";

#pragma warning disable 649 // поля заповнює JsonUtility
    [Serializable] private class SnapshotFile { public string inputPacket; public Case[] cases; }
    [Serializable] private class Case { public bool quantized, projectileEvents; public Item[] snapshots; }
    [Serializable] private class Item { public int tick; public string hex; public int[] enemy, projectile, pickup; }
#pragma warning restore 649

    private static SnapshotFile Load() => JsonUtility.FromJson<SnapshotFile>(File.ReadAllText(Vectors + "snapshots.json"));

    private static byte[] Hex(string hex) =>
        Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray();

    [Test]
    public void DecodesJavaSnapshotsIncludingDeltas([NUnit.Framework.Range(0, 3)] int index)
    {
        Case c = Load().cases[index];
        var decoder = new SnapshotDecoder(new SnapshotFormat(c.quantized, c.projectileEvents));
        Assert.That(c.snapshots, Is.Not.Empty);
        foreach (Item item in c.snapshots)
        {
            byte[] bytes = Hex(item.hex);
            Snapshot s = decoder.Decode(new BitReader(bytes, 0, bytes.Length));
            Assert.AreEqual(item.tick, s.Tick);
            CollectionAssert.AreEqual(item.enemy, Flatten(s.Enemies));
            CollectionAssert.AreEqual(item.projectile, Flatten(s.Projectiles));
            CollectionAssert.AreEqual(item.pickup, Flatten(s.Pickups));
        }
        Assert.AreEqual(0, decoder.MissingBaseline);
    }

    [Test]
    public void DecodesPlayersAndEvents([NUnit.Framework.Range(0, 3)] int index)
    {
        Case c = Load().cases[index];
        byte[] bytes = Hex(c.snapshots[0].hex);
        Snapshot s = new SnapshotDecoder(new SnapshotFormat(c.quantized, c.projectileEvents))
            .Decode(new BitReader(bytes, 0, bytes.Length));

        Assert.AreEqual(41, s.LastProcessedInput);
        Assert.AreEqual(65534, s.EventFrom);
        Assert.AreEqual(2, s.Players.Length);
        PlayerState a = s.Players[0], b = s.Players[1];
        Assert.AreEqual((1.5f, -2.25f, 6f, -3f), (a.X, a.Y, a.VelX, a.VelY));
        Assert.AreEqual((1024, 77, 120, 3, 4, 15), (a.Aim, a.Hp, a.MaxHp, a.Level, a.Xp, a.XpToNext));
        Assert.AreEqual((3, -10.5f, 49.75f, 0.5f), (b.ClientIndex, b.X, b.Y, b.VelY));
        Assert.AreEqual((PlayerState.Downed, 63, 65535, 5), (b.State, b.Level, b.Xp, b.XpToNext));

        CollectionAssert.AreEqual(new[]
        {
            GameEventType.ProjectileSpawn, GameEventType.ProjectileDespawn, GameEventType.Hit, GameEventType.EnemyKilled,
            GameEventType.PlayerDowned, GameEventType.PlayerRevived, GameEventType.PlayerDied, GameEventType.Hitscan, GameEventType.MeleeSwing,
        }, s.Events.Select(e => e.Type));
        GameEvent spawn = s.Events[0], hit = s.Events[2], laser = s.Events[7];
        Assert.AreEqual((513, 63, 1, 2048), (spawn.Slot, spawn.Generation, spawn.Archetype, spawn.Aim));
        Assert.AreEqual((12.5f, -7.25f, 88, 2), (spawn.X, spawn.Y, spawn.SpawnTick, spawn.PlayerIndex));
        Assert.AreEqual((false, 300, 4095, true), (hit.TargetIsPlayer, hit.Slot, hit.Damage, hit.Crit));
        Assert.AreEqual((1, 512), (laser.PlayerIndex, laser.Aim));
        Assert.AreEqual(11.25f, laser.Length, 1e-4f);
        Assert.AreEqual((2, 3000), (s.Events[8].PlayerIndex, s.Events[8].Aim));
    }

    [Test]
    public void DeltaWithoutBaselineIsSkipped()
    {
        Case c = Load().cases[1];
        byte[] second = Hex(c.snapshots[1].hex);
        var decoder = new SnapshotDecoder(new SnapshotFormat(c.quantized, c.projectileEvents));
        Assert.IsNull(decoder.Decode(new BitReader(second, 0, second.Length)));
        Assert.AreEqual(1, decoder.MissingBaseline);
    }

    [Test]
    public void InputPacketIsByteIdenticalToJava()
    {
        byte[] expected = Hex(Load().inputPacket);
        var buffer = new byte[Packet.MaxSize];
        ByteWriter w = Packet.Begin(buffer, new PacketHeader(PacketType.Input,
            unchecked((int)0xCAFEBABE), 65535, 7, unchecked((int)0x80000001)));
        var bits = new BitWriter(buffer, w.Position);
        InputMessage.Write(bits, 1234, 1230, 99, new[]
        {
            new InputCommand { MoveX = -127, MoveY = 127, Aim = 4095, Buttons = InputCommand.Fire, ViewTick = 1227 },
            new InputCommand { MoveY = -1, ViewTick = 1230 },
        });
        int length = w.Position + bits.Flush();
        Packet.Seal(buffer, length);
        CollectionAssert.AreEqual(expected, buffer.Take(length));
    }

    [Test]
    public void CorruptedPacketIsRejected()
    {
        byte[] packet = Hex(Load().inputPacket);
        Assert.AreEqual(PacketType.Input, Packet.ReadHeader(packet, packet.Length).Type);
        packet[25] ^= 1;
        Assert.Throws<ProtocolException>(() => Packet.ReadHeader(packet, packet.Length));
    }

    /// <summary>Prediction тримається на тому, що клієнт і сервер рахують рух однаково — до останнього біта.</summary>
    [Test]
    public void MovementMatchesJavaExactly()
    {
        CheckTrajectories("player-movement.json", GameMap.Open(50));
    }

    /// <summary>Те саме серед стін: ковзання, роги й ніші мають збігатися так само точно.</summary>
    [Test]
    public void MovementAmongWallsMatchesJavaExactly()
    {
        string rows = Regex.Match(File.ReadAllText(Vectors + "player-movement-walls.json"), "\"map\": \\[(.*?)\\]",
            RegexOptions.Singleline).Groups[1].Value;
        GameMap map = GameMap.Parse(Regex.Matches(rows, "[#.]+").Cast<Match>().Select(m => m.Value).ToArray());
        Assert.AreEqual(8, map.HalfSize);
        CheckTrajectories("player-movement-walls.json", map);
    }

    private static void CheckTrajectories(string file, GameMap map)
    {
        string json = File.ReadAllText(Vectors + file);
        MatchCollection cases = Regex.Matches(json,
            "\"start\": \\[(.*?)\\],\\s*\"commands\": \\[(.*?)\\]\\],\\s*\"positions\": \\[(.*?)\\]\\]", RegexOptions.Singleline);
        Assert.That(cases.Count, Is.GreaterThan(3));
        foreach (Match c in cases)
        {
            float[] start = Numbers(c.Groups[1].Value);
            float[] commands = Numbers(c.Groups[2].Value);
            float[] expected = Numbers(c.Groups[3].Value);
            Assert.AreEqual(commands.Length, expected.Length);
            float x = start[0], y = start[1];
            for (int i = 0; i < commands.Length; i += 2)
            {
                PlayerMovement.Step(ref x, ref y, (int)commands[i], (int)commands[i + 1], PlayerMovement.SpeedFor(PlayerMovement.BaseSpeed, 0), 1f / 30, map);
                Assert.AreEqual((expected[i], expected[i + 1]), (x, y), $"{file}: step {i / 2}");
            }
        }
    }

    [Test]
    public void ReliableChannelRestoresOrderAndDropsDuplicates()
    {
        var sender = new ReliableChannel();
        sender.Enqueue(1, new byte[] { 10 });
        sender.Enqueue(2, new byte[] { 20 });
        var both = new ByteWriter(new byte[100]);
        sender.Write(both, sender.CollectDue(0, 0.1), 5);
        Assert.IsEmpty(sender.CollectDue(0.05, 0.1), "ще рано повторювати");
        Assert.AreEqual(2, sender.CollectDue(0.2, 0.1).Count, "не підтверджено — повторюємо");
        sender.OnPacketAcked(5);
        Assert.IsEmpty(sender.CollectDue(9, 0.1));

        var got = new List<int>();
        var receiver = new ReliableChannel();
        // Одне повідомлення: id 1, type 2, довжина 0 — прийшло раніше за id 0.
        receiver.Receive(new ByteReader(new byte[] { 1, 1, 0, 2, 0, 0 }), (type, _) => got.Add(type));
        Assert.IsEmpty(got);
        receiver.Receive(new ByteReader(both.Data, 0, both.Position), (type, _) => got.Add(type));
        receiver.Receive(new ByteReader(both.Data, 0, both.Position), (type, _) => got.Add(type));
        CollectionAssert.AreEqual(new[] { 1, 2 }, got);
    }

    private static float[] Numbers(string text) => Regex.Matches(text, @"-?\d+(\.\d+)?([eE]-?\d+)?")
        .Cast<Match>().Select(m => float.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();

    private static int[] Flatten(EntityTable t)
    {
        var flat = new List<int>();
        for (int i = 0; i < t.Count; i++)
        {
            flat.Add(t.Slot(i));
            flat.Add(t.Generation(i));
            flat.Add(t.Tag(i));
            for (int f = 0; f < t.FieldCount; f++) flat.Add(t.Raw(i, f));
        }
        return flat.ToArray();
    }
}
