using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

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
}
