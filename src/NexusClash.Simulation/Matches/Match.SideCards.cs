using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Cards that work for a whole Side and its Branches, whatever they came from, the technologies it knows, which do the same things, and the one place that says how several effects on the same thing combine:
/// <list type="bullet">
/// <item>Thousandths of a cost, of Heroes and cards alike, are multiplied: two that halve it leave a quarter (<see cref="CostPerMilleOf"/>).</item>
/// <item>Goods that aren't needed add up (<see cref="InputsOf"/>).</item>
/// <item>What buildings make beside the rest adds up (<see cref="OutputsOf"/>).</item>
/// <item>Of several that let a Side do something, such as to go on at an empty Deposit, the best one counts: the fastest work at an empty Deposit (<see cref="EmptyDepositSpeedOf"/>), the shortest folding, the longest head start, the longest delay of a sale.</item>
/// <item>What the holder of a Share gets for it is raised by each card in turn, as costs are (<see cref="SharePriceOf"/>).</item>
/// <item>Brands on the same Good each take their part of the sale, together no more than all of it (<see cref="BrandShareOf"/>).</item>
/// <item>Of several medals for a Good the best one counts (<see cref="MedalPerMilleOf"/>).</item>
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

    /// <summary>Every effect of type <typeparamref name="T"/> that works for <paramref name="side"/> now: of cards in the order they were played, then of the technologies it knows.</summary>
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

        foreach (CardEffect learned in LearnedBy(side))
        {
            if (learned is T effect)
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
                perMille = effect is LowerSideCost lower ? lower.Lower(cost, perMille) : perMille;
            }
        }

        foreach (CardEffect effect in LearnedBy(side))
        {
            perMille = effect is LowerSideCost lower ? lower.Lower(cost, perMille) : perMille;
        }

        return perMille;
    }

    /// <summary>What a batch of <paramref name="recipe"/> needs at <paramref name="building"/>: its inputs without those a card of its Side waives, and with what a shock has it burn, unless it is covered. On hot ground it needs no fuel.</summary>
    internal GoodAmounts InputsOf(BuildingState building, FactoryRecipeRecord recipe) => WithoutHeat(building, recipe, InputsOf(building.Side, recipe, CardOn<WorkThroughShocks>(building) != null));

    /// <summary>What a batch of <paramref name="recipe"/> needs in any building of <paramref name="side"/>, or in one that is covered from shocks.</summary>
    internal GoodAmounts InputsOf(SideId side, FactoryRecipeRecord recipe, bool isCovered = false)
    {
        GoodAmounts inputs = recipe.Inputs;
        foreach (CardInPlay card in _cards)
        {
            inputs = WorksFor(card, side) ? CardRecordOf(card.Card).InputsLeftOf(recipe, inputs) : inputs;
        }

        foreach (CardEffect effect in LearnedBy(side))
        {
            inputs = effect is WaiveInputs waive ? waive.LeftOf(recipe, inputs) : inputs;
        }

        foreach (CardInPlay card in _cards)
        {
            inputs = !isCovered && card.Target == default && card.WorksAt(_tick) && CardRecordOf(card.Card).EffectOf<BurnMore>() is BurnMore more ? more.AddTo(inputs, recipe.Outputs) : inputs;
        }

        return inputs;
    }

    /// <summary>How fast Workers of <paramref name="side"/> go on at a Deposit that is empty, as a share of their speed there; 0 when they don't.</summary>
    internal float EmptyDepositSpeedOf(SideId side)
    {
        int best = ResearchOf(side)?.EmptyDepositPerMille ?? 0;
        foreach (CardInPlay card in _cards)
        {
            if (WorksFor(card, side) && CardRecordOf(card.Card).EffectOf<DigEmptyDeposits>() is DigEmptyDeposits dig)
            {
                best = SimMath.Max(best, dig.SpeedPerMille);
            }
        }

        return best / 1000f;
    }

    /// <summary>Whether <paramref name="card"/> does anything for anybody with the rules, the Map and the Factions of this match.</summary>
    internal bool IsOfUse(CardRecord card)
    {
        MatchFacts facts = FactsFor([.. MatchFormats.Sides(Settings.Format).Select(FactionOf)]);
        return card.Effects.Any(effect => effect.IsOfUse(facts));
    }

    private bool HasDepositsThatRunOut => _deposits.Any(deposit => deposit.Kind != DepositKind.Steady);

    /// <summary>All of <see cref="MatchFacts"/> that can change during a match, as one number: what was worked out from them holds until it is another.</summary>
    private int FactsNow => (HasDepositsThatRunOut ? 1 : 0) | (_landings.Count > 0 ? 2 : 0) | (HasShocks ? 4 : 0) | (HasSettlements ? 8 : 0) | (HasGlades ? 16 : 0);

    private MatchFacts FactsFor(IReadOnlyList<FactionRecord> factions) =>
        new(Definitions, Mode, factions, Settings.Map, HasDepositsThatRunOut, _landings.Count > 0, HasShocks, _sides.Count, HasGlades, HasSettlements);

    /// <summary>Whether a Side can meet a Glade that a Camp answers. Where Survey parties are called nobody is at its edge or lives in it, so what is about that is of no use there.</summary>
    private bool HasGlades => GladeRules?.Camp != null && _glades.Count > 0;

    /// <summary>Whether neutral peoples live on the Map, without whom nobody needs an envoy.</summary>
    private bool HasSettlements => _peoples.Count > 0;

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
