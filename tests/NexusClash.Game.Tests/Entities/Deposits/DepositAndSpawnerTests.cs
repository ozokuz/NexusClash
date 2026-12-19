using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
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
    public void DepositExtractionScalesVisualsAndDepletesCleanly()
    {
        Node3D root = new() { Name = "DepositUnitRoot" };
        try
        {
            var simulation = new NexusClash.Simulation.Matches.Match(
                new MatchStartSettings(MatchFormat.OneVsOne, 1), MatchConfig.LoadDefault().BuildDefinitions(), new DotRecastPathfinder(MapTerrain.CreateFlat(1, 1)));
            var deposit = Deposit.Instantiate(RawResourceType.Wood);
            deposit.Position = new Vector3(4f, 0f, -2f);
            root.AddChild(deposit);
            deposit.Bind(simulation, simulation.AddDeposit(RawResourceType.Wood, deposit.Position.ToNumerics(), deposit.MaxYield));

            StaticBody3D hitBody = deposit.HitBody!;
            NavigationObstacle3D carver = deposit.NavObstacle!;
            Node3D visuals = deposit.GetNode<Node3D>("Visuals");

            int changedCount = 0;
            bool depletedFired = false;
            deposit.Changed += _ => changedCount++;
            deposit.Depleted += _ => depletedFired = true;

            AssertThat(deposit.MaxYield).IsEqual(200);
            AssertThat(deposit.RemainingYield).IsEqual(200);
            AssertThat(deposit.IsDepleted).IsFalse();
            AssertThat(visuals.Scale.X).IsEqualApprox(1f, 0.001f);

            int extracted = deposit.Extract(80);
            AssertThat(extracted).IsEqual(80);
            AssertThat(deposit.RemainingYield).IsEqual(120);
            AssertThat(changedCount).IsEqual(1);
            AssertThat(depletedFired).IsFalse();
            AssertThat(visuals.Scale.X).IsLess(1f);
            AssertThat(visuals.Scale.X).IsGreater(0.55f);

            // Closest edge point clamps onto the 1.3x1.3 footprint.
            Vector3 edge = deposit.GetClosestEdgePoint(new Vector3(10f, 0f, -2f));
            AssertThat(edge.X).IsEqualApprox(4f + 0.65f, 0.001f);
            AssertThat(edge.Z).IsEqualApprox(-2f, 0.001f);

            // Visibility toggling (for Fog of War #52).
            deposit.SetPlayerVisibility(VisibilityState.Unexplored, reveal: false);
            AssertThat(deposit.IsDiscoveredByPlayer).IsFalse();
            AssertThat(deposit.IsRenderedForPlayer).IsFalse();

            deposit.SetPlayerVisibility(VisibilityState.Explored, reveal: false);
            AssertThat(deposit.IsDiscoveredByPlayer).IsTrue();
            AssertThat(deposit.IsRenderedForPlayer).IsTrue();

            // Extracting past remaining clamps to remaining and triggers depletion.
            int finalExtracted = deposit.Extract(200);
            AssertThat(finalExtracted).IsEqual(120);
            AssertThat(deposit.RemainingYield).IsEqual(0);
            AssertThat(deposit.IsDepleted).IsTrue();
            AssertThat(depletedFired).IsTrue();
            AssertThat(deposit.Visible).IsFalse();
            AssertThat(carver.AffectNavigationMesh).IsFalse();
            AssertThat(carver.CarveNavigationMesh).IsFalse();
            AssertThat(carver.IsInGroup(ArenaBuilder.NavSourceGroup)).IsFalse();
            AssertThat(hitBody.CollisionLayer).IsEqual(0u);
        }
        finally
        {
            root.Free();
        }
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
                AssertThat(d.NetId).IsGreater(0);
                AssertThat(arena.MatchController.TryGetDepositByNetId(d.NetId, out Deposit? byId)).IsTrue();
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
                AssertThat(match.TryGetDepositByNetId(state.Id.Value, out Deposit? view)).IsTrue();
                AssertThat(view!.Id).IsEqual(state.Id);
            }

            Deposit target = match.Deposits[0];
            MatchKeyframe keyframe = match.CaptureKeyframe();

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
