using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>What neighbours do in a Match mode, and what a viewer knows of trades over the fence: the two Sides their own, Spectators all of them, nobody else any.</summary>
public static partial class Observer
{
    private static UpgradeView? UpgradeOf(Match match, BuildingState building) =>
        building.Works.Upgrade != UpgradeKind.None ? new UpgradeView(building.Works.Upgrade, match.FoldOf(building.Id) != null ? 0f : building.Works.SecondsClosed) : null;

    private static WorkshopView? WorkshopOf(Match match, BuildingState building)
    {
        bool overworks = building.Side != SideId.Neutral && match.CanWorkLongShift(building);
        bool usesTools = match.CanUseTools(building);
        return overworks || usesTools ? new WorkshopView(overworks, building.Works.IsLongShift, usesTools, building.Works.UsesTools, building.Works.ToolBatches) : null;
    }

    private static FoldingView? FoldingOf(Match match, BuildingState building, bool isOurs) =>
        match.FoldOf(building.Id) is BuildingFold fold ? new FoldingView(building.Works.SecondsClosed, isOurs ? fold.To : null) : null;

    private static NeighbourhoodView? NeighbourhoodOf(Match match, BuildingState building)
    {
        ValueList<GoodNeighbour> good = match.GoodNeighboursOf(building);
        bool smoked = match.IsSmoked(building);
        return good.Count == 0 && !smoked ? null : new NeighbourhoodView(good, match.BatchesToFreeOf(building, good), smoked);
    }

    private static ValueList<FenceView> FencesOf(Match match, SideId? seat)
    {
        if (match.Mode.Economy?.Neighbourhood?.TradesOverTheFence != true)
        {
            return [];
        }

        IEnumerable<FenceTrade> known = seat is SideId viewer
            ? match.Control.SidesOf(viewer).SelectMany(side => match.Fences.Where(trade => trade.IsBetween(side)).Concat(match.PossibleFencesOf(side)))
            : match.Fences;
        return [.. known.DistinctBy(trade => (trade.Maker, trade.User, trade.Good)).Select(trade => new FenceView(trade.Maker, trade.User, trade.Good, trade.State, trade.OfferedBy))];
    }
}
