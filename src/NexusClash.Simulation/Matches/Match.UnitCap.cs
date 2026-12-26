using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What counts against a Side's Unit cap: its live Units, those inside buildings too, and its running Unit
/// builds; never its Hero. It is counted in whole half places, so that Units of half a place stay exact.
/// </summary>
public sealed partial class Match
{
    /// <summary>How many Units count against <paramref name="side"/>'s Unit cap, whatever room each takes.</summary>
    public int UnitCountOf(SideId side)
    {
        int count = 0;
        foreach (int _ in HalfPlacesOf(side))
        {
            count++;
        }

        return count;
    }

    /// <summary>The half places of its Unit cap <paramref name="side"/> has taken: twice <see cref="UnitCapOf"/> when it is full.</summary>
    public int HalfPlacesUsedBy(SideId side)
    {
        int used = 0;
        foreach (int halves in HalfPlacesOf(side))
        {
            used += halves;
        }

        return used;
    }

    /// <summary>True when <paramref name="side"/> has <paramref name="halfPlaces"/> of its Unit cap free.</summary>
    public bool HasRoomFor(SideId side, int halfPlaces) =>
        HalfPlacesUsedBy(side) + halfPlaces <= UnitCapOf(side) * UnitRecord.WholePlace;

    /// <summary>True when a new <paramref name="unit"/> fits under <paramref name="side"/>'s Unit cap.</summary>
    public bool HasRoomFor(SideId side, DefinitionId unit) => HasRoomFor(side, Definitions.GetUnit(unit).HalfPlaces);

    /// <summary>True when <paramref name="unit"/> may become a <paramref name="to"/>: that takes no more room than it has, or what more it takes is free.</summary>
    private bool HasRoomToBecome(UnitState unit, DefinitionId to)
    {
        int more = Definitions.GetUnit(to).HalfPlaces - HalfPlacesOf(unit);
        return more <= 0 || HasRoomFor(unit.Side, more);
    }

    private IEnumerable<int> HalfPlacesOf(SideId side)
    {
        foreach (int halves in HalfPlacesOfHands(side))
        {
            yield return halves;
        }

        foreach (UnitState unit in _units)
        {
            if (unit.Side == side && unit.IsAlive && unit.Hero == null)
            {
                yield return HalfPlacesOf(unit);
            }
        }

        foreach (UnitState unit in _unitsInside)
        {
            if (unit.Side == side && unit.IsAlive && unit.Hero == null)
            {
                yield return HalfPlacesOf(unit);
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.ProductionBuilding is { HasActiveBuild: true } queue)
            {
                yield return Definitions.GetUnit(queue.ActiveUnit).HalfPlaces;
            }
        }
    }

    /// <summary>
    /// What <paramref name="unit"/> takes: with a job for a while still the room of its own job, which it goes
    /// back to; while it trains inside a building the larger of its old and its new one.
    /// </summary>
    private int HalfPlacesOf(UnitState unit)
    {
        int own = Definitions.GetUnit(unit.Muster?.From ?? unit.Definition).HalfPlaces;
        return unit.Retraining is { Phase: RetrainPhase.Training } training ? SimMath.Max(own, Definitions.GetUnit(training.To).HalfPlaces) : own;
    }
}
