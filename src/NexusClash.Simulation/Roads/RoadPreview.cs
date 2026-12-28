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
/// The match checks the same when the Order comes, and besides whether Rail-bed would shut something in and whether a Worker can walk there
/// from the Depots that pay.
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

        settings = settings.Without(view.GoneRocks);
        FactionRecord faction = definitions.GetFaction(own.Faction);
        byte[] codes = roads.WithPlansOf(side);
        IEnumerable<NavFootprint> solids = view.Buildings.Where(building => !Match.IsRoof(definitions.GetBuilding(building.Definition))).Select(building => new NavFootprint(building.Position, building.Footprint, PassWidth: definitions.GetBuilding(building.Definition).Gate?.PassWidth ?? 0f))
            .Concat(view.Deposits.Where(deposit => !deposit.IsDepleted && deposit.Fill == null).Select(deposit => new NavFootprint(deposit.Position, deposit.Footprint)))
            .Concat(RoadGround.ObstaclesOf(settings.Map));
        VisibilityState least = faction.Roads is { LaysAtOnce: true } ? VisibilityState.Visible : VisibilityState.Explored;
        var grid = BuildGrid.For(settings);
        RoadGround ground = new(grid, cells, settings.Map?.Terrain, solids, codes, cell => view.Fog is not TeamFog fog || fog.Cells[cell] >= least);
        List<DraftCell> draft = ground.Draft(kind, line);
        OrderRejection refusal = RoadGround.RefusalOf(draft);
        (int paid, GoodAmounts cost) = RoadPrices.Choose(rules, faction, kind, draft, cell => new RoadCell(codes[cell]), GoodsToPay(view, side).Covers);
        BuildRights rights = definitions.RightsOf(own.Faction, settings.Mode);
        if (rights.Of(BuildRights.IdOf(kind), draft.Count > 0 ? view.ProgressAt(own, rights, grid.CellCenter(draft[0].Cell % grid.CellsX, draft[0].Cell / grid.CellsX)) : own.Progress) is { IsAllowed: false } locked)
        {
            return new RoadOffer(draft, cost, OrderRejections.Of(locked));
        }

        return new RoadOffer(draft, cost, refusal != OrderRejection.None ? refusal : paid == 0 ? OrderRejection.NotAffordable : OrderRejection.None);
    }

    /// <summary>What <paramref name="side"/> can pay a road with, as far as <paramref name="view"/> shows it: where Goods lie in stores, only those in its HQs and Depots.</summary>
    public static GoodAmounts GoodsToPay(MatchView view, SideId side)
    {
        ArgumentNullException.ThrowIfNull(view);
        GoodAmounts all = view.SideOf(side)?.Goods ?? default;
        if (!view.Buildings.Any(building => building.Stores.Count > 0))
        {
            return all;
        }

        GoodAmounts held = [.. view.Buildings.Where(building => building.Side == side)
            .SelectMany(building => building.Stores).Where(store => store.Role == StoreRole.Depot).SelectMany(store => (IEnumerable<GoodAmount>)store.Held)];
        return [.. ((IEnumerable<GoodAmount>)all).Select(amount => amount with { Amount = SimMath.Min(amount.Amount, held[amount.Good]) })];
    }
}
