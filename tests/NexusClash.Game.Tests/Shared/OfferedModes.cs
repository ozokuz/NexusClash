using System;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Tests.Shared;

/// <summary>Has Match setup offer every shipped Match mode, as it will once they can all be played, or only some, until disposed.</summary>
internal sealed class OfferedModes : IDisposable
{
    private readonly (MatchModeDefinition Mode, bool Offered)[] _usual = [.. MatchConfig.AvailableModes.Select(mode => (mode, mode.Offered))];

    /// <summary>Offers <paramref name="only"/>, or every mode when none is named.</summary>
    public OfferedModes(params DefinitionId[] only)
    {
        foreach ((MatchModeDefinition mode, bool _) in _usual)
        {
            mode.Offered = only.Length == 0 || only.Contains(new DefinitionId(mode.Id));
        }
    }

    public void Dispose()
    {
        foreach ((MatchModeDefinition mode, bool offered) in _usual)
        {
            mode.Offered = offered;
        }
    }
}
