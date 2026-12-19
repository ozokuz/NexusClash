using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Victory;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The Host's per-Guest routing (ADR 0010): a Guest's orders apply to the Side of its Seat, and
/// Spectators or Defeated players give none; each Guest's snapshot and shots follow its view: its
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

    /// <summary>True when the Guest on <paramref name="senderClientId"/> may give orders now, for <paramref name="side"/>.</summary>
    private bool TryGetCommandSide(ulong senderClientId, out SideId side)
    {
        side = default;
        if (_match == null || _session == null || _session.Mode != MatchMode.LanHost || !_session.IsGameplayReady
            || _match.HasMatchEnded || _session.SeatOf(senderClientId) is not SideId seat || _match.IsDefeated(seat))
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
        if (_session == null || _session.Mode != MatchMode.LanHost)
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
        if (_session == null || _session.Mode != MatchMode.LanHost)
        {
            return;
        }

        DefeatsSentToGuests++;
        using LanPacketWriter writer = new(16);
        LanMessages.WriteSidesDefeated(writer, sides, reason);
        _session.SendMessageToGuest(LanMessages.SidesDefeated, writer);
    }

    private void HandleSidesDefeatedReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest)
        {
            return;
        }

        LanMessages.ReadSidesDefeated(reader, _receivedDefeatedSides, out MatchEndReason reason);
        _match?.ApplyReplicatedDefeat(_receivedDefeatedSides, reason);
    }

    /// <summary>True when the Guest viewing as <paramref name="viewer"/> (everything with null) should see this shot.</summary>
    public bool ShouldReplicateShotToGuest(SideEntity? shooter, SideEntity? target, Vector3 startPos, Vector3 endPos, SideId? viewer = SideId.Orange)
    {
        if (viewer is not SideId v || _match == null)
        {
            return true;
        }

        if (shooter != null && _match.AreAllies(shooter.Side, v))
        {
            return true;
        }

        if (target != null && _match.AreAllies(target.Side, v))
        {
            return true;
        }

        FogOfWarSystem? fog = _match.FogOfWar;
        if (fog == null || !fog.IsInitialized)
        {
            return false;
        }

        if (shooter != null && shooter.IsAlive && fog.IsEntityVisibleTo(v, shooter))
        {
            return true;
        }

        if (target != null && target.IsAlive && fog.IsEntityVisibleTo(v, target))
        {
            return true;
        }

        return fog.IsPositionVisibleTo(v, startPos) || fog.IsPositionVisibleTo(v, endPos);
    }

    private bool IsShooterVisibleTo(SideId? viewer, SideEntity? shooter, Vector3 startPos)
    {
        if (viewer is not SideId v || _match == null)
        {
            return true;
        }

        if (shooter != null && _match.AreAllies(shooter.Side, v))
        {
            return true;
        }

        FogOfWarSystem? fog = _match.FogOfWar;
        if (fog == null || !fog.IsInitialized)
        {
            return false;
        }

        return shooter != null && shooter.IsAlive ? fog.IsEntityVisibleTo(v, shooter) : fog.IsPositionVisibleTo(v, startPos);
    }

    /// <summary>Sends a Host shot to each Guest that sees it, starting it at the target when the shooter is hidden from that Guest.</summary>
    public void NotifyHostCombatShot(SideEntity? shooter, SideEntity? target, Vector3 startPos, Vector3 endPos, bool isMiss = false)
    {
        if (_session == null || _session.Mode != MatchMode.LanHost)
        {
            return;
        }

        SideId shooterSide = shooter != null ? shooter.Side : SideId.Cyan;

        // Diagnostics follow the 1v1 Guest's (Orange's) view, as before several Guests could join.
        if (ShouldReplicateShotToGuest(shooter, target, startPos, endPos))
        {
            CombatShotsSentToGuest++;
            LastSentShotStart = IsShooterVisibleTo(SideId.Orange, shooter, startPos) ? startPos : endPos;
            LastSentShotEnd = endPos;
            LastSentShotMissed = isMiss;
        }

        foreach (ulong guest in _session.GuestPeerIds)
        {
            SideId? viewer = ViewerOf(guest);
            if (!ShouldReplicateShotToGuest(shooter, target, startPos, endPos, viewer))
            {
                continue;
            }

            Vector3 replicatedStartPos = IsShooterVisibleTo(viewer, shooter, startPos) ? startPos : endPos;
            using LanPacketWriter writer = new(48);
            LanMessages.WriteCombatShotEvent(writer, replicatedStartPos, endPos, shooterSide, isMiss);
            _session.SendMessageToGuest(guest, LanMessages.CombatShotEvent, writer);
        }
    }

}
