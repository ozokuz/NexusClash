using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>What guarded a Glade and holds a post of <see cref="Side"/> now. It is a neutral Unit that lets that Team be for as long as it is fed: with a meal every so often out of the building at its post, or with power there.</summary>
internal sealed class KeptGuardian
{
    private int _unit;
    private int _side;
    private int _post;
    private DefinitionId? _good;
    private int _amount;
    private int _mealTicks;
    private int _power;
    private float _radius;
    private float _reach;
    private long _nextMealAt;
    private long _hungrySince;
    private bool _hasPower;

    private KeptGuardian()
    {
    }

    public KeptGuardian(EntityId unit, SideId side, EntityId post, GoodAmount? meal, int mealTicks, int power, float radius, float reach, long nextMealAt)
    {
        (_unit, _side, _post) = (unit.Value, (int)side, post.Value);
        (_good, _amount, _mealTicks, _power) = (meal?.Good, meal?.Amount ?? 0, mealTicks, power);
        (_radius, _reach, _nextMealAt) = (radius, reach, nextMealAt);
    }

    public EntityId Unit => new(_unit);

    public SideId Side => (SideId)_side;

    /// <summary>The building it holds; it stays there when that is gone.</summary>
    public EntityId Post { get => new(_post); set => _post = value.Value; }

    /// <summary>What it eats at a time; null for one that lives on power.</summary>
    public GoodAmount? Meal => _good is DefinitionId good ? new GoodAmount(good, _amount) : null;

    public int MealTicks => _mealTicks;

    /// <summary>How much power it wants all the time; 0 for one that eats.</summary>
    public int Power => _power;

    /// <summary>How near one may come to its post before it attacks, in metres.</summary>
    public float Radius => _radius;

    /// <summary>How far from its post it follows, in metres.</summary>
    public float Reach => _reach;

    public long NextMealAt { get => _nextMealAt; set => _nextMealAt = value; }

    /// <summary>The tick it began to go hungry in; 0 while it doesn't.</summary>
    public long HungrySince { get => _hungrySince; set => _hungrySince = value; }

    /// <summary>True when the network at its post had power for it the last time that was shared out.</summary>
    public bool HasPower { get => _hasPower; set => _hasPower = value; }

    public static KeptGuardian Walk(IStateWalker walker, KeptGuardian? guardian)
    {
        guardian ??= new KeptGuardian();
        walker.Walk(ref guardian._unit);
        walker.Walk(ref guardian._side);
        walker.Walk(ref guardian._post);
        walker.Walk(ref guardian._good);
        walker.Walk(ref guardian._amount);
        walker.Walk(ref guardian._mealTicks);
        walker.Walk(ref guardian._power);
        walker.Walk(ref guardian._radius);
        walker.Walk(ref guardian._reach);
        walker.Walk(ref guardian._nextMealAt);
        walker.Walk(ref guardian._hungrySince);
        walker.Walk(ref guardian._hasPower);
        return guardian;
    }
}
