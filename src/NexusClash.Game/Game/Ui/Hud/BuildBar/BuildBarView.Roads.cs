using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Construction;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.BuildBar;

/// <summary>The road tools in the build bar (<see cref="RoadTools"/>). A card shows the first price the Side can pay, which may be for several cells.</summary>
public sealed partial class BuildBarView
{
    private static void RefreshRoadTool(BuildCard card, MatchController? match, SideId side, GoodAmounts? available, DefinitionId? activeType)
    {
        IReadOnlyList<RoadPriceRecord> prices = PricesOf(card.Type, match, side);
        bool affordable = available is not GoodAmounts have || RoadTools.IsAffordable(prices, have);
        card.Refresh(ShownPrice(prices, available)?.Goods ?? [], available, affordable, activeType == card.Type, goods: match?.Config.Goods, neededTier: LockOf(match, side, card.Type));
    }

    private static TooltipContent RoadTooltip(DefinitionId tool, GoodAmounts? available, MatchController? match, BuildKeys keys)
    {
        if (match == null || RoadTools.ShownAs(tool, match.Config) is not RoadToolDefinition shown)
        {
            return new TooltipContent();
        }

        IReadOnlyList<RoadPriceRecord> prices = PricesOf(tool, match, match.LocalSide);
        bool isAtOnce = match.Config.PlayedFactionOf(match.LocalSide).Roads is { LaysAtOnce: true } || tool == RoadTools.Track;
        List<string> body = [shown.Describe()];
        body.AddRange(prices.Select(price => $"{(price.Cells == 1 ? "Each cell" : $"Every {price.Cells} cells")}: {string.Join(" and ", price.Goods.Select(cost => $"{cost.Amount} {match.Config.Goods.GetDisplayName(cost.Good)}"))}."));
        if (RoadTools.KindOf(tool) != Simulation.Roads.RoadKind.None)
        {
            body.Add(isAtOnce ? "It is there at once, where you can see." : "Workers lay it.");
        }

        return new TooltipContent
        {
            Title = shown.DisplayName,
            Hotkey = match.Config.BuildMenuOf(match.LocalSide).LabelOf(tool, keys),
            Body = string.Join("\n", body),
            Cost = ShownPrice(prices, available)?.Goods ?? [],
            Available = available,
            Goods = match.Config.Goods,
            Warning = match.LockTextOf(match.LocalSide, tool) ?? (available is GoodAmounts have && !RoadTools.IsAffordable(prices, have) ? "Not enough Goods" : null),
        };
    }

    private static RoadPriceRecord? ShownPrice(IReadOnlyList<RoadPriceRecord> prices, GoodAmounts? available) =>
        prices.FirstOrDefault(price => available is GoodAmounts have && have.Covers(price.Goods)) ?? prices.FirstOrDefault();

    private static IReadOnlyList<RoadPriceRecord> PricesOf(DefinitionId tool, MatchController? match, SideId side) => match is not { Definitions: { } definitions } ? []
        : RoadTools.PricesOf(tool, definitions.ModeOrDefault(match.Config.Mode).Roads, match.Config.PlayedFactionOf(side));
}
