using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What Sir Bumble of the Wax Gate does, on the definitions the game ships.</summary>
public sealed class BumbleAbilityTests
{
    private const AbilitySlot Lance = AbilitySlot.FirstCombat;
    private const AbilitySlot Gate = AbilitySlot.SecondCombat;

    private static readonly IgnoreHit _plate = ShippedDefinitions.Effect<IgnoreHit>(ShippedHeroes.Bumble);
    private static readonly FlyAtUnit _lance = ShippedDefinitions.Effect<FlyAtUnit>(ShippedHeroes.Bumble);
    private static readonly AffectUnits _gate = ShippedDefinitions.Effect<AffectUnits>(ShippedHeroes.Bumble);
    private static readonly KnownWays _ways = ShippedDefinitions.Effect<KnownWays>(ShippedHeroes.Bumble);

    private static Match WithBumble(out UnitState bumble)
    {
        Match match = CombholdStage.OnFlatGround();
        bumble = match.GetUnit(CombholdStage.Unit(match, ShippedHeroes.Bumble, 0f));
        return match;
    }

    /// <summary>An enemy with 300 HP that fights hand to hand.</summary>
    private static UnitState Enemy(Match match, float x, float z = 0f, DefinitionId? unit = null) =>
        match.GetUnit(CombholdStage.Unit(match, unit ?? ShippedCombhold.DroneGuard, x, z, SideId.Orange));

    private static List<EntityDamaged> HitsOn(Match match, EntityId target, float seconds) =>
        [.. CombholdStage.Events(match, seconds).OfType<EntityDamaged>().Where(hit => hit.Target == target)];

    private static bool IsTaunted(Match match, EntityId unit) =>
        Observer.Observe(match, Viewer.Of(SideId.Orange)).Units.Single(view => view.Id == unit).Conditions.HasFlag(UnitConditionFlags.Taunted);

    [Fact]
    public void WaxenPlateTakesTheFirstHitAfterAWhileWithoutDamage()
    {
        Match match = WithBumble(out UnitState bumble);
        UnitState enemy = Enemy(match, 1.2f);
        Assert.NotEqual(0, HitsOn(match, bumble.Id, 2f)[0].Amount); // He just came: it isn't ready.

        TestHeroes.Kill(match, enemy.Id, SideId.Orange);
        CombholdStage.Seconds(match, _plate.AfterSeconds + 0.1f);
        int hp = bumble.Hp;
        Enemy(match, 1.2f);
        List<EntityDamaged> hits = HitsOn(match, bumble.Id, 4f);

        Assert.True(hits.Count >= 2);
        Assert.Equal(0, hits[0].Amount);
        Assert.All(hits.Skip(1), hit => Assert.True(hit.Amount > 0)); // Even a hit that did nothing starts the wait anew.
        Assert.Equal(hp - hits.Sum(hit => hit.Amount), bumble.Hp);
    }

    [Fact]
    public void WaxenPlateStopsTheDamageOfALanceButNotItsStun()
    {
        Match match = WithBumble(out UnitState bumble);
        UnitState rival = Enemy(match, 9.5f, unit: ShippedHeroes.Bumble);
        CombholdStage.Seconds(match, _plate.AfterSeconds);

        TestHeroes.MustCast(match, bumble.Id, Lance, target: rival.Id);
        Assert.True(TestMatches.RunUntil(match, () => rival.Conditions.IsStunned, 2f));

        Assert.True(rival.MaxHp - rival.Hp < _lance.Damage); // His sword at most, once he landed.
    }

