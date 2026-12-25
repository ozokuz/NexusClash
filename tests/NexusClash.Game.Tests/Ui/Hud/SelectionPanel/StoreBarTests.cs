using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>In Long Combined the player sees what lies in each building, sizes its trays and has Workers carry Goods.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class StoreBarTests
{
    private static readonly DefinitionId _wood = new("wood");
    private static readonly DefinitionId _planks = new("planks");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined")));
        NavSceneRoot nav = _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = nav.MatchController;
        _input = nav.PlayerInput;
        _panel = nav.Hud!.SelectionView;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void TheTraysOfASelectedFactoryShowAndTakeASize()
    {
        EntityId mill = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("sawmill"), Beside(8f));
        MatchStaging.AddGoods(_match, mill, StoreRole.OutTray, [new GoodAmount(_planks, 7)]);
        Select(BuildingOf(mill));
        StoreBar bar = _panel.StoreBar;

        AssertThat(bar.Rows.Select(row => row.TitleText).ToArray()).IsEqual(new[] { "In-tray", "Out-tray" });
        AssertThat(bar.Rows[0].AmountText(_wood)).StartsWith("0/");
        string normal = bar.Rows[1].AmountText(_planks);
        AssertThat(normal).StartsWith("7/");
        AssertThat(BuildingOf(mill).GoodsPallets!.Stacks.Select(stack => (stack.Good.Value, stack.Parcels > 0)).ToArray())
            .IsEqual(new[] { ("wood", false), ("planks", true), ("sawdust", false) });

        bar.SizeButton(TraySize.Lean).InvokeClick();
        _match.RunTicks(1);
        Select(BuildingOf(mill));
        AssertThat(bar.Rows[1].AmountText(_planks)).IsNotEqual(normal);

        // The HQ has no trays to size.
        Select(_match.PlayerHq!);
        AssertThat(bar.IsShown).IsTrue();
        AssertThat(bar.IsSizeShown).IsFalse();
    }

    [TestCase]
    public void ARightClickOnASiteHasWorkersBringItsGoodsAndBuildIt()
    {
        EntityId id = MatchStaging.AddSite(_match, SideId.Cyan, new DefinitionId("depot"), Beside(8f));
        Building site = BuildingOf(id);
        // Clankers carry only where a road leads.
        _nav.Arena!.PlacementController.BeginPlacement(RoadTools.Dirt);
        _nav.Arena.PlacementController.DrawRoad(_match.PlayerHq!.GlobalPosition, site.GlobalPosition);
        _nav.Arena.PlacementController.CancelPlacement();
        _input.Selection.AddUnits(_match.GetUnits(SideId.Cyan));
        AssertThat(_input.CarryHintFor(site)).IsEqual("Right-click to bring Goods and build the Depot");

        _input.HandleRightClickTarget(site.HitBody, site.GlobalPosition, shiftHeld: false);
        for (int second = 0; second < 90 && site.IsUnderConstruction; second++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
        }

        AssertThat(site.IsUnderConstruction).IsFalse();
        AssertThat(_input.CarryHintFor(site)).IsEqual("Alt+right-click to carry Goods to the Depot");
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
