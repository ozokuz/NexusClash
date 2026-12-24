using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Views;

/// <summary>
/// The fog filter: what a <see cref="Viewer"/> may know of a match (<see cref="Observe"/>) and of
/// its tick events (<see cref="FilterEvents(IEnumerable{TickEvent}, MatchView?, MatchView)"/>). Another Team's entities appear only while seen
/// (buildings and Deposits also while remembered), and never with their details.
/// </summary>
public static class Observer
{
    /// <summary>How far a shot into the fog shows from the muzzle of a shooter the viewer sees.</summary>
    public const float ShotIntoFogLength = 1.5f;

    /// <summary>What <paramref name="viewer"/> may know of <paramref name="match"/> now.</summary>
    public static MatchView Observe(Match match, Viewer viewer)
    {
        System.ArgumentNullException.ThrowIfNull(match);
        System.ArgumentNullException.ThrowIfNull(viewer);
        ISimulationProfiler? profiler = match.Profiler;
        if (profiler == null)
        {
            return ObserveCore(match, viewer);
        }

        profiler.BeginSection(SimulationProfileSection.Observe);
        try
        {
            return ObserveCore(match, viewer);
        }
        finally
        {
            profiler.EndSection(SimulationProfileSection.Observe);
        }
    }

    private static MatchView ObserveCore(Match match, Viewer viewer)
    {
        FogOfWar fog = match.Fog;
        SideId? side = viewer.Side;
        MatchFormat format = match.Settings.Format;
        TeamFog? teamFog = side is SideId own && fog.Enabled ? fog.TeamOf(own) : null;

        List<SideView> sides = new();
        foreach (SideId each in MatchFormats.Sides(format))
        {
            bool mine = side == null || side == each;
            sides.Add(new SideView(
                each,
                MatchFormats.TeamOf(format, each),
                match.FactionOf(each).Id,
                match.IsDefeated(each),
                mine ? match.Goods.Available(each, GoodsContext.SideWide) : null,
                mine ? match.RobotCountOf(each) : null,
                match.FactionOf(each).RobotCap));
        }

        List<RobotView> robots = new();
        foreach (RobotState robot in match.Robots)
        {
            if (!robot.IsAlive)
            {
                continue;
            }

            bool team = IsTeam(format, side, robot.Side);
            if (!team && !fog.IsVisibleTo(side!.Value, robot.Id))
            {
                continue;
            }

            robots.Add(new RobotView(
                robot.Id,
                robot.Side,
                robot.Definition,
                robot.IsWorker,
                robot.Position,
                robot.Yaw,
                robot.Hp,
                robot.MaxHp,
                robot.Mover.IsMoving,
                team ? DetailOf(match, robot, side == null || side == robot.Side, side) : null));
        }

        List<BuildingView> buildings = new();
        foreach (BuildingState building in match.Buildings)
        {
            if (!building.IsAlive)
            {
                continue;
            }

            bool team = IsTeam(format, side, building.Side);
            bool seen = team || fog.IsVisibleTo(side!.Value, building.Id);
            if (seen)
            {
                buildings.Add(new BuildingView(
                    building.Id,
                    building.Side,
                    building.Definition,
                    building.Position,
                    building.Yaw,
                    building.Footprint,
                    false,
                    building.Hp,
                    building.MaxHp,
                    building.IsUnderConstruction,
                    building.ConstructionProgress,
                    building.IsDeconstructing,
                    building.DeconstructProgress,
                    team ? DetailOf(match, building, ownGoods: side == null || side == building.Side, side) : null));
            }
            else if (teamFog != null && teamFog.TryGetRememberedBuilding(building.Id, out RememberedBuilding memory))
            {
                buildings.Add(Remembered(building.Id, memory));
            }
        }

        // Found buildings destroyed out of the Team's sight still show as it remembers them.
        if (teamFog != null)
        {
            bool added = false;
            foreach (EntityId id in teamFog.DiscoveredBuildings)
            {
                if ((!match.TryGetBuilding(id, out BuildingState live) || !live.IsAlive)
                    && teamFog.TryGetRememberedBuilding(id, out RememberedBuilding memory))
                {
                    buildings.Add(Remembered(id, memory));
                    added = true;
                }
            }

            if (added)
            {
                buildings.Sort(static (a, b) => a.Id.CompareTo(b.Id));
            }
        }

        List<DepositView> deposits = new();
        foreach (DepositState deposit in match.Deposits)
        {
            if (side == null || !fog.Enabled)
            {
                deposits.Add(new DepositView(deposit.Id, deposit.Good, deposit.Position, deposit.MaxYield, deposit.RemainingYield, true));
                continue;
            }

            if (fog.IsDepositVisible(side.Value, deposit.Id) || (deposit.IsDepleted && teamFog!.HasDiscoveredDeposit(deposit.Id) && fog.IsVisible(side.Value, deposit.Position)))
            {
                deposits.Add(new DepositView(deposit.Id, deposit.Good, deposit.Position, deposit.MaxYield, deposit.RemainingYield, true));
            }
            else if (teamFog!.HasDiscoveredDeposit(deposit.Id))
            {
                int yield = teamFog.TryGetLastSeenYield(deposit.Id, out int seen) ? seen : deposit.MaxYield;
                deposits.Add(new DepositView(deposit.Id, deposit.Good, deposit.Position, deposit.MaxYield, yield, false));
            }
        }

        return new MatchView(
            match.Tick,
            match.ViewEpoch,
            viewer,
            [.. sides],
            [.. robots],
            [.. buildings],
            [.. deposits],
            teamFog,
            match.Outcome);
    }

