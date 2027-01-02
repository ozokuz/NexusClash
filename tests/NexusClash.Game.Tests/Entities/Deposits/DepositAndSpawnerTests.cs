using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.FogOfWar;
using NexusClash.Tests.Shared;
using NexusClash.Systems.Goods;
using NexusClash.World;
using NexusClash.World.Environments;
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
        var deposit = Deposit.Create(ShippedGoods.Wood);
        deposit.GlobalPosition = new Vector3(4f, 0f, -2f);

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

    /// <summary>A piece of three by three metres that gives nothing is drawn and clicked half as large again, and at full size, until it is gone.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void APieceOfAFillHasItsOwnFootprintAndIsShownWhileItStandsEmpty()
    {
        DepositBatches batches = new();
        try
        {
            var deposit = Deposit.Create(ShippedGoods.Ore);
            batches.Add(deposit);
            float usual = deposit.Place.Basis.X.Length();
            DepositView empty = TestViews.Deposit(1, ShippedGoods.Ore, Vector3.Zero, 0, 0) with { Footprint = new(3f, 3f), Fill = new DefinitionId("scree"), StandsEmpty = true };

            deposit.BecomeRemoteView(empty);
            deposit.SetPlayerVisibility(VisibilityState.Visible);

            AssertThat(deposit.GetClosestEdgePoint(new Vector3(10f, 0f, 0f)).X).IsEqualApprox(1.5f, 0.001f);
            AssertThat(deposit.Place.Basis.X.Length()).IsEqualApprox(usual * 1.5f, 0.001f);
            AssertThat(batches.FirstOn(new Vector3(1.4f, 10f, 1.4f), Vector3.Down, 20f)?.Deposit).IsSame(deposit);

            deposit.ShowView(empty with { StandsEmpty = false });

            AssertThat(deposit.IsRenderedForPlayer).IsFalse();
            AssertThat(batches.FirstOn(new Vector3(1.4f, 10f, 1.4f), Vector3.Down, 20f)).IsNull();
        }
        finally
        {
            batches.Free();
        }
    }

    /// <summary>A match can't begin where a piece has no look: a mass of a Good that is found nowhere else, such as Scrap, needs a model of its own.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void EveryPieceOfEveryWorldHasALook()
    {
        foreach (EnvironmentDefinition world in MatchConfig.AvailableEnvironments)
        {
            foreach (MatchModeDefinition mode in MatchConfig.AvailableModes)
            {
                MatchConfig config = new() { Environment = new DefinitionId(world.Id), Mode = new DefinitionId(mode.Id) };
                foreach (FillDefinition fill in world.FillsIn(config.PlayedMode).Where(fill => fill.Good.Length > 0))
                {
                    AssertObject(config.DepositLookOf(new DefinitionId(fill.Good), new DefinitionId(fill.Id)).Look).IsNotNull();
                }
            }
        }
    }

    /// <summary>A fill has its own models, drawn at the size it gives them whatever its footprint, and each piece takes one by its luck.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void AFillWithModelsIsDrawnAsThem()
    {
        PackedScene oak = GD.Load<PackedScene>("res://Game/Entities/Deposits/Models/wood_oak.glb");
        PackedScene fir = GD.Load<PackedScene>("res://Game/Entities/Deposits/Models/wood_fir.glb");
        using FillDefinition fill = new() { Id = "test_wood", Good = "wood", FootprintCells = 4, Models = [new FillModelDefinition { Model = oak, Scale = 2f }, new FillModelDefinition { Model = fir, Scale = 0.5f }] };
        GoodDefinition wood = Deposit.GetGoodDefinition(ShippedGoods.Wood);
        float[] heights = [.. new[] { 0f, 0.1f }.Select(yaw =>
        {
            var piece = Deposit.Create(ShippedGoods.Wood, wood, DepositLook.Of(fill, wood.DepositScene!), 5, isPartOfFill: true);
            piece.SetAppearance(yaw, 1f);
            return piece.DrawnHeight;
        })];

        AssertThat(heights[0]).IsEqualApprox(HeightOf(oak) * 2f, 0.01f);
        AssertThat(heights[1]).IsEqualApprox(HeightOf(fir) * 0.5f, 0.01f);

        static float HeightOf(PackedScene model)
        {
            Node made = model.Instantiate();
            float height = made.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>().Single().Mesh.GetAabb().End.Y;
            made.Free();
            return height;
        }
    }

    /// <summary>Those that look alike share a batch, and one that goes takes none of the others with it.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void WhatIsDrawnFollowsEveryDepositThatComesGoesAndComesBack()
    {
        DepositBatches batches = new();
        try
        {
            Deposit[] all = [.. Enumerable.Range(0, 40).Select(i =>
            {
                var deposit = Deposit.Create(ShippedGoods.Ore);
                deposit.GlobalPosition = new Vector3(i % 8 * 3f, 0f, i / 8 * 3f);
                batches.Add(deposit);
                return deposit;
            })];
            foreach (Deposit felled in all.Where((_, i) => i % 3 == 0))
            {
                felled.SetPlayerVisibility(VisibilityState.Unexplored);
            }

            all[3].SetPlayerVisibility(VisibilityState.Visible);
            batches.Remove(all[5]);

            Deposit[] expected = [.. all.Where((_, i) => i is 3 || (i % 3 != 0 && i != 5))];
            AssertThat(batches.Shown.ToHashSet().SetEquals(expected)).IsTrue();
            AssertThat(batches.GetChildren().OfType<MultiMeshInstance3D>().Where(batch => !batch.IsQueuedForDeletion()).Sum(batch => batch.Multimesh.VisibleInstanceCount)).IsEqual(expected.Length);
        }
        finally
        {
            batches.Free();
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
            Unit worker = match.GetSide(SideId.Cyan).Units.First(unit => unit.SimulationState!.Gathering != null);

            match.Submit(MatchOrder.ForUnits(MatchOrderKind.AssignWorker, SideId.Cyan, [worker.Id], station.Id));
            match.RunTicks(1);
            EntityId gathered = worker.SimulationState!.Gathering!.Deposit;
            AssertThat(gathered.IsNone).IsFalse();
            AssertThat(match.TryGetDeposit(gathered, out Deposit? found)).IsTrue();
            Deposit deposit = found!;
            float full = deposit.DrawnHeight;
            AssertThat(deposit.RemainingYield).IsEqual(deposit.MaxYield);

            // The Worker walks over and fills its cargo out of the Deposit.
            for (int tick = 0; tick < 60 * TickRate.TicksPerSecond && deposit.RemainingYield == deposit.MaxYield; tick++)
            {
                match.RunTicks(1);
            }

            AssertThat(deposit.RemainingYield).IsLess(deposit.MaxYield);
            AssertThat(deposit.DrawnHeight).IsLess(full).IsGreater(full * 0.55f);
            AssertThat(match.DepositsContainer!.Shown.Contains(deposit)).IsTrue();

            // The rest goes at once: it is drawn no longer.
            simulation.ExtractFromDeposit(gathered, deposit.RemainingYield);
            match.RunTicks(1);
            AssertThat(deposit.RemainingYield).IsEqual(0);
            AssertThat(deposit.IsDepleted).IsTrue();
            AssertThat(match.DepositsContainer.Shown.Contains(deposit)).IsFalse();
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
            .Where(deposit => deposit.Good == ShippedGoods.Wood)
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
        using OpenCountry country = new();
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

                AssertThat(d.Definition.GoodId).IsEqual(d.Good);
                AssertThat(d.MaxYield).IsEqual(d.Good == ShippedGoods.Crystal ? 75 : 200);
            }

            // Both HQs have Wood and Ore within early-game range.
            foreach (Vector3 hq in new[] { arena.PlayerHq.GlobalPosition, arena.OrangeHq.GlobalPosition })
            {
                AssertThat(arena.MatchController.CountDepositsInRange(hq, ShippedGoods.Wood, 30f)).IsGreater(0);
                AssertThat(arena.MatchController.CountDepositsInRange(hq, ShippedGoods.Ore, 30f)).IsGreater(0);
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
            AssertThat(target.IsShownDepleted).IsTrue();

            // Restoring moves the view epoch: the same view redraws the refilled Deposit.
            match.RestoreKeyframe(keyframe);
            AssertThat(target.RemainingYield).IsEqual(target.MaxYield);
            AssertThat(target.IsShownDepleted).IsFalse();
            AssertThat(match.Deposits.Count).IsEqual(simulation.Deposits.Count);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
