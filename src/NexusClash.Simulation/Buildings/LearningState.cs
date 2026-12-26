using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Buildings;

/// <summary>What a building keeps for how people learn there. The match walks it in a mode with research, for the buildings made for that.</summary>
public sealed class LearningState
{
    private float _comfortSeconds;
    private bool _isDomeOpen;
    private int _phase;
    private float _watched;
    private bool _isHitDecided;
    private int _test;
    private float _testSeconds;
    private int _place;
    private float _surveyed;

    /// <summary>How much longer the last comfort lasts its crew, in seconds of study.</summary>
    internal float ComfortSeconds { get => _comfortSeconds; set => _comfortSeconds = value; }

    /// <summary>True for an Observatory with an open dome.</summary>
    public bool IsDomeOpen { get => _isDomeOpen; internal set => _isDomeOpen = value; }

    /// <summary>The phase of the Weather it was in when it last looked, by its number.</summary>
    internal int Phase { get => _phase; set => _phase = value; }

    /// <summary>For how long of that phase its crew has watched, in seconds of a whole one.</summary>
    internal float Watched { get => _watched; set => _watched = value; }

    /// <summary>True once this Storm has hit the open dome or spared it.</summary>
    internal bool IsHitDecided { get => _isHitDecided; set => _isHitDecided = value; }

    /// <summary>Which of its tests its player wants, by its number.</summary>
    public int Test { get => _test; internal set => _test = value; }

    /// <summary>How much longer the test that is on takes a whole crew, in seconds; 0 without one.</summary>
    public float TestSeconds { get => _testSeconds; internal set => _testSeconds = value; }

    /// <summary>The strange place it looks at, by its number in the match; 0 for none.</summary>
    internal int Place { get => _place; set => _place = value; }

    /// <summary>How long it has looked, in seconds of a whole crew.</summary>
    internal float Surveyed { get => _surveyed; set => _surveyed = value; }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _comfortSeconds);
        walker.Walk(ref _isDomeOpen);
        walker.Walk(ref _phase);
        walker.Walk(ref _watched);
        walker.Walk(ref _isHitDecided);
        walker.Walk(ref _test);
        walker.Walk(ref _testSeconds);
        walker.Walk(ref _place);
        walker.Walk(ref _surveyed);
    }
}
