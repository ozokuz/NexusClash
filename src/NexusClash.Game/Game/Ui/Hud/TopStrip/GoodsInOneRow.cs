using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// The one rule for which Goods the Stockpile bar shows when a Side has more than fit in its row: those that most of the buildings cost which it can build, and among equals the first of the catalogue.
/// It goes by nothing that changes with the amounts, so no Good comes and goes during a match. The panel of the stock has them all.
/// </summary>
public static class GoodsInOneRow
{
    /// <summary>The <paramref name="most"/> Goods of <paramref name="shown"/> that matter most, in the order they stand there.</summary>
    /// <param name="costs">What each building costs that the Side can build.</param>
    public static IReadOnlyList<DefinitionId> Of(IReadOnlyList<DefinitionId> shown, IEnumerable<IEnumerable<DefinitionId>> costs, int most)
    {
        if (shown.Count <= most)
        {
            return shown;
        }

        Dictionary<DefinitionId, int> uses = costs.SelectMany(cost => cost.Distinct()).CountBy(good => good).ToDictionary();
        HashSet<DefinitionId> kept = [.. shown.OrderByDescending(good => uses.GetValueOrDefault(good)).Take(most)];
        return [.. shown.Where(kept.Contains)];
    }
}
