using System;
using GdUnit4;
using Godot;
using NexusClash.Tests.Shared;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Ui.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.World;

/// <summary>
/// Verifies that WorldHealthBar is authored as a scene, instanced under every entity's
/// HealthBarAnchor without doubling its height offset, and updates fill scale/colour and
/// visibility across selection, damage, and fog of war.
/// </summary>
[TestSuite]
public sealed class WorldHealthBarTests
{
    private static readonly Color _highColor = Color.Color8(62, 214, 126, 255);
    private static readonly Color _midColor = Color.Color8(236, 194, 58, 255);
    private static readonly Color _lowColor = Color.Color8(232, 72, 66, 255);

    [TestCase]
    [RequireGodotRuntime]
    public void EntityScenesInstanceWorldHealthBarAtHealthBarAnchor()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        Node3D host = new() { Name = "WorldHealthBarAnchorHost" };
        tree.Root.AddChild(host);
        try
        {
            foreach (DefinitionId type in BuildingCatalog.Default.All.Select(b => b.DefinitionId))
            {
                BuildingDefinition? def = BuildingCatalog.Default.Find(type);
                AssertThat(def).IsNotNull();
                AssertThat(def!.Scene).IsNotNull();

                Building building = def.Scene!.Instantiate<Building>();
                host.AddChild(building);
                building.InitializeEntity(SideId.Cyan, def.DisplayName, def.MaxHp, def.SightRange);

                Node3D? anchor = building.GetNodeOrNull<Node3D>("HealthBarAnchor");
                AssertThat(anchor).IsNotNull();
                WorldHealthBar? bar = anchor!.GetNodeOrNull<WorldHealthBar>("WorldHealthBar");
                AssertThat(bar).IsNotNull();
                AssertThat(bar!.SceneFilePath).IsEqual(WorldHealthBar.ScenePath);
                AssertThat(building.WorldHealthBar).IsSame(bar);
                AssertThat(bar.IsVisible).IsFalse();
            }

            foreach (UnitDefinition def in UnitCatalog.Default.All)
            {
                AssertThat(def.Scene).IsNotNull();
                Unit unit = def.Scene!.Instantiate<Unit>();
                host.AddChild(unit);
                unit.InitializeEntity(SideId.Cyan, def.DisplayName, def.MaxHp, def.SightRange);

                Node3D? anchor = unit.GetNodeOrNull<Node3D>("Visuals/HealthBarAnchor");
                AssertThat(anchor).IsNotNull();
                WorldHealthBar? bar = anchor!.GetNodeOrNull<WorldHealthBar>("WorldHealthBar");
                AssertThat(bar).IsNotNull();
                AssertThat(bar!.SceneFilePath).IsEqual(WorldHealthBar.ScenePath);
                AssertThat(unit.WorldHealthBar).IsSame(bar);
                AssertThat(bar.IsVisible).IsFalse();
            }
        }
        finally
        {
            host.GetParent()?.RemoveChild(host);
            host.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HealthBarAnchorHeightFillThresholdsAndFogVisibilityMatchBehavior()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        Node3D host = new() { Name = "WorldHealthBarBehaviorHost" };
        tree.Root.AddChild(host);
        try
        {
            BuildingDefinition hqDef = BuildingCatalog.Default.Find(BuildingIds.Hq)!;
            Building hq = hqDef.Scene!.Instantiate<Building>();
            host.AddChild(hq);
            hq.GlobalPosition = new Vector3(10f, 0f, -5f);
            hq.InitializeEntity(SideId.Cyan, hqDef.DisplayName, 100, hqDef.SightRange);

            WorldHealthBar bar = hq.WorldHealthBar!;
            Node3D barVisuals = bar.GetNode<Node3D>("BarVisuals");
            MeshInstance3D fill = barVisuals.GetNode<MeshInstance3D>("Fill");

            AssertThat(bar.IsVisible).IsFalse();
            AssertThat(barVisuals.Visible).IsFalse();
            AssertThat(bar.OwnsNode(fill)).IsTrue();

            // Selecting shows the bar at the anchor height (not doubled) with high-HP green fill.
            hq.SetSelected(true);
            AssertThat(bar.IsVisible).IsTrue();
            AssertThat(barVisuals.Visible).IsTrue();
            AssertThat(barVisuals.GlobalPosition.Y).IsEqualApprox(hq.HealthBarHeight, 0.001f);
            AssertFillColor(fill, _highColor);

            // Damage to 50% -> mid yellow; unselected still stays visible because damaged.
            hq.SetSelected(false);
            MatchStaging.Damage(hq, 50);
            AssertThat(bar.IsVisible).IsTrue();
            AssertFillColor(fill, _midColor);
            AssertThat(fill.Scale.X).IsEqualApprox(hq.HealthBarWidth * 0.5f, 0.01f);

            // Damage to 20% -> low red.
            MatchStaging.Damage(hq, 30);
            AssertFillColor(fill, _lowColor);
            AssertThat(fill.Scale.X).IsEqualApprox(hq.HealthBarWidth * 0.2f, 0.01f);

            // Fog hides the bar; revealing restores it.
            hq.SetVisibleToPlayer(false);
            AssertThat(bar.IsVisible).IsFalse();
            AssertThat(barVisuals.Visible).IsFalse();

            hq.SetVisibleToPlayer(true);
            AssertThat(bar.IsVisible).IsTrue();
            AssertThat(barVisuals.Visible).IsTrue();
        }
        finally
        {
            host.GetParent()?.RemoveChild(host);
            host.Free();
        }
    }

