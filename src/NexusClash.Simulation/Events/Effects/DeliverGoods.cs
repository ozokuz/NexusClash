using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// Somebody brings the winner <paramref name="Amount"/> of <paramref name="Good"/> every <paramref name="EverySeconds"/>, straight to its HQ, <paramref name="Times"/> times or, for 0, for the rest of the match. The first time is one such while away.
/// </summary>
public sealed record DeliverGoods(DefinitionId Good, int Amount, int EverySeconds, int Times) : EventEffect
{
    internal override IEnumerable<GoodAmount> Goods => [new GoodAmount(Good, Amount)];

    internal override EventEffect Broken(int percent) => this with { Amount = PartOf(Amount, percent) };

    internal override void Apply(IEventHost host, ContestResult result) => host.Deliver(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Amount >= 1 && EverySeconds >= 1 && Times >= 0, owner);
}
