using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Tests.Shared;
using NexusClash.Match;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Tests.World;

[TestSuite]
public sealed class ArenaAndNavigationRebakeTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task ArenaBuildsTheGeneratedOutlineHqsAndBakedNavMesh()
    {
        ISceneRunner runner = ISceneRunner.Load(CreateEmptyTestScene());
        Node3D root = new() { Name = "ArenaRoot" };
        runner.Scene().AddChild(root);

        try
        {
            var config = MatchConfig.LoadDefault();
            config.MapSettings = TestMapSettings.Standard(MapShape.Round, 96, 96);
            config.MapSeed = 77;
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, config);
            // The match puts the HQ footprints into the navmesh when it starts.
            arena.MatchController.InitializeMatch();
            IPathfinder mapRid = NavTestHelper.Pathfinder(arena);

            AssertThat(arena.Ground).IsNotNull();
            AssertThat(arena.PlayerHq.GlobalPosition).IsEqual(arena.Map.PlayerHq.ToGodot());
            AssertThat(arena.OrangeHq.GlobalPosition).IsEqual(arena.Map.OrangeHq.ToGodot());
            AssertThat(arena.MatchController.Map).IsSame(arena.Map);
            AssertThat(arena.MatchController.MapSize).IsEqual(new Vector2(96f, 96f));
            AssertThat(arena.MatchController.Pathfinder).IsSame(mapRid);

            // The open centre of a Round map is on the NavMesh.
            Vector3 centerClosest = NavTestHelper.ClosestPoint(mapRid, Vector3.Zero);
            AssertThat(new Vector2(centerClosest.X, centerClosest.Z).Length()).IsLess(0.35f);

            // A corner of the bounding square lies outside the Round outline and can't be walked on.
            Vector3 corner = new(-46f, 0f, -46f);
            Vector3 cornerClosest = NavTestHelper.ClosestPoint(mapRid, corner);
            AssertThat(new Vector2(cornerClosest.X - corner.X, cornerClosest.Z - corner.Z).Length()).IsGreater(8f);
            AssertThat(new Vector2(cornerClosest.X, cornerClosest.Z).Length()).IsLessEqual(48.5f);

            // A ground path joins the two HQs' approaches.
            Vector3 start = arena.Map.PlayerHq.ToGodot().MoveToward(arena.Map.OrangeHq.ToGodot(), 5f);
            Vector3 goal = arena.Map.OrangeHq.ToGodot().MoveToward(arena.Map.PlayerHq.ToGodot(), 5f);
            Vector3[] path = NavTestHelper.FindPath(mapRid, start, goal);
            AssertThat(path.Length).IsGreater(1);
            AssertThat(new Vector2(path[^1].X - goal.X, path[^1].Z - goal.Z).Length()).IsLess(1.0f);

            // The Player HQ's centre is carved out of the NavMesh.
            Vector3 hqPoint = arena.Map.PlayerHq.ToGodot();
            Vector3 hqClosest = NavTestHelper.ClosestPoint(mapRid, hqPoint);
            AssertThat(new Vector2(hqClosest.X - hqPoint.X, hqClosest.Z - hqPoint.Z).Length()).IsGreater(1.5f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task GeneratedObstaclesHaveSolidFootprintsAndCarveTheBakedNavMesh()
    {
        ISceneRunner runner = ISceneRunner.Load(CreateEmptyTestScene());
        Node3D root = new() { Name = "ArenaRoot" };
        runner.Scene().AddChild(root);

        try
        {
            var config = MatchConfig.LoadDefault();
            config.MapSettings = MatchSettings.Default.Map with { ObstacleDensity = 100, ObstacleBias = 100 };
            config.MapSeed = 17;
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, config);
            IPathfinder navMap = NavTestHelper.Pathfinder(arena);
            PhysicsDirectSpaceState3D space = root.GetWorld3D().DirectSpaceState;
            AssertThat(arena.Map.Obstacles.Count).IsGreater(0);
            foreach (GeneratedObstacle obstacle in arena.Map.Obstacles)
            {
                Vector3 center = obstacle.GroundCenter.ToGodot();
                Vector3 closest = NavTestHelper.ClosestPoint(navMap, center);
                AssertThat(new Vector2(closest.X - center.X, closest.Z - center.Z).Length()).IsGreater(1.4f);

                var ray = PhysicsRayQueryParameters3D.Create(
                    center + Vector3.Up * (obstacle.Size.Y + 1f), center - Vector3.Up);
                Godot.Collections.Dictionary hit = space.IntersectRay(ray);
                AssertThat(hit.ContainsKey("position")).IsTrue();
                AssertThat(hit["position"].AsVector3().Y).IsEqualApprox(center.Y + obstacle.Size.Y, 0.01f);
            }

            Vector3 start = arena.Map.PlayerHq.ToGodot().MoveToward(arena.Map.OrangeHq.ToGodot(), 5f);
            Vector3 goal = arena.Map.OrangeHq.ToGodot().MoveToward(arena.Map.PlayerHq.ToGodot(), 5f);
            Vector3[] path = NavTestHelper.FindPath(navMap, start, goal);
            AssertThat(path.Length).IsGreater(1);
            AssertThat(path[^1].DistanceTo(goal)).IsLess(1.0f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AStagedBoxObstacleCarvesTheNavmeshUntilItIsRemoved()
    {
        ISceneRunner runner = ISceneRunner.Load(CreateEmptyTestScene());
        Node3D root = new() { Name = "RebakeRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            arena.MatchController.InitializeMatch();
            IPathfinder mapRid = NavTestHelper.Pathfinder(arena);

            Vector3 testPoint = new(0f, 0f, 0f);
            Vector3 beforeClosest = NavTestHelper.ClosestPoint(mapRid, testPoint);
            AssertThat(new Vector2(beforeClosest.X, beforeClosest.Z).Length()).IsLess(0.35f);

            // Stage a 4x4 box obstacle at the origin: the match cuts it out at once.
            Node3D obstacle = ArenaBuilder.AddBoxObstacleAndSync(
                arena.MatchController,
                arena.BuildingsRoot,
                "TestBoxObstacle",
                testPoint,
                new Vector3(4f, 3f, 4f));

            Vector3 carvedClosest = NavTestHelper.ClosestPoint(mapRid, testPoint);
            float carvedDist = new Vector2(carvedClosest.X - testPoint.X, carvedClosest.Z - testPoint.Z).Length();
            AssertThat(carvedDist).IsGreater(1.6f);

            // Remove the box obstacle: the match takes it back out at once.
            ArenaBuilder.RemoveObstacleAndSync(arena.MatchController, obstacle);

            Vector3 restoredClosest = NavTestHelper.ClosestPoint(mapRid, testPoint);
            float restoredDist = new Vector2(restoredClosest.X - testPoint.X, restoredClosest.Z - testPoint.Z).Length();
            AssertThat(restoredDist).IsLess(0.35f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static Node3D CreateEmptyTestScene()
    {
        return new Node3D { Name = "TestScene" };
    }
}
