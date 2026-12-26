namespace NexusClash.Simulation.Matches;

/// <summary>The Rush Order of one Side: what it serves alone, for how long still, and in which Weather cycle it had its last.</summary>
internal sealed class RushState
{
    private int _target;
    private int _ticksLeft;
    private int _cycle;

    /// <summary>The building it serves alone; none without a rush.</summary>
    public EntityId Target { get => new(_target); set => _target = value.Value; }

    public int TicksLeft { get => _ticksLeft; set => _ticksLeft = value; }

    /// <summary>The number of the cycle in which it had its last; 0 before the first.</summary>
    public int Cycle { get => _cycle; set => _cycle = value; }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _target);
        walker.Walk(ref _ticksLeft);
        walker.Walk(ref _cycle);
    }
}
