using System.Collections.Generic;
using GdUnit4;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>
/// The shipped Resources convert to exactly the records the simulation tests, the match trace and the
/// profiler play with, for both Factions: a changed number in a .tres file must be changed there too.
/// </summary>
[TestSuite]
public sealed class ShippedDefinitionsTests
{
    private static readonly MatchDefinitions _expected = ShippedDefinitions.Create();

    [TestCase]
    [RequireGodotRuntime]
    public void TheShippedGoodsUnitsAndBuildingsAreTheRecordsTheSimulationTestsUse()
    {
        MatchDefinitions shipped = MatchConfig.LoadDefault().BuildDefinitions();

        AssertSame(shipped.Goods, _expected.Goods);
        AssertSame(shipped.Units, _expected.Units);
        AssertSame(shipped.Buildings, _expected.Buildings);
        AssertSame(shipped.Recipes, _expected.Recipes);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheShippedFactionsAndRulesAreTheRecordsTheSimulationTestsUse()
    {
        MatchDefinitions shipped = MatchConfig.LoadDefault().BuildDefinitions();

        AssertSame(shipped.Factions, _expected.Factions);
        AssertSame([shipped.BotTuning], [_expected.BotTuning]);
        AssertSame([shipped.Rules], [_expected.Rules]);
    }

    private static void AssertSame<T>(IReadOnlyList<T> shipped, IReadOnlyList<T> expected)
        where T : notnull
    {
        AssertThat(shipped.Count).IsEqual(expected.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            AssertThat(shipped[i].Equals(expected[i]))
                .OverrideFailureMessage($"Shipped: {shipped[i]}\nExpected: {expected[i]}")
                .IsTrue();
        }
    }
}
