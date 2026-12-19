using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Orders;

[TestSuite]
public sealed class NavigationAndStressTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task VerifyNavigationAndStressProfile100Agents20Buildings()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "StressRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            Rid mapRid = arena.NavigationRegion.GetNavigationMap();
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            float expectedIdlePriority = MoveToTarget.MapUnityAvoidancePriority(MoveToTarget.DefaultIdlePriority);
            float expectedMovingPriority = MoveToTarget.MapUnityAvoidancePriority(MoveToTarget.DefaultMovingPriority);

            // 1. Verify opening Workers on both sides use NavigationAgent3D with avoidance and idle priority.
            VerifySideAgents(match.GetRobots(SideId.Cyan), expectedIdlePriority);
            VerifySideAgents(match.GetRobots(SideId.Orange), expectedIdlePriority);

            // 2. Place 18 more buildings (total 20 buildings including PlayerHQ + OrangeHQ) with carving NavigationObstacle3Ds.
            BuildingType[] types =
            {
                BuildingType.WoodStation, BuildingType.OreStation, BuildingType.CrystalStation,
                BuildingType.MetalFactory, BuildingType.RobotFactory, BuildingType.MunitionsFactory,
                BuildingType.Turret
            };

            int placedCount = 2; // PlayerHQ + OrangeHQ
            List<Vector3> occupiedCenters = new()
            {
                match.PlayerHq!.GlobalPosition,
                match.OrangeHq!.GlobalPosition
            };

            for (int i = 0; i < 9; i++)
            {
                BuildingType type = types[i % types.Length];
                if (TryPlaceStressBuilding(match, arena.BuildingsRoot, SideId.Cyan, type, match.PlayerHq.GlobalPosition, i, occupiedCenters))
                {
                    placedCount++;
                }
                if (TryPlaceStressBuilding(match, arena.BuildingsRoot, SideId.Orange, type, match.OrangeHq.GlobalPosition, i, occupiedCenters))
                {
                    placedCount++;
                }
            }

            AssertThat(placedCount).IsEqual(20);

            // Verify every building has a carving NavigationObstacle3D.
            foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
            {
                IReadOnlyList<Building> buildings = match.GetBuildings(side);
                for (int i = 0; i < buildings.Count; i++)
                {
                    NavigationObstacle3D? obs = buildings[i].NavObstacle;
                    AssertThat(obs).IsNotNull();
                    AssertThat(obs!.AffectNavigationMesh).IsTrue();
                    AssertThat(obs.CarveNavigationMesh).IsTrue();
                }
            }

            // Profile one synchronous bake on the full 96x96 arena with 20 buildings.
            uint iterBeforeBake = NavigationServer3D.MapGetIterationId(mapRid);
            var singleBakeWatch = Stopwatch.StartNew();
            ArenaBuilder.RebakeNavigationSync(arena.NavigationRegion);
            singleBakeWatch.Stop();
            double singleBakeMs = singleBakeWatch.Elapsed.TotalMilliseconds;
            await NavTestHelper.WaitForNavMapSync(runner, mapRid, iterBeforeBake);

            AssertThat(arena.NavigationRegion.NavigationMesh.GetPolygonCount()).IsGreater(0);

            // 3. Spawn up to 100 agents total (50 Player, 50 Orange) on the baked NavMesh.
            SpawnStressRobots(match, mapRid, SideId.Cyan, match.PlayerHq.GlobalPosition, 50);
            SpawnStressRobots(match, mapRid, SideId.Orange, match.OrangeHq.GlobalPosition, 50);

            int totalAgents = match.GetRobots(SideId.Cyan).Count + match.GetRobots(SideId.Orange).Count;
            AssertThat(totalAgents).IsGreaterEqual(100);
            await runner.SimulateFrames(1);

            // 4. Issue group move orders for both sides across the arena and profile pathfinding.
            var moveOrderWatch = Stopwatch.StartNew();
            MoveOrderResult playerMove = RobotCommandService.IssueMoveOrder(
                match.GetRobots(SideId.Cyan),
                new Vector3(12f, 0f, 12f),
                match.Config!.GroupDestinationSpacing);
            MoveOrderResult orangeMove = RobotCommandService.IssueMoveOrder(
                match.GetRobots(SideId.Orange),
                new Vector3(-12f, 0f, -12f),
                match.Config.GroupDestinationSpacing);
            moveOrderWatch.Stop();

            AssertThat(playerMove.AcceptedCount).IsGreaterEqual(40);
            AssertThat(orangeMove.AcceptedCount).IsGreaterEqual(40);

            // Verify moving agents switched avoidance priority to mapped moving priority (0.60).
            int movingPriorityOk = 0;
            IReadOnlyList<Robot> playerRobots = match.GetRobots(SideId.Cyan);
            for (int i = 0; i < playerRobots.Count; i++)
            {
                if (playerRobots[i].Mover!.IsMoving
                    && Mathf.Abs(playerRobots[i].Mover!.AvoidancePriority - expectedMovingPriority) < 0.001f)
                {
                    movingPriorityOk++;
                }
            }
            AssertThat(movingPriorityOk).IsGreaterEqual(40);

            // Step simulation frames under 100-agent / 20-building load.
            var simWatch = Stopwatch.StartNew();
            await runner.SimulateFrames(15);
            simWatch.Stop();

            GD.Print(
                $"[NexusClash] Stress profile passed: {totalAgents} agents, {placedCount} buildings | " +
                $"Single full-arena sync rebake (20 buildings): {singleBakeMs:F2} ms | " +
                $"100-agent group pathing: {moveOrderWatch.Elapsed.TotalMilliseconds:F2} ms (P={playerMove.AcceptedCount}, Orange={orangeMove.AcceptedCount}) | " +
                $"15 sim frames: {simWatch.Elapsed.TotalMilliseconds:F2} ms.");
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static void VerifySideAgents(IReadOnlyList<Robot> robots, float expectedIdlePriority)
    {
        AssertThat(robots.Count).IsGreater(0);
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            AssertThat(r.Mover).IsNotNull();
            AssertThat(r.Mover!.Agent).IsNotNull();
            AssertThat(r.Mover!.Agent!.AvoidanceEnabled).IsFalse();
            AssertThat(r.Mover.AvoidancePriority).IsEqualApprox(expectedIdlePriority, 0.001f);
        }
    }

    private static bool TryPlaceStressBuilding(
        MatchController match,
        Node buildingsRoot,
        SideId side,
        BuildingType type,
        Vector3 anchor,
        int seed,
        List<Vector3> occupiedCenters)
    {
        Vector3 toCenter = Vector3.Zero - anchor;
        toCenter.Y = 0f;
        Vector3 forward = toCenter.LengthSquared() > 0.01f ? toCenter.Normalized() : Vector3.Forward;
        Vector3 right = Vector3.Up.Cross(forward).Normalized();

        for (int ring = 1; ring <= 6; ring++)
        {
            for (int angleIdx = 0; angleIdx < 16; angleIdx++)
            {
                float angle = ((angleIdx + seed * 3) % 16) * (Mathf.Pi * 2f / 16f);
                float dist = 7f + ring * 5.5f;
                Vector3 pos = anchor + (forward * Mathf.Cos(angle) + right * Mathf.Sin(angle)) * dist;
                pos.Y = 0f;

                if (Mathf.Abs(pos.X) > 42f || Mathf.Abs(pos.Z) > 42f)
                {
                    continue;
                }

                bool overlaps = false;
                for (int o = 0; o < occupiedCenters.Count; o++)
                {
                    if (new Vector2(pos.X - occupiedCenters[o].X, pos.Z - occupiedCenters[o].Z).Length() < 5.5f)
                    {
                        overlaps = true;
                        break;
                    }
                }
                if (overlaps)
                {
                    continue;
                }

                Building placed = ArenaBuilder.CreateBuildingNode(
                    $"{side}_{type}_{seed}",
                    pos,
                    side,
                    type,
                    match.Config,
                    buildingsRoot);
                match.RegisterBuilding(placed);
                occupiedCenters.Add(pos);
                return true;
            }
        }

        return false;
    }

    private static void SpawnStressRobots(MatchController match, Rid mapRid, SideId side, Vector3 anchor, int targetTotal)
    {
        Vector3 toCenter = Vector3.Zero - anchor;
        toCenter.Y = 0f;
        Vector3 forward = toCenter.LengthSquared() > 0.01f ? toCenter.Normalized() : Vector3.Forward;
        Vector3 right = Vector3.Up.Cross(forward).Normalized();
        float yaw = Mathf.Atan2(forward.X, forward.Z);

        int index = 0;
        while (match.GetRobots(side).Count < targetTotal && index < 250)
        {
            int row = index / 10;
            int col = index % 10;
            Vector3 candidate = anchor + forward * (10f + row * 2.4f) + right * ((col - 4.5f) * 2.4f);
            index++;

            if (Mathf.Abs(candidate.X) > 44f || Mathf.Abs(candidate.Z) > 44f)
            {
                continue;
            }

            if (!MoveToTarget.TrySampleNavMesh(mapRid, candidate, 3f, out Vector3 snapped))
            {
                continue;
            }

            RobotType type = (index % 2 == 0) ? RobotType.CombatRobot : RobotType.Worker;
            match.SpawnRobot(side, type, snapped, yaw);
        }
    }
}
