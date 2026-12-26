using System.Collections.Generic;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the HUD says about a hoist, a balloon or a pipe at one of its ends, for its own Team.</summary>
public static class LinkText
{
    /// <summary>One line for each thing there is to say about <paramref name="building"/>; empty for one that is no end of a link, and for a rival's.</summary>
    public static string Of(BuildingView building, MatchController? match)
    {
        if (building.IsRemembered || building.IsUnderConstruction == true || match?.Definitions?.GetBuilding(building.Definition).KnowHow?.Link is not LinkRecord rule)
        {
            return string.Empty;
        }

        if (LinkEnds.At(match, building) is not LinkView link)
        {
            return building.Side == match.LocalSide && rule.Kind != LinkKind.Hoist ? $"Joined to nothing: build another within {rule.Longest:0} m" : string.Empty;
        }

        if (link.Detail is not LinkDetail detail)
        {
            return string.Empty;
        }

        List<string> lines = [];
        if (link.Trouble is LinkTrouble trouble)
        {
            lines.Add(TextOf(trouble, link));
        }
        else if (detail.Good is DefinitionId good)
        {
            lines.Add($"{match.Config.Goods.GetDisplayName(good)} flows through it");
        }
        else if (link.Load is { } load)
        {
            lines.Add($"{load.Amount} {match.Config.Goods.GetDisplayName(load.Good)} on the way");
        }

        (int here, int there) = detail.A == building.Id ? (detail.ToA, detail.ToB) : (detail.ToB, detail.ToA);
        if (here > 0 || there > 0)
        {
            lines.Add($"Brought {here} here and {there} over there in {match.Config.Carts?.CycleSeconds ?? 0f:0} s");
        }

        return string.Join("\n", lines);
    }

    private static string TextOf(LinkTrouble trouble, LinkView link) => trouble switch
    {
        LinkTrouble.Grounded => "No balloon takes off before the Storm is over",
        LinkTrouble.ShotDown => $"Shot down: the next one flies in {KnowHowText.Clock(link.SecondsLeft)}",
        LinkTrouble.BeingDug => $"The trench is open for {KnowHowText.Clock(link.SecondsLeft)}",
        LinkTrouble.NoGood => "Nobody chose what flows through it",
        _ => "Waits until both ends are finished and open",
    };
}
