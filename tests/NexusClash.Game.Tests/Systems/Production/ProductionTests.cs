using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings.RobotFactory;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Tests.Systems.Production;

/// <summary>
/// Production in the views and input: a factory's countdown label and the Robot Factory hotkeys. The
/// production rules are simulation tests (AutomaticFactoryTests, RobotFactoryTests).
/// </summary>
[TestSuite]
public sealed class ProductionTests
{
    private static Building CreateTestBuilding(Node parent, MatchController match, string name, SideId side, DefinitionId type, MatchConfig config)
    {
        Building building = new() { Name = name };
        parent.AddChild(building);
        building.ConfigureBuilding(side, type, BuildingCatalog.Default.Find(type)!.FootprintSize, config);
        match.RegisterBuilding(building);
        return building;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AProducingFactoryShowsItsCountdownToOneDecimal()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AutomaticFactoryTestScene" });
        Node3D host = new() { Name = "ProductionVerifierHost" };
        runner.Scene().AddChild(host);

        try
        {
            MatchConfig config = new();
            MatchController match = new() { Name = "MatchController" };
            host.AddChild(match);
            match.ConfigureReferences(config, null, null, host, null, host);
            match.InitializeMatch();
            match.SetGoods(SideId.Cyan, new GoodAmounts(wood: 1, ore: 2, crystal: 0, metal: 0, ammo: 0));
            Building metal = CreateTestBuilding(host, match, "MetalA", SideId.Cyan, BuildingIds.MetalFactory, config);

            TestTicks.RunSeconds(match, 0.1f);

            // "5.9s left", not "51s left" (#24).
            AssertThat(metal.AutomaticFactory!.IsProducing).IsTrue();
            AssertThat(metal.AutomaticFactory.GetStatusLabel(match)).Contains($"({metal.AutomaticFactory.RemainingSeconds:0.0}s left)");
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HumanPlayerInputHotkeysQueueAndPauseSelectedOperationalPlayerRobotFactory()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "FactoryHotkeysScene" });
        Node3D host = new() { Name = "FactoryHotkeysHost" };
        runner.Scene().AddChild(host);

        try
        {
            MatchConfig config = new();
            MatchController match = new() { Name = "MatchController" };
            host.AddChild(match);
            match.ConfigureReferences(config, null, null, host, null, host);
            match.InitializeMatch();

            HumanPlayerInput input = new() { Name = "HumanPlayerInput" };
            host.AddChild(input);
            input.ConfigureReferences(null, match);

            SideState playerSide = match.GetSide(SideId.Cyan);
            match.SetGoods(playerSide.Side, new GoodAmounts(wood: 0, ore: 0, crystal: 0, metal: 0, ammo: 0));

            // No selection -> Z/X/P do nothing
            AssertThat(input.HandleHotkey(ControlBindings.QueueWorker, false, match)).IsFalse();
            match.RunTicks(1);
            AssertThat(input.HandleHotkey(ControlBindings.QueueCombatRobot, false, match)).IsFalse();
            match.RunTicks(1);
            AssertThat(input.HandleHotkey(ControlBindings.ToggleProductionPause, false, match)).IsFalse();

            // Metal Factory selected -> Z/X/P do nothing (only Robot Factory)
            Building metalFactory = CreateTestBuilding(host, match, "PlayerMetal", SideId.Cyan, BuildingIds.MetalFactory, config);
            input.Selection.SelectSingleBuilding(metalFactory);
            AssertThat(input.HandleHotkey(ControlBindings.QueueWorker, false, match)).IsFalse();
            match.RunTicks(1);
            AssertThat(input.HandleHotkey(ControlBindings.ToggleProductionPause, false, match)).IsFalse();

            // Enemy Robot Factory selected -> Z/X/P do nothing
            Building orangeRobotFactory = CreateTestBuilding(host, match, "OrangeRobotFac", SideId.Orange, BuildingIds.RobotFactory, config);
            input.Selection.SelectSingleBuilding(orangeRobotFactory);
            AssertThat(input.HandleHotkey(ControlBindings.QueueWorker, false, match)).IsFalse();
            match.RunTicks(1);
            AssertThat(input.HandleHotkey(ControlBindings.ToggleProductionPause, false, match)).IsFalse();

            // Under-construction Player Robot Factory -> Z/X/P do nothing
            Building site = new() { Name = "PlayerRobotSite" };
            host.AddChild(site);
            site.StartConstruction(SideId.Cyan, BuildingIds.RobotFactory, BuildingCatalog.Default.Find(BuildingIds.RobotFactory)!.FootprintSize, config, null, null, null);
            match.RegisterBuilding(site);
            input.Selection.SelectSingleBuilding(site);
            AssertThat(input.HandleHotkey(ControlBindings.QueueWorker, false, match)).IsFalse();
            match.RunTicks(1);
            AssertThat(input.HandleHotkey(ControlBindings.ToggleProductionPause, false, match)).IsFalse();

            // Complete construction -> operational Player Robot Factory responds to Z, X, P
            MatchStaging.FinishConstruction(site);
            AssertThat(input.HandleHotkey(ControlBindings.QueueWorker, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(input.HandleHotkey(ControlBindings.QueueCombatRobot, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(site.RobotFactory!.WaitingCount).IsEqual(2);
            AssertThat(site.RobotFactory.WaitingQueue[0]).IsEqual(RobotType.Worker);
            AssertThat(site.RobotFactory.WaitingQueue[1]).IsEqual(RobotType.CombatRobot);

            AssertThat(site.RobotFactory.IsPaused).IsFalse();
            AssertThat(input.HandleHotkey(ControlBindings.ToggleProductionPause, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(site.RobotFactory.IsPaused).IsTrue();
            AssertThat(input.HandleHotkey(ControlBindings.ToggleProductionPause, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(site.RobotFactory.IsPaused).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(host);
        }
    }
}
