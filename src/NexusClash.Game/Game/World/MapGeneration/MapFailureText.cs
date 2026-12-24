using NexusClash.Data;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World.MapGeneration;

/// <summary>Words why the Map generator made no Map, with the Goods' names for the player.</summary>
public static class MapFailureText
{
    /// <summary>Why <paramref name="result"/> has no Map; empty when it has one.</summary>
    public static string For(MapGenerationResult result)
    {
        if (result.RawResourceFailure is not RawResourceFailure failure)
        {
            return result.FailureReason;
        }

        string good = GoodCatalog.GetDisplayName(failure.Good);
        string reason = failure.Kind switch
        {
            RawResourceFailureKind.NoRoomForStarterClusters => $"No room for every Starter {good} Cluster.",
            RawResourceFailureKind.NoRoomForClusters => $"No room for every {good} Cluster.",
            RawResourceFailureKind.UnfairDistance => $"One side's nearest {good} is much further than another's.",
            RawResourceFailureKind.TooFewClusters => $"The {good} Cluster count must be at least {failure.ClustersNeeded} to fit {failure.StartersPerSide} Starter Clusters per side.",
            _ => result.FailureReason,
        };
        return result.AttemptsUsed > 0 ? $"No valid Map in {result.AttemptsUsed} tries. {reason}" : reason;
    }
}
