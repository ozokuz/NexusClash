using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What the abilities of Foreman-01 and Bulwark do to a match.</summary>
public sealed class ClankerHeroAbilityTests
{
    private static readonly DefinitionId _robot = new("combat_robot");
    private static readonly DefinitionId _worker = new("worker");
    private static readonly DefinitionId _metalFactory = new("metal_factory");
    private static readonly DefinitionId _robotFactory = new("robot_factory");

    [Fact]
    public void HazardPayAddsDamageByTheShareOfHpARobotLost()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Foreman);
        EntityId near = match.SpawnUnit(SideId.Cyan, _robot, hero.Position + new Vector3(2f, 0f, 0f));
        UnitRecord robot = ShippedDefinitions.Unit(_robot);
        TestDamage.Deal(match, near, robot.MaxHp / 2);

        // Half its HP lost: half of the bonus.
        float bonus = ShippedDefinitions.Effect<WoundedDamageAura>(ShippedHeroes.Foreman).MaxBonus / 2f;
        Assert.InRange(ShotDamageOf(match, near), (robot.Weapon!.Damage * (1f + bonus)) - 0.51f, (robot.Weapon.Damage * (1f + bonus)) + 0.51f);

        TestHeroes.Kill(match, hero.Id);
        Assert.Equal(robot.Weapon.Damage, ShotDamageOf(match, near));
    }

    [Fact]
    public void OverclockSpeedsRobotsUpThenWearsThemOutForAsLong()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Foreman);
        EntityId robot = match.SpawnUnit(SideId.Cyan, _robot, hero.Position + new Vector3(2f, 0f, 0f));
        EntityId far = match.SpawnUnit(SideId.Cyan, _robot, hero.Position + new Vector3(15f, 0f, 0f));

        float speed = match.GetUnit(far).Speed;
        OverclockBurst overclock = ShippedDefinitions.Effect<OverclockBurst>(ShippedHeroes.Foreman);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);

        Assert.Equal(speed * overclock.MoveFactor, match.GetUnit(robot).Speed, 3);
        Assert.Equal(speed, match.GetUnit(far).Speed, 3);
        TestHeroes.RunSeconds(match, overclock.Seconds + 0.1f);
        Assert.Equal(speed * overclock.TiredFactor, match.GetUnit(robot).Speed, 3);
        TestHeroes.RunSeconds(match, overclock.Seconds + 0.1f);
        Assert.Equal(speed, match.GetUnit(robot).Speed, 3);
    }

    [Fact]
    public void AnOverclockedRobotFiresFasterThenSlower()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Foreman);
        EntityId robot = Armed(match, SideId.Cyan, hero.Position + new Vector3(0f, 0f, 2f));
        EntityId target = match.AddBuilding(SideId.Orange, new DefinitionId("hq"), hero.Position + new Vector3(0f, 0f, 9f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [robot], target).Succeeded);

        OverclockBurst overclock = ShippedDefinitions.Effect<OverclockBurst>(ShippedHeroes.Foreman);
        float usual = 1f / ShippedDefinitions.Unit(_robot).Weapon!.Interval;
        const float watched = 5f;

        float quick = usual * overclock.FireFactor * watched;
        Assert.InRange(ShotsBy(match, robot, watched), quick - 1f, quick + 1f);
        TestHeroes.RunSeconds(match, overclock.Seconds - watched + 0.1f);
        float tired = usual * overclock.TiredFactor * watched;
        Assert.InRange(ShotsBy(match, robot, watched), tired - 1f, tired + 1f);
    }

    [Fact]
    public void ACastWaitsForItsCooldownAndACastWithNothingToDoCostsNone()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Foreman);
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, hero.Id, AbilitySlot.FirstCombat).Rejection);
        match.SpawnUnit(SideId.Cyan, _robot, hero.Position + new Vector3(2f, 0f, 0f));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, hero.Id, AbilitySlot.FirstCombat).Rejection);
        TestHeroes.RunSeconds(match, ShippedDefinitions.Ability(ShippedHeroes.Foreman, AbilitySlot.FirstCombat).CooldownSeconds);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
    }

    [Theory]
    [InlineData(AbilitySlot.CombatPassive)]
    [InlineData(AbilitySlot.SupportPassive)]
    [InlineData((AbilitySlot)9)]
    public void APassiveAbilityCannotBeCast(AbilitySlot slot)
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Foreman);
        Assert.Equal(OrderRejection.NotCastable, TestHeroes.Cast(match, hero.Id, slot).Rejection);
    }

    [Fact]
    public void ADroppedTurretFiresItsOwnShotsAndLeavesWhenTheyAreGone()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Foreman);
        EntityId wall = match.SpawnUnit(SideId.Orange, TestMatches.Runner, hero.Position + new Vector3(0f, 0f, 9f));
        Vector3 spot = hero.Position + new Vector3(0f, 0f, 5f);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat, spot);
        BuildingState turret = match.Buildings.Single(building => building.Definition == ShippedHeroes.FieldTurret);
        Assert.True(turret.IsOperational);

        BuildingRecord record = ShippedDefinitions.Building(ShippedHeroes.FieldTurret);
        int shots = ShotsBy(match, turret.Id, (record.Magazine + 1) * record.ShotInterval);

        Assert.InRange(shots, record.Magazine - 1, record.Magazine); // Its first may go off in the tick it lands.
        Assert.False(match.TryGetBuilding(turret.Id, out _));
        Assert.True(match.GetUnit(wall).IsAlive);
    }

    [Fact]
    public void ADroppedTurretLeavesWhenItsTimeIsUp()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Foreman);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat, hero.Position + new Vector3(0f, 0f, 5f));
        EntityId turret = match.Buildings.Single(building => building.Definition == ShippedHeroes.FieldTurret).Id;

        TestHeroes.RunSeconds(match, ShippedDefinitions.Effect<DeployBuilding>(ShippedHeroes.Foreman).Seconds - 0.5f);
        Assert.True(match.TryGetBuilding(turret, out _));
        TestHeroes.RunSeconds(match, 1f);
        Assert.False(match.TryGetBuilding(turret, out _));
    }

    [Fact]
    public void ADroppedTurretNeedsRoomWithinReach()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Foreman);
        Vector3 spot = hero.Position + new Vector3(0f, 0f, 5f);
        match.SpawnUnit(SideId.Cyan, _robot, spot);
        Assert.Equal(OrderRejection.BlockedByUnit, TestHeroes.Cast(match, hero.Id, AbilitySlot.SecondCombat, spot).Rejection);
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, hero.Id, AbilitySlot.SecondCombat, hero.Position + new Vector3(0f, 0f, 9f)).Rejection);
    }

    [Fact]
    public void OnScheduleSpeedsUpBuildingsNearTheHero()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Foreman);
        EntityId near = match.AddBuilding(SideId.Cyan, _metalFactory, hero.Position + new Vector3(0f, 0f, 6f));
        EntityId far = match.AddBuilding(SideId.Cyan, _metalFactory, hero.Position + new Vector3(0f, 0f, 20f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100, ore: 100));
        TestMatches.RunTicks(match, 1);

        TestHeroes.RunSeconds(match, 3f);

        float factor = ShippedDefinitions.Effect<WorkSpeedAura>(ShippedHeroes.Foreman).Factor;
        Assert.InRange(Elapsed(match, near) / Elapsed(match, far), factor - 0.05f, factor + 0.05f);
    }

    [Fact]
    public void DoubleShiftSpeedsUpABuildingThenStopsIt()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Foreman);
        EntityId factory = match.AddBuilding(SideId.Cyan, _robotFactory, hero.Position + new Vector3(0f, 0f, 6f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(crystal: 90, metal: 90));
        for (int i = 0; i < 4; i++)
        {
            Assert.True(TestOrders.Enqueue(match, SideId.Cyan, factory, _robot).Succeeded);
        }

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: factory);
        WorkBurst burst = ShippedDefinitions.Effect<WorkBurst>(ShippedHeroes.Foreman);
        float robots = burst.Seconds * burst.Factor * ShippedDefinitions.Effect<WorkSpeedAura>(ShippedHeroes.Foreman).Factor / ShippedDefinitions.Unit(_robot).BuildSeconds;
        TestHeroes.RunSeconds(match, burst.Seconds);
        Assert.Equal(robots, RobotsMade(), 0.05f);
        TestHeroes.RunSeconds(match, burst.RestSeconds - 1f);
        Assert.Equal(robots, RobotsMade(), 0.05f);
        TestHeroes.RunSeconds(match, 3f);
        Assert.True(RobotsMade() > robots + 0.05f);

        float RobotsMade() => match.Units.Count(unit => unit.Definition == _robot) + match.GetBuilding(factory).ProductionBuilding!.Progress;
    }

    [Fact]
    public void DoubleShiftNeedsAFinishedBuildingThatWorks()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Foreman);
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("wood_station"), hero.Position + new Vector3(0f, 0f, 6f));
        EntityId enemy = match.AddBuilding(SideId.Orange, _metalFactory, hero.Position + new Vector3(6f, 0f, 0f));

        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, hero.Id, AbilitySlot.Support, target: station).Rejection);
        Assert.Equal(OrderRejection.InvalidTarget, TestHeroes.Cast(match, hero.Id, AbilitySlot.Support, target: enemy).Rejection);
    }

    [Fact]
    public void SparePartsRepairBulwarkWhenARobotFallsNearby()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Bulwark);
        EntityId near = match.SpawnUnit(SideId.Cyan, _worker, hero.Position + new Vector3(3f, 0f, 0f));
        EntityId far = match.SpawnUnit(SideId.Cyan, _worker, hero.Position + new Vector3(20f, 0f, 0f));
        TestDamage.Deal(match, hero.Id, 50);
        int hurt = hero.Hp;

        TestHeroes.Kill(match, far);
        Assert.Equal(hurt, hero.Hp);
        TestHeroes.Kill(match, near);
        Assert.Equal(hurt + ShippedDefinitions.Effect<SalvageAura>(ShippedHeroes.Bulwark).Hp, hero.Hp);
    }

    [Fact]
    public void LockdownTakesTheShotsThatCrossTheWall()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Bulwark);
        EntityId behind = match.SpawnUnit(SideId.Cyan, _worker, hero.Position + new Vector3(1f, 0f, -2f));
        EntityId shooter = Armed(match, SideId.Orange, hero.Position + new Vector3(0f, 0f, 4f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [shooter], behind).Succeeded);

        int shots = ShotsBy(match, shooter, seconds: 5f);

        Assert.Equal(match.GetUnit(behind).MaxHp, match.GetUnit(behind).Hp);
        Assert.NotEqual(0, shots);
        Assert.InRange((hero.MaxHp - hero.Hp) / ShippedDefinitions.Unit(_robot).Weapon!.Damage, shots, shots + 1); // One may go off as it is ordered.
    }

    [Fact]
    public void AWallStopsBulwarkAndEveryoneElseUntilItPacksUp()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Bulwark);
        Vector3 stood = hero.Position;
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);

        Assert.Equal(OrderRejection.StandsAsWall, TestOrders.Move(match, [hero.Id], new Vector3(5f, 0f, 5f)).Rejection);
        EntityId walker = match.SpawnUnit(SideId.Cyan, _worker, stood + new Vector3(0f, 0f, 4f));
        Assert.True(TestOrders.Move(match, [walker], stood + new Vector3(0f, 0f, -4f)).Succeeded);
        float widest = 0f;
        for (int i = 0; i < 90; i++)
        {
            TestMatches.RunTicks(match, 1);
            widest = System.Math.Max(widest, System.Math.Abs(match.GetUnit(walker).Position.X - stood.X));
        }

        Assert.True(widest > 1.5f, $"It walked through the wall: only {widest} m aside.");
        Assert.Equal(stood, hero.Position);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, hero.Id, AbilitySlot.FirstCombat).Rejection);
        TestOrders.WalkTo(match, hero.Id, stood + new Vector3(4f, 0f, 0f));
    }

    [Fact]
    public void AFallenWallLeavesTheWayOpen()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Bulwark);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        Assert.Contains(hero.Id, match.Pathfinder.Footprints.Keys);
        TestHeroes.Kill(match, hero.Id);
        Assert.DoesNotContain(hero.Id, match.Pathfinder.Footprints.Keys);
    }

    [Fact]
    public void MagnetPulseDragsEnemiesToBulwarkAndLeavesFriendsAlone()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Bulwark);
        EntityId enemy = match.SpawnUnit(SideId.Orange, _worker, hero.Position + new Vector3(0f, 0f, 6.5f));
        EntityId friend = match.SpawnUnit(SideId.Cyan, _worker, hero.Position + new Vector3(6f, 0f, 0f));
        Vector3 stood = match.GetUnit(friend).Position;

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat);
        TestHeroes.RunSeconds(match, ShippedDefinitions.Effect<MagnetPull>(ShippedHeroes.Bulwark).Seconds);

        Assert.InRange(Vector3.Distance(match.GetUnit(enemy).Position, hero.Position), 0f, 1.5f);
        Assert.Equal(stood, match.GetUnit(friend).Position);
    }

    [Fact]
    public void LoadBearerPicksUpAtADepositAndDropsWhilePassingAStation()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Bulwark);
        match.AddDeposit(ShippedGoods.Wood, hero.Position + new Vector3(3f, 0f, 0f), 100);
        match.AddBuilding(SideId.Cyan, new DefinitionId("ore_station"), hero.Position + new Vector3(0f, 0f, 9f));
        match.AddBuilding(SideId.Cyan, new DefinitionId("wood_station"), hero.Position + new Vector3(-12f, 0f, 9f));
        TestMatches.SetGoods(match, SideId.Cyan, default);

        PassiveHauling hauling = ShippedDefinitions.Effect<PassiveHauling>(ShippedHeroes.Bulwark);
        TestHeroes.RunSeconds(match, (hauling.Capacity * hauling.SecondsPerGood) + 0.5f);
        Assert.Equal(hauling.Capacity, hero.Hero!.CargoAmount);

        TestOrders.WalkTo(match, hero.Id, hero.Position + new Vector3(0f, 0f, 6f));
        Assert.Equal(0, TestMatches.GoodsOf(match, SideId.Cyan).Wood);
        TestOrders.WalkTo(match, hero.Id, hero.Position + new Vector3(-20f, 0f, 0f));
        Assert.Equal(hauling.Capacity, TestMatches.GoodsOf(match, SideId.Cyan).Wood);
        Assert.Equal(0, hero.Hero!.CargoAmount);
    }

    [Fact]
    public void TheLoadBearerTakesFromADepositAtTheSpeedOfTheEnvironment()
    {
        PassiveHauling hauling = ShippedDefinitions.Effect<PassiveHauling>(ShippedHeroes.Bulwark);
        RawResourceRules wood = new() { Good = ShippedGoods.Wood, Deposits = new DepositCountRange(1, 1), ClusterRadius = 1f, GatherSpeed = 0.5f };
        (Match match, UnitState hero) = With(ShippedHeroes.Bulwark, TestMatches.Forest with { RawResources = [wood] });
        match.AddDeposit(ShippedGoods.Wood, hero.Position + new Vector3(3f, 0f, 0f), 100);

        TestHeroes.RunSeconds(match, (4f * hauling.SecondsPerGood) + 0.5f);

        Assert.Equal(2, hero.Hero!.CargoAmount);
    }

    [Fact]
    public void HoldTheDoorKeepsABuildingWholeAndStopsItsWork()
    {
        (Match match, UnitState hero) = With(ShippedHeroes.Bulwark);
        EntityId factory = match.AddBuilding(SideId.Cyan, _metalFactory, hero.Position + new Vector3(0f, 0f, -6f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100, ore: 100));
        EntityId shooter = Armed(match, SideId.Orange, hero.Position + new Vector3(0f, 0f, -13f));
        TestMatches.RunTicks(match, 1);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: factory);
        float elapsed = Elapsed(match, factory);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [shooter], factory).Succeeded);
        TestHeroes.RunSeconds(match, ShippedDefinitions.Effect<BraceBuilding>(ShippedHeroes.Bulwark).Seconds - 1f);
        Assert.False(match.GetBuilding(factory).IsDamaged);
        Assert.Equal(elapsed, Elapsed(match, factory), 2);

        TestHeroes.RunSeconds(match, 3f);
        Assert.True(match.GetBuilding(factory).IsDamaged);
    }

    private static float Elapsed(Match match, EntityId factory) => match.GetBuilding(factory).AutomaticFactory!.Elapsed;

    private static (Match Match, UnitState Hero) With(DefinitionId hero, EnvironmentRecord? world = null)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        UnitRecord runner = TestMatches.Definitions().GetUnit(TestMatches.Runner);
        Match match = TestHeroes.Match(TestHeroes.Clankers, definitions: shipped.With(units: [.. shipped.Units, runner], environments: world == null ? null : [world, .. shipped.Environments.Where(other => other.Id != world.Id)]));
        return (match, match.GetUnit(match.SpawnUnit(SideId.Cyan, hero, Vector3.Zero)));
    }

    private static EntityId Armed(Match match, SideId side, Vector3 at)
    {
        EntityId robot = match.SpawnUnit(side, _robot, at);
        match.SetAmmo(robot, ShippedDefinitions.Unit(_robot).Weapon!.Magazine!.Capacity);
        return robot;
    }

    private static int ShotsBy(Match match, EntityId shooter, float seconds) =>
        Events(match, seconds).OfType<ShotFired>().Count(shot => shot.Shooter == shooter);

    /// <summary>The damage of one shot <paramref name="robot"/> fires at an enemy put in front of it for that.</summary>
    private static int ShotDamageOf(Match match, EntityId robot)
    {
        EntityId target = match.AddBuilding(SideId.Orange, _metalFactory, match.GetUnit(robot).Position + new Vector3(0f, 0f, 7f));
        match.SetAmmo(robot, ShippedDefinitions.Unit(_robot).Weapon!.Magazine!.Capacity);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [robot], target).Succeeded);
        int damage = Events(match, 3f).OfType<EntityDamaged>().First(hit => hit.Source == robot).Amount;
        Assert.True(TestOrders.Move(match, [robot], match.GetUnit(robot).Position).Succeeded);
        TestHeroes.Kill(match, target, SideId.Orange);
        return damage;
    }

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
