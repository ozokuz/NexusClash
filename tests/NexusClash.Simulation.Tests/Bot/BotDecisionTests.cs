using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// The Bot's decisions one at a time (<see cref="StageScenarios.BotDecisions"/>): it puts idle
/// Workers to work at a Station or a Construction site and keeps its Robot Factory busy, answers an attack on its HQ, sends a full wave at the
/// enemy HQ, and Deconstructs a Station whose Deposits ran out and builds another, never Demolishing.
/// </summary>
public sealed class BotDecisionTests
{
    private const float DecisionSeconds = 10f;

    [Fact]
    public void TheBotPutsAnIdleWorkerToWorkAndQueuesRobots()
    {
        StagedMatch staged = StageScenarios.BotDecisions().WithRobots(SideId.Cyan, TestMatches.Worker, 1, loaded: false).Build();
        EntityId idle = staged.Match.Robots.Last(robot => robot.Side == SideId.Cyan && robot.Gathering != null).Id;
        List<AppliedOrder> applied = new();

        staged.RunFor(DecisionSeconds, result => applied.AddRange(result.Applied.Where(a => a.Phase == MatchOrderPhase.Bots)));

        Assert.Contains(applied, a => a.Order.Kind is MatchOrderKind.AssignWorker or MatchOrderKind.Build && a.Order.Robots.Contains(idle));
        Assert.Contains(applied, a => a.Order.Kind == MatchOrderKind.EnqueueRobot);
    }

    [Fact]
    public void AnAttackOnItsHqRecallsTheBotsRobotsToFightTheAttacker()
    {
        StagedMatch staged = StageScenarios.BotDecisions()
            .WithRobots(SideId.Cyan, TestMatches.CombatRobot, 2)
            .WithRobots(SideId.Orange, TestMatches.CombatRobot, 1, besideHqOf: SideId.Cyan)
            .Build();
        Match match = staged.Match;
        EntityId raider = match.Robots.Single(robot => robot.Side == SideId.Orange && robot.PicksTargets).Id;
        List<AppliedOrder> applied = new();
        applied.AddRange(staged.Runner.Step(
            [new SubmittedOrder(SideId.Orange, MatchOrder.ForRobots(MatchOrderKind.Attack, SideId.Orange, [raider], match.StartingHqOf(SideId.Cyan)))]).Applied);

        bool recalled = staged.RunUntil(() => staged.BotOf(SideId.Cyan).IsHqRecallActive, DecisionSeconds, result => applied.AddRange(result.Applied));
        staged.RunFor(1f, result => applied.AddRange(result.Applied));

        Assert.True(recalled, $"Cyan's Bot didn't answer the attack on its HQ within {DecisionSeconds} s.");
        Assert.Contains(applied, a => a.Phase == MatchOrderPhase.Bots && a.Order.Side == SideId.Cyan && a.Order.Kind == MatchOrderKind.Attack && a.Order.Target == raider);
    }

    [Fact]
    public void AFullWaveAttackMovesOnTheEnemyHq()
    {
        StagedMatch staged = StageScenarios.BotDecisions().WithRobots(SideId.Cyan, TestMatches.CombatRobot, StageScenarios.ArmySize).Build();
        Match match = staged.Match;
        Vector3 enemyHq = match.GetBuilding(match.StartingHqOf(SideId.Orange)).Position;
        List<MatchOrder> waves = new();

        staged.RunUntil(() => waves.Count > 0, DecisionSeconds, result =>
            waves.AddRange(result.Applied.Where(a => a.Phase == MatchOrderPhase.Bots && a.Order.Kind == MatchOrderKind.AttackMove).Select(a => a.Order)));

        Assert.True(waves.Count > 0, $"Cyan's Bot sent no wave within {DecisionSeconds} s.");
        Assert.True(Vector3.Distance(waves[0].Point, enemyHq) < 0.5f, $"The wave heads for {waves[0].Point}, not Orange's HQ at {enemyHq}.");
        Assert.Equal(1, staged.BotOf(SideId.Cyan).LaunchCount);
    }

    [Fact]
    public void TheBotDeconstructsAStationWhoseDepositsRanOutAndBuildsAnother()
    {
        StagedMatch staged = StageScenarios.BotDecisions().Build();
        Match match = staged.Match;
        BuildingState station = match.Buildings.Single(b => b.Side == SideId.Cyan && b.Definition == TestMatches.Station);
        float range = match.Definitions.Rules.ResourceStationDepositRange;
        foreach (DepositState deposit in match.Deposits.Where(d => d.Good == RawResourceType.Wood && Horizontal(d.Position, station.Position) <= range))
        {
            match.ExtractFromDeposit(deposit.Id, deposit.RemainingYield);
        }

        List<AppliedOrder> applied = new();
        bool replaced = staged.RunUntil(
            () => !match.TryGetBuilding(station.Id, out BuildingState left) || !left.IsAlive
                ? match.Buildings.Any(b => b.IsOperational && b.Side == SideId.Cyan && b.Definition == TestMatches.Station)
                : false,
            60f,
            result => applied.AddRange(result.Applied));

        Assert.True(replaced, "Cyan's Bot neither took down its depleted Wood Station nor built another.");
        Assert.Contains(applied, a => a.Phase == MatchOrderPhase.Bots && a.Order.Kind == MatchOrderKind.Deconstruct && a.Order.Target == station.Id);
        Assert.DoesNotContain(applied, a => a.Order.Kind == MatchOrderKind.Demolish);
    }

    private static float Horizontal(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}
