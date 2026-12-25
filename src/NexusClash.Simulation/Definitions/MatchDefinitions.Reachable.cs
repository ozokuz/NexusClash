using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>Narrows a catalogue of every Faction to what one match can use.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>
    /// The definitions a match between <paramref name="factions"/> needs, each list still in its authored
    /// order: those Factions (the first one when none is named), and every Good, Unit, building and recipe
    /// they open with, place, make, bring, Retrain into, crew with, house as a Hero or name in an ability,
    /// directly or through each other. The <paramref name="mapGoods"/> stay too: the Raw resources the
    /// Map's Deposits hold, whoever uses them, and what the <paramref name="mode"/> adds: its buildings, but a Resource Station only for the
    /// <paramref name="mapGoods"/>, the Goods its Charters cost, and with a Market every Good that can be traded, which can then be gathered
    /// too though nobody here makes or uses it. A recipe for a Deposit of a Good the Map has none of goes, with what only it uses. So does every Match mode and Environment. What a Bot plan names besides is
    /// dropped from the plan, and a Raw resource only a Worker's gathering names is dropped from its gathering.
    /// A Faction's Upkeep only counts in a <paramref name="mode"/> with an economy, and is dropped in any other when nothing else needs its Good.
    /// </summary>
    public MatchDefinitions ReachableBy(IReadOnlyCollection<DefinitionId> factions, IEnumerable<DefinitionId> mapGoods, DefinitionId? mode = null)
    {
        ArgumentNullException.ThrowIfNull(factions);
        ArgumentNullException.ThrowIfNull(mapGoods);
        Reach reach = new(this, [.. mapGoods]);
        foreach (DefinitionId good in reach.MapGoods)
        {
            RequireGood(good, "the Map");
            reach.Goods.Add(good);
        }

        MatchModeRecord chosen = ModeOrDefault(mode);
        bool hasEconomy = chosen.Economy != null;
        if (hasEconomy)
        {
            reach.Goods.UnionWith(Goods.Where(good => good.IsOnMarket).Select(good => good.Id));
        }

        // The Factions already list the mode's buildings when these definitions are as the mode plays them.
        HashSet<DefinitionId> withoutDeposit = [.. chosen.Buildings.Where(id => GetBuilding(id).StationGood is DefinitionId good && !reach.MapGoods.Contains(good))];
        chosen = chosen with { Buildings = [.. chosen.Buildings.Except(withoutDeposit)] };
        FactionRecord Offered(FactionRecord faction) => faction with { Buildings = [.. faction.Buildings.Except(withoutDeposit)] };
        HashSet<DefinitionId> played = [.. factions.Count > 0 ? factions : [Factions[0].Id]];
        foreach (DefinitionId id in played)
        {
            reach.AddFaction(HasFaction(id) ? Offered(GetFaction(id)) : throw new ArgumentException($"The match has no Faction \"{id}\".", nameof(factions)));
            AddGood(reach.Goods, hasEconomy ? GetFaction(id).Upkeep?.Good : null);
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
            [.. Units.Where(unit => reach.Units.Contains(unit.Id)).Select(reach.TrimGathering)],
            [.. Buildings.Where(building => reach.Buildings.Contains(building.Id))],
            [.. Recipes.Where(recipe => reach.Buildings.Contains(recipe.Factory) && reach.HasDepositFor(recipe))],
            [.. Factions.Where(faction => played.Contains(faction.Id)).Select(Offered).Select(reach.Trim)],
            [.. Modes.Select(each => each.Id == chosen.Id ? chosen : WithoutContent(each))],
            Environments);
    }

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
    private sealed class Reach(MatchDefinitions all, HashSet<DefinitionId> mapGoods)
    {
        public HashSet<DefinitionId> MapGoods => mapGoods;
        public HashSet<DefinitionId> Goods { get; } = [];
        public HashSet<DefinitionId> Units { get; } = [];
        public HashSet<DefinitionId> Buildings { get; } = [];

        /// <summary>True when <paramref name="recipe"/> can run somewhere on the Map: anywhere, or on a Deposit the Map has.</summary>
        public bool HasDepositFor(FactoryRecipeRecord recipe) => recipe.OnDeposit is not DefinitionId deposit || mapGoods.Contains(deposit);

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
            foreach (DefinitionId building in faction.Buildings)
            {
                AddBuilding(building);
            }
        }

        /// <summary><paramref name="faction"/> with an Upkeep and a Bot plan that name only what was found; a Bot skips the rest anyway.</summary>
        public FactionRecord Trim(FactionRecord faction)
        {
            BotPlanRecord plan = faction.BotPlan;
            return faction with
            {
                Upkeep = faction.Upkeep is UpkeepRecord upkeep && Goods.Contains(upkeep.Good) ? upkeep : null,
                BotPlan = plan with
                {
                    Opening = [.. plan.Opening.Where(Buildings.Contains)],
                    Expansions = [.. plan.Expansions.Where(expansion => Buildings.Contains(expansion.Building) && HoldsAll(expansion.MinStockpile))],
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
            foreach (FactoryRecipeRecord recipe in all.RecipesOf(id).Where(HasDepositFor))
            {
                AddGoods(Goods, recipe.Outputs);
                AddGoods(Goods, recipe.Inputs);
                AddGood(Goods, recipe.OnDeposit);
            }

            AddUnits(building.Produces);
            AddUnits(building.Crew?.Members.Select(member => member.Unit) ?? []);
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
