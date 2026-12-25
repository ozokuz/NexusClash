using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Blackquill's Units does, on the definitions the game ships.</summary>
public sealed class BlackquillUnitTests
{
    [Fact]
    public void AWorkerBuildsAndFightsBack()
    {
        Match match = BlackquillStage.OnFlatGround();
        EntityId nest = match.AddBuilding(SideId.Cyan, ShippedBlackquill.CrowsNest, Vector3.Zero, underConstruction: true);
        EntityId worker = BlackquillStage.Unit(match, ShippedBlackquill.Worker, 3f);
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], nest).Succeeded);
        BlackquillStage.SecondsUntil(match, () => !match.GetBuilding(nest).IsUnderConstruction, 20f);

        EntityId enemy = BlackquillStage.Unit(match, TestMatches.Worker, 6f, side: SideId.Orange);
        TestOrders.For(match, MatchOrderKind.Attack, [worker], enemy);
        BlackquillStage.SecondsUntil(match, () => match.GetUnit(enemy).Hp < match.GetUnit(enemy).MaxHp, 10f);
    }

    /// <summary>What the crows use stays what it is; what they have no use for becomes Shinies.</summary>
    [Theory]
    [InlineData("metal_factory", "metal", "metal")]
    [InlineData("munitions_factory", "ammo", "shinies")]
    public void APilfererRobsAFactoryAndCarriesTheGoodsHome(string factory, string stolen, string delivered)
    {
        Match match = BlackquillStage.OnFlatGround();
        EntityId robbed = BlackquillStage.Building(match, new DefinitionId(factory), side: SideId.Orange);
        TestMatches.SetGoods(match, SideId.Orange, [new GoodAmount(new DefinitionId(stolen), 50)]);
        EntityId thief = BlackquillStage.Unit(match, ShippedBlackquill.Pilferer, -4f);
        int amount = ShippedDefinitions.Unit(ShippedBlackquill.Pilferer).Stealing!.Amount;

        Assert.True(TestOrders.For(match, MatchOrderKind.Steal, [thief], robbed).Succeeded);
        BlackquillStage.SecondsUntil(match, () => !BlackquillStage.Goods(match).IsEmpty, 30f);

        Assert.Equal(50 - amount, TestMatches.GoodsOf(match, SideId.Orange)[new DefinitionId(stolen)]);
        Assert.Equal(amount, BlackquillStage.Goods(match)[new DefinitionId(delivered)]);
    }

    [Fact]
    public void AHookbladeChargesWhoeverComesNearAndEmptiesTheirMagazine()
    {
        Match match = BlackquillStage.OnFlatGround();
        WeaponRecord hook = ShippedDefinitions.Unit(ShippedBlackquill.Hookblade).Weapon!;
        EntityId hookblade = BlackquillStage.Unit(match, ShippedBlackquill.Hookblade, 0f);
        EntityId robot = BlackquillStage.Unit(match, TestMatches.CombatRobot, hook.Charge!.EngageRange - 1f, side: SideId.Orange);
        match.SetAmmo(robot, 10);

        EntityDamaged[] hits = [.. BlackquillStage.Events(match, 5f).OfType<EntityDamaged>()];
        int blows = hits.Count(hit => hit.Target == robot);
        int shots = hits.Count(hit => hit.Target == hookblade);

        Assert.True(blows > 0);
        Assert.Equal(10 - shots - (blows * hook.MagazineDrain), match.GetUnit(robot).Weapon!.Ammo);
    }

    [Theory]
    [InlineData("pilferer")]
    [InlineData("hookblade")]
    public void AWorkerRetrainsAtABoardingSchoolAndGoesBackForHalfTheCost(string job)
    {
        DefinitionId trained = new(job);
        Match match = BlackquillStage.OnFlatGround();
        EntityId school = BlackquillStage.Building(match, ShippedBlackquill.BoardingSchool);
        EntityId unit = BlackquillStage.Unit(match, ShippedBlackquill.Worker, 4f);
        RetrainRecord training = ShippedDefinitions.Retrain(ShippedBlackquill.BoardingSchool, ShippedBlackquill.Worker, trained);
        TestMatches.SetGoods(match, SideId.Cyan, training.Cost);

        Retrain(trained);
        Assert.True(BlackquillStage.Goods(match).IsEmpty);
        Retrain(ShippedBlackquill.Worker);
        Assert.All(training.Cost, paid => Assert.Equal(paid.Amount / 2, BlackquillStage.Goods(match)[paid.Good]));

        void Retrain(DefinitionId to)
        {
            OrderOutcome sent = TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [unit], school, to));
            Assert.True(sent.Succeeded, $"{sent.Rejection}");
            BlackquillStage.SecondsUntil(match, () => BlackquillStage.Count(match, to) == 1, 30f);
        }
    }
}
