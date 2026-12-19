using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.World;

namespace NexusClash.Tests.Shared;

internal static class NavTestHelper
{
    /// <summary>How far <see cref="ClosestPoint"/> looks for the navmesh along each axis.</summary>
    private static readonly System.Numerics.Vector3 _closestPointReach = new(32f, 16f, 32f);

    /// <summary>Builds the arena; its pathfinder is ready as soon as this returns, a frame is simulated for the scene.</summary>
    public static async Task<ArenaBuildResult> BuildArenaAndSyncAsync(
        ISceneRunner runner,
        Node3D parent,
        MatchConfig? config = null,
        GeneratedMap? map = null)
    {
        ArenaBuildResult arena = ArenaBuilder.BuildArena(parent, config, map: map);
        await runner.SimulateFrames(1);
        return arena;
    }

    /// <summary>The simulation's pathfinder; fails the test before the match initializes.</summary>
    public static IPathfinder Pathfinder(ArenaBuildResult arena) =>
        arena.MatchController.Simulation?.Pathfinder
        ?? throw new System.InvalidOperationException("Initialize the match before reading its pathfinder.");

    /// <summary>
    /// A pathfinder built from the arena Map's terrain alone, as the match builds its own: for checks
    /// on the Map's ground before any building or Deposit footprint is cut in.
    /// </summary>
    public static IPathfinder TerrainPathfinder(ArenaBuildResult arena) => new DotRecastPathfinder(arena.Map.Terrain);

    /// <summary>
    /// The navmesh point nearest <paramref name="point"/>, or a point at infinity when there is no
    /// navmesh within reach.
    /// </summary>
    public static Vector3 ClosestPoint(IPathfinder pathfinder, Vector3 point)
    {
        return pathfinder.TryFindNearestPoint(point.ToNumerics(), out System.Numerics.Vector3 nearest, _closestPointReach)
            ? nearest.ToGodot()
            : new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
    }

    /// <summary>The corners of the path from <paramref name="from"/> to <paramref name="to"/>; empty when there is none.</summary>
    public static Vector3[] FindPath(IPathfinder pathfinder, Vector3 from, Vector3 to)
    {
        IReadOnlyList<System.Numerics.Vector3> corners = pathfinder.FindPath(from.ToNumerics(), to.ToNumerics()).Corners;
        var path = new Vector3[corners.Count];
        for (int i = 0; i < corners.Count; i++)
        {
            path[i] = corners[i].ToGodot();
        }

        return path;
    }

    public static void DisposeArenaRoot(Node3D root)
    {
        if (root == null || !GodotObject.IsInstanceValid(root))
        {
            return;
        }

        root.GetParent()?.RemoveChild(root);
        root.Free();
    }
}
