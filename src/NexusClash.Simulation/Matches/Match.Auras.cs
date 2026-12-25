using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Ordinary Units that strengthen those near them (<see cref="AuraRecord"/>), how those without a weapon
/// follow an Attack-move, and attack speed by wounds.
/// </summary>
public sealed partial class Match
{
    /// <summary>How long a condition given anew each tick lasts: over the tick it is given in, but not over the next.</summary>
    private const float OneTickOfCondition = 1.5f * TickRate.TickSeconds;

    /// <summary>How much further back than needed the fighters must leave a waiting Unit before it walks on, in metres.</summary>
    private const float EscortSlack = 0.5f;

    /// <summary>How far round it a Unit looks for fighters to follow, in radii of its aura.</summary>
    private const float EscortReach = 2f;

    private void TickAuras()
    {
        foreach (UnitState source in _units)
        {
            if (!source.HasAura || !source.IsAlive || Definitions.GetUnit(source.Definition).Aura is not AuraRecord aura)
            {
                continue;
            }

            foreach (UnitState other in _units)
            {
                if (MatchFormats.AreAllies(Settings.Format, other.Side, source.Side) && IsUnitNear(source, other, aura.Radius, aura.Units))
                {
                    foreach (AuraEffect effect in aura.Effects)
                    {
                        other.Conditions.Give(new UnitCondition(effect.Kind, OneTickOfCondition, effect.Strength), source.Side);
                    }
                }
            }
        }
    }

    private static float WoundedAttackSpeedOf(UnitState unit, WeaponState weapon) =>
        1f + ((weapon.WoundedAttackSpeed - 1f) * (1f - (unit.Hp / (float)unit.MaxHp)));

    /// <summary>Makes the move Unit <paramref name="id"/> just began an Attack-move behind the fighters, if it helps any without a weapon.</summary>
    private void BeginEscort(EntityId id, Vector3 destination, float stoppingDistance)
    {
        if (_unitsById.TryGetValue(id, out UnitState? unit))
        {
            unit.Escort?.Begin(destination, stoppingDistance);
        }
    }

    private void TickEscort(UnitState unit)
    {
        if (unit.Escort is not { IsUnderWay: true } escort || Definitions.GetUnit(unit.Definition).Aura is not AuraRecord aura)
        {
            return;
        }

        float lead = LeadersDistanceTo(escort.Point, unit, aura, out bool haveArrived);
        float own = UnitMover.FlatDistance(unit.Position, escort.Point);
        if (own < lead + aura.StandBehind)
        {
            if (haveArrived)
            {
                // The fighters stand where they were sent, so its place is here behind them.
                unit.Mover.Stop(this);
                escort.End();
                return;
            }

            // It stops once: while it waits it may step aside for those held up behind it.
            if (!escort.Waits)
            {
                escort.Waits = true;
                unit.Mover.Stop(this);
            }

            return;
        }

        if (escort.Waits)
        {
            if (own < lead + aura.StandBehind + EscortSlack && !float.IsNegativeInfinity(lead))
            {
                return;
            }

            escort.Waits = false;
            if (unit.Mover.TryValidateDestination(this, escort.Point, out Vector3 sampled, out Vector3[]? path)
                && unit.Mover.TryMoveToValidated(this, sampled, path, escort.StoppingDistance))
            {
                return;
            }

            unit.Mover.Stop(this);
        }

        if (!unit.Mover.IsMoving || unit.Mover.HasReachedDestination())
        {
            escort.End();
        }
    }

    /// <summary>
    /// How far the foremost fighter that <paramref name="unit"/> helps on an Attack-move near it still has to
    /// <paramref name="point"/>. When none is under way, those that <paramref name="haveArrived"/> there count;
    /// minus infinity when there are none either.
    /// </summary>
    private float LeadersDistanceTo(Vector3 point, UnitState unit, AuraRecord aura, out bool haveArrived)
    {
        float underWay = float.PositiveInfinity;
        float arrived = float.PositiveInfinity;
        foreach (UnitState other in _units)
        {
            if (other.Side != unit.Side || other.Weapon is not WeaponState weapon || !other.PicksTargets || !IsUnitNear(unit, other, aura.Radius * EscortReach, aura.Units))
            {
                continue;
            }

            float distance = UnitMover.FlatDistance(other.Position, point);
            if (weapon.Order == CombatOrder.AttackMoving)
            {
                underWay = SimMath.Min(underWay, distance);
            }
            else if (distance <= aura.Radius && !other.Mover.IsMoving)
            {
                arrived = SimMath.Min(arrived, distance);
            }
        }

        haveArrived = float.IsPositiveInfinity(underWay) && !float.IsPositiveInfinity(arrived);
        float lead = haveArrived ? arrived : underWay;
        return float.IsPositiveInfinity(lead) ? float.NegativeInfinity : lead;
    }
}
