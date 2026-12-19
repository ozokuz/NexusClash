using System.Diagnostics.CodeAnalysis;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// What <see cref="MapGenerator.Generate"/> returns: a Map, or a failure with a reason the Host can
/// be shown when the settings can't produce a valid Map within the retry budget.
/// </summary>
public sealed class MapGenerationResult
{
    private MapGenerationResult(GeneratedMap? map, string failureReason, int attemptsUsed)
    {
        Map = map;
        FailureReason = failureReason;
        AttemptsUsed = attemptsUsed;
    }

    public GeneratedMap? Map { get; }

    /// <summary>Why no Map came out; empty on success.</summary>
    public string FailureReason { get; }

    public int AttemptsUsed { get; }

    [MemberNotNullWhen(true, nameof(Map))]
    public bool Succeeded => Map != null;

    public static MapGenerationResult Success(GeneratedMap map, int attemptsUsed) => new(map, string.Empty, attemptsUsed);

    public static MapGenerationResult Failure(string reason, int attemptsUsed) => new(null, reason, attemptsUsed);
}
