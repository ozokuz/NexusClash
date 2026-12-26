using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Moves the fighters without a weapon, who strengthen those near them, and waves that hold ground for an Oath.</summary>
internal sealed partial class BotCombatDirector
{
    /// <summary>Sends the ones at home along with a wave that goes. They don't count for its strength: they can't fight alone.</summary>
    private void AddHelpers(BotWorld w)
    {
        foreach (UnitState unit in w.Units)
        {
            if (unit.IsAlive && unit.Weapon == null && w.IsFighter(unit) && !_attackGroup.Contains(unit.Id))
            {
                _attackGroup.Add(unit.Id);
            }
        }
    }

    /// <summary>Those at home wait where the others do, and close behind them while they fight off <paramref name="hqThreat"/>.</summary>
    private void DriveHomeHelpers(BotWorld w, EntityId hqThreat, Vector3 hqRallyPoint, float tolerance)
    {
        _groupMoveBuffer.Clear();
        foreach (UnitState unit in w.Units)
        {
            if (!unit.IsAlive || unit.Weapon != null || !w.IsFighter(unit) || _attackGroup.Contains(unit.Id))
            {
                continue;
            }

            if (!hqThreat.IsNone && NearestArmedAtHome(w, unit) is UnitState fighter)
            {
                float reach = w.Match.Definitions.GetUnit(unit.Definition).Aura?.StandBehind ?? 0f;
                if (BotWorld.HorizontalDistance(unit.Position, fighter.Position) > reach + 1f)
                {
                    w.Move(unit.Id, fighter.Position, reach);
                }
            }
            else if (!unit.Mover.IsMoving && BotWorld.HorizontalDistance(unit.Position, hqRallyPoint) > tolerance)
            {
                _groupMoveBuffer.Add(unit.Id);
            }
        }

        if (_groupMoveBuffer.Count > 0)
        {
            w.Move(_groupMoveBuffer, hqRallyPoint, 1.5f);
        }
    }

    private UnitState? NearestArmedAtHome(BotWorld w, UnitState unit)
    {
        UnitState? nearest = null;
        float best = float.MaxValue;
        foreach (UnitState other in w.Units)
        {
            float sqr = BotWorld.HorizontalSqrDistance(unit.Position, other.Position);
            if (other.IsAlive && other.Weapon != null && w.IsFighter(other) && !_attackGroup.Contains(other.Id) && sqr < best)
            {
                nearest = other;
                best = sqr;
            }
        }

        return nearest;
    }

    /// <summary>True when a Unit of the wave without a weapon neither heads for <paramref name="destination"/> nor stands there.</summary>
    private static bool NeedsSending(UnitState unit, Vector3 destination, float tolerance) =>
        BotWorld.HorizontalDistance(unit.Escort is { IsUnderWay: true } escort ? escort.Point : unit.Position, destination) > tolerance;

    /// <summary>Sends the wave to <paramref name="ground"/> to stand and fight whoever comes, and nobody after an enemy further on.</summary>
    private void HoldGround(BotWorld w, Vector3 ground)
    {
        NoteWave((EntityId.None, ground, ComputeActiveGroupCentroid(w)));
        float tolerance = w.Tuning.WaveRetargetDistance;
        _groupMoveBuffer.Clear();
        foreach (EntityId id in _attackGroup)
        {
            if (w.Unit(id) is not { IsAlive: true } unit)
            {
                continue;
            }

            bool needsSending = unit.Weapon is not WeaponState weapon
                ? NeedsSending(unit, ground, tolerance)
                : weapon.CanStrike && !BotWorld.IsRearming(weapon)
                    && BotWorld.HorizontalDistance(weapon.Order == CombatOrder.AttackMoving ? weapon.AttackMovePoint : unit.Position, ground) > tolerance;
            if (needsSending)
            {
                _groupMoveBuffer.Add(id);
            }
        }

        if (_groupMoveBuffer.Count > 0)
        {
            w.AttackMove(_groupMoveBuffer, ground, w.Tuning.WaveStoppingDistance);
        }
    }
}
