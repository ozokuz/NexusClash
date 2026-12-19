using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

public sealed partial class MatchController
{
    /// <summary>The definition records converted from this match's Resources when it started; null before that.</summary>
    public MatchDefinitions? Definitions { get; private set; }
}
