using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation;

namespace NexusClash.Ui.Screens.Result;

/// <summary>
/// The results screen's standings: the winning Team with its Sides ("Cyan + Orange win") for 1v1
/// and 2v2, or placings by order of defeat for FFA, where Sides Defeated together share a placing.
/// </summary>
public static class MatchStandings
{
    /// <summary>The standings text for <paramref name="format"/>: the winners' line, or the FFA placings.</summary>
    public static string Format(MatchFormat format, IReadOnlyList<SideId> winningSides, IReadOnlyList<IReadOnlyList<SideId>> placings)
    {
        return MatchFormats.IsFreeForAll(format) ? Placings(placings) : WinnerLine(winningSides);
    }

    /// <summary>"Cyan wins", "Cyan + Orange win", or "Draw" when nobody won.</summary>
    public static string WinnerLine(IReadOnlyList<SideId> winningSides)
    {
        if (winningSides.Count == 0)
        {
            return "Draw";
        }

        string names = string.Join(" + ", winningSides.Select(SideNames.Of));
        return winningSides.Count == 1 ? $"{names} wins" : $"{names} win";
    }

    /// <summary>One line per placing, first place first: "1st  Cyan", "2nd  Orange, Lime", "4th  Magenta".</summary>
    public static string Placings(IReadOnlyList<IReadOnlyList<SideId>> placings)
    {
        List<string> lines = new();
        int place = 1;
        foreach (IReadOnlyList<SideId> group in placings)
        {
            lines.Add($"{Ordinal(place)}  {string.Join(", ", group.Select(SideNames.Of))}");
            place += group.Count;
        }

        return string.Join("\n", lines);
    }

    private static string Ordinal(int place) => place switch
    {
        1 => "1st",
        2 => "2nd",
        3 => "3rd",
        _ => $"{place}th"
    };
}
