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

    /// <summary>The match's pathfinder; fails the test when the arena has none.</summary>
    public static IPathfinder Pathfinder(ArenaBuildResult arena) => Pathfinder(arena.MatchController);

    /// <summary>The match's pathfinder; fails the test when the match has none.</summary>
    public static IPathfinder Pathfinder(MatchController match) =>
        match.Pathfinder ?? throw new System.InvalidOperationException("The match has no pathfinder.");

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
    public static Vector3[] FindPath(IPathfinder pathfinder, Vector3 from, Vector3 to) =>
        MoveToTarget.FindPath(pathfinder, from, to);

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
