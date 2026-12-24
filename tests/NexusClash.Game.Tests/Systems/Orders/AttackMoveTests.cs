using NexusClash.Simulation;
using NexusClash.Tools;
using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Orders;

namespace NexusClash.Tests.Systems.Orders;

/// <summary>
/// Attack-move's input (#135): the command service sends an Attack-move order for the Robots and point,
/// the match records it, and the Robot shows it as its activity. How Attack-move plays out is covered
/// by the simulation tests (AttackMoveTests).
/// </summary>
[TestSuite]
public sealed class AttackMoveTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task AttackMoveIsRecordedAndReappliesFromTheRecord()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AttackMoveRecordScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = StageMatch(arena);
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);
            Robot attacker = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, basePos);
            List<MatchOrder> recorded = new();
            match.OrderRecorded += order => recorded.Add(order.Order);

            Vector3 point = basePos + new Vector3(10f, 0f, 0f);
            RobotCommandService.IssueAttackMoveOrder(new[] { attacker }, point);
            match.RunTicks(1);

            AssertThat(recorded.Count).IsEqual(1);
            MatchOrder attackMove = recorded[0];
            AssertThat(attackMove.Kind).IsEqual(MatchOrderKind.AttackMove);
            AssertThat(attackMove.Point.ToGodot()).IsEqual(point);
            AssertThat(attackMove.Robots).ContainsExactly(attacker.Id);

            RobotCommandService.IssueMoveOrder(attacker, basePos + new Vector3(-8f, 0f, 0f));
            match.RunTicks(1);
            AssertThat(attacker.Combat!.State).IsEqual(CombatRobotState.Moving);

            match.Submit(attackMove);
            match.RunTicks(1);
            AssertThat(attacker.Combat.State).IsEqual(CombatRobotState.AttackMoving);
            AssertThat(attacker.ShownDetail!.Activity.Kind).IsEqual(RobotActivityKind.AttackMoving);
            AssertThat(attacker.Mover!.CurrentDestination.DistanceTo(point)).IsLess(1f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static MatchController StageMatch(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        match.InitializeMatch();
        match.SetBotEnabled(false);
        arena.FogOfWar.ExploreWholeMap();
        arena.FogOfWar.ToggleFullMapReveal();
        return match;
    }
}
