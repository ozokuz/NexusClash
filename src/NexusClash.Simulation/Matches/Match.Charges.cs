using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Charges that blow up rocks (<see cref="RockChargeRecord"/>). The Map a match began on never changes: what is gone of it is a list of numbers, and <see cref="Map"/> is the Map
/// without those. The navmesh opens with the other changes of the tick, once.
/// </summary>
public sealed partial class Match
{
    private ValueList<int> _goneRocks = [];

    /// <summary>The Map without <see cref="_goneRocks"/>; null while it is whole.</summary>
    private GeneratedMap? _openedMap;

    /// <summary>The numbers of the Obstacles of the Map that were blown up, in the order that happened.</summary>
    internal ValueList<int> GoneRocks => _goneRocks;

    private void TickCharge(BuildingState building)
    {
        if (building.IsStanding && Definitions.GetBuilding(building.Definition).KnowHow?.RockCharge is RockChargeRecord charge)
        {
            BlowUpRock(building, charge);
        }
    }

    private void BlowUpRock(BuildingState building, RockChargeRecord charge)
    {
        Remove(building);
        if (RockBeside(building, charge) is not int number)
        {
            return;
        }

        GeneratedObstacle rock = Settings.Map!.Obstacles[number];
        SetGoneRocks([.. _goneRocks, number]);
        _tickEvents.Add(new RockBlownUp(_tick, building.Side, rock.GroundCenter));
        if (_stores != null && Definitions.HasGood(charge.Leaves.Good))
        {
            NoteGathered(charge.Leaves.Good, charge.Leaves.Amount);
            Spill([charge.Leaves], rock.GroundCenter);
        }

        CallOffCharges();
    }

    private int? RockBeside(BuildingState building, RockChargeRecord charge) => Rocks.At(charge, Settings.Map, _goneRocks, building.Position, building.Footprint);

    /// <summary>Whoever is setting a charge to a rock that is gone gets back what was brought for it.</summary>
    private void CallOffCharges()
    {
        foreach (BuildingState site in _buildings.ToArray())
        {
            if (site is { IsAlive: true, IsUnderConstruction: true } && Definitions.GetBuilding(site.Definition).KnowHow?.RockCharge is RockChargeRecord charge && RockBeside(site, charge) == null)
            {
                Refund(site, 1f);
                Remove(site);
            }
        }
    }

    private void SetGoneRocks(ValueList<int> gone)
    {
        _goneRocks = gone;
        _openedMap = gone.Count > 0 ? Settings.Map!.Without(gone) : null;
        _groundCorners = null;
        Pathfinder.SetOpened([.. gone.Select(number => Rocks.GroundOf(Settings.Map!.Obstacles[number]))]);
    }

    private void WalkGoneRocks(IStateWalker walker)
    {
        int count = _goneRocks.Count;
        walker.Walk(ref count);
        int[] gone = walker.IsReading ? new int[count] : [.. _goneRocks];
        for (int i = 0; i < gone.Length; i++)
        {
            walker.Walk(ref gone[i]);
        }

        if (walker.IsReading && !_goneRocks.SequenceEqual(gone))
        {
            SetGoneRocks([.. gone]);
        }
    }
}
