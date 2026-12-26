using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Plays <paramref name="Card"/> on the Side of <paramref name="Whose"/> itself. So far that is always the winner. One without a time of its own works for the rest of the match.</summary>
public sealed record PlayCardFor(CardRecord Card, Whose Whose, DefinitionId? Good) : EventEffect
{
    internal override IEnumerable<CardRecord> Cards => [Card];

    internal override IEnumerable<GoodAmount> Goods => Card.Effects.Select(effect => effect.Makes).OfType<GoodAmount>();

    internal override void Apply(IEventHost host, ContestResult result) => host.PlayCardFor(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode)
    {
        Card.RequireSane(owner);
        Require((mode.Economy != null || Card.Effects.All(effect => effect.WorksWithoutEconomy)) && Card.Target == CardTargetKind.OwnSide && Whose == Whose.Winner && Good == null, owner);
    }
}
