using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Where Goods lie in stores and people live, gets what the Side lacks and its plan doesn't name: what a Shelter costs or a Construction site waits for, a meal where nothing grows wild, what its people breathe,
/// and what a factory burns or melts. The Bot builds the chain for it (<see cref="SupplyChains"/>), and staffs it only until there is enough.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>How often the Bot thinks about its supply: nothing in it changes fast.</summary>
    private const int SupplyLookSeconds = 5;

    /// <summary>What is left to build for the supply, in order.</summary>
    private readonly List<DefinitionId> _supplySteps = [];

    /// <summary>How much of each Good of the supply has to lie in store.</summary>
    private readonly Dictionary<DefinitionId, int> _supplyGoods = [];

    /// <summary>The Goods there is enough of: twice what has to lie in store did, or as much as the HQ takes, and nobody gathers or makes them until less than that is left.</summary>
    private readonly HashSet<DefinitionId> _enough = [];

    /// <summary>The Goods that what its people eat takes, itself and those for its buildings too; none where food grows wild.</summary>
    private readonly HashSet<DefinitionId> _foodChain = [];

    private long _nextSupplyLook;

    /// <summary>When it looks for a site for the supply again: a search that found none finds none a moment later either.</summary>
    private long _nextSupplySite;

    /// <summary>Looks again at what the Side lacks, now and then, and at what it has enough of.</summary>
    private void PlanSupply(BotWorld w)
    {
        if (w.Match.Stores == null)
        {
            return;
        }

        if (w.Match.Tick >= _nextSupplyLook)
        {
            _nextSupplyLook = w.Match.Tick + (SupplyLookSeconds * TickRate.TicksPerSecond);
            _supplySteps.Clear();
            _supplyGoods.Clear();
            _foodChain.Clear();
            SupplyChains chains = new(w);
            if (IsOpeningComplete || IsShortOfFood(w))
            {
                AddFood(w, chains);
            }

            if (ShelterDue(w) is BuildingRecord shelter)
            {
                foreach (GoodAmount cost in shelter.Cost)
                {
                    AddSupply(w, chains, cost.Good, cost.Amount);
                }
            }

            foreach (BuildingState building in w.Buildings)
            {
                BuildingRecord record = w.Match.Definitions.GetBuilding(building.Definition);
                foreach (GoodAmount cost in building.IsUnderConstruction ? record.Cost : [])
                {
                    if (w.Match.Stores.SiteLacks(building.Id, cost.Good) is > 0 and int lacks)
                    {
                        AddSupply(w, chains, cost.Good, lacks);
                    }
                }

                if (record.AirSupply is AirSupplyRecord air)
                {
                    AddSupply(w, chains, air.Good, w.Tuning.SupplyStock);
                }

                foreach (GoodAmount input in building.IsOperational ? w.Match.ActiveRecipeOf(building)?.Inputs ?? [] : [])
                {
                    AddSupply(w, chains, input.Good, w.Tuning.SupplyStock);
                }
            }

            if (IsOpeningComplete && !IsShortOfFood(w) && w.CountLiveUnits(unit => unit.Gathering != null) > w.Match.Mode.OpeningWorkers)
            {
                AddBill(w, chains);
            }
        }

        foreach (DefinitionId good in w.Match.Stores.Goods)
        {
            int needed = NeededOf(w, good);
            int have = w.Stockpile[good];
            if (have >= 2 * needed || (have >= needed && w.Hq is BuildingState hq && w.Match.Stores.RoomToBring(hq.Id, good, []) <= 0))
            {
                _enough.Add(good);
            }
            else if (have < needed)
            {
                _enough.Remove(good);
            }
        }
    }

    /// <summary>The food that takes the fewest buildings, for a Side that finds none growing wild.</summary>
    private void AddFood(BotWorld w, SupplyChains chains)
    {
        if (w.Match.FoodOf(w.Side) is not FoodState food || w.Match.FactionOf(w.Side).NeedFor(NeedKind.Food) is not NeedRecord need
            || WildFood(w).Any(wild => w.HasActiveOrBuildingStationServingDeposits(wild.Good) || w.NearestAvailableDeposits(wild.Good, 1).Count > 0))
        {
            return;
        }

        DefinitionId? easiest = null;
        int fewest = int.MaxValue;
        foreach (GoodAmount choice in need.Choices)
        {
            if (chains.StepsTo(choice.Good, []) is { } steps && steps.Count < fewest)
            {
                (easiest, fewest) = (choice.Good, steps.Count);
            }
        }

        if (easiest is DefinitionId meal)
        {
            AddSupply(w, chains, meal, w.Tuning.SupplyStock + (2 * food.Eaters));
            _foodChain.UnionWith(_supplyGoods.Keys);
        }
    }

    private void AddSupply(BotWorld w, SupplyChains chains, DefinitionId good, int amount)
    {
        Dictionary<DefinitionId, int> goods = [];
        if (chains.StepsTo(good, goods) is not { } steps)
        {
            return;
        }

        _supplySteps.AddRange(steps.Where(step => !_supplySteps.Contains(step)));
        goods[good] = amount;
        foreach ((DefinitionId each, int needed) in goods)
        {
            _supplyGoods[each] = SimMath.Max(_supplyGoods.GetValueOrDefault(each), SimMath.Max(needed, w.Tuning.SupplyStock));
        }
    }

    /// <summary>How much of <paramref name="good"/> has to lie in store: a lot of what the plan names, a small stock of all else.</summary>
    private int NeededOf(BotWorld w, DefinitionId good) =>
        IsPlanned(w, good) ? SimMath.Max(w.Tuning.PlannedStock, _supplyGoods.GetValueOrDefault(good)) : _supplyGoods.GetValueOrDefault(good, w.Tuning.SupplyStock);

    /// <summary>True for a Good that a Station of the plan's opening gathers.</summary>
    private static bool IsPlanned(BotWorld w, DefinitionId good) => w.Roster.Plan.Opening.Any(id => w.Match.Definitions.GetBuilding(id).StationGood == good);

    /// <summary>True while nobody has to gather <paramref name="good"/>, because enough of it lies in store. Wild food has a rule of its own.</summary>
    private bool HasEnoughOf(BotWorld w, DefinitionId good) => w.Match.Stores != null && _enough.Contains(good) && WildFood(w).All(wild => wild.Good != good);

    /// <summary>True when the supply lacks <paramref name="good"/>, so that a factory for it gets a crew although no fighter takes it.</summary>
    private bool IsShortForSupply(DefinitionId good) => _supplyGoods.ContainsKey(good) && !_enough.Contains(good);

    /// <summary>Places the next building of the supply; true when it placed one. One at a time, and never with the last of a Good that nobody brings in yet.</summary>
    private bool TryPlaceSupply(BotWorld w)
    {
        if (_supplySteps.Count == 0 || w.Match.Tick < _nextSupplySite || w.Buildings.Any(building => building is { IsAlive: true, IsUnderConstruction: true } && IsForSupply(w, building.Definition)))
        {
            return false;
        }

        foreach (DefinitionId step in _supplySteps)
        {
            BuildingRecord building = w.Match.Definitions.GetBuilding(step);
            if (IsStanding(w, step) || building.Cost.Any(cost => w.Stockpile[cost.Good] < 2 * cost.Amount && !BringsIn(w, cost.Good)))
            {
                continue;
            }

            if (building.StationGood is DefinitionId good ? _placement.TryPlaceResourceStation(w, step, good) : _placement.TryPlaceNearHq(w, step, w.Hq))
            {
                _nextSupplyLook = 0;
                return true;
            }

            _nextSupplySite = w.Match.Tick + (SupplyLookSeconds * TickRate.TicksPerSecond);
        }

        return false;
    }

    /// <summary>True for a Station or a factory that the plan doesn't name.</summary>
    private static bool IsForSupply(BotWorld w, DefinitionId building) =>
        (w.Match.Definitions.GetBuilding(building).StationGood != null || w.Match.Definitions.RecipesOf(building).Count > 0)
        && !w.Roster.Plan.Opening.Contains(building) && !w.Roster.Plan.Expansions.Any(each => each.Building == building);
}
