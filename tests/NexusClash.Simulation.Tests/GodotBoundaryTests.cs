using System.Linq;
using System.Reflection;

namespace NexusClash.Simulation.Tests;

/// <summary>
/// The simulation library stays outside Godot (ADR 0011): its compiled assembly references no
/// Godot or game assembly.
/// </summary>
public sealed class GodotBoundaryTests
{
    [Fact]
    public void TheSimulationAssemblyReferencesNoGodotOrGameAssembly()
    {
        Assembly simulation = typeof(SimulationVersion).Assembly;

        string[] forbidden = simulation.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => name.StartsWith("Godot", System.StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("NexusClash.Game", System.StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Assert.Empty(forbidden);
    }

    [Fact]
    public void TheSimulationHasASingleVersionNumberAboveZero()
    {
        Assert.True(SimulationVersion.Current > 0);
    }
}
