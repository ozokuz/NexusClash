using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Bot;

/// <summary>Keeps room for the Units that arrive: the Bot adds Housing before its Side's Unit cap holds arrivals up.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>
    /// The building that adds Housing, when the Side needs more: it has no more free places left than its
    /// plan spares, sites counted as finished, and the maximum of its Faction or Tier allows more. Null otherwise.
    /// </summary>
    private static BuildingRecord? HousingDue(BotWorld w)
    {
        if (w.Roster.HousingToAdd is not BuildingRecord home
            || !w.MayPlace(home.Id)
            || (home.MaxPerSide > 0 && w.CountBuildings(home.Id) >= home.MaxPerSide))
        {
            return null;
        }

        int housing = 0;
        foreach (BuildingState building in w.Buildings)
        {
            if (building.IsAlive && !building.IsDeconstructing)
            {
                housing += w.Match.Definitions.GetBuilding(building.Definition).Housing;
            }
        }

        bool isShort = (housing * UnitRecord.WholePlace) - w.Match.HalfPlacesUsedBy(w.Side) <= w.Roster.Plan.SpareHousing * UnitRecord.WholePlace;
        return isShort && housing < w.Match.HighestUnitCapOf(w.Side) ? home : null;
    }
}
