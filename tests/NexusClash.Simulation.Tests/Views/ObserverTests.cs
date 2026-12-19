using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Combat;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Views;

/// <summary>The fog filter: what each viewer's <see cref="MatchView"/> and tick events may hold.</summary>
public sealed class ObserverTests
{
    private static readonly Vector3 _west = new(-12f, 0f, 0f);
    private static readonly Vector3 _east = new(12f, 0f, 0f);

    [Fact]
    public void AHiddenEnemyRobotIsAbsentAndASeenOneHasNoDetails()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId own = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        EntityId near = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, _west + new Vector3(5f, 0f, 0f));
        EntityId far = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _east);
        match.Fog.Refresh();

        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));

        Assert.True(view.TryGetRobot(own, out RobotView mine));
        Assert.NotNull(mine.Detail);
        Assert.NotNull(mine.Detail!.Route);
        Assert.True(view.TryGetRobot(near, out RobotView enemy));
        Assert.Null(enemy.Detail);
        Assert.False(view.TryGetRobot(far, out _));
        Assert.NotNull(view.Fog);
    }

    [Fact]
    public void ARobotThatWalksIsNotStampedAsTeleported()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        TestMatches.RunTicks(match, 5);
        Assert.True(TestOrders.Move(match, [robot], _west + new Vector3(6f, 0f, 0f)).Applied);
        TestMatches.RunTicks(match, 5);

        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetRobot(robot, out RobotView walked));
        Assert.Equal(0, walked.TeleportedAtTick);
    }

    [Fact]
    public void OnlyTheViewersOwnSideKnowsItsGoodsAndRobotCount()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);

        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));

        Assert.NotNull(view.SideOf(SideId.Cyan)!.Goods);
        Assert.NotNull(view.SideOf(SideId.Cyan)!.RobotCount);
        Assert.Null(view.SideOf(SideId.Orange)!.Goods);
        Assert.Null(view.SideOf(SideId.Orange)!.RobotCount);
    }

    [Fact]
    public void AnAllysRobotHasDetailsButNoRoute()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true, format: MatchFormat.TwoVsTwo);
        SideId ally = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan)[1];
        EntityId robot = match.SpawnRobot(ally, TestMatches.CombatRobot, _west);

        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));

        Assert.True(view.TryGetRobot(robot, out RobotView allied));
        Assert.NotNull(allied.Detail);
        Assert.Null(allied.Detail!.Route);
        Assert.Null(view.SideOf(ally)!.Goods);
    }

    [Fact]
    public void AnAllysTurretAndFactoryDoNotShowItsGoods()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true, format: MatchFormat.TwoVsTwo);
        SideId ally = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan)[1];
        TestMatches.SetGoods(match, ally, new GoodAmounts(wood: 0, ore: 0, crystal: 0, metal: 0, ammo: 30));
        EntityId turret = match.AddBuilding(ally, TestMatches.Turret, _west);
        EntityId factory = match.AddBuilding(ally, TestMatches.MetalFactory, _west + new Vector3(0f, 0f, 8f));
        TestMatches.RunTicks(match, 2);

        MatchView cyan = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        MatchView own = Observer.Observe(match, Viewer.Of(ally));

        Assert.True(cyan.TryGetBuilding(turret, out BuildingView alliedTurret));
        Assert.Null(alliedTurret.Detail!.Turret!.StockpileAmmo);
        Assert.True(own.TryGetBuilding(turret, out BuildingView ownTurret));
        Assert.Equal(30, ownTurret.Detail!.Turret!.StockpileAmmo);

        Assert.True(cyan.TryGetBuilding(factory, out BuildingView alliedFactory));
        Assert.True(own.TryGetBuilding(factory, out BuildingView ownFactory));
        Assert.NotEqual(default, ownFactory.Detail!.AutomaticFactory!.Missing);
        Assert.Equal(default, alliedFactory.Detail!.AutomaticFactory!.Missing);
        Assert.Equal(ownFactory.Detail.AutomaticFactory.Block, alliedFactory.Detail.AutomaticFactory.Block);
    }

    [Fact]
    public void ARememberedEnemyBuildingShowsOnlyWhatAndWhereItIs()
    {
        // A third Side does the damage, so Cyan never sees it done.
        Match match = TestMatches.OnFlatGround(fogOfWar: true, format: MatchFormat.FreeForAllThree);
        SideId third = MatchFormats.Sides(MatchFormat.FreeForAllThree)[2];
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, _west + new Vector3(6f, 0f, 0f));
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        match.Fog.Refresh();

        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetBuilding(station, out BuildingView seen));
        Assert.False(seen.IsRemembered);
        Assert.NotNull(seen.Hp);
        Assert.Null(seen.Detail);

        TestOrders.WalkTo(match, worker, _east);
        TestDamage.Deal(match, station, 50, from: _west + new Vector3(6f, 0f, -5f), by: third);
        match.Fog.Refresh();
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));

        Assert.True(view.TryGetBuilding(station, out BuildingView remembered));
        Assert.True(remembered.IsRemembered);
        Assert.Equal(seen.Position, remembered.Position);
        Assert.Equal(seen.Definition, remembered.Definition);
        Assert.Null(remembered.Hp);
        Assert.Null(remembered.ConstructionProgress);
        Assert.False(view.Sees(station));

        // Destroyed out of sight, it still shows as remembered: the Team hasn't seen it go.
        TestDamage.Destroy(match, station, from: _west + new Vector3(6f, 0f, -5f), by: third);
        match.Fog.Refresh();
        MatchView afterLoss = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        Assert.True(afterLoss.TryGetBuilding(station, out BuildingView ghost));
        Assert.True(ghost.IsRemembered);
        Assert.Equal(remembered, ghost);
    }

    [Fact]
    public void AnUnfoundEnemyBuildingIsAbsent()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, _east);
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        match.Fog.Refresh();

        Assert.False(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetBuilding(station, out _));
    }

    [Fact]
    public void ADepositOutOfSightShowsTheYieldLastSeen()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId deposit = match.AddDeposit(RawResourceType.Wood, _west + new Vector3(3f, 0f, 0f), 50);
        EntityId hidden = match.AddDeposit(RawResourceType.Wood, _east, 50);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        match.Fog.Refresh();
        TestOrders.WalkTo(match, worker, new Vector3(0f, 0f, 14f));
        match.ExtractFromDeposit(deposit, 20);
        match.Fog.Refresh();

        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));

        Assert.True(view.TryGetDeposit(deposit, out DepositView remembered));
        Assert.False(remembered.IsVisible);
        Assert.Equal(50, remembered.Yield);
        Assert.False(view.TryGetDeposit(hidden, out _));
    }

    [Fact]
    public void ASpectatorSeesEverythingWithItsDetails()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId cyan = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        EntityId orange = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _east);
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, _east + new Vector3(0f, 0f, 8f));
        match.AddDeposit(RawResourceType.Wood, Vector3.Zero, 30);
        match.Fog.Refresh();

        MatchView view = Observer.Observe(match, Viewer.Spectator);

        Assert.True(view.TryGetRobot(cyan, out RobotView c) && c.Detail?.Route != null);
        Assert.True(view.TryGetRobot(orange, out RobotView o) && o.Detail?.Route != null);
        Assert.True(view.TryGetBuilding(station, out BuildingView b) && b.Detail != null && !b.IsRemembered);
        Assert.Single(view.Deposits);
        Assert.Null(view.Fog);
        Assert.All(view.Sides, side => Assert.NotNull(side.Goods));
    }

    [Fact]
    public void AnUnchangedMatchGivesAnEqualView()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        match.AddBuilding(SideId.Cyan, TestMatches.Station, _west + new Vector3(0f, 0f, 6f));
        match.Fog.Refresh();

        Assert.Equal(Observer.Observe(match, Viewer.Of(SideId.Cyan)), Observer.Observe(match, Viewer.Of(SideId.Cyan)));
    }

    [Fact]
    public void AShotFromAHiddenShooterKeepsOnlyItsTargetEnd()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _west);
        EntityId target = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _east);
        match.Fog.Refresh();
        Vector3 targetPoint = _east + new Vector3(0f, 1f, 0f);
        ShotFired shot = new(0, SideId.Cyan, _west + new Vector3(0f, 1.2f, 0f), shooter, target, targetPoint, true);
        EntityDamaged damaged = new(0, SideId.Orange, _east, target, shooter, 10, 70);
        MatchView orange = Observer.Observe(match, Viewer.Of(SideId.Orange));

        IReadOnlyList<TickEvent> seen = Observer.FilterEvents([shot, damaged], null, orange);

        Assert.Empty(seen.OfType<ShotFired>());
        UnseenShot masked = Assert.Single(seen.OfType<UnseenShot>());
        Assert.Equal(new UnseenShot(0, SideId.Orange, targetPoint, target, true), masked);
        Assert.Equal(EntityId.None, Assert.Single(seen.OfType<EntityDamaged>()).Source);
        Assert.Equal(seen, Observer.FilterEvents([shot, damaged], null, match, Viewer.Of(SideId.Orange)));
        Assert.Equal([shot, damaged], Observer.FilterEvents([shot, damaged], null, match, Viewer.Spectator));
    }

    [Fact]
    public void AShotIntoTheFogNeitherNamesNorPlacesItsTarget()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _west);
        EntityId target = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _east);
        match.Fog.Refresh();
        Vector3 muzzle = _west + new Vector3(0f, 1.2f, 0f);
        ShotFired shot = new(0, SideId.Cyan, muzzle, shooter, target, _east + new Vector3(0f, 1f, 0f), false);

        ShotFired seen = Assert.IsType<ShotFired>(Assert.Single(Observer.FilterEvents([shot], null, match, Viewer.Of(SideId.Cyan))));

        Assert.Equal(EntityId.None, seen.Target);
        Assert.True(Vector3.Distance(muzzle, seen.TargetPoint) <= Observer.ShotIntoFogLength + 0.001f);
        Assert.True(seen.Hit);
        Assert.Equal(seen, Assert.Single(Observer.FilterEvents([shot], null, Observer.Observe(match, Viewer.Of(SideId.Cyan)))));

        // Once the target is in sight the whole shot shows.
        TestOrders.WalkTo(match, target, _west + new Vector3(3f, 0f, 0f));
        match.Fog.Refresh();
        Assert.Equal(shot, Assert.Single(Observer.FilterEvents([shot], null, match, Viewer.Of(SideId.Cyan))));
    }

    [Fact]
    public void AnUnseenShotInFreeForAllDoesNotNameTheShootersSide()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true, format: MatchFormat.FreeForAllThree);
        SideId third = MatchFormats.Sides(MatchFormat.FreeForAllThree)[2];
        EntityId shooter = match.SpawnRobot(third, TestMatches.CombatRobot, _east);
        EntityId target = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        match.Fog.Refresh();
        ShotFired shot = new(0, third, _east, shooter, target, _west, false);

        IReadOnlyList<TickEvent> seen = Observer.FilterEvents([shot], null, match, Viewer.Of(SideId.Cyan));

        UnseenShot masked = Assert.IsType<UnseenShot>(Assert.Single(seen));
        Assert.Equal(SideId.Cyan, masked.Side);
        Assert.False(masked.Hit);
        Assert.Equal(seen, Observer.FilterEvents([shot], null, Observer.Observe(match, Viewer.Of(SideId.Cyan))));
    }

    [Fact]
    public void ActivityAndTurretStatusAreEnumsForTheUiToWord()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId idle = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        EntityId raider = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _west + new Vector3(0f, 0f, 4f));
        EntityId turret = match.AddBuilding(SideId.Cyan, TestMatches.Turret, _west + new Vector3(0f, 0f, -6f));
        match.SetAmmo(raider, 10);
        Assert.True(TestOrders.Move(match, [raider], _west + new Vector3(4f, 0f, 4f), MatchOrderKind.AttackMove).Succeeded);
        match.Fog.Refresh();

        MatchView cyan = Observer.Observe(match, Viewer.Of(SideId.Cyan));

        Assert.True(cyan.TryGetRobot(idle, out RobotView worker));
        Assert.Equal(new RobotActivity(RobotActivityKind.Idle), worker.Detail!.Activity);
        Assert.True(cyan.TryGetRobot(raider, out RobotView combat));
        Assert.Equal(RobotActivityKind.AttackMoving, combat.Detail!.Activity.Kind);
        Assert.True(cyan.TryGetBuilding(turret, out BuildingView building));
        TurretView weapon = Assert.IsType<TurretView>(building.Detail!.Turret);
        Assert.Equal(TestMatches.GoodsOf(match, SideId.Cyan).Ammo, weapon.StockpileAmmo);
        Assert.Null(weapon.Target);
    }

    [Fact]
    public void AShotBetweenTwoHiddenEntitiesIsDropped()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true, format: MatchFormat.FreeForAllThree);
        SideId third = MatchFormats.Sides(MatchFormat.FreeForAllThree)[2];
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _east);
        EntityId target = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _east + new Vector3(4f, 0f, 0f));
        match.SpawnRobot(third, TestMatches.Worker, _west);
        match.Fog.Refresh();
        ShotFired shot = new(0, SideId.Cyan, _east, shooter, target, _east, true);

        Assert.Empty(Observer.FilterEvents([shot], null, Observer.Observe(match, Viewer.Of(third))));
    }

    [Fact]
    public void AnEntityThatLeftSightPlaysNoDestructionButOneSeenDyingDoes()
    {
        // A third Side does the killing, so its Wreckers give Cyan no sight of the unseen Robot.
        Match match = TestMatches.OnFlatGround(fogOfWar: true, format: MatchFormat.FreeForAllThree);
        SideId third = MatchFormats.Sides(MatchFormat.FreeForAllThree)[2];
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        EntityId seen = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _west + new Vector3(5f, 0f, 0f));
        EntityId unseen = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _east);
        TestDamage.QueueDestroy(match, seen, by: third);
        TestDamage.QueueDestroy(match, unseen, by: third);
        match.Fog.Refresh();
        MatchView before = Observer.Observe(match, Viewer.Of(SideId.Cyan));

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 1);
        match.Fog.Refresh();
        MatchView after = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        IReadOnlyList<TickEvent> filtered = Observer.FilterEvents(events, before, after);

        Assert.Contains(events.OfType<EntityDestroyed>(), e => e.Entity == unseen);
        EntityDestroyed destroyed = Assert.Single(filtered.OfType<EntityDestroyed>());
        Assert.Equal(seen, destroyed.Entity);
        Assert.False(after.TryGetRobot(seen, out _));
    }

    [Fact]
    public void ACombatStopIsOnlyForTheRobotsTeam()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId robot = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _west);
        CombatStopped stopped = new(0, SideId.Cyan, _west, robot, CombatStop.MagazineEmpty);

        Assert.Single(Observer.FilterEvents([stopped], null, Observer.Observe(match, Viewer.Of(SideId.Cyan))));
        Assert.Empty(Observer.FilterEvents([stopped], null, Observer.Observe(match, Viewer.Of(SideId.Orange))));
    }

    [Fact]
    public void AnHqUnderFireAlertsOnlyItsOwnTeamEvenUnseen()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId hq = match.AddBuilding(SideId.Orange, TestMatches.Hq, _east);
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _east + new Vector3(-6f, 0f, 0f));
        match.SetAmmo(shooter, 5);
        match.Submit(SideId.Cyan, MatchOrder.ForRobots(MatchOrderKind.Attack, SideId.Cyan, [shooter], hq));

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, TickRate.TicksPerSecond * 2);

        HqDamaged alert = events.OfType<HqDamaged>().First();
        Assert.Equal((hq, SideId.Orange, 10), (alert.Hq, alert.Side, alert.Amount));
        Assert.Equal(events.OfType<HqDamaged>().Count(), Observer.FilterEvents(events, null, Observer.Observe(match, Viewer.Of(SideId.Orange))).OfType<HqDamaged>().Count());
        Assert.Empty(Observer.FilterEvents(events, null, Observer.Observe(match, Viewer.Of(SideId.Cyan))).OfType<HqDamaged>());
    }

    [Fact]
    public void AFinishedBuildingOrAProducedRobotOfAHiddenEnemyIsNotTold()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId building = match.AddBuilding(SideId.Orange, TestMatches.Station, _east);
        EntityId robot = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _east + new Vector3(3f, 0f, 0f));
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west);
        match.Fog.Refresh();
        TickEvent[] events =
        [
            new ConstructionFinished(0, SideId.Orange, _east, building),
            new RobotProduced(0, SideId.Orange, _east, building, robot),
        ];

        Assert.Equal(2, Observer.FilterEvents(events, null, Observer.Observe(match, Viewer.Of(SideId.Orange))).Count);
        Assert.Empty(Observer.FilterEvents(events, null, Observer.Observe(match, Viewer.Of(SideId.Cyan))));
    }

    [Fact]
    public void ASkirmishNeverLeaksAHiddenEntityDetailOrEvent()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-12f, 0f, -12f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(12f, 0f, 12f));
        match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(12f, 0f, -12f));
        List<EntityId> raiders = new();
        for (int i = 0; i < 3; i++)
        {
            match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-12f + 2f * i, 0f, -6f));
            EntityId raider = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, new Vector3(10f, 0f, 6f + 2f * i));
            match.SetAmmo(raider, 24);
            raiders.Add(raider);
        }

        foreach (EntityId raider in raiders)
        {
            match.Submit(SideId.Orange, MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideId.Orange, [raider], new Vector3(-12f, 0f, -8f), -1f, TestOrders.StoppingDistance));
        }

        Viewer[] viewers = [Viewer.Of(SideId.Cyan), Viewer.Of(SideId.Orange)];
        Dictionary<Viewer, MatchView> before = viewers.ToDictionary(v => v, v => Observer.Observe(match, v));
        int shotsSeenByCyan = 0;
        for (int tick = 0; tick < 600; tick++)
        {
            List<TickEvent> events = RunTickWithFog(match);
            foreach (Viewer viewer in viewers)
            {
                MatchView after = Observer.Observe(match, viewer);
                AssertNoLeaks(match, after);
                foreach (TickEvent tickEvent in Observer.FilterEvents(events, before[viewer], after))
                {
                    AssertEventSeen(tickEvent, before[viewer], after);
                    shotsSeenByCyan += viewer.Side == SideId.Cyan && tickEvent is ShotFired ? 1 : 0;
                }

                before[viewer] = after;
            }
        }

        Assert.True(shotsSeenByCyan > 0);
    }

    private static List<TickEvent> RunTickWithFog(Match match)
    {
        return [.. match.Step().Events];
    }

    private static void AssertNoLeaks(Match match, MatchView view)
    {
        SideId side = view.Viewer.Side!.Value;
        foreach (RobotView robot in view.Robots)
        {
            if (MatchFormats.AreAllies(match.Settings.Format, robot.Side, side))
            {
                Assert.NotNull(robot.Detail);
                OrderTargets targets = robot.Detail!.Targets;
                Assert.All([targets.Attack, targets.Station, targets.ConstructionSite, targets.RearmStation], id => AssertKnown(match, side, id));
                continue;
            }

            Assert.True(match.Fog.IsVisibleTo(side, robot.Id), $"Robot {robot.Id} leaked to {side} at tick {match.Tick}.");
            Assert.Null(robot.Detail);
        }

        foreach (BuildingView building in view.Buildings)
        {
            if (MatchFormats.AreAllies(match.Settings.Format, building.Side, side))
            {
                AssertKnown(match, side, building.Detail?.Turret?.TargetId ?? EntityId.None);
                continue;
            }

            Assert.Null(building.Detail);
            Assert.True(building.IsRemembered ? match.Fog.HasDiscovered(side, building.Id) : match.Fog.IsVisibleTo(side, building.Id));
            Assert.Equal(building.IsRemembered, building.Hp == null);
        }

        Assert.All(view.Sides.Where(s => s.Side != side), s => Assert.Null(s.Goods));
    }

    /// <summary>An id a view names must be a Robot the viewer sees or a building its Team found.</summary>
    private static void AssertKnown(Match match, SideId viewer, EntityId id)
    {
        if (!id.IsNone)
        {
            Assert.True(match.Fog.IsVisibleTo(viewer, id) || match.Fog.HasDiscovered(viewer, id), $"{id} leaked to {viewer} at tick {match.Tick}.");
        }
    }

    private static SideId? SideOfTarget(EntityId id, MatchView before, MatchView after)
    {
        foreach (MatchView view in new[] { after, before })
        {
            if (view.TryGetRobot(id, out RobotView robot))
            {
                return robot.Side;
            }

            if (view.TryGetBuilding(id, out BuildingView building))
            {
                return building.Side;
            }
        }

        return null;
    }

    private static void AssertEventSeen(TickEvent tickEvent, MatchView before, MatchView after)
    {
        bool Saw(EntityId id) => after.Sees(id) || before.Sees(id);
        switch (tickEvent)
        {
            case ShotFired shot:
                Assert.True(Saw(shot.Shooter));
                break;
            case UnseenShot unseen:
                Assert.True(Saw(unseen.Target));
                Assert.Equal(unseen.Side, SideOfTarget(unseen.Target, before, after));
                break;
            case EntityDamaged damaged:
                Assert.True(Saw(damaged.Target));
                Assert.True(damaged.Source.IsNone || Saw(damaged.Source));
                break;
            case EntityDestroyed destroyed:
                Assert.True(Saw(destroyed.Entity));
                break;
        }
    }
}
