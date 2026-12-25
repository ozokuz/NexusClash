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
    private static readonly UnitRecord _worker = ShippedDefinitions.Unit(ShippedGorrakai.Worker);
    private static readonly UnitRecord _cleaver = ShippedDefinitions.Unit(ShippedGorrakai.Cleaver);

    [Fact]
    public void AWorkerGathersButTakesNoCrystalAndFightsBack()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId station = GorrakaiStage.Building(match, ShippedGorrakai.OreStation);
        match.AddDeposit(ShippedGoods.Ore, new Vector3(0f, 0f, 4f), 50);
        EntityId worker = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 3f, 2f);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Goods(match).Ore == _worker.Gathering!.CarryCapacity, 20f);
        Assert.DoesNotContain(ShippedGoods.Crystal, _worker.Gathering!.Goods);

        EntityId enemy = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 12f, side: SideId.Orange);
        TestOrders.For(match, MatchOrderKind.Attack, [worker], enemy);
        GorrakaiStage.SecondsUntil(match, () => match.GetUnit(enemy).Hp < _worker.MaxHp, 10f);
        Assert.Equal(_worker.MaxHp - _worker.Weapon!.Damage, match.GetUnit(enemy).Hp);
    }

    [Theory]
    [InlineData("cleaver")]
    [InlineData("elite_cleaver")]
    public void ACleaverChargesWhoeverComesNear(string id)
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId cleaver = GorrakaiStage.Unit(match, new DefinitionId(id), 0f);
        GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, ShippedDefinitions.Unit(new DefinitionId(id)).Weapon!.Charge!.EngageRange + 0.8f, side: SideId.Orange);
        GorrakaiStage.Seconds(match, 2f);
        Assert.True(match.IsUnitIdle(cleaver));

        EntityId near = GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, 0f, 7f, SideId.Orange);
        GorrakaiStage.SecondsUntil(match, () => match.GetUnit(near).Hp < match.GetUnit(near).MaxHp, 5f);
    }

    [Theory]
    [InlineData("cleaver", false)]
    [InlineData("cleaver", true)]
    [InlineData("elite_cleaver", false)]
    [InlineData("elite_cleaver", true)]
    public void ACleaverStrikesFasterTheMoreItIsHurt(string id, bool isDying)
    {
        WeaponRecord weapon = ShippedDefinitions.Unit(new DefinitionId(id)).Weapon!;
        float blows = 10f / weapon.Interval * (isDying ? weapon.WoundedAttackSpeed : 1f);
        Match match = GorrakaiStage.OnFlatGround();
        EntityId cleaver = GorrakaiStage.Unit(match, new DefinitionId(id), 0f);
        if (isDying)
        {
            TestDamage.Deal(match, cleaver, match.GetUnit(cleaver).Hp - 1);
        }

        GorrakaiStage.Building(match, ShippedGorrakai.MootStone, 3f, side: SideId.Orange);
        EntityId hall = match.Buildings.Last().Id;
        TestOrders.For(match, MatchOrderKind.Attack, [cleaver], hall);
        GorrakaiStage.SecondsUntil(match, () => match.GetBuilding(hall).IsDamaged, 5f);

        int hits = GorrakaiStage.Events(match, 10f).OfType<EntityDamaged>().Count(hit => hit.Target == hall);

        Assert.Equal(blows, hits, 1.5f); // The time between blows ends on a whole tick.
    }

    [Theory]
    [InlineData("drummer")]
    [InlineData("elite_drummer")]
    public void ADrummerMakesOrcsNearItHitHarderAndWalkFaster(string id)
    {
        AuraRecord aura = ShippedDefinitions.Unit(new DefinitionId(id)).Aura!;
        float damage = _cleaver.Weapon!.Damage * aura.Effects.Single(effect => effect.Kind == UnitConditionKind.DamageDealt).Strength;
        float speed = _cleaver.Speed * aura.Effects.Single(effect => effect.Kind == UnitConditionKind.MoveSpeed).Strength;
        Match match = GorrakaiStage.OnFlatGround();
        EntityId cleaver = GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, 0f);
        EntityId stone = GorrakaiStage.Building(match, ShippedGorrakai.MootStone, 3f, side: SideId.Orange);
        GorrakaiStage.Unit(match, new DefinitionId(id), -4f);
        GorrakaiStage.Unit(match, new DefinitionId(id), -4f, 1f); // A second one adds nothing.
        Assert.Null(match.GetUnit(match.Units.Last().Id).Weapon);

        TestOrders.For(match, MatchOrderKind.Attack, [cleaver], stone);
        GorrakaiStage.SecondsUntil(match, () => match.GetBuilding(stone).IsDamaged, 5f);
        Assert.Equal(damage, match.GetBuilding(stone).MaxHp - match.GetBuilding(stone).Hp, 0.51f);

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

        Assert.InRange(match.GetUnit(cleaver).Position.X - match.GetUnit(drummer).Position.X, 2f, 8f);
    }

    [Theory]
    [InlineData("cleaver")]
    [InlineData("drummer")]
    public void AWorkerBecomesAFighterForFreeAndGoesBack(string job)
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId ring = GorrakaiStage.Building(match, ShippedGorrakai.FightingRing);
        EntityId unit = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 3f);

        DefinitionId fighter = new(job);
        Assert.Equal(ShippedDefinitions.Retrain(ShippedGorrakai.FightingRing, ShippedGorrakai.Worker, fighter).Seconds, TrainingSeconds(match, unit, ring, fighter), 0.2f);
        Assert.Equal(ShippedDefinitions.Retrain(ShippedGorrakai.FightingRing, fighter, ShippedGorrakai.Worker).Seconds, TrainingSeconds(match, unit, ring, ShippedGorrakai.Worker), 0.2f);
        Assert.True(GorrakaiStage.Goods(match).IsEmpty);
    }

    [Theory]
    [InlineData("cleaver", "elite_cleaver")]
    [InlineData("drummer", "elite_drummer")]
    public void AFighterBecomesAnEliteForGloryAndGetsSomeBackAsAWorker(string from, string to)
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId stone = GorrakaiStage.Building(match, ShippedGorrakai.MootStone);
        EntityId ring = GorrakaiStage.Building(match, ShippedGorrakai.FightingRing, 0f, 10f);
        EntityId unit = GorrakaiStage.Unit(match, new DefinitionId(from), 3f);
        RetrainRecord training = ShippedDefinitions.Retrain(ShippedGorrakai.MootStone, new DefinitionId(from), new DefinitionId(to));
        RetrainRecord back = ShippedDefinitions.Retrain(ShippedGorrakai.FightingRing, new DefinitionId(to), ShippedGorrakai.Worker);
        TestMatches.SetGoods(match, SideId.Cyan, training.Cost);

        Assert.Equal(training.Seconds, TrainingSeconds(match, unit, stone, new DefinitionId(to)), 0.2f);
        Assert.True(GorrakaiStage.Goods(match).IsEmpty);

        Assert.Equal(back.Seconds, TrainingSeconds(match, unit, ring, ShippedGorrakai.Worker), 0.2f);
        Assert.Equal(back.Refund, GorrakaiStage.Goods(match));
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
