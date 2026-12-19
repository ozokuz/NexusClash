using GdUnit4;
using NexusClash.Match;
using NexusClash.World.MapGeneration;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.MapGeneration;

/// <summary>
/// Seam tests for <see cref="MapGenerator"/>: the same Map seed and Map settings always give the
/// same Map, pinned by a golden fingerprint of the terrain, HQs, Obstacles and Clusters.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MapGeneratorTests
{
    private static MapGenerationResult Generate(MapSettings settings, int seed)
    {
        return MapGenerator.Generate(settings, seed, MapRequestFactory.FromDefaultRules());
    }

    [TestCase]
    public void SameSeedAndSettingsGiveTheSameMap()
    {
        MapSettings settings = TestMapSettings.Standard(MapShape.Irregular, 112, 88);

        MapGenerationResult first = Generate(settings, 4242);
        MapGenerationResult second = Generate(settings, 4242);

        AssertThat(first.Succeeded).IsTrue();
        AssertThat(second.Succeeded).IsTrue();
        AssertThat(second.Map!.Fingerprint).IsEqual(first.Map!.Fingerprint);
    }

    [TestCase]
    public void DifferentSeedsGiveDifferentMaps()
    {
        MapGenerationResult first = Generate(MatchSettings.Default.Map, 1);
        MapGenerationResult second = Generate(MatchSettings.Default.Map, 2);

        AssertThat(second.Map!.Fingerprint).IsNotEqual(first.Map!.Fingerprint);
    }

    [TestCase]
    public void DefaultSettingsAndSeedMatchTheGoldenFingerprint()
    {
        // Pinned output of generator version 7. A deliberate generator change bumps
        // MapGenerator.Version and updates this value in the same change (ADR 0008).
        MapGenerationResult result = Generate(MatchSettings.Default.Map, 12345);

        AssertThat(MapGenerator.Version).IsEqual(7);
        AssertThat(result.Map!.Fingerprint).IsEqual(GoldenDefaultFingerprint);
    }

    private const string GoldenDefaultFingerprint = "332AC5DC31BDD348";
}

/// <summary>Builds generator requests from the shipped match rules, as a match would.</summary>
internal static class MapRequestFactory
{
    public static MapGenerationRules FromDefaultRules()
    {
        MatchConfig config = MatchConfig.FromRules(MatchConfig.LoadDefaultRules());
        return MapGenerationRules.FromConfig(config);
    }
}
