using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Tests.Shared.Traces;
using Xunit;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>
/// Pins how matches play: fixed scenarios must give the trace committed as their baseline. Unlike a
/// state hash, the trace stays the same when only the layout of the state changes, so it shows that a
/// refactor left play alone. See CODING_STANDARDS.md, "Tests", for when a baseline may be rewritten.
/// </summary>
public sealed class MatchTraceTests
{
    private const string Opening = "BotOpening";
    private const string Economy = "Economy";
    private const string Combat = "FourSideCombat";
    private const string Result = "Result";

    private static readonly StageScenario[] _scenarios =
    [
        new(Opening, 120f, () => StageScenarios.EarlyEconomy(seed: 7)),
        new(Economy, 90f, () => StageScenarios.BaseExpansion()),
        new(Combat, 90f, () => StageScenarios.MidGameCombat(MatchFormat.TwoVsTwo)),
        new(Result, 240f, () => StageScenarios.LateGameAssault()),
    ];

    [Fact]
    public void EveryScenarioPlaysAsItsBaselineSays()
    {
        bool[] rearmed = new bool[_scenarios.Length];
        MatchTrace[] traces = ParallelWork.Run([.. Enumerable.Range(0, _scenarios.Length)], i =>
        {
            StagedMatch staged = _scenarios[i].Declare().Build();
            return MatchTrace.Record(staged, _scenarios[i].Seconds, () => rearmed[i] |= IsAnyRobotRearming(staged));
        });

        // The scenarios must keep reaching what they are here to pin.
        Assert.True(rearmed[Array.FindIndex(_scenarios, scenario => scenario.Name == Combat)], "No Robot went to Rearm in the combat scenario.");
        TraceEntry outcome = Traced(Result).Samples[^1].Entries.Single(entry => entry.Kind == "outcome");
        Assert.StartsWith("won by", outcome.Value, StringComparison.Ordinal);

        if (MatchTraceBaselines.IsUpdating)
        {
            foreach (StageScenario scenario in _scenarios)
            {
                MatchTraceBaselines.Save(scenario.Name, Traced(scenario.Name));
            }

            Assert.Skip("Recorded the match trace baselines instead of checking them.");
        }

        List<string> differences = [];
        foreach (StageScenario scenario in _scenarios)
        {
            if (MatchTraceBaselines.Load(scenario.Name).DescribeDifference(Traced(scenario.Name), scenario.Name) is string difference)
            {
                differences.Add(difference);
            }
        }

        Assert.True(
            differences.Count == 0,
            $"{string.Join("\n", differences)}\nMatches no longer play as they did. A refactor must not cause this: fix the change. "
            + $"Only for an intended gameplay change, record new baselines with: {MatchTraceBaselines.UpdateCommand}");

        MatchTrace Traced(string name) => traces[Array.FindIndex(_scenarios, scenario => scenario.Name == name)];
    }

    [Fact]
    public void AChangedCombatNumberIsReportedWithItsScenarioTickAndEntity()
    {
        AssertReported(Combat, 60f, robot => robot.Weapon is { PicksTargets: true } weapon ? robot with { Weapon = weapon with { Damage = weapon.Damage + 1 } } : robot);
    }

    [Fact]
    public void AChangedGatheringNumberIsReportedWithItsScenarioTickAndEntity()
    {
        AssertReported(Economy, 30f, robot => robot.Gathering is { } gathering ? robot with { Gathering = gathering with { FillSeconds = gathering.FillSeconds + 0.5f } } : robot);
    }

    [Fact]
    public void ATraceReadsBackFromItsText()
    {
        MatchTrace trace = OneRobot("worker cyan hp=80 at=1.5,0,-2");

        Assert.Null(MatchTrace.Parse(trace.Format()).DescribeDifference(trace, "Any"));
    }

    [Fact]
    public void ARobotOnlyOneTraceHasIsReported()
    {
        MatchTrace with = OneRobot("worker cyan hp=80 at=1.5,0,-2");
        MatchTrace without = new([new TraceSample(100, [new TraceEntry("goods", "cyan", "")])]);

        Assert.Contains("tick 100: robot 12", with.DescribeDifference(without, "Any"), StringComparison.Ordinal);
        Assert.Contains("tick 100: robot 12", without.DescribeDifference(with, "Any"), StringComparison.Ordinal);
    }

    [Fact]
    public void ATraceThatEndsEarlyIsReported()
    {
        MatchTrace trace = OneRobot("worker cyan hp=80 at=1.5,0,-2");

        Assert.Contains("in length", trace.DescribeDifference(new MatchTrace([]), "Any"), StringComparison.Ordinal);
    }

    private static MatchTrace OneRobot(string value) =>
        new([new TraceSample(100, [new TraceEntry("robot", "12", value), new TraceEntry("goods", "cyan", "")])]);

    /// <summary>Plays the first <paramref name="seconds"/> of a scenario with changed Robots; its baseline must report it.</summary>
    private static void AssertReported(string name, float seconds, Func<RobotRecord, RobotRecord> change)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchDefinitions changed = new(
            shipped.Rules, shipped.BotTuning, shipped.Goods, [.. shipped.Robots.Select(change)], shipped.Buildings, shipped.Recipes);
        StagedMatch staged = _scenarios.Single(scenario => scenario.Name == name).Declare().WithDefinitions(changed).Build();

        string? difference = MatchTraceBaselines.Load(name).DescribeDifference(MatchTrace.Record(staged, seconds), name);

        Assert.Matches($"^Match trace \"{name}\" differs from its baseline at tick \\d+: (robot|building|deposit|goods) \\w+ ", difference);
    }

    private static bool IsAnyRobotRearming(StagedMatch staged)
    {
        foreach (RobotState robot in staged.Match.Robots)
        {
            if (robot is { IsAlive: true, Weapon.Order: CombatOrder.Rearming })
            {
                return true;
            }
        }

        return false;
    }
}
