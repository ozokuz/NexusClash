using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Match;

public sealed partial class MatchController
{
    private StumpForecast? _stumps;
    private MatchDefinitions? _stumpsOf;

    /// <summary>What the local viewer can tell of the empty place <paramref name="deposit"/> left; null for one that is no stump of a fill that comes back.</summary>
    public StumpOutlook? OutlookOf(DepositView deposit) => _lastView == null ? null : _stumps?.Of(deposit, _lastView);

    /// <summary>Takes in <see cref="LastView"/>. It has to see every view, on the Host and on a Guest: what it says rests on who passed in them.</summary>
    private void WatchStumps()
    {
        if (_lastView == null || Definitions == null || _config == null)
        {
            return;
        }

        if (!ReferenceEquals(_stumpsOf, Definitions))
        {
            (_stumpsOf, _stumps) = (Definitions, StumpForecast.For(Definitions, StartSettings()));
        }

        _stumps?.Update(_lastView);
    }
}
