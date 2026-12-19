using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Tests.Shared;

/// <summary>Map settings for tests, built on the Standard Map preset authored in match_rules.tres.</summary>
internal static class TestMapSettings
{
    /// <summary>The Standard Map settings with another Shape, Width and Depth.</summary>
    public static MapSettings Standard(MapShape shape, int width, int depth)
        => MatchSettings.Default.Map with { Shape = shape, Width = width, Depth = depth };
}
