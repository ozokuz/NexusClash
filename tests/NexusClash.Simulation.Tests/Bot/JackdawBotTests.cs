using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>When the Bot casts what Captain Jackdaw Finch can.</summary>
public sealed class JackdawBotTests
{
    private static BotHeroStage Jackdaw() => new(ShippedBlackquill.Id, ShippedHeroes.WreckedProw);

    [Fact]
    public void HeSwingsThroughTwoEnemiesToABuildingBehindThem()
    {
        BotHeroStage stage = Jackdaw();
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(4f, 0f, 0f));
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(6f, 0f, 0f));
        stage.Run(0.3f);
        Assert.DoesNotContain("grapple", stage.Casts);

        stage = Jackdaw();
        stage.Match.AddBuilding(SideId.Orange, TestMatches.Station, BotHeroStage.Origin + new Vector3(11f, 0f, 0f));
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(4f, 0f, 0f));
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(6f, 0f, 0f));
        stage.Run(0.3f);
        Assert.Contains("grapple", stage.Casts);
    }

    [Fact]
    public void BadlyHurtHeSwingsTowardsHomeOutOfAFight()
    {
        BotHeroStage stage = Jackdaw();
        stage.Hero.Position = new Vector3(8f, 0f, 8f);
        float before = Vector3.Distance(stage.Hero.Position, BotHeroStage.Origin);
        stage.Match.AddBuilding(SideId.Cyan, ShippedBlackquill.CrowsNest, new Vector3(0f, 0f, 0f));
        stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(34f, 0f, 30f));
        TestDamage.Deal(stage.Match, stage.Hero.Id, (int)(stage.Hero.Hp * 0.8f));
        stage.Run(1.5f);

        Assert.Contains("grapple", stage.Casts);
        Assert.True(Vector3.Distance(stage.Hero.Position, BotHeroStage.Origin) < before - 6f);
    }

    [Fact]
    public void HeCutsAtTwoEnemiesOrOneHeWouldFinish()
    {
        BotHeroStage stage = Jackdaw();
        EntityId first = stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(1.5f, 0f, 0f));
        stage.Run(0.3f);
        Assert.DoesNotContain("cutlass_flurry", stage.Casts);

        BladeFlurry flurry = ShippedDefinitions.Effect<BladeFlurry>(ShippedHeroes.JackdawFinch);
        stage.Match.GetUnit(first).TakeDamage(stage.Match.GetUnit(first).Hp - flurry.Damage - flurry.WeakestDamage);
        stage.Run(0.3f);
        Assert.Contains("cutlass_flurry", stage.Casts);
    }

    [Fact]
    public void WithoutAFightHeGoesToBreakTheNearestDefenceBuildingAndStaysAtIt()
    {
        // Far from the HQ, where a Turret is no threat to it.
        BotHeroStage stage = Jackdaw();
        stage.Hero.Position = new Vector3(8f, 0f, 8f);
        stage.Match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(8f, 0f, 14f));
        EntityId turret = stage.Match.AddBuilding(SideId.Orange, TestMatches.Turret, new Vector3(15f, 0f, 8f));
        EntityId robot = stage.Match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(10f, 0f, 5f));
        stage.Run(0.3f);
        Assert.DoesNotContain("everything_not_nailed_down", stage.Casts);

        TestDamage.Destroy(stage.Match, robot);
        stage.Run(ShippedDefinitions.Effect<GutBuilding>(ShippedHeroes.JackdawFinch).Seconds + 5f);
        Assert.Contains("everything_not_nailed_down", stage.Casts);
        Assert.True(stage.Match.GetBuilding(turret).Conditions.IsBroken);
    }
}
