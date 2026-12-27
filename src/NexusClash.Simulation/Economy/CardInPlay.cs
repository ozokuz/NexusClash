using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>What a card was played on. Which of these it names follows from its <see cref="CardRecord.Target"/>.</summary>
/// <param name="Building">A building, finished or not.</param>
/// <param name="Stake">A stake in the ground.</param>
/// <param name="Ground">A place on the Map.</param>
public readonly record struct CardTarget(EntityId Building = default, SideId? Side = null, DefinitionId? Good = null, EntityId Stake = default, Vector3? Ground = null)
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
        int stake = target.Stake.Value;
        bool isGround = target.Ground != null;
        Vector3 ground = target.Ground ?? default;
        walker.Walk(ref stake);
        walker.Walk(ref isGround);
        walker.Walk(ref ground);
        return new CardTarget(new EntityId(building), side == NoSide ? null : (SideId)side, good, new EntityId(stake), isGround ? ground : null);
    }
}

/// <summary>A card that works on its target, or is about to. Who played it is no part of it: that may be a secret, and is kept where the card came from.</summary>
/// <param name="StartsAt">The first tick in which it works; until then it only shows.</param>
/// <param name="EndsAt">The first tick in which it no longer does; <see cref="long.MaxValue"/> for one that something has to end.</param>
public sealed record CardInPlay(EntityId Id, DefinitionId Card, CardTarget Target, long StartsAt, long EndsAt)
{
    /// <summary>The first tick in which its aftermath is over too.</summary>
    public long GoneAt { get; init; } = EndsAt;

    /// <summary>How many pieces its <see cref="MovePrice"/> adds to the Shelf the price goes by now, below 0 for fewer; for a <see cref="FreezePrice"/> the whole Shelf it goes by.</summary>
    public int Imagined { get; init; }

    /// <summary>How often it still does something before that ends it; 0 for a card that doesn't count.</summary>
    public int UsesLeft { get; init; }

    /// <summary>The Good its owner named for it; null before that and for a card that asks for none.</summary>
    public DefinitionId? Named { get; init; }

    /// <summary>The first tick in which its owner may name another.</summary>
    public long NextNamingAt { get; init; }

    /// <summary>The buildings its owner chose for it, in the order it did.</summary>
    public ValueList<EntityId> Chosen { get; init; } = [];

    /// <summary>How far somebody has got with what ends it (<see cref="EndWhenRead"/>), in parts of which a tick of a Worker adds as many as a Hero needs seconds, and one of a Hero as many as a Worker needs.</summary>
    public int Read { get; init; }

    public bool WorksAt(long tick) => StartsAt <= tick && tick < EndsAt;

    internal static CardInPlay Walk(IStateWalker walker, CardInPlay? card)
    {
        int id = card?.Id.Value ?? 0;
        DefinitionId named = card?.Card ?? default;
        var target = CardTarget.Walk(walker, card?.Target ?? default);
        long startsAt = card?.StartsAt ?? 0;
        long endsAt = card?.EndsAt ?? 0;
        walker.Walk(ref id);
        walker.Walk(ref named);
        walker.Walk(ref startsAt);
        walker.Walk(ref endsAt);
        long goneAt = card?.GoneAt ?? 0;
        int imagined = card?.Imagined ?? 0;
        int usesLeft = card?.UsesLeft ?? 0;
        walker.Walk(ref goneAt);
        walker.Walk(ref imagined);
        walker.Walk(ref usesLeft);
        DefinitionId? good = card?.Named;
        long nextNamingAt = card?.NextNamingAt ?? 0;
        int read = card?.Read ?? 0;
        walker.Walk(ref read);
        walker.Walk(ref good);
        walker.Walk(ref nextNamingAt);
        ValueList<EntityId> chosen = WalkChosen(walker, card?.Chosen ?? []);
        return card ?? new CardInPlay(new EntityId(id), named, target, startsAt, endsAt)
        {
            GoneAt = goneAt,
            Imagined = imagined,
            UsesLeft = usesLeft,
            Read = read,
            Named = good,
            NextNamingAt = nextNamingAt,
            Chosen = chosen,
        };
    }

    private static ValueList<EntityId> WalkChosen(IStateWalker walker, ValueList<EntityId> chosen)
    {
        int count = chosen.Count;
        walker.Walk(ref count);
        var walked = new EntityId[count];
        for (int i = 0; i < count; i++)
        {
            int id = i < chosen.Count ? chosen[i].Value : 0;
            walker.Walk(ref id);
            walked[i] = new EntityId(id);
        }

        return [.. walked];
    }
}
