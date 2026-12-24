using System;
using System.IO;

namespace NexusClash.Simulation.Tests.Shared.Traces;

/// <summary>
/// The committed baseline of every traced scenario, one text file each in the test project's
/// <c>Matches/TraceBaselines/</c>, read and rewritten in the source tree.
/// </summary>
internal static class MatchTraceBaselines
{
    /// <summary>The one command that rewrites the baselines.</summary>
    public const string UpdateCommand = "uv run tools/update_match_traces.py";

    /// <summary>Set to 1 by <see cref="UpdateCommand"/>: record the baselines instead of checking them.</summary>
    private const string UpdateVariable = "NEXUSCLASH_UPDATE_MATCH_TRACES";

    public static bool IsUpdating => Environment.GetEnvironmentVariable(UpdateVariable) == "1";

    public static MatchTrace Load(string scenario)
    {
        string path = PathOf(scenario);
        return File.Exists(path)
            ? MatchTrace.Parse(File.ReadAllText(path))
            : throw new FileNotFoundException($"Match trace \"{scenario}\" has no baseline. Record it with: {UpdateCommand}", path);
    }

    public static void Save(string scenario, MatchTrace trace) => File.WriteAllText(PathOf(scenario), trace.Format());

    private static string PathOf(string scenario)
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "NexusClash.Simulation.Tests.csproj")))
            {
                return Path.Combine(folder.FullName, "Matches", "TraceBaselines", $"{scenario}.txt");
            }
        }

        throw new DirectoryNotFoundException($"The test project's folder is not above {AppContext.BaseDirectory}.");
    }
}
