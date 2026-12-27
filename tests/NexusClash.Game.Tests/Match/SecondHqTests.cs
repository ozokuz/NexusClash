using NexusClash.Simulation.Buildings;
using NexusClash.Simulation;
using NexusClash.Tools;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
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
/// A Side may build one more HQ: placement does not begin for a third, building mode has a key for it, and a LAN
/// Guest draws the second HQ as its own building. The HQ rules themselves are covered by the simulation
/// tests (PlacementTests, HqDestructionVictoryTests).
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
            $"{side}SecondHq", spot, side, BuildingIds.Hq, arena.Config, arena.BuildingsRoot,
            startUnderConstruction: !finished);
        match.RegisterBuilding(hq);
        return hq;
    }

    /// <summary>From combat mode: the key of building mode, then that of <paramref name="pick"/>.</summary>
    private static string KeysOf(GameAction pick) => $"{ControlBindings.Current.Label(GameActions.BuildingMode)} {ControlBindings.Current.Label(pick)}";

    private static async Task<ArenaBuildResult> StartArenaAsync(ISceneRunner runner)
    {
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, (Node3D)runner.Scene());
        arena.MatchController.InitializeMatch();
        return arena;
    }

    [TestCase]
    public async Task HqPlacementDoesNotBeginOnceASideHoldsTwoHqs()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SecondHqScene" });
        ArenaBuildResult arena = await StartArenaAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            match.AddGoods(SideId.Cyan, ShippedGoods.Wood, 1000);
            match.AddGoods(SideId.Cyan, ShippedGoods.Ore, 1000);
            arena.PlacementController.BeginPlacement(BuildingIds.Hq);
            AssertThat(arena.PlacementController.IsPlacing).IsTrue();
            arena.PlacementController.CancelPlacement();

            AddHq(arena, SideId.Cyan, match.PlayerHq!.GlobalPosition + new Vector3(14f, 0f, 0f), finished: false);
            arena.PlacementController.BeginPlacement(BuildingIds.Hq);

            AssertThat(arena.PlacementController.IsPlacing).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    public async Task TheHqHasTheTenthKeyAndTheOtherPicksKeepTheirs()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SecondHqScene" });
        ArenaBuildResult arena = await StartArenaAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            await runner.SimulateFrames(1);
            BuildMenu menu = match.Config.BuildMenuOf(SideId.Cyan);
            AssertThat(menu.LabelOf(BuildingIds.WoodStation)).IsEqual(KeysOf(GameActions.PickBuilding[0]));
            AssertThat(menu.LabelOf(BuildingIds.Hq)).IsEqual(KeysOf(GameActions.PickBuilding[9]));

            arena.PlayerInput.HandleHotkey(GameActions.BuildingMode, addHeld: false, match);
            arena.PlayerInput.HandleHotkey(GameActions.PickBuilding[9], addHeld: false, match);

            AssertThat(arena.PlacementController.IsPlacing).IsTrue();
            AssertThat(arena.PlacementController.ActiveBuildingType).IsEqual(BuildingIds.Hq);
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
            match.GuestViews.ShowBuilding(TestViews.Building(
                950, SideId.Orange, BuildingIds.Hq, orangeSceneHq.GlobalPosition + new Vector3(12f, 0f, 0f), 100, 800, underConstruction: true, progress: 0.1f));
            AssertThat(match.TryGetBuilding(new EntityId(950), out Building? proxy)).IsTrue();
            AssertThat(proxy).IsNotSame(orangeSceneHq);
            AssertThat(orangeSceneHq.Id.Value).IsEqual(match.Simulation!.StartingHqOf(SideId.Orange).Value);
            AssertThat(match.OrangeHq).IsSame(orangeSceneHq);

            match.GuestViews.HideBuilding(new EntityId(950));
            AssertThat(match.TryGetBuilding(new EntityId(950), out _)).IsFalse();
            AssertThat(proxy!.IsQueuedForDeletion()).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}
