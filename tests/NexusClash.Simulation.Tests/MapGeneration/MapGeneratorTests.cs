using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>
/// Seam tests for <see cref="MapGenerator"/>: the same Map seed and Map settings always give the
/// same Map, pinned by a golden fingerprint of the terrain, HQs, Obstacles and Clusters.
/// </summary>
public sealed class MapGeneratorTests
{
    private static MapGenerationResult Generate(MapSettings settings, int seed)
    {
        return MapGenerator.Generate(settings, seed, TestMapRules.Shipped());
    }

    [Fact]
    public void SameSeedAndSettingsGiveTheSameMap()
    {
        MapSettings settings = TestMapSettings.Standard(MapShape.Irregular, 112, 88);

        MapGenerationResult first = Generate(settings, 4242);
        MapGenerationResult second = Generate(settings, 4242);

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Equal(first.Map!.Fingerprint, second.Map!.Fingerprint);
    }

    [Fact]
    public void DifferentSeedsGiveDifferentMaps()
    {
        MapGenerationResult first = Generate(TestMapSettings.Default, 1);
        MapGenerationResult second = Generate(TestMapSettings.Default, 2);

        Assert.NotEqual(first.Map!.Fingerprint, second.Map!.Fingerprint);
    }

    [Fact]
    public void DefaultSettingsAndSeedMatchTheGoldenFingerprint()
    {
        // Pinned output of generator version 10. A deliberate generator change bumps
        // MapGenerator.Version and updates this value in the same change (ADR 0008).
        MapGenerationResult result = Generate(TestMapSettings.Default, 12345);

        Assert.Equal(10, MapGenerator.Version);
        Assert.Equal(GoldenDefaultFingerprint, result.Map!.Fingerprint);
    }

    private const string GoldenDefaultFingerprint = "34D6E4D7E1A0DD9A";
}