    /// <summary>
    /// The events of a tick <paramref name="after"/>'s viewer may know, judged by what it saw during
    /// the tick: an entity counts as seen when it was in <paramref name="before"/> (the view taken
    /// before the tick) or is in <paramref name="after"/> (the view taken after). A shot from an
    /// unseen shooter at a seen target becomes an <see cref="UnseenShot"/>, which keeps only its
    /// target end and the target's Side; a destroyed entity plays only when it was seen, so
    /// leaving sight never looks like a destruction. Combat stops, HQ alerts and produced Robots are only
    /// for the owner's Team; a finished building also for whoever sees it.
    /// </summary>
    public static IReadOnlyList<TickEvent> FilterEvents(IEnumerable<TickEvent> events, MatchView? before, MatchView after)
    {
        System.ArgumentNullException.ThrowIfNull(after);
        SideId? viewer = after.Viewer.Side;
        TeamId? team = viewer is SideId side ? after.SideOf(side)?.Team : null;
        return Filter(
            events,
            after.Viewer,
            before,
            after.Epoch,
            after.Sees,
            owner => after.SideOf(owner)?.Team == team,
            id => SideIn(after, id) ?? (before != null && before.Epoch == after.Epoch ? SideIn(before, id) : null));
    }

    /// <summary>
    /// As <see cref="FilterEvents(IEnumerable{TickEvent}, MatchView?, MatchView)"/>, judging what
    /// <paramref name="viewer"/> sees now straight from <paramref name="match"/>'s fog: for events
    /// played inside a tick, before its view is taken.
    /// </summary>
    public static IReadOnlyList<TickEvent> FilterEvents(IEnumerable<TickEvent> events, MatchView? before, Match match, Viewer viewer)
    {
        System.ArgumentNullException.ThrowIfNull(match);
        System.ArgumentNullException.ThrowIfNull(viewer);
        MatchFormat format = match.Settings.Format;
        if (viewer.Side is not SideId side)
        {
            return Filter(events, viewer, before, match.ViewEpoch, static _ => true, static _ => true, static _ => null);
        }

        return Filter(
            events,
            viewer,
            before,
            match.ViewEpoch,
            id => match.Fog.IsVisibleTo(side, id),
            owner => MatchFormats.AreAllies(format, owner, side),
            id => SideIn(match, id) ?? (before != null && before.Epoch == match.ViewEpoch ? SideIn(before, id) : null));
    }

    private static SideId? SideIn(MatchView view, EntityId id)
    {
        if (view.TryGetRobot(id, out RobotView robot))
        {
            return robot.Side;
        }

        return view.TryGetBuilding(id, out BuildingView building) ? building.Side : null;
    }

    private static SideId? SideIn(Match match, EntityId id)
    {
        if (match.TryGetRobot(id, out RobotState robot))
        {
            return robot.Side;
        }

        return match.TryGetBuilding(id, out BuildingState building) ? building.Side : null;
    }

