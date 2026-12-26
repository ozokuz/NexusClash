using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.WasteHeap;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>In Long Combined the player decides from the Info card how a workplace works beyond its recipe, and sees what lies on a waste heap.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class WorkshopBarTests
{
    private static readonly DefinitionId _elarans = new("elarans");
    private static readonly DefinitionId _sawdust = new("sawdust");

    private Node3D? _host;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Factions = [_elarans, _elarans] }, new DefinitionId("long_combined")));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        _match = nav.MatchController;
        _input = nav.PlayerInput;
        _panel = nav.Hud!.SelectionView;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void TheButtonsTurnALongShiftAndToolsOnAndMakeTheFactoryCleaner()
    {
        Building mill = BuildingOf(MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("sawmill"), Beside(9f)));
        Select(mill);
        AssertThat(_panel.WorkshopBar.ButtonOf(UpgradeKind.Cleaner).Interactable).IsFalse();
        MatchStaging.SetTier(_match, SideId.Cyan, 3);
        Select(mill);
        WorkshopBar bar = _panel.WorkshopBar;
        AssertThat(bar.Visible).IsTrue();

        bar.LongShiftButton.InvokeClick();
        bar.ToolsButton.InvokeClick();
        bar.ButtonOf(UpgradeKind.Cleaner).InvokeClick();
        _match.RunTicks(1);
        Select(mill);

        AssertThat(mill.ShownDetail!.Workshop!.IsLongShift && mill.ShownDetail.Workshop.UsesTools).IsTrue();
        AssertThat(bar.StatusText).IsNotEmpty();
        AssertThat(bar.ButtonOf(UpgradeKind.Bigger).Visible || bar.ButtonOf(UpgradeKind.Cleaner).Visible).IsFalse();
        AssertThat(_panel.DetailsLabel.Text).Contains("being made Cleaner");

        Select(_match.PlayerHq!);
        AssertThat(bar.Visible).IsFalse();
    }

    /// <summary>The HQ lists no waste it doesn't hold, although it has a limit for it.</summary>
    [TestCase]
    public void AHeapGrowsWithItsWasteAndTheHqSaysHowMuchWasteItHolds()
    {
        Building heap = BuildingOf(MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("waste_heap"), Beside(6f)));
        Select(heap);
        WasteHeapVisuals visuals = heap.GetNode<WasteHeapVisuals>("HeapVisuals");
        AssertThat(visuals.Fill).IsEqual(0f);
        MatchStaging.AddGoods(_match, heap.Id, StoreRole.Heap, [new GoodAmount(_sawdust, 20)]);
        _match.RunTicks(1);
        AssertThat(visuals.Fill).IsEqual(0.5f);

        Select(_match.PlayerHq!);
        StoreRow row = _panel.StoreBar.Rows.Single();
        AssertThat(row.AmountText(_sawdust)).IsEmpty();
        MatchStaging.AddGoods(_match, _match.PlayerHq!.Id, StoreRole.Depot, [new GoodAmount(_sawdust, 30)]);
        _match.RunTicks(1);
        Select(_match.PlayerHq!);
        AssertThat(row.AmountText(_sawdust)).IsEqual("30");
        AssertThat(row.TitleText).Contains("waste 30/");
    }

    private Vector3 Beside(float distance)
    {
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        return hq + new Vector3(hq.X < 0f ? distance : -distance, 0f, 0f);
    }

    private Building BuildingOf(EntityId id) => _match.GetBuildings(SideId.Cyan).First(building => building.Id == id);

    private void Select(Building building)
    {
        _input.Selection.SelectSingleBuilding(building);
        _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
    }
}
