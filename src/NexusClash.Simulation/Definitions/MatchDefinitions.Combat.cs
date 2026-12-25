using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>What is left of the definitions in a Match mode without combat.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>
    /// The definitions as a match in <paramref name="mode"/> plays them: these ones, with the mode's own buildings for every
    /// Faction. When its combat is off, no Unit or building has a weapon, nobody steals or becomes a Combat unit, and no Faction
    /// has a Hoard or may place a building that is only for fighting.
    /// </summary>
    public MatchDefinitions PlayedIn(MatchModeRecord mode)
    {
        System.ArgumentNullException.ThrowIfNull(mode);
        return mode.IsCombatOff ? WithBuildingsOf(mode).WithoutCombat() : WithBuildingsOf(mode);
    }

    /// <summary>These definitions with the buildings of <paramref name="mode"/> among those each Faction may place, behind its own.</summary>
    private MatchDefinitions WithBuildingsOf(MatchModeRecord mode)
    {
        if (mode.Buildings.Count == 0)
        {
            return this;
        }

        return new MatchDefinitions(
            Rules,
            BotTuning,
            Goods,
            Units,
            Buildings,
            Recipes,
            [.. Factions.Select(faction => faction with { Buildings = [.. faction.Buildings.Union(mode.Buildings)] })],
            Modes,
            Environments);
    }

    private MatchDefinitions WithoutCombat()
    {
        // Judged by what they can do here, before that is taken away.
        HashSet<DefinitionId> fighters = [.. Units.Where(unit => unit.IsOnlyForHarm).Select(unit => unit.Id)];
        BuildingRecord[] buildings = [.. Buildings.Select(building => WithoutCombat(building, fighters))];
        HashSet<DefinitionId> useless = [.. Buildings.Zip(buildings).Where(pair => pair.First != pair.Second && !HasUse(pair.Second)).Select(pair => pair.First.Id)];
        return new MatchDefinitions(
            Rules,
            BotTuning,
            Goods,
            [.. Units.Select(unit => unit with { Weapon = null, Stealing = null })],
            buildings,
            Recipes,
            [.. Factions.Select(faction => faction with
            {
                Buildings = [.. faction.Buildings.Where(building => !useless.Contains(building) || building == faction.Oaths?.SwornAt)],
                OpeningUnits = [.. faction.OpeningUnits.Where(opening => !fighters.Contains(opening.Unit))],

                // It only helps in a fight, and its level would tell rivals how full the Stockpile is.
                Hoard = null,
            })],
            Modes,
            Environments);
    }

    private static BuildingRecord WithoutCombat(BuildingRecord building, HashSet<DefinitionId> fighters) => building with
    {
        WeaponDamage = 0,
        RearmGood = null,
        TakesStolenGoods = false,
        Produces = [.. building.Produces.Where(unit => !fighters.Contains(unit))],
        Retrains = [.. building.Retrains.Where(change => !fighters.Contains(change.From) && !fighters.Contains(change.To))],

        // A crew that only served a weapon has nothing left to do.
        Crew = building.IsAutomaticFactory ? building.Crew : null,
        Arrivals = building.Arrivals is ArrivalRecord arrivals && fighters.Contains(arrivals.Unit) ? null : building.Arrivals,
    };

    /// <summary>True when <paramref name="building"/> does anything besides standing there.</summary>
    private static bool HasUse(BuildingRecord building) =>
        building.IsHq || building.IsAutomaticFactory || building.IsProductionBuilding || building.Retrains.Count > 0 || building.Crew != null
        || building.Housing > 0 || building.Arrivals != null || building.HeroHome != null || building.StationGood != null || building.DeliveryGood != null || building.StockpileRoom > 0;
}
