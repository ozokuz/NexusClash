using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of Heroes: its Side's own, and what everyone's abilities do where it can see.</summary>
public static partial class Observer
{
    private static SideHeroView HeroOf(Match match, SideId side)
    {
        SideHero hero = match.HeroOf(side);
        UnitState? unit = match.LivingUnitOf(hero);
        return new SideHeroView(hero.Unit, unit?.HeroDefinition, unit is { Hero.IsAway: false } ? unit.Inside : EntityId.None, hero.RespawnSeconds)
        {
            AwaySeconds = unit?.Hero?.AwaySeconds ?? 0f,
        };
    }

    private static HeroUnitView? HeroPartOf(Match match, UnitState unit, bool isOwn)
    {
        if (unit.Hero is not HeroState hero)
        {
            return null;
        }

        List<float> cooldowns = [];
        foreach (AbilitySlot slot in System.Enum.GetValues<AbilitySlot>())
        {
            cooldowns.Add(hero.CooldownOf(slot));
        }

        HeroRecord record = match.Definitions.GetUnit(unit.HeroDefinition).Hero!;
        if (record.EffectOf<IgnoreHit>() is IgnoreHit ignore)
        {
            cooldowns[(int)AbilitySlot.CombatPassive] = SimMath.Max(0f, ignore.AfterSeconds - unit.SecondsSinceLastDamage);
        }
        else if (record.EffectOf<Riposte>() != null)
        {
            cooldowns[(int)AbilitySlot.CombatPassive] = hero.FightSecondsLeft;
        }

        return new HeroUnitView([.. cooldowns], unit.HeroDefinition, hero.GoodsToRebuild)
        {
            RhythmSlot = hero.RhythmSlot,
            RhythmSeconds = hero.RhythmSeconds,
            RhythmBonus = hero.RhythmSlot != null && record.EffectOf<Rhythm>() is Rhythm rhythm ? hero.BonusOf(AbilitySlot.CombatPassive, rhythm) : 0f,
            HitBonus = record.EffectOf<GrowingHits>() is GrowingHits growing ? hero.HitBonusOn(hero.HitTarget, growing) : 0,
            Choices = isOwn && record.EffectOf<ChangeOath>() != null && match.OathsOf(unit.Side) is { } oaths
                ? [.. oaths.Others]
                : [],
            Scents = isOwn ? [.. hero.Scents.Select(scent => new ScentView(scent.Side, scent.Position, scent.Good))] : [],
        };
    }

    private static HeroHomeView? HeroHomeOf(Match match, BuildingState building, bool ownGoods)
    {
        if (match.Definitions.GetBuilding(building.Definition).HeroHome == null)
        {
            return null;
        }

        SideHero hero = match.HeroOf(building.Side);
        return new HeroHomeView(hero.IsAlive, hero.RespawnSeconds, ownGoods ? match.ReviveCostOf(building.Side, building.Definition) : null);
    }

