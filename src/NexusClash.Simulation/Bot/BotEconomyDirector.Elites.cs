using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Retrains fighters into better ones, where the Bot's Faction has a building for it, and keeps a few without a weapon among those with one.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>Sends fighters that wait at home to become what their Side can pay for, while no enemy threatens its HQ.</summary>
    public void TickEliteTraining(BotWorld w, BotCombatDirector combat)
    {
        if (!combat.HqThreat.IsNone || _isSavingForHero)
        {
            return;
        }

        foreach (BuildingState building in w.Buildings)
        {
            ValueList<RetrainRecord> changes = w.Match.Definitions.GetBuilding(building.Definition).Retrains;
            if (changes.Count == 0)
            {
                continue;
            }

            int free = FreePlacesAt(w, building);
            while (free > 0 && TryRetrainFighterOnward(w, combat, building, changes))
            {
                free--;
            }
        }
    }

    /// <summary>Sends the nearest fighter at home to become the affordable fighter the Side has fewest of; false when there is none.</summary>
    private static bool TryRetrainFighterOnward(BotWorld w, BotCombatDirector combat, BuildingState building, ValueList<RetrainRecord> changes)
    {
        RetrainRecord? best = null;
        UnitState? fighter = null;
        int fewest = int.MaxValue;
        foreach (RetrainRecord change in changes)
        {
            if (!IsUpgrade(w, change) || !CanPayAfterPending(w, w.Match.RetrainCostAt(building, change)) || !IsWanted(w, change.To))
            {
                continue;
            }

            int count = w.CountUnitsAndQueued(unit => unit.Id == change.To);
            if (count < fewest && NearestAtHome(w, combat, change.From, building) is UnitState free)
            {
                (best, fighter, fewest) = (change, free, count);
            }
        }

        return best != null && fighter != null && w.Retrain(fighter.Id, building, best.To).Applied;
    }

    /// <summary>True for a change from one fighter into another.</summary>
    internal static bool IsUpgrade(BotWorld w, RetrainRecord change) =>
        BotRoster.IsFighter(w.Match.Definitions.GetUnit(change.From)) && BotRoster.IsFighter(w.Match.Definitions.GetUnit(change.To));

    private static UnitState? NearestAtHome(BotWorld w, BotCombatDirector combat, DefinitionId job, BuildingState building)
    {
        UnitState? nearest = null;
        float best = float.MaxValue;
        foreach (UnitState unit in w.Units)
        {
            float sqr = BotWorld.HorizontalSqrDistance(unit.Position, building.Position);
            if (unit.IsAlive && unit.Definition == job && w.IsFighter(unit) && !combat.IsInAttackGroup(unit.Id) && sqr < best)
            {
                nearest = unit;
                best = sqr;
            }
        }

        return nearest;
    }

    /// <summary>
    /// False for a fighter without a weapon while the Side has enough of it: it only helps those that fight,
    /// and two of a kind don't add up, so the Bot has one for every so many of them. False too for a thief once it has those its plan asks for.
    /// False too for one that guards its home ground once the Side has those its plan asks for.
    /// </summary>
    private static bool IsWanted(BotWorld w, DefinitionId fighter) =>
        BotRoster.IsThief(w.Match.Definitions.GetUnit(fighter)) ? w.CountUnitsAndQueued(unit => unit.Id == fighter) < w.Roster.Plan.Thieves
        : w.Match.Definitions.GetUnit(fighter).HomeGround != null ? w.CountUnitsAndQueued(unit => unit.Id == fighter) < w.Roster.Plan.HomeGuards
        : w.Match.Definitions.GetUnit(fighter).Weapon != null
        || w.CountUnitsAndQueued(unit => unit.Id == fighter) * w.Tuning.FightersPerHelper
        < w.CountUnitsAndQueued(static unit => BotRoster.IsFighter(unit) && unit.Weapon != null);
}
