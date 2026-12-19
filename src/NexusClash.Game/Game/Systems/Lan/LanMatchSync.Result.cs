using System;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>
/// How a LAN match ends: the Host broadcasts the winner (none in a Draw) with its end reason, and a seated
/// Guest's Surrender is a command the Host applies (ADR 0001).
/// </summary>
public sealed partial class LanMatchSync
{
    public int MatchResultsSentToGuest { get; private set; }
    public int MatchResultsReceived { get; private set; }
    public SideId? LastReceivedWinningSide { get; private set; }
    public int SurrendersSentToHost { get; private set; }

    /// <summary>The payload of the last match result the Host sent, as the Guest receives it.</summary>
    public byte[] LastSentMatchResult { get; private set; } = Array.Empty<byte>();

    public void SendMatchResultToGuest(SideId? winningSide, MatchEndReason reason)
    {
        if (_session == null || _session.Mode != NetworkRole.LanHost)
        {
            return;
        }

        MatchResultsSentToGuest++;

        using PacketWriter writer = new(16);
        LanMessages.WriteMatchResult(writer, winningSide, reason);
        LastSentMatchResult = writer.ToArray();
        if (!_session.HasGuest)
        {
            return;
        }

        _session.SendMessageToGuest(LanMessages.MatchResultEvent, writer);
    }

    private void HandleMatchResultReceived(ulong senderClientId, PacketReader reader)
    {
        if (_session == null || _session.Mode != NetworkRole.LanGuest)
        {
            return;
        }

        LanMessages.ReadMatchResult(reader, out SideId? winningSide, out MatchEndReason reason);
        ApplyMatchResultOnGuest(winningSide, reason);
    }

    public void ApplyMatchResultOnGuest(SideId? winningSide, MatchEndReason reason)
    {
        MatchResultsReceived++;
        LastReceivedWinningSide = winningSide;
        _match?.ApplyReplicatedMatchWinner(winningSide, reason);
    }

    /// <summary>Sends the Guest's Surrender to the Host, which applies it and broadcasts the result.</summary>
    public void SendSurrenderToHost()
    {
        if (_session == null || _session.Mode != NetworkRole.LanGuest)
        {
            return;
        }

        SurrendersSentToHost++;
        _session.SendMessageToHost(LanMessages.CmdSurrender, null);
    }
}
