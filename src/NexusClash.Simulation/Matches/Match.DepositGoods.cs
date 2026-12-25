using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>What Workers get at a Deposit: its own Good out of its Yield, or that of a Station which gathers around any Deposit and leaves the Yield alone.</summary>
public sealed partial class Match
{
    private DefinitionId GoodGatheredAt(EntityId station, DepositState deposit) =>
        Definitions.GetBuilding(_buildingsById[station].Definition) is { GathersAroundDeposits: true, StationGood: DefinitionId good } ? good : deposit.Good;
}
