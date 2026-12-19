using System.Collections.Generic;
using NexusClash.Simulation;

namespace NexusClash.Match;

/// <summary>
/// The match's Sides and Teams, from its Format: "enemy" means "on another Team" everywhere, and
/// allies share their sight.
/// </summary>
public sealed partial class MatchController
{
    /// <summary>How many Sides the match has and how they form Teams.</summary>
    public MatchFormat Format => _config?.Format ?? MatchFormat.OneVsOne;

    /// <summary>The Sides of this match, one per Seat in Seat order.</summary>
    public IReadOnlyList<SideId> Sides => MatchFormats.Sides(Format);

    /// <summary>The Team <paramref name="side"/> plays on.</summary>
    public TeamId TeamOf(SideId side) => MatchFormats.TeamOf(Format, side);

    /// <summary>True when <paramref name="a"/> and <paramref name="b"/> are on the same Team (or are the same Side).</summary>
    public bool AreAllies(SideId a, SideId b) => MatchFormats.AreAllies(Format, a, b);

    /// <summary>
    /// True when <paramref name="a"/> and <paramref name="b"/> are allies in <paramref name="match"/>'s
    /// Format; without a match only a Side is its own ally.
    /// </summary>
    public static bool AreAllied(MatchController? match, SideId a, SideId b) => match?.AreAllies(a, b) ?? a == b;

    /// <summary>The Sides on another Team than <paramref name="side"/>: those it fights, in Seat order.</summary>
    public IReadOnlyList<SideId> EnemiesOf(SideId side) => MatchFormats.EnemiesOf(Format, side);

    /// <summary>The Sides on <paramref name="side"/>'s Team, itself included, in Seat order.</summary>
    public IReadOnlyList<SideId> AlliesOf(SideId side) => MatchFormats.AlliesOf(Format, side);
}
