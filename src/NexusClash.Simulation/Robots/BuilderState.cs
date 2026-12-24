using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Robots;

/// <summary>The building part of a Robot that can work on Construction sites: its Build Order and the site, by id.</summary>
public sealed class BuilderState
{
    private BuilderPhase _phase;
    private EntityId _constructionSite;

    public BuilderPhase Phase { get => _phase; internal set => _phase = value; }

    /// <summary>The Construction site it builds; none without a Build Order.</summary>
    public EntityId ConstructionSite { get => _constructionSite; internal set => _constructionSite = value; }

    internal void Walk(IStateWalker walker)
    {
        int phase = (int)_phase;
        walker.Walk(ref phase);
        _phase = (BuilderPhase)phase;
        int site = _constructionSite.Value;
        walker.Walk(ref site);
        _constructionSite = new EntityId(site);
    }
}
