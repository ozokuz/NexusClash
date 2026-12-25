using System;
using System.Linq;
using NexusClash.Match;

namespace NexusClash.Tests.Shared;

/// <summary>Has Match setup offer every shipped Match mode, as it will once they can all be played, until disposed.</summary>
internal sealed class OfferedModes : IDisposable
{
    private readonly MatchModeDefinition[] _hidden = [.. MatchConfig.AvailableModes.Where(mode => !mode.Offered)];

    public OfferedModes() => Offer(true);

    public void Dispose() => Offer(false);

    private void Offer(bool offered)
    {
        foreach (MatchModeDefinition mode in _hidden)
        {
            mode.Offered = offered;
        }
    }
}
