using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>What is left of the definitions in a Match mode without combat.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>
    /// The definitions as a match in <paramref name="mode"/> plays them: these ones, with the mode's own buildings for every
    /// Faction. When its combat is off, no Unit or building has a weapon, nobody steals or becomes a Combat unit, and no Faction
    /// has a Hoard or may place a building that is only for fighting. That includes a factory whose Goods were only fired: nobody
    /// opens with those either, unless the mode has a Market that takes them.
    /// </summary>
    public MatchDefinitions PlayedIn(MatchModeRecord mode)
    {
        ArgumentNullException.ThrowIfNull(mode);
        return mode.IsCombatOff ? WithBuildingsOf(mode).WithoutCombat(mode) : WithBuildingsOf(mode);
    }

    /// <summary>
    /// These definitions with the buildings of <paramref name="mode"/> among those each Faction may place, behind its own. A factory is
    /// left out for a Faction that has factories of its own for everything it makes.
    /// </summary>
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
            [.. Factions.Select(faction => faction with { Buildings = [.. faction.Buildings.Union(mode.Buildings.Where(building => !HasItsOwnFor(faction, building, mode)))] })],
            Modes,
            Environments);
    }

    private bool HasItsOwnFor(FactionRecord faction, DefinitionId shared, MatchModeRecord mode)
    {
        HashSet<DefinitionId> made = MadeIn([shared], mode);
        return GetBuilding(shared).IsAutomaticFactory && made.Count > 0 && made.IsSubsetOf(MadeIn(faction.Buildings.Except(mode.Buildings), mode));
    }

    /// <summary>What <paramref name="factories"/> are for in <paramref name="mode"/>, by-products aside.</summary>
    private HashSet<DefinitionId> MadeIn(IEnumerable<DefinitionId> factories, MatchModeRecord mode) =>
        [.. factories.SelectMany(RecipesOf).Where(recipe => recipe.IsPartOf(mode)).Select(recipe => recipe.MainGood)];

    private MatchDefinitions WithoutCombat(MatchModeRecord mode)
    {
        // Judged by what they can do here, before that is taken away.
        HashSet<DefinitionId> fighters = [.. Units.Where(unit => unit.IsOnlyForHarm).Select(unit => unit.Id)];
        BuildingRecord[] buildings = [.. Buildings.Select(building => WithoutCombat(building, fighters))];
        HashSet<DefinitionId> wanted = GoodsWantedWithoutCombat(mode, buildings, fighters);
        HashSet<DefinitionId> useless = [.. Buildings.Zip(buildings).Where(pair => pair.First != pair.Second && !HasUse(pair.Second, wanted)).Select(pair => pair.First.Id)];
        return new MatchDefinitions(
            Rules,
            BotTuning,
            Goods,
            [.. Units.Select(unit => unit with { Weapon = null, Stealing = null, HomeGround = null })],
            buildings,
            Recipes,
            [.. Factions.Select(faction => faction with
            {
                Buildings = [.. faction.Buildings.Where(building => !useless.Contains(building) || building == faction.Oaths?.SwornAt)],
                OpeningGoods = [.. faction.OpeningGoods.Where(amount => wanted.Contains(amount.Good))],
                OpeningUnits = [.. faction.OpeningUnits.Where(opening => !fighters.Contains(opening.Unit))],

                // What isn't offered fits nothing.
                Neighbours = faction.Neighbours is NeighboursRecord rule
                    ? rule with { Fitting = [.. rule.Fitting.Where(pair => !useless.Contains(pair.One) && !useless.Contains(pair.Other))] }
                    : null,

                // It only helps in a fight, and its level would tell rivals how full the Stockpile is.
                Hoard = null,
            })],
            Modes,
            Environments);
    }

    private static BuildingRecord WithoutCombat(BuildingRecord building, HashSet<DefinitionId> fighters) => building with
    {
        WeaponDamage = 0,
        WeaponGood = null,
        RearmGood = null,
        TakesStolenGoods = false,
        Produces = [.. building.Produces.Where(unit => !fighters.Contains(unit))],
        Retrains = [.. building.Retrains.Where(change => !fighters.Contains(change.From) && !fighters.Contains(change.To))],

        // A crew that only served a weapon has nothing left to do.
        Crew = building.IsAutomaticFactory ? building.Crew : null,
        Arrivals = building.Arrivals is ArrivalRecord arrivals && fighters.Contains(arrivals.Unit) ? null : building.Arrivals,
    };

    /// <summary>The Goods somebody can sell, pay with, make something of or keep an Oath with when nobody fights.</summary>
    private HashSet<DefinitionId> GoodsWantedWithoutCombat(MatchModeRecord mode, BuildingRecord[] buildings, HashSet<DefinitionId> fighters)
    {
        HashSet<DefinitionId> wanted = [.. Goods.Where(good => mode.Economy != null && good.IsOnMarket).Select(good => good.Id)];
        foreach (BuildingRecord building in buildings)
        {
            AddGoods(wanted, building.Cost);
            AddGood(wanted, building.Arrivals?.Price?.Cost.Good);
            AddGoods(wanted, building.HeroHome?.ReviveCost ?? []);
            foreach (RetrainRecord change in building.Retrains)
            {
                AddGoods(wanted, change.Cost);
            }
        }

        foreach (CharterRecord charter in mode.Economy?.Land?.Charters ?? [])
        {
            AddGoods(wanted, charter.Goods);
        }

        foreach (FactoryRecipeRecord recipe in Recipes.Where(recipe => recipe.IsPartOf(mode)))
        {
            AddGoods(wanted, recipe.Inputs);
        }

        foreach (UnitRecord unit in Units.Where(unit => !fighters.Contains(unit.Id)))
        {
            AddGoods(wanted, unit.BuildCost);
            foreach (AbilitySlot slot in Enum.GetValues<AbilitySlot>())
            {
                if (unit.Hero?.AbilityIn(slot) is AbilityRecord ability && mode.Allows(ability, slot))
                {
                    wanted.UnionWith(GoodsNamedBy(ability.Effect));
                }
            }
        }

        foreach (FactionRecord faction in Factions)
        {
            AddGood(wanted, faction.Upkeep?.Good);
            AddGood(wanted, faction.Upkeep?.OtherGood);
            AddGood(wanted, faction.Oaths?.Good);
        }

        return wanted;
    }

    /// <summary>True when <paramref name="building"/> does anything besides standing there and making Goods that aren't <paramref name="wanted"/>.</summary>
    private bool HasUse(BuildingRecord building, HashSet<DefinitionId> wanted) =>
        building.IsHq || (building.IsAutomaticFactory && RecipesOf(building.Id).Any(recipe => recipe.Outputs.Any(output => wanted.Contains(output.Good)))) || building.IsProductionBuilding || building.Retrains.Count > 0
        || building.Housing > 0 || building.Arrivals != null || building.HeroHome != null || building.StationGood != null || building.DeliveryGood != null || building.StockpileRoom > 0 || building.IsBrokersOffice;
}
