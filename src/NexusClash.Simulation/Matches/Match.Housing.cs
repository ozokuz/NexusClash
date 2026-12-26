using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Housing and arrivals: the Unit cap a Side's Housing gives it, and the Units its buildings bring for
/// free, in each building's slot of the Side phase. No Good and no cap slot is taken beforehand: the
/// first building due takes the last place, and the others wait.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// The most Units <paramref name="side"/> may have now: the Housing of its finished buildings added
    /// up, at most its Faction's <see cref="FactionRecord.UnitCap"/>. A Faction without Housing has that cap always.
    /// </summary>
    public int UnitCapOf(SideId side)
    {
        FactionRecord faction = FactionOf(side);
        if (!Definitions.HasHousing(faction))
        {
            return faction.UnitCap;
        }

        int housing = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsAlive && !building.IsUnderConstruction)
            {
                housing += Definitions.GetBuilding(building.Definition).Housing;
            }
        }

        return SimMath.Min(housing, faction.UnitCap);
    }

    private void TickArrivals(BuildingState building)
    {
        if (building.Arrivals is not ArrivalState arrivals
            || !building.IsOperational
            || building.Conditions.WorkFactor <= 0f
            || Definitions.GetBuilding(building.Definition).Arrivals is not ArrivalRecord record
            || !HasRoomFor(building.Side, record.Unit))
        {
            return;
        }

        PayForArrival(building, arrivals, record);
        if (arrivals.Advance(TickRate.TickSeconds * CrankFactorOf(building), record.Seconds))
        {
            if (!TryArriveAtHero(building, record.Unit))
            {
                SpawnBeside(building, record.Unit);
            }
        }
    }
}
