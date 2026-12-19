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

    private static void WriteRobotNetIds(PacketWriter writer, IReadOnlyList<int>? robotNetIds)
    {
        int count = robotNetIds != null ? robotNetIds.Count : 0;
        writer.Write(count);
        for (int i = 0; i < count; i++)
        {
            writer.Write(robotNetIds![i]);
        }
    }

    private static void ReadRobotNetIds(PacketReader reader, List<int> robotNetIds)
    {
        robotNetIds.Clear();
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            robotNetIds.Add(reader.ReadInt32());
        }
    }

    public static void WriteMoveOrder(PacketWriter writer, IReadOnlyList<int> robotNetIds, Vector3 targetPoint)
    {
        WriteRobotNetIds(writer, robotNetIds);
        writer.Write(targetPoint);
    }

    public static void ReadMoveOrder(PacketReader reader, List<int> robotNetIds, out Vector3 targetPoint)
    {
        ReadRobotNetIds(reader, robotNetIds);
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

    public static void WriteAssignWorker(PacketWriter writer, IReadOnlyList<int> robotNetIds, int stationNetId)
    {
        WriteRobotNetIds(writer, robotNetIds);
        writer.Write(stationNetId);
    }

    public static void ReadAssignWorker(PacketReader reader, List<int> robotNetIds, out int stationNetId)
    {
        ReadRobotNetIds(reader, robotNetIds);
        stationNetId = reader.ReadInt32();
    }

    public static void WriteBuildOrder(PacketWriter writer, IReadOnlyList<int> robotNetIds, int siteNetId)
    {
        WriteRobotNetIds(writer, robotNetIds);
        writer.Write(siteNetId);
    }

    public static void ReadBuildOrder(PacketReader reader, List<int> robotNetIds, out int siteNetId)
    {
        ReadRobotNetIds(reader, robotNetIds);
        siteNetId = reader.ReadInt32();
    }

    public static void WriteDeliverCargo(PacketWriter writer, IReadOnlyList<int> robotNetIds, int stationNetId)
    {
        WriteRobotNetIds(writer, robotNetIds);
        writer.Write(stationNetId);
    }

    public static void ReadDeliverCargo(PacketReader reader, List<int> robotNetIds, out int stationNetId)
    {
        ReadRobotNetIds(reader, robotNetIds);
        stationNetId = reader.ReadInt32();
    }

    public static void WriteToggleFactoryPause(PacketWriter writer, int buildingNetId)
    {
        writer.Write(buildingNetId);
    }

    public static void ReadToggleFactoryPause(PacketReader reader, out int buildingNetId)
    {
        buildingNetId = reader.ReadInt32();
    }

    public static void WriteRobotFactoryEnqueue(PacketWriter writer, int buildingNetId, RobotType robotType)
    {
        writer.Write(buildingNetId);
        writer.Write((byte)robotType);
    }

    public static void ReadRobotFactoryEnqueue(PacketReader reader, out int buildingNetId, out RobotType robotType)
    {
        buildingNetId = reader.ReadInt32();
        robotType = (RobotType)reader.ReadByte();
    }

    public static void WriteRobotFactoryCancelWaiting(PacketWriter writer, int buildingNetId, int waitingIndex)
    {
        writer.Write(buildingNetId);
        writer.Write(waitingIndex);
    }

    public static void ReadRobotFactoryCancelWaiting(PacketReader reader, out int buildingNetId, out int waitingIndex)
    {
        buildingNetId = reader.ReadInt32();
        waitingIndex = reader.ReadInt32();
    }

    public static void WriteAttackOrder(PacketWriter writer, IReadOnlyList<int> robotNetIds, int targetNetId)
    {
        WriteRobotNetIds(writer, robotNetIds);
        writer.Write(targetNetId);
    }

    public static void ReadAttackOrder(PacketReader reader, List<int> robotNetIds, out int targetNetId)
    {
        ReadRobotNetIds(reader, robotNetIds);
        targetNetId = reader.ReadInt32();
    }

    public static void WriteRearmOrder(PacketWriter writer, IReadOnlyList<int> robotNetIds, int munitionsFactoryNetId)
    {
        WriteRobotNetIds(writer, robotNetIds);
        writer.Write(munitionsFactoryNetId);
    }

    public static void ReadRearmOrder(PacketReader reader, List<int> robotNetIds, out int munitionsFactoryNetId)
    {
        ReadRobotNetIds(reader, robotNetIds);
        munitionsFactoryNetId = reader.ReadInt32();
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
