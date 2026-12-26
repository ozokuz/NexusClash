using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary><paramref name="Count"/> Deposits of <paramref name="Good"/>, each with <paramref name="Yield"/>, lie open where something stood in the middle. Anybody can work them.</summary>
public sealed record OpenDeposit(DefinitionId Good, int Yield, int Count) : EventEffect
{
    internal override IEnumerable<GoodAmount> Goods => [new GoodAmount(Good, Yield)];

    internal override void Apply(IEventHost host, ContestResult result) => host.OpenDeposits(result, Good, Yield, Count);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && mode.Stores != null && Yield >= 1 && Count >= 1, owner);
}
