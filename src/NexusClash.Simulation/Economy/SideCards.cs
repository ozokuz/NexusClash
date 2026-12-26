using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Economy;

/// <summary>What the cards on a whole Side change, worked out from a <see cref="MatchView"/> alone, so that the HUD of a LAN Guest knows it too. The match itself asks in Match.SideCards.cs.</summary>
public static class SideCards
{
    /// <summary>The cards that work for <paramref name="side"/> now, as far as the viewer knows: its own, and those of its owner and the other Branches of that one.</summary>
    public static IEnumerable<CardRecord> WorkingFor(MatchView view, EconomyRecord? economy, SideId side)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        foreach (CardView card in view.Cards)
        {
            if (card.IsWorking && card.Target.Side is SideId target && OwnerOf(view, target) == OwnerOf(view, side) && economy?.FindCard(card.Card) is CardRecord record)
            {
                yield return record;
            }
        }
    }

    /// <summary><paramref name="recipe"/> as <paramref name="side"/> runs it: without the inputs its cards waive.</summary>
    public static FactoryRecipeRecord RecipeFor(MatchView view, EconomyRecord? economy, SideId side, FactoryRecipeRecord recipe)
    {
        System.ArgumentNullException.ThrowIfNull(recipe);
        foreach (CardRecord card in WorkingFor(view, economy, side))
        {
            recipe = recipe with { Inputs = card.InputsLeftOf(recipe, recipe.Inputs) };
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
            perMille = card.EffectOf<RaiseHeldSharePrice>() is RaiseHeldSharePrice raise ? perMille * raise.PerMille / 1000 : perMille;
        }

        return prices.HeldAt(perMille);
    }

    /// <summary>
    /// What <paramref name="side"/> gets for selling <paramref name="amount"/> of <paramref name="good"/> with <paramref name="pricedShelf"/> of them on the Shelf, after the fee and what rivals with a brand take.
    /// It sells first what it didn't make itself, which brings no more than it cost once a card had to do with the price; a card that delays its sales has the others bring more.
    /// </summary>
    public static Credits EarnedBy(MatchView view, EconomyRecord economy, SideId side, GoodRecord good, int pricedShelf, int amount)
    {
        System.ArgumentNullException.ThrowIfNull(good);
        System.ArgumentNullException.ThrowIfNull(economy);
        BoughtSale? bought = view.SideOf(side)?.Books?.Bought.FirstOrDefault(sale => sale.Good == good.Id);
        int first = SimMath.Min(amount, bought?.Amount ?? 0);
        Credits earned = first == 0 ? default
            : bought!.Brings.Count > 0 ? bought.Brings[first - 1]
            : MarketPrices.EarnedBy(good, pricedShelf, first, economy.SaleFeePerMille);
        int late = Has<DelaySales>(view, economy, side) ? amount - first : 0;
        earned += MarketPrices.EarnedLateBy(good, pricedShelf + first, amount - first - late, late, economy.SaleFeePerMille);
        return earned - BrandShareOf(view, economy, side, good.Id, earned);
    }

    /// <summary>What rivals with a brand get of the <paramref name="earned"/> that <paramref name="seller"/> gets for <paramref name="good"/> on the Market.</summary>
    public static Credits BrandShareOf(MatchView view, EconomyRecord economy, SideId seller, DefinitionId good, Credits earned)
    {
        long taken = 0;
        foreach (CardView card in view.Cards)
        {
            if (card.Named == good && card.Target.Side is SideId owner && view.SideOf(owner)?.Team != view.SideOf(seller)?.Team && economy.FindCard(card.Card)?.EffectOf<BrandGood>() is BrandGood brand)
            {
                taken += SimMath.Min(earned.Hundredths - taken, earned.Hundredths * brand.PerMille / 1000);
            }
        }

        return new Credits(taken);
    }

    /// <summary>What <paramref name="side"/> pays of <paramref name="cost"/> by its cards alone, in thousandths of the usual. A Hero of its own may lower it further.</summary>
    public static int CostPerMilleOf(MatchView view, EconomyRecord? economy, SideId side, LoweredCost cost)
    {
        int perMille = 1000;
        foreach (CardRecord card in WorkingFor(view, economy, side))
        {
            foreach (CardEffect effect in card.Effects)
            {
                perMille = effect is LowerSideCost lower && lower.Cost == cost ? perMille * lower.PerMille / 1000 : perMille;
            }
        }

        return perMille;
    }

    /// <summary>True while a card with an effect of type <typeparamref name="T"/> works for <paramref name="side"/>.</summary>
    public static bool Has<T>(MatchView view, EconomyRecord? economy, SideId side)
        where T : CardEffect => WorkingFor(view, economy, side).Any(card => card.EffectOf<T>() != null);

    private static SideId OwnerOf(MatchView view, SideId side) => view.SideOf(side)?.Owner ?? side;
}
