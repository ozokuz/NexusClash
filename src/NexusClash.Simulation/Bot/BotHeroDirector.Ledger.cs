using System;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Where the Bot's Hero lays traps, when it collects taxes, and how much of its Side's Goods it spends on armour.</summary>
internal sealed partial class BotHeroDirector
{
    /// <summary>
    /// Under the nearest enemy that fights, or as far towards it as the Hero can lay a trap: it comes on, or stands and fights
    /// until the trap is ready. Null with none near, or where a trap of the Side's lies already.
    /// </summary>
    private Vector3? TrapSpot(BotWorld w, UnitState unit, AbilityRecord ability, LayTrap trap)
    {
        UnitState? nearest = null;
        float best = w.Tuning.HeroEngageRadius;
        foreach (UnitState enemy in _enemies)
        {
            if (BotWorld.HorizontalDistance(enemy.Position, unit.Position) is float distance && distance <= best && (nearest == null || distance < best))
            {
                (nearest, best) = (enemy, distance);
            }
        }

        if (nearest == null)
        {
            return null;
        }

        // A little short of its reach, which float drift could carry it past.
        float reach = ability.CastRange - 0.1f;
        Vector3 spot = best <= reach ? nearest.Position : unit.Position + ((nearest.Position - unit.Position) * (reach / best));
        return HasTrapAt(w, ability.Id, spot, trap.Radius) ? null : spot;
    }

    /// <summary>True in peace, once enough finished buildings pay: until then the cast waits for more of them.</summary>
    private bool IsWorthTaxing(BotWorld w, UnitState unit)
    {
        int taxed = 0;
        foreach (BuildingState building in w.Buildings)
        {
            taxed += building.IsOperational ? 1 : 0;
        }

        return taxed >= w.Tuning.HeroBuildingsToTax && !IsEngaged(w, unit);
    }

    private static bool HasTrapAt(BotWorld w, DefinitionId ability, Vector3 spot, float radius)
    {
        foreach (AbilityArea area in w.Match.AbilityAreas)
        {
            if (area.Side == w.Side && area.Ability == ability && BotWorld.HorizontalDistance(area.Position, spot) <= radius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>On its way home under fire, the Hero leaves a trap where it stands for who follows it.</summary>
    private void TryTrapPursuers(BotWorld w, UnitState unit, HeroState hero, HeroRecord record)
    {
        if (!unit.CanAct || unit.Conditions.IsSilenced || unit.SecondsSinceLastDamage > w.Tuning.HeroUnderFireSeconds || CountEnemiesNear(unit.Position, w.Tuning.HeroEngageRadius) == 0)
        {
            return;
        }

        foreach (AbilitySlot slot in Enum.GetValues<AbilitySlot>())
        {
            if (record.AbilityIn(slot) is { Effect: LayTrap trap } ability && hero.CooldownOf(slot) <= 0f && !HasTrapAt(w, ability.Id, unit.Position, trap.Radius))
            {
                Cast(w, unit, slot, unit.Position);
            }
        }
    }

    /// <summary>
    /// How much of the Side's Goods the Hero spends on armour, by its number: the least that gives each Unit all it can have, else the most.
    /// Outside a last stand it gives up no more than one level of the Hoard for it. Null while too few Units near it fight or none was
    /// hit lately, and when the armour wouldn't even take one hit.
    /// </summary>
    private int? ArmourChoice(BotWorld w, UnitState unit, AbilityRecord ability, SpendForArmour spend, BotCombatDirector combat)
    {
        if (!IsEngaged(w, unit))
        {
            return null;
        }

        int near = spend.Units.Contains(unit.Definition) ? 1 : 0;
        int fighters = 0;
        bool isHit = unit.SecondsSinceLastDamage <= w.Tuning.HeroUnderFireSeconds;
        foreach (UnitState other in w.Units)
        {
            if (IsNear(unit, other, spend.Radius) && spend.Units.Contains(other.Definition))
            {
                near++;
                fighters += w.IsFighter(other) ? 1 : 0;
                isHit |= other.SecondsSinceLastDamage <= w.Tuning.HeroUnderFireSeconds;
            }
        }

        if (fighters < w.Tuning.HeroUnitsToHelp || !isHit)
        {
            return null;
        }

        bool isLastStand = combat.IsLastPush || combat.IsAllIn || !combat.HqThreat.IsNone;
        int hoard = w.Match.HoardOf(w.Side);
        int worthIt = HardestHit(w, unit);
        int? choice = null;
        int most = 0;
        for (int i = 0; i < ability.Choices.Count; i++)
        {
            int spent = HoardRecord.WeightOf(SpendForArmour.CostOf(w.Stockpile, ability.Choices[i]), w.Match.Definitions.Goods);
            int armour = spend.ArmourEach(spent, near);
            bool isTooDear = !isLastStand && w.Roster.Faction.Hoard is HoardRecord rule && rule.LevelOf(hoard) - rule.LevelOf(hoard - spent) > 1;
            if (armour >= worthIt && armour > most && !isTooDear)
            {
                (choice, most) = (i + 1, armour);
            }
        }

        return choice;
    }

    /// <summary>The most one hit of an enemy near the Hero takes, 1 at least.</summary>
    private int HardestHit(BotWorld w, UnitState unit)
    {
        int hardest = 1;
        foreach (UnitState enemy in _enemies)
        {
            if (IsNear(unit, enemy, w.Tuning.HeroEngageRadius))
            {
                hardest = SimMath.Max(hardest, enemy.Weapon?.DamagePerShot ?? 0);
            }
        }

        return hardest;
    }
}
