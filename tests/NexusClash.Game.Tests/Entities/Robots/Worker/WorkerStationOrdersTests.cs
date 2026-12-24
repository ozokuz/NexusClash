using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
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
        DefinitionId type,
        Vector3 preferredPosition,
        string name,
        bool startUnderConstruction = false)
    {
        Vector3 pos = preferredPosition;
        if (arena.MatchController.Simulation!.TrySampleNavMesh(preferredPosition.ToNumerics(), 8f, out System.Numerics.Vector3 snapped))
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
        return building;
    }

    private static async Task<(ArenaBuildResult Arena, Building Station)> StartWithAWoodStationAsync(ISceneRunner runner)
    {
        Node3D root = new() { Name = "StationOrdersRoot" };
        runner.Scene().AddChild(root);
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
        arena.MatchController.InitializeMatch();
        await runner.SimulateFrames(1);
        // Beside the Wood Deposit nearest the HQ, on the HQ's side, so the Station has one in range.
        Vector3 hq = arena.MatchController.PlayerHq!.GlobalPosition;
        Vector3 wood = arena.MatchController.Simulation!.Deposits
            .Where(deposit => deposit.Good == RawResourceType.Wood)
            .Select(deposit => deposit.Position.ToGodot())
            .MinBy(position => position.DistanceSquaredTo(hq));
        Vector3 spot = LanTestHelper.FindValidBuildSpot(
            arena.MatchController, SideId.Cyan, BuildingIds.WoodStation, wood + ((hq - wood) with { Y = 0f }).Normalized() * 3.5f);
        Building station = PlaceTestBuildingNear(arena, SideId.Cyan, BuildingIds.WoodStation, spot, "WoodStation");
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
