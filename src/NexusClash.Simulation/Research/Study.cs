using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Research;

/// <summary>A technology that a Side has begun and not finished: the Knowledge it has of it, and the building where its notes lie.</summary>
internal sealed class Study
{
    private int _technology;
    private float _knowledge;
    private EntityId _building;
    private bool _isOpen;

    /// <summary>The number of the technology in its Side's tree.</summary>
    public int Technology { get => _technology; init => _technology = value; }

    public float Knowledge { get => _knowledge; set => _knowledge = value; }

    /// <summary>Where it was last studied, and what it is lost with; none once that building was taken down in peace.</summary>
    public EntityId Building { get => _building; set => _building = value; }

    /// <summary>True while it is what the crew of <see cref="Building"/> studies; a building has one such at most.</summary>
    public bool IsOpen { get => _isOpen; set => _isOpen = value; }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _technology);
        walker.Walk(ref _knowledge);
        int building = _building.Value;
        walker.Walk(ref building);
        _building = new EntityId(building);
        walker.Walk(ref _isOpen);
    }
}
