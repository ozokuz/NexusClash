using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>What a card was played on. Which of these it names follows from its <see cref="CardRecord.Target"/>.</summary>
public readonly record struct CardTarget(EntityId Building = default, SideId? Side = null, DefinitionId? Good = null)
{
    internal static CardTarget Walk(IStateWalker walker, CardTarget target)
    {
        const int NoSide = -1;
        int building = target.Building.Value;
        int side = (int?)target.Side ?? NoSide;
        DefinitionId? good = target.Good;
        walker.Walk(ref building);
        walker.Walk(ref side);
        walker.Walk(ref good);
        return new CardTarget(new EntityId(building), side == NoSide ? null : (SideId)side, good);
    }
}

/// <summary>A card that works on its target, or is about to. Who played it is no part of it: that may be a secret, and is kept where the card came from.</summary>
/// <param name="StartsAt">The first tick in which it works; until then it only shows.</param>
/// <param name="EndsAt">The first tick in which it no longer does; <see cref="long.MaxValue"/> for one that something has to end.</param>
public sealed record CardInPlay(EntityId Id, DefinitionId Card, CardTarget Target, long StartsAt, long EndsAt)
{
    public bool WorksAt(long tick) => StartsAt <= tick && tick < EndsAt;

    internal static CardInPlay Walk(IStateWalker walker, CardInPlay? card)
    {
        int id = card?.Id.Value ?? 0;
        DefinitionId named = card?.Card ?? default;
        CardTarget target = CardTarget.Walk(walker, card?.Target ?? default);
        long startsAt = card?.StartsAt ?? 0;
        long endsAt = card?.EndsAt ?? 0;
        walker.Walk(ref id);
        walker.Walk(ref named);
        walker.Walk(ref startsAt);
        walker.Walk(ref endsAt);
        return card ?? new CardInPlay(new EntityId(id), named, target, startsAt, endsAt);
    }
}
