using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Robots;

namespace NexusClash.Tests.Entities.Robots.Worker;

/// <summary>
/// GdUnit4 port of Unity's Editor/WorkerConstructionVerifier.cs (#37 / #49):
/// - Valid placement spends goods up-front and creates a damageable Construction site waiting for Workers
/// - Construction does not advance without assigned Workers in reach
/// - Diminishing returns for 1..4 assigned Workers in reach: 1x, 1.5x, 1.75x, 1.875x
/// - Assigned Workers still moving toward the site do not contribute until in reach
/// - Interruption (move order, Worker death) preserves progress and damage; any Worker can resume without extra cost
/// - Workers preserve cargo on valid build orders
/// - Workers go idle when a Construction site completes or is destroyed
/// - Build and gather orders stay distinct at Resource Stations (finished Station requires gather assignment)
/// - Mixed selections accept eligible reachable Workers and reject Combat robots without cancelling their orders
/// - Losing the last Worker leaves the HQ destruction result rule in effect
/// </summary>
[TestSuite]
public sealed class WorkerConstructionTests
{
    private static Deposit? FindNearestDeposit(MatchController match, RawResourceType type, Vector3 origin)
    {
        Deposit? best = null;
        float bestSqr = float.MaxValue;
        IReadOnlyList<Deposit> deposits = match.Deposits;
        for (int i = 0; i < deposits.Count; i++)
        {
            Deposit d = deposits[i];
            if (d == null || d.IsDepleted || !d.Visible || d.ResourceType != type)
            {
                continue;
            }

            Vector3 delta = d.GlobalPosition - origin;
            delta.Y = 0f;
            float sqr = delta.LengthSquared();
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = d;
            }
        }
        return best;
    }

    private static void WarpRobot(Robot robot, Vector3 targetPos, IPathfinder mapRid)
    {
        Vector3 pos = new(targetPos.X, 0f, targetPos.Z);
        if (MoveToTarget.TrySampleNavMesh(mapRid, pos, 5f, out Vector3 snapped))
        {
            pos = new Vector3(snapped.X, 0f, snapped.Z);
        }

        robot.GlobalPosition = pos;
        robot.Mover?.Stop();
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task WaitingForWorkerAndDiminishingReturns()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "WorkerConstructionWaitingScene" });
        Node3D root = new() { Name = "WorkerConstructionWaitingRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            IPathfinder mapRid = NavTestHelper.Pathfinder(arena);
            SideState playerSide = match.GetSide(SideId.Cyan);
            match.AddGoods(playerSide.Side, GoodType.Wood, 200);
            match.AddGoods(playerSide.Side, GoodType.Ore, 200);
            GoodAmounts beforeCost = match.GoodsOf(playerSide.Side);

            Vector3 siteHint = match.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 3f);
            Building site = VerifierPlacement.PlaceNear(match, SideId.Cyan, BuildingType.MetalFactory, siteHint, "Test MetalFactory");
            AssertThat(site).IsNotNull();
            AssertThat(site.IsUnderConstruction).IsTrue();

            GoodAmounts expectedCost = match.Config!.GetBuildingCost(BuildingType.MetalFactory);
            AssertThat(match.GoodsOf(playerSide.Side).Wood).IsEqual(beforeCost.Wood - expectedCost.Wood);
            AssertThat(match.GoodsOf(playerSide.Side).Ore).IsEqual(beforeCost.Ore - expectedCost.Ore);

            // Without Workers in reach, construction must NOT advance (Waiting for Worker).
            site.RunSimulationSeconds(5f, match);
            AssertThat(site.IsUnderConstruction).IsTrue();
            AssertThat(site.ConstructionProgress).IsEqualApprox(0f, 0.001f);
            AssertThat(site.ActiveBuilderCount).IsEqual(0);
            AssertThat(site.ConstructionSpeedMultiplier).IsEqualApprox(0f, 0.001f);

            // Verify mixed selection: Combat robot is rejected (keeps its order), Workers are accepted.
            IReadOnlyList<Robot> workers = match.GetRobots(SideId.Cyan);
            AssertThat(workers.Count).IsGreaterEqual(4);
            Robot combat = match.SpawnRobot(
                SideId.Cyan,
                RobotType.CombatRobot,
                match.PlayerHq.GlobalPosition + new Vector3(3f, 0f, -3f));

            // Place all 4 Workers far away first so we can confirm MovingToConstructionSite does NOT contribute.
            for (int i = 0; i < 4; i++)
            {
                WarpRobot(workers[i], site.GlobalPosition + new Vector3(12f + i * 1.5f, 0f, 0f), mapRid);
            }

            // Give Combat robot a move order and confirm rejected build order does NOT cancel it.
            Vector3 combatDest = match.PlayerHq.GlobalPosition + new Vector3(10f, 0f, 10f);
            AssertThat(RobotCommandService.IssueMoveOrder(combat, combatDest).AllAccepted).IsTrue();
            AssertThat(combat.Mover!.IsMoving).IsTrue();

            BuildOrderResult mixedResult = RobotCommandService.IssueBuildOrder(new[] { combat, workers[0] }, site);
            AssertThat(mixedResult.AcceptedCount).IsEqual(1);
            AssertThat(mixedResult.RejectedCount).IsEqual(1);
            AssertThat(combat.Mover.IsMoving).IsTrue();
            AssertThat(workers[0].Worker!.State).IsEqual(WorkerState.MovingToConstructionSite);
            AssertThat(site.ActiveBuilderCount).IsEqual(0);

            site.RunSimulationSeconds(2f, match);
            AssertThat(site.ConstructionElapsed).IsEqualApprox(0f, 0.001f);

            // Test diminishing returns: 1x, 1.5x, 1.75x, 1.875x for 1..4 Workers in reach.
            float[] expectedMultipliers = { 1.0f, 1.5f, 1.75f, 1.875f };
            Vector3[] aroundOffsets =
            {
                new(site.FootprintSize.X * 0.5f + 0.7f, 0f, 0f),
                new(-(site.FootprintSize.X * 0.5f + 0.7f), 0f, 0f),
                new(0f, 0f, site.FootprintSize.Y * 0.5f + 0.7f),
                new(0f, 0f, -(site.FootprintSize.Y * 0.5f + 0.7f))
            };

            float expectedElapsed = 0f;
            for (int count = 1; count <= 4; count++)
            {
                Robot w = workers[count - 1];
                WarpRobot(w, site.GlobalPosition + aroundOffsets[count - 1], mapRid);
                BuildOrderResult res = RobotCommandService.IssueBuildOrder(w, site);
                AssertThat(res.AllAccepted).IsTrue();
                w.Worker!.TickWorker(0.05f, match);
                AssertThat(w.Worker.State).IsEqual(WorkerState.Building);
                AssertThat(site.ActiveBuilderCount).IsEqual(count);
                AssertThat(site.ConstructionSpeedMultiplier).IsEqualApprox(expectedMultipliers[count - 1], 0.001f);

                float stepDt = 1.0f;
                site.RunSimulationSeconds(stepDt, match);
                expectedElapsed += stepDt * expectedMultipliers[count - 1];
                AssertThat(site.ConstructionElapsed).IsEqualApprox(expectedElapsed, 0.01f);
            }
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task InterruptionDeathResumptionCargoPreservationAndCompletion()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "WorkerConstructionResumeScene" });
        Node3D root = new() { Name = "WorkerConstructionResumeRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            IPathfinder mapRid = NavTestHelper.Pathfinder(arena);
            SideState playerSide = match.GetSide(SideId.Cyan);
            match.AddGoods(playerSide.Side, GoodType.Wood, 200);
            match.AddGoods(playerSide.Side, GoodType.Ore, 200);

            Building site = VerifierPlacement.PlaceNear(
                match,
                SideId.Cyan,
                BuildingType.MetalFactory,
                match.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 3f),
                "Resume MetalFactory");
            float baseDuration = site.ConstructionDuration;
            AssertThat(baseDuration).IsGreaterEqual(6f);

            Robot w1 = match.GetRobots(SideId.Cyan)[0];
            Robot w2 = match.GetRobots(SideId.Cyan)[1];
            Vector3 edgeSpot = site.GlobalPosition + new Vector3(site.FootprintSize.X * 0.5f + 0.7f, 0f, 0f);
            WarpRobot(w1, edgeSpot, mapRid);

            // Give w1 retained Wood cargo and confirm valid build order preserves cargo.
            w1.Worker!.ApplyReplicatedState(WorkerState.Idle, RawResourceType.Wood, 4, null);
            AssertThat(RobotCommandService.IssueBuildOrder(w1, site).AllAccepted).IsTrue();
            AssertThat(w1.Worker.CargoAmount).IsEqual(4);
            AssertThat(w1.Worker.CargoType).IsEqual(RawResourceType.Wood);

            w1.Worker.TickWorker(0.05f, match);
            site.RunSimulationSeconds(3.0f, match);
            float progressAfterFirstWork = site.ConstructionElapsed;
            AssertThat(progressAfterFirstWork).IsEqualApprox(3.0f, 0.01f);

            // Damage the Construction site while under construction.
            int damageAmount = 50;
            int expectedHp = site.MaxHp - damageAmount;
            site.TakeDamage(damageAmount);
            AssertThat(site.CurrentHp).IsEqual(expectedHp);

            // Interrupt w1 with a move order -> progress and damage retained, site waits for Worker.
            Vector3 awaySpot = match.PlayerHq.GlobalPosition + new Vector3(12f, 0f, -4f);
            AssertThat(RobotCommandService.IssueMoveOrder(w1, awaySpot).AllAccepted).IsTrue();
            AssertThat(w1.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(w1.Worker.AssignedConstructionSite).IsNull();
            AssertThat(site.ActiveBuilderCount).IsEqual(0);

            site.RunSimulationSeconds(5.0f, match);
            AssertThat(site.ConstructionElapsed).IsEqualApprox(progressAfterFirstWork, 0.01f);
            AssertThat(site.CurrentHp).IsEqual(expectedHp);

            // Replacement Worker w2 resumes without charging extra goods, then dies partway.
            GoodAmounts stockpileBeforeResume = match.GoodsOf(playerSide.Side);
            WarpRobot(w2, edgeSpot, mapRid);
            AssertThat(RobotCommandService.IssueBuildOrder(w2, site).AllAccepted).IsTrue();
            AssertThat(match.GoodsOf(playerSide.Side).Equals(stockpileBeforeResume)).IsTrue();
            w2.Worker!.TickWorker(0.05f, match);
            site.RunSimulationSeconds(2.0f, match);
            float progressAfterSecondWork = site.ConstructionElapsed;
            AssertThat(progressAfterSecondWork).IsEqualApprox(5.0f, 0.01f);

            // Kill w2 -> site retains progress & damage and stops advancing.
            w2.TakeDamage(999);
            AssertThat(w2.IsAlive).IsFalse();
            AssertThat(site.ActiveBuilderCount).IsEqual(0);
            site.RunSimulationSeconds(4.0f, match);
            AssertThat(site.ConstructionElapsed).IsEqualApprox(progressAfterSecondWork, 0.01f);

            // Worker w3 completes the remaining duration -> site becomes operational (retaining damage) and w3 goes idle.
            Robot w3 = match.GetRobots(SideId.Cyan)[1]; // index shifted after w2 died
            WarpRobot(w3, edgeSpot, mapRid);
            AssertThat(RobotCommandService.IssueBuildOrder(w3, site).AllAccepted).IsTrue();
            w3.Worker!.TickWorker(0.05f, match);
            site.RunSimulationSeconds(baseDuration, match);

            AssertThat(site.IsOperational).IsTrue();
            AssertThat(site.IsUnderConstruction).IsFalse();
            AssertThat(site.CurrentHp).IsEqual(expectedHp);
            AssertThat(w3.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(w3.Worker.AssignedConstructionSite).IsNull();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task SiteDestructionAndDistinctStationOrders()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "WorkerConstructionStationScene" });
        Node3D root = new() { Name = "WorkerConstructionStationRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            IPathfinder mapRid = NavTestHelper.Pathfinder(arena);
            SideState playerSide = match.GetSide(SideId.Cyan);
            match.AddGoods(playerSide.Side, GoodType.Wood, 200);
            match.AddGoods(playerSide.Side, GoodType.Ore, 200);

            Deposit? woodDeposit = FindNearestDeposit(match, RawResourceType.Wood, match.PlayerHq!.GlobalPosition);
            AssertThat(woodDeposit).IsNotNull();
            Robot w1 = match.GetRobots(SideId.Cyan)[0];
            Robot w2 = match.GetRobots(SideId.Cyan)[1];
            WarpRobot(w1, woodDeposit!.GlobalPosition + new Vector3(2.5f, 0f, 0f), mapRid);

            // Place a Wood Station near the Wood Deposit.
            Building woodStation = VerifierPlacement.PlaceNear(
                match,
                SideId.Cyan,
                BuildingType.WoodStation,
                woodDeposit.GlobalPosition + new Vector3(3.5f, 0f, 2.0f),
                "Test WoodStation",
                maxRadius: 8f);
            AssertThat(woodStation).IsNotNull();
            AssertThat(woodStation.IsUnderConstruction).IsTrue();

            // Gather order on under-construction Resource Station must be rejected.
            AssignWorkerOrderResult gatherOnSite = RobotCommandService.IssueAssignWorkerOrder(w1, woodStation);
            AssertThat(gatherOnSite.AnyAccepted).IsFalse();

            // Build order on under-construction Resource Station must be accepted.
            Vector3 stationEdge = woodStation.GlobalPosition + new Vector3(woodStation.FootprintSize.X * 0.5f + 0.7f, 0f, 0f);
            WarpRobot(w1, stationEdge, mapRid);
            BuildOrderResult buildStation = RobotCommandService.IssueBuildOrder(w1, woodStation);
            AssertThat(buildStation.AllAccepted).IsTrue();
            w1.Worker!.TickWorker(0.05f, match);
            AssertThat(w1.Worker.State).IsEqual(WorkerState.Building);

            // Complete the Wood Station -> w1 must go Idle (NOT auto-gather!).
            woodStation.RunSimulationSeconds(woodStation.ConstructionDuration + 1f, match);
            AssertThat(woodStation.IsOperational).IsTrue();
            AssertThat(w1.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(w1.Worker.AssignedStation).IsNull();
            AssertThat(w1.Worker.AssignedConstructionSite).IsNull();

            // Build order on completed Resource Station must be rejected.
            BuildOrderResult buildComplete = RobotCommandService.IssueBuildOrder(w1, woodStation);
            AssertThat(buildComplete.AnyAccepted).IsFalse();

            // Gather order on completed Resource Station must be accepted.
            AssignWorkerOrderResult gatherComplete = RobotCommandService.IssueAssignWorkerOrder(w1, woodStation);
            AssertThat(gatherComplete.AllAccepted).IsTrue();
            AssertThat(w1.Worker.AssignedStation).IsSame(woodStation);
            AssertThat(w1.Worker.State).IsNotEqual(WorkerState.Idle);

            // Site destruction sends assigned Workers idle on their next tick and synchronously rebakes navmesh.
            Building turretSite = VerifierPlacement.PlaceNear(
                match,
                SideId.Cyan,
                BuildingType.Turret,
                match.PlayerHq.GlobalPosition + new Vector3(6f, 0f, -3f),
                "Doomed Turret");
            Vector3 turretPos = turretSite.GlobalPosition;
            Vector3 turretEdge = turretPos + new Vector3(turretSite.FootprintSize.X * 0.5f + 0.7f, 0f, 0f);
            WarpRobot(w2, turretEdge, mapRid);
            AssertThat(RobotCommandService.IssueBuildOrder(w2, turretSite).AllAccepted).IsTrue();
            w2.Worker!.TickWorker(0.05f, match);
            AssertThat(w2.Worker.State).IsEqual(WorkerState.Building);

            turretSite.DestroyBuilding();
            w2.Worker.TickWorker(0.05f, match); // the Worker notices its lost site on its next tick
            AssertThat(w2.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(w2.Worker.AssignedConstructionSite).IsNull();

            // Same-frame navmesh restoration check after destruction.
            Vector3 restored = NavTestHelper.ClosestPoint(mapRid, turretPos);
            float restoredDist = new Vector2(restored.X - turretPos.X, restored.Z - turretPos.Z).Length();
            AssertThat(restoredDist).IsLess(0.35f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task LosingLastWorkerLeavesHqRuleInEffect()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "WorkerConstructionLastWorkerScene" });
        Node3D root = new() { Name = "WorkerConstructionLastWorkerRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            SideState playerSide = match.GetSide(SideId.Cyan);
            List<Robot> playerWorkers = new(playerSide.Robots);
            for (int i = 0; i < playerWorkers.Count; i++)
            {
                playerWorkers[i].TakeDamage(999);
            }

            AssertThat(playerSide.LiveRobotCount).IsEqual(0);
            AssertThat(match.HasMatchEnded).IsFalse();

            match.OrangeHq!.TakeDamage(match.OrangeHq.MaxHp);
            AssertThat(match.HasMatchEnded).IsTrue();
            AssertThat(match.WinningSide).IsEqual(SideId.Cyan);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
