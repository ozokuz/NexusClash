using NexusClash.Simulation;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Match;

public sealed partial class MatchController
{
    private KnownCover? _cover;
    private MatchDefinitions? _coverOf;
    private MatchView? _coverSeen;

    /// <summary>The cover from the coming Storm as the local viewer knows it from <see cref="LastView"/>; null in a match without any.</summary>
    public KnownCover? Cover
    {
        get
        {
            if (_lastView == null || Definitions == null || _config == null)
            {
                return null;
            }

            if (!ReferenceEquals(_coverOf, Definitions))
            {
                (_coverOf, _cover) = (Definitions, KnownCover.For(Definitions, StartSettings()));
            }

            if (_cover != null && !ReferenceEquals(_coverSeen, _lastView))
            {
                _coverSeen = _lastView;
                _cover.Update(_lastView, IsSpectating ? SideId.Neutral : LocalSide);
            }

            return _cover;
        }
    }
}
