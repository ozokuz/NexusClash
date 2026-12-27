using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The chain of events of a match (<see cref="StoryRules"/>). Which one it is lies in the deck; it begins when its first event is called. What was done there lives on here, whatever becomes of whoever did it, and says
/// which event comes some events later.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far from a building of a sheltered town no Storm reaches yet, in metres.</summary>
    private const float ShelterReach = 20f;

    /// <summary>The number of the stream that decides about the story, where no event has one.</summary>
    private const int StoryStream = -1;

    /// <summary>The first events of all chains that fit this match. It follows from the settings, so it is no state.</summary>
    private ValueList<DefinitionId> _storiesThatFit = [];

    private Story? _story;
    private StoryRules? _storyRules;

    /// <summary>The chain that has begun; null before that and in a match without one.</summary>
    internal Story? Story => _story;

    internal StoryRules? StoryOfMatch => _storyRules;

    /// <summary>True when all three steps of a chain get their turn before a Closing Bell, even one that begins as late as it can and waits as long as it can. A tale without an end is worse than none.</summary>
    private bool HasTimeForStory(MapEventsRecord rules)
    {
        if (Mode.Economy?.Buyouts is not BuyoutRecord buyouts || rules.Stories.Count == 0)
        {
            return true;
        }

        int eventsBefore = rules.LatestStoryStart + (2 * (1 + rules.Stories.Max(story => story.MostBetween)));
        int longest = rules.Catalogue.Max(each => each.StaySeconds);
        return rules.Times.FirstSeconds + (eventsBefore * rules.Times.EverySeconds) + longest <= buyouts.ClosingBellSeconds - rules.ClearBeforeBellSeconds;
    }

    /// <summary>
    /// Whether players have to reckon with <paramref name="card"/>. Which chain a match has, and whether it has one, is a secret until it begins: until then all that fit are named, and after that only the one that began.
    /// </summary>
    internal bool IsExpected(DefinitionId card)
    {
        if (!EventRules!.Stories.Any(story => story.First == card))
        {
            return _deck.Any(each => each.Id == card);
        }

        return _storyRules is StoryRules begun ? begun.First == card : _storiesThatFit.Contains(card);
    }

    DefinitionId IEventHost.Event => (_hosted ?? _event)!.Event;

    T IEventHost.StoryAs<T>() => (T)_story!;

    EntityId IEventHost.BringUp(DefinitionId unit, Vector3 at)
    {
        TrySampleNavMesh(at, WalkerSampleDistance, out Vector3 place);
        return SpawnNeutral(unit, place, NeutralGoal.Stand());
    }

    Vector3? IEventHost.CartOnRoadNear(SideId side, Vector3 from)
    {
        CartState? nearest = null;
        foreach (CartState cart in _fleet?.Carts ?? [])
        {
            if (cart.Side == side && cart.IsOnRoad && (nearest == null || UnitMover.FlatDistance(cart.Position, from) < UnitMover.FlatDistance(nearest.Position, from)))
            {
                nearest = cart;
            }
        }

        return nearest?.Position;
    }

    int IEventHost.FellBuildings(SideId side, Vector3 at, int count)
    {
        EntityId[] felled = [.. _buildings.Where(building => building.Side == side && IsInItsWay(building)).OrderBy(building => DistanceToEdge(building, at)).ThenBy(building => building.Id.Value).Take(count).Select(building => building.Id)];
        foreach (EntityId building in felled)
        {
            DealDamage(building, _buildingsById[building].Hp, EntityId.None);
        }

        return felled.Length;
    }

    MatchRandom IEventHost.StoryRandom => MatchRandom.ForMapEvent(Settings.EventSeed, StoryStream);

    Vector3? IEventHost.FairestSettlement
    {
        get
        {
            Vector3? fairest = null;
            float least = float.MaxValue;
            foreach (PeopleState people in _peoples)
            {
                Vector3 place = _eventGrounds[people.Ground].Position;
                float[] ways = [.. _sides.Where(side => !IsOutOfPlay(side)).Select(((IEventHost)this).HomeOf).OfType<Vector3>().Select(home => UnitMover.FlatDistance(home, place))];
                if (ways.Length > 0 && ways.Max() - ways.Min() is float unfair && unfair < least)
                {
                    // Beside its wall, not in it.
                    (fairest, least) = (place + new Vector3(0f, 0f, (_eventGrounds[people.Ground].Size.Y * 0.5f) + 1.5f), unfair);
                }
            }

            return fairest;
        }
    }

    bool IEventHost.HasGood(DefinitionId good) => Definitions.HasGood(good);

    void IEventHost.KeepAway(int weatherCycles) => _long!.NobodyComesUntil = SimMath.Max(_long.NobodyComesUntil, _tick + (weatherCycles * CycleTicks));

    /// <summary>True while nobody from outside comes to trade, to ask or to give.</summary>
    private bool NobodyComes => _long != null && _tick < _long.NobodyComesUntil;

    /// <summary>
    /// What <paramref name="cart"/> puts down after the ruler of the roads took a part of it, which lies with a supporter at once. What it brings for a deal or to an event is left alone: those were promised whole.
    /// </summary>
    private Haul PayRoadTax(LocalStores stores, CartState cart, Haul haul)
    {
        if (_story is not HeirStory heir || _offers?.DealOf(cart.Line) != null || heir.Tax(this, cart.Side, haul.Good, haul.Amount) is not (int crates, SideId to))
        {
            return haul;
        }

        stores.Shorten(cart.Id, crates);
        cart.SetLoad(haul.Good, cart.Amount - crates);
        stores.PutAway(to, GoodsContext.SideWide, haul.Good, crates);
        return stores.HaulOf(cart.Id)!.Value;
    }

    /// <summary>Has the match be where <paramref name="next"/> comes, a step of one of its stories: for tests, tools and stagings.</summary>
    public void StageStory(DefinitionId next, SideId owner, Vector3 place)
    {
        // Nobody has heard of the one that was planned.
        (_event, _planEventAt) = (null, _tick);
        if (EventRules!.Stories.Any(story => story.First == next))
        {
            // Planned at once where it can be: a Keyframe holds the plan, but not a deck in another order.
            ValueList<MapEventRecord> others = [.. _deck.Where(card => card.Id != next)];
            _deck = [EventRules.Get(next)];
            _event = PlanEvent(EventRules);
            _planEventAt = _event == null ? _tick : _tick + TicksOf(EventRules.Times.EverySeconds);
            _deck = [.. _deck, .. others];
            return;
        }

        _storyRules = EventRules.Stories.First(story => story.Later.Contains(next));
        _story = _storyRules.Create();
        _story.Stage(this, next, owner, place);
    }

    /// <summary>The next step of the story, when it is its turn as the event after the first <paramref name="played"/>.</summary>
    private MapEventRecord? StepOfStory(int played) => _story is Story story && story.IsDue(played) && story.Next is DefinitionId next ? EventRules!.Get(next) : null;

    /// <summary>The event of <paramref name="run"/> is called: with the first of a story that begins.</summary>
    private void BeginStory(MapEventRun run)
    {
        if (_story == null && EventRules!.Stories.FirstOrDefault(story => story.First == run.Event) is StoryRules rules)
        {
            (_storyRules, _story) = (rules, rules.Create());
        }
    }

    /// <summary>The event of <paramref name="run"/> is over for good: the story turns to its next step if that was one.</summary>
    private void TurnStory(MapEventRun run)
    {
        if (_story is Story story && _storyRules is StoryRules rules && ((story.Step == 0 ? rules.First : story.Next) == run.Event || (story.IsOver && rules.Later.Contains(run.Event))))
        {
            story.Turn(_playedEvents.Count, run.Random.Next(rules.LeastBetween, rules.MostBetween + 1));
        }
    }

    private void TickStory()
    {
        if (_story is Story story && _tick % TickRate.TicksPerSecond == 0)
        {
            story.Tick(this);
        }
    }

    /// <summary>Holds up every Cart that something of the story sits in front of.</summary>
    private void HoldUpCartsForStory(CartFleet fleet)
    {
        if (_story?.BlocksRoad(this) is not (Vector3 place, float reach))
        {
            return;
        }

        foreach (CartState cart in fleet.Carts)
        {
            cart.IsHeldUp |= cart.IsOnRoad && UnitMover.FlatDistance(cart.Position, place) <= reach;
        }
    }

    /// <summary>True in and around a town that something larger than a Storm lies round.</summary>
    private bool IsInShelteredTown(Vector3 place, SideId side) =>
        _story?.Sheltered is SideId owner && AreAllies(owner, side) && _buildings.Exists(building => building.Side == owner && building.IsAlive && DistanceToEdge(building, place) <= ShelterReach);

    private void WalkStory(IStateWalker walker)
    {
        if (EventRules!.Stories.Count == 0)
        {
            return;
        }

        int which = _storyRules == null ? -1 : System.Array.IndexOf([.. EventRules.Stories], _storyRules);
        walker.Walk(ref which);
        if (walker.IsReading)
        {
            _storyRules = which < 0 ? null : EventRules.Stories[which];
            _story = _storyRules?.Create();
        }

        _story?.Walk(walker);
    }
}
