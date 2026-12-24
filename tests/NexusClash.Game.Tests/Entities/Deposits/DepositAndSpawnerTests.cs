using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.FogOfWar;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Deposits;

[TestSuite]
/// <summary>Exercises Deposit views through extraction, the match's cluster rolls, and reconciling with the simulation.</summary>
public sealed class DepositAndSpawnerTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void ADepositViewReportsItsFootprintEdgeAndPlayerVisibility()
    {
        Node3D root = new() { Name = "DepositUnitRoot" };
        try
        {
            var deposit = Deposit.Instantiate(RawResourceType.Wood);
            deposit.Position = new Vector3(4f, 0f, -2f);
            root.AddChild(deposit);

            // Closest edge point clamps onto the 2x2 footprint.
            Vector3 edge = deposit.GetClosestEdgePoint(new Vector3(10f, 0f, -2f));
            AssertThat(edge.X).IsEqualApprox(4f + 1f, 0.001f);
            AssertThat(edge.Z).IsEqualApprox(-2f, 0.001f);

            // Visibility toggling (for Fog of War #52).
            deposit.SetPlayerVisibility(VisibilityState.Unexplored, reveal: false);
            AssertThat(deposit.IsDiscoveredByPlayer).IsFalse();
            AssertThat(deposit.IsRenderedForPlayer).IsFalse();

            deposit.SetPlayerVisibility(VisibilityState.Explored, reveal: false);
            AssertThat(deposit.IsDiscoveredByPlayer).IsTrue();
            AssertThat(deposit.IsRenderedForPlayer).IsTrue();
        }
        finally
        {
            root.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AWorkerGatheringShrinksTheDepositAndEmptyingItDepletesItCleanly()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "DepositGatherTestScene" });
        Node3D root = new() { Name = "DepositGatherRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            NexusClash.Simulation.Matches.Match simulation = match.Simulation!;
            Building station = PlaceStationByTheNearestWood(match, arena.PlayerHq.GlobalPosition);
            Robot worker = match.GetSide(SideId.Cyan).Robots.First(robot => robot.SimulationState!.Gathering != null);

            match.Submit(MatchOrder.ForRobots(MatchOrderKind.AssignWorker, SideId.Cyan, [worker.Id], station.Id));
            match.RunTicks(1);
            EntityId gathered = worker.SimulationState!.Gathering!.Deposit;
            AssertThat(gathered.IsNone).IsFalse();
            AssertThat(match.TryGetDeposit(gathered, out Deposit? found)).IsTrue();
            Deposit deposit = found!;
            Node3D visuals = deposit.GetNode<Node3D>("Visuals");
            StaticBody3D hitBody = deposit.HitBody!;
            int changedCount = 0;
            bool depletedFired = false;
            deposit.Changed += _ => changedCount++;
            deposit.Depleted += _ => depletedFired = true;
            AssertThat(deposit.RemainingYield).IsEqual(deposit.MaxYield);
            AssertThat(visuals.Scale.X).IsEqualApprox(1f, 0.001f);

            // The Worker walks over and fills its cargo out of the Deposit.
            for (int tick = 0; tick < 60 * TickRate.TicksPerSecond && deposit.RemainingYield == deposit.MaxYield; tick++)
            {
                match.RunTicks(1);
            }

            AssertThat(deposit.RemainingYield).IsLess(deposit.MaxYield);
            AssertThat(changedCount).IsGreater(0);
            AssertThat(depletedFired).IsFalse();
            AssertThat(visuals.Scale.X).IsLess(1f);
            AssertThat(visuals.Scale.X).IsGreater(0.55f);

            // The rest goes at once: the view hides and stops blocking.
            simulation.ExtractFromDeposit(gathered, deposit.RemainingYield);
            match.RunTicks(1);
            AssertThat(deposit.RemainingYield).IsEqual(0);
            AssertThat(deposit.IsDepleted).IsTrue();
            AssertThat(depletedFired).IsTrue();
            AssertThat(deposit.Visible).IsFalse();
            AssertThat(hitBody.CollisionLayer).IsEqual(0u);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    /// <summary>Places and finishes a Wood Station for Cyan beside the Wood Deposit nearest <paramref name="hq"/>.</summary>
    private static Building PlaceStationByTheNearestWood(MatchController match, Vector3 hq)
    {
        Deposit wood = match.Deposits
            .Where(deposit => deposit.ResourceType == RawResourceType.Wood)
            .OrderBy(deposit => deposit.GlobalPosition.DistanceTo(hq))
            .First();
        foreach (float distance in new[] { 3.5f, 4.5f, 5.5f, 7f })
        {
            for (int step = 0; step < 12; step++)
            {
                float angle = step * Mathf.Tau / 12f;
                Vector3 at = wood.GlobalPosition + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                if (match.TryPlaceBuilding(SideId.Cyan, BuildingIds.WoodStation, at, out Building? station, out _))
                {
                    MatchStaging.FinishConstruction(station);
                    return station;
                }
            }
        }

        throw new System.InvalidOperationException("No room for a Wood Station by the nearest Wood.");
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task MatchInitializeSpawnsTheMapsClustersAsDeposits()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "DepositSpawnerTestScene" });
        Node3D root = new() { Name = "DepositSpawnerRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            arena.MatchController.InitializeMatch();
            await runner.SimulateFrames(1);

            IReadOnlyList<Deposit> deposits = arena.MatchController.Deposits;
            int expectedCount = 0;
            foreach (GeneratedCluster cluster in arena.Map.Clusters)
            {
                expectedCount += cluster.Deposits.Count;
            }

            AssertThat(deposits.Count).IsGreater(0);
            AssertThat(deposits.Count).IsEqual(expectedCount);

            for (int i = 0; i < deposits.Count; i++)
            {
                Deposit d = deposits[i];
                AssertThat(d.Id.Value).IsGreater(0);
                AssertThat(arena.MatchController.TryGetDeposit(new EntityId(d.Id.Value), out Deposit? byId)).IsTrue();
                AssertThat(byId).IsSame(d);
                AssertThat(arena.Map.Terrain.IsWalkableAt(d.GlobalPosition.ToNumerics())).IsTrue();

                switch (d.ResourceType)
                {
                    case RawResourceType.Wood:
                        AssertThat(d.SceneFilePath).IsEqual("res://Game/Entities/Deposits/wood_deposit.tscn");
                        AssertThat(d.MaxYield).IsEqual(200);
                        break;
                    case RawResourceType.Ore:
                        AssertThat(d.SceneFilePath).IsEqual("res://Game/Entities/Deposits/ore_deposit.tscn");
                        AssertThat(d.MaxYield).IsEqual(200);
                        break;
                    case RawResourceType.Crystal:
                        AssertThat(d.SceneFilePath).IsEqual("res://Game/Entities/Deposits/crystal_deposit.tscn");
                        AssertThat(d.MaxYield).IsEqual(75);
                        break;
                }
            }

            // Both HQs have Wood and Ore within early-game range.
            foreach (Vector3 hq in new[] { arena.PlayerHq.GlobalPosition, arena.OrangeHq.GlobalPosition })
            {
                AssertThat(arena.MatchController.CountDepositsInRange(hq, RawResourceType.Wood, 30f)).IsGreater(0);
                AssertThat(arena.MatchController.CountDepositsInRange(hq, RawResourceType.Ore, 30f)).IsGreater(0);
            }
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task DepositViewsReconcileWithTheSimulationEachTickAndResyncOnRestore()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "DepositViewTestScene" });
        Node3D root = new() { Name = "DepositViewRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            NexusClash.Simulation.Matches.Match simulation = match.Simulation!;

            // One view per Deposit of the simulation, named by its entity id.
            AssertThat(match.Deposits.Count).IsEqual(simulation.Deposits.Count);
            foreach (DepositState state in simulation.Deposits)
            {
                AssertThat(match.TryGetDeposit(state.Id, out Deposit? view)).IsTrue();
                AssertThat(view!.Id).IsEqual(state.Id);
            }

            Deposit target = match.Deposits[0];
            SimulationKeyframe keyframe = match.CaptureKeyframe();

            // Yield taken inside the simulation shows on the view after the next tick.
            simulation.ExtractFromDeposit(target.Id, target.MaxYield);
            match.RunTicks(1);
            AssertThat(target.IsDepleted).IsTrue();
            AssertThat(target.Visible).IsFalse();

            // Restoring moves the view epoch: the same node redraws the refilled Deposit.
            match.RestoreKeyframe(keyframe);
            AssertThat(target.RemainingYield).IsEqual(target.MaxYield);
            AssertThat(target.Visible).IsTrue();
            AssertThat(match.Deposits.Count).IsEqual(simulation.Deposits.Count);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
