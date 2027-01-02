using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>Under a ceiling that comes down (<see cref="CeilingRecord"/>) the Bot props up what the Omen shows near its buildings: its people work there, and what falls would close their ways.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>Places a prop for the nearest place to the HQ that wants one; true when it placed one.</summary>
    private bool TryPropUp(BotWorld w)
    {
        if (w.Match.Environment.ComingDeposits?.Ceiling is not CeilingRecord ceiling || w.Hq is not BuildingState hq || w.Match.ComingDeposits.Count == 0 || PropOf(w, ceiling) is not BuildingRecord prop
            || !w.MayPlace(prop.Id) || !w.CanAfford(prop.Cost))
        {
            return false;
        }

        float reach = BotPlacementPlanner.ReachOf(prop, ceiling.Kind);
        BuildingState[] own = [.. w.Buildings.Where(building => building.IsAlive && !building.IsDeconstructing)];
        foreach (ComingDeposit coming in w.Match.ComingDeposits.Where(coming => w.Match.KnowsComing(w.Side, coming)).OrderBy(coming => BotWorld.HorizontalSqrDistance(coming.Place, hq.Position)))
        {
            bool isNear = own.Any(building => BotWorld.HorizontalDistance(building.Position, coming.Place) <= w.Tuning.PropWithinMeters);
            bool isCaredFor = own.Any(building => building.Definition == prop.Id && BotPlacementPlanner.Gap(coming.Place, building.Position, building.Footprint) <= reach);
            if (isNear && !isCaredFor && _placement.TryPlaceWithin(w, prop.Id, coming.Place, reach))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The building whose only use is to hold the ceiling; null for a Faction without one.</summary>
    private static BuildingRecord? PropOf(BotWorld w, CeilingRecord ceiling) => w.Match.FactionOf(w.Side).Buildings.Select(w.Match.Definitions.GetBuilding)
        .FirstOrDefault(building => building is { Buildable: true, IsForCover: true } && BotPlacementPlanner.ReachOf(building, ceiling.Kind) > 0f);
}
