using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Tools;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// All gameplay advances in MatchController's fixed simulation tick: a match run several ticks per
/// frame ends in the same state as one run a tick per frame, and nothing advances between ticks.
/// </summary>
[TestSuite]
public sealed class SimulationTickTests
{
    private const int TotalTicks = 90;

    /// <summary>What a short match looks like after <see cref="TotalTicks"/> ticks.</summary>
    private readonly record struct MatchState(
        long Tick, Vector3 WalkerPosition, float WalkerYaw, float FactoryElapsed, int Metal, int Ore, int DamagedHp);

    [TestCase]
    [RequireGodotRuntime]
    public async Task SixTicksPerFrameEndsInTheSameStateAsOneTickPerFrame()
    {
        MatchState oneTickPerFrame = await RunMatchAsync(ticksPerFrame: 1);
        MatchState sixTicksPerFrame = await RunMatchAsync(ticksPerFrame: 6);

        AssertThat(oneTickPerFrame.Tick).IsEqual(TotalTicks);
        AssertThat(sixTicksPerFrame.Tick).IsEqual(TotalTicks);
        AssertThat(oneTickPerFrame.FactoryElapsed).IsGreater(0f);
        AssertThat(sixTicksPerFrame.FactoryElapsed).IsEqual(oneTickPerFrame.FactoryElapsed);
        AssertThat(sixTicksPerFrame.Metal).IsEqual(oneTickPerFrame.Metal);
        AssertThat(sixTicksPerFrame.Ore).IsEqual(oneTickPerFrame.Ore);
        AssertThat(sixTicksPerFrame.DamagedHp).IsEqual(oneTickPerFrame.DamagedHp);
        AssertThat(sixTicksPerFrame.WalkerPosition.DistanceTo(oneTickPerFrame.WalkerPosition)).IsLess(0.001f);
        AssertThat(sixTicksPerFrame.WalkerYaw).IsEqualApprox(oneTickPerFrame.WalkerYaw, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task NothingMovesOrProducesWhileNoTicksRun()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PausedTickScene" });
        Node3D root = new() { Name = "PausedTickRoot" };
        runner.Scene().AddChild(root);

        try
        {
            (MatchController match, Unit walker, Building factory) = await StageMatchAsync(runner, root);
            Vector3 start = walker.GlobalPosition;

            await runner.SimulateFrames(30);

            AssertThat(match.CurrentTick).IsEqual(0);
            AssertThat(walker.GlobalPosition.DistanceTo(start)).IsLess(0.0001f);
            AssertThat(factory.AutomaticFactory!.CycleElapsed).IsEqual(0f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
            runner.Scene().QueueFree();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task DrawingIsInterpolatedBetweenTheLastTwoTicksWhileTheUnitStaysWhereTheTickLeftIt()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "InterpolationScene" });
        Node3D root = new() { Name = "InterpolationRoot" };
        runner.Scene().AddChild(root);

        try
        {
            (MatchController match, Unit walker, _) = await StageMatchAsync(runner, root);
            match.RunTicks(3);
            Vector3 before = walker.GlobalPosition;
            match.RunTicks(1);
            Vector3 after = walker.GlobalPosition;
            AssertThat(before.DistanceTo(after)).IsGreater(0.01f);

            Node3D visuals = walker.GetNode<Node3D>("Visuals");
            walker.Mover!.InterpolateDrawing(0.5f);

            AssertThat(walker.GlobalPosition.DistanceTo(after)).IsLess(0.0001f);
            AssertThat(visuals.GlobalPosition.DistanceTo((before + after) * 0.5f)).IsLess(0.001f);

            walker.Mover.InterpolateDrawing(1f);
            AssertThat(visuals.GlobalPosition.DistanceTo(after)).IsLess(0.0001f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
            runner.Scene().QueueFree();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task ManyTicksInAFrameDrawOnceAndSlideOnlyBetweenTheLastTwo()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "ManyTicksScene" });
        Node3D root = new() { Name = "ManyTicksRoot" };
        runner.Scene().AddChild(root);

        try
        {
            (MatchController match, Unit walker, _) = await StageMatchAsync(runner, root);
            match.RunTicks(1);
            int drawn = 0;
            List<Vector3> stood = [];
            match.ViewUpdated += _ => drawn++;
            match.TickCompleted += _ => stood.Add(walker.SimulationState!.Position.ToGodot());

            match.RunTicks(4);

            AssertThat(stood).HasSize(4);
            AssertThat(drawn).IsEqual(1);
            AssertThat(walker.GlobalPosition.DistanceTo(stood[3])).IsLess(0.0001f);
            Node3D visuals = walker.GetNode<Node3D>("Visuals");
            walker.Mover!.InterpolateDrawing(0f);
            AssertThat(stood[2].DistanceTo(stood[3])).IsGreater(0.01f);
            AssertThat(visuals.GlobalPosition.DistanceTo(stood[2])).IsLess(0.001f);

            // A match that halts within a frame is drawn where it stopped.
            match.TickCompleted += stopping => stopping.HaltSimulation();
            match.RunTicks(4);
            AssertThat(stood).HasSize(5);
            AssertThat(drawn).IsEqual(2);
            AssertThat(walker.GlobalPosition.DistanceTo(stood[4])).IsLess(0.0001f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
            runner.Scene().QueueFree();
        }
    }

    /// <summary>A player's own view and a Spectator's: in one frame a Unit appears, is shot at and dies, and each moment of it still plays.</summary>
    [TestCase(false)]
    [TestCase(true)]
    [RequireGodotRuntime]
    public async Task EveryHitAndDeathOfAFrameWithManyTicksPlays(bool spectating)
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "FrameEventsScene" });
        Node3D root = new() { Name = "FrameEventsRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.SetBotEnabled(false);
            match.InitializeMatch();
            match.SimulationSpeed = 0f;
            if (spectating)
            {
                arena.FogOfWar.ToggleFullMapReveal();
            }

            Vector3 at = OpenGround.Near(match, Vector3.Zero, 14f);
            Unit shooter = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, at);
            MatchStaging.SetAmmo(shooter, 24);
            match.RunTicks(1);

