using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Units;

/// <summary>Evacuate: a building losing too much HP, Deconstructed or Demolished lets the Units inside it out.</summary>
public sealed class EvacuateTests
{
    [Fact]
    public void DroppingBelowAQuarterLetsEveryoneOutUntrainedAndTheGoodsAreLost()
    {
        Match match = WithTwoInside(out EntityId yard, out EntityId[] units);

        TestDamage.Deal(match, yard, 300);
        Assert.Equal(2, match.UnitsInside.Count);
        TestDamage.Deal(match, yard, 1);

        Assert.Empty(match.UnitsInside);
        Assert.All(units, id =>
        {
            UnitState unit = match.GetUnit(id);
            Assert.Equal(TestRetraining.Villager, unit.Definition);
            Assert.True(match.IsUnitIdle(id));
            Assert.InRange(Vector3.Distance(unit.Position, Vector3.Zero), 2f, 7f);
        });
        Assert.Equal(78, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood));
    }

    [Fact]
    public void NobodyGoesInUntilTheBuildingIsAboveHalf()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        TestDamage.Deal(match, yard, 301);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(4f, 0f, 0f));

        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(yard).Hp >= 200, 60f));

        Assert.Equal(200, match.GetBuilding(yard).Hp);
        Assert.Equal(RetrainPhase.Waiting, match.GetUnit(unit).Retraining!.Phase);
        TestRetraining.AwaitInside(match, unit, 1f);
        Assert.InRange(match.GetBuilding(yard).Hp, 201, 210);
    }

    [Fact]
    public void DamageThatLeavesAQuarterKeepsTheBuildingOpen()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        TestDamage.Deal(match, yard, 300);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(4f, 0f, 0f));

        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);

        TestRetraining.AwaitInside(match, unit, 3f);
    }

    [Theory]
    [InlineData(MatchOrderKind.Deconstruct)]
    [InlineData(MatchOrderKind.Demolish)]
    public void RemovingTheBuildingLetsEveryoneOutFirst(MatchOrderKind removal)
    {
        Match match = WithTwoInside(out EntityId yard, out EntityId[] units);

        OrderOutcome outcome = TestOrders.OnBuilding(match, removal, yard);

        Assert.True(outcome.Succeeded);
        Assert.Empty(match.UnitsInside);
        Assert.All(units, id => Assert.Equal(TestRetraining.Villager, match.GetUnit(id).Definition));
    }

    [Fact]
    public void ACancelledDeconstructTakesUnitsInAgain()
    {
        Match match = WithTwoInside(out EntityId yard, out EntityId[] units);
        TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, yard);
        TestOrders.OnBuilding(match, MatchOrderKind.CancelDeconstruct, yard);

        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, units[0]);

        TestRetraining.AwaitInside(match, units[0], 3f);
    }

    [Fact]
    public void OneHitThatDestroysTheBuildingKillsThoseInside()
    {
        Match match = WithTwoInside(out EntityId yard, out EntityId[] units);

        TickResult result = TestDamage.Destroy(match, yard);

        Assert.Empty(match.UnitsInside);
        Assert.DoesNotContain(match.Units, unit => unit.Side == SideId.Cyan);
        Assert.Equal([units[0], units[1], yard], result.Events.OfType<EntityDestroyed>().Select(gone => gone.Entity));
        Assert.Equal(0, match.UnitCountOf(SideId.Cyan));
    }

    [Fact]
    public void AHitFromExactlyAQuarterToNothingKillsThoseInside()
    {
        Match match = WithTwoInside(out EntityId yard, out EntityId[] units);
        TestDamage.Deal(match, yard, 300);
        Assert.Equal(100, match.GetBuilding(yard).Hp);

        TickResult result = TestDamage.Destroy(match, yard);

        Assert.Empty(match.UnitsInside);
        Assert.Equal(0, match.UnitCountOf(SideId.Cyan));
        Assert.Equal([units[0], units[1], yard], result.Events.OfType<EntityDestroyed>().Select(gone => gone.Entity));
    }

    [Fact]
    public void ABuildingDestroyedAfterItEvacuatedLeavesTheEvacuatedUnitsAlive()
    {
        Match match = WithTwoInside(out EntityId yard, out EntityId[] units);
        TestDamage.Deal(match, yard, 301);

        TickResult result = TestDamage.Destroy(match, yard);

        Assert.Equal([yard], result.Events.OfType<EntityDestroyed>().Select(gone => gone.Entity));
        Assert.All(units, id => Assert.Equal(match.GetUnit(id).MaxHp, match.GetUnit(id).Hp));
        Assert.Equal(2, match.UnitCountOf(SideId.Cyan));
    }

    [Fact]
    public void UnitsAlreadyWaitingKeepWaitingWhenTheBuildingEvacuates()
    {
        Match match = WithTwoInside(out EntityId yard, out EntityId[] _);
        EntityId waiting = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(4f, 0f, 2f));
        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, waiting);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(waiting).Retraining!.Phase == RetrainPhase.Waiting, 5f));

        TestDamage.Deal(match, yard, 301);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        Assert.Empty(match.UnitsInside);
        Assert.Equal(RetrainPhase.Waiting, match.GetUnit(waiting).Retraining!.Phase);
        TestRetraining.AwaitInside(match, waiting, 60f);
        Assert.InRange(match.GetBuilding(yard).Hp, 201, 210);
    }

    [Fact]
    public void AFighterEvacuatedOnTheWayBackToWorkerStaysAFighterWithoutARefund()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard, definitions: TestRetraining.WithTrainingOf(300f));
        EntityId fighter = match.SpawnUnit(SideId.Cyan, TestRetraining.Pikeman, new Vector3(4f, 0f, 0f));
        TestRetraining.Retrain(match, yard, TestRetraining.Villager, fighter);
        TestRetraining.AwaitInside(match, fighter);

        TestDamage.Deal(match, yard, 301);

        Assert.Equal(TestRetraining.Pikeman, match.GetUnit(fighter).Definition);
        Assert.Null(match.GetUnit(fighter).Retraining);
        Assert.All(TestRetraining.PikemanCost, cost =>
            Assert.Equal(100, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, cost.Good)));
    }

    [Fact]
    public void WaitingUnitsStopWhenTheBuildingIsGone()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(4f, 0f, 0f));
        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);
        TestMatches.RunTicks(match, 60);

        TestOrders.OnBuilding(match, MatchOrderKind.Demolish, yard);
        TestMatches.RunTicks(match, 2);

        Assert.True(match.IsUnitIdle(unit));
    }

    /// <summary>A match with two Villagers a second into becoming Pikemen.</summary>
    private static Match WithTwoInside(out EntityId yard, out EntityId[] units)
    {
        // Damage dealt a point at a time takes longer than the training would, so it runs for minutes here.
        Match match = TestRetraining.OnFlatGround(out yard, definitions: TestRetraining.WithTrainingOf(300f));
        units = [match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(4f, 0f, 0f)), match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(4f, 0f, 1f))];
        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, units);
        TestRetraining.AwaitInside(match, units[0]);
        TestRetraining.AwaitInside(match, units[1]);
        return match;
    }
}
