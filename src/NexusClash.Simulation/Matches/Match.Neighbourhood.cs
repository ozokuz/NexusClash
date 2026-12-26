using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What buildings that touch do to each other in a Match mode that says so (<see cref="NeighbourhoodRecord"/>): good neighbours save each
/// other's input, and chimneys slow what minds smoke. Both follow from where buildings stand each time they are asked for; only the count of batches is kept.
/// </summary>
public sealed partial class Match
{
    private NeighbourhoodRecord? NeighbourhoodRules => Mode.Economy?.Neighbourhood;

    /// <summary>The good neighbours of <paramref name="building"/> now; none for one that is no factory at work, or in a mode without them.</summary>
    internal ValueList<GoodNeighbour> GoodNeighboursOf(BuildingState building) =>
        NeighbourhoodRules is NeighbourhoodRecord rule && IsOpen(building) && ActiveRecipeOf(building) is FactoryRecipeRecord recipe
            ? GoodNeighbours.Among(MadeBesides(building), InputsOf(building, recipe), rule.MostGoodNeighbours)
            : [];

    /// <summary>How many batches from now <paramref name="building"/> gets its free one, 1 for the next; 0 without a neighbour in <paramref name="good"/>.</summary>
    internal int BatchesToFreeOf(BuildingState building, ValueList<GoodNeighbour> good) =>
        good.Count == 0 ? 0 : SimMath.Max(1, NeighbourhoodRules!.FreeBatchEvery - building.Works.Batches);

    /// <summary>True while a chimney beside <paramref name="building"/>, whoever owns it, slows its work.</summary>
    internal bool IsSmoked(BuildingState building)
    {
        if (NeighbourhoodRules == null || !Definitions.GetBuilding(building.Definition).MindsSmoke || CostPerMilleOf(building.Side, LoweredCost.Smoke, building) <= 0)
        {
            return false;
        }

        bool isBotheredByRivals = !HasEffect<WelcomeRivalNeighbours>(building.Side);
        foreach (BuildingState other in Chimneys)
        {
            if ((isBotheredByRivals || other.Side == building.Side) && IsOpen(other) && Touch(building, other))
            {
                return true;
            }
        }

        return false;
    }

    private float SmokeFactorOf(BuildingState building) => IsSmoked(building) ? 1f - (CostPerMilleOf(building.Side, LoweredCost.Smoke, building) / 1000f * NeighbourhoodRules!.SmokeSlowsPerMille / 1000f) : 1f;

    /// <summary>True for a finished building that is neither being taken down nor closed to be made Bigger.</summary>
    private static bool IsOpen(BuildingState building) => building.IsOperational && !building.Works.IsClosed;

    private static bool Touch(BuildingState one, BuildingState other) =>
        one.Id != other.Id && BuildGridTouch.Touches(one.Position, one.Footprint, other.Position, other.Footprint);

    /// <summary>What <paramref name="building"/> makes now; nothing while it is closed or gets ready for another recipe.</summary>
    private GoodAmounts MadeBy(BuildingState building) => IsOpen(building) && building.AutomaticFactory?.IsSwitching != true
        ? GoodNeighbours.MadeBy(Definitions.GetBuilding(building.Definition), ActiveRecipeOf(building))
        : default;

    private IEnumerable<(EntityId, GoodAmounts)> MadeBesides(BuildingState building)
    {
        bool countsRivals = HasEffect<WelcomeRivalNeighbours>(building.Side);
        foreach (BuildingState other in _buildings)
        {
            if ((countsRivals || other.Side == building.Side) && Touch(building, other))
            {
                yield return (other.Id, MadeBy(other));
            }
        }
    }

    /// <summary>Takes what the next batch of <paramref name="recipe"/> needs, or notes what is missing and takes nothing.</summary>
    private bool TryPayForBatch(BuildingState building, AutomaticFactoryState cycle, FactoryRecipeRecord recipe)
    {
        GoodAmounts inputs = InputsOf(building, recipe).Times(TimesOf(building));
        ValueList<GoodNeighbour> neighbours = GoodNeighboursOf(building);
        bool isFree = neighbours.Count > 0 && building.Works.Batches + 1 >= NeighbourhoodRules!.FreeBatchEvery;
        if (isFree)
        {
            inputs = GoodNeighbours.Without(inputs, neighbours);
        }

        bool savesFuel = SavesFuelNow(building, recipe);
        inputs = savesFuel && recipe.Fuel is DefinitionId fuel ? inputs.Less(fuel, 1) : inputs;
        FenceLoad[] loads = LoadsFor(building, inputs);
        foreach (FenceLoad load in loads)
        {
            inputs = inputs.Less(load.Trade.Good, load.Amount);
        }

        GoodsContext at = new(building.Id, building.Position) { Reach = GoodsReach.InTray };
        if (!Goods.TryCharge(building.Side, at, WithReplacements(building, at, inputs)))
        {
            cycle.SetBlock(ProductionBlock.MissingGoods, MissingGoods(building.Side, at, inputs, cycle.Missing));
            return false;
        }

        NoteUsedUp(building, inputs);
        foreach (FenceLoad load in loads)
        {
            Settle(load);
        }

        if (neighbours.Count > 0)
        {
            building.Works.Batches = isFree ? 0 : building.Works.Batches + 1;
        }

        StartWorkshopBatch(building, savesFuel);
        return true;
    }

    /// <summary>What each building keeps for these rules, in entity-id order, then the trades over the fence. Nothing at all in a mode without them.</summary>
    private void WalkWorks(IStateWalker walker)
    {
        if (NeighbourhoodRules == null && Mode.Economy?.Bigger == null && !HasCards)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            building.Works.Walk(walker);
        }

        WalkList(walker, _fences, trade => FenceTrade.Walk(walker, trade));
    }
}
