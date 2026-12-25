using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>The Heroes among the definitions: their abilities by id, and the checks on Heroes and Hero buildings.</summary>
public sealed partial class MatchDefinitions
{
    private static readonly int _abilitySlots = Enum.GetValues<AbilitySlot>().Length;

    private readonly Dictionary<DefinitionId, AbilityRecord> _abilitiesById;

    public AbilityRecord GetAbility(DefinitionId id) => Get(_abilitiesById, id, "ability");

    private static Dictionary<DefinitionId, AbilityRecord> IndexAbilities(ValueList<UnitRecord> units)
    {
        ValueList<AbilityRecord> abilities = [.. units.SelectMany(unit => unit.Hero?.Abilities ?? [])];
        return IndexById(abilities, ability => ability.Id, "ability");
    }

    private void AddGoodsOfHeroHome(HashSet<DefinitionId> used, BuildingRecord building)
    {
        if (building.HeroHome is not HeroHomeRecord home)
        {
            return;
        }

        AddGoods(used, home.ReviveCost);
        if (GetUnit(home.Hero).Hero?.EffectOf<PiercingLine>() is PiercingLine line)
        {
            used.Add(line.Good);
        }
    }

    /// <summary>A Hero fills every ability slot, Passive abilities in the two passive ones alone, and can do what no Magazine stands behind.</summary>
    private void ValidateHero(UnitRecord unit)
    {
        if (unit.Hero is not HeroRecord hero)
        {
            return;
        }

        string owner = $"Hero \"{unit.Id}\"";
        if (hero.Abilities.Count != _abilitySlots)
        {
            throw new ArgumentException($"{owner} has {hero.Abilities.Count} abilities, not {_abilitySlots}.");
        }

        if (unit.Weapon?.Magazine != null)
        {
            throw new ArgumentException($"{owner} has a Magazine.");
        }

        for (int i = 0; i < _abilitySlots; i++)
        {
            AbilityRecord ability = hero.Abilities[i];
            bool passiveSlot = (AbilitySlot)i is AbilitySlot.CombatPassive or AbilitySlot.SupportPassive;
            if (passiveSlot != (ability.Kind == AbilityKind.Passive))
            {
                throw new ArgumentException($"{owner} has the {ability.Kind} ability \"{ability.Id}\" in the {(AbilitySlot)i} slot.");
            }

            RequireEffectIds(ability.Effect, $"ability \"{ability.Id}\"");
        }
    }

    private void RequireEffectIds(AbilityEffect effect, string owner)
    {
        IEnumerable<DefinitionId> units = effect switch
        {
            WoundedDamageAura aura => aura.Units,
            OverclockBurst burst => burst.Units,
            SalvageAura aura => aura.Units,
            BlockShots block => block.Units,
            TemporaryJob job => [job.From, job.To],
            FreeShotAura aura => aura.Units,
            _ => [],
        };
        foreach (DefinitionId unit in units)
        {
            RequireUnit(unit, owner);
        }

        IEnumerable<DefinitionId> buildings = effect switch
        {
            WorkSpeedAura aura => aura.Buildings,
            DeployBuilding deploy => [deploy.Building],
            _ => [],
        };
        foreach (DefinitionId building in buildings)
        {
            RequireBuilding(building, owner);
        }

        if (effect is PiercingLine line)
        {
            RequireGood(line.Good, owner);
        }
    }

    private void ValidateHeroHome(BuildingRecord building)
    {
        if (building.HeroHome is not HeroHomeRecord home)
        {
            return;
        }

        string owner = $"building \"{building.Id}\"";
        RequireUnit(home.Hero, owner);
        RequireGoods(home.ReviveCost, owner);
        if (GetUnit(home.Hero).Hero == null)
        {
            throw new ArgumentException($"{owner} is home to \"{home.Hero}\", which is no Hero.");
        }

        if (building.Places != 1 || building.Crew != null || building.Retrains.Count > 0)
        {
            throw new ArgumentException($"{owner} needs one place, for its Hero alone.");
        }
    }
}
