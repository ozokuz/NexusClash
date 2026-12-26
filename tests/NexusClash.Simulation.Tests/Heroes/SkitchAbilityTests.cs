using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What Skitch the Taxman does, on the definitions the game ships.</summary>
public sealed class SkitchAbilityTests
{
    private const AbilitySlot Trapwork = AbilitySlot.FirstCombat;
    private const AbilitySlot ForTheHoard = AbilitySlot.SecondCombat;
    private const AbilitySlot TaxSeason = AbilitySlot.Support;
    private const int Quarter = 1;
    private const int All = 3;

    private static readonly UnitRecord _skitch = ShippedDefinitions.Unit(ShippedHeroes.Skitch);
    private static readonly GrowingHits _fees = ShippedDefinitions.Effect<GrowingHits>(ShippedHeroes.Skitch);
    private static readonly LayTrap _trap = ShippedDefinitions.Effect<LayTrap>(ShippedHeroes.Skitch);
    private static readonly SpendForArmour _armour = ShippedDefinitions.Effect<SpendForArmour>(ShippedHeroes.Skitch);
    private static readonly CheaperRetraining _audit = ShippedDefinitions.Effect<CheaperRetraining>(ShippedHeroes.Skitch);
    private static readonly TaxBuildings _tax = ShippedDefinitions.Effect<TaxBuildings>(ShippedHeroes.Skitch);
    private static readonly float _trapCooldown = ShippedDefinitions.Ability(ShippedHeroes.Skitch, Trapwork).CooldownSeconds;

    private static Match WithSkitch(out UnitState skitch)
    {
        Match match = CinderhoardStage.OnFlatGround();
        skitch = match.GetUnit(CinderhoardStage.Unit(match, ShippedHeroes.Skitch, 0f));
        return match;
    }

    private static OrderOutcome CastForTheHoard(Match match, UnitState skitch, int choice) =>
        TestMatches.Order(match, skitch.Side, MatchOrder.CastAbility(skitch.Side, skitch.Id, ForTheHoard, default, default, choice));

    // --- Late Fees ----------------------------------------------------------------------------

