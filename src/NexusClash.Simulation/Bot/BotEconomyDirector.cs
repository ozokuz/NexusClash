using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Runs the Bot's economy by its Faction's <see cref="BotPlanRecord"/>: the opening build order, Housing,
/// its Hero building and further factories here, then its Workers, the Piles they carry off, its crews and Cranks, its Production buildings, and its Stations and second HQ.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    private readonly BotPlacementPlanner _placement;
    private readonly BotOathDirector _oaths;
    private readonly BotHoardDirector _hoard;

    public BotEconomyDirector(BotPlacementPlanner placementPlanner, BotOathDirector oaths, BotHoardDirector hoard)
    {
        _placement = placementPlanner;
        _oaths = oaths;
        _hoard = hoard;
    }

    /// <summary>True once every building of the opening build order stands or is being built.</summary>
    public bool IsOpeningComplete { get; private set; }

    public void TickEconomyAndConstruction(BotWorld w, bool hasFullReserve)
    {
        PlanSupply(w);
        IsOpeningComplete = false;
        _isSavingForHero = false;
        StartUpgradeWhenPayable(w);
        if (HeapDue(w) is BuildingRecord heap && _placement.TryPlaceNearHq(w, heap.Id, w.Hq))
        {
            return;
        }

        if (IsStormClose(w) && ShelterDue(w) is BuildingRecord refuge && _placement.TryPlaceNearHq(w, refuge.Id, w.Hq))
        {
            return;
        }

        if (CareBuildingDue(w) is BuildingRecord care && _placement.TryPlaceNearHq(w, care.Id, w.Hq))
        {
            return;
        }

        if (TryPlaceFoodStation(w) || TryPlaceSupply(w))
        {
            return;
        }

        if (TryKeepWarm(w) || TryPropUp(w))
        {
            return;
        }

        if (HasSitesEnough(w))
        {
            return;
        }

        foreach (DefinitionId building in w.Roster.Plan.Opening)
        {
            if (!w.MayPlace(building) || IsStanding(w, building) || !_placement.HasSiteFor(w, building) || _placement.IsStationSearchResting(w, building))
            {
                continue;
            }

            // The Stations come first: without them the Side may never afford Housing.
            if (w.Match.Definitions.GetBuilding(building).StationGood == null
                && HousingDue(w) is BuildingRecord urgent && !WaitsForSlowStep(w, urgent, building) && _placement.TryPlaceNearHq(w, urgent.Id, w.Hq))
            {
                return;
            }

            if (!WaitsForStation(w, w.Match.Definitions.GetBuilding(building)))
            {
                PlaceOpeningBuilding(w, building);
            }

            return;
        }

        IsOpeningComplete = true;

        // An Oath to build comes first: its time runs, and it wants no more than it takes.
        if (_oaths.BuildingToAdd(w) is DefinitionId sworn && _placement.TryPlaceNearHq(w, sworn, w.Hq))
        {
            return;
        }

        // Save up for Housing too, unless it has no spot: nobody else arrives without it.
        if (HousingDue(w) is BuildingRecord home && (_placement.TryPlaceNearHq(w, home.Id, w.Hq) || !w.CanAfford(home.Cost)))
        {
            return;
        }

        if (ShelterDue(w) is BuildingRecord shelter && _placement.TryPlaceNearHq(w, shelter.Id, w.Hq))
        {
            return;
        }

        if (TryExpand(w, whileSaving: true) || TickHeroBuilding(w))
        {
            return;
        }

        if (TickSecondHq(w, hasFullReserve))
        {
            return;
        }

        TryExpand(w, whileSaving: false);
    }

    /// <summary>Places the first expansion that is due, of those the plan adds even <paramref name="whileSaving"/> or of all; true when it placed one.</summary>
    private bool TryExpand(BotWorld w, bool whileSaving)
    {
        GoodAmounts stockpile = w.Stockpile;
        foreach (BotExpansionRecord expansion in w.Roster.Plan.Expansions)
        {
            if ((expansion.WhileSaving || !whileSaving) && IsExpansionDue(w, expansion, stockpile) && _placement.TryPlaceNearHq(w, expansion.Building, w.Hq))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when every step of the opening its Faction can take is done; one that needs a Deposit to stand on doesn't count.</summary>
    internal static bool HasOpening(BotWorld w)
    {
        foreach (DefinitionId building in w.Roster.Plan.Opening)
        {
            if (w.MayPlace(building) && !IsStanding(w, building) && !w.RunsOnlyOnDeposits(building))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when that step of the opening is done: the building stands, or a Station serves its Deposits.</summary>
    private static bool IsStanding(BotWorld w, DefinitionId building) =>
        w.Match.Definitions.GetBuilding(building).StationGood is DefinitionId good
            ? w.HasActiveOrBuildingStationServingDeposits(good)
            : w.CountBuildings(building) > 0;

    /// <summary>
    /// True when <paramref name="next"/> could use up a Good whose own Station is still a Construction site. Where Goods lie in stores that one could then never be finished, and
    /// nothing after it either. With as much left over as it takes, besides what other sites still get, there is no need to wait.
    /// </summary>
    private static bool WaitsForStation(BotWorld w, BuildingRecord next) =>
        w.Match.Stores is LocalStores stores && next.Cost.Any(cost => next.StationGood != cost.Good && !BringsIn(w, cost.Good)
            && w.Buildings.Any(building => building is { IsAlive: true, IsUnderConstruction: true } && w.StationGoodOf(building) == cost.Good)
            && w.Stockpile[cost.Good] - w.Buildings.Sum(building => stores.SiteLacks(building.Id, cost.Good)) < 2 * cost.Amount);

    private void PlaceOpeningBuilding(BotWorld w, DefinitionId building)
    {
        if (w.Match.Definitions.GetBuilding(building).StationGood is DefinitionId good)
        {
            _placement.TryPlaceResourceStation(w, building, good);
        }
        else
        {
            _placement.TryPlaceNearHq(w, building, w.Hq, mayScout: true);
        }
    }

    private bool IsExpansionDue(BotWorld w, BotExpansionRecord expansion, GoodAmounts stockpile)
    {
        BotRoster roster = w.Roster;
        if (!w.MayPlace(expansion.Building) || w.CountBuildings(expansion.Building) >= expansion.MaxCount)
        {
            return false;
        }

        BuildingRecord building = w.Match.Definitions.GetBuilding(expansion.Building);
        bool wanted = building.Arrivals is ArrivalRecord arrivals ? w.Match.HasRoomFor(w.Side, arrivals.Unit)
            : building.IsProductionBuilding || building.Retrains.Count > 0
            ? CanStockMoreFighters(w, building, stockpile)
            : w.Match.Definitions.RecipesOf(building.Id).Any(recipe => IsShortForFighters(roster, recipe.MainGood, stockpile) && _placement.HasSiteFor(w, recipe));
        return wanted && w.CanSpend(building.Cost) && stockpile.Covers(expansion.MinStockpile);
    }

    /// <summary>True when the Stockpile lacks <paramref name="good"/> to build the next fighters or to fill one's Magazine.</summary>
    internal static bool IsShortForFighters(BotRoster roster, DefinitionId good, GoodAmounts stockpile) =>
        stockpile[good] < NeededForFighters(roster, good);

    /// <summary>How much of <paramref name="good"/> the Stockpile should hold: the plan's number of fighters' costs, or one full Magazine when that is more.</summary>
    private static int NeededForFighters(BotRoster roster, DefinitionId good) =>
        SimMath.Max(roster.FighterCostIn(good) * roster.Plan.StockedFighterCosts, roster.MagazineOf(good));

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
