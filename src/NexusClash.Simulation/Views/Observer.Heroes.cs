using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of Heroes: its Side's own, and what everyone's abilities do where it can see.</summary>
public static partial class Observer
{
    private static SideHeroView HeroOf(Match match, SideId side)
    {
        SideHero hero = match.HeroOf(side);
        UnitState? unit = match.LivingUnitOf(hero);
        return new SideHeroView(hero.Unit, unit?.Definition, unit?.Inside ?? EntityId.None, hero.RespawnSeconds);
    }

    private static HeroUnitView? HeroPartOf(UnitState unit)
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

        return new HeroUnitView([.. cooldowns]);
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

    private static UnitConditionFlags ConditionsOf(UnitState unit) =>
        (unit.Conditions.IsOverclocked ? UnitConditionFlags.Overclocked : 0)
        | (unit.Conditions.IsTired ? UnitConditionFlags.Tired : 0)
        | (unit.Conditions.IsBlocking ? UnitConditionFlags.Blocking : 0)
        | (unit.Conditions.PulledBy.IsNone ? 0 : UnitConditionFlags.Pulled)
        | (unit.Muster != null ? UnitConditionFlags.Mustered : 0)
        | (unit.Hero is { IsWall: true } ? UnitConditionFlags.Wall : 0);

    private static BuildingConditionFlags ConditionsOf(BuildingState building) =>
        (building.Conditions.IsBursting ? BuildingConditionFlags.Bursting : 0)
        | (building.Conditions.IsResting ? BuildingConditionFlags.Resting : 0)
        | (building.Conditions.IsBraced ? BuildingConditionFlags.Braced : 0)
        | (building.IsCranked ? BuildingConditionFlags.Cranked : 0);

    /// <summary>The storms and portal mouths <paramref name="side"/>'s Team made or sees now, in the order they were cast.</summary>
    private static ValueList<AbilityAreaView> AreasFor(Match match, FogOfWar fog, SideId? side)
    {
        List<AbilityAreaView> areas = [];
        foreach (AbilityArea area in match.AbilityAreas)
        {
            if (side is not SideId viewer || IsTeam(match.Settings.Format, viewer, area.Side) || fog.IsVisible(viewer, area.Position))
            {
                areas.Add(new AbilityAreaView(area.Id, area.Side, area.Ability, area.Position, area.SecondsLeft));
            }
        }

        return [.. areas];
    }
}
