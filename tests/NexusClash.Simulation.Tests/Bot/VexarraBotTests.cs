using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>When the Bot casts what Vexarra, the Waking Dream can.</summary>
public sealed class VexarraBotTests
{
    private static readonly DefinitionId _combatRobot = new("combat_robot");

    private static BotHeroStage Vexarra() => new(ShippedCinderhoard.Id, ShippedHeroes.VolcanoNest);

    [Fact]
    public void SheBreathesFireAlongALineOfEnemiesOnly()
    {
        BotHeroStage stage = Vexarra();
        stage.Spawn(SideId.Orange, _combatRobot, new Vector3(3f, 0f, 0f));
        stage.Run(0.5f);
        Assert.DoesNotContain("dragonfire", stage.Casts);

        stage.Spawn(SideId.Orange, _combatRobot, new Vector3(6f, 0f, 0f));
        stage.Run(0.5f);
        Assert.Contains("dragonfire", stage.Casts);
        Assert.DoesNotContain("take_wing", stage.Casts);
    }

    [Fact]
    public void SheLandsOnACrowdInReach()
    {
        BotHeroStage stage = Vexarra();
        for (int i = 0; i < 3; i++)
        {
            stage.Spawn(SideId.Orange, _combatRobot, new Vector3(10f, 0f, i - 1f));
        }

        stage.Run(0.5f);
        Assert.Contains("take_wing", stage.Casts);
        Assert.True(stage.Hero.Forced.IsLeap);
    }

    [Fact]
    public void BadlyHurtSheFliesTowardsHomeOutOfAFight()
    {
        BotHeroStage stage = Vexarra();
        stage.Hero.Position = new Vector3(12f, 0f, 12f);
        float before = Vector3.Distance(stage.Hero.Position, BotHeroStage.Origin);
        stage.Spawn(SideId.Orange, _combatRobot, new Vector3(38f, 0f, 34f));
        TestDamage.Deal(stage.Match, stage.Hero.Id, (int)(stage.Hero.Hp * 0.8f));
        stage.Run(1.5f);

        Assert.Contains("take_wing", stage.Casts);
        Assert.True(Vector3.Distance(stage.Hero.Position, BotHeroStage.Origin) < before - 10f);
    }

    [Fact]
    public void WithoutAFightSheFetchesTheRawResourceTheStockpileHasLeastOf()
    {
        BotHeroStage stage = Vexarra();
        TestMatches.SetGoods(stage.Match, SideId.Cyan, ShippedGoods.Of(wood: 100, ore: 20, crystal: 60));
        stage.Match.AddDeposit(ShippedGoods.Wood, new Vector3(10f, 0f, 0f), 200);
        EntityId ore = stage.Match.AddDeposit(ShippedGoods.Ore, new Vector3(20f, 0f, 0f), 200);
        EntityId scraps = stage.Match.AddDeposit(ShippedGoods.Ore, new Vector3(20f, 0f, 10f), 5);
        EntityId enemy = stage.Spawn(SideId.Orange, _combatRobot, new Vector3(6f, 0f, 0f));
        stage.Run(0.5f);
        Assert.DoesNotContain("airlift", stage.Casts);

        TestDamage.Destroy(stage.Match, enemy);
        stage.Run(1f);
        Assert.Contains("airlift", stage.Casts);
        Assert.Equal(200 - ShippedDefinitions.Effect<FetchFromDeposit>(ShippedHeroes.Vexarra).Amount, stage.Match.GetDeposit(ore).RemainingYield);
        Assert.Equal(5, stage.Match.GetDeposit(scraps).RemainingYield);
    }
}
