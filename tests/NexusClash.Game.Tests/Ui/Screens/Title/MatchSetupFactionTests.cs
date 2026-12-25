using System;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens.Title;

/// <summary>
/// The Faction beside each Seat in Match setup: the Host
/// picks it for any Seat, Bots included, it is remembered, and Guests see it read-only and live.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSetupFactionTests
{
    private const string TestSettingsPath = "user://test_settings_match_setup_factions_71.cfg";
    private const int TimeoutMs = 4000;

    private Node3D? _titleHost;
    private LanSession? _standIn;
    private Node3D? _standInRoot;
    private IDisposable? _isolatedSettings;
    private IDisposable? _secondFaction;

    private static LanSession Session => LanSession.From(null)!;

    [BeforeTest]
    public void SetUp() => _isolatedSettings = UiTestHelper.UseIsolatedSettings(TestSettingsPath);

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.FreeStandInSession(_standIn, _standInRoot);
        _standIn = null;
        LanTestHelper.CleanupLanAndUi(_titleHost);
        _titleHost = null;
        _isolatedSettings?.Dispose();
        _secondFaction?.Dispose();
        _secondFaction = null;
    }

    private TitleScreenController OpenTitle()
    {
        if (_titleHost != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_titleHost);
        }

        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D created);
        _titleHost = created;
        SceneRoutes.SceneChanger = _ => { };
        return scene.TitleController;
    }

    private MatchSetupPanel OpenMatchSetup()
    {
        TitleScreenController title = OpenTitle();
        title.CreateMatchButton.InvokeClick();
        return title.MatchSetup;
    }

    private bool Pump(Func<bool> condition) => LanTestHelper.PumpUntil(condition, TimeoutMs, Session, _standIn!);

    /// <summary>The title as the Guest of a stand-in Host with <paramref name="settings"/>.</summary>
    private TitleScreenController JoinHost(MatchSettings settings)
    {
        _standIn = LanTestHelper.CreateStandInSession(out _standInRoot);
        _standIn.UpdateMatchSettings(settings);
        ushort port = LanTestHelper.HostOnFreePort(_standIn);
        TitleScreenController title = OpenTitle();
        title.JoinMatchButton.InvokeClick();
        title.JoinMatch.AddressInput.Text = $"127.0.0.1:{port}";
        title.JoinMatch.ConnectButton.InvokeClick();
        return title;
    }

    private static MatchSettings HostVsGuest(params DefinitionId[] factions) =>
        MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Factions = [.. factions] };

    [TestCase]
    public void WithOneFactionThereIsNothingToChoose()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        FactionCatalogResource? shipped = rules.FactionCatalog;
        rules.FactionCatalog = new FactionCatalogResource { Factions = [MatchConfig.AvailableFactions[0]] };
        _secondFaction = new Defer(() => rules.FactionCatalog = shipped);
        MatchSetupPanel setup = OpenMatchSetup();

        AssertThat(setup.SeatRow(SideId.Cyan).IsVisibleInTree()).IsTrue();
        AssertThat(SideIds.All.Any(side => setup.FactionField(side).IsVisibleInTree())).IsFalse();
    }

    [TestCase]
    public void EveryShippedFactionCanBePicked()
    {
        MatchSetupPanel setup = OpenMatchSetup();
        FactionField cyan = setup.FactionField(SideId.Cyan);

        AssertThat(cyan.IsVisibleInTree()).IsTrue();
        AssertThat(cyan.SelectedText).IsEqual("Clankers");
        cyan.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(string.Join(" ", setup.FactionPicker.Rows.Select(row => row.NameLabel.Text))).IsEqual("Clankers Elarans Snaggletooths Gorrakai Cinderhoard Blackquill Combhold");
        setup.CloseFactionPicker();
        setup.ChooseFaction(SideId.Cyan, new DefinitionId("elarans"));
        AssertThat(cyan.SelectedText).IsEqual("Elarans");
    }

    [TestCase]
    public void TheHostPicksAFactionForItsOwnAndABotsSeatAndFindsThemNextTime()
    {
        _secondFaction = SecondFaction.Install();
        MatchSetupPanel setup = OpenMatchSetup();
        FactionField orange = setup.FactionField(SideId.Orange);
        AssertThat(orange.IsVisibleInTree()).IsTrue();
        AssertThat(orange.SelectedText).IsEqual("Clankers");
        AssertThat(setup.FactionField(SideId.Lime).IsVisibleInTree()).IsFalse();

        setup.ChooseFaction(SideId.Orange, SecondFaction.Homesteaders);
        AssertThat(orange.SelectedText).IsEqual("Homesteaders");
        AssertThat(setup.FactionField(SideId.Cyan).SelectedText).IsEqual("Clankers");
        setup.ChooseFaction(SideId.Cyan, SecondFaction.Homesteaders);

        MatchSetupPanel reopened = OpenMatchSetup();
        AssertThat(reopened.FactionField(SideId.Cyan).SelectedText).IsEqual("Homesteaders");
        AssertThat(reopened.FactionField(SideId.Orange).SelectedText).IsEqual("Homesteaders");
    }

    /// <summary>The fullest Match setup: four Seats, a Faction beside each, the Host's address, a status line and three Guests.</summary>
    [TestCase]
    public async Task AFourSeatLanMatchSetupFitsTheSmallestScreen()
    {
        MatchSetupPanel setup = OpenMatchSetup();
        setup.ChooseFormat(MatchFormat.FreeForAllFour);
        setup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
        setup.ChooseFaction(SideId.Orange, new DefinitionId("elarans"));
        setup.LanStatusLabel.Text = "Guest left Match setup.";
        setup.LanStatusLabel.Visible = true;
        setup.GuestList.Display([new(1, SideId.Orange), new(2, null), new(3, null)], seatCount: 4, localNumber: 0, hostView: true);
        var tree = (SceneTree)Engine.GetMainLoop();
        for (int i = 0; i < 3; i++)
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }

        Vector2 card = setup.GetNode<Control>("Center/Card").Size;
        AssertThat(setup.HostAddressLabel.IsVisibleInTree()).IsTrue();
        AssertThat(card.X).IsBetween(1f, 1280f);
        AssertThat(card.Y).OverrideFailureMessage($"The card is {card.Y} high, more than the 720 of the smallest screen.").IsBetween(1f, 720f);
    }

    [TestCase]
    public void ASmallerFormatForgetsTheFactionsOfTheSeatsItDrops()
    {
        _secondFaction = SecondFaction.Install();
        MatchSetupPanel setup = OpenMatchSetup();
        setup.ChooseFormat(MatchFormat.FreeForAllFour);
        setup.ChooseFaction(SideId.Orange, SecondFaction.Homesteaders);
        setup.ChooseFaction(SideId.Magenta, SecondFaction.Homesteaders);

        setup.ChooseFormat(MatchFormat.OneVsOne);
        AssertThat(setup.FactionField(SideId.Orange).SelectedText).IsEqual("Homesteaders");
        setup.ChooseFormat(MatchFormat.FreeForAllFour);
        AssertThat(setup.FactionField(SideId.Magenta).SelectedText).IsEqual("Clankers");
    }

    [TestCase]
    public void AGuestSeesTheHostsFactionsReadOnlyAndLive()
    {
        _secondFaction = SecondFaction.Install();
        MatchSetupPanel setup = JoinHost(HostVsGuest(SecondFaction.Homesteaders)).MatchSetup;
        AssertThat(Pump(() => setup.IsOpen)).IsTrue();
        FactionField orange = setup.FactionField(SideId.Orange);
        AssertThat(setup.FactionField(SideId.Cyan).SelectedText).IsEqual("Homesteaders");
        AssertThat(orange.SelectedText).IsEqual("Clankers");
        AssertThat(orange.IsReadOnly).IsTrue();

        _standIn!.UpdateMatchSettings(HostVsGuest(SecondFaction.Homesteaders, SecondFaction.Homesteaders));
        AssertThat(Pump(() => orange.SelectedText == "Homesteaders")).IsTrue();
        AssertThat(orange.IsHighlighted).IsTrue();
        AssertThat(setup.FactionField(SideId.Cyan).IsHighlighted).IsFalse();

        setup.ChooseFaction(SideId.Orange, SecondFaction.Clankers);
        AssertThat(orange.SelectedText).IsEqual("Homesteaders");
    }

    /// <summary>With forty Factions the tooltip can't list them all, so it keeps to those in the Seats.</summary>
    [TestCase]
    public void StartingResourcesTellOnlyWhatTheFactionsInTheSeatsStartWith()
    {
        MatchSetupPanel setup = OpenMatchSetup();
        string Tooltip() => setup.StartingResourcesRow.Dropdown.GetChildren().OfType<UiTooltipTrigger>().Single().GetContent()!.Body!;

        AssertThat(Tooltip()).NotContains("Elarans").Contains("4 Workers");

        setup.ChooseFaction(SideId.Orange, new DefinitionId("elarans"));
        AssertThat(Tooltip()).Contains("Clankers: ").Contains("Elarans: ");

        setup.ChooseFaction(SideId.Cyan, new DefinitionId("elarans"));
        AssertThat(Tooltip()).NotContains("Clankers").Contains("5 Workers");
        AssertThat(setup.StartingResourcesRow.Dropdown.GetPopup().GetItemTooltip(0)).NotContains("Clankers");

        setup.ChooseFormat(MatchFormat.FreeForAllThree);
        AssertThat(Tooltip()).Contains("Clankers: ").Contains("Elarans: ");
    }

    /// <summary>A Guest can't open the picker, so the tooltip tells it what the Host picked.</summary>
    [TestCase]
    public void AGuestCannotOpenThePickerButReadsTheFactionsTextsInItsTooltip()
    {
        MatchSetupPanel setup = JoinHost(HostVsGuest(new DefinitionId("elarans"))).MatchSetup;
        AssertThat(Pump(() => setup.IsOpen)).IsTrue();

        setup.OpenFactionPicker(SideId.Cyan);
        AssertThat(setup.FactionPicker.IsOpen).IsFalse();
        string tooltip = setup.FactionField(SideId.Cyan).GetChildren().OfType<UiTooltipTrigger>().Single().GetContent()!.Body!;
        AssertThat(tooltip).Contains("Humans.").Contains("Retrain").Contains("Captain Maren Vale and Archmage Ysolde Tarn");
    }

    /// <summary>Settings from elsewhere may name a Faction this build lacks: the Seat shows the default one, as it always did.</summary>
    [TestCase]
    public void AnUnknownFactionShowsAsTheDefaultOneAndAnotherCanBePicked()
    {
        MatchSetupPanel setup = OpenMatchSetup();
        setup.Open(MatchSettings.Default with { Factions = [new DefinitionId("gone")] });
        FactionField cyan = setup.FactionField(SideId.Cyan);
        AssertThat(cyan.SelectedText).IsEqual("Clankers");

        setup.OpenFactionPicker(SideId.Cyan);
        AssertThat(setup.FactionPicker.MarkedRow!.NameLabel.Text).IsEqual("Clankers");
        setup.CloseFactionPicker();
        setup.ChooseFaction(SideId.Cyan, new DefinitionId("elarans"));
        AssertThat(cyan.SelectedText).IsEqual("Elarans");
    }

    [TestCase]
    public void AGuestWithoutTheHostsFactionIsRefusedWhenItJoins()
    {
        TitleScreenController title = JoinHost(HostVsGuest(SecondFaction.Clankers, SecondFaction.Homesteaders));

        AssertThat(Pump(() => Session.Mode == NetworkRole.Solo)).IsTrue();
        AssertThat(title.IsMatchSetupOpen).IsFalse();
        AssertThat(Session.LastError).Contains("test_homesteaders");
        AssertThat(Pump(() => !_standIn!.HasGuest)).IsTrue();
    }

    [TestCase]
    public void AGuestLeavesWithTheReasonWhenTheHostPicksAFactionItDoesNotHave()
    {
        TitleScreenController title = JoinHost(HostVsGuest());
        AssertThat(Pump(() => title.IsMatchSetupOpen && _standIn!.HasGuest)).IsTrue();

        _standIn!.UpdateMatchSettings(HostVsGuest(SecondFaction.Clankers, SecondFaction.Homesteaders));

        AssertThat(Pump(() => Session.Mode == NetworkRole.Solo)).IsTrue();
        AssertThat(title.IsMatchSetupOpen).IsFalse();
        AssertThat(title.NoticeLabel.Visible).IsTrue();
        AssertThat(title.NoticeLabel.Text).Contains("test_homesteaders");
        AssertThat(Pump(() => !_standIn.HasGuest)).IsTrue();
    }

    private sealed class Defer(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }
}
