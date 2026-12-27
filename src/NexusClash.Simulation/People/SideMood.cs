using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.People;

/// <summary>
/// The mood of one Side: the step it is at, what its people had in this cycle and are used to, whom it lost, and what they ask for in a Walkout. Kept in samples,
/// one for each time the match looked.
/// </summary>
internal sealed class SideMood
{
    private readonly ComfortState[] _comforts;
    private int _step = (int)MoodStep.Normal;
    private int _samples;
    private int _hungrySamples;
    private int _hungryCycles;
    private int _lost;
    private int _lostBefore;
    private int _leftOutside;
    private int _soleLuxury = -1;
    private int _wholeHalves;
    private int _dullMeals;
    private int _otherMeals;
    private bool _isDull;
    private bool _hasEndedWell = true;
    private int _ticksLate;
    private int _cycleTicks;
    private bool _isWalkout;
    private int _wishGood = -1;
    private int _wishAmount;
    private int _wishTicks;
    private bool _isPromised;

    private readonly int[] _dueSamples = new int[(int)MoodStep.Best + 1];
    private int _stopsAt;
    private readonly int[] _lackSamples;
    private readonly int[] _lackCycles;
    private bool _hasSeized;

    public SideMood(int comforts, int needs)
    {
        _lackSamples = new int[needs];
        _lackCycles = new int[needs];
        _comforts = new ComfortState[comforts];
        for (int i = 0; i < comforts; i++)
        {
            _comforts[i] = new ComfortState();
        }
    }

    public MoodStep Step { get => (MoodStep)_step; set => _step = (int)value; }

    /// <summary>One for each comfort of its mood, in their order.</summary>
    public IReadOnlyList<ComfortState> Comforts => _comforts;

    /// <summary>How often the match looked in this cycle, and how often it found people hungry.</summary>
    public int Samples { get => _samples; set => _samples = value; }
    public int HungrySamples { get => _hungrySamples; set => _hungrySamples = value; }

    /// <summary>In how many samples of this cycle <paramref name="step"/> or a worse one was due.</summary>
    public int DueSamples(MoodStep step) => _dueSamples[(int)step];

    public void NoteDue(int level)
    {
        for (int step = SimMath.Max(0, level); step < _dueSamples.Length; step++)
        {
            _dueSamples[step]++;
        }
    }

    public void ForgetDue() => System.Array.Clear(_dueSamples);

    /// <summary>The step at which some of its people left their work or stopped, for as long as they do.</summary>
    public MoodStep StopsAt { get => (MoodStep)_stopsAt; set => _stopsAt = (int)value; }

    /// <summary>How many whole cycles in a row people have been hungry.</summary>
    public int HungryCycles { get => _hungryCycles; set => _hungryCycles = value; }

    /// <summary>For how many whole cycles in a row need number <paramref name="need"/> of its Faction has been missing.</summary>
    public int CyclesWithout(int need) => _lackCycles[need];

    public void NoteWithout(int need) => _lackSamples[need]++;

    /// <summary>The cycle is over: counts the needs that were missing in as many samples as <paramref name="isWhole"/> asks for.</summary>
    public void EndCycleOfNeeds(System.Func<int, bool> isWhole)
    {
        for (int i = 0; i < _lackSamples.Length; i++)
        {
            _lackCycles[i] = isWhole(_lackSamples[i]) ? _lackCycles[i] + 1 : 0;
            _lackSamples[i] = 0;
        }
    }

    /// <summary>True while some of its Units stand still because of it.</summary>
    public bool HasSeized { get => _hasSeized; set => _hasSeized = value; }

    /// <summary>How many of its Units it lost in this cycle, and lost or left outside in the last.</summary>
    public int Lost { get => _lost; set => _lost = value; }
    public int LostBefore { get => _lostBefore; set => _lostBefore = value; }

    /// <summary>How many the last Storm caught in the open.</summary>
    public int LeftOutside { get => _leftOutside; set => _leftOutside = value; }

    /// <summary>The only luxury people had the last time they had any for a whole cycle; -1 when there were several, or none so far.</summary>
    public int SoleLuxury { get => _soleLuxury; set => _soleLuxury = value; }

    /// <summary>What was brought to people for all of the last cycle, in half comforts.</summary>
    public int WholeHalves { get => _wholeHalves; set => _wholeHalves = value; }

    /// <summary>How many meals of this cycle were of the dull kind, and of any other.</summary>
    public int DullMeals { get => _dullMeals; set => _dullMeals = value; }
    public int OtherMeals { get => _otherMeals; set => _otherMeals = value; }

    /// <summary>True after a whole cycle of nothing but dull food, until people get something else.</summary>
    public bool IsDull { get => _isDull; set => _isDull = value; }

    /// <summary>True when nobody grumbled as the last cycle ended.</summary>
    public bool HasEndedWell { get => _hasEndedWell; set => _hasEndedWell = value; }

