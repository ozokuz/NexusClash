using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Cinderhoard's Units does, on the definitions the game ships.</summary>
public sealed class CinderhoardUnitTests
{
    private static readonly UnitRecord _worker = ShippedDefinitions.Unit(ShippedCinderhoard.Worker);
    private static readonly UnitRecord _spearling = ShippedDefinitions.Unit(ShippedCinderhoard.Spearling);
    private static readonly UnitRecord _priest = ShippedDefinitions.Unit(ShippedCinderhoard.EmberPriest);

    [Fact]
    public void AKoboldWorkerGathersAtItsStationsAndHitsWhomItIsToldTo()
    {
        Match match = CinderhoardStage.OnFlatGround();
        EntityId station = CinderhoardStage.Building(match, ShippedCinderhoard.CrystalStation);
        match.AddDeposit(ShippedGoods.Crystal, new Vector3(0f, 0f, 4f), 50);
        EntityId worker = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 3f, 2f);
        EntityId fighter = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 11f);
        EntityId enemy = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 12f, side: SideId.Orange);

        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [fighter], enemy).Succeeded);
        CinderhoardStage.SecondsUntil(match, () => match.GetUnit(enemy).Hp < _worker.MaxHp, 10f);
        Assert.Equal(_worker.MaxHp - _worker.Weapon!.Damage, match.GetUnit(enemy).Hp);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        CinderhoardStage.SecondsUntil(match, () => CinderhoardStage.Goods(match).Crystal == _worker.Gathering!.CarryCapacity, 20f);
    }

    [Fact]
    public void ASpearlingChargesWhoeverComesNear()
    {
        Match match = CinderhoardStage.OnFlatGround();
        EntityId spearling = CinderhoardStage.Unit(match, ShippedCinderhoard.Spearling, 0f);
        EntityId far = CinderhoardStage.Unit(match, ShippedCinderhoard.EmberPriest, _spearling.Weapon!.Charge!.EngageRange + 0.8f, side: SideId.Orange);
        match.SetAmmo(far, 0);
        CinderhoardStage.Seconds(match, 2f);
        Assert.True(match.IsUnitIdle(spearling));
        Assert.Equal(_priest.MaxHp, match.GetUnit(far).Hp);

        EntityId near = CinderhoardStage.Unit(match, ShippedCinderhoard.EmberPriest, 0f, _spearling.Weapon.Charge.EngageRange - 1f, SideId.Orange);
        match.SetAmmo(near, 0);
        CinderhoardStage.SecondsUntil(match, () => match.GetUnit(near).Hp < _priest.MaxHp, 5f);

        Assert.Equal(_priest.MaxHp - _spearling.Weapon.Damage, match.GetUnit(near).Hp);
    }

    [Fact]
    public void ASpearlingHitsHarderAndIsHurtLessOnAFullHoard()
    {
        Match match = CinderhoardStage.OnFlatGround();
        HoardRecord hoard = match.Definitions.GetFaction(ShippedCinderhoard.Id).Hoard!;
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: hoard.MaxLevel * hoard.WeightPerLevel));
        EntityId spearling = CinderhoardStage.Unit(match, ShippedCinderhoard.Spearling, 0f);
        EntityId enemy = CinderhoardStage.Unit(match, ShippedCinderhoard.Spearling, 3f, side: SideId.Orange);

        EntityDamaged[] hits = [.. CinderhoardStage.Events(match, 3f).OfType<EntityDamaged>()];

        int plain = _spearling.Weapon!.Damage;
        Assert.All(hits.Where(hit => hit.Target == enemy), hit => Assert.InRange(hit.Amount, plain + 1, plain * 2));
        Assert.All(hits.Where(hit => hit.Target == spearling), hit => Assert.InRange(hit.Amount, 1, plain - 1));
        Assert.Contains(hits, hit => hit.Target == enemy);
        Assert.Contains(hits, hit => hit.Target == spearling);
    }

    [Fact]
    public void AnEmberPriestShootsFromAfarAndRefillsWithEmbersAtAShrine()
    {
        Match match = CinderhoardStage.OnFlatGround();
        EntityId shrine = CinderhoardStage.Building(match, ShippedCinderhoard.EmberShrine);
        EntityId priest = CinderhoardStage.Unit(match, ShippedCinderhoard.EmberPriest, 5f);
        EntityId target = CinderhoardStage.Building(match, ShippedCinderhoard.WarrenHole, 5f, 5.5f, SideId.Orange);
        int magazine = _priest.Weapon!.Magazine!.Capacity;
        match.SetAmmo(priest, magazine);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [priest], target).Succeeded);

        CinderhoardStage.Seconds(match, 3f * _priest.Weapon.Interval);
        int fired = magazine - match.GetUnit(priest).Weapon!.Ammo;
        Assert.InRange(fired, 2, 4);
        Assert.Equal(match.GetBuilding(target).MaxHp - (fired * _priest.Weapon.Damage), match.GetBuilding(target).Hp);

        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(embers: magazine + 5));
        TestDamage.Destroy(match, target);
        match.SetAmmo(priest, 0);
        Assert.True(TestOrders.For(match, MatchOrderKind.Rearm, [priest], shrine).Succeeded);
        CinderhoardStage.SecondsUntil(match, () => match.GetUnit(priest).Weapon!.Ammo == magazine, 20f);
        Assert.Equal(5, CinderhoardStage.Goods(match).Embers);
    }

    [Theory]
    [InlineData("spearling")]
    [InlineData("ember_priest")]
    public void AWorkerBecomesAFighterAtTheDrillCaveAndGoesBackFreeForAShareOfItsCost(string job)
    {
        DefinitionId fighter = new(job);
        RetrainRecord training = ShippedDefinitions.Retrain(ShippedCinderhoard.DrillCave, ShippedCinderhoard.Worker, fighter);
        RetrainRecord back = ShippedDefinitions.Retrain(ShippedCinderhoard.DrillCave, fighter, ShippedCinderhoard.Worker);
        Match match = CinderhoardStage.OnFlatGround();
        EntityId cave = CinderhoardStage.Building(match, ShippedCinderhoard.DrillCave);
        EntityId unit = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 3f);
        TestMatches.SetGoods(match, SideId.Cyan, training.Cost);

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [unit], cave, fighter)).Succeeded);
        CinderhoardStage.SecondsUntil(match, () => match.CountInside(cave) == 1, 5f);
        Assert.Equal(training.Seconds, CinderhoardStage.SecondsUntil(match, () => CinderhoardStage.Count(match, fighter) == 1, 30f), 0.2f);
        Assert.True(CinderhoardStage.Goods(match).IsEmpty);

        EntityId trained = match.Units.Single(each => each.Side == SideId.Cyan).Id;
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [trained], cave, ShippedCinderhoard.Worker)).Succeeded);
        CinderhoardStage.SecondsUntil(match, () => match.CountInside(cave) == 1, 5f);
        Assert.Equal(back.Seconds, CinderhoardStage.SecondsUntil(match, () => CinderhoardStage.Count(match, ShippedCinderhoard.Worker) == 1, 30f), 0.2f);
        float share = match.Definitions.Rules.DeconstructRefundFraction;
        Assert.All(training.Cost, good => Assert.Equal(good.Amount * share, CinderhoardStage.Goods(match)[good.Good], 0.99f)); // Rounded down.
    }
}
