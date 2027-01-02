using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>Narrows a catalogue of every Faction to what one match can use.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>
    /// The definitions a match between <paramref name="factions"/> (the first one when none is named) needs of these, as the
    /// <paramref name="mode"/> (the default one when null) plays them (<see cref="PlayedIn"/>), each list still in its authored order:
    /// those Factions, and every Good, Unit, building and recipe they open with, place, make, bring, Retrain into, house as a Hero or
    /// name in an ability, directly or through each other.
    /// <list type="bullet">
    /// <item>The <paramref name="mapGoods"/>, the Raw resources the Map's Deposits hold, stay whoever uses them, and so does what the fills of <paramref name="world"/> give.</item>
    /// <item>The mode's own buildings stay, of which a Resource Station only for one of the <paramref name="mapGoods"/> and a Weather Vane only where shocks or Storms come, and so do the
    /// Goods its Charters cost. With a Market every Good that can be traded stays, and can be gathered, though nobody here makes or uses it.</item>
    /// <item>What makes air stays only where <paramref name="world"/> has none for one of the Factions, and what takes strikes only where some come down.</item>
    /// <item>Only recipes that can ever run in that mode on that Map stay (<see cref="RunnableRecipes"/>). A factory without any
    /// can't be placed, and a Good that only they name goes.</item>
    /// <item>A recipe that <paramref name="world"/> has in another form is the one of that world.</item>
    /// <item>What a Bot plan, a Worker's gathering or a crew names besides is dropped from it. Upkeep counts only in a mode with an
    /// economy, or as food in one with supply, and is dropped in any other when nothing else needs its Goods.</item>
    /// <item>Glades and their Cover stay only in their <paramref name="world"/>, with what they give; a Choice asks for its second Good where nothing makes the first, and what else needs a Good nobody has goes.</item>
    /// <item>Every Match mode and Environment stays, the other modes without their content.</item>
    /// </list>
    /// Narrow a whole catalogue, never one already narrowed: without a Market, what can be bought depends on the Factions that aren't in the match.
    /// </summary>
    public MatchDefinitions ReachableBy(IReadOnlyCollection<DefinitionId> factions, IEnumerable<DefinitionId> mapGoods, DefinitionId? mode = null, EnvironmentRecord? world = null)
    {
        ArgumentNullException.ThrowIfNull(factions);
        ArgumentNullException.ThrowIfNull(mapGoods);
        MatchModeRecord chosen = ModeOrDefault(mode);
        MatchDefinitions played = PlayedIn(chosen).WithBatteriesOf(chosen).WithRecipesOf(world?.PlayedIn(chosen.Id)).WithPricesOf(world?.PlayedIn(chosen.Id)).WithBotPlansIn(world?.PlayedIn(chosen.Id));
        EnvironmentRecord? here = world?.PlayedIn(chosen.Id);
        return played.NarrowedTo([.. factions.Count > 0 ? factions : [Factions[0].Id]], [.. mapGoods, .. here?.Fills.SelectMany(fill => fill.Goods) ?? []], played.ModeOrDefault(chosen.Id), here);
    }

    private MatchDefinitions NarrowedTo(HashSet<DefinitionId> played, HashSet<DefinitionId> mapGoods, MatchModeRecord chosen, EnvironmentRecord? world)
    {
        bool someoneBreathes = played.Any(id => HasFaction(id) && GetFaction(id).NeedFor(NeedKind.Air) != null);
        bool someoneFreezes = played.Any(id => HasFaction(id) && GetFaction(id).NeedFor(NeedKind.Warmth) != null);
        Reach reach = new(this, mapGoods, RunnableRecipes(chosen with { Glades = GladesIn(chosen.Glades, world, played) }, played, mapGoods, world?.CostSwaps ?? []));
        foreach (DefinitionId good in reach.MapGoods)
        {
            RequireGood(good, "the Map");
            reach.Goods.Add(good);
        }

        AddGoods(reach.Goods, chosen.OpeningGoods);
        AddGoods(reach.Goods, StiltsOf(world));
        if (chosen.Roads is RoadsRecord roads)
        {
            RoadPriceRecord[] prices = [.. roads.Dirt.Prices, .. roads.Paved.Prices, .. roads.RailBed.Prices, roads.Crossing];
            foreach (RoadPriceRecord price in prices)
            {
                AddGoods(reach.Goods, price.Goods);
            }
        }

        if (chosen.Carts is CartsRecord carts)
        {
            AddGoods(reach.Goods, carts.Price);
            AddGoods(reach.Goods, carts.RepairPrice);
        }

        bool hasEconomy = chosen.Economy != null;
        if (hasEconomy)
        {
            reach.Goods.UnionWith(Goods.Where(good => good.IsOnMarket).Select(good => good.Id));
        }

        // The Factions already list the mode's buildings, as these definitions are as it plays them.
        HashSet<DefinitionId> withoutWork = [.. chosen.Buildings.Where(id => (GetBuilding(id).StationGood is DefinitionId good && !reach.MapGoods.Contains(good)) || !reach.HasWork(id)
            || (GetBuilding(id).Plants is PlantingRecord plants && !reach.MapGoods.Contains(plants.Good))
            || (GetBuilding(id).Care is { OnlyWounded: false } && chosen.Hurt == null)
            || (GetBuilding(id).IsForLearning && chosen.Research == null)
            || ((GetBuilding(id).KnowHow?.Engine != null || GetBuilding(id).KnowHow?.Roof != null) && (chosen.Weather == null || chosen.Power == null))
            || (GetBuilding(id).KnowHow?.Crop != null && (chosen.Weather == null || chosen.Stores == null))
            || IsUselessIn(world, GetBuilding(id), someoneBreathes, someoneFreezes)
            || (GetBuilding(id).ForecastSeconds > 0 && chosen.Economy?.Shocks == null && chosen.Weather == null))];
        chosen = chosen with { Buildings = [.. chosen.Buildings.Except(withoutWork)] };
        if (chosen.Power is { Accumulator: DefinitionId shared } power && !chosen.Buildings.Contains(shared))
        {
            chosen = chosen with { Power = power with { Accumulator = null } };
        }

        FactionRecord Offered(FactionRecord faction) => faction with { Buildings = [.. faction.Buildings.Except(withoutWork)] };
        foreach (DefinitionId id in played)
        {
            reach.AddFaction(HasFaction(id) ? Offered(GetFaction(id)) : throw new ArgumentException($"The match has no Faction \"{id}\".", nameof(played)));
            AddGoods(reach.Goods, chosen.Roads == null ? [] : GetFaction(id).Roads?.DirtPrice?.Goods ?? []);
            AddBills(reach.Goods, chosen.Tiers, GetFaction(id));
            AddGoods(reach.Goods, [.. GoodsStudied(chosen.Research, GetFaction(id))]);
            AddOpeningFood(reach.Goods, chosen.People, GetFaction(id));
            UpkeepRecord? eaten = hasEconomy ? GetFaction(id).Upkeep : chosen.Supply != null ? GetFaction(id).Food : null;
            AddGood(reach.Goods, eaten?.Good);
            AddGood(reach.Goods, eaten?.OtherGood);
        }

        foreach (DefinitionId building in chosen.Buildings)
        {
            reach.AddBuilding(building);
        }

        if (chosen.Events is { Open: not null } events)
        {
            // A story needs all its steps, and none of them means anything without the others.
            HashSet<DefinitionId> fit = [.. events.Catalogue.Where(each => each.Contest.CanBeMet(reach.Goods)).Select(each => each.Id)];
            StoryRules[] broken = [.. events.Stories.Where(story => !story.Later.Append(story.First).All(fit.Contains))];
            fit.ExceptWith(broken.SelectMany(story => story.Later.Append(story.First)));
            chosen = chosen with
            {
                Events = events with { Catalogue = [.. events.Catalogue.Where(each => fit.Contains(each.Id))], Stories = [.. events.Stories.Except(broken)] },
            };
        }

        foreach (MapEventRecord each in chosen.Events?.Catalogue ?? [])
        {
            AddGoods(reach.Goods, [.. each.Contest.Goods, .. each.Rewards.Concat(each.Unanswered).SelectMany(effect => effect.Goods)]);
            foreach (DefinitionId walker in each.Contest.Walkers)
            {
                reach.AddUnit(walker);
            }
        }

        foreach (StoryRules story in chosen.Events?.Stories ?? [])
        {
            foreach (DefinitionId unit in story.Units)
            {
                reach.AddUnit(unit);
            }

            foreach (DefinitionId building in story.Buildings)
            {
                reach.AddBuilding(building);
            }
        }

        if (chosen.Events is { Peoples: PeoplesRecord peoples } withPeoples)
        {
            peoples = peoples with { Catalogue = [.. peoples.Catalogue.Where(each => each.Wishes.All(wish => wish.CanBeMet(reach.Goods)))] };
            chosen = chosen with { Events = withPeoples with { Peoples = peoples.Catalogue.Count > 0 ? peoples : null } };
            foreach (NeutralPeopleRecord each in peoples.Catalogue)
            {
                AddGoods(reach.Goods, each.Crates);
                reach.AddBuilding(each.Settlement);
                foreach (DefinitionId building in each.Wishes.SelectMany(wish => wish.Buildings))
                {
                    reach.AddBuilding(building);
                }

                foreach (DefinitionId unit in each.UnitsNeeded)
                {
                    reach.AddUnit(unit);
                }
            }
        }

        foreach (CharterRecord charter in chosen.Economy?.Land?.Charters ?? [])
        {
            AddGoods(reach.Goods, charter.Goods);
        }

        foreach (HomeUpgradeRecord upgrade in chosen.People?.HomeUpgrades ?? [])
        {
            AddGoods(reach.Goods, upgrade.Cost);
        }

        chosen = chosen with { Glades = GladesIn(chosen.Glades, world, played) };
        AddGoods(reach.Goods, [.. GoodsOfGlades(chosen.Glades)]);
        foreach (DefinitionId building in BuildingsOfGlades(chosen.Glades))
        {
            reach.AddBuilding(building);
        }

        foreach (DefinitionId unit in UnitsOfGlades(chosen.Glades))
        {
            reach.AddUnit(unit);
        }

        AddWildlife(reach, world);

        // What is paid there instead, even where the Map has no Deposit of it: a Side starts with some.
        foreach (CostSwap swap in world?.CostSwaps ?? [])
        {
            AddGood(reach.Goods, reach.Goods.Contains(swap.Good) ? swap.By : null);
        }

        PeopleRecord? living = chosen.People;
        if (chosen.People is PeopleRecord people)
        {
            chosen = chosen with { People = people with { OpeningFood = OfTheMatch(people.OpeningFood), FreshFood = OfTheMatch(people.FreshFood), RawFood = OfTheMatch(people.RawFood), Mood = null } };
        }

        if (chosen.Workshops is WorkshopsRecord workshops)
        {
            chosen = chosen with { Workshops = workshops with { Tools = OnlyIfThere(workshops.Tools), BurningWaste = OnlyIfThere(workshops.BurningWaste) } };
        }

        if (chosen.Batteries is BatteriesRecord batteries)
        {
            chosen = chosen with { Batteries = batteries with { Prize = [.. batteries.Prize.Where(amount => reach.Goods.Contains(amount.Good))] } };
        }

        if (chosen.Supply is SupplyRecord supply)
        {
            chosen = chosen with { Supply = supply with { MendGoods = [.. supply.MendGoods.Where(reach.Goods.Contains)] } };
        }

        chosen = chosen with { Glades = GladesWith(chosen.Glades, reach.Goods) };

        GoodAmounts OfTheMatch(GoodAmounts goods) => [.. goods.Where(amount => reach.Goods.Contains(amount.Good))];

        DefinitionId? OnlyIfThere(DefinitionId? good) => good is DefinitionId named && reach.Goods.Contains(named) ? good : null;

        bool IsHeld(DefinitionId id) => reach.Units.Contains(id) || reach.Buildings.Contains(id) || BuildRights.IsWord(id)
            || (TryGetRecipe(id, out FactoryRecipeRecord? recipe) && reach.Buildings.Contains(recipe.Factory) && reach.CanRun(recipe));
        AddGood(reach.Goods, chosen.Research?.Samples?.Good);
        chosen = chosen with { Tiers = chosen.Tiers is TiersRecord tiers ? TrimTiers(tiers, IsHeld, reach.Goods.Contains) : null };
        chosen = chosen with { Research = chosen.Research is ResearchRecord research ? research with { Technologies = TrimTechnologies(research.Technologies, IsHeld) } : null };
        FactionRecord WithTechnologies(FactionRecord faction) =>
            faction with { Technologies = chosen.Research == null ? [] : TrimTechnologies(faction.Technologies, IsHeld) };
        FactionRecord WithTiers(FactionRecord faction) =>
            chosen.Tiers == null ? faction : faction with { Tiers = [.. faction.Tiers.Select(tier => tier with { Opens = [.. tier.Opens.Where(IsHeld)] })] };

        return new MatchDefinitions(
            Rules,
            BotTuning,
            [.. Goods.Where(good => reach.Goods.Contains(good.Id) && !good.IsPaper), .. PapersOf(chosen.Research, played)],
            [.. Units.Where(unit => reach.Units.Contains(unit.Id)).Select(reach.TrimGathering).Select(WithoutSecondMeanings)],
            [.. Buildings.Where(building => reach.Buildings.Contains(building.Id)).Select(reach.TrimCrew).Select(reach.TrimPowders).Select(reach.TrimTests)],
            [.. Recipes.Where(recipe => reach.Buildings.Contains(recipe.Factory) && reach.CanRun(recipe))],
            [.. Factions.Where(faction => played.Contains(faction.Id)).Select(Offered).Select(reach.TrimFaction).Select(faction => WithNeeds(faction, living, reach.Goods, hasAir: world?.Air == null, isCold: world?.Warmth != null)).Select(WithTiers).Select(WithTechnologies)],
            [.. Modes.Select(each => each.Id == chosen.Id ? chosen : WithoutContent(each))],
            Environments);
    }

    /// <summary><paramref name="unit"/> without what its abilities would be in another Match mode, and so without what only that needs.</summary>
    private static UnitRecord WithoutSecondMeanings(UnitRecord unit) => unit.Hero is HeroRecord hero && hero.Abilities.Any(ability => ability.WithoutCombat != null)
        ? unit with { Hero = new HeroRecord([.. hero.Abilities.Select(ability => ability with { WithoutCombat = null })]) }
        : unit;

    /// <summary>A <paramref name="mode"/> the match isn't played in, without the content only it uses.</summary>
    private static MatchModeRecord WithoutContent(MatchModeRecord mode) => mode with
    {
        Buildings = [],
        OpeningGoods = [],
        Roads = null,
        Carts = null,
        Power = null,
        Tiers = null,
        Research = null,
        Workshops = null,
        People = null,
        Batteries = null,
        Hurt = null,
        Supply = null,
        Events = null,
        Economy = mode.Economy is EconomyRecord economy ? economy with { Land = null } : null,
        Glades = null,
    };

    /// <summary>
    /// The ids found so far. A Unit or building found adds every id its record names, so that the narrowed
    /// definitions pass the same checks as the whole catalogue.
    /// </summary>
    private sealed class Reach(MatchDefinitions all, HashSet<DefinitionId> mapGoods, HashSet<DefinitionId>? runnable)
    {
        public HashSet<DefinitionId> MapGoods => mapGoods;
        public HashSet<DefinitionId> Goods { get; } = [];
        public HashSet<DefinitionId> Units { get; } = [];
        public HashSet<DefinitionId> Buildings { get; } = [];

        /// <summary>True when <paramref name="recipe"/> can run in the match; every one can when nothing says which.</summary>
        public bool CanRun(FactoryRecipeRecord recipe) => runnable == null || runnable.Contains(recipe.Id);

        public void AddFaction(FactionRecord faction)
        {
            AddGoods(Goods, faction.OpeningGoods);
            AddGood(Goods, faction.Wreckage?.Good);
            AddGood(Goods, faction.Oaths?.Good);
            AddGood(Goods, faction.UnusedGoodsBecome);
            foreach (OpeningUnits opening in faction.OpeningUnits)
            {
                AddUnit(opening.Unit);
            }

            foreach (FittingPair pair in faction.Neighbours?.Fitting ?? [])
            {
                AddBuilding(pair.One);
                AddBuilding(pair.Other);
            }

            AddBuilding(faction.Hq);
            foreach (DefinitionId building in faction.Buildings.Where(HasWork))
            {
                AddBuilding(building);
            }
        }

        /// <summary><paramref name="faction"/> with only the buildings that have work in the match, and an Upkeep and a Bot plan that name only those and what was found; a Bot skips the rest anyway.</summary>
        public FactionRecord TrimFaction(FactionRecord faction)
        {
            BotPlanRecord plan = faction.BotPlan;
            DefinitionId[] offered = [.. faction.Buildings.Where(HasWork)];
            return faction with
            {
                Upkeep = faction.Upkeep is UpkeepRecord upkeep && Goods.Contains(upkeep.Good) && (upkeep.OtherGood is not DefinitionId other || Goods.Contains(other)) ? upkeep : null,
                Buildings = [.. offered],
                BotPlan = plan with
                {
                    Opening = [.. plan.Opening.Where(offered.Contains)],
                    Expansions = [.. plan.Expansions.Where(expansion => offered.Contains(expansion.Building) && HasAll(Goods, expansion.MinStockpile))],
                    StaffFirst = [.. plan.StaffFirst.Where(Goods.Contains)],
                    ScarceGoods = [.. plan.ScarceGoods.Where(scarce => Goods.Contains(scarce.Good) && (scarce.ComparedTo is not DefinitionId other || Goods.Contains(other)))],
                },
            };
        }

        /// <summary>
        /// <paramref name="unit"/> gathering only what was found. Workers can gather the Raw resources of every
        /// world, which must not bring those of the others into the match.
        /// </summary>
        public UnitRecord TrimGathering(UnitRecord unit) =>
            unit.Gathering is GatheringRecord gathering && (gathering.Salvages.Count > 0 || !gathering.Goods.All(Goods.Contains))
                ? unit with { Gathering = gathering with { Goods = [.. gathering.Goods.Where(Goods.Contains), .. gathering.Salvages.Where(mapGoods.Contains)], Salvages = [] } }
                : unit;

        /// <summary>
        /// <paramref name="building"/> with a crew of the Units that were found, without which it needs none. The
        /// buildings all Factions share list everyone's Workers, which must not bring those of the others into the match.
        /// </summary>
        public BuildingRecord TrimCrew(BuildingRecord building)
        {
            if (building.Crew is not CrewRecord crew || crew.Members.All(member => Units.Contains(member.Unit)))
            {
                return building;
            }

            CrewMemberRecord[] members = [.. crew.Members.Where(member => Units.Contains(member.Unit))];
            return members.Length > 0 ? building with { Crew = crew with { Members = [.. members] } } : building with { Crew = null, Places = 0 };
        }

        /// <summary><paramref name="building"/> testing only what was found: what no Faction here has for itself isn't brought into the match for that.</summary>
        public BuildingRecord TrimTests(BuildingRecord building) => building.Study is not { Tests.Count: > 0 } study ? building
            : building with { Study = study with { Tests = [.. study.Tests.Where(test => Goods.Contains(test.Good))] } };

        /// <summary><paramref name="building"/> with only the powders that were found: they are what a Side has anyway, and bring no Good into the match.</summary>
        public BuildingRecord TrimPowders(BuildingRecord building) => building.KnowHow is { RockCharge: RockChargeRecord charge } knowHow
            ? building with { KnowHow = knowHow with { RockCharge = charge with { Powders = [.. charge.Powders.Where(powder => Goods.Contains(powder.Good))] } } }
            : building;

        /// <summary>False for a factory none of whose recipes can run in the match.</summary>
        public bool HasWork(DefinitionId building) => all.RecipesOf(building) is not { Count: > 0 } recipes || recipes.Any(CanRun);

        public void AddUnit(DefinitionId id)
        {
            if (!Units.Add(id))
            {
                return;
            }

            UnitRecord unit = all.GetUnit(id);
            AddGoods(Goods, unit.BuildCost);
            AddGood(Goods, unit.Weapon?.Magazine?.Good);
            AddUnits(unit.Aura?.Units ?? []);
            foreach (AbilityRecord ability in unit.Hero?.Abilities ?? [])
            {
                Goods.UnionWith(GoodsNamedBy(ability.Effect));
                AddUnits(UnitsNamedBy(ability.Effect));
                foreach (DefinitionId building in BuildingsNamedBy(ability.Effect))
                {
                    AddBuilding(building);
                }
            }
        }

        private void AddUnits(IEnumerable<DefinitionId> ids)
        {
            foreach (DefinitionId id in ids)
            {
                AddUnit(id);
            }
        }

        public void AddBuilding(DefinitionId id)
        {
            if (!Buildings.Add(id))
            {
                return;
            }

            BuildingRecord building = all.GetBuilding(id);
            AddGoods(Goods, building.Cost);
            AddGoods(Goods, building.Study?.Greater?.Cost ?? []);
            AddGood(Goods, building.StationGood);
            AddGood(Goods, building.KnowHow?.Catcher?.Good);
            AddGood(Goods, building.KnowHow?.Crop?.Good);
            AddGood(Goods, building.DeliveryGood);
            AddGood(Goods, building.RearmGood);
            AddGood(Goods, building.WeaponGood);
            AddGood(Goods, building.Care?.Remedy?.Good);
            AddGood(Goods, building.AirSupply?.Good);
            AddGood(Goods, building.KnowHow?.RockCharge?.Leaves.Good);
            foreach (FactoryRecipeRecord recipe in all.RecipesOf(id).Where(CanRun))
            {
                AddGoods(Goods, recipe.Outputs);
                AddGoods(Goods, recipe.Inputs);
                AddGood(Goods, recipe.OnDeposit);
            }

            AddUnits(building.Produces);
            foreach (RetrainRecord change in building.Retrains)
            {
                AddGoods(Goods, change.Cost);
                AddGoods(Goods, change.Refund);
                AddUnits([change.From, change.To]);
            }

            if (building.Arrivals is ArrivalRecord arrivals)
            {
                AddUnit(arrivals.Unit);
                AddGood(Goods, arrivals.Price?.Cost.Good);
            }

            if (building.HeroHome is HeroHomeRecord home)
            {
                AddGoods(Goods, home.ReviveCost);
                AddUnit(home.Hero);
            }
        }
    }

    private static bool HasAll(HashSet<DefinitionId> goods, GoodAmounts amounts)
    {
        foreach (GoodAmount amount in amounts)
        {
            if (!goods.Contains(amount.Good))
            {
                return false;
            }
        }

        return true;
    }
}
