using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>
/// The Pack of a fighter in a Match mode with supply: the meals it carries and what is left of the one it lives on. Its shots are its
/// weapon's (<see cref="Combat.WeaponState.Ammo"/>). A new fighter has just eaten and has nothing in its Pack.
/// </summary>
public sealed class PackState
{
    private int _mostMeals;
    private int _mealTicks;
    private int _fedTicks;
    private int _meals;
    private int _otherMeals;
    private long _lookAgain;
    private bool _isOwnTrip;

    internal PackState()
    {
    }

    internal PackState(PackRecord record)
    {
        _mostMeals = record.Meals;
        _mealTicks = record.MealTicks;
        _fedTicks = _mealTicks;
    }

    /// <summary>Meals of the Good its Faction eats.</summary>
    public int Meals { get => _meals; internal set => _meals = value; }

    /// <summary>Meals of the Good that does as well.</summary>
    public int OtherMeals { get => _otherMeals; internal set => _otherMeals = value; }

    /// <summary>How many meals a full Pack has, the one it lives on counted with them.</summary>
    public int MostMeals => _mostMeals;

    /// <summary>True when its last meal is used up and its Pack is empty.</summary>
    public bool IsHungry => _fedTicks <= 0;

    /// <summary>How many more meals fit.</summary>
    public int RoomForMeals => SimMath.Max(0, _mostMeals - _meals - _otherMeals - (IsHungry ? 0 : 1));

    /// <summary>For how many ticks it has something to eat.</summary>
    public int TicksOfFood => _fedTicks + ((_meals + _otherMeals) * _mealTicks);

    /// <summary>The tick from which it looks again for a building with what it lacks, after it found none.</summary>
    internal long LookAgain { get => _lookAgain; set => _lookAgain = value; }

    /// <summary>True when it went to fill its Pack by itself: then it doesn't wait where there is nothing.</summary>
    internal bool IsOwnTrip { get => _isOwnTrip; set => _isOwnTrip = value; }

    /// <summary>Uses up <paramref name="ticks"/> of its meal.</summary>
    internal void Digest(int ticks = 1) => _fedTicks = SimMath.Max(0, _fedTicks - ticks);

    /// <summary>It ate a meal.</summary>
    internal void Eat() => _fedTicks = _mealTicks;

    /// <summary>Makes it as if it had eaten for the last time <paramref name="ticks"/> before it is hungry: staging and tests.</summary>
    internal void SetFed(int ticks) => _fedTicks = SimMath.Clamp(ticks, 0, _mealTicks);

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _mostMeals);
        walker.Walk(ref _mealTicks);
        walker.Walk(ref _fedTicks);
        walker.Walk(ref _meals);
        walker.Walk(ref _otherMeals);
        walker.Walk(ref _lookAgain);
        walker.Walk(ref _isOwnTrip);
    }
}
