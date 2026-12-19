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

    /// <summary>Guest → Host: one order of the Guest's Side, as the core <see cref="OrderCodec"/> writes it.</summary>
    public const string CmdOrder = "NexusClash.CmdOrder";

    /// <summary>Host → the Guest that gave an order: its outcome, as the core <see cref="OrderOutcomeCodec"/> writes it.</summary>
    public const string OrderOutcome = "NexusClash.OrderOutcome";
    public const string MatchResultEvent = "NexusClash.MatchResultEvent";
    public const string CommandFeedback = "NexusClash.CommandFeedback";
    public const string MatchLeave = "NexusClash.MatchLeave";

    /// <summary>Host → every Guest when the match ends: the Replay file the Host recorded (ADR 0009).</summary>
    public const string ReplayFile = "NexusClash.ReplayFile";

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
