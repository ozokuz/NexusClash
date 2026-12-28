using System;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>Units that stand still at an HQ recover, unless they are hungry.</summary>
public sealed partial class Match
{
    /// <summary>True when Unit <paramref name="unit"/> stands within heal range of a finished HQ of its Side, or for a Hero of its own Hero building.</summary>
    private bool IsWithinHealRange(UnitState unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (!unit.IsAlive)
        {
            return false;
        }

        float range = Definitions.Rules.UnitHqHealRange;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == unit.Side && building.IsOperational && (IsHq(building) || (unit.Hero != null && IsHeroHomeOf(building, unit)))
                && DistanceToEdge(building, unit.Position) <= range + 0.001f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when the Unit is standing still with nothing to do, so it recovers at an HQ.</summary>
    private bool IsStandingIdle(UnitState unit)
    {
        return unit.IsAlive
            && !unit.Mover.IsMoving
            && !unit.IsWorking
            && !HasStakeErrand(unit.Id)
            && !HasClearErrand(unit.Id)
            && !IsRacing(unit.Id)
            && !IsAtMapEvent(unit.Id)
            && !IsAtGlade(unit.Id)
            && unit.Hero is not ({ IsWall: true } or { IsStripping: true })
            && unit.Escort is not { IsUnderWay: true }
            && !(unit.Weapon is WeaponState weapon && (weapon.Order != CombatOrder.Idle || IsAutoFiring(unit, weapon)));
    }

    private void TickHqHealing(UnitState unit, bool matchEnded)
    {
        const float seconds = TickRate.TickSeconds;
        if (matchEnded || IsStormOn)
        {
            return;
        }

        MatchRulesRecord rules = Definitions.Rules;
        float eligible = unit.AdvanceRecoveryTimer(seconds, rules.RecoveryDelaySeconds);
        bool idle = IsStandingIdle(unit);
        bool inRange = idle && unit.IsDamaged && !IsOutOfMeals(unit) && IsWithinHealRange(unit);
        if (!unit.IsDamaged || eligible <= 0f || rules.UnitHqHealPerSecond <= 0f || !idle || !inRange)
        {
            if (!unit.IsDamaged || !idle || !inRange)
            {
                unit.ClearHealRemainder();
            }

            return;
        }

        unit.ApplyFractionalHealing(rules.UnitHqHealPerSecond * eligible);
    }
}