            EntityId late = EntityId.None;
            bool listening = false;
            int dealt = 0;
            int hits = 0;
            int deaths = 0;
            match.TickCompleted += _ =>
            {
                dealt += match.LastTick!.Events.OfType<EntityDamaged>().Count(damaged => damaged.Target == late);
                if (late.IsNone)
                {
                    late = match.Simulation!.SpawnUnit(SideId.Orange, UnitIds.Worker, (at + new Vector3(3f, 0f, 0f)).ToNumerics(), 0f);
                }
                else if (!listening && match.TryGetUnit(late, out Unit? shown))
                {
                    listening = true;
                    shown.Damaged += (_, _) => hits++;
                    shown.Died += _ => deaths++;
                    UnitCommandService.IssueAttackOrder(shooter, shown, match);
                }
            };

            match.RunTicks(40 * TickRate.TicksPerSecond);

            AssertThat(match.Simulation!.TryGetUnit(late, out _)).IsFalse();
            AssertThat(dealt).IsGreater(1);
            AssertThat(hits).IsEqual(dealt);
            AssertThat(deaths).IsEqual(1);
            AssertThat(match.TryGetUnit(late, out _)).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
            runner.Scene().QueueFree();
        }
    }

    private static async Task<MatchState> RunMatchAsync(int ticksPerFrame)
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TickScene" });
        Node3D root = new() { Name = "TickRoot" };
        runner.Scene().AddChild(root);

        try
        {
            (MatchController match, Unit walker, Building factory) = await StageMatchAsync(runner, root);
            Building damaged = match.PlayerHq!;
            MatchStaging.Damage(damaged, 40);
            long staged = match.CurrentTick;

            for (int run = 0; run < TotalTicks; run += ticksPerFrame)
            {
                match.RunTicks(ticksPerFrame);
                await runner.SimulateFrames(1);
            }

            AssertThat(walker.Mover!.IsMoving).IsTrue();
            return new MatchState(
                match.CurrentTick - staged,
                walker.GlobalPosition,
                walker.Rotation.Y,
                factory.AutomaticFactory!.CycleElapsed,
                match.GoodsOf(SideId.Cyan).Metal,
                match.GoodsOf(SideId.Cyan).Ore,
                damaged.CurrentHp);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
            runner.Scene().QueueFree();
        }
    }

    /// <summary>
    /// A Bot-less match on the default Map with the clock stopped: a lone Worker walking across open
    /// ground and a Metal Factory with inputs to refine.
    /// </summary>
    private static async Task<(MatchController Match, Unit Walker, Building Factory)> StageMatchAsync(ISceneRunner runner, Node3D root)
    {
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
        MatchController match = arena.MatchController;
        match.SetBotEnabled(false);
        match.InitializeMatch();
        match.SimulationSpeed = 0f;

        Vector3 start = OpenGround.Near(match, new Vector3(-16f, 0f, 0f), 4f);
        Vector3 goal = OpenGround.Near(match, new Vector3(16f, 0f, 0f), 4f);
        Unit walker = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, start);
        Vector3 factorySpot = OpenGround.Near(match, new Vector3(0f, 0f, 24f), 6f);
        Building factory = ArenaBuilder.CreateBuildingNode("TickMetalFactory", factorySpot, SideId.Cyan, BuildingIds.MetalFactory, arena.Config, arena.BuildingsRoot);
        match.RegisterBuilding(factory);
        await runner.SimulateFrames(1);

        MoveOrderResult order = UnitCommandService.IssueMoveOrder(walker, goal);
        AssertThat(order.AcceptedCount).IsEqual(1);
        return (match, walker, factory);
    }
}
