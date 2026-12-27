using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events;

/// <summary>A ring on the ground in which people don't fight, or fight only each other.</summary>
/// <param name="Until">The tick in which its last stone turns grey; 0 while its event is open.</param>
/// <param name="IsArena">True where those inside fight each other and nobody else; false for the white stones, where nobody fights.</param>
internal readonly record struct PeaceRing(EntityId Event, Vector3 Center, float Radius, long Until, bool IsArena)
{
    public bool Has(Vector3 position)
    {
        float x = position.X - Center.X;
        float z = position.Z - Center.Z;
        return (x * x) + (z * z) <= Radius * Radius;
    }
}

/// <summary>How many Carts <paramref name="Side"/> wants to bring <paramref name="Good"/> to <paramref name="Event"/>.</summary>
internal readonly record struct EventCarts(SideId Side, EntityId Event, DefinitionId Good, int Count);

/// <summary>What a Side learned at an event: something a Tier would have opened to it.</summary>
internal readonly record struct LearnedIdea(SideId Side, DefinitionId Idea);

/// <summary>
/// What Map events leave in a match with open country (<see cref="OpenCountryRecord"/>), beyond the contest that is on. Null in every other match, which walks none of it.
/// </summary>
internal sealed class LongEventState(int sides)
{
    /// <summary>
    /// What each Side won by events, and lost: the one place where a match keeps Renown (#212). The victory by Renown (#132) reads it here, or puts its own store in place of it behind <see cref="Match.RenownOf"/> and
    /// <see cref="IEventHost.GiveRenown"/>.
    /// </summary>
    public int[] Renown { get; } = new int[sides];

    /// <summary>Until when nobody from outside comes (<see cref="IEventHost.KeepAway"/>).</summary>
    public long NobodyComesUntil { get; set; }

    public List<PeaceRing> Rings { get; } = [];

    /// <summary>Who stands in the white stones and is under their protection, in Unit id order.</summary>
    public List<EntityId> Sheltered { get; } = [];

    /// <summary>Who stands in an arena.</summary>
    public List<EntityId> InArena { get; } = [];

    /// <summary>The Heroes that were beaten in an arena, until its contest hears of it, and those for whom it is closed.</summary>
    public List<EntityId> Beaten { get; } = [];

    public List<EntityId> Barred { get; } = [];

    /// <summary>What Sides were taught, in that order.</summary>
    public List<LearnedIdea> Learned { get; } = [];

    /// <summary>When each Unit last attacked, as long as that matters.</summary>
    public SortedDictionary<int, long> LastAttacks { get; } = [];

    public List<EventCarts> Carts { get; } = [];

    /// <summary>The neutral people of the event that went on after its Close.</summary>
    public List<EntityId> LeftWalkers { get; } = [];

    /// <summary>How often each event closed with nobody there.</summary>
    public SortedDictionary<DefinitionId, int> Unanswered { get; } = new(Comparer<DefinitionId>.Create((a, b) => string.CompareOrdinal(a.Value, b.Value)));

    /// <summary>The fields on which nothing grows, and until when.</summary>
    private readonly List<HeldUp> _spoiled = [];

    /// <summary>Who has a dry place at an event while a Storm is on, in the order the event gave them.</summary>
    public List<EntityId> Dry { get; } = [];

    public bool IsSpoiled(EntityId building, long tick) => _spoiled.Count > 0 && _spoiled.Exists(field => field.Building == building && field.Until > tick);

    public void Spoil(EntityId building, long until)
    {
        long before = _spoiled.Find(field => field.Building == building).Until;
        _spoiled.RemoveAll(field => field.Building == building);
        _spoiled.Add(new HeldUp(building, System.Math.Max(before, until)));
    }

    /// <summary>Forgets what is over.</summary>
    public void Tidy(long tick) => _spoiled.RemoveAll(field => field.Until <= tick);

    public void Walk(IStateWalker walker)
    {
        long until = NobodyComesUntil;
        walker.Walk(ref until);
        NobodyComesUntil = until;
        for (int i = 0; i < Renown.Length; i++)
        {
            walker.Walk(ref Renown[i]);
        }

        Match.WalkList<PeaceRing>(walker, Rings, ring =>
        {
            (EntityId mapEvent, Vector3 center, float radius, long until, bool isArena) = ring;
            walker.Walk(ref mapEvent);
            walker.Walk(ref center);
            walker.Walk(ref radius);
            walker.Walk(ref until);
            walker.Walk(ref isArena);
            return new PeaceRing(mapEvent, center, radius, until, isArena);
        });
        WalkIds(walker, Sheltered);
        WalkIds(walker, InArena);
        WalkIds(walker, LeftWalkers);
        WalkPairs(walker, LastAttacks, (ref int unit) => walker.Walk(ref unit), (ref long at) => walker.Walk(ref at));
        WalkPairs(walker, Unanswered, (ref DefinitionId id) => walker.Walk(ref id), (ref int times) => walker.Walk(ref times));
        Match.WalkList<EventCarts>(walker, Carts, carts =>
        {
            (SideId side, EntityId mapEvent, DefinitionId good, int count) = carts;
            walker.Walk(ref side);
            walker.Walk(ref mapEvent);
            walker.Walk(ref good);
            walker.Walk(ref count);
            return new EventCarts(side, mapEvent, good, count);
        });
        Match.WalkList<HeldUp>(walker, _spoiled, field =>
        {
            (EntityId building, long until) = field;
            walker.Walk(ref building);
            walker.Walk(ref until);
            return new HeldUp(building, until);
        });
        WalkIds(walker, Dry);
        WalkIds(walker, Beaten);
        WalkIds(walker, Barred);
        Match.WalkList<LearnedIdea>(walker, Learned, learned =>
        {
            (SideId side, DefinitionId idea) = learned;
            walker.Walk(ref side);
            walker.Walk(ref idea);
            return new LearnedIdea(side, idea);
        });
    }

    private delegate void WalkOne<T>(ref T value);

    private static void WalkIds(IStateWalker walker, List<EntityId> ids) => Match.WalkList<EntityId>(walker, ids, id =>
    {
        walker.Walk(ref id);
        return id;
    });

    private static void WalkPairs<TKey, TValue>(IStateWalker walker, SortedDictionary<TKey, TValue> all, WalkOne<TKey> walkKey, WalkOne<TValue> walkValue)
        where TKey : notnull
    {
        List<KeyValuePair<TKey, TValue>> pairs = [.. all];
        Match.WalkList<KeyValuePair<TKey, TValue>>(walker, pairs, pair =>
        {
            (TKey key, TValue value) = (pair.Key, pair.Value);
            walkKey(ref key);
            walkValue(ref value);
            return new KeyValuePair<TKey, TValue>(key, value);
        });
        if (walker.IsReading)
        {
            all.Clear();
            foreach ((TKey key, TValue value) in pairs)
            {
                all[key] = value;
            }
        }
    }
}
