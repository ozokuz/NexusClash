using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// The match's state hash (ADR 0009) stays the same while nothing changes and changes with every
/// piece of simulation state it covers: positions, HP, Stockpiles, orders and the match RNG.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchStateHashTests
{
    private ISceneRunner? runner;
    private Node3D? root;

    [AfterTest]
    public void TearDown()
    {
        // The runner frees its own scene once the test ends.
        if (root != null)
        {
            NavTestHelper.DisposeArenaRoot(root);
        }

        root = null;
        runner = null;
    }

    [TestCase]
    public async Task TheHashStaysTheSameWhileNothingChanges()
    {
        (MatchController match, _) = await StageAsync();

        AssertThat(match.ComputeStateHash()).IsEqual(match.ComputeStateHash());
    }

    [TestCase]
    public async Task DamageChangesTheHash()
    {
        (MatchController match, Robot worker) = await StageAsync();
        ulong before = match.ComputeStateHash();

        worker.TakeDamage(1);

        AssertThat(match.ComputeStateHash()).IsNotEqual(before);
    }

    [TestCase]
    public async Task AStockpileChangeChangesTheHash()
    {
        (MatchController match, _) = await StageAsync();
        ulong before = match.ComputeStateHash();

        match.GetStockpile(SideId.Orange).Add(GoodType.Ore, 1);

        AssertThat(match.ComputeStateHash()).IsNotEqual(before);
    }

    [TestCase]
    public async Task DrawingFromTheMatchRandomChangesTheHash()
    {
        (MatchController match, _) = await StageAsync();
        ulong before = match.ComputeStateHash();

        match.Random.NextDouble();

        AssertThat(match.ComputeStateHash()).IsNotEqual(before);
    }

    [TestCase]
    public async Task AMoveOrderChangesTheHashBeforeTheRobotHasMoved()
    {
        (MatchController match, Robot worker) = await StageAsync();
        ulong before = match.ComputeStateHash();

        Vector3 goal = OpenGround.Near(match, new Vector3(16f, 0f, 0f), 4f);
        AssertThat(RobotCommandService.IssueMoveOrder(worker, goal).AcceptedCount).IsEqual(1);
        ulong ordered = match.ComputeStateHash();
        AssertThat(ordered).IsNotEqual(before);

        match.RunTicks(1);
        AssertThat(match.ComputeStateHash()).IsNotEqual(ordered);
    }

    /// <summary>A Bot-less match on the default Map with the clock stopped and one extra Worker.</summary>
    private async Task<(MatchController Match, Robot Worker)> StageAsync()
    {
        runner = ISceneRunner.Load(new Node3D { Name = "StateHashScene" });
        root = new Node3D { Name = "StateHashRoot" };
        runner.Scene().AddChild(root);
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
        MatchController match = arena.MatchController;
        match.SetBotEnabled(false);
        match.InitializeMatch();
        match.SimulationSpeed = 0f;
        Vector3 start = OpenGround.Near(match, new Vector3(-16f, 0f, 0f), 4f);
        Robot worker = match.SpawnRobot(SideId.Cyan, RobotType.Worker, start);
        await runner.SimulateFrames(1);
        return (match, worker);
    }
}
