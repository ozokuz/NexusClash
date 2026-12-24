using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Views;

/// <summary>A live Robot the viewer sees now. <see cref="Detail"/> is null for another Team's Robot.</summary>
public sealed record RobotView(
    EntityId Id,
    SideId Side,
    DefinitionId Definition,
    Vector3 Position,
    float Yaw,
    int Hp,
    int MaxHp,
    bool IsMoving,
    RobotDetail? Detail);

/// <summary>
/// What only the Robot's Team (or a spectator) knows: its Order state, cargo, Magazine and, for the
/// viewer's own Side, where its Orders lead.
/// </summary>
/// <param name="Gathering">Where it is in its gathering Order; null when it can't gather.</param>
/// <param name="Cargo">The Raw resource it carries, or carried last; null before its first cargo.</param>
/// <param name="CargoAmount">How much it carries.</param>
/// <param name="Building">Where it is in its Build Order; null when it can't build.</param>
/// <param name="CombatOrder">Its weapon's Order; null when it can't attack.</param>
/// <param name="Stop">Why its weapon last stopped.</param>
/// <param name="Ammo">What its Magazine holds; null without one.</param>
/// <param name="MagazineCapacity">Its Magazine's size; 0 without one.</param>
/// <param name="AutoRearm">Its Auto-rearm setting; false without a Magazine.</param>
/// <param name="QueuedOrders">How many Orders wait in its queue.</param>
/// <param name="Activity">What it is doing now, for the UI to put into words.</param>
/// <param name="Route">Where its Orders lead; null unless it is the viewer's own Side's (or a spectator's view).</param>
/// <param name="Targets">What its Order works on, by id, naming only what the viewer may know.</param>
/// <param name="IsIdle">True when it is Idle: no Order, an empty queue, not firing by itself and not recovering at an HQ.</param>
/// <param name="EndsWithLoopingOrder">True when its last Order never ends by itself (Assign to Station), so nothing can be queued after it.</param>
/// <param name="IsOneTimeDelivery">True while it delivers its cargo once instead of working a Station.</param>
/// <param name="IsBuildingInReach">True while it stands in reach of its Construction site and builds it.</param>
public sealed record RobotDetail(
    GatheringPhase? Gathering,
    DefinitionId? Cargo,
    int CargoAmount,
    BuilderPhase? Building,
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
    bool IsBuildingInReach)
{
    /// <summary>True when it has a Magazine to Rearm.</summary>
    public bool HasMagazine => MagazineCapacity > 0;
}

/// <summary>
/// What a Robot's Order works on, by id, so a view can find the views of them: its Station,
/// Deposit and Construction site, the Robot or building it attacks, and the building it Rearms
/// at. An id the viewer may not know (a Robot it does not see now, a building or Deposit its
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
public readonly record struct RobotActivity(RobotActivityKind Kind, DefinitionId? Subject = null, DefinitionId? Good = null);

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
