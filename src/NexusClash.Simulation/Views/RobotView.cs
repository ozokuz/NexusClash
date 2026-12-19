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
    bool IsWorker,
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
/// <param name="WorkerState">A Worker's state; null for a Combat robot.</param>
/// <param name="Cargo">The Raw resource a Worker carries; Amount 0 when it carries nothing.</param>
/// <param name="CargoAmount">How much a Worker carries.</param>
/// <param name="CombatOrder">A Combat robot's Order; null for a Worker.</param>
/// <param name="Stop">Why a Combat robot last stopped.</param>
/// <param name="Ammo">A Combat robot's Ammo in its Magazine; null for a Worker.</param>
/// <param name="MagazineCapacity">A Combat robot's Magazine size; 0 for a Worker.</param>
/// <param name="AutoRearm">A Combat robot's Auto-rearm setting.</param>
/// <param name="QueuedOrders">How many Orders wait in its queue.</param>
/// <param name="Route">Where its Orders lead; null unless it is the viewer's own Side's (or a spectator's view).</param>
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
    RouteView? Route);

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
