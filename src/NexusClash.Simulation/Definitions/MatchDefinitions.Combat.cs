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
    /// opens with those either, unless the mode has a Market that takes them. Where Goods lie in stores, every fighter can take some from an enemy.
    /// With combat the numbers are those of the mode's pace, and fighters have Packs where it has supply.
    /// </summary>
    public MatchDefinitions PlayedIn(MatchModeRecord mode)
    {
        ArgumentNullException.ThrowIfNull(mode);
        return mode.IsCombatOff ? WithBuildingsOf(mode).WithoutCombat(mode) : WithBuildingsOf(mode).WithRaidersOf(mode).AtPaceOf(mode).WithPacksOf(mode);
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
            [.. Factions.Select(faction => faction with { Buildings = WithOwnAccumulator(faction, mode, [.. faction.Buildings.Union(mode.Buildings.Where(building => !HasItsOwnFor(faction, building, mode) && HasUseFor(faction, building)))]) })],
            Modes,
            Environments);
    }

    /// <summary>
    /// These definitions with every fighter able to steal where Goods lie in stores: one armful, once an Order. Units that steal anyway keep
    /// their own way of it, and Heroes and Workers don't raid.
    /// </summary>
    private MatchDefinitions WithRaidersOf(MatchModeRecord mode)
    {
        if (mode.Stores is not LocalStoresRecord stores || !Units.Any(IsRaider))
        {
            return this;
        }

        StealingRecord raid = new(stores.HandLoad, stores.RaidSeconds, stores.RaidersPerTarget) { GoesBack = false, LoadedSpeed = stores.LoadedSpeed };
        return new MatchDefinitions(
            Rules,
            BotTuning,
            Goods,
            [.. Units.Select(unit => IsRaider(unit) ? unit with { Stealing = raid } : unit)],
            Buildings,
            Recipes,
            Factions,
            Modes,
            Environments);
    }

    private static bool IsRaider(UnitRecord unit) => unit is { Weapon.PicksTargets: true, Gathering: null, Stealing: null, Hero: null };

    private bool HasItsOwnFor(FactionRecord faction, DefinitionId shared, MatchModeRecord mode)
    {
        HashSet<DefinitionId> made = MadeIn([shared], mode);
        return GetBuilding(shared).IsAutomaticFactory && made.Count > 0 && made.IsSubsetOf(MadeIn(faction.Buildings.Except(mode.Buildings), mode));
    }

    /// <summary>What <paramref name="factories"/> are for in <paramref name="mode"/>, by-products aside.</summary>
    private HashSet<DefinitionId> MadeIn(IEnumerable<DefinitionId> factories, MatchModeRecord mode) =>
        [.. factories.SelectMany(RecipesOf).Where(recipe => recipe.IsPartOf(mode) && !recipe.Outputs.IsEmpty).Select(recipe => recipe.MainGood)];

    private MatchDefinitions WithoutCombat(MatchModeRecord mode)
    {
        // Judged by what they can do here, before that is taken away.
        HashSet<DefinitionId> fighters = [.. Units.Where(unit => unit.IsOnlyForHarm).Select(unit => unit.Id)];
        BuildingRecord[] buildings = [.. Buildings.Select(building => WithoutCombat(building, fighters, mode))];
        UnitRecord[] units = [.. Units.Select(unit => unit with { Weapon = null, Stealing = null, HomeGround = null, Hero = WithoutCombat(unit.Hero, mode) })];
        HashSet<DefinitionId> wanted = GoodsWantedWithoutCombat(mode, buildings, units, fighters);
        HashSet<DefinitionId> useless = [.. Buildings.Zip(buildings).Where(pair => pair.First != pair.Second && !HasUse(pair.Second, wanted)).Select(pair => pair.First.Id)];
        return new MatchDefinitions(
            Rules,
            BotTuning,
            Goods,
            units,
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

    /// <summary>
    /// <paramref name="hero"/> with each ability as it is without combat: what <paramref name="mode"/> leaves out does nothing, and what means something
    /// else there is that. Its cast has the cooldown the mode gives.
    /// </summary>
    private static HeroRecord? WithoutCombat(HeroRecord? hero, MatchModeRecord mode)
    {
        if (hero == null)
        {
            return null;
        }

        AbilityRecord[] abilities = [.. hero.Abilities.Select(ability => ability.WithoutCombat ?? ability)];
        for (int i = 0; i < abilities.Length; i++)
        {
            if (!mode.Allows(abilities[i], (AbilitySlot)i))
            {
                abilities[i] = abilities[i] with { Effect = new SwitchedOff(), Choices = [] };
            }
            else if (abilities[i].Kind != AbilityKind.Passive && mode.Economy?.Heroes is HeroRulesRecord rules)
            {
                abilities[i] = abilities[i] with { CooldownSeconds = rules.SupportCooldownSeconds };
            }
        }

        return new HeroRecord([.. abilities]);
    }

    private BuildingRecord WithoutCombat(BuildingRecord building, HashSet<DefinitionId> fighters, MatchModeRecord mode)
    {
        BuildingRecord peaceful = WithoutCombat(building, fighters);
        return building.HeroHome is HeroHomeRecord home && mode.Economy?.Heroes is HeroRulesRecord rules
            ? peaceful with { Cost = [], Credits = rules.HomeCredits, HeroHome = home with { ReviveCost = [] } }
            : peaceful;
    }

    private BuildingRecord WithoutCombat(BuildingRecord building, HashSet<DefinitionId> fighters) => building with
    {
        WeaponDamage = 0,
        WeaponGood = null,
        RearmGood = null,
        TakesStolenGoods = false,
        Produces = [.. building.Produces.Where(unit => !fighters.Contains(unit))],
        Retrains = [.. building.Retrains.Where(change => !fighters.Contains(change.From) && !fighters.Contains(change.To))],

        // A crew that only served a weapon has nothing left to do.
        Crew = building.IsAutomaticFactory || building.ForecastSeconds > 0 || Modes.Any(each => each.Glades?.Camp?.Building == building.Id) ? building.Crew : null,
        Arrivals = building.Arrivals is ArrivalRecord arrivals && fighters.Contains(arrivals.Unit) ? null : building.Arrivals,
    };

    /// <summary>The Goods somebody can sell, pay with, make something of or keep an Oath with when nobody fights.</summary>
    private HashSet<DefinitionId> GoodsWantedWithoutCombat(MatchModeRecord mode, BuildingRecord[] buildings, UnitRecord[] units, HashSet<DefinitionId> fighters)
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

        foreach (UnitRecord unit in units.Where(unit => !fighters.Contains(unit.Id)))
        {
            AddGoods(wanted, unit.BuildCost);
            foreach (AbilityRecord ability in unit.Hero?.Abilities ?? [])
            {
                wanted.UnionWith(GoodsNamedBy(ability.Effect));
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
        || building.Housing > 0 || building.Arrivals != null || building.HeroHome != null || building.StationGood != null || building.DeliveryGood != null || building.StockpileRoom > 0 || building.IsBrokersOffice || building.ForecastSeconds > 0
        || building.Shelter != null || building.Exposure is { IsGrounded: true };
}