    [TestCase(HealthBarRule.WhenSelected, false, false, true)]
    [TestCase(HealthBarRule.WhenDamaged, false, true, true)]
    [TestCase(HealthBarRule.Always, true, true, true)]
    [RequireGodotRuntime]
    public void ThePlayerChoosesWhenBarsShow(HealthBarRule rule, bool whole, bool damaged, bool selected)
    {
        using System.IDisposable isolated = UiTestHelper.UseIsolatedSettings("user://test_settings_health_bars_248.cfg");
        BuildingDefinition definition = BuildingCatalog.Default.Find(BuildingIds.Hq)!;
        Building hq = definition.Scene!.Instantiate<Building>();
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(hq);
        try
        {
            hq.InitializeEntity(SideId.Cyan, definition.DisplayName, 100, definition.SightRange);
            GameSettings.From(null)!.HealthBars.Value = rule;
            hq.WorldHealthBar!._Process(0.0);
            AssertThat(hq.WorldHealthBar.IsVisible).IsEqual(whole);
            MatchStaging.Damage(hq, 10);
            AssertThat(hq.WorldHealthBar.IsVisible).IsEqual(damaged);
            hq.SetSelected(true);
            AssertThat(hq.WorldHealthBar.IsVisible).IsEqual(selected);
            hq.SetVisibleToPlayer(false);
            AssertThat(hq.WorldHealthBar.IsVisible).IsFalse();
        }
        finally
        {
            hq.GetParent().RemoveChild(hq);
            hq.Free();
        }
    }

    private static void AssertFillColor(MeshInstance3D fill, Color expected)
    {
        var material = fill.MaterialOverride as StandardMaterial3D;
        AssertThat(material).IsNotNull();
        AssertThat(material!.ShadingMode).IsEqual(BaseMaterial3D.ShadingModeEnum.Unshaded);
        AssertThat(material.CullMode).IsEqual(BaseMaterial3D.CullModeEnum.Disabled);
        AssertThat(material.AlbedoColor.R).IsEqualApprox(expected.R, 0.002f);
        AssertThat(material.AlbedoColor.G).IsEqualApprox(expected.G, 0.002f);
        AssertThat(material.AlbedoColor.B).IsEqualApprox(expected.B, 0.002f);
    }
}
