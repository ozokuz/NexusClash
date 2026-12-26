namespace NexusClash.Simulation.Matches;

/// <summary>What a Side has decided for all its people, of what research lets it decide.</summary>
internal sealed class CustomsState
{
    private int _rations;

    /// <summary>How many steps its rations are away from the usual ones.</summary>
    public int Rations { get => _rations; set => _rations = value; }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _rations);
    }
}
