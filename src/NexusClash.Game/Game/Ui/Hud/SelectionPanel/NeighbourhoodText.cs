using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The words for good neighbours, smoke, trades over the fence and Bigger buildings, on the Info card and in the placement preview.</summary>
public static class NeighbourhoodText
{
    /// <summary>What goes across the edge between the building being placed and one it would touch, a line for each: "Good neighbour: saves you Ore", "Your smoke: 25% slower".</summary>
    public static string Of(NeighbourEffect effect, NeighbourhoodRecord rule, SideId owner, MatchGoods goods) => effect.Kind switch
    {
        NeighbourEffectKind.HelpsNew => $"Good neighbour: saves you {NameOf(effect, goods)}",
        NeighbourEffectKind.HelpedByNew => $"Good neighbour: you save it {NameOf(effect, goods)}",
        NeighbourEffectKind.SmokesNew => $"Its smoke: yours is {Percent(rule.SmokeSlowsPerMille)}% slower",
        NeighbourEffectKind.SmokedByNew => $"Your smoke: {Percent(rule.SmokeSlowsPerMille)}% slower",
        NeighbourEffectKind.CouldSellToNew => $"{SideNames.Of(owner)} could sell you {NameOf(effect, goods)} over the fence",
        _ => $"{SideNames.Of(owner)} could buy your {NameOf(effect, goods)} over the fence",
    };

    /// <summary>What the building being placed would get: "1 batch in 5 saves Ore, 25% slower from smoke"; empty for nothing.</summary>
    public static string ForNew(IReadOnlyList<NeighbourEffect> effects, NeighbourhoodRecord? rule, MatchGoods goods)
    {
        if (rule == null)
        {
            return string.Empty;
        }

        List<string> parts = [];
        string[] saved = [.. effects.Where(effect => effect.Kind == NeighbourEffectKind.HelpsNew).Select(effect => NameOf(effect, goods))];
        if (saved.Length > 0)
        {
            parts.Add($"1 batch in {rule.FreeBatchEvery} saves {string.Join(" and ", saved)}");
        }

        if (effects.Any(effect => effect.Kind == NeighbourEffectKind.SmokesNew))
        {
            parts.Add($"{Percent(rule.SmokeSlowsPerMille)}% slower from smoke");
        }

        return string.Join(", ", parts);
    }

    /// <summary>What a factory's neighbours do for it now: "Good neighbours: no Ore needed in 3 batches", "Smoke next door: 25% slower"; empty for nothing.</summary>
    public static string Status(NeighbourhoodView? view, NeighbourhoodRecord? rule, MatchGoods goods)
    {
        if (view == null || rule == null)
        {
            return string.Empty;
        }

        List<string> lines = [];
        if (view.GoodNeighbours.Count > 0)
        {
            string saved = string.Join(" or ", view.GoodNeighbours.Select(neighbour => goods.GetDisplayName(neighbour.Good)));
            string when = view.BatchesToFree == 1 ? "for the next batch" : $"in {view.BatchesToFree} batches";
            lines.Add($"Good neighbours: no {saved} needed {when}");
        }

        if (view.IsSmoked)
        {
            lines.Add($"Smoke next door: {Percent(rule.SmokeSlowsPerMille)}% slower");
        }

        return string.Join("\n", lines);
    }

    /// <summary>"Closed: being made Bigger (42s left)" or "Bigger: ×2 in and out"; empty for a building that wasn't made Bigger.</summary>
    public static string Bigger(BiggerView? bigger, BiggerRecord? rule) => bigger == null || rule == null ? string.Empty
        : bigger.IsClosed ? $"Closed: being made Bigger ({Mathf.CeilToInt(bigger.SecondsLeft)}s left)"
        : $"Bigger: ×{rule.Times} in and out";

    /// <summary>What a trade over the fence is, as the player's Side sees it: "buy Wood from Orange, now 10.2 each".</summary>
    public static string Trade(FenceView fence, bool isSale, SideId other, MarketView? market, MatchGoods goods)
    {
        string price = market?.Goods.FirstOrDefault(good => good.Good == fence.Good) is { } traded ? $", now {CreditsText.Exact(traded.Price)} each" : string.Empty;
        string good = goods.GetDisplayName(fence.Good);
        return isSale ? $"sell {good} to {SideNames.Of(other)}{price}" : $"buy {good} from {SideNames.Of(other)}{price}";
    }

    private static string NameOf(NeighbourEffect effect, MatchGoods goods) => effect.Good is DefinitionId good ? goods.GetDisplayName(good) : string.Empty;

    private static int Percent(int perMille) => Mathf.RoundToInt(perMille / 10f);
}
