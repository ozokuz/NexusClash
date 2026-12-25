using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>What Workers get at a Deposit: its own Good out of its Yield, or that of a Station which gathers around any Deposit and leaves the Yield alone.</summary>
public sealed partial class Match
{
    /// <summary>True when there is something to gather at <paramref name="deposit"/>: it has Yield left and isn't only a place to build on.
    /// An empty one that will grow back counts as gone until it does, also for a Station that only gathers around it.</summary>
    internal bool IsGatherable(DepositState deposit) => !deposit.IsDepleted && Environment.GatherSpeedOf(deposit.Good) > 0f;

    /// <summary>What a Worker of <paramref name="station"/> gets at <paramref name="deposit"/>; the Deposit's own Good once the Station is gone.</summary>
    internal DefinitionId GoodGatheredAt(EntityId station, DepositState deposit) =>
        _buildingsById.TryGetValue(station, out BuildingState? building) && Definitions.GetBuilding(building.Definition) is { GathersAroundDeposits: true, StationGood: DefinitionId good } ? good : deposit.Good;

    /// <summary>How much a Worker takes from a Deposit before it goes back to <paramref name="station"/>.</summary>
    private int LoadFrom(EntityId station, GatheringRecord worker)
    {
        int full = SimMath.Max(1, worker.CarryCapacity);
        return _buildingsById.TryGetValue(station, out BuildingState? building) && Definitions.GetBuilding(building.Definition).StationLoad is > 0 and int load
            ? SimMath.Min(load, full)
            : full;
    }

    /// <summary>
    /// How much <paramref name="unit"/> brings back at a time; 0 when it never carries anything. For one with a cargo the Station of its Side
    /// that takes that Good says, wherever it was sent since.
    /// </summary>
    internal int CargoCapacityOf(UnitState unit)
    {
        UnitRecord record = Definitions.GetUnit(unit.Definition);
        if (record.Gathering is not GatheringRecord gathering || unit.Gathering is not GatheringState job)
        {
            return record.Stealing?.Amount ?? (unit.Hero == null ? 0 : HeroRecordOf(unit).EffectOf<PassiveHauling>()?.Capacity ?? 0);
        }

        if (job.CargoAmount == 0)
        {
            return LoadFrom(job.Station, gathering);
        }

        int full = SimMath.Max(1, gathering.CarryCapacity);
        foreach (DefinitionId id in FactionOf(unit.Side).Buildings)
        {
            if (Definitions.GetBuilding(id) is { StationLoad: > 0 and int load } station && station.StationGood == job.CargoType)
            {
                full = SimMath.Min(full, load);
            }
        }

        return SimMath.Max(full, job.CargoAmount);
    }
}
