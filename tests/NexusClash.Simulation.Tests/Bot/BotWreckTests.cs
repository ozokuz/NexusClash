using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What Bots do about wrecks that fall.</summary>
public sealed class BotWreckTests
{
    private static readonly Vector3 _home = new(-52f, 0f, 0f);

    /// <summary>One near its HQ is taken apart and brought home. One too far away, and one where enemies stand, is left alone.</summary>
    [Theory]
    [InlineData(14f, false, true)]
    [InlineData(95f, false, false)]
    [InlineData(14f, true, false)]
    public void ABotGoesForAWreckWhenThatPays(float meters, bool isGuarded, bool goes)
    {
        Vector3 place = _home + new Vector3(meters, 0f, 0f);
        ScenarioBuilder builder = ScenarioBuilder.OnGeneratedMap(7).OnFlatGround(130, 30)
            .WithChangedDefinitions(whole => whole.With(environments: [.. whole.Environments.Select(world => world with { Fills = [.. world.Fills, TestWrecks.Wreck], ComingDeposits = TestWrecks.Rules, Modes = [], Storm = null })]))
            .WithStep(match =>
            {
                match.AddBuilding(SideId.Cyan, TestMatches.Hq, _home);
                match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(56f, 0f, 0f));
                match.StageComing(0, place, 0.5f);
                if (isGuarded)
                {
                    match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, place + new Vector3(0f, 0f, 6f));
                }
            })
            .WithUnits(SideId.Cyan, TestMatches.Worker, 6).WithoutFogOfWar().WithBot(SideId.Cyan);
        StagedMatch stage = builder.Build();

        bool went = stage.RunUntil(() => stage.Match.Units.Any(unit => stage.Match.ClearErrandOf(unit.Id) is { WithCare: true }), 20f);

        Assert.Equal(goes, went);
        if (goes)
        {
            Assert.True(stage.RunUntil(() => stage.Match.Deposits.Single(deposit => deposit.Fill?.Id == TestWrecks.Wreck.Id).IsDepleted, 120f), "Its Workers never finished.");
        }
    }
}
