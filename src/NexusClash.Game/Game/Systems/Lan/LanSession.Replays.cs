using System;
using System.IO;
using Godot;
using NexusClash.Systems.Replays;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Replays;

namespace NexusClash.Systems.Lan;

/// <summary>
/// Sharing Replays (ADR 0009): when the match ends the Host sends its Replay to every Guest still
/// connected, and each Guest saves it to <see cref="ReceivedReplays"/>.
/// </summary>
public sealed partial class LanSession
{
    /// <summary>Where a Guest saves the Replays its Host sends.</summary>
    public ReplayLibrary ReceivedReplays { get; set; } = ReplayLibrary.Default;

    /// <summary>On a Guest, raised once a Replay from the Host is saved.</summary>
    public event Action<ReplayEntry>? ReplayReceived;

    /// <summary>On the Host, sends <paramref name="replay"/> to every connected Guest.</summary>
    public void SendReplayToGuests(Replay replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        byte[] bytes = ReplayCodec.Encode(replay);
        using PacketWriter writer = new(bytes.Length + 4);
        writer.Write(bytes.Length);
        writer.WriteRaw(bytes);
        SendMessageToGuest(LanMessages.ReplayFile, writer);
    }

    private void HandleReplayFileMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanGuest)
        {
            return;
        }

        try
        {
            Replay replay = ReplayCodec.Decode(reader.ReadBytes(reader.ReadInt32()));
            ReplayEntry entry = new(ReceivedReplays.Save(replay), replay.Header);
            ReplayReceived?.Invoke(entry);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or EndOfStreamException or UnauthorizedAccessException)
        {
            GD.PushWarning($"LanSession: could not keep the Host's Replay: {ex.Message}");
        }
    }
}
