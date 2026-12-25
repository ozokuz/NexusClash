using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Economy;

/// <summary>What a viewer can work out about stakes, open ways and Freight from its <see cref="MatchView"/> alone, for the preview under the cursor.</summary>
public static class LandPreview
{
    /// <summary>
    /// What <paramref name="side"/> would pay for each piece that comes in at a <paramref name="building"/> standing at
    /// <paramref name="placement"/>, or at one that stands there already. Null in a Match mode without Freight.
    /// </summary>
    public static Credits? FreightAt(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, DefinitionId building, BuildPlacement placement)
    {
        System.ArgumentNullException.ThrowIfNull(definitions);
        BuildingRecord record = definitions.GetBuilding(building);
        return FreightAt(view, definitions, settings, side, new NavFootprint(BuildGrid.For(settings).CenterOf(record, placement), BuildGrid.FootprintOf(record, placement.Rotation)));
    }

    /// <summary>What <paramref name="side"/> pays for each piece that comes in at <paramref name="building"/>.</summary>
    public static Credits? FreightAt(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, BuildingView building)
    {
        System.ArgumentNullException.ThrowIfNull(building);
        return FreightAt(view, definitions, settings, side, FootprintOf(building));
    }

    private static Credits? FreightAt(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, NavFootprint building)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        if (definitions.ModeOrDefault(settings.Mode) is not { Logistics: Goods.LogisticsKind.FreightedStockpile, Economy.Freight: FreightRecord freight })
        {
            return null;
        }

        WalkingGround ground = GroundOf(settings, SolidsOf(view, settings).Append(building));
        Credits usual = freight.CostOf(ground.WayBetween(
            building,
            view.Buildings.Where(each => each.Side == side && each.IsUnderConstruction == false && definitions.GetBuilding(each.Definition).IsStore).Select(FootprintOf)));
        return new Credits(usual.Hundredths * SideCards.CostPerMilleOf(view, definitions.ModeOrDefault(settings.Mode).Economy, side, LoweredCost.Freight) / 1000);
    }

    /// <summary>What Claims, stakes and open ways say about a building on a place that is free otherwise, as the match's own check answers.</summary>
    internal static PlacementRejection Check(
        MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, BuildingRecord record, NavFootprint place, PlacementPurpose purpose)
    {
        bool own = false;
        foreach (StakeView stake in view.Land?.Stakes ?? [])
        {
            if (stake.Overlaps(place.Center, place.Size.X * 0.5f, place.Size.Y * 0.5f))
            {
                if (stake.Side != side || purpose == PlacementPurpose.Stake)
                {
                    return PlacementRejection.Staked;
                }

                own = true;
            }
        }

        if (definitions.ModeOrDefault(settings.Mode).Economy != null && purpose != PlacementPurpose.Cell
            && !GroundOf(settings, SolidsOf(view, settings)).KeepsWaysOpen(place, [.. view.Buildings.Where(each => definitions.GetBuilding(each.Definition).IsHq).Select(FootprintOf)]))
        {
            return PlacementRejection.ClosesLastWay;
        }

        return view.Land == null ? PlacementRejection.None : Answer(record, purpose, own, view.SideOf(side)?.Land is SideLandView claims && claims.ClaimsInUse < claims.Claims);
    }

    /// <summary>The last word on a place no other Side has staked.</summary>
    /// <param name="onOwnStake">The place takes ground of the Side's own stake.</param>
    /// <param name="hasFreeClaim">The Side has a Claim that nothing uses.</param>
    internal static PlacementRejection Answer(BuildingRecord record, PlacementPurpose purpose, bool onOwnStake, bool hasFreeClaim) => purpose switch
    {
        PlacementPurpose.Stake when !record.NeedsClaim => PlacementRejection.InvalidBuildingType,
        PlacementPurpose.Stake when !hasFreeClaim => PlacementRejection.NoClaimFree,
        PlacementPurpose.Site when record.NeedsClaim && !onOwnStake => PlacementRejection.NeedsStake,
        _ => PlacementRejection.None,
    };

    private static WalkingGround GroundOf(MatchStartSettings settings, IEnumerable<NavFootprint> solids) =>
        new(new GroundCorners(BuildGrid.For(settings), settings.Map?.Terrain), solids);

    private static IEnumerable<NavFootprint> SolidsOf(MatchView view, MatchStartSettings settings)
    {
        IEnumerable<NavFootprint> solids = view.Buildings.Select(FootprintOf)
            .Concat(view.Deposits.Where(deposit => !deposit.IsDepleted).Select(deposit => new NavFootprint(deposit.Position, settings.DepositFootprint)));
        return view.Market?.Exchange is Exchange exchange ? solids.Append(exchange.NavFootprint) : solids;
    }

    private static NavFootprint FootprintOf(BuildingView building) => new(building.Position, building.Footprint);
}
