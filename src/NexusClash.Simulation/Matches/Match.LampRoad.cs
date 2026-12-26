using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>The Lamp Road: a row of lamps between which everybody walks faster while both ends of a stretch burn (<see cref="LightWay"/>).</summary>
public sealed partial class Match
{
    /// <summary>How far beside the line from lamp to lamp somebody is still in their light, in metres.</summary>
    private const float LightReach = 1.8f;

    /// <summary>The stretches that are lit, as the tick began. They follow from the Ruins.</summary>
    private readonly List<(Vector3 From, Vector3 To, float Pace)> _litWays = [];

    internal IReadOnlyList<(Vector3 From, Vector3 To, float Pace)> LitWays => _litWays;

    private void RefreshLitWays()
    {
        _litWays.Clear();
        for (int i = 0; i < _ruins.Count; i++)
        {
            for (int j = i + 1; j < _ruins.Count; j++)
            {
                if (_ruins[i].Rule is LightWay one && _ruins[j].Rule is LightWay && Burns(_ruins[i].Building) && Burns(_ruins[j].Building)
                    && Vector3.Distance(_ruins[i].Building.Position, _ruins[j].Building.Position) <= one.Cells * BuildGrid.CellSize)
                {
                    _litWays.Add((_ruins[i].Building.Position, _ruins[j].Building.Position, one.PacePerMille / 1000f));
                }
            }
        }
    }

    private static bool Burns(BuildingState lamp) => lamp.AutomaticFactory is { IsProducing: true };

    /// <summary>How many times its pace <paramref name="unit"/> goes for the lamps on both sides of it.</summary>
    private float LightPaceOf(UnitState unit)
    {
        foreach ((Vector3 from, Vector3 to, float pace) in _litWays)
        {
            Vector2 start = new(from.X, from.Z);
            Vector2 way = new Vector2(to.X, to.Z) - start;
            Vector2 at = new Vector2(unit.Position.X, unit.Position.Z) - start;
            float along = SimMath.Clamp(Vector2.Dot(at, way) / SimMath.Max(0.01f, way.LengthSquared()), 0f, 1f);
            if ((at - (way * along)).LengthSquared() <= LightReach * LightReach)
            {
                return pace;
            }
        }

        return 1f;
    }

    void IEventHost.RaiseRow(ContestResult result, DefinitionId building, int count, int spacing)
    {
        SideId side = result.Winners.FirstOrDefault(SideId.Neutral);
        if (result.Glade is not GladeState glade || side == SideId.Neutral)
        {
            return;
        }

        ((IEventHost)this).ClearMiddle(result);
        Vector3 way = glade.Position - HqPlaceOf(side);
        way.Y = 0f;
        way = way.LengthSquared() > 1f ? Vector3.Normalize(way) : Vector3.UnitX;
        BuildingRecord record = Definitions.GetBuilding(building);
        for (int i = 0; i < count; i++)
        {
            // From the middle outwards, one on each side in turn.
            int step = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1);
            Vector3 spot = glade.Position + (way * (step * spacing * BuildGrid.CellSize));
            if (SimMath.Abs(spot.X) < EdgeOfMap.X && SimMath.Abs(spot.Z) < EdgeOfMap.Y && FindRoomNear(spot, record, nearest: 0, farthest: 2) is BuildPlacement place)
            {
                CreateBuilding(side, record, place, underConstruction: false);
            }
        }
    }
}
