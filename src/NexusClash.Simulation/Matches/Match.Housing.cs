using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Housing and arrivals: the Unit cap a Side's Housing gives it, and the Units its buildings bring for
/// free, in each building's slot of the Side phase. No Good and no cap slot is taken beforehand: the
/// first building due takes the last place, and the others wait.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// The most Units <paramref name="side"/> may have now: the Housing of its finished buildings added
    /// up, at most its Faction's <see cref="FactionRecord.UnitCap"/>, or that of its Tier in a Match mode with those. A Faction without Housing has that cap always.
    /// </summary>
    public int UnitCapOf(SideId side)
    {
        FactionRecord faction = FactionOf(side);
        int most = HighestUnitCapOf(side);
        if (!Definitions.HasHousing(faction))
        {
            return most;
        }

        return SimMath.Min(BedsOf(side), most);
    }

    /// <summary>The Housing of <paramref name="side"/>'s finished buildings added up.</summary>
    private int BedsOf(SideId side)
    {
        int housing = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsAlive && !building.IsUnderConstruction)
            {
                housing += HousingOf(building);
            }
        }

        return housing;
    }

    /// <summary>The highest cap <paramref name="side"/> can have now, with all the Housing in the world: that of its Faction, or of its Tier.</summary>
    internal int HighestUnitCapOf(SideId side) => TierOf(side)?.UnitCap ?? FactionOf(side).UnitCap;

    /// <summary>The highest cap <paramref name="side"/> can have as far as everyone knows: that of its Faction, or of the Tier it was last heard to reach.</summary>
    internal int HeardUnitCapOf(SideId side) => TierStateOf(side) is { } state ? RightsOf(side).Tiers[state.Heard].UnitCap : FactionOf(side).UnitCap;

    private void TickArrivals(BuildingState building)
    {
        if (building.Arrivals is not ArrivalState arrivals
            || !building.IsOperational
            || building.Conditions.WorkFactor <= 0f
            || Definitions.GetBuilding(building.Definition).Arrivals is not ArrivalRecord record
            || !HasRoomFor(building.Side, record.Unit)
            || !HasFood(building.Side)
            || ArrivalSpeedOf(building.Side) is not (> 0f and float speed))
        {
            return;
        }

        PayForArrival(building, arrivals, record);
        if (arrivals.Advance(TickRate.TickSeconds * CrankFactorOf(building) * speed, record.Seconds))
        {
            if (!TryArriveAtHero(building, record.Unit))
            {
                SpawnBeside(building, record.Unit);
            }
        }
    }

    /// <summary>
    /// How fast newcomers come to <paramref name="side"/>, as its mood has it. A Side with fewer Workers than a match begins with gets some at the usual speed however
    /// low its mood is: with too few to stock a shelf or grant a wish it could never lift that again.
    /// </summary>
    private float ArrivalSpeedOf(SideId side)
    {
        if (MoodStepOf(side) is not MoodStepRecord step)
        {
            return 1f;
        }

        return step.ArrivalSpeed <= 0f && CountWorkers(side) < SimMath.Max(1, Mode.OpeningWorkers) ? FactionOf(side).Mood![MoodStep.Normal].ArrivalSpeed : step.ArrivalSpeed;
    }

    private int CountWorkers(SideId side)
    {
        int count = 0;
        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                count += unit.Side == side && unit is { IsAlive: true, Gathering: not null, Hero: null } ? 1 : 0;
            }
        }

        return count;
    }
}
