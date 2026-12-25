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
        RequireSaneEffect(ability.Effect, $"ability \"{ability.Id}\"");
    }

    /// <summary>Refuses conditions and forced movement whose numbers would do nothing or never end.</summary>
    private static void RequireSaneEffect(AbilityEffect effect, string owner)
    {
        if (effect is LeapToPoint { Speed: not > 0f } or LeaveBody { Leap.Speed: not > 0f })
        {
            throw new ArgumentException($"{owner} leaps without a speed.");
        }

        if (effect is LeaveBody { RebuildGoods: < 1 } or PileArmour { ArmourPerGood: < 1 } or RocketVolley { ArmourPerRocket: < 1 })
        {
            throw new ArgumentException($"{owner} gets something for no Goods or no armour.");
        }

        if (effect is StickyBomb { Seconds: not > 0f } or RollingBarrel { Length: not > 0f } or RollingBarrel { Speed: not > 0f } or StripSite { ShareLostPerSecond: not > 0f })
        {
            throw new ArgumentException($"{owner} would never go off or end.");
        }

        if (effect is ChallengeUnit { Seconds: not > 0f } or ShorterOathPenalty { TimeFactor: not (> 0f and <= 1f) })
        {
            throw new ArgumentException($"{owner} lasts for no time, or makes a penalty longer.");
        }

        if (effect is Rhythm rhythm && !(rhythm is { WindowSeconds: > 0f, StepBonus: > 0f } && rhythm.MaxBonus >= rhythm.StepBonus))
        {
            throw new ArgumentException($"{owner} makes no cast stronger.");
        }

        if (effect is DrumBeat { AttackFactor: not >= 1f } or WorkerSpeedAura { Factor: not >= 1f } or CallCombatUnits { MoveFactor: not >= 1f } or CallCombatUnits { Seconds: not > 0f })
        {
            throw new ArgumentException($"{owner} slows down those it should help, or helps for no time.");
        }

        if (effect is FlyToPoint { Speed: not > 0f } or BurningLine { Length: not > 0f } or BurningLine { Seconds: not > 0f } or BurningLine { PulseSeconds: not > 0f }
            or DeliveryScent { EverySeconds: not > 0f } or DeliveryScent { WindowSeconds: not > 0f } or FetchFromDeposit { AwaySeconds: not > 0f } or FetchFromDeposit { Amount: < 1 })
        {
            throw new ArgumentException($"{owner} works over no distance, for no time or for nothing.");
        }

        if (effect is GrowingHits { BonusPerHit: < 1 } or GrowingHits { ResetSeconds: not > 0f } or LayTrap { MaxTraps: < 1 } or SpendForArmour { ArmourPerHoard: not > 0f } or SpendForArmour { Seconds: not > 0f }
            or CheaperRetraining { Discount: not (> 0f and < 1f) } or TaxBuildings { Amount: < 1 } or TaxBuildings { Goods.Count: 0 })
        {
            throw new ArgumentException($"{owner} would do nothing, or give Retraining away.");
        }

        if (effect is LowerCost { PerMille: not (>= 0 and < 1000) } or LowerCost { Radius: < 0f } or OpenSooner { Seconds: not > 0f } or PostponeContract { Seconds: not > 0f } or TaxSales { PerMille: not (> 0 and <= 1000) })
        {
            throw new ArgumentException($"{owner} would lower, bring or gain nothing.");
        }

        if (effect is SwingToEdge { Speed: not > 0f } or SwingToEdge { EdgeReach: not > 0f } or SwingToEdge { PushMetres: > 0f, PushSpeed: not > 0f }
            or StealOnHit { Amount: < 1 } or GutBuilding { Seconds: not > 0f } or GutBuilding { HpShareLost: not (> 0f and <= 1f) })
        {
            throw new ArgumentException($"{owner} would never end, or do nothing.");
        }

        if (effect is GuardedByUnits { DamageFactor: not >= 1f } or SwarmUnit { Seconds: not > 0f } or SwarmUnit { DamagePerSecond: < 0 } or SwarmUnit { SightRange: not > 0f }
            or ExtraNeighbours { Seconds: not > 0f } or ExtraNeighbours { Neighbours: < 1 })
        {
            throw new ArgumentException($"{owner} helps for no time or not at all, or blinds a Unit whole.");
        }

        if (effect is BladeFan { Blades: < 1 } or BladeFan { Length: not > 0f } or BladeFan { MostHitsClose: < 1 } or DamageStorm { PulseSeconds: not > 0f } or DamageStorm { AttackFactor: not (> 0f and <= 1f) })
        {
            throw new ArgumentException($"{owner} throws nothing, or helps the enemies it should hurt.");
        }

        if (effect is ConditionsOnHit onHit)
        {
            RequireSaneConditions(onHit.Conditions, owner);
        }

        if (effect is IgnoreHit { AfterSeconds: not > 0f } or KnownWays { Radius: not > 0f } or KnownWays { Seconds: not > 0f } or KnownWays { MoveFactor: not >= 1f } or FlyAtUnit { Speed: not > 0f })
        {
            throw new ArgumentException($"{owner} would help always, never or the wrong way.");
        }

        if (effect is FlyAtUnit fly)
        {
            RequireSaneConditions(fly.Conditions, owner);
        }

        if (effect is LayTrap trap)
        {
            RequireSaneConditions(trap.Conditions, owner);
        }

        if (effect is not AffectUnits affect)
        {
            return;
        }

        if (affect.PushMetres < 0f || (affect.PushMetres > 0f && !(affect.PushSpeed > 0f)))
        {
            throw new ArgumentException($"{owner} pushes without a distance or a speed.");
        }

        RequireSaneConditions(affect.Conditions, owner);
    }

    private static void RequireSaneConditions(ValueList<UnitCondition> conditions, string owner)
    {
        foreach (UnitCondition condition in conditions)
        {
            if (condition.Kind is UnitConditionKind.Challenged or UnitConditionKind.Taunted or UnitConditionKind.KnowsTheWay || !(condition.Seconds > 0f) || !(condition.Strength >= 0f) || !float.IsFinite(condition.Strength))
            {
                throw new ArgumentException($"{owner} gives {condition.Kind} for {condition.Seconds} s at {condition.Strength}.");
            }
        }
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
