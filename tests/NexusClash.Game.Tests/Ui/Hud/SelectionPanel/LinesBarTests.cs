using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using NexusClash.World.Carts;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>In Long Combined the player draws lines between Depots, sets them up in the panel, and sees the Carts on them.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LinesBarTests
{
    private static readonly DefinitionId _planks = new("planks");
    private static readonly DefinitionId _ore = new("ore");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private EntityId _depot;

    [BeforeTest]
    public void SetUp()
    {
        CartStaging.ChooseMatch();
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        MatchStaging.SetGoods(_match, SideId.Cyan, [new GoodAmount(_planks, 100)]);
        _depot = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("depot"), Beside(16f));
        MatchStaging.AddGoods(_match, _depot, StoreRole.Depot, [new GoodAmount(_ore, 50)]);
        RoadStaging.Lay(_match, RoadKind.Dirt, Beside(0f), Beside(16f));
        _match.RunTicks(1);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    /// <summary>A line dragged from the HQ to a Depot brings what the HQ has most of; its panel opens, and changes what it brings, with how many Carts, and what the HQ keeps.</summary>
    [TestCase]
    public void ALineIsDrawnByDraggingAndSetUpInThePanel()
    {
        BuildingPlacementController placement = _nav.Arena!.PlacementController;
        placement.BeginPlacement(RoadTools.Line);
        placement.DrawRoad(Beside(1f), Beside(15f));
        _match.RunTicks(1);
        AssertThat(Line.From).IsEqual(_match.PlayerHq!.Id);
        AssertThat(Line.To).IsEqual(_depot);
        AssertThat(Line.Good).IsEqual(_planks);
        AssertThat(placement.IsPlacing).IsFalse();

        AssertThat(_nav.PlayerInput.Selection.SelectedBuildingId).IsEqual(_match.PlayerHq.Id);
        RefreshPanel();
        LinesBar bar = _nav.Hud!.SelectionView.LinesBar;
        LineRow row = bar.Lines.Single();
        row.MoreButton.InvokeClick();
        row.OnReturnSelected(_match.Config.Goods.All.ToList().IndexOf(_ore) + 1);
        bar.Keeps.Single().Slider.Value = 40;
        _match.RunTicks(1);
        AssertThat(Line.Wanted).IsEqual(2);
        AssertThat(Line.ReturnGood).IsEqual(_ore);
        AssertThat(_match.LastView!.Buildings.Single(building => building.Id == _match.PlayerHq.Id).StoreFor(StoreRole.Depot)!.Keeps[_planks]).IsEqual(40);

        row.RemoveButton.InvokeClick();
        _match.RunTicks(1);
        RefreshPanel();
        AssertThat(bar.Lines.Count).IsEqual(0);
    }

    /// <summary>The Cart is drawn with what is on it, and the flow view counts what it brought.</summary>
    [TestCase]
    public async System.Threading.Tasks.Task TheCartAndWhatItBringsAreShown()
    {
        MatchStaging.AddLine(_match, SideId.Cyan, _match.PlayerHq!.Id, _depot, _planks, back: null, carts: 1);
        CartViews views = CartViews.FindFor(_match)!;
        bool wasLoaded = false;
        for (int second = 0; second < 40 && Line.Delivered == 0; second++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
            wasLoaded |= views.Carts.Values.Any(cart => cart.FindChild("Boards", recursive: true, owned: false) is Node3D { Visible: true });
        }

        AssertThat(wasLoaded).IsTrue();
        _nav.Hud!.Flow.IsKept = true;
        var tree = (SceneTree)Engine.GetMainLoop();
        for (int frame = 0; frame < 3; frame++)
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }

        AssertThat(_nav.Hud.Flow.LineTexts).ContainsExactly($"{Line.Delivered} {_match.Config.Goods.GetDisplayName(_planks)}");
    }

    private void RefreshPanel() => _nav.Hud!.SelectionView.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);

    private LineView Line => _match.LastView!.Carts!.Lines.Single();

    private Vector3 Beside(float metres)
    {
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        return hq + new Vector3(hq.X < 0f ? metres : -metres, 0f, 0f);
    }
}
