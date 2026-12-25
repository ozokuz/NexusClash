using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>The building part of a Unit that can work on Construction sites: its Build Order and the site, by id.</summary>
public sealed class BuilderState
{
    private BuilderPhase _phase;
    private EntityId _constructionSite;
    private float _repairHpPerSecond;

    public BuilderPhase Phase { get => _phase; internal set => _phase = value; }

    /// <summary>The Construction site it builds, or the finished building it repairs; none without a Build Order.</summary>
    public EntityId ConstructionSite { get => _constructionSite; internal set => _constructionSite = value; }

    /// <summary>What it puts back each second when it was called to a building that is finished; 0 for an ordinary Build Order.</summary>
    internal float RepairHpPerSecond { get => _repairHpPerSecond; set => _repairHpPerSecond = value; }

    internal void Walk(IStateWalker walker)
    {
        int phase = (int)_phase;
        walker.Walk(ref phase);
        _phase = (BuilderPhase)phase;
        int site = _constructionSite.Value;
        walker.Walk(ref site);
        _constructionSite = new EntityId(site);
        walker.Walk(ref _repairHpPerSecond);
    }
}
