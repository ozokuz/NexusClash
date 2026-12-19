using System;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Tests.World;

/// <summary>
/// The baked navmesh follows a stepped Map: Robots climb between levels only over Ramps and
/// never across a Cliff. Uses <see cref="ElevationTestMaps.TwoLevelMap"/>.
/// </summary>
[TestSuite]
public sealed class MapGroundElevationTests
{
    private static readonly Vector3 _lowPoint = new(-12f, 0f, 0f);
    private static readonly Vector3 _highPoint = new(16f, MapTerrain.LevelHeight, 0f);

    [TestCase]
    [RequireGodotRuntime]
    public async Task PathsClimbToHighGroundOnlyOverTheRamp()
    {
        await WithArena(withRamp: true, (arena, terrain) =>
        {
            IPathfinder mapRid = NavTestHelper.TerrainPathfinder(arena);
            Vector3[] path = NavTestHelper.FindPath(mapRid, _lowPoint, _highPoint);

            AssertThat(path.Length).IsGreater(1);
            AssertThat(path[^1].DistanceTo(_highPoint)).IsLess(1f);
            AssertPathFollowsGround(terrain, path);

            // The path crosses the Ramp's cells on its way up.
            bool usedRamp = false;
            ForEachSample(path, point => usedRamp |= terrain.TryWorldToCell(point.ToNumerics(), out int x, out int z)
                && terrain.IsRamp(terrain.Index(x, z)));
            AssertThat(usedRamp).IsTrue();

            // Buildings and Deposits stand on their ground: the Orange HQ is on the high level.
            AssertThat(arena.OrangeHq.GlobalPosition.Y).IsEqual(MapTerrain.LevelHeight);
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task CliffsBlockEveryPathWhenThereIsNoRamp()
    {
        await WithArena(withRamp: false, (arena, _) =>
        {
            IPathfinder mapRid = NavTestHelper.TerrainPathfinder(arena);
            Vector3[] path = NavTestHelper.FindPath(mapRid, _lowPoint, _highPoint);

            // The best the low ground offers stops short of the high level.
            AssertThat(path.Length).IsGreater(0);
            AssertThat(path[^1].Y).IsLess(1f);
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task CameraKeepsItsHeightOverCliffsAndPicksTheGroundItSees()
    {
        await WithArena(withRamp: true, (arena, terrain) =>
        {
            RtsCameraController camera = arena.CameraController;
            camera.InitializeForMatch(arena.MatchController);

            camera.CenterOn(new Vector3(-12f, 0f, 0f));
            AssertThat(camera.FocusPoint.Y).IsEqual(0f);
            float lowHeight = camera.GlobalPosition.Y;

            // Over the high ground the focus stays on the base level, so the camera doesn't rise.
            camera.CenterOn(new Vector3(20f, 0f, 10f));
            AssertThat(camera.FocusPoint.Y).IsEqual(0f);
            AssertThat(camera.GlobalPosition.Y).IsEqualApprox(lowHeight, 0.001f);

            // The view ray through the focus meets the high ground first, short of the base plane.
            Vector3 forward = -camera.GlobalTransform.Basis.Z;
            AssertThat(terrain.TryIntersectRay(camera.GlobalPosition.ToNumerics(), forward.ToNumerics(), out System.Numerics.Vector3 terrainHit)).IsTrue();
            Vector3 hit = terrainHit.ToGodot();
            AssertThat(hit.Y).IsEqualApprox(MapTerrain.LevelHeight, 0.05f);
            AssertThat(hit.DistanceTo(camera.GlobalPosition)).IsLess(camera.FocusPoint.DistanceTo(camera.GlobalPosition));
        });
    }

    /// <summary>
    /// Every point along the path stays close to the ground under it. The baked navmesh floats
    /// up to about 0.7 m above the mesh; crossing a 2 m Cliff would leave a far larger gap.
    /// </summary>
    private static void AssertPathFollowsGround(MapTerrain terrain, Vector3[] path)
    {
        ForEachSample(path, point =>
        {
            float ground = terrain.HeightAt(point.ToNumerics());
            AssertThat(Math.Abs(point.Y - ground)).OverrideFailureMessage(
                $"Path point {point} is {point.Y - ground:0.00} m off the ground; it crossed a Cliff.").IsLess(1f);
        });
    }

    private static void ForEachSample(Vector3[] path, Action<Vector3> visit)
    {
        for (int i = 1; i < path.Length; i++)
        {
            int steps = Math.Max(1, (int)(path[i - 1].DistanceTo(path[i]) / 0.25f));
            for (int s = 0; s <= steps; s++)
            {
                visit(path[i - 1].Lerp(path[i], s / (float)steps));
            }
        }
    }

    private static async Task WithArena(bool withRamp, Action<ArenaBuildResult, MapTerrain> check)
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "ArenaRoot" };
        runner.Scene().AddChild(root);

        try
        {
            GeneratedMap map = ElevationTestMaps.TwoLevelMap(withRamp);
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, MatchConfig.LoadDefault(), map);
            check(arena, map.Terrain);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
