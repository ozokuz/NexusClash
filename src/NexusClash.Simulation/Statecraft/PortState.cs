using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Statecraft;

/// <summary>A Market Post that is open to all (<see cref="Definitions.OpenPorts"/>).</summary>
internal sealed class PortState
{
    private EntityId _building;
    private float _reach;
    private int _counted;

    public EntityId Building { get => _building; init => _building = value; }

    /// <summary>The radius of its circle.</summary>
    public float Reach { get => _reach; init => _reach = value; }

    /// <summary>What went through and wasn't enough yet for a whole piece to stay, in hundredths of a piece.</summary>
    public int Counted { get => _counted; set => _counted = value; }

    public void Walk(IStateWalker walker)
    {
        _building = CartState.WalkId(walker, _building);
        walker.Walk(ref _reach);
        walker.Walk(ref _counted);
    }
}
