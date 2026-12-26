using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Carts;

/// <summary>What a Cart Yard is making: how many Carts its Side still wants of it, and how far the one it works on is.</summary>
internal sealed class CartYardState
{
    private int _wanted;
    private bool _isBuilding;
    private float _elapsed;

    /// <summary>How many Carts it still has to begin.</summary>
    public int Wanted { get => _wanted; set => _wanted = value; }

    /// <summary>True while it works on one that is paid.</summary>
    public bool IsBuilding { get => _isBuilding; set => _isBuilding = value; }

    public float Elapsed { get => _elapsed; set => _elapsed = value; }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _wanted);
        walker.Walk(ref _isBuilding);
        walker.Walk(ref _elapsed);
    }
}
