using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Dialogs.FieldGuide;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui;

/// <summary>
/// Seam tests verifying editor-authored scene wiring for nav_scene, hud, title_scene, match_flow,
/// match_debug_menu, BuildBar previews/signals, FactoryQueueSlot signals, and building component exports.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SceneAuthoringAndWiringTests
{
    private readonly List<Node> cleanupNodes = new();

    [AfterTest]
    public void TearDown()
    {
        for (int i = cleanupNodes.Count - 1; i >= 0; i--)
        {
            Node node = cleanupNodes[i];
            if (GodotObject.IsInstanceValid(node))
            {
                node.GetParent()?.RemoveChild(node);
                node.Free();
            }
        }

        cleanupNodes.Clear();
    }

    private Node3D CreateRoot(string name)
    {
        Node3D root = new() { Name = name };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(root);
        cleanupNodes.Add(root);
        return root;
    }

    [TestCase]
    public void NavSceneAuthorsHudMatchFlowAndLanSync()
    {
        NavSceneRoot nav = NavSceneRoot.Instantiate();
        cleanupNodes.Add(nav);

        // Authored in nav_scene.tscn before _Ready runs
        AssertThat(nav.Hud).IsNotNull();
        AssertThat(nav.MatchFlow).IsNotNull();
        AssertThat(nav.MatchController.LanSync).IsNotNull();

        ArenaHudController authoredHud = nav.Hud!;
        MatchFlowController authoredFlow = nav.MatchFlow!;

        Node3D root = CreateRoot("NavSceneStartupRoot");
        root.AddChild(nav);

        AssertThat(nav.Hud).IsSame(authoredHud);
        AssertThat(nav.MatchFlow).IsSame(authoredFlow);
        AssertThat(nav.MatchController.LanSync).IsNotNull();
    }

    [TestCase]
    public void HudAuthorsPlacementHintAndHonorsBuildCardPreviewAndSignal()
    {
        ArenaHudController hud = ArenaHudController.Instantiate();
        cleanupNodes.Add(hud);

        // PlacementHint is authored in hud.tscn before _Ready runs
        AssertThat(hud.PlacementHint).IsNotNull();

        Node3D root = CreateRoot("HudAuthoringRoot");
        root.AddChild(hud);

        AssertThat(hud.PlacementHint.Panel.GetIndex()).IsEqual(hud.BuildBar.Panel.GetIndex() + 1);

        // Authored preview texture on BuildCard is preserved (not overwritten)
        BuildCard turretCard = hud.BuildBar.CardFor(BuildingType.Turret)!;
        ImageTexture customTex = ImageTexture.CreateFromImage(Image.CreateEmpty(4, 4, false, Image.Format.Rgba8));
        turretCard.Preview.Texture = customTex;
        turretCard.Bind(() => null);
        AssertThat(turretCard.Preview.Texture).IsSame(customTex);

        // BuildCard Picked signal wired in build_bar.tscn reaches BuildBarView.BuildingPicked
        BuildingType? picked = null;
        hud.BuildBar.BuildingPicked += type => picked = type;
        turretCard.OnPressed();
        AssertThat(picked).IsEqual(BuildingType.Turret);
    }

    [TestCase]
    public void TitleAndMatchFlowAuthorDialogsAndDebugMenuScene()
    {
        TitleSceneRoot title = TitleSceneRoot.Instantiate();
        Node3D titleRoot = CreateRoot("TitleAuthoringRoot");
        titleRoot.AddChild(title);

        AssertThat(SettingsPanel.Find(title)).IsNotNull();
        AssertThat(ControlsOverlay.Find(title)).IsNotNull();
        AssertThat(FieldGuide.Find(title)).IsNotNull();

        titleRoot.RemoveChild(title);
        title.Free();

        NavSceneRoot nav = NavSceneRoot.Instantiate();
        Node3D matchRoot = CreateRoot("MatchFlowAuthoringRoot");
        matchRoot.AddChild(nav);

        AssertThat(SettingsPanel.Find(nav.MatchFlow)).IsNotNull();
        AssertThat(ControlsOverlay.Find(nav.MatchFlow)).IsNotNull();
        AssertThat(FieldGuide.Find(nav.MatchFlow)).IsNotNull();
        AssertThat(nav.MatchFlow!.IsDebugMenuOpen).IsFalse();

        nav.MatchFlow.ToggleDebugMenu();
        AssertThat(nav.MatchFlow.IsDebugMenuOpen).IsTrue();
        nav.MatchFlow.ToggleDebugMenu();
        AssertThat(nav.MatchFlow.IsDebugMenuOpen).IsFalse();
    }

    [TestCase]
    public void BuildingComponentsUseTypedOwnerExports()
    {
        Building turret = ResourceCache.Load<PackedScene>("res://game/entities/buildings/turret/turret.tscn").Instantiate<Building>();
        Building robotFactory = ResourceCache.Load<PackedScene>("res://game/entities/buildings/robot_factory/robot_factory.tscn").Instantiate<Building>();
        Building metalFactory = ResourceCache.Load<PackedScene>("res://game/entities/buildings/metal_factory/metal_factory.tscn").Instantiate<Building>();
        Building munitionsFactory = ResourceCache.Load<PackedScene>("res://game/entities/buildings/munitions_factory/munitions_factory.tscn").Instantiate<Building>();

        Node3D root = CreateRoot("BuildingExportOwnerRoot");
        root.AddChild(turret);
        root.AddChild(robotFactory);
        root.AddChild(metalFactory);
        root.AddChild(munitionsFactory);

        AssertThat(turret.Turret!.Building).IsSame(turret);
        AssertThat(robotFactory.RobotFactory!.Building).IsSame(robotFactory);
        AssertThat(metalFactory.AutomaticFactory!.Building).IsSame(metalFactory);
        AssertThat(munitionsFactory.AutomaticFactory!.Building).IsSame(munitionsFactory);
    }
}
