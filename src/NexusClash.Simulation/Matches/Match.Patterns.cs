using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Buildings after a pattern, for a Side that knows <see cref="StandardPatterns"/>. What the next of a type costs is asked of <see cref="BuildBill"/>. From the first copy that is finished on, all of
/// that type share their faults: once a second it is looked whether one is badly damaged, and then every one of them stands still.
/// </summary>
public sealed partial class Match
{
    /// <summary>How many finished buildings of <paramref name="definition"/> <paramref name="side"/> has, where that changes what the next one costs; 0 else.</summary>
    private int CountForPattern(SideId side, DefinitionId definition) =>
        ResearchOf(side)?.Patterns == null ? 0 : _buildings.Count(building => building.Side == side && building.Definition == definition && building.IsStanding);

    /// <summary>How many builders <paramref name="site"/> has, counted for how fast they get on: one alone is enough for a kit.</summary>
    private int BuildersFor(BuildingState site)
    {
        int builders = CountActiveBuilders(site);
        return builders > 0 && site.KnowHow.IsCopy && ResearchOf(site.Side)?.Patterns is StandardPatterns patterns ? SimMath.Max(builders, patterns.KitBuilders) : builders;
    }

    /// <summary>Once a second for each Side that has patterns.</summary>
    private void LookForFaults(SideId side, StandardPatterns patterns)
    {
        Dictionary<DefinitionId, EntityId> faults = [];
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building is { IsStanding: true, KnowHow.IsCopy: true })
            {
                faults[building.Definition] = EntityId.None;
            }
        }

        if (faults.Count == 0)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsStanding && building.Hp * 1000L < (long)building.MaxHp * patterns.FaultPerMille && faults.TryGetValue(building.Definition, out EntityId known) && known.IsNone)
            {
                faults[building.Definition] = building.Id;
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side)
            {
                building.KnowHow.FaultAt = building.IsStanding ? faults.GetValueOrDefault(building.Definition) : EntityId.None;
            }
        }
    }
}
