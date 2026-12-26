using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// The winner has <paramref name="Card"/> for <paramref name="Seconds"/> seconds. Then the rival with most Credits has to buy it for <paramref name="Price"/>, and has it for as long, and so on, each time for <paramref name="FallsPerMille"/> thousandths of the price before.
/// <paramref name="Hands"/> Sides have it in all, with the winner. The last one gets nothing for it and pays <paramref name="Fine"/>.
/// </summary>
public sealed record PassStarOn(CardRecord Card, int Seconds, int Hands, int Price, int FallsPerMille, int Fine) : EventEffect
{
    internal override IEnumerable<CardRecord> Cards => [Card];

    internal override void Apply(IEventHost host, ContestResult result) => host.PassStarOn(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode)
    {
        Card.RequireSane(owner);
        Require(mode is { Economy: not null, Glades: not null } && Card.Target == CardTargetKind.OwnSide && Card.Seconds == Seconds && Hands >= 1 && Price >= 0 && FallsPerMille is >= 0 and <= 1000 && Fine >= 0, owner);
    }
}
