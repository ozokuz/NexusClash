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
    private readonly FactionRecord _faction;
    private readonly HashSet<DefinitionId> _raw;
    private readonly HashSet<DefinitionId> _goods;

    /// <param name="definitions">Narrowed to the Faction and the Match mode.</param>
    /// <param name="faction">Whose buildings may be placed.</param>
    /// <param name="raw">The Raw resources of the world.</param>
    public ProductionWeb(MatchDefinitions definitions, FactionRecord faction, IEnumerable<DefinitionId> raw)
    {
        _definitions = definitions;
        _faction = faction;
        _raw = [.. raw];
        _goods = [.. _raw];
        int before;
        do
        {
            before = _goods.Count;
            foreach (FactoryRecipeRecord recipe in Recipes.Where(recipe => CanPlace(recipe.Factory) && StandsHere(recipe) && Missing(recipe.Inputs).Length == 0))
            {
                _goods.UnionWith(Ids(recipe.Outputs));
            }
        }
        while (_goods.Count > before);
    }

    /// <summary>Every Good that can be had.</summary>
    public IReadOnlyCollection<DefinitionId> Goods => _goods;

    /// <summary>
    /// The buildings and recipes that need a Good nothing here makes. A recipe that takes another world's Raw
    /// resource is no problem: it is for that world.
    /// </summary>
    public string[] Problems() =>
    [
        .. _faction.Buildings.Where(building => _definitions.RecipesOf(building).Count > 0 && !CanPlace(building))
            .Select(building => $"{building} costs {string.Join(", ", Missing(_definitions.GetBuilding(building).Cost))}"),
        .. Recipes.Where(recipe => StandsHere(recipe) && Missing(recipe.Inputs) is { Length: > 0 } missing && !missing.Any(IsGathered))
            .Select(recipe => $"{recipe.Id} needs {string.Join(", ", Missing(recipe.Inputs))}"),
    ];

    private IEnumerable<FactoryRecipeRecord> Recipes => _faction.Buildings.SelectMany(building => _definitions.RecipesOf(building));

    private bool CanPlace(DefinitionId building) => Missing(_definitions.GetBuilding(building).Cost).Length == 0;

    private bool StandsHere(FactoryRecipeRecord recipe) => recipe.OnDeposit is not DefinitionId good || _raw.Contains(good);

    private bool IsGathered(DefinitionId good) => _definitions.GetGood(good).DepositYield > 0;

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
