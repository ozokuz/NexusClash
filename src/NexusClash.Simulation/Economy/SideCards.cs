using System.Collections.Generic;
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

    private static SideId OwnerOf(MatchView view, SideId side) => view.SideOf(side)?.Owner ?? side;
}
