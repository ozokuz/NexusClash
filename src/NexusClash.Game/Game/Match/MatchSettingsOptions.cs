using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Match;

/// <summary>How many Sides a match has and how they form Teams. The numeric values are saved and travel over LAN.</summary>
public enum MatchFormat
{
    OneVsOne = 0,
    TwoVsTwo = 1,
    FreeForAllThree = 2,
    FreeForAllFour = 3
}

/// <summary>Who holds a Seat in Match setup. The numeric values are saved and travel over LAN.</summary>
public enum SeatOccupant
{
    Host = 0,
    Guest = 1,
    Bot = 2
}

/// <summary>How Match setup and the Replays list name a <see cref="SeatOccupant"/>.</summary>
public static class SeatOccupants
{
    /// <summary>"Host", "Guest" or "Bot".</summary>
    public static string Name(SeatOccupant occupant) => occupant switch
    {
        SeatOccupant.Host => "Host",
        SeatOccupant.Guest => "Guest",
        _ => "Bot",
    };
}

/// <summary>
/// Facts about each <see cref="MatchFormat"/>: its Sides, one per Seat in Seat order, and its Teams.
/// In 2v2 Seats 1+2 and Seats 3+4 are the Teams; in 1v1 and FFA every Side is its own Team.
/// </summary>
public static class MatchFormats
{
    /// <summary>The number of Sides, and so of Seats, in <paramref name="format"/>.</summary>
    public static int SideCount(MatchFormat format) => format switch
    {
        MatchFormat.OneVsOne => 2,
        MatchFormat.TwoVsTwo => 4,
        MatchFormat.FreeForAllThree => 3,
        MatchFormat.FreeForAllFour => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown Format."),
    };

    /// <summary>The Sides of <paramref name="format"/>, one per Seat in Seat order.</summary>
    /// <summary>True for FFA with three or four Sides, where every Side is its own Team.</summary>
    public static bool IsFreeForAll(MatchFormat format) => format is MatchFormat.FreeForAllThree or MatchFormat.FreeForAllFour;

    public static IReadOnlyList<SideId> Sides(MatchFormat format) => [.. SideIds.All.Take(SideCount(format))];

    /// <summary>The Team <paramref name="side"/> belongs to in <paramref name="format"/>.</summary>
    public static TeamId TeamOf(MatchFormat format, SideId side) =>
        format == MatchFormat.TwoVsTwo ? new TeamId((int)side / 2) : new TeamId((int)side);

    /// <summary>True when <paramref name="a"/> and <paramref name="b"/> are on the same Team, which includes being the same Side.</summary>
    public static bool AreAllies(MatchFormat format, SideId a, SideId b) => TeamOf(format, a) == TeamOf(format, b);

    /// <summary>The Sides of <paramref name="format"/> on <paramref name="side"/>'s Team, itself included, in Seat order.</summary>
    public static IReadOnlyList<SideId> AlliesOf(MatchFormat format, SideId side)
    {
        List<SideId> allies = new();
        foreach (SideId other in Sides(format))
        {
            if (AreAllies(format, side, other))
            {
                allies.Add(other);
            }
        }

        return allies;
    }

    /// <summary>The Sides of <paramref name="format"/> on another Team than <paramref name="side"/>, in Seat order.</summary>
    public static IReadOnlyList<SideId> EnemiesOf(MatchFormat format, SideId side)
    {
        List<SideId> enemies = new();
        foreach (SideId other in Sides(format))
        {
            if (!AreAllies(format, side, other))
            {
                enemies.Add(other);
            }
        }

        return enemies;
    }
}

/// <summary>How many Goods each side's Stockpile holds at the start.</summary>
public enum StartingResourcesLevel
{
    Meager = 0,
    Standard = 1,
    Plentiful = 2
}

/// <summary>How much Yield each Deposit holds.</summary>
public enum DepositYieldLevel
{
    Poor = 0,
    Standard = 1,
    Rich = 2
}