    private static UnitConditionFlags ConditionsOf(Match match, UnitState unit, bool team)
    {
        UnitConditions conditions = unit.Conditions;
        return When(conditions.HasFactor(UnitConditionKind.MoveSpeed, above: true), UnitConditionFlags.MovesFaster)
            | When(team && conditions.Has(UnitConditionKind.KnowsTheWay), UnitConditionFlags.MovesFaster)
            | When(conditions.HasFactor(UnitConditionKind.MoveSpeed, above: false), UnitConditionFlags.MovesSlower)
            | When(conditions.HasFactor(UnitConditionKind.AttackSpeed, above: true), UnitConditionFlags.AttacksFaster)
            | When(conditions.HasFactor(UnitConditionKind.AttackSpeed, above: false), UnitConditionFlags.AttacksSlower)
            | When(conditions.HasFactor(UnitConditionKind.DamageDealt, above: true), UnitConditionFlags.DealsMoreDamage)
            | When(conditions.HasFactor(UnitConditionKind.DamageDealt, above: false), UnitConditionFlags.DealsLessDamage)
            | When(conditions.HasFactor(UnitConditionKind.DamageTaken, above: true), UnitConditionFlags.TakesMoreDamage)
            | When(conditions.HasFactor(UnitConditionKind.DamageTaken, above: false), UnitConditionFlags.TakesLessDamage)
            | When(conditions.IsStunned, UnitConditionFlags.Stunned)
            | When(conditions.IsSilenced, UnitConditionFlags.Silenced)
            | When(conditions.Has(UnitConditionKind.Marked), UnitConditionFlags.Marked)
            | When(conditions.Armour > 0, UnitConditionFlags.Armoured)
            | When(conditions.IsBlocking, UnitConditionFlags.Blocking)
            | When(conditions.IsUndying, UnitConditionFlags.Undying)
            | When(conditions.SightLimit != null, UnitConditionFlags.SeesLess)
            | When(conditions.Has(UnitConditionKind.SurvivesStrike) && match.Definitions.GetUnit(unit.Definition).Weapon is { KillsUser: true }, UnitConditionFlags.SurvivesStrike)
            | When(conditions.Has(UnitConditionKind.Enlarged), UnitConditionFlags.Enlarged)
            | When(!match.OpponentOf(unit).IsNone, UnitConditionFlags.Challenged)
            | When(match.IgnoresNextHit(unit), UnitConditionFlags.IgnoresNextHit)
            | When(conditions.Has(UnitConditionKind.Taunted), UnitConditionFlags.Taunted)
            | When(unit.Forced.Kind == ForcedMoveKind.Drag, UnitConditionFlags.Pulled)
            | When(unit.Forced.Kind == ForcedMoveKind.Push, UnitConditionFlags.Pushed)
            | When(unit.Forced.IsLeap, UnitConditionFlags.Leaping)
            | When(unit.IsAloft, UnitConditionFlags.Aloft)
            | When(unit.Muster != null, UnitConditionFlags.Mustered)
            | When(unit.Hero is { IsWall: true }, UnitConditionFlags.Wall)
            | When(unit.Hero is { IsDrumming: true }, UnitConditionFlags.Drumming)
            | When(team && match.HomeGroundOf(unit) != null, UnitConditionFlags.OnHomeGround)
            | When(!match.Mode.IsCombatOff && unit.Hero is { IsFighting: false } && match.Definitions.GetUnit(unit.HeroDefinition).Hero?.EffectOf<Riposte>() != null, UnitConditionFlags.OnGuard)
            | When(unit.IsFlat && !unit.HasSeized, UnitConditionFlags.Flat)
            | When(unit.HasSeized, UnitConditionFlags.Seized)
            | When(unit.Hurt != null, UnitConditionFlags.Hurt)
            | When(team && !unit.Post.IsNone, UnitConditionFlags.Posted)
            | When(unit.Stolen != null, UnitConditionFlags.CarriesStolenGoods)
            | When(unit.Side == SideId.Neutral && match.IsLadenLighter(unit.Id), UnitConditionFlags.Laden)
            | When(unit.Side == SideId.Neutral && match.IsShorn(unit), UnitConditionFlags.Shorn)
            | When(team && match.IsHungry(unit) && !match.IsOutOfMeals(unit), UnitConditionFlags.Hungry)
            | When((unit.Gathering is { Phase: GatheringPhase.Gathering } || unit.Builder is { Phase: BuilderPhase.Building }) && match.WorkerSpeedOf(unit) > 1f, UnitConditionFlags.WorksFaster);

        static UnitConditionFlags When(bool holds, UnitConditionFlags flag) => holds ? flag : UnitConditionFlags.None;
    }

