using System;
using System.Collections.Generic;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what the definitions say about Oaths, auras and attack speed by wounds.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateOaths(FactionRecord faction)
    {
        if (faction.Oaths is not OathsRecord rule)
        {
            return;
        }

        string owner = $"the Oaths of Faction \"{faction.Id}\"";
        RequireGood(rule.Good, owner);
        RequireBuilding(rule.SwornAt, owner);
        if (!faction.CanPlace(rule.SwornAt))
        {
            throw new ArgumentException($"{owner} are sworn at \"{rule.SwornAt}\", which its Sides can't place.");
        }

        if (rule.Oaths.Count == 0 || rule.Offers <= 0 || !(rule.SecondsBetween >= 0f) || !(rule.BrokenDamageFactor >= 0f) || !(rule.BrokenSeconds >= 0f))
        {
            throw new ArgumentException($"{owner} offer nothing, or have a negative time or factor.");
        }

        HashSet<DefinitionId> known = [];
        foreach (OathRecord oath in rule.Oaths)
        {
            bool holds = oath.Task == OathTask.HoldGround;
            if (!known.Add(oath.Id) || oath.Count <= 0 || oath.Reward < 0 || !(oath.Seconds > 0f)
                || (holds && !(oath.HoldSeconds > 0f && oath.HoldSeconds <= oath.Seconds)))
            {
                throw new ArgumentException($"{owner} list \"{oath.Id}\" twice, or it can't be kept in its time.");
            }
        }
    }

    private void ValidateAura(UnitRecord unit)
    {
        string owner = $"Unit \"{unit.Id}\"";
        if (unit.Weapon is { WoundedAttackSpeed: not >= 1f })
        {
            throw new ArgumentException($"{owner} attacks slower when it is hurt.");
        }

        if (unit.Aura is not AuraRecord aura)
        {
            return;
        }

        if (!(aura.Radius > 0f) || aura.Units.Count == 0 || aura.Effects.Count == 0 || !(aura.StandBehind >= 0f && aura.StandBehind <= aura.Radius))
        {
            throw new ArgumentException($"{owner} has an aura that reaches or changes nobody, or stands further back than it reaches.");
        }

        if (!(aura.EscortSlack >= 0f) || (unit.Weapon == null && !(aura.EscortReach >= 1f)))
        {
            throw new ArgumentException($"{owner} would not follow the Units its aura helps.");
        }

        foreach (DefinitionId other in aura.Units)
        {
            RequireUnit(other, owner);
        }

        foreach (AuraEffect effect in aura.Effects)
        {
            if (!(effect.Strength > 0f) || !float.IsFinite(effect.Strength)
                || effect.Kind is not (UnitConditionKind.MoveSpeed or UnitConditionKind.AttackSpeed or UnitConditionKind.DamageDealt or UnitConditionKind.DamageTaken))
            {
                throw new ArgumentException($"{owner} has an aura that changes {effect.Kind} by {effect.Strength}.");
            }
        }
    }
}
