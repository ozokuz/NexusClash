using System.Collections.Generic;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The Host's per-Guest routing (ADR 0010): a Guest's orders apply to the Side of its Seat, and
/// Spectators or Defeated players give none; each Guest's snapshot follows its view: its
/// Team's while its Side or an ally still plays, everything otherwise. A seated Guest who leaves
/// surrenders, and every Guest hears each defeat so its results screen shows the same placings.
/// </summary>
public sealed partial class LanMatchSync
{
    private readonly List<SideId> _receivedDefeatedSides = new();

    /// <summary>The Guest whose command the Host is applying; its feedback goes back to it alone.</summary>
    private ulong _commandPeer;

    public int DefeatsSentToGuests { get; private set; }

    /// <summary>
    /// The view the Guest on <paramref name="guestPeerId"/> gets: its Seat's Side while that Side or an
    /// ally still plays, or null (everything) for a Spectator.
    /// </summary>
    public SideId? ViewerOf(ulong guestPeerId)
    {
        if (_session == null || _match == null || _session.SeatOf(guestPeerId) is not SideId seat)
        {
            return null;
        }

        return !_match.IsDefeated(seat) || _match.HasStandingAlly(seat) ? seat : null;
    }

    /// <summary>
    /// The Side the Guest on <paramref name="senderClientId"/> orders for: its Seat's. Whether that
    /// Side may still give orders (the match over, the Side Defeated) is the match's to answer, and
    /// the Guest hears the outcome.
    /// </summary>
    private bool TryGetCommandSide(ulong senderClientId, out SideId side)
    {
        side = default;
        if (_match == null || _session == null || _session.Mode != NetworkRole.LanHost
            || (!_session.IsGameplayReady && !_match.HasMatchEnded) || _session.SeatOf(senderClientId) is not SideId seat)
        {
            return false;
        }

        side = seat;
        _commandPeer = senderClientId;
        return true;
    }

    /// <summary>Applies a seated Guest's Surrender, or its leaving mid-match, on the Host: its Side is Defeated.</summary>
    public void ApplySurrenderFromGuest(SideId side)
    {
        if (_session == null || _session.Mode != NetworkRole.LanHost)
        {
            return;
        }

        _match?.Surrender(side);
    }

    /// <summary>Seats whose Guests left while the arena loaded surrender once the match is up.</summary>
    private void SurrenderSeatsLeftDuringMatch()
    {
        if (_session == null)
        {
            return;
        }

        foreach (SideId side in new List<SideId>(_session.SeatsLeftDuringMatch))
        {
            ApplySurrenderFromGuest(side);
        }
    }

    /// <summary>Tells every Guest that <paramref name="sides"/> were Defeated together.</summary>
    public void SendSidesDefeatedToGuests(IReadOnlyList<SideId> sides, MatchEndReason reason)
    {
        if (_session == null || _session.Mode != NetworkRole.LanHost)
        {
            return;
        }

        DefeatsSentToGuests++;
        using PacketWriter writer = new(16);
        LanMessages.WriteSidesDefeated(writer, sides, reason);
        _session.SendMessageToGuest(LanMessages.SidesDefeated, writer);
    }

    private void HandleSidesDefeatedReceived(ulong senderClientId, PacketReader reader)
    {
        if (_session == null || _session.Mode != NetworkRole.LanGuest)
        {
            return;
        }

        LanMessages.ReadSidesDefeated(reader, _receivedDefeatedSides, out MatchEndReason reason);
        _match?.ApplyReplicatedDefeat(_receivedDefeatedSides, reason);
    }
}