    private static BuildingConditionFlags ConditionsOf(Match match, BuildingState building, SideId? viewer) =>
        (building.Conditions.IsBursting ? BuildingConditionFlags.Bursting : 0)
        | (building.Conditions.IsResting ? BuildingConditionFlags.Resting : 0)
        | (building.Conditions.IsBraced ? BuildingConditionFlags.Braced : 0)
        | (building.IsCranked ? BuildingConditionFlags.Cranked : 0)
        | (building.Conditions.IsKicked ? BuildingConditionFlags.Kicked : 0)
        | (building.Conditions.ExtraNeighbours > 0 ? BuildingConditionFlags.ExtraNeighbours : 0)
        | ((viewer is SideId side ? match.KnowsSpoiled(side, building) : building.AutomaticFactory is { IsSpoiled: true }) ? BuildingConditionFlags.Spoiled : 0)
        | (match.IsStripped(building) ? BuildingConditionFlags.Stripped : 0)
        | (building.Conditions.IsBroken ? BuildingConditionFlags.Broken : 0)
        | (building.AutomaticFactory is { IsTired: true } ? BuildingConditionFlags.TiredField : 0)
        | (building.IsShut ? BuildingConditionFlags.ClosedForTier : 0)
        | (match.SmokesFar(building) && !building.Power.IsLit ? BuildingConditionFlags.Smokes : 0)
        | (match.IsOutOfAir(building) || match.IsFireOut(building) ? BuildingConditionFlags.NoAir : 0)
        | (match.IsLearningAt(building) && match.IsManned(building) ? BuildingConditionFlags.Studies : 0)
        | (match.IsHeldUp(building) ? BuildingConditionFlags.HeldUp : 0)
        | (match.IsLampBurning(building) ? BuildingConditionFlags.Shines : 0)
        | (building.Warmth.StaysLow && (viewer is not SideId own || match.AreAllies(own, building.Side) || match.IsFireLow(building)) ? BuildingConditionFlags.FireLow : 0)
        | (building.Warmth.IsCold ? BuildingConditionFlags.Cold : 0)
        | (building.Warmth.IsFrozen ? BuildingConditionFlags.Frozen : 0)
        | (building.Works.IsOnStilts ? BuildingConditionFlags.OnStilts : 0)
        | (building.IsOnClosedGround ? BuildingConditionFlags.OnClosedGround : 0);

    /// <summary>
    /// The storms, portal mouths, barrels and burning ground <paramref name="side"/>'s Team made or sees now, in the order they were cast. A bomb or a swarm shows with
    /// the Unit it sticks to, or on the ground to who sees that: it doesn't tell the Team that threw it where its Unit went. A trap shows to nobody else.
    /// </summary>
    private static ValueList<AbilityAreaView> AreasFor(Match match, FogOfWar fog, SideId? side)
    {
        List<AbilityAreaView> areas = [];
        foreach (AbilityArea area in match.AbilityAreas)
        {
            if (match.Definitions.GetAbility(area.Ability).Effect is StickyBomb or SwarmUnit)
            {
                UnitState? carrier = match.CarrierOf(area);
                Vector3 at = carrier?.Position ?? area.Position;
                if (side is not SideId seer || (carrier == null ? fog.IsVisible(seer, at)
                    : carrier.Inside.IsNone ? fog.IsVisibleTo(seer, carrier.Id) : IsTeam(match, seer, carrier.Side)))
                {
                    areas.Add(new AbilityAreaView(area.Id, area.Side, area.Ability, at, area.SecondsLeft, carrier?.Id ?? EntityId.None));
                }
            }
            else if (match.Definitions.GetAbility(area.Ability).Effect is BurningLine)
            {
                if (side is not SideId watcher || IsTeam(match, watcher, area.Side) || SeesPartOf(fog, watcher, area))
                {
                    Vector3 half = area.Exit - area.Position;
                    areas.Add(new AbilityAreaView(area.Id, area.Side, area.Ability, area.Position, area.SecondsLeft)
                    {
                        Yaw = (float)SimMath.Atan2(half.X, half.Z),
                        Length = 2f * UnitMover.FlatDistance(area.Position, area.Exit),
                    });
                }
            }
            else if (match.Definitions.GetAbility(area.Ability).Effect is LayTrap)
            {
                if (side is not SideId owner || IsTeam(match, owner, area.Side))
                {
                    areas.Add(new AbilityAreaView(area.Id, area.Side, area.Ability, area.Position, area.SecondsLeft) { SecondsUntilReady = area.SecondsUntilReady });
                }
            }
            else if (side is not SideId viewer || IsTeam(match, viewer, area.Side) || fog.IsVisible(viewer, area.Position))
            {
                areas.Add(new AbilityAreaView(area.Id, area.Side, area.Ability, area.Position, area.SecondsLeft));
            }
        }

        return [.. areas];
    }

    /// <summary>True when <paramref name="viewer"/> sees any of a long area, looked at every metre or less.</summary>
    private static bool SeesPartOf(FogOfWar fog, SideId viewer, AbilityArea area)
    {
        Vector3 from = area.Position - (area.Exit - area.Position);
        int steps = SimMath.Max(1, (int)SimMath.Ceiling(UnitMover.FlatDistance(from, area.Exit)));
        for (int i = 0; i <= steps; i++)
        {
            if (fog.IsVisible(viewer, Vector3.Lerp(from, area.Exit, i / (float)steps)))
            {
                return true;
            }
        }

        return false;
    }
}
