using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// A match scene whose Sides play different Factions: each Side's state follows its own Faction. The
/// rules themselves are simulation tests (FactionTests).
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class FactionMatchTests
{
    private ISceneRunner? _runner;
    private Node3D? _root;

    [AfterTest]
    public void TearDown()
    {
        if (_root != null)
        {
            NavTestHelper.DisposeArenaRoot(_root);
        }

        _root = null;
        _runner = null;
    }

    [TestCase]
    public async Task EachSideOpensAndIsCappedAsItsOwnFactionSays()
    {
        MatchController match = await StartWithSettlersAsync();

        SideState cyan = match.GetSide(SideId.Cyan);
        SideState orange = match.GetSide(SideId.Orange);
        AssertThat(cyan.RobotCap).IsEqual(24);
        AssertThat(orange.RobotCap).IsEqual(3);
        AssertThat(TestRobots.Of(match, SideId.Cyan).Select(robot => robot.Definition).ToArray())
            .IsEqual(new[] { RobotIds.Worker, RobotIds.Worker, RobotIds.Worker, RobotIds.Worker });
        AssertThat(TestRobots.Of(match, SideId.Orange).Select(robot => robot.Definition).ToArray())
            .IsEqual(new[] { RobotIds.CombatRobot });
        AssertThat(match.Goods.Available(SideId.Orange, GoodsContext.SideWide)).IsEqual(ShippedGoods.Of(wood: 15));
    }

    [TestCase]
    public async Task PlacingABuildingOutsideTheFactionSaysSo()
    {
        MatchController match = await StartWithSettlersAsync();

        PlacementValidationResult orange = BuildingPlacementService.ValidatePlacement(SideId.Orange, BuildingIds.Turret, Vector3.Zero, match);
        PlacementValidationResult cyan = BuildingPlacementService.ValidatePlacement(SideId.Cyan, BuildingIds.Turret, Vector3.Zero, match);

        AssertThat(orange.Reason).IsEqual(PlacementRejection.NotInFaction);
        AssertThat(orange.Message).IsEqual("Your Faction cannot build Turret");
        AssertThat(cyan.Reason).IsNotEqual(PlacementRejection.NotInFaction);
    }

    private async Task<MatchController> StartWithSettlersAsync()
    {
        _runner = ISceneRunner.Load(new Node3D { Name = "FactionMatchScene" });
        _root = new Node3D { Name = "FactionMatchRoot" };
        _runner.Scene().AddChild(_root);
        MatchConfig config = MatchConfig.LoadDefault().WithSettlersForOrange();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(_runner, _root, config);
        arena.MatchController.SetBotEnabled(false);
        arena.MatchController.InitializeMatch();
        await _runner.SimulateFrames(1);
        return arena.MatchController;
    }
}
