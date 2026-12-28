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
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Roads;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Reasons;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Reasons;

/// <summary>What stands still in Long Combined has one sign, a chain in the panel that ends in Orders which help, and a place in the alarm list.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ReasonHudTests
{
    private static readonly DefinitionId _sawmill = new("sawmill");

    /// <summary>A view may show a reason of a few ticks ago.</summary>
    private const int ReasonsShownAgain = TickRate.TicksPerSecond / 2;

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private ArenaHudController _hud = null!;

    private RtsCameraController Camera => (RtsCameraController)_hud.GetViewport().GetCamera3D();

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined")));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _hud = _nav.Hud!;
        _match.SetBotEnabled(false);
        _match.Submit(MatchOrder.SetHaulers(SideId.Cyan, _match.PlayerHq!.Id, 0));
        _match.RunTicks(1);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void AStoppedBuildingHasOneSignAndItsChainEndsInAButtonThatHelps()
    {
        Building mill = AddMill(9f);
        RoadStaging.Lay(_match, RoadKind.Dirt, _match.PlayerHq!.GlobalPosition, mill.GlobalPosition);
        MatchStaging.AddGoods(_match, mill.Id, StoreRole.OutTray, [new GoodAmount(new DefinitionId("planks"), 60)]);
        _match.RunTicks(ReasonsShownAgain);
        _hud.StandstillSigns.Refresh();

        StandstillSign sign = _hud.StandstillSigns.Shown.Single(each => each.Building == mill.Id);
        AssertThat(mill.NoCrewIcon!.Visible).IsFalse();
        AssertThat(mill.HaulingIcons!.IsHookShown).IsFalse();

        // A crew comes: what is left is that nobody clears the tray.
        _match.Submit(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [_match.GetUnits(SideId.Cyan)[0].Id], mill.Id));
        _match.RunTicks(ReasonsShownAgain);
        sign.EmitSignal(BaseButton.SignalName.Pressed);
        RefreshPanel();
        ReasonBar bar = _hud.SelectionView.ReasonBar;
        AssertThat(_nav.PlayerInput.Selection.SelectedBuilding).IsEqual(mill);
        AssertThat(bar.Rows.Count).IsEqual(mill.ShownDetail!.Standstill!.Steps.Count);

        int step = mill.ShownDetail.Standstill.Steps.ToList().FindIndex(each => each.At == _match.PlayerHq!.Id);
        AssertThat(step).IsGreaterEqual(0);
        bar.Rows[step].ShowButton.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(Camera.FocusPoint.DistanceTo(_match.PlayerHq!.GlobalPosition with { Y = 0f })).IsLess(3f);

        bar.HelpButtons[0].EmitSignal(BaseButton.SignalName.Pressed);
        _match.RunTicks(1);
        AssertThat(_match.PlayerHq.ShownDetail!.Haulers!.Wanted).IsEqual(1);
    }

    [TestCase]
    public void AnAlarmLeadsToABuildingItStops()
    {
        Building mill = AddMill(9f);
        _match.RunTicks(ReasonsShownAgain);
        _hud.Alarms.Refresh();
        AssertThat(_hud.Alarms.Rows.Count).IsEqual(1);

        _hud.Alarms.Rows[0].EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(_nav.PlayerInput.Selection.SelectedBuilding).IsEqual(mill);
        AssertThat(Camera.FocusPoint.DistanceTo(mill.GlobalPosition with { Y = 0f })).IsLess(3f);

        // With the panel closed a notice line warns, and leads there too.
        _nav.PlayerInput.Selection.Clear();
        Camera.CenterOn(Vector3.Zero);
        AssertThat(_hud.Panels.IsOpen(HudPanelTable.Standstills)).IsFalse();
        _hud.Notices.Refresh();
        _hud.Notices.Rows.Single(row => row.Notice!.Panel == HudPanelTable.Standstills).Head.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(_nav.PlayerInput.Selection.SelectedBuilding).IsEqual(mill);
        AssertThat(Camera.FocusPoint.DistanceTo(mill.GlobalPosition with { Y = 0f })).IsLess(3f);
    }

    /// <summary>A kind without words would tell the player nothing.</summary>
    [TestCase]
    public void EveryReasonHasWords() =>
        AssertThat(System.Enum.GetValues<ReasonKind>().Where(kind => !ReasonText.HasTextFor(kind) && kind != default).ToArray()).IsEmpty();

    private Building AddMill(float distance)
    {
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        EntityId id = MatchStaging.AddFinished(_match, SideId.Cyan, _sawmill, hq + new Vector3(hq.X < 0f ? distance : -distance, 0f, 0f));
        return _match.GetBuildings(SideId.Cyan).First(building => building.Id == id);
    }

    private void RefreshPanel() => _hud.SelectionView.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
}
