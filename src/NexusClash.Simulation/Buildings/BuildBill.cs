using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// What a building costs whoever places it now. That is its record's cost, but for one that takes something in place of something else, and for a copy after a pattern. The match and the build bar ask here.
/// </summary>
public static class BuildBill
{
    /// <param name="held">What the Side has.</param>
    /// <param name="patterns">The Side's, once it knows them.</param>
    /// <param name="finished">How many of the building it has finished; needed only with patterns.</param>
    public static GoodAmounts For(BuildingRecord record, GoodAmounts held, MatchDefinitions definitions, StandardPatterns? patterns, int finished)
    {
        System.ArgumentNullException.ThrowIfNull(record);
        System.ArgumentNullException.ThrowIfNull(definitions);
        return record.KnowHow?.RockCharge is { Powders.Count: > 0 } charge ? [PowderFor(charge.Powders, held)]
            : patterns != null && IsCopy(record, patterns, finished) ? InPlainMaterials(record.Cost, [.. patterns.Materials.Where(definitions.HasGood)])
            : record.Cost;
    }

    /// <summary>The same for <paramref name="side"/> as far as <paramref name="view"/> tells.</summary>
    public static GoodAmounts AsSeen(MatchView view, MatchDefinitions definitions, DefinitionId? mode, SideId side, BuildingRecord record)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(record);
        SideView? own = view.SideOf(side);
        StandardPatterns? patterns = own?.Research?.Notes is ResearchNotesView notes && definitions.RightsOf(own.Faction, mode).Research is ResearchTree tree
            ? tree.EffectsOf(notes.Known).OfType<StandardPatterns>().FirstOrDefault() : null;
        int finished = patterns == null ? 0 : view.Buildings.Count(building => building.Side == side && building.Definition == record.Id && building.IsUnderConstruction != true);
        return For(record, own?.Goods ?? default, definitions, patterns, finished);
    }

    /// <summary>Whether the next <paramref name="record"/> comes from a kit. What a Side can have only one or two of has no pattern, and neither has an HQ, a Hero's home or what blows up.</summary>
    public static bool IsCopy(BuildingRecord record, StandardPatterns patterns, int finished)
    {
        System.ArgumentNullException.ThrowIfNull(record);
        System.ArgumentNullException.ThrowIfNull(patterns);
        return finished >= patterns.Copies && record is { IsHq: false, HeroHome: null } && record.KnowHow?.RockCharge == null;
    }

    /// <summary>What it costs of anything else is paid piece for piece in the plain material it takes the most of, or in the first of them when it takes none.</summary>
    private static GoodAmounts InPlainMaterials(GoodAmounts cost, IReadOnlyList<DefinitionId> materials)
    {
        if (materials.Count == 0 || cost.IsEmpty)
        {
            return cost;
        }

        DefinitionId most = materials[0];
        int others = 0;
        foreach (GoodAmount amount in cost)
        {
            others += materials.Contains(amount.Good) ? 0 : amount.Amount;
        }

        foreach (DefinitionId material in materials)
        {
            most = cost[material] > cost[most] ? material : most;
        }

        return [.. materials.Select(material => new GoodAmount(material, cost[material] + (material == most ? others : 0))).Where(amount => amount.Amount > 0)];
    }

    /// <summary>The first that the Side has enough of; if none, the one that it lacks the least of.</summary>
    private static GoodAmount PowderFor(IReadOnlyList<GoodAmount> powders, GoodAmounts held)
    {
        GoodAmount best = powders[0];
        foreach (GoodAmount powder in powders)
        {
            if (held[powder.Good] >= powder.Amount)
            {
                return powder;
            }

            best = (long)held[powder.Good] * best.Amount > (long)held[best.Good] * powder.Amount ? powder : best;
        }

        return best;
    }
}
