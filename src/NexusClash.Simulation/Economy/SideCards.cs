using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Economy;

/// <summary>What the cards on a whole Side change, worked out from a <see cref="MatchView"/> alone, so that the HUD of a LAN Guest knows it too. The match itself asks in Match.SideCards.cs.</summary>
public static class SideCards
{
    /// <summary>The cards that work for <paramref name="side"/> now, as far as the viewer knows: its own, and those of its owner and the other Branches of that one.</summary>
    public static IEnumerable<CardRecord> WorkingFor(MatchView view, EconomyRecord? economy, SideId side) => WorkingFor(view, id => economy?.FindCard(id), side);

    private static IEnumerable<CardRecord> WorkingFor(MatchView view, System.Func<DefinitionId, CardRecord?> find, SideId side)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        foreach (CardView card in view.Cards)
        {
            if (card.IsWorking && card.Target.Side is SideId target && view.OwnerOf(target) == view.OwnerOf(side) && find(card.Card) is CardRecord record)
            {
                yield return record;
            }
        }
    }

    /// <summary><paramref name="recipe"/> as <paramref name="side"/> runs it: without the inputs its cards waive, and with what they add.</summary>
    public static FactoryRecipeRecord RecipeFor(MatchView view, MatchModeRecord mode, SideId side, FactoryRecipeRecord recipe)
    {
        System.ArgumentNullException.ThrowIfNull(mode);
        return RecipeFor(view, id => FindCard(mode, id), side, recipe);
    }

    /// <summary>The same as far as the cards of the <paramref name="economy"/> go.</summary>
    public static FactoryRecipeRecord RecipeFor(MatchView view, EconomyRecord? economy, SideId side, FactoryRecipeRecord recipe) => RecipeFor(view, id => economy?.FindCard(id), side, recipe);

    private static CardRecord? FindCard(MatchModeRecord mode, DefinitionId id) => mode.Economy?.FindCard(id) ?? mode.Glades?.FindCard(id);

    private static FactoryRecipeRecord RecipeFor(MatchView view, System.Func<DefinitionId, CardRecord?> find, SideId side, FactoryRecipeRecord recipe)
    {
        System.ArgumentNullException.ThrowIfNull(recipe);
        foreach (CardRecord card in WorkingFor(view, find, side))
        {
            recipe = recipe with { Inputs = card.InputsLeftOf(recipe, recipe.Inputs), Outputs = card.OutputsWith(recipe.Factory, recipe.Outputs) };
        }

        return recipe;
    }

    /// <summary>What <paramref name="holder"/> has a Share for costs whoever takes it, null for an open one, at <paramref name="prices"/>. A gentleman's costs what any held one does.</summary>
    public static Credits SharePriceFrom(MatchView view, EconomyRecord? economy, SharePrices prices, SideId? holder)
    {
        if (holder is not SideId from)
        {
            return prices.Open;
        }

        int perMille = 1000;
        foreach (CardRecord card in WorkingFor(view, economy, from))
        {
            perMille = card.EffectOf<RaiseHeldSharePrice>()?.Raise(perMille) ?? perMille;
        }

        return prices.HeldAt(perMille);
    }

    /// <summary>
    /// What <paramref name="side"/> gets for selling <paramref name="amount"/> of <paramref name="good"/> with <paramref name="pricedShelf"/> of them on the Shelf, after the fee and what rivals with a brand take.
    /// It sells first what it didn't make itself, which brings no more than it cost once a card had to do with the price; a card that delays its sales has the others bring more.
    /// </summary>
    /// <param name="events">The Map events of the mode, which can give a Side a medal for a Good.</param>
    public static Credits EarnedBy(MatchView view, EconomyRecord economy, SideId side, GoodRecord good, int pricedShelf, int amount, MapEventsRecord? events = null)
    {
        System.ArgumentNullException.ThrowIfNull(good);
        System.ArgumentNullException.ThrowIfNull(economy);
        BoughtSale? bought = view.SideOf(side)?.Books?.Bought.FirstOrDefault(sale => sale.Good == good.Id);
        int first = SimMath.Min(amount, bought?.Amount ?? 0);
        Credits earned = first == 0 ? default
            : bought!.Brings.Count > 0 ? bought.Brings[first - 1]
            : MarketPrices.EarnedBy(good, pricedShelf, first, economy.SaleFeePerMille);
        int late = Has<DelaySales>(view, economy, side) ? amount - first : 0;
        earned += MedalGood.Raise(MarketPrices.EarnedLateBy(good, pricedShelf + first, amount - first - late, late, economy.SaleFeePerMille), MedalPerMilleOf(view, events, side, good.Id));
        return earned - BrandShareOf(view, economy, side, good.Id, earned);
    }

    /// <summary>What <paramref name="side"/> gets for a <paramref name="good"/> it made, in thousandths of the price: more than all with a medal for it.</summary>
    public static int MedalPerMilleOf(MatchView view, MapEventsRecord? events, SideId side, DefinitionId good)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        int best = 1000;
        foreach (CardView card in view.Cards)
        {
            if (card.Named == good && card.IsWorking && card.Target.Side is SideId target && view.OwnerOf(target) == view.OwnerOf(side) && events?.FindCard(card.Card)?.EffectOf<MedalGood>() is MedalGood medal)
            {
                best = SimMath.Max(best, medal.PerMille);
            }
        }

        return best;
    }

    /// <summary>What rivals with a brand get of the <paramref name="earned"/> that <paramref name="seller"/> gets for <paramref name="good"/> on the Market.</summary>
    public static Credits BrandShareOf(MatchView view, EconomyRecord economy, SideId seller, DefinitionId good, Credits earned)
    {
        Credits taken = default;
        foreach (CardView card in view.Cards)
        {
            if (card.Named == good && card.Target.Side is SideId owner && view.SideOf(owner)?.Team != view.SideOf(seller)?.Team && economy.FindCard(card.Card)?.EffectOf<BrandGood>() is BrandGood brand)
            {
                taken += brand.PartOf(earned, taken);
            }
        }

        return taken;
    }

    /// <summary>What <paramref name="side"/> pays of <paramref name="cost"/> by its cards alone, in thousandths of the usual. A Hero of its own may lower it further.</summary>
    public static int CostPerMilleOf(MatchView view, MatchModeRecord mode, SideId side, LoweredCost cost)
    {
        System.ArgumentNullException.ThrowIfNull(mode);
        int perMille = 1000;
        foreach (CardRecord card in WorkingFor(view, id => FindCard(mode, id), side))
        {
            foreach (CardEffect effect in card.Effects)
            {
                perMille = effect is LowerSideCost lower ? lower.Lower(cost, perMille) : perMille;
            }
        }

        return perMille;
    }

    /// <summary>True while a card with an effect of type <typeparamref name="T"/> works for <paramref name="side"/>.</summary>
    public static bool Has<T>(MatchView view, EconomyRecord? economy, SideId side)
        where T : CardEffect => WorkingFor(view, economy, side).Any(card => card.EffectOf<T>() != null);
}
