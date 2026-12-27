using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary><paramref name="Count"/> Deposits of <paramref name="Good"/>, each with <paramref name="Yield"/>, lie open in the Glade, and anybody can work them. <paramref name="TakesCentre"/> when nothing is left of what stood in the middle.</summary>
public sealed record OpenDeposit(DefinitionId Good, int Yield, int Count, bool TakesCentre) : EventEffect
{
    internal override IEnumerable<GoodAmount> Goods => [new GoodAmount(Good, Yield)];

    internal override EventEffect Broken(int percent) => this with { Yield = PartOf(Yield, percent) };

    internal override bool NeedsMiddle => TakesCentre;

    internal override void Apply(IEventHost host, ContestResult result) => host.OpenDeposits(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && mode.Stores != null && Yield >= 1 && Count >= 1, owner);
}
