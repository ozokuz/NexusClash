using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Economy;

/// <summary>What a building and the new one beside it would do to each other.</summary>
public enum NeighbourEffectKind
{
    /// <summary>It makes a Good the new one uses, and becomes its good neighbour.</summary>
    HelpsNew,

    /// <summary>The new one makes a Good it uses, and becomes its good neighbour.</summary>
    HelpedByNew,

    /// <summary>Its chimney slows the new one.</summary>
    SmokesNew,

    /// <summary>The new one's chimney slows it.</summary>
    SmokedByNew,

    /// <summary>It is another Side's, and could sell the new one a Good over the fence.</summary>
    CouldSellToNew,

    /// <summary>It is another Side's, and could buy a Good from the new one over the fence.</summary>
    CouldBuyFromNew,
}

/// <summary>One effect across the edge between <paramref name="Building"/> and the new one; without a <paramref name="Good"/> for smoke.</summary>
public readonly record struct NeighbourEffect(EntityId Building, NeighbourEffectKind Kind, DefinitionId? Good = null)
{
    /// <summary>True for smoke, whichever way it goes.</summary>
    public bool IsBad => Kind is NeighbourEffectKind.SmokesNew or NeighbourEffectKind.SmokedByNew;
}

/// <summary>
/// What placing a building would do across each edge it would share, worked out from a <see cref="MatchView"/> alone, so that a LAN Guest's preview
/// knows it too. Construction sites and closed buildings count as if they were done, since they will be; one that is being taken down doesn't. Of
/// another Side's factory with several recipes nobody knows which it runs, so the forecast says nothing of what it makes or uses.
/// </summary>
public static class NeighbourhoodForecast
{
    /// <summary>The effects of <paramref name="side"/>'s <paramref name="definition"/> with its footprint centred on <paramref name="position"/>; none in a mode without such rules.</summary>
    public static ValueList<NeighbourEffect> Of(
        MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, DefinitionId definition, Vector3 position, BuildRotation rotation)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        if (definitions.ModeOrDefault(settings.Mode).Economy is not { Neighbourhood: NeighbourhoodRecord rule } economy || !definitions.HasBuilding(definition))
        {
            return [];
        }

        BuildingRecord record = definitions.GetBuilding(definition);
        NavFootprint ground = new(position, BuildGrid.FootprintOf(record, rotation));
        FactoryRecipeRecord? recipe = DepositSites.RecipeAt(view, definitions, settings, definition, position, new BuildPlacement(0, 0, rotation));
        recipe = recipe != null ? SideCards.RecipeFor(view, economy, side, recipe) : null;
        Plot added = new(EntityId.None, side, record, recipe, ground);
        List<Plot> all = [.. view.Buildings.Where(building => building.IsDeconstructing != true).Select(building => PlotOf(view, definitions, economy, building)), added];

        List<NeighbourEffect> effects = [];
        ValueList<GoodNeighbour> own = GoodNeighboursOf(added, all, rule, WelcomesRivals(side));
        bool WelcomesRivals(SideId owner) => SideCards.Has<WelcomeRivalNeighbours>(view, economy, owner);
        foreach (Plot plot in all.Where(added.Touches))
        {
            foreach (GoodNeighbour neighbour in own.Where(neighbour => neighbour.Building == plot.Id))
            {
                effects.Add(new NeighbourEffect(plot.Id, NeighbourEffectKind.HelpsNew, neighbour.Good));
            }

            bool isWelcome = plot.Side == side || (plot.Side != SideId.Neutral && WelcomesRivals(plot.Side));
            if (isWelcome)
            {
                foreach (GoodNeighbour neighbour in GoodNeighboursOf(plot, all, rule, WelcomesRivals(plot.Side)).Where(neighbour => neighbour.Building.IsNone))
                {
                    effects.Add(new NeighbourEffect(plot.Id, NeighbourEffectKind.HelpedByNew, neighbour.Good));
                }
            }

            if (plot.Side != side && rule.TradesOverTheFence && plot.Side != SideId.Neutral)
            {
                AddTrades(effects, definitions, plot, NeighbourEffectKind.CouldSellToNew, plot.Makes, added.Uses);
                AddTrades(effects, definitions, plot, NeighbourEffectKind.CouldBuyFromNew, added.Makes, plot.Uses);
            }

            bool Bothers(Plot chimney) => chimney.Side == plot.Side || !WelcomesRivals(plot.Side);
            if (record.MindsSmoke && plot.Record.HasChimney && (plot.Side == side || !WelcomesRivals(side)))
            {
                effects.Add(new NeighbourEffect(plot.Id, NeighbourEffectKind.SmokesNew));
            }

            if (record.HasChimney && plot.Record.MindsSmoke && Bothers(added) && !all.Any(other => other != added && other.Record.HasChimney && Bothers(other) && other.Touches(plot)))
            {
                effects.Add(new NeighbourEffect(plot.Id, NeighbourEffectKind.SmokedByNew));
            }
        }

        return [.. effects];
    }

    private static ValueList<GoodNeighbour> GoodNeighboursOf(Plot user, List<Plot> all, NeighbourhoodRecord rule, bool welcomesRivals) => GoodNeighbours.Among(
        all.Where(plot => (welcomesRivals || plot.Side == user.Side) && plot.Touches(user)).Select(plot => (plot.Id, plot.Makes)), user.Uses, rule.MostGoodNeighbours);

    private static void AddTrades(
        List<NeighbourEffect> effects, MatchDefinitions definitions, Plot plot, NeighbourEffectKind kind, GoodAmounts made, GoodAmounts used)
    {
        foreach (GoodAmount input in used)
        {
            if (made[input.Good] > 0 && definitions.GetGood(input.Good).IsOnMarket)
            {
                effects.Add(new NeighbourEffect(plot.Id, kind, input.Good));
            }
        }
    }

    private static Plot PlotOf(MatchView view, MatchDefinitions definitions, EconomyRecord economy, BuildingView building)
    {
        ValueList<FactoryRecipeRecord> recipes = definitions.RecipesOf(building.Definition);
        FactoryRecipeRecord? recipe = building.Detail?.AutomaticFactory?.Recipe is DefinitionId id && definitions.TryGetRecipe(id, out FactoryRecipeRecord? known) ? known
            : recipes.Count == 1 ? recipes[0]
            : null;
        recipe = recipe != null ? SideCards.RecipeFor(view, economy, building.Side, recipe) : null;
        return new Plot(building.Id, building.Side, definitions.GetBuilding(building.Definition), recipe, new NavFootprint(building.Position, building.Footprint));
    }

    /// <summary>One building as the forecast counts it; the new one has no id yet.</summary>
    private sealed record Plot(EntityId Id, SideId Side, BuildingRecord Record, FactoryRecipeRecord? Recipe, NavFootprint Ground)
    {
        public GoodAmounts Makes => GoodNeighbours.MadeBy(Record, Recipe);

        public GoodAmounts Uses => Record.IsAutomaticFactory && Recipe != null ? Recipe.Inputs : default;

        public bool Touches(Plot other) => Id != other.Id && BuildGridTouch.Touches(Ground.Center, Ground.Size, other.Ground.Center, other.Ground.Size);
    }
}
