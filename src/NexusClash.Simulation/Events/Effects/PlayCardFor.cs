using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Plays <paramref name="Card"/> on what it is for: on <paramref name="Good"/>, on the building nearest the Glade of <paramref name="Whose"/> that makes something, on that Side itself, or on the whole world.</summary>
public sealed record PlayCardFor(CardRecord Card, Whose Whose, DefinitionId? Good) : EventEffect
{
    internal override IEnumerable<CardRecord> Cards => [Card];

    internal override void Apply(IEventHost host, ContestResult result) => host.PlayCardFor(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => RequireCard(owner, mode);

    private void RequireCard(string owner, MatchModeRecord mode)
    {
        Card.RequireSane(owner);
        Require(mode.Economy != null && Card.Seconds >= 1 && System.Enum.IsDefined(Whose) && (Card.Target == CardTargetKind.Good) == (Good != null)
            && Card.Target is not (CardTargetKind.RivalPlace or CardTargetKind.Ground), owner);
    }
}
