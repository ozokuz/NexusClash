using System;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>When the Bot's Hero drums and where it goes meanwhile, when it drives enemies off, and when it calls the fighters.</summary>
internal sealed partial class BotHeroDirector
{
    /// <summary>
    /// The own Units that hear <paramref name="beat"/> and are attacking, a building too. With enough of them the drum gives more than the
    /// Hero's own weapon.
    /// </summary>
    private static int CountStriking(BotWorld w, UnitState unit, DrumBeat beat)
    {
        int count = 0;
        foreach (UnitState other in w.Units)
        {
            count += IsNear(unit, other, beat.Radius) && beat.Units.Contains(other.Definition) && other.Weapon is { ShotCooldown: > 0f } ? 1 : 0;
        }

        return count;
    }

    /// <summary>Ends the drumming once too few attack near the Hero, so that it fights itself again.</summary>
    private static void TryStopDrum(BotWorld w, UnitState unit, HeroState hero, HeroRecord record)
    {
        if (hero.IsDrumming && unit.CanAct && !unit.Conditions.IsSilenced && record.EffectOf<DrumBeat>() is DrumBeat beat
            && CountStriking(w, unit, beat) < w.Tuning.HeroUnitsToHelp && record.SlotOf<DrumBeat>() is AbilitySlot slot)
        {
            Cast(w, unit, slot);
        }
    }

    /// <summary>A Hero that drums can't attack: it keeps to the middle of its wave, or goes to those who defend the HQ.</summary>
    private static void WalkWithDrum(BotWorld w, UnitState unit, BotCombatDirector combat)
    {
        Vector3? goal = combat.WaveCenter ?? w.Unit(combat.HqThreat)?.Position;
        if (goal is Vector3 point)
        {
            WalkTo(w, unit, point, w.Tuning.HeroFollowStoppingDistance);
        }
    }

    /// <summary>
    /// True when <paramref name="affect"/> throws enemies back and that helps: an enemy Hero is in reach, whose abilities it silences, or a
    /// cluster that fights hand to hand. Those that shoot would only gain from the distance.
    /// </summary>
    private bool IsWorthDrivingOff(BotWorld w, UnitState unit, AffectUnits affect)
    {
        if (affect.Affected != AffectedUnits.Enemies || affect.PushMetres <= 0f)
        {
            return false;
        }

        int close = 0;
        foreach (UnitState enemy in _enemies)
        {
            if (IsNear(unit, enemy, affect.Radius))
            {
                if (enemy.Hero != null)
                {
                    return true;
                }

                close += enemy.Weapon is { IsRanged: false } ? 1 : 0;
            }
        }

        return close >= w.Tuning.HeroClusterSize;
    }

    /// <summary>On its way home, throws back whoever is on the Hero's heels.</summary>
    private void TryDriveOff(BotWorld w, UnitState unit, HeroState hero, HeroRecord record)
    {
        if (!unit.CanAct || unit.Conditions.IsSilenced || unit.SecondsSinceLastDamage > w.Tuning.HeroUnderFireSeconds)
        {
            return;
        }

        foreach (AbilitySlot slot in Enum.GetValues<AbilitySlot>())
        {
            if (record.AbilityIn(slot) is { Effect: AffectUnits { Affected: AffectedUnits.Enemies, PushMetres: > 0f } affect } && hero.CooldownOf(slot) <= 0f
                && CountEnemiesNear(unit.Position, affect.Radius) > 0)
            {
                Cast(w, unit, slot);
            }
        }
    }

    /// <summary>
    /// True when enough fighters are needed where the Hero is and are far from it: all of them while it defends the HQ, and in a wave's
    /// fight those that lag behind, unless that would strip the HQ of more than it brings.
    /// </summary>
    private bool ShouldCallFighters(BotWorld w, UnitState unit, BotCombatDirector combat)
    {
        bool defends = !combat.HqThreat.IsNone && BotWorld.HorizontalDistance(unit.Position, w.RequiredHq.Position) <= w.Tuning.HqDefenseRadius;
        if (!defends && (combat.WaveCenter == null || !IsEngaged(w, unit)))
        {
            return false;
        }

        int far = 0;
        int atHome = 0;
        foreach (UnitState other in w.Units)
        {
            if (!other.IsAlive || !w.IsFighter(other) || IsNear(unit, other, w.Tuning.HeroEngageRadius))
            {
                continue;
            }

            bool isNeeded = defends || combat.IsInAttackGroup(other.Id);
            far += isNeeded ? 1 : 0;
            atHome += isNeeded ? 0 : 1;
        }

        return far >= w.Tuning.HeroUnitsToHelp && far > atHome;
    }
}
