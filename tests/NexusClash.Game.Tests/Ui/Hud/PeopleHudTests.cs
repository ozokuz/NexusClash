using System.Linq;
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
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Notices;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>In Long Combined the player sees for how long the food lasts, and gives a House its one upgrade from its Info card, sees how people feel, and stocks a Commons.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PeopleHudTests
{
    private static readonly DefinitionId _elarans = new("elarans");
    private static readonly DefinitionId _clankers = new("clankers");
    private static readonly DefinitionId _bread = new("bread");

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

        HomeUpgradeRecord upgrade = _match.Simulation!.Mode.People!.HomeUpgradeOf(UpgradeKind.UpperFloor)!;
        HomeBar bar = Select(house).HomeBar;
        bar.ButtonOf(UpgradeKind.UpperFloor)!.InvokeClick();
        _match.RunTicks(1);
        AssertThat(Select(house).HomeBar.StatusText).Contains($"0/{upgrade.Cost[0].Amount}");
        AssertThat(bar.ButtonOf(UpgradeKind.Stove)!.IsVisibleInTree()).IsFalse();

        MatchStaging.AddGoods(_match, id, StoreRole.Bill, upgrade.Cost);
        _match.RunTicks(1);
        AssertThat(house.UpgradeVisuals!.ShowsScaffold).IsTrue();
        AssertThat(house.HomeVisuals!.Shows(UpgradeKind.UpperFloor)).IsFalse();
        _match.RunTicks((upgrade.Seconds + 1) * TickRate.TicksPerSecond);
        AssertThat(house.HomeVisuals.Shows(UpgradeKind.UpperFloor)).IsTrue();
        AssertThat(Select(house).HomeBar.Visible).IsFalse();
    }

    [TestCase]
    public void AWalkoutIsANoticeThatOpensThePanelWhereThePlayerHasTheWishBrought()
    {
        Begin(_elarans);
        AssertThat(_nav.Hud!.StockpileBar.MoodWord).IsNotEmpty();
        MoodSigns signs = _nav.GetNode<MoodSigns>("MatchSystems/MoodSigns");
        signs.Refresh();
        AssertThat(signs.CountShown(isBest: false) + signs.CountShown(isBest: true)).IsEqual(0);
        MatchStaging.SetTier(_match, SideId.Cyan, 3);
        MatchStaging.AddGoods(_match, _match.PlayerHq!.Id, StoreRole.Depot, [new GoodAmount(_bread, 60)]);
        _match.RunTicks(12 * TickRate.TicksPerSecond);
        signs.Refresh();
        AssertThat(signs.CountShown(isBest: false)).IsGreater(0); // They grumble before they walk out.
        MatchStaging.SetWeather(_match, WeatherPhase.Storm, 0.05f);
        _match.RunTicks(3);

        _nav.Hud._Process(0.0);
        _nav.Hud.Notices.Refresh();
        AssertThat(_nav.Hud.Panels.IsOpen(HudPanelTable.Mood)).IsFalse();
        _nav.Hud.Notices.Rows.Single(row => row.Notice!.Panel == HudPanelTable.Mood).Head.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(_nav.Hud.Panels.IsOpen(HudPanelTable.Mood)).IsTrue();
        _nav.Hud.Mood.Refresh();
        AssertThat(_nav.Hud.Mood.CausesText).IsNotEmpty();
        AssertThat(_nav.Hud.Mood.WishText).IsNotEmpty();
        _nav.Hud.Mood.AnswerButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.LastView!.SideOf(SideId.Cyan)!.Mood!.Wish!.IsPromised).IsTrue();
    }

    /// <summary>What a watcher is told of is what they could see anyway, and a click on it leads somewhere.</summary>
    [TestCase]
    public void AWatcherIsToldOfNoWalkoutAndEveryLineLeadsSomewhere()
    {
        Begin(_elarans, seats: MatchSeats.BotVsBot);
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            MatchStaging.SetTier(_match, side, 3);
        }

        _match.RunTicks(12 * TickRate.TicksPerSecond);
        MatchStaging.SetWeather(_match, WeatherPhase.Storm, 0.05f);
        _match.RunTicks(3);
        MatchStaging.SetWeather(_match, WeatherPhase.Storm, 60f);
        _match.RunTicks(1);
        AssertThat(_match.LastView!.Sides.Any(side => side.Mood?.Wish != null)).IsTrue();

        _nav.Hud!._Process(0.0);
        _nav.Hud.Notices.Refresh();
        Notice[] all = [.. _nav.Hud.Notices.Board.Lines.OfType<Notice>(), .. _nav.Hud.Notices.Board.More];
        AssertThat(all).IsNotEmpty();
        AssertThat(all.Any(notice => notice.Panel == HudPanelTable.Mood)).IsFalse();
        AssertThat(all.Where(notice => notice.Target is not NoticeTarget.Place && !(notice.Panel is HudPanelDefinition panel && _nav.Hud.Panels[panel].IsAvailable)).Select(notice => notice.Key)).IsEmpty();
    }

    [TestCase]
    public void AModeWithoutPeopleSeesNothingOfMoods()
    {
        Begin(_clankers, "short_combat");
        AssertThat(_nav.Hud!.StockpileBar.MoodWord).IsEmpty();
        AssertThat(UiTestHelper.OpenPanel(_nav, HudPanelTable.Mood)).IsFalse();
    }

    /// <summary>What Robots want is named in the words of their Faction, on the HQ and in the panel that says why they are slow.</summary>
    [TestCase]
    public void RobotsSayInTheirOwnWordsWhatTheyLack()
    {
        Begin(_clankers);
        MatchStaging.SetTier(_match, SideId.Cyan, 3);
        MatchStaging.SetCare(_match, SideId.Cyan, -1000);
        _match.RunTicks(TickRate.TicksPerSecond + 1);
        MatchConfig config = _match.Config;

        UiTestHelper.OpenPanel(_nav, HudPanelTable.Mood);
        _nav.Hud!.Mood.Refresh();
        AssertThat(_nav.Hud.StockpileBar.MoodWord).IsEqual(config.MoodOf(SideId.Cyan)!.Steps[1].DisplayName);
        AssertThat(_nav.Hud.Mood.CausesText).Contains("Maintenance Kit").NotContains("{").NotContains("eople");

        string needs = string.Join(", ", new[] { TierNeedKind.Charge, TierNeedKind.DryPlaces, TierNeedKind.Maintenance }.Select(kind => TierText.Of(new TierNeedView(kind, 90, 0, false), config, SideId.Cyan)));
        AssertThat(needs).Contains("90%").NotContains("{");
        AssertThat(config.NeedOf(SideId.Orange, NeedKind.Care) == null).IsTrue();
    }

    [TestCase]
    public void ThePlayerPutsAComfortOnTheShelfAndLocksTheDoor()
    {
        Begin(_elarans);
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        EntityId id = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("commons"), hq + new Vector3(hq.X < 0f ? 9f : -9f, 0f, 0f));
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(id, out Building? commons)).IsTrue();

        CommonsBar bar = Select(commons!).CommonsBar;
        bar.ButtonOf(_bread)!.InvokeClick();
        bar.DoorButton.InvokeClick();
        _match.RunTicks(1);
        CommonsView shelf = _match.LastView!.Buildings.Single(building => building.Id == id).Commons!;
        AssertThat(shelf.Rows).ContainsExactly(_bread);
        AssertThat(shelf.IsLocked).IsTrue();
    }

    private void Begin(DefinitionId faction, string mode = "long_combined", MatchSeats? seats = null)
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Seats = seats ?? MatchSettings.Default.Seats, Factions = [faction, _elarans] }, new DefinitionId(mode)));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }

    private SelectionPanelView Select(Building building)
    {
        _nav.PlayerInput.Selection.SelectSingleBuilding(building);
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel;
    }
}