    private static List<TickEvent> Filter(
        IEnumerable<TickEvent> events,
        Viewer viewer,
        MatchView? before,
        int epoch,
        System.Func<EntityId, bool> seesNow,
        System.Func<SideId, bool> isTeam,
        System.Func<EntityId, SideId?> sideOf)
    {
        System.ArgumentNullException.ThrowIfNull(events);
        List<TickEvent> visible = new();
        if (viewer.IsSpectator)
        {
            visible.AddRange(events);
            return visible;
        }

        bool Saw(EntityId id) => !id.IsNone && (seesNow(id) || (before != null && before.Epoch == epoch && before.Sees(id)));
        foreach (TickEvent tickEvent in events)
        {
            switch (tickEvent)
            {
                case ShotFired shot:
                    if (Saw(shot.Shooter))
                    {
                        visible.Add(Saw(shot.Target) ? shot : IntoTheFog(shot));
                    }
                    else if (Saw(shot.Target) && sideOf(shot.Target) is SideId targetSide)
                    {
                        visible.Add(new UnseenShot(shot.Tick, targetSide, shot.TargetPoint, shot.Target, shot.Hit));
                    }

                    break;
                case EntityDamaged damaged:
                    if (Saw(damaged.Target))
                    {
                        visible.Add(damaged.Source.IsNone || Saw(damaged.Source) ? damaged : damaged with { Source = EntityId.None });
                    }

                    break;
                case EntityDestroyed destroyed:
                    if (Saw(destroyed.Entity))
                    {
                        visible.Add(destroyed);
                    }

                    break;
                case CombatStopped or HqDamaged or RobotProduced:
                    if (isTeam(tickEvent.Side))
                    {
                        visible.Add(tickEvent);
                    }

                    break;
                case ConstructionFinished finished:
                    if (isTeam(finished.Side) || Saw(finished.Building))
                    {
                        visible.Add(finished);
                    }

                    break;
                default:
                    // Defeats and the match's end are public.
                    visible.Add(tickEvent);
                    break;
            }
        }

        return visible;
    }

    /// <summary>
    /// A seen shooter's shot at something the viewer doesn't see: no target, and only a flash this
    /// long from the muzzle the way it fired, so neither the id nor the distance leaks.
    /// </summary>
    private static ShotFired IntoTheFog(ShotFired shot)
    {
        Vector3 flat = new(shot.TargetPoint.X - shot.Position.X, 0f, shot.TargetPoint.Z - shot.Position.Z);
        float length = SimMath.Length(flat);
        Vector3 end = length > 1e-4f ? shot.Position + (flat / length * ShotIntoFogLength) : shot.Position;
        return shot with { Target = EntityId.None, TargetPoint = end, Hit = true };
    }

    private static BuildingView Remembered(EntityId id, RememberedBuilding memory) =>
        new(id, memory.Side, memory.Definition, memory.Position, memory.Yaw, memory.Footprint, true, null, memory.MaxHp, null, null, null, null, null);

    private static bool IsTeam(MatchFormat format, SideId? viewer, SideId owner) =>
        viewer == null || MatchFormats.AreAllies(format, viewer.Value, owner);

    private static RobotDetail DetailOf(Match match, RobotState robot, bool withRoute, SideId? viewer)
    {
        WorkerJob? worker = robot.Worker;
        CombatState? combat = robot.Combat;
        return new RobotDetail(
            worker?.State,
            worker?.CargoType ?? default,
            worker?.CargoAmount ?? 0,
            combat?.Order,
            combat?.Stop ?? CombatStop.None,
            combat?.Ammo,
            combat?.MagazineCapacity ?? 0,
            combat?.AutoRearm ?? false,
            robot.Queue.Count,
            withRoute ? RouteOf(match, robot, viewer) : null,
            ActivityOf(match, robot, viewer),
            TargetsOf(match, robot, viewer),
            match.IsRobotIdle(robot.Id),
            match.EndsWithLoopingOrder(robot.Id),
            worker?.IsOneTimeDelivery ?? false,
            worker != null && match.IsActivelyBuilding(robot.Id, worker.ConstructionSite));
    }

    /// <summary>What <paramref name="robot"/>'s Order works on, naming only what the viewer may know.</summary>
    private static OrderTargets TargetsOf(Match match, RobotState robot, SideId? viewer)
    {
        EntityId Known(EntityId id) => TryLocate(match, id, viewer, out _) ? id : EntityId.None;
        EntityId attack = EntityId.None;
        EntityId rearm = EntityId.None;
        if (robot.Combat is CombatState combat)
        {
            attack = combat.Target.IsLive ? Known(combat.Target.Id) : EntityId.None;
            rearm = Known(combat.RearmStation);
        }

        if (robot.Worker is not WorkerJob worker)
        {
            return new OrderTargets(EntityId.None, EntityId.None, EntityId.None, attack, rearm);
        }

        return new OrderTargets(
            Known(worker.Station),
            KnownDeposit(match, worker.Deposit, viewer),
            Known(worker.ConstructionSite),
            Known(worker.AttackTarget),
            rearm);
    }

