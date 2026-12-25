using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NexusClash.Simulation;

/// <summary>How many Sides a match has and how they form Teams. The numeric values are saved and travel over LAN.</summary>
public enum MatchFormat
{
    OneVsOne = 0,
    TwoVsTwo = 1,
    FreeForAllThree = 2,
    FreeForAllFour = 3
}

/// <summary>
/// Facts about each <see cref="MatchFormat"/>: its Sides, one per Seat in Seat order, and its Teams.
/// In 2v2 Seats 1+2 and Seats 3+4 are the Teams; in 1v1 and FFA every Side is its own Team.
/// </summary>
public static class MatchFormats
{
    // Asked for every cell of a Map being generated, so each answer is worked out once.
    private static readonly ImmutableArray<IReadOnlyList<SideId>> _sides = PerFormat(format => SideIds.All.Take(SideCount(format)));
    private static readonly ImmutableArray<ImmutableArray<IReadOnlyList<SideId>>> _allies = PerFormatAndSide((format, side) => Sides(format).Where(other => AreAllies(format, side, other)));
    private static readonly ImmutableArray<ImmutableArray<IReadOnlyList<SideId>>> _enemies = PerFormatAndSide((format, side) => Sides(format).Where(other => !AreAllies(format, side, other)));

    /// <summary>The number of Sides, and so of Seats, in <paramref name="format"/>.</summary>
    public static int SideCount(MatchFormat format) => format switch
    {
        MatchFormat.OneVsOne => 2,
        MatchFormat.TwoVsTwo => 4,
        MatchFormat.FreeForAllThree => 3,
        MatchFormat.FreeForAllFour => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown Format."),
    };

    /// <summary>True for FFA with three or four Sides, where every Side is its own Team.</summary>
    public static bool IsFreeForAll(MatchFormat format) => format is MatchFormat.FreeForAllThree or MatchFormat.FreeForAllFour;

    /// <summary>The Sides of <paramref name="format"/>, one per Seat in Seat order.</summary>
    public static IReadOnlyList<SideId> Sides(MatchFormat format) => _sides[IndexOf(format)];

    /// <summary>The Team <paramref name="side"/> belongs to in <paramref name="format"/>; <see cref="TeamId.Neutral"/> for what is neutral.</summary>
    public static TeamId TeamOf(MatchFormat format, SideId side) =>
        side == SideId.Neutral ? TeamId.Neutral : format == MatchFormat.TwoVsTwo ? new TeamId((int)side / 2) : new TeamId((int)side);

    /// <summary>True when <paramref name="a"/> and <paramref name="b"/> are on the same Team, which includes being the same Side.</summary>
    public static bool AreAllies(MatchFormat format, SideId a, SideId b) => TeamOf(format, a) == TeamOf(format, b);

    /// <summary>The Sides of <paramref name="format"/> on <paramref name="side"/>'s Team, itself included, in Seat order.</summary>
    public static IReadOnlyList<SideId> AlliesOf(MatchFormat format, SideId side) => _allies[IndexOf(format)][(int)side];

    /// <summary>The Sides of <paramref name="format"/> on another Team than <paramref name="side"/>, in Seat order.</summary>
    public static IReadOnlyList<SideId> EnemiesOf(MatchFormat format, SideId side) => _enemies[IndexOf(format)][(int)side];

    private static int IndexOf(MatchFormat format) => format is >= MatchFormat.OneVsOne and <= MatchFormat.FreeForAllFour
        ? (int)format
        : throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown Format.");

    private static ImmutableArray<IReadOnlyList<SideId>> PerFormat(Func<MatchFormat, IEnumerable<SideId>> sides) =>
        [.. Enum.GetValues<MatchFormat>().Select(format => (IReadOnlyList<SideId>)sides(format).ToImmutableArray())];

    private static ImmutableArray<ImmutableArray<IReadOnlyList<SideId>>> PerFormatAndSide(Func<MatchFormat, SideId, IEnumerable<SideId>> sides) =>
        [.. Enum.GetValues<MatchFormat>().Select(format => SideIds.All.Select(side => (IReadOnlyList<SideId>)sides(format, side).ToImmutableArray()).ToImmutableArray())];
}
