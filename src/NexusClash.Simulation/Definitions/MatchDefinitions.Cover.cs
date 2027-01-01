using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>The checks of what the definitions say about cover: the kinds a world has, what gives it, and what is planted for it.</summary>
public sealed partial class MatchDefinitions
{
    private static void ValidateCovers(EnvironmentRecord environment)
    {
        HashSet<DefinitionId> named = [];
        foreach (CoverKindRecord kind in environment.Covers)
        {
            if (!named.Add(kind.Id) || kind.GroundReach < 0f)
            {
                throw new ArgumentException($"Environment \"{environment.Id}\" has cover \"{kind.Id}\" twice, or with a reach that makes no sense.");
            }
        }

        // A kind that only some modes have is one of this world too: in the others nothing keeps that Hazard off, and no Storm comes.
        named.UnionWith(environment.Modes.SelectMany(mode => mode.Covers).Select(kind => kind.Id));
        foreach (HazardRecord hazard in environment.Storm?.Hazards ?? [])
        {
            if (hazard.CoveredBy is DefinitionId kind && !named.Contains(kind))
            {
                throw new ArgumentException($"Hazard \"{hazard.Id}\" of Environment \"{environment.Id}\" is kept off by \"{kind}\", which that doesn't have.");
            }
        }
    }

    private void ValidateGoodCovers()
    {
        foreach (GoodRecord good in Goods)
        {
            ValidateCovers($"Good \"{good.Id}\"", good.Covers);
        }
    }

    private static void ValidateCovers(string owner, ValueList<CoverRecord> covers)
    {
        foreach (CoverRecord cover in covers)
        {
            if (cover is not { Share: > 0, Reach: >= 0f, Spread: >= 0f } || (cover.Reach == 0f && cover.Shape == CoverShape.Behind))
            {
                throw new ArgumentException($"{owner} gives cover \"{cover.Kind}\" that covers nothing.");
            }
        }
    }

    private void ValidatePlanting(BuildingRecord building)
    {
        if (building.Plants is not PlantingRecord plants)
        {
            return;
        }

        RequireGood(plants.Good, $"building \"{building.Id}\"");
        if (GetGood(plants.Good).DepositKind != DepositKind.Renewable || plants.YieldShare is <= 0f or > 1f)
        {
            throw new ArgumentException($"Building \"{building.Id}\" plants \"{plants.Good}\", which doesn't grow, or gives nothing.");
        }
    }
}
