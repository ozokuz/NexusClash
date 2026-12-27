using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Whoever came first gets <paramref name="Card"/>, which names the Good it won with (<see cref="ContestResult.Lot"/>). Nobody does when there is none.</summary>
public sealed record GiveMedal(CardRecord Card) : EventEffect
{
    internal override IEnumerable<CardRecord> Cards => [Card];

    internal override void Apply(IEventHost host, ContestResult result)
    {
        if (result.Lot is { } lot && result.Standings.Count > 0)
        {
            host.PlayCard(Card, result.Standings[0].Side, lot.Good);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode)
    {
        Card.RequireSane(owner);
        Require(mode.Economy != null && Card.Target == CardTargetKind.OwnSide, owner);
    }
}
