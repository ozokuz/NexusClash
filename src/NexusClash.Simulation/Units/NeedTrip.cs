using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>A Unit's way to what it needs, a meal or something that is used on it: a break in whatever it does, which it goes back to afterwards.</summary>
public sealed class NeedTrip
{
    private EntityId _at;
    private EntityId _crew;
    private Vector3 _from;
    private bool _goesBack;
    private int _ticksServed;
    private bool _isForCare;

    internal NeedTrip()
    {
    }

    internal NeedTrip(EntityId at, NeedKind need)
    {
        _at = at;
        _isForCare = need == NeedKind.Care;
    }

    /// <summary>Where it gets that. For a meal an HQ, a Depot, a Granary, or a Deposit when none of them has one.</summary>
    public EntityId At => _at;

    /// <summary>The building it came out of and goes in again; none for one that worked outside.</summary>
    public EntityId Crew { get => _crew; internal init => _crew = value; }

    /// <summary>Where it stood without a job, to stand there again; null for any other.</summary>
    internal Vector3? Back
    {
        get => _goesBack ? _from : null;
        init => (_goesBack, _from) = (value != null, value ?? default);
    }

    /// <summary>What it goes for: <see cref="NeedKind.Food"/> or <see cref="NeedKind.Care"/>.</summary>
    public NeedKind Need => _isForCare ? NeedKind.Care : NeedKind.Food;

    /// <summary>True once it is there and gets it.</summary>
    public bool IsServed => _ticksServed > 0;

    /// <summary>One more tick of that; how many that makes.</summary>
    internal int Serve() => ++_ticksServed;

    internal void Walk(IStateWalker walker)
    {
        int at = _at.Value;
        int crew = _crew.Value;
        walker.Walk(ref at);
        walker.Walk(ref crew);
        _at = new EntityId(at);
        _crew = new EntityId(crew);
        walker.Walk(ref _from);
        walker.Walk(ref _goesBack);
        walker.Walk(ref _ticksServed);
        walker.Walk(ref _isForCare);
    }
}
