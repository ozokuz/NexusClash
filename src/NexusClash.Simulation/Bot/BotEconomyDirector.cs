using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Runs the Bot's economy by its Faction's <see cref="BotPlanRecord"/>: the opening build order and
/// further factories here, then its Workers, its Production buildings, and its Stations and second HQ.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    private readonly BotPlacementPlanner _placement;

    public BotEconomyDirector(BotPlacementPlanner placementPlanner)
    {
        _placement = placementPlanner;
    }

    /// <summary>True once every building of the opening build order stands or is being built.</summary>
    public bool IsOpeningComplete { get; private set; }

    public void Reset()
    {
        IsOpeningComplete = false;
    }

    public void TickEconomyAndConstruction(BotWorld w, bool hasFullReserve)
    {
        IsOpeningComplete = false;
        foreach (DefinitionId building in w.Roster.Plan.Opening)
        {
            if (w.Roster.Faction.CanPlace(building) && TickOpeningStep(w, building))
            {
                return;
            }
        }

        IsOpeningComplete = true;

        if (TickSecondHq(w, hasFullReserve))
        {
            return;
        }

        GoodAmounts stockpile = w.Stockpile;
        foreach (BotExpansionRecord expansion in w.Roster.Plan.Expansions)
        {
            if (IsExpansionDue(w, expansion, stockpile) && _placement.TryPlaceNearHq(w, expansion.Building, w.Hq))
            {
                return;
            }
        }
    }

    /// <summary>Tries to place <paramref name="building"/> when the Side lacks it; false when that step of the opening is done.</summary>
    private bool TickOpeningStep(BotWorld w, DefinitionId building)
    {
        if (w.Match.Definitions.GetBuilding(building).StationGood is DefinitionId good)
        {
            if (w.HasActiveOrBuildingStationServingDeposits(good))
            {
                return false;
            }

            _placement.TryPlaceResourceStation(w, building, good);
            return true;
        }

        if (w.CountBuildings(building) > 0)
        {
            return false;
        }

        _placement.TryPlaceNearHq(w, building, w.Hq);
        return true;
    }

    private static bool IsExpansionDue(BotWorld w, BotExpansionRecord expansion, GoodAmounts stockpile)
    {
        BotRoster roster = w.Roster;
        if (!roster.Faction.CanPlace(expansion.Building) || w.CountBuildings(expansion.Building) >= expansion.MaxCount)
        {
            return false;
        }

        BuildingRecord building = w.Match.Definitions.GetBuilding(expansion.Building);
        bool wanted = building.IsProductionBuilding || building.Retrains.Count > 0
            ? CanStockMoreFighters(w, building, stockpile)
            : w.Match.Definitions.TryGetRecipe(building.Id, out FactoryRecipeRecord? recipe) && IsShortForFighters(roster, recipe.OutputGood, stockpile);
        return wanted && w.CanAfford(building.Cost) && stockpile.Covers(expansion.MinStockpile);
    }

    /// <summary>True when the Stockpile lacks <paramref name="good"/> to build the next fighters or to fill one's Magazine.</summary>
    private static bool IsShortForFighters(BotRoster roster, DefinitionId good, GoodAmounts stockpile) =>
        stockpile[good] < roster.FighterCostIn(good) * roster.Plan.StockedFighterCosts
        || stockpile[good] < roster.MagazineOf(good);

    /// <summary>True when the Stockpile holds the plan's number of build costs of every fighter <paramref name="factory"/> makes or Retrains, and there is one.</summary>
    private static bool CanStockMoreFighters(BotWorld w, BuildingRecord factory, GoodAmounts stockpile)
    {
        bool makesFighters = false;
        foreach (DefinitionId id in factory.Produces)
        {
            UnitRecord unit = w.Match.Definitions.GetUnit(id);
            if (!BotRoster.IsFighter(unit))
            {
                continue;
            }

            makesFighters = true;
            if (!Stocks(unit.BuildCost))
            {
                return false;
            }
        }

        foreach (RetrainRecord change in factory.Retrains)
        {
            if (!BotRoster.IsFighter(w.Match.Definitions.GetUnit(change.To)))
            {
                continue;
            }

            makesFighters = true;
            if (!Stocks(change.Cost))
            {
                return false;
            }
        }

        return makesFighters;

        bool Stocks(GoodAmounts costs)
        {
            foreach (GoodAmount cost in costs)
            {
                if (stockpile[cost.Good] < cost.Amount * w.Roster.Plan.StockedFighterCosts)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
