using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Definitions;

/// <summary>The Heroes among the definitions: their abilities by id, and the checks on Heroes and Hero buildings.</summary>
public sealed partial class MatchDefinitions
{
    private const AbilityTargetLimits BuildingLimits = AbilityTargetLimits.NoHqs | AbilityTargetLimits.OnlySites | AbilityTargetLimits.OnlyGoodsFactories
        | AbilityTargetLimits.OnlyFinished;

    private static readonly int _abilitySlots = Enum.GetValues<AbilitySlot>().Length;

    private readonly Dictionary<DefinitionId, AbilityRecord> _abilitiesById;

    public AbilityRecord GetAbility(DefinitionId id) => Get(_abilitiesById, id, "ability");

    /// <summary>True when <paramref name="unit"/> is the Hero of <paramref name="home"/>, in its own body or on foot (<see cref="LeaveBody"/>).</summary>
    public bool IsHomeOf(HeroHomeRecord? home, DefinitionId unit) =>
        home != null && (home.Hero == unit || GetUnit(home.Hero).Hero?.EffectOf<LeaveBody>()?.OnFoot == unit);

    private static Dictionary<DefinitionId, AbilityRecord> IndexAbilities(ValueList<UnitRecord> units)
    {
        ValueList<AbilityRecord> abilities = [.. units.SelectMany(unit => (unit.Hero?.Abilities ?? []).SelectMany(ability => ability.WithoutCombat is AbilityRecord other ? new[] { ability, other } : [ability]))];
        return IndexById(abilities, ability => ability.Id, "ability");
    }

    private void AddGoodsOfHeroHome(HashSet<DefinitionId> used, BuildingRecord building, bool isCombatOff)
    {
        if (building.HeroHome is not HeroHomeRecord home)
        {
            return;
        }

        AddGoods(used, home.ReviveCost);
        foreach (AbilitySlot slot in Enum.GetValues<AbilitySlot>())
        {
            if (GetUnit(home.Hero).Hero?.AbilityIn(slot) is AbilityRecord ability && !(isCombatOff && ability.IsForCombat(slot)))
            {
                used.UnionWith(GoodsNamedBy(ability.Effect));
            }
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

            ValidateAbility(ability);
            if (ability.WithoutCombat is AbilityRecord other)
            {
                if (other.WithoutCombat != null || other.Id == ability.Id || other.Kind != ability.Kind || other.IsForCombat((AbilitySlot)i))
                {
                    throw new ArgumentException($"{owner} has \"{other.Id}\" for \"{ability.Id}\" without combat, which must be of its kind, with an id of its own and of use there.");
                }

                ValidateAbility(other);
            }

            if (ability.Effect is LeaveBody leave && (GetUnit(leave.OnFoot).Hero != null || (GetUnit(leave.OnFoot).Weapon == null) != (unit.Weapon == null)))
            {
                throw new ArgumentException($"{owner} goes on as \"{leave.OnFoot}\", which must be no Hero itself and attack when the Hero does.");
            }
        }
    }

    private void ValidateAbility(AbilityRecord ability)
    {
        ValidateCast(ability);
        RequireEffectIds(ability.Effect, $"ability \"{ability.Id}\"");
        ability.Effect.RequireSane($"ability \"{ability.Id}\"");
    }

    /// <summary>A choice is between two or more, and an ability limits only what its targeting takes.</summary>
    private static void ValidateCast(AbilityRecord ability)
    {
        if (ability.Choices.Count is 1 or > MatchOrder.MaxChoice || (ability.Effect is ChangeOath or SpendForArmour && ability.Choices.Count == 0))
        {
            throw new ArgumentException($"Ability \"{ability.Id}\" offers {ability.Choices.Count} choices.");
        }

        AbilityTargetLimits fitting = ability.Targeting switch
        {
            AbilityTargeting.FriendlyUnit => AbilityTargetLimits.NoHeroes | AbilityTargetLimits.OnlyOwnSide,
            AbilityTargeting.EnemyUnit => AbilityTargetLimits.NoHeroes,
            AbilityTargeting.Building => AbilityTargetLimits.OnlyOwnSide | BuildingLimits,
            AbilityTargeting.EnemyBuilding => BuildingLimits,
            _ => AbilityTargetLimits.None,
        };
        if ((ability.TargetLimits & ~fitting) != AbilityTargetLimits.None)
        {
            throw new ArgumentException($"Ability \"{ability.Id}\" takes a {ability.Targeting}, which can't be limited by {ability.TargetLimits & ~fitting}.");
        }
    }

    private void RequireEffectIds(AbilityEffect effect, string owner)
    {
        foreach (DefinitionId unit in UnitsNamedBy(effect))
        {
            RequireUnit(unit, owner);
        }

        foreach (DefinitionId building in BuildingsNamedBy(effect))
        {
            RequireBuilding(building, owner);
        }

        foreach (DefinitionId good in GoodsNamedBy(effect))
        {
            RequireGood(good, owner);
        }
    }

    /// <summary>
    /// The Units <paramref name="effect"/> names. An effect that names any must be listed here, or in the
    /// two below: that is how the checks and <see cref="ReachableBy"/> learn of them.
    /// </summary>
    private static ValueList<DefinitionId> UnitsNamedBy(AbilityEffect effect) => effect switch
    {
        WoundedDamageAura aura => aura.Units,
        OverclockBurst burst => burst.Units,
        SalvageAura aura => aura.Units,
        BlockShots block => block.Units,
        AffectUnits affect => affect.Units,
        DrumBeat beat => beat.Units,
        TemporaryJob job => [job.From, job.To],
        FreeShotAura aura => aura.Units,
        LeaveBody leave => [leave.OnFoot],
        SpendForArmour spend => spend.Units,
        GuardedByUnits guard => guard.Units,
        ArrivalsAtHero arrivals => arrivals.Units,
        _ => [],
    };

    private static ValueList<DefinitionId> BuildingsNamedBy(AbilityEffect effect) => effect switch
    {
        WorkSpeedAura aura => aura.Buildings,
        DeployBuilding deploy => [deploy.Building],
        _ => [],
    };

    private static ValueList<DefinitionId> GoodsNamedBy(AbilityEffect effect) => effect switch
    {
        PiercingLine line => [line.Good],
        PileArmour armour => [armour.Good],
        LeaveBody leave => [leave.Good],
        PileMagnet magnet => [magnet.Good],
        RicherWrecks richer => [richer.Good],
        StripSite strip => [strip.Good],
        DefeatReward reward => [reward.Good],
        TaxBuildings tax => tax.Goods,
        _ => [],
    };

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
