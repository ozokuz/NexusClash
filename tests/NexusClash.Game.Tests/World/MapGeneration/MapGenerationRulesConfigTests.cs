using System.Linq;
using GdUnit4;
using NexusClash.Data;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Goods;
using NexusClash.Tools;
using NexusClash.World;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;
using SimulationTestMapSettings = NexusClash.Simulation.Tests.Shared.TestMapSettings;

namespace NexusClash.Tests.World.MapGeneration;

/// <summary>
/// The game converts match_rules.tres and the catalogs into the simulation's Map generator rules
/// when a match starts.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MapGenerationRulesConfigTests
{
    [TestCase]
    public void TheFormatComesFromTheMatchConfig()
    {
        var config = MatchConfig.FromRules(MatchConfig.LoadDefaultRules());
        config.Format = MatchFormat.FreeForAllFour;

        AssertThat(MapGenerationRules.FromConfig(config).Format).IsEqual(MatchFormat.FreeForAllFour);
    }

    [TestCase]
    public void TheShippedRulesWorkAndFitTheDepositsAndWorkersInTheGame()
    {
        var config = MatchConfig.LoadDefault();
        var rules = MapGenerationRules.FromConfig(config);

        AssertThat(rules.Problem()).IsEmpty();
        AssertThat(rules.InteractionReach).IsEqual(config.Units.Worker.InteractionReach);
        foreach (RawResourceDefinition raw in MatchConfig.AvailableEnvironments.SelectMany(environment => environment.RawResources))
        {
            Deposit deposit = (raw.DepositScene ?? GoodCatalog.GetDepositDefinition(new DefinitionId(raw.Good))!.Value.Scene).Instantiate<Deposit>();
            AssertThat(deposit.FootprintSize).IsEqual(rules.DepositFootprint.ToGodot());
            deposit.Free();
        }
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
