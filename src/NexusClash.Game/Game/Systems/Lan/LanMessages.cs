using NexusClash.Simulation.Buildings;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Replays;

namespace NexusClash.Systems.Lan;

/// <summary>
/// Named message identifiers and hand-written binary serializers for NexusClash LAN matches
/// sent as raw byte packets over Godot's ENetMultiplayerPeer (ADR 0005).
/// Ported 1:1 from Unity's LanMessages.
/// </summary>
public static partial class LanMessages
{
    public const string LoadArena = "NexusClash.LoadArena";
    public const string ArenaReady = "NexusClash.ArenaReady";
    public const string MatchStart = "NexusClash.MatchStart";
    public const string StateSnapshot = "NexusClash.StateSnapshot";
    public const string CmdMoveOrder = "NexusClash.CmdMoveOrder";
    public const string CmdPlaceBuilding = "NexusClash.CmdPlaceBuilding";
    public const string PlacementOutcome = "NexusClash.PlacementOutcome";
    public const string CmdAssignWorker = "NexusClash.CmdAssignWorker";
    public const string CmdBuildOrder = "NexusClash.CmdBuildOrder";
    public const string CmdDeliverCargo = "NexusClash.CmdDeliverCargo";
    public const string CmdToggleFactoryPause = "NexusClash.CmdToggleFactoryPause";
    public const string CmdRobotFactoryEnqueue = "NexusClash.CmdRobotFactoryEnqueue";
    public const string CmdRobotFactoryCancelWaiting = "NexusClash.CmdRobotFactoryCancelWaiting";
    public const string CmdAttackOrder = "NexusClash.CmdAttackOrder";
    public const string CmdRearmOrder = "NexusClash.CmdRearmOrder";
    public const string CmdAttackMoveOrder = "NexusClash.CmdAttackMoveOrder";
    public const string HqDamagedAlert = "NexusClash.HqDamagedAlert";
    public const string MatchResultEvent = "NexusClash.MatchResultEvent";
    public const string CommandFeedback = "NexusClash.CommandFeedback";
    public const string MatchLeave = "NexusClash.MatchLeave";
    public const string CmdSurrender = "NexusClash.CmdSurrender";

    /// <summary>Host → every Guest when the match ends: the Replay file the Host recorded (ADR 0009).</summary>
    public const string ReplayFile = "NexusClash.ReplayFile";

    private static void WriteRobotIds(PacketWriter writer, IReadOnlyList<int>? robotIds)
    {
        int count = robotIds != null ? robotIds.Count : 0;
        writer.Write(count);
        for (int i = 0; i < count; i++)
        {
            writer.Write(robotIds![i]);
        }
    }

