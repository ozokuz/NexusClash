using System.Linq;
using GdUnit4;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;
using SimulationTestMapRules = NexusClash.Simulation.Tests.Shared.TestMapRules;
using SimulationTestMapSettings = NexusClash.Simulation.Tests.Shared.TestMapSettings;

namespace NexusClash.Tests.World.MapGeneration;

/// <summary>
/// The game converts match_rules.tres and the catalogs into the simulation's Map generator rules
/// when a match starts. The simulation tests build the same rules directly; these tests check the
/// two agree, so the xUnit Map generator tests run on exactly the authored tuning.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MapGenerationRulesConfigTests
{
    [TestCase]
    public void MatchRulesConvertToTheRulesTheSimulationTestsUse()
    {
        var converted = MapGenerationRules.FromConfig(MatchConfig.FromRules(MatchConfig.LoadDefaultRules()));
        MapGenerationRules expected = SimulationTestMapRules.Shipped();

        AssertThat(converted.ObstacleShapes.SequenceEqual(expected.ObstacleShapes)).IsTrue();
        AssertThat(converted with { ObstacleShapes = expected.ObstacleShapes }).IsEqual(expected);
    }

    [TestCase]
    public void TheFormatComesFromTheMatchConfig()
    {
        var config = MatchConfig.FromRules(MatchConfig.LoadDefaultRules());
        config.Format = MatchFormat.FreeForAllFour;

        AssertThat(MapGenerationRules.FromConfig(config).Format).IsEqual(MatchFormat.FreeForAllFour);
    }

    [TestCase]
    public void TheStandardMapPresetIsTheMapSettingsTheSimulationTestsUse()
    {
        AssertThat(MatchSettings.Default.Map).IsEqual(SimulationTestMapSettings.Default);
    }

    [TestCase]
    public void AnEmptyDefinitionGivesRulesTheGeneratorRefuses()
    {
        // A definition without match_rules.tres's values: the generator fails cleanly before any attempt.
        MapGenerationRules blank = new MapGenerationDefinition().ToRules();
        MapGenerationResult result = MapGenerator.Generate(SimulationTestMapSettings.Default, 1, blank);

        AssertThat(result.Succeeded).IsFalse();
        AssertThat(result.AttemptsUsed).IsEqual(0);
        AssertThat(result.FailureReason).IsNotEmpty();
    }
}
