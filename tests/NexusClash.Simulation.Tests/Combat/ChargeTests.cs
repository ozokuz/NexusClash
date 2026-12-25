using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>
/// A melee Unit with an engage range goes for enemies past its reach: while Idle within its leash,
/// walking back afterwards, and on an Attack-move without one, carrying on to its point.
/// </summary>
public sealed class ChargeTests
{
    private static readonly Vector3 _post = Vector3.Zero;

    [Fact]
    public void AnIdleUnitChargesAnEnemyFighterInEngageRangeAndWalksBackAfterTheFight()
    {
        Match match = OnFlatGround();
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, _post);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(7f, 0f, 0f));

        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(enemy, out _), 20f));
        Assert.True(DistanceFrom(_post, match, swordsman) > 4f);
        Assert.False(match.IsUnitIdle(swordsman));

        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(swordsman), 10f));
        Assert.True(DistanceFrom(_post, match, swordsman) < 0.5f);
    }

    [Fact]
    public void AGuestSeesWhomAChargingUnitAttacks()
    {
        Match match = OnFlatGround();
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, _post);
        match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(7f, 0f, 0f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        MatchView view = MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, Viewer.Of(SideId.Cyan)), [])).View;

        Assert.True(view.TryGetUnit(swordsman, out UnitView unit));
        Assert.Equal(CombatOrder.Charging, unit.Detail!.CombatOrder);
        Assert.Equal(new UnitActivity(UnitActivityKind.Attacking, TestMatches.CombatRobot), unit.Detail.Activity);
        Assert.Equal(new RoutePoint(MatchOrderKind.Attack, new Vector3(7f, 0f, 0f)), unit.Detail.Route!.Current);
    }

    [Fact]
    public void AnIdleUnitLeavesEnemiesPastItsEngageRangeAndThoseThatPickNoTargetsAlone()
    {
        Match match = OnFlatGround();
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, _post);
        match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(9f, 0f, 0f));
        match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(0f, 0f, 4f));

        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);

        Assert.True(match.IsUnitIdle(swordsman));
        Assert.Equal(0f, DistanceFrom(_post, match, swordsman), 3);
    }

    [Fact]
    public void AnIdleUnitGivesUpPastItsLeashAndWalksBack()
    {
        Match match = OnFlatGround();
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, _post);
        EntityId runner = match.SpawnUnit(SideId.Orange, TestMatches.Runner, new Vector3(4f, 0f, 0f));
        Assert.True(TestOrders.Move(match, [runner], new Vector3(20f, 0f, 0f)).Succeeded);

        float furthest = 0f;
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            furthest = System.Math.Max(furthest, DistanceFrom(_post, match, swordsman));
            return furthest > 1f && match.IsUnitIdle(swordsman);
        }, 30f));

        Assert.InRange(furthest, TestMelee.Leash, TestMelee.Leash + 0.5f);
        Assert.True(DistanceFrom(_post, match, swordsman) < 0.5f);
        Assert.Equal(match.GetUnit(runner).MaxHp, match.GetUnit(runner).Hp);
    }

    [Fact]
    public void BeingBaitedOverAndOverDoesNotMoveItsPost()
    {
        const int cycles = 25;
        Match match = OnFlatGround();
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, _post);

        for (int cycle = 0; cycle < cycles; cycle++)
        {
            // Always from the same side, so that stopping short of the post adds up if it is taken anew.
            EntityId bait = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(6f, 0f, 0f));
            Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(bait, out _), 20f));
            Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(swordsman), 10f));
            Assert.True(DistanceFrom(_post, match, swordsman) < 0.3f, $"After {cycle + 1} baits it stands {DistanceFrom(_post, match, swordsman)} m from its post.");
        }
    }

    [Fact]
    public void AUnitThatMovedAwayGuardsItsNewPost()
    {
        Match match = OnFlatGround();
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, _post);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        var newPost = new Vector3(-10f, 0f, 0f);
        Assert.True(TestOrders.Move(match, [swordsman], newPost).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(swordsman), 10f));

        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(-4f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(enemy, out _), 20f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(swordsman), 10f));

        Assert.True(DistanceFrom(newPost, match, swordsman) < 1f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AKeyframeInTheMiddleOfAChargeOrTheWalkBackPlaysOnTheSame(bool walkingBack)
    {
        Match match = OnFlatGround();
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, _post);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(7f, 0f, 0f));
        if (walkingBack)
        {
            Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(enemy, out _), 20f));
            Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(swordsman).Mover.IsMoving, 2f));
        }
        else
        {
            TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        }

        Assert.Equal(CombatOrder.Charging, match.GetUnit(swordsman).Weapon!.Order);
        Assert.Equal(walkingBack, match.GetUnit(swordsman).Weapon!.Charge!.Target.IsNone);
        Assert.True(match.GetUnit(swordsman).Mover.IsMoving);
        Match restored = OnFlatGround();
        restored.RestoreKeyframe(match.CaptureKeyframe());

        // Another enemy joins both, so the restored scan has something to pick too.
        foreach (Match each in new[] { match, restored })
        {
            each.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(0f, 0f, 7f));
        }

        for (int tick = 0; tick < 25 * TickRate.TicksPerSecond; tick++)
        {
            match.Step();
            restored.Step();
            Assert.Equal(match.ComputeStateHash(), restored.ComputeStateHash());
        }

        Assert.True(match.IsUnitIdle(swordsman));
        Assert.True(DistanceFrom(_post, restored, swordsman) < 0.5f);
    }

    /// <summary>With no Ramp the enemy can't be reached; with one, the way round leads past the leash.</summary>
    [Theory]
    [InlineData(false, MatchOrderKind.Move)]
    [InlineData(true, MatchOrderKind.Move)]
    [InlineData(false, MatchOrderKind.AttackMove)]
    [InlineData(true, MatchOrderKind.AttackMove)]
    public void ItLeavesAnEnemyOnHighGroundItCannotReachAndChargesTheNextOne(bool withRamp, MatchOrderKind order)
    {
        GeneratedMap map = TestElevationMaps.TwoLevelMap(withRamp);
        Match match = new(
            new MatchStartSettings(MatchFormat.OneVsOne, 7) { Map = map, FogOfWar = false }, TestMelee.Definitions(), new DotRecastPathfinder(map.Terrain));
        Vector3 post = map.Terrain.OnGround(new Vector3(-3f, 0f, 15f));
        Vector3 point = map.Terrain.OnGround(new Vector3(-3f, 0f, 24f));
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, post);
        EntityId above = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, map.Terrain.OnGround(new Vector3(3f, 0f, 15f)));

        if (order == MatchOrderKind.AttackMove)
        {
            Assert.True(TestOrders.Move(match, [swordsman], point, order).Succeeded);
            Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(swordsman), 5f), "The enemy above held up the Attack-move.");
            Assert.True(DistanceFrom(point, match, swordsman) < 1f);
        }
        else
        {
            TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
            Assert.True(match.IsUnitIdle(swordsman));
            Assert.Equal(0f, DistanceFrom(post, match, swordsman), 3);
        }

        // Further away than the enemy above, but on the Unit's own level.
        Vector3 from = match.GetUnit(swordsman).Position;
        EntityId below = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, map.Terrain.OnGround(from - new Vector3(7f, 0f, 0f)));
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(below, out _), 20f));
        Assert.Equal(match.GetUnit(above).MaxHp, match.GetUnit(above).Hp);
    }

    [Fact]
    public void AnAttackMoveChargesWhatItMeetsAndCarriesOnToItsPoint()
    {
        Match match = OnFlatGround();
        var point = new Vector3(14f, 0f, 0f);
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, new Vector3(-14f, 0f, 0f));
        EntityId worker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(-8f, 0f, 3f));
        EntityId fighter = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(-8f, 0f, -4f));

        Assert.True(TestOrders.Move(match, [swordsman], point, MatchOrderKind.AttackMove).Succeeded);

        // The fighter falls first though the Worker stands nearer.
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(fighter, out _), 25f));
        Assert.Equal(match.GetUnit(worker).MaxHp, match.GetUnit(worker).Hp);
        Assert.Equal(CombatOrder.AttackMoving, match.GetUnit(swordsman).Weapon!.Order);
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(worker, out _), 25f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(swordsman), 25f));
        Assert.True(DistanceFrom(point, match, swordsman) < 1f);
    }

    [Fact]
    public void AnAttackMoveChasesPastTheLeash()
    {
        Match match = OnFlatGround();
        var start = new Vector3(-20f, 0f, 0f);
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, start);
        EntityId worker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(-14f, 0f, 0f));
        Assert.True(TestOrders.Move(match, [worker], new Vector3(-14f, 0f, 20f)).Succeeded);

        // Its own point is close by; it follows the Worker well past the leash and then comes back to it.
        var point = new Vector3(-17f, 0f, 0f);
        Assert.True(TestOrders.Move(match, [swordsman], point, MatchOrderKind.AttackMove).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(worker, out _), 30f));
        Assert.True(DistanceFrom(start, match, swordsman) > TestMelee.Leash);
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(swordsman), 20f));
        Assert.True(DistanceFrom(point, match, swordsman) < 1f);
    }

    [Fact]
    public void AnAttackMoveChargesABuilding()
    {
        Match match = OnFlatGround();
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, new Vector3(-10f, 0f, 0f));
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(0f, 0f, 6f));

        Assert.True(TestOrders.Move(match, [swordsman], new Vector3(12f, 0f, 0f), MatchOrderKind.AttackMove).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(station).Hp < match.GetBuilding(station).MaxHp, 15f));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOrderReplacesACharge(bool queued)
    {
        Match match = OnFlatGround();
        EntityId swordsman = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, _post);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(7f, 0f, 0f));
        var point = new Vector3(-12f, 0f, 0f);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Equal(CombatOrder.Charging, match.GetUnit(swordsman).Weapon!.Order);

        OrderOutcome outcome = queued
            ? TestOrders.Queue(match, MatchOrderKind.Move, [swordsman], point: point)
            : TestOrders.Move(match, [swordsman], point);

        Assert.True(outcome.Succeeded);
        Assert.Equal(CombatOrder.Moving, match.GetUnit(swordsman).Weapon!.Order);
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(swordsman), 10f));
        Assert.True(DistanceFrom(point, match, swordsman) < 1f);
        Assert.Equal(match.GetUnit(enemy).MaxHp, match.GetUnit(enemy).Hp);
    }

    [Fact]
    public void AUnitWithoutAnEngageRangeStandsStill()
    {
        MatchDefinitions melee = TestMelee.Definitions();
        UnitRecord swordsman = melee.GetUnit(TestMelee.Swordsman);
        Match match = OnFlatGround(definitions: melee.With(units:
            [.. melee.Units.Where(unit => unit.Id != swordsman.Id), swordsman with { Weapon = swordsman.Weapon! with { Charge = null } }]));
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, _post);
        match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(4f, 0f, 0f));

        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);

        Assert.True(match.IsUnitIdle(unit));
        Assert.Equal(0f, DistanceFrom(_post, match, unit), 3);
    }

    [Theory]
    [InlineData(1.25f, 12f)]
    [InlineData(8f, 0f)]
    public void AnEngageRangeMustBeLongerThanTheWeaponRangeAndHaveALeash(float engageRange, float leash)
    {
        MatchDefinitions melee = TestMelee.Definitions();
        UnitRecord swordsman = melee.GetUnit(TestMelee.Swordsman);

        Assert.Throws<System.ArgumentException>(() => melee.With(units:
            [.. melee.Units.Where(unit => unit.Id != swordsman.Id), swordsman with { Weapon = swordsman.Weapon! with { Charge = new ChargeRecord(engageRange, leash) } }]));
    }

    private static float DistanceFrom(Vector3 point, Match match, EntityId unit) =>
        Vector3.Distance(point, match.GetUnit(unit).Position with { Y = point.Y });

    private static Match OnFlatGround(MatchDefinitions? definitions = null) => new(
        new MatchStartSettings(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(48f, 48f) },
        definitions ?? TestMelee.Definitions(),
        new DotRecastPathfinder(MapTerrain.CreateFlat(48, 48)));
}