    /// <summary>For how many more ticks crews do nothing after the Storm.</summary>
    public int TicksLate { get => _ticksLate; set => _ticksLate = value; }

    /// <summary>How far the cycle is, in ticks, where no Storm ends it.</summary>
    public int CycleTicks { get => _cycleTicks; set => _cycleTicks = value; }

    public bool IsWalkout { get => _isWalkout; set => _isWalkout = value; }

    /// <summary>What those who walked out ask for, by its position in the match's list; -1 when they ask for nothing.</summary>
    public int WishGood { get => _wishGood; set => _wishGood = value; }
    public int WishAmount { get => _wishAmount; set => _wishAmount = value; }

    /// <summary>For how many more ticks they wait.</summary>
    public int WishTicks { get => _wishTicks; set => _wishTicks = value; }

    /// <summary>True while their Side has it brought to the HQ.</summary>
    public bool IsPromised { get => _isPromised; set => _isPromised = value; }

    /// <summary>What moved it the last time the match looked, for whoever watches; null before that. Kept, as it is up to a second old and a restored match must show the same.</summary>
    public IReadOnlyList<MoodCause>? Causes { get; set; }

    /// <summary>For how many people each open Commons cared the last time the match looked; for views, like <see cref="Causes"/>.</summary>
    public List<(EntityId Commons, int People)>? Near { get; set; }

    public void EndWalkout()
    {
        _isWalkout = false;
        _wishGood = -1;
        _wishAmount = 0;
        _wishTicks = 0;
        _isPromised = false;
        ForgetDue();
    }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _step);
        walker.Walk(ref _samples);
        walker.Walk(ref _hungrySamples);
        walker.Walk(ref _hungryCycles);
        walker.Walk(ref _lost);
        walker.Walk(ref _lostBefore);
        walker.Walk(ref _leftOutside);
        walker.Walk(ref _soleLuxury);
        walker.Walk(ref _wholeHalves);
        walker.Walk(ref _dullMeals);
        walker.Walk(ref _otherMeals);
        walker.Walk(ref _isDull);
        walker.Walk(ref _hasEndedWell);
        walker.Walk(ref _ticksLate);
        walker.Walk(ref _cycleTicks);
        walker.Walk(ref _isWalkout);
        walker.Walk(ref _wishGood);
        walker.Walk(ref _wishAmount);
        walker.Walk(ref _wishTicks);
        walker.Walk(ref _isPromised);
        foreach (ComfortState comfort in _comforts)
        {
            comfort.Walk(walker);
        }

        for (int i = 0; i < _lackSamples.Length; i++)
        {
            walker.Walk(ref _lackSamples[i]);
            walker.Walk(ref _lackCycles[i]);
        }

        for (int i = 0; i < _dueSamples.Length; i++)
        {
            walker.Walk(ref _dueSamples[i]);
        }

        walker.Walk(ref _stopsAt);
        walker.Walk(ref _hasSeized);
        Causes = WalkSeen(walker, Causes, MoodCause.Walk);
        Near = WalkSeen(walker, Near, WalkNear);
    }

    /// <summary>A list that is null until the match looked.</summary>
    private static List<T>? WalkSeen<T>(IStateWalker walker, IReadOnlyList<T>? list, System.Func<IStateWalker, T, T> walk)
    {
        bool isThere = list != null;
        walker.Walk(ref isThere);
        if (!isThere)
        {
            return null;
        }

        List<T> seen = [.. walker.IsReading ? [] : list!];
        Match.WalkList<T>(walker, seen, each => walk(walker, each!));
        return seen;
    }

    private static (EntityId Commons, int People) WalkNear(IStateWalker walker, (EntityId Commons, int People) near)
    {
        (int commons, int people) = (near.Commons.Value, near.People);
        walker.Walk(ref commons);
        walker.Walk(ref people);
        return (new EntityId(commons), people);
    }
}

/// <summary>What one comfort is to the people of a Side.</summary>
internal sealed class ComfortState
{
    private bool _isHad;
    private int _samples;
    private int _cycles;
    private bool _isHabit;

    /// <summary>True while it reaches enough of them.</summary>
    public bool IsHad { get => _isHad; set => _isHad = value; }

    /// <summary>How often the match found them to have it in this cycle.</summary>
    public int Samples { get => _samples; set => _samples = value; }

    /// <summary>For how many whole cycles in a row they had it.</summary>
    public int Cycles { get => _cycles; set => _cycles = value; }

    /// <summary>True once they expect it, until some leave for want of it.</summary>
    public bool IsHabit { get => _isHabit; set => _isHabit = value; }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _isHad);
        walker.Walk(ref _samples);
        walker.Walk(ref _cycles);
        walker.Walk(ref _isHabit);
    }
}
