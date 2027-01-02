using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Match;

public sealed partial class MatchController
{
    /// <summary>What a LAN Guest worked out of the ways to sites in a wood, for the next look at the cursor.</summary>
    internal SiteWays SiteWays { get; } = new();

    private KnownCover? _cover;
    private MatchDefinitions? _coverOf;
    private MatchView? _coverSeen;
    private KnownCover? _airCover;
    private MatchDefinitions? _airCoverOf;
    private MatchView? _airCoverSeen;
    private KnownCover? _warmth;
    private MatchDefinitions? _warmthOf;
    private MatchView? _warmthSeen;
    private KnownCover? _ceiling;
    private MatchDefinitions? _ceilingOf;
    private MatchView? _ceilingSeen;

    /// <summary>The cover from the coming Storm as the local viewer knows it from <see cref="LastView"/>; null in a match without any.</summary>
    public KnownCover? Cover => Known(ref _cover, ref _coverOf, ref _coverSeen, KnownCover.For);

    /// <summary>Where the local player's people can breathe, as far as the viewer knows; null in a match where nobody carries air.</summary>
    public KnownCover? AirCover => Known(ref _airCover, ref _airCoverOf, ref _airCoverSeen, KnownCover.ForAir);

    /// <summary>Where it is warm, as far as the viewer knows; null in a match where the local player's people mind no cold.</summary>
    public KnownCover? WarmGround => Definitions != null && _lastView?.SideOf(LocalSide) is { } side && Definitions.GetFaction(side.Faction).NeedFor(NeedKind.Warmth) != null
        ? Known(ref _warmth, ref _warmthOf, ref _warmthSeen, KnownCover.ForWarmth) : null;

    /// <summary>Where the ceiling holds, as far as the viewer knows; null in a world where none comes down.</summary>
    public KnownCover? HeldCeiling => Known(ref _ceiling, ref _ceilingOf, ref _ceilingSeen, KnownCover.ForCeiling);

    private KnownCover? Known(ref KnownCover? cover, ref MatchDefinitions? of, ref MatchView? seen, System.Func<MatchDefinitions, MatchStartSettings, KnownCover?> make)
    {
        if (_lastView == null || Definitions == null || _config == null)
        {
            return null;
        }

        if (!ReferenceEquals(of, Definitions))
        {
            (of, cover) = (Definitions, make(Definitions, StartSettings()));
        }

        if (cover != null && !ReferenceEquals(seen, _lastView))
        {
            seen = _lastView;
            cover.Update(_lastView, IsSpectating ? SideId.Neutral : LocalSide);
        }

        return cover;
    }
}
