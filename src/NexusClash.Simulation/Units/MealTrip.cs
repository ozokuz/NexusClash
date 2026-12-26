using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>A Worker's way to a meal: a break in whatever it does, which it goes back to afterwards.</summary>
public sealed class MealTrip
{
    private EntityId _at;
    private EntityId _crew;
    private Vector3 _from;
    private bool _goesBack;
    private int _ticksEaten;
    private bool _isForCare;

    internal MealTrip()
    {
    }

    internal MealTrip(EntityId at)
    {
        _at = at;
    }

    /// <summary>Where it eats: an HQ, a Depot, a Granary, or a Deposit when none of them has a meal.</summary>
    public EntityId At => _at;

    /// <summary>The building it came out of and goes in again; none for one that worked outside.</summary>
    public EntityId Crew { get => _crew; internal init => _crew = value; }

    /// <summary>Where it stood without a job, to stand there again; null for any other.</summary>
    internal Vector3? Back
    {
        get => _goesBack ? _from : null;
        init => (_goesBack, _from) = (value != null, value ?? default);
    }

    /// <summary>True when it doesn't eat there but has something used on it (<see cref="Definitions.NeedKind.Care"/>).</summary>
    public bool IsForCare { get => _isForCare; internal init => _isForCare = value; }

    /// <summary>True once it is there and eats.</summary>
    public bool IsEating => _ticksEaten > 0;

    /// <summary>One more tick of eating; how many that makes.</summary>
    internal int Chew() => ++_ticksEaten;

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
        walker.Walk(ref _ticksEaten);
        walker.Walk(ref _isForCare);
    }
}
