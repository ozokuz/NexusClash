using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Plays <paramref name="Card"/> on what it is for: on <paramref name="Good"/>, on the building nearest the Glade of <paramref name="Whose"/> that makes something, on that Side itself, or on the whole world. One without a time of its own works for the rest of the match.</summary>
public sealed record PlayCardFor(CardRecord Card, Whose Whose, DefinitionId? Good) : EventEffect
{
    internal override IEnumerable<CardRecord> Cards => [Card];

    internal override IEnumerable<GoodAmount> Goods => Card.Effects.Select(effect => effect.Makes).OfType<GoodAmount>();

    internal override void Apply(IEventHost host, ContestResult result) => host.PlayCardFor(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode)
    {
        Card.RequireSane(owner);
        Require((mode.Economy != null || Card.Effects.All(effect => effect.WorksWithoutEconomy)) && System.Enum.IsDefined(Whose) && (Card.Target == CardTargetKind.Good) == (Good != null)
            && Card.Target is not (CardTargetKind.RivalPlace or CardTargetKind.Ground), owner);
    }
}
