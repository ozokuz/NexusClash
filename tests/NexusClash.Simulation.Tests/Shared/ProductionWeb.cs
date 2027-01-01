using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// What a Faction can make on one world, from its Raw resources up. It works step by step: a
/// building counts once its cost can be paid, and a recipe once its building stands and its inputs can be had.
/// </summary>
internal sealed class ProductionWeb
{
    private readonly MatchDefinitions _definitions;
    private readonly MatchModeRecord _mode;
    private readonly DefinitionId[] _buildings;
    private readonly Func<DefinitionId, bool> _isOpen;
    private readonly HashSet<DefinitionId> _raw;
    private readonly HashSet<DefinitionId> _goods;

    /// <param name="definitions">The whole catalogue, so that nothing <see cref="MatchDefinitions.ReachableBy"/> leaves out is missed.</param>
    /// <param name="faction">Whose buildings may be placed, besides those of the mode.</param>
    /// <param name="mode">The Match mode.</param>
    /// <param name="raw">The Raw resources of the world.</param>
    /// <param name="bought">The Goods it buys.</param>
    /// <param name="isOpen">Which buildings and recipes count; all of them when null.</param>
    public ProductionWeb(MatchDefinitions definitions, FactionRecord faction, MatchModeRecord mode, IEnumerable<DefinitionId> raw, IEnumerable<DefinitionId> bought, Func<DefinitionId, bool>? isOpen = null)
    {
        _definitions = definitions;
        _mode = mode;
        _isOpen = isOpen ?? (_ => true);
        _buildings = [.. faction.Buildings.Union(mode.Buildings)];
        _raw = [.. raw];
        _goods = [.. _raw, .. bought];
        int before;
        do
        {
            before = _goods.Count;
            _goods.UnionWith(Crops);
            foreach (FactoryRecipeRecord recipe in Recipes.Where(CanRun))
            {
                _goods.UnionWith(Ids(recipe.Outputs));
            }
        }
        while (_goods.Count > before);
    }

    /// <summary>Every Good that can be had.</summary>
    public IReadOnlyCollection<DefinitionId> Goods => _goods;

    /// <summary>Every Good that is gathered or made here, and so never runs out.</summary>
    public IReadOnlyCollection<DefinitionId> Made => [.. _raw, .. Crops, .. Recipes.Where(CanRun).SelectMany(recipe => Ids(recipe.Outputs))];

    /// <summary>What grows in the fields that can be placed, where there is a Storm for it.</summary>
    private IEnumerable<DefinitionId> Crops => _mode.Weather == null ? [] : _buildings.Where(CanPlace).Select(building => _definitions.GetBuilding(building).KnowHow?.Crop?.Good).OfType<DefinitionId>();

    /// <summary>The recipes that can run.</summary>
    public IEnumerable<DefinitionId> Runnable => Recipes.Where(CanRun).Select(recipe => recipe.Id);

    /// <summary>The recipes that could run in <paramref name="buildings"/> that a Side is given, such as in a Glade, and so never pays for.</summary>
    public IEnumerable<DefinitionId> RunnableIn(IEnumerable<DefinitionId> buildings) =>
        buildings.SelectMany(_definitions.RecipesOf).Where(recipe => recipe.IsPartOf(_mode) && StandsHere(recipe) && Missing(recipe.Inputs).Length == 0).Select(recipe => recipe.Id);

    /// <summary>
    /// The buildings and recipes that need a Good nothing here makes. A recipe that takes another world's Raw
    /// resource, or what is made only of that, is no problem: it is for that world.
    /// </summary>
    public string[] Problems() =>
    [
        .. _buildings.Where(building => Recipes.Any(recipe => recipe.Factory == building) && !CanPlace(building))
            .Select(building => $"{building} costs {string.Join(", ", Missing(_definitions.GetBuilding(building).Cost))}"),
        .. Recipes.Where(recipe => StandsHere(recipe) && Missing(recipe.Inputs) is { Length: > 0 } missing && !missing.Any(good => IsOfAnotherWorld(good, [])))
            .Select(recipe => $"{recipe.Id} needs {string.Join(", ", Missing(recipe.Inputs))}"),
    ];

    /// <summary>True when a building that can be placed makes, brings or Retrains someone into a Unit that fights, for Goods that can be had.</summary>
    public bool CanPayForAFighter() => _buildings.Where(CanPlace).Select(_definitions.GetBuilding).Any(building =>
        building.Produces.Any(unit => Fights(unit) && Missing(_definitions.GetUnit(unit).BuildCost).Length == 0)
        || building.Retrains.Any(change => Fights(change.To) && Missing(change.Cost).Length == 0)
        || (building.Arrivals is ArrivalRecord arrivals && Fights(arrivals.Unit)));

    private bool Fights(DefinitionId unit) => _definitions.GetUnit(unit).Weapon != null;

    private IEnumerable<FactoryRecipeRecord> Recipes => _buildings.SelectMany(_definitions.RecipesOf).Where(recipe => recipe.IsPartOf(_mode));

    private bool CanRun(FactoryRecipeRecord recipe) => CanPlace(recipe.Factory) && _isOpen(recipe.Id) && StandsHere(recipe) && Missing(recipe.Inputs).Length == 0;

    private bool CanPlace(DefinitionId building) => _isOpen(building) && Missing(_definitions.GetBuilding(building).Cost).Length == 0;

    private bool StandsHere(FactoryRecipeRecord recipe) => recipe.OnDeposit is not DefinitionId good || _raw.Contains(good);

    private bool IsGathered(DefinitionId good) =>
        _definitions.GetGood(good).DepositYield > 0 || _definitions.Environments.SelectMany(world => world.Modes).SelectMany(mode => mode.RawResources).Any(raw => raw.Good == good);

    /// <summary>True for a Raw resource, and for what every recipe for it lacks one for.</summary>
    private bool IsOfAnotherWorld(DefinitionId good, HashSet<DefinitionId> asked)
    {
        FactoryRecipeRecord[] makers = [.. Recipes.Where(recipe => recipe.Outputs[good] > 0)];
        return IsGathered(good) || (asked.Add(good) && makers.Length > 0 && makers.All(recipe => Missing(recipe.Inputs).Any(input => IsOfAnotherWorld(input, asked))));
    }

    private DefinitionId[] Missing(GoodAmounts amounts) => [.. Ids(amounts).Where(good => !_goods.Contains(good))];

    private static List<DefinitionId> Ids(GoodAmounts amounts)
    {
        List<DefinitionId> ids = [];
        foreach (GoodAmount amount in amounts)
        {
            ids.Add(amount.Good);
        }

        return ids;
    }
}
