using System.Numerics;
using NexusClash.Simulation.Combat;

namespace NexusClash.Simulation.Matches;

/// <summary>Something that happened in a tick, for views to play: the tick, where it happened and whose it was.</summary>
public abstract record TickEvent(long Tick, SideId Side, Vector3 Position);

/// <summary>
/// <paramref name="Shooter"/> (a Combat robot or Turret of <paramref name="Side"/>) fired from its
/// muzzle at <paramref name="Position"/> at <paramref name="Target"/>, aiming at
/// <paramref name="TargetPoint"/>; <paramref name="Hit"/> is false for an uphill miss.
/// </summary>
public sealed record ShotFired(long Tick, SideId Side, Vector3 Position, EntityId Shooter, EntityId Target, Vector3 TargetPoint, bool Hit)
    : TickEvent(Tick, Side, Position);

/// <summary><paramref name="Target"/> of <paramref name="Side"/> took <paramref name="Amount"/> damage from <paramref name="Source"/>, leaving <paramref name="HpAfter"/>.</summary>
public sealed record EntityDamaged(long Tick, SideId Side, Vector3 Position, EntityId Target, EntityId Source, int Amount, int HpAfter)
    : TickEvent(Tick, Side, Position);

/// <summary>A dead Robot or building of <paramref name="Side"/> left the match at the tick's removal point.</summary>
public sealed record EntityDestroyed(long Tick, SideId Side, Vector3 Position, EntityId Entity)
    : TickEvent(Tick, Side, Position);

/// <summary>Combat robot <paramref name="Robot"/> stopped its Order and waits for a new one, for <paramref name="Reason"/>.</summary>
public sealed record CombatStopped(long Tick, SideId Side, Vector3 Position, EntityId Robot, CombatStop Reason)
    : TickEvent(Tick, Side, Position);
