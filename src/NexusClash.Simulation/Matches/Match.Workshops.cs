using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Long shifts and Tools in a Match mode that has them (<see cref="WorkshopsRecord"/>). A long shift is a building's, but the rest it costs
/// is owed by each Unit that worked it (<see cref="UnitState.TicksToRest"/>), wherever that goes: a fresh crew works at once, and those sent
/// away come back as tired as they left. What people eat and enjoy meanwhile isn't decided here.
/// </summary>
public sealed partial class Match
{
    private OrderRejection SetLongShift(BuildingState building, bool isLong)
    {
        if (!CanWorkLongShift(building))
        {
            return OrderRejection.NoCrewToOverwork;
        }

        if (building.Works.IsLongShift == isLong)
        {
            return OrderRejection.AlreadySet;
        }

        building.Works.IsLongShift = isLong;
        return OrderRejection.None;
    }

    private OrderRejection SetTools(BuildingState building, bool usesTools)
    {
        if (!CanUseTools(building))
        {
            return OrderRejection.UsesNoTools;
        }

        if (building.Works.UsesTools == usesTools)
        {
            return OrderRejection.AlreadySet;
        }

        building.Works.UsesTools = usesTools;
        SizeTrays(building);
        return OrderRejection.None;
    }

    /// <summary>True for a building where people make something: a Turret's crew has no shifts.</summary>
    internal bool CanWorkLongShift(BuildingState building) =>
        Mode.Workshops != null && CrewOf(building) != null && (building.ProductionBuilding != null || Definitions.IsWorkshop(building.Definition));

    internal bool CanUseTools(BuildingState building) => Mode.Workshops?.Tools != null && Definitions.IsWorkshop(building.Definition);

    private GoodAmounts ToolsKeptAt(BuildingState building) =>
        building.Works.UsesTools && Mode.Workshops is { Tools: DefinitionId tools } rules ? [new GoodAmount(tools, rules.ToolsKept)] : [];

    /// <summary>What a long shift and the Tools of the batch at hand multiply the speed of <paramref name="building"/> by.</summary>
    private float WorkshopFactorOf(BuildingState building) => Mode.Workshops is WorkshopsRecord rules
        ? (building.Works.IsLongShift ? rules.LongShiftSpeed : 1f) * (building.Works.HasToolsNow ? rules.ToolsSpeed : 1f)
        : 1f;

    /// <summary>True when the next batch of a Cleaner <paramref name="building"/> needs one fuel less.</summary>
    private bool SavesFuelNow(BuildingState building, FactoryRecipeRecord recipe) =>
        building.Works.IsCleaner && recipe.Fuel != null && Mode.Workshops?.Cleaner is CleanerRecord rule && building.Works.BatchesSinceSaving + 1 >= rule.FuelSavedEvery;

    /// <summary>A batch of <paramref name="building"/> is paid for: Tools wear, new ones come out of the In-tray, and a Cleaner one counts towards its next saving.</summary>
    private void StartWorkshopBatch(BuildingState building, bool savesFuel)
    {
        if (Mode.Workshops is not WorkshopsRecord rules)
        {
            return;
        }

        WorksState works = building.Works;
        works.BatchesSinceSaving = savesFuel || !works.IsCleaner ? 0 : works.BatchesSinceSaving + 1;
        GoodsContext at = new(building.Id, building.Position) { Reach = GoodsReach.InTray };
        if (works.UsesTools && works.ToolBatches == 0 && rules.Tools is DefinitionId tools && Goods.TryCharge(building.Side, at, tools, 1))
        {
            works.TakeTools(rules.BatchesPerTools);
        }

        works.StartBatch();
    }

    /// <summary>True for one that owes rest in a building on a normal shift, where it does nothing until it has had it.</summary>
    internal static bool IsRestingIn(BuildingState building, UnitState unit) => unit.TicksToRest > 0 && !building.Works.IsLongShift && building.Turret == null;

    /// <summary>True when somebody is inside <paramref name="building"/> and all of them rest after a long shift.</summary>
    internal bool IsCrewResting(BuildingState building)
    {
        bool any = false;
        foreach (UnitState unit in _unitsInside)
        {
            if (unit.Inside == building.Id && IsOfCrew(unit) && CrewMemberOf(building, unit.Definition) != null)
            {
                if (!IsRestingIn(building, unit))
                {
                    return false;
                }

                any = true;
            }
        }

        return any;
    }

    /// <summary>
    /// Counts what everybody owes: a tick more for each tick a building on a long shift got on with them inside, a tick less for each they
    /// spend in another building or with nothing to do outside.
    /// </summary>
    private void TickShifts()
    {
        if (Mode.Workshops == null)
        {
            return;
        }

        foreach (UnitState unit in _unitsInside)
        {
            if (_buildingsById.TryGetValue(unit.Inside, out BuildingState? building) && building.Works is { IsLongShift: true, HasWorked: true })
            {
                unit.TicksToRest++;
            }
            else if (unit.TicksToRest > 0)
            {
                unit.TicksToRest--;
            }
        }

        foreach (UnitState unit in _units)
        {
            if (unit.TicksToRest > 0 && IsUnitIdle(unit.Id))
            {
                unit.TicksToRest--;
            }
        }
    }

    private int CountEmptyHeaps(SideId side, DefinitionId heap) =>
        _buildings.FindAll(building => building.Side == side && building.Definition == heap && building.IsAlive && !HoldsWaste(building)).Count;

    /// <summary>True for a heap with waste on it, which nobody can wish away.</summary>
    private bool HoldsWaste(BuildingState building) => _stores?.At(building.Id)?.Heap is GoodsStore heap && heap.TotalHeld() > 0;

    /// <summary>
    /// <paramref name="building"/> runs on other power than before, as its recipe or its size changed: its network is worked out again.
    /// <paramref name="usedNone"/> is asked before the change: what it used may not be known any more, as a Keyframe leaves it out.
    /// </summary>
    private void ForgetPowerUse(BuildingState building, bool usedNone)
    {
        if (Mode.Power == null)
        {
            return;
        }

        building.Power.Use = null;
        if (usedNone)
        {
            building.Power.Circuit = PowerUseOf(building).Circuit;
        }

        _powerNetworks.Remove(building.Side);
    }

    /// <summary>What buildings and Units keep about shifts, Tools and upgrades, in entity-id order. Nothing at all in a mode without them.</summary>
    private void WalkWorkshops(IStateWalker walker)
    {
        if (Mode.Workshops == null)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            building.Works.WalkWorkshop(walker);
        }

        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                int ticks = unit.TicksToRest;
                walker.Walk(ref ticks);
                unit.TicksToRest = ticks;
            }
        }
    }
}
