using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Navigation;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Robots.Worker;

/// <summary>
/// How the player's clicks on a Resource Station become Worker orders: a plain right-click
/// assigns the selected Workers, an alt-right-click sends only Workers carrying its good on a
/// one-time Deliver Cargo. The orders' rules are the simulation's (WorkerGatherTests).
/// </summary>
[TestSuite]
public sealed class WorkerStationOrdersTests
{
    private static Building PlaceTestBuildingNear(
        ArenaBuildResult arena,
        SideId side,
        BuildingType type,
        Vector3 preferredPosition,
        string name,
        bool startUnderConstruction = false)
    {
        IPathfinder mapRid = NavTestHelper.Pathfinder(arena);
        Vector3 pos = preferredPosition;
        if (MoveToTarget.TrySampleNavMesh(mapRid, preferredPosition, 8f, out Vector3 snapped))
        {
            pos = new Vector3(snapped.X, 0f, snapped.Z);
        }

        Building building = ArenaBuilder.CreateBuildingNode(
            name,
            pos,
            side,
            type,
            arena.Config,
            arena.BuildingsRoot,
            startUnderConstruction);
        arena.MatchController.RegisterBuilding(building);
        arena.MatchController.SyncNavigation();
        return building;
    }

    private static async Task<(ArenaBuildResult Arena, Building Station)> StartWithAWoodStationAsync(ISceneRunner runner)
    {
        Node3D root = new() { Name = "StationOrdersRoot" };
        runner.Scene().AddChild(root);
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
        arena.MatchController.InitializeMatch();
        await runner.SimulateFrames(1);
        Building station = PlaceTestBuildingNear(
            arena, SideId.Cyan, BuildingType.WoodStation, arena.MatchController.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 2f), "WoodStation");
        return (arena, station);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task APlainRightClickOnAStationAssignsTheSelectedWorkers()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AssignStationTestScene" });
        (ArenaBuildResult arena, Building station) = await StartWithAWoodStationAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            Robot worker = match.GetRobots(SideId.Cyan)[0];
            input.Selection.SelectSingleRobot(worker);

            input.IssueResourceStationRightClickForLocalPlayer(input.Selection.SelectedRobots, station, altHeld: false);
            match.RunTicks(1);

            AssertThat(worker.Worker!.AssignedStation).IsSame(station);
            AssertThat(worker.Worker.IsOneTimeDelivery).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AnAltRightClickSendsOnlyTheWorkersCarryingItsGoodToDeliver()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "DeliverCargoTestScene" });
        (ArenaBuildResult arena, Building station) = await StartWithAWoodStationAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            Robot carrying = match.GetRobots(SideId.Cyan)[0];
            Robot empty = match.GetRobots(SideId.Cyan)[1];
            MatchStaging.SetCargo(carrying, RawResourceType.Wood, 5);
            input.Selection.SelectSingleRobot(carrying);
            input.Selection.AddRobots([empty]);

            input.HandleRightClickTarget(station.HitBody, station.GlobalPosition, shiftHeld: false, altHeld: true);
            match.RunTicks(1);

            AssertThat(carrying.Worker!.AssignedStation).IsSame(station);
            AssertThat(carrying.Worker.IsOneTimeDelivery).IsTrue();
            AssertThat(empty.Worker!.AssignedStation).IsNull();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}
