using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>When the Bot casts what Queen Amberlyn IV can.</summary>
public sealed class AmberlynBotTests
{
    private static BotHeroStage Amberlyn() => new(ShippedCombhold.Id, ShippedHeroes.QueenCell);

    [Fact]
    public void InAFightSheSwarmsTheSturdiestFighterAndJelliesAStingerOnItsWay()
    {
        BotHeroStage stage = Amberlyn();
        EntityId guard = stage.Spawn(SideId.Cyan, ShippedCombhold.DroneGuard, new Vector3(-1f, 0f, 1f));
        EntityId stinger = stage.Spawn(SideId.Cyan, ShippedCombhold.Stinger, new Vector3(-2f, 0f, 0f));
        stage.Run(1f);
        Assert.Empty(stage.Casts.Except(["royal_decree"]));

        EntityId weak = stage.Spawn(SideId.Orange, ShippedCinderhoard.Spearling, new Vector3(4f, 0f, 2f));
        EntityId strong = stage.Spawn(SideId.Orange, TestDamage.Striker, new Vector3(6f, 0f, 0f));
        stage.Match.SetAmmo(strong, 0);
        TestOrders.For(stage.Match, MatchOrderKind.Attack, [stinger], strong);
        stage.Run(0.3f);

        Assert.Equal(strong, Assert.Single(stage.Match.AbilityAreas).Carrier);
        Assert.NotEqual(weak, strong);
        Assert.True(stage.Match.GetUnit(stinger).Conditions.Has(UnitConditionKind.SurvivesStrike));
        Assert.False(stage.Match.GetUnit(guard).Conditions.Has(UnitConditionKind.SurvivesStrike));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SheDecreesForABuildingAtWorkAndNotForAnIdleOne(bool atWork)
    {
        BotHeroStage stage = Amberlyn();
        EntityId yard = stage.Match.AddBuilding(SideId.Cyan, ShippedCombhold.RoyalYard, stage.Hero.Position + new Vector3(6f, 0f, 0f));
        if (atWork)
        {
            TestMatches.SetGoods(stage.Match, SideId.Cyan, ShippedDefinitions.Retrain(ShippedCombhold.RoyalYard, ShippedCombhold.Worker, ShippedCombhold.Stinger).Cost);
            EntityId worker = stage.Spawn(SideId.Cyan, ShippedCombhold.Worker, new Vector3(3.5f, 0f, 0f));
            TestMatches.Order(stage.Match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [worker], yard, ShippedCombhold.Stinger));
            Assert.True(TestMatches.RunUntil(stage.Match, () => stage.Match.UnitsInside.Any(unit => unit.Retraining != null), 5f));
        }

        stage.Run(1f);

        Assert.Equal(atWork, stage.Casts.Contains("royal_decree"));
        Assert.Equal(atWork, stage.Match.GetBuilding(yard).Conditions.ExtraNeighbours > 0);
    }

    [Fact]
    public void SheDecreesForAHiveUnderAttack()
    {
        BotHeroStage stage = Amberlyn();
        EntityId hive = stage.Match.AddBuilding(SideId.Cyan, ShippedCombhold.HexHive, stage.Hero.Position + new Vector3(6f, 0f, 0f));
        stage.Run(0.5f);
        Assert.DoesNotContain("royal_decree", stage.Casts);

        TestDamage.QueueDeal(stage.Match, hive, 20);
        stage.Run(1f);

        Assert.True(stage.Match.GetBuilding(hive).Conditions.ExtraNeighbours > 0);
    }
}
