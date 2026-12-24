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
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Tests.Systems.Orders;

/// <summary>
/// The game under load: 100 Robot views and 20 building views bound to the match, a group move for
/// each Side from the command service, and frames stepping. Pathfinding and avoidance rules are
/// simulation tests (PathfinderTests, RobotAvoidanceTests).
/// </summary>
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
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            IPathfinder mapRid = NavTestHelper.Pathfinder(arena);
            await runner.SimulateFrames(1);

            // 2. Place 18 more buildings (total 20 buildings including PlayerHQ + OrangeHQ) with navigation footprints.
            DefinitionId[] types =
            {
                BuildingIds.WoodStation, BuildingIds.OreStation, BuildingIds.CrystalStation,
                BuildingIds.MetalFactory, BuildingIds.RobotFactory, BuildingIds.MunitionsFactory,
                BuildingIds.Turret
            };

            int placedCount = 2; // PlayerHQ + OrangeHQ
            List<Vector3> occupiedCenters = new()
            {
                match.PlayerHq!.GlobalPosition,
                match.OrangeHq!.GlobalPosition
            };

            for (int i = 0; i < 9; i++)
            {
                DefinitionId type = types[i % types.Length];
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

            // Every building node is bound to its match building.
            foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
            {
                IReadOnlyList<Building> buildings = match.GetBuildings(side);
                for (int i = 0; i < buildings.Count; i++)
                {
                    AssertThat(buildings[i].IsBound).IsTrue();
                }
            }

            // Profile one full navmesh rebuild of the arena with 20 buildings (as a keyframe restore does).
            var singleBakeWatch = Stopwatch.StartNew();
            mapRid.Restore(new List<KeyValuePair<EntityId, NavFootprint>>(mapRid.Footprints), [], mapRid.NavigationVersion);
            singleBakeWatch.Stop();
            double singleBakeMs = singleBakeWatch.Elapsed.TotalMilliseconds;

            // 3. Spawn up to 100 agents total (50 Player, 50 Orange) on the baked NavMesh. The debug
            // full-map reveal draws every Robot, Orange's included, so both sides take orders by node.
            match.FogOfWar!.ToggleFullMapReveal();
            AssertThat(match.FogOfWar.IsFullMapRevealEnabled).IsTrue();
            SpawnStressRobots(match, SideId.Cyan, match.PlayerHq.GlobalPosition, 50);
            SpawnStressRobots(match, SideId.Orange, match.OrangeHq.GlobalPosition, 50);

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

            match.RunTicks(1);

            int moving = 0;
            foreach (Robot robot in match.GetRobots(SideId.Cyan))
            {
                moving += robot.Mover!.IsMoving ? 1 : 0;
            }

            AssertThat(moving).IsGreaterEqual(40);

            // Step simulation frames under 100-agent / 20-building load.
            var simWatch = Stopwatch.StartNew();
            await runner.SimulateFrames(15);
            simWatch.Stop();

            GD.Print(
                $"[NexusClash] Stress profile passed: {totalAgents} agents, {placedCount} buildings | " +
                $"Single full-arena navmesh rebuild (20 buildings): {singleBakeMs:F2} ms | " +
                $"100-agent group pathing: {moveOrderWatch.Elapsed.TotalMilliseconds:F2} ms (P={playerMove.AcceptedCount}, Orange={orangeMove.AcceptedCount}) | " +
                $"15 sim frames: {simWatch.Elapsed.TotalMilliseconds:F2} ms.");
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static bool TryPlaceStressBuilding(
        MatchController match,
        Node buildingsRoot,
        SideId side,
        DefinitionId type,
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

    private static void SpawnStressRobots(MatchController match, SideId side, Vector3 anchor, int targetTotal)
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

            if (!match.Simulation!.TrySampleNavMesh(candidate.ToNumerics(), 3f, out System.Numerics.Vector3 sampled))
            {
                continue;
            }

            Vector3 snapped = sampled.ToGodot();

            DefinitionId type = (index % 2 == 0) ? RobotIds.CombatRobot : RobotIds.Worker;
            match.SpawnRobot(side, type, snapped, yaw);
        }
    }
}
