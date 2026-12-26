using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Weather;

/// <summary>
/// The one clock of the Weather cycle, and what each Side did about it. What a Storm does and where is no part of it: that follows from the Map
/// seed and the <see cref="Number"/> of the Storm (<see cref="StormPlan"/>).
/// </summary>
internal sealed class WeatherState
{
    private readonly SideWeather[] _sides;
    private int _phase;
    private int _number = 1;
    private int _ticksLeft;
    private int _mudTicks;
    private int _strikes;
    private bool _isHeldBack;
    private int _worseHalves;
    private int _worsePercent;

    public WeatherState(int sides, int calmTicks)
    {
        _sides = new SideWeather[sides];
        for (int i = 0; i < sides; i++)
        {
            _sides[i] = new SideWeather();
        }

        _ticksLeft = calmTicks;
    }

    public WeatherPhase Phase => (WeatherPhase)_phase;

    /// <summary>The number of the Storm that is on, or else of the next one; the first is 1.</summary>
    public int Number => _number;

    /// <summary>How long the phase still lasts, in ticks.</summary>
    public int TicksLeft { get => _ticksLeft; set => _ticksLeft = value; }

    /// <summary>For how much longer roads are muddy, in ticks.</summary>
    public int MudTicks { get => _mudTicks; set => _mudTicks = value; }

    /// <summary>How many strikes of this Storm have come down.</summary>
    public int Strikes { get => _strikes; set => _strikes = value; }

    /// <summary>True once somebody has held this Storm back, which works once for each.</summary>
    public bool IsHeldBack { get => _isHeldBack; set => _isHeldBack = value; }

    /// <summary>Where somebody made this Storm stronger, and by how many percent of what it would be.</summary>
    public MapHalves WorseHalves { get => (MapHalves)_worseHalves; set => _worseHalves = (int)value; }

    public int WorsePercent { get => _worsePercent; set => _worsePercent = value; }

    public IReadOnlyList<SideWeather> Sides => _sides;

    /// <summary>The next Storm is number <paramref name="number"/>, and nobody has done anything about it yet.</summary>
    public void Expect(int number)
    {
        _number = number;
        (_isHeldBack, _worseHalves, _worsePercent) = (false, 0, 0);
    }

    public void Turn(WeatherPhase phase, int ticks)
    {
        _phase = (int)phase;
        _ticksLeft = ticks;
        _strikes = 0;
    }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _phase);
        walker.Walk(ref _number);
        walker.Walk(ref _ticksLeft);
        walker.Walk(ref _mudTicks);
        walker.Walk(ref _strikes);
        foreach (SideWeather side in _sides)
        {
            side.Walk(walker);
        }
    }

    /// <summary>What machines did to this Storm. Only a match that may have some keeps it.</summary>
    public void WalkLevers(IStateWalker walker)
    {
        walker.Walk(ref _isHeldBack);
        walker.Walk(ref _worseHalves);
        walker.Walk(ref _worsePercent);
    }
}

/// <summary>What one Side did about the Weather: its bell, who found no place, whom a Storm caught in the open, and how it fared so far.</summary>
internal sealed class SideWeather
{
    private bool _isBellOn;
    private int _safeStorms;
    private readonly List<EntityId> _withoutPlace = [];
    private readonly List<EntityId> _staying = [];
    private readonly List<EntityId> _caught = [];

    /// <summary>True from the bell to the all-clear.</summary>
    public bool IsBellOn { get => _isBellOn; set => _isBellOn = value; }

    /// <summary>How many Storms are over in which nobody of it was left outside.</summary>
    public int SafeStorms { get => _safeStorms; set => _safeStorms = value; }

    /// <summary>Those the bell found no place for: they went on with what they did, and get the next place that is free.</summary>
    public List<EntityId> WithoutPlace => _withoutPlace;

    /// <summary>Those who go on with their work after the bell and only leave it at the last moment, as their mood is that good.</summary>
    public List<EntityId> Staying => _staying;

    /// <summary>Those this Storm harmed in the open, each once.</summary>
    public List<EntityId> Caught => _caught;

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _isBellOn);
        walker.Walk(ref _safeStorms);
        WalkIds(walker, _withoutPlace);
        WalkIds(walker, _staying);
        WalkIds(walker, _caught);
    }

    internal static void WalkIds(IStateWalker walker, List<EntityId> ids)
    {
        int count = ids.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            ids.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            int id = walker.IsReading ? 0 : ids[i].Value;
            walker.Walk(ref id);
            if (walker.IsReading)
            {
                ids.Add(new EntityId(id));
            }
        }
    }
}
