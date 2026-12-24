using System;
using System.Collections.Generic;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Factions;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

public sealed partial class MatchConfig
{
    /// <summary>The Factions a Seat may play in Match setup, the default one first: those the default match rules list.</summary>
    public static IReadOnlyList<FactionDefinition> AvailableFactions => LoadDefaultRules().FactionCatalog?.Factions ?? [];

    /// <summary>True when <paramref name="id"/> names one of <see cref="AvailableFactions"/>.</summary>
    public static bool IsAvailableFaction(DefinitionId id)
    {
        foreach (FactionDefinition faction in AvailableFactions)
        {
            if (faction.Id == id.Value)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The Faction <paramref name="side"/> plays in this match: the default one when none is named for it.</summary>
    public FactionRecord FactionOf(SideId side)
    {
        if ((int)side < SideFactions.Count)
        {
            foreach (FactionRecord faction in Factions)
            {
                if (faction.Id == SideFactions[(int)side])
                {
                    return faction;
                }
            }
        }

        return Factions[0];
    }

    /// <summary>The buildings <paramref name="side"/> can place, in Build bar and hotkey order.</summary>
    public IReadOnlyList<DefinitionId> BuildableBy(SideId side)
    {
        List<DefinitionId> buildable = [];
        foreach (DefinitionId id in FactionOf(side).Buildings)
        {
            if (Buildings.Find(id) is { Buildable: true })
            {
                buildable.Add(id);
            }
        }

        return buildable;
    }

    /// <summary>The Faction's name for the player, or its id when the match rules author no such Faction.</summary>
    public string GetFactionDisplayName(DefinitionId id)
    {
        FactionDefinition[] authored = ((_rules ?? LoadDefaultRules()).FactionCatalog ?? LoadDefaultRules().FactionCatalog)?.Factions ?? [];
        return Array.Find(authored, faction => faction.Id == id.Value)?.DisplayName ?? id.Value;
    }

    /// <summary>
    /// The name of the building where <paramref name="side"/>'s Robots whose weapon fires
    /// <paramref name="weaponGood"/> Rearm; null when its Faction has none.
    /// </summary>
    public string? GetRearmBuildingName(SideId side, DefinitionId? weaponGood)
    {
        if (weaponGood is not { } good)
        {
            return null;
        }

        foreach (DefinitionId id in FactionOf(side).Buildings)
        {
            if (Buildings.Find(id) is BuildingDefinition building && AuthoredGoods.ToOptionalId(building.RearmGood) == good)
            {
                return building.DisplayName;
            }
        }

        return null;
    }
}
