using NexusClash.Simulation;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Net;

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

    /// <summary>Guest → Host: a snapshot was missing or unreadable, so the changes that follow are no use; the next one is to hold everything the Guest may know.</summary>
    public const string SnapshotMissed = "NexusClash.SnapshotMissed";

    /// <summary>Guest → Host: one order of the Guest's Side, as the core <see cref="OrderCodec"/> writes it.</summary>
    public const string CmdOrder = "NexusClash.CmdOrder";

    /// <summary>Host → the Guest that gave an order: its outcome, as the core <see cref="OrderOutcomeCodec"/> writes it.</summary>
    public const string OrderOutcome = "NexusClash.OrderOutcome";

    /// <summary>
    /// Guest → Host: may the Guest's Side place a building there? Sent only when the Guest's view
    /// finds the Team's Idle Units on the footprint, whose room to step off needs the Host's navmesh
    /// (#54); a <see cref="NexusClash.Simulation.Net.PlacementQuery"/> as the core <see cref="PlacementQueryCodec"/> writes it.
    /// </summary>
    public const string PlacementQuery = "NexusClash.PlacementQuery";

    /// <summary>Host → the Guest that asked: its match's <see cref="NexusClash.Simulation.Net.PlacementAnswer"/>.</summary>
    public const string PlacementAnswer = "NexusClash.PlacementAnswer";
    public const string MatchLeave = "NexusClash.MatchLeave";

    /// <summary>Host → every Guest when the match ends: the Replay file the Host recorded (ADR 0009).</summary>
    public const string ReplayFile = "NexusClash.ReplayFile";

    public static void WriteReason(PacketWriter writer, string? reason)
    {
        writer.Write(reason ?? string.Empty);
    }

    public static void ReadReason(PacketReader reader, out string reason)
    {
        reason = reader.ReadString();
    }
}
