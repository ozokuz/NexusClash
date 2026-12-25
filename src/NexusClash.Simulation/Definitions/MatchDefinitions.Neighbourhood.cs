using System;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what a Match mode says about good neighbours, smoke and Bigger buildings.</summary>
public sealed partial class MatchDefinitions
{
    private static void ValidateNeighbourhood(MatchModeRecord mode)
    {
        if (mode.Economy?.Neighbourhood is { } rule && (rule.MostGoodNeighbours < 0 || rule.FreeBatchEvery < 2 || rule.SmokeSlowsPerMille is < 0 or >= 1000))
        {
            throw new ArgumentException($"the neighbours of Match mode \"{mode.Id}\" have a number that makes no sense.");
        }

        // Dearer than the building itself, it might never fit into a Stockpile.
        if (mode.Economy?.Bigger is { } bigger && (bigger.Times < 2 || bigger.Credits < 0 || bigger.CostPerMille is < 0 or > 1000 || bigger.Seconds < 1))
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" makes buildings Bigger for a number that makes no sense.");
        }
    }

    private static void ValidateSmoke(BuildingRecord building)
    {
        if (building.MindsSmoke && !building.IsAutomaticFactory)
        {
            throw new ArgumentException($"building \"{building.Id}\" minds smoke, which only slows a factory that makes Goods.");
        }
    }
}
