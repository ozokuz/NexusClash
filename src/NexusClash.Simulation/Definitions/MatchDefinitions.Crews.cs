using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>Who crews a building. The buildings all Factions share list the Workers of each.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>The crewed buildings that each Faction has nobody for.</summary>
    private readonly HashSet<(DefinitionId Faction, DefinitionId Building)> _worksWithoutCrew = [];

    /// <summary>
    /// The crew that <paramref name="building"/> needs when a Side of <paramref name="faction"/> owns it; null when it
    /// needs none, as when that Faction can have no Unit that could join. It works at full speed then.
    /// </summary>
    public CrewRecord? CrewOf(FactionRecord faction, DefinitionId building)
    {
        ArgumentNullException.ThrowIfNull(faction);
        return _worksWithoutCrew.Contains((faction.Id, building)) ? null : GetBuilding(building).Crew;
    }

    private void FindBuildingsWithoutCrew()
    {
        if (Buildings.All(building => building.Crew == null))
        {
            return;
        }

        foreach (FactionRecord faction in Factions)
        {
            Reach reach = new(this, null, []);
            reach.AddFaction(faction);
            foreach (BuildingRecord building in Buildings)
            {
                if (building.Crew is CrewRecord crew && !crew.Members.Any(member => reach.Units.Contains(member.Unit)))
                {
                    _worksWithoutCrew.Add((faction.Id, building.Id));
                }
            }
        }
    }
}
