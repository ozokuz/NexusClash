namespace NexusClash.Simulation.Matches;

/// <summary>What a Side has decided for all its people, of what research lets it decide, and what it was last told of its border.</summary>
internal sealed class CustomsState(int sideCount)
{
    private readonly long[] _warnedOf = new long[sideCount];
    private int _rations;
    private int _levyCycle;
    private int _levyTicks;

    /// <summary>How many steps its rations are away from the usual ones.</summary>
    public int Rations { get => _rations; set => _rations = value; }

    /// <summary>The number of the cycle in which it called its Workers to arms last; 0 before the first time.</summary>
    public int LevyCycle { get => _levyCycle; set => _levyCycle = value; }

    /// <summary>For how long they still fight, in ticks.</summary>
    public int LevyTicks { get => _levyTicks; set => _levyTicks = value; }

    /// <summary>Until which tick it hears nothing more of <paramref name="other"/> crossing its border.</summary>
    public ref long QuietAbout(SideId other) => ref _warnedOf[(int)other];

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _rations);
        walker.Walk(ref _levyCycle);
        walker.Walk(ref _levyTicks);
        for (int i = 0; i < _warnedOf.Length; i++)
        {
            walker.Walk(ref _warnedOf[i]);
        }
    }
}
