using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Match;

/// <summary>
/// Which Side the local player gives Orders for (ADR 0023). A Seat may have more than the Side it started with, and the player picks which of them the HUD
/// and the input work for now (<see cref="LocalSide"/>). What belongs to the player and not to one of their Sides asks for <see cref="SeatSide"/>:
/// who wins, a Surrender, the trade in Shares and the camera's Start heading.
/// </summary>
public sealed partial class MatchController
{
    private SideId? _pickedSide;
    private SideId? _announcedSide;

    /// <summary>Raised when the player gives Orders for another of their Sides from now on.</summary>
    public event Action? LocalSideChanged;

    /// <summary>The Side of the Seat the local player holds (or held), or Cyan while spectating from the start.</summary>
    public SideId SeatSide => ActiveLanSession != null && ActiveLanSession.IsLanMatch
        ? ActiveLanSession.LocalSide
        : _localSideOverride ?? _config?.Seats.HostSide ?? SideId.Cyan;

    /// <summary>
    /// The Side the local player plays and sees the match as: the one of theirs that they picked with <see cref="PlayAs"/>, else their Seat's. Once that one was bought out it is a partner's
    /// that wasn't, whose Team they go on watching.
    /// </summary>
    public SideId LocalSide => _pickedSide is SideId picked && Controls(picked) ? picked : _lastView?.Buyouts == null ? SeatSide : UnboughtOf(SeatSide);

    /// <summary>
    /// The Side that the local player deals in Shares and contracts as, or null while spectating: their Seat's, or a partner's once theirs was bought out and they give Orders for the partner's.
    /// </summary>
    public SideId? ControlledSeat => IsSpectating ? null : HasMovedIn ? UnboughtOf(SeatSide) : SeatSide;

    /// <summary>The Side the local player may Surrender, or null when they have none: a partner's never is theirs to give up.</summary>
    public SideId? SideToSurrender => IsSpectating || HasMovedIn ? null : SeatSide;

    /// <summary>True when the local player's own Side was bought out and they give Orders for a partner's now, together with the partner.</summary>
    public bool HasMovedIn => HoldsSeat && UnboughtOf(SeatSide) is SideId partner && partner != SeatSide && !IsDefeated(partner) && ControlledNow.Contains(partner);

    private IReadOnlyList<SideId> ControlledNow => _simulation?.Control.SidesOf(SeatSide) ?? (IReadOnlyList<SideId>?)_lastView?.Controlled ?? [];

    /// <summary>True when the local player gives Orders for <paramref name="side"/>.</summary>
    public bool Controls(SideId side) => !IsSpectating && ((side == SeatSide && !IsDefeated(side)) || ControlledNow.Contains(side));

    /// <summary>Gives Orders for <paramref name="side"/> from now on; nothing when the player's Seat has no say over it.</summary>
    public void PlayAs(SideId side)
    {
        if (side == LocalSide || !Controls(side))
        {
            return;
        }

        _pickedSide = side;
        AnnounceLocalSide();
    }

    /// <summary>Raises <see cref="LocalSideChanged"/> when the player gives Orders for another Side than when last asked: they picked one, or lost the one they played.</summary>
    private void AnnounceLocalSide()
    {
        SideId side = LocalSide;
        bool isChanged = _announcedSide is SideId before && before != side;
        _announcedSide = side;
        if (isChanged)
        {
            LocalSideChanged?.Invoke();
        }
    }

    /// <summary>Who was bought out by whom and when so far, in order.</summary>
    public IReadOnlyList<Buyout> Buyouts => _simulation?.Buyouts ?? _lastView?.Buyouts?.Done ?? [];

    private SideId UnboughtOf(SideId side)
    {
        if (OwnerOf(side) == side)
        {
            return side;
        }

        foreach (SideId partner in MatchFormats.AlliesOf(Format, side))
        {
            if (OwnerOf(partner) == partner)
            {
                return partner;
            }
        }

        return side;
    }
}
