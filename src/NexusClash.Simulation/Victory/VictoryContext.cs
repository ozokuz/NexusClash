using System;
using System.Collections.Generic;

namespace NexusClash.Simulation.Victory;

/// <summary>
/// What a <see cref="IVictoryRule"/> sees and may do in one evaluation: the Sides that lost a
/// finished HQ and the Sides that surrendered since the last one, and the steps that Defeat Sides
/// and end the match.
/// </summary>
public sealed class VictoryContext
{
    private readonly Action<IReadOnlyList<SideId>, MatchEndReason> _defeat;
    private readonly Action<IReadOnlyList<SideId>, MatchEndReason> _placeOut;
    private readonly Action<TeamId?, MatchEndReason> _end;

    internal VictoryContext(
        IReadOnlyList<SideId> hqLosses,
        IReadOnlyList<SideId> surrenders,
        IReadOnlyList<SideId> boughtOut,
        bool isClosingBell,
        IReadOnlyList<SideId> renowned,
        Action<IReadOnlyList<SideId>, MatchEndReason> defeat,
        Action<IReadOnlyList<SideId>, MatchEndReason> placeOut,
        Action<TeamId?, MatchEndReason> end)
    {
        SidesThatLostAnHq = hqLosses;
        Surrenders = surrenders;
        BoughtOut = boughtOut;
        IsClosingBell = isClosingBell;
        Renowned = renowned;
        _defeat = defeat;
        _placeOut = placeOut;
        _end = end;
    }

    /// <summary>Sides that lost a finished HQ (destroyed or Deconstructed) since the last evaluation, in the order they lost it.</summary>
    public IReadOnlyList<SideId> SidesThatLostAnHq { get; }

    /// <summary>Sides that surrendered since the last evaluation.</summary>
    public IReadOnlyList<SideId> Surrenders { get; }

    /// <summary>Sides that were bought out since the last evaluation. They live on as Branches.</summary>
    public IReadOnlyList<SideId> BoughtOut { get; }

    /// <summary>True when the Closing Bell rings: the match has to end now.</summary>
    public bool IsClosingBell { get; }

    /// <summary>Sides that have kept enough Renown for as long as it takes.</summary>
    public IReadOnlyList<SideId> Renowned { get; }

    /// <summary>Defeats <paramref name="sides"/> together: they share a placing, and everything they have is destroyed.</summary>
    public void Defeat(IReadOnlyList<SideId> sides, MatchEndReason reason) => _defeat(sides, reason);

    /// <summary>Defeats <paramref name="sides"/> together as <see cref="Defeat"/> does, but what they have stays where it is.</summary>
    public void PlaceOut(IReadOnlyList<SideId> sides, MatchEndReason reason) => _placeOut(sides, reason);

    /// <summary>Ends the match with <paramref name="winner"/> winning, or in a Draw when it is null.</summary>
    public void End(TeamId? winner, MatchEndReason reason) => _end(winner, reason);
}