    [Theory]
    [InlineData(3f)]
    [InlineData(9f)]
    public void LanceChargeFliesOverOthersAndHurtsMoreTheFurtherItWent(float distance)
    {
        Match match = WithBumble(out UnitState bumble);
        UnitState target = Enemy(match, distance);
        UnitState between = Enemy(match, distance / 2f, unit: ShippedCombhold.Worker);

        TestHeroes.MustCast(match, bumble.Id, Lance, target: target.Id);
        List<EntityDamaged> hits = [];
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            hits.AddRange(CombholdStage.Events(match, 0.1f).OfType<EntityDamaged>().Where(hit => hit.Source == bumble.Id));
            return hits.Count > 0;
        }, 2f));

        Assert.Equal(target.Id, hits[0].Target);
        float flown = (hits[0].Amount - _lance.Damage) / _lance.DamagePerMetre;
        Assert.InRange(flown, distance - 1.6f, distance - 0.4f); // Up to its edge, and it may have come nearer meanwhile.
        Assert.True(target.Conditions.IsStunned);
        Assert.Equal(between.MaxHp, between.Hp);
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, bumble.Id, Lance, target: target.Id).Rejection);
    }

    [Fact]
    public void LanceChargeFollowsWhoRunsAway()
    {
        Match match = WithBumble(out UnitState bumble);
        UnitState target = Enemy(match, 9f, unit: ShippedCombhold.Stinger);
        TestOrders.Move(match, [target.Id], new Vector3(9f, 0f, 20f));
        CombholdStage.Seconds(match, 0.3f);

        TestHeroes.MustCast(match, bumble.Id, Lance, target: target.Id);

        Assert.True(TestMatches.RunUntil(match, () => target.Conditions.IsStunned || !target.IsAlive, 2f));
    }

    [Fact]
    public void ALanceWhoseTargetDiesOnTheWayStrikesNobody()
    {
        Match match = WithBumble(out UnitState bumble);
        UnitState target = Enemy(match, 9f);
        UnitState beside = Enemy(match, 9f, 1f);
        TestHeroes.MustCast(match, bumble.Id, Lance, target: target.Id);
        CombholdStage.Seconds(match, 0.2f);
        Assert.True(bumble.Forced.IsLeap);

        TestHeroes.Kill(match, target.Id, SideId.Orange);
        Assert.True(TestMatches.RunUntil(match, () => !bumble.Forced.IsLeap, 2f));
        TestMatches.RunTicks(match, 2);

        Assert.True(beside.MaxHp - beside.Hp < _lance.Damage); // His sword at most.
        Assert.False(beside.Conditions.IsStunned);
    }

    [Fact]
    public void LanceChargeIsRefusedOutOfReachAndAcrossABuilding()
    {
        Match match = WithBumble(out UnitState bumble);
        float range = ShippedDefinitions.Ability(ShippedHeroes.Bumble, Lance).CastRange;
        UnitState far = Enemy(match, range + 1f);
        UnitState behind = Enemy(match, 0f, 8f);
        EntityId friend = CombholdStage.Unit(match, ShippedCombhold.Stinger, -3f);
        CombholdStage.Building(match, ShippedCombhold.HexHive, 0f, 4f);

        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, bumble.Id, Lance, target: far.Id).Rejection);
        Assert.Equal(OrderRejection.DestinationUnreachable, TestHeroes.Cast(match, bumble.Id, Lance, target: behind.Id).Rejection);
        Assert.Equal(OrderRejection.FriendlyTarget, TestHeroes.Cast(match, bumble.Id, Lance, target: friend).Rejection);
        Assert.Equal(0f, bumble.Hero!.CooldownOf(Lance));
    }

    [Fact]
    public void LanceChargeDoesNotCrossACliff()
    {
        GeneratedMap map = TestElevationMaps.TwoLevelMap(withRamp: false);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { Map = map, FogOfWar = false, Factions = [ShippedCombhold.Id, TestFactions.Clankers] };
        Match match = new(settings, ShippedDefinitions.For(settings.Factions), TestMaps.Pathfinder(map.Terrain));
        EntityId bumble = CombholdStage.Unit(match, ShippedHeroes.Bumble, -3f, 10f);
        EntityId above = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, map.Terrain.OnGround(new Vector3(3f, 0f, 10f)));

        Assert.Equal(OrderRejection.DestinationUnreachable, TestHeroes.Cast(match, bumble, Lance, target: above).Rejection);
    }

    [Fact]
    public void HoldTheGateDrawsEveryEnemyNearHimAndTheirOrdersGoOnAfterwards()
    {
        Match match = WithBumble(out UnitState bumble);
        EntityId hive = CombholdStage.Building(match, ShippedCombhold.HexHive, 0f, -4f);
        UnitState attacker = Enemy(match, 0f, -2f);
        UnitState walker = Enemy(match, 3f);
        UnitState worker = Enemy(match, -3f, unit: TestMatches.Worker);
        UnitState far = Enemy(match, _gate.Radius + 6f, 0f);
        TestOrders.For(match, MatchOrderKind.Attack, [attacker.Id], hive);
        TestOrders.Move(match, [walker.Id], new Vector3(3f, 0f, 20f));
        TestMatches.RunTicks(match, 1);

        TestHeroes.MustCast(match, bumble.Id, Gate);
        List<EntityDamaged> hits = [.. CombholdStage.Events(match, 2f).OfType<EntityDamaged>().Where(hit => hit.Source != bumble.Id)];

        Assert.All(new[] { attacker, walker, worker }, unit => Assert.Contains(hits, hit => hit.Source == unit.Id && hit.Target == bumble.Id));
        Assert.All(hits, hit => Assert.Equal(bumble.Id, hit.Target));
        Assert.True(IsTaunted(match, walker.Id));
        Assert.False(IsTaunted(match, far.Id));

        float left = _gate.Conditions[0].Seconds - 2f;
        CombholdStage.Seconds(match, left + 0.1f);
        Assert.False(IsTaunted(match, walker.Id));
        int hp = match.GetBuilding(hive).Hp;
        TestHeroes.Kill(match, bumble.Id);
        CombholdStage.Seconds(match, 4f);
        Assert.True(match.GetBuilding(hive).Hp < hp);
        Assert.True(walker.Position.Z > 5f);
    }

    [Fact]
    public void HoldTheGateMakesHimTakeLessDamageWhileItLasts()
    {
        Match match = WithBumble(out UnitState bumble);
        UnitState enemy = Enemy(match, 1.2f, unit: ShippedHeroes.Bumble); // Its strikes are the same everywhere.
        int full = ShippedDefinitions.Unit(ShippedHeroes.Bumble).Weapon!.Damage;
        int lessened = (int)System.MathF.Round(full * _gate.Conditions.Single(condition => condition.Kind == UnitConditionKind.DamageTaken).Strength);
        TestHeroes.MustCast(match, bumble.Id, Gate);

        float seconds = _gate.Conditions[0].Seconds;
        List<EntityDamaged> held = HitsOn(match, bumble.Id, seconds - 0.1f);
        CombholdStage.Seconds(match, 0.2f);
        TestOrders.For(match, MatchOrderKind.Attack, [enemy.Id], bumble.Id);
        List<EntityDamaged> after = HitsOn(match, bumble.Id, 2f);

        Assert.All(held, hit => Assert.Equal(lessened, hit.Amount));
        Assert.NotEmpty(held);
        Assert.Equal(full, after[0].Amount);
    }

    [Fact]
    public void ATauntEndsAtOnceWhenHeDiesOrWalksAway()
    {
        foreach (bool dies in new[] { true, false })
        {
            Match match = WithBumble(out UnitState bumble);
            UnitState enemy = Enemy(match, 4f);
            TestOrders.Move(match, [enemy.Id], new Vector3(4f, 0f, 20f));
            TestHeroes.MustCast(match, bumble.Id, Gate);
            TestMatches.RunTicks(match, 2);
            Assert.True(IsTaunted(match, enemy.Id));

            if (dies)
            {
                TestHeroes.Kill(match, bumble.Id);
            }
            else
            {
                bumble.Position = new Vector3(-10f, 0f, 0f);
            }

            TestMatches.RunTicks(match, 2);
            Assert.False(IsTaunted(match, enemy.Id));
            CombholdStage.Seconds(match, 2f);
            Assert.True(enemy.Position.Z > 3f);
        }
    }

    [Fact]
    public void AStunnedEnemyAndOneInADuelDoNotFollowTheTaunt()
    {
        MatchDefinitions definitions = ShippedDefinitions.Create();
        Match match = TestHeroes.Match(ShippedCombhold.Id, ShippedGorrakai.Id, definitions: definitions);
        UnitState bumble = match.GetUnit(CombholdStage.Unit(match, ShippedHeroes.Bumble, 0f));
        EntityId friend = CombholdStage.Unit(match, ShippedCombhold.DroneGuard, 4f, 1f);
        UnitState ursha = Enemy(match, 4f, unit: ShippedHeroes.Ursha);
        UnitState stunned = Enemy(match, -4f, unit: ShippedGorrakai.Cleaver);
        TestHeroes.MustCast(match, ursha.Id, AbilitySlot.FirstCombat, target: friend);
        TestHeroes.MustCast(match, bumble.Id, Lance, target: stunned.Id);
        Assert.True(TestMatches.RunUntil(match, () => stunned.Conditions.IsStunned, 2f));
        bumble.Position = Vector3.Zero;
        Vector3 stood = stunned.Position;

        TestHeroes.MustCast(match, bumble.Id, Gate);
        List<EntityDamaged> hits = HitsOn(match, bumble.Id, 1f);

        Assert.DoesNotContain(hits, hit => hit.Source == ursha.Id);
        Assert.False(IsTaunted(match, ursha.Id));
        Assert.Equal(stood, stunned.Position);
        Assert.Empty(hits);
    }

    [Theory]
    [InlineData(8f, true)] // Within the radius of where he was.
    [InlineData(16f, false)]
    public void WaggleDanceSpeedsUpAnOrderThatLeadsToWhereHeWas(float beyond, bool isFaster)
    {
        Match match = WithBumble(out UnitState bumble);
        EntityId friend = CombholdStage.Unit(match, ShippedCombhold.DroneGuard, -10f, 5f);
        CombholdStage.Seconds(match, 0.2f);
        bumble.Position = new Vector3(-28f, 0f, -20f); // He was at the middle, and is far off now.
        UnitState guard = match.GetUnit(friend);
        float speed = ShippedDefinitions.Unit(ShippedCombhold.DroneGuard).Speed;

        Assert.Equal(speed, guard.Speed); // It has no Order.
        TestOrders.Move(match, [friend], new Vector3(beyond, 0f, 0f));
        TestMatches.RunTicks(match, 2);

        Assert.Equal(isFaster ? speed * _ways.MoveFactor : speed, guard.Speed, 3);
    }

    [Fact]
    public void WaggleDanceForgetsAfterAWhileAndStopsWhileHeIsDeadOrAnEnemyWalks()
    {
        Match match = WithBumble(out UnitState bumble);
        CombholdStage.Seconds(match, 0.2f);
        bumble.Position = new Vector3(-28f, 0f, -20f);
        UnitState guard = match.GetUnit(CombholdStage.Unit(match, ShippedCombhold.DroneGuard, -10f, 5f));
        UnitState enemy = Enemy(match, 12f, 5f);

        Assert.True(IsFasterTo(guard, Vector3.Zero));
        Assert.False(IsFasterTo(enemy, Vector3.Zero));
        CombholdStage.Seconds(match, _ways.Seconds - 5f);
        Assert.True(IsFasterTo(guard, new Vector3(2f, 0f, 0f)));
        CombholdStage.Seconds(match, 5f);
        Assert.False(IsFasterTo(guard, new Vector3(-4f, 0f, 3f)));

        Assert.True(IsFasterTo(guard, new Vector3(-24f, 0f, -18f)));
        TestHeroes.Kill(match, bumble.Id);
        Assert.False(IsFasterTo(guard, new Vector3(-22f, 0f, -18f)));

        bool IsFasterTo(UnitState unit, Vector3 point)
        {
            Assert.True(TestOrders.Move(match, [unit.Id], point).Succeeded);
            TestMatches.RunTicks(match, 2);
            return unit.Speed > ShippedDefinitions.Unit(ShippedCombhold.DroneGuard).Speed * 1.01f;
        }
    }

    [Fact]
    public void SealTheCellKeepsABuildingWholeAndIdle()
    {
        Match match = WithBumble(out UnitState bumble);
        BuildingState post = match.GetBuilding(CombholdStage.Building(match, ShippedCombhold.StingPost, 3f));
        TestMatches.SetGoods(match, SideId.Cyan, [new(new DefinitionId("honey"), 50)]);
        UnitState enemy = Enemy(match, 5.5f, 1f, ShippedHeroes.Bumble);
        TestOrders.For(match, MatchOrderKind.Attack, [enemy.Id], post.Id);

        TestHeroes.MustCast(match, bumble.Id, AbilitySlot.Support, target: post.Id);
        TestHeroes.Kill(match, bumble.Id);
        int hp = post.Hp;
        List<TickEvent> events = CombholdStage.Events(match, ShippedDefinitions.Effect<BraceBuilding>(ShippedHeroes.Bumble).Seconds - 0.5f);
        Assert.True(post.Hp >= hp); // It may recover meanwhile.
        Assert.DoesNotContain(events.OfType<ShotFired>(), shot => shot.Shooter == post.Id);

        hp = post.Hp;
        events = CombholdStage.Events(match, 3f);
        Assert.True(post.Hp < hp);
        Assert.Contains(events.OfType<ShotFired>(), shot => shot.Shooter == post.Id);
    }

    [Fact]
    public void AKeyframeKeepsHisFlightHisTauntAndHisTrail()
    {
        Match match = Staged();
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Match resumed = Staged();
        CombholdStage.Seconds(resumed, 3f);
        resumed.RestoreKeyframe(keyframe);
        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());

        CombholdStage.Seconds(match, 5f);
        CombholdStage.Seconds(resumed, 5f);
        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());

        static Match Staged()
        {
            Match match = WithBumble(out UnitState bumble);
            UnitState target = Enemy(match, 6f);
            TestOrders.Move(match, [CombholdStage.Unit(match, ShippedCombhold.DroneGuard, -9f)], new Vector3(-1f, 0f, 3f));
            TestHeroes.MustCast(match, bumble.Id, Gate);
            TestHeroes.MustCast(match, bumble.Id, Lance, target: target.Id);
            TestMatches.RunTicks(match, 2);
            Assert.True(bumble.Forced.IsLeap);
            Assert.False(bumble.Hero!.FlightTarget.IsNone);
            Assert.True(bumble.Hero.Trail.Count > 0);
            return match;
        }
    }
}
