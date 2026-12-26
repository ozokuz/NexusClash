using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>In Long Combined the player sees for how long the food lasts, and gives a House its one upgrade from its Info card.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PeopleHudTests
{
    private static readonly DefinitionId _elarans = new("elarans");
    private static readonly DefinitionId _clankers = new("clankers");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void TheTopStripSaysHowLongTheFoodLastsAndWhenThereIsNone()
    {
        Begin(_elarans);
        AssertThat(_nav.Hud!.StockpileBar.FoodText).EndsWith("min");

        MatchStaging.SetGoods(_match, SideId.Cyan, []);
        _match.RunTicks(1);
        AssertThat(_nav.Hud.StockpileBar.FoodText).IsEqual("none");
    }

    [TestCase]
    public void AFactionThatDoesNotEatSeesNothingOfFood()
    {
        Begin(_clankers);
        AssertThat(_nav.Hud!.StockpileBar.FoodText).IsEmpty();
    }

    [TestCase]
    public void ThePlayerHasAnUpperFloorBroughtToAHouseWhichThenStandsTaller()
    {
        Begin(_elarans);
        MatchStaging.SetTier(_match, SideId.Cyan, 1);
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        EntityId id = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("house"), hq + new Vector3(hq.X < 0f ? 9f : -9f, 0f, 0f));
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(id, out Building? added)).IsTrue();
        Building house = added!;

        HomeBar bar = Select(house);
        bar.ButtonOf(UpgradeKind.UpperFloor)!.InvokeClick();
        _match.RunTicks(1);
        AssertThat(Select(house).StatusText).Contains("0/20");
        AssertThat(bar.ButtonOf(UpgradeKind.Stove)!.IsVisibleInTree()).IsFalse();

        MatchStaging.AddGoods(_match, id, StoreRole.Bill, _match.Simulation!.Mode.People!.HomeUpgradeOf(UpgradeKind.UpperFloor)!.Cost);
        _match.RunTicks(1);
        AssertThat(house.UpgradeVisuals!.ShowsScaffold).IsTrue();
        AssertThat(house.HomeVisuals!.Shows(UpgradeKind.UpperFloor)).IsFalse();
        _match.RunTicks((_match.Simulation!.Mode.People.HomeUpgradeOf(UpgradeKind.UpperFloor)!.Seconds + 1) * TickRate.TicksPerSecond);
        AssertThat(house.HomeVisuals.Shows(UpgradeKind.UpperFloor)).IsTrue();
        AssertThat(Select(house).Visible).IsFalse();
    }

    private void Begin(DefinitionId faction)
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Factions = [faction, _elarans] }, new DefinitionId("long_combined")));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }

    private HomeBar Select(Building building)
    {
        _nav.PlayerInput.Selection.SelectSingleBuilding(building);
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel.HomeBar;
    }
}
