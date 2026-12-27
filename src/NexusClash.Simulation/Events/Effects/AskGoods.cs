using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Takes <paramref name="Amount"/> of <paramref name="Good"/> out of the stores of whoever gave the answer, or of what it has most of when that is null. Where they don't have it, <paramref name="Otherwise"/> happens.</summary>
public sealed record AskGoods(DefinitionId? Good, int Amount, ValueList<EventEffect> Otherwise) : EventEffect
{
    internal override IEnumerable<EventEffect> WithParts() => Otherwise.SelectMany(part => part.WithParts()).Prepend(this);

    internal override void Apply(IEventHost host, ContestResult result) => host.AskGoods(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Amount >= 1, owner);
}
