using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Views;

/// <summary>A live Robot the viewer sees now. <see cref="Detail"/> is null for another Team's Robot.</summary>
/// <param name="TeleportedAtTick">
/// The tick it was last put somewhere outright (0 if never): the teleport flag. A view that last drew it
/// before that tick draws it in its new place at once instead of sliding it there.
/// </param>
public sealed record RobotView(
    EntityId Id,
    SideId Side,
    DefinitionId Definition,
    bool IsWorker,
    Vector3 Position,
    float Yaw,
    int Hp,
    int MaxHp,
    bool IsMoving,
    RobotDetail? Detail,
    long TeleportedAtTick = 0);

/// <summary>
/// What only the Robot's Team (or a spectator) knows: its Order state, cargo, Magazine and, for the
/// viewer's own Side, where its Orders lead.
/// </summary>
/// <param name="WorkerState">A Worker's state; null for a Combat robot.</param>
/// <param name="Cargo">The Raw resource a Worker carries; Amount 0 when it carries nothing.</param>
/// <param name="CargoAmount">How much a Worker carries.</param>
/// <param name="CombatOrder">A Combat robot's Order; null for a Worker.</param>
/// <param name="Stop">Why a Combat robot last stopped.</param>
/// <param name="Ammo">A Combat robot's Ammo in its Magazine; null for a Worker.</param>
/// <param name="MagazineCapacity">A Combat robot's Magazine size; 0 for a Worker.</param>
/// <param name="AutoRearm">A Combat robot's Auto-rearm setting.</param>
/// <param name="QueuedOrders">How many Orders wait in its queue.</param>
/// <param name="Activity">What it is doing now, for the UI to put into words.</param>
/// <param name="Route">Where its Orders lead; null unless it is the viewer's own Side's (or a spectator's view).</param>
/// <param name="Targets">What its Order works on, by id, naming only what the viewer may know.</param>
/// <param name="IsIdle">True when it is Idle: no Order, an empty queue, not firing by itself and not recovering at an HQ.</param>
/// <param name="EndsWithLoopingOrder">True when its last Order never ends by itself (Assign to Station), so nothing can be queued after it.</param>
/// <param name="IsOneTimeDelivery">True while a Worker delivers its cargo once instead of working a Station.</param>
/// <param name="IsBuildingInReach">True while a Worker stands in reach of its Construction site and builds it.</param>
public sealed record RobotDetail(
    WorkerState? WorkerState,
    RawResourceType Cargo,
    int CargoAmount,
    CombatOrder? CombatOrder,
    CombatStop Stop,
    int? Ammo,
    int MagazineCapacity,
    bool AutoRearm,
    int QueuedOrders,
    RouteView? Route,
    RobotActivity Activity,
    OrderTargets Targets,
    bool IsIdle,
    bool EndsWithLoopingOrder,
    bool IsOneTimeDelivery,
    bool IsBuildingInReach);

/// <summary>
/// What a Robot's Order works on, by id, so a view can find the views of them: a Worker's Station,
/// Deposit and Construction site, the Robot or building it attacks, and a Combat robot's Munitions
/// Factory. An id the viewer may not know (a Robot it does not see now, a building or Deposit its
/// Team never found) is <see cref="EntityId.None"/>.
/// </summary>
public readonly record struct OrderTargets(
    EntityId Station,
    EntityId Deposit,
    EntityId ConstructionSite,
    EntityId Attack,
    EntityId RearmStation);

/// <summary>What a Robot is doing, as the HUD names it.</summary>
public enum RobotActivityKind
{
    Idle = 0,
    Moving = 1,
    AttackMoving = 2,
    MovingToDeposit = 3,
    Gathering = 4,
    ReturningCargo = 5,
    DeliveringCargo = 6,
    Unloading = 7,
    MovingToBuild = 8,
    Building = 9,
    Attacking = 10,
    Rearming = 11,
    WaitingForAmmo = 12,
}

/// <summary>
/// A Robot's activity with what it works on: <see cref="Subject"/> is the Definition of the building
/// or Robot it heads for, builds, unloads at or attacks (null when none or hidden from the viewer);
/// <see cref="Good"/> the Raw resource of the Deposit it gathers from or the cargo it delivers.
/// </summary>
public readonly record struct RobotActivity(RobotActivityKind Kind, DefinitionId? Subject = null, RawResourceType? Good = null);

/// <summary>One point on a Robot's route: the kind of Order and where it leads.</summary>
public readonly record struct RoutePoint(MatchOrderKind Kind, Vector3 Point);

/// <summary>
/// Where a Robot's Orders lead: its current Order's point, where it walks now (with the waypoints
/// left on its navigation path), and each queued Order's point.
/// </summary>
public sealed record RouteView(RoutePoint? Current, Vector3? Destination, ValueList<Vector3> Path, ValueList<RoutePoint> Queued)
{
    public bool IsEmpty => Current == null && Destination == null && Queued.Count == 0;
}
