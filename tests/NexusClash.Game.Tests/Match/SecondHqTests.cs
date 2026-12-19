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
using NexusClash.Simulation.Matches;

namespace NexusClash.Tests.Match;

/// <summary>
/// A Side may build one more HQ: the game refuses a third, picks it with B then 8, and a LAN Guest
/// draws the second HQ as its own building. The HQ rules themselves are covered by the simulation tests.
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
    public async Task ASecondHqGetsItsOwnEntityIdAndReplicatesAsItsOwnBuilding()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SecondHqScene" });
        ArenaBuildResult arena = await StartArenaAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            Building startingHq = match.PlayerHq!;
            Building secondHq = AddHq(arena, SideId.Cyan, startingHq.GlobalPosition + new Vector3(12f, 0f, 0f), finished: false);

            AssertThat(startingHq.Id.Value).IsEqual(match.Simulation!.StartingHqOf(SideId.Cyan).Value);
            AssertThat(secondHq.Id.Value).IsNotEqual(startingHq.Id.Value);
            AssertThat(match.TryGetBuilding(new EntityId(secondHq.Id.Value), out Building? bySecondId)).IsTrue();
            AssertThat(bySecondId).IsSame(secondHq);
            AssertThat(match.TryGetBuilding(new EntityId(startingHq.Id.Value), out Building? byStartingId)).IsTrue();
            AssertThat(byStartingId).IsSame(startingHq);
            AssertThat(match.PlayerHq).IsSame(startingHq);

            // A Guest-side proxy for another Side's built HQ is a new building, not that Side's scene HQ.
            Building orangeSceneHq = match.OrangeHq!;
            match.ShowGuestBuilding(TestViews.Building(
                950, SideId.Orange, BuildingType.HQ, orangeSceneHq.GlobalPosition + new Vector3(12f, 0f, 0f), 100, 800, underConstruction: true, progress: 0.1f));
            AssertThat(match.TryGetBuilding(new EntityId(950), out Building? proxy)).IsTrue();
            AssertThat(proxy).IsNotSame(orangeSceneHq);
            AssertThat(orangeSceneHq.Id.Value).IsEqual(match.Simulation!.StartingHqOf(SideId.Orange).Value);
            AssertThat(match.OrangeHq).IsSame(orangeSceneHq);

            match.HideGuestBuilding(new EntityId(950));
            AssertThat(match.TryGetBuilding(new EntityId(950), out _)).IsFalse();
            AssertThat(proxy!.IsQueuedForDeletion()).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}
