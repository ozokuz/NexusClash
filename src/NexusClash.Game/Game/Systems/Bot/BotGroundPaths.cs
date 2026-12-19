using System.Runtime.CompilerServices;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;

namespace NexusClash.Systems.Bot;

/// <summary>
/// How far the Bot's Workers walk from its HQ: the generated Map's ground path
/// (<see cref="GroundDistanceField"/>), which follows Ramps, never crosses a Cliff and goes around
/// Obstacles. The field is worked out once per HQ, as the ground doesn't change during a match.
/// Without a generated Map the straight line stands in.
/// </summary>
internal static class BotGroundPaths
{
    private static readonly ConditionalWeakTable<Building, GroundDistanceField> _fields = new();

    /// <summary>Ground-path metres from <paramref name="hq"/> to <paramref name="point"/>; infinite when no path reaches it.</summary>
    public static float FromHq(MatchController controller, Building hq, Vector3 point)
    {
        MapTerrain? terrain = controller.Map?.Terrain;
        if (terrain == null)
        {
            return BotQueries.HorizontalDistance(BotQueries.GetWorldPosition(hq), point);
        }

        if (!terrain.TryWorldToCell(point.ToNumerics(), out int x, out int z))
        {
            return float.PositiveInfinity;
        }

        return FieldFor(terrain, hq).MetersAt(terrain.Index(x, z));
    }

    /// <summary>
    /// Ground-path metres from <paramref name="hq"/> to where a Worker stands to use something with
    /// <paramref name="footprint"/> at <paramref name="center"/>; infinite when it can't get there.
    /// </summary>
    public static float ApproachFromHq(MatchController controller, Building hq, Vector3 center, Vector2 footprint)
    {
        MapTerrain? terrain = controller.Map?.Terrain;
        if (terrain == null)
        {
            return BotQueries.HorizontalDistance(BotQueries.GetWorldPosition(hq), center);
        }

        return FieldFor(terrain, hq).ApproachMeters(center.ToNumerics(), footprint.ToNumerics(), controller.Config!.WorkerInteractionReach);
    }

    /// <summary>The Elevation level under <paramref name="point"/>; 0 without a generated Map.</summary>
    public static int LevelAt(MatchController controller, Vector3 point) => controller.Map?.Terrain.LevelAt(point.ToNumerics()) ?? 0;

    private static GroundDistanceField FieldFor(MapTerrain terrain, Building hq)
    {
        return _fields.GetValue(hq, building =>
        {
            terrain.TryWorldToCell(BotQueries.GetWorldPosition(building).ToNumerics(), out int x, out int z);
            return GroundDistanceField.From(terrain, terrain.Index(x, z));
        });
    }
}
