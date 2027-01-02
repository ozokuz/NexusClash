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
        StagedMatch stage = Stage(meters, isGuarded, TestMatches.Hq, TestMatches.Worker, TestWrecks.Wreck);

        Assert.Equal(goes, Goes(stage));
        if (goes)
        {
            Assert.True(stage.RunUntil(() => stage.Match.Deposits.Single(deposit => deposit.Fill?.Id == TestWrecks.Wreck.Id).IsDepleted, 120f), "Its Workers never finished.");
        }
    }

    /// <summary>No fighter of the Gorrakai costs Metal, but their Heroes do.</summary>
    [Fact]
    public void ItAlsoGoesForWhatOnlyItsHeroCosts() =>
        Assert.True(Goes(Stage(14f, isGuarded: false, ShippedGorrakai.Hq, ShippedGorrakai.Worker, TestWrecks.Wreck with { Good = ShippedGoods.Metal }, ShippedGorrakai.Id)));

    private static bool Goes(StagedMatch stage) =>
        stage.RunUntil(() => stage.Match.Units.Any(unit => stage.Match.ClearErrandOf(unit.Id) is { WithCare: true }), 20f);

    private static StagedMatch Stage(float meters, bool isGuarded, DefinitionId hq, DefinitionId worker, FillRecord wreck, DefinitionId? faction = null)
    {
        Vector3 place = _home + new Vector3(meters, 0f, 0f);
        ScenarioBuilder builder = ScenarioBuilder.OnGeneratedMap(7).OnFlatGround(130, 30);
        if (faction is DefinitionId own)
        {
            builder = builder.WithDefinitions(ShippedDefinitions.For(own, TestFactions.Clankers)).WithFactions(own, TestFactions.Clankers);
        }

        return builder
            .WithChangedDefinitions(whole => whole.With(environments: [.. whole.Environments.Select(world => world with { Fills = [.. world.Fills, wreck], ComingDeposits = world.Fills.Count > 0 ? TestWrecks.Rules : null, Modes = [], Storm = null })]))
            .WithStep(match =>
            {
                match.AddBuilding(SideId.Cyan, hq, _home);
                match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(56f, 0f, 0f));
                match.StageComing(0, place, 0.5f);
                if (isGuarded)
                {
                    match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, place + new Vector3(0f, 0f, 6f));
                }
            })
            .WithUnits(SideId.Cyan, worker, 6).WithoutFogOfWar().WithBot(SideId.Cyan).Build();
    }
}
