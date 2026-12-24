using System.Diagnostics.CodeAnalysis;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// What <see cref="MapGenerator.Generate"/> returns: a Map, or a failure with a reason the Host can
/// be shown when the settings can't produce a valid Map within the retry budget.
/// </summary>
public sealed class MapGenerationResult
{
    private readonly MapFailure _failure;

    private MapGenerationResult(GeneratedMap? map, MapFailure failure, int attemptsUsed)
    {
        Map = map;
        _failure = failure;
        AttemptsUsed = attemptsUsed;
    }

    public GeneratedMap? Map { get; }

    /// <summary>Why no Map came out, naming a Good only by its id; empty on success.</summary>
    public string FailureReason => _failure.Reason;

    /// <summary>What <see cref="FailureReason"/> is about when it is one Raw resource, for the game to word.</summary>
    public RawResourceFailure? RawResourceFailure => _failure.RawResource;

    public int AttemptsUsed { get; }

    [MemberNotNullWhen(true, nameof(Map))]
    public bool Succeeded => Map != null;

    public static MapGenerationResult Success(GeneratedMap map, int attemptsUsed) => new(map, MapFailure.None, attemptsUsed);

    public static MapGenerationResult Failure(MapFailure failure, int attemptsUsed) => new(null, failure, attemptsUsed);
}
