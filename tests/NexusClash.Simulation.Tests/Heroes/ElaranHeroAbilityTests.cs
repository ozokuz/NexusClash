using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What the abilities of Captain Maren Vale and Archmage Ysolde Tarn do to a match.</summary>
public sealed class ElaranHeroAbilityTests
{
    private static readonly DefinitionId _robot = new("combat_robot");
    private static readonly DefinitionId _clankerHq = new("hq");

    [Fact]
    public void FirstInAddsDamageToWhatMarenStrikes()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Maren);
        EntityId target = match.AddBuilding(SideId.Orange, _clankerHq, new Vector3(0f, 0f, 3f));
        EntityId guard = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, new Vector3(1.5f, 0f, 0f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [guard], target).Succeeded);
        Assert.Equal(12, DamageBy(match, guard, seconds: 2f));

        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [hero.Id], target).Succeeded);
        TestHeroes.RunSeconds(match, 1f);

        // 12 and 30% of it, rounded; Maren's own 18 stays.
        Assert.Equal(16, DamageBy(match, guard, seconds: 2f));
        Assert.Equal(18, DamageBy(match, hero.Id, seconds: 2f));
    }

    [Fact]
    public void ShieldWallBlocksEveryShotWhileGuardsWalkSlowly()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Maren);
        EntityId guard = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, new Vector3(2f, 0f, 0f));
        EntityId shooter = match.SpawnUnit(SideId.Orange, _robot, new Vector3(2f, 0f, -6f));
        match.SetAmmo(shooter, 24);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [shooter], guard).Succeeded);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        int hp = match.GetUnit(guard).Hp;
        Assert.Equal(1.75f, match.GetUnit(guard).Speed, 3);

        ShotFired[] shots = [.. Events(match, 4.5f).OfType<ShotFired>().Where(shot => shot.Target == guard)];

        Assert.NotEmpty(shots);
        Assert.All(shots, shot => Assert.Equal(ShotResult.Blocked, shot.Result));
        Assert.Equal(hp, match.GetUnit(guard).Hp);
        TestHeroes.RunSeconds(match, 1f);
        Assert.Equal(3.5f, match.GetUnit(guard).Speed, 3);
    }

    [Fact]
    public void ToArmsMakesWorkersGuardsThenSendsThemBackToWork()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Maren);
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("wood_station"), new Vector3(6f, 0f, 0f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(6f, 0f, 7f), 200);
        EntityId id = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(3f, 0f, 3f));
        TestDamage.Deal(match, id, 40);
        UnitState worker = match.GetUnit(id);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [id], station).Succeeded);
        match.SetWorkerCargo(id, ShippedGoods.Wood, 5);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat);
        Assert.Equal((ShippedElarans.Guard, 55, 110), (worker.Definition, worker.Hp, worker.MaxHp));

        TestHeroes.RunSeconds(match, 15.1f);
        Assert.Equal((ShippedElarans.Worker, 40, 80), (worker.Definition, worker.Hp, worker.MaxHp));
        Assert.Equal(station, worker.Gathering!.Station);
        Assert.Equal(5, worker.Gathering.CargoAmount);
    }

    [Fact]
    public void AWorkerKilledAsAGuardStaysDead()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Maren);
        EntityId worker = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(3f, 0f, 3f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat);
        TestHeroes.Kill(match, worker);
        TestHeroes.RunSeconds(match, 16f);
        Assert.Single(match.Units);
    }

    [Fact]
    public void AMusteredWorkerCannotRetrain()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Maren);
        EntityId barracks = match.AddBuilding(SideId.Cyan, ShippedElarans.Barracks, new Vector3(8f, 0f, 0f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(3f, 0f, 3f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat);
        OrderOutcome outcome = TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [worker], barracks, ShippedElarans.Worker));
        Assert.Equal(OrderRejection.CannotRetrain, outcome.Rejection);
    }

    [Fact]
    public void ManyHatsShortensRetrainingWhereverItGoesOn()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Maren);
        EntityId barracks = match.AddBuilding(SideId.Cyan, ShippedElarans.Barracks, new Vector3(-20f, 0f, 10f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100, metal: 100));
        Assert.InRange(TrainingSeconds(match, barracks), 7.9f, 8.2f); // 12 s at 1.5 times the pace.
        TestHeroes.Kill(match, hero.Id);
        Assert.InRange(TrainingSeconds(match, barracks), 11.9f, 12.2f);
    }

    [Fact]
    public void ManyHandsCallsWorkersToRepairABuilding()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Maren);
        EntityId hq = match.AddBuilding(SideId.Cyan, ShippedElarans.Hq, new Vector3(8f, 0f, 0f));
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, hero.Id, AbilitySlot.Support, target: hq).Rejection);
        TestDamage.Deal(match, hq, 60, from: new Vector3(8f, 0f, 6f));
        EntityId[] workers =
        [
            match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(5f, 0f, 1f)),
            match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(5f, 0f, -1f)),
        ];
        int hurt = match.GetBuilding(hq).Hp;

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: hq);
        TestHeroes.RunSeconds(match, 3f);
        Assert.InRange(match.GetBuilding(hq).Hp - hurt, 20, 26); // Two at 4 HP a second each.

        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(hq).IsDamaged, 15f));
        TestMatches.RunTicks(match, 1);
        Assert.All(workers, worker => Assert.True(match.IsUnitIdle(worker)));
    }

    [Fact]
    public void ManyHandsCallsWorkersToASite()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Maren);
        EntityId site = match.AddBuilding(SideId.Cyan, ShippedElarans.House, new Vector3(8f, 0f, 0f), underConstruction: true);
        match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(5f, 0f, 1f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: site);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 15f));
    }

    [Fact]
    public void WorkersCalledToRepairGoBackToItAfterToArms()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Maren);
        EntityId hq = match.AddBuilding(SideId.Cyan, ShippedElarans.Hq, new Vector3(8f, 0f, 0f));
        TestDamage.Deal(match, hq, 700, from: new Vector3(8f, 0f, 6f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(5f, 0f, 1f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: hq);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat);
        Assert.Null(match.GetUnit(worker).Builder);

        TestHeroes.RunSeconds(match, 15.2f);

        Assert.Equal((hq, 4f), (match.GetUnit(worker).Builder!.ConstructionSite, match.GetUnit(worker).Builder!.RepairHpPerSecond));
    }

    [Fact]
    public void OverflowSparesSomeOfAMagesMana()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Ysolde);
        EntityId target = match.AddBuilding(SideId.Orange, _clankerHq, new Vector3(0f, 0f, 9f));
        EntityId mage = match.SpawnUnit(SideId.Cyan, ShippedElarans.Mage, new Vector3(2f, 0f, 2f));
        int shots = 0;
        int spent = 0;
        for (int i = 0; i < 4; i++)
        {
            match.SetAmmo(mage, 12);
            Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [mage], target).Succeeded);
            shots += Events(match, 16f).OfType<ShotFired>().Count(shot => shot.Shooter == mage);
            spent += 12 - match.GetUnit(mage).Weapon!.Ammo;
        }

        Assert.InRange(shots - spent, 3, shots - 10); // About a third of some 32 shots.
        Assert.True(hero.IsAlive);
    }

    [Theory]
    [InlineData(0, 20, 8f)]
    [InlineData(4, 32, 10f)]
    [InlineData(50, 56, 14f)]
    public void ManaLanceHitsEverythingOnALineThatManaMakesLongerAndStronger(int mana, int damage, float length)
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Ysolde);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(mana: mana));
        EntityId near = match.SpawnUnit(SideId.Orange, _robot, new Vector3(0f, 0f, 3f));
        EntityId last = match.SpawnUnit(SideId.Orange, _robot, new Vector3(0f, 0f, length));
        EntityId past = match.SpawnUnit(SideId.Orange, _robot, new Vector3(0f, 0f, length + 2f));
        EntityId beside = match.SpawnUnit(SideId.Orange, _robot, new Vector3(2f, 0f, 3f));

        match.Submit(SideId.Cyan, MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, new Vector3(0f, 0f, 1f)));
        EntityDamaged[] hits = [.. ScenarioKeyframes.Step(match).Events.OfType<EntityDamaged>().Where(hit => hit.Source == hero.Id && hit.Amount != 22)];

        Assert.Equal([near, last], hits.Select(hit => hit.Target));
        Assert.All(hits, hit => Assert.Equal(damage, hit.Amount));
        Assert.Equal(System.Math.Max(0, mana - 12), TestMatches.GoodsOf(match, SideId.Cyan).Mana);
        Assert.Equal(120, match.GetUnit(past).Hp);
        Assert.Equal(120, match.GetUnit(beside).Hp);
    }

    [Fact]
    public void ManaLanceStopsAtALockdown()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Ysolde);
        EntityId bulwark = match.SpawnUnit(SideId.Orange, ShippedHeroes.Bulwark, new Vector3(0f, 0f, 4f));
        EntityId behind = match.SpawnUnit(SideId.Orange, _robot, new Vector3(0f, 0f, 6f));
        TestHeroes.MustCast(match, bulwark, AbilitySlot.FirstCombat);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(0f, 0f, 1f));
        Assert.Equal(120, match.GetUnit(behind).Hp);
        Assert.True(match.GetUnit(bulwark).Hp <= 400);
    }

    [Fact]
    public void StarfallHurtsEnemiesInsideForFourSeconds()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Ysolde);
        EntityId inside = match.AddBuilding(SideId.Orange, _clankerHq, new Vector3(0f, 0f, 10.5f));
        EntityId friend = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(1f, 0f, 8f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat, new Vector3(0f, 0f, 10f));

        int damage = Events(match, 6f).OfType<EntityDamaged>().Where(hit => hit.Target == inside).Sum(hit => hit.Amount);

        Assert.Equal(800 - (8 * 8), match.GetBuilding(inside).Hp);
        Assert.InRange(damage, 56, 64);
        Assert.Equal(80, match.GetUnit(friend).Hp);
        Assert.Empty(match.AbilityAreas);
    }

    [Fact]
    public void WellspringSpeedsUpManaWellsOnly()
    {
        (Match match, _) = With(ShippedHeroes.Ysolde);
        EntityId well = Crewed(match, ShippedElarans.ManaWell, new Vector3(6f, 0f, 0f));
        EntityId smelter = Crewed(match, ShippedElarans.Smelter, new Vector3(-6f, 0f, 0f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 50, ore: 50, crystal: 50));
        TestMatches.RunTicks(match, 1);
        float wellStart = match.GetBuilding(well).AutomaticFactory!.Elapsed;
        float smelterStart = match.GetBuilding(smelter).AutomaticFactory!.Elapsed;
        TestHeroes.RunSeconds(match, 3f);
        Assert.Equal(2.25f, match.GetBuilding(well).AutomaticFactory!.Elapsed - wellStart, 1);
        Assert.Equal(1.5f, match.GetBuilding(smelter).AutomaticFactory!.Elapsed - smelterStart, 1);
    }

    [Fact]
    public void OpenTheWayTakesAnyoneSentIntoAMouthToTheOther()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Ysolde);
        Vector3 far = new(0f, 0f, 18f);
        EntityId[] friends = [.. Enumerable.Range(0, 5).Select(i => match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(3f, 0f, i - 2f)))];
        EntityId passer = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(-4f, 0f, 1f));
        EntityId enemy = match.SpawnUnit(SideId.Orange, new DefinitionId("worker"), new Vector3(3f, 0f, 19f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, far);

        Assert.True(TestOrders.Move(match, friends, hero.Position).Succeeded);
        Assert.True(TestOrders.Move(match, [enemy], far).Succeeded);
        Assert.True(TestOrders.Move(match, [passer], new Vector3(4f, 0f, -3f)).Succeeded);
        TestHeroes.RunSeconds(match, 6f);

        Assert.All(friends, friend => Assert.InRange(Vector3.Distance(match.GetUnit(friend).Position, far), 0f, 4f));
        Assert.InRange(match.GetUnit(enemy).Position.Z, -4f, 4f);
        Assert.InRange(match.GetUnit(passer).Position.Z, -5f, 2f);
        TestHeroes.RunSeconds(match, 5f);
        Assert.Empty(match.AbilityAreas);
    }

    [Fact]
    public void OpenTheWayNeedsExploredGroundInRange()
    {
        Match match = TestHeroes.Match(ShippedElarans.Id, fogOfWar: true);
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Ysolde, Vector3.Zero);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(OrderRejection.TargetNotVisible, TestHeroes.Cast(match, hero, AbilitySlot.Support, new Vector3(0f, 0f, 18f)).Rejection);
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, hero, AbilitySlot.Support, new Vector3(0f, 0f, 21f)).Rejection);
        TestHeroes.MustCast(match, hero, AbilitySlot.Support, new Vector3(0f, 0f, 9f));
    }

    private static EntityId Crewed(Match match, DefinitionId building, Vector3 at)
    {
        EntityId id = match.AddBuilding(SideId.Cyan, building, at);
        EntityId worker = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, at + new Vector3(0f, 0f, 3f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [worker], id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Any(unit => unit.Id == worker), 5f));
        return id;
    }

    /// <summary>How long a Worker beside <paramref name="barracks"/> trains to be a Guard.</summary>
    private static float TrainingSeconds(Match match, EntityId barracks)
    {
        EntityId worker = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, match.GetBuilding(barracks).Position + new Vector3(0f, 0f, 3f));
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [worker], barracks, ShippedElarans.Guard)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count > 0, 5f));
        long start = match.Tick;
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count == 0, 20f));
        return (match.Tick - start) * TickRate.TickSeconds;
    }

    private static (Match Match, UnitState Hero) With(DefinitionId hero)
    {
        Match match = TestHeroes.Match(ShippedElarans.Id);
        return (match, match.GetUnit(match.SpawnUnit(SideId.Cyan, hero, Vector3.Zero)));
    }

    /// <summary>What each hit of <paramref name="source"/> takes over <paramref name="seconds"/>, all alike.</summary>
    private static int DamageBy(Match match, EntityId source, float seconds) =>
        Assert.Single(Events(match, seconds).OfType<EntityDamaged>().Where(hit => hit.Source == source).Select(hit => hit.Amount).Distinct());

    private static List<TickEvent> Events(Match match, float seconds)
    {
        List<TickEvent> events = [];
        for (int i = 0; i < seconds * TickRate.TicksPerSecond; i++)
        {
            events.AddRange(ScenarioKeyframes.Step(match).Events);
        }

        return events;
    }
}
