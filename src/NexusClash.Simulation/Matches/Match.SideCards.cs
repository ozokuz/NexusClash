using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Cards that work for a whole Side and its Branches, whatever they came from, and the one place that says how several effects on the same thing combine:
/// <list type="bullet">
/// <item>Thousandths of a cost, of Heroes and cards alike, are multiplied: two that halve it leave a quarter (<see cref="CostPerMilleOf"/>).</item>
/// <item>Goods that aren't needed add up (<see cref="InputsOf"/>).</item>
/// <item>Of several that let a Side do something, such as to go on at an empty Deposit, the best one counts: the fastest work at an empty Deposit (<see cref="EmptyDepositSpeedOf"/>), the shortest folding, the longest head start, the longest delay of a sale.</item>
/// <item>What the holder of a Share gets for it is raised by each card in turn, as costs are (<see cref="SharePriceOf"/>).</item>
/// <item>Brands on the same Good each take their part of the sale, together no more than all of it (<see cref="BrandShareOf"/>).</item>
/// <item>Of several named Raw resources that could stand in, that of the card played first goes first.</item>
/// <item>Rival neighbours either count or don't, and each card that runs factories without a crew has places of its own.</item>
/// </list>
/// A card counts once however often a Side has it, for as an owner it gives up any licence.
/// </summary>
public sealed partial class Match
{
    /// <summary>True when <paramref name="card"/> works for <paramref name="side"/> now: it is on that Side, its owner or another Branch of that one.</summary>
    private bool WorksFor(CardInPlay card, SideId side) =>
        card.Target.Side is SideId target && OwnerOf(target) == OwnerOf(side) && card.WorksAt(_tick);

    /// <summary>True while a card with an effect of type <typeparamref name="T"/> works for <paramref name="side"/>, however many of them.</summary>
    private bool HasEffect<T>(SideId side)
        where T : CardEffect
    {
        foreach (T _ in EffectsFor<T>(side))
        {
            return true;
        }

        return false;
    }

    /// <summary>Every effect of type <typeparamref name="T"/> of the cards that work for <paramref name="side"/> now, in the order they were played.</summary>
    private IEnumerable<T> EffectsFor<T>(SideId side)
        where T : CardEffect
    {
        foreach (CardInPlay card in _cards)
        {
            if (WorksFor(card, side) && CardRecordOf(card.Card).EffectOf<T>() is T effect)
            {
                yield return effect;
            }
        }
    }

    /// <summary>What <paramref name="side"/> pays of <paramref name="cost"/>, at <paramref name="building"/> when it is paid there, in thousandths of the usual: all of them unless its own Hero or a card lowers it.</summary>
    private int CostPerMilleOf(SideId side, LoweredCost cost, BuildingState? building = null)
    {
        int perMille = HeroCostPerMilleOf(side, cost, building);
        foreach (CardInPlay card in _cards)
        {
            if (!WorksFor(card, side))
            {
                continue;
            }

            foreach (CardEffect effect in CardRecordOf(card.Card).Effects)
            {
                perMille = effect is LowerSideCost lower && lower.Cost == cost ? perMille * lower.PerMille / 1000 : perMille;
            }
        }

        return perMille;
    }

    /// <summary>What a batch of <paramref name="recipe"/> needs at <paramref name="building"/>: its inputs without those a card of its Side waives.</summary>
    internal GoodAmounts InputsOf(BuildingState building, FactoryRecipeRecord recipe) => InputsOf(building.Side, recipe);

    /// <summary>What a batch of <paramref name="recipe"/> needs in any building of <paramref name="side"/>.</summary>
    internal GoodAmounts InputsOf(SideId side, FactoryRecipeRecord recipe)
    {
        GoodAmounts inputs = recipe.Inputs;
        foreach (CardInPlay card in _cards)
        {
            inputs = WorksFor(card, side) ? CardRecordOf(card.Card).InputsLeftOf(recipe, inputs) : inputs;
        }

        return inputs;
    }

    /// <summary>How fast Workers of <paramref name="side"/> go on at a Deposit that is empty, as a share of their speed there; 0 when they don't.</summary>
    internal float EmptyDepositSpeedOf(SideId side)
    {
        int best = 0;
        foreach (CardInPlay card in _cards)
        {
            if (WorksFor(card, side) && CardRecordOf(card.Card).EffectOf<DigEmptyDeposits>() is DigEmptyDeposits dig)
            {
                best = SimMath.Max(best, dig.SpeedPerMille);
            }
        }

        return best / 1000f;
    }

    /// <summary>Whether <paramref name="card"/> does anything for anybody with the rules, the Map and the Factions of this match. Every effect a card on a Side can have has a line here.</summary>
    internal bool IsOfUse(CardRecord card)
    {
        foreach (CardEffect effect in card.Effects)
        {
            bool isOfUse = effect switch
            {
                WaiveInputs waived => Definitions.Recipes.Any(waived.Changes),
                DigEmptyDeposits => _deposits.Exists(deposit => deposit.Kind != DepositKind.Steady),
                LowerSideCost lower => lower.Cost switch
                {
                    LoweredCost.Interest => Mode.Economy?.Debt != null,
                    LoweredCost.DebtInWorth => Mode.Economy is { Debt: not null, Worth: not null },
                    LoweredCost.Freight => Mode is { Logistics: LogisticsKind.FreightedStockpile, Economy.Freight: not null },
                    LoweredCost.ContractPenalty => ContractRules != null,
                    LoweredCost.Smoke => NeighbourhoodRules != null,
                    _ => true,
                },
                WelcomeRivalNeighbours => NeighbourhoodRules != null,
                DelaySales or BrandGood => _market != null,
                ReplaceRawGoods => Definitions.Recipes.Any(recipe => ReplaceRawGoods.IsOfUse(recipe, Definitions)),
                HearNewsEarly => HasShocks || ContractRules != null || (TraderRules != null && _landings.Count > 0),
                RunWithoutCrew => MatchFormats.Sides(Settings.Format).Any(side => FactionOf(side) is FactionRecord faction
                    && faction.Buildings.Any(id => Definitions.GetBuilding(id) is { } building && RunWithoutCrew.MayRun(building) && Definitions.CrewOf(faction, id) != null)),
                FoldBuildings => LandRules != null,
                RaiseHeldSharePrice => Mode.Economy?.Shares != null,
                _ => false,
            };
            if (isOfUse)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Has the Workers of <paramref name="side"/> and its Branches that stand idle at their Station look for a Deposit again, as a card may let them go on at an empty one.</summary>
    private void SendIdleWorkersBack(SideId side)
    {
        if (EmptyDepositSpeedOf(side) <= 0f)
        {
            return;
        }

        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && OwnerOf(unit.Side) == OwnerOf(side) && unit.Gathering is { Phase: GatheringPhase.Idle, Station.IsNone: false } && !HasCurrentOrder(unit))
            {
                MoveToNextDepositOrIdle(unit);
            }
        }
    }
}
