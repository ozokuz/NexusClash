using GdUnit4;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Tests.Shared;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.MapGeneration;

/// <summary>Match setup words a Map failure with the Good's authored name, not its id.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MapFailureTextTests
{
    [TestCase]
    public void AFailureAboutARawResourceUsesTheGoodsDisplayName()
    {
        AssertThat(Text(new RawResourceFailure(RawResourceFailureKind.TooFewClusters, ShippedGoods.Wood, 4, 2), attemptsUsed: 0))
            .IsEqual("The Wood Cluster count must be at least 4 to fit 2 Starter Clusters per side.");
        AssertThat(Text(new RawResourceFailure(RawResourceFailureKind.NoRoomForClusters, ShippedGoods.Wood), attemptsUsed: 40))
            .IsEqual("No valid Map in 40 tries. No room for every Wood Cluster.");
    }

    [TestCase]
    public void AnyOtherFailureIsShownAsGiven() =>
        AssertThat(MapFailureText.For(MapGenerationResult.Failure("Elevation levels are off.", 0))).IsEqual("Elevation levels are off.");

    private static string Text(RawResourceFailure failure, int attemptsUsed) =>
        MapFailureText.For(MapGenerationResult.Failure(failure, attemptsUsed));
}
