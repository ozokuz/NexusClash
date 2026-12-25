using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>Narrows a catalogue of every Faction to what one match can use.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>
    /// The definitions a match between <paramref name="factions"/> needs of these, as the <paramref name="mode"/> plays them (<see cref="PlayedIn"/>), each list still in its authored
    /// order: those Factions (the first one when none is named), and every Good, Unit, building and recipe
    /// they open with, place, make, bring, Retrain into, house as a Hero or name in an ability,
    /// directly or through each other. The <paramref name="mapGoods"/> stay too: the Raw resources the
    /// Map's Deposits hold, whoever uses them, and what the <paramref name="mode"/> adds: its buildings, but a Resource Station only for the
    /// <paramref name="mapGoods"/>, the Goods its Charters cost, and with a Market every Good that can be traded, which can then be gathered
    /// too though nobody here makes or uses it. A recipe for a Deposit of a Good the Map has none of goes, with what only it uses. So does every Match mode and Environment. What a Bot plan names besides is
    /// dropped from the plan, and a Raw resource only a Worker's gathering names is dropped from its gathering.
    /// A Faction's Upkeep only counts in a <paramref name="mode"/> with an economy, and is dropped in any other when nothing else needs its Goods.
    /// Of the recipes only those of <paramref name="mode"/> stay (the default mode when null), and a factory that has recipes but none in that
    /// mode and on that Map can't be placed. A Unit that nobody can have is dropped from the crews that would take it.
    /// </summary>
    public MatchDefinitions ReachableBy(IReadOnlyCollection<DefinitionId> factions, IEnumerable<DefinitionId> mapGoods, DefinitionId? mode = null)
    {
        ArgumentNullException.ThrowIfNull(factions);
        ArgumentNullException.ThrowIfNull(mapGoods);
        return PlayedIn(ModeOrDefault(mode)).NarrowedTo(factions, mapGoods, ModeOrDefault(mode));
    }

    private MatchDefinitions NarrowedTo(IReadOnlyCollection<DefinitionId> factions, IEnumerable<DefinitionId> mapGoods, MatchModeRecord chosen)
    {
        Reach reach = new(this, chosen, [.. mapGoods]);
        foreach (DefinitionId good in reach.MapGoods)
        {
            RequireGood(good, "the Map");
            reach.Goods.Add(good);
        }

        bool hasEconomy = chosen.Economy != null;
        if (hasEconomy)
        {
            reach.Goods.UnionWith(Goods.Where(good => good.IsOnMarket).Select(good => good.Id));
        }

        // The Factions already list the mode's buildings, as these definitions are as it plays them.
        HashSet<DefinitionId> withoutWork = [.. chosen.Buildings.Where(id => (GetBuilding(id).StationGood is DefinitionId good && !reach.MapGoods.Contains(good)) || !reach.HasWork(id))];
        chosen = chosen with { Buildings = [.. chosen.Buildings.Except(withoutWork)] };
        FactionRecord Offered(FactionRecord faction) => faction with { Buildings = [.. faction.Buildings.Except(withoutWork)] };
        HashSet<DefinitionId> played = [.. factions.Count > 0 ? factions : [Factions[0].Id]];
        foreach (DefinitionId id in played)
        {
            reach.AddFaction(HasFaction(id) ? Offered(GetFaction(id)) : throw new ArgumentException($"The match has no Faction \"{id}\".", nameof(factions)));
            AddGood(reach.Goods, hasEconomy ? GetFaction(id).Upkeep?.Good : null);
            AddGood(reach.Goods, hasEconomy ? GetFaction(id).Upkeep?.OtherGood : null);
        }

        foreach (DefinitionId building in chosen.Buildings)
        {
            reach.AddBuilding(building);
        }

        foreach (CharterRecord charter in chosen.Economy?.Land?.Charters ?? [])
        {
            AddGoods(reach.Goods, charter.Goods);
        }

        return new MatchDefinitions(
            Rules,
            BotTuning,
            [.. Goods.Where(good => reach.Goods.Contains(good.Id))],
            [.. Units.Where(unit => reach.Units.Contains(unit.Id)).Select(reach.TrimGathering).Select(WithoutSecondMeanings)],
            [.. Buildings.Where(building => reach.Buildings.Contains(building.Id)).Select(reach.TrimCrew)],
            [.. Recipes.Where(recipe => reach.Buildings.Contains(recipe.Factory) && reach.IsPlayed(recipe))],
            [.. Factions.Where(faction => played.Contains(faction.Id)).Select(Offered).Select(reach.TrimFaction)],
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
        Economy = mode.Economy is EconomyRecord economy ? economy with { Land = null } : null,
    };

    /// <summary>
    /// The ids found so far. A Unit or building found adds every id its record names, so that the narrowed
    /// definitions pass the same checks as the whole catalogue.
    /// </summary>
    private sealed class Reach(MatchDefinitions all, MatchModeRecord? mode, HashSet<DefinitionId> mapGoods)
    {
        public HashSet<DefinitionId> MapGoods => mapGoods;
        public HashSet<DefinitionId> Goods { get; } = [];
        public HashSet<DefinitionId> Units { get; } = [];
        public HashSet<DefinitionId> Buildings { get; } = [];

        /// <summary>
        /// True when <paramref name="recipe"/> is one of the match's mode (every one is without a mode) and can run
        /// somewhere on the Map: anywhere, or on a Deposit the Map has.
        /// </summary>
        public bool IsPlayed(FactoryRecipeRecord recipe) => mode == null
            || (recipe.IsPartOf(mode) && (recipe.OnDeposit is not DefinitionId deposit || mapGoods.Contains(deposit)));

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
                    Expansions = [.. plan.Expansions.Where(expansion => offered.Contains(expansion.Building) && HoldsAll(expansion.MinStockpile))],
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
            unit.Gathering is GatheringRecord gathering && !gathering.Goods.All(Goods.Contains)
                ? unit with { Gathering = gathering with { Goods = [.. gathering.Goods.Where(Goods.Contains)] } }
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

        /// <summary>False for a factory whose every recipe belongs to other modes or needs a Deposit the Map hasn't.</summary>
        public bool HasWork(DefinitionId building) => all.RecipesOf(building) is not { Count: > 0 } recipes || recipes.Any(IsPlayed);

        private void AddUnit(DefinitionId id)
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
            AddGood(Goods, building.StationGood);
            AddGood(Goods, building.DeliveryGood);
            AddGood(Goods, building.RearmGood);
            AddGood(Goods, building.WeaponGood);
            foreach (FactoryRecipeRecord recipe in all.RecipesOf(id).Where(IsPlayed))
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

        private bool HoldsAll(GoodAmounts amounts)
        {
            foreach (GoodAmount amount in amounts)
            {
                if (!Goods.Contains(amount.Good))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