    private static void ReadRobotIds(PacketReader reader, List<int> robotIds)
    {
        robotIds.Clear();
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            robotIds.Add(reader.ReadInt32());
        }
    }

    public static void WriteMoveOrder(PacketWriter writer, IReadOnlyList<int> robotIds, Vector3 targetPoint)
    {
        WriteRobotIds(writer, robotIds);
        writer.Write(targetPoint);
    }

    public static void ReadMoveOrder(PacketReader reader, List<int> robotIds, out Vector3 targetPoint)
    {
        ReadRobotIds(reader, robotIds);
        targetPoint = reader.ReadGodotVector3();
    }

    public static void WritePlaceBuilding(PacketWriter writer, BuildingType buildingType, Vector3 worldPosition, bool keepPlacing)
    {
        writer.Write((byte)buildingType);
        writer.Write(worldPosition);
        writer.Write(keepPlacing);
    }

    public static void ReadPlaceBuilding(PacketReader reader, out BuildingType buildingType, out Vector3 worldPosition, out bool keepPlacing)
    {
        buildingType = (BuildingType)reader.ReadByte();
        worldPosition = reader.ReadGodotVector3();
        keepPlacing = reader.ReadBool();
    }

    public static void WritePlacementOutcome(
        PacketWriter writer,
        bool accepted,
        PlacementRejection reason,
        string? message,
        Vector3 placementPosition,
        bool keepPlacing)
    {
        writer.Write(accepted);
        writer.Write((byte)reason);
        writer.Write(message ?? string.Empty);
        writer.Write(placementPosition);
        writer.Write(keepPlacing);
    }

    public static void ReadPlacementOutcome(
        PacketReader reader,
        out bool accepted,
        out PlacementRejection reason,
        out string message,
        out Vector3 placementPosition,
        out bool keepPlacing)
    {
        accepted = reader.ReadBool();
        reason = (PlacementRejection)reader.ReadByte();
        message = reader.ReadString();
        placementPosition = reader.ReadGodotVector3();
        keepPlacing = reader.ReadBool();
    }

    public static void WriteAssignWorker(PacketWriter writer, IReadOnlyList<int> robotIds, int stationId)
    {
        WriteRobotIds(writer, robotIds);
        writer.Write(stationId);
    }

    public static void ReadAssignWorker(PacketReader reader, List<int> robotIds, out int stationId)
    {
        ReadRobotIds(reader, robotIds);
        stationId = reader.ReadInt32();
    }

    public static void WriteBuildOrder(PacketWriter writer, IReadOnlyList<int> robotIds, int siteId)
    {
        WriteRobotIds(writer, robotIds);
        writer.Write(siteId);
    }

    public static void ReadBuildOrder(PacketReader reader, List<int> robotIds, out int siteId)
    {
        ReadRobotIds(reader, robotIds);
        siteId = reader.ReadInt32();
    }

    public static void WriteDeliverCargo(PacketWriter writer, IReadOnlyList<int> robotIds, int stationId)
    {
        WriteRobotIds(writer, robotIds);
        writer.Write(stationId);
    }

    public static void ReadDeliverCargo(PacketReader reader, List<int> robotIds, out int stationId)
    {
        ReadRobotIds(reader, robotIds);
        stationId = reader.ReadInt32();
    }

    public static void WriteToggleFactoryPause(PacketWriter writer, int buildingId)
    {
        writer.Write(buildingId);
    }

    public static void ReadToggleFactoryPause(PacketReader reader, out int buildingId)
    {
        buildingId = reader.ReadInt32();
    }

    public static void WriteRobotFactoryEnqueue(PacketWriter writer, int buildingId, RobotType robotType)
    {
        writer.Write(buildingId);
        writer.Write((byte)robotType);
    }

    public static void ReadRobotFactoryEnqueue(PacketReader reader, out int buildingId, out RobotType robotType)
    {
        buildingId = reader.ReadInt32();
        robotType = (RobotType)reader.ReadByte();
    }

    public static void WriteRobotFactoryCancelWaiting(PacketWriter writer, int buildingId, int waitingIndex)
    {
        writer.Write(buildingId);
        writer.Write(waitingIndex);
    }

    public static void ReadRobotFactoryCancelWaiting(PacketReader reader, out int buildingId, out int waitingIndex)
    {
        buildingId = reader.ReadInt32();
        waitingIndex = reader.ReadInt32();
    }

    public static void WriteAttackOrder(PacketWriter writer, IReadOnlyList<int> robotIds, int targetId)
    {
        WriteRobotIds(writer, robotIds);
        writer.Write(targetId);
    }

    public static void ReadAttackOrder(PacketReader reader, List<int> robotIds, out int targetId)
    {
        ReadRobotIds(reader, robotIds);
        targetId = reader.ReadInt32();
    }

    public static void WriteRearmOrder(PacketWriter writer, IReadOnlyList<int> robotIds, int munitionsFactoryId)
    {
        WriteRobotIds(writer, robotIds);
        writer.Write(munitionsFactoryId);
    }

    public static void ReadRearmOrder(PacketReader reader, List<int> robotIds, out int munitionsFactoryId)
    {
        ReadRobotIds(reader, robotIds);
        munitionsFactoryId = reader.ReadInt32();
    }

    public static void WriteHqDamagedAlert(PacketWriter writer, int damage)
    {
        writer.Write(damage);
    }

    public static void ReadHqDamagedAlert(PacketReader reader, out int damage)
    {
        damage = reader.ReadInt32();
    }

    public static void WriteMatchResult(PacketWriter writer, SideId? winningSide, MatchEndReason reason)
    {
        writer.Write(winningSide is SideId winner ? (byte)winner : SideIds.NoSideByte);
        writer.Write((byte)reason);
    }

    public static void ReadMatchResult(PacketReader reader, out SideId? winningSide, out MatchEndReason reason)
    {
        byte winner = reader.ReadByte();
        winningSide = winner == SideIds.NoSideByte ? null : (SideId)winner;
        reason = (MatchEndReason)reader.ReadByte();
    }

    public static void WriteCommandFeedback(PacketWriter writer, LanFeedbackChannel channel, string? message)
    {
        writer.Write((byte)channel);
        writer.Write(message ?? string.Empty);
    }

    public static void ReadCommandFeedback(PacketReader reader, out LanFeedbackChannel channel, out string message)
    {
        channel = (LanFeedbackChannel)reader.ReadByte();
        message = reader.ReadString();
    }

    public static void WriteReason(PacketWriter writer, string? reason)
    {
        writer.Write(reason ?? string.Empty);
    }

    public static void ReadReason(PacketReader reader, out string reason)
    {
        reason = reader.ReadString();
    }
}
