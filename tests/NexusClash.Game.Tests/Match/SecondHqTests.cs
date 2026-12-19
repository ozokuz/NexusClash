using NexusClash.Simulation.Buildings;
using NexusClash.Simulation;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// A Side may build one more HQ: it is Defeated only when it has no finished HQ left, and an HQ
/// Construction site doesn't count.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SecondHqTests
{
    private static Building AddHq(ArenaBuildResult arena, SideId side, Vector3 near, bool finished)
    {
        MatchController match = arena.MatchController;
        Vector3 spot = OpenGround.Near(match, near, 14f);
        Building hq = ArenaBuilder.CreateBuildingNode(
            $"{side}SecondHq", spot, side, BuildingType.HQ, arena.Config, arena.BuildingsRoot,
            startUnderConstruction: !finished);
        match.RegisterBuilding(hq);
        return hq;
    }

    private static async Task<ArenaBuildResult> StartArenaAsync(ISceneRunner runner)
    {
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, (Node3D)runner.Scene());
        arena.MatchController.InitializeMatch();
        return arena;
    }

    [TestCase]
    public async Task DestroyingTheStartingHqDoesNotDefeatASideWithASecondFinishedHq()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SecondHqScene" });
        ArenaBuildResult arena = await StartArenaAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            Building startingHq = match.PlayerHq!;
            Building secondHq = AddHq(arena, SideId.Cyan, startingHq.GlobalPosition + new Vector3(12f, 0f, 0f), finished: true);

            AssertThat(match.CountFinishedHqs(SideId.Cyan)).IsEqual(2);
            startingHq.TakeDamage(startingHq.CurrentHp);

            AssertThat(match.IsDefeated(SideId.Cyan)).IsFalse();
            AssertThat(match.HasMatchEnded).IsFalse();
            AssertThat(match.CountFinishedHqs(SideId.Cyan)).IsEqual(1);

            secondHq.TakeDamage(secondHq.CurrentHp);

            AssertThat(match.IsDefeated(SideId.Cyan)).IsTrue();
            AssertThat(match.HasMatchEnded).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
    [TestCase]
    public async Task AnHqConstructionSiteDoesNotKeepASideInTheMatch()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SecondHqScene" });
        ArenaBuildResult arena = await StartArenaAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            Building startingHq = match.PlayerHq!;
            AddHq(arena, SideId.Cyan, startingHq.GlobalPosition + new Vector3(12f, 0f, 0f), finished: false);

            AssertThat(match.CountHqsAndSites(SideId.Cyan)).IsEqual(2);
            AssertThat(match.CountFinishedHqs(SideId.Cyan)).IsEqual(1);
            startingHq.TakeDamage(startingHq.CurrentHp);

            AssertThat(match.IsDefeated(SideId.Cyan)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    public async Task AThirdHqCannotBePlaced()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SecondHqScene" });
        ArenaBuildResult arena = await StartArenaAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            match.AddGoods(SideId.Cyan, GoodType.Wood, 1000);
            match.AddGoods(SideId.Cyan, GoodType.Ore, 1000);
            arena.FogOfWar.ExploreWholeMap();
            arena.FogOfWar.ToggleFullMapReveal();
            Vector3 spot = OpenGround.Near(match, match.PlayerHq!.GlobalPosition + new Vector3(-14f, 0f, 0f), 14f);

            PlacementValidationResult second = BuildingPlacementService.ValidatePlacement(SideId.Cyan, BuildingType.HQ, spot, match);
            AssertThat(second.Reason).IsNotEqual(PlacementRejection.BuildingLimitReached);
            AssertThat(second.Reason).IsNotEqual(PlacementRejection.InvalidBuildingType);

            AddHq(arena, SideId.Cyan, match.PlayerHq.GlobalPosition + new Vector3(14f, 0f, 0f), finished: false);
            PlacementValidationResult third = BuildingPlacementService.ValidatePlacement(SideId.Cyan, BuildingType.HQ, spot, match);

            AssertThat(third.IsValid).IsFalse();
            AssertThat(third.Reason).IsEqual(PlacementRejection.BuildingLimitReached);
            AssertThat(BuildingPlacementService.TryPlaceBuilding(SideId.Cyan, BuildingType.HQ, spot, out _, out _, match)).IsFalse();
            AssertThat(match.CountHqsAndSites(SideId.Cyan)).IsEqual(2);

            arena.PlacementController.BeginPlacement(BuildingType.HQ);
            AssertThat(arena.PlacementController.IsPlacing).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    public async Task BThenEightPicksTheHqWhileTheOtherPicksKeepTheirKeys()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SecondHqScene" });
        ArenaBuildResult arena = await StartArenaAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            await runner.SimulateFrames(1);
            AssertThat(ControlBindings.PickBuildingLabel(BuildingType.WoodStation)).IsEqual("B 1");
            AssertThat(ControlBindings.PickBuildingLabel(BuildingType.HQ)).IsEqual("B 8");

            arena.PlayerInput.HandleHotkey(ControlBindings.BuildMenu, shiftHeld: false, match);
            arena.PlayerInput.HandleHotkey(Key.Key8, shiftHeld: false, match);

            AssertThat(arena.PlacementController.IsPlacing).IsTrue();
            AssertThat(arena.PlacementController.ActiveBuildingType).IsEqual(BuildingType.HQ);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
    [TestCase]
    public async Task IdleRobotsRecoverHealthBesideEitherFinishedHq()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SecondHqScene" });
        ArenaBuildResult arena = await StartArenaAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            Vector3 toward = match.OrangeHq!.GlobalPosition - match.PlayerHq!.GlobalPosition;
            Building secondHq = AddHq(arena, SideId.Cyan, match.PlayerHq.GlobalPosition + (toward.Normalized() * 30f), finished: false);
            Vector3 beside = OpenGround.Near(match, secondHq.GlobalPosition + new Vector3(4f, 0f, 0f), 6f);
            Robot robot = match.SpawnRobot(SideId.Cyan, RobotType.Worker, beside);

            AssertThat(robot.IsWithinOwnHqHealRange(match)).IsFalse();

            secondHq.CompleteConstruction();

            AssertThat(robot.IsWithinOwnHqHealRange(match)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
    [TestCase]
    public async Task ASecondHqGetsItsOwnNetIdAndReplicatesAsItsOwnBuilding()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SecondHqScene" });
        ArenaBuildResult arena = await StartArenaAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            Building startingHq = match.PlayerHq!;
            Building secondHq = AddHq(arena, SideId.Cyan, startingHq.GlobalPosition + new Vector3(12f, 0f, 0f), finished: false);

            AssertThat(startingHq.NetId).IsEqual(match.Simulation!.StartingHqOf(SideId.Cyan).Value);
            AssertThat(secondHq.NetId).IsNotEqual(startingHq.NetId);
            AssertThat(match.TryGetBuildingByNetId(secondHq.NetId, out Building? bySecondId)).IsTrue();
            AssertThat(bySecondId).IsSame(secondHq);
            AssertThat(match.TryGetBuildingByNetId(startingHq.NetId, out Building? byStartingId)).IsTrue();
            AssertThat(byStartingId).IsSame(startingHq);
            AssertThat(match.PlayerHq).IsSame(startingHq);

            // A Guest-side proxy for another Side's built HQ is a new building, not that Side's scene HQ.
            Building orangeSceneHq = match.OrangeHq!;
            match.ApplyReplicatedBuildingProxy(new LanBuildingState
            {
                NetId = 950,
                Side = SideId.Orange,
                Type = BuildingType.HQ,
                Position = orangeSceneHq.GlobalPosition + new Vector3(12f, 0f, 0f),
                CurrentHp = 100,
                MaxHp = 800,
                IsUnderConstruction = true,
                ConstructionProgress = 0.1f
            });
            AssertThat(match.TryGetBuildingByNetId(950, out Building? proxy)).IsTrue();
            AssertThat(proxy).IsNotSame(orangeSceneHq);
            AssertThat(orangeSceneHq.NetId).IsEqual(match.Simulation!.StartingHqOf(SideId.Orange).Value);
            AssertThat(match.OrangeHq).IsSame(orangeSceneHq);

            match.DespawnOrHideReplicatedBuildingProxy(950);
            AssertThat(match.TryGetBuildingByNetId(950, out _)).IsFalse();
            AssertThat(proxy!.IsQueuedForDeletion()).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
    [TestCase]
    public async Task LosingTheOtherHqCancelsARunningHqDeconstruct()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SecondHqScene" });
        ArenaBuildResult arena = await StartArenaAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            Building startingHq = match.PlayerHq!;
            Building secondHq = AddHq(arena, SideId.Cyan, startingHq.GlobalPosition + new Vector3(12f, 0f, 0f), finished: true);
            AssertThat(BuildingRemovalService.TryDeconstruct(startingHq, match, out string reason)).IsTrue();
            AssertThat(reason).IsEmpty();
            match.RunTicks(TickRate.TicksPerSecond);

            // An HQ may be Deconstructed only while another finished HQ stays, so losing it cancels the Deconstruct.
            secondHq.TakeDamage(secondHq.CurrentHp);
            AssertThat(startingHq.IsDeconstructing).IsFalse();
            AssertThat(startingHq.IsOperational).IsTrue();

            match.RunTicks(Mathf.CeilToInt(60f * TickRate.TicksPerSecond));

            AssertThat(GodotObject.IsInstanceValid(startingHq) && startingHq.IsAlive).IsTrue();
            AssertThat(match.IsDefeated(SideId.Cyan)).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}
