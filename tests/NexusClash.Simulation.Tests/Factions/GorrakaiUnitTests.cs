using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Gorrakai's Units does, on the definitions the game ships.</summary>
public sealed class GorrakaiUnitTests
{
    [Fact]
    public void AWorkerGathersButTakesNoCrystalAndFightsBackWithFive()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId station = GorrakaiStage.Building(match, ShippedGorrakai.OreStation);
        match.AddDeposit(ShippedGoods.Ore, new Vector3(0f, 0f, 4f), 50);
        EntityId worker = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 3f, 2f);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Goods(match).Ore == 10, 20f);
        Assert.DoesNotContain(ShippedGoods.Crystal, match.Definitions.GetUnit(ShippedGorrakai.Worker).Gathering!.Goods);

        EntityId enemy = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 12f, side: SideId.Orange);
        TestOrders.For(match, MatchOrderKind.Attack, [worker], enemy);
        GorrakaiStage.SecondsUntil(match, () => match.GetUnit(enemy).Hp < 80, 10f);
        Assert.Equal(75, match.GetUnit(enemy).Hp);
    }

    [Theory]
    [InlineData("cleaver", 12)]
    [InlineData("elite_cleaver", 16)]
    public void ACleaverChargesWhoeverComesWithinEightMetres(string id, int damage)
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId cleaver = GorrakaiStage.Unit(match, new DefinitionId(id), 0f);
        GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, 8.8f, side: SideId.Orange);
        GorrakaiStage.Seconds(match, 2f);
        Assert.True(match.IsUnitIdle(cleaver));

        EntityId near = GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, 0f, 7f, SideId.Orange);
        GorrakaiStage.SecondsUntil(match, () => match.GetUnit(near).Hp < 80, 5f);
        Assert.Equal(80 - damage, match.GetUnit(near).Hp);
    }

    [Theory]
    [InlineData("cleaver", 110, 9)] // 1.1 s a blow.
    [InlineData("cleaver", 1, 13)] // Close to 1.5 times as fast.
    [InlineData("elite_cleaver", 160, 9)]
    [InlineData("elite_cleaver", 1, 13)]
    public void ACleaverStrikesFasterTheMoreItIsHurt(string id, int hp, int blows)
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId cleaver = GorrakaiStage.Unit(match, new DefinitionId(id), 0f);
        if (match.GetUnit(cleaver).Hp > hp)
        {
            TestDamage.Deal(match, cleaver, match.GetUnit(cleaver).Hp - hp);
        }

        GorrakaiStage.Building(match, ShippedGorrakai.MootStone, 3f, side: SideId.Orange);
        EntityId hall = match.Buildings.Last().Id;
        TestOrders.For(match, MatchOrderKind.Attack, [cleaver], hall);
        GorrakaiStage.SecondsUntil(match, () => match.GetBuilding(hall).Hp < 300, 5f);

        int hits = GorrakaiStage.Events(match, 10f).OfType<EntityDamaged>().Count(hit => hit.Target == hall);

        Assert.InRange(hits, blows - 1, blows + 1);
    }

    [Theory]
    [InlineData("drummer", 14, 3.74f)] // 12 and 15% more; 3.4 m/s and 10% more.
    [InlineData("elite_drummer", 15, 3.91f)] // 25% and 15%.
    public void ADrummerMakesOrcsWithinSixMetresHitHarderAndWalkFaster(string id, int damage, float speed)
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId cleaver = GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, 0f);
        EntityId stone = GorrakaiStage.Building(match, ShippedGorrakai.MootStone, 3f, side: SideId.Orange);
        GorrakaiStage.Unit(match, new DefinitionId(id), -4f);
        GorrakaiStage.Unit(match, new DefinitionId(id), -4f, 1f); // A second one adds nothing.
        Assert.Null(match.GetUnit(match.Units.Last().Id).Weapon);

        TestOrders.For(match, MatchOrderKind.Attack, [cleaver], stone);
        GorrakaiStage.SecondsUntil(match, () => match.GetBuilding(stone).Hp < 300, 5f);
        Assert.Equal(300 - damage, match.GetBuilding(stone).Hp);

        EntityId[] band = [.. match.Units.Where(unit => unit.Side == SideId.Cyan).Select(unit => unit.Id)];
        TestOrders.Move(match, [cleaver], new Vector3(-20f, 0f, 14f));
        TestOrders.Move(match, [.. band.Skip(1)], new Vector3(-22f, 0f, 14f));
        GorrakaiStage.Seconds(match, 1f);
        Vector3 from = match.GetUnit(cleaver).Position;
        GorrakaiStage.Seconds(match, 1f);
        Assert.InRange(Vector3.Distance(match.GetUnit(cleaver).Position, from), speed - 0.12f, speed + 0.05f);
    }

    [Fact]
    public void ADrummerStaysBehindTheCleaversOnAnAttackMove()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId cleaver = GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, -10f);
        EntityId drummer = GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, -9f);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideId.Cyan, [cleaver, drummer], new Vector3(15f, 0f, 0f), -1f, 0.5f));
        GorrakaiStage.Seconds(match, 5f);

        Assert.InRange(match.GetUnit(cleaver).Position.X - match.GetUnit(drummer).Position.X, 2f, 5f);
    }

    [Theory]
    [InlineData("cleaver")]
    [InlineData("drummer")]
    public void AWorkerBecomesAFighterForFreeAndGoesBack(string job)
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId ring = GorrakaiStage.Building(match, ShippedGorrakai.FightingRing);
        EntityId unit = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 3f);

        Assert.InRange(TrainingSeconds(match, unit, ring, new DefinitionId(job)), 15.8f, 16.2f);
        Assert.InRange(TrainingSeconds(match, unit, ring, ShippedGorrakai.Worker), 5.8f, 6.2f);
        Assert.True(GorrakaiStage.Goods(match).IsEmpty);
    }

    [Theory]
    [InlineData("cleaver", "elite_cleaver")]
    [InlineData("drummer", "elite_drummer")]
    public void AFighterBecomesAnEliteForSixGloryAndGetsHalfBackAsAWorker(string from, string to)
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId stone = GorrakaiStage.Building(match, ShippedGorrakai.MootStone);
        EntityId ring = GorrakaiStage.Building(match, ShippedGorrakai.FightingRing, 0f, 10f);
        EntityId unit = GorrakaiStage.Unit(match, new DefinitionId(from), 3f);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(glory: 6));

        Assert.InRange(TrainingSeconds(match, unit, stone, new DefinitionId(to)), 7.8f, 8.2f);
        Assert.Equal(0, GorrakaiStage.Goods(match).Glory);

        Assert.InRange(TrainingSeconds(match, unit, ring, ShippedGorrakai.Worker), 5.8f, 6.2f);
        Assert.Equal(3, GorrakaiStage.Goods(match).Glory);
    }

    [Theory]
    [InlineData("orc_worker", 80, 3.5f)]
    [InlineData("cleaver", 110, 3.4f)]
    [InlineData("drummer", 80, 3.4f)]
    [InlineData("elite_cleaver", 160, 3.4f)]
    [InlineData("elite_drummer", 110, 3.4f)]
    public void AUnitHasItsHpAndWalksAtItsSpeed(string id, int hp, float speed)
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId unit = GorrakaiStage.Unit(match, new DefinitionId(id), -10f);
        Assert.Equal(hp, match.GetUnit(unit).Hp);

        TestOrders.Move(match, [unit], new Vector3(20f, 0f, 0f));
        GorrakaiStage.Seconds(match, 1f);
        float from = match.GetUnit(unit).Position.X;
        GorrakaiStage.Seconds(match, 2f);

        Assert.InRange(match.GetUnit(unit).Position.X - from, (speed * 2f) - 0.2f, (speed * 2f) + 0.2f);
    }

    /// <summary>Sends <paramref name="unit"/> to become a <paramref name="job"/>; the seconds it is inside.</summary>
    private static float TrainingSeconds(Match match, EntityId unit, EntityId building, DefinitionId job)
    {
        OrderOutcome sent = TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [unit], building, job));
        Assert.True(sent.Succeeded, $"{sent.Rejection}");
        GorrakaiStage.SecondsUntil(match, () => match.CountInside(building) == 1, 10f);
        return GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, job) == 1, 30f);
    }
}
