using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events;

/// <summary>
/// The Map event that is next or on. It is planned as soon as the one before it is over, and a secret until its Rumour. Before its Call it has no <see cref="Contest"/>.
/// </summary>
internal sealed class MapEventRun : EventSite
{
    private int _id;
    private DefinitionId _event;
    private long _rumourAt;
    private long _callAt;
    private long _closeAt;
    private ulong _random;

    private MapEventRun()
    {
    }

    public MapEventRun(EntityId id, DefinitionId mapEvent, List<int> grounds, long rumourAt, long callAt, long closeAt, MatchRandom random)
    {
        _id = id.Value;
        _event = mapEvent;
        Grounds = grounds;
        _rumourAt = rumourAt;
        _callAt = callAt;
        _closeAt = closeAt;
        Random = random;
    }

    public override EntityId Id => new(_id);
    public override DefinitionId Event => _event;

    /// <summary>Its places, as numbers in <see cref="Match.GroundsForEvents"/>. It is one contest wherever one goes.</summary>
    public override List<int> Grounds { get; } = [];

    /// <summary>The tick in which everybody hears that it is coming.</summary>
    public long RumourAt => _rumourAt;

    /// <summary>The first tick in which one can take part.</summary>
    public long CallAt => _callAt;

    /// <summary>The first tick in which it is over at the latest.</summary>
    public long CloseAt => _closeAt;

    /// <summary>Has its Call and its Close come at other times than planned.</summary>
    public void Move(long callAt, long closeAt) => (_callAt, _closeAt) = (callAt, closeAt);

    public override MatchRandom Random { get; } = new(0);

    public Contest? Contest { get; set; }

    public override ITakesDeliveries? Taker => Contest as ITakesDeliveries;

    public static MapEventRun Walk(IStateWalker walker, MapEventRun? run, MapEventsRecord rules)
    {
        run = walker.IsReading ? new MapEventRun() : run!;
        walker.Walk(ref run._id);
        walker.Walk(ref run._event);
        walker.Walk(ref run._rumourAt);
        walker.Walk(ref run._callAt);
        walker.Walk(ref run._closeAt);
        Match.WalkList(walker, run.Grounds, ground =>
        {
            walker.Walk(ref ground);
            return ground;
        });
        run._random = run.Random.State;
        walker.Walk(ref run._random);
        run.Random.Restore(run._random);
        bool isOpen = run.Contest != null;
        walker.Walk(ref isOpen);
        if (isOpen)
        {
            run.Contest ??= rules.Get(run.Event).Contest.Create();
            run.Contest.Walk(walker);
        }

        return run;
    }
}