    /// <summary><paramref name="id"/> when the viewer sees that Deposit or its Team found it; otherwise none.</summary>
    private static EntityId KnownDeposit(Match match, EntityId id, SideId? viewer)
    {
        if (id.IsNone || !match.TryGetDeposit(id, out _))
        {
            return EntityId.None;
        }

        FogOfWar fog = match.Fog;
        return viewer is not SideId side || !fog.Enabled || fog.IsDepositVisible(side, id) || fog.TeamOf(side).HasDiscoveredDeposit(id)
            ? id
            : EntityId.None;
    }

    /// <summary>What <paramref name="robot"/> is doing and on what, naming only what the viewer may know.</summary>
    private static RobotActivity ActivityOf(Match match, RobotState robot, SideId? viewer)
    {
        DefinitionId? Subject(EntityId id) => TryLocate(match, id, viewer, out _) ? DefinitionOf(match, id) : null;
        if (robot.Worker is WorkerJob worker)
        {
            RawResourceType? depositGood = match.TryGetDeposit(worker.Deposit, out DepositState deposit) ? deposit.Good : null;
            return worker.State switch
            {
                WorkerState.MovingToDeposit => new RobotActivity(RobotActivityKind.MovingToDeposit, null, depositGood),
                WorkerState.Gathering => new RobotActivity(RobotActivityKind.Gathering, null, depositGood),
                WorkerState.MovingToStation => worker.IsOneTimeDelivery
                    ? new RobotActivity(RobotActivityKind.DeliveringCargo, Subject(worker.Station), worker.CargoType)
                    : new RobotActivity(RobotActivityKind.ReturningCargo, Subject(worker.Station)),
                WorkerState.Unloading => new RobotActivity(RobotActivityKind.Unloading, Subject(worker.Station)),
                WorkerState.MovingToConstructionSite => new RobotActivity(RobotActivityKind.MovingToBuild, Subject(worker.ConstructionSite)),
                WorkerState.Building => new RobotActivity(RobotActivityKind.Building, Subject(worker.ConstructionSite)),
                WorkerState.Attacking => new RobotActivity(RobotActivityKind.Attacking, Subject(worker.AttackTarget)),
                _ => new RobotActivity(robot.Mover.IsMoving ? RobotActivityKind.Moving : RobotActivityKind.Idle),
            };
        }

        if (robot.Combat is CombatState combat)
        {
            return combat.Order switch
            {
                CombatOrder.Attacking => new RobotActivity(
                    RobotActivityKind.Attacking,
                    combat.Target.IsLive ? Subject(combat.Target.Id) : null),
                CombatOrder.Rearming => new RobotActivity(RobotActivityKind.Rearming),
                CombatOrder.WaitingForAmmo => new RobotActivity(RobotActivityKind.WaitingForAmmo),
                CombatOrder.Moving => new RobotActivity(RobotActivityKind.Moving),
                CombatOrder.AttackMoving => new RobotActivity(RobotActivityKind.AttackMoving),
                _ => new RobotActivity(robot.Mover.IsMoving ? RobotActivityKind.Moving : RobotActivityKind.Idle),
            };
        }

        return new RobotActivity(robot.Mover.IsMoving ? RobotActivityKind.Moving : RobotActivityKind.Idle);
    }

    private static DefinitionId? DefinitionOf(Match match, EntityId id)
    {
        if (match.TryGetRobot(id, out RobotState robot))
        {
            return robot.Definition;
        }

        return match.TryGetBuilding(id, out BuildingState building) ? building.Definition : null;
    }

    private static RouteView RouteOf(Match match, RobotState robot, SideId? viewer)
    {
        Vector3? destination = robot.Mover.IsMoving ? robot.Mover.Destination : null;
        List<RoutePoint> queued = new(robot.Queue.Count);
        foreach (QueuedOrder order in robot.Queue.Entries)
        {
            Vector3 point = TryLocate(match, order.Target, viewer, out Vector3 at) ? at : order.Point;
            queued.Add(new RoutePoint((MatchOrderKind)order.Kind, point));
        }

        return new RouteView(CurrentOf(match, robot, destination, viewer), destination, [.. robot.Mover.RemainingPath], [.. queued]);
    }

