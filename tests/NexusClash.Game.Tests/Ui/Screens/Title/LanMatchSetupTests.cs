using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Title;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens.Title;

/// <summary>
/// LAN Match setup driven through the title scene: switching Mode to LAN starts hosting and shows the
/// address in the Orange slot; Join Match connects through a small dialog; the Guest sees the Host's
/// settings read-only and live; Start is the Host's alone and loads the arena only once a Guest is in.
/// A Guest on another version is turned away with the reason on the Join Match dialog.
/// The other machine is an isolated stand-in LanSession over 127.0.0.1.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanMatchSetupTests
{
    private const string TestSettingsPath = "user://test_settings_lan_match_setup_94.cfg";
    private const int TimeoutMs = 4000;

    private static readonly MatchSettings _hostChoice = new(StartingResourcesLevel.Meager, DepositYieldLevel.Standard) { Seats = MatchSeats.HostVsGuest };

    private Node3D? _titleHost;
    private LanSession? _standIn;
    private Node3D? _standInRoot;
    private IDisposable? _isolatedSettings;
    private OpenCountry? _country;
    private readonly List<string> _loads = new();

    [BeforeTest]
    public void SetUp()
    {
        _isolatedSettings = UiTestHelper.UseIsolatedSettings(TestSettingsPath);
        _country = new OpenCountry();
        _loads.Clear();
        SceneRoutes.SceneChanger = _loads.Add;
        _standIn = LanTestHelper.CreateStandInSession(out Node3D created);
        _standInRoot = created;
    }

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.FreeStandInSession(_standIn, _standInRoot);
        LanTestHelper.CleanupLanAndUi(_titleHost);
        _titleHost = null;

        _country?.Dispose();
        _isolatedSettings?.Dispose();
        _isolatedSettings = null;
    }

    private TitleScreenController OpenTitle()
    {
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D created);
        _titleHost = created;
        SceneRoutes.SceneChanger = _loads.Add;
        return scene.TitleController;
    }

    private static LanSession Session => LanSession.From(null)!;

    private MatchSetupPanel HostInLanMode(TitleScreenController title, ushort port)
    {
        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;
        setup.LanPort = port;
        setup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
        return setup;
    }

    private static bool AnyRowHighlighted(MatchSetupPanel setup) => HighlightedRows(setup) > 0;

    private static int HighlightedRows(MatchSetupPanel setup)
    {
        bool[] rows =
        [
            setup.ModeRow.IsHighlighted, setup.SeatRow(SideId.Orange).IsHighlighted, setup.StartingResourcesRow.IsHighlighted, setup.DepositYieldRow.IsHighlighted,
            setup.HiddenMapRow.IsHighlighted, setup.SeedField.IsHighlighted,
            setup.MapControls.ShapeRow.IsHighlighted, setup.MapControls.WidthRow.IsHighlighted,
            setup.MapControls.ClustersRow(ShippedGoods.Wood).IsHighlighted
        ];
        return rows.Count(highlighted => highlighted);
    }

    [TestCase]
    public void SwitchingModeToLanStartsHostingAndShowsACopyableAddressInTheOrangeSlot()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = OpenTitle();
        MatchSetupPanel setup = HostInLanMode(title, port);

        AssertThat(setup.IsLan).IsTrue();
        AssertThat(Session.IsLanHost).IsTrue();
        AssertThat(Session.Phase).IsEqual(LanSessionPhase.HostingWaiting);
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Open");
        AssertThat(setup.OpponentStatusLabel.Text).IsEqual("WAITING");
        AssertThat(setup.HostAddressLabel.IsVisibleInTree()).IsTrue();
        AssertThat(setup.HostAddressLabel.Text).IsEqual(Session.HostAddressDisplay);
        AssertThat(setup.HostAddressLabel.Text).EndsWith($":{port}");
        AssertThat(setup.CopyAddressButton.IsVisibleInTree()).IsTrue();
        AssertThat(setup.StartButton.Interactable).IsFalse();

        setup.CopyAddressButton.InvokeClick();
        AssertThat(setup.LastCopiedHostAddress).IsEqual(Session.HostAddressDisplay);

        setup.ChooseSeat(SideId.Orange, SeatOccupant.Bot);
        AssertThat(Session.Mode).IsEqual(NetworkRole.Solo);
        AssertThat(Session.IsListening).IsFalse();
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Bot");
        AssertThat(setup.HostAddressLabel.IsVisibleInTree()).IsFalse();
        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();
    }

    [TestCase]
    public void GuestJoiningEnablesStartWithoutLoadingTheArenaAndStartLoadsItForBoth()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = OpenTitle();
        MatchSetupPanel setup = HostInLanMode(title, port);
        setup.StartingResourcesRow.Pick(0);

        AssertThat(_standIn!.StartGuest($"127.0.0.1:{port}")).IsTrue();
        bool joined = LanTestHelper.PumpUntil(() => _standIn.Phase == LanSessionPhase.InMatchSetup, TimeoutMs, Session, _standIn);
        AssertThat(joined).IsTrue();

        // The Guest joins as a Spectator; Start waits until it takes the open Seat.
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Open");
        AssertThat(setup.OpponentStatusLabel.Text).IsEqual("WAITING");
        AssertThat(setup.GuestList.RowFor(1)!.SelectedText).IsEqual("Spectate");
        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsFalse();

        AssertThat(LanTestHelper.TakeSeat(Session, _standIn, SideId.Orange)).IsTrue();
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Guest 1");
        AssertThat(setup.OpponentStatusLabel.Text).IsEqual("CONNECTED");
        AssertThat(setup.GuestList.RowFor(1)!.SelectedText).IsEqual("Orange Seat");
        AssertThat(setup.HostAddressLabel.IsVisibleInTree()).IsTrue();
        AssertThat(setup.StartButton.Interactable).IsTrue();
        AssertThat(_loads).IsEmpty();
        AssertThat(_standIn.HostMatchSettings).IsEqual(setup.Settings);

        setup.StartButton.InvokeClick();
        AssertThat(_loads).ContainsExactly(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentMatchSettings).IsEqual(setup.Settings);
        AssertThat(SceneRoutes.CurrentMatchSettings.StartingResources).IsEqual(StartingResourcesLevel.Meager);

        bool guestLoading = LanTestHelper.PumpUntil(() => _standIn.Phase == LanSessionPhase.LoadingArena, TimeoutMs, Session, _standIn);
        AssertThat(guestLoading).IsTrue();
    }

    [TestCase]
    public void JoinMatchWithABadAddressKeepsTheDialogOpenWithTheError()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = OpenTitle();
        title.JoinMatchButton.InvokeClick();
        JoinMatchDialog join = title.JoinMatch;
        AssertThat(join.IsOpen).IsTrue();
        AssertThat(title.GetTitleActionButtons().All(b => !b.Interactable)).IsTrue();

        join.AddressInput.Text = "invalid-addr";
        join.ConnectButton.InvokeClick();
        AssertThat(join.IsOpen).IsTrue();
        AssertThat(Session.Mode).IsEqual(NetworkRole.Solo);
        AssertThat(join.StatusLabel.Text).IsEqual(Session.LastError);
        AssertThat(join.StatusLabel.ThemeTypeVariation.ToString()).IsEqual(UiTextStyle.BodyError.Variation);

        // Nobody listens on this port, so the connect attempt times out.
        join.AddressInput.Text = $"127.0.0.1:{port}";
        join.ConnectButton.InvokeClick();
        AssertThat(join.StatusLabel.Text).Contains("Connecting");
        bool failed = LanTestHelper.PumpUntil(() => Session.Phase == LanSessionPhase.Idle, TimeoutMs, 0.5, Session);
        AssertThat(failed).IsTrue();
        AssertThat(join.IsOpen).IsTrue();
        AssertThat(title.IsMatchSetupOpen).IsFalse();
        AssertThat(join.StatusLabel.Text).Contains("Could not connect");
        AssertThat(join.ConnectButton.Interactable).IsTrue();

        join.CancelButton.InvokeClick();
        AssertThat(join.IsOpen).IsFalse();
        AssertThat(title.GetTitleActionButtons().All(b => b.Interactable)).IsTrue();
    }

    [TestCase]
    public void GuestSeesTheHostsSettingsReadOnlyAndLiveWithABriefHighlight()
    {
        ushort port = LanTestHelper.FreePort();
        AssertThat(_standIn!.StartHost(port)).IsTrue();
        _standIn.UpdateMatchSettings(_hostChoice);

        TitleScreenController title = OpenTitle();
        title.JoinMatchButton.InvokeClick();
        title.JoinMatch.AddressInput.Text = $"127.0.0.1:{port}";
        title.JoinMatch.ConnectButton.InvokeClick();
        bool joined = LanTestHelper.PumpUntil(() => title.IsMatchSetupOpen, TimeoutMs, Session, _standIn);
        AssertThat(joined).IsTrue();
        AssertThat(title.JoinMatch.IsOpen).IsFalse();
        AssertThat(_loads).IsEmpty();

        MatchSetupPanel setup = title.MatchSetup;
        AssertThat(setup.IsGuestView).IsTrue();
        AssertThat(setup.Settings).IsEqual(_hostChoice);
        AssertThat(setup.SeatRow(SideId.Orange).SelectedText).IsEqual("Guest");
        AssertThat(setup.StartingResourcesRow.SelectedIndex).IsEqual((int)StartingResourcesLevel.Meager);
        AssertThat(setup.CyanSeatLabel.Text).IsEqual("Host");
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Open");

        // The Guest takes the open Seat from its own row in the Guest list.
        MatchDropdownRow ownRow = setup.GuestList.RowFor(1)!;
        AssertThat(ownRow.NameLabel.Text).IsEqual("Guest 1 (you)");
        AssertThat(ownRow.Dropdown.Disabled).IsFalse();
        ownRow.Pick(2);
        bool seated = LanTestHelper.PumpUntil(() => setup.OrangeSeatLabel.Text == "Guest 1 (you)", TimeoutMs, Session, _standIn);
        AssertThat(seated).IsTrue();
        AssertThat(Session.LocalSeat).IsEqual(SideId.Orange);
        AssertThat(setup.StartButton.Visible).IsFalse();
        AssertThat(setup.SeatRow(SideId.Orange).Dropdown.Disabled).IsTrue();
        AssertThat(setup.SeatRow(SideId.Cyan).Dropdown.Disabled).IsTrue();
        AssertThat(setup.StartingResourcesRow.Dropdown.Disabled).IsTrue();
        AssertThat(setup.DepositYieldRow.Dropdown.Disabled).IsTrue();
        AssertThat(AnyRowHighlighted(setup)).IsFalse();

        // A click on a read-only row changes nothing.
        setup.DepositYieldRow.Pick(0);
        AssertThat(setup.Settings).IsEqual(_hostChoice);

        // A mode that isn't offered here still shows by its name.
        AssertThat(setup.ModeRow.SelectedText).IsEqual("Short Combat");
        MatchSettings otherMode = _hostChoice with { Mode = new DefinitionId("long_combined") };
        _standIn.UpdateMatchSettings(otherMode);
        AssertThat(LanTestHelper.PumpUntil(() => setup.Settings == otherMode, TimeoutMs, Session, _standIn)).IsTrue();
        AssertThat(setup.ModeRow.SelectedText).IsEqual("Long Combined");
        AssertThat(setup.ModeRow.IsHighlighted).IsTrue();
        setup.ModeRow.ClearHighlight();

        MatchSettings changed = otherMode with { DepositYield = DepositYieldLevel.Rich };
        _standIn.UpdateMatchSettings(changed);
        bool updated = LanTestHelper.PumpUntil(() => setup.Settings == changed, TimeoutMs, Session, _standIn);
        AssertThat(updated).IsTrue();
        AssertThat(setup.DepositYieldRow.SelectedIndex).IsEqual((int)DepositYieldLevel.Rich);
        AssertThat(setup.DepositYieldRow.IsHighlighted).IsTrue();
        AssertThat(HighlightedRows(setup)).IsEqual(1);

        setup.DepositYieldRow._Process(RowHighlight.Seconds + 0.1);
        AssertThat(setup.DepositYieldRow.IsHighlighted).IsFalse();
    }

    [TestCase]
    public void GuestSeesTheMapSettingsSeedAndPreviewReadOnly()
    {
        ushort port = LanTestHelper.FreePort();
        MatchSettings hostMap = _hostChoice with
        {
            MapSeed = 2468,
            Map = TestMapSettings.Standard(MapShape.Rectangle, 112, 80) with { Clusters = TestMapSettings.Clusters(wood: 10) }
        };
        AssertThat(_standIn!.StartHost(port)).IsTrue();
        _standIn.UpdateMatchSettings(hostMap);

        TitleScreenController title = OpenTitle();
        title.JoinMatchButton.InvokeClick();
        title.JoinMatch.AddressInput.Text = $"127.0.0.1:{port}";
        title.JoinMatch.ConnectButton.InvokeClick();
        bool joined = LanTestHelper.PumpUntil(() => title.IsMatchSetupOpen, TimeoutMs, Session, _standIn);
        AssertThat(joined).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(_standIn, Session, SideId.Orange)).IsTrue();

        MatchSetupPanel setup = title.MatchSetup;
        MapSettingsControls map = setup.MapControls;
        AssertThat(setup.IsGuestView).IsTrue();
        AssertThat(map.ShapeRow.SelectedIndex).IsEqual((int)MapShape.Rectangle);
        AssertThat(map.WidthRow.NameLabel.Text).IsEqual("Width 112 m");
        AssertThat(map.ShapeRow.Dropdown.Disabled).IsTrue();
        AssertThat(map.WidthRow.Slider.Editable).IsFalse();
        AssertThat(map.HighGroundRow.Dropdown.Disabled).IsTrue();
        AssertThat(setup.HiddenMapRow.Toggle.Interactable).IsFalse();

        // The seed is shown and can be copied, but not typed or re-rolled.
        AssertThat(setup.SeedField.SeedEdit.Text).IsEqual("2468");
        AssertThat(setup.SeedField.SeedEdit.Editable).IsFalse();
        AssertThat(setup.SeedField.RerollButton.Visible).IsFalse();
        setup.SeedField.CopyButton.InvokeClick();
        AssertThat(setup.SeedField.LastCopiedSeed).IsEqual("2468");

        // A pick on a read-only control changes nothing.
        map.ShapeRow.Pick((int)MapShape.Round);
        map.WidthRow.Slider.Value = 160;
        AssertThat(setup.Settings).IsEqual(hostMap);

        // The Guest builds the Host's Map from the seed to draw it, turned for the Guest's side.
        setup.Preview.WaitForMap();
        var rules = MapGenerationRules.FromConfig(MatchConfig.FromRules(MatchConfig.LoadDefaultRules()));
        string hostFingerprint = MapGenerator.Generate(hostMap.Map, 2468, rules).Map!.Fingerprint;
        AssertThat(setup.Preview.IsShowingMap).IsTrue();
        AssertThat(setup.Preview.ViewingSide).IsEqual(SideId.Orange);
        AssertThat(setup.Preview.Map!.Fingerprint).IsEqual(hostFingerprint);
        float guestStart = StartHeading.For(setup.Preview.Map, SideId.Orange);
        AssertThat(setup.Preview.UpHeadingDegrees).IsEqual(MinimapTerrainShading.UpHeadingFor(guestStart));

        // A Host change shows live with a highlight and a new preview.
        MatchSettings changed = hostMap with { MapSeed = 1357, Map = hostMap.Map with { Clusters = TestMapSettings.Clusters(wood: 8) } };
        _standIn.UpdateMatchSettings(changed);
        bool updated = LanTestHelper.PumpUntil(() => setup.Settings == changed, TimeoutMs, Session, _standIn);
        AssertThat(updated).IsTrue();
        AssertThat(map.ClustersRow(ShippedGoods.Wood).NameLabel.Text).IsEqual("Wood Clusters 8");
        AssertThat(map.ClustersRow(ShippedGoods.Wood).IsHighlighted).IsTrue();
        AssertThat(map.WidthRow.IsHighlighted).IsFalse();
        AssertThat(setup.SeedField.IsHighlighted).IsTrue();
        AssertThat(setup.SeedField.SeedEdit.Text).IsEqual("1357");
        setup.Preview.WaitForMap();
        AssertThat(setup.Preview.Map!.Fingerprint).IsEqual(MapGenerator.Generate(changed.Map, 1357, rules).Map!.Fingerprint);
    }

    [TestCase]
    public void JoinMatchOnAnotherVersionKeepsTheDialogOpenWithTheReason()
    {
        ushort port = LanTestHelper.FreePort();
        AssertThat(_standIn!.StartHost(port)).IsTrue();
        _standIn.UseBuildVersion(new LanBuildVersion("9.9.9", MapGenerator.Version));

        TitleScreenController title = OpenTitle();
        title.JoinMatchButton.InvokeClick();
        JoinMatchDialog join = title.JoinMatch;
        join.AddressInput.Text = $"127.0.0.1:{port}";
        join.ConnectButton.InvokeClick();
        bool rejected = LanTestHelper.PumpUntil(() => Session.Phase == LanSessionPhase.Idle, TimeoutMs, Session, _standIn);

        AssertThat(rejected).IsTrue();
        AssertThat(join.IsOpen).IsTrue();
        AssertThat(title.IsMatchSetupOpen).IsFalse();
        AssertThat(join.StatusLabel.Text).IsEqual(
            $"Host is running a different version: v9.9.9 (Map generator {MapGenerator.Version}). You have {LanBuildVersion.Current}.");
        AssertThat(join.StatusLabel.ThemeTypeVariation.ToString()).IsEqual(UiTextStyle.BodyError.Variation);
        AssertThat(join.ConnectButton.Interactable).IsTrue();
        AssertThat(Session.Mode).IsEqual(NetworkRole.Solo);
        AssertThat(_standIn.HasGuest).IsFalse();
        AssertThat(_standIn.Phase).IsEqual(LanSessionPhase.HostingWaiting);
        AssertThat(_loads).IsEmpty();
    }

    [TestCase]
    public void GuestSeesHiddenMapAndTheObstacleSettingsLive()
    {
        ushort port = LanTestHelper.FreePort();
        MatchSettings hostMap = _hostChoice with
        {
            HiddenMap = true,
            MapSeed = 8642,
            Map = TestMapSettings.Standard(MapShape.Square, 96, 96) with { ObstacleDensity = 40, ObstacleBias = 70 }
        };
        AssertThat(_standIn!.StartHost(port)).IsTrue();
        _standIn.UpdateMatchSettings(hostMap);

        TitleScreenController title = OpenTitle();
        title.JoinMatchButton.InvokeClick();
        title.JoinMatch.AddressInput.Text = $"127.0.0.1:{port}";
        title.JoinMatch.ConnectButton.InvokeClick();
        bool joined = LanTestHelper.PumpUntil(() => title.IsMatchSetupOpen, TimeoutMs, Session, _standIn);
        AssertThat(joined).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(_standIn, Session, SideId.Orange)).IsTrue();

        MatchSetupPanel setup = title.MatchSetup;
        MapSettingsControls map = setup.MapControls;
        AssertThat(setup.Settings).IsEqual(hostMap);
        AssertThat(setup.HiddenMapRow.IsOn).IsTrue();
        AssertThat(setup.Preview.IsMapHidden).IsTrue();
        AssertThat(setup.Preview.IsShowingMap).IsFalse();
        AssertThat(map.ObstacleDensityRow.Value).IsEqual(40);
        AssertThat(map.ObstacleBiasRow.Value).IsEqual(70);
        AssertThat(map.ObstacleDensityRow.Slider.Editable).IsFalse();

        // Turning Hidden map off on the Host shows the Guest the Host's Map, obstacles included.
        MatchSettings changed = hostMap with { HiddenMap = false, Map = hostMap.Map with { ObstacleBias = 20 } };
        _standIn.UpdateMatchSettings(changed);
        bool updated = LanTestHelper.PumpUntil(() => setup.Settings == changed, TimeoutMs, Session, _standIn);
        AssertThat(updated).IsTrue();
        AssertThat(setup.HiddenMapRow.IsOn).IsFalse();
        AssertThat(setup.HiddenMapRow.IsHighlighted).IsTrue();
        AssertThat(map.ObstacleBiasRow.Value).IsEqual(20);
        AssertThat(map.ObstacleBiasRow.IsHighlighted).IsTrue();
        AssertThat(map.ObstacleDensityRow.IsHighlighted).IsFalse();

        setup.Preview.WaitForMap();
        var rules = MapGenerationRules.FromConfig(MatchConfig.FromRules(MatchConfig.LoadDefaultRules()));
        AssertThat(setup.Preview.IsShowingMap).IsTrue();
        AssertThat(setup.Preview.Map!.Fingerprint).IsEqual(MapGenerator.Generate(changed.Map, 8642, rules).Map!.Fingerprint);
    }

    [TestCase]
    public void HostSeesWhenAGuestOnAnotherVersionIsTurnedAway()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = OpenTitle();
        MatchSetupPanel setup = HostInLanMode(title, port);
        _standIn!.UseBuildVersion(new LanBuildVersion("1.0.0", MapGenerator.Version));

        AssertThat(_standIn.StartGuest($"127.0.0.1:{port}")).IsTrue();
        bool rejected = LanTestHelper.PumpUntil(() => _standIn.Phase == LanSessionPhase.Idle, TimeoutMs, Session, _standIn);

        AssertThat(rejected).IsTrue();
        AssertThat(setup.LanStatusLabel.IsVisibleInTree()).IsTrue();
        AssertThat(setup.LanStatusLabel.Text).IsEqual(
            $"A Guest on v1.0.0 (Map generator {MapGenerator.Version}) was turned away. You have {LanBuildVersion.Current}.");
        AssertThat(setup.OpponentStatusLabel.Text).IsEqual("WAITING");
        AssertThat(setup.StartButton.Interactable).IsFalse();
    }
}
