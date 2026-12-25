using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Combhold's Units does, on the definitions the game ships.</summary>
public sealed class CombholdUnitTests
{
    [Fact]
    public void AWorkerBuildsAndFightsBack()
    {
        Match match = CombholdStage.OnFlatGround();
        EntityId hive = match.AddBuilding(SideId.Cyan, ShippedCombhold.HexHive, Vector3.Zero, underConstruction: true);
        EntityId worker = CombholdStage.Unit(match, ShippedCombhold.Worker, 3f);
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], hive).Succeeded);
        CombholdStage.SecondsUntil(match, () => !match.GetBuilding(hive).IsUnderConstruction, 20f);

        EntityId enemy = CombholdStage.Unit(match, TestMatches.Worker, 6f, side: SideId.Orange);
        TestOrders.For(match, MatchOrderKind.Attack, [worker], enemy);
        CombholdStage.SecondsUntil(match, () => match.GetUnit(enemy).Hp < match.GetUnit(enemy).MaxHp, 10f);
    }

    [Fact]
    public void AStingerChargesWhoeverComesNearStrikesOnceAndIsGone()
    {
        Match match = CombholdStage.OnFlatGround();
        WeaponRecord sting = ShippedDefinitions.Unit(ShippedCombhold.Stinger).Weapon!;
        EntityId stinger = CombholdStage.Unit(match, ShippedCombhold.Stinger, 0f);
        EntityId robot = CombholdStage.Unit(match, TestMatches.CombatRobot, sting.Charge!.EngageRange - 1f, side: SideId.Orange);

        EntityDamaged[] hits = [.. CombholdStage.Events(match, 5f).OfType<EntityDamaged>().Where(hit => hit.Target == robot)];

        Assert.Equal(sting.Damage, Assert.Single(hits).Amount);
        Assert.DoesNotContain(match.Units, unit => unit.Id == stinger && unit.IsAlive);
    }

    [Fact]
    public void ADroneGuardHitsHarderAndTakesLessNearItsBuildingsThanAway()
    {
        (int dealt, int taken) = Fight(home: false);
        (int dealtAtHome, int takenAtHome) = Fight(home: true);

        Assert.True(dealtAtHome > dealt, $"{dealtAtHome} against {dealt} away from home");
        Assert.True(takenAtHome < taken, $"{takenAtHome} against {taken} away from home");

        static (int Dealt, int Taken) Fight(bool home)
        {
            Match match = CombholdStage.OnFlatGround();
            if (home)
            {
                CombholdStage.Building(match, ShippedCombhold.HexHive, 0f, 5f);
            }

            EntityId guard = CombholdStage.Unit(match, ShippedCombhold.DroneGuard, 0f);
            EntityId robot = CombholdStage.Unit(match, TestMatches.CombatRobot, 3f, side: SideId.Orange);
            match.SetAmmo(robot, 10);
            EntityDamaged[] hits = [.. CombholdStage.Events(match, 5f).OfType<EntityDamaged>()];
            return (hits.First(hit => hit.Target == robot).Amount, hits.First(hit => hit.Target == guard).Amount);
        }
    }

    [Theory]
    [InlineData("stinger")]
    [InlineData("drone_guard")]
    public void AWorkerRetrainsAtARoyalYardAndGoesBackForHalfTheCost(string job)
    {
        DefinitionId trained = new(job);
        Match match = CombholdStage.OnFlatGround();
        EntityId yard = CombholdStage.Building(match, ShippedCombhold.RoyalYard);
        EntityId unit = CombholdStage.Unit(match, ShippedCombhold.Worker, 4f);
        RetrainRecord training = ShippedDefinitions.Retrain(ShippedCombhold.RoyalYard, ShippedCombhold.Worker, trained);
        TestMatches.SetGoods(match, SideId.Cyan, training.Cost);

        Retrain(trained);
        Assert.True(CombholdStage.Goods(match).IsEmpty);
        Retrain(ShippedCombhold.Worker);
        Assert.All(training.Cost, paid => Assert.Equal(paid.Amount / 2, CombholdStage.Goods(match)[paid.Good]));

        void Retrain(DefinitionId to)
        {
            OrderOutcome sent = TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [unit], yard, to));
            Assert.True(sent.Succeeded, $"{sent.Rejection}");
            CombholdStage.SecondsUntil(match, () => CombholdStage.Count(match, to) == 1, 30f);
        }
    }
}
