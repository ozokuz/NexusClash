using System;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Events;

/// <summary>Whether something neutral can stand on a place of the finished Map without being in anyone's way.</summary>
internal static class OpenGround
{
    /// <summary>True when the square that reaches <paramref name="reach"/> from <paramref name="spot"/> is walkable, level, away from Ramps and free of what is <paramref name="blocked"/>.</summary>
    /// <param name="terrain">The Map's ground; null for a match without one, which is flat.</param>
    public static bool IsOpen(MapTerrain? terrain, Vector3 spot, float reach, float rampClearance, NavFootprint[] blocked) =>
        (terrain == null || (terrain.IsAreaWalkable(spot, reach, reach) && terrain.IsLevelArea(spot, reach, reach) && !terrain.TouchesWater(spot, reach, reach) && !terrain.IsNearRamp(spot, reach, reach, rampClearance)))
        && !Array.Exists(blocked, other => PlacementPreview.Overlaps(other, spot, reach, reach));
}
