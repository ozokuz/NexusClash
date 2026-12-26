using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Research.Paths;

/// <summary>What whoever tunes research can set without editing a file: <c>RESEARCH_CHANGES</c>, separated by semicolons, plays with other numbers (<see cref="DefinitionOverrides"/>).</summary>
internal static class ResearchPlay
{
    private static readonly string[] _changes = (Environment.GetEnvironmentVariable("RESEARCH_CHANGES") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);

    public static MatchDefinitions Changed(MatchDefinitions shipped) => DefinitionOverrides.With(shipped, _changes);
}
