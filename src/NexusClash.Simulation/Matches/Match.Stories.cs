using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Movement;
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

    private Story? _story;
    private StoryRules? _storyRules;

    /// <summary>The chain that has begun; null before that and in a match without one.</summary>
    internal Story? Story => _story;

    internal StoryRules? StoryOfMatch => _storyRules;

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

    /// <summary>Has the match be where <paramref name="next"/> comes, a step of one of its stories: for tests, tools and stagings.</summary>
    public void StageStory(DefinitionId next, SideId owner, Vector3 place)
    {
        // Nobody has heard of the one that was planned.
        (_event, _planEventAt) = (null, _tick);
        if (EventRules!.Stories.Any(story => story.First == next))
        {
            _deck = [EventRules.Get(next), .. _deck.Where(card => card.Id != next)];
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
