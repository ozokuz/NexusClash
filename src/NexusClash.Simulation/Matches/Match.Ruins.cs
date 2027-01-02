using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>Ruins: buildings out of Glades that change a rule where they stand (<see cref="RuinRecord"/>), and what the Nail does to Storms (<see cref="TurnStorms"/>).</summary>
public sealed partial class Match
{
    /// <summary>The finished Ruins as the tick began, in entity-id order. It follows from <see cref="_buildings"/>, so it is no part of the state.</summary>
    private readonly List<(BuildingState Building, RuinRecord Rule)> _ruins = [];

    /// <summary>How much longer than others the Storm that is on lasts, in ticks.</summary>
    private int _longerStormTicks;

    /// <summary>Looks where Ruins stand, once a tick and always at its start: a match that was restored has to see the same as one that ran on.</summary>
    private void RefreshRuins()
    {
        _ruins.Clear();
        if (_glades.Count == 0)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.IsOperational && Definitions.GetBuilding(building.Definition).Ruin is RuinRecord rule)
            {
                _ruins.Add((building, rule));
            }
        }

        RefreshLitWays();
    }

    /// <summary>True where a Ruin turns every Storm away, for whoever is there.</summary>
    private bool IsStormTurned(Vector3 place)
    {
        foreach ((BuildingState ruin, RuinRecord rule) in _ruins)
        {
            if (rule is TurnStorms turns && ruin.IsAlive && UnitMover.FlatDistance(ruin.Position, place) <= turns.Cells * BuildGrid.CellSize)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A Storm begins now: from here on its length is fixed, whatever becomes of the Ruins.</summary>
    private void MeasureStorm() => _longerStormTicks = (_ruins.Where(ruin => ruin.Building.IsAlive).Select(ruin => ruin.Rule).OfType<TurnStorms>().Sum(turns => turns.LongerSeconds) * TickRate.TicksPerSecond) + ImpatientTicks();

    /// <summary>A Ruin fell or was taken down.</summary>
    private void NoteRuinLost(BuildingState building)
    {
        if (Definitions.GetBuilding(building.Definition).Ruin is not TurnStorms { BurstPercent: > 0 } turns)
        {
            return;
        }

        GladeState? glade = _glades.MinBy(glade => (SimMath.DistanceSquared(glade.Position, building.Position), glade.Id.Value));
        TellEverybody(ForbiddenNewsKind.StormsCameBack, building.Side, glade);
        foreach (UnitState unit in _units.Where(unit => unit.CanBeHit && UnitMover.FlatDistance(building.Position, unit.Position) <= turns.Cells * BuildGrid.CellSize).ToArray())
        {
            DealDamage(unit.Id, SimMath.Max(1, unit.MaxHp * turns.BurstPercent / 100), EntityId.None);
        }
    }
}
