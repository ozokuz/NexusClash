using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The words for what a building gets from the Deposit it stands on, in the placement preview.</summary>
public static class DepositSiteText
{
    /// <summary>"On a Gas Deposit: 2 Ore → 2 Metal, no Wood"; empty without a <paramref name="recipe"/> for a Deposit.</summary>
    public static string Of(FactoryRecipeRecord? recipe, MatchDefinitions? definitions, MatchGoods goods)
    {
        if (recipe?.OnDeposit is not DefinitionId deposit)
        {
            return string.Empty;
        }

        IEnumerable<GoodAmount> elsewhere = definitions?.RecipesOf(recipe.Factory).FirstOrDefault(other => other.OnDeposit == null)?.Inputs ?? [];
        string[] saved = [.. elsewhere.Where(input => recipe.Inputs[input.Good] == 0).Select(input => goods.GetDisplayName(input.Good))];
        string without = saved.Length > 0 ? $", no {string.Join(" or ", saved)}" : string.Empty;
        return $"On a {goods.GetDisplayName(deposit)} Deposit: {goods.Format(recipe.Inputs)} → {goods.Format(recipe.Outputs)}{without}";
    }
}
