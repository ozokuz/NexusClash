using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>What Workers get at a Deposit: its own Good out of its Yield, or that of a Station which gathers around any Deposit and leaves the Yield alone.</summary>
public sealed partial class Match
{
    /// <summary>True when there is something to gather at <paramref name="deposit"/>: it has Yield left and isn't only a place to build on.
    /// An empty one that will grow back counts as gone until it does, also for a Station that only gathers around it.</summary>
    internal bool IsGatherable(DepositState deposit) => !deposit.IsDepleted && GatherSpeedAt(deposit) > 0f;

    /// <summary><see cref="IsGatherable(DepositState)"/> for the Workers of <paramref name="side"/>, for whom a card may let an empty Deposit count as one, if nobody has built on it.</summary>
    private bool IsGatherableBy(SideId side, DepositState deposit) =>
        IsGatherable(deposit) || (deposit.IsDepleted && EmptyDepositSpeedOf(side) > 0f && GatherSpeedAt(deposit) > 0f);

    /// <summary>
    /// How fast Workers gather the Good of <paramref name="deposit"/>, as a share of their usual speed; 0 when they can't. In a mode with
    /// an economy whoever builds on a Deposit has it to itself.
    /// </summary>
    private float GatherSpeedAt(DepositState deposit)
    {
        float speed = Environment.GatherSpeedOf(deposit.Good);
        return speed > 0f && Mode.Economy != null && IsBuiltOver(deposit) ? 0f : speed;
    }

    private bool IsBuiltOver(DepositState deposit)
    {
        System.Numerics.Vector2 half = Settings.DepositFootprint * 0.5f;
        return OverlapsPlace(deposit.Position, half.X, half.Y) || BuildingsOver(deposit).Exists(building => building.IsAlive);
    }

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
}
