using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Units.Worker;

/// <summary>
/// GdUnit4 port of Unity's Editor/WorkerRenameVerifier.cs (#35 / #48):
/// Verifies Gatherer is renamed to Worker across ids,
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
    public void CatalogAndControlsUseWorkerTerminology()
    {
        DefinitionId workerType = UnitIds.Worker;
        AssertThat(UnitCatalog.Default.GetDisplayName(workerType)).IsEqual("Worker");
        AssertThat(ContainsGatherer(UnitCatalog.Default.Find(workerType)!.Description)).IsFalse();

        foreach (DefinitionId station in new[] { BuildingIds.WoodStation, BuildingIds.OreStation, BuildingIds.CrystalStation })
        {
            string desc = BuildingCatalog.Default.Find(station)!.Description;
            AssertThat(desc.Contains("Workers")).IsTrue();
            AssertThat(ContainsGatherer(desc)).IsFalse();
        }

        bool foundQueueWorker = false;
        foreach (ControlsSection section in ControlsGuide.Sections(ControlBindings.Current))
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
        UnitDefinition worker = config.Units.Worker;
        AssertThat(config.DefaultFaction.OpeningUnits.Single()).IsEqual(new OpeningUnits(UnitIds.Worker, 4));
        AssertThat(worker.MaxHp).IsEqual(80);
        AssertThat(worker.Speed).IsEqualApprox(3.5f, 0.001f);
        AssertThat(worker.SightRange).IsEqualApprox(10f, 0.001f);
        AssertThat(worker.CarryCapacity).IsEqual(10);
        AssertThat(worker.FillSeconds).IsEqualApprox(8f, 0.001f);
        AssertThat(worker.UnloadSeconds).IsEqualApprox(1f, 0.001f);
        AssertThat(worker.BuildSeconds).IsEqualApprox(15f, 0.001f);
        AssertThat(worker.GetBuildCost().Crystal).IsEqual(2);
        AssertThat(worker.GetBuildCost().Metal).IsEqual(4);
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
            List<UnitState> orange = TestUnits.Of(match, SideId.Orange);
            AssertThat(orange.Count).IsEqual(4);
            foreach (UnitState unit in orange)
            {
                AssertThat(unit.Definition).IsEqual(UnitIds.Worker);
                AssertThat(unit.MaxHp).IsEqual(80);
            }

            foreach (SideId side in new[] { SideId.Cyan })
            {
                IReadOnlyList<Unit> units = match.GetSide(side).Units;
                AssertThat(units.Count).IsEqual(4);
                for (int i = 0; i < units.Count; i++)
                {
                    Unit unit = units[i];
                    AssertThat(unit).IsNotNull();
                    AssertThat(unit.Type).IsEqual(UnitIds.Worker);
                    AssertThat(unit.DisplayName).IsEqual("Worker");
                    AssertThat(ContainsGatherer(unit.Name.ToString())).IsFalse();
                    AssertThat(unit.Worker).IsNotNull();
                    AssertThat(unit.MaxHp).IsEqual(80);
                    AssertThat(unit.SightRange).IsEqualApprox(10f, 0.001f);
                    AssertThat(unit.MoveSpeed).IsEqualApprox(3.5f, 0.001f);
                }
            }
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
