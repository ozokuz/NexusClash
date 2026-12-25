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
        int damage = ShippedDefinitions.Unit(ShippedElarans.Guard).Weapon!.Damage;
        Assert.Equal(damage, DamageBy(match, guard, seconds: 2f));

        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [hero.Id], target).Succeeded);
        TestHeroes.RunSeconds(match, 1f);

        // The Guard's grows and is rounded; Maren's own stays.
        float focused = damage * (1f + ShippedDefinitions.Effect<FocusDamage>(ShippedHeroes.Maren).DamageBonus);
        Assert.InRange(DamageBy(match, guard, seconds: 2f), focused - 0.51f, focused + 0.51f);
        Assert.Equal(ShippedDefinitions.Unit(ShippedHeroes.Maren).Weapon!.Damage, DamageBy(match, hero.Id, seconds: 2f));
    }

    [Fact]
    public void ShieldWallBlocksEveryShotWhileGuardsWalkSlowly()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Maren);
        EntityId guard = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, new Vector3(2f, 0f, 0f));
        EntityId shooter = match.SpawnUnit(SideId.Orange, _robot, new Vector3(2f, 0f, -6f));
        match.SetAmmo(shooter, ShippedDefinitions.Unit(_robot).Weapon!.Magazine!.Capacity);
        float speed = match.GetUnit(guard).Speed;
        BlockShots wall = ShippedDefinitions.Effect<BlockShots>(ShippedHeroes.Maren);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [shooter], guard).Succeeded);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        int hp = match.GetUnit(guard).Hp;
        Assert.Equal(speed * wall.MoveFactor, match.GetUnit(guard).Speed, 3);

        ShotFired[] shots = [.. Events(match, wall.Seconds - 0.5f).OfType<ShotFired>().Where(shot => shot.Target == guard)];

        Assert.NotEmpty(shots);
        Assert.All(shots, shot => Assert.Equal(ShotResult.Blocked, shot.Result));
        Assert.Equal(hp, match.GetUnit(guard).Hp);
        TestHeroes.RunSeconds(match, 1f);
        Assert.Equal(speed, match.GetUnit(guard).Speed, 3);
    }

    [Fact]
    public void ToArmsMakesWorkersGuardsThenSendsThemBackToWork()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Maren);
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("wood_station"), new Vector3(6f, 0f, 0f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(6f, 0f, 7f), 200);
        EntityId id = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(3f, 0f, 3f));
        UnitState worker = match.GetUnit(id);
        int full = worker.MaxHp;
        TestDamage.Deal(match, id, full / 2);
        int guardHp = ShippedDefinitions.Unit(ShippedElarans.Guard).MaxHp;
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [id], station).Succeeded);
        match.SetWorkerCargo(id, ShippedGoods.Wood, 5);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat);
        Assert.Equal((ShippedElarans.Guard, guardHp), (worker.Definition, worker.MaxHp));
        Assert.Equal(0.5f, worker.Hp / (float)guardHp, 0.02f);

        TestHeroes.RunSeconds(match, ShippedDefinitions.Effect<TemporaryJob>(ShippedHeroes.Maren).Seconds + 0.1f);
        Assert.Equal((ShippedElarans.Worker, full), (worker.Definition, worker.MaxHp));
        Assert.Equal(0.5f, worker.Hp / (float)full, 0.03f);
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
        TestHeroes.RunSeconds(match, ShippedDefinitions.Effect<TemporaryJob>(ShippedHeroes.Maren).Seconds + 1f);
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
        float usual = ShippedDefinitions.Retrain(ShippedElarans.Barracks, ShippedElarans.Worker, ShippedElarans.Guard).Seconds;
        float quick = usual / ShippedDefinitions.Effect<RetrainSpeed>(ShippedHeroes.Maren).Factor;
        Assert.InRange(TestHeroes.TrainingSeconds(match, barracks), quick - 0.1f, quick + 0.2f);
        TestHeroes.Kill(match, hero.Id);
        Assert.InRange(TestHeroes.TrainingSeconds(match, barracks), usual - 0.1f, usual + 0.2f);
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
        float repaired = workers.Length * 3f * ShippedDefinitions.Effect<CallBuilders>(ShippedHeroes.Maren).RepairHpPerSecond;
        Assert.InRange(match.GetBuilding(hq).Hp - hurt, repaired - 4f, repaired + 2f);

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
        TestDamage.Deal(match, hq, match.GetBuilding(hq).Hp - 100, from: new Vector3(8f, 0f, 6f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(5f, 0f, 1f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: hq);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat);
        Assert.Null(match.GetUnit(worker).Builder);

        TestHeroes.RunSeconds(match, ShippedDefinitions.Effect<TemporaryJob>(ShippedHeroes.Maren).Seconds + 0.2f);

        float repairs = ShippedDefinitions.Effect<CallBuilders>(ShippedHeroes.Maren).RepairHpPerSecond;
        Assert.Equal((hq, repairs), (match.GetUnit(worker).Builder!.ConstructionSite, match.GetUnit(worker).Builder!.RepairHpPerSecond));
    }

    [Fact]
    public void OverflowSparesSomeOfAMagesMana()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Ysolde);
        EntityId target = match.AddBuilding(SideId.Orange, _clankerHq, new Vector3(0f, 0f, 9f));
        EntityId mage = match.SpawnUnit(SideId.Cyan, ShippedElarans.Mage, new Vector3(2f, 0f, 2f));
        int shots = 0;
        int spent = 0;
        WeaponRecord weapon = ShippedDefinitions.Unit(ShippedElarans.Mage).Weapon!;
        int full = weapon.Magazine!.Capacity;
        for (int i = 0; i < 4; i++)
        {
            match.SetAmmo(mage, full);
            Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [mage], target).Succeeded);
            shots += Events(match, weapon.Interval * full * 2f / 3f).OfType<ShotFired>().Count(shot => shot.Shooter == mage);
            spent += full - match.GetUnit(mage).Weapon!.Ammo;
        }

        float spared = shots * ShippedDefinitions.Effect<FreeShotAura>(ShippedHeroes.Ysolde).Chance;
        Assert.InRange(shots - spent, spared * 0.3f, spared * 2f);
        Assert.True(hero.IsAlive);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(50)]
    public void ManaLanceHitsEverythingOnALineThatManaMakesLongerAndStronger(int mana)
    {
        PiercingLine lance = ShippedDefinitions.Effect<PiercingLine>(ShippedHeroes.Ysolde);
        int used = System.Math.Min(mana, lance.MaxGoods);
        float length = lance.Length + (used * lance.LengthPerGood);
        int damage = lance.Damage + (int)(used * lance.DamagePerGood);
        (Match match, UnitState hero) = With(ShippedHeroes.Ysolde);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(mana: mana));
        EntityId near = match.SpawnUnit(SideId.Orange, _robot, new Vector3(0f, 0f, 3f));
        EntityId last = match.SpawnUnit(SideId.Orange, _robot, new Vector3(0f, 0f, length));
        EntityId past = match.SpawnUnit(SideId.Orange, _robot, new Vector3(0f, 0f, length + 2f));
        EntityId beside = match.SpawnUnit(SideId.Orange, _robot, new Vector3(2f, 0f, 3f));

        match.Submit(SideId.Cyan, MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, new Vector3(0f, 0f, 1f)));
        EntityDamaged[] hits = [.. ScenarioKeyframes.Step(match).Events.OfType<EntityDamaged>().Where(hit => hit.Source == hero.Id && hit.Amount != ShippedDefinitions.Unit(ShippedHeroes.Ysolde).Weapon!.Damage)];

        Assert.Equal([near, last], hits.Select(hit => hit.Target));
        Assert.All(hits, hit => Assert.Equal(damage, hit.Amount));
        Assert.Equal(mana - used, TestMatches.GoodsOf(match, SideId.Cyan).Mana);
        Assert.All([past, beside], unit => Assert.Equal(match.GetUnit(unit).MaxHp, match.GetUnit(unit).Hp));
    }

    [Fact]
    public void ManaLanceStopsAtALockdown()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Ysolde);
        EntityId bulwark = match.SpawnUnit(SideId.Orange, ShippedHeroes.Bulwark, new Vector3(0f, 0f, 4f));
        EntityId behind = match.SpawnUnit(SideId.Orange, _robot, new Vector3(0f, 0f, 6f));
        TestHeroes.MustCast(match, bulwark, AbilitySlot.FirstCombat);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(0f, 0f, 1f));
        Assert.Equal(match.GetUnit(behind).MaxHp, match.GetUnit(behind).Hp);
        Assert.True(match.GetUnit(bulwark).MaxHp - match.GetUnit(bulwark).Hp >= ShippedDefinitions.Effect<PiercingLine>(ShippedHeroes.Ysolde).Damage);
    }

    [Fact]
    public void StarfallHurtsEnemiesInsideWithEachPulse()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Ysolde);
        EntityId inside = match.AddBuilding(SideId.Orange, _clankerHq, new Vector3(0f, 0f, 10.5f));
        EntityId friend = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(1f, 0f, 8f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat, new Vector3(0f, 0f, 10f));

        DamageStorm storm = ShippedDefinitions.Effect<DamageStorm>(ShippedHeroes.Ysolde);
        TestHeroes.RunSeconds(match, storm.Seconds + 1f);

        Simulation.Buildings.BuildingState hit = match.GetBuilding(inside);
        Assert.Equal(SimMath.Ceiling(storm.Seconds / storm.PulseSeconds) * storm.Damage, hit.MaxHp - hit.Hp); // The first comes at once.
        Assert.Equal(match.GetUnit(friend).MaxHp, match.GetUnit(friend).Hp);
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
        float crew = 3f * ShippedDefinitions.Building(ShippedElarans.Smelter).Crew!.MemberOf(ShippedElarans.Worker)!.Speed;
        Assert.Equal(crew * ShippedDefinitions.Effect<WorkSpeedAura>(ShippedHeroes.Ysolde).Factor, match.GetBuilding(well).AutomaticFactory!.Elapsed - wellStart, 0.05f);
        Assert.Equal(crew, match.GetBuilding(smelter).AutomaticFactory!.Elapsed - smelterStart, 0.05f);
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
        TestHeroes.RunSeconds(match, ShippedDefinitions.Effect<PortalPair>(ShippedHeroes.Ysolde).Seconds - 5f);
        Assert.Empty(match.AbilityAreas);
    }

    [Fact]
    public void OpenTheWayNeedsExploredGroundInRange()
    {
        Match match = TestHeroes.Match(ShippedElarans.Id, fogOfWar: true);
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Ysolde, Vector3.Zero);
        TestMatches.RunTicks(match, 1);
        float range = ShippedDefinitions.Ability(ShippedHeroes.Ysolde, AbilitySlot.Support).CastRange;
        Assert.Equal(OrderRejection.TargetNotVisible, TestHeroes.Cast(match, hero, AbilitySlot.Support, new Vector3(0f, 0f, range - 1f)).Rejection);
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, hero, AbilitySlot.Support, new Vector3(0f, 0f, range + 1f)).Rejection);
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
