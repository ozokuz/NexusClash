using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Robots;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Robots.Worker;

/// <summary>
/// GdUnit4 port of Unity's Editor/WorkerRenameVerifier.cs (#35 / #48):
/// Verifies Gatherer is renamed to Worker across enums (preserving wire values),
/// catalog descriptions, control bindings, MatchConfig tuning, Worker nodes, and opening rosters.
/// </summary>
[TestSuite]
public sealed class WorkerRenameTests
{
    private static bool ContainsGatherer(string text)
    {
        return !string.IsNullOrEmpty(text)
            && text.IndexOf("gatherer", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EnumsWireValuesCatalogAndControlsUseWorkerTerminology()
    {
        AssertThat(Enum.GetName(typeof(RobotType), 0)).IsEqual("Worker");
        AssertThat((int)RobotType.CombatRobot).IsEqual(1);

        RobotType workerType = 0;
        AssertThat(BuildingCatalog.GetRobotDisplayName(workerType)).IsEqual("Worker");
        AssertThat(ContainsGatherer(BuildingCatalog.GetRobotDescription(workerType))).IsFalse();

        foreach (BuildingType station in new[] { BuildingType.WoodStation, BuildingType.OreStation, BuildingType.CrystalStation })
        {
            string desc = BuildingCatalog.GetDescription(station);
            AssertThat(desc.Contains("Workers")).IsTrue();
            AssertThat(ContainsGatherer(desc)).IsFalse();
        }

        bool foundQueueWorker = false;
        foreach (ControlsSection section in ControlBindings.Sections)
        {
            foreach (ControlsEntry entry in section.Entries)
            {
                AssertThat(ContainsGatherer(entry.Description)).IsFalse();
                if (entry.Description == "Queue Worker")
                {
                    foundQueueWorker = true;
                }
            }
        }

        AssertThat(foundQueueWorker).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MatchConfigPreservesWorkerTuningValues()
    {
        MatchConfig config = new();
        AssertThat(config.DefaultFaction.OpeningRobots.Single()).IsEqual(new OpeningRobots(new DefinitionId("worker"), 4));
        AssertThat(config.WorkerMaxHp).IsEqual(80);
        AssertThat(config.WorkerSpeed).IsEqualApprox(3.5f, 0.001f);
        AssertThat(config.WorkerSightRange).IsEqualApprox(10f, 0.001f);
        AssertThat(config.WorkerCarryCapacity).IsEqual(10);
        AssertThat(config.WorkerFillSeconds).IsEqualApprox(8f, 0.001f);
        AssertThat(config.WorkerUnloadSeconds).IsEqualApprox(1f, 0.001f);
        AssertThat(config.WorkerBuildSeconds).IsEqualApprox(15f, 0.001f);
        AssertThat(config.WorkerBuildCost.Crystal).IsEqual(2);
        AssertThat(config.WorkerBuildCost.Metal).IsEqual(4);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task OpeningRosterSpawnsFourWorkersPerSideWithWorkerBehavior()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "WorkerRenameScene" });
        Node3D root = new() { Name = "WorkerRenameRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            // Orange's Workers are out of Cyan's sight: the match holds them without nodes.
            List<RobotState> orange = TestRobots.Of(match, SideId.Orange);
            AssertThat(orange.Count).IsEqual(4);
            foreach (RobotState robot in orange)
            {
                AssertThat(DefinitionIds.RobotTypeOf(robot.Definition)).IsEqual(RobotType.Worker);
                AssertThat(robot.MaxHp).IsEqual(80);
            }

            foreach (SideId side in new[] { SideId.Cyan })
            {
                IReadOnlyList<Robot> robots = match.GetSide(side).Robots;
                AssertThat(robots.Count).IsEqual(4);
                for (int i = 0; i < robots.Count; i++)
                {
                    Robot robot = robots[i];
                    AssertThat(robot).IsNotNull();
                    AssertThat((int)robot.Type).IsEqual(0);
                    AssertThat(robot.DisplayName).IsEqual("Worker");
                    AssertThat(ContainsGatherer(robot.Name.ToString())).IsFalse();
                    AssertThat(robot.Worker).IsNotNull();
                    AssertThat(robot.MaxHp).IsEqual(80);
                    AssertThat(robot.SightRange).IsEqualApprox(10f, 0.001f);
                    AssertThat(robot.MoveSpeed).IsEqualApprox(3.5f, 0.001f);
                }
            }
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
