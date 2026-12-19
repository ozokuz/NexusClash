using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Simulation.Orders;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Combat;

/// <summary>
/// In a 2v2 match "enemy" means "on another Team": Combat robots and Turrets fire only at the other
/// Team, and attack orders on an ally are refused like those on the own Side.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class AlliedCombatTests
{
    private static async Task<ArenaBuildResult> BuildTwoVsTwoAsync(ISceneRunner runner)
    {
        var config = MatchConfig.LoadDefault();
        config.Format = MatchFormat.TwoVsTwo;
        config.Seats = MatchSeats.DefaultFor(MatchFormat.TwoVsTwo);
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, (Node3D)runner.Scene(), config);
        arena.MatchController.SetBotEnabled(false);
        arena.MatchController.InitializeMatch();
        arena.FogOfWar.ExploreWholeMap();
        arena.FogOfWar.ToggleFullMapReveal();
        return arena;
    }

    [TestCase]
    public async Task CombatRobotsFireAtTheOtherTeamAndNeverAtAnAlly()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AlliedCombatScene" });
        ArenaBuildResult arena = await BuildTwoVsTwoAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            Vector3 basePos = OpenGround.Near(match, Vector3.Zero, 14f);
            Robot cyan = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            MatchStaging.SetAmmo(cyan, 10);
            Robot orangeAlly = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, basePos + new Vector3(3f, 0f, 0f));
            Robot limeEnemy = match.SpawnRobot(SideId.Lime, RobotType.CombatRobot, basePos + new Vector3(6.5f, 0f, 0f));
            arena.FogOfWar.RefreshVisibility();

            TestTicks.RunSeconds(match, 0.1f);

            AssertThat(orangeAlly.CurrentHp).IsEqual(orangeAlly.MaxHp);
            AssertThat(limeEnemy.CurrentHp).IsLess(limeEnemy.MaxHp);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    public async Task AttackOrdersOnAnAllyAreRefused()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AlliedOrdersScene" });
        ArenaBuildResult arena = await BuildTwoVsTwoAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            Vector3 basePos = OpenGround.Near(match, Vector3.Zero, 14f);
            Robot cyan = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            MatchStaging.SetAmmo(cyan, 10);
            Robot orangeAlly = match.SpawnRobot(SideId.Orange, RobotType.Worker, basePos + new Vector3(3f, 0f, 0f));
            Robot magentaEnemy = match.SpawnRobot(SideId.Magenta, RobotType.Worker, basePos + new Vector3(-3f, 0f, 0f));
            arena.FogOfWar.RefreshVisibility();

            AttackOrderResult onAlly = RobotCommandService.IssueAttackOrder(cyan, orangeAlly, match);
            OrderOutcome onAllyOutcome = TestTicks.ApplyOrders(match);
            AssertThat(onAllyOutcome.Accepted).IsEqual(0);
            RobotCommandService.IssueAttackOrder(cyan, match.GetHq(SideId.Orange)!, match);
            AssertThat(TestTicks.ApplyOrders(match).Accepted).IsEqual(0);
            RobotCommandService.IssueAttackOrder(cyan, magentaEnemy, match);
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    public async Task TurretsFireAtTheOtherTeamAndNeverAtAnAlly()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AlliedTurretScene" });
        ArenaBuildResult arena = await BuildTwoVsTwoAsync(runner);
        try
        {
            MatchController match = arena.MatchController;
            match.SetGoods(SideId.Cyan, new GoodAmounts(wood: 0, ore: 0, ammo: 10));
            Vector3 basePos = OpenGround.Near(match, Vector3.Zero, 14f);
            Building turret = ArenaBuilder.CreateBuildingNode(
                "CyanTurret", basePos, SideId.Cyan, BuildingType.Turret, arena.Config, arena.BuildingsRoot, startUnderConstruction: false);
            match.RegisterBuilding(turret);
            Robot orangeAlly = match.SpawnRobot(SideId.Orange, RobotType.Worker, basePos + new Vector3(3.5f, 0f, 0f));
            Robot limeEnemy = match.SpawnRobot(SideId.Lime, RobotType.Worker, basePos + new Vector3(6f, 0f, 0f));
            arena.FogOfWar.RefreshVisibility();

            TestTicks.RunSeconds(match, 0.1f);

            AssertThat(orangeAlly.CurrentHp).IsEqual(orangeAlly.MaxHp);
            AssertThat(limeEnemy.CurrentHp).IsLess(limeEnemy.MaxHp);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}
