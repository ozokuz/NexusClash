using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Systems.Goods;

namespace NexusClash.Systems.Lan;

/// <summary>Feedback display channel for Host-to-Guest command notices.</summary>
public enum LanFeedbackChannel : byte
{
    Notice = 0,
    Cursor = 1
}

/// <summary>Serialized state of a single Robot in a LAN state snapshot.</summary>
public struct LanRobotState
{
    public int NetId;
    public SideId Side;
    public RobotType Type;
    public Vector3 Position;
    public float RotationY;
    public int CurrentHp;
    public int MaxHp;
    public bool IsMoving;
    public WorkerState WorkerState;
    public RawResourceType CargoType;
    public int CargoAmount;
    public int AssignedStationNetId;
    public int AssignedConstructionSiteNetId;
    public bool IsOneTimeDelivery;
    public CombatRobotState CombatState;
    public int CurrentAmmo;
    public int MagazineCapacity;
    public string CombatStatusNote;
    public bool AutoRearm;
}

/// <summary>Serialized state of a single building or Construction site in a LAN state snapshot.</summary>
public struct LanBuildingState
{
    public int NetId;
    public SideId Side;
    public BuildingType Type;
    public Vector3 Position;
    public Vector2 Footprint;
    public int CurrentHp;
    public int MaxHp;
    public bool IsUnderConstruction;
    public float ConstructionProgress;
    public int ActiveBuilderCount;
    public bool IsDeconstructing;
    public float DeconstructProgress;
    public float UnderAttackSecondsRemaining;
}

/// <summary>Serialized state of a Deposit in a LAN state snapshot.</summary>
public struct LanDepositState
{
    public int NetId;
    public RawResourceType ResourceType;
    public Vector3 Position;
    public Vector2 Footprint;
    public int MaxYield;
    public int RemainingYield;
}

/// <summary>Serialized production state of a Guest-owned AutomaticFactory in a LAN state snapshot.</summary>
public struct LanAutoFactoryState
{
    public int BuildingNetId;
    public bool IsPaused;
    public bool IsProducing;
    public float CycleDuration;
    public float CycleElapsed;
    public string BlockReason;
}

/// <summary>Serialized production state of a Guest-owned RobotFactory in a LAN state snapshot.</summary>
public struct LanRobotFactoryState
{
    public int BuildingNetId;
    public bool IsPaused;
    public bool HasActiveBuild;
    public RobotType ActiveRobotType;
    public float BuildDuration;
    public float BuildElapsed;
    public RobotProductionBlockReason BlockReason;
    public string BlockMessage;
    public List<RobotType> WaitingQueue;
}

/// <summary>Reusable container for a Host-to-Guest filtered LAN state snapshot.</summary>
public sealed class LanStateSnapshot
{
    public uint Sequence;
    public GoodAmounts GuestStockpile;
    public int GuestReservedRobotSlots;
    public readonly List<LanRobotState> Robots = new();
    public readonly List<LanBuildingState> Buildings = new();
    public readonly List<LanDepositState> Deposits = new();
    public readonly List<LanAutoFactoryState> GuestAutoFactories = new();
    public readonly List<LanRobotFactoryState> GuestRobotFactories = new();
    /// <summary>Where the Guest's own Robots' Orders lead, for its Path markers; only Robots with an Order or a queue.</summary>
    public readonly List<LanRobotOrderRoute> GuestOrderRoutes = new();
    /// <summary>Every Side's Stockpile, for a Spectator; empty for a Guest in a Seat, who gets only <see cref="GuestStockpile"/>.</summary>
    public readonly List<LanSideStockpileState> SideStockpiles = new();

    public void Clear()
    {
        Sequence = 0;
        GuestStockpile = default;
        GuestReservedRobotSlots = 0;
        Robots.Clear();
        Buildings.Clear();
        Deposits.Clear();
        GuestAutoFactories.Clear();
        GuestRobotFactories.Clear();
        GuestOrderRoutes.Clear();
        SideStockpiles.Clear();
    }
}

/// <summary>Where one of the Guest's own Robots' Orders lead, in a LAN state snapshot (local UI only).</summary>
public readonly record struct LanRobotOrderRoute(int RobotNetId, RobotOrderRoute Route);

/// <summary>One Side's Stockpile and reserved Robot slots in a Spectator's snapshot.</summary>
public readonly record struct LanSideStockpileState(SideId Side, GoodAmounts Stockpile, int ReservedRobotSlots);

/// <summary>
/// Hand-written binary packet writer replacing Unity's FastBufferWriter for raw ENet packets (ADR 0005).
/// </summary>
public sealed class LanPacketWriter : IDisposable
{
    private readonly MemoryStream stream;
    private readonly BinaryWriter writer;

    public LanPacketWriter(int initialCapacity = 256)
    {
        stream = new MemoryStream(Mathf.Max(16, initialCapacity));
        writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
    }

    public int Length => (int)stream.Length;

    public void Write(byte value) => writer.Write(value);
    /// <summary>Appends <paramref name="bytes"/> as they are, with no length prefix.</summary>
    public void WriteRaw(byte[] bytes) => writer.Write(bytes);
    public void Write(bool value) => writer.Write(value);
    public void Write(int value) => writer.Write(value);
    public void Write(uint value) => writer.Write(value);
    public void Write(long value) => writer.Write(value);
    public void Write(ulong value) => writer.Write(value);
    public void Write(float value) => writer.Write(value);
    public void Write(string? value) => writer.Write(value ?? string.Empty);

    public void Write(Vector2 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
    }

    public void Write(Vector3 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
        writer.Write(value.Z);
    }

    public byte[] ToArray()
    {
        writer.Flush();
        return stream.ToArray();
    }

    public void Dispose()
    {
        writer.Dispose();
        stream.Dispose();
    }
}

/// <summary>
/// Hand-written binary packet reader replacing Unity's FastBufferReader for raw ENet packets (ADR 0005).
/// </summary>
public sealed class LanPacketReader : IDisposable
{
    private readonly MemoryStream stream;
    private readonly BinaryReader reader;

    public LanPacketReader(byte[]? data, int offset = 0, int count = -1)
    {
        int len = count >= 0 ? count : (data != null ? data.Length - offset : 0);
        stream = new MemoryStream(data ?? Array.Empty<byte>(), offset, len, writable: false);
        reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
    }

    public bool HasRemaining => stream.Position < stream.Length;

    public byte ReadByte() => reader.ReadByte();
    public bool ReadBool() => reader.ReadBoolean();
    public int ReadInt32() => reader.ReadInt32();
    public uint ReadUInt32() => reader.ReadUInt32();
    public long ReadInt64() => reader.ReadInt64();
    public ulong ReadUInt64() => reader.ReadUInt64();
    public float ReadSingle() => reader.ReadSingle();
    public string ReadString() => reader.ReadString();

    /// <summary>Reads <paramref name="count"/> bytes; throws <see cref="EndOfStreamException"/> when fewer remain.</summary>
    public byte[] ReadBytes(int count)
    {
        byte[] bytes = reader.ReadBytes(count);
        if (bytes.Length != count)
        {
            throw new EndOfStreamException();
        }

        return bytes;
    }

    public Vector2 ReadVector2()
    {
        float x = reader.ReadSingle();
        float y = reader.ReadSingle();
        return new Vector2(x, y);
    }

    public Vector3 ReadVector3()
    {
        float x = reader.ReadSingle();
        float y = reader.ReadSingle();
        float z = reader.ReadSingle();
        return new Vector3(x, y, z);
    }

    public void Dispose()
    {
        reader.Dispose();
        stream.Dispose();
    }
}
