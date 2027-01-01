using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Wildlife;

/// <summary>
/// Animals that live together (<see cref="WildlifeRecord"/>). Each of them is a neutral Unit that follows its goal; the group decides which, once every
/// half second (Match.Wildlife.cs). What a habit doesn't need stays empty. A group of which nobody is left is gone for good.
/// </summary>
public sealed class AnimalGroup
{
    private int _kind;
    private Vector3 _home;
    private EntityId _food;
    private long _nextBite;
    private long _looksAgain;
    private int _step;
    private int _round;
    private bool _isHeldUp;
    private bool _hides;
    private Vector3 _refuge;
    private int _coatsOf;
    private int _shearing;

    internal AnimalGroup()
    {
    }

    internal AnimalGroup(int kind, Vector3 home)
    {
        _kind = kind;
        _home = home;
    }

    /// <summary>Which of the Environment's animals they are.</summary>
    public int Kind => _kind;

    /// <summary>Where they live: at their food, at the nest, where they wait or where their round begins.</summary>
    public Vector3 Home { get => _home; internal set => _home = value; }

    /// <summary>Those alive, in the order they came.</summary>
    public IReadOnlyList<EntityId> Members => Animals;

    internal List<EntityId> Animals { get; } = [];

    /// <summary>The Deposit they live at; none while they eat what lies on the ground, or have nothing.</summary>
    public EntityId Food { get => _food; internal set => _food = value; }

    /// <summary>The tick they eat the next one in.</summary>
    internal long NextBite { get => _nextBite; set => _nextBite = value; }

    /// <summary>The tick from which on they look again for what they found nowhere.</summary>
    internal long LooksAgain { get => _looksAgain; set => _looksAgain = value; }

    /// <summary>The corners of their round; the last is where it began.</summary>
    internal List<Vector3> Route { get; } = [];

    /// <summary>True while they are on no round.</summary>
    public bool IsAtRest => _step >= Route.Count;

    /// <summary>The corner they walk to; as many as there are while they rest.</summary>
    internal int Step { get => _step; set => _step = value; }

    /// <summary>True while something stands in their way and they knock it down.</summary>
    internal bool IsHeldUp { get => _isHeldUp; set => _isHeldUp = value; }

    /// <summary>The Weather cycle they last walked in.</summary>
    internal int Round { get => _round; set => _round = value; }

    /// <summary>Where one of them was killed: they don't pass there again.</summary>
    internal List<Vector3> Shunned { get; } = [];

    /// <summary>Where they wait for the Storm to pass; null while they don't.</summary>
    public Vector3? Refuge
    {
        get => _hides ? _refuge : null;
        internal set
        {
            _hides = value != null;
            _refuge = value ?? default;
        }
    }

    /// <summary>Those shorn in this Weather cycle.</summary>
    internal List<EntityId> Shorn { get; } = [];

    /// <summary>The Weather cycle <see cref="Shorn"/> is of.</summary>
    internal int CoatsOf { get => _coatsOf; set => _coatsOf = value; }

    /// <summary>How many ticks of one Worker have gone into the next coat.</summary>
    internal int Shearing { get => _shearing; set => _shearing = value; }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _kind);
        walker.Walk(ref _home);
        int food = _food.Value;
        walker.Walk(ref food);
        _food = new EntityId(food);
        walker.Walk(ref _nextBite);
        walker.Walk(ref _looksAgain);
        walker.Walk(ref _step);
        walker.Walk(ref _round);
        walker.Walk(ref _isHeldUp);
        walker.Walk(ref _hides);
        walker.Walk(ref _refuge);
        walker.Walk(ref _coatsOf);
        walker.Walk(ref _shearing);
        WalkAnimals(walker, Animals);
        WalkAnimals(walker, Shorn);
        WalkPlaces(walker, Route);
        WalkPlaces(walker, Shunned);
    }

    private static void WalkAnimals(IStateWalker walker, List<EntityId> animals) => Match.WalkList(walker, animals, id =>
    {
        int value = id.Value;
        walker.Walk(ref value);
        return new EntityId(value);
    });

    private static void WalkPlaces(IStateWalker walker, List<Vector3> places) => Match.WalkList(walker, places, place =>
    {
        walker.Walk(ref place);
        return place;
    });
}
