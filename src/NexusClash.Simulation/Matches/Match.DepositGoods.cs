using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>What Workers get at a Deposit: its own Good out of its Yield, or that of a Station which gathers around any Deposit and leaves the Yield alone.</summary>
public sealed partial class Match
{
    /// <summary>What a Worker of <paramref name="station"/> gets at <paramref name="deposit"/>; the Deposit's own Good once the Station is gone.</summary>
    internal DefinitionId GoodGatheredAt(EntityId station, DepositState deposit) =>
        _buildingsById.TryGetValue(station, out BuildingState? building) && Definitions.GetBuilding(building.Definition) is { GathersAroundDeposits: true, StationGood: DefinitionId good } ? good : deposit.Good;
}
