using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Which fighter the Bot's Hero keeps alive through its strike, and which building it has count more neighbours.</summary>
internal sealed partial class BotHeroDirector
{
    /// <summary>In a fight, the nearest own fighter that is after an enemy and would die of its strike; else the sturdiest one it reaches.</summary>
    private static EntityId UnitToSpare(BotWorld w, UnitState unit, AbilityRecord ability)
    {
        UnitState? nearest = null;
        float best = ability.CastRange;
        foreach (UnitState other in w.Units)
        {
            if (IsNear(unit, other, best) && other.Weapon is { Target.IsLive: true } && w.Match.Definitions.GetUnit(other.Definition).Weapon is { KillsUser: true })
            {
                (nearest, best) = (other, BotWorld.HorizontalDistance(unit.Position, other.Position));
            }
        }

        return nearest?.Id ?? SturdiestInReach(w, unit, ability, w.Units);
    }

    private static bool SparesUser(AbilityRecord ability)
    {
        if (ability.Effect is AffectUnits affect)
        {
            foreach (UnitCondition condition in affect.Conditions)
            {
                if (condition.Kind == UnitConditionKind.SurvivesStrike)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>True for a building that more neighbours help now: one at work, or one that only takes less damage and is under attack.</summary>
    private bool GainsFromNeighbours(BotWorld w, BuildingState building)
    {
        if (w.Roster.Faction.Neighbours == null || !building.IsOperational || building.Conditions.ExtraNeighbours > 0)
        {
            return false;
        }

        BuildingRecord record = w.Match.Definitions.GetBuilding(building.Definition);
        return NeighbourBonus.HasWorkToSpeedUp(record)
            ? IsWorking(w, building) || IsRetraining(w, building) || (record.WeaponDamage > 0 && CountEnemiesNear(building.Position, record.WeaponRange) > 0)
            : building.Hp < building.MaxHp && building.SecondsSinceLastDamage <= w.Tuning.HeroUnderFireSeconds;
    }
}
