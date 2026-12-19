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
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Tests.Systems.Production;

[TestSuite]
public sealed class ProductionTests
{
    private static Building CreateTestBuilding(Node parent, MatchController match, string name, SideId side, BuildingType type, MatchConfig config)
    {
        Building building = new() { Name = name };
        parent.AddChild(building);
        building.ConfigureBuilding(side, type, BuildingCatalog.GetFootprintSize(type), config);
        match.RegisterBuilding(building);
        return building;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AutomaticFactoriesConsumeInputsAtCycleStartRespectPauseAndNeverGoNegative()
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

            // 1. Verify shared recipe tuning for both sides
            AssertThat(config.TryGetAutomaticRecipe(BuildingType.MetalFactory, out FactoryRecipeTuning metalRecipe)).IsTrue();
            AssertThat(metalRecipe.OutputGood).IsEqual(GoodType.Metal);
            AssertThat(metalRecipe.OutputAmount).IsEqual(2);
            AssertThat(metalRecipe.InputCost.Ore).IsEqual(2);
            AssertThat(metalRecipe.InputCost.Wood).IsEqual(1);
            AssertThat(Mathf.IsEqualApprox(metalRecipe.CycleSeconds, 6f)).IsTrue();

            AssertThat(config.TryGetAutomaticRecipe(BuildingType.MunitionsFactory, out FactoryRecipeTuning ammoRecipe)).IsTrue();
            AssertThat(ammoRecipe.OutputGood).IsEqual(GoodType.Ammo);
            AssertThat(ammoRecipe.OutputAmount).IsEqual(12);
            AssertThat(ammoRecipe.InputCost.Metal).IsEqual(1);
            AssertThat(Mathf.IsEqualApprox(ammoRecipe.CycleSeconds, 6f)).IsTrue();

            // 2. Two Metal Factories competing for single-cycle inputs: Stockpile never goes negative
            SideState playerSide = match.GetSide(SideId.Cyan);
            match.SetGoods(playerSide.Side, new GoodAmounts(wood: 1, ore: 2, crystal: 0, metal: 0, ammo: 0));

            Building metalA = CreateTestBuilding(host, match, "MetalA", SideId.Cyan, BuildingType.MetalFactory, config);
            Building metalB = CreateTestBuilding(host, match, "MetalB", SideId.Cyan, BuildingType.MetalFactory, config);

            AssertThat(metalA.AutomaticFactory).IsNotNull();
            AssertThat(metalB.AutomaticFactory).IsNotNull();

            TestTicks.RunSeconds(match, 0.1f);

            AssertThat(metalA.AutomaticFactory!.IsProducing).IsTrue();
            AssertThat(metalB.AutomaticFactory!.IsProducing).IsFalse();
            AssertThat(match.GoodsOf(playerSide.Side).Wood).IsEqual(0);
            AssertThat(match.GoodsOf(playerSide.Side).Ore).IsEqual(0);

            // Countdown shows one decimal ("5.9s left"), not "51s left" (#24)
            string producingLabel = metalA.AutomaticFactory.GetStatusLabel(match);
            string expectedCountdown = $"({metalA.AutomaticFactory.RemainingSeconds:0.0}s left)";
            AssertThat(producingLabel).Contains(expectedCountdown);

            // Pause control stops progress and resumes cleanly
            metalA.AutomaticFactory.SetPaused(true);
            match.RunTicks(1);
            float elapsedBeforePause = metalA.AutomaticFactory.CycleElapsed;
            TestTicks.RunSeconds(match, 10f);
            AssertThat(Mathf.IsEqualApprox(metalA.AutomaticFactory.CycleElapsed, elapsedBeforePause)).IsTrue();
            AssertThat(match.GoodsOf(playerSide.Side).Metal).IsEqual(0);

            metalA.AutomaticFactory.SetPaused(false);
            TestTicks.RunSeconds(match, 6f);
            AssertThat(match.GoodsOf(playerSide.Side).Metal).IsEqual(2);

            // Munitions Factory turns 1 Metal into 12 Ammo
            Building ammoFac = CreateTestBuilding(host, match, "AmmoFac", SideId.Cyan, BuildingType.MunitionsFactory, config);
            AssertThat(ammoFac.AutomaticFactory).IsNotNull();
            TestTicks.RunSeconds(match, 0.1f);
            AssertThat(ammoFac.AutomaticFactory!.IsProducing).IsTrue();
            AssertThat(match.GoodsOf(playerSide.Side).Metal).IsEqual(1);
            TestTicks.RunSeconds(match, 6f);
            AssertThat(match.GoodsOf(playerSide.Side).Ammo).IsEqual(12);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task RobotFactorySpawnsNewRobotsOnReachableNavMeshOutsideFootprint()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "RobotFactoryNavSpawnScene" });
        Node3D root = new() { Name = "RobotFactoryNavSpawnRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            SideState playerSide = match.GetSide(SideId.Cyan);
            match.AddGoods(playerSide.Side, GoodType.Wood, 200);
            match.AddGoods(playerSide.Side, GoodType.Ore, 200);
            match.AddGoods(playerSide.Side, GoodType.Metal, 20);
            match.AddGoods(playerSide.Side, GoodType.Crystal, 10);

            Vector3 preferred = match.PlayerHq!.GlobalPosition + new Vector3(9f, 0f, 0f);
            IPathfinder mapRid = NavTestHelper.Pathfinder(arena);

            Building factoryBuilding = VerifierPlacement.PlaceNear(
                match, SideId.Cyan, BuildingType.RobotFactory, preferred, "Player RobotFactory");
            MatchStaging.FinishConstruction(factoryBuilding);

            Robot? spawned = null;
            factoryBuilding.RobotFactory!.RobotSpawned += (_, robot) => spawned = robot;

            AssertThat(factoryBuilding.RobotFactory.EnqueueRobot(RobotType.Worker, match)).IsTrue();
            TestTicks.RunSeconds(match, 15.1f);

            AssertThat(spawned).IsNotNull();
            Vector3 factoryPos = factoryBuilding.GlobalPosition;
            Vector3 robotPos = spawned!.GlobalPosition;
            float halfX = factoryBuilding.FootprintSize.X * 0.5f;
            float halfZ = factoryBuilding.FootprintSize.Y * 0.5f;
            bool insideFootprint = Mathf.Abs(robotPos.X - factoryPos.X) < halfX
                && Mathf.Abs(robotPos.Z - factoryPos.Z) < halfZ;
            AssertThat(insideFootprint).IsFalse();

            bool reachableToCenter = spawned!.Mover!.TryValidateDestination(Vector3.Zero, out _, out Vector3[]? path);
            AssertThat(reachableToCenter).IsTrue();
            AssertThat(path).IsNotNull();
            AssertThat(path!.Length > 0).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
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
            Building metalFactory = CreateTestBuilding(host, match, "PlayerMetal", SideId.Cyan, BuildingType.MetalFactory, config);
            input.Selection.SelectSingleBuilding(metalFactory);
            AssertThat(input.HandleHotkey(ControlBindings.QueueWorker, false, match)).IsFalse();
            match.RunTicks(1);
            AssertThat(input.HandleHotkey(ControlBindings.ToggleProductionPause, false, match)).IsFalse();

            // Enemy Robot Factory selected -> Z/X/P do nothing
            Building orangeRobotFactory = CreateTestBuilding(host, match, "OrangeRobotFac", SideId.Orange, BuildingType.RobotFactory, config);
            input.Selection.SelectSingleBuilding(orangeRobotFactory);
            AssertThat(input.HandleHotkey(ControlBindings.QueueWorker, false, match)).IsFalse();
            match.RunTicks(1);
            AssertThat(input.HandleHotkey(ControlBindings.ToggleProductionPause, false, match)).IsFalse();

            // Under-construction Player Robot Factory -> Z/X/P do nothing
            Building site = new() { Name = "PlayerRobotSite" };
            host.AddChild(site);
            site.StartConstruction(SideId.Cyan, BuildingType.RobotFactory, BuildingCatalog.GetFootprintSize(BuildingType.RobotFactory), config, null, null, null);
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
