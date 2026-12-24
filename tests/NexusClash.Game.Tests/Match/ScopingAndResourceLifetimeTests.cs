using NexusClash.Tests.Shared;
using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Systems.FogOfWar;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;
using NexusClash.Ui.World;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// Seam tests for queued-service exclusion, multi-match scoping (Worker stats, BuildBar tooltips,
/// match-scoped combat notices), and cached Resource lifetime under GC pressure.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ScopingAndResourceLifetimeTests
{
    private readonly List<Node> _cleanupNodes = new();

    [AfterTest]
    public void TearDown()
    {
        for (int i = _cleanupNodes.Count - 1; i >= 0; i--)
        {
            Node node = _cleanupNodes[i];
            if (GodotObject.IsInstanceValid(node))
            {
                node.GetParent()?.RemoveChild(node);
                node.Free();
            }
        }

        _cleanupNodes.Clear();
    }

    private Node3D CreateRoot(string name)
    {
        Node3D root = new() { Name = name };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(root);
        _cleanupNodes.Add(root);
        return root;
    }

    [TestCase]
    public void QueuedMatchAndFogServicesAreExcludedFromFindFor()
    {
        Node3D rootA = CreateRoot("QueuedMatchA");
        Node3D rootB = CreateRoot("LiveMatchB");
        ArenaBuildResult arenaA = ArenaBuilder.BuildArena(rootA, new MatchConfig().WithOpeningWorkers(0), initializeMatch: false);
        ArenaBuildResult arenaB = ArenaBuilder.BuildArena(rootB, new MatchConfig().WithOpeningWorkers(0), initializeMatch: false);

        arenaA.MatchController.QueueFree();
        arenaA.FogOfWar.QueueFree();

        AssertThat(MatchController.FindFor(null)).IsSame(arenaB.MatchController);
        AssertThat(MatchController.FindFor(arenaA.ArenaRoot)).IsSame(arenaB.MatchController);
        AssertThat(FogOfWarSystem.FindFor(null)).IsSame(arenaB.FogOfWar);
        AssertThat(FogOfWarSystem.FindFor(arenaA.ArenaRoot)).IsSame(arenaB.FogOfWar);
    }

    [TestCase]
    public void WorkerTooltipAndCombatNoticeRespectOwningMatchScope()
    {
        Node3D rootA = CreateRoot("ScopeMatchA");
        Node3D rootB = CreateRoot("ScopeMatchB");

        var configA = MatchConfig.FromRules(TestCatalogs.RulesWithChanged(
            [TestCatalogs.CopyBuilding(BuildingIds.Turret, turret => turret.Cost = new() { ["wood"] = 33 })],
            [TestCatalogs.CopyRobot(RobotIds.Worker, worker => (worker.CarryCapacity, worker.WeaponDamage) = (11, 7))]));
        configA.WithOpeningWorkers(1);

        var configB = MatchConfig.FromRules(TestCatalogs.RulesWithChanged(
            [TestCatalogs.CopyBuilding(BuildingIds.Turret, turret => turret.Cost = new() { ["wood"] = 77 })],
            [TestCatalogs.CopyRobot(RobotIds.Worker, worker => (worker.CarryCapacity, worker.WeaponDamage) = (22, 19))]));
        configB.WithOpeningWorkers(1);

        ArenaBuildResult arenaA = ArenaBuilder.BuildArena(rootA, configA, initializeMatch: true);
        ArenaBuildResult arenaB = ArenaBuilder.BuildArena(rootB, configB, initializeMatch: true);

        // 1. Worker stats resolve from owning match, not first match in tree
        Robot workerA = arenaA.MatchController.GetRobots(SideId.Cyan)[0];
        Robot workerB = arenaB.MatchController.GetRobots(SideId.Cyan)[0];
        AssertThat(workerA.Worker!.CarryCapacity).IsEqual(11);
        AssertThat(workerA.Worker.MeleeDamage).IsEqual(7);
        AssertThat(workerB.Worker!.CarryCapacity).IsEqual(22);
        AssertThat(workerB.Worker.MeleeDamage).IsEqual(19);

        // 2. BuildBar tooltip resolves from context match, not first match in tree
        TooltipContent tipA = BuildBarView.TooltipFor(BuildingIds.Turret, null, arenaA.ArenaRoot);
        TooltipContent tipB = BuildBarView.TooltipFor(BuildingIds.Turret, null, arenaB.ArenaRoot);
        AssertThat(tipA.Cost!.Value.Wood).IsEqual(33);
        AssertThat(tipB.Cost!.Value.Wood).IsEqual(77);

        // 3. Match-scoped combat stop notice reaches only the owning match's event
        List<string> notesA = new();
        List<string> notesB = new();
        arenaA.MatchController.CombatRobotStoppedWithNote += (_, note) => notesA.Add(note);
        arenaB.MatchController.CombatRobotStoppedWithNote += (_, note) => notesB.Add(note);

        Robot combatB = arenaB.MatchController.SpawnRobot(
            SideId.Cyan, RobotIds.CombatRobot, new Vector3(-28f, 0f, -28f), 0f);
        MatchStaging.SetAmmo(combatB, 0);
        // Directly notify via owning match when stopping with note
        arenaB.MatchController.NotifyCombatRobotStoppedWithNote(combatB.Combat!, "Out of Ammo");

        AssertThat(notesA.Count).IsEqual(0);
        AssertThat(notesB.Count).IsEqual(1);
        AssertThat(notesB[0]).IsEqual("Out of Ammo");
    }

    [TestCase]
    public void CachedWidgetSceneAndShaderLoadsSurviveGcPressure()
    {
        WeakReference<PackedScene> buttonSceneRef = CaptureWeak(() => ResourceCache.Load<PackedScene>("res://Game/Ui/Kit/ui_button.tscn"));
        WeakReference<PackedScene> noticeSceneRef = CaptureWeak(() => ResourceCache.Load<PackedScene>(NoticeLine.ScenePath));
        WeakReference<PackedScene> cursorSceneRef = CaptureWeak(() => ResourceCache.Load<PackedScene>(CursorMessageBox.ScenePath));
        WeakReference<PackedScene> hintSceneRef = CaptureWeak(() => ResourceCache.Load<PackedScene>(PlacementHintChip.ScenePath));
        WeakReference<PackedScene> healthSceneRef = CaptureWeak(() => ResourceCache.Load<PackedScene>(WorldHealthBar.ScenePath));
        WeakReference<Shader> fogShaderRef = CaptureWeak(() => ResourceCache.Load<Shader>(FogOfWarSystem.DefaultShaderPath));
        WeakReference<Shader> vignetteShaderRef = CaptureWeak(() => ResourceCache.Load<Shader>(ArenaEnvironmentBuilder.VignetteShaderPath));

        for (int i = 0; i < 6; i++)
        {
            UiButton button = UiKit.InstantiateScene<UiButton>("res://Game/Ui/Kit/ui_button.tscn");
            button.Free();

            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        }

        AssertThat(buttonSceneRef.TryGetTarget(out _)).IsTrue();
        AssertThat(noticeSceneRef.TryGetTarget(out _)).IsTrue();
        AssertThat(cursorSceneRef.TryGetTarget(out _)).IsTrue();
        AssertThat(hintSceneRef.TryGetTarget(out _)).IsTrue();
        AssertThat(healthSceneRef.TryGetTarget(out _)).IsTrue();
        AssertThat(fogShaderRef.TryGetTarget(out _)).IsTrue();
        AssertThat(vignetteShaderRef.TryGetTarget(out _)).IsTrue();
    }

    private static WeakReference<T> CaptureWeak<T>(Func<T> getter) where T : class
    {
        return new WeakReference<T>(getter());
    }
}
