using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>When the Bot casts what Sir Bumble can.</summary>
public sealed class BumbleBotTests
{
    private static BotHeroStage Bumble() => new(ShippedCombhold.Id, ShippedHeroes.WaxGate);

    [Fact]
    public void HeFliesAtTheMostDangerousEnemyOnceFightersAreBesideHim()
    {
        BotHeroStage stage = Bumble();
        stage.Spawn(SideId.Orange, ShippedHeroes.Foreman, new Vector3(4f, 0f, 3f));
        EntityId worst = stage.Spawn(SideId.Orange, ShippedHeroes.Bulwark, new Vector3(7f, 0f, 0f));
        stage.Run(0.5f);
        Assert.DoesNotContain("lance_charge", stage.Casts);

        stage.Spawn(SideId.Cyan, ShippedCombhold.DroneGuard, new Vector3(1f, 0f, 0f));
        stage.Run(0.7f);

        Assert.Contains("lance_charge", stage.Casts);
        Assert.True(stage.Match.GetUnit(worst).Conditions.IsStunned);
    }

    [Theory]
    [InlineData(3, 2, true)]
    [InlineData(3, 0, false)] // Nobody beside him to spare.
    [InlineData(1, 2, false)] // One enemy is no reason.
    public void HeHoldsTheGateAgainstAClusterBesideHisFighters(int enemies, int friends, bool holds)
    {
        BotHeroStage stage = Bumble();
        for (int i = 0; i < friends; i++)
        {
            stage.Spawn(SideId.Cyan, ShippedCombhold.DroneGuard, new Vector3(-1.5f, 0f, i - 0.5f));
        }

        for (int i = 0; i < enemies; i++)
        {
            stage.Spawn(SideId.Orange, TestMatches.CombatRobot, new Vector3(3f, 0f, i - 1f));
        }

        stage.Run(1f);

        Assert.Equal(holds, stage.Casts.Contains("hold_the_gate"));
    }

    [Fact]
    public void HeSealsAHurtBuildingUnderAttackAndNoOther()
    {
        BotHeroStage stage = Bumble();
        EntityId hive = stage.Match.AddBuilding(SideId.Cyan, ShippedCombhold.HexHive, BotHeroStage.Origin + new Vector3(4f, 0f, 0f));
        stage.Run(1f);
        Assert.DoesNotContain("seal_the_cell", stage.Casts);

        TestDamage.Deal(stage.Match, hive, stage.Match.GetBuilding(hive).MaxHp * 7 / 10);
        stage.Run(1f);

        Assert.Contains("seal_the_cell", stage.Casts);
        Assert.True(stage.Match.GetBuilding(hive).Conditions.IsBraced);
    }
}
