using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>What Workers get at a Deposit: its own Good out of its Yield, or that of a Station which gathers around any Deposit and leaves the Yield alone.</summary>
public sealed partial class Match
{
    /// <summary>True when there is something to gather at <paramref name="deposit"/>: it has Yield left and isn't only a place to build on.
    /// An empty one that will grow back counts as gone until it does, also for a Station that only gathers around it.</summary>
    internal bool IsGatherable(DepositState deposit) => !deposit.IsDepleted && GatherSpeedAt(deposit) > 0f;

    /// <summary><see cref="IsGatherable(DepositState)"/> for the Workers of <paramref name="side"/>, for whom a card may let an empty Deposit count as one, if nobody has built on it.</summary>
    internal bool IsGatherableBy(SideId side, DepositState deposit) =>
        IsGatherable(deposit) || (deposit.IsDepleted && EmptyDepositSpeedOf(side) > 0f && GatherSpeedAt(deposit) > 0f);

    /// <summary>
    /// How fast Workers gather the Good of <paramref name="deposit"/>, as a share of their usual speed; 0 when they can't. In a mode with
    /// an economy whoever builds on a Deposit has it to itself. A fill has its own pace (<see cref="FillRecord.SecondsToRemove"/>), and nobody gathers what gives nothing.
    /// </summary>
    private float GatherSpeedAt(DepositState deposit)
    {
        float speed = UsualGatherSpeedAt(deposit);
        return speed > 0f && Mode.Economy != null && IsBuiltOver(deposit) ? 0f : speed;
    }

    private float UsualGatherSpeedAt(DepositState deposit) => deposit.Fill == null ? Environment.GatherSpeedOf(deposit.Good) : deposit.MaxYield > 0 ? 1f : 0f;

    /// <summary>
    /// How long one Worker takes at <paramref name="deposit"/> for the next of the <paramref name="good"/>, or the next <paramref name="times"/> from a Station that is
    /// Bigger. A load of <paramref name="capacity"/> takes it as long as any other, but a piece of a fill says how long all of it takes.
    /// </summary>
    private static float SecondsPerUnitAt(DepositState deposit, DefinitionId good, GatheringRecord worker, int times, int capacity) => deposit.Fill is FillRecord fill && good == deposit.Good
        ? fill.SecondsToRemove / deposit.MaxYield
        : SimMath.Max(0.1f, worker.FillSeconds) * times / capacity;

    private bool IsBuiltOver(DepositState deposit)
    {
        System.Numerics.Vector2 half = deposit.Footprint * 0.5f;
        return OverlapsPlace(deposit.Position, half.X, half.Y) || BuildingsOver(deposit).Exists(building => building.IsAlive);
    }

    /// <summary>What a Worker of <paramref name="station"/> gets at <paramref name="deposit"/>; the Deposit's own Good once the Station is gone.</summary>
    internal DefinitionId GoodGatheredAt(EntityId station, DepositState deposit) =>
        _buildingsById.TryGetValue(station, out BuildingState? building) && Definitions.GetBuilding(building.Definition) is { GathersAroundDeposits: true, StationGood: DefinitionId good } ? good : deposit.Good;

    /// <summary>How much a Worker takes from a Deposit before it goes back to <paramref name="station"/>: more for a Bigger one.</summary>
    private int LoadFrom(EntityId station, GatheringRecord worker)
    {
        int full = SimMath.Max(1, worker.CarryCapacity);
        if (!_buildingsById.TryGetValue(station, out BuildingState? building))
        {
            return full;
        }

        return (Definitions.GetBuilding(building.Definition).StationLoad is > 0 and int load ? SimMath.Min(load, full) : full) * TimesOf(building);
    }

    /// <summary>
    /// How much <paramref name="unit"/> brings back at a time; 0 when it never carries anything. For one with a cargo the Station it works for says
    /// when that takes the Good, else whichever of its Side would, wherever it was sent since.
    /// </summary>
    internal int CargoCapacityOf(UnitState unit)
    {
        UnitRecord record = Definitions.GetUnit(unit.Definition);
        if (record.Gathering is not GatheringRecord gathering || unit.Gathering is not GatheringState job)
        {
            return record.Stealing?.Amount ?? (unit.Hero == null ? 0 : HeroRecordOf(unit).EffectOf<PassiveHauling>()?.Capacity ?? 0);
        }

        bool isAtWork = _buildingsById.TryGetValue(job.Station, out BuildingState? workplace) && Definitions.GetBuilding(workplace.Definition).StationGood == job.CargoType;
        if (job.CargoAmount == 0 || isAtWork)
        {
            return SimMath.Max(LoadFrom(job.Station, gathering), job.CargoAmount);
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
