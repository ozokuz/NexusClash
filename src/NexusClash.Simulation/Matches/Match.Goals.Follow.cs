using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The goal <see cref="NeutralGoalKind.Follow"/>: it goes to the nearest thing that was taken from it, strikes whoever carries it or the building it lies at, and takes it back. When there is nothing left it goes to its post.
/// </summary>
public sealed partial class Match
{
    private void TickFollow(UnitState unit, NeutralState state)
    {
        if (LostBy(unit) is not GladeBurden lost)
        {
            unit.Weapon?.ClearOrder();
            WalkTo(unit, state, state.Post);
            return;
        }

        EntityId holder = lost.IsHeld ? lost.Carrier : lost.IsThere ? lost.To : EntityId.None;
        if (holder.IsNone || unit.Weapon is not WeaponState weapon)
        {
            unit.Weapon?.ClearOrder();
            if (WalkTo(unit, state, lost.Position) != GoalWalk.Walking && UnitMover.FlatDistance(unit.Position, lost.Position) <= ArrivalDistance + unit.CollisionRadius + 1f)
            {
                _burdens.RemoveAll(burden => burden.Id == lost.Id);
            }

            return;
        }

        if (weapon is { Order: CombatOrder.Attacking } && weapon.Target.Id == holder)
        {
            if (lost.IsThere && !unit.Mover.IsMoving)
            {
                state.PauseLeft += TickRate.TickSeconds;
                if (state.PauseLeft >= state.Goal.StaySeconds)
                {
                    // It has it back now.
                    state.PauseLeft = 0f;
                    weapon.ClearOrder();
                    _burdens.RemoveAll(burden => burden.Id == lost.Id);
                }
            }

            return;
        }

        if (state.ScanCooldown > 0f)
        {
            return;
        }

        state.ScanCooldown = AttackRepathSecondsOf(weapon);
        state.PauseLeft = 0f;
        if (Attack(unit, weapon, holder, matchEnded: false) != CombatOrderRejection.None)
        {
            WalkTo(unit, state, lost.Position);
        }
    }

    /// <summary>The nearest thing out of the Glade of <paramref name="creature"/> that isn't there any more; null when nothing is missing.</summary>
    private GladeBurden? LostBy(UnitState creature)
    {
        int index = _creatures.FindIndex(each => each.Unit == creature.Id);
        if (index < 0 || FindGlade(_creatures[index].Glade) is not GladeState glade)
        {
            return null;
        }

        GladeBurden? nearest = null;
        float best = float.MaxValue;
        foreach (GladeBurden burden in _burdens)
        {
            float away = Vector3.DistanceSquared(burden.Position, creature.Position);
            if (burden.Glade == glade.Id && away < best && !glade.Screen.IsInsideAt(burden.Position))
            {
                (nearest, best) = (burden, away);
            }
        }

        return nearest;
    }
}