    /// <summary>The current Order's kind and point: its target, its Attack-move point, or where it walks.</summary>
    private static RoutePoint? CurrentOf(Match match, RobotState robot, Vector3? destination, SideId? viewer)
    {
        EntityId target = EntityId.None;
        MatchOrderKind kind = MatchOrderKind.Move;
        if (robot.Combat is CombatState combat)
        {
            switch (combat.Order)
            {
                case CombatOrder.AttackMoving:
                    return new RoutePoint(MatchOrderKind.AttackMove, combat.AttackMovePoint);
                case CombatOrder.Attacking:
                    target = combat.Target.IsLive ? combat.Target.Id : EntityId.None;
                    kind = MatchOrderKind.Attack;
                    break;
                case CombatOrder.Rearming:
                case CombatOrder.WaitingForAmmo:
                    target = combat.RearmStation;
                    kind = MatchOrderKind.Rearm;
                    break;
            }
        }

        if (robot.Worker is WorkerJob worker)
        {
            switch (worker.State)
            {
                case WorkerState.Attacking:
                    target = worker.AttackTarget;
                    kind = MatchOrderKind.Attack;
                    break;
                case WorkerState.MovingToConstructionSite:
                case WorkerState.Building:
                    target = worker.ConstructionSite;
                    kind = MatchOrderKind.Build;
                    break;
                case WorkerState.MovingToDeposit:
                case WorkerState.Gathering:
                case WorkerState.MovingToStation:
                case WorkerState.Unloading:
                    target = worker.Station;
                    kind = MatchOrderKind.AssignWorker;
                    break;
            }
        }

        if (TryLocate(match, target, viewer, out Vector3 point))
        {
            return new RoutePoint(kind, point);
        }

        return destination is Vector3 walking ? new RoutePoint(kind, walking) : null;
    }

    /// <summary>Where live Robot or building <paramref name="id"/> stands, when the viewer may know it.</summary>
    private static bool TryLocate(Match match, EntityId id, SideId? viewer, out Vector3 position)
    {
        position = default;
        if (id.IsNone)
        {
            return false;
        }

        if (match.TryGetRobot(id, out RobotState robot) && robot.IsAlive)
        {
            position = robot.Position;
            return viewer == null || match.Fog.IsVisibleTo(viewer.Value, id);
        }

        if (match.TryGetBuilding(id, out BuildingState building) && building.IsAlive)
        {
            position = building.Position;
            return viewer == null || match.Fog.HasDiscovered(viewer.Value, id);
        }

        return false;
    }

    /// <param name="ownGoods">False for an ally's building: it shows no amounts of that Side's Goods.</param>
    private static BuildingDetail DetailOf(Match match, BuildingState building, bool ownGoods, SideId? viewer)
    {
        FactoryView? robotFactory = null;
        if (building.RobotFactory is RobotFactoryState queue)
        {
            robotFactory = new FactoryView(
                [.. queue.Waiting],
                queue.HasActiveBuild ? queue.ActiveRobot : null,
                queue.HasActiveBuild,
                queue.Progress,
                queue.RemainingSeconds,
                queue.IsPaused,
                queue.Block,
                ownGoods ? queue.Missing : default);
        }

        FactoryView? automatic = null;
        if (building.AutomaticFactory is AutomaticFactoryState cycle)
        {
            automatic = new FactoryView(
                [],
                null,
                cycle.IsProducing,
                cycle.Progress,
                cycle.RemainingSeconds,
                cycle.IsPaused,
                cycle.Block,
                ownGoods ? cycle.Missing : default);
        }

        TurretView? turret = null;
        if (building.Turret is TurretState weapon)
        {
            // TryLocate finds only a live Robot the viewer sees, so neither its id nor its kind leaks.
            bool aiming = TryLocate(match, weapon.Target, viewer, out _);
            turret = new TurretView(
                weapon.OutOfAmmo,
                ownGoods && match.Definitions.GetBuilding(building.Definition).WeaponGood is DefinitionId good
                    ? match.Goods.Available(building.Side, new GoodsContext(building.Id, building.Position), good)
                    : null,
                aiming ? DefinitionOf(match, weapon.Target) : null,
                aiming ? weapon.Target : EntityId.None);
        }

        int builders = match.CountActiveBuilders(building.Id);
        float speed = BuildingState.ConstructionSpeedMultiplier(builders, match.Definitions.Rules);
        float secondsLeft = building.IsUnderConstruction && speed > 0f
            ? SimMath.Max(0f, building.ConstructionDuration - building.ConstructionElapsed) / speed
            : 0f;
        return new BuildingDetail(
            builders,
            secondsLeft,
            robotFactory,
            automatic,
            turret,
            building.UnderAttackRemaining);
    }
}
