using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Plays <paramref name="Card"/> on each of the Goods the event was about, for everybody.</summary>
public sealed record PlayCardOnGoods(CardRecord Card) : EventEffect
{
    internal override IEnumerable<CardRecord> Cards => [Card];

    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (DefinitionId good in result.Goods)
        {
            host.PlayCard(Card, good);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode)
    {
        Card.RequireSane(owner);
        Require(mode.Economy != null && Card.Target == CardTargetKind.Good && Card.Seconds >= 1, owner);
    }
}
