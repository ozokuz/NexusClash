using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>What went wrong with the Clusters of one Raw resource.</summary>
public enum RawResourceFailureKind
{
    /// <summary>A Side's Starter Clusters found no room.</summary>
    NoRoomForStarterClusters,

    /// <summary>The Clusters the Map settings ask for found no room.</summary>
    NoRoomForClusters,

    /// <summary>One Side's nearest Deposit is much further than another's.</summary>
    UnfairDistance,

    /// <summary>The Map settings ask for fewer Clusters than the Starter Clusters need.</summary>
    TooFewClusters,
}

/// <summary>A failure about one Raw resource, as data: the game words it with the Good's name.</summary>
/// <param name="Kind">What went wrong.</param>
/// <param name="Good">The Raw resource.</param>
/// <param name="ClustersNeeded">For <see cref="RawResourceFailureKind.TooFewClusters"/>, the fewest Clusters that would do.</param>
/// <param name="StartersPerSide">For <see cref="RawResourceFailureKind.TooFewClusters"/>, the Starter Clusters each Side gets.</param>
public sealed record RawResourceFailure(RawResourceFailureKind Kind, DefinitionId Good, int ClustersNeeded = 0, int StartersPerSide = 0);

/// <summary>Why a generator stage or check turned a Map down; <see cref="None"/> when it did not.</summary>
/// <param name="Reason">The reason in words, naming a Good only by its id; empty for none.</param>
/// <param name="RawResource">What the reason is about when it is one Raw resource.</param>
public sealed record MapFailure(string Reason, RawResourceFailure? RawResource = null)
{
    public static MapFailure None { get; } = new(string.Empty);

    public bool IsNone => Reason.Length == 0;

    public static implicit operator MapFailure(string reason) => new(reason);

    public static implicit operator MapFailure(RawResourceFailure failure) => new($"{failure.Kind}: {failure.Good}.", failure);
}
