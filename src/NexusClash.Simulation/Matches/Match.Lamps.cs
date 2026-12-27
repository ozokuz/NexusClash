using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>The lamps a people wants at the crossings (<see cref="LightCrossings"/>), and what goes on in their light (<see cref="WorkInLight"/>).</summary>
public sealed partial class Match
{
    /// <summary>The lamps that burn, as the tick began. They follow from the buildings and what was brought.</summary>
    private readonly List<Light> _lights = [];

    private readonly record struct Light(PeopleState People, SideId Side, Vector3 Place, float Reach);

    /// <summary>True for a lamp of a people that burns now.</summary>
    internal bool IsLampBurning(BuildingState building)
    {
        // Asked for every building in every view.
        foreach (Light light in _lights)
        {
            if (light.Side == building.Side && light.Place == building.Position)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Works out which lamps burn; with <see cref="RefreshCover"/>, and for the same reasons only then.</summary>
    private void RefreshLights()
    {
        if (_lights.Count == 0 && _peoples.Count == 0)
        {
            return;
        }

        _lights.Clear();
        foreach (PeopleState people in _peoples)
        {
            if (people.Record.WishOf<LightCrossings>() is not LightCrossings lamps)
            {
                continue;
            }

            foreach (BuildingState building in _buildings)
            {
                if (building.Definition == lamps.Lamp && building.IsOperational && building.Side != SideId.Neutral && (people.Of(building.Side).WasServed || people.IsServedNow(building.Side)))
                {
                    _lights.Add(new Light(people, building.Side, building.Position, lamps.Reach));
                }
            }
        }
    }

    /// <summary>True where <paramref name="side"/> has light of its own and the flag that makes it more than light.</summary>
    private bool IsInOwnLight(Vector3 place, SideId side)
    {
        foreach (Light light in _lights)
        {
            if (light.Side == side && light.People.Flag == side && GiftFrom<WorkInLight>(light.People) != null && UnitMover.FlatDistance(light.Place, place) <= light.Reach)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when somebody on <paramref name="viewer"/>'s Team is told what moves at <paramref name="place"/>, since a lamp burns there.</summary>
    internal bool IsSeenInLight(SideId viewer, Vector3 place)
    {
        foreach (Light light in _lights)
        {
            if (UnitMover.FlatDistance(light.Place, place) > light.Reach || GiftFrom<WorkInLight>(light.People) is not WorkInLight gift)
            {
                continue;
            }

            foreach (SideId side in _sides)
            {
                if (AreAllies(side, viewer) && light.People.Of(side).Liking >= gift.SeesFrom)
                {
                    return true;
                }
            }
        }

        return false;
    }

    int IPeopleHost.CountOf(SideId side, DefinitionId building)
    {
        int count = 0;
        foreach (BuildingState each in _buildings)
        {
            count += each.Side == side && each.Definition == building && each.IsOperational ? 1 : 0;
        }

        return count;
    }

    /// <summary>A crossing belongs to the Side with the nearest finished building, as roads have no owner.</summary>
    (int Crossings, int Lit) IPeopleHost.CrossingsOf(SideId side, DefinitionId lamp, float reach)
    {
        List<Vector3> crossings = CrossingsNear(side);
        return (crossings.Count, crossings.Count(place => IsLit(side, lamp, place, reach)));
    }

    /// <summary>The first crossing of its roads at which <paramref name="side"/> has no <paramref name="lamp"/> yet, one it is building included; null when there is none.</summary>
    internal Vector3? DarkCrossingOf(SideId side, DefinitionId lamp, float reach)
    {
        foreach (Vector3 place in CrossingsNear(side))
        {
            if (!_buildings.Exists(each => each.Side == side && each.Definition == lamp && each.IsAlive && UnitMover.FlatDistance(each.Position, place) <= reach))
            {
                return place;
            }
        }

        return null;
    }

    private bool IsLit(SideId side, DefinitionId lamp, Vector3 place, float reach) =>
        _buildings.Exists(each => each.Side == side && each.Definition == lamp && each.IsOperational && UnitMover.FlatDistance(each.Position, place) <= reach);

    private List<Vector3> CrossingsNear(SideId side)
    {
        List<Vector3> crossings = [];
        if (_roads is not RoadNetwork roads)
        {
            return crossings;
        }

        System.ReadOnlySpan<byte> codes = roads.Codes;
        for (int cell = 0; cell < codes.Length; cell++)
        {
            // On a broad road many cells side by side are junctions: only the first of them counts.
            if (codes[cell] == 0 || !roads.IsJunction(cell) || IsJunctionAt(roads, cell, RoadSides.West) || IsJunctionAt(roads, cell, RoadSides.North))
            {
                continue;
            }

            Vector3 place = roads.CenterOf(cell);
            if (NearestOwner(place) == side)
            {
                crossings.Add(place);
            }
        }

        return crossings;
    }

    private static bool IsJunctionAt(RoadNetwork roads, int cell, RoadSides side) => roads.NextTo(cell, side) is >= 0 and int next && roads.Codes[next] != 0 && roads.IsJunction(next);

    private SideId NearestOwner(Vector3 place)
    {
        SideId owner = SideId.Neutral;
        float least = float.MaxValue;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side != SideId.Neutral && building.IsOperational && DistanceToEdge(building, place) is float away && away < least)
            {
                (owner, least) = (building.Side, away);
            }
        }

        return owner;
    }
}
