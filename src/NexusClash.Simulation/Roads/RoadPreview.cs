using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Roads;

/// <summary>What an Order for a road along these cells would do.</summary>
/// <param name="Cells">What each cell would become.</param>
/// <param name="Cost">What it costs together.</param>
/// <param name="Refusal">Why it would be refused; none when it wouldn't be, as far as the viewer knows.</param>
public sealed record RoadOffer(IReadOnlyList<DraftCell> Cells, GoodAmounts Cost, OrderRejection Refusal);

/// <summary>
/// The road under the cursor of a player, worked out from their <see cref="MatchView"/> alone, so that a LAN Guest sees the same as the Host.
/// The match checks the same when the Order comes, and besides whether Rail-bed would shut something in.
/// </summary>
public static class RoadPreview
{
    /// <summary>What a road of <paramref name="kind"/> along <paramref name="line"/> would lay and cost. <paramref name="cells"/> belong to the Map of <paramref name="settings"/>.</summary>
    public static RoadOffer Of(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, RoadCells cells, SideId side, RoadKind kind, IReadOnlyList<int> line)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(settings);
        if (view.Roads is not RoadsView roads || view.SideOf(side) is not SideView own || definitions.ModeOrDefault(settings.Mode).Roads is not RoadsRecord rules)
        {
            return new RoadOffer([], [], OrderRejection.InvalidOrder);
        }

        FactionRecord faction = definitions.GetFaction(own.Faction);
        byte[] codes = roads.WithPlansOf(side);
        IEnumerable<NavFootprint> solids = view.Buildings.Select(building => new NavFootprint(building.Position, building.Footprint, PassWidth: definitions.GetBuilding(building.Definition).Gate?.PassWidth ?? 0f))
            .Concat(view.Deposits.Where(deposit => !deposit.IsDepleted).Select(deposit => new NavFootprint(deposit.Position, settings.DepositFootprint)))
            .Concat(RoadGround.ObstaclesOf(settings.Map));
        VisibilityState least = faction.Roads is { LaysAtOnce: true } ? VisibilityState.Visible : VisibilityState.Explored;
        RoadGround ground = new(BuildGrid.For(settings), cells, settings.Map?.Terrain, solids, codes, cell => view.Fog is not TeamFog fog || fog.Cells[cell] >= least);
        List<DraftCell> draft = ground.Draft(kind, line);
        OrderRejection refusal = RoadGround.RefusalOf(draft);
        (int paid, GoodAmounts cost) = RoadPrices.Choose(rules, faction, kind, draft, cell => new RoadCell(codes[cell]), (own.Goods ?? default).Covers);
        if (!definitions.RightsOf(own.Faction, settings.Mode).Of(BuildRights.IdOf(kind), own.Progress).IsAllowed)
        {
            return new RoadOffer(draft, cost, OrderRejection.NeedsTier);
        }

        return new RoadOffer(draft, cost, refusal != OrderRejection.None ? refusal : paid == 0 ? OrderRejection.NotAffordable : OrderRejection.None);
    }
}