    /// <summary>Sends <paramref name="skitch"/> at <paramref name="building"/>; what each of his next <paramref name="count"/> hits takes.</summary>
    private static List<int> Hits(Match match, UnitState skitch, EntityId building, int count)
    {
        List<int> hits = [];
        int hp = match.GetBuilding(building).Hp;
        TestOrders.For(match, MatchOrderKind.Attack, [skitch.Id], building);
        while (hits.Count < count)
        {
            Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(building).Hp < hp, 5f), "He stopped hitting it.");
            hits.Add(hp - match.GetBuilding(building).Hp);
            hp = match.GetBuilding(building).Hp;
        }

        return hits;
    }

    [Fact]
    public void LateFeesGrowWithEachHitOnTheSameEnemyUpToTheirMost()
    {
        Match match = WithSkitch(out UnitState skitch);
        EntityId pit = CinderhoardStage.Building(match, ShippedCinderhoard.MeltingPit, 0f, 4f, SideId.Orange);
        int full = _fees.MaxBonus / _fees.BonusPerHit;
        int damage = _skitch.Weapon!.Damage;
        Assert.Equal(Enumerable.Range(0, full + 1).Select(hit => damage + (hit * _fees.BonusPerHit)).Append(damage + _fees.MaxBonus), Hits(match, skitch, pit, full + 2));
    }

    [Fact]
    public void LateFeesStartAgainOnAnotherTargetAndAfterAWait()
    {
        Match match = WithSkitch(out UnitState skitch);
        EntityId pit = CinderhoardStage.Building(match, ShippedCinderhoard.MeltingPit, 0f, 4f, SideId.Orange);
        EntityId cave = CinderhoardStage.Building(match, ShippedCinderhoard.DrillCave, 0f, -4f, SideId.Orange);
        int damage = _skitch.Weapon!.Damage;
        Hits(match, skitch, pit, 3);
        Assert.Equal([damage, damage + _fees.BonusPerHit], Hits(match, skitch, cave, 2));
        Assert.Equal([damage, damage + _fees.BonusPerHit], Hits(match, skitch, pit, 2));

        TestOrders.Move(match, [skitch.Id], skitch.Position);
        CinderhoardStage.Seconds(match, _fees.ResetSeconds - 1f);
        Assert.Equal([damage + (2 * _fees.BonusPerHit)], Hits(match, skitch, pit, 1));
        TestOrders.Move(match, [skitch.Id], skitch.Position);
        CinderhoardStage.Seconds(match, _fees.ResetSeconds + 0.1f);
        Assert.Equal([damage], Hits(match, skitch, pit, 1));
    }

    // --- Trapwork -----------------------------------------------------------------------------

    private static EntityId LayTrapAt(Match match, UnitState skitch, Vector3 point)
    {
        TestHeroes.MustCast(match, skitch.Id, Trapwork, point);
        return match.AbilityAreas[^1].Id;
    }

    [Fact]
    public void ATrapGoesOffOnceReadyUnderTheFirstEnemyUnitAlone()
    {
        Match match = WithSkitch(out UnitState skitch);
        UnitState near = match.GetUnit(CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 5.5f, 0f, SideId.Orange));
        UnitState behind = match.GetUnit(CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 6.1f, 0f, SideId.Orange));
        LayTrapAt(match, skitch, new Vector3(5f, 0f, 0f));

        CinderhoardStage.Seconds(match, _trap.ArmSeconds - 0.1f);
        Assert.Equal((near.MaxHp, 1), (near.Hp, match.AbilityAreas.Count));

        List<TickEvent> events = CinderhoardStage.Events(match, 0.2f);
        Assert.Equal((near.MaxHp - _trap.Damage, behind.MaxHp), (near.Hp, behind.Hp));
        Assert.True(near.Conditions.IsStunned);
        Assert.Empty(match.AbilityAreas);
        Assert.Single(events.OfType<AbilityBlast>());
        CinderhoardStage.Seconds(match, _trap.Conditions[0].Seconds);
        Assert.False(near.Conditions.IsStunned);
    }

    [Fact]
    public void ATrapWaitsForAnEnemyUnitPastItsHerosDeath()
    {
        Match match = WithSkitch(out UnitState skitch);
        CinderhoardStage.Building(match, ShippedCinderhoard.WarrenHole, 5f, 3f, SideId.Orange);
        UnitState friend = match.GetUnit(CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 4.5f));
        LayTrapAt(match, skitch, new Vector3(5f, 0f, 0.5f));
        CinderhoardStage.Seconds(match, _trap.ArmSeconds + 30f);
        TestHeroes.Kill(match, skitch.Id);
        CinderhoardStage.Seconds(match, 1f);
        Assert.Equal((friend.MaxHp, 1), (friend.Hp, match.AbilityAreas.Count));

        UnitState enemy = match.GetUnit(CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 15f, 0.5f, SideId.Orange));
        TestOrders.Move(match, SideId.Orange, [enemy.Id], new Vector3(-5f, 0f, 0.5f));

        Assert.True(TestMatches.RunUntil(match, () => enemy.Hp < enemy.MaxHp, 10f));
        Assert.InRange(enemy.Position.X, 5f, 5f + _trap.Radius + enemy.CollisionRadius);
    }

    [Fact]
    public void OneTrapTooManyTakesTheOldestAway()
    {
        Match match = WithSkitch(out UnitState skitch);
        List<EntityId> traps = [];
        for (int i = 0; i <= _trap.MaxTraps; i++)
        {
            traps.Add(LayTrapAt(match, skitch, new Vector3(i, 0f, 5f)));
            CinderhoardStage.Seconds(match, _trapCooldown + 0.1f);
        }

        Assert.Equal(traps.Skip(1), match.AbilityAreas.Select(area => area.Id));
    }

    [Fact]
    public void ADefeatedSidesTrapsGoWithIt()
    {
        Match match = WithSkitch(out UnitState skitch);
        LayTrapAt(match, skitch, new Vector3(5f, 0f, 0f));

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Surrender(SideId.Cyan));

        Assert.Empty(match.AbilityAreas);
    }

    [Fact]
    public void ATrapNeedsExploredGroundWithinReach()
    {
        Match match = TestHeroes.Match(ShippedCinderhoard.Id, fogOfWar: true);
        EntityId skitch = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Skitch, new Vector3(-15f, 0f, -28f));
        Vector3 middleOfHq = match.Buildings[0].Position;
        TestMatches.RunTicks(match, 2);
        float reach = ShippedDefinitions.Ability(ShippedHeroes.Skitch, Trapwork).CastRange;
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, skitch, Trapwork, new Vector3(-15f + reach + 0.5f, 0f, -28f)).Rejection);
        match.GetUnit(skitch).Position = middleOfHq + new Vector3(5f, 0f, 0f);
        Assert.Equal(OrderRejection.DestinationUnreachable, TestHeroes.Cast(match, skitch, Trapwork, middleOfHq).Rejection);
        match.GetUnit(skitch).Position = new Vector3(20f, 0f, -20f); // Nobody has looked there yet.
        Assert.Equal(OrderRejection.TargetNotVisible, TestHeroes.Cast(match, skitch, Trapwork, new Vector3(20f, 0f, -15f)).Rejection);

        Assert.Empty(match.AbilityAreas);
        Assert.Equal(0f, match.GetUnit(skitch).Hero!.CooldownOf(Trapwork));
    }

    // --- For the Hoard! -----------------------------------------------------------------------

    [Fact]
    public void ForTheHoardSpendsAShareOfEveryGoodAndSharesOutTheArmour()
    {
        Match match = WithSkitch(out UnitState skitch);
        UnitState spearling = match.GetUnit(CinderhoardStage.Unit(match, ShippedCinderhoard.Spearling, 5f));
        UnitState worker = match.GetUnit(CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, -5f));
        UnitState far = match.GetUnit(CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 20f));
        UnitState enemy = match.GetUnit(CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 0f, 8f, SideId.Orange));
        UnitState stranger = match.GetUnit(CinderhoardStage.Unit(match, new DefinitionId("combat_robot"), 0f, -5f));
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(ShippedGoods.Wood, 43), new GoodAmount(ShippedGoods.Metal, 11), new GoodAmount(ShippedGoods.Ore, 3)]);

        OrderOutcome outcome = CastForTheHoard(match, skitch, Quarter);

        // A quarter is 10 Wood and 2 Metal, which weighs 3: 16 of Hoard, so 24 armour for three.
        Assert.True(outcome.Succeeded, outcome.Rejection.ToString());
        Assert.Equal([new GoodAmount(ShippedGoods.Wood, 33), new GoodAmount(ShippedGoods.Metal, 9), new GoodAmount(ShippedGoods.Ore, 3)], CinderhoardStage.Goods(match).OrderBy(good => good.Good == ShippedGoods.Ore));
        Assert.Equal([8, 8, 8, 0, 0, 0], new[] { skitch, spearling, worker, far, enemy, stranger }.Select(unit => unit.Conditions.Armour));

        CinderhoardStage.Seconds(match, _armour.Seconds - 0.2f);
        Assert.Equal(8, spearling.Conditions.Armour);
        CinderhoardStage.Seconds(match, 0.4f);
        Assert.Equal(0, spearling.Conditions.Armour);
    }

    [Fact]
    public void ForTheHoardGivesEachNoMoreThanItsMost()
    {
        Match match = WithSkitch(out UnitState skitch);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(ShippedGoods.Wood, 500)]);

        Assert.True(CastForTheHoard(match, skitch, All).Succeeded);

        Assert.Equal(_armour.MaxArmour, skitch.Conditions.Armour);
        Assert.Equal(0, CinderhoardStage.Goods(match)[ShippedGoods.Wood]);
    }

    [Theory]
    [InlineData(0, 100, OrderRejection.InvalidChoice)]
    [InlineData(Quarter, 3, OrderRejection.NotAffordable)] // A quarter of 3 is less than one Good.
    [InlineData(Quarter, 4, OrderRejection.NothingToAffect)] // 1 Good is too little armour for three.
    public void ForTheHoardIsRefusedWhenItWouldDoNothing(int choice, int wood, OrderRejection expected)
    {
        Match match = WithSkitch(out UnitState skitch);
        CinderhoardStage.Unit(match, ShippedCinderhoard.Spearling, 5f);
        CinderhoardStage.Unit(match, ShippedCinderhoard.Spearling, -5f);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(ShippedGoods.Wood, wood)]);

        Assert.Equal(expected, CastForTheHoard(match, skitch, choice).Rejection);

        Assert.Equal(wood, CinderhoardStage.Goods(match)[ShippedGoods.Wood]);
        Assert.Equal(0f, skitch.Hero!.CooldownOf(ForTheHoard));
    }

    // --- Audit --------------------------------------------------------------------------------

    /// <summary>What one Worker paid to become a Spearling in the Drill Cave, which it goes into at once.</summary>
    private static GoodAmounts PaidForASpearling(Match match, EntityId cave)
    {
        EntityId worker = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 0f, 3f);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(ShippedGoods.Wood, 100), new GoodAmount(ShippedGoods.Metal, 100)]);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [worker], cave, ShippedCinderhoard.Spearling));
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Any(unit => unit.Id == worker), 5f));
        GoodAmounts left = CinderhoardStage.Goods(match);
        return [new GoodAmount(ShippedGoods.Wood, 100 - left[ShippedGoods.Wood]), new GoodAmount(ShippedGoods.Metal, 100 - left[ShippedGoods.Metal])];
    }

    [Fact]
    public void AuditMakesRetrainingCheaperOnlyWhereHeStands()
    {
        Match match = WithSkitch(out UnitState skitch);
        EntityId cave = CinderhoardStage.Building(match, ShippedCinderhoard.DrillCave);
        GoodAmounts full = ShippedDefinitions.Retrain(ShippedCinderhoard.DrillCave, ShippedCinderhoard.Worker, ShippedCinderhoard.Spearling).Cost;
        skitch.Position = new Vector3(-_audit.Radius, 0f, 0f);

        // 6 Wood less a fifth is 4.8, and 3 Metal less a fifth is 2.4: each goes to the nearest whole number.
        Assert.Equal((6, 3), (full[ShippedGoods.Wood], full[ShippedGoods.Metal]));
        GoodAmounts near = PaidForASpearling(match, cave);
        Assert.Equal((5, 2), (near[ShippedGoods.Wood], near[ShippedGoods.Metal]));

        skitch.Position = new Vector3(-_audit.Radius - 4f, 0f, 0f);
        Assert.Equal(full.ToString(), PaidForASpearling(match, cave).ToString());
    }

    // --- Tax Season ---------------------------------------------------------------------------

    [Fact]
    public void TaxSeasonAddsToWhicheverGoodIsScarcerForEachFinishedBuilding()
    {
        Match match = WithSkitch(out UnitState skitch);
        CinderhoardStage.Building(match, ShippedCinderhoard.WarrenHole, 5f, 0f);
        CinderhoardStage.Building(match, ShippedCinderhoard.WarrenHole, 5f, 8f);
        CinderhoardStage.Building(match, ShippedCinderhoard.WarrenHole, 5f, -8f, SideId.Orange);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(ShippedGoods.Wood, 100), new GoodAmount(ShippedGoods.Ore, 100)]);
        Assert.True(TestMatches.Place(match, SideId.Cyan, ShippedCinderhoard.WarrenHole, new Vector3(-10f, 0f, 0f)).Succeeded);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(ShippedGoods.Wood, 3)]);

        TestHeroes.MustCast(match, skitch.Id, TaxSeason);

        // The HQ and two Warren Holes: Ore from 0 to 2 to 4, then the Wood is less.
        GoodAmounts goods = CinderhoardStage.Goods(match);
        Assert.Equal((3 + _tax.Amount, 2 * _tax.Amount), (goods[ShippedGoods.Wood], goods[ShippedGoods.Ore]));
    }

    [Fact]
    public void AKeyframeKeepsHisTrapHisFeesAndHisArmour()
    {
        Match match = Staged();
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Match resumed = Staged();
        CinderhoardStage.Seconds(resumed, 3f);
        resumed.RestoreKeyframe(keyframe);
        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());

        CinderhoardStage.Seconds(match, 5f);
        CinderhoardStage.Seconds(resumed, 5f);

        Assert.Empty(match.AbilityAreas); // The trap became ready and went off after the keyframe.
        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());

        static Match Staged()
        {
            Match match = WithSkitch(out UnitState skitch);
            EntityId pit = CinderhoardStage.Building(match, ShippedCinderhoard.MeltingPit, 0f, 4f, SideId.Orange);
            CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 5f, 0f, SideId.Orange);
            TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100));
            Hits(match, skitch, pit, 2);
            CastForTheHoard(match, skitch, Quarter);
            LayTrapAt(match, skitch, new Vector3(5f, 0f, 0f));
            return match;
        }
    }
}
