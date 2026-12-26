using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Plays <paramref name="Card"/> on the Side of <paramref name="Whose"/> itself. So far that is always the winner.</summary>
public sealed record PlayCardFor(CardRecord Card, Whose Whose, DefinitionId? Good) : EventEffect
{
    internal override IEnumerable<CardRecord> Cards => [Card];

    internal override void Apply(IEventHost host, ContestResult result) => host.PlayCardFor(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode)
    {
        Card.RequireSane(owner);
        Require(mode.Economy != null && Card is { Seconds: >= 1, Target: CardTargetKind.OwnSide } && Whose == Whose.Winner && Good == null, owner);
    }
}
